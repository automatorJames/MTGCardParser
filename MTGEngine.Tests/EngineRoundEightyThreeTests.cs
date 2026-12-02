using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>The eighty-third engine round: read ahead, and amass as a spell's own line.</summary>
public sealed class EngineRoundEightyThreeTests
{
    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Started(string land, int lands = 4)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic(land), 20)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), new GreedyAgent(attacks: false), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, new PlayerId(0)));
        for (var i = 0; i < lands; i++)
            Put(game, Cards.Basic(land), 0);
        return game;
    }

    static List<CastSpell> Casts(Game game, ObjectId card) =>
        game.LegalActions(new PlayerId(0)).OfType<CastSpell>().Where(x => x.Card == card).ToList();

    [Fact]
    public void ASagaReadAheadStartsAtTheChosenChapterAndSkipsTheOnesBefore()
    {
        // The Elder Dragon War: "i — this saga deals 2 damage to each creature and each opponent. ii — discard any number of cards, then draw that many. iii — create a 4/4 red dragon creature token with flying."
        var game = Started("Mountain");
        var war = Put(game, Cards.Named("The Elder Dragon War"), 0, Zone.Hand);
        game.Take(Assert.Single(Casts(game, war)), new PlayerId(0));
        game.ResolveStack();

        game.CheckStateAndTriggers();
        game.ResolveStack();
        game.CheckStateAndTriggers();

        // The greedy caster chooses the highest chapter: three lore counters at once, only chapter iii triggers, and the saga is sacrificed once it has resolved.
        Assert.Single(game.Log.OfType<CountersChanged>().Where(x => x.Object == war && x.Kind == "lore"), x => x.Delta == 3);
        Assert.Single(game.BattlefieldOf(0), x => x.IsToken && x.Card.Subtypes.Contains("Dragon"));
        Assert.DoesNotContain(game.Log, x => x is DamageDealt);
        Assert.Equal(20, game.P1().Life);
        Assert.Equal(Zone.Graveyard, game.State.Object(war).Zone);
    }

    [Fact]
    public void AmassAsASpellsOwnLineBuildsAnArmy()
    {
        // Lazotep Plating, {1}{U}: "amass zombies 1. you and permanents you control gain hexproof until end of turn."
        var game = Started("Island");
        var plating = Put(game, Cards.Named("Lazotep Plating"), 0, Zone.Hand);
        game.Take(Assert.Single(Casts(game, plating)), new PlayerId(0));
        game.ResolveStack();

        var army = Assert.Single(game.BattlefieldOf(0), x => x.IsToken && x.Card.Subtypes.Contains("Army"));
        Assert.Equal(1, army.CountersOf("+1/+1"));
        Assert.Contains("Zombie", Characteristics.Of(game.State, army).Subtypes);
    }
}
