namespace MTGRulesIR.Lowering;

/// <summary>What the last round of general rules added: what is done the same way with other things, who is told apart by what they did, and groups on the stack.</summary>
public sealed partial class Lowerer
{
    // "… the active player has controlled continuously since the beginning of the turn": that player's.
    ObjectFilter Held(ObjectFilter filter, G.HeldSinceTurnBegan held) => held is null ? filter : filter with { Controller = new Controlled(Player(held.Holder), "Control") };

    void RegisterLastRound()
    {
        var eachPlayer = new PlayerSelector(PlayerKind.EachPlayer);
        // Each player keeps as many as the one with the fewest has, and gives up the rest.
        Effect KeepAsManyAsFewest(Term kind)
        {
            ObjectFilter Theirs(Selector whose) => kind.Value == "Card"
                ? new ObjectFilter(Kinds: [kind], Zone: new ZoneRef(nameof(Zone.Hand), whose))
                : new ObjectFilter(Kinds: [kind], Controller: new Controlled(whose, "Control"));
            var kept = new ChooseEffect(eachPlayer, From: [new ObjectSelector(Quantifier.Count, Theirs(new Reference(null, "they")),
                Count: new Extreme("Count", new ObjectSelector(Quantifier.All, Theirs(new PlayerSelector(PlayerKind.ThatPlayer))), "Least"))]);
            var rest = new ObjectSelector(Quantifier.Rest, null);
            return new Sequence([kept, kind.Value == "Card" ? new Discard(eachPlayer, new Special("All"),
                new ObjectFilter(With: [new Related(Relation.Among, new ObjectSelector(Quantifier.Rest, new ObjectFilter(Kinds: [kind])))])) : new Sacrifice(eachPlayer, rest)]);
        }
        Rule<G.ChooseAsManyAsFewest>((g, ctx) => ctx.TextOf(g.Kind) == ctx.TextOf(g.Again) && TermsOf(g.Kind, ctx) is [{ } kind]
            ? KeepAsManyAsFewest(kind) : Opaque(typeof(Effect), ctx.TextOf(g), nameof(G.ChooseAsManyAsFewest)));
        Rule<G.TheSameWayToo>((g, ctx) =>
        {
            var said = ctx.TextOf(g) ?? "";
            var (cards, others) = (said.IndexOf(" cards", StringComparison.OrdinalIgnoreCase), g.Kind is null ? -1 : said.IndexOf(ctx.TextOf(g.Kind), StringComparison.OrdinalIgnoreCase));
            if (g.Kind is null)
                return KeepAsManyAsFewest(Kind("card"));
            if (TermsOf(g.Kind, ctx) is not [{ } kind] || cards < 0)
                return Opaque(typeof(Effect), said, nameof(G.TheSameWayToo));
            Effect[] both = [KeepAsManyAsFewest(Kind("card")), KeepAsManyAsFewest(kind)];
            return new Sequence(cards < others ? both : [both[1], both[0]]);
        });

        // "Choose a counter on target permanent. Put an additional counter of that kind on that permanent."
        Rule<G.ChooseCounterOn>((g, ctx) => new ChooseEffect(new PlayerSelector(PlayerKind.You), Kinds: ["CounterKind"],
            From: [LowerAs<Selector>(g.On, ctx) is ObjectSelector { Quantifier: Quantifier.Any } any ? any with { Quantifier = Quantifier.All } : LowerAs<Selector>(g.On, ctx)]));
        Rule<G.CounterOfThatKind>((g, ctx) => new PutCounters(LowerAs<Selector>(g.On, ctx), new CounterSpec("OfTheChosenKind", new Fixed(1), false, null, null)));
        Rule<G.ExileFromPlayAndGraveyards>((g, ctx) =>
        {
            if (ctx.TextOf(g.Again) is not { } again || ctx.TextOf(g.Kind) is not { } kind || !kind.StartsWith(again, StringComparison.OrdinalIgnoreCase))
                return Opaque(typeof(Effect), ctx.TextOf(g), nameof(G.ExileFromPlayAndGraveyards));
            var count = LowerAs<Quantity>(g.Count, ctx);
            var inPlay = FilterOf(ctx, kinds: g.Kind) with { Zone = new ZoneRef(nameof(Zone.Battlefield)) };
            var cards = FilterOf(ctx, qualifiers: g.Again) with { Kinds = [Kind("card")], Zone = new ZoneRef(nameof(Zone.Graveyard)) };
            return new Exile(new Union([new ObjectSelector(Quantifier.Target, inPlay, Count: count, UpTo: true, Other: g.Other),
                new ObjectSelector(Quantifier.Target, cards, Count: count, UpTo: true)], ctx.TextOf(g)?.Contains(" battlefield or ", StringComparison.OrdinalIgnoreCase) == true ? Connective.Or : Connective.AndOr));
        });
        Rule<G.UnlessRevealedOrControl>((g, ctx) => new And([
            new OutcomeCondition(new PlayerSelector(PlayerKind.You), "DidNot"),
            new Controls(new PlayerSelector(PlayerKind.You), new ObjectSelector(Quantifier.Any, FilterOf(ctx, kinds: g.Controlled)), Negated: true)]));
        Rule<G.UsesToughnessToCrew>((g, ctx) => g.Use == G.ToughnessUse.Stations ? new StationsByToughness(ctx.Subject ?? new Self())
            : new CrewsUsingToughness(ctx.Subject ?? new Self(), g.Use.ToString()));

        // "Target creature card with mana value x from exile exiled with this creature" (SaidOtherwise).
        Rule<G.ExiledWithSource>((g, ctx) => new Related(Relation.ExiledWith, LowerAs<Selector>(g.Source, ctx)));
        Rule<G.CountersRemainOn>((g, ctx) => new KeepsCounters(new Self()));
        Rule<G.ReselectAttacked>((g, ctx) => new ReselectAttack(LowerAs<Selector>(g.Attacker, ctx)));

        // "Target player who lost life this turn".
        Rule<G.WhoClause>((g, ctx) => PlayerRelativeOf(g.Which, ctx));
        Rule<G.PlayersWhoseCoin>((g, ctx) => Player(g.Player) is { Kind: PlayerKind.EachPlayer }
            ? new ObjectSelector(Quantifier.Each, new ObjectFilter(Kinds: [Kind("player")], With: [new Satisfying(new OutcomeCondition(new Reference(null, "who"),
                ctx.TextOf(g)?.EndsWith("tails", StringComparison.OrdinalIgnoreCase) == true ? nameof(G.OutcomeResult.LostFlip) : nameof(G.OutcomeResult.WonFlip)))]))
            : Opaque(typeof(Selector), ctx.TextOf(g), nameof(G.PlayersWhoseCoin)));
        Rule<G.CounterAll>((g, ctx) => new CounterSpell(new ObjectSelector(Quantifier.All,
            FilterOf(ctx, controller: g.Controller) with { Kinds = [Kind(ctx.TextOf(g)?.Contains("counter all abilities", StringComparison.OrdinalIgnoreCase) == true ? "ActivatedOrTriggeredAbility" : "spell")] })));

        // "If you both own and control vanille and a creature named fang, …, you may pay …. If you do, exile them, then meld them into …".
        Rule<G.OwnAndControlBoth>((g, ctx) =>
        {
            if (Lower(g.Partner, ctx) is not Named named)
                return Opaque(typeof(Condition), ctx.TextOf(g), nameof(G.OwnAndControlBoth));
            var you = new PlayerSelector(PlayerKind.You);
            var both = new Controlled(you, "BothOwnAndControl");
            return new And([
                new Controls(you, new ObjectSelector(Quantifier.Any, new ObjectFilter(Controller: both, With: [new Related(Relation.Is, new Self())]))),
                new Controls(you, new ObjectSelector(Quantifier.Any, new ObjectFilter(Kinds: [Kind(g.PartnerKind)], Controller: both, With: [named])))]);
        });
    }
}
