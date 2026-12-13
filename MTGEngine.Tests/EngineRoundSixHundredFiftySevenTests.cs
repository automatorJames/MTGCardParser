using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round six hundred and fifty-seven (override batch 545): Plague of Vermin - rounds of paying any amount of life, starting with you,
/// until no one pays (PayLifeRounds); each player creates a 1/1 black rat per life they paid.
/// </summary>
public sealed class EngineRoundSixHundredFiftySevenTests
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

    // Pays the scripted amounts in turn, then nothing.
    sealed class Pays(params int[] amounts) : IDecisionMaker
    {
        int round;

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseNumber => new DecisionResponse(Number: round < amounts.Length ? amounts[round++] : 0),
                ChooseTargets t => DecisionResponse.Of(t.Candidates.Take(t.Min > 0 ? t.Min : t.Max)),
                YesNo => new DecisionResponse(Yes: true),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    [Fact]
    public void RatsForTheLifeEachPaid()
    {
        var game = Started(new Pays(2, 1), new Pays(4));
        for (var i = 0; i < 7; i++)
            Put(game, Cards.Basic("Swamp"), 0);
        var plague = Put(game, Cards.Named("Plague of Vermin"), 0, Zone.Hand);
        Settle(game);
        game.Emit(new StepBegan(Step.Main1, P0));
        var (life0, life1) = (game.State.Player(P0).Life, game.State.Player(P1).Life);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == plague), P0);
        Settle(game);

        // Round one: 2 and 4; round two: 1 and none; round three: none, and it ends.
        Assert.Equal(life0 - 3, game.State.Player(P0).Life);
        Assert.Equal(life1 - 4, game.State.Player(P1).Life);
        Assert.Equal(3, game.State.Battlefield.Count(x => x.IsToken && x.Controller == P0 && x.Card.Subtypes.Contains("Rat")));
        Assert.Equal(4, game.State.Battlefield.Count(x => x.IsToken && x.Controller == P1 && x.Card.Subtypes.Contains("Rat")));
    }

    [Fact]
    public void NoOnePaysNoRats()
    {
        var game = Started(new Pays(), new Pays());
        for (var i = 0; i < 7; i++)
            Put(game, Cards.Basic("Swamp"), 0);
        var plague = Put(game, Cards.Named("Plague of Vermin"), 0, Zone.Hand);
        Settle(game);
        game.Emit(new StepBegan(Step.Main1, P0));

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == plague), P0);
        Settle(game);

        Assert.DoesNotContain(game.State.Battlefield, x => x.IsToken);
        Assert.Equal(Zone.Graveyard, game.State.Object(plague).Zone);
    }
}
