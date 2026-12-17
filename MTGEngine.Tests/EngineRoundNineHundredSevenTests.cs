using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and seven, the choice audit: castcheck and abilitycheck now count where a counted selection
/// took the first of more objects than it wanted without anyone choosing (<see cref="Resolver.SilentPick"/>). On the cast
/// side 28 cards did; all are now asked. Cards from a hand are picked by the hand's owner (Brainstorm's two, Blackmail's
/// three revealed, Mind Swords' two from each hand); each part of "a creature card and a land card" is chosen (Sudden
/// Reclamation); and "cast a spell with mana value 4 or less from your hand" casts the one picked (Baral's Expertise).
/// </summary>
public sealed class EngineRoundNineHundredSevenTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Picks the named cards where it chooses cards, targets the opponent, says yes.</summary>
    sealed class Agent(params string[] wanted) : IDecisionMaker
    {
        public List<ChooseTargets> Choices { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseTargets choose && choose.Candidates.Any(x => x.IsObject))
                Choices.Add(choose);
            return decision switch
            {
                ChooseTargets targets when targets.Candidates.All(x => x.IsPlayer) => DecisionResponse.Of(targets.Candidates.Where(x => x.Player != targets.Player).Take(1)),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Where(x => x.IsObject && wanted.Contains(state.Object(x.Object.Value)?.Card.Name))
                    .Concat(targets.Candidates.Where(x => !(x.IsObject && wanted.Contains(state.Object(x.Object.Value)?.Card.Name)))).Take(targets.Max).Take(Math.Max(targets.Min, wanted.Length == 0 ? targets.Min : targets.Max))),
                YesNo => new DecisionResponse(Yes: true),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
        }
    }

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        return id;
    }

    static Game Started(IDecisionMaker me, IDecisionMaker them = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), me, them ?? new Agent(), 0);
        foreach (var p in new[] { P0, P1 })
            foreach (var id in game.State.Player(p).Hand.ToList())
                game.MoveToZone(id, Zone.Library);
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

    static CardDefinition Card(string name) => Cards.Vanilla(name, "{1}", 1, 1);

    [Fact]
    public void Brainstorm_puts_back_the_two_cards_the_player_picks()
    {
        var game = Started(new Agent("Keep A", "Keep B"));
        var a = Put(game, Card("Keep A"), P0, Zone.Hand);
        var b = Put(game, Card("Keep B"), P0, Zone.Hand);
        var other = Put(game, Card("Other"), P0, Zone.Hand);
        var brainstorm = Put(game, Cards.Named("Brainstorm"), P0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Blue, 1));
        game.Take(new CastSpell(brainstorm), P0);
        Settle(game);
        Assert.Equal(Zone.Library, game.State.Object(a).Zone);
        Assert.Equal(Zone.Library, game.State.Object(b).Zone);
        Assert.Equal(Zone.Hand, game.State.Object(other).Zone);
    }

    [Fact]
    public void Blackmails_target_picks_the_three_it_reveals()
    {
        var them = new Agent("Shown A", "Shown B", "Shown C");
        var me = new Agent("Hidden");
        var game = Started(me, them);
        var hidden = Put(game, Card("Hidden"), P1, Zone.Hand);
        foreach (var name in new[] { "Shown A", "Shown B", "Shown C" })
            Put(game, Card(name), P1, Zone.Hand);
        var blackmail = Put(game, Cards.Named("Blackmail"), P0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Black, 1));
        game.Take(new CastSpell(blackmail), P0);
        Settle(game);
        // The caster chose among the three revealed: the hidden card was never among them, so it's still in hand.
        Assert.Equal(Zone.Hand, game.State.Object(hidden).Zone);
        Assert.Contains(them.Choices, x => x.Player == P1 && x.Max == 3);
    }

    [Fact]
    public void Mind_swords_lets_each_player_pick_from_their_own_hand()
    {
        var me = new Agent("Mine Gone A", "Mine Gone B");
        var them = new Agent("Theirs Gone A", "Theirs Gone B");
        var game = Started(me, them);
        var keepMine = Put(game, Card("Mine Kept"), P0, Zone.Hand);
        Put(game, Card("Mine Gone A"), P0, Zone.Hand);
        Put(game, Card("Mine Gone B"), P0, Zone.Hand);
        var keepTheirs = Put(game, Card("Theirs Kept"), P1, Zone.Hand);
        Put(game, Card("Theirs Gone A"), P1, Zone.Hand);
        Put(game, Card("Theirs Gone B"), P1, Zone.Hand);
        var swords = Put(game, Cards.Named("Mind Swords"), P0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Black, 2));
        game.Take(new CastSpell(swords), P0);
        Settle(game);
        Assert.Equal(Zone.Hand, game.State.Object(keepMine).Zone);
        Assert.Equal(Zone.Hand, game.State.Object(keepTheirs).Zone);
        Assert.DoesNotContain(me.Choices, x => x.Candidates.Any(c => c.IsObject && game.State.Object(c.Object.Value)?.Owner == P1));
    }

    [Fact]
    public void Sudden_reclamation_returns_the_creature_and_land_picked()
    {
        var me = new Agent("Wanted Bear", "Swamp");
        var game = Started(me);
        foreach (var id in game.State.Player(P0).Library.ToList())
            game.MoveToZone(id, Zone.Exile);
        foreach (var _ in Enumerable.Range(0, 4))
            Put(game, Cards.Basic("Plains"), P0, Zone.Library);
        var bear = Put(game, Cards.Vanilla("Wanted Bear", "{1}{G}", 2, 2), P0, Zone.Graveyard);
        Put(game, Cards.Vanilla("Other Bear", "{1}{G}", 2, 2), P0, Zone.Graveyard);
        var swamp = Put(game, Cards.Basic("Swamp"), P0, Zone.Graveyard);
        var reclamation = Put(game, Cards.Named("Sudden Reclamation"), P0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Green, 4));
        game.Take(new CastSpell(reclamation), P0);
        Settle(game);
        Assert.Equal(Zone.Hand, game.State.Object(bear).Zone);
        Assert.Equal(Zone.Hand, game.State.Object(swamp).Zone);
    }

    [Fact]
    public void Barals_expertise_casts_the_spell_picked()
    {
        var me = new Agent("Second");
        var game = Started(me);
        var first = Put(game, Cards.Vanilla("First", "{2}", 2, 2), P0, Zone.Hand);
        var second = Put(game, Cards.Vanilla("Second", "{3}", 3, 3), P0, Zone.Hand);
        var expertise = Put(game, Cards.Named("Baral's Expertise"), P0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Blue, 5));
        game.Take(new CastSpell(expertise), P0);
        Settle(game);
        Assert.Equal(Zone.Battlefield, game.State.Object(second).Zone);
        Assert.Equal(Zone.Hand, game.State.Object(first).Zone);
    }

    [Fact]
    public void The_audit_hook_hears_a_silent_pick_and_not_a_chosen_one()
    {
        var heard = new List<(int Matched, int Taken)>();
        Resolver.SilentPick = (_, matched, taken) => heard.Add((matched, taken));
        try
        {
            var game = Started(new Agent());
            foreach (var _ in Enumerable.Range(0, 3))
                Put(game, Card("Bear"), P0);
            var ctx = new EffectContext(game, P0, null, new Dictionary<IrNode, System.Collections.Immutable.ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance));
            var two = new ObjectSelector(Quantifier.Count, new ObjectFilter { Kinds = [new Term("Creature", "CardType")] }, Count: new Fixed(2));
            Assert.Equal(2, Resolver.Objects(two, ctx).Count);
            Assert.Equal([(3, 2)], heard);
            heard.Clear();
            Assert.Equal(2, Resolver.ForEffect(two, ctx).Count);
            Assert.Empty(heard);
        }
        finally
        {
            Resolver.SilentPick = null;
        }
    }
}
