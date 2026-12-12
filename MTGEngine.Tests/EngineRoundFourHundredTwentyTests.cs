using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round four hundred and twenty (override batch 309): Concerted Effort - at each upkeep, creatures you control gain each listed
/// keyword (landwalk and protection by kind) a creature you control has, until end of turn.
/// </summary>
public sealed class EngineRoundFourHundredTwentyTests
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

    sealed class Watcher : IDecisionMaker
    {
        public ObjectId Bear;
        public readonly HashSet<string> Seen = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (state.Object(Bear) is { Zone: Zone.Battlefield } bear)
                Seen.UnionWith(Characteristics.Of(state, bear).Keywords);
            return decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min)),
                YesNo => new DecisionResponse(Yes: false),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
        }
    }

    static (Game Game, Watcher Watch, ObjectId Bear) TheirTurn(bool effort)
    {
        var watch = new Watcher();
        var game = Started(watch, watch);
        if (effort)
            Put(game, Cards.Named("Concerted Effort"), 0);
        Put(game, Creature("Drake", "{1}{U}", 2, 2) with { Keywords = ["Flying", "ProtectionFromRed", "Swampwalk", "Menace"] }, 0);
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2), 0);
        // An opponent's trampler isn't a creature you control.
        Put(game, Creature("Wurm", "{4}{G}", 5, 5) with { Keywords = ["Trample"] }, 1);
        watch.Bear = bear;
        Settle(game);
        game.PlayTurn(P1);
        return (game, watch, bear);
    }

    [Fact]
    public void YourCreaturesShareTheListedKeywordsUntilEndOfTurn()
    {
        var (game, watch, bear) = TheirTurn(effort: true);

        Assert.Contains("Flying", watch.Seen);
        Assert.Contains("ProtectionFromRed", watch.Seen);
        Assert.Contains("Swampwalk", watch.Seen);
        Assert.DoesNotContain("Menace", watch.Seen);
        Assert.DoesNotContain("Trample", watch.Seen);
        // Gone with the turn.
        Assert.DoesNotContain("Flying", Characteristics.Of(game.State, game.State.Object(bear)).Keywords);
    }

    [Fact]
    public void WithoutItNothingIsShared()
    {
        var (_, watch, _) = TheirTurn(effort: false);

        Assert.DoesNotContain("Flying", watch.Seen);
    }
}
