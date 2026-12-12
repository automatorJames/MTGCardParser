using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round three hundred and eighty-one (override batch 270): Polukranos, Engine of Ruin - two 3/3 Phyrexian Hydra tokens (reach,
/// lifelink) when it or another nontoken hydra you control dies; Shinryu's choice of opponent is the only opponent (two-player).
/// </summary>
public sealed class EngineRoundThreeHundredEightyOneTests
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

    static ObjectId Polukranos(Game game)
    {
        var polukranos = Put(game, Cards.Named("Polukranos Reborn // Polukranos, Engine of Ruin"), 0);
        game.Emit(new Transformed(polukranos));
        return polukranos;
    }

    static List<GameObject> Hydras(Game game) =>
        game.State.Battlefield.Where(x => x.Card.IsToken && x.Card.Subtypes.Contains("Hydra")).ToList();

    [Fact]
    public void AnotherHydraDyingMakesTwoTokens()
    {
        var game = Started();
        Polukranos(game);
        var other = Put(game, Creature("Old Hydra", "{2}{G}", 3, 3, "Hydra"), 0);

        game.MoveToZone(other, Zone.Graveyard);
        Settle(game);

        var tokens = Hydras(game);
        Assert.Equal(2, tokens.Count);
        Assert.Contains(tokens, t => Characteristics.Of(game.State, t).Keywords.Contains("Reach"));
        Assert.Contains(tokens, t => Characteristics.Of(game.State, t).Keywords.Contains("Lifelink"));
        Assert.All(tokens, t => Assert.Equal((3, 3), (Characteristics.Of(game.State, t).Power, Characteristics.Of(game.State, t).Toughness)));
    }

    [Fact]
    public void PolukranosItselfDyingCounts()
    {
        var game = Started();
        var polukranos = Polukranos(game);

        game.MoveToZone(polukranos, Zone.Graveyard);
        Settle(game);

        Assert.Equal(2, Hydras(game).Count);
    }

    [Fact]
    public void ATokenHydraOrANonHydraDoesNot()
    {
        var game = Started();
        Polukranos(game);
        var token = Put(game, Creature("Token Hydra", "{0}", 1, 1, "Hydra") with { IsToken = true }, 0);
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2), 0);
        var theirs = Put(game, Creature("Their Hydra", "{2}{G}", 3, 3, "Hydra"), 1);

        foreach (var id in new[] { token, bear, theirs })
            game.MoveToZone(id, Zone.Graveyard);
        Settle(game);

        Assert.Empty(Hydras(game));
    }
}
