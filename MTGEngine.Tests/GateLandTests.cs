using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Lands new to the corpus: a Gate ("as this land enters, choose a color other than black"; "{t}: add {b} or one mana of the chosen
/// color") offers only the other colors and taps for either; Luxury Suite ("enters tapped unless you have two or more opponents")
/// enters tapped in a two-player game.
/// </summary>
public sealed class GateLandTests
{
    static readonly PlayerId P0 = new(0);

    sealed class ColorAgent(string color) : IDecisionMaker
    {
        public List<ImmutableList<string>> Asked { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case ChooseOne one when one.Options.Contains(color):
                    Asked.Add(one.Options);
                    return new DecisionResponse(one.Options.IndexOf(color));
                case ChooseOne:
                    return new DecisionResponse(0);
                case YesNo:
                    return new DecisionResponse(Yes: true);
                default:
                    return decision is ChooseAction ? DecisionResponse.Pass : new DecisionResponse();
            }
        }
    }

    static ObjectId Put(Game game, CardDefinition card, Zone zone)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, P0, P0, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, P0);
        return id;
    }

    static Game Started(IDecisionMaker first)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), first, new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
    }

    static ObjectId Play(Game game, string name)
    {
        var land = Put(game, Cards.Named(name), Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<PlayLand>().First(x => x.Card == land), P0);
        Settle(game);
        return land;
    }

    static CardDefinition Creature(string name, string cost)
    {
        var mana = ManaCost.Parse(cost);
        return new(name, mana, [], ["Creature"], [], 1, 1, null, [], [], [.. mana.Colored.Keys]);
    }

    [Fact]
    public void A_gate_offers_the_other_colors_and_taps_for_the_chosen_one()
    {
        var agent = new ColorAgent("Green");
        var game = Started(agent);
        var gate = Play(game, "Black Dragon Gate");

        Assert.True(game.State.Objects[gate].Tapped);
        var offered = Assert.Single(agent.Asked);
        Assert.DoesNotContain("Black", offered);
        Assert.Contains("Green", offered);

        game.Emit(new Untapped(gate));
        var elf = Put(game, Creature("Elf", "{G}"), Zone.Hand);
        var imp = Put(game, Creature("Imp", "{B}"), Zone.Hand);
        var squire = Put(game, Creature("Squire", "{W}"), Zone.Hand);
        var castable = game.LegalActions(P0).OfType<CastSpell>().Select(x => x.Card).ToList();
        Assert.Contains(elf, castable);
        Assert.Contains(imp, castable);
        Assert.DoesNotContain(squire, castable);
    }

    [Fact]
    public void Luxury_suite_enters_tapped_with_one_opponent()
    {
        var game = Started(new ColorAgent("Green"));
        var suite = Play(game, "Luxury Suite");

        Assert.True(game.State.Objects[suite].Tapped);
    }
}
