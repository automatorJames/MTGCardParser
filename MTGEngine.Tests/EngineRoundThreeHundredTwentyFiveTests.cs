using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round three hundred and twenty-five (override batch 214): Farrel's Mantle - the enchanted creature, attacking
/// unblocked, may deal its power plus 2 to another target creature in place of its combat damage; Elemental Resonance, a
/// ManaChoice "ManaCostOf" adding a mana for each symbol of the enchanted permanent's mana cost.
/// </summary>
public sealed class EngineRoundThreeHundredTwentyFiveTests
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

    // Farrel's Mantle: "whenever enchanted creature attacks and isn't blocked, its controller may have it deal damage equal
    // to its power plus 2 to another target creature. if that player does, the attacking creature assigns no combat damage this turn."
    static (Game Game, Script Us, ObjectId Giant, ObjectId Wall) Mantled(bool yes)
    {
        var (game, us, _) = Scripted();
        us.Yes = yes;
        var giant = Put(game, Cards.Named("Hill Giant"), 0);
        var mantle = Put(game, Cards.Named("Farrel's Mantle"), 0);
        game.Emit(new Attached(mantle, giant));
        // A 0/5 the opponent leaves home: 3 + 2 kills it, 3 alone wouldn't.
        var wall = Put(game, Cards.Vanilla("Wall", "{1}{W}", 0, 5), 1);
        us.Aim.Add(wall);
        us.Attack.Add(giant);
        game.PlayTurn(P0);
        return (game, us, giant, wall);
    }

    [Fact]
    public void TheUnblockedCreatureDealsItsPowerPlusTwoInsteadOfCombatDamage()
    {
        var (game, _, giant, wall) = Mantled(yes: true);

        Assert.Equal(Zone.Graveyard, Where(game, wall));
        Assert.Equal(Zone.Battlefield, Where(game, giant));
        Assert.Equal(20, Life(game, P1));
    }

    [Fact]
    public void DecliningKeepsTheCombatDamage()
    {
        var (game, _, _, wall) = Mantled(yes: false);

        Assert.Equal(Zone.Battlefield, Where(game, wall));
        Assert.Equal(17, Life(game, P1));
    }

    [Fact]
    public void TheEnchantedCreatureCantTargetItself()
    {
        var (game, us, _) = Scripted();
        var giant = Put(game, Cards.Named("Hill Giant"), 0);
        var mantle = Put(game, Cards.Named("Farrel's Mantle"), 0);
        game.Emit(new Attached(mantle, giant));
        us.Aim.Add(giant);
        us.Attack.Add(giant);
        game.PlayTurn(P0);

        Assert.Equal(Zone.Battlefield, Where(game, giant));
        Assert.Equal(17, Life(game, P1));
    }

    // Elemental Resonance: "at the beginning of your first main phase, add mana equal to enchanted permanent's mana cost.
    // (mana cost includes color. if a mana symbol has multiple colors, choose one.)"
    static (Game Game, ObjectId Resonance) Resonating(int controller)
    {
        var game = Started();
        var costly = Put(game, new CardDefinition("Costly", ManaCost.Parse("{2}{W}{U/R}"), [], ["Artifact"], [], null, null, null, [], [], []), 0);
        var resonance = Put(game, Cards.Named("Elemental Resonance"), controller);
        game.Emit(new Attached(resonance, costly));
        return (game, resonance);
    }

    static void MainPhase(Game game, PlayerId whose)
    {
        game.Emit(new TurnBegan(game.State.Turn + 1, whose));
        game.Emit(new StepBegan(Step.Main1, whose));
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
    }

    [Fact]
    public void ResonanceAddsTheEnchantedPermanentsManaCost()
    {
        var (game, _) = Resonating(0);
        MainPhase(game, P0);

        var pool = game.State.Player(P0).Pool;
        Assert.Equal(2, pool.Colorless);
        Assert.Equal(1, pool.Of(Color.White));
        // The hybrid {U/R} as one of its colors (the eager agent takes the first).
        Assert.Equal(1, pool.Of(Color.Blue) + pool.Of(Color.Red));
        Assert.Equal(4, pool.Total);
    }

    [Fact]
    public void ResonanceAddsNothingOnTheOpponentsMainPhase()
    {
        var (game, _) = Resonating(0);
        MainPhase(game, P1);

        Assert.Equal(0, game.State.Player(P0).Pool.Total);
        Assert.Equal(0, game.State.Player(P1).Pool.Total);
    }
}
