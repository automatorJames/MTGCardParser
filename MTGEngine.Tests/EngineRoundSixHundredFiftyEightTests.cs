using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round six hundred and fifty-eight (override batch 546): Raiding Party - each player taps any number of their white creatures and
/// chooses up to two Plains for each; the Plains no player chose are destroyed.
/// </summary>
public sealed class EngineRoundSixHundredFiftyEightTests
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

    // Taps all it may and saves its own Plains first.
    sealed class SavesOwn(PlayerId me) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets t => DecisionResponse.Of(t.Candidates.OrderBy(x => x.IsObject && state.Object(x.Object.Value)?.Controller == me ? 0 : 1).Take(t.Max)),
                YesNo => new DecisionResponse(Yes: true),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    [Fact]
    public void UnchosenPlainsAreDestroyed()
    {
        var game = Started(new SavesOwn(P0), new SavesOwn(P1));
        var party = Put(game, Cards.Named("Raiding Party"), 0);
        var orc = Put(game, Creature("Orc", "{R}", 1, 1, "Orc"), 0);
        var yours = Enumerable.Range(0, 3).Select(_ => Put(game, Cards.Basic("Plains"), 0)).ToList();
        var knight = Put(game, Creature("Knight", "{W}", 2, 2, "Knight"), 1);
        var theirs = Enumerable.Range(0, 4).Select(_ => Put(game, Cards.Basic("Plains"), 1)).ToList();
        Settle(game);
        game.Emit(new StepBegan(Step.Main1, P0));

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == party), P0);
        Settle(game);

        Assert.Equal(Zone.Graveyard, game.State.Object(orc).Zone);
        Assert.True(game.State.Object(knight).Tapped);
        // You tapped no white creature: none of yours saved. They tapped one: two of theirs saved.
        Assert.All(yours, x => Assert.Equal(Zone.Graveyard, game.State.Object(x).Zone));
        Assert.Equal(2, theirs.Count(x => game.State.Object(x).Zone == Zone.Battlefield));
    }
}
