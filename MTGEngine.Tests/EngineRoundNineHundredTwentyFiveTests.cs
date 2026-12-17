using MTGEngine.Agents;
using MTGEngine.Agents.Heuristics;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and twenty-five, bot misplays from harness playtests: Death Grasp with X at 0, Innocent Blood
/// with no creature anywhere, Sylvan Library's life paid down to nothing, Mishra's Factory animated while summoning sick,
/// Parallax Wave aimed seven times at one creature.
/// </summary>
public sealed class EngineRoundNineHundredTwentyFiveTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone = Zone.Battlefield, bool sick = false)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        if (!sick)
            game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        foreach (var p in new[] { P0, P1 })
            foreach (var id in game.State.Player(p).Hand.ToList())
                game.MoveToZone(id, Zone.Library);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static CastSpell Cast(Game game, ObjectId card) => game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card);

    [Theory]
    [InlineData(2, true)]
    [InlineData(4, false)]
    public void Death_grasp_with_x_at_0_is_for_nothing(int mana, bool nothing)
    {
        var game = Started();
        Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), P1);
        game.Emit(new ManaAdded(P0, Color.White, 1));
        game.Emit(new ManaAdded(P0, Color.Black, mana - 1));
        var grasp = Put(game, Cards.Named("Death Grasp"), P0, Zone.Hand);
        Assert.Equal(nothing, Restraint.FindsNothing(game.State, P0, Cast(game, grasp)));
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Innocent_blood_with_no_creature_anywhere_is_for_nothing(bool creature, bool nothing)
    {
        var game = Started();
        if (creature)
            Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), P1);
        game.Emit(new ManaAdded(P0, Color.Black, 1));
        var blood = Put(game, Cards.Named("Innocent Blood"), P0, Zone.Hand);
        Assert.Equal(nothing, Restraint.FindsNothing(game.State, P0, Cast(game, blood)));
    }

    [Theory]
    [InlineData(4, false)]
    [InlineData(8, true)]
    public void Life_it_cant_spare_isnt_paid(int life, bool pays)
    {
        var game = Started();
        game.Emit(new LifeChanged(P0, life - game.State.Player(P0).Life, "test"));
        var agent = new HeuristicAgent(1, yesChance: 1);
        var answer = agent.Decide(game.State, new YesNo(P0, "Pay 4 life to keep Island?") { LifeCost = 4 });
        Assert.Equal(pays, answer.Yes);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void Mishras_factory_animated_while_summoning_sick_is_pointless(bool sick, bool pointless)
    {
        var game = Started();
        var factory = Put(game, Cards.Named("Mishra's Factory"), P0, sick: sick);
        game.Emit(new ManaAdded(P0, Color.Black, 1));
        game.Emit(new StepBegan(Step.BeginCombat, P0));
        var animate = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == factory && x.Text.Contains("becomes", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(pointless, Restraint.Pointless(game.State, P0, animate));
    }

    [Fact]
    public void Parallax_wave_isnt_aimed_again_at_a_creature_it_already_targets()
    {
        var game = Started();
        var wave = Put(game, Cards.Named("Parallax Wave"), P0);
        game.Emit(new CountersChanged(wave, "fade", 5));
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), P1);
        var activate = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == wave);
        Assert.False(Restraint.Pointless(game.State, P0, activate));
        game.Take(activate, P0);
        Assert.Contains(game.State.Stack, x => x.Targets.Any(t => t.Object == bear));
        var again = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == wave);
        Assert.True(Restraint.Pointless(game.State, P0, again));
    }
}
