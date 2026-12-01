using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>The sixty-fifth engine round: standing damage redirection, exert as a cost, the Nth counter, crimes this turn, nonbasic as a word, activation triggers.</summary>
public sealed class EngineRoundSixtyFiveTests
{
    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield, ObjectId? attachTo = null)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner, attachTo: attachTo);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Started(string land, int lands = 4, IDecisionMaker second = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic(land), 20)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), new GreedyAgent(attacks: false), second ?? new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, new PlayerId(0)));
        for (var i = 0; i < lands; i++)
            Put(game, Cards.Basic(land), 0);
        return game;
    }

    [Fact]
    public void PariahSendsDamageToTheEnchantedCreature()
    {
        var game = Started("Plains");
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0);
        Put(game, Cards.Named("Pariah"), 0, attachTo: bear);

        // "All damage that would be dealt to you is dealt to enchanted creature instead."
        game.DealDamage(null, TargetRef.Of(new PlayerId(0)), 3, combat: false);
        game.CheckStateAndTriggers();
        Assert.Equal(20, game.P0().Life);
        Assert.Equal(Zone.Graveyard, game.State.Object(bear).Zone);
    }

    [Fact]
    public void ExertingAsACostKeepsTheAngelTapped()
    {
        var game = Started("Plains");
        var angel = Put(game, Cards.Named("Angel of Condemnation"), 0);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 1);

        // "{2}{W}, {T}, exert this creature: exile another target creature until this creature leaves the battlefield."
        var exert = game.LegalActions(new PlayerId(0)).OfType<ActivateAbility>().Where(x => x.Source == angel).OrderByDescending(x => x.Index).First();
        game.Take(exert, new PlayerId(0));
        game.ResolveStack();
        Assert.Equal(Zone.Exile, game.State.Object(bear).Zone);
        Assert.Contains(game.Log, x => x is KeywordActionTaken { Keyword: "Exert" } taken && taken.Object == angel);
        Assert.True(game.State.Object(angel).Tapped);
        Assert.Contains(game.State.Temporary, x => x.Target == angel && x.DoesntUntap);
    }

    [Fact]
    public void TheThirdPlanCounterSetsOffRobotDomination()
    {
        var game = Started("Swamp");
        var domination = Put(game, Cards.Named("Robot Domination"), 0);

        game.Emit(new CountersChanged(domination, "plan", 2, new PlayerId(0)));
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(Zone.Battlefield, game.State.Object(domination).Zone);

        // "When the third plan counter is put on this enchantment, sacrifice it and create three 2/2 colorless Robot Villain artifact creature tokens."
        game.Emit(new CountersChanged(domination, "plan", 1, new PlayerId(0)));
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(Zone.Graveyard, game.State.Object(domination).Zone);
        Assert.Equal(3, game.BattlefieldOf(0).Count(x => x.IsToken && x.Card.Subtypes.Contains("Robot")));
    }

    [Fact]
    public void OmenportVigilanteHasDoubleStrikeAfterACrime()
    {
        var game = Started("Mountain");
        var vigilante = Put(game, Cards.Named("Omenport Vigilante"), 0);
        Assert.False(Characteristics.Of(game.State, game.State.Object(vigilante)).HasKeyword("DoubleStrike"));

        // Targeting the opponent with a spell is a crime: "this creature has double strike as long as you've committed a crime this turn."
        var tactics = Put(game, Cards.Named("Guerrilla Tactics"), 0, Zone.Hand);
        game.Take(Assert.Single(game.LegalActions(new PlayerId(0)).OfType<CastSpell>(), x => x.Card == tactics), new PlayerId(0));
        game.ResolveStack();
        Assert.Equal(18, game.P1().Life);
        Assert.True(Characteristics.Of(game.State, game.State.Object(vigilante)).HasKeyword("DoubleStrike"));
    }

    [Fact]
    public void ChokingSandsPunishesANonbasicLand()
    {
        var game = Started("Swamp");
        var heights = Put(game, Cards.Named("Windbrisk Heights"), 1);
        var sands = Put(game, Cards.Named("Choking Sands"), 0, Zone.Hand);

        // "Destroy target non-Swamp land. If that land was nonbasic, this deals 2 damage to the land's controller."
        game.Take(Assert.Single(game.LegalActions(new PlayerId(0)).OfType<CastSpell>(), x => x.Card == sands), new PlayerId(0));
        game.ResolveStack();
        Assert.Equal(Zone.Graveyard, game.State.Object(heights).Zone);
        Assert.Equal(18, game.P1().Life);
    }

    [Fact]
    public void BurningTreeShamanPunishesNonManaActivations()
    {
        var game = Started("Forest");
        Put(game, Cards.Named("Burning-Tree Shaman"), 0);
        Put(game, Cards.Basic("Mountain"), 1);
        var changeling = Put(game, Cards.Named("Fire-Belly Changeling"), 1);

        // The opponent's "{R}: this creature gets +1/+0" is activated (paying with a mana ability, which doesn't count): one damage.
        game.Take(Assert.Single(game.LegalActions(new PlayerId(1)).OfType<ActivateAbility>(), x => x.Source == changeling), new PlayerId(1));
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(19, game.P1().Life);
    }
}
