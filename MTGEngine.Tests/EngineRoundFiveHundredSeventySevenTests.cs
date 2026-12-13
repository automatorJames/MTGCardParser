using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round five hundred and seventy-seven (override batch 465): Lagrella, the Magpie - other creatures exiled until it leaves, the
/// ones you own coming back with two +1/+1 counters, the opponent's coming back to them bare.
/// </summary>
public sealed class EngineRoundFiveHundredSeventySevenTests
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

    sealed class Picker : IDecisionMaker
    {
        public HashSet<ObjectId> Picks = [];

        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Where(x => x.IsObject && Picks.Contains(x.Object.Value))),
            _ => new EagerAgent().Decide(state, decision),
        };
    }

    static (Game Game, ObjectId Lagrella, ObjectId Bear, ObjectId Elk) Exiled()
    {
        var you = new Picker();
        var game = Started(you, new PassiveAgent());
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), 0);
        var elk = Put(game, Creature("Elk", "{3}{G}", 3, 3, "Elk"), 1);
        Settle(game);
        you.Picks = [bear, elk];
        var lagrella = Put(game, Cards.Named("Lagrella, the Magpie"), 0);
        Settle(game);
        return (game, lagrella, bear, elk);
    }

    static int PlusOnes(Game game, ObjectId id) => game.State.Object(id).Counters?.GetValueOrDefault("+1/+1") ?? 0;

    [Fact]
    public void BothGoToExile()
    {
        var (game, _, bear, elk) = Exiled();

        Assert.Equal(Zone.Exile, game.State.Object(bear).Zone);
        Assert.Equal(Zone.Exile, game.State.Object(elk).Zone);
    }

    [Fact]
    public void WhenItLeavesMineComesBackBigger()
    {
        var (game, lagrella, bear, elk) = Exiled();
        game.MoveToZone(lagrella, Zone.Graveyard, P0);
        Settle(game);

        var back = game.State.Battlefield.Single(x => x.Card.Name == "Bear");
        Assert.Equal(P0, back.Controller);
        Assert.Equal(2, PlusOnes(game, back.Id));
        var theirs = game.State.Battlefield.Single(x => x.Card.Name == "Elk");
        Assert.Equal(P1, theirs.Controller);
        Assert.Equal(0, PlusOnes(game, theirs.Id));
    }

    [Fact]
    public void NotTwoOfOnePlayers()
    {
        var you = new Picker();
        var game = Started(you, new PassiveAgent());
        var elk = Put(game, Creature("Elk", "{3}{G}", 3, 3, "Elk"), 1);
        var ox = Put(game, Creature("Ox", "{3}{W}", 2, 4, "Ox"), 1);
        Settle(game);
        you.Picks = [elk, ox];
        Put(game, Cards.Named("Lagrella, the Magpie"), 0);
        Settle(game);

        Assert.Equal(1, new[] { elk, ox }.Count(x => game.State.Object(x).Zone == Zone.Exile));
    }
}
