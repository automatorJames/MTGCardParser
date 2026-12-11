using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round three hundred and seven (override batch 196):
/// Arboria; Powerleech; Haunting Wind; The Fallen; Pit Automaton; and Island Sanctuary.
/// </summary>
public sealed class EngineRoundThreeHundredSevenTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class EagerAgent(bool yes = true, bool attackAll = false) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseAttackers atk when attackAll => new DecisionResponse(Objects: atk.Candidates),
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

    static CardDefinition Creature(string name, int power, int toughness, params string[] keywords) =>
        new(name, ManaCost.Parse("{2}"), [], ["Creature"], ["Beast"], power, toughness, null,
            keywords.Length > 0 ? [new KeywordLine(keywords.Select(k => new KeywordInstance(k)).ToList())] : [],
            [.. keywords], []);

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
    public void ArboriaPreventsAttackingPlayerWhoDidNothingLastTurn()
    {
        var game = Started(first: new EagerAgent(yes: false), second: new EagerAgent(yes: false, attackAll: true));
        Put(game, Cards.Named("Arboria"), 0);
        Put(game, Creature("Goblin Attacker", 2, 2), 1);

        // P0 passes a turn without casting a spell or putting a nontoken permanent onto the battlefield.
        game.PlayTurn(P0);
        var p0LifeBefore = game.State.Player(P0).Life;

        // P1 tries to attack P0, but Arboria prevents attacking P0.
        game.PlayTurn(P1);

        Assert.Equal(p0LifeBefore, game.State.Player(P0).Life);
        Assert.DoesNotContain(game.Log.OfType<AttackersDeclared>(), a => a.Player == P1 && a.Attackers.Count > 0);
    }

    [Fact]
    public void PowerleechGainsLifeOnOpponentArtifactTapAndNonTapActivation()
    {
        var game = Started();
        Put(game, Cards.Named("Powerleech"), 0);
        var art = Put(game, new CardDefinition(
            "Test Artifact", ManaCost.Parse("{2}"), [], ["Artifact"], [], null, null, null,
            [new ActivatedAbility([new PayMana(["{1}"])], new GainLife(new PlayerSelector(PlayerKind.You), new Fixed(1)))],
            [], []), 1);
        var p0Before = game.State.Player(P0).Life;

        // 1) Opponent's artifact becomes tapped -> Powerleech triggers (+1 life).
        game.Emit(new Tapped(art));
        Settle(game);
        Assert.Equal(p0Before + 1, game.State.Player(P0).Life);

        // 2) Opponent activates artifact's non-tap ability -> Powerleech triggers (+1 life).
        game.Emit(new StepBegan(Step.Main1, P1));
        game.Emit(new ManaAdded(P1, Color.White, 1));
        var act = game.LegalActions(P1).OfType<ActivateAbility>().First(a => a.Source == art);
        game.Take(act, P1);
        Settle(game);
        Assert.Equal(p0Before + 2, game.State.Player(P0).Life);
    }

    [Fact]
    public void HauntingWindDealsDamageToArtifactControllerOnTapAndNonTapActivation()
    {
        var game = Started();
        Put(game, Cards.Named("Haunting Wind"), 0);
        var art = Put(game, new CardDefinition(
            "Test Artifact", ManaCost.Parse("{2}"), [], ["Artifact"], [], null, null, null,
            [new ActivatedAbility([new PayMana(["{1}"])], new Draw(new PlayerSelector(PlayerKind.You), new Fixed(1)))],
            [], []), 1);
        var p1Before = game.State.Player(P1).Life;

        game.Emit(new Tapped(art));
        Settle(game);
        Assert.Equal(p1Before - 1, game.State.Player(P1).Life);

        game.Emit(new StepBegan(Step.Main1, P1));
        game.Emit(new ManaAdded(P1, Color.White, 1));
        var act = game.LegalActions(P1).OfType<ActivateAbility>().First(a => a.Source == art);
        game.Take(act, P1);
        Settle(game);
        Assert.Equal(p1Before - 2, game.State.Player(P1).Life);
    }

    [Fact]
    public void TheFallenDealsUpkeepDamageToPreviouslyDamagedOpponent()
    {
        var game = Started();
        var fallen = Put(game, Cards.Named("The Fallen"), 0);
        var p1Before = game.State.Player(P1).Life;

        // The Fallen deals 2 damage to P1.
        game.DealDamage(fallen, TargetRef.Of(P1), 2, combat: false);
        Assert.Equal(p1Before - 2, game.State.Player(P1).Life);

        // At P0's upkeep, The Fallen deals 1 damage to P1.
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);
        Assert.Equal(p1Before - 3, game.State.Player(P1).Life);
    }

    [Fact]
    public void PitAutomatonCopiesNextExhaustAbilityActivatedThisTurn()
    {
        var game = Started();
        var pit = Put(game, Cards.Named("Pit Automaton"), 0);
        var exhauster = Put(game, new CardDefinition(
            "Exhaust Tester", ManaCost.Parse("{2}"), [], ["Creature"], ["Construct"], 2, 2, null,
            [
                new ActivatedAbility([new PayMana(["{1}"])], new GainLife(new PlayerSelector(PlayerKind.You), new Fixed(3))),
                new ActivationLimits([new Timing("Exhaust")]),
            ], [], []), 0);
        var lifeBefore = game.State.Player(P0).Life;

        // Activate Pit Automaton's {2}, {T} copy ability.
        game.Emit(new ManaAdded(P0, Color.Green, 3));
        var pitAct = game.LegalActions(P0).OfType<ActivateAbility>().Last(a => a.Source == pit);
        game.Take(pitAct, P0);
        Settle(game);

        // Activate the Exhaust ability -> copied once by Pit Automaton (+6 life total).
        var exhaustAct = game.LegalActions(P0).OfType<ActivateAbility>().First(a => a.Source == exhauster);
        game.Take(exhaustAct, P0);
        Settle(game);

        Assert.Equal(lifeBefore + 6, game.State.Player(P0).Life);
    }

    [Fact]
    public void IslandSanctuarySkipsDrawToPreventGroundAttacksUntilNextTurn()
    {
        var game = Started(first: new EagerAgent(yes: true), second: new EagerAgent(yes: false, attackAll: true));
        Put(game, Cards.Named("Island Sanctuary"), 0);
        var ground = Put(game, Creature("Ground Bear", 2, 2), 1);
        var flyer = Put(game, Creature("Wind Drake", 2, 2, "Flying"), 1);

        // P0's draw step: Island Sanctuary triggers optional replacement -> P0 skips draw.
        game.Emit(new StepBegan(Step.Draw, P0));
        var handBefore = game.State.Player(P0).Hand.Count;
        game.Draw(P0, 1);
        Assert.Equal(handBefore, game.State.Player(P0).Hand.Count);

        // On P1's turn, only the flyer can attack P0; the ground creature is barred.
        game.PlayTurn(P1);
        var declared = game.Log.OfType<AttackersDeclared>().LastOrDefault(a => a.Player == P1);
        Assert.NotNull(declared);
        Assert.Contains(flyer, declared.Attackers);
        Assert.DoesNotContain(ground, declared.Attackers);
    }
}
