using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Best.SocketIO;
using Best.SocketIO.Events;
using Newtonsoft.Json;

public class SocketIOManager : MonoBehaviour
{
    [SerializeField] private string testToken = "test-token";
    protected string testSocketURL = "https://devrealtime.dingdinghouse.com/";
    protected string nameSpace = "playground";


    [Header("References")]
    [SerializeField] private GameManager gameManager;

    [SerializeField] private UIManager uiManager;
    [SerializeField] private PopupManager popupManager;
    [SerializeField] internal JSFunctCalls JSManager;
    [SerializeField] private GameObject RaycastBlocker;

    private SocketManager socketManager;
    private Socket gameSocket;

    private string authToken;
    private string socketURL;

    internal bool isConnected;
    internal bool isInitialized;
    internal bool isExiting;   // True when CloseSocket is called intentionally (exit button)
    private bool isDestroyed;  // True when scene is unloading or application is quitting
    private bool socketSetupStarted;

    private bool hasFocus = true;
    private float focusLostTime = 0f;
    private Coroutine focusCheckRoutine;
    private float maxBackgroundTime = 60f;

    [Header("Debug Settings")]
    [SerializeField] private bool enablePingDebug = false;

    private Coroutine pingCoroutine;
    private float lastPongTime;
    private float pingSendTime;
    private bool waitingForPong;
    private int missedPongs;
    private const int MAX_MISSED_PONGS = 5;
    private const float PING_INTERVAL = 2f;
    private const float PONG_TIMEOUT = 5f;

    #region Initialization

    private void Awake()
    {
        isInitialized = false;
        isConnected = false;
        isExiting = false;
        isDestroyed = false;
        socketSetupStarted = false;
    }

    private void Start()
    {
        RequestAuthToken();
    }

    private void RequestAuthToken()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        if (JSManager != null)
        {
            JSManager.SendCustomMessage("authToken");
        }
#else
        authToken = testToken;
        socketURL = testSocketURL;
        InitializeSocket();
#endif
    }

    void ReceiveAuthToken(string jsonData)
    {
        Debug.Log($"[SocketIO] Auth received");

        try
        {
            var authData = JsonUtility.FromJson<AuthTokenData>(jsonData);
            string incomingToken = authData.cookie;
            string incomingSocketURL = authData.socketURL;
            string incomingNameSpace = !string.IsNullOrEmpty(authData.nameSpace) ? authData.nameSpace : nameSpace;

            // Only a genuine repeat is ignored. This used to bail on socketSetupStarted alone, which
            // also threw away a *new* token — so a refreshed session or a changed endpoint left the
            // game talking to the old socket. Compare the credentials instead, and re-initialize
            // when they actually differ.
            if (socketSetupStarted
                && authToken == incomingToken
                && socketURL == incomingSocketURL
                && nameSpace == incomingNameSpace)
            {
                Debug.LogWarning("[SocketIO] Matching auth token received, bypassing re-initialization.");
                return;
            }

            Debug.Log("[SocketIO] New or updated auth token received. Cleaning up old socket and re-initializing.");
            authToken = incomingToken;
            socketURL = incomingSocketURL;
            nameSpace = incomingNameSpace;

            InitializeSocket();
        }
        catch (Exception e)
        {
            Debug.LogError($"[SocketIO] Auth parse failed: {e.Message}");
        }
    }

    private void InitializeSocket()
    {
        // No socketSetupStarted early-out any more: ReceiveAuthToken now decides whether a re-auth
        // is genuine, and this has to be able to run a second time to act on one.
        socketSetupStarted = true;

        // The previous session's health check must not outlive its socket, or two ping coroutines
        // race and the miss counter belongs to neither.
        StopPingRoutine();

        // Defensive: tear down any prior manager before building a new one
        if (socketManager != null)
        {
            try { socketManager.Close(); } catch { }
            socketManager = null;
        }

        // Session state belongs to the socket being replaced. isInitialized especially: leaving it
        // true would make OnSocketConnected treat the fresh connection as a reconnect and start
        // pinging before this session's game:init has arrived.
        isInitialized = false;
        isConnected = false;
        isExiting = false;

        if (RaycastBlocker) RaycastBlocker.SetActive(true);

        SocketOptions options = new SocketOptions
        {
            AutoConnect = false,
            Reconnection = false,
            Timeout = TimeSpan.FromSeconds(3),
            ConnectWith = Best.SocketIO.Transports.TransportTypes.WebSocket
        };

        options.Auth = (SocketManager manager, Socket socket) => new { token = authToken };

#if UNITY_EDITOR
        socketManager = new SocketManager(new Uri(testSocketURL), options);
#else
        socketManager = new SocketManager(new Uri(socketURL), options);
#endif

        gameSocket = string.IsNullOrEmpty(nameSpace)
            ? socketManager.Socket
            : socketManager.GetSocket("/" + nameSpace);

        gameSocket.On<ConnectResponse>(SocketIOEventTypes.Connect, OnSocketConnected);
        gameSocket.On(SocketIOEventTypes.Disconnect, OnSocketDisconnected);
        gameSocket.On<Error>(SocketIOEventTypes.Error, OnSocketError);

        gameSocket.On<string>("game:init", OnInitReceived);
        gameSocket.On<string>("result", OnResultReceived);
        gameSocket.On<string>("pong", OnPongReceived);
        gameSocket.On("pong", OnPongReceivedNoArgs);
        gameSocket.On<string>("AnotherDevice", OnAnotherDevice);
        gameSocket.On<string>("balance:sync", OnBalanceSyncReceived);
        gameSocket.On<string>("jackpot:sync", OnJackpotSyncReceived);

        socketManager.Open();
    }

    #endregion

    #region Socket Events

    private void OnSocketConnected(ConnectResponse resp)
    {
        Debug.Log("[SocketIO] Connected");

        isConnected = true;
        waitingForPong = false;
        missedPongs = 0;
        lastPongTime = Time.time;
        pingSendTime = Time.realtimeSinceStartup;

        if (popupManager != null)
        {
            popupManager.CloseReconnectionPopup();
        }

        // First connect deliberately does NOT start pinging here — it waits for game:init, since the
        // server has no session to answer a ping against until then. See OnInitReceived.
        //
        // A *re*connect is different: isInitialized is already true and the server may not send a
        // second game:init, so there would be nothing left to start the routine. Restart it here.
        if (isInitialized)
        {
            StartPingRoutine();
            SendPing();
        }
    }

    private void OnSocketDisconnected()
    {
        Debug.Log("[SocketIO] Disconnected");

        isConnected = false;
        StopPingRoutine();

        if (uiManager != null)
        {
            uiManager.UpdatePingDisplay("-- ms");
        }

        if (isDestroyed)
        {
            // Do not execute UI transitions or popup animations when destroying object / shutting down scene
            return;
        }

        if (isExiting)
        {
            // Intentional exit — show loading popup (animation) instead of disconnect popup
            if (popupManager != null)
            {
                popupManager.ShowLoadingPopup(0f); // 0 = indefinite, JS will reload the page
            }
            // Do NOT call gameManager.OnDisconnected for an intentional exit
        }
        else
        {
            // Unexpected disconnection — show the regular disconnection popup
            if (popupManager != null)
            {
                popupManager.ShowDisconnectionPopup();
            }

            if (gameManager != null)
            {
                gameManager.OnDisconnected();
            }
        }
    }

    private void OnSocketError(Error err)
    {
        Debug.LogError($"[SocketIO] Error: {err.message}");

        if (!gameManager.isInitialized)
        {
            gameManager.initializationFailed = true;
        }

        if (!string.IsNullOrEmpty(err.message) && err.message.Contains("Session expired"))
        {
            Debug.LogWarning("Session expired detected");
            OnSocketDisconnected();
#if UNITY_WEBGL && !UNITY_EDITOR
        JSManager.SendCustomMessage("session_expired");
#endif
        }
        else
        {

            if (popupManager != null)
            {
                popupManager.ShowServerError(err.message);
            }
#if UNITY_WEBGL && !UNITY_EDITOR
        JSManager.SendCustomMessage("error");
#endif
        }
    }

    private void OnInitReceived(string jsonData)
    {
        Debug.Log($"[SocketIO] Init received: {jsonData}");

        try
        {
            var initData = JsonConvert.DeserializeObject<InitData>(jsonData);
            var gameConfig = InitDataConverter.ConvertToGameConfig(initData);
            var playerData = InitDataConverter.ConvertToPlayerData(initData.player);
            var initialMatrix = GenerateRandomMatrix(gameConfig);

            isInitialized = true;

            // Health-check pings start here rather than on connect. Pinging before init left a
            // waitingForPong that the server never answered, and PingRoutine's isInitialized gate
            // meant that stale flag was counted as a miss the instant this line ran — surfacing a
            // reconnection popup seconds into a perfectly healthy session.
            // StartPingRoutine stops any existing coroutine first, so a re-sent init is harmless.
            StartPingRoutine();
            SendPing();

            gameManager.OnInitDataReceived(gameConfig, playerData, initialMatrix);

            if (initData.jackpotData != null && initData.jackpotData.values != null && uiManager != null)
            {
                uiManager.UpdateJackpotDisplay(initData.jackpotData.values);
            }

            if (RaycastBlocker) RaycastBlocker.SetActive(false);

#if UNITY_WEBGL && !UNITY_EDITOR
            if (JSManager != null)
            {
                JSManager.SendCustomMessage("OnEnter");
            }
#endif
        }
        catch (Exception e)
        {
            Debug.LogError($"[SocketIO] Init parse failed: {e.Message}");
            gameManager.initializationFailed = true;
            if (popupManager != null)
            {
                popupManager.ShowServerError("Failed to parse game initialization data.");
            }
        }
    }

    private void OnResultReceived(string jsonData)
    {
        // Diamond Crush's spin results carry no "id" (AT's carried "ResultData"); every one has
        // payload.steps, so that marks a spin result. Anything else on this event is ignored.
        if (!jsonData.Contains("\"steps\":"))
        {
            return;
        }

        try
        {
            var serverResponse = JsonConvert.DeserializeObject<ServerSpinResponse>(jsonData);

            if (!serverResponse.success)
            {
                Debug.LogError("[SocketIO] Spin failed");
                return;
            }

            double currentBalance = gameManager.playerData.balance;
            double betAmount = gameManager.currentBetAmount;
            GameConfig gameConfig = gameManager.gameConfig;

            SpinResult result = InitDataConverter.ConvertServerResponseToSpinResult(
                serverResponse,
                currentBalance,
                betAmount,
                gameConfig
            );

            result.playerData.currentBetIndex = gameManager.currentBetIndex;

            // One line, not the whole result: a result runs to hundreds of thousands of characters.
            Debug.Log($"[SocketIO] Result received ({jsonData.Length} chars): {DescribeResult(result)}");

            gameManager.OnSpinResultReceived(result);
        }
        catch (Exception e)
        {
            // The start of the message, so a malformed one can be told apart without logging it whole.
            string start = jsonData.Length > 300 ? jsonData.Substring(0, 300) + " …" : jsonData;
            Debug.LogError($"[SocketIO] Result parse failed: {e.Message} ({jsonData.Length} chars: {start})");
        }
    }

    private void OnAnotherDevice(string data)
    {
        Debug.Log("[SocketIO] Another device login");

        if (popupManager != null)
        {
            popupManager.ShowAnotherDeviceError();
        }
    }

    private void OnBalanceSyncReceived(string jsonData)
    {
        Debug.Log($"[SocketIO] Balance Sync received: {jsonData}");

        try
        {
            var syncData = JsonConvert.DeserializeObject<BalanceSyncData>(jsonData);
            
            if (gameManager != null && gameManager.playerData != null)
            {
                gameManager.playerData.balance = syncData.balance;
                
                if (uiManager != null)
                {
                    uiManager.UpdateBalanceDisplay();
                }
            }
        }
        catch (Exception e)
        {
            Debug.LogError($"[SocketIO] Balance Sync parse failed: {e.Message}");
        }
    }

    private void OnJackpotSyncReceived(string jsonData)
    {
        Debug.Log($"[SocketIO] Jackpot Sync received: {jsonData}");

        try
        {
            var syncData = JsonConvert.DeserializeObject<JackpotSyncData>(jsonData);

            if (syncData != null && syncData.values != null && uiManager != null)
            {
                uiManager.UpdateJackpotDisplay(syncData.values);
            }
        }
        catch (Exception e)
        {
            Debug.LogError($"[SocketIO] Jackpot Sync parse failed: {e.Message}");
        }
    }

    #endregion

    internal void SetRaycastBlocker(bool active)
    {
        if (RaycastBlocker != null) RaycastBlocker.SetActive(active);
    }

    #region Focus / Background Timeout
    internal void HandleFocusChange(bool focus)
    {
        hasFocus = focus;

        if (!focus)
        {
            focusLostTime = Time.time;
            if (focusCheckRoutine == null && !isExiting && !isDestroyed)
                focusCheckRoutine = StartCoroutine(FocusTimeoutCheck());
        }
        else
        {
            if (focusCheckRoutine != null)
            {
                StopCoroutine(focusCheckRoutine);
                focusCheckRoutine = null;
            }
        }
    }

    private IEnumerator FocusTimeoutCheck()
    {
        while (!hasFocus && !isExiting && !isDestroyed)
        {
            if (Time.time - focusLostTime >= maxBackgroundTime)
            {
                Debug.LogWarning("[SOCKET] Background timeout — closing connection");
                isConnected = false;
                StopPingRoutine();

                if (socketManager != null)
                {
                    try { socketManager.Close(); }
                    catch (Exception e) { Debug.LogWarning($"[SOCKET] Focus close error: {e.Message}"); }
                }

                if (popupManager != null)
                {
                    popupManager.ShowDisconnectionPopup();
                }

                focusCheckRoutine = null;
                yield break;
            }

            yield return new WaitForSecondsRealtime(1f);
        }

        focusCheckRoutine = null;
    }
    #endregion

    #region Ping/Pong Health Check

    private void StartPingRoutine()
    {
        if (pingCoroutine != null)
            StopCoroutine(pingCoroutine);

        pingCoroutine = StartCoroutine(PingRoutine());
    }

    private void StopPingRoutine()
    {
        if (pingCoroutine != null)
        {
            StopCoroutine(pingCoroutine);
            pingCoroutine = null;
        }
    }

    private IEnumerator PingRoutine()
    {
        while (isConnected)
        {
            yield return new WaitForSeconds(PING_INTERVAL);

            if (waitingForPong && isInitialized)
            {
                missedPongs++;

                if (missedPongs >= MAX_MISSED_PONGS)
                {
                    Debug.LogWarning("[SocketIO] Max pongs missed - disconnecting");
                    OnSocketDisconnected();
                    yield break;
                }

                if (missedPongs >= 1 && popupManager != null)
                {
                    popupManager.ShowReconnectionPopup(missedPongs, MAX_MISSED_PONGS);
                }
            }

            SendPing();
        }
    }

    private void SendPing()
    {
        if (gameSocket != null && isConnected)
        {
            pingSendTime = Time.realtimeSinceStartup;
            waitingForPong = true;
            gameSocket.Emit("ping");

            if (enablePingDebug)
            {
                Debug.Log($"[SocketIO] Ping sent at {pingSendTime:F3}s");
            }
        }
    }

    private void OnPongReceivedNoArgs()
    {
        OnPongReceived(string.Empty);
    }

    private void OnPongReceived(string data)
    {
        waitingForPong = false;
        lastPongTime = Time.time;

        if (pingSendTime > 0f)
        {
            float rtt = Time.realtimeSinceStartup - pingSendTime;
            int pingMs = Mathf.Max(1, Mathf.RoundToInt(rtt * 1000f));
            if (uiManager != null)
            {
                uiManager.UpdatePingDisplay(pingMs);
            }

            if (enablePingDebug)
            {
                Debug.Log($"[SocketIO] Pong received | Latency: {pingMs} ms");
            }
        }

        if (missedPongs > 0)
        {
            missedPongs = 0;

            if (popupManager != null)
            {
                popupManager.CloseReconnectionPopup();
            }
        }
    }

    #endregion

    #region Spin Request

    // betIndex is the only thing the server needs. There is deliberately no free-spin flag: the
    // server tracks round state itself and reports it back on the response, so a client-side idea of
    // whether this spin is free has no business being sent. An isFreeSpin parameter was carried here
    // unused through the conversion and has now been dropped.
    internal void SendSpinRequest(int betIndex)
    {
        Debug.Log($"[SocketIO] Spin request: betIndex={betIndex}");

        var request = new SpinRequest
        {
            type = "SPIN",
            payload = new SpinPayload
            {
                betIndex = betIndex
            }
        };

        string json = JsonUtility.ToJson(request);
        gameSocket.Emit("request", json);
    }


    #endregion

    #region Jackpot Open Request

    // Debounce shared by all four tiers, not one per tier: only one platform overlay can be open,
    // so a click on any tier locks the rest out until ResetJackpotOpen fires.
    private bool JackpotOpen;

    /// <summary>
    /// Asks the platform to open its jackpot overlay for one tier. Fire-and-forget: the server
    /// sends no direct reply, and any resulting value change arrives on jackpot:sync as usual.
    /// </summary>
    internal void SendJackpotOpen(JackpotTier tier)
    {
        if (JackpotOpen) return;

        JackpotOpen = true;

        var request = new JackpotOpenRequest
        {
            type = "JACKPOT_OPEN",
            payload = new JackpotOpenPayload
            {
                tier = ToTierString(tier)
            }
        };

        string json = JsonConvert.SerializeObject(request);
        Debug.Log($"[SocketIO] Jackpot Open request: {json}");

        if (gameSocket != null)
        {
            gameSocket.Emit("request", json);
        }

        Invoke(nameof(ResetJackpotOpen), 1f);
    }

    private void ResetJackpotOpen()
    {
        JackpotOpen = false;
    }

    // Explicit rather than tier.ToString().ToLower(), so renaming an enum member can never silently
    // change what goes on the wire.
    private static string ToTierString(JackpotTier tier)
    {
        switch (tier)
        {
            case JackpotTier.Grand: return "grand";
            case JackpotTier.Major: return "major";
            case JackpotTier.Minor: return "minor";
            case JackpotTier.Mini:  return "mini";
            default:
                Debug.LogWarning($"[SocketIO] Unmapped jackpot tier '{tier}' — sending lowercased name.");
                return tier.ToString().ToLowerInvariant();
        }
    }

    #endregion



    #region Cleanup

    internal void CloseSocket()
    {
        if (isDestroyed) return;

        // Mark as intentional exit BEFORE closing so OnSocketDisconnected shows
        // the loading popup (with its animation) instead of the disconnect popup.
        isExiting = true;

        if (RaycastBlocker) RaycastBlocker.SetActive(true);

        StopPingRoutine();

        if (socketManager != null)
        {
            socketManager.Close();
            socketManager = null;
        }

        isConnected = false;

        // If the socket close does not fire OnSocketDisconnected (e.g. already disconnected),
        // still show the loading popup so the exit transition always looks clean.
        if (popupManager != null && !popupManager.IsLoadingPopupActive())
        {
            popupManager.ShowLoadingPopup(0f);
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        if (JSManager != null)
        {
            JSManager.SendCustomMessage("OnExit");
        }
#endif
    }

    private void OnDisable()
    {
        StopPingRoutine();
    }

    private void OnApplicationQuit()
    {
        isDestroyed = true;
    }

    private void OnDestroy()
    {
        isDestroyed = true;
        StopPingRoutine();

        if (socketManager != null)
        {
            socketManager.Close();
            socketManager = null;
        }
        isConnected = false;
    }

    #endregion
    // The one-line summary logged for each result: the server's own figures, nothing worked out.
    private static string DescribeResult(SpinResult result)
    {
        string game = result.isFreeGame ? "free game" : "base game";
        string limit = result.maxCascadesReached ? " (cascade limit)" : string.Empty;
        string summary = $"{game}, bet {result.totalBet}, {result.TumbleSteps.Count} screens{limit}, " +
                         $"meter {result.meterSlicesLit}, Bonus {result.bonusDestroyed}, win {result.winAmount}, " +
                         $"balance {result.playerData.balance}";

        FreeGamesData free = result.freeGames;
        if (free == null || !free.present) return summary;

        string awarded = free.triggered ? $", +{free.awarded} awarded" : string.Empty;
        string state = free.inFreeGames ? $"{free.remaining} of {free.total} left" : $"round over after {free.total}";
        return $"{summary} | free games: {state}{awarded}, round win {free.totalWin}";
    }

    // The board shown before the first spin, when no result exists yet. Column-major, like a
    // result's converted matrix: matrix[col][row]. Random, within three limits (owner, 2026-12-09):
    //   - no wilds and no Bonus: a special only ever appears where the backend placed it, and a
    //     placeholder Bonus would count towards nothing;
    //   - no ready-made Matching Group: no symbol connects (horizontally / vertically) to
    //     minGroupSize or more of its kind, so the idle board never shows a match that isn't paid.
    // Premium10X is allowed. The pool and the sizes come from the init, so this follows the symbol
    // table if it changes.
    private List<List<int>> GenerateRandomMatrix(GameConfig config)
    {
        int columns = config.reelCount;
        int rows = config.rowCount;
        int groupSize = config.minGroupSize > 1 ? config.minGroupSize : 4;

        var pool = new List<int>();
        if (config.symbols != null)
        {
            foreach (SymbolInfo symbol in config.symbols)
            {
                if (!symbol.isWild && symbol.type != SymbolType.Bonus) pool.Add(symbol.id);
            }
        }

        var matrix = new List<List<int>>(columns);
        for (int col = 0; col < columns; col++)
        {
            var column = new List<int>(rows);
            for (int row = 0; row < rows; row++) column.Add(-1);
            matrix.Add(column);
        }

        // Each cell takes a symbol that keeps its group under the limit. Filled in order, a cell has
        // at most two placed neighbours, so with more than two symbols in the pool one always fits.
        var candidates = new List<int>(pool.Count);
        for (int col = 0; col < columns; col++)
        {
            for (int row = 0; row < rows; row++)
            {
                candidates.Clear();
                foreach (int id in pool)
                {
                    if (GroupSizeIfPlaced(matrix, col, row, id) < groupSize) candidates.Add(id);
                }

                List<int> from = candidates.Count > 0 ? candidates : pool;
                matrix[col][row] = from.Count > 0 ? from[UnityEngine.Random.Range(0, from.Count)] : 0;
            }
        }
        return matrix;
    }

    // The size of the group the symbol would make at (col, row): the cell itself plus every cell of
    // the same symbol already placed and connected to it horizontally or vertically.
    private static int GroupSizeIfPlaced(List<List<int>> matrix, int col, int row, int symbolId)
    {
        int columns = matrix.Count;
        int rows = matrix[col].Count;

        var seen = new HashSet<int> { col * rows + row };
        var open = new Stack<(int col, int row)>();
        open.Push((col, row));
        int size = 0;

        while (open.Count > 0)
        {
            var cell = open.Pop();
            size++;

            for (int i = 0; i < 4; i++)
            {
                int c = cell.col + (i == 0 ? -1 : i == 1 ? 1 : 0);
                int r = cell.row + (i == 2 ? -1 : i == 3 ? 1 : 0);
                if (c < 0 || c >= columns || r < 0 || r >= rows) continue;
                if (matrix[c][r] != symbolId || !seen.Add(c * rows + r)) continue;
                open.Push((c, r));
            }
        }
        return size;
    }
}


[Serializable]
public class AuthTokenData
{
    public string cookie;
    public string socketURL;
    public string nameSpace;
}

[Serializable]
public class BalanceSyncData
{
    public string userId;
    public string gameId;
    public double balance;
}