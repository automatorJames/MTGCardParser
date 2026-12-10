using System.Collections.Immutable;
using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round three hundred (override batch 189):
/// Óin the Brave; Power of Persuasion; Starving Revenant;
/// Magewright's Stone; Qasali Ambusher; and Cut Short.
/// </summary>
public sealed class EngineRoundThreeHundredTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class EagerAgent(bool yes = true, Func<ChooseTargets, IEnumerable<TargetRef>> pickTargets = null) : IDecisionMaker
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

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
    }

    static void Flush(Game game, int player = 0)
    {
        foreach (var color in Enum.GetValues<Color>())
            game.Emit(new ManaAdded(new PlayerId(player), color, 10));
    }

    // ---- 1. Óin the Brave ----

    [Fact]
    public void OinTheBraveGetsBuffAndHasteWithEnduringStory()
    {
        var game = Started();
        var oin = Put(game, Cards.Named("Óin the Brave"), 0);
        var baseTraits = Characteristics.Of(game.State, game.State.Object(oin));
        Assert.DoesNotContain("Haste", baseTraits.Keywords);

        for (var i = 0; i < 3; i++)
            Put(game, new CardDefinition($"Relic {i}", ManaCost.Parse("{1}"), [], ["Artifact"], [], null, null, null, [], [], []), 0);
        game.CheckStateAndTriggers();

        var traits = Characteristics.Of(game.State, game.State.Object(oin));
        Assert.Equal(baseTraits.Power + 1, traits.Power);
        Assert.Contains("Haste", traits.Keywords);
    }

    // ---- 2. Power of Persuasion ----

    [Fact]
    public void PowerOfPersuasionResolvesDieRollOnOpponentCreature()
    {
        var game = Started();
        Flush(game);
        var oppBear = Put(game, Cards.Vanilla("Opp Bear", "{1}{G}", 2, 2), 1);
        var spell = Put(game, Cards.Named("Power of Persuasion"), 0, Zone.Hand);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        Settle(game);

        var now = game.State.Object(oppBear);
        Assert.True(now.Zone != Zone.Battlefield || now.Controller == P0);
    }

    // ---- 3. Starving Revenant ----

    [Fact]
    public void StarvingRevenantDrawsAndLosesLifeForEachSurveiledCardKeptOnTop()
    {
        // Keep both surveiled cards on top of library (put 0 into graveyard).
        var game = Started(new EagerAgent(pickTargets: _ => []));
        Flush(game);
        var rev = Put(game, Cards.Named("Starving Revenant"), 0, Zone.Hand);
        var handBefore = game.State.Player(P0).Hand.Count;
        var lifeBefore = game.State.Player(P0).Life;

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == rev), P0);
        Settle(game);

        // Cast Revenant (-1) + drew 2 (+2) = handBefore + 1; lost 3 life twice (-6).
        Assert.Equal(handBefore + 1, game.State.Player(P0).Hand.Count);
        Assert.Equal(lifeBefore - 6, game.State.Player(P0).Life);
    }

    // ---- 4. Magewright's Stone ----

    [Fact]
    public void MagewrightsStoneUntapsOnlyCreatureWithTapActivatedAbility()
    {
        var game = Started();
        Flush(game);
        var stone = Put(game, Cards.Named("Magewright's Stone"), 0);
        var vanilla = Put(game, Cards.Vanilla("Vanilla Bear", "{1}{G}", 2, 2), 0);
        var tapper = Put(game, new CardDefinition(
            "Tapper", ManaCost.Parse("{G}"), [], ["Creature"], ["Elf"], 1, 1, null,
            [new ActivatedAbility([new TapSelf()], new GainLife(new PlayerSelector(PlayerKind.You), new Fixed(1)))],
            [], []), 0);
        game.Emit(new Tapped(vanilla));
        game.Emit(new Tapped(tapper));

        var act = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == stone);
        game.Take(act, P0);
        Settle(game);

        Assert.False(game.State.Object(tapper).Tapped);
        Assert.True(game.State.Object(vanilla).Tapped);
    }

    // ---- 5. Qasali Ambusher ----

    [Fact]
    public void QasaliAmbusherCastsFreeWithFlashWhenAttackedWithForestAndPlains()
    {
        var game = Started();
        Put(game, Cards.Basic("Forest"), 0);
        Put(game, Cards.Basic("Plains"), 0);
        var ambusher = Put(game, Cards.Named("Qasali Ambusher"), 0, Zone.Hand);
        var attacker = Put(game, Cards.Vanilla("Attacker", "{1}{R}", 2, 2), 1);

        // P1's DeclareAttackers step, attacking P0, with ZERO mana in P0's pool.
        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        game.Emit(new StepBegan(Step.DeclareAttackers, P1));
        game.Emit(new AttackersDeclared(P1, [attacker], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(attacker, TargetRef.Of(P0))));

        var freeCast = game.LegalActions(P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == ambusher);
        Assert.NotNull(freeCast);
        game.Take(freeCast, P0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, game.State.Object(ambusher).Zone);
    }

    // ---- 6. Cut Short ----

    [Fact]
    public void CutShortDestroysPlaneswalkerActivatedThisTurn()
    {
        var game = Started();
        Flush(game, 0);
        Flush(game, 1);
        var pw = Put(game, new CardDefinition(
            "Test Walker", ManaCost.Parse("{3}"), [], ["Planeswalker"], ["Jace"], null, null, 4,
            [new LoyaltyAbility(new Fixed(1), new GainLife(new PlayerSelector(PlayerKind.You), new Fixed(1)))],
            [], []), 1);
        game.Emit(new CountersChanged(pw, "loyalty", 4));
        var cut = Put(game, Cards.Named("Cut Short"), 0, Zone.Hand);

        // Before activation, no legal targets.
        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == cut);

        // P1 activates the planeswalker on P1's turn.
        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        game.Emit(new StepBegan(Step.Main1, P1));
        var loyalty = game.LegalActions(P1).OfType<ActivateAbility>().First(x => x.Source == pw);
        game.Take(loyalty, P1);
        Settle(game);

        // Now Cut Short (an instant) can target and destroy the planeswalker.
        var cast = game.LegalActions(P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == cut);
        Assert.NotNull(cast);
        game.Take(cast, P0);
        Settle(game);

        Assert.Equal(Zone.Graveyard, game.State.Object(pw).Zone);
    }
}
