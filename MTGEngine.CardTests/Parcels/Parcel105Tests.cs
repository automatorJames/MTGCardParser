namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 105: Sagas and Cases, rolls of a d20, bonuses and abilities of one player's turn, costs of attacking, and abilities under a flavor word.</summary>
public sealed class Parcel105Tests : CardPlay
{
    static CardDefinition Relic => Thing("Relic", "{1}", "Artifact");

    static CardDefinition Trick(string name = "Trick", string cost = "{1}", string type = "Instant") => Thing(name, cost, type);

    static CardDefinition Legend(string name, int power = 2, int toughness = 2, string type = "Human", string cost = "{1}{G}") => Creature(name, power, toughness, type, cost) with { Supertypes = ["Legendary"] };

    static CardDefinition Robot(string name, int power = 2, int toughness = 2, string cost = "{2}") => Creature(name, power, toughness, "Robot", cost) with { Types = ["Artifact", "Creature"] };

    static ObjectId Mine(Game game, string name = "Mine", int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}") => Put(game, Creature(name, power, toughness, type, cost), P0);

    static ObjectId Foe(Game game, string name = "Foe", int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}") => Put(game, Creature(name, power, toughness, type, cost), P1);

    static ObjectId Hold(Game game, CardDefinition card, PlayerId? of = null) => Put(game, card, of ?? P0, Zone.Hand);

    static ObjectId Hold(Game game, string card, PlayerId? of = null) => Hold(game, Named(card), of);

    static ObjectId Bury(Game game, CardDefinition card, PlayerId? of = null) => Put(game, card, of ?? P0, Zone.Graveyard);

    static ObjectId Bury(Game game, string card, PlayerId? of = null) => Bury(game, Named(card), of);

    static ObjectId Tap(Game game, ObjectId id)
    {
        game.Emit(new Tapped(id));
        return id;
    }

    /// <summary>A land put down tapped, so that it pays for nothing.</summary>
    static ObjectId Land(Game game, string name = "Forest", PlayerId? of = null) => Tap(game, Put(game, name, of));

    static ObjectId[] Lands(Game game, int count, string name = "Forest", PlayerId? of = null) => [.. Enumerable.Range(0, count).Select(_ => Land(game, name, of))];

    static ObjectId Token(Game game, string subtype, PlayerId? of = null) => Tokens(game, of).First(x => x.Card.Subtypes.Contains(subtype)).Id;

    static int Kind(Game game, string subtype, PlayerId? of = null) => game.State.Battlefield.Count(x => x.Controller == (of ?? P0) && Now(game, x.Id).Subtypes.Contains(subtype));

    /// <summary>What each token of a player is, "2/2 Green Creature Wolf", in order.</summary>
    static string Made(Game game, PlayerId? of = null) => string.Join("; ", Tokens(game, of).Select(x => Looks(game, x.Id)).Order());

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static PlayerId Whose(Game game, ObjectId id) => game.State.Object(id).Controller;

    static int Exiles(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Exile.Count;

    static int Buried(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Graveyard.Count;

    /// <summary>The names of the cards in a player's hand, in order.</summary>
    static string InHand(Game game, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Hand.Select(x => game.State.Object(x).Card.Name).Order());

    static int Scried(Game game) => game.Log.OfType<Scryed>().Where(x => !x.Surveil).Sum(x => x.Top.Count + x.Bottom.Count);

    /// <summary>The turn's lore counter, given by the engine as the first main phase begins, and the chapter it brings.</summary>
    static void Page(Game game, int times = 1)
    {
        for (; times > 0; times--)
            Combat(game, Step.Main1, null);
    }

    /// <summary>A player's next turn, its untap step carried out.</summary>
    static void Turn(Game game, PlayerId player)
    {
        Next(game, player, Step.Untap);
        Combat(game, Step.Untap, []);
        Begin(game, Step.Main1, player);
    }

    /// <summary>Has the next dice come up as said.</summary>
    static void Load(Game game, Func<int, int, bool> wanted, int sides = 20)
    {
        while (true)
        {
            var copy = game.Rng.Copy();
            if (wanted(copy.Next(1, sides + 1), copy.Next(1, sides + 1)))
                return;
            game.Rng.Next(1, sides + 1);
        }
    }

    static void Load(Game game, int number, int sides = 20) => Load(game, (x, _) => x == number, sides);

    static LegalAction Way(Game game, ObjectId card, PlayerId? by = null)
    {
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).FirstOrDefault(x => x is CastSpell cast && cast.Card == card || x is PlayLand land && land.Card == card);
    }

    /// <summary>Whether a card can be cast or played, from wherever it is, with just this mana.</summary>
    static bool MayPlay(Game game, ObjectId card, string mana = "", PlayerId? by = null)
    {
        Pool(game, mana, by);
        return Way(game, card, by) is not null;
    }

    /// <summary>Casts or plays a card from where it is for just this mana, all of which it takes.</summary>
    static void PlayFrom(Game game, ObjectId card, string mana = "", PlayerId? by = null, bool settle = true)
    {
        Pool(game, mana, by);
        var way = Way(game, card, by);
        Assert.True(way is not null, "can't be played");
        game.Take(way, by ?? P0);
        Assert.Equal(0, game.State.Player(by ?? P0).Pool.Total);
        if (settle)
            Settle(game);
    }

    static ObjectId PlayFrom(Game game, CardDefinition card, string mana, PlayerId? by = null, bool settle = true)
    {
        var id = Hold(game, card, by);
        PlayFrom(game, id, mana, by, settle);
        return id;
    }

    /// <summary>Steps to where blockers are declared; whether the one blocks the other.</summary>
    static bool Blocks(Game game, ObjectId blocker, ObjectId attacker, bool asked = true)
    {
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers })
            Combat(game, step, [attacker], asked ? [(blocker, attacker)] : []);
        Assert.True(game.State.Object(attacker).Attacking, "didn't attack");
        var blocked = game.State.Object(blocker).Blocking == attacker;
        game.Emit(new CombatEnded());
        game.Emit(new Untapped(attacker));
        return blocked;
    }

    /// <summary>Whether a creature attacks in the combat of its controller's turn.</summary>
    static bool Attacks(Game game, ObjectId attacker, bool asked = true)
    {
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers })
            Combat(game, step, asked ? [attacker] : []);
        var attacks = game.State.Object(attacker).Attacking;
        game.Emit(new CombatEnded());
        game.Emit(new Untapped(attacker));
        return attacks;
    }

    // ---- Sagas ----

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Founding_the_Third_Path_casts_a_cheap_spell_of_the_hand_for_nothing(int chapter)
    {
        var game = Start(new Do("P1", number: chapter));
        var (shock, dear) = (Hold(game, "Shock"), Hold(game, "Divination"));
        var bear = Hold(game, Bear);
        var saga = Play(game, "Founding the Third Path", "{1}{U}");
        Assert.Equal((chapter == 1 ? Zone.Graveyard : Zone.Hand, Zone.Hand, Zone.Hand, chapter == 1 ? 18 : 20), (In(game, shock), In(game, dear), In(game, bear), Life(game, P1)));
        Assert.Equal((chapter, chapter == 1 ? 0 : 4, Zone.Battlefield), (Counters(game, saga, "lore"), Buried(game, P1), In(game, saga)));
        Page(game);
        Assert.Equal((chapter == 1 ? Zone.Battlefield : Zone.Graveyard, 4), (In(game, saga), Buried(game, P1)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Founding_the_Third_Path_copies_a_spell_of_the_graveyard_that_must_be_paid_for(bool mana)
    {
        var game = Start(new Do("Shock|P1", number: 3));
        var (shock, theirs, bear) = (Bury(game, "Shock"), Bury(game, "Shock", P1), Bury(game, Bear));
        var saga = Play(game, "Founding the Third Path", "{1}{U}", settle: false);
        var mountain = Put(game, "Mountain");
        if (!mana) Tap(game, mountain);
        Settle(game);
        Assert.Equal("Exile,Graveyard,Graveyard,Graveyard", Zones(game, shock, theirs, bear, saga));
        Assert.Equal((mana ? 18 : 20, true), (Life(game, P1), Tapped(game, mountain)));
    }

    [Fact]
    public void The_Eleventh_Hour_finds_a_Doctor_makes_their_friend_and_a_Prisoner_Zero()
    {
        var game = Start(new Do("The Fifth Doctor|Foe"));
        var (who, other) = (Top(game, "The Fifth Doctor"), Top(game, "Serra Angel"));
        var saga = Play(game, "The Eleventh Hour", "{3}{U}");
        Assert.Equal((Zone.Hand, Zone.Library), (In(game, who), In(game, other)));
        Assert.False(MayPlay(game, who, "{1}{W}{U}"));
        Page(game);
        Assert.Equal((2, 1, 1), (Tokens(game).Count, Kind(game, "Food"), Kind(game, "Human")));
        var human = Token(game, "Human");
        Assert.Equal("1/1 White Creature Human", Looks(game, human));
        Assert.Equal((true, false, false), (MayPlay(game, who, "{1}{W}{U}"), MayPlay(game, who, "{W}{U}"), MayPlay(game, Hold(game, Bear), "{G}")));
        Assert.False(MayPlay(game, Hold(game, "The Fifth Doctor", P1), "{1}{W}{U}", P1));
        var foe = Put(game, Creature("Foe", 3, 4, "Bear", "{2}{R}"), P1);
        Count(game, foe, "+1/+1", 1);
        Page(game);
        var zero = Assert.Single(Tokens(game), x => x.Card.Name == "Prisoner Zero");
        Assert.Equal(("3/4 Red Creature Alien", true, Zone.Graveyard, "4/5"), (Looks(game, zero.Id), Now(game, zero.Id).Supertypes.Contains("Legendary"), In(game, saga), PT(game, foe)));
    }

    [Fact]
    public void Vault_101_Birthday_Party_makes_a_soldier_and_food_then_dresses_up()
    {
        var game = Start(new Do("Bonesplitter|Pacifism|Foe|Human"));
        var (foe, sword, aura) = (Foe(game), Bury(game, "Bonesplitter"), Hold(game, "Pacifism"));
        var saga = Play(game, "Vault 101: Birthday Party", "{3}{W}");
        Assert.Equal(2, Tokens(game).Count);
        var (soldier, food) = (Token(game, "Soldier"), Token(game, "Food"));
        Assert.Equal("1/1 White Creature Human Soldier", Looks(game, soldier));
        Pay(game, food, "{2}{T}");
        Assert.Equal((23, 1), (Life(game), Tokens(game).Count));
        Page(game);
        Assert.Equal((Zone.Battlefield, (ObjectId?)soldier, "3/1", Zone.Hand), (In(game, sword), game.State.Object(sword).AttachedTo, PT(game, soldier), In(game, aura)));
        Page(game);
        Assert.Equal((Zone.Battlefield, (ObjectId?)foe, Zone.Graveyard), (In(game, aura), game.State.Object(aura).AttachedTo, In(game, saga)));
    }

    [Fact]
    public void Oath_of_the_Grey_Host_feeds_both_then_takes_three_and_brings_spirits()
    {
        var game = Start();
        var saga = Play(game, "Oath of the Grey Host", "{3}{B}");
        Assert.Equal((1, 1, 1, 1), (Kind(game, "Food"), Tokens(game).Count, Kind(game, "Food", P1), Tokens(game, P1).Count));
        Page(game);
        Assert.Equal((17, 20, 1, 0, 2), (Life(game, P1), Life(game), Kind(game, "Treasure"), Kind(game, "Treasure", P1), Tokens(game).Count));
        Page(game);
        var spirits = Tokens(game).Where(x => x.Card.Subtypes.Contains("Spirit")).ToList();
        Assert.Equal(3, spirits.Count);
        Assert.All(spirits, x => Assert.Equal(("1/1 White Creature Spirit", true, true), (Looks(game, x.Id), x.Tapped, Has(game, x.Id, "Flying"))));
        Assert.Equal(Zone.Graveyard, In(game, saga));
    }

    [Fact]
    public void Chainers_Torment_drains_twice_and_ends_in_a_horror_of_half_your_life()
    {
        var game = Start();
        var bear = Foe(game);
        var saga = Play(game, "Chainer's Torment", "{3}{B}");
        Assert.Equal((18, 22, 0), (Life(game, P1), Life(game), Damage(game, bear)));
        Page(game);
        Assert.Equal((16, 24), (Life(game, P1), Life(game)));
        game.Emit(new LifeChanged(P0, -3, "test"));
        Page(game);
        // Half of 21, rounded up.
        Assert.Equal(("11/11 Black Creature Horror Nightmare", 10, 16, Zone.Graveyard), (Made(game), Life(game), Life(game, P1), In(game, saga)));
        Assert.Contains(game.Log.OfType<DamageDealt>(), x => x.Source == Tokens(game)[0].Id && x.Target == TargetRef.Of(P0) && x.Amount == 11);
    }

    [Fact]
    public void The_Flux_burns_a_foe_lends_four_cards_and_ends_in_six_red_mana()
    {
        var game = Start(new Do("P1"));
        var (foe, mine) = (Foe(game, toughness: 5), Mine(game));
        var saga = Play(game, "The Flux", "{2}{R}{R}");
        Assert.Equal((4, 0), (Damage(game, foe), Damage(game, mine)));
        for (var chapter = 2; chapter <= 5; chapter++)
        {
            var (under, top) = (Top(game, "Shock"), Top(game, "Shock"));
            Page(game);
            Assert.Equal("Exile,Library", Zones(game, top, under));
            Assert.Equal((false, true), (MayPlay(game, top), MayPlay(game, top, "{R}")));
            if (chapter == 2)
                PlayFrom(game, top, "{R}");
            Next(game, P0);
            Assert.False(chapter > 2 && MayPlay(game, top, "{R}"));
        }
        Assert.Equal((18, 5), (Life(game, P1), Counters(game, saga, "lore")));
        Pool(game, "");
        Count(game, saga, "lore", 1);
        Assert.Equal((6, 6, Zone.Graveyard), (game.P0().Pool.Total, game.P0().Pool.Of(Color.Red), In(game, saga)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void In_the_Darkness_Bind_Them_makes_three_wraiths_then_borrows_a_creature(bool take)
    {
        var game = Start(new Do(take ? "Foe|Wraith" : "Wraith", few: true));
        var (foe, other) = (Tap(game, Foe(game)), Foe(game, "Other"));
        var saga = Play(game, "In the Darkness Bind Them", "{2}{U}{B}{R}");
        Assert.Equal(("3/3 Black Creature Wraith", 1), (Made(game), game.P0().RingTempted));
        Assert.Equal((true, Token(game, "Wraith")), (Has(game, Token(game, "Wraith"), "Menace"), Game.RingBearerOf(game.State, P0).Id));
        Page(game, 2);
        Assert.Equal((3, 3), (Kind(game, "Wraith"), game.P0().RingTempted));
        Page(game);
        Assert.Equal((take ? P0 : P1, P1, !take, take), (Whose(game, foe), Whose(game, other), Tapped(game, foe), Has(game, foe, "Haste")));
        Assert.Equal((4, 3, Zone.Graveyard), (game.P0().RingTempted, Kind(game, "Wraith"), In(game, saga)));
        Next(game, P1);
        Assert.Equal((P1, false), (Whose(game, foe), Has(game, foe, "Haste")));
    }

    [Fact]
    public void Kiora_Bests_the_Sea_God_holds_their_permanents_down_and_keeps_one()
    {
        var game = Start(new Do("Foe|P1"));
        var (foe, relic, mine) = (Foe(game), Put(game, Relic, P1), Mine(game));
        var plains = Put(game, "Plains", P1);
        var saga = Play(game, "Kiora Bests the Sea God", "{5}{U}{U}");
        Assert.Equal(("8/8 Blue Creature Kraken", true), (Made(game), Has(game, Token(game, "Kraken"), "Hexproof")));
        Page(game);
        Assert.Equal("True,True,False,False", string.Join(",", Tapped(game, foe), Tapped(game, relic), Tapped(game, plains), Tapped(game, mine)));
        Turn(game, P1);
        Assert.Equal((true, true), (Tapped(game, foe), Tapped(game, relic)));
        Turn(game, P0);
        Page(game);
        Assert.Equal((P0, false, P1, true, Zone.Graveyard), (Whose(game, foe), Tapped(game, foe), Whose(game, relic), Tapped(game, relic), In(game, saga)));
        Turn(game, P1);
        Assert.Equal((P0, false), (Whose(game, foe), Tapped(game, relic)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Vault_13_Dwellers_Journey_keeps_a_permanent_of_each_until_its_end(bool early)
    {
        var game = Start(new Do("Mine|Foe"));
        var (mine, foe, other) = (Mine(game), Foe(game), Put(game, Relic, P1));
        Count(game, mine, "+1/+1", 1);
        var saga = Play(game, "Vault 13: Dweller's Journey", "{3}{W}");
        Assert.Equal("Exile,Exile,Battlefield", Zones(game, mine, foe, other));
        Page(game);
        Assert.Equal((22, 20, 2), (Life(game), Life(game, P1), Scried(game)));
        if (early) Dies(game, saga);
        else Page(game);
        Assert.Equal("Battlefield,Battlefield,Graveyard", Zones(game, mine, foe, saga));
        Assert.Equal((P0, P1, "2/2"), (Whose(game, mine), Whose(game, foe), PT(game, mine)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_Trickster_Gods_Heist_exchanges_creatures_then_things_then_life(bool yes)
    {
        var game = Start(new Do("Mine|Foe|Relic|Idol|P1", yes: yes));
        var (mine, foe, relic) = (Mine(game), Foe(game), Put(game, Relic, P0));
        var idol = Put(game, Thing("Idol", "{1}", "Artifact"), P1);
        var saga = Play(game, "The Trickster-God's Heist", "{2}{U}{B}");
        Assert.Equal(yes ? (P1, P0) : (P0, P1), (Whose(game, mine), Whose(game, foe)));
        Page(game);
        Assert.Equal(yes ? (P1, P0) : (P0, P1), (Whose(game, relic), Whose(game, idol)));
        Page(game);
        Assert.Equal((17, 23, Zone.Graveyard), (Life(game, P1), Life(game), In(game, saga)));
        Next(game, P1);
        Assert.Equal(yes ? (P1, P0) : (P0, P1), (Whose(game, mine), Whose(game, foe)));
    }

    [Theory]
    [InlineData(3)]
    [InlineData(0)]
    public void Vault_112_Sadistic_Simulation_stuns_twice_and_plays_one_of_the_cards_paid_for(int pay)
    {
        var game = Start(new Do("Shock|P1", number: pay, yes: pay > 0));
        var (foe, other) = (Foe(game), Foe(game, "Other"));
        var saga = Play(game, "Vault 112: Sadistic Simulation", "{2}{U}{R}");
        Assert.Equal((true, 1, false, 2), (Tapped(game, foe), Counters(game, foe, "stun"), Tapped(game, other), game.P0().Energy));
        Page(game);
        Assert.Equal((2, 4), (Counters(game, foe, "stun"), game.P0().Energy));
        foreach (var card in game.P0().Library)
            game.MoveToZone(card, Zone.Hand);
        for (var i = 0; i < 5; i++)
            Put(game, "Shock", zone: Zone.Library);
        Page(game);
        Assert.Equal((4 - pay, 5 - pay, pay > 0 ? 2 : 0, pay > 0 ? 18 : 20), (game.P0().Energy, Library(game), Exiles(game), Life(game, P1)));
        Assert.Equal(Zone.Graveyard, In(game, saga));
    }

    [Fact]
    public void Vault_112_Sadistic_Simulation_needs_no_target_for_its_energy()
    {
        var game = Start();
        Play(game, "Vault 112: Sadistic Simulation", "{2}{U}{R}");
        Assert.Equal(2, game.P0().Energy);
    }

    [Fact]
    public void Rediscover_the_Way_takes_one_of_three_twice_and_doubles_strikes_for_spells()
    {
        var game = Start(new Do("Wanted|Mine"));
        var fourth = Top(game, Creature("Fourth"));
        var (third, wanted, first) = (Top(game, Creature("Third")), Top(game, Creature("Wanted")), Top(game, Creature("First")));
        var saga = Play(game, "Rediscover the Way", "{U}{R}{W}");
        Assert.Equal(("Wanted", fourth), (InHand(game), game.P0().Library[0]));
        Assert.Equal(new[] { first, third }.ToHashSet(), game.P0().Library.TakeLast(2).ToHashSet());
        Page(game);
        Assert.Equal((2, 42), (Hand(game), Library(game)));
        var (mine, foe) = (Mine(game), Foe(game));
        Page(game);
        Assert.Equal((Zone.Graveyard, false), (In(game, saga), Has(game, mine, "DoubleStrike")));
        PlayFrom(game, Creature("Another"), "{1}{G}");
        Assert.False(Has(game, mine, "DoubleStrike"));
        PlayFrom(game, Relic, "{1}");
        Assert.Equal((true, false), (Has(game, mine, "DoubleStrike"), Has(game, foe, "DoubleStrike")));
        Next(game, P0);
        PlayFrom(game, Relic, "{1}");
        Assert.False(Has(game, mine, "DoubleStrike"));
    }

    [Fact]
    public void The_Last_Ronin_destroys_all_returns_a_creature_and_strengthens_a_lone_attacker()
    {
        var game = Start(new Do("Buried"));
        var (mine, foe, old) = (Mine(game), Foe(game), Bury(game, Creature("Buried")));
        var theirs = Bury(game, Creature("Theirs"), P1);
        var saga = Play(game, "The Last Ronin", "{4}{B}{G}");
        Assert.Equal("Graveyard,Graveyard", Zones(game, mine, foe));
        Page(game);
        Assert.Equal((36, Zone.Hand, 1, Zone.Graveyard), (Library(game), In(game, old), Hand(game), In(game, theirs)));
        var (one, two) = (Mine(game, "One"), Mine(game, "Two"));
        Page(game);
        Assert.Equal(Zone.Graveyard, In(game, saga));
        Combat(game, Step.BeginCombat, [one]);
        Combat(game, Step.DeclareAttackers, [one]);
        Assert.Equal(("5/5", 3, "2/2"), (PT(game, one), Counters(game, one), PT(game, two)));
        Assert.True(Has(game, one, "Trample") && Has(game, one, "Lifelink") && Has(game, one, "Indestructible"));
        Next(game, P1);
        Assert.Equal(("5/5", false), (PT(game, one), Has(game, one, "Lifelink")));
    }

    [Fact]
    public void The_Last_Ronin_gives_two_attackers_nothing()
    {
        var game = Start();
        var saga = Put(game, "The Last Ronin");
        Settle(game);
        Page(game, 2);
        var (one, two) = (Mine(game, "One"), Mine(game, "Two"));
        Assert.Equal(Zone.Graveyard, In(game, saga));
        Combat(game, Step.BeginCombat, [one, two]);
        Combat(game, Step.DeclareAttackers, [one, two]);
        Assert.Equal(("2/2", "2/2", true), (PT(game, one), PT(game, two), game.State.Object(one).Attacking));
    }

    const string Jin = "Jin-Gitaxias // The Great Synthesis";

    [Fact]
    public void Jin_Gitaxias_draws_for_dear_spells_that_are_no_creatures()
    {
        var game = Start(new Do("Jin-Gitaxias"), new Do("Jin-Gitaxias"));
        var it = Play(game, Jin, "{3}{U}{U}");
        Assert.Equal(("5/5", 0), (PT(game, it), Hand(game)));
        PlayFrom(game, Trick(cost: "{2}"), "{2}");
        PlayFrom(game, Creature("Dear", cost: "{3}{G}"), "{3}{G}");
        PlayFrom(game, Trick(cost: "{3}"), "{3}", P1);
        Assert.Equal(0, Hand(game));
        PlayFrom(game, Trick(cost: "{3}"), "{3}", settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal((1, 1), (Hand(game), game.State.Stack.Count));
        Settle(game);
        foreach (var (mana, damage) in new[] { ("{1}{R}", 0), ("{2}{R}", 2) })
        {
            var shock = Hold(game, "Shock", P1);
            Pool(game, mana, P1);
            game.Take(Way(game, shock, P1), P1);
            Settle(game);
            Assert.Equal((damage, Zone.Graveyard), (Damage(game, it), In(game, shock)));
        }
    }

    [Fact]
    public void Jin_Gitaxias_becomes_The_Great_Synthesis_with_seven_cards_in_hand_and_returns()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, Jin, "{3}{U}{U}");
        for (var i = 0; i < 4; i++)
            Hold(game, Creature("Card " + i));
        var shocks = new[] { Hold(game, "Shock"), Hold(game, "Shock") };
        Assert.False(Offered(game, it, "{3}{U}"));
        var angel = Hold(game, "Serra Angel");
        OnlyAsASorcery(game, it, "{3}{U}");
        Pay(game, it, "{3}{U}");
        Assert.Equal(("Blue Enchantment Saga", "The Great Synthesis", 1, 14), (Looks(game, it), game.State.Object(it).Card.Name, Counters(game, it, "lore"), Hand(game)));
        Next(game, P1);
        Assert.Equal(14, Hand(game));
        Next(game, P0);
        var (mine, foe, praetor) = (Mine(game), Foe(game), Foe(game, "Praetor", type: "Phyrexian"));
        Page(game);
        Assert.Equal("Hand,Hand,Battlefield,Battlefield", Zones(game, mine, foe, praetor, it));
        Assert.Equal((15, 1), (Hand(game), Hand(game, P1)));
        Page(game);
        Assert.Equal((16, Zone.Graveyard, Zone.Graveyard, Zone.Battlefield, Zone.Battlefield), (Life(game, P1), In(game, shocks[0]), In(game, shocks[1]), In(game, angel), In(game, mine)));
        Assert.Equal(("5/5 Blue Creature Phyrexian Praetor", P0, 7), (Looks(game, it), Whose(game, it), Hand(game)));
        // The Saga is gone, and with it the hand without a limit.
        Hold(game, Bear);
        Next(game, P1);
        Assert.Equal(7, Hand(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_Huntsmans_Redemption_makes_a_beast_trades_a_creature_and_strengthens_two(bool yes)
    {
        var game = Start(new Do("Mine|Second|Fodder|Wanted", yes: yes));
        var (wanted, fodder) = (Top(game, Creature("Wanted")), Mine(game, "Fodder"));
        var saga = Play(game, "The Huntsman's Redemption", "{2}{G}");
        Assert.Equal("3/3 Green Creature Beast", Made(game));
        Page(game);
        Assert.Equal((yes ? Zone.Graveyard : Zone.Battlefield, yes ? Zone.Hand : Zone.Library), (In(game, fodder), In(game, wanted)));
        var (mine, second, third) = (Mine(game), Mine(game, "Second"), Foe(game));
        Page(game);
        Assert.Equal(("4/4", "4/4", "2/2", Zone.Graveyard), (PT(game, mine), PT(game, second), PT(game, third), In(game, saga)));
        Assert.Equal((true, true, false), (Has(game, mine, "Trample"), Has(game, second, "Trample"), Has(game, third, "Trample")));
        Next(game, P1);
        Assert.Equal(("2/2", false), (PT(game, mine), Has(game, second, "Trample")));
    }

    [Fact]
    public void Age_of_Ultron_destroys_a_creature_makes_a_robot_and_arms_the_artifact_creatures()
    {
        var game = Start(new Do("Robot|Foe"));
        var (foe, robot) = (Foe(game), Put(game, Robot("Robot"), P1));
        var (mine, tin) = (Mine(game), Put(game, Robot("Tin"), P0));
        var saga = Play(game, "Age of Ultron", "{4}{B}");
        Assert.Equal("Graveyard,Battlefield,Battlefield", Zones(game, foe, robot, mine));
        Page(game);
        Assert.Equal(("2/2 Colorless Artifact Creature Robot Villain", ""), (Made(game), Made(game, P1)));
        Page(game);
        var token = Tokens(game)[0].Id;
        Assert.Equal(("3/3", "3/3", "2/2", "2/2", Zone.Graveyard), (PT(game, token), PT(game, tin), PT(game, mine), PT(game, robot), In(game, saga)));
        Assert.Equal((true, true, false, false), (Has(game, token, "Deathtouch"), Has(game, tin, "Deathtouch"), Has(game, mine, "Deathtouch"), Has(game, robot, "Deathtouch")));
        Next(game, P1);
        Assert.Equal(("3/3", false), (PT(game, token), Has(game, token, "Deathtouch")));
    }

    [Fact]
    public void Dion_and_the_knights_fly_in_your_turn()
    {
        var game = Start();
        var (mine, theirs) = (Mine(game), Foe(game, type: "Knight"));
        var it = Play(game, "Dion, Bahamut's Dominant // Bahamut, Warden of Light", "{3}{W}");
        Assert.Equal("2/2 White Creature Knight", Made(game));
        var knight = Token(game, "Knight");
        Assert.Equal((true, true, false, false), (Has(game, it, "Flying"), Has(game, knight, "Flying"), Has(game, mine, "Flying"), Has(game, theirs, "Flying")));
        Next(game, P1);
        Assert.Equal((false, false, false), (Has(game, it, "Flying"), Has(game, knight, "Flying"), Has(game, theirs, "Flying")));
    }

    [Fact]
    public void Dion_becomes_Bahamut_who_lifts_the_others_destroys_and_turns_back()
    {
        var game = Start(new Do("Foe"));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Dion, Bahamut's Dominant // Bahamut, Warden of Light", "{3}{W}");
        var knight = Token(game, "Knight");
        OnlyAsASorcery(game, it, "{4}{W}{W}");
        Pay(game, it, "{4}{W}{W}{T}");
        Assert.Equal(("5/5 White Creature Enchantment Dragon Saga", true), (Looks(game, it), Has(game, it, "Flying")));
        Assert.Equal(("3/3", "3/3", "2/2", true, false), (PT(game, mine), PT(game, knight), PT(game, foe), Has(game, mine, "Flying"), Has(game, foe, "Flying")));
        Next(game, P1);
        Assert.Equal(("3/3", false), (PT(game, mine), Has(game, mine, "Flying")));
        Next(game, P0);
        Page(game);
        Assert.Equal(("4/4", true, 0, 2), (PT(game, mine), Has(game, mine, "Flying"), Counters(game, it), Counters(game, it, "lore")));
        Page(game);
        Assert.Equal((Zone.Graveyard, "3/3 White Creature Human Knight Noble", 2), (In(game, foe), Looks(game, it), Tokens(game).Count));
    }

    [Fact]
    public void Song_of_Freyalise_lends_mana_until_your_next_turn_and_ends_in_strength()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        var saga = Play(game, "Song of Freyalise", "{1}{G}");
        Assert.Equal(("BGRUW", ""), (TapsFor(game, mine), TapsFor(game, foe)));
        var late = Mine(game, "Late");
        Assert.Equal("", TapsFor(game, late));
        Next(game, P1);
        Assert.Equal("BGRUW", TapsFor(game, mine));
        Next(game, P0);
        Assert.Equal("", TapsFor(game, mine));
        Page(game);
        Assert.Equal(("BGRUW", "BGRUW"), (TapsFor(game, mine), TapsFor(game, late)));
        Page(game);
        Assert.Equal(("3/3", "3/3", "2/2", Zone.Graveyard), (PT(game, mine), PT(game, late), PT(game, foe), In(game, saga)));
        Assert.True(Has(game, mine, "Vigilance") && Has(game, mine, "Trample") && Has(game, mine, "Indestructible") && !Has(game, foe, "Trample"));
        Next(game, P1);
        Assert.Equal(("3/3", false, false), (PT(game, mine), Has(game, mine, "Vigilance"), Has(game, mine, "Indestructible")));
    }

    [Theory]
    [InlineData("Foe")]
    [InlineData("Plains")]
    public void Jill_returns_up_to_one_other_nonland_permanent(string wanted)
    {
        var game = Start(new Do(wanted, few: true));
        var (foe, plains) = (Foe(game), Put(game, "Plains", P1));
        var it = Play(game, "Jill, Shiva's Dominant // Shiva, Warden of Ice", "{2}{U}");
        Assert.Equal((wanted == "Foe" ? Zone.Hand : Zone.Battlefield, Zone.Battlefield, Zone.Battlefield), (In(game, foe), In(game, plains), In(game, it)));
    }

    [Fact]
    public void Jill_becomes_Shiva_who_mesmerizes_taps_their_lands_and_turns_back()
    {
        var game = Start(new Do("Mine|Foe"));
        var it = Put(game, "Jill, Shiva's Dominant // Shiva, Warden of Ice");
        Settle(game);
        var (mine, foe) = (Mine(game), Foe(game));
        var (plains, forest) = (Put(game, "Plains", P1), Put(game, "Forest", P0));
        Tap(game, forest);
        OnlyAsASorcery(game, it, "{3}{U}{U}");
        Pay(game, it, "{3}{U}{U}{T}");
        Assert.Equal(("4/5 Blue Creature Enchantment Elemental Saga", 1), (Looks(game, it), Counters(game, it, "lore")));
        Assert.False(Blocks(game, foe, mine));
        Next(game, P1);
        Next(game, P0);
        Assert.True(Blocks(game, foe, mine));
        Page(game);
        Assert.False(Blocks(game, foe, mine));
        Turn(game, P0);
        Page(game);
        Assert.Equal((true, false), (Tapped(game, plains), Tapped(game, forest)));
        Assert.Equal(("2/2 Blue Creature Human Noble Warrior", Zone.Hand), (Looks(game, it), In(game, mine)));
    }

    // ---- Rolls ----

    [Theory]
    [InlineData(3, 3, "discard")]
    [InlineData(4, 3, "return")]
    [InlineData(12, 3, "return")]
    [InlineData(13, 3, "draw")]
    [InlineData(20, 1, "draw")]
    [InlineData(20, 0, "reanimate")]
    public void The_Deck_of_Many_Things_subtracts_the_hand_from_the_roll(int roll, int cards, string what)
    {
        var game = Start();
        var it = Play(game, "The Deck of Many Things", "{5}");
        var (mine, theirs) = (Bury(game, Trick("Old")), Bury(game, Creature("Theirs"), P1));
        for (var i = 0; i < cards; i++)
            Hold(game, Creature("Card " + i));
        Load(game, roll);
        Pay(game, it, "{2}{T}");
        Assert.Equal(roll, Assert.Single(game.LastDice));
        Assert.Equal(what switch { "discard" => 0, "return" => cards + 1, "draw" => cards + 2, _ => cards }, Hand(game));
        Assert.Equal((what == "return" ? Zone.Hand : Zone.Graveyard, what == "draw" ? 38 : 40), (In(game, mine), Library(game)));
        Assert.Equal((what == "reanimate" ? Zone.Battlefield : Zone.Graveyard, what == "reanimate" ? P0 : P1), (In(game, theirs), Whose(game, theirs)));
        if (what != "reanimate")
            return;
        Assert.False(game.P1().Lost);
        Dies(game, theirs);
        Assert.Equal((true, false), (game.P1().Lost, game.P0().Lost));
    }

    [Theory]
    [InlineData(9, Zone.Library)]
    [InlineData(10, Zone.Hand)]
    [InlineData(19, Zone.Hand)]
    [InlineData(20, Zone.Battlefield)]
    public void Loathsome_Troll_comes_back_as_far_as_its_roll(int roll, Zone to)
    {
        var game = Start();
        var it = Play(game, "Loathsome Troll", "{3}{G}{G}");
        Assert.Equal(("6/2", false), (PT(game, it), Offered(game, it, "{3}{G}")));
        Dies(game, it);
        Load(game, roll);
        Pay(game, it, "{3}{G}");
        Assert.Equal((to, to == Zone.Battlefield, to == Zone.Library), (In(game, it), game.State.Object(it).Tapped, game.P0().Library[0] == it));
    }

    [Theory]
    [InlineData(9, "", Zone.Hand)]
    [InlineData(10, "top", Zone.Library)]
    [InlineData(19, "bottom", Zone.Library)]
    [InlineData(20, "", Zone.Battlefield)]
    public void Power_of_Persuasion_returns_hides_or_steals_a_creature(int roll, string says, Zone to)
    {
        var game = Start(new Do("Foe", yes: says != "top"), new Do(yes: says == "top"));
        var foe = Foe(game);
        Load(game, roll);
        Play(game, "Power of Persuasion", "{2}{U}");
        Assert.Equal(to, In(game, foe));
        if (to == Zone.Library)
            Assert.Equal(says == "top" ? 0 : 40, game.P1().Library.IndexOf(foe));
        if (roll < 20)
            return;
        Assert.Equal(P0, Whose(game, foe));
        Next(game, P1);
        Assert.Equal(P0, Whose(game, foe));
        Next(game, P0);
        Assert.Equal(P0, Whose(game, foe));
        Next(game, P1);
        Assert.Equal(P1, Whose(game, foe));
    }

    [Theory]
    [InlineData(9, 2, 0)]
    [InlineData(10, 1, 1)]
    [InlineData(19, 1, 1)]
    [InlineData(20, 0, 2)]
    public void Druid_of_the_Emerald_Grove_finds_lands_and_rolls_where_they_go(int roll, int hand, int play)
    {
        var game = Start();
        Load(game, roll);
        var it = Play(game, "Druid of the Emerald Grove", "{3}{G}");
        Assert.Equal(("2/2", hand, play, 38), (PT(game, it), Hand(game), On(game, "Forest"), Library(game)));
        Assert.All(game.State.Battlefield.Where(x => x.Card.Name == "Forest"), x => Assert.True(x.Tapped));
        Assert.Equal(1, game.Log.OfType<LibraryShuffled>().Count(x => x.Player == P0));
    }

    [Theory]
    [InlineData(14, true)]
    [InlineData(15, false)]
    public void Berserkers_Frenzy_forces_the_chosen_to_block_or_chooses_the_blocks(int high, bool forced)
    {
        // The defending player would rather not block.
        var game = Start(new Do("Foe|Mine"), new Asked(new Do()));
        var (mine, foe, other) = (Mine(game), Foe(game), Foe(game, "Other"));
        Load(game, (x, y) => Math.Max(x, y) == high && x != y);
        Play(game, "Berserker's Frenzy", "{2}{R}");
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers })
            Combat(game, step, [mine], (other, mine));
        Assert.Equal(forced ? (mine, null) : (null, (ObjectId?)mine), (game.State.Object(foe).Blocking, game.State.Object(other).Blocking));
    }

    [Fact]
    public void Berserkers_Frenzy_comes_too_late_once_blockers_are_declared()
    {
        var game = Start();
        var (it, mine) = (Hold(game, "Berserker's Frenzy"), Mine(game));
        Assert.True(MayPlay(game, it, "{2}{R}"));
        Combat(game, Step.BeginCombat, [mine]);
        Combat(game, Step.DeclareAttackers, [mine]);
        Assert.True(MayPlay(game, it, "{2}{R}"));
        Combat(game, Step.DeclareBlockers, [mine]);
        Assert.False(MayPlay(game, it, "{2}{R}"));
        Combat(game, Step.Main2, []);
        Assert.False(MayPlay(game, it, "{2}{R}"));
    }

    [Theory]
    [InlineData(9)]
    [InlineData(10)]
    [InlineData(19)]
    [InlineData(20)]
    public void Cone_of_Cold_taps_and_holds_as_it_rolls(int roll)
    {
        var game = Start();
        var (mine, foe, relic) = (Mine(game), Foe(game), Put(game, Relic, P1));
        Load(game, roll);
        Play(game, "Cone of Cold", "{3}{U}");
        Assert.Equal((false, true, false), (Tapped(game, mine), Tapped(game, foe), Tapped(game, relic)));
        Turn(game, P1);
        Assert.Equal(roll > 9, Tapped(game, foe));
        var late = PlayFrom(game, Creature("Late"), "{1}{G}", P1);
        Assert.Equal((roll == 20, false), (Tapped(game, late), Tapped(game, PlayFrom(game, Relic, "{1}", P1))));
        Turn(game, P0);
        Assert.False(Tapped(game, PlayFrom(game, Creature("Mine too"), "{1}{G}")));
        Assert.False(Tapped(game, Put(game, Creature("Later"), P1)));
        Turn(game, P1);
        Assert.Equal((false, false), (Tapped(game, foe), Tapped(game, late)));
    }

    [Theory]
    [InlineData(12, 2, 0)]
    [InlineData(13, 2, 2)]
    [InlineData(15, 0, 2)]
    public void Diviners_Portent_scries_first_with_luck_and_cards(int roll, int cards, int scried)
    {
        var game = Start();
        for (var i = 0; i < cards; i++)
            Hold(game, Creature("Card " + i));
        Load(game, roll);
        PlayFrom(game, Named("Diviner's Portent"), "{2}{U}{U}{U}");
        Assert.Equal((cards + 2, scried, 38), (Hand(game), Scried(game), Library(game)));
    }

    [Theory]
    [InlineData(12, false)]
    [InlineData(13, true)]
    public void Gales_Redirection_takes_a_spell_for_good(int roll, bool free)
    {
        var game = Start();
        Next(game, P1);
        var angel = PlayFrom(game, Creature("Ox", cost: "{W}{W}"), "{W}{W}", P1, settle: false);
        Load(game, roll);
        var it = PlayFrom(game, Named("Gale's Redirection"), "{3}{U}{U}");
        Assert.Equal("Exile,Graveyard", Zones(game, angel, it));
        Assert.False(MayPlay(game, angel, "{W}{W}", P1));
        Next(game, P0);
        Assert.Equal((free, true), (MayPlay(game, angel), MayPlay(game, angel, "{U}{U}")));
        PlayFrom(game, angel, free ? "" : "{U}{U}");
        Assert.Equal((Zone.Battlefield, P0), (In(game, angel), Whose(game, angel)));
    }

    [Theory]
    [InlineData(14, 1, true, 1)]
    [InlineData(15, 14, true, 2)]
    [InlineData(20, 14, false, 1)]
    public void Delina_makes_attacking_copies_and_may_roll_again(int first, int second, bool again, int copies)
    {
        var game = Start(new Do("Chief", yes: again));
        var chief = Put(game, Legend("Chief", 3, 3), P0);
        var it = Play(game, "Delina, Wild Mage", "{3}{R}");
        Combat(game, Step.BeginCombat, [it]);
        Load(game, (x, y) => x == first && y <= second);
        Combat(game, Step.DeclareAttackers, [it]);
        Assert.Equal((copies, Zone.Battlefield), (Tokens(game).Count, In(game, chief)));
        Assert.All(Tokens(game), x => Assert.Equal(("Chief", true, true, false, "3/3"), (x.Card.Name, x.Tapped, x.Attacking, Now(game, x.Id).Supertypes.Contains("Legendary"), PT(game, x.Id))));
        Combat(game, Step.DeclareBlockers, [it]);
        Combat(game, Step.CombatDamage, [it]);
        Assert.Equal(20 - 3 - 3 * copies, Life(game, P1));
        Combat(game, Step.EndCombat, [it]);
        Assert.Equal((0, Zone.Battlefield), (Tokens(game).Count, In(game, chief)));
    }

    // ---- What holds in a state of things, in one player's turn, or by a number ----

    [Theory]
    [InlineData(2, false)]
    [InlineData(3, true)]
    public void O_Naginata_stays_only_on_power_three_or_more(int power, bool stays)
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game, power: power, toughness: 9);
        var it = Play(game, "O-Naginata", "{1}");
        Pay(game, it, "{2}");
        Assert.Equal((stays ? mine : null, stays ? "6/9" : "2/9", stays), (game.State.Object(it).AttachedTo, PT(game, mine), Has(game, mine, "Trample")));
        if (!stays)
            return;
        Count(game, mine, "-1/-1", 3);
        Assert.Equal((mine, "3/6"), (game.State.Object(it).AttachedTo, PT(game, mine)));
        Count(game, mine, "-1/-1", 1);
        Assert.Equal(((ObjectId?)null, "-1/5", Zone.Battlefield), (game.State.Object(it).AttachedTo, PT(game, mine), In(game, it)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Skyshroud_Cutter_costs_life_for_the_other_player_beside_a_forest(bool forest)
    {
        var game = Start();
        Land(game, forest ? "Forest" : "Island");
        Land(game, "Forest", P1);
        var it = Hold(game, "Skyshroud Cutter");
        Assert.Equal(forest, MayPlay(game, it));
        PlayFrom(game, it, forest ? "" : "{3}{G}");
        Assert.Equal((forest ? 25 : 20, 20, "2/2"), (Life(game, P1), Life(game), PT(game, it)));
    }

    [Fact]
    public void Mirrodin_Besieged_by_the_Mirran_makes_a_myr_for_each_artifact_spell()
    {
        var game = Start(new Do(says: "Mirran"));
        Play(game, "Mirrodin Besieged", "{2}{U}");
        PlayFrom(game, Bear, "{1}{G}");
        PlayFrom(game, Trick("Theirs", "{1}"), "{1}", P1);
        Assert.Empty(Tokens(game));
        PlayFrom(game, Relic, "{1}");
        Assert.Equal("1/1 Colorless Artifact Creature Myr", Made(game));
        Begin(game, Step.End);
        Assert.Equal(0, Hand(game));
    }

    [Theory]
    [InlineData(14, true)]
    [InlineData(13, false)]
    public void Mirrodin_Besieged_by_the_Phyrexians_wins_with_fifteen_artifacts_buried(int buried, bool wins)
    {
        var game = Start(new Do("Relic", says: "Phyrexian"));
        Play(game, "Mirrodin Besieged", "{2}{U}");
        for (var i = 0; i < buried; i++)
            Bury(game, Relic);
        Bury(game, Bear);
        Bury(game, Relic, P1);
        Hold(game, Relic);
        PlayFrom(game, Relic, "{1}");
        Assert.Empty(Tokens(game));
        Begin(game, Step.End, P1);
        Assert.Equal(1, Hand(game));
        Begin(game, Step.End);
        Assert.Equal((1, "Forest", wins, false), (Hand(game), InHand(game), game.P1().Lost, game.P0().Lost));
    }

    [Fact]
    public void Arvinox_is_a_creature_beside_three_permanents_you_dont_own()
    {
        var game = Start();
        var it = Play(game, "Arvinox, the Mind Flail", "{4}{B}{B}{B}");
        var theirs = new[] { Put(game, Relic, P1), Put(game, Relic, P1), Foe(game) };
        Assert.Equal("Black Enchantment Horror", Looks(game, it).Replace(" Horror", "") + " Horror");
        foreach (var x in theirs)
        {
            Assert.False(Now(game, it).IsCreature);
            game.Emit(new ControlChanged(x, P0));
        }
        Assert.Equal("9/9 Black Creature Enchantment Horror", Looks(game, it));
        game.Emit(new ControlChanged(theirs[0], P1));
        Assert.False(Now(game, it).IsCreature);
    }

    [Theory]
    [InlineData("Savannah Lions", "{U}", true)]
    [InlineData("Shock", "{U}", false)]
    [InlineData("Plains", "", false)]
    public void Arvinox_takes_the_bottom_card_and_casts_permanents_of_them(string card, string mana, bool playable)
    {
        var game = Start();
        Enter(game, "Arvinox, the Mind Flail");
        var bottom = Put(game, card is "Savannah Lions" ? Creature("Savannah Lions", 2, 1, "Cat", "{W}") : Named(card), P1, Zone.Library);
        game.Emit(new LibraryShuffled(P1, game.P1().Library.Remove(bottom).Add(bottom)));
        Begin(game, Step.End);
        Assert.Equal((Zone.Exile, true, true, false), (In(game, bottom), game.State.Object(bottom).FaceDown, game.State.Object(bottom).IsKnownTo(P0), game.State.Object(bottom).IsKnownTo(P1)));
        Next(game, P1);
        Next(game, P0);
        Assert.Equal(playable, MayPlay(game, bottom, mana));
        if (!playable)
            return;
        Assert.False(MayPlay(game, bottom));
        PlayFrom(game, bottom, mana);
        Assert.Equal((Zone.Battlefield, P0, P1), (In(game, bottom), Whose(game, bottom), game.State.Object(bottom).Owner));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Lurker_is_out_of_reach_of_spells_until_it_attacks_or_blocks(bool attacks)
    {
        var game = Start(new Do("Lurker"));
        var it = Play(game, "Lurker", "{2}{G}");
        var (murder, tim) = (Hold(game, "Murder"), Put(game, "Prodigal Sorcerer"));
        Assert.Equal("2/3", PT(game, it));
        Dies(game, tim);
        Assert.False(MayPlay(game, murder, "{1}{B}{B}"));
        tim = Put(game, "Prodigal Sorcerer");
        Pay(game, tim, "{T}");
        Assert.Equal(1, Damage(game, it));
        Dies(game, tim);
        if (attacks)
            Fight(game, [it]);
        else
        {
            Next(game, P1);
            var foe = Foe(game, toughness: 9);
            Fight(game, [foe], (it, foe));
            Dies(game, foe);
        }
        Assert.True(MayPlay(game, murder, "{1}{B}{B}"));
        Next(game, attacks ? P1 : P0);
        Assert.False(MayPlay(game, murder, "{1}{B}{B}"));
    }

    [Theory]
    [InlineData(Zone.Hand)]
    [InlineData(Zone.Graveyard)]
    public void Timeline_Culler_warps_from_hand_or_graveyard(Zone from)
    {
        var game = Start();
        var it = Put(game, "Timeline Culler", zone: from);
        Assert.Equal((false, false), (MayPlay(game, it), MayPlay(game, it, "{1}")));
        PlayFrom(game, it, "{B}");
        Assert.Equal((Zone.Battlefield, 18, true, "2/2"), (In(game, it), Life(game), Has(game, it, "Haste"), PT(game, it)));
        Begin(game, Step.End);
        Assert.Equal(Zone.Exile, In(game, it));
        Next(game, P1);
        Next(game, P0);
        Assert.False(MayPlay(game, it, "{B}"));
        PlayFrom(game, it, "{B}{B}");
        Begin(game, Step.End);
        Assert.Equal((Zone.Battlefield, 18), (In(game, it), Life(game)));
        Dies(game, it);
        Begin(game, Step.Main1);
        game.Emit(new LifeChanged(P0, -17, "test"));
        Assert.False(MayPlay(game, it, "{B}{B}"));
    }

    [Fact]
    public void Timeline_Culler_is_cast_from_the_hand_for_its_mana_cost()
    {
        var game = Start(new Do(no: "warp"));
        var it = Play(game, "Timeline Culler", "{B}{B}", settle: false);
        Settle(game);
        Assert.Equal((Zone.Battlefield, 20), (In(game, it), Life(game)));
    }

    /// <summary>A game in which the first player has just this card for an opening hand, before the first turn.</summary>
    static Game Open(string card, IDecisionMaker first = null, IDecisionMaker second = null)
    {
        IDecisionMaker[] agents = [first ?? new Do(), second ?? new Do()];
        var game = Game.Start([Cards.DeckOf("A", (Named(card), 1), (Cards.Basic("Forest"), 40)), Cards.DeckOf("B", (Cards.Basic("Plains"), 41))], agents, seed: 1, handSize: 1, shuffle: false);
        _agents.Add(game, agents);
        return game;
    }

    [Theory]
    [InlineData(true, false, Zone.Graveyard)]
    [InlineData(true, true, Zone.Battlefield)]
    [InlineData(false, false, Zone.Battlefield)]
    public void Chancellor_of_the_Annex_revealed_at_the_start_taxes_their_first_spell(bool reveal, bool pays, Zone to)
    {
        var game = Open("Chancellor of the Annex", new Do(yes: reveal), new Do(yes: pays));
        game.Emit(new TurnBegan(1, P0));
        Begin(game, Step.Main1);
        var mine = PlayFrom(game, Relic, "{1}");
        Assert.Equal(Zone.Battlefield, In(game, mine));
        Next(game, P1);
        foreach (var first in new[] { true, false })
        {
            var spell = Hold(game, Relic, P1);
            Pool(game, "{2}", P1);
            game.Take(Way(game, spell, P1), P1);
            Settle(game);
            Assert.Equal((first ? to : Zone.Battlefield, first && reveal && pays ? 0 : 1), (In(game, spell), game.P1().Pool.Total));
        }
    }

    [Theory]
    [InlineData("{1}", Zone.Graveyard, 0)]
    [InlineData("{2}", Zone.Battlefield, 0)]
    public void Chancellor_of_the_Annex_in_play_taxes_each_of_their_spells(string mana, Zone to, int left)
    {
        var game = Start();
        var it = Play(game, "Chancellor of the Annex", "{4}{W}{W}{W}");
        Assert.Equal(("5/6", true), (PT(game, it), Has(game, it, "Flying")));
        Assert.Equal(Zone.Battlefield, In(game, PlayFrom(game, Relic, "{1}")));
        Next(game, P1);
        for (var i = 0; i < 2; i++)
        {
            var spell = Hold(game, Relic, P1);
            Pool(game, mana, P1);
            game.Take(Way(game, spell, P1), P1);
            Settle(game);
            Assert.Equal((to, left), (In(game, spell), game.P1().Pool.Total));
        }
    }

    [Fact]
    public void Yuriko_lets_nobody_act_in_combat_and_sharpens_a_lone_attacker()
    {
        var game = Start();
        var (mine, tim, elf) = (Mine(game), Put(game, "Prodigal Sorcerer"), Put(game, "Llanowar Elves", P1));
        var it = Play(game, "Yuriko, Blade of the Mighty", "{3}{W}");
        var (trick, theirs) = (Hold(game, Trick()), Hold(game, Trick(), P1));
        foreach (var step in new[] { Step.Main1, Step.BeginCombat, Step.DeclareAttackers, Step.CombatDamage, Step.EndCombat, Step.Main2 })
        {
            Combat(game, step, [mine]);
            var main = step is Step.Main1 or Step.Main2;
            Assert.Equal((main, main, main, "G"), (MayPlay(game, trick, "{1}"), MayPlay(game, theirs, "{1}", P1), Offered(game, tim), TapsFor(game, elf)));
            if (step == Step.DeclareAttackers)
                Assert.Equal((true, false), (Has(game, mine, "DoubleStrike"), Has(game, it, "DoubleStrike")));
        }
        Assert.Equal(16, Life(game, P1));
        Next(game, P0);
        Assert.False(Has(game, mine, "DoubleStrike"));
        Combat(game, Step.BeginCombat, [mine, it]);
        Combat(game, Step.DeclareAttackers, [mine, it]);
        Assert.False(Has(game, mine, "DoubleStrike"));
    }

    [Fact]
    public void Baldin_has_all_creatures_fight_with_their_toughness_in_your_turn()
    {
        var game = Start(new Do("Mine|Baldin, Century Herdmaster"));
        var (mine, foe) = (Mine(game, power: 1, toughness: 4), Foe(game, power: 9, toughness: 7));
        var it = Play(game, "Baldin, Century Herdmaster", "{4}{W}{W}");
        Assert.Equal("0/7", PT(game, it));
        Hold(game, Bear);
        Hold(game, Bear);
        Fight(game, [it, mine], (foe, it));
        // Two cards in hand: the herdmaster is 0/9, the other 1/6.
        Assert.Equal(("0/9", "1/6", 14, 9 - 2), (PT(game, it), PT(game, mine), Life(game, P1), Damage(game, it)));
        Assert.Equal(Zone.Graveyard, In(game, foe));
        Turn(game, P1);
        Assert.Equal(("0/7", "1/4"), (PT(game, it), PT(game, mine)));
        var wall = Foe(game, "Wall", 0, 5);
        Fight(game, [wall]);
        Assert.Equal(20, Life(game));
    }

    [Fact]
    public void Baldin_has_their_blockers_use_toughness_too()
    {
        var game = Start();
        var (mine, foe) = (Mine(game, toughness: 20), Foe(game, power: 1, toughness: 6));
        Put(game, "Baldin, Century Herdmaster");
        Fight(game, [mine], (foe, mine));
        Assert.Equal((6, Zone.Graveyard), (Damage(game, mine), In(game, foe)));
        var late = Foe(game, "Late", 1, 6);
        Next(game, P1);
        Fight(game, [late]);
        Assert.Equal(19, Life(game));
    }

    [Fact]
    public void Forge_Anew_reforges_and_equips_at_any_time_of_your_turn_once_for_nothing()
    {
        var game = Start(new Do("Hammer|Mine"));
        var mine = Mine(game);
        var hammer = Bury(game, "Loxodon Warhammer");
        var other = Put(game, "Bonesplitter");
        var it = Play(game, "Forge Anew", "{2}{W}");
        Assert.Equal(Zone.Battlefield, In(game, hammer));
        Begin(game, Step.BeginCombat);
        Pay(game, hammer);
        Assert.Equal("5/2", PT(game, mine));
        Assert.Equal((false, true), (Offered(game, other), Offered(game, other, "{1}")));
        Pay(game, other, "{1}");
        Assert.Equal("7/2", PT(game, mine));
        Next(game, P1);
        Assert.False(Offered(game, other, "{1}"));
        Next(game, P0, Step.Upkeep);
        Assert.True(Offered(game, other));
        Dies(game, it);
        Assert.False(Offered(game, other, "{1}"));
    }

    [Fact]
    public void Hook_Swords_serve_their_ally_in_your_turn()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var it = Play(game, "Hook Swords", "{2}{R}");
        var ally = Token(game, "Ally");
        Assert.Equal(("2/2 White Creature Ally", (ObjectId?)ally, true), (Made(game), game.State.Object(it).AttachedTo, Has(game, ally, "FirstStrike")));
        Next(game, P1);
        Assert.Equal(("1/1", false), (PT(game, ally), Has(game, ally, "FirstStrike")));
        Next(game, P0);
        Pay(game, it, "{3}");
        Assert.Equal(("1/1", "3/3", true), (PT(game, ally), PT(game, mine), Has(game, mine, "FirstStrike")));
    }

    [Fact]
    public void Prickleboar_bristles_in_your_turn()
    {
        var game = Start();
        var it = Play(game, "Prickleboar", "{4}{R}");
        Assert.Equal(("5/3", true), (PT(game, it), Has(game, it, "FirstStrike")));
        Next(game, P1);
        Assert.Equal(("3/3", false), (PT(game, it), Has(game, it, "FirstStrike")));
    }

    [Theory]
    [InlineData("Abrade", "{1}{R}", "exile", 1, 0, 0)]
    [InlineData("Abrade", "{1}{R}", "+1/+1", 0, 1, 0)]
    [InlineData("Abrade", "{1}{R}", "Bird", 0, 0, 1)]
    [InlineData("Cryptic Command", "{1}{U}{U}{U}", "counter on", 1, 1, 0)]
    [InlineData("Shock", "{R}", "", 0, 0, 0)]
    public void Riku_of_Many_Paths_walks_as_many_paths_as_modes_were_chosen(string spell, string mana, string says, int exiled, int grown, int birds)
    {
        var game = Start(new Do("Foe|P1", says: says));
        Foe(game, toughness: 9);
        var it = Play(game, "Riku of Many Paths", "{G}{U}{R}");
        var top = Top(game, "Mountain");
        PlayFrom(game, Named(spell), mana, settle: false);
        game.CheckStateAndTriggers();
        if (game.State.Stack.Count > 1) ResolveTop(game);
        Assert.Equal((exiled, grown, birds), (Exiles(game), Counters(game, it), Tokens(game).Count));
        Assert.Equal((3 + grown + "/" + (3 + grown), grown > 0), (PT(game, it), Has(game, it, "Trample")));
        if (birds > 0) Assert.Equal(("1/1 Blue Creature Bird", true), (Made(game), Has(game, Tokens(game)[0].Id, "Flying")));
        Settle(game);
        if (exiled == 0)
            return;
        Next(game, P1);
        Next(game, P0);
        Assert.True(MayPlay(game, top));
        Next(game, P1);
        Next(game, P0);
        Assert.False(MayPlay(game, top));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Songcrafter_Mage_harmonizes_a_spell_of_your_graveyard(bool sing)
    {
        var game = Start(new Do("Divination|Songcrafter Mage", no: sing ? null : "tap a creature"));
        var (spell, other) = (Bury(game, "Divination"), Bury(game, Trick("Other", "{2}{U}")));
        Bury(game, "Divination", P1);
        var it = Play(game, "Songcrafter Mage", "{G}{U}{R}");
        Assert.Equal(("3/2", false), (PT(game, it), MayPlay(game, other, "{2}{U}")));
        Assert.False(MayPlay(game, spell, "{3}"));
        PlayFrom(game, spell, sing ? "{U}" : "{2}{U}");
        Assert.Equal((Zone.Exile, 2, sing), (In(game, spell), Hand(game), Tapped(game, it)));
    }

    [Fact]
    public void Songcrafter_Mage_has_flash_and_lends_harmonize_for_the_turn()
    {
        var game = Start(new Do("Divination"));
        var spell = Bury(game, "Divination");
        Next(game, P1);
        Play(game, "Songcrafter Mage", "{G}{U}{R}");
        Next(game, P0);
        Assert.False(MayPlay(game, spell, "{2}{U}"));
    }

    [Fact]
    public void The_Scarlet_Witch_eases_dear_spells_by_her_power()
    {
        var game = Start();
        var it = Play(game, "The Scarlet Witch", "{2}{R}");
        var (dear, cheap, ox) = (Hold(game, Trick("Dear", "{3}{U}")), Hold(game, Trick("Cheap", "{2}{U}")), Hold(game, Creature("Ox", cost: "{3}{U}")));
        var theirs = Hold(game, Trick("Dear", "{3}{U}"), P1);
        Assert.Equal((true, false, false, false, false), (MayPlay(game, dear, "{1}{U}"), MayPlay(game, dear, "{U}"), MayPlay(game, cheap, "{1}{U}"), MayPlay(game, ox, "{2}{U}"), MayPlay(game, theirs, "{2}{U}", P1)));
        Count(game, it, "+1/+1", 2);
        Assert.False(MayPlay(game, dear, "{1}"));
        PlayFrom(game, dear, "{U}");
        Assert.Equal(Zone.Graveyard, In(game, dear));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Zinnia_counts_base_power_one_and_gives_offspring(bool pay)
    {
        var game = Start(new Do(yes: pay));
        var it = Play(game, "Zinnia, Valley's Voice", "{U}{R}{W}");
        Assert.Equal(("1/3", true), (PT(game, it), Has(game, it, "Flying")));
        Foe(game, power: 1);
        var (one, two) = (Mine(game, "One", 1, 1), Mine(game, "Two", 2, 3));
        Assert.Equal("2/3", PT(game, it));
        Count(game, one, "+1/+1", 1);
        Count(game, two, "-1/-1", 1);
        Assert.Equal("2/3", PT(game, it));
        var ox = Hold(game, Creature("Ox", 4, 4));
        Assert.True(MayPlay(game, ox, "{1}{G}"));
        PlayFrom(game, ox, pay ? "{3}{G}" : "{1}{G}");
        Assert.Equal((pay ? "1/1 Green Creature Bear" : "", "4/4", pay ? "3/3" : "2/3", pay ? 2 : 1), (Made(game), PT(game, ox), PT(game, it), On(game, "Ox")));
    }

    const string Katilda = "Katilda, Dawnhart Martyr // Katilda's Rising Dawn";

    [Fact]
    public void Katilda_is_as_big_as_your_spirits_and_enchantments()
    {
        var game = Start(new Do("Katilda, Dawnhart Martyr"));
        var it = Play(game, Katilda, "{1}{W}{W}");
        Assert.Equal(("1/1", true, true), (PT(game, it), Has(game, it, "Flying"), Has(game, it, "Lifelink")));
        Mine(game, type: "Spirit");
        Put(game, Thing("Idol", "{1}", "Enchantment"), P0);
        Put(game, Creature("Both", type: "Spirit") with { Types = ["Enchantment", "Creature"] }, P0);
        Put(game, Thing("Idol", "{1}", "Enchantment"), P1);
        Assert.Equal("4/4", PT(game, it));
        Hit(game, Foe(game, "Vlad", type: "Vampire"), it, 2);
        Hit(game, Foe(game), it, 2);
        Assert.Equal(2, Damage(game, it));
    }

    [Fact]
    public void Katildas_Rising_Dawn_lifts_a_creature_and_is_exiled_in_the_end()
    {
        var game = Start(new Do("Mine"));
        var (mine, spirit) = (Mine(game), Mine(game, "Ghost", type: "Spirit"));
        var it = Bury(game, Katilda);
        Assert.False(MayPlay(game, it, "{4}{W}"));
        PlayFrom(game, it, "{3}{W}{W}");
        // The ghost and the Aura itself.
        Assert.Equal(("4/4", (ObjectId?)mine, "2/2"), (PT(game, mine), game.State.Object(it).AttachedTo, PT(game, spirit)));
        Assert.True(Has(game, mine, "Flying") && Has(game, mine, "Lifelink"));
        var (vampire, angel) = (Put(game, "Vampire Nighthawk", P1), Put(game, "Serra Angel", P1));
        Assert.Equal((false, true), (Blocks(game, vampire, mine), Blocks(game, angel, mine)));
        Dies(game, it);
        Assert.Equal((Zone.Exile, "2/2", false), (In(game, it), PT(game, mine), Has(game, mine, "Flying")));
    }

    [Fact]
    public void Gornog_makes_cowards_who_cant_block_warriors()
    {
        var game = Start(new Do("Foe"));
        var (foe, other) = (Foe(game), Foe(game, "Other"));
        var (mine, bear) = (Mine(game, type: "Warrior"), Mine(game, "Bear"));
        var it = Play(game, "Gornog, the Red Reaper", "{2}{R}");
        Assert.True(Has(game, it, "Haste"));
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers })
            Combat(game, step, [it, mine, bear]);
        Assert.Equal(("Coward", "Bear"), (string.Join(" ", Now(game, foe).Subtypes), string.Join(" ", Now(game, other).Subtypes)));
        Assert.Equal(("3/3", "3/2", "2/2"), (PT(game, it), PT(game, mine), PT(game, bear)));
        Combat(game, Step.DeclareBlockers, [it, mine, bear], (foe, it), (other, mine));
        Assert.Equal((null, mine), (game.State.Object(foe).Blocking, game.State.Object(other).Blocking));
        game.Emit(new CombatEnded());
        Assert.Equal("2/3", PT(game, it));
        Turn(game, P0);
        // For good, and only Warriors are feared.
        Assert.Equal("Coward", string.Join(" ", Now(game, foe).Subtypes));
        Assert.True(Blocks(game, foe, bear));
    }

    [Fact]
    public void Gornog_is_no_reaper_with_a_bear_alone()
    {
        var game = Start();
        var (foe, bear) = (Foe(game), Mine(game));
        Put(game, "Gornog, the Red Reaper");
        Fight(game, [bear]);
        Assert.Equal("Bear", string.Join(" ", Now(game, foe).Subtypes));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(0)]
    public void Bonehoard_raises_a_germ_as_big_as_the_graveyards(int dead)
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        if (dead > 0)
        {
            Bury(game, Bear);
            Bury(game, Bear, P1);
        }
        Bury(game, Relic);
        var it = Play(game, "Bonehoard", "{4}");
        Assert.Equal(dead > 0 ? "2/2 Black Creature Germ Phyrexian" : "", Made(game));
        Pay(game, it, "{2}");
        Assert.Equal((dead > 0 ? "4/4" : "2/2", (ObjectId?)mine, ""), (PT(game, mine), game.State.Object(it).AttachedTo, Made(game)));
        Bury(game, Bear, P1);
        Assert.Equal($"{dead + 3}/{dead + 3}", PT(game, mine));
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    public void Nils_taxes_the_creatures_with_counters_that_attack_you(int lands, bool attacks)
    {
        var game = Start(new Do("Mine|Foe"));
        var (mine, foe, free) = (Mine(game), Foe(game), Foe(game, "Free"));
        var it = Play(game, "Nils, Discipline Enforcer", "{2}{W}");
        Begin(game, Step.End);
        Assert.Equal((1, 1, 0, 0), (Counters(game, mine), Counters(game, foe), Counters(game, free), Counters(game, it)));
        Count(game, foe, "stun", 1);
        Turn(game, P1);
        game.Emit(new Untapped(foe));
        for (var i = 0; i < lands; i++)
            Put(game, "Plains", P1);
        Assert.Equal((true, attacks), (Attacks(game, free), Attacks(game, foe)));
        Assert.Equal(attacks ? lands : 0, game.State.Battlefield.Count(x => x.Card.Name == "Plains" && x.Tapped));
        Turn(game, P0);
        Assert.True(Attacks(game, mine));
    }

    [Fact]
    public void Coram_is_as_strong_as_the_strongest_dead_and_plays_what_he_mills()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Coram, the Undertaker", "{1}{B}{R}{G}");
        Assert.Equal("0/5", PT(game, it));
        var old = Bury(game, Creature("Old", 3, 3));
        Bury(game, Creature("Theirs", 6, 1), P1);
        Assert.Equal("6/5", PT(game, it));
        var (shock, theirs) = (Top(game, "Shock"), Top(game, "Shock", P1));
        Fight(game, [it]);
        Combat(game, Step.Main2, []);
        Assert.Equal("Graveyard,Graveyard", Zones(game, shock, theirs));
        Assert.Equal((14, false), (Life(game, P1), MayPlay(game, old, "{1}{G}")));
        var (land, second) = (Top(game, "Forest", P1), Top(game, "Forest"));
        game.MoveToZone(land, Zone.Graveyard);
        game.MoveToZone(second, Zone.Graveyard);
        PlayFrom(game, theirs, "{R}");
        Assert.Equal((12, false), (Life(game, P1), MayPlay(game, shock, "{R}")));
        PlayFrom(game, land);
        Assert.Equal((Zone.Battlefield, P0), (In(game, land), Whose(game, land)));
        game.Emit(new TurnBegan(game.State.Turn + 1, P0));
        Begin(game, Step.Main1);
        Assert.Equal((false, false), (MayPlay(game, shock, "{R}"), MayPlay(game, second)));
    }

    [Fact]
    public void Angler_Turtle_lures_their_creatures_to_attack()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Angler Turtle", "{5}{U}{U}");
        Assert.Equal(("5/7", true), (PT(game, it), Has(game, it, "Hexproof")));
        Assert.False(Attacks(game, mine, asked: false));
        Turn(game, P1);
        Assert.True(Attacks(game, foe, asked: false));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Machine_Gods_Effigy_is_an_artifact_in_the_likeness_of_a_creature(bool copy)
    {
        var game = Start(new Do("Elvish Visionary", yes: copy));
        Put(game, "Elvish Visionary", P1);
        Mine(game);
        var it = Play(game, "Machine God's Effigy", "{4}");
        Assert.Equal((copy ? "Green Artifact" : "Colorless Artifact", copy ? "Elvish Visionary" : "Machine God's Effigy", copy ? 1 : 0), (Looks(game, it), game.State.Object(it).Card.Name, Hand(game)));
        Assert.Equal("U", TapsFor(game, it));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Thrumming_Stone_ripples_for_each_spell_you_cast(bool yes)
    {
        var game = Start(new Do("P1|Shock", yes: yes), new Do("P1"));
        Play(game, "Thrumming Stone", "{5}");
        var (deep, fourth, third) = (Top(game, "Shock"), Top(game, "Shock"), Top(game, "Lightning Bolt"));
        Top(game, Creature("Ox"));
        Top(game, "Shock");
        PlayFrom(game, Named("Shock"), "{R}");
        // The first ripple finds two; the one cast first finds the fifth card.
        Assert.Equal((yes ? 12 : 18, yes ? Zone.Graveyard : Zone.Library, yes ? Zone.Graveyard : Zone.Library, Zone.Library), (Life(game, P1), In(game, fourth), In(game, deep), In(game, third)));
        PlayFrom(game, Named("Shock"), "{R}", P1);
        Assert.Equal(yes ? 10 : 16, Life(game, P1));
    }

    [Fact]
    public void Etched_Host_Doombringer_drains_two()
    {
        var game = Start(new Do(says: "loses 2"));
        var it = Play(game, "Etched Host Doombringer", "{4}{B}");
        Assert.Equal(("3/5", 18, 22), (PT(game, it), Life(game, P1), Life(game)));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 7)]
    public void Etched_Host_Doombringer_harms_a_battle_that_an_opponent_protects_and_helps_another(int whose, int defense)
    {
        var game = Start(new Do(says: "battle"));
        var siege = Put(game, "Invasion of Vryn // Overloaded Mage-Ring", new PlayerId(whose));
        Settle(game);
        Assert.Equal(4, Counters(game, siege, "defense"));
        Play(game, "Etched Host Doombringer", "{4}{B}");
        Assert.Equal((defense, 20), (Counters(game, siege, "defense"), Life(game, P1)));
    }

    [Theory]
    [InlineData(0, "Detective", "6/6", true)]
    [InlineData(0, "Bear", "1/1", false)]
    [InlineData(1, "Detective", "1/1", false)]
    public void Burden_of_Proof_lifts_your_detective_and_humbles_the_others(int whose, string type, string size, bool free)
    {
        var game = Start(new Do("Suspect"));
        var suspect = Put(game, Creature("Suspect", 4, 4, type), new PlayerId(whose));
        var other = new PlayerId(1 - whose);
        Next(game, P1);
        Play(game, "Burden of Proof", "{1}{U}");
        Assert.Equal(size, PT(game, suspect));
        Next(game, other);
        var (sleuth, bear) = (Put(game, Creature("Sleuth", type: "Detective"), other), Put(game, Creature("Bear"), other));
        Assert.Equal((free, true), (Blocks(game, suspect, sleuth), Blocks(game, suspect, bear)));
    }

    [Fact]
    public void Marble_Priest_draws_the_walls_and_takes_nothing_from_them()
    {
        var game = Start();
        var (wall, foe) = (Foe(game, "Wall", 3, 9, "Wall"), Foe(game, power: 1, toughness: 9));
        var it = Play(game, "Marble Priest", "{5}");
        Assert.Equal("3/3 Colorless Artifact Creature Cleric", Looks(game, it));
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers })
            Combat(game, step, [it], (foe, it));
        Assert.Equal((it, it), (game.State.Object(wall).Blocking, game.State.Object(foe).Blocking));
        Combat(game, Step.CombatDamage, [it]);
        Assert.Equal((1, 3), (Damage(game, it), Damage(game, wall) + Damage(game, foe)));
        Hit(game, wall, it, 1);
        Assert.Equal(2, Damage(game, it));
    }

    [Fact]
    public void Champion_Lancer_takes_nothing_from_creatures()
    {
        var game = Start(second: new Do("Champion Lancer"));
        var (foe, relic) = (Foe(game), Put(game, Relic, P1));
        var it = Play(game, "Champion Lancer", "{4}{W}{W}");
        Hit(game, foe, it, 5);
        Fight(game, [it], (foe, it));
        Assert.Equal(("3/3", 0, Zone.Graveyard), (PT(game, it), Damage(game, it), In(game, foe)));
        Hit(game, relic, it, 1);
        Assert.Equal(1, Damage(game, it));
        PlayFrom(game, Named("Shock"), "{R}", P1);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Artifact_Ward_keeps_artifacts_off()
    {
        var game = Start(new Do("Mine"), new Do("Mine"));
        var (mine, robot, foe) = (Mine(game, toughness: 9), Put(game, Robot("Robot", toughness: 9), P1), Foe(game, toughness: 9));
        var (wand, relic) = (Put(game, "Tawnos's Wand", P1), Put(game, Relic, P1));
        Hit(game, relic, mine, 1);
        Assert.Equal((1, true), (Damage(game, mine), Blocks(game, robot, mine)));
        Combat(game, Step.Main2, []);
        Play(game, "Artifact Ward", "{W}");
        Hit(game, relic, mine, 1);
        Hit(game, robot, mine, 1);
        Assert.Equal(1, Damage(game, mine));
        Hit(game, foe, mine, 1);
        Assert.Equal(2, Damage(game, mine));
        Assert.Equal((false, true), (Blocks(game, robot, mine), Blocks(game, foe, mine)));
        // The wand finds another creature to make unblockable.
        Pay(game, wand, "{2}{T}", by: P1);
        Assert.True(Blocks(game, foe, mine));
        // Spells may still aim at it.
        PlayFrom(game, Named("Murder"), "{1}{B}{B}", P1);
        Assert.Equal(Zone.Graveyard, In(game, mine));
    }

    [Fact]
    public void Wall_of_Shadows_fears_neither_what_it_blocks_nor_what_hunts_walls()
    {
        var game = Start(second: new Do("Wall of Shadows|Wall"));
        var (foe, tunnel, murder) = (Foe(game), Hold(game, "Tunnel", P1), Hold(game, "Murder", P1));
        var team = Put(game, "Dwarven Demolition Team", P1);
        var it = Play(game, "Wall of Shadows", "{1}{B}{B}");
        Assert.Equal(("0/1", true, false), (PT(game, it), Has(game, it, "Defender"), Attacks(game, it)));
        Assert.Equal((false, false), (MayPlay(game, tunnel, "{R}", P1), Offered(game, team, by: P1)));
        Foe(game, "Wall", type: "Wall");
        Assert.Equal((true, true), (MayPlay(game, tunnel, "{R}", P1), Offered(game, team, by: P1)));
        Next(game, P1);
        Fight(game, [foe], (it, foe));
        Assert.Equal((Zone.Battlefield, 0, 20), (In(game, it), Damage(game, it), Life(game)));
        PlayFrom(game, murder, "{1}{B}{B}", P1);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Wall_of_Shadows_is_hurt_by_others()
    {
        var game = Start();
        var it = Put(game, "Wall of Shadows");
        Hit(game, Foe(game), it, 1);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Glory_of_Warfare_strikes_in_your_turn_and_guards_in_theirs()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        Play(game, "Glory of Warfare", "{2}{R}{W}");
        Assert.Equal(("4/2", "2/2"), (PT(game, mine), PT(game, foe)));
        Next(game, P1);
        Assert.Equal(("2/4", "2/2"), (PT(game, mine), PT(game, foe)));
    }

    [Fact]
    public void Iroh_gives_flashback_to_the_spells_of_your_graveyard_in_your_turn()
    {
        var game = Start(new Do("P1"));
        var (shock, lesson, ox, theirs) = (Bury(game, "Shock"), Bury(game, "Environmental Sciences"), Bury(game, Bear), Bury(game, "Shock", P1));
        var it = Play(game, "Iroh, Grand Lotus", "{3}{G}{U}{R}");
        Assert.Equal("5/5", PT(game, it));
        Assert.Equal((false, false, false, false), (MayPlay(game, shock, "{1}"), MayPlay(game, lesson), MayPlay(game, ox, "{1}{G}"), MayPlay(game, theirs, "{R}")));
        PlayFrom(game, lesson, "{1}");
        Assert.Equal((Zone.Exile, 22, 1), (In(game, lesson), Life(game), Hand(game)));
        var second = Bury(game, "Shock");
        PlayFrom(game, shock, "{R}");
        Assert.Equal((Zone.Exile, 18), (In(game, shock), Life(game, P1)));
        Combat(game, Step.BeginCombat, [it]);
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        Next(game, P1);
        Assert.Equal((false, false), (MayPlay(game, second, "{R}"), MayPlay(game, theirs, "{R}", P1)));
    }

    [Fact]
    public void Iroh_bends_fire_as_he_attacks()
    {
        var game = Start();
        var it = Put(game, "Iroh, Grand Lotus");
        Combat(game, Step.BeginCombat, [it]);
        Combat(game, Step.DeclareAttackers, [it]);
        Assert.Equal((2, 2), (game.P0().Pool.Total, game.P0().Pool.Of(Color.Red)));
    }

    [Fact]
    public void Ancient_Adamantoise_shields_you_and_yours_and_leaves_a_treasure()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Ancient Adamantoise", "{5}{G}{G}{G}");
        Assert.Equal(("8/20", true), (PT(game, it), Has(game, it, "Vigilance")));
        Hit(game, foe, P0, 3);
        Hit(game, foe, mine, 4);
        Hit(game, it, foe, 1);
        Hit(game, foe, it, 1);
        Assert.Equal((20, 0, 8, 1), (Life(game), Damage(game, mine), Damage(game, it), Damage(game, foe)));
        Hit(game, it, P1, 1);
        Assert.Equal(19, Life(game, P1));
        Next(game, P1);
        Assert.Equal((8, 0), (Damage(game, it), Damage(game, foe)));
        var murder = Hold(game, "Shock", P1);
        Pool(game, "{3}{R}", P1);
        game.Take(Way(game, murder, P1), P1);
        Settle(game);
        Hit(game, foe, P0, 12);
        Assert.Equal((Zone.Exile, 10, 20), (In(game, it), Kind(game, "Treasure"), Life(game)));
        Assert.All(Tokens(game), x => Assert.True(x.Tapped));
    }

    [Fact]
    public void Fealty_to_the_Realm_binds_a_creature_to_the_monarch()
    {
        var game = Start(new Do("Foe"));
        var (foe, mine) = (Foe(game), Mine(game));
        var it = Play(game, "Fealty to the Realm", "{4}{U}");
        Assert.Equal((P0, P0, (ObjectId?)foe), (game.State.Monarch.Value, Whose(game, foe), game.State.Object(it).AttachedTo));
        game.Emit(new SummoningSicknessCleared(P0));
        Combat(game, Step.BeginCombat, []);
        Combat(game, Step.DeclareAttackers, []);
        Assert.Equal((false, true), (game.State.Object(mine).Attacking, game.State.Object(foe).Attacking));
        game.Emit(new CombatEnded());
        game.Emit(new BecameMonarch(P1));
        Settle(game);
        Assert.Equal((P1, P0), (Whose(game, foe), Whose(game, it)));
        Turn(game, P1);
        Assert.False(Attacks(game, foe));
        Dies(game, it);
        Assert.Equal((P1, true), (Whose(game, foe), Attacks(game, foe)));
    }

    [Theory]
    [InlineData(true, 19, 1)]
    [InlineData(false, 20, 0)]
    public void Voltaic_Whip_draws_for_a_lone_attacker(bool alone, int life, int cards)
    {
        var game = Start(new Do("Mine"));
        var (mine, other) = (Mine(game), Mine(game, "Other"));
        var it = Play(game, "Voltaic Whip", "{2}{B}");
        Pay(game, it, "{2}");
        Assert.Equal("4/2", PT(game, mine));
        Fight(game, alone ? [mine] : [mine, other]);
        Assert.Equal((life, cards, alone ? 16 : 14), (Life(game), Hand(game), Life(game, P1)));
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(3, true)]
    public void Oppressive_Rays_charge_three_for_everything(int lands, bool may)
    {
        var game = Start(new Do("Prodigal Sorcerer"), new Do("P0"));
        var (tim, mine) = (Put(game, "Prodigal Sorcerer", P1), Mine(game));
        Play(game, "Oppressive Rays", "{W}");
        var plains = Enumerable.Range(0, lands).Select(_ => Put(game, "Plains", P1)).ToList();
        Assert.Equal(may, Blocks(game, tim, mine));
        Assert.Equal(may ? 3 : 0, plains.Count(x => Tapped(game, x)));
        Turn(game, P1);
        Assert.Equal(may, Attacks(game, tim));
        Assert.Equal(may ? 3 : 0, plains.Count(x => Tapped(game, x)));
        plains.ForEach(x => Tap(game, x));
        Assert.False(Offered(game, tim, "{2}", by: P1));
        Pay(game, tim, "{3}{T}", by: P1);
        Assert.Equal(19, Life(game));
    }

    [Fact]
    public void Leviathan_needs_two_islands_to_wake_and_two_to_attack()
    {
        var game = Start(new Do("Island"));
        var it = Play(game, "Leviathan", "{5}{U}{U}{U}{U}");
        Assert.Equal(("10/10", true, true), (PT(game, it), Has(game, it, "Trample"), Tapped(game, it)));
        Turn(game, P0);
        Assert.True(Tapped(game, it));
        Lands(game, 3, "Island");
        Land(game);
        Begin(game, Step.Upkeep);
        Assert.Equal((false, 1, 1), (Tapped(game, it), On(game, "Island"), On(game, "Forest")));
        Assert.Equal((false, 1), (Attacks(game, it), On(game, "Island")));
        Land(game, "Island");
        Assert.Equal((true, 0), (Attacks(game, it), On(game, "Island")));
        Tap(game, it);
        Land(game, "Island");
        Begin(game, Step.Upkeep);
        Assert.Equal((true, 1), (Tapped(game, it), On(game, "Island")));
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(0, false)]
    public void Exalted_Dragon_attacks_for_a_land(int lands, bool attacks)
    {
        var game = Start();
        var it = Play(game, "Exalted Dragon", "{4}{W}{W}");
        Lands(game, lands);
        Land(game, "Plains", P1);
        Assert.Equal(("5/5", true, attacks), (PT(game, it), Has(game, it, "Flying"), Attacks(game, it)));
        Assert.Equal((0, 1), (On(game, "Forest"), On(game, "Plains", P1)));
    }

    // ---- Attacks that cost or earn something, and abilities under a word of their own ----

    [Theory]
    [InlineData(3, 2, true, "6/6", 1)]
    [InlineData(3, 0, true, "4/4", 1)]
    [InlineData(1, 0, true, "2/4", 0)]
    [InlineData(3, 2, false, "3/6", 0)]
    public void Aradesh_enlists_and_rewards_who_enlisted(int power, int counters, bool enlist, string size, int drawn)
    {
        var game = Start(new Do("Ox", yes: enlist));
        var ox = Mine(game, "Ox", power);
        var it = Play(game, "Aradesh, the Founder", "{2}{W}");
        Assert.Equal("1/4", PT(game, it));
        Count(game, it, "+1/+1", counters);
        Combat(game, Step.BeginCombat, [it]);
        Combat(game, Step.DeclareAttackers, [it]);
        Assert.Equal((enlist, enlist), (Tapped(game, ox), Has(game, it, "DoubleStrike")));
        Assert.Equal((size, drawn), (PT(game, it), Hand(game)));
        Next(game, P1);
        Assert.False(Has(game, it, "DoubleStrike"));
    }

    [Fact]
    public void Aradesh_cant_enlist_an_attacker_or_who_just_came()
    {
        var game = Start(new Do("Ox|New"));
        var it = Put(game, "Aradesh, the Founder");
        var ox = Mine(game, "Ox", 3);
        var late = PlayFrom(game, Creature("New", 3, 3), "{1}{G}");
        Combat(game, Step.BeginCombat, [it, ox]);
        Combat(game, Step.DeclareAttackers, [it, ox]);
        Assert.Equal(("1/4", "3/2", false, false), (PT(game, it), PT(game, ox), Tapped(game, late), Has(game, it, "DoubleStrike")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Anep_exerts_himself_for_two_cards_until_the_end_of_the_next_turn(bool exert)
    {
        var game = Start(new Do("P1", yes: exert));
        var it = Play(game, "Anep, Vizier of Hazoret", "{2}{R}");
        Assert.Equal(("4/2", true), (PT(game, it), Has(game, it, "Trample")));
        var (land, shock) = (Top(game, "Mountain"), Top(game, "Shock"));
        Fight(game, [it]);
        Assert.Equal(exert ? "Exile,Exile" : "Library,Library", Zones(game, shock, land));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal(exert, Tapped(game, it));
        if (!exert)
            return;
        PlayFrom(game, land);
        Assert.Equal((Zone.Battlefield, true), (In(game, land), MayPlay(game, shock, "{R}")));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal((false, false), (Tapped(game, it), MayPlay(game, shock, "{R}")));
    }

    [Fact]
    public void Dimensional_Exile_lies_on_your_basic_land_and_holds_a_creature()
    {
        var game = Start(new Do("Forest|Foe"));
        var it = Hold(game, "Dimensional Exile");
        var (foe, mine) = (Foe(game), Mine(game));
        Land(game, "Plains", P1);
        Land(game, "Wasteland");
        Assert.False(MayPlay(game, it, "{1}{W}"));
        var forest = Land(game);
        PlayFrom(game, it, "{1}{W}");
        Assert.Equal(((ObjectId?)forest, Zone.Exile, Zone.Battlefield), (game.State.Object(it).AttachedTo, In(game, foe), In(game, mine)));
        Dies(game, forest);
        Assert.Equal((Zone.Graveyard, Zone.Battlefield, P1), (In(game, it), In(game, foe), Whose(game, foe)));
    }

    [Fact]
    public void Broadside_Bombardiers_hurl_another_permanent_once_they_attacked()
    {
        var game = Start(new Do("Dear|P1"));
        var it = Play(game, "Broadside Bombardiers", "{2}{R}");
        Assert.Equal(("2/2", true, true), (PT(game, it), Has(game, it, "Menace"), Has(game, it, "Haste")));
        var (dear, cheap) = (Put(game, Thing("Dear", "{4}", "Artifact"), P0), Mine(game, "Cheap"));
        Assert.False(Offered(game, it));
        Fight(game, [it]);
        Assert.Equal(18, Life(game, P1));
        Pay(game, it);
        Assert.Equal((12, Zone.Graveyard, Zone.Battlefield), (Life(game, P1), In(game, dear), In(game, cheap)));
        Assert.False(Offered(game, it));
        Turn(game, P0);
        Assert.False(Offered(game, it));
        Dies(game, cheap);
        Fight(game, [it]);
        Assert.False(Offered(game, it));
    }

    [Fact]
    public void Eradicator_Valkyrie_trades_a_creature_for_theirs_and_shuns_planeswalkers()
    {
        var game = Start(new Do("Fodder"), new Do("Eradicator Valkyrie|Foe"));
        var fodder = Mine(game, "Fodder");
        var (foe, relic) = (Foe(game), Put(game, Relic, P1));
        var it = Play(game, "Eradicator Valkyrie", "{2}{B}{B}");
        Assert.Equal(("4/3", true, true, false), (PT(game, it), Has(game, it, "Flying"), Has(game, it, "Lifelink"), Offered(game, it, "{1}{B}")));
        Fight(game, [it]);
        Assert.Equal((16, 24), (Life(game, P1), Life(game)));
        Pay(game, it, "{1}{B}");
        Assert.Equal("Graveyard,Graveyard,Battlefield", Zones(game, fodder, foe, relic));
        Assert.False(Offered(game, it, "{1}{B}"));
        Next(game, P1);
        var ajani = Put(game, "Ajani Vengeant", P1);
        Settle(game);
        Pay(game, ajani, "", "3 damage", P1);
        Assert.Equal((0, Zone.Battlefield), (Damage(game, it), In(game, it)));
        PlayFrom(game, Named("Shock"), "{R}", P1);
        Assert.Equal(2, Damage(game, it));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Jason_Bright_lifts_a_creature_and_draws_for_changed_zombies(bool changed)
    {
        var game = Start(new InTurn("Mine", "Ghoul"));
        var (ghoul, mine, foe) = (Mine(game, "Ghoul", type: "Zombie"), Mine(game), Foe(game));
        var it = Play(game, "Jason Bright, Glowing Prophet", "{2}{U}");
        if (changed) Count(game, ghoul, "+1/+1", 1);
        Pay(game, it, "{2}");
        Assert.Equal((Zone.Graveyard, "3/3", 1, true, changed ? 1 : 0), (In(game, ghoul), PT(game, mine), Counters(game, mine), Has(game, mine, "Flying"), Hand(game)));
        Next(game, P1);
        Assert.Equal(("3/3", false, "2/2"), (PT(game, mine), Has(game, mine, "Flying"), PT(game, foe)));
    }

    /// <summary>Answers with each of these options in turn where one is to be chosen, else as <paramref name="rest"/>.</summary>
    sealed class Says(IDecisionMaker rest, params string[] options) : IDecisionMaker
    {
        int _next;

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseOne one && _next < options.Length && one.Options.FindIndex(x => x.Contains(options[_next], StringComparison.OrdinalIgnoreCase)) is >= 0 and var at && _next++ >= 0
                ? DecisionResponse.Choose(at) : rest.Decide(state, decision);
    }

    /// <summary>Picks the named targets one choice after the other, and says yes.</summary>
    sealed class InTurn(params string[] names) : IDecisionMaker
    {
        int _next;

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseTargets && _next < names.Length ? new Do(names[_next++]).Decide(state, decision) : new Do().Decide(state, decision);
    }

    static string InPool(Game game, PlayerId? of = null)
    {
        var pool = game.State.Player(of ?? P0).Pool;
        return string.Concat(Colors.All.Select(x => string.Concat(Enumerable.Repeat(ManaCost.Symbol(x), pool.Of(x))))) + new string('C', pool.Colorless);
    }

    [Fact]
    public void The_Golden_Throne_makes_mana_of_souls_and_saves_its_master_once()
    {
        var game = Start(new Says(new Do("Mine"), "red", "green", "red"));
        var it = Play(game, "The Golden Throne", "{4}");
        Assert.False(Offered(game, it));
        var (mine, foe) = (Mine(game), Foe(game));
        Assert.True(Offered(game, it));
        game.Take(Abilities(game, it).Single(), P0);
        Assert.Equal(("RRG", 0, Zone.Graveyard, Zone.Battlefield, true), (InPool(game), game.State.Stack.Count, In(game, mine), In(game, foe), Tapped(game, it)));
        Hit(game, foe, P0, 24);
        Assert.Equal((Zone.Exile, 1, false), (In(game, it), Life(game), game.P0().Lost));
        Hit(game, foe, P0, 1);
        Assert.True(game.P0().Lost);
    }

    [Fact]
    public void Case_of_the_Stashed_Skeleton_is_solved_without_suspected_skeletons()
    {
        var game = Start(new Do("Wanted"));
        var it = Play(game, "Case of the Stashed Skeleton", "{1}{B}");
        var token = Tokens(game).Single().Id;
        Assert.Equal(("2/1 Black Creature Skeleton", true, true), (Looks(game, token), Has(game, token, "Menace"), Filters.Designated(game.State, game.State.Object(token), "Suspected")));
        Begin(game, Step.End);
        Next(game, P1);
        var foe = Foe(game);
        Assert.False(Blocks(game, token, foe));
        Next(game, P0);
        Assert.False(Offered(game, it, "{1}{B}"));
        Dies(game, token);
        Mine(game, type: "Skeleton");
        Assert.False(Offered(game, it, "{1}{B}"));
        Begin(game, Step.End);
        Next(game, P1);
        Next(game, P0);
        var wanted = Top(game, Relic with { Name = "Wanted" });
        Top(game, Bear);
        OnlyAsASorcery(game, it, "{1}{B}");
        Pay(game, it, "{1}{B}");
        Assert.Equal("Hand,Graveyard", Zones(game, wanted, it));
    }

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    public void Blitzball_scores_when_a_legend_hit_in_combat(bool legend, bool combat, bool goal)
    {
        var game = Start();
        var it = Play(game, "Blitzball", "{3}");
        Assert.Equal("BGRUW", TapsFor(game, it));
        game.Emit(new Untapped(it));
        var hitter = Put(game, legend ? Legend("Hero") : Creature("Hero"), P0);
        Assert.False(Offered(game, it, "", "draw"));
        if (combat) Fight(game, [hitter]);
        else Hit(game, hitter, P1, 2, combat: false);
        Assert.Equal((18, goal), (Life(game, P1), Offered(game, it, "", "draw")));
        if (!goal)
            return;
        Pay(game, it, "{T}", "draw");
        Assert.Equal((2, Zone.Graveyard), (Hand(game), In(game, it)));
    }

    [Theory]
    [InlineData(4, true)]
    [InlineData(3, false)]
    public void Case_of_the_Uneaten_Feast_has_the_dead_cast_again(int more, bool solved)
    {
        var game = Start();
        var it = Play(game, "Case of the Uneaten Feast", "{W}");
        Foe(game);
        Assert.Equal(20, Life(game));
        PlayFrom(game, Bear, "{1}{G}");
        Assert.Equal(21, Life(game));
        game.ChangeLife(P0, more, "test");
        Begin(game, Step.End);
        Next(game, P0);
        var (dead, relic, theirs) = (Bury(game, Creature("Dead")), Bury(game, Relic), Bury(game, Creature("Theirs"), P1));
        Assert.Equal((false, solved), (MayPlay(game, dead, "{1}{G}"), Offered(game, it)));
        if (!solved)
            return;
        Pay(game, it);
        Assert.Equal((Zone.Graveyard, true, false, false, false), (In(game, it), MayPlay(game, dead, "{1}{G}"), MayPlay(game, dead, "{1}"), MayPlay(game, relic, "{1}"), MayPlay(game, theirs, "{1}{G}")));
        var second = Bury(game, Creature("Second"));
        PlayFrom(game, dead, "{1}{G}");
        Assert.Equal(Zone.Battlefield, In(game, dead));
        Dies(game, dead);
        Assert.False(MayPlay(game, dead, "{1}{G}"));
        Next(game, P0);
        Assert.False(MayPlay(game, second, "{1}{G}"));
    }

    [Theory]
    [InlineData(5, 1)]
    [InlineData(4, 0)]
    public void Tyrant_Guard_is_ravenous_and_shields_those_with_counters(int x, int drawn)
    {
        var game = Start();
        var (mine, plain, foe) = (Mine(game), Mine(game, "Plain"), Foe(game));
        Count(game, mine, "charge", 1);
        Count(game, foe, "charge", 1);
        var it = PlayFrom(game, Named("Tyrant Guard"), $"{{{x + 2}}}{{G}}");
        Assert.Equal(($"{3 + x}/{3 + x}", x, drawn), (PT(game, it), Counters(game, it), Hand(game)));
        Pay(game, it);
        bool Shielded(ObjectId id) => Has(game, id, "Hexproof") && Has(game, id, "Indestructible");
        Assert.Equal((Zone.Graveyard, true, false, false), (In(game, it), Shielded(mine), Has(game, plain, "Hexproof") || Has(game, plain, "Indestructible"), Shielded(foe)));
        Next(game, P1);
        Assert.False(Has(game, mine, "Hexproof") || Has(game, mine, "Indestructible"));
    }

    [Theory]
    [InlineData(2, true)]
    [InlineData(1, false)]
    public void Case_of_the_Burning_Masks_is_solved_by_three_sources(int others, bool solved)
    {
        var game = Start(new Do("Foe|Wanted|Other"));
        var (foe, tough) = (Foe(game), Foe(game, "Tough", toughness: 9));
        var mine = new[] { Mine(game, "One"), Mine(game, "Two") };
        var it = Play(game, "Case of the Burning Masks", "{1}{R}{R}");
        Assert.Equal((Zone.Graveyard, 0), (In(game, foe), Damage(game, tough)));
        foreach (var source in mine.Take(others))
            for (var i = 0; i < 2; i++)
                Hit(game, source, P1, 1, combat: false);
        Hit(game, tough, P0, 1);
        Begin(game, Step.End);
        Next(game, P0);
        Assert.Equal(solved, Offered(game, it));
        if (!solved)
            return;
        var (third, wanted, first) = (Top(game, Trick("Other")), Top(game, Trick("Wanted")), Top(game, Trick("First")));
        Pay(game, it);
        Assert.Equal("Exile,Exile,Exile,Graveyard", Zones(game, first, wanted, third, it));
        Assert.Equal((true, false, false), (MayPlay(game, wanted, "{1}"), MayPlay(game, first, "{1}"), MayPlay(game, third, "{1}")));
        Next(game, P0);
        Assert.False(MayPlay(game, wanted, "{1}"));
    }

    [Fact]
    public void K_9_guards_the_legends_while_untapped_and_sees_one_through()
    {
        var game = Start(new Do("Chief"), new Do("Chief|Foe"));
        var it = Play(game, "K-9, Mark I", "{U}");
        var (chief, mine, foe) = (Put(game, Legend("Chief", toughness: 9), P0), Mine(game), Foe(game));
        void Burn(string mana, int damage)
        {
            var shock = Hold(game, "Shock", P1);
            Pool(game, mana, P1);
            game.Take(Way(game, shock, P1), P1);
            Settle(game);
            Assert.Equal(damage, Damage(game, chief));
        }
        Assert.Equal("1/1", PT(game, it));
        Burn("{R}{R}", 2);
        Assert.Equal(0, game.P1().Pool.Total);
        Pay(game, it, "{1}{U}{T}");
        Assert.Equal((false, true), (Blocks(game, foe, chief), Blocks(game, foe, mine)));
        Burn("{R}", 4);
        Next(game, P0);
        Assert.True(Blocks(game, foe, chief));
    }

    [Fact]
    public void Rikku_steals_a_counter_and_slips_who_got_one_past_them()
    {
        var game = Start(new Do("Foe|Mine"));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Rikku, Resourceful Guardian", "{2}{U}");
        Count(game, foe, "+1/+1", 2);
        OnlyAsASorcery(game, it, "{1}");
        Assert.True(Blocks(game, foe, mine));
        Combat(game, Step.Main2, []);
        Pay(game, it, "{1}{T}");
        Assert.Equal((1, 1), (Counters(game, mine), Counters(game, foe)));
        Assert.False(Blocks(game, foe, mine));
        Next(game, P0);
        Assert.True(Blocks(game, foe, mine));
    }

    [Fact]
    public void Magus_Lucea_Kane_leads_at_combat_and_doubles_the_next_x()
    {
        var game = Start(new Do("Mine|P1"));
        var mine = Mine(game);
        var it = Play(game, "Magus Lucea Kane", "{1}{G}{U}{R}");
        Assert.Equal("1/1", PT(game, it));
        Begin(game, Step.BeginCombat, P1);
        Assert.Equal(0, Counters(game, mine));
        Begin(game, Step.BeginCombat);
        Assert.Equal(1, Counters(game, mine));
        Dies(game, mine);
        Begin(game, Step.Main2);
        Assert.True(Offered(game, it));
        game.Take(Abilities(game, it).Single(), P0);
        Assert.Equal("CC", InPool(game));
        Settle(game);
        PlayFrom(game, Named("Shock"), "{R}");
        Assert.Equal(18, Life(game, P1));
        PlayFrom(game, Named("Blaze"), "{2}{R}");
        Assert.Equal(14, Life(game, P1));
        PlayFrom(game, Named("Blaze"), "{2}{R}");
        Assert.Equal(12, Life(game, P1));
    }

    [Fact]
    public void Magus_Lucea_Kane_doubles_an_ability_with_x_and_only_this_turn()
    {
        var game = Start();
        var (it, pinnacle) = (Put(game, "Magus Lucea Kane"), Put(game, "Helix Pinnacle"));
        void Climb(int counters)
        {
            Pool(game, "{3}");
            game.Take(Abilities(game, pinnacle).Single(), P0);
            Settle(game);
            Assert.Equal(counters, Counters(game, pinnacle, "tower"));
        }
        Pay(game, it, "{T}", left: 2);
        Climb(6);
        Climb(9);
        game.Emit(new Untapped(it));
        Pay(game, it, "{T}", left: 2);
        Next(game, P0);
        Climb(12);
    }

    [Fact]
    public void Clever_Conjurer_untaps_anything_but_conjurers()
    {
        var game = Start(new Do("Clever Conjurer|Forest"));
        var it = Play(game, "Clever Conjurer", "{2}{U}");
        var other = Tap(game, Put(game, "Clever Conjurer"));
        var forest = Land(game);
        OnlyAsASorcery(game, it, "");
        Pay(game, it, "{T}");
        Assert.Equal((false, true), (Tapped(game, forest), Tapped(game, other)));
        Dies(game, forest);
        game.Emit(new Untapped(it));
        Assert.False(Offered(game, it));
    }

    [Fact]
    public void Spider_Man_2099_comes_from_your_fourth_turn_on()
    {
        var game = Start();
        var it = Hold(game, "Spider-Man 2099");
        for (var turn = 1; turn <= 4; turn++)
        {
            Assert.Equal((turn, turn > 3), (game.P0().TurnsBegun, MayPlay(game, it, "{U}{R}")));
            if (turn == 4) break;
            Next(game, P1);
            Next(game, P0);
        }
        PlayFrom(game, it, "{U}{R}");
        Assert.Equal(("2/3", true, true), (PT(game, it), Has(game, it, "DoubleStrike"), Has(game, it, "Vigilance")));
    }

    [Theory]
    [InlineData("hand", 20)]
    [InlineData("flashback", 18)]
    [InlineData("land", 18)]
    public void Spider_Man_2099_strikes_for_what_came_from_elsewhere(string from, int life)
    {
        var game = Start(new Do("P1"));
        Put(game, "Spider-Man 2099");
        if (from == "hand") PlayFrom(game, Named("Think Twice"), "{1}{U}");
        else if (from == "flashback") PlayFrom(game, Bury(game, "Think Twice"), "{2}{U}");
        else
        {
            Put(game, "Crucible of Worlds");
            PlayFrom(game, Bury(game, "Forest"));
        }
        Begin(game, Step.End);
        Assert.Equal(life, Life(game, P1));
        Next(game, P1);
        Begin(game, Step.End, P1);
        Next(game, P0);
        Begin(game, Step.End);
        Assert.Equal(life, Life(game, P1));
    }

    [Theory]
    [InlineData(3)]
    [InlineData(0)]
    public void Hierophant_Bio_Titan_eats_counters_for_mana(int eaten)
    {
        var game = Start(new Do("Mine", number: eaten, yes: eaten > 0));
        var (mine, foe) = (Mine(game), Foe(game));
        Count(game, mine, "+1/+1", 4);
        Count(game, foe, "+1/+1", 4);
        var it = PlayFrom(game, Named("Hierophant Bio-Titan"), $"{{{10 - 2 * eaten}}}{{G}}{{G}}");
        Assert.Equal(("12/12", 4 - eaten, 4), (PT(game, it), Counters(game, mine), Counters(game, foe)));
        Assert.True(Has(game, it, "Reach") && Has(game, it, "Vigilance"));
        game.Emit(new SummoningSicknessCleared(P0));
        var (weak, strong) = (Foe(game, "Weak"), Foe(game, "Strong", 3, 1));
        Assert.Equal((false, true), (Blocks(game, weak, it), Blocks(game, strong, it)));
    }

    [Fact]
    public void Hierophant_Bio_Titan_cannot_be_had_for_counters_that_arent_there()
    {
        var game = Start();
        var mine = Mine(game);
        Count(game, mine, "+1/+1", 2);
        var it = Hold(game, "Hierophant Bio-Titan");
        Assert.Equal((false, true), (MayPlay(game, it, "{5}{G}{G}"), MayPlay(game, it, "{6}{G}{G}")));
        game = Start(second: new Do("Hierophant Bio-Titan"));
        it = Put(game, "Hierophant Bio-Titan");
        Next(game, P1);
        foreach (var (mana, damage) in new[] { ("{1}{R}", 0), ("{2}{R}", 2) })
        {
            var shock = Hold(game, "Shock", P1);
            Pool(game, mana, P1);
            game.Take(Way(game, shock, P1), P1);
            Settle(game);
            Assert.Equal(damage, Damage(game, it));
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Canoptek_Wraith_slips_by_and_digs_up_two_lands(bool yes)
    {
        var game = Start(new Do("Mountain", yes: yes));
        var it = Play(game, "Canoptek Wraith", "{3}");
        var foe = Foe(game);
        var (mountain, swamp) = (Land(game, "Mountain"), Land(game, "Swamp"));
        var lands = Enumerable.Range(0, 3).Select(_ => Put(game, "Mountain", zone: Zone.Library)).ToList();
        Put(game, "Swamp", zone: Zone.Library);
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers })
            Combat(game, step, [it], (foe, it));
        Assert.Null(game.State.Object(foe).Blocking);
        for (var i = 0; i < 3; i++)
            Put(game, Relic with { Name = "Rock" }, P0);
        var plains = Enumerable.Range(0, 3).Select(_ => Put(game, "Plains")).ToList();
        Combat(game, Step.CombatDamage, [it]);
        Assert.Equal((18, yes ? Zone.Graveyard : Zone.Battlefield, yes ? 3 : 1, 1, yes), (Life(game, P1), In(game, it), On(game, "Mountain"), On(game, "Swamp"), plains.All(x => Tapped(game, x))));
        Assert.All(lands.Where(x => In(game, x) == Zone.Battlefield), x => Assert.True(Tapped(game, x)));
    }

    [Fact]
    public void Toxicrene_makes_every_land_the_same()
    {
        var game = Start();
        var (forest, waste, theirs) = (Put(game, "Forest"), Put(game, "Wasteland"), Put(game, "Wasteland", P1));
        Assert.Equal(("G", "C", true), (TapsFor(game, forest), TapsFor(game, waste), Offered(game, waste)));
        Tap(game, forest);
        Tap(game, waste);
        var it = Play(game, "Toxicrene", "{3}{G}");
        Assert.Equal(("2/4", true, true), (PT(game, it), Has(game, it, "Reach"), Has(game, it, "Deathtouch")));
        Assert.Equal(("BGRUW", "BGRUW", "BGRUW"), (TapsFor(game, forest), TapsFor(game, waste), TapsFor(game, theirs)));
        game.Emit(new Untapped(waste));
        Assert.Equal((false, "Forest"), (Abilities(game, waste).Any(x => x.Text.Contains("destroy", StringComparison.OrdinalIgnoreCase)), string.Join(" ", Now(game, forest).Subtypes)));
        Dies(game, it);
        Assert.Equal("C", TapsFor(game, waste));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Tricksters_Talisman_turns_into_a_second_hitter(bool yes)
    {
        var game = Start(new Do("Mine", yes: yes));
        var mine = Mine(game);
        var it = Play(game, "Trickster's Talisman", "{U}");
        Pay(game, it, "{2}");
        Assert.Equal("3/3", PT(game, mine));
        Hit(game, mine, P1, 1, combat: false);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Fight(game, [mine]);
        Assert.Equal((16, yes ? Zone.Graveyard : Zone.Battlefield, yes ? "2/2 Green Creature Bear" : "", yes ? 2 : 1), (Life(game, P1), In(game, it), Made(game), On(game, "Mine")));
    }

    [Theory]
    [InlineData(4, true)]
    [InlineData(3, false)]
    public void Sidequest_Play_Blitzball_wins_the_trophy_for_six_damage(int power, bool won)
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game, power: power, toughness: 9);
        var it = Play(game, "Sidequest: Play Blitzball // World Champion, Celestial Weapon", "{2}{R}");
        Combat(game, Step.BeginCombat, [mine]);
        Assert.Equal($"{power + 2}/9", PT(game, mine));
        foreach (var step in new[] { Step.DeclareAttackers, Step.DeclareBlockers, Step.CombatDamage, Step.EndCombat })
            Combat(game, step, [mine]);
        Assert.Equal((won ? "Red Artifact Equipment" : "Red Enchantment", won ? mine : null, won), (Looks(game, it), game.State.Object(it).AttachedTo, Has(game, mine, "DoubleStrike")));
        Next(game, P1);
        Assert.Equal(won ? "6/9" : "3/9", PT(game, mine));
        if (!won)
            return;
        Dies(game, mine);
        Next(game, P0);
        mine = Mine(game);
        Pay(game, it, "{3}");
        Assert.Equal(("4/2", true), (PT(game, mine), Has(game, mine, "DoubleStrike")));
    }

    [Fact]
    public void Captain_America_throws_and_catches()
    {
        var game = Start(new Do("Shield|Foe|Other|P1"));
        var it = Play(game, "Captain America, First Avenger", "{R}{W}{U}");
        Assert.Equal("4/4", PT(game, it));
        var shield = Put(game, Thing("Shield", "{4}", "Artifact") with { Subtypes = ["Equipment"] }, P0);
        var (foe, other) = (Foe(game), Foe(game, "Other"));
        Assert.False(Offered(game, it, "{3}"));
        Begin(game, Step.BeginCombat, P1);
        Assert.Null(game.State.Object(shield).AttachedTo);
        Begin(game, Step.BeginCombat);
        Assert.Equal(it, game.State.Object(shield).AttachedTo);
        Pay(game, it, "{3}");
        Assert.Equal((null, Zone.Battlefield), (game.State.Object(shield).AttachedTo, In(game, shield)));
        Assert.Equal(4, 20 - Life(game, P1) + Lethal(game, foe) + Lethal(game, other));
        Assert.False(Offered(game, it, "{3}"));
        static int Lethal(Game game, ObjectId id) => game.Log.OfType<DamageDealt>().Where(x => x.Target == TargetRef.Of(id)).Sum(x => x.Amount);
    }

    [Theory]
    [InlineData(3, false)]
    [InlineData(4, true)]
    public void Case_of_the_Ransacked_Lab_is_solved_by_four_spells_and_draws(int spells, bool solved)
    {
        var game = Start();
        var it = Play(game, "Case of the Ransacked Lab", "{2}{U}");
        Assert.Equal((true, false, false), (MayPlay(game, Hold(game, Trick(cost: "{2}{U}")), "{1}{U}"), MayPlay(game, Hold(game, Relic with { ManaCost = ManaCost.Parse("{2}") }), "{1}"), MayPlay(game, Hold(game, Trick(cost: "{2}"), P1), "{1}", P1)));
        PlayFrom(game, Bear, "{1}{G}");
        for (var i = 0; i < spells; i++)
            PlayFrom(game, Trick(cost: "{1}{U}", type: i % 2 == 0 ? "Instant" : "Sorcery"), "{U}");
        PlayFrom(game, Trick(), "{1}", P1);
        Assert.Equal(2, Hand(game));
        Begin(game, Step.End);
        Next(game, P0);
        PlayFrom(game, Bear, "{1}{G}");
        PlayFrom(game, Trick(), "{1}", P1);
        Assert.Equal(2, Hand(game));
        PlayFrom(game, Trick(), "");
        Assert.Equal((solved ? 3 : 2, Zone.Battlefield), (Hand(game), In(game, it)));
    }

    [Fact]
    public void Beckoning_Will_o_Wisp_lures_attackers_to_the_chosen_player()
    {
        var game = Start();
        var (mine, home) = (Mine(game), Mine(game, "Home"));
        var it = Play(game, "Beckoning Will-o'-Wisp", "{2}{W}");
        Assert.Equal(("1/3", true), (PT(game, it), Has(game, it, "Flying")));
        Attack(game, mine);
        Assert.Equal("2/2", PT(game, mine));
        game.Emit(new CombatEnded());
        game.Emit(new Untapped(mine));
        Combat(game, Step.BeginCombat, [mine]);
        Combat(game, Step.DeclareAttackers, [mine]);
        Assert.Equal(("3/2", "2/2"), (PT(game, mine), PT(game, home)));
        game.Emit(new CombatEnded());
        Next(game, P1);
        var foe = Foe(game);
        Combat(game, Step.BeginCombat, [foe]);
        Combat(game, Step.DeclareAttackers, [foe]);
        Assert.Equal((true, "2/2"), (game.State.Object(foe).Attacking, PT(game, foe)));
    }

    static ObjectId Town(Game game, PlayerId? of = null) => Put(game, Thing("Town", "", "Land") with { Subtypes = ["Town"], ManaCost = ManaCost.Free }, of ?? P0);

    [Theory]
    [InlineData(5)]
    [InlineData(4)]
    public void The_Wandering_Minstrel_sings_of_five_towns(int towns)
    {
        var game = Start();
        var mine = Mine(game);
        var it = Play(game, "The Wandering Minstrel", "{G}{U}");
        for (var i = 0; i < towns; i++)
            Town(game);
        Town(game, P1);
        Begin(game, Step.BeginCombat, P1);
        Assert.Empty(Tokens(game));
        Begin(game, Step.BeginCombat);
        Assert.Equal(towns == 5 ? "2/2 White Blue Black Red Green Creature Elemental" : "", Made(game));
        var foe = Foe(game);
        Pay(game, it, "{3}{W}{U}{B}{R}{G}");
        Assert.Equal(($"{2 + towns}/{2 + towns}", "1/3", "2/2"), (PT(game, mine), PT(game, it), PT(game, foe)));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Fact]
    public void The_Wandering_Minstrel_has_lands_enter_untapped()
    {
        var game = Start();
        Assert.True(Tapped(game, PlayLand(game, "Tranquil Cove")));
        Next(game, P0);
        Put(game, "The Wandering Minstrel");
        Assert.False(Tapped(game, PlayLand(game, "Tranquil Cove")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Redemptor_Dreadnought_carries_a_fallen_warrior_into_battle(bool exile)
    {
        var game = Start(new Do("Dead", yes: exile, few: !exile));
        var (dead, other) = (Bury(game, Creature("Dead", 3, 1)), Bury(game, Creature("Theirs", 9, 9), P1));
        var it = Play(game, "Redemptor Dreadnought", "{5}");
        Assert.Equal(("4/4", true, exile ? Zone.Exile : Zone.Graveyard, Zone.Graveyard), (PT(game, it), Has(game, it, "Trample"), In(game, dead), In(game, other)));
        Combat(game, Step.BeginCombat, [it]);
        Combat(game, Step.DeclareAttackers, [it]);
        Assert.Equal(exile ? "7/7" : "4/4", PT(game, it));
        Next(game, P1);
        Assert.Equal("4/4", PT(game, it));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void West_Wind_Avatar_eats_a_land_and_draws_for_what_disappeared(bool yes)
    {
        var game = Start(new Do("Forest", yes: yes));
        var (forest, mine) = (Land(game), Mine(game));
        var it = Play(game, "West Wind Avatar", "{5}{G}{G}");
        Assert.Equal(("7/7", true, yes ? Zone.Graveyard : Zone.Battlefield, yes ? 23 : 20), (PT(game, it), Has(game, it, "Trample"), In(game, forest), Life(game)));
        Begin(game, Step.End);
        Assert.Equal(yes ? 1 : 0, Hand(game));
        Turn(game, P0);
        Dies(game, Foe(game));
        Begin(game, Step.End);
        Assert.Equal(yes ? 1 : 0, Hand(game));
        Turn(game, P0);
        var plains = Land(game, "Forest");
        Fight(game, [it]);
        Assert.Equal((yes ? Zone.Graveyard : Zone.Battlefield, yes ? 26 : 20, Zone.Battlefield), (In(game, plains), Life(game), In(game, mine)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Rat_King_breeds_when_something_of_yours_disappeared(int whose)
    {
        var game = Start();
        var it = Play(game, "Rat King, Verminister", "{1}{B}");
        var relic = Put(game, Relic, new PlayerId(whose));
        Begin(game, Step.End);
        Assert.Empty(Tokens(game));
        Begin(game, Step.Main1);
        game.MoveToZone(relic, Zone.Exile);
        Begin(game, Step.End);
        Assert.Equal((whose == 0 ? "1/1 Black Creature Rat" : "", whose == 0 ? "2/2" : "1/1"), (Made(game), PT(game, it)));
    }

    [Fact]
    public void Rat_King_trades_three_rats_for_all_of_a_name()
    {
        var game = Start(new Do("Dead|Rat"));
        var it = Play(game, "Rat King, Verminister", "{1}{B}");
        var (dead, second, other, theirs) = (Bury(game, Creature("Dead")), Bury(game, Creature("Dead")), Bury(game, Creature("Else")), Bury(game, Creature("Dead"), P1));
        for (var i = 0; i < 2; i++)
            Mine(game, "Rat", type: "Rat");
        // The king is a Rat himself, and may go with them.
        var third = Mine(game, "Rat", type: "Rat");
        Pay(game, it, "{T}");
        Assert.Equal("Battlefield,Battlefield,Battlefield,Graveyard,Graveyard,Graveyard", Zones(game, it, dead, second, other, theirs, third));
        Assert.Equal((true, true, 0), (Tapped(game, dead), Tapped(game, second), On(game, "Rat")));
        game.Emit(new Untapped(it));
        Bury(game, Creature("Dead"));
        Mine(game, "Rat", type: "Rat");
        Assert.False(Offered(game, it));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Michelangelo_raids_the_fridge_after_an_attack(bool attacked)
    {
        var game = Start(new Do("Michelangelo, the Heart"));
        var it = Play(game, "Michelangelo, the Heart", "{1}{G}");
        Assert.Equal(("2/1", true), (PT(game, it), Has(game, it, "Trample")));
        Fight(game, attacked ? [it] : []);
        Combat(game, Step.Main2, []);
        Assert.Equal((attacked ? 1 : 0, attacked ? 1 : 0), (Counters(game, it), Kind(game, "Food")));
        Next(game, P0);
        Page(game);
        Assert.Equal(attacked ? 1 : 0, Counters(game, it));
    }

    [Fact]
    public void Falcon_brings_Redwing_who_surveils()
    {
        var game = Start();
        var it = Play(game, "Falcon, Winged Wonder", "{4}{U}");
        Assert.Equal(("3/4", true), (PT(game, it), Has(game, it, "Flying")));
        var redwing = Assert.Single(Tokens(game));
        Assert.Equal(("Redwing", "1/1 Blue Creature Bird Scout", true, true), (redwing.Card.Name, Looks(game, redwing.Id), Now(game, redwing.Id).Supertypes.Contains("Legendary"), Has(game, redwing.Id, "Flying")));
        game.Emit(new SummoningSicknessCleared(P0));
        Fight(game, [it]);
        Assert.Empty(game.Log.OfType<Scryed>());
        Turn(game, P0);
        Fight(game, [redwing.Id]);
        var seen = Assert.Single(game.Log.OfType<Scryed>());
        Assert.Equal((true, 1, 19 - 3), (seen.Surveil, seen.Top.Count + seen.Bottom.Count, Life(game, P1)));
    }

    [Fact]
    public void Loot_Dispute_takes_the_initiative_and_loots_who_has_it()
    {
        var game = Start();
        var mine = Mine(game);
        Play(game, "Loot Dispute", "{3}{R}");
        Assert.Equal((P0, 1, 1), (game.State.Initiative.Value, game.P0().DungeonRoom, Kind(game, "Treasure")));
        Combat(game, Step.BeginCombat, [mine]);
        Combat(game, Step.DeclareAttackers, [mine]);
        Assert.Equal(1, Kind(game, "Treasure"));
        game.Emit(new CombatEnded());
        Turn(game, P0);
        game.Emit(new TookInitiative(P1));
        Combat(game, Step.BeginCombat, [mine]);
        Combat(game, Step.DeclareAttackers, [mine]);
        Assert.Equal(2, Kind(game, "Treasure"));
    }

    [Fact]
    public void Loot_Dispute_ends_a_dungeon_with_a_dragon()
    {
        var game = Start();
        Put(game, "Loot Dispute");
        Settle(game);
        for (var i = 0; i < 9 && game.P0().DungeonsCompleted == 0; i++)
        {
            Assert.Equal(0, Kind(game, "Dragon"));
            typeof(Game).GetMethod("TakeInitiative", Hidden).Invoke(game, [P0, null]);
            Settle(game);
        }
        Assert.Equal((1, 1), (game.P0().DungeonsCompleted, Kind(game, "Dragon")));
        Assert.Equal(("5/5 Red Creature Dragon", true), (Looks(game, Token(game, "Dragon")), Has(game, Token(game, "Dragon"), "Flying")));
    }

    [Fact]
    public void Reaver_Titan_fires_as_it_attacks_behind_its_shields()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Reaver Titan", "{7}");
        var (mine, small, big) = (Mine(game, power: 3), Foe(game, "Small", cost: "{2}{G}"), Foe(game, "Big", cost: "{3}{G}"));
        Assert.Equal(("Colorless Artifact Vehicle", false), (Looks(game, it), Offered(game, it)));
        Count(game, mine, "+1/+1", 1);
        Pay(game, it);
        Assert.Equal(("10/10 Colorless Artifact Creature Vehicle", true), (Looks(game, it), Tapped(game, mine)));
        Combat(game, Step.BeginCombat, [it]);
        Combat(game, Step.DeclareAttackers, [it]);
        Assert.Equal((15, 20), (Life(game, P1), Life(game)));
        Combat(game, Step.DeclareBlockers, [it], (small, it));
        Assert.Null(game.State.Object(small).Blocking);
        game.Emit(new CombatEnded());
        game.Emit(new Untapped(it));
        Assert.True(Blocks(game, big, it));
        var (bolt, doom) = (Hold(game, "Shatter"), Hold(game, "Scour from Existence"));
        Assert.Equal((false, true), (MayPlay(game, bolt, "{1}{R}"), MayPlay(game, doom, "{7}")));
    }

    [Fact]
    public void Zenos_weakens_all_but_his_friend_and_becomes_Shinryu_when_the_friend_is_gone()
    {
        var game = Start(new Do("Friend"));
        var (friend, foe, mine) = (Foe(game, "Friend"), Foe(game, toughness: 3), Mine(game));
        var it = Play(game, "Zenos yae Galvus // Shinryu, Transcendent Rival", "{3}{B}{B}");
        Assert.Equal(("4/4", "2/2", "0/1", Zone.Graveyard), (PT(game, it), PT(game, friend), PT(game, foe), In(game, mine)));
        Next(game, P1);
        Assert.Equal("2/3", PT(game, foe));
        Dies(game, foe);
        Assert.Equal("4/4 Black Creature Human Noble Warrior", Looks(game, it));
        game.MoveToZone(friend, Zone.Hand);
        Settle(game);
        Assert.Equal(("8/8 Black Creature Dragon", true, 20), (Looks(game, it), Has(game, it, "Flying"), Life(game, P1)));
        Hit(game, it, P1, 20);
        Assert.Equal((true, false), (game.P1().Lost, game.P0().Lost));
    }

    [Fact]
    public void Edgar_rebuilds_one_artifact_a_turn_and_attacks_with_the_dearest()
    {
        var game = Start();
        var it = Play(game, "Edgar, Master Machinist", "{2}{R}{W}");
        var (dear, second, bear) = (Bury(game, Thing("Dear", "{4}", "Artifact")), Bury(game, Relic), Bury(game, Bear));
        Assert.Equal((false, false), (MayPlay(game, bear, "{1}{G}"), MayPlay(game, dear, "{3}")));
        PlayFrom(game, dear, "{4}");
        Assert.Equal((Zone.Battlefield, true, false), (In(game, dear), Tapped(game, dear), MayPlay(game, second, "{1}")));
        Assert.False(Tapped(game, PlayFrom(game, Relic, "{1}")));
        Put(game, Thing("Theirs", "{9}", "Artifact"), P1);
        Combat(game, Step.BeginCombat, [it]);
        Combat(game, Step.DeclareAttackers, [it]);
        Assert.Equal("6/4", PT(game, it));
        Next(game, P1);
        Assert.Equal(("2/4", false), (PT(game, it), MayPlay(game, second, "{1}")));
        Next(game, P0);
        Assert.True(MayPlay(game, second, "{1}"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_Master_steals_the_body_of_a_creature_you_give_up(bool yes)
    {
        var game = Start(new Do("Serra Angel", yes: yes));
        var (angel, foe) = (Put(game, "Serra Angel"), Foe(game));
        var it = Play(game, "The Master, Formed Anew", "{U}{B}", settle: false);
        game.CheckStateAndTriggers();
        Assert.Equal(2, game.State.Stack.Count);
        ResolveTop(game);
        Assert.Equal((yes ? Zone.Exile : Zone.Battlefield, yes ? 1 : 0), (In(game, angel), Counters(game, angel, "takeover")));
        Settle(game);
        Assert.Equal(yes ? ("4/4", "Serra Angel", true) : ("0/1", "The Master, Formed Anew", false), (PT(game, it), game.State.Object(it).Card.Name, Has(game, it, "Flying")));
        Assert.Equal("Battlefield,Battlefield", Zones(game, it, foe));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Intellect_Devourer_takes_a_thought_and_may_use_it(bool use)
    {
        var game = Start(second: new Do("Ox"));
        var (ox, kept) = (Hold(game, Creature("Ox", cost: "{G}{G}"), P1), Hold(game, Relic, P1));
        var it = Play(game, "Intellect Devourer", "{3}{B}");
        Assert.Equal(("2/4", "Exile,Hand"), (PT(game, it), Zones(game, ox, kept)));
        Assert.False(MayPlay(game, ox, "{G}{G}", P1));
        if (use)
        {
            PlayFrom(game, ox, "{U}{B}");
            Assert.Equal((Zone.Battlefield, P0, P1), (In(game, ox), Whose(game, ox), game.State.Object(ox).Owner));
        }
        Dies(game, it);
        Assert.Equal((use ? Zone.Battlefield : Zone.Hand, use ? 1 : 2), (In(game, ox), Hand(game, P1)));
    }

    [Fact]
    public void Intellect_Devourer_plays_their_land()
    {
        var game = Start();
        var plains = Hold(game, "Plains", P1);
        Enter(game, "Intellect Devourer");
        PlayFrom(game, plains);
        Assert.Equal((Zone.Battlefield, P0, false), (In(game, plains), Whose(game, plains), MayPlay(game, Hold(game, "Forest"))));
    }

    [Fact]
    public void Black_Panther_surveys_a_land_and_mines_it()
    {
        var game = Start(new Do("Forest|Mine"));
        var (forest, theirs) = (Land(game), Land(game, "Plains", P1));
        var it = Play(game, "Black Panther, Wakandan King", "{G}{W}");
        Assert.Equal(("2/2", true, 1), (PT(game, it), Has(game, it, "FirstStrike"), Counters(game, forest)));
        var mine = PlayFrom(game, Creature("Mine"), "{1}{G}");
        PlayFrom(game, Relic, "{1}");
        Next(game, P1);
        PlayFrom(game, Creature("Foe"), "{1}{G}", P1);
        Next(game, P0);
        Assert.Equal((2, 0), (Counters(game, forest), Counters(game, theirs)));
        Pay(game, it, "{3}");
        Assert.Equal((0, "4/4", 22, 1), (Counters(game, forest), PT(game, mine), Life(game), Hand(game)));
        Pay(game, it, "{3}");
        Assert.Equal(("4/4", 22, 1), (PT(game, mine), Life(game), Hand(game)));
    }

    [Theory]
    [InlineData("Demon", 12)]
    [InlineData("Angel", 17)]
    public void Aspiring_Champion_ascends_to_another_creature(string type, int life)
    {
        var game = Start();
        var it = Play(game, "Aspiring Champion", "{3}{R}");
        Assert.Equal(("3/3", true), (PT(game, it), Has(game, it, "Menace")));
        var deeper = Top(game, Creature("Deeper"));
        var found = Top(game, Creature("Found", 5, 5, type));
        var shock = Top(game, "Shock");
        var shuffled = game.Log.OfType<LibraryShuffled>().Count();
        Fight(game, [it]);
        Assert.Equal((life, 20), (Life(game, P1), Life(game)));
        Assert.Equal("Graveyard,Battlefield,Library,Library", Zones(game, it, found, shock, deeper));
        Assert.Equal((P0, shuffled + 1, 42), (Whose(game, found), game.Log.OfType<LibraryShuffled>().Count(), Library(game)));
    }

    [Fact]
    public void Old_One_Eye_brings_a_brood_that_tramples()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Old One Eye", "{5}{G}");
        Assert.Equal(("6/6", "5/5 Green Creature Tyranid"), (PT(game, it), Made(game)));
        Assert.Equal((true, true, true, false), (Has(game, it, "Trample"), Has(game, mine, "Trample"), Has(game, Tokens(game)[0].Id, "Trample"), Has(game, foe, "Trample")));
        Page(game);
        Assert.Equal(0, Hand(game));
    }

    [Theory]
    [InlineData(2, true, true)]
    [InlineData(2, false, false)]
    [InlineData(1, true, false)]
    public void Old_One_Eye_heals_for_two_cards(int cards, bool yes, bool back)
    {
        var game = Start(new Do(yes: yes));
        var it = Bury(game, "Old One Eye");
        for (var i = 0; i < cards; i++)
            Hold(game, Relic);
        Next(game, P1);
        Page(game);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Next(game, P0, Step.Upkeep);
        Combat(game, Step.Main2, []);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Page(game);
        Assert.Equal(back ? (Zone.Hand, 1, 2) : (Zone.Graveyard, cards, 1), (In(game, it), Hand(game), Buried(game)));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(0)]
    public void Shadow_of_the_Goblin_trades_a_card_and_avenges_what_comes_from_elsewhere(int cards)
    {
        var game = Start();
        var it = Play(game, "Shadow of the Goblin", "{1}{R}");
        for (var i = 0; i < cards; i++)
            Hold(game, Relic);
        Page(game);
        Assert.Equal((cards == 1 ? "Forest" : "", cards), (InHand(game), Buried(game)));
        PlayFrom(game, Named("Think Twice"), "{1}{U}");
        Assert.Equal(20, Life(game, P1));
        PlayFrom(game, Bury(game, "Think Twice"), "{2}{U}");
        Assert.Equal(19, Life(game, P1));
        PlayFrom(game, Bury(game, "Think Twice", P1), "{2}{U}", P1);
        Assert.Equal((19, 20, Zone.Battlefield), (Life(game, P1), Life(game), In(game, it)));
        Put(game, "Crucible of Worlds");
        PlayFrom(game, Bury(game, "Forest"));
        Assert.Equal(18, Life(game, P1));
    }

    [Fact]
    public void Chaos_Defiler_shells_a_permanent_coming_and_going()
    {
        var game = Start(new Do("Foe|Relic"));
        var (foe, relic, plains, mine) = (Foe(game), Put(game, Relic, P1), Put(game, "Plains", P1), Mine(game));
        var it = Play(game, "Chaos Defiler", "{3}{B}{R}");
        Assert.Equal(("5/4", true, "Graveyard,Battlefield,Battlefield,Battlefield"), (PT(game, it), Has(game, it, "Trample"), Zones(game, foe, relic, plains, mine)));
        Dies(game, it);
        Assert.Equal("Graveyard,Battlefield,Battlefield", Zones(game, relic, plains, mine));
    }

    [Fact]
    public void Dalek_Drone_exterminates()
    {
        var game = Start(new Do("Foe"));
        var (foe, other, mine) = (Foe(game), Foe(game, "Other"), Mine(game));
        var it = Play(game, "Dalek Drone", "{3}{B}{B}");
        Assert.Equal(("3/3", true, true), (PT(game, it), Has(game, it, "Flying"), Has(game, it, "Menace")));
        Assert.Equal(("Graveyard,Battlefield,Battlefield", 17, 20), (Zones(game, foe, other, mine), Life(game, P1), Life(game)));
    }

    [Theory]
    [InlineData(3, 0, 0, "1/1")]
    [InlineData(4, 1, 2, "1/1")]
    [InlineData(7, 1, 2, "1/1")]
    [InlineData(8, 1, 2, "5/5")]
    public void Champions_from_Beyond_reward_parties(int attackers, int drawn, int scried, string size)
    {
        var game = Start();
        var it = PlayFrom(game, Named("Champions from Beyond"), "{9}{W}{W}");
        var heroes = Tokens(game).Select(x => x.Id).ToArray();
        Assert.Equal((9, "1/1 Colorless Creature Hero", Zone.Battlefield), (heroes.Length, Looks(game, heroes[0]), In(game, it)));
        game.Emit(new SummoningSicknessCleared(P0));
        Combat(game, Step.BeginCombat, heroes[..attackers]);
        Combat(game, Step.DeclareAttackers, heroes[..attackers]);
        Assert.Equal((drawn, scried, size, "1/1"), (Hand(game), Scried(game), PT(game, heroes[0]), PT(game, heroes[8])));
        Next(game, P1);
        Assert.Equal("1/1", PT(game, heroes[0]));
    }

    [Theory]
    [InlineData("Shock", "3/2")]
    [InlineData("Forest", "2/2")]
    public void Cait_Sith_draws_a_lucky_card_each_combat(string card, string size)
    {
        var game = Start(new Do("Mine", few: true));
        var mine = Mine(game);
        var it = Play(game, "Cait Sith, Fortune Teller", "{3}{R}");
        var top = Top(game, card);
        Begin(game, Step.BeginCombat, P1);
        Assert.Equal(("3/3", Zone.Library), (PT(game, it), In(game, top)));
        game.Emit(new StepBegan(Step.BeginCombat, P0));
        game.CheckStateAndTriggers();
        ResolveTop(game);
        // The bonus is a trigger of its own, once the card is exiled.
        Assert.Equal((Zone.Exile, 1, "2/2", 1), (In(game, top), Scried(game), PT(game, mine), game.State.Stack.Count));
        Settle(game);
        Assert.Equal((size, "3/3"), (PT(game, mine), PT(game, it)));
        Begin(game, Step.Main2);
        Assert.True(MayPlay(game, top, card == "Shock" ? "{R}" : ""));
        Next(game, P1);
        Next(game, P0);
        Assert.Equal((false, "2/2"), (MayPlay(game, top, card == "Shock" ? "{R}" : ""), PT(game, mine)));
    }

    [Fact]
    public void Grell_Philosopher_tinkers_with_their_artifact()
    {
        var game = Start(new Do("Izzet Cluestone|P1"));
        var (stone, horror, bear) = (Put(game, "Izzet Cluestone", P1), Mine(game, "Horror", type: "Horror"), Mine(game));
        var other = Put(game, "Rod of Ruin", P0);
        var it = Play(game, "Grell Philosopher", "{2}{U}");
        Assert.Equal("1/4", PT(game, it));
        Assert.Equal((true, true, false), (Offered(game, it, "{U}{U}", "draw"), Offered(game, horror, "{U}{U}", "draw"), Offered(game, bear, "{U}{U}", "draw")));
        // (A Horror that isn't tapped would make mana as the Cluestone does.)
        Tap(game, horror);
        Assert.Equal((true, false, false), (Offered(game, it, "{U}{U}", "draw"), Offered(game, it, "{U}{G}", "draw"), Offered(game, it, "{3}", "damage")));
        game.Emit(new Untapped(horror));
        Pay(game, horror, "{U}{U}", "draw", x: true);
        Assert.Equal((Zone.Graveyard, Zone.Battlefield, 1), (In(game, horror), In(game, stone), Hand(game)));
        Next(game, P1);
        Assert.False(Offered(game, it, "{U}{U}", "draw"));
        Next(game, P0, Step.Upkeep);
        Assert.True(Offered(game, it, "{U}{U}", "draw"));
        Assert.Equal(Zone.Battlefield, In(game, other));
    }

    [Theory]
    [InlineData(4, 1)]
    [InlineData(3, 0)]
    [InlineData(1, 0)]
    public void Netherese_Puzzle_Ward_scries_what_it_rolls_and_draws_for_the_best(int roll, int drawn)
    {
        var game = Start();
        Play(game, "Netherese Puzzle-Ward", "{3}{U}");
        Begin(game, Step.Upkeep, P1);
        Assert.Empty(game.Log.OfType<Scryed>());
        Load(game, roll, 4);
        Begin(game, Step.Upkeep);
        Assert.Equal((roll, roll, drawn), (Assert.Single(game.LastDice), Scried(game), Hand(game)));
    }

    [Theory]
    [InlineData("Robot", true, true)]
    [InlineData("Robot", false, false)]
    [InlineData("Wagon", true, true)]
    [InlineData("Relic", true, false)]
    [InlineData("Ox", true, false)]
    public void Szarekh_mills_and_keeps_an_artifact_creature_or_vehicle(string card, bool yes, bool kept)
    {
        var game = Start(new Do(card, yes: yes, few: !yes));
        var it = Play(game, "Szarekh, the Silent King", "{1}{B}{B}{B}");
        Assert.Equal(("3/4", true), (PT(game, it), Has(game, it, "Flying")));
        var found = Top(game, card switch { "Robot" => Robot("Robot"), "Wagon" => Thing("Wagon", "{2}", "Artifact") with { Subtypes = ["Vehicle"] }, "Relic" => Relic, _ => Creature("Ox") });
        Fight(game, [it]);
        Assert.Equal((kept ? Zone.Hand : Zone.Graveyard, kept ? 2 : 3, 38), (In(game, found), Buried(game), Library(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Aboleth_Spawn_reads_the_thoughts_of_a_creature_of_theirs(bool yes)
    {
        var game = Start(new Do("Foe", yes: yes), new Do("Mine"));
        var (mine, foe) = (Mine(game, toughness: 9), Foe(game, toughness: 9));
        Next(game, P1);
        var it = Play(game, "Aboleth Spawn", "{2}{U}");
        Assert.Equal("2/3", PT(game, it));
        PlayFrom(game, Named("Elvish Visionary"), "{1}{G}", P1);
        Assert.Equal((yes ? 1 : 0, 1), (Hand(game), Hand(game, P1)));
        PlayFrom(game, Named("Flametongue Kavu"), "{3}{R}", P1);
        Assert.Equal((4, yes ? 4 : 0), (Damage(game, mine), Damage(game, foe)));
        Next(game, P0);
        PlayFrom(game, Named("Elvish Visionary"), "{1}{G}");
        Assert.Equal(yes ? 2 : 1, Hand(game));
    }

    [Fact]
    public void Aboleth_Spawn_ignores_what_others_trigger_and_wards_itself()
    {
        var game = Start(second: new Do("Aboleth Spawn"));
        var it = Put(game, "Aboleth Spawn");
        Put(game, "Soul Warden", P1);
        Next(game, P1);
        PlayFrom(game, Bear, "{1}{G}", P1);
        Assert.Equal((20, 21), (Life(game), Life(game, P1)));
        var shock = Hold(game, "Shock", P1);
        Pool(game, "{1}{R}", P1);
        game.Take(Way(game, shock, P1), P1);
        Settle(game);
        Assert.Equal((0, Zone.Graveyard), (Damage(game, it), In(game, shock)));
    }

    [Theory]
    [InlineData(4, true)]
    [InlineData(3, false)]
    public void Case_of_the_Trampled_Garden_is_solved_by_eight_power_and_leads_attacks(int power, bool solved)
    {
        var game = Start(new Do("Mine|Second"));
        var (mine, second) = (Mine(game, power: power), Mine(game, "Second"));
        Foe(game, power: 9);
        var it = Play(game, "Case of the Trampled Garden", "{2}{G}");
        Assert.Equal((1, 1), (Counters(game, mine), Counters(game, second)));
        Begin(game, Step.End);
        Next(game, P0);
        Combat(game, Step.BeginCombat, [second]);
        Combat(game, Step.DeclareAttackers, [second]);
        Assert.Equal((1, solved ? 2 : 1, solved, false), (Counters(game, mine), Counters(game, second), Has(game, second, "Trample"), Has(game, mine, "Trample")));
        Next(game, P1);
        Assert.Equal((solved ? 2 : 1, false, Zone.Battlefield), (Counters(game, second), Has(game, second, "Trample"), In(game, it)));
    }

    [Fact]
    public void The_Fifth_Doctor_strengthens_and_untaps_those_who_kept_the_peace()
    {
        var game = Start();
        var (home, attacker, foe) = (Mine(game, "Home"), Mine(game, "Attacker"), Foe(game));
        Next(game, P0);
        var it = Play(game, "The Fifth Doctor", "{2}{W}{U}");
        Fight(game, [attacker]);
        foreach (var x in new[] { home, attacker, foe, it })
            Tap(game, x);
        Begin(game, Step.End);
        Assert.Equal((1, 0, 0, 0), (Counters(game, home), Counters(game, attacker), Counters(game, it), Counters(game, foe)));
        Assert.Equal("False,True,True,True", string.Join(",", Tapped(game, home), Tapped(game, attacker), Tapped(game, it), Tapped(game, foe)));
        Turn(game, P1);
        Begin(game, Step.End, P1);
        Assert.Equal(1, Counters(game, home));
        Turn(game, P0);
        Begin(game, Step.End);
        Assert.Equal((2, 1, 1), (Counters(game, home), Counters(game, attacker), Counters(game, it)));
    }

    [Fact]
    public void Fealty_to_the_Realm_is_as_old_as_when_it_came_whoever_is_monarch()
    {
        var game = Start(new Do("Foe"), new Do("Foe"));
        var foe = Foe(game);
        Play(game, "Fealty to the Realm", "{4}{U}");
        Next(game, P1);
        var magic = PlayFrom(game, Named("Control Magic"), "{2}{U}{U}", P1);
        Assert.Equal(P1, Whose(game, foe));
        foreach (var monarch in new[] { P1, P0 })
        {
            game.Emit(new BecameMonarch(monarch));
            Settle(game);
            Assert.Equal(P1, Whose(game, foe));
        }
        Dies(game, magic);
        Assert.Equal(P0, Whose(game, foe));
    }

    [Fact]
    public void A_creature_taken_for_the_turn_and_then_enchanted_goes_back_to_its_owner()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        Play(game, "Act of Treason", "{2}{R}");
        var magic = PlayFrom(game, Named("Control Magic"), "{2}{U}{U}");
        Next(game, P1);
        Assert.Equal(P0, Whose(game, foe));
        Dies(game, magic);
        Assert.Equal(P1, Whose(game, foe));
    }

    [Fact]
    public void Vault_13_Dwellers_Journey_told_again_returns_two_and_buries_the_rest()
    {
        var game = Start(new Do("Mine|Foe|Fourth|Third"));
        var (mine, foe) = (Mine(game), Foe(game));
        var saga = Play(game, "Vault 13: Dweller's Journey", "{3}{W}");
        var (third, fourth) = (Mine(game, "Third"), Foe(game, "Fourth"));
        Count(game, saga, "lore", -1);
        Page(game);
        Assert.Equal("Exile,Exile,Exile,Exile", Zones(game, mine, foe, third, fourth));
        Page(game, 2);
        Assert.Equal("Battlefield,Battlefield,Library,Library,Graveyard", Zones(game, mine, foe, third, fourth, saga));
        Assert.Equal((third, fourth, P0, P1), (game.P0().Library[^1], game.P1().Library[^1], Whose(game, mine), Whose(game, foe)));
    }
}
