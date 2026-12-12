using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round three hundred and forty-seven (override batch 236): Kaito, Dancing Shadow - after combat damage to a player, one
/// of the creatures that dealt it may go back to its owner's hand.
/// </summary>
public sealed class EngineRoundThreeHundredFortySevenTests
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

    static (Game Game, ObjectId First, ObjectId Second) Hit(bool yes)
    {
        var (game, us, _) = Scripted();
        var kaito = Put(game, Cards.Named("Kaito, Dancing Shadow"), 0);
        game.Emit(new CountersChanged(kaito, "loyalty", 3, P0));
        var first = Put(game, Bear("First Bear"), 0);
        var second = Put(game, Bear("Second Bear"), 0);
        us.Yes = yes;
        us.Attack.AddRange([first, second]);

        game.PlayTurn(P0);
        return (game, first, second);
    }

    [Fact]
    public void OneOfTheAttackersGoesBackToHand()
    {
        var (game, first, second) = Hit(yes: true);

        Assert.Equal(16, Life(game, P1));
        Assert.Equal(1, new[] { first, second }.Count(x => Where(game, x) == Zone.Hand));
        Assert.Equal(1, new[] { first, second }.Count(x => Where(game, x) == Zone.Battlefield));
    }

    [Fact]
    public void DecliningKeepsThemBoth()
    {
        var (game, first, second) = Hit(yes: false);

        Assert.Equal(16, Life(game, P1));
        Assert.Equal(Zone.Battlefield, Where(game, first));
        Assert.Equal(Zone.Battlefield, Where(game, second));
    }
}
