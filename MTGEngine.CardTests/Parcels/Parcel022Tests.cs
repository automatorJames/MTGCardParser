namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 022: abilities with a name of their own before the dash (ability words and flavor words), on creatures of the crossover sets, and Opus.</summary>
public sealed class Parcel022Tests : CardPlay
{
    /// <summary>Answers as another does, and keeps the names offered at each choice of targets.</summary>
    sealed class Seen(IDecisionMaker by) : IDecisionMaker
    {
        public List<string> Offers { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseTargets { Candidates: var offered })
                Offers.Add(string.Join(",", offered.Select(x => x.IsPlayer ? "P" + x.Player.Value.Value : x.IsObject ? state.Object(x.Object.Value).Card.Name : "ability").Order()));
            return by.Decide(state, decision);
        }
    }

    static (Game Game, List<string> Offers) Watched(Do first, Do second = null)
    {
        var seen = new Seen(first);
        second ??= new Do();
        var game = Start(seen, second);
        _agents.AddOrUpdate(game, [first, second]);
        return (game, seen.Offers);
    }

    static ObjectId Held(Game game, CardDefinition card, PlayerId? owner = null) => Put(game, card, owner ?? P0, Zone.Hand);

    static ObjectId Dead(Game game, CardDefinition card, PlayerId? owner = null) => Put(game, card, owner ?? P0, Zone.Graveyard);

    static ObjectId Dead(Game game, string card, PlayerId? owner = null) => Dead(game, Named(card), owner);

    static void Many(int count, Action what)
    {
        for (var i = 0; i < count; i++) what();
    }

    static CardDefinition Relic(string name = "Relic", string cost = "{2}") => Thing(name, cost, "Artifact");

    static CardDefinition Charm(string name = "Charm", string cost = "{1}{W}") => Thing(name, cost, "Enchantment");

    static CardDefinition Trick(string cost = "{1}", string name = "Trick", string type = "Instant") => Thing(name, cost, type);

    static CardDefinition Robot(string name = "Robot", int power = 1, int toughness = 1) => Creature(name, power, toughness, "Construct", "{2}") with { Types = ["Artifact", "Creature"] };

    static CardDefinition With(string keyword, CardDefinition card) => card with { Keywords = [keyword] };

    static CardDefinition Legend(string name, int power = 2, int toughness = 2, string cost = "{1}{G}") => Creature(name, power, toughness, cost: cost) with { Supertypes = ["Legendary"] };

    static CardDefinition Token(CardDefinition card) => card with { IsToken = true };

    /// <summary>With flash, for the other player to cast in this turn.</summary>
    static CardDefinition Quick(CardDefinition card) => card with { Keywords = [.. card.Keywords, "Flash"] };

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static PlayerId Whose(Game game, ObjectId id) => game.State.Object(id).Controller;

    static int Buried(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Graveyard.Count;

    static string LastOf(Game game, PlayerId of) => game.State.Object(game.State.Player(of).Library[^1]).Card.Name;

    /// <summary>The tokens a player has, by their looks.</summary>
    static string Made(Game game, PlayerId? of = null) => string.Join(", ", Tokens(game, of).Select(x => x.Card.Name == "Treasure" || x.Card.Name == "Food" || x.Card.Name == "Clue" ? x.Card.Name : Looks(game, x.Id)));

    /// <summary>Casts a card from the hand for just this mana, all of which is spent.</summary>
    static ObjectId CastFor(Game game, CardDefinition card, string mana, PlayerId? by = null, bool settle = true)
    {
        var who = by ?? P0;
        var id = Held(game, card, who);
        Pool(game, mana, who);
        game.Emit(new PriorityGiven(who));
        game.Take(game.LegalActions(who).OfType<CastSpell>().First(x => x.Card == id), who);
        Assert.Equal(0, game.State.Player(who).Pool.Total);
        if (settle)
            Settle(game);
        return id;
    }

    static ObjectId CastFor(Game game, string card, string mana, PlayerId? by = null, bool settle = true) => CastFor(game, Named(card), mana, by, settle);

    /// <summary>Casts a card from where it lies.</summary>
    static void CastThere(Game game, ObjectId card, PlayerId? by = null)
    {
        Mana(game, 4, by);
        game.Emit(new PriorityGiven(by ?? P0));
        game.Take(game.LegalActions(by ?? P0).OfType<CastSpell>().First(x => x.Card == card), by ?? P0);
        Settle(game);
    }

    /// <summary>A permanent leaves the battlefield, or something like it happens.</summary>
    static void Happen(Game game, string what)
    {
        if (what == "nothing")
            return;
        if (what == "a land of mine went to a graveyard from the library")
        {
            Dead(game, "Forest");
            return;
        }
        var card = what.Contains("token") ? Token(Creature("Gone")) : what.Contains("relic") ? Relic("Gone") : Creature("Gone");
        var id = Put(game, card, what.StartsWith("my") ? P0 : P1);
        if (what.Contains("held by"))
            game.Emit(new ControlChanged(id, what.StartsWith("my") ? P1 : P0));
        game.MoveToZone(id, what.Contains("bounced") ? Zone.Hand : what.Contains("exiled") ? Zone.Exile : Zone.Graveyard);
        Settle(game);
    }

    /// <summary>Unearths a card for its cost: it has haste, and goes into exile at the next end step.</summary>
    static ObjectId Unearth(Game game, string card, string mana)
    {
        var it = Dead(game, card);
        Pay(game, it, mana);
        Assert.Equal((Zone.Battlefield, true), (In(game, it), Has(game, it, "Haste")));
        return it;
    }

    static void EndsUnearthed(Game game, ObjectId it)
    {
        Begin(game, Step.End);
        Assert.Equal(Zone.Exile, In(game, it));
    }

    // ---- What a creature does for the others ----

    [Fact]
    public void Cryptothrall_shields_the_other_artifact_creatures_of_its_player()
    {
        var (game, _) = Watched(new Do());
        var it = Play(game, "Cryptothrall", "{4}");
        var (robot, bear, relic, theirs) = (Put(game, Robot(), P0), Put(game, Bear, P0), Put(game, Relic(), P0), Put(game, Robot(), P1));
        Assert.Equal((true, false, false, false, false), (Has(game, robot, "Hexproof"), Has(game, it, "Hexproof"), Has(game, bear, "Hexproof"), Has(game, relic, "Hexproof"), Has(game, theirs, "Hexproof")));
        Dies(game, it);
        Assert.False(Has(game, robot, "Hexproof"));
    }

    [Fact]
    public void Cryptothrall_keeps_their_spells_off_a_robot()
    {
        var seen = new Seen(new Do("Robot"));
        var game = Start(new Do(), seen);
        Put(game, "Cryptothrall");
        var robot = Put(game, Robot(), P0);
        Cast(game, "Murder", P1);
        Assert.Equal(("Cryptothrall", Zone.Battlefield), (Assert.Single(seen.Offers), In(game, robot)));
    }

    [Fact]
    public void Deathleaper_gives_double_strike_to_what_entered_this_turn()
    {
        var game = Start();
        var old = Put(game, Bear, P0);
        Next(game, P1);
        Next(game, P0);
        var it = CastFor(game, "Deathleaper, Terror Weapon", "{2}{R}{G}");
        var (young, theirs) = (Put(game, Bear, P0), Put(game, Bear, P1));
        Assert.Equal((true, true, true, true, false, false), (Has(game, it, "Flash"), Has(game, it, "Haste"), Has(game, it, "DoubleStrike"), Has(game, young, "DoubleStrike"), Has(game, old, "DoubleStrike"), Has(game, theirs, "DoubleStrike")));
        Fight(game, [it, old]);
        Assert.Equal(12, Life(game, P1));
        Next(game, P1);
        Assert.False(Has(game, it, "DoubleStrike") || Has(game, young, "DoubleStrike"));
    }

    [Fact]
    public void Sphere_Grid_grows_who_hits_and_gives_reach_and_trample_to_the_grown()
    {
        var game = Start();
        Play(game, "Sphere Grid", "{1}{G}");
        var (hits, stays, theirs) = (Put(game, Bear, P0), Put(game, Bear, P0), Put(game, Bear, P1));
        Count(game, theirs, "+1/+1", 1);
        Assert.False(Has(game, hits, "Reach") || Has(game, hits, "Trample"));
        Fight(game, [hits]);
        Assert.Equal((1, "3/3", 0), (Counters(game, hits), PT(game, hits), Counters(game, stays)));
        Count(game, stays, "charge", 1);
        Assert.Equal((true, true, false, false, false), (Has(game, hits, "Reach"), Has(game, hits, "Trample"), Has(game, stays, "Reach"), Has(game, stays, "Trample"), Has(game, theirs, "Reach")));
    }

    [Theory]
    [InlineData("Spider", "3/3")]
    [InlineData("Boar", "3/3")]
    [InlineData("Bat", "3/3")]
    [InlineData("Bear", "3/3")]
    [InlineData("Bird", "3/3")]
    [InlineData("Cat", "3/3")]
    [InlineData("Dog", "3/3")]
    [InlineData("Frog", "3/3")]
    [InlineData("Jackal", "3/3")]
    [InlineData("Lizard", "3/3")]
    [InlineData("Mouse", "3/3")]
    [InlineData("Otter", "3/3")]
    [InlineData("Rabbit", "3/3")]
    [InlineData("Raccoon", "3/3")]
    [InlineData("Rat", "3/3")]
    [InlineData("Squirrel", "3/3")]
    [InlineData("Turtle", "3/3")]
    [InlineData("Wolf", "3/3")]
    [InlineData("Elephant", "2/2")]
    [InlineData("Hero", "2/2")]
    public void Spider_Ham_leads_the_other_animals(string type, string pt)
    {
        var game = Start();
        var it = Play(game, "Spider-Ham, Peter Porker", "{1}{G}");
        Assert.Equal("Food", Made(game));
        var (mine, theirs) = (Put(game, Creature("One", type: type), P0), Put(game, Creature("One", type: type), P1));
        Assert.Equal((pt, "2/2", "2/2"), (PT(game, mine), PT(game, theirs), PT(game, it)));
        var both = Put(game, Creature("Both") with { Subtypes = ["Spider", "Cat"] }, P0);
        Assert.Equal("3/3", PT(game, both));
        Use(game, Tokens(game)[0].Id);
        Assert.Equal(23, Life(game));
    }

    [Fact]
    public void Clamavus_doubles_the_counters_of_its_players_creatures()
    {
        var game = Start();
        var it = Play(game, "Clamavus", "{4}{G}");
        var (mine, none, theirs) = (Put(game, Bear, P0), Put(game, Bear, P0), Put(game, Bear, P1));
        foreach (var (id, count) in new[] { (it, 3), (mine, 1), (theirs, 2) }) Count(game, id, "+1/+1", count);
        Count(game, none, "charge", 2);
        Assert.Equal(("9/9", "4/4", "2/2", "4/4"), (PT(game, it), PT(game, mine), PT(game, none), PT(game, theirs)));
    }

    [Fact]
    public void MODOK_weakens_their_creatures()
    {
        var game = Start();
        var it = Play(game, "M.O.D.O.K.", "{3}{B}{B}");
        var (mine, theirs, small) = (Put(game, Bear, P0), Put(game, Bear, P1), Put(game, Creature("Small", 1, 1), P1));
        Settle(game);
        Assert.Equal(("2/2", "1/1", Zone.Graveyard, "2/2"), (PT(game, mine), PT(game, theirs), In(game, small), PT(game, it)));
        Assert.True(Has(game, it, "Flying") && Has(game, it, "Lifelink"));
    }

    [Theory]
    [InlineData("Test Bear", 1)]
    [InlineData("Forest", 0)]
    public void MODOK_connives_for_three_life_in_its_players_turn(string discarded, int counters)
    {
        var game = Start(new Do(discarded));
        var it = Put(game, "M.O.D.O.K.");
        var held = Held(game, Bear);
        Pay(game, it);
        Assert.Equal((17, counters, 1, 1), (Life(game), Counters(game, it), Hand(game), Buried(game)));
        Assert.Equal(discarded == "Forest", In(game, held) == Zone.Hand);
        game.Emit(new LifeChanged(P0, -15, "test"));
        Assert.False(Offered(game, it));
        game.Emit(new LifeChanged(P0, 1, "test"));
        Assert.True(Offered(game, it));
        Next(game, P1);
        Assert.False(Offered(game, it));
    }

    [Fact]
    public void Inquisitor_Greyfax_leads_and_hunts()
    {
        var (game, offers) = Watched(new Do("Foe"));
        var it = Play(game, "Inquisitor Greyfax", "{1}{W}{U}{B}");
        var (mine, foe) = (Put(game, Bear, P0), Put(game, Creature("Foe"), P1));
        Assert.Equal(("3/2", true, "3/3", true, "2/2", false), (PT(game, mine), Has(game, mine, "Vigilance"), PT(game, it), Has(game, it, "Vigilance"), PT(game, foe), Has(game, foe, "Vigilance")));
        Pay(game, it, "{1}{T}");
        Assert.Equal((true, "Clue", "Foe"), (Tapped(game, foe), Made(game), Assert.Single(offers)));
        Pay(game, Tokens(game)[0].Id, "{2}");
        Assert.Equal((1, ""), (Hand(game), Made(game)));
    }

    [Fact]
    public void Skorpekh_Lord_leads_the_other_artifact_creatures_and_is_unearthed()
    {
        var game = Start();
        var it = Play(game, "Skorpekh Lord", "{2}{B}");
        var (robot, bear, theirs) = (Put(game, Robot(), P0), Put(game, Bear, P0), Put(game, Robot(), P1));
        Assert.Equal(("2/1", true, "2/2", false, "1/1", false), (PT(game, robot), Has(game, robot, "Menace"), PT(game, bear), Has(game, bear, "Menace"), PT(game, theirs), Has(game, theirs, "Menace")));
        Assert.Equal(("3/2", true), (PT(game, it), Has(game, it, "Menace")));
        Dies(game, it);
        Assert.Equal("1/1", PT(game, robot));
        EndsUnearthed(game, Unearth(game, "Skorpekh Lord", "{2}{B}"));
    }

    [Fact]
    public void Kravens_power_is_the_greatest_mana_value_his_player_controls()
    {
        var game = Start();
        var it = Play(game, "Kraven, Proud Predator", "{1}{R}{G}");
        Put(game, Relic(cost: "{9}"), P1);
        Assert.Equal(("3/4", true), (PT(game, it), Has(game, it, "Vigilance")));
        var relic = Put(game, Relic(cost: "{5}{G}{G}"), P0);
        Put(game, Creature("Lesser", cost: "{4}"), P0);
        Assert.Equal("7/4", PT(game, it));
        Fight(game, [it]);
        Assert.Equal((13, false), (Life(game, P1), Tapped(game, it)));
        Dies(game, relic);
        Assert.Equal("4/4", PT(game, it));
        Assert.Equal(4, Now(game, Held(game, Named("Kraven, Proud Predator"))).Power);
    }

    [Fact]
    public void Red_XIII_brings_back_an_aura_or_equipment()
    {
        var (game, offers) = Watched(new Do("Bonesplitter"));
        var (axe, aura) = (Dead(game, "Bonesplitter"), Dead(game, "Pacifism"));
        Dead(game, "Sol Ring");
        Dead(game, "Glorious Anthem");
        Dead(game, "Pacifism", P1);
        var it = Play(game, "Red XIII, Proud Warrior", "{1}{R}{G}");
        Assert.Equal(("Hand,Graveyard", "Bonesplitter,Pacifism"), (Zones(game, axe, aura), Assert.Single(offers)));
        Assert.True(Has(game, it, "Vigilance") && Has(game, it, "Trample"));
    }

    [Theory]
    [InlineData("counter", true)]
    [InlineData("my Bonesplitter", true)]
    [InlineData("their Bonesplitter", true)]
    [InlineData("my Pacifism", true)]
    [InlineData("their Pacifism", false)]
    [InlineData("nothing", false)]
    public void Red_XIII_gives_modified_creatures_vigilance_and_trample(string how, bool gains)
    {
        var game = Start();
        Put(game, "Red XIII, Proud Warrior");
        var (mine, theirs) = (Put(game, Bear, P0), Put(game, Bear, P1));
        Count(game, theirs, "+1/+1", 1);
        if (how == "counter")
            Count(game, mine, "charge", 1);
        else if (how != "nothing")
            game.Emit(new Attached(Put(game, how.Split(' ')[1], how.StartsWith("my") ? P0 : P1), mine));
        Settle(game);
        Assert.Equal((gains, gains, false), (Has(game, mine, "Vigilance"), Has(game, mine, "Trample"), Has(game, theirs, "Trample")));
    }

    [Theory]
    [InlineData("Air-Cult Elemental", "{4}{U}{U}", "Foe", "Foe,Mine")]
    [InlineData("Air-Cult Elemental", "{4}{U}{U}", "Mine", "Foe,Mine")]
    public void Air_Cult_Elemental_returns_another_creature_to_its_owner(string card, string cost, string wanted, string offered)
    {
        var (game, offers) = Watched(new Do(wanted));
        var (mine, foe) = (Put(game, Creature("Mine"), P0), Put(game, Creature("Foe"), P1));
        Put(game, Relic(), P1);
        // What player 0 controls goes to the hand of player 1, who owns it.
        game.Emit(new ControlChanged(foe, P0));
        var it = Play(game, card, cost);
        Assert.Equal((offered, wanted == "Foe" ? "Battlefield,Hand,Battlefield" : "Hand,Battlefield,Battlefield"), (Assert.Single(offers), Zones(game, mine, foe, it)));
        Assert.Equal((wanted == "Foe" ? 1 : 0, wanted == "Mine" ? 1 : 0), (Hand(game, P1), Hand(game)));
        Assert.True(Has(game, it, "Flying"));
        // Alone it returns nobody, itself neither.
        game = Start();
        Assert.Equal(Zone.Battlefield, In(game, Play(game, card, cost)));
    }

    // ---- Graveyards ----

    [Theory]
    [InlineData(14, false)]
    [InlineData(15, true)]
    public void Case_of_the_Shifting_Visage_is_solved_by_fifteen_cards(int cards, bool solved)
    {
        var game = Start();
        Play(game, "Case of the Shifting Visage", "{1}{U}{U}");
        Many(cards, () => Dead(game, "Forest"));
        Cast(game, Bear);
        Assert.Equal("", Made(game));
        Begin(game, Step.End);
        Next(game, P1);
        Cast(game, Creature("Theirs"), P1);
        Next(game, P0);
        Cast(game, Creature("Doubled"));
        Cast(game, Legend("Legend"));
        Cast(game, Trick("{1}", type: "Sorcery"));
        Assert.Equal((solved ? 2 : 1, 1, 1, solved ? 1 : 0), (On(game, "Doubled"), On(game, "Legend"), On(game, "Theirs", P1), Tokens(game).Count));
    }

    [Fact]
    public void Case_of_the_Shifting_Visage_surveils_in_its_players_upkeep()
    {
        var game = Start();
        Put(game, "Case of the Shifting Visage");
        Next(game, P1, Step.Upkeep);
        Assert.Empty(game.Log.OfType<Scryed>());
        Next(game, P0, Step.Upkeep);
        var surveiled = Assert.Single(game.Log.OfType<Scryed>());
        Assert.Equal((true, 1), (surveiled.Surveil, surveiled.Top.Count + surveiled.Bottom.Count));
    }

    [Fact]
    public void Poxwalkers_rise_when_a_spell_is_cast_from_elsewhere_than_the_hand()
    {
        var game = Start();
        var it = Play(game, "Poxwalkers", "{2}{B}");
        Assert.True(Has(game, it, "Deathtouch"));
        Dies(game, it);
        var think = Cast(game, "Think Twice");
        Assert.Equal(Zone.Graveyard, In(game, it));
        CastThere(game, Dead(game, "Think Twice", P1), P1);
        Assert.Equal(Zone.Graveyard, In(game, it));
        CastThere(game, think);
        Assert.Equal((Zone.Battlefield, true, P0), (In(game, it), Tapped(game, it), Whose(game, it)));
    }

    [Fact]
    public void Exalted_Flamer_finds_a_spell_each_upkeep_and_burns()
    {
        var game = Start();
        Play(game, "Exalted Flamer of Tzeentch", "{2}{U}{R}");
        var (bolt, bear) = (Dead(game, Trick("{1}", type: "Sorcery")), Dead(game, Bear));
        Next(game, P1, Step.Upkeep);
        Assert.Equal(0, Hand(game));
        Cast(game, Trick(), P1);
        Assert.Equal((20, 20), (Life(game), Life(game, P1)));
        Next(game, P0, Step.Upkeep);
        Assert.Equal("Hand,Graveyard", Zones(game, bolt, bear));
        Begin(game, Step.Main1);
        CastThere(game, bolt);
        Cast(game, Relic());
        Assert.Equal((20, 19), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Exalted_Flamer_returns_one_card_left_to_chance()
    {
        var found = new HashSet<string>();
        for (var i = 0; i < 20; i++)
        {
            var (game, offers) = Watched(new Do("One"));
            var random = (GameRandom)typeof(Game).GetFields(Hidden).First(x => x.FieldType == typeof(GameRandom)).GetValue(game);
            Many(i, () => random.Next(20));
            Put(game, "Exalted Flamer of Tzeentch");
            foreach (var name in new[] { "One", "Two", "Three" }) Dead(game, Trick(name: name));
            Begin(game, Step.Upkeep);
            Assert.Empty(offers);
            found.Add(game.State.Object(Assert.Single(game.P0().Hand)).Card.Name);
        }
        Assert.True(found.Count > 1);
    }

    [Theory]
    [InlineData(3, false)]
    [InlineData(4, true)]
    public void Havi_is_indestructible_with_four_historic_cards_in_the_graveyard(int historic, bool safe)
    {
        var game = Start();
        var it = Play(game, "Havi, the All-Father", "{3}{R}{G}{W}");
        CardDefinition[] cards = [Relic(), Legend("Legend"), Thing("Saga", "{1}", "Enchantment") with { Subtypes = ["Saga"] }, Relic("Crown") with { Supertypes = ["Legendary"] }];
        foreach (var card in cards.TakeLast(historic)) Dead(game, card);
        foreach (var card in new[] { Bear, Charm(), Trick(), Named("Forest") }) Dead(game, card);
        Many(4, () => Dead(game, Relic(), P1));
        Assert.Equal(safe, Has(game, it, "Indestructible"));
        Cast(game, "Murder", P1);
        Assert.Equal(safe ? Zone.Battlefield : Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData("Four", "Three")]
    [InlineData("Havi, the All-Father", "Five,Three")]
    [InlineData("Plain", null)]
    [InlineData("Theirs", null)]
    public void Havi_brings_back_a_lesser_legend_when_a_legend_dies(string dies, string offered)
    {
        var (game, offers) = Watched(new Do("Three"));
        Put(game, "Havi, the All-Father");
        Put(game, Legend("Four", cost: "{3}{G}"), P0);
        Put(game, Creature("Plain", cost: "{9}"), P0);
        Put(game, Legend("Theirs", cost: "{9}"), P1);
        var (three, five) = (Dead(game, Legend("Three", cost: "{2}{G}")), Dead(game, Legend("Five", cost: "{4}{G}")));
        Dead(game, Creature("Nobody", cost: "{G}"));
        Dead(game, Relic("Crown", "{1}") with { Supertypes = ["Legendary"] });
        Dies(game, game.State.Battlefield.First(x => x.Card.Name == dies).Id);
        Assert.Equal((offered, offered is null ? "Graveyard,Graveyard" : "Battlefield,Graveyard"), (offers.LastOrDefault(), Zones(game, three, five)));
        Assert.Equal(offered is not null, Tapped(game, three));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Circle_of_the_Land_Druid_may_mill_four_and_finds_a_land_as_it_dies(bool mills)
    {
        var (game, offers) = Watched(new Do("Forest", yes: mills));
        var bear = Dead(game, Bear);
        var it = Play(game, "Circle of the Land Druid", "{1}{G}");
        Assert.Equal((mills ? 5 : 1, mills ? 36 : 40), (Buried(game), Library(game)));
        Dies(game, it);
        Assert.Equal((mills ? 1 : 0, Zone.Graveyard), (Hand(game), In(game, bear)));
        Assert.Equal(mills ? "Forest,Forest,Forest,Forest" : null, offers.LastOrDefault());
    }

    [Fact]
    public void Sefris_ventures_once_a_turn_for_creature_cards_put_into_the_graveyard()
    {
        var game = Start();
        Play(game, "Sefris of the Hidden Ways", "{W}{U}{B}");
        Dies(game, Put(game, Token(Bear), P0));
        Dead(game, "Forest");
        Dead(game, Bear, P1);
        Settle(game);
        Assert.Equal(0, game.P0().DungeonRoom);
        Dead(game, Bear);
        Dead(game, Bear);
        Settle(game);
        Assert.Equal(1, game.P0().DungeonRoom);
        Dies(game, Put(game, Bear, P0));
        Assert.Equal((1, 0), (game.P0().DungeonRoom, game.P1().DungeonRoom));
        Next(game, P1);
        Dies(game, Put(game, Bear, P0));
        Assert.Contains(game.P0().DungeonRoom, new[] { 2, 3 });
    }

    [Fact]
    public void Sefris_raises_a_creature_when_a_dungeon_is_completed()
    {
        var (game, offers) = Watched(new Do("Big"));
        Put(game, "Sefris of the Hidden Ways");
        game.Emit(new Ventured(P0, 5, Game.LostMineOfPhandelver));
        var big = Dead(game, Creature("Big", 7, 7));
        Dead(game, Relic());
        Dead(game, Creature("Theirs"), P1);
        Settle(game);
        Assert.Equal((1, Zone.Battlefield, "Big"), (game.P0().DungeonsCompleted, In(game, big), offers.Last()));
        Assert.Equal(P0, Whose(game, big));
    }

    // ---- Attacks and combat damage ----

    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    public void Vincent_grows_by_the_hits_of_his_friends_and_burns_no_one_twice(int counters)
    {
        var game = Start();
        var it = Play(game, "Vincent, Vengeful Atoner", "{2}{R}");
        Assert.True(Has(game, it, "Menace"));
        Count(game, it, "+1/+1", counters);
        var bear = Put(game, Bear, P0);
        Fight(game, [it, bear]);
        // The one opponent isn't "each other opponent".
        Assert.Equal((15 - counters, counters + 1), (Life(game, P1), Counters(game, it)));
        Fight(game, []);
        Assert.Equal(counters + 1, Counters(game, it));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Viv_Vision_draws_with_four_power(bool powered, int drawn)
    {
        var game = Start();
        var it = Play(game, "Viv Vision, Teen Synthezoid", "{3}");
        if (powered)
        {
            Pay(game, it, "{4}");
            Assert.Equal("4/4", PT(game, it));
            Assert.False(Offered(game, it, "{9}"));
        }
        Assert.True(Has(game, it, "Flying"));
        Fight(game, [it]);
        Assert.Equal((drawn, powered ? 16 : 18), (Hand(game), Life(game, P1)));
    }

    [Fact]
    public void Viv_Vision_powers_up_for_the_whole_cost_in_a_later_turn()
    {
        var game = Start();
        var it = Put(game, "Viv Vision, Teen Synthezoid");
        Next(game, P1);
        Next(game, P0);
        Pay(game, it, "{7}");
        Assert.Equal(2, Counters(game, it));
        Next(game, P1);
        Assert.False(Offered(game, it, "{9}"));
    }

    [Theory]
    [InlineData("Space Marine Scout", "{2}{W}", 1, 0, true, "Tundra")]
    [InlineData("Space Marine Scout", "{2}{W}", 1, 0, false, null)]
    [InlineData("Space Marine Scout", "{2}{W}", 1, 1, true, null)]
    [InlineData("Scouting Hawk", "{2}{W}", 1, 0, true, "Plains")]
    [InlineData("Scouting Hawk", "{2}{W}", 2, 2, true, null)]
    public void Behind_on_lands_a_plains_is_found(string card, string cost, int theirs, int mine, bool yes, string found)
    {
        var (game, _) = Watched(new Do("Tundra|Plains", yes: yes));
        var (tundra, plains) = (Put(game, "Tundra", zone: Zone.Library), Put(game, "Plains", zone: Zone.Library));
        Many(theirs, () => Put(game, "Mountain", P1));
        Many(mine, () => game.Emit(new Tapped(Put(game, "Mountain"))));
        var it = Play(game, card, cost);
        Assert.Equal((found == "Tundra" ? "Battlefield" : "Library") + (found == "Plains" ? ",Battlefield" : ",Library"), Zones(game, tundra, plains));
        if (found is not null)
            Assert.True(Tapped(game, found == "Tundra" ? tundra : plains));
        Assert.True(card == "Scouting Hawk" ? Has(game, it, "Flying") : Has(game, it, "FirstStrike") && Has(game, it, "Vigilance"));
    }

    [Theory]
    [InlineData(29, false)]
    [InlineData(30, true)]
    public void Knuckles_gathers_treasure_and_wins_with_thirty_artifacts(int artifacts, bool wins)
    {
        var game = Start();
        var it = Play(game, "Knuckles the Echidna", "{2}{R}{R}");
        Assert.True(Has(game, it, "DoubleStrike") && Has(game, it, "Trample") && Has(game, it, "Haste"));
        Fight(game, [it, Put(game, Bear, P0)]);
        Assert.Equal((14, "Treasure, Treasure"), (Life(game, P1), Made(game)));
        Many(5, () => Put(game, Relic(), P1));
        Many(artifacts - 2, () => Put(game, Relic(), P0));
        Next(game, P1, Step.Upkeep);
        Assert.False(game.State.Over);
        Next(game, P0, Step.Upkeep);
        Assert.Equal((wins, wins), (game.State.Over, game.State.Winner == P0));
    }

    // ---- What left or entered this turn ----

    [Theory]
    [InlineData("my creature died", true)]
    [InlineData("my creature bounced", true)]
    [InlineData("my creature exiled", true)]
    [InlineData("my token died", true)]
    [InlineData("my relic died", true)]
    [InlineData("their creature held by me died", true)]
    [InlineData("my creature held by them died", false)]
    [InlineData("their creature died", false)]
    [InlineData("a land of mine went to a graveyard from the library", false)]
    [InlineData("nothing", false)]
    public void Disappear_looks_back_for_a_permanent_that_left(string what, bool left)
    {
        foreach (var (card, cost, does) in new (string, string, Func<Game, ObjectId, bool>)[]
        {
            ("Lord Dregg, Insect Invader", "{3}{B}", (game, _) => Made(game) == "1/1 Black Creature Insect Warrior" && Has(game, Tokens(game)[0].Id, "Flying")),
            ("Insectoid Exterminator", "{2}{B}", (game, _) => game.Log.OfType<Scryed>().Count(x => !x.Surveil && x.Player == P0 && x.Top.Count + x.Bottom.Count == 1) == 1),
            ("Vrock", "{3}{B}{B}", (game, _) => (Life(game), Life(game, P1)) == (20, 17)),
            ("Michelangelo, Game Master", "{2}{G}", (game, it) => Counters(game, it) == 1),
        })
        {
            var game = Start();
            var it = Play(game, card, cost);
            Happen(game, what);
            Assert.False(does(game, it));
            Begin(game, Step.End);
            Assert.Equal((card, left), (card, does(game, it)));
            Assert.Equal(card != "Michelangelo, Game Master", Has(game, it, "Flying"));

            // Not in the other player's end step, nor for what left in an earlier turn.
            game = Start();
            it = Put(game, card);
            Next(game, P1);
            Happen(game, what);
            Begin(game, Step.End, P1);
            Next(game, P0, Step.End);
            Assert.False(does(game, it));
        }
    }

    [Fact]
    public void Lord_Dregg_eats_tokens_for_cards()
    {
        var game = Start(new Do("Token|Test Bear"));
        var it = Put(game, "Lord Dregg, Insect Invader");
        Put(game, Bear, P0);
        Put(game, Token(Creature("Token")), P1);
        Assert.False(Offered(game, it, "{3}{G}"));
        Put(game, Token(Creature("Token")), P0);
        Pay(game, it, "{3}{G}");
        Assert.Equal((1, 0, 1, 1), (Hand(game), On(game, "Token"), On(game, "Token", P1), On(game, "Test Bear")));
    }

    [Theory]
    [InlineData("my creature bounced", true)]
    [InlineData("my token died", true)]
    [InlineData("their creature died", false)]
    [InlineData("nothing", false)]
    public void Foot_Mystic_brings_a_ninja_when_something_left(string what, bool left)
    {
        var game = Start();
        Happen(game, what);
        var it = Play(game, "Foot Mystic", "{3}{B}");
        Assert.Equal((left ? "1/1 Black Creature Ninja" : "", true), (Made(game), Has(game, it, "Lifelink")));
    }

    [Theory]
    [InlineData("itself", 1)]
    [InlineData("mine", 1)]
    [InlineData("theirs", 0)]
    [InlineData("relic", 0)]
    public void Gargoyle_Flock_grows_after_a_creature_entered(string what, int tokens)
    {
        var game = Start();
        if (what == "itself")
            Assert.True(Has(game, Play(game, "Gargoyle Flock", "{2}{G}{U}"), "Flying"));
        else
        {
            Put(game, "Gargoyle Flock");
            Next(game, P1);
            Next(game, P0);
            Put(game, what == "relic" ? Relic() : Bear, what == "theirs" ? P1 : P0);
        }
        Begin(game, Step.End);
        Assert.Equal(tokens == 1 ? "1/1 Blue Creature Gargoyle Tyranid" : "", Made(game));
        Assert.All(Tokens(game), x => Assert.True(Has(game, x.Id, "Flying")));
        Next(game, P1);
        Put(game, Bear, P0);
        Begin(game, Step.End, P1);
        Assert.Equal(tokens, Tokens(game).Count);
    }

    [Theory]
    [InlineData("{4}", "Instant", "{4}", 1)]
    [InlineData("{3}", "Instant", "{3}", 0)]
    [InlineData("{4}", "Creature", "{4}", 0)]
    [InlineData("{3}", "Artifact", "{4}", 1)]
    public void Prompto_photographs_noncreature_spells_for_four_mana(string cost, string type, string paid, int treasures)
    {
        var game = Start();
        var it = Play(game, "Prompto Argentum", "{1}{R}");
        // The fourth mana of a spell that costs three is a tax.
        if (cost != paid)
            Put(game, "Thalia, Guardian of Thraben", P1);
        CastFor(game, Thing("Thing", cost, type), paid);
        Assert.Equal((treasures == 1 ? "Treasure" : "", true), (Made(game), Has(game, it, "Haste")));
    }

    [Theory]
    [InlineData(4, 0, 0, 4)]
    [InlineData(5, 0, 1, 5)]
    [InlineData(3, 2, 0, 5)]
    public void Termagant_Swarm_leaves_as_many_as_its_power(int x, int more, int drawn, int tokens)
    {
        var game = Start();
        var it = CastFor(game, "Termagant Swarm", $"{{{x}}}{{G}}");
        Assert.Equal(($"{x}/{x}", drawn), (PT(game, it), Hand(game)));
        Count(game, it, "+1/+1", more);
        Dies(game, it);
        Assert.Equal(string.Join(", ", Enumerable.Repeat("1/1 Green Creature Tyranid", tokens)), Made(game));
    }

    [Fact]
    public void Yes_Man_serves_whoever_asks_and_leaves_his_owner_soldiers()
    {
        var game = Start();
        var it = Play(game, "Yes Man, Personal Securitron", "{2}{W}");
        Pay(game, it, "{T}");
        Assert.Equal((P1, 2, 0, 1), (Whose(game, it), Hand(game), Hand(game, P1), Counters(game, it, "quest")));
        Next(game, P1);
        game.Emit(new Untapped(it));
        game.Emit(new SummoningSicknessCleared(P1));
        Pay(game, it, "{T}", by: P1);
        Assert.Equal((P0, 2, 2, 2), (Whose(game, it), Hand(game), Hand(game, P1), Counters(game, it, "quest")));
        game.Emit(new Untapped(it));
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.False(Offered(game, it));
        Next(game, P0);
        Pay(game, it, "{T}");
        Dies(game, it);
        Assert.Equal((string.Join(", ", Enumerable.Repeat("1/1 White Creature Soldier", 3)), 0), (Made(game), Tokens(game, P1).Count));
        Assert.All(Tokens(game), x => Assert.True(x.Tapped));
    }

    [Fact]
    public void Yes_Man_gone_before_he_is_handed_over_draws_nothing()
    {
        var game = Start();
        var it = Put(game, "Yes Man, Personal Securitron");
        Pay(game, it, "{T}", settle: false);
        game.MoveToZone(it, Zone.Hand);
        Settle(game);
        Assert.Equal((1, 0), (Hand(game), Tokens(game).Count));
    }

    [Theory]
    [InlineData("Sol Ring", "3/3 Colorless Artifact Creature Dragon", "C")]
    [InlineData("Forest", "3/3 Colorless Creature Land Dragon Forest", "G")]
    public void Astral_Dragon_copies_a_noncreature_permanent_as_dragons(string copied, string looks, string mana)
    {
        var (game, offers) = Watched(new Do(copied));
        Put(game, "Sol Ring", P1);
        Put(game, "Forest", P1);
        Put(game, Bear, P1);
        var it = Play(game, "Astral Dragon", "{6}{U}{U}");
        Assert.Equal((looks + ", " + looks, "Forest,Sol Ring", true), (Made(game), Assert.Single(offers), Has(game, it, "Flying")));
        Assert.All(Tokens(game), x => Assert.Equal((copied, true, mana), (x.Card.Name, Has(game, x.Id, "Flying"), TapsFor(game, x.Id))));
    }

    [Fact]
    public void Pink_Horror_burns_and_splits_into_blue_ones_that_burn()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Pink Horror", "{3}{U}{R}");
        Cast(game, Trick());
        Cast(game, Trick(), P1);
        Cast(game, Relic());
        Assert.Equal(18, Life(game, P1));
        Dies(game, it);
        Assert.Equal((2, "2/2 Blue Red Creature Demon Horror, 2/2 Blue Red Creature Demon Horror"), (On(game, "Blue Horror"), Made(game)));
        Cast(game, Trick(type: "Sorcery"));
        Assert.Equal(16, Life(game, P1));
        Cast(game, Trick(), P1);
        Assert.Equal(16, Life(game, P1));
    }

    [Fact]
    public void Tyranid_Harridan_breeds_gargoyles_when_tyranids_hit()
    {
        var game = Start();
        var it = Play(game, "Tyranid Harridan", "{4}{G}{U}");
        var (other, bear) = (Put(game, Creature("Other", type: "Tyranid"), P0), Put(game, Bear, P0));
        Fight(game, [bear]);
        Assert.Equal("", Made(game));
        game.Emit(new Untapped(bear));
        Fight(game, [it, other, bear]);
        Assert.Equal((10, "1/1 Blue Creature Gargoyle Tyranid, 1/1 Blue Creature Gargoyle Tyranid"), (Life(game, P1), Made(game)));
        Assert.All(Tokens(game), x => Assert.True(Has(game, x.Id, "Flying")));
        Assert.True(Has(game, it, "Flying"));
        CastFor(game, "Murder", "{1}{B}{B}", P1);
        Assert.Equal(Zone.Battlefield, In(game, it));
    }

    [Fact]
    public void Royal_Warden_brings_two_warriors_each_time_it_enters()
    {
        const string warriors = "2/2 Black Artifact Creature Necron Warrior, 2/2 Black Artifact Creature Necron Warrior";
        var game = Start();
        Play(game, "Royal Warden", "{3}{B}{B}");
        Assert.Equal(warriors, Made(game));
        Assert.All(Tokens(game), x => Assert.True(x.Tapped));
        game = Start();
        var it = Unearth(game, "Royal Warden", "{3}{B}");
        Assert.Equal(warriors, Made(game));
        EndsUnearthed(game, it);
    }

    [Fact]
    public void Night_Scythe_brings_its_crew()
    {
        var game = Start();
        var it = Play(game, "Night Scythe", "{3}");
        Assert.Equal(("2/2 Black Artifact Creature Necron Warrior", false), (Made(game), Tokens(game)[0].Tapped));
        Use(game, it, "crew");
        Assert.Equal((true, true, "3/1"), (Tokens(game)[0].Tapped, Has(game, it, "Flying"), PT(game, it)));
        Fight(game, [it]);
        Assert.Equal(17, Life(game, P1));
    }

    [Fact]
    public void Tervigon_spawns_as_many_as_the_damage_that_gets_through()
    {
        var game = Start();
        var it = CastFor(game, "Tervigon", "{5}{1}{G}");
        Assert.Equal(("5/5", 1), (PT(game, it), Hand(game)));
        var wall = Put(game, Creature("Wall", 0, 3), P1);
        game.Emit(new SummoningSicknessCleared(P0));
        Fight(game, [it], (wall, it));
        Assert.Equal((18, "1/1 Green Creature Tyranid, 1/1 Green Creature Tyranid"), (Life(game, P1), Made(game)));
    }

    // ---- Damage ----

    [Fact]
    public void Keeper_of_Secrets_hurts_by_the_mana_value_of_what_isnt_cast_from_the_hand()
    {
        var game = Start();
        var it = Play(game, "Keeper of Secrets", "{5}{R}");
        Assert.True(Has(game, it, "FirstStrike") && Has(game, it, "Haste"));
        var think = Cast(game, "Think Twice");
        Assert.Equal(20, Life(game, P1));
        CastThere(game, think);
        Assert.Equal((20, 18), (Life(game), Life(game, P1)));
        CastThere(game, Dead(game, "Think Twice", P1), P1);
        Assert.Equal((20, 18), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData(0, 18)]
    [InlineData(2, 16)]
    public void Noise_Marine_counts_the_spells_of_the_turn_the_cascaded_one_too(int before, int life)
    {
        var game = Start(new Do("P1"));
        Many(before, () => Cast(game, Trick()));
        Cast(game, Trick(), P1);
        var bear = Top(game, Bear);
        Play(game, "Noise Marine", "{4}{R}");
        Assert.Equal((Zone.Battlefield, life), (In(game, bear), Life(game, P1)));
    }

    [Theory]
    [InlineData("Foe", 20, 18)]
    [InlineData("Mine", 18, 20)]
    public void Shocker_hurts_a_creature_and_its_controller(string wanted, int mine, int theirs)
    {
        var (game, offers) = Watched(new Do(wanted));
        var (friend, foe) = (Put(game, Creature("Mine", 2, 3), P0), Put(game, Creature("Foe", 2, 3), P1));
        var it = Play(game, "Shocker, Unshakable", "{4}{R}{R}");
        Assert.Equal((mine, theirs, wanted == "Mine" ? 2 : 0, wanted == "Foe" ? 2 : 0), (Life(game), Life(game, P1), Damage(game, friend), Damage(game, foe)));
        Assert.Equal(("Foe,Mine,Shocker, Unshakable", true), (offers[0], Has(game, it, "FirstStrike")));
        Next(game, P1);
        Assert.False(Has(game, it, "FirstStrike"));
    }

    [Fact]
    public void Sanguinary_Priest_drinks_from_the_deaths_of_the_others()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Sanguinary Priest", "{3}{B}");
        Dies(game, Put(game, Bear, P1));
        Dies(game, Put(game, Relic(), P0));
        Assert.Equal((20, 20), (Life(game), Life(game, P1)));
        Dies(game, Put(game, Bear, P0));
        Assert.Equal((21, 19), (Life(game), Life(game, P1)));
        Dies(game, Put(game, Token(Bear), P0));
        Assert.Equal((22, 18), (Life(game), Life(game, P1)));
        Dies(game, it);
        Assert.Equal((22, 18), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData("{4}{G}", "Creature", 15)]
    [InlineData("{3}{G}", "Creature", 20)]
    [InlineData("{6}", "Artifact", 20)]
    public void Screamer_Killer_screams_at_great_creature_spells(string cost, string type, int life)
    {
        var game = Start(new Do("P1"));
        Assert.True(Has(game, Play(game, "Screamer-Killer", "{4}{R}"), "Trample"));
        Cast(game, Thing("Thing", cost, type));
        Cast(game, Quick(Creature("Theirs", cost: "{7}")), P1);
        Assert.Equal(life, Life(game, P1));
    }

    [Fact]
    public void Knight_Paladin_fires_as_it_enters_and_is_crewed()
    {
        var game = Start();
        var it = Play(game, "Knight Paladin", "{5}");
        Assert.Equal((20, 16), (Life(game), Life(game, P1)));
        var driver = Put(game, Creature("Driver", 1, 1), P0);
        Use(game, it, "crew");
        Assert.True(Tapped(game, driver) && Has(game, it, "Trample"));
        Fight(game, [it]);
        Assert.Equal(10, Life(game, P1));
    }

    [Fact]
    public void Amarant_Coral_must_attack_and_hurts_the_one_opponent_once()
    {
        var game = Start();
        var it = Play(game, "Amarant Coral", "{2}{R}{G}");
        Fight(game, []);
        Assert.Equal((15, 20, true, true), (Life(game, P1), Life(game), Tapped(game, it), Has(game, it, "Trample")));
    }

    [Theory]
    [InlineData(3, 0)]
    [InlineData(5, 1)]
    public void Zoanthrope_blasts_for_x(int x, int drawn)
    {
        var game = Start(new Do("P1"));
        var it = CastFor(game, "Zoanthrope", $"{{{x}}}{{U}}{{R}}");
        Assert.Equal(($"{x}/{x}", 20 - x, drawn, true), (PT(game, it), Life(game, P1), Hand(game), Has(game, it, "Flying")));
        var second = Start(new Do("P1"), new Do("Zoanthrope"));
        it = Put(second, "Zoanthrope", P0, Zone.Hand);
        Pool(second, "{9}{U}{R}");
        CastThere(second, it);
        CastFor(second, "Murder", "{1}{B}{B}", P1);
        Assert.Equal(Zone.Battlefield, In(second, it));
    }

    [Theory]
    [InlineData(2, 0)]
    [InlineData(5, 1)]
    public void Exocrine_shells_everyone_but_itself(int x, int drawn)
    {
        var game = Start();
        var (mine, foe) = (Put(game, Creature("Mine", 1, 9), P0), Put(game, Creature("Foe", 1, 9), P1));
        var it = CastFor(game, "Exocrine", $"{{{x}}}{{2}}{{R}}");
        Assert.Equal(($"{2 + x}/{2 + x}", 0, x, x), (PT(game, it), Damage(game, it), Damage(game, mine), Damage(game, foe)));
        Assert.Equal((20 - x, 20 - x, drawn), (Life(game), Life(game, P1), Hand(game)));
    }

    [Fact]
    public void Manticore_kills_a_hurt_creature_of_theirs()
    {
        var (game, offers) = Watched(new Do("Whole|Hurt"));
        var (hurt, whole, mine) = (Put(game, Creature("Hurt", 4, 4), P1), Put(game, Creature("Whole"), P1), Put(game, Creature("Mine", 4, 4), P0));
        Hit(game, mine, hurt, 1);
        Hit(game, hurt, mine, 1);
        var it = Play(game, "Manticore", "{3}{B}");
        Assert.Equal(("Graveyard,Battlefield,Battlefield", "Hurt"), (Zones(game, hurt, whole, mine), Assert.Single(offers)));
        Assert.True(Has(game, it, "Flash") && Has(game, it, "Flying"));
        // Damage of the turn before doesn't count.
        game = Start();
        hurt = Put(game, Creature("Hurt", 4, 4), P1);
        Hit(game, hurt, hurt, 1);
        Next(game, P1);
        Cast(game, "Manticore");
        Assert.Equal(Zone.Battlefield, In(game, hurt));
    }

    [Theory]
    [InlineData("Relic")]
    [InlineData("Charm")]
    public void Aberrant_smashes_an_artifact_or_enchantment_of_the_player_it_hits(string wanted)
    {
        var (game, offers) = Watched(new Do(wanted));
        var (relic, charm, mine) = (Put(game, Relic(), P1), Put(game, Charm(), P1), Put(game, Relic(), P0));
        Put(game, Bear, P1);
        var it = CastFor(game, "Aberrant", "{6}{G}");
        Assert.Equal(("5/5", 1, true), (PT(game, it), Hand(game), Has(game, it, "Trample")));
        game.Emit(new SummoningSicknessCleared(P0));
        Fight(game, [it]);
        Assert.Equal(("Charm,Relic", wanted == "Relic" ? "Graveyard,Battlefield,Battlefield" : "Battlefield,Graveyard,Battlefield"), (Assert.Single(offers), Zones(game, relic, charm, mine)));
    }

    [Theory]
    [InlineData("Unsummon", true)]
    [InlineData("Unsummon", false)]
    public void Black_Bolt_answers_who_aims_at_him(string spell, bool theirs)
    {
        const string bolt = "Black Bolt, Inhuman King";
        var first = new Do(bolt + "|Relic|Plains");
        var seen = new Seen(first);
        var game = Start(seen, new Do(bolt));
        var it = Play(game, bolt, "{2}{W}{U}");
        Assert.True(Has(game, it, "Flying"));
        var (relic, mine) = (Put(game, Relic(), P1), Put(game, Relic("Mine"), P0));
        Put(game, "Plains", P1);
        Cast(game, Trick());
        Assert.Equal("5/5", PT(game, it));
        Cast(game, Relic("Second"));
        Assert.Equal("7/7", PT(game, it));
        Cast(game, spell, theirs ? P1 : P0);
        Assert.Equal((Zone.Hand, theirs ? "Graveyard,Battlefield" : "Battlefield,Battlefield"), (In(game, it), Zones(game, relic, mine)));
        Assert.Equal(theirs ? "Relic" : bolt, seen.Offers.Last());
    }

    [Theory]
    [InlineData("Relic")]
    [InlineData("Charm")]
    public void Myconid_Spore_Tender_destroys_an_artifact_or_enchantment(string wanted)
    {
        var (game, offers) = Watched(new Do(wanted));
        Put(game, Relic(), P1);
        Put(game, Charm(), P0);
        Put(game, Bear, P1);
        Play(game, "Myconid Spore Tender", "{3}{G}");
        Assert.Equal(("Charm,Relic", wanted == "Relic" ? 0 : 1, wanted == "Relic" ? 1 : 0), (Assert.Single(offers), On(game, "Relic", P1), On(game, "Charm")));
    }

    // ---- Cards ----

    [Fact]
    public void Vanguard_Suppressor_comes_as_a_squad_and_draws()
    {
        var game = Start();
        var it = CastFor(game, "Vanguard Suppressor", "{7}{U}");
        Assert.Equal((3, 2, true), (On(game, "Vanguard Suppressor"), Tokens(game).Count, Has(game, it, "Flying")));
        game.Emit(new SummoningSicknessCleared(P0));
        Fight(game, [it, Tokens(game)[0].Id]);
        Assert.Equal((14, 2, 0), (Life(game, P1), Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Graha_Tia_draws_once_a_turn_for_the_dead()
    {
        var game = Start();
        var it = Play(game, "G'raha Tia", "{4}{W}");
        Assert.True(Has(game, it, "Reach"));
        Dies(game, Put(game, Bear, P1));
        Dies(game, Put(game, Charm(), P0));
        Assert.Equal(0, Hand(game));
        Dies(game, Put(game, Relic(), P0));
        Assert.Equal(1, Hand(game));
        Dies(game, Put(game, Bear, P0));
        Assert.Equal(1, Hand(game));
        Next(game, P1);
        Dies(game, Put(game, Bear, P0));
        Assert.Equal(2, Hand(game));
        Next(game, P0);
        Dies(game, it);
        Assert.Equal(2, Hand(game));
    }

    [Fact]
    public void The_Swarmlord_draws_when_a_creature_with_a_counter_dies()
    {
        var game = Start();
        var it = Play(game, "The Swarmlord", "{3}{G}{U}{R}");
        Assert.Equal((0, "5/5"), (Counters(game, it), PT(game, it)));
        Dies(game, Put(game, Bear, P0));
        var theirs = Put(game, Bear, P1);
        Count(game, theirs, "+1/+1", 1);
        Dies(game, theirs);
        Assert.Equal(0, Hand(game));
        var mine = Put(game, Bear, P0);
        Count(game, mine, "charge", 1);
        Dies(game, mine);
        Assert.Equal(1, Hand(game));
        Count(game, it, "+1/+1", 1);
        Dies(game, it);
        Assert.Equal(2, Hand(game));
    }

    [Fact]
    public void Marneus_Calgar_draws_once_for_the_tokens_that_enter_together()
    {
        var game = Start();
        var it = Play(game, "Marneus Calgar", "{2}{W}{U}{B}");
        Assert.True(Has(game, it, "DoubleStrike"));
        Pay(game, it, "{6}");
        Assert.Equal((1, "2/2 White Creature Astartes Warrior, 2/2 White Creature Astartes Warrior"), (Hand(game), Made(game)));
        Assert.All(Tokens(game), x => Assert.True(Has(game, x.Id, "Vigilance")));
        Cast(game, "Raise the Alarm", P1);
        Cast(game, Bear);
        Assert.Equal(1, Hand(game));
    }

    [Fact]
    public void Canoptek_Spyder_draws_for_artifact_creatures_and_vehicles()
    {
        var game = Start();
        var it = Play(game, "Canoptek Spyder", "{5}");
        Assert.Equal((0, true), (Hand(game), Has(game, it, "Flying")));
        Cast(game, Robot());
        Assert.Equal(1, Hand(game));
        Cast(game, "Smuggler's Copter");
        Assert.Equal(2, Hand(game));
        Cast(game, Relic());
        Cast(game, Bear);
        Cast(game, Quick(Robot()), P1);
        Put(game, Token(Robot()), P0);
        Settle(game);
        Assert.Equal(2, Hand(game));
    }

    [Fact]
    public void Lord_of_Change_draws_three()
    {
        var game = Start();
        var it = Play(game, "Lord of Change", "{6}{U}");
        Assert.Equal((3, 0, true), (Hand(game), Hand(game, P1), Has(game, it, "Flying")));
        CastFor(game, "Murder", "{1}{B}{B}", P1);
        Assert.Equal(Zone.Battlefield, In(game, it));
    }

    [Fact]
    public void Alphinaud_finds_Alisaie_and_draws_for_the_second_spell_of_a_turn()
    {
        var game = Start(new Do("P0"));
        var sister = Put(game, "Alisaie Leveilleur", zone: Zone.Library);
        var it = Play(game, "Alphinaud Leveilleur", "{3}{U}");
        Assert.Equal((Zone.Hand, 1, true), (In(game, sister), Hand(game), Has(game, it, "Vigilance")));
        Cast(game, Trick(), P1);
        Assert.Equal(1, Hand(game));
        Cast(game, Trick());
        Assert.Equal(2, Hand(game));
        Cast(game, Trick());
        Assert.Equal(2, Hand(game));
        Next(game, P1);
        Cast(game, Trick());
        Assert.Equal(2, Hand(game));
        Cast(game, Trick());
        Assert.Equal((3, 0), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Sergeant_John_Benton_shares_cards_with_the_player_he_hits()
    {
        var game = Start();
        var it = Play(game, "Sergeant John Benton", "{1}{G}{W}");
        Count(game, it, "+1/+1", 1);
        Fight(game, [it]);
        Assert.Equal((17, 3, 3), (Life(game, P1), Hand(game), Hand(game, P1)));
        Assert.True(Has(game, it, "Trample") && Has(game, it, "Haste"));
    }

    [Fact]
    public void Canoptek_Tomb_Sentinel_exiles_when_it_comes_from_a_graveyard()
    {
        var (game, offers) = Watched(new Do("Relic"));
        var relic = Put(game, Relic(), P1);
        Put(game, "Plains", P1);
        var it = Play(game, "Canoptek Tomb Sentinel", "{4}");
        Assert.Equal((Zone.Battlefield, 0, true), (In(game, relic), offers.Count, Has(game, it, "Vigilance")));
        Dies(game, it);
        it = Unearth(game, "Canoptek Tomb Sentinel", "{7}");
        Assert.Equal((Zone.Exile, "Canoptek Tomb Sentinel,Relic"), (In(game, relic), offers.Last()));
        EndsUnearthed(game, it);
        Assert.Equal(Zone.Exile, In(game, relic));
    }

    [Theory]
    [InlineData("dies")]
    [InlineData("taken")]
    [InlineData("gone before")]
    public void Mind_Flayer_dominates_for_as_long_as_it_is_controlled(string what)
    {
        var game = Start(new Do("Foe"), new Do("Mind Flayer"));
        var foe = Put(game, Creature("Foe"), P1);
        var it = CastFor(game, "Mind Flayer", "{3}{U}{U}", settle: false);
        ResolveTop(game);
        if (what == "gone before")
        {
            game.MoveToZone(it, Zone.Graveyard);
            Settle(game);
            Assert.Equal(P1, Whose(game, foe));
            return;
        }
        Settle(game);
        Assert.Equal(P0, Whose(game, foe));
        Next(game, P1);
        Assert.Equal(P0, Whose(game, foe));
        if (what == "dies")
            Dies(game, it);
        else
        {
            Cast(game, "Act of Treason", P1);
            Assert.Equal(P1, Whose(game, it));
        }
        Assert.Equal(P1, Whose(game, foe));
        Next(game, P0);
        Assert.Equal((P1, what == "dies" ? Zone.Graveyard : Zone.Battlefield), (Whose(game, foe), In(game, it)));
    }

    [Fact]
    public void Christine_Chapel_heals_by_the_names_of_lands_and_grows_once_each_time()
    {
        var game = Start();
        foreach (var land in new[] { "Forest", "Forest", "Plains", "Snow-Covered Plains" }) game.Emit(new Tapped(Put(game, land)));
        Put(game, "Mountain", P1);
        var it = Play(game, "Christine Chapel, Combat Medic", "{3}{G}");
        Assert.Equal((23, 2), (Life(game), Counters(game, it)));
        Put(game, "Christine Chapel, Combat Medic", P1);
        Settle(game);
        Assert.Equal((21, 2), (Life(game, P1), Counters(game, it)));
    }

    [Theory]
    [InlineData("Forest", 1, 0, Zone.Hand)]
    [InlineData("Test Bear", 0, 1, null)]
    public void Astrid_Peth_explores_for_each_food_or_clue_she_loses(string top, int hand, int counters, Zone? to)
    {
        var game = Start();
        var it = Play(game, "Astrid Peth", "{1}{W}");
        Assert.Equal("Food", Made(game));
        Fight(game, [it]);
        Assert.Equal("Food, Food", Made(game));
        var card = Top(game, top == "Forest" ? Named(top) : Bear);
        Pay(game, Tokens(game)[0].Id, "{2}{T}");
        Assert.Equal((23, hand, counters), (Life(game), Hand(game), Counters(game, it)));
        if (to is { } zone)
            Assert.Equal(zone, In(game, card));
        else
            Assert.Contains(In(game, card), new[] { Zone.Library, Zone.Graveyard });
        // A clue counts too, a treasure doesn't.
        game.CreateToken(new TokenSpec(Predefined: "Treasure"), P0);
        var treasure = Tokens(game).Last().Id;
        Top(game, Bear);
        game.Emit(new Sacrificed(P0, treasure));
        game.MoveToZone(treasure, Zone.Graveyard);
        Settle(game);
        Assert.Equal(counters, Counters(game, it));
        Put(game, Bear, P1);
        Combat(game, Step.Main2, []);
        Cast(game, "Press for Answers");
        Top(game, Bear);
        Pay(game, Tokens(game).Last().Id, "{2}");
        Assert.Equal(counters + 1, Counters(game, it));
    }

    [Theory]
    [InlineData("Add", 4, 3)]
    [InlineData("Remove", 2, 1)]
    public void Time_Beetle_slips_past_the_strong_and_travels_in_time(string says, int suspended, int time)
    {
        var game = Start(new Do("Foe", says: says));
        Put(game, Creature("Foe"), P1);
        var card = Cast(game, "Suspended Sentence");
        Assert.Equal((Zone.Exile, 3), (In(game, card), Counters(game, card, "time")));
        var (mine, theirs, none, big, small) = (Put(game, Bear, P0), Put(game, Bear, P1), Put(game, Bear, P0), Put(game, Creature("Big", 2, 2), P1), Put(game, Creature("Small", 1, 1), P1));
        Count(game, mine, "time", 2);
        Count(game, theirs, "time", 2);
        var before = Life(game, P1);
        var it = Play(game, "Time Beetle", "{1}{U}");
        Fight(game, [it], (big, it));
        Assert.Equal((before - 1, suspended, time, 2, 0), (Life(game, P1), Counters(game, card, "time"), Counters(game, mine, "time"), Counters(game, theirs, "time"), Counters(game, none, "time")));
        game.Emit(new Untapped(it));
        Combat(game, Step.Main2, []);
        Fight(game, [it], (small, it));
        Assert.Equal(before - 1, Life(game, P1));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Green_Dragons_breath_kills_what_is_hurt_until_end_of_turn(bool stays)
    {
        var game = Start();
        var (foe, other, mine) = (Put(game, Creature("Foe", 1, 9), P1), Put(game, Creature("Other", 1, 9), P1), Put(game, Creature("Mine", 1, 9), P0));
        var it = Play(game, "Green Dragon", "{4}{G}{G}");
        Assert.True(Has(game, it, "Flying"));
        if (!stays) Dies(game, it);
        var late = Put(game, Creature("Late", 1, 9), P1);
        foreach (var id in new[] { foe, mine, late }) Hit(game, mine, id, 1);
        Assert.Equal("Graveyard,Battlefield,Battlefield,Graveyard", Zones(game, foe, other, mine, late));
        Next(game, P1);
        Hit(game, mine, other, 1);
        Assert.Equal(Zone.Battlefield, In(game, other));
    }

    [Fact]
    public void Belakor_draws_by_the_demons_and_the_next_demon_strikes()
    {
        var game = Start(new Do("P1"));
        Put(game, Creature("Imp", type: "Demon"), P0);
        Put(game, Creature("Theirs", type: "Demon"), P1);
        Put(game, Bear, P0);
        var it = Play(game, "Be'lakor, the Dark Master", "{3}{U}{B}{R}");
        Assert.Equal((2, 18, 20, true), (Hand(game), Life(game), Life(game, P1), Has(game, it, "Flying")));
        // The demon that entered deals the damage: its lifelink counts.
        Cast(game, With("Lifelink", Creature("Fiend", 5, 5, "Demon")));
        Assert.Equal((23, 15, 2), (Life(game), Life(game, P1), Hand(game)));
        Cast(game, Creature("Bearish", 4, 4));
        Cast(game, Quick(Creature("Theirs", 4, 4, "Demon")), P1);
        Assert.Equal((23, 15), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    public void Epistolary_Librarian_casts_a_spell_as_cheap_as_the_attack_is_great(int attackers, bool cast)
    {
        var (game, offers) = Watched(new Do("Three|Two"));
        var it = Play(game, "Epistolary Librarian", "{2}{W}{U}");
        var (bear, home) = (Put(game, Bear, P0), Put(game, Bear, P0));
        var (two, three) = (Held(game, Relic("Two", "{1}{B}")), Held(game, Relic("Three", "{3}")));
        Pool(game, "");
        Fight(game, attackers == 1 ? [it] : [it, bear]);
        Assert.Equal((cast ? "Battlefield,Hand" : "Hand,Hand", false), (Zones(game, two, three), Tapped(game, home)));
        Assert.DoesNotContain(offers, x => x.Contains("Three"));
    }

    [Fact]
    public void Cloud_of_Darkness_drains_by_the_permanent_cards_in_the_graveyard()
    {
        var (game, offers) = Watched(new Do("Foe"));
        var foe = Put(game, Creature("Foe", 5, 5), P1);
        foreach (var card in new[] { Bear, Named("Forest"), Relic(), Trick(), Trick(type: "Sorcery") }) Dead(game, card);
        Dead(game, Bear, P1);
        var it = Play(game, "Cloud of Darkness", "{2}{B}{G}{G}");
        Assert.Equal(("2/2", "Foe", true), (PT(game, foe), Assert.Single(offers), Has(game, it, "Flying")));
        Dead(game, Bear);
        Assert.Equal("2/2", PT(game, foe));
        Next(game, P1);
        Assert.Equal("5/5", PT(game, foe));
    }

    [Theory]
    [InlineData(true, "None,Three")]
    [InlineData(false, "None")]
    public void Celestine_raises_as_much_as_she_healed(bool healed, string offered)
    {
        var (game, offers) = Watched(new Do("Three|None"));
        var it = Play(game, "Celestine, the Living Saint", "{4}{W}");
        Assert.True(Has(game, it, "Flying") && Has(game, it, "Lifelink"));
        foreach (var (name, cost) in new[] { ("Three", "{2}{W}"), ("Four", "{4}"), ("None", "{0}") }) Dead(game, Creature(name, cost: cost));
        Dead(game, Relic());
        if (healed)
        {
            Fight(game, [it]);
            game.Emit(new LifeChanged(P0, -9, "test"));
        }
        Next(game, P1, Step.Main1);
        Assert.Empty(offers);
        Next(game, P0);
        game.Emit(new Untapped(it));
        if (healed)
            Fight(game, [it]);
        Begin(game, Step.End);
        Assert.Equal((offered, 1, 0), (Assert.Single(offers), On(game, healed ? "Three" : "None"), On(game, "Four")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Saavik_strikes_by_the_types_of_those_who_arent_borg(bool attacking)
    {
        var (game, offers) = Watched(new Do("Foe"));
        var (foe, home) = (Put(game, Creature("Foe", 2, 9), P1), Put(game, Creature("Home", 2, 9), P1));
        Put(game, Creature("Drone") with { Subtypes = ["Borg", "Pirate"] }, P0);
        Put(game, Creature("Both") with { Subtypes = ["Advisor", "Bear"] }, P0);
        Put(game, Creature("Theirs", type: "Elf"), P1);
        var mine = Put(game, Bear, P0);
        (ObjectId, ObjectId)[] blocks = attacking ? [] : [(foe, mine)];
        ObjectId[] attackers = attacking ? [foe] : [mine];
        if (attacking) Next(game, P1);
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers }) Combat(game, step, attackers, blocks);
        var it = CastFor(game, "Saavik, Stoic Student", "{4}{W}");
        // Vulcan, Advisor and Bear.
        Assert.Equal((3, 0, "Foe", true), (Damage(game, foe), Damage(game, home), Assert.Single(offers), Has(game, it, "Flash")));
    }

    [Theory]
    [InlineData(0, 19)]
    [InlineData(1, 15)]
    [InlineData(2, 10)]
    public void Vicious_Battlerager_takes_the_initiative_and_punishes_blockers(int blockers, int life)
    {
        var game = Start();
        var it = Play(game, "Vicious Battlerager", "{3}{B}");
        Assert.Equal((P0, 1), (game.State.Initiative, game.P0().DungeonRoom));
        var foes = new[] { Put(game, Bear, P1), Put(game, Bear, P1) };
        Fight(game, [it], [.. foes.Take(blockers).Select(x => (x, it))]);
        Assert.Equal((20, life), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Assault_Intercessor_makes_them_pay_for_their_dead()
    {
        var game = Start();
        var it = Play(game, "Assault Intercessor", "{1}{W}{B}");
        Assert.True(Has(game, it, "FirstStrike") && Has(game, it, "Menace"));
        Dies(game, Put(game, Bear, P0));
        Dies(game, Put(game, Relic(), P1));
        Assert.Equal((20, 20), (Life(game), Life(game, P1)));
        Dies(game, Put(game, Bear, P1));
        // One that player 0 owns and player 1 controls.
        var lent = Put(game, Bear, P0);
        game.Emit(new ControlChanged(lent, P1));
        Dies(game, lent);
        Assert.Equal((20, 16), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData("Massacre Wurm", 0, 2)]
    [InlineData("Sardian Avenger", 0, 1)]
    [InlineData("Liability", 1, 0)]
    public void A_borrowed_permanent_dies_at_the_cost_of_who_controlled_it_or_of_whose_graveyard_it_is(string card, int mine, int theirs)
    {
        var game = Start();
        Put(game, card);
        var lent = Put(game, Robot("Lent", 9, 9), P0);
        game.Emit(new ControlChanged(lent, P1));
        Dies(game, lent);
        Assert.Equal((20 - mine, 20 - theirs), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Flayed_One_mills_three()
    {
        var game = Start();
        var it = Play(game, "Flayed One", "{2}{B}");
        Assert.Equal((3, 37, 0, true), (Buried(game), Library(game), Buried(game, P1), Has(game, it, "Lifelink")));
    }

    [Fact]
    public void Rescuer_Chwinga_may_bring_another_permanent_home()
    {
        var (game, offers) = Watched(new Do("Theirs|Lent"));
        var lent = Put(game, Relic("Lent"), P1);
        game.Emit(new ControlChanged(lent, P0));
        var theirs = Put(game, Relic("Theirs"), P1);
        Put(game, Relic("Own"), P0);
        var it = Play(game, "Rescuer Chwinga", "{1}{W}");
        Assert.True(Has(game, it, "Flash"));
        Assert.Equal(("Hand,Battlefield,Battlefield", 1), (Zones(game, lent, theirs, it), Hand(game, P1)));
        Assert.Equal("Lent,Own", offers.Last());
    }

    [Fact]
    public void Rescuer_Chwinga_may_leave_things_as_they_are()
    {
        var game = Start(new Do("nothing", yes: false));
        var relic = Put(game, Relic(), P0);
        Play(game, "Rescuer Chwinga", "{1}{W}");
        Assert.Equal(Zone.Battlefield, In(game, relic));
    }

    [Fact]
    public void Seifer_doubles_the_lone_attacker()
    {
        var game = Start();
        var it = Put(game, "Seifer Almasy");
        var (bear, other) = (Put(game, Bear, P0), Put(game, Bear, P0));
        Combat(game, Step.BeginCombat, [bear, other]);
        Combat(game, Step.DeclareAttackers, [bear, other]);
        Assert.False(Has(game, bear, "DoubleStrike") || Has(game, other, "DoubleStrike"));
        game.Emit(new CombatEnded());
        game.Emit(new Untapped(bear));
        Combat(game, Step.Main2, []);
        Fight(game, [bear]);
        Assert.Equal((16, true, false), (Life(game, P1), Has(game, bear, "DoubleStrike"), Has(game, it, "DoubleStrike")));
        Next(game, P1);
        Assert.False(Has(game, bear, "DoubleStrike"));
        Fight(game, [Put(game, Bear, P1)]);
        Assert.Equal(18, Life(game));
    }

    [Fact]
    public void Seifer_casts_spells_from_the_graveyard_and_exiles_them()
    {
        var (game, offers) = Watched(new Do("Dear|Lightning Bolt|P1"));
        var it = Play(game, "Seifer Almasy", "{3}{R}");
        var (bolt, dear) = (Dead(game, "Lightning Bolt"), Dead(game, Trick("{4}", "Dear")));
        Dead(game, Bear);
        Dead(game, Trick(name: "Theirs"), P1);
        Pool(game, "");
        Combat(game, Step.BeginCombat, [it]);
        Fight(game, [it]);
        // Three twice, and the bolt.
        Assert.Equal((11, "Exile,Graveyard", "Lightning Bolt"), (Life(game, P1), Zones(game, bolt, dear), offers[0]));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Moon_Blessed_Cleric_puts_an_enchantment_on_top(bool yes)
    {
        var (game, offers) = Watched(new Do("Charm", yes: yes, few: !yes));
        var charm = Put(game, Charm(), P0, Zone.Library);
        Put(game, Relic(), P0, Zone.Library);
        Play(game, "Moon-Blessed Cleric", "{2}{W}");
        Assert.Equal((42, 0, yes), (Library(game), Hand(game), game.P0().Library[0] == charm));
        if (yes)
            Assert.Equal(("Charm", true), (Assert.Single(offers), game.Log.OfType<Revealed>().Any(x => x.Objects.Contains(charm))));
    }

    [Fact]
    public void Chaos_Terminator_Lord_doubles_another_creature_each_combat()
    {
        var (game, offers) = Watched(new Do("Friend"));
        var (friend, _) = (Put(game, Creature("Friend"), P0), Put(game, Creature("Foe"), P1));
        Play(game, "Chaos Terminator Lord", "{3}{R}");
        Fight(game, [friend]);
        Assert.Equal((16, "Friend"), (Life(game, P1), Assert.Single(offers)));
        Next(game, P1);
        Combat(game, Step.BeginCombat, []);
        Assert.Equal((false, 1), (Has(game, friend, "DoubleStrike"), offers.Count));
    }

    [Fact]
    public void Company_Commander_brings_a_soldier_per_opponent_and_deathtouch()
    {
        var game = Start();
        var it = Play(game, "Company Commander", "{2}{W}{B}");
        Assert.Equal("1/1 White Creature Soldier", Made(game));
        var soldier = Tokens(game)[0].Id;
        var wall = Put(game, Creature("Wall", 0, 9), P1);
        Fight(game, [soldier]);
        Assert.False(Has(game, soldier, "Deathtouch"));
        Fight(game, [it], (wall, it));
        Assert.Equal((Zone.Graveyard, true, true), (In(game, wall), Has(game, soldier, "Deathtouch"), Has(game, it, "Deathtouch")));
        Assert.False(Has(game, Put(game, Bear, P1), "Deathtouch"));
        Next(game, P1);
        Assert.False(Has(game, soldier, "Deathtouch") || Has(game, it, "Deathtouch"));
    }

    [Fact]
    public void Primaris_Chaplain_leads_the_attack_and_cant_be_destroyed_in_it()
    {
        var game = Start();
        var it = Play(game, "Primaris Chaplain", "{2}{W}{B}");
        var (bear, big) = (Put(game, Bear, P0), Put(game, Creature("Big", 9, 9), P1));
        Assert.False(Has(game, it, "Indestructible"));
        Fight(game, [it, bear], (big, it));
        Assert.Equal((17, Zone.Battlefield, false), (Life(game, P1), In(game, it), Has(game, bear, "Indestructible")));
        Next(game, P1);
        Assert.False(Has(game, it, "Indestructible"));
    }

    [Fact]
    public void Skorpekh_Destroyer_strikes_first_after_an_artifact_entered()
    {
        var game = Start();
        var it = Play(game, "Skorpekh Destroyer", "{2}{B}{B}");
        // It is an artifact itself.
        Assert.True(Has(game, it, "FirstStrike") && Has(game, it, "Deathtouch"));
        Next(game, P1);
        Next(game, P0);
        Assert.False(Has(game, it, "FirstStrike"));
        Cast(game, Quick(Relic()), P1);
        Cast(game, Bear);
        Assert.False(Has(game, it, "FirstStrike"));
        Cast(game, Relic());
        Assert.True(Has(game, it, "FirstStrike"));
        Next(game, P1);
        Assert.False(Has(game, it, "FirstStrike"));
    }

    [Fact]
    public void Black_Dragon_spits_acid()
    {
        var (game, offers) = Watched(new Do("Foe"));
        var (foe, small) = (Put(game, Creature("Foe", 5, 5), P1), Put(game, Creature("Small", 1, 3), P1));
        Put(game, Bear, P0);
        var it = Play(game, "Black Dragon", "{5}{B}{B}");
        Assert.Equal(("2/2", "1/3", "Foe,Small", true), (PT(game, foe), PT(game, small), Assert.Single(offers), Has(game, it, "Flying")));
        Next(game, P1);
        Assert.Equal("5/5", PT(game, foe));
    }

    [Fact]
    public void Rinoa_fires_Angelo_by_the_creatures_of_her_player()
    {
        var (game, offers) = Watched(new Do("Angelo"));
        var it = Play(game, "Rinoa Heartilly", "{3}{G}{W}");
        Assert.Equal(("1/1 White Green Creature Dog", 1), (Made(game), On(game, "Angelo")));
        var angelo = Tokens(game)[0];
        Assert.Contains("Legendary", angelo.Card.Supertypes);
        Put(game, Bear, P0);
        Put(game, Bear, P1);
        Fight(game, [it, angelo.Id]);
        Assert.Equal(("4/4", 12, "4/4"), (PT(game, angelo.Id), Life(game, P1), PT(game, it)));
        Assert.Equal("Angelo,Test Bear", Assert.Single(offers));
        Next(game, P1);
        Assert.Equal("1/1", PT(game, angelo.Id));
    }

    [Fact]
    public void Valor_Singer_inspires_a_creature_each_combat()
    {
        var (game, offers) = Watched(new Do("Friend"));
        var friend = Put(game, Creature("Friend"), P0);
        Put(game, Bear, P1);
        Play(game, "Valor Singer", "{2}{R}");
        Combat(game, Step.BeginCombat, []);
        Assert.Equal(("3/2", "Friend,Valor Singer"), (PT(game, friend), Assert.Single(offers)));
        Next(game, P1);
        Combat(game, Step.BeginCombat, []);
        Assert.Equal(("2/2", 1), (PT(game, friend), offers.Count));
    }

    [Fact]
    public void Genestealer_Locus_weakens_who_attacks_you_and_toughens_who_attacks_them()
    {
        var game = Start();
        var it = Play(game, "Genestealer Locus", "{3}{U}");
        var (mine, foe) = (Put(game, Bear, P0), Put(game, Bear, P1));
        Fight(game, [mine]);
        Assert.Equal(("2/3", "3/3", 18), (PT(game, mine), PT(game, it), Life(game, P1)));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, mine));
        Fight(game, [foe]);
        Assert.Equal(("1/2", 19), (PT(game, foe), Life(game)));
        Next(game, P0);
        Assert.Equal("2/2", PT(game, foe));
    }

    [Fact]
    public void Jumbo_Cactuar_has_ten_thousand_needles()
    {
        var game = Start();
        var it = Play(game, "Jumbo Cactuar", "{5}{G}{G}");
        var wall = Put(game, Creature("Wall", 0, 5000), P1);
        Fight(game, [it], (wall, it));
        Assert.Equal(("10000/7", Zone.Graveyard, 20), (PT(game, it), In(game, wall), Life(game, P1)));
        Next(game, P1);
        Assert.Equal("1/7", PT(game, it));
    }

    [Fact]
    public void Butch_DeLoria_rules_with_rogues_and_snakes()
    {
        var game = Start();
        var it = Play(game, "Butch DeLoria, Tunnel Snake", "{1}{B}");
        Assert.True(Has(game, it, "Menace"));
        Put(game, Creature("Rogue", type: "Rogue"), P0);
        Put(game, Creature("Both") with { Subtypes = ["Rogue", "Snake"] }, P0);
        Put(game, Creature("Snake", type: "Snake"), P0);
        Put(game, Bear, P0);
        Put(game, Creature("Theirs", type: "Rogue"), P1);
        Fight(game, [it]);
        Assert.Equal(("5/5", 15), (PT(game, it), Life(game, P1)));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, it));
    }

    [Fact]
    public void Butch_DeLoria_makes_a_rogue_of_another_creature()
    {
        var (game, offers) = Watched(new Do("Test Bear"));
        var it = Put(game, "Butch DeLoria, Tunnel Snake");
        var bear = Put(game, Bear, P1);
        Pay(game, it, "{1}{B}");
        Next(game, P1);
        Assert.Equal(("Test Bear", 1, true), (Assert.Single(offers), Counters(game, bear, "menace"), Has(game, bear, "Menace")));
        Assert.Equal("2/2 Green Creature Bear Rogue", Looks(game, bear));
    }

    [Fact]
    public void Thancred_guards_a_legend_while_he_is_there()
    {
        var (game, offers) = Watched(new Do("Crown"));
        var crown = Put(game, Relic("Crown") with { Supertypes = ["Legendary"] }, P0);
        Put(game, Legend("Theirs"), P1);
        Put(game, Bear, P0);
        var it = Play(game, "Thancred Waters", "{4}{W}");
        Assert.Equal((true, false, "Crown", true), (Has(game, crown, "Indestructible"), Has(game, it, "Indestructible"), Assert.Single(offers), Has(game, it, "Flash")));
        Next(game, P1);
        Cast(game, Trick(), P1);
        Cast(game, With("Flash", Creature("Quick")));
        Assert.Equal((true, false), (Has(game, crown, "Indestructible"), Has(game, it, "Indestructible")));
        Cast(game, Trick());
        Assert.True(Has(game, it, "Indestructible"));
        Next(game, P0);
        Assert.False(Has(game, it, "Indestructible"));
        Dies(game, it);
        Assert.False(Has(game, crown, "Indestructible"));
    }

    [Theory]
    [InlineData(true, 5)]
    [InlineData(false, 14)]
    public void Storm_gives_the_next_instant_or_sorcery_storm(bool hits, int life)
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Storm, Force of Nature", "{1}{G}{U}{R}");
        Assert.True(Has(game, it, "Flying") && Has(game, it, "Vigilance"));
        if (hits)
            Fight(game, [it]);
        Begin(game, Step.Main2);
        Cast(game, Creature("Second"));
        // Two spells before it: two copies.
        Cast(game, "Lightning Bolt");
        Cast(game, "Lightning Bolt");
        Assert.Equal((life, 0), (Life(game, P1), game.State.Stack.Count));
    }

    [Fact]
    public void Storms_gift_is_gone_with_the_turn()
    {
        var game = Start(new Do("P1"));
        Fight(game, [Put(game, "Storm, Force of Nature")]);
        Next(game, P1);
        Cast(game, Trick(), P1);
        Cast(game, "Lightning Bolt");
        Assert.Equal(14, Life(game, P1));
    }

    [Fact]
    public void Thunderwolf_Cavalry_grows_the_others()
    {
        var game = Start();
        var it = Play(game, "Thunderwolf Cavalry", "{4}{W}");
        var (one, two, theirs) = (Put(game, Bear, P0), Put(game, Bear, P0), Put(game, Bear, P1));
        Fight(game, [it, one]);
        Assert.Equal((0, 1, 1, 0, true), (Counters(game, it), Counters(game, one), Counters(game, two), Counters(game, theirs), Has(game, it, "FirstStrike")));
    }

    [Fact]
    public void Sonic_speeds_up_the_fast_and_pays_for_their_wounds()
    {
        var game = Start();
        var it = Play(game, "Sonic the Hedgehog", "{1}{U}{R}{W}");
        var (hasty, flashy, bear, theirs) = (Put(game, With("Haste", Creature("Hasty", 2, 5)), P0), Put(game, With("Flash", Creature("Flashy", 2, 5)), P0), Put(game, Creature("Slow", 2, 5), P0), Put(game, With("Haste", Creature("Theirs", 2, 5)), P1));
        Fight(game, [it]);
        Assert.Equal((1, 1, 1, 0, 0, true), (Counters(game, it), Counters(game, hasty), Counters(game, flashy), Counters(game, bear), Counters(game, theirs), Has(game, it, "Haste")));
        Assert.Equal("", Made(game));
        foreach (var id in new[] { bear, theirs }) Hit(game, theirs, id, 1);
        Assert.Equal("", Made(game));
        foreach (var id in new[] { it, flashy }) Hit(game, theirs, id, 2);
        Assert.Equal("Treasure, Treasure", Made(game));
        Assert.All(Tokens(game), x => Assert.True(x.Tapped));
        Hit(game, theirs, hasty, 9);
        Assert.Equal(3, Tokens(game).Count);
    }

    [Fact]
    public void Goliath_Truck_loads_another_attacker()
    {
        var (game, offers) = Watched(new Do("Home|Friend"));
        var (friend, home, driver) = (Put(game, Creature("Friend"), P0), Put(game, Creature("Home"), P0), Put(game, Creature("Driver"), P0));
        var it = Play(game, "Goliath Truck", "{4}");
        Use(game, it, "crew");
        Assert.Equal([friend, home], game.Log.OfType<Crewed>().Select(x => x.Creature).OrderBy(x => x.Value));
        game.Emit(new Untapped(friend));
        offers.Clear();
        Fight(game, [it, friend]);
        Assert.Equal((2, 0, 0, 12), (Counters(game, friend), Counters(game, home), Counters(game, it), Life(game, P1)));
        Assert.Equal("Friend", Assert.Single(offers));
        Assert.False(Tapped(game, driver));
    }

    [Fact]
    public void Cloakwood_Swarmkeeper_grows_once_for_tokens_that_enter_together()
    {
        var game = Start();
        var it = Play(game, "Cloakwood Swarmkeeper", "{G}");
        Cast(game, "Raise the Alarm");
        Assert.Equal((2, 1), (Tokens(game).Count, Counters(game, it)));
        Cast(game, "Raise the Alarm", P1);
        Cast(game, Bear);
        Assert.Equal(1, Counters(game, it));
    }

    [Fact]
    public void Monk_of_the_Open_Hand_grows_with_the_second_spell_of_a_turn()
    {
        var game = Start();
        var it = Play(game, "Monk of the Open Hand", "{W}");
        Cast(game, Trick(), P1);
        Assert.Equal(0, Counters(game, it));
        Cast(game, Bear);
        Cast(game, Trick());
        Assert.Equal(1, Counters(game, it));
        Next(game, P1);
        Cast(game, Trick());
        Assert.Equal(1, Counters(game, it));
        Cast(game, Trick());
        Assert.Equal(2, Counters(game, it));
    }

    [Fact]
    public void Shard_of_the_Void_Dragon_feeds_on_artifacts()
    {
        var game = Start(new Do(), new Do("Plains|Relic"));
        var it = Play(game, "Shard of the Void Dragon", "{4}{B}{B}{B}");
        var (relic, bear, mine) = (Put(game, Relic(), P1), Put(game, Bear, P1), Put(game, Relic("Mine"), P0));
        Put(game, "Plains", P1);
        Fight(game, [it]);
        Assert.Equal(("Graveyard,Battlefield,Battlefield", 1, 2, 11), (Zones(game, relic, bear, mine), On(game, "Plains", P1), Counters(game, it), Life(game, P1)));
        game.MoveToZone(mine, Zone.Exile);
        Settle(game);
        Assert.Equal((4, true), (Counters(game, it), Has(game, it, "Flying")));
        Dead(game, Relic());
        Dies(game, bear);
        game.MoveToZone(Put(game, Relic(), P0), Zone.Hand);
        Settle(game);
        Assert.Equal(4, Counters(game, it));
    }

    [Fact]
    public void Chain_Devil_takes_a_nontoken_creature_of_each_player()
    {
        var game = Start(new Do("Token|Test Bear"), new Do("Token|Foe"));
        var (bear, foe, other) = (Put(game, Bear, P0), Put(game, Creature("Foe"), P1), Put(game, Creature("Other"), P1));
        Put(game, Token(Creature("Token")), P0);
        Put(game, Token(Creature("Token")), P1);
        var it = Play(game, "Chain Devil", "{3}{B}");
        Assert.Equal(("Graveyard,Graveyard,Battlefield,Battlefield", 1, 1), (Zones(game, bear, foe, other, it), On(game, "Token"), On(game, "Token", P1)));
    }

    [Fact]
    public void Lokhust_Heavy_Destroyer_takes_a_creature_of_each_player()
    {
        var game = Start(new Do("Token"), new Do("Foe"));
        var (token, foe) = (Put(game, Token(Creature("Token")), P0), Put(game, Creature("Foe"), P1));
        var it = Play(game, "Lokhust Heavy Destroyer", "{1}{B}{B}{B}");
        Assert.Equal((0, "Graveyard,Battlefield", true), (On(game, "Token"), Zones(game, foe, it), Has(game, it, "Flying")));
        // Alone it goes itself.
        game = Start();
        Assert.Equal(Zone.Graveyard, In(game, Play(game, "Lokhust Heavy Destroyer", "{1}{B}{B}{B}")));
        game = Start(new Do("Test Bear"));
        var bear = Put(game, Bear, P0);
        it = Unearth(game, "Lokhust Heavy Destroyer", "{5}{B}{B}{B}");
        Assert.Equal(Zone.Graveyard, In(game, bear));
        EndsUnearthed(game, it);
    }

    // ---- Libraries and exile ----

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Atalan_Jackal_may_find_a_basic_land_by_hitting(bool yes)
    {
        var game = Start(new Do("Tundra|Island", yes: yes, few: !yes));
        Put(game, "Tundra", zone: Zone.Library);
        var island = Put(game, "Island", zone: Zone.Library);
        var it = Play(game, "Atalan Jackal", "{1}{R}{G}");
        Fight(game, [it]);
        Assert.Equal((yes ? Zone.Battlefield : Zone.Library, yes), (In(game, island), Tapped(game, island)));
        Assert.True(Has(game, it, "Trample") && Has(game, it, "Haste"));
    }

    [Theory]
    [InlineData(2, 0)]
    [InlineData(5, 1)]
    public void Sporocyst_brings_x_basic_lands(int x, int drawn)
    {
        var game = Start();
        Many(3, () => Top(game, "Tundra"));
        var it = CastFor(game, "Sporocyst", $"{{{2 * x}}}{{G}}");
        Assert.Equal((x, 0, $"{x}/{x}", drawn, true), (On(game, "Forest"), On(game, "Tundra"), PT(game, it), Hand(game), Has(game, it, "Defender")));
        Assert.All(game.State.Battlefield.Where(c => c.Card.IsLand), c => Assert.True(c.Tapped));
    }

    [Fact]
    public void Plasmancer_finds_a_basic_swamp()
    {
        var game = Start(new Do("Underground Sea|Swamp"));
        var (sea, swamp) = (Put(game, "Underground Sea", zone: Zone.Library), Put(game, "Swamp", zone: Zone.Library));
        var it = Play(game, "Plasmancer", "{2}{B}{B}");
        Assert.Equal(("Library,Hand", true, true), (Zones(game, sea, swamp), Has(game, it, "Flying"), game.Log.OfType<Revealed>().Any(x => x.Objects.Contains(swamp))));
    }

    [Theory]
    [InlineData("Serra Angel")]
    [InlineData("Mine")]
    public void Lizard_turns_another_creature_into_a_lizard_for_good(string wanted)
    {
        var (game, offers) = Watched(new Do(wanted));
        var (angel, mine) = (Put(game, "Serra Angel", P1), Put(game, With("Haste", Creature("Mine", 1, 1, "Elf")), P0));
        Count(game, angel, "+1/+1", 1);
        var it = Play(game, "Lizard, Connors's Curse", "{2}{G}{G}");
        Assert.Equal(("Mine,Serra Angel", "5/5", true), (Assert.Single(offers), PT(game, it), Has(game, it, "Trample")));
        Next(game, P1);
        Next(game, P0);
        var turned = wanted == "Mine" ? mine : angel;
        Assert.Equal((wanted == "Mine" ? "4/4" : "5/5") + " Green Creature Lizard", Looks(game, turned));
        Assert.Empty(Now(game, turned).Keywords);
    }

    [Theory]
    [InlineData("Relic", "3/3 Colorless Artifact Creature Homunculus")]
    [InlineData("Smuggler's Copter", "3/3 Colorless Artifact Creature Homunculus Vehicle")]
    public void Kenku_Artificer_makes_a_servant_of_an_artifact(string wanted, string looks)
    {
        var (game, offers) = Watched(new Do(wanted));
        var ids = new[] { Put(game, Relic(), P1), Put(game, "Smuggler's Copter"), Put(game, Robot(), P0), Put(game, Charm(), P0) };
        Play(game, "Kenku Artificer", "{2}{U}");
        Assert.Equal("Relic,Smuggler's Copter", Assert.Single(offers));
        Next(game, P1);
        Next(game, P0);
        var servant = ids[wanted == "Relic" ? 0 : 1];
        Assert.Equal((looks, 3, true), (Looks(game, servant), Counters(game, servant), Has(game, servant, "Flying")));
        Assert.Equal((1, "Haste"), (ids.Count(x => Counters(game, x) > 0), Has(game, servant, "Haste") ? "" : "Haste"));
    }

    [Fact]
    public void Time_Reaper_eats_a_card_from_their_exile()
    {
        var (game, offers) = Watched(new Do("Lost"));
        var it = Play(game, "Time Reaper", "{3}{B}{B}");
        Assert.True(Has(game, it, "Flying") && Has(game, it, "Haste"));
        Put(game, Relic("Mine"), P0, Zone.Exile);
        Fight(game, [it]);
        Assert.Equal((16, 20), (Life(game, P1), Life(game)));
        offers.Clear();
        var lost = Put(game, Relic("Lost"), P1, Zone.Exile);
        var hidden = Put(game, Relic("Hidden"), P1, Zone.Exile);
        game.Emit(new TurnedFace(hidden, true));
        game.Emit(new Untapped(it));
        Combat(game, Step.Main2, []);
        Fight(game, [it]);
        Assert.Equal((12, 23, Zone.Library, "Lost", "Lost"), (Life(game, P1), Life(game), In(game, lost), LastOf(game, P1), Assert.Single(offers)));
    }

    [Fact]
    public void Sibylline_Soothsayer_suspends_a_dear_card()
    {
        var game = Start(new Do("P1"));
        var (big, bear) = (Top(game, Creature("Big", 5, 5, cost: "{4}{G}")), Top(game, Bear));
        var forest = Top(game, "Forest");
        Play(game, "Sibylline Soothsayer", "{2}{R}");
        Assert.Equal(("Exile,Library,Library", 3), (Zones(game, big, bear, forest), Counters(game, big, "time")));
        Assert.Equal(2, game.P0().Library.TakeLast(2).Count(x => x == bear || x == forest));
        for (var left = 2; left >= 0; left--)
        {
            Next(game, P1, Step.Upkeep);
            Assert.Equal((Zone.Exile, left + 1), (In(game, big), Counters(game, big, "time")));
            Next(game, P0, Step.Upkeep);
        }
        Assert.Equal((Zone.Battlefield, true), (In(game, big), Has(game, big, "Haste")));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(2, 3)]
    public void Wilfred_Mott_looks_at_as_many_cards_as_he_has_time_counters(int before, int looked)
    {
        var (game, offers) = Watched(new Do("Four|Trick|Three"));
        var it = Play(game, "Wilfred Mott", "{3}{W}");
        Count(game, it, "time", before);
        var three = Top(game, Relic("Three", "{3}"));
        var four = Top(game, Relic("Four", "{4}"));
        var trick = Top(game, Trick());
        Next(game, P1, Step.Upkeep);
        Assert.Equal(before, Counters(game, it, "time"));
        Next(game, P0, Step.Upkeep);
        Assert.Equal((looked, looked == 3 ? "Battlefield,Library,Library" : "Library,Library,Library"), (Counters(game, it, "time"), Zones(game, three, four, trick)));
        ObjectId[] put = looked == 3 ? [four, trick] : [trick];
        Assert.True(put.ToHashSet().SetEquals(game.P0().Library.TakeLast(put.Length)));
        Assert.DoesNotContain(offers, x => x.Contains("Four"));
    }

    [Fact]
    public void Displacer_Kitten_blinks_a_permanent_with_each_noncreature_spell()
    {
        var (game, offers) = Watched(new Do("Lent"));
        Play(game, "Displacer Kitten", "{3}{U}");
        var lent = Put(game, Relic("Lent"), P1);
        game.Emit(new ControlChanged(lent, P0));
        Count(game, lent, "charge", 2);
        Put(game, "Forest");
        Put(game, Relic("Theirs"), P1);
        Cast(game, Creature("Bear", cost: "{1}"));
        Cast(game, Trick(), P1);
        Assert.Empty(offers);
        Cast(game, Trick());
        Assert.Equal((Zone.Battlefield, P1, 0), (In(game, lent), Whose(game, lent), Counters(game, lent, "charge")));
        Assert.Equal("Bear,Displacer Kitten,Lent", offers[0]);
    }

    [Fact]
    public void Icewind_Stalwart_blinks_a_creature_that_isnt_a_warrior()
    {
        var (game, offers) = Watched(new Do("Friend"));
        var friend = Put(game, Creature("Friend"), P0);
        Put(game, Creature("Fighter", type: "Warrior"), P0);
        Put(game, Bear, P1);
        Count(game, friend, "+1/+1", 1);
        Play(game, "Icewind Stalwart", "{3}{W}");
        Assert.Equal((Zone.Battlefield, 0, "Friend"), (In(game, friend), Counters(game, friend), Assert.Single(offers)));
    }

    // ---- Dice ----

    /// <summary>Plays something that rolls a d20 in game after game until every row of its table has come up, and checks each by what was rolled.</summary>
    static void EveryRow(Func<Game> start, Action<Game> play, Action<Game, int> check, params int[] rows)
    {
        var seen = new HashSet<int>();
        for (var before = 0; before < 200 && seen.Count < rows.Length; before++)
        {
            var game = start();
            var random = (GameRandom)typeof(Game).GetFields(Hidden).First(x => x.FieldType == typeof(GameRandom)).GetValue(game);
            Many(before, () => random.Next(20));
            play(game);
            var rolled = Assert.Single(game.LastDice);
            check(game, rolled);
            seen.Add(rows.Last(x => x <= rolled));
        }
        Assert.Equal(rows.Length, seen.Count);
    }

    [Fact]
    public void Scion_of_Stygia_freezes_a_creature_by_the_roll()
    {
        EveryRow(() => Start(new Do("Foe")), game =>
        {
            Put(game, Creature("Foe"), P1);
            Assert.True(Has(game, Play(game, "Scion of Stygia", "{2}{U}"), "Flash"));
        }, (game, rolled) =>
        {
            var foe = game.State.Battlefield.First(x => x.Card.Name == "Foe").Id;
            Assert.True(Tapped(game, foe));
            foreach (var stays in new[] { rolled >= 10, false })
            {
                Next(game, P1, Step.Untap);
                Combat(game, Step.Untap, []);
                Assert.Equal((rolled, stays), (rolled, Tapped(game, foe)));
                Next(game, P0);
            }
        }, 1, 10);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Aberrant_Mind_Sorcerer_recalls_a_spell_by_the_roll(bool yes)
    {
        EveryRow(() => Start(new Do("Trick", yes: yes)), game =>
        {
            Dead(game, Trick());
            Dead(game, Bear);
            Play(game, "Aberrant Mind Sorcerer", "{4}{U}");
        }, (game, rolled) =>
        {
            var trick = game.State.All.First(x => x.Card.Name == "Trick");
            Assert.Equal((rolled, rolled >= 10 ? Zone.Hand : yes ? Zone.Library : Zone.Graveyard), (rolled, trick.Zone));
            if (trick.Zone == Zone.Library)
                Assert.Equal(trick.Id, game.P0().Library[0]);
        }, 1, 10);
    }

    [Fact]
    public void Delina_copies_the_creature_chosen_by_the_roll()
    {
        EveryRow(() => Start(new Do("Friend", yes: false)), game =>
        {
            Put(game, Legend("Friend"), P0);
            Fight(game, [Put(game, "Delina, Wild Mage")]);
        }, (game, rolled) =>
        {
            Assert.All(game.Log.OfType<ObjectCreated>().Where(x => x.Object.IsToken), x => Assert.Equal("Friend", x.Object.Card.Name));
            Assert.Equal((15, 1), (Life(game, P1), game.Log.OfType<ObjectCreated>().Count(x => x.Object.IsToken)));
        }, 1, 15);
    }

    [Theory]
    [InlineData("Friend", "4/4", "1/2")]
    [InlineData("nobody", "2/2", "1/2")]
    public void Glamer_Gifter_changes_the_creature_chosen_and_never_itself(string wanted, string friend, string self)
    {
        var game = Start(new Do(wanted, few: true));
        var chosen = Put(game, Creature("Friend"), P0);
        var it = Cast(game, "Glamer Gifter");
        Assert.Equal((friend, self, wanted == "Friend"), (PT(game, chosen), PT(game, it), Now(game, chosen).HasKeyword("Changeling") || Now(game, chosen).Subtypes.Contains("Elf")));
    }

    [Theory]
    [InlineData("Jay", 4, "4/2")]
    [InlineData("nobody", 0, "4/2")]
    public void Kraul_Harpooner_fights_the_flier_chosen_and_never_itself(string wanted, int hurt, string self)
    {
        var game = Start(new Do(wanted, few: true));
        var jay = Put(game, With("Flying", Creature("Jay", 1, 9)), wanted == "Jay" ? P1 : P0);
        Dead(game, Bear);
        var it = Cast(game, "Kraul Harpooner");
        Assert.Equal((hurt, hurt > 0 ? 1 : 0, self), (Damage(game, jay), Damage(game, it), PT(game, it)));
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public void Nimbus_Champion_judges_the_power_of_the_creature_it_returns(int power, bool returned)
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe", power, 2), P1);
        var it = Put(game, "Nimbus Champion");
        Assert.Contains("Warrior", Now(game, it).Subtypes);
        Fight(game, [it]);
        Assert.Equal(returned ? Zone.Hand : Zone.Battlefield, In(game, foe));
    }

    [Fact]
    public void Spawnbroker_compares_with_the_creature_given_away()
    {
        var (game, offers) = Watched(new Do("Mine|Foe"));
        var (mine, foe) = (Put(game, Creature("Mine", 3, 3), P0), Put(game, Creature("Foe", 3, 3), P1));
        Put(game, Creature("Big", 4, 4), P1);
        Cast(game, "Spawnbroker");
        Assert.Equal((P1, P0), (Whose(game, mine), Whose(game, foe)));
        Assert.DoesNotContain(offers, x => x.Contains("Big"));
    }

    [Fact]
    public void Kenku_Artificer_with_no_artifact_stays_what_it_is()
    {
        var game = Start();
        var it = Cast(game, "Kenku Artificer");
        Assert.Equal((Zone.Battlefield, "1/1"), (In(game, it), PT(game, it)));
    }

    [Fact]
    public void Knight_Rampager_rampages_and_goes_out_with_a_bang()
    {
        var game = Start();
        var it = Play(game, "Knight Rampager", "{4}{R}");
        Assert.True(Has(game, it, "Trample"));
        Fight(game, []);
        Assert.Equal((14, 20), (Life(game, P1), Life(game)));
        Dies(game, it);
        Assert.Equal((10, 20), (Life(game, P1), Life(game)));
    }

    [Fact]
    public void Hraesvelgr_lends_wings_as_it_enters_and_with_each_noncreature_spell()
    {
        var game = Start(new Do("Friend"));
        var (friend, wall) = (Put(game, Creature("Friend"), P0), Put(game, Creature("Wall", 0, 9), P1));
        var it = Play(game, "Hraesvelgr of the First Brood", "{4}{U}");
        Assert.Equal("3/2", PT(game, friend));
        Cast(game, Creature("Bear", cost: "{1}"));
        Assert.Equal("3/2", PT(game, friend));
        Cast(game, Trick());
        Assert.Equal("4/2", PT(game, friend));
        Fight(game, [friend], (wall, friend));
        Assert.Equal(16, Life(game, P1));
        Assert.True(Has(game, it, "Flying") && Has(game, it, "Vigilance"));
        Next(game, P1);
        Next(game, P0);
        Assert.Equal("2/2", PT(game, friend));
        Fight(game, [friend], (wall, friend));
        Assert.Equal(16, Life(game, P1));
        CastFor(game, "Murder", "{1}{B}{B}", P1);
        Assert.Equal(Zone.Battlefield, In(game, it));
    }

    [Fact]
    public void Insufferable_Balladeer_mocks_a_creature_into_attacking()
    {
        var (game, offers) = Watched(new Do("Foe"));
        var (foe, other) = (Put(game, Creature("Foe", 2, 9), P1), Put(game, Creature("Other", 2, 9), P1));
        Put(game, Bear, P0);
        var it = Play(game, "Insufferable Balladeer", "{1}{R}");
        Assert.Equal("Foe,Other", Assert.Single(offers));
        Fight(game, [it], (foe, it));
        Assert.Equal(18, Life(game, P1));
        Next(game, P1);
        Combat(game, Step.BeginCombat, []);
        Fight(game, []);
        Assert.Equal((true, false, 18), (Tapped(game, foe), Tapped(game, other), Life(game)));
        // Until player 0's next turn, no longer.
        Next(game, P0);
        Next(game, P1);
        game.Emit(new Untapped(foe));
        Fight(game, []);
        Assert.Equal((false, 18), (Tapped(game, foe), Life(game)));
    }

    [Theory]
    [InlineData(13, 11, false)]
    [InlineData(12, 10, true)]
    public void Cecil_pays_for_his_blows_until_he_is_redeemed(int life, int after, bool redeemed)
    {
        var game = Start();
        var it = Play(game, "Cecil, Dark Knight // Cecil, Redeemed Paladin", "{B}");
        Assert.True(Has(game, it, "Deathtouch"));
        game.Emit(new LifeChanged(P0, life - 20, "test"));
        Fight(game, [it]);
        Assert.Equal((18, after, !redeemed, redeemed ? "4/4" : "2/3"), (Life(game, P1), Life(game), Tapped(game, it), PT(game, it)));
        Hit(game, it, Put(game, Creature("Wall", 0, 9), P1), 1);
        Assert.Equal(redeemed ? 11 : 10, Life(game));
        Assert.Equal("4/4", PT(game, it));
    }

    [Fact]
    public void Cecil_redeemed_protects_the_other_attackers()
    {
        var game = Start();
        var it = Put(game, "Cecil, Dark Knight // Cecil, Redeemed Paladin");
        game.Emit(new Transformed(it));
        Assert.True(Has(game, it, "Lifelink") && !Has(game, it, "Deathtouch"));
        var (bear, home, big) = (Put(game, Bear, P0), Put(game, Bear, P0), Put(game, Creature("Big", 9, 9), P1));
        Fight(game, [it, bear], (big, bear));
        Assert.Equal((Zone.Battlefield, 24, 16, true), (In(game, bear), Life(game), Life(game, P1), Has(game, bear, "Indestructible")));
        Assert.False(Has(game, it, "Indestructible") || Has(game, home, "Indestructible"));
        Next(game, P1);
        Assert.False(Has(game, bear, "Indestructible"));
    }

    [Fact]
    public void Shessra_whispers_a_creature_into_blocking()
    {
        var game = Start(new Do("Foe"));
        var (foe, other, mine) = (Put(game, Creature("Foe", 1, 9), P1), Put(game, Creature("Other", 1, 9), P1), Put(game, Bear, P0));
        Play(game, "Shessra, Death's Whisper", "{2}{B}{G}");
        Fight(game, [mine]);
        Assert.Equal((20, 2, 0), (Life(game, P1), Damage(game, foe), Damage(game, other)));
        Next(game, P1);
        Next(game, P0);
        game.Emit(new Untapped(mine));
        Fight(game, [mine]);
        Assert.Equal(18, Life(game, P1));
    }

    [Theory]
    [InlineData("their creature died", true, 18, 1)]
    [InlineData("my token died", true, 18, 1)]
    [InlineData("their creature died", false, 20, 0)]
    [InlineData("my relic died", true, 20, 0)]
    [InlineData("nothing", true, 20, 0)]
    public void Shessra_may_pay_for_a_card_after_a_death(string what, bool pays, int life, int drawn)
    {
        var game = Start(new Do("nobody", yes: pays));
        Put(game, "Shessra, Death's Whisper");
        Happen(game, what);
        Begin(game, Step.End);
        Assert.Equal((life, drawn), (Life(game), Hand(game)));
        Next(game, P1);
        Happen(game, what);
        Begin(game, Step.End, P1);
        Assert.Equal((life, drawn), (Life(game), Hand(game)));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(6, 1)]
    [InlineData(7, 7)]
    [InlineData(9, 7)]
    public void Tallyman_of_Nurgle_counts_the_dead_to_seven(int dead, int cards)
    {
        var game = Start();
        var it = Play(game, "Tallyman of Nurgle", "{2}{B}");
        for (var i = 0; i < dead; i++) Dies(game, Put(game, i % 3 == 0 ? Token(Bear) : Bear, i % 2 == 0 ? P1 : P0));
        Dies(game, Put(game, Relic(), P0));
        Begin(game, Step.End);
        Assert.Equal((20 - cards, cards, true), (Life(game), Hand(game), Has(game, it, "Lifelink")));
        Next(game, P1);
        Dies(game, Put(game, Bear, P1));
        Begin(game, Step.End, P1);
        Assert.Equal(cards, Hand(game));
    }

    [Theory]
    [InlineData("Relic", "3/3 Colorless Artifact Creature Mutant")]
    [InlineData("Test Bear", "5/5 Green Creature Bear")]
    [InlineData("Robot", "4/4 Green Artifact Creature Construct")]
    public void Pizza_Face_tops_an_artifact_or_creature_after_something_left(string wanted, string looks)
    {
        var (game, offers) = Watched(new Do(wanted));
        var it = Play(game, "Pizza Face, Gastromancer", "{3}{B}{G}");
        Assert.Equal("Food", Made(game));
        Put(game, Relic(), P1);
        Put(game, Bear, P0);
        Put(game, Robot() with { Colors = [Color.Green] }, P0);
        Put(game, Charm(), P0);
        Begin(game, Step.End);
        Assert.Empty(offers);
        Next(game, P1);
        Next(game, P0);
        Happen(game, "my token died");
        Begin(game, Step.End);
        Assert.Equal("Food,Relic,Robot,Test Bear", Assert.Single(offers));
        Next(game, P1);
        Next(game, P0);
        Assert.Equal((looks, 0), (Looks(game, game.State.Battlefield.First(x => x.Card.Name == wanted).Id), Counters(game, it)));
        Pay(game, it, "{10}{T}", "sacrifice");
        Assert.Equal((35, Zone.Graveyard), (Life(game), In(game, it)));
    }

    [Fact]
    public void The_Tenth_Doctor_suspends_a_card_when_his_player_attacks_and_hurries_it()
    {
        var game = Start(new Do("P1", says: "Remove"));
        var it = Play(game, "The Tenth Doctor", "{3}{U}{R}");
        var bear = Put(game, Bear, P0);
        var big = Top(game, Creature("Big", 5, 5, cost: "{6}{G}"));
        var forest = Top(game, "Forest");
        Fight(game, [bear]);
        Assert.Equal(("Exile,Exile", 3, 0), (Zones(game, big, forest), Counters(game, big, "time"), Counters(game, forest, "time")));
        Combat(game, Step.Main2, []);
        OnlyAsASorcery(game, it, "{7}");
        Begin(game, Step.Main1);
        Pay(game, it, "{7}");
        Assert.Equal(("Battlefield,Exile", true), (Zones(game, big, forest), Has(game, big, "Haste")));
    }

    [Theory]
    [InlineData("Demon", Zone.Exile)]
    [InlineData("Bear", Zone.Graveyard)]
    public void Grey_Knight_Paragon_destroys_an_attacker_and_banishes_a_demon(string type, Zone to)
    {
        var (game, offers) = Watched(new Do("Foe"));
        var (foe, _) = (Put(game, Creature("Foe", type: type), P1), Put(game, Creature("Home", type: "Demon"), P1));
        Next(game, P1);
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers }) Combat(game, step, [foe]);
        var it = CastFor(game, "Grey Knight Paragon", "{4}{W}");
        Assert.Equal((to, "Foe", true), (In(game, foe), Assert.Single(offers), Has(game, it, "Flash")));
    }

    // ---- Opus ----

    [Theory]
    [InlineData("Molten-Core Maestro", "{1}{R}", "Menace", "3/3,0", "3/3,3")]
    [InlineData("Tackle Artist", "{3}{R}", "Trample", "5/4,0", "6/5,0")]
    [InlineData("Expressive Firedancer", "{1}{R}", null, "3/3,0", "3/3 twice,0")]
    [InlineData("Deluge Virtuoso", "{2}{U}", null, "3/3,0", "4/4,0")]
    [InlineData("Spectacular Skywhale", "{2}{U}{R}", "Flying", "4/4,0", "4/7,0")]
    [InlineData("Elemental Mascot", "{1}{U}{R}", "Vigilance", "2/4,0", "2/4,0")]
    [InlineData("Colorstorm Stallion", "{1}{U}{R}", "Haste", "4/4,0", "4/4,0")]
    public void Opus_grows_with_a_spell_and_more_with_five_mana(string card, string cost, string keyword, string small, string great)
    {
        foreach (var (paid, comes) in new[] { ("{4}", small), ("{5}", great) })
        {
            var game = Start();
            var it = Play(game, card, cost);
            var before = PT(game, it);
            Assert.True(keyword is null || Has(game, it, keyword));
            CastFor(game, Relic(cost: "{6}"), "{6}");
            CastFor(game, Trick("{6}"), "{6}", P1);
            Assert.Equal(before, PT(game, it));
            CastFor(game, Trick(paid), paid);
            Assert.Equal(comes, PT(game, it) + (Has(game, it, "DoubleStrike") ? " twice," : ",") + game.P0().Pool.Total);
            var counters = Counters(game, it);
            Next(game, P1);
            Assert.Equal(card switch { "Molten-Core Maestro" => 1, "Tackle Artist" => paid == "{5}" ? 2 : 1, "Spectacular Skywhale" when paid == "{5}" => 3, _ => 0 }, counters);
            Assert.False(Has(game, it, "DoubleStrike"));
            Assert.Equal(counters == 0, PT(game, it) == before);
        }
    }

    [Theory]
    [InlineData("{4}", "{5}", 17)]
    [InlineData("{4}", "{4}", 19)]
    public void Opus_asks_for_the_mana_spent_and_not_for_the_cost(string cost, string paid, int life)
    {
        var game = Start();
        var it = Play(game, "Thunderdrum Soloist", "{1}{R}");
        Assert.True(Has(game, it, "Reach"));
        if (cost != paid)
            Put(game, "Thalia, Guardian of Thraben", P1);
        CastFor(game, Trick(cost), paid);
        Assert.Equal((20, life), (Life(game), Life(game, P1)));
        CastFor(game, Trick("{6}"), cost == paid ? "{6}" : "{7}", P1);
        Assert.Equal((20, life), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Molten_Core_Maestro_makes_red_mana_by_its_power()
    {
        var game = Start();
        var it = Put(game, "Molten-Core Maestro");
        Count(game, it, "+1/+1", 1);
        CastFor(game, Trick("{5}", type: "Sorcery"), "{5}");
        Assert.Equal((2, 4, 4), (Counters(game, it), game.P0().Pool.Of(Color.Red), game.P0().Pool.Total));
    }

    [Fact]
    public void Colorstorm_Stallion_copies_itself()
    {
        var game = Start();
        var it = Play(game, "Colorstorm Stallion", "{1}{U}{R}");
        Count(game, it, "+1/+1", 2);
        CastFor(game, Trick("{4}"), "{4}");
        Assert.Equal("", Made(game));
        CastFor(game, Trick("{5}"), "{5}");
        Assert.Equal((2, "3/3 Blue Red Creature Elemental Horse", true), (On(game, "Colorstorm Stallion"), Made(game), Has(game, Tokens(game)[0].Id, "Haste")));
        CastFor(game, Trick("{5}"), "{5}");
        Assert.Equal(4, On(game, "Colorstorm Stallion"));
        // Ward {1}: a spell with no mana left for it is countered.
        var second = Start(new Do(), new Do("Colorstorm Stallion"));
        it = Put(second, "Colorstorm Stallion");
        CastFor(second, "Murder", "{1}{B}{B}", P1);
        Assert.Equal(Zone.Battlefield, In(second, it));
    }

    [Theory]
    [InlineData("P0", "{4}", 3)]
    [InlineData("P1", "{4}", 3)]
    [InlineData("P1", "{5}", 10)]
    public void Exhibition_Tidecaller_mills_a_player(string who, string paid, int milled)
    {
        var (game, offers) = Watched(new Do(who));
        Play(game, "Exhibition Tidecaller", "{U}");
        CastFor(game, Trick(paid), paid);
        // The spell itself lies in the graveyard of player 0.
        Assert.Equal((who == "P0" ? milled + 1 : 1, who == "P1" ? milled : 0, "P0,P1"), (Buried(game), Buried(game, P1), Assert.Single(offers)));
    }

    [Fact]
    public void Deluge_Virtuoso_stuns_a_creature_of_theirs()
    {
        var (game, offers) = Watched(new Do("Foe"));
        var foe = Put(game, Creature("Foe"), P1);
        Put(game, Bear, P0);
        Play(game, "Deluge Virtuoso", "{2}{U}");
        Assert.Equal((true, 1, "Foe"), (Tapped(game, foe), Counters(game, foe, "stun"), Assert.Single(offers)));
        foreach (var stays in new[] { true, false })
        {
            Next(game, P1, Step.Untap);
            Combat(game, Step.Untap, []);
            Assert.Equal((stays, 0), (Tapped(game, foe), Counters(game, foe, "stun")));
            Next(game, P0);
        }
    }

    [Theory]
    [InlineData("{4}", Zone.Library)]
    [InlineData("{5}", Zone.Exile)]
    public void Elemental_Mascot_plays_the_top_card_until_the_end_of_its_players_next_turn(string paid, Zone to)
    {
        var game = Start();
        var it = Play(game, "Elemental Mascot", "{1}{U}{R}");
        Assert.True(Has(game, it, "Flying"));
        var top = Top(game, Relic("Found"));
        CastFor(game, Trick(paid), paid);
        Assert.Equal((to, to == Zone.Exile), (In(game, top), CanCast(game, top)));
        if (to != Zone.Exile)
            return;
        Next(game, P1);
        Next(game, P0);
        Assert.True(CanCast(game, top));
        Next(game, P1);
        Next(game, P0);
        Assert.False(CanCast(game, top));
    }
}
