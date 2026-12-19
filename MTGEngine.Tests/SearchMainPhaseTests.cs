using MTGEngine.Agents.Heuristics;
using MTGEngine.Agents.Search;

namespace MTGEngine.Tests;

/// <summary>When the search bot casts a permanent on its own turn: before combat only when it matters there.</summary>
public sealed class SearchMainPhaseTests
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        return id;
    }

    // Playtest report (2026-12-19): the bot cast a creature in its first main phase that changed nothing there; it waits
    // for the second, after attacking, keeping its mana up through combat. A haste creature is still cast before combat.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_creature_that_does_nothing_before_combat_is_cast_after_it(bool haste)
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Forest"), 30));
        var bot = new SearchAgent(new HeuristicAgent(1), options: new SearchOptions(Rollouts: 8, Seed: 1));
        var game = GameExtensions.Started(deck, deck, bot, new PassiveAgent(), 0);
        foreach (var card in game.State.Player(P0).Hand.ToList())
            game.MoveToZone(card, Zone.Library);
        Put(game, Cards.Basic("Forest"), P0, Zone.Battlefield);
        Put(game, Cards.Basic("Forest"), P0, Zone.Battlefield);
        Put(game, Cards.Vanilla("Attacker", "{1}", 2, 2), P0, Zone.Battlefield);
        var creature = haste ? Cards.Named("Raging Goblin") : Cards.Vanilla("Bear", "{1}{G}", 2, 2);
        var held = Put(game, creature, P0, Zone.Hand);
        if (haste)
            Put(game, Cards.Basic("Mountain"), P0, Zone.Battlefield);
        var start = game.Log.Count;

        game.PlayTurn(P0);

        var log = game.Log.Skip(start).ToList();
        var cast = log.FindIndex(e => e is SpellCast { Item.Spell: var spell } && spell == held);
        Assert.True(cast >= 0, "the creature was cast this turn");
        var combat = log.FindIndex(e => e is StepBegan { Step: Step.BeginCombat });
        Assert.True(combat >= 0);
        Assert.Equal(haste, cast < combat);
    }
}
