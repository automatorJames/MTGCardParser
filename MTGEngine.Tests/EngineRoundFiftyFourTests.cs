using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>The fifty-fourth engine round: triggers on counters put and damage dealt, spells cast during a player's turn, and "third from the top".</summary>
public sealed class EngineRoundFiftyFourTests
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

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 20)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), new GreedyAgent(attacks: false), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, new PlayerId(0)));
        for (var i = 0; i < 4; i++)
            Put(game, Cards.Basic("Island"), 0);
        return game;
    }

    [Fact]
    public void NestOfScarabsMakesAnInsectForEachCounterYouPut()
    {
        var game = Started();
        Put(game, Cards.Named("Nest of Scarabs"), 0);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 1);

        // "Whenever you put one or more -1/-1 counters on a creature, create that many 1/1 black insect creature tokens."
        game.Emit(new CountersChanged(bear, "-1/-1", 2, new PlayerId(0)));
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(2, game.BattlefieldOf(0).Count(x => x.IsToken && x.Card.Subtypes.Contains("Insect")));

        // Counters an opponent puts aren't yours.
        game.Emit(new CountersChanged(bear, "-1/-1", 1, new PlayerId(1)));
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(2, game.BattlefieldOf(0).Count(x => x.IsToken));
    }

    [Fact]
    public void DinosaurHunterDestroysTheDinosaurItDamages()
    {
        var game = Started();
        var hunter = Put(game, Cards.Named("Dinosaur Hunter"), 0);
        var raptor = Put(game, Cards.Vanilla("Raptor", "{2}{G}", 3, 3, "Dinosaur"), 1);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 1);

        // "Whenever this creature deals damage to a dinosaur, destroy that creature."
        game.DealDamage(hunter, TargetRef.Of(bear), 1, combat: false);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(Zone.Battlefield, game.State.Object(bear).Zone);

        game.DealDamage(hunter, TargetRef.Of(raptor), 1, combat: false);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(Zone.Graveyard, game.State.Object(raptor).Zone);
    }

    [Fact]
    public void TephradermDealsThatMuchBackToTheCreatureThatHitIt()
    {
        var game = Started();
        var tephraderm = Put(game, Cards.Named("Tephraderm"), 0);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 1);

        // "Whenever a creature deals damage to this creature, this creature deals that much damage to that creature."
        game.DealDamage(bear, TargetRef.Of(tephraderm), 2, combat: false);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        game.CheckStateAndTriggers();
        Assert.Equal(Zone.Graveyard, game.State.Object(bear).Zone);
        Assert.Contains(game.Log, x => x is DamageDealt { Source: { } s, Amount: 2 } hit && s == tephraderm && hit.Target.Object == bear);
    }

    [Fact]
    public void EnigmaSphinxGoesThirdFromTheTop()
    {
        var game = Started();
        var sphinx = Put(game, Cards.Named("Enigma Sphinx"), 0);

        // "When this creature is put into your graveyard from the battlefield, put it into your library third from the top."
        game.MoveToZone(sphinx, Zone.Graveyard);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(sphinx, game.P0().Library[2]);
    }

    [Fact]
    public void DreamspoilerWitchesSeeASpellCastOnAnOpponentsTurn()
    {
        var game = Started();
        var witches = Put(game, Cards.Named("Dreamspoiler Witches"), 0);
        Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 1);
        var needle = Put(game, Cards.Named("Lodestone Needle // Guidestone Compass"), 0, Zone.Hand);

        // On your own turn, "whenever you cast a spell during an opponent's turn" stays quiet.
        game.Take(Assert.Single(game.LegalActions(new PlayerId(0)).OfType<CastSpell>(), x => x.Card == needle), new PlayerId(0));
        game.ResolveStack();
        Assert.DoesNotContain(game.Log, x => x is Triggered triggered && triggered.Item.Source == witches);

        // On the opponent's turn, the flash artifact sets it off.
        game.Emit(new TurnBegan(game.State.Turn + 1, new PlayerId(1)));
        game.Emit(new StepBegan(Step.Main1, new PlayerId(1)));
        for (var i = 0; i < 2; i++)
            Put(game, Cards.Basic("Island"), 0);
        var second = Put(game, Cards.Named("Lodestone Needle // Guidestone Compass"), 0, Zone.Hand);
        game.Take(Assert.Single(game.LegalActions(new PlayerId(0)).OfType<CastSpell>(), x => x.Card == second), new PlayerId(0));
        game.ResolveStack();
        Assert.Contains(game.Log, x => x is Triggered triggered && triggered.Item.Source == witches);
    }
}
