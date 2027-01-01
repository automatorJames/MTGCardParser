namespace MTGEngine.Core;

/// <summary>
/// Something that happened in the game. Every state change is one of these, applied by <see cref="Reducer"/>; the
/// game's log is the list of them, so a game replays from its events, and triggers, the UI and agents all read the
/// same record of what happened.
/// </summary>
public abstract record GameEvent;

public sealed record GameStarted(int Seed, ImmutableArray<string> PlayerNames) : GameEvent;
/// <summary>A player begins with these in play and so many cards more in hand (<see cref="HeadStart"/>). Said before they are put there.</summary>
public sealed record BeganAhead(PlayerId Player, ImmutableList<string> InPlay, int Cards, ImmutableList<ObjectId> Objects) : GameEvent;
/// <summary>A rule of the house (<see cref="HouseRule"/>), and the objects that hold it. Said before they are made. With a <paramref name="Wearer"/> it is what that player wears, and holds for them alone.</summary>
public sealed record HouseRuled(string Name, string Text, ImmutableList<ObjectId> Objects, PlayerId? Wearer = null) : GameEvent;
/// <param name="Extra">An extra turn ("take an extra turn after this one"), not the one turn order gave.</param>
public sealed record TurnBegan(int Turn, PlayerId Player, bool Extra = false) : GameEvent;
public sealed record StepBegan(Step Step, PlayerId Player) : GameEvent;
public sealed record PriorityGiven(PlayerId Player) : GameEvent;
public sealed record Passed(PlayerId Player) : GameEvent;
public sealed record ObjectCreated(GameObject Object, ImmutableList<ObjectId> LibraryOrder = null) : GameEvent;
public sealed record ZoneMoved(ObjectId Object, Zone From, Zone To, PlayerId Controller, bool Tapped = false, int Position = -1, bool Attached = false, ObjectId? AttachTo = null, PlayerId? LeftController = null, PlayerId? AttachToPlayer = null, bool WhileCrafting = false, bool FaceDown = false, ImmutableDictionary<string, string> EntryChoices = null, bool Transformed = false, PlayerId? EffectOf = null, bool KeepsCounters = false) : GameEvent;
public sealed record ObjectCeased(ObjectId Object) : GameEvent;
/// <summary>A graveyard's cards put in another order ("reorder your graveyard at random").</summary>
public sealed record GraveyardReordered(PlayerId Player, ImmutableList<ObjectId> Order) : GameEvent;
/// <summary>A library shuffled, and whose spell or ability had it done, if one did.</summary>
public sealed record LibraryShuffled(PlayerId Player, ImmutableList<ObjectId> Order, PlayerId? EffectOf = null) : GameEvent;
/// <summary>A card drawn; <see cref="DrawStep"/> when it is the first card drawn in its player's draw step (the turn's normal draw).</summary>
public sealed record Drew(PlayerId Player, ObjectId? Card, bool DrawStep = false) : GameEvent;
public sealed record Tapped(ObjectId Object, PlayerId? By = null) : GameEvent;
/// <summary>A creature was tapped to crew a vehicle or saddle a mount; <see cref="Assassin"/> when it was one then ("if an assassin crewed it this turn").</summary>
public sealed record Crewed(ObjectId Creature, ObjectId Vehicle, bool Saddle = false, bool Assassin = false) : GameEvent;

/// <summary>"Whenever this vehicle becomes crewed": once for each crew ability, however many creatures crewed it.</summary>
public sealed record BecameCrewed(ObjectId Vehicle, bool Saddle = false) : GameEvent;
public sealed record Untapped(ObjectId Object) : GameEvent;

/// <summary>The active player's untap step untapped these many permanents ("whenever you untap one or more permanents during your untap step").</summary>
public sealed record UntapStepUntapped(PlayerId Player, int Count) : GameEvent;

/// <summary>A permanent as the turn began: who controlled it, whether it was tapped, and which time on the battlefield it was in.</summary>
public sealed record PermanentAtTurnStart(ObjectId Object, PlayerId Controller, bool Tapped, int ZoneChangeCount);

/// <summary>
/// The battlefield as the turn began, before its untap step: "the number of untapped lands they controlled at the
/// beginning of this turn", "a creature they controlled since the beginning of the turn".
/// </summary>
public sealed record TurnBeganWith(ImmutableList<PermanentAtTurnStart> Permanents, PlayerId? Monarch = null) : GameEvent;

/// <summary>Damage dealt; <c>Excess</c> is, of damage to a creature or planeswalker, how much was beyond lethal as it was dealt (rule 120.4a).</summary>
public sealed record DamageDealt(ObjectId? Source, TargetRef Target, int Amount, bool Combat, bool Lifelink = false, bool Deathtouch = false, bool AsCounters = false, int Excess = 0, bool SingleCreatureTargetSpell = false, int Together = 0) : GameEvent;
/// <summary>A life total changed; <see cref="Source"/>, where known, is what caused it ("whenever a white instant or sorcery spell causes you to gain life").</summary>
public sealed record LifeChanged(PlayerId Player, int Delta, string Reason, ObjectId? Source = null) : GameEvent;
public sealed record CountersChanged(ObjectId Object, string Kind, int Delta, PlayerId? By = null) : GameEvent
{
    /// <summary>"When this creature becomes monstrous, create x x/x … tokens" (Hydra Broodmaster): the number of the monstrosity that made it so.</summary>
    public int? X { get; init; }
}
public sealed record ManaAdded(PlayerId Player, Color? Color, int Amount, ObjectId? Source = null) : GameEvent;
/// <summary>"If that mana is spent on a creature spell, it gains haste": the rider goes with the mana <see cref="Source"/> just made for <see cref="Player"/>.</summary>
public sealed record ManaRiderAttached(PlayerId Player, ObjectId Source, ManaSpentRider Rider) : GameEvent;

public sealed record ManaPaid(PlayerId Player, ManaPool Remaining, ImmutableList<RestrictedMana> RestrictedLeft = null, ImmutableList<ManaOrigin> OriginsLeft = null) : GameEvent;

/// <summary>Mana just added to the pool becomes restricted: "add {r}{r}{r}. spend this mana only to cast artifact spells".</summary>
public sealed record ManaRestricted(PlayerId Player, RestrictedMana Mana) : GameEvent;
/// <summary>A player's unspent mana is lost, but for what a rule keeps (<c>Keep</c>, <c>KeepRestricted</c>).</summary>
public sealed record PoolEmptied(PlayerId Player, ManaPool Keep = null, ImmutableList<RestrictedMana> KeepRestricted = null) : GameEvent;
/// <summary>A land played; <paramref name="From"/> is where it was played from ("from anywhere other than your hand").</summary>
public sealed record LandPlayed(PlayerId Player, ObjectId Land, Zone From = Zone.Hand) : GameEvent;
/// <param name="Item">The spell on the stack.</param>
/// <param name="Half">Cast as its card's other face: an adventure, a split card's second half.</param>
public sealed record SpellCast(StackItem Item, bool Half = false) : GameEvent;
public sealed record AbilityActivated(StackItem Item, bool HasTapCost = false, bool InGraveyard = false) : GameEvent;
/// <summary>Hidden cards were shown: to <paramref name="To"/> only ("look at"), or to every player.</summary>
/// <param name="By">The permanent whose standing rule revealed them ("reveal the first card you draw each turn"), for "whenever you reveal … this way"; or lets <paramref name="To"/> look any time.</param>
public sealed record Revealed(ImmutableList<ObjectId> Objects, PlayerId? To = null, ObjectId? By = null) : GameEvent;
/// <summary>A mana ability was activated (it doesn't use the stack): counted for "activate only once each turn".</summary>
public sealed record ManaAbilityActivated(ObjectId Source, int AbilityIndex, bool HasTapCost = false) : GameEvent;

/// <summary>
/// An ability's event happened with nothing of it put on the stack, for want of a target or its "if" not holding: counted, so that
/// "for the first time each turn" and "triggers only once each turn" aren't there for the next.
/// </summary>
public sealed record TriggerSpent(ObjectId Source, int AbilityIndex) : GameEvent;

/// <summary>A mana ability of <see cref="Source"/> resolved, making <see cref="Amount"/> mana ("whenever a mana ability of this creature resolves").</summary>
public sealed record ManaAbilityResolved(ObjectId Source, int Amount) : GameEvent;
public sealed record Triggered(StackItem Item) : GameEvent;
public sealed record ResolutionBegan(int StackId) : GameEvent;
public sealed record Resolved(int StackId) : GameEvent;
/// <summary><paramref name="By"/> is the controller of the spell or ability that countered it, where one did.</summary>
/// <summary>A spell or ability countered; <see cref="Item"/> is what it was (so it can be named once it's gone from the stack).</summary>
public sealed record Countered(int StackId, PlayerId? By = null, StackItem Item = null) : GameEvent;
public sealed record Fizzled(int StackId, bool Removed = false) : GameEvent;
/// <summary>Attackers were declared; <paramref name="Targets"/> is what each attacks (a player, a planeswalker, a battle), the defending player where it names none.</summary>
public sealed record AttackersDeclared(PlayerId Player, ImmutableList<ObjectId> Attackers, ImmutableDictionary<ObjectId, TargetRef> Targets = null) : GameEvent;
/// <summary>The creatures that could have been declared as attackers as attackers were declared, for "except for creatures that couldn't attack".</summary>
public sealed record AttackersAvailable(PlayerId Player, ImmutableList<ObjectId> Creatures) : GameEvent;
/// <summary>Blockers were declared: each (blocker, attacker) pairing; a blocker that may block more than one creature appears more than once.</summary>
public sealed record BlockersDeclared(PlayerId Player, ImmutableList<(ObjectId Blocker, ObjectId Attacker)> Blocks) : GameEvent;
public sealed record RemovedFromCombat(ObjectId Object) : GameEvent;
/// <summary>An attacking creature became blocked by an effect, with no creature blocking it.</summary>
public sealed record BecameBlocked(ObjectId Attacker) : GameEvent;

/// <summary>"Creatures it was blocking that hadn't become blocked by another creature this combat become unblocked."</summary>
public sealed record BecameUnblocked(ObjectId Attacker) : GameEvent;
public sealed record CombatEnded : GameEvent;
/// <summary>Banding: these attackers attack as one band this combat.</summary>
public sealed record BandFormed(ImmutableList<ObjectId> Members) : GameEvent;
public sealed record TemporaryEffectAdded(TemporaryEffect Effect) : GameEvent;
public sealed record TemporaryEffectsExpired(int Turn) : GameEvent;
/// <summary>A lasting effect ended on the event it lasted until ("until a player casts a creature spell").</summary>
public sealed record TemporaryEffectEnded(TemporaryEffect Effect) : GameEvent;
public sealed record DamageRemoved(ImmutableHashSet<ObjectId> Kept = null) : GameEvent;
public sealed record DamageRemovedFrom(ObjectId Object) : GameEvent;
public sealed record SummoningSicknessCleared(PlayerId Player) : GameEvent;
public sealed record ControlChanged(ObjectId Object, PlayerId Controller) : GameEvent;
public sealed record ControlEffectCreated(ControlEffect Effect) : GameEvent;
/// <summary>"You may play an additional land this turn."</summary>
public sealed record ExtraLandsGranted(PlayerId Player, int Count) : GameEvent;
public sealed record ControlEffectEnded(int Id) : GameEvent;
/// <summary>An attachment attached to an object, or (<see cref="ToPlayer"/>) to a player, or (neither) unattached.</summary>
public sealed record Attached(ObjectId Attachment, ObjectId? To, PlayerId? ToPlayer = null) : GameEvent;
/// <summary>A player discarded a card; <see cref="By"/> is the controller of the spell or ability that made them, when one did.</summary>
public sealed record Discarded(PlayerId Player, ObjectId Card, PlayerId? By = null) : GameEvent;
public sealed record Sacrificed(PlayerId Player, ObjectId Object, string Cause = null) : GameEvent;
/// <summary>A permanent destroyed; <paramref name="By"/> controls the spell or ability that destroyed it, when one was resolving.</summary>
public sealed record Destroyed(ObjectId Object, PlayerId? By = null) : GameEvent;
/// <summary>A permanent regenerated (tapped, removed from combat and its damage removed instead of being destroyed; "for each time it regenerated this turn"), by a standing "regenerate it instead" or a regeneration shield. <paramref name="Shield"/> is the delayed trigger ("when it regenerates this way") set up with that shield, when it was one.</summary>
public sealed record Regenerated(ObjectId Object, int? Shield = null) : GameEvent;
public sealed record Exiled(ObjectId Object) : GameEvent;
public sealed record Milled(PlayerId Player, ObjectId Card) : GameEvent;
/// <param name="By">Who put the counters, where known ("whenever you put one or more counters on a permanent or player").</param>
public sealed record PoisonChanged(PlayerId Player, int Delta, PlayerId? By = null) : GameEvent;
/// <summary>State-based actions saw that a player had drawn from an empty library: it isn't held against them at a later check (704.5b), whether it lost them the game or not.</summary>
public sealed record EmptyLibraryDrawChecked(PlayerId Player) : GameEvent;
public sealed record PlayerLost(PlayerId Player, string Reason) : GameEvent;
public sealed record GameEnded(PlayerId? Winner, string Reason) : GameEvent;
/// <summary>The game restarts (rule 727): the state begins again empty, its players at their starting life, with <paramref name="Starter"/> to take the first turn.</summary>
public sealed record GameRestarted(PlayerId Starter) : GameEvent;
/// <param name="Question">For a "may" (whose Prompt is "may"), what the player was asked: "You may put Quash into your hand?".</param>
public sealed record ChoiceMade(PlayerId Player, string Prompt, string Choice, string Question = null) : GameEvent;
public sealed record Note(string Text) : GameEvent;
public sealed record EffectSkipped(string Kind, string Why) : GameEvent;
public sealed record DelayedTriggerCreated(DelayedTrigger Trigger) : GameEvent;
public sealed record DelayedTriggerRemoved(int Id) : GameEvent;
/// <summary>A player's speed became <see cref="Speed"/> ("start your engines!"), on turn <see cref="Turn"/>.</summary>
/// <summary>A permanent put onto the battlefield attacking (ninjutsu): attacking, but it wasn't declared as an attacker.</summary>
/// <paramref name="Target"/>: what it attacks (506.3); null for the defending player.
public sealed record EnteredAttacking(ObjectId Object, TargetRef? Target = null) : GameEvent;

/// <summary>What an attacking creature attacks was chosen again.</summary>
public sealed record AttackReselected(ObjectId Object, TargetRef Target) : GameEvent;
/// <summary>A permanent put onto the battlefield blocking an attacking creature: blocking it, but it wasn't declared as a blocker.</summary>
public sealed record EnteredBlocking(ObjectId Object, ObjectId Attacker) : GameEvent;

public sealed record BlockRequired(BlockRequirement Requirement) : GameEvent;

public sealed record BlockChooserSet(BlockChoice Choice) : GameEvent;

public sealed record SpeedChanged(PlayerId Player, int Speed, int Turn) : GameEvent;

public sealed record ModesChosen(PlayerId Player, ImmutableList<int> Modes, ObjectId? Source = null) : GameEvent;
public sealed record CastOptionsChosen(ObjectId Spell, ImmutableHashSet<string> Options, ManaPool Spent = null, ImmutableList<ManaOrigin> SpentFrom = null) : GameEvent;
public sealed record SpellCopied(StackItem Item) : GameEvent;
/// <summary>"Gain control of target spell": the spell is its new controller's on the stack, and enters or resolves under them.</summary>
public sealed record SpellControlChanged(int StackId, PlayerId Player) : GameEvent;
public sealed record TargetsChanged(int StackId, ImmutableList<TargetRef> Targets, ImmutableList<int> Counts = null) : GameEvent;
/// <summary>The value of x of a spell on the stack changed ("double the value of x").</summary>
public sealed record StackXChanged(int StackId, int X) : GameEvent;
/// <summary>A spell's effects rewritten on the stack: its text changed (Game.ChangeText).</summary>
public sealed record StackEffectsChanged(int StackId, ImmutableList<Effect> Effects) : GameEvent;
/// <summary>An object becoming a copy (layer 1) until a turn ends, for good, or for as long as <paramref name="Lasts"/> says (Copies.cs).</summary>
public sealed record BecameCopy(ObjectId Object, CardDefinition Copy, int? UntilTurn, CopyLayer Lasts = null) : GameEvent;
/// <summary>The creature a permanent makes another a copy of was chosen: what is copied is what that creature is now (Metamorphic Alteration).</summary>
public sealed record CopyModelNoted(ObjectId Object, CardDefinition Model) : GameEvent;
/// <summary>A copy effect that lasted "for as long as …" or "until this leaves the battlefield" ending: the object is what the copies under it make it.</summary>
public sealed record CopyEnded(ObjectId Object, CopyLayer Layer) : GameEvent;
/// <param name="KnownBy">"Exile it face down": the one player who knows the card (the one who exiled it).</param>
// Unseen: "exile it face down. (You can't look at it.)" (Bomat Courier): known to no one, its controller included.
public sealed record TurnedFace(ObjectId Object, bool FaceDown, PlayerId? KnownBy = null, bool Unseen = false) : GameEvent;
/// <summary>A two-faced object turned to its other face: a transforming card's back face, a flip card's flipped half, or back to the front.</summary>
public sealed record Transformed(ObjectId Object) : GameEvent;
/// <summary>Meld: two exiled cards of a meld pair became one object, <paramref name="Object"/> showing the melded face <paramref name="Face"/> and holding <paramref name="Partner"/> (Game.MeldPair).</summary>
public sealed record Melded(ObjectId Object, ObjectId Partner, CardDefinition Face) : GameEvent;
/// <summary>It became day or night (null for neither, as a game starts).</summary>
public sealed record DayNightChanged(string State) : GameEvent;
public sealed record StepSkipScheduled(PlayerId Player, Step Step) : GameEvent;
public sealed record StepSkipped(PlayerId Player, Step Step) : GameEvent;
public sealed record TappedForMana(ObjectId Object, PlayerId Player) : GameEvent;
public sealed record ExiledWith(ExileLink Link) : GameEvent;
public sealed record EntryRiderAdded(EntryRider Rider) : GameEvent;
public sealed record PlayRestricted(PlayRestriction Restriction) : GameEvent;
/// <summary>A lasting rule about a player that ends before its turn does: "their next combat phase this turn" was skipped, "your next untap step" has come.</summary>
public sealed record PlayRestrictionEnded(PlayRestriction Restriction) : GameEvent;
public sealed record EnergyChanged(PlayerId Player, int Delta, PlayerId? By = null) : GameEvent;
/// <summary>A player's counters of another kind (experience, rad) changing by <paramref name="Delta"/>.</summary>
public sealed record PlayerCountersChanged(PlayerId Player, string Kind, int Delta, PlayerId? By = null) : GameEvent;

/// <summary>Mutate: a creature merged with the card of a mutating spell (now exiled, the merge noted on it).</summary>
public sealed record Mutated(ObjectId Object, ObjectId Card) : GameEvent;

/// <summary>Soulbond: two creatures became a pair.</summary>
public sealed record Paired(ObjectId First, ObjectId Second) : GameEvent;

/// <summary>Soulbond: a pair ended (either creature left, changed hands or stopped being a creature).</summary>
public sealed record Unpaired(ObjectId Object) : GameEvent;

/// <summary>A player gained a designation that lasts the rest of the game: the city's blessing (ascend).</summary>
public sealed record DesignationGained(PlayerId Player, string Designation) : GameEvent;

/// <summary>A player became the monarch ("you become the monarch"; or dealt the monarch combat damage), taking it from whoever had it.</summary>
public sealed record BecameMonarch(PlayerId Player) : GameEvent;
/// <summary>A player took the initiative (725), from whoever had it.</summary>
public sealed record TookInitiative(PlayerId Player) : GameEvent;
/// <summary>The players finished voting: the votes cast, read by what the vote's spell or ability does next.</summary>
public sealed record VotesCast(ImmutableList<VoteCast> Votes) : GameEvent;
public sealed record LinkedExileCreated(LinkedExile Link) : GameEvent;
public sealed record LinkedExileEnded(ObjectId Source, bool ByMonarch = false) : GameEvent;
public sealed record ZoneReplacementCreated(ZoneReplacement Replacement) : GameEvent;

/// <summary>A draw replacement was set up for a player's next draw, or (Used) stood in for it.</summary>
public sealed record DrawReplacementCreated(DrawReplacement Replacement) : GameEvent;

public sealed record DrawReplacementUsed(DrawReplacement Replacement) : GameEvent;
public sealed record UnpreventableDamageCreated(UnpreventableDamage Entry) : GameEvent;
public sealed record LifeGainBanned(LifeGainBan Ban) : GameEvent;
/// <summary>An effect changed what a player's spells cost for a time.</summary>
public sealed record CostChangeCreated(CostChange Change) : GameEvent;
/// <summary>"The next spell you cast this turn costs {1} less": that spell was cast.</summary>
public sealed record CostChangeUsed(CostChange Change) : GameEvent;
public sealed record PermissionGranted(PlayPermission Permission) : GameEvent;
/// <summary>The play permissions <paramref name="Source"/> gave are over: all of them, or those of the one grant ("you may play one of those cards", one having been played). With <paramref name="Left"/>, that one goes on for so many more cards.</summary>
public sealed record PermissionRevoked(ObjectId Source, int? Grant = null, int Left = 0) : GameEvent;
public sealed record ShieldCreated(PreventionShield Shield) : GameEvent;
public sealed record ShieldUsed(int Id, int Amount) : GameEvent;
public sealed record DamagePrevented(ObjectId? Source, TargetRef Target, int Amount) : GameEvent;
public sealed record ChoiceRecorded(ObjectId Object, string Kind, string Value) : GameEvent;

/// <summary>A player's companion, revealed before the game (702.139a): every player sees it from then on, outside the game.</summary>
public sealed record CompanionRevealed(PlayerId Player, ObjectId Card) : GameEvent;

/// <summary>{3} was paid for a player's companion; it moves to their hand next.</summary>
public sealed record CompanionTaken(PlayerId Player, ObjectId Card) : GameEvent;

/// <summary>"You control target player during that player's next turn": from that turn's beginning (or its combat's) the controller decides for the player.</summary>
public sealed record PlayerControlGained(PlayerId Player, PlayerId Controller, string Period) : GameEvent;
/// <summary>A control of a player for a time that's over: "until {this} finishes resolving", "while that spell is resolving".</summary>
public sealed record PlayerControlEnded(PlayerId Player, string Period) : GameEvent;

/// <summary>A play permission for a card now takes mana of any type ("you may spend mana as though it were mana of any type to cast that spell").</summary>
public sealed record AnyManaAllowed(ObjectId Card, PlayerId Player, bool Colorless = false) : GameEvent;

/// <summary>"Until end of turn, you don't lose this mana as steps and phases end": the player's pool isn't emptied for the rest of the turn.</summary>
public sealed record ManaKept(PlayerId Player, int UntilTurn, bool Combat, ManaPool Mana, ImmutableList<RestrictedMana> Restricted) : GameEvent;

/// <summary>A player ventured into the dungeon: into room <see cref="Room"/> of <see cref="Dungeon"/> (see Game.DungeonRoomName).</summary>
public sealed record Ventured(PlayerId Player, int Room, string Dungeon = null) : GameEvent;

/// <summary>The Ring tempted a player, who chose <see cref="Bearer"/> (as it was, <see cref="BearerZoneChanges"/>) as their Ring-bearer, or no one when they control no creature (Game.TemptWithRing).</summary>
public sealed record RingTempted(PlayerId Player, ObjectId? Bearer, int BearerZoneChanges = 0) : GameEvent;

/// <summary>A keyword action was taken: a player explored (with a creature), clashed, proliferated, blighted ...; <see cref="Object"/> is what it was done with or to, when there is one.</summary>
public sealed record KeywordActionTaken(string Keyword, PlayerId Player, ObjectId? Object = null, ObjectId? Other = null, int Amount = 0) : GameEvent;

/// <summary>
/// A permanent's cumulative upkeep was asked for: <see cref="Player"/> paid it or didn't ("whenever you pay this enchantment's
/// cumulative upkeep", "when a player doesn't pay …"); <see cref="Spent"/> is the mana a paid mana cost took ("for each {b} or {r} spent this way").
/// </summary>
public sealed record CumulativeUpkeepPaid(ObjectId Object, PlayerId Player, bool Paid, ManaPool Spent = null) : GameEvent;

/// <summary>
/// A player offered "… unless [they] pay" paid or didn't (Daze's "counter target spell unless its controller pays {1}"),
/// for the log: <paramref name="Cost"/> is the mana asked, null for another kind of cost.
/// </summary>
public sealed record UnlessPaidDecided(PlayerId Player, ObjectId? Source, bool Paid, string Cost = null, ObjectId? Kept = null) : GameEvent;

/// <summary>A player searched their library.</summary>
public sealed record LibrarySearched(PlayerId Player) : GameEvent;

/// <summary>A player completed a dungeon, having ventured out of its last room.</summary>
public sealed record DungeonCompleted(PlayerId Player, string Dungeon = null) : GameEvent;

/// <summary>A door of a room was unlocked: the front or the back half's, as the room entered or by paying for it later; <see cref="Fully"/> when it was the second.</summary>
public sealed record DoorUnlocked(ObjectId Room, bool Back, bool Fully, PlayerId Player) : GameEvent;
/// <summary>An open door of a room was locked again: the front or the back half's.</summary>
public sealed record DoorLocked(ObjectId Room, bool Back) : GameEvent;
/// <summary>A permanent phased out (or back in).</summary>
public sealed record PhaseChanged(ObjectId Object, bool Out, bool Tapped = false) : GameEvent;
public sealed record Scryed(PlayerId Player, ImmutableList<ObjectId> Top, ImmutableList<ObjectId> Bottom, bool Surveil = false) : GameEvent;

/// <summary>Applies an event to a state. The only place state changes; the rules kernel only decides which events happen.</summary>
public static class Reducer
{
    /// <summary>Where a permanent's loyalty activations this turn are kept once it has turned to its other face.</summary>
    public static string LoyaltyUsesKey(ObjectId id) => $"{id}:loyalty";

    /// <summary>The keys of an object's ability uses this turn.</summary>
    static List<string> UsesOf(GameState state, ObjectId id)
    {
        if (state.Activations.Count == 0)
            return [];
        var prefix = $"{id}:";
        return state.Activations.Keys.Where(x => x.StartsWith(prefix, StringComparison.Ordinal)).ToList();
    }

    /// <summary>A delayed trigger waiting for control of something to be lost ("when you lose control of that equipment this turn").</summary>
    static bool WaitsForControlLost(DelayedTrigger trigger) => trigger.When is ObjectEvent { Events: { } events } && events.Contains("ControlLost");

    public static GameState Apply(GameState state, GameEvent evt)
    {
        var next = ApplyCore(state, evt);
        if (evt is TurnBegan)
            return next with
            {
                LastTurnEvents = state.ThisTurnEventList,
                LastTurnEventsByPlayer = (state.LastTurnEventsByPlayer ?? ImmutableDictionary<PlayerId, ImmutableList<GameEvent>>.Empty).SetItem(state.ActivePlayer, state.ThisTurnEventList),
                ThisTurnEvents = ImmutableList<GameEvent>.Empty,
                AsBlocked = null,
                GameEvents = next.GameEventList.Add(evt),
            };
        // The game's whole course, with where each step began ("since your last upkeep").
        if (History.Kept(evt))
            return next with { ThisTurnEvents = next.ThisTurnEventList.Add(evt), GameEvents = next.GameEventList.Add(evt) };
        return evt is StepBegan ? next with { GameEvents = next.GameEventList.Add(evt) } : next;
    }

    /// <summary>
    /// "Until your next turn": as <paramref name="player"/>'s turn begins, each kind of lasting thing held until it
    /// (Interpreter.UntilNextTurnOf) ends, whatever turns came between.
    /// </summary>
    static GameState UntilNextTurnEnds(GameState state, PlayerId player) => Ends(state, Interpreter.UntilNextTurnOf(player));

    /// <summary>Ends each kind of lasting thing held until <paramref name="at"/>, one of the numbers kept apart for a player (Interpreter.UntilNextTurnOf, UntilNextEndStepOf).</summary>
    static GameState Ends(GameState state, int at)
    {
        foreach (var copy in state.All.Where(x => x.CopyUntilTurn == at).ToList())
            state = state.WithObject(copy with { Card = copy.OriginalCard ?? copy.Card, OriginalCard = null, CopyUntilTurn = null });
        return state with
        {
            Temporary = state.Temporary.RemoveAll(x => x.UntilEndOfTurn == at),
            Delayed = state.DelayedTriggers.RemoveAll(x => x.ExpiresAfterTurn == at),
            Shields = state.ShieldList.RemoveAll(x => x.ExpiresAfterTurn == at),
            Permissions = state.PermissionList.RemoveAll(x => x.ExpiresAfterTurn == at),
            ZoneReplacements = state.ZoneReplacementList.RemoveAll(x => x.ExpiresAfterTurn == at),
            DrawReplacements = state.DrawReplacementList.RemoveAll(x => x.ExpiresAfterTurn == at),
            PlayRestrictions = state.PlayRestrictionList.RemoveAll(x => x.ExpiresAfterTurn == at),
            Unpreventable = state.UnpreventableList.RemoveAll(x => x.ExpiresAfterTurn == at),
            LifeGainBans = state.LifeGainBanList.RemoveAll(x => x.ExpiresAfterTurn == at),
            CostChanges = state.CostChanges?.RemoveAll(x => x.ExpiresAfterTurn == at),
            ControlEffects = state.ControlEffects?.Select(x => x.ExpiresAfterTurn == at ? x with { Expired = true } : x).ToImmutableList(),
        };
    }

    /// <summary>
    /// "Until the end of your next turn": as <paramref name="player"/>'s turn begins, what was held until the end of
    /// their next turn (Interpreter.UntilEndOfNextTurnOf) is held until the end of this one, which then ends it as any
    /// "until end of turn" ends (an extra turn of theirs is their next turn too).
    /// </summary>
    static GameState EndOfNextTurnBegins(GameState state, PlayerId player, int turn) => Becomes(state, Interpreter.UntilEndOfNextTurnOf(player), turn);

    /// <summary>What is held until <paramref name="at"/>, a number kept apart for a player, is held until <paramref name="turn"/> from now on.</summary>
    static GameState Becomes(GameState state, int at, int turn)
    {
        int? Now(int? until) => until == at ? turn : until;
        foreach (var copy in state.All.Where(x => x.CopyUntilTurn == at || x.CopyLayers?.Any(layer => layer.UntilTurn == at) == true).ToList())
            state = state.WithObject(copy with { CopyUntilTurn = Now(copy.CopyUntilTurn), CopyLayers = copy.CopyLayers?.Select(layer => layer with { UntilTurn = Now(layer.UntilTurn) }).ToImmutableList() });
        return state with
        {
            Temporary = state.Temporary.Any(x => x.UntilEndOfTurn == at) ? state.Temporary.Select(x => x with { UntilEndOfTurn = Now(x.UntilEndOfTurn) }).ToImmutableList() : state.Temporary,
            Delayed = state.DelayedTriggers.Any(x => x.ExpiresAfterTurn == at) ? state.DelayedTriggers.Select(x => x with { ExpiresAfterTurn = Now(x.ExpiresAfterTurn) }).ToImmutableList() : state.Delayed,
            Shields = state.ShieldList.Any(x => x.ExpiresAfterTurn == at) ? state.ShieldList.Select(x => x with { ExpiresAfterTurn = Now(x.ExpiresAfterTurn) }).ToImmutableList() : state.Shields,
            Permissions = state.PermissionList.Any(x => x.ExpiresAfterTurn == at) ? state.PermissionList.Select(x => x with { ExpiresAfterTurn = Now(x.ExpiresAfterTurn) }).ToImmutableList() : state.Permissions,
            ZoneReplacements = state.ZoneReplacementList.Any(x => x.ExpiresAfterTurn == at) ? state.ZoneReplacementList.Select(x => x with { ExpiresAfterTurn = Now(x.ExpiresAfterTurn) }).ToImmutableList() : state.ZoneReplacements,
            DrawReplacements = state.DrawReplacementList.Any(x => x.ExpiresAfterTurn == at) ? state.DrawReplacementList.Select(x => x with { ExpiresAfterTurn = Now(x.ExpiresAfterTurn) }).ToImmutableList() : state.DrawReplacements,
            PlayRestrictions = state.PlayRestrictionList.Any(x => x.ExpiresAfterTurn == at) ? state.PlayRestrictionList.Select(x => x with { ExpiresAfterTurn = Now(x.ExpiresAfterTurn) }).ToImmutableList() : state.PlayRestrictions,
            Unpreventable = state.UnpreventableList.Any(x => x.ExpiresAfterTurn == at) ? state.UnpreventableList.Select(x => x with { ExpiresAfterTurn = Now(x.ExpiresAfterTurn) }).ToImmutableList() : state.Unpreventable,
            LifeGainBans = state.LifeGainBanList.Any(x => x.ExpiresAfterTurn == at) ? state.LifeGainBanList.Select(x => x with { ExpiresAfterTurn = Now(x.ExpiresAfterTurn) }).ToImmutableList() : state.LifeGainBans,
            CostChanges = state.CostChanges?.Any(x => x.ExpiresAfterTurn == at) == true ? state.CostChanges.Select(x => x with { ExpiresAfterTurn = Now(x.ExpiresAfterTurn) }).ToImmutableList() : state.CostChanges,
            ControlEffects = state.ControlEffects?.Any(x => x.ExpiresAfterTurn == at) == true ? state.ControlEffects.Select(x => x with { ExpiresAfterTurn = Now(x.ExpiresAfterTurn) }).ToImmutableList() : state.ControlEffects,
        };
    }

    /// <summary>
    /// The most counters of <paramref name="kind"/> a permanent may have by its own static ("this creature can't have more than seven
    /// dream counters on it"), a fixed number; null when it has no such limit.
    /// </summary>
    static int? CounterLimit(GameObject obj, string kind) =>
        obj.Card.Abilities.OfType<StaticAbility>().Select(x => x.Effect).OfType<CounterCap>()
            .Where(x => x.Holder is null or Self && x.Kind == kind && x.Limit is Fixed)
            .Select(x => (int?)((Fixed)x.Limit).Value).Min();

    static ImmutableDictionary<string, string> EntryChoices(GameObject obj, ZoneMoved moved)
    {
        // (A creature type chosen as a cost of the spell is the permanent's chosen type: Caller of the Hunt.)
        var choices = moved.From == Zone.Stack
            ? obj.Choices?.Where(x => x.Key is GameObject.PaidX or GameObject.Delved or "CreatureType").ToImmutableDictionary()
            : null;
        if (moved.EntryChoices is { Count: > 0 } entry)
            return (choices ?? ImmutableDictionary<string, string>.Empty).SetItems(entry);
        return choices is { Count: > 0 } ? choices : null;
    }

    static GameState ApplyCore(GameState state, GameEvent evt)
    {
        switch (evt)
        {
            // "Until your next turn" ends as that turn begins (UntilNextTurnEnds).
            case TurnBegan turn:
                // "Until the end of your next turn" now lasts through this turn (EndOfNextTurnBegins).
                // (What follows reads the state those leave, so a delayed trigger held until this turn is gone with them.)
                state = UntilNextTurnEnds(EndOfNextTurnBegins(state, turn.Player, turn.Turn), turn.Player);
                return state with
                {
                    Turn = turn.Turn,
                    ActivePlayer = turn.Player,
                    ExtraTurn = turn.Extra,
                    // What waited through the last turn's cleanup ("when you lose control of that equipment this turn") ends with it.
                    Delayed = state.DelayedTriggers.Any(x => x.ExpiresAfterTurn < turn.Turn && WaitsForControlLost(x)) ? state.DelayedTriggers.RemoveAll(x => x.ExpiresAfterTurn < turn.Turn && WaitsForControlLost(x)) : state.Delayed,
                    Step = Step.Untap,
                    Priority = turn.Player,
                    ConsecutivePasses = 0,
                    CombatDamageDealt = false,
                    AttackedThisTurn = ImmutableList<ObjectId>.Empty,
                    DiedThisTurn = ImmutableList<ObjectId>.Empty,
                    ActivationsThisTurn = ImmutableDictionary<string, int>.Empty,
                    AbilityResolutionsThisTurn = ImmutableDictionary<string, int>.Empty,
                    // "You control target player during that player's next turn": through this turn where it's theirs; a turn's control ends with it.
                    PlayerControls = state.PlayerControls is { Count: > 0 } controls
                        ? controls.Where(x => !x.Active).Select(x => x.Period == "Turn" && x.Player == turn.Player ? x with { Active = true } : x).ToImmutableList()
                        : state.PlayerControls,
                    // Each player's own turns are counted ("your first, second, or third turn of the game").
                    Players = state.Players.Select(p => p with { LandsPlayedThisTurn = 0, ExtraLandsThisTurn = 0, LifeGainedThisTurn = 0, LifeLostThisTurn = 0, SpellsCastThisTurn = 0, ManaSpentOnSpellsThisTurn = 0, TurnsBegun = p.TurnsBegun + (p.Id == turn.Player ? 1 : 0) }).ToImmutableArray(),
                };

            case StepBegan step:
                // "Until end of combat, you don't lose this mana": over once combat is.
                if (step.Step is Step.Main2 or Step.End && state.Players.Any(x => x.KeptManaList.Any(y => y.Combat)))
                    state = state with { Players = state.Players.Select(x => x with { KeptMana = x.KeptMana?.RemoveAll(y => y.Combat) }).ToImmutableArray() };
                if (step.Step == Step.End)
                    state = Ends(state, Interpreter.UntilNextEndStepOf(step.Player));
                // "Until the end of your next upkeep": the one that begins now is that upkeep, and the step after it ends it.
                if (state.Step == Step.Upkeep)
                    state = Ends(state, Interpreter.UntilThisUpkeepEnds);
                if (step.Step == Step.Upkeep)
                    state = Becomes(Ends(state, Interpreter.UntilNextUpkeepOf(step.Player)), Interpreter.UntilEndOfNextUpkeepOf(step.Player), Interpreter.UntilThisUpkeepEnds);
                return state with
                {
                    Step = step.Step,
                    Priority = step.Player,
                    ConsecutivePasses = 0,
                    // "You control target opponent during their next combat phase": from its beginning to its end.
                    PlayerControls = state.PlayerControls is { Count: > 0 } held && held.Any(x => x.Period == "CombatPhase")
                        ? step.Step is >= Step.BeginCombat and <= Step.EndCombat
                            ? held.Select(x => x.Period == "CombatPhase" && x.Player == state.ActivePlayer ? x with { Active = true } : x).ToImmutableList()
                            : held.RemoveAll(x => x.Period == "CombatPhase" && x.Active)
                        : state.PlayerControls,
                    // "… this combat": a shield made for the combat ends with it.
                    Shields = step.Step == Step.EndCombat && state.Shields is { Count: > 0 } shields ? shields.RemoveAll(x => x.ThisCombat) : state.Shields,
                };

            case PriorityGiven given:
                return state.AnsweringAs(state with { Priority = given.Player });

            case Passed:
                return state.AnsweringAs(state with { ConsecutivePasses = state.ConsecutivePasses + 1 });

            case ObjectCreated created:
            {
                var obj = created.Object;
                // A card outside the game (a sideboard's) is kept apart from the game's objects, its id from their own range.
                if (obj.Zone == Zone.Outside)
                    return state with { Outside = (state.Outside ?? ImmutableDictionary<ObjectId, GameObject>.Empty).SetItem(obj.Id, obj) };
                // A permanent or emblem created where it works gets its timestamp as it's created.
                if (obj.Zone is Zone.Battlefield or Zone.Command)
                {
                    obj = obj with { Timestamp = state.Clock + 1 };
                    state = state with { Clock = state.Clock + 1 };
                }
                var next = state with { Objects = state.Objects.SetItem(obj.Id, obj), NextObjectId = Math.Max(state.NextObjectId, obj.Id.Value + 1) };
                if (obj.Zone is Zone.Library or Zone.Hand or Zone.Graveyard or Zone.Exile)
                {
                    var owner = next.Player(obj.Owner);
                    next = next.WithPlayer(owner.WithZoneList(obj.Zone, owner.ZoneList(obj.Zone).Add(obj.Id)));
                }
                return next;
            }

            case CompanionRevealed companion when state.Outside?.GetValueOrDefault(companion.Card) is { } shown:
                return state with
                {
                    Outside = state.Outside.SetItem(shown.Id, shown with { KnownTo = [.. state.PlayerIds], Choices = (shown.Choices ?? ImmutableDictionary<string, string>.Empty).SetItem(nameof(CompanionRevealed), "true") }),
                };

            case ZoneMoved moved:
            {
                var obj = state.Object(moved.Object);
                if (obj is null)
                    return state;
                var next = state;
                var owner = next.Player(obj.Owner);
                if (moved.From is Zone.Library or Zone.Hand or Zone.Graveyard or Zone.Exile)
                    next = next.WithPlayer(owner.WithZoneList(moved.From, owner.ZoneList(moved.From).Remove(obj.Id)));
                owner = next.Player(obj.Owner);
                if (moved.To is Zone.Library or Zone.Hand or Zone.Graveyard or Zone.Exile)
                {
                    var list = owner.ZoneList(moved.To);
                    list = moved.Position >= 0 && moved.Position <= list.Count ? list.Insert(moved.Position, obj.Id) : list.Add(obj.Id);
                    next = next.WithPlayer(owner.WithZoneList(moved.To, list));
                }
                var entering = moved.To == Zone.Battlefield;
                // An object that changes zones is a new object: effects on the old one don't follow it. (A standing one is a
                // rule its card only holds for the turn — a spell's "permanents enter tapped this turn" — and stays.)
                // But what changed a permanent spell's characteristics on the stack ("the copy gains haste") goes on applying to
                // the permanent it becomes (400.7a).
                if (!(entering && moved.From == Zone.Stack) && state.Temporary.Any(x => x.Target == obj.Id && !x.Standing))
                    next = next with { Temporary = next.Temporary.RemoveAll(x => x.Target == obj.Id && !x.Standing) };
                // Nor do the old object's uses this turn: what it activated or triggered "once each turn" is not what the new one has done.
                if (UsesOf(next, obj.Id) is { Count: > 0 } uses)
                    next = next with { ActivationsThisTurn = next.Activations.RemoveRange(uses) };
                if (moved.From == Zone.Battlefield)
                {
                    // What was attached to it falls off before anything can ask whether it was modified.
                    var was = state.Battlefield.Any(x => x.AttachedTo == obj.Id && (x.Card.IsEquipment || Filters.IsAuraOnIt(x) && x.Controller == obj.Controller))
                        ? obj with { Choices = (obj.Choices ?? ImmutableDictionary<string, string>.Empty).SetItem(Filters.ModifiedAsItLeft, "true") } : obj;
                    next = next with
                    {
                        LastKnown = (next.LastKnown ?? ImmutableDictionary<ObjectId, GameObject>.Empty).SetItem(obj.Id, was),
                        LastKnownTraits = (next.LastKnownTraits ?? ImmutableDictionary<ObjectId, Characteristics>.Empty).SetItem(obj.Id, Characteristics.Settled(state, obj)),
                    };
                    // And what was attached to it then (GameState.AttachedAsItLeft).
                    var wornAsItLeft = state.Battlefield.Where(x => x.AttachedTo == obj.Id).ToImmutableList();
                    if (wornAsItLeft.Count > 0 || next.AttachedAsLeft?.ContainsKey(obj.Id) == true)
                        next = next with { AttachedAsLeft = (next.AttachedAsLeft ?? ImmutableDictionary<ObjectId, ImmutableList<GameObject>>.Empty).SetItem(obj.Id, wornAsItLeft) };
                }
                // A spell leaving the stack, as it last was there.
                if (moved.From == Zone.Stack)
                    next = next with { LastOnStack = (next.LastOnStack ?? ImmutableDictionary<ObjectId, GameObject>.Empty).SetItem(obj.Id, obj) };
                // A two-faced card keeps its face from the stack to the battlefield; anywhere else it's front face up.
                // A daybound permanent entering at night enters already with its back face up (702.145e), without transforming.
                var keepsFace = moved.To is Zone.Battlefield or Zone.Stack;
                var entersTransformed = entering && moved.Transformed && !obj.Transformed && obj.Card.Back is not null;
                // A card brought in from outside the game joins the game's objects.
                if (moved.From == Zone.Outside && next.Outside is not null)
                    next = next with { Outside = next.Outside.Remove(obj.Id) };
                // A permanent gets a new timestamp as it enters (613.7d).
                if (entering)
                    next = next with { Clock = next.Clock + 1 };
                next = next.WithObject(obj with
                {
                    // A copy is a copy only while it stays where it became one.
                    Card = entersTransformed ? obj.Card.Back : obj.OriginalCard ?? (keepsFace ? obj.Card : obj.FrontFace ?? obj.Card),
                    OriginalCard = null,
                    Transformed = entersTransformed || keepsFace && obj.Transformed,
                    FrontFace = entersTransformed ? obj.Card : keepsFace ? obj.FrontFace : null,
                    CopyUntilTurn = null,
                    CopyLayers = null,
                    Model = null,
                    Zone = moved.To,
                    Controller = moved.Controller,
                    Tapped = entering && moved.Tapped,
                    Damage = 0,
                    EnteredThisTurn = entering,
                    // ("Counters remain on Skullbriar as it moves to any zone other than a player's hand or library.")
                    // (The Fallen forgets whom it dealt damage to.)
                    DealtDamageTo = null,
                    // (A card played or put from exile leaves the counters it had there: 122.2. A spell's are what it enters with.)
                    Counters = entering && moved.From is Zone.Stack or Zone.Battlefield ? obj.Counters : moved.KeepsCounters ? obj.CounterMap.RemoveRange(obj.CounterMap.Keys.Where(Game.IsMarkerCounter).ToList()) : null,
                    CounterStamps = entering && moved.From is Zone.Stack or Zone.Battlefield || moved.KeepsCounters ? obj.CounterStamps : null,
                    AttachedTo = entering ? moved.AttachTo : null,
                    // A curse enchants a player.
                    AttachedToPlayer = entering ? moved.AttachToPlayer : null,
                    Attacking = false,
                    Blocking = null,
                    AlsoBlocking = null,
                    // (Soulbond's pair is over as either leaves, though it comes right back: Deadeye Navigator.)
                    PairedWith = null,
                    // A face-down spell becomes a face-down permanent; anything else that moves is face up.
                    // (A card manifested or cloaked enters face down too, from wherever it was.)
                    FaceDown = entering && (moved.FaceDown || moved.From is Zone.Stack or Zone.Library && obj.FaceDown),
                    ZoneChangeCount = obj.ZoneChangeCount + 1,
                    // A permanent spell keeps how it was cast, and a newly created token keeps how it was created (e.g. Embalmed); anything else is a new object without history.
                    CastWith = entering && moved.From is Zone.Stack or Zone.Command ? obj.CastWith : null,
                    SpentToCast = entering && moved.From == Zone.Stack ? obj.SpentToCast : null,
                    SpentFrom = entering && moved.From == Zone.Stack ? obj.SpentFrom : null,
                    // (The x a permanent spell was cast with is the x its entering reads, and the cards its delve exiled what it knows of them.)
                    Choices = entering ? EntryChoices(obj, moved) : null,
                    // A card that goes to a hand or library from where everyone saw it is known to everyone; one moving between
                    // hidden zones stays known to whoever knew it; anywhere else every player sees it.
                    // (A card face down where it was, as exiled face down by Scroll Rack, was seen only by those who knew it.)
                    KnownTo = moved.To is Zone.Hand or Zone.Library
                        ? moved.From is Zone.Hand or Zone.Library or Zone.Outside || obj.FaceDown && moved.From == Zone.Exile ? obj.KnownTo : [.. state.PlayerIds]
                        : null,
                    Timestamp = entering ? next.Clock : 0,
                    MeldedWith = entering ? obj.MeldedWith : null,
                });
                // A melded permanent is two cards: as it leaves the battlefield both go to the new zone, each front face up
                // and a new object, the other card just after it ("put it on top of its owner's library": both on top).
                if (obj.MeldedWith is { } partner && moved.From == Zone.Battlefield && !entering)
                {
                    var card = partner with
                    {
                        Card = partner.FrontFace ?? partner.Card, FrontFace = null, OriginalCard = null, Transformed = false, Zone = moved.To, Controller = partner.Owner,
                        Tapped = false, Damage = 0, EnteredThisTurn = false, Counters = null, CounterStamps = null, AttachedTo = null, AttachedToPlayer = null, Attacking = false,
                        Blocking = null, AlsoBlocking = null, FaceDown = false, ZoneChangeCount = partner.ZoneChangeCount + 1, CastWith = null, SpentToCast = null, SpentFrom = null,
                        Choices = null, KnownTo = moved.To is Zone.Hand or Zone.Library ? [.. state.PlayerIds] : null, Timestamp = 0, MeldedWith = null,
                    };
                    next = next with { Objects = next.Objects.SetItem(card.Id, card) };
                    if (moved.To is Zone.Library or Zone.Hand or Zone.Graveyard or Zone.Exile)
                    {
                        var partnerOwner = next.Player(card.Owner);
                        var list = partnerOwner.ZoneList(moved.To);
                        var at = list.IndexOf(obj.Id);
                        next = next.WithPlayer(partnerOwner.WithZoneList(moved.To, at >= 0 ? list.Insert(at + 1, card.Id) : list.Add(card.Id)));
                    }
                }
                // Attachments to something that left come off.
                foreach (var attached in next.Objects.Values.Where(x => x.AttachedTo == obj.Id))
                    if (!entering || moved.From == Zone.Battlefield)
                        next = next.WithObject(attached with { AttachedTo = null });
                // A planeswalker or battle being attacked that leaves the battlefield is removed from combat: its attackers go
                // on attacking, but attack nothing (506.4c).
                if (moved.From == Zone.Battlefield)
                    foreach (var attacker in next.Objects.Values.Where(x => x.Attacking && x.AttackTarget is { Object: { } attacked } && attacked == obj.Id).ToList())
                        next = next.WithObject(attacker with { AttackTarget = default(TargetRef) });
                return next;
            }

            case ObjectCeased ceased:
            {
                var obj = state.Object(ceased.Object);
                if (obj is null)
                    return state;
                var next = state;
                var owner = next.Player(obj.Owner);
                if (obj.Zone is Zone.Library or Zone.Hand or Zone.Graveyard or Zone.Exile)
                    next = next.WithPlayer(owner.WithZoneList(obj.Zone, owner.ZoneList(obj.Zone).Remove(obj.Id)));
                // A copy of a spell, gone once it resolved (to a graveyard, where it ceases): what it was stays known (a storm
                // copy of Grapeshot named in the damage it dealt).
                if (obj.IsToken && obj.Zone != Zone.Battlefield && next.LastKnown?.ContainsKey(obj.Id) != true)
                    next = next with { LastKnown = (next.LastKnown ?? ImmutableDictionary<ObjectId, GameObject>.Empty).SetItem(obj.Id, obj) };
                return next with { Objects = next.Objects.Remove(obj.Id) };
            }

            case GraveyardReordered reordered:
                return state.WithPlayer(state.Player(reordered.Player) with { Graveyard = reordered.Order });

            case EmptyLibraryDrawChecked checkedDraw:
                return state.WithPlayer(state.Player(checkedDraw.Player) with { DrewFromEmptyLibrary = false });

            case LibraryShuffled shuffled:
            {
                // Where a known card is in a library isn't known once it's shuffled.
                var next = state.WithPlayer(state.Player(shuffled.Player) with { Library = shuffled.Order });
                foreach (var id in shuffled.Order)
                    if (next.Object(id) is { KnownTo: not null } known)
                        next = next.WithObject(known with { KnownTo = null });
                return next;
            }

            case Scryed scryed:
            {
                var next = state;
                foreach (var id in scryed.Top.Concat(scryed.Bottom))
                    if (next.Object(id) is { } seen)
                        next = next.WithObject(seen with { KnownTo = (seen.KnownTo ?? []).Add(scryed.Player) });
                return next;
            }

            case Revealed revealed:
            {
                var next = state;
                foreach (var id in revealed.Objects)
                    if (next.Object(id) is { Zone: Zone.Hand or Zone.Library } or { FaceDown: true } && next.Object(id) is { } shown)
                        next = next.WithObject(shown with { KnownTo = revealed.To is { } to ? (shown.KnownTo ?? []).Add(to) : [.. state.PlayerIds] });
                return next;
            }

            case Drew drew:
            {
                var player = state.Player(drew.Player);
                if (drew.Card is null)
                    return state.WithPlayer(player with { DrewFromEmptyLibrary = true });
                var next = state.WithPlayer(player with { Library = player.Library.Remove(drew.Card.Value), Hand = player.Hand.Add(drew.Card.Value) });
                return next.WithObject(next.Object(drew.Card.Value) with { Zone = Zone.Hand });
            }

            case Tapped tapped:
                return state.Object(tapped.Object) is { } toTap ? state.WithObject(toTap with { Tapped = true }) : state;

            case Untapped untapped:
                return state.Object(untapped.Object) is { } toUntap ? state.WithObject(toUntap with { Tapped = false }) : state;

            case DamageDealt damage:
            {
                var next = state;
                if (damage.Target.Object is { } id && next.Object(id) is { } obj)
                {
                    var bySource = !damage.AsCounters && damage.Amount > 0 && damage.Source is { } dmgSrc
                        ? (obj.DamageBySource ?? ImmutableDictionary<ObjectId, int>.Empty).SetItem(dmgSrc, (obj.DamageBySource?.GetValueOrDefault(dmgSrc) ?? 0) + damage.Amount)
                        : obj.DamageBySource;
                    next = next.WithObject(obj with { Damage = obj.Damage + (damage.AsCounters ? 0 : damage.Amount), Counters = damage.Deathtouch ? obj.CounterMap.SetItem("deathtouch-damage", 1) : obj.Counters, DamageBySource = bySource });
                }
                if (damage.Amount > 0 && damage.Source is { } dealerId && next.Object(dealerId) is { } dealer
                    && (damage.Target.IsPlayer || damage.Target.Object is { } hitId && next.Object(hitId)?.Card.IsPlaneswalker == true))
                    next = next.WithObject(dealer with { DealtDamageTo = (dealer.DealtDamageTo ?? ImmutableHashSet<TargetRef>.Empty).Add(damage.Target) });
                return next;
            }

            case EnteredAttacking attacking:
                return state.Object(attacking.Object) is { } entered ? state.WithObject(entered with { Attacking = true, AttackTarget = attacking.Target }) : state;

            case AttackReselected reselected:
                return state.Object(reselected.Object) is { Attacking: true } redirected ? state.WithObject(redirected with { AttackTarget = reselected.Target }) : state;

            case EnteredBlocking blocking:
                return state.Object(blocking.Object) is { } joining
                    ? state.WithObject(joining.Blocking is null || joining.Blocking == blocking.Attacker ? joining with { Blocking = blocking.Attacker } : joining with { AlsoBlocking = (joining.AlsoBlocking ?? ImmutableList<ObjectId>.Empty).Add(blocking.Attacker) })
                    : state;

            case BlockRequired required:
                return state with { BlockRequirements = state.BlockRequirementList.Add(required.Requirement) };

            case BlockChooserSet blockChooser:
                return state with { BlockChoices = (state.BlockChoices ?? ImmutableList<BlockChoice>.Empty).Where(x => x.Turn >= state.Turn).ToImmutableList().Add(blockChooser.Choice) };

            case SpeedChanged speed:
                return state.WithPlayer(state.Player(speed.Player) with { Speed = speed.Speed, SpeedRaisedOnTurn = speed.Turn });

            case LifeChanged life:
            {
                var player = state.Player(life.Player);
                return state.WithPlayer(player with
                {
                    Life = player.Life + life.Delta,
                    LifeGainedThisTurn = player.LifeGainedThisTurn + Math.Max(0, life.Delta),
                    LifeLostThisTurn = player.LifeLostThisTurn + Math.Max(0, -life.Delta),
                });
            }

            case CountersChanged counters:
            {
                var obj = state.Object(counters.Object);
                if (obj is null)
                    return state;
                var amount = obj.CountersOf(counters.Kind) + counters.Delta;
                // "Rasputin can't have more than seven dream counters on it": counters past the limit aren't put.
                if (counters.Delta > 0 && obj.Zone == Zone.Battlefield && CounterLimit(obj, counters.Kind) is int most && amount > most)
                    amount = Math.Max(most, obj.CountersOf(counters.Kind));
                // A keyword counter put on a permanent gives it the keyword from then on: its timestamp is when it was put (613.7).
                if (counters.Delta > 0 && Characteristics.IsKeywordCounter(counters.Kind))
                {
                    state = state with { Clock = state.Clock + 1 };
                    obj = obj with { CounterStamps = (obj.CounterStamps ?? ImmutableDictionary<string, int>.Empty).SetItem(counters.Kind, state.Clock) };
                }
                return state.WithObject(obj with { Counters = amount <= 0 ? obj.CounterMap.Remove(counters.Kind) : obj.CounterMap.SetItem(counters.Kind, amount) });
            }

            case ManaAdded mana:
            {
                var player = state.Player(mana.Player);
                // Where it came from, as the source was on the battlefield (a treasure sacrificed for it is gone by the time it's spent).
                var origins = mana.Source is { } source && (state.Object(source) is { Zone: Zone.Battlefield or Zone.Stack } there ? there : state.LastKnownOf(source) ?? state.Object(source)) is { } made
                    ? player.OriginList.Add(new ManaOrigin(source, mana.Color, mana.Amount, made))
                    : player.Origins;
                return state.WithPlayer(player with { Pool = mana.Color is { } color ? player.Pool.Add(color, mana.Amount) : player.Pool.AddColorless(mana.Amount), Origins = origins });
            }

            case ManaRiderAttached attached:
            {
                var player = state.Player(attached.Player);
                return state.WithPlayer(player with { Origins = player.OriginList.Select(x => x.Source == attached.Source && x.Rider is null ? x with { Rider = attached.Rider } : x).ToImmutableList() });
            }

            case ManaPaid paid:
                return state.WithPlayer(state.Player(paid.Player) with { Pool = paid.Remaining, KeptMana = Game.StillKept(state.Player(paid.Player).KeptMana, paid.Remaining), Restricted = paid.RestrictedLeft ?? state.Player(paid.Player).Restricted, Origins = paid.OriginsLeft ?? state.Player(paid.Player).Origins });

            case ManaRestricted restricted:
            {
                var player = state.Player(restricted.Player);
                var mana = restricted.Mana;
                var pool = mana.Color is { } color
                    ? player.Pool with { Colored = player.Pool.Colored.SetItem(color, Math.Max(0, player.Pool.Of(color) - mana.Amount)) }
                    : player.Pool with { Colorless = Math.Max(0, player.Pool.Colorless - mana.Amount) };
                return state.WithPlayer(player with { Pool = pool, Restricted = player.RestrictedList.Add(mana) });
            }

            case PoolEmptied emptied:
                return state.WithPlayer(state.Player(emptied.Player) with { Pool = emptied.Keep ?? ManaPool.Empty, KeptMana = emptied.Keep is null ? null : Game.StillKept(state.Player(emptied.Player).KeptMana, emptied.Keep), Restricted = emptied.KeepRestricted is { Count: > 0 } ? emptied.KeepRestricted : null, Origins = emptied.Keep is null ? null : state.Player(emptied.Player).Origins });

            case ManaKept kept:
                return state.WithPlayer(state.Player(kept.Player) with { KeptMana = state.Player(kept.Player).KeptManaList.RemoveAll(x => x.UntilTurn < kept.UntilTurn).Add(new KeptMana(kept.Mana, kept.Restricted, kept.UntilTurn, kept.Combat)) });

            case BecameMonarch crowned:
                return state with { Monarch = crowned.Player };
            case TookInitiative took:
                return state with { Initiative = took.Player };
            case VotesCast cast:
                return state with { Votes = cast.Votes };

            case RingTempted tempted:
                return state.WithPlayer(state.Player(tempted.Player) with { RingTempted = state.Player(tempted.Player).RingTempted + 1, RingBearer = tempted.Bearer, RingBearerZoneChanges = tempted.BearerZoneChanges });

            case Ventured ventured:
                return state.WithPlayer(state.Player(ventured.Player) with { DungeonRoom = ventured.Room, Dungeon = ventured.Dungeon ?? state.Player(ventured.Player).Dungeon });

            case DungeonCompleted completed:
            {
                var p = state.Player(completed.Player);
                var name = completed.Dungeon ?? p.Dungeon ?? Game.LostMineOfPhandelver;
                return state.WithPlayer(p with
                {
                    DungeonRoom = 0,
                    Dungeon = null,
                    DungeonsCompleted = p.DungeonsCompleted + 1,
                    CompletedDungeonNames = (p.CompletedDungeonNames ?? ImmutableHashSet<string>.Empty).Add(name),
                });
            }

            case LandPlayed land:
            {
                var player = state.Player(land.Player);
                return state.WithPlayer(player with { LandsPlayedThisTurn = player.LandsPlayedThisTurn + 1 });
            }

            case SpellCast cast:
            {
                var player = state.Player(cast.Item.Controller);
                return (state with { Stack = state.Stack.Add(cast.Item with { TargetZoneChanges = Game.TargetZoneChangesIn(state, cast.Item.Targets) }), NextStackId = Math.Max(state.NextStackId, cast.Item.Id + 1), ConsecutivePasses = 0 })
                    .WithPlayer(player with { SpellsCastThisTurn = player.SpellsCastThisTurn + 1 });
            }

            case AbilityActivated activated:
            {
                var key = $"{activated.Item.Source}:{activated.Item.AbilityIndex}";
                return state with
                {
                    Stack = state.Stack.Add(activated.Item with { TargetZoneChanges = Game.TargetZoneChangesIn(state, activated.Item.Targets) }),
                    NextStackId = Math.Max(state.NextStackId, activated.Item.Id + 1),
                    ConsecutivePasses = 0,
                    ActivationsThisTurn = state.Activations.SetItem(key, state.Activations.GetValueOrDefault(key) + 1),
                };
            }

            case ManaAbilityActivated mana:
            {
                var key = $"{mana.Source}:{mana.AbilityIndex}";
                return state with { ActivationsThisTurn = state.Activations.SetItem(key, state.Activations.GetValueOrDefault(key) + 1) };
            }

            case TriggerSpent spent:
            {
                var key = $"{spent.Source}:{spent.AbilityIndex}";
                return state with { ActivationsThisTurn = state.Activations.SetItem(key, state.Activations.GetValueOrDefault(key) + 1) };
            }

            case SpellCopied copied:
                return state with { Stack = state.Stack.Add(copied.Item with { TargetZoneChanges = Game.TargetZoneChangesIn(state, copied.Item.Targets) }), NextStackId = Math.Max(state.NextStackId, copied.Item.Id + 1), ConsecutivePasses = 0 };

            case TargetsChanged changed:
                return state with { Stack = state.Stack.Select(x => x.Id == changed.StackId ? x with { Targets = changed.Targets, TargetCounts = changed.Counts ?? x.TargetCounts, TargetZoneChanges = Game.TargetZoneChangesIn(state, changed.Targets) } : x).ToImmutableList() };

            case StackXChanged changedX:
                return state with { Stack = state.Stack.Select(x => x.Id == changedX.StackId ? x with { X = changedX.X } : x).ToImmutableList() };

            case SpellControlChanged taken:
                return state.Stack.FirstOrDefault(x => x.Id == taken.StackId) is not { } takenItem ? state : state with
                {
                    Stack = state.Stack.Replace(takenItem, takenItem with { Controller = taken.Player }),
                    Objects = takenItem.Spell is { } takenSpell && state.Object(takenSpell) is { } onStack ? state.Objects.SetItem(takenSpell, onStack with { Controller = taken.Player }) : state.Objects,
                };

            case StackEffectsChanged rewritten:
                return state with { Stack = state.Stack.Select(x => x.Id == rewritten.StackId ? x with { Effects = rewritten.Effects } : x).ToImmutableList() };

            case Triggered triggered:
            {
                // A permanent's triggered ability counts its triggerings this turn under its ability index, as an activated ability counts its activations ("triggers only once each turn").
                // (One that waited while its permanent turned to its other face is not counted: the place is another ability's there.)
                var activations = triggered.Item is { Source: { } source, AbilityIndex: >= 0 } && !(state.Object(source) is { Zone: Zone.Battlefield, Card.Back: null, FrontFace: not null } now && Characteristics.AbilitiesOf(state, now).ElementAtOrDefault(triggered.Item.AbilityIndex) is LoyaltyAbility or ActivatedAbility) ? state.Activations.SetItem($"{source}:{triggered.Item.AbilityIndex}", state.Activations.GetValueOrDefault($"{source}:{triggered.Item.AbilityIndex}") + 1) : state.Activations;
                return state with { Stack = state.Stack.Add(triggered.Item with { TargetZoneChanges = Game.TargetZoneChangesIn(state, triggered.Item.Targets) }), NextStackId = Math.Max(state.NextStackId, triggered.Item.Id + 1), ConsecutivePasses = 0, ActivationsThisTurn = activations };
            }

            case Resolved resolved:
                return state with { Stack = state.Stack.RemoveAll(x => x.Id == resolved.StackId), ConsecutivePasses = 0 };

            case Countered countered:
                return state with { Stack = state.Stack.RemoveAll(x => x.Id == countered.StackId) };

            case Fizzled fizzled:
                return state with { Stack = state.Stack.RemoveAll(x => x.Id == fizzled.StackId) };

            case AttackersDeclared attackers:
            {
                var next = state with { AttackedThisTurn = (state.AttackedThisTurn ?? ImmutableList<ObjectId>.Empty).AddRange(attackers.Attackers) };
                foreach (var id in attackers.Attackers)
                    if (next.Object(id) is { } obj)
                        next = next.WithObject(obj with { Attacking = true, Tapped = obj.Tapped || !Characteristics.Of(next, obj).HasKeyword("Vigilance"),
                            AttackTarget = attackers.Targets is { } targets && targets.TryGetValue(id, out var target) ? target : null });
                return next;
            }

            case BlockersDeclared blockers:
            {
                var next = state;
                foreach (var (blocker, attacker) in blockers.Blocks)
                    if (next.Object(blocker) is { } obj)
                        next = next.WithObject(obj.Blocking is null || obj.Blocking == attacker ? obj with { Blocking = attacker } : obj with { AlsoBlocking = (obj.AlsoBlocking ?? ImmutableList<ObjectId>.Empty).Add(attacker) });
                // (What met in combat is asked about later in the turn: History, "blocked or was blocked by a zombie this turn".)
                return blockers.Blocks.Count == 0 ? next : next with { AsBlocked = (state.AsBlocked ?? []).Add((blockers, next)) };
            }

            case RemovedFromCombat removed:
                return state.Object(removed.Object) is { } fighter ? state.WithObject(fighter with { Attacking = false, Blocking = null, AlsoBlocking = null }) : state;

            case CombatEnded:
            {
                var next = state;
                foreach (var obj in next.Objects.Values.Where(x => x.Attacking || x.Blocking is not null || x.AttackTarget is not null))
                    next = next.WithObject(obj with { Attacking = false, Blocking = null, AlsoBlocking = null, AttackTarget = null });
                return next with { Bands = null, Delayed = next.DelayedTriggers.RemoveAll(x => x.ExpiresAfterTurn == Interpreter.UntilCombatEnds) };
            }

            case BandFormed band:
                return state with { Bands = state.BandList.Add(band.Members) };

            // An effect gets its timestamp as it begins.
            case TemporaryEffectAdded temporary:
                return state with { Temporary = state.Temporary.Add(temporary.Effect with { Timestamp = state.Clock + 1 }), Clock = state.Clock + 1 };

            case TemporaryEffectEnded ended:
                return state with { Temporary = state.Temporary.Remove(ended.Effect) };

            // A copy effect "until end of turn" ends: the object is what the copy effects still lasting make it (a clone
            // made a copy of something else until end of turn is the clone's copy again, not the clone).
            case TemporaryEffectsExpired expired when state.All.Any(x => x.CopyLayers?.Any(layer => layer.UntilTurn is { } until && until <= expired.Turn) == true):
            {
                var reverted = state;
                foreach (var copy in state.All.Where(x => x.CopyLayers?.Any(layer => layer.UntilTurn is { } until && until <= expired.Turn) == true))
                    reverted = reverted.WithObject(CopyLayer.Without(copy, layer => layer.UntilTurn is { } until && until <= expired.Turn));
                return ApplyCore(reverted, expired);
            }

            case CopyEnded ended:
                return state.Object(ended.Object) is { CopyLayers: not null } layered ? state.WithObject(CopyLayer.Without(layered, layer => layer == ended.Layer)) : state;

            case TemporaryEffectsExpired expired:
                // A lingering stand-in for a permanent's standing rules goes as the turn's effects end.
                foreach (var stand in state.All.Where(x => x.Zone == Zone.Command && int.TryParse(x.Chosen(Game.LingersUntilTurn), out var through) && through <= expired.Turn).ToList())
                    state = state with { Objects = state.Objects.Remove(stand.Id) };
                // "Until end of turn, you don't lose this mana" ends too, and the mana goes with this step: it had lasted into the next turn's upkeep.
                if (state.Players.Any(x => x.KeptManaList.Any(y => y.UntilTurn <= expired.Turn)))
                    state = state with { Players = state.Players.Select(x => x with { KeptMana = x.KeptMana?.RemoveAll(y => y.UntilTurn <= expired.Turn) }).ToImmutableArray() };
                return state with
                {
                    Temporary = state.Temporary.RemoveAll(x => x.UntilEndOfTurn is { } until && until <= expired.Turn),
                    // "When you lose control of that equipment this turn": control for the turn ends now, in the cleanup step
                    // (514.2), still this turn, so such a trigger waits for the turn's end (TurnBegan).
                    Delayed = state.DelayedTriggers.RemoveAll(x => x.ExpiresAfterTurn is { } after && after <= expired.Turn && !(after == expired.Turn && WaitsForControlLost(x))),
                    Shields = state.ShieldList.RemoveAll(x => x.ExpiresAfterTurn is { } after && after <= expired.Turn),
                    Permissions = state.PermissionList.RemoveAll(x => x.ExpiresAfterTurn is { } after && after <= expired.Turn),
                    ZoneReplacements = state.ZoneReplacementList.RemoveAll(x => x.ExpiresAfterTurn is { } after && after <= expired.Turn),
                    DrawReplacements = state.DrawReplacementList.RemoveAll(x => x.ExpiresAfterTurn is { } after && after <= expired.Turn),
                    PlayRestrictions = state.PlayRestrictionList.RemoveAll(x => x.ExpiresAfterTurn is { } after && after <= expired.Turn),
                    Unpreventable = state.UnpreventableList.RemoveAll(x => x.ExpiresAfterTurn is { } after && after <= expired.Turn),
                    LifeGainBans = state.LifeGainBanList.RemoveAll(x => x.ExpiresAfterTurn is { } after && after <= expired.Turn),
                    CostChanges = state.CostChanges?.RemoveAll(x => x.ExpiresAfterTurn is { } after && after <= expired.Turn),
                    // Control effects that run out end at the next check, which gives the permanent back.
                    ControlEffects = state.ControlEffects?.Select(x => x.ExpiresAfterTurn is { } after && after <= expired.Turn ? x with { Expired = true } : x).ToImmutableList(),
                };

            case CopyModelNoted noted:
                return state.Object(noted.Object) is { } copying ? state.WithObject(copying with { Model = noted.Model }) : state;

            case BecameCopy copied:
            {
                if (state.Object(copied.Object) is not { } copier)
                    return state;
                var layer = (copied.Lasts ?? new CopyLayer(null)) with { Copy = copied.Copy with { IsToken = copier.Card.IsToken }, UntilTurn = copied.UntilTurn };
                // The latest copy effect sets every copiable value (613.2a, timestamps): one with no end leaves nothing under it to return to.
                var layers = layer.Ends ? (copier.CopyLayers ?? []).Add(layer) : [layer];
                return state.WithObject(copier with { OriginalCard = copier.OriginalCard ?? copier.Card, Card = layer.Copy, CopyUntilTurn = copied.UntilTurn, CopyLayers = layers });
            }

            case Paired paired:
            {
                if (state.Object(paired.First) is not { } first || state.Object(paired.Second) is not { } second)
                    return state;
                return state.WithObject(first with { PairedWith = paired.Second }).WithObject(second with { PairedWith = paired.First });
            }

            case Unpaired unpaired:
            {
                if (state.Object(unpaired.Object) is not { PairedWith: { } partnerId } pairedObject)
                    return state;
                var unpairedState = state.WithObject(pairedObject with { PairedWith = null });
                return unpairedState.Object(partnerId) is { } partner && partner.PairedWith == unpaired.Object ? unpairedState.WithObject(partner with { PairedWith = null }) : unpairedState;
            }

            case TurnedFace turned:
                return state.Object(turned.Object) is { } turning ? state.WithObject(turning with { FaceDown = turned.FaceDown, KnownTo = turned.Unseen ? [] : turned.KnownBy is { } knower ? [knower] : turning.KnownTo }) : state;

            // Meld: the partner card stops being an object of its own; the melded object holds it until it leaves the battlefield (ZoneMoved).
            case Melded melded:
            {
                if (state.Object(melded.Object) is not { } half || state.Object(melded.Partner) is not { } other)
                    return state;
                var next = state;
                var partnerOwner = next.Player(other.Owner);
                if (other.Zone is Zone.Library or Zone.Hand or Zone.Graveyard or Zone.Exile)
                    next = next.WithPlayer(partnerOwner.WithZoneList(other.Zone, partnerOwner.ZoneList(other.Zone).Remove(other.Id)));
                next = next with { Objects = next.Objects.Remove(other.Id) };
                return next.WithObject(half with { FrontFace = half.Card, Card = melded.Face, Transformed = false, MeldedWith = other });
            }

            case Transformed transformed:
            {
                if (state.Object(transformed.Object) is not { } facing)
                    return state;
                // The uses this turn are counted by an ability's place among its face's abilities, so they don't carry to
                // the other face, but for loyalty abilities, which a permanent activates once a turn whichever face it shows.
                if (UsesOf(state, facing.Id) is { Count: > 0 } uses)
                {
                    var loyal = facing.Card.Abilities.Select((x, i) => x is LoyaltyAbility ? state.Activations.GetValueOrDefault($"{facing.Id}:{i}") : 0).Sum()
                        + state.Activations.GetValueOrDefault(LoyaltyUsesKey(facing.Id));
                    var kept = state.Activations.RemoveRange(uses);
                    // What this face's abilities were used for is kept until it shows again: an ability that "triggers only
                    // once each turn" has, though the permanent turned over and back since (the same object, the same ability).
                    string Away(bool back) => $"{facing.Id}:{(back ? "back" : "front")}:";
                    foreach (var use in uses)
                        if (use.StartsWith(Away(!facing.Transformed), StringComparison.Ordinal))
                            kept = kept.SetItem($"{facing.Id}:{use[Away(!facing.Transformed).Length..]}", state.Activations[use]);
                        else if (int.TryParse(use.AsSpan($"{facing.Id}:".Length), out var place) && facing.Card.Abilities.ElementAtOrDefault(place) is not LoyaltyAbility)
                            kept = kept.SetItem(Away(facing.Transformed) + place, state.Activations[use]);
                    state = state with { ActivationsThisTurn = loyal > 0 ? kept.SetItem(LoyaltyUsesKey(facing.Id), loyal) : kept };
                }
                if (facing.Transformed)
                    return state.WithObject(facing with { Transformed = false, Card = facing.FrontFace ?? facing.Card, FrontFace = null });
                return facing.Card.Back is { } back ? state.WithObject(facing with { Transformed = true, FrontFace = facing.Card, Card = back }) : state;
            }

            // A room shows the half of its one open door.
            case DoorUnlocked { Fully: false } opened when state.Object(opened.Room) is { } room && room.Transformed != opened.Back:
                return Apply(state, new Transformed(room.Id));
            case DoorLocked shut when state.Object(shut.Room) is { } room && Game.UnlockedDoorsOf(room) == 1 && room.Transformed == shut.Back:
                return Apply(state, new Transformed(room.Id));

            case DayNightChanged dayNight:
                return state with { DayNight = dayNight.State };

            case StepSkipScheduled scheduled:
                return state with { SkipNext = state.SkipList.Add((scheduled.Player, scheduled.Step)) };

            case StepSkipped skipped:
                return state with { SkipNext = state.SkipList.Remove((skipped.Player, skipped.Step)) };

            case ExiledWith exiled:
                return state with { ExileLinks = state.ExileLinkList.Add(exiled.Link) };

            case EntryRiderAdded rider:
                return state with { EntryRiders = state.EntryRiderList.Add(rider.Rider) };

            case PlayRestrictionEnded over:
                return state with { PlayRestrictions = state.PlayRestrictionList.Remove(over.Restriction) };

            case PlayRestricted restricted:
                return state with { PlayRestrictions = state.PlayRestrictionList.Add(restricted.Restriction) };

            case DesignationGained gained when gained.Designation == "CitysBlessing":
                return state.WithPlayer(state.Player(gained.Player) with { CitysBlessing = true });
            case DesignationGained gained when gained.Designation == "EnduringStory":
                return state.WithPlayer(state.Player(gained.Player) with { EnduringStory = true });
            case PlayerCountersChanged changed:
            {
                var player = state.Player(changed.Player);
                var now = Math.Max(0, player.CountersOf(changed.Kind) + changed.Delta);
                var counters = player.Counters ?? ImmutableDictionary<string, int>.Empty;
                return state.WithPlayer(player with { Counters = now == 0 ? counters.Remove(changed.Kind) : counters.SetItem(changed.Kind, now) });
            }
            case EnergyChanged energy:
            {
                var player = state.Player(energy.Player);
                return state.WithPlayer(player with { Energy = Math.Max(0, player.Energy + energy.Delta) });
            }

            case LinkedExileCreated linked:
                return state with { LinkedExiles = state.LinkedExileList.Add(linked.Link) };

            case LinkedExileEnded ended:
                return state with { LinkedExiles = state.LinkedExileList.RemoveAll(x => x.Source == ended.Source && x.MonarchNot is not null == ended.ByMonarch) };

            case LifeGainBanned banned:
                return state with { LifeGainBans = state.LifeGainBanList.Add(banned.Ban) };

            case CostChangeCreated changed:
                return state with { CostChanges = state.CostChangeList.Add(changed.Change) };

            case CostChangeUsed used:
                return state with { CostChanges = state.CostChangeList.Remove(used.Change, ReferenceEqualityComparer.Instance) };

            case UnpreventableDamageCreated unpreventable:
                return state with { Unpreventable = state.UnpreventableList.Add(unpreventable.Entry) };

            case ZoneReplacementCreated replacement:
                return state with { ZoneReplacements = state.ZoneReplacementList.Add(replacement.Replacement) };

            case DrawReplacementCreated created:
                return state with { DrawReplacements = state.DrawReplacementList.Add(created.Replacement) };

            case DrawReplacementUsed used:
                return state with { DrawReplacements = state.DrawReplacementList.Remove(used.Replacement) };

            case PermissionGranted granted:
                return state with { Permissions = state.PermissionList.Add(granted.Permission) };

            case PermissionRevoked { Left: > 0 } used:
                return state with { Permissions = state.PermissionList.Select(p => p.Source == used.Source && p.Grant == used.Grant ? p with { Left = used.Left } : p).ToImmutableList() };

            case PermissionRevoked revoked:
                return state with { Permissions = state.PermissionList.RemoveAll(p => p.Source == revoked.Source && (revoked.Grant is null || p.Grant == revoked.Grant)) };

            case AnyManaAllowed allowed:
                return state with { Permissions = state.PermissionList.Select(x => x.Card == allowed.Card && x.Player == allowed.Player ? allowed.Colorless ? x with { ColorlessAsAny = true } : x with { AnyMana = true } : x).ToImmutableList() };

            case ShieldCreated created:
                return state with { Shields = state.ShieldList.Add(created.Shield with { Id = state.NextShieldId }), NextShieldId = state.NextShieldId + 1 };

            case ShieldUsed used:
            {
                var shield = state.ShieldList.FirstOrDefault(x => x.Id == used.Id);
                if (shield is null)
                    return state;
                var left = (shield.Remaining ?? 0) - used.Amount;
                return state with { Shields = left <= 0 ? state.ShieldList.Remove(shield) : state.ShieldList.Replace(shield, shield with { Remaining = left }) };
            }

            case DelayedTriggerCreated created:
                return state with { Delayed = state.DelayedTriggers.Add(created.Trigger.SourceZoneChanges < 0 && created.Trigger.Source is { } from && state.Object(from) is { Zone: Zone.Battlefield } setUp ? created.Trigger with { SourceZoneChanges = setUp.ZoneChangeCount } : created.Trigger), NextDelayedId = Math.Max(state.NextDelayedId, created.Trigger.Id + 1) };

            case DelayedTriggerRemoved removed:
                return state with { Delayed = state.DelayedTriggers.RemoveAll(x => x.Id == removed.Id) };

            case DamageRemoved removed:
            {
                // As the turn ends, damage wears off, and so do regeneration shields ("the next time this creature would be
                // destroyed this turn"). Permanents with "damage isn't removed during cleanup steps" keep their marked damage.
                var next = state;
                foreach (var obj in next.Objects.Values.Where(x => x.Damage > 0 || x.CounterMap.ContainsKey("deathtouch-damage") || x.CounterMap.ContainsKey("regeneration-shield") || x.CounterMap.ContainsKey(Game.DamageRemovalShield)))
                {
                    var keepDamage = removed.Kept?.Contains(obj.Id) == true;
                    next = next.WithObject(obj with
                    {
                        Damage = keepDamage ? obj.Damage : 0,
                        DamageBySource = keepDamage ? obj.DamageBySource : null,
                        Counters = (keepDamage ? obj.CounterMap : obj.CounterMap.Remove("deathtouch-damage")).Remove("regeneration-shield").Remove(Game.DamageRemovalShield),
                    });
                }
                return next;
            }

            case DamageRemovedFrom removedFrom:
                return state.Object(removedFrom.Object) is { } healed ? state.WithObject(healed with { Damage = 0, DamageBySource = null, Counters = healed.CounterMap.Remove("deathtouch-damage") }) : state;

            case SummoningSicknessCleared cleared:
            {
                var next = state;
                foreach (var obj in next.Objects.Values.Where(x => x.EnteredThisTurn && x.Controller == cleared.Player))
                    next = next.WithObject(obj with { EnteredThisTurn = false });
                return next;
            }

            case ExtraLandsGranted extra:
            {
                var player = state.Player(extra.Player);
                return state.WithPlayer(player with { ExtraLandsThisTurn = player.ExtraLandsThisTurn + extra.Count });
            }

            case ControlEffectCreated created:
                return state with { ControlEffects = state.ControlEffectList.Add(created.Effect) };

            case ControlEffectEnded ended:
                return state with { ControlEffects = state.ControlEffectList.RemoveAll(x => x.Id == ended.Id) };

            case ControlChanged control:
            {
                if (state.Object(control.Object) is not { } controlled)
                    return state;
                // "For as long as you control this creature" ends as control of it is lost, and doesn't begin again once it's regained.
                bool Ended(TemporaryEffect x) => x.While is Controls { Objects: Self, Negated: false } && x.WhileSource == control.Object && x.WhileController != control.Controller;
                // (Echo asks whoever a permanent came under the control of since their last upkeep, 702.30a: paid by another before, it's owed again.)
                var underTheirs = state.WithObject(controlled with { Controller = control.Controller, EnteredThisTurn = true,
                    Counters = controlled.Controller != control.Controller && controlled.CountersOf("echo-paid") > 0 ? controlled.CounterMap.Remove("echo-paid") : controlled.Counters });
                if (state.Temporary.Any(Ended))
                    underTheirs = underTheirs with { Temporary = underTheirs.Temporary.RemoveAll(Ended) };
                // ("For as long as you control Kotose, you may play one of the exiled cards": nor does the permission.)
                bool Lapsed(PlayPermission x) => x.Source == control.Object && x.Player != control.Controller && Game.WhileControlling(x.If);
                return state.PermissionList.Any(Lapsed) ? underTheirs with { Permissions = underTheirs.PermissionList.RemoveAll(Lapsed) } : underTheirs;
            }

            // An aura or equipment attached to an object gets a new timestamp (613.7e).
            case Attached attached:
                return state.Object(attached.Attachment) is { } attachment
                    ? state.WithObject(attachment with { AttachedTo = attached.To, AttachedToPlayer = attached.ToPlayer, Timestamp = attached.To is null && attached.ToPlayer is null ? attachment.Timestamp : state.Clock + 1 }) with { Clock = attached.To is null && attached.ToPlayer is null ? state.Clock : state.Clock + 1 }
                    : state;

            case CastOptionsChosen options:
            {
                if (state.Object(options.Spell) is not { } spell)
                    return state;
                var next = state.WithObject(spell with { CastWith = options.Options, SpentToCast = options.Spent, SpentFrom = options.SpentFrom, FaceDown = options.Options.Contains("FaceDown") });
                // The mana spent to cast spells this turn, for "whenever you expend 4".
                var caster = next.Player(spell.Controller);
                return next.WithPlayer(caster with { ManaSpentOnSpellsThisTurn = caster.ManaSpentOnSpellsThisTurn + (options.Spent?.Total ?? 0) });
            }

            case PhaseChanged phase:
                return state.Object(phase.Object) is { } phased ? state.WithObject(phased with { PhasedOut = phase.Out, Tapped = phased.Tapped || phase.Tapped, Attacking = phase.Out ? false : phased.Attacking, Blocking = phase.Out ? null : phased.Blocking }) : state;

            // "If this is the second time this ability has resolved this turn": abilities' resolutions this turn, by source and
            // ability (Omnath, Locus of Creation's draw as it entered isn't its landfall ability).
            case ResolutionBegan began when state.Stack.FirstOrDefault(x => x.Id == began.StackId) is { Kind: not StackKind.Spell, Source: not null } resolvingItem:
            {
                var counts = state.AbilityResolutionsThisTurn ?? ImmutableDictionary<string, int>.Empty;
                var key = GameState.ResolutionKey(resolvingItem);
                return state with { AbilityResolutionsThisTurn = counts.SetItem(key, counts.GetValueOrDefault(key) + 1) };
            }

            case PlayerControlGained control:
                // Control "while resolving" is in force at once; a turn's begins with that turn.
                return state with { PlayerControls = state.PlayerControlList.Add(new PlayerControl(control.Player, control.Controller, control.Period, Active: control.Period == Game.WhileResolving)) };

            case PlayerControlEnded ended:
                return state.PlayerControlList.FindLastIndex(x => x.Player == ended.Player && x.Period == ended.Period) is var endedAt and >= 0
                    ? state with { PlayerControls = state.PlayerControlList.RemoveAt(endedAt) } : state;

            case ChoiceRecorded { Kind: "CardName" } named when state.Object(named.Object) is { } namer:
            {
                var told = namer.Chosen(Choices.NamesChosen);
                return state.WithObject(namer with { Choices = (namer.Choices ?? ImmutableDictionary<string, string>.Empty).SetItem(named.Kind, named.Value).SetItem(Choices.NamesChosen, told is null ? named.Value : $"{told}|{named.Value}") });
            }

            case ChoiceRecorded choice:
                return state.Object(choice.Object) is { } chooser ? state.WithObject(chooser with { Choices = (chooser.Choices ?? ImmutableDictionary<string, string>.Empty).SetItem(choice.Kind, choice.Value) }) : state;

            case PoisonChanged poison:
            {
                var player = state.Player(poison.Player);
                return state.WithPlayer(player with { Poison = player.Poison + poison.Delta });
            }

            case PlayerLost lost:
                return state.WithPlayer(state.Player(lost.Player) with { Lost = true });

            case GameEnded ended:
                return state with { Over = true, Winner = ended.Winner };

            // Object ids go on from where they were, so nothing from before the restart is ever mistaken for a card after it.
            case GameRestarted restarted:
                return new GameState(state.Players.Select(p => new PlayerState(p.Id, p.Name, p.BeganWith ?? state.StartingLife, ImmutableList<ObjectId>.Empty, ImmutableList<ObjectId>.Empty,
                        ImmutableList<ObjectId>.Empty, ImmutableList<ObjectId>.Empty, ManaPool.Empty, BeganWith: p.BeganWith)).ToImmutableArray(),
                    ObjectMap.Empty, ImmutableList<StackItem>.Empty, 0, restarted.Starter, Step.Untap, restarted.Starter,
                    ImmutableList<TemporaryEffect>.Empty, state.NextObjectId, state.NextStackId, StartingLife: state.StartingLife, Clock: state.Clock);

            default:
                return state;
        }
    }
}
