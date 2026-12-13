using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round five hundred and six (override batch 394): Talent of the Telepath - cast an instant or sorcery from among the opponent's top
/// seven free, or up to two with spell mastery; the rest go to their graveyard.
/// </summary>
public sealed class EngineRoundFiveHundredSixTests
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

    static (Game Game, int Hand, List<ObjectId> Divinations) Telepath(bool mastery)
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        for (var i = 0; i < 4; i++)
            Put(game, Cards.Basic("Island"), 0);
        if (mastery)
        {
            Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Graveyard);
            Put(game, Cards.Named("Lava Spike"), 0, Zone.Graveyard);
        }
        var divinations = new List<ObjectId> { Put(game, Cards.Named("Divination"), 1, Zone.Library), Put(game, Cards.Named("Divination"), 1, Zone.Library) };
        Settle(game);
        var telepath = Put(game, Cards.Named("Talent of the Telepath"), 0, Zone.Hand);
        var hand = game.State.Player(P0).Hand.Count - 1;
        Cast(game, telepath);
        return (game, hand, divinations);
    }

    [Fact]
    public void WithSpellMasteryBothAreCast()
    {
        var (game, hand, divinations) = Telepath(mastery: true);

        Assert.Equal(hand + 4, game.State.Player(P0).Hand.Count);
        Assert.All(divinations, x => Assert.Equal(Zone.Graveyard, game.State.Object(x).Zone));
        Assert.Equal(5, game.State.Player(P1).Graveyard.Count(x => game.State.Object(x).Card.Name == "Plains"));
    }

    [Fact]
    public void WithoutItOnlyOne()
    {
        var (game, hand, _) = Telepath(mastery: false);

        Assert.Equal(hand + 2, game.State.Player(P0).Hand.Count);
        Assert.Equal(5, game.State.Player(P1).Graveyard.Count(x => game.State.Object(x).Card.Name == "Plains"));
    }
}
