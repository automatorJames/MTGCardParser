using System.Collections.Immutable;
using MTGEngine.Agents.Heuristics;
using MTGEngine.Agents.Search;

namespace MTGEngine.Tests;

public sealed class EngineRoundOneThousandEighteenTests
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        return id;
    }

    static Game Start(IDecisionMaker agent = null)
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Forest"), 30));
        var game = GameExtensions.Started(deck, deck, agent ?? new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    // Sweep backlog (r918/944/946): tapless counter-removal mana abilities that add a fixed symbol (Iceberg, Workhorse,
    // Rasputin Dreamweaver) pay like Pentad Prism's any-color one, once per counter held.
    [Theory]
    [InlineData(2, true)]
    [InlineData(1, false)]
    public void Tapless_counter_removal_mana_pays_for_fixed_symbols(int counters, bool canPay)
    {
        var game = Start();
        var iceberg = Put(game, Cards.Named("Iceberg"), P0, Zone.Battlefield);
        if (counters > 0)
            game.Emit(new CountersChanged(iceberg, "ice", counters));
        Assert.Equal(canPay, ManaPayment.CanPay(game.State, P0, ManaCost.Parse("{2}")));
    }

    // Sweep backlog (r918/946): "sacrifice this creature: add one mana of any color" (Wild Cantor, Gold tokens) pays without
    // tapping, only when plain sources aren't enough.
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Tapless_self_sacrifice_any_color_mana_pays_last(bool hasIsland, bool sacrificesCantor)
    {
        var game = Start();
        var cantor = Put(game, Cards.Named("Wild Cantor"), P0, Zone.Battlefield);
        if (hasIsland)
            Put(game, Cards.Basic("Island"), P0, Zone.Battlefield);
        var plan = ManaPayment.Plan(game.State, P0, ManaCost.Parse("{U}"));
        Assert.NotNull(plan);
        Assert.Equal(sacrificesCantor, plan.Any(x => x.Source.Id == cantor));
    }

    // Sweep backlog (r944/946/965): a land with both a plain tap mana ability and a counter-removal or self-sacrifice mana
    // ability (Vivid Crag, Crystal Vein, Sulfur Vent and 23 siblings) taps plainly first and spends its costly ability only
    // when plain sources won't cover the cost.
    [Theory]
    [InlineData("{R}", false)]
    [InlineData("{U}", true)]
    public void Dual_mode_counter_land_spends_counter_only_when_needed(string cost, bool spendsCounter)
    {
        var game = Start();
        var crag = Put(game, Cards.Named("Vivid Crag"), P0, Zone.Battlefield);
        game.Emit(new Untapped(crag));
        game.Emit(new CountersChanged(crag, "charge", 2));
        var plan = ManaPayment.Plan(game.State, P0, ManaCost.Parse(cost));
        Assert.NotNull(plan);
        Assert.Equal(spendsCounter, plan.Any(x => x.Source.Id == crag && x.Source.Costly));
    }

    [Theory]
    [InlineData("{B}", false)]
    [InlineData("{U}{R}", true)]
    public void Dual_mode_sacrifice_land_pays_mixed_mana_only_when_needed(string cost, bool sacrifices)
    {
        var game = Start();
        var vent = Put(game, Cards.Named("Sulfur Vent"), P0, Zone.Battlefield);
        game.Emit(new Untapped(vent));
        var plan = ManaPayment.Plan(game.State, P0, ManaCost.Parse(cost));
        Assert.NotNull(plan);
        Assert.Equal(sacrifices, plan.Any(x => x.Source.Id == vent && x.Source.Costly));
    }

    [Theory]
    [InlineData("{1}", false)]
    [InlineData("{2}", true)]
    public void Dual_mode_sacrifice_land_pays_double_mana_only_when_needed(string cost, bool sacrifices)
    {
        var game = Start();
        var vein = Put(game, Cards.Named("Crystal Vein"), P0, Zone.Battlefield);
        var plan = ManaPayment.Plan(game.State, P0, ManaCost.Parse(cost));
        Assert.NotNull(plan);
        Assert.Equal(sacrifices, plan.Any(x => x.Source.Id == vein && x.Source.Costly));
    }

    // Sweep backlog (b1006): when a multi-mana source (Black Lotus) joins two plain lands (Savannah, Plains) to pay {3},
    // the spare-mana pass drops every redundant single-mana land rather than stopping after the first.
    [Theory]
    [InlineData("{3}", 1)]
    [InlineData("{4}", 2)]
    public void Spare_mana_pass_drops_every_redundant_single_mana_source(string cost, int sourcesUsed)
    {
        var game = Start();
        Put(game, Cards.Named("Savannah"), P0, Zone.Battlefield);
        Put(game, Cards.Basic("Plains"), P0, Zone.Battlefield);
        Put(game, Cards.Named("Black Lotus"), P0, Zone.Battlefield);
        var plan = ManaPayment.Plan(game.State, P0, ManaCost.Parse(cost));
        Assert.NotNull(plan);
        Assert.Equal(sourcesUsed, plan.Count);
    }

    // Batch 1018: Needle Drop ("any target that was dealt damage this turn") discarded its filter predicates for "any"
    // targets and didn't check WasDealtDamage on players, so it could target undamaged players and creatures.
    [Fact]
    public void Needle_drop_targets_only_creatures_and_players_dealt_damage_this_turn()
    {
        var game = Start();
        Put(game, Cards.Basic("Mountain"), P0, Zone.Battlefield);
        var bear = Put(game, Cards.Named("Grizzly Bears"), P1, Zone.Battlefield);
        var needle = Put(game, Cards.Named("Needle Drop"), P0, Zone.Hand);
        var slot = TargetSlots.Of(Cards.Named("Needle Drop").SpellEffects).Single();

        // Negative case: no damage dealt this turn -> no legal targets, not castable.
        Assert.Empty(TargetSlots.Candidates(slot, game, P0, needle));
        Assert.DoesNotContain(game.LegalActions(P0), a => a is CastSpell c && c.Card == needle);

        // Damage dealt to opponent -> only opponent is a legal target.
        game.Emit(new DamageDealt(null, TargetRef.Of(P1), 1, false));
        Assert.Equal([TargetRef.Of(P1)], TargetSlots.Candidates(slot, game, P0, needle));
        Assert.Contains(game.LegalActions(P0), a => a is CastSpell c && c.Card == needle);

        // Damage dealt to bear -> both opponent and bear are legal targets, still not undamaged P0.
        game.Emit(new DamageDealt(null, TargetRef.Of(bear), 1, false));
        var both = TargetSlots.Candidates(slot, game, P0, needle);
        Assert.Contains(TargetRef.Of(P1), both);
        Assert.Contains(TargetRef.Of(bear), both);
        Assert.DoesNotContain(TargetRef.Of(P0), both);
    }

    // Batch 1018: Ensnaring Bridge's size-bound CombatRestriction evaluated Applies with printed types, so enchantments
    // animated by Starfield of Nyx weren't seen as creatures and could attack with power greater than hand size.
    [Theory]
    [InlineData(2, true)]
    [InlineData(6, false)]
    public void Ensnaring_bridge_stops_animated_enchantment_creatures_with_power_above_hand_size(int handSize, bool cantAttack)
    {
        var game = Start();
        foreach (var c in game.State.Player(P0).Hand.ToList())
            game.MoveToZone(c, Zone.Library);
        for (var i = 0; i < handSize; i++)
            Put(game, Cards.Basic("Plains"), P0, Zone.Hand);
        Put(game, Cards.Named("Ensnaring Bridge"), P0, Zone.Battlefield);
        Put(game, Cards.Named("Starfield of Nyx"), P0, Zone.Battlefield);
        var dovescape = Put(game, Cards.Named("Dovescape"), P0, Zone.Battlefield);
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Named("Ghostly Prison"), P0, Zone.Battlefield);

        var traits = Characteristics.Of(game.State, game.State.Object(dovescape));
        Assert.True(traits.IsCreature);
        Assert.Equal(6, traits.Power);
        Assert.Equal(cantAttack, traits.Cant("Attack"));
    }

    sealed class RecordingAgent(Action<ChooseTargets> onTargets) : IDecisionMaker
    {
        readonly PassiveAgent _fallback = new();
        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseTargets pick)
            {
                onTargets(pick);
                return new DecisionResponse(Targets: pick.Candidates.Take(pick.Max).ToImmutableList());
            }
            return _fallback.Decide(state, decision);
        }
    }

    // Batch 1018: Search for Glory ("a snow permanent card, a legendary card, or a saga card") offered snow sorceries as
    // permanent cards and searched each category separately (Forging the Tyrite Sword shares the comma-or shape).
    [Fact]
    public void Search_for_glory_finds_one_card_and_never_offers_a_snow_sorcery()
    {
        List<ImmutableList<TargetRef>> offered = [];
        var game = Start(new RecordingAgent(pick => offered.Add(pick.Candidates)));
        foreach (var c in game.State.Player(P0).Library.ToList())
            game.MoveToZone(c, Zone.Exile);
        var sorcery = Put(game, Cards.Named("Search for Glory"), P0, Zone.Library);
        var snowLand = Put(game, Cards.Named("Snow-Covered Plains"), P0, Zone.Library);
        var legend = Put(game, Cards.Named("Nykthos, Shrine to Nyx"), P0, Zone.Library);
        var spell = Put(game, Cards.Named("Search for Glory"), P0, Zone.Hand);

        var handBefore = game.State.Player(P0).Hand.Count;
        var effect = Cards.Named("Search for Glory").Abilities.OfType<MTGRulesIR.Model.SpellAbility>().First().Effect;
        Interpreter.Execute(effect, new EffectContext(game, P0, spell, new Dictionary<MTGRulesIR.Model.IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)));

        // Exactly one search choice (not three), snow sorcery never offered, and at most one card added to hand.
        Assert.Single(offered);
        Assert.DoesNotContain(TargetRef.Of(sorcery), offered[0]);
        Assert.Contains(TargetRef.Of(snowLand), offered[0]);
        Assert.Contains(TargetRef.Of(legend), offered[0]);
        Assert.Equal(handBefore + 1, game.State.Player(P0).Hand.Count);

        // Sibling: Forging the Tyrite Sword chapter III also lowers as one union of two alternatives.
        var forging = Cards.Named("Forging the Tyrite Sword");
        var search = forging.Abilities.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).OfType<MTGRulesIR.Model.SearchLibrary>().Single();
        Assert.Single(search.Wanted);
    }

    // Batch 1018: Compulsory Rest's granted activated ability showed "sacrifice: GainLife" instead of plain words.
    [Fact]
    public void Compulsory_rest_granted_ability_reads_in_words()
    {
        var game = Start();
        Put(game, Cards.Basic("Plains"), P0, Zone.Battlefield);
        Put(game, Cards.Basic("Plains"), P0, Zone.Battlefield);
        var bear = Put(game, Cards.Named("Grizzly Bears"), P0, Zone.Battlefield);
        var rest = Put(game, Cards.Named("Compulsory Rest"), P0, Zone.Battlefield);
        game.Emit(new Attached(rest, bear));

        var activate = Assert.Single(game.LegalActions(P0).OfType<ActivateAbility>(), a => a.Source == bear);
        Assert.Contains("You gain 2 life", activate.Text);
        Assert.DoesNotContain("GainLife", activate.Text);
    }

    // Batch 1018: Search attacked with a 3/2 white Raffine's Informant into an untapped 2/2 Etched Champion with
    // metalcraft (protection from each color) because CombatPlans didn't account for protection in Kills/Survives.
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Combat_plans_respect_protection_when_attacking_into_etched_champion(bool metalcraft, bool attacks)
    {
        var game = Start();
        foreach (var c in game.State.Player(P0).Hand.ToList())
            game.MoveToZone(c, Zone.Library);
        var informant = Put(game, Cards.Named("Raffine's Informant"), P0, Zone.Battlefield);
        game.Emit(new CountersChanged(informant, "+1/+1", 1));
        game.Emit(new SummoningSicknessCleared(P0));
        Put(game, Cards.Named("Etched Champion"), P1, Zone.Battlefield);
        if (metalcraft)
        {
            Put(game, Cards.Named("Mox Opal"), P1, Zone.Battlefield);
            Put(game, Cards.Named("Ornithopter"), P1, Zone.Battlefield);
        }

        var plans = CombatPlans.Attacks(game.State, P0);
        Assert.Equal(attacks, plans.Any(p => p.Contains(informant)));
    }

    // Sweep backlog (r979): "from a single graveyard" carries ShareAspect("Owner") on non-target selectors too (Night Soil).
    [Fact]
    public void Night_soil_single_graveyard_cost_has_same_owner_predicate()
    {
        var soil = Cards.Named("Night Soil");
        var exile = soil.Abilities.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).OfType<MTGRulesIR.Model.Exile>().Single();
        var selector = Assert.IsType<MTGRulesIR.Model.ObjectSelector>(exile.Objects);
        Assert.Contains(selector.Filter.With, p => p is MTGRulesIR.Model.ShareAspect { Aspect: "Owner" });
    }
}
