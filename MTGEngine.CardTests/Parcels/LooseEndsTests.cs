using System.Collections.Immutable;
using MTGEngine.Agents.Heuristics;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of what the agents of the parcels saw in passing and left: loose ends of the rules engine.</summary>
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

    /// <summary>Answers as its <see cref="Do"/> does, but where a prompt has a part of <see cref="Picks"/> with the names there ("" for none, "no", a number); keeps what was asked.</summary>
    sealed class Mind(Do rest) : IDecisionMaker
    {
        public Do Rest => rest;

        public readonly List<Decision> Asked = [];

        public readonly Dictionary<string, string> Picks = [];

        /// <summary>What the next choices of targets and cards name, one after the other.</summary>
        public readonly Queue<string> Next = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Asked.Add(decision);
            if (decision is ChooseTargets next && Next.Count > 0)
                return Among(state, next, Next.Dequeue());
            foreach (var (part, pick) in Picks.Where(x => decision.Prompt.Contains(x.Key, StringComparison.OrdinalIgnoreCase)))
                switch (decision)
                {
                    case ChooseTargets targets: return Among(state, targets, pick);
                    case YesNo: return new DecisionResponse(Yes: pick != "no");
                    case ChooseNumber: return new DecisionResponse(Number: int.Parse(pick));
                    case ChooseOne one: return DecisionResponse.Choose(Math.Max(0, one.Options.FindIndex(x => x.Contains(pick, StringComparison.OrdinalIgnoreCase))));
                }
            return rest.Decide(state, decision);
        }

        static DecisionResponse Among(GameState state, ChooseTargets asked, string pick)
        {
            var names = pick.Split('|').ToList();
            return DecisionResponse.Of(asked.Candidates.Where(x => names.Contains(Name(state, x))).OrderBy(x => names.IndexOf(Name(state, x))).Take(asked.Max));
        }
    }

    static string Name(GameState state, TargetRef x) => x.IsPlayer ? "P" + x.Player.Value.Value : x.IsObject ? state.Object(x.Object.Value)?.Card.Name : null;

    static Game Start(out Mind mine, Do first = null, Do second = null) => Start(out mine, out _, first, second);

    static Game Start(out Mind mine, out Mind theirs, Do first = null, Do second = null)
    {
        (mine, theirs) = (new(first ?? new Do()), new(second ?? new Do()));
        var game = Start(mine, theirs);
        _agents.AddOrUpdate(game, [mine.Rest, theirs.Rest]);
        return game;
    }

    /// <summary>The names offered by the last choice of objects or players whose prompt has this part.</summary>
    static string Offered(Game game, Mind by, string part = "") =>
        by.Asked.OfType<ChooseTargets>().LastOrDefault(x => x.Prompt.Contains(part, StringComparison.OrdinalIgnoreCase)) is { } asked ? string.Join(",", asked.Candidates.Select(x => Name(game.State, x)).Order()) : null;

    static ObjectId Held(Game game, string card, PlayerId? owner = null) => Put(game, card, owner, Zone.Hand);

    /// <summary>The ways a card is offered to be cast with this mana floating.</summary>
    static List<CastSpell> Ways(Game game, ObjectId card, string mana, PlayerId? by = null)
    {
        Pool(game, mana, by);
        game.Emit(new PriorityGiven(by ?? P0));
        return [.. game.LegalActions(by ?? P0).OfType<CastSpell>().Where(x => x.Card == card)];
    }

    static void Lands(Game game, string names, PlayerId? of = null)
    {
        foreach (var name in names.Split(' ', StringSplitOptions.RemoveEmptyEntries)) Put(game, name, of);
    }

    [Theory]
    [InlineData("Victory Chimes", "A", 1, 0)]
    [InlineData("Victory Chimes", "B", 0, 1)]
    [InlineData("Spectral Searchlight", "B", 0, 1)]
    public void Victory_Chimes_adds_its_mana_for_a_player_of_your_choice(string card, string who, int mine, int theirs)
    {
        var game = Start(new Do(says: who));
        var it = Put(game, card);
        game.Take(Abilities(game, it).Single(), P0);
        Assert.Equal((mine, theirs, true), (game.P0().Pool.Total, game.P1().Pool.Total, Tapped(game, it)));
    }

    [Theory]
    [InlineData("Victory Chimes", "{1}", true)]
    [InlineData("Victory Chimes", "{C}", true)]
    [InlineData("Victory Chimes", "{R}", false)]
    [InlineData("Spectral Searchlight", "{R}", true)]
    public void Victory_Chimes_pays_for_its_controllers_spell(string card, string cost, bool pays)
    {
        var game = Start();
        var it = Put(game, card);
        var spell = Put(game, Thing("Trinket", cost, "Artifact"), P0, Zone.Hand);
        Assert.Equal(pays, Ways(game, spell, "").Count == 1);
        if (!pays) return;
        game.Take(Ways(game, spell, "")[0], P0);
        Settle(game);
        Assert.Equal((Zone.Battlefield, true), (In(game, spell), Tapped(game, it)));
    }

    [Theory]
    [InlineData("Distorting Wake", "{U}{U}{U}{4}", 2, 2)]
    [InlineData("Distorting Wake", "{U}{U}{U}{1}", 2, 1)]
    public void Distorting_Wake_has_no_x_beyond_the_permanents_there_are(string card, string mana, int there, int most)
    {
        var game = Start(out var you);
        for (var i = 0; i < there; i++) Foe(game, "Foe " + i);
        var it = Held(game, card);
        game.Take(Ways(game, it, mana)[0], P0);
        Settle(game);
        Assert.Equal(most, you.Asked.OfType<ChooseNumber>().Last().Max);
        Assert.Equal(most, Hand(game, P1));
    }

    [Theory]
    [InlineData("Baxter Building", "{R}{G}{W}{U}", "Forest Forest Forest Forest", true)]
    [InlineData("Baxter Building", "{R}{G}{W}{U}", "Forest Forest Forest", false)]
    [InlineData("Baxter Building", "{3}{R}", "Forest Forest Forest Forest", true)]
    [InlineData("Cascading Cataracts", "{R}{R}{W}{W}{U}", "Forest Forest Forest Forest Forest", true)]
    [InlineData("Cascading Cataracts", "{R}{R}{W}{W}{U}", "Forest Forest Forest Forest", false)]
    [InlineData("Celestial Prism", "{R}", "Forest Forest", true)]
    [InlineData("Celestial Prism", "{R}", "Forest", false)]
    [InlineData("Celestial Prism", "{R}{G}", "Forest Forest Forest", true)]
    public void A_mana_ability_that_costs_mana_is_counted_on_as_a_spell_is_paid_for(string source, string cost, string lands, bool castable)
    {
        var game = Start();
        var it = Put(game, source);
        Lands(game, lands);
        var spell = Put(game, Thing("Trinket", cost, "Artifact"), P0, Zone.Hand);
        Assert.Equal(castable, Ways(game, spell, "").Count == 1);
        if (!castable) return;
        game.Take(Ways(game, spell, "")[0], P0);
        Settle(game);
        Assert.Equal((Zone.Battlefield, true, 0), (In(game, spell), Tapped(game, it), game.P0().Pool.Total));
        Assert.True(game.State.Battlefield.Where(x => x.Card.IsLand).All(x => x.Tapped));
    }

    [Theory]
    [InlineData("Phyrexian Altar", "{R}", true)]
    [InlineData("Phyrexian Altar", "{R}{R}", false)]
    [InlineData("Rubble Rouser", "{R}", true)]
    [InlineData("Rubble Rouser", "{G}", false)]
    public void What_costs_a_creature_or_a_card_of_yours_is_spent_by_hand(string source, string cost, bool enough)
    {
        var game = Start(new Do("Fodder", says: "Red"));
        Put(game, Creature("Fodder"), source == "Rubble Rouser" ? P1 : P0);
        var it = Put(game, source);
        var dead = Dead(game, Creature("Bones"));
        var spell = Put(game, Thing("Trinket", cost, "Artifact"), P0, Zone.Hand);
        if (source == "Phyrexian Altar") Dies(game, dead);
        game.TapsForManaByHand = [P0];
        game.Take(Abilities(game, it).First(), P0);
        game.Emit(new PriorityGiven(P0));
        Assert.Equal(enough, game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == spell));
    }

    [Theory]
    [InlineData("{U}", "Plains", "{W/U}{U/B}", true)]
    [InlineData("{U}", "Plains", "{U/B}{W/U}", true)]
    [InlineData("{U}", "Swamp", "{W/U}{U/B}", true)]
    [InlineData("{U}", "Forest", "{W/U}{U/B}", false)]
    [InlineData("{U}{B}", "Plains Plains", "{W/U}{W/U}{U/B}{W/B}", true)]
    [InlineData("{U}{B}", "Plains Mountain", "{W/U}{W/U}{U/B}{W/B}", false)]
    [InlineData("{U}", "Plains Forest", "{W/U}{U/B}{1}", true)]
    public void Hybrid_symbols_are_paid_with_floating_mana_and_lands_together(string pool, string lands, string cost, bool pays)
    {
        var game = Start();
        Lands(game, lands);
        var spell = Put(game, Thing("Trinket", cost, "Artifact"), P0, Zone.Hand);
        Assert.Equal(pays, Ways(game, spell, pool).Count == 1);
        if (!pays) return;
        game.Take(Ways(game, spell, pool)[0], P0);
        Settle(game);
        Assert.Equal((Zone.Battlefield, 0, true), (In(game, spell), game.P0().Pool.Total, game.State.Battlefield.Where(x => x.Card.IsLand).All(x => x.Tapped)));
    }

    [Theory]
    [InlineData("Mystic Gate", "{C}{U}", "{W/B}{W/R}", true, 1)]
    [InlineData("Mystic Gate", "{U}{B}", "{U/B}{W/U}{U/B}", true)]
    [InlineData("Skycloud Expanse", "{U}{1}", "{R/B}{W/U}{U/R}", false)]
    [InlineData("Skycloud Expanse", "{U}{1}", "{W/B}{W/U}{U/R}", true)]
    public void Hybrid_symbols_are_paid_with_floating_mana_and_a_filter_together(string filter, string pool, string cost, bool pays, int left = 0)
    {
        var game = Start();
        Put(game, filter);
        var spell = Put(game, Thing("Trinket", cost, "Artifact"), P0, Zone.Hand);
        Assert.Equal(pays, Ways(game, spell, pool).Count == 1);
        if (!pays) return;
        game.Take(Ways(game, spell, pool)[0], P0);
        Settle(game);
        Assert.Equal((Zone.Battlefield, left), (In(game, spell), game.P0().Pool.Total));
    }

    [Theory]
    [InlineData("Great Hall of the Citadel", "Legend", true)]
    [InlineData("Great Hall of the Citadel", "Trinket", false)]
    [InlineData("Shimmering Grotto", "Trinket", true)]
    public void Mana_a_filter_makes_for_some_spells_alone_isnt_counted_on_for_another(string filter, string spell, bool pays)
    {
        var game = Start();
        Put(game, filter);
        Lands(game, "Forest Forest");
        var legend = Put(game, Thing("Legend", "{1}{R}", "Artifact") with { Supertypes = ["Legendary"] }, P0, Zone.Hand);
        var trinket = Put(game, Thing("Trinket", "{1}{R}", "Artifact"), P0, Zone.Hand);
        var it = spell == "Legend" ? legend : trinket;
        Assert.Equal(pays, Ways(game, it, "").Count == 1);
        if (!pays) return;
        game.Take(Ways(game, it, "")[0], P0);
        Settle(game);
        Assert.Equal(Zone.Battlefield, In(game, it));
    }

    [Theory]
    [InlineData("Fodder", 3)]
    [InlineData("Morsel", 1)]
    public void Nahiris_Sacrifice_has_its_x_from_what_is_sacrificed_though_it_is_cast_without_paying(string given, int damage)
    {
        var game = Start(out var you, new Do("Foe", number: damage));
        Put(game, "Omniscience");
        Put(game, Creature("Fodder", cost: "{2}{G}"), P0);
        Put(game, Creature("Morsel", cost: "{G}"), P0);
        var foe = Foe(game, "Foe", 9, 9);
        var it = Held(game, "Nahiri's Sacrifice");
        you.Next.Enqueue("Foe");
        you.Next.Enqueue(given);
        game.Take(Ways(game, it, "").Single(), P0);
        Settle(game);
        Assert.Equal((Zone.Graveyard, damage, Zone.Graveyard), (In(game, it), game.State.Object(foe).Damage, game.Find(given).Zone));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void Firestorm_cast_without_paying_its_mana_cost_burns_for_the_cards_discarded(int x)
    {
        var game = Start(new Do("Foe|P1", number: x));
        Put(game, "Omniscience");
        var foe = Foe(game, "Foe", 9, 9);
        var it = Held(game, "Firestorm");
        for (var i = 0; i < 2; i++) Held(game, "Lightning Bolt");
        game.Take(Ways(game, it, "").Single(), P0);
        Settle(game);
        Assert.Equal((Zone.Graveyard, 2 - x, x, 20 - x), (In(game, it), game.P0().Hand.Count, game.State.Object(foe).Damage, Life(game, P1)));
    }

    [Theory]
    [InlineData("", false, 0, 0)]
    [InlineData("{1}", false, 0, 0)]
    [InlineData("{2}", true, 1, 0)]
    [InlineData("{3}", true, 1, 1)]
    public void Three_Steps_Ahead_cast_without_paying_its_mana_cost_still_costs_its_steps(string mana, bool offered, int cards, int left)
    {
        var game = Start(new Do(says: "draw", number: 1));
        Put(game, "Omniscience");
        var it = Held(game, "Three Steps Ahead");
        Assert.Equal(offered, Ways(game, it, mana).Count > 0);
        if (!offered) return;
        game.Take(Ways(game, it, mana)[0], P0);
        Settle(game);
        Assert.Equal((Zone.Graveyard, cards, left), (In(game, it), Hand(game), game.P0().Pool.Total));
    }

    [Theory]
    [InlineData("{3}{W}{R}{R}", false, 20, 6)]
    [InlineData("{4}{B}{B}", true, 20, 6)]
    [InlineData("{4}{B}", false, 18, 4)]
    [InlineData("{4}{B}", true, 18, 6)]
    [InlineData("{4}", true, 16, 4)]
    public void Vraska_Betrayals_Sting_counts_only_her_own_Phyrexian_symbols(string mana, bool krrik, int life, int loyalty)
    {
        var game = Start();
        if (krrik) Put(game, "K'rrik, Son of Yawgmoth");
        var it = Held(game, "Vraska, Betrayal's Sting");
        if (!mana.Contains("B") && !krrik)
        {
            Assert.Empty(Ways(game, it, mana));
            return;
        }
        game.Take(Ways(game, it, mana)[0], P0);
        Settle(game);
        Assert.Equal((Zone.Battlefield, life, loyalty), (In(game, it), Life(game), Counters(game, it, "loyalty")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Swarm_Intelligence_copies_a_countered_spell_with_the_targets_it_last_had(bool changed)
    {
        var game = Start(out var you, new Do("First"));
        Put(game, "Swarm Intelligence");
        var (first, second) = (Foe(game, "First", 4, 4), Foe(game, "Second", 4, 4));
        you.Picks["you may choose new targets"] = "no";
        Cast(game, "Lightning Bolt", settle: false);
        game.CheckStateAndTriggers();
        Assert.Equal(2, game.State.Stack.Count);
        if (changed)
        {
            you.Next.Enqueue("Lightning Bolt");
            you.Next.Enqueue("Second");
            Cast(game, "Redirect", settle: false);
            you.Picks.Clear();
            ResolveTop(game);
        }
        Put(game, "Counterspell", P1, Zone.Hand);
        you.Picks["new targets"] = "no";
        var counter = game.Find("Counterspell").Id;
        Mana(game, 4, P1);
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == counter), P1);
        ResolveTop(game);
        Assert.Equal(Zone.Graveyard, game.Find("Lightning Bolt").Zone);
        Settle(game);
        Assert.Equal(changed ? (0, 3) : (3, 0), (game.State.Object(first).Damage, game.State.Object(second).Damage));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Swooping_Pteranodon_picks_its_land_as_the_creature_falls(bool gone)
    {
        var game = Start(out var you, new Do("Foe"));
        var foe = Foe(game, "Foe", 4, 4);
        var (early, late) = (Put(game, "Forest"), default(ObjectId));
        Cast(game, "Swooping Pteranodon");
        Assert.DoesNotContain("Forest", you.Asked.OfType<ChooseTargets>().SelectMany(x => x.Candidates).Select(x => Name(game.State, x)));
        Assert.Equal(P0, game.State.Object(foe).Controller);
        late = Put(game, "Mountain");
        if (gone) game.MoveToZone(early, Zone.Graveyard);
        you.Next.Enqueue("Mountain");
        game.Emit(new StepBegan(Step.End, P0));
        game.CheckStateAndTriggers();
        Assert.Single(game.State.Stack);
        Assert.Contains(game.State.Stack[0].Targets, x => x.Object == late);
        Settle(game);
        Assert.Equal(3, game.State.Object(foe).Damage);
    }

    [Theory]
    [InlineData(2, 1, 1, Zone.Battlefield)]
    [InlineData(2, 5, 5, Zone.Graveyard)]
    [InlineData(3, 3, 3, Zone.Graveyard)]
    public void Magma_Pummeler_deals_all_that_was_prevented(int x, int dealt, int passedOn, Zone ends)
    {
        var game = Start(new Do("P1", number: x));
        var it = Held(game, "Magma Pummeler");
        game.Take(Ways(game, it, "{R}{R}{" + 2 * x + "}")[0], P0);
        Settle(game);
        Assert.Equal(x, Counters(game, it));
        Hit(game, Foe(game), it, dealt);
        Assert.Equal((20 - passedOn, ends), (Life(game, P1), In(game, it)));
        if (ends == Zone.Battlefield) Assert.Equal((x - dealt, 0), (Counters(game, it), game.State.Object(it).Damage));
    }

    [Theory]
    [InlineData("Blaze", "{R}{3}", 3)]
    [InlineData("Blaze", "{R}{5}", 5)]
    [InlineData("Blaze", "{R}{2}", null)]
    [InlineData("Lava Axe", "{R}{4}", 5)]
    [InlineData("Lightning Bolt", "{R}{4}", null)]
    public void Glarb_casts_a_spell_with_x_from_the_library_for_an_x_that_makes_it_worth_four(string card, string mana, int? damage)
    {
        var game = Start(out var you, new Do("P1"));
        Put(game, "Glarb, Calamity's Augur");
        var top = Top(game, card);
        Assert.Equal(damage is not null, Ways(game, top, mana).Count > 0);
        if (damage is null) return;
        game.Take(Ways(game, top, mana)[0], P0);
        Settle(game);
        Assert.Equal((20 - damage, Zone.Graveyard), (Life(game, P1), In(game, top)));
        if (you.Asked.OfType<ChooseNumber>().LastOrDefault() is { } asked) Assert.Equal(3, asked.Min);
    }

    [Fact]
    public void The_trigger_Darettis_emblem_sets_up_is_named_for_it()
    {
        var game = Start();
        var it = Put(game, "Daretti, Scrap Savant");
        Count(game, it, "loyalty", 10);
        game.Take(Abilities(game, it).First(x => x.Text.StartsWith("[−10]") || x.Text.StartsWith("[-10]")), P0);
        Settle(game);
        var box = Put(game, Thing("Box", "{2}", "Artifact"), P0);
        Dies(game, box);
        Assert.Equal(Zone.Graveyard, In(game, box));
        Trigger(game, Step.End);
        Assert.Contains("Daretti, Scrap Savant", game.State.Stack.Single().Description);
        Settle(game);
        Assert.Equal(Zone.Battlefield, In(game, box));
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 3)]
    [InlineData(3, 6)]
    public void Full_Flowering_populates_one_time_after_another(int x, int gained)
    {
        var game = Start(new Do("Soul Warden", number: x));
        var warden = Put(game, "Soul Warden");
        Cast(game, "Cackling Counterpart");
        game.MoveToZone(warden, Zone.Exile);
        var life = Life(game);
        Cast(game, "Full Flowering");
        // (The first token sees every copy come, each copy those after it.)
        Assert.Equal((1 + x, life + gained), (On(game, "Soul Warden"), Life(game)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Goblin_Artisans_leave_alone_what_another_of_them_aims_at(bool named)
    {
        var game = Start(new Do("Rock"));
        var (it, twin) = (Put(game, named ? "Goblin Artisans" : "Fire-Belly Changeling"), Put(game, "Goblin Artisans"));
        Put(game, "Vedalken Orrery");
        Cast(game, Thing("Rock", "{3}", "Artifact"), settle: false);
        Mana(game);
        if (named) game.Take(Abilities(game, it).First(), P0);
        Assert.Equal(named, Abilities(game, twin).Count == 0);
        if (!named) return;
        Cast(game, Thing("Pebble", "{1}", "Artifact"), settle: false);
        Assert.Single(Abilities(game, twin));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Osteomancer_Adepts_permission_stays_for_the_turn_without_it(bool gone)
    {
        var game = Start();
        var it = Put(game, "Osteomancer Adept");
        var bear = Dead(game, Bear);
        for (var i = 0; i < 3; i++) Dead(game, Thing("Scrap " + i, "{9}", "Artifact"));
        Assert.False(CanCast(game, bear));
        Use(game, it);
        if (gone) game.MoveToZone(it, Zone.Exile);
        Assert.True(CanCast(game, bear));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == bear), P0);
        Settle(game);
        Assert.Equal((Zone.Battlefield, 1, 0), (In(game, bear), Counters(game, bear, "finality"), game.P0().Graveyard.Count));
        Dies(game, bear);
        Assert.Equal(Zone.Exile, In(game, bear));
        var other = Dead(game, Bear);
        for (var i = 0; i < 3; i++) Dead(game, Thing("Scrap " + i, "{9}", "Artifact"));
        Assert.True(CanCast(game, other));
        Next(game, P1);
        Next(game, P0);
        Assert.False(CanCast(game, other));
    }

    [Theory]
    [InlineData("Red", "White Knight", Zone.Graveyard)]
    [InlineData("Red", "Black Knight", Zone.Graveyard)]
    [InlineData("Black", "Black Knight", Zone.Battlefield)]
    public void Swirl_the_Mists_has_changed_the_words_of_a_spell_as_its_target_is_chosen(string word, string foe, Zone ends)
    {
        var game = Start(new Do(foe, says: word));
        var knight = Put(game, foe == "Black Knight" ? "Black Knight" : "White Knight", P1);
        Enter(game, "Swirl the Mists");
        var doom = Held(game, "Doom Blade");
        var offered = Ways(game, doom, "{1}{B}").Count > 0;
        Assert.Equal(ends == Zone.Graveyard, offered);
        if (!offered) return;
        game.Take(Ways(game, doom, "{1}{B}")[0], P0);
        Settle(game);
        Assert.Equal(ends, In(game, knight));
    }

    /// <summary>The bot, which takes the step that destroys and chooses everything else itself.</summary>
    sealed class Destroying(HeuristicAgent bot) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseOne one && one.Options.FindIndex(x => x.Contains("destroy", StringComparison.OrdinalIgnoreCase)) is >= 0 and var step ? DecisionResponse.Choose(step) : bot.Decide(state, decision);
    }

    [Theory]
    [InlineData("Serra Angel", 6, "Foe")]
    [InlineData("Baneslayer Angel", 6, "Foe")]
    [InlineData("Baneslayer Angel", 2, "Baneslayer Angel")]
    public void The_bot_aims_Getaway_Glamer_at_a_creature_it_destroys(string angel, int power, string dies)
    {
        var game = Start(new Destroying(new HeuristicAgent(1)));
        var theirs = new[] { Put(game, angel, P1), Foe(game, power: power, toughness: 1) };
        var it = Held(game, "Getaway Glamer");
        game.Take(Ways(game, it, "{W}{2}")[0], P0);
        Settle(game);
        Assert.Equal([dies], theirs.Where(x => In(game, x) == Zone.Graveyard).Select(x => game.State.Object(x).Card.Name));
    }

    [Fact]
    public void Chandra_Hopes_Beacon_gives_a_spell_of_each_five_she_exiled()
    {
        var game = Start(new Do("P1"));
        var it = Put(game, "Chandra, Hope's Beacon");
        Count(game, it, "loyalty", 5);
        ObjectId[] Five(string name) { var five = Enumerable.Range(0, 5).Select(_ => Top(game, name)).ToArray(); Use(game, it, "exile the top five"); return five; }
        var bolts = Five("Lava Spike");
        Next(game, P1);
        Next(game, P0);
        var axes = Five("Lava Axe");
        Assert.All(bolts.Concat(axes), x => Assert.Equal(Zone.Exile, In(game, x)));
        Assert.True(CanCast(game, bolts[0]) && CanCast(game, axes[0]));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == axes[0]), P0);
        Settle(game);
        Assert.False(CanCast(game, axes[1]));
        Assert.True(CanCast(game, bolts[0]));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == bolts[0]), P0);
        Settle(game);
        Assert.False(CanCast(game, bolts[1]));
    }
}
