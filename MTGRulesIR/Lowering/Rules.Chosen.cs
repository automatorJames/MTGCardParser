namespace MTGRulesIR.Lowering;

/// <summary>What was chosen, crafted with or held: "of the chosen quality", "used to craft it", "in all players' hands".</summary>
public sealed partial class Lowerer
{
    void RegisterChosen()
    {
        Rule<G.OfChosenQuality>((g, ctx) => g.Characteristic.ToString() switch
        {
            "ManaValue" => new OfChosen("OfTheChosenQuality", g.Having is G.HavingOrNot.Without),
            "Power" => new OfChosen("PowerOfTheChosenQuality", g.Having is G.HavingOrNot.Without),
            _ => Opaque(typeof(Predicate), ctx.TextOf(g), nameof(G.OfChosenQuality)),
        });
        Rule<G.CardsUsedToCraft>((g, ctx) => new ObjectSelector(ctx.TextOf(g)?.StartsWith("the ") == true ? Quantifier.All : Quantifier.Any,
            new ObjectFilter(Kinds: [Kind("card")], Qualifiers: g.CardType is { } type ? [new Qualifier(type.ToString())] : null, With: [new Related(Relation.UsedToCraft, new Self())], Zone: new ZoneRef(nameof(Zone.Exile)))));
        Rule<G.AmountBeyondAnother>((g, ctx) => new CompareCount(
            LowerAs<Quantity>(g.Measured, ctx),
            Beyond(g.Comparison, g.OrEqual),
            g.Against.GetResolvedValue() is G.Quantity number ? QuantityOf(number) : LowerAs<Quantity>(g.Against, ctx)));
        Rule<G.HadMoreThan>((g, ctx) =>
            new CompareCount(new CharacteristicOf(LowerAs<Selector>(g.Object, ctx), g.Characteristic.ToString()), Beyond(g.Comparison, false), LowerAs<Quantity>(g.Against, ctx)));
        Rule<G.FewerDoneThisWay>((g, ctx) =>
        {
            var filter = g.Kind.GetResolvedValue() is G.CardsNoun ? new ObjectFilter(Kinds: [Kind("card")]) : FilterOf(ctx, kinds: g.Kind);
            return new CompareCount(
                new CountOf(new ObjectSelector(Quantifier.Those, filter with { Qualifiers = [.. filter.Qualifiers ?? [], Q(g.Action + "ThisWay", "AffectedThisWay")] })),
                Comparison.Less,
                QuantityOf(g.Count));
        });
        Rule<G.AdditionalCastPayment>((g, ctx) => Lower(g.Payment, ctx) is PayCost { Cost: { } paid } ? paid : CostOf(Lower(g.Payment, ctx), g.Payment, ctx));
        Rule<G.ForetellUse>((g, ctx) => new Playable(nameof(UseVerb.PayKeywordCost), new ObjectSelector(Quantifier.All, new ObjectFilter(Kinds: [Kind(ObjectKind.Cost)], Qualifiers: [Q(G.Keyword.Foretell)]))));
        Rule<G.OnePlay>((g, ctx) => new Playable(g.Verb.ToString(), LowerAs<Selector>(g.What, ctx)));
        // "Once during each of your turns, you may play a land or cast a permanent spell from among cards in your graveyard that were put
        // there from your library this turn": how the card came there is said of each kind that may be played.
        Rule<G.OncePerTurnPlay>((g, ctx) =>
        {
            var you = new PlayerSelector(PlayerKind.You);
            var plays = LowerAll(g.Plays, ctx).Select(x => x as Playable).ToList();
            ZoneRef from = null;
            Selector among = null;
            Predicate arrived = null;
            switch (g.Source.GetResolvedValue())
            {
                case G.AmongThem those: among = LowerAs<Selector>(those.Cards, ctx); break;
                case G.AmongNew { Cards: { } cards }: from = new ZoneRef(nameof(Zone.Graveyard), you); arrived = Lower(cards.Arrived, ctx) as Predicate; break;
                default: from = ZoneOf(g.Source, ctx); break;
            }
            if (plays.Any(x => x?.What is not ObjectSelector) || from is null && among is null || g.Source.GetResolvedValue() is G.AmongNew && arrived is null)
                return Opaque(typeof(Ability), ctx.TextOf(g), nameof(G.OncePerTurnPlay));
            if (arrived is not null)
                plays = plays.Select(x => x.What is ObjectSelector { Filter: var filter } what ? x with { What = what with { Filter = (filter ?? new ObjectFilter()) with { With = [.. filter?.With ?? [], arrived] } } } : x).ToList();
            return new AbilityGroup([
                new StaticAbility(new MayPlayFrom(you, plays, from, g.Free == true, null, new DuringPhase(new PhaseRef("Turn", Whose: you)), Among: among)),
                new ActivationLimits([new Timing(nameof(TimingKind.OnceEachTurn))], ForCasting: true),
            ]);
        });
        Rule<G.SkipsExtraTurns>((g, ctx) => new StaticAbility(new Skip(Player(g.Player) is PlayerSelector { Kind: PlayerKind.AnyOpponent or PlayerKind.EachOpponent } ? new PlayerSelector(PlayerKind.EachOpponent) : new PlayerSelector(PlayerKind.EachPlayer), Event: "ExtraTurn")));
        Rule<G.LifePaidAsEntered>((g, ctx) => new Special("AmountPaidAsEntered"));
        Rule<G.DifferenceBetween>((g, ctx) =>
        {
            var first = LowerAs<Quantity>(g.First, ctx);
            return new Arithmetic(first, "Difference", g.Second.GetResolvedValue() is G.Characteristic other && first is CharacteristicOf { Of: var of }
                ? new CharacteristicOf(of, other.ToString())
                : LowerAs<Quantity>(g.Second, ctx));
        });
        Rule<G.InAllHands>((g, ctx) => new ObjectSelector(Quantifier.All, new ObjectFilter(Kinds: [Kind("card")], Zone: new ZoneRef(nameof(Zone.Hand), new PlayerSelector(PlayerKind.EachPlayer)))));
    }

    static Comparison Beyond(G.Comparison comparison, bool orEqual) => comparison == G.Comparison.Less
        ? orEqual ? Comparison.LessOrEqual : Comparison.Less
        : orEqual ? Comparison.GreaterOrEqual : Comparison.Greater;
}
