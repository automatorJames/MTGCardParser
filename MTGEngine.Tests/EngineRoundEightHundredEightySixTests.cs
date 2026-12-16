using MTGEngine.Agents;
using MTGEngine.Agents.Search;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round eight hundred and eighty-six, from a playtest report: the bot attacked a 3-toughness creature into a 4/3
/// double striker. The bots' sense of combat (<see cref="CombatPlans"/>) ignored first strike: a double striker blocking
/// it was judged a trade, so the player it imagined wouldn't block when the blocker was worth more, and the attack looked
/// free. Now a creature that strikes first and kills the other survives, and a blocker's damage counts double strike
/// twice and deathtouch as enough to kill anything when an attacker is judged safe.
/// </summary>
public sealed class EngineRoundEightHundredEightySixTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    static ObjectId Put(Game game, string name, PlayerId owner)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, Cards.Named(name), owner, owner, Zone.Hand)));
        game.MoveToZone(id, Zone.Battlefield, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    [Fact]
    public void A_double_striker_blocks_an_attacker_it_kills_first()
    {
        var game = Started();
        var giant = Put(game, "Hill Giant", P0);
        var plaything = Put(game, "Patched Plaything", P1);
        game.Emit(new AttackersDeclared(P0, [giant]));
        Assert.Contains((plaything, giant), CombatPlans.Sensible(game.State, P1));
    }

    [Fact]
    public void A_blocker_without_first_strike_still_isnt_thrown_away()
    {
        // A 2/2 in front of a 3/3 dies without killing it: not a block a sensible player makes.
        var game = Started();
        var giant = Put(game, "Hill Giant", P0);
        var bears = Put(game, "Grizzly Bears", P1);
        game.Emit(new AttackersDeclared(P0, [giant]));
        Assert.DoesNotContain(CombatPlans.Sensible(game.State, P1), x => x.Blocker == bears);
    }

    [Fact]
    public void An_attacker_isnt_safe_from_a_double_striker_whose_power_is_below_its_toughness()
    {
        var game = Started();
        var incarnation = Put(game, "Personal Incarnation", P0);
        Put(game, "Patched Plaything", P1);
        Assert.DoesNotContain(incarnation, CombatPlans.SensibleAttack(game.State, P0, [incarnation]));
    }

    [Fact]
    public void An_attacker_isnt_safe_from_a_deathtouch_blocker()
    {
        var game = Started();
        var incarnation = Put(game, "Personal Incarnation", P0);
        Put(game, "Typhoid Rats", P1);
        Assert.DoesNotContain(incarnation, CombatPlans.SensibleAttack(game.State, P0, [incarnation]));
    }

    [Fact]
    public void An_attacker_tougher_than_an_ordinary_blockers_power_is_still_safe()
    {
        var game = Started();
        var incarnation = Put(game, "Personal Incarnation", P0);
        Put(game, "Grizzly Bears", P1);
        Assert.Contains(incarnation, CombatPlans.SensibleAttack(game.State, P0, [incarnation]));
    }
}
