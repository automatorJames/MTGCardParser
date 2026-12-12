using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round three hundred and sixty-three (override batch 252): Absorbing Man - at your first main phase, until your next turn,
/// a copy of up to one target artifact, non-aura enchantment or land, but still himself: a legendary 4/4 human villain with vigilance.
/// </summary>
public sealed class EngineRoundThreeHundredSixtyThreeTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class EagerAgent(Func<YesNo, bool> yesNo = null, Func<ChooseNumber, int> pickNumber = null) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min > 0 ? targets.Min : targets.Max)),
                YesNo q when yesNo is not null => new DecisionResponse(Yes: yesNo(q)),
                YesNo => new DecisionResponse(Yes: true),
                ChooseNumber asked when pickNumber is not null => new DecisionResponse(Number: pickNumber(asked)),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield, bool sick = false)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone == Zone.Library)
            game.MoveToZone(id, zone, owner, position: 0);
        else if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        if (!sick)
            game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static CardDefinition Creature(string name, string cost, int power, int toughness, params string[] subtypes)
    {
        var mana = ManaCost.Parse(cost);
        return new(name, mana, [], ["Creature"], [.. subtypes], power, toughness, null, [], [], [.. mana.Colored.Keys]);
    }

    static Game Started(IDecisionMaker first = null, IDecisionMaker second = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), first ?? new EagerAgent(), second ?? new EagerAgent(_ => false), 0);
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

    static void Cast(Game game, ObjectId card)
    {
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(c => c.Card == card), P0);
        Settle(game);
    }

    static (int Power, int Toughness) Stats(Game game, ObjectId id)
    {
        var traits = Characteristics.Of(game.State, game.State.Object(id));
        return (traits.Power, traits.Toughness);
    }

    static List<GameObject> Tokens(Game game, PlayerId player, string subtype) =>
        game.State.Battlefield.Where(x => x.Controller == player && x.IsToken && x.Card.Subtypes.Contains(subtype)).ToList();

    static Game AtMain(Func<Game, ObjectId> setUp, out ObjectId man)
    {
        var game = Started();
        man = Put(game, Cards.Named("Absorbing Man"), 0);
        setUp(game);
        game.Emit(new StepBegan(Step.Main1, P0));
        game.CheckStateAndTriggers();
        Settle(game);
        return game;
    }

    [Fact]
    public void HeBecomesTheLandButStaysALegendaryFourFourHumanVillain()
    {
        var game = AtMain(g => Put(g, Cards.Basic("Forest"), 1), out var man);
        var obj = game.State.Object(man);
        var traits = Characteristics.Of(game.State, obj);

        Assert.True(Filters.HasName(obj, "Absorbing Man"));
        Assert.Contains("Land", traits.Types);
        Assert.Contains("Forest", traits.Subtypes);
        Assert.Contains("Creature", traits.Types);
        Assert.Contains("Human", traits.Subtypes);
        Assert.Contains("Villain", traits.Subtypes);
        Assert.Contains("Legendary", traits.Supertypes);
        Assert.Equal(4, traits.Power);
        Assert.Equal(4, traits.Toughness);
        Assert.True(traits.HasKeyword("Vigilance"));
    }

    [Fact]
    public void ACreatureIsntACopyChoice()
    {
        var game = AtMain(g => Put(g, Cards.Named("Serra Angel"), 1), out var man);
        var traits = Characteristics.Of(game.State, game.State.Object(man));

        Assert.False(traits.HasKeyword("Flying"));
        Assert.DoesNotContain("Land", traits.Types);
    }
}
