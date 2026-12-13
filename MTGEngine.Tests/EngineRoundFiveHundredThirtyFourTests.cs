using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round five hundred and thirty-four (override batch 422): Nameless Race - as it enters, pay any amount of life, at most the white
/// nontoken permanents your opponents control plus the white cards in their graveyards; its power and toughness are the life paid.
/// </summary>
public sealed class EngineRoundFiveHundredThirtyFourTests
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

    sealed class PaysAll : IDecisionMaker
    {
        readonly EagerAgent eager = new();

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseNumber asked ? new DecisionResponse(Number: asked.Max) : eager.Decide(state, decision);
    }

    static (Game Game, ObjectId Race) Entered(bool white)
    {
        var game = Started(new PaysAll(), new PassiveAgent());
        for (var i = 0; i < 4; i++)
            Put(game, Cards.Basic("Swamp"), 0);
        if (white)
        {
            Put(game, Creature("Knight", "{1}{W}", 2, 2, "Knight"), 1);
            Put(game, Creature("Cleric", "{W}", 1, 1, "Cleric"), 1, Zone.Graveyard);
        }
        Put(game, Creature("Ogre", "{2}{R}", 3, 3, "Ogre"), 1);
        Settle(game);
        var race = Put(game, Cards.Named("Nameless Race"), 0, Zone.Hand);
        Cast(game, race);
        Settle(game);
        return (game, race);
    }

    [Fact]
    public void PaysUpToTheWhiteCount()
    {
        var (game, race) = Entered(white: true);

        Assert.Equal(18, game.State.Player(P0).Life);
        var traits = Characteristics.Of(game.State, game.State.Object(race));
        Assert.Equal(Zone.Battlefield, game.State.Object(race).Zone);
        Assert.Equal(2, traits.Power);
        Assert.Equal(2, traits.Toughness);
    }

    [Fact]
    public void NothingWhiteNothingPaid()
    {
        var (game, race) = Entered(white: false);

        Assert.Equal(20, game.State.Player(P0).Life);
        Assert.Equal(Zone.Graveyard, game.State.Object(race).Zone);
    }
}
