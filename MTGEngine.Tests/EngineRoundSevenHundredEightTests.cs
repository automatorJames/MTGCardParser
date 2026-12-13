using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and eight (override batch 595): Delina, Wild Mage - on 15-20, one of those tokens and you may roll again
/// (an optional Repeat of the attack trigger's process: the roll and its table again, the target kept).
/// </summary>
public sealed class EngineRoundSevenHundredEightTests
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

    // A game whose first d20 after setup is 15 or more, found by trying seeds and reading a copy of the random source.
    static (Game Game, List<int> Rolls) Attacking(bool again)
    {
        for (var seed = 0; seed < 200; seed++)
        {
            var game = Game.Start([Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30))], [new EagerAgent(yesNo: _ => again), new PassiveAgent()], seed: seed, handSize: 0, shuffle: false);
            game.Emit(new StepBegan(Step.Main1, P0));
            var delina = Put(game, Cards.Named("Delina, Wild Mage"), 0);
            Settle(game);
            game.Emit(new AttackersDeclared(P0, [delina]));
            var copy = game.Rng.Copy();
            var rolls = Enumerable.Range(0, 60).Select(_ => copy.Next(1, 21)).ToList();
            if (rolls[0] < 15)
                continue;
            Settle(game);
            return (game, rolls);
        }
        throw new InvalidOperationException("no seed");
    }

    static int Tokens(Game game) => game.State.Battlefield.Count(x => x.IsToken);

    [Fact]
    public void RollingAgainMakesATokenForEachRoll()
    {
        var (game, rolls) = Attacking(again: true);

        var expected = 1 + rolls.TakeWhile(x => x >= 15).Count();
        Assert.Equal(expected, Tokens(game));
        Assert.True(expected >= 2);
        Assert.All(game.State.Battlefield.Where(x => x.IsToken), x => Assert.True(x.Tapped && x.Attacking));
    }

    [Fact]
    public void NotRollingAgainMakesOne()
    {
        var (game, _) = Attacking(again: false);

        Assert.Equal(1, Tokens(game));
    }
}
