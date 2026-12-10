using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and ninety-eight (override batch 187):
/// Obeka, Splitter of Seconds; Chandra, Chill of Compliance; Meddle;
/// Quicksilver Dragon; Risen Executioner; and Infectious Rage.
/// </summary>
public sealed class EngineRoundTwoHundredNinetyEightTests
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

    // ---- 1. Obeka, Splitter of Seconds ----

    [Fact]
    public void ObekaSplitterOfSecondsGrantsAdditionalUpkeepsEqualToCombatDamage()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new GreedyAgent(), new EagerAgent(false), 0);
        Put(game, Cards.Named("Obeka, Splitter of Seconds"), 0);
        Put(game, new CardDefinition(
            "Upkeep Healer", ManaCost.Parse("{1}"), [], ["Enchantment"], [], null, null, null,
            [new TriggeredAbility(
                new PhaseEvent(new PhaseRef("Upkeep", "Beginning", new PlayerSelector(PlayerKind.You))),
                new GainLife(new PlayerSelector(PlayerKind.You), new Fixed(1)))],
            [], []), 0);

        var lifeBefore = game.State.Player(P0).Life;
        game.PlayTurn(P0);

        // 1 normal upkeep + 2 extra upkeeps from Obeka's 2 combat damage = +3 life.
        Assert.Equal(lifeBefore + 3, game.State.Player(P0).Life);
    }

    // ---- 2. Chandra, Chill of Compliance ----

    [Fact]
    public void ChandraChillOfComplianceSurveilNoncreatureNonlandReturnsToHand()
    {
        var game = Started(new EagerAgent(yes: true, pickTargets: t => t.Candidates.Take(1)));
        var chandra = Put(game, Cards.Named("Chandra, Chill of Compliance"), 0);
        game.Emit(new CountersChanged(chandra, "loyalty", 4));
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Library);

        var plusOne = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == chandra);
        game.Take(plusOne, P0);
        Settle(game);

        Assert.Equal(Zone.Hand, game.State.Object(bolt).Zone);
    }

    // ---- 3. Meddle ----

    [Fact]
    public void MeddleChangesSingleCreatureTargetSpellToAnotherCreature()
    {
        var bear1 = default(ObjectId);
        var oppBear = default(ObjectId);
        var game = Started(
            new EagerAgent(pickTargets: t => t.Candidates.Where(c => c.Object == oppBear).DefaultIfEmpty(t.Candidates[0]).Take(1)),
            new EagerAgent(pickTargets: t => t.Candidates.Where(c => c.Object == bear1).DefaultIfEmpty(t.Candidates[0]).Take(1)));
        Flush(game, 0);
        Flush(game, 1);
        bear1 = Put(game, Cards.Vanilla("Bear 1", "{1}{G}", 2, 2), 0);
        oppBear = Put(game, Cards.Vanilla("Opp Bear", "{1}{G}", 2, 2), 1);
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 1, Zone.Hand);
        var meddle = Put(game, Cards.Named("Meddle"), 0, Zone.Hand);

        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == bolt), P1);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == meddle), P0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, game.State.Object(bear1).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(oppBear).Zone);
    }

    // ---- 4. Quicksilver Dragon ----

    [Fact]
    public void QuicksilverDragonRedirectsSpellTargetingOnlyItToAnotherCreature()
    {
        var dragon = default(ObjectId);
        var oppBear = default(ObjectId);
        var game = Started(
            new EagerAgent(pickTargets: t => t.Candidates.Where(c => c.Object == oppBear).DefaultIfEmpty(t.Candidates[0]).Take(1)),
            new EagerAgent(pickTargets: t => t.Candidates.Where(c => c.Object == dragon).DefaultIfEmpty(t.Candidates[0]).Take(1)));
        Flush(game, 0);
        Flush(game, 1);
        dragon = Put(game, Cards.Named("Quicksilver Dragon"), 0);
        oppBear = Put(game, Cards.Vanilla("Opp Bear", "{1}{G}", 2, 2), 1);
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 1, Zone.Hand);

        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == bolt), P1);
        var redirect = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == dragon);
        game.Take(redirect, P0);
        Settle(game);

        Assert.Equal(0, game.State.Object(dragon).Damage);
        Assert.Equal(Zone.Graveyard, game.State.Object(oppBear).Zone);
    }

    // ---- 5. Risen Executioner ----

    [Fact]
    public void RisenExecutionerCastsFromGraveyardWithExtraCostPerOtherCreatureCard()
    {
        var game = Started();
        var exec = Put(game, Cards.Named("Risen Executioner"), 0, Zone.Graveyard);
        Put(game, Cards.Vanilla("Dead Bear 1", "{1}{G}", 2, 2), 0, Zone.Graveyard);
        Put(game, Cards.Vanilla("Dead Bear 2", "{1}{G}", 2, 2), 0, Zone.Graveyard);

        // Base cost {2}{B}{B} + {2} for 2 other creature cards = {4}{B}{B}. 5 mana is not enough.
        game.Emit(new ManaAdded(P0, Color.Black, 5));
        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == exec);

        // Adding 1 more mana (total 6) makes it castable from graveyard.
        game.Emit(new ManaAdded(P0, Color.Black, 1));
        var cast = game.LegalActions(P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == exec);
        Assert.NotNull(cast);
        game.Take(cast, P0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, game.State.Object(exec).Zone);
    }

    // ---- 6. Infectious Rage ----

    [Fact]
    public void InfectiousRageReturnsAttachedToAnotherCreatureWhenEnchantedCreatureDies()
    {
        var bear1 = default(ObjectId);
        var game = Started(new EagerAgent(pickTargets: t => t.Candidates.Where(c => c.Object == bear1).DefaultIfEmpty(t.Candidates[0]).Take(1)));
        Flush(game);
        bear1 = Put(game, Cards.Vanilla("Bear 1", "{1}{G}", 2, 2), 0);
        var bear2 = Put(game, Cards.Vanilla("Bear 2", "{1}{G}", 2, 2), 0);
        var rage = Put(game, Cards.Named("Infectious Rage"), 0);
        game.Emit(new Attached(rage, bear1));

        var bolt = Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == bolt), P0);
        Settle(game);

        Assert.Equal(Zone.Graveyard, game.State.Object(bear1).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(rage).Zone);
        Assert.Equal(bear2, game.State.Object(rage).AttachedTo);
    }
}
