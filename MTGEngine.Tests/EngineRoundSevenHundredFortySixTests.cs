using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and forty-six (override batch 632): Vesuvan Shapeshifter - as it enters or is turned face up, it may become a
/// copy of another creature until it's turned face down (CopyLayer.UntilFaceDown), with "at the beginning of your upkeep, you may turn this
/// creature face down"; "is turned face down" is a trigger event now too.
/// </summary>
public sealed class EngineRoundSevenHundredFortySixTests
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

    static (Game Game, ObjectId Shifter) Shifted(bool copy)
    {
        var game = Started(new EagerAgent(yesNo: _ => copy), new PassiveAgent());
        Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), 1);
        var shifter = Put(game, Cards.Named("Vesuvan Shapeshifter"), 0);
        Settle(game);
        return (game, shifter);
    }

    [Fact]
    public void ItEntersAsACopy()
    {
        var (game, shifter) = Shifted(copy: true);

        Assert.Equal("Bear", game.State.Object(shifter).Card.Name);
        Assert.Equal((2, 2), Stats(game, shifter));
    }

    [Fact]
    public void ItMayDecline()
    {
        var (game, shifter) = Shifted(copy: false);

        Assert.Equal("Vesuvan Shapeshifter", game.State.Object(shifter).Card.Name);
    }

    [Fact]
    public void TurnedFaceDownAtUpkeepItIsItselfAgainAndCopiesAsItTurnsUp()
    {
        var (game, shifter) = Shifted(copy: true);

        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);

        var down = game.State.Object(shifter);
        Assert.True(down.FaceDown);
        Assert.Equal("Vesuvan Shapeshifter", down.Card.Name);

        game.TurnUp(shifter, pay: false);
        Settle(game);

        var up = game.State.Object(shifter);
        Assert.False(up.FaceDown);
        Assert.Equal("Bear", up.Card.Name);
    }
}
