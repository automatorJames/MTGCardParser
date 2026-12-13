using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and thirty-eight (override batch 624): Channel - an emblem until end of turn ("pay 1 life: add {c}"):
/// an emblem's activated abilities are offered to its owner, and an emblem with a duration ceases in that turn's cleanup.
/// </summary>
public sealed class EngineRoundSevenHundredThirtyEightTests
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

    static (Game Game, ObjectId Emblem) Channelled()
    {
        var game = Started(new EagerAgent(yesNo: _ => true), new EagerAgent(yesNo: _ => true));
        var channel = Put(game, Cards.Named("Channel"), 0, Zone.Hand);
        Put(game, Cards.Basic("Forest"), 0);
        Put(game, Cards.Basic("Forest"), 0);
        Settle(game);
        Cast(game, channel);
        Settle(game);
        var emblem = game.State.Objects.Values.Single(x => x.Zone == Zone.Command && x.Controller == P0).Id;
        return (game, emblem);
    }

    [Fact]
    public void PayOneLifeForColorlessAsOftenAsYouLike()
    {
        var (game, emblem) = Channelled();

        for (var i = 0; i < 3; i++)
            game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == emblem), P0);

        Assert.Equal(17, game.State.Player(P0).Life);
        Assert.Equal(3, game.State.Player(P0).Pool.Total);
    }

    [Fact]
    public void TheOpponentCantActivateIt()
    {
        var (game, emblem) = Channelled();

        Assert.DoesNotContain(game.LegalActions(P1).OfType<ActivateAbility>(), x => x.Source == emblem);
    }

    [Fact]
    public void ItEndsWithTheTurn()
    {
        var (game, emblem) = Channelled();

        game.Emit(new StepBegan(Step.Cleanup, P0));
        game.Run(maxTurns: 2);

        Assert.Null(game.State.Object(emblem));
    }
}
