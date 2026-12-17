using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round six hundred and eighty-seven (override batch 574): Winter's Chill - X at most the snow lands you control; each target
/// attacker's controller pays {2} (nothing happens), {1} (combat damage to and by it prevented) or nothing (destroyed at end of combat).
/// </summary>
public sealed class EngineRoundSixHundredEightySevenTests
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

    // Answers yes/no from a queue; passes.
    sealed class Answers(params bool[] answers) : IDecisionMaker
    {
        readonly Queue<bool> _answers = new(answers);

        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            YesNo => new DecisionResponse(Yes: _answers.Count > 0 && _answers.Dequeue()),
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(1, targets.Min))),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
    }

    // Chooses X as told and every target offered.
    sealed class Chiller(int x) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseNumber number => new DecisionResponse(Number: Math.Min(x, number.Max)),
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(targets.Min, 1))),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
    }

    static CardDefinition Snow(string name) => new(name, ManaCost.Free, ["Basic", "Snow"], ["Land"], ["Island"], null, null, null, [], [], []);

    static (Game Game, ObjectId Chill, List<ObjectId> Attackers) Ready(int snow, IDecisionMaker defender)
    {
        var game = Started(new Chiller(3), defender);
        for (var i = 0; i < snow; i++)
            Put(game, Snow("Snow-Covered Island"), 0);
        for (var i = 0; i < 4 - snow; i++)
            Put(game, Cards.Basic("Island"), 0);
        var chill = Put(game, Cards.Named("Winter's Chill"), 0, Zone.Hand);
        var attackers = Enumerable.Range(0, 3).Select(i => Put(game, Creature($"Raider {i}", "{1}{R}", 2, 2), 1)).ToList();
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Basic("Mountain"), 1);
        Settle(game);
        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        game.Emit(new StepBegan(Step.DeclareAttackers, P1));
        game.Emit(new AttackersDeclared(P1, [.. attackers]));
        return (game, chill, attackers);
    }

    [Fact]
    public void TwoPaysOnePreventsNoneDestroys()
    {
        // The first pays {2}; the second, with one Mountain left, isn't asked for {2} (round 946) and pays {1}; the third has
        // nothing left to pay with.
        var (game, chill, raiders) = Ready(3, new Answers(true, true, false, false, false));

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == chill), P0);
        Settle(game);
        var guard = Put(game, Creature("Guard", "{1}{W}", 1, 1), 0);
        game.DealDamage(guard, TargetRef.Of(raiders[0]), 1, combat: true);
        game.DealDamage(guard, TargetRef.Of(raiders[1]), 1, combat: true);
        game.DealDamage(raiders[1], TargetRef.Of(P0), 2, combat: true);
        var life = game.State.Player(P0).Life;
        game.Emit(new StepBegan(Step.EndCombat, P1));
        Settle(game);

        Assert.Equal(1, game.State.Object(raiders[0]).Damage);
        Assert.Equal(0, game.State.Object(raiders[1]).Damage);
        Assert.Equal(20, life);
        Assert.Equal(Zone.Battlefield, game.State.Object(raiders[0]).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(raiders[1]).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(raiders[2]).Zone);
    }

    [Fact]
    public void XIsBoundedBySnowLands()
    {
        var (game, chill, raiders) = Ready(1, new Answers());

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == chill), P0);
        Settle(game);
        game.Emit(new StepBegan(Step.EndCombat, P1));
        Settle(game);

        Assert.Equal(1, raiders.Count(x => game.State.Object(x).Zone == Zone.Graveyard));
    }
}
