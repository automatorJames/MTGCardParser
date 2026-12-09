using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and thirty-eight: override batch 133 — combat. Delayed "this turn, when target creature you
/// control attacks and isn't blocked" triggers with their "if you do" inside them, a lasting "whenever a creature you control
/// attacks and isn't blocked" whose target is chosen as it triggers, "whenever that creature is dealt damage by an attacking
/// creature", a trigger for each of up to two targets "until your next turn", "can't be blocked unless defending player
/// controls three or more creatures that share a creature type", "can't be blocked unless all creatures defending player
/// controls block it", and "if you do, the first creature assigns no combat damage".
/// </summary>
public sealed class EngineRoundTwoHundredThirtyEightTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Takes every target offered, the other player's first; answers yes, the largest number, the first option; passes priority.</summary>
    sealed class EagerAgent(bool yes = true) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsAbility ? 0 : x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: yes),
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

    static Game Started(IDecisionMaker first = null, IDecisionMaker second = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), first ?? new EagerAgent(), second ?? new EagerAgent(false), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static bool CanCast(Game game, ObjectId card) => game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card);

    static CardDefinition Bear(string name = "Bear") => Cards.Vanilla(name, "{1}{G}", 2, 2);

    static Zone Where(Game game, ObjectId id) => game.State.Object(id).Zone;

    static int Life(Game game, PlayerId player) => game.State.Player(player).Life;

    /// <summary>
    /// Plays a turn as scripted: uses one card or permanent's ability once, aims at the objects named first, attacks with
    /// the creatures named, blocks as told, and answers "you may" as told.
    /// </summary>
    sealed class Script : IDecisionMaker
    {
        bool _used;

        public ObjectId? Use { get; set; }

        public bool Yes { get; set; } = true;

        public List<ObjectId> Aim { get; } = [];

        public List<ObjectId> Attack { get; } = [];

        public List<(ObjectId Blocker, ObjectId Attacker)> Blocks { get; } = [];

        public ImmutableList<(ObjectId Blocker, ObjectId Attacker)> Legal { get; private set; }

        public int? LibraryAtAttack { get; private set; }

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case ChooseAction act when !_used && Use is { } use
                    && act.Options.FindIndex(x => x is ActivateAbility a && a.Source == use || x is CastSpell c && c.Card == use) is var i and >= 0:
                    _used = true;
                    return DecisionResponse.Choose(i);
                case ChooseAction:
                    return DecisionResponse.Pass;
                case ChooseTargets targets:
                    return DecisionResponse.Of(targets.Candidates
                        .OrderBy(x => x.IsObject && Aim.Contains(x.Object.Value) ? Aim.IndexOf(x.Object.Value) - 100
                            : x.IsAbility ? 0 : x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                        .Take(Aim.Count > 0 ? Math.Max(targets.Min, Math.Min(targets.Max, targets.Candidates.Count(x => x.IsObject && Aim.Contains(x.Object.Value)))) : targets.Max));
                case YesNo:
                    return new DecisionResponse(Yes: Yes);
                case ChooseNumber asked:
                    return new DecisionResponse(Number: asked.Max);
                case ChooseOne:
                    return new DecisionResponse(0);
                case ChooseAttackers attackers:
                    LibraryAtAttack = state.Player(attackers.Player).Library.Count;
                    return DecisionResponse.Of(attackers.Candidates.Where(Attack.Contains));
                case ChooseBlockers blockers:
                    Legal = blockers.LegalBlocks;
                    return new DecisionResponse(Blocks: Blocks.Where(blockers.LegalBlocks.Contains).ToImmutableList());
                default:
                    return new DecisionResponse();
            }
        }
    }

    static (Game Game, Script Us, Script Them) Scripted()
    {
        var us = new Script();
        var them = new Script { Yes = false };
        var game = Started(us, them);
        foreach (var land in new[] { "Forest", "Forest", "Swamp", "Swamp", "Plains", "Mountain" })
            Put(game, Cards.Basic(land), 0);
        return (game, us, them);
    }

    // Delif's Cone: "{t}, sacrifice this artifact: this turn, when target creature you control attacks and isn't blocked,
    // you may gain life equal to its power. If you do, it assigns no combat damage this turn."
    [Fact]
    public void DelifsConeTradesTheUnblockedCreaturesDamageForLife()
    {
        var (game, us, _) = Scripted();
        var cone = Put(game, Cards.Named("Delif's Cone"), 0);
        var giant = Put(game, Cards.Named("Hill Giant"), 0);
        us.Use = cone;
        us.Attack.Add(giant);

        game.PlayTurn(P0);

        Assert.Equal(Zone.Graveyard, Where(game, cone));
        Assert.Equal(23, Life(game, P0));
        Assert.Equal(20, Life(game, P1));
    }

    [Fact]
    public void DelifsConeDeclinedLeavesTheDamage()
    {
        var (game, us, _) = Scripted();
        var cone = Put(game, Cards.Named("Delif's Cone"), 0);
        var giant = Put(game, Cards.Named("Hill Giant"), 0);
        us.Use = cone;
        us.Yes = false;
        us.Attack.Add(giant);

        game.PlayTurn(P0);

        Assert.Equal(20, Life(game, P0));
        Assert.Equal(17, Life(game, P1));
    }

    [Fact]
    public void DelifsConeDoesNothingForABlockedCreature()
    {
        var (game, us, them) = Scripted();
        var cone = Put(game, Cards.Named("Delif's Cone"), 0);
        var giant = Put(game, Cards.Named("Hill Giant"), 0);
        var bear = Put(game, Bear(), 1);
        us.Use = cone;
        us.Attack.Add(giant);
        them.Blocks.Add((bear, giant));

        game.PlayTurn(P0);

        Assert.Equal(20, Life(game, P0));
        Assert.Equal(Zone.Graveyard, Where(game, bear));
    }

    // Delif's Cube: "{2}, {t}: this turn, when target creature you control attacks and isn't blocked, it assigns no combat
    // damage this turn and you put a cube counter on this artifact."
    [Fact]
    public void DelifsCubeTakesACubeCounterForTheDamage()
    {
        var (game, us, _) = Scripted();
        var cube = Put(game, Cards.Named("Delif's Cube"), 0);
        var giant = Put(game, Cards.Named("Hill Giant"), 0);
        us.Use = cube;
        us.Attack.Add(giant);

        game.PlayTurn(P0);

        Assert.Equal(20, Life(game, P1));
        Assert.Equal(1, game.State.Object(cube).CountersOf("cube"));
    }

    [Fact]
    public void DelifsCubeOnlyForTheTargetedCreature()
    {
        var (game, us, _) = Scripted();
        var cube = Put(game, Cards.Named("Delif's Cube"), 0);
        var giant = Put(game, Cards.Named("Hill Giant"), 0);
        var bear = Put(game, Bear(), 0);
        us.Use = cube;
        us.Aim.Add(bear);
        us.Attack.Add(giant);

        game.PlayTurn(P0);

        // The bear stayed home: the giant's 3 damage is dealt and no counter is put.
        Assert.Equal(17, Life(game, P1));
        Assert.Equal(0, game.State.Object(cube).CountersOf("cube"));
    }

    // Gaze of Pain: "until end of turn, whenever a creature you control attacks and isn't blocked, you may choose to have it
    // deal damage equal to its power to a target creature. If you do, it assigns no combat damage this turn."
    [Fact]
    public void GazeOfPainTurnsAnUnblockedAttackIntoDamageToACreature()
    {
        var (game, us, them) = Scripted();
        var gaze = Put(game, Cards.Named("Gaze of Pain"), 0, Zone.Hand);
        var giant = Put(game, Cards.Named("Hill Giant"), 0);
        var elves = Put(game, Cards.Named("Llanowar Elves"), 0);
        var bear = Put(game, Bear(), 1);
        var vanguard = Put(game, Cards.Named("Elite Vanguard"), 1);
        us.Use = gaze;
        us.Aim.Add(bear);
        us.Attack.AddRange([giant, elves]);
        them.Blocks.Add((vanguard, elves));

        game.PlayTurn(P0);

        Assert.Equal(Zone.Graveyard, Where(game, gaze));
        // The unblocked giant's trigger chose its target as it triggered, and the giant dealt no combat damage; the
        // blocked elves didn't trigger it.
        Assert.Equal(20, Life(game, P1));
        Assert.Equal(Zone.Graveyard, Where(game, bear));
        Assert.Equal(Zone.Graveyard, Where(game, vanguard));
        Assert.Equal(Zone.Graveyard, Where(game, elves));
    }

    [Fact]
    public void GazeOfPainDeclinedDealsCombatDamage()
    {
        var (game, us, _) = Scripted();
        var gaze = Put(game, Cards.Named("Gaze of Pain"), 0, Zone.Hand);
        var giant = Put(game, Cards.Named("Hill Giant"), 0);
        var bear = Put(game, Bear(), 1);
        us.Use = gaze;
        us.Yes = false;
        us.Attack.Add(giant);

        game.PlayTurn(P0);

        Assert.Equal(17, Life(game, P1));
        Assert.Equal(Zone.Battlefield, Where(game, bear));
    }

    [Fact]
    public void GazeOfPainNeedsNoTargetAsItsCast()
    {
        var game = Started();
        foreach (var land in new[] { "Swamp", "Swamp" })
            Put(game, Cards.Basic(land), 0);
        var gaze = Put(game, Cards.Named("Gaze of Pain"), 0, Zone.Hand);

        // No creature anywhere: the target is chosen when the trigger it sets up triggers.
        Assert.True(CanCast(game, gaze));
    }

    // Glyph of Life: "choose target wall creature. Whenever that creature is dealt damage by an attacking creature this
    // turn, you gain that much life."
    [Fact]
    public void GlyphOfLifeGainsWhatTheChosenWallIsDealtByAttackers()
    {
        var (game, us, them) = Scripted();
        var glyph = Put(game, Cards.Named("Glyph of Life"), 0, Zone.Hand);
        var giant = Put(game, Cards.Named("Hill Giant"), 0);
        var bear = Put(game, Bear(), 0);
        var chosen = Put(game, Cards.Vanilla("Stone Wall", "{1}{W}", 0, 5, "Wall"), 1);
        var other = Put(game, Cards.Vanilla("Wood Wall", "{1}{W}", 0, 5, "Wall"), 1);
        us.Use = glyph;
        us.Aim.Add(chosen);
        us.Attack.AddRange([giant, bear]);
        them.Blocks.AddRange([(chosen, giant), (other, bear)]);

        game.PlayTurn(P0);

        Assert.Equal(Zone.Graveyard, Where(game, glyph));
        // The 3 the giant dealt the chosen wall; not the 2 the bear dealt the other.
        Assert.Equal(23, Life(game, P0));
    }

    // Tamiyo, Field Researcher: "[+1]: choose up to two target creatures. Until your next turn, whenever either of those
    // creatures deals combat damage, you draw a card."
    [Fact]
    public void TamiyoDrawsForEachChosenCreatureThatDealsCombatDamage()
    {
        var (game, us, _) = Scripted();
        var tamiyo = Put(game, Cards.Named("Tamiyo, Field Researcher"), 0);
        var giant = Put(game, Cards.Named("Hill Giant"), 0);
        var bear = Put(game, Bear(), 0);
        var elves = Put(game, Cards.Named("Llanowar Elves"), 0);
        us.Use = tamiyo;
        us.Aim.AddRange([giant, bear]);
        us.Attack.AddRange([giant, bear, elves]);

        game.PlayTurn(P0);

        Assert.Equal(14, Life(game, P1));
        // Two cards for the two chosen; none for the elves.
        Assert.Equal(us.LibraryAtAttack - 2, game.State.Player(P0).Library.Count);
    }

    [Fact]
    public void TamiyoWithOneChosenDrawsOnce()
    {
        var (game, us, _) = Scripted();
        var tamiyo = Put(game, Cards.Named("Tamiyo, Field Researcher"), 0);
        var giant = Put(game, Cards.Named("Hill Giant"), 0);
        var bear = Put(game, Bear(), 0);
        us.Use = tamiyo;
        us.Aim.Add(giant);
        us.Attack.AddRange([giant, bear]);

        game.PlayTurn(P0);

        Assert.Equal(us.LibraryAtAttack - 1, game.State.Player(P0).Library.Count);
    }

    [Fact]
    public void TamiyoDrawsOnceForDamageDealtToTwoBlockersAtOnce()
    {
        var (game, us, them) = Scripted();
        var tamiyo = Put(game, Cards.Named("Tamiyo, Field Researcher"), 0);
        var giant = Put(game, Cards.Named("Hill Giant"), 0);
        var one = Put(game, Cards.Vanilla("Imp", "{B}", 1, 1), 1);
        var two = Put(game, Cards.Vanilla("Other Imp", "{B}", 1, 1), 1);
        us.Use = tamiyo;
        us.Aim.Add(giant);
        us.Attack.Add(giant);
        them.Blocks.AddRange([(one, giant), (two, giant)]);

        game.PlayTurn(P0);

        Assert.Equal(Zone.Graveyard, Where(game, one));
        Assert.Equal(Zone.Graveyard, Where(game, two));
        Assert.Equal(us.LibraryAtAttack - 1, game.State.Player(P0).Library.Count);
    }

    // Found on the way, Drinker of Sorrow: "whenever this creature deals combat damage, sacrifice a permanent." Damage
    // dealt to two blockers at once is one event: one permanent, not two.
    [Fact]
    public void CombatDamageToTwoBlockersTriggersOnce()
    {
        var (game, us, them) = Scripted();
        var drinker = Put(game, Cards.Named("Drinker of Sorrow"), 0);
        var one = Put(game, Cards.Vanilla("Imp", "{B}", 1, 1), 1);
        var two = Put(game, Cards.Vanilla("Other Imp", "{B}", 1, 1), 1);
        us.Attack.Add(drinker);
        them.Blocks.AddRange([(one, drinker), (two, drinker)]);
        var before = game.State.Battlefield.Count(x => x.Controller == P0);

        game.PlayTurn(P0);

        Assert.Equal(Zone.Graveyard, Where(game, one));
        Assert.Equal(Zone.Graveyard, Where(game, two));
        Assert.Equal(before - 1, game.State.Battlefield.Count(x => x.Controller == P0));
    }

    // Graxiplon: "this creature can't be blocked unless defending player controls three or more creatures that share a
    // creature type."
    [Fact]
    public void GraxiplonCantBeBlockedWithoutThreeOfAKind()
    {
        var (game, us, them) = Scripted();
        var graxiplon = Put(game, Cards.Named("Graxiplon"), 0);
        us.Attack.Add(graxiplon);
        var elf = Put(game, Cards.Vanilla("Elf One", "{G}", 1, 1, "Elf"), 1);
        Put(game, Cards.Vanilla("Elf Two", "{G}", 1, 1, "Elf"), 1);
        Put(game, Bear(), 1);

        game.PlayTurn(P0);

        // Two elves and a bear: no block is legal, so none is asked for, and the 3 damage is dealt.
        Assert.Null(them.Legal);
        Assert.Equal(Zone.Battlefield, Where(game, elf));
        Assert.Equal(17, Life(game, P1));
    }

    [Fact]
    public void GraxiplonCanBeBlockedByAPlayerWithThreeOfAKind()
    {
        var (game, us, them) = Scripted();
        var graxiplon = Put(game, Cards.Named("Graxiplon"), 0);
        us.Attack.Add(graxiplon);
        var elf = Put(game, Cards.Vanilla("Elf One", "{G}", 1, 1, "Elf"), 1);
        Put(game, Cards.Vanilla("Elf Two", "{G}", 1, 1, "Elf", "Druid"), 1);
        Put(game, Cards.Vanilla("Elf Three", "{G}", 1, 1, "Elf", "Warrior"), 1);

        game.PlayTurn(P0);

        Assert.NotNull(them.Legal);
        Assert.Contains((elf, graxiplon), them.Legal);
    }

    // Tromokratis: "{this} can't be blocked unless all creatures defending player controls block it."
    [Fact]
    public void TromokratisBlockedByOnlySomeIsntBlocked()
    {
        var (game, us, them) = Scripted();
        var tromokratis = Put(game, Cards.Named("Tromokratis"), 0);
        us.Attack.Add(tromokratis);
        var bear = Put(game, Bear(), 1);
        Put(game, Bear("Other Bear"), 1);
        them.Blocks.Add((bear, tromokratis));

        game.PlayTurn(P0);

        Assert.Equal(12, Life(game, P1));
        Assert.Equal(Zone.Battlefield, Where(game, bear));
    }

    [Fact]
    public void TromokratisBlockedByAllIsBlocked()
    {
        var (game, us, them) = Scripted();
        var tromokratis = Put(game, Cards.Named("Tromokratis"), 0);
        us.Attack.Add(tromokratis);
        var bear = Put(game, Bear(), 1);
        var other = Put(game, Bear("Other Bear"), 1);
        them.Blocks.AddRange([(bear, tromokratis), (other, tromokratis)]);

        game.PlayTurn(P0);

        Assert.Equal(20, Life(game, P1));
        Assert.Equal(Zone.Graveyard, Where(game, bear));
        Assert.Equal(Zone.Graveyard, Where(game, other));
    }

    // Laccolith Rig: "whenever enchanted creature becomes blocked, you may have it deal damage equal to its power to target
    // creature. If you do, the first creature assigns no combat damage this turn."
    [Fact]
    public void LaccolithRigRedirectsTheBlockedCreaturesDamage()
    {
        var (game, us, them) = Scripted();
        var giant = Put(game, Cards.Named("Hill Giant"), 0);
        var rig = Put(game, Cards.Named("Laccolith Rig"), 0);
        game.Emit(new Attached(rig, giant));
        var wall = Put(game, Cards.Vanilla("Low Wall", "{W}", 0, 3, "Wall"), 1);
        var bear = Put(game, Bear(), 1);
        us.Aim.Add(bear);
        us.Attack.Add(giant);
        them.Blocks.Add((wall, giant));

        game.PlayTurn(P0);

        Assert.Equal(Zone.Graveyard, Where(game, bear));
        Assert.Equal(Zone.Battlefield, Where(game, wall));
    }

    [Fact]
    public void LaccolithRigDeclinedLeavesTheCombatDamage()
    {
        var (game, us, them) = Scripted();
        var giant = Put(game, Cards.Named("Hill Giant"), 0);
        var rig = Put(game, Cards.Named("Laccolith Rig"), 0);
        game.Emit(new Attached(rig, giant));
        var wall = Put(game, Cards.Vanilla("Low Wall", "{W}", 0, 3, "Wall"), 1);
        var bear = Put(game, Bear(), 1);
        us.Yes = false;
        us.Aim.Add(bear);
        us.Attack.Add(giant);
        them.Blocks.Add((wall, giant));

        game.PlayTurn(P0);

        Assert.Equal(Zone.Battlefield, Where(game, bear));
        Assert.Equal(Zone.Graveyard, Where(game, wall));
    }
}
