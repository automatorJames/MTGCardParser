using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round six hundred and fifty-six (override batch 544): Fabrication Foundry - exiles one or more other artifacts as a cost and returns
/// the target artifact card if its mana value is at most their total.
/// </summary>
public sealed class EngineRoundSixHundredFiftySixTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class EagerAgent(Func<YesNo, bool> yesNo = null, Func<ChooseNumber, int> pickNumber = null) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                // ("One or more" is the player's choice: all of them here.)
                ChooseTargets { Slot: null, Prompt: "Choose" } many => DecisionResponse.Of(many.Candidates.Take(many.Max)),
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

    static CardDefinition Trinket(string name, string cost) =>
        new(name, ManaCost.Parse(cost), [], ["Artifact"], [], null, null, null, [], [], []);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ReturnsAnArtifactUpToTheTotalExiled(bool enough)
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        var foundry = Put(game, Cards.Named("Fabrication Foundry"), 0);
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Basic("Plains"), 0);
        var small = Put(game, Trinket("Small Trinket", "{1}"), 0);
        var big = enough ? Put(game, Trinket("Big Trinket", "{2}"), 0) : (ObjectId?)null;
        var relic = Put(game, Trinket("Old Relic", "{3}"), 0, Zone.Graveyard);
        Settle(game);
        game.Emit(new StepBegan(Step.Main1, P0));

        // "Target artifact card with mana value X or less": with 1 in all to exile, a card of mana value 3 is no target.
        if (big is not { } exiled)
        {
            Assert.DoesNotContain(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == foundry && !x.Text.Contains("Add"));
            return;
        }
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == foundry), P0);
        Settle(game);

        Assert.Equal(Zone.Exile, game.State.Object(small).Zone);
        Assert.Equal(Zone.Exile, game.State.Object(exiled).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(relic).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(foundry).Zone);
    }
}
