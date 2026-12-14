using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and forty-four (override batch 630): Lightning Storm - any player may discard a land card while it's on the
/// stack to put two charge counters on it and choose a new target for it (a spell's own ability, OnlyWhileOnStack).
/// </summary>
public sealed class EngineRoundSevenHundredFortyFourTests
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

    /// <summary>Aims at the other player where it can, takes the first of anything else, says yes, and passes.</summary>
    sealed class Aiming(PlayerId at) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets when targets.Candidates.Contains(TargetRef.Of(at)) => DecisionResponse.Of([TargetRef.Of(at)]),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(targets.Min, 1))),
                ChooseAction => DecisionResponse.Pass,
                YesNo => new DecisionResponse(Yes: true),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                _ => new DecisionResponse(),
            };
    }

    static (Game Game, ObjectId Storm) Cast(bool theyHaveALand)
    {
        var game = Started(new Aiming(P1), new Aiming(P0));
        var storm = Put(game, Cards.Named("Lightning Storm"), 0, Zone.Hand);
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Basic("Mountain"), 0);
        if (theyHaveALand)
            Put(game, Cards.Basic("Plains"), 1, Zone.Hand);
        Settle(game);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == storm), P0);
        return (game, storm);
    }

    [Fact]
    public void TheyChargeItAndTurnItBack()
    {
        var (game, storm) = Cast(theyHaveALand: true);
        Assert.Contains(game.State.Stack, x => x.Spell == storm && x.Targets.Contains(TargetRef.Of(P1)));

        game.Take(game.LegalActions(P1).OfType<ActivateAbility>().Single(x => x.Source == storm), P1);
        Settle(game);

        Assert.Equal(15, game.State.Player(P0).Life);
        Assert.Equal(20, game.State.Player(P1).Life);
        Assert.Empty(game.State.Player(P1).Hand);
    }

    [Fact]
    public void LeftAloneItDealsThree()
    {
        var (game, _) = Cast(theyHaveALand: true);

        Settle(game);

        Assert.Equal(17, game.State.Player(P1).Life);
    }

    [Fact]
    public void NotWithoutALandToDiscardOrOnceItsGone()
    {
        var (game, storm) = Cast(theyHaveALand: false);
        Assert.DoesNotContain(game.LegalActions(P1).OfType<ActivateAbility>(), x => x.Source == storm);

        var (resolved, gone) = Cast(theyHaveALand: true);
        Settle(resolved);
        Assert.DoesNotContain(resolved.LegalActions(P1).OfType<ActivateAbility>(), x => x.Source == gone);
    }
}
