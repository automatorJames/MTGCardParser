using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>The fifty-eighth engine round: battle cry, for Mirrodin!, mobilize, enlist, recruit, endure, suspect, and counters put this turn.</summary>
public sealed class EngineRoundFiftyEightTests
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
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Vanilla("Bear", "{1}{G}", 2, 2), 20)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), new GreedyAgent(attacks: false), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, new PlayerId(0)));
        for (var i = 0; i < 4; i++)
            Put(game, Cards.Basic("Plains"), 0);
        return game;
    }

    static void Attack(Game game, params ObjectId[] attackers)
    {
        game.Emit(new AttackersDeclared(new PlayerId(0), [.. attackers]));
        game.CheckStateAndTriggers();
        game.ResolveStack();
    }

    [Fact]
    public void BattleCryPumpsTheOtherAttackers()
    {
        var game = Started();
        var paladin = Put(game, Cards.Named("Accorder Paladin"), 0);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0);
        var home = Put(game, Cards.Vanilla("Stay-at-home", "{1}{G}", 2, 2), 0);

        Attack(game, paladin, bear);
        Assert.Equal(3, Characteristics.Of(game.State, game.State.Object(bear)).Power);
        Assert.Equal(3, Characteristics.Of(game.State, game.State.Object(paladin)).Power);
        Assert.Equal(2, Characteristics.Of(game.State, game.State.Object(home)).Power);
    }

    [Fact]
    public void ForMirrodinMakesARebelAndAttaches()
    {
        var game = Started();
        var fist = Put(game, Cards.Named("Barbed Batterfist"), 0);
        game.CheckStateAndTriggers();
        game.ResolveStack();

        var rebel = Assert.Single(game.BattlefieldOf(0), x => x.IsToken);
        Assert.Contains("Rebel", rebel.Card.Subtypes);
        Assert.Equal(rebel.Id, game.State.Object(fist).AttachedTo);
        // "Equipped creature gets +1/-1."
        Assert.Equal(3, Characteristics.Of(game.State, rebel).Power);
        Assert.Equal(1, Characteristics.Of(game.State, rebel).Toughness);
    }

    [Fact]
    public void MobilizeMakesAnAttackingWarriorThatIsSacrificedAtEndStep()
    {
        var game = Started();
        var brigade = Put(game, Cards.Named("Shock Brigade"), 0);

        Attack(game, brigade);
        var warrior = Assert.Single(game.BattlefieldOf(0), x => x.IsToken);
        Assert.True(warrior.Tapped);
        Assert.True(warrior.Attacking);

        game.Emit(new StepBegan(Step.End, new PlayerId(0)));
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.DoesNotContain(game.BattlefieldOf(0), x => x.IsToken);
    }

    [Fact]
    public void EnlistTapsAStayAtHomeCreatureForItsPower()
    {
        var game = Started();
        var tortoise = Put(game, Cards.Named("Hexbane Tortoise"), 0);
        var ogre = Put(game, Cards.Vanilla("Ogre", "{2}{R}", 3, 3), 0);

        Attack(game, tortoise);
        Assert.True(game.State.Object(ogre).Tapped);
        Assert.Equal(6, Characteristics.Of(game.State, game.State.Object(tortoise)).Power);
    }

    [Fact]
    public void RecruitDrawsDiscardsAndMakesASoldierForANonlandDiscard()
    {
        var game = Started();
        var hand = game.P0().Hand.Count;
        Put(game, Cards.Named("Patient Instructor"), 0);
        game.CheckStateAndTriggers();
        game.ResolveStack();

        // Drew a bear, discarded it (the only card): a nonland card, so a soldier.
        Assert.Equal(hand, game.P0().Hand.Count);
        Assert.Single(game.P0().Graveyard);
        Assert.Contains(game.BattlefieldOf(0), x => x.IsToken && x.Card.Subtypes.Contains("Soldier"));
    }

    [Fact]
    public void EndureEitherGrowsOrMakesASpirit()
    {
        var game = Started();
        var anafenza = Put(game, Cards.Named("Anafenza, Unyielding Lineage"), 0);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0);

        // "Whenever another nontoken creature you control dies, Anafenza endures 2." The greedy agent takes the first option: counters.
        game.MoveToZone(bear, Zone.Graveyard);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(2, game.State.Object(anafenza).CountersOf("+1/+1"));
        Assert.Contains(game.Log, x => x is KeywordActionTaken { Keyword: "Endure" });
    }

    [Fact]
    public void ASuspectedCreatureHasMenaceAndCantBlock()
    {
        var game = Started();
        var servitor = Put(game, Cards.Named("Barbed Servitor"), 0);
        game.CheckStateAndTriggers();
        game.ResolveStack();

        var traits = Characteristics.Of(game.State, game.State.Object(servitor));
        Assert.True(traits.HasKeyword("Menace"));
        Assert.True(traits.Cant("Block"));
    }

    [Fact]
    public void FairgroundsTrumpeterGrowsIfACounterWasPutThisTurn()
    {
        var game = Started();
        var trumpeter = Put(game, Cards.Named("Fairgrounds Trumpeter"), 0);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0);

        game.Emit(new StepBegan(Step.End, new PlayerId(0)));
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(0, game.State.Object(trumpeter).CountersOf("+1/+1"));

        // "If a +1/+1 counter was put on a permanent under your control this turn, put a +1/+1 counter on this creature."
        game.Emit(new CountersChanged(bear, "+1/+1", 1, new PlayerId(0)));
        game.Emit(new StepBegan(Step.End, new PlayerId(0)));
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(1, game.State.Object(trumpeter).CountersOf("+1/+1"));
    }
}
