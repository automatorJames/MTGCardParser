using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round five hundred and ninety-two (override batch 480): Disciples of the Inferno - a noncreature source you control deals 2 more
/// to a creature, battle or opponent.
/// </summary>
public sealed class EngineRoundFiveHundredNinetyTwoTests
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

    sealed class Aim : IDecisionMaker
    {
        public TargetRef Target;

        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets when targets.Candidates.Contains(Target) => DecisionResponse.Of([Target]),
            ChooseTargets => DecisionResponse.Of(ImmutableList<TargetRef>.Empty),
            ChooseAction => DecisionResponse.Pass,
            _ => new EagerAgent().Decide(state, decision),
        };
    }

    static Game Disciples(Aim agent, out ObjectId bear, out ObjectId shock)
    {
        var game = Started(agent, new PassiveAgent());
        var invasion = Put(game, Cards.Named("Invasion of Regatha // Disciples of the Inferno"), 0);
        Settle(game);
        game.Transform(invasion, toBack: true);
        Settle(game);
        bear = Put(game, Creature("Bear", "{1}{G}", 2, 5, "Bear"), 1);
        shock = Put(game, Cards.Named("Shock"), 0, Zone.Hand);
        Put(game, Cards.Basic("Mountain"), 0);
        Settle(game);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static void Shock(Game game, Aim agent, ObjectId shock, TargetRef target)
    {
        agent.Target = target;
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == shock), P0);
        Settle(game);
    }

    [Fact]
    public void ShockHitsAnOpponentForFour()
    {
        var agent = new Aim();
        var game = Disciples(agent, out _, out var shock);
        // (After whatever the invasion's own entering did.)
        var life = game.State.Player(P1).Life;
        Shock(game, agent, shock, TargetRef.Of(P1));

        Assert.Equal(life - 4, game.State.Player(P1).Life);
    }

    [Fact]
    public void ShockHitsACreatureForFour()
    {
        var agent = new Aim();
        var game = Disciples(agent, out var bear, out var shock);
        Shock(game, agent, shock, TargetRef.Of(bear));

        Assert.Equal(4, game.State.Object(bear).Damage);
    }

    [Fact]
    public void ShockingYourselfIsJustTwo()
    {
        var agent = new Aim();
        var game = Disciples(agent, out _, out var shock);
        Shock(game, agent, shock, TargetRef.Of(P0));

        Assert.Equal(18, game.State.Player(P0).Life);
    }
}
