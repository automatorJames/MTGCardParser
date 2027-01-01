namespace MTGRulesIR.Lowering;

/// <summary>More of what a condition asks (StateOfAffairs), what a trigger waits for, and when in the turn something is done.</summary>
public sealed partial class Lowerer
{
    void RegisterWhenAndIf()
    {
        const string turn = nameof(G.TurnSpan.ThisTurn);
        Condition Unread(Glyph glyph, LoweringContext ctx) => (Condition)Opaque(typeof(Condition), ctx.TextOf(glyph), glyph.GetType().Name);
        ObjectSelector ThoseCards(params Term[] kinds) => new(Quantifier.Those, new ObjectFilter(Kinds: [Kind("card"), .. kinds]));
        Condition KindOfCard(Selector card, object described, LoweringContext ctx) =>
            LowerAs<Selector>(described, ctx) is ObjectSelector { Filter: { } filter } ? new IsKind(card, [Kind("card")], Qualified: filter) : (Condition)Opaque(typeof(Condition), ctx.TextOf(described), nameof(G.StateOfAffairs));

        // Conditions.
        Rule<G.ItIsSuchCard>((g, ctx) => new IsKind(LowerAs<Selector>(g.Card, ctx), [Kind("card")],
            Qualified: new ObjectFilter(Qualifiers: [.. LowerAll(g.First, ctx).Concat(LowerAll(g.Second, ctx)).OfType<Qualifier>()])));
        Rule<G.ItIsEitherCard>((g, ctx) => LowerAs<Selector>(g.Card, ctx) is var card ? new Or([KindOfCard(card, g.First, ctx), KindOfCard(card, g.Second, ctx)]) : null);
        Rule<G.CopyIsPermanentSpell>((g, ctx) =>
            new IsKind(new ObjectSelector(Quantifier.Those, new ObjectFilter(Kinds: [Kind(ObjectKind.Copy)])), [Kind(ObjectKind.Copy)], Qualified: new ObjectFilter(Qualifiers: [Q(ObjectKind.Permanent)])));
        Rule<G.SpellTargetsThat>((g, ctx) =>
        {
            Condition targets = new Targets(new Reference(null, "that spell"), LowerAs<Selector>(g.Target, ctx));
            return g.Not == true ? new Not(targets) : targets;
        });
        // With two players there is never more than one to attack.
        Rule<G.AttackingManyOpponents>((g, ctx) => new CompareCount(new CountOf(new PlayerSelector(PlayerKind.EachOpponent)), Comparison.GreaterOrEqual, new Fixed(2)));
        Rule<G.IsBlockingThis>((g, ctx) => new CountCondition(
            new ObjectSelector(Quantifier.All, new ObjectFilter(Kinds: [Kind(G.CardType.Creature)], With: [new InCombatWith(LowerAs<Selector>(g.Blocked, ctx), nameof(CombatRelation.Blocking))])),
            Comparison.GreaterOrEqual, LeastOf(g.Count, ctx)));
        Rule<G.CardsAreAbove>((g, ctx) => new CountCondition(
            new ObjectSelector(Quantifier.All, FilterOf(ctx, qualifiers: g.Qualifiers) with { Kinds = [Kind("card")], Zone = new ZoneRef("Graveyard", _you), With = [new Related(Relation.Above, LowerAs<Selector>(g.Card, ctx))] }),
            Comparison.GreaterOrEqual, QuantityOf(g.Count.Count)));
        Rule<G.WasDealtDamageBy>((g, ctx) => new Happened(new ObjectEvent(LowerAs<Selector>(g.Source, ctx),
            [g.Kind == G.DamageKind.Combat ? "DealsCombatDamageToAnOpponent" : g.Kind is null ? "DealsDamageToAnOpponent" : OpenSlots.Placeholder]), g.Turn.ToString()));
        Rule<G.SourcesDealtDamage>((g, ctx) => new CompareCount(
            new DamageOrLifeTotal("Damage", "Dealt", When: g.Turn.ToString(), By: new ObjectSelector(Quantifier.Any,
                FilterOf(ctx, qualifiers: g.Qualifiers) with { Kinds = [Kind(ObjectKind.Source)], Controller = new Controlled(_you) }), Kind: g.Kind?.ToString()),
            Comparison.GreaterOrEqual, QuantityOf(g.Amount)));
        // It is one of its kind itself, so any of them.
        Rule<G.ThisOrAnotherEntered>((g, ctx) => LowerAs<Selector>(g.Which, ctx) is Union { Members: [Self, ObjectSelector another] }
            ? new Happened(new ObjectEvent(another with { Other = false }, [nameof(G.PastPermanentEvent.Entered)], UnderControlOf: _you), g.Turn.ToString())
            : Unread(g, ctx));
        Rule<G.OwnsCardInExile>((g, ctx) => LowerAs<Selector>(g.Card, ctx) is ObjectSelector { Filter: { } card }
            ? new ThereAre(new ObjectSelector(Quantifier.Any, card with { Controller = new Controlled((PlayerSelector)Player(g.Owner), "Own"), Zone = new ZoneRef("Exile"), With = g.Narrowed is null ? card.With : [.. card.With ?? [], LowerAs<Predicate>(g.Narrowed, ctx)] }))
            : Unread(g, ctx));
        Rule<G.HandSizeEither>((g, ctx) => new Or([.. new[] { g.One, g.Other }.Select(size => new HandSize(_you, new Bound(QuantityOf(size), Comparison.Equal), Verb: "Has"))]));
        Rule<G.HeldSinceYourTurnBegan>((g, ctx) => new CountCondition(
            new ObjectSelector(Quantifier.All, new ObjectFilter(Kinds: [Kind(ObjectKind.Permanent)], Qualifiers: [Q("ControlledSinceYourLastTurnBegan", "History")], With: [new Related(Relation.Is, LowerAs<Selector>(g.Held, ctx))])),
            Comparison.GreaterOrEqual, new Fixed(1)));
        Rule<G.CardsRemainExiled>((g, ctx) => new ThereAre(new ObjectSelector(Quantifier.All,
            new ObjectFilter(Kinds: [Kind("card")], With: [new Related(Relation.Among, new Reference(null, "those cards"))], Zone: new ZoneRef("Exile")))));
        Rule<G.NoMoreCounters>((g, ctx) => new HasCountersCondition(LowerAs<Selector>(g.Holder, ctx), new CounterSpec(PatternOf(g.Kind), new Fixed(1)), Negated: true));
        Rule<G.ThoseHaveTotal>((g, ctx) => new CompareCount(new TotalOf(new Reference(null, "those creatures"), g.Characteristic.ToString()), Comparison.GreaterOrEqual, QuantityOf(g.Quantity)));
        Rule<G.CardsOfDifferent>((g, ctx) => new CompareCount(
            new DistinctCount(g.Characteristic + "s", g.Where.GetResolvedValue() is G.ExiledWithIt with
                ? new ObjectSelector(Quantifier.All, new ObjectFilter(Kinds: [Kind("card")], With: [new Related(Relation.ExiledWith, LowerAs<Selector>(with.With, ctx))]))
                : new ObjectSelector(Quantifier.Those, new ObjectFilter(Kinds: [Kind("card")], Qualifiers: [Q(G.ThisWayAction.Revealed)]))),
            Comparison.GreaterOrEqual, LeastOf(g.Count, ctx)));
        Rule<G.AllRevealedAre>((g, ctx) => LowerAll(g.Kind, ctx).OfType<Qualifier>().ToList() is { Count: > 0 } kinds && kinds.All(x => !x.Negated)
            ? new ObjectIs(ThoseCards(), [.. kinds.Select(x => new Term(x.Quality, x.Vocabulary))], Tense: "Is")
            : Unread(g, ctx));
        Rule<G.YouCannot>((g, ctx) => new OutcomeCondition(_you, "DidNot"));

        // What follows on what the sentence before did, or didn't do.
        Rule<G.IfItDoesnt>((g, ctx) => new Otherwise(LowerAs<Effect>(g.Effect, ctx)));
        Rule<G.WhenResolvesNthTime>((g, ctx) => new WhenDone(_you, LowerAs<Effect>(g.Effect, ctx), new AbilityResolvedNthTime(g.Ordinal.ToString())));
        Rule<G.WhenDoneThisWay>((g, ctx) => new WhenDone(_you, LowerAs<Effect>(g.Effect, ctx), g.Done.GetResolvedValue() switch
        {
            // (Offered with a "you may", which says whether any was.)
            G.YouGiveUpSome => null,
            G.DoneWord.ExcessDamageDealt => new CompareCount(new AmountThisWay("ExcessDamage"), Comparison.GreaterOrEqual, new Fixed(1)),
            G.DoneWord.Discarded => new WasAffectedThisWay(AnyCardAtAll(), nameof(G.ThisWayAction.Discarded)),
            G.DoneWord.CardsMilled => new WasAffectedThisWay(AnyCardAtAll(), nameof(G.ThisWayAction.Milled)),
            _ => new CompareCount(new CountOf(new ObjectSelector(Quantifier.Those, new ObjectFilter(Kinds: [new Term("Counter", "ObjectKind")], Qualifiers: [Q("RemovedThisWay", "AffectedThisWay")]))), Comparison.GreaterOrEqual, new Fixed(1)),
        }));
        Rule<G.InTurnOrder>((g, ctx) => LowerAs<Effect>(g.Effect, ctx));
        Rule<G.ManaSpentOnEither>((g, ctx) => new ManaSpentRider(new ObjectSelector(Quantifier.Any, new ObjectFilter(Kinds: [Kind("SpellOrAbility")])), LowerAs<Effect>(g.Effect, ctx), Trigger: true));

        Rule<G.ReturnUnderControl>((g, ctx) => new ChangeZone(LowerAs<Selector>(g.Returned, ctx), new ZoneRef("Battlefield"), UnderControlOf: LowerAs<Selector>(g.Control, ctx),
            With: OrNull(EffectsOf([.. LowerAll(g.WithCounters, ctx)]))));
        Rule<G.LandsCantBePlayed>((g, ctx) => new CantPlay(new PlayerSelector(PlayerKind.EachPlayer), nameof(G.PlayVerb.Play),
            new ObjectSelector(Quantifier.All, FilterOf(ctx, narrowing: [g.With]) with { Kinds = [Kind(G.CardType.Land)] })));
        // The turn is yours, and next: from its first step on.
        Rule<G.DuringThatTurn>((g, ctx) => new Delayed(new PhaseEvent(new PhaseRef("Upkeep", "Beginning", _you, Next: true)), Lasting(LowerAs<Effect>(g.Effect, ctx), new ThisTurn())));
        // "You may copy it. If you do, those spells gain wither": the spell and its copy.
        Rule<G.SpokenSpellDoes>((g, ctx) =>
        {
            var previous = ctx.Subject;
            ctx.Subject = g.Spell.GetResolvedValue() is G.ThatStackObject && ctx.TextOf(g)?.StartsWith("those", StringComparison.OrdinalIgnoreCase) == true
                ? new Union([new Reference(null, "that spell"), new ObjectSelector(Quantifier.Those, new ObjectFilter(Kinds: [Kind(ObjectKind.Copy)]))])
                : LowerAs<Selector>(g.Spell, ctx);
            try
            {
                return LowerAs<Effect>(g.Predicate, ctx);
            }
            finally
            {
                ctx.Subject = previous;
            }
        });

        // Amounts.
        Rule<G.OfHandled>((g, ctx) => new CharacteristicOf(LowerAs<Selector>(g.Object, ctx), g.Characteristic.ToString()));
        Rule<G.CountersAmong>((g, ctx) => new CountOf(new ObjectSelector(Quantifier.All, new ObjectFilter(Kinds: [Kind(ObjectKind.Counter)],
            Qualifiers: g.Kind is { } counter ? [Q(PatternOf(counter), "CounterKind")] : null, With: [new Related(Relation.On, new ObjectSelector(Quantifier.All, FilterOf(ctx, kinds: g.On, controller: g.Controller)))]))));
        Rule<G.CountersTaken>((g, ctx) => new AmountThisWay("CountersRemoved"));
        Rule<G.TheyExiledThisWay>((g, ctx) => new ObjectSelector(Quantifier.Those, new ObjectFilter(Kinds: [Kind("card")], Qualifiers: [Q("ExiledThisWay", "AffectedThisWay")])));
        Rule<G.ChooseCardThisWay>((g, ctx) => new ChooseCards(Actor(ctx), new Fixed(1), FilterOf(ctx, qualifiers: g.Qualifiers) with { Kinds = [Kind("card")] }, new Reference(null, "them")));
        Rule<G.ThosePlayers>((g, ctx) => new Reference(null, "those players"));

        // Events.
        Rule<G.YouNextAttack>((g, ctx) => new PlayerEvent(_you, nameof(G.PlayerEventKind.Attacks), g.Next == true ? SetUpLater.Next : SetUpLater.Each));
        Rule<G.ControlIsLost>((g, ctx) => new ObjectEvent(LowerAs<Selector>(g.Lost, ctx), ["ControlLost"], Only: g.ThisTurn == true ? turn : null));
        Rule<G.UntapsOrIsLost>((g, ctx) => new ObjectEvent(new Self(), [nameof(G.PermanentEvent.BecomesUntapped), "ControlLost"]));
        Rule<G.ThoseDoThis>((g, ctx) => new ObjectEvent(new Reference(null, "those creatures"), [g.Event.ToString()], Only: g.Turn?.ToString()));
        Rule<G.PlaysCardThisWay>((g, ctx) => new ObjectEvent(new Reference(null, "that card"), ["Played"]));

        // When.
        Rule<G.PhaseOfNextTurn>((g, ctx) => new PhaseRef(g.Phase.ToString(), Whose: LowerAs<Selector>(g.Whose, ctx), Next: g.Whose.ToString().Contains("Next"), LaterTurn: g.Whose.ToString().Contains("Next") ? true : null));
        Rule<G.NextPhaseThisTurn>((g, ctx) => new PhaseRef(g.Phase.ToString(), Next: true, LaterTurn: false));
        Rule<G.UntilPhaseOnTurn>((g, ctx) => PhaseRefOf(g.When, ctx) is { } phase
            ? new UntilPhase(phase with { Phase = phase.Phase == "EndOfCombatStep" ? "EndOfCombat" : phase.Phase, Next = g.When.Whose.GetResolvedValue()?.ToString()?.Contains("Next") == true })
            : new UntilPhase(new PhaseRef(ctx.TextOf(g.When))));
    }

    static ObjectSelector AnyCardAtAll() => new(Quantifier.Any, new ObjectFilter(Kinds: [new Term(nameof(ObjectKind.Card), nameof(ObjectKind))]));

    /// <summary>"At least six", "five or more": the number.</summary>
    Quantity LeastOf(OneOfBase count, LoweringContext ctx) => count.GetResolvedValue() switch
    {
        G.AtLeastCount least => QuantityOf(least.Count),
        G.AtLeastQuantity least => QuantityOf(least.Count),
        _ => (Quantity)Opaque(typeof(Quantity), ctx.TextOf(count), nameof(G.StateOfAffairs)),
    };

    /// <summary>
    /// Two effects joined by "and". "It gains "you can't lose the game and your opponents can't win the game"" (The Book of Exalted
    /// Deeds): where the first ends inside a quotation, the "and" is the quoted ability's, and joins what that ability does.
    /// </summary>
    static Effect Joined(string first, Effect one, Effect also) =>
        first.Count(x => x == '"') % 2 == 1 && InQuoted(one, also) is { } quoted ? quoted : Seq(one, also);

    static Effect InQuoted(Effect one, Effect also) => one switch
    {
        Sequence { Steps: [.., var last] } steps when InQuoted(last, also) is { } whole => new Sequence([.. steps.Steps.SkipLast(1), whole]),
        GrantAbility { Ability: { } ability } grant when WithAlso(ability, also) is { } whole => grant with { Ability = whole },
        CreateEmblem { Ability: { } ability } emblem when WithAlso(ability, also) is { } whole => emblem with { Ability = whole },
        _ => null,
    };

    static Ability WithAlso(Ability ability, Effect also) => ability switch
    {
        StaticAbility stated => stated with { Effect = Seq(stated.Effect, also) },
        TriggeredAbility triggered => triggered with { Effect = Seq(triggered.Effect, also) },
        ActivatedAbility activated => activated with { Effect = Seq(activated.Effect, also) },
        _ => null,
    };
}
