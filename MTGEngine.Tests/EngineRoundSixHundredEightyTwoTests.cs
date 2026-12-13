using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round six hundred and eighty-two (override batch 569): Drain Power - the target player taps each untapped land they control for
/// mana, then loses all their unspent mana, which the caster adds (ManaDrained).
/// </summary>
public sealed class EngineRoundSixHundredEightyTwoTests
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

    // Targets the opponent where it may; passes.
    sealed class Drainer : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets when targets.Candidates.Contains(TargetRef.Of(P1)) => DecisionResponse.Of([TargetRef.Of(P1)]),
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min)),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
    }

    [Fact]
    public void TheirLandsAndFloatingManaBecomeYours()
    {
        var game = Started(new Drainer(), new PassiveAgent());
        Put(game, Cards.Basic("Island"), 0);
        Put(game, Cards.Basic("Island"), 0);
        var drain = Put(game, Cards.Named("Drain Power"), 0, Zone.Hand);
        var forests = new[] { Put(game, Cards.Basic("Forest"), 1), Put(game, Cards.Basic("Forest"), 1) };
        var mountain = Put(game, Cards.Basic("Mountain"), 1);
        var tapped = Put(game, Cards.Basic("Forest"), 1);
        game.Emit(new Tapped(tapped));
        Settle(game);
        game.Emit(new ManaAdded(P1, Color.Red, 1));

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == drain), P0);
        Settle(game);

        Assert.All(forests.Append(mountain), x => Assert.True(game.State.Object(x).Tapped));
        Assert.True(game.State.Player(P1).Pool.IsEmpty);
        Assert.Equal(2, game.State.Player(P0).Pool.Colored.GetValueOrDefault(Color.Green));
        Assert.Equal(2, game.State.Player(P0).Pool.Colored.GetValueOrDefault(Color.Red));
        Assert.Equal(0, game.State.Player(P0).Pool.Colored.GetValueOrDefault(Color.Blue));
    }
}
