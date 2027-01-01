using MTGEngine.Agents;
namespace MTGEngine.CardTests.Parcels;

/// <summary>"When you do, …" is a triggered ability of its own (603.12): each shape it comes in, and what may happen between the doing and the trigger.</summary>
public sealed class WhenYouDoTests : CardPlay
{
    static List<StackItem> Waiting(Game game) => [.. game.State.Stack];

    static string Top(Game game) => game.State.Stack.LastOrDefault()?.Description;

    /// <summary>Steps to a combat's or turn's step without resolving what triggers.</summary>
    static void Step(Game game, Step step)
    {
        game.Emit(new StepBegan(step, P0));
        game.CheckStateAndTriggers();
    }

    static ObjectId Enters(Game game, string name)
    {
        var id = Cast(game, name, settle: false);
        ResolveTop(game);
        return id;
    }

    [Fact]
    public void Heart_Piercer_Manticore_sacrifices_first_and_aims_when_that_is_done()
    {
        var game = Start(new Do("Ox|P1"));
        var ox = Put(game, Creature("Ox", 5, 4), P0);
        var manticore = Enters(game, "Heart-Piercer Manticore");
        // Nothing is aimed at as the ability that asks for the sacrifice is put there.
        Assert.Empty(Assert.Single(Waiting(game)).Targets);
        ResolveTop(game);
        Assert.Equal(Zone.Graveyard, In(game, ox));
        var trigger = Assert.Single(Waiting(game));
        Assert.Equal((StackKind.Triggered, P0, manticore, 20), (trigger.Kind, trigger.Controller, trigger.Source.Value, Life(game, P1)));
        Assert.Equal([TargetRef.Of(P1)], trigger.Targets);
        Assert.Equal("Heart-Piercer Manticore: When you do, this creature deals damage equal to that creature's power to any target", trigger.Description);
        ResolveTop(game);
        Assert.Equal(15, Life(game, P1));
    }

    [Fact]
    public void Heart_Piercer_Manticore_killed_or_its_sacrifice_brought_back_in_between_deals_as_much()
    {
        var game = Start(new Do("Ox|P1"));
        var ox = Put(game, Creature("Ox", 5, 4), P0);
        var manticore = Enters(game, "Heart-Piercer Manticore");
        ResolveTop(game);
        game.MoveToZone(manticore, Zone.Graveyard);
        game.MoveToZone(ox, Zone.Battlefield, P0);
        game.Emit(new CountersChanged(ox, "+1/+1", 3));
        ResolveTop(game);
        Assert.Equal(15, Life(game, P1));
    }

    [Fact]
    public void Heart_Piercer_Manticore_not_followed_sets_nothing_off()
    {
        var game = Start(new Do(yes: false));
        Put(game, Creature("Ox", 5, 4), P0);
        Enters(game, "Heart-Piercer Manticore");
        ResolveTop(game);
        Assert.Empty(Waiting(game));
        Assert.Equal(20, Life(game, P1));
        // And with nothing to sacrifice.
        game = Start(new Do("P1"));
        Enters(game, "Heart-Piercer Manticore");
        ResolveTop(game);
        Assert.Empty(Waiting(game));
    }

    [Fact]
    public void Savai_Thundermane_gains_no_life_when_its_target_is_gone()
    {
        var game = Start(new Do("Foe"));
        Put(game, "Savai Thundermane");
        var foe = Put(game, Creature("Foe", 2, 2), P1);
        var cycled = Put(game, "Windcaller Aven", P0, Zone.Hand);
        Mana(game);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == cycled), P0);
        game.CheckStateAndTriggers();
        while (!(Top(game) ?? "").Contains("When you do"))
            ResolveTop(game);
        Assert.Equal([TargetRef.Of(foe)], game.State.Stack[^1].Targets);
        game.MoveToZone(foe, Zone.Hand);
        ResolveTop(game);
        Assert.Equal(20, Life(game));
    }

    [Fact]
    public void Wicks_Patrol_has_its_trigger_go_when_there_is_no_target()
    {
        foreach (var there in new[] { false, true })
        {
            var game = Start();
            Top(game, Creature("Dear", cost: "{4}{G}"));
            var foe = there ? Put(game, Creature("Foe", 6, 6), P1) : default;
            Enters(game, "Wick's Patrol");
            ResolveTop(game);
            Assert.Equal((3, there ? 1 : 0), (game.State.Player(P0).Graveyard.Count, Waiting(game).Count));
            Settle(game);
            if (there)
                Assert.Equal("1/1", PT(game, foe));
        }
    }

    [Fact]
    public void Skyfisher_Spider_without_a_target_is_paid_for_all_the_same()
    {
        var game = Start(new Do("Test Bear"));
        var bear = Put(game, Bear, P0);
        var spider = Enters(game, "Skyfisher Spider");
        ResolveTop(game);
        Assert.Equal(Zone.Graveyard, In(game, bear));
        // The only nonland permanent left is the spider itself.
        Assert.Equal([TargetRef.Of(spider)], Assert.Single(Waiting(game)).Targets);
    }

    [Fact]
    public void Meanders_Guide_takes_as_target_what_its_own_cost_put_there()
    {
        var game = Start(new Do("Test Bear"));
        var (guide, merfolk) = (Put(game, "Meanders Guide"), Put(game, Creature("Fish", 1, 1, "Merfolk"), P0));
        game.Emit(new StepBegan(MTGEngine.Core.Step.DeclareAttackers, P0));
        game.Emit(new Tapped(guide));
        game.Emit(new AttackersDeclared(P0, [guide], System.Collections.Immutable.ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(guide, TargetRef.Of(P1))));
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.True(Tapped(game, merfolk));
        // No creature card of mana value 3 or less in the graveyard: no target, so nothing waits.
        Assert.Empty(Waiting(game));
    }

    [Fact]
    public void Eden_returns_a_card_its_own_first_part_milled()
    {
        var game = Start(new Do("Test Bear"));
        var eden = Put(game, "Eden, Seat of the Sanctum");
        var bear = Top(game, Bear);
        Use(game, eden, "mill");
        Assert.Equal("Graveyard,Hand", Zones(game, eden, bear));
    }

    [Fact]
    public void Hypothesizzle_has_left_the_stack_when_its_trigger_resolves()
    {
        var game = Start(new Do("Ox|Foe"));
        var foe = Put(game, Creature("Foe", 4, 5), P1);
        Put(game, Creature("Ox"), P0, Zone.Hand);
        var spell = Cast(game, "Hypothesizzle", settle: false);
        Assert.Empty(Assert.Single(Waiting(game)).Targets);
        ResolveTop(game);
        Assert.Equal((Zone.Graveyard, 0), (In(game, spell), game.State.Object(foe).Damage));
        Assert.Equal("Hypothesizzle: When you do, Hypothesizzle deals 4 damage to target creature", Top(game));
        ResolveTop(game);
        Assert.Equal(4, game.State.Object(foe).Damage);
    }

    [Fact]
    public void Hypothesizzle_copied_has_a_trigger_of_the_copy_too()
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe", 9, 9), P1);
        Put(game, Creature("Ox"), P0, Zone.Hand);
        Put(game, Creature("Cow"), P0, Zone.Hand);
        Cast(game, "Hypothesizzle", settle: false);
        Cast(game, "Twincast");
        // (The copy has ceased to be by the time its trigger deals the damage.)
        Assert.Equal(8, game.State.Object(foe).Damage);
    }

    [Fact]
    public void Ill_Timed_Explosion_counts_the_cards_that_were_discarded()
    {
        var game = Start(new Do("Ox|Dear"));
        var foe = Put(game, Creature("Foe", 9, 9), P1);
        Put(game, Creature("Ox", cost: "{1}{G}"), P0, Zone.Hand);
        var dear = Put(game, Creature("Dear", cost: "{5}{G}"), P0, Zone.Hand);
        Cast(game, "Ill-Timed Explosion", settle: false);
        ResolveTop(game);
        Assert.Equal(Zone.Graveyard, In(game, dear));
        game.MoveToZone(dear, Zone.Exile);
        ResolveTop(game);
        Assert.Equal(6, game.State.Object(foe).Damage);
    }

    [Fact]
    public void Calibrated_Blast_aims_once_the_card_is_known()
    {
        var game = Start(new Do("P1"));
        Top(game, Creature("Giant", cost: "{6}{R}"));
        Cast(game, "Calibrated Blast", settle: false);
        Assert.Empty(Assert.Single(Waiting(game)).Targets);
        ResolveTop(game);
        Assert.Equal((20, "Calibrated Blast: When you reveal a nonland card this way, Calibrated Blast deals damage equal to that card's mana value to any target"), (Life(game, P1), Top(game)));
        ResolveTop(game);
        Assert.Equal(13, Life(game, P1));
    }

    [Fact]
    public void Go_Shintai_of_Ancient_Wars_counts_the_Shrines_as_its_trigger_resolves()
    {
        var game = Start(new Do("P1"));
        var (shintai, other) = (Put(game, "Go-Shintai of Ancient Wars"), Put(game, "Sanctum of Stone Fangs"));
        Mana(game, 1);
        Step(game, MTGEngine.Core.Step.End);
        ResolveTop(game);
        Assert.Contains("When you do", Top(game));
        game.MoveToZone(other, Zone.Graveyard);
        ResolveTop(game);
        Assert.Equal((19, Zone.Battlefield), (Life(game, P1), In(game, shintai)));
    }

    [Fact]
    public void Halana_deals_the_power_the_creature_has_as_the_trigger_resolves()
    {
        var game = Start(new Do("Foe"));
        Put(game, "Halana, Kessig Ranger");
        var foe = Put(game, Creature("Foe", 9, 9), P1);
        Mana(game);
        var bear = Put(game, Bear, P0);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        game.Emit(new CountersChanged(bear, "+1/+1", 2));
        ResolveTop(game);
        Assert.Equal(4, game.State.Object(foe).Damage);
    }

    [Fact]
    public void Shire_Shirriff_exiles_nothing_once_it_has_left()
    {
        foreach (var gone in new[] { false, true })
        {
            var game = Start(new Do("Foe"));
            var foe = Put(game, Creature("Foe"), P1);
            game.CreateToken(new TokenSpec(Types: ["Creature"], Subtypes: ["Spirit"], Colors: ["White"], Power: new Fixed(1), Toughness: new Fixed(1)), P0);
            var shirriff = Enters(game, "Shire Shirriff");
            ResolveTop(game);
            Assert.Contains("When you do", Top(game));
            if (gone)
                game.MoveToZone(shirriff, Zone.Hand);
            ResolveTop(game);
            Assert.Equal(gone ? Zone.Battlefield : Zone.Exile, In(game, foe));
        }
    }

    [Fact]
    public void Surtland_Flinger_doubles_for_a_Giant_it_sacrificed()
    {
        foreach (var (type, left) in new[] { ("Bear", 17), ("Giant", 14) })
        {
            var game = Start(new Do("Ox|P1"));
            var (flinger, ox) = (Put(game, "Surtland Flinger"), Put(game, Creature("Ox", 3, 3, type), P0));
            Attack(game, flinger);
            Assert.Equal((Zone.Graveyard, left), (In(game, ox), Life(game, P1)));
        }
    }

    [Fact]
    public void Tranquil_Frillback_chooses_its_modes_as_the_trigger_goes_on_the_stack()
    {
        var asked = new Asked(new Do("Relic|P1", number: 2));
        var game = Start(asked);
        var relic = Put(game, Thing("Relic", "{2}", "Artifact"), P1);
        Enters(game, "Tranquil Frillback");
        Assert.DoesNotContain(asked.Prompts, x => x.Contains("mode", StringComparison.OrdinalIgnoreCase));
        ResolveTop(game);
        Assert.Contains(asked.Prompts, x => x.Contains("mode", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(Zone.Battlefield, In(game, relic));
        ResolveTop(game);
        Assert.Equal(Zone.Graveyard, In(game, relic));
    }

    [Fact]
    public void Yannik_distributes_the_power_of_what_it_exiled()
    {
        var game = Start(new Do("Yannik, Scavenging Sentinel"));
        var ox = Put(game, Creature("Ox", 3, 3), P0);
        var yannik = Enters(game, "Yannik, Scavenging Sentinel");
        while (In(game, ox) == Zone.Battlefield)
            ResolveTop(game);
        Assert.Equal((Zone.Exile, 0), (In(game, ox), Counters(game, yannik)));
        Settle(game);
        Assert.Equal(3, Counters(game, yannik));
    }

    [Fact]
    public void Ajani_deals_damage_once_for_each_token_made()
    {
        foreach (var (doubled, left) in new[] { (false, 17), (true, 12) })
        {
            var game = Start(new Do("P1"));
            Put(game, Creature("Goblin", cost: "{R}") with { Colors = [Color.Red] }, P0);
            // (It makes a first Cat as it enters.)
            var ajani = Enter(game, "Ajani, Nacatl Pariah // Ajani, Nacatl Avenger");
            if (doubled)
                Put(game, "Doubling Season");
            game.Emit(new Transformed(ajani));
            game.Emit(new CountersChanged(ajani, "loyalty", 3));
            Use(game, ajani, "create a 2/1");
            // (Three creatures: 3 damage. Four, twice: 8.)
            Assert.Equal((doubled ? 3 : 2, left), (Tokens(game).Count, Life(game, P1)));
        }
    }

    [Fact]
    public void Head_of_the_Hunt_and_Nemata_make_their_creature_with_a_trigger()
    {
        foreach (var name in new[] { "Head of the Hunt", "Nemata, Primeval Warden" })
        {
            var game = Start();
            Put(game, name);
            var foe = Put(game, Creature("Foe"), P1);
            game.Destroy(foe);
            game.CheckStateAndTriggers();
            Assert.Equal((Zone.Exile, 0), (In(game, foe), Tokens(game).Count));
            Assert.StartsWith(name + ": When you do, create a ", Top(game));
            ResolveTop(game);
            Assert.Single(Tokens(game));
        }
    }

    [Fact]
    public void Magma_Pummeler_deals_the_damage_though_it_is_gone()
    {
        var game = Start(new Do("P1"));
        var pummeler = Put(game, "Magma Pummeler");
        Count(game, pummeler, "+1/+1", 3);
        game.DealDamage(pummeler, TargetRef.Of(pummeler), 5, false);
        game.CheckStateAndTriggers();
        Assert.Equal((Zone.Graveyard, 20), (In(game, pummeler), Life(game, P1)));
        Assert.Contains("one or more counters are removed", Top(game));
        ResolveTop(game);
        // (All 5 that were prevented, by its ruling, though there were three counters to remove.)
        Assert.Equal(15, Life(game, P1));
    }

    [Fact]
    public void Dire_Blunderbuss_gives_the_ability_to_its_bearer()
    {
        var game = Start(new Do("Junk|Foe"));
        var (flail, bear) = (Put(game, "Dire Flail // Dire Blunderbuss"), Put(game, Bear, P0));
        var (junk, foe) = (Put(game, Thing("Junk", "{1}", "Artifact"), P0), Put(game, Creature("Foe", 9, 9), P1));
        game.Emit(new Transformed(flail));
        game.Emit(new Attached(flail, bear));
        Attack(game, bear);
        Assert.Equal((Zone.Graveyard, 5), (In(game, junk), game.State.Object(foe).Damage));
    }

    [Fact]
    public void Kitt_Kanto_goads_nothing_when_no_creatures_are_tapped_for_it()
    {
        foreach (var yes in new[] { true, false })
        {
            var game = Start(new Do("Kitt Kanto, Mayhem Diva|Test Bear", yes: yes));
            Put(game, "Kitt Kanto, Mayhem Diva");
            var (a, b) = (Put(game, Bear, P0), Put(game, Bear, P0));
            Begin(game, MTGEngine.Core.Step.BeginCombat);
            Assert.Equal(yes, game.State.Battlefield.Any(x => x.Tapped));
            Assert.Equal(yes ? 1 : 0, game.Log.Count(x => x is KeywordActionTaken { Keyword: "Goad" }));
        }
    }

    [Fact]
    public void Grishnakh_measures_by_the_Army_as_the_trigger_resolves()
    {
        foreach (var shrunk in new[] { false, true })
        {
            var game = Start(new Do("Foe"));
            var foe = Put(game, Creature("Foe", 2, 2), P1);
            Enters(game, "Grishnákh, Brash Instigator");
            ResolveTop(game);
            Assert.Equal([TargetRef.Of(foe)], Assert.Single(Waiting(game)).Targets);
            if (shrunk)
                game.Emit(new CountersChanged(Assert.Single(Tokens(game)).Id, "+1/+1", -1));
            ResolveTop(game);
            Assert.Equal(shrunk ? P1 : P0, game.State.Object(foe).Controller);
        }
    }

    [Fact]
    public void Two_triggers_of_one_doing_are_ordered_by_their_controller()
    {
        var asked = new Asked(new Do("Ox|P1"));
        var game = Start(asked);
        Put(game, Creature("Ox", 5, 4), P0);
        Put(game, "Blood Artist");
        Enters(game, "Heart-Piercer Manticore");
        ResolveTop(game);
        Assert.Equal(2, Waiting(game).Count);
        Assert.Contains(asked.Prompts, x => x.StartsWith("Your abilities triggered together"));
    }

    [Fact]
    public void A_when_you_do_trigger_can_be_countered()
    {
        var game = Start(new Do("Ox|P1"));
        var ox = Put(game, Creature("Ox", 5, 4), P0);
        Enters(game, "Heart-Piercer Manticore");
        ResolveTop(game);
        Cast(game, "Stifle", P1);
        Assert.Equal((Zone.Graveyard, 20), (In(game, ox), Life(game, P1)));
    }

    [Fact]
    public void Roaming_Throne_has_it_trigger_twice_more()
    {
        var game = Start(new Do("Ox|P1"));
        Put(game, Creature("Ox", 5, 4), P0);
        Put(game, Creature("Cow", 1, 1), P0);
        game.Emit(new ChoiceRecorded(Cast(game, "Roaming Throne"), "CreatureType", "Manticore"));
        Enters(game, "Heart-Piercer Manticore");
        Settle(game);
        // Entering triggers twice, and so does each "when you do".
        Assert.Equal(4, game.Log.OfType<Triggered>().Count(x => x.Item.Description.Contains("When you do")));
    }

    [Fact]
    public void Shaun_and_Rebecca_mill_after_the_spell_their_mana_pays_for()
    {
        var game = Start();
        var agents = Enter(game, "Shaun & Rebecca, Agents");
        Put(game, "Mountain");
        var spell = Put(game, Thing("Trinket", "{2}", "Artifact"), P0, Zone.Hand);
        var library = Library(game);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        game.CheckStateAndTriggers();
        Assert.Equal((2, true, library), (Waiting(game).Count, Tapped(game, agents), Library(game)));
        Assert.Equal("Shaun & Rebecca, Agents: When you do, mill two cards", Top(game));
        ResolveTop(game);
        Assert.Equal((library - 2, Zone.Stack), (Library(game), In(game, spell)));
    }

    [Fact]
    public void Rubble_Rouser_deals_its_damage_by_a_trigger()
    {
        var game = Start();
        var rouser = Enter(game, "Rubble Rouser");
        Put(game, Bear, P0, Zone.Graveyard);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == rouser), P0);
        Assert.Equal((1, 20), (game.State.Player(P0).Pool.Total, Life(game, P1)));
        game.CheckStateAndTriggers();
        Assert.Single(Waiting(game));
        ResolveTop(game);
        Assert.Equal(19, Life(game, P1));
    }

    [Fact]
    public void Gimli_fights_by_a_trigger_the_third_time()
    {
        foreach (var doubled in new[] { false, true })
        {
            var game = Start(new Do("Foe"));
            var gimli = Put(game, "Gimli, Mournful Avenger");
            if (doubled)
                Put(game, "Doubling Season");
            var foe = Put(game, Creature("Foe", 1, 20), P1);
            for (var i = 1; i <= 3; i++)
            {
                Dies(game, Put(game, Bear, P0));
                // One fight, however many counters it was given.
                Assert.Equal((doubled ? 2 * i : i, i < 3 ? 0 : doubled ? 9 : 6), (Counters(game, gimli), game.State.Object(foe).Damage));
            }
        }
    }

    [Fact]
    public void Explosion_of_Riches_triggers_for_each_card_drawn()
    {
        var game = Start();
        Cast(game, "Explosion of Riches", settle: false);
        ResolveTop(game);
        Assert.Equal((1, 1, 2), (Hand(game), Hand(game, P1), Waiting(game).Count));
        Settle(game);
        Assert.Equal(10, Life(game, P1));
    }

    [Fact]
    public void Wall_of_Stolen_Identity_taps_what_it_copied_with_a_trigger()
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe", 4, 4), P1);
        var wall = Enters(game, "Wall of Stolen Identity");
        Assert.Equal(("Foe", false), (game.State.Object(wall).Card.Name, Tapped(game, foe)));
        ResolveTop(game);
        Assert.True(Tapped(game, foe));
    }
}
