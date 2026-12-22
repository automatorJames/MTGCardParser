namespace MTGEngine.Tests;

/// <summary>Cards whose glyph says itself what its clause means (ICardSpecific): in other words, or as IR in the glyph's class.</summary>
public sealed class CardSpecificMeaningTests
{
    static readonly PlayerId P0 = new(0);

    /// <summary>Picks "Elf" where a type is chosen.</summary>
    sealed class PicksElf : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Max)),
            ChooseOne one => new DecisionResponse(Math.Max(0, one.Options.IndexOf("Elf"))),
            YesNo => new DecisionResponse(Yes: true),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
    }

    static Game Start()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 40)), Cards.DeckOf("B", (Cards.Basic("Plains"), 40)), new PicksElf(), new PicksElf(), 0);
        game.Emit(new TurnBegan(1, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static ObjectId Put(Game game, CardDefinition card, int owner, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, new(owner), new(owner), Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, new(owner), position: 0);
        return id;
    }

    static void Cast(Game game, string card)
    {
        var id = Put(game, Cards.Named(card), 0, Zone.Hand);
        foreach (var color in new[] { Color.White, Color.Blue, Color.Black, Color.Red, Color.Green })
            game.Emit(new ManaAdded(P0, color, 6));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == id), P0);
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
    }

    /// <summary>"Choose a creature type. Destroy all creatures that aren't of the chosen type.": the second sentence is IR in the glyph, the first is read.</summary>
    [Theory]
    [InlineData("Kindred Judgment")]
    [InlineData("Kindred Dominance")]
    public void The_type_chosen_in_the_sentence_before_is_the_one_that_stays(string card)
    {
        var game = Start();
        ObjectId elf = Put(game, Cards.Vanilla("Elf", "{G}", 1, 1, "Elf"), 1), bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2, "Bear"), 0);
        Cast(game, card);
        Assert.Contains(game.State.Battlefield, x => x.Id == elf);
        Assert.DoesNotContain(game.State.Battlefield, x => x.Id == bear);
    }

    /// <summary>One entry for each card with the clause.</summary>
    [Theory]
    [InlineData("Raise the Draugr")]
    [InlineData("Unbury")]
    [InlineData("Return from Extinction")]
    public void A_clause_that_several_cards_share_has_one_meaning(string card) =>
        Assert.Contains(NodesOf(card), x => x is MTGRulesIR.Model.SharesCharacteristic or MTGRulesIR.Model.ShareAspect);

    /// <summary>"Create a token that's a copy of enchanted creature, except the token is 1/1", read as "except it's 1/1".</summary>
    [Theory]
    [InlineData("Endless Evil")]
    [InlineData("The Flux")]
    public void Other_words_leave_nothing_unread(string card) =>
        Assert.DoesNotContain(NodesOf(card), x => x is MTGRulesIR.Model.IOpaque);

    static IEnumerable<MTGRulesIR.Model.IrNode> NodesOf(string card) =>
        Cards.Named(card).Abilities.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes);
}
