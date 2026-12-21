using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>"Devour food 3", "devour artifact 1": devour sacrificing that kind rather than creatures (Feasting Hobbit, Caprichrome).</summary>
public sealed class FixedDevourKindTests
{
    static readonly PlayerId P0 = new(0);

    sealed class EagerAgent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: true),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static ObjectId Put(Game game, CardDefinition card, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, P0, P0, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, P0);
        return id;
    }

    static CardDefinition Bear() => new("Bear", ManaCost.Parse("{1}{G}"), [], ["Creature"], ["Bear"], 2, 2, null, [], [], []);

    static CardDefinition Trinket() => new("Trinket", ManaCost.Parse("{1}"), [], ["Artifact"], [], null, null, null, [], [], []);

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new EagerAgent(), new EagerAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    [Fact]
    public void FeastingHobbitDevoursFoodsNotCreatures()
    {
        var game = Started();
        game.CreateToken(new TokenSpec(Predefined: "Food"), P0);
        game.CreateToken(new TokenSpec(Predefined: "Food"), P0);
        var bear = Put(game, Bear());

        var hobbit = Put(game, Cards.Named("Feasting Hobbit"));

        Assert.Equal(6, game.State.Object(hobbit).CountersOf("+1/+1"));
        Assert.Equal(Zone.Battlefield, game.State.Object(bear)?.Zone);
        Assert.DoesNotContain(game.State.Battlefield, x => x.Card.Name == "Food");
    }

    [Fact]
    public void CaprichromeDevoursArtifacts()
    {
        var game = Started();
        Put(game, Trinket());
        Put(game, Trinket());
        var bear = Put(game, Bear());

        var caprichrome = Put(game, Cards.Named("Caprichrome"));

        Assert.Equal(2, game.State.Object(caprichrome).CountersOf("+1/+1"));
        Assert.Equal(Zone.Battlefield, game.State.Object(bear)?.Zone);
        Assert.DoesNotContain(game.State.Battlefield, x => x.Card.Name == "Trinket");
    }
}
