using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round five hundred (override batch 388): Kotose, the Silent Spider - exile an opponent's graveyard card and every card with its
/// name from their graveyard, hand, and library; while you control Kotose you may play one of them, with mana of any color.
/// </summary>
public sealed class EngineRoundFiveHundredTests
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

    static (Game Game, ObjectId Kotose, List<ObjectId> Bolts) Setup()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        foreach (var land in new[] { "Island", "Swamp", "Swamp", "Swamp", "Swamp", "Swamp" })
            Put(game, Cards.Basic(land), 0);
        Put(game, Cards.Basic("Forest"), 1, Zone.Graveyard);
        var bolt = Cards.Named("Lightning Bolt");
        var bolts = new List<ObjectId> { Put(game, bolt, 1, Zone.Graveyard), Put(game, bolt, 1, Zone.Hand), Put(game, bolt, 1, Zone.Library) };
        Settle(game);
        var kotose = Put(game, Cards.Named("Kotose, the Silent Spider"), 0, Zone.Hand);
        Cast(game, kotose);
        return (game, kotose, bolts);
    }

    static bool Castable(Game game, ObjectId card) => game.LegalActions(P0).OfType<CastSpell>().Any(c => c.Card == card);

    [Fact]
    public void ExilesTheNamesakesToPlayOneWithAnyMana()
    {
        var (game, _, bolts) = Setup();

        Assert.All(bolts, x => Assert.Equal(Zone.Exile, game.State.Object(x).Zone));
        Assert.All(bolts, x => Assert.True(Castable(game, x)));

        Cast(game, bolts[1]);

        Assert.Equal(Zone.Graveyard, game.State.Object(bolts[1]).Zone);
        Assert.False(Castable(game, bolts[0]));
        Assert.False(Castable(game, bolts[2]));
    }

    [Fact]
    public void OnlyWhileYouControlKotose()
    {
        var (game, kotose, bolts) = Setup();

        game.MoveToZone(kotose, Zone.Graveyard, P0);

        Assert.All(bolts, x => Assert.False(Castable(game, x)));
    }
}
