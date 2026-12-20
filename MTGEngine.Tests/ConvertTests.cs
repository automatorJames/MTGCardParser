using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// The Transformers cards: more than meets the eye casts the card converted (back face up) from the hand for that cost, living
/// metal makes the vehicle a creature during its controller's turn, and "convert" turns it over like "transform" (Goldbug).
/// </summary>
public sealed class ConvertTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    static ObjectId Put(Game game, CardDefinition card, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, P0, P0, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, P0);
        return id;
    }

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    [Fact]
    public void More_than_meets_the_eye_casts_the_card_converted_for_its_cost()
    {
        var game = Started();
        Put(game, Cards.Basic("Plains"));
        Put(game, Cards.Basic("Island"));
        var goldbug = Put(game, Cards.Named("Goldbug, Humanity's Ally // Goldbug, Scrappy Scout"), Zone.Hand);

        // {1}{w}{u} can't be paid with two lands; {w}{u} converted can.
        var casts = game.LegalActions(P0).OfType<CastSpell>().Where(x => x.Card == goldbug).ToList();
        var converted = Assert.Single(casts);
        Assert.Equal(Game.ConvertedCast, converted.Alternative);
        game.Take(converted, P0);
        game.CheckStateAndTriggers();
        game.ResolveStack();

        var permanent = game.State.Object(goldbug);
        Assert.Equal(Zone.Battlefield, permanent.Zone);
        Assert.True(permanent.Transformed);
        Assert.Equal("Goldbug, Scrappy Scout", permanent.Card.Name);
    }

    [Fact]
    public void Living_metal_makes_the_vehicle_a_creature_on_its_controllers_turn()
    {
        var game = Started();
        var goldbug = Put(game, Cards.Named("Goldbug, Humanity's Ally // Goldbug, Scrappy Scout"));
        game.Emit(new Transformed(goldbug));

        Assert.Contains("Creature", Characteristics.Of(game.State, game.State.Object(goldbug)).Types);
        game.Emit(new TurnBegan(2, P1));
        Assert.DoesNotContain("Creature", Characteristics.Of(game.State, game.State.Object(goldbug)).Types);
    }
}
