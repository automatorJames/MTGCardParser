using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Trigger doublers keyed to new events: "if a player drawing a card causes a triggered ability of a permanent you control to
/// trigger, that ability triggers an additional time" (Krang), gaining life (Dr. Beverly Crusher), a creature dealing combat damage
/// to a player (Felix Five-Boots), a creature being dealt damage (Wayta), a legendary permanent or an artifact entering or leaving
/// (Gandalf the White), casting or copying an instant or sorcery (Veyran), turning a permanent face up (Panoptic Projektor), and
/// the abilities of a shaman or another wizard (Harmonic Prodigy).
/// </summary>
public sealed class OnsetTriggerDoublerTests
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
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new EagerAgent(), new PassiveAgent(), 0);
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

    static int Hand(Game game, PlayerId player) => game.State.Objects.Values.Count(x => x.Zone == Zone.Hand && x.Owner == player);

    static int Life(Game game, PlayerId player) => game.State.Player(player).Life;

    static int Counters(Game game, ObjectId id) => game.State.Object(id).CountersOf("+1/+1");

    [Fact]
    public void Krang_doubles_a_draw_trigger_of_its_controllers_permanent()
    {
        // Psychosis Crawler: "whenever you draw a card, each opponent loses 1 life."
        var game = Started();
        Put(game, Cards.Named("Krang, the All-Powerful"), 0);
        Put(game, Cards.Named("Psychosis Crawler"), 0);
        var life = Life(game, P1);

        game.Draw(P0, 1);
        Settle(game);

        Assert.Equal(life - 2, Life(game, P1));
    }

    [Fact]
    public void Krang_leaves_an_opponents_draw_trigger_alone()
    {
        var game = Started();
        Put(game, Cards.Named("Krang, the All-Powerful"), 0);
        Put(game, Cards.Named("Psychosis Crawler"), 1);
        var life = Life(game, P0);

        game.Draw(P1, 1);
        Settle(game);

        Assert.Equal(life - 1, Life(game, P0));
    }

    [Fact]
    public void Beverly_crusher_doubles_your_life_gain_trigger_but_not_an_opponents()
    {
        // Ajani's Pridemate: "whenever you gain life, put a +1/+1 counter on this creature."
        var game = Started();
        Put(game, Cards.Named("Dr. Beverly Crusher"), 0);
        var mine = Put(game, Cards.Named("Ajani's Pridemate"), 0);
        var theirs = Put(game, Cards.Named("Ajani's Pridemate"), 1);

        game.Emit(new LifeChanged(P0, 3, "test"));
        Settle(game);
        game.Emit(new LifeChanged(P1, 3, "test"));
        Settle(game);

        Assert.Equal(2, Counters(game, mine));
        Assert.Equal(1, Counters(game, theirs));
    }

    [Fact]
    public void Felix_doubles_a_combat_damage_trigger_but_not_an_enters_trigger()
    {
        // Ninja of the Deep Hours: "whenever this creature deals combat damage to a player, you may draw a card."
        var game = Started();
        Put(game, Cards.Named("Felix Five-Boots"), 0);
        var ninja = Put(game, Cards.Named("Ninja of the Deep Hours"), 0);
        var hand = Hand(game, P0);

        game.DealDamage(ninja, TargetRef.Of(P1), 1, combat: true);
        Settle(game);
        Assert.Equal(hand + 2, Hand(game, P0));

        Put(game, Cards.Named("Elvish Visionary"), 0);
        Settle(game);
        Assert.Equal(hand + 3, Hand(game, P0));
    }

    [Fact]
    public void Felix_leaves_noncombat_damage_alone()
    {
        // The Ninja's trigger wants combat damage: noncombat damage sets off nothing for Felix to double.
        var game = Started();
        Put(game, Cards.Named("Felix Five-Boots"), 0);
        var ninja = Put(game, Cards.Named("Ninja of the Deep Hours"), 0);
        var hand = Hand(game, P0);

        game.DealDamage(ninja, TargetRef.Of(P1), 1, combat: false);
        Settle(game);

        Assert.Equal(hand, Hand(game, P0));
    }

    [Fact]
    public void Wayta_doubles_a_dealt_damage_trigger_of_a_creature_you_control_only()
    {
        // Jackal Pup: "whenever this creature is dealt damage, it deals that much damage to you."
        var game = Started();
        Put(game, Cards.Named("Wayta, Trainer Prodigy"), 0);
        var mine = Put(game, Cards.Named("Jackal Pup"), 0);
        var theirs = Put(game, Cards.Named("Jackal Pup"), 1);
        var (life0, life1) = (Life(game, P0), Life(game, P1));

        game.DealDamage(null, TargetRef.Of(mine), 1, combat: false);
        Settle(game);
        game.DealDamage(null, TargetRef.Of(theirs), 1, combat: false);
        Settle(game);

        Assert.Equal(life0 - 2, Life(game, P0));
        Assert.Equal(life1 - 1, Life(game, P1));
    }

    [Fact]
    public void Gandalf_doubles_an_artifacts_enters_and_leaves_triggers_but_not_a_nonlegendary_creatures()
    {
        // Ichor Wellspring: "when this artifact enters or is put into a graveyard from the battlefield, draw a card."
        var game = Started();
        Put(game, Cards.Named("Gandalf the White"), 0);
        var hand = Hand(game, P0);

        var wellspring = Put(game, Cards.Named("Ichor Wellspring"), 0);
        Settle(game);
        Assert.Equal(hand + 2, Hand(game, P0));

        game.MoveToZone(wellspring, Zone.Graveyard, P0);
        Settle(game);
        Assert.Equal(hand + 4, Hand(game, P0));

        Put(game, Cards.Named("Elvish Visionary"), 0);
        Settle(game);
        Assert.Equal(hand + 5, Hand(game, P0));
    }

    [Fact]
    public void Veyran_doubles_a_cast_trigger_for_an_instant_or_sorcery()
    {
        // Young Pyromancer: "whenever you cast an instant or sorcery spell, create a 1/1 red elemental creature token."
        var game = Started();
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Basic("Island"), 0);
        Put(game, Cards.Named("Veyran, Voice of Duality"), 0);
        Put(game, Cards.Named("Young Pyromancer"), 0);
        var divination = Put(game, Cards.Named("Divination"), 0, Zone.Hand);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(c => c.Card == divination), P0);
        Settle(game);

        Assert.Equal(2, game.State.Battlefield.Count(x => x.IsToken && x.Card.Subtypes.Contains("Elemental")));
    }

    [Fact]
    public void Veyran_leaves_an_enters_trigger_alone()
    {
        var game = Started();
        Put(game, Cards.Named("Veyran, Voice of Duality"), 0);
        var hand = Hand(game, P0);

        Put(game, Cards.Named("Elvish Visionary"), 0);
        Settle(game);

        Assert.Equal(hand + 1, Hand(game, P0));
    }

    [Fact]
    public void Panoptic_projektor_doubles_a_turned_face_up_trigger()
    {
        // Watcher of the Roost: "when this creature is turned face up, you gain 2 life."
        var game = Started();
        Put(game, Cards.Named("Panoptic Projektor"), 0);
        var watcher = Put(game, Cards.Named("Watcher of the Roost"), 0);
        game.Emit(new TurnedFace(watcher, FaceDown: true));
        var life = Life(game, P0);

        game.TurnUp(watcher, pay: false);
        Settle(game);

        Assert.Equal(life + 4, Life(game, P0));
    }

    [Fact]
    public void Harmonic_prodigy_doubles_a_shamans_trigger_but_not_a_walls()
    {
        // Elvish Visionary is an elf shaman; Wall of Omens is a wall. Each: "when this creature enters, draw a card."
        var game = Started();
        Put(game, Cards.Named("Harmonic Prodigy"), 0);
        var hand = Hand(game, P0);

        Put(game, Cards.Named("Elvish Visionary"), 0);
        Settle(game);
        Assert.Equal(hand + 2, Hand(game, P0));

        Put(game, Cards.Named("Wall of Omens"), 0);
        Settle(game);
        Assert.Equal(hand + 3, Hand(game, P0));
    }
}
