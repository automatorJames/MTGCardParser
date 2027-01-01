namespace MTGEngine.Core;

/// <summary>
/// Keywords read as a spell is cast or a card drawn: casualty (sacrifice a creature with power N or greater as you
/// cast it, and it's copied), cascade (a free spell from the top of the library when it's cast), and dredge (mill N
/// instead of drawing, and return the card from the graveyard to the hand).
/// </summary>
public sealed partial class Game
{
    static readonly PlayerSelector _you = new(PlayerKind.You);

    /// <summary>
    /// A card as the spell it would be if <paramref name="player"/> cast it from where it is, which is known before the cast is
    /// recorded ("spells you cast from exile have convoke", "spells you cast from your graveyard cost {1} less"). A spell on the stack stays as it is.
    /// </summary>
    internal static GameObject AsCast(GameObject spell, PlayerId player) => spell with
    {
        Zone = Zone.Stack,
        Controller = player,
        // (A card exiled face down, a foretold one, is turned up as it is cast.)
        FaceDown = spell.FaceDown && spell.Zone != Zone.Exile,
        CastWith = spell.Zone == Zone.Stack ? spell.CastWith : (spell.CastWith ?? ImmutableHashSet<string>.Empty).Add("From" + spell.Zone),
    };

    /// <summary>
    /// The keywords permanents give to <paramref name="spell"/>, as they are written: "instant and sorcery spells you
    /// control have rebound", "the first spell you cast each turn has cascade", "spells you cast have ripple 4". The
    /// spell is judged as on the stack under <paramref name="controller"/>, so a card about to be cast can be asked.
    /// </summary>
    internal static IEnumerable<KeywordInstance> GrantedKeywords(GameState state, GameObject spell, PlayerId controller)
    {
        var asSpell = AsCast(spell, controller);
        foreach (var (effect, source) in Characteristics.ActiveStatics(state))
            if (effect is Pump { Remove: false, Keywords: { Count: > 0 } given, Objects: ObjectSelector { Quantifier: Quantifier.All or Quantifier.Each or Quantifier.Any, Filter: { Kinds: { } kinds } filter } } pump
                && kinds.Any(x => x.Value == "Spell") && (pump.Duration is not DuringPhase during || Characteristics.PhaseHolds(during.Phase, state, source))
                // ("With mana value x or less, where x is …": a bound counted as the spell is checked.)
                && Filters.Matches(state, filter, asSpell, source.Controller, source.Id, ctx: EffectContext.Snapshot(state, source.Controller, source.Id)))
                foreach (var keyword in given)
                    yield return CostedFor(keyword, spell.Card);
            // "Colorless spells you cast from your hand with mana value 7 or greater have 'cascade, cascade.'" (Zhulodok): the line, each keyword of it.
            else if (effect is GrantAbility { Ability: KeywordLine line, Objects: ObjectSelector { Filter: { Kinds: { } having } those } } && having.Any(x => x.Value == "Spell")
                && Filters.Matches(state, those, asSpell, source.Controller, source.Id, ctx: EffectContext.Snapshot(state, source.Controller, source.Id)))
                foreach (var keyword in line.Keywords)
                    yield return CostedFor(keyword, spell.Card);
        foreach (var grant in state.PlayRestrictionList)
            if (grant.Player == controller && (grant.Verb == NextSpellHas && IsNextSpellOf(state, grant, asSpell)
                || grant.Verb == SpellsHave && grant.What is ObjectSelector { Filter: { } each } && Filters.Matches(state, each, asSpell, grant.Controller, grant.Source, ctx: EffectContext.Snapshot(state, grant.Controller, grant.Source))))
                foreach (var keyword in grant.Keywords)
                    yield return CostedFor(keyword, spell.Card);
        foreach (var keyword in OwnKeywords(state, asSpell, controller, inGraveyard: false))
            yield return keyword;
    }

    /// <summary>
    /// The keywords a card says it has itself under a condition: "this spell has cascade as long as there are four or more card types among
    /// cards in your graveyard" (Bloodbraid Marauder), "as long as an opponent has three or more poison counters and this card is in your
    /// graveyard, it has flashback {2}{g}" (Viral Spawning).
    /// </summary>
    static IEnumerable<KeywordInstance> OwnKeywords(GameState state, GameObject card, PlayerId controller, bool inGraveyard)
    {
        foreach (var ability in card.Card.Abilities)
            if (ability is StaticAbility { While: { } condition, Effect: Pump { Remove: false, Objects: null or Self, Keywords: { Count: > 0 } given } } && SaysGraveyard(condition) == inGraveyard
                && Conditions.Evaluate(condition, EffectContext.Snapshot(state, controller, card.Id)) == true)
                foreach (var keyword in given)
                    yield return CostedFor(keyword, card.Card);
    }

    /// <summary>Whether a condition asks that the card itself be in a graveyard.</summary>
    static bool SaysGraveyard(Condition condition) =>
        condition is And { Conditions: { } all } ? all.Any(SaysGraveyard) : condition is IsInZone { Object: Self, Place.Zone: "Graveyard" };

    /// <summary>What a permission given says when it is keywords for the next spell cast: "the next spell you cast this turn has convoke".</summary>
    public const string NextSpellHas = "NextSpellHas";

    /// <summary>As <see cref="NextSpellHas"/>, for what may be paid instead of the next spell's mana cost (<see cref="PlayRestriction.Alternative"/>).</summary>
    public const string NextSpellCosts = "NextSpellCosts";

    /// <summary>As <see cref="NextSpellHas"/>, for "it can't be countered".</summary>
    public const string NextSpellCantBeCountered = "NextSpellCantBeCountered";

    /// <summary>As <see cref="NextSpellHas"/>, for what it enters with (<see cref="PlayRestriction.With"/>).</summary>
    public const string NextSpellEnters = "NextSpellEnters";

    /// <summary>As <see cref="NextSpellHas"/>, for "put that card into your hand instead of into your graveyard as it resolves" (Soulfire Grand Master).</summary>
    public const string NextSpellReturns = "NextSpellReturns";

    /// <summary>"The next time you cast an instant or sorcery spell from your hand this turn, put that card into your hand instead of into your graveyard as it resolves".</summary>
    static bool ReturnsNextSpell(Replacement replacement, out ObjectSelector spell)
    {
        spell = replacement is { NextTime: true, Would: ObjectEvent { Events: ["IsPutIntoAGraveyard"], Subject: ObjectSelector { Filter: { Kinds: [{ Value: nameof(ObjectKind.Spell) }] } } next }, Instead: Instead { Effect: ChangeZone { Objects: Reference, To.Zone: nameof(Zone.Hand) } } }
            ? next with { Filter = next.Filter with { With = next.Filter.With?.Where(x => x is not CastBy).ToList() } } : null;
        return spell is not null;
    }

    /// <summary>What was promised to the next spell cast that <paramref name="spell"/> turned out to be.</summary>
    IEnumerable<PlayRestriction> PromisedTo(GameObject spell, string verb) =>
        spell.Zone != Zone.Stack ? [] : State.PlayRestrictionList.Where(x => x.Verb == verb && x.Player == spell.Controller
            && State.ThisTurnEventList.OfType<SpellCast>().Any(c => c.Item.Spell == spell.Id) && IsNextSpellOf(State, x, spell));

    /// <summary>As <see cref="NextSpellHas"/>, for every spell cast in the rest of the turn: "as you cast spells from your hand this turn, they gain cascade".</summary>
    public const string SpellsHave = "SpellsHave";

    /// <summary>Whether <paramref name="spell"/> is the first spell of the kind <paramref name="grant"/> names cast since it was given, or would be if cast now.</summary>
    static bool IsNextSpellOf(GameState state, PlayRestriction grant, GameObject spell)
    {
        bool Fits(GameObject candidate) => grant.What is not ObjectSelector { Filter: { } filter }
            || Filters.Matches(state, filter, candidate, grant.Controller, grant.Source, ctx: EffectContext.Snapshot(state, grant.Controller, grant.Source));
        if (!Fits(spell))
            return false;
        var events = state.ThisTurnEventList;
        var given = events.FindLastIndex(x => x is PlayRestricted { Restriction: var made } && ReferenceEquals(made, grant));
        if (given < 0)
            given = events.FindLastIndex(x => x is PlayRestricted { Restriction: var made } && made == grant);
        // One cast before that and still on the stack isn't the next one.
        if (events.FindLastIndex(x => x is SpellCast { Item.Spell: { } id } && id == spell.Id) is >= 0 and var cast && cast < given && !events.Skip(cast + 1).Any(x => x is ZoneMoved moved && moved.Object == spell.Id))
            return false;
        var casts = events.Skip(given + 1).OfType<SpellCast>().Where(x => x.Item.Controller == grant.Player).Select(x => x.Item.Spell).ToList();
        // One already cast is judged by the spells before it, one about to be by all of them.
        var before = casts.LastIndexOf(spell.Id) is var own and >= 0 ? casts.Take(own) : casts;
        // (As it was on the stack, with where it was cast from: one countered is in the graveyard by now.)
        return !before.Any(id => id is { } earlier && (state.Object(earlier) is { Zone: Zone.Stack } there ? there : state.LastOnStackOf(earlier) ?? state.Object(earlier) ?? state.LastKnownOf(earlier)) is { } other && Fits(AsCast(other, grant.Player)));
    }

    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<KeywordInstance, System.Collections.Concurrent.ConcurrentDictionary<string, KeywordInstance>> _costed = new();
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<KeywordInstance, System.Collections.Concurrent.ConcurrentDictionary<string, KeywordInstance>> _costedCompound = new();

    /// <summary>
    /// A keyword given with the card's own mana cost as its cost ("each creature card in your graveyard has scavenge. the
    /// scavenge cost is equal to its mana cost", "its foretell cost is equal to its mana cost reduced by {2}"): the mana cost
    /// the card has when it's read, as a mana cost of its own. A card with no mana cost can't pay it (rule 118.6), so it has
    /// the keyword with no cost, which nothing pays. The same instance each time for the same cost, so what the keyword
    /// does is worked out once (<see cref="GrantedAbilities"/>).
    /// </summary>
    internal static KeywordInstance CostedFor(KeywordInstance keyword, CardDefinition card)
    {
        // "The escape cost is equal to the card's mana cost plus exile three other cards from your graveyard": the mana part
        // read for the card, the rest as written.
        if (keyword.Cost is CompoundCost { Parts: var parts } compound && parts.Any(x => x is PayManaCostOf { Of: null or Self or Reference }))
            return _costedCompound.GetValue(keyword, _ => new()).GetOrAdd(card.NoManaCost ? "" : card.ManaCost.ToString(), _ =>
                keyword with { Cost = compound with { Parts = parts.Select(x => x is PayManaCostOf ? CostedFor(keyword with { Cost = x }, card).Cost : x).Where(x => x is not null).ToList() } });
        // "Each sliver creature card in your graveyard has encore {x}, where x is its mana value."
        if (keyword is { Cost: PayMana { Symbols: ["{x}"] }, Amount: CharacteristicOf { Of: Reference, Characteristic: "ManaValue" } })
            return _costed.GetValue(keyword, _ => new()).GetOrAdd($"{{{card.ManaCost.ManaValue}}}", text => keyword with { Cost = new PayMana([text]), Amount = null });
        if (keyword.Cost is not PayManaCostOf { Of: null or Self or Reference } its)
            return keyword;
        var mana = card.NoManaCost ? null : card.ManaCost;
        if (mana is not null && its.Less is { Count: > 0 } less)
            mana = mana.AdjustGeneric(-ManaCost.Parse(string.Concat(less)).ManaValue);
        return _costed.GetValue(keyword, _ => new()).GetOrAdd(mana?.ToString() ?? "", text => keyword with { Cost = mana is null ? null : new PayMana([text]) });
    }

    /// <summary>
    /// The keywords permanents give to a card where it is, as they are written: "each creature card in your graveyard has
    /// unearth {2}{b}", "each sliver card in each player's hand has slivercycling {3}".
    /// </summary>
    internal static IEnumerable<KeywordInstance> GrantedInZone(GameState state, GameObject card)
    {
        if (card.Zone is not (Zone.Hand or Zone.Graveyard or Zone.Library))
            yield break;
        var where = card.Zone.ToString();
        // "That card gains flashback {0} until end of turn": a lasting grant on the card, with its cost.
        foreach (var lasting in state.Temporary.Where(x => x.Target == card.Id && x.KeywordCosts is not null && x.ActiveIn(state)))
            foreach (var keyword in lasting.KeywordCosts)
                yield return CostedFor(keyword, card.Card);
        if (card.Zone == Zone.Graveyard)
            foreach (var keyword in OwnKeywords(state, card, card.Owner, inGraveyard: true))
                yield return keyword;
        if (!state.Answers.GrantsInZones(state))
            yield break;
        foreach (var (effect, source) in Characteristics.ActiveStatics(state))
            // "During your turn, each lesson card in your graveyard has flashback {1}": only in that turn.
            if (effect is Pump { Remove: false, Keywords: { Count: > 0 } given, Objects: ObjectSelector { Quantifier: Quantifier.All or Quantifier.Each or Quantifier.Any, Filter: { Zone: { } zone } filter } } pump
                && zone.Zone == where && (pump.Duration is not DuringPhase during || Characteristics.PhaseHolds(during.Phase, state, source))
                && Filters.Matches(state, filter, card, source.Controller, source.Id, withStatics: false))
                foreach (var keyword in given)
                    yield return CostedFor(keyword, card.Card);
    }

    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<KeywordInstance, ImmutableList<Ability>> _grantedAbilities = new();

    /// <summary>"Creature spells you cast gain offspring {2} as you cast them", "each creature spell you cast with mana value 4 or greater has blitz": the keywords with a cost to choose as it's cast that a permanent gives the spell.</summary>
    IEnumerable<KeywordInstance> GivenAsCast(GameObject card, PlayerId caster) =>
        card.Zone is Zone.Battlefield or Zone.Stack || card.Card.IsLand ? [] : GrantedKeywords(State, card, caster).Where(x => _givenAsCast.ContainsKey(CardDefinition.Normalize(x.Keyword)));

    /// <summary>Those keywords, with the option a spell cast for their cost records.</summary>
    /// <remarks>("Artifact cards and red creature cards in your hand have warp {2}{r}", Tannuk, Steadfast Second: given in the hand.)</remarks>
    static readonly Dictionary<string, string> _givenAsCast = new() { ["Offspring"] = "Offspring", ["Blitz"] = "Blitz", ["Evoke"] = "Evoked", ["Emerge"] = "Emerged", ["Freerunning"] = "Freerunning", ["Warp"] = "Warped" };

    /// <summary>A spell cast for the cost of a keyword it was given keeps what the keyword does, whatever becomes of what gave it.</summary>
    void KeepGivenAsCast(ObjectId spell, IReadOnlyList<KeywordInstance> given, PlayerId player, IReadOnlySet<string> options)
    {
        foreach (var keyword in given.Where(x => options.Contains(_givenAsCast[CardDefinition.Normalize(x.Keyword)])).DistinctBy(x => x.Keyword))
            foreach (var ability in GrantedAbilities(keyword))
                Interpreter.Execute(new GrantAbility(new PinnedTargets([TargetRef.Of(spell)]), ability), new EffectContext(this, player, spell, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)));
    }

    /// <summary>What a keyword given to a card where it is lets it do there (unearth, cycling, ninjutsu): the same abilities each time it's asked.</summary>
    internal static ImmutableList<Ability> GrantedAbilities(KeywordInstance keyword) =>
        _grantedAbilities.GetValue(keyword, x => KeywordAbilities.Expand([new KeywordLine([x])], spell: false).Where(a => a is not KeywordLine).ToImmutableList());

    /// <summary>A card with the keywords it's given where it is written on it, so their costs are read as its own ("each instant and sorcery card in your hand has miracle {2}").</summary>
    CardDefinition WithGranted(GameObject obj, PlayerId? caster = null) =>
        GrantedInZone(State, obj).Concat(GivenAsCast(obj, caster ?? obj.Owner)).ToList() is { Count: > 0 } given ? obj.Card with { Abilities = obj.Card.Abilities.Add(new KeywordLine(given)) } : obj.Card;

    /// <summary>Whether a spell has a keyword: its card's own, or one a permanent gives to spells like it.</summary>
    internal static bool SpellHas(GameState state, GameObject spell, string keyword, PlayerId controller) =>
        spell.Card.Keywords.Contains(keyword) || GrantedKeywords(state, spell, controller).Any(x => CardDefinition.Normalize(x.Keyword) == keyword);

    /// <summary>A keyword's number on <paramref name="card"/> ("casualty 2", "dredge 5"); null when it doesn't have the keyword.</summary>
    static int? KeywordAmount(CardDefinition card, string keyword) =>
        card.Abilities.OfType<KeywordLine>().SelectMany(x => x.Keywords).FirstOrDefault(x => CardDefinition.Normalize(x.Keyword) == keyword) is { } found
            ? found.Amount is Fixed { Value: var n } ? n : 1
            : null;

    /// <summary>Casualty N's cost: sacrificing a creature you control with power N or greater.</summary>
    static Cost CasualtyCost(int power) =>
        new ActionCost(new MTGRulesIR.Model.Sacrifice(_you, new ObjectSelector(Quantifier.Any, new ObjectFilter(Kinds: [new Term("Creature", "CardType")], Controller: new Controlled(_you),
            With: [new CharacteristicBound(["Power"], new Fixed(power), Comparison.GreaterOrEqual)]))));

    /// <summary>
    /// Casualty, decided as the spell is cast: the sacrifice is planned with its other costs. "Each instant and sorcery spell
    /// you cast has casualty 1": what a permanent gives the spell counts too, each instance paid on its own ("Casualty",
    /// "Casualty2", …), a different creature for each.
    /// </summary>
    bool PlanCasualty(CardDefinition card, PlayerId player, ObjectId id, ref ManaCost mana, List<Effect> actions, ImmutableHashSet<string>.Builder options)
    {
        List<int> instances = KeywordAmount(card, "Casualty") is { } own ? [own] : [];
        if (State.Object(id) is { } spell)
            instances.AddRange(GrantedKeywords(State, spell, player).Where(x => CardDefinition.Normalize(x.Keyword) == "Casualty").Select(x => x.Amount is Fixed { Value: var n } ? n : 1));
        var paid = 0;
        // "Casualty x": x chosen as it's cast, up to the greatest power among your creatures (CastKeywordTriggers reads it back).
        var variable = card.Abilities.OfType<KeywordLine>().SelectMany(x => x.Keywords).Any(x => CardDefinition.Normalize(x.Keyword) == "Casualty" && x.Amount is Variable);
        foreach (var listed in instances)
        {
            var power = listed;
            if (variable && paid == 0)
            {
                var strongest = State.Battlefield.Where(x => x.Controller == player).Select(x => Characteristics.Of(State, x)).Where(x => x.IsCreature).Select(x => x.Power).DefaultIfEmpty(-1).Max();
                if (strongest < 0 || !Decide(new YesNo(player, $"Casualty X: sacrifice a creature to copy {card.Name}?")).Yes)
                    continue;
                power = Math.Clamp(Decide(new ChooseNumber(player, "Casualty X", 0, strongest)).Number, 0, strongest);
                var chosenCost = CasualtyCost(power);
                if (!AdditionalPayable(chosenCost, player, id, 0))
                    continue;
                options.Add("Casualty");
                options.Add($"CasualtyX:{power}");
                paid++;
                if (!PlanAdditional(chosenCost, player, id, 0, ref mana, actions, options))
                    return false;
                continue;
            }
            var cost = CasualtyCost(power);
            // A creature for each instance paid: one more than those already planned must be there to sacrifice.
            var fodder = State.Battlefield.Count(x => x.Controller == player && Characteristics.Of(State, x) is { IsCreature: true, Power: var p } && p >= power);
            if (fodder <= paid || !AdditionalPayable(cost, player, id, 0) || !Decide(new YesNo(player, $"Casualty {power}: sacrifice a creature with power {power} or greater to copy {card.Name}?")).Yes)
                continue;
            options.Add(paid == 0 ? "Casualty" : $"Casualty{paid + 1}");
            paid++;
            if (!PlanAdditional(cost, player, id, 0, ref mana, actions, options))
                return false;
        }
        return true;
    }

    static Optional Ripples(int count)
    {
        var reveals = new Optional(new KeywordAction([new KeywordInstance("Ripple", new Fixed(count))]), _you);
        Interpreter.LineText.AddOrUpdate(reveals, $"You may reveal the top {count} cards of your library and cast any with the same name as this spell without paying their mana costs");
        return reveals;
    }

    /// <summary>Cipher and paradigm: "you may cast a copy of that card without paying its mana cost".</summary>
    internal static Optional CastsACopy(string keyword)
    {
        var casts = new Optional(new KeywordAction([new KeywordInstance(keyword)]), _you);
        Interpreter.LineText.AddOrUpdate(casts, "You may cast a copy of {this} without paying its mana cost");
        return casts;
    }

    static readonly TriggeredAbility _demonstrate = Demonstrates();

    static TriggeredAbility Demonstrates()
    {
        var copies = new Optional(new Sequence([
            new CopySpell(new Self(), new Fixed(1), NewTargets: true),
            new CopySpell(new Self(), new Fixed(1), NewTargets: true, Controller: new PlayerSelector(PlayerKind.EachOpponent))]), _you);
        // What the player is asked.
        Interpreter.LineText.AddOrUpdate(copies, "You may copy this spell, and then your opponent copies it too");
        return new TriggeredAbility(new NamedEvent("Demonstrate"), copies);
    }

    /// <summary>The triggers a spell's casting keywords add as it's cast: a copy for casualty, cascade.</summary>
    internal static IEnumerable<PendingTrigger> CastKeywordTriggers(GameState state, GameObject spell, PlayerId controller)
    {
        // (One trigger for each instance paid: "Casualty", "Casualty2", ….)
        // "Casualty x. the copy isn't legendary and has starting loyalty x": that copy, with the x chosen.
        var casualtyX = spell.CastWith?.FirstOrDefault(x => x.StartsWith("CasualtyX:", StringComparison.Ordinal)) is { } chosenX ? int.Parse(chosenX["CasualtyX:".Length..]) : (int?)null;
        var casualtyCopy = spell.Card.Abilities.Select(x => x is EffectLine { Effect: CasualtyCopy made } ? made : null).FirstOrDefault(x => x is not null);
        for (var casualties = spell.CastWith?.Count(x => x.StartsWith("Casualty", StringComparison.Ordinal) && !x.StartsWith("CasualtyX:", StringComparison.Ordinal)) ?? 0; casualties > 0; casualties--)
            yield return new PendingTrigger(spell, new TriggeredAbility(new NamedEvent("Casualty"), casualtyCopy is not null && casualtyX is { } x
                ? casualtyCopy with { StartingLoyalty = casualtyCopy.StartingLoyalty is null ? null : new Fixed(x) }
                : new CopySpell(new Self(), new Fixed(1), NewTargets: true)), null, controller);
        // "As an additional cost to cast this spell, you may sacrifice one or more creatures. When you do, copy this spell for each
        // creature sacrificed this way" (Plumb the Forbidden): as it's cast, not as it resolves.
        if (spell.WasCastWith("AdditionalCost") && spell.Card.Abilities.Any(x => x is SpellAbility { Effect: WhenDone { If: null, Effect: ForEachOf { Effect: CopySpell { Spell: Self } } } })
            && state.Stack.FirstOrDefault(x => x.Spell == spell.Id)?.Bindings?.GetValueOrDefault("#cost") is { Count: > 0 } givenUp)
            yield return new PendingTrigger(spell, new TriggeredAbility(new NamedEvent("CastWithCost"), new CopySpell(new Self(), new Fixed(givenUp.Count), NewTargets: true)), null, controller);
        // Conspire: "when you do, copy it and you may choose new targets for the copy."
        for (var conspired = spell.CastWith?.Count(x => x.StartsWith("Conspired", StringComparison.Ordinal)) ?? 0; conspired > 0; conspired--)
            yield return new PendingTrigger(spell, new TriggeredAbility(new NamedEvent("Conspire"), new CopySpell(new Self(), new Fixed(1), NewTargets: true)), null, controller);
        // Ripple N: "you may reveal the top N cards of your library. you may cast spells with the same name as this spell from among those cards without paying their mana costs. put the rest on the bottom."
        // What a permanent gives the spell counts beside what its card has, each instance on its own.
        var granted = GrantedKeywords(state, spell, controller).Select(x => (Keyword: CardDefinition.Normalize(x.Keyword), x.Amount)).ToList();
        foreach (var rippled in new[] { KeywordAmount(spell.Card, "Ripple") }.Concat(granted.Where(x => x.Keyword == "Ripple").Select(x => x.Amount is Fixed { Value: var n } ? n : (int?)1)).OfType<int>())
            yield return new PendingTrigger(spell, new TriggeredAbility(new NamedEvent("Ripple"), Ripples(rippled)), null, controller);
        // Replicate: "copy it for each time you paid its replicate cost" (the payments are "Replicated", "Replicated2", …).
        if (spell.CastWith?.Count(x => x.StartsWith("Replicated")) is > 0 and var replicated)
            yield return new PendingTrigger(spell, new TriggeredAbility(new NamedEvent("Replicate"), new CopySpell(new Self(), new Fixed(replicated), NewTargets: true)), null, controller);
        // Demonstrate: "when you cast this spell, you may copy it. if you do, choose an opponent to also copy it. players may choose
        // new targets for their copies" — with one opponent, that opponent.
        if (spell.Card.Keywords.Contains("Demonstrate") || granted.Any(x => x.Keyword == "Demonstrate"))
            yield return new PendingTrigger(spell, _demonstrate, null, controller);
        // ("Cascade, cascade": once for each.)
        for (var cascades = spell.Card.Abilities.OfType<KeywordLine>().Sum(x => x.Keywords.Count(k => CardDefinition.Normalize(k.Keyword) == "Cascade")) + granted.Count(x => x.Keyword == "Cascade"); cascades > 0; cascades--)
            yield return new PendingTrigger(spell, new TriggeredAbility(new NamedEvent("Cascade"),
                new KeywordAction([new KeywordInstance("Cascade", Amount: new Fixed(spell.ManaValue - 1))])), null, controller);
    }

    /// <summary>
    /// Dredge: instead of drawing, <paramref name="player"/> may mill N cards and return a card with dredge N from
    /// their graveyard to their hand, if their library has N cards. True when a draw was replaced this way.
    /// </summary>
    bool Dredged(PlayerId player)
    {
        var library = State.Player(player).Library;
        foreach (var card in State.Player(player).Graveyard.Select(State.Object).Where(x => x is not null).ToList())
        {
            // ("Land cards in your graveyard have dredge 2", The Necrobloom.)
            if (KeywordAmount(WithGranted(card), "Dredge") is not { } count || library.Count < count)
                continue;
            if (!Decide(new YesNo(player, $"Dredge {card.Card.Name}: mill {count} instead of drawing?")).Yes)
                continue;
            foreach (var milled in State.Player(player).Library.Take(count).ToList())
            {
                Emit(new Milled(player, milled));
                MoveToZone(milled, Zone.Graveyard);
            }
            MoveToZone(card.Id, Zone.Hand);
            return true;
        }
        return false;
    }
}
