using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round four hundred and ninety-three (override batch 381): Surgical Extraction - exile any number of the cards with the targeted
/// graveyard card's name from its owner's graveyard, hand and library.
/// </summary>
public sealed class EngineRoundFourHundredNinetyThreeTests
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

    // Extirpate's search had only looked in the library: the graveyard and hand copies, and the targeted card itself, stayed.
    [Theory]
    [InlineData("Surgical Extraction")]
    [InlineData("Extirpate")]
    public void ExilesTheSameNamedCardsEverywhere(string name)
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        Put(game, Cards.Basic("Swamp"), 0);
        var bolt = Cards.Named("Lightning Bolt");
        var buried = Put(game, bolt, 1, Zone.Graveyard);
        var held = Put(game, bolt, 1, Zone.Hand);
        var deep = Put(game, bolt, 1, Zone.Library);
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), 1, Zone.Hand);
        Settle(game);

        Cast(game, Put(game, Cards.Named(name), 0, Zone.Hand));

        Assert.All(new[] { buried, held, deep }, x => Assert.Equal(Zone.Exile, game.State.Object(x).Zone));
        Assert.Equal(Zone.Hand, game.State.Object(bear).Zone);
    }

    [Fact]
    public void NotABasicLand()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        Put(game, Cards.Basic("Swamp"), 0);
        Put(game, Cards.Basic("Forest"), 1, Zone.Graveyard);
        Settle(game);
        var extraction = Put(game, Cards.Named("Surgical Extraction"), 0, Zone.Hand);

        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), c => c.Card == extraction);
    }
}
