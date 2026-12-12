using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round four hundred and two (override batch 291): The Eternal Wanderer - its -4 keeps one chosen creature of each player's and
/// has each player sacrifice the rest of theirs.
/// </summary>
public sealed class EngineRoundFourHundredTwoTests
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

    static (Game Game, ObjectId Wanderer) MinusFour(int mine, int theirs)
    {
        var game = Started();
        var wanderer = Put(game, Cards.Named("The Eternal Wanderer"), 0);
        for (var i = 0; i < mine; i++)
            Put(game, Creature($"Bear {i}", "{1}{G}", 2, 2), 0);
        for (var i = 0; i < theirs; i++)
            Put(game, Creature($"Ogre {i}", "{2}{R}", 3, 3), 1);
        Settle(game);
        var minus = game.LegalActions(P0).OfType<ActivateAbility>().Where(a => a.Source == wanderer).OrderBy(a => a.Index).Last();
        game.Take(minus, P0);
        Settle(game);
        return (game, wanderer);
    }

    static int Creatures(Game game, PlayerId player) => game.State.Battlefield.Count(x => x.Controller == player && x.Card.IsCreature);

    [Fact]
    public void EachPlayerKeepsOneChosenCreature()
    {
        var (game, wanderer) = MinusFour(mine: 3, theirs: 2);

        Assert.Equal(1, Creatures(game, P0));
        Assert.Equal(1, Creatures(game, P1));
        Assert.Equal(Zone.Battlefield, game.State.Object(wanderer).Zone);
        Assert.Equal(3, game.State.Player(P0).Graveyard.Count + game.State.Player(P1).Graveyard.Count);
    }

    [Fact]
    public void AnOpponentWithNoCreaturesLosesNothing()
    {
        var (game, _) = MinusFour(mine: 2, theirs: 0);

        Assert.Equal(1, Creatures(game, P0));
        Assert.Equal(0, Creatures(game, P1));
    }
}
