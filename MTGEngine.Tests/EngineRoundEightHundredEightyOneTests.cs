using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round eight hundred and eighty-one, from a playtest report: manifest dread looks at the top two cards of your library,
/// but the engine asked which to manifest without the player having looked: the two cards weren't known to them, so the duel
/// screen (which shows a player only what they know) had nothing to show for the choice. Scry, surveil and searching a library
/// asked the same way. Now any choice among particular cards in a library (or another player's hand) shows them to the chooser
/// first, and only to them: being asked to choose among cards is looking at them.
/// </summary>
public sealed class EngineRoundEightHundredEightyOneTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Takes the first candidates; remembers, at each choice of targets, the state it was asked in.</summary>
    sealed class WatchingAgent : IDecisionMaker
    {
        public readonly List<(GameState State, ChooseTargets Choice)> Choices = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case ChooseTargets targets:
                    Choices.Add((state, targets));
                    return DecisionResponse.Of(targets.Candidates.Take(targets.Min > 0 ? targets.Min : targets.Max));
                case YesNo:
                    return new DecisionResponse(Yes: false);
                case ChooseOne:
                    return new DecisionResponse(0);
                case ChooseAction:
                    return DecisionResponse.Pass;
                default:
                    return new DecisionResponse();
            }
        }
    }

    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone == Zone.Library)
            game.MoveToZone(id, zone, owner, position: 0);
        else if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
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

    [Fact]
    public void Manifest_dread_shows_the_player_the_two_cards_it_asks_them_to_choose_between()
    {
        var me = new WatchingAgent();
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), me, new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        foreach (var _ in Enumerable.Range(0, 3))
            Put(game, Cards.Basic("Forest"), 0);
        var top = Put(game, Cards.Basic("Island"), 0, Zone.Library);
        var second = game.State.Player(P0).Library[1];
        var spell = Put(game, Cards.Named("Under the Skin"), 0, Zone.Hand);
        // Before: the library's top cards are known to no one.
        Assert.False(game.State.Object(top).IsKnownTo(P0));
        Assert.False(game.State.Object(second).IsKnownTo(P0));

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        Settle(game);

        var (state, choice) = Assert.Single(me.Choices, x => x.Choice.Prompt.StartsWith("Manifest dread"));
        Assert.Equal([top, second], choice.Candidates.Select(x => x.Object.Value));
        // Asked to choose, the player has looked at both; the opponent hasn't.
        Assert.All(choice.Candidates, x => Assert.True(state.Object(x.Object.Value).IsKnownTo(P0)));
        Assert.All(choice.Candidates, x => Assert.False(state.Object(x.Object.Value).IsKnownTo(P1)));
        // And the dread was done: one manifested face down, the other in the graveyard.
        Assert.Contains(game.State.Battlefield, x => x.FaceDown && x.Controller == P0);
        Assert.Contains(game.State.Player(P0).Graveyard, x => x == second || x == top);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Scry_and_surveil_show_the_player_the_cards_they_sort(bool surveil)
    {
        var me = new WatchingAgent();
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), me, new PassiveAgent(), 0);
        var top = game.State.Player(P0).Library.Take(2).ToList();
        var deeper = game.State.Player(P0).Library[2];
        KeywordActions.Scry(game, P0, 2, toGraveyard: surveil);
        var (state, choice) = Assert.Single(me.Choices);
        Assert.Equal(top, choice.Candidates.Select(x => x.Object.Value));
        Assert.All(top, x => Assert.True(state.Object(x).IsKnownTo(P0)));
        Assert.All(top, x => Assert.False(state.Object(x).IsKnownTo(P1)));
        // Only the cards looked at: the third is still unknown.
        Assert.False(game.State.Object(deeper).IsKnownTo(P0));
    }

    [Fact]
    public void A_library_search_shows_the_searcher_what_they_choose_from_and_not_the_opponent()
    {
        var me = new WatchingAgent();
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), me, new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        foreach (var _ in Enumerable.Range(0, 2))
            Put(game, Cards.Basic("Forest"), 0);
        var growth = Put(game, Cards.Named("Rampant Growth"), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == growth), P0);
        Settle(game);
        var (state, choice) = Assert.Single(me.Choices, x => x.Choice.Prompt.StartsWith("Search"));
        Assert.NotEmpty(choice.Candidates);
        Assert.All(choice.Candidates, x => Assert.True(state.Object(x.Object.Value).IsKnownTo(P0)));
        Assert.All(choice.Candidates, x => Assert.False(state.Object(x.Object.Value).IsKnownTo(P1)));
    }
}
