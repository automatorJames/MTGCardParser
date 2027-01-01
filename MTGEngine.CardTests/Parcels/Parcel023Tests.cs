namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 023: triggers and activated abilities behind an ability word, and keywords paid with something other than mana.</summary>
public sealed class Parcel023Tests : CardPlay
{
    const int Flashback = -2, FaceDown = -3, Bestow = -14, WebSlinging = -34;

    static ObjectId Mine(Game game, int power = 2, int toughness = 2, string name = "Mine", string type = "Bear", string cost = "{1}{G}") => Put(game, Creature(name, power, toughness, type, cost), P0);

    static ObjectId Foe(Game game, int power = 2, int toughness = 2, string name = "Foe", string type = "Bear", string cost = "{1}{G}") => Put(game, Creature(name, power, toughness, type, cost), P1);

    static CardDefinition Legend(string name, int power = 2, int toughness = 2, string cost = "{1}{G}") => Creature(name, power, toughness, cost: cost) with { Supertypes = ["Legendary"] };

    static CardDefinition Plain(string name, string cost, params string[] types) => Thing(name, cost, types) with { Power = null, Toughness = null };

    static CardDefinition Relic(string cost = "{1}", string name = "Relic") => Plain(name, cost, "Artifact");

    static ObjectId Hold(Game game, string name, PlayerId? who = null) => Put(game, name, who, Zone.Hand);

    /// <summary>Lands that pay for nothing, being tapped.</summary>
    static ObjectId[] Lands(Game game, params string[] names)
    {
        var lands = names.Select(x => Put(game, x)).ToArray();
        foreach (var land in lands)
            game.Emit(new Tapped(land));
        return lands;
    }

    static ObjectId[] Bury(Game game, int count, PlayerId? of = null) => [.. Enumerable.Range(0, count).Select(i => Put(game, Creature("Dead" + i), of ?? P0, Zone.Graveyard))];

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static string Lives(Game game) => $"{Life(game)}:{Life(game, P1)}";

    static string Hands(Game game) => $"{Hand(game)}:{Hand(game, P1)}";

    static int Buried(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Graveyard.Count;

    static string Named(Game game, IEnumerable<ObjectId> ids) => string.Join(",", ids.Select(x => game.State.Object(x).Card.Name).Order(StringComparer.Ordinal));

    static string InHand(Game game, PlayerId? of = null) => Named(game, game.State.Player(of ?? P0).Hand);

    static string Made(Game game, PlayerId? of = null) => string.Join("; ", Tokens(game, of).Select(x => Looks(game, x.Id)));

    static void Speed(Game game, int speed) => game.Emit(new SpeedChanged(P0, speed, game.State.Turn));

    static void Leaves(Game game, ObjectId id, Zone to)
    {
        game.MoveToZone(id, to);
        Settle(game);
    }

    static CastSpell Way(Game game, ObjectId card, string mana, int alternative = -1, PlayerId? by = null)
    {
        Pool(game, mana, by);
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == card && x.Alternative == alternative);
    }

    /// <summary>Casts a card from where it lies for exactly this mana.</summary>
    static ObjectId Spend(Game game, ObjectId card, string mana, int alternative = -1, PlayerId? by = null, bool settle = true)
    {
        var way = Way(game, card, mana, alternative, by);
        Assert.True(way is not null, "not castable");
        game.Take(way, by ?? P0);
        Assert.Equal(0, game.State.Player(by ?? P0).Pool.Total);
        if (settle)
            Settle(game);
        game.Emit(new SummoningSicknessCleared(by ?? P0));
        return card;
    }

    static ObjectId Spend(Game game, string name, string mana, int alternative = -1, PlayerId? by = null, bool settle = true) => Spend(game, Hold(game, name, by), mana, alternative, by, settle);

    /// <summary>The next turn, its untap step carried out.</summary>
    static void Untaps(Game game, PlayerId player)
    {
        typeof(Game).GetMethod("Cleanup", Hidden).Invoke(game, null);
        game.Emit(new TurnBegan(game.State.Turn + 1, player));
        Combat(game, Step.Untap, []);
        Begin(game, Step.Main1, player);
    }

    /// <summary>Activates an ability of a card in the hand that is discarded for it.</summary>
    static ObjectId Channel(Game game, string name, string mana, string text = "discard this card")
    {
        var card = Hold(game, name);
        Pay(game, card, mana, text, settle: false);
        Assert.Equal(Zone.Graveyard, In(game, card));
        Settle(game);
        return card;
    }

    // ---- Triggers ----

    [Theory]
    [InlineData("{4}", "Instant", 0, 2, 1)]
    [InlineData("{5}", "Sorcery", 1, 1, 1)]
    [InlineData("{5}", "Creature", 0, 0, 0)]
    [InlineData("{5}", "Instant of theirs", 0, 0, 0)]
    public void Muse_Seeker_draws_and_discards_unless_five_mana_was_spent(string cost, string type, int hand, int buried, int drawn)
    {
        var game = Start();
        Play(game, "Muse Seeker", "{1}{U}");
        var library = Library(game);
        Cast(game, Thing("Idea", cost, type.Split(' ')[0]), type.EndsWith("theirs") ? P1 : P0);
        Assert.Equal((hand, buried, drawn), (Hand(game), Buried(game), library - Library(game)));
    }

    [Fact]
    public void Muse_Seeker_counts_the_mana_spent_and_not_the_mana_value()
    {
        var game = Start();
        Play(game, "Muse Seeker", "{1}{U}");
        Cast(game, Plain("Idea", "{X}{U}", "Sorcery"));
        Assert.Equal((1, 1), (Hand(game), Buried(game)));
        var free = Start(new Do(number: 3));
        Play(free, "Muse Seeker", "{1}{U}");
        Cast(free, Plain("Idea", "{X}{U}", "Sorcery"));
        Assert.Equal((0, 2), (Hand(free), Buried(free)));
    }

    [Fact]
    public void Venat_draws_for_the_first_legendary_spell_of_a_turn()
    {
        var game = Start();
        Play(game, "Venat, Heart of Hydaelyn // Hydaelyn, the Mothercrystal", "{1}{W}{W}");
        Cast(game, Bear);
        Assert.Equal(0, Hand(game));
        Cast(game, Legend("One"));
        Assert.Equal(1, Hand(game));
        Cast(game, Legend("Two"));
        Assert.Equal(1, Hand(game));
        Next(game, P0);
        Cast(game, Legend("Three"));
        Assert.Equal(2, Hand(game));
    }

    [Theory]
    [InlineData(false, "Hydaelyn, the Mothercrystal", "4/4")]
    [InlineData(true, "Venat, Heart of Hydaelyn", "3/3")]
    public void Venat_exiles_a_nonland_permanent_and_transforms(bool saved, string name, string size)
    {
        var game = Start(new Do("Plains|Relic"));
        var it = Play(game, "Venat, Heart of Hydaelyn // Hydaelyn, the Mothercrystal", "{1}{W}{W}");
        var (land, relic) = (Put(game, "Plains", P1), Put(game, Relic(), P1));
        OnlyAsASorcery(game, it, "{7}");
        Pay(game, it, "{7}{T}", settle: false);
        if (saved)
            game.MoveToZone(relic, Zone.Hand);
        Settle(game);
        Assert.Equal((saved ? Zone.Hand : Zone.Exile, Zone.Battlefield, name, size, !saved), (In(game, relic), In(game, land), game.State.Object(it).Card.Name.Split(" // ")[0], PT(game, it), Has(game, it, "Indestructible")));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Hydaelyn_blesses_another_creature_until_your_next_turn(bool legendary, int drawn)
    {
        var game = Start(new Do("Hydaelyn, the Mothercrystal|Foe|Relic|One"));
        var it = Put(game, "Venat, Heart of Hydaelyn // Hydaelyn, the Mothercrystal");
        Put(game, Relic(), P1);
        Use(game, it);
        Foe(game);
        var one = Put(game, legendary ? Legend("One") : Creature("One"), P0);
        Next(game, P1, Step.BeginCombat);
        Assert.Equal("2/2", PT(game, one));
        Next(game, P0, Step.BeginCombat);
        Assert.Equal(("3/3", true, drawn, "4/4"), (PT(game, one), Has(game, one, "Indestructible"), Hand(game), PT(game, it)));
        Next(game, P1);
        Assert.True(Has(game, one, "Indestructible"));
        Next(game, P0);
        Assert.Equal(("3/3", false), (PT(game, one), Has(game, one, "Indestructible")));
    }

    [Theory]
    [InlineData("{4}{G}", "5/5", 0)]
    [InlineData("{5}{G}", "6/6", 1)]
    public void Hormagaunt_Horde_enters_with_X_counters_and_from_five_on_draws(string mana, string size, int drawn)
    {
        var game = Start();
        var it = Spend(game, "Hormagaunt Horde", mana);
        Assert.Equal((size, drawn), (PT(game, it), Hand(game)));
    }

    [Theory]
    [InlineData("{2}{G}", true, true, Zone.Hand)]
    [InlineData("{2}{G}", true, false, Zone.Graveyard)]
    [InlineData("{1}{G}", true, true, Zone.Graveyard)]
    [InlineData("{2}{G}", false, true, Zone.Graveyard)]
    public void Hormagaunt_Horde_comes_back_from_the_graveyard_when_a_land_enters(string mana, bool mine, bool pays, Zone after)
    {
        var game = Start(new Do(yes: pays));
        var it = Put(game, "Hormagaunt Horde", P0, Zone.Graveyard);
        Pool(game, mana);
        var land = Put(game, "Ancient Tomb", mine ? P0 : P1, Zone.Hand);
        game.MoveToZone(land, Zone.Battlefield);
        game.Emit(new Tapped(land));
        Settle(game);
        Assert.Equal((after, after == Zone.Hand ? 0 : Symbols(mana).Count == 2 ? int.Parse(Symbols(mana)[0]) + 1 : 0), (In(game, it), game.P0().Pool.Total));
    }

    [Theory]
    [InlineData("theirs", "4/4 Black Creature Crab Horror Ooze")]
    [InlineData("mine", "")]
    [InlineData("their instant", "")]
    public void Uchuulon_exiles_a_creature_card_and_copies_itself(string what, string made)
    {
        var game = Start(new Do("Dead"));
        var it = Play(game, "Uchuulon", "{3}{B}");
        Assert.Equal("1/4", PT(game, it));
        Mine(game, name: "Crab", type: "Crab");
        Mine(game);
        Foe(game, type: "Horror");
        Assert.Equal("2/4", PT(game, it));
        Mine(game, name: "Horror", type: "Horror");
        var dead = Put(game, what.EndsWith("instant") ? Plain("Dead", "{1}", "Instant") : Creature("Dead"), what == "mine" ? P0 : P1, Zone.Graveyard);
        Begin(game, Step.End, P1);
        Assert.Equal("", Made(game));
        Begin(game, Step.End);
        Assert.Equal((made, made == "" ? Zone.Graveyard : Zone.Exile), (Made(game), In(game, dead)));
    }

    [Theory]
    [InlineData("Flameskull")]
    [InlineData("Test Bear")]
    public void Flameskull_dying_lends_one_of_two_cards(string first)
    {
        var game = Start();
        var it = Play(game, "Flameskull", "{1}{R}{R}");
        Assert.True(Has(game, it, "Flying"));
        var top = Top(game, Bear);
        Dies(game, it);
        Assert.Equal("Exile,Exile", Zones(game, it, top));
        Next(game, P1);
        Next(game, P0);
        var (one, other) = first == "Flameskull" ? (it, top) : (top, it);
        Assert.Equal((true, true), (CanCast(game, one), CanCast(game, other)));
        Assert.Null(Way(game, one, "{1}"));
        Mana(game);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == one), P0);
        Settle(game);
        Assert.Equal((Zone.Battlefield, false), (In(game, one), CanCast(game, other)));
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public void Flameskull_lends_its_cards_until_the_end_of_your_next_turn(int later, bool offered)
    {
        var game = Start();
        var it = Put(game, "Flameskull");
        var top = Top(game, "Mountain");
        Dies(game, it);
        for (var i = 0; i < later; i++)
        {
            Next(game, P1);
            Next(game, P0);
        }
        Assert.Equal((offered, offered), (CanCast(game, it), CanCast(game, top)));
    }

    [Fact]
    public void Flameskull_gone_from_the_graveyard_exiles_nothing()
    {
        var game = Start();
        var it = Put(game, "Flameskull");
        var top = Top(game, Bear);
        game.MoveToZone(it, Zone.Graveyard);
        game.CheckStateAndTriggers();
        game.MoveToZone(it, Zone.Hand);
        Settle(game);
        Assert.Equal("Hand,Library", Zones(game, it, top));
    }

    [Fact]
    public void Flameskull_cant_block()
    {
        var game = Start();
        var it = Put(game, "Flameskull");
        var foe = Foe(game);
        Next(game, P1);
        Fight(game, [foe], (it, foe));
        Assert.Equal((18, 0), (Life(game), Damage(game, foe)));
    }

    [Theory]
    [InlineData("Treasure", "One")]
    [InlineData("Widget", "Three")]
    [InlineData("no", "")]
    public void Iron_Man_turns_an_artifact_into_one_that_costs_one_more(string gives, string found)
    {
        var game = Start(new Do($"Robot|{gives}|Elf|One|Three", yes: gives != "no"));
        var it = Play(game, "Iron Man, Titan of Innovation", "{3}{U}{R}");
        Assert.True(Has(game, it, "Flying") && Has(game, it, "Haste"));
        var (widget, robot) = (Put(game, Relic("{2}", "Widget"), P0), Put(game, Thing("Robot", "{2}", "Artifact", "Creature"), P0));
        ObjectId[] library = [Top(game, Creature("Elf", cost: "{G}")), Top(game, Relic("{1}", "One")), Top(game, Relic("{2}", "Two")), Top(game, Relic("{3}", "Three"))];
        Fight(game, [it]);
        Assert.Equal((found, gives == "Widget" ? Zone.Graveyard : Zone.Battlefield, gives == "Treasure" ? 0 : 1), (Named(game, library.Where(x => In(game, x) == Zone.Battlefield)), In(game, widget), Tokens(game).Count));
        Assert.All(library.Where(x => In(game, x) == Zone.Battlefield), x => Assert.True(Tapped(game, x)));
        Assert.Equal((Zone.Battlefield, 16), (In(game, robot), Life(game, P1)));
    }

    [Theory]
    [InlineData(true, 1, "Battlefield,Library", "2/2")]
    [InlineData(false, 2, "Library,Library", "3/3")]
    public void Purestrain_Genestealer_trades_a_counter_for_a_basic_land(bool pays, int counters, string zones, string size)
    {
        var game = Start(new Do("Ancient Tomb|Mountain", yes: pays));
        var it = Play(game, "Purestrain Genestealer", "{2}{G}");
        Assert.Equal((2, "3/3"), (Counters(game, it), PT(game, it)));
        var (basic, other) = (Top(game, "Mountain"), Top(game, "Ancient Tomb"));
        Attack(game, it);
        Assert.Equal((counters, zones, size, pays), (Counters(game, it), Zones(game, basic, other), PT(game, it), Tapped(game, basic)));
    }

    [Fact]
    public void Purestrain_Genestealer_without_a_counter_finds_nothing()
    {
        var game = Start(new Do("Mountain"));
        var it = Put(game, "Purestrain Genestealer");
        Count(game, it, "+1/+1", -Counters(game, it));
        var basic = Top(game, "Mountain");
        Attack(game, it);
        Assert.Equal(Zone.Library, In(game, basic));
    }

    [Theory]
    [InlineData("Big", true, 2, 13)]
    [InlineData("Token", true, 2, 17)]
    [InlineData("Big", false, 0, 17)]
    [InlineData("Forest", true, 2, 13)]
    public void Shadow_throws_a_permanent_for_two_cards_and_its_mana_value(string gives, bool pays, int drawn, int life)
    {
        var game = Start(new Do($"Shadow, Mysterious Assassin|{gives}|Big", yes: pays));
        var it = Play(game, "Shadow, Mysterious Assassin", "{2}{B}");
        Assert.True(Has(game, it, "Deathtouch"));
        Put(game, "Forest");
        Mine(game, name: "Big", cost: "{3}{G}");
        Put(game, Creature("Token") with { IsToken = true, ManaCost = ManaCost.Free }, P0);
        Fight(game, [it]);
        Assert.Equal((drawn, life, Zone.Battlefield, 1), (Hand(game), Life(game, P1), In(game, it), On(game, "Forest")));
    }

    [Theory]
    [InlineData(true, 20)]
    [InlineData(false, 18)]
    public void Magitek_Scythe_may_be_attached_as_it_enters_and_then_must_be_blocked(bool attaches, int life)
    {
        var game = Start(new Do("Foe|Mine", yes: attaches));
        var (mine, foe) = (Mine(game), Foe(game, 2, 3));
        var it = Play(game, "Magitek Scythe", "{4}");
        Assert.Equal((attaches ? "4/3" : "2/2", attaches), (PT(game, mine), Has(game, mine, "FirstStrike")));
        Fight(game, [mine]);
        Assert.Equal((life, attaches ? Zone.Graveyard : Zone.Battlefield, 0), (Life(game, P1), In(game, foe), Damage(game, mine)));
        Next(game, P0);
        Assert.False(Has(game, mine, "FirstStrike"));
        if (attaches)
            return;
        OnlyAsASorcery(game, it, "{2}");
        Pay(game, it, "{2}");
        Assert.Equal(("4/3", false), (PT(game, mine), Has(game, mine, "FirstStrike")));
    }

    [Theory]
    [InlineData("Relic of theirs", "0:1", Zone.Graveyard)]
    [InlineData("Relic of mine", "1:0", Zone.Graveyard)]
    [InlineData("Darksteel Ingot of theirs", "0:0", Zone.Battlefield)]
    [InlineData("none", "0:0", Zone.Battlefield)]
    public void Acolyte_Hybrid_destroys_an_artifact_whose_controller_draws(string what, string hands, Zone after)
    {
        var game = Start(new Do("Foe|Relic|Darksteel Ingot", few: what == "none"));
        var it = Play(game, "Acolyte Hybrid", "{2}{R}");
        Foe(game);
        var relic = Put(game, what.StartsWith("Dark") ? Named("Darksteel Ingot") : Relic(), what.EndsWith("mine") ? P0 : P1);
        if (what == "none")
        {
            game = Start(new Do("nothing", few: true));
            it = Put(game, "Acolyte Hybrid");
        }
        Attack(game, it);
        if (what != "none")
            Assert.Equal(after, In(game, relic));
        Assert.Equal(hands, Hands(game));
    }

    [Theory]
    [InlineData(2, 9, 20)]
    [InlineData(3, 1, 18)]
    public void Locke_isnt_blocked_by_greater_power(int power, int toughness, int life)
    {
        var game = Start();
        var it = Play(game, "Locke, Treasure Hunter", "{1}{B}{R}");
        var foe = Foe(game, power, toughness);
        Fight(game, [it], (foe, it));
        Assert.Equal(life, Life(game, P1));
    }

    [Fact]
    public void Locke_mugs_each_player_and_lends_one_of_their_spells()
    {
        var game = Start(new Do("P1"));
        var it = Put(game, "Locke, Treasure Hunter");
        var (mine, theirs) = (Top(game, "Lightning Bolt"), Top(game, "Shock", P1));
        var older = Put(game, "Shock", P1, Zone.Graveyard);
        Attack(game, it);
        Assert.Equal(("Graveyard,Graveyard", 0), (Zones(game, mine, theirs), Tokens(game).Count));
        Assert.Equal((true, true, false), (CanCast(game, mine), CanCast(game, theirs), CanCast(game, older)));
        Assert.Null(Way(game, theirs, "{G}"));
        Spend(game, theirs, "{R}");
        Assert.Equal((18, false, false), (Life(game, P1), CanCast(game, mine), CanCast(game, theirs)));
        Assert.Contains(theirs, game.State.Player(P1).Graveyard);
    }

    [Theory]
    [InlineData("Forest", "Forest")]
    [InlineData("Shock", "Forest")]
    public void Locke_finds_one_Treasure_with_a_land_and_lends_for_a_turn(string mine, string theirs)
    {
        var game = Start();
        var it = Put(game, "Locke, Treasure Hunter");
        var (card, land) = (Top(game, mine), Top(game, theirs, P1));
        Attack(game, it);
        Assert.Equal("Colorless Artifact Treasure", Made(game));
        Begin(game, Step.Main2);
        Assert.Equal((mine == "Shock", false), (CanCast(game, card), CanCast(game, land)));
        Next(game, P1);
        Next(game, P0);
        Assert.False(CanCast(game, card));
    }

    [Theory]
    [InlineData(20, 10, 30)]
    [InlineData(15, 7, 28)]
    public void Shard_of_the_Nightbringer_cast_drains_half_their_life(int before, int after, int mine)
    {
        var game = Start();
        Hit(game, Mine(game), P1, 20 - before);
        var it = Play(game, "Shard of the Nightbringer", "{5}{B}{B}{B}");
        Assert.Equal((after, mine, "8/8", true), (Life(game, P1), Life(game), PT(game, it), Has(game, it, "Flying")));
        Enter(game, "Shard of the Nightbringer");
        Assert.Equal((after, mine), (Life(game, P1), Life(game)));
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(0, false)]
    [InlineData(1, true)]
    public void Commander_Sofia_Daguerre_crashes_into_a_legend_for_a_Junk_token(int owner, bool indestructible)
    {
        var game = Start(new Do("Foe|Mine|Legend"));
        Foe(game);
        var legend = Put(game, indestructible ? Named("Darksteel Reactor") with { Name = "Legend", Supertypes = ["Legendary"] } : Legend("Legend"), owner == 0 ? P0 : P1);
        Next(game, P1);
        Next(game, P0);
        var it = Play(game, "Commander Sofia Daguerre", "{3}{W}");
        Assert.Equal((indestructible ? Zone.Battlefield : Zone.Graveyard, Zone.Battlefield), (In(game, legend), In(game, it)));
        Assert.Equal(("Colorless Artifact Junk", ""), (Made(game, owner == 0 ? P0 : P1), Made(game, owner == 0 ? P1 : P0)));
        if (owner == 1)
            return;
        var top = Top(game, "Mountain");
        var junk = Tokens(game)[0].Id;
        Begin(game, Step.Upkeep);
        Assert.False(Offered(game, junk));
        Begin(game, Step.Main1);
        Pay(game, junk, "{T}");
        Assert.Equal((Zone.Exile, true, 0), (In(game, top), CanCast(game, top), Tokens(game).Count));
        Next(game, P0);
        Assert.False(CanCast(game, top));
    }

    [Fact]
    public void Commander_Sofia_Daguerre_has_flash_and_may_crash_into_nothing()
    {
        var game = Start(new Do("nothing", few: true));
        var legend = Put(game, Legend("Legend"), P1);
        Next(game, P1);
        Play(game, "Commander Sofia Daguerre", "{3}{W}");
        Assert.Equal((Zone.Battlefield, 0, 0), (In(game, legend), Tokens(game).Count, Tokens(game, P1).Count));
    }

    [Fact]
    public void Inquisitorial_Rosette_brings_an_attacking_Astartes()
    {
        var game = Start(new Do("Mine"));
        var (mine, other, foe) = (Mine(game), Mine(game, name: "Other"), Foe(game));
        var it = Play(game, "Inquisitorial Rosette", "{2}");
        OnlyAsASorcery(game, it, "{3}");
        Pay(game, it, "{3}");
        Fight(game, [mine, other], (foe, other));
        var token = Assert.Single(Tokens(game)).Id;
        Assert.Equal(("2/2 White Creature Astartes Warrior", true, false, 14), (Looks(game, token), Has(game, token, "Vigilance"), Tapped(game, token), Life(game, P1)));
        Assert.Equal((true, true, true, false), (Has(game, mine, "Menace"), Has(game, other, "Menace"), Has(game, token, "Menace"), Has(game, foe, "Menace")));
        Next(game, P0);
        Assert.False(Has(game, mine, "Menace") || Has(game, token, "Menace"));
        Fight(game, [other], (foe, other));
        Assert.Equal((1, 14), (Tokens(game).Count, Life(game, P1)));
    }

    [Theory]
    [InlineData("wounded", Zone.Exile, "2/2 Black Creature Zombie")]
    [InlineData("mine", Zone.Exile, "2/2 Black Creature Zombie")]
    [InlineData("wounded last turn", Zone.Graveyard, "")]
    [InlineData("unhurt", Zone.Graveyard, "")]
    public void Wight_raises_and_exiles_what_it_hurt_this_turn(string what, Zone after, string made)
    {
        var game = Start();
        var it = Play(game, "Wight", "{1}{B}");
        Assert.True(Tapped(game, it));
        var dead = what == "mine" ? Mine(game, 2, 9) : Foe(game, 2, 9);
        if (what != "unhurt")
            Hit(game, it, dead, 1);
        if (what.EndsWith("last turn"))
            Next(game, P1);
        Dies(game, dead);
        Assert.Equal((after, made), (In(game, dead), Made(game)));
        Assert.All(Tokens(game), x => Assert.True(x.Tapped));
    }

    [Theory]
    [InlineData("Foe", "P1", Zone.Graveyard, "0:4")]
    [InlineData("nothing", "P0", Zone.Battlefield, "3:0")]
    public void Necron_Deathmark_destroys_a_creature_and_mills(string creature, string player, Zone after, string buried)
    {
        var game = Start(new Do($"{creature}|{player}", few: creature == "nothing"));
        var foe = Foe(game);
        Next(game, P1);
        Play(game, "Necron Deathmark", "{3}{B}{B}");
        Assert.Equal((after, buried), (In(game, foe), $"{Buried(game)}:{Buried(game, P1)}"));
    }

    [Theory]
    [InlineData(2, 1)]
    [InlineData(0, 0)]
    public void Malboro_breathes_on_the_opponent(int cards, int left)
    {
        var game = Start();
        for (var i = 0; i < cards; i++)
            Put(game, Bear, P1, Zone.Hand);
        var held = Put(game, Bear, P0, Zone.Hand);
        var library = Library(game, P1);
        Play(game, "Malboro", "{4}{B}{B}");
        Assert.Equal((left, "20:18", library - 3, 3, Zone.Hand), (Hand(game, P1), Lives(game), Library(game, P1), game.State.Player(P1).Exile.Count, In(game, held)));
    }

    [Fact]
    public void Malboro_cycles_for_any_Swamp()
    {
        var game = Start(new Do("Mountain|Bayou"));
        Top(game, "Mountain");
        Top(game, "Bayou");
        Channel(game, "Malboro", "{2}", "");
        Assert.Equal("Bayou", InHand(game));
    }

    [Fact]
    public void White_Dragon_freezes_a_creature_through_its_next_untap_step()
    {
        var game = Start(new Do("Mine|Foe"));
        var (mine, foe, other) = (Mine(game), Foe(game), Foe(game, name: "Other"));
        game.Emit(new Tapped(other));
        var it = Play(game, "White Dragon", "{4}{W}{W}");
        Assert.Equal((true, false, true), (Tapped(game, foe), Tapped(game, mine), Has(game, it, "Flying")));
        Untaps(game, P1);
        Assert.Equal((true, false), (Tapped(game, foe), Tapped(game, other)));
        Untaps(game, P0);
        Untaps(game, P1);
        Assert.False(Tapped(game, foe));
    }

    [Fact]
    public void Triarch_Praetorian_draws_only_when_it_comes_from_a_graveyard()
    {
        var game = Start();
        var it = Play(game, "Triarch Praetorian", "{1}{B}");
        Assert.Equal((0, 20, true), (Hand(game), Life(game), Has(game, it, "Flying")));
        Dies(game, it);
        OnlyAsASorcery(game, it, "{4}{B}");
        Pay(game, it, "{4}{B}");
        Assert.Equal((2, 18, Zone.Battlefield, true), (Hand(game), Life(game), In(game, it), Has(game, it, "Haste")));
        Begin(game, Step.End);
        Assert.Equal(Zone.Exile, In(game, it));
    }

    [Theory]
    [InlineData("Mountain")]
    [InlineData("Test Bear")]
    public void Prosper_lends_a_card_and_makes_a_Treasure_when_it_is_played(string card)
    {
        var game = Start();
        var it = Play(game, "Prosper, Tome-Bound", "{2}{B}{R}");
        Assert.True(Has(game, it, "Deathtouch"));
        var top = Top(game, card == "Mountain" ? Named(card) : Bear);
        Begin(game, Step.End, P1);
        Assert.Equal(Zone.Library, In(game, top));
        Begin(game, Step.End);
        Assert.Equal(Zone.Exile, In(game, top));
        Next(game, P1);
        Next(game, P0);
        Cast(game, Bear);
        Assert.Empty(Tokens(game));
        Assert.True(CanCast(game, top));
        game.Take(game.LegalActions(P0).First(x => x is CastSpell cast && cast.Card == top || x is PlayLand land && land.Card == top), P0);
        Settle(game);
        Assert.Equal((Zone.Battlefield, "Colorless Artifact Treasure"), (In(game, top), Made(game)));
    }

    [Fact]
    public void Prosper_lends_its_card_no_longer_than_your_next_turn()
    {
        var game = Start();
        Put(game, "Prosper, Tome-Bound");
        var top = Top(game, "Lightning Bolt");
        Begin(game, Step.End);
        Next(game, P1);
        Assert.True(CanCast(game, top));
        Next(game, P0, Step.End);
        Assert.True(CanCast(game, top));
        Next(game, P1);
        Assert.False(CanCast(game, top));
    }

    [Theory]
    [InlineData("P1", 3, "4:0")]
    [InlineData("P0", 0, "0:4")]
    public void Canoptek_Scarab_Swarm_makes_an_insect_for_each_artifact_or_land_it_eats(string whose, int made, string buried)
    {
        var game = Start(new Do(whose));
        Bury(game, 4);
        foreach (var name in new[] { "Forest", "Darksteel Citadel", "Bonesplitter", "Shock" })
            Put(game, name, P1, Zone.Graveyard);
        var it = Play(game, "Canoptek Scarab Swarm", "{4}");
        Assert.Equal((made, buried, true), (Tokens(game).Count, $"{Buried(game)}:{Buried(game, P1)}", Has(game, it, "Flying")));
        Assert.All(Tokens(game), x => Assert.Equal(("1/1 Colorless Artifact Creature Insect", true), (Looks(game, x.Id), Has(game, x.Id, "Flying"))));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Omega_stuns_a_permanent_and_gains_life_for_nonbasic_lands(bool stuns)
    {
        var game = Start(new Do(stuns ? "Mine|Plains|Relic" : "nothing", few: !stuns));
        Mine(game);
        Lands(game, "Forest", "Bayou", "Darksteel Citadel");
        Put(game, "Bayou", P1);
        var (land, relic) = (Put(game, "Plains", P1), Put(game, Relic(), P1));
        var it = Play(game, "Omega, Heartless Evolution", "{5}{G}{U}");
        Assert.Equal((stuns, stuns ? 2 : 0, 22, false, "8/8"), (Tapped(game, relic), Counters(game, relic, "stun"), Life(game), Tapped(game, land), PT(game, it)));
        if (!stuns)
            return;
        Untaps(game, P1);
        Assert.Equal((true, 1), (Tapped(game, relic), Counters(game, relic, "stun")));
    }

    [Fact]
    public void Cleopatra_strengthens_two_other_legends_at_your_end_step()
    {
        var game = Start(new Do("Cleopatra, Exiled Pharaoh|Mine|One|Theirs|Two"));
        var it = Play(game, "Cleopatra, Exiled Pharaoh", "{2}{B}{G}");
        ObjectId[] all = [it, Mine(game), Put(game, Legend("One"), P0), Put(game, Legend("Theirs"), P1), Put(game, Legend("Two"), P0)];
        Begin(game, Step.End, P1);
        Assert.Equal("0,0,0,0,0", string.Join(",", all.Select(x => Counters(game, x))));
        Begin(game, Step.End);
        Assert.Equal("0,0,1,1,0", string.Join(",", all.Select(x => Counters(game, x))));
    }

    [Theory]
    [InlineData("legend", 3, 18)]
    [InlineData("theirs", 3, 18)]
    [InlineData("bare legend", 0, 20)]
    [InlineData("bear", 0, 20)]
    [InlineData("herself", 3, 18)]
    public void Cleopatra_draws_for_each_counter_on_a_dying_legend(string what, int drawn, int life)
    {
        var game = Start();
        var it = Put(game, "Cleopatra, Exiled Pharaoh");
        var dies = what == "herself" ? it : Put(game, what == "bear" ? Bear : Legend("One"), what == "theirs" ? P1 : P0);
        if (!what.StartsWith("bare "))
        {
            Count(game, dies, "+1/+1", 2);
            Count(game, dies, "stun", 1);
        }
        Dies(game, dies);
        Assert.Equal((drawn, life), (Hand(game), Life(game)));
    }

    [Fact]
    public void Firbolg_Flutist_borrows_a_creature_with_haste_and_myriad()
    {
        var game = Start(new Do("Mine|Foe"));
        Mine(game);
        var foe = Foe(game);
        game.Emit(new Tapped(foe));
        Play(game, "Firbolg Flutist", "{4}{R}{R}");
        Assert.Equal((P0, false, true, true), (game.State.Object(foe).Controller, Tapped(game, foe), Has(game, foe, "Haste"), Has(game, foe, "Myriad")));
        Fight(game, [foe]);
        Assert.Equal((18, 0), (Life(game, P1), Tokens(game).Count));
        Next(game, P1);
        Assert.Equal((P1, false, false), (game.State.Object(foe).Controller, Has(game, foe, "Haste"), Has(game, foe, "Myriad")));
    }

    [Theory]
    [InlineData("itself", Zone.Graveyard, "21:19")]
    [InlineData("itself", Zone.Exile, "21:19")]
    [InlineData("Relic", Zone.Graveyard, "21:19")]
    [InlineData("Relic", Zone.Exile, "21:19")]
    [InlineData("Relic", Zone.Hand, "20:20")]
    [InlineData("Token", Zone.Graveyard, "20:20")]
    [InlineData("Theirs", Zone.Graveyard, "20:20")]
    [InlineData("Bear", Zone.Exile, "20:20")]
    public void Psychomancer_drains_for_nontoken_artifacts_that_go(string what, Zone to, string lives)
    {
        var game = Start();
        var it = Play(game, "Psychomancer", "{1}{B}");
        Assert.True(Has(game, it, "Flying"));
        Leaves(game, what == "itself" ? it : Put(game, what == "Bear" ? Bear : Relic() with { IsToken = what == "Token" }, what == "Theirs" ? P1 : P0), to);
        Assert.Equal(lives, Lives(game));
    }

    [Theory]
    [InlineData("", 2, "B")]
    [InlineData("Elf", 3, "C")]
    [InlineData("Human", 2, "B")]
    [InlineData("Borg", 2, "B")]
    public void Hoshi_Sato_looks_at_a_card_for_each_creature_type(string type, int seen, string taken)
    {
        var game = Start(new Do("D|C|B|A"));
        Foe(game, type: "Dragon");
        if (type != "")
            Put(game, type == "Borg" ? Creature("Drone") with { Subtypes = ["Borg", "Goblin"] } : Creature("Friend", type: type), P0);
        ObjectId[] cards = [.. new[] { "D", "C", "B", "A" }.Select(x => Top(game, Creature(x)))];
        Play(game, "Hoshi Sato, Exolinguist", "{4}{U}");
        Assert.Equal(taken, InHand(game));
        var library = game.State.Player(P0).Library;
        Assert.Equal(4 - seen, cards.Count(x => library.IndexOf(x) is >= 0 and < 4));
        Assert.Equal(seen - 1, cards.Count(x => library.IndexOf(x) >= library.Count - seen + 1));
    }

    /// <summary>Takes the modes named, one after the other, pays that many times and answers the rest as <see cref="Do"/>.</summary>
    sealed class Modes(string wants, params string[] modes) : IDecisionMaker
    {
        int _paid;
        readonly List<string> _left = [.. modes];
        public List<string> Asked { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Asked.Add(decision.Prompt);
            if (decision is ChooseOne one && _left.Find(m => one.Options.Any(x => x.Contains(m, StringComparison.OrdinalIgnoreCase))) is { } mode)
            {
                _left.Remove(mode);
                return DecisionResponse.Choose(one.Options.FindIndex(x => x.Contains(mode, StringComparison.OrdinalIgnoreCase)));
            }
            if (decision is YesNo { Prompt: var asked } && asked.Contains("Pay {1}", StringComparison.OrdinalIgnoreCase))
                return new DecisionResponse(Yes: _paid++ < modes.Length);
            return new Do(wants, number: modes.Length).Decide(state, decision);
        }
    }

    [Theory]
    [InlineData("damage", "20:18", "Shock", true)]
    [InlineData("damage,discard", "20:18", "Mountain", true)]
    [InlineData("damage,discard,block", "20:18", "Mountain", false)]
    [InlineData("", "20:20", "Shock", true)]
    public void Hawkeye_pays_for_up_to_three_tricks_when_he_becomes_tapped(string modes, string lives, string held, bool blocks)
    {
        var tricks = modes.Split(',', StringSplitOptions.RemoveEmptyEntries);
        var game = Start(new Modes("P1|Foe", tricks));
        var it = Play(game, "Hawkeye, Master Marksman", "{1}{R}");
        Assert.True(Has(game, it, "Reach") && Has(game, it, "FirstStrike"));
        Hold(game, "Shock");
        Top(game, "Mountain");
        var foe = Foe(game, 0, 9);
        Pool(game, "{3}");
        game.Emit(new Tapped(it));
        Settle(game);
        Assert.Equal((lives, held, 3 - tricks.Length), (Lives(game), InHand(game), game.P0().Pool.Total));
        var mine = Mine(game);
        Fight(game, [mine], (foe, mine));
        Assert.Equal(blocks ? 2 : 0, Damage(game, foe));
    }

    [Fact]
    public void Sephiroth_makes_your_modified_creatures_seven_five()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Sephiroth, Fallen Hero", "{3}{R}{W}");
        var (mine, plain, grown, armed, foe) = (Mine(game, 1, 1), Mine(game, name: "Plain"), Mine(game, name: "Grown"), Mine(game, name: "Armed"), Foe(game));
        Count(game, grown, "+1/+1", 1);
        Count(game, foe, "+1/+1", 1);
        game.Emit(new Attached(Put(game, "Bonesplitter"), armed));
        var cursed = Mine(game, name: "Cursed");
        game.Emit(new Attached(Put(game, "Holy Strength", P1), cursed));
        Attack(game, it);
        Assert.Equal((1, "7/5", "2/2", "8/6", "9/5", "3/3", "3/4", "7/5"), (Counters(game, mine, "cell"), PT(game, mine), PT(game, plain), PT(game, grown), PT(game, armed), PT(game, foe), PT(game, cursed), PT(game, it)));
        Next(game, P1);
        Assert.Equal((1, "1/1", "3/3"), (Counters(game, mine, "cell"), PT(game, mine), PT(game, grown)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Sephiroth_returns_for_a_modified_creature(bool modified)
    {
        var game = Start(new Do("Plain|Mine"));
        var it = Put(game, "Sephiroth, Fallen Hero", P0, Zone.Graveyard);
        var (plain, mine) = (Mine(game, name: "Plain"), Mine(game));
        Count(game, Foe(game), "+1/+1", 1);
        if (!modified)
        {
            Assert.False(Offered(game, it, "{3}"));
            return;
        }
        Count(game, mine, "+1/+1", 1);
        Pay(game, it, "{3}");
        Assert.Equal(("Battlefield,Battlefield,Graveyard", true), (Zones(game, it, plain, mine), Tapped(game, it)));
        Count(game, plain, "+1/+1", 1);
        Assert.False(Offered(game, it, "{3}"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Spider_Man_may_be_tapped_to_save_another_creature(bool taps)
    {
        var game = Start(new Do("Spider-Man, To the Rescue|Foe|Mine|Home", yes: taps));
        var (mine, home) = (Mine(game), Mine(game, name: "Home"));
        Foe(game);
        Attack(game, mine);
        var it = Spend(game, "Spider-Man, To the Rescue", "{2}{W}");
        Assert.True(Has(game, it, "Reach") && Has(game, it, "Vigilance"));
        Assert.Equal((taps, taps, false, false), (Tapped(game, it), Has(game, home, "Indestructible"), Has(game, mine, "Indestructible"), Has(game, it, "Indestructible")));
        Next(game, P1);
        Assert.False(Has(game, home, "Indestructible"));
        Assert.True(CanCast(game, Hold(game, "Spider-Man, To the Rescue")));
    }

    [Fact]
    public void Devoted_Paladin_strengthens_your_creatures_for_a_turn()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Devoted Paladin", "{4}{W}");
        Assert.Equal(("3/3", "5/5", "2/2"), (PT(game, mine), PT(game, it), PT(game, foe)));
        Assert.Equal((true, true, false), (Has(game, mine, "Vigilance"), Has(game, it, "Vigilance"), Has(game, foe, "Vigilance")));
        Next(game, P1);
        Assert.Equal(("2/2", "4/4", false), (PT(game, mine), PT(game, it), Has(game, mine, "Vigilance")));
    }

    [Theory]
    [InlineData("both", 2)]
    [InlineData("cast", 2)]
    [InlineData("bear", 0)]
    [InlineData("theirs", 0)]
    public void Imotekh_makes_two_warriors_when_artifact_cards_leave_your_graveyard(string what, int made)
    {
        var game = Start(new Do("P0"), new Do("P0"));
        Play(game, "Imotekh the Stormlord", "{2}{B}{B}");
        var whose = what == "theirs" ? P1 : P0;
        ObjectId[] dead = what == "bear" ? [Put(game, Bear, whose, Zone.Graveyard)] : [Put(game, Relic(), whose, Zone.Graveyard), Put(game, Relic("{2}"), whose, Zone.Graveyard)];
        if (what == "cast")
            Leaves(game, dead[0], Zone.Hand);
        else
        {
            var crypt = Put(game, "Tormod's Crypt", P1);
            if (what == "theirs")
                Leaves(game, dead[0], Zone.Exile);
            else
                Pay(game, crypt, "{T}", by: P1);
        }
        Assert.Equal(made, Tokens(game).Count);
        Assert.All(Tokens(game), x => Assert.Equal("2/2 Black Artifact Creature Necron Warrior", Looks(game, x.Id)));
    }

    [Fact]
    public void Imotekh_leads_another_artifact_creature_into_combat()
    {
        var game = Start(new Do("Imotekh the Stormlord|Relic|Mine|Theirs|Robot"));
        var it = Put(game, "Imotekh the Stormlord");
        Mine(game);
        Put(game, Relic(), P0);
        Put(game, Thing("Theirs", "{2}", "Artifact", "Creature"), P1);
        var robot = Put(game, Thing("Robot", "{2}", "Artifact", "Creature"), P0);
        Begin(game, Step.BeginCombat, P1);
        Assert.Equal("2/2", PT(game, robot));
        Begin(game, Step.BeginCombat);
        Assert.Equal(("4/4", true, "3/3"), (PT(game, robot), Has(game, robot, "Menace"), PT(game, it)));
        Next(game, P1);
        Assert.Equal(("2/2", false), (PT(game, robot), Has(game, robot, "Menace")));
    }

    [Theory]
    [InlineData("Legend", true)]
    [InlineData("Robot", true)]
    [InlineData("Saga", true)]
    [InlineData("Mine", false)]
    public void Tegan_Jovanka_makes_an_attacking_historic_creature_brave(string who, bool brave)
    {
        var game = Start(new Do("Home|Mine|" + who));
        var it = Play(game, "Tegan Jovanka", "{2}{W}");
        Put(game, Legend("Home"), P0);
        var other = Mine(game, name: "Other");
        var card = who switch
        {
            "Legend" => Legend(who),
            "Robot" => Thing(who, "{2}", "Artifact", "Creature"),
            "Saga" => Thing(who, "{2}", "Enchantment", "Creature") with { Subtypes = ["Saga"] },
            _ => Creature(who)
        };
        var historic = Put(game, card, P0);
        Attack(game, other, historic);
        Assert.Equal((brave ? "3/3" : "2/2", brave, "2/2", "2/2"), (PT(game, historic), Has(game, historic, "Indestructible"), PT(game, other), PT(game, it)));
        Next(game, P1);
        Assert.Equal(("2/2", false), (PT(game, historic), Has(game, historic, "Indestructible")));
    }

    [Fact]
    public void Spider_Man_India_lifts_a_creature_for_each_creature_spell()
    {
        var game = Start(new Do("Foe|Mine"));
        var mine = Mine(game);
        Foe(game);
        var it = Play(game, "Spider-Man India", "{3}{G}{W}");
        Cast(game, Relic());
        Assert.Equal("2/2", PT(game, mine));
        Cast(game, Bear, settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal(("3/3", true, 0, "4/4"), (PT(game, mine), Has(game, mine, "Flying"), On(game, "Test Bear"), PT(game, it)));
        Settle(game);
        Next(game, P1);
        Assert.Equal(("3/3", false), (PT(game, mine), Has(game, mine, "Flying")));
        Cast(game, Bear, P1);
        Assert.Equal("3/3", PT(game, mine));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Spider_Man_India_swings_in_for_a_tapped_creature(bool tapped)
    {
        var game = Start(new Do("Fresh|Mine"));
        var (mine, fresh) = (Mine(game), Mine(game, name: "Fresh"));
        if (tapped)
            game.Emit(new Tapped(mine));
        var it = Hold(game, "Spider-Man India");
        Assert.Null(Way(game, it, "{1}{G}{G}", WebSlinging));
        Assert.Equal(tapped, Way(game, it, "{1}{G}{W}", WebSlinging) is not null);
        if (!tapped)
            return;
        Spend(game, it, "{1}{G}{W}", WebSlinging);
        Assert.Equal("Battlefield,Hand,Battlefield", Zones(game, it, mine, fresh));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Luke_Cage_attacking_alone_is_unbreakable(bool alone)
    {
        var game = Start();
        var mine = Mine(game);
        var it = Play(game, "Luke Cage, Power Man", "{3}{W}");
        Attack(game, alone ? [it] : [it, mine]);
        Assert.Equal((alone ? "4/5" : "2/5", alone, "2/2"), (PT(game, it), Has(game, it, "Indestructible"), PT(game, mine)));
        Next(game, P1);
        Assert.Equal(("2/5", false), (PT(game, it), Has(game, it, "Indestructible")));
    }

    [Theory]
    [InlineData(2, true)]
    [InlineData(3, false)]
    public void Auron_exiles_a_weaker_creature_until_he_leaves(int power, bool exiled)
    {
        var game = Start(new Do("Mine|Foe"));
        var (mine, foe) = (Mine(game, 1, 1), Foe(game, power, 2));
        var it = Play(game, "Auron, Venerated Guardian", "{3}{W}");
        Assert.True(Has(game, it, "Vigilance"));
        Attack(game, it);
        Assert.Equal((1, "3/6", exiled ? Zone.Exile : Zone.Battlefield, Zone.Battlefield), (Counters(game, it), PT(game, it), In(game, foe), In(game, mine)));
        Leaves(game, it, Zone.Hand);
        Assert.Equal((Zone.Battlefield, P1), (In(game, foe), game.State.Object(foe).Controller));
    }

    [Fact]
    public void The_Wondrous_Wasp_stings_a_creature_while_she_stays()
    {
        var game = Start(new Do("Storm Crow"));
        var crow = Put(game, "Storm Crow", P1);
        Next(game, P1);
        var it = Play(game, "The Wondrous Wasp", "{1}{U}");
        Assert.Equal((true, false, true), (Tapped(game, crow), Has(game, crow, "Flying"), Has(game, it, "Flying")));
        Next(game, P0);
        Assert.False(Has(game, crow, "Flying"));
        Dies(game, it);
        Assert.True(Has(game, crow, "Flying"));
    }

    [Fact]
    public void The_Wondrous_Wasp_gone_already_only_taps()
    {
        var game = Start(new Do("Storm Crow"));
        var crow = Put(game, "Storm Crow", P1);
        var it = Play(game, "The Wondrous Wasp", "{1}{U}", settle: false);
        ResolveTop(game);
        game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal((true, true), (Tapped(game, crow), Has(game, crow, "Flying")));
    }

    [Fact]
    public void Githzerai_Monk_taps_all_creatures_you_dont_control()
    {
        var game = Start();
        var (mine, foe, other, relic) = (Mine(game), Foe(game), Foe(game), Put(game, Relic(), P1));
        Next(game, P1);
        var it = Play(game, "Githzerai Monk", "{4}{W}");
        Assert.Equal((false, true, true, false, false, true), (Tapped(game, mine), Tapped(game, foe), Tapped(game, other), Tapped(game, relic), Tapped(game, it), Has(game, it, "Flying")));
    }

    [Theory]
    [InlineData("Foe", "Artifact", true)]
    [InlineData("Plains", "Artifact", true)]
    [InlineData("Relic", "Artifact", false)]
    [InlineData("Foe", "Creature", false)]
    public void Quake_taps_a_creature_or_land_for_each_noncreature_spell(string aim, string spell, bool taps)
    {
        var game = Start(new Do(aim + "|Quake, Agent of S.H.I.E.L.D."));
        Play(game, "Quake, Agent of S.H.I.E.L.D.", "{2}{W}");
        var ids = new Dictionary<string, ObjectId> { ["Foe"] = Foe(game), ["Plains"] = Put(game, "Plains", P1), ["Relic"] = Put(game, Relic(), P1) };
        Cast(game, Thing("Spell", "{2}", spell));
        Assert.Equal(taps, Tapped(game, ids[aim]));
    }

    // ---- Keywords with costs of their own ----

    static TurnFaceUp Turning(Game game, ObjectId card, string mana = "")
    {
        Pool(game, mana);
        game.Emit(new PriorityGiven(P0));
        return game.LegalActions(P0).OfType<TurnFaceUp>().SingleOrDefault(x => x.Permanent == card);
    }

    static void TurnUp(Game game, ObjectId card)
    {
        game.Take(Turning(game, card), P0);
        Settle(game);
        Assert.False(game.State.Object(card).FaceDown);
    }

    /// <summary>A spell of the opponent's aimed at something with ward; what they have to pay the ward with is this mana.</summary>
    static ObjectId Aimed(Game game, string spell, string mana, string forWard = "")
    {
        var card = Spend(game, spell, mana, by: P1, settle: false);
        Pool(game, forWard, P1);
        Settle(game);
        return card;
    }

    [Fact]
    public void Fathom_Seer_turns_up_for_two_Islands_and_draws_two()
    {
        var game = Start();
        Play(game, "Fathom Seer", "{1}{U}");
        Assert.Equal(0, Hand(game));
        var it = Spend(game, "Fathom Seer", "{3}", FaceDown);
        Assert.Equal("2/2", PT(game, it));
        var lands = Lands(game, "Island", "Forest");
        Put(game, "Island", P1);
        Assert.Null(Turning(game, it, "{4}{U}"));
        var tundra = Lands(game, "Tundra")[0];
        TurnUp(game, it);
        Assert.Equal(("Hand,Battlefield,Hand", "1/3", 4), (Zones(game, [.. lands, tundra]), PT(game, it), Hand(game)));
    }

    [Fact]
    public void Putrid_Raptor_turns_up_for_a_Zombie_card()
    {
        var game = Start(new Do("Bear|Rat|Zombie"));
        Play(game, "Putrid Raptor", "{4}{B}{B}");
        var it = Spend(game, "Putrid Raptor", "{3}", FaceDown);
        var bear = Put(game, Creature("Bear"), P0, Zone.Hand);
        Assert.Null(Turning(game, it, "{4}{B}{B}"));
        var zombie = Put(game, Creature("Zombie", type: "Zombie"), P0, Zone.Hand);
        TurnUp(game, it);
        Assert.Equal(("4/4", "Hand,Graveyard"), (PT(game, it), Zones(game, bear, zombie)));
    }

    [Fact]
    public void Sheltering_Ancient_strengthens_an_opponents_creature_each_upkeep()
    {
        var game = Start(new Do("Mine|Foe"));
        var it = Play(game, "Sheltering Ancient", "{1}{G}");
        Assert.True(Has(game, it, "Trample"));
        var (mine, foe) = (Mine(game), Foe(game));
        Next(game, P1, Step.Upkeep);
        Assert.Equal(0, Counters(game, it, "age"));
        Next(game, P0, Step.Upkeep);
        Assert.Equal((1, 1, 0), (Counters(game, it, "age"), Counters(game, foe), Counters(game, mine)));
        Next(game, P0, Step.Upkeep);
        Assert.Equal((2, 3, 0, Zone.Battlefield), (Counters(game, it, "age"), Counters(game, foe), Counters(game, mine), In(game, it)));
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Sheltering_Ancient_is_sacrificed_when_nobody_is_strengthened(bool foe, bool pays)
    {
        var game = Start(new Do(yes: pays));
        var it = Put(game, "Sheltering Ancient");
        Mine(game);
        var theirs = foe ? Foe(game) : it;
        Next(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Graveyard, 0), (In(game, it), Counters(game, theirs)));
    }

    [Fact]
    public void Aboroth_shrinks_each_upkeep_by_as_much_as_it_is_old()
    {
        var game = Start();
        var it = Play(game, "Aboroth", "{4}{G}{G}");
        Assert.Equal("9/9", PT(game, it));
        foreach (var size in new[] { "8/8", "6/6", "3/3" })
        {
            Next(game, P0, Step.Upkeep);
            Assert.Equal(size, PT(game, it));
        }
        Next(game, P0, Step.Upkeep);
        Assert.Equal(Zone.Graveyard, In(game, it));
        var unpaid = Start(new Do(yes: false));
        it = Put(unpaid, "Aboroth");
        Next(unpaid, P0, Step.Upkeep);
        Assert.Equal((Zone.Graveyard, 0), (In(unpaid, it), Counters(unpaid, it, "-1/-1")));
    }

    [Fact]
    public void Sigil_of_Distinction_is_equipped_for_its_own_counters()
    {
        var game = Start(new Do("Foe|Mine|Other"));
        var (mine, other) = (Mine(game), Mine(game, name: "Other"));
        Foe(game);
        var it = Spend(game, "Sigil of Distinction", "{2}");
        Assert.Equal(2, Counters(game, it, "charge"));
        OnlyAsASorcery(game, it, "");
        Pay(game, it);
        Assert.Equal((1, mine, "3/3", "2/2"), (Counters(game, it, "charge"), game.State.Object(it).AttachedTo, PT(game, mine), PT(game, other)));
        Count(game, it, "charge", 2);
        Assert.Equal("5/5", PT(game, mine));
        Count(game, it, "charge", -3);
        Assert.False(Offered(game, it, "{4}"));
    }

    [Fact]
    public void Shredders_Armor_is_equipped_for_another_permanent_once_a_turn()
    {
        var game = Start(new Do("Foe|Mine|Forest|Shredder's Armor|Fodder|Second|Other"));
        var (mine, forest) = (Mine(game), Lands(game, "Forest")[0]);
        Foe(game);
        var it = Play(game, "Shredder's Armor", "{1}{B}");
        Assert.Equal("4/3", PT(game, mine));
        Dies(game, mine);
        Assert.False(Offered(game, it, "{4}"));
        var (other, fodder, second) = (Mine(game, name: "Other"), Put(game, Relic(name: "Fodder"), P0), Put(game, Relic(name: "Second"), P0));
        OnlyAsASorcery(game, it, "");
        Pay(game, it);
        Assert.Equal(("4/3", "Battlefield,Battlefield,Graveyard,Battlefield"), (PT(game, other), Zones(game, it, forest, fodder, second)));
        Assert.False(Offered(game, it));
        Next(game, P0);
        Assert.True(Offered(game, it));
    }

    [Theory]
    [InlineData("{2}", true)]
    [InlineData("{0}", false)]
    public void Ulamogs_Dreadsire_is_warded_by_a_permanent_that_cost_something(string cost, bool pays)
    {
        var game = Start(null, new Do("Ulamog's Dreadsire|Plains|Fodder"));
        var it = Play(game, "Ulamog's Dreadsire", "{10}");
        Assert.True(Has(game, it, "Vigilance"));
        var (land, fodder) = (Put(game, "Plains", P1), Put(game, Relic(cost, "Fodder"), P1));
        Pay(game, it, "{T}");
        Assert.Equal("10/10 Colorless Creature Eldrazi", Made(game));
        Aimed(game, "Murder", "{1}{B}{B}", "{4}");
        Assert.Equal(pays ? "Graveyard,Battlefield,Graveyard" : "Battlefield,Battlefield,Battlefield", Zones(game, it, land, fodder));
    }

    [Theory]
    [InlineData("White", true)]
    [InlineData("Green", false)]
    [InlineData("Tapped", false)]
    [InlineData("Theirs", false)]
    public void Battle_Screech_is_cast_again_for_three_white_creatures(string third, bool offered)
    {
        var game = Start();
        var it = Play(game, "Battle Screech", "{2}{W}{W}");
        Assert.Equal(("1/1 White Creature Bird; 1/1 White Creature Bird", true), (Made(game), Tokens(game).TrueForAll(x => Has(game, x.Id, "Flying"))));
        var bear = Put(game, Creature("Third", cost: third == "Green" ? "{G}" : "{W}"), third == "Theirs" ? P1 : P0);
        if (third == "Tapped")
            game.Emit(new Tapped(bear));
        Assert.Equal(offered, Way(game, it, "", Flashback) is not null);
        if (!offered)
            return;
        Spend(game, it, "", Flashback);
        Assert.Equal((4, 2, true, Zone.Exile), (Tokens(game).Count, Tokens(game).Count(x => x.Tapped), Tapped(game, bear), In(game, it)));
    }

    [Theory]
    [InlineData(true, 1, 17, Zone.Hand)]
    [InlineData(false, 1, 20, Zone.Graveyard)]
    [InlineData(true, 0, 20, Zone.Graveyard)]
    public void Flowstone_Flood_is_bought_back_with_life_and_a_card(bool wants, int cards, int life, Zone after)
    {
        var game = Start(new Do("Forest|Plains", yes: wants));
        var land = Put(game, "Plains", P1);
        ObjectId[] held = [.. Enumerable.Range(0, cards).Select(_ => Put(game, Bear, P0, Zone.Hand))];
        var it = Spend(game, "Flowstone Flood", "{3}{R}");
        Assert.Equal((Zone.Graveyard, life, after), (In(game, land), Life(game), In(game, it)));
        Assert.All(held, x => Assert.Equal(wants ? Zone.Graveyard : Zone.Hand, In(game, x)));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Firecat_Blitz_makes_X_cats_and_again_for_X_Mountains(int x)
    {
        var game = Start(new Do("Forest|Mountain", number: x));
        var it = Spend(game, "Firecat Blitz", $"{{{x}}}{{R}}{{R}}");
        Assert.Equal(x, Tokens(game).Count);
        Assert.All(Tokens(game), t => Assert.Equal(("1/1 Red Creature Cat Elemental", true), (Looks(game, t.Id), Has(game, t.Id, "Haste"))));
        Begin(game, Step.End);
        Assert.Empty(Tokens(game));
        Next(game, P0);
        var lands = Lands(game, "Forest", "Mountain", "Mountain", "Mountain");
        Spend(game, it, "{R}{R}", Flashback);
        Assert.Equal((x, x, Zone.Battlefield, Zone.Exile), (Tokens(game).Count, lands.Count(l => In(game, l) == Zone.Graveyard), In(game, lands[0]), In(game, it)));
    }

    [Theory]
    [InlineData("{3}{R}", true, "Graveyard,Battlefield,Battlefield")]
    [InlineData("{5}{R}{R}", true, "Graveyard,Graveyard,Graveyard")]
    [InlineData("{5}{R}{R}", false, "Graveyard,Battlefield,Battlefield")]
    public void Dwarven_Landslide_kicked_destroys_another_land(string mana, bool land, string zones)
    {
        var game = Start(new Do("One|Two|Forest"));
        var lands = new[] { "One", "Two" }.Select(x => Put(game, Named("Plains") with { Name = x }, P1)).ToArray();
        var mine = land ? Lands(game, "Forest")[0] : Foe(game);
        var it = Hold(game, "Dwarven Landslide");
        Pool(game, mana);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == it), P0);
        Settle(game);
        Assert.Equal((zones, zones.EndsWith("Graveyard") || mana == "{3}{R}" ? 0 : 3), (Zones(game, lands[0], lands[1], mine), game.P0().Pool.Total));
    }

    [Theory]
    [InlineData(Zone.Hand, 3, true)]
    [InlineData(Zone.Graveyard, 3, true)]
    [InlineData(Zone.Hand, 2, false)]
    [InlineData(Zone.Graveyard, 2, false)]
    public void Detectives_Phoenix_is_bestowed_for_evidence_also_from_the_graveyard(Zone from, int dead, bool offered)
    {
        var game = Start(new Do("Mine"));
        var (mine, evidence) = (Mine(game), Bury(game, dead));
        var it = Put(game, "Detective's Phoenix", P0, from);
        Assert.Equal(from == Zone.Hand, Way(game, it, "{2}{R}") is not null);
        Assert.Null(Way(game, it, "{G}", Bestow));
        Assert.Equal(offered, Way(game, it, "{R}", Bestow) is not null);
        if (!offered)
            return;
        Spend(game, it, "{R}", Bestow);
        Assert.Equal((mine, "4/4", true, true), (game.State.Object(it).AttachedTo, PT(game, mine), Has(game, mine, "Flying"), Has(game, mine, "Haste")));
        Assert.All(evidence, x => Assert.Equal(Zone.Exile, In(game, x)));
        Dies(game, mine);
        Assert.Equal(("2/2 Red Creature Enchantment Phoenix", Zone.Battlefield), (Looks(game, it), In(game, it)));
    }

    [Fact]
    public void Detectives_Phoenix_flies_as_a_creature_at_once()
    {
        var game = Start();
        var it = Play(game, "Detective's Phoenix", "{2}{R}");
        Assert.Equal(("2/2", true, true), (PT(game, it), Has(game, it, "Flying"), Has(game, it, "Haste")));
    }

    [Theory]
    [InlineData("{2}{G}", 1, true, 1)]
    [InlineData("{4}{B}", 0, true, 0)]
    [InlineData("{3}{B}", 0, false, 0)]
    [InlineData("{1}{G}", 1, false, 0)]
    public void Titania_costs_a_card_or_two_more(string mana, int cards, bool offered, int discarded)
    {
        var game = Start();
        for (var i = 0; i < cards; i++)
            Put(game, Bear, P0, Zone.Hand);
        var it = Hold(game, "Titania, Rugged Rumbler");
        Assert.Equal(offered, Way(game, it, mana) is not null);
        if (!offered)
            return;
        Spend(game, it, mana);
        Assert.Equal(("5/5", discarded), (PT(game, it), Buried(game)));
    }

    [Theory]
    [InlineData("{2}", 0, Zone.Graveyard, 0)]
    [InlineData("{1}", 1, Zone.Graveyard, 0)]
    [InlineData("{1}", 0, Zone.Battlefield, 0)]
    public void Titania_is_warded_by_a_card_or_two_mana(string mana, int cards, Zone after, int left)
    {
        var game = Start(null, new Do("Titania, Rugged Rumbler"));
        var it = Put(game, "Titania, Rugged Rumbler");
        for (var i = 0; i < cards; i++)
            Put(game, Bear, P1, Zone.Hand);
        Aimed(game, "Murder", "{1}{B}{B}", mana);
        Assert.Equal((after, left, mana == "{2}" ? 0 : 1), (In(game, it), Hand(game, P1), game.State.Player(P1).Pool.Total));
    }

    [Theory]
    [InlineData("{4}", 0, Zone.Graveyard)]
    [InlineData("{2}", 2, Zone.Graveyard)]
    [InlineData("{1}", 2, Zone.Battlefield)]
    public void The_Unagi_is_warded_by_waterbending(string mana, int helpers, Zone after)
    {
        var game = Start(null, new Do("The Unagi of Kyoshi Island"));
        var it = Play(game, "The Unagi of Kyoshi Island", "{3}{U}{U}");
        ObjectId[] helping = [.. new[] { Creature("Helper"), Relic() }.Take(helpers).Select(x => Put(game, x, P1))];
        Aimed(game, "Murder", "{1}{B}{B}", mana);
        Assert.Equal(after, In(game, it));
        Assert.All(helping, x => Assert.Equal(after == Zone.Graveyard, Tapped(game, x)));
    }

    [Fact]
    public void The_Unagi_draws_two_at_an_opponents_second_card_of_the_turn()
    {
        var game = Start(new Do("P0"), new Do("P1"));
        Next(game, P1);
        Play(game, "The Unagi of Kyoshi Island", "{3}{U}{U}");
        void Draw(PlayerId who) => Cast(game, "Reach Through Mists", who);
        Draw(P1);
        Assert.Equal(0, Hand(game));
        Draw(P1);
        Assert.Equal(2, Hand(game));
        Draw(P1);
        Assert.Equal(2, Hand(game));
        Next(game, P0);
        Draw(P0);
        Draw(P0);
        Assert.Equal(4, Hand(game));
        Cast(game, "Inspiration", P1);
        Assert.Equal(6, Hand(game));
    }

    // ---- Threshold, grandeur ----

    [Fact]
    public void Battlefield_Scrounger_grows_for_three_cards_once_a_turn()
    {
        var game = Start();
        var it = Play(game, "Battlefield Scrounger", "{3}{G}{G}");
        Bury(game, 6);
        Assert.False(Offered(game, it));
        Bury(game, 1);
        var library = Library(game);
        Pay(game, it);
        Assert.Equal(("6/6", 4, library + 3), (PT(game, it), Buried(game), Library(game)));
        Assert.All(game.State.Player(P0).Library.TakeLast(3), x => Assert.StartsWith("Dead", game.State.Object(x).Card.Name));
        Bury(game, 5);
        Assert.False(Offered(game, it));
        Next(game, P1);
        Assert.Equal(("3/3", true), (PT(game, it), Offered(game, it)));
    }

    [Fact]
    public void Skoa_burns_on_entering_and_again_for_another_Skoa_and_two_Mountains()
    {
        var game = Start(new Do("P1|Forest|Mountain"));
        var it = Play(game, "Skoa, Embermage", "{4}{R}{R}");
        Assert.Equal(16, Life(game, P1));
        var lands = Lands(game, "Mountain", "Forest");
        var other = Hold(game, "Skoa, Embermage");
        Assert.False(Offered(game, it));
        var second = Lands(game, "Mountain")[0];
        Pay(game, it, "", "discard another");
        Assert.Equal(("20:12", "Graveyard,Battlefield,Graveyard,Graveyard"), (Lives(game), Zones(game, [.. lands, second, other])));
        Hold(game, "Shock");
        Lands(game, "Mountain", "Mountain");
        Assert.False(Offered(game, it));
    }

    [Fact]
    public void Tarox_Bladewing_doubles_for_another_Tarox()
    {
        var game = Start();
        var it = Play(game, "Tarox Bladewing", "{2}{R}{R}{R}");
        Assert.True(Has(game, it, "Flying") && Has(game, it, "Haste"));
        Hold(game, "Korlash, Heir to Blackblade");
        Assert.False(Offered(game, it));
        Hold(game, "Tarox Bladewing");
        Hold(game, "Tarox Bladewing");
        Pay(game, it, "", "discard another", settle: false);
        Count(game, it, "+1/+1", 1);
        Assert.Equal("10/9", PT(game, it));
        Pay(game, it, "", "discard another");
        Assert.Equal(("20/19", "Korlash, Heir to Blackblade"), (PT(game, it), InHand(game)));
        Next(game, P1);
        Assert.Equal("5/4", PT(game, it));
    }

    [Fact]
    public void Korlash_counts_Swamps_regenerates_and_fetches_two_for_another_Korlash()
    {
        var game = Start(new Do("Forest|Swamp|Bayou"));
        Lands(game, "Swamp", "Swamp", "Forest");
        Put(game, "Swamp", P1);
        var it = Play(game, "Korlash, Heir to Blackblade", "{2}{B}{B}");
        Assert.Equal("2/2", PT(game, it));
        Pay(game, it, "{1}{B}", "regenerate");
        Hit(game, it, it, 2);
        Assert.Equal((Zone.Battlefield, true), (In(game, it), Tapped(game, it)));
        var tops = new[] { "Forest", "Bayou", "Swamp", "Swamp" }.Select(x => Top(game, x)).ToArray();
        Assert.False(Offered(game, it, "", "discard another"));
        Hold(game, "Korlash, Heir to Blackblade");
        Pay(game, it, "", "discard another");
        var found = tops.Where(x => In(game, x) == Zone.Battlefield).ToList();
        Assert.Equal((2, "4/4", Zone.Library, true), (found.Count, PT(game, it), In(game, tops[0]), found.TrueForAll(x => Tapped(game, x))));
    }

    [Fact]
    public void Oriss_prevents_all_damage_to_a_creature_this_turn()
    {
        var game = Start(new Do("Mine"));
        var (mine, other, foe) = (Mine(game), Mine(game, name: "Other", toughness: 9), Foe(game));
        var it = Play(game, "Oriss, Samite Guardian", "{1}{W}{W}");
        Pay(game, it, "{T}");
        Hit(game, foe, mine, 5);
        Hit(game, foe, mine, 5);
        Hit(game, foe, other, 5);
        Hit(game, foe, P0, 1);
        Assert.Equal((Zone.Battlefield, 0, 5, 19), (In(game, mine), Damage(game, mine), Damage(game, other), Life(game)));
        Next(game, P1);
        Hit(game, foe, mine, 5);
        Assert.Equal(Zone.Graveyard, In(game, mine));
    }

    [Fact]
    public void Oriss_silences_a_player_for_another_Oriss()
    {
        var game = Start(new Do("P1"), new Do("P0"));
        var it = Put(game, "Oriss, Samite Guardian");
        var (foe, bolt, mine) = (Foe(game), Hold(game, "Shock", P1), Hold(game, "Shock"));
        Hold(game, "Tarox Bladewing");
        Next(game, P1);
        Assert.False(Offered(game, it, "", "discard another"));
        Hold(game, "Oriss, Samite Guardian");
        Assert.True(CanCast(game, bolt, P1));
        Pay(game, it, "", "discard another");
        var late = Foe(game, name: "Late");
        Assert.Equal((false, true), (CanCast(game, bolt, P1), CanCast(game, mine)));
        Fight(game, [foe, late]);
        Assert.Equal(20, Life(game));
        Next(game, P1);
        Fight(game, [foe]);
        Assert.Equal((true, 18), (CanCast(game, bolt, P1), Life(game)));
    }

    // ---- Channel and bloodrush ----

    [Fact]
    public void Colossal_Skyturtle_returns_a_card_or_a_creature()
    {
        var game = Start(new Do("Colossal Skyturtle|Shock|Mine|Foe"));
        var alone = Hold(game, "Colossal Skyturtle");
        Assert.False(Offered(game, alone, "{2}{G}"));
        Put(game, "Shock", P0, Zone.Graveyard);
        Put(game, "Shock", P1, Zone.Graveyard);
        Leaves(game, alone, Zone.Exile);
        Channel(game, "Colossal Skyturtle", "{2}{G}", "from your graveyard");
        Assert.Equal(("Shock", 1), (InHand(game), Buried(game)));
        var foe = Foe(game);
        Channel(game, "Colossal Skyturtle", "{1}{U}", "to its owner's hand");
        Assert.Equal((Zone.Hand, 1), (In(game, foe), Hand(game, P1)));
    }

    [Theory]
    [InlineData("{1}", Zone.Battlefield)]
    [InlineData("{2}", Zone.Graveyard)]
    public void Colossal_Skyturtle_is_warded_for_two(string mana, Zone after)
    {
        var game = Start(null, new Do("Colossal Skyturtle"));
        var it = Play(game, "Colossal Skyturtle", "{4}{G}{G}{U}");
        Assert.Equal(("6/5", true), (PT(game, it), Has(game, it, "Flying")));
        Aimed(game, "Murder", "{1}{B}{B}", mana);
        Assert.Equal(after, In(game, it));
    }

    [Fact]
    public void Shinen_of_Fears_Chill_keeps_a_creature_from_blocking()
    {
        var game = Start(new Do("Foe"));
        var (mine, foe, other) = (Mine(game), Foe(game), Foe(game, name: "Other"));
        Channel(game, "Shinen of Fear's Chill", "{1}{B}");
        Fight(game, [mine], (foe, mine));
        Assert.Equal((18, 0), (Life(game, P1), Damage(game, foe)));
        Combat(game, Step.Main2, []);
        game.Emit(new Untapped(mine));
        Fight(game, [mine], (other, mine));
        Assert.Equal((18, Zone.Graveyard), (Life(game, P1), In(game, other)));
        Begin(game, Step.Main2);
        var it = Play(game, "Shinen of Fear's Chill", "{4}{B}");
        Next(game, P1);
        Fight(game, [foe], (it, foe));
        Assert.Equal(18, Life(game));
    }

    [Fact]
    public void Careful_Cultivation_lets_a_creature_reach_and_tap_for_mana()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        Play(game, "Careful Cultivation", "{2}{G}");
        Assert.Equal(("3/5", true, "G"), (PT(game, mine), Has(game, mine, "Reach"), TapsFor(game, mine)));
        var spell = Put(game, Plain("Spell", "{G}{G}", "Sorcery"), P0, Zone.Hand);
        Spend(game, spell, "");
        Assert.True(Tapped(game, mine));
        var token = Channel(game, "Careful Cultivation", "{1}{G}");
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal(("1/1 Green Creature Human Monk", "G"), (Made(game), TapsFor(game, Tokens(game)[0].Id)));
        Assert.Equal(Zone.Graveyard, In(game, token));
    }

    [Theory]
    [InlineData("Careful Cultivation", "{2}{G}")]
    [InlineData("Born to Drive", "{2}{W}")]
    [InlineData("Favor of Jukai", "{3}{G}")]
    public void Careful_Cultivation_Born_to_Drive_and_Favor_of_Jukai_do_nothing_for_a_mere_artifact(string name, string mana)
    {
        var game = Start(new Do("Irontread Crusher"));
        var it = Put(game, "Irontread Crusher");
        Put(game, Creature("Crew", 3, 3), P0);
        Play(game, name, mana);
        Assert.Equal((false, "", "6/6"), (Has(game, it, "Reach"), TapsFor(game, it), $"{game.State.Object(it).Card.Power}/{game.State.Object(it).Card.Toughness}"));
        Pay(game, it, "", "crew");
        Assert.Equal(name switch { "Careful Cultivation" => "7/9", "Born to Drive" => "8/8", _ => "9/9" }, PT(game, it));
    }

    [Fact]
    public void Born_to_Drive_counts_creatures_and_Vehicles_and_brings_Pilots()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        Foe(game);
        Put(game, Relic(), P0);
        Play(game, "Born to Drive", "{2}{W}");
        Assert.Equal("3/3", PT(game, mine));
        var car = Put(game, "Irontread Crusher");
        Assert.Equal("4/4", PT(game, mine));
        game.Emit(new Tapped(mine));
        Assert.False(Offered(game, car));
        Channel(game, "Born to Drive", "{2}{W}");
        Assert.Equal(("1/1 Colorless Creature Pilot; 1/1 Colorless Creature Pilot", "6/6"), (Made(game), PT(game, mine)));
        game.Emit(new Tapped(Tokens(game)[0].Id));
        Pay(game, car, "", "crew");
        Assert.Equal((true, true), (Now(game, car).IsCreature, Tapped(game, Tokens(game)[1].Id)));
    }

    [Theory]
    [InlineData(5, 2)]
    [InlineData(4, 1)]
    public void Ghost_Lit_Raider_burns_a_creature(int toughness, int uses)
    {
        var game = Start(new Do("P1|Foe"));
        var foe = Foe(game, 2, toughness);
        var it = Play(game, "Ghost-Lit Raider", "{2}{R}");
        Pay(game, it, "{2}{R}{T}");
        Assert.Equal((2, Zone.Battlefield), (Damage(game, foe), In(game, foe)));
        var fresh = Foe(game, 2, toughness, "Fresh");
        Dies(game, foe);
        Channel(game, "Ghost-Lit Raider", "{3}{R}");
        Assert.Equal(uses == 1 ? Zone.Graveyard : Zone.Battlefield, In(game, fresh));
        if (uses == 2)
            Assert.Equal(4, Damage(game, fresh));
    }

    [Theory]
    [InlineData(0, "{2}{W}")]
    [InlineData(1, "{1}{W}")]
    [InlineData(3, "{W}")]
    public void Eiganjo_strikes_an_attacker_or_blocker_cheaper_with_legends(int legends, string mana)
    {
        var game = Start(new Do("Idle|Foe"));
        Assert.Equal("W", TapsFor(game, PlayLand(game, "Eiganjo, Seat of the Empire")));
        game.Emit(new Tapped(game.State.Battlefield.Single(x => x.Card.Name.StartsWith("Eiganjo")).Id));
        for (var i = 0; i < legends; i++)
            Put(game, Legend("Legend" + i), P0);
        Put(game, Legend("Theirs"), P1);
        Mine(game);
        var (mine, foe, idle) = (Mine(game, 1, 9, "Attacker"), Foe(game, 1, 4), Foe(game, name: "Idle"));
        var held = Hold(game, "Eiganjo, Seat of the Empire");
        Assert.False(Offered(game, held, "{4}{W}"));
        Leaves(game, held, Zone.Exile);
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers })
            Combat(game, step, [mine], (foe, mine));
        Channel(game, "Eiganjo, Seat of the Empire", mana);
        Assert.Equal("Graveyard,Battlefield", Zones(game, foe, idle));
    }

    [Fact]
    public void Jiwari_scorches_the_ground()
    {
        var game = Start(new Do("Storm Crow|Foe"));
        var crow = Put(game, "Storm Crow", P1);
        var (foe, mine) = (Foe(game, 2, 6), Mine(game, 2, 9));
        var it = Play(game, "Jiwari, the Earth Aflame", "{3}{R}{R}");
        Pay(game, it, "{3}{R}{T}", x: true);
        Assert.Equal((3, 0), (Damage(game, foe), Damage(game, mine)));
        var card = Hold(game, "Jiwari, the Earth Aflame");
        Assert.False(Offered(game, card, "{4}{R}{R}"));
        Pay(game, card, "{2}{R}{R}{R}", "discard this card", x: true);
        Assert.Equal((5, 2, 2, Zone.Battlefield, Zone.Graveyard, "20:20"), (Damage(game, foe), Damage(game, mine), Damage(game, it), In(game, crow), In(game, card), Lives(game)));
    }

    [Fact]
    public void Bamboo_Grove_Archer_shoots_down_a_flier()
    {
        var game = Start(new Do("Foe|Storm Crow"));
        var foe = Foe(game);
        var it = Play(game, "Bamboo Grove Archer", "{1}{G}");
        Assert.True(Has(game, it, "Defender") && Has(game, it, "Reach"));
        Assert.False(Offered(game, Hold(game, "Bamboo Grove Archer"), "{4}{G}"));
        var crow = Put(game, "Storm Crow", P1);
        Channel(game, "Bamboo Grove Archer", "{4}{G}");
        Assert.Equal("Battlefield,Graveyard", Zones(game, foe, crow));
    }

    [Fact]
    public void Ghost_Lit_Stalker_makes_a_player_discard()
    {
        var game = Start(new Do("P1"));
        for (var i = 0; i < 7; i++)
            Put(game, Bear, P1, Zone.Hand);
        var it = Play(game, "Ghost-Lit Stalker", "{B}");
        OnlyAsASorcery(game, it, "{4}{B}");
        Pay(game, it, "{4}{B}{T}");
        Assert.Equal(5, Hand(game, P1));
        var card = Hold(game, "Ghost-Lit Stalker");
        OnlyAsASorcery(game, card, "{5}{B}{B}");
        Leaves(game, card, Zone.Exile);
        Channel(game, "Ghost-Lit Stalker", "{5}{B}{B}");
        Assert.Equal(1, Hand(game, P1));
    }

    [Fact]
    public void Reinforced_Ronin_goes_home_at_your_end_step()
    {
        var game = Start();
        var it = Play(game, "Reinforced Ronin", "{R}");
        Assert.True(Has(game, it, "Haste"));
        Begin(game, Step.End, P1);
        Assert.Equal(Zone.Battlefield, In(game, it));
        game.Emit(new ControlChanged(it, P1));
        Begin(game, Step.End, P1);
        Assert.Contains(it, game.State.Player(P0).Hand);
        Leaves(game, it, Zone.Exile);
        Channel(game, "Reinforced Ronin", "{1}{R}");
        Assert.Equal(1, Hand(game));
    }

    [Fact]
    public void Ghost_Lit_Redeemer_gains_life()
    {
        var game = Start();
        var it = Play(game, "Ghost-Lit Redeemer", "{W}");
        Pay(game, it, "{W}{T}");
        Assert.Equal("22:20", Lives(game));
        Channel(game, "Ghost-Lit Redeemer", "{1}{W}");
        Assert.Equal("26:20", Lives(game));
    }

    [Fact]
    public void Rubblehulk_is_as_big_as_your_lands_and_lends_its_size()
    {
        var game = Start(new Do("Home|Mine"));
        Lands(game, "Forest", "Mountain", "Forest");
        Put(game, "Plains", P1);
        var it = Play(game, "Rubblehulk", "{4}{R}{G}");
        Assert.Equal("3/3", PT(game, it));
        var (mine, home) = (Mine(game), Mine(game, name: "Home"));
        var card = Hold(game, "Rubblehulk");
        Assert.False(Offered(game, card, "{1}{R}{G}"));
        Attack(game, mine);
        Pay(game, card, "{1}{R}{G}", "discard this card", settle: false);
        Lands(game, "Forest");
        Settle(game);
        Lands(game, "Forest");
        Assert.Equal(("6/6", "2/2", Zone.Graveyard), (PT(game, mine), PT(game, home), In(game, card)));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Shinen_of_Lifes_Roar_lures_all_blockers(bool channeled)
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game, 2, 9);
        var it = channeled ? mine : Play(game, "Shinen of Life's Roar", "{1}{G}");
        if (channeled)
            Channel(game, "Shinen of Life's Roar", "{2}{G}{G}");
        var (foe, other, tapped) = (Foe(game), Foe(game), Foe(game));
        game.Emit(new Tapped(tapped));
        var second = Mine(game, name: "Second");
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers })
            Combat(game, step, [it, channeled ? second : mine]);
        Assert.Equal((true, true, false), (game.State.Object(foe).Blocks(it), game.State.Object(other).Blocks(it), game.State.Object(tapped).Blocks(it)));
        if (!channeled)
            return;
        game.Emit(new CombatEnded());
        Next(game, P0);
        game.Emit(new Untapped(mine));
        Fight(game, [mine]);
        Assert.Equal(18, Life(game, P1));
    }

    [Fact]
    public void Shinen_of_Flights_Wings_gives_flying_for_a_turn()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        Assert.True(Has(game, Play(game, "Shinen of Flight's Wings", "{4}{U}"), "Flying"));
        Channel(game, "Shinen of Flight's Wings", "{U}");
        Assert.True(Has(game, mine, "Flying"));
        Next(game, P1);
        Assert.False(Has(game, mine, "Flying"));
    }

    [Fact]
    public void Ghost_Lit_Nourisher_feeds_a_creature()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var it = Play(game, "Ghost-Lit Nourisher", "{2}{G}");
        Pay(game, it, "{2}{G}{T}");
        Assert.Equal("4/4", PT(game, mine));
        Channel(game, "Ghost-Lit Nourisher", "{3}{G}");
        Assert.Equal("8/8", PT(game, mine));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Fact]
    public void Jukai_Preserver_strengthens_creatures()
    {
        var game = Start(new Do("Foe|Mine|Other"));
        var (mine, other, third, foe) = (Mine(game), Mine(game, name: "Other"), Mine(game, name: "Third"), Foe(game));
        Play(game, "Jukai Preserver", "{3}{G}");
        Assert.Equal("1,0,0,0", string.Join(",", new[] { mine, other, third, foe }.Select(x => Counters(game, x))));
        Channel(game, "Jukai Preserver", "{2}{G}");
        Assert.Equal("2,1,0,0", string.Join(",", new[] { mine, other, third, foe }.Select(x => Counters(game, x))));
    }

    [Fact]
    public void Greater_Tanuki_fetches_a_basic_land()
    {
        var game = Start(new Do("Ancient Tomb|Mountain"));
        Assert.True(Has(game, Play(game, "Greater Tanuki", "{4}{G}{G}"), "Trample"));
        var (basic, tomb) = (Top(game, "Mountain"), Top(game, "Ancient Tomb"));
        Channel(game, "Greater Tanuki", "{2}{G}");
        Assert.Equal(("Battlefield,Library", true), (Zones(game, basic, tomb), Tapped(game, basic)));
    }

    [Theory]
    [InlineData(0, "{3}{B}")]
    [InlineData(2, "{1}{B}")]
    public void Takenuma_mills_three_and_returns_a_creature_or_planeswalker(int legends, string mana)
    {
        var game = Start(new Do("Shock|Milled|Walker|Older"));
        Assert.Equal("B", TapsFor(game, PlayLand(game, "Takenuma, Abandoned Mire")));
        game.Emit(new Tapped(game.State.Battlefield.Single().Id));
        for (var i = 0; i < legends; i++)
            Put(game, Legend("Legend" + i), P0);
        Put(game, Creature("Older"), P0, Zone.Graveyard);
        Top(game, Creature("Milled"));
        Top(game, Plain("Walker", "{3}", "Planeswalker"));
        Top(game, "Shock");
        Channel(game, "Takenuma, Abandoned Mire", mana);
        Assert.Equal(("Milled", 4), (InHand(game), Buried(game)));
        Leaves(game, game.State.Player(P0).Hand[0], Zone.Exile);
        Leaves(game, game.State.Player(P0).Graveyard.Single(x => game.State.Object(x).Card.Name == "Older"), Zone.Exile);
        Channel(game, "Takenuma, Abandoned Mire", mana);
        Assert.Equal("Walker", InHand(game));
    }

    [Theory]
    [InlineData(0, "{3}{R}")]
    [InlineData(1, "{2}{R}")]
    public void Sokenzan_makes_two_hasty_Spirits(int legends, string mana)
    {
        var game = Start();
        Assert.Equal("R", TapsFor(game, PlayLand(game, "Sokenzan, Crucible of Defiance")));
        game.Emit(new Tapped(game.State.Battlefield.Single().Id));
        for (var i = 0; i < legends; i++)
            Put(game, Legend("Legend" + i), P0);
        var mine = Mine(game);
        Channel(game, "Sokenzan, Crucible of Defiance", mana);
        Assert.Equal(("1/1 Colorless Creature Spirit; 1/1 Colorless Creature Spirit", true, false), (Made(game), Tokens(game).TrueForAll(x => Has(game, x.Id, "Haste")), Has(game, mine, "Haste")));
        Next(game, P0);
        Assert.False(Has(game, Tokens(game)[0].Id, "Haste"));
    }

    [Fact]
    public void Touch_the_Spirit_Realm_exiles_until_it_leaves_or_the_next_end_step()
    {
        var game = Start(new Do("Plains|Relic|Foe"));
        var (foe, relic) = (Foe(game), Put(game, Relic(), P1));
        Put(game, "Plains", P1);
        var it = Play(game, "Touch the Spirit Realm", "{2}{W}");
        Assert.Equal("Battlefield,Exile", Zones(game, foe, relic));
        game.Emit(new ControlChanged(foe, P0));
        Channel(game, "Touch the Spirit Realm", "{1}{W}");
        Assert.Equal("Exile,Exile", Zones(game, foe, relic));
        Begin(game, Step.End);
        Assert.Equal(("Battlefield,Exile", P1), (Zones(game, foe, relic), game.State.Object(foe).Controller));
        Dies(game, it);
        Assert.Equal(Zone.Battlefield, In(game, relic));
    }

    [Fact]
    public void Action_News_Crew_strengthens_your_creatures_and_draws()
    {
        var game = Start();
        var it = Play(game, "Action News Crew", "{1}{W}");
        var (mine, foe) = (Mine(game), Foe(game));
        Channel(game, "Action News Crew", "{6}");
        Assert.Equal((1, 1, 0, 1, true), (Counters(game, it), Counters(game, mine), Counters(game, foe), Hand(game), Has(game, it, "Vigilance")));
    }

    [Fact]
    public void Sunblade_Samurai_finds_a_basic_Plains_and_gains_life()
    {
        var game = Start(new Do("Tundra|Forest|Plains"));
        Assert.True(Has(game, Play(game, "Sunblade Samurai", "{4}{W}"), "Vigilance"));
        Top(game, "Plains");
        Top(game, "Tundra");
        Channel(game, "Sunblade Samurai", "{2}");
        Assert.Equal(("Plains", "22:20"), (InHand(game), Lives(game)));
    }

    [Fact]
    public void Favor_of_Jukai_strengthens_as_an_Aura_or_for_a_turn()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var it = Play(game, "Favor of Jukai", "{3}{G}");
        Assert.Equal(("5/5", true), (PT(game, mine), Has(game, mine, "Reach")));
        Dies(game, it);
        Channel(game, "Favor of Jukai", "{1}{G}");
        Assert.Equal(("5/5", true), (PT(game, mine), Has(game, mine, "Reach")));
        Next(game, P1);
        Assert.Equal(("2/2", false), (PT(game, mine), Has(game, mine, "Reach")));
    }

    [Theory]
    [InlineData(false, "{1}", true)]
    [InlineData(false, "{2}", false)]
    [InlineData(true, "{3}", true)]
    [InlineData(true, "{4}", false)]
    public void Ghost_Lit_Warder_counters_a_spell_unless_it_is_paid_for(bool channeled, string mana, bool countered)
    {
        var game = Start(new Do("Test Bear"));
        var it = channeled ? default : Play(game, "Ghost-Lit Warder", "{1}{U}");
        Next(game, P1);
        var bear = Cast(game, Bear, P1, settle: false);
        Pool(game, "", P1);
        if (channeled)
        {
            var card = Hold(game, "Ghost-Lit Warder");
            Pay(game, card, "{3}{U}", "discard this card", settle: false);
            Assert.Equal(Zone.Graveyard, In(game, card));
        }
        else
            Pay(game, it, "{3}{U}{T}", settle: false);
        Pool(game, mana, P1);
        Settle(game);
        Assert.Equal((countered ? Zone.Graveyard : Zone.Battlefield, countered ? int.Parse(mana[1..2]) : 0), (In(game, bear), game.State.Player(P1).Pool.Total));
    }

    /// <summary>Has a creature come under its owner's control this turn.</summary>
    static void Sicken(Game game, ObjectId id)
    {
        game.MoveToZone(id, Zone.Exile);
        game.MoveToZone(id, Zone.Battlefield);
        Settle(game);
    }

    // ---- Forecast ----

    /// <summary>Uses a card's forecast in the upkeep of its owner, having seen that it's offered then alone, and once; the card stays in the hand.</summary>
    static ObjectId Forecast(Game game, string name, string mana, Action between = null)
    {
        const string text = "from your hand";
        var card = Hold(game, name);
        Assert.False(Offered(game, card, mana, text));
        Next(game, P1, Step.Upkeep);
        Assert.False(Offered(game, card, mana, text));
        Next(game, P0, Step.Upkeep);
        between?.Invoke();
        Pay(game, card, mana, text);
        Assert.Equal(Zone.Hand, In(game, card));
        Assert.False(Offered(game, card, mana, text));
        return card;
    }

    [Fact]
    public void Sky_Hussar_untaps_your_creatures()
    {
        var game = Start();
        var (mine, foe, land) = (Mine(game), Foe(game), Lands(game, "Forest")[0]);
        game.Emit(new Tapped(mine));
        game.Emit(new Tapped(foe));
        var it = Play(game, "Sky Hussar", "{3}{W}{U}");
        Assert.Equal((false, true, true, true), (Tapped(game, mine), Tapped(game, foe), Tapped(game, land), Has(game, it, "Flying")));
    }

    [Fact]
    public void Sky_Hussar_forecasts_with_two_white_or_blue_creatures()
    {
        var game = Start(new Do("Green|White|Blue"));
        var (green, white) = (Mine(game, name: "Green"), Mine(game, name: "White", cost: "{W}"));
        Foe(game, cost: "{U}");
        var held = Hold(game, "Sky Hussar");
        Begin(game, Step.Upkeep);
        Assert.False(Offered(game, held));
        Leaves(game, held, Zone.Exile);
        Begin(game, Step.Main1);
        var blue = Put(game, Creature("Blue", cost: "{U}"), P0);
        Forecast(game, "Sky Hussar", "", () => Sicken(game, blue));
        Assert.Equal((false, true, true, 2), (Tapped(game, green), Tapped(game, white), Tapped(game, blue), Hand(game)));
    }

    [Theory]
    [InlineData("{1}{G}", true)]
    [InlineData("{G}{W}", false)]
    [InlineData("{3}", false)]
    public void Govern_the_Guildless_takes_a_creature_of_one_color(string cost, bool taken)
    {
        var game = Start(new Do("Foe|Spare"));
        var foe = Foe(game, cost: cost);
        Foe(game, name: "Spare", cost: "{U}");
        Play(game, "Govern the Guildless", "{5}{U}");
        Next(game, P1);
        Assert.Equal(taken ? P0 : P1, game.State.Object(foe).Controller);
    }

    [Fact]
    public void Govern_the_Guildless_forecasts_a_color()
    {
        var game = Start(new Do("Foe", says: "red"));
        var foe = Foe(game, cost: "{G}{W}");
        Forecast(game, "Govern the Guildless", "{1}{U}");
        Assert.Equal("2/2 Red Creature Bear", Looks(game, foe));
        Next(game, P1);
        Assert.Equal("2/2 White Green Creature Bear", Looks(game, foe));
    }

    [Fact]
    public void Govern_the_Guildless_forecasts_several_colors()
    {
        var game = Start(new Modes("Foe", "white", "black"));
        var foe = Foe(game);
        Forecast(game, "Govern the Guildless", "{1}{U}");
        Assert.Equal("2/2 White Black Creature Bear", Looks(game, foe));
    }

    [Fact]
    public void Proclamation_of_Rebirth_returns_small_creatures()
    {
        var game = Start(new Do("Big|Relic|Theirs|One|Two|Three|Four"));
        ObjectId[] dead = [.. new[] { "One", "Two", "Three", "Four" }.Select(x => Put(game, Creature(x, cost: "{G}"), P0, Zone.Graveyard)), Put(game, Creature("Big"), P0, Zone.Graveyard), Put(game, Relic(), P0, Zone.Graveyard), Put(game, Creature("Theirs", cost: "{G}"), P1, Zone.Graveyard)];
        Play(game, "Proclamation of Rebirth", "{2}{W}");
        Assert.Equal("One,Three,Two", Named(game, dead.Where(x => In(game, x) == Zone.Battlefield)));
        Forecast(game, "Proclamation of Rebirth", "{5}{W}");
        Assert.Equal("Four,One,Three,Two", Named(game, dead.Where(x => In(game, x) == Zone.Battlefield)));
    }

    [Fact]
    public void Skyscribing_has_each_player_draw()
    {
        var game = Start();
        Spend(game, "Skyscribing", "{3}{U}{U}");
        Assert.Equal("3:3", Hands(game));
        Forecast(game, "Skyscribing", "{2}{U}");
        Assert.Equal("5:4", Hands(game));
    }

    [Fact]
    public void Spirit_en_Dal_lends_shadow()
    {
        var game = Start(new Do("Mine"));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Spirit en-Dal", "{2}{W}");
        Forecast(game, "Spirit en-Dal", "{1}{W}");
        Fight(game, [mine, it], (foe, mine));
        Assert.Equal((16, 0), (Life(game, P1), Damage(game, foe)));
        Next(game, P1);
        Assert.False(Has(game, mine, "Shadow"));
        game.Emit(new Untapped(it));
        Fight(game, [foe], (it, foe));
        Assert.Equal(18, Life(game));
        Next(game, P0);
        game.Emit(new Untapped(foe));
        Fight(game, [it], (foe, it));
        Assert.Equal(14, Life(game, P1));
    }

    [Fact]
    public void Steeling_Stance_strengthens_all_or_one()
    {
        var game = Start(new Do("Mine"));
        var (mine, other, foe) = (Mine(game), Mine(game, name: "Other"), Foe(game));
        Play(game, "Steeling Stance", "{1}{W}{W}");
        Assert.Equal(("3/3", "3/3", "2/2"), (PT(game, mine), PT(game, other), PT(game, foe)));
        Forecast(game, "Steeling Stance", "{W}");
        Assert.Equal(("3/3", "2/2"), (PT(game, mine), PT(game, other)));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Fact]
    public void Plumes_of_Peace_keeps_a_creature_tapped()
    {
        var game = Start(new Do("Foe"));
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        Forecast(game, "Plumes of Peace", "{W}{U}");
        Assert.Equal((true, false), (Tapped(game, foe), Tapped(game, other)));
        game.Emit(new Tapped(other));
        Begin(game, Step.Main1);
        Play(game, "Plumes of Peace", "{1}{W}{U}");
        Untaps(game, P1);
        Untaps(game, P0);
        Untaps(game, P1);
        Assert.Equal((true, false), (Tapped(game, foe), Tapped(game, other)));
    }

    [Fact]
    public void Piercing_Rays_taps_a_creature_and_exiles_a_tapped_one()
    {
        var game = Start(new Do("Tapped|Foe"));
        var (foe, tapped) = (Foe(game), Foe(game, name: "Tapped"));
        game.Emit(new Tapped(tapped));
        Forecast(game, "Piercing Rays", "{2}{W}");
        Assert.True(Tapped(game, foe));
        game.Emit(new Untapped(tapped));
        Begin(game, Step.Main1);
        Play(game, "Piercing Rays", "{1}{W}");
        Assert.Equal("Exile,Battlefield", Zones(game, foe, tapped));
    }

    // ---- Max speed ----

    /// <summary>Whether an ability is offered at speed three, and then at speed four, which stays.</summary>
    static string AtSpeed(Game game, ObjectId source, string mana, string text = "")
    {
        Speed(game, 3);
        var before = Offered(game, source, mana, text);
        Speed(game, 4);
        return $"{before},{Offered(game, source, mana, text)}";
    }

    [Fact]
    public void Avishkar_Raceway_starts_your_engines_and_cycles_cards_at_max_speed()
    {
        var game = Start();
        Assert.Equal(0, game.P0().Speed);
        var it = PlayLand(game, "Avishkar Raceway");
        Assert.Equal((1, "C"), (game.P0().Speed, TapsFor(game, it)));
        Hit(game, it, P1, 1);
        Hit(game, it, P1, 1);
        Assert.Equal(2, game.P0().Speed);
        Speed(game, 4);
        Assert.False(Offered(game, it, "{3}"));
        var card = Put(game, Bear, P0, Zone.Hand);
        Assert.Equal("False,True", AtSpeed(game, it, "{3}"));
        Pay(game, it, "{3}{T}");
        Assert.Equal((Zone.Graveyard, 1), (In(game, card), Hand(game)));
    }

    [Fact]
    public void Glitch_Ghost_Surveyor_haunts_the_graveyard_for_a_card()
    {
        var game = Start();
        var it = Play(game, "Glitch Ghost Surveyor", "{2}{U}");
        Assert.Equal((1, true), (game.P0().Speed, Has(game, it, "Flying")));
        Assert.Equal("False,False", AtSpeed(game, it, "{3}"));
        Dies(game, it);
        Assert.Equal("False,True", AtSpeed(game, it, "{3}"));
        Pay(game, it, "{3}");
        Assert.Equal((Zone.Exile, 1), (In(game, it), Hand(game)));
    }

    [Theory]
    [InlineData("Fodder")]
    [InlineData("Irontread Crusher")]
    public void Gas_Guzzler_drains_another_creature_or_Vehicle(string gives)
    {
        var game = Start(new Do($"Gas Guzzler|Relic|{gives}"));
        var it = Play(game, "Gas Guzzler", "{B}");
        Assert.Equal((true, 1), (Tapped(game, it), game.P0().Speed));
        var relic = Put(game, Relic(), P0);
        Assert.Equal("False,False", AtSpeed(game, it, "{B}"));
        var fodder = Put(game, gives == "Fodder" ? Creature(gives) : Named(gives), P0);
        Assert.Equal("False,True", AtSpeed(game, it, "{B}"));
        Pay(game, it, "{B}");
        Assert.Equal(("Battlefield,Battlefield,Graveyard", 1), (Zones(game, it, relic, fodder), Hand(game)));
    }

    [Fact]
    public void Hour_of_Victory_tutors_at_max_speed()
    {
        var game = Start(new Do("Shock"));
        var it = Play(game, "Hour of Victory", "{2}{B}");
        Assert.Equal(("2/2 Black Creature Zombie", 1), (Made(game), game.P0().Speed));
        Top(game, "Shock");
        Top(game, Bear);
        Assert.Equal("False,True", AtSpeed(game, it, "{1}{B}"));
        OnlyAsASorcery(game, it, "{1}{B}");
        Pay(game, it, "{1}{B}");
        Assert.Equal(("Shock", Zone.Graveyard), (InHand(game), In(game, it)));
    }

    [Theory]
    [InlineData("Shock", "20:16", 0)]
    [InlineData("Bear", "20:20", 1)]
    public void Slick_Imitator_copies_a_spell_of_yours_at_max_speed(string spell, string lives, int tokens)
    {
        var game = Start(new Do("P1|Test Bear"));
        var it = Play(game, "Slick Imitator", "{1}{U}");
        Assert.Equal(1, game.P0().Speed);
        Speed(game, 4);
        Assert.False(Offered(game, it, "{1}"));
        Cast(game, spell == "Bear" ? Bear : Named(spell), settle: false);
        Assert.Equal("False,True", AtSpeed(game, it, "{1}"));
        Pay(game, it, "{1}");
        Settle(game);
        Assert.Equal((lives, tokens, tokens * 2, Zone.Graveyard), (Lives(game), Tokens(game).Count, On(game, "Test Bear"), In(game, it)));
    }

    [Fact]
    public void Slick_Imitator_copies_no_spell_of_theirs()
    {
        var game = Start();
        var it = Put(game, "Slick Imitator");
        Cast(game, "Shock", P1, settle: false);
        Assert.Equal("False,False", AtSpeed(game, it, "{1}"));
    }

    [Fact]
    public void Starting_Column_makes_mana_or_cards()
    {
        var game = Start(new Do("Shock"));
        var it = Play(game, "Starting Column", "{3}");
        Assert.Equal((1, "BGRUW"), (game.P0().Speed, TapsFor(game, it)));
        var held = Hold(game, "Shock");
        Assert.Equal("False,True", AtSpeed(game, it, "", "draw"));
        Pay(game, it, "{T}", "draw");
        Assert.Equal((2, Zone.Graveyard, Zone.Graveyard), (Hand(game), In(game, it), In(game, held)));
    }

    [Theory]
    [InlineData(true, 1, 2)]
    [InlineData(false, 1, 1)]
    [InlineData(true, 0, 0)]
    public void Kickoff_Celebrations_trades_a_card_for_two(bool discards, int cards, int after)
    {
        var game = Start(new Do(yes: discards));
        for (var i = 0; i < cards; i++)
            Put(game, Bear, P0, Zone.Hand);
        Play(game, "Kickoff Celebrations", "{1}{R}");
        Assert.Equal((after, 1, discards ? cards : 0), (Hand(game), game.P0().Speed, Buried(game)));
    }

    [Fact]
    public void Kickoff_Celebrations_hastens_your_creatures_and_Vehicles_at_max_speed()
    {
        var game = Start();
        var (mine, car, relic, foe) = (Mine(game), Put(game, "Irontread Crusher"), Put(game, Relic(), P0), Foe(game));
        var it = Play(game, "Kickoff Celebrations", "{1}{R}");
        Assert.Equal("False,True", AtSpeed(game, it, ""));
        Pay(game, it);
        Assert.Equal((true, true, false, false, Zone.Graveyard), (Has(game, mine, "Haste"), Has(game, car, "Haste"), Has(game, relic, "Haste"), Has(game, foe, "Haste"), In(game, it)));
        Next(game, P1);
        Assert.False(Has(game, mine, "Haste"));
    }

    // ---- Exhaust ----

    [Theory]
    [InlineData("Winter, Cursed Rider", true, Zone.Graveyard, 18)]
    [InlineData("Winter, Cursed Rider", false, Zone.Battlefield, 20)]
    [InlineData("Robot", true, Zone.Graveyard, 18)]
    [InlineData("Robot", false, Zone.Battlefield, 20)]
    [InlineData("Mine", false, Zone.Graveyard, 20)]
    public void Winter_wards_himself_and_your_artifacts_with_life(string aim, bool pays, Zone after, int life)
    {
        var game = Start(null, new Do(aim, yes: pays));
        Put(game, "Winter, Cursed Rider");
        Put(game, Thing("Robot", "{2}", "Artifact", "Creature"), P0);
        Mine(game);
        Cast(game, "Murder", P1);
        Assert.Equal((after == Zone.Battlefield ? 1 : 0, life), (On(game, aim), Life(game, P1)));
    }

    [Fact]
    public void Winter_withers_other_nonartifact_creatures_once()
    {
        var game = Start(new Do(number: 2));
        var it = Play(game, "Winter, Cursed Rider", "{U}{B}");
        var (mine, foe, robot) = (Mine(game, 4, 4), Foe(game), Put(game, Thing("Robot", "{2}", "Artifact", "Creature"), P0));
        ObjectId[] dead = [.. Enumerable.Range(0, 3).Select(_ => Put(game, Relic(), P0, Zone.Graveyard))];
        Pay(game, it, "{2}{U}{B}{T}");
        Assert.Equal(("2/2", Zone.Graveyard, "2/2", "3/2", 2), (PT(game, mine), In(game, foe), PT(game, robot), PT(game, it), dead.Count(x => In(game, x) == Zone.Exile)));
        game.Emit(new Untapped(it));
        Assert.False(Offered(game, it, "{2}{U}{B}"));
        Next(game, P0);
        Assert.Equal(("4/4", false), (PT(game, mine), Offered(game, it, "{2}{U}{B}")));
        Leaves(game, it, Zone.Hand);
        Leaves(game, it, Zone.Battlefield);
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.True(Offered(game, it, "{2}{U}{B}"));
    }

    [Theory]
    [InlineData(1, 5)]
    [InlineData(7, 7)]
    public void Peema_Trailblazer_saves_energy_for_cards(int other, int drawn)
    {
        var game = Start();
        var it = Play(game, "Peema Trailblazer", "{2}{G}");
        Assert.True(Has(game, it, "Trample"));
        Mine(game, other, 1);
        Foe(game, 9, 9);
        Fight(game, [it]);
        Assert.Equal((3, false), (game.P0().Energy, Offered(game, it)));
        Hit(game, it, P1, 4);
        Assert.Equal(7, game.P0().Energy);
        Hit(game, it, P1, 1, combat: false);
        Pay(game, it);
        Assert.Equal((1, "5/5", drawn), (game.P0().Energy, PT(game, it), Hand(game)));
        Hit(game, it, P1, 6);
        Assert.False(Offered(game, it));
    }

    [Fact]
    public void Spire_Mechcycle_wakes_for_another_Vehicle()
    {
        var game = Start(new Do("Spire Mechcycle|Relic|Bear|Irontread Crusher"));
        Put(game, Relic(), P0);
        var it = Play(game, "Spire Mechcycle", "{4}{R}");
        Assert.True(Has(game, it, "Haste"));
        Assert.False(Offered(game, it, "", "exhaust") || Offered(game, it, "", "tap another"));
        var car = Put(game, "Irontread Crusher");
        Put(game, Creature("Horse") with { Subtypes = ["Mount"] }, P0);
        Put(game, "Irontread Crusher", P1);
        Pay(game, it, "", "tap another");
        Assert.Equal((true, "7/6", 2, true), (Now(game, it).IsCreature, PT(game, it), Counters(game, it), Tapped(game, car)));
        game.Emit(new Untapped(car));
        Assert.False(Offered(game, it, "", "tap another"));
        Next(game, P0);
        Assert.Equal((false, 2), (Now(game, it).IsCreature && !Now(game, it).Types.Contains("Artifact"), Counters(game, it)));
        var crew = Mine(game, 2, 2, "Bear");
        Assert.True(Offered(game, it, "", "crew"));
        Assert.False(Tapped(game, crew));
    }

    [Fact]
    public void Loot_exhausts_each_of_three_abilities_once()
    {
        var game = Start(new Do("P1", says: "blue"));
        var it = Play(game, "Loot, the Pathfinder", "{2}{G}{U}{R}");
        Assert.True(Has(game, it, "DoubleStrike") && Has(game, it, "Vigilance") && Has(game, it, "Haste"));
        void Fresh() => game.Emit(new Untapped(it));
        Pay(game, it, "{U}{T}", "draw three");
        Assert.Equal(3, Hand(game));
        Fresh();
        Pay(game, it, "{R}{T}", "damage");
        Assert.Equal(17, Life(game, P1));
        Fresh();
        Assert.Equal((false, false), (Offered(game, it, "{U}", "draw three"), Offered(game, it, "{R}", "damage")));
        Pool(game, "{G}");
        game.Take(Abilities(game, it).Single(x => x.Text.Contains("add three", StringComparison.OrdinalIgnoreCase)), P0);
        Settle(game);
        Assert.Equal((3, 3), (game.P0().Pool.Total, game.P0().Pool.Colored.GetValueOrDefault(Color.Blue)));
        Fresh();
        Assert.False(Offered(game, it, "{G}"));
    }

    [Fact]
    public void Riverchurn_Monument_mills_two_and_then_as_many_as_lie_there()
    {
        var game = Start(new Do("P0|P1"));
        var it = Play(game, "Riverchurn Monument", "{1}{U}");
        Bury(game, 1);
        Pay(game, it, "{1}{T}", "two");
        Assert.Equal((3, 2), (Buried(game), Buried(game, P1)));
        game.Emit(new Untapped(it));
        Pay(game, it, "{2}{U}{U}{T}", "number of cards");
        Assert.Equal((6, 4), (Buried(game), Buried(game, P1)));
        game.Emit(new Untapped(it));
        Assert.Equal((false, true), (Offered(game, it, "{2}{U}{U}", "number of cards"), Offered(game, it, "{1}", "two")));
    }

    [Fact]
    public void Riverchurn_Monument_may_mill_one_player_alone()
    {
        var game = Start(new Do("P1"));
        var it = Put(game, "Riverchurn Monument");
        Pay(game, it, "{1}{T}", "two");
        Assert.Equal((0, 2), (Buried(game), Buried(game, P1)));
        game.Emit(new Untapped(it));
        Bury(game, 1);
        Pay(game, it, "{2}{U}{U}{T}", "number of cards");
        Assert.Equal((1, 4), (Buried(game), Buried(game, P1)));
    }

    [Fact]
    public void Mindspring_Merfolk_draws_X_and_strengthens_Merfolk_once()
    {
        var game = Start();
        var it = Play(game, "Mindspring Merfolk", "{U}");
        var (friend, mine, foe) = (Mine(game, name: "Friend", type: "Merfolk"), Mine(game), Foe(game, type: "Merfolk"));
        Pay(game, it, "{3}{U}{U}{T}", x: true);
        Assert.Equal((3, 1, 1, 0, 0), (Hand(game), Counters(game, it), Counters(game, friend), Counters(game, mine), Counters(game, foe)));
        game.Emit(new Untapped(it));
        Assert.False(Offered(game, it, "{3}{U}{U}"));
    }

    [Theory]
    [InlineData("Relic,Forest,Shock,Mine", "Forest,Mine,Relic")]
    [InlineData("Shock", "")]
    public void Redshift_unloads_the_permanent_cards_of_the_hand_once(string hand, string put)
    {
        var game = Start();
        var it = Play(game, "Redshift, Rocketeer Chief", "{R}{G}");
        Assert.True(Has(game, it, "Vigilance"));
        ObjectId[] cards = [.. hand.Split(',').Select(x => Put(game, x switch { "Relic" => Relic(), "Mine" => Creature("Mine"), _ => Named(x) }, P0, Zone.Hand))];
        game.Emit(new Tapped(it));
        Pay(game, it, "{10}{R}{G}");
        Assert.Equal(put, Named(game, cards.Where(x => In(game, x) == Zone.Battlefield)));
        Assert.False(Offered(game, it, "{12}{R}{G}"));
    }

    [Fact]
    public void Redshift_taps_for_mana_that_only_abilities_may_use()
    {
        var game = Start();
        var it = Put(game, "Redshift, Rocketeer Chief");
        Count(game, it, "+1/+1", 2);
        var card = Put(game, Relic(), P0, Zone.Hand);
        Assert.False(Castable(game, card, ""));
        var decoy = Put(game, "Riverchurn Monument");
        Assert.True(Offered(game, decoy, "", "number of cards"));
        game.Emit(new Tapped(it));
        Assert.False(Offered(game, decoy, "", "number of cards"));
        game.Emit(new Untapped(it));
        Count(game, it, "+1/+1", -2);
        Assert.False(Offered(game, decoy, "", "number of cards"));
    }

    // ---- Seven cards in the graveyard, three poison counters, and other conditions ----

    static string AtThreshold(Game game, ObjectId source, string mana, string text = "")
    {
        Bury(game, 6);
        Bury(game, 9, P1);
        var before = Offered(game, source, mana, text);
        Bury(game, 1);
        return $"{before},{Offered(game, source, mana, text)}";
    }

    [Fact]
    public void Cabal_Inquisitor_exiles_two_cards_for_a_discard()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Cabal Inquisitor", "{1}{B}");
        Put(game, Bear, P1, Zone.Hand);
        Put(game, Bear, P1, Zone.Hand);
        Assert.Equal("False,True", AtThreshold(game, it, "{1}{B}"));
        OnlyAsASorcery(game, it, "{1}{B}");
        Pay(game, it, "{1}{B}{T}");
        Assert.Equal((5, 2, 1), (Buried(game), game.P0().Exile.Count, Hand(game, P1)));
    }

    [Theory]
    [InlineData("Forest")]
    [InlineData("Fodder")]
    [InlineData("Ragamuffyn")]
    public void Ragamuffyn_eats_a_creature_or_land_with_an_empty_hand(string gives)
    {
        var game = Start(new Do($"Relic|{gives}"));
        var it = Play(game, "Ragamuffyn", "{2}{B}");
        var ids = new Dictionary<string, ObjectId> { ["Forest"] = Lands(game, "Forest")[0], ["Fodder"] = Mine(game, name: "Fodder"), ["Ragamuffyn"] = it };
        Put(game, Relic(), P0);
        var held = Hold(game, "Shock");
        Assert.False(Offered(game, it));
        Leaves(game, held, Zone.Exile);
        Pay(game, it, "{T}");
        Assert.Equal((gives, 1), (Named(game, ids.Values.Where(x => In(game, x) == Zone.Graveyard)), Hand(game)));
    }

    [Fact]
    public void Chittering_Skitterling_eats_once_a_turn_while_an_opponent_is_corrupted()
    {
        var game = Start(new Do("Forest|Relic|Fodder"));
        var it = Play(game, "Chittering Skitterling", "{2}{B}");
        Lands(game, "Forest");
        var (relic, fodder) = (Put(game, Relic(), P0), Mine(game, name: "Fodder"));
        game.Emit(new PoisonChanged(P0, 3));
        game.Emit(new PoisonChanged(P1, 2));
        Assert.False(Offered(game, it));
        game.Emit(new PoisonChanged(P1, 1));
        Pay(game, it);
        Assert.Equal(("Graveyard,Battlefield", 1, false), (Zones(game, relic, fodder), Hand(game), Offered(game, it)));
        Next(game, P1);
        Pay(game, it);
        Assert.Equal((Zone.Graveyard, 2), (In(game, fodder), Hand(game)));
    }

    [Theory]
    [InlineData("Nomad Stadium", "W")]
    [InlineData("Cabal Pit", "B")]
    public void Nomad_Stadium_and_Cabal_Pit_hurt_you_for_mana(string name, string color)
    {
        var game = Start();
        var it = PlayLand(game, name);
        Assert.Equal(color, TapsFor(game, it));
        Pool(game, "");
        var spell = Put(game, Plain("Spell", $"{{{color}}}", "Sorcery"), P0, Zone.Hand);
        Spend(game, spell, "");
        Assert.Equal(("19:20", true), (Lives(game), Tapped(game, it)));
    }

    [Fact]
    public void Nomad_Stadium_gives_life_at_threshold()
    {
        var game = Start();
        var it = PlayLand(game, "Nomad Stadium");
        Assert.Equal("False,True", AtThreshold(game, it, "{W}", "sacrifice"));
        Pay(game, it, "{W}{T}", "sacrifice");
        Assert.Equal(("24:20", Zone.Graveyard), (Lives(game), In(game, it)));
    }

    [Fact]
    public void Cabal_Pit_shrinks_a_creature_at_threshold()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 3, 3);
        var it = PlayLand(game, "Cabal Pit");
        Assert.Equal("False,True", AtThreshold(game, it, "{B}", "sacrifice"));
        Pay(game, it, "{B}{T}", "sacrifice");
        Assert.Equal(("1/1", Zone.Graveyard), (PT(game, foe), In(game, it)));
        Next(game, P1);
        Assert.Equal("3/3", PT(game, foe));
    }

    [Fact]
    public void Cabal_Torturer_hurts_more_at_threshold()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 5, 5);
        var it = Play(game, "Cabal Torturer", "{1}{B}{B}");
        Pay(game, it, "{B}{T}");
        Assert.Equal("4/4", PT(game, foe));
        game.Emit(new Untapped(it));
        Assert.Equal("False,True", AtThreshold(game, it, "{3}{B}{B}", "-2/-2"));
        Pay(game, it, "{3}{B}{B}{T}", "-2/-2");
        Assert.Equal("2/2", PT(game, foe));
        Next(game, P1);
        Assert.Equal("5/5", PT(game, foe));
    }

    [Fact]
    public void Nomad_Decoy_taps_two_at_threshold()
    {
        var game = Start(new Do("One|Two"));
        var (one, two, three) = (Foe(game, name: "One"), Foe(game, name: "Two"), Foe(game, name: "Three"));
        var it = Play(game, "Nomad Decoy", "{2}{W}");
        Pay(game, it, "{W}{T}", "tap target");
        Assert.Equal((true, false), (Tapped(game, one), Tapped(game, two)));
        game.Emit(new Untapped(one));
        game.Emit(new Untapped(it));
        Assert.Equal("False,True", AtThreshold(game, it, "{W}{W}", "two"));
        Pay(game, it, "{W}{W}{T}", "two");
        Assert.Equal((true, true, false), (Tapped(game, one), Tapped(game, two), Tapped(game, three)));
    }

    [Fact]
    public void Sinew_Dancer_taps_cheaper_while_an_opponent_is_corrupted()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        var it = Play(game, "Sinew Dancer", "{W}");
        Pay(game, it, "{3}{W}{T}");
        Assert.True(Tapped(game, foe));
        game.Emit(new Untapped(foe));
        game.Emit(new Untapped(it));
        game.Emit(new PoisonChanged(P0, 3));
        game.Emit(new PoisonChanged(P1, 2));
        Assert.False(Offered(game, it, "{W}"));
        game.Emit(new PoisonChanged(P1, 1));
        Pay(game, it, "{W}{T}");
        Assert.True(Tapped(game, foe));
    }

    [Fact]
    public void Crop_Sigil_mills_and_returns_a_creature_and_a_land_at_delirium()
    {
        var game = Start(new Do("Shock|Mine|Forest"));
        var it = Play(game, "Crop Sigil", "{G}");
        var top = Top(game, "Forest");
        Next(game, P1, Step.Upkeep);
        Assert.Equal(0, Buried(game));
        Next(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Graveyard, 1), (In(game, top), Buried(game)));
        ObjectId[] dead = [Put(game, Creature("Mine"), P0, Zone.Graveyard), Put(game, "Shock", P0, Zone.Graveyard)];
        Put(game, Relic(), P1, Zone.Graveyard);
        Assert.False(Offered(game, it, "{2}{G}"));
        Put(game, "Divination", P0, Zone.Graveyard);
        Pay(game, it, "{2}{G}");
        Assert.Equal(("Hand,Graveyard", "Forest,Mine", Zone.Graveyard), (Zones(game, dead), InHand(game), In(game, it)));
    }

    [Fact]
    public void Crop_Sigil_need_not_mill()
    {
        var game = Start(new Do(yes: false));
        Put(game, "Crop Sigil");
        Begin(game, Step.Upkeep);
        Assert.Equal(0, Buried(game));
    }

    [Fact]
    public void Candletrap_binds_a_creature_and_exiles_it_with_a_coven()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 3, 3);
        var it = Play(game, "Candletrap", "{W}");
        Assert.True(Has(game, foe, "Defender"));
        var mine = Mine(game, 1, 2, "One");
        Fight(game, [mine], (foe, mine));
        Assert.Equal((0, 1), (Damage(game, mine), Damage(game, foe)));
        Hit(game, foe, P0, 1, combat: false);
        Assert.Equal(19, Life(game));
        Mine(game, 2, 2, "Two");
        Mine(game, 2, 2, "Also");
        Assert.False(Offered(game, it, "{2}{W}"));
        Mine(game, 4, 2, "Four");
        Pay(game, it, "{2}{W}");
        Assert.Equal((Zone.Exile, Zone.Graveyard), (In(game, foe), In(game, it)));
    }

    [Fact]
    public void Power_Armor_counts_basic_land_types()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var it = Play(game, "Power Armor", "{4}");
        Lands(game, "Forest", "Bayou", "Ancient Tomb", "Forest");
        Put(game, "Plains", P1);
        Pay(game, it, "{3}{T}");
        Assert.Equal("4/4", PT(game, mine));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Theory]
    [InlineData(5, true)]
    [InlineData(4, false)]
    public void Glade_Watcher_attacks_beside_eight_power(int power, bool attacks)
    {
        var game = Start();
        var it = Play(game, "Glade Watcher", "{1}{G}");
        Assert.True(Has(game, it, "Defender"));
        Foe(game, 9, 9);
        Mine(game, power, 1);
        Assert.Equal(attacks, Offered(game, it, "{G}"));
        Fight(game, [it]);
        Assert.Equal(20, Life(game, P1));
        if (!attacks)
            return;
        Combat(game, Step.Main2, []);
        Pay(game, it, "{G}");
        Fight(game, [it]);
        Assert.Equal((17, true), (Life(game, P1), Has(game, it, "Defender")));
        Next(game, P0);
        game.Emit(new Untapped(it));
        Fight(game, [it]);
        Assert.Equal(17, Life(game, P1));
    }

    [Fact]
    public void Repeating_Barrage_returns_after_an_attack()
    {
        var game = Start(new Do("P1"));
        var mine = Mine(game);
        var it = Play(game, "Repeating Barrage", "{1}{R}{R}");
        Assert.Equal((17, false), (Life(game, P1), Offered(game, it, "{3}{R}{R}")));
        Fight(game, [mine]);
        Dies(game, mine);
        Combat(game, Step.Main2, []);
        Pay(game, it, "{3}{R}{R}");
        Assert.Equal((Zone.Hand, 15), (In(game, it), Life(game, P1)));
        Dies(game, it);
        Next(game, P0);
        Assert.False(Offered(game, it, "{3}{R}{R}"));
    }

    // ---- Cohort ----

    static readonly string[] _cohorts = ["Drana's Chosen", "Zada's Commando", "Ondu War Cleric", "Zulaport Chainmage", "Stoneforge Acolyte", "Akoum Flameseeker", "Malakir Soothsayer", "Spawnbinder Mage"];

    public static TheoryData<string> Cohorts => [.. _cohorts];

    [Theory]
    [MemberData(nameof(Cohorts))]
    public void Cohort_is_paid_by_itself_and_another_untapped_ally_of_yours(string name)
    {
        var game = Start(new Do("P1"));
        var it = Put(game, name);
        Mine(game);
        Foe(game, type: "Ally");
        Assert.False(Offered(game, it));
        var ally = Mine(game, name: "Ally", type: "Ally");
        game.Emit(new Tapped(ally));
        Assert.False(Offered(game, it));
        game.Emit(new Untapped(ally));
        Sicken(game, ally);
        Pay(game, it, "{T}");
        Assert.True(Tapped(game, ally));
    }

    static Game Cohort(string name, string mana, string wants, out ObjectId it, Action<Game> before = null, bool yes = true)
    {
        var game = Start(new Do(wants + "|Ally", yes: yes));
        it = Play(game, name, mana);
        Mine(game, name: "Ally", type: "Ally");
        before?.Invoke(game);
        Pay(game, it, "{T}");
        return game;
    }

    [Fact]
    public void Dranas_Chosen_makes_a_tapped_Zombie()
    {
        var game = Cohort("Drana's Chosen", "{3}{B}", "", out _);
        Assert.Equal(("2/2 Black Creature Zombie", true), (Made(game), Tokens(game)[0].Tapped));
    }

    [Theory]
    [InlineData("P1", "20:19", 5)]
    [InlineData("Walker", "20:20", 4)]
    public void Zadas_Commando_shoots_an_opponent_or_planeswalker(string aim, string lives, int loyalty)
    {
        ObjectId walker = default;
        var game = Cohort("Zada's Commando", "{1}{R}", "P0|Foe|" + aim, out var it, x =>
        {
            Foe(x);
            walker = Put(x, Plain("Walker", "{3}", "Planeswalker") with { Loyalty = 5 }, P1);
        });
        Assert.Equal((lives, loyalty, true), (Lives(game), Counters(game, walker, "loyalty"), Has(game, it, "FirstStrike")));
    }

    [Fact]
    public void Ondu_War_Cleric_gains_life() => Assert.Equal("22:20", Lives(Cohort("Ondu War Cleric", "{1}{W}", "", out _)));

    [Fact]
    public void Zulaport_Chainmage_takes_life() => Assert.Equal("20:18", Lives(Cohort("Zulaport Chainmage", "{3}{B}", "P0|P1", out _)));

    [Theory]
    [InlineData(3, true, "Bonesplitter")]
    [InlineData(4, true, "")]
    [InlineData(3, false, "")]
    public void Stoneforge_Acolyte_finds_an_Equipment_among_four_cards(int above, bool takes, string found)
    {
        var game = Cohort("Stoneforge Acolyte", "{W}", takes ? "Relic|Bonesplitter" : "nothing", out _, x =>
        {
            Top(x, "Bonesplitter");
            for (var i = 0; i < above; i++)
                Top(x, Relic());
        }, takes);
        var library = game.State.Player(P0).Library;
        Assert.Equal((found, above == 4 ? "Bonesplitter" : "Forest"), (InHand(game), game.State.Object(library[0]).Card.Name));
        Assert.Equal(found == "" && above == 3 ? "Bonesplitter,Relic,Relic,Relic" : "Relic,Relic,Relic" + (above == 4 ? ",Relic" : ""), Named(game, library.TakeLast(found == "" ? 4 : 3)));
    }

    [Theory]
    [InlineData(true, 1, 1)]
    [InlineData(false, 0, 0)]
    public void Akoum_Flameseeker_exchanges_a_card(bool holds, int hand, int buried)
    {
        var game = Cohort("Akoum Flameseeker", "{2}{R}", "", out _, x =>
        {
            if (holds) Hold(x, "Shock");
        });
        Assert.Equal((hand, buried, holds ? "Forest" : ""), (Hand(game), Buried(game), InHand(game)));
    }

    [Fact]
    public void Malakir_Soothsayer_draws_for_a_life()
    {
        var game = Cohort("Malakir Soothsayer", "{4}{B}", "", out _);
        Assert.Equal((1, "19:20"), (Hand(game), Lives(game)));
    }

    [Fact]
    public void Spawnbinder_Mage_taps_a_creature()
    {
        ObjectId foe = default;
        var game = Cohort("Spawnbinder Mage", "{3}{W}", "Foe", out _, x => foe = Foe(x));
        Assert.True(Tapped(game, foe));
    }

    // ---- Cards of other parcels with the same faults ----

    [Theory]
    [InlineData("Mountain")]
    [InlineData("Test Bear")]
    public void Klaw_is_indestructible_once_a_card_is_played_from_exile(string card)
    {
        var game = Start();
        var it = Put(game, "Klaw, Master of Sound");
        Put(game, "Prosper, Tome-Bound");
        var top = Top(game, card == "Mountain" ? Named(card) : Bear);
        Begin(game, Step.End);
        Next(game, P0);
        if (card == "Mountain")
            Cast(game, Bear);
        else
            PlayLand(game, "Forest");
        Assert.False(Has(game, it, "Indestructible"));
        Assert.True(CanCast(game, top));
        game.Take(game.LegalActions(P0).First(x => x is CastSpell cast && cast.Card == top || x is PlayLand land && land.Card == top), P0);
        Settle(game);
        Assert.True(Has(game, it, "Indestructible"));
    }

    [Theory]
    [InlineData(2, true, 3)]
    [InlineData(1, true, 2)]
    [InlineData(2, false, 2)]
    public void Waterbending_Lesson_is_paid_for_with_artifacts_and_creatures(int helpers, bool yes, int hand)
    {
        var game = Start(new Do(yes: yes));
        ObjectId[] helping = [.. new[] { Creature("Helper"), Relic() }.Take(helpers).Select(x => Put(game, x, P0))];
        Spend(game, "Waterbending Lesson", "{3}{U}");
        Assert.Equal(hand, Hand(game));
        Assert.All(helping, x => Assert.Equal(hand == 3, Tapped(game, x)));
    }

    [Fact]
    public void Bloodscent_lures_creatures_that_come_later()
    {
        var game = Start(new Do("Mine"));
        var (mine, second) = (Mine(game, 2, 9), Mine(game, name: "Second"));
        Spend(game, "Bloodscent", "{3}{G}");
        var foe = Foe(game);
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers })
            Combat(game, step, [mine, second]);
        Assert.True(game.State.Object(foe).Blocks(mine));
    }

    [Theory]
    [InlineData("Axebane Guardian", 2, "{U}{R}", true)]
    [InlineData("Axebane Guardian", 1, "{U}{R}", false)]
    [InlineData("Wirewood Channeler", 2, "{U}{U}", true)]
    [InlineData("Wirewood Channeler", 2, "{U}{R}", false)]
    [InlineData("Wirewood Channeler", 1, "{U}{U}", false)]
    public void Mana_counted_by_X_pays_for_a_spell(string name, int count, string cost, bool castable)
    {
        var game = Start();
        if (count == 2)
            game.Emit(new Tapped(Put(game, name)));
        Put(game, name);
        var card = Put(game, Cards.Vanilla("Costly", cost, 1, 1), P0, Zone.Hand);
        Assert.Equal(castable, Castable(game, card, ""));
    }
}
