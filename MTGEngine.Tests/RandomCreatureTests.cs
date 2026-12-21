using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// "Choose a creature at random, then destroy the rest" (Last One Standing), "choose a creature at random. You gain control of that
/// creature until end of turn. … Then destroy all other creatures" (The Nipton Lottery): one creature by lot survives, a different
/// one on different draws.
/// </summary>
public sealed class RandomCreatureTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    static (List<ObjectId> creatures, Game game) Play(string spell, string land, int lands, int seed)
    {
        var deck = Cards.DeckOf("A", (Cards.Basic(land), 30));
        var game = Game.Start([deck, deck], [new GreedyAgent(), new PassiveAgent()], seed: seed, handSize: 0, shuffle: false);
        game.Emit(new StepBegan(Step.Main1, P0));
        ObjectId Put(CardDefinition card, PlayerId owner, Zone zone)
        {
            var id = new ObjectId(game.State.NextObjectId);
            game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
            if (zone != Zone.Hand)
                game.MoveToZone(id, zone, owner);
            return id;
        }
        for (var n = 0; n < lands; n++)
            Put(Cards.Basic(n % 2 == 0 ? "Swamp" : "Mountain"), P0, Zone.Battlefield);
        List<ObjectId> creatures = [];
        for (var n = 0; n < 2; n++)
        {
            creatures.Add(Put(Cards.Vanilla("Ox", "{1}{W}", 2, 4), P0, Zone.Battlefield));
            creatures.Add(Put(Cards.Vanilla("Ox", "{1}{W}", 2, 4), P1, Zone.Battlefield));
        }
        var card = Put(Cards.Named(spell), P0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card), P0);
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
        return (creatures, game);
    }

    [Theory]
    [InlineData("Last One Standing", "Mountain", 4)]
    [InlineData("The Nipton Lottery", "Swamp", 7)]
    public void One_creature_by_lot_survives(string spell, string land, int lands)
    {
        var survivors = new HashSet<ObjectId>();
        for (var seed = 1; seed <= 10; seed++)
        {
            var (creatures, game) = Play(spell, land, lands, seed);
            var left = creatures.Where(x => game.State.Object(x) is { Zone: Zone.Battlefield }).ToList();
            Assert.Single(left);
            survivors.Add(left[0]);
            if (spell == "The Nipton Lottery")
                Assert.Equal(P0, game.State.Object(left[0]).Controller);
        }
        Assert.True(survivors.Count > 1);
    }
}
