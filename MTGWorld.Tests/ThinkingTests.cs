using System.Diagnostics;
using MTGDuel.Server.Bots;
using MTGEngine.Core;
using MTGWorld.Server;
using Xunit;

namespace MTGWorld.Tests;

[Collection(WithCards.Name)]
public sealed class ThinkingTests(Cards cards)
{
    /// <summary>How long a player thinks in each turn.</summary>
    sealed class Timed(IDecisionMaker player) : IGameDecisionMaker
    {
        public Dictionary<int, double> Turns { get; } = [];

        T Time<T>(int turn, Func<T> decide)
        {
            var clock = Stopwatch.StartNew();
            var answer = decide();
            Turns[turn] = Turns.GetValueOrDefault(turn) + clock.Elapsed.TotalSeconds;
            return answer;
        }

        public DecisionResponse Decide(GameState state, Decision decision) => Time(state.Turn, () => player.Decide(state, decision));
        public DecisionResponse Decide(Game game, Decision decision) => Time(game.State.Turn, () => player is IGameDecisionMaker knowing ? knowing.Decide(game, decision) : player.Decide(game.State, decision));
    }

    [Fact]
    public void Someone_with_a_time_to_keep_to_keeps_to_it_however_much_there_is_to_think_about()
    {
        // As many rollouts as this take minutes a turn.
        var bot = new Timed(BotFactory.Create(new BotSpec("search", new() { ["rollouts"] = "20000", ["seconds"] = "0.4", ["threads"] = "2" }), 3, BotFactory.LikelyDecks(cards.Decks, Duels.Format, [])));
        Deck Of(string name, IReadOnlyList<MTGDuel.Server.Decks.DeckEntry> deck) => new(name, cards.Decks.Cards(deck));
        var game = Game.Start([Of("Foe", Rivals.Of("Craw Wurm").Deck), Of("You", Starters.Deck(4))], [bot, BotFactory.Create(new BotSpec("heuristic"), 4, [])], 5, mulligans: true, lives: [12, 12]);
        game.Run(14);
        Assert.True(bot.Turns.Count >= 6);
        // (Half of them, for a busy machine may stand still for a second in any one.)
        Assert.InRange(bot.Turns.Values.Order().ElementAt(bot.Turns.Count / 2), 0, 1.2);
    }

    [Fact]
    public void Nobody_in_this_world_keeps_the_player_waiting()
    {
        Assert.All([3, 4, 5], x => Assert.Equal("1.5", Duels.Player(x).Settings["seconds"]));
        Assert.Equal(["16", "32", "64"], new[] { 3, 4, 5 }.Select(x => Duels.Player(x).Settings["rollouts"]));
    }
}
