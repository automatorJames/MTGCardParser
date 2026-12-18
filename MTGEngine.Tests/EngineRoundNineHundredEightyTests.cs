namespace MTGEngine.Tests;

public sealed class EngineRoundNineHundredEightyTests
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

    [Fact]
    public void Unrevealed_outside_card_is_not_offered_to_an_opponent_naming_a_card()
    {
        var game = Start();
        var hidden = Put(game, Cards.Named("Preordain"), P1, Zone.Outside);
        var ctx = EffectContext.Snapshot(game.State, P0, null);
        Assert.DoesNotContain("Preordain", Choices.Options("NonlandCardName", P0, ctx, null));
        game.MoveToZone(hidden, Zone.Hand);
        ctx = EffectContext.Snapshot(game.State, P0, null);
        Assert.DoesNotContain("Preordain", Choices.Options("NonlandCardName", P0, ctx, null));
        game.Emit(new Revealed([hidden]));
        ctx = EffectContext.Snapshot(game.State, P0, null);
        Assert.Contains("Preordain", Choices.Options("NonlandCardName", P0, ctx, null));
    }

    [Fact]
    public void Revoker_records_its_name_before_entering()
    {
        var game = Start();
        Put(game, Cards.Named("Preordain"), P1, Zone.Graveyard);
        var revoker = Put(game, Cards.Named("Phyrexian Revoker"), P0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Green, 2));
        game.Take(Assert.Single(game.LegalActions(P0).OfType<CastSpell>(), a => a.Card == revoker), P0);
        game.ResolveStack();
        var log = game.Log.ToList();
        var named = log.FindIndex(e => e is ChoiceRecorded c && c.Object == revoker && c.Kind == "CardName");
        var entered = log.FindIndex(e => e is ZoneMoved m && m.Object == revoker && m.To == Zone.Battlefield);
        Assert.True(named >= 0 && named < entered);
        Assert.Equal("Preordain", game.State.Object(revoker).Chosen("CardName"));
    }

    [Fact]
    public void Boseiju_targets_opposing_artifacts_enchantments_and_nonbasic_lands()
    {
        ChooseTargets prompt = null;
        var agent = new ScriptedAgent().Then((_, d) =>
        {
            if (d is not ChooseTargets targets) return null;
            prompt = targets;
            return DecisionResponse.Of(targets.Candidates.Take(1));
        });
        var game = Start(agent);
        var boseiju = Put(game, Cards.Named("Boseiju, Who Endures"), P0, Zone.Hand);
        var artifact = Put(game, Cards.Named("Phyrexian Revoker"), P1, Zone.Battlefield);
        var enchantment = Put(game, Cards.Named("Dead Weight"), P1, Zone.Battlefield);
        var nonbasic = Put(game, Cards.Named("Bazaar of Baghdad"), P1, Zone.Battlefield);
        var basic = Put(game, Cards.Basic("Forest"), P1, Zone.Battlefield);
        var friendly = Put(game, Cards.Named("Tangle Wire"), P0, Zone.Battlefield);
        game.Emit(new ManaAdded(P0, Color.Green, 2));
        game.Take(Assert.Single(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == boseiju), P0);
        Assert.NotNull(prompt);
        Assert.Equal(new[] { artifact, enchantment, nonbasic }.ToHashSet(), prompt.Candidates.Select(x => x.Object.Value).ToHashSet());
        Assert.DoesNotContain(TargetRef.Of(basic), prompt.Candidates);
        Assert.DoesNotContain(TargetRef.Of(friendly), prompt.Candidates);
    }

    [Fact]
    public void Bazaar_dredge_hand_is_kept_and_activated_before_drawing()
    {
        var game = Start();
        Put(game, Cards.Named("Bazaar of Baghdad"), P0, Zone.Hand);
        var imp = Put(game, Cards.Named("Stinkweed Imp"), P0, Zone.Hand);
        var prior = new MTGEngine.Agents.Heuristics.HeuristicAgent(0);
        var powder = new YesNo(P0, "Exile your hand with Serum Powder, then draw that many cards?");
        Assert.False(prior.Decide(game.State, powder).Yes);
        var bazaar = Put(game, Cards.Named("Bazaar of Baghdad"), P0, Zone.Battlefield);
        game.Emit(new StepBegan(Step.Upkeep, P0));
        var actions = new ChooseAction(P0, game.LegalActions(P0));
        var search = new MTGEngine.Agents.Search.SearchAgent(new PassiveAgent());
        Assert.Equal(bazaar, Assert.IsType<ActivateAbility>(actions.Options[search.Decide(game, actions).Index]).Source);
        game.MoveToZone(imp, Zone.Exile);
        Assert.True(prior.Decide(game.State, powder).Yes);
    }

    [Fact]
    public void Bot_points_Nemesis_damage_at_the_opponent_if_it_will_not_kill_a_blocker()
    {
        var game = Start();
        var nemesisCard = Cards.Named("Screaming Nemesis");
        var nemesis = Put(game, nemesisCard, P0, Zone.Battlefield);
        var wall = Put(game, Cards.Vanilla("Wall", "{2}{W}", 0, 6), P1, Zone.Battlefield);
        var aim = MTGRulesIR.Lowering.NodeWalker.Nodes(nemesisCard.Abilities.OfType<TriggeredAbility>().Single())
            .OfType<DealDamage>().Single().Portions.Single().To;
        var targets = new ChooseTargets(P0, "Choose a target", [TargetRef.Of(wall), TargetRef.Of(P1)], 1, 1, nemesis, aim)
            { TriggerAmount = 1 };
        var agent = new MTGEngine.Agents.Heuristics.HeuristicAgent(0);
        Assert.Equal(TargetRef.Of(P1), Assert.Single(agent.Decide(game.State, targets).Targets));
        Assert.Equal(TargetRef.Of(wall), Assert.Single(agent.Decide(game.State, targets with { TriggerAmount = 6 }).Targets));
    }

    [Fact]
    public void Bot_aims_Reckless_Rage_at_its_own_Nemesis_when_it_survives()
    {
        var game = Start();
        var spellCard = Cards.Named("Reckless Rage");
        var spell = Put(game, spellCard, P0, Zone.Hand);
        var nemesis = Put(game, Cards.Named("Screaming Nemesis"), P0, Zone.Battlefield);
        var goblin = Put(game, Cards.Vanilla("Goblin", "{R}", 1, 1), P0, Zone.Battlefield);
        var aim = Assert.IsType<DealDamage>(spellCard.Abilities.OfType<SpellAbility>().Single().Effect).Portions[1].To;
        var targets = new ChooseTargets(P0, "Choose a target", [TargetRef.Of(goblin), TargetRef.Of(nemesis)], 1, 1, spell, aim);
        var agent = new MTGEngine.Agents.Heuristics.HeuristicAgent(0);
        Assert.Equal(TargetRef.Of(nemesis), Assert.Single(agent.Decide(game.State, targets).Targets));
        game.Emit(new DamageDealt(null, TargetRef.Of(nemesis), 2, false));
        Assert.Equal(TargetRef.Of(goblin), Assert.Single(agent.Decide(game.State, targets).Targets));
    }

    [Fact]
    public void Bot_resolves_Tangle_Wire_fading_before_the_tap_trigger()
    {
        var agent = new MTGEngine.Agents.Heuristics.HeuristicAgent(0);
        var game = Start(agent);
        var wire = Put(game, Cards.Named("Tangle Wire"), P0, Zone.Battlefield);
        for (int i = 0; i < 4; i++) Put(game, Cards.Basic("Forest"), P0, Zone.Battlefield);
        game.Emit(new StepBegan(Step.Upkeep, P0));
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
        Assert.Equal(3, game.State.Object(wire).CountersOf("fade"));
        Assert.Equal(3, game.State.Battlefield.Count(x => x.Tapped));
    }

    [Fact]
    public void Lions_Eye_Diamond_requires_priority_and_discards_Preordain_when_activated()
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Forest"), 30));
        var game = GameExtensions.Started(deck, deck, new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        var diamond = Put(game, Cards.Named("Lion's Eye Diamond"), P0, Zone.Battlefield);
        var spell = Put(game, Cards.Named("Preordain"), P0, Zone.Hand);
        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), action => action.Card == spell);
        Assert.False(ManaPayment.CanPay(game.State, P0, ManaCost.Parse("{U}")));
        game.Take(Assert.Single(game.LegalActions(P0).OfType<ActivateAbility>(), action => action.Source == diamond), P0);
        game.ResolveStack();
        Assert.Equal(3, game.State.Player(P0).Pool.Total);
        Assert.Equal(Zone.Graveyard, game.State.Object(spell).Zone);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, false)]
    public void Beastie_Beatdown_buffs_only_its_own_target_and_deals_damage_one_way(bool delirium, bool removeSource)
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Forest"), 30));
        var game = GameExtensions.Started(deck, deck, new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        var source = Put(game, Cards.Named("Greasefang, Okiba Boss"), P0, Zone.Battlefield);
        var victim = Put(game, Cards.Named("Quicksmith Rebel"), P1, Zone.Battlefield);
        if (delirium)
            foreach (var card in new[] { Cards.Basic("Forest"), Cards.Named("Lightning Bolt"), Cards.Named("Dead Weight"), Cards.Named("Prosperous Innkeeper") })
                Put(game, card, P0, Zone.Graveyard);
        var spell = Put(game, Cards.Named("Beastie Beatdown"), P0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Red, 1));
        game.Emit(new ManaAdded(P0, Color.Green, 1));
        game.Take(Assert.Single(game.LegalActions(P0).OfType<CastSpell>(), a => a.Card == spell), P0);
        if (removeSource)
            game.MoveToZone(source, Zone.Exile);
        game.ResolveStack();

        Assert.Equal(0, game.State.Object(victim).CounterMap.GetValueOrDefault("+1/+1"));
        if (removeSource)
        {
            Assert.Empty(game.Log.OfType<DamageDealt>());
            Assert.Equal(Zone.Battlefield, game.State.Object(victim).Zone);
        }
        else
        {
            Assert.Equal(delirium ? 2 : 0, game.State.Object(source).CounterMap.GetValueOrDefault("+1/+1"));
            var damage = Assert.Single(game.Log.OfType<DamageDealt>());
            Assert.Equal(source, damage.Source);
            Assert.Equal(TargetRef.Of(victim), damage.Target);
            Assert.Equal(delirium ? 6 : 4, damage.Amount);
        }
    }
}
