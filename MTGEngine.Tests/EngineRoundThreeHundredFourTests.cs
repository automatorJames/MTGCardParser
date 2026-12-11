using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round three hundred and four (override batch 193):
/// Cemetery Prowler; Edgar, King of Figaro; Foul Emissary;
/// Market Gnome; Biomancer's Familiar; and Strict Proctor.
/// </summary>
public sealed class EngineRoundThreeHundredFourTests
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

    [Fact]
    public void CemeteryProwlerReducesSpellCostPerSharedCardType()
    {
        var game = Started();
        var exiled = Put(game, new CardDefinition("Myr", ManaCost.Parse("{2}"), [], ["Artifact", "Creature"], ["Myr"], 1, 1, null, [], [], []), 0, Zone.Graveyard);
        Put(game, Cards.Named("Cemetery Prowler"), 0);
        Settle(game);
        Assert.Equal(Zone.Exile, game.State.Object(exiled).Zone);

        var golem = Put(game, new CardDefinition("Golem", ManaCost.Parse("{4}"), [], ["Artifact", "Creature"], ["Golem"], 3, 3, null, [], [], []), 0, Zone.Hand);
        // Shares both Artifact and Creature -> costs {2} less ({4} -> {2}).
        game.Emit(new ManaAdded(P0, Color.Green, 2));
        Assert.Contains(game.LegalActions(P0).OfType<CastSpell>(), c => c.Card == golem);
        game.Take(new CastSpell(golem), P0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, game.State.Object(golem).Zone);
    }

    [Fact]
    public void EdgarKingOfFigaroAutoWinsFirstCoinFlipsEachTurn()
    {
        var game = Started();
        Put(game, Cards.Named("Edgar, King of Figaro"), 0);
        var ctx = new EffectContext(game, P0, null, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance));

        Interpreter.Execute(new FlipCoin(new PlayerSelector(PlayerKind.You), Count: new Fixed(5)), ctx);

        Assert.Equal(5, game.FlipsWon);
        Assert.True(game.WonLastFlip);
    }

    [Fact]
    public void FoulEmissaryCreatesEldraziHorrorWhenSacrificedForEmerge()
    {
        var game = Started();
        Put(game, Cards.Named("Foul Emissary"), 0); // MV 3
        var emergeSpell = Put(game, new CardDefinition(
            "Test Emerger", ManaCost.Parse("{8}"), [], ["Creature"], ["Eldrazi"], 5, 6, null,
            [new KeywordLine([new KeywordInstance("Emerge", Cost: new PayMana(["{5}", "{U}"]))])],
            ["Emerge"], []), 0, Zone.Hand);
        // Emerge cost {5}{U} reduced by Foul Emissary's MV 3 -> {2}{U}.
        game.Emit(new ManaAdded(P0, Color.Blue, 3));

        var cast = game.LegalActions(P0).OfType<CastSpell>().FirstOrDefault(c => c.Card == emergeSpell && c.Alternative != 0);
        Assert.NotNull(cast);
        game.Take(cast, P0);
        Settle(game);

        Assert.Contains(game.State.Battlefield, o => o.Controller == P0 && o.IsToken && o.Card.Subtypes.Contains("Eldrazi") && o.Card.Subtypes.Contains("Horror") && o.Card.Power == 3 && o.Card.Toughness == 2);
    }

    [Fact]
    public void MarketGnomeGainsLifeAndDrawsWhenExiledWhileCrafting()
    {
        var game = Started();
        var gnome = Put(game, Cards.Named("Market Gnome"), 0);
        var back = new CardDefinition("Crafted Back", ManaCost.Free, [], ["Artifact"], [], null, null, null, [], [], []);
        var crafter = Put(game, new CardDefinition(
            "Test Crafter", ManaCost.Parse("{1}"), [], ["Artifact"], [], null, null, null,
            KeywordAbilities.Expand([new KeywordLine([new KeywordInstance("Craft", Parameter: "artifact", Cost: new PayMana(["{1}"]))])], false).ToImmutableList(),
            ["Craft"], [], Back: back), 0);
        game.Emit(new ManaAdded(P0, Color.White, 2));
        var lifeBefore = game.State.Player(P0).Life;
        var handBefore = game.State.Player(P0).Hand.Count;

        var craftAction = game.LegalActions(P0).OfType<ActivateAbility>().FirstOrDefault(a => a.Source == crafter);
        Assert.NotNull(craftAction);
        game.Take(craftAction, P0);
        Settle(game);

        Assert.Equal(Zone.Exile, game.State.Object(gnome).Zone);
        Assert.Equal(lifeBefore + 1, game.State.Player(P0).Life);
        Assert.Equal(handBefore + 1, game.State.Player(P0).Hand.Count);
    }

    [Fact]
    public void BiomancersFamiliarLetsCreatureAdaptEvenWithPlusOneCounters()
    {
        ObjectId mutant = default;
        var game = Started(new EagerAgent(pickTargets: t => [TargetRef.Of(mutant)]));
        var familiar = Put(game, Cards.Named("Biomancer's Familiar"), 0);
        mutant = Put(game, new CardDefinition("Mutant", ManaCost.Parse("{2}"), [], ["Creature"], ["Mutant"], 2, 2, null, [], [], []), 0);
        game.Emit(new CountersChanged(mutant, "+1/+1", 1));

        // Activate Biomancer's Familiar's {T} ability targeting Mutant.
        var tapAbility = game.LegalActions(P0).OfType<ActivateAbility>().First(a => a.Source == familiar);
        game.Take(tapAbility, P0);
        Settle(game);

        // Adapt 2 now succeeds despite already having a +1/+1 counter.
        var ctx = new EffectContext(game, P0, mutant, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance));
        KeywordActions.Execute(new KeywordAction([new KeywordInstance("Adapt", Amount: new Fixed(2))]), ctx);
        Assert.Equal(3, game.State.Object(mutant).CountersOf("+1/+1"));

        // Second Adapt 2 does nothing because the "next time" effect was consumed.
        KeywordActions.Execute(new KeywordAction([new KeywordInstance("Adapt", Amount: new Fixed(2))]), ctx);
        Assert.Equal(3, game.State.Object(mutant).CountersOf("+1/+1"));
    }

    [Fact]
    public void StrictProctorCountersEtbTriggerUnlessControllerPaysTwo()
    {
        var game = Started();
        Put(game, Cards.Named("Strict Proctor"), 0);
        var lifeBefore = game.State.Player(P1).Life;

        var etbCreature = new CardDefinition(
            "ETB Healer", ManaCost.Parse("{2}"), [], ["Creature"], ["Cleric"], 2, 2, null,
            [new TriggeredAbility(new ObjectEvent(new Self(), ["EntersTheBattlefield"]), new GainLife(new PlayerSelector(PlayerKind.You), new Fixed(5)))],
            [], []);
        Put(game, etbCreature, 1);
        Settle(game);

        // P1 had no mana to pay {2}, so Strict Proctor countered the ETB trigger.
        Assert.Equal(lifeBefore, game.State.Player(P1).Life);
    }
}
