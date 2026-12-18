namespace MTGEngine.Tests;

public sealed class EngineRoundNineHundredEightyTwoTests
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
    public void Play_with_Fire_scries_1_when_damaging_a_player_but_not_a_creature()
    {
        var scried = false;
        var agent = new ScriptedAgent()
            .Then((_, d) => d is ChooseTargets t ? DecisionResponse.Of([TargetRef.Of(P1)]) : null)
            .Then((_, d) =>
            {
                if (d is ChooseTargets t && t.Prompt.StartsWith("Scry:"))
                {
                    scried = true;
                    return DecisionResponse.Of(Array.Empty<TargetRef>());
                }
                return null;
            });
        var game = Start(agent);
        var play = Put(game, Cards.Named("Play with Fire"), P0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Red, 1));
        game.Take(Assert.Single(game.LegalActions(P0).OfType<CastSpell>(), a => a.Card == play), P0);
        game.ResolveStack();
        Assert.Equal(18, game.State.Player(P1).Life);
        Assert.True(scried, "Play with Fire should prompt to scry 1 when dealing damage to a player");

        // Negative case: damaging a creature does not scry.
        var scriedOnCreature = false;
        var bearId = default(ObjectId);
        var agent2 = new ScriptedAgent()
            .Then((_, d) => d is ChooseTargets ? DecisionResponse.Of([TargetRef.Of(bearId)]) : null)
            .Then((_, d) =>
            {
                if (d is ChooseTargets t && t.Prompt.StartsWith("Scry:"))
                    scriedOnCreature = true;
                return DecisionResponse.Of(Array.Empty<TargetRef>());
            });
        var game2 = Start(agent2);
        bearId = Put(game2, Cards.Vanilla("Bear", "{1}{G}", 2, 2), P1, Zone.Battlefield);
        var play2 = Put(game2, Cards.Named("Play with Fire"), P0, Zone.Hand);
        game2.Emit(new ManaAdded(P0, Color.Red, 1));
        game2.Take(Assert.Single(game2.LegalActions(P0).OfType<CastSpell>(), a => a.Card == play2), P0);
        game2.ResolveStack();
        Assert.False(scriedOnCreature);
    }

    [Fact]
    public void Utopia_Sprawl_chooses_and_records_color_before_entering_the_battlefield()
    {
        var game = Start();
        Put(game, Cards.Basic("Forest"), P0, Zone.Battlefield);
        var sprawl = Put(game, Cards.Named("Utopia Sprawl"), P0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Green, 1));
        game.Take(Assert.Single(game.LegalActions(P0).OfType<CastSpell>(), a => a.Card == sprawl), P0);
        game.ResolveStack();

        var log = game.Log.ToList();
        var chosen = log.FindIndex(e => e is ChoiceRecorded c && c.Object == sprawl && c.Kind == "Color");
        var entered = log.FindIndex(e => e is ZoneMoved m && m.Object == sprawl && m.To == Zone.Battlefield);
        Assert.True(chosen >= 0 && chosen < entered, "Color choice must precede ZoneMoved to Battlefield");
        Assert.NotNull(game.State.Object(sprawl).Chosen("Color"));
    }

    [Fact]
    public void Start_your_engines_speed_increase_uses_the_stack_on_opponent_life_loss()
    {
        var game = Start();
        game.Emit(new TurnBegan(1, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        Put(game, Cards.Named("Burnout Bashtronaut"), P0, Zone.Battlefield);
        game.CheckStateAndTriggers();
        Assert.Equal(1, game.State.Player(P0).Speed);

        // Opponent loses life: speed does NOT jump immediately; it queues a triggered ability on the stack.
        game.Emit(new LifeChanged(P1, -2, "test"));
        Assert.Equal(1, game.State.Player(P0).Speed);
        game.CheckStateAndTriggers();
        Assert.Contains(game.State.Stack, s => s.Kind == StackKind.Triggered && s.Description.Contains("speed", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(1, game.State.Player(P0).Speed);

        // Resolving the trigger increases speed to 2.
        game.ResolveStack();
        Assert.Equal(2, game.State.Player(P0).Speed);

        // Second life loss on the same turn does not trigger again (once each turn).
        game.Emit(new LifeChanged(P1, -2, "test"));
        game.CheckStateAndTriggers();
        Assert.Empty(game.State.Stack);
        Assert.Equal(2, game.State.Player(P0).Speed);
    }

    [Fact]
    public void Draconic_Destiny_granted_ability_has_readable_cost_and_pump_text()
    {
        var game = Start();
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), P0, Zone.Battlefield);
        var destiny = Put(game, Cards.Named("Draconic Destiny"), P0, Zone.Hand);
        game.MoveToZone(destiny, Zone.Battlefield, P0, attachTo: bear);
        game.Emit(new ManaAdded(P0, Color.Red, 1));

        var act = Assert.Single(game.LegalActions(P0).OfType<ActivateAbility>(), a => a.Source == bear);
        Assert.Contains("{1}", act.Text);
        Assert.Contains("+1/+0", act.Text);
        Assert.DoesNotContain("Pump", act.Text);
    }

    [Fact]
    public void Torment_of_Scarabs_cost_choice_has_readable_labels_and_bot_avoids_sacrificing_only_creature()
    {
        ChooseOne seen = null;
        var agent = new DelegateAgent((s, d) => d switch
        {
            YesNo => new DecisionResponse(Yes: true),
            ChooseOne c => KeepSeen(c),
            ChooseTargets t => DecisionResponse.Of(t.Candidates.Take(t.Min)),
            _ => new PassiveAgent().Decide(s, d),
        });
        DecisionResponse KeepSeen(ChooseOne c)
        {
            seen = c;
            var idx = c.Options.ToList().FindIndex(o => o.StartsWith("Discard", StringComparison.OrdinalIgnoreCase));
            return DecisionResponse.Choose(idx >= 0 ? idx : 0);
        }
        var game = Start(agent);
        for (var i = 0; i < 6; i++)
            Put(game, Cards.Basic("Mountain"), P0, Zone.Battlefield);
        Put(game, Cards.Basic("Mountain"), P0, Zone.Hand);
        var creature = Put(game, Cards.Vanilla("Challenger", "{1}{R}", 2, 2), P0, Zone.Battlefield);
        var torment = Put(game, Cards.Named("Torment of Scarabs"), P1, Zone.Hand);
        game.MoveToZone(torment, Zone.Battlefield, P1, attachToPlayer: P0);

        game.Emit(new TurnBegan(2, P0));
        game.Emit(new StepBegan(Step.Upkeep, P0));
        game.CheckStateAndTriggers();
        game.ResolveStack();

        Assert.NotNull(seen);
        Assert.DoesNotContain("ActionCost", seen.Options);
        Assert.Contains(seen.Options, o => o.Contains("Sacrifice", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(seen.Options, o => o.Contains("Discard", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(Zone.Battlefield, game.State.Object(creature).Zone);

        // HeuristicAgent chooses Discard over Sacrifice when holding a spare land / only 1 creature.
        var bot = new MTGEngine.Agents.Heuristics.HeuristicAgent(0);
        var botPick = seen.Options[bot.Decide(game.State, seen).Index];
        Assert.StartsWith("Discard", botPick, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Bot_does_not_cast_spell_into_Chalice_of_the_Void_with_matching_counters()
    {
        var game = Start();
        var chalice = Put(game, Cards.Named("Chalice of the Void"), P1, Zone.Battlefield);
        game.Emit(new CountersChanged(chalice, "charge", 1));
        var swiftspear = Put(game, Cards.Named("Monastery Swiftspear"), P0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Red, 1));

        var cast = Assert.Single(game.LegalActions(P0).OfType<CastSpell>(), c => c.Card == swiftspear);
        Assert.True(MTGEngine.Agents.Heuristics.Restraint.CounteredOnCast(game.State, P0, cast));

        // Negative case: with 2 charge counters on Chalice, a 1-MV spell is not countered on cast.
        game.Emit(new CountersChanged(chalice, "charge", 1));
        Assert.False(MTGEngine.Agents.Heuristics.Restraint.CounteredOnCast(game.State, P0, cast));
    }

    [Fact]
    public void Bot_holds_Adventure_instant_pump_Boulder_Rush_in_Main1()
    {
        var game = Start();
        Put(game, Cards.Basic("Mountain"), P0, Zone.Battlefield);
        Put(game, Cards.Vanilla("Spitter", "{R}", 1, 1), P0, Zone.Battlefield);
        var rimrock = Put(game, Cards.Named("Rimrock Knight // Boulder Rush"), P0, Zone.Hand);
        game.Emit(new PriorityGiven(P0));

        var options = game.LegalActions(P0);
        Assert.Contains(options.OfType<CastSpell>(), c => c.Card == rimrock && c.Alternative == Game.BackFaceCast);
        var search = new MTGEngine.Agents.Search.SearchAgent(new PassiveAgent(), new MTGEngine.Agents.Search.SearchOptions(HoldTricks: true));
        var candidates = search.Candidates(game.State, options).Select(i => options[i]).ToList();
        Assert.DoesNotContain(candidates.OfType<CastSpell>(), c => c.Card == rimrock && c.Alternative == Game.BackFaceCast);
    }

    [Fact]
    public void AtPlaneswalkers_sends_attackers_at_planeswalkers_to_kill_or_chip_loyalty()
    {
        var game = Start();
        var rhonas = Put(game, Cards.Named("Rhonas the Indomitable"), P0, Zone.Battlefield);
        var human = Put(game, Cards.Vanilla("Human", "{W}", 1, 1), P0, Zone.Battlefield);
        var garruk = Put(game, Cards.Named("Garruk Wildspeaker"), P1, Zone.Battlefield);
        game.Emit(new CountersChanged(garruk, "loyalty", 4));
        var legal = new[]
        {
            (rhonas, TargetRef.Of(P1)), (rhonas, TargetRef.Of(garruk)),
            (human, TargetRef.Of(P1)), (human, TargetRef.Of(garruk)),
        }.ToImmutableList();
        var prompt = new ChooseAttackers(P0, [rhonas, human], [TargetRef.Of(P1), TargetRef.Of(garruk)], LegalAttacks: legal);

        // Rhonas (5/5) kills Garruk (4 loyalty).
        var kill = MTGEngine.Agents.Heuristics.HeuristicAgent.AtPlaneswalkers(game.State, prompt, [rhonas]);
        Assert.Contains((rhonas, TargetRef.Of(garruk)), kill.Attacks);

        // Even a lone 1/1 Human chips Garruk's loyalty when opponent is at 20 life (> 10).
        var chip = MTGEngine.Agents.Heuristics.HeuristicAgent.AtPlaneswalkers(game.State, prompt, [human]);
        Assert.Contains((human, TargetRef.Of(garruk)), chip.Attacks);
    }

    sealed class DelegateAgent(Func<GameState, Decision, DecisionResponse> fn) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => fn(state, decision);
    }
}
