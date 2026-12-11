using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round three hundred and ten (override batch 199):
/// Nafs Asp; Glass Asp; Brutal Suppression; Aetherplasm;
/// Cryptic Gateway; and Charmed Pendant.
/// </summary>
public sealed class EngineRoundThreeHundredTenTests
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

    static CardDefinition Creature(string name, string cost, int power, int toughness, params string[] subtypes)
    {
        var mana = ManaCost.Parse(cost);
        return new(name, mana, [], ["Creature"], [.. subtypes], power, toughness, null, [], [], [.. mana.Colored.Keys]);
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
    public void NafsAspCreatesDelayedDrawStepUnlessPaidTrigger()
    {
        var game = Started();
        var asp = Put(game, Cards.Named("Nafs Asp"), 0);

        game.DealDamage(asp, TargetRef.Of(P1), 1, combat: false);
        Settle(game);
        Assert.Equal(19, game.State.Player(P1).Life);

        // At P1's next draw step, P1 has no mana to pay {1} and loses 1 life.
        game.Emit(new StepBegan(Step.Draw, P1));
        Settle(game);

        Assert.Equal(18, game.State.Player(P1).Life);
    }

    [Fact]
    public void GlassAspCreatesDelayedDrawStepUnlessPaidTriggerOnCombatDamage()
    {
        var game = Started();
        var asp = Put(game, Cards.Named("Glass Asp"), 0);

        game.DealDamage(asp, TargetRef.Of(P1), 2, combat: true);
        Settle(game);
        Assert.Equal(18, game.State.Player(P1).Life);

        // At P1's next draw step, P1 has no mana to pay {2} and loses 2 life.
        game.Emit(new StepBegan(Step.Draw, P1));
        Settle(game);

        Assert.Equal(16, game.State.Player(P1).Life);
    }

    [Fact]
    public void BrutalSuppressionRequiresSacrificingALandToActivateNontokenRebel()
    {
        var game = Started(second: new EagerAgent(true));
        Put(game, Cards.Named("Brutal Suppression"), 0);

        var rebelCard = new CardDefinition(
            "Test Rebel", ManaCost.Parse("{1}{W}"), [], ["Creature"], ["Human", "Rebel"], 2, 2, null,
            [new ActivatedAbility([new TapSelf()], new Draw(new PlayerSelector(PlayerKind.You), new Fixed(1)))],
            [], [Color.White]);
        var rebel = Put(game, rebelCard, 1);

        // With no lands, P1 cannot activate the nontoken Rebel's ability.
        Assert.DoesNotContain(game.LegalActions(P1).OfType<ActivateAbility>(), a => a.Source == rebel);

        // With a land, P1 can activate it and sacrifices the land as part of the cost.
        var plains = Put(game, Cards.Basic("Plains"), 1);
        var act = game.LegalActions(P1).OfType<ActivateAbility>().First(a => a.Source == rebel);
        game.Take(act, P1);
        Settle(game);

        Assert.Equal(Zone.Graveyard, game.State.Object(plains).Zone);
    }

    [Fact]
    public void AetherplasmBouncesItselfAndPutsHandCreatureOntoBattlefieldBlocking()
    {
        ObjectId big = default;
        var game = Started(first: new EagerAgent(pickTargets: t => t.Candidates.Contains(TargetRef.Of(big)) ? [TargetRef.Of(big)] : t.Candidates.Take(1)));
        var plasm = Put(game, Cards.Named("Aetherplasm"), 0);
        big = Put(game, Creature("Colossus", "{5}{G}", 5, 5, "Giant"), 0, Zone.Hand);
        var attacker = Put(game, Creature("Invader", "{2}{R}", 3, 3, "Warrior"), 1);

        game.Emit(new StepBegan(Step.DeclareAttackers, P1));
        game.Emit(new AttackersDeclared(P1, [attacker]));
        game.Emit(new StepBegan(Step.DeclareBlockers, P1));
        game.Emit(new BlockersDeclared(P0, [(plasm, attacker)]));
        Settle(game);

        Assert.Equal(Zone.Hand, game.State.Object(plasm).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(big).Zone);
        Assert.Equal(attacker, game.State.Object(big).Blocking);
    }

    [Fact]
    public void CrypticGatewayPutsCreatureSharingTypeWithBothTappedCreatures()
    {
        var game = Started();
        var gateway = Put(game, Cards.Named("Cryptic Gateway"), 0);
        Put(game, Creature("Elf Warrior", "{1}{G}", 2, 2, "Elf", "Warrior"), 0);
        Put(game, Creature("Human Warrior", "{1}{W}", 2, 2, "Human", "Warrior"), 0);
        var onlyElf = Put(game, Creature("Solo Elf", "{G}", 1, 1, "Elf"), 0, Zone.Hand);
        var goblinWarrior = Put(game, Creature("Goblin Warrior", "{2}{R}", 3, 2, "Goblin", "Warrior"), 0, Zone.Hand);

        var act = game.LegalActions(P0).OfType<ActivateAbility>().First(a => a.Source == gateway);
        game.Take(act, P0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, game.State.Object(goblinWarrior).Zone);
        Assert.Equal(Zone.Hand, game.State.Object(onlyElf).Zone);
    }

    [Fact]
    public void CharmedPendantAddsManaMatchingMilledCardColoredSymbols()
    {
        var game = Started();
        var pendant = Put(game, Cards.Named("Charmed Pendant"), 0);
        var milled = Put(game, Creature("Dimir Sphinx", "{3}{U}{U}{B}", 4, 4, "Sphinx"), 0, Zone.Library);

        var act = game.LegalActions(P0).OfType<ActivateAbility>().First(a => a.Source == pendant);
        game.Take(act, P0);
        Settle(game);

        Assert.Equal(Zone.Graveyard, game.State.Object(milled).Zone);
        Assert.Equal(2, game.State.Player(P0).Pool.Of(Color.Blue));
        Assert.Equal(1, game.State.Player(P0).Pool.Of(Color.Black));
        Assert.Equal(3, game.State.Player(P0).Pool.Total);
    }
}
