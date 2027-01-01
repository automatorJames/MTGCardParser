namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of abilities paid for with cards exiled from the graveyard, the permanent itself exiled, cards milled, life, energy or counters.</summary>
public sealed class Parcel003Tests : CardPlay
{
    /// <summary>Tapped lands, so that they pay for nothing.</summary>
    static ObjectId[] Lands(Game game, int count, string name = "Island", PlayerId? owner = null)
    {
        var lands = Enumerable.Range(0, count).Select(_ => Put(game, name, owner)).ToArray();
        foreach (var land in lands)
            game.Emit(new Tapped(land));
        return lands;
    }

    static ObjectId Hold(Game game, CardDefinition card = null, PlayerId? who = null) => Put(game, card ?? Junk, who ?? P0, Zone.Hand);

    static ObjectId Foe(Game game, int power = 2, int toughness = 2, string name = "Foe", string cost = "{1}{G}", string type = "Bear") => Put(game, Creature(name, power, toughness, type, cost), P1);

    static ObjectId Mine(Game game, int power = 2, int toughness = 2, string name = "Mine", string cost = "{1}{G}", string type = "Bear") => Put(game, Creature(name, power, toughness, type, cost), P0);

    static ObjectId Bury(Game game, CardDefinition card = null, PlayerId? who = null) => Put(game, card ?? Creature("Dead"), who ?? P0, Zone.Graveyard);

    static ObjectId[] Bury(Game game, int count, PlayerId? who = null) => [.. Enumerable.Range(0, count).Select(_ => Bury(game, null, who))];

    static CardDefinition Junk => Thing("Junk", "{2}", "Enchantment");

    static CardDefinition Trick(string name = "Trick", string type = "Instant") => Thing(name, "{1}", type);

    static void Kill(Game game) => Cast(game, "Murder", P1);

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static PlayerId Whose(Game game, ObjectId id) => game.State.Object(id).Controller;

    static int Buried(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Graveyard.Count;

    static int Pooled(Game game, Color? color = null, PlayerId? of = null) => color is { } c ? game.State.Player(of ?? P0).Pool.Of(c) : game.State.Player(of ?? P0).Pool.Total;

    static int Energy(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Energy;

    static void Charge(Game game, int energy) => game.Emit(new EnergyChanged(P0, energy - Energy(game)));

    static ObjectId Ready(Game game, ObjectId id)
    {
        game.Emit(new Untapped(id));
        return id;
    }

    /// <summary>The next turn, begun with its untap step.</summary>
    static void Turn(Game game, PlayerId player)
    {
        Next(game, player, Step.Cleanup);
        Combat(game, Step.Untap, []);
        Begin(game, Step.Upkeep, player);
        Begin(game, Step.Main1, player);
    }

    /// <summary>The library cut down to its top cards.</summary>
    static void Thin(Game game, int left, PlayerId? of = null)
    {
        foreach (var card in game.State.Player(of ?? P0).Library.Skip(left).ToList())
            game.MoveToZone(card, Zone.Exile);
    }

    static bool Shuffled(Game game, PlayerId whose) => game.Log.OfType<LibraryShuffled>().Any(x => x.Player == whose && x.EffectOf is not null);

    static void Toss(Game game, bool won)
    {
        while (game.Rng.Copy().Next(2) == 0 != won) game.Rng.Next();
    }

    // ---- A card exiled from the graveyard ---------------------------------------------------------------------

    [Fact]
    public void Rotwidow_Pack_drains_for_each_Spider_with_the_new_one()
    {
        var game = Start();
        var it = Play(game, "Rotwidow Pack", "{2}{B}{G}");
        Assert.Equal(("2/4", true), (PT(game, it), Has(game, it, "Reach")));
        Foe(game, type: "Spider");
        Mine(game);
        Bury(game, Junk);
        Bury(game, 1, P1);
        Assert.False(Offered(game, it, "{3}{B}{G}"));
        var dead = Bury(game);
        Pay(game, it, "{3}{B}{G}");
        var token = Assert.Single(Tokens(game)).Id;
        Assert.Equal(("1/2 Green Creature Spider", true, Zone.Exile, 18, 20), (Looks(game, token), Has(game, token, "Reach"), In(game, dead), Life(game, P1), Life(game)));
    }

    [Fact]
    public void Ongoing_Investigation_investigates_once_for_a_combat_and_for_a_dead_creature()
    {
        var game = Start();
        var it = Play(game, "Ongoing Investigation", "{1}{U}");
        Fight(game, [Mine(game), Mine(game)]);
        Assert.Equal((1, 16), (On(game, "Clue"), Life(game, P1)));
        Bury(game, Junk);
        Assert.False(Offered(game, it, "{1}{G}"));
        var dead = Bury(game);
        Pay(game, it, "{1}{G}");
        Assert.Equal((2, 22, Zone.Exile), (On(game, "Clue"), Life(game), In(game, dead)));
        Pay(game, Tokens(game)[0].Id, "{2}");
        Assert.Equal((1, 1), (On(game, "Clue"), Hand(game)));
    }

    [Fact]
    public void Scarblade_Elite_destroys_for_an_Assassin_card()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Scarblade Elite", "{B}{B}");
        var foe = Foe(game);
        Bury(game);
        Assert.False(Offered(game, it, "{T}"));
        var dead = Bury(game, Creature("Dead Assassin", type: "Assassin"));
        Pay(game, it, "{T}");
        Assert.Equal("Graveyard,Exile", Zones(game, foe, dead));
    }

    [Theory]
    [InlineData(true, Zone.Battlefield)]
    [InlineData(false, Zone.Hand)]
    public void Ellie_and_Alan_discover_the_mana_value_of_the_exiled_card(bool cast, Zone where)
    {
        var game = Start(new Do(yes: cast));
        var it = Play(game, "Ellie and Alan, Paleontologists", "{2}{G}{W}{U}");
        Bury(game, Junk);
        Assert.False(Offered(game, it, "{T}"));
        Bury(game, Creature("Dead", cost: "{X}{1}{G}"));
        var found = Top(game, Creature("Found"));
        var dear = Top(game, Creature("Dear", cost: "{2}{G}"));
        var land = Top(game, "Forest");
        OnlyAsASorcery(game, it, "{T}");
        Pay(game, it, "{T}");
        Assert.Equal((where, "Library,Library"), (In(game, found), Zones(game, dear, land)));
        Assert.Equal([dear, land], game.P0().Library.TakeLast(2).OrderByDescending(x => x == dear));
    }

    [Fact]
    public void Everbark_Shaman_fetches_two_Forests_tapped()
    {
        var game = Start(new Do("Taiga|Forest"));
        var it = Play(game, "Everbark Shaman", "{4}{G}");
        var taiga = Top(game, "Taiga");
        var island = Top(game, "Island");
        Bury(game);
        Assert.False(Offered(game, it, "{T}"));
        var dead = Bury(game, Creature("Dead Tree", type: "Treefolk"));
        Pay(game, it, "{T}");
        Assert.Equal(("Battlefield,Library,Exile", true, 1), (Zones(game, taiga, island, dead), Tapped(game, taiga), On(game, "Forest")));
        Assert.True(Tapped(game, game.Find("Forest", Zone.Battlefield).Id));
        Assert.True(Shuffled(game, P0));
    }

    [Fact]
    public void Woodwraith_Strangler_regenerates_once_for_a_creature_card()
    {
        var game = Start(second: new Do("Woodwraith Strangler"));
        var it = Play(game, "Woodwraith Strangler", "{2}{B}{G}");
        Bury(game, Junk);
        Assert.False(Offered(game, it));
        Bury(game);
        Pay(game, it);
        Kill(game);
        Assert.Equal((Zone.Battlefield, true), (In(game, it), Tapped(game, it)));
        Kill(game);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData(true, 3)]
    [InlineData(false, 2)]
    public void Tawnos_copies_up_to_one_artifact_token_and_mills_two(bool copies, int servos)
    {
        var game = Start(new Do(copies ? "Servo" : "nothing", few: !copies));
        var it = Play(game, "Tawnos, Solemn Survivor", "{1}{U}");
        Cast(game, "Servo Exhibition");
        Put(game, Thing("Real", "{1}", "Artifact"), P0);
        Pay(game, it, "{2}{T}");
        Assert.Equal((servos, 3), (On(game, "Servo"), Buried(game)));
        Assert.All(Tokens(game), x => Assert.Equal("1/1 Colorless Artifact Creature Servo", Looks(game, x.Id)));
    }

    [Fact]
    public void Tawnos_makes_an_artifact_token_of_an_exiled_card()
    {
        var game = Start(new Do("Servo|Serra Angel"));
        var it = Put(game, "Tawnos, Solemn Survivor");
        Cast(game, "Servo Exhibition");
        Bury(game, Junk);
        Assert.False(Offered(game, it, "{1}{W}{U}{B}{T}", "exile"));
        var angel = Put(game, "Serra Angel", P0, Zone.Graveyard);
        OnlyAsASorcery(game, it, "{1}{W}{U}{B}{T}", "exile");
        Pay(game, it, "{1}{W}{U}{B}{T}", "exile");
        var token = Assert.Single(Tokens(game)).Id;
        Assert.Equal((Zone.Exile, "4/4 White Artifact Creature Angel", true), (In(game, angel), Looks(game, token), Has(game, token, "Flying")));
        Ready(game, it);
        Bury(game);
        Assert.False(Offered(game, it, "{1}{W}{U}{B}{T}", "exile"));
    }

    [Fact]
    public void Postmortem_Professor_drains_as_it_attacks_but_never_blocks()
    {
        var game = Start();
        var it = Play(game, "Postmortem Professor", "{1}{B}");
        Fight(game, [it]);
        Assert.Equal((17, 21), (Life(game, P1), Life(game)));
        Turn(game, P1);
        Ready(game, it);
        var foe = Foe(game);
        Fight(game, [foe], (it, foe));
        Assert.Equal((19, Zone.Battlefield), (Life(game), In(game, it)));
    }

    [Theory]
    [InlineData("Instant")]
    [InlineData("Sorcery")]
    public void Postmortem_Professor_returns_for_an_instant_or_sorcery_card(string type)
    {
        var game = Start();
        var it = Put(game, "Postmortem Professor");
        var trick = Bury(game, Trick(type: type));
        Assert.False(Offered(game, it, "{1}{B}"));
        Dies(game, it);
        Pay(game, it, "{1}{B}");
        Assert.Equal("Battlefield,Exile", Zones(game, it, trick));
        Dies(game, it);
        Bury(game);
        Assert.False(Offered(game, it, "{1}{B}"));
    }

    [Theory]
    [InlineData("+1/+1", "4/5", false, true)]
    [InlineData("untap", "3/4", false, false)]
    [InlineData("tap target", "3/4", true, true)]
    public void Disciple_of_the_Ring_chooses_one(string mode, string pt, bool foe, bool mine)
    {
        var game = Start(new Do(mode == "untap" ? "Mine" : "Foe", says: mode));
        var it = Play(game, "Disciple of the Ring", "{3}{U}{U}");
        var (theirs, ours) = (Foe(game), Mine(game));
        game.Emit(new Tapped(ours));
        Bury(game);
        Assert.False(Offered(game, it, "{1}"));
        var trick = Bury(game, Trick());
        Pay(game, it, "{1}");
        Assert.Equal((pt, foe, mine, Zone.Exile), (PT(game, it), Tapped(game, theirs), Tapped(game, ours), In(game, trick)));
        Next(game, P1);
        Assert.Equal("3/4", PT(game, it));
    }

    [Theory]
    [InlineData("Instant", 1, Zone.Graveyard)]
    [InlineData("Instant", 2, Zone.Graveyard)]
    [InlineData("Artifact", 1, Zone.Graveyard)]
    [InlineData("Artifact", 2, Zone.Battlefield)]
    public void Disciple_of_the_Ring_counters_a_spell_unless_two_is_paid(string type, int mana, Zone zone)
    {
        var game = Start(new Do("Spell", says: "counter"));
        var it = Put(game, "Disciple of the Ring");
        Bury(game, Trick());
        Next(game, P1);
        var spell = Cast(game, Thing("Spell", "{1}", type), P1, settle: false);
        Pay(game, it, "{1}", settle: false);
        Pool(game, $"{{{mana}}}", P1);
        ResolveTop(game);
        Assert.Equal((mana == 2, mana == 2 ? 0 : 1), (game.State.Stack.Count == 1, Pooled(game, of: P1)));
        Settle(game);
        Assert.Equal(zone, In(game, spell));
    }

    [Fact]
    public void Disciple_of_the_Ring_cant_counter_a_creature_spell()
    {
        var game = Start(new Do("Spell", says: "counter"));
        var it = Put(game, "Disciple of the Ring");
        Bury(game, Trick());
        Next(game, P1);
        var spell = Cast(game, Creature("Spell"), P1, settle: false);
        if (Offered(game, it, "{1}")) Pay(game, it, "{1}");
        Settle(game);
        Assert.Equal(Zone.Battlefield, In(game, spell));
    }

    [Fact]
    public void Tome_Shredder_grows_at_once()
    {
        var game = Start();
        var it = Cast(game, "Tome Shredder");
        Assert.True(game.State.Object(it).EnteredThisTurn && Has(game, it, "Haste"));
        Bury(game);
        Assert.False(Offered(game, it, "{T}"));
        var trick = Bury(game, Trick(type: "Sorcery"));
        Pay(game, it, "{T}");
        Assert.Equal(("3/3", 1, Zone.Exile), (PT(game, it), Counters(game, it), In(game, trick)));
    }

    [Theory]
    [InlineData("exile")]
    [InlineData("crew")]
    public void Earthrumbler_becomes_a_creature_for_the_turn(string how)
    {
        var game = Start();
        var it = Play(game, "Earthrumbler", "{4}{G}");
        Assert.Equal("Green Artifact Vehicle", Looks(game, it));
        Bury(game, Junk);
        Mine(game);
        Assert.False(Offered(game, it, "", how));
        var (dead, crew) = (Bury(game, Thing("Dead Thing", "{1}", "Artifact")), Mine(game, name: "Crew"));
        Pay(game, it, "", how);
        Assert.Equal(("7/6 Green Artifact Creature Vehicle", how == "exile" ? "Exile" : "Graveyard", how == "crew"), (Looks(game, it), Zones(game, dead), Tapped(game, crew)));
        var foe = Foe(game);
        Fight(game, [it], (foe, it));
        Assert.Equal((15, false), (Life(game, P1), Tapped(game, it)));
        Next(game, P1);
        Assert.Equal("Green Artifact Vehicle", Looks(game, it));
    }

    [Fact]
    public void Screams_of_the_Damned_hurt_everyone()
    {
        var game = Start();
        var it = Play(game, "Screams of the Damned", "{3}{B}{B}");
        var (foe, mine) = (Foe(game, 1, 1), Mine(game));
        Assert.False(Offered(game, it, "{1}{B}"));
        var card = Bury(game, Named("Forest"));
        Pay(game, it, "{1}{B}");
        Assert.Equal(("Graveyard,Battlefield,Exile", 1, 19, 19), (Zones(game, foe, mine, card), Damage(game, mine), Life(game), Life(game, P1)));
    }

    [Fact]
    public void Stonerise_Spirit_lifts_a_creature_for_the_turn()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Stonerise Spirit", "{1}{W}");
        var mine = Mine(game);
        Bury(game, 1, P1);
        Assert.False(Offered(game, it, "{4}"));
        var card = Bury(game, Named("Forest"));
        Pay(game, it, "{4}");
        Assert.Equal((true, true, Zone.Exile), (Has(game, it, "Flying"), Has(game, mine, "Flying"), In(game, card)));
        Next(game, P1);
        Assert.Equal((true, false), (Has(game, it, "Flying"), Has(game, mine, "Flying")));
    }

    [Fact]
    public void Molt_Tender_mills_a_card_and_makes_mana_of_one()
    {
        var game = Start(new Do(says: "Blue"));
        var it = Play(game, "Molt Tender", "{G}");
        Assert.False(Offered(game, it, "{T}", "add"));
        Pay(game, it, "{T}", "mill");
        Assert.Equal((1, 39), (Buried(game), Library(game)));
        Ready(game, it);
        Pay(game, it, "{T}", "add", settle: false, left: 1);
        Assert.Equal((1, 0, 0), (Pooled(game, Color.Blue), Buried(game), game.State.Stack.Count));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Rubble_Rouser_rummages_as_it_enters(bool yes, int discarded)
    {
        var game = Start(new Do("Junk", yes: yes));
        var held = Hold(game);
        Play(game, "Rubble Rouser", "{2}{R}");
        Assert.Equal((discarded, 40 - discarded, 1), (Buried(game), Library(game), Hand(game)));
        Assert.Equal(yes ? Zone.Graveyard : Zone.Hand, In(game, held));
    }

    [Fact]
    public void Rubble_Rouser_pings_after_its_mana_is_made()
    {
        var game = Start(new Do(yes: false));
        var it = Enter(game, "Rubble Rouser");
        Assert.False(Offered(game, it, "{T}"));
        var dead = Bury(game);
        Pay(game, it, "{T}", settle: false, left: 1);
        Assert.Equal((1, 20, Zone.Exile), (Pooled(game, Color.Red), Life(game, P1), In(game, dead)));
        game.CheckStateAndTriggers();
        Assert.Equal((1, 20), (game.State.Stack.Count, Life(game, P1)));
        Settle(game);
        Assert.Equal((19, 20), (Life(game, P1), Life(game)));
    }

    // ---- A card exiled from the hand, or the permanent itself exiled -------------------------------------------

    [Theory]
    [InlineData("B", 2, 0)]
    [InlineData("G", 0, 2)]
    public void Cadaverous_Bloom_makes_two_mana_of_one_of_its_colors(string says, int black, int green)
    {
        var game = Start(new Do(says: says));
        var it = Play(game, "Cadaverous Bloom", "{3}{B}{G}");
        Bury(game);
        Assert.False(Offered(game, it));
        var held = Hold(game);
        Pay(game, it, settle: false, left: 2);
        Assert.Equal((black, green, Zone.Exile, 0), (Pooled(game, Color.Black), Pooled(game, Color.Green), In(game, held), game.State.Stack.Count));
    }

    [Theory]
    [InlineData(Zone.Graveyard, true)]
    [InlineData(Zone.Hand, false)]
    public void Rootcoil_Creepers_two_mana_are_for_the_graveyard(Zone zone, bool castable)
    {
        var game = Start();
        Play(game, "Rootcoil Creeper", "{G}{U}");
        var card = Put(game, zone == Zone.Hand ? "Divination" : "Deep Analysis", P0, zone);
        if (zone == Zone.Hand) Put(game, "Island");
        Pool(game, "");
        game.Emit(new PriorityGiven(P0));
        Assert.Equal(castable, game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card));
        if (!castable) return;
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card), P0);
        Settle(game);
        Assert.Equal((2, 17, Zone.Exile), (Hand(game), Life(game), In(game, card)));
    }

    [Fact]
    public void Rootcoil_Creeper_fetches_a_flashback_card_from_exile()
    {
        var game = Start(new Do("Deep Analysis|Divination|Think Twice"));
        var it = Put(game, "Rootcoil Creeper");
        Assert.Equal("BGRUW", TapsFor(game, it));
        Ready(game, it);
        Put(game, "Divination", P0, Zone.Exile);
        Put(game, "Think Twice", P1, Zone.Exile);
        Assert.False(Offered(game, it, "{G}{U}{T}", "flashback"));
        var card = Put(game, "Deep Analysis", P0, Zone.Exile);
        Pay(game, it, "{G}{U}{T}", "flashback");
        Assert.Equal("Hand,Exile", Zones(game, card, it));
    }

    [Theory]
    [InlineData("return", "{2}{B}{B}", "Battlefield,Exile,Battlefield")]
    [InlineData("return", "{3}{B}{B}", "Graveyard,Battlefield,Battlefield")]
    [InlineData("exile", "{2}{B}{B}", "Graveyard,Exile,Exile")]
    public void Phoenix_Down_returns_a_creature_or_exiles_an_undead(string mode, string cost, string zones)
    {
        var game = Start(new Do("Foe|Ghost|Dead", says: mode));
        var it = Play(game, "Phoenix Down", "{W}");
        Foe(game);
        var ghost = Foe(game, name: "Ghost", type: "Spirit");
        var dead = Bury(game, Creature("Dead", cost: cost));
        if (zones.StartsWith("G") && mode == "return")
        {
            if (Offered(game, it, "{1}{W}{T}")) Pay(game, it, "{1}{W}{T}");
            Assert.Equal(Zone.Graveyard, In(game, dead));
            return;
        }
        Pay(game, it, "{1}{W}{T}");
        Assert.Equal(zones, Zones(game, dead, it, ghost));
        Assert.Equal(mode == "return", Tapped(game, dead));
        Assert.Equal(1, On(game, "Foe", P1));
    }

    [Theory]
    [InlineData("Skeleton", true)]
    [InlineData("Zombie", true)]
    [InlineData("Vampire", false)]
    public void Phoenix_Down_exiles_no_other_kind(string type, bool gone)
    {
        var game = Start(new Do("Foe", says: "exile"));
        var it = Put(game, "Phoenix Down");
        var foe = Foe(game, type: type);
        Assert.Equal(gone, Offered(game, it, "{1}{W}{T}"));
        if (gone) Pay(game, it, "{1}{W}{T}");
        Assert.Equal(gone ? Zone.Exile : Zone.Battlefield, In(game, foe));
    }

    [Fact]
    public void The_Echoverse_Fulcrum_loots_and_later_destroys_all_creatures()
    {
        var game = Start(new Do("Junk"));
        var held = Hold(game);
        var it = Play(game, "The Echoverse Fulcrum", "{2}");
        Assert.Equal((Zone.Graveyard, 1, 39), (In(game, held), Hand(game), Library(game)));
        var (foe, mine, other) = (Foe(game), Mine(game), Put(game, Junk, P1));
        OnlyAsASorcery(game, it, "{5}{T}");
        Pay(game, it, "{5}{T}");
        Assert.Equal("Graveyard,Graveyard,Battlefield,Exile", Zones(game, foe, mine, other, it));
    }

    [Theory]
    [InlineData("Artifact", true)]
    [InlineData("Creature", true)]
    [InlineData("Land", true)]
    [InlineData("Enchantment", false)]
    public void Amulet_of_Unmaking_exiles_an_artifact_creature_or_land(string type, bool gone)
    {
        var game = Start(new Do("Goal"));
        var it = Play(game, "Amulet of Unmaking", "{5}");
        var goal = Put(game, Thing("Goal", "{1}", type), P1);
        if (gone) OnlyAsASorcery(game, it, "{5}{T}");
        Pay(game, it, "{5}{T}");
        Assert.Equal((gone ? Zone.Exile : Zone.Battlefield, Zone.Exile), (In(game, goal), In(game, it)));
    }

    [Fact]
    public void Perilous_Vault_exiles_all_but_lands()
    {
        var game = Start();
        var it = Play(game, "Perilous Vault", "{4}");
        ObjectId[] all = [Foe(game), Mine(game), Put(game, Junk, P1), Enter(game, "Jace Beleren", P1), Lands(game, 1, "Forest")[0], Put(game, "Darksteel Citadel", P1)];
        Pay(game, it, "{5}{T}");
        Assert.Equal("Exile,Exile,Exile,Exile,Battlefield,Battlefield", Zones(game, all));
        Assert.Equal(Zone.Exile, In(game, it));
    }

    [Fact]
    public void False_Floor_taps_what_enters_and_exiles_what_is_untapped()
    {
        var game = Start();
        var it = Play(game, "False Floor", "{4}");
        Assert.True(Tapped(game, it));
        Ready(game, it);
        var (mine, rock) = (Cast(game, Creature("Mine")), Cast(game, Thing("Rock", "{1}", "Artifact")));
        Next(game, P1);
        var theirs = Cast(game, Creature("Theirs"), P1);
        Next(game, P0);
        Assert.Equal((true, true, false), (Tapped(game, mine), Tapped(game, theirs), Tapped(game, rock)));
        Ready(game, theirs);
        var awake = Ready(game, Mine(game));
        OnlyAsASorcery(game, it, "{2}{T}");
        Pay(game, it, "{2}{T}");
        Assert.Equal("Battlefield,Exile,Exile,Battlefield,Exile", Zones(game, mine, theirs, awake, rock, it));
    }

    [Fact]
    public void Magus_of_the_Will_opens_the_graveyard_for_a_turn()
    {
        var game = Start(new Do("P1"));
        var (bolt, land, late) = (Put(game, "Lightning Bolt", P0, Zone.Graveyard), Put(game, "Swamp", P0, Zone.Graveyard), Put(game, "Shock", P0, Zone.Graveyard));
        var it = Play(game, "Magus of the Will", "{2}{B}");
        Assert.False(CanCast(game, bolt));
        Pay(game, it, "{2}{B}{T}");
        Assert.Equal(Zone.Exile, In(game, it));
        Assert.True(CanCast(game, bolt) && CanCast(game, land));
        game.Take(game.LegalActions(P0).OfType<PlayLand>().First(x => x.Card == land), P0);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == bolt), P0);
        Settle(game);
        Assert.Equal(("Battlefield,Exile", 17), (Zones(game, land, bolt), Life(game, P1)));
        var (mine, foe) = (Mine(game), Foe(game));
        Dies(game, mine);
        Dies(game, foe);
        Assert.Equal("Exile,Graveyard", Zones(game, mine, foe));
        Next(game, P1);
        Next(game, P0);
        Assert.False(CanCast(game, late));
        var dies = Mine(game);
        Dies(game, dies);
        Assert.Equal(Zone.Graveyard, In(game, dies));
    }

    [Theory]
    [InlineData("P0", 40, 41, 0, 1)]
    [InlineData("P1", 41, 40, 1, 0)]
    public void Thran_Foundry_shuffles_the_graveyard_of_the_player_chosen(string who, int theirs, int mine, int myDead, int theirDead)
    {
        var game = Start(new Do(who));
        var it = Play(game, "Thran Foundry", "{1}");
        Bury(game, 1);
        Bury(game, 1, P1);
        Pay(game, it, "{1}{T}");
        Assert.Equal((theirs, mine, myDead, theirDead, Zone.Exile), (Library(game, P1), Library(game), Buried(game), Buried(game, P1), In(game, it)));
    }

    [Fact]
    public void Ominous_Cemetery_shuffles_a_creature_into_its_owners_library()
    {
        var game = Start(new Do("Foe"));
        var it = PlayLand(game, "Ominous Cemetery");
        Assert.Equal("C", TapsFor(game, it));
        Ready(game, it);
        var foe = Foe(game);
        game.Emit(new ControlChanged(foe, P0));
        Pay(game, it, "{5}{T}");
        Assert.Equal(("Library,Exile", 41), (Zones(game, foe, it), Library(game, P1)));
        Assert.True(Shuffled(game, P1));
    }

    [Theory]
    [InlineData(false, "Wished,Forest", 39)]
    [InlineData(true, "Forest", 39)]
    public void Ring_of_Maruf_replaces_the_next_draw_of_the_turn(bool late, string hand, int library)
    {
        IDecisionMaker[] agents = [new Do("Wished"), new Do()];
        var game = Game.Start([new Deck("A", Cards.DeckOf("A", (Cards.Basic("Forest"), 40)).Cards, [Creature("Wished"), Creature("Other")]), Cards.DeckOf("B", (Cards.Basic("Plains"), 40))], agents, seed: 1, handSize: 0, shuffle: false);
        _agents.Add(game, agents);
        game.Emit(new TurnBegan(1, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        var it = Play(game, "Ring of Ma'rûf", "{5}");
        Pay(game, it, "{5}{T}");
        Assert.Equal(Zone.Exile, In(game, it));
        if (late) Next(game, P1);
        for (var i = 0; i < (late ? 1 : 2); i++) game.Draw(P0, 1);
        Assert.Equal((hand, library), (string.Join(",", game.P0().Hand.Select(x => game.State.Object(x).Card.Name)), Library(game)));
    }

    [Theory]
    [InlineData("Artifact", true)]
    [InlineData("Legend", true)]
    [InlineData("Saga", true)]
    [InlineData("Enchantment", false)]
    public void Abstergo_Entertainment_saves_a_historic_card(string kind, bool saved)
    {
        var game = Start(new Do("Goal"));
        var it = PlayLand(game, "Abstergo Entertainment");
        Assert.Contains("C", TapsFor(game, it));
        Ready(game, it);
        var card = kind switch
        {
            "Legend" => Creature("Goal") with { Supertypes = ["Legendary"] },
            "Saga" => Thing("Goal", "{1}", "Enchantment") with { Subtypes = ["Saga"] },
            _ => Thing("Goal", "{1}", kind),
        };
        var goal = Bury(game, card);
        var (mine, theirs) = (Bury(game), Bury(game, null, P1));
        Pay(game, it, "{3}{T}", "historic");
        Assert.Equal((saved ? "Hand" : "Exile") + ",Exile,Exile,Exile", Zones(game, goal, mine, theirs, it));
    }

    [Fact]
    public void Abstergo_Entertainment_filters_a_mana()
    {
        var game = Start();
        Put(game, "Abstergo Entertainment");
        Put(game, "Forest");
        var bolt = Hold(game, Named("Lightning Bolt"));
        Assert.True(Castable(game, bolt, ""));
    }

    [Theory]
    [InlineData("Dead")]
    [InlineData("Milled")]
    public void Tomb_Fortress_returns_a_creature_even_one_just_milled(string which)
    {
        var game = Start(new Do(which));
        var it = PlayLand(game, "Tomb Fortress");
        Assert.True(Tapped(game, it));
        Assert.Equal("B", TapsFor(game, it));
        Ready(game, it);
        var (dead, milled) = (Bury(game), Top(game, Creature("Milled")));
        OnlyAsASorcery(game, it, "{2}{B}{B}{B}{T}");
        Pay(game, it, "{2}{B}{B}{B}{T}");
        Assert.Equal((which == "Dead" ? "Battlefield,Graveyard,Exile" : "Graveyard,Battlefield,Exile", 37), (Zones(game, dead, milled, it), Library(game)));
    }

    [Fact]
    public void The_Stone_Brain_takes_up_to_four_and_gives_cards_for_those_in_the_hand()
    {
        var game = Start(new Do("Goal|P1", says: "Goal"));
        var it = Play(game, "The Stone Brain", "{2}");
        var goal = Creature("Goal");
        var seen = Put(game, goal, P1);
        ObjectId[] all = [Hold(game, goal, P1), Hold(game, goal, P1), Bury(game, goal, P1), Top(game, goal, P1), Top(game, goal, P1)];
        var other = Hold(game, null, P1);
        OnlyAsASorcery(game, it, "{2}{T}");
        Pay(game, it, "{2}{T}");
        Assert.Equal(("Battlefield,Hand,Exile", 4), (Zones(game, seen, other, it), all.Count(x => In(game, x) == Zone.Exile)));
        Assert.InRange(all.Take(2).Count(x => In(game, x) == Zone.Exile), 1, 2);
        Assert.Equal((3, 42 - all.Where((x, i) => i != 2 && In(game, x) == Zone.Exile).Count()), (Hand(game, P1), Library(game, P1)));
        Assert.True(Shuffled(game, P1));
    }

    [Fact]
    public void Lantern_of_the_Lost_exiles_one_card_and_then_all()
    {
        var game = Start(new Do("Goal"));
        var (goal, mine, theirs) = (Bury(game, Creature("Goal"), P1), Bury(game), Bury(game, null, P1));
        var it = Play(game, "Lantern of the Lost", "{1}");
        Assert.Equal("Exile,Graveyard,Graveyard", Zones(game, goal, mine, theirs));
        Pay(game, it, "{1}{T}");
        Assert.Equal(("Exile,Exile,Exile", 1), (Zones(game, mine, theirs, it), Hand(game)));
    }

    [Fact]
    public void Wand_of_Vertebrae_shuffles_up_to_five_cards_back()
    {
        var game = Start();
        var it = Play(game, "Wand of Vertebrae", "{1}");
        Pay(game, it, "{T}", "mill");
        Assert.Equal((1, 39), (Buried(game), Library(game)));
        Ready(game, it);
        Bury(game, 5);
        Bury(game, 1, P1);
        Pay(game, it, "{2}{T}", "shuffle");
        Assert.Equal((1, 1, 44, Zone.Exile), (Buried(game), Buried(game, P1), Library(game), In(game, it)));
    }

    [Fact]
    public void Nyx_Weaver_mills_in_its_upkeep_and_brings_back_any_card()
    {
        var game = Start(new Do("Junk"));
        var it = Play(game, "Nyx Weaver", "{1}{B}{G}");
        Assert.True(Has(game, it, "Reach"));
        Begin(game, Step.Upkeep, P1);
        Assert.Equal(0, Buried(game));
        Begin(game, Step.Upkeep);
        Assert.Equal((2, 38), (Buried(game), Library(game)));
        var junk = Bury(game, Junk);
        Pay(game, it, "{1}{B}{G}");
        Assert.Equal("Hand,Exile", Zones(game, junk, it));
    }

    [Fact]
    public void Hanged_Executioner_brings_a_Spirit_and_exiles_a_creature()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Hanged Executioner", "{2}{W}");
        var token = Assert.Single(Tokens(game)).Id;
        Assert.Equal(("1/1 White Creature Spirit", true, true), (Looks(game, token), Has(game, token, "Flying"), Has(game, it, "Flying")));
        var foe = Foe(game);
        Pay(game, it, "{3}{W}");
        Assert.Equal("Exile,Exile", Zones(game, foe, it));
    }

    [Fact]
    public void Crook_of_Condemnation_exiles_one_card_or_all()
    {
        var game = Start(new Do("Goal"));
        var it = Play(game, "Crook of Condemnation", "{2}");
        var (goal, mine, theirs) = (Bury(game, Creature("Goal"), P1), Bury(game), Bury(game, null, P1));
        Pay(game, it, "{1}{T}", "target card");
        Assert.Equal("Exile,Graveyard,Graveyard,Battlefield", Zones(game, goal, mine, theirs, it));
        Pay(game, it, "{1}", "all graveyards");
        Assert.Equal("Exile,Exile,Exile", Zones(game, mine, theirs, it));
    }

    [Theory]
    [InlineData(0, "{6}{G}{G}")]
    [InlineData(2, "{4}{G}{G}")]
    [InlineData(7, "{G}{G}")]
    public void Sapling_Nursery_costs_less_for_each_Forest(int forests, string mana)
    {
        var game = Start();
        Lands(game, forests, "Forest");
        Lands(game, 1);
        Assert.Equal(Zone.Battlefield, In(game, Play(game, "Sapling Nursery", mana)));
    }

    [Fact]
    public void Sapling_Nursery_grows_Treefolk_and_then_shields_them()
    {
        var game = Start();
        var it = Put(game, "Sapling Nursery");
        var forest = PlayLand(game, "Forest");
        var tree = Assert.Single(Tokens(game)).Id;
        Assert.Equal(("3/4 Green Creature Treefolk", true), (Looks(game, tree), Has(game, tree, "Reach")));
        game.Emit(new Tapped(forest));
        var (mine, theirs, island) = (Mine(game), Foe(game, type: "Treefolk"), Lands(game, 1)[0]);
        Pay(game, it, "{1}{G}");
        Assert.Equal(Zone.Exile, In(game, it));
        Assert.Equal("True,True,False,False,False", string.Join(",", new[] { tree, forest, mine, theirs, island }.Select(x => Has(game, x, "Indestructible"))));
        Next(game, P1);
        Assert.False(Has(game, tree, "Indestructible"));
    }

    [Theory]
    [InlineData(6, 6, "1,0,1")]
    [InlineData(7, 7, "0,1,0")]
    public void Lost_Isle_Calling_draws_its_verses_and_with_seven_a_turn(int verses, int drawn, string order)
    {
        var game = Start();
        var it = Play(game, "Lost Isle Calling", "{1}{U}");
        Cast(game, "Opt");
        Assert.Equal(1, Counters(game, it, "verse"));
        Cast(game, "Opt", P1);
        Assert.Equal(1, Counters(game, it, "verse"));
        Count(game, it, "verse", verses - 1);
        OnlyAsASorcery(game, it, "{4}{U}{U}");
        Pay(game, it, "{4}{U}{U}");
        Assert.Equal((drawn + 1, Zone.Exile), (Hand(game), In(game, it)));
        var before = game.Log.OfType<TurnBegan>().Count();
        game.Run(game.State.Turn + 3);
        Assert.Equal(order, string.Join(",", game.Log.OfType<TurnBegan>().Skip(before).Select(x => x.Player.Value)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Planar_Guide_exiles_all_creatures_until_the_next_end_step(bool atEnd)
    {
        var game = Start();
        var it = Play(game, "Planar Guide", "{W}");
        Cast(game, "Servo Exhibition");
        var (foe, mine, rock) = (Foe(game), Mine(game), Put(game, Thing("Rock", "{1}", "Artifact"), P1));
        game.Emit(new ControlChanged(foe, P0));
        if (atEnd) Begin(game, Step.End);
        Pay(game, it, "{3}{W}");
        Assert.Equal(("Exile,Exile,Battlefield,Exile", 0), (Zones(game, foe, mine, rock, it), Tokens(game).Count));
        if (atEnd) Next(game, P1);
        Assert.Equal("Exile,Exile", Zones(game, foe, mine));
        Begin(game, Step.End, atEnd ? P1 : P0);
        Assert.Equal(("Battlefield,Battlefield,Exile", P1, P0, 0), (Zones(game, foe, mine, it), Whose(game, foe), Whose(game, mine), Tokens(game).Count));
    }

    [Theory]
    [InlineData("{R}", "3/2")]
    [InlineData("{W}", "2/3")]
    [InlineData("{R}{W}", "3/3")]
    [InlineData("{U}", "2/2")]
    public void Legions_Initiative_strengthens_by_color(string cost, string pt)
    {
        var game = Start();
        Play(game, "Legion's Initiative", "{R}{W}");
        var (mine, foe) = (Mine(game, cost: cost), Foe(game, cost: cost));
        Assert.Equal((pt, "2/2"), (PT(game, mine), PT(game, foe)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Legions_Initiative_hides_your_creatures_until_the_next_combat(bool inCombat)
    {
        var game = Start();
        var it = Put(game, "Legion's Initiative");
        var (mine, foe) = (Mine(game), Foe(game));
        if (inCombat) Begin(game, Step.BeginCombat);
        Pay(game, it, "{R}{W}");
        Assert.Equal("Exile,Battlefield,Exile", Zones(game, mine, foe, it));
        if (inCombat)
        {
            Next(game, P1);
            Assert.Equal(Zone.Exile, In(game, mine));
        }
        Begin(game, Step.BeginCombat, inCombat ? P1 : P0);
        Assert.Equal((Zone.Battlefield, true), (In(game, mine), Has(game, mine, "Haste")));
        Next(game, inCombat ? P0 : P1);
        Assert.Equal((false, Zone.Battlefield), (Has(game, mine, "Haste"), In(game, mine)));
    }

    [Theory]
    [InlineData("P1", 1, 41, 39)]
    [InlineData("P0", 0, 40, 40)]
    public void Cranial_Archive_shuffles_a_graveyard_and_draws(string who, int dead, int theirs, int mine)
    {
        var game = Start(new Do(who));
        var it = Play(game, "Cranial Archive", "{2}");
        Bury(game, 1);
        Bury(game, 1, P1);
        Pay(game, it, "{2}");
        Assert.Equal((dead, theirs, mine, 1, Zone.Exile), (Buried(game), Library(game, P1), Library(game), Hand(game), In(game, it)));
    }

    [Theory]
    [InlineData("Goal", 2, 39)]
    [InlineData("nothing", 3, 38)]
    public void Perpetual_Timepiece_shuffles_back_what_is_chosen(string goal, int left, int library)
    {
        var game = Start(new Do(goal, few: true));
        var it = Play(game, "Perpetual Timepiece", "{2}");
        Pay(game, it, "{T}", "mill");
        Assert.Equal((2, 38), (Buried(game), Library(game)));
        var card = Bury(game, Creature("Goal"));
        Pay(game, it, "{2}", "shuffle");
        Assert.Equal((left, library), (Buried(game), Library(game)));
        Assert.Equal((goal == "Goal" ? Zone.Library : Zone.Graveyard, Zone.Exile), (In(game, card), In(game, it)));
        Assert.True(Shuffled(game, P0));
    }

    [Fact]
    public void Sentinel_Totem_scries_and_then_exiles_all_graveyards()
    {
        var game = Start(new Do("Top"));
        var top = Top(game, Creature("Top"));
        var it = Play(game, "Sentinel Totem", "{1}");
        Assert.Equal(top, game.P0().Library[^1]);
        var (mine, theirs) = (Bury(game), Bury(game, Named("Forest"), P1));
        Pay(game, it, "{T}");
        Assert.Equal("Exile,Exile,Exile", Zones(game, mine, theirs, it));
    }

    [Fact]
    public void Feldons_Cane_shuffles_only_your_graveyard()
    {
        var game = Start();
        var it = Play(game, "Feldon's Cane", "{1}");
        Bury(game, 3);
        Bury(game, 1, P1);
        Pay(game, it, "{T}");
        Assert.Equal((0, 1, 43, Zone.Exile), (Buried(game), Buried(game, P1), Library(game), In(game, it)));
    }

    [Fact]
    public void Inquisitive_Puppet_scries_and_becomes_a_Human()
    {
        var game = Start(new Do("Top"));
        var top = Top(game, Creature("Top"));
        var it = Play(game, "Inquisitive Puppet", "{1}");
        Assert.Equal(top, game.P0().Library[^1]);
        Pay(game, it);
        Assert.Equal((Zone.Exile, "1/1 White Creature Human"), (In(game, it), Looks(game, Assert.Single(Tokens(game)).Id)));
    }

    // ---- Cards milled -----------------------------------------------------------------------------------------

    [Theory]
    [InlineData(4, true)]
    [InlineData(3, false)]
    public void Rot_Farm_Skeleton_returns_for_four_cards_milled(int library, bool back)
    {
        var game = Start();
        var it = Play(game, "Rot Farm Skeleton", "{2}{B}{G}");
        Assert.False(Offered(game, it, "{2}{B}{G}"));
        Next(game, P1);
        var foe = Foe(game);
        Fight(game, [foe], (it, foe));
        Assert.Equal(18, Life(game));
        Next(game, P0);
        Dies(game, it);
        Thin(game, library);
        Assert.Equal(back, Offered(game, it, "{2}{B}{G}"));
        if (!back) return;
        OnlyAsASorcery(game, it, "{2}{B}{G}");
        Pay(game, it, "{2}{B}{G}", settle: false);
        Assert.Equal((0, 5, Zone.Graveyard), (Library(game), Buried(game), In(game, it)));
        Settle(game);
        Assert.Equal((Zone.Battlefield, 4), (In(game, it), Buried(game)));
    }

    [Fact]
    public void Deranged_Assistant_mills_a_card_for_colorless_mana()
    {
        var game = Start();
        var it = Play(game, "Deranged Assistant", "{1}{U}");
        Pay(game, it, "{T}", settle: false);
        Assert.Equal((0, 1, 39, 1), (game.P0().Pool.Total, Buried(game), Library(game), game.State.Stack.Count));
        Settle(game);
        Assert.Equal(1, game.P0().Pool.Colorless);
        Ready(game, it);
        Thin(game, 0);
        Assert.False(Offered(game, it, "{T}"));
    }

    [Theory]
    [InlineData(7, "Colorless Artifact")]
    [InlineData(8, "5/5 Colorless Artifact Creature God")]
    public void The_Warring_Triad_is_a_creature_with_eight_cards_in_the_graveyard(int cards, string looks)
    {
        var game = Start();
        Bury(game, 9, P1);
        Bury(game, cards);
        var it = Cast(game, "The Warring Triad");
        Assert.Equal(looks, Looks(game, it));
        Assert.True(Has(game, it, "Flying") && Has(game, it, "Trample") && Has(game, it, "Haste"));
        Fight(game, [it]);
        Assert.Equal(cards == 8 ? 15 : 20, Life(game, P1));
    }

    [Fact]
    public void The_Warring_Triad_gives_the_player_chosen_a_mana_through_the_stack()
    {
        var game = Start(new Do("P1", says: "Blue"), new Do(says: "Red"));
        var it = Cast(game, "The Warring Triad");
        Bury(game, 7);
        Assert.DoesNotContain("Creature", Looks(game, it));
        Pay(game, it, "{T}", settle: false);
        Assert.Equal((1, 8, 0), (game.State.Stack.Count, Buried(game), Pooled(game, of: P1)));
        Assert.Contains("Creature", Looks(game, it));
        ResolveTop(game);
        Assert.Equal((1, 1, 0), (Pooled(game, of: P1), Pooled(game, Color.Red, P1), Pooled(game)));
    }

    // ---- Life paid --------------------------------------------------------------------------------------------

    [Fact]
    public void Warren_Soultrader_makes_a_Treasure_of_another_creature()
    {
        var game = Start();
        var it = Play(game, "Warren Soultrader", "{2}{B}");
        Foe(game);
        Assert.False(Offered(game, it));
        var mine = Mine(game);
        Pay(game, it);
        Assert.Equal(("Graveyard,Battlefield", 19, 1), (Zones(game, mine, it), Life(game), On(game, "Treasure")));
        Assert.True(Castable(game, Hold(game, Named("Lightning Bolt")), ""));
    }

    [Fact]
    public void Razaketh_finds_any_card_for_another_creature()
    {
        var game = Start(new Do("Goal"));
        var it = Play(game, "Razaketh, the Foulblooded", "{5}{B}{B}{B}");
        Assert.True(Has(game, it, "Flying") && Has(game, it, "Trample"));
        Assert.False(Offered(game, it));
        var mine = Mine(game);
        var goal = Put(game, Thing("Goal", "{1}", "Sorcery"), P0, Zone.Library);
        Pay(game, it);
        Assert.Equal(("Graveyard,Hand,Battlefield", 18), (Zones(game, mine, goal, it), Life(game)));
        Assert.True(Shuffled(game, P0));
    }

    [Theory]
    [InlineData("P1", 18, 18)]
    [InlineData("P0", 16, 20)]
    public void Ellie_Vengeful_Hunter_burns_and_cant_be_destroyed_for_the_turn(string who, int mine, int theirs)
    {
        var game = Start(new Do(who), new Do("Ellie, Vengeful Hunter"));
        var it = Play(game, "Ellie, Vengeful Hunter", "{1}{B}{R}");
        Assert.False(Offered(game, it));
        var fodder = Mine(game);
        Pay(game, it);
        Assert.Equal((Zone.Graveyard, mine, theirs, true), (In(game, fodder), Life(game), Life(game, P1), Has(game, it, "Indestructible")));
        Kill(game);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Next(game, P1);
        Kill(game);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData("target", "1/1", 1)]
    [InlineData("none", "2/2", 1)]
    [InlineData("gone", "", 0)]
    public void Yawgmoth_weakens_up_to_one_creature_and_draws(string how, string pt, int drawn)
    {
        var game = Start(new Do(how == "none" ? "nothing" : "Foe", few: how == "none"));
        var it = Play(game, "Yawgmoth, Thran Physician", "{2}{B}{B}");
        Assert.False(Offered(game, it, "", "sacrifice"));
        var (foe, mine) = (Foe(game), Mine(game));
        Pay(game, it, "", "sacrifice", settle: false);
        Assert.Equal((Zone.Graveyard, 19), (In(game, mine), Life(game)));
        if (how == "gone") Dies(game, foe);
        Settle(game);
        Assert.Equal(drawn, Hand(game));
        if (how == "gone") return;
        Assert.Equal((pt, how == "none" ? 0 : 1), (PT(game, foe), Counters(game, foe, "-1/-1")));
    }

    [Fact]
    public void Yawgmoth_proliferates_and_is_protected_from_Humans()
    {
        var game = Start(new Do("Foe|P0"));
        var it = Put(game, "Yawgmoth, Thran Physician");
        var (foe, human, plain) = (Foe(game, 5, 5), Foe(game, name: "Human", type: "Human"), Foe(game, name: "Plain"));
        Count(game, foe, "-1/-1", 1);
        Charge(game, 2);
        Assert.False(Offered(game, it, "{B}{B}", "proliferate"));
        var held = Hold(game);
        Pay(game, it, "{B}{B}", "proliferate");
        Assert.Equal((2, 3, 0, Zone.Graveyard), (Counters(game, foe, "-1/-1"), Energy(game), Counters(game, plain, "-1/-1"), In(game, held)));
        Hit(game, human, it, 2);
        Assert.Equal(0, Damage(game, it));
        Hit(game, plain, it, 2);
        Assert.Equal(2, Damage(game, it));
    }

    [Fact]
    public void Strands_of_Night_return_a_creature_for_a_Swamp()
    {
        var game = Start(new Do("Dead"));
        var it = Play(game, "Strands of Night", "{2}{B}{B}");
        var dead = Bury(game);
        Lands(game, 1);
        Assert.False(Offered(game, it, "{B}{B}"));
        var swamp = Lands(game, 1, "Swamp")[0];
        Pay(game, it, "{B}{B}");
        Assert.Equal(("Battlefield,Graveyard", 18), (Zones(game, dead, swamp), Life(game)));
    }

    [Fact]
    public void Priest_of_Fell_Rites_returns_a_creature_but_not_itself()
    {
        var game = Start();
        var it = Play(game, "Priest of Fell Rites", "{W}{B}");
        Bury(game, Junk);
        Assert.False(Offered(game, it, "{T}", "pay 3 life"));
        var dead = Bury(game);
        OnlyAsASorcery(game, it, "{T}", "pay 3 life");
        Pay(game, it, "{T}", "pay 3 life");
        Assert.Equal(("Graveyard,Battlefield", 17), (Zones(game, it, dead), Life(game)));
    }

    [Fact]
    public void Priest_of_Fell_Rites_is_unearthed_for_a_turn()
    {
        var game = Start();
        var it = Put(game, "Priest of Fell Rites", P0, Zone.Graveyard);
        OnlyAsASorcery(game, it, "{3}{W}{B}");
        Pay(game, it, "{3}{W}{B}");
        Assert.Equal((Zone.Battlefield, true), (In(game, it), Has(game, it, "Haste")));
        Begin(game, Step.End);
        Assert.Equal(Zone.Exile, In(game, it));
    }

    [Fact]
    public void Sinister_Monolith_drains_in_your_combats_and_is_two_cards()
    {
        var game = Start();
        var it = Play(game, "Sinister Monolith", "{3}{B}");
        Begin(game, Step.BeginCombat, P1);
        Assert.Equal((20, 20), (Life(game), Life(game, P1)));
        Begin(game, Step.BeginCombat);
        Assert.Equal((21, 19), (Life(game), Life(game, P1)));
        OnlyAsASorcery(game, it, "{T}");
        Pay(game, it, "{T}");
        Assert.Equal((2, 19, Zone.Graveyard), (Hand(game), Life(game), In(game, it)));
    }

    [Fact]
    public void Prismatic_Vista_fetches_a_basic_land_untapped()
    {
        var game = Start(new Do("Taiga|Island"));
        var (taiga, island) = (Top(game, "Taiga"), Top(game, "Island"));
        var it = PlayLand(game, "Prismatic Vista");
        Pay(game, it, "{T}");
        Assert.Equal(("Library,Battlefield,Graveyard", false, 19), (Zones(game, taiga, island, it), Tapped(game, island), Life(game)));
        Assert.True(Shuffled(game, P0));
    }

    [Theory]
    [InlineData("board", false)]
    [InlineData("hand", false)]
    [InlineData("theirs", true)]
    [InlineData("none", true)]
    [InlineData("declined", true)]
    public void Elven_Passage_untaps_the_land_for_an_Elf(string elf, bool tapped)
    {
        var game = Start(new Do("Taiga|Island|Elf", yes: elf != "declined"));
        var card = Creature("Elf", type: "Elf");
        if (elf is "hand") Hold(game, card);
        else if (elf is "board" or "declined") Put(game, card, P0);
        else if (elf is "theirs") Put(game, card, P1);
        var (taiga, island) = (Top(game, "Taiga"), Top(game, "Island"));
        var it = PlayLand(game, "Elven Passage");
        Pay(game, it, "{T}");
        Assert.Equal(("Library,Battlefield,Graveyard", tapped, 19), (Zones(game, taiga, island, it), Tapped(game, island), Life(game)));
    }

    [Theory]
    [InlineData("Standing Stones", "{3}", "{1}{T}")]
    [InlineData("Blood Celebrant", "{B}", "{B}")]
    public void A_mana_of_any_color_costs_a_life(string name, string cost, string mana)
    {
        foreach (var color in new[] { Color.Blue, Color.Green })
        {
            var game = Start(new Do(says: color.ToString()));
            var it = Play(game, name, cost);
            Pay(game, it, mana, settle: false, left: 1);
            Assert.Equal((1, 19, 0), (Pooled(game, color), Life(game), game.State.Stack.Count));
        }
    }

    [Theory]
    [InlineData(0, "{10}{B}{B}")]
    [InlineData(2, "{6}{B}{B}")]
    [InlineData(6, "{B}{B}")]
    public void The_Cauldron_of_Eternity_costs_two_less_for_each_dead_creature(int dead, string mana)
    {
        var game = Start();
        Bury(game, dead);
        Bury(game, Junk);
        Bury(game, 1, P1);
        Assert.Equal(Zone.Battlefield, In(game, Play(game, "The Cauldron of Eternity", mana)));
    }

    [Fact]
    public void The_Cauldron_of_Eternity_puts_your_dead_under_the_library_and_returns_another()
    {
        var game = Start(new Do("Dead"));
        var it = Put(game, "The Cauldron of Eternity");
        var (mine, foe, stolen) = (Mine(game), Foe(game), Foe(game));
        game.Emit(new ControlChanged(stolen, P0));
        foreach (var x in new[] { mine, foe, stolen }) Dies(game, x);
        Assert.Equal("Library,Graveyard,Library", Zones(game, mine, foe, stolen));
        Assert.Equal((mine, stolen), (game.P0().Library[^1], game.P1().Library[^1]));
        var dead = Bury(game);
        OnlyAsASorcery(game, it, "{2}{B}{T}");
        Pay(game, it, "{2}{B}{T}");
        Assert.Equal((Zone.Battlefield, 18), (In(game, dead), Life(game)));
    }

    [Fact]
    public void Cruel_Sadist_grows_and_spends_its_counters()
    {
        var game = Start(new Do("Foe", number: 2));
        var it = Play(game, "Cruel Sadist", "{B}");
        for (var i = 0; i < 3; i++) Pay(game, Ready(game, it), "{B}{T}", "pay 1 life");
        Assert.Equal(("4/4", 3, 17), (PT(game, it), Counters(game, it), Life(game)));
        var foe = Foe(game, 2, 5);
        Ready(game, it);
        Pay(game, it, "{2}{B}{T}", "damage", x: true);
        Assert.Equal((1, 2), (Counters(game, it), Damage(game, foe)));
    }

    [Theory]
    [InlineData("Creature", true)]
    [InlineData("Enchantment", true)]
    [InlineData("Land", false)]
    public void Ring_of_the_Lucii_taps_a_nonland_permanent(string type, bool taps)
    {
        var game = Start(new Do("Goal"));
        var it = Play(game, "Ring of the Lucii", "{4}");
        Assert.True(Castable(game, Hold(game), ""));
        Assert.False(Castable(game, Hold(game, Thing("Dear", "{3}", "Artifact")), ""));
        var goal = Put(game, Thing("Goal", "{1}", type), P1);
        Pay(game, it, "{2}{T}", "tap target");
        Assert.Equal((taps, 19), (Tapped(game, goal), Life(game)));
    }

    [Fact]
    public void Phyrexian_Reclamation_takes_back_a_creature_card()
    {
        var game = Start();
        var it = Play(game, "Phyrexian Reclamation", "{B}");
        Bury(game, Junk);
        Bury(game, 1, P1);
        Assert.False(Offered(game, it, "{1}{B}"));
        var dead = Bury(game);
        Pay(game, it, "{1}{B}");
        Assert.Equal((Zone.Hand, 18), (In(game, dead), Life(game)));
    }

    [Fact]
    public void Foul_Familiar_never_blocks_and_goes_home()
    {
        var game = Start();
        var it = Play(game, "Foul Familiar", "{2}{B}");
        Next(game, P1);
        var foe = Foe(game);
        Fight(game, [foe], (it, foe));
        Assert.Equal(18, Life(game));
        Pay(game, it, "{B}");
        Assert.Equal((Zone.Hand, 17), (In(game, it), Life(game)));
    }

    [Theory]
    [InlineData("P1", 19, 0)]
    [InlineData("Foe", 20, 1)]
    public void Reckless_Assault_pings_any_target(string to, int life, int damage)
    {
        var game = Start(new Do(to));
        var it = Play(game, "Reckless Assault", "{2}{B}{R}");
        var foe = Foe(game);
        Pay(game, it, "{1}");
        Assert.Equal((18, life, damage), (Life(game), Life(game, P1), Damage(game, foe)));
    }

    [Fact]
    public void Vilis_draws_for_life_paid_before_the_ability_resolves()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Vilis, Broker of Blood", "{5}{B}{B}{B}");
        Assert.True(Has(game, it, "Flying"));
        var foe = Foe(game);
        Pay(game, it, "{B}", settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal((2, 18, "2/2"), (Hand(game), Life(game), PT(game, foe)));
        Settle(game);
        Assert.Equal("1/1", PT(game, foe));
        Hit(game, foe, P0, 3);
        Hit(game, it, P1, 3);
        Assert.Equal(5, Hand(game));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, foe));
    }

    [Fact]
    public void Soul_Kiss_works_three_times_a_turn()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var it = Play(game, "Soul Kiss", "{2}{B}");
        Assert.Equal(mine, game.State.Object(it).AttachedTo);
        for (var i = 1; i <= 3; i++)
        {
            Pay(game, it, "{B}");
            Assert.Equal(($"{2 + 2 * i}/{2 + 2 * i}", 20 - i), (PT(game, mine), Life(game)));
        }
        Assert.False(Offered(game, it, "{B}"));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, mine));
        Pay(game, it, "{B}");
        Assert.Equal("4/4", PT(game, mine));
    }

    [Fact]
    public void Grimclaw_Bats_grow_for_the_turn()
    {
        var game = Start();
        var it = Play(game, "Grimclaw Bats", "{1}{B}");
        Pay(game, it, "{B}");
        Pay(game, it, "{B}");
        Assert.Equal(("3/3", 18, true), (PT(game, it), Life(game), Has(game, it, "Flying")));
        Next(game, P1);
        Assert.Equal("1/1", PT(game, it));
    }

    [Theory]
    [InlineData("Numai Outcast", "{3}{B}", "{B}", 5)]
    [InlineData("Deepwood Ghoul", "{2}{B}", "", 2)]
    [InlineData("Soul Channeling", "{2}{B}", "", 2)]
    public void Life_paid_regenerates_a_creature_once(string name, string cost, string mana, int life)
    {
        var game = Start(new Do("Mine"), new Do($"{name}|Mine"));
        var mine = name == "Soul Channeling" ? Mine(game) : default;
        var it = Play(game, name, cost);
        var saved = name == "Soul Channeling" ? mine : it;
        Pay(game, it, mana);
        Kill(game);
        Assert.Equal((Zone.Battlefield, true, 20 - life, Zone.Battlefield), (In(game, saved), Tapped(game, saved), Life(game), In(game, it)));
        Kill(game);
        Assert.Equal(Zone.Graveyard, In(game, saved));
    }

    [Fact]
    public void Numai_Outcast_has_bushido_and_needs_five_life()
    {
        var game = Start();
        var it = Put(game, "Numai Outcast");
        var foe = Foe(game, 1, 4);
        Combat(game, Step.DeclareAttackers, [it]);
        Assert.Equal("1/1", PT(game, it));
        Combat(game, Step.DeclareBlockers, [it], (foe, it));
        Assert.Equal("3/3", PT(game, it));
        Pay(game, it, "{B}");
        Kill(game);
        Assert.Equal((Zone.Battlefield, true, 15), (In(game, it), Tapped(game, it), Life(game)));
        Hit(game, foe, P0, 11);
        Assert.False(Offered(game, it, "{B}"));
    }

    [Fact]
    public void Righteous_Aura_prevents_the_next_damage_of_one_source()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Righteous Aura", "{1}{W}");
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        Pay(game, it, "{W}");
        Hit(game, other, P0, 2);
        Assert.Equal(16, Life(game));
        Hit(game, foe, P0, 5);
        Assert.Equal(16, Life(game));
        Hit(game, foe, P0, 5);
        Assert.Equal(11, Life(game));
        Pay(game, it, "{W}");
        Next(game, P1);
        Hit(game, foe, P0, 1);
        Assert.Equal(8, Life(game));
    }

    [Fact]
    public void Chainer_raises_Nightmares_that_leave_with_Chainer()
    {
        var game = Start(new Do("Goal"));
        var it = Play(game, "Chainer, Dementia Master", "{3}{B}{B}");
        var (theirs, mine) = (Foe(game, type: "Nightmare"), Mine(game));
        Assert.Equal(("3/3", "3/3", "2/2"), (PT(game, it), PT(game, theirs), PT(game, mine)));
        var goal = Bury(game, Creature("Goal"), P1);
        Pay(game, it, "{B}{B}{B}");
        Assert.Equal(("3/3 Black Creature Bear Nightmare", P0, 17), (Looks(game, goal), Whose(game, goal), Life(game)));
        Next(game, P1);
        Assert.Equal("3/3 Black Creature Bear Nightmare", Looks(game, goal));
        Dies(game, it);
        Assert.Equal(("Exile,Exile,Battlefield"), Zones(game, theirs, goal, mine));
    }

    [Fact]
    public void Unfulfilled_Desires_draw_before_they_discard()
    {
        var game = Start();
        var it = Play(game, "Unfulfilled Desires", "{1}{U}{B}");
        Pay(game, it, "{1}");
        Assert.Equal((19, 39, 0, 1), (Life(game), Library(game), Hand(game), Buried(game)));
    }

    [Theory]
    [InlineData("Island", "Red", "U")]
    [InlineData("Island", "Blue", "U")]
    [InlineData("Taiga", "Red", "R")]
    [InlineData("Ominous Cemetery", "Red", "C")]
    public void Horizon_of_Progress_makes_what_your_lands_could(string land, string says, string made)
    {
        var game = Start(new Do(says: says));
        var it = PlayLand(game, "Horizon of Progress");
        Lands(game, 1, land);
        Lands(game, 1, "Mountain", P1);
        Pay(game, it, "{T}", "any type", settle: false, left: 1);
        Assert.Equal((made == "C" ? 0 : 1, 19), (made == "C" ? Pooled(game) - 1 : Pooled(game, Colors.OfSymbol(made)), Life(game)));
        Assert.Equal(made == "C" ? 1 : 0, game.P0().Pool.Colorless);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Horizon_of_Progress_puts_a_land_down_tapped(bool yes)
    {
        var game = Start(new Do("Island|Junk", yes: yes, few: !yes));
        var it = PlayLand(game, "Horizon of Progress");
        var (land, junk) = (Hold(game, Named("Forest")), Hold(game));
        Pay(game, it, "{3}{T}", "put a land");
        Assert.Equal(yes ? "Battlefield,Hand" : "Hand,Hand", Zones(game, land, junk));
        Assert.Equal(yes, Tapped(game, land));
        Ready(game, it);
        var held = Hand(game);
        Pay(game, it, "{1}{T}", "sacrifice");
        Assert.Equal((held + 1, Zone.Graveyard), (Hand(game), In(game, it)));
    }

    [Fact]
    public void Order_of_the_Sacred_Torch_counters_black_spells_only()
    {
        var game = Start();
        var it = Play(game, "Order of the Sacred Torch", "{1}{W}{W}");
        Next(game, P1);
        Cast(game, Creature("Green"), P1, settle: false);
        Assert.False(Offered(game, it, "{T}"));
        Settle(game);
        var spell = Cast(game, Creature("Black", cost: "{B}{G}"), P1, settle: false);
        Pay(game, it, "{T}");
        Assert.Equal((Zone.Graveyard, 19), (In(game, spell), Life(game)));
    }

    [Fact]
    public void Staff_of_Compleation_destroys_what_you_own()
    {
        var game = Start(new Do("Foe|Mine"));
        var it = Play(game, "Staff of Compleation", "{3}");
        var (foe, mine) = (Foe(game), Mine(game));
        game.Emit(new ControlChanged(foe, P0));
        game.Emit(new ControlChanged(mine, P1));
        Pay(game, it, "{T}", "destroy");
        Assert.Equal(("Battlefield,Graveyard", 19), (Zones(game, foe, mine), Life(game)));
    }

    [Fact]
    public void Staff_of_Compleation_does_the_rest_for_more_life()
    {
        var game = Start(new Do("Foe", says: "Green"));
        var it = Put(game, "Staff of Compleation");
        Pay(game, it, "{T}", "add one mana", settle: false, left: 1);
        Assert.Equal((1, 18), (Pooled(game, Color.Green), Life(game)));
        var foe = Foe(game, 4, 4);
        Count(game, foe, "-1/-1", 1);
        Pay(game, Ready(game, it), "{T}", "proliferate");
        Assert.Equal((2, 15), (Counters(game, foe, "-1/-1"), Life(game)));
        Pay(game, Ready(game, it), "{T}", "draw");
        Assert.Equal((1, 11), (Hand(game), Life(game)));
        Pay(game, it, "{5}", "untap");
        Assert.False(Tapped(game, it));
    }

    [Theory]
    [InlineData("Enchantment", true)]
    [InlineData("Creature", true)]
    [InlineData("Land", false)]
    public void Vona_destroys_a_nonland_permanent_in_your_turn(string type, bool gone)
    {
        var game = Start(new Do("Goal"));
        var it = Play(game, "Vona, Butcher of Magan", "{3}{W}{B}");
        var goal = Put(game, Thing("Goal", "{1}", type), P1);
        if (!gone) Put(game, Junk, P1);
        Next(game, P1);
        Assert.False(Offered(game, it, "{T}"));
        Next(game, P0, Step.BeginCombat);
        Pay(game, it, "{T}");
        Assert.Equal((gone ? Zone.Graveyard : Zone.Battlefield, 13), (In(game, goal), Life(game)));
        Ready(game, it);
        Fight(game, [it]);
        Assert.Equal((17, 16, false), (Life(game), Life(game, P1), Tapped(game, it)));
        Hit(game, it, P1, 5, false);
        game.Emit(new LifeChanged(P0, 6 - Life(game), "lost"));
        Assert.False(Offered(game, it, "{T}"));
    }

    [Theory]
    [InlineData(true, 19, 21)]
    [InlineData(false, 20, 20)]
    public void Thrull_Parasite_extorts(bool pays, int theirs, int mine)
    {
        var game = Start(new Do(yes: pays));
        Play(game, "Thrull Parasite", "{B}");
        Assert.Equal((20, 20), (Life(game, P1), Life(game)));
        Cast(game, Junk);
        Assert.Equal((theirs, mine), (Life(game, P1), Life(game)));
    }

    [Theory]
    [InlineData(1, 1, 2)]
    [InlineData(0, 2, 1)]
    public void Thrull_Parasite_removes_one_counter_of_its_choice(int plus, int left, int charge)
    {
        var game = Start(new Do("Foe", number: plus));
        var it = Put(game, "Thrull Parasite");
        var foe = Foe(game);
        Count(game, foe, "+1/+1", 2);
        Count(game, foe, "charge", 2);
        Pay(game, it, "{T}");
        Assert.Equal((left, charge, 18), (Counters(game, foe), Counters(game, foe, "charge"), Life(game)));
    }

    [Fact]
    public void Thrull_Parasite_takes_loyalty()
    {
        var game = Start(new Do("Jace Beleren"));
        var it = Put(game, "Thrull Parasite");
        var jace = Enter(game, "Jace Beleren", P1);
        var loyalty = Counters(game, jace, "loyalty");
        Pay(game, it, "{T}");
        Assert.Equal(loyalty - 1, Counters(game, jace, "loyalty"));
    }

    [Theory]
    [InlineData(true, 23)]
    [InlineData(false, 17)]
    public void Tavern_Swindler_gambles_three_life_for_six(bool won, int life)
    {
        var game = Start();
        var it = Play(game, "Tavern Swindler", "{1}{B}");
        Toss(game, won);
        Pay(game, it, "{T}");
        Assert.Equal(life, Life(game));
    }

    [Fact]
    public void Cleaving_Reaper_comes_back_in_a_turn_with_an_Angel_or_Berserker()
    {
        var game = Start();
        var it = Play(game, "Cleaving Reaper", "{3}{B}{B}");
        Assert.True(Has(game, it, "Flying") && Has(game, it, "Trample"));
        Assert.False(Offered(game, it));
        Next(game, P1);
        Dies(game, it);
        Mine(game);
        Foe(game, type: "Angel");
        Assert.False(Offered(game, it));
        Dies(game, Mine(game, type: "Berserker"));
        Pay(game, it);
        Assert.Equal((Zone.Hand, 17), (In(game, it), Life(game)));
    }

    [Fact]
    public void Crovax_raises_white_creatures_and_lowers_the_others()
    {
        var game = Start();
        var it = Play(game, "Crovax, Ascendant Hero", "{4}{W}{W}");
        ObjectId[] all = [it, Mine(game, cost: "{W}"), Foe(game, cost: "{W}{B}"), Mine(game), Foe(game, cost: "{2}")];
        Assert.Equal("4/4 3/3 3/3 1/1 1/1", string.Join(" ", all.Select(x => PT(game, x))));
        Pay(game, it);
        Assert.Equal((Zone.Hand, 18, "2/2"), (In(game, it), Life(game), PT(game, all[1])));
    }

    [Fact]
    public void Doom_Whisperer_surveils_two_for_two_life()
    {
        var game = Start(new Do("Bad"));
        var it = Play(game, "Doom Whisperer", "{3}{B}{B}");
        Assert.True(Has(game, it, "Flying") && Has(game, it, "Trample"));
        var (third, bad, good) = (Top(game, Creature("Bad")), Top(game, Creature("Bad")), Top(game, Creature("Good")));
        Pay(game, it);
        Assert.Equal(("Library,Graveyard,Library", 18, good), (Zones(game, third, bad, good), Life(game), game.P0().Library[0]));
    }

    [Theory]
    [InlineData("Martyrs' Tomb", "{2}{W}{B}", 2)]
    [InlineData("Ethereal Champion", "{2}{W}{W}{W}", 1)]
    public void Life_paid_prevents_the_next_damage(string name, string cost, int life)
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, name, cost);
        var mine = Mine(game, 2, 9);
        var to = name == "Martyrs' Tomb" ? mine : it;
        var foe = Foe(game);
        Pay(game, it);
        Hit(game, foe, P0, 1);
        Hit(game, foe, to, 2);
        Assert.Equal((1, 19 - life), (Damage(game, to), Life(game)));
        Hit(game, foe, to, 1);
        Assert.Equal(2, Damage(game, to));
        Pay(game, it);
        Next(game, P1);
        Hit(game, foe, to, 1);
        Assert.Equal(1, Damage(game, to));
    }

    [Theory]
    [InlineData(4, Zone.Battlefield)]
    [InlineData(3, Zone.Graveyard)]
    public void Kuro_must_be_paid_for_in_your_upkeep(int swamps, Zone zone)
    {
        var game = Start();
        var it = Play(game, "Kuro, Pitlord", "{6}{B}{B}{B}");
        Begin(game, Step.Upkeep, P1);
        for (var i = 0; i < swamps; i++) Put(game, "Swamp");
        Pool(game, "");
        Assert.Equal(Zone.Battlefield, In(game, it));
        Begin(game, Step.Upkeep);
        Assert.Equal(zone, In(game, it));
    }

    [Fact]
    public void Kuro_weakens_a_creature_for_each_life()
    {
        var game = Start(new Do("Foe"));
        var it = Put(game, "Kuro, Pitlord");
        var foe = Foe(game, 3, 3);
        Pay(game, it);
        Pay(game, it);
        Assert.Equal(("1/1", 18), (PT(game, foe), Life(game)));
        Next(game, P1);
        Assert.Equal("3/3", PT(game, foe));
    }

    [Fact]
    public void Carrion_Howler_trades_toughness_for_power()
    {
        var game = Start();
        var it = Play(game, "Carrion Howler", "{3}{B}");
        Pay(game, it);
        Assert.Equal(("4/1", 19), (PT(game, it), Life(game)));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, it));
        Pay(game, it);
        Pay(game, it);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Unspeakable_Symbol_puts_a_counter_on_a_creature()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Unspeakable Symbol", "{1}{B}{B}");
        var (foe, mine) = (Foe(game), Mine(game));
        Pay(game, it);
        Assert.Equal((1, 0, 17), (Counters(game, foe), Counters(game, mine), Life(game)));
    }

    [Theory]
    [InlineData(0, "{5}{R}{W}{B}")]
    [InlineData(3, "{2}{R}{W}{B}")]
    [InlineData(9, "{R}{W}{B}")]
    public void Licia_costs_less_for_life_gained_this_turn(int gained, string mana)
    {
        var game = Start();
        if (gained > 0) game.Emit(new LifeChanged(P0, gained, "gained"));
        game.Emit(new LifeChanged(P1, 2, "gained"));
        game.Emit(new LifeChanged(P0, -2, "lost"));
        Assert.Equal(Zone.Battlefield, In(game, Play(game, "Licia, Sanguine Tribune", mana)));
    }

    [Fact]
    public void Licia_grows_once_in_your_turn()
    {
        var game = Start();
        var it = Put(game, "Licia, Sanguine Tribune");
        Assert.True(Has(game, it, "FirstStrike") && Has(game, it, "Lifelink"));
        Pay(game, it);
        Assert.Equal((3, "7/7", 15), (Counters(game, it), PT(game, it), Life(game)));
        Assert.False(Offered(game, it));
        Next(game, P1);
        Assert.False(Offered(game, it));
        Next(game, P0);
        Assert.True(Offered(game, it));
    }

    [Fact]
    public void Tornado_costs_three_life_more_for_each_counter()
    {
        var game = Start(new Do("Foe|Rock"));
        var it = Play(game, "Tornado", "{4}{G}");
        var (foe, rock) = (Foe(game), Put(game, Named("Forest") with { Name = "Rock" }, P1));
        Pay(game, it, "{2}{G}");
        Assert.Equal((Zone.Graveyard, 1, 20), (In(game, foe), Counters(game, it, "velocity"), Life(game)));
        Assert.False(Offered(game, it, "{2}{G}"));
        Next(game, P1);
        Pay(game, it, "{2}{G}");
        Assert.Equal((Zone.Graveyard, 2, 17), (In(game, rock), Counters(game, it, "velocity"), Life(game)));
        Hit(game, it, P0, 12, false);
        Next(game, P0);
        Assert.False(Offered(game, it, "{2}{G}"));
    }

    [Theory]
    [InlineData(1, Zone.Graveyard)]
    [InlineData(2, Zone.Battlefield)]
    public void Tornado_asks_a_green_mana_for_each_age(int forests, Zone zone)
    {
        var game = Start();
        var it = Put(game, "Tornado");
        Count(game, it, "age", 1);
        Begin(game, Step.Upkeep, P1);
        for (var i = 0; i < forests; i++) Put(game, "Forest");
        Begin(game, Step.Upkeep);
        Assert.Equal(zone, In(game, it));
        if (zone == Zone.Battlefield) Assert.Equal(2, Counters(game, it, "age"));
    }

    [Fact]
    public void Murderous_Betrayal_costs_half_your_life_rounded_up()
    {
        var game = Start(new Do("Night|Foe"));
        var it = Play(game, "Murderous Betrayal", "{B}{B}{B}");
        Hit(game, it, P0, 5, false);
        var (night, foe) = (Foe(game, name: "Night", cost: "{B}"), Put(game, "Drudge Skeletons", P1));
        Assert.False(Offered(game, it, "{B}{B}"));
        foe = Put(game, Named("Woodwraith Strangler") with { Name = "Foe", Colors = [Color.Green] }, P1);
        Bury(game, 1, P1);
        Pay(game, foe, by: P1);
        Pay(game, it, "{B}{B}");
        Assert.Equal(("Battlefield,Graveyard", 7), (Zones(game, night, foe), Life(game)));
    }

    [Fact]
    public void Lurking_Evil_stays_a_Horror()
    {
        var game = Start();
        var it = Play(game, "Lurking Evil", "{B}{B}{B}");
        Assert.Equal("Black Enchantment", Looks(game, it));
        Hit(game, it, P0, 1, false);
        Pay(game, it);
        Assert.Equal(("4/4 Black Creature Horror Phyrexian", true, 9), (Looks(game, it), Has(game, it, "Flying"), Life(game)));
        Next(game, P1);
        Next(game, P0);
        Fight(game, [it], (Foe(game), it));
        Assert.Equal(16, Life(game, P1));
    }

    [Theory]
    [InlineData("counters", 2, 0)]
    [InlineData("token", 0, 1)]
    public void Krumar_Initiate_endures_X(string says, int counters, int tokens)
    {
        var game = Start(new Do(says: says, number: 2));
        var it = Play(game, "Krumar Initiate", "{1}{B}");
        OnlyAsASorcery(game, it, "{2}{B}{T}");
        Pay(game, it, "{2}{B}{T}", x: true);
        Assert.Equal((counters, tokens, 18), (Counters(game, it), Tokens(game).Count, Life(game)));
        Assert.All(Tokens(game), x => Assert.Equal("2/2 White Creature Spirit", Looks(game, x.Id)));
    }

    // ---- Energy paid ------------------------------------------------------------------------------------------

    [Fact]
    public void Gontis_Machinations_count_the_first_loss_of_life_of_each_turn()
    {
        var game = Start();
        var it = Play(game, "Gonti's Machinations", "{B}");
        Hit(game, it, P1, 1, false);
        Assert.Equal(0, Energy(game));
        Hit(game, it, P0, 1, false);
        Hit(game, it, P0, 1, false);
        Assert.Equal(1, Energy(game));
        Assert.False(Offered(game, it));
        Next(game, P1);
        Hit(game, it, P0, 1, false);
        Pay(game, it);
        Assert.Equal((0, 20, 16, Zone.Graveyard), (Energy(game), Life(game), Life(game, P1), In(game, it)));
    }

    [Fact]
    public void Demon_of_Dark_Schemes_weakens_the_others_and_raises_the_dead()
    {
        var game = Start(new Do("Goal"));
        var (foe, mine, big) = (Foe(game), Mine(game), Foe(game, 3, 3, "Big"));
        var it = Play(game, "Demon of Dark Schemes", "{3}{B}{B}{B}");
        Assert.Equal(("Graveyard,Graveyard", "1/1", "5/5", 2, true), (Zones(game, foe, mine), PT(game, big), PT(game, it), Energy(game), Has(game, it, "Flying")));
        var goal = Bury(game, Creature("Goal", 4, 4), P1);
        Charge(game, 3);
        Assert.False(Offered(game, it, "{2}{B}"));
        Charge(game, 4);
        Pay(game, it, "{2}{B}");
        Assert.Equal((0, Zone.Battlefield, P0, true, "4/4"), (Energy(game), In(game, goal), Whose(game, goal), Tapped(game, goal), PT(game, goal)));
        Next(game, P1);
        Assert.Equal("3/3", PT(game, big));
    }

    [Fact]
    public void Phyrexian_Ironworks_gets_one_energy_an_attack_and_makes_Golems()
    {
        var game = Start();
        var it = Play(game, "Phyrexian Ironworks", "{2}{R}");
        Fight(game, [Mine(game), Mine(game)]);
        Assert.Equal(1, Energy(game));
        Charge(game, 2);
        Assert.False(Offered(game, it, "{T}"));
        Charge(game, 4);
        OnlyAsASorcery(game, it, "{T}");
        Pay(game, it, "{T}");
        Assert.Equal((1, "3/3 Colorless Artifact Creature Golem Phyrexian"), (Energy(game), Looks(game, Assert.Single(Tokens(game)).Id)));
    }

    /// <summary>Casts a permanent that brings energy, and sees that its ability takes this much of it.</summary>
    static ObjectId Fed(Game game, string name, string cost, int brings, int takes, string mana = "", string text = "")
    {
        var it = Play(game, name, cost);
        Assert.Equal(brings, Energy(game));
        Charge(game, takes - 1);
        Assert.False(Offered(game, it, mana, text));
        Charge(game, takes);
        Pay(game, it, mana, text);
        Assert.Equal(0, Energy(game));
        return it;
    }

    [Theory]
    [InlineData("Top", true)]
    [InlineData("nothing", false)]
    public void Aether_Theorist_scries_for_one_energy(string wants, bool bottom)
    {
        var game = Start(new Do(wants, few: true));
        var top = Top(game, Creature("Top"));
        Fed(game, "Aether Theorist", "{1}{U}", 3, 1, "{T}");
        Assert.Equal(bottom ? top : game.P0().Library[^1], game.P0().Library[^1]);
        Assert.Equal(!bottom, game.P0().Library[0] == top);
        Assert.Contains(game.State.ThisTurnEventList, x => x is Scryed { Surveil: false });
    }

    [Theory]
    [InlineData("P1", 0, 3)]
    [InlineData("P0", 3, 0)]
    public void Minister_of_Inquiries_mills_three(string who, int mine, int theirs)
    {
        var game = Start(new Do(who));
        Fed(game, "Minister of Inquiries", "{U}", 2, 1, "{T}");
        Assert.Equal((mine, theirs), (Buried(game), Buried(game, P1)));
    }

    [Theory]
    [InlineData("Creature", false, "tap", true, true)]
    [InlineData("Artifact", true, "untap", true, false)]
    [InlineData("Creature", false, "tap", false, false)]
    public void Janjeet_Sentry_may_tap_or_untap(string type, bool before, string says, bool yes, bool after)
    {
        var game = Start(new Do("Goal", says: says, yes: yes));
        var goal = Put(game, Thing("Goal", "{1}", type), P1);
        if (before) game.Emit(new Tapped(goal));
        Fed(game, "Janjeet Sentry", "{2}{U}", 2, 2, "{T}");
        Assert.Equal(after, Tapped(game, goal));
    }

    [Fact]
    public void Tempest_Harvester_loots_for_one_energy()
    {
        var game = Start();
        Fed(game, "Tempest Harvester", "{1}{U}", 2, 1, "{T}");
        Assert.Equal((39, 0, 1), (Library(game), Hand(game), Buried(game)));
    }

    [Fact]
    public void Dr_Madison_Li_turns_artifact_spells_into_energy_and_energy_into_much()
    {
        var game = Start(new Do("Mine|Rock"));
        var it = Play(game, "Dr. Madison Li", "{U}{R}{W}");
        Cast(game, Junk);
        Next(game, P1);
        Cast(game, Thing("Theirs", "{1}", "Artifact"), P1);
        Next(game, P0);
        Assert.Equal(0, Energy(game));
        Cast(game, Thing("Mine Too", "{1}", "Artifact"), settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal((1, 1), (Energy(game), game.State.Stack.Count));
        Settle(game);
        var mine = Mine(game);
        Pay(game, it, "{T}", "+1/+0");
        Assert.Equal(("3/2", true, true, 0), (PT(game, mine), Has(game, mine, "Trample"), Has(game, mine, "Haste"), Energy(game)));
        Next(game, P1);
        Assert.Equal(("2/2", false, false), (PT(game, mine), Has(game, mine, "Trample"), Has(game, mine, "Haste")));
        Ready(game, it);
        Charge(game, 2);
        Assert.False(Offered(game, it, "{T}", "draw"));
        Charge(game, 3);
        Pay(game, it, "{T}", "draw");
        Assert.Equal((1, 0), (Hand(game), Energy(game)));
        Ready(game, it);
        Charge(game, 5);
        Bury(game);
        Assert.False(Offered(game, it, "{T}", "return"));
        var rock = Bury(game, Thing("Rock", "{1}", "Artifact"));
        Charge(game, 4);
        Assert.False(Offered(game, it, "{T}", "return"));
        Charge(game, 5);
        Pay(game, it, "{T}", "return");
        Assert.Equal((Zone.Battlefield, true, 0), (In(game, rock), Tapped(game, rock), Energy(game)));
    }

    [Fact]
    public void Bespoke_Battlewagon_stores_energy_and_spends_it()
    {
        var game = Start(new Do("Foe"));
        var it = Cast(game, "Bespoke Battlewagon");
        var foe = Foe(game);
        Pay(game, it, "{T}", "you get");
        Assert.Equal(2, Energy(game));
        Pay(game, Ready(game, it), "{T}", "tap target");
        Assert.Equal((0, true), (Energy(game), Tapped(game, foe)));
        Ready(game, it);
        Charge(game, 2);
        Assert.False(Offered(game, it, "{T}", "draw"));
        Charge(game, 3);
        Pay(game, it, "{T}", "draw");
        Assert.Equal((0, 1), (Energy(game), Hand(game)));
        Ready(game, it);
        Charge(game, 3);
        Assert.False(Offered(game, it, "", "becomes"));
        Charge(game, 4);
        Pay(game, it, "", "becomes");
        Assert.Equal((0, "5/6 Blue Artifact Creature Vehicle"), (Energy(game), Looks(game, it)));
        Next(game, P1);
        Assert.Equal("Blue Artifact Vehicle", Looks(game, it));
        Mine(game, 3);
        Assert.False(Offered(game, it, "", "crew"));
        Mine(game, 1);
        Pay(game, it, "", "crew");
        Assert.Contains("Creature", Looks(game, it));
    }

    [Fact]
    public void Hightide_Hermit_attacks_for_two_energy()
    {
        var game = Start();
        var it = Play(game, "Hightide Hermit", "{4}{U}");
        Assert.Equal(4, Energy(game));
        Fight(game, [it]);
        Assert.Equal((20, true), (Life(game, P1), Has(game, it, "Defender")));
        Charge(game, 1);
        Assert.False(Offered(game, it));
        Charge(game, 2);
        Pay(game, it);
        Combat(game, Step.Main2, []);
        Fight(game, [it]);
        Assert.Equal((16, 0), (Life(game, P1), Energy(game)));
        Next(game, P1);
        Next(game, P0);
        Ready(game, it);
        Fight(game, [it]);
        Assert.Equal(16, Life(game, P1));
    }

    [Fact]
    public void Aethersquall_Ancient_returns_all_the_others()
    {
        var game = Start();
        var it = Play(game, "Aethersquall Ancient", "{5}{U}{U}");
        Begin(game, Step.Upkeep, P1);
        Assert.Equal((0, true), (Energy(game), Has(game, it, "Flying")));
        Begin(game, Step.Upkeep);
        Assert.Equal(3, Energy(game));
        var (foe, mine, stolen, rock) = (Foe(game), Mine(game), Foe(game), Put(game, Junk, P1));
        game.Emit(new ControlChanged(stolen, P0));
        Begin(game, Step.Main1);
        Charge(game, 7);
        Assert.False(Offered(game, it));
        Charge(game, 8);
        OnlyAsASorcery(game, it, "");
        Charge(game, 9);
        Pay(game, it);
        Assert.Equal(("Hand,Hand,Hand,Battlefield,Battlefield", 1, 2, 1), (Zones(game, foe, mine, stolen, rock, it), Hand(game), Hand(game, P1), Energy(game)));
    }

    [Fact]
    public void Aethertide_Whale_goes_home_for_four_energy()
    {
        var game = Start();
        var it = Fed(game, "Aethertide Whale", "{4}{U}{U}", 6, 4);
        Assert.Equal((Zone.Hand, true), (In(game, it), Has(game, Put(game, "Aethertide Whale"), "Flying")));
    }

    [Fact]
    public void Whirler_Virtuoso_makes_a_Thopter()
    {
        var game = Start();
        Fed(game, "Whirler Virtuoso", "{1}{U}{R}", 3, 3);
        var token = Assert.Single(Tokens(game)).Id;
        Assert.Equal(("1/1 Colorless Artifact Creature Thopter", true), (Looks(game, token), Has(game, token, "Flying")));
    }

    [Fact]
    public void Automated_Assembly_Line_makes_tapped_Robots()
    {
        var game = Start();
        var it = Play(game, "Automated Assembly Line", "{1}{W}");
        ObjectId Robot(string name) => Put(game, Creature(name) with { Types = ["Artifact", "Creature"] }, P0);
        Fight(game, [Mine(game)]);
        Assert.Equal(0, Energy(game));
        Fight(game, [Robot("One"), Robot("Two")]);
        Assert.Equal((14, 1), (Life(game, P1), Energy(game)));
        Charge(game, 2);
        Assert.False(Offered(game, it));
        Charge(game, 3);
        Pay(game, it);
        var token = Assert.Single(Tokens(game));
        Assert.Equal(("3/3 Colorless Artifact Creature Robot", true, 0), (Looks(game, token.Id), token.Tapped, Energy(game)));
    }

    [Fact]
    public void Electrostatic_Pummeler_doubles_with_its_power_as_it_resolves()
    {
        var game = Start();
        var it = Fed(game, "Electrostatic Pummeler", "{3}", 3, 3);
        Assert.Equal("2/2", PT(game, it));
        Charge(game, 6);
        Pay(game, it, settle: false);
        Pay(game, it, settle: false);
        Settle(game);
        Assert.Equal("8/8", PT(game, it));
        Next(game, P1);
        Assert.Equal("1/1", PT(game, it));
    }

    [Fact]
    public void Consulate_Surveillance_shuts_out_a_source_for_the_turn()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        var other = Foe(game, name: "Other");
        var it = Fed(game, "Consulate Surveillance", "{3}{W}", 4, 2);
        Hit(game, foe, P0, 3);
        Hit(game, foe, P0, 3);
        Assert.Equal(20, Life(game));
        Hit(game, other, P0, 1);
        Hit(game, foe, it, 1);
        Assert.Equal(19, Life(game));
        Next(game, P1);
        Hit(game, foe, P0, 3);
        Assert.Equal(16, Life(game));
    }

    [Theory]
    [InlineData("Flying")]
    [InlineData("Vigilance")]
    [InlineData("Lifelink")]
    public void Multiform_Wonder_gains_the_keyword_chosen(string keyword)
    {
        var game = Start(new Do(says: keyword));
        var it = Fed(game, "Multiform Wonder", "{5}", 3, 1, "", "gains");
        Assert.Equal([keyword], new[] { "Flying", "Vigilance", "Lifelink" }.Where(x => Has(game, it, x)));
        Next(game, P1);
        Assert.False(Has(game, it, keyword));
    }

    [Theory]
    [InlineData("+2/-2", "5/1")]
    [InlineData("-2/+2", "1/5")]
    public void Multiform_Wonder_shifts_its_shape(string says, string pt)
    {
        var game = Start(new Do(says: says));
        var it = Enter(game, "Multiform Wonder");
        Charge(game, 1);
        Pay(game, it, "", "+2/-2");
        Assert.Equal((pt, 0), (PT(game, it), Energy(game)));
        Next(game, P1);
        Assert.Equal("3/3", PT(game, it));
    }

    [Fact]
    public void Aethersphere_Harvester_is_crewed_and_gains_lifelink()
    {
        var game = Start();
        var it = Fed(game, "Aethersphere Harvester", "{3}", 2, 1, "", "lifelink");
        Assert.True(Has(game, it, "Lifelink") && Has(game, it, "Flying"));
        Mine(game, 0);
        Assert.False(Offered(game, it, "", "crew"));
        Mine(game, 1);
        Pay(game, it, "", "crew");
        Assert.Equal("3/5 Colorless Artifact Creature Vehicle", Looks(game, it));
        Fight(game, [it], (Foe(game), it));
        Assert.Equal((17, 23), (Life(game, P1), Life(game)));
        Next(game, P1);
        Assert.False(Has(game, it, "Lifelink"));
    }

    [Fact]
    public void Aethergeode_Miner_leaves_the_fight_and_comes_back_to_its_owner()
    {
        var game = Start();
        var it = Play(game, "Aethergeode Miner", "{1}{W}");
        Combat(game, Step.DeclareAttackers, [it]);
        Assert.Equal(2, Energy(game));
        Charge(game, 1);
        Assert.False(Offered(game, it));
        Charge(game, 2);
        Pay(game, it);
        Assert.Equal((Zone.Battlefield, false, false, true, 0), (In(game, it), Tapped(game, it), game.State.Object(it).Attacking, game.State.Object(it).EnteredThisTurn, Energy(game)));
        Combat(game, Step.CombatDamage, [it]);
        Assert.Equal(20, Life(game, P1));
        var theirs = Put(game, "Aethergeode Miner", P1);
        game.Emit(new ControlChanged(theirs, P0));
        Charge(game, 2);
        Pay(game, theirs);
        Assert.Equal((Zone.Battlefield, P1), (In(game, theirs), Whose(game, theirs)));
    }

    [Fact]
    public void Scurry_of_Gremlins_counts_your_creatures_and_rouses_them()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Scurry of Gremlins", "{2}{R}{W}");
        Assert.Equal((2, 3), (Tokens(game).Count, Energy(game)));
        Assert.All(Tokens(game), x => Assert.Equal("1/1 Red Creature Gremlin", Looks(game, x.Id)));
        Assert.False(Offered(game, it));
        Charge(game, 4);
        Pay(game, it);
        var token = Tokens(game)[0].Id;
        Assert.Equal(("3/2", "2/1", "2/2", 0), (PT(game, mine), PT(game, token), PT(game, foe), Energy(game)));
        Assert.True(Has(game, mine, "Haste") && Has(game, token, "Haste") && !Has(game, foe, "Haste"));
        Next(game, P1);
        Assert.Equal(("2/2", false), (PT(game, mine), Has(game, mine, "Haste")));
    }

    // ---- Counters put as a cost -------------------------------------------------------------------------------

    [Theory]
    [InlineData("P1", 18, 0)]
    [InlineData("Foe", 20, 2)]
    public void Hatchet_Bully_weakens_a_creature_of_yours_for_two_damage(string to, int life, int damage)
    {
        var game = Start(new Do($"{to}|Mine"));
        var it = Play(game, "Hatchet Bully", "{3}{R}");
        var (foe, mine) = (Foe(game, 3, 3), Mine(game));
        Pay(game, it, "{2}{R}{T}", settle: false);
        Assert.Equal((1, "1/1", 0), (Counters(game, mine, "-1/-1"), PT(game, mine), Counters(game, foe, "-1/-1")));
        Settle(game);
        Assert.Equal((life, damage), (Life(game, P1), Damage(game, foe)));
    }

    [Theory]
    [InlineData("{W}", "2 damage that would be dealt to target creature", "Mine", 2, 19)]
    [InlineData("{U}", "cleric", "Cleric", 1, 20)]
    [InlineData("{U}", "cleric", "Wizard", 1, 20)]
    [InlineData("{U}", "cleric", "Mine", 0, 20)]
    public void Wandering_Mage_protects_a_creature(string mana, string text, string who, int prevented, int life)
    {
        var game = Start(new Do(who));
        var it = Play(game, "Wandering Mage", "{W}{U}{B}");
        var (goal, foe) = (Mine(game, 2, 9, who, type: who == "Mine" ? "Bear" : who), Foe(game));
        Pay(game, it, mana, text);
        Hit(game, foe, goal, 1);
        Hit(game, foe, goal, 3);
        Assert.Equal((4 - prevented, life), (Damage(game, goal), Life(game)));
    }

    [Theory]
    [InlineData("P0")]
    [InlineData("Jace Beleren")]
    public void Wandering_Mage_protects_a_player_or_planeswalker_for_a_counter(string who)
    {
        var game = Start(new Do($"{who}|Mine"));
        var it = Put(game, "Wandering Mage");
        var (mine, foe, jace) = (Mine(game), Foe(game), Put(game, "Jace Beleren"));
        Settle(game);
        var loyalty = Counters(game, jace, "loyalty");
        Pay(game, it, "{B}", "planeswalker");
        Assert.Equal(1, Counters(game, mine, "-1/-1"));
        Hit(game, foe, P0, 3);
        Hit(game, foe, jace, 2);
        Assert.Equal(who == "P0" ? (19, loyalty - 2) : (17, loyalty), (Life(game), Counters(game, jace, "loyalty")));
    }

    [Fact]
    public void Cinderhaze_Wretch_untaps_for_a_counter_and_works_in_your_turn()
    {
        var game = Start(new Do("P1"), new Do("Worst"));
        var it = Play(game, "Cinderhaze Wretch", "{4}{B}");
        var (best, worst) = (Hold(game, null, P1), Hold(game, Creature("Worst"), P1));
        Pay(game, it, "{T}", "discard");
        Assert.Equal("Hand,Graveyard", Zones(game, best, worst));
        Pay(game, it, "", "untap", settle: false);
        Assert.Equal((1, true), (Counters(game, it, "-1/-1"), Tapped(game, it)));
        Settle(game);
        Assert.Equal((false, "2/1"), (Tapped(game, it), PT(game, it)));
        Pay(game, it, "{T}", "discard");
        Assert.Equal(Zone.Graveyard, In(game, best));
        Ready(game, it);
        Next(game, P1);
        Assert.False(Offered(game, it, "{T}", "discard"));
    }

    [Fact]
    public void Bloodletter_Quill_costs_more_blood_each_time()
    {
        var game = Start();
        var it = Play(game, "Bloodletter Quill", "{3}");
        Pay(game, it, "{2}{T}", "draw");
        Assert.Equal((1, 1, 19), (Counters(game, it, "blood"), Hand(game), Life(game)));
        Pay(game, Ready(game, it), "{2}{T}", "draw");
        Assert.Equal((2, 2, 17), (Counters(game, it, "blood"), Hand(game), Life(game)));
        Pay(game, it, "{U}{B}", "remove");
        Assert.Equal(1, Counters(game, it, "blood"));
        Pay(game, Ready(game, it), "{2}{T}", "draw");
        Assert.Equal((2, 3, 15), (Counters(game, it, "blood"), Hand(game), Life(game)));
    }

    // ---- Siblings of what was mended --------------------------------------------------------------------------

    [Theory]
    [InlineData("Vhal, Candlekeep Researcher", Zone.Hand, false)]
    [InlineData("Vhal, Candlekeep Researcher", Zone.Graveyard, true)]
    [InlineData("Altar of the Lost", Zone.Hand, false)]
    [InlineData("Altar of the Lost", Zone.Graveyard, true)]
    public void Mana_that_asks_where_a_spell_is_cast_from(string source, Zone zone, bool castable)
    {
        var game = Start();
        Ready(game, Enter(game, source));
        var card = Put(game, zone == Zone.Hand ? "Divination" : "Deep Analysis", P0, zone);
        Put(game, "Island");
        if (zone == Zone.Hand) Put(game, "Island");
        game.Emit(new PriorityGiven(P0));
        Assert.Equal(castable, game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card));
    }

    [Fact]
    public void Shaun_and_Rebecca_mill_by_a_trigger_after_their_mana()
    {
        var game = Start();
        var it = Enter(game, "Shaun & Rebecca, Agents");
        Pay(game, it, "{T}", settle: false, left: 1);
        Assert.Equal((1, 0), (Pooled(game), Buried(game)));
        game.CheckStateAndTriggers();
        Assert.Equal((1, 0), (game.State.Stack.Count, Buried(game)));
        Settle(game);
        Assert.Equal(2, Buried(game));
    }

    [Theory]
    [InlineData("hand", 1)]
    [InlineData("board", 1)]
    [InlineData("theirs", 0)]
    [InlineData("none", 0)]
    public void Sarkhan_Dragon_Ascendant_makes_a_Treasure_for_a_Dragon_beheld(string dragon, int treasures)
    {
        var game = Start();
        if (dragon != "none")
            Put(game, Creature("Whelp", type: "Dragon"), dragon == "theirs" ? P1 : P0, dragon == "hand" ? Zone.Hand : Zone.Battlefield);
        Play(game, "Sarkhan, Dragon Ascendant", "{1}{R}");
        Assert.Equal(treasures, Tokens(game).Count);
    }

    [Fact]
    public void Devious_Cover_Up_shuffles_the_library_with_no_card_chosen()
    {
        var game = Start(new Do("Trick", few: true));
        var spell = Cast(game, Trick(), P1, settle: false);
        var dead = Bury(game);
        Cast(game, "Devious Cover-Up");
        Assert.Equal((Zone.Exile, Zone.Graveyard), (In(game, spell), In(game, dead)));
        Assert.True(Shuffled(game, P0));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void See_Beyond_shuffles_only_with_a_card_to_shuffle_in(bool card)
    {
        var game = Start();
        if (!card) Thin(game, 0);
        Cast(game, "See Beyond");
        Assert.Equal((card, card ? 1 : 0), (Shuffled(game, P0), Hand(game)));
    }
}
