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
    [Tooltip("The free games' screen (FreeGameView) — the transition, the background's sprite swap, the top panel and TOTAL PRIZE.")]
    [SerializeField] private FreeGameView freeGameView;
    [Tooltip("The free games' popups (FeaturePopupView) — \"N FREE GAMES\" and CONGRATULATIONS / COLLECT.")]
    [SerializeField] private FeaturePopupView featurePopupView;
    [Tooltip("The free games' layer over the board (FramesView) — the frames, their effect, the end orbs and their prizes.")]
    [SerializeField] private FramesView framesView;

    [Header("Free Games Timings (ATFreeGamesBonus.md)")]
    [Tooltip("How long FEATURE COMPLETE holds before the prize reveal (§5.6; owner: about 1 s).")]
    [SerializeField] private float featureCompleteHold = 1f;
    [Tooltip("A free game whose frames changed but that won nothing: the hold AFTER the frame effect ends, before the next game (§5.4; owner: 0.5 s).")]
    [SerializeField] private float frameOnlyHold = 0.5f;
    [Tooltip("A free game with no frame change and no win: the hold before the next game (§5.4; owner: 0.5 s).")]
    [SerializeField] private float nothingHold = 0.5f;
    [Tooltip("How long the win box takes to count a free game's win up onto the running total (§5.4).")]
    [SerializeField] private float winCountUpDuration = 1f;

    // The big-win popup: on again (owner, 2026-11-20) with AT's big_win Spine — one tier, at
    // bigWinMultiplierThreshold. The free games show it too (owner, 2026-11-23): for every game with an
    // Orange hit, else a ways win at the threshold (FreeGameBigWinAmount). Never on the trigger spin.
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

    // The free games (ATFreeGamesBonus.md) — true from the transition in to the transition out. The
    // name is inherited from the free-spins games; UIManager and SlotView read it.
    internal bool isInFreeSpins;
    // What the win box shows during the bonus: the running total as the player has seen it — each
    // game's win counted up onto it, each end orb's prize added. Ends on the server's totalWin.
    internal double freeSpinsRoundWin;
    // The round's games so far (the server's totalAwarded) — a retrigger adds the change in it.
    private int freeGamesTotalAwarded;
    // The count the top panel shows during the next game: the last result's remaining.
    private int freeGamesShownRemaining;
    // The board the bonus was triggered on, put back on the reels when it ends (§8).
    private List<List<int>> triggerMatrix;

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

        // A free game: the count goes down as it starts (it includes this game — "LAST SPIN" at 1),
        // and the reels all start together (ATFreeGamesBonus.md §5.1, §5.2).
        if (isInFreeSpins && freeGameView != null) freeGameView.ShowRemaining(freeGamesShownRemaining);

        // The last game's Orange-hit amounts go as this one starts; the frames stay (owner, 2026-11-23).
        // Their hidden BlueOrb cells come back with SlotView.StartSpin.
        if (isInFreeSpins && framesView != null) framesView.HideHitAmounts();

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

        // The meter ends on the result's own figure, whatever was shown along the way.
        if (meterView != null) meterView.ShowLit(result.meterSlicesLit);

        OnBoardSettled();
    }

    // A pay phase's cells burst: the meter lights up to the server's slice count after it, and in the
    // base game the win box steps up by the phase's win (the server's). The free games keep AT's win box
    // (the round's total, counted up at each game's end) until they are reworked.
    private void OnPayPhaseDestroyed(PayPhase phase)
    {
        if (phase == null) return;
        if (meterView != null) meterView.LightTo(phase.MeterSlicesAfter);

        if (!isInFreeSpins && phase.Win > 0)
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

            // The base game's big win. The free games never come through here — they show theirs from
            // PlayFreeGame (FreeGameBigWinAmount).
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
    // is switched off. The free games have their own rule (FreeGameBigWinAmount).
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

    // Aladdin's Treasure's Free Games Bonus (ATFreeGamesBonus.md). GameManager runs the sequence; the
    // views animate and call back. Every figure is the server's (payload.freeGames); the client counts
    // nothing itself but the win box's running total, which it checks against the server's at the end.

    // A base-game spin that triggers the free games.
    private bool IsFreeGamesTrigger(SpinResult result)
    {
        if (isInFreeSpins || result == null || result.freeGames == null) return false;
        return result.freeGames.present && result.freeGames.triggered;
    }

    // The trigger (§3, §4):
    //  1. the game is taken over; the trigger spin's own win only reaches the balance — no win
    //     presentation, the win box untouched (§3.2), and never the big win, whatever it wins (owner,
    //     2026-11-23) — and from here the shown balance is held;
    //  2. the BlueOrbs loop (no dim);
    //  3. "N FREE GAMES" pops in, holds, pops out;
    //  4. the transition — behind it the orbs stop, the free-games background and top panel come in,
    //     the win box goes to 0 and the filler switches to the free games';
    //  5. after it, in view, the Blue frames appear on the triggering positions with their effect;
    //  6. START.
    private IEnumerator PlayFreeGamesTrigger(SpinResult result)
    {
        FreeGamesData award = result.freeGames;
        triggerMatrix = result.resultMatrix;

        BeginFeatureSession(result);

        heldBalance = playerData != null ? playerData.balance : 0;
        balanceHeld = true;
        uiManager.UpdateBalanceDisplay();

        int orbId = gameConfig != null ? gameConfig.freeSpinsSymbolId : -1;
        if (slotView != null) slotView.LoopSymbolCells(orbId);

        yield return ShowGamesAwarded(award.totalAwarded);

        void Covered()
        {
            if (slotView != null)
            {
                slotView.ClearWinPresentation();
                slotView.SetFreeGamesFiller(true);
            }

            isInFreeSpins = true;
            freeGamesTotalAwarded = award.totalAwarded;
            freeGamesShownRemaining = award.remaining;
            freeSpinsRoundWin = 0;

            if (freeGameView != null)
            {
                freeGameView.ShowFreeGamesLook(true);
                freeGameView.ShowRemaining(award.remaining);
            }

            uiManager.SetWinDisplay(0);
            AudioManager.Instance?.PlayFreeSpinsMusic();
        }

        yield return PlayTransition(Covered);

        bool framesShown = framesView == null;
        if (framesView != null) framesView.ShowFrames(award.frameLevels, () => framesShown = true);
        yield return new WaitUntil(() => framesShown);

        pendingFeatureStart = BeginFreeGames;
        uiManager.SetSpinButtonMode(UIManager.SpinButtonMode.FeatureStart);
    }

    // START: the first free game, straight away. The rest follow on their own.
    private void BeginFreeGames()
    {
        currentState = GameState.Idle;

        // Out of the explicit START mode, so the games can put the button into Stop.
        uiManager.ReleaseSpinButton(false);
        RequestSpin();
    }

    // One free game, once its reels have landed (§5.3–§5.5):
    //  1. its frame changes, all together, each with the effect (an Orange hit changes no frame);
    //  2. its Orange hits, all together (V-9, owner 2026-11-23): each hit's BlueOrb plays once, fades
    //     and leaves the hit's amount on the cell — the symbol stays hidden, the amount stays, until
    //     the next spin starts;
    //  3. at most one big win (FreeGameBigWinAmount): the Orange hits' cash, else a ways win at the
    //     threshold;
    //  4. its ways wins — the overall win only — with the win box counting this game's win (ways +
    //     Orange hits) up onto the running total; or a short hold when it had no ways win;
    //  5. a retrigger, when the round's total grew: the orbs loop and "N FREE GAMES" shows the games
    //     actually added (a retrigger at the cap adds none and plays as an ordinary game);
    //  6. the next game — or, after the last, the end phase.
    private IEnumerator PlayFreeGame(SpinResult result)
    {
        currentState = GameState.ShowingWin;
        uiManager.SetSpinStopButtonStates(isSpinningState: true, isInteractable: false);

        FreeGamesData game = result != null ? result.freeGames : null;
        if (game == null || !game.present)
        {
            // Should never happen inside the bonus. Ending the round is the one safe reading: the
            // win box and CONGRATULATIONS show what has been shown so far, the balance the server's.
            Debug.LogError("[GameManager] A free game's result carried no freeGames block — ending the round.");
            lastResult = null;
            yield return PlayFreeGamesEnd(null);
            yield break;
        }

        // 1. Frames — new and upgraded; an Orange hit changes none.
        bool framesChanged = false;
        var hitCells = new List<int>();
        foreach (FrameChange change in game.changes)
        {
            if (change.IsOrangeHit) hitCells.Add(change.cell);
            else framesChanged = true;
        }

        if (framesChanged && framesView != null)
        {
            bool applied = false;
            framesView.ApplyChanges(game.changes, () => applied = true);
            yield return new WaitUntil(() => applied);
        }

        // 2. Orange hits: the reel BlueOrb hands over to FramesView's Blue orb in the same frame.
        if (hitCells.Count > 0 && framesView != null)
        {
            if (slotView != null) slotView.KeepCellsHidden(hitCells);
            bool revealed = false;
            framesView.RevealHits(game.changes, () => revealed = true);
            yield return new WaitUntil(() => revealed);
        }

        // 3. The big win, before the ways wins.
        double bigWin = FreeGameBigWinAmount(result, game);
        if (bigWin > 0) yield return ShowFreeGameBigWin(bigWin);

        // 4. Wins. The win box counts the whole game's win — ways + Orange hits — onto the round's.
        double gameWin = result.lineWinAmount + game.orangeHitCash;
        if (gameWin > 0)
        {
            uiManager.CountWinDisplay(freeSpinsRoundWin, freeSpinsRoundWin + gameWin, winCountUpDuration);
            freeSpinsRoundWin += gameWin;
        }

        bool hasWays = result.lineWinAmount > 0 && result.winLines != null && result.winLines.Count > 0;
        if (hasWays && slotView != null)
        {
            // Free games stop after the total — every winning symbol twice, in step — and the next
            // game follows (SlotView.PlayTwoPhaseWinLines skips the walk while isInFreeSpins).
            bool presented = false;
            slotView.ShowWinLineAnimation(result.winLines, result.lineWinAmount, () => presented = true);
            yield return new WaitUntil(() => presented);
        }
        else
        {
            // Frames but no win: 0.5 s after the effect has ended. Nothing at all: 0.5 s. An Orange
            // hit's win (no ways win) holds at least until its count-up has finished.
            float hold = framesChanged ? frameOnlyHold : nothingHold;
            if (gameWin > 0) hold = Mathf.Max(hold, winCountUpDuration);
            yield return new WaitForSeconds(hold);
        }

        // 5. Retrigger.
        int added = game.totalAwarded - freeGamesTotalAwarded;
        if (game.totalAwarded > 0) freeGamesTotalAwarded = game.totalAwarded;

        if (added > 0)
        {
            if (slotView != null) slotView.LoopSymbolCells(gameConfig != null ? gameConfig.freeSpinsSymbolId : -1);
            yield return ShowGamesAwarded(added);
            if (slotView != null) slotView.ClearWinPresentation();

            // The count goes up by what was added; it comes down by one as the next game starts.
            if (freeGameView != null) freeGameView.ShowRemaining(freeGamesShownRemaining + added);
        }

        freeGamesShownRemaining = game.remaining;

        // 6. On.
        lastResult = null;
        uiManager.UpdateBalanceDisplay();

        if (game.isCompleted || !game.inFreeGames)
        {
            yield return PlayFreeGamesEnd(game);
            yield break;
        }

        currentState = GameState.Idle;
        RequestSpin();
    }

    // A free game's big win (owner, 2026-11-23) — one at most: the Orange hits' combined cash whenever
    // there are any (every hit is 10x total bet, so always), else the ways win when it reaches
    // bigWinMultiplierThreshold. A game with both shows the Orange hits' only. 0: no big win.
    private double FreeGameBigWinAmount(SpinResult result, FreeGamesData game)
    {
        if (!BigWinPopupEnabled) return 0;
        if (game.orangeHitCash > 0) return game.orangeHitCash;

        double totalPay = GetTotalPay();
        double ways = result.lineWinAmount;
        return totalPay > 0 && ways > 0 && ways / totalPay >= bigWinMultiplierThreshold ? ways : 0;
    }

    // The big-win popup inside a free game, waited out: it closes on its own or on TAKE. Its close puts
    // the button back to the free games' greyed Stop. No popup in the scene: nothing to wait for.
    private IEnumerator ShowFreeGameBigWin(double amount)
    {
        bool closed = false;
        uiManager.ShowUniversalWinPopup(WinPopupType.BigWin, amount, () => closed = true);
        if (!uiManager.IsSpecialWinActive) closed = true;
        yield return new WaitUntil(() => closed);
    }

    // The end (§5.6–§8):
    //  1. FEATURE COMPLETE, briefly;
    //  2. every framed position empties — frame and symbol;
    //  3. TOTAL PRIZE (blank) and every end orb pop in together;
    //  4. one orb at a time — all Blue, then Purple, then Yellow; within a colour reel by reel, top to
    //     bottom — plays its jewel Spine once, fades away, and its prize appears; TOTAL PRIZE counts up
    //     by it and the win box steps up as the number appears (owner, 2026-11-19);
    //  5. CONGRATULATIONS counts up to the bonus total; COLLECT;
    //  6. the transition — behind it the base game comes back with the triggering board, the balance
    //     is released and the win box keeps the total until the next spin.
    // last is null only when the bonus has to end without its last result.
    private IEnumerator PlayFreeGamesEnd(FreeGamesData last)
    {
        currentState = GameState.ShowingWin;
        uiManager.SetSpinStopButtonStates(isSpinningState: false, isInteractable: false);

        if (freeGameView != null) freeGameView.ShowFeatureComplete();
        yield return new WaitForSeconds(featureCompleteHold);

        var prizes = new List<EndPrize>();
        if (last != null && last.endPrizes != null) prizes.AddRange(last.endPrizes);

        int reelCount = gameConfig != null ? gameConfig.reelCount : 5;
        prizes.Sort((a, b) =>
        {
            if (a.level != b.level) return a.level.CompareTo(b.level);                          // Blue, Purple, Yellow
            int byReel = (a.cell % reelCount).CompareTo(b.cell % reelCount);                  // reel by reel
            return byReel != 0 ? byReel : (a.cell / reelCount).CompareTo(b.cell / reelCount); // top to bottom
        });

        var cells = new List<int>(prizes.Count);
        foreach (EndPrize prize in prizes) cells.Add(prize.cell);

        // Any win presentation goes first: its teardown would put the hidden symbols back.
        if (slotView != null)
        {
            slotView.ClearWinPresentation();
            slotView.SetCellsHidden(cells);
        }
        if (framesView != null) framesView.ResetAll();

        if (prizes.Count > 0)
        {
            if (freeGameView != null) freeGameView.PopInTotalPrize();

            bool popped = framesView == null;
            if (framesView != null) framesView.PopInOrbs(prizes, () => popped = true);
            yield return new WaitUntil(() => popped);

            double prizeSoFar = 0;
            foreach (EndPrize prize in prizes)
            {
                prizeSoFar += prize.cash;
                freeSpinsRoundWin += prize.cash;

                // The totals move when the orb's number appears — after its animation and fade.
                double totalPrize = prizeSoFar;
                double roundWin = freeSpinsRoundWin;
                float countDuration = framesView != null ? framesView.PrizeHold : 0f;
                void PrizeShown()
                {
                    if (freeGameView != null) freeGameView.CountTotalPrizeTo(totalPrize, countDuration);
                    uiManager.SetWinDisplay(roundWin);
                }

                if (framesView == null)
                {
                    PrizeShown();
                    continue;
                }

                bool revealed = false;
                framesView.RevealOrb(prize, PrizeShown, () => revealed = true);
                yield return new WaitUntil(() => revealed);
            }
        }

        // The server's total is the one that counts.
        if (last != null)
        {
            if (System.Math.Abs(freeSpinsRoundWin - last.totalWin) > 0.005)
            {
                Debug.LogWarning($"[GameManager] Free games: the win box reached {freeSpinsRoundWin:0.00} but the server's total is {last.totalWin:0.00} — showing the server's.");
            }
            freeSpinsRoundWin = last.totalWin;
        }
        uiManager.SetWinDisplay(freeSpinsRoundWin);

        bool collected = featurePopupView == null;
        if (featurePopupView != null) featurePopupView.ShowCongratulations(freeSpinsRoundWin, () => collected = true);
        yield return new WaitUntil(() => collected);

        void Covered()
        {
            if (featurePopupView != null) featurePopupView.HideImmediate();
            if (framesView != null) framesView.ResetAll();
            if (freeGameView != null) freeGameView.ShowFreeGamesLook(false);

            if (slotView != null)
            {
                slotView.SetFreeGamesFiller(false);
                if (triggerMatrix != null) slotView.RestoreBoard(triggerMatrix);
            }

            // The hold is off: the balance shown is the server's again.
            balanceHeld = false;
            uiManager.UpdateBalanceDisplay();
            AudioManager.Instance?.PlayBgMusic();
        }

        yield return PlayTransition(Covered);

        double bonusTotal = freeSpinsRoundWin;
        isInFreeSpins = false;
        freeGamesTotalAwarded = 0;
        freeGamesShownRemaining = 0;
        freeSpinsRoundWin = 0;
        triggerMatrix = null;
        lastResult = null;

        // Spin again, without clearing the win box: it keeps the bonus total until the next spin.
        uiManager.ReleaseSpinButton(true);
        uiManager.SetFeatureButtonLock(false);
        uiManager.SetWinDisplay(bonusTotal);
        currentState = GameState.Idle;

        if (ShouldResumeAutoPlay())
        {
            ResumeAutoPlay();
        }
    }

    // "N FREE GAMES"; returns once the popup has gone.
    private IEnumerator ShowGamesAwarded(int games)
    {
        bool closed = featurePopupView == null;
        if (featurePopupView != null) featurePopupView.ShowGamesAwarded(games, () => closed = true);
        yield return new WaitUntil(() => closed);
    }

    // The full-screen transition; covered runs while it hides the screen. Returns once it has ended.
    private IEnumerator PlayTransition(System.Action covered)
    {
        if (freeGameView == null)
        {
            covered?.Invoke();
            yield break;
        }

        bool done = false;
        freeGameView.PlayTransition(covered, () => done = true);
        yield return new WaitUntil(() => done);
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