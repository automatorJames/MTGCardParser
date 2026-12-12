using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round three hundred and forty-two (override batch 231): Garnet, Princess of Alexandria - as she attacks, a lore counter
/// off each of any number of your sagas, a +1/+1 counter on her for each removed.
/// </summary>
public sealed class EngineRoundThreeHundredFortyTwoTests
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

    /// <summary>Picks every candidate offered, or none; says yes; passes otherwise.</summary>
    sealed class Picker(bool all) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(all ? targets.Candidates : targets.Candidates.Take(targets.Min)),
                YesNo => new DecisionResponse(Yes: true),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    /// <summary>A saga without chapters, so its lore counters stay put.</summary>
    static CardDefinition Saga(string name) => new(name, ManaCost.Parse("{1}"), [], ["Enchantment"], ["Saga"], null, null, null, [], [], []);

    static (Game Game, ObjectId Garnet, ObjectId[] Sagas) Attack(bool all)
    {
        var game = Started(new Picker(all));
        var garnet = Put(game, Cards.Named("Garnet, Princess of Alexandria"), 0);
        var sagas = new[] { Put(game, Saga("Tale One"), 0), Put(game, Saga("Tale Two"), 0) };
        // (Each has a lore counter from entering; two more makes three.)
        foreach (var saga in sagas)
            game.Emit(new CountersChanged(saga, "lore", 2, P0));
        Settle(game);
        game.Emit(new AttackersDeclared(P0, [garnet]));
        game.CheckStateAndTriggers();
        Settle(game);
        return (game, garnet, sagas);
    }

    [Fact]
    public void EachSagaChosenGivesHerACounter()
    {
        var (game, garnet, sagas) = Attack(all: true);

        Assert.Equal(2, game.State.Object(garnet).CountersOf("+1/+1"));
        Assert.All(sagas, x => Assert.Equal(2, game.State.Object(x).CountersOf("lore")));
    }

    [Fact]
    public void ChoosingNoneLeavesThemBe()
    {
        var (game, garnet, sagas) = Attack(all: false);

        Assert.Equal(0, game.State.Object(garnet).CountersOf("+1/+1"));
        Assert.All(sagas, x => Assert.Equal(3, game.State.Object(x).CountersOf("lore")));
    }
}
