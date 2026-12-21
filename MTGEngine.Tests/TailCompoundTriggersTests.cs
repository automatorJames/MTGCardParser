using System.Collections.Immutable;
using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Hand-written long-tail triggers (line-overrides-890): two triggers on one line ("whenever you attack with one or more gods
/// and whenever a god dies" - Kratos; "when you cast this spell and whenever this creature attacks" - Titans' Vanguard; "an
/// opponent discards a card or mills one or more cards" - Lo and Li; "attacks, blocks, or becomes the target of a spell" -
/// Giggling Skitterspike; "you cast a spell from exile or a land you control enters from exile" - Faldorn), and triggers with
/// a condition the grammar didn't read ("during your turn" - Brotherhood Scribe; "equipped creature and at least one other
/// creature attack" - Glimmer Lens; "merry and another legendary creature" - Merry), "you may shuffle guan yu into your
/// library", "you may have vrondiss deal 1 damage to itself", "it and zombies you control gain deathtouch" (Wand of Orcus),
/// Zuko's "firebending x, where x is the number of experience counters you have", Fangorn's "add twice that much {g}" and
/// Arixmethes's "as long as arixmethes has a slumber counter on it, it's a land. (it's not a creature.)".
/// </summary>
public sealed class TailCompoundTriggersTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class EagerAgent : IDecisionMaker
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
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Forest"), 30)), new EagerAgent(), new EagerAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static EffectContext Context(Game game) =>
        new(game, P0, null, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance));

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
    }

    static void Attack(Game game, params ObjectId[] attackers)
    {
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [.. attackers]));
        Settle(game);
    }

    static Characteristics Traits(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id));

    static int Hand(Game game) => game.State.Player(P0).Hand.Count;

    [Fact]
    public void Kratos_gets_experience_for_attacking_gods_and_dying_gods()
    {
        var game = Started();
        var kratos = Put(game, Cards.Named("Kratos, Stoic Father"), 0);
        var god = Put(game, Cards.Vanilla("Minor God", "{2}", 2, 2, "God"), 1);
        var bears = Put(game, Cards.Named("Grizzly Bears"), 0);
        Settle(game);

        Attack(game, bears);
        Assert.Equal(0, game.State.Player(P0).CountersOf("experience"));
        game.MoveToZone(bears, Zone.Graveyard, P0);
        Settle(game);
        Assert.Equal(0, game.State.Player(P0).CountersOf("experience"));

        Attack(game, kratos);
        Assert.Equal(1, game.State.Player(P0).CountersOf("experience"));
        game.MoveToZone(god, Zone.Graveyard, P1);
        Settle(game);
        Assert.Equal(2, game.State.Player(P0).CountersOf("experience"));
    }

    [Fact]
    public void Titans_Vanguard_grows_colorless_creatures_on_cast_and_attack()
    {
        var game = Started();
        var drone = Put(game, Cards.Vanilla("Drone", "{2}", 1, 1), 0);
        var bears = Put(game, Cards.Named("Grizzly Bears"), 0);
        foreach (var land in (string[])["Forest", "Forest", "Forest", "Mountain", "Forest"])
            Put(game, Cards.Basic(land), 0);
        var vanguard = Put(game, Cards.Named("Titans' Vanguard"), 0, Zone.Hand);
        Settle(game);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(c => c.Card == vanguard), P0);
        Settle(game);
        Assert.Equal(Zone.Battlefield, game.State.Object(vanguard).Zone);
        Assert.Equal(1, game.State.Object(drone).CountersOf("+1/+1"));
        Assert.Equal(0, game.State.Object(vanguard).CountersOf("+1/+1"));

        Attack(game, vanguard);
        Assert.Equal(2, game.State.Object(drone).CountersOf("+1/+1"));
        Assert.Equal(1, game.State.Object(vanguard).CountersOf("+1/+1"));
        Assert.Equal(0, game.State.Object(bears).CountersOf("+1/+1"));
    }

    [Fact]
    public void Lo_and_Li_grow_advisors_when_an_opponent_discards_or_mills()
    {
        var game = Started();
        var lo = Put(game, Cards.Named("Lo and Li, Royal Advisors"), 0);
        var card = Put(game, Cards.Named("Grizzly Bears"), 1, Zone.Hand);
        Settle(game);

        Interpreter.Execute(new Mill(new PlayerSelector(PlayerKind.You), new Fixed(2)), Context(game));
        Settle(game);
        Assert.Equal(0, game.State.Object(lo).CountersOf("+1/+1"));

        game.Discard(P1, card);
        Settle(game);
        Assert.Equal(1, game.State.Object(lo).CountersOf("+1/+1"));

        // Milling three is one trigger.
        Interpreter.Execute(new Mill(new PlayerSelector(PlayerKind.EachOpponent), new Fixed(3)), Context(game));
        Settle(game);
        Assert.Equal(2, game.State.Object(lo).CountersOf("+1/+1"));
    }

    [Fact]
    public void Giggling_Skitterspike_pings_when_it_attacks_and_when_a_spell_targets_it()
    {
        var game = Started();
        var spike = Put(game, Cards.Named("Giggling Skitterspike"), 0);
        Settle(game);

        Attack(game, spike);
        Assert.Equal(19, game.State.Player(P1).Life);

        game.Emit(new StepBegan(Step.Main1, P0));
        Put(game, Cards.Basic("Mountain"), 0);
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(c => c.Card == bolt), P0);
        Settle(game);
        // The bolt went at the opponent (3), not at the skitterspike: no ping.
        Assert.Equal(16, game.State.Player(P1).Life);
    }

    [Fact]
    public void Faldorn_makes_a_wolf_when_a_land_enters_from_exile()
    {
        var game = Started();
        Put(game, Cards.Named("Faldorn, Dread Wolf Herald"), 0);
        var exiled = Put(game, Cards.Basic("Forest"), 0, Zone.Exile);
        var fromHand = Put(game, Cards.Basic("Forest"), 0, Zone.Hand);
        Settle(game);

        game.MoveToZone(fromHand, Zone.Battlefield, P0);
        Settle(game);
        Assert.DoesNotContain(game.BattlefieldOf(0), x => x.IsToken);

        game.MoveToZone(exiled, Zone.Battlefield, P0);
        Settle(game);
        Assert.Single(game.BattlefieldOf(0), x => x.IsToken && x.Card.Subtypes.Contains("Wolf"));
    }

    [Fact]
    public void Brotherhood_Scribe_pumps_on_energy_only_during_your_turn()
    {
        var game = Started();
        var scribe = Put(game, Cards.Named("Brotherhood Scribe"), 0);
        Settle(game);

        game.Emit(new TurnBegan(2, P1));
        game.Emit(new StepBegan(Step.Main1, P1));
        Interpreter.Execute(new GetEnergy(new PlayerSelector(PlayerKind.You), new Fixed(1)), Context(game));
        Settle(game);
        Assert.Equal(1, Traits(game, scribe).Power);

        game.Emit(new TurnBegan(3, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        Interpreter.Execute(new GetEnergy(new PlayerSelector(PlayerKind.You), new Fixed(1)), Context(game));
        Settle(game);
        Assert.Equal(2, Traits(game, scribe).Power);
    }

    [Fact]
    public void Glimmer_Lens_draws_only_when_the_equipped_creature_attacks_with_another()
    {
        var game = Started();
        var lens = Put(game, Cards.Named("Glimmer Lens"), 0);
        Settle(game);
        var rebel = game.BattlefieldOf(0).Single(x => x.IsToken).Id;
        var bears = Put(game, Cards.Named("Grizzly Bears"), 0);
        Assert.Equal(rebel, game.State.Object(lens).AttachedTo);
        var hand = Hand(game);

        Attack(game, rebel);
        Assert.Equal(hand, Hand(game));

        Attack(game, rebel, bears);
        Assert.Equal(hand + 1, Hand(game));
    }

    [Fact]
    public void Merry_draws_when_attacking_with_another_legendary_creature()
    {
        var game = Started();
        var merry = Put(game, Cards.Named("Merry, Esquire of Rohan"), 0);
        var bears = Put(game, Cards.Named("Grizzly Bears"), 0);
        var kratos = Put(game, Cards.Named("Kratos, Stoic Father"), 0);
        Settle(game);
        var hand = Hand(game);

        Attack(game, merry, bears);
        Assert.Equal(hand, Hand(game));

        Attack(game, merry, kratos);
        Assert.Equal(hand + 1, Hand(game));
    }

    [Fact]
    public void Guan_Yu_may_shuffle_itself_into_your_library()
    {
        var game = Started();
        var guan = Put(game, Cards.Named("Guan Yu, Sainted Warrior"), 0);
        Settle(game);

        game.MoveToZone(guan, Zone.Graveyard, P0);
        Settle(game);
        Assert.Equal(Zone.Library, game.State.Object(guan).Zone);
    }

    [Fact]
    public void Vrondiss_may_hurt_itself_on_a_die_roll_and_enrage()
    {
        var game = Started();
        var vrondiss = Put(game, Cards.Named("Vrondiss, Rage of Ancients"), 0);
        Settle(game);

        Interpreter.Execute(new RollDice(new PlayerSelector(PlayerKind.You), new Fixed(1), 20), Context(game));
        Settle(game);
        Assert.Equal(1, game.State.Object(vrondiss).Damage);
        Assert.Single(game.BattlefieldOf(0), x => x.IsToken && x.Card.Subtypes.Contains("Dragon"));
    }

    [Fact]
    public void Wand_of_Orcus_gives_the_equipped_creature_and_zombies_deathtouch()
    {
        var game = Started();
        var wand = Put(game, Cards.Named("Wand of Orcus"), 0);
        var bears = Put(game, Cards.Named("Grizzly Bears"), 0);
        var zombie = Put(game, Cards.Vanilla("Shambler", "{1}{B}", 2, 2, "Zombie"), 0);
        var other = Put(game, Cards.Named("Runeclaw Bear"), 0);
        game.Emit(new Attached(wand, bears));
        Settle(game);

        Attack(game, bears);
        Assert.True(Traits(game, bears).HasKeyword("Deathtouch"));
        Assert.True(Traits(game, zombie).HasKeyword("Deathtouch"));
        Assert.False(Traits(game, other).HasKeyword("Deathtouch"));
    }

    [Fact]
    public void Fangorn_adds_two_green_for_each_attacking_treefolk()
    {
        var game = Started();
        var fangorn = Put(game, Cards.Named("Fangorn, Tree Shepherd"), 0);
        var oak = Put(game, Cards.Vanilla("Oak", "{2}{G}", 2, 4, "Treefolk"), 0);
        var bears = Put(game, Cards.Named("Grizzly Bears"), 0);
        Settle(game);

        Attack(game, bears);
        Assert.Equal(0, game.State.Player(P0).Pool.Total);

        Attack(game, fangorn, oak, bears);
        Assert.Equal(4, game.State.Player(P0).Pool.Total);
    }

    [Fact]
    public void Arixmethes_is_only_a_land_while_it_has_a_slumber_counter()
    {
        var game = Started();
        var arix = Put(game, Cards.Named("Arixmethes, Slumbering Isle"), 0);
        Settle(game);
        game.Emit(new CountersChanged(arix, "slumber", 1));
        Assert.False(Traits(game, arix).IsCreature);
        Assert.Contains("Land", Traits(game, arix).Types);

        game.Emit(new CountersChanged(arix, "slumber", -game.State.Object(arix).CountersOf("slumber")));
        Assert.True(Traits(game, arix).IsCreature);
        Assert.DoesNotContain("Land", Traits(game, arix).Types);
    }

    [Fact]
    public void Zuko_firebends_for_his_experience_counters()
    {
        var game = Started();
        var zuko = Put(game, Cards.Named("Zuko, Firebending Master"), 0);
        Settle(game);
        Interpreter.Execute(new PutCounters(new PlayerSelector(PlayerKind.You), new CounterSpec("experience", new Fixed(2))), Context(game));

        Attack(game, zuko);
        Assert.Equal(2, game.State.Player(P0).Pool.Total);
    }
}
