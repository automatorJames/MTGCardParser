namespace MTGRulesIR.Lowering;

/// <summary>What has happened, as a condition: by the effect just described, in the turn, and to where a permanent came from.</summary>
public sealed partial class Lowerer
{
    void RegisterWhatHappened()
    {
        var you = new PlayerSelector(PlayerKind.You);
        Condition Unread(Glyph glyph, LoweringContext ctx) => (Condition)Opaque(typeof(Condition), ctx.TextOf(glyph), glyph.GetType().Name);
        Rule<G.OneOrMoreOfThem>((g, ctx) => LowerAs<Selector>(g.Group, ctx));
        // "It entered from your graveyard or you cast it from your graveyard."
        Rule<G.EnteredOrCastFrom>((g, ctx) =>
        {
            var (who, cast) = (LowerAs<Selector>(g.Who, ctx), ZoneOf(g.CastFrom, ctx));
            var entered = g.EnteredFrom is null ? cast : ZoneOf(g.EnteredFrom, ctx);
            var from = entered switch
            {
                { Zone: "Graveyard", Owner: PlayerSelector { Kind: PlayerKind.You } } => "EntersFromYourGraveyard",
                { Zone: "Graveyard" } => "EntersFromAGraveyard",
                { Zone: "Library", Owner: PlayerSelector { Kind: PlayerKind.You } } => "EntersFromYourLibrary",
                { Zone: "Exile" } => "EntersFromExile",
                _ => null,
            };
            return from is null
                ? Unread(g, ctx)
                : new Or([
                    new Happened(new ObjectEvent(who, [from]), nameof(EventSpan.ThisWay)),
                    new WasCast(who, ctx.TextOf(g)?.Contains("you cast") == true ? you : null, cast)]);
        });
        Rule<G.CountedThisWay>((g, ctx) =>
        {
            var filter = FilterOf(ctx, kinds: g.Kind.GetResolvedValue() is G.CardsNoun ? null : g.Kind, qualifiers: g.Qualifiers);
            if (g.Kind.GetResolvedValue() is G.CardsNoun)
                filter = filter with { Kinds = [Kind("card")] };
            var affected = new CountOf(new ObjectSelector(Quantifier.Those, filter with { Qualifiers = [.. filter.Qualifiers ?? [], Q(g.Action + "ThisWay", "AffectedThisWay")] }));
            return g.Count.GetResolvedValue() is G.AtLeastCount least
                ? new CompareCount(affected, Comparison.GreaterOrEqual, QuantityOf(least.Count))
                : new CompareCount(affected, Comparison.Equal, new Fixed(0));
        });
        Rule<G.APermanentsAbility>((g, ctx) => new ObjectSelector(Quantifier.Any, new ObjectFilter(
            Kinds: [Kind(ObjectKind.Ability)],
            With: [new Related(Relation.AbilityOf, LowerAs<Selector>(g.Permanent, ctx))])));
        Rule<G.OnceControlled>((g, ctx) => new ObjectSelector(Quantifier.Any, FilterOf(ctx, kinds: g.Kind) with { Controller = new Controlled(Player(g.Controller)) }));
        Rule<G.NarrowedCard>((g, ctx) => new ObjectSelector(Quantifier.Any, FilterOf(ctx, qualifiers: g.Qualifiers, narrowing: [g.Narrowed]) with { Kinds = [Kind("card")] }));
        // "A permanent you controlled or a token was destroyed this way": either is asked about by itself (see ActedOnThisWay).
        Rule<G.EitherThing>((g, ctx) => new Union([LowerAs<Selector>(g.First, ctx), LowerAs<Selector>(g.Second, ctx)], Connective.Or));
        Rule<G.HasntPlayedIt>((g, ctx) => new IsInZone(LowerAs<Selector>(g.Card, ctx), new ZoneRef("Exile")));
        Rule<G.ThisSpellIs>((g, ctx) => new Self());
        Rule<G.IsNthSpell>((g, ctx) =>
        {
            var spell = LowerAs<Selector>(g.Subject, ctx);
            var kind = FilterOf(ctx, qualifiers: (g.Spell.GetResolvedValue() as G.QualifiedSpellNoun)?.Qualifiers);
            // "The first spell you've cast this game": no other before it.
            if (g.ThisGame)
                return g.Ordinal == G.SpellOrdinal.First && g.Spell.GetResolvedValue() is G.SpellNoun
                    ? new Not(new Happened(new PlayerAction(you, nameof(G.PastPlayerAction.Cast), new ObjectSelector(Quantifier.Any, new ObjectFilter(Kinds: [Kind("spell")]), Other: true)), "ThisGame"))
                    : Unread(g, ctx);
            return new IsKind(spell, [], Qualified: kind with { Kinds = null, Qualifiers = [Q(g.Ordinal), .. kind.Qualifiers ?? []] });
        });
        Rule<G.ManaNotSpent>((g, ctx) => g.Mana.GetResolvedValue() is G.ManaCostNot cost
            ? cost.Cost.Items is [var symbol] ? new Not(new ManaSpent(new Fixed(1), LowerAs<Selector>(g.Use, ctx), ColorOf(SymbolText(symbol)))) : Unread(g, ctx)
            : new ManaSpent(new Fixed(0), LowerAs<Selector>(g.Use, ctx), "Colored", Exactly: true));
        Rule<G.CharacteristicAgainst>((g, ctx) => new CompareCount(
            new CharacteristicOf(LowerAs<Selector>(g.Object, ctx), g.Characteristic.ToString()),
            g.Comparison == G.Comparison.Greater ? Comparison.Greater : Comparison.Less,
            new CharacteristicOf(LowerAs<Selector>(g.Other, ctx), (g.OtherCharacteristic ?? g.Characteristic).ToString())));
        Rule<G.ControlsManyMore>((g, ctx) =>
        {
            CountOf Held(Selector player) => new(new ObjectSelector(Quantifier.All, FilterOf(ctx, kinds: g.Kind) with { Controller = new Controlled(player) }));
            return new CompareCount(Held(Player(g.Player)), Comparison.GreaterOrEqual, new Arithmetic(Held(you), "Plus", QuantityOf(g.Margin)));
        });
        Rule<G.IsOnTheBattlefield>((g, ctx) => new IsInZone(LowerAs<Selector>(g.Subject, ctx), new ZoneRef("Battlefield")));
        Rule<G.ExcessDamageDealtTo>((g, ctx) =>
        {
            var excess = new CompareCount(new AmountThisWay("ExcessDamage"), Comparison.GreaterOrEqual, new Fixed(1));
            return LowerAs<Selector>(g.What, ctx) switch
            {
                ObjectSelector { Filter: { Kinds: [{ Value: "Permanent" }], Qualifiers: null, With: null, Controller: null } } => excess,
                ObjectSelector { Filter: { Kinds: [var kind], Qualifiers: null, With: null, Controller: null } } => new And([excess, new ObjectIs(new Reference(null, "it"), [kind], Tense: "Was")]),
                _ => Unread(g, ctx),
            };
        });
        Rule<G.EitherIf>((g, ctx) => new Or([LowerAs<Condition>(g.First, ctx), LowerAs<Condition>(g.Second, ctx)]));
        Rule<G.DealsDamageToYouThisWay>((g, ctx) => new Happened(new ObjectEvent(LowerAs<Selector>(g.Source, ctx), ["DealtDamageToYou"]), nameof(EventSpan.ThisWay)));
        ObjectSelector YourGraveyard(ObjectFilter filter) => new(Quantifier.All, filter with { Kinds = [Kind("card")], Zone = new ZoneRef("Graveyard", you) });
        Rule<G.CardsInAllGraveyards>((g, ctx) => new CountCondition(
            new ObjectSelector(Quantifier.All, FilterOf(ctx, qualifiers: g.Qualifiers) with { Kinds = [Kind("card")], Zone = new ZoneRef("Graveyard", new PlayerSelector(PlayerKind.EachPlayer)) }),
            Comparison.GreaterOrEqual, QuantityOf(g.Count.Count)));
        Rule<G.InGraveyardUnder>((g, ctx) => new And([
            new IsInZone(new Self(), new ZoneRef("Graveyard", you)),
            new CompareCount(
                new CountOf(YourGraveyard(new ObjectFilter(Qualifiers: [Q(G.CardType.Creature)], With: [new Related(g.Directly ? Relation.DirectlyAbove : Relation.Above, new Self())]))),
                Comparison.GreaterOrEqual,
                g.Count.GetResolvedValue() is G.AtLeastCount least ? QuantityOf(least.Count) : new Fixed(1))]));
        Rule<G.IsOnlySuchCard>((g, ctx) => ZoneOf(g.Zone, ctx) is { } zone
            ? new And([
                new IsInZone(new Self(), zone),
                new CompareCount(new CountOf(new ObjectSelector(Quantifier.All, FilterOf(ctx, qualifiers: g.Qualifiers) with { Kinds = [Kind("card")], Zone = zone })), Comparison.Equal, new Fixed(1))])
            : Unread(g, ctx));
        Rule<G.CountedAsCast>((g, ctx) => LowerAs<Condition>(g.Counted, ctx));
        Rule<G.ControlsWhole>((g, ctx) => g.Whole == G.ControlledWhole.PermanentOfEachColor
            ? new CompareCount(
                new DistinctCount("Colors", new ObjectSelector(Quantifier.All, new ObjectFilter(Kinds: [Kind(ObjectKind.Permanent)], Controller: new Controlled(you)))),
                Comparison.GreaterOrEqual, new Fixed(5))
            : new Controls(you, new ObjectSelector(Quantifier.Each, new ObjectFilter(Kinds: [Kind(G.CardType.Creature)], With: [
                new HasExtreme("Power", "Greatest", new ObjectSelector(Quantifier.All, new ObjectFilter(Kinds: [Kind(G.CardType.Creature)], Zone: new ZoneRef("Battlefield"))))]))));
        Rule<G.PutCountersThisTurn>((g, ctx) => Lower(g.Counters, ctx) is CounterSpec counters
            ? new Happened(new EffectEvent(new PutCounters(LowerAs<Selector>(g.Holder, ctx), counters)), nameof(G.TurnSpan.ThisTurn))
            : Unread(g, ctx));
        Rule<G.CounterPutOnYours>((g, ctx) => Lower(g.Counters, ctx) is CounterSpec put && LowerAs<Selector>(g.Holder, ctx) is ObjectSelector { Filter: { } held } holder
            ? new Happened(new ObjectEvent(holder with { Filter = held with { Controller = new Controlled(you) } }, ["CountersPut"], Counters: put), nameof(G.TurnSpan.ThisTurn))
            : Unread(g, ctx));
        Rule<G.HasDealtDamage>((g, ctx) => new CompareCount(new DamageOrLifeTotal("Damage", "Dealt", When: "ThisTurn", By: LowerAs<Selector>(g.Source, ctx)), Comparison.GreaterOrEqual, QuantityOf(g.Amount)));
        Rule<G.WasCastUsing>((g, ctx) => new WasCastWith(LowerAs<Selector>(g.Spell, ctx), g.Keyword == G.Keyword.Warp ? "Warped" : g.Keyword.ToString()));
        Rule<G.TopCardIsColor>((g, ctx) => new ObjectIs(LowerAs<Selector>(g.Card, ctx), [Kind(g.Color)], Tense: "Is"));
        Rule<G.TheCard>((g, ctx) => new ObjectSelector(Quantifier.Those, new ObjectFilter(Kinds: [Kind("card")])));
        Rule<G.ItIsOfChosenType>((g, ctx) => new IsKind(LowerAs<Selector>(g.Card, ctx), [Kind("card")], Qualified: FilterOf(ctx, narrowing: [g.Chosen])));
        Rule<G.AnotherIsAttached>((g, ctx) => new ThereAre(new ObjectSelector(Quantifier.Any,
            FilterOf(ctx, kinds: g.Kind) with { With = [new Related(Relation.AttachedTo, LowerAs<Selector>(g.Host, ctx))] }, Other: true)));
        Rule<G.WasAttachedToIt>((g, ctx) => LowerAs<Selector>(g.Attachment, ctx) is ObjectSelector { Filter: { } attached }
            ? new CountCondition(new ObjectSelector(Quantifier.All, attached with { With = [new Related(Relation.AttachedTo, LowerAs<Selector>(g.Host, ctx))] }), Comparison.GreaterOrEqual, new Fixed(1))
            : Unread(g, ctx));
        Rule<G.NotDeclaredAttacking>((g, ctx) => new ObjectIs(LowerAs<Selector>(g.Subject, ctx), [Kind(G.CombatState.Attacking)], true, "Is"));
        Rule<G.YouReturnedMany>((g, ctx) => LowerAs<Selector>(g.What, ctx) is ObjectSelector { Filter: { } returned }
            ? new CountCondition(
                new ObjectSelector(Quantifier.All, returned with { Qualifiers = [.. returned.Qualifiers ?? [], Q("ReturnedThisWay", "AffectedThisWay")] }), Comparison.GreaterOrEqual, QuantityOf(g.Count.Count))
            : Unread(g, ctx));
        Rule<G.ThisWayResult>((g, ctx) => g.Result switch
        {
            G.ThisWayWord.NoLifeWasLost => new CompareCount(new AmountThisWay("LifeLost"), Comparison.Equal, new Fixed(0)),
            G.ThisWayWord.YouLostLife => new CompareCount(new AmountThisWay("LifeLost"), Comparison.GreaterOrEqual, new Fixed(1)),
            G.ThisWayWord.NoCountersWereRemoved => new CompareCount(new CountOf(new ObjectSelector(Quantifier.Those, new ObjectFilter(Kinds: [Kind(ObjectKind.Counter)], Qualifiers: [Q("RemovedThisWay", nameof(AffectedThisWay))]))), Comparison.Equal, new Fixed(0)),
            G.ThisWayWord.YouDrew => new OutcomeCondition(you, "Did"),
            _ => new OutcomeCondition(you, "DidNot"),
        });
        Rule<G.TwoKindsThere>((g, ctx) => ZoneOf(g.Zone, ctx) is { } where
            ? new And([.. new[] { g.First, g.Second }.Select(type =>
                new ThereAre(new ObjectSelector(Quantifier.Any, new ObjectFilter(Kinds: [Kind("card")], Qualifiers: [Q(type)], Zone: where))))])
            : Unread(g, ctx));
        Rule<G.TurnDeedDone>((g, ctx) =>
        {
            const string turn = nameof(G.TurnSpan.ThisTurn);
            var loyalty = new Happened(new PlayerAction(you, nameof(G.TurnDeed.ActivatedLoyaltyAbility)), turn);
            return g.Deed switch
            {
                G.TurnDeed.GainedAndLostLife => new And([
                    new Happened(new PlayerAction(you, nameof(G.PastPlayerAction.GainedLife)), turn),
                    new Happened(new PlayerAction(you, nameof(G.PastPlayerAction.LostLife)), turn)]),
                G.TurnDeed.ActivatedLoyaltyAbility => loyalty,
                G.TurnDeed.ActivatedNoLoyaltyAbility => new Not(loyalty),
                G.TurnDeed.DrewMoreThanOneCard => new CompareCount(
                    new CountOf(new ObjectSelector(Quantifier.All, new ObjectFilter(Kinds: [Kind("card")], With: [new ActedOn(you, "Drawn")]))), Comparison.Greater, new Fixed(1)),
                _ => new Happened(new ObjectEvent(new ObjectSelector(Quantifier.Any, new ObjectFilter(Kinds: [Kind("card")])), ["IsPutIntoExile"]), turn),
            };
        });
    }
}
