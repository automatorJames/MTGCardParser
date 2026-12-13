using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and ten (Chorus of the Conclave, no override): as an additional cost to cast creature spells you may pay any
/// amount of mana, and that creature enters with that many additional +1/+1 counters (Game.AnyAmountForCounters, an entry rider).
/// </summary>
public sealed class EngineRoundSevenHundredTenTests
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

    static (Game Game, ObjectId Bear) Chorus(int paid, bool chorus = true)
    {
        var game = Started(new EagerAgent(pickNumber: _ => paid), new PassiveAgent());
        for (var i = 0; i < 4; i++)
            Put(game, Cards.Basic("Forest"), 0);
        if (chorus)
            Put(game, Cards.Named("Chorus of the Conclave"), 0);
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), 0, Zone.Hand);
        Settle(game);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == bear), P0);
        Settle(game);
        return (game, bear);
    }

    static int Counters(Game game, ObjectId id) => game.State.Object(id).Counters?.GetValueOrDefault("+1/+1") ?? 0;

    [Fact]
    public void PayingTwoMoreGivesTwoCounters()
    {
        var (game, bear) = Chorus(paid: 2);

        Assert.Equal(Zone.Battlefield, game.State.Object(bear).Zone);
        Assert.Equal(2, Counters(game, bear));
        Assert.All(game.State.Battlefield.Where(x => x.Card.Name == "Forest"), x => Assert.True(x.Tapped));
    }

    [Fact]
    public void PayingNothingGivesNone()
    {
        var (game, bear) = Chorus(paid: 0);

        Assert.Equal(0, Counters(game, bear));
        Assert.Equal(2, game.State.Battlefield.Count(x => x.Card.Name == "Forest" && !x.Tapped));
    }

    [Fact]
    public void WithoutChorusNoExtraCost()
    {
        var (game, bear) = Chorus(paid: 2, chorus: false);

        Assert.Equal(0, Counters(game, bear));
    }
}
