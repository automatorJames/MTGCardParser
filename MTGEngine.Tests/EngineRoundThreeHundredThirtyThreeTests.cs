using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round three hundred and thirty-three (override batch 222): Tidal Flats - for each attacking creature without flying, a
/// ForEachOf over the attackers of an UnlessPaid by that creature's controller, your blockers of it gaining first strike.
/// </summary>
public sealed class EngineRoundThreeHundredThirtyThreeTests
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

    static bool FirstStrike(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id)).HasKeyword("FirstStrike");

    static (Game Game, ObjectId Blocker, ObjectId Idle) Flats(bool opponentPays)
    {
        var game = Started(second: new EagerAgent(_ => opponentPays));
        var flats = Put(game, Cards.Named("Tidal Flats"), 0);
        var blocker = Put(game, Creature("Wall", "{1}", 0, 4), 0);
        var idle = Put(game, Creature("Bystander", "{1}", 1, 1), 0);
        var attacker = Put(game, Creature("Bear", "{1}{G}", 2, 2), 1);
        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        game.Emit(new StepBegan(Step.DeclareAttackers, P1));
        game.Emit(new AttackersDeclared(P1, [attacker]));
        game.Emit(new StepBegan(Step.DeclareBlockers, P1));
        game.Emit(new BlockersDeclared(P1, [(blocker, attacker)]));
        Settle(game);
        if (opponentPays)
            game.Emit(new ManaAdded(P1, Color.Green, 1));
        game.Emit(new ManaAdded(P0, Color.Blue, 2));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(a => a.Source == flats), P0);
        Settle(game);
        return (game, blocker, idle);
    }

    [Fact]
    public void UnpaidTheBlockerGainsFirstStrike()
    {
        var (game, blocker, idle) = Flats(opponentPays: false);

        Assert.True(FirstStrike(game, blocker));
        Assert.False(FirstStrike(game, idle));
    }

    [Fact]
    public void PayingOneKeepsFirstStrikeAway()
    {
        var (game, blocker, _) = Flats(opponentPays: true);

        Assert.False(FirstStrike(game, blocker));
        Assert.Equal(0, game.State.Player(P1).Pool.Total);
    }
}
