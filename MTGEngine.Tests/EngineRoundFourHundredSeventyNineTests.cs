using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round four hundred and seventy-nine (override batch 368): Triskaidekaphobia - at the beginning of your upkeep, choose one: each
/// player with exactly 13 life loses the game, then each player gains 1 life; or the same, then each player loses 1 life.
/// </summary>
public sealed class EngineRoundFourHundredSeventyNineTests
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

    sealed class ModeAgent(int mode) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseOne one when one.Prompt.StartsWith("Choose a mode") => new DecisionResponse(mode),
                ChooseOne => new DecisionResponse(0),
                YesNo => new DecisionResponse(Yes: false),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static Game Upkeep(int opponentLife, int mode)
    {
        var game = Started(new ModeAgent(mode), new PassiveAgent());
        Put(game, Cards.Named("Triskaidekaphobia"), 0);
        Settle(game);
        game.Emit(new LifeChanged(P1, opponentLife - 20, "test"));
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);
        return game;
    }

    [Fact]
    public void ThirteenLosesThenEveryoneGains()
    {
        var game = Upkeep(13, 0);

        Assert.True(game.State.Player(P1).Lost);
        Assert.False(game.State.Player(P0).Lost);
    }

    [Fact]
    public void OtherwiseEveryoneGainsOne()
    {
        var game = Upkeep(14, 0);

        Assert.False(game.State.Player(P1).Lost);
        Assert.Equal(15, game.State.Player(P1).Life);
        Assert.Equal(21, game.State.Player(P0).Life);
    }

    [Fact]
    public void OrEveryoneLosesOne()
    {
        var game = Upkeep(14, 1);

        Assert.False(game.State.Player(P1).Lost);
        Assert.Equal(13, game.State.Player(P1).Life);
        Assert.Equal(19, game.State.Player(P0).Life);
    }
}
