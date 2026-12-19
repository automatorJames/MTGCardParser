namespace MTGEngine.Tests;

public sealed class EngineRoundNineHundredEightyOneTests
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
    public void Shrine_of_the_Forsaken_Gods_only_adds_two_colorless_with_seven_lands()
    {
        var game = Start();
        var shrine = Put(game, Cards.Named("Shrine of the Forsaken Gods"), P0, Zone.Battlefield);
        for (var i = 0; i < 2; i++)
            Put(game, Cards.Basic("Forest"), P0, Zone.Battlefield);
        var archive = Put(game, Cards.Named("Hedron Archive"), P0, Zone.Hand);

        // With 3 lands total, Shrine can only add {C}, so Hedron Archive ({4}) is not castable.
        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), a => a.Card == archive);

        // With 7 lands total, Shrine can add {C}{C} toward the colorless spell.
        for (var i = 0; i < 4; i++)
            Put(game, Cards.Basic("Forest"), P0, Zone.Battlefield);
        Assert.Contains(game.LegalActions(P0).OfType<CastSpell>(), a => a.Card == archive);
        Assert.Equal(2, ManaPayment.Sources(game.State, P0, purpose: new ManaPayment.Purpose(Spell: game.State.Object(archive))).Single(s => s.Id == shrine).Amount);
    }

    [Fact]
    public void Clockwork_Servant_adamant_requires_three_mana_of_the_same_color()
    {
        var game = Start();
        var servant1 = Put(game, Cards.Named("Clockwork Servant"), P0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Blue, 2));
        game.Emit(new ManaAdded(P0, Color.Black, 1));
        var handBefore = game.State.Player(P0).Hand.Count - 1;
        game.Take(Assert.Single(game.LegalActions(P0).OfType<CastSpell>(), a => a.Card == servant1), P0);
        game.ResolveStack();
        // {U}{U}{B} is not three mana of the same color: no card drawn.
        Assert.Equal(handBefore, game.State.Player(P0).Hand.Count);

        var servant2 = Put(game, Cards.Named("Clockwork Servant"), P0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Blue, 3));
        handBefore = game.State.Player(P0).Hand.Count - 1;
        game.Take(Assert.Single(game.LegalActions(P0).OfType<CastSpell>(), a => a.Card == servant2), P0);
        game.ResolveStack();
        // {U}{U}{U} is three mana of the same color: draws a card.
        Assert.Equal(handBefore + 1, game.State.Player(P0).Hand.Count);
    }

    [Fact]
    public void Brutal_Cathar_entering_at_night_enters_back_face_up_without_transforming()
    {
        var game = Start();
        game.SetDayNight("Night");
        var cathar = Put(game, Cards.Named("Brutal Cathar // Moonrage Brute"), P0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.White, 3));
        var before = game.Log.Count;
        game.Take(Assert.Single(game.LegalActions(P0).OfType<CastSpell>(), a => a.Card == cathar), P0);
        game.ResolveStack();

        var entered = game.State.Object(cathar);
        Assert.True(entered.Transformed);
        Assert.Equal("Moonrage Brute", entered.Card.Name);
        Assert.DoesNotContain(game.Log.Skip(before), e => e is Transformed t && t.Object == cathar);
    }

    [Fact]
    public void Day_night_change_and_transforms_happen_in_untap_step_not_cleanup()
    {
        var game = Start();
        game.Emit(new TurnBegan(1, P0));
        game.SetDayNight("Day");
        var cathar = Put(game, Cards.Named("Brutal Cathar // Moonrage Brute"), P0, Zone.Battlefield);
        // Simulate end of turn 1 with 0 spells cast, then start turn 2.
        game.Emit(new StepBegan(Step.Cleanup, P0));
        var before = game.Log.Count;
        game.PlayTurn(P1);

        var events = game.Log.Skip(before).ToList();
        var untapIndex = events.FindIndex(e => e is StepBegan { Step: Step.Untap });
        var nightIndex = events.FindIndex(e => e is DayNightChanged { State: "Night" });
        var transformIndex = events.FindIndex(e => e is Transformed t && t.Object == cathar);
        Assert.True(untapIndex >= 0);
        Assert.True(nightIndex > untapIndex, "DayNightChanged should be emitted after StepBegan(Untap)");
        Assert.True(transformIndex > untapIndex, "Transformed should be emitted after StepBegan(Untap)");
    }

    [Fact]
    public void Scry_2_lets_player_order_two_cards_kept_on_top()
    {
        var choices = new List<ChooseOne>();
        var agent = new ScriptedAgent()
            .Then((_, d) => d is ChooseTargets targets && targets.Prompt.StartsWith("Scry:") ? DecisionResponse.Of(Array.Empty<TargetRef>()) : null)
            .Then((_, d) =>
            {
                if (d is ChooseOne one)
                {
                    choices.Add(one);
                    // Pick index 1 (the second card) to go on top of the library.
                    return DecisionResponse.Choose(1);
                }
                return null;
            });
        var game = Start(agent);
        var topBefore = game.State.Player(P0).Library.Take(2).ToList();
        var (kept, away) = KeywordActions.Scry(game, P0, 2, toGraveyard: false);

        Assert.Empty(away);
        Assert.Single(choices);
        Assert.Equal([topBefore[1], topBefore[0]], kept);
        Assert.Equal([topBefore[1], topBefore[0]], game.State.Player(P0).Library.Take(2).ToList());
    }

    [Fact]
    public void Wishful_Merfolk_becomes_a_Human_and_loses_Merfolk_type()
    {
        var game = Start();
        var merfolk = Put(game, Cards.Named("Wishful Merfolk"), P0, Zone.Battlefield);
        Assert.Contains("Merfolk", Characteristics.Of(game.State, game.State.Object(merfolk)).Subtypes);
        Assert.DoesNotContain("Human", Characteristics.Of(game.State, game.State.Object(merfolk)).Subtypes);

        game.Emit(new ManaAdded(P0, Color.Blue, 2));
        game.Take(Assert.Single(game.LegalActions(P0).OfType<ActivateAbility>(), a => a.Source == merfolk), P0);
        game.ResolveStack();

        var traits = Characteristics.Of(game.State, game.State.Object(merfolk));
        Assert.Contains("Human", traits.Subtypes);
        Assert.DoesNotContain("Merfolk", traits.Subtypes);
        Assert.False(traits.HasKeyword("Defender"));
    }

    [Fact]
    public void Mausoleum_Wanderer_pre_blink_trigger_does_not_buff_returned_object()
    {
        var agent = new ScriptedAgent().Then((_, d) => d is ChooseTargets t ? DecisionResponse.Of(t.Candidates.Take(1)) : null);
        var game = Start(agent);
        var wanderer = Put(game, Cards.Named("Mausoleum Wanderer"), P0, Zone.Battlefield);
        var flux = Put(game, Cards.Named("Essence Flux"), P0, Zone.Hand);
        // Trigger Wanderer (+1/+1 until end of turn) by putting another Spirit onto the battlefield.
        Put(game, Cards.Named("Mausoleum Wanderer"), P0, Zone.Battlefield);
        game.CheckStateAndTriggers();
        Assert.Contains(game.State.Stack, s => s.Source == wanderer);

        // Blink the first Wanderer with Essence Flux before its trigger resolves.
        game.Emit(new ManaAdded(P0, Color.Blue, 1));
        game.Take(Assert.Single(game.LegalActions(P0).OfType<CastSpell>(), a => a.Card == flux), P0);
        game.ResolveStack();

        // Returned Wanderer is a new object with one +1/+1 counter from Essence Flux (2/2), NOT 3/3.
        var traits = Characteristics.Of(game.State, game.State.Object(wanderer));
        Assert.Equal(2, traits.Power);
        Assert.Equal(2, traits.Toughness);
    }

    [Fact]
    public void Spell_Queller_exiling_a_spell_marks_its_stack_removal_as_removed_not_fizzled()
    {
        var game = Start();
        var spell = Put(game, Cards.Named("Essence Flux"), P1, Zone.Hand);
        var creature = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), P1, Zone.Battlefield);
        game.Emit(new ManaAdded(P1, Color.Blue, 1));
        var cast = Assert.Single(game.LegalActions(P1).OfType<CastSpell>(), a => a.Card == spell);
        game.Take(cast, P1);
        Assert.Single(game.State.Stack);

        var before = game.Log.Count;
        game.MoveToZone(spell, Zone.Exile);
        var fizzled = Assert.Single(game.Log.Skip(before).OfType<Fizzled>());
        Assert.True(fizzled.Removed);
    }

    [Fact]
    public void Bot_holds_Daze_when_opponent_has_open_mana_to_pay_one()
    {
        var game = Start();
        game.Emit(new TurnBegan(1, P1));
        game.Emit(new StepBegan(Step.Main1, P1));
        var swamp = Put(game, Cards.Basic("Swamp"), P1, Zone.Battlefield);
        var island = Put(game, Cards.Basic("Island"), P0, Zone.Battlefield);
        var daze = Put(game, Cards.Named("Daze"), P0, Zone.Hand);
        var spell = Put(game, Cards.Vanilla("Bear", "{1}{B}", 2, 2), P1, Zone.Hand);
        game.Emit(new ManaAdded(P1, Color.Black, 2));
        game.Take(Assert.Single(game.LegalActions(P1).OfType<CastSpell>(), a => a.Card == spell), P1);

        var dazeAction = Assert.Single(game.LegalActions(P0).OfType<CastSpell>(), a => a.Card == daze);
        Assert.True(MTGEngine.Agents.Heuristics.Restraint.CountersNothing(game.State, P0, dazeAction));

        // Once the opponent's Swamp is tapped, Daze is no longer pointless.
        game.Emit(new Tapped(swamp));
        Assert.False(MTGEngine.Agents.Heuristics.Restraint.CountersNothing(game.State, P0, dazeAction));
    }

    [Fact]
    public void Bot_chooses_a_deck_color_for_Utopia_Sprawl_instead_of_off_color()
    {
        var deck = Cards.DeckOf("WG", (Cards.Basic("Forest"), 15), (Cards.Basic("Plains"), 5), (Cards.Named("Utopia Sprawl"), 10));
        var game = GameExtensions.Started(deck, deck, new PassiveAgent(), new PassiveAgent(), 0);
        var agent = new MTGEngine.Agents.Heuristics.HeuristicAgent(0);
        var choose = new ChooseOne(P0, Choices.Prompt("Color"), ["White", "Blue", "Black", "Red", "Green"]);
        var picked = choose.Options[agent.Decide(game.State, choose).Index];
        Assert.True(picked is "Green" or "White", $"Expected Green or White, got {picked}");
    }

    [Fact]
    public void Bot_holds_Aspect_of_Hydra_in_Main1_while_its_own_spell_is_on_the_stack()
    {
        var game = Start();
        var forest = Put(game, Cards.Basic("Forest"), P0, Zone.Battlefield);
        Put(game, Cards.Basic("Forest"), P0, Zone.Battlefield);
        var creature = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), P0, Zone.Battlefield);
        var sprawl = Put(game, Cards.Named("Utopia Sprawl"), P0, Zone.Hand);
        var aspect = Put(game, Cards.Named("Aspect of Hydra"), P0, Zone.Hand);
        game.Take(Assert.Single(game.LegalActions(P0).OfType<CastSpell>(), a => a.Card == sprawl), P0);
        Assert.Single(game.State.Stack);

        var options = game.LegalActions(P0);
        Assert.Contains(options.OfType<CastSpell>(), c => c.Card == aspect);
        game.Emit(new PriorityGiven(P0));
        var search = new MTGEngine.Agents.Search.SearchAgent(new PassiveAgent(), new MTGEngine.Agents.Search.SearchOptions(HoldTricks: true));
        var candidates = search.Candidates(game.State, options).Select(i => options[i]).ToList();
        Assert.DoesNotContain(candidates.OfType<CastSpell>(), c => c.Card == aspect);
    }

    [Fact]
    public void Bot_chooses_Ugin_X_to_clear_opposing_colored_permanents_without_killing_Ugin()
    {
        var game = Start();
        var ugin = Put(game, Cards.Named("Ugin, the Spirit Dragon"), P0, Zone.Battlefield);
        Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), P1, Zone.Battlefield);
        Put(game, Cards.Vanilla("Hill Giant", "{2}{R}", 3, 3), P1, Zone.Battlefield);

        var agent = new MTGEngine.Agents.Heuristics.HeuristicAgent(0);
        var response = agent.Decide(game.State, new ChooseNumber(P0, "Choose X (loyalty to remove)", 0, 7, ugin));
        Assert.Equal(3, response.Number);
    }

    [Fact]
    public void Bot_sacrifices_Chromatic_Star_before_artifact_land_and_takes_lethal_Atog_pump()
    {
        var game = Start();
        var atog = Put(game, Cards.Named("Atog"), P0, Zone.Battlefield);
        var den = Put(game, Cards.Named("Ancient Den"), P0, Zone.Battlefield);
        var star = Put(game, Cards.Named("Chromatic Star"), P0, Zone.Battlefield);

        // Sacrifice ranking prefers Chromatic Star over Ancient Den.
        var agent = new MTGEngine.Agents.Heuristics.HeuristicAgent(0);
        var sac = new ChooseTargets(P0, "Sacrifice", [TargetRef.Of(den), TargetRef.Of(star)], 1, 1, atog);
        Assert.Equal(TargetRef.Of(star), Assert.Single(agent.Decide(game.State, sac).Targets));

        // In DeclareBlockers with unblocked Atog (1/2) vs opponent at 3 life, Search drops PassPriority in favor of lethal Atog pump.
        game.Emit(new LifeChanged(P1, -17, "test"));
        game.Emit(new StepBegan(Step.DeclareBlockers, P0));
        game.Emit(new PriorityGiven(P0));
        game.Emit(new AttackersDeclared(P0, [atog]));
        var options = game.LegalActions(P0);
        var search = new MTGEngine.Agents.Search.SearchAgent(new PassiveAgent());
        var candidates = search.Candidates(game.State, options).Select(i => options[i]).ToList();
        Assert.DoesNotContain(candidates, c => c is PassPriority);
        Assert.Contains(candidates.OfType<ActivateAbility>(), a => a.Source == atog);
    }
}
