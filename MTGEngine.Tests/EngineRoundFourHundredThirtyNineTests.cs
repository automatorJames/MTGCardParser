using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round four hundred and thirty-nine (override batch 328): Archmage Ascension - with six or more quest counters, a draw may be a
/// search of your library for any card instead.
/// </summary>
public sealed class EngineRoundFourHundredThirtyNineTests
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

    // Says yes, and picks the wanted card wherever it's offered.
    sealed class Seeker : IDecisionMaker
    {
        public ObjectId Wanted;

        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            YesNo => new DecisionResponse(Yes: true),
            ChooseTargets targets when targets.Candidates.Any(x => x.IsObject && x.Object == Wanted) => DecisionResponse.Of([TargetRef.Of(Wanted)]),
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(1, targets.Min))),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
    }

    // A draw with Archmage Ascension holding that many quest counters, a Lightning Bolt at the bottom of the library.
    static (Game Game, ObjectId Bolt, ObjectId Top) Drew(int quests)
    {
        var you = new Seeker();
        var game = Started(you, new PassiveAgent());
        var ascension = Put(game, Cards.Named("Archmage Ascension"), 0);
        if (quests > 0)
            game.Emit(new CountersChanged(ascension, "quest", quests));
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Hand);
        game.MoveToZone(bolt, Zone.Library, P0, position: game.State.Player(P0).Library.Count);
        you.Wanted = bolt;
        Settle(game);
        var top = game.State.Player(P0).Library[0];
        game.Draw(P0, 1);
        Settle(game);
        return (game, bolt, top);
    }

    [Fact]
    public void WithSixQuestCountersADrawFindsAnyCard()
    {
        var (game, bolt, top) = Drew(quests: 6);

        Assert.Equal(Zone.Hand, game.State.Object(bolt).Zone);
        // Instead of the draw: the top card wasn't drawn.
        Assert.Equal(Zone.Library, game.State.Object(top).Zone);
    }

    [Fact]
    public void NotWithFive()
    {
        var (game, bolt, top) = Drew(quests: 5);

        Assert.Equal(Zone.Library, game.State.Object(bolt).Zone);
        Assert.Equal(Zone.Hand, game.State.Object(top).Zone);
    }
}
