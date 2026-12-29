using System.Collections.Immutable;

namespace MTGEngine.Tests;

public sealed class EngineRoundOneThousandFortyEightTests
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    static ObjectId Put(Game game, string name, PlayerId owner, Zone zone)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, name is "Swamp" or "Plains" or "Island" or "Mountain" or "Forest" ? Cards.Basic(name) : Cards.Named(name), owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        return id;
    }

    static Game Board(string[] mine, string[] theirs, IDecisionMaker first = null)
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Mountain"), 40));
        var game = GameExtensions.Started(deck, deck, first ?? new PassiveAgent(), new PassiveAgent(), 0);
        foreach (var player in new[] { P0, P1 })
            foreach (var card in game.State.Player(player).Hand.ToList())
                game.MoveToZone(card, Zone.Library);
        foreach (var name in mine)
            Put(game, name, P0, Zone.Battlefield);
        foreach (var name in theirs)
            Put(game, name, P1, Zone.Battlefield);
        // (Blood Crypt came in tapped, 2 life not paid.)
        foreach (var tapped in game.State.Battlefield.Where(x => x.Tapped).ToList())
            game.Emit(new Untapped(tapped.Id));
        game.Emit(new TurnBegan(5, P0));
        game.Emit(new SummoningSicknessCleared(P0));
        game.Emit(new SummoningSicknessCleared(P1));
        game.Emit(new StepBegan(Step.Main1, P0));
        game.Emit(new PriorityGiven(P0));
        return game;
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
    }

    /// <summary>Says yes to everything, keeping each question.</summary>
    sealed class Willing : IDecisionMaker
    {
        public readonly List<string> Asked = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is YesNo asked)
                Asked.Add(asked.Prompt);
            return decision is ChooseTargets targets ? DecisionResponse.Of(targets.Candidates.Take(Math.Max(1, targets.Min))) : new DecisionResponse(Yes: true);
        }
    }

    // User report 20261229-155344: Treetop Sentries asked whether to forage with no Food and an empty graveyard. "You may blight 1" and "you may collect evidence 4" likewise.
    [Theory]
    [InlineData("Treetop Sentries", 2, false), InlineData("Treetop Sentries", 3, true)]
    [InlineData("Surveillance Monitor", 1, false), InlineData("Surveillance Monitor", 2, true)]
    [InlineData("Boggart Mischief", 0, false)]
    public void What_cant_be_done_is_not_offered(string card, int buried, bool offered)
    {
        var me = new Willing();
        var game = Board([], [], me);
        foreach (var _ in Enumerable.Range(0, buried))
            Put(game, "Hill Giant", P0, Zone.Graveyard);
        var (hand, field) = (game.State.Player(P0).Hand.Count, game.State.Battlefield.Count());
        // (Hill Giant has mana value 4, so evidence 4 takes one: a card of mana value 2 stands in for too little.)
        if (card == "Surveillance Monitor" && !offered)
        {
            foreach (var id in game.State.Player(P0).ZoneList(Zone.Graveyard).ToList())
                game.MoveToZone(id, Zone.Library);
            Put(game, "Grizzly Bears", P0, Zone.Graveyard);
        }
        var before = game.State.Player(P0).ZoneList(Zone.Graveyard).Count;
        Put(game, card, P0, Zone.Battlefield);
        Settle(game);
        Assert.Equal(offered, me.Asked.Count > 0);
        Assert.Equal(offered, game.State.Player(P0).ZoneList(Zone.Graveyard).Count < before);
        if (!offered)
            Assert.Equal((hand, field + 1), (game.State.Player(P0).Hand.Count, game.State.Battlefield.Count()));
    }

    [Fact]
    public void Blight_is_offered_with_a_creature_and_foraging_with_a_food()
    {
        var me = new Willing();
        var game = Board(["Hill Giant"], [], me);
        Put(game, "Boggart Mischief", P0, Zone.Battlefield);
        Settle(game);
        Assert.Single(me.Asked);
        var fed = new Willing();
        game = Board(["Gilded Goose"], [], fed);
        Settle(game);
        fed.Asked.Clear();
        Put(game, "Treetop Sentries", P0, Zone.Battlefield);
        Settle(game);
        Assert.NotEmpty(fed.Asked);
        Assert.Single(game.State.Player(P0).Hand);
    }
}
