using System.Collections.Immutable;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round eight hundred and ninety-nine, from harness playtests. "Then put them back in any order" (Portent) let the
/// engine choose the order: the player now picks the card for the top, then the next, and so on (for the bottom, the
/// highest first). And "exile two cards from your graveyard" (Psychatog's cost) took the first two it found: which two is
/// the player's choice, as for any counted choice outside a library ("the top two" stays positional).
/// </summary>
public sealed class EngineRoundEightHundredNinetyNineTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Agent(Func<ChooseOne, int> one = null, Func<ChooseTargets, IEnumerable<TargetRef>> pick = null, bool shuffle = false) : IDecisionMaker
    {
        public List<Decision> Asked { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Asked.Add(decision);
            return decision switch
            {
                ChooseTargets targets when pick is not null && !targets.Prompt.StartsWith("Target", StringComparison.Ordinal) => DecisionResponse.Of(pick(targets)),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Where(x => x.IsPlayer && x.Player == targets.Player).DefaultIfEmpty(targets.Candidates[0]).Take(Math.Max(targets.Min, 1))),
                ChooseOne asked => new DecisionResponse(one?.Invoke(asked) ?? 0),
                YesNo => new DecisionResponse(Yes: shuffle),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
        }
    }

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Started(IDecisionMaker first)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), first, new Agent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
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

    /// <summary>Three named cards put on top of the player's library, A on top.</summary>
    static (ObjectId A, ObjectId B, ObjectId C) Stack(Game game)
    {
        var c = Put(game, Cards.Vanilla("Card C", "{3}", 3, 3), P0, Zone.Hand);
        var b = Put(game, Cards.Vanilla("Card B", "{2}", 2, 2), P0, Zone.Hand);
        var a = Put(game, Cards.Vanilla("Card A", "{1}", 1, 1), P0, Zone.Hand);
        foreach (var id in new[] { c, b, a })
            game.MoveToZone(id, Zone.Library, P0, position: 0);
        return (a, b, c);
    }

    // 1. Any order.

    [Fact]
    public void Portent_puts_the_three_cards_back_in_the_order_the_player_chooses()
    {
        // Top: C, then A, then B. Asked first among A, B, C ("Card C" is index 2), then among A, B (A is index 0).
        var agent = new Agent(one: asked => asked.Options.IndexOf("Card C") is >= 0 and var c && asked.Options.Count == 3 ? c : asked.Options.IndexOf("Card A") is >= 0 and var a ? a : 0);
        var game = Started(agent);
        var (a, b, c) = Stack(game);
        var portent = Put(game, Cards.Named("Portent"), P0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Blue, 1));
        game.Take(new CastSpell(portent), P0);
        Settle(game);
        Assert.Equal(new[] { c, a, b }, game.State.Player(P0).Library.Take(3));
        Assert.Equal(2, agent.Asked.OfType<ChooseOne>().Count(x => x.Prompt.Contains("library") || x.Prompt.Contains("under")));
    }

    [Fact]
    public void Portent_can_keep_the_order_as_it_was()
    {
        var agent = new Agent(one: asked => asked.Options.IndexOf("Card A") is >= 0 and var a ? a : asked.Options.IndexOf("Card B") is >= 0 and var b ? b : 0);
        var game = Started(agent);
        var (a, b, c) = Stack(game);
        var portent = Put(game, Cards.Named("Portent"), P0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Blue, 1));
        game.Take(new CastSpell(portent), P0);
        Settle(game);
        Assert.Equal(new[] { a, b, c }, game.State.Player(P0).Library.Take(3));
    }

    [Fact]
    public void Brainstorm_asks_the_order_of_the_two_cards_it_puts_back()
    {
        var agent = new Agent(one: asked => asked.Options.Count - 1);
        var game = Started(agent);
        Stack(game);
        var brainstorm = Put(game, Cards.Named("Brainstorm"), P0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Blue, 1));
        game.Take(new CastSpell(brainstorm), P0);
        Settle(game);
        Assert.Contains(agent.Asked.OfType<ChooseOne>(), x => x.Prompt.Contains("top of the library"));
    }

    // 2. Counted choices from a graveyard.

    [Fact]
    public void Psychatogs_exile_cost_takes_the_two_cards_the_player_picks()
    {
        ObjectId keepA = default, keepB = default;
        var agent = new Agent(pick: targets => targets.Candidates.Where(x => x.IsObject && x.Object != keepA && x.Object != keepB).Take(2));
        var game = Started(agent);
        var tog = Put(game, Cards.Named("Psychatog"), P0);
        keepA = Put(game, Cards.Vanilla("Keep A", "{1}", 1, 1), P0, Zone.Graveyard);
        keepB = Put(game, Cards.Vanilla("Keep B", "{1}", 1, 1), P0, Zone.Graveyard);
        var goA = Put(game, Cards.Vanilla("Go A", "{1}", 1, 1), P0, Zone.Graveyard);
        var goB = Put(game, Cards.Vanilla("Go B", "{1}", 1, 1), P0, Zone.Graveyard);
        var exile = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == tog && x.Text.StartsWith("Exile", StringComparison.OrdinalIgnoreCase));
        game.Take(exile, P0);
        Settle(game);
        Assert.Equal(Zone.Graveyard, game.State.Object(keepA).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(keepB).Zone);
        Assert.Equal(Zone.Exile, game.State.Object(goA).Zone);
        Assert.Equal(Zone.Exile, game.State.Object(goB).Zone);
    }

    [Fact]
    public void With_exactly_two_cards_in_the_graveyard_nothing_is_asked()
    {
        var agent = new Agent(pick: targets => throw new InvalidOperationException("asked"));
        var game = Started(agent);
        var tog = Put(game, Cards.Named("Psychatog"), P0);
        var a = Put(game, Cards.Vanilla("Go A", "{1}", 1, 1), P0, Zone.Graveyard);
        var b = Put(game, Cards.Vanilla("Go B", "{1}", 1, 1), P0, Zone.Graveyard);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == tog && x.Text.StartsWith("Exile", StringComparison.OrdinalIgnoreCase)), P0);
        Settle(game);
        Assert.Equal(Zone.Exile, game.State.Object(a).Zone);
        Assert.Equal(Zone.Exile, game.State.Object(b).Zone);
    }
}
