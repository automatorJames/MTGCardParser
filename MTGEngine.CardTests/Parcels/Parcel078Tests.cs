using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of the cards of parcel 078: what comes after a first sentence is done ("then if …", "if you do", "… instead"), the top card of a library looked at, kinship, and what any player may do.</summary>
public sealed class Parcel078Tests : CardPlay
{
    static ObjectId Mine(Game game, string name = "Mine", int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}", Zone zone = Zone.Battlefield) =>
        Put(game, Creature(name, power, toughness, type, cost), P0, zone);

    static ObjectId Foe(Game game, string name = "Foe", int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}", Zone zone = Zone.Battlefield) =>
        Put(game, Creature(name, power, toughness, type, cost), P1, zone);

    static ObjectId Hold(Game game, CardDefinition card, PlayerId? of = null) => Put(game, card, of ?? P0, Zone.Hand);

    static ObjectId Bury(Game game, CardDefinition card, PlayerId? of = null) => Put(game, card, of ?? P0, Zone.Graveyard);

    static void Times(int count, Action act)
    {
        for (var i = 0; i < count; i++) act();
    }

    static CardDefinition Relic(string name = "Relic", string cost = "{1}") => Thing(name, cost, "Artifact") with { Power = null, Toughness = null };

    static CardDefinition Rite(string name = "Rite", string cost = "{1}") => Thing(name, cost, "Sorcery") with { Power = null, Toughness = null };

    static CardDefinition Food => Relic("Snack") with { Subtypes = ["Food"] };

    static CardDefinition Token(CardDefinition card) => card with { IsToken = true };

    /// <summary>Lands that are tapped, so that they pay for nothing.</summary>
    static ObjectId[] Lands(Game game, params string[] names) => [.. names.Select(x =>
    {
        var id = Put(game, x);
        game.Emit(new Tapped(id));
        return id;
    })];

    /// <summary>Puts these on top of a library, the first on top of all.</summary>
    static ObjectId[] Deck(Game game, params CardDefinition[] cards) => [.. cards.Reverse().Select(x => Top(game, x)).ToList().AsEnumerable().Reverse()];

    static int Left(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Pool.Total;

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static string Lives(Game game) => $"{Life(game)}:{Life(game, P1)}";

    static string Hands(Game game) => $"{Hand(game)}:{Hand(game, P1)}";

    static void Gain(Game game, int amount, PlayerId? who = null)
    {
        game.ChangeLife(who ?? P0, amount, "test");
        Settle(game);
    }

    static void Upkeep(Game game, PlayerId? of = null) => Begin(game, Step.Upkeep, of);

    static void End(Game game, PlayerId? of = null) => Begin(game, Step.End, of);

    static void Crown(Game game, PlayerId? who = null) => game.Emit(new BecameMonarch(who ?? P0));

    /// <summary>Having completed a dungeon.</summary>
    static void Explored(Game game) => game.Emit(new DungeonCompleted(P0, Game.Undercity));

    static List<CastSpell> Ways(Game game, ObjectId card, string mana, PlayerId? by = null)
    {
        Pool(game, mana, by);
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).OfType<CastSpell>().Where(x => x.Card == card).ToList();
    }

    /// <summary>Whether a card can be played now, as a land or as a spell with mana of every color there.</summary>
    static bool Playable(Game game, ObjectId card) => CanCast(game, card) || game.LegalActions(P0).OfType<PlayLand>().Any(x => x.Card == card);

    /// <summary>Casts a card from wherever it is with just this mana in the pool, all of which goes into it.</summary>
    static ObjectId Spend(Game game, ObjectId card, string mana, int? alternative = null, PlayerId? by = null, bool settle = true)
    {
        game.Take(Ways(game, card, mana, by).First(x => alternative is null || x.Alternative == alternative), by ?? P0);
        Assert.Equal(0, Left(game, by));
        if (settle) Settle(game);
        game.Emit(new SummoningSicknessCleared(by ?? P0));
        return card;
    }

    static ObjectId Spend(Game game, CardDefinition card, string mana, bool settle = true) => Spend(game, Hold(game, card), mana, -1, settle: settle);

    /// <summary>Player 1 casts a card in player 0's turn, whatever it is.</summary>
    static ObjectId Theirs(Game game, CardDefinition card, bool settle = true) => Cast(game, card with { Keywords = card.Keywords.Add("Flash") }, P1, settle: settle);

    /// <summary>Casts a card and puts on the stack what triggers as it is cast.</summary>
    static ObjectId Casting(Game game, CardDefinition card)
    {
        var id = Cast(game, card, settle: false);
        game.CheckStateAndTriggers();
        return id;
    }

    static string Kinds(Game game, PlayerId? of = null) => string.Join(",", Tokens(game, of).Select(x => x.Card.Name).Order());

    static string OnTop(Game game, int count = 1) => string.Join(",", game.P0().Library.Take(count).Select(x => game.State.Object(x).Card.Name));

    static string AtBottom(Game game, int count) => string.Join(",", game.P0().Library.TakeLast(count).Select(x => game.State.Object(x).Card.Name).Order());

    static string Words(Game game, ObjectId id, params string[] keywords) => string.Join(",", keywords.Where(x => Has(game, id, x)));

    // ---- "if you do", "when you do" and "then if" at a step of the turn ----

    [Theory]
    [InlineData("Bonesplitter", true, "4/2", 0)]
    [InlineData("Bonesplitter", false, "2/2", 1)]
    [InlineData(null, true, "2/2", 1)]
    public void Weapons_Vendor_hands_out_a_weapon_for_one_mana(string gear, bool pays, string looks, int left)
    {
        var game = Start(new Do("Bonesplitter|Mine", yes: pays));
        Play(game, "Weapons Vendor", "{3}{W}");
        Assert.Equal(1, Hand(game));
        var mine = Mine(game);
        Put(game, "Bonesplitter", gear is null ? P1 : P0);
        Pool(game, "{1}");
        Begin(game, Step.BeginCombat);
        Assert.Equal((looks, left), (PT(game, mine), Left(game)));
    }

    [Theory]
    [InlineData("Pirate", false, true, 1, 2)]
    [InlineData("Pirate", false, false, 0, 4)]
    [InlineData("Pirate", true, true, 0, 4)]
    [InlineData("Elf", false, true, 0, 4)]
    public void Fathom_Fleet_Captain_hires_a_pirate_beside_another_that_is_no_token(string type, bool token, bool pays, int made, int left)
    {
        var game = Start(new Do(yes: pays));
        var it = Play(game, "Fathom Fleet Captain", "{1}{B}");
        Assert.True(Has(game, it, "Menace"));
        Put(game, Creature("Mate", type: type) with { IsToken = token }, P0);
        Pool(game, "{4}");
        Attack(game, it);
        var hired = Tokens(game).Where(x => x.Card.Name != "Mate").ToList();
        Assert.Equal((made, left), (hired.Count, Left(game)));
        Assert.All(hired, x => Assert.Equal(("2/2 Black Creature Pirate", true), (Looks(game, x.Id), Has(game, x.Id, "Menace"))));
    }

    [Theory]
    [InlineData(4, true, true, true)]
    [InlineData(3, true, true, false)]
    [InlineData(4, false, true, false)]
    [InlineData(4, true, false, false)]
    public void Boundary_Lands_Ranger_trades_a_card_beside_a_creature_of_power_four(int power, bool mine, bool yes, bool traded)
    {
        var game = Start(new Do(yes: yes));
        Play(game, "Boundary Lands Ranger", "{1}{R}");
        Put(game, Creature("Big", power, 4), mine ? P0 : P1);
        var spare = Hold(game, Bear);
        Begin(game, Step.BeginCombat);
        Assert.Equal((traded ? Zone.Graveyard : Zone.Hand, 1, traded ? 39 : 40), (In(game, spare), Hand(game), Library(game)));
        var other = Hold(game, Bear);
        Next(game, P1, Step.BeginCombat);
        Assert.Equal(Zone.Hand, In(game, other));
    }

    [Theory]
    [InlineData(6, Zone.Battlefield)]
    [InlineData(5, Zone.Exile)]
    public void Fight_Rigging_plays_its_hidden_card_once_a_creature_has_power_seven(int power, Zone zone)
    {
        var game = Start(new Do("Hidden|Mine"));
        var hidden = Deck(game, Creature("A"), Creature("B"), Creature("Hidden", 3, 3, cost: "{9}"), Creature("C"), Creature("D"))[2];
        Play(game, "Fight Rigging", "{2}{G}");
        Assert.Equal((Zone.Exile, true, "Forest", "A,B,C,D"), (In(game, hidden), game.State.Object(hidden).FaceDown, OnTop(game), AtBottom(game, 4)));
        var mine = Mine(game, power: power, toughness: power);
        Foe(game, power: 9);
        Begin(game, Step.BeginCombat);
        Assert.Equal((1, zone), (Counters(game, mine), In(game, hidden)));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Oil_Gorger_Troll_draws_beside_something_oiled(bool mine, int drawn)
    {
        var game = Start();
        Count(game, mine ? Lands(game, "Forest")[0] : Put(game, "Forest", P1), "oil", 1);
        Play(game, "Oil-Gorger Troll", "{3}{G}{G}");
        Assert.Equal((23, drawn), (Life(game), Hand(game)));
    }

    [Theory]
    [InlineData("Relic", true, Zone.Graveyard, 1)]
    [InlineData("Relic", false, Zone.Graveyard, 0)]
    [InlineData("Darksteel Relic", true, Zone.Battlefield, 1)]
    [InlineData(null, true, Zone.Battlefield, 0)]
    public void Kellan_draws_for_an_artifact_of_yours(string aim, bool mine, Zone zone, int drawn)
    {
        var game = Start(new Do(aim ?? "", few: true));
        var kellan = Play(game, "Kellan, Inquisitive Prodigy // Tail the Suspect", "{2}{G}{U}");
        Assert.Equal("Flying,Vigilance", Words(game, kellan, "Flying", "Vigilance"));
        var relic = Put(game, aim == "Darksteel Relic" ? Named(aim) : Relic(), mine ? P0 : P1);
        Attack(game, kellan);
        Assert.Equal((zone, drawn), (In(game, relic), Hand(game)));
    }

    [Fact]
    public void Tail_the_Suspect_investigates_and_lets_a_second_land_be_played()
    {
        var game = Start();
        var card = Hold(game, Named("Kellan, Inquisitive Prodigy // Tail the Suspect"));
        Assert.DoesNotContain(Ways(game, card, "{1}{G}"), x => x.Alternative == Game.BackFaceCast);
        Spend(game, card, "{G}{U}", Game.BackFaceCast);
        Assert.Equal(("Clue", Zone.Exile), (Kinds(game), In(game, card)));
        game.Emit(new Tapped(PlayLand(game, "Forest")));
        game.Emit(new Tapped(PlayLand(game, "Forest")));
        Assert.False(CanCast(game, Hold(game, Named("Forest"))));
        Spend(game, card, "{2}{G}{U}");
        Assert.Equal((Zone.Battlefield, "3/4"), (In(game, card), PT(game, card)));
    }

    [Theory]
    [InlineData(2, true)]
    [InlineData(1, false)]
    public void Grave_Researcher_is_prepared_to_Reanimate_by_three_dead_creatures(int dead, bool prepared)
    {
        var game = Start(new Do("Big|Seen"));
        var it = Play(game, "Grave Researcher // Reanimate", "{2}{B}");
        Times(dead, () => Bury(game, Creature("Dead")));
        Bury(game, Rite());
        var big = Foe(game, "Big", 5, 5, cost: "{4}{G}", zone: Zone.Graveyard);
        var seen = Top(game, Creature("Seen"));
        Upkeep(game);
        Assert.Equal((Zone.Graveyard, prepared), (In(game, seen), Game.IsPrepared(game.State.Object(it))));
        Begin(game, Step.Main1);
        if (!prepared) return;
        Assert.Empty(Ways(game, it, "{G}"));
        Spend(game, it, "{B}", Game.PreparedCopyCast);
        Assert.Equal((Zone.Battlefield, P0, 15, false), (In(game, big), game.State.Object(big).Controller, Life(game), Game.IsPrepared(game.State.Object(it))));
        Assert.Empty(Ways(game, it, "{B}"));
    }

    [Theory]
    [InlineData(17, true, Zone.Battlefield)]
    [InlineData(16, true, Zone.Exile)]
    [InlineData(20, false, Zone.Battlefield)]
    [InlineData(19, false, Zone.Exile)]
    public void Cemetery_Tampering_plays_its_hidden_card_from_twenty_dead(int dead, bool mills, Zone zone)
    {
        var game = Start(new Do("Hidden", no: mills ? null : "mill"));
        var hidden = Deck(game, Creature("A"), Creature("Hidden", 3, 3, cost: "{9}"), Creature("B"), Creature("C"), Creature("D"))[1];
        Play(game, "Cemetery Tampering", "{2}{B}");
        Assert.Equal((Zone.Exile, true, "A,B,C,D"), (In(game, hidden), game.State.Object(hidden).FaceDown, AtBottom(game, 4)));
        Times(dead, () => Bury(game, Named("Forest")));
        Upkeep(game);
        Assert.Equal((dead + (mills ? 3 : 0), zone), (game.P0().Graveyard.Count, In(game, hidden)));
    }

    [Theory]
    [InlineData(6, Zone.Graveyard, "22:18")]
    [InlineData(5, Zone.Battlefield, "20:20")]
    public void Eye_of_Jace_bursts_over_seven_dead(int dead, Zone zone, string lives)
    {
        var game = Start(new Do("Seen"));
        var eye = Play(game, "Eye of Jace", "{1}");
        Times(dead, () => Bury(game, Named("Forest")));
        var seen = Top(game, Bear with { Name = "Seen" });
        Upkeep(game);
        Assert.Equal((Zone.Graveyard, zone, lives), (In(game, seen), In(game, eye), Lives(game)));
    }

    [Theory]
    [InlineData(10, "19:17", 10)]
    [InlineData(9, "19:20", 10)]
    public void Cecily_casts_a_spell_from_a_hand_of_eleven(int held, string lives, int after)
    {
        var game = Start(new Do("Lightning Bolt|P1"));
        var cecily = Play(game, "Cecily, Haunted Mage", "{1}{U}{B}{R}");
        Hold(game, Named("Lightning Bolt"));
        Times(held - 1, () => Hold(game, Named("Forest")));
        Attack(game, cecily);
        Assert.Equal((lives, after), (Lives(game), Hand(game)));
        Times(3, () => Hold(game, Named("Forest")));
        Next(game, P1);
        Assert.Equal(11, Hand(game));
    }

    [Theory]
    [InlineData(2, 1, "Swamp", true, true)]
    [InlineData(1, 0, "Bayou", true, true)]
    [InlineData(1, 1, "Swamp", true, false)]
    [InlineData(1, 0, "Island", true, false)]
    [InlineData(1, 0, "Swamp", false, false)]
    public void Akuta_returns_for_a_swamp_to_the_fuller_hand(int mine, int theirs, string land, bool yes, bool back)
    {
        var game = Start(new Do(yes: yes));
        var akuta = Play(game, "Akuta, Born of Ash", "{2}{B}{B}");
        Assert.True(Has(game, akuta, "Haste"));
        var swamp = Lands(game, land)[0];
        Times(mine, () => Hold(game, Bear));
        Times(theirs, () => Hold(game, Bear, P1));
        Upkeep(game);
        Assert.Equal(Zone.Battlefield, In(game, swamp));
        Dies(game, akuta);
        Upkeep(game, P1);
        Assert.Equal(Zone.Graveyard, In(game, akuta));
        Upkeep(game);
        Assert.Equal(back ? "Battlefield,Graveyard" : "Graveyard,Battlefield", Zones(game, akuta, swamp));
    }

    [Theory]
    [InlineData(false, true, 3, 15)]
    [InlineData(false, false, 0, 19)]
    [InlineData(true, false, 3, 19)]
    public void Iymrith_is_warded_while_untapped(bool tapped, bool pays, int damage, int left)
    {
        var game = Start(null, new Do("Iymrith, Desert Doom", yes: pays));
        var it = Play(game, "Iymrith, Desert Doom", "{3}{U}{U}");
        Assert.True(Has(game, it, "Flying"));
        if (tapped) game.Emit(new Tapped(it));
        Cast(game, "Lightning Bolt", P1);
        Assert.Equal((damage, left), (Damage(game, it), Left(game, P1)));
    }

    [Theory]
    [InlineData(0, 3)]
    [InlineData(1, 3)]
    [InlineData(2, 3)]
    [InlineData(4, 5)]
    public void Iymrith_fills_the_hand_to_three(int held, int after)
    {
        var game = Start();
        var it = Put(game, "Iymrith, Desert Doom");
        Times(held, () => Hold(game, Bear));
        Hit(game, it, P1, 5);
        Assert.Equal(after, Hand(game));
    }

    [Theory]
    [InlineData("P1", true, true)]
    [InlineData("P1", false, false)]
    [InlineData("P0", true, false)]
    public void Servant_of_the_Stinger_is_given_up_for_any_card_after_a_crime(string aim, bool yes, bool found)
    {
        var game = Start(new Do(aim + "|Want", yes: yes));
        var it = Play(game, "Servant of the Stinger", "{1}{B}");
        Assert.True(Has(game, it, "Deathtouch"));
        var want = Put(game, Rite("Want"), P0, Zone.Library);
        Cast(game, "Lightning Bolt");
        Hit(game, it, P1, 1);
        Assert.Equal(found ? "Graveyard,Hand" : "Battlefield,Library", Zones(game, it, want));
    }

    [Theory]
    [InlineData("creature", true, Zone.Hand, 19)]
    [InlineData("creature", false, Zone.Battlefield, 20)]
    [InlineData("sorcery", true, Zone.Battlefield, 20)]
    [InlineData("theirs", true, Zone.Battlefield, 20)]
    public void Corpses_of_the_Lost_returns_if_you_descended(string dead, bool yes, Zone zone, int life)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Corpses of the Lost", "{2}{B}");
        var token = Assert.Single(Tokens(game)).Id;
        Assert.Equal(("3/2 Black Creature Pirate Skeleton", true), (Looks(game, token), Has(game, token, "Haste")));
        Assert.Equal("2/2", PT(game, Mine(game)));
        if (dead == "sorcery") Bury(game, Rite()); else Dies(game, dead == "theirs" ? Foe(game) : Mine(game, "Dead"));
        End(game, P1);
        Assert.Equal(Zone.Battlefield, In(game, it));
        End(game);
        Assert.Equal((zone, life), (In(game, it), Life(game)));
    }

    [Theory]
    [InlineData(1, 10, "Cat,Cat,New,New,Old")]
    [InlineData(1, 2, "Cat,New,Old")]
    [InlineData(0, 10, "New,Old")]
    public void Ocelot_Pride_makes_a_cat_and_then_doubles_the_tokens_of_the_turn(int gained, int lands, string tokens)
    {
        var game = Start();
        var it = Play(game, "Ocelot Pride", "{W}");
        Assert.Equal("FirstStrike,Lifelink", Words(game, it, "FirstStrike", "Lifelink"));
        Times(lands, () => Lands(game, "Forest"));
        Put(game, Token(Creature("Old")), P0);
        Put(game, Token(Creature("Theirs")), P1);
        Next(game, P0);
        Put(game, Token(Creature("New")), P0);
        if (gained > 0) Gain(game, gained);
        End(game);
        Assert.Equal((tokens, "Theirs"), (Kinds(game), Kinds(game, P1)));
        Assert.All(Tokens(game).Where(x => x.Card.Name == "Cat"), x => Assert.Equal("1/1 White Creature Cat", Looks(game, x.Id)));
    }

    [Theory]
    [InlineData(true, true, 1, 0)]
    [InlineData(true, false, 0, 2)]
    [InlineData(false, true, 0, 2)]
    public void Markov_Purifier_sells_a_card_once_life_was_gained(bool gained, bool pays, int drawn, int left)
    {
        var game = Start(new Do(yes: pays));
        Assert.True(Has(game, Play(game, "Markov Purifier", "{1}{W}{B}"), "Lifelink"));
        if (gained) Gain(game, 1);
        Gain(game, -5);
        Gain(game, 3, P1);
        Pool(game, "{2}");
        End(game);
        Assert.Equal((drawn, left), (Hand(game), Left(game)));
    }

    [Theory]
    [InlineData(null, "2/2")]
    [InlineData("Opt", "3/3")]
    [InlineData("Consider", "3/3")]
    public void Desperate_Futurescribe_strengthens_another_for_good_after_a_scry(string spell, string later)
    {
        var game = Start(new Do("Desperate Futurescribe|Mine"));
        var it = Play(game, "Desperate Futurescribe", "{2}{W}{U}");
        Assert.True(Has(game, it, "Flying"));
        var mine = Mine(game);
        if (spell is not null) Cast(game, spell);
        Begin(game, Step.BeginCombat);
        Assert.Equal(("3/3", "3/4"), (PT(game, mine), PT(game, it)));
        Next(game, P1, Step.BeginCombat);
        Assert.Equal(later, PT(game, mine));
    }

    [Fact]
    public void Daredevil_Dragster_is_worn_out_by_two_combats()
    {
        var game = Start();
        var mine = Mine(game);
        var (foe, car) = (Foe(game), Play(game, "Daredevil Dragster", "{3}"));
        Assert.DoesNotContain("Creature", Now(game, car).Types);
        Fight(game, [mine]);
        Assert.Equal(0, Counters(game, car, "velocity"));
        game.Emit(new Untapped(mine));
        Pay(game, car, "", "crew");
        Assert.Equal((true, "4/4"), (Tapped(game, mine), PT(game, car)));
        Fight(game, [car]);
        Assert.Equal((1, 16 - 2, 0), (Counters(game, car, "velocity"), Life(game, P1), Hand(game)));
        Next(game, P1);
        foreach (var id in new[] { mine, car }) game.Emit(new Untapped(id));
        Pay(game, car, "", "crew");
        Fight(game, [foe], (car, foe));
        Assert.Equal(("Graveyard,Graveyard", 2), (Zones(game, car, foe), Hand(game)));
    }

    [Theory]
    [InlineData(0, 0, true)]
    [InlineData(0, 1, true)]
    [InlineData(1, 0, false)]
    public void Akal_Pakal_looks_for_a_card_after_an_artifact_came(int whose, int turn, bool looks)
    {
        var game = Start(new Do("Want"));
        Play(game, "Akal Pakal, First Among Equals", "{2}{U}");
        Next(game, new PlayerId(turn));
        var deck = Deck(game, Bear, Rite("Want"), Rite("Third"));
        game.MoveToZone(Put(game, Relic(), new PlayerId(whose)), Zone.Exile);
        End(game, new PlayerId(turn));
        Assert.Equal(looks ? "Graveyard,Hand,Library" : "Library,Library,Library", Zones(game, deck));
        Next(game, P0);
        End(game);
        Assert.Equal(Zone.Library, In(game, deck[2]));
    }

    [Theory]
    [InlineData("mine", "6/6 5/5", false)]
    [InlineData("theirs", "4/4 3/3", true)]
    [InlineData("old", "4/4 3/3", true)]
    public void Motivated_Pony_spurs_the_attackers_more_for_food(string food, string looks, bool tapped)
    {
        var game = Start();
        var pony = Play(game, "Motivated Pony", "{4}{G}");
        Assert.Equal("Haste,Trample", Words(game, pony, "Haste", "Trample"));
        var (mate, home) = (Mine(game), Mine(game, "Home"));
        Put(game, Food, food == "theirs" ? P1 : P0);
        if (food == "old") Next(game, P0);
        Attack(game, pony, mate);
        Assert.Equal((looks, "2/2", tapped, tapped), ($"{PT(game, pony)} {PT(game, mate)}", PT(game, home), Tapped(game, pony), Tapped(game, mate)));
        Next(game, P1);
        Assert.Equal("3/3 2/2", $"{PT(game, pony)} {PT(game, mate)}");
    }

    // ---- The initiative ----

    [Theory]
    [InlineData(false, 14)]
    [InlineData(true, 11)]
    public void Tomb_of_Horrors_Adventurer_copies_the_second_spell_of_a_turn(bool explored, int life)
    {
        var game = Start(new Do("P1"));
        Play(game, "Tomb of Horrors Adventurer", "{5}{U}");
        Assert.Equal((P0, 1, 1), (game.State.Initiative, game.P0().DungeonRoom, Hand(game)));
        if (explored) Explored(game);
        Cast(game, "Lightning Bolt");
        Assert.Equal(life, Life(game, P1));
        Cast(game, "Lightning Bolt");
        Assert.Equal(life - 3, Life(game, P1));
        Next(game, P0);
        Cast(game, "Lightning Bolt");
        Assert.Equal(life - 6, Life(game, P1));
        Cast(game, Creature("Twin"));
        Assert.Equal((explored ? 3 : 2, explored ? 2 : 1), (On(game, "Twin"), Tokens(game).Count));
    }

    [Fact]
    public void Safana_finds_treasure_with_the_initiative()
    {
        var game = Start();
        Assert.True(Has(game, Play(game, "Safana, Calimport Cutthroat", "{2}{B}"), "Menace"));
        End(game);
        game.Emit(new TookInitiative(P1));
        End(game);
        Assert.Empty(Tokens(game));
        game.Emit(new TookInitiative(P0));
        End(game);
        Assert.Equal("Treasure", Kinds(game));
        Explored(game);
        End(game);
        Assert.Equal("Treasure,Treasure,Treasure,Treasure", Kinds(game));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void White_Plume_Adventurer_untaps_in_the_opponents_upkeep(bool explored)
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "White Plume Adventurer", "{2}{W}");
        Assert.Equal(P0, game.State.Initiative);
        var (mine, other, foe) = (Mine(game), Mine(game, "Other"), Foe(game));
        foreach (var id in new[] { it, mine, other, foe }) game.Emit(new Tapped(id));
        if (explored) Explored(game);
        Next(game, P1, Step.Upkeep);
        Assert.Equal((false, !explored, !explored, true), (Tapped(game, mine), Tapped(game, other), Tapped(game, it), Tapped(game, foe)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Caves_of_Chaos_Adventurer_plays_what_it_exiles_for_nothing_after_a_dungeon(bool explored)
    {
        var game = Start();
        var it = Play(game, "Caves of Chaos Adventurer", "{3}{R}");
        Assert.Equal((P0, true), (game.State.Initiative, Has(game, it, "Trample")));
        if (explored) Explored(game);
        var loot = Top(game, Creature("Loot", cost: "{4}"));
        Attack(game, it);
        Begin(game, Step.Main2);
        Assert.Equal((Zone.Exile, explored), (In(game, loot), Ways(game, loot, "").Count > 0));
        Assert.NotEmpty(Ways(game, loot, "{4}"));
        Next(game, P0);
        Assert.Empty(Ways(game, loot, "{4}"));
    }

    [Theory]
    [InlineData(false, "2/2", "Deathtouch")]
    [InlineData(true, "7/2", "Deathtouch,FirstStrike,Menace")]
    public void Rilsa_Rael_arms_an_attacker(bool explored, string looks, string words)
    {
        var game = Start(new Do("Home|Mine"));
        var it = Play(game, "Rilsa Rael, Kingpin", "{3}{U}{B}");
        Assert.Equal((P0, true), (game.State.Initiative, Has(game, it, "Deathtouch")));
        if (explored) Explored(game);
        var (mine, home) = (Mine(game), Mine(game, "Home"));
        string Armed(ObjectId id) => $"{PT(game, id)} {Words(game, id, "Deathtouch", "FirstStrike", "Menace")}";
        Attack(game, mine);
        Assert.Equal(($"{looks} {words}", "2/2 "), (Armed(mine), Armed(home)));
        Next(game, P1);
        Assert.Equal("2/2 ", Armed(mine));
    }

    // ---- "if you … this way" ----

    [Theory]
    [InlineData("creature", 16)]
    [InlineData("sorcery", 20)]
    [InlineData("none", 20)]
    public void Cragganwick_Cremator_hurls_the_creature_it_discards(string held, int life)
    {
        var game = Start(new Do("P1"));
        var card = held == "none" ? default : Hold(game, held == "creature" ? Creature("Spare", 4, 1) : Rite());
        Play(game, "Cragganwick Cremator", "{2}{R}{R}");
        Assert.Equal((life, 0), (Life(game, P1), Hand(game)));
        if (held != "none") Assert.Equal(Zone.Graveyard, In(game, card));
    }

    [Theory]
    [InlineData(true, true, "Dinosaur")]
    [InlineData(true, false, "Dinosaur,Treasure")]
    [InlineData(false, false, "Treasure")]
    public void Bonehoard_Dracosaur_digs_up_two_cards(bool firstLand, bool secondLand, string tokens)
    {
        var game = Start();
        var it = Play(game, "Bonehoard Dracosaur", "{3}{R}{R}");
        Assert.Equal("FirstStrike,Flying", Words(game, it, "FirstStrike", "Flying"));
        var dug = Deck(game, firstLand ? Named("Island") : Bear, secondLand ? Named("Island") : Bear);
        Upkeep(game);
        Assert.Equal(("Exile,Exile", tokens), (Zones(game, dug), Kinds(game)));
        Assert.All(Tokens(game).Where(x => x.Card.Name == "Dinosaur"), x => Assert.Equal("3/1 Red Creature Dinosaur", Looks(game, x.Id)));
        Begin(game, Step.Main1);
        Assert.All(dug, x => Assert.True(Playable(game, x)));
        Next(game, P0);
        Assert.All(dug, x => Assert.False(Playable(game, x)));
    }

    [Theory]
    [InlineData(0, true, true, "5/5 White Creature Giant")]
    [InlineData(1, true, true, "5/5 White Creature Giant")]
    [InlineData(0, false, true, "2/4 Blue Creature Shapeshifter")]
    [InlineData(0, true, false, "2/4 Blue Creature Shapeshifter")]
    public void Vesuvan_Drifter_becomes_the_creature_on_top_and_still_flies(int turn, bool creature, bool yes, string looks)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Vesuvan Drifter", "{2}{U}");
        Next(game, new PlayerId(turn));
        var model = Top(game, creature ? Creature("Model", 5, 5, "Giant", "{W}") : Rite());
        game.CheckStateAndTriggers();
        Assert.Equal((true, false), (game.State.Object(model).IsKnownTo(P0), game.State.Object(model).IsKnownTo(P1)));
        Begin(game, Step.BeginCombat, new PlayerId(turn));
        Assert.Equal((looks, true, Zone.Library), (Looks(game, it), Has(game, it, "Flying"), In(game, model)));
        Next(game, new PlayerId(1 - turn));
        Assert.Equal("2/4 Blue Creature Shapeshifter", Looks(game, it));
    }

    [Theory]
    [InlineData("Island", 17)]
    [InlineData("Forest", 20)]
    public void Serendib_Djinn_eats_a_land_each_upkeep(string land, int life)
    {
        var game = Start(new Do(land));
        var lands = Lands(game, "Island", "Forest");
        var it = Play(game, "Serendib Djinn", "{2}{U}{U}");
        Assert.True(Has(game, it, "Flying"));
        Upkeep(game);
        Assert.Equal((land == "Island" ? "Graveyard,Battlefield" : "Battlefield,Graveyard", life, Zone.Battlefield), (Zones(game, lands), Life(game), In(game, it)));
        Upkeep(game);
        Assert.Equal(("Graveyard,Graveyard", 17, Zone.Graveyard), (Zones(game, lands), Life(game), In(game, it)));
    }

    [Theory]
    [InlineData("Snow-Covered Forest", true, true, "Graveyard,Battlefield", 20)]
    [InlineData("Forest", true, false, "Graveyard,Battlefield", 20)]
    [InlineData("Forest", false, false, "Battlefield,Graveyard", 13)]
    [InlineData("Island", true, false, "Battlefield,Graveyard", 13)]
    public void Gargantuan_Gorilla_wants_a_forest_each_upkeep(string land, bool yes, bool tramples, string zones, int life)
    {
        var game = Start(new Do(yes: yes));
        var forest = Lands(game, land)[0];
        var it = Play(game, "Gargantuan Gorilla", "{4}{G}{G}{G}");
        Upkeep(game);
        Assert.Equal((zones, tramples, life), (Zones(game, forest, it), Has(game, it, "Trample"), Life(game)));
        Next(game, P1);
        Assert.False(Has(game, it, "Trample"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Gargantuan_Gorilla_trades_blows_with_another_creature(bool gone)
    {
        var game = Start(new Do("Gargantuan Gorilla|Foe"));
        var (it, foe) = (Put(game, "Gargantuan Gorilla"), Foe(game, power: 3, toughness: 9));
        Pay(game, it, "{T}", "deals damage", settle: false);
        if (gone) game.MoveToZone(it, Zone.Hand);
        Settle(game);
        Assert.Equal((7, gone ? 0 : 3), (Damage(game, foe), Damage(game, it)));
    }

    [Theory]
    [InlineData(Zone.Library, true)]
    [InlineData(Zone.Graveyard, false)]
    [InlineData(Zone.Hand, false)]
    public void Mishra_finds_another_artifact_of_the_same_name(Zone zone, bool shuffled)
    {
        var game = Start(new Do("Sol Ring", no: "not only"));
        Play(game, "Mishra, Artificer Prodigy", "{1}{U}{B}{R}");
        var twin = Put(game, "Sol Ring", P0, zone);
        Put(game, "Darksteel Relic", P0, zone);
        var before = game.Log.Count;
        var ring = Casting(game, Named("Sol Ring"));
        Assert.Equal(Zone.Stack, In(game, ring));
        ResolveTop(game);
        Assert.Equal((Zone.Battlefield, Zone.Stack, shuffled), (In(game, twin), In(game, ring), game.Log.Skip(before).Any(x => x is LibraryShuffled { Player: var who } && who == P0)));
        Settle(game);
        Assert.Equal((2, 0), (On(game, "Sol Ring"), On(game, "Darksteel Relic")));
        var spell = Put(game, "Lightning Bolt", P0, zone);
        Cast(game, "Lightning Bolt");
        Assert.Equal(zone, In(game, spell));
    }

    [Theory]
    [InlineData(3, true, true)]
    [InlineData(2, true, false)]
    [InlineData(3, false, false)]
    public void Lightning_Phoenix_rises_after_three_damage(int damage, bool pays, bool back)
    {
        var game = Start(new Do(yes: pays));
        var it = Play(game, "Lightning Phoenix", "{2}{R}");
        Assert.Equal("Flying,Haste", Words(game, it, "Flying", "Haste"));
        var foe = Foe(game);
        Hit(game, foe, P1, damage - 1, combat: false);
        Hit(game, foe, P1, 1);
        Hit(game, foe, P0, 5);
        Gain(game, 9, P1);
        Dies(game, it);
        Pool(game, "{R}");
        End(game);
        Assert.Equal((back ? Zone.Battlefield : Zone.Graveyard, back ? 0 : 1), (In(game, it), Left(game)));
    }

    [Fact]
    public void Lightning_Phoenix_cannot_block()
    {
        var game = Start();
        var (it, foe) = (Put(game, "Lightning Phoenix"), Foe(game));
        Next(game, P1);
        Fight(game, [foe], (it, foe));
        Assert.Equal((18, Zone.Battlefield), (Life(game), In(game, foe)));
    }

    [Fact]
    public void Consuming_Ferocity_burns_its_creature_up_in_three_upkeeps()
    {
        var game = Start(new Do("Wall|Foe"));
        var (wall, foe) = (Foe(game, "Wall", type: "Wall"), Foe(game));
        var aura = Play(game, "Consuming Ferocity", "{1}{R}");
        Assert.Equal((foe, "3/2"), (game.State.Object(aura).AttachedTo, PT(game, foe)));
        game.Emit(new CountersChanged(foe, "regeneration-shield", 1));
        Upkeep(game, P1);
        Assert.Equal("3/2", PT(game, foe));
        Upkeep(game);
        Upkeep(game);
        Assert.Equal(("5/2", 2, 20), (PT(game, foe), Counters(game, foe, "+1/+0"), Life(game, P1)));
        Upkeep(game);
        Assert.Equal(("Graveyard,Graveyard,Battlefield", "20:14"), (Zones(game, foe, aura, wall), Lives(game)));
    }

    [Theory]
    [InlineData("{2}{U}", true, "1/2", 1)]
    [InlineData("{2}{U}", false, "2/3", 0)]
    [InlineData("{U}", true, "0/1", 0)]
    public void Ingenious_Prodigy_turns_its_counters_into_cards(string mana, bool yes, string looks, int drawn)
    {
        var game = Start(new Do(yes: yes));
        var it = Spend(game, Named("Ingenious Prodigy"), mana);
        Assert.Equal(mana == "{U}" ? "0/1" : "2/3", PT(game, it));
        Upkeep(game);
        Assert.Equal((looks, drawn), (PT(game, it), Hand(game)));
    }

    [Theory]
    [InlineData(2, 2)]
    [InlineData(3, 0)]
    public void Ingenious_Prodigy_skulks(int power, int damage)
    {
        var game = Start();
        var it = Put(game, "Ingenious Prodigy");
        Count(game, it, "+1/+1", 2);
        var foe = Foe(game, power: power, toughness: 9);
        Fight(game, [it], (foe, it));
        Assert.Equal((20 - (damage == 0 ? 2 : 0), damage), (Life(game, P1), Damage(game, foe)));
    }

    // ---- Counters that reach a number ----

    [Fact]
    public void The_Emperor_of_Palamecia_becomes_The_Lord_Master_of_Hell_after_three_dear_spells()
    {
        var game = Start();
        var it = Play(game, "The Emperor of Palamecia // The Lord Master of Hell", "{U}{R}");
        Spend(game, Rite(cost: "{3}"), "{3}");
        Spend(game, Creature("Big", cost: "{4}"), "{4}");
        Assert.Equal(0, Counters(game, it));
        Spend(game, Relic(cost: "{4}"), "{4}");
        Spend(game, Rite(cost: "{5}"), "{5}");
        Assert.Equal((2, "4/4", false), (Counters(game, it), PT(game, it), game.State.Object(it).Transformed));
        Spend(game, Rite(cost: "{4}"), "{4}");
        Assert.Equal((true, "6/6", "The Lord Master of Hell"), (game.State.Object(it).Transformed, PT(game, it), game.State.Object(it).Card.Name));
        Bury(game, Relic());
        Bury(game, Named("Forest"));
        Bury(game, Bear);
        Bury(game, Rite(), P1);
        Attack(game, it);
        Assert.Equal("20:16", Lives(game));
    }

    [Fact]
    public void The_Emperor_of_Palamecia_taps_for_noncreature_spells_only()
    {
        var game = Start();
        var it = Play(game, "The Emperor of Palamecia // The Lord Master of Hell", "{U}{R}");
        foreach (var color in new[] { "{U}", "{R}", "{G}" })
            Assert.Equal((color != "{G}", false), (Ways(game, Hold(game, Rite(cost: color)), "").Count > 0, Ways(game, Hold(game, Creature("Small", cost: color)), "").Count > 0));
    }

    [Fact]
    public void Edgar_Charmed_Groom_returns_as_his_coffin_and_out_of_it_again()
    {
        var game = Start();
        var it = Play(game, "Edgar, Charmed Groom // Edgar Markov's Coffin", "{2}{W}{B}");
        var (fang, bear, foe) = (Mine(game, type: "Vampire"), Mine(game), Foe(game, type: "Vampire"));
        Assert.Equal("4/4 3/3 2/2 2/2", $"{PT(game, it)} {PT(game, fang)} {PT(game, bear)} {PT(game, foe)}");
        Dies(game, it);
        Assert.Equal((Zone.Battlefield, "Edgar Markov's Coffin", "2/2"), (In(game, it), game.State.Object(it).Card.Name, PT(game, fang)));
        Assert.DoesNotContain("Creature", Now(game, it).Types);
        Upkeep(game, P1);
        Upkeep(game);
        Upkeep(game);
        Assert.Equal((2, 2, true), (Counters(game, it, "bloodline"), Tokens(game).Count, game.State.Object(it).Transformed));
        Assert.Equal(("1/1 White Black Creature Vampire", true), (Looks(game, Tokens(game)[0].Id), Has(game, Tokens(game)[0].Id, "Lifelink")));
        Upkeep(game);
        Assert.Equal((0, "4/4", "2/2"), (Counters(game, it, "bloodline"), PT(game, it), PT(game, Tokens(game)[2].Id)));
    }

    [Fact]
    public void Grasping_Shadows_becomes_a_lair_after_three_lone_attacks()
    {
        var game = Start();
        var it = Play(game, "Grasping Shadows // Shadows' Lair", "{3}{B}");
        var (mine, mate, foe) = (Mine(game), Mine(game, "Mate"), Foe(game));
        Attack(game, mine, mate);
        Assert.Equal(("", 0), (Words(game, mine, "Deathtouch", "Lifelink"), Counters(game, it, "dread")));
        game.Emit(new CombatEnded());
        for (var i = 1; i <= 3; i++)
        {
            Assert.False(game.State.Object(it).Transformed);
            Next(game, P1);
            Attack(game, foe);
            game.Emit(new CombatEnded());
            Next(game, P0);
            Attack(game, mine);
            Assert.Equal(("Deathtouch,Lifelink", "", i), (Words(game, mine, "Deathtouch", "Lifelink"), Words(game, mate, "Deathtouch", "Lifelink"), Counters(game, it, "dread")));
            game.Emit(new CombatEnded());
        }
        Assert.Equal(("Shadows' Lair", "B"), (game.State.Object(it).Card.Name, TapsFor(game, it)));
        game.Emit(new Untapped(it));
        Pay(game, it, "{B}{T}", "draw");
        Assert.Equal((2, 1, 19), (Counters(game, it, "dread"), Hand(game), Life(game)));
        Count(game, it, "dread", -2);
        game.Emit(new Untapped(it));
        Assert.False(Offered(game, it, "{B}", "draw"));
    }

    [Theory]
    [InlineData("{4}", 4, false)]
    [InlineData("{6}", 6, false)]
    [InlineData("{7}", 0, true)]
    [InlineData("{9}", 0, true)]
    public void Smoldering_Egg_hatches_at_seven_mana(string cost, int embers, bool hatched)
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Smoldering Egg // Ashmouth Dragon", "{1}{R}");
        Assert.True(Has(game, it, "Defender"));
        Spend(game, Relic(cost: "{8}"), "{8}");
        Spend(game, Rite(cost: cost), cost);
        Assert.Equal((embers, hatched, hatched ? "4/4" : "0/4", hatched), (Counters(game, it, "ember"), game.State.Object(it).Transformed, PT(game, it), Has(game, it, "Flying")));
        Assert.Equal(20, Life(game, P1));
        Spend(game, Relic(), "{1}");
        Spend(game, Rite(), "{1}");
        Assert.Equal(hatched ? 18 : 20, Life(game, P1));
    }

    [Fact]
    public void Smoldering_Egg_hatches_bit_by_bit()
    {
        var game = Start();
        var it = Put(game, "Smoldering Egg // Ashmouth Dragon");
        Spend(game, Rite(cost: "{3}"), "{3}");
        Spend(game, Rite(cost: "{3}"), "{3}");
        Assert.Equal(6, Counters(game, it, "ember"));
        Spend(game, Rite(), "{1}");
        Assert.True(game.State.Object(it).Transformed);
    }

    [Theory]
    [InlineData(4, true)]
    [InlineData(3, false)]
    public void Azors_Elocutors_win_with_five_counters(int there, bool won)
    {
        var game = Start();
        var it = Play(game, "Azor's Elocutors", "{3}{W}{U}");
        Count(game, it, "filibuster", 5);
        Assert.False(game.State.Over);
        Count(game, it, "filibuster", there - 5);
        Upkeep(game, P1);
        Assert.Equal(there, Counters(game, it, "filibuster"));
        Upkeep(game);
        Assert.Equal((won, won ? P0 : (PlayerId?)null), (game.State.Over, game.State.Winner));
    }

    [Fact]
    public void Azors_Elocutors_are_interrupted_once_for_each_source_of_damage()
    {
        var game = Start();
        var it = Put(game, "Azor's Elocutors");
        Count(game, it, "filibuster", 4);
        var (foe, other) = (Foe(game), Foe(game, "Other", 3));
        Hit(game, foe, P1, 2);
        Hit(game, foe, it, 1);
        Assert.Equal(4, Counters(game, it, "filibuster"));
        Hit(game, foe, P0, 3, combat: false);
        Assert.Equal(3, Counters(game, it, "filibuster"));
        Next(game, P1);
        Fight(game, [foe, other]);
        Assert.Equal((1, 12), (Counters(game, it, "filibuster"), Life(game)));
    }

    [Theory]
    [InlineData(9, true, 0)]
    [InlineData(8, false, 9)]
    public void Strixhaven_Stadium_counts_points_to_ten(int there, bool won, int after)
    {
        var game = Start();
        var it = Play(game, "Strixhaven Stadium", "{3}");
        Count(game, it, "point", there);
        var (mine, foe) = (Mine(game), Foe(game));
        Hit(game, mine, P1, 2, combat: false);
        Hit(game, foe, P0, 1, combat: false);
        Assert.Equal(there, Counters(game, it, "point"));
        Hit(game, mine, P1, 2);
        Assert.Equal((after, won), (Counters(game, it, "point"), game.State.Player(P1).Lost));
        if (won) return;
        Hit(game, foe, P0, 1);
        Assert.Equal(8, Counters(game, it, "point"));
        Count(game, it, "point", 2);
        Assert.False(game.State.Over);
    }

    [Fact]
    public void Strixhaven_Stadium_scores_as_it_makes_mana()
    {
        var game = Start();
        var it = Put(game, "Strixhaven Stadium");
        var spell = Hold(game, Rite());
        Assert.NotEmpty(Ways(game, spell, ""));
        Spend(game, spell, "");
        Assert.Equal((Zone.Graveyard, true, 1), (In(game, spell), Tapped(game, it), Counters(game, it, "point")));
    }

    [Theory]
    [InlineData(3, 1)]
    [InlineData(2, 0)]
    public void Waterbender_Ascension_draws_from_the_fourth_hit(int there, int drawn)
    {
        var game = Start();
        var it = Play(game, "Waterbender Ascension", "{1}{U}");
        Count(game, it, "quest", there);
        var mine = Mine(game);
        Hit(game, mine, P1, 1, combat: false);
        Hit(game, Foe(game), P0, 1);
        Assert.Equal(there, Counters(game, it, "quest"));
        Hit(game, mine, P1, 1);
        Assert.Equal((there + 1, drawn), (Counters(game, it, "quest"), Hand(game)));
    }

    [Theory]
    [InlineData("{4}", false)]
    [InlineData("{2}", true)]
    public void Waterbender_Ascension_opens_the_way_with_help(string mana, bool helped)
    {
        var game = Start(new Do("Mine"));
        var it = Put(game, "Waterbender Ascension");
        var (relic, helper) = (Put(game, Relic(), P0), Mine(game, "Helper"));
        foreach (var id in new[] { relic, helper }) if (!helped) game.Emit(new Tapped(id));
        var (mine, foe) = (Mine(game), Foe(game));
        game.Emit(new Tapped(mine));
        Assert.False(Offered(game, it, helped ? "{1}" : "{3}"));
        Assert.True(Offered(game, it, mana));
        game.Take(Abilities(game, it).Single(), P0);
        Settle(game);
        Assert.Equal((true, true, 0), (Tapped(game, relic), Tapped(game, helper), Left(game)));
        game.Emit(new Untapped(mine));
        Fight(game, [mine], (foe, mine));
        Assert.Equal(18, Life(game, P1));
    }

    [Fact]
    public void Support_Mission_gives_two_counters_from_the_fifth_creature_on()
    {
        var game = Start();
        var it = Play(game, "Support Mission", "{2}{G}");
        Theirs(game, Creature("Theirs"));
        for (var i = 1; i <= 6; i++)
            Assert.Equal((i < 5 ? 1 : 2, i), (Counters(game, Cast(game, Bear)), Counters(game, it, "quest")));
    }

    [Theory]
    [InlineData(2, true, 1)]
    [InlineData(1, true, 0)]
    [InlineData(2, false, 0)]
    public void Bloodchief_Ascension_counts_the_turns_an_opponent_bled(int lost, bool yes, int counters)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Bloodchief Ascension", "{B}");
        Gain(game, -1, P1);
        Gain(game, 1 - lost, P1);
        Gain(game, 9, P1);
        Gain(game, -3);
        End(game);
        Assert.Equal(counters, Counters(game, it, "quest"));
        Next(game, P1);
        Gain(game, -lost, P1);
        End(game, P1);
        Assert.Equal(2 * counters, Counters(game, it, "quest"));
    }

    [Theory]
    [InlineData(3, true, 2)]
    [InlineData(2, true, 0)]
    [InlineData(3, false, 0)]
    public void Bloodchief_Ascension_drains_for_each_card_of_theirs_that_is_buried(int quests, bool yes, int drained)
    {
        var game = Start(new Do(yes: yes));
        var it = Put(game, "Bloodchief Ascension");
        Count(game, it, "quest", quests);
        Dies(game, Mine(game));
        Dies(game, Put(game, Token(Bear), P1));
        Assert.Equal("20:20", Lives(game));
        Dies(game, Foe(game));
        game.Discard(P1, Hold(game, Bear, P1));
        Settle(game);
        game.MoveToZone(game.P1().Library[0], Zone.Graveyard);
        Settle(game);
        Assert.Equal($"{20 + 3 * drained}:{20 - 3 * drained}", Lives(game));
    }

    [Theory]
    [InlineData(3, 0, false)]
    [InlineData(5, 0, false)]
    [InlineData(2, 2, true)]
    public void Prize_Pig_is_untapped_by_three_ribbons(int gained, int ribbons, bool tapped)
    {
        var game = Start();
        var it = Play(game, "Prize Pig", "{1}{G}");
        Assert.Equal("BGRUW", TapsFor(game, it));
        game.Emit(new Tapped(it));
        Gain(game, 4, P1);
        Gain(game, gained);
        Assert.Equal((ribbons, tapped), (Counters(game, it, "ribbon"), Tapped(game, it)));
        if (!tapped) return;
        Gain(game, 1);
        Assert.Equal((0, false), (Counters(game, it, "ribbon"), Tapped(game, it)));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(1)]
    [InlineData(0)]
    public void Dawn_of_a_New_Age_hopes_as_long_as_there_were_creatures(int creatures)
    {
        var game = Start();
        Times(creatures, () => Mine(game));
        Foe(game);
        var it = Play(game, "Dawn of a New Age", "{1}{W}");
        Mine(game);
        Assert.Equal(creatures, Counters(game, it, "hope"));
        End(game, P1);
        for (var left = creatures - 1; left > 0; left--)
        {
            End(game);
            Assert.Equal((left, Zone.Battlefield, creatures - left, 20), (Counters(game, it, "hope"), In(game, it), Hand(game), Life(game)));
        }
        End(game);
        Assert.Equal((Zone.Graveyard, creatures, 24), (In(game, it), Hand(game), Life(game)));
    }

    [Fact]
    public void Thing_in_the_Ice_thaws_after_four_spells_and_washes_all_but_horrors_away()
    {
        var game = Start();
        var it = Play(game, "Thing in the Ice // Awoken Horror", "{1}{U}");
        Assert.Equal((4, true, "0/4"), (Counters(game, it, "ice"), Has(game, it, "Defender"), PT(game, it)));
        var (mine, foe, horror, relic) = (Mine(game), Foe(game), Foe(game, "Horror", type: "Horror"), Put(game, Relic(), P1));
        Cast(game, Relic());
        for (var left = 3; left > 0; left--)
        {
            Cast(game, Rite());
            Assert.Equal((left, false), (Counters(game, it, "ice"), game.State.Object(it).Transformed));
        }
        Casting(game, Rite("Last"));
        ResolveTop(game);
        Assert.Equal((true, 1 + 1), (game.State.Object(it).Transformed, game.State.Stack.Count));
        ResolveTop(game);
        Assert.Equal(("Hand,Hand,Battlefield,Battlefield,Battlefield", "7/8"), (Zones(game, mine, foe, horror, relic, it), PT(game, it)));
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(1, true)]
    public void Archfiend_of_the_Dross_runs_out_of_oil(int oil, bool lost)
    {
        var game = Start();
        var it = Play(game, "Archfiend of the Dross", "{2}{B}{B}");
        Assert.Equal((4, true), (Counters(game, it, "oil"), Has(game, it, "Flying")));
        Count(game, it, "oil", -4);
        Assert.False(game.State.Over);
        Count(game, it, "oil", oil);
        Dies(game, Mine(game));
        Assert.Equal("20:20", Lives(game));
        Dies(game, Foe(game));
        Assert.Equal("20:18", Lives(game));
        Upkeep(game, P1);
        Assert.Equal(oil, Counters(game, it, "oil"));
        Upkeep(game);
        Assert.Equal((lost, oil - 1), (game.P0().Lost, Counters(game, it, "oil")));
    }

    [Fact]
    public void Tourachs_Gate_stands_as_long_as_thralls_are_fed_to_it()
    {
        var game = Start(new Do("Plains|Swamp"));
        var land = Put(game, "Swamp");
        Put(game, "Plains", P1);
        game.Emit(new Tapped(land));
        var it = Play(game, "Tourach's Gate", "{1}{B}{B}");
        Assert.Equal(land, game.State.Object(it).AttachedTo);
        Mine(game);
        Assert.False(Offered(game, it, text: "thrull"));
        var thrull = Mine(game, "Thrull", type: "Thrull");
        Pay(game, it, text: "thrull");
        Assert.Equal((3, Zone.Graveyard), (Counters(game, it, "time"), In(game, thrull)));
        Upkeep(game, P1);
        Upkeep(game);
        Upkeep(game);
        Assert.Equal((1, Zone.Battlefield), (Counters(game, it, "time"), In(game, it)));
        Upkeep(game);
        Assert.Equal((Zone.Graveyard, Zone.Battlefield), (In(game, it), In(game, land)));
    }

    [Fact]
    public void Tourachs_Gate_strengthens_attackers_for_its_untapped_land()
    {
        var game = Start(new Do("Swamp"));
        var land = Put(game, "Swamp");
        var it = Cast(game, "Tourach's Gate");
        game.Emit(new Tapped(land));
        var (mine, home) = (Mine(game, toughness: 3), Mine(game, "Home"));
        Attack(game, mine);
        Assert.False(Offered(game, it, text: "attacking"));
        game.Emit(new Untapped(land));
        Pay(game, it, text: "attacking");
        Assert.Equal(("4/2", "2/2", true), (PT(game, mine), PT(game, home), Tapped(game, land)));
        Next(game, P1);
        Assert.Equal("2/3", PT(game, mine));
    }

    [Fact]
    public void Ventifact_Bottle_keeps_mana_for_the_next_main_phase()
    {
        var game = Start(new Do(number: 3));
        var it = Play(game, "Ventifact Bottle", "{3}");
        Begin(game, Step.Upkeep);
        Assert.False(Offered(game, it, "{4}"));
        Begin(game, Step.Main2);
        Assert.False(Offered(game, it, ""));
        Assert.True(Offered(game, it, "{4}"));
        game.Take(Abilities(game, it).Single(), P0);
        Settle(game);
        Assert.Equal((3, 0, true), (Counters(game, it, "charge"), Left(game), Tapped(game, it)));
        Next(game, P1);
        Assert.Equal((3, 0), (Counters(game, it, "charge"), Left(game)));
        Next(game, P0, Step.Upkeep);
        game.Emit(new Untapped(it));
        Begin(game, Step.Main1);
        Assert.Equal((0, 3, true), (Counters(game, it, "charge"), Left(game), Tapped(game, it)));
        Next(game, P0, Step.Upkeep);
        game.Emit(new Untapped(it));
        Begin(game, Step.Main1);
        Assert.False(Tapped(game, it));
    }

    // ---- "If you're the monarch", "if you have the city's blessing" ----

    [Theory]
    [InlineData(true, "Goblin,Goblin,Saproling,Saproling")]
    [InlineData(false, "Goblin,Saproling")]
    public void Chief_Magistrate_doubles_the_tokens_of_a_monarch(bool monarch, string tokens)
    {
        var game = Start();
        Put(game, Token(Creature("Saproling")), P0);
        Put(game, Token(Creature("Theirs")), P1);
        Put(game, Token(Relic()), P1);
        Play(game, "Chief Magistrate of Mercadia", "{4}{R}{W}");
        Assert.Equal(P0, game.State.Monarch);
        if (!monarch) Crown(game, P1);
        Upkeep(game, P1);
        Upkeep(game);
        Assert.Equal((tokens, 2), (Kinds(game), Tokens(game, P1).Count));
        Assert.All(Tokens(game).Where(x => x.Card.Name == "Goblin"), x => Assert.Equal(("2/1 Red Creature Goblin", true), (Looks(game, x.Id), Has(game, x.Id, "Haste"))));
    }

    [Theory]
    [InlineData(true, "4/4 White Creature Angel")]
    [InlineData(false, "1/1 White Creature Spirit")]
    public void Court_of_Grace_sends_a_monarch_an_angel(bool monarch, string looks)
    {
        var game = Start();
        Play(game, "Court of Grace", "{2}{W}{W}");
        Assert.Equal(P0, game.State.Monarch);
        if (!monarch) Crown(game, P1);
        Upkeep(game);
        var token = Assert.Single(Tokens(game)).Id;
        Assert.Equal((looks, true), (Looks(game, token), Has(game, token, "Flying")));
    }

    [Theory]
    [InlineData(true, 13)]
    [InlineData(false, 18)]
    public void Court_of_Ire_burns_more_for_a_monarch(bool monarch, int life)
    {
        var game = Start(new Do("P1"));
        Play(game, "Court of Ire", "{3}{R}{R}");
        Assert.Equal(P0, game.State.Monarch);
        if (!monarch) Crown(game, P1);
        Upkeep(game, P1);
        Upkeep(game);
        Assert.Equal(life, Life(game, P1));
    }

    [Theory]
    [InlineData(9, "1:0")]
    [InlineData(8, "1:1")]
    public void Kumenas_Awakening_draws_for_you_alone_with_ten_permanents(int others, string hands)
    {
        var game = Start();
        Times(others, () => Lands(game, "Forest"));
        Play(game, "Kumena's Awakening", "{2}{U}{U}");
        Upkeep(game, P1);
        Upkeep(game);
        Assert.Equal(hands, Hands(game));
    }

    [Theory]
    [InlineData(true, "Big|Land", "Battlefield,Hand")]
    [InlineData(true, "Land|Big", "Hand,Battlefield")]
    [InlineData(false, "Big|Land", "Hand,Battlefield")]
    public void Court_of_Bounty_lets_a_monarch_put_down_creatures(bool monarch, string wants, string zones)
    {
        var game = Start(new Do(wants.Replace("Land", "Island")));
        Play(game, "Court of Bounty", "{2}{G}{G}");
        Assert.Equal(P0, game.State.Monarch);
        if (!monarch) Crown(game, P1);
        var (big, land, relic) = (Hold(game, Creature("Big")), Hold(game, Named("Island")), Hold(game, Relic()));
        Upkeep(game);
        Assert.Equal((zones, Zone.Hand), (Zones(game, big, land), In(game, relic)));
        Begin(game, Step.Main1);
        Assert.True(CanCast(game, Hold(game, Named("Island"))));
    }

    [Theory]
    [InlineData(true, 18)]
    [InlineData(false, 20)]
    public void Court_of_Embereth_strikes_for_each_creature_of_a_monarch(bool monarch, int life)
    {
        var game = Start();
        Play(game, "Court of Embereth", "{2}{R}{R}");
        Assert.Equal(P0, game.State.Monarch);
        if (!monarch) Crown(game, P1);
        Mine(game);
        Foe(game);
        Upkeep(game);
        Assert.Equal(("3/1 Red Creature Knight", $"20:{life}"), (Looks(game, Assert.Single(Tokens(game)).Id), Lives(game)));
    }

    [Theory]
    [InlineData(true, "{2}", true, 18, 0)]
    [InlineData(true, "{2}", false, 20, 2)]
    [InlineData(true, "{1}", true, 20, 1)]
    [InlineData(false, "{2}", true, 18, 2)]
    public void Champions_of_Minas_Tirith_tax_the_attack_on_a_monarch(bool monarch, string mana, bool pays, int life, int left)
    {
        var game = Start(null, new Do(yes: pays));
        Play(game, "Champions of Minas Tirith", "{5}{W}");
        Assert.Equal(P0, game.State.Monarch);
        if (!monarch) Crown(game, P1);
        var foe = Foe(game);
        Times(2, () => Hold(game, Named("Forest"), P1));
        Times(3, () => Hold(game, Named("Forest")));
        Next(game, P1);
        Pool(game, mana, P1);
        Begin(game, Step.BeginCombat, P1);
        Assert.Equal(left, Left(game, P1));
        foreach (var step in new[] { Step.DeclareAttackers, Step.DeclareBlockers, Step.CombatDamage, Step.EndCombat })
            Combat(game, step, [foe]);
        Assert.Equal(life, Life(game));
        Next(game, P1);
        Pool(game, "{9}", P1);
        game.Emit(new Untapped(foe));
        Fight(game, [foe]);
        Assert.Equal(pays ? life - 2 : 20, Life(game));
    }

    [Fact]
    public void Kang_Prime_suspends_what_he_digs_up()
    {
        var game = Start();
        var dug = Deck(game, Named("Island"), Creature("Big", 5, 5, cost: "{9}"), Named("Island"));
        var it = Play(game, "Kang Prime", "{3}{U}{B}");
        Assert.True(Has(game, it, "Flying"));
        Assert.Equal(("Exile,Exile,Library", 2), (Zones(game, dug), Counters(game, dug[1], "time")));
        Upkeep(game, P1);
        Upkeep(game);
        Assert.Equal((1, Zone.Exile), (Counters(game, dug[1], "time"), In(game, dug[1])));
        Upkeep(game);
        Assert.Equal((Zone.Battlefield, true), (In(game, dug[1]), Has(game, dug[1], "Haste")));
        Assert.Equal(Zone.Exile, In(game, dug[0]));
        var next = Deck(game, Rite("Late", "{5}"))[0];
        Attack(game, it);
        Assert.Equal((Zone.Exile, 2), (In(game, next), Counters(game, next, "time")));
    }

    [Theory]
    [InlineData(true, "4/4")]
    [InlineData(false, "3/3")]
    public void Porcelain_Zealot_strengthens_what_is_toxic_more(bool toxic, string looks)
    {
        var game = Start(new Do("Foe|Mine"));
        Play(game, "Porcelain Zealot", "{3}{W}");
        Foe(game);
        var mine = Put(game, Creature("Mine") with { Keywords = toxic ? ["Toxic"] : [] }, P0);
        Begin(game, Step.BeginCombat);
        Assert.Equal(looks, PT(game, mine));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    // ---- From the graveyard ----

    [Theory]
    [InlineData(1, true, true)]
    [InlineData(1, false, false)]
    [InlineData(0, true, false)]
    public void Gigapede_returns_for_a_card(int held, bool yes, bool back)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Gigapede", "{3}{G}{G}");
        Assert.True(Has(game, it, "Shroud"));
        Times(held, () => Hold(game, Bear));
        Upkeep(game);
        Assert.Equal(held, Hand(game));
        Dies(game, it);
        Upkeep(game, P1);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Upkeep(game);
        Assert.Equal((back ? Zone.Hand : Zone.Graveyard, held, 1), (In(game, it), Hand(game), game.P0().Graveyard.Count));
    }

    [Theory]
    [InlineData(true, Zone.Hand, 19)]
    [InlineData(false, Zone.Graveyard, 20)]
    public void Master_of_Death_surveils_and_returns_for_a_life(bool yes, Zone zone, int life)
    {
        var game = Start(new Do("Seen", yes: yes));
        var deck = Deck(game, Creature("Kept"), Creature("Seen"));
        var it = Play(game, "Master of Death", "{1}{U}{B}");
        Assert.Equal(("Library,Graveyard", "Kept"), (Zones(game, deck), OnTop(game)));
        Upkeep(game);
        Assert.Equal(20, Life(game));
        Dies(game, it);
        Upkeep(game);
        Assert.Equal((zone, life), (In(game, it), Life(game)));
    }

    [Theory]
    [InlineData("{2}{G}", true, true)]
    [InlineData("{2}{G}", false, false)]
    [InlineData("{2}{R}", true, false)]
    public void Genesis_returns_the_dead_from_its_grave(string mana, bool yes, bool back)
    {
        var game = Start(new Do("Dead", yes: yes));
        var it = Play(game, "Genesis", "{4}{G}");
        var dead = Mine(game, "Dead", zone: Zone.Graveyard);
        Pool(game, mana);
        Upkeep(game);
        Assert.Equal((Zone.Graveyard, 3), (In(game, dead), Left(game)));
        Dies(game, it);
        Pool(game, mana);
        Upkeep(game);
        Assert.Equal((back ? Zone.Hand : Zone.Graveyard, back ? 0 : 3, Zone.Graveyard), (In(game, dead), Left(game), In(game, it)));
    }

    [Fact]
    public void Pyrewild_Shaman_rushes_and_returns_once_for_a_combat()
    {
        var game = Start(new Do("Home|Mine"));
        var card = Hold(game, Named("Pyrewild Shaman"));
        var (mine, mate, home) = (Mine(game), Mine(game, "Mate"), Mine(game, "Home"));
        Assert.False(Offered(game, card, "{1}{R}"));
        Attack(game, mine, mate);
        Pay(game, card, "{1}{R}");
        Assert.Equal((Zone.Graveyard, "5/3", "2/2"), (In(game, card), PT(game, mine), PT(game, home)));
        Pool(game, "{6}");
        Clash(game);
        Assert.Equal((Zone.Hand, 3, 13), (In(game, card), Left(game), Life(game, P1)));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Theory]
    [InlineData("hand")]
    [InlineData("declined")]
    [InlineData("theirs")]
    [InlineData("noncombat")]
    public void Pyrewild_Shaman_stays_otherwise(string how)
    {
        var game = Start(new Do(yes: how != "declined"));
        var it = how == "hand" ? Play(game, "Pyrewild Shaman", "{2}{R}") : Put(game, "Pyrewild Shaman", P0, Zone.Graveyard);
        Pool(game, "{3}");
        Hit(game, how == "theirs" ? Foe(game) : Mine(game), how == "theirs" ? P0 : P1, 1, combat: how != "noncombat");
        Assert.Equal((how == "hand" ? Zone.Battlefield : Zone.Graveyard, 3), (In(game, it), Left(game)));
    }

    [Theory]
    [InlineData(2, true)]
    [InlineData(1, false)]
    public void Ghastly_Remains_are_amplified_and_bought_back(int zombies, bool pays)
    {
        var game = Start(new Do(yes: pays));
        Times(zombies, () => Hold(game, Creature("Zed", type: "Zombie")));
        Hold(game, Bear);
        var it = Play(game, "Ghastly Remains", "{B}{B}{B}");
        Assert.Equal((zombies, $"{zombies}/{zombies}"), (Counters(game, it), PT(game, it)));
        Pool(game, "{B}{B}{B}");
        Upkeep(game);
        Assert.Equal(3, Left(game));
        Dies(game, it);
        Upkeep(game);
        Assert.Equal((pays ? Zone.Hand : Zone.Graveyard, pays ? 0 : 3), (In(game, it), Left(game)));
    }

    [Theory]
    [InlineData("{2}{R}{R}{R}", true, 12, 0)]
    [InlineData("{2}{R}{R}{R}", false, 15, 5)]
    [InlineData("{3}{R}{R}", true, 15, 5)]
    public void Thunderblade_Charge_strikes_again_after_a_hit(string mana, bool pays, int life, int left)
    {
        var game = Start(new Do("P1", yes: pays));
        var it = Play(game, "Thunderblade Charge", "{1}{R}{R}");
        Assert.Equal((17, Zone.Graveyard), (Life(game, P1), In(game, it)));
        var mine = Mine(game);
        Attack(game, mine);
        Pool(game, mana);
        Clash(game);
        Assert.Equal((life, left, Zone.Graveyard), (Life(game, P1), Left(game), In(game, it)));
    }

    // ---- The top card of the library ----

    [Theory]
    [InlineData("Island", true, Zone.Battlefield)]
    [InlineData("Island", false, Zone.Library)]
    [InlineData("Sol Ring", true, Zone.Library)]
    public void Explorers_Scope_finds_land_as_its_bearer_attacks(string card, bool yes, Zone zone)
    {
        var game = Start(new Do("Mine", yes: yes));
        var it = Play(game, "Explorer's Scope", "{1}");
        var (mine, mate) = (Mine(game), Mine(game, "Mate"));
        OnlyAsASorcery(game, it, "{1}", "equip");
        Pay(game, it, "{1}", "equip");
        var top = Top(game, card);
        Attack(game, mate);
        Assert.Equal(Zone.Library, In(game, top));
        Attack(game, mine);
        Assert.Equal((zone, zone == Zone.Battlefield, 0), (In(game, top), Tapped(game, top), Hand(game)));
    }

    [Theory]
    [InlineData("Island", true, Zone.Battlefield)]
    [InlineData("Island", false, Zone.Library)]
    [InlineData("Sol Ring", true, Zone.Library)]
    public void Into_the_Wilds_finds_land_each_upkeep(string card, bool yes, Zone zone)
    {
        var game = Start(new Do(yes: yes));
        Play(game, "Into the Wilds", "{3}{G}");
        var top = Top(game, card);
        Upkeep(game, P1);
        Assert.Equal(Zone.Library, In(game, top));
        Upkeep(game);
        Assert.Equal((zone, false, card), (In(game, top), Tapped(game, top), zone == Zone.Library ? OnTop(game) : card));
        Begin(game, Step.Main1);
        Assert.True(CanCast(game, Hold(game, Named("Island"))));
    }

    [Theory]
    [InlineData("Lightning Bolt", true, 20 - 1 - 3, Zone.Graveyard)]
    [InlineData("Lightning Bolt", false, 20 - 1, Zone.Exile)]
    [InlineData("Ornithopter", true, 20, Zone.Exile)]
    [InlineData("Divination", true, 20 - 3, Zone.Graveyard)]
    [InlineData("Genesis", true, 20 - 5, Zone.Exile)]
    public void Hidetsugu_and_Kairi_sort_three_cards_and_leave_one_behind(string last, bool yes, int life, Zone zone)
    {
        var game = Start(new Do("A|B|P1", yes: yes));
        Deck(game, Creature("A"), Creature("B"), Creature("C"));
        var it = Play(game, "Hidetsugu and Kairi", "{2}{U}{U}{B}");
        Assert.Equal((1, "A,B", true), (Hand(game), string.Join(",", OnTop(game, 2).Split(',').Order()), Has(game, it, "Flying")));
        var top = Top(game, last);
        Dies(game, it);
        Assert.Equal((zone, life, 20, last == "Divination" ? 3 : 1), (In(game, top), Life(game, P1), Life(game), Hand(game)));
    }

    [Theory]
    [InlineData("Lightning Bolt", true, 17, Zone.Graveyard)]
    [InlineData("Lightning Bolt", false, 20, Zone.Library)]
    [InlineData("Ornithopter", true, 20, Zone.Library)]
    [InlineData("Sol Ring", true, 20, Zone.Library)]
    public void Galvanoth_casts_a_spell_off_the_top(string card, bool yes, int life, Zone zone)
    {
        var game = Start(new Do("P1", yes: yes));
        Play(game, "Galvanoth", "{3}{R}{R}");
        var top = Top(game, card);
        Upkeep(game, P1);
        Assert.Equal(Zone.Library, In(game, top));
        Upkeep(game);
        Assert.Equal((zone, life), (In(game, top), Life(game, P1)));
    }

    [Theory]
    [InlineData("creature", null, "Hand")]
    [InlineData("planeswalker", null, "Hand")]
    [InlineData("land", null, "Bottom")]
    [InlineData("creature", "reveal", "Bottom")]
    [InlineData("creature", "", "Top")]
    [InlineData("land", "", "Top")]
    public void Cabaretti_Ascendancy_takes_creatures_and_buries_the_rest(string what, string no, string where)
    {
        var game = Start(new Do(no: no));
        Play(game, "Cabaretti Ascendancy", "{R}{G}{W}");
        var top = Top(game, what switch { "creature" => Creature("Seen"), "land" => Named("Island"), _ => Thing("Seen", "{3}", "Planeswalker") });
        Upkeep(game);
        var library = game.P0().Library;
        Assert.Equal(where, In(game, top) == Zone.Hand ? "Hand" : library[0] == top ? "Top" : library[^1] == top ? "Bottom" : "?");
        Assert.Equal(where == "Hand", game.State.Object(top).IsKnownTo(P1));
    }

    [Theory]
    [InlineData("Island", null, Zone.Hand)]
    [InlineData("Lightning Bolt", null, Zone.Graveyard)]
    [InlineData("Island", "reveal", Zone.Graveyard)]
    [InlineData("Island", "", Zone.Library)]
    public void Sarinth_Steelseeker_looks_for_land_as_artifacts_come(string card, string no, Zone zone)
    {
        var game = Start(new Do(no: no));
        Play(game, "Sarinth Steelseeker", "{1}{G}");
        var top = Top(game, card);
        Theirs(game, Relic());
        Cast(game, Bear);
        Assert.Equal(Zone.Library, In(game, top));
        Cast(game, Relic());
        Assert.Equal(zone, In(game, top));
    }

    [Theory]
    [InlineData(true, true, 1)]
    [InlineData(false, true, 0)]
    [InlineData(true, false, 0)]
    public void Quest_for_Ulas_Temple_counts_the_creatures_on_top(bool creature, bool yes, int counters)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Quest for Ula's Temple", "{U}");
        var top = Top(game, creature ? Bear : Rite());
        Upkeep(game);
        Assert.Equal((counters, Zone.Library), (Counters(game, it, "quest"), In(game, top)));
    }

    [Theory]
    [InlineData(3, "Octopus", 0, true)]
    [InlineData(3, "Serpent", 1, true)]
    [InlineData(4, "Kraken", 0, true)]
    [InlineData(3, "Leviathan", 0, true)]
    [InlineData(3, "Merfolk", 0, false)]
    [InlineData(2, "Octopus", 0, false)]
    public void Quest_for_Ulas_Temple_brings_up_a_monster(int counters, string type, int turn, bool comes)
    {
        var game = Start();
        var it = Put(game, "Quest for Ula's Temple");
        Count(game, it, "quest", counters);
        var monster = Hold(game, Creature("Deep", 9, 9, type));
        End(game, new PlayerId(turn));
        Assert.Equal((comes ? Zone.Battlefield : Zone.Hand, counters), (In(game, monster), Counters(game, it, "quest")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Killer_Instinct_calls_a_creature_for_a_turn(bool creature)
    {
        var game = Start();
        var it = Play(game, "Killer Instinct", "{4}{R}{G}");
        var top = Top(game, creature ? Creature("Wild", 5, 5) : Named("Island"));
        Upkeep(game);
        Assert.Equal(creature ? Zone.Battlefield : Zone.Library, In(game, top));
        if (!creature)
        {
            Assert.True(game.State.Object(top).IsKnownTo(P1));
            return;
        }
        Assert.True(Has(game, top, "Haste"));
        End(game);
        Assert.Equal((Zone.Graveyard, Zone.Battlefield), (In(game, top), In(game, it)));
    }

    [Theory]
    [InlineData("Goblin", null, Zone.Hand)]
    [InlineData("Goblin", "reveal", Zone.Graveyard)]
    [InlineData("Elf", null, Zone.Graveyard)]
    [InlineData("Elf", "", Zone.Library)]
    public void Gathering_Stone_gathers_the_chosen_type(string type, string no, Zone zone)
    {
        var game = Start(new Do(says: "Goblin", no: no));
        var first = Top(game, Creature("First", type: type));
        var it = Play(game, "Gathering Stone", "{4}");
        Assert.Equal(zone, In(game, first));
        var second = Top(game, Creature("Second", type: type));
        Upkeep(game, P1);
        Assert.Equal(Zone.Library, In(game, second));
        Upkeep(game);
        Assert.Equal(zone, In(game, second));
        Begin(game, Step.Main1);
        var cheap = Hold(game, Creature("Cheap", type: type, cost: "{2}{R}"));
        Assert.Equal((type == "Goblin", true), (Ways(game, cheap, "{1}{R}").Count > 0, Ways(game, cheap, "{2}{R}").Count > 0));
        Assert.Empty(Ways(game, cheap, "{2}"));
    }

    [Theory]
    [InlineData("Goblin", true, Zone.Hand)]
    [InlineData("Goblin", false, Zone.Library)]
    [InlineData("Elf", true, Zone.Library)]
    public void Heralds_Horn_calls_the_chosen_type(string type, bool yes, Zone zone)
    {
        var game = Start(new Do(says: "Goblin", yes: yes));
        var top = Top(game, Creature("First", type: type));
        Play(game, "Herald's Horn", "{3}");
        Assert.Equal(Zone.Library, In(game, top));
        Upkeep(game);
        Assert.Equal((zone, zone == Zone.Hand), (In(game, top), game.State.Object(top).IsKnownTo(P1)));
        Begin(game, Step.Main1);
        var cheap = Hold(game, Creature("Cheap", type: type, cost: "{2}{R}"));
        Assert.Equal(type == "Goblin", Ways(game, cheap, "{1}{R}").Count > 0);
        Assert.Empty(Ways(game, Hold(game, Relic(cost: "{2}") with { Subtypes = ["Goblin"] }), "{1}"));
        Assert.Empty(Ways(game, Hold(game, Creature("Theirs", type: "Goblin", cost: "{2}"), P1), "{1}", P1));
    }

    // ---- Kinship ----

    /// <summary>Lives, hands, player 1's graveyard, the tokens, and then the card itself, a creature of yours and one of theirs: power, toughness, damage, and flying and vigilance.</summary>
    static string All(Game game, params ObjectId[] ids) => string.Join(" ", [Lives(game), Hands(game), game.P1().Graveyard.Count, .. Tokens(game).Select(x => Looks(game, x.Id)),
        .. ids.Select(x => In(game, x) == Zone.Battlefield ? $"{PT(game, x)}{(Has(game, x, "Flying") ? "f" : "")}{(Has(game, x, "Vigilance") ? "v" : "")}-{Damage(game, x)}" : "gone")]);

    [Theory]
    [InlineData("Wolf-Skull Shaman", "{1}{G}", "Elf", "20:20 1:2 0 2/2 Green Creature Wolf 2/2-0 2/2-0 2/2-0")]
    [InlineData("Wolf-Skull Shaman", "{1}{G}", "Shaman", "20:20 1:2 0 2/2 Green Creature Wolf 2/2-0 2/2-0 2/2-0")]
    [InlineData("Pyroclast Consul", "{3}{R}{R}", "Elemental", "20:20 1:2 1 3/3-2 gone gone")]
    [InlineData("Squeaking Pie Grubfellows", "{3}{B}", "Goblin", "20:20 1:1 1 3/2-0 2/2-0 2/2-0")]
    [InlineData("Wandering Graybeard", "{3}{W}{W}", "Giant", "24:20 1:2 0 4/4-0 2/2-0 2/2-0")]
    [InlineData("Nightshade Schemers", "{4}{B}", "Faerie", "20:18 1:2 0 3/2f-0 2/2-0 2/2-0")]
    [InlineData("Ink Dissolver", "{1}{U}", "Merfolk", "20:20 1:2 3 2/1-0 2/2-0 2/2-0")]
    [InlineData("Waterspout Weavers", "{3}{U}{U}", "Wizard", "20:20 1:2 0 3/3f-0 2/2f-0 2/2-0")]
    [InlineData("Mudbutton Clanger", "{R}", "Warrior", "20:20 1:2 0 2/2-0 2/2-0 2/2-0")]
    [InlineData("Sensation Gorger", "{1}{R}{R}", "Goblin", "20:20 4:4 2 2/2-0 2/2-0 2/2-0")]
    [InlineData("Kithkin Zephyrnaut", "{2}{W}", "Soldier", "20:20 1:2 0 4/4fv-0 2/2-0 2/2-0")]
    public void Kinship_rewards_a_relative_on_top(string name, string mana, string type, string after)
    {
        foreach (var (top, no, kin) in new[] { (type, null, true), (type, "reveal", false), (type, "", false), ("Yeti", null, false), ("", null, false) })
        {
            var game = Start(new Do(no: no));
            var ids = new[] { Play(game, name, mana), Mine(game), Foe(game) };
            Hold(game, Bear);
            Times(2, () => Hold(game, Bear, P1));
            var seen = Top(game, top == "" ? Rite() : Creature("Seen", type: top));
            var before = All(game, ids);
            Assert.NotEqual(after, before);
            Upkeep(game, P1);
            Assert.Equal(before, All(game, ids));
            Upkeep(game);
            Assert.Equal(kin ? after : before, All(game, ids));
            Assert.Equal(name == "Sensation Gorger" && kin ? Zone.Hand : Zone.Library, In(game, seen));
            if (!after.Contains('f') && name != "Mudbutton Clanger" || !kin) continue;
            Next(game, P1);
            Assert.Equal(before.Split(' ')[^3..], All(game, ids).Split(' ')[^3..]);
        }
    }

    // ---- "If it's a …", "if that creature is a …" ----

    [Theory]
    [InlineData("Hero", true, "5/5")]
    [InlineData("Bear", true, "3/4")]
    [InlineData("Hero", false, "3/4")]
    public void Daredevil_plays_the_card_he_senses_and_is_spurred_by_a_hero(string type, bool yes, string looks)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Daredevil, Man Without Fear", "{2}{R}{W}");
        Assert.Equal("Haste,Vigilance", Words(game, it, "Haste", "Vigilance"));
        var (mine, top) = (Mine(game), Top(game, Creature("Ally", type: type)));
        game.CheckStateAndTriggers();
        Assert.Equal((true, false), (game.State.Object(top).IsKnownTo(P0), game.State.Object(top).IsKnownTo(P1)));
        Attack(game, mine);
        Assert.Equal((yes ? Zone.Exile : Zone.Library, looks, "2/2"), (In(game, top), PT(game, it), PT(game, mine)));
        Begin(game, Step.Main2);
        Assert.Equal((yes, false), (Ways(game, top, "{1}{G}").Count > 0, Ways(game, top, "{G}").Count > 0));
        Next(game, P0);
        Assert.Equal((false, "3/4"), (Ways(game, top, "{1}{G}").Count > 0, PT(game, it)));
    }

    [Fact]
    public void Tamiyos_Compleation_locks_up_a_creature_in_the_opponents_turn()
    {
        var game = Start(new Do("Foe"));
        var it = Hold(game, Named("Tamiyo's Compleation"));
        var foe = Put(game, Creature("Foe") with { Keywords = ["Flying"] }, P1);
        Next(game, P1);
        Spend(game, it, "{3}{U}");
        Assert.Equal((foe, true, false), (game.State.Object(it).AttachedTo, Tapped(game, foe), Has(game, foe, "Flying")));
        Next(game, P1, Step.Untap);
        Combat(game, Step.Untap, []);
        Assert.True(Tapped(game, foe));
        Dies(game, it);
        Combat(game, Step.Untap, []);
        Assert.Equal((false, true), (Tapped(game, foe), Has(game, foe, "Flying")));
    }

    [Fact]
    public void Tamiyos_Compleation_takes_an_equipment_off_its_bearer()
    {
        var game = Start(new Do("Bonesplitter"), new Do("Foe"));
        var (foe, sword) = (Foe(game), Put(game, "Bonesplitter", P1));
        game.Emit(new Attached(sword, foe));
        Assert.Equal("4/2", PT(game, foe));
        var it = Play(game, "Tamiyo's Compleation", "{3}{U}");
        Assert.Equal((null, true, "2/2", false), (game.State.Object(sword).AttachedTo, Tapped(game, sword), PT(game, foe), Tapped(game, foe)));
        Next(game, P1);
        Assert.False(Offered(game, sword, "{1}", "equip", P1));
        Assert.Equal(sword, game.State.Object(it).AttachedTo);
    }

    [Fact]
    public void Tony_Stark_looks_for_an_artifact_and_suits_up()
    {
        var game = Start(new Do("Bonesplitter|Want"));
        var it = Play(game, "Tony Stark // The Invincible Iron Man", "{1}{U}");
        var deck = Deck(game, Bear, Relic("Want"), Rite(), Relic("Spare"), Named("Island"));
        Pay(game, it, "{1}{T}", "look at");
        Assert.Equal(("Library,Hand,Library,Library,Library", "Island", "Rite,Spare,Test Bear"), (Zones(game, deck), OnTop(game), AtBottom(game, 3)));
        Assert.True(game.State.Object(deck[1]).IsKnownTo(P1));
        OnlyAsASorcery(game, it, "{4}{U}{R}", "transform");
        Pay(game, it, "{4}{U}{R}", "transform");
        Assert.Equal(("5/5 Blue Red Artifact Creature Hero Human", "Flying,Haste"), (Looks(game, it), Words(game, it, "Flying", "Haste")));
        var (sword, other) = (Hold(game, Named("Bonesplitter")), Hold(game, Bear));
        Begin(game, Step.BeginCombat);
        Assert.Equal(("Battlefield,Hand,Hand", it, "7/5"), (Zones(game, sword, other, deck[1]), game.State.Object(sword).AttachedTo, PT(game, it)));
        Next(game, P1, Step.BeginCombat);
        Assert.Equal(Zone.Hand, In(game, deck[1]));
        Next(game, P0, Step.BeginCombat);
        Assert.Equal((Zone.Battlefield, null), (In(game, deck[1]), game.State.Object(deck[1]).AttachedTo));
    }

    [Theory]
    [InlineData("Bear", 1)]
    [InlineData("Zombie", 2)]
    public void Purifying_Dragon_burns_zombies_harder(string type, int damage)
    {
        var game = Start(new Do("Mine|Foe"));
        var it = Play(game, "Purifying Dragon", "{3}{R}{R}");
        Assert.True(Has(game, it, "Flying"));
        var (mine, foe) = (Mine(game, type: type), Foe(game, toughness: 9, type: type));
        Attack(game, it);
        Assert.Equal((damage, 0), (Damage(game, foe), Damage(game, mine)));
    }

    [Theory]
    [InlineData("Bear", "Mine", 1)]
    [InlineData("Hero", "Mine", 2)]
    [InlineData("Hero", "Wakandan Royal Guard", 1)]
    public void Wakandan_Royal_Guard_trains_another_hero_twice(string type, string aim, int counters)
    {
        var game = Start(new Do(aim));
        var mine = Mine(game, type: type);
        var it = Play(game, "Wakandan Royal Guard", "{4}{G}");
        Assert.True(Has(game, it, "Vigilance"));
        Assert.Equal(aim == "Mine" ? (counters, 0) : (0, counters), (Counters(game, mine), Counters(game, it)));
    }

    [Theory]
    [InlineData("Holy Strength", true, "2/2 3/4")]
    [InlineData("Holy Strength", false, "3/4 2/2")]
    [InlineData("Wild Growth", true, "2/2 2/2")]
    [InlineData("Honor of the Pure", true, "2/2 3/3")]
    public void Ajanis_Chosen_hands_an_aura_to_a_new_cat(string card, bool yes, string looks)
    {
        var game = Start(new Do("Mine|Forest", yes: yes));
        Play(game, "Ajani's Chosen", "{2}{W}{W}");
        var (mine, forest) = (Mine(game), Put(game, "Forest"));
        Theirs(game, Named("Honor of the Pure"));
        Assert.Empty(Tokens(game));
        var spell = Cast(game, card);
        var cat = Assert.Single(Tokens(game));
        Assert.Equal((looks, true), ($"{PT(game, mine)} {PT(game, cat.Id)}", Now(game, cat.Id).Subtypes.Contains("Cat")));
        Assert.Equal(card switch { "Holy Strength" => yes ? cat.Id : mine, "Wild Growth" => forest, _ => (ObjectId?)null }, game.State.Object(spell).AttachedTo);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void Hazardroot_Herbalist_arms_a_token_further(bool token, bool deadly)
    {
        var game = Start(new Do("Foe|Mine"));
        var it = Play(game, "Hazardroot Herbalist", "{2}{G}");
        var mine = Put(game, Creature("Mine") with { IsToken = token }, P0);
        Foe(game);
        Attack(game, it);
        Assert.Equal(("3/2", deadly), (PT(game, mine), Has(game, mine, "Deathtouch")));
        Next(game, P1);
        Assert.Equal(("2/2", false), (PT(game, mine), Has(game, mine, "Deathtouch")));
    }

    [Fact]
    public void Aunt_May_greets_every_creature_and_feeds_the_spiders()
    {
        var game = Start();
        var may = Play(game, "Aunt May", "{W}");
        Assert.Equal(20, Life(game));
        var (bear, spider) = (Cast(game, Bear), Cast(game, Creature("Web", type: "Spider")));
        var theirs = Theirs(game, Creature("Theirs", type: "Spider"));
        Assert.Equal((22, 0, 1, 0, 0), (Life(game), Counters(game, bear), Counters(game, spider), Counters(game, theirs), Counters(game, may)));
    }

    [Theory]
    [InlineData("Bear", 1)]
    [InlineData("Elf", 0)]
    public void Little_Bear_wakes_another_and_strengthens_a_bear(string type, int counters)
    {
        var game = Start(new Do("Foe|Little Bear|Mine"));
        var (mine, foe, card) = (Mine(game, type: type), Foe(game), Hold(game, Named("Little Bear")));
        foreach (var id in new[] { mine, foe }) game.Emit(new Tapped(id));
        Next(game, P1);
        Spend(game, card, "{2}{G}");
        Assert.Equal((false, true, counters, 0, 0), (Tapped(game, mine), Tapped(game, foe), Counters(game, mine), Counters(game, foe), Counters(game, card)));
    }

    [Theory]
    [InlineData("Lightning Bolt", true, 17, Zone.Graveyard)]
    [InlineData("Lightning Bolt", false, 20, Zone.Exile)]
    [InlineData("Ornithopter", true, 20, Zone.Battlefield)]
    [InlineData("Island", true, 20, Zone.Exile)]
    public void Minds_Dilation_steals_what_the_opponents_first_spell_uncovers(string card, bool yes, int life, Zone zone)
    {
        var game = Start(new Do("P1", yes: yes));
        Play(game, "Mind's Dilation", "{5}{U}{U}");
        var second = Top(game, "Ornithopter", P1);
        var top = Top(game, card, P1);
        Theirs(game, Rite(), settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        if (zone == Zone.Battlefield)
            ResolveTop(game);
        Assert.Equal(1, game.State.Stack.Count(x => x.Controller == P1));
        Settle(game);
        Assert.Equal((zone, life), (In(game, top), Life(game, P1)));
        if (zone == Zone.Battlefield) Assert.Equal(P0, game.State.Object(top).Controller);
        Theirs(game, Rite());
        Cast(game, Rite());
        Assert.Equal(Zone.Library, In(game, second));
        Next(game, P1);
        Theirs(game, Rite());
        Assert.NotEqual(Zone.Library, In(game, second));
    }

    [Theory]
    [InlineData("Divination", true)]
    [InlineData("Island", false)]
    public void Vances_Blasting_Cannons_offer_a_spell_each_turn(string card, bool castable)
    {
        var game = Start();
        Play(game, "Vance's Blasting Cannons // Spitfire Bastion", "{3}{R}");
        var top = Top(game, card);
        Upkeep(game);
        Assert.Equal((Zone.Exile, false), (In(game, top), card == "Divination" && Ways(game, top, "{2}{U}").Count > 0));
        Begin(game, Step.Main1);
        Assert.Equal(castable, CanCast(game, top));
        if (castable) Assert.Empty(Ways(game, top, "{2}"));
        Next(game, P0);
        Assert.False(CanCast(game, top));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Vances_Blasting_Cannons_become_a_bastion_with_the_third_spell(bool yes)
    {
        var game = Start(new Do("P1", yes: yes));
        var it = Play(game, "Vance's Blasting Cannons // Spitfire Bastion", "{3}{R}");
        Cast(game, Rite());
        Theirs(game, Rite());
        Assert.False(game.State.Object(it).Transformed);
        Cast(game, Rite());
        Assert.Equal(yes, game.State.Object(it).Transformed);
        if (!yes)
        {
            Cast(game, Rite());
            Assert.False(game.State.Object(it).Transformed);
            return;
        }
        Assert.Equal(("Spitfire Bastion", "R"), (game.State.Object(it).Card.Name, TapsFor(game, it)));
        game.Emit(new Untapped(it));
        Pay(game, it, "{2}{R}{T}", "damage");
        Assert.Equal(17, Life(game, P1));
    }

    // ---- Additional combats ----

    /// <summary>Answers each choice among options in its turn, and the rest as another does.</summary>
    sealed class InTurn(IDecisionMaker by, params string[] says) : IDecisionMaker
    {
        int _at;

        public DecisionResponse Decide(GameState state, Decision decision) => decision is ChooseOne one && _at < says.Length
            ? DecisionResponse.Choose(one.Options.FindIndex(x => x.Contains(says[_at], StringComparison.OrdinalIgnoreCase)) is >= 0 and var found && _at++ >= 0 ? found : 0) : by.Decide(state, decision);
    }

    sealed class Acting(IDecisionMaker by, Func<GameState, LegalAction, bool> wants) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseAction action ? DecisionResponse.Choose(Math.Max(0, action.Options.FindIndex(x => wants(state, x)))) : by.Decide(state, decision);
    }

    /// <summary>A whole turn in which a card of the hand is cast in a step, with one creature that attacks whenever it can; the phases that began, and player 1's life.</summary>
    static (string Phases, int Life) Turn(string name, Step when, bool vigilant)
    {
        ObjectId card = default;
        var game = Start(new Acting(new Do("Mine"), (state, x) => state.Step == when && state.Stack.Count == 0 && x is CastSpell cast && cast.Card == card));
        Put(game, Creature("Mine") with { Keywords = vigilant ? ["Vigilance"] : [] }, P0);
        card = Hold(game, Named(name));
        foreach (var land in new[] { "Mountain", "Mountain", "Mountain", "Plains", "Swamp" }) Put(game, land);
        var before = game.Log.Count;
        game.PlayTurn(P0);
        Assert.Equal(Zone.Battlefield, In(game, card));
        return (string.Concat(game.Log.Skip(before).OfType<StepBegan>().Select(x => x.Step switch { Step.Main1 => "1", Step.BeginCombat => "c", Step.Main2 => "2", _ => "" })), Life(game, P1));
    }

    [Theory]
    [InlineData(Step.Main1, false, "1c2c2", 20 - 3 - 3)]
    [InlineData(Step.Main2, true, "1c2c2", 20 - 2 - 3)]
    public void All_Out_Assault_adds_a_combat_and_wakes_the_army(Step when, bool vigilant, string phases, int life) =>
        Assert.Equal((phases, life), Turn("All-Out Assault", when, vigilant));

    [Theory]
    [InlineData(Step.Main1, true, true)]
    [InlineData(Step.BeginCombat, false, true)]
    [InlineData(Step.Main1, true, false)]
    public void All_Out_Assault_untaps_at_the_next_attack_of_this_turn(Step step, bool woken, bool thisTurn)
    {
        var game = Start();
        if (step == Step.Main1) Play(game, "All-Out Assault", "{2}{R}{W}{B}");
        else
        {
            Begin(game, step);
            Enter(game, "All-Out Assault");
        }
        var (mine, home, foe) = (Mine(game), Mine(game, "Home"), Foe(game));
        Assert.Equal(("3/3", true, "2/2"), (PT(game, mine), Has(game, mine, "Deathtouch"), PT(game, foe)));
        game.Emit(new Tapped(home));
        if (!thisTurn) Next(game, P0);
        Attack(game, mine);
        Assert.Equal((!(woken && thisTurn), !(woken && thisTurn)), (Tapped(game, mine), Tapped(game, home)));
        Attack(game, mine);
        Assert.True(Tapped(game, mine));
    }

    [Theory]
    [InlineData(Step.Main1, false, "1cc2", 20 - 4)]
    [InlineData(Step.Main2, false, "1c2c", 20 - 2 - 4)]
    public void Grim_Reapers_Sprint_adds_a_combat(Step when, bool vigilant, string phases, int life) =>
        Assert.Equal((phases, life), Turn("Grim Reaper's Sprint", when, vigilant));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Grim_Reapers_Sprint_is_cheap_after_a_death_and_untaps(bool morbid)
    {
        var game = Start(new Do("Mine"));
        var (mine, home, foe) = (Mine(game), Mine(game, "Home"), Foe(game));
        foreach (var id in new[] { mine, home, foe }) game.Emit(new Tapped(id));
        if (morbid) Dies(game, Foe(game, "Dead"));
        Play(game, "Grim Reaper's Sprint", morbid ? "{1}{R}" : "{4}{R}");
        Assert.Equal((false, false, true), (Tapped(game, mine), Tapped(game, home), Tapped(game, foe)));
        Assert.Equal(("4/4", true, "2/2", false), (PT(game, mine), Has(game, mine, "Haste"), PT(game, home), Has(game, home, "Haste")));
    }

    // ---- Spells cast ----

    [Theory]
    [InlineData("Giant Growth", "Foe", 0, true, true)]
    [InlineData("Giant Growth", "Foe", 1, true, false)]
    [InlineData("Lightning Bolt", "P1", 0, false, false)]
    public void Loki_takes_the_lone_creature_a_spell_is_aimed_at(string spell, string aim, int turn, bool taken, bool woken)
    {
        var game = Start(new Do(aim));
        Play(game, "Loki, God of Lies", "{1}{R}{R}");
        var foe = Foe(game);
        Next(game, new PlayerId(turn));
        game.Emit(new Tapped(foe));
        Cast(game, spell);
        Assert.Equal((taken ? P0 : P1, !woken, woken), (game.State.Object(foe).Controller, Tapped(game, foe), Has(game, foe, "Haste")));
        Next(game, P1);
        Assert.Equal((P1, false), (game.State.Object(foe).Controller, Has(game, foe, "Haste")));
    }

    [Theory]
    [InlineData("{3}", 0, 20, false)]
    [InlineData("{4}", 2, 20, false)]
    [InlineData("{7}", 2, 20, false)]
    [InlineData("{8}", 2, 12, true)]
    [InlineData("{9}", 2, 11, true)]
    public void Tellah_gives_himself_for_a_spell_of_eight_mana(string cost, int drawn, int life, bool gone)
    {
        var game = Start();
        var it = Play(game, "Tellah, Great Sage", "{3}{U}{R}");
        Spend(game, Creature("Big", cost: "{9}"), "{9}");
        Assert.Empty(Tokens(game));
        Spend(game, Rite(cost: cost), cost);
        Assert.Equal((drawn, life, gone ? Zone.Graveyard : Zone.Battlefield), (Hand(game), Life(game, P1), In(game, it)));
        Assert.Equal("1/1 Colorless Creature Hero", Looks(game, Assert.Single(Tokens(game)).Id));
    }

    [Theory]
    [InlineData("{3}{R}{R}", 17, 20, 0)]
    [InlineData("{3}{G}{G}", 20, 22, 1)]
    [InlineData("{3}{R}{G}", 20, 20, 0)]
    [InlineData("{1}{R}{R}{G}{G}", 17, 22, 1)]
    public void Vibrance_remembers_the_colors_that_paid_for_it(string mana, int theirs, int life, int found)
    {
        var game = Start(new Do("P1|Forest"));
        var it = Spend(game, Named("Vibrance"), mana);
        Assert.Equal(($"{life}:{theirs}", found, Zone.Battlefield), (Lives(game), Hand(game), In(game, it)));
    }

    [Theory]
    [InlineData("{R}{R}", "20:17", 0)]
    [InlineData("{G}{G}", "22:20", 1)]
    [InlineData("{R}{G}", "20:20", 0)]
    public void Vibrance_evoked_leaves_after_its_deed(string mana, string lives, int found)
    {
        var game = Start(new Do("P1|Forest"));
        var it = Spend(game, Hold(game, Named("Vibrance")), mana);
        Assert.Equal((lives, found, Zone.Graveyard), (Lives(game), Hand(game), In(game, it)));
    }

    [Theory]
    [InlineData(3, 2, Zone.Hand)]
    [InlineData(2, 1, Zone.Graveyard)]
    public void Chakra_Meditation_lets_a_student_of_three_lessons_keep_every_card(int lessons, int held, Zone zone)
    {
        var game = Start(new Do("Back|Spare"));
        Times(lessons, () => Bury(game, Rite("Lesson") with { Subtypes = ["Lesson"] }));
        var (back, dead) = (Bury(game, Rite("Back")), Bury(game, Creature("Back")));
        Play(game, "Chakra Meditation", "{2}{U}");
        Assert.Equal("Hand,Graveyard", Zones(game, back, dead));
        game.MoveToZone(back, Zone.Exile);
        var spare = Hold(game, Rite("Spare"));
        Cast(game, Relic());
        Assert.Equal(1, Hand(game));
        Cast(game, Rite("Last") with { Subtypes = ["Lesson"] });
        Assert.Equal((held, zone), (Hand(game), In(game, spare)));
    }

    [Theory]
    [InlineData(true, true, Zone.Hand, 0)]
    [InlineData(true, false, Zone.Library, 1)]
    [InlineData(false, true, Zone.Library, 1)]
    public void Courier_of_Comestibles_brings_food_one_way_or_another(bool food, bool yes, Zone zone, int tokens)
    {
        var game = Start(new Do("Snack", yes: yes));
        var card = Put(game, food ? Food : Relic(), P0, Zone.Library);
        Play(game, "Courier of Comestibles", "{1}{G}");
        Assert.Equal((zone, tokens, zone == Zone.Hand ? 1 : 0), (In(game, card), Tokens(game).Count, Hand(game)));
        if (tokens == 0) return;
        var made = Tokens(game)[0].Id;
        Assert.Contains("Food", Now(game, made).Subtypes);
        Pay(game, made, "{2}{T}");
        Assert.Equal(23, Life(game));
    }

    [Theory]
    [InlineData("Darksteel Relic", "3/3 Colorless Artifact Creature Robot")]
    [InlineData("Ornithopter", "3/5 Colorless Artifact Creature Thopter")]
    public void Does_Machines_goes_through_its_levels(string card, string looks)
    {
        var game = Start(new Do("Junk|Old|New|Bear|" + card));
        var deck = Deck(game, Relic("Old"), Relic("New"), Rite("Junk"), Rite("Junk"));
        var it = Play(game, "Does Machines", "{1}{U}");
        Assert.Equal(("Graveyard,Graveyard,Graveyard,Graveyard", 0), (Zones(game, deck), Hand(game)));
        var (bear, machine) = (Mine(game, "Bear"), Put(game, card));
        Begin(game, Step.BeginCombat);
        Assert.Equal(0, Counters(game, machine));
        Begin(game, Step.Main2);
        Assert.False(Offered(game, it, "{4}{U}", "level 3"));
        OnlyAsASorcery(game, it, "{1}{U}", "level 2");
        Pay(game, it, "{1}{U}", "level 2");
        Assert.Equal("Hand,Hand,Graveyard,Graveyard", Zones(game, deck));
        Pay(game, it, "{4}{U}", "level 3");
        Begin(game, Step.BeginCombat);
        Assert.Equal((looks, 3, "2/2"), (Looks(game, machine), Counters(game, machine), PT(game, bear)));
        Next(game, P1);
        Assert.Equal(looks, Looks(game, machine));
    }

    [Fact]
    public void Answered_Prayers_becomes_an_angel_for_the_turn()
    {
        var game = Start();
        var it = Play(game, "Answered Prayers", "{1}{W}{W}");
        Theirs(game, Bear);
        Assert.Equal((20, "White Enchantment"), (Life(game), Looks(game, it)));
        Cast(game, Bear);
        Assert.Equal((21, "3/3 White Creature Enchantment Angel", true), (Life(game), Looks(game, it), Has(game, it, "Flying")));
        Cast(game, Bear);
        Assert.Equal((22, "3/3"), (Life(game), PT(game, it)));
        Next(game, P1);
        Assert.Equal("White Enchantment", Looks(game, it));
    }

    [Theory]
    [InlineData("Squirrel", 3)]
    [InlineData("Saproling", 2)]
    public void Hazel_copies_a_token_and_a_squirrel_twice(string type, int after)
    {
        var game = Start(new Do("Theirs|Nut"));
        Play(game, "Hazel of the Rootbloom", "{2}{B}{G}");
        var nut = Put(game, Token(Creature("Nut", 1, 1, type)), P0);
        Put(game, Token(Creature("Theirs", type: type)), P1);
        Count(game, nut, "+1/+1", 1);
        End(game, P1);
        Assert.Equal(1, On(game, "Nut"));
        End(game);
        Assert.Equal((after, after - 1), (On(game, "Nut"), Tokens(game).Count(x => PT(game, x.Id) == "1/1")));
    }

    [Fact]
    public void Hazel_makes_mana_of_tokens_in_any_colors()
    {
        var game = Start(new InTurn(new Do("Nut"), "W", "U", "R"));
        var it = Put(game, "Hazel of the Rootbloom");
        var (card, bear) = (Hold(game, Rite(cost: "{W}{U}{R}")), Mine(game));
        var nuts = Enumerable.Range(0, 2).Select(_ => Put(game, Token(Creature("Nut")), P0)).ToList();
        nuts.Add(Put(game, Token(Creature("Nut")), P0));
        Pool(game, "");
        game.Take(Assert.Single(Abilities(game, it)), P0);
        Assert.Equal((3, 18, true, false), (Left(game), Life(game), Tapped(game, it), Tapped(game, bear)));
        game.Take(Assert.Single(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == card), P0);
        Settle(game);
        Assert.Equal((Zone.Graveyard, 0), (In(game, card), Left(game)));
        Assert.All(nuts, x => Assert.True(Tapped(game, x)));
    }

    [Theory]
    [InlineData(false, "first strike", "FirstStrike")]
    [InlineData(false, "vigilance", "Vigilance")]
    [InlineData(true, "vigilance", "FirstStrike,Vigilance")]
    public void Eowyn_arms_an_equipped_creature_with_both(bool equipped, string says, string words)
    {
        var game = Start(new Do("Mine", says: says));
        Play(game, "Éowyn, Lady of Rohan", "{2}{W}");
        var (mine, sword) = (Mine(game), Put(game, "Bonesplitter"));
        if (equipped)
        {
            Pool(game, "");
            game.Take(Abilities(game, sword).Single(), P0);
            Settle(game);
        }
        Assert.False(Offered(game, Put(game, "Bonesplitter", P1), "", "equip", P1));
        Begin(game, Step.BeginCombat);
        Assert.Equal((words, equipped ? "4/2" : "2/2"), (Words(game, mine, "FirstStrike", "Vigilance"), PT(game, mine)));
        Next(game, P1);
        Assert.Equal("", Words(game, mine, "FirstStrike", "Vigilance"));
    }

    // ---- "If that creature was a …" ----

    [Fact]
    public void Venom_feeds_on_the_dead_and_learns_from_villains()
    {
        var game = Start();
        var it = Play(game, "Venom, Eddie Brock", "{4}{B}{B}");
        Assert.True(Has(game, it, "Menace"));
        Dies(game, Foe(game));
        Assert.Equal((1, 0), (Counters(game, it), Hand(game)));
        Dies(game, Foe(game, type: "Villain"));
        Dies(game, Put(game, Token(Creature("Thug", type: "Villain")), P0));
        Assert.Equal((3, 2), (Counters(game, it), Hand(game)));
        Dies(game, it);
        Assert.Equal(2, Hand(game));
    }

    [Theory]
    [InlineData("Cleric", false, true, true, 1, 1, 19)]
    [InlineData("Cleric", false, true, false, 1, 0, 20)]
    [InlineData("Elf", false, true, true, 1, 0, 20)]
    [InlineData("Cleric", true, true, true, 0, 0, 20)]
    [InlineData("Cleric", false, false, true, 0, 0, 20)]
    public void Taborax_grows_as_followers_die(string type, bool token, bool mine, bool yes, int counters, int drawn, int life)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Taborax, Hope's Demise", "{2}{B}");
        Dies(game, Put(game, Creature("Dead", type: type) with { IsToken = token }, mine ? P0 : P1));
        Assert.Equal((counters, drawn, life), (Counters(game, it), Hand(game), Life(game)));
        Count(game, it, "+1/+1", 4 - counters);
        Assert.Equal("Flying", Words(game, it, "Flying", "Lifelink"));
        Count(game, it, "+1/+1", 1);
        Assert.Equal("Flying,Lifelink", Words(game, it, "Flying", "Lifelink"));
    }

    [Theory]
    [InlineData("Elemental", 1)]
    [InlineData("Bear", 0)]
    public void Overgrowth_Elemental_mourns_its_kin(string type, int counters)
    {
        var game = Start(new Do("Foe|Overgrowth Elemental|Kin"));
        var kin = Mine(game, "Kin", type: type);
        Foe(game, type: type);
        var it = Play(game, "Overgrowth Elemental", "{2}{G}");
        Assert.Equal((counters, 0), (Counters(game, kin), Counters(game, it)));
        Dies(game, Foe(game, "Other", type: type));
        Assert.Equal(20, Life(game));
        Dies(game, kin);
        Assert.Equal((21, counters), (Life(game), Counters(game, it)));
    }

    [Theory]
    [InlineData("Goblin", true, 2)]
    [InlineData("Orc", true, 2)]
    [InlineData("Elf", true, 1)]
    [InlineData("Orc", false, 0)]
    public void Ugluk_rises_over_dead_orcs(string type, bool mine, int counters)
    {
        var game = Start();
        var it = Play(game, "Uglúk of the White Hand", "{2}{B}{R}");
        Dies(game, Put(game, Creature("Dead", type: type), mine ? P0 : P1));
        Assert.Equal(counters, Counters(game, it));
    }

    [Theory]
    [InlineData(true, 0)]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Barbflare_Gremlin_makes_lands_give_more_and_burn(bool tapped, int who)
    {
        var (game, player) = (Start(), new PlayerId(who));
        var it = Play(game, "Barbflare Gremlin", "{3}{R}");
        Assert.Equal("FirstStrike,Haste", Words(game, it, "FirstStrike", "Haste"));
        if (tapped) game.Emit(new Tapped(it));
        var land = Put(game, "Island", player);
        Next(game, player);
        Pool(game, "", player);
        game.TapsForManaByHand = [player];
        game.Emit(new PriorityGiven(player));
        game.Take(game.LegalActions(player).OfType<TapForMana>().Single(x => x.Source == land), player);
        Settle(game);
        var pool = game.State.Player(player).Pool;
        Assert.Equal((tapped ? 2 : 1, tapped ? 2 : 1, tapped ? 19 : 20), (pool.Total, pool.Of(Color.Blue), Life(game, player)));
    }

    // ---- What any player may do ----

    [Theory]
    [InlineData(0, false, true, true)]
    [InlineData(1, false, true, true)]
    [InlineData(0, true, true, false)]
    [InlineData(0, false, false, false)]
    public void Reservoir_Kraken_is_held_by_a_creature_of_the_opponent(int turn, bool tapped, bool yes, bool held)
    {
        var game = Start(null, new Do("Foe", yes: yes));
        var it = Play(game, "Reservoir Kraken", "{2}{U}{U}");
        Assert.True(Has(game, it, "Trample"));
        var foe = Foe(game);
        Next(game, new PlayerId(turn));
        if (tapped) game.Emit(new Tapped(it));
        Begin(game, Step.BeginCombat, new PlayerId(turn));
        Assert.Equal((held, held || tapped, held ? 1 : 0), (Tapped(game, foe), Tapped(game, it), Tokens(game).Count));
        if (!held) return;
        var fish = Tokens(game)[0].Id;
        Assert.Equal("1/1 Blue Creature Fish", Looks(game, fish));
        Next(game, P0);
        game.Emit(new Untapped(foe));
        game.Emit(new Tapped(it));
        game.Emit(new SummoningSicknessCleared(P0));
        Fight(game, [fish], (foe, fish));
        Assert.Equal(19, Life(game, P1));
    }

    [Theory]
    [InlineData(true, 3, 2)]
    [InlineData(false, 0, 4)]
    public void Reservoir_Kraken_is_warded(bool pays, int damage, int left)
    {
        var game = Start(null, new Do("Reservoir Kraken", yes: pays));
        var it = Put(game, "Reservoir Kraken");
        Pool(game, "");
        Cast(game, "Lightning Bolt", P1, each: 1);
        Assert.Equal((damage, left), (Damage(game, it), Left(game, P1)));
    }

    [Theory]
    [InlineData("P0", 1, false, true, 1)]
    [InlineData("P0", 1, true, true, 2)]
    [InlineData("Mine", 1, false, true, 1)]
    [InlineData("P0", 1, true, false, 0)]
    [InlineData("P1", 1, false, true, 0)]
    [InlineData("P0", 0, false, true, 0)]
    public void Rayne_draws_when_you_or_yours_are_aimed_at(string aim, int by, bool enchanted, bool yes, int drawn)
    {
        var game = Start(new Do("P0|Mine", yes: yes), new Do(aim));
        var it = Play(game, "Rayne, Academy Chancellor", "{2}{U}");
        Mine(game, toughness: 9);
        if (enchanted) game.Emit(new Attached(Put(game, "Holy Strength"), it));
        Cast(game, "Lightning Bolt", new PlayerId(by));
        Assert.Equal(drawn, Hand(game));
    }

    [Theory]
    [InlineData("Carrion Wurm", "{3}{B}{B}", 6, 3, true, 20)]
    [InlineData("Carrion Wurm", "{3}{B}{B}", 6, 2, true, 14)]
    [InlineData("Carrion Wurm", "{3}{B}{B}", 6, 3, false, 14)]
    [InlineData("Carrion Rats", "{B}", 2, 1, true, 20)]
    [InlineData("Carrion Rats", "{B}", 2, 0, true, 18)]
    [InlineData("Carrion Rats", "{B}", 2, 1, false, 18)]
    public void Carrion_eaters_are_fed_by_any_player(string name, string mana, int power, int dead, bool yes, int life)
    {
        foreach (var feeder in new[] { P0, P1 })
        {
            var game = Start(new Do(yes: yes && feeder == P0), new Do(yes: yes && feeder == P1));
            var it = Play(game, name, mana);
            Times(dead, () => Bury(game, Bear, feeder));
            Times(dead, () => Bury(game, Bear, feeder == P0 ? P1 : P0));
            Fight(game, [it]);
            Assert.Equal((life, life == 20 ? 0 : dead, dead), (Life(game, P1), game.State.Player(feeder).Graveyard.Count, game.State.Player(feeder == P0 ? P1 : P0).Graveyard.Count));
            Times(3, () => Bury(game, Bear, feeder));
            game.Emit(new Untapped(it));
            Next(game, P1);
            var foe = Foe(game, power: 0, toughness: 9);
            Fight(game, [foe], (it, foe));
            Assert.Equal(yes ? 0 : power, Damage(game, foe));
        }
    }

    [Theory]
    [InlineData("none", Zone.Battlefield)]
    [InlineData("P0", Zone.Library)]
    [InlineData("P1", Zone.Library)]
    public void Argothian_Wurm_is_sent_back_by_a_land_of_anyones(string who, Zone zone)
    {
        var game = Start(new Do(yes: who == "P0"), new Do(yes: who == "P1"));
        var (mine, theirs) = (Lands(game, "Forest")[0], Put(game, "Plains", P1));
        var it = Play(game, "Argothian Wurm", "{3}{G}");
        Assert.Equal((zone, who == "P0", who == "P1"), (In(game, it), In(game, mine) == Zone.Graveyard, In(game, theirs) == Zone.Graveyard));
        if (zone == Zone.Library) Assert.Equal(it, game.P0().Library[0]); else Assert.Equal(("6/6", true), (PT(game, it), Has(game, it, "Trample")));
    }

    [Theory]
    [InlineData("none", 3, Zone.Battlefield)]
    [InlineData("P0", 3, Zone.Graveyard)]
    [InlineData("P1", 3, Zone.Graveyard)]
    [InlineData("P1", 2, Zone.Battlefield)]
    public void Phantasmagorian_is_countered_for_three_cards(string who, int held, Zone zone)
    {
        var game = Start(new Do(yes: who == "P0"), new Do(yes: who == "P1"));
        foreach (var player in new[] { P0, P1 }) Times(held, () => Hold(game, Bear, player));
        var it = Play(game, "Phantasmagorian", "{5}{B}{B}");
        Assert.Equal((zone, who == "P0" ? "0:3" : who == "P1" && held == 3 ? "3:0" : $"{held}:{held}"), (In(game, it), Hands(game)));
    }

    [Fact]
    public void Phantasmagorian_is_dug_up_for_three_cards()
    {
        var game = Start();
        var it = Bury(game, Named("Phantasmagorian"));
        Times(2, () => Hold(game, Bear));
        Assert.False(Offered(game, it));
        Hold(game, Bear);
        Pay(game, it);
        Assert.Equal((Zone.Hand, 1, 3), (In(game, it), Hand(game), game.P0().Graveyard.Count));
    }

    [Theory]
    [InlineData("none", 20, "20:20", false)]
    [InlineData("P0", 20, "15:20", true)]
    [InlineData("P1", 20, "20:15", true)]
    [InlineData("P1", 4, "20:4", false)]
    public void Dash_Hopes_is_countered_for_five_life(string who, int life, string lives, bool saved)
    {
        var game = Start(new Do(yes: who == "P0"), new Do(yes: who == "P1"));
        Gain(game, life - 20, P1);
        var spell = Theirs(game, Creature("Hope"), settle: false);
        Play(game, "Dash Hopes", "{B}{B}");
        Assert.Equal((saved ? Zone.Battlefield : Zone.Graveyard, lives), (In(game, spell), Lives(game)));
    }

    [Theory]
    [InlineData("none", Zone.Battlefield)]
    [InlineData("P0", Zone.Graveyard)]
    [InlineData("P1", Zone.Graveyard)]
    public void Brain_Gorgers_are_countered_for_a_creature(string who, Zone zone)
    {
        var game = Start(new Do(yes: who == "P0"), new Do(yes: who == "P1"));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Brain Gorgers", "{3}{B}");
        Assert.Equal((zone, who == "P0", who == "P1"), (In(game, it), In(game, mine) == Zone.Graveyard, In(game, foe) == Zone.Graveyard));
    }

    [Theory]
    [InlineData("{1}{B}", true, Zone.Battlefield)]
    [InlineData("{1}{B}", false, Zone.Graveyard)]
    [InlineData("{2}", true, Zone.Graveyard)]
    public void Brain_Gorgers_come_cheaply_by_madness(string mana, bool yes, Zone zone)
    {
        var game = Start(new Do(yes: yes), new Do(yes: false));
        var it = Hold(game, Named("Brain Gorgers"));
        Pool(game, mana);
        game.Discard(P0, it);
        Settle(game);
        Assert.Equal((zone, zone == Zone.Battlefield ? 0 : 2), (In(game, it), Left(game)));
    }

    [Theory]
    [InlineData(true, 15, Zone.Graveyard)]
    [InlineData(false, 20, Zone.Battlefield)]
    public void Longhorn_Firebeast_goes_for_five_damage(bool yes, int life, Zone zone)
    {
        var game = Start(new Do(yes: !yes), new Do(yes: yes));
        var it = Play(game, "Longhorn Firebeast", "{2}{R}");
        Assert.Equal((zone, $"20:{life}"), (In(game, it), Lives(game)));
        if (yes) Assert.Contains(game.Log, x => x is DamageDealt { Amount: 5, Source: var source } && source == it);
    }

    [Theory]
    [InlineData("P1", 2, Zone.Graveyard, 0)]
    [InlineData("P1", 1, Zone.Battlefield, 1)]
    [InlineData("none", 2, Zone.Battlefield, 2)]
    public void Prowling_Pangolin_goes_for_two_creatures(string who, int creatures, Zone zone, int left)
    {
        var game = Start(new Do(yes: false), new Do(yes: who == "P1"));
        Times(creatures, () => Foe(game));
        var it = Play(game, "Prowling Pangolin", "{3}{B}{B}");
        Assert.Equal((zone, left), (In(game, it), On(game, "Foe", P1)));
    }

    [Fact]
    public void Prowling_Pangolin_may_be_bought_off_with_creatures_of_your_own()
    {
        var game = Start(new Do("Mine"), new Do(yes: false));
        Times(2, () => Mine(game));
        var it = Play(game, "Prowling Pangolin", "{3}{B}{B}");
        Assert.Equal((Zone.Graveyard, 0), (In(game, it), On(game, "Mine")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Clackbridge_Troll_is_held_by_a_goat(bool yes)
    {
        var game = Start(null, new Do("Goat", yes: yes));
        var it = Play(game, "Clackbridge Troll", "{3}{B}{B}");
        Assert.Equal(("Haste,Trample", "Goat,Goat,Goat", 0), (Words(game, it, "Haste", "Trample"), Kinds(game, P1), Tokens(game).Count));
        Assert.Equal("0/1 White Creature Goat", Looks(game, Tokens(game, P1)[0].Id));
        Next(game, P1, Step.BeginCombat);
        Assert.Equal(3, Tokens(game, P1).Count);
        Next(game, P0, Step.BeginCombat);
        Assert.Equal((yes, yes ? 23 : 20, yes ? 1 : 0, yes ? 2 : 3), (Tapped(game, it), Life(game), Hand(game), Tokens(game, P1).Count));
    }

    [Theory]
    [InlineData("P0", "1:2", Zone.Library)]
    [InlineData("P1", "2:1", Zone.Library)]
    [InlineData("none", "2:2", Zone.Battlefield)]
    public void Shivan_Wumpus_costs_one_player_one_land(string who, string lands, Zone zone)
    {
        var game = Start(new Do(yes: who == "P0"), new Do(yes: who == "P1"));
        Times(2, () => Put(game, "Forest"));
        Times(2, () => Put(game, "Plains", P1));
        var it = Put(game, "Shivan Wumpus");
        Settle(game);
        Assert.Equal((zone, lands), (In(game, it), $"{On(game, "Forest")}:{On(game, "Plains", P1)}"));
    }

    [Theory]
    [InlineData(Step.Main1, "1c2c2", 18)]
    [InlineData(Step.Main2, "1c2c2", 16)]
    public void Overpowering_Attack_adds_a_combat_after_either_main_phase(Step when, string phases, int life)
    {
        ObjectId card = default;
        var game = Start(new Acting(new Do(), (state, x) => state.Step == when && state.Stack.Count == 0 && x is CastSpell cast && cast.Card == card));
        Put(game, Bear, P0);
        card = Hold(game, Named("Overpowering Attack"));
        Times(5, () => Put(game, "Mountain"));
        var before = game.Log.Count;
        game.PlayTurn(P0);
        Assert.Equal(Zone.Graveyard, In(game, card));
        Assert.Equal((phases, life), (string.Concat(game.Log.Skip(before).OfType<StepBegan>().Select(x => x.Step switch { Step.Main1 => "1", Step.BeginCombat => "c", Step.Main2 => "2", _ => "" })), Life(game, P1)));
    }

    [Fact]
    public void Rikala_loses_the_tide_counters_and_no_others()
    {
        var game = Start();
        var it = Put(game, "Rikala, Homarid King");
        Count(game, it, "tide", 3);
        Count(game, it, "+1/+1", 1);
        Upkeep(game);
        Assert.Equal((0, 1), (Counters(game, it, "tide"), Counters(game, it, "+1/+1")));
    }

    [Fact]
    public void Secrets_of_the_Key_investigates_twice_from_the_graveyard()
    {
        var game = Start();
        var it = Cast(game, "Secrets of the Key");
        Assert.Equal(("Clue", Zone.Graveyard), (Kinds(game), In(game, it)));
        Spend(game, it, "{3}{U}");
        Assert.Equal(("Clue,Clue,Clue", Zone.Exile), (Kinds(game), In(game, it)));
    }

    [Fact]
    public void Tekuthal_proliferates_twice()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        Count(game, mine, "+1/+1", 1);
        Cast(game, "Steady Progress");
        Assert.Equal(2, Counters(game, mine, "+1/+1"));
        Put(game, "Tekuthal, Inquiry Dominus");
        Cast(game, "Steady Progress");
        Assert.Equal(4, Counters(game, mine, "+1/+1"));
    }

    [Fact]
    public void Hazduhr_takes_the_next_two_damage_for_a_white_creature()
    {
        var game = Start(new Do("Pale", number: 2), new Do("Pale"));
        var it = Put(game, "Hazduhr the Abbot");
        var pale = Put(game, Creature("Pale", 1, 9, cost: "{W}"), P0);
        Use(game, it);
        Cast(game, "Lightning Bolt", P1);
        Assert.Equal((2, 1), (Damage(game, it), Damage(game, pale)));
    }
}
