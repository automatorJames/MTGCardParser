using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round six hundred and sixty-nine (override batch 557): Niko, Light of Hope - exile your nonlegendary creature; your shards become
/// copies of it until the next end step, when it returns under its owner's control.
/// </summary>
public sealed class EngineRoundSixHundredSixtyNineTests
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

    // Targets its own nonlegendary creatures, recording what it was offered.
    sealed class Mine : IDecisionMaker
    {
        public List<ObjectId> Offered { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case ChooseTargets t:
                    Offered.AddRange(t.Candidates.Where(x => x.IsObject).Select(x => x.Object.Value));
                    return DecisionResponse.Of(t.Candidates.Take(Math.Max(1, t.Min)));
                case YesNo:
                    return new DecisionResponse(Yes: false);
                case ChooseAction:
                    return DecisionResponse.Pass;
                default:
                    return new DecisionResponse();
            }
        }
    }

    static (Game Game, Mine You, ObjectId Bear, List<GameObject> Shards, ObjectId Hero, ObjectId Theirs) Activated()
    {
        var you = new Mine();
        var game = Started(you, new PassiveAgent());
        Put(game, Cards.Basic("Plains"), 0);
        Put(game, Cards.Basic("Plains"), 0);
        var hero = Put(game, new CardDefinition("Hero", ManaCost.Parse("{1}{W}"), ["Legendary"], ["Creature"], [], 3, 3, null, [], [], [Color.White]), 0);
        var theirs = Put(game, Creature("Theirs", "{1}{G}", 2, 2), 1);
        var niko = Put(game, Cards.Named("Niko, Light of Hope"), 0);
        Settle(game);
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2), 0);
        Settle(game);
        var shards = game.State.Battlefield.Where(x => x.Controller == P0 && x.Card.Subtypes.Contains("Shard")).ToList();
        game.Emit(new StepBegan(Step.Main1, P0));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == niko), P0);
        Settle(game);
        return (game, you, bear, shards, hero, theirs);
    }

    [Fact]
    public void ShardsBecomeCopiesUntilItReturns()
    {
        var (game, _, bear, shards, _, _) = Activated();

        Assert.Equal(2, shards.Count);
        Assert.Equal(Zone.Exile, game.State.Object(bear).Zone);
        Assert.All(shards, x => Assert.Equal("Bear", game.State.Object(x.Id).Card.Name));
        Assert.All(shards, x => Assert.Equal(2, Characteristics.Of(game.State, game.State.Object(x.Id)).Power));

        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);

        Assert.Equal(Zone.Battlefield, game.State.Object(bear).Zone);
        Assert.Equal(P0, game.State.Object(bear).Controller);
    }

    [Fact]
    public void OnlyYourNonlegendaryCreatures()
    {
        var (_, you, bear, _, hero, theirs) = Activated();

        Assert.Contains(bear, you.Offered);
        Assert.DoesNotContain(hero, you.Offered);
        Assert.DoesNotContain(theirs, you.Offered);
    }
}
