using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round five hundred and seventy-four (override batch 462): Shadrix Silverquill - at the beginning of combat, two modes, one for
/// you and one for the opponent, or none.
/// </summary>
public sealed class EngineRoundFiveHundredSeventyFourTests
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

    /// <summary>Takes modes by their words, in the order printed, each for the player beside it.</summary>
    sealed class Modes(params (string Words, PlayerId For)[] wanted) : IDecisionMaker
    {
        int _mode, _target;

        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseOne { Prompt: "Choose a mode" } one => DecisionResponse.Choose(one.Options.FindIndex(x => x.Contains(wanted[_mode].Words, StringComparison.OrdinalIgnoreCase) && ++_mode > 0)),
            ChooseTargets => DecisionResponse.Of([TargetRef.Of(wanted[_target++].For)]),
            _ => new EagerAgent().Decide(state, decision),
        };
    }

    static (Game Game, ObjectId Bear, ObjectId Elk, int TheirHand) Combat(params (string, PlayerId)[] modes)
    {
        var game = Started(new Modes(modes), new PassiveAgent());
        Put(game, Cards.Named("Shadrix Silverquill"), 0);
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), 0);
        var elk = Put(game, Creature("Elk", "{3}{G}", 3, 3, "Elk"), 1);
        Settle(game);
        var hand = game.State.Player(P1).Hand.Count;
        game.Emit(new StepBegan(Step.BeginCombat, P0));
        Settle(game);
        return (game, bear, elk, hand);
    }

    static int Inklings(Game game, PlayerId player) => game.State.Battlefield.Count(x => x.IsToken && x.Controller == player && x.Card.Subtypes.Contains("Inkling"));

    [Fact]
    public void AnInklingForMeACardForThem()
    {
        var (game, _, _, hand) = Combat(("inkling", P0), ("draw", P1));

        Assert.Equal(1, Inklings(game, P0));
        Assert.Equal(0, Inklings(game, P1));
        Assert.Equal(hand + 1, game.State.Player(P1).Hand.Count);
        Assert.Equal(19, game.State.Player(P1).Life);
    }

    [Fact]
    public void CountersForMeAnInklingForThem()
    {
        var (game, bear, elk, _) = Combat(("inkling", P1), ("+1/+1 counter", P0));

        Assert.Equal(1, game.State.Object(bear).Counters?.GetValueOrDefault("+1/+1") ?? 0);
        Assert.Equal(0, game.State.Object(elk).Counters?.GetValueOrDefault("+1/+1") ?? 0);
        Assert.Equal(1, Inklings(game, P1));
        Assert.Equal(20, game.State.Player(P1).Life);
    }

    [Fact]
    public void OrNothing()
    {
        var (game, bear, _, hand) = Combat((Game.NoMode, P0));

        Assert.Equal(0, Inklings(game, P0) + Inklings(game, P1));
        Assert.Equal(hand, game.State.Player(P1).Hand.Count);
        Assert.Equal(0, game.State.Object(bear).Counters?.GetValueOrDefault("+1/+1") ?? 0);
    }
}
