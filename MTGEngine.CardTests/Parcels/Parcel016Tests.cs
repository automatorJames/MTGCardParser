namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 016: activated abilities that cost mana, or only a tap, and do one thing or two.</summary>
public sealed class Parcel016Tests : CardPlay
{
    /// <summary>From now on this player answers so.</summary>
    static void Wants(Game game, string wants, PlayerId? who = null, string says = null, bool yes = true, bool few = false, int? number = null)
    {
        var agent = new Do(wants, null, number, says, yes, few);
        var at = (who ?? P0).Value;
        ((IDecisionMaker[])typeof(Game).GetField("_agents", Hidden).GetValue(game))[at] = agent;
        _agents.GetValue(game, _ => [])[at] = agent;
    }

    static ObjectId Mine(Game game, int power = 3, int toughness = 4, string type = "Bear", string cost = "{1}{G}", string name = "Mine", params string[] has) =>
        Put(game, Creature(name, power, toughness, type, cost) with { Keywords = [.. has] }, P0);

    static ObjectId Foe(Game game, int power = 4, int toughness = 5, string type = "Bear", string cost = "{1}{G}", string name = "Foe", params string[] has) =>
        Put(game, Creature(name, power, toughness, type, cost) with { Keywords = [.. has] }, P1);

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static string Damages(Game game, params ObjectId[] ids) => string.Join(" ", ids.Select(x => Damage(game, x)));

    static string Lives(Game game) => $"{Life(game)}:{Life(game, P1)}";

    static ObjectId Hold(Game game, string card, PlayerId? who = null) => Put(game, card, who, Zone.Hand);

    static ObjectId Dead(Game game, string card, PlayerId? who = null) => Put(game, card, who, Zone.Graveyard);

    static void Tap(Game game, params ObjectId[] ids)
    {
        foreach (var id in ids)
            game.Emit(new Tapped(id));
    }

    static ObjectId Land(Game game, string name, PlayerId? who = null)
    {
        var land = Put(game, name, who);
        Tap(game, land);
        return land;
    }

    static PlayerId Owns(Game game, ObjectId id) => game.State.Object(id).Controller;

    static int Experience(Game game) => game.State.Player(P0).CountersOf("experience");

    /// <summary>The untap step of a new turn, as the turn does it.</summary>
    static void Untaps(Game game, PlayerId whose)
    {
        typeof(Game).GetMethod("Cleanup", Hidden).Invoke(game, null);
        game.Emit(new TurnBegan(game.State.Turn + 1, whose));
        Combat(game, Step.Untap, []);
    }

    static bool Attacks(Game game, params ObjectId[] attackers)
    {
        Combat(game, Step.BeginCombat, attackers);
        Combat(game, Step.DeclareAttackers, attackers);
        return attackers.All(x => game.State.Object(x).Attacking);
    }

    /// <summary>Attackers declared and these blocks asked for; which happened, by the blockers' names.</summary>
    static string Blocks(Game game, ObjectId[] attackers, params (ObjectId Blocker, ObjectId Attacker)[] blocks)
    {
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers })
            Combat(game, step, attackers, blocks);
        Assert.All(attackers, x => Assert.True(game.State.Object(x).Attacking, "an attacker didn't attack"));
        return string.Join(" ", blocks.Where(x => game.State.Object(x.Blocker).Blocks(x.Attacker)).Select(x => game.State.Object(x.Blocker).Card.Name));
    }

    /// <summary>The mana a source makes by hand, in the color asked for; -1 when it can't.</summary>
    static int Makes(Game game, ObjectId source, Color? color = null)
    {
        game.TapsForManaByHand = [P0];
        game.Emit(new PriorityGiven(P0));
        var before = color is { } c ? game.State.Player(P0).Pool.Of(c) : game.State.Player(P0).Pool.Total;
        var actions = game.LegalActions(P0);
        LegalAction action = actions.OfType<TapForMana>().FirstOrDefault(x => x.Source == source && (color is null || x.Color == color));
        action ??= actions.OfType<ActivateAbility>().FirstOrDefault(x => x.Source == source && x.Text.Contains("add", StringComparison.OrdinalIgnoreCase));
        if (action is not null)
            game.Take(action, P0);
        game.TapsForManaByHand = [];
        return action is null ? -1 : (color is { } d ? game.State.Player(P0).Pool.Of(d) : game.State.Player(P0).Pool.Total) - before;
    }

    static ObjectId FaceDown(Game game, string name)
    {
        var card = Hold(game, name);
        Pool(game, "{3}");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == card), P0);
        Settle(game);
        Assert.True(game.State.Object(card).FaceDown);
        return card;
    }

    // ---- Cards exiled, and what is had from them ----------------------------------------------------------------

    [Fact]
    public void Dark_Impostor_grows_and_has_the_activated_abilities_of_the_creatures_it_exiled_and_of_no_others()
    {
        var game = Start(new Do("Prodigal Sorcerer|Drudge Skeletons|P1"));
        Put(game, "Prodigal Sorcerer", P1, Zone.Exile);
        var (pinger, bones) = (Put(game, "Prodigal Sorcerer", P1), Put(game, "Drudge Skeletons", P1));
        var it = Play(game, "Dark Impostor", "{2}{B}");
        Assert.False(Offered(game, it, "", "damage"));
        Pay(game, it, "{4}{B}{B}");
        Assert.Equal((Zone.Exile, Zone.Battlefield, "3/3"), (In(game, pinger), In(game, bones), PT(game, it)));
        Wants(game, "P1|Drudge Skeletons");
        Pay(game, it, "{T}", "damage");
        Assert.Equal("20:19", Lives(game));
        Assert.False(Offered(game, it, "{B}", "regenerate"));
        Pay(game, it, "{4}{B}{B}");
        Assert.Equal((Zone.Exile, "4/4"), (In(game, bones), PT(game, it)));
        Pay(game, it, "{B}", "regenerate");
        Hit(game, pinger, it, 9);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Dies(game, it);
        game.MoveToZone(it, Zone.Battlefield);
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.False(Offered(game, it, "{B}", "regenerate") || Offered(game, it, "", "damage"));
    }

    [Theory]
    [InlineData(0, false, 3)]
    [InlineData(1, false, 3)]
    [InlineData(1, true, 2)]
    public void Selesnya_Eulogist_exiles_a_creature_card_from_any_graveyard_and_populates(int whose, bool gone, int goblins)
    {
        var game = Start(new Do("Test Bear|Goblin"));
        Cast(game, "Dragon Fodder");
        var it = Play(game, "Selesnya Eulogist", "{2}{G}");
        Assert.False(Offered(game, it, "{2}{G}"));
        var card = Put(game, Bear, new(whose), Zone.Graveyard);
        Pay(game, it, "{2}{G}", settle: false);
        if (gone) game.MoveToZone(card, Zone.Hand);
        Settle(game);
        Assert.Equal((gone ? Zone.Hand : Zone.Exile, goblins), (In(game, card), On(game, "Goblin")));
        Assert.All(Tokens(game), x => Assert.Equal("1/1 Red Creature Goblin", Looks(game, x.Id)));
    }

    [Fact]
    public void Patchwork_Crawler_takes_creature_cards_from_its_own_graveyard_and_has_their_activated_abilities_only()
    {
        var game = Start(new Do("Soul Warden|Prodigal Sorcerer|P1"));
        var it = Play(game, "Patchwork Crawler", "{1}{U}");
        Dead(game, "Shock");
        Dead(game, "Prodigal Sorcerer", P1);
        Assert.False(Offered(game, it, "{2}{U}"));
        var (pinger, warden) = (Dead(game, "Prodigal Sorcerer"), Dead(game, "Soul Warden"));
        Pay(game, it, "{2}{U}");
        Pay(game, it, "{2}{U}");
        Assert.Equal(("Exile,Exile", "3/4"), (Zones(game, pinger, warden), PT(game, it)));
        Enter(game, "Llanowar Elves");
        Assert.Equal(20, Life(game));
        Pay(game, it, "{T}", "damage");
        Assert.Equal("20:19", Lives(game));
    }

    [Theory]
    [InlineData("{B}{B}", 0, false, 21)]
    [InlineData("{G}{G}", 1, false, 21)]
    [InlineData("{B}{G}", 1, true, 20)]
    public void Creakwood_Ghoul_exiles_any_card_from_a_graveyard_for_a_life(string mana, int whose, bool gone, int life)
    {
        var game = Start(new Do("Shock"));
        var it = Play(game, "Creakwood Ghoul", "{4}{B}");
        Assert.False(Offered(game, it, mana));
        var card = Dead(game, "Shock", new(whose));
        Pay(game, it, mana, settle: false);
        if (gone) game.MoveToZone(card, Zone.Hand);
        Settle(game);
        Assert.Equal((gone ? Zone.Hand : Zone.Exile, life, 20), (In(game, card), Life(game), Life(game, P1)));
    }

    // ---- Life, and cards revealed -------------------------------------------------------------------------------

    [Fact]
    public void Captivating_Crew_takes_an_opponents_creature_for_the_turn_only_as_a_sorcery()
    {
        var game = Start(new Do("Mine|Foe"));
        var (mine, foe) = (Mine(game), Foe(game));
        Tap(game, mine, foe);
        var it = Play(game, "Captivating Crew", "{3}{R}");
        OnlyAsASorcery(game, it, "{3}{R}");
        Pay(game, it, "{3}{R}");
        Assert.Equal((P0, false, true, true, false), (Owns(game, foe), Tapped(game, foe), Has(game, foe, "Haste"), Tapped(game, mine), Has(game, mine, "Haste")));
        Assert.True(Attacks(game, foe));
        Next(game, P1);
        Assert.Equal((P1, false), (Owns(game, foe), Has(game, foe, "Haste")));
    }

    [Theory]
    [InlineData(null, "21:19")]
    [InlineData("Bloodletter of Aclazotz", "22:18")]
    public void Scholar_of_Athreos_drains_for_as_much_as_was_lost(string with, string lives)
    {
        var game = Start();
        if (with is not null) Put(game, with);
        var it = Play(game, "Scholar of Athreos", "{2}{W}");
        Pay(game, it, "{2}{B}");
        Assert.Equal(lives, Lives(game));
    }

    [Theory]
    [InlineData("Air Elemental", 25)]
    [InlineData("Plains", 20)]
    [InlineData(null, 20)]
    public void Planeswalkers_Mirth_gains_life_by_the_mana_value_of_a_card_in_their_hand(string card, int life)
    {
        var game = Start();
        Hold(game, "Shivan Dragon");
        var held = card is null ? default : Hold(game, card, P1);
        var it = Play(game, "Planeswalker's Mirth", "{2}{W}");
        Pay(game, it, "{3}{W}");
        Assert.Equal(($"{life}:20", card is null ? 0 : 1), (Lives(game), Hand(game, P1)));
        if (card is not null) Assert.True(game.State.Object(held).IsKnownTo(P0));
    }

    [Theory]
    [InlineData("Air Elemental", "8/9")]
    [InlineData(null, "3/4")]
    public void Planeswalkers_Favor_strengthens_a_creature_by_the_mana_value_of_a_card_in_their_hand(string card, string pt)
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        if (card is not null) Hold(game, card, P1);
        var it = Play(game, "Planeswalker's Favor", "{2}{G}");
        Pay(game, it, "{3}{G}");
        Assert.Equal((pt, card is null ? 0 : 1), (PT(game, mine), Hand(game, P1)));
        Next(game, P1);
        Assert.Equal("3/4", PT(game, mine));
    }

    [Fact]
    public void Blood_Hustler_grows_for_the_first_crime_of_each_turn()
    {
        var game = Start(new Do("Mine|P1"));
        Mine(game);
        var it = Play(game, "Blood Hustler", "{1}{B}");
        Cast(game, "Giant Growth");
        Assert.Equal(0, Counters(game, it));
        Pay(game, it, "{3}{B}");
        Assert.Equal((1, "21:19"), (Counters(game, it), Lives(game)));
        Pay(game, it, "{3}{B}");
        Assert.Equal((1, "22:18"), (Counters(game, it), Lives(game)));
        Next(game, P1);
        Cast(game, "Shock", P1);
        Assert.Equal(1, Counters(game, it));
        Pay(game, it, "{3}{B}");
        Assert.Equal(2, Counters(game, it));
    }

    [Theory]
    [InlineData("P1", "23:17")]
    [InlineData("P0", "20:20")]
    public void Bloodrite_Invoker_drains_the_player_it_targets(string who, string lives)
    {
        var game = Start(new Do(who));
        var it = Play(game, "Bloodrite Invoker", "{2}{B}");
        Pay(game, it, "{8}");
        Assert.Equal(lives, Lives(game));
    }

    // ---- What the source becomes --------------------------------------------------------------------------------

    [Fact]
    public void Surge_Engine_goes_its_three_steps_for_good_and_draws_once_in_the_game()
    {
        var game = Start();
        var foe = Foe(game);
        var it = Play(game, "Surge Engine", "{2}");
        Assert.True(Has(game, it, "Defender"));
        Assert.False(Offered(game, it, "{2}{U}", "5/4") || Offered(game, it, "{4}{U}{U}", "draw three"));
        Pay(game, it, "{U}", "loses defender");
        Assert.Equal((false, "3/2 Colorless Artifact Creature Construct"), (Has(game, it, "Defender"), Looks(game, it)));
        Assert.False(Offered(game, it, "{4}{U}{U}", "draw three"));
        Pay(game, it, "{2}{U}", "5/4");
        Assert.Equal("5/4 Blue Artifact Creature Construct", Looks(game, it));
        Pay(game, it, "{4}{U}{U}", "draw three");
        Assert.Equal(3, Hand(game));
        Next(game, P0);
        Assert.Equal((false, "5/4 Blue Artifact Creature Construct"), (Has(game, it, "Defender"), Looks(game, it)));
        Assert.False(Offered(game, it, "{4}{U}{U}", "draw three"));
        Assert.Equal("", Blocks(game, [it], (foe, it)));
    }

    [Theory]
    [InlineData(true, "7/3", "Air Elemental")]
    [InlineData(false, "3/3", "Shock")]
    public void Stormchaser_Chimera_scries_and_then_grows_by_the_top_card(bool bottom, string pt, string top)
    {
        var game = Start(new Do(bottom ? "Shock" : "None", few: true));
        Top(game, "Air Elemental");
        Top(game, "Shock");
        var (it, cards) = (Play(game, "Stormchaser Chimera", "{2}{U}{R}"), Library(game));
        Pay(game, it, "{2}{U}{R}");
        Assert.Equal((pt, cards, 0, true), (PT(game, it), Library(game), Hand(game), Has(game, it, "Flying")));
        Assert.Equal(top, game.State.Object(game.P0().Library[0]).Card.Name);
        Next(game, P1);
        Assert.Equal("2/3", PT(game, it));
    }

    [Theory]
    [InlineData(true, Zone.Hand)]
    [InlineData(false, Zone.Graveyard)]
    public void Genju_of_the_Fens_makes_its_Swamp_a_Spirit_that_grows_and_returns_when_it_dies(bool yes, Zone zone)
    {
        var game = Start(new Do("Swamp", yes: yes));
        var swamp = Land(game, "Swamp");
        Land(game, "Forest");
        var it = Play(game, "Genju of the Fens", "{B}");
        Assert.Equal(swamp, game.State.Object(it).AttachedTo);
        Pay(game, it, "{2}");
        Assert.Equal(("2/2 Black Creature Land Spirit Swamp", "B"), (Looks(game, swamp), TapsFor(game, swamp)));
        Tap(game, swamp);
        Pay(game, swamp, "{B}", "+1/+1");
        Pay(game, swamp, "{B}", "+1/+1");
        Assert.Equal("4/4", PT(game, swamp));
        Next(game, P1);
        Assert.Equal("Colorless Land Swamp", Looks(game, swamp));
        Assert.False(Offered(game, swamp, "{B}", "+1/+1"));
        Dies(game, swamp);
        Assert.Equal(zone, In(game, it));
    }

    [Theory]
    [InlineData(1, 22)]
    [InlineData(2, 24)]
    public void Genju_of_the_Fields_makes_its_Plains_a_Spirit_that_gains_life_once_for_each_time(int times, int life)
    {
        var game = Start(new Do("Plains"));
        var plains = Land(game, "Plains");
        var it = Play(game, "Genju of the Fields", "{W}");
        for (var i = 0; i < times; i++) Pay(game, it, "{2}");
        Assert.Equal("2/5 White Creature Land Plains Spirit", Looks(game, plains));
        game.Emit(new Untapped(plains));
        Fight(game, [plains]);
        Assert.Equal($"{life}:18", Lives(game));
        Next(game, P1);
        Assert.Equal("Colorless Land Plains", Looks(game, plains));
        Dies(game, plains);
        Assert.Equal(Zone.Hand, In(game, it));
    }

    [Theory]
    [InlineData("P0")]
    [InlineData("P1")]
    public void Mindshrieker_mills_a_card_of_either_player_and_grows_by_it(string who)
    {
        var game = Start(new Do(who));
        PlayerId whose = who == "P0" ? P0 : P1;
        Top(game, "Plains", whose);
        var card = Top(game, "Air Elemental", whose);
        var it = Play(game, "Mindshrieker", "{1}{U}");
        Pay(game, it, "{2}");
        Assert.Equal(("6/6", Zone.Graveyard, true), (PT(game, it), In(game, card), Has(game, it, "Flying")));
        Pay(game, it, "{2}");
        Assert.Equal(("6/6", 2), (PT(game, it), game.State.Player(whose).Graveyard.Count));
        Next(game, P1);
        Assert.Equal("1/1", PT(game, it));
    }

    [Theory]
    [InlineData("Creature", Zone.Battlefield)]
    [InlineData("Enchantment", Zone.Battlefield)]
    [InlineData("Artifact", Zone.Graveyard)]
    public void Destiny_Spinner_keeps_creature_and_enchantment_spells_from_being_countered(string type, Zone zone)
    {
        var game = Start();
        Play(game, "Destiny Spinner", "{1}{G}");
        var spell = Cast(game, Thing("Spell", "{2}", type), settle: false);
        Cast(game, "Counterspell", P1);
        Assert.Equal(zone, In(game, spell));
    }

    [Fact]
    public void Destiny_Spinner_makes_a_land_an_Elemental_as_big_as_its_enchantments_are_many()
    {
        var game = Start(new Do("Forest"));
        var forest = Land(game, "Forest");
        Put(game, Thing("Glow", "{1}", "Enchantment"), P0);
        Put(game, Thing("Glow", "{1}", "Enchantment"), P1);
        var it = Play(game, "Destiny Spinner", "{1}{G}");
        Pay(game, it, "{3}{G}");
        Put(game, Thing("Glow", "{1}", "Enchantment"), P0);
        Assert.Equal(("2/2 Colorless Creature Land Elemental Forest", true, true, true), (Looks(game, forest), Has(game, forest, "Trample"), Has(game, forest, "Haste"), Tapped(game, forest)));
        Next(game, P1);
        Assert.Equal("Colorless Land Forest", Looks(game, forest));
    }

    [Fact]
    public void Azlask_gains_experience_for_its_colorless_creatures_and_itself()
    {
        var game = Start();
        var it = Play(game, "Azlask, the Swelling Scourge", "{3}");
        Dies(game, Mine(game));
        Dies(game, Foe(game, cost: "{2}"));
        Assert.Equal(0, Experience(game));
        Dies(game, Mine(game, cost: "{2}"));
        Assert.Equal(1, Experience(game));
        Dies(game, it);
        Assert.Equal(2, Experience(game));
    }

    [Fact]
    public void Azlask_strengthens_all_by_its_experience_and_gives_Scions_annihilator()
    {
        var game = Start();
        game.Emit(new PlayerCountersChanged(P0, "experience", 2));
        var (mine, foe, land) = (Mine(game), Foe(game), Land(game, "Plains", P1));
        var it = Play(game, "Azlask, the Swelling Scourge", "{3}");
        Cast(game, "Eldrazi Skyspawner");
        var scion = Tokens(game).Single().Id;
        game.Emit(new SummoningSicknessCleared(P0));
        Pay(game, it, "{W}{U}{B}{R}{G}");
        game.Emit(new PlayerCountersChanged(P0, "experience", 1));
        Assert.Equal(("5/6", "3/3", "4/4", "4/5"), (PT(game, mine), PT(game, scion), PT(game, it), PT(game, foe)));
        Assert.Equal((true, false), (Has(game, scion, "Indestructible"), Has(game, mine, "Indestructible")));
        Hit(game, foe, scion, 9);
        Attacks(game, scion, mine);
        Assert.Single(new[] { foe, land }, x => In(game, x) == Zone.Graveyard);
        Next(game, P1);
        Assert.Equal(("3/4", "1/1", false), (PT(game, mine), PT(game, scion), Has(game, scion, "Indestructible")));
    }

    [Theory]
    [InlineData("Swamp", "B")]
    [InlineData("Wastes", "C")]
    [InlineData(null, "")]
    public void Cactus_Preserve_makes_what_its_controllers_lands_could_make(string land, string mana)
    {
        var game = Start();
        Put(game, "Island", P1);
        if (land is not null) Put(game, land);
        var it = PlayLand(game, "Cactus Preserve");
        Assert.True(Tapped(game, it));
        Assert.Equal(mana, TapsFor(game, it));
    }

    [Theory]
    [InlineData(true, Zone.Battlefield)]
    [InlineData(false, Zone.Graveyard)]
    public void Cactus_Preserve_without_a_commander_becomes_a_0_0_Plant(bool anthem, Zone zone)
    {
        var game = Start();
        if (anthem) Put(game, "Glorious Anthem");
        var it = PlayLand(game, "Cactus Preserve");
        Pay(game, it, "{3}");
        Assert.Equal(zone, In(game, it));
        if (!anthem) return;
        Assert.Equal(("1/1 Green Creature Land Desert Plant", true), (Looks(game, it), Has(game, it, "Reach")));
        Next(game, P1);
        Assert.Equal(("Colorless Land Desert", false), (Looks(game, it), Has(game, it, "Reach")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Ebony_Fly_may_become_an_Insect_as_big_as_the_roll_and_lifts_another_attacker(bool yes)
    {
        var game = Start(new Do("Ebony Fly|Mine", yes: yes));
        var mine = Mine(game);
        var it = Play(game, "Ebony Fly", "{2}");
        Assert.True(Tapped(game, it));
        Assert.Equal("C", TapsFor(game, it));
        Tap(game, it);
        Pay(game, it, "{4}");
        var roll = game.Log.OfType<MTGEngine.Core.ChoiceMade>().Last(x => x.Prompt == "d6").Choice;
        Assert.Equal((yes ? $"{roll}/{roll} Colorless Artifact Creature Insect" : "Colorless Artifact", yes), (Looks(game, it), Has(game, it, "Flying")));
        if (!yes) return;
        game.Emit(new Untapped(it));
        Attacks(game, it, mine);
        Assert.True(Has(game, mine, "Flying"));
        Next(game, P1);
        Assert.Equal(("Colorless Artifact", false), (Looks(game, it), Has(game, mine, "Flying")));
    }

    [Fact]
    public void Sauron_the_Lidless_Eye_borrows_a_creature_and_drives_his_army()
    {
        var game = Start();
        var (foe, other, mine) = (Foe(game), Foe(game, name: "Other"), Mine(game));
        Tap(game, foe);
        Wants(game, "Foe");
        var it = Play(game, "Sauron, the Lidless Eye", "{3}{B}{R}");
        Assert.Equal((P0, false, true), (Owns(game, foe), Tapped(game, foe), Has(game, foe, "Haste")));
        Pay(game, it, "{1}{B}{R}");
        Assert.Equal(("6/4", "5/4", "6/5", "4/5", "20:18"), (PT(game, it), PT(game, mine), PT(game, foe), PT(game, other), Lives(game)));
        Next(game, P1);
        Assert.Equal(("4/4", "3/4", "4/5", P1), (PT(game, it), PT(game, mine), PT(game, foe), Owns(game, foe)));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Questing_Phelddagrif_gives_the_opponent_something_for_each_of_its_gifts(bool draws, int cards)
    {
        var game = Start(new Do("Questing Phelddagrif"), new Do(yes: draws));
        var it = Play(game, "Questing Phelddagrif", "{1}{G}{W}{U}");
        var (slash, blade, swords) = (Hold(game, "Flame Slash"), Hold(game, "Murder"), Hold(game, "Swords to Plowshares"));
        Assert.True(CanCast(game, slash) && CanCast(game, blade));
        Pay(game, it, "{W}");
        Assert.Equal("20:22", Lives(game));
        Assert.True(!CanCast(game, slash) && !CanCast(game, blade) && CanCast(game, swords));
        Pay(game, it, "{G}");
        Assert.Equal(("5/5", 0), (PT(game, it), Tokens(game).Count));
        Assert.Equal("1/1 Green Creature Hippo", Looks(game, Tokens(game, P1).Single().Id));
        Pay(game, it, "{U}");
        Assert.Equal((true, cards, 3), (Has(game, it, "Flying"), Hand(game, P1), Hand(game)));
        Next(game, P0);
        Assert.Equal(("4/4", false, true), (PT(game, it), Has(game, it, "Flying"), CanCast(game, blade)));
    }

    [Theory]
    [InlineData(true, "2/2 Colorless Creature Land Elemental", "4/4 Colorless Creature Land Elemental")]
    [InlineData(false, "Colorless Land", "Colorless Land")]
    public void Crawling_Barrens_grows_and_may_become_a_creature_until_end_of_turn(bool yes, string looks, string later)
    {
        var game = Start(new Do(yes: yes));
        var it = PlayLand(game, "Crawling Barrens");
        Assert.Equal("C", TapsFor(game, it));
        Tap(game, it);
        Pay(game, it, "{4}");
        Assert.Equal((looks, 2), (Looks(game, it), Counters(game, it)));
        Pay(game, it, "{4}");
        Assert.Equal((later, 4), (Looks(game, it), Counters(game, it)));
        Next(game, P1);
        Assert.Equal(("Colorless Land", 4), (Looks(game, it), Counters(game, it)));
    }

    [Theory]
    [InlineData("banding", "Banding")]
    [InlineData("flying", "Flying")]
    [InlineData("first", "FirstStrike")]
    [InlineData("trample", "Trample")]
    public void Urzas_Avenger_shrinks_for_the_ability_of_its_controllers_choice(string says, string keyword)
    {
        string[] all = ["Banding", "Flying", "FirstStrike", "Trample"];
        var game = Start(new Do(says: says));
        var it = Play(game, "Urza's Avenger", "{6}");
        Pay(game, it);
        Assert.Equal(("3/3", keyword), (PT(game, it), string.Join(" ", all.Where(x => Has(game, it, x)))));
        Wants(game, "", says: "flying");
        Pay(game, it);
        Assert.Equal(("2/2", true, true), (PT(game, it), Has(game, it, "Flying"), Has(game, it, keyword)));
        Next(game, P1);
        Assert.Equal(("4/4", ""), (PT(game, it), string.Join(" ", all.Where(x => Has(game, it, x)))));
    }

    [Fact]
    public void Bearer_of_Memory_strengthens_an_enchantment_creature_such_as_itself()
    {
        var game = Start(new Do("Mine|Bearer of Memory"));
        Mine(game);
        var it = Play(game, "Bearer of Memory", "{2}{G}");
        Pay(game, it, "{5}{G}");
        Assert.Equal(("4/3", true), (PT(game, it), Has(game, it, "Trample")));
        Next(game, P1);
        Assert.Equal(("4/3", false), (PT(game, it), Has(game, it, "Trample")));
    }

    [Fact]
    public void Canopy_Dragon_trades_trample_for_flying_until_end_of_turn()
    {
        var game = Start();
        var it = Play(game, "Canopy Dragon", "{4}{G}{G}");
        Assert.Equal((false, true), (Has(game, it, "Flying"), Has(game, it, "Trample")));
        Pay(game, it, "{1}{G}");
        Assert.Equal((true, false), (Has(game, it, "Flying"), Has(game, it, "Trample")));
        Next(game, P1);
        Assert.Equal((false, true), (Has(game, it, "Flying"), Has(game, it, "Trample")));
    }

    [Theory]
    [InlineData("Foe", "4/4", "2/3")]
    [InlineData("Fleshformer", "2/2", "4/5")]
    public void Fleshformer_grows_and_shrinks_another_or_itself_only_in_its_own_turn(string target, string own, string foes)
    {
        var game = Start(new Do(target));
        var foe = Foe(game);
        var it = Play(game, "Fleshformer", "{2}{B}");
        Pay(game, it, "{W}{U}{B}{R}{G}");
        Assert.Equal((own, foes, true), (PT(game, it), PT(game, foe), Has(game, it, "Fear")));
        Next(game, P1);
        Assert.Equal(("2/2", "4/5", false), (PT(game, it), PT(game, foe), Has(game, it, "Fear")));
        Assert.False(Offered(game, it, "{W}{U}{B}{R}{G}"));
    }

    [Fact]
    public void Icehide_Troll_hardens_for_snow_mana_alone_and_is_tapped()
    {
        var game = Start();
        var it = Play(game, "Icehide Troll", "{2}{G}");
        Put(game, "Forest");
        Put(game, "Snow-Covered Forest");
        Assert.False(Offered(game, it, "{G}{G}"));
        Put(game, "Snow-Covered Swamp");
        Pay(game, it);
        Assert.Equal(("4/3", true, true), (PT(game, it), Has(game, it, "Indestructible"), Tapped(game, it)));
        Hit(game, it, it, 9);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Next(game, P1);
        Assert.Equal(("2/3", false), (PT(game, it), Has(game, it, "Indestructible")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Drudge_Sentinel_taps_to_be_indestructible_even_if_it_is_tapped(bool tapped)
    {
        var game = Start();
        var it = Play(game, "Drudge Sentinel", "{2}{B}");
        if (tapped) Tap(game, it);
        Pay(game, it, "{3}");
        Assert.True(Tapped(game, it));
        Hit(game, it, it, 9);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Next(game, P1);
        Assert.False(Has(game, it, "Indestructible"));
    }

    // ---- Creatures strengthened and weakened --------------------------------------------------------------------

    [Theory]
    [InlineData("Foe", false, "7/4", "4/2")]
    [InlineData("Drana, Kalastria Bloodchief", false, "7/1", "4/5")]
    [InlineData("Foe", true, "4/4", null)]
    public void Drana_Kalastria_Bloodchief_takes_toughness_and_gains_as_much_power(string target, bool gone, string own, string foes)
    {
        var game = Start(new Do(target));
        var foe = Foe(game);
        var it = Play(game, "Drana, Kalastria Bloodchief", "{3}{B}{B}");
        Pay(game, it, "{3}{B}{B}", x: true, settle: false);
        if (gone) game.MoveToZone(foe, Zone.Hand);
        Settle(game);
        Assert.Equal((own, true), (PT(game, it), Has(game, it, "Flying")));
        if (gone) return;
        Assert.Equal(foes, PT(game, foe));
        Next(game, P1);
        Assert.Equal(("4/4", "4/5"), (PT(game, it), PT(game, foe)));
    }

    [Theory]
    [InlineData("Foe", "2/2", Zone.Graveyard)]
    [InlineData("Consumptive Goo", "1/1", Zone.Battlefield)]
    public void Consumptive_Goo_shrinks_a_creature_and_grows_and_survives_shrinking_itself(string target, string own, Zone foes)
    {
        var game = Start(new Do(target));
        var foe = Foe(game, 1, 1);
        var it = Play(game, "Consumptive Goo", "{B}{B}");
        Pay(game, it, "{2}{B}{B}");
        Assert.Equal((Zone.Battlefield, own, foes), (In(game, it), PT(game, it), In(game, foe)));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, it));
    }

    [Theory]
    [InlineData("{G}")]
    [InlineData("{W}")]
    public void Seedcradle_Witch_strengthens_and_untaps_a_creature(string mana)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        Tap(game, foe);
        var it = Play(game, "Seedcradle Witch", mana);
        Pay(game, it, "{2}{G}{W}");
        Assert.Equal(("7/8", false, "1/1"), (PT(game, foe), Tapped(game, foe), PT(game, it)));
        Next(game, P1);
        Assert.Equal("4/5", PT(game, foe));
    }

    [Fact]
    public void Avizoa_grows_once_a_turn_and_its_controller_skips_their_next_untap_step()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Avizoa", "{3}{U}");
        Pay(game, it);
        Assert.Equal(("4/4", true), (PT(game, it), Has(game, it, "Flying")));
        Assert.False(Offered(game, it));
        Tap(game, mine, foe);
        Untaps(game, P1);
        Assert.Equal((true, false, "2/2"), (Tapped(game, mine), Tapped(game, foe), PT(game, it)));
        Assert.True(Offered(game, it));
        Untaps(game, P0);
        Assert.True(Tapped(game, mine));
        Untaps(game, P0);
        Assert.False(Tapped(game, mine));
    }

    [Fact]
    public void Rimescale_Dragon_freezes_creatures_for_snow_mana()
    {
        var game = Start(new Do("Foe"));
        var (foe, other, mine) = (Foe(game), Foe(game, name: "Other"), Mine(game));
        var it = Play(game, "Rimescale Dragon", "{5}{R}{R}");
        Assert.False(Offered(game, it, "{4}"));
        Put(game, "Snow-Covered Mountain");
        Pay(game, it, "{2}");
        Assert.Equal((true, 1, true), (Tapped(game, foe), Counters(game, foe, "ice"), Has(game, it, "Flying")));
        Count(game, mine, "ice", 1);
        Tap(game, other, mine);
        Untaps(game, P1);
        Assert.Equal((true, false), (Tapped(game, foe), Tapped(game, other)));
        Untaps(game, P0);
        Assert.True(Tapped(game, mine));
        Count(game, mine, "ice", -1);
        Untaps(game, P0);
        Assert.False(Tapped(game, mine));
    }

    // ---- In combat ----------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(false, 20)]
    [InlineData(true, 17)]
    public void Reconnaissance_takes_an_attacker_out_of_combat_before_or_after_its_damage(bool after, int life)
    {
        var game = Start();
        var mine = Mine(game);
        var it = Play(game, "Reconnaissance", "{W}");
        Assert.False(Offered(game, it));
        Step[] steps = [Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers, Step.CombatDamage, Step.EndCombat];
        foreach (var step in steps)
        {
            Combat(game, step, [mine]);
            if (step != (after ? Step.EndCombat : Step.DeclareAttackers)) continue;
            Assert.True(Tapped(game, mine));
            Pay(game, it);
            Assert.Equal((false, false), (Tapped(game, mine), game.State.Object(mine).Attacking));
        }
        Assert.Equal(life, Life(game, P1));
    }

    [Fact]
    public void Reconnaissance_helps_only_attackers_its_controller_controls()
    {
        var game = Start();
        var foe = Foe(game);
        var it = Play(game, "Reconnaissance", "{W}");
        Next(game, P1);
        Assert.True(Attacks(game, foe));
        Assert.False(Offered(game, it));
    }

    [Theory]
    [InlineData("{1}{W}", "enchantment", "Glorious Anthem")]
    [InlineData("{1}{U}", "instant", "Shock")]
    public void Wild_Research_finds_its_kind_of_card_and_discards_one_at_random(string mana, string kind, string name)
    {
        var game = Start();
        var (anthem, shock) = (Top(game, "Glorious Anthem"), Top(game, "Shock"));
        var (found, other) = name == "Shock" ? (shock, anthem) : (anthem, shock);
        var it = Play(game, "Wild Research", "{2}{R}");
        Pay(game, it, mana, kind);
        Assert.Equal((0, Zone.Graveyard, Zone.Library), (Hand(game), In(game, found), In(game, other)));
        game.MoveToZone(found, Zone.Library);
        for (var i = 0; i < 3; i++) Hold(game, "Plains");
        Pay(game, it, mana, kind);
        Assert.Equal((3, 1), (Hand(game), game.P0().Graveyard.Count));
        Assert.NotEqual(Zone.Library, In(game, found));
        game.MoveToZone(found, Zone.Library);
        var hand = Hand(game);
        Wants(game, "None", few: true);
        Pay(game, it, mana, kind);
        Assert.Equal((hand - 1, Zone.Library), (Hand(game), In(game, found)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Dramatic_Accusation_holds_a_creature_down_and_shuffles_it_into_its_owners_library(bool stolen)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        if (stolen) game.Emit(new ControlChanged(foe, P0));
        var it = Play(game, "Dramatic Accusation", "{2}{U}");
        Assert.True(Tapped(game, foe));
        Untaps(game, stolen ? P0 : P1);
        Assert.True(Tapped(game, foe));
        var cards = Library(game, P1);
        Pay(game, it, "{U}{U}");
        Assert.Equal((Zone.Library, cards + 1, Zone.Graveyard), (In(game, foe), Library(game, P1), In(game, it)));
    }

    [Fact]
    public void Mannichi_switches_power_and_toughness_of_every_creature_there_and_back()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Mannichi, the Fevered Dream", "{2}{R}");
        Pay(game, it, "{1}{R}");
        var late = Mine(game);
        Assert.Equal(("4/3", "5/4", "2/1", "3/4"), (PT(game, mine), PT(game, foe), PT(game, it), PT(game, late)));
        Pay(game, it, "{1}{R}");
        Assert.Equal(("3/4", "4/5", "1/2", "4/3"), (PT(game, mine), PT(game, foe), PT(game, it), PT(game, late)));
        Next(game, P1);
        Assert.Equal("3/4", PT(game, late));
    }

    [Theory]
    [InlineData("{U}", "{R}{R}{R}")]
    [InlineData("{R}", "{U}{U}{U}")]
    public void Crag_Puca_switches_its_power_and_toughness(string mana, string cost)
    {
        var game = Start();
        var it = Play(game, "Crag Puca", cost);
        Pay(game, it, mana);
        Assert.Equal("4/2", PT(game, it));
        Pay(game, it, mana);
        Assert.Equal("2/4", PT(game, it));
        Pay(game, it, mana);
        Next(game, P1);
        Assert.Equal("2/4", PT(game, it));
        Hit(game, it, it, 3);
        Pay(game, it, mana);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    // ---- Tapped and untapped ------------------------------------------------------------------------------------

    [Theory]
    [InlineData("P0", true, false)]
    [InlineData("P1", false, true)]
    public void Dawnglare_Invoker_taps_all_creatures_of_a_player(string who, bool mine, bool theirs)
    {
        var game = Start(new Do(who));
        ObjectId[] all = [Mine(game), Foe(game), Foe(game, name: "Other"), Put(game, "Plains", P1)];
        var it = Play(game, "Dawnglare Invoker", "{2}{W}");
        Tap(game, all[3]);
        game.Emit(new Untapped(all[3]));
        Pay(game, it, "{8}");
        Assert.Equal((mine, mine, theirs, theirs, false, true), (Tapped(game, it), Tapped(game, all[0]), Tapped(game, all[1]), Tapped(game, all[2]), Tapped(game, all[3]), Has(game, it, "Flying")));
    }

    [Fact]
    public void Burden_of_Guilt_taps_the_creature_it_enchants_for_its_controller_alone()
    {
        var game = Start(new Do("Foe"));
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        var it = Play(game, "Burden of Guilt", "{W}");
        Assert.Equal((foe, false), (game.State.Object(it).AttachedTo.Value, Tapped(game, foe)));
        Assert.False(Offered(game, it, "{1}", by: P1));
        Pay(game, it, "{1}");
        Assert.Equal((true, false), (Tapped(game, foe), Tapped(game, other)));
    }

    [Fact]
    public void Homarid_Shaman_taps_a_green_creature_and_no_other()
    {
        var game = Start(new Do("White|Foe"));
        var white = Foe(game, cost: "{W}", name: "White");
        var it = Play(game, "Homarid Shaman", "{2}{U}{U}");
        Assert.False(Offered(game, it, "{U}"));
        var foe = Foe(game);
        Pay(game, it, "{U}");
        Assert.Equal((true, false), (Tapped(game, foe), Tapped(game, white)));
    }

    [Fact]
    public void Thundercloud_Elemental_taps_the_frail_and_grounds_all_others()
    {
        var game = Start();
        var (mine, foe, big) = (Mine(game, 5, 2, has: "Flying"), Foe(game, 1, 1), Foe(game, 1, 3, name: "Big", has: "Flying"));
        var it = Play(game, "Thundercloud Elemental", "{5}{U}{U}");
        Pay(game, it, "{3}{U}", "tap all");
        Assert.Equal((true, true, false, false), (Tapped(game, mine), Tapped(game, foe), Tapped(game, big), Tapped(game, it)));
        Pay(game, it, "{3}{U}", "lose flying");
        Assert.Equal((false, false, true), (Has(game, mine, "Flying"), Has(game, big, "Flying"), Has(game, it, "Flying")));
        Next(game, P1);
        Assert.Equal((true, true), (Has(game, mine, "Flying"), Has(game, big, "Flying")));
    }

    [Fact]
    public void Air_Servant_taps_a_creature_with_flying()
    {
        var game = Start(new Do("Foe|Bird"));
        var (foe, bird) = (Foe(game), Foe(game, name: "Bird", has: "Flying"));
        var it = Play(game, "Air Servant", "{4}{U}");
        Pay(game, it, "{2}{U}");
        Assert.Equal((false, true, true), (Tapped(game, foe), Tapped(game, bird), Has(game, it, "Flying")));
    }

    [Fact]
    public void Master_of_Arms_taps_a_creature_blocking_it_and_no_other_blocker()
    {
        var game = Start(new Do("Other|Foe"));
        var (foe, other, mine) = (Foe(game), Foe(game, name: "Other"), Mine(game));
        var it = Play(game, "Master of Arms", "{2}{W}");
        Assert.False(Offered(game, it, "{1}{W}"));
        Assert.Equal("Foe Other", Blocks(game, [it, mine], (foe, it), (other, mine)));
        Pay(game, it, "{1}{W}");
        Assert.Equal((true, false, true), (Tapped(game, foe), Tapped(game, other), Has(game, it, "FirstStrike")));
    }

    [Fact]
    public void Ixidor_strengthens_face_down_creatures_and_turns_them_up()
    {
        var game = Start(new Do("Mine|Foe"));
        var mine = Mine(game);
        var it = Play(game, "Ixidor, Reality Sculptor", "{3}{U}{U}");
        Assert.False(Offered(game, it, "{2}{U}"));
        var card = FaceDown(game, "Battering Craghorn");
        Assert.Equal(("3/3", "3/4"), (PT(game, card), PT(game, mine)));
        Pay(game, it, "{2}{U}");
        Assert.Equal((false, "3/1"), (game.State.Object(card).FaceDown, PT(game, card)));
    }

    // ---- Unless someone pays ------------------------------------------------------------------------------------

    [Theory]
    [InlineData("{B}", true, Zone.Battlefield)]
    [InlineData("{3}", true, Zone.Battlefield)]
    [InlineData("{2}", true, Zone.Graveyard)]
    [InlineData("{B}", false, Zone.Graveyard)]
    public void Thrull_Wizard_counters_a_black_spell_unless_B_or_3_is_paid(string mana, bool pays, Zone zone)
    {
        var game = Start(null, new Do(yes: pays));
        var it = Play(game, "Thrull Wizard", "{2}{B}");
        Next(game, P1);
        Cast(game, Creature("Green"), P1, settle: false);
        Assert.False(Offered(game, it, "{1}{B}"));
        Settle(game);
        var spell = Cast(game, Creature("Black", cost: "{1}{B}"), P1, settle: false);
        Pay(game, it, "{1}{B}", settle: false);
        Pool(game, mana, P1);
        Settle(game);
        Assert.Equal((zone, zone == Zone.Battlefield || !pays && mana == "{2}" ? 0 : Symbols(mana) is ["2"] ? 2 : 1), (In(game, spell), game.P1().Pool.Total));
    }

    [Theory]
    [InlineData(true, Zone.Graveyard, Zone.Battlefield)]
    [InlineData(false, Zone.Exile, Zone.Exile)]
    public void Carrionette_drags_a_creature_along_from_the_graveyard_unless_2_is_paid(bool pays, Zone own, Zone theirs)
    {
        var game = Start(new Do("Foe"), new Do(yes: pays));
        var foe = Foe(game);
        var it = Play(game, "Carrionette", "{1}{B}");
        Assert.False(Offered(game, it, "{2}{B}{B}"));
        Dies(game, it);
        Pay(game, it, "{2}{B}{B}", settle: false);
        Pool(game, "{2}", P1);
        Settle(game);
        Assert.Equal((own, theirs, pays ? 0 : 2), (In(game, it), In(game, foe), game.P1().Pool.Total));
    }

    [Theory]
    [InlineData(4, 2, 2)]
    [InlineData(3, 1, 1)]
    [InlineData(1, 1, 0)]
    public void War_Cadence_makes_each_blocker_cost_x(int lands, int asked, int blockers)
    {
        var game = Start();
        var (mine, foe, other) = (Mine(game), Foe(game), Foe(game, name: "Other"));
        var it = Play(game, "War Cadence", "{2}{R}");
        Pay(game, it, "{2}{R}", x: true);
        for (var i = 0; i < lands; i++) Put(game, "Plains", P1);
        Assert.Equal(blockers, Blocks(game, [mine], [.. new[] { (foe, mine), (other, mine) }.Take(asked)]).Split(' ', StringSplitOptions.RemoveEmptyEntries).Length);
        Assert.Equal(2 * blockers, game.State.Battlefield.Count(x => x.Tapped && x.Controller == P1));
    }

    [Theory]
    [InlineData("{2}", true, "1/1")]
    [InlineData("{2}", false, "2/2")]
    [InlineData("{1}", true, "2/2")]
    public void Nakaya_Shade_grows_unless_the_other_player_pays(string mana, bool pays, string pt)
    {
        var game = Start(null, new Do(yes: pays));
        var it = Play(game, "Nakaya Shade", "{1}{B}");
        Pay(game, it, "{B}", settle: false);
        Pool(game, mana, P1);
        Settle(game);
        Assert.Equal(pt, PT(game, it));
        Next(game, P1);
        Assert.Equal("1/1", PT(game, it));
    }

    [Theory]
    [InlineData("{1}", true, false)]
    [InlineData("{1}", false, true)]
    [InlineData("", true, true)]
    public void Rhystic_Deluge_taps_a_creature_unless_its_controller_pays(string mana, bool pays, bool tapped)
    {
        var game = Start(new Do("Foe"), new Do(yes: pays));
        var foe = Foe(game);
        var it = Play(game, "Rhystic Deluge", "{2}{U}");
        Pay(game, it, "{U}", settle: false);
        Pool(game, mana, P1);
        Pool(game, "{1}");
        Settle(game);
        Assert.Equal((tapped, 1), (Tapped(game, foe), game.P0().Pool.Total));
    }

    [Fact]
    public void Voltaic_Construct_untaps_an_artifact_creature()
    {
        var game = Start(new Do("Mine|Stone|Ornithopter"));
        var (mine, stone, bird) = (Mine(game), Put(game, Thing("Stone", "{1}", "Artifact"), P0), Put(game, "Ornithopter"));
        Tap(game, mine, stone, bird);
        var it = Play(game, "Voltaic Construct", "{4}");
        Pay(game, it, "{2}");
        Assert.Equal((true, true, false), (Tapped(game, mine), Tapped(game, stone), Tapped(game, bird)));
    }

    [Fact]
    public void Vigean_Graftmage_gives_its_counters_away_and_untaps_who_has_one()
    {
        var game = Start(new Do("Mine|Test Bear"));
        var mine = Mine(game);
        var it = Play(game, "Vigean Graftmage", "{2}{U}");
        Assert.Equal((2, "2/2"), (Counters(game, it), PT(game, it)));
        var bear = Cast(game, Bear);
        Assert.Equal((1, 1), (Counters(game, it), Counters(game, bear)));
        Tap(game, mine, bear);
        Pay(game, it, "{1}{U}");
        Assert.Equal((true, false), (Tapped(game, mine), Tapped(game, bear)));
    }

    // ---- Mana ---------------------------------------------------------------------------------------------------

    [Fact]
    public void Karametras_Acolyte_taps_for_devotion_to_green()
    {
        var game = Start();
        var it = Play(game, "Karametra's Acolyte", "{3}{G}");
        Assert.Equal(1, Makes(game, it, Color.Green));
        Put(game, "Elvish Archdruid");
        Put(game, "Seedcradle Witch");
        Put(game, "Elvish Archdruid", P1);
        game.Emit(new Untapped(it));
        Assert.Equal(4, Makes(game, it, Color.Green));
    }

    [Fact]
    public void Alena_Kessig_Trapper_taps_for_the_greatest_power_that_entered_this_turn()
    {
        var game = Start();
        var it = Play(game, "Alena, Kessig Trapper", "{4}{R}");
        Assert.Equal((true, 4), (Has(game, it, "FirstStrike"), Makes(game, it, Color.Red)));
        Mine(game, 7);
        Next(game, P0);
        game.Emit(new Untapped(it));
        Assert.True(Makes(game, it, Color.Red) <= 0);
        game.Emit(new Untapped(it));
        Mine(game, 3);
        Mine(game, 5);
        Foe(game, 9);
        Dies(game, Mine(game, 8));
        Assert.Equal(5, Makes(game, it, Color.Red));
    }

    [Theory]
    [InlineData("Swamp", "B")]
    [InlineData("Bayou", "")]
    [InlineData("Wastes", "")]
    public void Star_Compass_makes_the_colors_of_its_controllers_basic_lands(string land, string mana)
    {
        var game = Start();
        Put(game, "Island", P1);
        Land(game, "Mishra's Factory");
        Land(game, land);
        var it = Play(game, "Star Compass", "{2}");
        Assert.True(Tapped(game, it));
        Assert.Equal(mana, TapsFor(game, it));
    }

    // ---- What something else becomes ----------------------------------------------------------------------------

    [Fact]
    public void Omnibian_makes_a_creature_a_3_3_Frog_that_keeps_its_abilities_and_counters()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 5, 6, has: "Flying");
        Count(game, foe, "+1/+1", 1);
        var it = Play(game, "Omnibian", "{1}{G}{G}{U}");
        Pay(game, it, "{T}");
        Assert.Equal(("4/4 Green Creature Frog", true), (Looks(game, foe), Has(game, foe, "Flying")));
        Next(game, P1);
        Assert.Equal("6/7 Green Creature Bear", Looks(game, foe));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void Fendeep_Summoner_animates_up_to_two_Swamps_that_are_Swamps_still(int swamps)
    {
        var game = Start(new Do("Swamp"));
        var all = Enumerable.Range(0, swamps).Select(_ => Land(game, "Swamp")).ToList();
        var it = Play(game, "Fendeep Summoner", "{4}{B}");
        Pay(game, it, "{T}");
        var made = all.Where(x => Looks(game, x) == "3/5 Colorless Creature Land Swamp Treefolk Warrior").ToList();
        Assert.Equal(Math.Min(2, swamps), made.Count);
        Assert.Equal("B", TapsFor(game, made[0]));
        Next(game, P1);
        Assert.All(all, x => Assert.Equal("Colorless Land Swamp", Looks(game, x)));
    }

    [Fact]
    public void Liquimetal_Coating_makes_any_permanent_an_artifact_too()
    {
        var game = Start(new Do("Plains"));
        var land = Put(game, "Plains", P1);
        var it = Play(game, "Liquimetal Coating", "{2}");
        Pay(game, it, "{T}");
        Assert.Equal("Colorless Artifact Land Plains", Looks(game, land));
        Next(game, P1);
        Assert.Equal("Colorless Land Plains", Looks(game, land));
    }

    [Fact]
    public void Liquimetal_Torque_makes_a_nonland_permanent_an_artifact_too_or_mana()
    {
        var game = Start(new Do("Plains|Foe"));
        Put(game, "Plains", P1);
        var foe = Foe(game);
        var it = Play(game, "Liquimetal Torque", "{2}");
        Assert.Equal("C", TapsFor(game, it));
        Pay(game, it, "{T}", "becomes an artifact");
        Assert.Equal("4/5 Green Artifact Creature Bear", Looks(game, foe));
        Next(game, P1);
        Assert.Equal("4/5 Green Creature Bear", Looks(game, foe));
    }

    [Fact]
    public void The_Mechanist_makes_Clues_for_noncreature_spells_and_flying_Constructs_of_them()
    {
        var game = Start(new Do("Sol Ring|Clue"));
        Land(game, "Sol Ring");
        var it = Play(game, "The Mechanist, Aerial Artisan", "{2}{U}");
        Cast(game, Bear);
        Assert.Empty(Tokens(game));
        Cast(game, Thing("Trick", "{1}", "Sorcery"));
        var clue = Tokens(game).Single().Id;
        Assert.Equal("Colorless Artifact Clue", Looks(game, clue));
        Pay(game, it, "{T}");
        Assert.Equal(("3/1 Colorless Artifact Creature Clue Construct", true), (Looks(game, clue), Has(game, clue, "Flying")));
        Next(game, P1);
        Assert.Equal(("Colorless Artifact Clue", false), (Looks(game, clue), Has(game, clue, "Flying")));
        Pay(game, clue, "{2}");
        Assert.Equal((1, 0), (Hand(game), Tokens(game).Count));
    }

    [Fact]
    public void Ersatz_Gnomes_make_a_spell_colorless_for_good_and_a_permanent_for_the_turn()
    {
        var game = Start(new Do("Foe|Test Bear"));
        var foe = Foe(game);
        var it = Play(game, "Ersatz Gnomes", "{3}");
        var spell = Cast(game, Bear, settle: false);
        Pay(game, it, "{T}", "target spell", settle: false);
        ResolveTop(game);
        Assert.Empty(Now(game, spell).Colors);
        Settle(game);
        game.Emit(new Untapped(it));
        Pay(game, it, "{T}", "target permanent");
        Assert.Equal(("2/2 Colorless Creature Bear", "4/5 Colorless Creature Bear"), (Looks(game, spell), Looks(game, foe)));
        Next(game, P1);
        Assert.Equal(("2/2 Colorless Creature Bear", "4/5 Green Creature Bear"), (Looks(game, spell), Looks(game, foe)));
    }

    [Fact]
    public void Vodalian_Mystic_colors_an_instant_or_sorcery_spell_as_its_controller_chooses()
    {
        var game = Start(new Do(says: "Black"));
        var it = Play(game, "Vodalian Mystic", "{1}{U}");
        Cast(game, Bear, settle: false);
        Assert.False(Offered(game, it));
        Settle(game);
        var spell = Cast(game, "Opt", P1, settle: false);
        Assert.Equal([Color.Blue], Now(game, spell).Colors);
        Pay(game, it, "{T}", settle: false);
        ResolveTop(game);
        Assert.Equal([Color.Black], Now(game, spell).Colors);
    }

    [Fact]
    public void Tundra_Kavu_makes_a_land_a_Plains_or_an_Island_and_nothing_else()
    {
        var game = Start(new Do("Karakas", says: "Island"));
        var land = Land(game, "Karakas");
        var it = Play(game, "Tundra Kavu", "{2}{R}");
        Pay(game, it, "{T}");
        Assert.Equal(("Colorless Land Island", "U", 0), (Looks(game, land), TapsFor(game, land), Abilities(game, land).Count));
        Next(game, P0);
        Assert.Equal(("Colorless Land", "W"), (Looks(game, land), TapsFor(game, land)));
        Wants(game, "Karakas", says: "Plains");
        Pay(game, it, "{T}");
        Assert.Equal("Colorless Land Plains", Looks(game, land));
    }

    // ---- What a creature can't do -------------------------------------------------------------------------------

    [Theory]
    [InlineData(true, Zone.Graveyard)]
    [InlineData(false, Zone.Battlefield)]
    public void Hurr_Jackal_keeps_a_creature_from_regenerating(bool used, Zone zone)
    {
        var game = Start(new Do("Drudge Skeletons"));
        var bones = Put(game, "Drudge Skeletons", P1);
        var it = Play(game, "Hurr Jackal", "{R}");
        Pay(game, bones, "{B}", by: P1);
        if (used) Pay(game, it, "{T}");
        Cast(game, "Murder");
        Assert.Equal(zone, In(game, bones));
    }

    [Theory]
    [InlineData("Tower of Coireall", "{2}", "Foe")]
    [InlineData("Jhessian Balmgiver", "{1}{W}{U}", "")]
    [InlineData("Merfolk Sovereign", "{1}{U}{U}", "")]
    [InlineData("Goblin Smuggler", "{2}{R}", "")]
    [InlineData("Crafty Pathmage", "{2}{U}", "")]
    [InlineData("Deserter's Disciple", "{1}{R}", "")]
    public void Tower_of_Coireall_Jhessian_Balmgiver_Merfolk_Sovereign_Goblin_Smuggler_Crafty_Pathmage_and_Deserters_Disciple_make_a_creature_unblockable_this_turn(string name, string cost, string blocked)
    {
        var game = Start(new Do("Mine"));
        var (mine, foe, wall) = (Mine(game, 1, 4, "Merfolk"), Foe(game), Foe(game, type: "Wall", name: "Wall"));
        var it = Play(game, name, cost);
        Pay(game, it, "{T}", "be blocked");
        Count(game, mine, "+1/+1", 4);
        Assert.Equal(blocked, Blocks(game, [mine], (foe, mine), (wall, mine)));
        game.Emit(new CombatEnded());
        Next(game, P0);
        game.Emit(new Untapped(mine));
        Assert.Equal("Foe Wall", Blocks(game, [mine], (foe, mine), (wall, mine)));
    }

    [Theory]
    [InlineData("Goblin Smuggler", true)]
    [InlineData("Deserter's Disciple", false)]
    public void Goblin_Smuggler_helps_on_the_turn_it_comes_and_Deserters_Disciple_waits(string name, bool atOnce)
    {
        var game = Start(new Do("Mine"));
        Mine(game, 2, 2);
        var it = Cast(game, name);
        Assert.Equal(atOnce, Offered(game, it, "", "be blocked"));
        Next(game, P1);
        Next(game, P0);
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.True(Offered(game, it, "", "be blocked"));
    }

    [Theory]
    [InlineData("Jhessian Balmgiver", "Foe Mine Big Jhessian Balmgiver")]
    [InlineData("Merfolk Sovereign", "Merfolk Sovereign")]
    [InlineData("Goblin Smuggler", "Foe Mine")]
    [InlineData("Crafty Pathmage", "Foe Mine Crafty Pathmage")]
    [InlineData("Deserter's Disciple", "Mine")]
    [InlineData("Tower of Coireall", "Foe Mine Big")]
    public void Jhessian_Balmgiver_Merfolk_Sovereign_Goblin_Smuggler_Crafty_Pathmage_Deserters_Disciple_and_Tower_of_Coireall_may_target_just_these(string name, string targets)
    {
        var game = Start();
        Mine(game, 2, 2);
        Foe(game, 2, 2);
        Foe(game, 3, 3, name: "Big");
        var it = Put(game, name);
        List<string> legal = [];
        foreach (var wish in new[] { "Foe", "Mine", "Big", name })
        {
            Wants(game, wish);
            if (!Offered(game, it, "", "be blocked")) continue;
            Pay(game, it, "{T}", "be blocked", settle: false);
            if (game.State.Stack.Last().Targets.Single().Object is { } at && game.State.Object(at).Card.Name == wish) legal.Add(wish);
            Settle(game);
            game.Emit(new Untapped(it));
        }
        Assert.Equal(targets, string.Join(" ", legal));
    }

    [Fact]
    public void Deserters_Disciple_cant_help_a_creature_grown_too_strong_in_the_meantime()
    {
        var game = Start(new Do("Mine"));
        var (mine, foe) = (Mine(game, 2, 2), Foe(game));
        var it = Play(game, "Deserter's Disciple", "{1}{R}");
        Pay(game, it, "{T}", settle: false);
        game.Emit(new CountersChanged(mine, "+1/+1", 1));
        Settle(game);
        Assert.Equal("Foe", Blocks(game, [mine], (foe, mine)));
    }

    [Fact]
    public void Jhessian_Balmgiver_prevents_the_next_damage()
    {
        var game = Start(new Do("P0"));
        var it = Play(game, "Jhessian Balmgiver", "{1}{W}{U}");
        Pay(game, it, "{T}", "prevent");
        Hit(game, Foe(game), P0, 3);
        Hit(game, it, P0, 1);
        Assert.Equal(17, Life(game));
    }

    [Fact]
    public void Merfolk_Sovereign_strengthens_its_controllers_other_Merfolk()
    {
        var game = Start();
        var (mine, bear, foe) = (Mine(game, type: "Merfolk"), Mine(game), Foe(game, type: "Merfolk"));
        var it = Play(game, "Merfolk Sovereign", "{1}{U}{U}");
        Assert.Equal(("4/5", "3/4", "4/5", "2/2"), (PT(game, mine), PT(game, bear), PT(game, foe), PT(game, it)));
    }

    [Theory]
    [InlineData("Foe")]
    [InlineData("Mine")]
    public void Thundersong_Trumpeter_stops_a_creature_from_attacking_and_blocking(string target)
    {
        var game = Start(new Do(target));
        var (mine, foe, free) = (Mine(game), Foe(game), Mine(game, name: "Free"));
        var it = Play(game, "Thundersong Trumpeter", "{R}{W}");
        Pay(game, it, "{T}");
        Attacks(game, mine, free);
        Assert.Equal((target != "Mine", true), (game.State.Object(mine).Attacking, game.State.Object(free).Attacking));
        Combat(game, Step.DeclareBlockers, [mine, free], (foe, free));
        Assert.Equal(target != "Foe", game.State.Object(foe).Blocks(free));
        game.Emit(new CombatEnded());
        Next(game, P1);
        Assert.True(Attacks(game, foe));
    }

    [Fact]
    public void Goblin_Rimerunner_stops_a_blocker_and_hastens_itself_for_snow()
    {
        var game = Start(new Do("Foe"));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Goblin Rimerunner", "{2}{R}");
        Assert.False(Offered(game, it, "{R}", "haste"));
        Put(game, "Snow-Covered Mountain");
        Pay(game, it, text: "haste");
        Assert.True(Has(game, it, "Haste"));
        Pay(game, it, "{T}", "can't block");
        Assert.Equal("", Blocks(game, [mine], (foe, mine)));
        game.Emit(new CombatEnded());
        Next(game, P0);
        game.Emit(new Untapped(mine));
        Assert.Equal((false, "Foe"), (Has(game, it, "Haste"), Blocks(game, [mine], (foe, mine))));
    }

    // ---- Returned to hands and libraries ------------------------------------------------------------------------

    [Fact]
    public void Rescue_Girl_returns_another_permanent_of_her_controller_in_their_own_turn()
    {
        var game = Start(new Do("Foe|Rescue Girl, First Responder|Mine"));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Rescue Girl, First Responder", "{2}{W}");
        Pay(game, it, "{T}");
        Assert.Equal(("Hand,Battlefield,Battlefield", true), (Zones(game, mine, foe, it), Has(game, it, "Flying")));
        Mine(game);
        Next(game, P1);
        game.Emit(new Untapped(it));
        Assert.False(Offered(game, it));
    }

    [Fact]
    public void Murasa_Rootgrazer_puts_a_basic_land_down_and_takes_one_up()
    {
        var game = Start(new Do("Bayou|Forest"));
        var it = Play(game, "Murasa Rootgrazer", "{G}{W}");
        var (bayou, forest) = (Hold(game, "Bayou"), Hold(game, "Forest"));
        PlayLand(game, "Plains");
        Pay(game, it, "{T}", "you may put");
        Assert.Equal(("Hand,Battlefield", false, true), (Zones(game, bayou, forest), Tapped(game, forest), Has(game, it, "Vigilance")));
        game.MoveToZone(bayou, Zone.Battlefield);
        game.Emit(new Untapped(it));
        Pay(game, it, "{T}", "return target");
        Assert.Equal("Battlefield,Hand", Zones(game, bayou, forest));
    }

    [Fact]
    public void Tel_Jilad_Stylus_puts_a_permanent_its_controller_owns_on_the_bottom_whoever_controls_it()
    {
        var game = Start(new Do("Foe|Mine"));
        var (mine, foe) = (Mine(game), Foe(game));
        game.Emit(new ControlChanged(mine, P1));
        game.Emit(new ControlChanged(foe, P0));
        var it = Play(game, "Tel-Jilad Stylus", "{1}");
        Pay(game, it, "{T}");
        Assert.Equal((mine, Zone.Battlefield), (game.P0().Library[^1], In(game, foe)));
    }

    [Fact]
    public void Salvaging_Station_returns_cheap_artifacts_and_may_untap_when_a_creature_dies()
    {
        var game = Start(new Do("Ornithopter|Mind Stone|Sol Ring"));
        var it = Play(game, "Salvaging Station", "{6}");
        var (bird, stone, theirs) = (Dead(game, "Ornithopter"), Dead(game, "Mind Stone"), Dead(game, "Sol Ring", P1));
        Assert.False(Offered(game, it));
        var ring = Dead(game, "Sol Ring");
        Pay(game, it, "{T}");
        Assert.Equal("Graveyard,Graveyard,Graveyard,Battlefield", Zones(game, bird, stone, theirs, ring));
        Dies(game, Foe(game));
        Assert.False(Tapped(game, it));
        Tap(game, it);
        Wants(game, "", yes: false);
        Dies(game, Foe(game));
        Assert.True(Tapped(game, it));
    }

    [Fact]
    public void Karakas_returns_a_legendary_creature_to_its_owner()
    {
        var game = Start(new Do("Foe|Legend"));
        var foe = Foe(game);
        var it = PlayLand(game, "Karakas");
        Assert.Equal("W", TapsFor(game, it));
        Assert.False(Offered(game, it, text: "return"));
        var legend = Put(game, Creature("Legend") with { Supertypes = ["Legendary"] }, P1);
        Pay(game, it, "{T}", "return");
        Assert.Equal("Battlefield,Hand", Zones(game, foe, legend));
    }

    /// <summary>"Only during your turn, before attackers are declared": where it's offered, of these steps.</summary>
    static string OfferedIn(Game game, ObjectId it, params ObjectId[] attackers)
    {
        List<string> steps = [];
        void Look()
        {
            game.Emit(new Untapped(it));
            if (Offered(game, it)) steps.Add((game.State.ActivePlayer == P0 ? "" : "their ") + game.State.Step);
        }
        foreach (var whose in new[] { P0, P1 })
        {
            Next(game, whose, Step.Upkeep);
            Look();
            Begin(game, Step.Main1, whose);
            Look();
            if (whose == P1) break;
            foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.EndCombat, Step.Main2 })
            {
                Combat(game, step, attackers);
                Look();
            }
            game.Emit(new CombatEnded());
        }
        return string.Join(", ", steps);
    }

    [Theory]
    [InlineData("Hua Tuo, Honored Physician")]
    [InlineData("Coastal Wizard")]
    [InlineData("Stone Catapult")]
    [InlineData("Cao Cao, Lord of Wei")]
    public void Hua_Tuo_Coastal_Wizard_Stone_Catapult_and_Cao_Cao_act_only_before_attackers_in_their_own_turn(string name)
    {
        var game = Start();
        var mine = Mine(game);
        Tap(game, Foe(game));
        Put(game, Bear, P0, Zone.Graveyard);
        Assert.Equal("Upkeep, Main1, BeginCombat", OfferedIn(game, Put(game, name), mine));
    }

    [Fact]
    public void Hua_Tuo_puts_a_creature_card_of_its_controller_on_top()
    {
        var game = Start(new Do("Shock|Foe|Test Bear"));
        var it = Play(game, "Hua Tuo, Honored Physician", "{1}{G}{G}");
        Dead(game, "Shock");
        Put(game, Creature("Foe"), P1, Zone.Graveyard);
        Assert.False(Offered(game, it));
        var card = Put(game, Bear, P0, Zone.Graveyard);
        Pay(game, it, "{T}");
        Assert.Equal(card, game.P0().Library[0]);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Junktroller_puts_any_card_from_a_graveyard_on_the_bottom_of_its_owners_library(int whose)
    {
        var game = Start(new Do("Shock"));
        var it = Play(game, "Junktroller", "{4}");
        var card = Dead(game, "Shock", new(whose));
        Pay(game, it, "{T}");
        Assert.Equal((card, true), (game.State.Player(new(whose)).Library[^1], Has(game, it, "Defender")));
    }

    [Fact]
    public void Essence_Reliquary_returns_a_permanent_with_its_controllers_Auras_on_it_in_their_turn()
    {
        var game = Start(new Do("Foe|Essence Reliquary|Mine"));
        var (mine, other, foe) = (Mine(game), Mine(game, name: "Other"), Foe(game));
        ObjectId[] auras = [Put(game, "Holy Strength"), Put(game, "Unholy Strength"), Put(game, "Pacifism", P1), Put(game, "Holy Strength")];
        foreach (var aura in auras) game.Emit(new Attached(aura, aura == auras[3] ? other : mine));
        var it = Play(game, "Essence Reliquary", "{2}{W}");
        Pay(game, it, "{T}");
        Assert.Equal("Hand,Hand,Hand,Graveyard,Battlefield,Battlefield,Battlefield", Zones(game, mine, auras[0], auras[1], auras[2], auras[3], foe, it));
        Next(game, P1);
        game.Emit(new Untapped(it));
        Assert.False(Offered(game, it));
    }

    [Theory]
    [InlineData("Mine", "Hand,Hand,Battlefield")]
    [InlineData("Wizard Mentor", "Hand,Battlefield,Battlefield")]
    public void Wizard_Mentor_returns_itself_and_a_creature_of_its_controller_perhaps_itself(string target, string zones)
    {
        var game = Start(new Do("Foe|" + target));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Wizard Mentor", "{2}{U}");
        Pay(game, it, "{T}");
        Assert.Equal(zones, Zones(game, it, mine, foe));
    }

    [Fact]
    public void Coastal_Wizard_returns_itself_and_another_creature()
    {
        var game = Start(new Do("Coastal Wizard|Foe"));
        var it = Play(game, "Coastal Wizard", "{2}{U}{U}");
        Assert.False(Offered(game, it));
        var (mine, foe) = (Mine(game), Foe(game));
        Pay(game, it, "{T}");
        Assert.Equal(("Hand,Battlefield,Hand", 1), (Zones(game, it, mine, foe), Hand(game, P1)));
    }

    [Theory]
    [InlineData("Llanowar Elves", 0, Zone.Battlefield)]
    [InlineData("Elvish Archdruid", 1, Zone.Graveyard)]
    [InlineData("Elvish Archdruid", 2, Zone.Battlefield)]
    public void Agadeem_Occultist_takes_a_creature_card_no_dearer_than_its_Allies_are_many(string card, int allies, Zone zone)
    {
        var game = Start(new Do("Test Bear|" + card));
        Put(game, Bear, P0, Zone.Graveyard);
        for (var i = 0; i < allies; i++) Mine(game, type: "Ally");
        Foe(game, type: "Ally");
        var it = Play(game, "Agadeem Occultist", "{2}{B}");
        var dead = Dead(game, card, P1);
        Pay(game, it, "{T}");
        Assert.Equal(zone, In(game, dead));
        if (zone == Zone.Battlefield) Assert.Equal(P0, Owns(game, dead));
    }

    [Fact]
    public void Tolsimir_Wolfblood_strengthens_green_and_white_and_brings_one_Voja()
    {
        var game = Start();
        var (green, white, foe) = (Mine(game), Mine(game, cost: "{W}"), Foe(game));
        var it = Play(game, "Tolsimir Wolfblood", "{4}{G}{W}");
        Assert.Equal(("4/5", "4/5", "4/5", "3/4"), (PT(game, green), PT(game, white), PT(game, foe), PT(game, it)));
        Pay(game, it, "{T}");
        var voja = Tokens(game).Single();
        Assert.Equal(("4/4 White Green Creature Wolf", "Voja"), (Looks(game, voja.Id), voja.Card.Name));
        game.Emit(new Untapped(it));
        Pay(game, it, "{T}");
        Assert.Single(Tokens(game));
    }

    // ---- Damage -------------------------------------------------------------------------------------------------

    [Fact]
    public void Jagged_Scar_Archers_count_the_Elves_and_shoot_a_flier_with_their_power()
    {
        var game = Start(new Do("Foe|Bird"));
        var (foe, bird) = (Foe(game), Foe(game, 4, 6, name: "Bird", has: "Flying"));
        Mine(game, type: "Elf");
        Foe(game, type: "Elf", name: "Elf");
        var it = Play(game, "Jagged-Scar Archers", "{1}{G}{G}");
        Assert.Equal("2/2", PT(game, it));
        Mine(game, type: "Elf");
        Pay(game, it, "{T}");
        Assert.Equal(("3/3", "0 3"), (PT(game, it), Damages(game, foe, bird)));
    }

    [Fact]
    public void Sifs_Spearmaster_deals_its_power_to_the_opponent()
    {
        var game = Start(new Do("P0|P1"));
        var it = Play(game, "Sif's Spearmaster", "{2}{R}");
        Count(game, it, "+1/+1", 2);
        Pay(game, it, "{T}");
        Assert.Equal("20:17", Lives(game));
    }

    [Fact]
    public void Ben_Ben_shoots_an_attacker_with_its_controllers_untapped_Mountains()
    {
        var game = Start(new Do("Other|Foe"));
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        var it = Play(game, "Ben-Ben, Akki Hermit", "{2}{R}{R}");
        for (var i = 0; i < 3; i++) Put(game, "Mountain");
        Land(game, "Mountain");
        Put(game, "Forest");
        Put(game, "Mountain", P1);
        Assert.False(Offered(game, it));
        Next(game, P1);
        Attacks(game, foe);
        Pay(game, it, "{T}");
        Assert.Equal("3 0", Damages(game, foe, other));
    }

    [Fact]
    public void Kilnmouth_Dragon_is_amplified_by_Dragon_cards_and_deals_damage_by_its_counters()
    {
        var game = Start(new Do("P1|Shivan Dragon|Kilnmouth Dragon"));
        for (var i = 0; i < 2; i++) Hold(game, "Shivan Dragon");
        Hold(game, "Shock");
        var it = Play(game, "Kilnmouth Dragon", "{5}{R}{R}");
        Assert.Equal(("11/11", true, 3), (PT(game, it), Has(game, it, "Flying"), Hand(game)));
        Pay(game, it, "{T}");
        Assert.Equal("20:14", Lives(game));
    }

    [Theory]
    [InlineData("now", 1, "3/3")]
    [InlineData("before it resolves", 0, "2/2")]
    [InlineData("next turn", 0, "2/2")]
    public void Kelsien_grows_with_experience_from_the_creatures_he_marked_that_die_this_turn(string dies, int experience, string pt)
    {
        var game = Start(new Do("Mine|Foe"));
        Mine(game);
        var foe = Foe(game);
        var it = Play(game, "Kelsien, the Plague", "{R}{W}{B}");
        Assert.True(Has(game, it, "Vigilance") && Has(game, it, "Haste"));
        Pay(game, it, "{T}", settle: false);
        if (dies == "before it resolves") game.MoveToZone(foe, Zone.Graveyard);
        Settle(game);
        if (dies == "next turn") Next(game, P1);
        if (dies != "before it resolves")
        {
            Assert.Equal(dies == "now" ? 1 : 0, Damage(game, foe));
            Dies(game, foe);
        }
        Assert.Equal((experience, pt), (Experience(game), PT(game, it)));
    }

    [Theory]
    [InlineData("P0", "2 0 0")]
    [InlineData("P1", "0 2 0")]
    public void Brigid_shoots_every_attacker_or_blocker_of_a_player(string who, string damage)
    {
        var game = Start(new Do(who));
        var (mine, foe, idle) = (Mine(game), Foe(game), Foe(game, name: "Idle"));
        var it = Play(game, "Brigid, Hero of Kinsbaile", "{2}{W}{W}");
        Blocks(game, [mine], (foe, mine));
        Pay(game, it, "{T}");
        Assert.Equal((damage, 0, true), (Damages(game, mine, foe, idle), Damage(game, it), Has(game, it, "FirstStrike")));
    }

    [Fact]
    public void Cuombajj_Witches_deal_1_damage_where_each_player_says()
    {
        var game = Start(new Do("Foe"), new Do("Shy|Mine"));
        var (mine, foe, shy) = (Mine(game), Foe(game), Foe(game, name: "Shy", has: "Hexproof"));
        var it = Play(game, "Cuombajj Witches", "{B}{B}");
        Pay(game, it, "{T}");
        Assert.Equal(("1 1 0", "20:20"), (Damages(game, mine, foe, shy), Lives(game)));
    }

    [Fact]
    public void Fireslinger_hurts_its_controller_too()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        var it = Play(game, "Fireslinger", "{1}{R}");
        Pay(game, it, "{T}");
        Assert.Equal((1, "19:20"), (Damage(game, foe), Lives(game)));
    }

    [Theory]
    [InlineData(0, Zone.Graveyard)]
    [InlineData(2, Zone.Battlefield)]
    public void Psionic_Entity_deals_2_damage_and_3_to_itself(int counters, Zone zone)
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Psionic Entity", "{4}{U}");
        Count(game, it, "+1/+1", counters);
        Pay(game, it, "{T}");
        Assert.Equal(("20:18", zone), (Lives(game), In(game, it)));
        if (counters > 0) Assert.Equal(3, Damage(game, it));
    }

    [Fact]
    public void Femeref_Archers_shoot_an_attacker_with_flying()
    {
        var game = Start(new Do("Foe|Idle|Bird"));
        var (foe, idle, bird) = (Foe(game), Foe(game, name: "Idle", has: "Flying"), Foe(game, name: "Bird", has: "Flying"));
        var it = Play(game, "Femeref Archers", "{2}{G}");
        Assert.False(Offered(game, it));
        Next(game, P1);
        Attacks(game, foe, bird);
        Pay(game, it, "{T}");
        Assert.Equal("0 0 4", Damages(game, foe, idle, bird));
    }

    [Theory]
    [InlineData("Scattershot Archer", "{G}", "0 1 0 1", 0, "20:20")]
    [InlineData("Fire Ants", "{2}{R}", "1 0 1 0", 0, "20:20")]
    [InlineData("Subterranean Spirit", "{3}{R}{R}", "1 0 1 0", 0, "20:20")]
    [InlineData("Hammerfist Giant", "{4}{R}{R}", "4 0 4 0", 4, "16:16")]
    [InlineData("Spear Spewer", "{R}", "0 0 0 0", 0, "19:19")]
    public void Scattershot_Archer_Fire_Ants_Subterranean_Spirit_Hammerfist_Giant_and_Spear_Spewer_hurt_all_of_their_kind(string name, string cost, string damage, int own, string lives)
    {
        var game = Start();
        ObjectId[] all = [Mine(game, 3, 9), Mine(game, 3, 9, has: "Flying"), Foe(game, 3, 9), Foe(game, 3, 9, has: "Flying")];
        var it = Play(game, name, cost);
        game.Emit(new CountersChanged(it, "+1/+1", 3));
        Pay(game, it, "{T}");
        Assert.Equal((damage, own, lives), (Damages(game, all), Damage(game, it), Lives(game)));
        Assert.Equal(name == "Spear Spewer", Has(game, it, "Defender"));
        if (name != "Subterranean Spirit") return;
        var (slash, murder) = (Hold(game, "Flame Slash"), Hold(game, "Murder"));
        foreach (var id in all) game.MoveToZone(id, Zone.Exile);
        Assert.Equal((false, true), (CanCast(game, slash), CanCast(game, murder)));
    }

    [Fact]
    public void Fire_Ants_and_Subterranean_Spirit_spare_themselves_one_by_its_words_and_one_by_its_protection()
    {
        var game = Start();
        var (ants, spirit) = (Put(game, "Fire Ants"), Put(game, "Subterranean Spirit"));
        Count(game, ants, "+1/+1", 3);
        Pay(game, ants, "{T}");
        Assert.Equal("0 0", Damages(game, ants, spirit));
        Pay(game, spirit, "{T}");
        Assert.Equal("1 0", Damages(game, ants, spirit));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Goblin_Snowman_neither_deals_nor_takes_combat_damage_as_it_blocks_but_pelts_the_attacker(bool pelts)
    {
        var game = Start(new Do("Idle|Foe"));
        var (foe, idle, mine) = (Foe(game), Foe(game, name: "Idle"), Mine(game));
        var it = Play(game, "Goblin Snowman", "{3}{R}");
        Assert.False(Offered(game, it));
        Next(game, P1);
        Assert.Equal("Goblin Snowman Mine", Blocks(game, [foe, idle], (it, foe), (mine, idle)));
        if (pelts) Pay(game, it, "{T}");
        Assert.Equal(pelts ? "1 0" : "0 0", Damages(game, foe, idle));
        Combat(game, Step.CombatDamage, [foe, idle], (it, foe), (mine, idle));
        Assert.Equal((Zone.Battlefield, pelts ? "1 3 0" : "0 3 0", Zone.Graveyard), (In(game, it), Damages(game, foe, idle, it), In(game, mine)));
    }

    [Fact]
    public void Crossbow_Infantry_shoots_an_attacker_or_a_blocker()
    {
        var game = Start(new Do("Idle|Foe"));
        var (mine, foe, idle) = (Mine(game), Foe(game), Foe(game, name: "Idle"));
        var it = Play(game, "Crossbow Infantry", "{1}{W}");
        Assert.False(Offered(game, it));
        Blocks(game, [mine], (foe, mine));
        Pay(game, it, "{T}");
        Wants(game, "Idle|Mine");
        game.Emit(new Untapped(it));
        Pay(game, it, "{T}");
        Assert.Equal("1 1 0", Damages(game, mine, foe, idle));
    }

    [Fact]
    public void Heartless_Hidetsugu_halves_each_players_own_life_rounding_the_damage_down()
    {
        var game = Start();
        game.Emit(new LifeChanged(P1, -5, "test"));
        var it = Play(game, "Heartless Hidetsugu", "{3}{R}{R}");
        Pay(game, it, "{T}");
        Assert.Equal("10:8", Lives(game));
    }

    // ---- Creatures that die -------------------------------------------------------------------------------------

    [Theory]
    [InlineData(false, Zone.Battlefield)]
    [InlineData(true, Zone.Graveyard)]
    public void Adarkar_Valkyrie_brings_back_another_creature_that_dies_this_turn_under_its_controllers_control(bool late, Zone zone)
    {
        var game = Start(new Do("Adarkar Valkyrie|Foe"));
        var foe = Foe(game);
        var it = Play(game, "Adarkar Valkyrie", "{4}{W}{W}");
        Assert.True(Has(game, it, "Flying") && Has(game, it, "Vigilance"));
        Pay(game, it, "{T}");
        if (late) Next(game, P1);
        Dies(game, foe);
        Assert.Equal((zone, late ? P1 : P0), (In(game, foe), Owns(game, foe)));
        Dies(game, it);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Stone_Catapult_destroys_a_tapped_nonblack_creature()
    {
        var game = Start(new Do("Foe|Black|Tapped"));
        var (foe, black) = (Foe(game), Foe(game, cost: "{B}", name: "Black"));
        var it = Play(game, "Stone Catapult", "{4}{B}");
        Tap(game, black);
        Assert.False(Offered(game, it));
        var tapped = Foe(game, name: "Tapped");
        Tap(game, tapped);
        Pay(game, it, "{T}");
        Assert.Equal("Battlefield,Battlefield,Graveyard", Zones(game, foe, black, tapped));
    }

    [Theory]
    [InlineData(0, Zone.Graveyard)]
    [InlineData(-1, Zone.Battlefield)]
    public void Intrepid_Hero_destroys_a_creature_with_power_4_or_greater_if_it_still_has_it(int change, Zone zone)
    {
        var game = Start(new Do("Small|Foe"));
        var (small, foe) = (Foe(game, 3, 3, name: "Small"), Foe(game));
        var it = Play(game, "Intrepid Hero", "{2}{W}");
        Pay(game, it, "{T}", settle: false);
        if (change != 0) game.Emit(new CountersChanged(foe, "-1/-1", 1));
        Settle(game);
        Assert.Equal((Zone.Battlefield, zone), (In(game, small), In(game, foe)));
    }

    [Fact]
    public void Merfolk_Assassin_destroys_a_creature_with_islandwalk()
    {
        var game = Start(new Do("Bog Wraith|Segovian Leviathan"));
        var wraith = Put(game, "Bog Wraith", P1);
        var it = Play(game, "Merfolk Assassin", "{U}{U}");
        Assert.False(Offered(game, it));
        var leviathan = Put(game, "Segovian Leviathan", P1);
        Pay(game, it, "{T}");
        Assert.Equal("Battlefield,Graveyard", Zones(game, wraith, leviathan));
    }

    [Theory]
    [InlineData("Miracle Worker", "Pacifism", "Graveyard,Battlefield,Battlefield")]
    [InlineData("Devout Harpist", "Unholy Strength", "Battlefield,Graveyard,Battlefield")]
    public void Miracle_Worker_and_Devout_Harpist_destroy_an_Aura_on_their_own_or_on_any_creature(string name, string second, string zones)
    {
        var game = Start(new Do("Genju of the Fens|Unholy Strength|Pacifism"));
        var (mine, foe, swamp) = (Mine(game), Foe(game), Land(game, "Swamp"));
        var (pacifism, strength, genju) = (Put(game, "Pacifism", P1), Put(game, "Unholy Strength", P1), Put(game, "Genju of the Fens"));
        game.Emit(new Attached(pacifism, mine));
        game.Emit(new Attached(strength, foe));
        game.Emit(new Attached(genju, swamp));
        var it = Play(game, name, "{W}");
        Pay(game, it, "{T}");
        Assert.Equal((zones, Zone.Graveyard), (Zones(game, pacifism, strength, genju), In(game, second == "Pacifism" ? pacifism : strength)));
    }

    [Fact]
    public void Giltspire_Avenger_destroys_who_hurt_its_controller_this_turn()
    {
        var game = Start(new Do("Idle|Foe"));
        var (foe, idle) = (Foe(game), Foe(game, name: "Idle"));
        var it = Play(game, "Giltspire Avenger", "{G}{W}{U}");
        Hit(game, foe, P0, 1);
        Hit(game, idle, P1, 1);
        Next(game, P0);
        Assert.False(Offered(game, it));
        Attacks(game, it);
        Assert.Equal("3/3", PT(game, it));
        Hit(game, foe, P0, 1, combat: false);
        game.Emit(new Untapped(it));
        Pay(game, it, "{T}");
        Assert.Equal("Graveyard,Battlefield", Zones(game, foe, idle));
    }

    // ---- Cards drawn, discarded and exiled ----------------------------------------------------------------------

    [Fact]
    public void Gwendlyn_Di_Corci_makes_a_player_discard_in_her_controllers_turn()
    {
        var game = Start(new Do("P1"));
        Hold(game, "Shock", P1);
        Hold(game, "Shock", P1);
        var it = Play(game, "Gwendlyn Di Corci", "{U}{B}{B}{R}");
        Pay(game, it, "{T}");
        Assert.Equal((1, 1), (Hand(game, P1), game.P1().Graveyard.Count));
        game.Emit(new Untapped(it));
        Wants(game, "P0");
        Hold(game, "Shock");
        Pay(game, it, "{T}");
        Assert.Equal((0, 1), (Hand(game), Hand(game, P1)));
        Next(game, P1);
        game.Emit(new Untapped(it));
        Assert.False(Offered(game, it));
    }

    [Theory]
    [InlineData(3, 1)]
    [InlineData(1, 0)]
    public void Cao_Cao_makes_the_opponent_discard_two_cards_of_their_choice(int cards, int left)
    {
        var game = Start(new Do("P0|P1"), new Do("Shock"));
        for (var i = 1; i < cards; i++) Hold(game, "Shock", P1);
        var kept = Hold(game, "Opt", P1);
        var it = Play(game, "Cao Cao, Lord of Wei", "{3}{B}{B}");
        Pay(game, it, "{T}");
        Assert.Equal((left, left == 1 ? Zone.Hand : Zone.Graveyard), (Hand(game, P1), In(game, kept)));
    }

    [Fact]
    public void Temple_Bell_draws_a_card_for_each_player()
    {
        var game = Start();
        var it = Play(game, "Temple Bell", "{3}");
        Pay(game, it, "{T}");
        Assert.Equal((1, 1), (Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData("Glow", Zone.Graveyard)]
    [InlineData("Stone", Zone.Graveyard)]
    [InlineData("None", Zone.Battlefield)]
    public void Loran_may_destroy_an_artifact_or_enchantment_and_draws_with_the_opponent(string target, Zone zone)
    {
        var game = Start(new Do("Foe|P1|" + target, few: true));
        var foe = Foe(game);
        var glow = Put(game, Thing(target, "{1}", target == "Glow" ? "Enchantment" : "Artifact"), P1);
        if (target == "None") Wants(game, "Nothing", few: true);
        var it = Play(game, "Loran of the Third Path", "{2}{W}");
        Assert.Equal((zone, Zone.Battlefield, true), (In(game, glow), In(game, foe), Has(game, it, "Vigilance")));
        Pay(game, it, "{T}");
        Assert.Equal((1, 1), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Unlicensed_Hearse_takes_two_cards_from_one_graveyard_and_is_as_big_as_its_load()
    {
        var game = Start(new Do("Shock|Opt|Mine"));
        Mine(game);
        var (shock, opt, giant) = (Dead(game, "Shock"), Dead(game, "Opt", P1), Dead(game, "Opt", P1));
        Put(game, "Opt", P1, Zone.Exile);
        var it = Play(game, "Unlicensed Hearse", "{2}");
        Pay(game, it, "{T}", "exile up to two");
        Assert.Equal("Exile,Graveyard,Graveyard", Zones(game, shock, opt, giant));
        game.Emit(new Untapped(it));
        Pay(game, it, "{T}", "exile up to two");
        Assert.Equal("Exile,Exile,Exile", Zones(game, shock, opt, giant));
        Assert.Equal("Colorless Artifact Vehicle", Looks(game, it));
        Use(game, it, "crew");
        Assert.Equal("3/3 Colorless Artifact Creature Vehicle", Looks(game, it));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Thraben_Heretic_exiles_a_creature_card_from_a_graveyard(int whose)
    {
        var game = Start(new Do("Shock|Test Bear"));
        var it = Play(game, "Thraben Heretic", "{1}{W}");
        var shock = Dead(game, "Shock", new(whose));
        Assert.False(Offered(game, it));
        var bear = Put(game, Bear, new(whose), Zone.Graveyard);
        Pay(game, it, "{T}");
        Assert.Equal("Graveyard,Exile", Zones(game, shock, bear));
    }

    [Theory]
    [InlineData("", "Exile,Exile")]
    [InlineData("Mangara dies", "Graveyard,Exile")]
    [InlineData("the target is gone", "Battlefield,Hand")]
    public void Mangara_of_Corondor_is_exiled_with_a_permanent(string first, string zones)
    {
        var game = Start(new Do("Plains"));
        var land = Put(game, "Plains", P1);
        var it = Play(game, "Mangara of Corondor", "{1}{W}{W}");
        Pay(game, it, "{T}", settle: false);
        if (first == "Mangara dies") game.MoveToZone(it, Zone.Graveyard);
        if (first == "the target is gone") game.MoveToZone(land, Zone.Hand);
        Settle(game);
        Assert.Equal(zones, Zones(game, it, land));
    }

    // ---- As many as there are -----------------------------------------------------------------------------------

    [Fact]
    public void Sea_Gate_Loremaster_draws_for_each_Ally()
    {
        var game = Start();
        Mine(game, type: "Ally");
        Mine(game);
        Foe(game, type: "Ally");
        var it = Play(game, "Sea Gate Loremaster", "{4}{U}");
        Pay(game, it, "{T}");
        Assert.Equal(2, Hand(game));
    }

    [Fact]
    public void Immaculate_Magistrate_puts_a_counter_for_each_Elf_on_any_creature()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        Mine(game, type: "Elf");
        Mine(game);
        Foe(game, type: "Elf", name: "Elf");
        var it = Play(game, "Immaculate Magistrate", "{3}{G}");
        Pay(game, it, "{T}");
        Assert.Equal((2, 0), (Counters(game, foe), Counters(game, it)));
    }

    [Fact]
    public void Wellwisher_gains_a_life_for_each_Elf_of_both_players()
    {
        var game = Start();
        Mine(game, type: "Elf");
        Foe(game, type: "Elf");
        Foe(game);
        var it = Play(game, "Wellwisher", "{1}{G}");
        Pay(game, it, "{T}");
        Assert.Equal("23:20", Lives(game));
    }

    [Fact]
    public void Powerstone_Shard_taps_for_each_Shard()
    {
        var game = Start();
        var it = Play(game, "Powerstone Shard", "{3}");
        Assert.Equal(1, Makes(game, it));
        Put(game, "Powerstone Shard");
        Put(game, "Powerstone Shard");
        Put(game, "Powerstone Shard", P1);
        Put(game, "Mind Stone");
        game.Emit(new Untapped(it));
        Pool(game, "");
        Makes(game, it);
        Assert.Equal((3, 0), (game.P0().Pool.Total, Colors.All.Sum(game.P0().Pool.Of)));
    }

    [Fact]
    public void Overgrown_Battlement_taps_for_each_defender()
    {
        var game = Start();
        var it = Play(game, "Overgrown Battlement", "{1}{G}");
        Assert.Equal((1, true), (Makes(game, it, Color.Green), Has(game, it, "Defender")));
        Mine(game, has: "Defender");
        Mine(game);
        Foe(game, has: "Defender");
        game.Emit(new Untapped(it));
        Assert.Equal(2, Makes(game, it, Color.Green));
    }

    [Fact]
    public void Otherworld_Atlas_draws_for_each_player_by_its_charge()
    {
        var game = Start();
        var it = Play(game, "Otherworld Atlas", "{4}");
        for (var i = 0; i < 2; i++)
        {
            Pay(game, it, "{T}", "charge counter on");
            game.Emit(new Untapped(it));
        }
        Assert.Equal(2, Counters(game, it, "charge"));
        Pay(game, it, "{T}", "each player draws");
        Assert.Equal((2, 2, 2), (Hand(game), Hand(game, P1), Counters(game, it, "charge")));
    }

    [Fact]
    public void Nardole_returns_with_a_counter_and_taps_for_blue_for_each_to_cast_noncreature_spells()
    {
        var game = Start();
        var it = Play(game, "Nardole, Resourceful Cyborg", "{1}{U}");
        Assert.True(Makes(game, it, Color.Blue) <= 0);
        Dies(game, it);
        Assert.Equal((Zone.Battlefield, 1), (In(game, it), Counters(game, it)));
        Count(game, it, "charge", 1);
        game.Emit(new SummoningSicknessCleared(P0));
        var spell = Put(game, Thing("Trick", "{U}{U}", "Sorcery"), P0, Zone.Hand);
        var creature = Put(game, Creature("Fish", cost: "{U}{U}"), P0, Zone.Hand);
        var dear = Put(game, Thing("Dear", "{U}{U}{U}", "Sorcery"), P0, Zone.Hand);
        Assert.Equal((true, false, false), (Castable(game, spell, ""), Castable(game, creature, ""), Castable(game, dear, "")));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        Settle(game);
        Assert.Equal((Zone.Graveyard, true), (In(game, spell), Tapped(game, it)));
        Dies(game, it);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    // ---- Control ------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData("Rubinia Soulsinger", "{2}{G}{W}{U}", "Foe")]
    [InlineData("Willow Satyr", "{2}{G}{G}", "Legend")]
    public void Rubinia_Soulsinger_and_Willow_Satyr_keep_a_creature_while_they_stay_tapped(string name, string cost, string target)
    {
        var game = Start(new Do("Foe|Legend", yes: false));
        var legend = Put(game, Creature("Legend") with { Supertypes = ["Legendary"] }, P1);
        var foe = target == "Foe" ? Foe(game) : legend;
        if (target != "Foe") Foe(game);
        var it = Play(game, name, cost);
        Pay(game, it, "{T}");
        Assert.Equal(P0, Owns(game, foe));
        Untaps(game, P1);
        Untaps(game, P0);
        Assert.Equal((true, P0), (Tapped(game, it), Owns(game, foe)));
        Wants(game, "", yes: true);
        Untaps(game, P0);
        Assert.Equal((false, P1), (Tapped(game, it), Owns(game, foe)));
    }

    [Theory]
    [InlineData("Rubinia Soulsinger", "untaps", 1)]
    [InlineData("Rubinia Soulsinger", "dies", 1)]
    [InlineData("Rubinia Soulsinger", "changes hands", 1)]
    [InlineData("Rubinia Soulsinger", "is tapped again", 1)]
    [InlineData("Willow Satyr", "is tapped again", 1)]
    [InlineData("Callous Oppressor", "is tapped again", 1)]
    [InlineData("Willow Satyr", "dies", 1)]
    [InlineData("Willow Satyr", "changes hands", 1)]
    [InlineData("Callous Oppressor", "changes hands", 0)]
    [InlineData("Callous Oppressor", "dies", 1)]
    [InlineData("Callous Oppressor", "untaps", 1)]
    public void Rubinia_Soulsinger_Willow_Satyr_and_Callous_Oppressor_give_the_creature_back(string name, string when, int whose)
    {
        var game = Start(new Do("Legend"), new Do(says: "Goblin"));
        var legend = Put(game, Creature("Legend") with { Supertypes = ["Legendary"] }, P1);
        var it = Cast(game, name);
        game.Emit(new SummoningSicknessCleared(P0));
        Pay(game, it, "{T}", settle: false);
        if (when == "is tapped again")
        {
            game.Emit(new Untapped(it));
            Tap(game, it);
        }
        Settle(game);
        if (when != "is tapped again") Assert.Equal(P0, Owns(game, legend));
        if (when == "untaps") game.Emit(new Untapped(it));
        if (when == "dies") Dies(game, it);
        if (when == "changes hands") game.Emit(new ControlChanged(it, P1));
        Settle(game);
        Assert.Equal(new PlayerId(whose), Owns(game, legend));
    }

    [Theory]
    [InlineData("untaps", "Graveyard")]
    [InlineData("dies", "Graveyard")]
    [InlineData("changes hands", "Battlefield")]
    public void Merieke_Ri_Berit_keeps_a_creature_and_destroys_it_as_she_untaps_or_leaves(string when, string zone)
    {
        var game = Start(new Do("Drudge Skeletons"));
        var bones = Put(game, "Drudge Skeletons", P1);
        var it = Play(game, "Merieke Ri Berit", "{W}{U}{B}");
        Use(game, it, "gain control");
        Assert.Equal((true, P0), (Tapped(game, it), Owns(game, bones)));
        Untaps(game, P0);
        Assert.Equal((true, P0), (Tapped(game, it), Owns(game, bones)));
        Pay(game, bones, "{B}", by: P0);
        if (when == "untaps") game.Emit(new Untapped(it));
        if (when == "dies") Dies(game, it);
        if (when == "changes hands") game.Emit(new ControlChanged(it, P1));
        Settle(game);
        Assert.Equal((zone, P1), (Zones(game, bones), Owns(game, bones)));
    }

    [Fact]
    public void Merieke_Ri_Berit_untapped_with_another_activation_in_response_destroys_only_the_creature_she_had()
    {
        var game = Start(new Do("Foe|Idle"));
        var (foe, idle) = (Foe(game), Foe(game, name: "Idle"));
        var it = Play(game, "Merieke Ri Berit", "{W}{U}{B}");
        Use(game, it, "gain control");
        game.Emit(new Untapped(it));
        game.CheckStateAndTriggers();
        Assert.Single(game.State.Stack);
        Wants(game, "Idle");
        Use(game, it, "gain control");
        Assert.Equal(("Graveyard,Battlefield", P0), (Zones(game, foe, idle), Owns(game, idle)));
        game.Emit(new Untapped(it));
        Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, idle));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Callous_Oppressor_cant_take_the_type_the_opponent_chose_and_may_stay_tapped(bool untaps)
    {
        var game = Start(new Do("Foe|Elf", yes: untaps), new Do(says: "Bear"));
        var foe = Foe(game);
        var it = Play(game, "Callous Oppressor", "{1}{U}{U}");
        var elf = Foe(game, type: "Elf", name: "Elf");
        Pay(game, it, "{T}");
        Assert.Equal((P1, P0), (Owns(game, foe), Owns(game, elf)));
        Untaps(game, P0);
        Assert.Equal((!untaps, untaps ? P1 : P0), (Tapped(game, it), Owns(game, elf)));
    }

    [Theory]
    [InlineData("Mine", true)]
    [InlineData("Stone", true)]
    [InlineData("Forest", true)]
    [InlineData("Glow", false)]
    public void Bazaar_Trader_gives_an_artifact_creature_or_land_away_for_good(string target, bool legal)
    {
        var game = Start(new Do($"P1|Foe|{target}|Bazaar Trader"));
        Mine(game);
        Put(game, Thing("Stone", "{1}", "Artifact"), P0);
        Put(game, Thing("Glow", "{1}", "Enchantment"), P0);
        Land(game, "Forest");
        Foe(game);
        var it = Play(game, "Bazaar Trader", "{1}{R}");
        Pay(game, it, "{T}");
        Next(game, P1);
        Next(game, P0);
        Assert.Equal((legal ? 1 : 0, legal ? P0 : P1), (On(game, target, P1), Owns(game, it)));
    }

    [Fact]
    public void Homeward_Path_gives_every_creature_back_to_its_owner()
    {
        var game = Start();
        var (mine, foe, land) = (Mine(game), Foe(game), Put(game, "Plains", P1));
        game.Emit(new ControlChanged(mine, P1));
        game.Emit(new ControlChanged(foe, P0));
        game.Emit(new ControlChanged(land, P0));
        var it = PlayLand(game, "Homeward Path");
        Assert.Equal("C", TapsFor(game, it));
        Pay(game, it, "{T}", "gains control");
        Assert.Equal((P0, P1, P0), (Owns(game, mine), Owns(game, foe), Owns(game, land)));
    }

    [Theory]
    [InlineData(2, false, 1)]
    [InlineData(3, false, 0)]
    [InlineData(3, true, 1)]
    public void Beguiler_of_Wills_takes_a_creature_no_stronger_than_its_controllers_creatures_are_many(int creatures, bool fewer, int whose)
    {
        var game = Start(new Do("Big|Foe|Beguiler of Wills"));
        var (foe, _) = (Foe(game, 3, 3), Foe(game, name: "Big"));
        List<ObjectId> mine = [.. Enumerable.Range(1, creatures - 1).Select(_ => Mine(game))];
        var it = Play(game, "Beguiler of Wills", "{3}{U}{U}");
        Pay(game, it, "{T}", settle: false);
        if (fewer) game.MoveToZone(mine[0], Zone.Graveyard);
        Settle(game);
        Assert.Equal(new PlayerId(whose), Owns(game, foe));
        foreach (var gone in mine) Dies(game, gone);
        Next(game, P1);
        Assert.Equal(new PlayerId(whose), Owns(game, foe));
    }

    [Theory]
    [InlineData("Shock", 1)]
    [InlineData("Plains", 0)]
    public void Valentina_makes_Villains_Heroes_and_has_a_Hero_connive_as_a_sorcery(string card, int counters)
    {
        var game = Start(new Do($"Mine|Valentina Allegra de Fontaine|Crook|{card}"));
        var (mine, crook, foe) = (Mine(game), Mine(game, type: "Villain", name: "Crook"), Foe(game, type: "Villain"));
        Hold(game, card);
        var it = Play(game, "Valentina Allegra de Fontaine", "{2}{B}");
        Assert.Equal("3/4 Green Creature Hero Villain|2/3 Black Creature Human Spy Villain|4/5 Green Creature Villain", string.Join("|", new[] { crook, it, foe }.Select(x => Looks(game, x))));
        OnlyAsASorcery(game, it, "");
        Pay(game, it, "{T}");
        Assert.Equal((counters, 0, 0, 1, 1), (Counters(game, crook), Counters(game, mine), Counters(game, it), Hand(game), game.P0().Graveyard.Count));
    }

    // ---- Siblings of what was mended ----------------------------------------------------------------------------

    [Theory]
    [InlineData(false, "4/8", "4/5")]
    [InlineData(true, "4/5", "4/5")]
    public void Endoskeleton_untapped_before_its_ability_resolves_does_nothing(bool untapped, string first, string later)
    {
        var game = Start(new Do("Foe"));
        var (foe, it) = (Foe(game), Put(game, "Endoskeleton"));
        Pay(game, it, "{2}{T}", settle: false);
        if (untapped)
        {
            game.Emit(new Untapped(it));
            Tap(game, it);
        }
        Settle(game);
        Assert.Equal(first, PT(game, foe));
        game.Emit(new Untapped(it));
        Settle(game);
        Assert.Equal(later, PT(game, foe));
    }

    [Theory]
    [InlineData("Reflecting Pool", "Wastes", "C")]
    [InlineData("Reflecting Pool", "Karakas", "W")]
    [InlineData("Naga Vitalist", "Wastes", "C")]
    [InlineData("Harvester Druid", "Wastes", "")]
    public void Reflecting_Pool_and_Naga_Vitalist_make_colorless_mana_and_Harvester_Druid_only_colors(string name, string land, string mana)
    {
        var game = Start();
        Land(game, land);
        Assert.Equal(mana, TapsFor(game, Put(game, name)));
    }

    [Fact]
    public void Reflecting_Pool_pays_a_colorless_cost_beside_a_land_that_could_make_colorless()
    {
        var game = Start();
        Land(game, "Wastes");
        Put(game, "Reflecting Pool");
        Assert.True(Castable(game, Hold(game, "Sol Ring"), ""));
        Assert.True(Castable(game, Put(game, Thing("Void", "{C}", "Sorcery"), P0, Zone.Hand), ""));
    }

    [Fact]
    public void Dark_Impostor_has_the_mana_ability_of_an_Elf_and_the_front_face_of_what_was_transformed()
    {
        var game = Start(new Do("Ludevic's Abomination|Llanowar Elves"));
        var (elf, egg) = (Put(game, "Llanowar Elves", P1), Put(game, "Ludevic's Test Subject // Ludevic's Abomination", P1));
        game.Emit(new Transformed(egg));
        Assert.True(Has(game, egg, "Trample"));
        var it = Play(game, "Dark Impostor", "{2}{B}");
        Assert.Equal("", TapsFor(game, it));
        Pay(game, it, "{4}{B}{B}");
        Assert.Equal("Exile,Battlefield", Zones(game, egg, elf));
        Pay(game, it, "{1}{U}", "hatchling");
        Assert.Equal(1, Counters(game, it, "hatchling"));
        Pay(game, it, "{4}{B}{B}");
        Assert.Equal(("G", false), (TapsFor(game, it), Has(game, it, "Trample")));
    }
}
