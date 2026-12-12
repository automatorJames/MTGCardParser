using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round four hundred and thirty-four (override batch 323): Tapestry Warden - creatures you control with toughness greater than
/// power station permanents using their toughness.
/// </summary>
public sealed class EngineRoundFourHundredThirtyFourTests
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

    // Activates the station once, tapping Tapper.
    sealed class Stationer : IDecisionMaker
    {
        public ObjectId Station, Tapper;
        bool _done;

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case ChooseAction choose when !_done && choose.Options.OfType<ActivateAbility>().FirstOrDefault(x => x.Source == Station) is { } station:
                    _done = true;
                    return DecisionResponse.Choose(choose.Options.IndexOf(station));
                case ChooseTargets targets when targets.Candidates.Any(x => x.IsObject && x.Object == Tapper):
                    return DecisionResponse.Of([TargetRef.Of(Tapper)]);
                case ChooseAttackers:
                    return DecisionResponse.Of(ImmutableList<ObjectId>.Empty);
                case ChooseBlockers:
                    return new DecisionResponse(Blocks: []);
                case ChooseAction:
                    return DecisionResponse.Pass;
                default:
                    return new DecisionResponse();
            }
        }
    }

    static int ChargeAfterStationing(bool warden, int power, int toughness)
    {
        var you = new Stationer();
        var game = Started(you, new Stationer());
        you.Station = Put(game, Cards.Named("Galvanizing Sawship"), 0);
        you.Tapper = Put(game, Creature("Wall", "{1}", power, toughness), 0);
        if (warden)
            Put(game, Cards.Named("Tapestry Warden"), 0);
        Settle(game);
        game.PlayTurn(P0);
        Assert.True(game.State.Object(you.Tapper).Tapped);
        return game.State.Object(you.Station).CountersOf("charge");
    }

    [Fact]
    public void AHighToughnessCreatureStationsByToughness() => Assert.Equal(4, ChargeAfterStationing(warden: true, power: 1, toughness: 4));

    [Fact]
    public void NotWithoutTheWarden() => Assert.Equal(1, ChargeAfterStationing(warden: false, power: 1, toughness: 4));

    [Fact]
    public void NotWhenPowerIsntLess() => Assert.Equal(3, ChargeAfterStationing(warden: true, power: 3, toughness: 2));
}
