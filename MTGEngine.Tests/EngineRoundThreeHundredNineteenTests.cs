using System.Collections.Immutable;
using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round three hundred and nineteen (override batch 208): two-player readings. Celestial Convergence (a tie for
/// highest life between the two players is a draw), Oath of Ghouls (the opponent's graveyard has fewer creature cards
/// than the upkeep player's) and Angel of Destiny (each player this creature attacked this turn, the new history event
/// <c>ThisAttackedThemThisTurn</c>).
/// </summary>
public sealed class EngineRoundThreeHundredNineteenTests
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

    static void Omens(Game game, ObjectId convergence, int left)
    {
        var now = game.State.Object(convergence).CounterMap.GetValueOrDefault("omen");
        game.Emit(new CountersChanged(convergence, "omen", left - now));
    }

    [Theory]
    [InlineData(0, 0, null)]
    [InlineData(5, 0, 0)]
    [InlineData(0, 5, 1)]
    public void CelestialConvergenceEndsTheGameWhenTheLastOmenGoes(int p0Gain, int p1Gain, int? winner)
    {
        var game = Started();
        var convergence = Put(game, Cards.Named("Celestial Convergence"), 0);
        Omens(game, convergence, 1);
        game.Emit(new LifeChanged(P0, p0Gain, "test"));
        game.Emit(new LifeChanged(P1, p1Gain, "test"));

        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);

        Assert.True(game.State.Over);
        Assert.Equal(winner is null ? null : new PlayerId(winner.Value), game.State.Winner);
    }

    [Fact]
    public void CelestialConvergenceDoesNothingWhileOmensRemain()
    {
        var game = Started();
        var convergence = Put(game, Cards.Named("Celestial Convergence"), 0);
        Omens(game, convergence, 2);

        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);

        Assert.False(game.State.Over);
        Assert.Equal(1, game.State.Object(convergence).CounterMap.GetValueOrDefault("omen"));
    }

    [Theory]
    [InlineData(2, 1, true)]
    [InlineData(2, 2, false)]
    public void OathOfGhoulsReturnsACreatureWhenTheOpponentsGraveyardHasFewer(int mine, int theirs, bool returns)
    {
        var game = Started();
        Put(game, Cards.Named("Oath of Ghouls"), 0);
        var dead = Enumerable.Range(1, mine).Select(i => Put(game, Creature($"Ghoul {i}", "{B}", 1, 1, "Zombie"), 0, Zone.Graveyard)).ToList();
        for (var i = 1; i <= theirs; i++)
            Put(game, Creature($"Their Ghoul {i}", "{B}", 1, 1, "Zombie"), 1, Zone.Graveyard);

        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);

        Assert.Equal(returns ? 1 : 0, dead.Count(id => game.State.Object(id).Zone == Zone.Hand));
    }

    [Fact]
    public void OathOfGhoulsHelpsTheOpponentOnTheirUpkeepToo()
    {
        var game = Started(second: new EagerAgent());
        Put(game, Cards.Named("Oath of Ghouls"), 0);
        var theirs = Enumerable.Range(1, 2).Select(i => Put(game, Creature($"Their Ghoul {i}", "{B}", 1, 1, "Zombie"), 1, Zone.Graveyard)).ToList();

        game.Emit(new StepBegan(Step.Upkeep, P1));
        Settle(game);

        Assert.Equal(1, theirs.Count(id => game.State.Object(id).Zone == Zone.Hand));
    }

    [Theory]
    [InlineData(15, true, true)]
    [InlineData(14, true, false)]
    [InlineData(15, false, false)]
    public void AngelOfDestinyBeatsThePlayerItAttacked(int gained, bool attackedPlayer, bool loses)
    {
        var game = Started();
        var angel = Put(game, Cards.Named("Angel of Destiny"), 0);
        var walker = Put(game, new CardDefinition("Test Walker", ManaCost.Parse("{3}"), [], ["Planeswalker"], ["Jace"], null, null, 4, [], [], []), 1);
        game.Emit(new LifeChanged(P0, gained, "test"));
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [angel], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(angel, attackedPlayer ? TargetRef.Of(P1) : TargetRef.Of(walker))));

        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);

        Assert.Equal(loses, game.State.Player(P1).Lost);
        Assert.False(game.State.Player(P0).Lost);
    }
}
