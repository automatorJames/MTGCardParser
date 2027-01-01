using System.Collections.Immutable;
using MTGEngine.Agents;
using MTGEngine.Agents.Heuristics;
using MTGEngine.Agents.Search;

namespace MTGEngine.CardTests.Parcels;

/// <summary>The last loose ends of the card parcels, and the siblings of mended cards that had been named and not played.</summary>
public sealed class ParcelR13Tests : CardPlay
{
    static ObjectId Foe(Game game, string name = "Foe", int power = 2, int toughness = 2) => Put(game, Creature(name, power, toughness), P1);

    static ObjectId Mine(Game game, string name = "Mine", int power = 2, int toughness = 2) => Put(game, Creature(name, power, toughness), P0);

    /// <summary>Casts a made up spell of a cost with nothing floating, if it is offered.</summary>
    static bool Spends(Game game, string cost)
    {
        Pool(game, "");
        var spell = Put(game, Thing("Spell", cost, "Artifact"), P0, Zone.Hand);
        game.Emit(new PriorityGiven(P0));
        if (game.LegalActions(P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == spell) is not { } cast)
            return false;
        game.Take(cast, P0);
        Settle(game);
        Assert.Equal(Zone.Battlefield, In(game, spell));
        return true;
    }

    // ---- Mana a trigger adds as a land is tapped ----

    [Theory]
    [InlineData("Regal Behemoth", "{G}{W}", true)]
    [InlineData("Regal Behemoth", "{U}{B}", false)]
    [InlineData("Regal Behemoth", "{1}{G}", true)]
    [InlineData("Regal Behemoth", "{2}{G}", false)]
    [InlineData("Regal Behemoth, no monarch", "{G}", true)]
    [InlineData("Regal Behemoth, no monarch", "{1}{G}", false)]
    [InlineData("Fertile Ground", "{U}", true)]
    [InlineData("Fertile Ground", "{U}{U}", false)]
    [InlineData("Trace of Abundance", "{U}{G}", true)]
    [InlineData("Verdant Haven", "{2}", true)]
    [InlineData("Dawn's Reflection", "{W}{U}{G}", true)]
    [InlineData("Dawn's Reflection", "{W}{W}{G}", true)]
    [InlineData("Dawn's Reflection", "{W}{W}{U}", false)]
    [InlineData("Market Festival", "{1}{W}{U}", true)]
    [InlineData("Market Festival", "{2}{W}{U}", false)]
    [InlineData("Elvish Guidance", "{G}{G}{G}", true)]
    [InlineData("Elvish Guidance", "{1}{G}{G}{G}", false)]
    [InlineData("Barbflare Gremlin", "{G}", true)]
    [InlineData("Barbflare Gremlin", "{G}{G}", false)]
    [InlineData("Barbflare Gremlin, tapped", "{G}{G}", true)]
    [InlineData("Barbflare Gremlin, tapped", "{G}{W}", false)]
    public void The_mana_added_as_a_land_is_tapped_pays_for_a_spell(string card, string cost, bool castable)
    {
        var asked = new Asked(new Do());
        var game = Start(asked);
        var name = card.Split(',')[0];
        var land = Put(game, "Forest");
        var it = Put(game, name);
        if (!Now(game, it).IsCreature) game.Emit(new Attached(it, land));
        Settle(game);
        Assert.Equal(name == "Regal Behemoth" ? P0 : null, game.State.Monarch);
        if (card.EndsWith("no monarch")) game.Emit(new BecameMonarch(P1));
        if (card.EndsWith("tapped")) game.Emit(new Tapped(it));
        for (var i = 0; i < 2; i++) Put(game, Creature("Elf", type: "Elf"), i == 0 ? P0 : P1);
        asked.Prompts.Clear();
        Assert.Equal(castable, Spends(game, cost));
        Assert.Equal(castable, Tapped(game, land));
        var left = castable && cost == "{U}" ? 1 : 0;
        Assert.Equal((left, left), (game.P0().Pool.Total, game.P0().Pool.Of(Color.Green)));
        Assert.Empty(asked.Prompts);
    }

    [Theory]
    [InlineData(3, true)]
    [InlineData(2, false)]
    public void Rikala_Homarid_King_s_third_tide_counter_pays_for_a_spell(int tide, bool castable)
    {
        var game = Start();
        var it = Put(game, "Rikala, Homarid King");
        Count(game, it, "tide", tide);
        Put(game, "Island");
        Assert.Equal(castable, Spends(game, "{U}{U}"));
    }

    [Theory]
    [InlineData("{W}{R}", true)]
    [InlineData("{U}{W}", true)]
    [InlineData("{W}{B}", false)]
    public void Fertile_Ground_on_a_land_of_two_colors_pays_whichever_is_left(string cost, bool castable)
    {
        var game = Start();
        game.Emit(new Attached(Put(game, "Fertile Ground"), Put(game, "Volcanic Island")));
        Assert.Equal(castable, Spends(game, cost));
    }

    [Theory]
    [InlineData("{W}{U}{G}", true, 0)]
    [InlineData("{W}{U}{B}", false, 0)]
    [InlineData("{G}{G}", true, 1)]
    [InlineData("{G}", true, 2)]
    public void What_two_Regal_Behemoths_add_and_the_spell_does_not_need_is_of_the_color_its_player_says(string cost, bool castable, int left)
    {
        var asked = new Asked(new Do(says: "Blue"));
        var game = Start(asked);
        Put(game, "Regal Behemoth");
        Put(game, "Regal Behemoth");
        Settle(game);
        Put(game, "Forest");
        asked.Prompts.Clear();
        Assert.Equal(castable, Spends(game, cost));
        Assert.Equal((left, left, left), (game.P0().Pool.Total, game.P0().Pool.Of(Color.Blue), asked.Prompts.Count));
    }

    // ---- What met in combat, as it was then ----

    [Theory]
    [InlineData("Zombie", "Goblin", false, true)]
    [InlineData("Zombie", "Goblin", true, true)]
    [InlineData("Goblin", "Zombie", false, false)]
    [InlineData("Goblin", "Zombie", true, false)]
    public void Time_to_Reflect_asks_who_was_a_Zombie_as_they_met(string then, string later, bool dies, bool may)
    {
        var game = Start(new Do("Dead|Met", says: later));
        var crafter = Put(game, "Imagecrafter");
        var (dead, met) = (Put(game, Creature("Dead", 2, 2, then), P0), Foe(game, "Met", 0, 9));
        Fight(game, [dead], (met, dead));
        Begin(game, Step.Main2);
        var spell = Put(game, "Time to Reflect", P0, Zone.Hand);
        Assert.Equal(may, Castable(game, spell, "{W}"));
        Use(game, crafter);
        Assert.Equal([later], Now(game, dead).Subtypes);
        if (dies) Dies(game, dead);
        Assert.Equal(may, Castable(game, spell, "{W}"));
        if (!may) return;
        Play(game, "Time to Reflect", "{W}");
        Assert.Equal(Zone.Exile, In(game, met));
        Next(game, P1);
        Assert.False(Castable(game, spell, "{W}"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void You_Cannot_Pass_asks_who_was_legendary_as_they_met(bool legendary)
    {
        var game = Start(new Do("Met"));
        var (king, met) = (Mine(game, "King", 0, 9), Foe(game, "Met", 0, 9));
        var spell = Put(game, "You Cannot Pass!", P0, Zone.Hand);
        var leyline = legendary ? Put(game, "Leyline of Singularity") : default;
        Fight(game, [met, king], (met, king));
        Begin(game, Step.Main2);
        if (legendary) game.MoveToZone(leyline, Zone.Graveyard); else Put(game, "Leyline of Singularity");
        Assert.Equal(!legendary, Now(game, king).Supertypes.Contains("Legendary"));
        Assert.Equal(legendary, Castable(game, spell, "{W}"));
        if (!legendary) return;
        Play(game, "You Cannot Pass!", "{W}");
        Assert.Equal("Graveyard,Battlefield", Zones(game, met, king));
    }

    [Theory]
    [InlineData("{U}", "Aphotic Wisps", true)]
    [InlineData("{B}", "Cerulean Wisps", false)]
    public void Sea_Troll_asks_what_color_it_met_as_they_met(string cost, string wisps, bool may)
    {
        var game = Start(new Do("Foe"));
        var (troll, foe) = (Put(game, "Sea Troll"), Put(game, Creature("Foe", 0, 9, cost: cost), P1));
        Fight(game, [troll], (foe, troll));
        Assert.Equal(may, Offered(game, troll, "{U}"));
        Begin(game, Step.Main2);
        Cast(game, wisps);
        Assert.Equal([may ? Color.Black : Color.Blue], Now(game, foe).Colors);
        Assert.Equal(may, Offered(game, troll, "{U}"));
    }

    // ---- Leonin Arbiter: a special action ----

    static List<IgnoreSearchTax> Taxes(Game game, string mana, PlayerId? by = null)
    {
        Pool(game, mana, by);
        game.Emit(new PriorityGiven(by ?? P0));
        return [.. game.LegalActions(by ?? P0).OfType<IgnoreSearchTax>()];
    }

    /// <summary>Demonic Tutor cast for exactly its mana, with so much more floating: whether it found a card.</summary>
    static bool Finds(Game game, string more = "")
    {
        Pool(game, "{1}{B}" + more);
        var (tutor, before) = (Put(game, "Demonic Tutor", P0, Zone.Hand), Hand(game));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == tutor), P0);
        Settle(game);
        return Hand(game) == before;
    }

    [Fact]
    public void Leonin_Arbiter_is_ignored_for_the_turn_by_who_pays_at_any_priority()
    {
        var asked = new Asked(new Do());
        var game = Start(asked, new Do("P0"));
        var it = Put(game, "Leonin Arbiter", P1);
        Assert.Empty(Taxes(game, "{1}"));
        Assert.False(Finds(game));
        // In answer to a spell, without the stack.
        var bolt = Cast(game, "Lightning Bolt", P1, settle: false);
        var tax = Assert.Single(Taxes(game, "{2}"));
        Assert.Equal(it, tax.Source);
        game.Take(tax, P0);
        Assert.Equal((0, 1, Zone.Stack), (game.P0().Pool.Total, game.State.Stack.Count, In(game, bolt)));
        Assert.Empty(Taxes(game, "{2}"));
        Assert.Single(Taxes(game, "{2}", P1));
        Settle(game);
        asked.Prompts.Clear();
        Assert.True(Finds(game));
        Assert.True(Finds(game, "{2}"));
        Assert.DoesNotContain(asked.Prompts, x => x.Contains("ignore"));
        Next(game, P1);
        Assert.Single(Taxes(game, "{2}"));
        Next(game, P0);
        Assert.False(Finds(game));
    }

    [Fact]
    public void Two_Leonin_Arbiters_want_two_payments_and_the_one_left_is_asked_about_as_the_search_comes()
    {
        var asked = new Asked(new Do());
        var game = Start(asked);
        Put(game, "Leonin Arbiter"); Put(game, "Leonin Arbiter", P1);
        Assert.Equal(2, Taxes(game, "{2}").Count);
        game.Take(Taxes(game, "{2}")[0], P0);
        Assert.Single(Taxes(game, "{2}"));
        Assert.False(Finds(game));
        asked.Prompts.Clear();
        Assert.True(Finds(game, "{2}"));
        Assert.Single(asked.Prompts, x => x.Contains("ignore Leonin Arbiter"));
        Assert.Empty(Taxes(game, "{2}"));
    }

    [Theory]
    [InlineData("heuristic")]
    [InlineData("restrained")]
    [InlineData("search")]
    [InlineData("tree")]
    public void The_computer_does_not_pay_Leonin_Arbiter_for_nothing_but_pays_as_it_searches(string kind)
    {
        var game = Start(Bot(kind));
        Put(game, "Leonin Arbiter", P1);
        for (var i = 0; i < 4; i++) Put(game, "Swamp");
        game.Emit(new PriorityGiven(P0));
        var options = game.LegalActions(P0).ToImmutableList();
        Assert.Contains(options, x => x is IgnoreSearchTax);
        Assert.IsNotType<IgnoreSearchTax>(options[Bot(kind).Decide(game.State, new ChooseAction(P0, options)).Index]);
        Assert.True(Finds(game));
    }

    [Theory]
    [InlineData(0, "P0")]
    [InlineData(-1, "P1")]
    [InlineData(-2, "P1")]
    public void Grishnakh_measures_by_the_Army_as_it_last_was_where_it_has_died(int shrunk, string whose)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        Cast(game, "Grishnákh, Brash Instigator", settle: false);
        ResolveTop(game);
        ResolveTop(game);
        Assert.Equal([TargetRef.Of(foe)], Assert.Single(game.State.Stack).Targets);
        var army = Assert.Single(Tokens(game)).Id;
        if (shrunk != 0) game.Emit(new CountersChanged(army, "+1/+1", shrunk));
        if (shrunk == -2) game.CheckStateAndTriggers(); else game.MoveToZone(army, Zone.Graveyard);
        Assert.Empty(Tokens(game));
        Settle(game);
        Assert.Equal(whose, "P" + game.State.Object(foe).Controller.Value);
    }

    [Fact]
    public void Triskelavite_says_what_its_ability_does()
    {
        var game = Start();
        var it = Play(game, "Triskelavus", "{7}");
        Pay(game, it, "{1}");
        Assert.Equal("Sacrifice this token: This token deals 1 damage to any target", Assert.Single(Abilities(game, Assert.Single(Tokens(game)).Id, P0)).Text);
    }

    // ---- Equinox and the computer ----

    [Theory]
    [InlineData("heuristic", "Shock", false)]
    [InlineData("heuristic", "Stone Rain", true)]
    [InlineData("restrained", "Shock", false)]
    [InlineData("restrained", "Stone Rain", true)]
    [InlineData("restrained", "Stone Rain|Shock", true)]
    [InlineData("search", "Shock", false)]
    [InlineData("search", "Stone Rain", true)]
    [InlineData("search", "Stone Rain|Shock", true)]
    [InlineData("tree", "Shock", false)]
    [InlineData("tree", "Stone Rain", true)]
    public void The_computer_taps_Equinox_s_land_for_a_spell_that_would_destroy_a_land_of_its_own_alone(string kind, string spells, bool taps)
    {
        var bot = Bot(kind);
        var game = Start(bot, new Do("Forest|P0"));
        var (land, mine) = (Put(game, "Island"), Put(game, "Forest"));
        var aura = Put(game, "Equinox");
        game.Emit(new Attached(aura, land));
        game.Emit(new Tapped(mine));
        for (var i = 0; i < 3; i++) Put(game, "Mountain", P1);
        Next(game, P1);
        var cast = spells.Split('|').Select(x => Cast(game, x, P1, settle: false)).ToArray();
        game.Emit(new PoolEmptied(P1));
        game.Emit(new PriorityGiven(P0));
        var options = game.LegalActions(P0).ToImmutableList();
        Assert.Contains(options, x => x is ActivateAbility a && a.Source == land);
        var chosen = options[bot.Decide(game.State, new ChooseAction(P0, options)).Index];
        Assert.Equal(taps, chosen is ActivateAbility { Source: var used } && used == land);
        if (!taps) return;
        game.Take(chosen, P0);
        Settle(game);
        Assert.Equal((Zone.Battlefield, Zone.Graveyard), (In(game, mine), In(game, cast[0])));
    }

    static IDecisionMaker Bot(string kind) => kind switch
    {
        "heuristic" => new HeuristicAgent(1),
        "restrained" => new HeuristicAgent(1, restrain: true),
        "tree" => new TreeSearchAgent(new HeuristicAgent(1), new TreeSearchOptions(Iterations: 16, Horizon: 1, Seed: 1)),
        _ => new SearchAgent(new HeuristicAgent(1, restrain: true), new SearchOptions(Rollouts: 8, Horizon: 1, Seed: 1, Parallelism: 1, RolloutPolicy: s => new HeuristicAgent(s))),
    };

    // ---- Siblings of mended cards ----

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static string Lives(Game game) => $"{Life(game)}:{Life(game, P1)}";

    [Theory]
    [InlineData(false, false, "Battlefield")]
    [InlineData(true, false, "Graveyard")]
    [InlineData(true, true, "Battlefield")]
    public void Glyph_of_Reincarnation_gives_nothing_back_for_what_was_exiled_in_place_of_dying(bool kalitas, bool token, string old)
    {
        var game = Start(new Do("Brick|Old"));
        var wall = Put(game, Creature("Brick", 0, 9, "Wall"), P0);
        if (kalitas) Put(game, "Kalitas, Traitor of Ghet");
        var (foe, buried) = (Foe(game), Put(game, Creature("Old", 5, 5), P1, Zone.Graveyard));
        if (token) foe = Put(game, "Raise the Alarm", P1, Zone.Hand) is var alarm ? TokenOf(game, alarm) : foe;
        Next(game, P1);
        Attack(game, foe);
        Block(game, (wall, foe));
        game.Emit(new StepBegan(Step.EndCombat, P1));
        game.Emit(new CombatEnded());
        Begin(game, Step.Main2, P1);
        Cast(game, "Glyph of Reincarnation");
        Assert.Equal((old, token ? 0 : kalitas ? 1 : 0), (In(game, buried).ToString(), Tokens(game).Count));
        if (!token) Assert.Equal(kalitas ? Zone.Exile : Zone.Graveyard, In(game, foe));
    }

    static ObjectId TokenOf(Game game, ObjectId alarm)
    {
        Mana(game, 4, P1);
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == alarm), P1);
        Settle(game);
        return Tokens(game, P1)[0].Id;
    }

    [Theory]
    [InlineData(1, true, false)]
    [InlineData(2, true, true)]
    [InlineData(2, false, false)]
    public void Sorrow_s_Path_wants_two_blockers_of_an_opponent(int blockers, bool theirs, bool may)
    {
        var game = Start();
        var it = Put(game, "Sorrow's Path");
        var (attacking, blocking) = theirs ? (P0, P1) : (P1, P0);
        var all = Enumerable.Range(0, 2).Select(i => (Attacker: Put(game, Creature("A" + i, 1, 5), attacking), Blocker: Put(game, Creature("B" + i, 1, 5), blocking))).ToArray();
        if (!theirs) Next(game, P1);
        Attack(game, [.. all.Select(x => x.Attacker)]);
        Block(game, [.. all.Take(blockers).Select(x => (x.Blocker, x.Attacker))]);
        Assert.Equal(may, Offered(game, it));
    }

    [Theory]
    [InlineData("Delif's Cone", "")]
    [InlineData("Delif's Cube", "{2}")]
    public void Delif_s_Cone_and_Delif_s_Cube_watch_the_creature_aimed_at_and_for_this_turn_alone(string card, string mana)
    {
        var game = Start(new Do("Mine"));
        var it = Put(game, card);
        var (mine, other, wall) = (Mine(game), Mine(game, "Other", 3, 3), Foe(game, "Wall", 0, 9));
        string Told() => $"{Lives(game)} {(In(game, it) == Zone.Battlefield ? Counters(game, it, "cube") : 0)}";
        Pay(game, it, mana + "{T}");
        Fight(game, [mine, other], (wall, mine));
        Assert.Equal(("20:17 0", 2), (Told(), Damage(game, wall)));
        Next(game, P0);
        game.Emit(new Untapped(mine));
        Fight(game, [mine]);
        Assert.Equal("20:15 0", Told());
        if (card == "Delif's Cone") return;
        Next(game, P0);
        foreach (var x in new[] { it, mine, other }) game.Emit(new Untapped(x));
        Pay(game, it, mana + "{T}");
        Fight(game, [mine, other]);
        Assert.Equal("20:12 1", Told());
    }

    [Fact]
    public void Paladin_of_Prahv_s_forecast_watches_the_creature_aimed_at_and_for_this_turn_alone()
    {
        var game = Start(new Do("Mine"));
        var (hand, mine, other) = (Put(game, "Paladin of Prahv", P0, Zone.Hand), Mine(game), Foe(game, "Other"));
        Begin(game, Step.Upkeep);
        Pay(game, hand, "{1}{W}");
        Hit(game, other, P1, 3);
        Assert.Equal("20:17", Lives(game));
        Hit(game, mine, P1, 2);
        Hit(game, mine, other, 1);
        Hit(game, other, P1, 1);
        Assert.Equal("23:14", Lives(game));
        Next(game, P1);
        Hit(game, mine, P1, 2);
        Assert.Equal("23:12", Lives(game));
    }

    [Theory]
    [InlineData("Hail Storm", "19:20")]
    [InlineData("Wildfire Howl", "20:20")]
    public void Hail_Storm_and_Wildfire_Howl_deal_their_two_parts_to_a_creature_at_once(string card, string lives)
    {
        var game = Start(new Do("Ripjaw Raptor"));
        var (raptor, mine) = (Put(game, "Ripjaw Raptor"), Mine(game, "Mine", 3, 3));
        if (card == "Hail Storm") Attack(game, raptor);
        Cast(game, card);
        Assert.Equal((3, 1, lives), (Damage(game, raptor), game.Log.OfType<DamageDealt>().Count(x => x.Target.Object == raptor), Lives(game)));
        Assert.Equal((card == "Hail Storm" ? 1 : 2, 1), (Damage(game, mine), Hand(game)));
    }

    [Theory]
    [InlineData("Holy Strength", "Battlefield", "Battlefield")]
    [InlineData("Holy Strength alone", "Hand", "Battlefield")]
    [InlineData("Clone", "Battlefield", "Battlefield")]
    [InlineData("Clone first", "Graveyard", "Battlefield")]
    public void Hypergenesis_puts_one_permanent_after_another(string what, string zone, string theirs)
    {
        var game = Start(new Do(what == "Clone first" ? "Clone|Test Bear" : "Test Bear"), new Do("none", yes: what != "Holy Strength alone"));
        var alone = what.EndsWith("alone");
        var name = what.Replace(" alone", "").Replace(" first", "");
        var it = Put(game, name, P0, Zone.Hand);
        if (!alone) Put(game, Bear, P0, Zone.Hand);
        var foe = what.StartsWith("Clone") ? Put(game, Creature("Giant", 5, 5), P1, Zone.Hand) : default;
        var spell = Put(game, "Hypergenesis", P0, Zone.Exile);
        game.Emit(new PermissionGranted(new PlayPermission(spell, P0, game.State.Object(spell).ZoneChangeCount, game.State.Turn, Free: true)));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        Settle(game);
        Assert.Equal(zone, In(game, it).ToString());
        if (foe != default) Assert.Equal(theirs, In(game, foe).ToString());
        if (what == "Clone") Assert.Equal(2, On(game, "Test Bear"));
        if (what == "Holy Strength") Assert.Equal("Test Bear", game.State.Object(game.State.Object(it).AttachedTo.Value).Card.Name);
    }

    [Theory]
    [InlineData("Eureka")]
    [InlineData("Thieves' Auction")]
    public void A_Clone_put_in_by_Eureka_or_Thieves_Auction_copies_what_was_put_in_before_it(string card)
    {
        var game = Start(new Do("Ox"), new Do("Clone|Ox"));
        var zone = card == "Eureka" ? Zone.Hand : Zone.Battlefield;
        var ox = Put(game, Creature("Ox", 5, 4), P0, zone);
        var clone = Put(game, "Clone", P1, zone);
        Cast(game, card);
        Assert.Equal(("Battlefield,Battlefield", "5/4", P1), (Zones(game, ox, clone), PT(game, clone), game.State.Object(clone).Controller));
    }

    [Fact]
    public void Hypergenesis_lets_a_Soul_Warden_hear_what_comes_after_it_alone()
    {
        var game = Start(new Do("One|Two"));
        foreach (var name in new[] { "One", "Two" }) Put(game, Creature(name), P0, Zone.Hand);
        Put(game, "Soul Warden", P1, Zone.Hand);
        var spell = Put(game, "Hypergenesis", P0, Zone.Exile);
        game.Emit(new PermissionGranted(new PlayPermission(spell, P0, game.State.Object(spell).ZoneChangeCount, game.State.Turn, Free: true)));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        Settle(game);
        Assert.Equal((4, "20:21"), (game.State.Battlefield.Count() + 1, Lives(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Jaws_bites_for_each_artifact_destroyed_together_with_it(bool jawsFirst)
    {
        var game = Start();
        if (jawsFirst) Put(game, "Jaws, Relentless Predator");
        Put(game, Thing("Mine", "{1}", "Artifact"), P0);
        Put(game, Thing("Theirs", "{1}", "Artifact"), P1);
        Put(game, Thing("Golem", "{1}", "Artifact", "Creature"), P1);
        if (!jawsFirst) Put(game, "Jaws, Relentless Predator");
        Cast(game, "Akroma's Vengeance");
        Assert.Equal(("20:18", 0), (Lives(game), On(game, "Jaws, Relentless Predator")));
    }

    [Theory]
    [InlineData("Intervention Pact", Step.Upkeep, true)]
    [InlineData("Intervention Pact", Step.Upkeep, false)]
    [InlineData("Pact of the Titan", Step.Upkeep, true)]
    [InlineData("Pact of the Titan", Step.Upkeep, false)]
    [InlineData("Glorious End", Step.End, false)]
    public void What_is_lost_to_a_Pact_or_Glorious_End_is_due_though_the_card_has_moved_on(string card, Step step, bool pays)
    {
        var game = Start();
        var it = Cast(game, card);
        foreach (var token in Tokens(game)) Dies(game, token.Id);
        foreach (var zone in new[] { Zone.Hand, Zone.Library }) { game.MoveToZone(it, zone); Settle(game); }
        Next(game, P1, step);
        Assert.False(game.State.Over);
        typeof(Game).GetMethod("Cleanup", Hidden).Invoke(game, null);
        game.Emit(new TurnBegan(game.State.Turn + 1, P0));
        if (pays) Mana(game);
        Begin(game, step);
        Assert.Equal((!pays, pays ? null : P1), (game.State.Over, game.State.Winner));
    }

    /// <summary>Answers as another does, and keeps what each player knew of some cards at each question.</summary>
    sealed class Sees(IDecisionMaker by, Func<GameState, string> known) : IDecisionMaker
    {
        public List<string> Known { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Known.Add(known(state));
            return by.Decide(state, decision);
        }
    }

    [Theory]
    [InlineData("Fortune's Favor", 4, "ABCD/", "A|D", "face-down", "Hand", "Graveyard")]
    [InlineData("Fortune's Favor", 4, "ABCD/", "A|D", "B, C", "Graveyard", "Hand")]
    [InlineData("Fortune's Favor", 2, "AB/", "A", "face-down", "Hand", "Graveyard")]
    [InlineData("Ashnod's Cylix", 3, "ABC/", "A", "", "Library", "Exile")]
    [InlineData("Ashnod's Cylix", 2, "AB/", "A", "", "Library", "Exile")]
    [InlineData("Phyrexian Portal", 10, "ABCDEFGHIJ/", "A|D", "", "Exile", "Library")]
    public void The_opponent_alone_sees_the_cards_they_are_to_part(string card, int cards, string known, string picks, string says, string picked, string rest)
    {
        List<ObjectId> all = [];
        string Known(GameState state)
        {
            string By(PlayerId who) => string.Concat(all.Where(x => state.Object(x).IsKnownTo(who)).Select(x => state.Object(x).Card.Name));
            return By(P1) + "/" + By(P0);
        }
        var them = new Sees(new Do(picks), Known);
        var game = Start(new Do("P1|B", says: says), them);
        var cylix = card == "Ashnod's Cylix";
        var whose = cylix ? P1 : P0;
        foreach (var id in game.State.Player(whose).Library.ToList()) if (cards < 4) game.MoveToZone(id, Zone.Exile);
        foreach (var name in "ABCDEFGHIJ"[..cards].Reverse()) all.Insert(0, Top(game, Creature(name.ToString()), whose));
        if (card == "Fortune's Favor") Cast(game, card);
        else Pay(game, Put(game, card), cylix ? "{3}{T}" : "{3}");
        Assert.Equal(known, them.Known.First(x => x != "/"));
        Assert.Equal((picked, rest), (In(game, all[0]).ToString(), In(game, all[2 < cards ? 2 : 1]).ToString()));
        if (card == "Phyrexian Portal") Assert.Equal(Zone.Hand, In(game, all[1]));
    }
}
