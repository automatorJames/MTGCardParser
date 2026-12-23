namespace MTGRulesIR.Lowering;

/// <summary>What is done with cards: played from exile, searched for, and put here and there.</summary>
public sealed partial class Lowerer
{
    /// <summary>"This card from your graveyard": the card itself, wherever the ability is used from. Anything else as it is read.</summary>
    Selector ItselfOr(object moved, object resolved, LoweringContext ctx) =>
        resolved is G.PermanentFromZone fromZone && LowerAs<Selector>(fromZone.Card, ctx) is { } itself and not ObjectSelector
            ? itself
            : LowerAs<Selector>(moved, ctx);

    void RegisterCardsMoved()
    {
        Rule<G.LookAndPlay>((g, ctx) =>
        {
            var play = LowerAs<Effect>(g.Play, ctx);
            var steps = play is Sequence several ? several.Steps : [play];
            var you = new PlayerSelector(PlayerKind.You);
            return steps[0] is PlayCard { Card: { } card }
                ? new Sequence([new Optional(new LookAt(you, card, AnyTime: true), you), .. steps.Select(x => new Optional(x, you))])
                : Opaque(typeof(Effect), ctx.TextOf(g), nameof(G.LookAndPlay));
        });

        Rule<G.CardOfEachKindInZone>((g, ctx) =>
        {
            var zone = ZoneOf(g.Zone, ctx);
            Selector One(G.SingleCardOfKind one) =>
                new ObjectSelector(Quantifier.Count, FilterOf(ctx, qualifiers: one.Kind) with { Kinds = [Kind("card")], Zone = zone }, Count: new Fixed(1), UpTo: true);
            return new Union([One(g.First), One(g.Second)], Connective.AndOr);
        });

        Rule<G.ByPayingOther>((g, ctx) =>
        {
            var manaValue = new CharacteristicOf(new Reference(null, "it"), "ManaValue");
            return g.Payment switch
            {
                G.InsteadOfMana.LifeEqualToManaValue => new PayLife(manaValue),
                G.InsteadOfMana.EnergyEqualToManaValue => new PayEnergy(manaValue),
                _ => new ActionCost(new Discard(new PlayerSelector(PlayerKind.You), new Fixed(1))),
            };
        });

        Rule<G.TopCardsEqualTo>((g, ctx) => TopOfLibrary(LowerAs<Quantity>(g.Amount, ctx), LowerAs<Selector>(g.Whose, ctx)));
        Rule<G.EqualTopCards>((g, ctx) => TopOfLibrary(LowerAs<Quantity>(g.Amount, ctx), LowerAs<Selector>(g.Whose, ctx)));

        // "Put one of those cards into your hand, one into your graveyard, and one on the bottom of your library."
        Rule<G.PutOneEach>((g, ctx) =>
        {
            ObjectSelector One() => new(Quantifier.Count, new ObjectFilter([Kind("card")], With: [new Related(Relation.Among, new Reference(null, "those cards"))]), Count: new Fixed(1));
            return new Sequence(
            [
                new ChangeZone(One(), ZoneOf(g.First, ctx)),
                new ChangeZone(One(), ZoneOf(g.Second, ctx)),
                new ChangeZone(One(), ZoneOf(g.Third, ctx)),
            ]);
        });

        Rule<G.FlashIfTargets>((g, ctx) => new StaticAbility(new CastAsThoughFlash(new Self()), While: new WouldTarget(LowerAs<Selector>(g.Targeted, ctx))));
        Rule<G.FromAmongOwned>((g, ctx) => new Related(Relation.Among, LowerAs<Selector>(g.Cards, ctx)));
    }
}
