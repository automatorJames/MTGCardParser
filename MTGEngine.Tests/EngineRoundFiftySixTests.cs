using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>The fifty-sixth engine round: champion, hideaway, reconfigure and skulk.</summary>
public sealed class EngineRoundFiftySixTests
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

    static Game Started(IDecisionMaker second = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 20)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), new GreedyAgent(attacks: false), second ?? new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, new PlayerId(0)));
        for (var i = 0; i < 4; i++)
            Put(game, Cards.Basic("Island"), 0);
        return game;
    }

    [Fact]
    public void ChampionExilesAGoblinAndReturnsItWhenTheChampionLeaves()
    {
        var game = Started();
        var grunt = Put(game, Cards.Vanilla("Goblin Grunt", "{R}", 1, 1, "Goblin"), 0);

        // "When this enters, sacrifice it unless you exile another goblin you control."
        var mob = Put(game, Cards.Named("Boggart Mob"), 0);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(Zone.Battlefield, game.State.Object(mob).Zone);
        Assert.Equal(Zone.Exile, game.State.Object(grunt).Zone);

        // "When this leaves the battlefield, that card returns to the battlefield under its owner's control."
        game.MoveToZone(mob, Zone.Graveyard);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(Zone.Battlefield, game.State.Object(grunt).Zone);
    }

    [Fact]
    public void ChampionWithNothingToExileIsSacrificed()
    {
        var game = Started();
        var mob = Put(game, Cards.Named("Boggart Mob"), 0);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(Zone.Graveyard, game.State.Object(mob).Zone);
    }

    [Fact]
    public void HideawayExilesOneOfTheTopFourFaceDownAndBottomsTheRest()
    {
        var game = Started();
        var top = game.P0().Library.Take(4).ToList();

        // "When this land enters, look at the top four cards of your library, exile one face down, then put the rest on the bottom in a random order."
        var heights = Put(game, Cards.Named("Windbrisk Heights"), 0);
        game.CheckStateAndTriggers();
        game.ResolveStack();

        var exiled = Assert.Single(top, id => game.State.Object(id).Zone == Zone.Exile);
        Assert.Contains(game.State.ExileLinkList, x => x.Source == heights && x.Card == exiled);
        Assert.Equal(19, game.P0().Library.Count);
        Assert.All(top.Where(id => id != exiled), id => Assert.Contains(id, game.P0().Library.TakeLast(3)));
    }

    [Fact]
    public void ReconfigureAttachesAndTheAttachedFamiliarIsntACreature()
    {
        var game = Started();
        var familiar = Put(game, Cards.Named("Armguard Familiar"), 0);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0);
        Assert.True(Characteristics.Of(game.State, game.State.Object(familiar)).IsCreature);

        // "{4}: attach to target creature you control; or unattach from a creature. Reconfigure only as a sorcery. While attached, this isn't a creature."
        var reconfigure = Assert.Single(game.LegalActions(new PlayerId(0)).OfType<ActivateAbility>(), x => x.Source == familiar);
        game.Take(reconfigure, new PlayerId(0));
        game.ResolveStack();

        Assert.Equal(bear, game.State.Object(familiar).AttachedTo);
        Assert.False(Characteristics.Of(game.State, game.State.Object(familiar)).IsCreature);
        // "Equipped creature gets +2/+1."
        Assert.Equal(4, Characteristics.Of(game.State, game.State.Object(bear)).Power);
        Assert.Equal(4, game.Log.OfType<TappedForMana>().Count());
    }

    sealed class BlockRecorder : IDecisionMaker
    {
        public ImmutableList<(ObjectId Blocker, ObjectId Attacker)> Legal { get; private set; }

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseBlockers blockers)
                Legal = blockers.LegalBlocks;
            return new DecisionResponse(Blocks: []);
        }
    }

    [Fact]
    public void SkulkCantBeBlockedByGreaterPower()
    {
        var recorder = new BlockRecorder();
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 20)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), new GreedyAgent(attacks: true), recorder, 0);
        var homunculus = Put(game, Cards.Named("Furtive Homunculus"), 0);
        // The homunculus is a 2/1: a 3/3 has greater power, a 1/1 and a 2/2 don't.
        var ogre = Put(game, Cards.Vanilla("Ogre", "{2}{R}", 3, 3), 1);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 1);
        var rat = Put(game, Cards.Vanilla("Rat", "{B}", 1, 1), 1);

        game.PlayTurn(new PlayerId(0));

        Assert.NotNull(recorder.Legal);
        Assert.Contains(recorder.Legal, x => x.Blocker == rat && x.Attacker == homunculus);
        Assert.Contains(recorder.Legal, x => x.Blocker == bear && x.Attacker == homunculus);
        Assert.DoesNotContain(recorder.Legal, x => x.Blocker == ogre && x.Attacker == homunculus);
    }
}
