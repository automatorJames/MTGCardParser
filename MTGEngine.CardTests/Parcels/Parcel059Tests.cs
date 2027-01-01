namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 059: triggers that create tokens (creatures of every kind, Treasures, Foods, Powerstones and the like) when something attacks, deals damage, dies, enters, is cast, discarded or targeted.</summary>
public sealed class Parcel059Tests : CardPlay
{
    const string Treasure = "Colorless Artifact Treasure", Food = "Colorless Artifact Food", Mutagen = "Colorless Artifact Mutagen", Powerstone = "Colorless Artifact Powerstone";

    static ObjectId Mine(Game game, string name = "Mine", string type = "Bear", int power = 2, int toughness = 2, string cost = "{1}{G}") => Put(game, Creature(name, power, toughness, type, cost), P0);

    static ObjectId Foe(Game game, string name = "Foe", string type = "Bear", int power = 2, int toughness = 2, string cost = "{1}{G}") => Put(game, Creature(name, power, toughness, type, cost), P1);

    /// <summary>A creature token that was there before; <see cref="Made"/> doesn't count it.</summary>
    static ObjectId Token(Game game, string type = "Bear", PlayerId? of = null, int power = 2, int toughness = 2, string cost = "{1}{G}") => Put(game, Creature("Token " + type, power, toughness, type, cost) with { IsToken = true }, of ?? P0);

    /// <summary>A creature (or a token) of a type, or with "P1" its opponent's: "Vampire", "token Vampire", "P1 Vampire".</summary>
    static ObjectId Some(Game game, string what, int power = 2, int toughness = 2, string cost = "{1}{G}")
    {
        var type = what.Split(' ')[^1];
        var who = what.StartsWith("P1 ") ? P1 : P0;
        return what.Contains("token ") ? Token(game, type, who, power, toughness, cost) : Put(game, Creature(type, power, toughness, type, cost), who);
    }

    /// <summary>The tokens made in this play, each as it looks, with its keywords: "2 1/1 White Creature Spirit, Flying".</summary>
    static string Made(Game game, PlayerId? of = null) => string.Join("; ", Tokens(game, of).Where(x => !x.Card.Name.StartsWith("Token"))
        .Select(x => string.Join(", ", new[] { Looks(game, x.Id) }.Concat(Now(game, x.Id).Keywords.Distinct().Order()).Concat(x.Tapped ? ["tapped"] : Array.Empty<string>())))
        .GroupBy(x => x).Select(x => $"{x.Count()} {x.Key}").Order());

    static string Of(int count, string what) => count == 0 ? "" : $"{count} {what}";

    static ObjectId First(Game game, string subtype, PlayerId? of = null) => Tokens(game, of).First(x => !x.Card.Name.StartsWith("Token") && Now(game, x.Id).Subtypes.Contains(subtype)).Id;

    static ObjectId Theirs(Game game, string card, bool settle = true) => Cast(game, card, P1, settle: settle);

    static ObjectId Held(Game game, string card, PlayerId? of = null) => Put(game, Named(card), of ?? P0, Zone.Hand);

    static ObjectId Dead(Game game, CardDefinition card, PlayerId? of = null) => Put(game, card, of ?? P0, Zone.Graveyard);

    static bool Open(Game game, ObjectId card, string mana, int way = -1, PlayerId? by = null)
    {
        Pool(game, mana, by);
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).OfType<CastSpell>().Any(x => x.Card == card && x.Alternative == way);
    }

    /// <summary>Casts a card from wherever it is for just this mana, all of which must be spent.</summary>
    static ObjectId Spend(Game game, ObjectId card, string mana, int way = -1, PlayerId? by = null, bool settle = true)
    {
        var who = by ?? P0;
        Assert.True(Open(game, card, mana, way, who), "not castable");
        game.Take(game.LegalActions(who).OfType<CastSpell>().First(x => x.Card == card && x.Alternative == way), who);
        Assert.Equal(0, game.State.Player(who).Pool.Total);
        if (settle)
            Settle(game);
        return card;
    }

    static ObjectId Spend(Game game, string card, string mana, int way = -1, bool settle = true) => Spend(game, Held(game, card), mana, way, settle: settle);

    static void Ready(Game game, params ObjectId[] ids)
    {
        foreach (var id in ids)
            game.Emit(new Untapped(id));
    }

    static void Equip(Game game, ObjectId equipment, string mana, ObjectId to)
    {
        Pay(game, equipment, mana, "equip");
        Assert.Equal(to, game.State.Object(equipment).AttachedTo);
    }

    // ---- Something attacks ----

    [Theory]
    [InlineData("Villain", true, 1)]
    [InlineData("Villain", false, 1)]
    [InlineData("token Villain", false, 0)]
    [InlineData("Bear", false, 0)]
    public void Crimson_Cowl_makes_one_Villain_when_nontoken_Villains_attack(string other, bool both, int made)
    {
        var game = Start();
        var cowl = Play(game, "Crimson Cowl, Master of Evil", "{2}{B}");
        var friend = Some(game, other);
        Fight(game, both ? [cowl, friend] : [friend]);
        Assert.Equal((Of(made, "2/1 Black Creature Villain, Menace"), "", "1/3", both ? 17 : 18), (Made(game), Made(game, P1), PT(game, cowl), Life(game, P1)));
    }

    [Fact]
    public void Crimson_Cowl_makes_nothing_for_an_attack_on_a_planeswalker_or_by_the_other_player()
    {
        var game = Start();
        var (walker, goon) = (Put(game, Thing("Walker", "{3}", "Planeswalker"), P1), Mine(game, "Goon", "Villain"));
        Count(game, walker, "Loyalty", 5);
        Count(game, walker, "loyalty", 5);
        Put(game, "Crimson Cowl, Master of Evil");
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [goon], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(goon, TargetRef.Of(walker))));
        Settle(game);
        Assert.Equal("", Made(game));
        game.Emit(new CombatEnded());
        Next(game, P1);
        Fight(game, [Foe(game, "Thug", "Villain")]);
        Assert.Equal((18, ""), (Life(game), Made(game)));
    }

    [Fact]
    public void Jedit_Ojanen_brings_a_forestwalking_cat_as_he_attacks_and_as_he_blocks()
    {
        const string cat = "2/2 Green Creature Cat Warrior, Forestwalk";
        var game = Start();
        var jedit = Play(game, "Jedit Ojanen of Efrava", "{3}{G}{G}{G}");
        Put(game, "Forest", P1);
        var wall = Foe(game, "Wall", toughness: 9);
        Fight(game, [jedit], (wall, jedit));
        Assert.Equal((15, Of(1, cat), 0), (Life(game, P1), Made(game), game.State.Object(wall).Damage));
        Next(game, P1);
        Ready(game, jedit);
        Fight(game, [wall], (jedit, wall));
        Assert.Equal((20, Of(2, cat), 5), (Life(game), Made(game), game.State.Object(wall).Damage));
    }

    [Theory]
    [InlineData("Vampire", true, 1)]
    [InlineData("token Vampire", false, 0)]
    [InlineData("Bear", false, 0)]
    public void Mavren_Fein_makes_one_Vampire_however_many_nontoken_ones_attack(string other, bool both, int made)
    {
        var game = Start();
        var mavren = Play(game, "Mavren Fein, Dusk Apostle", "{2}{W}");
        var friend = Some(game, other);
        Fight(game, both ? [mavren, friend] : [friend]);
        Assert.Equal((Of(made, "1/1 White Creature Vampire, Lifelink"), both ? 16 : 18), (Made(game), Life(game, P1)));
    }

    [Fact]
    public void Utvara_Hellkite_makes_a_Dragon_for_each_Dragon_that_attacks()
    {
        const string dragon = "6/6 Red Creature Dragon, Flying";
        var game = Start();
        var hellkite = Play(game, "Utvara Hellkite", "{6}{R}{R}");
        var (friend, bear, flier) = (Mine(game, "Whelp", "Dragon", 1, 1), Mine(game), Foe(game, "Foe", "Dragon"));
        Fight(game, [hellkite, friend, bear]);
        Assert.Equal((Of(2, dragon), 11, true), (Made(game), Life(game, P1), Has(game, hellkite, "Flying")));
        game.Emit(new SummoningSicknessCleared(P0));
        Fight(game, [First(game, "Dragon")]);
        Assert.Equal((Of(2, dragon), Of(1, dragon + ", tapped")), (Made(game).Split("; ")[1], Made(game).Split("; ")[0]));
        Next(game, P1);
        Fight(game, [flier]);
        Assert.Equal(3, Tokens(game).Count);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Moonsilver_Spear_brings_an_Angel_as_its_bearer_attacks(bool bearer)
    {
        var game = Start(new Do("Mine"));
        var (mine, other) = (Mine(game), Mine(game, "Other"));
        var spear = Play(game, "Moonsilver Spear", "{4}");
        Equip(game, spear, "{4}", mine);
        Assert.Equal((true, false), (Has(game, mine, "FirstStrike"), Has(game, other, "FirstStrike")));
        Fight(game, [bearer ? mine : other]);
        Assert.Equal(Of(bearer ? 1 : 0, "4/4 White Creature Angel, Flying"), Made(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Seraphic_Steed_brings_an_Angel_only_while_saddled(bool saddled)
    {
        var game = Start(new Do("Knight"));
        var steed = Play(game, "Seraphic Steed", "{G}{W}");
        var weak = Mine(game, "Weak", power: 1);
        Assert.False(Offered(game, steed, "", "saddle"));
        var knight = Mine(game, "Knight", power: 3);
        if (saddled)
        {
            OnlyAsASorcery(game, steed, "", "saddle");
            Pay(game, steed, "", "saddle");
            Assert.Equal((true, true), (Tapped(game, knight), Tapped(game, weak)));
        }
        Fight(game, [steed]);
        Assert.Equal((Of(saddled ? 1 : 0, "3/3 White Creature Angel, Flying"), 18, 22, true), (Made(game), Life(game, P1), Life(game), Has(game, steed, "FirstStrike")));
    }

    [Theory]
    [InlineData("Merfolk", "Merfolk", 1)]
    [InlineData("token Merfolk", "Bear", 0)]
    [InlineData("token Merfolk", "Merfolk", 1)]
    public void Deeproot_Pilgrimage_makes_one_Merfolk_for_those_tapped_together(string one, string two, int made)
    {
        var game = Start();
        Play(game, "Deeproot Pilgrimage", "{1}{U}");
        Fight(game, [Some(game, one), Some(game, two)]);
        Assert.Equal((Of(made, "1/1 Blue Creature Merfolk, Hexproof"), 16), (Made(game), Life(game, P1)));
    }

    [Fact]
    public void Deeproot_Pilgrimage_doesnt_look_at_the_others_Merfolk()
    {
        var game = Start(new Do("Merfolk"));
        Put(game, "Deeproot Pilgrimage");
        var merfolk = Some(game, "P1 Merfolk");
        Cast(game, "Pressure Point");
        Assert.Equal((true, ""), (Tapped(game, merfolk), Made(game) + Made(game, P1)));
    }

    [Fact]
    public void Emmara_makes_a_Soldier_each_time_she_becomes_tapped()
    {
        const string soldier = "1/1 White Creature Soldier, Lifelink";
        var game = Start(new Do("Emmara, Soul of the Accord"), new Do("Emmara, Soul of the Accord"));
        var emmara = Play(game, "Emmara, Soul of the Accord", "{G}{W}");
        Theirs(game, "Pressure Point");
        Assert.Equal((true, Of(1, soldier), ""), (Tapped(game, emmara), Made(game), Made(game, P1)));
        Theirs(game, "Pressure Point");
        Assert.Equal(Of(1, soldier), Made(game));
        Ready(game, emmara);
        Fight(game, [emmara]);
        Assert.Equal(Of(2, soldier), Made(game));
    }

    // ---- Something deals damage ----

    [Theory]
    [InlineData("Spirit", 1)]
    [InlineData("token Spirit", 0)]
    [InlineData("P1 Spirit", 0)]
    [InlineData("Bear", 0)]
    public void Millicent_makes_a_Spirit_for_each_nontoken_one_that_dies_or_hits(string other, int made)
    {
        const string spirit = "1/1 White Creature Spirit, Flying";
        var game = Start();
        var (one, two) = (Some(game, other), Some(game, other));
        var millicent = Play(game, "Millicent, Restless Revenant", other is "Spirit" or "token Spirit" ? "{3}{W}{U}" : "{5}{W}{U}");
        Assert.True(Has(game, millicent, "Flying"));
        Dies(game, one);
        Assert.Equal(Of(made, spirit), Made(game));
        if (!other.StartsWith("P1"))
            Fight(game, [two]);
        Assert.Equal(Of(2 * made, spirit), Made(game));
        Dies(game, millicent);
        Assert.Equal(Of(2 * made + 1, spirit), Made(game));
    }

    [Fact]
    public void Millicent_makes_a_Spirit_as_she_hits_a_player_in_combat_only()
    {
        var game = Start();
        var millicent = Put(game, "Millicent, Restless Revenant");
        Hit(game, millicent, P1, 1, false);
        Assert.Equal("", Made(game));
        Fight(game, [millicent]);
        Assert.Equal((15, 1), (Life(game, P1), On(game, "Spirit")));
    }

    [Theory]
    [InlineData("Bear", 1)]
    [InlineData("token Bear", 0)]
    public void Rooftop_Bypass_makes_one_Assassin_for_all_that_hit_together(string other, int made)
    {
        var game = Start();
        Play(game, "Rooftop Bypass", "{1}{U}{B}");
        var (one, two) = (Some(game, other), Some(game, other));
        Hit(game, one, P1, 1, false);
        Assert.Equal("", Made(game));
        Fight(game, [one, two]);
        Assert.Equal((Of(made, "1/1 Black Creature Assassin, Menace"), 15), (Made(game), Life(game, P1)));
    }

    [Fact]
    public void Zeriam_makes_a_Griffin_for_each_Griffin_that_hits_a_player()
    {
        const string griffin = "2/2 White Creature Griffin, Flying";
        var game = Start();
        var zeriam = Play(game, "Zeriam, Golden Wind", "{3}{W}");
        var (token, bear, blocked, wall) = (Token(game, "Griffin"), Mine(game), Mine(game, "Blocked", "Griffin"), Foe(game, "Wall", toughness: 9));
        Fight(game, [zeriam, token, bear, blocked], (wall, blocked));
        Assert.Equal((Of(2, griffin), 13, true), (Made(game), Life(game, P1), Has(game, zeriam, "Flying")));
    }

    [Fact]
    public void Aya_makes_an_Assassin_for_each_historic_creature_that_hits()
    {
        var game = Start();
        var aya = Play(game, "Aya of Alexandria", "{2}{R}{W}");
        var (plain, golem) = (Mine(game), Put(game, "Ornithopter"));
        Fight(game, [plain]);
        Assert.Equal((18, ""), (Life(game, P1), Made(game)));
        Hit(game, golem, P1, 1);
        Assert.Equal(1, On(game, "Assassin"));
        game.Emit(new CombatEnded());
        Fight(game, [aya]);
        Assert.Equal((13, 24, Of(2, "1/1 Black Creature Assassin, Menace"), true), (Life(game, P1), Life(game), Made(game), Has(game, aya, "Menace")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Drider_spins_a_Spider_as_it_hits_a_player(bool blocked)
    {
        var game = Start();
        var drider = Play(game, "Drider", "{4}{B}");
        var (other, wall) = (Mine(game), Foe(game, "Wall", toughness: 9));
        Fight(game, [drider, other], blocked ? [(wall, drider)] : []);
        Assert.Equal((Of(blocked ? 0 : 1, "2/1 Black Creature Spider, Menace, Reach"), true), (Made(game), Has(game, drider, "Reach")));
    }

    [Theory]
    [InlineData("Shock", 0, 1)]
    [InlineData("Pyroclasm", 0, 1)]
    [InlineData("Shock", 1, 0)]
    [InlineData("Divination", 0, 0)]
    [InlineData("Rabid Bite", 0, 0)]
    public void Blaze_Commando_makes_two_Soldiers_each_time_your_spell_deals_damage(string spell, int who, int times)
    {
        var game = Start(new Do("Foe|Blaze Commando"), new Do("P0"));
        var commando = Play(game, "Blaze Commando", "{3}{R}{W}");
        var (one, two) = (Foe(game), Foe(game, "Second"));
        Cast(game, spell, new PlayerId(who));
        Assert.Equal((Of(2 * times, "1/1 White Red Creature Soldier, Haste"), "", "5/3"), (Made(game), Made(game, P1), PT(game, commando)));
        Assert.Equal(spell == "Pyroclasm" ? 0 : spell == "Divination" || who == 1 ? 2 : 1, new[] { one, two }.Count(x => In(game, x) == Zone.Battlefield));
    }

    [Fact]
    public void Blaze_Commando_sees_each_time_one_spell_deals_damage()
    {
        var game = Start(new Do("Foe"));
        Put(game, "Blaze Commando");
        Foe(game);
        Cast(game, "Sarkhan's Rage");
        Assert.Equal((18, 4), (Life(game), On(game, "Soldier")));
    }

    [Theory]
    [InlineData(0, 1, 17)]
    [InlineData(2, 1, 19)]
    public void Vessel_of_the_All_Consuming_gets_one_counter_for_all_it_strikes_at_once(int wall, int counters, int life)
    {
        var game = Start();
        var vessel = Put(game, "Hidetsugu Consumes All // Vessel of the All-Consuming");
        game.Emit(new Transformed(vessel));
        Fight(game, [vessel], wall == 0 ? [] : [(Foe(game, "Wall", power: 0, toughness: wall), vessel)]);
        Assert.Equal((counters, life), (Counters(game, vessel), Life(game, P1)));
    }

    // ---- Something dies ----

    [Fact]
    public void Dramatic_Finale_makes_one_Inkling_a_turn_and_strengthens_tokens()
    {
        const string inkling = "3/2 White Black Creature Inkling, Flying";
        var game = Start();
        Assert.False(Open(game, Held(game, "Dramatic Finale"), "{W}{B}{W}{G}"));
        Spend(game, "Dramatic Finale", "{W}{B}{W}{B}");
        var (token, theirs, big, foe) = (Token(game), Token(game, of: P1), Mine(game, "Big", toughness: 5), Foe(game, toughness: 5));
        Assert.Equal(("3/3", "2/2", "2/5"), (PT(game, token), PT(game, theirs), PT(game, big)));
        Dies(game, token);
        Dies(game, foe);
        Assert.Equal("", Made(game));
        Mine(game);
        Mine(game, "Second");
        Cast(game, "Pyroclasm");
        Assert.Equal(Of(1, inkling), Made(game));
        Dies(game, big);
        Assert.Equal(Of(1, inkling), Made(game));
        Next(game, P1);
        Dies(game, Mine(game));
        Assert.Equal(Of(2, inkling), Made(game));
    }

    [Fact]
    public void Ghoulish_Procession_makes_one_decayed_Zombie_a_turn_for_anyones_creature()
    {
        const string zombie = "2/2 Black Creature Zombie, Decayed";
        var game = Start();
        Play(game, "Ghoulish Procession", "{1}{B}");
        Dies(game, Token(game));
        Assert.Equal("", Made(game));
        Dies(game, Foe(game));
        Assert.Equal(Of(1, zombie), Made(game));
        Dies(game, Mine(game));
        Assert.Equal((Of(1, zombie), ""), (Made(game), Made(game, P1)));
        Next(game, P1);
        var (attacker, token) = (Foe(game), First(game, "Zombie"));
        Fight(game, [attacker], (token, attacker));
        Assert.Equal((18, Zone.Battlefield), (Life(game), In(game, token)));
        Next(game, P0);
        game.Emit(new SummoningSicknessCleared(P0));
        Fight(game, [token]);
        Assert.Equal((18, ""), (Life(game, P1), Made(game)));
    }

    [Fact]
    public void Bishop_of_Wings_gains_life_for_an_Angel_and_a_Spirit_when_it_dies()
    {
        var game = Start();
        var bishop = Play(game, "Bishop of Wings", "{W}{W}");
        Cast(game, Creature("Bear One"));
        Assert.Equal(20, Life(game));
        var angel = Cast(game, Creature("Seraph", 3, 3, "Angel"));
        Assert.Equal((24, "1/4"), (Life(game), PT(game, bishop)));
        Dies(game, Enter(game, "Serra Angel", P1));
        Assert.Equal((24, 20, ""), (Life(game), Life(game, P1), Made(game)));
        Cast(game, "Day of Judgment");
        Assert.Equal((Zone.Graveyard, Of(1, "1/1 White Creature Spirit, Flying")), (In(game, angel), Made(game)));
    }

    [Theory]
    [InlineData("Bear", 1)]
    [InlineData("token Bear", 1)]
    [InlineData("Spirit", 0)]
    [InlineData("P1 Bear", 0)]
    [InlineData("Requiem Angel", 0)]
    public void Requiem_Angel_makes_a_Spirit_of_another_creature_that_is_none(string what, int made)
    {
        var game = Start();
        var angel = Play(game, "Requiem Angel", "{5}{W}");
        Assert.Equal(("5/5", true), (PT(game, angel), Has(game, angel, "Flying")));
        Dies(game, what == "Requiem Angel" ? angel : Some(game, what));
        Assert.Equal(Of(made, "1/1 White Creature Spirit, Flying"), Made(game));
    }

    [Theory]
    [InlineData("Bear", 1)]
    [InlineData("token Bear", 0)]
    [InlineData("P1 Bear", 0)]
    public void Abzan_Ascendancy_strengthens_all_and_makes_Spirits_of_the_dead(string what, int made)
    {
        var game = Start();
        var (one, other, foe) = (Some(game, what), Mine(game, "Other"), Foe(game));
        Play(game, "Abzan Ascendancy", "{W}{B}{G}");
        Assert.Equal((what.StartsWith("P1") ? 0 : 1, 1, 0), (Counters(game, one), Counters(game, other), Counters(game, foe)));
        Dies(game, one);
        Assert.Equal(Of(made, "1/1 White Creature Spirit, Flying"), Made(game));
    }

    [Fact]
    public void Alharu_gives_two_counters_and_makes_Spirits_of_those_with_one()
    {
        const string spirit = "1/1 White Creature Spirit, Flying";
        var game = Start(new Do("Alharu, Solemn Ritualist|Mine|Token Bear|Foe"));
        var (mine, token, foe, other) = (Mine(game), Token(game), Foe(game), Mine(game, "Other"));
        var alharu = Play(game, "Alharu, Solemn Ritualist", "{4}{W}");
        Assert.Equal((0, 1, 1, 0), (Counters(game, alharu), Counters(game, mine), Counters(game, token), Counters(game, other)));
        Count(game, foe, "+1/+1", 1);
        foreach (var id in new[] { token, foe, other })
            Dies(game, id);
        Assert.Equal("", Made(game));
        Count(game, mine, "+1/+1", 1);
        Dies(game, mine);
        Assert.Equal(Of(1, spirit), Made(game));
        Count(game, alharu, "+1/+1", 1);
        Dies(game, alharu);
        Assert.Equal(Of(2, spirit), Made(game));
    }

    [Fact]
    public void Teysa_exiles_for_three_white_creatures_and_makes_Spirits_of_black_ones()
    {
        var game = Start(new Do("Foe|Gold"));
        var teysa = Play(game, "Teysa, Orzhov Scion", "{1}{W}{B}");
        var foe = Foe(game);
        Mine(game, "Gold", cost: "{W}{B}");
        Mine(game, "Green");
        Assert.False(Offered(game, teysa, "", "sacrifice"));
        Mine(game, "Gold", cost: "{W}{B}");
        Mine(game, "Gold", cost: "{W}{B}");
        Pay(game, teysa, "", "sacrifice");
        Assert.Equal((Zone.Exile, 0, 1, Of(3, "1/1 White Creature Spirit, Flying")), (In(game, foe), On(game, "Gold"), On(game, "Green"), Made(game)));
        Dies(game, Foe(game, "Rat", cost: "{B}"));
        Dies(game, teysa);
        Assert.Equal(3, Tokens(game).Count);
    }

    [Theory]
    [InlineData("Griffin Guide", "{2}{W}", "4/4", "Flying", "1 2/2 White Creature Griffin, Flying")]
    [InlineData("Elephant Guide", "{2}{G}", "5/5", "", "1 3/3 Green Creature Elephant")]
    [InlineData("Most Wanted", "{2}{G}", "4/3", "", "2 Colorless Artifact Treasure")]
    public void Griffin_Guide_Elephant_Guide_and_Most_Wanted_pay_when_the_creature_dies(string aura, string cost, string size, string keyword, string made)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        var guide = Play(game, aura, cost);
        Assert.Equal((size, foe), (PT(game, foe), game.State.Object(guide).AttachedTo));
        Assert.True(keyword == "" || Has(game, foe, keyword));
        Assert.Equal(aura == "Most Wanted", Has(game, guide, "Flash"));
        Cast(game, "Murder");
        Assert.Equal((made, "", Zone.Graveyard), (Made(game), Made(game, P1), In(game, guide)));
    }

    [Theory]
    [InlineData("Griffin Guide", "Unsummon")]
    [InlineData("Elephant Guide", "Naturalize")]
    [InlineData("Most Wanted", "Unsummon")]
    public void Griffin_Guide_Elephant_Guide_and_Most_Wanted_want_the_creature_dead(string aura, string spell)
    {
        var game = Start(new Do($"{aura}|Mine"));
        Mine(game);
        var guide = Cast(game, aura);
        Cast(game, spell);
        Assert.Equal((Zone.Graveyard, ""), (In(game, guide), Made(game)));
    }

    [Theory]
    [InlineData("Bear", 1)]
    [InlineData("P1 Bear", 1)]
    [InlineData("token Bear", 0)]
    public void Minotaur_Roxxon_CEO_hires_a_Villain_for_each_nontoken_death(string what, int made)
    {
        const string villain = "2/1 Black Creature Villain, Menace";
        var game = Start();
        var boss = Play(game, "Minotaur, Roxxon CEO", "{4}{B}{B}");
        Dies(game, Some(game, what));
        Assert.Equal((Of(made, villain), ""), (Made(game), Made(game, P1)));
        Dies(game, boss);
        Assert.Equal(Of(made + 1, villain), Made(game));
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(0, 0)]
    public void Curse_of_the_Restless_Dead_gives_you_a_Zombie_for_the_cursed_players_lands(int whose, int made)
    {
        var game = Start(new Do("P1"));
        Play(game, "Curse of the Restless Dead", "{2}{B}");
        Enter(game, "Plains", new PlayerId(whose));
        Enter(game, "Ornithopter", P1);
        Assert.Equal((Of(made, "2/2 Black Creature Zombie, Decayed"), ""), (Made(game), Made(game, P1)));
    }

    [Theory]
    [InlineData("Dragon", 1)]
    [InlineData("token Dragon", 0)]
    [InlineData("P1 Dragon", 0)]
    [InlineData("Bear", 0)]
    public void Lathliss_gathers_a_Dragon_for_each_other_nontoken_one(string what, int made)
    {
        var game = Start();
        var lathliss = Play(game, "Lathliss, Dragon Queen", "{4}{R}{R}");
        Assert.Equal("", Made(game));
        var other = Some(game, what);
        Settle(game);
        Assert.Equal((Of(made, "5/5 Red Creature Dragon, Flying"), true), (Made(game), Has(game, lathliss, "Flying")));
        Pay(game, lathliss, "{1}{R}");
        Assert.Equal(("7/6", what is "Dragon" or "token Dragon" ? "3/2" : "2/2"), (PT(game, lathliss), PT(game, other)));
        Next(game, P1);
        Assert.Equal("6/6", PT(game, lathliss));
    }

    [Theory]
    [InlineData("Field of Souls", "{2}{W}{W}", "1/1 White Creature Spirit, Flying")]
    [InlineData("Magus of the Bridge", "{B}{B}{B}", "2/2 Black Creature Zombie")]
    public void Field_of_Souls_and_Magus_of_the_Bridge_look_at_whose_graveyard_it_is(string card, string cost, string what)
    {
        var game = Start(new Do("Foe"), new Do("Mine"));
        var it = Play(game, card, cost);
        Dies(game, Token(game));
        Assert.Equal(("", Zone.Battlefield), (Made(game), In(game, it)));
        var (mine, foe) = (Mine(game), Foe(game));
        Cast(game, "Act of Treason");
        Assert.Equal(P0, game.State.Object(foe).Controller);
        Next(game, P1);
        Theirs(game, "Control Magic");
        Assert.Equal(P1, game.State.Object(mine).Controller);
        Dies(game, mine);
        Assert.Equal((Of(1, what), "", Zone.Battlefield), (Made(game), Made(game, P1), In(game, it)));
        Next(game, P0);
        Cast(game, "Act of Treason");
        Dies(game, foe);
        Assert.Equal((Of(1, what), card == "Magus of the Bridge" ? Zone.Exile : Zone.Battlefield), (Made(game), In(game, it)));
    }

    [Fact]
    public void Magus_of_the_Bridge_is_exiled_for_an_opponents_token_too()
    {
        var game = Start();
        var it = Put(game, "Magus of the Bridge");
        Dies(game, Token(game, of: P1));
        Assert.Equal((Zone.Exile, ""), (In(game, it), Made(game)));
    }

    // ---- Something leaves ----

    [Theory]
    [InlineData("Raise Dead", "Bear", 1)]
    [InlineData("Soul Salvage", "Bear|Rat", 1)]
    [InlineData("Regrowth", "Opt", 0)]
    public void Desecrated_Tomb_makes_one_Bat_when_creature_cards_leave_your_graveyard(string spell, string what, int made)
    {
        var game = Start(new Do(what));
        Play(game, "Desecrated Tomb", "{3}");
        var gone = what.Split('|').Select(x => Dead(game, x == "Opt" ? Named(x) : Creature(x))).ToArray();
        Dead(game, Creature("Foe"), P1);
        Cast(game, spell);
        Assert.All(gone, x => Assert.Equal(Zone.Hand, In(game, x)));
        Assert.Equal((Of(made, "1/1 Black Creature Bat, Flying"), ""), (Made(game), Made(game, P1)));
        game.MoveToZone(game.P1().Graveyard[0], Zone.Exile);
        Settle(game);
        Assert.Equal(made, Tokens(game).Count);
    }

    [Theory]
    [InlineData("Unsummon", 1)]
    [InlineData("Murder", 1)]
    [InlineData("Naturalize", 0)]
    public void Valor_of_the_Worthy_leaves_a_Spirit_as_the_creature_leaves(string spell, int made)
    {
        var game = Start(new Do("Valor of the Worthy|Foe"));
        var foe = Foe(game);
        var aura = Play(game, "Valor of the Worthy", "{W}");
        Assert.Equal("3/3", PT(game, foe));
        Cast(game, spell);
        Assert.Equal((Zone.Graveyard, Of(made, "1/1 White Creature Spirit, Flying"), ""), (In(game, aura), Made(game), Made(game, P1)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Gift_of_Wrath_strengthens_a_creature_and_leaves_a_Spirit(bool creature)
    {
        var game = Start(new Do("Gift of Wrath|Host"));
        var host = creature ? Mine(game, "Host") : Put(game, Thing("Host", "{2}", "Artifact"), P0);
        var aura = Play(game, "Gift of Wrath", "{3}{R}");
        Assert.Equal((host, creature), (game.State.Object(aura).AttachedTo, Has(game, host, "Menace")));
        Assert.Equal(creature ? "4/4 Green Creature Bear" : "Colorless Artifact", Looks(game, host));
        if (creature)
            Cast(game, "Naturalize");
        else
            Theirs(game, "Boomerang");
        Assert.Equal((false, "1 2/2 Red Creature Spirit, Menace", ""), (In(game, aura) == Zone.Battlefield, Made(game), Made(game, P1)));
    }

    // ---- At a step, or when a spell is cast ----

    [Fact]
    public void Goblin_Assault_makes_a_Goblin_each_upkeep_and_all_Goblins_must_attack()
    {
        var game = Start();
        Play(game, "Goblin Assault", "{2}{R}");
        var (bear, theirs, foe) = (Mine(game), Foe(game, "Gob", "Goblin", 1, 1), Foe(game));
        Next(game, P1, Step.Upkeep);
        Assert.Equal("", Made(game) + Made(game, P1));
        Fight(game, []);
        Assert.Equal((19, true, false), (Life(game), Tapped(game, theirs), Tapped(game, foe)));
        Next(game, P0, Step.Upkeep);
        Assert.Equal("1 1/1 Red Creature Goblin, Haste", Made(game));
        Fight(game, []);
        Assert.Equal((19, false), (Life(game, P1), Tapped(game, bear)));
    }

    [Fact]
    public void Arasta_makes_a_Spider_when_an_opponent_casts_an_instant_or_sorcery()
    {
        const string spider = "1/2 Green Creature Spider, Reach";
        var game = Start(new Do("P1"), new Do("P0"));
        var arasta = Play(game, "Arasta of the Endless Web", "{2}{G}{G}");
        Cast(game, "Shock");
        Assert.Equal(("", "3/5", true), (Made(game), PT(game, arasta), Has(game, arasta, "Reach")));
        Theirs(game, "Shock", false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal((Of(1, spider), 20), (Made(game), Life(game)));
        Settle(game);
        Next(game, P1);
        Theirs(game, "Divination");
        Assert.Equal((Of(2, spider), ""), (Made(game), Made(game, P1)));
        Cast(game, Creature("Foe"), P1);
        Theirs(game, "Ornithopter");
        Assert.Equal(Of(2, spider), Made(game));
    }

    [Fact]
    public void Hermes_makes_a_Bird_for_a_noncreature_spell_and_scries_as_Birds_attack()
    {
        const string bird = "1/1 Blue Creature Bird, Flying, Vigilance";
        var asked = new Asked(new Do("P1"));
        var game = Start(asked, new Do("P0"));
        var hermes = Play(game, "Hermes, Overseer of Elpis", "{3}{U}");
        Cast(game, Creature("Mine"));
        Theirs(game, "Shock");
        Assert.Equal("", Made(game));
        Cast(game, "Shock");
        Cast(game, Thing("Box", "{1}", "Artifact"));
        Assert.Equal(Of(2, bird), Made(game));
        int Scried() => asked.Prompts.Count(x => x.Contains("scry", StringComparison.OrdinalIgnoreCase));
        Attack(game, hermes);
        Assert.Equal(0, Scried());
        game.Emit(new CombatEnded());
        asked.Prompts.Clear();
        Attack(game, [.. Tokens(game).Select(x => x.Id)]);
        Assert.Equal(1, Scried());
    }

    [Fact]
    public void Thalias_Geistcaller_makes_a_Spirit_for_a_spell_from_the_graveyard()
    {
        var game = Start(new Do("P1|Spirit"));
        var geistcaller = Play(game, "Thalia's Geistcaller", "{2}{W}");
        var twice = Cast(game, "Think Twice");
        Assert.Equal(("", 1, true), (Made(game), Hand(game), Has(game, geistcaller, "Lifelink")));
        Assert.False(Offered(game, geistcaller, "", "sacrifice"));
        Spend(game, twice, "{2}{U}", -2);
        Assert.Equal(("1 1/1 White Creature Spirit, Flying", 2), (Made(game), Hand(game)));
        Pay(game, geistcaller, "", "sacrifice");
        Assert.Equal(("", true), (Made(game), Has(game, geistcaller, "Indestructible")));
        Cast(game, "Day of Judgment");
        Assert.Equal(Zone.Battlefield, In(game, geistcaller));
        Next(game, P1);
        Assert.False(Has(game, geistcaller, "Indestructible"));
    }

    [Fact]
    public void Goldspan_Dragon_makes_Treasure_when_it_attacks_or_a_spell_targets_it()
    {
        var game = Start(new Do("Goldspan Dragon"), new Do("Goldspan Dragon"));
        var dragon = Play(game, "Goldspan Dragon", "{3}{R}{R}");
        Assert.Equal(("4/4", true, true), (PT(game, dragon), Has(game, dragon, "Flying"), Has(game, dragon, "Haste")));
        Theirs(game, "Giant Growth");
        Assert.Equal(1, On(game, "Treasure"));
        Cast(game, "Giant Growth");
        Assert.Equal(2, On(game, "Treasure"));
        Use(game, Put(game, "Prodigal Sorcerer", P1), by: P1);
        Assert.Equal((2, 1), (On(game, "Treasure"), game.State.Object(dragon).Damage));
        Fight(game, [dragon]);
        Assert.Equal((Of(3, Treasure), 10), (Made(game), Life(game, P1)));
    }

    [Theory]
    [InlineData("{R}{R}", true)]
    [InlineData("{1}{U}", true)]
    [InlineData("{R}{U}", false)]
    [InlineData("{3}", false)]
    public void Goldspan_Dragons_Treasures_make_two_mana_of_one_color(string cost, bool castable)
    {
        var game = Start();
        var dragon = Put(game, "Goldspan Dragon");
        Attack(game, dragon);
        game.Emit(new CombatEnded());
        Begin(game, Step.Main2);
        var card = Put(game, Creature("Mine", cost: cost), P0, Zone.Hand);
        Assert.Equal((Of(1, Treasure), castable), (Made(game), Castable(game, card, "")));
        if (castable)
            Spend(game, card, "");
        Assert.Equal(castable ? "" : Of(1, Treasure), Made(game));
    }

    [Fact]
    public void Ivora_makes_Blood_and_grows_as_you_discard()
    {
        const string blood = "Colorless Artifact Blood";
        var game = Start();
        var ivora = Play(game, "Ivora, Insatiable Heir", "{1}{R}");
        Assert.Equal((Of(1, blood), true), (Made(game), Has(game, ivora, "Trample")));
        Fight(game, [ivora]);
        Assert.Equal((Of(2, blood), 19), (Made(game), Life(game, P1)));
        Held(game, "Forest");
        Pay(game, First(game, "Blood"), "{1}{T}");
        Assert.Equal((Of(1, blood), 1, 1), (Made(game), Hand(game), Counters(game, ivora)));
        Held(game, "Forest", P1);
        Theirs(game, "Thrill of Possibility");
        Assert.Equal(1, Counters(game, ivora));
        Begin(game, Step.Main2);
        Cast(game, "Careful Study");
        Assert.Equal((3, "4/4"), (Counters(game, ivora), PT(game, ivora)));
    }

    [Theory]
    [InlineData("dies", 1)]
    [InlineData("is discarded", 1)]
    [InlineData("returns", 0)]
    public void Bartered_Cow_leaves_Food_when_it_dies_or_is_discarded(string what, int made)
    {
        var game = Start(new Do("Bartered Cow"));
        if (what == "is discarded")
        {
            Held(game, "Bartered Cow");
            Cast(game, "Thrill of Possibility");
        }
        else
        {
            Assert.Equal("3/3", PT(game, Play(game, "Bartered Cow", "{3}{W}")));
            Cast(game, what == "dies" ? "Murder" : "Unsummon");
        }
        Assert.Equal((Of(made, Food), 0), (Made(game), On(game, "Bartered Cow")));
        if (made == 0)
            return;
        Pay(game, First(game, "Food"), "{2}{T}");
        Assert.Equal((23, ""), (Life(game), Made(game)));
    }

    [Fact]
    public void Axgard_Artisan_makes_one_Treasure_a_turn_for_its_counters()
    {
        var game = Start();
        var (artisan, other) = (Play(game, "Axgard Artisan", "{1}{R}"), Mine(game));
        Count(game, other, "+1/+1", 1);
        Count(game, artisan, "charge", 1);
        Assert.Equal("", Made(game));
        Count(game, artisan, "+1/+1", 2);
        Assert.Equal(Of(1, Treasure), Made(game));
        Count(game, artisan, "+1/+1", 1);
        Assert.Equal((Of(1, Treasure), "5/4"), (Made(game), PT(game, artisan)));
        Next(game, P1);
        Count(game, artisan, "+1/+1", 1);
        Assert.Equal(Of(2, Treasure), Made(game));
    }

    [Theory]
    [InlineData("Halfling", 1, 17)]
    [InlineData("Bear", 0, 17)]
    [InlineData("token Halfling", 1, 17)]
    public void Meriadoc_makes_one_Food_for_all_Halflings_that_attack_together(string what, int made, int life)
    {
        var game = Start();
        var merry = Play(game, "Meriadoc Brandybuck", "{1}{G}");
        Fight(game, what == "Halfling" ? [merry, Some(game, what, 1)] : [Some(game, what, 1), Some(game, what)]);
        Assert.Equal((Of(made, Food), life), (Made(game), Life(game, P1)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Intrepid_Trufflesnout_finds_Food_when_it_attacks_alone(bool alone)
    {
        var game = Start(new Do("Mine"));
        var (mine, card) = (Mine(game), Held(game, "Intrepid Trufflesnout // Go Hog Wild"));
        Spend(game, card, "{1}{G}", Game.BackFaceCast);
        Assert.Equal((Zone.Exile, "4/4"), (In(game, card), PT(game, mine)));
        Spend(game, card, "{1}{G}");
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal("3/1", PT(game, card));
        Fight(game, alone ? [card] : [card, mine]);
        Assert.Equal((Of(alone ? 1 : 0, Food), alone ? 17 : 13), (Made(game), Life(game, P1)));
    }

    [Fact]
    public void Savvy_Hunter_finds_Food_attacking_and_blocking_and_eats_two_for_a_card()
    {
        var game = Start();
        var (hunter, foe) = (Play(game, "Savvy Hunter", "{1}{B}{G}"), Foe(game));
        Fight(game, [hunter]);
        Assert.Equal((Of(1, Food), 17), (Made(game), Life(game, P1)));
        Assert.False(Offered(game, hunter, "", "sacrifice"));
        Next(game, P1);
        Ready(game, hunter);
        Fight(game, [foe], (hunter, foe));
        Assert.Equal((Of(2, Food), Zone.Graveyard), (Made(game), In(game, foe)));
        Pay(game, hunter, "", "sacrifice");
        Assert.Equal(("", 1), (Made(game), Hand(game)));
    }

    [Fact]
    public void J_Jonah_Jameson_suspects_a_creature_and_pays_for_attacks_with_menace()
    {
        var game = Start(new Do("Mine"));
        var (mine, other, thug) = (Mine(game), Mine(game, "Other"), Put(game, "Alley Strangler"));
        Play(game, "J. Jonah Jameson", "{2}{R}");
        Assert.Equal((true, false), (Has(game, mine, "Menace"), Has(game, other, "Menace")));
        Fight(game, [mine, other, thug]);
        Assert.Equal(Of(2, Treasure), Made(game));
        Next(game, P1);
        var foe = Foe(game);
        Ready(game, mine);
        Fight(game, [foe], (mine, foe));
        Assert.Equal((18, Of(2, Treasure)), (Life(game), Made(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Gilded_Ghoda_brings_Treasure_only_while_saddled(bool saddled)
    {
        var game = Start(new Do("Rider"));
        var ghoda = Play(game, "Gilded Ghoda", "{1}{R}");
        Mine(game, "Weak", power: 0);
        Assert.False(Offered(game, ghoda, "", "saddle"));
        var rider = Mine(game, "Rider", power: 1);
        if (saddled)
            Pay(game, ghoda, "", "saddle");
        Assert.Equal(saddled, Tapped(game, rider));
        Fight(game, [ghoda]);
        Assert.Equal((Of(saddled ? 1 : 0, Treasure), 18), (Made(game), Life(game, P1)));
    }

    [Fact]
    public void Seedship_Agrarian_makes_a_Lander_as_it_becomes_tapped_and_grows_with_lands()
    {
        var game = Start(new Do("Seedship Agrarian|Forest"));
        var agrarian = Play(game, "Seedship Agrarian", "{3}{G}");
        Cast(game, "Pressure Point");
        Cast(game, "Pressure Point");
        Assert.Equal((Of(1, "Colorless Artifact Lander"), 0), (Made(game), Counters(game, agrarian)));
        Pay(game, First(game, "Lander"), "{2}{T}");
        Assert.Equal(("", 1, "4/4"), (Made(game), On(game, "Forest"), PT(game, agrarian)));
        Assert.True(Tapped(game, game.State.Battlefield.Single(x => x.Card.Name == "Forest").Id));
        Enter(game, "Plains", P1);
        Assert.Equal("4/4", PT(game, agrarian));
        Ready(game, agrarian);
        Fight(game, [agrarian]);
        Assert.Equal(Of(1, "Colorless Artifact Lander"), Made(game));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    public void Giants_Skewer_makes_Food_of_each_creature_its_bearer_strikes(int blockers, int made)
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var skewer = Play(game, "Giant's Skewer", "{1}{B}");
        Equip(game, skewer, "{3}", mine);
        Assert.Equal("4/3", PT(game, mine));
        var foes = Enumerable.Range(0, blockers).Select(x => Foe(game, "Foe" + x)).ToArray();
        Fight(game, [mine], [.. foes.Select(x => (x, mine))]);
        Assert.Equal((Of(made, Food), blockers == 0 ? 16 : 20, blockers == 2 ? Zone.Graveyard : Zone.Battlefield), (Made(game), Life(game, P1), In(game, mine)));
    }

    [Fact]
    public void Thorin_makes_two_Treasures_for_each_Dwarf_that_hits()
    {
        var game = Start();
        var thorin = Play(game, "Thorin, Company's Leader", "{4}{R}");
        var (dwarf, bear) = (Mine(game, "Dwarf", "Dwarf"), Mine(game));
        Fight(game, [thorin, dwarf, bear]);
        Assert.Equal((Of(4, Treasure), 12), (Made(game), Life(game, P1)));
        foreach (var token in Tokens(game))
            game.Emit(new Tapped(token.Id));
        Pay(game, thorin, "{10}");
        Assert.Equal((true, true), (Has(game, bear, "DoubleStrike"), Has(game, thorin, "DoubleStrike")));
        Next(game, P1);
        Assert.False(Has(game, bear, "DoubleStrike"));
    }

    [Theory]
    [InlineData("Beamtown Beatstick", "{R}", "{2}", "3/2", true)]
    [InlineData("Goldvein Pick", "{2}", "{1}", "3/3", false)]
    public void Beamtown_Beatstick_and_Goldvein_Pick_make_Treasure_as_the_bearer_hits(string card, string cost, string equip, string size, bool menace)
    {
        var game = Start(new Do("Mine"));
        var (mine, other, wall) = (Mine(game), Mine(game, "Other"), Foe(game, "Wall", toughness: 9));
        Equip(game, Play(game, card, cost), equip, mine);
        Assert.Equal((size, menace), (PT(game, mine), Has(game, mine, "Menace")));
        Hit(game, mine, P1, 1, false);
        Assert.Equal("", Made(game));
        Fight(game, [mine, other], (wall, other));
        Assert.Equal((Of(1, Treasure), 16), (Made(game), Life(game, P1)));
    }

    [Fact]
    public void Rapacious_Guest_collects_eats_and_costs_life_as_it_leaves()
    {
        var game = Start();
        var guest = Play(game, "Rapacious Guest", "{2}{B}");
        var friend = Mine(game);
        Assert.True(Has(game, guest, "Menace"));
        Fight(game, [guest, friend]);
        Assert.Equal((Of(1, Food), 16), (Made(game), Life(game, P1)));
        Pay(game, First(game, "Food"), "{2}{T}");
        Assert.Equal((23, "3/3"), (Life(game), PT(game, guest)));
        game.MoveToZone(guest, Zone.Hand);
        Settle(game);
        Assert.Equal((13, 23), (Life(game, P1), Life(game)));
    }

    [Fact]
    public void Prosperous_Thief_sneaks_in_and_steals_one_Treasure_for_all()
    {
        var game = Start(new Do("Bear|Rogue"));
        var (bear, rogue, thief) = (Some(game, "Bear"), Some(game, "Rogue"), Held(game, "Prosperous Thief"));
        Combat(game, Step.BeginCombat, [bear, rogue]);
        Combat(game, Step.DeclareAttackers, [bear, rogue]);
        Assert.False(Offered(game, thief, "{1}{U}", "ninjutsu"));
        Combat(game, Step.DeclareBlockers, [bear, rogue]);
        Pay(game, thief, "{1}{U}", "ninjutsu");
        Assert.Equal((Zone.Hand, true), (In(game, bear), Tapped(game, thief)));
        Combat(game, Step.CombatDamage, [thief, rogue]);
        Assert.Equal((15, Of(1, Treasure)), (Life(game, P1), Made(game)));
    }

    [Fact]
    public void Prosperous_Thief_looks_for_Ninjas_and_Rogues_only()
    {
        var game = Start();
        Play(game, "Prosperous Thief", "{2}{U}");
        Fight(game, [Mine(game)]);
        Assert.Equal((18, ""), (Life(game, P1), Made(game)));
    }

    [Fact]
    public void Bilbo_has_the_Ring_tempt_you_coming_and_going_and_steals_Treasure()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var bilbo = Play(game, "Bilbo, Retired Burglar", "{1}{U}{R}");
        Assert.Equal((1, mine), (game.P0().RingTempted, game.P0().RingBearer.Value));
        Fight(game, [mine, bilbo]);
        Assert.Equal((Of(1, Treasure), 17), (Made(game), Life(game, P1)));
        game.MoveToZone(bilbo, Zone.Hand);
        Settle(game);
        Assert.Equal((2, 0), (game.P0().RingTempted, game.P1().RingTempted));
    }

    [Theory]
    [InlineData("Bear", 1)]
    [InlineData("token Bear", 1)]
    [InlineData("P1 Bear", 0)]
    [InlineData("Pitiless Plunderer", 0)]
    public void Pitiless_Plunderer_makes_Treasure_of_another_creatures_death(string what, int made)
    {
        var game = Start();
        var plunderer = Play(game, "Pitiless Plunderer", "{3}{B}");
        Dies(game, what == "Pitiless Plunderer" ? plunderer : Some(game, what));
        Assert.Equal((Of(made, Treasure), ""), (Made(game), Made(game, P1)));
    }

    [Theory]
    [InlineData("Shatter", 2)]
    [InlineData("Boomerang", 1)]
    public void Prized_Statue_and_Nimblewright_Schematic_pay_entering_and_dying(string spell, int made)
    {
        foreach (var (card, what) in new[] { ("Prized Statue", Treasure), ("Nimblewright Schematic", "1/1 Colorless Artifact Creature Construct") })
        {
            var game = Start(new Do(card));
            Play(game, card, "{2}");
            Assert.Equal(Of(1, what), Made(game));
            Cast(game, spell);
            Assert.Equal((Of(made, what), 0), (Made(game), On(game, card)));
        }
    }

    [Theory]
    [InlineData("Brandywine Farmer", "{2}{G}", "Murder", 2)]
    [InlineData("Brandywine Farmer", "{2}{G}", "Unsummon", 2)]
    [InlineData("City Pigeon", "{W}", "Murder", 1)]
    [InlineData("City Pigeon", "{W}", "Unsummon", 1)]
    public void Brandywine_Farmer_and_City_Pigeon_leave_Food(string card, string cost, string spell, int made)
    {
        var game = Start(new Do(card));
        var it = Play(game, card, cost);
        Assert.Equal((Of(made - 1, Food), "1/1", card == "City Pigeon"), (Made(game), PT(game, it), Has(game, it, "Flying")));
        Cast(game, spell);
        Assert.Equal((Of(made, Food), 0), (Made(game), On(game, card)));
    }

    [Theory]
    [InlineData("Gingerbread Cabin", "Forest", 3, "G", "Colorless Artifact Food")]
    [InlineData("Gingerbread Cabin", "Forest", 2, "G", "")]
    [InlineData("Dwarven Mine", "Mountain", 3, "R", "1/1 Red Creature Dwarf")]
    [InlineData("Dwarven Mine", "Mountain", 2, "R", "")]
    public void Gingerbread_Cabin_and_Dwarven_Mine_pay_when_they_enter_untapped(string card, string basic, int others, string color, string made)
    {
        var game = Start();
        for (var i = 0; i < 3; i++)
            Put(game, basic, i < others ? P0 : P1);
        Put(game, "Island");
        var land = PlayLand(game, card);
        Assert.Equal((made == "", Of(made == "" ? 0 : 1, made)), (Tapped(game, land), Made(game)));
        Assert.Equal(color, TapsFor(game, land));
    }

    [Theory]
    [InlineData("Gingerbread Cabin", "Forest")]
    [InlineData("Dwarven Mine", "Mountain")]
    public void Gingerbread_Cabin_and_Dwarven_Mine_find_nothing_when_put_down_tapped(string card, string basic)
    {
        var game = Start(new Do(card + "|Plains", few: true));
        for (var i = 0; i < 3; i++)
            Put(game, basic);
        Top(game, card);
        Put(game, "Plains");
        Cast(game, "Scapeshift");
        var land = game.State.Battlefield.Single(x => x.Card.Name == card).Id;
        Assert.Equal((true, ""), (Tapped(game, land), Made(game)));
    }

    [Theory]
    [InlineData("Bear", 1)]
    [InlineData("token Bear", 0)]
    [InlineData("P1 Bear", 0)]
    public void Splinter_makes_a_Mutagen_as_nontoken_creatures_leave(string what, int made)
    {
        var game = Start(new Do("Mine"));
        var splinter = Play(game, "Splinter, the Mentor", "{1}{B}");
        var (other, mine) = (Some(game, what), Mine(game));
        Assert.True(Has(game, splinter, "Menace"));
        game.MoveToZone(other, Zone.Exile);
        Settle(game);
        Assert.Equal((Of(made, Mutagen), ""), (Made(game), Made(game, P1)));
        game.MoveToZone(splinter, Zone.Hand);
        Settle(game);
        Assert.Equal(made + 1, On(game, "Mutagen"));
        var mutagen = First(game, "Mutagen");
        OnlyAsASorcery(game, mutagen, "{1}{T}");
        Pay(game, mutagen, "{1}{T}");
        Assert.Equal((1, made), (Counters(game, mine), On(game, "Mutagen")));
    }

    [Fact]
    public void Luke_Cage_is_paid_at_each_of_your_combats()
    {
        var game = Start();
        var luke = Play(game, "Luke Cage, Hero for Hire", "{2}{R}{R}");
        Fight(game, [luke]);
        Assert.Equal((Of(1, Treasure), 16, true), (Made(game), Life(game, P1), Has(game, luke, "Trample")));
        Next(game, P1, Step.BeginCombat);
        Assert.Equal(Of(1, Treasure), Made(game) + Made(game, P1));
    }

    [Fact]
    public void Ninja_Pizza_makes_Food_in_the_second_main_phase_that_pays_for_spells()
    {
        var game = Start();
        Play(game, "Ninja Pizza", "{2}{G}");
        Assert.Equal("", Made(game));
        Begin(game, Step.Main2);
        Assert.Equal(Of(1, Food), Made(game));
        var card = Put(game, Creature("Mine", cost: "{U}"), P0, Zone.Hand);
        Spend(game, card, "");
        Assert.Equal(("", Zone.Battlefield), (Made(game), In(game, card)));
        Next(game, P1, Step.Main2);
        Assert.Equal("", Made(game) + Made(game, P1));
    }

    [Theory]
    [InlineData(4, 4, 1)]
    [InlineData(4, 1, 1)]
    [InlineData(3, 3, 0)]
    public void Jolene_finds_Treasure_attacking_with_the_strong_and_throws_it(int one, int two, int made)
    {
        var game = Start(new Do("P1|Treasure"));
        var jolene = Play(game, "Jolene, Plundering Pugilist", "{1}{R}{G}");
        Assert.False(Offered(game, jolene, "{1}{R}"));
        Fight(game, [Mine(game, "One", power: one), Mine(game, "Two", power: two)]);
        Assert.Equal((Of(made, Treasure), 20 - one - two, "4/2"), (Made(game), Life(game, P1), PT(game, jolene)));
        if (made == 0)
            return;
        Pay(game, jolene, "{1}{R}");
        Assert.Equal(("", 19 - one - two), (Made(game), Life(game, P1)));
    }

    [Fact]
    public void Gleaming_Splendor_pays_for_an_opponents_second_card_a_turn()
    {
        var game = Start(new Do("P0|P1"));
        var splendor = Play(game, "Gleaming Splendor", "{1}{W}");
        Cast(game, "Divination");
        Assert.Equal((2, ""), (Hand(game), Made(game)));
        Pay(game, splendor, "{2}{W}");
        Assert.Equal((3, 1, ""), (Hand(game), Hand(game, P1), Made(game)));
        Pay(game, splendor, "{2}{W}");
        Assert.Equal((4, 2, Of(1, Treasure), ""), (Hand(game), Hand(game, P1), Made(game), Made(game, P1)));
        game.Emit(new Tapped(First(game, "Treasure")));
        Pay(game, splendor, "{2}{W}");
        Assert.Equal((3, Of(1, Treasure + ", tapped")), (Hand(game, P1), Made(game)));
        Next(game, P1);
        Theirs(game, "Divination");
        Assert.Equal(2, On(game, "Treasure"));
    }

    [Theory]
    [InlineData("Monologue Tax", "{2}{W}", "Colorless Artifact Treasure")]
    [InlineData("Howling Moon", "{2}{G}", "2/2 Green Creature Wolf")]
    public void Monologue_Tax_and_Howling_Moon_answer_an_opponents_second_spell_each_turn(string card, string cost, string made)
    {
        var game = Start(new Do("P1"), new Do("P0"));
        Play(game, card, cost);
        Cast(game, "Shock");
        Cast(game, "Shock");
        Theirs(game, "Shock");
        Assert.Equal("", Made(game));
        Theirs(game, "Shock");
        Assert.Equal((Of(1, made), ""), (Made(game), Made(game, P1)));
        Theirs(game, "Shock");
        Next(game, P1);
        Theirs(game, "Shock");
        Assert.Equal(Of(1, made), Made(game));
        Theirs(game, "Divination");
        Assert.Equal(Of(2, made), Made(game));
    }

    [Theory]
    [InlineData("Wolf", "4/4")]
    [InlineData("Werewolf", "4/4")]
    [InlineData("Bear", "2/2")]
    public void Howling_Moon_strengthens_a_Wolf_in_your_combat(string type, string size)
    {
        var game = Start(new Do(type));
        Put(game, "Howling Moon");
        var it = Some(game, type);
        Begin(game, Step.BeginCombat);
        Assert.Equal(size, PT(game, it));
        Next(game, P1, Step.BeginCombat);
        Assert.Equal("2/2", PT(game, it));
    }

    [Theory]
    [InlineData("Mona Lisa, Ever Adaptable", "{3}{G}", "4/4", "Test Bear|Ornithopter", "Shock|Divination")]
    [InlineData("April O'Neil, Human Element", "{3}{U}", "2/5", "Shock|Divination|Ornithopter", "Test Bear|Glorious Anthem")]
    public void Mona_Lisa_and_April_ONeil_make_a_Mutagen_for_any_players_spell(string card, string cost, string size, string yes, string no)
    {
        var game = Start(new Do("P1"), new Do("P0"));
        Assert.Equal(size, PT(game, Play(game, card, cost)));
        CardDefinition Spell(string name) => name == "Test Bear" ? Bear : Named(name);
        foreach (var spell in no.Split('|'))
            Cast(game, Spell(spell));
        Assert.Equal("", Made(game));
        foreach (var spell in yes.Split('|'))
            Cast(game, Spell(spell));
        var made = yes.Split('|').Length;
        Assert.Equal(Of(made, Mutagen), Made(game));
        Next(game, P1);
        foreach (var spell in no.Split('|').Concat(yes.Split('|')))
            Cast(game, Spell(spell), P1);
        Assert.Equal((Of(2 * made, Mutagen), ""), (Made(game), Made(game, P1)));
    }

    [Theory]
    [InlineData("{4}{G}", 0, 1)]
    [InlineData("{3}{G}", 0, 0)]
    [InlineData("{6}", 0, 1)]
    [InlineData("{4}{G}", 1, 0)]
    public void Skybeast_Tracker_finds_Food_as_you_cast_a_dear_spell(string cost, int who, int made)
    {
        var game = Start();
        Assert.True(Has(game, Play(game, "Skybeast Tracker", "{3}{G}"), "Reach"));
        if (who == 1)
            Next(game, P1);
        Cast(game, Creature("Big", cost: cost), new PlayerId(who));
        Assert.Equal((Of(made, Food), ""), (Made(game), Made(game, P1)));
    }

    [Theory]
    [InlineData(3, 0)]
    [InlineData(4, 1)]
    public void Skybeast_Tracker_counts_x(int x, int made)
    {
        var game = Start(new Do("P1", number: x));
        Put(game, "Skybeast Tracker");
        Cast(game, "Blaze");
        Assert.Equal((20 - x, Of(made, Food)), (Life(game, P1), Made(game)));
    }

    [Theory]
    [InlineData("Island", 1)]
    [InlineData("Smuggler's Copter", 1)]
    [InlineData("Skyship Buccaneer", 1)]
    [InlineData("Forest", 0)]
    [InlineData("Ornithopter", 0)]
    public void Mary_Read_and_Anne_Bonny_find_Treasure_discarding_Islands_Pirates_and_Vehicles(string card, int made)
    {
        var game = Start(new Do(card));
        var it = Cast(game, "Mary Read and Anne Bonny");
        var (held, kept) = (Held(game, card), Top(game, "Opt"));
        Assert.True(Has(game, it, "Haste"));
        Pay(game, it, "{T}");
        Assert.Equal((Zone.Graveyard, Zone.Hand, Of(made, Treasure + ", tapped")), (In(game, held), In(game, kept), Made(game)));
        Dies(game, Put(game, card));
        Assert.Equal(made, Tokens(game).Count);
    }

    [Fact]
    public void Mary_Read_and_Anne_Bonny_pay_for_each_card_discarded_and_only_yours()
    {
        var game = Start(new Do("Island"), new Do("Island"));
        Spend(game, "Mary Read and Anne Bonny", "{1}{U}{R}");
        Held(game, "Island", P1);
        Theirs(game, "Thrill of Possibility");
        Assert.Equal("", Made(game) + Made(game, P1));
        Held(game, "Island");
        Held(game, "Island");
        Cast(game, "Careful Study");
        Assert.Equal(Of(2, Treasure + ", tapped"), Made(game));
    }

    [Fact]
    public void Urza_makes_one_Powerstone_a_turn_for_discarded_artifacts()
    {
        var game = Start(new Do("Ornithopter"), new Do("Ornithopter"));
        var urza = Play(game, "Urza, Powerstone Prodigy", "{2}{U}");
        Assert.True(Has(game, urza, "Vigilance"));
        Held(game, "Forest");
        Top(game, "Plains");
        Pay(game, urza, "{1}{T}");
        Held(game, "Ornithopter", P1);
        Theirs(game, "Thrill of Possibility");
        Assert.Equal((1, ""), (Hand(game), Made(game)));
        Held(game, "Ornithopter");
        Held(game, "Ornithopter");
        Cast(game, "Careful Study");
        Assert.Equal(Of(1, Powerstone + ", tapped"), Made(game));
        Held(game, "Ornithopter");
        Ready(game, urza);
        Pay(game, urza, "{1}{T}");
        Assert.Equal((Of(1, Powerstone + ", tapped"), 3), (Made(game), game.P0().Graveyard.Count(x => game.State.Object(x).Card.Name == "Ornithopter")));
        Next(game, P1);
        Held(game, "Ornithopter");
        Ready(game, urza);
        Pay(game, urza, "{1}{T}");
        Assert.Equal(2, Tokens(game).Count);
    }

    [Fact]
    public void Nuka_Cola_Vending_Machine_makes_Food_and_Treasure_of_Food()
    {
        var game = Start();
        var machine = Play(game, "Nuka-Cola Vending Machine", "{3}");
        Pay(game, machine, "{1}{T}");
        Assert.Equal(Of(1, Food), Made(game));
        Pay(game, First(game, "Food"), "{2}{T}");
        Assert.Equal((23, Of(1, Treasure + ", tapped")), (Life(game), Made(game)));
        Ready(game, First(game, "Treasure"));
        Spend(game, Put(game, Creature("Mine", cost: "{U}"), P0, Zone.Hand), "");
        Assert.Equal("", Made(game));
    }

    [Fact]
    public void Ognis_finds_Treasure_for_each_hasty_attacker()
    {
        var game = Start();
        var ognis = Cast(game, "Ognis, the Dragon's Lash");
        var (bear, hasty) = (Mine(game), Put(game, "Raging Goblin"));
        Assert.True(Has(game, ognis, "Haste"));
        Fight(game, [ognis, bear, hasty]);
        Assert.Equal((Of(2, Treasure + ", tapped"), ""), (Made(game), Made(game, P1)));
    }

    [Theory]
    [InlineData("{1}{B}{R}{G}", true)]
    [InlineData("{1}{R}{R}{R}", true)]
    [InlineData("{1}{B}{G}{G}", false)]
    public void Ognis_has_hybrid_mana_in_its_cost(string mana, bool castable)
    {
        var game = Start();
        Assert.Equal(castable, Open(game, Held(game, "Ognis, the Dragon's Lash"), mana));
    }

    [Fact]
    public void Village_Pillagers_wither_and_loot_those_that_die_with_a_counter()
    {
        const string loot = Treasure + ", tapped";
        var game = Start();
        var (small, big, mine) = (Foe(game, "Small", power: 1, toughness: 1), Foe(game, "Big", power: 4, toughness: 4), Mine(game));
        var pillagers = Play(game, "Village Pillagers", "{3}{R}{R}");
        Assert.Equal((Zone.Graveyard, "3/3", "2/2", Of(1, loot), true), (In(game, small), PT(game, big), PT(game, mine), Made(game), Has(game, pillagers, "Wither")));
        Dies(game, Foe(game, "Clean"));
        Count(game, mine, "+1/+1", 1);
        Dies(game, mine);
        Assert.Equal(Of(1, loot), Made(game));
        Dies(game, big);
        var charged = Foe(game, "Charged");
        Count(game, charged, "charge", 1);
        Dies(game, charged);
        Assert.Equal((Of(3, loot), ""), (Made(game), Made(game, P1)));
    }

    [Fact]
    public void Powerstone_Engineer_leaves_a_Powerstone_for_artifacts_only()
    {
        var game = Start(new Do("Powerstone Engineer"));
        Play(game, "Powerstone Engineer", "{1}{W}");
        Cast(game, "Murder");
        Assert.Equal(Of(1, Powerstone + ", tapped"), Made(game));
        Ready(game, First(game, "Powerstone"));
        Assert.Equal((false, true), (Castable(game, Put(game, Creature("Mine", cost: "{1}"), P0, Zone.Hand), ""), Castable(game, Put(game, Thing("Box", "{1}", "Artifact"), P0, Zone.Hand), "")));
        Assert.True(Offered(game, Put(game, "Nuka-Cola Vending Machine"), ""));
    }

    [Fact]
    public void Sarinth_Greatwurm_makes_a_Powerstone_for_every_land()
    {
        var game = Start();
        var wurm = Play(game, "Sarinth Greatwurm", "{4}{R}{G}");
        Enter(game, "Forest");
        Enter(game, "Plains", P1);
        Enter(game, "Ornithopter");
        Assert.Equal((Of(2, Powerstone + ", tapped"), "", "7/6", true), (Made(game), Made(game, P1), PT(game, wurm), Has(game, wurm, "Trample")));
    }

    [Theory]
    [InlineData("Ornithopter", 0, Zone.Graveyard, 1)]
    [InlineData("Ornithopter", 0, Zone.Exile, 1)]
    [InlineData("Ornithopter", 0, Zone.Hand, 0)]
    [InlineData("Ornithopter", 1, Zone.Graveyard, 0)]
    [InlineData("token", 0, Zone.Graveyard, 0)]
    [InlineData("itself", 0, Zone.Exile, 1)]
    [InlineData("itself", 0, Zone.Graveyard, 1)]
    public void Slagstone_Refinery_makes_a_Powerstone_of_lost_artifacts(string what, int whose, Zone to, int made)
    {
        var game = Start();
        var refinery = Play(game, "Slagstone Refinery", "{4}");
        var lost = what == "itself" ? refinery : Put(game, what == "token" ? Thing("Token", "{1}", "Artifact") with { IsToken = true } : Named(what), new PlayerId(whose));
        game.MoveToZone(lost, to);
        Settle(game);
        Assert.Equal((Of(made, Powerstone + ", tapped"), ""), (Made(game), Made(game, P1)));
    }

    [Fact]
    public void Slagstone_Refinery_sees_all_that_is_destroyed_with_it()
    {
        var game = Start();
        Put(game, "Slagstone Refinery");
        Put(game, "Ornithopter");
        Put(game, "Bonesplitter");
        Cast(game, "Shatterstorm");
        Assert.Equal(Of(3, Powerstone + ", tapped"), Made(game));
    }

    // ---- Tokens that enter tapped ----

    [Theory]
    [InlineData("Gravpack Monoist", "{2}{B}", "2/1", "Flying", "1 2/2 Colorless Artifact Creature Robot, tapped")]
    [InlineData("Girder Goons", "{4}{B}", "4/4", "", "1 2/2 Black Creature Rogue, tapped")]
    public void Gravpack_Monoist_and_Girder_Goons_leave_a_tapped_creature(string card, string cost, string size, string keyword, string made)
    {
        var game = Start(new Do(card));
        var it = Play(game, card, cost);
        Assert.Equal((size, true), (PT(game, it), keyword == "" || Has(game, it, keyword)));
        Cast(game, "Murder");
        Assert.Equal((made, 0), (Made(game), Hand(game)));
        var second = Put(game, card);
        game.MoveToZone(second, Zone.Exile);
        Settle(game);
        Assert.Equal(1, Tokens(game).Count(x => x.Tapped));
    }

    [Theory]
    [InlineData("Girder Goons", "{3}{B}", "1 2/2 Black Creature Rogue, tapped")]
    [InlineData("Caldaia Guardian", "{2}{G}", "2 1/1 White Green Creature Citizen")]
    public void Girder_Goons_and_Caldaia_Guardian_blitz(string card, string cost, string made)
    {
        var game = Start();
        var it = Spend(game, card, cost, -22);
        Assert.True(Has(game, it, "Haste"));
        Fight(game, [it]);
        Assert.Equal((16, ""), (Life(game, P1), Made(game)));
        Begin(game, Step.End);
        Assert.Equal((Zone.Graveyard, made, 1), (In(game, it), Made(game), Hand(game)));
    }

    [Theory]
    [InlineData("Foe", true, 1, 0)]
    [InlineData("Token Bear", true, 0, 1)]
    [InlineData("Foe", false, 0, 1)]
    public void Overseer_of_the_Damned_may_destroy_and_raises_opponents_nontoken_dead(string target, bool yes, int made, int left)
    {
        const string zombie = "2/2 Black Creature Zombie, tapped";
        var game = Start(new Do(target, yes: yes));
        Foe(game);
        Token(game, of: P1);
        var mine = Mine(game);
        var overseer = Play(game, "Overseer of the Damned", "{5}{B}{B}");
        Assert.Equal((Of(made, zombie), true, left), (Made(game), Has(game, overseer, "Flying"), On(game, "Foe", P1)));
        Assert.Equal(target == "Foe" ? 1 : 0, On(game, "Token Bear", P1));
        Dies(game, mine);
        Assert.Equal(Of(made, zombie), Made(game));
        Dies(game, Foe(game, "Another"));
        Assert.Equal((Of(made + 1, zombie), ""), (Made(game), Made(game, P1)));
    }

    [Theory]
    [InlineData("Human", 2)]
    [InlineData("token Human", 2)]
    [InlineData("Bear", 1)]
    [InlineData("P1 Human", 1)]
    public void Xathrid_Necromancer_raises_each_of_your_Humans(string other, int made)
    {
        var game = Start();
        var it = Play(game, "Xathrid Necromancer", "{2}{B}");
        Some(game, other);
        Assert.Equal("2/2", PT(game, it));
        Cast(game, "Day of Judgment");
        Assert.Equal((Of(made, "2/2 Black Creature Zombie, tapped"), ""), (Made(game), Made(game, P1)));
    }

    static void TurnUp(Game game, ObjectId card, string mana, string less)
    {
        bool Can(string with)
        {
            Pool(game, with);
            game.Emit(new PriorityGiven(P0));
            return game.LegalActions(P0).OfType<TurnFaceUp>().Any(x => x.Permanent == card);
        }
        Assert.Equal((false, true), (Can(less), Can(mana)));
        game.Take(game.LegalActions(P0).OfType<TurnFaceUp>().First(x => x.Permanent == card), P0);
        Assert.Equal(0, game.P0().Pool.Total);
        Settle(game);
        Assert.False(game.State.Object(card).FaceDown);
    }

    [Theory]
    [InlineData("Dog Walker", "{R}{W}", "{R}{G}", "3/1", "2 1/1 White Creature Dog, tapped", 0)]
    [InlineData("Ponyback Brigade", "{2}{R}{W}{B}", "{2}{R}{W}{R}", "2/2", "3 1/1 Red Creature Goblin", 1)]
    [InlineData("Thelonite Hermit", "{3}{G}{G}", "{4}{G}", "1/1", "4 2/2 Green Creature Saproling", 0)]
    public void Dog_Walker_Ponyback_Brigade_and_Thelonite_Hermit_show_their_face(string card, string mana, string less, string size, string made, int cast)
    {
        var game = Start();
        var it = Spend(game, card, "{3}", -3);
        Assert.Equal(("2/2 Colorless Creature", "", card == "Dog Walker"), (Looks(game, it), Made(game), Has(game, it, "Ward")));
        TurnUp(game, it, mana, less);
        Assert.Equal((size, made), (PT(game, it), Made(game)));
        game = Start();
        it = Cast(game, card);
        Assert.Equal((cast == 1 ? made : "", card == "Dog Walker"), (Made(game), Has(game, it, "Vigilance")));
    }

    [Theory]
    [InlineData("Dog Walker", "{R}{W}", "{R}{R}")]
    [InlineData("Ponyback Brigade", "{3}{R}{W}{B}", "{3}{R}{W}{W}")]
    [InlineData("Thelonite Hermit", "{3}{G}", "{4}")]
    public void Dog_Walker_Ponyback_Brigade_and_Thelonite_Hermit_are_cast_face_up_too(string card, string mana, string less)
    {
        var game = Start();
        var it = Held(game, card);
        Assert.Equal((true, false), (Open(game, it, mana), Open(game, it, less)));
    }

    [Fact]
    public void Tormod_raises_one_Zombie_each_time_cards_leave_your_graveyard()
    {
        const string zombie = "2/2 Black Creature Zombie, tapped";
        var game = Start(new Do("P0|Opt"));
        Play(game, "Tormod, the Desecrator", "{3}{B}");
        Dead(game, Named("Opt"));
        Dead(game, Named("Shock"), P1);
        Cast(game, "Regrowth");
        Assert.Equal((Of(1, zombie), 1), (Made(game), Hand(game)));
        Dead(game, Named("Opt"));
        Dead(game, Bear);
        Use(game, Put(game, "Tormod's Crypt"));
        Assert.Equal((Of(2, zombie), 0), (Made(game), game.P0().Graveyard.Count));
        game.MoveToZone(game.P1().Graveyard[0], Zone.Exile);
        Settle(game);
        Assert.Equal((Of(2, zombie), ""), (Made(game), Made(game, P1)));
    }

    [Fact]
    public void Gisa_raises_two_Zombies_for_one_crime_a_turn()
    {
        const string zombies = "2 3/3 Blue Black Creature Rogue Zombie, Menace, tapped";
        var game = Start(new Do("P0|P1|Opt"), new Do("P0"));
        Play(game, "Gisa, the Hellraiser", "{3}{B}{B}");
        var (skeleton, bear, theirs) = (Mine(game, "Skeleton", "Skeleton"), Mine(game), Foe(game, "Zombie", "Zombie"));
        Assert.Equal(("3/3", true, "2/2", "2/2"), (PT(game, skeleton), Has(game, skeleton, "Menace"), PT(game, bear), PT(game, theirs)));
        Cast(game, "Shock");
        Theirs(game, "Shock");
        Assert.Equal((16, ""), (Life(game), Made(game)));
        Dead(game, Named("Opt"), P1);
        Cast(game, "Cremate");
        Assert.Equal((zombies, "", 1), (Made(game), Made(game, P1), Hand(game)));
        Dead(game, Named("Opt"), P1);
        Cast(game, "Cremate");
        Assert.Equal((zombies, 0), (Made(game), game.P1().Graveyard.Count(x => game.State.Object(x).Card.Name == "Opt")));
        Next(game, P1);
        Dead(game, Named("Opt"), P1);
        Cast(game, "Cremate");
        Assert.Equal(4, Tokens(game).Count);
    }

    [Theory]
    [InlineData(4, Zone.Graveyard, 18)]
    [InlineData(1, Zone.Battlefield, 20)]
    public void Gisa_is_warded_with_two_mana_and_two_life(int each, Zone end, int life)
    {
        var game = Start(second: new Do("Gisa, the Hellraiser"));
        var gisa = Put(game, "Gisa, the Hellraiser");
        Cast(game, "Murder", P1, settle: false, each: each == 1 ? 2 : 4);
        if (each == 1)
            Pool(game, "{1}", P1);
        Settle(game);
        Assert.Equal((end, life), (In(game, gisa), Life(game, P1)));
    }

    // ---- Discarded, or a part of something ----

    [Fact]
    public void Dying_to_Serve_raises_one_tapped_Zombie_a_turn_as_you_discard()
    {
        const string zombie = "2/2 Black Creature Zombie, tapped";
        var game = Start();
        Play(game, "Dying to Serve", "{2}{B}");
        Held(game, "Forest", P1);
        Theirs(game, "Thrill of Possibility");
        Assert.Equal("", Made(game) + Made(game, P1));
        Cast(game, "Careful Study");
        Assert.Equal(Of(1, zombie), Made(game));
        Cast(game, "Careful Study");
        Assert.Equal(Of(1, zombie), Made(game));
        Next(game, P1);
        Held(game, "Forest");
        Cast(game, "Thrill of Possibility");
        Assert.Equal(Of(2, zombie), Made(game));
    }

    [Theory]
    [InlineData(1, 4)]
    [InlineData(0, 0)]
    public void Metrognome_is_four_Gnomes_when_an_opponent_makes_you_discard_it(int who, int made)
    {
        const string gnome = "1/1 Colorless Artifact Creature Gnome";
        var game = Start(new Do("P0|Metrognome"), new Do("P0"));
        Held(game, "Metrognome");
        Held(game, "Forest");
        if (who == 1)
            Next(game, P1);
        Cast(game, "Mind Rot", new PlayerId(who));
        Assert.Equal((0, Of(made, gnome), ""), (Hand(game), Made(game), Made(game, P1)));
        Next(game, P0);
        var metrognome = Play(game, "Metrognome", "{4}");
        Assert.Equal(made, Tokens(game).Count);
        Pay(game, metrognome, "{4}{T}");
        Assert.Equal(Of(made + 1, gnome), Made(game));
    }

    [Fact]
    public void Skystrike_Officer_makes_Soldiers_and_taps_three_for_a_card()
    {
        var game = Start();
        var officer = Play(game, "Skystrike Officer", "{2}{U}");
        var (one, bear) = (Mine(game, "Private", "Soldier"), Mine(game));
        Fight(game, [officer]);
        Assert.Equal(("1 1/1 Colorless Artifact Creature Soldier", 18, true), (Made(game), Life(game, P1), Has(game, officer, "Flying")));
        Assert.False(Offered(game, officer));
        Ready(game, officer);
        Pay(game, officer);
        Assert.Equal((1, true, true, true, false), (Hand(game), Tapped(game, one), Tapped(game, officer), Tokens(game)[0].Tapped, Tapped(game, bear)));
    }

    [Theory]
    [InlineData("Soldier", 1)]
    [InlineData("token Soldier", 0)]
    [InlineData("P1 Soldier", 0)]
    [InlineData("Bear", 0)]
    public void Siege_Veteran_drills_a_creature_and_replaces_dead_Soldiers(string what, int made)
    {
        var game = Start(new Do("Siege Veteran"));
        var veteran = Play(game, "Siege Veteran", "{2}{W}");
        var other = Some(game, what);
        Begin(game, Step.BeginCombat);
        Assert.Equal((1, 0), (Counters(game, veteran), Counters(game, other)));
        Next(game, P1, Step.BeginCombat);
        Assert.Equal("3/3", PT(game, veteran));
        Dies(game, other);
        Assert.Equal((Of(made, "1/1 Colorless Artifact Creature Soldier"), ""), (Made(game), Made(game, P1)));
        Dies(game, veteran);
        Assert.Equal(made, Tokens(game).Count);
    }

    [Theory]
    [InlineData("Artifact", 0, false, 1)]
    [InlineData("Artifact", 0, true, 0)]
    [InlineData("Artifact", 1, false, 0)]
    [InlineData("Enchantment", 0, false, 0)]
    public void Sly_Requisitioner_and_Farid_make_something_of_lost_artifacts(string type, int whose, bool token, int made)
    {
        foreach (var (card, cost, what) in new[] { ("Sly Requisitioner", "{4}{B}", "1/1 Colorless Artifact Creature Servo"), ("Farid, Enterprising Salvager", "{2}{R}", "Colorless Artifact") })
        {
            var game = Start();
            Play(game, card, cost);
            var lost = Put(game, Thing("Token", "{1}", type) with { IsToken = token }, new PlayerId(whose));
            Dies(game, lost);
            Assert.Equal((Of(made, what), ""), (Made(game), Made(game, P1)));
            if (card[0] == 'F')
                Assert.Equal(made, On(game, "Scrap"));
            game.MoveToZone(Put(game, "Ornithopter"), Zone.Exile);
            Settle(game);
            Assert.Equal(made, Tokens(game).Count(x => x.Card.Name != "Token"));
        }
    }

    [Fact]
    public void Sly_Requisitioner_improvises()
    {
        var game = Start();
        var it = Held(game, "Sly Requisitioner");
        var artifacts = new[] { Put(game, "Ornithopter"), Put(game, "Bonesplitter"), Put(game, "Prized Statue") };
        Assert.Equal((false, false), (Open(game, it, "{B}"), Open(game, it, "{2}")));
        Spend(game, it, "{1}{B}");
        Assert.All(artifacts, x => Assert.True(Tapped(game, x)));
        Assert.Equal("2/2", PT(game, it));
    }

    [Theory]
    [InlineData("counter")]
    [InlineData("goad")]
    [InlineData("discard")]
    public void Farid_sacrifices_an_artifact_for_one_of_three(string mode)
    {
        var game = Start(new Do("Foe|Ornithopter|Opt", says: mode));
        var farid = Put(game, "Farid, Enterprising Salvager");
        Assert.False(Offered(game, farid, "{1}{R}"));
        var (foe, other, opt, library) = (Foe(game), Mine(game, "Other"), Held(game, "Opt"), Library(game));
        Put(game, "Ornithopter");
        Pay(game, farid, "{1}{R}");
        Assert.Equal((0, 1), (On(game, "Ornithopter"), On(game, "Scrap")));
        Assert.Equal(mode == "counter" ? (1, true) : (0, false), (Counters(game, farid), Has(game, farid, "Menace")));
        Assert.Equal(mode == "discard" ? (Zone.Graveyard, 1, library - 1) : (Zone.Hand, 1, library), (In(game, opt), Hand(game), Library(game)));
        Next(game, P1);
        Assert.Equal((mode == "counter" ? "4/4" : "3/3", false), (PT(game, farid), Has(game, farid, "Menace")));
        Fight(game, []);
        Assert.Equal((mode == "goad", false), (Tapped(game, foe), Tapped(game, other)));
    }

    [Fact]
    public void Go_Shintai_of_Lifes_Origin_returns_enchantments_and_makes_Shrines()
    {
        const string shrine = "1/1 Colorless Creature Enchantment Shrine";
        var game = Start(new Do("Shock|Glorious Anthem"));
        var shintai = Play(game, "Go-Shintai of Life's Origin", "{3}{G}");
        Assert.Equal((Of(1, shrine), "3/4"), (Made(game), PT(game, shintai)));
        var other = Enter(game, "Honden of Seeing Winds");
        Assert.Equal((Of(2, shrine), Zone.Battlefield), (Made(game), In(game, other)));
        Enter(game, "Honden of Cleansing Fire", P1);
        Put(game, Thing("Token Shrine", "{1}", "Enchantment") with { Subtypes = ["Shrine"], IsToken = true }, P0);
        Settle(game);
        Assert.Equal(Of(2, shrine), Made(game));
        Dead(game, Named("Shock"));
        var anthem = Dead(game, Named("Glorious Anthem"));
        Pay(game, shintai, "{W}{U}{B}{R}{G}{T}");
        Assert.Equal((Zone.Battlefield, "4/5"), (In(game, anthem), PT(game, shintai)));
    }

    [Fact]
    public void Staff_of_Titania_counts_Forests_and_makes_them()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        Put(game, "Forest");
        Put(game, "Island");
        Put(game, "Forest", P1);
        var staff = Put(game, "Staff of Titania", zone: Zone.Hand);
        foreach (var land in game.State.Battlefield.Where(x => x.Card.IsLand).ToList())
            game.Emit(new Tapped(land.Id));
        Spend(game, staff, "{2}");
        Equip(game, staff, "{3}", mine);
        Assert.Equal("3/3", PT(game, mine));
        Fight(game, [mine]);
        Assert.Equal(("1 1/1 Green Creature Land Dryad Forest", "4/4", 16), (Made(game), PT(game, mine), Life(game, P1)));
        var dryad = First(game, "Dryad");
        Assert.Equal("", TapsFor(game, dryad));
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal("G", TapsFor(game, dryad));
    }

    [Theory]
    [InlineData("Mine", 1)]
    [InlineData("Faramir, Field Commander", 0)]
    public void Faramir_makes_a_Soldier_when_another_bears_the_Ring(string bearer, int made)
    {
        var game = Start(new Do(bearer), new Do("Foe"));
        var (faramir, mine, foe) = (Play(game, "Faramir, Field Commander", "{3}{W}"), Mine(game), Foe(game));
        Cast(game, "Birthday Escape");
        Assert.Equal((bearer == "Mine" ? mine : faramir, Of(made, "1/1 White Creature Human Soldier")), (game.P0().RingBearer.Value, Made(game)));
        Next(game, P1);
        Cast(game, "Birthday Escape", P1);
        Assert.Equal((foe, made, 0), (game.P1().RingBearer.Value, Tokens(game).Count, Tokens(game, P1).Count));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    public void Faramir_draws_when_one_of_yours_died(int whose, int drawn)
    {
        var game = Start();
        Put(game, "Faramir, Field Commander");
        var (mine, foe) = (Mine(game), Foe(game));
        Dies(game, whose == 0 ? mine : foe);
        Begin(game, Step.End);
        Assert.Equal(drawn, Hand(game));
        Next(game, P1, Step.End);
        Assert.Equal(drawn, Hand(game));
    }

    [Theory]
    [InlineData("Grizzly", 1, 0, 0)]
    [InlineData("Forest", 0, 2, 0)]
    [InlineData("Shock", 0, 0, 1)]
    [InlineData("Dryad Arbor", 1, 2, 0)]
    public void Bone_Miser_profits_from_each_kind_of_card_discarded(string card, int zombies, int mana, int drawn)
    {
        var game = Start(new Do("P0"), new Do("P0"));
        Play(game, "Bone Miser", "{4}{B}");
        Next(game, P1);
        Put(game, card == "Grizzly" ? Creature("Grizzly") : Named(card), P0, Zone.Hand);
        Cast(game, "Mind Rot", P1);
        Assert.Equal((Of(zombies, "2/2 Black Creature Zombie"), mana, drawn), (Made(game), game.P0().Pool.Total, Hand(game)));
        Assert.Equal(mana, game.P0().Pool.Of(Color.Black));
    }

    // ---- Something becomes the target ----

    [Theory]
    [InlineData("Swarm Shambler", "Giant Growth", 1, 1)]
    [InlineData("Swarm Shambler", "Giant Growth", 0, 0)]
    [InlineData("Swarm Shambler", "Prodigal Sorcerer", 1, 0)]
    [InlineData("Counted", "Giant Growth", 1, 1)]
    [InlineData("Plain", "Giant Growth", 1, 0)]
    public void Swarm_Shambler_makes_an_Insect_when_a_spell_targets_a_creature_with_a_counter(string target, string with, int who, int made)
    {
        var game = Start(new Do(target), new Do(target));
        var shambler = Play(game, "Swarm Shambler", "{G}");
        Assert.Equal(("1/1", 1), (PT(game, shambler), Counters(game, shambler)));
        Count(game, Mine(game, "Counted"), "+1/+1", 2);
        Mine(game, "Plain");
        Pay(game, shambler, "{1}{T}");
        Assert.Equal("2/2", PT(game, shambler));
        if (with == "Giant Growth")
            Cast(game, with, new PlayerId(who));
        else
            Use(game, Put(game, with, P1), by: P1);
        Assert.Equal((Of(made, "1/1 Green Creature Insect"), ""), (Made(game), Made(game, P1)));
    }

    [Theory]
    [InlineData("Giant Growth", 1, 1)]
    [InlineData("Giant Growth", 0, 0)]
    [InlineData("Prodigal Sorcerer", 1, 1)]
    [InlineData("Prodigal Sorcerer", 0, 0)]
    public void Thorn_Lieutenant_calls_an_Elf_when_an_opponent_targets_it(string with, int who, int made)
    {
        var game = Start(new Do("Thorn Lieutenant"), new Do("Thorn Lieutenant"));
        var lieutenant = Play(game, "Thorn Lieutenant", "{1}{G}");
        if (with == "Giant Growth")
            Cast(game, with, new PlayerId(who));
        else
            Use(game, Put(game, with, new PlayerId(who)), by: new PlayerId(who));
        Assert.Equal((Of(made, "1/1 Green Creature Elf Warrior"), ""), (Made(game), Made(game, P1)));
        Pay(game, lieutenant, "{5}{G}");
        Assert.Equal(with == "Giant Growth" ? "9/10" : "6/7", PT(game, lieutenant));
        Next(game, P1);
        Assert.Equal("2/3", PT(game, lieutenant));
    }

    [Theory]
    [InlineData("Mine", 0, 1)]
    [InlineData("Foe", 0, 0)]
    [InlineData("Mine", 1, 0)]
    public void Siona_makes_a_Soldier_when_your_Aura_goes_on_your_creature(string on, int who, int made)
    {
        var game = Start(new Do(on), new Do(on));
        Put(game, "Siona, Captain of the Pyleas");
        Mine(game);
        Foe(game);
        if (who == 1)
            Next(game, P1);
        Cast(game, "Holy Strength", new PlayerId(who));
        Assert.Equal((Of(made, "1/1 White Creature Human Soldier"), ""), (Made(game), Made(game, P1)));
    }

    [Theory]
    [InlineData("Holy Strength", "Holy Strength")]
    [InlineData("Ornithopter", "")]
    public void Siona_finds_an_Aura_among_seven_cards(string card, string found)
    {
        var game = Start(new Do("Holy Strength|Pacifism"));
        var eighth = Top(game, "Pacifism");
        foreach (var _ in Enumerable.Range(0, 6))
            Top(game, "Forest");
        Top(game, card);
        var before = Library(game);
        Play(game, "Siona, Captain of the Pyleas", "{1}{G}{W}");
        Assert.Equal(found, string.Join("|", game.P0().Hand.Select(x => game.State.Object(x).Card.Name)));
        Assert.Equal((eighth, before - (found == "" ? 0 : 1)), (game.P0().Library[0], Library(game)));
    }

    [Fact]
    public void Siona_sees_an_Aura_moved_onto_your_creature()
    {
        var game = Start(new Do("Foe|Holy Strength|Mine"));
        Foe(game);
        var aura = Cast(game, "Holy Strength");
        Put(game, "Siona, Captain of the Pyleas");
        var mine = Mine(game);
        Cast(game, "Aura Graft");
        Assert.Equal((mine, 1), (game.State.Object(aura).AttachedTo.Value, Tokens(game).Count));
    }

    // ---- Blocked, or struck ----

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(2, 1)]
    public void Tin_Street_Cadet_calls_one_Goblin_when_blocked(int blockers, int made)
    {
        var game = Start();
        var cadet = Play(game, "Tin Street Cadet", "{R}");
        var foes = Enumerable.Range(0, blockers).Select(x => Foe(game, "Foe" + x)).ToArray();
        Fight(game, [cadet], [.. foes.Select(x => (x, cadet))]);
        Assert.Equal((Of(made, "1/1 Red Creature Goblin"), ""), (Made(game), Made(game, P1)));
        Assert.Equal(blockers == 0 ? 19 : 20, Life(game, P1));
    }

    [Fact]
    public void Boss_Uramon_has_shadow_and_makes_one_Rat_for_all_Ninjas_and_Rogues_that_hit()
    {
        var game = Start();
        var boss = Play(game, "Boss Uramon, Shadow's Reach", "{3}{B}");
        var (ninja, rogue, bear, wall) = (Mine(game, "Ninja", "Ninja"), Mine(game, "Rogue", "Rogue"), Mine(game), Foe(game, "Wall", toughness: 9));
        Assert.False(Has(game, ninja, "Deathtouch"));
        Combat(game, Step.BeginCombat, [boss, ninja, bear]);
        Combat(game, Step.DeclareAttackers, [boss, ninja, bear]);
        Assert.Equal((true, true, false, false), (Has(game, ninja, "Deathtouch"), Has(game, boss, "Deathtouch"), Has(game, bear, "Deathtouch"), Has(game, rogue, "Deathtouch")));
        Combat(game, Step.DeclareBlockers, [boss, ninja, bear], (wall, boss));
        Combat(game, Step.CombatDamage, [boss, ninja, bear]);
        Assert.Equal(("1 1/1 Black Creature Rat Rogue", 14, Zone.Battlefield), (Made(game), Life(game, P1), In(game, wall)));
    }

    [Theory]
    [InlineData("Kraken", 2)]
    [InlineData("Serpent", 2)]
    [InlineData("Octopus", 2)]
    [InlineData("Leviathan", 2)]
    [InlineData("Bear", 1)]
    public void Spawning_Kraken_makes_a_Kraken_for_each_sea_monster_that_hits(string type, int made)
    {
        var game = Start();
        var kraken = Play(game, "Spawning Kraken", "{5}{U}");
        Fight(game, [kraken, Some(game, type)]);
        Assert.Equal((Of(made, "9/9 Blue Creature Kraken"), 12), (Made(game), Life(game, P1)));
    }

    [Fact]
    public void Koma_World_Eater_cant_be_countered_tramples_and_coils()
    {
        var game = Start(new Do(), new Do("Koma, World-Eater"));
        var koma = Spend(game, "Koma, World-Eater", "{3}{G}{G}{U}{U}", settle: false);
        Theirs(game, "Counterspell");
        Settle(game);
        Assert.Equal((Zone.Battlefield, "8/12", true), (In(game, koma), PT(game, koma), Has(game, koma, "Ward")));
        game.Emit(new SummoningSicknessCleared(P0));
        var wall = Foe(game, "Wall", toughness: 3);
        Fight(game, [koma], (wall, koma));
        Assert.Equal(("4 3/3 Blue Creature Serpent", 4, 15), (Made(game), On(game, "Koma's Coil"), Life(game, P1)));
    }

    [Theory]
    [InlineData(8, Zone.Graveyard)]
    [InlineData(6, Zone.Battlefield)]
    public void Koma_World_Eater_is_warded_for_four(int mana, Zone end)
    {
        var game = Start(second: new Do("Koma, World-Eater"));
        var koma = Put(game, "Koma, World-Eater");
        var murder = Held(game, "Murder", P1);
        Pool(game, $"{{{mana - 2}}}{{B}}{{B}}", P1);
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == murder), P1);
        Settle(game);
        Assert.Equal(end, In(game, koma));
    }

    [Fact]
    public void Nested_Ghoul_makes_a_Zombie_for_each_source_that_strikes_it()
    {
        const string zombie = "2/2 Black Creature Phyrexian Zombie";
        var game = Start();
        var ghoul = Play(game, "Nested Ghoul", "{3}{B}{B}");
        Hit(game, Put(game, "Prodigal Sorcerer", P1), ghoul, 1);
        Assert.Equal((Of(1, zombie), ""), (Made(game), Made(game, P1)));
        var (one, two) = (Foe(game), Foe(game, "Second"));
        Fight(game, [ghoul], (one, ghoul), (two, ghoul));
        Assert.Equal((Zone.Graveyard, Of(3, zombie)), (In(game, ghoul), Made(game)));
    }

    [Fact]
    public void Toxrill_slimes_the_others_creatures_and_hatches_Slugs()
    {
        const string slug = "1/1 Black Creature Slug";
        var game = Start(new Do("Slug"));
        var toxrill = Play(game, "Toxrill, the Corrosive", "{5}{B}{B}");
        var (big, small, mine) = (Foe(game, "Big", power: 4, toughness: 4), Foe(game, "Small", power: 1, toughness: 1), Mine(game));
        Begin(game, Step.End);
        Assert.Equal(("3/3", Zone.Graveyard, "2/2", "7/7"), (PT(game, big), In(game, small), PT(game, mine), PT(game, toxrill)));
        Assert.Equal((Of(1, slug), "", 1, 0), (Made(game), Made(game, P1), Counters(game, big, "slime"), Counters(game, mine, "slime")));
        Next(game, P1);
        Dies(game, Foe(game, "Clean"));
        Dies(game, mine);
        Assert.Equal(Of(1, slug), Made(game));
        Begin(game, Step.End, P1);
        Assert.Equal("2/2", PT(game, big));
        Dies(game, big);
        Assert.Equal(Of(2, slug), Made(game));
        Pay(game, toxrill, "{U}{B}");
        Assert.Equal((Of(1, slug), 1), (Made(game), Hand(game)));
    }

    // ---- Something of yours dies ----

    [Theory]
    [InlineData("counter", 1)]
    [InlineData("equipped", 1)]
    [InlineData("my aura", 1)]
    [InlineData("their aura", 0)]
    [InlineData("nothing", 0)]
    [InlineData("token", 0)]
    [InlineData("theirs", 0)]
    public void Akki_Ember_Keeper_makes_a_Spirit_of_the_modified_dead(string how, int made)
    {
        var game = Start(new Do("It"), new Do("It"));
        Play(game, "Akki Ember-Keeper", "{1}{R}");
        var it = Put(game, Creature("It") with { IsToken = how == "token" }, how == "theirs" ? P1 : P0);
        if (how is "counter" or "token" or "theirs")
            Count(game, it, "charge", 1);
        else if (how == "equipped")
            Equip(game, Put(game, "Bonesplitter"), "{1}", it);
        else if (how != "nothing")
        {
            var who = how == "my aura" ? P0 : P1;
            Next(game, who);
            Cast(game, "Holy Strength", who);
        }
        Dies(game, it);
        Assert.Equal((Of(made, "1/1 Colorless Creature Spirit"), ""), (Made(game), Made(game, P1)));
    }

    [Theory]
    [InlineData("Bear", 1)]
    [InlineData("token Bear", 0)]
    [InlineData("P1 Bear", 0)]
    public void Golgari_Germination_grows_a_Saproling_from_each_nontoken_creature(string what, int made)
    {
        var game = Start();
        Play(game, "Golgari Germination", "{1}{B}{G}");
        Some(game, what);
        Some(game, what);
        Cast(game, "Day of Judgment");
        Assert.Equal((Of(2 * made, "1/1 Green Creature Saproling"), ""), (Made(game), Made(game, P1)));
    }

    [Fact]
    public void Rayblade_Trooper_drills_one_and_replaces_those_with_a_counter()
    {
        const string soldier = "1/1 White Creature Human Soldier";
        var game = Start(new Do("Mine|Rayblade Trooper"));
        var (mine, plain, token) = (Mine(game), Mine(game, "Plain"), Token(game));
        var trooper = Play(game, "Rayblade Trooper", "{2}{W}");
        Assert.Equal((1, 0), (Counters(game, mine), Counters(game, trooper)));
        Count(game, token, "+1/+1", 1);
        Count(game, trooper, "+1/+1", 1);
        Dies(game, plain);
        Dies(game, token);
        Assert.Equal("", Made(game));
        Cast(game, "Day of Judgment");
        Assert.Equal((Of(2, soldier), ""), (Made(game), Made(game, P1)));
    }

    [Fact]
    public void Rayblade_Trooper_warps()
    {
        var game = Start(new Do("Rayblade Trooper"));
        var trooper = Spend(game, "Rayblade Trooper", "{1}{W}", -12);
        Assert.Equal("3/3", PT(game, trooper));
        Begin(game, Step.End);
        Assert.Equal(Zone.Exile, In(game, trooper));
        Assert.False(Open(game, trooper, "{2}{W}"));
        Next(game, P0);
        Spend(game, trooper, "{2}{W}");
        Assert.Equal(Zone.Battlefield, In(game, trooper));
    }

    [Theory]
    [InlineData("Headless Rider", "{2}{B}", "3/1", "Zombie", 2)]
    [InlineData("Headless Rider", "{2}{B}", "3/1", "token Zombie", 1)]
    [InlineData("Headless Rider", "{2}{B}", "3/1", "P1 Zombie", 1)]
    [InlineData("Headless Rider", "{2}{B}", "3/1", "Bear", 1)]
    [InlineData("Rotlung Reanimator", "{2}{B}", "2/2", "Cleric", 2)]
    [InlineData("Rotlung Reanimator", "{2}{B}", "2/2", "token Cleric", 2)]
    [InlineData("Rotlung Reanimator", "{2}{B}", "2/2", "P1 Cleric", 2)]
    [InlineData("Rotlung Reanimator", "{2}{B}", "2/2", "Bear", 1)]
    public void Headless_Rider_and_Rotlung_Reanimator_raise_the_dead_of_their_kind(string card, string cost, string size, string other, int made)
    {
        var game = Start();
        Assert.Equal(size, PT(game, Play(game, card, cost)));
        Some(game, other);
        Cast(game, "Day of Judgment");
        Assert.Equal((Of(made, "2/2 Black Creature Zombie"), ""), (Made(game), Made(game, P1)));
    }

    [Theory]
    [InlineData("Bear", "{3}{G}", 2)]
    [InlineData("Bear", "{2}{G}", 0)]
    [InlineData("P1 Bear", "{3}{G}", 0)]
    [InlineData("Caldaia Guardian", "{3}{G}", 2)]
    public void Caldaia_Guardian_makes_Citizens_of_the_dear_dead(string what, string cost, int made)
    {
        var game = Start();
        var it = Play(game, "Caldaia Guardian", "{3}{G}");
        Assert.Equal("4/3", PT(game, it));
        Dies(game, what == "Caldaia Guardian" ? it : Some(game, what, cost: cost));
        Assert.Equal((Of(made, "1/1 White Green Creature Citizen"), "", 0), (Made(game), Made(game, P1), Hand(game)));
    }

    [Fact]
    public void Elvish_Warmaster_calls_one_Elf_a_turn_and_strengthens_Elves()
    {
        const string elf = "1/1 Green Creature Elf Warrior";
        var game = Start();
        var warmaster = Play(game, "Elvish Warmaster", "{1}{G}");
        Cast(game, Creature("Bear One"));
        Assert.Equal("", Made(game));
        Cast(game, Creature("Elf One", type: "Elf"));
        Cast(game, Creature("Elf Two", type: "Elf"));
        Assert.Equal(Of(1, elf), Made(game));
        Next(game, P1);
        Cast(game, Creature("Elf Foe", type: "Elf"), P1);
        Assert.Equal(Of(1, elf), Made(game));
        Token(game, "Elf");
        Settle(game);
        Assert.Equal(Of(2, elf), Made(game));
        Pay(game, warmaster, "{5}{G}{G}");
        Assert.Equal(("4/4", "2 3/3 Green Creature Elf Warrior, Deathtouch"), (PT(game, warmaster), Made(game)));
        Assert.Equal("2/2", PT(game, game.State.Battlefield.Single(x => x.Card.Name == "Elf Foe").Id));
        Next(game, P0);
        Assert.Equal(Of(2, elf), Made(game));
    }

    [Theory]
    [InlineData("Bird", 1)]
    [InlineData("token Bird", 0)]
    [InlineData("P1 Bird", 0)]
    [InlineData("Bear", 0)]
    public void Knightfisher_catches_a_Fish_for_each_other_nontoken_Bird(string what, int made)
    {
        var game = Start();
        var fisher = Play(game, "Knightfisher", "{3}{U}{U}");
        Some(game, what);
        Settle(game);
        Assert.Equal((Of(made, "1/1 Blue Creature Fish"), "", true, "4/5"), (Made(game), Made(game, P1), Has(game, fisher, "Flying"), PT(game, fisher)));
    }

    [Theory]
    [InlineData("Mine", 2)]
    [InlineData("Rakshasa Gravecaller", 2)]
    [InlineData("", 0)]
    public void Rakshasa_Gravecaller_exploits_a_creature_for_two_Zombies(string what, int made)
    {
        var game = Start(new Do(what, yes: what != ""));
        var mine = Mine(game);
        var it = Play(game, "Rakshasa Gravecaller", "{4}{B}");
        Assert.Equal((Of(made, "2/2 Black Creature Zombie"), what == "Mine", what.StartsWith("Rak")), (Made(game), In(game, mine) == Zone.Graveyard, In(game, it) == Zone.Graveyard));
        if (what != "")
            Dies(game, Mine(game, "Another"));
        Assert.Equal(made, Tokens(game).Count);
    }

    [Fact]
    public void Titania_returns_a_land_and_makes_an_Elemental_of_each_lost_one()
    {
        const string elemental = "5/3 Green Creature Elemental";
        var game = Start(new Do("Opt|Island"));
        Dead(game, Named("Opt"));
        var island = Dead(game, Named("Island"));
        var titania = Play(game, "Titania, Protector of Argoth", "{3}{G}{G}");
        Assert.Equal((Zone.Battlefield, "5/3", ""), (In(game, island), PT(game, titania), Made(game)));
        Dies(game, Put(game, "Plains", P1));
        game.MoveToZone(Put(game, "Plains"), Zone.Exile);
        Settle(game);
        Assert.Equal("", Made(game));
        Cast(game, "Raze");
        Assert.Equal((Zone.Graveyard, Of(1, elemental)), (In(game, island), Made(game)));
        var (one, two) = (Put(game, "Plains"), Put(game, "Plains"));
        game.MoveToZone(one, Zone.Graveyard);
        game.MoveToZone(two, Zone.Graveyard);
        Settle(game);
        Assert.Equal((Of(3, elemental), ""), (Made(game), Made(game, P1)));
    }

    [Theory]
    [InlineData("Stone Rain", 1)]
    [InlineData("Boomerang", 0)]
    public void Dunes_of_the_Dead_leaves_a_Zombie(string spell, int made)
    {
        var game = Start(new Do("Dunes of the Dead"));
        var dunes = PlayLand(game, "Dunes of the Dead");
        Assert.Equal(("C", false), (TapsFor(game, dunes), Tapped(game, dunes)));
        Cast(game, spell);
        Assert.Equal((Of(made, "2/2 Black Creature Zombie"), 0), (Made(game), On(game, "Dunes of the Dead")));
    }

    [Theory]
    [InlineData("Ornithopter", 0, 1)]
    [InlineData("Ornithopter", 1, 0)]
    [InlineData("Forest", 0, 1)]
    public void Suki_calls_one_Ally_a_turn_as_something_of_yours_leaves_in_your_turn(string what, int whose, int made)
    {
        const string ally = "2/1 White Creature Ally";
        var game = Start();
        var suki = Play(game, "Suki, Courageous Rescuer", "{1}{W}{W}");
        var mine = Mine(game);
        Assert.Equal(("2/4", "3/2"), (PT(game, suki), PT(game, mine)));
        game.MoveToZone(Put(game, what, new PlayerId(whose)), Zone.Hand);
        Settle(game);
        Assert.Equal((Of(made, ally), ""), (Made(game), Made(game, P1)));
        if (made == 0)
            return;
        Dies(game, mine);
        Assert.Equal(Of(1, ally), Made(game));
        Next(game, P1);
        Dies(game, Mine(game));
        Assert.Equal(Of(1, ally), Made(game));
        Next(game, P0);
        Dies(game, suki);
        Assert.Equal("1 1/1 White Creature Ally", Made(game));
    }

    [Fact]
    public void Grixis_Slavedriver_leaves_a_Zombie_each_time_it_goes()
    {
        const string zombie = "2/2 Black Creature Zombie";
        var game = Start();
        var it = Play(game, "Grixis Slavedriver", "{5}{B}");
        Dies(game, it);
        Assert.Equal(Of(1, zombie), Made(game));
        OnlyAsASorcery(game, it, "{3}{B}");
        Pay(game, it, "{3}{B}");
        Assert.Equal((Zone.Battlefield, true), (In(game, it), Has(game, it, "Haste")));
        Begin(game, Step.End);
        Assert.Equal((Zone.Exile, Of(2, zombie), ""), (In(game, it), Made(game), Made(game, P1)));
    }

    [Theory]
    [InlineData("Bear", 1)]
    [InlineData("token Bear", 0)]
    [InlineData("P1 Bear", 0)]
    public void Rat_King_gathers_a_Rat_for_each_nontoken_creature_that_leaves(string what, int made)
    {
        const string rat = "1/1 Black Creature Rat";
        var game = Start(new Do("Rat"));
        var king = Play(game, "Rat King, Pale Piper", "{3}{B}");
        Assert.Equal((true, "3/3"), (Has(game, king, "Menace"), PT(game, king)));
        Assert.False(Offered(game, king, "{2}"));
        game.MoveToZone(Some(game, what), Zone.Hand);
        Settle(game);
        Assert.Equal((Of(made, rat), ""), (Made(game), Made(game, P1)));
        if (made == 1)
        {
            Pay(game, king, "{2}");
            Assert.Equal(("", 2), (Made(game), Hand(game)));
        }
        game.MoveToZone(king, Zone.Exile);
        Settle(game);
        Assert.Equal(Of(1, rat), Made(game));
    }

    [Fact]
    public void Trumpeting_Gnarr_brings_a_Beast_each_time_it_mutates()
    {
        const string beast = "3/3 Green Creature Beast";
        var game = Start(new Do("Mine|Trumpeting Gnarr"));
        var mine = Mine(game);
        Mine(game, "Person", "Human");
        var gnarr = Held(game, "Trumpeting Gnarr");
        Assert.False(Open(game, gnarr, "{3}{G}{R}", -30));
        Spend(game, gnarr, "{3}{G}{U}", -30);
        Assert.Equal((Of(1, beast), 0, "3/3"), (Made(game), On(game, "Mine"), PT(game, mine)));
        Spend(game, "Trumpeting Gnarr", "{3}{U}{U}", -30);
        Assert.Equal(3, Tokens(game).Count);
        game = Start();
        Play(game, "Trumpeting Gnarr", "{1}{G}{U}");
        Assert.Equal("", Made(game));
    }

    [Theory]
    [InlineData("Ornithopter|Ornithopter|Opt", 1)]
    [InlineData("Opt|Opt|Forest", 0)]
    public void Sidisi_mills_three_and_raises_one_Zombie_for_the_creatures(string cards, int made)
    {
        const string zombie = "2/2 Black Creature Zombie";
        var game = Start();
        foreach (var card in cards.Split('|'))
            Top(game, card);
        var sidisi = Play(game, "Sidisi, Brood Tyrant", "{1}{B}{G}{U}");
        Assert.Equal((3, Of(made, zombie)), (game.P0().Graveyard.Count, Made(game)));
        foreach (var card in cards.Split('|'))
            Top(game, card);
        Fight(game, [sidisi]);
        Assert.Equal((6, Of(2 * made, zombie)), (game.P0().Graveyard.Count, Made(game)));
        Dies(game, Mine(game));
        foreach (var _ in Enumerable.Range(0, 5))
            Top(game, "Ornithopter", P1);
        game.MoveToZone(game.P1().Library[0], Zone.Graveyard);
        Settle(game);
        Assert.Equal((2 * made, 0), (Tokens(game).Count, Tokens(game, P1).Count));
    }

    [Fact]
    public void Benalish_Commander_counts_Soldiers_and_sends_them_ahead()
    {
        const string soldier = "1/1 White Creature Soldier";
        var game = Start();
        Mine(game, "Private", "Soldier");
        Foe(game, "Theirs", "Soldier");
        Assert.Equal("2/2", PT(game, Play(game, "Benalish Commander", "{3}{W}")));
        var card = Held(game, "Benalish Commander");
        Assert.False(Open(game, card, "{W}{W}", Game.SuspendCast));
        Spend(game, card, "{2}{W}{W}", Game.SuspendCast);
        Assert.Equal((Zone.Exile, 2, ""), (In(game, card), Counters(game, card, "time"), Made(game)));
        Next(game, P1, Step.Upkeep);
        Assert.Equal(2, Counters(game, card, "time"));
        Next(game, P0, Step.Upkeep);
        Assert.Equal((1, Of(1, soldier)), (Counters(game, card, "time"), Made(game)));
        Next(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Battlefield, Of(2, soldier), "5/5", true), (In(game, card), Made(game), PT(game, card), Has(game, card, "Haste")));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    public void Cult_of_the_Waxing_Moon_brings_a_Wolf_when_something_turns_into_no_Human(int whose, int made)
    {
        const string wolf = "2/2 Green Creature Wolf";
        var game = Start();
        Play(game, "Cult of the Waxing Moon", "{4}{G}");
        var it = Put(game, "Village Messenger // Moonrise Intruder", new PlayerId(whose));
        Cast(game, "Moonmist");
        Assert.Equal((true, Of(made, wolf), ""), (game.State.Object(it).Transformed, Made(game), Made(game, P1)));
        game.Emit(new Transformed(it));
        Settle(game);
        Assert.Equal((false, Of(made, wolf)), (game.State.Object(it).Transformed, Made(game)));
    }

    [Fact]
    public void Norns_Inquisitor_gives_a_counter_to_what_becomes_a_Phyrexian()
    {
        var game = Start();
        Cast(game, "Norn's Inquisitor");
        var token = Tokens(game).Single().Id;
        Pay(game, token, "{2}");
        Assert.Equal(("3/3", 3), (PT(game, token), Counters(game, token)));
        game.Emit(new Transformed(token));
        Settle(game);
        Assert.Equal(3, Counters(game, token));
    }

    // ---- An opponent does something, or a player plays a kind of spell ----

    [Fact]
    public void Wizened_Mentor_raises_one_Zombie_a_turn_for_an_opponents_abilities()
    {
        const string zombie = "1/1 White Creature Zombie";
        var game = Start(new Do("P1"), new Do("P0"));
        Play(game, "Wizened Mentor", "{1}{W}");
        Use(game, Put(game, "Prodigal Sorcerer"));
        Spend(game, Put(game, Creature("Filler", cost: "{W}") with { Types = ["Instant"], Subtypes = [] }, P1, Zone.Hand), "{W}", by: P1);
        var cycled = Held(game, "Stir the Sands", P1);
        Use(game, cycled, by: P1);
        Assert.Equal((Zone.Graveyard, ""), (In(game, cycled), Made(game)));
        Put(game, "Plains", P1);
        game.Emit(new PoolEmptied(P1));
        var growth = Put(game, Named("Swords to Plowshares"), P1, Zone.Hand);
        Assert.True(Open(game, growth, "", by: P1));
        var (pinger, second) = (Put(game, "Prodigal Sorcerer", P1), Put(game, "Prodigal Sorcerer", P1));
        Use(game, pinger, by: P1);
        Assert.Equal((Of(1, zombie), 19), (Made(game), Life(game)));
        Use(game, second, by: P1);
        Assert.Equal(Of(1, zombie), Made(game));
        Next(game, P1);
        Ready(game, pinger);
        Use(game, pinger, by: P1);
        Assert.Equal(Of(2, zombie), Made(game));
    }

    [Fact]
    public void Wizened_Mentor_overlooks_mana_abilities()
    {
        var game = Start();
        Put(game, "Wizened Mentor");
        var ingot = Put(game, "Darksteel Ingot", P1);
        Spend(game, Held(game, "Giant Growth", P1), "", by: P1);
        Assert.Equal((true, ""), (Tapped(game, ingot), Made(game)));
    }

    [Fact]
    public void Stir_the_Sands_raises_three_Zombies_or_one_when_cycled()
    {
        const string zombie = "2/2 Black Creature Zombie";
        var game = Start();
        Play(game, "Stir the Sands", "{4}{B}{B}");
        Assert.Equal((Of(3, zombie), 0), (Made(game), Hand(game)));
        var cycled = Held(game, "Stir the Sands");
        Pay(game, cycled, "{3}{B}");
        Assert.Equal((Zone.Graveyard, Of(4, zombie), 1), (In(game, cycled), Made(game), Hand(game)));
        Held(game, "Stir the Sands");
        Cast(game, "Thrill of Possibility");
        Assert.Equal(4, Tokens(game).Count);
    }

    [Fact]
    public void Dragonlair_Spider_makes_an_Insect_for_each_spell_of_an_opponent()
    {
        var game = Start(new Do("P1"), new Do("P0"));
        var spider = Play(game, "Dragonlair Spider", "{2}{R}{R}{G}{G}");
        Cast(game, "Shock");
        Assert.Equal(("", "5/6", true), (Made(game), PT(game, spider), Has(game, spider, "Reach")));
        Theirs(game, "Shock");
        Next(game, P1);
        Cast(game, Creature("Foe"), P1);
        Assert.Equal(("2 1/1 Green Creature Insect", ""), (Made(game), Made(game, P1)));
    }

    [Theory]
    [InlineData("Holy Strength", "Druid of Horns", 0, 1)]
    [InlineData("Holy Strength", "Mine", 0, 0)]
    [InlineData("Giant Growth", "Druid of Horns", 0, 0)]
    [InlineData("Holy Strength", "Druid of Horns", 1, 0)]
    public void Druid_of_Horns_calls_a_Beast_for_your_Aura_on_it(string spell, string on, int who, int made)
    {
        var game = Start(new Do(on), new Do(on));
        Assert.Equal("2/3", PT(game, Play(game, "Druid of Horns", "{3}{G}")));
        Mine(game);
        if (who == 1)
            Next(game, P1);
        Cast(game, spell, new PlayerId(who));
        Assert.Equal((Of(made, "3/3 Green Creature Beast"), ""), (Made(game), Made(game, P1)));
    }

    [Fact]
    public void Druid_of_Horns_answers_before_the_Aura_resolves()
    {
        var game = Start(new Do("Druid of Horns"));
        var druid = Put(game, "Druid of Horns");
        Cast(game, "Holy Strength", settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal((1, "2/3"), (Tokens(game).Count, PT(game, druid)));
    }

    // ---- That many ----

    [Theory]
    [InlineData("Foe", 1)]
    [InlineData("Mine", 0)]
    public void Druids_Call_gives_that_many_Squirrels_to_the_creatures_controller(string on, int who)
    {
        var game = Start(new Do(on));
        Put(game, Creature(on, 2, 5), new PlayerId(who));
        var other = Mine(game, "Other");
        Play(game, "Druid's Call", "{1}{G}");
        var host = game.State.Battlefield.Single(x => x.Card.Name == on).Id;
        Hit(game, other, other, 1);
        Hit(game, other, host, 3);
        Assert.Equal(("3 1/1 Green Creature Squirrel", ""), (Made(game, new PlayerId(who)), Made(game, new PlayerId(1 - who))));
        Hit(game, other, host, 4);
        Assert.Equal((Zone.Graveyard, 7), (In(game, host), Tokens(game, new PlayerId(who)).Count));
    }

    [Theory]
    [InlineData(0, 5)]
    [InlineData(3, 2)]
    public void Rapacious_One_makes_as_many_Spawn_as_it_dealt_the_player(int wall, int made)
    {
        var game = Start();
        var it = Play(game, "Rapacious One", "{5}{R}");
        Fight(game, [it], wall == 0 ? [] : [(Foe(game, "Wall", toughness: wall), it)]);
        Assert.Equal((Of(made, "0/1 Colorless Creature Eldrazi Spawn"), 20 - made), (Made(game), Life(game, P1)));
        Begin(game, Step.Main2);
        Spend(game, Put(game, Thing("Box", $"{{{made}}}", "Artifact"), P0, Zone.Hand), "");
        Assert.Equal("", Made(game));
    }

    [Fact]
    public void Elsha_makes_as_many_Monks_as_it_dealt_and_all_have_prowess()
    {
        var game = Start(new Do("P1"));
        var elsha = Play(game, "Elsha, Threefold Master", "{U}{R}{W}");
        Cast(game, "Shock");
        Assert.Equal(("2/2", 18, true), (PT(game, elsha), Life(game, P1), Has(game, elsha, "Trample")));
        Fight(game, [elsha]);
        Assert.Equal(("2 1/1 White Creature Monk, Prowess", 16), (Made(game), Life(game, P1)));
        Cast(game, "Shock");
        Assert.Equal(("2 2/2 White Creature Monk, Prowess", "3/3"), (Made(game), PT(game, elsha)));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    public void Hornet_Nest_makes_as_many_Insects_as_the_damage(int damage)
    {
        const string insect = "1/1 Green Creature Insect, Deathtouch, Flying";
        var game = Start();
        var nest = Play(game, "Hornet Nest", "{2}{G}");
        Assert.True(Has(game, nest, "Defender"));
        Fight(game, [nest]);
        Assert.False(Tapped(game, nest));
        Hit(game, Foe(game), nest, damage);
        Assert.Equal((Of(damage, insect), "", damage == 7), (Made(game), Made(game, P1), In(game, nest) == Zone.Graveyard));
    }

    [Fact]
    public void Hornet_Nest_adds_up_what_two_attackers_deal()
    {
        var game = Start();
        var nest = Put(game, "Hornet Nest");
        var foe = Foe(game, power: 3);
        Next(game, P1);
        Fight(game, [foe], (nest, foe));
        Assert.Equal((3, Zone.Graveyard), (Tokens(game).Count, In(game, nest)));
    }

    [Fact]
    public void Old_Gnawbone_makes_as_many_Treasures_as_each_creature_deals()
    {
        var game = Start();
        var gnawbone = Play(game, "Old Gnawbone", "{5}{G}{G}");
        var (bear, blocked, wall) = (Mine(game), Mine(game, "Blocked"), Foe(game, "Wall", toughness: 9));
        Hit(game, bear, P1, 1, false);
        Assert.Equal("", Made(game));
        Fight(game, [gnawbone, bear, blocked], (wall, blocked));
        Assert.Equal((Of(9, Treasure), 10, true), (Made(game), Life(game, P1), Has(game, gnawbone, "Flying")));
        Next(game, P1);
        Fight(game, [wall]);
        Assert.Equal((18, 9), (Life(game), Tokens(game).Count));
    }
}
