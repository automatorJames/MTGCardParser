using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>"Whenever you cast your first spell with {x} in its mana cost each turn": the spells counted are those with {x}, and "x" is that spell's X.</summary>
public sealed class TriggerFirstSpellWithXTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Aims at the opponent where it can, says yes, and picks the largest number.</summary>
    sealed class FaceAgent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.OrderBy(x => x.IsPlayer && x.Player == P1 ? 0 : 1).Take(Math.Max(1, targets.Min))),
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
        return id;
    }

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Mountain"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new FaceAgent(), new FaceAgent(), 0);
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

    static void Mountains(Game game, int count)
    {
        for (var i = 0; i < count; i++)
            Put(game, Cards.Basic("Mountain"), 0);
    }

    [Fact]
    public void Nev_takes_the_first_x_spells_x_in_counters_once_a_turn()
    {
        var game = Started();
        var nev = Put(game, Cards.Named("Nev, the Practical Dean"), 0);
        Mountains(game, 6);
        Settle(game);

        // A spell without {x} first doesn't use up the turn's first.
        Cast(game, Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Hand));
        Assert.Equal(0, game.State.Object(nev).CountersOf("+1/+1"));

        // Blaze for X = 4 (five mountains left).
        Cast(game, Put(game, Cards.Named("Blaze"), 0, Zone.Hand));
        Assert.Equal(4, game.State.Object(nev).CountersOf("+1/+1"));

        // The second spell with {x} this turn adds nothing.
        Mountains(game, 2);
        Cast(game, Put(game, Cards.Named("Blaze"), 0, Zone.Hand));
        Assert.Equal(4, game.State.Object(nev).CountersOf("+1/+1"));
    }

    [Fact]
    public void Owlin_copies_the_first_x_spell_each_turn()
    {
        var game = Started();
        Put(game, Cards.Named("Owlin Spiralmancer"), 0);
        Mountains(game, 3);
        Settle(game);

        Cast(game, Put(game, Cards.Named("Blaze"), 0, Zone.Hand));
        // Blaze for 2, copied: 4 damage.
        Assert.Equal(16, game.State.Player(P1).Life);
    }
}
