namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 033: what a permanent does as it enters and the counters it enters with, damage that is made more, less or something else, draws and mill replaced, and spells that make something into something else.</summary>
public sealed class Parcel033Tests : CardPlay
{
    static CardDefinition Body(string name, int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}", string keywords = "") =>
        Creature(name, power, toughness, type, cost) with { Subtypes = [.. type.Split(' ')], Keywords = [.. keywords.Split(' ', StringSplitOptions.RemoveEmptyEntries)] };

    static ObjectId Mine(Game game, int power = 2, int toughness = 2, string name = "Mine", string type = "Bear", string cost = "{1}{G}", string keywords = "") => Put(game, Body(name, power, toughness, type, cost, keywords), P0);

    static ObjectId Foe(Game game, int power = 2, int toughness = 2, string name = "Foe", string type = "Bear", string cost = "{1}{G}", string keywords = "") => Put(game, Body(name, power, toughness, type, cost, keywords), P1);

    static CardDefinition Rock(string name = "Rock", string cost = "{1}") => Thing(name, cost, "Artifact");

    /// <summary>An instant that does nothing, to be cast at any time.</summary>
    static CardDefinition Spark(string cost = "{1}") => Thing("Spark", cost, "Instant") with { Colors = [.. ManaCost.Parse(cost).Colored.Keys] };

    static CardDefinition Aurora => Thing("Aurora", "{2}", "Enchantment");

    static ObjectId[] Bury(Game game, CardDefinition card, int count = 1, PlayerId? who = null) => [.. Enumerable.Range(0, count).Select(_ => Put(game, card, who ?? P0, Zone.Graveyard))];

    static ObjectId[] Hold(Game game, CardDefinition card, int count = 1, PlayerId? who = null) => [.. Enumerable.Range(0, count).Select(_ => Put(game, card, who ?? P0, Zone.Hand))];

    static ObjectId[] Lands(Game game, int count, string name = "Forest", PlayerId? who = null) => [.. Enumerable.Range(0, count).Select(_ => Put(game, name, who))];

    static string Lives(Game game) => $"{Life(game)}:{Life(game, P1)}";

    static int Grave(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Graveyard.Count;

    static int Exiled(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Exile.Count;

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static ObjectId? On(Game game, ObjectId attachment) => game.State.Object(attachment).AttachedTo;

    static string PTs(Game game, params ObjectId[] ids) => string.Join(" ", ids.Select(x => PT(game, x)));

    static void Change(Game game, PlayerId who, int life)
    {
        game.ChangeLife(who, life, "test");
        Settle(game);
    }

    static void Give(Game game, ObjectId id, PlayerId to)
    {
        game.Emit(new ControlChanged(id, to));
        Settle(game);
    }

    static ObjectId Wear(Game game, string attachment, ObjectId on, PlayerId? by = null)
    {
        var id = Put(game, attachment, by, Zone.Hand);
        game.MoveToZone(id, Zone.Battlefield, by ?? P0, attachTo: on);
        Settle(game);
        return id;
    }

    /// <summary>Leaves this many cards in a library.</summary>
    static void Deplete(Game game, int left = 0, PlayerId? of = null)
    {
        foreach (var id in game.State.Player(of ?? P0).Library.Skip(left).ToList()) game.MoveToZone(id, Zone.Exile);
    }

    /// <summary>Ends the turn and plays these steps of the next one, which is <paramref name="player"/>'s, as the engine does.</summary>
    static void Turn(Game game, PlayerId player, params Step[] steps)
    {
        game.Emit(new CombatEnded());
        typeof(Game).GetMethod("Cleanup", Hidden).Invoke(game, null);
        game.Emit(new PoolEmptied(P0));
        game.Emit(new PoolEmptied(P1));
        game.Emit(new TurnBegan(game.State.Turn + 1, player));
        if (!steps.Contains(Step.Untap)) game.Emit(new SummoningSicknessCleared(player));
        foreach (var step in steps.DefaultIfEmpty(Step.Main1)) Combat(game, step, []);
    }

    /// <summary>Casts a card with just this mana in the pool, whatever part of it is for {X} or a kicker, in the way named ("with escape").</summary>
    static ObjectId Spend(Game game, string card, string mana, string way = null, PlayerId? by = null, bool settle = true) => Spend(game, Hold(game, Named(card), 1, by)[0], mana, way, by, settle);

    static ObjectId Spend(Game game, ObjectId card, string mana, string way = null, PlayerId? by = null, bool settle = true)
    {
        var who = by ?? P0;
        if (way is not null)
            foreach (var less in TooLittle(mana)) Assert.Null(Way(game, card, less, way, who));
        var cast = Way(game, card, mana, way, who);
        Assert.NotNull(cast);
        game.Take(cast, who);
        Assert.Equal(0, game.State.Player(who).Pool.Total);
        if (settle) Settle(game);
        game.Emit(new SummoningSicknessCleared(who));
        return card;
    }

    static CastSpell Way(Game game, ObjectId card, string mana, string way = null, PlayerId? by = null)
    {
        var who = by ?? P0;
        Pool(game, mana, who);
        game.Emit(new PriorityGiven(who));
        return game.LegalActions(who).OfType<CastSpell>().FirstOrDefault(x => x.Card == card && (way is null ? x.Alternative == -1 : Game.AlternativeName(x.Alternative) == way));
    }

    static bool CanTurnUp(Game game, ObjectId id)
    {
        Pool(game, "");
        game.Emit(new PriorityGiven(P0));
        return game.LegalActions(P0).OfType<TurnFaceUp>().Any(x => x.Permanent == id);
    }

    [Theory]
    [InlineData("Red", "RW")]
    [InlineData("Green", "GW")]
    public void Citadel_Gate_enters_tapped_and_makes_white_or_the_chosen_color(string says, string makes)
    {
        var game = Start(new Do(says: says));
        var it = PlayLand(game, "Citadel Gate");
        Assert.True(Tapped(game, it));
        Assert.Equal(makes, TapsFor(game, it));
    }

    [Fact]
    public void Citadel_Gate_cannot_choose_white()
    {
        var game = Start(new Do(says: "White"));
        Assert.Equal(2, TapsFor(game, PlayLand(game, "Citadel Gate")).Length);
    }

    [Theory]
    [InlineData("leaves", "Graveyard,Battlefield")]
    [InlineData("stolen", "Battlefield,Battlefield")]
    [InlineData("away and back", "Battlefield,Battlefield")]
    public void Tyrannical_Pitlord_lifts_another_creature_and_takes_it_along(string how, string zones)
    {
        var game = Start(new Do("Foe|Tyrannical Pitlord|Mine"));
        ObjectId[] all = [Mine(game), Mine(game, name: "Other"), Foe(game)];
        var it = Play(game, "Tyrannical Pitlord", "{4}{B}{B}");
        Assert.Equal(("5/5 2/2 2/2", "6/6"), (PTs(game, all), PT(game, it)));
        Assert.Equal((true, false, true, true), (Has(game, all[0], "Flying"), Has(game, all[1], "Flying"), Has(game, it, "Flying"), Has(game, it, "Trample")));
        if (how == "stolen") Give(game, all[0], P1);
        if (how == "away and back")
        {
            game.MoveToZone(all[0], Zone.Exile);
            game.MoveToZone(all[0], Zone.Battlefield);
        }
        Assert.Equal(how == "away and back" ? "2/2" : "5/5", PT(game, all[0]));
        Dies(game, it);
        Assert.Equal(zones, Zones(game, all[0], all[1]));
        if (how == "stolen") Assert.Equal("2/2", PT(game, all[0]));
    }

    [Fact]
    public void Tyrannical_Pitlord_alone_chooses_nothing()
    {
        var game = Start();
        var it = Play(game, "Tyrannical Pitlord", "{4}{B}{B}");
        var late = Mine(game);
        Assert.Equal("6/6 2/2", PTs(game, it, late));
        Dies(game, it);
        Assert.Equal(Zone.Battlefield, In(game, late));
    }

    [Theory]
    [InlineData("{3}{B}{U}", 5, "5/5")]
    [InlineData("{3}{B}", 1, "3/3")]
    public void Monstrous_War_Leech_kicked_mills_and_is_as_big_as_the_greatest_mana_value(string mana, int buried, string size)
    {
        var game = Start();
        foreach (var cost in new[] { "{6}", "{1}", "{4}{U}", "{2}", "{G}" }) Top(game, Rock(cost, cost));
        Bury(game, Rock("Old", "{3}"));
        Bury(game, Rock("Theirs", "{9}"), 1, P1);
        var it = Spend(game, "Monstrous War-Leech", mana);
        Assert.Equal((buried, size), (Grave(game), PT(game, it)));
    }

    [Fact]
    public void Monstrous_War_Leech_lives_on_what_it_mills_itself()
    {
        var game = Start();
        foreach (var cost in new[] { "{1}", "{3}{U}" }) Top(game, Rock(cost, cost));
        Assert.Equal("4/4", PT(game, Spend(game, "Monstrous War-Leech", "{3}{B}{U}")));
    }

    [Fact]
    public void Heightened_Awareness_throws_the_hand_away_and_draws_one_more()
    {
        var game = Start();
        Hold(game, Rock(), 3);
        Hold(game, Rock(), 2, P1);
        var it = Play(game, "Heightened Awareness", "{3}{U}{U}");
        Assert.Equal((0, 3, 2), (Hand(game), Grave(game), Hand(game, P1)));
        Turn(game, P1, Step.Draw);
        Assert.Equal((0, 3), (Hand(game), Hand(game, P1)));
        Turn(game, P0, Step.Draw);
        Assert.Equal((2, Zone.Battlefield), (Hand(game), In(game, it)));
    }

    [Fact]
    public void Gift_of_Doom_cast_as_an_aura_gives_deathtouch_and_indestructible()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var it = Play(game, "Gift of Doom", "{4}{B}");
        Assert.Equal((true, true, mine), (Has(game, mine, "Deathtouch"), Has(game, mine, "Indestructible"), On(game, it).Value));
    }

    [Theory]
    [InlineData("Fodder|Slippery Bogle", null, "Battlefield,Graveyard,Battlefield")]
    [InlineData("Fodder|Mine", "attach", "Graveyard,Graveyard,Battlefield")]
    public void Gift_of_Doom_turned_up_for_a_creature_goes_onto_any_other(string wants, string no, string zones)
    {
        var game = Start(new Do(wants, no));
        var it = Spend(game, "Gift of Doom", "{3}", "face down");
        Assert.Equal(("2/2", false), (PT(game, it), CanTurnUp(game, it)));
        Mine(game);
        var (bogle, fodder) = (Put(game, "Slippery Bogle", P1), Mine(game, name: "Fodder"));
        Assert.True(CanTurnUp(game, it));
        game.Take(game.LegalActions(P0).OfType<TurnFaceUp>().Single(x => x.Permanent == it), P0);
        Settle(game);
        Assert.Equal(zones, Zones(game, it, fodder, bogle));
        Assert.Equal(no is null, Has(game, bogle, "Indestructible"));
    }

    [Fact]
    public void Cursed_Mirror_is_a_hasty_copy_for_a_turn()
    {
        var game = Start(new Do("Elvish Visionary"));
        Mine(game);
        Put(game, "Elvish Visionary", P1);
        var it = Play(game, "Cursed Mirror", "{2}{R}");
        Assert.Equal(("Elvish Visionary", "1/1", true, 1), (game.State.Object(it).Card.Name, PT(game, it), Has(game, it, "Haste"), Hand(game)));
        Assert.Equal("", TapsFor(game, it));
        Turn(game, P1);
        Assert.Equal(("Cursed Mirror", "Red Artifact", "R", false), (game.State.Object(it).Card.Name, Looks(game, it), TapsFor(game, it), Has(game, it, "Haste")));
    }

    [Fact]
    public void Cursed_Mirror_may_stay_itself()
    {
        var game = Start(new Do(yes: false));
        Foe(game);
        var it = Play(game, "Cursed Mirror", "{2}{R}");
        Assert.Equal(("Red Artifact", "R"), (Looks(game, it), TapsFor(game, it)));
    }

    [Theory]
    [InlineData(3, 0, true, "9/9", 1, 2)]
    [InlineData(1, 2, true, "5/5", 1, 0)]
    [InlineData(2, 0, false, "5/5", 2, 0)]
    public void Ulamogs_Despoiler_puts_two_of_their_exiled_cards_into_the_graveyard(int theirs, int mine, bool yes, string size, int left, int buried)
    {
        var game = Start(new Do(yes: yes));
        for (var i = 0; i < theirs; i++) Put(game, Rock(), P1, Zone.Exile);
        for (var i = 0; i < mine; i++) Put(game, Rock(), P0, Zone.Exile);
        var it = Play(game, "Ulamog's Despoiler", "{6}");
        Assert.Equal((size, left, buried, mine), (PT(game, it), Exiled(game, P1), Grave(game, P1), Exiled(game)));
    }

    [Theory]
    [InlineData("Rock", true, "4/3", "Hand,Battlefield,Battlefield")]
    [InlineData("Forest|Foe", true, "4/3", "Hand,Battlefield,Battlefield")]
    [InlineData("Rock", false, "3/2", "Battlefield,Battlefield,Battlefield")]
    public void Rescuer_Sphinx_takes_back_a_nonland_permanent_of_yours(string wants, bool yes, string size, string zones)
    {
        var game = Start(new Do(wants, yes: yes));
        var (rock, land, foe) = (Put(game, Rock(), P0), Put(game, "Forest"), Foe(game));
        game.Emit(new Tapped(land));
        var it = Play(game, "Rescuer Sphinx", "{2}{U}{U}");
        Assert.Equal((size, zones, true), (PT(game, it), Zones(game, rock, land, foe), Has(game, it, "Flying")));
    }

    [Fact]
    public void Rescuer_Sphinx_with_nothing_to_return_gets_no_counter()
    {
        var game = Start();
        game.Emit(new Tapped(Put(game, "Forest")));
        Assert.Equal("3/2", PT(game, Play(game, "Rescuer Sphinx", "{2}{U}{U}")));
    }

    [Fact]
    public void Thief_of_Blood_takes_every_counter_of_every_permanent()
    {
        var game = Start();
        var (mine, foe, walker) = (Mine(game), Foe(game), Put(game, "Ajani Goldmane", P1));
        Count(game, mine, "+1/+1", 2);
        Count(game, foe, "-1/-1", 1);
        var it = Play(game, "Thief of Blood", "{4}{B}{B}");
        Assert.Equal(("2/2 2/2 8/8", Zone.Graveyard, true), (PTs(game, mine, foe, it), In(game, walker), Has(game, it, "Flying")));
    }

    [Fact]
    public void Thief_of_Blood_finding_no_counters_enters_with_none()
    {
        var game = Start();
        Mine(game);
        Assert.Equal("1/1", PT(game, Play(game, "Thief of Blood", "{4}{B}{B}")));
    }

    [Fact]
    public void Overlaid_Terrain_gives_up_the_lands_and_doubles_the_later_ones()
    {
        var game = Start();
        var (mine, theirs) = (Lands(game, 3), Lands(game, 2, "Plains", P1));
        foreach (var land in mine) game.Emit(new Tapped(land));
        Play(game, "Overlaid Terrain", "{2}{G}{G}");
        Assert.Equal("Graveyard,Graveyard,Graveyard,Battlefield,Battlefield", Zones(game, [.. mine, .. theirs]));
        var spell = Hold(game, Creature("Blue", cost: "{U}{U}"))[0];
        Assert.False(Castable(game, spell, ""));
        var late = Put(game, "Forest");
        Assert.True(Castable(game, spell, ""));
        Assert.False(Castable(game, Hold(game, Creature("Mixed", cost: "{U}{R}"))[0], ""));
        Assert.Equal(("BGRUW", "W"), (string.Concat(TapsFor(game, late).Distinct()), TapsFor(game, theirs[0])));
    }

    [Theory]
    [InlineData("Fodder|Rock|Foe", "2/2", "Graveyard,Graveyard,Battlefield,Battlefield")]
    [InlineData("Fodder", "1/1", "Graveyard,Battlefield,Battlefield,Battlefield")]
    public void Shimatsu_eats_any_number_of_your_permanents(string wants, string size, string zones)
    {
        var game = Start(new Do(wants, few: true));
        ObjectId[] all = [Mine(game, name: "Fodder"), Put(game, Rock(), P0), Mine(game), Foe(game)];
        var it = Play(game, "Shimatsu the Bloodcloaked", "{3}{R}");
        Assert.Equal((size, zones), (PT(game, it), Zones(game, all)));
    }

    [Fact]
    public void Shimatsu_dies_when_it_eats_nothing()
    {
        var game = Start(new Do("nothing", few: true));
        var mine = Mine(game);
        Assert.Equal("Graveyard,Battlefield", Zones(game, Play(game, "Shimatsu the Bloodcloaked", "{3}{R}"), mine));
    }

    [Fact]
    public void Ixidron_turns_the_other_nontoken_creatures_face_down_and_counts_them()
    {
        var game = Start();
        var (mine, foe) = (Mine(game, 5, 5, keywords: "Flying"), Put(game, "Elvish Visionary", P1));
        Cast(game, "Raise the Alarm");
        var it = Play(game, "Ixidron", "{3}{U}{U}");
        Assert.Equal(("2/2 2/2 2/2", false, true), (PTs(game, mine, foe, it), Has(game, mine, "Flying"), game.State.Object(mine).FaceDown && game.State.Object(foe).FaceDown));
        Assert.All(Tokens(game), x => Assert.Equal("1/1", PT(game, x.Id)));
        Dies(game, foe);
        Assert.Equal("1/1", PT(game, it));
    }

    [Theory]
    [InlineData(7, 8, true)]
    [InlineData(8, 0, false)]
    public void Turbulent_Crater_enters_tapped_unless_they_have_eight_lands(int theirs, int mine, bool tapped)
    {
        var game = Start();
        Lands(game, theirs, "Plains", P1);
        Lands(game, mine);
        var it = PlayLand(game, "Turbulent Crater");
        Assert.Equal((tapped, "BR"), (Tapped(game, it), TapsFor(game, it)));
    }

    [Theory]
    [InlineData("", "2/3")]
    [InlineData("counter", "3/4")]
    [InlineData("their counter", "2/3")]
    [InlineData("aura", "3/4")]
    [InlineData("their aura", "2/3")]
    [InlineData("equipment", "3/4")]
    public void Heir_of_the_Ancient_Fang_asks_for_a_modified_creature(string how, string size)
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        if (how == "counter") Count(game, mine, "-1/-1", 1);
        if (how == "their counter") Count(game, foe, "+1/+1", 1);
        if (how.EndsWith("aura")) Wear(game, "Holy Strength", mine, how == "aura" ? P0 : P1);
        if (how == "equipment") Wear(game, "Bonesplitter", mine);
        Assert.Equal(size, PT(game, Play(game, "Heir of the Ancient Fang", "{2}{G}")));
    }

    [Theory]
    [InlineData("{3}", 0, "2/1")]
    [InlineData("{4}", 0, "3/2")]
    [InlineData("{4}", 1, "2/1")]
    public void Ascendant_Packleader_looks_at_mana_value_four(string cost, int whose, string size)
    {
        var game = Start();
        Put(game, Rock(cost: cost), new(whose));
        var it = Play(game, "Ascendant Packleader", "{G}");
        Assert.Equal(size, PT(game, it));
        Cast(game, Rock("Three", "{3}"));
        Cast(game, Spark("{4}"), P1);
        Assert.Equal(size, PT(game, it));
        Cast(game, Rock("Four", "{4}"));
        Assert.Equal(size == "2/1" ? "3/2" : "4/3", PT(game, it));
    }

    [Theory]
    [InlineData(1, "4/3")]
    [InlineData(0, "3/2")]
    public void Cindering_Cutthroat_comes_bigger_once_an_opponent_lost_life(int loser, string size)
    {
        var game = Start();
        Change(game, new(loser), -1);
        Change(game, new(loser), 2);
        var it = Play(game, "Cindering Cutthroat", "{2}{R}");
        Assert.Equal((size, false), (PT(game, it), Has(game, it, "Menace")));
        Pay(game, it, "{1}{B}");
        Assert.True(Has(game, it, "Menace"));
        Turn(game, P1);
        Assert.False(Has(game, it, "Menace"));
        Assert.Equal("3/2", PT(game, Put(game, "Cindering Cutthroat")));
    }

    [Theory]
    [InlineData(0, 2, "4/3")]
    [InlineData(1, 0, "6/5")]
    public void Effortless_Master_is_the_second_spell_of_the_turn(int mine, int theirs, string size)
    {
        var game = Start();
        for (var i = 0; i < mine; i++) Cast(game, Rock());
        for (var i = 0; i < theirs; i++) Cast(game, Spark(), P1);
        var it = Play(game, "Effortless Master", "{2}{U}{R}");
        Assert.Equal((size, true, true), (PT(game, it), Has(game, it, "Vigilance"), Has(game, it, "Menace")));
    }

    [Theory]
    [InlineData("", 0, "2/2")]
    [InlineData("{R}", 0, "4/4")]
    [InlineData("{G}", 0, "2/2")]
    [InlineData("{R}", 1, "2/2")]
    public void Hotheaded_Giant_wants_another_red_spell(string cost, int whose, string size)
    {
        var game = Start();
        if (cost != "") Cast(game, Spark(cost), new PlayerId(whose));
        var it = Play(game, "Hotheaded Giant", "{3}{R}");
        Assert.Equal((size, true), (PT(game, it), Has(game, it, "Haste")));
    }

    [Fact]
    public void Freestrider_Commando_is_bigger_when_no_mana_was_spent()
    {
        var game = Start();
        Assert.Equal("3/3 5/5", PTs(game, Play(game, "Freestrider Commando", "{2}{G}"), Put(game, "Freestrider Commando")));
        var plotted = Spend(game, "Freestrider Commando", "{3}{G}", "plot");
        Assert.Equal((Zone.Exile, null), (In(game, plotted), Way(game, plotted, "", "plotted")));
        Turn(game, P1);
        Assert.Null(Way(game, plotted, "", "plotted"));
        Turn(game, P0);
        Assert.Equal("5/5", PT(game, Spend(game, plotted, "", "plotted")));
    }

    [Theory]
    [InlineData(1, "3/3 2/2")]
    [InlineData(0, "2/2 2/2")]
    public void Gev_lets_the_others_enter_bigger_once_an_opponent_lost_life(int loser, string sizes)
    {
        var game = Start();
        Change(game, new(loser), -3);
        var it = Play(game, "Gev, Scaled Scorch", "{B}{R}");
        Assert.Equal("3/2", PT(game, it));
        Assert.Equal(sizes, PTs(game, Cast(game, Bear), Foe(game)));
    }

    [Theory]
    [InlineData(true, "20:17", "Graveyard")]
    [InlineData(false, "20:19", "Battlefield")]
    public void Gev_burns_for_lizards_and_is_warded_by_life(bool pays, string lives, string zone)
    {
        var game = Start(null, new Do("Gev, Scaled Scorch", yes: pays));
        var it = Put(game, "Gev, Scaled Scorch");
        Cast(game, Bear);
        Assert.Equal("20:20", Lives(game));
        Assert.Equal("3/3", PT(game, Cast(game, Creature("Gecko", type: "Lizard"))));
        Assert.Equal("20:19", Lives(game));
        Cast(game, "Murder", P1);
        Assert.Equal((zone, lives), (Zones(game, it), Lives(game)));
    }

    [Fact]
    public void Arwen_gives_counters_equal_to_her_toughness()
    {
        var game = Start();
        var it = Play(game, "Arwen, Weaver of Hope", "{1}{G}{G}");
        Assert.Equal("2/1 3/3 2/2", PTs(game, it, Cast(game, Bear), Foe(game)));
        Count(game, it, "+1/+1", 2);
        Assert.Equal("5/5", PT(game, Mine(game)));
    }

    [Fact]
    public void Renata_counts_green_and_gives_each_other_creature_a_counter()
    {
        var game = Start();
        var it = Play(game, "Renata, Called to the Hunt", "{2}{G}{G}");
        Assert.Equal("2/3", PT(game, it));
        Put(game, Creature("Theirs", cost: "{G}{G}"), P1);
        Assert.Equal("3/3 3/3 2/2", PTs(game, Cast(game, Bear), it, Foe(game)));
        Assert.Equal("3/3 4/3", PTs(game, Mine(game, cost: "{U}{G}"), it));
    }

    [Fact]
    public void Dragonstorm_Globe_strengthens_dragons_and_makes_any_color()
    {
        var game = Start();
        var it = Play(game, "Dragonstorm Globe", "{3}");
        Assert.Equal("3/3 2/2 2/2", PTs(game, Cast(game, Creature("Wyrm", type: "Dragon")), Mine(game), Foe(game, type: "Dragon")));
        Assert.Equal("BGRUW", TapsFor(game, it));
    }

    [Fact]
    public void Oath_of_Gideon_brings_two_allies_and_loyalty()
    {
        var game = Start();
        Play(game, "Oath of Gideon", "{2}{W}");
        Assert.Equal("1/1 White Creature Ally Kor|1/1 White Creature Ally Kor", string.Join("|", Tokens(game).Select(x => Looks(game, x.Id))));
        Assert.Equal((5, 4), (Counters(game, Play(game, "Ajani Goldmane", "{2}{W}{W}"), "loyalty"), Counters(game, Put(game, "Ajani Goldmane", P1), "loyalty")));
    }

    [Fact]
    public void Bioengineered_Future_counts_the_lands_that_entered_this_turn()
    {
        var game = Start(new Do("Forest"));
        var gone = Put(game, "Forest");
        Dies(game, gone);
        Put(game, "Plains", P1);
        Play(game, "Bioengineered Future", "{1}{G}{G}");
        Assert.Equal("Lander", Tokens(game).Single().Card.Name);
        Assert.Equal("3/3 2/2", PTs(game, Cast(game, Bear), Foe(game)));
        Pay(game, Tokens(game).Single().Id, "{2}{T}");
        Assert.Equal((1, 0), (On(game, "Forest"), Tokens(game).Count));
        Assert.Equal("4/4", PT(game, Mine(game)));
        Turn(game, P0);
        Assert.Equal("2/2", PT(game, Mine(game)));
    }

    [Fact]
    public void Gorma_grows_with_deaths_and_so_do_the_nontoken_creatures_that_follow()
    {
        var game = Start();
        Dies(game, Mine(game));
        Dies(game, Foe(game));
        var it = Play(game, "Gorma, the Gullet", "{1}{B}{G}");
        Assert.Equal(("1/1 3/3 2/2", true), (PTs(game, it, Cast(game, Bear), Foe(game)), Has(game, it, "Lifelink")));
        Dies(game, Mine(game));
        Assert.Equal("2/2 4/4", PTs(game, it, Mine(game)));
        Cast(game, "Raise the Alarm");
        Assert.All(Tokens(game), x => Assert.Equal("1/1", PT(game, x.Id)));
        Dies(game, Foe(game));
        Assert.Equal("2/2", PT(game, it));
    }

    [Fact]
    public void Mysterious_Pathlighter_strengthens_creatures_with_an_adventure()
    {
        var game = Start();
        var it = Play(game, "Mysterious Pathlighter", "{2}{W}");
        var (with, without, theirs) = (Play(game, "Ardenvale Tactician // Dizzying Swoop", "{1}{W}{W}"), Cast(game, Bear), Put(game, "Ardenvale Tactician // Dizzying Swoop", P1));
        Assert.Equal(("2/2 1 0 0", true), ($"{PT(game, it)} {Counters(game, with)} {Counters(game, without)} {Counters(game, theirs)}", Has(game, it, "Flying")));
    }

    [Fact]
    public void Metallic_Mimic_is_of_the_chosen_type_and_strengthens_it()
    {
        var game = Start(new Do(says: "Elf"));
        var old = Mine(game, name: "Old", type: "Elf");
        var it = Play(game, "Metallic Mimic", "{2}");
        Assert.Equal("2/1 Colorless Artifact Creature Elf Shapeshifter", Looks(game, it));
        Assert.Equal("2/2 3/3 2/2 2/2", PTs(game, old, Cast(game, Creature("Elf", type: "Elf")), Cast(game, Bear), Foe(game, type: "Elf")));
    }

    [Fact]
    public void Arlinn_strengthens_wolves_and_werewolves()
    {
        var game = Start();
        var it = Play(game, "Arlinn, Voice of the Pack", "{4}{G}{G}");
        Use(game, it, "create");
        var wolf = Tokens(game).Single().Id;
        Assert.Equal((5, "3/3 Green Creature Wolf", 1), (Counters(game, it, "loyalty"), Looks(game, wolf), Counters(game, wolf)));
        Assert.Equal("3/3 3/3 2/2 2/2", PTs(game, Mine(game, type: "Werewolf"), Mine(game, type: "Wolf Werewolf"), Cast(game, Bear), Foe(game, type: "Wolf")));
    }

    [Fact]
    public void Archon_of_Emeria_allows_each_player_one_spell_a_turn()
    {
        var game = Start();
        var it = Play(game, "Archon of Emeria", "{2}{W}");
        var (mine, theirs, second) = (Hold(game, Rock())[0], Hold(game, Thing("Spark", "{1}", "Instant"), 1, P1)[0], Hold(game, Thing("Spark", "{1}", "Instant"), 1, P1)[0]);
        Assert.Equal((true, false, true), (Has(game, it, "Flying"), CanCast(game, mine), CanCast(game, theirs, P1)));
        Spend(game, theirs, "{1}", by: P1);
        Assert.False(CanCast(game, second, P1));
        Turn(game, P0);
        Assert.True(CanCast(game, mine));
    }

    [Fact]
    public void Archon_of_Emeria_taps_their_nonbasic_lands_alone()
    {
        var game = Start();
        Put(game, "Archon of Emeria");
        Assert.Equal((true, false, false), (Tapped(game, Put(game, "Wasteland", P1)), Tapped(game, Put(game, "Plains", P1)), Tapped(game, Put(game, "Wasteland"))));
    }

    [Theory]
    [InlineData("odd", "FT TF TF FT")]
    [InlineData("even", "TF FT FT TF")]
    public void Ashlings_Prerogative_hastens_one_half_and_taps_the_other(string says, string hastyAndTapped)
    {
        var game = Start(new Do(says: says));
        Play(game, "Ashling's Prerogative", "{1}{R}");
        ObjectId[] all = [Cast(game, Creature("Two", cost: "{1}{G}")), Cast(game, Creature("Three", cost: "{2}{G}")), Foe(game, cost: "{G}"), Put(game, "Ornithopter", P1)];
        Assert.Equal(hastyAndTapped, string.Join(" ", all.Select(x => $"{(Has(game, x, "Haste") ? 'T' : 'F')}{(Tapped(game, x) ? 'T' : 'F')}")));
    }

    [Theory]
    [InlineData("flying", "3/2", true)]
    [InlineData("+1/+1", "4/3", false)]
    public void Tizerus_Charger_escapes_with_a_counter_of_your_choice(string says, string size, bool flies)
    {
        var game = Start(new Do(says: says));
        var plain = Play(game, "Tizerus Charger", "{2}{B}");
        Assert.Empty(game.State.Object(plain).CounterMap);
        var it = Bury(game, Named("Tizerus Charger"))[0];
        Bury(game, Rock(), 4);
        Assert.Null(Way(game, it, "{4}{B}", "with escape"));
        Bury(game, Rock(), 2);
        Spend(game, it, "{4}{B}", "with escape");
        Assert.Equal((size, flies, 1, 5), (PT(game, it), Has(game, it, "Flying"), game.State.Object(it).CounterMap.Values.Sum(), Exiled(game)));
    }

    [Fact]
    public void Skyway_Robber_escaped_casts_what_it_exiled_for_free()
    {
        var game = Start(new Do("Shock|P1"));
        Put(game, Named("Shock"), P0, Zone.Exile);
        var it = Bury(game, Named("Skyway Robber"))[0];
        var bolt = Bury(game, Named("Lightning Bolt"))[0];
        Bury(game, Bear, 4);
        Spend(game, it, "{3}{U}", "with escape");
        Assert.Equal((6, true), (Exiled(game), Has(game, it, "Flying")));
        Pool(game, "");
        Fight(game, [it]);
        Assert.Equal((14, Zone.Graveyard, 5), (Life(game, P1), In(game, bolt), Exiled(game)));
        Turn(game, P0, Step.Untap);
        Fight(game, [it]);
        Assert.Equal((11, 5), (Life(game, P1), Exiled(game)));
    }

    [Fact]
    public void Skyway_Robber_cast_from_the_hand_casts_nothing()
    {
        var game = Start();
        Put(game, Named("Shock"), P0, Zone.Exile);
        Fight(game, [Play(game, "Skyway Robber", "{3}{U}")]);
        Assert.Equal((17, 1), (Life(game, P1), Exiled(game)));
    }

    [Theory]
    [InlineData("Boot Nipper", "{1}{B}", "deathtouch", "Deathtouch", "Lifelink")]
    [InlineData("Boot Nipper", "{1}{B}", "lifelink", "Lifelink", "Deathtouch")]
    [InlineData("Helica Glider", "{2}{W}", "flying", "Flying", "First strike")]
    [InlineData("Helica Glider", "{2}{W}", "first strike", "FirstStrike", "Flying")]
    [InlineData("Wingfold Pteron", "{5}{U}", "flying", "Flying", "Hexproof")]
    [InlineData("Wingfold Pteron", "{5}{U}", "hexproof", "Hexproof", "Flying")]
    [InlineData("Ferocious Tigorilla", "{3}{R}", "trample", "Trample", "Menace")]
    [InlineData("Ferocious Tigorilla", "{3}{R}", "menace", "Menace", "Trample")]
    public void Boot_Nipper_Helica_Glider_Wingfold_Pteron_and_Ferocious_Tigorilla_choose_their_counter(string name, string mana, string says, string has, string lacks)
    {
        var game = Start(new Do(says: says));
        var it = Play(game, name, mana);
        Assert.Equal((1, 1), (Counters(game, it, says), game.State.Object(it).CounterMap.Values.Sum()));
        Assert.Equal((true, false), (Has(game, it, has), Has(game, it, lacks)));
    }

    [Fact]
    public void Bosss_Chauffeur_counts_company_and_leaves_citizens()
    {
        var game = Start();
        Mine(game);
        Mine(game);
        Foe(game);
        var it = Play(game, "Boss's Chauffeur", "{4}{W}");
        Assert.Equal("3/3", PT(game, it));
        Cast(game, Bear);
        Foe(game);
        Assert.Equal("4/4", PT(game, it));
        Dies(game, it);
        Assert.Equal(4, Tokens(game).Count);
        Assert.All(Tokens(game), x => Assert.Equal("1/1 White Green Creature Citizen", Looks(game, x.Id)));
        game = Start();
        Assert.Equal("1/1", PT(game, Play(game, "Boss's Chauffeur", "{4}{W}")));
    }

    [Fact]
    public void Hamlet_Vanguard_counts_the_other_nontoken_humans_twice()
    {
        var game = Start(null, new Do("Hamlet Vanguard", yes: false));
        Mine(game, type: "Human");
        Mine(game, type: "Human");
        Mine(game);
        Foe(game, type: "Human");
        Cast(game, "Gather the Townsfolk");
        Assert.Equal(2, Tokens(game).Count);
        var it = Play(game, "Hamlet Vanguard", "{2}{G}");
        Assert.Equal("5/5", PT(game, it));
        Cast(game, "Murder", P1);
        Assert.Equal(Zone.Battlefield, In(game, it));
    }

    [Fact]
    public void Avatar_of_the_Resolute_counts_the_others_with_a_counter()
    {
        var game = Start();
        ObjectId[] all = [Mine(game), Mine(game), Foe(game), Mine(game), Mine(game)];
        Count(game, all[0], "+1/+1", 3);
        Count(game, all[1], "+1/+1", 1);
        Count(game, all[2], "+1/+1", 1);
        Count(game, all[3], "-1/-1", 1);
        var it = Play(game, "Avatar of the Resolute", "{G}{G}");
        Assert.Equal(("5/4", true, true), (PT(game, it), Has(game, it, "Reach"), Has(game, it, "Trample")));
    }

    [Fact]
    public void Canker_Abomination_shrinks_for_each_creature_of_the_opponent()
    {
        var game = Start();
        for (var i = 0; i < 3; i++) Foe(game);
        Mine(game);
        Put(game, Rock(), P1);
        var it = Play(game, "Canker Abomination", "{2}{B}{G}");
        Assert.Equal(("3/3", 3), (PT(game, it), Counters(game, it, "-1/-1")));
    }

    [Fact]
    public void Storm_Entity_counts_the_other_spells_of_the_turn()
    {
        var game = Start();
        Assert.Equal("1/1", PT(game, Play(game, "Storm Entity", "{1}{R}")));
        Cast(game, Spark(), P1);
        var it = Play(game, "Storm Entity", "{1}{R}");
        Assert.Equal(("3/3", true), (PT(game, it), Has(game, it, "Haste")));
        Turn(game, P0);
        Assert.Equal("1/1", PT(game, Play(game, "Storm Entity", "{1}{R}")));
    }

    [Fact]
    public void Ascendant_Acolyte_counts_counters_and_doubles_its_own()
    {
        var game = Start();
        var (one, two, foe) = (Mine(game), Mine(game), Foe(game));
        Count(game, one, "+1/+1", 2);
        Count(game, two, "+1/+1", 1);
        Count(game, two, "charge", 1);
        Count(game, foe, "+1/+1", 1);
        var it = Play(game, "Ascendant Acolyte", "{4}{G}");
        Assert.Equal("4/4", PT(game, it));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("4/4", PT(game, it));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("7/7", 2), (PT(game, it), Counters(game, one)));
    }

    [Fact]
    public void Diregraf_Colossus_counts_dead_zombies_and_raises_more()
    {
        var game = Start();
        Bury(game, Creature("Ghoul", type: "Zombie"), 2);
        Bury(game, Bear);
        Bury(game, Creature("Ghoul", type: "Zombie"), 1, P1);
        var it = Play(game, "Diregraf Colossus", "{2}{B}");
        Assert.Equal(("4/4", 0), (PT(game, it), Tokens(game).Count));
        Cast(game, Bear);
        Cast(game, Body("Ghoul", type: "Zombie", keywords: "Flash"), P1);
        Assert.Empty(Tokens(game));
        Cast(game, Creature("Ghoul", type: "Zombie"));
        var token = Tokens(game).Single().Id;
        Assert.Equal(("2/2 Black Creature Zombie", true), (Looks(game, token), Tapped(game, token)));
    }

    [Fact]
    public void Bloodcrazed_Paladin_counts_every_creature_that_died_this_turn()
    {
        var game = Start();
        Assert.Equal("1/1", PT(game, Put(game, "Bloodcrazed Paladin")));
        Cast(game, "Raise the Alarm", P1);
        Dies(game, Tokens(game, P1).First().Id);
        var mine = Mine(game);
        Dies(game, mine);
        game.MoveToZone(mine, Zone.Exile);
        Dies(game, Put(game, Rock(), P0));
        game.MoveToZone(Mine(game), Zone.Exile);
        var it = Play(game, "Bloodcrazed Paladin", "{1}{B}");
        Assert.Equal(("3/3", true), (PT(game, it), Has(game, it, "Flash")));
        Turn(game, P1);
        Assert.Equal("1/1", PT(game, Play(game, "Bloodcrazed Paladin", "{1}{B}")));
    }

    [Theory]
    [InlineData("{W}{U}{B}", 3)]
    [InlineData("{W}{W}{U}{2}", 2)]
    [InlineData("{W}{U}{B}{R}{G}{G}", 5)]
    public void Chamber_Sentry_has_a_counter_for_each_color_spent(string mana, int counters)
    {
        var game = Start();
        Assert.Equal($"{counters}/{counters}", PT(game, Spend(game, "Chamber Sentry", mana)));
    }

    [Fact]
    public void Chamber_Sentry_shoots_its_counters_and_comes_back()
    {
        var game = Start(new Do("P1"));
        Assert.Equal(Zone.Graveyard, In(game, Enter(game, "Chamber Sentry")));
        var it = Spend(game, "Chamber Sentry", "{W}{U}{B}");
        Pay(game, it, "{2}{T}", x: true);
        Assert.Equal((1, 18), (Counters(game, it), Life(game, P1)));
        game.Emit(new Untapped(it));
        Pay(game, it, "{3}{T}", x: true, left: 2);
        Assert.Equal((Zone.Graveyard, 17), (In(game, it), Life(game, P1)));
        Pay(game, it, "{W}{U}{B}{R}{G}");
        Assert.Equal(Zone.Hand, In(game, it));
    }

    /// <summary>Answers each choice of targets with the next of the names, and everything else as another does.</summary>
    sealed class InTurn(string names, Do rest = null) : IDecisionMaker
    {
        readonly Queue<string> _names = new(names.Split('|'));
        readonly Do _rest = rest ?? new();

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseTargets && _names.TryDequeue(out var name) ? new Do(name).Decide(state, decision) : _rest.Decide(state, decision);
    }

    /// <summary>What this much damage of each source, dealt outside combat, does: to the player or the creature.</summary>
    static string Taken(Game game, int amount, ObjectId source, params object[] hit)
    {
        var all = new List<int>();
        foreach (var x in hit)
            if (x is PlayerId player)
            {
                var before = Life(game, player);
                Hit(game, source, player, amount, combat: false);
                all.Add(before - Life(game, player));
            }
            else
            {
                var before = Damage(game, (ObjectId)x);
                Hit(game, source, (ObjectId)x, amount);
                all.Add(Damage(game, (ObjectId)x) - before);
            }
        return string.Join(" ", all);
    }

    static ObjectId[] Pile(Game game, params CardDefinition[] topFirst) => [.. topFirst.Reverse().Select(x => Top(game, x)).Reverse()];

    [Fact]
    public void Endless_Scream_enters_with_x_counters_and_adds_power_for_each()
    {
        var game = Start(new Do("Mine"));
        var (mine, other) = (Mine(game), Mine(game, name: "Other"));
        var it = Spend(game, "Endless Scream", "{3}{B}");
        Assert.Equal((3, "5/2 2/2"), (Counters(game, it, "scream"), PTs(game, mine, other)));
        Count(game, it, "scream", -2);
        Assert.Equal("3/2", PT(game, mine));
        Spend(game, "Endless Scream", "{B}");
        Assert.Equal("3/2", PT(game, mine));
    }

    [Theory]
    [InlineData(false, 2)]
    [InlineData(true, 3)]
    public void Torch_the_Tower_deals_two_or_bargained_three_and_exiles_what_would_die(bool bargains, int damage)
    {
        var asked = new Asked(new Do("Foe|Rock", yes: bargains, few: true));
        var game = Start(asked);
        var (rock, foe, other) = (Put(game, Rock(), P0), Foe(game, 4, 4), Foe(game, name: "Other"));
        Spend(game, "Torch the Tower", "{R}");
        Assert.Equal((damage, bargains ? Zone.Graveyard : Zone.Battlefield), (Damage(game, foe), In(game, rock)));
        Assert.Equal(bargains, asked.Prompts.Any(x => x.Contains("scry", StringComparison.OrdinalIgnoreCase) || x.Contains("bottom", StringComparison.OrdinalIgnoreCase)));
        Dies(game, other);
        Dies(game, foe);
        Assert.Equal("Graveyard,Exile", Zones(game, other, foe));
    }

    [Fact]
    public void Torch_the_Tower_exiles_what_it_kills_but_not_a_turn_later()
    {
        var game = Start(new Do("Foe", few: true));
        var foe = Foe(game);
        Spend(game, "Torch the Tower", "{R}");
        Assert.Equal(Zone.Exile, In(game, foe));
        var big = Foe(game, 4, 4);
        Spend(game, "Torch the Tower", "{R}");
        Turn(game, P1);
        Dies(game, big);
        Assert.Equal(Zone.Graveyard, In(game, big));
    }

    [Fact]
    public void Torch_the_Tower_burns_a_planeswalker()
    {
        var game = Start(new Do("Ajani Goldmane|Rock"));
        var (walker, _) = (Put(game, "Ajani Goldmane", P1), Put(game, Rock(), P0));
        Spend(game, "Torch the Tower", "{R}");
        Assert.Equal(1, Counters(game, walker, "loyalty"));
    }

    [Theory]
    [InlineData(false, "24 20 16")]
    [InlineData(true, "20 16 12")]
    public void Dazzling_Reflection_gains_life_and_prevents_the_creatures_next_damage(bool later, string lives)
    {
        var game = Start(new Do("Foe"));
        var (foe, other) = (Foe(game, 4, 4), Foe(game, name: "Other"));
        Play(game, "Dazzling Reflection", "{1}{W}");
        Assert.Equal(24, Life(game));
        Hit(game, other, P0, 1, combat: false);
        Assert.Equal(23, Life(game));
        Change(game, P0, 1);
        if (later) Turn(game, P1);
        var seen = new List<int>();
        for (var i = 0; i < 3; i++)
        {
            Hit(game, foe, P0, 4, combat: i == 0);
            seen.Add(Life(game));
        }
        Assert.Equal(lives, string.Join(" ", seen));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Hullbreacher_makes_a_treasure_of_all_but_the_first_draw_of_their_draw_step(int breachers)
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Hullbreacher", "{2}{U}");
        for (var i = 1; i < breachers; i++) Put(game, "Hullbreacher");
        Cast(game, "Inspiration");
        Assert.Equal((0, 2, true), (Hand(game, P1), On(game, "Treasure"), Has(game, it, "Flash")));
        Turn(game, P1, Step.Draw);
        Assert.Equal((1, 2), (Hand(game, P1), On(game, "Treasure")));
        Cast(game, "Inspiration");
        Assert.Equal((1, 4), (Hand(game, P1), On(game, "Treasure")));
        Cast(game, "Opt");
        Turn(game, P0, Step.Draw);
        Assert.Equal((2, 4), (Hand(game), On(game, "Treasure")));
    }

    [Fact]
    public void Thor_adds_one_to_the_damage_of_your_other_sources()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Thor, Asgard's Avenger", "{2}{R}{R}");
        var (mine, foe) = (Mine(game, 9, 9), Foe(game, 9, 9));
        Assert.Equal(("3 3 2 2", "2 2", "2", true), (Taken(game, 2, mine, P1, foe, P0, mine), Taken(game, 2, it, P1, foe), Taken(game, 2, foe, P1), Has(game, it, "Flying")));
        Change(game, P1, 5);
        Cast(game, "Shock");
        Assert.Equal(15, Life(game, P1));
        Fight(game, [mine, it]);
        Assert.Equal(1, Life(game, P1));
    }

    [Theory]
    [InlineData("Lizard", "3 3 3")]
    [InlineData("Mouse", "3 3 3")]
    [InlineData("Otter", "3 3 3")]
    [InlineData("Raccoon", "3 3 3")]
    [InlineData("Bear", "2 2 2")]
    public void Valley_Flamecaller_adds_one_to_the_damage_of_its_kinds(string type, string taken)
    {
        var game = Start();
        var it = Play(game, "Valley Flamecaller", "{2}{R}");
        var (mine, foe) = (Mine(game, 9, 9, type: type), Foe(game, 9, 9, type: type));
        Assert.Equal((taken, "3", "2"), (Taken(game, 2, mine, P1, foe, P0), Taken(game, 2, it, P1), Taken(game, 2, foe, P0)));
    }

    [Fact]
    public void Mechanized_Warfare_adds_one_to_red_and_artifact_sources()
    {
        var game = Start(new Do("P1"));
        Play(game, "Mechanized Warfare", "{1}{R}{R}");
        var (red, green, foe) = (Mine(game, 9, 9, cost: "{R}"), Mine(game, 9, 9), Foe(game, 9, 9, cost: "{R}"));
        var rock = Put(game, Rock(), P0);
        Assert.Equal(("3 3 2 2", "3 3 2", "2 2", "2"), (Taken(game, 2, red, P1, foe, P0, green), Taken(game, 2, rock, P1, foe, P0), Taken(game, 2, green, P1, foe), Taken(game, 2, foe, P1)));
        var before = Life(game, P1);
        Cast(game, "Shock");
        Assert.Equal(before - 3, Life(game, P1));
    }

    [Theory]
    [InlineData(0, "P1", "20:17 0 0 0")]
    [InlineData(0, "Foe", "20:20 0 0 3")]
    [InlineData(1, "P1", "20:17 0 0 0")]
    [InlineData(1, "P0", "20:20 0 0 0")]
    [InlineData(1, "Mine", "20:20 0 0 0")]
    [InlineData(1, "Rem Karolus, Stalwart Slayer", "20:20 0 2 0")]
    public void Rem_Karolus_shields_you_from_spells_and_sharpens_them_against_the_opponent(int caster, string at, string taken)
    {
        var game = Start(new Do(at), new Do(at));
        var (mine, foe) = (Mine(game, 9, 9), Foe(game, 9, 9));
        var it = Play(game, "Rem Karolus, Stalwart Slayer", "{1}{R}{W}");
        Cast(game, "Shock", new PlayerId(caster));
        Assert.Equal((taken, true, true), ($"{Lives(game)} {Damage(game, mine)} {Damage(game, it)} {Damage(game, foe)}", Has(game, it, "Flying"), Has(game, it, "Haste")));
        Assert.Equal(("2 2", "2 2"), (Taken(game, 2, mine, P1, foe), Taken(game, 2, foe, P0, mine)));
    }

    [Fact]
    public void Tor_Wauki_shoots_with_each_spell_and_sharpens_the_others_outside_combat()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Tor Wauki the Younger", "{3}{B}{R}");
        Assert.Equal((true, true), (Has(game, it, "Reach"), Has(game, it, "Lifelink")));
        Cast(game, "Shock");
        Assert.Equal("22:15", Lives(game));
        Cast(game, Rock());
        Cast(game, Spark(), P1);
        Assert.Equal("22:15", Lives(game));
        var (mine, foe) = (Mine(game, 2, 9), Foe(game, 9, 9));
        Assert.Equal(("3 3 3", "2"), (Taken(game, 2, mine, P1, foe, P0), Taken(game, 2, foe, P0)));
        Fight(game, [mine]);
        Assert.Equal(10, Life(game, P1));
    }

    [Fact]
    public void Embermaw_Hellion_adds_one_to_your_other_red_sources()
    {
        var game = Start();
        var it = Play(game, "Embermaw Hellion", "{3}{R}{R}");
        var (red, green, foe) = (Mine(game, 9, 9, cost: "{R}"), Mine(game, 9, 9), Foe(game, 9, 9, cost: "{R}"));
        Assert.Equal(("3 3 3", "2", "2", "2", true), (Taken(game, 2, red, P1, foe, P0), Taken(game, 2, green, P1), Taken(game, 2, foe, P0), Taken(game, 2, it, P1), Has(game, it, "Trample")));
        Put(game, "Embermaw Hellion");
        Assert.Equal(("4", "3"), (Taken(game, 2, red, P1), Taken(game, 2, it, P1)));
    }

    [Fact]
    public void Sulfuric_Vapors_adds_one_to_every_red_spell()
    {
        var game = Start(new Do("P1"), new Do("P0"));
        Play(game, "Sulfuric Vapors", "{3}{R}");
        Cast(game, "Shock");
        Cast(game, "Shock", P1);
        Assert.Equal("17:17", Lives(game));
        Cast(game, "Psionic Blast");
        Assert.Equal("15:13", Lives(game));
        var (mine, foe) = (Mine(game, 2, 4, cost: "{R}"), Foe(game, 2, 4));
        Cast(game, "Pyroclasm");
        Assert.Equal((3, 3, "2"), (Damage(game, mine), Damage(game, foe), Taken(game, 2, mine, P1)));
    }

    [Fact]
    public void Twinflame_Tyrant_doubles_your_damage_to_the_opponent()
    {
        var game = Start();
        var it = Play(game, "Twinflame Tyrant", "{3}{R}{R}");
        var (mine, foe) = (Mine(game, 2, 9), Foe(game, 2, 9));
        Assert.Equal(("4 4 2 2", "2", "2", true), (Taken(game, 2, mine, P1, foe, P0, mine), Taken(game, 2, foe, P0), Taken(game, 2, foe, P1), Has(game, it, "Flying")));
        Fight(game, [it]);
        Assert.Equal(8, Life(game, P1));
    }

    [Fact]
    public void Collective_Inferno_is_helped_by_creatures_and_doubles_their_kinds_damage()
    {
        var game = Start(new Do(says: "Goblin"));
        var (mine, other, foe) = (Mine(game, 2, 20, type: "Goblin", cost: "{R}"), Mine(game), Foe(game, 2, 9, type: "Goblin"));
        Spend(game, "Collective Inferno", "{2}{R}");
        Assert.Equal((true, true), (Tapped(game, mine), Tapped(game, other)));
        Assert.Equal(("4 4 4 4", "2", "2"), (Taken(game, 2, mine, P1, foe, P0, mine), Taken(game, 2, other, P1), Taken(game, 2, foe, P0)));
    }

    [Fact]
    public void The_Sound_of_Drums_drives_a_creature_on_with_double_combat_damage()
    {
        var game = Start(new Do("Foe"));
        var (foe, mine) = (Foe(game, 2, 9), Mine(game, 1, 9));
        var it = Play(game, "The Sound of Drums", "{2}{R}");
        Turn(game, P1);
        Fight(game, []);
        Assert.Equal((16, true), (Life(game), Tapped(game, foe)));
        Assert.Equal("2", Taken(game, 2, foe, P0));
        Turn(game, P1, Step.Untap);
        Fight(game, [], (mine, foe));
        Assert.Equal((14, 4), (Life(game), Damage(game, mine)));
        Dies(game, it);
        Pay(game, it, "{2}{R}");
        Assert.Equal(Zone.Hand, In(game, it));
    }

    [Fact]
    public void Goldnight_Castigator_doubles_the_damage_dealt_to_it_and_to_you()
    {
        var game = Start();
        var it = Play(game, "Goldnight Castigator", "{2}{R}{R}");
        var (mine, foe) = (Mine(game, 2, 9), Foe(game, 2, 9));
        Assert.Equal((true, true), (Has(game, it, "Flying"), Has(game, it, "Haste")));
        Assert.Equal(("4 4 2 2", "2"), (Taken(game, 2, foe, P0, it, mine, P1), Taken(game, 1, mine, P0)));
        Put(game, "Goldnight Castigator");
        Assert.Equal("4 2", Taken(game, 1, foe, P0, it));
    }

    [Theory]
    [InlineData("{1}{R}{R}", 20)]
    [InlineData("{1}{R}", 18)]
    [InlineData("{1}", 16)]
    public void Solphim_doubles_damage_outside_combat_and_becomes_indestructible_for_two_cards(string mana, int life)
    {
        var game = Start();
        var it = Play(game, "Solphim, Mayhem Dominus", "{2}{R}{R}");
        var (mine, foe) = (Mine(game, 2, 9), Foe(game, 2, 9));
        Assert.Equal(("4 4 2", "4", "2"), (Taken(game, 2, mine, P1, foe, mine), Taken(game, 2, it, P1), Taken(game, 2, foe, P1)));
        Fight(game, [mine]);
        Assert.Equal(8, Life(game, P1));
        var held = Hold(game, Rock());
        Assert.False(Offered(game, it, mana));
        held = [.. held, .. Hold(game, Rock())];
        Assert.False(Offered(game, it, ""));
        Pay(game, it, mana, x: true);
        Assert.Equal((life, "Graveyard,Graveyard", 1, true), (Life(game), Zones(game, held), Counters(game, it, "indestructible"), Has(game, it, "Indestructible")));
    }

    [Fact]
    public void Angraths_Marauders_double_all_the_damage_you_deal()
    {
        var game = Start();
        var it = Play(game, "Angrath's Marauders", "{5}{R}{R}");
        var (mine, foe) = (Mine(game, 2, 20), Foe(game, 2, 9));
        Assert.Equal(("4 4 4 4", "2"), (Taken(game, 2, mine, P1, foe, P0, mine), Taken(game, 2, foe, P0)));
        Fight(game, [it]);
        Assert.Equal(8, Life(game, P1));
    }

    [Fact]
    public void Charging_Tuskodon_doubles_its_combat_damage_to_players()
    {
        var game = Start();
        var it = Play(game, "Charging Tuskodon", "{3}{R}{R}");
        Fight(game, [it]);
        Assert.Equal((12, "2"), (Life(game, P1), Taken(game, 2, it, P1)));
        var foe = Foe(game, 0, 3);
        Turn(game, P0, Step.Untap);
        Fight(game, [it], (foe, it));
        Assert.Equal((8, 3), (Life(game, P1), game.Log.OfType<DamageDealt>().Where(x => x.Target == TargetRef.Of(foe)).Sum(x => x.Amount)));
    }

    [Theory]
    [InlineData("Lightning Bolt", 18)]
    [InlineData("Shock", 18)]
    [InlineData("Fireblast", 18)]
    public void Forethought_Amulet_holds_the_damage_of_spells_to_two(string spell, int life)
    {
        var game = Start(null, new Do("P0"));
        Play(game, "Forethought Amulet", "{5}");
        Cast(game, spell, P1, each: 8);
        Assert.Equal(life, Life(game));
        Assert.Equal("4 4", Taken(game, 4, Foe(game), P0, P1));
    }

    [Theory]
    [InlineData(3, true, true)]
    [InlineData(2, true, false)]
    [InlineData(3, false, false)]
    public void Forethought_Amulet_asks_three_mana_in_your_upkeep(int lands, bool pays, bool stays)
    {
        var game = Start(new Do(yes: pays));
        var it = Put(game, "Forethought Amulet");
        var forests = Lands(game, lands);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((stays, stays), (In(game, it) == Zone.Battlefield, forests.All(x => Tapped(game, x))));
    }

    [Fact]
    public void Crumbling_Sanctuary_takes_damage_to_players_from_their_libraries()
    {
        var game = Start(new Do("P1"));
        Play(game, "Crumbling Sanctuary", "{5}");
        Cast(game, "Lightning Bolt");
        Assert.Equal(("20:20", 0, 3), (Lives(game), Exiled(game), Exiled(game, P1)));
        var foe = Foe(game, 9, 9);
        Hit(game, foe, P0, 2);
        Assert.Equal(("20:20", 2, 3, "2"), (Lives(game), Exiled(game), Exiled(game, P1), Taken(game, 2, foe, foe)));
        Deplete(game, 1);
        Hit(game, foe, P0, 5);
        Assert.Equal((20, 0, false), (Life(game), Library(game), game.P0().Lost));
    }

    [Theory]
    [InlineData("P1", 0, 10)]
    [InlineData("P0", 5, 0)]
    public void Bruvac_doubles_what_an_opponent_mills(string at, int mine, int theirs)
    {
        var game = Start(new Do(at));
        Play(game, "Bruvac the Grandiloquent", "{2}{U}");
        Cast(game, "Tome Scour");
        Assert.Equal((mine, theirs), (Grave(game) - 1, Grave(game, P1)));
    }

    [Theory]
    [InlineData("Mine", "2 2 0")]
    [InlineData("Benevolent Hydra", "3 0 0")]
    [InlineData("Foe", "2 0 1")]
    public void Benevolent_Hydra_adds_a_counter_to_those_put_on_your_other_creatures(string at, string counters)
    {
        var game = Start(new Do(at));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Spend(game, "Benevolent Hydra", "{2}{G}{G}");
        Assert.Equal("3/3", PT(game, it));
        Cast(game, "Battlegrowth");
        Assert.Equal(counters, $"{Counters(game, it)} {Counters(game, mine)} {Counters(game, foe)}");
    }

    [Fact]
    public void Benevolent_Hydra_passes_its_counters_on()
    {
        var game = Start(new Do("Benevolent Hydra|Foe|Mine"));
        var it = Spend(game, "Benevolent Hydra", "{1}{G}{G}");
        var (mine, foe) = (Mine(game), Foe(game));
        Pay(game, it, "{T}");
        Assert.Equal("1/1 4/4 2/2", PTs(game, it, mine, foe));
        game.Emit(new Untapped(it));
        Assert.False(Offered(game, it));
        Assert.Equal("4/4", PT(game, Spend(game, "Benevolent Hydra", "{2}{G}{G}")));
    }

    [Fact]
    public void Mowu_gets_one_counter_more()
    {
        var game = Start(new Do("Mowu, Loyal Companion"));
        var it = Play(game, "Mowu, Loyal Companion", "{3}{G}");
        Assert.Equal(("3/3", true, true), (PT(game, it), Has(game, it, "Vigilance"), Has(game, it, "Trample")));
        Cast(game, "Battlegrowth");
        Assert.Equal(2, Counters(game, it));
        game = Start(new Do("Mine"));
        var mine = Mine(game);
        Put(game, "Renata, Called to the Hunt");
        Assert.Equal(2, Counters(game, Play(game, "Mowu, Loyal Companion", "{3}{G}")));
        Cast(game, "Battlegrowth");
        Assert.Equal(1, Counters(game, mine));
    }

    [Theory]
    [InlineData(1, 4, 4)]
    [InlineData(2, 8, 8)]
    public void Primal_Vigor_doubles_tokens_and_counters_for_everyone(int vigors, int tokens, int counters)
    {
        var game = Start(new Do("Foe"));
        Play(game, "Primal Vigor", "{4}{G}");
        for (var i = 1; i < vigors; i++) Put(game, "Primal Vigor");
        Cast(game, "Raise the Alarm");
        Cast(game, "Raise the Alarm", P1);
        Assert.Equal((tokens, tokens), (Tokens(game).Count, Tokens(game, P1).Count));
        Assert.Equal(counters, Counters(game, Spend(game, "Benevolent Hydra", "{2}{G}{G}")));
        var foe = Foe(game);
        Cast(game, "Battlegrowth");
        Assert.Equal(counters / 2, Counters(game, foe));
    }

    [Theory]
    [InlineData(3, Zone.Battlefield)]
    [InlineData(4, Zone.Graveyard)]
    [InlineData(6, Zone.Graveyard)]
    public void Force_Bubble_holds_three_damage_a_turn(int damage, Zone zone)
    {
        var game = Start();
        var it = Play(game, "Force Bubble", "{2}{W}{W}");
        var foe = Foe(game);
        Hit(game, foe, P0, damage);
        Assert.Equal((zone, "20:20"), (In(game, it), Lives(game)));
        if (zone == Zone.Graveyard) return;
        Assert.Equal((3, "2"), (Counters(game, it, "depletion"), Taken(game, 2, foe, P1)));
        Begin(game, Step.End);
        Assert.Equal(0, Counters(game, it, "depletion"));
        Turn(game, P1);
        Hit(game, foe, P0, 2);
        Begin(game, Step.End, P1);
        Assert.Equal((0, 20), (Counters(game, it, "depletion"), Life(game)));
    }

    [Fact]
    public void Living_Conundrum_lives_on_an_empty_library()
    {
        var game = Start(new Do("P0"));
        var it = Play(game, "Living Conundrum", "{4}{U}");
        Assert.Equal(("2/5", true, false), (PT(game, it), Has(game, it, "Hexproof"), Has(game, it, "Flying")));
        Deplete(game, 1);
        Assert.Equal("2/5", PT(game, it));
        Cast(game, "Divination");
        Assert.Equal((1, "10/10", true, true, false), (Hand(game), PT(game, it), Has(game, it, "Flying"), Has(game, it, "Vigilance"), game.P0().Lost));
        Dies(game, it);
        Cast(game, "Divination");
        Assert.True(game.P0().Lost);
    }

    [Fact]
    public void Living_Conundrum_does_not_save_the_opponent()
    {
        var game = Start(new Do("P1"));
        Put(game, "Living Conundrum");
        Deplete(game, 0, P1);
        Cast(game, "Inspiration");
        Assert.Equal((true, false), (game.P1().Lost, game.P0().Lost));
    }

    [Fact]
    public void Hyperion_lets_one_damage_through_to_you_and_your_heroes()
    {
        var game = Start();
        var it = Play(game, "Hyperion, Supreme Hero", "{4}{W}{W}{W}");
        var (hero, mine, foe) = (Mine(game, 2, 9, type: "Hero"), Mine(game, 2, 9), Foe(game, 2, 9, type: "Hero"));
        Assert.Equal(("1 1 1 5 5 5", "1"), (Taken(game, 5, foe, P0, it, hero, mine, foe, P1), Taken(game, 1, foe, P0)));
        Assert.Equal((true, true), (Has(game, it, "Flash"), Has(game, it, "Flying")));
    }

    [Fact]
    public void Djeru_finds_a_planeswalker_and_shields_yours()
    {
        var game = Start();
        Pile(game, Rock(), Named("Ajani Goldmane"), Bear);
        var it = Play(game, "Djeru, With Eyes Open", "{3}{W}{W}");
        var found = game.Find("Ajani Goldmane", Zone.Hand);
        Assert.Equal((1, true, 42), (Hand(game), Has(game, it, "Vigilance"), Library(game)));
        game.MoveToZone(found.Id, Zone.Battlefield);
        var (foe, theirs) = (Foe(game), Put(game, "Ajani Goldmane", P1));
        Hit(game, foe, found.Id, 2);
        Hit(game, foe, theirs, 2);
        Assert.Equal((3, 2, "2"), (Counters(game, found.Id, "loyalty"), Counters(game, theirs, "loyalty"), Taken(game, 2, foe, it)));
    }

    [Fact]
    public void Daunting_Defender_shields_your_clerics()
    {
        var game = Start();
        var (cleric, other, foe) = (Mine(game, 2, 9, type: "Cleric"), Mine(game, 2, 9), Foe(game, 2, 9, type: "Cleric"));
        var it = Play(game, "Daunting Defender", "{4}{W}");
        Assert.Equal(("1 1 2 2 2", "0"), (Taken(game, 2, foe, cleric, it, other, foe, P0), Taken(game, 1, foe, cleric)));
    }

    [Fact]
    public void Shield_of_the_Realm_holds_off_two_damage_of_each_source()
    {
        var game = Start(new Do("Mine"));
        var (mine, one, two) = (Mine(game, 2, 9), Foe(game, 3, 9), Foe(game, 4, 9, "Two"));
        var it = Play(game, "Shield of the Realm", "{2}");
        Assert.Equal("3", Taken(game, 3, one, mine));
        Pay(game, it, "{1}");
        Assert.Equal((mine, "1 3"), (On(game, it).Value, Taken(game, 3, one, mine, two)));
        Fight(game, [mine], (one, mine), (two, mine));
        Assert.Equal(7, Damage(game, mine));
    }

    [Fact]
    public void Orbs_of_Warding_hide_you_and_take_one_damage_of_each_creature()
    {
        var game = Start(null, new Do("P0"));
        Play(game, "Orbs of Warding", "{5}");
        Turn(game, P1);
        Cast(game, "Lava Spike", P1);
        Assert.Equal("20:17", Lives(game));
        var foe = Foe(game);
        Assert.Equal(("2 0", "3", "3"), ($"{Taken(game, 3, foe, P0)} {Taken(game, 1, foe, P0)}", Taken(game, 3, foe, P1), Taken(game, 3, Put(game, Rock(), P1), P0)));
    }

    [Fact]
    public void Orbs_of_Warding_let_you_aim_at_yourself()
    {
        var game = Start(new Do("P0"));
        Put(game, "Orbs of Warding");
        Cast(game, "Lava Spike");
        Assert.Equal("17:20", Lives(game));
    }

    [Fact]
    public void Sphere_of_Duty_takes_two_of_each_green_sources_damage()
    {
        var game = Start();
        Play(game, "Sphere of Duty", "{3}{W}");
        var (green, red, mine) = (Foe(game, 2, 9), Foe(game, 2, 9, cost: "{R}"), Mine(game, 2, 9));
        Assert.Equal(("1 3 3", "0", "3", "1"), (Taken(game, 3, green, P0, P1, mine), Taken(game, 1, green, P0), Taken(game, 3, red, P0), Taken(game, 3, mine, P0)));
    }

    [Theory]
    [InlineData("Forest", false, "Graveyard,Battlefield")]
    [InlineData("Forest", true, "Graveyard,Battlefield")]
    [InlineData("Mountain", false, "Battlefield,Graveyard")]
    public void Heart_of_Yavimaya_takes_a_forests_place(string land, bool tapped, string zones)
    {
        var game = Start(new Do("Mine"));
        Put(game, "Forest", P1);
        var old = Put(game, land);
        if (tapped) game.Emit(new Tapped(old));
        var it = PlayLand(game, "Heart of Yavimaya");
        Assert.Equal((zones, 1), (Zones(game, old, it), On(game, "Forest", P1)));
        if (land != "Forest") return;
        Assert.Equal("G", TapsFor(game, it));
        var mine = Mine(game);
        Pay(game, it, "{T}");
        Assert.Equal("3/3", PT(game, mine));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Theory]
    [InlineData("Mountain", false, "Graveyard,Battlefield")]
    [InlineData("Mountain", true, "Battlefield,Graveyard")]
    [InlineData("Forest", false, "Battlefield,Graveyard")]
    public void Balduvian_Trading_Post_takes_an_untapped_mountains_place(string land, bool tapped, string zones)
    {
        var game = Start(new Do("Foe"));
        var old = Put(game, land);
        if (tapped) game.Emit(new Tapped(old));
        var it = PlayLand(game, "Balduvian Trading Post");
        Assert.Equal(zones, Zones(game, old, it));
        if (In(game, it) != Zone.Battlefield) return;
        Assert.True(Castable(game, Hold(game, Creature("Both", cost: "{C}{R}"))[0], ""));
        Assert.False(Castable(game, Hold(game, Creature("Reds", cost: "{R}{R}"))[0], ""));
        var foe = Foe(game, 2, 9);
        Turn(game, P1);
        Assert.False(Offered(game, it, "{1}"));
        Combat(game, Step.BeginCombat, [foe]);
        Combat(game, Step.DeclareAttackers, [foe]);
        Pay(game, it, "{1}{T}");
        Assert.Equal(1, Damage(game, foe));
    }

    [Fact]
    public void Out_of_the_Tombs_mills_more_each_turn()
    {
        var game = Start();
        var it = Play(game, "Out of the Tombs", "{2}{B}");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(0, Grave(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((2, 2), (Counters(game, it, "eon"), Grave(game)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((4, 6, 0), (Counters(game, it, "eon"), Grave(game), Grave(game, P1)));
    }

    [Fact]
    public void Out_of_the_Tombs_raises_the_dead_when_the_library_is_empty()
    {
        var game = Start();
        Put(game, "Out of the Tombs");
        Bury(game, Rock());
        var dead = Bury(game, Creature("Dead"), 1)[0];
        Deplete(game, 1);
        Cast(game, "Divination");
        Assert.Equal((Zone.Battlefield, 1, false), (In(game, dead), Hand(game), game.P0().Lost));
        Cast(game, "Opt");
        Assert.Equal((true, false), (game.P0().Lost, game.P1().Lost));
    }

    [Fact]
    public void Forbidden_Crypt_draws_from_the_graveyard_and_exiles_the_rest()
    {
        var game = Start(new Do("Wanted"));
        var it = Play(game, "Forbidden Crypt", "{3}{B}{B}");
        var (wanted, other) = (Put(game, Rock("Wanted"), P0, Zone.Graveyard), Mine(game));
        Assert.Equal(Zone.Exile, In(game, wanted));
        game.MoveToZone(it, Zone.Hand);
        game.MoveToZone(wanted, Zone.Graveyard);
        game.MoveToZone(it, Zone.Battlefield);
        var library = Library(game);
        Draw(game);
        Assert.Equal((Zone.Hand, library, 1), (In(game, wanted), Library(game), Hand(game)));
        var foe = Foe(game);
        Dies(game, other);
        Dies(game, foe);
        Assert.Equal("Exile,Graveyard", Zones(game, other, foe));
        Draw(game);
        Assert.True(game.P0().Lost);
    }

    static void Draw(Game game, int count = 1, PlayerId? who = null)
    {
        game.Draw(who ?? P0, count);
        Settle(game);
    }

    [Fact]
    public void Forbidden_Crypt_destroyed_exiles_itself()
    {
        var game = Start(new Do("Forbidden Crypt"));
        var it = Put(game, "Forbidden Crypt");
        Cast(game, "Disenchant", P1);
        Assert.Equal(Zone.Exile, In(game, it));
    }

    [Fact]
    public void Swans_of_Bryn_Argoll_turn_damage_into_cards_for_the_sources_controller()
    {
        var game = Start(new Do("Swans of Bryn Argoll"), new Do("Swans of Bryn Argoll"));
        var it = Play(game, "Swans of Bryn Argoll", "{2}{W}{U}");
        Cast(game, "Lightning Bolt", P1);
        Assert.Equal((0, 3, 0, true), (Hand(game), Hand(game, P1), Damage(game, it), Has(game, it, "Flying")));
        Cast(game, "Shock");
        Assert.Equal((2, 3), (Hand(game), Hand(game, P1)));
        var foe = Foe(game, 5, 9, keywords: "Flying");
        Turn(game, P0);
        Fight(game, [it], (foe, it));
        Assert.Equal((2, 8, 0, 4), (Hand(game), Hand(game, P1), Damage(game, it), Damage(game, foe)));
    }

    [Fact]
    public void Gloom_Surgeon_pays_for_combat_with_the_library()
    {
        var game = Start();
        var it = Play(game, "Gloom Surgeon", "{1}{B}");
        var foe = Foe(game, 5, 5);
        Fight(game, [it], (foe, it));
        Assert.Equal((Zone.Battlefield, 0, 5, 35, 0), (In(game, it), Damage(game, it), Exiled(game), Library(game), Exiled(game, P1)));
        Hit(game, foe, it, 1);
        Assert.Equal((Zone.Graveyard, 5), (In(game, it), Exiled(game)));
    }

    [Fact]
    public void Immortal_Coil_pays_with_the_graveyard()
    {
        var game = Start();
        var buried = Bury(game, Rock(), 5);
        var it = Play(game, "Immortal Coil", "{2}{B}{B}");
        Pay(game, it, "{T}");
        Assert.Equal((1, 3, 2), (Hand(game), Grave(game), Exiled(game)));
        var foe = Foe(game);
        Assert.Equal(("0", 1, "2"), (Taken(game, 2, foe, P0), Grave(game), Taken(game, 2, foe, P1)));
        game.Emit(new Untapped(it));
        Assert.Equal((false, false), (Offered(game, it), game.P0().Lost));
        Assert.Equal(("0", true, false), (Taken(game, 5, foe, P0), game.P0().Lost, game.P1().Lost));
    }

    [Fact]
    public void Eruth_exiles_two_cards_for_each_draw_to_be_played_this_turn()
    {
        var game = Start();
        var cards = Pile(game, Rock("One"), Named("Forest"), Rock("Three"), Rock("Four"));
        Play(game, "Eruth, Tormented Prophet", "{1}{U}{R}");
        Cast(game, "Divination");
        Assert.Equal(("Exile,Exile,Exile,Exile", 0, 4), (Zones(game, cards), Hand(game), Exiled(game)));
        Assert.Equal("TTT", string.Concat(cards.Take(3).Select(x => CanCast(game, x) ? 'T' : 'F')));
        Spend(game, cards[0], "{1}");
        Assert.Equal(Zone.Battlefield, In(game, cards[0]));
        Turn(game, P0);
        Assert.False(CanCast(game, cards[2]));
        Draw(game, 1, P1);
        Assert.Equal(1, Hand(game, P1));
    }

    [Fact]
    public void Sages_of_the_Anima_take_the_creatures_of_the_top_three()
    {
        var game = Start();
        var cards = Pile(game, Rock("One"), Creature("Two"), Creature("Three"), Creature("Four"));
        Play(game, "Sages of the Anima", "{3}{G}{U}");
        Draw(game);
        Assert.Equal("Library,Hand,Hand,Library", Zones(game, cards));
        Assert.Equal((cards[3], cards[0]), (game.P0().Library[0], game.P0().Library[^1]));
        Assert.DoesNotContain(game.Log, x => x is Drew);
        Draw(game, 1, P1);
        Assert.Equal(1, Hand(game, P1));
    }

    [Fact]
    public void Ironscale_Hydra_grows_for_each_creature_it_fights()
    {
        var game = Start();
        var it = Play(game, "Ironscale Hydra", "{3}{G}{G}");
        var (one, two) = (Foe(game, 9, 9), Foe(game, 1, 9));
        Fight(game, [it], (one, it), (two, it));
        Assert.Equal(("7/7", 0), (PT(game, it), Damage(game, it)));
        Assert.Equal(("2", "7/7"), (Taken(game, 2, one, it), PT(game, it)));
    }

    [Fact]
    public void Nine_Lives_counts_the_sources_that_hit_you()
    {
        var game = Start();
        var it = Play(game, "Nine Lives", "{1}{W}{W}");
        var (one, two) = (Foe(game, 5, 5), Foe(game, 1, 1));
        Turn(game, P1);
        Fight(game, [one, two]);
        Assert.Equal((20, 2, true, "1"), (Life(game), Counters(game, it, "incarnation"), Has(game, it, "Hexproof"), Taken(game, 1, one, P1)));
        for (var i = 0; i < 6; i++) Hit(game, one, P0, 3);
        Assert.Equal((8, false), (Counters(game, it, "incarnation"), game.P0().Lost));
        Hit(game, one, P0, 3);
        Assert.Equal((Zone.Exile, 20, true, false), (In(game, it), Life(game), game.P0().Lost, game.P1().Lost));
    }

    [Fact]
    public void Nine_Lives_gone_in_any_way_is_the_end()
    {
        var game = Start();
        game.MoveToZone(Put(game, "Nine Lives"), Zone.Hand);
        Settle(game);
        Assert.True(game.P0().Lost);
    }

    [Fact]
    public void Panther_Habit_turns_damage_into_counters()
    {
        var game = Start(new Do("Mine"));
        var (mine, foe) = (Mine(game), Foe(game, 5, 5));
        var it = Play(game, "Panther Habit", "{4}");
        Pay(game, it, "{2}");
        Fight(game, [mine], (foe, mine));
        Assert.Equal(("7/7", 0, 2), (PT(game, mine), Damage(game, mine), Damage(game, foe)));
        Hit(game, foe, mine, 1);
        Assert.Equal(("8/8", "1"), (PT(game, mine), Taken(game, 1, mine, foe)));
    }

    [Theory]
    [InlineData("Relic's Roar", "{U}", "Rock", "4/3 Colorless Artifact Creature Dinosaur", "Colorless Artifact")]
    [InlineData("Relic's Roar", "{U}", "Foe", "4/3 Green Artifact Creature Bear Dinosaur", "2/2 Green Creature Bear")]
    [InlineData("Argent Mutation", "{2}{U}", "Aurora", "Colorless Artifact Enchantment", "Colorless Enchantment")]
    [InlineData("Argent Mutation", "{2}{U}", "Forest", "Colorless Artifact Land Forest", "Colorless Land Forest")]
    [InlineData("Scale Up", "{G}", "Mine", "6/4 Green Creature Wurm", "2/2 White Creature Cat")]
    [InlineData("Vengeant Earth", "{1}{G}", "Mine", "4/4 White Creature Cat Elemental", "2/2 White Creature Cat")]
    [InlineData("Vengeant Earth", "{1}{G}", "Forest", "4/4 Colorless Creature Land Elemental Forest", "Colorless Land Forest")]
    [InlineData("Disturbed Slumber", "{1}{G}", "Forest", "4/4 Colorless Creature Land Dinosaur Forest", "Colorless Land Forest")]
    [InlineData("Hydroform", "{G}{U}", "Forest", "3/3 Colorless Creature Land Elemental Forest", "Colorless Land Forest")]
    [InlineData("Animate Land", "{G}", "Forest", "3/3 Colorless Creature Land Forest", "Colorless Land Forest")]
    [InlineData("Vivify", "{2}{G}", "Forest", "3/3 Colorless Creature Land Forest", "Colorless Land Forest")]
    public void Spells_that_make_something_into_something_else_until_end_of_turn(string spell, string mana, string target, string turned, string again)
    {
        var game = Start(new Do(target));
        var cat = Mine(game, type: "Cat", cost: "{W}");
        Foe(game);
        Put(game, Rock(), P1);
        Put(game, Aurora, P1);
        var land = Put(game, "Forest");
        game.Emit(new Tapped(land));
        Play(game, spell, mana);
        var it = game.Find(target, Zone.Battlefield).Id;
        Assert.Equal((turned, spell is "Vivify" or "Argent Mutation" ? 1 : 0), (Looks(game, it), Hand(game)));
        Assert.Equal(spell is "Vengeant Earth" or "Disturbed Slumber", Has(game, it, "Haste"));
        Assert.Equal((spell == "Disturbed Slumber", spell == "Hydroform"), (Has(game, it, "Reach"), Has(game, it, "Flying")));
        if (target == "Forest") Assert.Equal("G", TapsFor(game, it));
        if (target != "Mine") Assert.Equal("2/2 White Creature Cat", Looks(game, cat));
        Turn(game, P1);
        Assert.Equal((again, false), (Looks(game, it), Has(game, it, "Haste")));
    }

    [Theory]
    [InlineData("Vengeant Earth", "Foe")]
    [InlineData("Disturbed Slumber", "Foe")]
    [InlineData("Hydroform", "")]
    public void Vengeant_Earth_and_Disturbed_Slumber_make_a_land_that_must_be_blocked(string spell, string blocks)
    {
        var game = Start(new Do("Forest"));
        Foe(game, keywords: "Reach");
        var land = Put(game, "Forest");
        game.Emit(new Tapped(land));
        Cast(game, spell);
        game.Emit(new Untapped(land));
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers }) Combat(game, step, [land]);
        Assert.Equal((true, blocks), (game.State.Object(land).Attacking, string.Join(",", game.State.Battlefield.Where(x => x.Blocking is not null).Select(x => x.Card.Name))));
    }

    [Fact]
    public void Scale_Up_overloaded_makes_a_wurm_of_each_creature_you_control()
    {
        var game = Start();
        var (mine, other, foe) = (Mine(game), Mine(game, 1, 1, type: "Cat", cost: "{W}"), Foe(game));
        Count(game, other, "+1/+1", 1);
        Spend(game, "Scale Up", "{4}{G}{G}", "with overload");
        Assert.Equal("6/4 Green Creature Wurm|7/5 Green Creature Wurm|2/2 Green Creature Bear", string.Join("|", new[] { mine, other, foe }.Select(x => Looks(game, x))));
        Turn(game, P1);
        Assert.Equal("2/2 2/2", PTs(game, mine, other));
    }

    [Fact]
    public void Sylvan_Awakening_wakes_your_lands_until_your_next_turn()
    {
        var game = Start();
        var (mine, theirs) = (Put(game, "Forest"), Put(game, "Plains", P1));
        game.Emit(new Tapped(mine));
        Play(game, "Sylvan Awakening", "{2}{G}");
        var late = Put(game, "Forest");
        Assert.Equal("2/2 Colorless Creature Land Elemental Forest|Colorless Land Plains|Colorless Land Forest", string.Join("|", new[] { mine, theirs, late }.Select(x => Looks(game, x))));
        Assert.Equal((true, true, true, "G"), (Has(game, mine, "Reach"), Has(game, mine, "Indestructible"), Has(game, mine, "Haste"), TapsFor(game, mine)));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, mine));
        Turn(game, P0);
        Assert.Equal(("Colorless Land Forest", false), (Looks(game, mine), Has(game, mine, "Indestructible")));
    }

    [Fact]
    public void Rampaging_Growth_finds_a_basic_land_that_attacks()
    {
        var game = Start(new Do("Wasteland|Forest"));
        Top(game, "Wasteland");
        Put(game, "Plains", P1);
        Play(game, "Rampaging Growth", "{3}{G}");
        var it = game.Find("Forest", Zone.Battlefield).Id;
        Assert.Equal(("4/3 Colorless Creature Land Forest Insect", true, true, false), (Looks(game, it), Has(game, it, "Reach"), Has(game, it, "Haste"), Tapped(game, it)));
        Assert.Equal("Colorless Land Plains", Looks(game, game.Find("Plains", Zone.Battlefield).Id));
        Turn(game, P1);
        Assert.Equal("Colorless Land Forest", Looks(game, it));
    }

    [Fact]
    public void Natural_Affinity_wakes_all_lands()
    {
        var game = Start();
        ObjectId[] lands = [Put(game, "Forest"), Put(game, "Plains", P1)];
        game.Emit(new Tapped(lands[0]));
        Play(game, "Natural Affinity", "{2}{G}");
        Assert.Equal("2/2 Colorless Creature Land Forest|2/2 Colorless Creature Land Plains|Colorless Land Forest", string.Join("|", lands.Append(Put(game, "Forest")).Select(x => Looks(game, x))));
        Turn(game, P1);
        Assert.Equal("Colorless Land Forest|Colorless Land Plains", string.Join("|", lands.Select(x => Looks(game, x))));
    }

    [Fact]
    public void Storm_of_Souls_returns_your_creatures_as_spirits()
    {
        var game = Start();
        var (mine, rock, theirs) = (Bury(game, Creature("Giant", 5, 5, "Giant"))[0], Bury(game, Rock())[0], Bury(game, Bear, 1, P1)[0]);
        var visionary = Bury(game, Named("Elvish Visionary"))[0];
        var it = Play(game, "Storm of Souls", "{4}{W}{W}");
        Assert.Equal("Battlefield,Battlefield,Graveyard,Graveyard,Exile", Zones(game, mine, visionary, rock, theirs, it));
        Assert.Equal(("1/1 Green Creature Giant Spirit", true, 1), (Looks(game, mine), Has(game, mine, "Flying"), Hand(game)));
        Turn(game, P1);
        Assert.Equal(("1/1 Green Creature Giant Spirit", true), (Looks(game, mine), Has(game, mine, "Flying")));
    }

    [Theory]
    [InlineData("{1}{G}", Zone.Graveyard)]
    [InlineData("{1}{G}{3}", Zone.Hand)]
    public void Verdant_Touch_wakes_a_land_for_good_and_may_be_bought_back(string mana, Zone zone)
    {
        var game = Start(new Do("Plains"));
        var land = Put(game, "Plains", P1);
        var it = Spend(game, "Verdant Touch", mana);
        Assert.Equal((zone, "2/2 Colorless Creature Land Plains"), (In(game, it), Looks(game, land)));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal(("2/2 Colorless Creature Land Plains", "W"), (Looks(game, land), TapsFor(game, land)));
    }

    [Fact]
    public void Siege_of_Towers_replicated_wakes_several_mountains_for_good()
    {
        var game = Start(new InTurn("Mountain|Turbulent Crater|Forest"));
        ObjectId[] lands = [Put(game, "Mountain", P1), Put(game, "Turbulent Crater"), Put(game, "Forest")];
        foreach (var land in lands) game.Emit(new Tapped(land));
        Spend(game, "Siege of Towers", "{1}{R}{1}{R}");
        Turn(game, P1);
        Assert.Equal("3/1 Colorless Creature Land Mountain|3/1 Colorless Creature Land Mountain Swamp|Colorless Land Forest", string.Join("|", lands.Select(x => Looks(game, x))));
    }

    [Theory]
    [InlineData("Dwarf|Bonesplitter", "4/2")]
    [InlineData("Dwarf|Bonesplitter|Vulshok Morningstar", "6/4")]
    public void Armed_and_Armored_wakes_vehicles_and_arms_a_dwarf(string wants, string size)
    {
        var game = Start(new Do(wants, few: true));
        var (dwarf, mine, copter, theirs) = (Mine(game, name: "Dwarf", type: "Dwarf"), Mine(game), Put(game, "Smuggler's Copter"), Put(game, "Smuggler's Copter", P1));
        var (one, other) = (Put(game, "Bonesplitter"), Put(game, "Bonesplitter", P1));
        Put(game, "Vulshok Morningstar");
        Play(game, "Armed and Armored", "{1}{W}");
        Assert.Equal((size, "2/2", dwarf, null), (PT(game, dwarf), PT(game, mine), On(game, one).Value, On(game, other)));
        Assert.Equal(("3/3 Colorless Artifact Creature Vehicle", "Colorless Artifact Vehicle"), (Looks(game, copter), Looks(game, theirs)));
        Turn(game, P1);
        Assert.Equal(("Colorless Artifact Vehicle", size), (Looks(game, copter), PT(game, dwarf)));
    }

    [Theory]
    [InlineData("Holy Strength", "Bear Cub", "2/2 3/4")]
    [InlineData("Unholy Strength", "White Knight", "4/3 2/2")]
    public void Aura_Finesse_moves_your_aura_where_it_may_go_and_draws(string aura, string to, string sizes)
    {
        var game = Start(new Do(aura + "|" + to));
        var (mine, other) = (Mine(game), to == "White Knight" ? Put(game, to, P1) : Foe(game, name: to));
        var it = Wear(game, aura, mine);
        Play(game, "Aura Finesse", "{U}");
        Assert.Equal((sizes, 1, P0), (PTs(game, mine, other), Hand(game), game.State.Object(it).Controller));
    }

    [Fact]
    public void Magnetic_Theft_moves_their_equipment_without_taking_it()
    {
        var game = Start(new Do("Bonesplitter|Mine"));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Wear(game, "Bonesplitter", foe, P1);
        Assert.Equal("4/2", PT(game, foe));
        Play(game, "Magnetic Theft", "{R}");
        Assert.Equal(("4/2 2/2", P1), (PTs(game, mine, foe), game.State.Object(it).Controller));
    }

    [Theory]
    [InlineData("Holy Strength", "Foe", "Holy Strength|Plains|Mine|Other", "Other")]
    [InlineData("Wild Growth", "Forest", "Wild Growth|Mine|Forest|Plains", "Plains")]
    public void Enchantment_Alteration_moves_an_aura_to_another_of_the_same_kind(string aura, string from, string wants, string to)
    {
        var game = Start(new Do(wants));
        Foe(game);
        Foe(game, name: "Other");
        Put(game, "Plains", P1);
        game.Emit(new Tapped(Put(game, "Forest")));
        var it = Wear(game, aura, game.Find(from, Zone.Battlefield).Id, P1);
        Play(game, "Enchantment Alteration", "{U}");
        Assert.Equal(to, game.State.Object(On(game, it).Value).Card.Name);
    }

    [Fact]
    public void Enchantment_Alteration_finds_no_aura_on_an_artifact()
    {
        var game = Start();
        Wear(game, "Relic Ward", Put(game, Rock(), P0));
        var it = Hold(game, Named("Enchantment Alteration"))[0];
        Assert.False(Castable(game, it, "{U}"));
        Wear(game, "Holy Strength", Mine(game));
        Assert.True(Castable(game, it, "{U}"));
    }

    [Theory]
    [InlineData("{2}{U}{1}{U}", "3/3 3/3 2/2 3/3")]
    [InlineData("{2}{U}", "3/3 2/2 2/2 3/3")]
    public void Polymorphous_Rush_turns_your_targets_into_a_chosen_creature(string mana, string sizes)
    {
        var game = Start(new Do("Model|One|Two", few: true));
        ObjectId[] all = [Mine(game, name: "One"), Mine(game, name: "Two"), Mine(game, name: "Three"), Foe(game, 3, 3, "Model", keywords: "Hexproof Flying")];
        Spend(game, "Polymorphous Rush", mana);
        Assert.Equal((sizes, true, "Model"), (PTs(game, all), Has(game, all[0], "Flying"), game.State.Object(all[0]).Card.Name));
        Turn(game, P1);
        Assert.Equal(("2/2 2/2 2/2 3/3", "One"), (PTs(game, all), game.State.Object(all[0]).Card.Name));
    }

    [Fact]
    public void Sakashimas_Will_takes_the_creature_the_opponent_chooses()
    {
        var game = Start(new Do("P1|Strong", says: "opponent"), new Do("Weak"));
        ObjectId[] all = [Mine(game, 3, 3), Foe(game, 9, 9, "Strong"), Foe(game, 1, 1, "Weak")];
        Play(game, "Sakashima's Will", "{3}{U}");
        Assert.Equal(("0 1 0", "3/3 9/9 1/1"), (string.Join(" ", all.Select(x => game.State.Object(x).Controller.Value)), PTs(game, all)));
        Turn(game, P1);
        Assert.Equal(P0, game.State.Object(all[2]).Controller);
    }

    [Fact]
    public void Sakashimas_Will_makes_your_creatures_alike_for_a_turn()
    {
        var game = Start(new Do("Model", says: "becomes a copy"));
        ObjectId[] all = [Mine(game, 5, 5, "Model"), Mine(game), Foe(game)];
        Count(game, all[0], "+1/+1", 1);
        Play(game, "Sakashima's Will", "{3}{U}");
        Assert.Equal(("6/6 5/5 2/2", P1), (PTs(game, all), game.State.Object(all[2]).Controller));
        Turn(game, P1);
        Assert.Equal("6/6 2/2 2/2", PTs(game, all));
    }

    [Fact]
    public void Mirrorweave_makes_each_other_creature_a_copy_for_a_turn()
    {
        var game = Start(new Do("Arwen, Weaver of Hope|Model"));
        ObjectId[] all = [Foe(game, 5, 5, "Model", keywords: "Flying"), Mine(game), Foe(game), Put(game, "Arwen, Weaver of Hope", P1)];
        Count(game, all[1], "+1/+1", 1);
        Play(game, "Mirrorweave", "{2}{W}{U}");
        Assert.Equal(("5/5 6/6 5/5 5/5", true), (PTs(game, all), all.All(x => Has(game, x, "Flying"))));
        Turn(game, P1);
        Assert.Equal(("5/5 3/3 2/2 2/1", false), (PTs(game, all), Has(game, all[1], "Flying")));
    }

    [Theory]
    [InlineData("Mine|Model", "5/5")]
    [InlineData("Mine", "2/2")]
    public void Fleeting_Reflection_untaps_hides_and_may_turn_a_creature_into_another(string wants, string size)
    {
        var game = Start(new Do(wants, few: true));
        var (mine, model) = (Mine(game), Foe(game, 5, 5, "Model"));
        game.Emit(new Tapped(mine));
        game.Emit(new Tapped(model));
        Play(game, "Fleeting Reflection", "{1}{U}");
        Assert.Equal((size, true, false, true), (PT(game, mine), Has(game, mine, "Hexproof"), Tapped(game, mine), Tapped(game, model)));
        Turn(game, P1);
        Assert.Equal(("2/2", false), (PT(game, mine), Has(game, mine, "Hexproof")));
    }

    [Theory]
    [InlineData("Holy Strength|Model", "5/5 Green Creature Bear")]
    [InlineData("Plains", "Colorless Land Plains")]
    public void Mirrorform_makes_each_nonland_permanent_of_yours_a_copy_for_good(string wants, string looks)
    {
        var game = Start(new Do(wants));
        var model = Foe(game, 5, 5, "Model");
        Wear(game, "Holy Strength", model, P1);
        Put(game, "Plains", P1);
        ObjectId[] mine = [Mine(game), Put(game, Rock(), P0), Put(game, Aurora, P0)];
        var (land, foe) = (Put(game, "Forest"), Foe(game));
        game.Emit(new Tapped(land));
        Play(game, "Mirrorform", "{4}{U}{U}");
        Turn(game, P1);
        Assert.All(mine, x => Assert.Equal(looks, Looks(game, x)));
        Assert.Equal(("Colorless Land Forest", "2/2"), (Looks(game, land), PT(game, foe)));
    }

    [Theory]
    [InlineData("Rock|Foe", "5/5 Green Creature Bear", "5/5 Green Creature Bear")]
    [InlineData("Foe|Rock", "Colorless Artifact", "Colorless Artifact")]
    public void True_Polymorph_turns_the_first_into_the_second_for_good(string wants, string rock, string foe)
    {
        var game = Start(new Do(wants));
        var (one, two) = (Put(game, Rock(), P0), Foe(game, 5, 5));
        Play(game, "True Polymorph", "{4}{U}{U}");
        Turn(game, P1);
        Assert.Equal((rock, foe), (Looks(game, one), Looks(game, two)));
    }

    [Fact]
    public void Energybending_gives_your_lands_every_basic_type()
    {
        var game = Start();
        ObjectId[] all = [Put(game, "Forest"), Put(game, "Wasteland"), Put(game, "Plains", P1)];
        game.Emit(new Tapped(all[0]));
        game.Emit(new Tapped(all[1]));
        Play(game, "Energybending", "{2}");
        Assert.Equal(("BGRUW", "BCGRUW", "W", 1), (TapsFor(game, all[0]), TapsFor(game, all[1]), TapsFor(game, all[2]), Hand(game)));
        Assert.Equal("Colorless Land Forest Island Mountain Plains Swamp", Looks(game, all[0]));
        Turn(game, P1);
        Assert.Equal(("G", "C"), (TapsFor(game, all[0]), TapsFor(game, all[1])));
    }

    [Fact]
    public void Dwarven_Song_reddens_any_number_of_creatures()
    {
        var game = Start(new Do("Mine|Foe", few: true));
        ObjectId[] all = [Mine(game), Foe(game), Mine(game, name: "Other")];
        Play(game, "Dwarven Song", "{R}");
        Assert.Equal("2/2 Red Creature Bear|2/2 Red Creature Bear|2/2 Green Creature Bear", string.Join("|", all.Select(x => Looks(game, x))));
        Turn(game, P1);
        Assert.Equal("2/2 Green Creature Bear", Looks(game, all[0]));
    }

    [Fact]
    public void Dwarven_Song_needs_a_creature()
    {
        var game = Start();
        Assert.False(Castable(game, Hold(game, Named("Dwarven Song"))[0], "{R}"));
    }

    [Theory]
    [InlineData("Mine|Foe", "Blue Blue Green")]
    [InlineData("nobody", "Green Green Green")]
    public void Sway_of_Illusion_recolors_any_number_of_creatures_and_draws(string wants, string colors)
    {
        var game = Start(new Do(wants, says: "Blue", few: true));
        ObjectId[] all = [Mine(game), Foe(game), Mine(game, name: "Other")];
        string Painted() => string.Join(" ", all.Select(x => string.Join("+", Now(game, x).Colors)));
        Play(game, "Sway of Illusion", "{1}{U}");
        Assert.Equal((colors, 1), (Painted(), Hand(game)));
        Turn(game, P1);
        Assert.Equal("Green Green Green", Painted());
    }

    [Theory]
    [InlineData("Goblin", "Goblin")]
    [InlineData("Wall", "")]
    public void Standardize_makes_all_creatures_one_type_other_than_wall(string says, string type)
    {
        var game = Start(new Do(says: says));
        ObjectId[] all = [Mine(game), Foe(game, type: "Elf Warrior")];
        Play(game, "Standardize", "{U}{U}");
        var kinds = all.Select(x => string.Join(" ", Now(game, x).Subtypes)).Distinct().Single();
        if (type != "") Assert.Equal(type, kinds);
        Assert.NotEqual("Wall", kinds);
        Assert.Equal("Cat", string.Join(" ", Now(game, Mine(game, type: "Cat")).Subtypes));
        Turn(game, P1);
        Assert.Equal("Bear", string.Join(" ", Now(game, all[0]).Subtypes));
    }

    [Fact]
    public void Singe_scorches_a_creature_black()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        Play(game, "Singe", "{R}");
        Assert.Equal(("2/2 Black Creature Bear", 1), (Looks(game, foe), Damage(game, foe)));
        Turn(game, P1);
        Assert.Equal("2/2 Green Creature Bear", Looks(game, foe));
    }

    // Siblings of what was mended, of other parcels.

    [Fact]
    public void Orb_of_Dreams_does_not_tap_itself_as_it_enters()
    {
        var game = Start();
        var it = Play(game, "Orb of Dreams", "{3}");
        Assert.Equal((false, true), (Tapped(game, it), Tapped(game, PlayLand(game, "Forest"))));
    }

    [Theory]
    [InlineData(1, 0, 1)]
    [InlineData(2, 3, 0)]
    public void Blight_Herder_makes_scions_for_two_exiled_cards_not_for_one(int exiled, int scions, int left)
    {
        var game = Start();
        for (var i = 0; i < exiled; i++) Put(game, Rock(), P1, Zone.Exile);
        Play(game, "Blight Herder", "{5}");
        Assert.Equal((scions, left), (Tokens(game).Count(x => x.Card.Name.Contains("Scion")), Exiled(game, P1)));
    }

    [Fact]
    public void Scheming_Fence_stops_only_the_permanent_it_chose()
    {
        var game = Start(new Do("Prodigal Sorcerer"));
        var (theirs, other) = (Put(game, "Prodigal Sorcerer", P1), Put(game, "Prodigal Pyromancer", P1));
        Play(game, "Scheming Fence", "{W}{U}");
        Assert.Equal((false, true), (Offered(game, theirs, by: P1), Offered(game, other, by: P1)));
    }

    [Fact]
    public void Heavens_Gate_whitens_two_of_three_and_needs_one()
    {
        var game = Start(new Do("One|Two", few: true));
        var card = Hold(game, Named("Heaven's Gate"))[0];
        Assert.False(Castable(game, card, "{W}"));
        ObjectId[] all = [Mine(game, name: "One"), Foe(game, name: "Two"), Mine(game, name: "Three")];
        Cast(game, "Heaven's Gate");
        Assert.Equal("White White Green", string.Join(" ", all.Select(x => string.Join("", Characteristics.Of(game.State, game.State.Object(x)).Colors))));
    }

    [Theory]
    [InlineData(3, false, 0)]
    [InlineData(2, true, 0)]
    public void Nefarious_Lich_exiles_the_graveyard_for_damage_until_it_cannot(int buried, bool lost, int left)
    {
        var game = Start();
        Put(game, "Nefarious Lich");
        Bury(game, Rock(), buried);
        Cast(game, "Lightning Bolt", P1);
        Assert.Equal((lost, 20, left), (game.P0().Lost, Life(game), Grave(game)));
    }

    [Fact]
    public void Generals_Kabuto_protects_nobody_while_it_lies_there()
    {
        var game = Start();
        var (mine, foe) = (Mine(game, 2, 9), Foe(game, 3, 3));
        var it = Put(game, "General's Kabuto");
        Turn(game, P1);
        Fight(game, [foe], (mine, foe));
        Assert.Equal(3, Damage(game, mine));
        game.Emit(new Attached(it, mine));
        Turn(game, P0);
        Turn(game, P1, Step.Untap, Step.Main1);
        Fight(game, [foe], (mine, foe));
        Assert.Equal(0, Damage(game, mine));
    }
}
