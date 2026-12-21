using System;
using System.Collections.Generic;

#region Server Communication Models — Init

[Serializable]
public class InitData
{
    public string id = "initData";
    public ServerGameData gameData;
    public ServerFeatures features;
    public ServerUIData uiData;
    public ServerPlayer player;
    // Wild Jokers sends no jackpot block. Kept because the platform's separate "jackpot:sync"
    // event reuses these types, and the init-time read is already null-guarded.
    public JackpotData jackpotData;
}

[Serializable]
public class JackpotData
{
    public JackpotValues values;
}

[Serializable]
public class JackpotValues
{
    public string miniJackpot;
    public string minorJackpot;
    public string majorJackpot;
    public string grandJackpot;
}

[Serializable]
public class JackpotSyncData
{
    public string gameId;
    public JackpotValues values;
}

// The four platform jackpot tiers, in the order the platform ranks them.
public enum JackpotTier
{
    Grand,
    Major,
    Minor,
    Mini
}

// Clicking a jackpot tier asks the platform to open its own jackpot overlay. Fire-and-forget —
// the server sends no direct reply; any resulting value change arrives on the usual jackpot:sync.
[Serializable]
public class JackpotOpenRequest
{
    public string type = "JACKPOT_OPEN";
    public JackpotOpenPayload payload = new JackpotOpenPayload();
}

[Serializable]
public class JackpotOpenPayload
{
    public string tier;
}

// Diamond Crush's init (GameExplanation.md §3). Only what the init sends is bound; the backend's
// config (Config/SL-DCR_config.json) holds more, but the client never loads it.
[Serializable]
public class ServerGameData
{
    // 19 levels, 0.5 ... 50. The total bet is the selected bet itself (no multiplier is sent).
    public List<double> bets;
    // 1: Diamond Crush has no lines. Display only (the line-count label).
    public int totalLines;
    // The board size: x columns, y rows (6 x 6).
    public ServerMatrixSize matrix;
}

[Serializable]
public class ServerMatrixSize
{
    public int x;
    public int y;
}

[Serializable]
public class ServerFeatures
{
    public ServerMeterFeature meter;
    // The safety limit on refills in one game (30): the screen after the 30th refill is paid but not
    // refilled.
    public int maxCascades;
    // The fewest connected symbols that make a Matching Group (4).
    public int minGroupSize;
    public ServerWildsFeature wilds;
    public ServerWildPairsFeature wildPairs;
    // Keyed by colour: "blue", "pink", "green".
    public Dictionary<string, ServerWatermarkFeature> watermarks;
    public ServerFreeGamesFeature freeGames;
}

// The Pay Per Symbol meter: 12 sections, bottom first.
[Serializable]
public class ServerMeterFeature
{
    // "totalBet": a slice's cash = its section's valueMultiplier x the result's meterBet.
    public string valueBase;
    // 1: the bet at which displayValueAtReferenceBet applies.
    public double referenceBet;
    public List<ServerMeterSection> sections;
}

[Serializable]
public class ServerMeterSection
{
    public int slices;                          // 6, 8 ... 28
    public double valueMultiplier;              // 0.02 ... 1
    public double displayValueAtReferenceBet;   // the same numbers at referenceBet 1
}

[Serializable]
public class ServerWildsFeature
{
    // Zero-based columns a wild can land on: [1,2,3,4]. The Persisting Wild never lands.
    public List<int> landingReels;
    // Keyed by kind: "unstable", "shattering", "shocking", "persisting".
    public Dictionary<string, ServerWildType> types;
}

[Serializable]
public class ServerWildType
{
    // Nullable so a missing id reads as "not sent" rather than 0, which is a real symbol (BlueDrop).
    public int? symbolId;
    // "adjacent8", "rowAndColumn" or "diagonals".
    public string pattern;
    // Sent for the Persisting Wild only (all true).
    public bool removeOnBottomRow;
    public bool removeWhenNotInGroup;
    public bool explodeWhenNotInGroup;
}

[Serializable]
public class ServerWildPairsFeature
{
    public bool enabled;
    // The three pairs of different wilds and the watermark each leaves. Two of the same wild make
    // Persisting Wilds instead — not listed here.
    public List<ServerWildPairCombo> combos;
}

[Serializable]
public class ServerWildPairCombo
{
    public List<string> pair;   // two wild kinds, e.g. ["unstable", "shattering"]
    public string watermark;    // "pink", "green" or "blue"
    public string areaFrom;     // the kind whose pattern gives the watermark's area
}

[Serializable]
public class ServerWatermarkFeature
{
    // "payMultiplier" (blue), "destroy" (pink) or "wild" (green).
    public string effect;
    public double multiplier;           // blue: 10
    public double premiumMultiplier;    // blue: 100, for Premium10X
    public bool sparesActivatedWilds;   // pink: true
    public string description;
}

[Serializable]
public class ServerFreeGamesFeature
{
    public bool enabled;
    // Nullable so a missing id reads as "not sent" rather than 0.
    public int? bonusSymbolId;
    // 4 Bonus destroyed in one game trigger the free games.
    public int minBonus;
    // Keyed by Bonus count as a string: { "4": 8, "5": 10, "6": 15, "7": 20 }.
    public Dictionary<string, int> awards;
    public ServerExtraGames extraGamesPerBonusAbove;
}

// Above the highest award key, each extra Bonus adds this many games: { above 7, games 5 }.
[Serializable]
public class ServerExtraGames
{
    public int above;
    public int games;
}

[Serializable]
public class ServerUIData
{
    // The name is inherited from the payline backends; it holds the symbol table.
    public PaylineData paylines;
}

[Serializable]
public class PaylineData
{
    public List<ServerSymbolInfo> symbols;
}

[Serializable]
public class ServerSymbolInfo
{
    public int id;
    public string name;         // "BlueDrop", "Premium10X", ... — display only, never used to find a role.
    // The role: "base", "premium", "bonus", "unstableWild", "shatteringWild", "shockingWild" or
    // "persistingWild". There is no paytable: the meter pays.
    public string type;
    // 10 for Premium10X, 1 for the rest.
    public double payMultiplier;
    public string description;
}

[Serializable]
public class ServerPlayer
{
    public double balance;
}

#endregion

#region Server Communication Models — Spin Result

// Diamond Crush's result (GameExplanation.md §3). Every matrix is row-major ([row][col]), 6 x 6,
// row 0 at the TOP, symbol ids as strings. Only what the client uses is bound: the steps' flattened
// "destroyed" list repeats the pay steps' cells and is left out.
[Serializable]
public class ServerSpinResponse
{
    public bool success;
    // The FIRST screen (= steps[0].matrix), not the end board.
    public List<List<string>> matrix;
    public ServerPayload payload;
    public ServerPlayerBalance player;
}

[Serializable]
public class ServerPlayerBalance
{
    // Nullable in case the server ever omits it; the converter falls back to a computed balance.
    public double? balance;
}

[Serializable]
public class ServerPayload
{
    // The bet (no multiplier); 0 in a free game.
    public double totalBetAmount;
    // What the meter's values are multiplied by: the bet, or in a free game the triggering game's bet.
    public double meterBet;
    public bool isFreeGame;
    // This game's win (= the sum of the steps' winAmount).
    public double winAmount;
    // THE figure to show: this game's own win, free games included (not the round's total).
    public double grandTotalWin;
    // grandTotalWin / the bet (/ meterBet in a free game).
    public double netReturnRatio;
    // Refills: steps - 1.
    public int cascades;
    // The 30-refill limit was hit: the last screen was paid but not refilled.
    public bool maxCascadesReached;
    // The meter at the end of the game.
    public ServerMeterState meter;
    // Bonus symbols destroyed over the whole game.
    public int bonusDestroyed;
    // Only on a trigger and in the free games; absent on other base games.
    public ServerFreeGamesResult freeGames;
    // One per screen, in order. The last is the end board.
    public List<ServerStep> steps;
}

[Serializable]
public class ServerMeterState
{
    public int slicesLit;
    public int sectionIndex;    // 0-based
}

[Serializable]
public class ServerFreeGamesResult
{
    // True when THIS game awarded games (the trigger or a retrigger); false when the cap blocked one.
    public bool triggered;
    // Games THIS game awarded, after the cap.
    public int awarded;
    // True from the trigger on; false on the round's last game.
    public bool inFreeGames;
    public int remaining;
    // Games awarded in the round so far, retriggers included.
    public int total;
    public int played;
    // The free games' wins so far (the trigger's own win not included).
    public double totalFreeGamesWin;
}

// One screen.
[Serializable]
public class ServerStep
{
    public int index;
    // The screen BEFORE anything is destroyed.
    public List<List<string>> matrix;
    // The cells marked on THIS screen (the previous screen's newWatermarks).
    public List<ServerWatermarkCell> activeWatermarks;
    public List<ServerGroup> groups;
    // Every wild in a group, bottom row first; the explosions come in this order.
    public List<ServerWildCell> activatedWilds;
    public List<ServerWildPair> wildPairs;
    // Every explosion in the server's order. One that destroys nothing has no pay step.
    public List<ServerExplosion> explosions;
    // The pay phases, in order: groups, the Pink watermark, each explosion.
    public List<ServerPayStep> paySteps;
    // Wilds of a same-type pair that turn into Persisting Wilds (not destroyed).
    public List<ServerCell> transformedToPersisting;
    // This screen's pairs' areas, merged; they apply to the NEXT screen.
    public List<ServerWatermarkCell> newWatermarks;
    public int bonusDestroyed;
    public double winAmount;
    public int meterSlicesAfter;
    // The board after the fall and refill (= the next step's matrix); null on the last step.
    public List<List<string>> matrixAfterCascade;
    // One list per COLUMN: the new symbols, top to bottom. Null on the last step.
    public List<List<string>> refill;
}

[Serializable]
public class ServerWatermarkCell
{
    public int row;
    public int col;
    public List<string> watermarks;     // "blue" | "pink" | "green"
}

[Serializable]
public class ServerGroup
{
    public int symbolId;
    public string symbolName;
    // Wilds and Green cells in the group are listed too; they may be in several groups.
    public List<ServerCell> positions;
}

[Serializable]
public class ServerWildCell
{
    public int row;
    public int col;
    public int symbolId;
    public string kind;     // "unstable" | "shattering" | "shocking" | "persisting"
}

[Serializable]
public class ServerWildPair
{
    public ServerWildCell left;
    public ServerWildCell right;
    public string effect;               // "watermark" | "persisting"
    public string watermark;            // watermark only
    public List<ServerCell> area;       // watermark only
}

[Serializable]
public class ServerExplosion
{
    public int row;
    public int col;
    public int symbolId;
    public string kind;
    public string pattern;              // "adjacent8" | "rowAndColumn" | "diagonals"
    // The pattern minus cells already destroyed this screen and minus the activated wilds.
    public List<ServerCell> destroyed;
}

[Serializable]
public class ServerPayStep
{
    public int index;
    public string kind;                 // "groups" | "watermark" | "explosion"
    public List<ServerDestroyedCell> destroyed;     // in pay order
    public double win;
    public int meterSlicesAfter;
    public ServerPayStepWild wild;      // explosion only
}

[Serializable]
public class ServerPayStepWild
{
    public int row;
    public int col;
    public int symbolId;
    public string kind;
    public string pattern;
}

[Serializable]
public class ServerDestroyedCell
{
    public int row;
    public int col;
    public int symbolId;
    public string symbolName;
    // "group" | "watermark" (Pink) | "wildSpent" | "explosion" | "persistingRemoved"
    public string cause;
    public List<string> watermarks;
    public int payStep;
    // 1; 10 on Blue or for Premium10X; 100 for Premium10X on Blue.
    public int multiplier;
    public bool paysOnMeter;
    // The slice it lit, 1-based, counting on across the whole game.
    public int meterSlice;
    public int sectionIndex;
    // The section's cash per slice = valueMultiplier x meterBet.
    public double sectionValue;
    // sectionValue x multiplier.
    public double win;
}

[Serializable]
public class ServerCell
{
    public int row;
    public int col;
}

#endregion

#region Client-Side Spin Request

[Serializable]
public class SpinRequest
{
    public string type = "SPIN";
    public SpinPayload payload;
}

[Serializable]
public class SpinPayload
{
    // betIndex is the only field with a confirmed effect. The server owns free-spin state, so
    // there is no isFreeSpin flag to send. The mock client also sends "spins": 100; nobody knows
    // what it does, and this client deliberately does not send it.
    public int betIndex;
}

#endregion

#region Game Configuration (Client Side Converted)

[Serializable]
public class GameConfig
{
    // The board, from the init's gameData.matrix: x columns, y rows (6 x 6). "reelCount" is AT's name
    // for the columns, kept while AT's views read it.
    public int reelCount = 6;
    public int rowCount = 6;

    // The bet multiplier: total bet = selected bet x this. 1 in Diamond Crush (the init sends none;
    // the balances confirm). The name is inherited from the payline games.
    public int activeLine = 1;

    // The init's totalLines (1). What the line-count label shows.
    public int waysCount = 1;

    // Always empty: Diamond Crush has no lines. (AT) read only by SlotView's win walk.
    public List<List<int>> paylines = new List<List<int>>();

    public List<double> availableBets;
    public List<SymbolInfo> symbols;

    // Symbol ids by role, from the symbol table's type. -1 means "not present", never 0 (BlueDrop).
    public int bonusSymbolId = -1;
    public int premiumSymbolId = -1;

    // Matching groups and the cascade.
    public int minGroupSize;    // 4
    public int maxCascades;     // 30

    // The meter's sections, bottom first. A slice's cash = valueMultiplier x the result's meterBet.
    public List<MeterSection> meterSections = new List<MeterSection>();
    public double meterReferenceBet;    // 1: the bet displayValueAtReferenceBet is for

    // The wilds: one entry per kind the symbol table has, with its pattern.
    public List<WildConfig> wilds = new List<WildConfig>();
    // Zero-based columns the Unstable, Shattering and Shocking wilds land on: [1,2,3,4].
    public List<int> wildLandingColumns = new List<int>();

    // Wild pairs: which two different wilds leave which watermark, and whose area it takes.
    public bool wildPairsEnabled;
    public List<WildPairCombo> wildPairCombos = new List<WildPairCombo>();
    public List<WatermarkConfig> watermarks = new List<WatermarkConfig>();

    // Free games, from features.freeGames. The award table is reference only (the info page): the
    // result says how many games were awarded.
    public bool freeGamesEnabled;
    public int freeGamesMinBonus;                                       // 4
    public Dictionary<int, int> freeGamesAwards = new Dictionary<int, int>();   // Bonus count -> games
    public int freeGamesExtraAbove;                                     // 7
    public int freeGamesExtraPerBonus;                                  // 5

    // (AT) Read only by Aladdin's Treasure's code, which goes last (ToDo, "Last: remove AT's code").
    // Set so that code stays idle: Diamond Crush has four wilds, not one; its trigger is destroyed
    // Bonus symbols, not landed BlueOrbs; and its free games use the same symbols.
    public int wildSymbolId = -1;
    public List<int> wildMainGameReels = new List<int>();
    public List<int> wildFreeGameReels = new List<int>();
    public int freeSpinsSymbolId = -1;
    public int freeSpinsMinTrigger;
    public List<int> freeGamesExcludedSymbolIds = new List<int>();

    internal WildConfig GetWild(WildKind kind)
    {
        return wilds.Find(w => w.kind == kind);
    }
}

[Serializable]
public class SymbolInfo
{
    public int id;
    public string name;
    public SymbolType type;
    // 10 for Premium10X, 1 for the rest.
    public double payMultiplier;
    public string description;

    // Any of the four wilds.
    public bool isWild;
    // The Bonus — the free-games trigger, as AT's scatter was.
    public bool isScatter;

    // (AT) Always empty: nothing pays by match count. Read by AT's paytable texts and SymbolInfoCard.
    public List<double> multipliers = new List<double>();
}

public enum SymbolType
{
    Unknown,
    Base,
    Premium,
    Bonus,
    UnstableWild,
    ShatteringWild,
    ShockingWild,
    PersistingWild
}

public enum WildKind
{
    Unstable,
    Shattering,
    Shocking,
    Persisting
}

public enum WatermarkColour
{
    Blue,
    Pink,
    Green
}

[Serializable]
public class MeterSection
{
    public int slices;
    public double valueMultiplier;
    public double displayValueAtReferenceBet;
}

[Serializable]
public class WildConfig
{
    public WildKind kind;
    public int symbolId;
    // As sent: "adjacent8", "rowAndColumn" or "diagonals".
    public string pattern;
    // The Persisting Wild's rules (all true for it, false for the others).
    public bool removeOnBottomRow;
    public bool removeWhenNotInGroup;
    public bool explodeWhenNotInGroup;
}

[Serializable]
public class WildPairCombo
{
    public WildKind wildA;
    public WildKind wildB;
    public WatermarkColour watermark;
    // The wild whose pattern gives the watermark's area.
    public WildKind areaFrom;
}

[Serializable]
public class WatermarkConfig
{
    public WatermarkColour colour;
    // As sent: "payMultiplier" (blue), "destroy" (pink) or "wild" (green).
    public string effect;
    public double multiplier;           // blue: 10
    public double premiumMultiplier;    // blue: 100
    public bool sparesActivatedWilds;   // pink: true
    public string description;
}

#endregion

#region Player & Game State (Client Side)

[Serializable]
public class PlayerData
{
    public double balance;
    public int currentBetIndex;
}

[Serializable]
public class SpinResult
{
    // This game's win, from grandTotalWin: the figure to show, and the one the balance moved by.
    // In a free game it is that game's own win, not the round's total (freeGames.totalWin).
    public double winAmount;
    public PlayerData playerData;

    // The free games, from payload.freeGames. Never null: present is false on an ordinary base game.
    public FreeGamesData freeGames;

    // The bet (0 in a free game) and what the meter's values are multiplied by (the triggering
    // game's bet in a free game).
    public double totalBet;
    public double meterBet;
    public bool isFreeGame;
    public double netReturnRatio;

    // The screens, built like Sweet Bonanza's RoundResult (the names are SBZ's). Every board is
    // [col, row] with row 0 at the TOP, as the server numbers them. InitialMatrix is the first screen;
    // the last step's MatrixBefore is the end board.
    public int[,] InitialMatrix;
    public List<TumbleStep> TumbleSteps = new List<TumbleStep>();

    // Refills (TumbleSteps - 1); the 30-refill limit was hit.
    public int cascades;
    public bool maxCascadesReached;
    // The meter at the end of the game: slices lit, and its section (0-based).
    public int meterSlicesLit;
    public int meterSectionIndex;
    // Bonus symbols destroyed over the whole game.
    public int bonusDestroyed;

    // (AT) Read only by Aladdin's Treasure's code until it goes (ToDo, "Last: remove AT's code").
    // resultMatrix is the END board as AT's reels take it ([col][row], row 0 at the top);
    // lineWinAmount is payload.winAmount (= winAmount); winLines is always empty (nothing pays by line
    // or way).
    public List<List<int>> resultMatrix;
    public double lineWinAmount;
    public List<WinLine> winLines = new List<WinLine>();
}

/// <summary>
/// One winning symbol — a ways win. The name is inherited from the payline games.
/// </summary>
[Serializable]
public class WinLine
{
    // Always -1: a ways win has no payline. Kept because the win walk still reads it (a -1 hides the
    // payline image).
    public int lineId;
    // The symbol that pays — never the Wild.
    public int symbolId;
    // Flat indices into the active grid: row * reelCount + col. Every paying cell, Wilds included,
    // possibly several on one reel. A cell can also be in another win's list.
    public List<int> positions;
    // The server's winInCash.
    public double winAmount;

    // Reels matched from the left: 3 to 5.
    public int matchCount;
    // The number of ways this symbol paid.
    public int waysCount;
    // Already inside winAmount. 1 when there is none.
    public double multiplier;
}

/// <summary>
/// The free-games facts for one result, from payload.freeGames (GameExplanation.md §3).
/// </summary>
[Serializable]
public class FreeGamesData
{
    // The block was sent. False on an ordinary base game, and every other field is then empty.
    public bool present;

    // THIS game awarded games: the trigger, or a retrigger. False when the cap blocked one.
    public bool triggered;
    // True from the trigger on; false again on the round's last game.
    public bool inFreeGames;
    // The round's last game: the block is there and inFreeGames is false (the server sends no
    // isCompleted; GameExplanation.md §3).
    public bool isCompleted;

    // Games THIS game awarded, after the cap.
    public int awarded;
    // Games awarded in the round so far, retriggers included.
    public int total;
    // Free games played so far (0 on the trigger).
    public int played;
    // (AT) The same figure as total, under the name AT's code reads.
    public int totalAwarded;
    // Games still to play after this result.
    public int remaining;

    // The free games' wins so far, from totalFreeGamesWin (the trigger's own win not included):
    // the round's total on its last game.
    public double totalWin;

    // (AT) Aladdin's Treasure's frames: Diamond Crush has none, so these stay empty (null levels, no
    // changes, no Orange hits, no end prizes). Read only by AT's code until it goes (ToDo, "Last: remove
    // AT's code").
    public List<List<int>> frameLevels;
    public List<FrameChange> changes = new List<FrameChange>();
    public double orangeHitCash;
    public List<EndPrize> endPrizes = new List<EndPrize>();
}

/// <summary>One BlueOrb landing on a position during the bonus (ATFreeGamesBonus.md §1.3).</summary>
[Serializable]
public class FrameChange
{
    public int cell;
    public int fromLevel;
    public int toLevel;
    // > 0 on an Orange hit (fromLevel 3 -> toLevel 3).
    public double orangeHitCash;

    internal bool IsOrangeHit => fromLevel >= 3 && toLevel >= 3;
}

/// <summary>One framed position's end prize (ATFreeGamesBonus.md §1.5, §6).</summary>
[Serializable]
public class EndPrize
{
    public int cell;
    // 1 Blue, 2 Purple, 3 Orange (the Yellow orb).
    public int level;
    public double cash;
}

// A board position, numbered as the server numbers it: Column 0 at the left, Row 0 at the TOP.
// (Sweet Bonanza numbers its rows from the bottom; this project follows the server — owner,
// 2026-12-09.)
public struct GridPosition : IEquatable<GridPosition>
{
    public int Column;
    public int Row;

    internal GridPosition(int column, int row)
    {
        Column = column;
        Row = row;
    }

    internal bool Matches(GridPosition other)
    {
        return Column == other.Column && Row == other.Row;
    }

    bool IEquatable<GridPosition>.Equals(GridPosition other)
    {
        return Matches(other);
    }
}

/// <summary>
/// One screen of a game, built like Sweet Bonanza's TumbleStep (its names where the meaning is the
/// same). Every figure is the server's; the falls are read off the server's board, destroyed cells and
/// refill, and checked against its next board.
/// </summary>
[Serializable]
public class TumbleStep
{
    public int Index;
    // The screen before anything is destroyed, [col, row].
    public int[,] MatrixBefore;

    // The cells marked on THIS screen (made by the previous screen's pairs). They belong to board
    // positions, not to symbols.
    public List<WatermarkCell> ActiveWatermarks = new List<WatermarkCell>();
    public List<MatchGroup> Groups = new List<MatchGroup>();
    // Every wild in a group, bottom row first.
    public List<WildCell> ActivatedWilds = new List<WildCell>();
    public List<WildPair> WildPairs = new List<WildPair>();
    // Every explosion, in the server's order — including those that destroy nothing (a same-type
    // pair turning into Persisting Wilds; a Persisting Wild with nothing left around it).
    public List<WildExplosion> Explosions = new List<WildExplosion>();
    // The pay phases in order: the groups, the Pink watermark, each explosion that destroyed something.
    public List<PayPhase> PayPhases = new List<PayPhase>();

    // Every cell destroyed on this screen, in pay order (the pay phases' cells, flattened).
    public List<GridPosition> ExplodedPositions = new List<GridPosition>();
    // Wilds of a same-type pair that become Persisting Wilds in place. Not destroyed: they fall.
    public List<GridPosition> TransformedToPersisting = new List<GridPosition>();
    // This screen's pairs' areas, merged. They apply to the NEXT screen.
    public List<WatermarkCell> NewWatermarks = new List<WatermarkCell>();

    public int BonusDestroyed;
    public double StepWinAmount;
    public int MeterSlicesAfter;

    // The board after the fall and refill (= the next step's MatrixBefore). Null on the last step,
    // which is the end board — and after the 30-refill limit, whose last screen is not refilled.
    public int[,] MatrixAfter;
    // The survivors that move down, and the new symbols falling in from above (empty on the last step).
    public List<SymbolFallInfo> FallingSymbols = new List<SymbolFallInfo>();
    public List<NewSpawnInfo> NewSpawns = new List<NewSpawnInfo>();
}

[Serializable]
public class MatchGroup
{
    public int SymbolId;
    // Wilds and Green cells in the group included; a cell can be in several groups.
    public List<GridPosition> Positions = new List<GridPosition>();
}

[Serializable]
public class WildCell
{
    public GridPosition Position;
    public int SymbolId;
    public WildKind Kind;
}

[Serializable]
public class WildPair
{
    public WildCell Left;
    public WildCell Right;
    // Two of the same wild: both become Persisting Wilds (TumbleStep.TransformedToPersisting).
    public bool MakesPersisting;
    // Two different wilds: the watermark they leave, and its area. Null / empty for a Persisting pair.
    public WatermarkColour? Watermark;
    public List<GridPosition> Area = new List<GridPosition>();
}

[Serializable]
public class WildExplosion
{
    public WildCell Wild;
    // As sent: "adjacent8", "rowAndColumn" or "diagonals".
    public string Pattern;
    // What the pattern destroyed: the pattern minus cells already gone and minus activated wilds.
    public List<GridPosition> Destroyed = new List<GridPosition>();
    // Its pay phase in TumbleStep.PayPhases; -1 when it destroyed nothing and has none.
    public int PayPhaseIndex = -1;
}

public enum PayPhaseKind
{
    Groups,
    // The Pink watermark's destroy step.
    Watermark,
    Explosion,
    Unknown
}

[Serializable]
public class PayPhase
{
    public int Index;
    public PayPhaseKind Kind;
    // In pay order: the meter lights one slice per cell, in this order.
    public List<DestroyedCell> Cells = new List<DestroyedCell>();
    public double Win;
    public int MeterSlicesAfter;
    // Explosion only: the wild and its pattern. Null otherwise.
    public WildCell Wild;
    public string Pattern;
}

public enum DestroyCause
{
    Group,
    // The Pink watermark.
    Watermark,
    // The activated wild itself, first in its explosion's phase.
    WildSpent,
    Explosion,
    // A Persisting Wild leaving (bottom row, or in no group).
    PersistingRemoved,
    Unknown
}

[Serializable]
public class DestroyedCell
{
    public GridPosition Position;
    public int SymbolId;
    public DestroyCause Cause;
    // The colours on the cell this screen; empty if none.
    public List<WatermarkColour> Watermarks = new List<WatermarkColour>();
    // 1; 10 on Blue or for Premium10X; 100 for Premium10X on Blue.
    public int Multiplier;
    public bool PaysOnMeter;
    // The slice it lit (1-based, counting on across the whole game) and its section (0-based).
    public int MeterSlice;
    public int SectionIndex;
    // The section's cash per slice, and this cell's win (SectionValue x Multiplier) — the server's.
    public double SectionValue;
    public double Win;
}

[Serializable]
public class WatermarkCell
{
    public GridPosition Position;
    // Two colours on one cell both apply.
    public List<WatermarkColour> Colours = new List<WatermarkColour>();
}

// A survivor moving down its column. Symbol is what it is after the screen (a wild in
// TransformedToPersisting is already the Persisting Wild).
[Serializable]
public class SymbolFallInfo
{
    public int Column;
    public int FromRow;
    public int ToRow;
    public int Symbol;

    internal SymbolFallInfo(int column, int fromRow, int toRow, int symbol)
    {
        Column = column;
        FromRow = fromRow;
        ToRow = toRow;
        Symbol = symbol;
    }
}

// A new symbol falling in from above to TargetRow.
[Serializable]
public class NewSpawnInfo
{
    public int Column;
    public int TargetRow;
    public int Symbol;

    internal NewSpawnInfo(int column, int targetRow, int symbol)
    {
        Column = column;
        TargetRow = targetRow;
        Symbol = symbol;
    }
}

#endregion

#region Enums

public enum GameState
{
    Initializing,
    Idle,
    Spinning,
    Stopping,
    ShowingWin
}

public enum SpinSpeed
{
    Normal,
    Turbo,
    QuickSpin
}

public enum WinPopupType
{
    BigWin
}

#endregion

#region Helper Classes for Conversion

/// <summary>
/// The single seam between server JSON and client types. Wire shapes change here and nowhere else,
/// so the view and controller layers never see a backend revision.
/// </summary>
public static class InitDataConverter
{
    // Diamond Crush's board when the init sends no size. Logged when used.
    private const int FallbackBoardSize = 6;

    internal static GameConfig ConvertToGameConfig(InitData serverData)
    {
        var gameData = serverData?.gameData;
        var serverSymbols = serverData?.uiData?.paylines?.symbols;
        var features = serverData?.features;

        var config = new GameConfig
        {
            reelCount = ResolveBoardSize(gameData?.matrix?.x, "x (columns)"),
            rowCount = ResolveBoardSize(gameData?.matrix?.y, "y (rows)"),
            activeLine = 1,
            waysCount = gameData != null ? gameData.totalLines : 0,
            availableBets = gameData?.bets,
            symbols = new List<SymbolInfo>()
        };

        if (config.availableBets == null || config.availableBets.Count == 0)
        {
            UnityEngine.Debug.LogError("[InitDataConverter] Init carried no bet levels — the bet controls will do nothing.");
        }

        ConvertSymbols(serverSymbols, config);
        ConvertMeter(features?.meter, config);
        ConvertWilds(features?.wilds, config);
        ConvertWildPairs(features?.wildPairs, config);
        ConvertWatermarks(features?.watermarks, config);
        ConvertFreeGamesFeature(features?.freeGames, config);

        config.minGroupSize = features != null ? features.minGroupSize : 0;
        config.maxCascades = features != null ? features.maxCascades : 0;
        if (config.minGroupSize <= 0) UnityEngine.Debug.LogError("[InitDataConverter] Init carried no features.minGroupSize.");
        if (config.maxCascades <= 0) UnityEngine.Debug.LogError("[InitDataConverter] Init carried no features.maxCascades.");

        return config;
    }

    private static int ResolveBoardSize(int? size, string axis)
    {
        if (size.HasValue && size.Value > 0) return size.Value;

        UnityEngine.Debug.LogError($"[InitDataConverter] Init carried no gameData.matrix.{axis} — assuming {FallbackBoardSize}.");
        return FallbackBoardSize;
    }

    // The role comes from "type", never the name.
    private static void ConvertSymbols(List<ServerSymbolInfo> serverSymbols, GameConfig config)
    {
        if (serverSymbols == null)
        {
            UnityEngine.Debug.LogError("[InitDataConverter] Init carried no symbol table — symbol art and roles will be unresolved.");
            return;
        }

        foreach (var serverSymbol in serverSymbols)
        {
            if (serverSymbol == null) continue;

            SymbolType type = ParseSymbolType(serverSymbol.type);
            if (type == SymbolType.Unknown)
            {
                UnityEngine.Debug.LogError($"[InitDataConverter] Symbol id {serverSymbol.id} (name '{serverSymbol.name}') has unrecognised type '{serverSymbol.type}' — it will be treated as an ordinary symbol.");
            }

            var symbolInfo = new SymbolInfo
            {
                id = serverSymbol.id,
                name = serverSymbol.name,
                type = type,
                payMultiplier = serverSymbol.payMultiplier,
                description = serverSymbol.description,
                isWild = ToWildKind(type).HasValue,
                isScatter = type == SymbolType.Bonus
            };
            config.symbols.Add(symbolInfo);

            if (type == SymbolType.Bonus) config.bonusSymbolId = AssignRole(config.bonusSymbolId, symbolInfo, "bonus");
            if (type == SymbolType.Premium) config.premiumSymbolId = AssignRole(config.premiumSymbolId, symbolInfo, "premium");
        }

        if (config.bonusSymbolId < 0) UnityEngine.Debug.LogError("[InitDataConverter] The symbol table has no bonus symbol.");
        if (config.premiumSymbolId < 0) UnityEngine.Debug.LogError("[InitDataConverter] The symbol table has no premium symbol.");
    }

    // One symbol per role: a second one is logged and ignored.
    private static int AssignRole(int current, SymbolInfo symbol, string role)
    {
        if (current < 0) return symbol.id;

        UnityEngine.Debug.LogError($"[InitDataConverter] Symbol id {symbol.id} ('{symbol.name}') is a second {role} symbol — keeping id {current}.");
        return current;
    }

    private static SymbolType ParseSymbolType(string type)
    {
        switch ((type ?? string.Empty).Trim())
        {
            case "base": return SymbolType.Base;
            case "premium": return SymbolType.Premium;
            case "bonus": return SymbolType.Bonus;
            case "unstableWild": return SymbolType.UnstableWild;
            case "shatteringWild": return SymbolType.ShatteringWild;
            case "shockingWild": return SymbolType.ShockingWild;
            case "persistingWild": return SymbolType.PersistingWild;
            default: return SymbolType.Unknown;
        }
    }

    private static WildKind? ToWildKind(SymbolType type)
    {
        switch (type)
        {
            case SymbolType.UnstableWild: return WildKind.Unstable;
            case SymbolType.ShatteringWild: return WildKind.Shattering;
            case SymbolType.ShockingWild: return WildKind.Shocking;
            case SymbolType.PersistingWild: return WildKind.Persisting;
            default: return null;
        }
    }

    // The kind names the init (and the result) use: "unstable", "shattering", "shocking", "persisting".
    internal static WildKind? ParseWildKind(string kind)
    {
        switch ((kind ?? string.Empty).Trim())
        {
            case "unstable": return WildKind.Unstable;
            case "shattering": return WildKind.Shattering;
            case "shocking": return WildKind.Shocking;
            case "persisting": return WildKind.Persisting;
            default: return null;
        }
    }

    internal static WatermarkColour? ParseWatermarkColour(string colour)
    {
        switch ((colour ?? string.Empty).Trim())
        {
            case "blue": return WatermarkColour.Blue;
            case "pink": return WatermarkColour.Pink;
            case "green": return WatermarkColour.Green;
            default: return null;
        }
    }

    private static void ConvertMeter(ServerMeterFeature meter, GameConfig config)
    {
        if (meter == null || meter.sections == null || meter.sections.Count == 0)
        {
            UnityEngine.Debug.LogError("[InitDataConverter] Init carried no features.meter sections — the meter can't be drawn.");
            return;
        }

        if (meter.valueBase != "totalBet")
        {
            UnityEngine.Debug.LogError($"[InitDataConverter] features.meter.valueBase is '{meter.valueBase}', not 'totalBet' — the slice values may not be bet multiples.");
        }

        config.meterReferenceBet = meter.referenceBet;
        foreach (var section in meter.sections)
        {
            if (section == null) continue;
            config.meterSections.Add(new MeterSection
            {
                slices = section.slices,
                valueMultiplier = section.valueMultiplier,
                displayValueAtReferenceBet = section.displayValueAtReferenceBet
            });
        }
    }

    // The ids come from the symbol table's types; features.wilds names them too, so the two are only
    // cross-checked. The pattern and the Persisting Wild's rules come from features.wilds.
    private static void ConvertWilds(ServerWildsFeature wilds, GameConfig config)
    {
        if (wilds == null)
        {
            UnityEngine.Debug.LogError("[InitDataConverter] Init carried no features.wilds.");
        }
        else if (wilds.landingReels != null)
        {
            config.wildLandingColumns = new List<int>(wilds.landingReels);
        }

        foreach (SymbolInfo symbol in config.symbols)
        {
            WildKind? kind = ToWildKind(symbol.type);
            if (!kind.HasValue) continue;

            if (config.GetWild(kind.Value) != null)
            {
                UnityEngine.Debug.LogError($"[InitDataConverter] Symbol id {symbol.id} ('{symbol.name}') is a second {kind.Value} wild — keeping the first.");
                continue;
            }

            var wild = new WildConfig { kind = kind.Value, symbolId = symbol.id };
            config.wilds.Add(wild);
        }

        if (wilds?.types == null) return;

        foreach (var entry in wilds.types)
        {
            WildKind? kind = ParseWildKind(entry.Key);
            if (!kind.HasValue)
            {
                UnityEngine.Debug.LogError($"[InitDataConverter] features.wilds.types has an unknown kind '{entry.Key}' — ignored.");
                continue;
            }

            WildConfig wild = config.GetWild(kind.Value);
            if (wild == null)
            {
                UnityEngine.Debug.LogError($"[InitDataConverter] features.wilds.types.{entry.Key} has no symbol of its type in the symbol table — ignored.");
                continue;
            }

            ServerWildType type = entry.Value;
            if (type == null) continue;

            if (type.symbolId.HasValue && type.symbolId.Value != wild.symbolId)
            {
                UnityEngine.Debug.LogError($"[InitDataConverter] features.wilds.types.{entry.Key} names symbol {type.symbolId.Value} but the symbol table's is {wild.symbolId} — using the symbol table's.");
            }

            wild.pattern = type.pattern;
            wild.removeOnBottomRow = type.removeOnBottomRow;
            wild.removeWhenNotInGroup = type.removeWhenNotInGroup;
            wild.explodeWhenNotInGroup = type.explodeWhenNotInGroup;
        }

        foreach (WildConfig wild in config.wilds)
        {
            if (string.IsNullOrEmpty(wild.pattern))
            {
                UnityEngine.Debug.LogError($"[InitDataConverter] The {wild.kind} wild (id {wild.symbolId}) has no pattern in features.wilds.types.");
            }
        }
    }

    private static void ConvertWildPairs(ServerWildPairsFeature wildPairs, GameConfig config)
    {
        if (wildPairs == null)
        {
            UnityEngine.Debug.LogError("[InitDataConverter] Init carried no features.wildPairs.");
            return;
        }

        config.wildPairsEnabled = wildPairs.enabled;
        if (wildPairs.combos == null) return;

        for (int i = 0; i < wildPairs.combos.Count; i++)
        {
            ServerWildPairCombo combo = wildPairs.combos[i];
            if (combo == null) continue;

            WildKind? wildA = combo.pair != null && combo.pair.Count == 2 ? ParseWildKind(combo.pair[0]) : null;
            WildKind? wildB = combo.pair != null && combo.pair.Count == 2 ? ParseWildKind(combo.pair[1]) : null;
            WatermarkColour? watermark = ParseWatermarkColour(combo.watermark);
            WildKind? areaFrom = ParseWildKind(combo.areaFrom);

            if (!wildA.HasValue || !wildB.HasValue || !watermark.HasValue || !areaFrom.HasValue)
            {
                string pair = combo.pair != null ? string.Join(",", combo.pair) : "null";
                UnityEngine.Debug.LogError($"[InitDataConverter] features.wildPairs.combos[{i}] (pair [{pair}], watermark '{combo.watermark}', areaFrom '{combo.areaFrom}') is not understood — ignored.");
                continue;
            }

            config.wildPairCombos.Add(new WildPairCombo
            {
                wildA = wildA.Value,
                wildB = wildB.Value,
                watermark = watermark.Value,
                areaFrom = areaFrom.Value
            });
        }
    }

    private static void ConvertWatermarks(Dictionary<string, ServerWatermarkFeature> watermarks, GameConfig config)
    {
        if (watermarks == null)
        {
            UnityEngine.Debug.LogError("[InitDataConverter] Init carried no features.watermarks.");
            return;
        }

        foreach (var entry in watermarks)
        {
            WatermarkColour? colour = ParseWatermarkColour(entry.Key);
            if (!colour.HasValue)
            {
                UnityEngine.Debug.LogError($"[InitDataConverter] features.watermarks has an unknown colour '{entry.Key}' — ignored.");
                continue;
            }

            ServerWatermarkFeature watermark = entry.Value;
            if (watermark == null) continue;

            config.watermarks.Add(new WatermarkConfig
            {
                colour = colour.Value,
                effect = watermark.effect,
                multiplier = watermark.multiplier,
                premiumMultiplier = watermark.premiumMultiplier,
                sparesActivatedWilds = watermark.sparesActivatedWilds,
                description = watermark.description
            });
        }
    }

    // The Bonus comes from the symbol table's type; features.freeGames names it too, so the two are
    // only cross-checked.
    private static void ConvertFreeGamesFeature(ServerFreeGamesFeature freeGames, GameConfig config)
    {
        if (freeGames == null)
        {
            UnityEngine.Debug.LogError("[InitDataConverter] Init carried no features.freeGames.");
            return;
        }

        if (freeGames.bonusSymbolId.HasValue && freeGames.bonusSymbolId.Value != config.bonusSymbolId)
        {
            UnityEngine.Debug.LogError($"[InitDataConverter] features.freeGames names symbol {freeGames.bonusSymbolId.Value} as the Bonus but the symbol table's is {config.bonusSymbolId} — using the symbol table's.");
        }

        config.freeGamesEnabled = freeGames.enabled;
        config.freeGamesMinBonus = freeGames.minBonus;

        if (freeGames.awards != null)
        {
            foreach (var award in freeGames.awards)
            {
                if (!int.TryParse(award.Key, out int bonusCount))
                {
                    UnityEngine.Debug.LogError($"[InitDataConverter] features.freeGames.awards has a key '{award.Key}' that is not a Bonus count — ignored.");
                    continue;
                }
                config.freeGamesAwards[bonusCount] = award.Value;
            }
        }

        if (freeGames.extraGamesPerBonusAbove != null)
        {
            config.freeGamesExtraAbove = freeGames.extraGamesPerBonusAbove.above;
            config.freeGamesExtraPerBonus = freeGames.extraGamesPerBonusAbove.games;
        }
    }

    internal static PlayerData ConvertToPlayerData(ServerPlayer serverPlayer, int defaultBetIndex = 0)
    {
        return new PlayerData
        {
            balance = serverPlayer != null ? serverPlayer.balance : 0,
            currentBetIndex = defaultBetIndex
        };
    }

    /// <summary>
    /// Converts one Diamond Crush result into the client's SpinResult (GameExplanation.md §3).
    /// betAmount is accepted for signature stability but not used: the server always sends the
    /// post-spin balance, and the fallback below works off the already-deducted local balance.
    /// </summary>
    internal static SpinResult ConvertServerResponseToSpinResult(ServerSpinResponse serverResponse, double currentBalance, double betAmount, GameConfig gameConfig)
    {
        var payload = serverResponse?.payload;
        int columns = gameConfig != null ? gameConfig.reelCount : FallbackBoardSize;
        int rows = gameConfig != null ? gameConfig.rowCount : FallbackBoardSize;

        // grandTotalWin is the game's total and passes straight through. Nothing is summed here.
        double totalWin = payload?.grandTotalWin ?? 0;
        double newBalance = serverResponse?.player?.balance ?? CalculateNewBalance(currentBalance, totalWin);

        var result = new SpinResult
        {
            winAmount = totalWin,
            playerData = new PlayerData
            {
                balance = newBalance,
                currentBetIndex = 0
            },
            freeGames = ConvertFreeGames(payload?.freeGames),

            totalBet = payload?.totalBetAmount ?? 0,
            meterBet = payload?.meterBet ?? 0,
            isFreeGame = payload != null && payload.isFreeGame,
            netReturnRatio = payload?.netReturnRatio ?? 0,
            cascades = payload?.cascades ?? 0,
            maxCascadesReached = payload != null && payload.maxCascadesReached,
            meterSlicesLit = payload?.meter?.slicesLit ?? 0,
            meterSectionIndex = payload?.meter?.sectionIndex ?? 0,
            bonusDestroyed = payload?.bonusDestroyed ?? 0,

            InitialMatrix = ConvertMatrix(serverResponse?.matrix, columns, rows, "matrix"),
            lineWinAmount = payload?.winAmount ?? 0
        };

        if (payload?.steps == null || payload.steps.Count == 0)
        {
            UnityEngine.Debug.LogError("[InitDataConverter] Result carried no steps — there is nothing to play.");
        }
        else
        {
            int persistingId = gameConfig?.GetWild(WildKind.Persisting)?.symbolId ?? -1;
            for (int i = 0; i < payload.steps.Count; i++)
            {
                if (payload.steps[i] == null) continue;
                result.TumbleSteps.Add(ConvertStep(payload.steps[i], columns, rows, persistingId, $"steps[{i}]"));
            }

            if (payload.cascades + 1 != result.TumbleSteps.Count)
            {
                UnityEngine.Debug.LogError($"[InitDataConverter] Result says {payload.cascades} cascades but carries {result.TumbleSteps.Count} steps (expected cascades + 1).");
            }
        }

        // (AT) AT's reels land on the end board.
        int[,] endBoard = result.TumbleSteps.Count > 0
            ? result.TumbleSteps[result.TumbleSteps.Count - 1].MatrixBefore
            : result.InitialMatrix;
        result.resultMatrix = ToColumnLists(endBoard, columns, rows);

        return result;
    }

    // Never returns null, so the controller can read it without guarding every access. A missing
    // block is an ordinary base game: not in the free games.
    private static FreeGamesData ConvertFreeGames(ServerFreeGamesResult server)
    {
        var data = new FreeGamesData();
        if (server == null) return data;

        data.present = true;
        data.triggered = server.triggered;
        data.inFreeGames = server.inFreeGames;
        data.isCompleted = !server.inFreeGames;
        data.awarded = server.awarded;
        data.total = server.total;
        data.played = server.played;
        data.totalAwarded = server.total;
        data.remaining = server.remaining;
        data.totalWin = server.totalFreeGamesWin;
        return data;
    }

    private static TumbleStep ConvertStep(ServerStep server, int columns, int rows, int persistingId, string source)
    {
        var step = new TumbleStep
        {
            Index = server.index,
            MatrixBefore = ConvertMatrix(server.matrix, columns, rows, $"{source}.matrix"),
            BonusDestroyed = server.bonusDestroyed,
            StepWinAmount = server.winAmount,
            MeterSlicesAfter = server.meterSlicesAfter
        };

        ConvertWatermarkCells(server.activeWatermarks, step.ActiveWatermarks, $"{source}.activeWatermarks");
        ConvertWatermarkCells(server.newWatermarks, step.NewWatermarks, $"{source}.newWatermarks");

        if (server.groups != null)
        {
            foreach (ServerGroup group in server.groups)
            {
                if (group == null) continue;
                var matchGroup = new MatchGroup { SymbolId = group.symbolId };
                AddPositions(group.positions, matchGroup.Positions);
                step.Groups.Add(matchGroup);
            }
        }

        if (server.activatedWilds != null)
        {
            for (int i = 0; i < server.activatedWilds.Count; i++)
            {
                WildCell wild = ConvertWildCell(server.activatedWilds[i], $"{source}.activatedWilds[{i}]");
                if (wild != null) step.ActivatedWilds.Add(wild);
            }
        }

        ConvertWildPairsOfStep(server.wildPairs, step, source);
        ConvertPayPhases(server.paySteps, step, source);
        ConvertExplosions(server.explosions, step, source);
        AddPositions(server.transformedToPersisting, step.TransformedToPersisting);

        if (server.matrixAfterCascade != null)
        {
            step.MatrixAfter = ConvertMatrix(server.matrixAfterCascade, columns, rows, $"{source}.matrixAfterCascade");
            BuildFallsAndSpawns(step, server.refill, columns, rows, persistingId, source);
        }
        else if (server.refill != null)
        {
            UnityEngine.Debug.LogError($"[InitDataConverter] {source} has a refill but no matrixAfterCascade — the refill is ignored.");
        }

        return step;
    }

    private static void ConvertWildPairsOfStep(List<ServerWildPair> pairs, TumbleStep step, string source)
    {
        if (pairs == null) return;

        for (int i = 0; i < pairs.Count; i++)
        {
            ServerWildPair pair = pairs[i];
            if (pair == null) continue;

            string pairSource = $"{source}.wildPairs[{i}]";
            var wildPair = new WildPair
            {
                Left = ConvertWildCell(pair.left, $"{pairSource}.left"),
                Right = ConvertWildCell(pair.right, $"{pairSource}.right")
            };

            if (pair.effect == "persisting")
            {
                wildPair.MakesPersisting = true;
            }
            else if (pair.effect == "watermark")
            {
                wildPair.Watermark = ParseWatermarkColour(pair.watermark);
                if (!wildPair.Watermark.HasValue)
                {
                    UnityEngine.Debug.LogError($"[InitDataConverter] {pairSource} has an unknown watermark '{pair.watermark}'.");
                }
                AddPositions(pair.area, wildPair.Area);
            }
            else
            {
                UnityEngine.Debug.LogError($"[InitDataConverter] {pairSource} has an unknown effect '{pair.effect}'.");
            }

            step.WildPairs.Add(wildPair);
        }
    }

    private static void ConvertPayPhases(List<ServerPayStep> paySteps, TumbleStep step, string source)
    {
        if (paySteps == null) return;

        for (int i = 0; i < paySteps.Count; i++)
        {
            ServerPayStep payStep = paySteps[i];
            if (payStep == null) continue;

            string phaseSource = $"{source}.paySteps[{i}]";
            var phase = new PayPhase
            {
                Index = payStep.index,
                Kind = ParsePayPhaseKind(payStep.kind),
                Win = payStep.win,
                MeterSlicesAfter = payStep.meterSlicesAfter
            };

            if (phase.Kind == PayPhaseKind.Unknown)
            {
                UnityEngine.Debug.LogError($"[InitDataConverter] {phaseSource} has an unknown kind '{payStep.kind}' — its cells are still paid.");
            }

            if (payStep.wild != null)
            {
                phase.Wild = ConvertWildCell(new ServerWildCell
                {
                    row = payStep.wild.row,
                    col = payStep.wild.col,
                    symbolId = payStep.wild.symbolId,
                    kind = payStep.wild.kind
                }, $"{phaseSource}.wild");
                phase.Pattern = payStep.wild.pattern;
            }

            if (payStep.destroyed != null)
            {
                foreach (ServerDestroyedCell cell in payStep.destroyed)
                {
                    if (cell == null) continue;
                    DestroyedCell destroyed = ConvertDestroyedCell(cell, phaseSource);
                    phase.Cells.Add(destroyed);
                    step.ExplodedPositions.Add(destroyed.Position);
                }
            }

            step.PayPhases.Add(phase);
        }
    }

    // Each explosion is matched to its pay phase by the wild's cell (a wild explodes once a screen).
    private static void ConvertExplosions(List<ServerExplosion> explosions, TumbleStep step, string source)
    {
        if (explosions == null) return;

        for (int i = 0; i < explosions.Count; i++)
        {
            ServerExplosion explosion = explosions[i];
            if (explosion == null) continue;

            string explosionSource = $"{source}.explosions[{i}]";
            var wildExplosion = new WildExplosion
            {
                Wild = ConvertWildCell(new ServerWildCell
                {
                    row = explosion.row,
                    col = explosion.col,
                    symbolId = explosion.symbolId,
                    kind = explosion.kind
                }, explosionSource),
                Pattern = explosion.pattern
            };
            AddPositions(explosion.destroyed, wildExplosion.Destroyed);

            var position = new GridPosition(explosion.col, explosion.row);
            for (int p = 0; p < step.PayPhases.Count; p++)
            {
                PayPhase phase = step.PayPhases[p];
                if (phase.Kind == PayPhaseKind.Explosion && phase.Wild != null && phase.Wild.Position.Matches(position))
                {
                    wildExplosion.PayPhaseIndex = p;
                    break;
                }
            }

            if (wildExplosion.PayPhaseIndex < 0 && wildExplosion.Destroyed.Count > 0)
            {
                UnityEngine.Debug.LogError($"[InitDataConverter] {explosionSource} destroyed {wildExplosion.Destroyed.Count} cells but has no pay step.");
            }

            step.Explosions.Add(wildExplosion);
        }
    }

    private static DestroyedCell ConvertDestroyedCell(ServerDestroyedCell cell, string source)
    {
        var destroyed = new DestroyedCell
        {
            Position = new GridPosition(cell.col, cell.row),
            SymbolId = cell.symbolId,
            Cause = ParseDestroyCause(cell.cause),
            Multiplier = cell.multiplier,
            PaysOnMeter = cell.paysOnMeter,
            MeterSlice = cell.meterSlice,
            SectionIndex = cell.sectionIndex,
            SectionValue = cell.sectionValue,
            Win = cell.win
        };

        if (destroyed.Cause == DestroyCause.Unknown)
        {
            UnityEngine.Debug.LogError($"[InitDataConverter] {source}: the cell at row {cell.row}, col {cell.col} has an unknown cause '{cell.cause}'.");
        }

        AddColours(cell.watermarks, destroyed.Watermarks, source);
        return destroyed;
    }

    // Null when the kind is unknown (logged).
    private static WildCell ConvertWildCell(ServerWildCell server, string source)
    {
        if (server == null) return null;

        WildKind? kind = ParseWildKind(server.kind);
        if (!kind.HasValue)
        {
            UnityEngine.Debug.LogError($"[InitDataConverter] {source} has an unknown wild kind '{server.kind}'.");
            return null;
        }

        return new WildCell
        {
            Position = new GridPosition(server.col, server.row),
            SymbolId = server.symbolId,
            Kind = kind.Value
        };
    }

    private static void ConvertWatermarkCells(List<ServerWatermarkCell> server, List<WatermarkCell> into, string source)
    {
        if (server == null) return;

        foreach (ServerWatermarkCell cell in server)
        {
            if (cell == null) continue;
            var watermarkCell = new WatermarkCell { Position = new GridPosition(cell.col, cell.row) };
            AddColours(cell.watermarks, watermarkCell.Colours, source);
            into.Add(watermarkCell);
        }
    }

    private static void AddColours(List<string> colours, List<WatermarkColour> into, string source)
    {
        if (colours == null) return;

        foreach (string name in colours)
        {
            WatermarkColour? colour = ParseWatermarkColour(name);
            if (colour.HasValue) into.Add(colour.Value);
            else UnityEngine.Debug.LogError($"[InitDataConverter] {source} has an unknown watermark colour '{name}'.");
        }
    }

    private static void AddPositions(List<ServerCell> cells, List<GridPosition> into)
    {
        if (cells == null) return;

        foreach (ServerCell cell in cells)
        {
            if (cell != null) into.Add(new GridPosition(cell.col, cell.row));
        }
    }

    private static PayPhaseKind ParsePayPhaseKind(string kind)
    {
        switch (kind)
        {
            case "groups": return PayPhaseKind.Groups;
            case "watermark": return PayPhaseKind.Watermark;
            case "explosion": return PayPhaseKind.Explosion;
            default: return PayPhaseKind.Unknown;
        }
    }

    private static DestroyCause ParseDestroyCause(string cause)
    {
        switch (cause)
        {
            case "group": return DestroyCause.Group;
            case "watermark": return DestroyCause.Watermark;
            case "wildSpent": return DestroyCause.WildSpent;
            case "explosion": return DestroyCause.Explosion;
            case "persistingRemoved": return DestroyCause.PersistingRemoved;
            default: return DestroyCause.Unknown;
        }
    }

    // The fall, read off the server's data (GameExplanation.md §3, "What the client can rely on"):
    // in each column the destroyed cells go, the survivors drop to the bottom keeping their order, and
    // refill[col] fills the top, top to bottom. A wild in TransformedToPersisting is a survivor that
    // is now the Persisting Wild. Nothing is decided here: the board this rebuilds is checked against
    // the server's matrixAfterCascade, which stays the board the client shows.
    private static void BuildFallsAndSpawns(TumbleStep step, List<List<string>> refill, int columns, int rows, int persistingId, string source)
    {
        if (step.MatrixBefore == null || step.MatrixAfter == null) return;

        var destroyed = new bool[columns, rows];
        foreach (GridPosition position in step.ExplodedPositions)
        {
            if (InBoard(position, columns, rows)) destroyed[position.Column, position.Row] = true;
            else UnityEngine.Debug.LogError($"[InitDataConverter] {source} destroys a cell outside the board: row {position.Row}, col {position.Column}.");
        }

        var transformed = new bool[columns, rows];
        foreach (GridPosition position in step.TransformedToPersisting)
        {
            if (InBoard(position, columns, rows)) transformed[position.Column, position.Row] = true;
        }

        var rebuilt = new int[columns, rows];
        for (int col = 0; col < columns; col++)
        {
            // Survivors, bottom up.
            int target = rows - 1;
            for (int row = rows - 1; row >= 0; row--)
            {
                if (destroyed[col, row]) continue;

                int symbol = transformed[col, row] && persistingId >= 0 ? persistingId : step.MatrixBefore[col, row];
                rebuilt[col, target] = symbol;
                if (row != target) step.FallingSymbols.Add(new SymbolFallInfo(col, row, target, symbol));
                target--;
            }

            // Rows 0 .. target are empty: the column's refill falls into them, top to bottom.
            int empty = target + 1;
            List<string> newSymbols = refill != null && col < refill.Count ? refill[col] : null;
            int sent = newSymbols != null ? newSymbols.Count : 0;
            if (sent != empty)
            {
                UnityEngine.Debug.LogError($"[InitDataConverter] {source}.refill[{col}] has {sent} symbols but the column lost {empty}.");
            }

            for (int row = 0; row < empty; row++)
            {
                int symbol = -1;
                if (row < sent && !int.TryParse(newSymbols[row], out symbol))
                {
                    UnityEngine.Debug.LogError($"[InitDataConverter] {source}.refill[{col}][{row}] is not a symbol id: '{newSymbols[row]}'.");
                    symbol = -1;
                }
                rebuilt[col, row] = symbol;
                step.NewSpawns.Add(new NewSpawnInfo(col, row, symbol));
            }
        }

        for (int col = 0; col < columns; col++)
        {
            for (int row = 0; row < rows; row++)
            {
                if (rebuilt[col, row] != step.MatrixAfter[col, row])
                {
                    UnityEngine.Debug.LogError($"[InitDataConverter] {source}: the fall doesn't reach the server's matrixAfterCascade (first difference at row {row}, col {col}: {rebuilt[col, row]} vs {step.MatrixAfter[col, row]}).");
                    return;
                }
            }
        }
    }

    private static bool InBoard(GridPosition position, int columns, int rows)
    {
        return position.Column >= 0 && position.Column < columns && position.Row >= 0 && position.Row < rows;
    }

    // Row-major [row][col] strings in, [col, row] ids out; row 0 stays the top. A missing or
    // unreadable cell is logged and reads -1 (0 is a real symbol). Null when the matrix is missing.
    private static int[,] ConvertMatrix(List<List<string>> serverMatrix, int columns, int rows, string source)
    {
        if (serverMatrix == null || serverMatrix.Count == 0)
        {
            UnityEngine.Debug.LogError($"[InitDataConverter] Result carried no {source}.");
            return null;
        }

        if (serverMatrix.Count != rows)
        {
            UnityEngine.Debug.LogError($"[InitDataConverter] {source} has {serverMatrix.Count} rows; the board has {rows}.");
        }

        var matrix = new int[columns, rows];
        for (int row = 0; row < rows; row++)
        {
            for (int col = 0; col < columns; col++)
            {
                if (row >= serverMatrix.Count || serverMatrix[row] == null || col >= serverMatrix[row].Count)
                {
                    UnityEngine.Debug.LogError($"[InitDataConverter] {source} has no cell at row {row}, col {col}.");
                    matrix[col, row] = -1;
                    continue;
                }

                if (!int.TryParse(serverMatrix[row][col], out int symbolId))
                {
                    UnityEngine.Debug.LogError($"[InitDataConverter] {source} cell at row {row}, col {col} is not a symbol id: '{serverMatrix[row][col]}'.");
                    symbolId = -1;
                }
                matrix[col, row] = symbolId;
            }
        }
        return matrix;
    }

    // [col][row] lists (the opening board SocketIOManager makes) as the board's [col, row]. A short or
    // missing column reads -1 (no symbol). Null in, null out.
    internal static int[,] ToBoard(List<List<int>> columnLists, int columns, int rows)
    {
        if (columnLists == null) return null;

        var board = new int[columns, rows];
        for (int col = 0; col < columns; col++)
        {
            for (int row = 0; row < rows; row++)
            {
                bool present = col < columnLists.Count && columnLists[col] != null && row < columnLists[col].Count;
                board[col, row] = present ? columnLists[col][row] : -1;
            }
        }
        return board;
    }

    // (AT) The [col][row] lists AT's reels take.
    private static List<List<int>> ToColumnLists(int[,] board, int columns, int rows)
    {
        if (board == null) return null;

        var lists = new List<List<int>>(columns);
        for (int col = 0; col < columns; col++)
        {
            var column = new List<int>(rows);
            for (int row = 0; row < rows; row++) column.Add(board[col, row]);
            lists.Add(column);
        }
        return lists;
    }

    // currentBalance already reflects StartSpin()'s optimistic upfront deduction of the total bet,
    // so only the win is added back. Only reached if the server omits a balance.
    private static double CalculateNewBalance(double currentBalance, double winAmount)
    {
        return currentBalance + winAmount;
    }
}

#endregion
