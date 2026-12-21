using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// "During any turn you attacked with this creature, you may play that card" (Goblin Researcher), "… with a token" (Neyali) and
/// "… with three or more creatures" (Boros Strike-Captain): the exiled card is playable only in a turn the attack happened.
/// </summary>
public sealed class TimingAttackedWithPlayTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class EagerAgent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min > 0 ? targets.Min : targets.Max)),
                YesNo => new DecisionResponse(Yes: true),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new EagerAgent(), new PassiveAgent(), 0);
        game.Emit(new TurnBegan(2, P0));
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

    static ObjectId Exiled(Game game) => game.State.Objects.Values.Single(x => x.Zone == Zone.Exile && x.Owner == P0).Id;

    static void Attack(Game game, params ObjectId[] attackers)
    {
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [.. attackers], attackers.ToImmutableDictionary(x => x, _ => TargetRef.Of(P1))));
        Settle(game);
        game.Emit(new StepBegan(Step.Main2, P0));
    }

    static bool CanPlay(Game game, ObjectId card) => game.LegalActions(P0).Any(x => x is PlayLand land && land.Card == card);

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void Goblin_researcher_plays_the_card_only_in_a_turn_it_attacked(bool attacked, bool playable)
    {
        var game = Started();
        var researcher = Put(game, Cards.Named("Goblin Researcher"), 0);
        Settle(game);
        var card = Exiled(game);
        Assert.False(CanPlay(game, card));

        var other = Put(game, Cards.Basic("Forest") with { Name = "Bear", Types = ["Creature"], Power = 2, Toughness = 2 }, 0);
        Attack(game, attacked ? researcher : other);

        Assert.Equal(playable, CanPlay(game, card));
    }

    [Fact]
    public void Boros_strike_captain_needs_three_attackers_in_the_turn_the_card_is_played()
    {
        var game = Started();
        var captain = Put(game, Cards.Named("Boros Strike-Captain"), 0);
        var bears = Enumerable.Range(0, 2).Select(_ => Put(game, Cards.Basic("Forest") with { Name = "Bear", Types = ["Creature"], Power = 2, Toughness = 2 }, 0)).ToList();
        Attack(game, captain, bears[0], bears[1]);
        var card = Exiled(game);
        Assert.True(CanPlay(game, card));

        // A later turn: no attack yet, then only two attackers.
        game.Emit(new TurnBegan(4, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        Assert.False(CanPlay(game, card));
        Attack(game, captain, bears[0]);
        Assert.False(CanPlay(game, card));
    }
}
