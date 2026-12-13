using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round six hundred and sixty-four (override batch 552): Omnath, Locus of All - at your first main phase, look at the top card; with
/// three or more colored mana symbols (TotalOf ColoredManaSymbols: colored, hybrid, Phyrexian) you may reveal it for three mana in any
/// combination of its colors (AnyCombination with a Producer); either way it goes to your hand.
/// </summary>
public sealed class EngineRoundSixHundredSixtyFourTests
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

    // Says yes; picks each color in turn from what it is offered, remembering the offers.
    sealed class Picker : IDecisionMaker
    {
        int _next;
        public List<ImmutableList<string>> Offers { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case ChooseOne { Prompt: "Choose a color" } one:
                    Offers.Add(one.Options);
                    return new DecisionResponse(_next++ % one.Options.Count);
                case YesNo:
                    return new DecisionResponse(Yes: true);
                case ChooseOne:
                    return new DecisionResponse(0);
                case ChooseAction:
                    return DecisionResponse.Pass;
                default:
                    return new DecisionResponse();
            }
        }
    }

    static (Game Game, Picker You, ObjectId Top) Ready(string cost, params Color[] colors)
    {
        var you = new Picker();
        var game = Started(you, new PassiveAgent());
        Put(game, Cards.Named("Omnath, Locus of All"), 0);
        foreach (var seeded in game.State.Player(P0).Library.ToList())
            game.MoveToZone(seeded, Zone.Exile, P0);
        var top = Put(game, new CardDefinition("Top", ManaCost.Parse(cost), [], ["Artifact"], [], null, null, null, [], [], [.. colors]), 0, Zone.Library);
        Settle(game);
        game.Emit(new StepBegan(Step.Main1, P0));
        Settle(game);
        return (game, you, top);
    }

    [Fact]
    public void ThreeColoredSymbolsAddThreeManaOfItsColors()
    {
        var (game, you, top) = Ready("{W}{U}{B}", Color.White, Color.Blue, Color.Black);

        Assert.Equal(Zone.Hand, game.State.Object(top).Zone);
        Assert.Equal(3, game.State.Player(P0).Pool.Total);
        Assert.All(you.Offers, x => Assert.Equal(["White", "Blue", "Black"], x));
        Assert.Equal(1, game.State.Player(P0).Pool.Of(Color.White));
        Assert.Equal(1, game.State.Player(P0).Pool.Of(Color.Blue));
        Assert.Equal(1, game.State.Player(P0).Pool.Of(Color.Black));
    }

    [Fact]
    public void HybridSymbolsCount()
    {
        var (game, you, top) = Ready("{W/U}{W/U}{R}", Color.White, Color.Blue, Color.Red);

        Assert.Equal(Zone.Hand, game.State.Object(top).Zone);
        Assert.Equal(3, game.State.Player(P0).Pool.Total);
        Assert.All(you.Offers, x => Assert.Equal(["White", "Blue", "Red"], x));
    }

    [Fact]
    public void TwoColoredSymbolsJustGoToHand()
    {
        var (game, you, top) = Ready("{3}{G}{G}", Color.Green);

        Assert.Equal(Zone.Hand, game.State.Object(top).Zone);
        Assert.Equal(0, game.State.Player(P0).Pool.Total);
        Assert.Empty(you.Offers);
    }
}
