using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round five hundred and ninety-seven (override batch 485): Brinebound Gift - a flying spirit when it enters and whenever the
/// enchanted creature becomes the target of an aura spell.
/// </summary>
public sealed class EngineRoundFiveHundredNinetySevenTests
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
        public ObjectId Target;

        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets when targets.Candidates.Contains(TargetRef.Of(Target)) => DecisionResponse.Of([TargetRef.Of(Target)]),
            ChooseAction => DecisionResponse.Pass,
            _ => new EagerAgent().Decide(state, decision),
        };
    }

    static int Spirits(Game game) => game.State.Battlefield.Count(x => x.Card.Subtypes.Contains("Spirit"));

    static (Game Game, Aim Agent, ObjectId Bear, ObjectId Elk) Ready()
    {
        var agent = new Aim();
        var game = Started(agent, new PassiveAgent());
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), 0);
        var elk = Put(game, Creature("Elk", "{3}{G}", 3, 3, "Elk"), 0);
        for (var i = 0; i < 2; i++)
            Put(game, Cards.Basic("Plains"), 0);
        Settle(game);
        var gift = Put(game, Cards.Named("Brine Comber // Brinebound Gift").Back, 0);
        game.Emit(new Attached(gift, bear));
        Settle(game);
        game.Emit(new StepBegan(Step.Main1, P0));
        return (game, agent, bear, elk);
    }

    [Fact]
    public void EnteringMakesASpirit()
    {
        var (game, _, _, _) = Ready();

        Assert.Equal(1, Spirits(game));
    }

    [Fact]
    public void AnAuraAimedAtTheEnchantedCreatureMakesAnother()
    {
        var (game, agent, bear, _) = Ready();
        agent.Target = bear;
        var strength = Put(game, Cards.Named("Holy Strength"), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == strength), P0);
        Settle(game);

        Assert.Equal(2, Spirits(game));
    }

    [Fact]
    public void AnAuraAimedElsewhereDoesnt()
    {
        var (game, agent, _, elk) = Ready();
        agent.Target = elk;
        var strength = Put(game, Cards.Named("Holy Strength"), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == strength), P0);
        Settle(game);

        Assert.Equal(1, Spirits(game));
    }
}
