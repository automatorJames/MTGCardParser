namespace MTGEngine.Core;

/// <summary>
/// Casting a spell: the total cost (mana cost, X, kicker, additional costs, and cost changes from the spell itself
/// and from permanents), the choices made as it's cast, and its effects narrowed to how it was cast ("if this spell
/// was kicked") before its targets are chosen.
/// </summary>
public sealed partial class Game
{
    /// <summary>The options (kicks, alternatives) of the spell being cast, while its targets are chosen; null otherwise.</summary>
    public ImmutableHashSet<string> CastingOptions { get; private set; }

    /// <summary>The subtypes of the permanents whose mana abilities made the mana waiting in a player's pool: what was activated since the pool was last empty.</summary>
    /// <summary>
    /// What the mana spent on a spell does as it's cast: "if that mana is spent on an instant or sorcery spell, that spell can't
    /// be countered" now; "when that mana is spent to cast an instant or sorcery spell, copy that spell" triggers, about the
    /// spell. (What it does to the permanent the spell becomes waits until it enters, Game.EntryReplacements.)
    /// </summary>
    void RidersOnCasting(ObjectId spell, PlayerId player, ImmutableList<ManaOrigin> spentFrom)
    {
        foreach (var origin in spentFrom.Where(x => x.Rider is not null).DistinctBy(x => (x.Source, x.Rider)).ToList())
        {
            var rider = origin.Rider;
            if (rider.Trigger)
            {
                var holder = State.Object(origin.Source) is { Zone: Zone.Battlefield } there ? there : origin.Made;
                _forced.Add(new PendingTrigger(holder, new TriggeredAbility(new SpellCastEvent(new PlayerSelector(PlayerKind.You), rider.On), rider.Effect), TargetRef.Of(spell), player));
            }
            else if (AboutTheSpell(rider))
                Interpreter.Execute(rider.Effect, new EffectContext(this, player, origin.Source, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance))
                    with { TriggerSubject = TargetRef.Of(spell), Last = [TargetRef.Of(spell)] });
        }
    }

    /// <summary>Whether a mana rider acts on the spell itself ("that spell can't be countered") rather than the permanent it becomes.</summary>
    public static bool AboutTheSpell(ManaSpentRider rider) => rider.Effect is CantBeTargeted { By: ["Countered"] };

    /// <summary>Whether <paramref name="spell"/> is one a mana rider names ("a creature spell", "a dragon creature spell").</summary>
    bool RiderFits(ManaSpentRider rider, GameObject spell, PlayerId player, ObjectId source) =>
        RidesAbilities(rider) || rider.On is ObjectSelector { Filter: var filter } && (filter is null || Filters.Matches(State, filter with { Zone = null }, spell, player, source));

    /// <summary>Whether a mana rider is about any spell cast or ability activated with the mana.</summary>
    static bool RidesAbilities(ManaSpentRider rider) => rider.On is ObjectSelector { Filter.Kinds: [{ Vocabulary: "StackAbilityKind", Value: "SpellOrAbility" }] };

    /// <summary>A spell cast paying its optional waterbend cost.</summary>
    internal const string WaterbentOption = "Waterbent";

    /// <summary>A spell cast "by waterbending {x} rather than paying its mana cost" (Hama, the Bloodbender), with how much that is: what tapped artifacts and creatures may pay of it.</summary>
    internal const string WaterbentInstead = "WaterbentInstead:";

    HashSet<string> FloatingManaFrom(PlayerId player) =>
        State.Player(player).Pool.IsEmpty ? [] : _floatingManaKinds.Where(x => x.Player == player).Select(x => x.Kind).ToHashSet();

    void Cast(ObjectId id, PlayerId player, int maxX, bool free = false, int alternative = -1, string also = null)
    {
        // Disturb casts the card transformed, and a modal, split, adventure or omen card may be cast as its back face:
        // it's the back face from here on, and front face up again if the cast falls through.
        var turned = (alternative is DisturbCast or ConvertedCast || CastsBack(alternative)) && State.Object(id) is { Transformed: false, Card.Back: not null };
        if (turned)
            Emit(new Transformed(id));
        try
        {
            CastFace(id, player, maxX, free, alternative >= BackAlternative ? alternative - BackAlternative : alternative, also);
        }
        finally
        {
            _exiledForCost = null;
            _exiledForCostCards = null;
            _heldForCost = null;
        }
        if (turned && State.Object(id) is { Zone: not Zone.Stack, Transformed: true })
        {
            Emit(new Transformed(id));
            // Turned and turned back: the state is a new one but nothing happened, which the priority loop's stall count must see.
            _castFellThrough = true;
        }
    }

    /// <summary>
    /// "As an additional cost to cast this spell, you may exile any number of black cards from your hand. This spell costs {2}
    /// less to cast for each card exiled this way" (March of Wretched Sorrow): the cards are chosen as the costs are, before the
    /// mana is paid, so the reduction counts them. Until chosen (whether it can be cast, how large an X), every card that could be.
    /// </summary>
    int? _exiledForCost;
    ImmutableList<TargetRef> _exiledForCostCards;

    /// <summary>The permanents being sacrificed for the spell's own reduction, which make none of its mana: a Treasure is spent once, for one or the other.</summary>
    ImmutableHashSet<ObjectId> _heldForCost;

    /// <summary>
    /// The spell as it is being paid for: kicked, where a kicker is among its <paramref name="options"/>, for mana "only to cast kicked spells";
    /// with its optional waterbend cost, which artifacts and creatures tapped help pay (ManaPayment.WaterbendIn).
    /// </summary>
    static GameObject PaidAs(GameObject spell, IEnumerable<string> options) =>
        options.Where(x => x is "Kicked" or WaterbentOption || x.StartsWith(WaterbentInstead, StringComparison.Ordinal)).ToList() is { Count: > 0 } paid ? spell with { CastWith = (spell.CastWith ?? ImmutableHashSet<string>.Empty).Union(paid) } : spell;

    static bool Waterbends(Cost cost) => cost is KeywordCost { Keyword.Keyword: "Waterbend" } or ActionCost { Action: KeywordAction { Actions: [{ Keyword: "Waterbend" }] } };

    ManaPayment.Purpose SpellPurpose(GameObject spell, AlternativeCost cast = null, int x = 0) => new(Spell: spell, Held: _heldForCost, From: cast?.ManaFrom as ObjectSelector) { X = x };

    const string ExiledForCostBinding = "#exiledForCost";

    static bool PerExiledThisWay(CostModification modification) =>
        modification.PerEach is CountOf { Of: ObjectSelector { Quantifier: Quantifier.Those, Filter.Qualifiers: { } qualifiers } } && qualifiers.Any(q => q.Quality is "ExiledThisWay" or "SacrificedThisWay" or "RemovedThisWay" or "TappedThisWay");

    static bool ReducesPerExiled(CardDefinition card) =>
        card is not null && card.Abilities.SelectMany(CostModifications).Any(x => x.Modification.Spells is Self && PerExiledThisWay(x.Modification));

    /// <summary>
    /// The cards an "exile any number of … cards from your hand" additional cost could take (or "from your graveyard": Gorex, the Tombshell), not the spell itself; or the
    /// permanents "sacrifice any number of creatures" could (Torgaar, Famine Incarnate), or "tap any number of untapped creatures"
    /// (Explosive Singularity), those that make no mana first.
    /// </summary>
    List<ObjectId> ExilableForCost(GameObject spell, PlayerId player)
    {
        var selector = AdditionalCostsOf(spell.Card).Select(KeywordAbilities.CostOf)
            .Select(c => c is ActionCost { Action: Optional { Effect: Exile { Objects: ObjectSelector { Count: Special { Kind: "AnyNumber" } } chosen } } } ? chosen : null)
            .FirstOrDefault(x => x is not null);
        if (AdditionalCostsOf(spell.Card).Select(KeywordAbilities.CostOf).Any(GivesUpAnyNumber))
        {
            var (wanted, tapping) = AdditionalCostsOf(spell.Card).Select(KeywordAbilities.CostOf).OfType<ActionCost>().Select(c => c.Action).OfType<Optional>().Select(o => o.Effect)
                .Select(x => x is Sacrifice { Objects: ObjectSelector given } ? (given.Filter ?? new ObjectFilter(), false) : x is Tap { Objects: ObjectSelector toTap } ? (toTap.Filter ?? new ObjectFilter(), true) : (null, false)).First(x => x.Item1 is not null);
            var makers = ManaPayment.Sources(State, player, spending: true).Select(x => x.Id).ToHashSet();
            return State.Battlefield.Where(x => x.Controller == player && Filters.Matches(State, wanted, x, player, spell.Id) && (tapping ? !x.Tapped : !Characteristics.Of(State, x).Cant("BeSacrificed")))
                .OrderBy(x => makers.Contains(x.Id) ? 1 : 0).Select(x => x.Id).ToList();
        }
        // "Remove any number of +1/+1 counters from among creatures you control" (Hierophant Bio-Titan): each creature once for each counter.
        if (CountersForCost(spell) is { Objects: ObjectSelector from } counters)
            return State.Battlefield.Where(x => Filters.Matches(State, from.Filter ?? new ObjectFilter(), x, player, spell.Id))
                .SelectMany(x => Enumerable.Repeat(x.Id, x.CountersOf(counters.Counters.Kind))).ToList();
        if (selector is null)
            return [];
        var filter = (selector.Filter ?? new ObjectFilter()) with { Zone = null };
        var cards = selector.Filter?.Zone is { Zone: "Graveyard" } ? State.Player(player).Graveyard : State.Player(player).Hand;
        return cards.Where(id => id != spell.Id && State.Object(id) is { } card && Filters.Matches(State, filter, card, player, spell.Id)).ToList();
    }

    /// <summary>The "you may remove any number of … counters from among …" the spell has as an additional cost, if it has one.</summary>
    RemoveCounters CountersForCost(GameObject spell) =>
        AdditionalCostsOf(spell.Card).Select(KeywordAbilities.CostOf).Select(c => c is ActionCost { Action: Optional { Effect: RemoveCounters { Counters: { Kind: not null, Count: Special { Kind: "AnyNumber" } } } removes } } ? removes : null)
            .FirstOrDefault(x => x is not null);

    /// <summary>"You may sacrifice any number of creatures", "you may tap any number of untapped creatures you control": permanents that make no mana for the spell besides.</summary>
    static bool GivesUpAnyNumber(Cost cost) =>
        cost is ActionCost { Action: Optional { Effect: Sacrifice { Objects: ObjectSelector { Count: Special { Kind: "AnyNumber" } } } or Tap { Objects: ObjectSelector { Count: Special { Kind: "AnyNumber" } } } } };

    /// <summary>The fewest of <paramref name="candidates"/> given up, the first of them, that leave <paramref name="spell"/> payable; -1 when none do.</summary>
    int FewestForCost(GameObject spell, PlayerId player, ManaCost mana, IReadOnlyList<ObjectId> candidates, bool sacrificed)
    {
        var (counted, held) = (_exiledForCost, _heldForCost);
        try
        {
            for (var n = 0; n <= candidates.Count; n++)
            {
                _exiledForCost = n;
                _heldForCost = sacrificed ? candidates.Take(n).ToImmutableHashSet() : null;
                if (ManaPayment.CanPay(State, player, CostToCast(spell, player, mana, null), HasConvoke(spell, spell.Card, player), SpellPurpose(spell)))
                    return n;
            }
            return -1;
        }
        finally
        {
            (_exiledForCost, _heldForCost) = (counted, held);
        }
    }

    /// <summary>Set when a cast turned a card to its back face and fell through, turning it back: an action that changed nothing.</summary>
    bool _castFellThrough;

    void CastFace(ObjectId id, PlayerId player, int maxX, bool free, int alternative, string also)
    {
        var obj = State.Object(id);
        // With what a permanent gives it where it is ("each instant and sorcery card in your hand has miracle {2}"), whose cost may be what's paid.
        var given = GivenAsCast(obj, player).Concat(GrantedInZone(State, obj).Where(x => CardDefinition.Normalize(x.Keyword) == "Warp")).ToList();
        var card = AsWorded(WithGranted(obj, player));
        // "You may cast this spell as though it had flash if it targets a permanent you control": cast so, it must.
        if (_offered && AimedForFlash(obj, player) is { } aimedCard)
            card = aimedCard;
        // "As an additional cost to cast this spell, sacrifice … with mana value x", cast without paying its mana cost: that x is still chosen and
        // paid; only an x of the mana cost not paid is 0 (107.3b).
        if (free && alternative == -1 && XInAdditionalCost(card))
            maxX = AdditionalX(obj, player);
        // 601.2c: "destroy x target artifacts and/or creatures" can't have X more than there are targets for it to choose (the
        // bot cast Indomitable Creativity with X=4 at two). Not where the targets hang on another target chosen first (Suffer the
        // Past's "x target cards from target player's graveyard").
        if (maxX > 0)
            foreach (var slot in TargetSlots.Of(card.Abilities.OfType<SpellAbility>().Select(a => a.Effect).Where(e => e is not null).ToList()))
                if (slot is { Sized: Variable { Name: "X" }, UpTo: false }
                    && !MTGRulesIR.Lowering.NodeWalker.Nodes(slot.Selector).Any(n => n is PlayerSelector { Kind: PlayerKind.TargetPlayer or PlayerKind.TargetOpponent } or Reference or ObjectSelector { Quantifier: Quantifier.Target } && !ReferenceEquals(n, slot.Selector)))
                    maxX = Math.Min(maxX, TargetSlots.Candidates(slot with { Count = 1, Sized = null }, this, player, obj.Id).Count);
        // "Can't cast spells with even mana values", "… with mana value greater than …": the X's it could be cast for, X in its mana value.
        var openX = !free && maxX > 0 && card.ManaCost.X > 0 && RestrictionsOn(player).Any(r => r.Verb is "Cast" or "Play")
            ? Enumerable.Range(0, maxX + 1).Where(n => !Forbidden(player, obj, n)).ToList() : null;
        // "Counter target spell with mana value x": the X's there is a target for.
        if (maxX > 0 && alternative == -1 && !free && card.ManaCost.X > 0 && PlainSlots(card) is { Length: > 0 } aimedSlots && NamesX(aimedSlots) && !card.SpellEffects.Any(e => e is ModalEffect))
            openX = (openX ?? Enumerable.Range(0, maxX + 1).ToList()).Where(n => TargetsAvailable(SpellSlots(card), player, id, n) && PaidForSomeTarget(obj, player, n)).ToList();
        // "You may cast this spell as though it had flash if x is 3 or less" (Silver Scrutiny).
        if (!free && maxX > 0 && _offered && FlashForX(obj, player) is { } quick)
            openX = (openX ?? Enumerable.Range(0, maxX + 1).ToList()).Where(quick).ToList();
        // "Sacrifice an artifact or creature with mana value x": an x there is one for.
        if (maxX > 0 && alternative == -1 && XsOfWhatIsGiven(obj, player) is { } givenXs)
            openX = (openX ?? Enumerable.Range(0, maxX + 1).ToList()).Where(givenXs.Contains).ToList();
        // "Spells with mana value 4 or greater from the top of your library" (Glarb): the least x that makes it one.
        if (!free && maxX > 0 && alternative is -1 or BackFaceCast && obj.Zone is not Zone.Hand && PermissionOf(new CastSpell(id, 0, Alternative: alternative), player) is { LeastX: > 0 and var leastPermitted })
            openX = (openX ?? Enumerable.Range(0, maxX + 1).ToList()).Where(n => n >= leastPermitted).ToList();
        // "X can't be 0" (Mind Grind).
        if (!free && maxX > 0 && XCantBeZero(card))
            openX = (openX ?? Enumerable.Range(0, maxX + 1).ToList()).Where(n => n > 0).ToList();
        if (openX is { Count: 0 })
            return;
        if (openX is not null)
            maxX = openX[^1];
        var x = 0;
        // (A flashback cost naming X: chosen as the cost can be paid.)
        if (maxX > 0 && (((XCostOf(card).X > 0 || XInAdditionalCost(card) || KickerX(card) is not null) && alternative is -1 or BackFaceCast || alternative == CleaveCast) || alternative == Flashback))
        {
            var back = alternative == Flashback;
            var leastX = back ? LeastFlashbackX(card, FlashbackCostOf(obj)) : openX?[0] ?? 0;
            if (AskForX(new ChooseNumber(player, "Choose X", leastX, maxX, back ? null : obj.Id)) is not { } wanted)
                return;
            x = Math.Clamp(wanted, leastX, maxX);
        }
        if (openX is not null && !openX.Contains(x))
            x = openX.Last(n => n <= x);
        // "X is the number of …": not a choice; cast without paying its mana cost, X is still that number.
        if (XCostOf(card).X > 0 && alternative is -1 && XRule(State, obj, player).Exact is { } stated)
            x = free ? stated : Math.Max(0, Math.Min(stated, maxX));
        var mana = free || alternative >= 0 || alternative is Flashback or MadnessCast or ForetoldCast or PlottedCast or DisturbCast or ConvertedCast || KeywordCast(card, alternative) is not null || alternative == HarmonizeCast ? ManaCost.Free : card.ManaCost.WithX(x);
        var options = ImmutableHashSet.CreateBuilder<string>();
        // "The greatest power among creatures you controlled as you cast this spell": noted for when it resolves.
        if (State.Object(id)?.Card is { } noting && noting.Abilities.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).Any(x => x is Special { Kind: "GreatestPowerAsCast" }))
            options.Add($"GreatestPower:{State.Battlefield.Where(x => x.Controller == player).Select(x => Characteristics.Of(State, x)).Where(x => x.IsCreature).Select(x => x.Power).DefaultIfEmpty(0).Max()}");
        // "For each modified creature you controlled as you cast this spell" (Lethal Exploit).
        if (State.Object(id)?.Card is { } counting && counting.Abilities.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).OfType<AsCast>().FirstOrDefault() is { } asCast)
            options.Add($"{nameof(AsCast)}:{Quantities.Evaluate(asCast.Of, EffectContext.Snapshot(State, player, id)) ?? 0}");
        // "If you controlled a mount as you cast this spell": likewise.
        if (State.Object(id)?.Card is { } asked && asked.Abilities.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).OfType<Controls>().Where(x => x.Tense == nameof(ControlledWhen.AsCast)).ToList() is { Count: > 0 } controlled
            && controlled.All(x => Conditions.Evaluate(x with { Tense = null }, EffectContext.Snapshot(State, player, id)) == true))
            options.Add(nameof(ControlledWhen.AsCast));
        // "Each opponent who has three or more poison counters as you cast this spell" (Geth's Summons).
        if (State.Object(id)?.Card is { } poisoning && poisoning.Abilities.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).OfType<HasCountersCondition>().FirstOrDefault(x => x.Tense == nameof(ControlledWhen.AsCast)) is { } counters
            && Conditions.Evaluate(counters with { Tense = "Has" }, EffectContext.Snapshot(State, player, id)) == true)
            options.Add(nameof(ControlledWhen.AsCast));
        CastingOptions = null;
        if (also is not null)
            options.Add(also);
        var lifeInstead = 0;
        Cost alsoPaid = null;
        ObjectFilter waivedIfTargeting = null;
        PayMana waivable = null;
        // Cast under a permission: for the cost it names rather than the mana cost, or with mana of any type.
        // (A copy of a card made in a hand is cast under the play that made it: "copy that card … that copy costs {2} less".)
        var anyManaPays = false;
        if (!free && (alternative is -1 or >= 0 or FaceDownCast || alternative == BackFaceCast && !card.Keywords.Contains("Aftermath")) && (obj.Zone is not Zone.Hand || IsCardCopy(obj) || CastingNowUnder?.Card == id) && (CastingNowUnder is { } now && now.Card == id ? now : alternative == FaceDownCast ? PermissionOf(new CastSpell(id, 0, Alternative: FaceDownCast), player) : PermissionFor(id, player)) is { } permission)
        {
            // (An alternative cost taken instead is paid in place of the mana cost; what the permission adds, and mana of any type, stay.)
            var ordinary = alternative < 0;
            anyManaPays = permission.AnyMana && !ordinary;
            if (permission.Cost is { } instead && ordinary)
            {
                mana = instead;
                options.Add("Alternative");
                if (permission.Waterbent)
                    options.Add($"{WaterbentInstead}{instead.ManaValue}");
            }
            if (permission.AnyMana)
                mana = AsGeneric(mana);
            // "By paying 1 life in addition to their other costs."
            alsoPaid = permission.Extra;
            // "If that spell doesn't target a creature you control, it costs {8} more": added once the targets are known.
            if (permission.WaivedIfTargeting is { } waived && permission.Extra is PayMana extraWaived)
            {
                waivedIfTargeting = waived;
                waivable = extraWaived;
                alsoPaid = null;
            }
            // "Pay life equal to its mana value rather than pay its mana cost."
            if (permission.ForLife && ordinary)
            {
                mana = ManaCost.Free;
                options.Add("Alternative");
                lifeInstead = card.ManaCost.WithX(0).ManaValue;
            }
        }
        // Fused, a split card is one spell for both halves' costs; aftermath's second half comes from the graveyard and is exiled after.
        if (alternative == FusedCast && card.Back is { } fusedHalf)
        {
            mana = mana.Plus(fusedHalf.ManaCost.WithX(0));
            options.Add("Fused");
        }
        if (alternative == BackFaceCast && obj.Zone == Zone.Graveyard && card.Keywords.Contains("Aftermath"))
            options.Add("Aftermath");
        // When it was cast, for "if you cast this spell during your main phase".
        options.Add(State.ActivePlayer == player ? "DuringYourTurn" : "DuringOpponentsTurn");
        if (State.ActivePlayer == player && State.Step is Step.Main1 or Step.Main2)
            options.Add("DuringMainPhase");
        // "If you cast it any time a sorcery couldn't have been cast" (Grave Servitude).
        if (options.Contains("DuringMainPhase") && State.Stack.Count == 0)
            options.Add("SorceryTiming");
        // "Whenever you cast a spell during combat".
        if (IsCombatStep(State.Step))
            options.Add("DuringCombat");
        List<Effect> actions = [];
        if (lifeInstead > 0 && !PlanAdditional(new PayLife(new Fixed(lifeInstead)), player, id, 0, ref mana, actions, options))
            return;
        if (alsoPaid is not null && !PlanAdditional(alsoPaid, player, id, 0, ref mana, actions, options))
            return;
        var paidForCounters = options.Contains("FaceDown") ? 0 : AnyAmountForCounters(obj, player, ref mana);

        if (alternative == FaceDownCast)
        {
            mana = free ? ManaCost.Free : ManaCost.Parse("{3}");
            options.Add("FaceDown");
        }

        // Cleave: its cleave cost rather than its mana cost, and the text without its bracketed words (below).
        if (alternative == CleaveCast)
        {
            if (card.Cleaved is null || KeywordCost(card, "Cleave") is not PayMana cleaveCost)
                return;
            mana = ManaCost.Parse(string.Concat(cleaveCost.Symbols)).WithX(x);
            options.Add("Cleaved");
        }

        if (alternative == Flashback && KeywordCostFor(FlashbackCostOf(obj), player, "Flashback") is { } flashback)
        {
            mana = ManaCost.Free;
            options.Add("Flashback");
            if (!PlanAdditional(flashback, player, id, HasX(flashback) ? x : 0, ref mana, actions, options))
                return;
        }

        if (alternative == ForetoldCast && (ForetellCost(card) ?? ForetoldCost(obj)) is { } foretold)
        {
            options.Add("Foretold");
            // "Foretell {x}{x}{w}" (Starnheim Unleashed): X is chosen as it's cast, as much as can be paid for at most.
            if (foretold is PayMana { Symbols: var foretoldSymbols } && ManaCost.Parse(string.Concat(foretoldSymbols)) is { X: > 0 } foretoldCost
                && ManaPayment.MaxX(State, player, CostToCast(obj, player, foretoldCost, null), SpellPurpose(obj)) is var foretoldMost and > 0)
                x = Math.Clamp(Decide(new ChooseNumber(player, "Choose X", 0, foretoldMost)).Number, 0, foretoldMost);
            if (!PlanAdditional(foretold, player, id, x, ref mana, actions, options))
                return;
        }

        if (alternative == DisturbCast && obj.FrontFace is { } front && KeywordCost(front, "Disturb") is { } disturb)
        {
            options.Add("Disturbed");
            if (!PlanAdditional(disturb, player, id, 0, ref mana, actions, options))
                return;
        }

        // More than meets the eye: the card cast converted from the hand, for that cost instead of its mana cost.
        if (alternative == ConvertedCast && obj.FrontFace is { } converted && KeywordCost(converted, "MoreThanMeetsTheEye") is { } eye)
        {
            options.Add("Converted");
            if (!PlanAdditional(eye, player, id, 0, ref mana, actions, options))
                return;
        }

        if (alternative == OfferingCast)
        {
            options.Add("Offering");
            if (!PlanOffering(obj, player, ref mana))
                return;
        }

        if (alternative == MadnessCast && (KeywordCost(card, "Madness") ?? (obj.Chosen(MadnessCostChoice) is { } givenMadness ? new PayMana([givenMadness]) : null)) is { } madness)
        {
            options.Add("Madness");
            // "Madness {x}{r}": X is chosen as it's cast, as much as can be paid for at most.
            if (madness is PayMana { Symbols: var madnessSymbols } && ManaCost.Parse(string.Concat(madnessSymbols)) is { X: > 0 } madnessCost
                && ManaPayment.MaxX(State, player, madnessCost) is var madnessMost and > 0)
                x = Math.Clamp(Decide(new ChooseNumber(player, "Choose X", 0, madnessMost)).Number, 0, madnessMost);
            if (!PlanAdditional(madness, player, id, x, ref mana, actions, options))
                return;
        }

        // Harmonize given to the card ("gains harmonize until end of turn") costs what it was given with, or its mana cost.
        if ((KeywordCast(card, alternative) ?? (alternative == HarmonizeCast && HarmonizeCostOf(obj) is { } granted ? (granted, "Harmonized") : null)) is var (printedCost, keywordOption))
        {
            // "Dash costs you pay cost {2} less."
            var keywordCost = alternative == DashCast ? KeywordCostFor(printedCost, player, "Dash") : printedCost;
            options.Add(keywordOption);
            if (alternative == EmergeCast)
            {
                if (!PlanEmerge(obj, player, keywordCost, ref mana, options))
                    return;
            }
            else if (alternative == HarmonizeCast)
            {
                if (!PlanHarmonize(obj, player, keywordCost, ref mana))
                    return;
            }
            else
            {
                // "Overload {x}{x}{r}{r}": x is chosen for the keyword's cost, as for a mana cost with x, and is the spell's x.
                if (keywordCost is PayMana { Symbols: var symbols } && ManaCost.Parse(string.Concat(symbols)) is { X: > 0 } keywordMana)
                {
                    var most = ManaPayment.MaxX(State, player, CostToCast(obj, player, keywordMana, null), SpellPurpose(obj));
                    x = most > 0 ? Math.Clamp(Decide(new ChooseNumber(player, "Choose X", 0, most)).Number, 0, most) : 0;
                }
                if (!PlanAdditional(keywordCost, player, id, x, ref mana, actions, options))
                    return;
            }
        }
        if (alternative == PlottedCast)
            options.Add("Plotted");
        if (alternative == JumpStartCast)
        {
            options.Add("JumpStart");
            if (!PlanAdditional(_jumpStartCost, player, id, 0, ref mana, actions, options))
                return;
        }
        if (alternative == SneakCast && !PlanAdditional(_sneakReturn, player, id, 0, ref mana, actions, options))
            return;
        if (alternative == WebSlingingCast && !PlanAdditional(_webSlingingReturn, player, id, 0, ref mana, actions, options))
            return;
        if (alternative == RetraceCast)
        {
            options.Add("Retraced");
            if (!PlanAdditional(_retraceCost, player, id, 0, ref mana, actions, options))
                return;
        }

        // "You may exile two green cards from your hand rather than pay this spell's mana cost."
        AlternativeCost thisWay = null;
        if (alternative >= 0 && Alternatives(card).Concat(GrantedAlternatives(obj, player)).FirstOrDefault(a => a.Index == alternative).Alternative is { } chosen)
        {
            options.Add("Alternative");
            thisWay = chosen;
            // "You may exile a blue card with mana value x from your hand rather than pay this spell's mana cost" (Disrupting Shoal): x is the card's.
            if (NamingX(chosen) is { } named)
            {
                if (ChooseForX(named, player, id) is not { } fuel)
                    return;
                x = fuel.ManaValue;
                actions.Add(new Exile(new PinnedTargets([TargetRef.Of(fuel.Id)])));
            }
            foreach (var part in new[] { NamingX(chosen) is null ? chosen.Cost : null, chosen.Additional }.Where(c => c is not null))
                if (!PlanAdditional(part, player, id, 0, ref mana, actions, options))
                    return;
            if (anyManaPays)
                mana = AsGeneric(mana);
        }

        // An optional cost on top of the others: paid as the spell itself is, with convoke and with mana that may be spent on such a
        // spell only ("only to cast creature spells", "only to cast kicked spells").
        bool AffordsWith(ManaCost cost, string how = null) =>
            ManaPayment.CanPay(State, player, CostToCast(obj, player, cost, null), HasConvoke(obj, card, player),
                SpellPurpose(PaidAs(obj, how is null ? options : options.Append(how)), thisWay, x));

        // Kicker: an optional additional mana cost, decided as the spell is cast ("kicker {x}": with the x chosen).
        foreach (var (listedKicker, symbols) in Kickers(card))
            // ("Kicker {x}. X can't be 0": Thieving Skydiver isn't kicked for nothing.)
            if ((listedKicker.X == 0 || x > 0 || !card.Abilities.OfType<ActivationLimits>().Any(a => a.Timings.Any(t => t is { Kind: "XCantBeZero", Keyword: "Kicker" })))
                && (listedKicker.X > 0 ? KickerWithX(card, listedKicker, x, player, obj, mana) : listedKicker) is { } kicker
                && AffordsWith(mana.Plus(kicker), "Kicked") && (PaidForTargets(card, player, id, x, options, "Kicked") ?? (!free && !AffordsWith(mana) || Decide(new YesNo(player, $"Pay kicker {kicker}?")).Yes)))
            {
                mana = mana.Plus(kicker);
                // A second kicker paid ("kicker {b} and/or {r}") is "kicked twice", numbered as multikicker's payments are;
                // and which was paid is kept for "if it was kicked with its {r} kicker".
                options.Add(options.Contains("Kicked") ? "Kicked2" : "Kicked");
                options.Add(MTGRulesIR.Lowering.WhichKicker.Prefix + symbols);
            }

        // "Kicker—sacrifice a land", "kicker—{2}{r}, sacrifice a land": a kicker that isn't only mana, paid as the spell is
        // cast as an additional cost is.
        foreach (var keyword in card.Abilities.OfType<KeywordLine>().SelectMany(x => x.Keywords)
            .Where(x => CardDefinition.Normalize(x.Keyword) == "Kicker" && x.Cost is not (null or MTGRulesIR.Model.PayMana)))
        {
            var trial = mana;
            var planned = new List<Effect>();
            var extra = ImmutableHashSet.CreateBuilder<string>();
            if (AdditionalPayable(keyword.Cost, player, id, 0) && PlanAdditional(keyword.Cost, player, id, 0, ref trial, planned, extra)
                && AffordsWith(trial, "Kicked") && (PaidForTargets(card, player, id, x, options, "Kicked") ?? Decide(new YesNo(player, "Pay kicker?")).Yes))
            {
                mana = trial;
                actions.AddRange(planned);
                options.UnionWith(extra);
                options.Add(options.Contains("Kicked") ? "Kicked2" : "Kicked");
            }
        }

        // Multikicker: the kicker may be paid any number of times; each payment is another "Kicked". With two ("you may pay {1}{r}
        // and/or {1}{g} any number of times"), the payments of both are numbered together, and each also kept by its cost
        // ("Kicker:{1}{r}#2") for "for each additional {1}{r} you paid" (Quantities: TimesKickedWith).
        var kicks = options.Count(x => x.StartsWith("Kicked", StringComparison.Ordinal));
        foreach (var multikicker in card.Abilities.OfType<KeywordLine>().SelectMany(x => x.Keywords).Where(x => CardDefinition.Normalize(x.Keyword) == "Multikicker" && x.Cost is MTGRulesIR.Model.PayMana).ToList())
        {
            var symbols = string.Concat(((MTGRulesIR.Model.PayMana)multikicker.Cost).Symbols).ToLowerInvariant();
            var kicker = ManaCost.Parse(symbols);
            for (var times = 0; AffordsWith(mana.Plus(kicker), "Kicked") && Decide(new YesNo(player, $"Pay multikicker {kicker} (paid {times} times so far)?")).Yes; times++)
            {
                mana = mana.Plus(kicker);
                // The options are a set, so the second and later payments are numbered ("Kicked", "Kicked2", …).
                options.Add(kicks == 0 ? "Kicked" : $"Kicked{kicks + 1}");
                kicks++;
                options.Add($"{MTGRulesIR.Lowering.WhichKicker.Prefix}{symbols}#{times + 1}");
            }
        }

        // Squad {cost}: paid any number of times as an additional cost; each payment is another "Squad" ("Squad", "Squad2", …), and
        // as the creature enters it makes that many token copies of itself (KeywordAbilities, TimesSquadPaid).
        var squads = 0;
        foreach (var squad in card.Abilities.OfType<KeywordLine>().SelectMany(x => x.Keywords).Where(x => CardDefinition.Normalize(x.Keyword) == "Squad" && x.Cost is MTGRulesIR.Model.PayMana).ToList())
        {
            var squadCost = ManaCost.Parse(string.Concat(((MTGRulesIR.Model.PayMana)squad.Cost).Symbols).ToLowerInvariant());
            for (var times = 0; AffordsWith(mana.Plus(squadCost)) && Decide(new YesNo(player, $"Pay squad {squadCost} (paid {times} times so far)?")).Yes; times++)
            {
                mana = mana.Plus(squadCost);
                options.Add(++squads == 1 ? "Squad" : $"Squad{squads}");
            }
        }

        // "Squad—{1}, discard a card", "squad—exile four cards from your graveyard": a squad cost that isn't only mana, paid again
        // only while that many payments together can be (two discards, eight cards exiled); each payment's action is carried
        // out as the spell is cast, as a non-mana kicker's is.
        foreach (var squad in card.Abilities.OfType<KeywordLine>().SelectMany(x => x.Keywords).Where(x => CardDefinition.Normalize(x.Keyword) == "Squad" && x.Cost is not (null or MTGRulesIR.Model.PayMana)).ToList())
            for (var times = 0; times < 20; times++)
            {
                var trial = mana;
                var planned = new List<Effect>();
                if (SquadTimes(squad.Cost, times + 1) is not { } together || !AdditionalPayable(together, player, id, 0)
                    || !PlanAdditional(squad.Cost, player, id, 0, ref trial, planned, ImmutableHashSet.CreateBuilder<string>())
                    || !AffordsWith(trial)
                    || !Decide(new YesNo(player, $"Pay squad: {Interpreter.Describe(squad.Cost)} (paid {times} times so far)?")).Yes)
                    break;
                mana = trial;
                actions.AddRange(planned);
                options.Add(++squads == 1 ? "Squad" : $"Squad{squads}");
            }

        // Replicate: the replicate cost may be paid any number of times; the spell is copied once for each as it's cast (CastKeywordTriggers).
        // Replicate given to the spell ("each instant and sorcery spell you cast has replicate. the replicate cost is equal to its
        // mana cost") is an instance of its own, paid apart from the card's; the payments of all of them are counted together.
        var replicated = 0;
        var grantedReplicates = GrantedKeywords(State, obj, player).Where(k => CardDefinition.Normalize(k.Keyword) == "Replicate" && k.Cost is PayMana)
            .Select(k => ManaCost.Parse(string.Concat(((PayMana)k.Cost).Symbols)).WithX(x));
        foreach (var replicate in OptionalCosts(card, "Replicate").Concat(grantedReplicates).ToList())
            for (var times = 0; AffordsWith(mana.Plus(replicate)) && Decide(new YesNo(player, $"Pay replicate {replicate} (paid {times} times so far)?")).Yes; times++)
            {
                mana = mana.Plus(replicate);
                options.Add(++replicated == 1 ? "Replicated" : $"Replicated{replicated}");
            }
        foreach (var (action, times) in ReplicatesWithoutMana(obj, card, player, x, () => AffordsWith(mana)))
        {
            actions.Add(action);
            for (var n = 0; n < times; n++)
                options.Add(++replicated == 1 ? "Replicated" : $"Replicated{replicated}");
        }

        // "Buyback costs cost {2} less."
        foreach (var buyback in OptionalCosts(card, "Buyback").Select(x => x.AdjustGeneric(KeywordCostChange(player, "Buyback"))).ToList())
            if (AffordsWith(mana.Plus(buyback)) && Decide(new YesNo(player, $"Pay buyback {buyback}?")).Yes)
            {
                mana = mana.Plus(buyback);
                options.Add("Buyback");
            }
        // "Buyback—discard two cards" (Forbid): a buyback that isn't mana, paid as an additional cost is.
        foreach (var keyword in card.Abilities.OfType<KeywordLine>().SelectMany(x => x.Keywords)
            .Where(x => CardDefinition.Normalize(x.Keyword) == "Buyback" && x.Cost is not (null or MTGRulesIR.Model.PayMana)).ToList())
        {
            var trial = mana;
            var planned = new List<Effect>();
            var extra = ImmutableHashSet.CreateBuilder<string>();
            if (!options.Contains("Buyback") && AdditionalPayable(keyword.Cost, player, id, 0) && PlanAdditional(keyword.Cost, player, id, 0, ref trial, planned, extra)
                && AffordsWith(trial) && Decide(new YesNo(player, "Pay buyback?")).Yes)
            {
                mana = trial;
                actions.AddRange(planned);
                options.UnionWith(extra);
                options.Add("Buyback");
            }
        }

        // "You may cast this spell as though it had flash if you pay {2} more": the extra is due when it's cast at a time it couldn't be otherwise.
        if (PaidFlashExtra(card) is { } flashExtra && !SorceryTimingNow(player) && !(card.IsInstant || card.Keywords.Contains("Flash") || AsThoughFlash(player, obj)))
        {
            mana = mana.Plus(ManaCost.Parse(string.Concat(flashExtra.Symbols)));
            options.Add("FlashExtra");
        }
        // "… as though it had flash if you behold a dragon as an additional cost to cast it": that cost, when only it allows the cast now.
        if (FlashExtraCost(card) is { } flashCost && !SorceryTimingNow(player) && !(card.IsInstant || card.Keywords.Contains("Flash") || AsThoughFlash(player, obj)))
        {
            if (!PlanAdditional(flashCost, player, id, 0, ref mana, actions, options))
                return;
            options.Add("FlashExtra");
        }

        // Bargain: the caster may sacrifice an artifact, enchantment or token as the spell is cast (chosen as the cost is paid).
        if (BargainOpen(card, player)
            && (PaidForTargets(card, player, id, x, options, "Bargained") ?? (NeededForMana(obj, player, mana, options) || Decide(new YesNo(player, "Bargain: sacrifice an artifact, enchantment or token?")).Yes)))
        {
            actions.Add(_bargainCost);
            options.Add("Bargained");
        }

        // Gift: the caster may promise an opponent a gift, given as the spell starts to resolve (Game.GiveGift).
        // (Long River's Pull with no creature spell to counter is cast only so, Peerless Recycling for a lone card only without.)
        if (card.Keywords.Contains("Gift") && State.OpponentsOf(player).Any() && (PaidForTargets(card, player, id, x, options, "GiftPromised") ?? Decide(new YesNo(player, "Promise an opponent a gift?")).Yes))
            options.Add("GiftPromised");

        // Offspring: an optional additional cost; a 1/1 copy as it enters (KeywordAbilities).
        foreach (var offspring in OptionalCosts(card, "Offspring"))
            if (AffordsWith(mana.Plus(offspring)) && Decide(new YesNo(player, $"Pay offspring {offspring}?")).Yes)
            {
                mana = mana.Plus(offspring);
                options.Add("Offspring");
            }

        foreach (var cost in AdditionalCostsOf(card))
            if (!PlanAdditional(cost, player, id, x, ref mana, actions, options))
                return;
        if (!PlanCasualty(card, player, id, ref mana, actions, options))
            return;
        PlanConspire(card, player, id, actions, options);
        PlanTeamwork(card, player, options, PaidForTargets(card, player, id, x, options, "Teamwork"));

        List<Effect> effects = [];
        ImmutableDictionary<string, ImmutableList<TargetRef>> bindings = null;
        _modeCost = ManaCost.Free;
        _modeActions = [];
        var spellEffects = options.Contains("Fused") ? card.SpellEffects.Concat(card.Back.SpellEffects.Select(e => Rebound(e, "fuse")))
            : options.Contains("Cleaved") ? card.Cleaved.SpellEffects
            : card.SpellEffects;
        if (!card.IsPermanentCard)
            // "You may cast this spell as though it had flash …" is read as the spell is cast, not as it resolves ("the next sorcery
            // spell you cast this turn can be cast as though it had flash", Quicken, is what the spell does).
            foreach (var said in Specialized(spellEffects.Where(x => x is not (Optional { Effect: CastAsThoughFlash { Spells: null or Self } } or CastAsThoughFlash { Spells: null or Self })), options))
            {
                var specialized = options.Contains("Overloaded") ? Overloaded(said) : said;
                // Entwine: all the modes for an extra cost, if it can be paid on top of what's due.
                var entwine = OptionalCosts(card, "Entwine").FirstOrDefault();
                var entwinable = entwine is not null && ManaPayment.CanPay(State, player, CostToCast(obj, player, mana.Plus(entwine), null), HasConvoke(obj, card, player), SpellPurpose(obj)) ? entwine : null;
                // (Spree: each mode offered is one whose cost can still be paid on top of what's due, Game.ResolveModes.)
                _modesPaidFor = (obj, mana);
                var (resolved, modeBindings) = ResolveModes(specialized, player, entwinable, id, options, x: x);
                _modesPaidFor = default;
                effects.Add(resolved);
                if (modeBindings is not null)
                    bindings = (bindings ?? ImmutableDictionary<string, ImmutableList<TargetRef>>.Empty).SetItems(modeBindings);
            }

        mana = mana.Plus(_modeCost);
        actions.AddRange(_modeActions);
        // Splice onto Arcane: as an Arcane spell is cast, cards with splice in the hand may be revealed and their splice
        // costs paid to add their effects to it (they stay in the hand). A splice cost that isn't mana ("splice onto arcane—exile
        // four cards from your graveyard", "—an opponent gains 5 life") is done as the spell is cast, like an additional cost.
        // ("Splice onto instant or sorcery": onto any instant or sorcery spell.)
        if (!card.IsPermanentCard)
            foreach (var spliced in State.Player(player).Hand.Where(h => h != id).Select(State.Object).Where(x => x is not null).ToList())
                if (SpliceCostOf(spliced.Card, card.Subtypes.Contains("Arcane")) is { } spliceCost
                    && (spliceCost is PayMana || spliceCost is ActionCost && AdditionalPayable(spliceCost, player, id, x))
                    && (spliceCost is PayMana symbols ? ManaCost.Parse(string.Concat(symbols.Symbols)) : ManaCost.Free) is var splice
                    && ManaPayment.CanPay(State, player, CostToCast(obj, player, mana.Plus(splice), null), HasConvoke(obj, card, player), SpellPurpose(obj))
                    && Decide(new YesNo(player, $"Splice {spliced.Card.Name} onto {card.Name}{(spliceCost is PayMana ? $" for {splice}" : "")}?")).Yes)
                {
                    mana = mana.Plus(splice);
                    if (spliceCost is ActionCost { Action: var spliceAction })
                        actions.Add(spliceAction);
                    foreach (var added in Specialized(spliced.Card.SpellEffects, options))
                        effects.Add(Rebound(ResolveModes(added, player, source: id).Effect, $"splice{spliced.Id.Value}"));
                    options.Add("Spliced");
                    // Which card, for "each card with the same name as a card spliced onto that spell".
                    options.Add($"SplicedName:{spliced.Card.Name}");
                }
        // Bestowed, it's an aura spell with enchant creature.
        var slots = options.Contains("FaceDown") ? [] : options.Contains("Bestowed") ? [_bestowSlot] : options.Contains("Mutated") ? [_mutateSlot] : card.IsPermanentCard ? SpellSlots(card) : TargetSlots.Of(effects).ToList();
        // Targets are chosen after the optional costs are decided (601.2b–c): "for each time this spell was kicked" counts them.
        CastingOptions = options.ToImmutable();
        ImmutableList<TargetRef> targets;
        // (What taxes or cheapens it by its mana value asks with the X chosen: Reidane, God of the Worthy.)
        var priced = free ? obj : ForX(obj, x);
        var affordable = waivable is null && !options.Contains("FaceDown") ? AffordableTargets(priced, player, slots, mana, x, free) : null;
        if (slots is [{ Count: > 1 } many] && !options.Contains("FaceDown") && AffordableCount(priced, player, many, mana, x, free) is var payable && payable < many.Count)
            slots = [many with { Count = payable, Sized = many.Sized is Variable && x > payable ? null : many.Sized }];
        try { targets = ChooseTargetsFor(slots, player, id, x, xChosen: XCostOf(card).X > 0 || XInAdditionalCost(card), allowed: affordable is null ? null : affordable.Contains, flagbearers: true, cancelable: _takingAction); }
        finally { CastingOptions = null; }
        if (targets is null)
            return;
        var targetCounts = _lastTargetCounts;
        if (options.Contains(EvidenceOfTargetsOption))
        {
            // More than the graveyard can cover: targets are let go, the last ones first, as far as their slots allow.
            int Evidence() => targets.Where(t => t.IsObject).Select(t => State.Object(t.Object.Value)).Where(t => t is { Zone: Zone.Battlefield }).Sum(t => t.ManaValue);
            var evidenceAvailable = State.Player(player).Graveyard.Where(g => g != id).Sum(g => State.Object(g)?.ManaValue ?? 0);
            while (Evidence() > evidenceAvailable && Enumerable.Range(0, targetCounts.Count).LastOrDefault(i => targetCounts[i] > (slots[i].UpTo ? 0 : 1), -1) is var letGo and >= 0)
            {
                targets = targets.RemoveAt(targetCounts.Take(letGo + 1).Sum() - 1);
                targetCounts = targetCounts.SetItem(letGo, targetCounts[letGo] - 1);
            }
            if (Evidence() > evidenceAvailable)
                return;
            if (Evidence() > 0)
                actions.Add(new CollectEvidence(Evidence(), AsCost: true));
        }

        // Cost changes are judged with the targets known ("costs {1} less if it targets a tapped creature", strive's "for each target beyond the first").
        var bySelector = TargetSlots.BySlot(slots, targets, targetCounts);
        if (waivedIfTargeting is not null && waivable is { } unwaived
            && !targets.Any(t => t.IsObject && State.Object(t.Object.Value) is { } targeted && Filters.Matches(State, waivedIfTargeting with { Zone = null }, targeted, player, id)))
            mana = mana.Plus(ManaCost.Parse(string.Concat(unwaived.Symbols)));
        // Cast without paying its mana cost, what is left (kicker, additional costs) still takes cost increases and reductions
        // (rule 601.2f): Thalia's {1} and Sphere of Resistance's are due on a free noncreature spell too.
        var total = options.Contains("FaceDown") ? FaceDownCost(obj, player, free) : CostToCast(priced, player, mana, bySelector, manaCostUnpaid: free, options);
        // Strive and the like ("costs {2}{u} more for each target beyond the first", "costs 3 life more to cast for each
        // target"): more targets than can be paid for are let go, the last ones first, down to what each slot needs.
        while ((!ManaPayment.CanPay(State, player, total, HasConvoke(obj, card, player), SpellPurpose(PaidAs(obj, options), thisWay, x)) || LifeShort(actions, player, id, x, bySelector))
            && Enumerable.Range(0, targetCounts.Count).LastOrDefault(i => targetCounts[i] > (slots[i].UpTo ? 0 : 1), -1) is var trim and >= 0)
        {
            var end = targetCounts.Take(trim + 1).Sum();
            targets = targets.RemoveAt(end - 1);
            targetCounts = targetCounts.SetItem(trim, targetCounts[trim] - 1);
            bySelector = TargetSlots.BySlot(slots, targets, targetCounts);
            total = CostToCast(priced, player, mana, bySelector, manaCostUnpaid: free, options);
        }
        // "As an additional cost to cast green permanent spells, you may pay 2 life. Those spells cost {g} less to cast if you paid life this way."
        total = TakeLifeForMana(obj, player, total, actions, options);
        // Drought: "spells cost an additional 'sacrifice a swamp' to cast for each black mana symbol in their mana costs".
        foreach (var sacrifice in StandingSacrifices(obj.Card.ManaCost, player))
        {
            if (!AdditionalPayable(sacrifice, player, id, 0))
                return;
            actions.Add(sacrifice.Action);
        }
        // "Tap two untapped creatures and/or lands you control": chosen before the mana is paid, so none of it comes from them.
        if (!ChooseTapped(actions, obj, player, x, () => ManaPayment.CanPay(State, player, total, HasConvoke(obj, card, player), SpellPurpose(PaidAs(obj, options), thisWay, x))))
            return;
        // "Spells your opponents cast that target this creature cost an additional 3 life to cast" (Terror of the Peaks).
        var standingLife = StandingAdditionalLife(obj, player, bySelector);
        if (standingLife > 0)
        {
            if (CantPayLifeAsCost(player) || State.Player(player).Life < standingLife)
                return;
            actions.Add(new PayCost(new PayLife(new Fixed(standingLife))));
        }
        _lastSpent = ManaPool.Empty;
        _lastSpentFrom = [];
        // "If mana from a Treasure was spent to cast it": the mana waiting in the pool came from one, and the payment took some of it.
        var manaFrom = total.IsFree ? [] : FloatingManaFrom(player);
        var floating = State.Player(player).Pool.Total;
        // "Spend this mana only to cast face-down spells": the spell as it is being cast.
        if (!Pay(player, total, HasConvoke(obj, card, player), SpellPurpose(PaidAs(options.Contains("FaceDown") ? obj with { FaceDown = true } : obj, options), thisWay, x)))
            return;
        var spent = _lastSpent;
        var spentFrom = _lastSpentFrom;
        if (_lastPhyrexianLife > 0)
            options.UnionWith([PhyrexianLifePaid, $"{PhyrexianLifePaid}:{_lastPhyrexianLife}"]);
        if (State.Player(player).Pool.Total < floating)
            foreach (var kind in manaFrom)
                options.Add("ManaFrom" + kind);
        // (Mana the payment itself tapped for, too: a treasure sacrificed for it without waiting in the pool.)
        foreach (var kind in spentFrom.SelectMany(x => x.Made is { Card: var made } ? made.Types.Concat(made.Subtypes) : []))
            options.Add("ManaFrom" + kind);
        foreach (var creature in _lastConvoked)
            options.Add($"ConvokedBy:{creature.Value}");
        var delved = _lastDelved.Count > 0 ? string.Join(",", _lastDelved.Select(x => x.Value)) : null;
        options.Add("Cast");
        // (The copy of a prepared permanent's spell waits in exile, wherever Prepared.cs makes it.)
        options.Add("From" + (obj.Chosen(PreparedCopy) is null ? obj.Zone : Zone.Exile));
        if (obj.Chosen(PreparedCopy) is not null)
            options.Add(PreparedChoice);

        MoveToZone(id, Zone.Stack, player);
        // "If a creature card with flying was exiled with this creature's delve ability": the cards it delved, carried to the battlefield.
        if (delved is not null)
        {
            Emit(new ChoiceRecorded(id, GameObject.Delved, delved));
            // "Cards exiled with this creature" (Ethereal Forager, Murktide Regent): its delve's too, linked to the permanent the spell becomes.
            if (obj.Card.IsPermanentCard && State.Object(id) is { } delver)
                foreach (var gone in _lastDelved.Select(State.Object).Where(x => x is { Zone: Zone.Exile }).ToList())
                    Emit(new ExiledWith(new ExileLink(id, delver.ZoneChangeCount + 1, gone.Id, gone.ZoneChangeCount, player, player)));
        }
        if ((options.Contains("Flashback") || options.Contains("JumpStart") || options.Contains("Aftermath") || options.Contains("Harmonized")) && State.Object(id) is { } onStack)
            Emit(new ZoneReplacementCreated(new ZoneReplacement("LeaveTheStack", [(id, onStack.ZoneChangeCount)], Zone.Exile, null)));
        if (actions.Count > 0)
        {
            // The spell's targets are known by now ("this spell costs 3 life more to cast for each target").
            var ctx = new EffectContext(this, player, id, bySelector, x, new Dictionary<string, ImmutableList<TargetRef>>());
            if (_exiledForCostCards is { Count: > 0 } exiling)
                ctx.Binds[ExiledForCostBinding] = exiling;
            List<TargetRef> paid = [];
            foreach (var action in actions)
            {
                var before = ctx;
                ctx = AsCost(() => Interpreter.Execute(action, before), new CostPayment(action, id, targets));
                if (ctx.Affected is { Count: > 0 } affected)
                {
                    paid.AddRange(affected);
                    if (BindingOf(action) is { } binding)
                        ctx.Binds[binding] = affected;
                }
            }
            ctx.Binds["#cost"] = paid.ToImmutableList();
            bindings = (bindings ?? ImmutableDictionary<string, ImmutableList<TargetRef>>.Empty).SetItems(ctx.Binds);
            // "As an additional cost to cast this spell, choose a number between 0 and 5 … where X is the chosen number": the spell's x.
            if (actions.Any(a => a is ChooseEffect { Kinds: ["Number"] }))
                x = ctx.X;
        }
        // "If that mana is spent on a creature spell, …": a rider stays with the spell only if the spell is one it names (its mana value with the X chosen).
        if (State.Object(id) is { } uncounted && ForX(uncounted, x) is var ridden)
            spentFrom = spentFrom.Select(x => x.Rider is { } rider && !RiderFits(rider, ridden, player, x.Source) ? x with { Rider = null } : x).ToImmutableList();
        Emit(new CastOptionsChosen(id, options.ToImmutable(), spent, spentFrom.Count > 0 ? spentFrom : null));
        KeepGivenAsCast(id, given, player, options.ToImmutable());
        // "Whenever you waterbend": the waterbend cost paid as it was cast.
        if (options.Any(x => x == WaterbentOption || x.StartsWith(WaterbentInstead, StringComparison.Ordinal)))
            Emit(new KeywordActionTaken("Waterbend", player, id));
        if (paidForCounters > 0 && State.Object(id) is { Zone: Zone.Stack } counted)
            Emit(new EntryRiderAdded(new EntryRider(id, counted.ZoneChangeCount, [new PutCounters(null, new CounterSpec("+1/+1", new Fixed(paidForCounters), Additional: true))])));
        RidersOnCasting(id, player, spentFrom);
        // The x chosen stays with the spell as it becomes a permanent (Game.MoveToZone, Game.CheckStateAndTriggers).
        if (x > 0)
            Emit(new ChoiceRecorded(id, GameObject.PaidX, x.ToString()));
        var item = new StackItem(State.NextStackId, player, id, StackKind.Spell, effects.ToImmutableList(), targets, x, Spell: id, Description: card.Name, Bindings: bindings, TargetCounts: targetCounts);
        item = WithShares(item);
        Emit(new SpellCast(item, State.Object(id)?.Transformed == true));
        // "The next spell you cast this turn costs {1} less": used up by the spell it was for.
        if (State.Object(id) is { } cast)
        {
            foreach (var change in State.CostChangeList.Where(x => x.NextOnly && x.Player == player && HeldChangeFits(x, cast)).ToList())
                Emit(new CostChangeUsed(change));
            // "For one spell this turn, you may spend mana as though it were mana of any type": consumed when a spell is cast.
            foreach (var held in State.Temporary.Where(t => t.Standing && t.ActiveIn(State) && t.WhileController == player && t.Abilities is { Count: > 0 }
                && t.Abilities.OfType<StaticAbility>().Any(a => a.Effect is SpendManaAsThough { For: { Count: > 0 } f }
                    && f.Any(p => p.What is ObjectSelector { Filter.Qualifiers: { } q } && q.Any(k => k is { Vocabulary: "SpellOrdinal", Quality: "Next" })))).ToList())
                Emit(new TemporaryEffectEnded(held));
        }
    }

    /// <summary>Whether <paramref name="player"/> could cast <paramref name="obj"/> now as far as its costs go: mana (with cost changes) and additional costs; under <paramref name="permission"/>, for the cost it names or with any mana.</summary>
    /// <summary>
    /// Whether a spell cast without paying its mana cost can be cast: what is still due (additional costs, Thalia's or
    /// Sphere of Resistance's {1}, rule 601.2f) must be affordable.
    /// </summary>
    bool CanAffordFreeCast(GameObject obj, PlayerId player) =>
        CanAffordToCast(obj, player, new PlayPermission(obj.Id, player, obj.ZoneChangeCount, null, Free: true, Cost: ManaCost.Free));

    /// <summary>A modal spell's modes where each has a mana cost to add to the spell's (spree, tiered); null for any other spell.</summary>
    static IReadOnlyList<Mode> CostedModes(CardDefinition card) =>
        card.Abilities.OfType<SpellAbility>().Select(x => x.Effect).OfType<ModalEffect>().FirstOrDefault() is { Modes: { Count: > 0 } modes } && modes.All(m => m.Cost is PayMana) ? modes : null;

    /// <summary>
    /// Spree and tiered: at least one mode is chosen, so its cost is due too, whichever can be chosen and paid: Three Steps Ahead's "+ {2}" off
    /// an island and two other lands, though "+ {1}{U}" is no dearer; not Phantom Interference's "+ {1} — counter target spell" with no spell there.
    /// Without paying its mana cost too: a mode's cost is an additional one (118.9d).
    /// </summary>
    bool CanAffordToCast(GameObject obj, PlayerId player, PlayPermission permission = null) =>
        CostedModes(obj.Card) is { } modes
            ? modes.Any(mode => ModePossible(mode.Effect, player, obj.Id, 0) && CanAffordToCast(obj, player, permission, ManaCost.Parse(string.Concat(((PayMana)mode.Cost).Symbols))))
            : CanAffordToCast(obj, player, permission, null);

    bool CanAffordToCast(GameObject obj, PlayerId player, PlayPermission permission, ManaCost mode)
    {
        var mana = permission?.Cost ?? obj.Card.ManaCost.WithX(0);
        if (permission is { Waterbent: true, Cost: { } bent })
            obj = PaidAs(obj, [$"{WaterbentInstead}{bent.ManaValue}"]);
        if (permission?.AnyMana == true)
            mana = AsGeneric(mana);
        // "A spell cast this way costs {2} more to cast": paid with the rest of its mana.
        if (permission?.Extra is PayMana more && permission.WaivedIfTargeting is null)
            mana = mana.Plus(ManaCost.Parse(string.Concat(more.Symbols)));
        else if (permission?.Extra is { } extra && permission.WaivedIfTargeting is null && !AdditionalPayable(extra, player, obj.Id, 0))
            return false;
        // "If that spell doesn't target a creature you control, it costs {8} more" (Mavinda): due where there is no such creature it could target.
        else if (permission is { Extra: PayMana unwaived, WaivedIfTargeting: { } waives }
            && !SpellSlots(obj.Card).SelectMany(slot => TargetSlots.Candidates(slot, this, player, obj.Id)).Any(t => t.IsObject && State.Object(t.Object.Value) is { } could && Filters.Matches(State, waives with { Zone = null }, could, player, obj.Id)))
            mana = mana.Plus(ManaCost.Parse(string.Concat(unwaived.Symbols)));
        // "Pay life equal to its mana value rather than pay its mana cost": the life in place of the mana.
        if (permission?.ForLife == true)
        {
            if (mana.ManaValue > 0 && (CantPayLifeAsCost(player) || State.Player(player).Life < mana.ManaValue))
                return false;
            mana = ManaCost.Free;
        }
        // "You may cast this spell as though it had flash if you pay {2} more": due at a time it couldn't be cast otherwise (Cast adds it too).
        var card = obj.Card;
        if (PaidFlashExtra(card) is { } flashExtra && !SorceryTimingNow(player) && !(card.IsInstant || card.Keywords.Contains("Flash") || AsThoughFlash(player, obj)))
            mana = mana.Plus(ManaCost.Parse(string.Concat(flashExtra.Symbols)));
        if (mode is not null)
            mana = mana.Plus(mode);
        // "Costs {2} less for each creature sacrificed this way": as many as it takes, none of them making mana for it too.
        if (_exiledForCost is null && ReducesPerExiled(obj.Card) && AdditionalCostsOf(obj.Card).Select(KeywordAbilities.CostOf).Any(GivesUpAnyNumber))
            return FewestForCost(obj, player, mana, ExilableForCost(obj, player), true) >= 0;
        // (What is tapped for the cost makes none of the mana: Fear of Exposure off two lands and two more.)
        return HoldingTapped(obj, player, () => AffordsMana(obj, player, mana.Plus(RequiredAdditionalMana(obj, player)))
                // (With mana for kicked spells only, it may be affordable kicked and not otherwise.)
                || Kickers(obj.Card).Any(k => k.Cost.X == 0 && AffordsMana(PaidAs(obj, ["Kicked"]), player, mana.Plus(k.Cost).Plus(RequiredAdditionalMana(obj, player)))))
            && (XsOfWhatIsGiven(obj, player) is { } xs ? xs.Count > 0 : AdditionalCostsOf(obj.Card).All(cost => AdditionalPayable(cost, player, obj.Id, 0))) && StandingSacrificesPayable(obj, player);
    }

    /// <summary>Whether a spell's mana can be paid, with what changes its cost, for some targets it could have.</summary>
    bool AffordsMana(GameObject obj, PlayerId player, ManaCost mana)
    {
        bool Affords(Dictionary<IrNode, ImmutableList<TargetRef>> targets) =>
            ManaPayment.CanPay(State, player, WithLifeForMana(obj, player, CostToCast(obj, player, mana, targets)), HasConvoke(obj, obj.Card, player), SpellPurpose(obj));
        if (!PayableForATarget(obj, player, mana, SpellPurpose(obj)))
            return false;
        // "Each instant and sorcery spell you cast costs {1} less to cast for each creature it targets": affordable if
        // the targets it could be cast with would bring it within reach (the cost is judged again with those chosen).
        return Affords(PossibleTargets(obj, player)) || ReducedByTargets(player) && KindestTargets(obj, player, mana) is { } kindest && Affords(kindest);
    }

    /// <summary>Whether the life a spell's costs ask for with these targets ("3 life more to cast for each target") is more than its caster can pay.</summary>
    bool LifeShort(List<Effect> actions, PlayerId player, ObjectId spell, int x, Dictionary<IrNode, ImmutableList<TargetRef>> targets)
    {
        var ctx = new EffectContext(this, player, spell, targets, x);
        var due = actions.OfType<PayCost>().Select(pay => pay.Cost).OfType<PayLife>().Sum(life => Math.Max(0, Quantities.Evaluate(life.Amount, ctx) ?? 0));
        return due > 0 && (CantPayLifeAsCost(player) || State.Player(player).Life < due);
    }

    /// <summary>Whether a permanent makes some spells cost less for what they target ("for each creature it targets", "spells that target this creature cost {2} less").</summary>
    bool ReducedByTargets(PlayerId player) =>
        State.Battlefield.Any(holder => !holder.FaceDown && holder.Card.Abilities.Count > 0 && Characteristics.Of(State, holder).Facts.ReducesByTargets);

    internal static bool ReducesByTargets(StaticAbility ability) => ChangesByTargets(ability, "Less");

    static bool ChangesByTargets(StaticAbility ability, string change) =>
        CostModifications(ability).Any(x => x.Modification is { Action: null or "Cast" } changing && changing.Change == change
            && MTGRulesIR.Lowering.NodeWalker.Nodes(changing).Any(n => n is Targeting || n is ObjectFilter { Kinds: [{ Value: nameof(ObjectKind.Target) }] }));

    /// <summary>Whether it makes spells cost more, mana or life, for what they target ("spells your opponents cast that target this creature cost {2} more").</summary>
    internal static bool TaxesByTargets(Ability ability) => ability switch
    {
        StaticAbility says => ChangesByTargets(says, "More"),
        AdditionalCost { Spells: ObjectSelector { Filter.With: { } with }, Cost: PayLife } => with.Any(x => x is Targeting),
        _ => false,
    };

    /// <summary>Whether a permanent, or a spell on the stack (Kaervek's Torch), makes some spells cost more for what they target.</summary>
    bool TaxedByTargets() =>
        State.Battlefield.Any(holder => !holder.FaceDown && holder.Card.Abilities.Count > 0 && Characteristics.Of(State, holder).Facts.TaxesByTargets)
        || State.Stack.Any(x => x.Spell is { } there && State.Object(there) is { } spell && spell.Card.Abilities.Any(TaxesByTargets));

    /// <summary>
    /// Whether a spell can be paid for with some targets it could have, where something taxes those: with Icefall Regent the only creature
    /// to target, Doom Blade costs {2} more, and its caster without that can't cast it. <paramref name="slots"/>: what it targets, where
    /// that isn't what its card says (bestowed, an aura).
    /// </summary>
    bool PayableForATarget(GameObject obj, PlayerId player, ManaCost mana, ManaPayment.Purpose purpose, List<TargetSlot> slots = null)
    {
        if (!TaxedByTargets())
            return true;
        bool Pays(List<TargetSlot> asked) => LeastTargets(asked, obj, player, mana) is not { } least || PaysAimed(obj, player, mana, least, purpose);
        var aimed = slots ?? SpellSlots(obj.Card);
        // (Of a modal spell, one mode that can be paid for.)
        var modes = slots is null ? obj.Card.SpellEffects.OfType<ModalEffect>().SelectMany(x => x.Modes).Select(m => TargetSlots.Of([m.Effect]).ToList()).Where(x => TargetsAvailable(x, player, obj.Id)).ToList() : [];
        return modes.Count == 0 ? Pays(aimed) : modes.Any(x => Pays([.. aimed, .. x]));
    }

    bool PaysAimed(GameObject obj, PlayerId player, ManaCost mana, Dictionary<IrNode, ImmutableList<TargetRef>> targets, ManaPayment.Purpose purpose, bool free = false)
    {
        var life = StandingAdditionalLife(obj, player, targets);
        return (life == 0 || !CantPayLifeAsCost(player) && State.Player(player).Life >= life)
            && ManaPayment.CanPay(State, player, WithLifeForMana(obj, player, CostToCast(obj, player, mana, targets, manaCostUnpaid: free)), HasConvoke(obj, obj.Card, player), purpose);
    }

    /// <summary>The fewest targets a spell can be cast with, those it costs least for; null where one it needs is missing.</summary>
    Dictionary<IrNode, ImmutableList<TargetRef>> LeastTargets(IEnumerable<TargetSlot> slots, GameObject obj, PlayerId player, ManaCost mana)
    {
        var targets = new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance);
        foreach (var slot in slots)
        {
            if (slot.UpTo || slot.Selector is ObjectSelector { UpTo: true } || slot.Sized is Variable)
                continue;
            Dictionary<IrNode, ImmutableList<TargetRef>> At(TargetRef target) => new(ReferenceEqualityComparer.Instance) { [slot.Selector] = [target] };
            var candidates = TargetSlots.Candidates(slot, this, player, obj.Id).OrderBy(x => targets.Values.Any(t => t.Contains(x)) ? 1 : 0)
                .ThenBy(x => CostToCast(obj, player, mana, At(x)).ManaValue).ThenBy(x => StandingAdditionalLife(obj, player, At(x))).ToList();
            if (candidates.Count == 0)
                return null;
            targets[slot.Selector] = [candidates[0]];
        }
        return targets;
    }

    /// <summary>
    /// Targets a spell could be cast with, as many as each of its slots takes, different ones where there are enough,
    /// those it costs least for first ("spells your opponents cast that target this creature cost {1} less to cast")
    /// and then creatures: what a reduction for its targets counts most for.
    /// </summary>
    Dictionary<IrNode, ImmutableList<TargetRef>> KindestTargets(GameObject obj, PlayerId player, ManaCost mana)
    {
        int CostAt(TargetSlot slot, TargetRef target) =>
            CostToCast(obj, player, mana, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance) { [slot.Selector] = [target] }).ManaValue;
        var slots = SpellSlots(obj.Card);
        if (slots.Count == 0)
            return null;
        var targets = new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance);
        var used = new HashSet<TargetRef>();
        foreach (var slot in slots)
        {
            var candidates = TargetSlots.Candidates(slot, this, player, obj.Id)
                .OrderBy(x => used.Contains(x) ? 1 : 0)
                .ThenBy(x => CostAt(slot, x))
                .ThenBy(x => x.IsObject && State.Object(x.Object.Value) is { } candidate && Characteristics.Of(State, candidate).IsCreature ? 0 : 1)
                .Take(Math.Clamp(slot.Count, 1, 20)).ToImmutableList();
            if (candidates.Count == 0)
                return null;
            used.UnionWith(candidates);
            targets[slot.Selector] = candidates;
        }
        return targets;
    }

    /// <summary>
    /// The targets a spell with a single one can be paid for, where they differ in what it costs: "this spell costs {3} less to cast if it
    /// targets a tapped creature" (Seized from Slumber), "spells your opponents cast that target this creature cost {2} more". One it
    /// can't be paid for would undo the cast. Null where any will do, or none would.
    /// </summary>
    HashSet<TargetRef> AffordableTargets(GameObject obj, PlayerId player, List<TargetSlot> slots, ManaCost mana, int x, bool free)
    {
        if (slots is not [{ Count: 1, UpTo: false } slot])
            return slots.Count == 0 || !TaxedByTargets() ? null : Untaxed();
        var candidates = TargetSlots.Candidates(slot, this, player, obj.Id, x);
        if (candidates.Count < 2)
            return null;
        // (Most spells cost the same whatever they target: one payment tried for each cost there is.)
        var payable = new Dictionary<string, bool>();
        var able = candidates.Where(target =>
        {
            var at = new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance) { [slot.Selector] = [target] };
            var cost = CostToCast(obj, player, mana, at, manaCostUnpaid: free);
            var life = StandingAdditionalLife(obj, player, at);
            var key = $"{cost} {life}";
            if (!payable.TryGetValue(key, out var can))
                payable[key] = can = (life == 0 || !CantPayLifeAsCost(player) && State.Player(player).Life >= life)
                    && ManaPayment.CanPay(State, player, WithLifeForMana(obj, player, cost), HasConvoke(obj, obj.Card, player), SpellPurpose(obj));
            return can;
        }).ToHashSet();
        return able.Count == 0 || able.Count == candidates.Count ? null : able;

        // Of a spell with several targets, or that may go without: each it can be paid for with the fewest others.
        HashSet<TargetRef> Untaxed()
        {
            var (offered, paid) = (new HashSet<TargetRef>(), new HashSet<TargetRef>());
            foreach (var each in slots)
                if (LeastTargets(slots.Where(x => x != each), obj, player, mana) is { } others)
                    foreach (var target in TargetSlots.Candidates(each, this, player, obj.Id, x))
                    {
                        offered.Add(target);
                        if (!paid.Contains(target) && PaysAimed(obj, player, mana, new(others, ReferenceEqualityComparer.Instance) { [each.Selector] = [target] }, SpellPurpose(obj), free))
                            paid.Add(target);
                    }
            return paid.Count == offered.Count || paid.Count == 0 && slots.Any(x => !x.UpTo) ? null : paid;
        }
    }

    /// <summary>
    /// How many targets a spell can be paid for that costs more "for each target beyond the first" (Fireball, strive): no more are offered
    /// than that. One more would only be let go of again as the cost is paid, and whoever chose it would think it was hit.
    /// </summary>
    int AffordableCount(GameObject obj, PlayerId player, TargetSlot slot, ManaCost mana, int x, bool free)
    {
        if (!obj.Card.Abilities.SelectMany(CostModifications).Any(c => c.Modification.Spells is Self && MTGRulesIR.Lowering.NodeWalker.Nodes(c.Modification).Any(n => n is Qualifier { Quality: nameof(Distinction.BeyondTheFirst) })))
            return slot.Count;
        var candidates = TargetSlots.Candidates(slot, this, player, obj.Id, x);
        for (var n = 2; n <= Math.Min(slot.Count, candidates.Count); n++)
        {
            var at = new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance) { [slot.Selector] = candidates.Take(n).ToImmutableList() };
            if (!ManaPayment.CanPay(State, player, WithLifeForMana(obj, player, CostToCast(obj, player, mana, at, manaCostUnpaid: free)), HasConvoke(obj, obj.Card, player), SpellPurpose(obj)))
                return n - 1;
        }
        return slot.Count;
    }

    /// <summary>A mana cost paid with mana of any type: the same amount, all generic.</summary>
    static ManaCost AsGeneric(ManaCost cost) => cost.ManaValue == 0 ? ManaCost.Free : ManaCost.Parse("{" + cost.ManaValue + "}");

    /// <summary>
    /// Every legal target for each of a spell's target slots, so a cost change that depends on its targets ("costs {3}
    /// less if it targets a tapped creature") counts when some choice would earn it; the cost is judged again with the
    /// targets chosen.
    /// </summary>
    Dictionary<IrNode, ImmutableList<TargetRef>> PossibleTargets(GameObject obj, PlayerId player, int x = 0)
    {
        if (!obj.Card.Abilities.SelectMany(CostModifications).Any(x => x.Modification.Spells is Self && MTGRulesIR.Lowering.NodeWalker.Nodes(x.Modification).Concat(x.Condition is null ? [] : MTGRulesIR.Lowering.NodeWalker.Nodes(x.Condition)).Any(n => n is Targets)))
            return null;
        var targets = new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance);
        foreach (var slot in SpellSlots(obj.Card))
            targets[slot.Selector] = TargetSlots.Candidates(slot, this, player, obj.Id, x);
        return targets;
    }

    /// <summary>Whether a spell has convoke: the keyword, or "this spell has convoke".</summary>
    bool HasConvoke(GameObject spell, CardDefinition card, PlayerId player)
    {
        if (card.Keywords.Contains("Convoke") || card.Abilities.Any(a => a is StaticAbility { Effect: Convoke { Spells: Self or null } }))
            return true;
        // "Creature spells you cast have convoke": a permanent of the caster's gives it to the spells it names.
        var asSpell = AsCast(spell with { Card = card }, player);
        foreach (var (effect, source) in Characteristics.ActiveStatics(State))
            if (effect is Convoke { Spells: ObjectSelector granted } && source.Controller == player && Filters.Matches(State, SpellsCast(granted.Filter), asSpell, source.Controller, source.Id))
                return true;
        return GrantedKeywords(State, asSpell, player).Any(x => x.Keyword == "Convoke");
    }

    /// <summary>"Artifact spells you cast": the spells without "you cast", which the caller has checked and which a spell not yet cast doesn't meet.</summary>
    static ObjectFilter SpellsCast(ObjectFilter filter) =>
        filter.With is { Count: > 0 } with ? filter with { With = with.Where(x => x is not CastBy).ToList() } : filter;

    /// <summary>The ways to cast a card "rather than pay this spell's mana cost", with their conditions.</summary>
    static IEnumerable<(int Index, AlternativeCost Alternative)> Alternatives(CardDefinition card) =>
        card.Abilities.OfType<AlternativeCost>().Select((alternative, i) => (i, alternative)).Where(x => x.alternative.Replaces == "ThisSpellsManaCost");

    /// <summary>
    /// "You may pay {w}{u}{b}{r}{g} rather than pay the mana cost for spells you cast", "… for zombie creature spells you cast": the
    /// alternatives permanents grant to <paramref name="obj"/> cast by <paramref name="player"/>, numbered from 1000 (after the card's own).
    /// </summary>
    IEnumerable<(int Index, AlternativeCost Alternative)> GrantedAlternatives(GameObject obj, PlayerId player) =>
        GrantedAlternativesWithHolders(obj, player).Select(x => (x.Index, x.Alternative));

    /// <summary>
    /// <see cref="GrantedAlternatives"/> with the permanent each comes from and whether it may be used only once each turn
    /// ("once each turn, you may pay {0} rather than pay the mana cost for a spell you cast with mana value x or less").
    /// Every permanent's are looked at: whose spells it names is its filter's to say ("for spells you cast" are its
    /// controller's; "rather than pay the mana cost for a spell, its controller may discard a card that shares a color with
    /// that spell" is every player's). The filter is read with an effect's context, so "with mana value x or less, where x
    /// is the number of time counters on this enchantment" counts what's on the permanent.
    /// </summary>
    IEnumerable<(int Index, AlternativeCost Alternative, GameObject Holder, bool Once)> GrantedAlternativesWithHolders(GameObject obj, PlayerId player)
    {
        var n = 0;
        foreach (var holder in State.Battlefield)
        {
            var traits = Characteristics.Of(State, holder);
            if (!traits.Facts.OffersCosts)
                continue;
            var abilities = traits.Abilities;
            for (var i = 0; i < abilities.Count; i++)
            {
                if (GrantsAlternative(abilities[i], obj) is not { } granted)
                    continue;
                var index = 1000 + n++;
                var once = i + 1 < abilities.Count && abilities[i + 1] is ActivationLimits { ForCasting: true } limits && limits.Timings.Any(t => t.Kind == nameof(TimingKind.OnceEachTurn));
                if (once && UsedThisTurn(holder))
                    continue;
                var ctx = new EffectContext(this, holder.Controller, holder.Id, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance));
                if (granted is { Replaces: "Mana" or "ItsManaCost", Spells: ObjectSelector { Filter: var spells } }
                    && Filters.Matches(State, (spells ?? new ObjectFilter()) with { Zone = null }, obj with { Zone = Zone.Stack, Controller = player, CastWith = obj.Zone == Zone.Stack ? obj.CastWith : (obj.CastWith ?? ImmutableHashSet<string>.Empty).Add("From" + obj.Zone).Add(State.ActivePlayer == player ? "DuringYourTurn" : "DuringOpponentsTurn") }, holder.Controller, holder.Id, ctx: ctx))
                    yield return (index, granted with { Replaces = "ThisSpellsManaCost", Spells = null }, holder, once);
            }
        }
        foreach (var grant in State.PlayRestrictionList.Where(x => x.Player == player && x.Verb == NextSpellCosts))
        {
            var index = 1000 + n++;
            if (IsNextSpellOf(State, grant, AsCast(obj, player)))
                yield return (index, grant.Alternative with { Replaces = "ThisSpellsManaCost", Spells = null }, null, false);
        }
    }

    /// <summary>The cost a permanent's ability lets spells be cast for rather than their mana cost, for <paramref name="obj"/>; null for any other ability.</summary>
    static AlternativeCost GrantsAlternative(Ability ability, GameObject obj) => ability switch
    {
        AlternativeCost direct => direct,
        // "You may pay {x} rather than pay the mana cost for samurai spells you cast, where x is that spell's mana value" (Kentaro).
        StaticAbility { Effect: LetVariable { Definition: CharacteristicOf { Characteristic: "ManaValue" }, Effect: AlternativeCostOffer { Alternative: { Cost: PayMana { Symbols: ["{x}"] }, Replaces: "Mana", Spells: ObjectSelector } alt } } } =>
            alt with { Cost = new PayMana([$"{{{obj.ManaValue}}}"]) },
        _ => null,
    };

    /// <summary>
    /// What an alternative cost is, for the player it's offered to: "for {W}{U}{B}{R}{G} (Leyline of Mutation)", "for {0} (Charred Foyer
    /// // Warped Space)"; null for a cost that isn't only mana, or none found. The numbers are those of <see cref="GrantedAlternativesWithHolders"/>.
    /// </summary>
    public static string AlternativeCostText(GameState state, CastSpell cast)
    {
        if (state.Object(cast.Card) is not { } obj || cast.Alternative < 0)
            return null;
        if (CastsBack(cast.Alternative) && !obj.Transformed && obj.Card.Back is not null)
            obj = AsBackFace(obj);
        var index = cast.Alternative % BackAlternative;
        static string For(AlternativeCost cost) => cost is { Cost: PayMana { Symbols: var symbols }, Additional: null } ? $"for {string.Concat(symbols).ToUpperInvariant()}" : null;
        if (index < 1000)
            return For(Alternatives(obj.Card).FirstOrDefault(x => x.Index == index).Alternative);
        var granted = state.Battlefield.SelectMany(holder => Characteristics.AbilitiesOf(state, holder).Select(x => (Holder: holder, Cost: GrantsAlternative(x, obj)))).Where(x => x.Cost is not null).ElementAtOrDefault(index - 1000);
        return For(granted.Cost) is { } paying ? $"{paying} ({granted.Holder.Card.Name})" : null;
    }

    /// <summary>Whether <paramref name="player"/> could cast <paramref name="obj"/> now for an alternative cost: its condition holds and its costs can be paid.</summary>
    bool CanAffordAlternative(GameObject obj, PlayerId player, AlternativeCost alternative, PlayPermission permission = null)
    {
        // Cast by permission from elsewhere: with what that adds ("by paying 1 life in addition to their other costs"), and mana of any type.
        var added = permission?.WaivedIfTargeting is null ? permission?.Extra : null;
        if (added is not (null or MTGRulesIR.Model.PayMana) && !AdditionalPayable(added, player, obj.Id, 0))
            return false;
        if (alternative.If is { } condition && Conditions.Evaluate(condition, new EffectContext(this, player, obj.Id, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance))) != true)
            return false;
        var mana = new[] { alternative.Cost, alternative.Additional, added }.OfType<PayMana>().Aggregate(ManaCost.Free, (sum, m) => sum.Plus(ManaCost.Parse(string.Concat(m.Symbols))));
        if (permission?.AnyMana == true)
            mana = AsGeneric(mana);
        return HoldingTapped(obj, player, () => ManaPayment.CanPay(State, player, CostToCast(obj, player, mana.Plus(RequiredAdditionalMana(obj, player)), null), HasConvoke(obj, obj.Card, player), SpellPurpose(obj, alternative))
                && PayableForATarget(obj, player, mana.Plus(RequiredAdditionalMana(obj, player)), SpellPurpose(obj, alternative)))
            && (NamingX(alternative) is not { } named || ExiledForX(named, player, obj.Id).Any(x => x.Id != obj.Id))
            && new[] { NamingX(alternative) is null ? alternative.Cost : null, alternative.Additional }.Where(c => c is not null and not MTGRulesIR.Model.PayMana).All(c => AdditionalPayable(c, player, obj.Id, 0))
            && AdditionalCostsOf(obj.Card).All(cost => AdditionalPayable(cost, player, obj.Id, 0)) && StandingSacrificesPayable(obj, player);
    }

    /// <summary>
    /// A card's kicker costs, each with its symbols as the text writes them: one, or the two of "kicker {b} and/or {r}"
    /// (the second is the keyword's parameter).
    /// </summary>
    static IEnumerable<(ManaCost Cost, string Symbols)> Kickers(CardDefinition card)
    {
        foreach (var keyword in card.Abilities.OfType<KeywordLine>().SelectMany(x => x.Keywords).Where(x => CardDefinition.Normalize(x.Keyword) == "Kicker" && x.Cost is PayMana))
        {
            var first = string.Concat(((PayMana)keyword.Cost).Symbols).ToLowerInvariant();
            yield return (ManaCost.Parse(first), first);
            const string andOr = "and/or ";
            if (keyword.Parameter?.Trim() is { } parameter && parameter.StartsWith(andOr, StringComparison.OrdinalIgnoreCase) && parameter[andOr.Length..].Trim().ToLowerInvariant() is ['{', .., '}'] second)
                yield return (ManaCost.Parse(second), second);
        }
    }

    /// <summary>"X can't be 0", said of a spell.</summary>
    static bool XCantBeZero(CardDefinition card) => card.Abilities.OfType<ActivationLimits>().Any(x => x.ForCasting && x.Timings.Any(t => t is { Kind: "XCantBeZero", Keyword: null }));

    /// <summary>A kicker with x in it ("kicker {x}", "kicker {x}{2}"), if the card has one.</summary>
    internal static ManaCost KickerX(CardDefinition card) => Kickers(card).Select(k => k.Cost).FirstOrDefault(k => k.X > 0);

    /// <summary>
    /// "Spend only colored mana on x. no more than one mana of each color may be spent this way": the kicker's x as one mana of each of
    /// x different colors.
    /// </summary>
    static bool OneOfEachColorX(CardDefinition card) => card.Abilities.OfType<XManaOnly>().Any(x => x is { Color: "Colored", OneOfEachColor: true });

    /// <summary>
    /// The largest x a "kicker {x}" spell could be kicked for (0 when it can't be kicked): what pays the spell and the kicker, within
    /// five for one mana of each color.
    /// </summary>
    int KickerXMax(GameObject obj, PlayerId player, ManaCost kicker)
    {
        var card = obj.Card;
        var withX = OneOfEachColorX(card) ? kicker with { XColors = [Color.White, Color.Blue, Color.Black, Color.Red, Color.Green] } : kicker;
        var most = Math.Max(0, PayableXOrNone(obj, player, ManaPayment.MaxX(State, player, CostToCast(obj, player, card.ManaCost.Plus(withX), null), SpellPurpose(PaidAs(obj, ["Kicked"])))));
        if (!OneOfEachColorX(card))
            return most;
        // (Two red mana are one of the x, not two: as many colors as can be paid beside the spell itself.)
        for (most = Math.Min(most, 5); most > 0 && KickerWithX(card, kicker, most, player, obj, card.ManaCost) is null; most--) ;
        return most;
    }

    /// <summary>The kicker with the x chosen in it: plain, or one mana of each of x different colors the caster can pay (null if they can't).</summary>
    ManaCost KickerWithX(CardDefinition card, ManaCost kicker, int x, PlayerId player, GameObject obj, ManaCost mana)
    {
        if (!OneOfEachColorX(card))
            return kicker.WithX(x);
        var paying = kicker.WithX(0);
        var left = new List<string> { "{w}", "{u}", "{b}", "{r}", "{g}" };
        for (var i = 0; i < x; i++)
        {
            var color = left.FirstOrDefault(c => ManaPayment.CanPay(State, player, CostToCast(obj, player, mana.Plus(paying).Plus(ManaCost.Parse(c)), null), HasConvoke(obj, card, player), SpellPurpose(PaidAs(obj, ["Kicked"]))));
            if (color is null)
                return null;
            paying = paying.Plus(ManaCost.Parse(color));
            left.Remove(color);
        }
        return paying;
    }

    /// <summary>
    /// Emerge: the creatures the caster could sacrifice to cast <paramref name="obj"/> for its emerge <paramref name="cost"/>
    /// reduced by the creature's mana value, with the mana at hand.
    /// </summary>
    ImmutableList<GameObject> EmergeFodder(GameObject obj, PlayerId player, Cost cost)
    {
        if (cost is not PayMana symbols)
            return [];
        var emerge = ManaCost.Parse(string.Concat(symbols.Symbols));
        // "Emerge from artifact": an artifact, in place of a creature.
        var from = obj.Card.Abilities.OfType<KeywordLine>().SelectMany(x => x.Keywords).FirstOrDefault(x => x.Keyword == "Emerge")?.Parameter ?? "Creature";
        return State.Battlefield.Where(x => x.Controller == player && Characteristics.Of(State, x).Types.Contains(from)
                && ManaPayment.CanPay(State, player, CostToCast(obj, player, emerge.AdjustGeneric(-x.ManaValue).Plus(RequiredAdditionalMana(obj, player)), null), HasConvoke(obj, obj.Card, player), SpellPurpose(obj)))
            .ToImmutableList();
    }

    /// <summary>Emerge, as the spell is cast: a creature is sacrificed, and the emerge cost reduced by its mana value is what's paid.</summary>
    bool PlanEmerge(GameObject obj, PlayerId player, Cost cost, ref ManaCost mana, ImmutableHashSet<string>.Builder options)
    {
        var fodder = EmergeFodder(obj, player, cost);
        if (fodder.Count == 0 || cost is not PayMana symbols)
            return false;
        var candidates = fodder.Select(x => TargetRef.Of(x.Id)).ToImmutableList();
        var picked = Decide(new ChooseTargets(player, $"Emerge: choose what to sacrifice to cast {obj.Card.Name}", candidates, 1, 1)).FirstOffered(candidates, candidates[0]);
        var eaten = State.Object(picked.Object.Value);
        // "X of those tokens, where x is the sacrificed creature's toughness", as it last was, for when the creature cast has entered.
        var toughness = eaten is null ? 0 : Characteristics.Of(State, eaten).Toughness;
        if (eaten is null || !Sacrifice(player, eaten.Id, "Emerge"))
            return false;
        options.Add($"EmergedToughness:{toughness}");
        mana = mana.Plus(ManaCost.Parse(string.Concat(symbols.Symbols)).AdjustGeneric(-eaten.ManaValue));
        return true;
    }

    /// <summary>Whether <paramref name="player"/> has creatures to tap for the teamwork of <paramref name="card"/>.</summary>
    bool TeamworkOpen(CardDefinition card, PlayerId player) =>
        KeywordAmount(card, "Teamwork") is { } power
        && State.Battlefield.Where(x => x.Controller == player && !x.Tapped).Select(x => Characteristics.Of(State, x)).Where(x => x.IsCreature).Sum(x => x.Power) >= power;

    /// <summary>
    /// Teamwork N, decided as the spell is cast: the caster may tap creatures they control with total power N or more, chosen
    /// one at a time (the strongest offered first) until there's enough, recorded as "Teamwork".
    /// </summary>
    void PlanTeamwork(CardDefinition card, PlayerId player, ImmutableHashSet<string>.Builder options, bool? decided)
    {
        if (KeywordAmount(card, "Teamwork") is not { } power)
            return;
        var untapped = State.Battlefield.Where(x => x.Controller == player && !x.Tapped && Characteristics.Of(State, x).IsCreature).OrderByDescending(x => Characteristics.Of(State, x).Power).ToList();
        // (Cast when only a teamwork spell could be, it is one.)
        var needed = !SorceryTimingNow(player) && !card.IsInstant && !card.Keywords.Contains("Flash")
            && card.Abilities.Any(a => a is StaticAbility { Effect: CastAsThoughFlash { Spells: null or Self }, While: WasCastWith { How: "Teamwork" } });
        if (!TeamworkOpen(card, player) || !needed && !(decided ?? Decide(new YesNo(player, $"Teamwork {power}: tap creatures with total power {power} or more to cast {card.Name} using teamwork?")).Yes))
            return;
        var total = 0;
        while (total < power && untapped.Count > 0)
        {
            var candidates = untapped.Select(x => TargetRef.Of(x.Id)).ToImmutableList();
            var picked = Decide(new ChooseTargets(player, $"Teamwork {power}: tap a creature ({total} power tapped so far)", candidates, 1, 1)).Targets?.FirstOrDefault(candidates.Contains) ?? candidates[0];
            var creature = untapped.First(x => x.Id == picked.Object.Value);
            untapped.Remove(creature);
            total += Characteristics.Of(State, creature).Power;
            Emit(new Tapped(creature.Id));
            // "Whenever this creature becomes tapped to pay a teamwork cost."
            Emit(new KeywordActionTaken("Teamwork", player, creature.Id));
        }
        options.Add("Teamwork");
    }

    /// <summary>What conspiring taps: two untapped creatures the caster controls that share a color with the spell.</summary>
    static readonly Effect _conspireCost = new Tap(new ObjectSelector(Quantifier.Count, new ObjectFilter(Kinds: [new Term("Creature", "CardType")], Qualifiers: [new Qualifier("Untapped", false, "TapState")],
        Controller: new Controlled(new PlayerSelector(PlayerKind.You)), With: [new SharesCharacteristic("Color", new Self())]), new Fixed(2)));

    /// <summary>
    /// Conspire, decided as the spell is cast: two untapped creatures sharing a color with it are tapped (with its other costs),
    /// and the spell is copied (CastKeywordTriggers). "Each noncreature spell you cast has conspire": what a permanent gives the
    /// spell counts too, each instance paid on its own ("Conspired", "Conspired2", …), two more creatures for each.
    /// </summary>
    void PlanConspire(CardDefinition card, PlayerId player, ObjectId id, List<Effect> actions, ImmutableHashSet<string>.Builder options)
    {
        var instances = (card.Keywords.Contains("Conspire") ? 1 : 0)
            + (State.Object(id) is { } spell ? GrantedKeywords(State, spell, player).Count(x => CardDefinition.Normalize(x.Keyword) == "Conspire") : 0);
        var able = State.Battlefield.Count(x => x.Controller == player && !x.Tapped && Characteristics.Of(State, x) is { IsCreature: true } traits && traits.Colors.Overlaps(card.Colors));
        for (var paid = 0; paid < instances && able >= 2 * (paid + 1); paid++)
        {
            if (!Decide(new YesNo(player, $"Conspire: tap two untapped creatures that share a color with {card.Name} to copy it?")).Yes)
                return;
            actions.Add(_conspireCost);
            options.Add(paid == 0 ? "Conspired" : $"Conspired{paid + 1}");
        }
    }

    /// <summary>What bargaining sacrifices: an artifact, an enchantment or a token the caster controls.</summary>
    static readonly Effect _bargainCost = new Sacrifice(new PlayerSelector(PlayerKind.You),
        new ObjectSelector(Quantifier.Any, new ObjectFilter(Kinds: [new Term("Permanent", "CardType")], Controller: new Controlled(new PlayerSelector(PlayerKind.You)),
            With: [new QualifierChoice([new Qualifier("Artifact", Vocabulary: "CardType"), new Qualifier("Enchantment", Vocabulary: "CardType"), new Qualifier("Token", Vocabulary: "TokenWord")])])));

    /// <summary>The mana of a card's optional extra cost keyword ("kicker {4}", "buyback {3}").</summary>
    static IEnumerable<ManaCost> OptionalCosts(CardDefinition card, string keyword) =>
        card.Abilities.OfType<KeywordLine>().SelectMany(x => x.Keywords)
            .Where(x => CardDefinition.Normalize(x.Keyword) == keyword && x.Cost is PayMana)
            .Select(x => ManaCost.Parse(string.Concat(((PayMana)x.Cost).Symbols)));

    /// <summary>A card's splice cost, mana or not, onto an instant or sorcery spell that is arcane or isn't.</summary>
    static Cost SpliceCostOf(CardDefinition card, bool ontoArcane = true) =>
        card.Abilities.OfType<KeywordLine>().SelectMany(x => x.Keywords)
            .FirstOrDefault(x => CardDefinition.Normalize(x.Keyword) == "Splice" && x.Cost is not null && (ontoArcane || x.Parameter == "instant or sorcery")) is { Cost: var cost } ? KeywordAbilities.CostOf(cost) : null;

    /// <summary>
    /// "As an additional cost to cast creature spells, you may pay any amount of mana. If you do, that creature enters with that many
    /// additional +1/+1 counters on it": a permanent of the caster's that says so, the amount chosen as the spell is cast (added to its
    /// mana) and returned to become the counters (Chorus of the Conclave).
    /// </summary>
    int AnyAmountForCounters(GameObject obj, PlayerId player, ref ManaCost mana)
    {
        var total = 0;
        if (mana.X > 0)
            return 0;
        foreach (var holder in State.Battlefield.Where(x => x.Controller == player && !x.FaceDown).ToList())
            foreach (var cost in Characteristics.AbilitiesOf(State, holder).OfType<AdditionalCost>().Where(PaysAnyAmountForCounters))
            {
                if (cost.Spells is not ObjectSelector { Filter: { } filter } || !Resolver.PoolMatches(filter with { Kinds = [new Term(nameof(ObjectKind.Card), nameof(ObjectKind))], Zone = null }, obj, EffectContext.Snapshot(State, player, holder.Id))
                    || !PrintedAbilities(holder).SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).Any(x => x is PutCounters { Counters.Count: Special { Kind: "ThatMany" } } or CounterSpec { Count: Special { Kind: "ThatMany" } }))
                    continue;
                var most = ManaPayment.MaxX(State, player, CostToCast(obj, player, mana with { X = 1 }, null));
                if (most <= 0)
                    continue;
                var paid = Math.Clamp(Decide(new ChooseNumber(player, $"{holder.Card.Name}: pay how much more mana for +1/+1 counters?", 0, most)).Number, 0, most);
                mana = mana.AdjustGeneric(paid);
                total += paid;
            }
        return total;
    }

    /// <summary>"As an additional cost to cast creature spells, you may pay any amount of mana", as the IR says it.</summary>
    public static bool PaysAnyAmountForCounters(AdditionalCost cost) =>
        cost is { Spells: ObjectSelector, Cost: ActionCost { Action: Optional { Effect: PayCost { Cost: PayAnyAmount { Resource: "Mana", Most: null } } } } };

    const string EvidenceOfTargetsOption = "EvidenceOfTargets";

    /// <summary>The black mana symbols in a cost: {b}, hybrid and phyrexian ones with black, {2/b}.</summary>
    /// <summary>
    /// "While you're searching your library, you may cast this card from your library": as <paramref name="searcher"/> searches their
    /// library, each such card in it they can cast now (paying its costs) they may, before the search goes on.
    /// </summary>
    public void CastWhileSearching(PlayerId searcher)
    {
        foreach (var card in State.Player(searcher).Library.Select(State.Object)
            .Where(x => x is not null && x.Card.Abilities.Any(a => a is StaticAbility { Effect: CastWhileSearchingLibrary })).ToList())
        {
            if (State.Object(card.Id) is not { Zone: Zone.Library } still || still.Card.IsLand)
                continue;
            var permission = new PlayPermission(still.Id, searcher, still.ZoneChangeCount, State.Turn, false);
            if (!CanAffordToCast(still, searcher, permission) || !TargetsAvailable(SpellSlots(still.Card), searcher, still.Id))
                continue;
            if (!Decide(new YesNo(searcher, $"Cast {still.Card.Name} from your library while searching it?")).Yes)
                continue;
            Cast(still.Id, searcher, ManaPayment.MaxX(State, searcher, still.Card.ManaCost));
        }
    }

    /// <summary>Control of a player in force at once and only while something resolves (PlayerControlEnded ends it).</summary>
    public const string WhileResolving = "WhileResolving";

    /// <summary>A mark on a card a commanded player plays: only lands' mana may pay for it (ManaPayment.OnlyFrom).</summary>
    public const string OnlyLandMana = "OnlyLandMana";

    /// <summary>On a spell a player was made to cast: who controls that player while it resolves.</summary>
    public const string CommandedBy = "CommandedBy";

    /// <summary>
    /// "You control that player until {this} finishes resolving. The player plays that card if able. While doing so, the player can
    /// activate mana abilities only if they're from lands that player controls …": <paramref name="commander"/> makes the decisions while
    /// <paramref name="player"/> plays <paramref name="card"/> — a land if they could play one now, a spell cast paying only with their lands'
    /// mana, then theirs while it resolves too.
    /// </summary>
    public void CommandPlay(PlayerId commander, PlayerId player, ObjectId card)
    {
        if (State.Object(card) is not { Zone: Zone.Hand } obj || obj.Owner != player)
            return;
        Emit(new PlayerControlGained(player, commander, WhileResolving));
        try
        {
            if (obj.Card.IsLand)
            {
                // (A land can't be played, for any reason, when it isn't that player's turn: 305.3.)
                if (State.ActivePlayer == player && State.Player(player).LandsPlayedThisTurn < LandPlays(player) && !Forbidden(player, obj))
                {
                    _playingLand = true;
                    MoveToZone(card, Zone.Battlefield, player);
                    _playingLand = false;
                    Emit(new LandPlayed(player, card, Zone.Hand));
                }
                return;
            }
            Emit(new ChoiceRecorded(card, OnlyLandMana, "true"));
            var marked = State.Object(card);
            if (CanAffordToCast(marked, player) && TargetsAvailable(SpellSlots(marked.Card), player, card))
                Cast(card, player, ManaPayment.MaxX(State, player, marked.Card.ManaCost, new ManaPayment.Purpose(Spell: marked)));
            if (State.Object(card) is { Zone: Zone.Stack })
                Emit(new ChoiceRecorded(card, CommandedBy, commander.Value.ToString()));
            else if (State.Object(card) is { } stayed && stayed.Chosen(OnlyLandMana) is not null)
                Emit(new ChoiceRecorded(card, OnlyLandMana, ""));
        }
        finally
        {
            Emit(new PlayerControlEnded(player, WhileResolving));
        }
    }

    /// <summary>The graveyard cards collecting evidence may exile: any but the source, or those its filter names ("black cards").</summary>
    internal static IEnumerable<GameObject> EvidenceCards(CollectEvidence evidence, PlayerId player, ObjectId? source, EffectContext ctx) =>
        ctx.State.Player(player).Graveyard.Where(id => id != source).Select(ctx.State.Object)
            .Where(x => x is not null && (evidence.Filter is not { } filter || Resolver.PoolMatches(filter with { Zone = null }, x, ctx)));

    /// <summary>What a card counts toward collected evidence: its mana value, or its black mana symbols.</summary>
    internal static int EvidenceValue(CollectEvidence evidence, GameObject card) =>
        evidence.Measure == "BlackManaSymbols" ? BlackSymbols(card.Card.ManaCost) : card.ManaValue;

    /// <summary>What the cards count toward collected evidence together: "four or more card types among them" counts each type once.</summary>
    internal static int EvidenceTotal(CollectEvidence evidence, IEnumerable<GameObject> cards) =>
        evidence.Measure == "CardTypes" ? cards.SelectMany(x => x.Card.Types).Distinct().Count() : cards.Sum(x => EvidenceValue(evidence, x));

    public static int BlackSymbols(ManaCost cost) =>
        cost.Colored.GetValueOrDefault(Color.Black) + cost.Hybrid.Count(h => h.Contains(Color.Black)) + cost.TwoOrColors.Count(c => c == Color.Black)
        + (cost.Phyrexian ?? []).Count(p => p.Contains(Color.Black));

    /// <summary>A permanent's "… cost an additional 'sacrifice a swamp' … for each black mana symbol in their … costs" (Drought).</summary>
    public static bool PerBlackSymbol(CostModification mod) =>
        mod is { PerEach: Special { Kind: "BlackManaSymbols" }, ExtraCost: ActionCost { Action: Sacrifice { Objects: ObjectSelector } } };

    /// <summary>The extra sacrifices a cost with black symbols takes, as one Sacrifice of that many for each permanent that says so.</summary>
    internal IEnumerable<ActionCost> StandingSacrifices(ManaCost cost, PlayerId player, string action = "Cast")
    {
        var black = BlackSymbols(cost);
        if (black == 0)
            yield break;
        foreach (var holder in State.Battlefield.Where(x => !x.FaceDown).ToList())
            foreach (var mod in Characteristics.AbilitiesOf(State, holder).OfType<StaticAbility>().Select(x => x.Effect).OfType<CostModification>().Where(m => m.Action == action && PerBlackSymbol(m)))
            {
                var extra = (ActionCost)mod.ExtraCost;
                var sacrifice = (Sacrifice)extra.Action;
                yield return extra with { Action = sacrifice with { Objects = ((ObjectSelector)sacrifice.Objects) with { Quantifier = Quantifier.Count, Count = new Fixed(black) } } };
            }
    }

    bool StandingSacrificesPayable(GameObject obj, PlayerId player) =>
        StandingSacrifices(obj.Card.ManaCost, player).All(cost => AdditionalPayable(cost, player, obj.Id, 0));

    /// <summary>"Collect evidence X, where X is the total mana value of the permanents this spell targets" (Urgent Necropsy).</summary>
    public static bool EvidenceOfTargets(Effect action) =>
        action is KeywordAction { Actions: [{ Keyword: "CollectEvidence", Amount: TotalOf { Of: Reference { Text: "the permanents this spell targets" }, Characteristic: "ManaValue" } }] };

    internal static IEnumerable<Cost> AdditionalCostsOf(CardDefinition card) =>
        card.Abilities.OfType<AdditionalCost>().Where(x => x.Spells is Self).Select(x => x.Cost);

    /// <summary>
    /// Whether a spell's X is chosen for an additional cost that isn't mana: "as an additional cost to cast this spell, discard X
    /// cards / pay X life / sacrifice X lands / blight X". X is chosen as it's cast (601.2b), its mana cost having none.
    /// </summary>
    /// <summary>Whether a cost names X ("remove x loyalty counters from among planeswalkers you control").</summary>
    internal static bool HasX(Cost cost) => MTGRulesIR.Lowering.NodeWalker.Nodes(KeywordAbilities.CostOf(cost)).Any(n => n is Variable { Name: "X" or "x" })
        // "Flashback {x}{r}{r}": an x among its mana symbols, which "equal to its mana cost" gives as one (Snapcaster Mage and Blaze).
        || KeywordAbilities.CostOf(cost) is PayMana { Symbols: var symbols } && symbols.Any(x => x.Contains("{x}", StringComparison.OrdinalIgnoreCase));

    /// <summary>The largest X a flashback cost naming X can be paid for.</summary>
    int FlashbackX(GameObject obj, PlayerId player, Cost flashback)
    {
        // "Flashback {x}{r}{r}{r}": as large as the mana can pay.
        if (KeywordAbilities.CostOf(flashback) is PayMana { Symbols: var symbols } && ManaCost.Parse(string.Concat(symbols)) is { X: > 0 } withX)
            return ManaPayment.MaxX(State, player, CostToCast(obj, player, withX, null), SpellPurpose(obj));
        int low = 0, high = 99;
        while (low < high)
        {
            var mid = (low + high + 1) / 2;
            if (AdditionalPayable(flashback, player, obj.Id, mid))
                low = mid;
            else
                high = mid - 1;
        }
        return low;
    }

    /// <summary>The least X a flashback cost may be paid for: 1 where the card says "if you cast this spell this way, x can't be 0".</summary>
    static int LeastFlashbackX(CardDefinition card, Cost flashback) =>
        HasX(flashback) && card.Abilities.OfType<ActivationLimits>().Any(x => x.ForCasting && x.Timings.Any(t => t is { Kind: "XCantBeZero", Keyword: "Flashback" })) ? 1 : 0;

    internal static bool XInAdditionalCost(CardDefinition card) =>
        XCostOf(card).X == 0 && AdditionalCostsOf(card).Any(cost => MTGRulesIR.Lowering.NodeWalker.Nodes(cost).Any(n => n is Variable { Name: "X" or "x" }));

    /// <summary>
    /// The largest X such an additional cost can be paid for (any less can be too), within what the spell's text allows ("x can't be
    /// greater than the greatest toughness among creatures you control"). Life paid for X leaves the payer at least 1: paying it all is
    /// legal but loses the game, and isn't offered (a narrower but legal choice).
    /// </summary>
    int AdditionalX(GameObject obj, PlayerId player)
    {
        if (XsOfWhatIsGiven(obj, player) is { } xs)
            return xs.DefaultIfEmpty(0).Max();
        var costs = AdditionalCostsOf(obj.Card).ToList();
        var most = XRule(State, obj, player).Most is { } bound ? Math.Min(bound, 99) : 99;
        if (costs.Any(cost => MTGRulesIR.Lowering.NodeWalker.Nodes(KeywordAbilities.CostOf(cost)).Any(n => n is PayLife { Amount: Variable })))
            most = Math.Min(most, State.Player(player).Life - 1);
        int low = 0, high = Math.Max(0, most);
        while (low < high)
        {
            var mid = (low + high + 1) / 2;
            if (costs.All(cost => AdditionalPayable(cost, player, obj.Id, mid)))
                low = mid;
            else
                high = mid - 1;
        }
        return low;
    }

    /// <summary>Total additional life cost imposed by permanents on the battlefield ("spells your opponents cast that target this creature cost an additional 3 life to cast").</summary>
    int StandingAdditionalLife(GameObject spell, PlayerId caster, Dictionary<IrNode, ImmutableList<TargetRef>> bySelector)
    {
        var total = 0;
        var asCast = spell with { Zone = Zone.Stack, Controller = caster };
        foreach (var source in State.Battlefield)
            foreach (var extra in Characteristics.AbilitiesOf(State, source).OfType<AdditionalCost>())
                if (extra is { Spells: ObjectSelector { Filter: { } filter }, Cost: PayLife { Amount: Fixed { Value: var life } } } && life > 0)
                {
                    var ctx = new EffectContext(this, source.Controller, source.Id, bySelector);
                    if (Filters.Matches(State, filter with { Zone = null }, asCast, source.Controller, source.Id, ctx: ctx))
                        total += life;
                }
        return total;
    }

    /// <summary>The mana a card's required additional costs add ("waterbend {5}" among them), an X in it counted as none.</summary>
    /// <remarks>
    /// Of "sacrifice a creature or enchantment or pay {2}" (Betrayer's Bargain, Lightning Axe), the {2} where nothing else can be paid:
    /// it is due with the spell's own mana, so the two together must be payable for the spell to be cast.
    /// </remarks>
    ManaCost RequiredAdditionalMana(GameObject obj, PlayerId player) =>
        AdditionalCostsOf(obj.Card).Select(ChoicesOf).Where(x => x is not null)
            .Select(options => options.Where(x => BesidesManaPayable(x, player, obj.Id)).Select(ManaIn).MinBy(x => x.ManaValue) ?? ManaCost.Free)
            .Aggregate(AdditionalManaOf(obj.Card), (sum, least) => sum.Plus(least)).WithX(0);

    /// <summary>The costs a cost lets its payer choose among; null where it is no choice.</summary>
    static IReadOnlyList<Cost> ChoicesOf(Cost cost) =>
        KeywordAbilities.CostOf(cost) switch
        {
            CostChoice choice => choice.Options,
            ActionCost { Action: ChoiceOf choice } => choice.Options.Select(x => (Cost)new ActionCost(x)).ToList(),
            _ => null,
        };

    /// <summary>A cost to choose, in words: "Pay {2}", "Pay 3 life".</summary>
    static string InWords(Cost cost) =>
        CostText(cost) is var text && text.StartsWith('{') ? "Pay " + text : char.ToUpperInvariant(text[0]) + text[1..];

    /// <summary>The mana in a cost: all of it, or its parts' beside actions; none in an action.</summary>
    static ManaCost ManaIn(Cost cost) =>
        KeywordAbilities.CostOf(cost) switch
        {
            PayMana mana => ManaCost.Parse(string.Concat(mana.Symbols)),
            CompoundCost compound => compound.Parts.Select(ManaIn).Aggregate(ManaCost.Free, (sum, part) => sum.Plus(part)),
            ActionCost { Action: PayCost { Cost: var wrapped, Times: null } } => ManaIn(wrapped),
            _ => ManaCost.Free,
        };

    /// <summary>Whether <paramref name="added"/>'s mana can be paid on top of <paramref name="mana"/>, what the spell being cast costs so far, for some targets it could have.</summary>
    bool AffordsOnTop(Cost added, ManaCost mana, PlayerId player, ObjectId spell) =>
        ManaIn(added) is var more && (more.IsFree || State.Object(spell) is not { } obj || AffordsMana(Waterbends(added) ? PaidAs(obj, [WaterbentOption]) : obj, player, mana.Plus(more)));

    static ManaCost AdditionalManaOf(CardDefinition card) =>
        AdditionalCostsOf(card).Select(KeywordAbilities.CostOf).OfType<PayMana>().Aggregate(ManaCost.Free, (sum, mana) => sum.Plus(ManaCost.Parse(string.Concat(mana.Symbols))));

    /// <summary>
    /// What a spell's text says its X is: "x is the number of artifact and/or creature cards in an opponent's graveyard as you
    /// cast this spell" (exactly that), "x can't be greater than the number of players in the game" (at most that). Stated as a
    /// static <see cref="LetVariable"/> of X whose definition is a <see cref="Bound"/>, judged as the spell is cast.
    /// </summary>
    internal static (int? Exact, int? Most) XRule(GameState state, GameObject obj, PlayerId player)
    {
        int? exact = null, most = null;
        foreach (var rule in obj.Card.Abilities.OfType<StaticAbility>())
            if (rule.Effect is LetVariable { Name: "X" or "x", Definition: Bound bound }
                && Quantities.Evaluate(bound.Value, EffectContext.Snapshot(state, player, obj.Id)) is { } value)
            {
                if (bound.Comparison == Comparison.Equal)
                    exact = value;
                else if (bound.Comparison == Comparison.LessOrEqual)
                    most = Math.Min(most ?? value, value);
            }
        return (exact, most);
    }

    /// <summary>What a card's X is paid in: its mana cost, and an additional cost that has one ("as an additional cost to cast this spell, waterbend {X}").</summary>
    internal static ManaCost XCostOf(CardDefinition card) =>
        card.ManaCost.X > 0 || AdditionalManaOf(card) is not { X: > 0 } additional ? card.ManaCost : card.ManaCost.Plus(additional);

    /// <summary>
    /// What a card cast face down costs (708.4): {3}, changed as any other spell's cost is, for the nameless 2/2 that it is and by nothing it
    /// says itself ("face-down spells you cast this turn cost {1} less", Goblin Maskmaker; "each spell costs {1} more", Sphere of Resistance).
    /// </summary>
    ManaCost FaceDownCost(GameObject obj, PlayerId player, bool free) =>
        CostToCast(obj with { FaceDown = true, Card = FaceDownCard(obj.Card) }, player, free ? ManaCost.Free : ManaCost.Parse("{3}"), null, manaCostUnpaid: free);

    /// <summary>
    /// The mana a spell costs <paramref name="player"/> after cost changes: "this spell costs {1} less for each …"
    /// on the spell, and "spells you cast cost {1} less / your opponents cast cost {1} more" on permanents.
    /// Reductions take generic mana only. <paramref name="manaCostUnpaid"/>: the spell is cast without paying its mana cost,
    /// which <paramref name="cost"/> already leaves out.
    /// </summary>
    public ManaCost CostToCast(GameObject spell, PlayerId player, ManaCost cost, Dictionary<IrNode, ImmutableList<TargetRef>> targets, bool manaCostUnpaid = false, ICollection<string> options = null)
    {
        var asSpell = AsCast(spell, player);
        // "The first creature spell you cast during each of your turns costs {1} less to cast": it is being cast now, in this turn.
        asSpell = asSpell with { CastWith = asSpell.CastWith.Add(State.ActivePlayer == player ? "DuringYourTurn" : "DuringOpponentsTurn") };
        var reduction = 0;
        var withoutManaCost = false;
        var state = State;

        void Apply(CostModification modification, EffectContext ctx)
        {
            if (modification.Action is not (null or "Cast"))
                return;
            // "The next red or green creature spell you cast this turn can be cast without paying its mana cost."
            if (modification.Change == "Free")
            {
                if (modification.Condition is not { } free || Conditions.Evaluate(free, ctx) == true)
                    withoutManaCost = true;
                return;
            }
            if (modification.Condition is { } condition && !(modification.Spells is Self ? CostConditionHolds(condition, ctx, spell, player, options) : Conditions.Evaluate(condition, ctx) == true))
                return;
            var times = modification.PerEach is null ? 1
                : PerExiledThisWay(modification) && modification.Spells is Self ? _exiledForCost ?? ExilableForCost(spell, player).Count
                : Quantities.Evaluate(modification.PerEach, ctx) ?? 0;
            if (times <= 0)
                return;
            // "Costs {x} less to cast, where x is …": x as the context has it.
            var amount = ManaCost.Parse(string.Concat(modification.Amount?.Symbols ?? [])).WithX(Math.Max(0, ctx.X));
            for (var i = 0; i < times; i++)
                if (modification.Change == "Less")
                {
                    reduction += amount.Generic;
                    // "Costs {u} (or {1}) less to cast": a colored reduction takes that color's mana from the cost, else a generic one.
                    foreach (var (color, count) in amount.Colored)
                        for (var c = 0; c < count; c++)
                            if (cost.Colored.GetValueOrDefault(color) > 0)
                                cost = cost with { Colored = cost.Colored[color] == 1 ? cost.Colored.Remove(color) : cost.Colored.SetItem(color, cost.Colored[color] - 1) };
                            else if (!modification.ColoredOnly)
                                reduction++;
                }
                else if (modification.Change == "More")
                    cost = cost.Plus(amount);
        }

        // "Spells your opponents cast that target this creature cost {2} more to cast": the spell as it's being cast, and
        // what it targets once its targets are chosen. Before then (whether it could be afforded at all) a change that
        // depends on its targets is counted neither way.
        var aimed = targets?.Values.SelectMany(x => x).ToList();
        bool SpellFits(ObjectSelector selector, GameObject holder, EffectContext ctx)
        {
            var targeting = selector.Filter?.With?.OfType<Targeting>().ToList() ?? [];
            var filter = targeting.Count == 0 ? selector.Filter : selector.Filter with { With = selector.Filter.With.Where(x => x is not Targeting).ToList() };
            return Filters.Matches(state, filter, asSpell, holder.Controller, holder.Id, selector.Other ? holder.Id : null, ctx: ctx)
                && targeting.All(x => aimed is not null && SpellTargets(x, aimed, holder, ctx));
        }

        // The spell's own cost changes, read where it is (hand, graveyard, …) as if it were the spell.
        var own = new EffectContext(this, player, spell.Id, targets ?? new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance));
        foreach (var ability in spell.Card.Abilities)
            foreach (var (modification, condition, variable) in CostModifications(ability))
                if (modification.Spells is Self)
                {
                    var ctx = variable is { } let && Quantities.Evaluate(let.Definition, own) is { } value ? own with { X = value } : own;
                    if (condition is null || Conditions.Evaluate(condition, ctx) == true)
                        Apply(modification, ctx);
                }

        // "Artifact creature spells you cast have affinity for artifacts": the keyword a permanent gives, as the spell's own.
        foreach (var affinity in GrantedKeywords(state, spell, player).Where(x => CardDefinition.Normalize(x.Keyword) == "Affinity"))
            foreach (var ability in KeywordAbilities.Expand([new KeywordLine([affinity])], spell: true))
                foreach (var (modification, _, _) in CostModifications(ability))
                    if (modification.Spells is Self)
                        Apply(modification, own);

        // "As long as {this} is on the stack, spells that target it cost {2} more to cast" (Kaervek's Torch): a spell's own rule, there.
        var onStack = state.Stack.Select(x => x.Spell is { } there ? state.Object(there) : null)
            .Where(x => x is not null && x.Card.Abilities.Any(a => a is StaticAbility { Effect: CostModification, While: IsInZone { Object: Self, Place.Zone: "Stack" } }));
        // (And an emblem, "artifact spells you cast cost {1} less to cast": Saheeli, Filigree Master.)
        foreach (var source in state.Battlefield.Concat(state.Emblems).Concat(onStack))
        {
            var traits = Characteristics.Of(state, source);
            if (traits.LostAbilities)
                continue;
            foreach (var ability in traits.Abilities.OfType<StaticAbility>())
                foreach (var (modification, condition, variable) in CostModifications(ability))
                {
                    var selectors = modification.Spells switch
                    {
                        ObjectSelector one => [one],
                        Union union => union.Members.OfType<ObjectSelector>().ToList(),
                        _ => new List<ObjectSelector>(),
                    };
                    if (selectors.Count == 0)
                        continue;
                    var ctx = new EffectContext(this, source.Controller, source.Id, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance), TriggerSubject: TargetRef.Of(spell.Id)) { Pricing = true };
                    if (condition is not null && Conditions.Evaluate(condition, ctx) != true)
                        continue;
                    if (!selectors.Any(selector => SpellFits(selector, source, ctx)))
                        continue;
                    // "Instant and sorcery spells you cast cost {x} less to cast, where x is this creature's power."
                    if (variable is { } let && Quantities.Evaluate(let.Definition, ctx) is { } value)
                        ctx = ctx with { X = value };
                    // "Cost {1} less to cast for each creature it targets": the spell's targets, as they're chosen.
                    Apply(modification, targets is null ? ctx : ctx with { TargetsBySelector = targets });
                }
        }

        // What effects have set up: "the next spell you cast this turn costs {1} less to cast", "artifact spells you cast this turn cost {1} less".
        foreach (var change in state.CostChangeList)
            if (change.Player == player && HeldChangeFits(change, asSpell))
                Apply(change.Modification, new EffectContext(this, change.Controller, change.Source, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)) with { X = change.X });

        if (withoutManaCost && !manaCostUnpaid)
            cost = cost.Without(spell.Card.ManaCost.WithX(0));
        var total = cost.AdjustGeneric(-reduction);
        // "Each spell that would cost less than three mana to cast costs three mana to cast": after every other change, the
        // shortfall in generic mana (Trinisphere).
        foreach (var (effect, holder) in Characteristics.ActiveStatics(state))
            if (effect is SpellCostFloor floor && Quantities.Evaluate(floor.Minimum, Context(holder.Controller, holder.Id)) is { } least && total.ManaValue < least)
                total = total.AdjustGeneric(least - total.ManaValue);
        return ApplySpendRules(total, player, asSpell);
    }

    /// <summary>
    /// Whether a spell with <paramref name="aimed"/> as its targets is one that "targets this creature", "targets a
    /// merfolk you control", "targets you or a permanent you control", "targets enchanted player", as the permanent
    /// <paramref name="holder"/> that says so reads it.
    /// </summary>
    bool SpellTargets(Targeting targeting, IReadOnlyList<TargetRef> aimed, GameObject holder, EffectContext ctx)
    {
        if (!AsFewAsAsked(targeting, aimed))
            return false;
        if (targeting.Target is null)
            return aimed.Count > 0;
        bool Hits(Selector named, TargetRef target) => named switch
        {
            Self => target.IsObject && target.Object == holder.Id,
            // "That target enchanted creature": the one the aura is on.
            ObjectSelector { Quantifier: Quantifier.Attached } => target.IsObject && holder.AttachedTo == target.Object,
            ObjectSelector selector => target.IsObject && State.Object(target.Object.Value) is { } hit && Filters.Matches(State, selector.Filter, hit, holder.Controller, holder.Id, ctx: ctx),
            PlayerSelector player => target.IsPlayer && Resolver.Players(player, ctx).Contains(target.Player.Value),
            Union union => union.Members.Any(member => Hits(member, target)),
            _ => false,
        };
        // "That targets only this creature": every target it has is this one.
        return targeting.Count == "Only" ? aimed.Count > 0 && aimed.All(x => Hits(targeting.Target, x)) : aimed.Any(x => Hits(targeting.Target, x));
    }

    /// <summary>A cost paid with mana spent as though it were mana of any color: its colored symbols ask only for mana (and, for mana of any type, its colorless and snow ones too).</summary>
    static ManaCost AsAnyColor(ManaCost cost, bool anyType) =>
        cost with
        {
            Generic = cost.Generic + cost.Colored.Values.Sum() + cost.Hybrid.Count + cost.TwoOrColors.Count + cost.Phyrexians.Count + (anyType ? cost.Colorless + cost.Snow : 0),
            Colored = ImmutableDictionary<Color, int>.Empty,
            Hybrid = ImmutableList<ImmutableArray<Color>>.Empty,
            TwoOrColor = null,
            Phyrexian = null,
            XColor = null,
            XColors = default,
            Colorless = anyType ? 0 : cost.Colorless,
            Snow = anyType ? 0 : cost.Snow,
        };

    /// <summary>
    /// Whether a standing "spend mana as though" rule is one the engine reads: mana of any color or type, for everything,
    /// for the spells it names, or for activating the abilities of the permanents it names ("to activate abilities of
    /// creatures you control").
    /// </summary>
    public static bool SpendRuleRead(SpendManaAsThough rule) =>
        OnlyColorOf(rule) is not null && rule.For is null or { Count: 0 } ||
        // "You may spend mana from snow sources as though it were mana of any color to cast those spells" (ManaPayment.Sources).
        rule is { Spent: "Snow", AsThough: "Color", For: { Count: > 0 } snowFor } && snowFor.All(x => x is { Verb: "Cast", What: ObjectSelector }) ||
        (rule.Spent is null or "AnyType" || Colors.OfName(rule.Spent) is not null && (Colors.OfName(rule.AsThough) is not null || rule.AsThough == "Color"))
        && (rule.For is null or { Count: 0 } || rule.For.All(x => x is { Verb: "Cast" or "Activate", What: ObjectSelector { Quantifier: Quantifier.All or Quantifier.Count } }
            || x is { Verb: "Activate", What: Self }));

    /// <summary>
    /// "You may spend other mana only as though it were colorless mana" beside "you may spend white mana as though it were mana of any
    /// color" (Celestial Dawn), stated as mana other than white spent only as colorless: the color the rest is; null for any other rule.
    /// </summary>
    static Color? OnlyColorOf(SpendManaAsThough rule) =>
        rule is { Spent: ['N', 'o', 'n', .. var kept], AsThough: "Colorless" } ? Colors.OfName(kept) : null;

    /// <summary>The color a player's other mana may not stand for: <see cref="OnlyColorOf"/> on a permanent they're under.</summary>
    Color? OnlyColorFor(PlayerId player)
    {
        foreach (var source in State.Battlefield)
        {
            if (source.Card.Abilities.Count == 0 || source.FaceDown)
                continue;
            foreach (var ability in Characteristics.AbilitiesOf(State, source).OfType<StaticAbility>())
            {
                if (ability.Effect is not SpendManaAsThough rule || OnlyColorOf(rule) is not { } kept)
                    continue;
                var ctx = new EffectContext(this, source.Controller, source.Id, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance));
                if (ability.While is { } condition && Conditions.Evaluate(condition, ctx) != true)
                    continue;
                if (Resolver.Players(rule.Player ?? new PlayerSelector(PlayerKind.You), ctx).Contains(player))
                    return kept;
            }
        }
        return null;
    }

    /// <summary>A cost whose colored symbols can be paid only with <paramref name="kept"/> mana: each of them that color, generic as it was.</summary>
    static ManaCost OnlyIn(ManaCost cost, Color kept)
    {
        var colored = cost.Colored.Values.Sum();
        ImmutableArray<Color> only = [kept];
        return cost with
        {
            Colored = colored > 0 ? ImmutableDictionary<Color, int>.Empty.Add(kept, colored) : ImmutableDictionary<Color, int>.Empty,
            Hybrid = cost.Hybrid.Select(_ => only).ToImmutableList(),
            TwoOrColor = cost.TwoOrColor?.Select(_ => kept).ToImmutableList(),
            Phyrexian = cost.Phyrexian?.Select(_ => only).ToImmutableList(),
            XColor = cost.XColor is null && cost.XColors.IsDefaultOrEmpty ? null : kept,
            XColors = default,
            ColorlessBut = kept,
        };
    }

    /// <summary>Applies any standing mana-spending rules (any color/type, or color-as-color like Sunglasses of Urza) to <paramref name="cost"/>.</summary>
    ManaCost ApplySpendRules(ManaCost cost, PlayerId player, GameObject spell, GameObject activating = null)
    {
        // "You may spend other mana only as though it were colorless mana": the colored symbols take the one color left (which may
        // stand for any color, the same card says, and does so below), and {C} any of the others.
        if (OnlyColorFor(player) is { } kept)
            cost = OnlyIn(cost, kept);
        if (SpendsAsAny(player, spell, activating) is { } anyType)
            return AsAnyColor(cost, anyType);
        // "You may spend colorless mana as though it were mana of any color to cast that spell" (Abstruse Appropriation): each colored symbol
        // takes its color or colorless mana, what is in the pool already as well as what is tapped for it.
        if (spell is not null && State.PermissionList.Any(x => x.ColorlessAsAny && x.Card == spell.Id && x.Player == player))
            cost = cost with { OrColorless = [.. cost.Colored.SelectMany(x => Enumerable.Repeat(x.Key, x.Value))] };
        var subs = ColorSubstitutions(player, spell, activating).ToList();
        if (subs.Count == 0)
            return cost;
        var colored = cost.Colored;
        var hybrid = cost.Hybrid;
        foreach (var group in subs.GroupBy(x => x.AsThough))
        {
            var target = group.Key;
            var alts = group.Select(x => x.Spent).Distinct().ToList();
            if (colored.TryGetValue(target, out var count) && count > 0)
            {
                colored = colored.Remove(target);
                var choices = ImmutableArray.CreateRange(alts.Prepend(target).Distinct());
                for (var i = 0; i < count; i++)
                    hybrid = hybrid.Add(choices);
            }
            hybrid = hybrid.Select(h => h.Contains(target) ? ImmutableArray.CreateRange(h.Concat(alts).Distinct()) : h).ToImmutableList();
        }
        return cost with { Colored = colored, Hybrid = hybrid };
    }

    IEnumerable<(Color Spent, Color AsThough)> ColorSubstitutions(PlayerId player, GameObject spell, GameObject activating = null)
    {
        foreach (var source in State.Battlefield)
        {
            if (source.Card.Abilities.Count == 0 || source.FaceDown)
                continue;
            foreach (var ability in Characteristics.AbilitiesOf(State, source).OfType<StaticAbility>())
            {
                if (ability.Effect is not SpendManaAsThough rule || Colors.OfName(rule.Spent) is not { } spent)
                    continue;
                // "Spend blue mana as though it were mana of any color": blue in place of each color.
                Color[] asThoughs = rule.AsThough == "Color" ? Colors.All : Colors.OfName(rule.AsThough) is { } one ? [one] : [];
                if (asThoughs.Length == 0)
                    continue;
                var ctx = new EffectContext(this, source.Controller, source.Id, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance));
                if (ability.While is { } condition && Conditions.Evaluate(condition, ctx) != true)
                    continue;
                if (!Resolver.Players(rule.Player ?? new PlayerSelector(PlayerKind.You), ctx).Contains(player))
                    continue;
                // "… to pay the activation costs of this creature's abilities": its own abilities, the ones it has gained too.
                if (rule.For is { Count: > 0 } purposes
                    && !purposes.Any(x => x is { Verb: "Activate", What: Self } && activating?.Id == source.Id || x.What is ObjectSelector { Filter: var filter } && (x.Verb == "Activate" ? activating : spell) is { } named
                        && (Filters.Matches(State, (filter ?? new ObjectFilter()) with { Zone = null }, named, source.Controller, source.Id)
                            || x.Verb == "Cast" && State.Object(named.Id) is { Zone: not Zone.Stack } where && Filters.Matches(State, (filter ?? new ObjectFilter()) with { Zone = null }, where, source.Controller, source.Id))))
                    continue;
                foreach (var asThough in asThoughs)
                    yield return (spent, asThough);
            }
        }
        // "Until end of turn, you may spend white mana as though it were mana of any color": a rule held for the turn, for the player it was made for.
        foreach (var held in State.Temporary.Where(t => t.Standing && t.ActiveIn(State) && t.WhileController == player && t.Abilities is { Count: > 0 }))
            foreach (var ability in held.Abilities.OfType<StaticAbility>())
                if (ability.Effect is SpendManaAsThough rule && Colors.OfName(rule.Spent) is { } heldSpent
                    // "You may spend blue mana as though it were mana of any color to activate those abilities" (Grell Philosopher).
                    && (rule.For is null or { Count: 0 } || activating is not null && rule.For.Any(x => x is { Verb: "Activate", What: ObjectSelector { Filter: var filter } }
                        && Filters.Matches(State, (filter ?? new ObjectFilter()) with { Zone = null }, activating, player, held.Target))))
                    foreach (var asThough in rule.AsThough == "Color" ? Colors.All : Colors.OfName(rule.AsThough) is { } one ? [one] : [])
                        yield return (heldSpent, asThough);
    }

    /// <summary>
    /// Whether <paramref name="player"/> may spend mana as though it were mana of any color on <paramref name="spell"/>
    /// (or on an ability's cost, with no spell): null when not, true when the mana may be of any type ("players may
    /// spend mana as though it were mana of any color", "… to cast planeswalker spells", "you can spend mana of any type
    /// to cast creature spells").
    /// </summary>
    bool? SpendsAsAny(PlayerId player, GameObject spell, GameObject activating = null)
    {
        bool? found = null;
        foreach (var source in State.Battlefield.Concat(State.Emblems))
        {
            if (source.Card.Abilities.Count == 0 || source.FaceDown)
                continue;
            foreach (var ability in Characteristics.AbilitiesOf(State, source).OfType<StaticAbility>())
            {
                if (ability.Effect is not SpendManaAsThough rule || rule.Spent is not (null or "AnyType") || !SpendRuleRead(rule))
                    continue;
                var ctx = new EffectContext(this, source.Controller, source.Id, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance));
                if (ability.While is { } condition && Conditions.Evaluate(condition, ctx) != true)
                    continue;
                if (!Resolver.Players(rule.Player ?? new PlayerSelector(PlayerKind.You), ctx).Contains(player))
                    continue;
                // A spell the rule names, or an ability of a permanent it names ("to activate abilities of creatures you control").
                // A spell is judged as cast and, for "those spells" among cards exiled with it, as the card where it is now.
                if (rule.For is { Count: > 0 } purposes && !SpendPurposeFits(purposes, spell, activating, source.Controller, source.Id))
                    continue;
                var anyType = rule.Spent == "AnyType" || rule.AsThough == "Type";
                found = found == true || anyType;
            }
        }
        foreach (var held in State.Temporary.Where(t => t.Standing && t.ActiveIn(State) && t.WhileController == player && t.Abilities is { Count: > 0 }))
            foreach (var ability in held.Abilities.OfType<StaticAbility>())
                if (ability.Effect is SpendManaAsThough rule && rule.Spent is null or "AnyType" && SpendRuleRead(rule))
                {
                    // "You may spend mana as though it were mana of any color to cast spells this way" (Xanathar): only for the spells it names.
                    if (rule.For is { Count: > 0 } purposes && (spell is null || !SpendPurposeFits(purposes, spell, activating, player, held.Target)))
                        continue;
                    var anyType = rule.Spent == "AnyType" || rule.AsThough == "Type";
                    found = found == true || anyType;
                }
        return found;
    }

    /// <summary>
    /// Whether a mana-spending rule's purposes take in <paramref name="spell"/> (or the permanent whose ability is
    /// <paramref name="activating"/>). A spell is judged as cast and, for "those spells" among cards exiled with it, as the card where it is now.
    /// </summary>
    bool SpendPurposeFits(IReadOnlyList<Playable> purposes, GameObject spell, GameObject activating, PlayerId controller, ObjectId source) =>
        // "… to activate those abilities", the ones this creature has: its own abilities, those it has gained too.
        purposes.Any(x => x is { Verb: "Activate", What: Self } && activating?.Id == source)
        || purposes.Any(x => x.What is ObjectSelector { Filter: var filter } && (x.Verb == "Activate" ? activating : spell) is { } named
            && (Filters.Matches(State, (filter ?? new ObjectFilter()) with { Zone = null }, named, controller, source)
                || x.Verb == "Cast" && State.Object(named.Id) is { Zone: not Zone.Stack } where && Filters.Matches(State, (filter ?? new ObjectFilter()) with { Zone = null }, where, controller, source)));

    /// <summary>Whether a cost change an effect set up is about <paramref name="spell"/> (whose spells it changes is settled as it's set up).</summary>
    bool HeldChangeFits(CostChange change, GameObject spell) =>
        change.Modification.Spells is ObjectSelector { Filter: var named }
        && (named is null || Filters.Matches(State, named with { Zone = null }, spell with { Zone = Zone.Stack, Controller = change.Player }, change.Controller, change.Source));

    /// <summary>
    /// Holds a cost change an effect makes as it resolves, for each player whose spells it names ("you cast", "your
    /// opponents cast", "they cast": settled now, since "they" means nothing later), until <paramref name="until"/>.
    /// </summary>
    public void HoldCostChange(CostModification change, int? until, EffectContext ctx)
    {
        if (change.Spells is not ObjectSelector spells)
            return;
        // "Costs {1} less for each counter removed this way": as many as were removed now.
        if (change.PerEach is CountOf { Of: ObjectSelector { Filter.Qualifiers: { } removing } } removals && removing.Any(q => q.Quality == "RemovedThisWay"))
            change = change with { PerEach = new Fixed(Quantities.Evaluate(removals, ctx) ?? 0) };
        var filter = spells.Filter ?? new ObjectFilter();
        var whose = filter.With?.OfType<CastBy>().FirstOrDefault()?.Player ?? filter.Controller?.Player;
        var players = whose is null ? State.Players.Select(x => x.Id).ToList() : Resolver.Players(whose, ctx).ToList();
        // (Who casts it is settled here; where from is asked of each spell.)
        var with = filter.With?.Where(x => x is not CastBy { From: null }).ToList();
        var kept = filter with { With = with is { Count: > 0 } ? with : null, Controller = null };
        var next = filter.Qualifiers?.Any(q => q is { Vocabulary: "SpellOrdinal", Quality: "Next" }) == true;
        foreach (var player in players)
            Emit(new CostChangeCreated(new CostChange(player, change with { Spells = spells with { Filter = kept } }, ctx.Source, ctx.Controller, ctx.X, until, next)));
    }

    /// <summary>The cost changes an ability states, each with the condition it's under and the variable it defines ("where X is …").</summary>
    public static IEnumerable<(CostModification Modification, Condition Condition, LetVariable Variable)> CostModifications(Ability ability)
    {
        var (effect, condition) = CardDefinition.Unwrap(ability) switch
        {
            StaticAbility statics => (statics.Effect, statics.While),
            SpellAbility spell => (spell.Effect, null),
            EffectLine line => (line.Effect, null),
            _ => ((Effect)null, (Condition)null),
        };
        return CostModifications(effect, condition);
    }

    /// <summary>The cost changes an effect states, as steps of it or under a condition or a variable.</summary>
    public static IEnumerable<(CostModification Modification, Condition Condition, LetVariable Variable)> CostModifications(Effect effect, Condition condition = null)
    {
        return Walk(effect, condition, null);

        static IEnumerable<(CostModification, Condition, LetVariable)> Walk(Effect effect, Condition condition, LetVariable variable) =>
            effect switch
            {
                CostModification modification => [(modification, condition, variable)],
                Conditional { Else: null } conditional => Walk(conditional.Then, condition is null ? conditional.If : new And([condition, conditional.If]), variable),
                // "During turns other than yours, spells you cast cost {1} less to cast."
                Lasting { Effect: var timed, Duration: DuringPhase { Phase: var phase } } => Walk(timed, condition is null ? new ItsPhase(phase) : new And([condition, new ItsPhase(phase)]), variable),
                LetVariable let => Walk(let.Effect, condition, let),
                Sequence sequence => sequence.Steps.SelectMany(x => Walk(x, condition, variable)),
                _ => [],
            };
    }

    /// <summary>How each payment of an additional cost paid "any number of times" is recorded among what a spell was cast with.</summary>
    public const string TimesPaidPrefix = "AdditionalCost#";

    /// <summary>The cast option a modal spell records the number of times a mode was chosen for it under ("ModesChosen#2").</summary>
    public const string ModesChosenPrefix = "ModesChosen#";

    /// <summary>Plans one additional cost: mana joins the spell's cost; other costs become actions done as it's cast. False when it can't be paid.</summary>
    bool PlanAdditional(Cost cost, PlayerId player, ObjectId spell, int x, ref ManaCost mana, List<Effect> actions, ImmutableHashSet<string>.Builder options)
    {
        switch (KeywordAbilities.CostOf(cost))
        {
            // "You may pay eight {e} rather than pay the mana cost" (Nissa, Worldsoul Speaker): it was read as no mana, and cost nothing.
            case PayMana { Symbols.Count: > 0 } energies when energies.Symbols.All(IsEnergy):
                actions.Add(new PayCost(energies));
                return true;
            case PayMana symbols:
                mana = mana.Plus(ManaCost.Parse(string.Concat(symbols.Symbols)).WithX(x));
                return true;
            case PayLife life:
                actions.Add(new PayCost(life));
                return true;
            // "By paying an amount of {e} equal to its mana value".
            case PayEnergy energy:
                actions.Add(new PayCost(energy));
                return true;
            case CompoundCost compound:
                foreach (var part in compound.Parts)
                    if (!PlanAdditional(part, player, spell, x, ref mana, actions, options))
                        return false;
                return true;
            case CostChoice choice:
                return PlanChoice(choice.Options, player, spell, x, ref mana, actions, options);
            case ActionCost { Action: ChoiceOf choice }:
                return PlanChoice(choice.Options.Select(o => (Cost)new ActionCost(o)).ToList(), player, spell, x, ref mana, actions, options);
            // "As an additional cost to cast this spell, you may pay {1}{g} any number of times": as many times as the player
            // pays and can afford, each recorded ("AdditionalCost#n") for "for each additional {1}{g} you paid".
            case ActionCost { Action: Optional { Effect: PayCost { Times: Special { Kind: "AnyNumber" }, Cost: var eachTime } } } when KeywordAbilities.CostOf(eachTime) is PayMana perTime:
            {
                var per = ManaCost.Parse(string.Concat(perTime.Symbols)).WithX(x);
                var times = 0;
                while (times < 20 && ManaPayment.CanPay(State, player, mana.Plus(per))
                    && Decide(new YesNo(player, times == 0 ? $"Pay {per} as an additional cost?" : $"Pay {per} again?")).Yes)
                {
                    mana = mana.Plus(per);
                    options.Add($"{TimesPaidPrefix}{++times}");
                }
                if (times > 0)
                    options.Add("AdditionalCost");
                return true;
            }
            case ActionCost { Action: Optional { Effect: RemoveCounters { Counters: { Kind: { } removedKind, Count: Special { Kind: "AnyNumber" } } } } } when State.Object(spell) is { } casting:
            {
                var each = ExilableForCost(casting, player);
                var need = FewestForCost(casting, player, mana, each, false);
                if (need < 0)
                    return false;
                var removing = each.Count == 0 ? 0
                    : Math.Clamp(Decide(new ChooseNumber(player, $"Remove how many {removedKind} counters to reduce the cost ({need} needed)?", need, each.Count, spell)).Number, need, each.Count);
                _exiledForCost = removing;
                var having = each.GroupBy(x => x).Select(x => (Id: x.Key, Count: x.Count())).ToList();
                var (left, others) = (removing, each.Count);
                foreach (var (id, have) in having)
                {
                    others -= have;
                    var (least, most) = (Math.Max(0, left - others), Math.Min(have, left));
                    var taken = least >= most ? most
                        : Math.Clamp(Decide(new ChooseNumber(player, $"Remove how many {removedKind} counters from {State.Object(id).Card.Name}?", least, most, id)).Number, least, most);
                    left -= taken;
                    if (taken > 0)
                        actions.Add(new RemoveCounters(new PinnedTargets([TargetRef.Of(id)]), new CounterSpec(removedKind, new Fixed(taken))));
                }
                if (removing > 0)
                    options.Add("AdditionalCost");
                return true;
            }
            case ActionCost { Action: Optional { Effect: Exile { Objects: ObjectSelector { Count: Special { Kind: "AnyNumber" } } } or Sacrifice { Objects: ObjectSelector { Count: Special { Kind: "AnyNumber" } } }
                or Tap { Objects: ObjectSelector { Count: Special { Kind: "AnyNumber" } } } } } when State.Object(spell) is { } casting && ReducesPerExiled(casting.Card):
            {
                var exilable = ExilableForCost(casting, player);
                var sacrificing = GivesUpAnyNumber(KeywordAbilities.CostOf(cost));
                var tapping = KeywordAbilities.CostOf(cost) is ActionCost { Action: Optional { Effect: MTGRulesIR.Model.Tap } };
                // The fewest that leave the spell payable with the X chosen, and up to all of them.
                var need = FewestForCost(casting, player, mana, exilable, sacrificing);
                if (need < 0)
                    return false;
                var chosen = ImmutableList<TargetRef>.Empty;
                if (exilable.Count > 0)
                {
                    var candidates = exilable.Select(TargetRef.Of).ToImmutableList();
                    var picked = Decide(new ChooseTargets(player, $"{(tapping ? "Tap permanents" : sacrificing ? "Sacrifice permanents" : "Exile cards")} to reduce the cost ({need} needed)", candidates, need, exilable.Count, spell)).Targets ?? [];
                    chosen = picked.Where(candidates.Contains).Distinct().Take(exilable.Count).ToImmutableList();
                    if (chosen.Count < need)
                        chosen = chosen.AddRange(candidates.Where(x => !chosen.Contains(x)).Take(need - chosen.Count));
                }
                _exiledForCost = chosen.Count;
                if (sacrificing)
                {
                    _heldForCost = chosen.Select(x => x.Object.Value).ToImmutableHashSet();
                    // Those chosen would have made the mana for the rest: the fewest that do for it instead.
                    if (!ManaPayment.CanPay(State, player, CostToCast(casting, player, mana, null), HasConvoke(casting, casting.Card, player), SpellPurpose(casting)))
                    {
                        chosen = exilable.Take(need).Select(TargetRef.Of).ToImmutableList();
                        _exiledForCost = need;
                        _heldForCost = exilable.Take(need).ToImmutableHashSet();
                    }
                }
                _exiledForCostCards = chosen;
                if (chosen.Count > 0)
                {
                    options.Add("AdditionalCost");
                    actions.Add(tapping ? new Tap(new Reference(ExiledForCostBinding, "the chosen permanents")) : sacrificing ? new Sacrifice(new PlayerSelector(PlayerKind.You), new Reference(ExiledForCostBinding, "the chosen permanents")) : new Exile(new Reference(ExiledForCostBinding, "the chosen cards")));
                }
                return true;
            }
            case ActionCost { Action: Optional optional }:
            {
                var inner = PaidIn(optional);
                if (!AdditionalPayable(inner, player, spell, x) || !AffordsOnTop(inner, mana, player, spell) || State.Object(spell) is { } asked
                    && !(PaidForTargets(asked.Card, player, spell, x, options, "AdditionalCost")
                        ?? (optional.Effect is KeywordAction { Actions: [{ Keyword: "CollectEvidence" }] } && ManaIn(inner).IsFree && AdditionalManaOf(asked.Card).IsFree && NeededForMana(asked, player, mana, options)
                            || Decide(new YesNo(player, $"Pay the additional cost: {Interpreter.Said(optional, optional.Effect)}?")).Yes)))
                    return true;
                options.Add("AdditionalCost");
                // "If you revealed a dragon card as you cast this spell": the optional reveal that was.
                if (optional.Effect is Reveal)
                    options.Add("RevealedCard");
                // "If evidence was collected": the optional cost that was.
                if (optional.Effect is KeywordAction { Actions: [{ Keyword: "CollectEvidence" }] })
                    options.Add("EvidenceCollected");
                // "You may waterbend {4}": paid, the caster waterbends (CastFace).
                if (optional.Effect is KeywordAction { Actions: [{ Keyword: "Waterbend" }] })
                    options.Add(WaterbentOption);
                return PlanAdditional(inner, player, spell, x, ref mana, actions, options);
            }
            case ActionCost { Action: PayCost pay }:
                return PlanAdditional(pay.Cost, player, spell, x, ref mana, actions, options);
            // "Collect evidence X, where X is the total mana value of the permanents this spell targets": settled once they're chosen.
            case ActionCost { Action: var targetsEvidence } when EvidenceOfTargets(targetsEvidence):
                options.Add(EvidenceOfTargetsOption);
                return true;
            case ActionCost action:
                if (!AdditionalPayable(cost, player, spell, x))
                    return false;
                actions.Add(action.Action);
                options.Add("AdditionalCost");
                return true;
            default:
                Skip(cost, "additional cost kind");
                return true;
        }
    }

    /// <summary>A squad cost paid <paramref name="times"/> times over, to judge whether that many payments can be made together; null for a cost not counted that way.</summary>
    /// <summary>Whether a squad cost that isn't only mana is one the engine can pay any number of times (mana, discards, exiles of a fixed count).</summary>
    public static bool SquadCostCounted(Cost cost) => SquadTimes(cost, 1) is not null;

    static Cost SquadTimes(Cost cost, int times) =>
        cost switch
        {
            MTGRulesIR.Model.PayMana mana => new MTGRulesIR.Model.PayMana([.. Enumerable.Repeat(mana.Symbols, times).SelectMany(x => x)]),
            CompoundCost compound => compound.Parts.Select(part => SquadTimes(part, times)).ToList() is var parts && parts.All(x => x is not null) ? new CompoundCost(parts) : null,
            ActionCost { Action: Discard { Count: Fixed { Value: var discards } } discard } => new ActionCost(discard with { Count = new Fixed(discards * times) }),
            ActionCost { Action: Exile { Objects: ObjectSelector { Count: Fixed { Value: var exiles } } chosen } exile } => new ActionCost(exile with { Objects = chosen with { Count = new Fixed(exiles * times) } }),
            _ => null,
        };

    bool PlanChoice(IReadOnlyList<Cost> choices, PlayerId player, ObjectId spell, int x, ref ManaCost mana, List<Effect> actions, ImmutableHashSet<string>.Builder options)
    {
        // (A choice of mana is one only where it can be paid with what the spell costs already.)
        var due = mana;
        var payable = choices.Where(c => AdditionalPayable(c, player, spell, x) && AffordsOnTop(c, due, player, spell)).ToList();
        if (payable.Count == 0)
            return false;
        // An action as a cost is named by its action ("Discard a card", "Sacrifice a permanent"), not its kind.
        var pick = payable.Count == 1 ? 0 : Decide(new ChooseOne(player, "Choose an additional cost", payable.Select(c => KeywordAbilities.CostOf(c) is MTGRulesIR.Model.PayMana or PayLife or CompoundCost or ActionCost { Action: PayCost } ? InWords(c) : Interpreter.Describe(c is ActionCost { Action: { } act } ? act : c)).ToImmutableList())).Index;
        return PlanAdditional(payable[Math.Clamp(pick, 0, payable.Count - 1)], player, spell, x, ref mana, actions, options);
    }

    /// <summary>Whether an additional cost can be paid now: enough to sacrifice, discard, exile, reveal or tap, enough life.</summary>
    /// <summary>
    /// Whether a keyword's cost for casting <paramref name="obj"/> from where it is can be paid: a mana cost as the spell
    /// would cost with what changes it ("spells you cast from your graveyard cost {1} less"), with the mana that may be
    /// spent on it; so is one of no mana, or of mana beside something else, that others make cost more ("flashback—sacrifice a
    /// creature" under Sphere of Resistance: {1} and the creature).
    /// </summary>
    bool KeywordCastPayable(Cost cost, GameObject obj, PlayerId player) =>
        BesidesManaPayable(cost, player, obj.Id)
        && ManaPayment.CanPay(State, player, CostToCast(obj, player, ManaIn(KeywordAbilities.CostOf(cost)).Plus(RequiredAdditionalMana(obj, player)), null), HasConvoke(obj, obj.Card, player), SpellPurpose(obj))
        && PayableForATarget(obj, player, ManaIn(KeywordAbilities.CostOf(cost)).Plus(RequiredAdditionalMana(obj, player)), SpellPurpose(obj));

    /// <summary>
    /// The parts of a keyword's cost other than mana ("escape—{3}{g}, exile four other cards"): the mana is judged with what the spell
    /// costs less or more (KeywordCastPayable), which AdditionalPayable doesn't know of (Green Goblin's "cost {2} less").
    /// </summary>
    bool BesidesManaPayable(Cost cost, PlayerId player, ObjectId spell) =>
        KeywordAbilities.CostOf(cost) switch
        {
            MTGRulesIR.Model.PayMana => true,
            CompoundCost compound => compound.Parts.All(p => BesidesManaPayable(p, player, spell)),
            _ => AdditionalPayable(cost, player, spell, 0),
        };

    bool AdditionalPayable(Cost cost, PlayerId player, ObjectId spell, int x)
    {
        var ctx = new EffectContext(this, player, spell, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance), x);
        switch (KeywordAbilities.CostOf(cost))
        {
            // "Unless you pay {e}{e}": energy, however much mana there is.
            case PayMana { Symbols: { Count: > 0 } energies } when energies.All(e => e.Equals("{e}", StringComparison.OrdinalIgnoreCase)):
                return State.Player(player).Energy >= energies.Count;
            case PayMana symbols:
                // (Waterbend {5}: what is tapped to help pays for it as part of this spell.)
                return ManaPayment.CanPay(State, player, ManaCost.Parse(string.Concat(symbols.Symbols)), purpose: Waterbends(cost) && State.Object(spell) is { } bent ? new ManaPayment.Purpose(Spell: PaidAs(bent, [WaterbentOption])) : null);
            // Paying 0 life is always possible ("3 life more for each target", with none chosen).
            case PayLife life:
                return Quantities.Evaluate(life.Amount, ctx) is var due && (due ?? 0) <= 0 || State.Player(player).Life >= (due ?? 0) && !CantPayLifeAsCost(player);
            case CompoundCost compound:
                // ("Discard an Island card and another card": two cards, not one for both.)
                return compound.Parts.All(p => AdditionalPayable(p, player, spell, x))
                    && (compound.Parts.Select(p => (p as ActionCost)?.Action as MTGRulesIR.Model.Discard).Where(d => d is { Count: Fixed }).ToList() is not { Count: > 1 } discards
                        || Assignable(discards.SelectMany(d => Enumerable.Repeat((IReadOnlyList<ObjectId>)State.Player(player).Hand.Where(h => h != spell
                            && (d.Filter is null || State.Object(h) is { } card && Resolver.PoolMatches(d.Filter, card, ctx))).ToList(), ((Fixed)d.Count).Value)).ToList(), new HashSet<ObjectId>()));
            // "Pay x {e}": that much energy (none when x is 0).
            case PayEnergy energy:
                return State.Player(player).Energy >= Math.Max(0, Quantities.Evaluate(energy.Amount, ctx) ?? 0);
            case CostChoice choice:
                return choice.Options.Any(p => AdditionalPayable(p, player, spell, x));
            // Up to one target of each kind: none chosen, nothing to collect.
            case ActionCost { Action: var evidence } when EvidenceOfTargets(evidence):
                return true;
            // "Flashback—{1}{u}, pay 3 life": the life as a cost, payable only with that much life.
            case ActionCost { Action: PayCost { Cost: var wrapped } }:
                return AdditionalPayable(wrapped, player, spell, x);
            case ActionCost { Action: var action }:
                return ActionPayable(action, player, spell, x);
            default:
                return false;
        }
    }

    /// <summary>The action costs the engine can pay: what <see cref="ActionPayable"/> knows how to judge.</summary>
    public static readonly ImmutableHashSet<Type> PayableActions =
    [
        typeof(Optional), typeof(PayCost), typeof(ChoiceOf), typeof(Sequence), typeof(Sacrifice), typeof(Discard), typeof(Exile), typeof(Reveal), typeof(Tap), typeof(Attach),
        typeof(Untap), typeof(ChangeZone), typeof(PutCounters), typeof(RemoveCounters), typeof(Mill), typeof(ChooseEffect), typeof(CollectEvidence), typeof(ExileFromGraveyardTotaling), typeof(Exert), typeof(GainLife),
        typeof(AddMana), typeof(FlipCoin), typeof(RollDice), typeof(Draw), typeof(CreateTokens),
    ];

    /// <summary>
    /// Whether <see cref="ActionPayable"/> has a case for this shape of action, so it can be paid when the resources are
    /// there; an action of any other shape is never paid, and the report blocks it as a cost.
    /// </summary>
    const string GranterBinding = CardDefinition.GranterBinding;

    public static bool PayableShape(Effect action) =>
        action switch
        {
            Optional or ChooseEffect or GainLife or MTGRulesIR.Model.Discard or Mill or CollectEvidence or AddMana or FlipCoin or RollDice or MTGRulesIR.Model.Draw or CreateTokens => true,
            PayCost pay => KeywordAbilities.CostOf(pay.Cost) is not ActionCost { Action: var inner } || PayableShape(inner),
            ChoiceOf choice => choice.Options.All(PayableShape),
            Sequence sequence => sequence.Steps.All(PayableShape),
            Attach { To: null } => true,
            Sacrifice { Objects: ObjectSelector or Self } => true,
            // A given ability's "sacrifice {this}", "remove a counter from {this}", "tap {this}": the permanent giving it (Game.NamedObject).
            Sacrifice { Objects: Reference { Binding: GranterBinding } } or RemoveCounters { Objects: Reference { Binding: GranterBinding } } or Tap { Objects: Reference { Binding: GranterBinding } } => true,
            Sacrifice { Objects: Union { Conjunction: Connective.And, Members: var parts } } => parts.All(x => x is Self or ObjectSelector),
            Sacrifice { Objects: Union { Conjunction: Connective.Or, Members: var kinds } } => kinds.All(x => x is ObjectSelector { Quantifier: Quantifier.Any }),
            Exile { Objects: ObjectSelector or Reference or Self } or ChangeZone { Objects: ObjectSelector or Reference or Self } => true,
            Exile { Objects: Union { Conjunction: Connective.And, Members: var parts } } => parts.All(x => x is Self or ObjectSelector { Quantifier: not Quantifier.Any }),
            Reveal { What: ObjectSelector or Self } => true,
            Tap { Objects: ObjectSelector or Self } or Untap { Objects: ObjectSelector or Self } => true,
            PutCounters { Objects: null or Self or ObjectSelector or PlayerSelector } => true,
            RemoveCounters { Objects: null or Self or ObjectSelector } => true,
            // "Remove a time counter from a permanent you control or suspended card you own".
            RemoveCounters { Objects: Union { Conjunction: Connective.Or, Members: var anyOf } } => anyOf.All(x => x is ObjectSelector { Quantifier: Quantifier.Any }),
            Exert { Objects: null or Self } => true,
            KeywordAction { Actions: [{ Keyword: "Behold" }], Objects: ObjectSelector } => true,
            KeywordAction { Actions: [{ Keyword: "Blight" or "CollectEvidence" }] } => true,
            // "Cumulative upkeep—gain control of a land you don't control."
            GainControl { Objects: ObjectSelector { Quantifier: Quantifier.Any or Quantifier.Count }, Duration: null } => true,
            _ => false,
        };

    /// <summary>
    /// Whether each slot can have an object of its own: slot i takes one of <paramref name="slots"/>[i], none taken twice
    /// and none in <paramref name="used"/> ("sacrifice a creature and a swamp" with one swamp creature is one or the other).
    /// </summary>
    internal static bool Assignable(IReadOnlyList<IReadOnlyList<ObjectId>> slots, ISet<ObjectId> used)
    {
        // A bipartite matching, each slot moving another off a candidate where that one has somewhere else to go: trying the
        // slots' choices one after another took a minute to find that twelve blood tokens don't pay for thirteen.
        var taken = new Dictionary<ObjectId, int>();
        bool Place(int slot, HashSet<ObjectId> tried)
        {
            foreach (var candidate in slots[slot])
                if (!used.Contains(candidate) && tried.Add(candidate) && (!taken.TryGetValue(candidate, out var holder) || Place(holder, tried)))
                {
                    taken[candidate] = slot;
                    return true;
                }
            return false;
        }
        for (var slot = 0; slot < slots.Count; slot++)
            if (!Place(slot, []))
                return false;
        return true;
    }

    /// <summary>Whether <paramref name="player"/> can do <paramref name="action"/> as a cost now: enough to sacrifice, discard, exile, reveal, tap, return, mill, or counters to remove.</summary>
    /// <param name="activating">Whether it is for an ability of <paramref name="source"/>, which in a graveyard is a card there like the others ("exile three artifact cards from your graveyard", Salvage Titan), not a spell being cast.</param>
    public bool ActionPayable(Effect action, PlayerId player, ObjectId? source, int x, bool activating = false)
    {
        var spell = source ?? default;
        var ctx = new EffectContext(this, player, source, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance), x) { Acting = player };
        int Count(Quantity quantity) => quantity is Special { Kind: "AnyNumber" } ? 0 : Quantities.Evaluate(quantity, ctx) ?? 1;
        int Matching(ObjectSelector objects, Func<GameObject, bool> also = null) =>
            Resolver.Candidates(objects.Filter, ctx).Count(o => (o.Id != spell || o.Zone == Zone.Battlefield || activating && o.Zone == Zone.Graveyard) && HeldBy(source, objects, o) && Filters.Matches(State, objects.Filter, o, player, source, objects.Other ? source : null, ctx: ctx) && (also?.Invoke(o) ?? true));
        // "Sacrifice all permanents you control": paid with however many there are, none too.
        int Wanted(ObjectSelector objects) =>
            objects.Count is Special { Kind: "AnyNumber" or "All" } ? 0 : objects.Quantifier == Quantifier.Count ? Count(objects.Count) : 1;
        var self = source is { } id ? State.Object(id) : null;
        // Each part of "… and …" with objects of its own: "this" once, a selector as many times as it asks for.
        bool Parts(Union union, Func<GameObject, bool> also)
        {
            List<IReadOnlyList<ObjectId>> slots = [];
            foreach (var part in union.Members)
                switch (part)
                {
                    case Self:
                        if (self is null || also is not null && !also(self))
                            return false;
                        slots.Add([self.Id]);
                        break;
                    case ObjectSelector objects:
                    {
                        var candidates = Resolver.Candidates(objects.Filter, ctx).Where(o => (o.Id != spell || o.Zone == Zone.Battlefield)
                            && Filters.Matches(State, objects.Filter, o, player, source, objects.Other ? source : null, ctx: ctx) && (also?.Invoke(o) ?? true)).Select(o => o.Id).ToList();
                        for (var i = 0; i < Wanted(objects); i++)
                            slots.Add(candidates);
                        break;
                    }
                    default:
                        return false;
                }
            return Assignable(slots, new HashSet<ObjectId>());
        }

        switch (action)
        {
                    // "Put two cards from a single graveyard on the bottom of their owner's library": enough in one graveyard. With
                    // two age counters, done twice (Interpreter.Times): each time from one graveyard, not necessarily the same one.
                    case ChangeZone or Exile or Sequence when OneOwner(action is Sequence { Steps: [var once, ..] } ? once : action) is { } objects
                        && (action is not Sequence repeated || repeated.Steps.All(s => ReferenceEquals(s, repeated.Steps[0]))):
                    {
                        var owners = Resolver.Candidates(objects.Filter, ctx).Where(o => o.Id != spell && Filters.Matches(State, objects.Filter, o, player, source, objects.Other ? source : null, ctx: ctx)).GroupBy(o => o.Owner);
                        var each = Math.Max(1, Wanted(objects));
                        return owners.Sum(x => x.Count() / each) >= (action is Sequence times ? times.Steps.Count : 1);
                    }
                    case Optional:
                        return true;
                    // "Rather than pay this spell's mana cost, you may have an opponent gain 3 life": there is someone to gain it.
                    case GainLife gain:
                        return Resolver.Players(State, gain.Player, player, source).Count > 0;
                    // "Unattach {this}": something is attached to pay with.
                    case Attach { To: null }:
                        return self is not null && (self.AttachedTo is not null || State.Battlefield.Any(x => x.AttachedTo == self.Id && x.Card.IsEquipment));
                    case PayCost pay:
                        return AdditionalPayable(pay.Cost, player, spell, x);
                    case ChoiceOf choice:
                        return choice.Options.Any(o => ActionPayable(o, player, source, x));
                    case Sequence sequence:
                        return sequence.Steps.All(s => ActionPayable(s, player, source, x));
                    // "Sacrifice three artifact tokens with different names" (Transmutation Font): two Foods count once.
                    case Sacrifice { Objects: ObjectSelector { Filter: { With: { } unlike } differing } objects } when unlike.Any(x => x is Distinct):
                        return Filters.DistinctBy(State.Battlefield.Where(o => o.Controller == player && Filters.Matches(State, Filters.AlikeToo(differing), o, player, source, objects.Other ? source : null, ctx: ctx) && !CantSacrificeAsCost(player, o)),
                            differing, State, o => o).Count() >= Wanted(objects);
                    case Sacrifice { Objects: ObjectSelector objects }:
                        return Matching(objects, o => o.Controller == player && o.Zone == Zone.Battlefield && !CantSacrificeAsCost(player, o)) >= Wanted(objects);
                    // "Sacrifice a creature and a swamp", "sacrifice this creature and a creature named spitting drake": a permanent of the payer's for each part, none for two.
                    case Sacrifice { Objects: Union { Conjunction: Connective.And } parts }:
                        return Parts(parts, o => o.Controller == player && o.Zone == Zone.Battlefield && !CantSacrificeAsCost(player, o));
                    // "Sacrifice a plains or a white permanent": something that is either.
                    case Sacrifice { Objects: Union { Conjunction: Connective.Or, Members: var kinds } }:
                        return kinds.OfType<ObjectSelector>().Any(kind => Matching(kind, o => o.Controller == player && o.Zone == Zone.Battlefield && !CantSacrificeAsCost(player, o)) >= 1);
                    // "Exile two cards from your graveyard and this creature".
                    case Exile { Objects: Union { Conjunction: Connective.And } parts }:
                        return Parts(parts, null);
                    // "Cumulative upkeep—add {r}", "—flip a coin", "—draw a card": things a player can always do (drawing from an
                    // empty library too, losing the game for it). "Cumulative upkeep—have an opponent create a 1/1 red survivor
                    // creature token": tokens can always be made.
                    case AddMana or FlipCoin or RollDice or MTGRulesIR.Model.Draw or CreateTokens:
                        return true;
                    // "Ward—get five poison counters": a player to get them.
                    case PutCounters { Objects: PlayerSelector getting }:
                        return Resolver.Players(getting, ctx).Count > 0;
                    // "Discard two nonland cards with the same name": that many that have it in common.
                    case Discard { Filter.With: { } sharing } discard when sharing.OfType<ShareAspect>().FirstOrDefault() is { } share:
                        return Conditions.MostSharing(State.Player(player).Hand.Where(h => h != spell).Select(State.Object)
                            .Where(card => card is not null && Resolver.PoolMatches(discard.Filter, card, ctx)), share.Aspect, State) >= Count(discard.Count);
                    case Discard discard:
                        return State.Player(player).Hand.Count(h => h != spell && (discard.Filter is null || State.Object(h) is { } card && Resolver.PoolMatches(discard.Filter, card, ctx)))
                            >= (discard.Count is Special { Kind: "All" } ? 0 : Count(discard.Count));
                    // "Exile the two that share a card type" (craft): that many that have it in common.
                    case Exile { Objects: ObjectSelector { Filter.With: { } together } objects } when together.OfType<ShareAspect>().FirstOrDefault(x => x.Aspect == "CardType") is { } inCommon:
                        return Conditions.MostSharing(Resolver.Candidates(objects.Filter, ctx)
                            .Where(o => Filters.Matches(State, objects.Filter, o, player, source, objects.Other ? source : null, ctx: ctx)), inCommon.Aspect, State) >= Wanted(objects);
                    case Exile { Objects: ObjectSelector objects } when AtLeastInAll(objects) is { } atLeast:
                        return CardsWorth(objects, ctx) is { Count: > 0 } worth && Worth(atLeast, worth) >= Quantities.Evaluate(atLeast.Value, ctx);
                    case Exile { Objects: ObjectSelector objects }:
                        return Matching(objects) >= Wanted(objects);
                    // "Reveal two cards from your hand that share a color": that many that have it in common.
                    case Reveal { What: ObjectSelector { Filter.With: { } showing } objects } when showing.OfType<ShareAspect>().FirstOrDefault() is { } shown:
                        return Conditions.MostSharing(Resolver.Candidates(objects.Filter, ctx)
                            .Where(o => o.Id != spell && Filters.Matches(State, objects.Filter, o, player, source, objects.Other ? source : null, ctx: ctx)), shown.Aspect, State) >= Wanted(objects);
                    case Reveal { What: ObjectSelector objects }:
                        return Matching(objects) >= Wanted(objects);
                    // "Tap two untapped creatures you control that share a creature type": that many that have it in common.
                    case Tap { Objects: ObjectSelector { Filter.With: { } alike } objects } when alike.OfType<ShareAspect>().FirstOrDefault() is { } common:
                        return Conditions.MostSharing(Resolver.Candidates(objects.Filter, ctx).Where(o => o.Zone == Zone.Battlefield && !o.Tapped
                            && Filters.Matches(State, objects.Filter, o, player, source, objects.Other ? source : null, ctx: ctx)), common.Aspect, State) >= Wanted(objects);
                    case Tap { Objects: ObjectSelector objects } when AtLeastInAll(objects) is { } atLeast:
                        return Worth(atLeast, CardsWorth(objects, ctx)) >= Quantities.Evaluate(atLeast.Value, ctx);
                    case Tap { Objects: ObjectSelector objects }:
                        return Matching(objects, o => !o.Tapped) >= Wanted(objects);
                    case ChangeZone { Objects: Self }:
                        return self is { Zone: Zone.Battlefield };
                    case ChangeZone { Objects: ObjectSelector objects }:
                        return Matching(objects) >= Wanted(objects);
                    case PutCounters { Objects: ObjectSelector objects }:
                        return Matching(objects) >= 1;
                    // "Choose a creature you control or a warped creature card you own in exile": one there to choose.
                    case ChooseEffect { From: [Union { Members: var pools } either] } when pools.All(x => x is ObjectSelector):
                        return Resolver.Objects(either, ctx).Count > 0;
                    case ChooseEffect:
                        return true;
                    // Behold a dragon: choose a dragon you control or reveal a dragon card from your hand.
                    case KeywordAction { Actions: [{ Keyword: "Behold" }], Objects: ObjectSelector beheld }:
                        return KeywordActions.BeholdTypes(beheld, ctx) is { } types ? types.Count > 0 : KeywordActions.Beholdable(beheld, ctx).Count >= KeywordActions.BeholdCount(beheld, ctx);
                    // "… and exile it": what the step before chose.
                    case Exile { Objects: Reference } or ChangeZone { Objects: Reference }:
                        return true;
                    case CollectEvidence evidence:
                        return EvidenceTotal(evidence, EvidenceCards(evidence, player, spell, ctx)) >= evidence.Total;
                    case ExileFromGraveyardTotaling totaling:
                    {
                        var asEvidence = new CollectEvidence(totaling.Total, totaling.Filter, totaling.Measure);
                        return EvidenceTotal(asEvidence, EvidenceCards(asEvidence, player, spell, ctx)) >= totaling.Total;
                    }
                    // "You may blight 1": a creature of the payer's to put the counter on.
                    case KeywordAction { Actions: [{ Keyword: "Blight" }] }:
                        return State.Battlefield.Any(x => x.Controller == player && Characteristics.Of(State, x).IsCreature);
                    case KeywordAction { Actions: [{ Keyword: "CollectEvidence", Amount: Fixed { Value: var needed } }] }:
                        return State.Player(player).Graveyard.Where(id => id != spell).Sum(id => State.Object(id)?.ManaValue ?? 0) >= needed;
                    case Sacrifice { Objects: Self }:
                        return self is { Zone: Zone.Battlefield };
                    case Exert { Objects: null or Self }:
                        return self is { Zone: Zone.Battlefield };
                    case Tap { Objects: Self }:
                        return self is { Zone: Zone.Battlefield, Tapped: false };
                    case Untap { Objects: Self }:
                        return self is { Zone: Zone.Battlefield, Tapped: true };
                    case Untap { Objects: ObjectSelector objects }:
                        return Matching(objects, o => o.Tapped) >= Wanted(objects);
                    case Exile { Objects: Self } or ChangeZone { Objects: Self } or Reveal { What: Self }:
                        return self is not null;
                    case Mill mill:
                        return State.Player(player).Library.Count >= Count(mill.Count);
                    case RemoveCounters { Objects: null or Self } remove:
                        return self is not null && (remove.Counters.Kind is { } kind ? self.CountersOf(kind) : self.CountersInAll) >= (remove.Counters.Count is Special { Kind: "All" } ? 0 : Count(remove.Counters.Count));
                    case RemoveCounters { Objects: ObjectSelector objects } remove:
                    {
                        var needed = remove.Counters.Count is Special { Kind: "All" } ? 0 : Count(remove.Counters.Count);
                        int Have(GameObject o) => remove.Counters.Kind is { } kind ? o.CountersOf(kind) : o.CountersInAll;
                        return objects.Quantifier == Quantifier.All
                            ? Resolver.Objects(objects, ctx).Select(State.Object).Where(o => o is not null).Sum(Have) >= needed
                            : Matching(objects, o => Have(o) >= needed) >= 1;
                    }
                    case RemoveCounters { Objects: Union { Conjunction: Connective.Or, Members: var anyOf } } remove:
                        return anyOf.OfType<ObjectSelector>().Any(objects => Matching(objects, o => remove.Counters.Kind is { } kind ? o.CountersOf(kind) > 0 : o.CountersInAll > 0) >= 1);
                    case PutCounters { Objects: null or Self }:
                        return self is not null;
                    // "Gain control of a land you don't control", for each age counter: that many such lands to take.
                    case GainControl { Objects: ObjectSelector objects }:
                        return Matching(objects, o => o.Zone == Zone.Battlefield) >= Wanted(objects);
                    default:
                        return false;
        }
    }

    /// <summary>The objects an action moves when they must all have one owner ("two cards from a single graveyard"); null otherwise.</summary>
    internal static ObjectSelector OneOwner(Effect action) =>
        (action switch { ChangeZone change => change.Objects, Exile exile => exile.Objects, _ => null }) is ObjectSelector { Filter.With: { } with } objects && with.Any(x => x is ShareAspect { Aspect: "Owner" }) ? objects : null;

    static string BindingOf(Effect action) =>
        action switch
        {
            Sacrifice { Objects: ObjectSelector { Binding: { } binding } } => binding,
            Exile { Objects: ObjectSelector { Binding: { } binding } } => binding,
            ChangeZone { Objects: ObjectSelector { Binding: { } binding } } => binding,
            Tap { Objects: ObjectSelector { Binding: { } binding } } => binding,
            // "Choose a creature you control or a warped creature card you own in exile": the one chosen.
            ChooseEffect { From: [Union { Members: [ObjectSelector { Binding: { } binding }, ..] }] } => binding,
            // "Choose a creature you control or reveal a creature card from your hand": the one beheld.
            KeywordAction { Actions: [{ Keyword: "Behold" }], Objects: ObjectSelector { Binding: { } binding } } => binding,
            _ => null,
        };

    /// <summary>
    /// "Target creature gets +2/+2. If this spell was kicked, that creature gets +5/+5 instead": the branch kept names
    /// as "that creature" a target only the branch dropped asks for, so it takes that target selector in its place.
    /// </summary>
    static Effect KeepTargets(Effect kept, Effect dropped)
    {
        if (kept is null || dropped is null)
            return kept;
        var targets = MTGRulesIR.Lowering.NodeWalker.Nodes(dropped).OfType<ObjectSelector>().Where(x => x is { Quantifier: Quantifier.Target, Binding: not null })
            .Concat<Selector>(MTGRulesIR.Lowering.NodeWalker.Nodes(dropped).OfType<PlayerSelector>().Where(x => x is { Kind: PlayerKind.TargetPlayer or PlayerKind.TargetOpponent, Binding: not null }))
            .GroupBy(x => x is ObjectSelector o ? o.Binding : ((PlayerSelector)x).Binding).ToDictionary(x => x.Key, x => x.First());
        var asked = TargetSlots.Of([kept]).Select(x => x.Binding).Where(x => x is not null).ToHashSet();
        var placed = new HashSet<string>();
        return (Effect)MTGRulesIR.Lowering.SelfReferenceRepair.Rewrite(kept, node =>
            node is Reference { Binding: { } binding } && targets.TryGetValue(binding, out var target) && !asked.Contains(binding) && placed.Add(binding) ? target : node);
    }

    /// <summary>An effect with its bindings renamed under <paramref name="prefix"/>, so they can't meet another effect's ("#1" in a spliced card and in the spell).</summary>
    static Effect Rebound(Effect effect, string prefix) =>
        (Effect)MTGRulesIR.Lowering.SelfReferenceRepair.Rewrite(effect, node => node switch
        {
            ObjectSelector { Binding: { } b } selector => selector with { Binding = $"{prefix}{b}" },
            PlayerSelector { Binding: { } b } player => player with { Binding = $"{prefix}{b}" },
            Reference { Binding: { } b } reference => reference with { Binding = $"{prefix}{b}" },
            _ => node,
        });

    /// <summary>Whether a condition on how its spell was cast holds with these options; null of any other, which is asked as the spell resolves.</summary>
    static bool? CastSo(Condition condition, ICollection<string> options) => condition switch
    {
        // What mana paid for the spell ("if mana from a treasure was spent to cast this spell") isn't known until it's paid for.
        // ("If this spell's additional cost was paid": the optional one, recorded as "AdditionalCost".)
        WasCastWith { Spell: Self or Reference { Text: "ThisSpell" }, Twice: false } cast when !cast.How.StartsWith("ManaFrom") => options.Contains(OptionOf(cast.How)) != cast.Negated,
        // "If the gift was promised, instead …", "if evidence was collected, instead …": known as the spell is cast, so only one version's targets are asked for.
        MTGRulesIR.Model.ChoiceMade { Choice: "GiftNotPromised" } => !options.Contains("GiftPromised"),
        MTGRulesIR.Model.ChoiceMade { Choice: "GiftPromised" or "EvidenceCollected" or "RevealedCard" } made => options.Contains(made.Choice),
        // "If this spell was bargained, target land you control becomes a 3/3 Elemental creature" (Brave the Wilds): no land is asked for unless it is.
        _ => WasBargained(condition) is { } so ? options.Contains("Bargained") == so : null,
    };

    /// <summary>
    /// An effect narrowed to how its spell was cast: "if this spell was kicked, …" becomes what it says or nothing.
    /// Null when nothing is left.
    /// </summary>
    public static Effect Specialize(Effect effect, ICollection<string> options)
    {
        switch (effect)
        {
            case Conditional conditional when CastSo(conditional.If, options) is { } taken:
                return Specialize(KeepTargets(taken ? conditional.Then : conditional.Else, taken ? conditional.Else : conditional.Then), options);
            case Conditional conditional:
                return conditional with { Then = Specialize(conditional.Then, options) ?? new Sequence([]), Else = conditional.Else is null ? null : Specialize(conditional.Else, options) };
            case Sequence sequence:
                return new Sequence([.. Specialized(sequence.Steps, options)]);
            default:
                return effect;
        }
    }

    /// <summary>A spell's effects, or the steps of one, each narrowed so: of "if this spell was kicked, …. Otherwise, …" (Sheoldred's Restoration) the one or the other.</summary>
    static IEnumerable<Effect> Specialized(IEnumerable<Effect> effects, ICollection<string> options)
    {
        bool? taken = null;
        foreach (var effect in effects)
        {
            if (effect is Otherwise && taken == true)
                continue;
            var said = effect is Otherwise { Effect: var other } && taken == false ? other : effect;
            if (said is Conditional { If: var asked })
                taken = CastSo(asked, options);
            if (Specialize(said, options) is { } narrowed)
                yield return narrowed;
        }
    }
}
