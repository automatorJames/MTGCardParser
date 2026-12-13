using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round six hundred and sixty-one (override batch 549): Cloak and Dagger, Entwined - the opponent reveals their hand, and a nonland card
/// from it or the chosen creature of theirs is exiled until Cloak and Dagger leave the battlefield.
/// </summary>
public sealed class EngineRoundSixHundredSixtyOneTests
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

    // Targets the other player's things; picks the preferred card when offered.
    sealed class Picks(PlayerId me, Func<ObjectId> preferred) : IDecisionMaker
    {
        public List<TargetRef> Offered { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case ChooseTargets t when t.Candidates.Contains(TargetRef.Of(preferred())):
                    Offered.AddRange(t.Candidates);
                    return DecisionResponse.Of([TargetRef.Of(preferred())]);
                case ChooseTargets t:
                    return DecisionResponse.Of(t.Candidates.Where(x => !x.IsObject || state.Object(x.Object.Value)?.Controller != me).Take(Math.Max(1, t.Min)));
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

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ExilesACardOrTheCreatureUntilTheyLeave(bool fromHand)
    {
        ObjectId wanted = default;
        var you = new Picks(P0, () => wanted);
        var game = Started(you, new PassiveAgent());
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2), 1);
        var divination = Put(game, Cards.Named("Divination"), 1, Zone.Hand);
        var island = Put(game, Cards.Basic("Island"), 1, Zone.Hand);
        wanted = fromHand ? divination : bear;
        Settle(game);
        var cloak = Put(game, Cards.Named("Cloak and Dagger, Entwined"), 0);
        Settle(game);

        Assert.Equal(Zone.Exile, game.State.Object(wanted).Zone);
        Assert.Equal(fromHand ? Zone.Battlefield : Zone.Hand, game.State.Object(fromHand ? bear : divination).Zone);
        Assert.DoesNotContain(TargetRef.Of(island), you.Offered);

        game.Destroy(cloak);
        Settle(game);
        Assert.Equal(fromHand ? Zone.Hand : Zone.Battlefield, game.State.Object(wanted).Zone);
    }
}
