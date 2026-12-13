using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round six hundred and seventy-eight (override batch 565): Acidic Dagger - for the turn, each non-wall creature the target
/// creature deals combat damage to is destroyed; if the target leaves the battlefield this turn, the dagger is sacrificed.
/// </summary>
public sealed class EngineRoundSixHundredSeventyEightTests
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

    // In its first main phase activates the dagger targeting its Knight, then attacks with the Knight.
    sealed class Wielder : IDecisionMaker
    {
        bool _done;
        public ObjectId Dagger { get; set; }
        public ObjectId Knight { get; set; }

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case ChooseAction choose when !_done && state.Step == Step.Main1 && choose.Options.OfType<ActivateAbility>().FirstOrDefault(x => x.Source == Dagger) is { } act:
                    _done = true;
                    return DecisionResponse.Choose(choose.Options.IndexOf(act));
                case ChooseTargets targets when targets.Candidates.Contains(TargetRef.Of(Knight)):
                    return DecisionResponse.Of([TargetRef.Of(Knight)]);
                case ChooseTargets targets:
                    return DecisionResponse.Of(targets.Candidates.Take(targets.Min));
                case ChooseAttackers attackers:
                    return DecisionResponse.Of(attackers.Candidates.Where(x => x == Knight));
                case ChooseAction:
                    return DecisionResponse.Pass;
                default:
                    return new DecisionResponse();
            }
        }
    }

    // Blocks with everything it can.
    sealed class Blocker : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseBlockers blockers => new DecisionResponse(Blocks: blockers.LegalBlocks),
            ChooseAttackers => DecisionResponse.Of(Enumerable.Empty<ObjectId>()),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
    }

    static (Game Game, ObjectId Dagger, ObjectId Blocker) Ready(int blockerPower, params string[] blockerTypes)
    {
        var wielder = new Wielder();
        var game = Started(wielder, new Blocker());
        for (var i = 0; i < 4; i++)
            Put(game, Cards.Basic("Plains"), 0);
        wielder.Dagger = Put(game, Cards.Named("Acidic Dagger"), 0);
        wielder.Knight = Put(game, Creature("Knight", "{1}{W}", 3, 3), 0);
        var blocker = Put(game, Creature("Big", "{3}{G}", blockerPower, 6, blockerTypes), 1);
        Settle(game);
        game.PlayTurn(P0);
        return (game, wielder.Dagger, blocker);
    }

    [Fact]
    public void ANonWallItDamagesIsDestroyed()
    {
        var (game, dagger, blocker) = Ready(1);

        Assert.Equal(Zone.Graveyard, game.State.Object(blocker).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(dagger).Zone);
    }

    [Fact]
    public void AWallItDamagesSurvives()
    {
        var (game, _, blocker) = Ready(1, "Wall");

        Assert.Equal(Zone.Battlefield, game.State.Object(blocker).Zone);
    }

    [Fact]
    public void WhenTheKnightDiesTheDaggerIsSacrificed()
    {
        var (game, dagger, blocker) = Ready(4, "Wall");

        Assert.Equal(Zone.Battlefield, game.State.Object(blocker).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(dagger).Zone);
    }
}
