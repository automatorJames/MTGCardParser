using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round four hundred and fifty-seven (override batch 346): Elvish Refueler - during your turn, until you activate one, exhaust
/// abilities may be activated as though they hadn't been.
/// </summary>
public sealed class EngineRoundFourHundredFiftySevenTests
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

    /// <summary>At its first main phase of <see cref="Turn"/>, whether the refueler's exhaust is offered, then activates it.</summary>
    sealed class Refueling : IDecisionMaker
    {
        public ObjectId Refueler;
        public int Turn = -1;
        public bool? OfferedThen, OfferedAfter;

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseAction choose && state.Turn == Turn && state.Step == Step.Main1)
            {
                var exhaust = choose.Options.OfType<ActivateAbility>().FirstOrDefault(x => x.Source == Refueler);
                if (OfferedThen is null)
                {
                    OfferedThen = exhaust is not null;
                    if (exhaust is not null)
                        return DecisionResponse.Choose(choose.Options.IndexOf(exhaust));
                }
                else if (OfferedAfter is null && state.Stack.Count == 0)
                    OfferedAfter = exhaust is not null;
            }
            return decision is ChooseAction ? DecisionResponse.Pass : new DecisionResponse();
        }
    }

    static (Game Game, ObjectId Refueler, Refueling You) Exhausted()
    {
        var you = new Refueling();
        var game = Started(you, new PassiveAgent());
        var refueler = Put(game, Cards.Named("Elvish Refueler"), 0);
        you.Refueler = refueler;
        for (var i = 0; i < 2; i++)
            Put(game, Cards.Basic("Forest"), 0);
        Settle(game);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == refueler), P0);
        Settle(game);
        return (game, refueler, you);
    }

    [Fact]
    public void NotTwiceInOneTurn()
    {
        var (game, refueler, _) = Exhausted();

        Assert.Equal(1, game.State.Object(refueler).CountersOf("+1/+1"));
        Assert.DoesNotContain(game.LegalActions(P0), x => x is ActivateAbility a && a.Source == refueler);
    }

    [Fact]
    public void AgainOnYourNextTurnOnce()
    {
        var (game, refueler, you) = Exhausted();
        game.PlayTurn(P1);
        you.Turn = game.State.Turn + 1;

        game.PlayTurn(P0);

        Assert.True(you.OfferedThen);
        Assert.Equal(2, game.State.Object(refueler).CountersOf("+1/+1"));
        Assert.False(you.OfferedAfter);
    }

    // Only during your turn.
    [Fact]
    public void NotOnTheirTurn()
    {
        var (game, refueler, you) = Exhausted();
        you.Turn = game.State.Turn + 1;

        game.PlayTurn(P1);

        Assert.False(you.OfferedThen);
        Assert.Equal(1, game.State.Object(refueler).CountersOf("+1/+1"));
    }
}
