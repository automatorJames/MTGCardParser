using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round five hundred and eighty-five (override batch 473): Vanille, Cheerful l'Cie - in your first main phase, with Fang, pay
/// {3}{b}{g} to meld them into Ragnarok, Divine Deliverance.
/// </summary>
public sealed class EngineRoundFiveHundredEightyFiveTests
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

    sealed class Payer(bool pay) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            YesNo => new DecisionResponse(Yes: pay),
            ChooseAttackers => DecisionResponse.Of(ImmutableList<ObjectId>.Empty),
            ChooseAction => DecisionResponse.Pass,
            _ => new EagerAgent().Decide(state, decision),
        };
    }

    static (Game Game, ObjectId Vanille) FirstMain(bool fang, bool pay)
    {
        var game = Started(new Payer(pay), new PassiveAgent());
        var vanille = Put(game, Cards.Named("Vanille, Cheerful l'Cie // Ragnarok, Divine Deliverance"), 0);
        if (fang)
            Put(game, Cards.Named("Fang, Fearless l'Cie // Ragnarok, Divine Deliverance"), 0);
        foreach (var land in new[] { "Swamp", "Swamp", "Swamp", "Swamp", "Forest" })
            Put(game, Cards.Basic(land), 0);
        Settle(game);
        game.PlayTurn(P0);
        return (game, vanille);
    }

    [Fact]
    public void PaidTheyMeld()
    {
        var (game, vanille) = FirstMain(fang: true, pay: true);

        Assert.Equal("Ragnarok, Divine Deliverance", game.State.Object(vanille).Card.Name);
        Assert.Equal(Zone.Battlefield, game.State.Object(vanille).Zone);
    }

    [Fact]
    public void UnpaidTheyStay()
    {
        var (game, vanille) = FirstMain(fang: true, pay: false);

        Assert.Null(game.State.Object(vanille).MeldedWith);
        Assert.Equal(Zone.Battlefield, game.State.Object(vanille).Zone);
    }

    [Fact]
    public void WithoutFangNoOffer()
    {
        var (game, vanille) = FirstMain(fang: false, pay: true);

        Assert.Null(game.State.Object(vanille).MeldedWith);
        Assert.Equal(5, game.State.Battlefield.Count(x => x.Card.IsLand && !x.Tapped));
    }
}
