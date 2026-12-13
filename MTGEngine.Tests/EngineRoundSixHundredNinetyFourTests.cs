using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round six hundred and ninety-four (override batch 581): Plargg and Nassari - each player exiles until a nonland card; the
/// opponent picks one of those; you may cast up to two of the others free (ChooseCards' rest, LeftoverCards).
/// </summary>
public sealed class EngineRoundSixHundredNinetyFourTests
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

    // The opponent: picks the card named Pick among those offered.
    sealed class Picker(string pick) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Where(x => x.IsObject && state.Object(x.Object.Value)?.Card.Name == pick).Take(1)),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
    }

    // You: casts what it may (or not), aiming burn at P1.
    sealed class Burner(bool cast) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            YesNo => new DecisionResponse(Yes: cast),
            ChooseTargets targets when targets.Candidates.Any(x => x.IsPlayer) => DecisionResponse.Of(targets.Candidates.Where(x => x.IsPlayer && x.Player == P1).Take(1)),
            ChooseTargets targets => DecisionResponse.Of(cast ? targets.Candidates.Take(targets.Max) : targets.Candidates.Take(targets.Min)),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
    }

    static Game Upkeep(string opponentPicks, bool cast)
    {
        var game = Started(new Burner(cast), new Picker(opponentPicks));
        Put(game, Cards.Named("Plargg and Nassari"), 0);
        Put(game, Cards.Named("Lava Axe"), 0, Zone.Library);
        Put(game, Cards.Basic("Mountain"), 0, Zone.Library);
        Put(game, Cards.Named("Lava Spike"), 1, Zone.Library);
        Put(game, Cards.Basic("Mountain"), 1, Zone.Library);
        Settle(game);
        game.Emit(new TurnBegan(game.State.Turn + 1, P0));
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);
        return game;
    }

    [Fact]
    public void TheOpponentTakesTheAxeYouCastTheSpike()
    {
        var game = Upkeep("Lava Axe", cast: true);

        Assert.Equal(17, game.State.Player(P1).Life);
        Assert.Equal(Zone.Exile, game.State.Objects.Values.Single(x => x.Card.Name == "Lava Axe").Zone);
    }

    [Fact]
    public void TheOpponentTakesTheSpikeYouCastTheAxe()
    {
        var game = Upkeep("Lava Spike", cast: true);

        Assert.Equal(15, game.State.Player(P1).Life);
    }

    [Fact]
    public void DecliningCastsNothing()
    {
        var game = Upkeep("Lava Axe", cast: false);

        Assert.Equal(20, game.State.Player(P1).Life);
        Assert.Equal(Zone.Exile, game.State.Objects.Values.Single(x => x.Card.Name == "Lava Spike").Zone);
    }
}
