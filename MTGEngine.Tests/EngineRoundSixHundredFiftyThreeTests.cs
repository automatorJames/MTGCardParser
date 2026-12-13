using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round six hundred and fifty-three (override batch 541): Whims of the Fates - each player separates the permanents they control into
/// three piles (SeparateIntoPiles now makes more than two) and sacrifices one of them at random.
/// </summary>
public sealed class EngineRoundSixHundredFiftyThreeTests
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

    // Makes piles of one, one and the rest, remembering them.
    sealed class Splitter : IDecisionMaker
    {
        public List<List<TargetRef>> Piles { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case ChooseTargets t when t.Prompt.StartsWith("Separate into piles"):
                {
                    var pile = t.Candidates.Take(1).ToList();
                    Piles.Add(pile);
                    if (Piles.Count == 2)
                        Piles.Add(t.Candidates.Skip(1).ToList());
                    return DecisionResponse.Of(pile);
                }
                case ChooseTargets t:
                    return DecisionResponse.Of(t.Candidates.Take(t.Min > 0 ? t.Min : t.Max));
                case YesNo:
                    return new DecisionResponse(Yes: true);
                case ChooseOne:
                    return new DecisionResponse(0);
                case ChooseAction:
                    return DecisionResponse.Pass;
                default:
                    return new DecisionResponse();
            }
        }
    }

    [Fact]
    public void EachPlayerSacrificesOneOfTheirThreePiles()
    {
        var (you, them) = (new Splitter(), new Splitter());
        var game = Started(you, them);
        for (var i = 0; i < 6; i++)
            Put(game, Cards.Basic("Mountain"), 0);
        for (var i = 0; i < 3; i++)
        {
            Put(game, Creature($"Bear {i}", "{1}{G}", 2, 2), 0);
            Put(game, Creature($"Cub {i}", "{G}", 1, 1), 1);
        }
        var whims = Put(game, Cards.Named("Whims of the Fates"), 0, Zone.Hand);
        Settle(game);
        game.Emit(new StepBegan(Step.Main1, P0));

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == whims), P0);
        Settle(game);

        foreach (var (player, splitter) in new[] { (P0, you), (P1, them) })
        {
            Assert.Equal(3, splitter.Piles.Count);
            var sacrificed = game.Log.OfType<Sacrificed>().Where(x => x.Player == player).Select(x => TargetRef.Of(x.Object)).ToHashSet();
            Assert.Contains(splitter.Piles, pile => pile.ToHashSet().SetEquals(sacrificed));
            Assert.All(splitter.Piles.SelectMany(x => x), x => Assert.Equal(sacrificed.Contains(x) ? Zone.Graveyard : Zone.Battlefield, game.State.Object(x.Object.Value).Zone));
        }
    }
}
