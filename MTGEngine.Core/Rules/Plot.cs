namespace MTGEngine.Core;

/// <summary>
/// Casting keywords that are a cost paid instead of the mana cost: evoke and dash cast from the hand for that cost
/// (the abilities they add are in <see cref="KeywordAbilities"/>); plot exiles the card from the hand for its cost
/// at sorcery speed (a special action), and on a later turn it may be cast as a sorcery without paying its mana cost.
/// </summary>
public sealed partial class Game
{
    /// <summary>The alternative index that marks casting for an evoke cost.</summary>
    const int EvokeCast = -8;

    /// <summary>The alternative index that marks casting for a dash cost.</summary>
    const int DashCast = -9;

    /// <summary>The alternative index that marks plotting a card (exiling it) rather than casting it.</summary>
    public const int PlotExile = -10;

    /// <summary>The alternative index that marks casting a plotted card.</summary>
    const int PlottedCast = -11;

    /// <summary>The alternative index that marks casting for a warp cost.</summary>
    const int WarpCast = -12;

    /// <summary>The alternative index that marks casting for an awaken cost.</summary>
    const int AwakenCast = -13;

    /// <summary>The alternative index that marks casting for a bestow cost.</summary>
    const int BestowCast = -14;

    /// <summary>The alternative index that marks casting for an overload cost.</summary>
    const int OverloadCast = -15;

    /// <summary>The alternative index that marks casting a spell for its cleave cost, without the words in square brackets.</summary>
    public const int CleaveCast = -36;

    /// <summary>
    /// Cleave: the card cast for its cleave cost, as it reads without its bracketed words. That reading has targets of
    /// its own ("target creature" where the full text says "target human creature"), so it's offered whatever the full
    /// text could target. Null when it can't be cast that way now.
    /// </summary>
    LegalAction CleaveAction(GameObject obj, PlayerId player)
    {
        if (obj.Card.Cleaved is not { } cleaved || KeywordCost(obj.Card, "Cleave") is not PayMana symbols)
            return null;
        var cost = ManaCost.Parse(string.Concat(symbols.Symbols));
        var most = cost.X > 0 ? PayableX(obj, player, MaxXReduced(obj, player, cost.Plus(RequiredAdditionalMana(obj, player)))) : 0;
        if (!TargetsAvailable(SpellSlots(cleaved), player, obj.Id, most) || !ModesAvailable(cleaved, player, obj.Id))
            return null;
        if (!ManaPayment.CanPay(State, player, CostToCast(obj, player, cost.WithX(0).Plus(RequiredAdditionalMana(obj, player)), null), HasConvoke(obj, obj.Card, player), new ManaPayment.Purpose(Spell: obj))
            || !AdditionalCostsOf(obj.Card).All(c => AdditionalPayable(c, player, obj.Id, 0)))
            return null;
        return new CastSpell(obj.Id, most, Alternative: CleaveCast);
    }

    /// <summary>The alternative index that marks casting for a mutate cost.</summary>
    const int MutateCast = -30;

    /// <summary>The alternative index that marks casting for an emerge cost: a creature sacrificed, the cost reduced by its mana value.</summary>
    const int EmergeCast = -31;

    /// <summary>The alternative index that marks casting for a prowl cost: once a creature sharing a type with the card has dealt combat damage to a player this turn.</summary>
    const int ProwlCast = -33;

    /// <summary>The alternative index that marks casting for a web-slinging cost, returning a tapped creature you control to its owner's hand.</summary>
    const int WebSlingingCast = -34;

    /// <summary>The alternative index that marks casting for an impending cost: it enters with N time counters and isn't a creature until the last is removed.</summary>
    const int ImpendingCast = -35;

    /// <summary>The alternative index that marks casting for a freerunning cost: once an assassin you control has dealt combat damage to a player this turn (there are no commanders).</summary>
    const int FreerunningCast = -38;

    /// <summary>A mutating spell's target: a non-Human creature its caster owns.</summary>
    static readonly TargetSlot _mutateSlot = new(new ObjectSelector(Quantifier.Target, new ObjectFilter(Kinds: [new Term("Creature", "CardType")], Qualifiers: [new Qualifier("Human", true, "CreatureType")],
        Controller: new Controlled(new PlayerSelector(PlayerKind.You), "Own"))), null, false, 1);

    /// <summary>An overloaded spell's effect: each "target" is "each".</summary>
    static Effect Overloaded(Effect effect) =>
        (Effect)MTGRulesIR.Lowering.SelfReferenceRepair.Rewrite(effect, node => node is ObjectSelector { Quantifier: Quantifier.Target } target ? target with { Quantifier = Quantifier.All, UpTo = false, Count = null } : node);

    /// <summary>A bestowed spell's target: a creature it will enchant.</summary>
    static readonly TargetSlot _bestowSlot = new(new ObjectSelector(Quantifier.Target, new ObjectFilter(Kinds: [new Term("Creature", "CardType")])), null, false, 1);

    /// <summary>The casting keywords that replace the mana cost when cast from the hand, with their indices and the option a spell cast that way records.</summary>
    static readonly (string Keyword, int Index, string Option)[] _keywordCasts =
        [("Evoke", EvokeCast, "Evoked"), ("Dash", DashCast, "Dashed"), ("Warp", WarpCast, "Warped"), ("Awaken", AwakenCast, "Awakened"), ("Bestow", BestowCast, "Bestowed"), ("Overload", OverloadCast, "Overloaded"),
         ("Surge", SurgeCast, "Surge"), ("Spectacle", SpectacleCast, "Spectacle"), ("Blitz", BlitzCast, "Blitz"), ("Prototype", PrototypeCast, "Prototyped"), ("Mutate", MutateCast, "Mutated"), ("Emerge", EmergeCast, "Emerged"), ("Prowl", ProwlCast, "Prowl"), ("WebSlinging", WebSlingingCast, "WebSlinging"), ("Impending", ImpendingCast, "Impending"), ("Freerunning", FreerunningCast, "Freerunning")];

    /// <summary>Exiles a warped permanent at the end step; its owner may cast it from exile on a later turn.</summary>
    public void ExileForLater(ObjectId id)
    {
        if (State.Object(id) is not { Zone: Zone.Battlefield })
            return;
        MoveToZone(id, Zone.Exile);
        if (State.Object(id) is { Zone: Zone.Exile })
            Emit(new ChoiceRecorded(id, "CastableFromExileAfter", State.Turn.ToString()));
    }

    /// <summary>Whether <paramref name="obj"/> is a card exiled by warp on an earlier turn that <paramref name="player"/> may cast now, as they could from the hand.</summary>
    bool CanCastWarped(GameObject obj, PlayerId player, bool sorcerySpeed) =>
        obj is { Zone: Zone.Exile } && obj.Owner == player && int.TryParse(obj.Chosen("CastableFromExileAfter"), out var turn) && turn < State.Turn
        && (sorcerySpeed || obj.Card.IsInstant || obj.Card.Keywords.Contains("Flash")) && CanAffordToCast(obj, player) && TargetsAvailable(SpellSlots(obj.Card), player, obj.Id);

    /// <summary>The ways <paramref name="obj"/> in the hand could be cast for a keyword's cost now.</summary>
    IEnumerable<LegalAction> KeywordCastActions(GameObject obj, PlayerId player)
    {
        // With what a permanent gives it where it is ("red creature cards in your hand have warp {2}{r}").
        var granted = WithGranted(obj, player);
        if (CardFacts.KeywordCosts(granted).Count == 0)
            yield break;
        foreach (var (keyword, index, _) in _keywordCasts)
            if (KeywordCostFor(KeywordCost(granted, keyword), player, keyword) is { } cost && (index == EmergeCast ? EmergeFodder(obj, player, cost).Count > 0 : (cost is PayMana || AdditionalPayable(cost, player, obj.Id, 0)) && KeywordCastPayable(obj, player, cost, index switch { BestowCast => [_bestowSlot], MutateCast => [_mutateSlot], _ => null }))
                && (index != BestowCast || TargetsAvailable([_bestowSlot], player, obj.Id)) && (index != MutateCast || TargetsAvailable([_mutateSlot], player, obj.Id))
                && (index != WebSlingingCast || AdditionalPayable(_webSlingingReturn, player, obj.Id, 0)) && KeywordCastAllowed(index, player, obj.Card))
                yield return new CastSpell(obj.Id, 0, Alternative: index);
    }

    // With the cost reductions that apply to it as they do to any cost paid to cast it (601.2f): Mulldrifter evoked for {u} under two
    // Sunscape Familiars.
    bool KeywordCastPayable(GameObject obj, PlayerId player, Cost cost, List<TargetSlot> slots = null) =>
        PayableForATarget(obj, player, (ManaPartOf(cost) is { } due ? ManaCost.Parse(string.Concat(due.Symbols)) : ManaCost.Free).Plus(RequiredAdditionalMana(obj, player)), new ManaPayment.Purpose(Spell: obj), slots)
        && (ManaPartOf(cost) is not { } mana || ManaPayment.CanPay(State, player, CostToCast(obj, player, ManaCost.Parse(string.Concat(mana.Symbols)).Plus(RequiredAdditionalMana(obj, player)), null), HasConvoke(obj, obj.Card, player), new ManaPayment.Purpose(Spell: obj)))
        && AdditionalCostsOf(obj.Card).All(c => AdditionalPayable(c, player, obj.Id, 0));

    /// <summary>The mana of a keyword's cost, on its own or beside other parts ("escape—{3}{g}, exile four other cards from your graveyard").</summary>
    static PayMana ManaPartOf(Cost cost) =>
        cost as PayMana ?? (cost is CompoundCost { Parts: { } parts } ? parts.OfType<PayMana>().FirstOrDefault() : null);

    /// <summary>The keyword cost and option for a keyword alternative index; null for other indices.</summary>
    static (Cost Cost, string Option)? KeywordCast(CardDefinition card, int alternative) =>
        _keywordCasts.Concat(_otherZoneCasts).Where(x => x.Index == alternative).Select(x => KeywordCost(card, x.Keyword) is { } cost ? (cost, x.Option) : ((Cost, string)?)null).FirstOrDefault();

    /// <summary>"Start your engines!": a player who controls such a permanent and has no speed gets speed 1.</summary>
    void StartEngines()
    {
        foreach (var player in State.PlayersInGame.ToList())
            if (State.Player(player).Speed == 0 && HasEngines(player))
                Emit(new SpeedChanged(player, 1, 0));
    }

    bool HasEngines(PlayerId player) =>
        State.Battlefield.Any(x => x.Controller == player && Characteristics.Of(State, x).HasKeyword("StartYourEngines"));

    PlayerId? _speedTriggerPending;
    int _speedTriggeredOnTurn = -1;

    /// <summary>An opponent of the active player lost life: queue the inherent Start your engines! trigger (702.179d) once each turn.</summary>
    void RaiseSpeed(PlayerId loser)
    {
        var active = State.ActivePlayer;
        if (loser == active || State.Player(active) is not { Speed: > 0 and < 4 } racer || racer.SpeedRaisedOnTurn == State.Turn || _speedTriggeredOnTurn == State.Turn)
            return;
        _speedTriggeredOnTurn = State.Turn;
        _speedTriggerPending = active;
    }

    /// <summary>Casts <paramref name="id"/> without paying its mana cost, wherever it is (discover, cascade); false when it can't be cast (no legal targets, a land).</summary>
    public bool CastFree(ObjectId id, PlayerId player)
    {
        if (!CastableFree(id, player))
            return false;
        Cast(id, player, 0, free: true);
        return State.Object(id)?.Zone == Zone.Stack;
    }

    /// <summary>Whether <paramref name="id"/> can be cast so: no land, with legal targets, and by no rule forbidden ("can't cast spells from anywhere other than their hands").</summary>
    internal bool CastableFree(ObjectId id, PlayerId player) =>
        State.Object(id) is { Card.IsLand: false } obj && TargetsAvailable(SpellSlots(obj.Card), player, id) && !Forbidden(player, obj);

    /// <summary>
    /// A card's plot cost: its own, or what plot was given to it with, or its mana cost when plot was given to it ("the top card of your
    /// library has plot. the plot cost is equal to its mana cost").
    /// </summary>
    Cost PlotCost(GameObject obj) =>
        KeywordCost(obj.Card, "Plot") ?? (GrantedInZone(State, obj).Where(x => x.Keyword == "Plot").ToList() is { Count: > 0 } given
            ? given.Select(x => x.Cost).FirstOrDefault(x => x is not null) ?? ItsManaCost(obj.Card)
            : null);

    /// <summary>"You may plot nonland cards from the top of your library": a permanent of <paramref name="player"/>'s says so, and <paramref name="obj"/> is that card.</summary>
    bool PlottableFromLibrary(GameObject obj, PlayerId player) =>
        obj.Zone == Zone.Library && obj.Owner == player && !obj.Card.IsLand && State.Player(player).Library.FirstOrDefault() == obj.Id
        && Characteristics.ActiveStatics(State).Any(x => x.Source.Controller == player && PlotsFromLibrary(x.Effect));

    /// <summary>"You may plot nonland cards from the top of your library", as the IR says it.</summary>
    public static bool PlotsFromLibrary(Effect effect) =>
        effect is MayPlayFrom { Player: PlayerSelector { Kind: PlayerKind.You }, Plays: [{ Verb: "Plot" }], From.Zone: nameof(Zone.Library), Free: false, Duration: null, Using: null };

    /// <summary>Whether <paramref name="player"/> could plot <paramref name="obj"/> now: in their hand (or atop their library when they may plot from there), at sorcery speed, with its plot cost.</summary>
    bool CanPlot(GameObject obj, PlayerId player, bool sorcerySpeed) =>
        sorcerySpeed && (obj.Zone == Zone.Hand || PlottableFromLibrary(obj, player)) && KeywordCostFor(PlotCost(obj), player, "Plot") is { } cost && AdditionalPayable(cost, player, obj.Id, 0);

    void Plot(ObjectId id, PlayerId player)
    {
        if (State.Object(id) is not { } obj || !(obj.Zone == Zone.Hand || PlottableFromLibrary(obj, player)) || KeywordCostFor(PlotCost(obj), player, "Plot") is not { } cost || !AdditionalPayable(cost, player, id, 0))
            return;
        var mana = ManaCost.Free;
        List<Effect> actions = [];
        if (!PlanAdditional(cost, player, id, 0, ref mana, actions, ImmutableHashSet.CreateBuilder<string>()) || !Pay(player, mana))
            return;
        var ctx = new EffectContext(this, player, id, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance));
        foreach (var action in actions)
            ctx = Interpreter.Execute(action, ctx);
        MoveToZone(id, Zone.Exile);
        Emit(new ChoiceRecorded(id, "PlottedTurn", State.Turn.ToString()));
    }

    /// <summary>Whether <paramref name="obj"/> is a card <paramref name="player"/> plotted on an earlier turn and may cast now (as a sorcery, without paying its mana cost).</summary>
    bool CanCastPlotted(GameObject obj, PlayerId player, bool sorcerySpeed) =>
        sorcerySpeed && obj is { Zone: Zone.Exile } && obj.Owner == player && int.TryParse(obj.Chosen("PlottedTurn"), out var turn) && turn < State.Turn
        && !obj.Card.IsLand && AdditionalCostsOf(obj.Card).All(cost => AdditionalPayable(cost, player, obj.Id, 0)) && TargetsAvailable(SpellSlots(obj.Card), player, obj.Id);

    /// <summary>The plot actions <paramref name="player"/> has now: plotting cards in hand, and casting cards plotted earlier.</summary>
    IEnumerable<LegalAction> PlotActions(PlayerId player, bool sorcerySpeed)
    {
        foreach (var obj in State.All.Where(x => CanCastWarped(x, player, sorcerySpeed)).ToList())
            yield return new CastSpell(obj.Id, 0);
        if (!sorcerySpeed)
            yield break;
        foreach (var obj in State.Player(player).Hand.Concat(State.Player(player).Library.Take(1)).Select(State.Object).Where(x => x is not null && CanPlot(x, player, sorcerySpeed)).ToList())
            yield return new CastSpell(obj.Id, 0, Alternative: PlotExile);
        foreach (var obj in State.All.Where(x => CanCastPlotted(x, player, sorcerySpeed)).ToList())
            yield return new CastSpell(obj.Id, 0, true, Alternative: PlottedCast);
    }
}
