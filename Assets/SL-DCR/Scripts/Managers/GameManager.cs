using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class GameManager : MonoBehaviour
{
    [Header("References")]
    [SerializeField] internal SocketIOManager socketManager;
    [SerializeField] internal UIManager uiManager;
    [SerializeField] private PopupManager popupManager;
    // (AT) The reel board. No longer spun: the free games' AT presentation still calls it until
    // it is replaced (ToDo, "The free games", "Last: remove AT's code").
    [SerializeField] private SlotView slotView;
    [Tooltip("Diamond Crush's board (GridView): the drop-in of each game's first screen, then every screen.")]
    [SerializeField] private GridView gridView;
    [Tooltip("Diamond Crush's Pay Per Symbol meter (MeterView): one slice lit per destroyed symbol, empty again each game.")]
    [SerializeField] private MeterView meterView;
    [Tooltip("The Bonus tree right of the board (BonusTreeView): the burst penguins fly to it; it empties as each game starts.")]
    [SerializeField] private BonusTreeView bonusTreeView;
    [Tooltip("The free games' screen (FreeGameView) — the transition, the background's sprite swap, the top panel and TOTAL PRIZE.")]
    [SerializeField] private FreeGameView freeGameView;
    [Tooltip("Diamond Crush's free-games screens (FeaturePopupView): the board's wash, \"N / Free Games Awarded\", the left board, \"You Are Awesome! / Total Win\".")]
    [SerializeField] private FeaturePopupView featurePopupView;
    [Tooltip("The free games' layer over the board (FramesView) — the frames, their effect, the end orbs and their prizes.")]
    [SerializeField] private FramesView framesView;

    [Header("Free Games Timings (the free-games reference, 2026-12-24)")]
    [Tooltip("From the triggering game's end (or a retriggering free game's) to \"N / Free Games Awarded\"; the tree empties first. Reference: ~0.33 s.")]
    [SerializeField] private float freeGamesAwardedDelay = 0.33f;
    [Tooltip("From the awarded text gone to the first free game, which starts on its own (owner: no START).")]
    [SerializeField] private float firstFreeGameDelay = 0.5f;
    [Tooltip("From a free game's board settling to the next game (reference: about 0.5-1 s).")]
    [SerializeField] private float nextFreeGameDelay = 0.6f;
    [Tooltip("From the last free game's board settling to TAKE and \"You Are Awesome!\" (reference: ~0.35 s).")]
    [SerializeField] private float freeGamesEndDelay = 0.35f;

    // The big-win popup: on again (owner, 2026-11-20) with AT's big_win Spine — one tier, at
    // bigWinMultiplierThreshold. Base games only: Diamond Crush's free games show none (the reference
    // and the owner's description have none, 2026-12-24), and never on the trigger spin.
    private const bool BigWinPopupEnabled = true;

    [Header("Win Settings")]
    // Win / total bet at or above which the big-win popup plays. Serialized, so the scene's value is
    // the one that runs — this default only matters for a fresh component. Kept equal to the scene.
    // TODO (owner, 2026-11-23): the SCENE value is lowered to 0.1 for now so big wins come up while
    // testing — FIX LATER: set the scene back to the real threshold, 10x (this default already is).
    [SerializeField] private double bigWinMultiplierThreshold = 10;

    internal GameConfig gameConfig;
    internal PlayerData playerData;
    internal SpinResult lastResult;

    internal GameState currentState;
    internal SpinSpeed currentSpinSpeed;

    internal int currentBetIndex;
    internal double currentBetAmount;

    internal bool isAutoPlaying;
    internal int autoPlayTotalRounds;
    internal int autoPlayRemainingRounds;
    internal bool wasAutoPlayingBeforeFeature;
    internal int savedAutoPlayRemainingRounds;
    internal int savedAutoPlayTotalRounds;

    // The free games (FreeGames.md) — true from the trigger's hand-over to TAKE. The name is inherited
    // from the free-spins games; UIManager and SlotView read it.
    internal bool isInFreeSpins;
    // What the win box shows during the round: the free games' wins so far (the triggering game's not
    // included, owner), stepped up as each pay phase bursts and set to the server's totalWin as each
    // game ends.
    internal double freeSpinsRoundWin;
    // The games still to play before the next free game starts: the last result's remaining.
    private int freeGamesShownRemaining;

    // A feature holding the shown balance back while the server's already includes its pay: the free
    // games, for the whole round — the server credits each game as it is won, the player sees it all
    // at the end (ATFreeGamesBonus.md §8, §11.5 item 5).
    private bool balanceHeld;
    private double heldBalance;

    // The balance the UI shows. playerData always holds the true, server balance; this is the one
    // place a feature holds the display back.
    internal double DisplayBalance => balanceHeld ? heldBalance : playerData.balance;

    // What the shared button does in its FeatureStart / FeatureTake modes, set by the feature that
    // put it there and cleared on the press.
    private System.Action pendingFeatureStart;
    private System.Action pendingFeatureTake;

    internal bool isInitialized;
    internal bool initializationFailed;

    private Coroutine spinCoroutine;
    // OnPayPhaseDestroyed, made once: GridView calls it every pay phase.
    private System.Action<PayPhase> onPayPhaseDestroyed;
    // The base game's running win: the server's pay-phase wins shown so far this spin, in the win box
    // as each phase bursts (the reference video, owner 2026-12-22). The server's grandTotalWin replaces
    // it once the board settles.
    private double spinRunningWin;
    private bool stopRequested;
    private bool waitingForSpecialWin;

    #region Initialization

    private void Start()
    {
        onPayPhaseDestroyed = OnPayPhaseDestroyed;
        currentState = GameState.Initializing;
        currentSpinSpeed = SpinSpeed.Normal;
        isInitialized = false;
        initializationFailed = false;
    }

    internal void OnInitDataReceived(GameConfig config, PlayerData player, List<List<int>> initialMatrix)
    {
        gameConfig = config;
        playerData = player;
        currentBetIndex = playerData.currentBetIndex;
        UpdateBetAmount();

        // The board takes its size from the init, then shows the opening board at once.
        if (gridView != null)
        {
            gridView.Configure(gameConfig);
            gridView.SetQuickSpinMode(IsQuickBoard());
            gridView.InitializeInitialGrid(InitDataConverter.ToBoard(initialMatrix, gameConfig.reelCount, gameConfig.rowCount));
        }

        // The meter takes its sections from the init and starts empty.
        if (meterView != null)
        {
            meterView.Configure(gameConfig);
            meterView.ShowSectionValues(currentBetAmount);
        }

        // The tree's labels come from the init's award table; it starts empty.
        if (bonusTreeView != null)
        {
            bonusTreeView.Configure(gameConfig);
            bonusTreeView.SetQuickSpinMode(IsQuickBoard());
        }
        // A burst penguin leaves its cell for the tree — only when there is a tree to fly to.
        if (gridView != null) gridView.SetPenguinLeaves(bonusTreeView != null ? OnPenguinLeaves : null);

        isInitialized = true;
        currentState = GameState.Idle;

        // The feature views start in the base game's look whatever the scene was saved with: base
        // background, no top panel, no popups, no frames or orbs.
        if (freeGameView != null) freeGameView.ResetToBaseGame();
        if (featurePopupView != null) featurePopupView.HideImmediate();
        if (framesView != null)
        {
            framesView.Configure(gameConfig.reelCount);
            // The end orbs play the jewel Spines, which SlotView owns (owner, 2026-11-19).
            if (slotView != null) framesView.SetOrbSpines(slotView.BlueOrbSpine, slotView.PurpleOrbSpine, slotView.YellowOrbSpine);
            framesView.ResetAll();
        }
        if (slotView != null) slotView.SetFreeGamesFiller(false);

        uiManager.OnGameInitialized();
    }

    #endregion

    #region Bet Management

    internal void IncreaseBet()
    {
        if (!CanChangeBet()) return;

        int maxIndex = gameConfig.availableBets.Count - 1;
        int nextIndex = currentBetIndex + 1;
        if (nextIndex > maxIndex)
        {
            nextIndex = 0;
        }

        if (nextIndex == maxIndex)
        {
            AudioManager.Instance?.PlayMaxBetReached();
        }
        else
        {
            AudioManager.Instance?.PlayBetPlusMinus();
        }

        SetBetIndex(nextIndex);
    }

    internal void DecreaseBet()
    {
        if (!CanChangeBet()) return;

        int maxIndex = gameConfig.availableBets.Count - 1;
        int nextIndex = currentBetIndex - 1;
        if (nextIndex < 0)
        {
            nextIndex = maxIndex;
        }

        if (nextIndex == maxIndex)
        {
            AudioManager.Instance?.PlayMaxBetReached();
        }
        else
        {
            AudioManager.Instance?.PlayBetPlusMinus();
        }

        SetBetIndex(nextIndex);
    }

    // The bet is fixed for a whole feature. Between free spins the state is briefly Idle, so Idle alone
    // doesn't keep it out — and a bet changed mid-round would shift the big-win threshold for spins
    // the player already started at the old bet. The locked buttons stop it in practice; this is the
    // guard behind them.
    private bool CanChangeBet()
    {
        if (currentState != GameState.Idle || isAutoPlaying) return false;
        if (isInFreeSpins) return false;
        return gameConfig != null && gameConfig.availableBets != null && gameConfig.availableBets.Count > 0;
    }

    internal void SetBetIndex(int index)
    {
        currentBetIndex = index;
        UpdateBetAmount();
        uiManager.UpdateBetDisplay();
        if (meterView != null) meterView.ShowSectionValues(currentBetAmount);
        if (slotView != null) slotView.OnBetChanged();
    }

    private void UpdateBetAmount()
    {
        currentBetAmount = gameConfig.availableBets[currentBetIndex];
    }

    #endregion

    #region Spin Control
    
    internal void RequestSpin()
    {
        if (currentState != GameState.Idle) return;
        if (!socketManager.isConnected) return;

        double totalPay = GetTotalPay();
        if (!isInFreeSpins && playerData.balance < totalPay)
        {
            if (popupManager != null)
            {
                popupManager.ShowInsufficientFundsError();
            }
            return;
        }

        StartSpin();
    }

    // STOP while waiting for the result (Spinning) or while the board plays (Stopping): the columns
    // all land together, as a normal spin ends (GridView.RequestSlamStop). It is for the landing only
    // (owner, 2026-12-23): the wins and the meter then play at their normal pace, and a press once
    // the board is down does nothing. A press before the result is kept and applied as the board
    // starts.
    internal void RequestStop()
    {
        if (currentState == GameState.Spinning || currentState == GameState.Stopping)
        {
            if (isAutoPlaying)
            {
                StopAutoPlay();
            }
            // Free spins included: STOP slams the current free game's board, exactly as in the base
            // game (owner). It does not stop the round — the next free game still follows.
            else
            {
                stopRequested = true;
                uiManager.SetSpinStopButtonStates(isSpinningState: true, isInteractable: false);
                if (currentState == GameState.Stopping)
                {
                    if (gridView != null) gridView.RequestSlamStop();
                }
            }
        }
    }

    private void StartSpin()
    {
        if (lastResult != null)
        {
            ProcessSpinResult();
        }

        lastResult = null;
        currentState = GameState.Spinning;
        stopRequested = false;

        // Deduct total pay from balance on spin start (except in free spins, which the server plays
        // for free — the triggering spin was the paid one).
        if (!isInFreeSpins)
        {
            playerData.balance -= GetTotalPay();
            if (playerData.balance < 0) playerData.balance = 0;
        }

        uiManager.OnSpinStarted();

        // The tree empties as every game starts, free games included (FreeGames.md decision 6; in the
        // base game, owner 2026-12-24): its penguins vanish and the blue drains.
        if (bonusTreeView != null) bonusTreeView.Clear();

        // A free game: the left board's count drops as it starts — the games left after this one,
        // the remaining its result will carry (FreeGames.md decision 8; 0 on the last game).
        if (isInFreeSpins && featurePopupView != null) featurePopupView.SetRemaining(Mathf.Max(0, freeGamesShownRemaining - 1));

        // The board spins at once, streaming filler while the result is on its way; it lands in
        // SpinRoutine once the result is in.
        if (gridView != null)
        {
            gridView.ResetSlamStop();
            gridView.BeginSpin();
        }

        socketManager.SendSpinRequest(currentBetIndex);

        if (spinCoroutine != null)
            StopCoroutine(spinCoroutine);
        spinCoroutine = StartCoroutine(SpinRoutine());
    }

    // Diamond Crush's game (GameExplanation.md §4): the board is already spinning (StartSpin); wait
    // for the result; the board lands the first screen; then every screen in turn — its pay phases,
    // then the fall and refill (GridView.PlayTumbleStepSequence). The view reports each part's end;
    // nothing here waits on a duration of its own.
    private IEnumerator SpinRoutine()
    {
        while (lastResult == null)
        {
            yield return null;
        }

        currentState = GameState.Stopping;
        SpinResult result = lastResult;
        spinRunningWin = 0;
        penguinsSentThisGame = 0;

        // The meter starts empty as the new board drops in, its values at the bet the server played
        // (in a free game, the triggering game's bet).
        if (meterView != null)
        {
            meterView.ResetMeter();
            meterView.ShowSectionValues(result.meterBet);
        }

        if (gridView != null)
        {
            if (stopRequested) gridView.RequestSlamStop();

            yield return gridView.PlayInitialDropSequence(result.InitialMatrix);

            for (int i = 0; i < result.TumbleSteps.Count; i++)
            {
                yield return gridView.PlayTumbleStepSequence(result.TumbleSteps[i], onPayPhaseDestroyed);
            }
        }

        // The tree took one penguin per destroyed Bonus cell: it should end on the server's count.
        if (bonusTreeView != null && gridView != null && penguinsSentThisGame != result.bonusDestroyed)
        {
            Debug.LogWarning($"[GameManager] {penguinsSentThisGame} penguins flew to the tree but the server counts {result.bonusDestroyed} Bonus destroyed this game.");
        }

        // The last cascade is over: the meter empties, every label back on the normal font (owner,
        // 2026-12-24 — it used to stay lit until the next spin).
        if (meterView != null) meterView.ResetMeter();

        OnBoardSettled();
    }

    private System.Action cachedReleaseFall;
    private int penguinsSentThisGame;

    // A penguin has burst (GridView, as its cell bursts: a destroyed Bonus cell — counting them gives
    // the server's bonusDestroyed, FreeGames.md): it flies to the tree, and the board's next fall
    // waits until it has landed (FreeGames.md decision 5).
    private void OnPenguinLeaves(Vector3 cellCentre, float cellHeight)
    {
        if (bonusTreeView == null || gridView == null) return;
        penguinsSentThisGame++;
        if (cachedReleaseFall == null) cachedReleaseFall = gridView.ReleaseFall;
        gridView.HoldFall();
        bonusTreeView.AddPenguin(cellCentre, cellHeight, cachedReleaseFall);
    }

    // A pay phase's cells burst: the meter lights up to the server's slice count after it, and the win
    // box steps up by the phase's win (the server's) — in the base game this game's win, in the free
    // games the round's running total.
    private void OnPayPhaseDestroyed(PayPhase phase)
    {
        if (phase == null) return;
        if (meterView != null) meterView.LightTo(phase.MeterSlicesAfter);

        if (phase.Win <= 0) return;
        if (isInFreeSpins)
        {
            freeSpinsRoundWin += phase.Win;
            uiManager.SetWinDisplay(freeSpinsRoundWin);
        }
        else
        {
            spinRunningWin += phase.Win;
            uiManager.SetWinDisplay(spinRunningWin);
        }
    }

    private void OnBoardSettled()
    {
        // Safety net: the board's last column cuts the spin loop as it lands, but not after a slam
        // stop. No-ops when already stopped.
        AudioManager.Instance?.StopSpinLoop();

        // The running win ends on the server's own figure (a difference is logged, never kept).
        if (!isInFreeSpins && lastResult != null && spinRunningWin > 0)
        {
            if (System.Math.Abs(spinRunningWin - lastResult.winAmount) > 0.005)
            {
                Debug.LogWarning($"[GameManager] The pay phases' wins add up to {spinRunningWin:0.00} but the server's grandTotalWin is {lastResult.winAmount:0.00} — showing the server's.");
            }
            uiManager.SetWinDisplay(lastResult.winAmount);
        }

        if (lastResult != null)
        {
            playerData = new PlayerData
            {
                balance = lastResult.playerData != null ? lastResult.playerData.balance : 0,
                currentBetIndex = lastResult.playerData != null ? lastResult.playerData.currentBetIndex : currentBetIndex
            };
        }

        // Every screen has played: the board is the end board. Anything that has to alter it before
        // the outcome is presented belongs BEFORE PresentSpinOutcome.
        PresentSpinOutcome();
    }

    // Everything that happens once the board is final.
    private void PresentSpinOutcome()
    {
        // A free game plays its own outcome: frames, wins, a retrigger, then the next game or the end.
        if (isInFreeSpins)
        {
            StartCoroutine(PlayFreeGame(lastResult));
            return;
        }

        // A base-game spin that triggers the free games hands the game over to the bonus.
        if (IsFreeGamesTrigger(lastResult))
        {
            StartCoroutine(PlayFreeGamesTrigger(lastResult));
            return;
        }

        // The screens have already shown the wins, phase by phase; what is left is the win box (the
        // server's grandTotalWin) and the big win.
        if (lastResult != null && lastResult.winAmount > 0)
        {
            double totalPay = GetTotalPay();
            double multiplier = totalPay > 0 ? (lastResult.winAmount / totalPay) : 0;

            // The base game's big win. The free games never come through here (PlayFreeGame).
            if (IsBigWin(multiplier))
            {
                uiManager.DisableControlsDuringWinAnimation();
                currentState = GameState.Idle;
                StartCoroutine(TriggerWinPopupWithDelay(0f, lastResult));
                OnWinAnimationComplete();
            }
            else
            {
                uiManager.OnSpinStopping(lastResult);
                uiManager.EnableControlsAfterWinAnimation();
                uiManager.OnSpinCompleted(lastResult);
                currentState = GameState.Idle;
                OnWinAnimationComplete();
            }
        }
        else
        {
            uiManager.OnSpinStopping(lastResult);
            currentState = GameState.Idle;
            OnWinAnimationComplete();
        }
    }

    // Whether a base-game win of this many times the total bet gets the big-win popup: never while it
    // is switched off. The free games show none.
    private bool IsBigWin(double multiplier)
    {
        return BigWinPopupEnabled && !isInFreeSpins && multiplier >= bigWinMultiplierThreshold;
    }

    private IEnumerator TriggerWinPopupWithDelay(float delay, SpinResult result)
    {
        double totalPay = GetTotalPay();
        double multiplier = totalPay > 0 ? (result.winAmount / totalPay) : 0;
        if (multiplier < bigWinMultiplierThreshold)
        {
            waitingForSpecialWin = false;
            yield break;
        }

        waitingForSpecialWin = true;

        yield return new WaitForSeconds(delay);

        if (lastResult == result && multiplier >= bigWinMultiplierThreshold)
        {
            uiManager.TriggerBigWinPopup(result, () =>
            {
                waitingForSpecialWin = false;
            });
        }
        else
        {
            waitingForSpecialWin = false;
        }
    }

    private void OnWinAnimationComplete()
    {
        if (lastResult != null)
        {
            double totalPay = GetTotalPay();
            double multiplier = totalPay > 0 ? (lastResult.winAmount / totalPay) : 0;

            // Only update UI here if it wasn't already updated in PresentSpinOutcome — a big win.
            if (IsBigWin(multiplier))
            {
                uiManager.OnSpinStopping(lastResult);
            }
        }

        StartCoroutine(ProcessSpecialFeaturesAfterWin());
    }

    private IEnumerator ProcessSpecialFeaturesAfterWin()
    {
        // Wait for special win popup to finish before starting special features
        while (waitingForSpecialWin || uiManager.IsSpecialWinActive)
        {
            yield return null;
        }

        ResumeAfterSpecialFeature();
    }

    // The base game's way on after a spin. The free games never come through here — PlayFreeGame
    // carries the bonus on itself.
    private void ResumeAfterSpecialFeature()
    {
        if (isAutoPlaying)
        {
            StartCoroutine(DelayBeforeNextRound());
        }
        else
        {
            ProcessSpinResult();
        }
    }

    private IEnumerator DelayBeforeNextRound()
    {
        float delayTime = currentSpinSpeed == SpinSpeed.QuickSpin ? 0.3f : 0.5f;
        yield return new WaitForSeconds(delayTime);

        // Wait for special win popup using the flag and active state
        while (waitingForSpecialWin || uiManager.IsSpecialWinActive)
        {
            yield return null;
        }

        ProcessSpinResult();
    }

    internal void OnSpinResultReceived(SpinResult result)
    {
        lastResult = result;

        // SpinRoutine picks it up and plays the board. The free games read their figures once every
        // screen has played (PlayFreeGame).
    }

    private void ProcessSpinResult()
    {
        playerData = lastResult.playerData;

        uiManager.OnSpinCompleted(lastResult);

        // This is where a round is advanced. A feature added here should end its round on the server's own "still active" flag, never on
        // a spins-remaining counter reaching zero — a round can close on the very spin that reset its
        // counter, so the two do not agree.
        lastResult = null;

        if (isAutoPlaying)
        {
            if (autoPlayTotalRounds != -1)
            {
                autoPlayRemainingRounds--;
            }

            uiManager.UpdateAutoPlayCount();

            if (autoPlayTotalRounds != -1 && autoPlayRemainingRounds <= 0)
            {
                currentState = GameState.Idle;
                StopAutoPlay();
            }
            else
            {
                // Before requesting the next spin, verify the player can still afford it.
                // If not, stop autoplay (restores all UI) then show the popup.
                double totalPay = GetTotalPay();
                if (playerData.balance < totalPay)
                {
                    currentState = GameState.Idle;
                    StopAutoPlay();
                    if (popupManager != null) popupManager.ShowInsufficientFundsError();
                }
                else
                {
                    currentState = GameState.Idle;
                    RequestSpin();
                }
            }
        }
        else
        {
            currentState = GameState.Idle;
        }
    }

    #endregion

    #region Spin Speed Control

    internal void SetSpinSpeed(SpinSpeed speed)
    {
        currentSpinSpeed = speed;
        if (gridView != null) gridView.SetQuickSpinMode(IsQuickBoard());
        if (bonusTreeView != null) bonusTreeView.SetQuickSpinMode(IsQuickBoard());
    }

    // The board has two paces (Sweet Bonanza's): normal, and quick for Turbo and Quick Spin alike.
    private bool IsQuickBoard()
    {
        return currentSpinSpeed != SpinSpeed.Normal;
    }

    #endregion



    #region Auto Play

    internal void StartAutoPlay(int rounds)
    {
        if (currentState != GameState.Idle) return;

        // Check balance BEFORE locking any UI — if insufficient, show popup and bail.
        double totalPay = GetTotalPay();
        if (playerData.balance < totalPay)
        {
            if (popupManager != null) popupManager.ShowInsufficientFundsError();
            return;
        }

        isAutoPlaying = true;
        autoPlayTotalRounds = rounds;
        autoPlayRemainingRounds = rounds;
        wasAutoPlayingBeforeFeature = false;

        uiManager.OnAutoPlayStarted();
        RequestSpin();
    }

    internal void StopAutoPlay()
    {
        isAutoPlaying = false;
        autoPlayRemainingRounds = 0;
        wasAutoPlayingBeforeFeature = false;

        uiManager.OnAutoPlayStopped();

        // (AT's line cycle, replayed here after autoplay, is gone: Diamond Crush has no win lines to
        // cycle — its screens show every win as they play.)
    }

    internal bool ShouldResumeAutoPlay()
    {
        return wasAutoPlayingBeforeFeature && (savedAutoPlayTotalRounds == -1 || savedAutoPlayRemainingRounds > 0);
    }

    internal void ResumeAutoPlay()
    {
        if (!ShouldResumeAutoPlay()) return;

        int remaining = savedAutoPlayRemainingRounds;
        int total = savedAutoPlayTotalRounds;
        wasAutoPlayingBeforeFeature = false;

        if (currentState != GameState.Idle) return;

        double totalPay = GetTotalPay();
        if (playerData.balance < totalPay)
        {
            if (popupManager != null) popupManager.ShowInsufficientFundsError();
            return;
        }

        isAutoPlaying = true;
        autoPlayTotalRounds = total;
        autoPlayRemainingRounds = remaining;

        uiManager.OnAutoPlayStarted();
        RequestSpin();
    }

    #endregion

    #region Feature Buttons

    // Routed here by UIManager's FeatureStart mode. The feature that showed START set the callback.
    internal void OnFeatureStartPressed()
    {
        var callback = pendingFeatureStart;
        pendingFeatureStart = null;
        callback?.Invoke();
    }

    // Routed here by UIManager's FeatureTake mode. The feature that showed TAKE set the callback.
    internal void OnFeatureTakePressed()
    {
        var callback = pendingFeatureTake;
        pendingFeatureTake = null;
        callback?.Invoke();
    }

    // A feature parks autoplay for its whole length: Start and Take are the player's to press. The
    // trigger spin never reaches ProcessSpinResult's per-round decrement, so it is counted here.
    // StopAutoPlay clears the resume flag, so it is set after.
    private void SuspendAutoPlayForFeature()
    {
        if (!isAutoPlaying) return;

        int prevTotal = autoPlayTotalRounds;
        int prevRemaining = autoPlayRemainingRounds;

        StopAutoPlay();

        wasAutoPlayingBeforeFeature = true;
        savedAutoPlayTotalRounds = prevTotal;
        savedAutoPlayRemainingRounds = (prevTotal != -1) ? (prevRemaining - 1) : -1;
    }

    #endregion

    #region Free Games

    // Diamond Crush's free games (FreeGames.md, as the free-games reference — measured frame by frame,
    // 2026-12-24). GameManager runs the sequence; FeaturePopupView, BonusTreeView and the board show it
    // and call back. Every figure shown is the server's (payload.freeGames). No music or sound yet
    // (owner, 2026-12-24); no background change until its art comes.

    // A base game that awarded free games.
    private bool IsFreeGamesTrigger(SpinResult result)
    {
        if (isInFreeSpins || result == null || result.freeGames == null) return false;
        return result.freeGames.present && result.freeGames.triggered;
    }

    // The trigger, once the triggering game's last cascade is over (its penguins on the tree):
    //  1. the game is the round's: the buttons locked, the balance held as it is now (the triggering
    //     game's win already in it — the round's total won't include it, owner), no big win;
    //  2. the tree empties (its penguins vanish, the blue drains);
    //  3. "N / Free Games Awarded" grows in with the board's wash; once it is up the left board fades
    //     in showing N; it holds, then shrinks away as the wash goes;
    //  4. the first free game starts on its own (owner: no START).
    private IEnumerator PlayFreeGamesTrigger(SpinResult result)
    {
        FreeGamesData award = result.freeGames;
        BeginFeatureSession(result);

        heldBalance = playerData != null ? playerData.balance : 0;
        balanceHeld = true;
        uiManager.UpdateBalanceDisplay();

        isInFreeSpins = true;
        freeSpinsRoundWin = 0;
        freeGamesShownRemaining = award.remaining;

        if (bonusTreeView != null) bonusTreeView.Clear();
        yield return new WaitForSeconds(freeGamesAwardedDelay);

        int remaining = award.remaining;
        yield return ShowGamesAwarded(award.awarded, () =>
        {
            if (featurePopupView != null) featurePopupView.ShowRemainingBoard(remaining);
        });

        yield return new WaitForSeconds(firstFreeGameDelay);
        StartNextFreeGame();
    }

    // The next free game, on its own. The win box shows the round's total so far (0 before the first:
    // the triggering game's win goes as the round starts).
    private void StartNextFreeGame()
    {
        lastResult = null;
        currentState = GameState.Idle;
        uiManager.SetWinDisplay(freeSpinsRoundWin);
        RequestSpin();
    }

    // One free game, once its last cascade is over (it played like a base game: the meter, the
    // penguins, the win box stepping up):
    //  1. the win box lands on the server's total so far;
    //  2. a retrigger: the tree empties and "N / Free Games Awarded" shows again — the left board
    //     stays, its count taking the new games (owner);
    //  3. the next game after a short pause — or, after the last, the end.
    private IEnumerator PlayFreeGame(SpinResult result)
    {
        currentState = GameState.ShowingWin;
        uiManager.SetSpinStopButtonStates(isSpinningState: false, isInteractable: false);

        FreeGamesData game = result != null ? result.freeGames : null;
        if (game == null || !game.present)
        {
            // Should never happen inside the round. Ending it is the one safe reading: the total
            // shows what has been shown so far, the balance the server's.
            Debug.LogError("[GameManager] A free game's result carried no freeGames block — ending the round.");
            lastResult = null;
            yield return PlayFreeGamesEnd(null);
            yield break;
        }

        // 1. The server's total is the one that counts.
        if (System.Math.Abs(freeSpinsRoundWin - game.totalWin) > 0.005)
        {
            Debug.LogWarning($"[GameManager] Free games: the pay phases add up to {freeSpinsRoundWin:0.00} but the server's total so far is {game.totalWin:0.00} — showing the server's.");
        }
        freeSpinsRoundWin = game.totalWin;
        uiManager.SetWinDisplay(freeSpinsRoundWin);

        // 2. A retrigger (the cap can leave it awarding none: then it plays as an ordinary game).
        if (game.triggered && game.awarded > 0)
        {
            if (bonusTreeView != null) bonusTreeView.Clear();
            yield return new WaitForSeconds(freeGamesAwardedDelay);

            int withNew = game.remaining;
            yield return ShowGamesAwarded(game.awarded, () =>
            {
                if (featurePopupView != null) featurePopupView.SetRemaining(withNew);
            });
        }

        freeGamesShownRemaining = game.remaining;
        if (featurePopupView != null) featurePopupView.SetRemaining(game.remaining);
        lastResult = null;
        uiManager.UpdateBalanceDisplay();

        // 3. On.
        if (game.isCompleted || !game.inFreeGames)
        {
            yield return PlayFreeGamesEnd(game);
            yield break;
        }

        yield return new WaitForSeconds(nextFreeGameDelay);
        StartNextFreeGame();
    }

    // The end, after the last free game:
    //  1. the button turns to TAKE and "You Are / Awesome! / total / Total Win" grows in with the wash
    //     (the total: the server's totalFreeGamesWin, the triggering game's win not added — owner);
    //     the tree empties as it is up; the balance is still held, the left board shows 0;
    //  2. TAKE: the balance takes the round's pay, the win box goes back to GOOD LUCK! and the button to
    //     SPIN at once; the total, the wash and the left board fade out. The last free game's board stays.
    // last is null only when the round has to end without its last result.
    private IEnumerator PlayFreeGamesEnd(FreeGamesData last)
    {
        currentState = GameState.ShowingWin;
        uiManager.SetSpinStopButtonStates(isSpinningState: false, isInteractable: false);

        if (last != null) freeSpinsRoundWin = last.totalWin;
        uiManager.SetWinDisplay(freeSpinsRoundWin);

        yield return new WaitForSeconds(freeGamesEndDelay);

        bool taken = false;
        pendingFeatureTake = () => taken = true;
        uiManager.SetSpinButtonMode(UIManager.SpinButtonMode.FeatureTake);

        if (featurePopupView != null)
        {
            featurePopupView.ShowTotal(freeSpinsRoundWin, () =>
            {
                if (bonusTreeView != null) bonusTreeView.Clear();
            });
        }
        else if (bonusTreeView != null)
        {
            bonusTreeView.Clear();
        }

        yield return new WaitUntil(() => taken);

        // The hand-back: the hold is off, the balance shown is the server's again.
        isInFreeSpins = false;
        balanceHeld = false;
        freeSpinsRoundWin = 0;
        freeGamesShownRemaining = 0;
        lastResult = null;

        uiManager.UpdateBalanceDisplay();
        uiManager.SetSpinButtonMode(UIManager.SpinButtonMode.Spin);
        uiManager.SetFeatureButtonLock(false);
        if (featurePopupView != null) featurePopupView.HandBack();
        currentState = GameState.Idle;

        if (ShouldResumeAutoPlay())
        {
            ResumeAutoPlay();
        }
    }

    // "N / Free Games Awarded"; onUp runs once it is up, and this returns once it has gone.
    private IEnumerator ShowGamesAwarded(int games, System.Action onUp)
    {
        if (featurePopupView == null)
        {
            onUp?.Invoke();
            yield break;
        }

        bool closed = false;
        featurePopupView.ShowGamesAwarded(games, onUp, () => closed = true);
        yield return new WaitUntil(() => closed);
    }

    #endregion

    #region Feature Session

    // The game is the feature's from here: ShowingWin before autoplay is parked, so StopAutoPlay doesn't
    // start a line walk under it; the buttons locked, Spin greyed. Autoplay or not, a feature waits for
    // the player (owner); it resumes at the hand-back.
    //
    // The spin is closed out here: left in lastResult, a later StartSpin would hand it to
    // ProcessSpinResult — which, once a round has been entered, would schedule a second spin.
    private void BeginFeatureSession(SpinResult result)
    {
        currentState = GameState.ShowingWin;
        SuspendAutoPlayForFeature();
        uiManager.SetFeatureButtonLock(true);
        uiManager.SetSpinStopButtonStates(isSpinningState: false, isInteractable: false);

        if (result.playerData != null) playerData = result.playerData;
        lastResult = null;
    }

    #endregion

    #region Connection Events

    internal void OnDisconnected()
    {
        if (spinCoroutine != null)
        {
            StopCoroutine(spinCoroutine);
            spinCoroutine = null;
        }

        wasAutoPlayingBeforeFeature = false;
        if (isAutoPlaying)
        {
            StopAutoPlay();
        }

        currentState = GameState.Idle;
        // Note: The disconnection popup is shown by SocketIOManager.OnSocketDisconnected()
        // to avoid duplicates. GameManager only cleans up state here.
    }

    internal void ExitGame()
    {
        socketManager.CloseSocket();

    }

    #endregion

    #region Helper Methods

    internal double GetTotalPay()
    {
        double activeLine = (gameConfig != null && gameConfig.activeLine > 0) ? gameConfig.activeLine : 20;
        return currentBetAmount * activeLine;
    }

    internal bool IsSpinning()
    {
        return currentState == GameState.Spinning || currentState == GameState.Stopping;
    }

    #endregion
}