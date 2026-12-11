using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round three hundred and five (override batch 194):
/// Hama Pashar, Ruin Seeker; Mana Maze; Ogre Enforcer;
/// Dead Ringers; Jandor's Ring; and Leonin Arbiter.
/// </summary>
public sealed class EngineRoundThreeHundredFiveTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class EagerAgent(bool yes = true, Func<ChooseTargets, IEnumerable<TargetRef>> pickTargets = null, Func<ChooseOne, int> pickOne = null) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets when pickTargets is not null => DecisionResponse.Of(pickTargets(targets)),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsAbility ? 0 : x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(targets.Min > 0 ? targets.Min : targets.Max)),
                YesNo => new DecisionResponse(Yes: yes),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                ChooseOne one when pickOne is not null => new DecisionResponse(pickOne(one)),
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

    static CardDefinition Creature(string name, string cost, int power, int toughness)
    {
        var mana = ManaCost.Parse(cost);
        return new(name, mana, [], ["Creature"], ["Beast"], power, toughness, null, [], [], [.. mana.Colored.Keys]);
    }

    static Game Started(IDecisionMaker first = null, IDecisionMaker second = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), first ?? new EagerAgent(), second ?? new EagerAgent(false), 0);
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

    [Fact]
    public void HamaPasharDoublesDungeonRoomAbilities()
    {
        // Choose Tomb of Annihilation (index 1) so room 1 (Trapped Entrance) deals 1 life loss to each player.
        var game = Started(new EagerAgent(pickOne: one => one.Options.IndexOf(Game.TombOfAnnihilation) is >= 0 and var i ? i : 0));
        Put(game, Cards.Named("Hama Pashar, Ruin Seeker"), 0);
        var p0Before = game.State.Player(P0).Life;
        var p1Before = game.State.Player(P1).Life;

        var ctx = new EffectContext(game, P0, null, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance));
        game.Venture(P0, ctx);

        // Room 1 ran twice: each player lost 2 life instead of 1.
        Assert.Equal(p0Before - 2, game.State.Player(P0).Life);
        Assert.Equal(p1Before - 2, game.State.Player(P1).Life);
    }

    [Fact]
    public void ManaMazePreventsCastingSpellSharingColorWithLastSpellCast()
    {
        var game = Started();
        Put(game, Cards.Named("Mana Maze"), 0);
        var green1 = Put(game, Creature("Green One", "{G}", 1, 1), 0, Zone.Hand);
        var green2 = Put(game, Creature("Green Two", "{G}", 1, 1), 0, Zone.Hand);
        var white1 = Put(game, Creature("White One", "{W}", 1, 1), 0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Green, 3));
        game.Emit(new ManaAdded(P0, Color.White, 3));

        game.Take(new CastSpell(green1), P0);
        Settle(game);

        // Green Two shares green with Green One -> forbidden; White One does not -> legal.
        var casts = game.LegalActions(P0).OfType<CastSpell>().Select(c => c.Card).ToList();
        Assert.DoesNotContain(green2, casts);
        Assert.Contains(white1, casts);
    }

    [Fact]
    public void OgreEnforcerSurvivesLethalDamageSplitAcrossTwoSources()
    {
        var game = Started();
        var ogre = Put(game, Cards.Named("Ogre Enforcer"), 0);
        var srcA = Put(game, Creature("Source A", "{R}", 2, 2), 1);
        var srcB = Put(game, Creature("Source B", "{R}", 2, 2), 1);

        // 2 damage from srcA + 2 damage from srcB = 4 total, but neither single source dealt lethal (4).
        game.Emit(new DamageDealt(srcA, TargetRef.Of(ogre), 2, false));
        game.Emit(new DamageDealt(srcB, TargetRef.Of(ogre), 2, false));
        game.CheckStateAndTriggers();
        Assert.Equal(Zone.Battlefield, game.State.Object(ogre).Zone);

        // 2 more from srcA brings srcA's total to 4 (lethal) -> Ogre Enforcer dies.
        game.Emit(new DamageDealt(srcA, TargetRef.Of(ogre), 2, false));
        game.CheckStateAndTriggers();
        Assert.Equal(Zone.Graveyard, game.State.Object(ogre).Zone);
    }

    [Fact]
    public void DeadRingersDestroysOnlyWhenBothTargetsHaveSameColors()
    {
        // Case 1: two mono-green creatures -> both destroyed.
        var g1 = Started();
        var c1 = Put(g1, Creature("Elf A", "{G}", 2, 2), 1);
        var c2 = Put(g1, Creature("Elf B", "{G}", 2, 2), 1);
        var dr1 = Put(g1, Cards.Named("Dead Ringers"), 0, Zone.Hand);
        g1.Emit(new ManaAdded(P0, Color.Black, 5));
        g1.Take(new CastSpell(dr1), P0);
        Settle(g1);
        Assert.Equal(Zone.Graveyard, g1.State.Object(c1).Zone);
        Assert.Equal(Zone.Graveyard, g1.State.Object(c2).Zone);

        // Case 2: one mono-green creature and one red/green creature -> neither destroyed.
        var g2 = Started();
        var d1 = Put(g2, Creature("Elf C", "{G}", 2, 2), 1);
        var d2 = Put(g2, Creature("Gruul D", "{R}{G}", 2, 2), 1);
        var dr2 = Put(g2, Cards.Named("Dead Ringers"), 0, Zone.Hand);
        g2.Emit(new ManaAdded(P0, Color.Black, 5));
        g2.Take(new CastSpell(dr2), P0);
        Settle(g2);
        Assert.Equal(Zone.Battlefield, g2.State.Object(d1).Zone);
        Assert.Equal(Zone.Battlefield, g2.State.Object(d2).Zone);
    }

    [Fact]
    public void JandorsRingDiscardsLastDrawnCardThisTurnToDraw()
    {
        var game = Started();
        var ring = Put(game, Cards.Named("Jandor's Ring"), 0);
        var drawn = Put(game, Creature("Drawn Bear", "{1}{G}", 2, 2), 0, Zone.Library);
        game.Draw(P0, 1);
        Assert.Equal(Zone.Hand, game.State.Object(drawn).Zone);

        var handBefore = game.State.Player(P0).Hand.Count;
        game.Emit(new ManaAdded(P0, Color.Green, 2));
        var activate = game.LegalActions(P0).OfType<ActivateAbility>().FirstOrDefault(a => a.Source == ring);
        Assert.NotNull(activate);
        game.Take(activate, P0);
        Settle(game);

        Assert.Equal(Zone.Graveyard, game.State.Object(drawn).Zone);
        Assert.Equal(handBefore, game.State.Player(P0).Hand.Count); // -1 discarded, +1 drawn
    }

    [Fact]
    public void LeoninArbiterBlocksSearchUnlessPlayerPaysTwo()
    {
        var game = Started(second: new EagerAgent(yes: true));
        Put(game, Cards.Named("Leonin Arbiter"), 0);

        // Without mana, P1 cannot pay {2}, so searching is blocked.
        var ctx = new EffectContext(game, P1, null, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance));
        Interpreter.Execute(new SearchLibrary(new PlayerSelector(PlayerKind.You), "Library", [new ObjectSelector(Quantifier.Any, new ObjectFilter(Kinds: [new Term("Card", "ObjectKind")]))]), ctx);
        Assert.False(game.SearchedThisWay);

        // With {2} available, P1 pays {2} to ignore Leonin Arbiter and searches successfully.
        game.Emit(new ManaAdded(P1, Color.White, 2));
        Interpreter.Execute(new SearchLibrary(new PlayerSelector(PlayerKind.You), "Library", [new ObjectSelector(Quantifier.Any, new ObjectFilter(Kinds: [new Term("Card", "ObjectKind")]))]), ctx);
        Assert.True(game.SearchedThisWay);
        Assert.Equal(0, game.State.Player(P1).Pool.Of(Color.White));
    }
}
