using MTGEngine.Agents.Search;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and thirty, a bot misplay from a harness playtest: the Search bot attacked with Mother of
/// Runes into an untapped Llanowar Elves, trading its protector for a mana creature.
/// </summary>
public sealed class EngineRoundNineHundredThirtyTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        game.MoveToZone(id, Zone.Battlefield, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    [Fact]
    public void A_tap_utility_creature_doesnt_attack_into_a_blocker_that_kills_it()
    {
        var game = Started();
        var mother = Put(game, Cards.Named("Mother of Runes"), P0);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), P0);
        Put(game, Cards.Named("Llanowar Elves"), P1);
        var plans = CombatPlans.Attacks(game.State, P0);
        Assert.DoesNotContain(plans, x => x.Contains(mother));
        // A creature with nothing to tap for still attacks.
        Assert.Contains(plans, x => x.Contains(bear));
    }

    [Fact]
    public void With_no_blocker_or_with_lethal_damage_it_attacks()
    {
        var open = Started();
        var mother = Put(open, Cards.Named("Mother of Runes"), P0);
        Assert.Contains(CombatPlans.Attacks(open.State, P0), x => x.Contains(mother));

        var lethal = Started();
        var mom = Put(lethal, Cards.Named("Mother of Runes"), P0);
        Put(lethal, Cards.Named("Llanowar Elves"), P1);
        lethal.Emit(new LifeChanged(P1, 1 - lethal.State.Player(P1).Life, "test"));
        Assert.Contains(CombatPlans.Attacks(lethal.State, P0), x => x.Contains(mom));
    }
}
