using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round six hundred and eighty-eight (override batch 575): Primitive Justice - two multikickers ({1}{R} and {1}{G}), each payment
/// another target artifact; each {1}{G} also 1 life (TimesKickedWith, per-cost payments kept as "Kicker:{cost}#n").
/// </summary>
public sealed class EngineRoundSixHundredEightyEightTests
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

    // Pays each multikicker once when told to; takes every target offered.
    sealed class Kicker(bool kick) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            YesNo pay => new DecisionResponse(Yes: kick && pay.Prompt.Contains("paid 0 times")),
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Max)),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
    }

    static CardDefinition Relic(int i) => new($"Relic {i}", ManaCost.Parse("{2}"), [], ["Artifact"], [], null, null, null, [], [], []);

    static (Game Game, List<ObjectId> Relics) Cast(bool kick)
    {
        var game = Started(new Kicker(kick), new PassiveAgent());
        for (var i = 0; i < 3; i++)
        {
            Put(game, Cards.Basic("Mountain"), 0);
            Put(game, Cards.Basic("Forest"), 0);
        }
        var justice = Put(game, Cards.Named("Primitive Justice"), 0, Zone.Hand);
        var relics = Enumerable.Range(0, 4).Select(i => Put(game, Relic(i), 1)).ToList();
        Settle(game);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == justice), P0);
        Settle(game);
        return (game, relics);
    }

    [Fact]
    public void EachKickerAnotherArtifactAndGreenGivesLife()
    {
        var (game, relics) = Cast(kick: true);

        Assert.Equal(3, relics.Count(x => game.State.Object(x).Zone == Zone.Graveyard));
        Assert.Equal(21, game.State.Player(P0).Life);
    }

    [Fact]
    public void UnkickedOneArtifactNoLife()
    {
        var (game, relics) = Cast(kick: false);

        Assert.Equal(1, relics.Count(x => game.State.Object(x).Zone == Zone.Graveyard));
        Assert.Equal(20, game.State.Player(P0).Life);
    }
}
