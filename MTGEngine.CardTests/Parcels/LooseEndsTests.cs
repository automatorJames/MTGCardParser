using System.Collections.Immutable;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of what the agents of the parcels saw in passing and left: eighteen loose ends of the rules engine.</summary>
public sealed class LooseEndsTests : CardPlay
{
    static ObjectId Foe(Game game, string name = "Foe", int power = 2, int toughness = 2, string type = "Bear") => Put(game, Creature(name, power, toughness, type), P1);

    static ObjectId Dead(Game game, CardDefinition card, PlayerId? of = null) => Put(game, card, of ?? P0, Zone.Graveyard);

    /// <summary>A step begun, with what triggers left on the stack.</summary>
    static void Trigger(Game game, Step step, PlayerId? whose = null)
    {
        game.Emit(new StepBegan(step, whose ?? P0));
        game.CheckStateAndTriggers();
    }

    static string Lives(Game game) => $"{Life(game)}:{Life(game, P1)}";

    [Theory]
    [InlineData("Mirror-Mad Phantasm", "{1}{U}", true)]
    [InlineData("Mirror-Mad Phantasm", "{1}{U}", false)]
    [InlineData("Cerulean Sphinx", "{U}", true)]
    [InlineData("Cerulean Sphinx", "{U}", false)]
    [InlineData("Lightning Shrieker", null, true)]
    [InlineData("Lightning Shrieker", null, false)]
    [InlineData("Blitz Hellion", null, true)]
    [InlineData("Blitz Hellion", null, false)]
    [InlineData("Inferno Hellion", null, true)]
    [InlineData("Inferno Hellion", null, false)]
    [InlineData("Lembas", null, false)]
    public void What_is_shuffled_into_its_owners_library_is_not_found_once_it_has_died(string card, string mana, bool killed)
    {
        var game = Start();
        var it = Enter(game, card);
        if (card == "Inferno Hellion") Fight(game, [it]);
        if (card == "Lembas")
        {
            game.MoveToZone(it, Zone.Graveyard);
            game.CheckStateAndTriggers();
        }
        else if (mana is not null) Pay(game, it, mana, settle: false);
        else Trigger(game, Step.End);
        Assert.Single(game.State.Stack);
        if (killed) game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal(killed ? Zone.Graveyard : card == "Mirror-Mad Phantasm" ? Zone.Battlefield : Zone.Library, In(game, it));
        if (killed) Assert.Equal((40, 1), (Library(game), game.P0().Graveyard.Count));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Flash_Photography_makes_no_copy_of_an_Aura_with_nothing_to_enchant(bool host)
    {
        var game = Start(new Do("Cartouche of Solidarity"));
        if (host) Put(game, Bear, P0);
        var foe = Foe(game);
        var aura = Put(game, Named("Cartouche of Solidarity"), P1, Zone.Hand);
        game.MoveToZone(aura, Zone.Battlefield, P1, attachTo: foe);
        Settle(game);
        Assert.Single(Tokens(game, P1));
        Cast(game, "Flash Photography");
        Assert.Equal(host ? (1, 1) : (0, 0), (On(game, "Cartouche of Solidarity"), Tokens(game).Count(x => x.Card.Subtypes.Contains("Warrior"))));
    }

    /// <summary>Aims at what is named, and of the counters it is asked about takes all it can of one kind and the least of the others.</summary>
    sealed class Which(string aim, string kind) : IDecisionMaker
    {
        readonly Do _rest = new(aim, says: "counters");

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseNumber n ? new DecisionResponse(Number: kind == "all" || n.Prompt.Contains(kind) ? n.Max : n.Min) : _rest.Decide(state, decision);
    }

    [Theory]
    [InlineData("charge", 3, "+1/+1 2")]
    [InlineData("+1/+1", 2, "charge 3")]
    [InlineData("+1/+1", 3, "charge 2")]
    [InlineData("all", 6, "")]
    public void Thornmantle_Striker_removes_the_counters_its_player_says(string which, int elves, string left)
    {
        var game = Start(new Which("Box", which));
        for (var i = 1; i < elves; i++) Put(game, Creature("Elf", 1, 1, "Elf"), P0);
        var box = Put(game, Thing("Box", "{2}", "Artifact"), P1);
        Count(game, box, "+1/+1", 2);
        Count(game, box, "charge", 3);
        Cast(game, "Thornmantle Striker");
        Assert.Equal(left, string.Join(",", game.State.Object(box).CounterMap.Where(x => x.Value > 0).Select(x => $"{x.Key} {x.Value}")));
    }

    /// <summary>"5/2 Haste" or "2/5 Defender".</summary>
    static string Sentry(Game game, ObjectId id) => PT(game, id) + (Has(game, id, "Haste") ? " Haste" : "") + (Has(game, id, "Defender") ? " Defender" : "");

    [Theory]
    [InlineData("5/2 Haste")]
    [InlineData("2/5 Defender")]
    public void Molten_Sentry_is_copied_as_what_it_became_and_flips_again_for_what_enters(string became)
    {
        var game = Start(new Do("Molten Sentry", number: 0));
        var sentries = Enumerable.Range(0, 12).Select(_ => Cast(game, "Molten Sentry")).ToList();
        Assert.Equal(["2/5 Defender", "5/2 Haste"], sentries.Select(x => Sentry(game, x)).Distinct().Order());
        var kept = sentries.First(x => Sentry(game, x) == became);
        foreach (var other in sentries.Where(x => x != kept)) game.MoveToZone(other, Zone.Exile);
        var clones = Enumerable.Range(0, 12).Select(_ => Cast(game, "Clone")).ToList();
        // (What Clone copies has haste or defender already, and each has what its own coin gives beside it, as the ruling has it for Primal Plasma.)
        Assert.Equal(became == "5/2 Haste" ? ["2/5 Haste Defender", "5/2 Haste"] : ["2/5 Defender", "5/2 Haste Defender"], clones.Select(x => Sentry(game, x)).Distinct().Order());
        foreach (var clone in clones) game.MoveToZone(clone, Zone.Exile);
        var bear = Put(game, Bear, P1);
        Cast(game, "Mirrorweave");
        Assert.Equal((Zone.Graveyard, Zone.Battlefield), (game.Find("Mirrorweave").Zone, In(game, bear)));
        Assert.Equal(("Molten Sentry", became), (game.State.Object(bear).Card.Name, Sentry(game, bear)));
        Next(game, P1);
        Assert.Equal("2/2", Sentry(game, bear));
    }

    [Theory]
    [InlineData("Primal Plasma", "3/3")]
    [InlineData("Primal Clay", "3/3")]
    [InlineData("Corrupted Shapeshifter", "3/3")]
    [InlineData("Aquamorph Entity", "5/1")]
    [InlineData("Dracoplasm", "4/3")]
    public void What_a_creature_became_as_it_entered_is_copied_with_it(string card, string pt)
    {
        var game = Start(new Do(card + "|Fodder"));
        Put(game, Creature("Fodder", 3, 2), P0); Put(game, Creature("Fodder", 1, 1), P0);
        var it = Cast(game, card);
        Assert.Equal(pt, PT(game, it));
        var bear = Put(game, Bear, P1);
        Cast(game, "Mirrorweave");
        Assert.Equal((card, pt), (game.State.Object(bear).Card.Name, PT(game, bear)));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, bear));
    }

    [Theory]
    [InlineData("Walking Desecration", "{B}{T}", "Goblin", "Bear")]
    [InlineData("Maddening Imp", "{T}", "Bear", "Wall")]
    public void Creatures_that_come_after_Walking_Desecration_or_Maddening_Imp_spoke_attack_too(string card, string mana, string told, string free)
    {
        var game = Start(new Do(says: "Goblin"));
        var it = Put(game, card);
        Next(game, P1);
        var (there, spared) = (Foe(game, "There", type: told), Foe(game, "Spared", type: free));
        Pay(game, it, mana);
        var (late, lateSpared) = (Foe(game, "Late", type: told), Foe(game, "Late spared", type: free));
        Fight(game, []);
        Assert.Equal((true, false, true, false, 16), (Tapped(game, there), Tapped(game, spared), Tapped(game, late), Tapped(game, lateSpared), Life(game)));
        foreach (var x in new[] { there, late }) game.Emit(new Untapped(x));
        Next(game, P1);
        Fight(game, []);
        Assert.Equal(16, Life(game));
    }

    [Fact]
    public void A_creature_that_came_after_Taunt_attacks_its_caster_and_nothing_else()
    {
        var game = Start(new Do("P1"));
        Cast(game, "Taunt");
        var walker = Put(game, "Gideon Jura");
        Next(game, P1);
        var foe = Foe(game);
        Fight(game, []);
        Assert.Equal((true, 18, 6), (Tapped(game, foe), Life(game), game.State.Object(walker).CountersOf("loyalty")));
        Next(game, P0);
        Next(game, P1);
        Fight(game, []);
        Assert.Equal(18, Life(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Maddening_Imp_destroys_what_did_not_attack(bool tapped)
    {
        var game = Start();
        var it = Put(game, "Maddening Imp");
        Next(game, P1);
        var (foe, wall) = (Foe(game), Foe(game, "Wall", type: "Wall"));
        Pay(game, it, "{T}");
        if (tapped) game.Emit(new Tapped(foe));
        Fight(game, []);
        Begin(game, Step.End, P1);
        Assert.Equal((tapped ? Zone.Graveyard : Zone.Battlefield, Zone.Battlefield), (In(game, foe), In(game, wall)));
    }

    [Theory]
    [InlineData("Champions of Minas Tirith")]
    [InlineData("Web of Inertia")]
    public void Creatures_that_come_after_Champions_of_Minas_Tirith_or_Web_of_Inertia_spoke_cant_attack_either(string card)
    {
        var game = Start(null, new Do(yes: false));
        Cast(game, card);
        Put(game, Named("Forest"), P1, Zone.Hand);
        Dead(game, Bear, P1);
        Next(game, P1);
        var foe = Foe(game);
        Begin(game, Step.BeginCombat, P1);
        var late = Foe(game, "Late");
        foreach (var step in new[] { Step.DeclareAttackers, Step.DeclareBlockers, Step.CombatDamage, Step.EndCombat }) Combat(game, step, [foe, late]);
        Assert.Equal((false, false, 20), (Tapped(game, foe), Tapped(game, late), Life(game)));
        // (Mine are free to attack.)
        Next(game, P0);
        Fight(game, [Put(game, Bear, P0)]);
        Assert.Equal(18, Life(game, P1));
    }

    [Theory]
    [InlineData(false, 19, "Battlefield")]
    [InlineData(true, 18, "Graveyard")]
    public void Impending_Flux_counts_itself_when_it_is_cast_from_exile(bool foretold, int life, string foe)
    {
        var game = Start();
        var bear = Foe(game);
        var it = Put(game, "Impending Flux", P0, Zone.Hand);
        if (foretold)
        {
            Pool(game, "{2}");
            game.Emit(new PriorityGiven(P0));
            game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == it), P0);
            Settle(game);
            Assert.Equal(Zone.Exile, In(game, it));
            Next(game, P1);
            Next(game, P0);
        }
        Pool(game, "{1}{R}{R}");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == it && (foretold || x.Alternative == -1)), P0);
        Settle(game);
        Assert.Equal((life, foe), (Life(game, P1), $"{In(game, bear)}"));
    }

    [Theory]
    [InlineData("Archangel of Wrath", "{W}{W}{W}{W}{B}{R}", 2, "24:16", Zone.Graveyard)]
    [InlineData("Archangel of Wrath", "{W}{W}{W}{W}{B}{R}", 2, "24:16", Zone.Hand)]
    [InlineData("Archangel of Wrath", "{W}{W}{W}{W}{B}{R}", 2, "24:16", Zone.Exile)]
    [InlineData("Archangel of Wrath", "{W}{W}{W}{W}{B}{R}", 2, "24:16", Zone.Library)]
    [InlineData("Archangel of Wrath", "{W}{W}{W}{W}{B}{R}", 2, "24:16", Zone.Battlefield)]
    [InlineData("Steamcore Weird", "{R}{R}{R}{U}", 1, "20:18", Zone.Graveyard)]
    [InlineData("Steamcore Weird", "{R}{R}{R}{U}", 1, "20:18", Zone.Hand)]
    [InlineData("Steamcore Weird", "{R}{R}{R}{U}", 1, "20:18", Zone.Battlefield)]
    public void What_asks_how_it_was_cast_is_answered_though_it_died_and_its_card_moved_on(string card, string mana, int triggers, string lives, Zone then)
    {
        var game = Start(new Do("P1"));
        var it = Put(game, card, P0, Zone.Hand);
        Pool(game, mana);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == it), P0);
        ResolveTop(game);
        Assert.Equal(triggers, game.State.Stack.Count);
        game.MoveToZone(it, Zone.Graveyard);
        if (then != Zone.Graveyard) game.MoveToZone(it, then);
        Settle(game);
        Assert.Equal(lives, Lives(game));
    }

    [Theory]
    [InlineData("Devil's Play", "{R}{R}{R}", true)]
    [InlineData("Firecat Blitz", "{R}{R}", true)]
    [InlineData("Light Up the Night", "{3}{R}", false)]
    public void A_flashback_cost_with_x_may_be_paid_for_an_x_of_0(string card, string mana, bool may)
    {
        var game = Start(new Do("P1", number: 0));
        var it = Dead(game, Named(card));
        Pool(game, mana);
        game.Emit(new PriorityGiven(P0));
        var cast = game.LegalActions(P0).OfType<CastSpell>().Where(x => x.Card == it).ToList();
        Assert.Equal(may ? 1 : 0, cast.Count);
        if (!may) return;
        game.Take(cast[0], P0);
        Settle(game);
        Assert.Equal((Zone.Exile, 20, 0, 0), (In(game, it), Life(game, P1), Tokens(game).Count, game.P0().Pool.Total));
    }

    [Theory]
    [InlineData("Devil's Play", "{5}{R}{R}{R}", 2, 18)]
    [InlineData("Devil's Play", "{5}{R}{R}{R}", 0, 20)]
    public void Devils_Play_asks_its_x_from_0_up_as_it_is_flashed_back(string card, string mana, int x, int life)
    {
        var game = Start(new Do("P1", number: x));
        var it = Dead(game, Named(card));
        Pool(game, mana);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(a => a.Card == it), P0);
        Settle(game);
        Assert.Equal((life, 5 - x), (Life(game, P1), game.P0().Pool.Total));
    }

    [Theory]
    [InlineData(true, false, "1/1", 0, 2)]
    [InlineData(false, true, "1/1", 2, 0)]
    [InlineData(false, false, "2/2", 2, 2)]
    public void Nakaya_Shade_asks_its_own_controller_too(bool mine, bool theirs, string pt, int left, int leftTheirs)
    {
        var game = Start(new Do(yes: mine), new Do(yes: theirs));
        var it = Put(game, "Nakaya Shade");
        Pay(game, it, "{B}", settle: false);
        Pool(game, "{2}");
        Pool(game, "{2}", P1);
        Settle(game);
        Assert.Equal((pt, left, leftTheirs), (PT(game, it), game.P0().Pool.Total, game.P1().Pool.Total));
    }

    [Theory]
    [InlineData(false, "Graveyard,Hand")]
    [InlineData(true, "Graveyard,Exile")]
    public void Mausoleum_Turnkey_targets_the_card_an_opponent_chooses(bool gone, string zones)
    {
        var game = Start(new Do("Wanted"), new Do("Given"));
        var (wanted, given) = (Dead(game, Creature("Wanted")), Dead(game, Creature("Given")));
        Cast(game, "Mausoleum Turnkey", settle: false);
        ResolveTop(game);
        Assert.Equal([TargetRef.Of(given)], Assert.Single(game.State.Stack).Targets);
        if (gone) game.MoveToZone(given, Zone.Exile);
        Settle(game);
        Assert.Equal(zones, Zones(game, wanted, given));
    }

    [Fact]
    public void Venser_Fervent_Forger_gives_haste_to_the_tokens_alone_and_gives_them_up_at_the_end()
    {
        var game = Start(new Do("Foe", says: "create two"));
        var (foe, mine) = (Foe(game), Put(game, Bear, P0));
        var it = Cast(game, "Venser, Fervent Forger");
        var tokens = Tokens(game);
        Assert.Equal(["Foe", "Foe"], tokens.Select(x => x.Card.Name));
        Assert.All(tokens, x => Assert.True(Has(game, x.Id, "Haste")));
        var later = Put(game, Bear, P0);
        Assert.Equal((false, false, false, false), (Has(game, foe, "Haste"), Has(game, mine, "Haste"), Has(game, it, "Haste"), Has(game, later, "Haste")));
        Fight(game, [.. tokens.Select(x => x.Id)]);
        Assert.Equal(16, Life(game, P1));
        Begin(game, Step.End);
        Assert.Equal((0, "Battlefield,Battlefield,Battlefield"), (Tokens(game).Count, Zones(game, foe, mine, it)));
    }

    [Fact]
    public void Elementalist_s_Palette_is_tapped_by_hand_for_the_mana_for_x()
    {
        var game = Start(new Do(number: 2));
        var it = Put(game, "Elementalist's Palette");
        Count(game, it, "charge", 4);
        var ballista = Put(game, "Walking Ballista", P0, Zone.Hand);
        game.TapsForManaByHand = [P0];
        game.Emit(new PriorityGiven(P0));
        var made = game.LegalActions(P0).Where(x => x is TapForMana tap && tap.Source == it || x is ActivateAbility use && use.Source == it).ToList();
        Assert.Equal(6, made.Count);
        game.Take(made.Last(x => x is ActivateAbility or TapForMana { Color: null }), P0);
        Settle(game);
        Assert.Equal((true, 4), (Tapped(game, it), game.P0().Pool.Total + game.P0().RestrictedList.Sum(x => x.Amount)));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == ballista), P0);
        Settle(game);
        Assert.Equal("2/2", PT(game, ballista));
    }

    [Theory]
    [InlineData(2, "One", "Two")]
    [InlineData(5, "Five", "Three|Two")]
    [InlineData(5, "Seven", "Three|Two")]
    [InlineData(4, "One", "Three|Two")]
    public void Fabrication_Foundry_returns_an_artifact_card_within_the_total_exiled(int x, string aim, string exiled)
    {
        var game = Start(new Do(aim + "|" + exiled, number: x));
        var it = Put(game, "Fabrication Foundry");
        Put(game, Thing("Two", "{2}", "Artifact"), P0);
        Put(game, Thing("Three", "{3}", "Artifact"), P0);
        foreach (var (name, cost) in new[] { ("Seven", "{7}"), ("Five", "{5}"), ("One", "{1}") }) Dead(game, Thing(name, cost, "Artifact"));
        Pool(game, "{2}{W}");
        game.Take(Abilities(game, it).First(), P0);
        // (Nothing worth 7 can be returned for artifacts worth 5: "Seven" is no target, and the one aimed at is another.)
        if (aim == "Seven") Assert.DoesNotContain(TargetRef.Of(game.Find("Seven").Id), game.State.Stack[0].Targets);
        else Assert.Equal([TargetRef.Of(game.Find(aim).Id)], game.State.Stack[0].Targets);
        Assert.Equal(exiled.Split('|').Order(), game.P0().Exile.Select(c => game.State.Object(c).Card.Name).Order());
        Settle(game);
        Assert.Equal((aim != "Seven", false), (In(game, game.Find(aim).Id) == Zone.Battlefield, In(game, game.Find("Seven").Id) == Zone.Battlefield));
    }

    [Fact]
    public void Fabrication_Foundry_has_no_target_worth_more_than_all_there_is_to_exile()
    {
        var game = Start();
        var it = Put(game, "Fabrication Foundry");
        Dead(game, Thing("Three", "{3}", "Artifact"));
        Dead(game, Thing("None", "{0}", "Artifact"));
        Pool(game, "{2}{W}");
        Assert.Empty(Abilities(game, it));
        Put(game, Thing("Two", "{2}", "Artifact"), P0);
        game.Take(Abilities(game, it).Single(), P0);
        Assert.Equal([TargetRef.Of(game.Find("None").Id)], game.State.Stack[0].Targets);
    }

    [Theory]
    [InlineData("Scrapshooter", "Test Bear", "hand 1")]
    [InlineData("Octomancer", "", "Octopus")]
    [InlineData("Starforged Sword", "Test Bear", "Fish")]
    [InlineData("Kitnap", "Test Bear", "hand 1")]
    public void A_gift_promised_with_a_permanent_is_given_by_an_ability_on_the_stack(string card, string aim, string given)
    {
        string Given(Game game) => string.Join(",", game.State.Battlefield.Where(x => x.IsToken && x.Controller == P1).Select(x => x.Card.Name).Concat(game.P1().Hand.Select(_ => "hand 1")));
        foreach (var (promised, dies) in new[] { (true, false), (true, true), (false, false) })
        {
            var game = Start(new Do(aim, yes: promised));
            Foe(game, "Test Bear");
            Top(game, Bear, P1);
            var it = Cast(game, card, settle: false);
            ResolveTop(game);
            Assert.Equal("", Given(game));
            Assert.Equal(promised ? 1 : 0, game.State.Stack.Count(x => x.Kind == StackKind.Triggered && x.Effects is [MTGRulesIR.Model.KeywordAction]));
            if (dies) game.MoveToZone(it, Zone.Graveyard);
            Settle(game);
            Assert.Equal(promised ? given : "", Given(game));
        }
    }

    [Theory]
    [InlineData("Meteorite", "{R}{R}", true)]
    [InlineData("Meteorite", "{R}{G}", false)]
    [InlineData("Meteorite", "{1}{U}", true)]
    [InlineData("Meteorite", "{2}{U}", false)]
    [InlineData("Treasure", "{1}{U}", true)]
    [InlineData("Treasure", "{1}{U}{B}", false)]
    [InlineData("Mana Confluence", "{1}{U}", false)]
    public void Roxannes_mana_is_counted_on_as_a_spell_is_paid_for(string source, string cost, bool castable)
    {
        var game = Start(new Do("P1"));
        Enter(game, "Roxanne, Starfall Savant");
        if (source == "Treasure") Cast(game, "Strike It Rich");
        foreach (var x in game.State.Battlefield.Where(x => x.IsToken && x.Card.Name != source).ToList()) game.MoveToZone(x.Id, Zone.Exile);
        var it = source == "Mana Confluence" ? Put(game, source) : game.State.Battlefield.Single(x => x.IsToken).Id;
        game.Emit(new Untapped(it));
        Pool(game, "");
        var spell = Put(game, Thing("Spell", cost, "Artifact"), P0, Zone.Hand);
        game.Emit(new PriorityGiven(P0));
        var cast = game.LegalActions(P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == spell);
        Assert.Equal(castable, cast is not null);
        if (cast is null) return;
        game.Take(cast, P0);
        Settle(game);
        Assert.Equal((Zone.Battlefield, 0), (In(game, spell), game.P0().Pool.Total));
    }

    [Theory]
    [InlineData("{U}{U}", true)]
    [InlineData("{U}{R}", false)]
    public void Mirari_s_Wake_doubles_a_dual_land_as_a_spell_is_paid_for(string cost, bool castable)
    {
        var game = Start();
        Put(game, "Mirari's Wake");
        Put(game, "Volcanic Island");
        Pool(game, "");
        var spell = Put(game, Thing("Spell", cost, "Artifact"), P0, Zone.Hand);
        game.Emit(new PriorityGiven(P0));
        Assert.Equal(castable, game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == spell));
    }

    [Theory]
    [InlineData("Icefall Regent", "Doom Blade", "{1}{B}", false)]
    [InlineData("Icefall Regent", "Doom Blade", "{3}{B}", true)]
    [InlineData("Terror of the Peaks", "Doom Blade", "{1}{B}", true)]
    [InlineData("Terror of the Peaks", "Doom Blade", "{1}{B}", false, 2)]
    [InlineData("Charix, the Raging Isle", "Lightning Bolt", "{R}", true)]
    [InlineData("Charix, the Raging Isle", "Claustrophobia", "{1}{U}{U}", false)]
    [InlineData("Icefall Regent", "Izzet Charm", "{U}{R}", true)]
    [InlineData("Icefall Regent", "Abrade", "{1}{R}", false)]
    [InlineData("Icefall Regent", "Abrade", "{3}{R}", true)]
    [InlineData("Icefall Regent", "Mulldrifter", "{2}{U}", true)]
    [InlineData("Icefall Regent", "Cloudform", "{1}{U}{U}", true)]
    [InlineData("Icefall Regent", "Fire Ambush", "{3}{R}", true)]
    [InlineData("Icefall Regent", "Prey Upon", "{G}", false)]
    [InlineData("Icefall Regent", "Prey Upon", "{2}{G}", true)]
    [InlineData("Hinata, Dawn-Crowned", "Doom Blade", "{1}{B}", false)]
    [InlineData("Hinata, Dawn-Crowned", "Divination", "{2}{U}", true)]
    public void A_spell_is_offered_only_where_a_target_it_can_be_paid_for_is_there(string taxing, string spell, string pool, bool offered, int life = 20)
    {
        var game = Start();
        Put(game, taxing, P1);
        if (spell == "Prey Upon") Put(game, Creature("Mine", 2, 2), P0);
        game.Emit(new LifeChanged(P0, life - 20, "test"));
        var card = Put(game, spell, P0, Zone.Hand);
        Pool(game, pool);
        game.Emit(new PriorityGiven(P0));
        var cast = game.LegalActions(P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == card);
        Assert.Equal(offered, cast is not null);
        if (cast is null) return;
        game.Take(cast, P0);
        Assert.Equal(Zone.Stack, In(game, card));
    }

    [Theory]
    [InlineData("Arc Trail", "{1}{R}", false)]
    [InlineData("Arc Trail", "{3}{R}", true)]
    [InlineData("Frost Breath", "{2}{U}", false)]
    [InlineData("Frost Breath", "{4}{U}", true)]
    public void A_taxed_target_among_several_is_offered_only_to_who_can_pay_for_it(string spell, string pool, bool payable)
    {
        var game = Start(new Do("Icefall Regent|Foe"));
        Put(game, "Icefall Regent", P1);
        Foe(game);
        Pool(game, pool);
        var card = Put(game, spell, P0, Zone.Hand);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card), P0);
        var aimed = game.State.Stack.Single().Targets.Where(x => x.IsObject).Select(x => game.State.Object(x.Object.Value).Card.Name).Order();
        Assert.Equal(payable ? ["Foe", "Icefall Regent"] : ["Foe"], aimed);
    }

    [Fact]
    public void Wild_Ricochet_asks_about_the_new_targets_alone()
    {
        var mine = new Asked(new Do("P0"));
        var game = Start(mine);
        Put(game, "Mountain", P1);
        var bolt = Put(game, "Lightning Bolt", P1, Zone.Hand);
        Pool(game, "{R}", P1);
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == bolt), P1);
        Cast(game, "Wild Ricochet");
        Assert.Equal(["You may choose new targets for target instant or sorcery spell?", "You may choose new targets for the copy?"], mine.Prompts.Where(x => x.StartsWith("You may")));
    }

    [Fact]
    public void Polygraph_Orb_asks_for_what_its_opponent_may_give_up_and_says_what_it_saves()
    {
        var theirs = new Asked(new Do());
        var game = Start(null, theirs);
        var orb = Put(game, "Polygraph Orb");
        Put(game, Bear, P1, Zone.Hand);
        Foe(game);
        Dead(game, Creature("Three", 3, 3, cost: "{3}"));
        Pay(game, orb, "{2}{T}");
        Assert.Contains("Discard a card or sacrifice a creature? If you don't, you lose 3 life.", theirs.Shown);
    }

    [Theory]
    [InlineData("Pus Kami", "You may return target spirit card with mana value 6 or less from your graveyard to your hand?")]
    [InlineData("Arcbound Worker", "You may put its +1/+1 counters on target artifact creature?")]
    [InlineData("Composer of Spring", "You may put a land card from your hand onto the battlefield tapped")]
    public void A_choice_is_asked_in_words_and_not_by_the_engine_s_names(string card, string asked)
    {
        var mine = new Asked(new Do());
        var game = Start(mine);
        var it = Enter(game, card);
        Dead(game, Creature("Ghost", 1, 1, "Spirit"));
        Put(game, "Ornithopter");
        Put(game, Named("Forest"), P0, Zone.Hand);
        if (card == "Composer of Spring") Enter(game, "Glorious Anthem");
        else game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Contains(mine.Prompts, x => x.Contains(asked, StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData("Liliana's Influence", "You may search your library and/or graveyard for a card named liliana, death wielder, reveal it, and put it into your hand")]
    [InlineData("Dovin's Dismissal", "You may search your library and/or graveyard for a card named dovin, architect of law, reveal it, and put it into your hand")]
    public void A_search_a_spell_offers_is_asked_in_its_words(string spell, string asked)
    {
        var mine = new Asked(new Do());
        var game = Start(mine);
        Foe(game);
        Cast(game, spell);
        Assert.Contains(mine.Prompts, x => x.StartsWith(asked));
    }

    [Theory]
    [InlineData("Immortus, Master of Eternity", "{T}: Add {U} for each card you've drawn this turn. Spend this mana only to cast noncreature spells")]
    [InlineData("Mite Overseer", "{3}{W/P}: Create a 1/1 colorless phyrexian mite artifact creature token")]
    [InlineData("Gavel of the Righteous", "Equip {3} or remove a counter")]
    public void An_ability_is_offered_in_words(string card, string text)
    {
        var game = Start();
        var it = Put(game, card);
        Put(game, Creature("Mine", 2, 2), P0);
        game.Emit(new CountersChanged(it, "charge", 1));
        Pool(game, "{W}{W}{W}{W}{W}{W}");
        Assert.Contains(text, string.Join(" | ", Abilities(game, it).Select(x => x.Text)), StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("Old-Growth Troll", "{T}: Add {G}{G}")]
    [InlineData("Second City", "{3}, {T}, sacrifice this token: you gain 3 life and draw a card")]
    [InlineData("Nesting Dragon", "{R}: this token gets +1/+0 until end of turn")]
    [InlineData("Gemcutter Buccaneer", "{3}: attach it to target creature")]
    public void An_ability_in_quotation_marks_is_named_as_the_card_says_it(string card, string text)
    {
        var given = Named(card).Abilities.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).OfType<ActivatedAbility>().Select(x => Interpreter.Printed(x.Effect) ?? "{3}: " + Interpreter.Describe(x.Effect));
        Assert.Contains(given, x => x.Contains(text, StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData("Shimatsu the Bloodcloaked", 2)]
    [InlineData("Dracoplasm", 1)]
    public void What_devours_as_it_enters_is_not_among_what_it_may_eat(string card, int eaten)
    {
        var mine = new Asked(new Do());
        var game = Start(mine);
        Put(game, Creature("Mine", 2, 2), P0);
        Put(game, "Sol Ring");
        var it = Enter(game, card);
        Assert.Equal((Zone.Battlefield, eaten), (In(game, it), game.P0().Graveyard.Count));
        Assert.DoesNotContain(mine.Prompts, x => x.Contains(card));
    }
}
