namespace MTGEngine.Core;

/// <summary>A game object: a card or token in some zone, with the state that's per-object (tapped, damage, counters, attachment, who controls it).</summary>
public sealed record GameObject(
    ObjectId Id,
    CardDefinition Card,
    PlayerId Owner,
    PlayerId Controller,
    Zone Zone,
    bool Tapped = false,
    int Damage = 0,
    bool EnteredThisTurn = false,
    ImmutableDictionary<string, int> Counters = null,
    ObjectId? AttachedTo = null,
    bool Attacking = false,
    ObjectId? Blocking = null,
    bool FaceDown = false,
    int ZoneChangeCount = 0,
    ImmutableHashSet<string> CastWith = null,
    ImmutableDictionary<string, string> Choices = null,
    ManaPool SpentToCast = null,
    ImmutableList<ManaOrigin> SpentFrom = null,
    CardDefinition OriginalCard = null,
    int? CopyUntilTurn = null,
    bool PhasedOut = false,
    bool Transformed = false,
    CardDefinition FrontFace = null,
    PlayerId? AttachedToPlayer = null,
    ImmutableList<ObjectId> AlsoBlocking = null,
    ObjectId? PairedWith = null,
    ImmutableHashSet<PlayerId> KnownTo = null,
    int Timestamp = 0,
    ImmutableDictionary<string, int> CounterStamps = null,
    ImmutableList<CopyLayer> CopyLayers = null,
    GameObject MeldedWith = null,
    CardDefinition Model = null,
    TargetRef? AttackTarget = null,
    ImmutableDictionary<ObjectId, int> DamageBySource = null,
    ImmutableHashSet<TargetRef> DealtDamageTo = null)
{
    // AttackTarget: what an attacking creature attacks (508.1b), a player, a planeswalker or a battle; null for the
    // defending player (a creature put onto the battlefield attacking), and an empty TargetRef for nothing once what it
    // attacked was removed from combat (506.4c). Read through Game.AttackTargetOf.
    // CopyLayers: the copy effects on it that still last (layer 1), oldest first; Card is the latest one's copy, and
    // OriginalCard what it is under them all (Copies.cs).
    // Timestamp: when the permanent entered the battlefield or was last attached (613.7), from GameState.Clock; the
    // order its static abilities' effects apply in among others of the same layer. CounterStamps: when a keyword
    // counter of each kind was last put on it ("put a flying counter on that creature" after it lost all abilities).
    // Model: what "the chosen creature" was as it was chosen, for what makes another a copy of it (Metamorphic Alteration).
    // MeldedWith: a melded permanent's other card (Game.MeldPair), held in it while it's on the battlefield; both cards
    // go wherever the permanent goes.

    /// <summary>Whether <paramref name="player"/> knows what this card is while it's in a hidden zone: it was revealed or looked at, or it went to a hand or library from a public zone. The owner always knows their own hand.</summary>
    public bool IsKnownTo(PlayerId player) => KnownTo?.Contains(player) == true || Zone == Zone.Hand && Owner == player;

    /// <summary>How the object was cast, while it's the spell or the permanent that spell became: "Kicked", "AdditionalCost", an alternative cost's name.</summary>
    public bool WasCastWith(string how) => CastWith?.Contains(how) == true;

    /// <summary>Whether this creature is blocking <paramref name="attacker"/>: the first it blocks, or ("can block an additional creature") another.</summary>
    public bool Blocks(ObjectId attacker) => Blocking == attacker || AlsoBlocking?.Contains(attacker) == true;

    /// <summary>Every attacker this creature is blocking.</summary>
    public IEnumerable<ObjectId> BlockingAll => Blocking is { } first ? (AlsoBlocking ?? ImmutableList<ObjectId>.Empty).Insert(0, first) : [];

    /// <summary>A choice made for the object ("as this enters, choose a color"), by kind: "Color", "CreatureType", "CardName", …</summary>
    public string Chosen(string kind) => Choices?.GetValueOrDefault(kind);

    /// <summary>The choice that records the x a spell was cast with: "this creature enters with x +1/+1 counters on it", "when this creature enters, draw x cards".</summary>
    public const string PaidX = "X";

    /// <summary>The permanent whose ability put this one onto the battlefield, where that ability asks ("if it wasn't put onto the battlefield with this ability").</summary>
    public const string PutWithThis = "PutWithThis";

    /// <summary>The cards a spell's delve exiled, as ids ("if a creature card with flying was exiled with this creature's delve ability").</summary>
    public const string Delved = "Delved";

    /// <summary>The x this spell, or the permanent it became, was cast with; 0 where none was chosen.</summary>
    public int XPaid => int.TryParse(Chosen(PaidX), out var x) ? x : 0;

    public ImmutableDictionary<string, int> CounterMap => Counters ?? ImmutableDictionary<string, int>.Empty;

    public int CountersOf(string kind) => CounterMap.GetValueOrDefault(kind);

    /// <summary>How many counters it has of any kind: what the game marks beside them (a class's level, echo paid, monstrous) is none.</summary>
    public int CountersInAll => CounterMap.Where(x => x.Value > 0 && !Game.IsMarkerCounter(x.Key)).Sum(x => x.Value);

    public bool IsToken => Card.IsToken;

    /// <summary>
    /// Whether this is a split card with both halves' characteristics: anywhere but the stack, or cast fused (709.4). A room is a
    /// split card too, but a permanent has those of its open doors only (709.5).
    /// </summary>
    public bool BothHalves => Card.Back is not null && !Transformed && (Card.Layout == CardLayout.Split && (Zone != Zone.Stack || WasCastWith("Fused"))
        || Card.Layout == CardLayout.Room && (Zone == Zone.Battlefield ? Game.FullyUnlocked(this) : Zone != Zone.Stack));

    /// <summary>
    /// Its mana value: a split card's is both halves' together, but on the stack (709.4); on the stack, X is what was chosen for
    /// it, and 0 anywhere else (202.3e).
    /// </summary>
    public int ManaValue => InDisguise ? ManaCostNow.ManaValue : Zone == Zone.Battlefield && Game.IsRoom(this) && Game.UnlockedDoorsOf(this) is not 1 and var doors ? doors == 0 ? 0 : Card.ManaCost.ManaValue + ((Transformed ? FrontFace : Card.Back)?.ManaCost.ManaValue ?? 0)
        : (BothHalves ? Card.ManaCost.ManaValue + Card.Back.ManaCost.ManaValue : Card.ManaCost.ManaValue) + (Zone == Zone.Stack ? Card.ManaCost.X * XPaid : 0);

    /// <summary>Whether it's a spell or permanent with a mana cost other than its card's: face down it has none (708.2), cast as a prototype it has the prototype's (718.3b).</summary>
    bool InDisguise => Zone is Zone.Battlefield or Zone.Stack && (FaceDown || WasCastWith("Prototyped"));

    /// <summary>Its mana cost as it stands now, for its mana value and for devotion.</summary>
    public ManaCost ManaCostNow => !InDisguise ? Card.ManaCost : FaceDown ? ManaCost.Free : Characteristics.Prototyped(Card).ManaCost;

    public bool OnBattlefield => Zone == Zone.Battlefield;

    public override string ToString() => $"{Card.Name}{Id}";
}

/// <summary>A spell or ability on the stack: who controls it, where it came from, what it does, what it targets, and X.</summary>
/// <param name="SubjectZoneChanges">The zone-change count of the object a trigger is about as it triggered: "that spell" once it has left the stack is read as it last was there (rule 608.2h).</param>
public sealed record StackItem(
    int Id,
    PlayerId Controller,
    ObjectId? Source,
    StackKind Kind,
    ImmutableList<Effect> Effects,
    ImmutableList<TargetRef> Targets,
    int X = 0,
    ObjectId? Spell = null,
    string Description = null,
    ImmutableList<Cost> Costs = null,
    TargetRef? Subject = null,
    int AbilityIndex = -1,
    ImmutableDictionary<string, ImmutableList<TargetRef>> Bindings = null,
    int? DelayedId = null,
    ImmutableList<int> TargetCounts = null,
    int? Amount = null,
    int SubjectZoneChanges = -1,
    ImmutableList<int> TargetZoneChanges = null,
    ImmutableHashSet<Color> SpentColors = null,
    ManaPool SpentToActivate = null,
    int SourceZoneChanges = -1,
    bool FinalChapter = false,
    ImmutableList<ManaOrigin> SpentFromToActivate = null,
    int LifePaid = 0,
    int SacrificedToActivate = 0,
    ImmutableList<int> Shares = null)
{
    /// <summary>The x that what it divides among its targets is defined as ("where x is the number of Mountains you control as you cast this spell"), counted as it was put on the stack.</summary>
    public int? Divides { get; init; }

    /// <summary>
    /// Of an activated ability, the zone-change count of its source once its costs were paid: a source that has moved since is another object
    /// (400.7), which "return this creature to its owner's hand" or "put a charge counter on this artifact" doesn't find. -1 where unknown.
    /// </summary>
    public int SourceOncePaid { get; init; } = -1;

    /// <summary>Of a reflexive trigger ("when you do, …"), what it knows of what was done; null for any other.</summary>
    public WhatWasDone Done { get; init; }

    // FinalChapter: a saga's final chapter ability ("whenever the final chapter ability of a saga you control triggers").
    // SpentColors: of an activated ability, the colors of the mana spent on its cost ("a source of your choice that shares a color with
    // the mana spent on this activation cost").
    // TargetZoneChanges: each object target's zone-change count as the item was put on the stack (or its targets
    // changed), so one that left its zone is a new object and no longer a legal target (rules 400.7, 608.2b).
    public override string ToString() => Description ?? (Spell is not null ? $"spell {Spell}" : $"ability of {Source}");
}

public enum StackKind { Spell, Activated, Triggered }

/// <summary>A pump or keyword grant that lasts until a turn ends (or forever, for one with no end).</summary>
/// <remarks><see cref="KeywordCosts"/>: the keywords given with a cost of their own ("that card gains flashback {0} until end of turn").</remarks>
/// <summary>One vote in a vote: who voted, and for which option.</summary>
public sealed record VoteCast(PlayerId Voter, string Choice, ObjectId? Object = null);

public sealed record TemporaryEffect(ObjectId Target, int Power, int Toughness, ImmutableList<string> Keywords, int? UntilEndOfTurn, StatsMod BaseStats = null, bool LosesAbilities = false, ImmutableList<string> Restrictions = null, ImmutableList<Ability> Abilities = null, bool DoesntUntap = false, int? UntapSteps = null, TypeChange TypeChange = null, ImmutableList<CombatRule> CombatRules = null,
    Condition While = null, ObjectId? WhileSource = null, PlayerId? WhileController = null, int WhileSourceZoneChanges = -1, Event Until = null, bool Standing = false,
    ImmutableList<KeywordInstance> KeywordCosts = null, ImmutableList<string> LosesKeywords = null, bool KeepsManaAbilities = false, int Timestamp = 0)
{
    /// <summary>Keywords it can't have while this lasts, whatever gives them ("can't have hexproof or shroud", Arcane Lighthouse).</summary>
    public ImmutableList<string> CantHaveKeywords { get; init; } = [];

    /// <summary>"Switch its power and toughness": applied after everything else that changes them, whenever that began (613.4d).</summary>
    public bool Switches { get; init; }

    /// <summary>"Doesn't untap during your next untap step": whose untap step is meant, where it isn't that of whoever controls the permanent then.</summary>
    public PlayerId? UntapStepOf { get; init; }

    /// <summary>What gave the power and toughness it adds, for whoever shows it: the spell or the permanent whose ability it was.</summary>
    public ObjectId? From { get; init; }

    // LosesKeywords: "target creature loses flying until end of turn". KeepsManaAbilities: a loss of all abilities "except
    // mana abilities". Timestamp: when the effect began (GameState.Clock), its place among the other effects of its layer.

    /// <summary>Whether a lasting effect is in force: "for as long as you control this creature" holds, and "until this leaves the battlefield" hasn't happened.</summary>
    public bool ActiveIn(GameState state)
    {
        if (WhileSourceZoneChanges >= 0 && (WhileSource is not { } holder || state.Object(holder) is not { Zone: Zone.Battlefield } source || source.ZoneChangeCount != WhileSourceZoneChanges))
            return false;
        // (Conditions that ask for each other's objects without end: the inner one doesn't hold.)
        if (While is not null && Characteristics.JudgingDepth > 8)
            return false;
        return While is null || Characteristics.Judging(() => Conditions.Evaluate(While, EffectContext.Snapshot(state, WhileController ?? default, WhileSource))) == true;
    }
}

/// <summary>"Target player can't cast instant or sorcery spells this turn", "you can't play lands": who, what, judged from whose side, and until when.</summary>
public sealed record PlayRestriction(PlayerId Player, string Verb, Selector What, ObjectId? Source, PlayerId Controller, int? ExpiresAfterTurn, bool OrActivate = false, Quantity MoreThan = null, Selector Abilities = null, string PlayerBinding = null)
{
    /// <summary>"During that player's next turn" (Azor, the Lawbringer): the turn it was made in; it holds in their turns after that one only.</summary>
    public int? InTheirTurnAfter { get; init; }

    /// <summary>The keywords the next spell it names has ("the next spell you cast this turn has convoke").</summary>
    public IReadOnlyList<KeywordInstance> Keywords { get; init; } = [];

    /// <summary>What the next spell it names enters with ("that creature enters with an additional +1/+1 counter on it").</summary>
    public IReadOnlyList<Effect> With { get; init; } = [];

    /// <summary>What may be paid for the next spell it names instead of its mana cost.</summary>
    public AlternativeCost Alternative { get; init; }
}

/// <summary>
/// Damage that can't be prevented: "damage can't be prevented this turn", "damage dealt by this creature can't be
/// prevented", "combat damage dealt by creatures can't be prevented this turn". A null source means any source;
/// <see cref="Self"/> means the holder. Only damage to a recipient it names, where it names one: fixed as it's made
/// (<see cref="To"/>: "damage that would be dealt to that creature this turn") or read as damage is dealt
/// (<see cref="ToSelector"/>); with <see cref="NoRedirect"/> that damage can't be dealt instead to anything else either.
/// </summary>
public sealed record UnpreventableDamage(Selector Source, ObjectId? Holder, PlayerId Controller, bool CombatOnly, int? ExpiresAfterTurn,
    ImmutableList<TargetRef> To = null, Selector ToSelector = null, bool NoRedirect = false, int FromTurn = 0);

/// <summary>Players who can't gain life, from a one-shot effect: "players can't gain life this turn", "that player can't gain life for the rest of the game".</summary>
/// <summary>
/// A change to what <paramref name="Player"/>'s spells cost that an effect set up: "the next spell you cast this turn
/// costs {1} less to cast", "artifact spells you cast this turn cost {1} less". <paramref name="X"/> is the effect's x
/// as it resolved; a <paramref name="NextOnly"/> change is used up by the first spell it fits.
/// </summary>
public sealed record CostChange(PlayerId Player, CostModification Modification, ObjectId? Source, PlayerId Controller, int X, int? ExpiresAfterTurn, bool NextOnly = false);

/// <summary>
/// "You control target player during that player's next turn": <paramref name="Controller"/> makes
/// <paramref name="Player"/>'s decisions for the <paramref name="Period"/> said ("Turn", "CombatPhase") of that
/// player's next turn. It waits until that turn comes, is <paramref name="Active"/> through the period, and is gone after.
/// </summary>
public sealed record PlayerControl(PlayerId Player, PlayerId Controller, string Period, bool Active = false);

/// <remarks>WhileOn: "for as long as this creature remains on the battlefield", in force while that permanent (as it was, WhileOnZoneChanges) is there.</remarks>
public sealed record LifeGainBan(ImmutableList<PlayerId> Players, int? ExpiresAfterTurn, string Action = null, ObjectId? WhileOn = null, int WhileOnZoneChanges = 0);

/// <summary>A card a permanent exiled, for "cards exiled with this artifact".</summary>
/// <summary>On turn <see cref="Turn"/>, <see cref="Blocker"/> blocks <see cref="Attacker"/> if able; with no blocker, something blocks it if able.</summary>
/// <param name="All">"All creatures able to block target creature this turn do so": which creatures those are, whenever blockers are declared, those that came after it among them.</param>
public sealed record BlockRequirement(ObjectId? Blocker, ObjectId Attacker, int Turn, ObjectFilter All = null)
{
    /// <summary>"This combat": which combat of the turn it is for (Game.CombatsBegun); null for the whole turn.</summary>
    public int? Combat { get; init; }
}

/// <summary>
/// "You choose which creatures block this combat": <paramref name="Chooser"/> declares the blocks in <paramref name="Turn"/>'s combats,
/// or with <paramref name="Attackers"/>, the attackers ("you choose which creatures attack this turn").
/// </summary>
/// <remarks>How: "RandomPiles" (Game.RandomPiles) for blocks declared by piles assigned at random instead. Combat: the one combat of the turn it is for, counted from 1; null for all.</remarks>
public sealed record BlockChoice(PlayerId Chooser, int Turn, bool Attackers = false, string How = null, int? Combat = null);

// Controller: whose ability or spell exiled it ("if it was exiled by an ability you controlled").
// By: the player who exiled the card where the effect names one ("that player exiles the top card of one of their opponents' libraries").
public sealed record ExileLink(ObjectId Source, int SourceZoneChanges, ObjectId Card, int CardZoneChanges, PlayerId? By = null, PlayerId? Controller = null);

/// <summary>"That planeswalker enters with an additional loyalty counter on it": what a spell on the stack does as the permanent it becomes enters (Game.EntryReplacements).</summary>
public sealed record EntryRider(ObjectId Spell, int SpellZoneChanges, ImmutableList<MTGRulesIR.Model.Effect> With, bool Tapped = false);

/// <summary>A link from a permanent to what it exiled "until this leaves the battlefield".</summary>
/// <remarks><paramref name="FromHand"/>: cards exiled from a hand, which return there rather than to the battlefield (Valki, God of Lies).</remarks>
public sealed record LinkedExile(ObjectId Source, int SourceZoneChanges, ImmutableList<(ObjectId Card, int ZoneChangeCount)> Exiled, ImmutableHashSet<ObjectId> FromHand = null)
{
    /// <summary>"Until an opponent becomes the monarch": the player whose opponent it takes, whatever becomes of the source; null for a source's own leaving.</summary>
    public PlayerId? MonarchNot { get; init; }

    /// <summary>Cards exiled from a graveyard, which return there (Idol of Endurance; 610.3).</summary>
    public ImmutableHashSet<ObjectId> FromGraveyard { get; init; }
}

/// <summary>A trigger an effect set up for later: "when that creature dies this turn, …". One-shot; gone after it fires or its turn ends.</summary>
/// <summary>A trigger set up by an effect: one that fires once ("at the beginning of the next end step, …"), or one that keeps firing until it expires ("until end of turn, whenever …").</summary>
/// <param name="Subjects">Every object the trigger is about, where its effect speaks of several ("exile each creature … return those cards at the beginning of the next end step").</param>
/// <param name="Bindings">What the bindings its effect names meant in the ability that set it up ("choose target opponent. … when it regenerates this way, that player may draw a card").</param>
public sealed record DelayedTrigger(int Id, Event When, Effect Effect, PlayerId Controller, ObjectId? Source, TargetRef? Subject, int? ExpiresAfterTurn, bool Repeats = false, ImmutableList<TargetRef> Subjects = null, int? AtCombat = null, ImmutableDictionary<string, ImmutableList<TargetRef>> Bindings = null, Event Until = null)
{
    /// <summary>The source's zone-change count as the trigger was set up, where it was on the battlefield; else -1.</summary>
    public int SourceZoneChanges { get; init; } = -1;

    /// <summary>"At the beginning of the end step on your next turn": the turn it was set up in, whose end step isn't the one.</summary>
    public int? NotInTurn { get; init; }
}

/// <summary>Mana in a pool that a restriction limits, with the object whose ability made it (for "spend this mana only to activate abilities of artifacts").</summary>
/// <summary>Mana a player was given by <see cref="Source"/>, as that source was when it made it ("for each mana from a treasure spent to cast it").</summary>
public sealed record ManaOrigin(ObjectId Source, Color? Color, int Amount, GameObject Made, ManaSpentRider Rider = null);

public sealed record RestrictedMana(Color? Color, int Amount, ManaRestriction Restriction, ObjectId Source, PlayerId Controller);

public sealed record PlayerState(
    PlayerId Id,
    string Name,
    int Life,
    ImmutableList<ObjectId> Library,
    ImmutableList<ObjectId> Hand,
    ImmutableList<ObjectId> Graveyard,
    ImmutableList<ObjectId> Exile,
    ManaPool Pool,
    int LandsPlayedThisTurn = 0,
    int ExtraLandsThisTurn = 0,
    bool Lost = false,
    int Poison = 0,
    bool DrewFromEmptyLibrary = false,
    int LifeGainedThisTurn = 0,
    int LifeLostThisTurn = 0,
    int SpellsCastThisTurn = 0,
    int Energy = 0,
    ImmutableList<RestrictedMana> Restricted = null,
    ImmutableList<ManaOrigin> Origins = null,
    int Speed = 0,
    int SpeedRaisedOnTurn = 0,
    ImmutableList<KeptMana> KeptMana = null,
    int DungeonRoom = 0,
    int DungeonsCompleted = 0,
    string Dungeon = null,
    ImmutableHashSet<string> CompletedDungeonNames = null,
    int ManaSpentOnSpellsThisTurn = 0,
    bool CitysBlessing = false,
    bool EnduringStory = false,
    int TurnsBegun = 0,
    int RingTempted = 0,
    ObjectId? RingBearer = null,
    int RingBearerZoneChanges = 0,
    ImmutableDictionary<string, int> Counters = null,
    // The life this player began with, where it isn't the game's own (GameState.StartingLife).
    int? BeganWith = null)
{
    /// <summary>A player's counters of a kind other than poison and energy ("you get an experience counter", rad counters), by the kind's name; every kind together when it's null ("for each counter among players").</summary>
    public int CountersOf(string kind) =>
        kind switch { null => Poison + Energy + (Counters?.Values.Sum() ?? 0), "poison" => Poison, "energy" or "e" => Energy, _ => Counters?.GetValueOrDefault(kind) ?? 0 };

    /// <summary>Mana in the pool that can be spent only on some things ("spend this mana only to cast creature spells"), apart from <see cref="Pool"/>.</summary>
    public ImmutableList<RestrictedMana> RestrictedList => Restricted ?? ImmutableList<RestrictedMana>.Empty;

    /// <summary>Mana of the pool that doesn't empty from it as steps and phases end (Game.LastingMana).</summary>
    public ImmutableList<KeptMana> KeptManaList => KeptMana ?? ImmutableList<KeptMana>.Empty;

    /// <summary>Where the mana in the pool came from, as far as a source made it, oldest first.</summary>
    public ImmutableList<ManaOrigin> OriginList => Origins ?? ImmutableList<ManaOrigin>.Empty;

    public ImmutableList<ObjectId> ZoneList(Zone zone) =>
        zone switch
        {
            Zone.Library => Library,
            Zone.Hand => Hand,
            Zone.Graveyard => Graveyard,
            Zone.Exile => Exile,
            _ => ImmutableList<ObjectId>.Empty,
        };

    public PlayerState WithZoneList(Zone zone, ImmutableList<ObjectId> list) =>
        zone switch
        {
            Zone.Library => this with { Library = list },
            Zone.Hand => this with { Hand = list },
            Zone.Graveyard => this with { Graveyard = list },
            Zone.Exile => this with { Exile = list },
            _ => this,
        };
}

/// <summary>
/// Answers about a state, kept for as long as the state is: states are immutable, so an answer holds. Several threads may ask at once
/// (rollouts from the same position); two may then work the same thing out, and either's answer stands.
/// </summary>
internal sealed class StateAnswers
{
    /// <summary>Objects' characteristics (<see cref="Characteristics.Of"/>).</summary>
    public readonly TraitsKnown Traits = new();

    public (Effect Effect, Selector Objects, GameObject Source)[] Statics, PlainStatics;
    public (Effect Effect, GameObject Source)[] Active;
    public Characteristics.Reach Reaching;

    /// <summary>Whether an active static gives cards somewhere other than the battlefield keywords (Game.GrantedInZone); worked out when first asked.</summary>
    // (In one word, not a bool?: another thread may read it as it is written.)
    public bool GrantsInZones(GameState state)
    {
        if (_grantsInZones == 0)
            _grantsInZones = Characteristics.ActiveStatics(state).Any(x => x.Effect is Pump { Keywords.Count: > 0, Objects: ObjectSelector { Filter.Zone: not null } }) ? 1 : -1;
        return _grantsInZones > 0;
    }
    int _grantsInZones;

    /// <summary>The abilities of permanents that say what may not be played, or as though it had flash (Game.RestrictionsOn).</summary>
    public (GameObject Source, StaticAbility Ability)[] Restricting;

    /// <summary>What each player's permanents could be tapped for (ManaPayment.Sources), where that is the same whatever the mana is for.</summary>
    sealed record Tapped(PlayerId Player, ManaPayment.Source[] Sources, Tapped Next);
    Tapped _tapped;

    public ManaPayment.Source[] TappedBy(PlayerId player)
    {
        for (var x = Volatile.Read(ref _tapped); x is not null; x = x.Next)
            if (x.Player == player)
                return x.Sources;
        return null;
    }

    public void KeepTapped(PlayerId player, ManaPayment.Source[] sources) => Volatile.Write(ref _tapped, new(player, sources, Volatile.Read(ref _tapped)));

    /// <summary>
    /// Characteristics by the very object they are of (a record's hash would go through all it holds, its card too), in lists by the object's id.
    /// There is one of these to nearly every state of a playout, so it takes no locks: of two threads that add to a list at once, one's answer
    /// may be lost, and is worked out again.
    /// </summary>
    public sealed class TraitsKnown
    {
        sealed record Entry(GameObject Object, bool WithStatics, Characteristics Traits, Entry Next);

        readonly Entry[] _entries = new Entry[32];

        public Characteristics Of(GameObject obj, bool withStatics)
        {
            for (var x = Volatile.Read(ref _entries[obj.Id.Value & 31]); x is not null; x = x.Next)
                if (ReferenceEquals(x.Object, obj) && x.WithStatics == withStatics)
                    return x.Traits;
            return null;
        }

        public void Add(GameObject obj, bool withStatics, Characteristics traits)
        {
            ref var first = ref _entries[obj.Id.Value & 31];
            Volatile.Write(ref first, new Entry(obj, withStatics, traits, Volatile.Read(ref first)));
        }
    }
}

/// <summary>
/// The whole state of a game, immutable: every change is a <see cref="GameEvent"/> applied by <see cref="Reducer"/>,
/// so the event log replays to the state and any state can be copied for lookahead by keeping a reference.
/// </summary>
public sealed record GameState(
    ImmutableArray<PlayerState> Players,
    ObjectMap Objects,
    ImmutableList<StackItem> Stack,
    int Turn,
    PlayerId ActivePlayer,
    Step Step,
    PlayerId Priority,
    ImmutableList<TemporaryEffect> Temporary,
    int NextObjectId,
    int NextStackId,
    bool Over = false,
    PlayerId? Winner = null,
    int ConsecutivePasses = 0,
    bool CombatDamageDealt = false,
    bool ExtraTurn = false,
    ImmutableList<ObjectId> AttackedThisTurn = null,
    ImmutableList<ImmutableList<ObjectId>> Bands = null,
    ImmutableList<ObjectId> DiedThisTurn = null,
    ImmutableDictionary<string, int> ActivationsThisTurn = null,
    ImmutableList<DelayedTrigger> Delayed = null,
    ImmutableDictionary<string, int> AbilityResolutionsThisTurn = null,
    int NextDelayedId = 1,
    ImmutableList<PreventionShield> Shields = null,
    int NextShieldId = 1,
    ImmutableList<PlayPermission> Permissions = null,
    ImmutableList<ZoneReplacement> ZoneReplacements = null,
    ImmutableList<DrawReplacement> DrawReplacements = null,
    ImmutableList<GameEvent> ThisTurnEvents = null,
    ImmutableList<GameEvent> LastTurnEvents = null,
    ImmutableDictionary<PlayerId, ImmutableList<GameEvent>> LastTurnEventsByPlayer = null,
    ImmutableList<LinkedExile> LinkedExiles = null,
    ImmutableList<ExileLink> ExileLinks = null,
    ImmutableList<PlayRestriction> PlayRestrictions = null,
    ImmutableList<(PlayerId Player, Step Step)> SkipNext = null,
    ImmutableList<ControlEffect> ControlEffects = null,
    ImmutableDictionary<ObjectId, GameObject> LastKnown = null,
    ImmutableList<BlockRequirement> BlockRequirements = null,
    ImmutableList<BlockChoice> BlockChoices = null,
    ImmutableList<UnpreventableDamage> Unpreventable = null,
    ImmutableList<LifeGainBan> LifeGainBans = null,
    string DayNight = null,
    int StartingLife = 20,
    ImmutableList<CostChange> CostChanges = null,
    ImmutableList<PlayerControl> PlayerControls = null,
    ImmutableList<GameEvent> GameEvents = null,
    int Clock = 0,
    ImmutableDictionary<ObjectId, GameObject> LastOnStack = null,
    ImmutableDictionary<ObjectId, ImmutableList<GameObject>> AttachedAsLeft = null,
    ImmutableList<EntryRider> EntryRiders = null,
    ImmutableDictionary<ObjectId, Characteristics> LastKnownTraits = null,
    ImmutableDictionary<ObjectId, GameObject> Outside = null,
    PlayerId? Monarch = null,
    PlayerId? Initiative = null,
    ImmutableList<VoteCast> Votes = null,
    ImmutableList<(BlockersDeclared Blocks, GameState Then)> AsBlocked = null)
{
    /// <summary>Where the ids of cards outside the game start: apart from the game's own, so a sideboard doesn't move them.</summary>
    public const int OutsideIds = 1_000_000;

    /// <summary>The cards <paramref name="player"/> owns outside the game (their sideboard).</summary>
    public IEnumerable<GameObject> OutsideOf(PlayerId player) => (Outside?.Values ?? []).Where(x => x.Owner == player).OrderBy(x => x.Id.Value);

    /// <summary>The companion <paramref name="player"/> revealed before the game, while it is still outside it (702.139).</summary>
    public GameObject CompanionOf(PlayerId player) => Outside is null ? null : OutsideOf(player).FirstOrDefault(x => x.Chosen(nameof(CompanionRevealed)) is not null);

    /// <summary>What spells on the stack will do as they enter (<see cref="EntryRider"/>).</summary>
    public ImmutableList<EntryRider> EntryRiderList => EntryRiders ?? ImmutableList<EntryRider>.Empty;

    // Clock: the last timestamp given (a permanent entering or being attached, an effect beginning); see GameObject.Timestamp.
    /// <summary>
    /// What a spell was as it last left the stack (resolved, countered, or moved): "that spell's mana value" read after it
    /// has resolved into a permanent or been countered, x included (rule 608.2h).
    /// </summary>
    public GameObject LastOnStackOf(ObjectId id) => LastOnStack?.GetValueOrDefault(id);

    /// <summary>
    /// What was attached to a permanent as it last left the battlefield, each as it was then: "if an aura you controlled was
    /// attached to it", "for each aura you controlled that was attached to it", read after it died.
    /// </summary>
    public ImmutableList<GameObject> AttachedAsItLeft(ObjectId id) => AttachedAsLeft?.GetValueOrDefault(id) ?? ImmutableList<GameObject>.Empty;

    /// <summary>
    /// What the game has kept of its whole course: the events <see cref="History.Kept"/> keeps, with each turn's and step's
    /// beginning, for "since your last upkeep" and "an opponent previously dealt damage by it" (see <see cref="History"/>).
    /// </summary>
    public ImmutableList<GameEvent> GameEventList => GameEvents ?? ImmutableList<GameEvent>.Empty;

    /// <summary>Players whose decisions another player makes, now or in a turn to come (see <see cref="PlayerControl"/>).</summary>
    public ImmutableList<PlayerControl> PlayerControlList => PlayerControls ?? ImmutableList<PlayerControl>.Empty;

    /// <summary>Who makes <paramref name="player"/>'s decisions now: the player, or whoever controls them this turn (the one who took control last).</summary>
    public PlayerId DecidingFor(PlayerId player) => PlayerControls?.LastOrDefault(x => x.Active && x.Player == player)?.Controller ?? player;

    /// <summary>The cost changes effects have set up (see <see cref="CostChange"/>).</summary>
    public ImmutableList<CostChange> CostChangeList => CostChanges ?? ImmutableList<CostChange>.Empty;

    /// <summary>Banding: the bands attacking this combat (creatures with banding and up to one without, attacking together).</summary>
    public ImmutableList<ImmutableList<ObjectId>> BandList => Bands ?? ImmutableList<ImmutableList<ObjectId>>.Empty;

    /// <summary>Blocks required this turn: "target creature blocks this creature this turn if able", "must be blocked this turn if able".</summary>
    public ImmutableList<BlockRequirement> BlockRequirementList => (BlockRequirements ?? ImmutableList<BlockRequirement>.Empty).Where(x => x.Turn == Turn && (x.Combat is null || Game.CombatsBegun(this) <= x.Combat)).ToImmutableList();

    /// <summary>
    /// What a permanent was as it last left the battlefield, for "if it had a death counter on it" read after it died:
    /// last known information.
    /// </summary>
    public GameObject LastKnownOf(ObjectId id) => LastKnown?.GetValueOrDefault(id);

    /// <summary>
    /// A permanent's characteristics as it last was on the battlefield (608.2h), with the effects of permanents that left
    /// alongside it: the power of a creature that died in a wrath along with the lord that pumped it.
    /// </summary>
    public Characteristics LastKnownTraitsOf(ObjectId id) => LastKnownTraits?.GetValueOrDefault(id);

    /// <summary>The effects that change who controls permanents (see <see cref="ControlEffect"/>).</summary>
    public ImmutableList<ControlEffect> ControlEffectList => ControlEffects ?? ImmutableList<ControlEffect>.Empty;

    /// <summary>Steps players skip the next time they come: "you skip your next untap step".</summary>
    public ImmutableList<(PlayerId Player, Step Step)> SkipList => SkipNext ?? ImmutableList<(PlayerId, Step)>.Empty;

    public ImmutableList<ExileLink> ExileLinkList => ExileLinks ?? ImmutableList<ExileLink>.Empty;
    public ImmutableList<PlayRestriction> PlayRestrictionList => PlayRestrictions ?? ImmutableList<PlayRestriction>.Empty;
    public ImmutableList<UnpreventableDamage> UnpreventableList => Unpreventable ?? ImmutableList<UnpreventableDamage>.Empty;
    public ImmutableList<LifeGainBan> LifeGainBanList => LifeGainBans ?? ImmutableList<LifeGainBan>.Empty;

    public ImmutableList<LinkedExile> LinkedExileList => LinkedExiles ?? ImmutableList<LinkedExile>.Empty;

    /// <summary>What happened this turn and last turn, for "if a creature died this turn" (see <see cref="History"/>).</summary>
    public ImmutableList<GameEvent> ThisTurnEventList => ThisTurnEvents ?? ImmutableList<GameEvent>.Empty;
    public ImmutableList<GameEvent> LastTurnEventList => LastTurnEvents ?? ImmutableList<GameEvent>.Empty;

    /// <summary>What happened during the player's last turn (the turn they were the active player), for "if it attacked during your last turn".</summary>
    public ImmutableList<GameEvent> LastTurnEventsOf(PlayerId player) => LastTurnEventsByPlayer?.GetValueOrDefault(player) ?? ImmutableList<GameEvent>.Empty;

    public ImmutableList<ZoneReplacement> ZoneReplacementList => ZoneReplacements ?? ImmutableList<ZoneReplacement>.Empty;

    public ImmutableList<DrawReplacement> DrawReplacementList => DrawReplacements ?? ImmutableList<DrawReplacement>.Empty;

    public ImmutableList<PlayPermission> PermissionList => Permissions ?? ImmutableList<PlayPermission>.Empty;

    public ImmutableList<PreventionShield> ShieldList => Shields ?? ImmutableList<PreventionShield>.Empty;

    public ImmutableDictionary<string, int> Activations => ActivationsThisTurn ?? ImmutableDictionary<string, int>.Empty;

    public ImmutableList<DelayedTrigger> DelayedTriggers => Delayed ?? ImmutableList<DelayedTrigger>.Empty;

    public PlayerState Player(PlayerId id) => Players[id.Value];

    /// <summary>
    /// The key an ability's resolutions this turn are counted under: its source and which of its abilities it is (by its
    /// index, or failing one its description: never an object's identity, which a copied game doesn't share).
    /// </summary>
    public static string ResolutionKey(StackItem item) =>
        item.AbilityIndex >= 0 ? $"{item.Source?.Value}:#{item.AbilityIndex}" : $"{item.Source?.Value}:{item.Description}";

    public GameObject Object(ObjectId id) => Objects.TryGetValue(id, out var found) ? found : Outside is not null && Outside.TryGetValue(id, out var outside) ? outside : null;

    /// <summary>The permanents on the battlefield, leaving out those phased out (treated as though they don't exist).</summary>
    public IEnumerable<GameObject> Battlefield => Lists.Battlefield;

    /// <summary>Emblems: objects in the command zone, whose abilities work from there.</summary>
    public IEnumerable<GameObject> Emblems => Lists.Emblems;

    /// <summary>Whether a permanent's card has one be a copy for as long as it says so (Metamorphic Alteration).</summary>
    public bool CopiesStand => Lists.CopiesStand;

    /// <summary>The permanents and emblems in order, worked out once for the same objects: they're asked for at every turn.</summary>
    sealed class ObjectLists(ObjectMap objects)
    {
        public readonly ObjectMap Of = objects;
        IReadOnlyList<GameObject> _battlefield, _emblems;
        bool? _copiesStand;
        public bool CopiesStand => _copiesStand ??= Battlefield.Any(x => CardFacts.Of(x.Card).MakesCopies);
        public IReadOnlyList<GameObject> Battlefield => _battlefield ??= Array.AsReadOnly(Array.FindAll(Of.All, x => x.Zone == Zone.Battlefield && !x.PhasedOut).OrderBy(x => x.Id.Value).ToArray());
        public IReadOnlyList<GameObject> Emblems => _emblems ??= Array.AsReadOnly(Array.FindAll(Of.All, x => x.Zone == Zone.Command && x.Card.Types.Contains("Emblem")).OrderBy(x => x.Id.Value).ToArray());
    }

    /// <summary>Every object, in the order of their ids.</summary>
    public IReadOnlyList<GameObject> All => Objects.Values;

    /// <summary>Something kept with a state that is no part of it: two states alike but for it are equal.</summary>
    internal struct Aside<T> : IEquatable<Aside<T>> where T : class
    {
        public T Value;
        public readonly bool Equals(Aside<T> other) => true;
        public override readonly bool Equals(object other) => other is Aside<T>;
        public override readonly int GetHashCode() => 0;
    }

    // (A state made from this one with the same objects takes the lists along; one with others makes its own.)
    Aside<ObjectLists> _lists;
    ObjectLists Lists
    {
        get
        {
            var known = System.Threading.Volatile.Read(ref _lists.Value);
            if (known is null || !ReferenceEquals(known.Of, Objects))
                System.Threading.Volatile.Write(ref _lists.Value, known = new(Objects));
            return known;
        }
    }

    sealed record Answered(GameState Of, StateAnswers Answers);
    Aside<Answered> _answers;

    /// <summary>What has been worked out about this very state (<see cref="StateAnswers"/>).</summary>
    internal StateAnswers Answers
    {
        get
        {
            // (A state made from this one takes the reference along, and makes its own at its first question.)
            var known = System.Threading.Volatile.Read(ref _answers.Value);
            if (known is null || !ReferenceEquals(known.Of, this))
                System.Threading.Volatile.Write(ref _answers.Value, known = new(this, new()));
            return known.Answers;
        }
    }

    /// <summary>
    /// <paramref name="next"/>, made from this state, with the same answers: only for one that differs in who has priority and how many
    /// have passed, which nothing kept there depends on.
    /// </summary>
    internal GameState AnsweringAs(GameState next)
    {
        next._answers.Value = new(next, Answers);
        return next;
    }

    public IEnumerable<GameObject> InZone(Zone zone) => All.Where(x => x.Zone == zone).OrderBy(x => x.Id.Value);

    public IEnumerable<GameObject> InZone(Zone zone, PlayerId player) =>
        zone is Zone.Battlefield or Zone.Stack
            ? InZone(zone).Where(x => x.Controller == player)
            : Player(player).ZoneList(zone).Select(Object).Where(x => x is not null);

    public IEnumerable<PlayerId> PlayerIds => Players.Select(x => x.Id);

    public IEnumerable<PlayerId> PlayersInGame => Players.Where(x => !x.Lost).Select(x => x.Id);

    public IEnumerable<PlayerId> OpponentsOf(PlayerId player) => PlayersInGame.Where(x => x != player);

    /// <summary>Players from <paramref name="first"/> around the table.</summary>
    public IEnumerable<PlayerId> TurnOrderFrom(PlayerId first) =>
        Enumerable.Range(0, Players.Length).Select(i => new PlayerId((first.Value + i) % Players.Length)).Where(x => !Player(x).Lost);

    public PlayerId NextInTurnOrder(PlayerId player) =>
        TurnOrderFrom(new PlayerId((player.Value + 1) % Players.Length)).First();

    public GameState WithPlayer(PlayerState player) => this with { Players = Players.SetItem(player.Id.Value, player) };

    public GameState WithObject(GameObject obj) => this with { Objects = Objects.SetItem(obj.Id, obj) };

    public bool IsMainPhase => Step is Step.Main1 or Step.Main2;

    public bool StackIsEmpty => Stack.Count == 0;
}
