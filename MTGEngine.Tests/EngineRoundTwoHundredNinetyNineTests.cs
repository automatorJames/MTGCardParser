using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and ninety-nine (override batch 188):
/// Thought Prison; Portent Tracker; Azula, Cunning Usurper;
/// Dancing Sword; Fiery Bombardment; and Battle for Bretagard.
/// </summary>
public sealed class EngineRoundTwoHundredNinetyNineTests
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

    // ---- 1. Thought Prison ----

    [Fact]
    public void ThoughtPrisonDealsDamageWhenSpellSharesManaValueWithExiledCard()
    {
        var game = Started(new EagerAgent(yes: true), new EagerAgent(yes: true));
        Flush(game, 0);
        Flush(game, 1);
        var greenBear = Put(game, Cards.Vanilla("Green Bear", "{1}{G}", 2, 2), 1, Zone.Hand);
        var prison = Put(game, Cards.Named("Thought Prison"), 0, Zone.Hand);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == prison), P0);
        Settle(game);
        Assert.Equal(Zone.Exile, game.State.Object(greenBear).Zone);

        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        game.Emit(new StepBegan(Step.Main1, P1));
        var lifeBefore = game.State.Player(P1).Life;
        var whiteBear = Put(game, Cards.Vanilla("White Bear", "{1}{W}", 2, 2), 1, Zone.Hand);
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == whiteBear), P1);
        Settle(game);

        Assert.Equal(lifeBefore - 2, game.State.Player(P1).Life);
    }

    // ---- 2. Portent Tracker ----

    [Fact]
    public void PortentTrackerRemovesDefenseCounterFromOpponentProtectedBattle()
    {
        var game = Started();
        var tracker = Put(game, Cards.Named("Portent Tracker"), 0);
        var battle = Put(game, new CardDefinition("Test Siege", ManaCost.Parse("{2}"), [], ["Battle"], ["Siege"], null, null, null, [], [], [], Defense: 4), 0);
        game.Emit(new ChoiceRecorded(battle, "Protector", "1"));

        var tap = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == tracker);
        game.Take(tap, P0);
        Settle(game);

        Assert.Equal(3, game.State.Object(battle).CountersOf("defense"));
    }

    // ---- 3. Azula, Cunning Usurper ----

    [Fact]
    public void AzulaCunningUsurperCastsExiledCardWithFlashAndAnyManaOnYourTurn()
    {
        var game = Started();
        // Give P0 only blue/black/red mana (no green!).
        game.Emit(new ManaAdded(P0, Color.Blue, 5));
        game.Emit(new ManaAdded(P0, Color.Black, 5));
        game.Emit(new ManaAdded(P0, Color.Red, 5));
        var oppBear = Put(game, Cards.Vanilla("Opp Bear", "{1}{G}", 2, 2), 1);
        var azula = Put(game, Cards.Named("Azula, Cunning Usurper"), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == azula), P0);
        Settle(game);
        Assert.Equal(Zone.Exile, game.State.Object(oppBear).Zone);

        // Move to BeginCombat (non-sorcery timing) with no green mana in pool.
        game.Emit(new StepBegan(Step.BeginCombat, P0));

        var cast = game.LegalActions(P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == oppBear);
        Assert.NotNull(cast);
        game.Take(cast, P0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, game.State.Object(oppBear).Zone);
        Assert.Equal(P0, game.State.Object(oppBear).Controller);
    }

    // ---- 4. Dancing Sword ----

    [Fact]
    public void DancingSwordAnimatesAndStopsBeingEquipmentWhenEquippedCreatureDies()
    {
        var bear = default(ObjectId);
        var game = Started(new EagerAgent(yes: true, pickTargets: t => t.Candidates.Where(c => c.Object == bear).DefaultIfEmpty(t.Candidates[0]).Take(1)));
        Flush(game);
        bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0);
        var sword = Put(game, Cards.Named("Dancing Sword"), 0);
        game.Emit(new Attached(sword, bear));

        var bolt = Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == bolt), P0);
        Settle(game);

        var traits = Characteristics.Of(game.State, game.State.Object(sword));
        Assert.Contains("Creature", traits.Types);
        Assert.Contains("Construct", traits.Subtypes);
        Assert.DoesNotContain("Equipment", traits.Subtypes);
        Assert.Equal(2, traits.Power);
        Assert.Equal(1, traits.Toughness);
        Assert.Contains("Flying", traits.Keywords);
    }

    // ---- 5. Fiery Bombardment ----

    [Fact]
    public void FieryBombardmentDealsDamageEqualToRedManaSymbolsInSacrificedCreature()
    {
        var game = Started(new EagerAgent(pickTargets: t => t.Candidates.Where(c => c.Player == P1).DefaultIfEmpty(t.Candidates[0]).Take(1)));
        Flush(game);
        var bombard = Put(game, Cards.Named("Fiery Bombardment"), 0);
        Put(game, Cards.Vanilla("Triple Red", "{R}{R}{R}", 3, 3), 0);
        var lifeBefore = game.State.Player(P1).Life;

        var act = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == bombard);
        game.Take(act, P0);
        Settle(game);

        Assert.Equal(lifeBefore - 3, game.State.Player(P1).Life);
    }

    // ---- 6. Battle for Bretagard ----

    [Fact]
    public void BattleForBretagardChapterThreeCopiesDifferentlyNamedTokens()
    {
        var game = Started(new EagerAgent(pickTargets: t => t.Candidates));
        var saga = Put(game, Cards.Named("Battle for Bretagard"), 0);
        Settle(game);
        game.Emit(new CountersChanged(saga, "lore", 1));
        Settle(game);
        // Chapter I created a Human Warrior token, Chapter II created an Elf Warrior token (2 differently named tokens).
        var before = game.State.Battlefield.Count(x => x.Controller == P0 && x.IsToken);
        Assert.Equal(2, before);

        game.Emit(new CountersChanged(saga, "lore", 1));
        Settle(game);

        var after = game.State.Battlefield.Count(x => x.Controller == P0 && x.IsToken);
        Assert.Equal(4, after);
    }
}
