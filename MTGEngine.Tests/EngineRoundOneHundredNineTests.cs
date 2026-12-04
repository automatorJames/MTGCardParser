using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and nine: the amount of a trigger's event ("that much damage", "that many cards") for
/// damage dealt by or to a permanent, and triggers that fire for each attacker or blocker they are about.
/// </summary>
public sealed class EngineRoundOneHundredNineTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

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
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new GreedyAgent(attacks: false), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        game.ResolveStack();
    }

    [Fact]
    public void ColdEyedSelkieDrawsAsManyCardsAsItDealtDamage()
    {
        // "Whenever this creature deals combat damage to a player, you may draw that many cards."
        var game = Started();
        var selkie = Put(game, Cards.Named("Cold-Eyed Selkie"), 0);
        var hand = game.P0().Hand.Count;
        game.DealDamage(selkie, TargetRef.Of(P1), 3, combat: true);
        Settle(game);
        Assert.Equal(hand + 3, game.P0().Hand.Count);
    }

    [Fact]
    public void BorosReckonerDealsTheDamageItWasDealt()
    {
        // "Whenever this creature is dealt damage, it deals that much damage to any target."
        var game = Started();
        var reckoner = Put(game, Cards.Named("Boros Reckoner"), 0);
        var total = game.P0().Life + game.P1().Life;
        game.DealDamage(null, TargetRef.Of(reckoner), 2, combat: false);
        Settle(game);
        Assert.Equal(total - 2, game.P0().Life + game.P1().Life);
    }

    [Fact]
    public void ArmadilloCloakGainsTheDamageItsCreatureDeals()
    {
        // "Whenever enchanted creature deals damage, you gain that much life."
        var game = Started();
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0);
        var cloak = Put(game, Cards.Named("Armadillo Cloak"), 0);
        game.Emit(new Attached(cloak, bear));
        var life = game.P0().Life;
        game.DealDamage(bear, TargetRef.Of(P1), 4, combat: false);
        Settle(game);
        Assert.Equal(life + 4, game.P0().Life);
    }

    [Fact]
    public void DruidsRepositoryTriggersForEachAttacker()
    {
        // "Whenever a creature you control attacks, put a charge counter on this enchantment."
        var game = Started();
        var repository = Put(game, Cards.Named("Druids' Repository"), 0);
        var attackers = Enumerable.Range(0, 3).Select(_ => Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0)).ToImmutableList();
        Put(game, Cards.Vanilla("Ox", "{1}{W}", 2, 2), 1);
        game.Emit(new AttackersDeclared(P0, attackers));
        Settle(game);
        Assert.Equal(3, game.State.Object(repository).CountersOf("charge"));
    }

    [Fact]
    public void PoeticIngenuityMakesATreasureForEachAttackingDinosaurAtOnce()
    {
        // "Whenever one or more dinosaurs you control attack, create that many treasure tokens."
        var game = Started();
        Put(game, Cards.Named("Poetic Ingenuity"), 0);
        var dinosaur = new CardDefinition("Raptor", ManaCost.Parse("{1}{R}"), [], ["Creature"], ["Dinosaur"], 2, 2, null, [], [], []);
        var attackers = Enumerable.Range(0, 2).Select(_ => Put(game, dinosaur, 0)).ToImmutableList().Add(Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0));
        game.Emit(new AttackersDeclared(P0, attackers));
        game.CheckStateAndTriggers();
        Assert.Single(game.State.Stack);
        game.ResolveStack();
        Assert.Equal(2, game.BattlefieldOf(0).Count(x => x.IsToken && x.Card.Subtypes.Contains("Treasure")));
    }

    [Fact]
    public void WoodlandChampionCountsTheTokensThatEntered()
    {
        // "Whenever one or more tokens you control enter, put that many +1/+1 counters on this creature."
        var game = Started();
        var champion = Put(game, Cards.Named("Woodland Champion"), 0);
        Settle(game);
        var treasures = Cards.Named("Poetic Ingenuity").Abilities.OfType<TriggeredAbility>().Select(x => x.Effect).OfType<CreateTokens>().First();
        Interpreter.Execute(treasures with { Count = new Fixed(3) }, new EffectContext(game, P0, champion, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)));
        Settle(game);
        Assert.Equal(3, game.State.Object(champion).CountersOf("+1/+1"));
    }

    [Fact]
    public void CryptcallerChariotMakesAZombieForEachCardDiscarded()
    {
        // "Whenever you discard one or more cards, create that many tapped 2/2 black zombie creature tokens."
        var game = Started();
        Put(game, Cards.Named("Cryptcaller Chariot"), 0);
        var cards = Enumerable.Range(0, 2).Select(_ => Put(game, Cards.Basic("Forest"), 0, Zone.Hand)).ToList();
        foreach (var card in cards)
            game.Discard(P0, card);
        Settle(game);
        Assert.Equal(2, game.BattlefieldOf(0).Count(x => x.IsToken && x.Card.Subtypes.Contains("Zombie")));
    }
}
