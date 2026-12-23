namespace MTGRulesIR.Lowering;

/// <summary>What is done: what is chosen, moved, distributed and paid for, and by whom of the players an effect just asked something of.</summary>
public sealed partial class Lowerer
{
    void RegisterWhatIsDone()
    {
        // What mana may be spent on.
        Rule<G.YourCommander>((g, ctx) => new ObjectSelector(Quantifier.Any, new ObjectFilter(Kinds: [Kind("spell")], Qualifiers: [Q("Commander", nameof(G.PermanentDesignation))])));
        Rule<G.PayCostContainingUse>((g, ctx) => g.Symbol.Items.Select(SymbolText).ToList() is ["{c}"]
            ? new Playable("PayCostWithColorless", null)
            : g.Symbol.Items.Select(SymbolText).ToList() is ["{x}"] ? new Playable("PayCostWithX", null)
            : Opaque(typeof(Effect), ctx.TextOf(g), nameof(G.PayCostContainingUse)));

        // Until what.
        Rule<G.UntilAnotherExiled>((g, ctx) => new UntilPhase(new PhaseRef("AnotherExiledWithThis")));

        Rule<G.ExchangeZones>((g, ctx) => new ExchangeZones(Actor(ctx), g.First.ToString(), g.Second.ToString()));
        Rule<G.OwnersShuffleIn>((g, ctx) => new ShuffleInto(LowerAs<Selector>(g.Cards, ctx), new ZoneRef("Library", new PlayerSelector(PlayerKind.OwnerOf, new Reference(null, "those cards")))));
        // "Draw cards and lose life equal to …": counted once, before either is done.
        Rule<G.TwoAlike>((g, ctx) =>
        {
            // "Each player loses life and discards cards equal to the number of permanents they control but don't own": each by their own count.
            if (Actor(ctx) is PlayerSelector { Kind: PlayerKind.EachPlayer or PlayerKind.EachOpponent } each)
            {
                var previous = ctx.Subject;
                ctx.Subject = new PlayerSelector(PlayerKind.ThatPlayer);
                try { return new PlayerDoes(each, Both()); }
                finally { ctx.Subject = previous; }
            }
            return Both();
            Effect Done(G.TalliedAction action) => action switch
            {
                G.TalliedAction.Draw => new Draw(Actor(ctx), new Variable("X")),
                G.TalliedAction.LoseLife => new LoseLife(Actor(ctx), new Variable("X")),
                G.TalliedAction.GainLife => new GainLife(Actor(ctx), new Variable("X")),
                G.TalliedAction.Discard => new Discard(Actor(ctx), new Variable("X")),
                _ => new Mill(Actor(ctx), new Variable("X")),
            };
            Effect Both() => new LetVariable(new Sequence([Done(g.First), Done(g.Second)]), "X", LowerAs<Quantity>(g.Amount, ctx));
        });
        Rule<G.ThatPlayerOrController>((g, ctx) => new Union([new Reference(null, "that player"), new PlayerSelector(PlayerKind.ControllerOf, new Reference(null, "that permanent"))], Connective.Or));
        Rule<G.CastOnlySoMany>((g, ctx) => new CantPlay(new PlayerSelector(PlayerKind.You), "Cast", new ObjectSelector(Quantifier.All, new ObjectFilter(Kinds: [Kind("spell")])),
            MoreThan: QuantityOf(g.Count), Duration: new ThisTurn()));
        Rule<G.RollAndAdd>((g, ctx) => new RollDice(Actor(ctx), QuantityOf(g.Count), g.Die.Faces, Modifier: LowerAs<Quantity>(g.Added, ctx)));
        Rule<G.SearchForXCards>((g, ctx) => ZoneOf(g.Library, ctx) is { Zone: "Library", Owner: { } owner }
            ? new SearchLibrary(owner, "Library", [new ObjectSelector(Quantifier.Count, new ObjectFilter(Zone: new ZoneRef("Library")), Count: LowerAs<Quantity>(g.Amount, ctx), UpTo: g.UpTo)],
                Ending: new Exile(new ObjectSelector(Quantifier.Those, new ObjectFilter(Kinds: [Kind("card")], Qualifiers: [Q(Provenance.Found)]))), By: new PlayerSelector(PlayerKind.You))
            : new OpaqueEffect(ctx.TextOf(g), nameof(G.SearchForXCards)));
        // What is moved.
        Rule<G.BottomCardOfLibrary>((g, ctx) => new ObjectSelector(Quantifier.Count, new ObjectFilter(Kinds: [Kind("card")], Qualifiers: [Q(Position.Bottom)], Zone: new ZoneRef("Library", LowerAs<Selector>(g.Owner, ctx))), Count: new Fixed(1)));
        // "A land card or elf card from your graveyard": each kind with the words before it.
        Rule<G.CardOfEitherKind>((g, ctx) =>
        {
            QualifiedKind Alternative(G.QualifierRun run) => FilterOf(ctx, qualifiers: run) is { Qualifiers: { Count: > 0 } words, With: null or { Count: 0 } } && words[^1] is { Negated: false } last
                ? new QualifiedKind(new Term(last.Quality, last.Vocabulary), words.SkipLast(1).ToList())
                : new QualifiedKind(new Term(ctx.TextOf(run), null), [Opaque(typeof(Qualifier), ctx.TextOf(run), nameof(G.CardOfEitherKind)) as Qualifier]);
            List<Predicate> with = [Alternative(g.First), Alternative(g.Second)];
            return g.Place.GetResolvedValue() is G.PlayersZone zone
                ? new ObjectSelector(Quantifier.Any, new ObjectFilter(Kinds: [Kind("card")], With: with, Zone: ZoneOf(zone, ctx)))
                : new ObjectSelector(Quantifier.Count, new ObjectFilter(Kinds: [Kind("card")], With: [.. with, new Related(Relation.Among, LowerAs<Selector>(g.Place, ctx))]), Count: new Fixed(1));
        });
        Rule<G.TheTopCards>((g, ctx) => TopOfLibrary(g.Quantity is { } many ? QuantityOf(many) : new Fixed(1), Actor(ctx)));
        Rule<G.AllOfThem>((g, ctx) => FilterOf(ctx, narrowing: [g.With]) is var narrowed ? new ObjectSelector(Quantifier.All, narrowed with { Kinds = [Kind("card")],
            With = [.. narrowed.With ?? [], new Related(Relation.Among, new Reference(null, "them"))] }) : null);
        Rule<G.ThingsTogether>((g, ctx) => new Union([LowerAs<Selector>(g.First, ctx), LowerAs<Selector>(g.Second, ctx)], Connective.And));
        Rule<G.OneOfTheThings>((g, ctx) => LowerAs<Selector>(g.GetResolvedValue(), ctx));
        Rule<G.WholeGraveyard>((g, ctx) => new ObjectSelector(Quantifier.All, new ObjectFilter(Kinds: [Kind("card")],
            Zone: new ZoneRef("Graveyard", g.Whose is null or G.Whose.All ? new PlayerSelector(PlayerKind.EachPlayer) : PlayerOf(g.Whose.Value)))));
        Rule<G.CardsOfHand>((g, ctx) => new ObjectSelector(Quantifier.All, new ObjectFilter(Kinds: [Kind("card")], Zone: ZoneOf(g.Zone, ctx))));
        Rule<G.JustOne>((g, ctx) => new ObjectSelector(Quantifier.Count, new ObjectFilter(Kinds: [Kind("card")], With: [new Related(Relation.Among, new Reference(null, "them"))]), Count: new Fixed(1)));
        Rule<G.TheCardOfKind>((g, ctx) => new ObjectSelector(Quantifier.Those, FilterOf(ctx, qualifiers: g.Qualifiers) with { Kinds = [Kind("card")] }));
        // "Nonland permanents not chosen this way".
        Rule<G.NotThisWay>((g, ctx) => NotDoneThisWay(g.Action.ToString()));
        Rule<G.PerformsKeywordActionOn>((g, ctx) => new KeywordAction([new KeywordInstance(g.Action.ToString())], Objects: LowerAs<Selector>(g.Object, ctx)));
        Rule<G.ThatWereAttached>((g, ctx) => new ObjectSelector(Quantifier.All, FilterOf(ctx, kinds: g.Kinds) is var filter ? filter with { With = [.. filter.With ?? [], new Related(Relation.AttachedTo, LowerAs<Selector>(g.Host, ctx))] } : null));
        Rule<G.RandomCardFromAmong>((g, ctx) =>
        {
            var filter = FilterOf(ctx, qualifiers: g.Qualifiers) with { Kinds = [Kind("card")] };
            return new ObjectSelector(Quantifier.Count, filter with { Qualifiers = [.. filter.Qualifiers ?? [], Q(Manner.AtRandom)], With = [.. filter.With ?? [], new Related(Relation.Among, LowerAs<Selector>(g.Among, ctx))] }, Count: new Fixed(1));
        });
    }
}
