namespace MTGDuel.Server.Views;

// What the client is sent. Ids are the engine's: an object's ObjectId value, a player's PlayerId value (their place in
// this game's turn order, so it changes between games of a match; Seat is the match's fixed seat).

/// <summary>A game as one seat sees it.</summary>
public sealed record SeatView(
    string MatchId,
    int GameNumber,
    int Viewer,
    int Turn,
    int ActivePlayer,
    string Step,
    int PriorityPlayer,
    IReadOnlyList<PlayerView> Players,
    IReadOnlyList<ObjectView> Objects,
    IReadOnlyList<StackItemView> Stack,
    bool Over,
    int? Winner,
    bool RevealAll,
    // Fast mode: the bot's permanents that just came in without the screen having held on their casting: pointed out as they enter.
    IReadOnlyList<int> Entered = null);

public sealed record PlayerView(
    int Id,
    int Seat,
    string Name,
    int Life,
    int Poison,
    int Energy,
    int LibraryCount,
    IReadOnlyList<int> Hand,
    IReadOnlyList<int> Graveyard,
    IReadOnlyList<int> Exile,
    IReadOnlyList<int> LibraryKnown,
    ManaView Pool,
    int LandsPlayedThisTurn,
    bool Lost,
    ClockView Clock,
    int Speed = 0,
    bool CitysBlessing = false,
    IReadOnlyList<MayPlayView> MayPlay = null,
    bool Monarch = false,
    bool Initiative = false,
    IReadOnlyDictionary<string, int> Counters = null,
    // Their companion, revealed before the game, while it is still outside it.
    int? Companion = null);

/// <summary>
/// A card in exile its player may play now (Clockwork Percussionist's, Painter's Studio's): the permanent whose permission
/// it is, while that's on the battlefield, and until when, as a player reads it ("This turn"; null: no end).
/// </summary>
public sealed record MayPlayView(int Card, int? Source, string Until);

public sealed record ManaView(int W, int U, int B, int R, int G, int C);

public sealed record ClockView(long RemainingMs, bool Running);

/// <summary>
/// A game object the seat can see, or (<see cref="Hidden"/>) one it knows only exists: a card in an opponent's hand.
/// Characteristics are the current ones (after continuous effects); <see cref="BasePower"/> and the like are printed,
/// for marking what's changed.
/// </summary>
public sealed record ObjectView(
    int Id,
    string Zone,
    int Owner,
    int Controller,
    bool Hidden,
    string Name = null,
    string CardName = null,
    bool BackFace = false,
    bool FaceDown = false,
    bool Token = false,
    string ManaCost = null,
    IReadOnlyList<string> Supertypes = null,
    IReadOnlyList<string> Types = null,
    IReadOnlyList<string> Subtypes = null,
    IReadOnlyList<string> Colors = null,
    IReadOnlyList<string> Keywords = null,
    int? Power = null,
    int? Toughness = null,
    int? BasePower = null,
    int? BaseToughness = null,
    int? Loyalty = null,
    IReadOnlyDictionary<string, int> Counters = null,
    int Damage = 0,
    bool Tapped = false,
    bool Sick = false,
    bool Attacking = false,
    IReadOnlyList<int> Blocking = null,
    int? AttachedTo = null,
    int? AttachedToPlayer = null,
    bool PhasedOut = false,
    IReadOnlyList<string> Skipped = null,
    string Printing = null,
    IReadOnlyList<int> Holding = null,
    IReadOnlyList<bool> Doors = null,
    TargetView AttackTarget = null,
    // What it can't do now, or must, as a player reads it ("Can't attack", "Can't be blocked"): marked on the card.
    IReadOnlyList<string> Limits = null,
    // It has lost all its abilities (Unable to Scream): its text is greyed out.
    bool LostAbilities = false,
    // The ability words on it whose condition holds now ("Delirium" with four card types in its controller's graveyard).
    IReadOnlyList<string> Active = null,
    // What adds to its power and toughness besides its counters, each source apart: marked on the card.
    IReadOnlyList<BuffView> Buffs = null,
    // An emblem's ability as printed, shown beside its player (it has no card to look up).
    string Text = null,
    // A rule of the house: an emblem that is for both players (Game.OfTheHouse).
    bool? House = null,
    // A copy of another card: the name of the card it really is (Mockingbird, drawn as the creature it copied).
    string Copier = null,
    // How many abilities a token has, to tell apart the tokens printed under its name.
    int? TokenAbilities = null);

/// <summary>Power and toughness something gives a permanent. <see cref="Kind"/>: "turn" (it ends), "attached" (by an aura or equipment on it), "static" (as long as another permanent, or its own ability, says so).</summary>
public sealed record BuffView(string Kind, string From, int Power, int Toughness);

// Gone: the name a target object had, when it has since left the game (a token's target read "#122").
public sealed record TargetView(int? Object, int? Player, int? Ability = null, string Gone = null);

public sealed record StackItemView(int Id, int Controller, string Kind, int? Source, string SourceName, string CardName, string Text, IReadOnlyList<TargetView> Targets, int X);

/// <summary>One thing a player with priority may do: <see cref="Kind"/> is pass, land, cast, activate or mana (a mana ability).</summary>
/// <remarks>
/// <see cref="Face"/> and <see cref="Cost"/>: for a card with two halves that can be cast (a split card, a room, an
/// adventure, a modal card), the half the option casts or plays and that half's mana cost. <see cref="Disabled"/>: a half
/// that can't be cast now, listed so the card always shows both (its <see cref="Index"/> is -1; it can't be chosen).
/// <see cref="ViaLand"/>: a spell castable only once a land from the hand is played (Play.LandAssist): the index plays the
/// land, and the screen then casts the spell.
/// </remarks>
public sealed record ActionOption(int Index, string Kind, int? Object, string Text, int MaxX = 0, bool Free = false, int Alternative = -1, bool Back = false, int AbilityIndex = -1,
    string Face = null, string Cost = null, bool Disabled = false, bool AutoPay = false, bool ViaLand = false);

public sealed record BlockOption(int Blocker, int Attacker);

/// <summary>
/// A decision put to a seat. <see cref="Kind"/>: action, targets, mulligan, bottom, attackers, blockers, yesno, choose,
/// number. Only the fields for its kind are set. <see cref="Seq"/> must come back with the answer. <see cref="Cancelable"/>
/// (targets, number): the targets or the X of a spell being cast or an ability being activated, which the player may back out of.
/// </summary>
public sealed record PromptView(
    long Seq,
    int Player,
    string Kind,
    string Text,
    IReadOnlyList<ActionOption> Actions = null,
    IReadOnlyList<TargetView> Candidates = null,
    int Min = 0,
    int Max = 0,
    int? Source = null,
    IReadOnlyList<int> Attackers = null,
    IReadOnlyList<TargetView> Defenders = null,
    IReadOnlyList<BlockOption> Blocks = null,
    IReadOnlyList<string> Choices = null,
    bool Cancelable = false,
    string AnyName = null,
    // A trigger ordering choice: each choice's source, to show the cards.
    IReadOnlyList<int> ChoiceObjects = null,
    // Triggers were put on the stack in the default order and haven't begun to resolve: the player may change the order.
    bool Reorder = false,
    // A number: where the slider starts (an even share of what is divided), when that isn't the least.
    int? Suggested = null,
    // "divide": the creatures the source's damage (Max of it) is divided among.
    IReadOnlyList<ShareView> Shares = null,
    // "blockers", asked again: why the blocks declared aren't allowed, and which they were, to be changed.
    string Warning = null,
    IReadOnlyList<BlockOption> Declared = null,
    // "blockers": why the blocks that aren't among Blocks can't be, for whoever tries one.
    IReadOnlyList<BlockRefusal> Refusals = null,
    // In a larger game's duel: the player has a step to take back.
    bool Undo = false);

/// <summary>Why a creature can't block an attacker, or with no attacker, why it can block none.</summary>
public sealed record BlockRefusal(int Blocker, int? Attacker, string Why);

/// <summary>A creature damage may be assigned to: the least that is lethal to it, and what is suggested for it.</summary>
public sealed record ShareView(int Object, int Lethal, int Suggested);

/// <summary>A seat's answer to <see cref="PromptView"/>: the fields its kind reads. <see cref="Cancel"/>: back out of a cancelable targets prompt.</summary>
public sealed record PromptAnswer(
    long Seq,
    int Index = 0,
    IReadOnlyList<TargetView> Targets = null,
    IReadOnlyList<int> Objects = null,
    IReadOnlyList<BlockOption> Blocks = null,
    bool Yes = false,
    int Number = 0,
    bool Cancel = false,
    string Text = null,
    IReadOnlyList<int> AttackAt = null,
    // "divide": the damage for each of the prompt's shares, in their order.
    IReadOnlyList<int> Amounts = null,
    // Ctrl was held: the player keeps priority over the spell or ability this casts or activates (StopPolicy).
    bool Hold = false);

/// <summary>A line of the game log, worded for the seat it's sent to; <see cref="Objects"/> are the visible objects it names (for hover).</summary>
/// <summary>
/// A line of the game log. <see cref="Step"/>: the step it happened in. <see cref="Targets"/>: what a spell or ability it
/// tells of targets. <see cref="Cards"/>: the card names in its text, for the client to set apart.
/// </summary>
public sealed record LogLine(int Index, int Turn, string Kind, string Text, IReadOnlyList<int> Objects = null, string Step = null, IReadOnlyList<TargetView> Targets = null, IReadOnlyList<string> Cards = null);
