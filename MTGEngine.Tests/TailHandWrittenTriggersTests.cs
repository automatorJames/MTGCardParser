using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Long-tail triggers, partly hand-written (line-overrides-890): "whenever a source you control deals 5 or more damage to a
/// player" (Dragonborn Champion), "whenever you sacrifice a clue, {this} and up to one other target creature can't be blocked"
/// (Martha Jones), "… leaves the battlefield, if it didn't die" (Taeko), "{this} or another spirit you control phases in"
/// (King of the Oathbreakers), "this creature isn't a creature until end of turn" (Weeping Angel), "one or more creatures you
/// control fight or become blocked" (Neyith of the Dire Hunt), "… become blocked, each blocking creature gets -1/-1" and
/// "each creature that blocked this turn gets -1/-1" (Hezrou // Demonic Stench).
/// </summary>
public sealed class TailHandWrittenTriggersTests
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
        return id;
    }

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Forest"), 30)), new EagerAgent(), new EagerAgent(), 0);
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

    static bool Unblockable(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id)).Cant("BeBlocked");

    static int Tokens(Game game, int player, string subtype) => game.BattlefieldOf(player).Count(x => x.IsToken && x.Card.Subtypes.Contains(subtype));

    [Fact]
    public void Dragonborn_Champion_draws_for_five_or_more_damage_from_your_sources()
    {
        var game = Started();
        Put(game, Cards.Named("Dragonborn Champion"), 0);
        var mine = Put(game, Cards.Named("Grizzly Bears"), 0);
        var theirs = Put(game, Cards.Named("Grizzly Bears"), 1);
        Settle(game);
        var hand = game.State.Player(P0).Hand.Count;

        game.DealDamage(mine, TargetRef.Of(P1), 4, combat: false);
        Settle(game);
        Assert.Equal(hand, game.State.Player(P0).Hand.Count);

        game.DealDamage(theirs, TargetRef.Of(P0), 5, combat: false);
        Settle(game);
        Assert.Equal(hand, game.State.Player(P0).Hand.Count);

        game.DealDamage(mine, TargetRef.Of(P1), 5, combat: false);
        Settle(game);
        Assert.Equal(hand + 1, game.State.Player(P0).Hand.Count);
    }

    [Fact]
    public void Martha_Jones_and_one_other_creature_cant_be_blocked_after_a_clue_is_sacrificed()
    {
        var game = Started();
        var martha = Put(game, Cards.Named("Martha Jones"), 0);
        var bears = Put(game, Cards.Named("Grizzly Bears"), 0);
        Settle(game);
        var clue = game.BattlefieldOf(0).Single(x => x.IsToken && x.Card.Subtypes.Contains("Clue")).Id;
        Assert.False(Unblockable(game, martha));
        Assert.False(Unblockable(game, bears));

        game.Sacrifice(P0, clue);
        Settle(game);
        Assert.True(Unblockable(game, martha));
        Assert.True(Unblockable(game, bears));
    }

    [Fact]
    public void Taeko_grows_when_another_creature_leaves_without_dying()
    {
        var game = Started();
        var taeko = Put(game, Cards.Named("Taeko, the Patient Avalanche"), 0);
        var bounced = Put(game, Cards.Named("Grizzly Bears"), 0);
        var killed = Put(game, Cards.Named("Grizzly Bears"), 0);
        Settle(game);

        game.MoveToZone(killed, Zone.Graveyard, P0);
        Settle(game);
        Assert.Equal(0, game.State.Object(taeko).CountersOf("+1/+1"));

        game.MoveToZone(bounced, Zone.Hand, P0);
        Settle(game);
        Assert.Equal(1, game.State.Object(taeko).CountersOf("+1/+1"));
    }

    [Fact]
    public void King_of_the_Oathbreakers_makes_a_spirit_when_a_spirit_phases_in()
    {
        var game = Started();
        var king = Put(game, Cards.Named("King of the Oathbreakers"), 0);
        var bears = Put(game, Cards.Named("Grizzly Bears"), 0);
        Settle(game);

        game.PhaseOut(bears);
        game.PhaseIn(bears);
        Settle(game);
        Assert.Equal(0, Tokens(game, 0, "Spirit"));

        game.PhaseOut(king);
        game.PhaseIn(king);
        Settle(game);
        Assert.Equal(1, Tokens(game, 0, "Spirit"));
        Assert.True(game.BattlefieldOf(0).Single(x => x.IsToken).Tapped);
    }

    [Fact]
    public void Weeping_Angel_stops_being_a_creature_when_an_opponent_casts_a_creature_spell()
    {
        var game = Started();
        var angel = Put(game, Cards.Named("Weeping Angel"), 0);
        Settle(game);
        Assert.True(Characteristics.Of(game.State, game.State.Object(angel)).IsCreature);

        game.Emit(new TurnBegan(2, P1));
        game.Emit(new StepBegan(Step.Main1, P1));
        Put(game, Cards.Basic("Forest"), 1);
        Put(game, Cards.Basic("Forest"), 1);
        var bears = Put(game, Cards.Named("Grizzly Bears"), 1, Zone.Hand);
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(c => c.Card == bears), P1);
        Settle(game);

        Assert.False(Characteristics.Of(game.State, game.State.Object(angel)).IsCreature);
        Assert.Contains("Artifact", Characteristics.Of(game.State, game.State.Object(angel)).Types);
    }

    [Fact]
    public void Neyith_draws_once_when_creatures_you_control_fight_or_become_blocked()
    {
        var game = Started();
        Put(game, Cards.Named("Neyith of the Dire Hunt"), 0);
        var a = Put(game, Cards.Named("Grizzly Bears"), 0);
        var b = Put(game, Cards.Named("Grizzly Bears"), 0);
        var x = Put(game, Cards.Named("Grizzly Bears"), 1);
        var y = Put(game, Cards.Named("Grizzly Bears"), 1);
        Settle(game);
        var hand = game.State.Player(P0).Hand.Count;

        game.Emit(new KeywordActionTaken("Fight", P0, a, x));
        Settle(game);
        Assert.Equal(hand + 1, game.State.Player(P0).Hand.Count);

        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [a, b]));
        game.Emit(new StepBegan(Step.DeclareBlockers, P1));
        game.Emit(new BlockersDeclared(P1, [(x, a), (y, b)]));
        Settle(game);
        Assert.Equal(hand + 2, game.State.Player(P0).Hand.Count);
    }

    [Fact]
    public void Hezrou_shrinks_each_blocking_creature_and_Demonic_Stench_those_that_blocked()
    {
        var game = Started();
        var hezrou = Put(game, Cards.Named("Hezrou // Demonic Stench"), 0);
        var a = Put(game, Cards.Named("Grizzly Bears"), 0);
        var x = Put(game, Cards.Named("Runeclaw Bear"), 1);
        var y = Put(game, Cards.Named("Runeclaw Bear"), 1);
        var idle = Put(game, Cards.Named("Grizzly Bears"), 1);
        Settle(game);

        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [hezrou, a]));
        game.Emit(new StepBegan(Step.DeclareBlockers, P1));
        game.Emit(new BlockersDeclared(P1, [(x, hezrou), (y, a)]));
        Settle(game);

        // One trigger for both blocked attackers: each blocker -1/-1 once.
        Assert.Equal(1, Characteristics.Of(game.State, game.State.Object(x)).Power);
        Assert.Equal(1, Characteristics.Of(game.State, game.State.Object(y)).Toughness);
        Assert.Equal(2, Characteristics.Of(game.State, game.State.Object(idle)).Power);

        // Demonic Stench, the adventure: those that blocked this turn get -1/-1 more; the rest don't.
        game.Emit(new StepBegan(Step.DeclareBlockers, P0));
        Put(game, Cards.Basic("Swamp"), 0);
        var stench = Put(game, Cards.Named("Hezrou // Demonic Stench"), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(c => c.Card == stench && c.Alternative == Game.BackFaceCast), P0);
        Settle(game);
        Assert.Equal(Zone.Graveyard, game.State.Object(x).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(y).Zone);
        Assert.Equal(2, Characteristics.Of(game.State, game.State.Object(idle)).Power);
        Assert.Equal(6, Characteristics.Of(game.State, game.State.Object(hezrou)).Power);
    }
}
