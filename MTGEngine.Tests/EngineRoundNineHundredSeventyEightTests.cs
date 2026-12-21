namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and seventy-eight, from playtest batch 977 and user bug reports.
/// </summary>
public sealed class EngineRoundNineHundredSeventyEightTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        return id;
    }

    [Fact]
    public void Auto_payment_taps_lands_before_Creeping_Peeper()
    {
        // Casting a 3-mana enchantment with plenty of untapped lands tapped Creeping Peeper instead of a land.
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        var peeper = Put(game, Cards.Named("Creeping Peeper"), P0);
        game.Emit(new SummoningSicknessCleared(P0));
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Basic("Island"), P0);
        var skull = Put(game, Cards.Named("Cracked Skull"), P0, Zone.Hand);
        var plan = ManaPayment.Plan(game.State, P0, ManaCost.Parse("{2}{U}"), purpose: new ManaPayment.Purpose(Spell: game.State.Object(skull)));
        Assert.NotNull(plan);
        Assert.DoesNotContain(plan, x => x.Source.Id == peeper);

        // Negative case: with only two Islands, Creeping Peeper is tapped to pay the third mana.
        var shortGame = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        shortGame.Emit(new StepBegan(Step.Main1, P0));
        var peeper2 = Put(shortGame, Cards.Named("Creeping Peeper"), P0);
        shortGame.Emit(new SummoningSicknessCleared(P0));
        Put(shortGame, Cards.Basic("Island"), P0);
        Put(shortGame, Cards.Basic("Island"), P0);
        var skull2 = Put(shortGame, Cards.Named("Cracked Skull"), P0, Zone.Hand);
        var shortPlan = ManaPayment.Plan(shortGame.State, P0, ManaCost.Parse("{2}{U}"), purpose: new ManaPayment.Purpose(Spell: shortGame.State.Object(skull2)));
        Assert.NotNull(shortPlan);
        Assert.Contains(shortPlan, x => x.Source.Id == peeper2);
    }

    [Fact]
    public void Heuristic_names_opponents_battlefield_creature_for_Runed_Halo()
    {
        // Search cast Runed Halo and named Sphere of Safety from its own deck instead of Benalish Marshal on the opponent's board.
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        Put(game, Cards.Named("Benalish Marshal"), P1);
        Put(game, Cards.Named("Sphere of Safety"), P0, Zone.Hand);
        var choose = new ChooseOne(P0, "Name a card", ["Sphere of Safety", "Benalish Marshal", "Plains"]) { AnyName = "Card" };
        var heuristic = new MTGEngine.Agents.Heuristics.HeuristicAgent(seed: 1);
        var chosen = heuristic.Decide(game.State, choose);
        Assert.Equal("Benalish Marshal", choose.Options[chosen.Index]);
    }

    [Fact]
    public void Exalted_makes_zero_power_Noble_Hierarch_attack_into_an_empty_board()
    {
        // Search never attacked with a 0/1 Exalted Noble Hierarch into an empty board.
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        var hierarch = Put(game, Cards.Named("Noble Hierarch"), P0);
        game.Emit(new SummoningSicknessCleared(P0));
        game.Emit(new StepBegan(Step.BeginCombat, P0));

        var plans = MTGEngine.Agents.Search.CombatPlans.Attacks(game.State, P0);
        Assert.Contains(plans, p => p.Contains(hierarch));
        var sensible = MTGEngine.Agents.Search.CombatPlans.SensibleAttack(game.State, P0, [hierarch]);
        Assert.Contains(hierarch, sensible);

        var bears = Put(game, Cards.Named("Grizzly Bears"), P0);
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal(bears, Assert.Single(MTGEngine.Agents.Search.CombatPlans.SensibleAttack(game.State, P0, [hierarch, bears])));
    }

    [Fact]
    public void CombatPlans_skips_free_suicide_attacks_without_combat_tricks()
    {
        // Search attacked with Creeping Peeper (2/1) and Appendage Amalgam (3/2) into Erratic Apparition (1/3) and Clammy Prowler (2/5).
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Swamp"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        var fear = Put(game, Cards.Named("Fear of Infinity"), P0);
        var peeper = Put(game, Cards.Named("Creeping Peeper"), P0);
        var amalgam = Put(game, Cards.Named("Appendage Amalgam"), P0);
        Put(game, Cards.Named("Erratic Apparition"), P1);
        Put(game, Cards.Named("Clammy Prowler"), P1);
        game.Emit(new SummoningSicknessCleared(P0));
        game.Emit(new StepBegan(Step.BeginCombat, P0));

        var plans = MTGEngine.Agents.Search.CombatPlans.Attacks(game.State, P0);
        Assert.All(plans, p => Assert.DoesNotContain(peeper, p));
        Assert.All(plans, p => Assert.DoesNotContain(amalgam, p));
        Assert.Contains(plans, p => p.Contains(fear));

        // Negative case: holding an instant-speed trick/removal (and the mana for it) still allows considering those attackers.
        Put(game, Cards.Named("Lightning Bolt"), P0, Zone.Hand);
        Put(game, Cards.Basic("Mountain"), P0);
        var withTrick = MTGEngine.Agents.Search.CombatPlans.Attacks(game.State, P0);
        Assert.Contains(withTrick, p => p.Contains(amalgam));
    }

    [Fact]
    public void Speed_still_increases_after_Start_your_engines_permanent_leaves()
    {
        // Nesting Bot gave speed 1, was exiled, and later life loss by the opponent failed to raise speed to 2.
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        var bot = Put(game, Cards.Named("Nesting Bot"), P0);
        game.CheckStateAndTriggers();
        Assert.Equal(1, game.State.Player(P0).Speed);

        game.MoveToZone(bot, Zone.Exile);
        game.Emit(new TurnBegan(2, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        game.Emit(new LifeChanged(P1, -1, "damage"));
        game.Emit(new LifeChanged(P1, -1, "damage"));
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(2, game.State.Player(P0).Speed);
    }

    [Fact]
    public void Liliana_Defiant_Necromancer_minus_X_is_offered_for_MV_2_creature_in_graveyard()
    {
        // Liliana, Defiant Necromancer with 3 loyalty didn't offer [-X] when Gifted Aetherborn (MV 2) was in the graveyard.
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Swamp"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), new ChooseTwoAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        var liliana = Put(game, Cards.Named("Liliana, Heretical Healer // Liliana, Defiant Necromancer"), P0);
        game.Emit(new Transformed(liliana));
        game.Emit(new CountersChanged(liliana, "loyalty", 3));
        Put(game, Cards.Named("Serra Angel"), P0, Zone.Graveyard);
        Assert.DoesNotContain(game.LegalActions(P0).OfType<ActivateAbility>(), a => a.Source == liliana && a.Text.StartsWith("[−X]"));
        var aetherborn = Put(game, Cards.Named("Gifted Aetherborn"), P0, Zone.Graveyard);

        var minusX = game.LegalActions(P0).OfType<ActivateAbility>().FirstOrDefault(a => a.Source == liliana && a.Text.StartsWith("[−X]"));
        Assert.NotNull(minusX);
        game.Take(minusX, P0);
        game.ResolveStack();
        Assert.Equal(Zone.Battlefield, game.State.Object(aetherborn).Zone);
        Assert.Equal(1, game.State.Object(liliana).CountersOf("loyalty"));
    }

    [Fact]
    public void Each_player_discards_in_APNAP_order_simultaneously()
    {
        // Liliana [+2] asked the non-active player first and moved their card to the graveyard before the active player chose.
        var order = new List<(PlayerId Player, int OpponentGraveyardSize)>();
        var p0 = new DiscardOrderRecorder(P0, P1, order);
        var p1 = new DiscardOrderRecorder(P1, P0, order);
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Swamp"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), p0, p1, 0);
        game.Emit(new TurnBegan(2, P1));
        game.Emit(new StepBegan(Step.Main1, P1));
        Put(game, Cards.Basic("Swamp"), P0, Zone.Hand);
        Put(game, Cards.Basic("Swamp"), P0, Zone.Hand);
        Put(game, Cards.Basic("Island"), P1, Zone.Hand);
        Put(game, Cards.Basic("Island"), P1, Zone.Hand);
        var liliana = Put(game, Cards.Named("Liliana, Heretical Healer // Liliana, Defiant Necromancer"), P1);
        game.Emit(new Transformed(liliana));
        game.Emit(new CountersChanged(liliana, "loyalty", 3));

        var plusTwo = game.LegalActions(P1).OfType<ActivateAbility>().First(a => a.Source == liliana && a.Text.StartsWith("[+2]"));
        game.Take(plusTwo, P1);
        game.ResolveStack();

        Assert.Equal(2, order.Count);
        Assert.Equal(P1, order[0].Player);
        Assert.Equal(P0, order[1].Player);
        // Neither player saw the other's discarded card in the graveyard before choosing.
        Assert.Equal(0, order[0].OpponentGraveyardSize);
        Assert.Equal(0, order[1].OpponentGraveyardSize);
        Assert.Single(game.State.Player(P0).Graveyard);
        Assert.Single(game.State.Player(P1).Graveyard);
    }

    [Fact]
    public void Land_tutor_prefers_missing_Urzas_Tower_over_Shimmering_Grotto()
    {
        // Search tutored for Shimmering Grotto over Urza's Tower because Shimmering Grotto's filter was counted as 5 colors.
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        Put(game, Cards.Named("Urza's Power Plant"), P0);
        Put(game, Cards.Named("Moment's Peace"), P0, Zone.Hand);
        var grotto = Put(game, Cards.Named("Shimmering Grotto"), P0, Zone.Library);
        var tower = Put(game, Cards.Named("Urza's Tower"), P0, Zone.Library);
        var heuristic = new MTGEngine.Agents.Heuristics.HeuristicAgent(seed: 1);
        var search = new ChooseTargets(P0, "Search: choose cards", [TargetRef.Of(grotto), TargetRef.Of(tower)], 1, 1);
        Assert.Equal(TargetRef.Of(tower), Assert.Single(heuristic.Decide(game.State, search).Targets));

        // Once Tower is in play a missing Mine takes priority over another Tower.
        Put(game, Cards.Named("Urza's Tower"), P0);
        var mine = Put(game, Cards.Named("Urza's Mine"), P0, Zone.Library);
        var again = search with { Candidates = [TargetRef.Of(tower), TargetRef.Of(mine)] };
        Assert.Equal(TargetRef.Of(mine), Assert.Single(heuristic.Decide(game.State, again).Targets));
    }

    [Fact]
    public void Moments_Peace_can_be_flashed_back_through_Prophetic_Prism()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        var peace = Put(game, Cards.Named("Moment's Peace"), P0, Zone.Graveyard);
        Put(game, Cards.Named("Urza's Power Plant"), P0);
        Put(game, Cards.Named("Urza's Tower"), P0);
        Put(game, Cards.Named("Shimmering Grotto"), P0);
        // Filtering with Grotto costs one of the two other sources, leaving only two mana.
        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == peace);
        var prism = Put(game, Cards.Named("Prophetic Prism"), P0);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        var flashback = Assert.Single(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == peace);
        game.Take(flashback, P0);
        Assert.True(game.State.Object(prism).Tapped);
        Assert.Equal(Zone.Stack, game.State.Object(peace).Zone);
        game.ResolveStack();
        Assert.Equal(Zone.Exile, game.State.Object(peace).Zone);
    }

    [Fact]
    public void Shimmering_Grotto_needs_another_source_to_make_green()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        var grotto = Put(game, Cards.Named("Shimmering Grotto"), P0);
        Assert.False(game.PayMana(P0, ManaCost.Parse("{G}")));
        var island = Put(game, Cards.Basic("Island"), P0);
        Assert.True(game.PayMana(P0, ManaCost.Parse("{G}")));
        Assert.True(game.State.Object(grotto).Tapped);
        Assert.True(game.State.Object(island).Tapped);
    }

    [Fact]
    public void Sacrificing_a_Treasure_or_Eldrazi_Spawn_for_mana_standalone_is_pointless()
    {
        // Search sacrificed an Eldrazi Spawn token for {C} with nothing to cast; auto-payment spends it when needed.
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        Put(game, Cards.Named("Nest Invader"), P0);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        var spawn = Assert.Single(game.State.Battlefield, x => x.IsToken).Id;
        var treasure = game.CreateToken(new TokenSpec(Predefined: "Treasure"), P0);
        foreach (var id in new[] { spawn, treasure })
        {
            var sacMana = game.LegalActions(P0).OfType<ActivateAbility>().First(a => a.Source == id);
            Assert.True(MTGEngine.Agents.Heuristics.Restraint.Pointless(game.State, P0, sacMana));
        }
        Assert.True(game.PayMana(P0, ManaCost.Parse("{C}{G}")));
    }

    [Fact]
    public void CantBeTargeted_is_classified_as_helpful_intent()
    {
        // Vines of Vastwood targeted an opponent's creature instead of protecting Search's own creature.
        var card = Cards.Named("Vines of Vastwood");
        var selector = Assert.Single(TargetSlots.Of(card.SpellEffects)).Selector;
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        var vines = Put(game, card, P0, Zone.Stack);
        var own = Put(game, Cards.Named("Grizzly Bears"), P0);
        var opp = Put(game, Cards.Named("Grizzly Bears"), P1);
        var decision = new ChooseTargets(P0, "Choose a target", [TargetRef.Of(own), TargetRef.Of(opp)], 1, 1, vines, selector);
        var ranked = MTGEngine.Agents.Heuristics.HeuristicAgent.Rank(game.State, decision);
        Assert.Equal(TargetRef.Of(own), ranked[0].Target);
        Assert.True(ranked[0].Score > 0);
        Assert.True(ranked[1].Score < 0);
    }

    sealed class ChooseTwoAgent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseNumber => new DecisionResponse(Number: 2),
            ChooseTargets t => DecisionResponse.Of(t.Candidates.Take(t.Min)),
            _ => new PassiveAgent().Decide(state, decision),
        };
    }

    sealed class DiscardOrderRecorder(PlayerId me, PlayerId other, List<(PlayerId Player, int OpponentGraveyardSize)> order) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseTargets { Prompt: "Discard" } t)
            {
                order.Add((me, state.Player(other).Graveyard.Count));
                return DecisionResponse.Of(t.Candidates.Take(t.Min));
            }
            return new PassiveAgent().Decide(state, decision);
        }
    }
}
