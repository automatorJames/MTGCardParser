namespace MTGRulesIR.Lowering;

/// <summary>Events a trigger waits for that have shapes of their own (EventSaid).</summary>
public sealed partial class Lowerer
{
    static readonly PlayerSelector _you = new(PlayerKind.You);

    void RegisterEventsSaid()
    {
        Rule<G.LegendEitherTrigger>((g, ctx) =>
            new TriggeredAbility(new EitherEvent([new ObjectEvent(LowerAs<Selector>(g.Legend, ctx), [g.Event.ToString()]), LowerAs<Event>(g.Second, ctx)]), LowerAs<Effect>(g.Effect, ctx)));
        Rule<G.ToAPlayer>((g, ctx) => Player(g.Player));
        Rule<G.DealsSoMuchDamage>((g, ctx) =>
            new EffectEvent(new DealDamage(LowerAs<Selector>(g.Source, ctx), [new DamagePortion(AtLeast(g.Bound, ctx), g.To is null ? null : LowerAs<Selector>(g.To, ctx))])));
        Rule<G.IsDealtSoMuchDamage>((g, ctx) =>
            new EffectEvent(new DealDamage(new ObjectSelector(Quantifier.Any, new ObjectFilter(Kinds: [Kind(ObjectKind.Source)])),
                [new DamagePortion(AtLeast(g.Bound, ctx), g.Dealt.GetResolvedValue() is G.WhichPlayer player ? Player(player) : LowerAs<Selector>(g.Dealt, ctx))])));
        Rule<G.ActivatesAbility>((g, ctx) => new PlayerAction(Player(g.Player), nameof(UseVerb.Activate), LowerAs<Selector>(g.Ability, ctx)));
        // "A permanent you control transforms into a non-human creature": one of yours that is that once it has.
        Rule<G.TransformsIntoKind>((g, ctx) =>
            LowerAs<Selector>(g.Permanent, ctx) is ObjectSelector { Filter: { } from } changed && LowerAs<Selector>(g.Into, ctx) is ObjectSelector { Filter: { } into }
                ? new ObjectEvent(changed with { Filter = into with { Controller = from.Controller } }, [nameof(G.PermanentEvent.Transforms)])
                : Opaque(typeof(Event), ctx.TextOf(g), nameof(G.TransformsIntoKind)) as Event);
        Rule<G.BecomesThisFace>((g, ctx) =>
            new ObjectEvent(new Self(), g.EntersOr ? [nameof(ObjectEventKind.EntersOrTransforms)] : g.OrDies ? ["TransformsInto", nameof(G.PermanentEvent.Dies)] : [nameof(ObjectEventKind.Transforms)]));
        // "You sacrifice kingpin or another creature": it is one itself, so any of them.
        Rule<G.SacrificesThisOrAnother>((g, ctx) =>
            LowerAs<Selector>(g.Sacrificed, ctx) is Union { Members: [Self, ObjectSelector another] }
                ? new EffectEvent(new Sacrifice(Player(g.Player), another with { Other = false }))
                : Opaque(typeof(Event), ctx.TextOf(g), nameof(G.SacrificesThisOrAnother)) as Event);
        Rule<G.CreatesOrSacrifices>((g, ctx) =>
            LowerAs<Selector>(g.Token, ctx) is ObjectSelector { Filter: { } filter } token
                ? new EitherEvent([
                    new ObjectEvent(token with { Filter = filter with { Controller = new Controlled(_you) } }, [nameof(G.PermanentEvent.EntersTheBattlefield)]),
                    new EffectEvent(new Sacrifice(_you, token))])
                : Opaque(typeof(Event), ctx.TextOf(g), nameof(G.CreatesOrSacrifices)) as Event);
        Rule<G.ExploresCard>((g, ctx) =>
            new EffectEvent(new KeywordAction([new KeywordInstance("Explore", Parameter: ctx.TextOf(g)?.Contains("a nonland card") == true ? "Nonland" : "Land")], Objects: LowerAs<Selector>(g.Explorer, ctx))));
        Rule<G.PhasesInEvent>((g, ctx) =>
            LowerAs<Selector>(g.Permanents, ctx) is Union { Members: [Self, ObjectSelector another] }
                ? new EffectEvent(new Phasing(another with { Other = false }, "In"))
                : Opaque(typeof(Event), ctx.TextOf(g), nameof(G.PhasesInEvent)) as Event);
        Rule<G.ScriesSurveilsOrSearches>((g, ctx) =>
            new EitherEvent([new PlayerEvent(Player(g.Player), nameof(G.PlayerEventKind.ScriesOrSurveils)), new PlayerAction(Player(g.Player), nameof(G.PastPlayerAction.SearchedLibrary))]));
        Rule<G.DrawsFirstOrSecondCard>((g, ctx) =>
            new EitherEvent([new PlayerEvent(Player(g.Player), nameof(G.PlayerEventKind.DrawsFirstCardEachTurn)), new PlayerEvent(Player(g.Player), nameof(G.PlayerEventKind.DrawsSecondCardEachTurn))]));
        Rule<G.FirstSpellOfTurnCast>((g, ctx) =>
        {
            var spells = FilterOf(ctx, kinds: null, qualifiers: g.Qualifiers);
            return new SpellCastEvent(new PlayerSelector(PlayerKind.AnyPlayer), new ObjectSelector(Quantifier.Any,
                spells with { Kinds = [Kind("spell")], Qualifiers = [.. spells.Qualifiers ?? [], new Qualifier("First", false, "SpellOrdinal"), new Qualifier("ThisTurnByAnyone", false, "SpellCountPeriod")] }));
        });
        Rule<G.CausesShuffle>((g, ctx) =>
            g.Player == G.ShuffledPlayer.ItsController
                ? new PlayerEvent(new PlayerSelector(PlayerKind.AnyPlayer), "CausesOwnShuffle")
                : new EffectEvent(new Shuffle(new PlayerSelector(PlayerKind.AnyPlayer))));
        Rule<G.SpellOrAbilityRemoves>((g, ctx) =>
            g.Put != (ctx.TextOf(g)?.Contains(" causes ") == true)
                ? Opaque(typeof(Event), ctx.TextOf(g), nameof(G.SpellOrAbilityRemoves)) as Event
                : new ObjectEvent(LowerAs<Selector>(g.Permanent, ctx), [g.Put ? nameof(G.PermanentEvent.IsPutIntoAGraveyardFromTheBattlefield) : nameof(G.PermanentEvent.Destroyed)],
                    ByController: Lower(g.Controller, ctx) as Controlled, ZoneOwner: g.Put ? _you : null));
        Rule<G.SomeoneElseControlsIt>((g, ctx) => new ConditionEvent(new IsKind(new Self(), [], Qualified: new ObjectFilter(With: [new OwnedByController(Negated: true)]))));
        Rule<G.TapsForSymbol>((g, ctx) => new ObjectEvent(LowerAs<Selector>(g.Permanent, ctx), ["IsTappedForColorlessMana"], Actor: Player(g.Player)));
        Rule<G.ManaOfChosenColorMade>((g, ctx) =>
            new ObjectEvent(LowerAs<Selector>(g.Land, ctx), ["AddsManaOfTheChosenColor"]));
        Rule<G.AbilityMakesChosenMana>((g, ctx) => new ObjectEvent(LowerAs<Selector>(g.Land, ctx), ["AddsManaOfTheChosenColor"], Actor: _you));
        // (TriggeredAbility takes it apart; anywhere else the turn would go missing.)
        Rule<G.DoneDuringTurn>((g, ctx) => Opaque(typeof(Event), ctx.TextOf(g), nameof(G.DoneDuringTurn)));
        Rule<G.AttacksEnchanted>((g, ctx) =>
            new ObjectEvent(new ObjectSelector(Quantifier.Any, new ObjectFilter(Kinds: [Kind(G.CardType.Creature)], Controller: new Controlled(_you)), Count: new Special("OneOrMore")), [nameof(G.PermanentEvent.AttacksEnchantedPlayer)]));
        Rule<G.IsChampionedWithThis>((g, ctx) => new ObjectEvent(LowerAs<Selector>(g.Championed, ctx), ["IsExiledWithThis"]));
        Rule<G.CreatureOrPlayer>((g, ctx) => new ObjectSelector(Quantifier.Any, new ObjectFilter(Kinds: [Kind(G.CardType.Creature), Kind("player")])));
        Rule<G.TargetedGroup>((group, ctx) => group == G.TargetedGroup.YouOrYours
            ? new Union([_you, new ObjectSelector(Quantifier.Any, new ObjectFilter(Kinds: [Kind(ObjectKind.Permanent)], Controller: new Controlled(_you)))], Connective.AndOr)
            : new Union([new PlayerSelector(PlayerKind.AnyPlayer), new ObjectSelector(Quantifier.Any, new ObjectFilter(Kinds: [Kind(ObjectKind.Permanent)]))], Connective.Or));
        Rule<G.CharacteristicsEqualTo>((g, ctx) =>
            new CharacteristicBound(g.Characteristics.Items.Select(x => x.ToString()).ToList(),
                g.Value.GetResolvedValue() is G.Quantity quantity ? QuantityOf(quantity) : LowerAs<Quantity>(g.Value, ctx), Comparison.Equal));
        Rule<G.EqualToPermanents>((g, ctx) =>
            new CharacteristicBound([g.Characteristic.ToString()], new CharacteristicOf(LowerAs<Selector>(g.Permanent, ctx), g.Other.ToString()), Comparison.Equal));
        Rule<G.AgainstPlayerCounters>((g, ctx) =>
            new CharacteristicBound([g.Characteristic.ToString()],
                new CountOf(new ObjectSelector(Quantifier.All, new ObjectFilter(Kinds: [Kind(ObjectKind.Counter)], Qualifiers: [Q(PatternOf(g.Counter), "CounterKind")], Controller: new Controlled(_you, "Has")))),
                g.Comparison == G.Comparison.Less ? Comparison.Less : Comparison.Greater));
        Rule<G.HasMostLife>((g, ctx) =>
            new CompareCount(new LifeTotal(_you), Comparison.GreaterOrEqual, new LifeTotal(new PlayerSelector(PlayerKind.AnyOpponent))));
        Rule<G.TappedOrActivatedWithoutTap>((g, ctx) =>
            new ObjectEvent(LowerAs<Selector>(g.Permanent, ctx), ["BecomesTappedOrNonTapAbilityActivated"], Actor: g.Player == G.WhichPlayer.AnyPlayer ? null : Player(g.Player)));
        Rule<G.CausesItsTrigger>((g, ctx) =>
            LowerAs<Selector>(g.Creature, ctx) is ObjectSelector { Filter: { } filter } creature
                ? ctx.TextOf(g)?.Contains(" attacking causes") == true
                    ? new ObjectEvent(creature, ["AttackingCausesItsTrigger"])
                    : new ObjectEvent(creature with { Filter = filter with { Controller = new Controlled(_you, Negated: true) } }, ["EnteringCausesItsTrigger"])
                : Opaque(typeof(Event), ctx.TextOf(g), nameof(G.CausesItsTrigger)) as Event);
        Rule<G.EntersUnplayed>((g, ctx) =>
            LowerAs<Selector>(g.Permanents, ctx) is ObjectSelector { Filter: { } filter } entered
                ? new ObjectEvent(entered with { Filter = filter with { Controller = new Controlled(PlayerOf(g.Whose)) } }, ["EntersWithoutBeingPlayed"])
                : Opaque(typeof(Event), ctx.TextOf(g), nameof(G.EntersUnplayed)) as Event);
        Rule<G.AttacksBlocksOrIsTargeted>((g, ctx) =>
            LowerAs<Selector>(g.Permanent, ctx) is { } permanent && Lower(g.Targeted, ctx) is ObjectEvent targeted
                ? new EitherEvent([new ObjectEvent(permanent, [nameof(G.PermanentEvent.AttacksOrBlocks)]), targeted with { Subject = permanent }])
                : Opaque(typeof(Event), ctx.TextOf(g), nameof(G.AttacksBlocksOrIsTargeted)) as Event);
        // Only creatures that say whose they are: "a creature an opponent owns" that is yours to attack with.
        Rule<G.AttacksWithOwnedBy>((g, ctx) =>
            LowerAs<Selector>(g.Creature, ctx) is ObjectSelector { Filter.Controller.Relation: "Own" } creature
                ? new ObjectEvent(creature, [nameof(G.PermanentEvent.Attacks)], UnderControlOf: _you)
                : Opaque(typeof(Event), ctx.TextOf(g), nameof(G.AttacksWithOwnedBy)) as Event);
        Rule<G.ThisMilestone>((g, ctx) => g.Event switch
        {
            G.MilestoneOfThis.EchoPaid => new PlayerAction(_you, nameof(UseVerb.PayKeywordCost), new Self()),
            G.MilestoneOfThis.LastTimeCounterRemovedWhileExiled => new NamedEvent(nameof(EventKind.LastCounterRemoved)),
            _ => new ObjectEvent(new Self(), [g.Event.ToString()]),
        });
        Rule<G.DamagePreventedFor>((g, ctx) => new PlayerEvent(Player(g.Player), "HasDamagePrevented"));
        Rule<G.CardDoes>((g, ctx) => new ObjectEvent(LowerAs<Selector>(g.Cards, ctx), CardEvents(g.Event)));
        Rule<G.YoureDealt>((g, ctx) => new PlayerEvent(_you, DealtTo(g.Kind)));
    }

    static string DealtTo(G.DamageKind? kind) => kind switch
    {
        G.DamageKind.Combat => nameof(G.PlayerEventKind.IsDealtCombatDamage),
        G.DamageKind.Noncombat => nameof(G.PlayerEventKind.IsDealtNoncombatDamage),
        _ => nameof(G.PlayerEventKind.IsDealtDamage),
    };

    static IReadOnlyList<string> CardEvents(G.CardZoneEvent happened) =>
        happened == G.CardZoneEvent.ExiledFromYourLibraryOrGraveyard
            ? [nameof(G.CardZoneEvent.ExiledFromYourGraveyard), "ExiledFromYourLibrary"]
            : [happened.ToString()];

    Bound AtLeast(G.NumericBound bound, LoweringContext ctx)
    {
        var (comparison, amount) = BoundOf(bound, ctx);
        return new Bound(amount, comparison);
    }

    /// <summary>"During your turn", "during an opponent's turn": with two players, one or the other.</summary>
    static Condition DuringTurnOf(G.DuringTurn during) =>
        during is null ? null : new ItsPhase(new PhaseRef("Turn", Whose: _you), Negated: during.Turn != G.TurnOwner.YourTurn);
}
