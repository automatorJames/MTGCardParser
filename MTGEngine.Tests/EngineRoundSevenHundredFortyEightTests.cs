using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and forty-eight (override batch 634): Swirl the Mists - a color word chosen as it enters (ChooseEffect
/// ColorWord, recorded as the chosen "Color"); every color word in the text of spells and permanents is that word while it stays
/// (ColorWordsBecomeChosen, Game.ApplyStandingTextChanges, ended with the source by Game.EndLapsedCopies).
/// </summary>
public sealed class EngineRoundSevenHundredFortyEightTests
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

    static (Game Game, ObjectId Swirl, ObjectId Knight, ObjectId Merfolk) Board(string chosen)
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        Put(game, Cards.Named("Crusade"), 0);
        var knight = Put(game, Creature("Knight", "{1}{W}", 2, 2, "Knight"), 0);
        var merfolk = Put(game, Creature("Merfolk", "{1}{U}", 2, 2, "Merfolk"), 0);
        var swirl = Put(game, Cards.Named("Swirl the Mists"), 0);
        if (chosen is not null)
            game.Emit(new ChoiceRecorded(swirl, "Color", chosen));
        Settle(game);
        return (game, swirl, knight, merfolk);
    }

    [Fact]
    public void ColorWordsAreTheChosenOne()
    {
        var (game, _, knight, merfolk) = Board("Blue");

        Assert.Equal((2, 2), Stats(game, knight));
        Assert.Equal((3, 3), Stats(game, merfolk));
    }

    [Fact]
    public void NoWordNoChange()
    {
        var (game, _, knight, merfolk) = Board(null);

        Assert.Equal((3, 3), Stats(game, knight));
        Assert.Equal((2, 2), Stats(game, merfolk));
    }

    [Fact]
    public void TheTextIsItsOwnAgainOnceItLeaves()
    {
        var (game, swirl, knight, merfolk) = Board("Blue");

        game.Emit(new ZoneMoved(swirl, Zone.Battlefield, Zone.Graveyard, P0));
        Settle(game);

        Assert.Equal((3, 3), Stats(game, knight));
        Assert.Equal((2, 2), Stats(game, merfolk));
    }
}
