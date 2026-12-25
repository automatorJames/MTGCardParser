using MTGEngine.Agents.Heuristics;
using MTGEngine.Agents.Search;

namespace MTGEngine.Tests;

/// <summary>
/// A bot keeps what does harm for the other side's permanents, whatever word the card has for them: with no Wall across the table, one
/// in the overworld cast Tunnel ("destroy target Wall") on its own Wall of Fire, since only targets named by a card type were judged.
/// </summary>
public sealed class HarmAtHomeTests
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        return id;
    }

    /// <summary>The first turn of <paramref name="me"/>, with two lands of each of three colors, a card in hand or in play, and one creature on either side.</summary>
    static (Game Game, ObjectId Mine, ObjectId Theirs) Board(IDecisionMaker me, string card, bool inPlay, string mine, string theirs)
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Mountain"), 20), (Cards.Basic("Swamp"), 20));
        var game = GameExtensions.Started(deck, deck, me, new PassiveAgent(), 0);
        foreach (var player in new[] { P0, P1 })
            foreach (var held in game.State.Player(player).Hand.ToList())
                game.MoveToZone(held, Zone.Library);
        for (var i = 0; i < 6; i++)
            Put(game, Cards.Basic(new[] { "Mountain", "Swamp", "Island" }[i % 3]), P0);
        var (a, b) = (Put(game, Cards.Named(mine), P0), Put(game, Cards.Named(theirs), P1));
        var by = Put(game, Cards.Named(card), P0, inPlay ? Zone.Battlefield : Zone.Hand);
        if (inPlay)
            game.Emit(new SummoningSicknessCleared(P0));
        return (game, a, b);
    }

    static IDecisionMaker Bot(string kind, int seed)
    {
        // As the duel service's: its own decisions hold back, a search's rollouts don't; tried often enough to be seen.
        var simple = new HeuristicAgent(seed, instantChance: 1, abilityChance: 1, restrain: true);
        return kind == "simple" ? simple : new SearchAgent(simple, new SearchOptions(Rollouts: 8, Horizon: 1, Seed: seed, Parallelism: 1, RolloutPolicy: s => new HeuristicAgent(s), HoldTricks: true, HoldInstants: true));
    }

    [Theory]
    [InlineData("simple", "Tunnel", false, "Wall of Stone", "Hill Giant")]
    [InlineData("search", "Tunnel", false, "Wall of Stone", "Hill Giant")]
    [InlineData("simple", "Dwarven Demolition Team", true, "Wall of Stone", "Hill Giant")]
    [InlineData("search", "Dwarven Demolition Team", true, "Wall of Stone", "Hill Giant")]
    // Theirs is there, but black can't touch it.
    [InlineData("simple", "Terror", false, "Hill Giant", "White Knight")]
    // An aura that takes what it enchants, with nothing to take but what is one's own already.
    [InlineData("simple", "Steal Artifact", false, "Ornithopter", "Hill Giant")]
    public void HarmStaysInHandWithNothingOfTheOthersToHarm(string kind, string card, bool inPlay, string mine, string theirs)
    {
        for (var seed = 0; seed < 6; seed++)
        {
            var (game, own, _) = Board(Bot(kind, seed), card, inPlay, mine, theirs);
            game.Run(maxTurns: 2);
            Assert.Equal(Zone.Battlefield, game.State.Object(own)?.Zone);
        }
    }

    [Theory]
    [InlineData("simple", "Tunnel", false)]
    [InlineData("simple", "Dwarven Demolition Team", true)]
    public void AndGoesToTheirsWhereThereIsOne(string kind, string card, bool inPlay)
    {
        var hit = 0;
        for (var seed = 0; seed < 6; seed++)
        {
            var (game, own, other) = Board(Bot(kind, seed), card, inPlay, "Wall of Stone", "Wall of Stone");
            game.Run(maxTurns: 2);
            Assert.Equal(Zone.Battlefield, game.State.Object(own)?.Zone);
            hit += game.State.Object(other)?.Zone == Zone.Battlefield ? 0 : 1;
        }
        Assert.True(hit > 0);
    }
}
