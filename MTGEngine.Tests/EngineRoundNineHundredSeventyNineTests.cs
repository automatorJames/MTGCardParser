namespace MTGEngine.Tests;

/// <summary>Engine round nine hundred and seventy-nine, from playtest batches 977 and 978.</summary>
public sealed class EngineRoundNineHundredSeventyNineTests
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        return id;
    }

    static Game Started(IDecisionMaker agent = null)
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Mountain"), 30));
        var game = GameExtensions.Started(deck, deck, agent ?? new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Exploring_a_land_puts_it_in_hand_without_drawing(bool named)
    {
        var game = Started();
        var scout = Put(game, Cards.Named("Prosperous Innkeeper"), P0);
        var top = game.State.Player(P0).Library[0];
        Interpreter.Execute(new KeywordAction([new KeywordInstance("Explore")], Objects: named ? new Self() : null),
            new EffectContext(game, P0, scout, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)));
        Assert.Contains(top, game.State.Player(P0).Hand);
        Assert.DoesNotContain(game.Log.OfType<Drew>(), d => d.Card == top);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Phoenix_returns_only_for_damage_to_an_opponent(bool opponent)
    {
        var game = Started();
        var phoenix = Put(game, Cards.Named("Chandra's Phoenix"), P0, Zone.Graveyard);
        var bolt = Put(game, Cards.Named("Lightning Bolt"), P0, Zone.Stack);
        game.Emit(new DamageDealt(bolt, TargetRef.Of(opponent ? P1 : P0), 3, false));
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0)
            game.ResolveStack();
        Assert.Equal(opponent ? Zone.Hand : Zone.Graveyard, game.State.Object(phoenix).Zone);
    }

    [Theory]
    [InlineData("Forked Bolt", 2)]
    [InlineData("Arc Trail", 1)]
    public void Damage_needs_a_first_target_and_any_other_target_excludes_that_player(string name, int max)
    {
        var prompts = new List<ChooseTargets>();
        DecisionResponse Pick(GameState state, Decision decision)
        {
            if (decision is not ChooseTargets targets)
                return null;
            prompts.Add(targets);
            return DecisionResponse.Of([TargetRef.Of(P1)]);
        }
        var game = Started(new ScriptedAgent().Then(Pick).Then(Pick));
        var spell = Put(game, Cards.Named(name), P0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Red, 2));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        Assert.Equal(1, prompts[0].Min);
        Assert.Equal(max, prompts[0].Max);
        Assert.Contains(TargetRef.Of(P1), prompts[0].Candidates);
        if (name == "Arc Trail")
        {
            Assert.DoesNotContain(TargetRef.Of(P1), prompts[1].Candidates);
            Assert.Contains(TargetRef.Of(P0), prompts[1].Candidates);
        }
    }

    [Fact]
    public void Cauldron_needs_four_targets_in_one_graveyard()
    {
        var game = Started();
        var pot = Put(game, Cards.Named("Pestilent Cauldron // Restorative Burst"), P0);
        game.Emit(new ManaAdded(P0, Color.Red, 4));
        void Two(PlayerId who)
        {
            for (int i = 0; i < 2; i++)
                Put(game, Cards.Basic("Forest"), who, Zone.Graveyard);
        }
        Two(P0);
        Two(P1);
        IEnumerable<ActivateAbility> Exile() => game.LegalActions(P0).OfType<ActivateAbility>().Where(a => a.Source == pot && a.Text.Contains("{4}"));
        Assert.Empty(Exile());
        Two(P1);
        game.Take(Assert.Single(Exile()), P0);
        game.ResolveStack();
        Assert.Equal(2, game.State.Player(P0).Graveyard.Count);
        Assert.Empty(game.State.Player(P1).Graveyard);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Menace_takes_two_blockers_or_none(int available)
    {
        var game = Started();
        var brawler = Put(game, Cards.Named("Sweatworks Brawler"), P1);
        for (var i = 0; i < available; i++)
            Put(game, Cards.Named("Prosperous Innkeeper"), P0);
        game.Emit(new LifeChanged(P0, -19, "test"));
        game.Emit(new AttackersDeclared(P1, [brawler]));
        var blocks = MTGEngine.Agents.Search.CombatPlans.Sensible(game.State, P0);
        Assert.Equal(available == 1 ? 0 : 2, blocks.Count);
    }

    [Fact]
    public void Extra_attackers_do_not_feed_Innkeeper_to_Greasefang()
    {
        var game = Started();
        var innkeeper = Put(game, Cards.Named("Prosperous Innkeeper"), P0);
        var agent = new MTGEngine.Agents.Heuristics.HeuristicAgent(1, extraAttackerChance: 1);
        var attack = new ChooseAttackers(P0, [innkeeper], [TargetRef.Of(P1)]);
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Contains(innkeeper, agent.Decide(game.State, attack).Objects);
        Put(game, Cards.Named("Greasefang, Okiba Boss"), P1);
        Assert.DoesNotContain(innkeeper, agent.Decide(game.State, attack).Objects);
    }

    [Fact]
    public void Dead_Weight_waits_for_an_enemy_creature()
    {
        var game = Started();
        var cast = new CastSpell(Put(game, Cards.Named("Dead Weight"), P0, Zone.Hand));
        Put(game, Cards.Named("Prosperous Innkeeper"), P0);
        Assert.True(MTGEngine.Agents.Heuristics.Restraint.HelpsOnlyThem(game.State, P0, cast));
        Put(game, Cards.Named("Greasefang, Okiba Boss"), P1);
        Assert.False(MTGEngine.Agents.Heuristics.Restraint.HelpsOnlyThem(game.State, P0, cast));
    }

    [Fact]
    public void Quicksmith_Rebel_names_the_tap_ability_it_grants()
    {
        var game = Started();
        var pot = Put(game, Cards.Named("Pestilent Cauldron // Restorative Burst"), P0);
        Assert.DoesNotContain(game.LegalActions(P0).OfType<ActivateAbility>(), a => a.Text == "{T}: This artifact deals 2 damage to any target");
        Put(game, Cards.Named("Quicksmith Rebel"), P0);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Contains(game.LegalActions(P0).OfType<ActivateAbility>(), a => a.Source == pot && a.Text == "{T}: This artifact deals 2 damage to any target");
    }

    [Theory]
    [InlineData("AnyNumber", 1)]
    [InlineData("All", 2)]
    public void Bandar_can_move_just_one_counter(string kind, int expected)
    {
        var game = Started(new ScriptedAgent().Then((_, d) => d is ChooseNumber ? new DecisionResponse(Number: 1) : null));
        var from = Put(game, Cards.Named("Prosperous Innkeeper"), P0);
        var to = Put(game, Cards.Named("Quicksmith Rebel"), P0);
        game.Emit(new CountersChanged(from, "+1/+1", 2));
        var target = new ObjectSelector(Quantifier.Target, null);
        Interpreter.Execute(new MoveCounters(new CounterSpec("+1/+1", new Special(kind)), new Self(), target),
            new EffectContext(game, P0, from, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance) { [target] = [TargetRef.Of(to)] }));
        Assert.Equal(expected, game.State.Object(to).CounterMap["+1/+1"]);
        Assert.Equal(2 - expected, game.State.Object(from).CounterMap.GetValueOrDefault("+1/+1"));
    }

    [Fact]
    public void Token_names_follow_printed_subtype_order_unless_explicitly_named()
    {
        var spawn = new TokenSpec(Types: ["Creature"], Subtypes: ["Eldrazi", "Spawn"]);
        Assert.Equal("Eldrazi Spawn", CardDefinition.FromToken(spawn).Name);
        Assert.Equal("Spawn Eldrazi", CardDefinition.FromToken(spawn with { Subtypes = ["Spawn", "Eldrazi"] }).Name);
        Assert.Equal("Bob", CardDefinition.FromToken(spawn with { Name = "bob" }).Name);
    }

    [Fact]
    public void Glowspore_Shaman_asks_about_the_land_without_the_mill_reminder()
    {
        const string offer = "you may put a land card from your graveyard on top of your library";
        Assert.Equal(offer, Interpreter.MaySentence("when this creature enters, mill three cards. " + offer +
            ". (to mill a card, put the top card of your library into your graveyard.)"));
        Assert.Equal(offer + ". If you do, draw a card", Interpreter.MaySentence("Mill three cards. " + offer + ". If you do, draw a card."));
    }
}
