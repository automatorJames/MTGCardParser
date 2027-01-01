using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 079: what a trigger lets its player do or pay, and what happens if they do (or win the flip or the clash): return this card, a token, damage, a copy, a creature blinked.</summary>
public sealed class Parcel079Tests : CardPlay
{
    /// <summary>A player whose wishes change during a play.</summary>
    sealed class Voice : IDecisionMaker
    {
        public readonly Do Fight = new();
        public Do Now = new();

        public void Want(string wants = "", string no = null, int? number = null, string says = null, bool yes = true, bool few = false) =>
            Now = new Do(wants, no, number, says, yes, few);

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            (Now.Attacking, Now.Blocking) = (Fight.Attacking, Fight.Blocking);
            return Now.Decide(state, decision);
        }
    }

    static Game Start(out Voice me, string wants = "", IDecisionMaker second = null)
    {
        me = new Voice { Now = new Do(wants) };
        var game = Start(me, second);
        // Combat tells the "Do"s of a game what attacks and blocks: the voice passes it on.
        _agents.AddOrUpdate(game, [me.Fight, .. _agents.GetValue(game, _ => []).Where(x => x is Do)]);
        return game;
    }

    static ObjectId Mine(Game game, string name = "Mine", int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}") => Put(game, Creature(name, power, toughness, type, cost), P0);

    static ObjectId Foe(Game game, string name = "Foe", int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}") => Put(game, Creature(name, power, toughness, type, cost), P1);

    static ObjectId Held(Game game, string card, PlayerId? of = null) => Put(game, card, of, Zone.Hand);

    static ObjectId Dead(Game game, CardDefinition card, PlayerId? of = null) => Put(game, card, of ?? P0, Zone.Graveyard);

    static ObjectId Dead(Game game, string card, PlayerId? of = null) => Dead(game, Named(card), of);

    /// <summary>Lands to pay with in the middle of something, put down after what is played for its exact cost.</summary>
    static ObjectId[] Lands(Game game, string name, int count, PlayerId? of = null) => [.. Enumerable.Range(0, count).Select(_ => Put(game, name, of))];

    static int Spent(Game game, PlayerId? of = null) => game.State.Battlefield.Count(x => x.Controller == (of ?? P0) && x.Tapped && x.Card.Types.Contains("Land"));

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static int Energy(Game game) => game.State.Player(P0).Energy;

    static int Buried(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Graveyard.Count;

    static PlayerId Whose(Game game, ObjectId id) => game.State.Object(id).Controller;

    static string Made(Game game, PlayerId? of = null) => string.Join("; ", Tokens(game, of).Select(x => Looks(game, x.Id)).GroupBy(x => x).Select(x => $"{x.Count()} {x.Key}").Order());

    /// <summary>The next coin comes up as told.</summary>
    static void Toss(Game game, bool won)
    {
        while (game.Rng.Copy().Next(2) == 0 != won) game.Rng.Next();
    }

    static List<CastSpell> Ways(Game game, ObjectId card, string mana, PlayerId? by = null)
    {
        Pool(game, mana, by);
        game.Emit(new PriorityGiven(by ?? P0));
        return [.. game.LegalActions(by ?? P0).OfType<CastSpell>().Where(x => x.Card == card)];
    }

    /// <summary>Casts a card for exactly this mana, so that whatever a trigger asks for has to come from lands.</summary>
    static ObjectId Spend(Game game, ObjectId card, string mana, PlayerId? by = null, bool settle = true)
    {
        game.Take(Ways(game, card, mana, by).First(), by ?? P0);
        Assert.Equal(0, game.State.Player(by ?? P0).Pool.Total);
        if (settle)
            Settle(game);
        return card;
    }

    static ObjectId Spend(Game game, CardDefinition card, string mana, PlayerId? by = null, bool settle = true) => Spend(game, Put(game, card, by ?? P0, Zone.Hand), mana, by, settle);

    static ObjectId Spend(Game game, string card, string mana, PlayerId? by = null, bool settle = true) => Spend(game, Named(card), mana, by, settle);

    static ObjectId Kill(Game game, ObjectId id)
    {
        Dies(game, id);
        return id;
    }

    static CardDefinition Legend(string name, string type = "Bear") => Creature(name, type: type) with { Supertypes = ["Legendary"] };

    // ---- Something done, and this or a land is changed ----

    [Theory]
    [InlineData(true, true, false)]
    [InlineData(true, false, true)]
    [InlineData(false, true, true)]
    public void Innocent_Traveler_turns_unless_the_opponent_gives_a_creature(bool has, bool gives, bool turned)
    {
        var game = Start(null, new Do("Two", yes: gives));
        var it = Play(game, "Innocent Traveler // Malicious Invader", "{2}{B}{B}");
        ObjectId[] theirs = has ? [Foe(game, "One"), Foe(game, "Two")] : [];
        Mine(game);
        Begin(game, Step.Upkeep, P1);
        Assert.Equal("1/3 Black Creature Human", Looks(game, it));
        Begin(game, Step.Upkeep, P0);
        Assert.Equal(turned ? "3/3 Black Creature Vampire" : "1/3 Black Creature Human", Looks(game, it));
        if (has)
            Assert.Equal(gives ? "Battlefield,Graveyard" : "Battlefield,Battlefield", Zones(game, theirs));
        if (!turned)
            return;
        Assert.True(Has(game, it, "Flying"));
        Mine(game, "My Human", type: "Human");
        Assert.Equal("3/3", PT(game, it));
        var human = Foe(game, "Their Human", type: "Human");
        Assert.Equal("5/3", PT(game, it));
        Dies(game, human);
        Assert.Equal("3/3", PT(game, it));
    }

    [Theory]
    [InlineData("Cyclone Sire", "{4}{U}", "3/4", "Flying", true)]
    [InlineData("Cyclone Sire", "{4}{U}", "3/4", "Flying", false)]
    [InlineData("Wall of Resurgence", "{2}{W}", "0/6", "Defender", true)]
    [InlineData("Wall of Resurgence", "{2}{W}", "0/6", "Defender", false)]
    [InlineData("Noyan Dar, Roil Shaper", "{3}{W}{U}", "4/4", null, true)]
    [InlineData("Noyan Dar, Roil Shaper", "{3}{W}{U}", "4/4", null, false)]
    public void Cyclone_Sire_Wall_of_Resurgence_and_Noyan_Dar_may_wake_a_land(string name, string cost, string size, string keyword, bool yes)
    {
        var game = Start(new Do("Plains|Forest", yes: yes));
        var (land, theirs) = (Put(game, "Forest"), Put(game, "Plains", P1));
        game.Emit(new Tapped(land));
        var it = Play(game, name, cost);
        Assert.Equal(size, PT(game, it));
        if (keyword is not null)
            Assert.True(Has(game, it, keyword));
        if (!name.StartsWith("Wall"))
            Assert.Equal("Colorless Land Forest", Looks(game, land));
        if (name.StartsWith("Cyclone"))
            Dies(game, it);
        if (name.StartsWith("Noyan"))
            Cast(game, "Divination");
        Next(game, P1);
        Assert.Equal(yes ? "3/3 Colorless Creature Land Elemental Forest" : "Colorless Land Forest", Looks(game, land));
        Assert.Equal((yes, "G", yes ? 3 : 0, "Colorless Land Plains"), (Has(game, land, "Haste"), TapsFor(game, land), Counters(game, land), Looks(game, theirs)));
    }

    [Fact]
    public void Wall_of_Resurgence_overwrites_the_size_of_a_land_that_is_a_creature()
    {
        var game = Start(new Do("Dryad Arbor"));
        var arbor = Put(game, "Dryad Arbor");
        Count(game, arbor, "+1/+1", 1);
        Cast(game, "Wall of Resurgence");
        Assert.Equal("4/4 Green Creature Land Dryad Elemental Forest", Looks(game, arbor));
    }

    [Fact]
    public void Noyan_Dar_wakes_a_land_for_each_instant_and_sorcery_of_its_player()
    {
        var game = Start(new Do("Forest"));
        var land = Put(game, "Forest");
        Put(game, "Noyan Dar, Roil Shaper");
        Cast(game, Bear);
        Cast(game, "Opt", P1);
        Assert.Equal("Colorless Land Forest", Looks(game, land));
        var opt = Cast(game, "Opt", settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal(("3/3", Zone.Stack), (PT(game, land), In(game, opt)));
        Settle(game);
        Cast(game, "Divination");
        Assert.Equal("6/6", PT(game, land));
    }

    [Theory]
    [InlineData("Dwarven Vigilantes", "{2}{R}", true, false)]
    [InlineData("Dwarven Vigilantes", "{2}{R}", false, false)]
    [InlineData("Dwarven Vigilantes", "{2}{R}", true, true)]
    [InlineData("Farrel's Zealot", "{1}{W}{W}", true, false)]
    [InlineData("Farrel's Zealot", "{1}{W}{W}", false, false)]
    [InlineData("Farrel's Zealot", "{1}{W}{W}", true, true)]
    [InlineData("Floral Spuzzem", "{3}{G}", true, false)]
    [InlineData("Floral Spuzzem", "{3}{G}", false, false)]
    [InlineData("Floral Spuzzem", "{3}{G}", true, true)]
    [InlineData("Kukemssa Pirates", "{3}{U}", true, false)]
    [InlineData("Kukemssa Pirates", "{3}{U}", false, false)]
    [InlineData("Kukemssa Pirates", "{3}{U}", true, true)]
    public void Vigilantes_Zealot_Spuzzem_and_Pirates_unblocked_may_act_instead_of_their_damage(string name, string cost, bool yes, bool blocked)
    {
        var game = Start(out var me);
        var it = Play(game, name, cost);
        Assert.Equal("2/2", PT(game, it));
        var wall = Foe(game, "Wall", 0, 4);
        var foe = Foe(game, "Foe", 4, 4);
        var mine = Put(game, Thing("My Stone", "{1}", "Artifact"), P0);
        var stone = Put(game, Thing("Stone", "{1}", "Artifact"), P1);
        Count(game, it, "+1/+1", 1);
        me.Want("My Stone|Foe|Stone", yes: yes);
        Fight(game, [it], blocked ? [(wall, it)] : []);
        var done = yes && !blocked;
        Assert.Equal(yes ? 20 : 17, Life(game, P1));
        Assert.Equal(done && !name.StartsWith("Flo") && !name.StartsWith("Kuk") ? 3 : 0, Damage(game, foe));
        Assert.Equal((done && name.StartsWith("Flo") ? Zone.Graveyard : Zone.Battlefield, done && name.StartsWith("Kuk") ? P0 : P1, Zone.Battlefield),
            (In(game, stone), Whose(game, stone), In(game, mine)));
        if (!done)
            return;
        Next(game, P1);
        Next(game, P0);
        game.Emit(new Untapped(it));
        Put(game, Thing("Other Stone", "{1}", "Artifact"), P1);
        me.Want(yes: false);
        Fight(game, [it]);
        Assert.Equal(17, Life(game, P1));
        Dies(game, it);
        Assert.Equal(name.StartsWith("Kuk") ? P0 : P1, Whose(game, stone));
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Soul_Seizer_may_turn_into_an_Aura_that_takes_a_creature(bool yes, bool creature)
    {
        var game = Start(new Do("Mine|Foe", yes: yes));
        var it = Play(game, "Soul Seizer // Ghastly Haunting", "{3}{U}{U}");
        Assert.Equal(("1/3 Blue Creature Spirit", true), (Looks(game, it), Has(game, it, "Flying")));
        Mine(game);
        var foe = creature ? Foe(game) : default;
        Fight(game, [it]);
        Assert.Equal(19, Life(game, P1));
        Assert.Equal(yes && creature ? "Blue Enchantment Aura" : "1/3 Blue Creature Spirit", Looks(game, it));
        if (!creature)
            return;
        Assert.Equal((yes ? foe : null, yes ? P0 : P1), (game.State.Object(it).AttachedTo, Whose(game, foe)));
        Dies(game, it);
        Assert.Equal(P1, Whose(game, foe));
    }

    [Theory]
    [InlineData(1, true, true)]
    [InlineData(1, false, false)]
    [InlineData(0, true, false)]
    public void Brilliant_Wings_may_follow_each_creature_that_enters_for_one(int lands, bool yes, bool moves)
    {
        var game = Start(new Do("Foe|Mine", yes: yes));
        Next(game, P1);
        var (mine, foe) = (Mine(game), Foe(game));
        var wings = Play(game, "Brilliant Wings", "{1}{W}");
        Assert.Equal((mine, true, true), (game.State.Object(wings).AttachedTo, Has(game, mine, "Flying"), Has(game, mine, "Hexproof")));
        Lands(game, "Plains", lands);
        Cast(game, Creature("Their Comer"), P1);
        Assert.Equal((mine, 0), (game.State.Object(wings).AttachedTo, Spent(game)));
        Next(game, P0);
        var comer = Spend(game, Creature("Comer"), "{1}{G}");
        Assert.Equal((moves ? comer : mine, moves ? 1 : 0), (game.State.Object(wings).AttachedTo, Spent(game)));
        Assert.Equal((moves, moves, !moves), (Has(game, comer, "Flying"), Has(game, comer, "Hexproof"), Has(game, mine, "Flying")));
    }

    [Theory]
    [InlineData("Soldier", true, "3 1/1 White Creature Soldier")]
    [InlineData("Phyrexian Myr", true, "3 2/1 Blue Artifact Creature Myr Phyrexian")]
    [InlineData("", false, "1 2/1 Blue Artifact Creature Myr Phyrexian; 2 1/1 White Creature Soldier")]
    public void Brudiclad_makes_all_tokens_the_chosen_one(string chosen, bool yes, string made)
    {
        var game = Start(new Do(chosen, yes: yes, few: true));
        var it = Play(game, "Brudiclad, Telchor Engineer", "{4}{U}{R}");
        var bear = Mine(game);
        Cast(game, "Raise the Alarm");
        Cast(game, "Raise the Alarm", P1);
        Count(game, Tokens(game)[0].Id, "charge", 1);
        Begin(game, Step.BeginCombat, P1);
        Assert.Equal(2, Tokens(game).Count);
        Begin(game, Step.BeginCombat);
        Assert.Equal((made, "2 1/1 White Creature Soldier"), (Made(game), Made(game, P1)));
        Assert.Equal((true, false, false), (Tokens(game).All(x => Has(game, x.Id, "Haste")), Has(game, bear, "Haste"), Has(game, Tokens(game, P1)[0].Id, "Haste")));
        Assert.Equal(1, Tokens(game).Count(x => x.CountersOf("charge") > 0));
        Dies(game, it);
        Next(game, P1);
        Assert.Equal((made, false), (Made(game), Tokens(game).Any(x => Has(game, x.Id, "Haste"))));
    }

    [Theory]
    [InlineData(8, true, true)]
    [InlineData(7, true, false)]
    [InlineData(9, false, false)]
    public void Emeritus_of_Ideation_recalls_again_for_eight_cards_of_the_graveyard(int cards, bool yes, bool again)
    {
        var game = Start(new Do("P0", yes: yes));
        var it = Play(game, "Emeritus of Ideation // Ancestral Recall", "{3}{U}{U}");
        Assert.Equal(("5/5", true, true, true), (PT(game, it), Has(game, it, "Flying"), Has(game, it, "Ward"), Game.IsPrepared(game.State.Object(it))));
        Assert.Empty(Ways(game, it, "{1}"));
        Spend(game, it, "{U}");
        Assert.Equal((3, 0, false, Zone.Battlefield), (Hand(game), Hand(game, P1), Game.IsPrepared(game.State.Object(it)), In(game, it)));
        Assert.Empty(Ways(game, it, "{U}"));
        var dead = Enumerable.Range(0, cards).Select(_ => Dead(game, "Forest")).ToList();
        Fight(game, [it]);
        Assert.Equal((again, again ? 8 : 0), (Game.IsPrepared(game.State.Object(it)), dead.Count(x => In(game, x) == Zone.Exile)));
    }

    // ---- This card returns from the graveyard ----

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Ashcoat_attacking_or_blocking_grows_the_other_Rats(bool attacks)
    {
        var game = Start();
        var it = Play(game, "Ashcoat of the Shadow Swarm", "{3}{B}");
        var (one, two, bear, foe) = (Mine(game, "One", 1, 1, "Rat"), Mine(game, "Two", 1, 1, "Rat"), Mine(game), Foe(game, "Their Rat", 1, 1, "Rat"));
        if (attacks)
            Fight(game, [it]);
        else
        {
            Next(game, P1);
            Fight(game, [foe], (it, foe));
        }
        Assert.Equal(("3/4", "4/4", "4/4", "2/2"), (PT(game, it), PT(game, one), PT(game, two), PT(game, bear)));
        if (attacks)
            Assert.Equal("1/1", PT(game, foe));
        Next(game, attacks ? P1 : P0);
        Assert.Equal("1/1", PT(game, one));
    }

    [Theory]
    [InlineData(true, 40, 4, "Hand,Graveyard,Hand,Graveyard")]
    [InlineData(false, 40, 0, "Library,Library,Graveyard,Graveyard")]
    [InlineData(true, 3, 0, "Library,Library,Graveyard,Graveyard")]
    public void Ashcoat_may_mill_four_to_take_back_two_Rats(bool yes, int library, int milled, string zones)
    {
        var game = Start(new Do("Top Rat|Old Rat|Second Rat|Dead Bear", yes: yes));
        Put(game, "Ashcoat of the Shadow Swarm");
        var old = Dead(game, Creature("Old Rat", type: "Rat"));
        var bear = Dead(game, Creature("Dead Bear"));
        var second = Top(game, Creature("Second Rat", type: "Rat"));
        var top = Top(game, Creature("Top Rat", type: "Rat"));
        foreach (var card in game.P0().Library.Skip(library).ToList())
            game.MoveToZone(card, Zone.Exile);
        Begin(game, Step.End, P1);
        Assert.Equal(library, Library(game));
        Begin(game, Step.End);
        Assert.Equal((library - milled, zones), (Library(game), Zones(game, top, second, old, bear)));
    }

    [Theory]
    [InlineData("Warcry Phoenix", "{3}{R}", "2/2", "Mountain", 3, 3, 12)]
    [InlineData("Warcry Phoenix", "{3}{R}", "2/2", "Mountain", 2, 3, 14)]
    [InlineData("Warcry Phoenix", "{3}{R}", "2/2", "Mountain", 3, 2, 16)]
    [InlineData("Phoenix Chick", "{R}", "1/1", "Mountain", 2, 3, 12)]
    [InlineData("Phoenix Chick", "{R}", "1/1", "Mountain", 1, 3, 14)]
    [InlineData("Phoenix Chick", "{R}", "1/1", "Mountain", 2, 2, 16)]
    public void Warcry_Phoenix_and_Phoenix_Chick_join_an_attack_of_three(string name, string cost, string size, string land, int lands, int attackers, int life)
    {
        var game = Start();
        var it = Play(game, name, cost);
        Assert.Equal((size, true, true), (PT(game, it), Has(game, it, "Flying"), Has(game, it, "Haste")));
        Assert.Equal(name == "Phoenix Chick", Now(game, it).Cant("Block"));
        Dies(game, it);
        var team = Enumerable.Range(0, attackers).Select(x => Mine(game, $"A{x}")).ToArray();
        Lands(game, land, lands);
        Fight(game, team);
        var back = life == 12;
        Assert.Equal((life, back ? Zone.Battlefield : Zone.Graveyard, back ? lands : 0), (Life(game, P1), In(game, it), Spent(game)));
        if (back)
            Assert.Equal((true, name == "Phoenix Chick" ? 1 : 0), (Tapped(game, it), Counters(game, it)));
    }

    [Theory]
    [InlineData(true, 3, true)]
    [InlineData(false, 3, false)]
    [InlineData(true, 2, false)]
    public void Interceptor_follows_a_legendary_attacker(bool legendary, int lands, bool back)
    {
        var game = Start();
        var it = Play(game, "Interceptor, Shadow's Hound", "{2}{B}{B}");
        var (killer, theirs) = (Mine(game, "Killer", type: "Assassin"), Foe(game, "Their Killer", type: "Assassin"));
        Assert.Equal(("4/3", true, true, false), (PT(game, it), Has(game, it, "Menace"), Has(game, killer, "Menace"), Has(game, theirs, "Menace")));
        Dies(game, it);
        Assert.False(Has(game, killer, "Menace"));
        var leader = Put(game, legendary ? Legend("Leader") : Creature("Leader"), P0);
        Lands(game, "Swamp", lands);
        Fight(game, [leader, killer]);
        Assert.Equal((back ? 12 : 16, back ? Zone.Battlefield : Zone.Graveyard, back ? 3 : 0), (Life(game, P1), In(game, it), Spent(game)));
        if (back)
            Assert.True(Tapped(game, it));
    }

    [Theory]
    [InlineData(2, true)]
    [InlineData(1, false)]
    public void Sunstreak_Phoenix_returns_as_day_and_night_change(int lands, bool back)
    {
        var game = Start();
        var it = Play(game, "Sunstreak Phoenix", "{2}{R}{R}");
        Assert.Equal(("4/2", true, "Day"), (PT(game, it), Has(game, it, "Flying"), game.State.DayNight));
        Dies(game, it);
        Lands(game, "Mountain", lands);
        foreach (var time in new[] { "Night", "Day" })
        {
            game.SetDayNight(time);
            Settle(game);
            Assert.Equal((back ? Zone.Battlefield : Zone.Graveyard, back ? 2 : 0), (In(game, it), Spent(game)));
            if (!back)
                return;
            Assert.True(Tapped(game, it));
            Dies(game, it);
            foreach (var land in game.State.Battlefield.ToList())
                game.Emit(new Untapped(land.Id));
        }
    }

    [Fact]
    public void Sunstreak_Phoenix_does_not_return_as_it_first_becomes_day()
    {
        var game = Start();
        var it = Dead(game, "Sunstreak Phoenix");
        Lands(game, "Mountain", 2);
        game.SetDayNight("Day");
        Settle(game);
        Assert.Equal((Zone.Graveyard, 0), (In(game, it), Spent(game)));
    }

    [Theory]
    [InlineData("Plains", true, true)]
    [InlineData("Swamp", true, true)]
    [InlineData("Swamp", false, false)]
    [InlineData("Forest", true, false)]
    public void Killians_Confidence_returns_once_for_creatures_that_hit_together(string land, bool yes, bool back)
    {
        var game = Start(new Do("Mine", yes: yes));
        var (mine, other) = (Mine(game), Mine(game, "Other"));
        var it = Play(game, "Killian's Confidence", "{W}{B}");
        Assert.Equal(("3/3", "2/2", 1, Zone.Graveyard), (PT(game, mine), PT(game, other), Hand(game), In(game, it)));
        Lands(game, land, 2);
        Fight(game, [mine, other]);
        Assert.Equal((15, back ? Zone.Hand : Zone.Graveyard, back ? 1 : 0), (Life(game, P1), In(game, it), Spent(game)));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Theory]
    [InlineData("Plains", 2, true)]
    [InlineData("Plains", 1, false)]
    [InlineData("Test Bear", 2, false)]
    public void Centaur_Vinecrasher_counts_lands_and_returns_to_the_hand_for_them(string buried, int lands, bool back)
    {
        var game = Start();
        Dead(game, "Forest");
        Dead(game, "Mind Stone");
        Dead(game, "Plains", P1);
        Dead(game, "Plains", P1);
        var it = Play(game, "Centaur Vinecrasher", "{3}{G}");
        Assert.Equal(("4/4", 3, true), (PT(game, it), Counters(game, it), Has(game, it, "Trample")));
        Dies(game, it);
        Lands(game, "Forest", lands);
        game.MoveToZone(Top(game, buried == "Plains" ? Named(buried) : Bear, P1), Zone.Graveyard);
        Settle(game);
        Assert.Equal((back ? Zone.Hand : Zone.Graveyard, back ? 2 : 0), (In(game, it), Spent(game)));
    }

    [Fact]
    public void Centaur_Vinecrasher_dying_together_with_a_land_sees_it()
    {
        var game = Start();
        Put(game, "Forest");
        var it = Put(game, "Centaur Vinecrasher");
        Count(game, it, "+1/+1", 1);
        game.Take(Ways(game, Held(game, "Jokulhaups"), "{4}{R}{R}{G}{G}").First(), P0);
        Settle(game);
        Assert.Equal((Zone.Hand, 0), (In(game, it), game.P0().Pool.Total));
    }

    [Theory]
    [InlineData(1, 1, true, true)]
    [InlineData(1, 1, false, false)]
    [InlineData(0, 1, true, false)]
    [InlineData(1, 0, true, false)]
    public void Punishing_Fire_returns_as_an_opponent_gains_life(int whose, int lands, bool yes, bool back)
    {
        var game = Start(new Do("Foe", yes: yes));
        var foe = Foe(game);
        var it = Play(game, "Punishing Fire", "{1}{R}");
        Assert.Equal("Graveyard,Graveyard", Zones(game, foe, it));
        Lands(game, "Mountain", lands);
        Spend(game, "Angel's Mercy", "{2}{W}{W}", new PlayerId(whose));
        Assert.Equal((27, back ? Zone.Hand : Zone.Graveyard, back ? 1 : 0), (Life(game, new PlayerId(whose)), In(game, it), Spent(game)));
    }

    [Fact]
    public void Punishing_Fire_gone_from_the_graveyard_and_back_is_another_card()
    {
        var game = Start();
        var it = Dead(game, "Punishing Fire");
        Lands(game, "Mountain", 1);
        Spend(game, "Angel's Mercy", "{2}{W}{W}", P1, settle: false);
        ResolveTop(game);
        Assert.Single(game.State.Stack);
        game.MoveToZone(it, Zone.Exile);
        game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData("Shambling Cie'th", "{2}{B}", "3/3", true, "Divination", "{2}{U}", true)]
    [InlineData("Shambling Cie'th", "{2}{B}", "3/3", true, "Suntail Hawk", "{W}", false)]
    [InlineData("Lingering Phantom", "{5}{B}", "5/4", false, "Mind Stone", "{2}", true)]
    [InlineData("Lingering Phantom", "{5}{B}", "5/4", false, "Norin the Wary", "{R}", true)]
    [InlineData("Lingering Phantom", "{5}{B}", "5/4", false, "The Eldest Reborn", "{4}{B}", true)]
    [InlineData("Lingering Phantom", "{5}{B}", "5/4", false, "Divination", "{2}{U}", false)]
    public void Shambling_Cieth_and_Lingering_Phantom_return_to_the_hand_for_a_spell_and_a_black(string name, string cost, string size, bool tapped, string spell, string price, bool back)
    {
        var game = Start();
        var it = Play(game, name, cost);
        Assert.Equal((size, tapped), (PT(game, it), Tapped(game, it)));
        Dies(game, it);
        Lands(game, "Swamp", 1);
        var cast = Spend(game, spell, price, settle: false);
        game.CheckStateAndTriggers();
        if (back)
            ResolveTop(game);
        Assert.Equal((back ? Zone.Hand : Zone.Graveyard, back ? 1 : 0, Zone.Stack), (In(game, it), Spent(game), In(game, cast)));
    }

    [Theory]
    [InlineData("Shambling Cie'th", false)]
    [InlineData("Lingering Phantom", true)]
    public void Shambling_Cieth_and_Lingering_Phantom_stay_dead_unpaid(string name, bool land)
    {
        var game = Start(new Do(yes: !land));
        var it = Dead(game, name);
        Lands(game, "Swamp", land ? 1 : 0);
        Spend(game, "Mind Stone", "{2}");
        Assert.Equal((Zone.Graveyard, 0), (In(game, it), Spent(game)));
    }

    [Theory]
    [InlineData("Dragon", 0, 2, true)]
    [InlineData("Bear", 0, 2, false)]
    [InlineData("Dragon", 1, 2, false)]
    [InlineData("Dragon", 0, 1, false)]
    public void Boneyard_Scourge_returns_for_a_dead_Dragon(string type, int whose, int lands, bool back)
    {
        var game = Start();
        var it = Play(game, "Boneyard Scourge", "{2}{B}{B}");
        Assert.Equal(("4/3", true), (PT(game, it), Has(game, it, "Flying")));
        Dies(game, it);
        Lands(game, "Swamp", lands);
        Dies(game, Put(game, Creature("Other", type: type), new PlayerId(whose)));
        Assert.Equal((back ? Zone.Battlefield : Zone.Graveyard, back ? 2 : 0), (In(game, it), Spent(game)));
    }

    [Fact]
    public void Boneyard_Scourge_dying_with_a_Dragon_stays_dead()
    {
        var game = Start();
        var it = Put(game, "Boneyard Scourge");
        Mine(game, type: "Dragon");
        Cast(game, "Wrath of God");
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData("Spirit", 0, 3, true)]
    [InlineData("Bear", 0, 3, false)]
    [InlineData("Spirit", 1, 3, false)]
    [InlineData("Spirit", 0, 2, false)]
    public void Vanguard_of_the_Restless_returns_for_a_Spirit_that_enters(string type, int whose, int lands, bool back)
    {
        var game = Start();
        var it = Play(game, "Vanguard of the Restless", "{2}{W}");
        Assert.Equal(("2/2", true), (PT(game, it), Has(game, it, "Flying")));
        Dies(game, it);
        Lands(game, "Plains", lands);
        Put(game, Creature("Comer", type: type), new PlayerId(whose));
        Settle(game);
        Assert.Equal((back ? Zone.Battlefield : Zone.Graveyard, back ? 3 : 0), (In(game, it), Spent(game)));
    }

    [Theory]
    [InlineData("mine", 1, true)]
    [InlineData("mine", 0, false)]
    [InlineData("token", 1, true)]
    [InlineData("stolen", 1, true)]
    [InlineData("foe", 1, false)]
    public void Nether_Traitor_returns_for_a_creature_put_into_its_owners_graveyard(string which, int lands, bool back)
    {
        var game = Start(null, new Do("Other"));
        var it = Play(game, "Nether Traitor", "{B}{B}");
        Assert.Equal(("1/1", true, true), (PT(game, it), Has(game, it, "Haste"), Has(game, it, "Shadow")));
        Dies(game, it);
        var other = which == "foe" ? Foe(game) : Mine(game, "Other");
        if (which == "token")
        {
            Cast(game, "Raise the Alarm");
            other = Tokens(game)[0].Id;
        }
        if (which == "stolen")
        {
            Next(game, P1);
            Cast(game, "Control Magic", P1);
            Assert.Equal(P1, Whose(game, other));
        }
        Pool(game, "");
        Lands(game, "Swamp", lands);
        Dies(game, other);
        Assert.Equal((back ? Zone.Battlefield : Zone.Graveyard, back ? 1 : 0), (In(game, it), Spent(game)));
    }

    [Theory]
    [InlineData("P1", 0, 1, true)]
    [InlineData("Foe", 0, 1, true)]
    [InlineData("Mine", 0, 1, false)]
    [InlineData("P0", 1, 1, false)]
    [InlineData("P1", 0, 0, false)]
    public void Forsaken_Miner_returns_for_a_crime(string target, int whose, int lands, bool back)
    {
        var game = Start(new Do(target), new Do(target));
        var it = Play(game, "Forsaken Miner", "{B}");
        Assert.Equal(("2/2", true), (PT(game, it), Now(game, it).Cant("Block")));
        Dies(game, it);
        Mine(game);
        Foe(game);
        Lands(game, "Swamp", lands);
        Spend(game, "Shock", "{R}", new PlayerId(whose));
        Assert.Equal((back ? Zone.Battlefield : Zone.Graveyard, back ? 1 : 0), (In(game, it), Spent(game)));
    }

    [Theory]
    [InlineData("Divination", "{2}{U}", 1, true)]
    [InlineData("Divination", "{2}{U}", 0, false)]
    [InlineData("Opt", "{U}", 1, false)]
    public void Wolfbat_returns_with_a_finality_counter_as_the_second_card_is_drawn(string spell, string price, int lands, bool back)
    {
        var game = Start();
        var it = Play(game, "Wolfbat", "{2}{B}");
        Assert.Equal(("2/2", true), (PT(game, it), Has(game, it, "Flying")));
        Dies(game, it);
        Lands(game, "Swamp", lands);
        Spend(game, spell, price);
        Assert.Equal((back ? Zone.Battlefield : Zone.Graveyard, back ? 1 : 0), (In(game, it), Spent(game)));
        if (!back)
            return;
        Assert.Equal(1, Counters(game, it, "finality"));
        Dies(game, it);
        Assert.Equal(Zone.Exile, In(game, it));
    }

    [Fact]
    public void Wolfbat_buried_after_the_second_card_waits_for_another_turn()
    {
        var game = Start();
        Spend(game, "Divination", "{2}{U}");
        var it = Dead(game, "Wolfbat");
        Lands(game, "Swamp", 1);
        Spend(game, "Divination", "{2}{U}");
        Assert.Equal(Zone.Graveyard, In(game, it));
        Next(game, P1);
        Spend(game, "Jace's Ingenuity", "{3}{U}{U}");
        Assert.Equal((Zone.Battlefield, 1), (In(game, it), Spent(game)));
    }

    // ---- Something else returns ----

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Iname_Life_Aspect_exiled_brings_back_Spirits(bool yes)
    {
        var game = Start(new Do("One|Two|Bear", yes: yes));
        ObjectId[] dead = [Dead(game, Creature("One", type: "Spirit")), Dead(game, Creature("Two", type: "Spirit")), Dead(game, Creature("Bear"))];
        var it = Play(game, "Iname, Life Aspect", "{4}{G}{G}");
        Assert.Equal("4/4", PT(game, it));
        Dies(game, it);
        Assert.Equal(yes ? "Hand,Hand,Graveyard,Exile" : "Graveyard,Graveyard,Graveyard,Graveyard", Zones(game, [.. dead, it]));
    }

    [Theory]
    [InlineData(1, true, true)]
    [InlineData(1, false, false)]
    [InlineData(0, true, false)]
    public void Murk_Strider_and_Ulamogs_Reclaimer_process_an_opponents_card(int whose, bool yes, bool done)
    {
        var game = Start(new Do("Relic|Foe|Divination|Dead Bear", yes: yes));
        var foe = Foe(game);
        var relic = Put(game, Creature("Relic"), new PlayerId(whose), Zone.Exile);
        var it = Play(game, "Murk Strider", "{3}{U}");
        Assert.Equal("3/2 Colorless Creature Eldrazi Processor", Looks(game, it));
        Assert.Equal(done ? "Graveyard,Hand" : "Exile,Battlefield", Zones(game, relic, foe));
        game.MoveToZone(relic, Zone.Exile);
        var (spell, bear) = (Dead(game, "Divination"), Dead(game, Creature("Dead Bear")));
        it = Play(game, "Ulamog's Reclaimer", "{4}{U}");
        Assert.Equal("2/5 Colorless Creature Eldrazi Processor", Looks(game, it));
        Assert.Equal(done ? "Graveyard,Hand,Graveyard" : "Exile,Graveyard,Graveyard", Zones(game, relic, spell, bear));
    }

    [Theory]
    [InlineData(2, 2, true, true)]
    [InlineData(2, 1, true, false)]
    [InlineData(2, 2, false, false)]
    [InlineData(1, 2, true, false)]
    public void Ulamogs_Nullifier_counters_for_two_cards_processed(int theirs, int cards, bool yes, bool countered)
    {
        var game = Start(new Do("Relic|Threat", yes: yes));
        var exiled = Enumerable.Range(0, cards).Select(x => Put(game, Creature("Relic"), new PlayerId(x < theirs ? 1 : 0), Zone.Exile)).ToList();
        Next(game, P1);
        var threat = Cast(game, Creature("Threat"), P1, settle: false);
        var it = Play(game, "Ulamog's Nullifier", "{2}{U}{B}");
        Assert.Equal(("2/3 Colorless Creature Eldrazi Processor", true), (Looks(game, it), Has(game, it, "Flying")));
        Assert.Equal((countered ? Zone.Graveyard : Zone.Battlefield, countered ? 2 : 0), (In(game, threat), exiled.Count(x => In(game, x) == Zone.Graveyard)));
    }

    [Theory]
    [InlineData(2, true, true)]
    [InlineData(2, false, false)]
    [InlineData(1, true, false)]
    public void Surgespanner_returns_a_permanent_whenever_it_becomes_tapped(int lands, bool yes, bool done)
    {
        var game = Start(new Do("Foe|Stone", yes: yes));
        var it = Play(game, "Surgespanner", "{2}{U}{U}");
        Assert.Equal("2/2", PT(game, it));
        var (foe, stone) = (Foe(game), Put(game, Thing("Stone", "{1}", "Artifact"), P1));
        Lands(game, "Island", lands);
        Fight(game, [it]);
        Assert.Equal((done ? "Hand,Battlefield" : "Battlefield,Battlefield", done ? 2 : 0, 18), (Zones(game, foe, stone), Spent(game), Life(game, P1)));
        game.Emit(new Untapped(it));
        Settle(game);
        Lands(game, "Island", lands);
        game.Emit(new Tapped(it));
        Settle(game);
        Assert.Equal(done ? Zone.Hand : Zone.Battlefield, In(game, stone));
    }

    [Theory]
    [InlineData(true, 0, 1, true)]
    [InlineData(false, 0, 1, false)]
    [InlineData(true, 1, 1, false)]
    [InlineData(true, 0, 0, false)]
    public void Equilibrium_returns_a_creature_for_each_creature_spell_and_one(bool creature, int whose, int lands, bool done)
    {
        var game = Start(new Do("Foe"));
        Play(game, "Equilibrium", "{1}{U}{U}");
        var foe = Foe(game);
        Lands(game, "Island", lands);
        if (whose == 1)
            Next(game, P1);
        var spell = Spend(game, creature ? Creature("Spell") : Named("Divination"), creature ? "{1}{G}" : "{2}{U}", new PlayerId(whose), false);
        game.CheckStateAndTriggers();
        if (done)
            ResolveTop(game);
        Assert.Equal((done ? Zone.Hand : Zone.Battlefield, done ? 1 : 0, Zone.Stack), (In(game, foe), Spent(game), In(game, spell)));
    }

    [Theory]
    [InlineData(4, 3, false, "Hand,Battlefield", 4)]
    [InlineData(4, 3, true, "Graveyard,Battlefield", 3)]
    [InlineData(4, 2, false, "Hand,Graveyard", 3)]
    [InlineData(4, 0, false, "Hand,Graveyard", 1)]
    public void Relentless_Dead_pays_for_itself_and_for_another_Zombie(int lands, int x, bool stays, string zones, int spent)
    {
        var game = Start(out var me);
        var it = Play(game, "Relentless Dead", "{B}{B}");
        Assert.Equal(("2/2", true), (PT(game, it), Has(game, it, "Menace")));
        var other = Dead(game, Creature("Other", type: "Zombie", cost: "{2}{B}"));
        var bear = Dead(game, Creature("Bear", cost: "{2}{B}"));
        Lands(game, "Swamp", lands);
        me.Want("Relentless Dead|Bear|Other", number: x, no: stays ? "{B}" : null);
        Dies(game, it);
        Assert.Equal((zones, Zone.Graveyard), (Zones(game, it, other), In(game, bear)));
        Assert.Equal(spent, Spent(game));
    }

    [Theory]
    [InlineData("Plains", 2, true, 15)]
    [InlineData("Swamp", 2, true, 15)]
    [InlineData("Swamp", 1, true, 17)]
    [InlineData("Forest", 2, true, 17)]
    [InlineData("Swamp", 2, false, 17)]
    public void Alesha_brings_a_small_creature_into_the_attack(string land, int lands, bool yes, int life)
    {
        var game = Start(new Do("Big|Theirs|Small", yes: yes));
        var it = Play(game, "Alesha, Who Smiles at Death", "{2}{R}");
        Assert.Equal(("3/2", true), (PT(game, it), Has(game, it, "FirstStrike")));
        var (big, small, theirs) = (Dead(game, Creature("Big", 3, 1)), Dead(game, Creature("Small", 2, 5)), Dead(game, Creature("Theirs"), P1));
        Lands(game, land, lands);
        Fight(game, [it]);
        var done = life == 15;
        Assert.Equal((life, done ? "Graveyard,Graveyard,Battlefield" : "Graveyard,Graveyard,Graveyard", done ? 2 : 0), (Life(game, P1), Zones(game, big, theirs, small), Spent(game)));
        if (done)
            Assert.True(Tapped(game, small));
    }

    [Theory]
    [InlineData(3, true, true)]
    [InlineData(3, false, false)]
    [InlineData(2, true, false)]
    public void Teneb_raises_a_creature_from_any_graveyard(int lands, bool yes, bool done)
    {
        var game = Start(new Do("Theirs|Mine", yes: yes));
        var it = Play(game, "Teneb, the Harvester", "{3}{W}{B}{G}");
        Assert.Equal(("6/6", true), (PT(game, it), Has(game, it, "Flying")));
        var (mine, theirs) = (Dead(game, Creature("Mine")), Dead(game, Creature("Theirs"), P1));
        Lands(game, "Swamp", lands);
        Fight(game, [it]);
        Assert.Equal((14, done ? "Battlefield,Graveyard" : "Graveyard,Graveyard", done ? 3 : 0), (Life(game, P1), Zones(game, theirs, mine), Spent(game)));
        if (done)
            Assert.Equal(P0, Whose(game, theirs));
    }

    [Theory]
    [InlineData("Carrion Thrash", "{2}{B}{R}{G}", "4/4", 2, true, true)]
    [InlineData("Carrion Thrash", "{2}{B}{R}{G}", "4/4", 2, false, false)]
    [InlineData("Carrion Thrash", "{2}{B}{R}{G}", "4/4", 1, true, false)]
    [InlineData("Eternal Taskmaster", "{1}{B}", "2/3", 3, true, true)]
    [InlineData("Eternal Taskmaster", "{1}{B}", "2/3", 3, false, false)]
    [InlineData("Eternal Taskmaster", "{1}{B}", "2/3", 2, true, false)]
    [InlineData("Veinwitch Coven", "{2}{B}", "3/3", 1, true, true)]
    [InlineData("Veinwitch Coven", "{2}{B}", "3/3", 1, false, false)]
    [InlineData("Veinwitch Coven", "{2}{B}", "3/3", 0, true, false)]
    public void Carrion_Thrash_Eternal_Taskmaster_and_Veinwitch_Coven_bring_a_creature_to_the_hand(string name, string cost, string size, int lands, bool yes, bool done)
    {
        var game = Start(new Do("Theirs|Stone|Carrion Thrash|Dead Bear", yes: yes));
        var it = Play(game, name, cost);
        Assert.Equal((size, name.StartsWith("Eternal"), name.StartsWith("Vein")), (PT(game, it), Tapped(game, it), Has(game, it, "Menace")));
        game.Emit(new Untapped(it));
        ObjectId[] dead = [Dead(game, Creature("Dead Bear")), Dead(game, Thing("Stone", "{1}", "Artifact")), Dead(game, Creature("Theirs"), P1)];
        Lands(game, "Swamp", lands);
        if (name.StartsWith("Vein"))
            Spend(game, "Angel's Mercy", "{2}{W}{W}", P1);
        Assert.Equal("Graveyard,Graveyard,Graveyard", Zones(game, dead));
        if (name.StartsWith("Carrion"))
            Dies(game, it);
        else if (name.StartsWith("Eternal"))
            Fight(game, [it]);
        else
            Spend(game, "Angel's Mercy", "{2}{W}{W}");
        Assert.Equal((done ? "Hand,Graveyard,Graveyard" : "Graveyard,Graveyard,Graveyard", done ? lands : 0), (Zones(game, dead), Spent(game)));
    }

    [Fact]
    public void Carrion_Thrash_alone_in_the_graveyard_stays_there()
    {
        var game = Start();
        var it = Put(game, "Carrion Thrash");
        Lands(game, "Swamp", 2);
        Dies(game, it);
        Assert.Equal((Zone.Graveyard, 0), (In(game, it), Spent(game)));
    }

    [Theory]
    [InlineData("Dead Bear|Old Stone", true, "Exile,Hand,Graveyard")]
    [InlineData("Dead Bear|Old Stone", false, "Graveyard,Graveyard,Graveyard")]
    [InlineData("Golem", true, "Graveyard,Graveyard,Exile")]
    public void Master_Skald_trades_a_dead_creature_for_an_artifact(string wants, bool yes, string zones)
    {
        var game = Start(new Do(wants, yes: yes));
        ObjectId[] dead = [Dead(game, Creature("Dead Bear")), Dead(game, Thing("Old Stone", "{1}", "Artifact")), Dead(game, Thing("Golem", "{1}", "Artifact", "Creature"))];
        Assert.Equal("4/4", PT(game, Play(game, "Master Skald", "{4}{W}")));
        Assert.Equal(zones, Zones(game, dead));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Safe_Haven_gives_back_what_it_kept_as_it_is_sacrificed(bool yes)
    {
        var game = Start(new Do("Foe|Stolen|Mine", yes: yes));
        var haven = PlayLand(game, "Safe Haven");
        var (mine, stolen) = (Mine(game), Foe(game, "Stolen"));
        Cast(game, "Control Magic");
        Assert.Equal(P0, Whose(game, stolen));
        var foe = Foe(game);
        Pay(game, haven, "{2}{T}", "exile");
        game.Emit(new Untapped(haven));
        Pay(game, haven, "{2}{T}", "exile");
        Assert.Equal("Exile,Exile,Battlefield", Zones(game, mine, stolen, foe));
        Begin(game, Step.Upkeep, P1);
        Assert.Equal("Exile,Exile,Battlefield", Zones(game, mine, stolen, haven));
        Begin(game, Step.Upkeep);
        Assert.Equal(yes ? "Battlefield,Battlefield,Graveyard" : "Exile,Exile,Battlefield", Zones(game, mine, stolen, haven));
        if (yes)
            Assert.Equal((P0, P1), (Whose(game, mine), Whose(game, stolen)));
    }

    [Theory]
    [InlineData(true, "Hand,Hand,Exile")]
    [InlineData(false, "Graveyard,Graveyard,Graveyard")]
    public void Greenwarden_returns_a_card_as_it_enters_and_as_it_is_exiled_from_its_death(bool yes, string zones)
    {
        var game = Start(new Do("Theirs|Relic|Stone", yes: yes));
        var (relic, stone) = (Dead(game, Creature("Relic")), Dead(game, Thing("Stone", "{1}", "Artifact")));
        Dead(game, Creature("Theirs"), P1);
        var it = Play(game, "Greenwarden of Murasa", "{4}{G}{G}");
        Assert.Equal(("5/4", yes ? "Hand,Graveyard" : "Graveyard,Graveyard"), (PT(game, it), Zones(game, relic, stone)));
        Dies(game, it);
        Assert.Equal(zones, Zones(game, relic, stone, it));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Long_River_Lurker_lets_a_creature_through_and_blinks_it(bool yes)
    {
        var game = Start(new Do("Foe|Mine", yes: yes), new Do(yes: false));
        var (mine, frog, wall) = (Mine(game), Mine(game, "Frog", type: "Frog"), Foe(game, "Foe", 0, 4, "Frog"));
        Count(game, mine, "+1/+1", 1);
        var it = Play(game, "Long River Lurker", "{2}{U}");
        Assert.Equal(("2/3", true, true, false, false), (PT(game, it), Has(game, it, "Ward"), Has(game, frog, "Ward"), Has(game, mine, "Ward"), Has(game, wall, "Ward")));
        Fight(game, [mine, frog], (wall, mine));
        Assert.Equal((15, Zone.Battlefield, yes ? 0 : 1, !yes), (Life(game, P1), In(game, mine), Counters(game, mine), Tapped(game, mine)));
        Next(game, P1);
        Next(game, P0);
        game.Emit(new Untapped(mine));
        Fight(game, [mine], (wall, mine));
        Assert.Equal(15, Life(game, P1));
    }

    [Theory]
    [InlineData("{B}", Zone.Battlefield)]
    [InlineData("{B}{1}", Zone.Graveyard)]
    public void Long_River_Lurker_wards_other_Frogs_for_one(string extra, Zone zone)
    {
        var game = Start(null, new Do("Frog"));
        Put(game, "Long River Lurker");
        var frog = Mine(game, "Frog", type: "Frog");
        var murder = Put(game, "Murder", P1, Zone.Hand);
        game.Take(Ways(game, murder, "{1}{B}" + extra, P1).First(), P1);
        Settle(game);
        Assert.Equal(zone, In(game, frog));
    }

    // ---- Ral ----

    [Theory]
    [InlineData(false, true, 19, false)]
    [InlineData(true, false, 20, false)]
    [InlineData(true, true, 20, true)]
    public void Ral_Monsoon_Mage_flips_for_each_instant_and_sorcery(bool won, bool yes, int life, bool turns)
    {
        var game = Start(new Do("P1", yes: yes));
        var it = Play(game, "Ral, Monsoon Mage // Ral, Leyline Prodigy", "{1}{R}");
        Assert.Equal("1/3 Red Creature Human Wizard", Looks(game, it));
        Cast(game, Bear);
        Assert.Empty(Ways(game, Held(game, "Divination"), "{U}"));
        Toss(game, won);
        Spend(game, "Divination", "{1}{U}");
        Assert.Equal((life, 20), (Life(game), Life(game, P1)));
        Assert.Equal(turns ? "Blue Red Planeswalker Ral" : "1/3 Red Creature Human Wizard", Looks(game, it));
        if (turns)
            Assert.Equal(3, Counters(game, it, "loyalty"));
    }

    [Fact]
    public void Ral_Monsoon_Mage_killed_in_response_stays_dead()
    {
        var game = Start();
        var it = Put(game, "Ral, Monsoon Mage // Ral, Leyline Prodigy");
        Toss(game, true);
        Cast(game, "Opt", settle: false);
        game.CheckStateAndTriggers();
        game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Ral_Monsoon_Mage_rests_in_the_opponents_turn()
    {
        var game = Start();
        var it = Put(game, "Ral, Monsoon Mage // Ral, Leyline Prodigy");
        Next(game, P1);
        foreach (var won in new[] { true, false })
        {
            Toss(game, won);
            Cast(game, "Opt");
        }
        Assert.Equal((20, "1/3 Red Creature Human Wizard"), (Life(game), Looks(game, it)));
    }

    /// <summary>Ral turned after two spells of the turn: the first flip lost, the second won.</summary>
    static ObjectId Prodigy(Game game)
    {
        var it = Put(game, "Ral, Monsoon Mage // Ral, Leyline Prodigy");
        Toss(game, false);
        Cast(game, "Opt");
        Toss(game, true);
        Cast(game, "Opt");
        Assert.Equal((19, 4), (Life(game), Counters(game, it, "loyalty")));
        return it;
    }

    [Fact]
    public void Ral_Leyline_Prodigy_makes_spells_cheaper_until_the_next_turn()
    {
        var game = Start();
        var it = Prodigy(game);
        var spell = Held(game, "Divination");
        Assert.Empty(Ways(game, spell, "{1}{U}"));
        Pay(game, it, "", "+1");
        Assert.Equal(5, Counters(game, it, "loyalty"));
        Assert.NotEmpty(Ways(game, spell, "{1}{U}"));
        Assert.Empty(Ways(game, Put(game, Bear, P0, Zone.Hand), "{G}"));
        Next(game, P1);
        Assert.NotEmpty(Ways(game, Held(game, "Jace's Ingenuity"), "{2}{U}{U}"));
        Next(game, P0);
        Assert.Empty(Ways(game, spell, "{1}{U}"));
    }

    [Theory]
    [InlineData("Foe|P1", "{U}", 1, 19, 1)]
    [InlineData("P1", "{U}", 0, 18, 1)]
    [InlineData("P1", "{G}", 0, 18, 0)]
    public void Ral_Leyline_Prodigy_divides_two_damage_and_draws_beside_something_blue(string targets, string cost, int damage, int life, int drawn)
    {
        var game = Start(new Do(targets));
        var (it, foe) = (Prodigy(game), Foe(game));
        Mine(game, cost: cost);
        var hand = Hand(game);
        Pay(game, it, "", "damage divided");
        Assert.Equal((damage, life, hand + drawn, 2), (Damage(game, foe), Life(game, P1), Hand(game), Counters(game, it, "loyalty")));
    }

    [Fact]
    public void Ral_Leyline_Prodigy_exiles_eight_to_cast_from_freely_this_turn()
    {
        var game = Start(new Do("P1"));
        var it = Prodigy(game);
        var (ninth, shock, bear, other) = (Top(game, "Shock"), Top(game, "Shock"), Top(game, Creature("Free Bear")), Top(game, "Shock"));
        for (var i = 0; i < 5; i++)
            Top(game, "Forest");
        Count(game, it, "loyalty", 4);
        Pay(game, it, "", "eight cards");
        Assert.Equal("Exile,Exile,Exile,Library,Graveyard", Zones(game, shock, bear, other, ninth, it));
        Assert.Equal(20, Life(game, P1));
        Assert.Empty(Ways(game, bear, "{1}{G}"));
        Spend(game, shock, "");
        Assert.Equal(18, Life(game, P1));
        Next(game, P1);
        Assert.Empty(Ways(game, other, "{R}"));
    }

    // ---- Itself again, or flips ----

    [Theory]
    [InlineData("{3}{R}", true, true)]
    [InlineData("{2}{R}", true, false)]
    [InlineData("{3}{R}", false, false)]
    public void Lamplight_Phoenix_rises_over_evidence(string other, bool yes, bool back)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Lamplight Phoenix", "{1}{R}{R}");
        Assert.Equal(("3/3", true), (PT(game, it), Has(game, it, "Flying")));
        var evidence = Dead(game, Creature("Evidence", cost: other));
        Dies(game, it);
        Assert.Equal(back ? "Battlefield,Exile" : "Graveyard,Graveyard", Zones(game, it, evidence));
        if (back)
            Assert.True(Tapped(game, it));
    }

    [Theory]
    [InlineData(false, 2, true, true)]
    [InlineData(false, 1, true, false)]
    [InlineData(false, 2, false, false)]
    [InlineData(true, 2, true, true)]
    public void Tenacious_Dead_returns_to_its_owner_whoever_pays(bool stolen, int lands, bool yes, bool back)
    {
        var game = Start(new Do(yes: !stolen && yes), new Do("Tenacious Dead", yes: stolen && yes));
        var it = Play(game, "Tenacious Dead", "{B}");
        Assert.Equal("1/1", PT(game, it));
        if (stolen)
            Next(game, P1);
        if (stolen)
            Spend(game, "Control Magic", "{2}{U}{U}", P1);
        Assert.Equal(stolen ? P1 : P0, Whose(game, it));
        Lands(game, "Swamp", lands, stolen ? P1 : P0);
        Dies(game, it);
        Assert.Equal((back ? Zone.Battlefield : Zone.Graveyard, back ? 2 : 0), (In(game, it), Spent(game, stolen ? P1 : P0)));
        if (back)
            Assert.Equal((true, P0), (Tapped(game, it), Whose(game, it)));
    }

    [Fact]
    public void Tenacious_Dead_exiled_in_response_stays_away()
    {
        var game = Start();
        var it = Put(game, "Tenacious Dead");
        Lands(game, "Swamp", 2);
        game.MoveToZone(it, Zone.Graveyard);
        game.CheckStateAndTriggers();
        game.MoveToZone(it, Zone.Exile);
        Settle(game);
        Assert.Equal(Zone.Exile, In(game, it));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Wild_Wurm_and_Scoria_Wurm_stay_while_the_coin_is_kind(bool won)
    {
        var game = Start();
        Toss(game, won);
        var wild = Play(game, "Wild Wurm", "{3}{R}");
        Assert.Equal(won ? Zone.Battlefield : Zone.Hand, In(game, wild));
        if (won)
            Assert.Equal("5/4", PT(game, wild));
        Toss(game, !won);
        var scoria = Play(game, "Scoria Wurm", "{4}{R}");
        Assert.Equal((Zone.Battlefield, "7/7"), (In(game, scoria), PT(game, scoria)));
        Begin(game, Step.Upkeep, P1);
        Assert.Equal(Zone.Battlefield, In(game, scoria));
        Toss(game, won);
        Begin(game, Step.Upkeep);
        Assert.Equal(won ? Zone.Battlefield : Zone.Hand, In(game, scoria));
    }

    [Theory]
    [InlineData("{1}{G}", "{1}", Zone.Hand)]
    [InlineData("{1}{G}", "{1}{G}", Zone.Graveyard)]
    [InlineData("{1}", "{1}{G}", Zone.Graveyard)]
    public void Ringskipper_returns_to_the_hand_for_a_clash_won(string mine, string theirs, Zone zone)
    {
        var game = Start();
        var it = Play(game, "Ringskipper", "{1}{U}");
        Assert.Equal(("1/1", true), (PT(game, it), Has(game, it, "Flying")));
        Top(game, Creature("Top", cost: mine));
        Top(game, Creature("Their Top", cost: theirs), P1);
        Dies(game, it);
        Assert.Equal(zone, In(game, it));
    }

    [Theory]
    [InlineData("mine", 1, true, true)]
    [InlineData("mine", 1, false, false)]
    [InlineData("mine", 0, true, false)]
    [InlineData("token", 1, true, false)]
    [InlineData("foe", 1, true, false)]
    public void Squirrel_Sanctuary_returns_to_the_hand_as_a_nontoken_creature_dies(string which, int lands, bool yes, bool back)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Squirrel Sanctuary", "{G}");
        Assert.Equal("1 1/1 Green Creature Squirrel", Made(game));
        var victim = which == "foe" ? Foe(game) : which == "token" ? Tokens(game)[0].Id : Mine(game);
        Lands(game, "Forest", lands);
        Dies(game, victim);
        Assert.Equal((back ? Zone.Hand : Zone.Battlefield, back ? 1 : 0), (In(game, it), Spent(game)));
    }

    [Theory]
    [InlineData("Prize", true, Zone.Battlefield, Zone.Hand)]
    [InlineData("Prize", false, Zone.Exile, Zone.Battlefield)]
    [InlineData("Swamp", true, Zone.Exile, Zone.Battlefield)]
    public void Smugglers_Buggy_delivers_its_hidden_card_and_drives_home(string hidden, bool yes, Zone zone, Zone buggy)
    {
        var game = Start(new Do(hidden + "|Driver", yes: yes));
        var prize = Top(game, hidden == "Swamp" ? Named(hidden) : Creature(hidden, cost: "{6}{G}"));
        Top(game, "Plains");
        var it = Play(game, "Smuggler's Buggy", "{4}");
        Assert.Equal((Zone.Exile, 41, true), (In(game, prize), Library(game), HiddenInformation.Hidden(game.State, P1).Contains(prize)));
        Assert.Equal("Colorless Artifact Vehicle", Looks(game, it));
        var driver = Mine(game, "Driver");
        Pay(game, it, "", "crew");
        Assert.Equal(("5/5 Colorless Artifact Creature Vehicle", true), (Looks(game, it), Tapped(game, driver)));
        Fight(game, [it]);
        Assert.Equal((15, zone, buggy), (Life(game, P1), In(game, prize), In(game, it)));
    }

    [Theory]
    [InlineData(0, true, 17, Zone.Hand)]
    [InlineData(0, false, 20, Zone.Graveyard)]
    [InlineData(1, true, 20, Zone.Graveyard)]
    public void Blood_Operative_returns_for_three_life_as_its_player_surveils(int whose, bool yes, int life, Zone zone)
    {
        var game = Start(new Do("Theirs|Mine|Blood Operative", yes: yes));
        var (theirs, mine) = (Dead(game, Creature("Theirs"), P1), Dead(game, Creature("Mine")));
        var it = Play(game, "Blood Operative", "{1}{B}{B}");
        Assert.Equal(("3/1", true), (PT(game, it), Has(game, it, "Lifelink")));
        Assert.Equal(yes ? "Exile,Graveyard" : "Graveyard,Graveyard", Zones(game, theirs, mine));
        Dies(game, it);
        Cast(game, "Consider", new PlayerId(whose));
        Assert.Equal((life, zone), (Life(game), In(game, it)));
    }

    [Fact]
    public void Blood_Operative_surveilled_into_the_graveyard_sees_it()
    {
        var game = Start(new Do("Blood Operative"));
        var it = Top(game, "Blood Operative");
        Cast(game, "Consider");
        Assert.Equal((17, Zone.Hand), (Life(game), In(game, it)));
        Assert.Contains(game.Log, x => x is ZoneMoved moved && moved.Object == it && moved.To == Zone.Graveyard);
    }

    // ---- Combat ----

    [Theory]
    [InlineData("+1/+1", "+1/+1")]
    [InlineData("first strike", "first strike")]
    [InlineData("trample", "trample")]
    public void Assaultron_Dominator_spends_energy_on_attacking_artifact_creatures(string says, string kind)
    {
        var game = Start(new Do(says: says));
        var it = Play(game, "Assaultron Dominator", "{1}{R}");
        Assert.Equal(("2/2", 2), (PT(game, it), Energy(game)));
        var (robot, bear) = (Put(game, Thing("Robot", "{1}", "Artifact", "Creature"), P0), Mine(game));
        Fight(game, [it, robot, bear]);
        Assert.Equal((0, 1, 1, 0), (Energy(game), Counters(game, it, kind), Counters(game, robot, kind), Counters(game, bear, kind)));
        if (kind != "+1/+1")
            Assert.True(Has(game, robot, kind == "trample" ? "Trample" : "FirstStrike"));
        game.Emit(new Untapped(it));
        Fight(game, [it]);
        Assert.Equal(1, Counters(game, it, kind));
    }

    [Fact]
    public void Assaultron_Dominator_may_keep_its_energy()
    {
        var game = Start(new Do(yes: false));
        var it = Cast(game, "Assaultron Dominator");
        game.Emit(new SummoningSicknessCleared(P0));
        Fight(game, [it]);
        Assert.Equal((2, 0, 18), (Energy(game), game.State.Object(it).CounterMap.Values.Sum(), Life(game, P1)));
    }

    [Theory]
    [InlineData(true, true, 2)]
    [InlineData(true, false, 1)]
    [InlineData(false, true, 0)]
    public void Azra_Oddsmaker_bets_a_card_on_a_creature(bool card, bool yes, int hand)
    {
        var game = Start(new Do("Runner|Stake", yes: yes));
        var it = Play(game, "Azra Oddsmaker", "{1}{B}{R}");
        Assert.Equal("3/3", PT(game, it));
        var runner = Mine(game, "Runner");
        if (card)
            Put(game, Creature("Stake"), P0, Zone.Hand);
        Begin(game, Step.BeginCombat);
        foreach (var step in new[] { Step.DeclareAttackers, Step.DeclareBlockers, Step.CombatDamage, Step.EndCombat })
            Combat(game, step, [it, runner]);
        Assert.Equal((15, hand, card && yes ? 1 : 0), (Life(game, P1), Hand(game), Buried(game)));
        if (hand != 2)
            return;
        Hit(game, runner, P1, 1);
        Assert.Equal(4, Hand(game));
        Next(game, P1);
        Hit(game, runner, P1, 1);
        Assert.Equal(4, Hand(game));
    }

    [Theory]
    [InlineData(2, true, 17, 21, 1)]
    [InlineData(2, false, 20, 20, 0)]
    [InlineData(1, true, 20, 20, 0)]
    public void Krydle_slips_a_creature_through_and_robs_who_he_hits(int lands, bool yes, int theirs, int mine, int milled)
    {
        var game = Start(new Do("Foe|Krydle of Baldur's Gate", yes: yes));
        var it = Play(game, "Krydle of Baldur's Gate", "{U}{B}");
        Assert.Equal("1/3", PT(game, it));
        Count(game, it, "+1/+1", 1);
        var wall = Foe(game, "Wall", 0, 6);
        Lands(game, "Island", lands);
        Fight(game, [it], (wall, it));
        Assert.Equal((theirs, mine, milled, 40 - milled), (Life(game, P1), Life(game), Buried(game, P1), Library(game, P1)));
        Assert.Equal(milled, game.Log.Count(x => x is Scryed));
    }

    [Theory]
    [InlineData("Biblioplex Kraken", "{4}{U}", "4/5", null, true, true, 16)]
    [InlineData("Biblioplex Kraken", "{4}{U}", "4/5", null, false, true, 20)]
    [InlineData("Biblioplex Kraken", "{4}{U}", "4/5", null, true, false, 20)]
    [InlineData("Bloodmist Infiltrator", "{2}{B}", "3/1", null, true, true, 17)]
    [InlineData("Bloodmist Infiltrator", "{2}{B}", "3/1", null, false, true, 20)]
    [InlineData("Bloodmist Infiltrator", "{2}{B}", "3/1", null, true, false, 20)]
    [InlineData("Gravelgill Scoundrel", "{1}{U}", "1/3", "Vigilance", true, true, 19)]
    [InlineData("Gravelgill Scoundrel", "{1}{U}", "1/3", "Vigilance", false, true, 20)]
    [InlineData("Gravelgill Scoundrel", "{1}{U}", "1/3", "Vigilance", true, false, 20)]
    public void Kraken_Infiltrator_and_Scoundrel_use_another_creature_to_slip_through(string name, string cost, string size, string keyword, bool yes, bool other, int life)
    {
        var game = Start(new Do(name + "|Mine", yes: yes));
        var it = Play(game, name, cost);
        Assert.Equal((size, keyword is not null), (PT(game, it), Has(game, it, "Vigilance")));
        var wall = Foe(game, "Wall", 0, 6);
        var mine = other ? Mine(game) : default;
        Fight(game, [it], (wall, it));
        Assert.Equal((life, Zone.Battlefield), (Life(game, P1), In(game, it)));
        if (other)
            Assert.Equal((yes && name.StartsWith("B") ? name.StartsWith("Bib") ? Zone.Hand : Zone.Graveyard : Zone.Battlefield, yes && name.StartsWith("G")),
                (In(game, mine), In(game, mine) == Zone.Battlefield && Tapped(game, mine)));
        if (life == 20)
            return;
        Next(game, P1);
        Next(game, P0);
        foreach (var card in game.State.Battlefield.Where(x => x.Controller == P0 && x.Id != it).ToList())
            Dies(game, card.Id);
        game.Emit(new Untapped(it));
        Fight(game, [it], (wall, it));
        Assert.Equal(life, Life(game, P1));
    }

    [Fact]
    public void Biblioplex_Kraken_scries_three_as_it_enters()
    {
        var game = Start();
        Cast(game, "Biblioplex Kraken");
        Assert.Equal(3, Assert.Single(game.Log.OfType<Scryed>().Select(x => x.Top.Count + x.Bottom.Count)));
    }

    [Theory]
    [InlineData(1, true, 18)]
    [InlineData(1, false, 20)]
    [InlineData(0, true, 20)]
    public void Frenzied_Goblin_stops_a_blocker_for_a_red(int lands, bool yes, int life)
    {
        var game = Start(new Do("Wall", yes: yes));
        var it = Play(game, "Frenzied Goblin", "{R}");
        Assert.Equal("1/1", PT(game, it));
        Count(game, it, "+1/+1", 1);
        var (wall, foe) = (Foe(game, "Wall", 0, 6), Foe(game));
        Lands(game, "Mountain", lands);
        Fight(game, [it], (wall, it));
        Assert.Equal((life, 20 - life > 0, false), (Life(game, P1), Now(game, wall).Cant("Block"), Now(game, foe).Cant("Block")));
        Next(game, P1);
        Assert.False(Now(game, wall).Cant("Block"));
    }

    [Theory]
    [InlineData("Shock", "{R}", 0, 1, true)]
    [InlineData("Shock", "{R}", 1, 1, true)]
    [InlineData("Opt", "{U}", 0, 1, false)]
    [InlineData("Shock", "{R}", 0, 0, false)]
    public void Intimidator_Initiate_stops_a_blocker_for_each_red_spell_and_one(string spell, string cost, int whose, int lands, bool done)
    {
        var game = Start(new Do("Wall|P1"), new Do("P0"));
        Assert.Equal("1/1", PT(game, Play(game, "Intimidator Initiate", "{R}")));
        var (wall, mine) = (Foe(game, "Wall", 0, 6), Mine(game));
        Lands(game, "Forest", lands);
        Spend(game, spell, cost, new PlayerId(whose));
        Assert.Equal((done, done ? 1 : 0), (Now(game, wall).Cant("Block"), Spent(game)));
        var before = Life(game, P1);
        Fight(game, [mine], (wall, mine));
        Assert.Equal(done ? 2 : 0, before - Life(game, P1));
        Next(game, P1);
        Assert.False(Now(game, wall).Cant("Block"));
    }

    [Theory]
    [InlineData(true, 3, "3 Colorless Artifact Treasure")]
    [InlineData(false, 3, "")]
    public void Ruthless_Technomancer_sells_a_creature_by_its_power(bool yes, int power, string made)
    {
        var game = Start(new Do("Ruthless Technomancer|Mine", yes: yes));
        var mine = Mine(game, "Mine", power - 1, 1);
        Count(game, mine, "+1/+1", 1);
        var it = Play(game, "Ruthless Technomancer", "{3}{B}");
        Assert.Equal(("2/4", made, yes ? Zone.Graveyard : Zone.Battlefield), (PT(game, it), Made(game), In(game, mine)));
    }

    [Theory]
    [InlineData(3, "Two", 2)]
    [InlineData(1, "One", 1)]
    [InlineData(1, "Two", 0)]
    [InlineData(0, "None", 0)]
    public void Ruthless_Technomancer_raises_a_creature_for_as_many_artifacts_as_its_power(int artifacts, string wanted, int spent)
    {
        var game = Start(new Do(wanted + "|Stone", number: 2));
        var it = Put(game, "Ruthless Technomancer");
        var dead = Dead(game, Creature(wanted, wanted switch { "None" => 0, "One" => 1, _ => 2 }, 5));
        for (var i = 0; i < artifacts; i++)
            Put(game, Thing("Stone", "{1}", "Artifact"), P0);
        if (spent == 0)
        {
            Assert.False(Offered(game, it, "{2}{B}", "return"));
            return;
        }
        Pay(game, it, "{2}{B}", "return");
        Assert.Equal((Zone.Battlefield, artifacts - spent), (In(game, dead), On(game, "Stone")));
    }

    [Theory]
    [InlineData(2, true, 2, 16)]
    [InlineData(0, true, 0, 16)]
    [InlineData(2, false, 0, 20)]
    public void Elenda_and_Azor_draw_x_and_make_a_Knight_for_each_card_drawn(int more, bool yes, int drawn, int life)
    {
        var game = Start(new Do(yes: yes), new Do(yes: false));
        var it = Play(game, "Elenda and Azor", "{3}{W}{U}{B}");
        Assert.Equal(("6/6", true, true), (PT(game, it), Has(game, it, "Flying"), Has(game, it, "Ward")));
        foreach (var land in new[] { "Plains", "Island", "Swamp" })
            Put(game, land);
        Lands(game, "Forest", more);
        Fight(game, [it]);
        Assert.Equal((drawn, 14), (Hand(game), Life(game, P1)));
        if (drawn > 0)
            Assert.Equal(3 + more, Spent(game));
        Begin(game, Step.End);
        Assert.Equal((drawn > 0 ? "2 1/1 Black Creature Knight Vampire" : "", life), (Made(game), Life(game)));
        Assert.True(Tokens(game).All(x => Has(game, x.Id, "Lifelink")));
        Next(game, P1);
        Cast(game, "Opt");
        Begin(game, Step.End, P1);
        Assert.Equal((drawn + (yes ? 1 : 0), yes ? life - 4 : 20), (Tokens(game).Count, Life(game)));
    }

    [Theory]
    [InlineData(1, true, 2)]
    [InlineData(1, false, 0)]
    [InlineData(0, true, 0)]
    public void Go_Shintai_of_Shared_Purpose_makes_a_Spirit_for_each_Shrine(int lands, bool yes, int spirits)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Go-Shintai of Shared Purpose", "{3}{W}");
        Assert.Equal(("1/3", true), (PT(game, it), Has(game, it, "Vigilance")));
        Put(game, Thing("Shrine", "{1}", "Enchantment") with { Subtypes = ["Shrine"] }, P0);
        Put(game, Thing("Their Shrine", "{1}", "Enchantment") with { Subtypes = ["Shrine"] }, P1);
        Lands(game, "Swamp", lands);
        Begin(game, Step.End, P1);
        Assert.Equal(0, Spent(game));
        Begin(game, Step.End);
        Assert.Equal((spirits == 0 ? "" : "2 1/1 Colorless Creature Spirit", spirits == 0 ? 0 : 1), (Made(game), Spent(game)));
    }

    [Theory]
    [InlineData("{C}", true, 2)]
    [InlineData("{G}", true, 0)]
    [InlineData("{C}", false, 0)]
    public void Vile_Redeemer_makes_Scions_of_the_nontoken_dead_as_it_is_cast(string extra, bool yes, int scions)
    {
        var game = Start(new Do(yes: yes));
        Dies(game, Mine(game));
        Next(game, P1);
        Cast(game, "Raise the Alarm");
        Dies(game, Tokens(game)[0].Id);
        Dies(game, Tokens(game)[0].Id);
        foreach (var dead in new[] { Mine(game), Mine(game), Foe(game) })
            Dies(game, dead);
        var it = Held(game, "Vile Redeemer");
        game.Take(Ways(game, it, "{2}{G}" + extra).First(), P0);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal((scions == 0 ? "" : "2 1/1 Colorless Creature Eldrazi Scion", Zone.Stack), (Made(game), In(game, it)));
        Settle(game);
        Assert.Equal("3/3 Colorless Creature Eldrazi", Looks(game, it));
        if (scions == 0)
            return;
        Next(game, P0);
        Spend(game, Thing("Rock", "{2}", "Artifact"), "");
        Assert.Empty(Tokens(game));
    }

    // ---- Tokens that are copies ----

    [Theory]
    [InlineData("Suntail Hawk", true, "1 3/3 White Artifact Creature Bird Golem")]
    [InlineData("Mind Stone", true, "1 3/3 Colorless Artifact Creature Golem")]
    [InlineData("Suntail Hawk", false, "")]
    [InlineData("Divination", true, "")]
    public void Nexus_of_Becoming_builds_a_Golem_of_an_exiled_card(string top, bool yes, string made)
    {
        var game = Start(new Do(top, yes: yes));
        Play(game, "Nexus of Becoming", "{6}");
        var card = Top(game, top);
        Begin(game, Step.BeginCombat, P1);
        Assert.Equal(0, Hand(game));
        Begin(game, Step.BeginCombat);
        Assert.Equal((made, made == "" ? Zone.Hand : Zone.Exile), (Made(game), In(game, card)));
        if (made == "")
            return;
        var golem = Tokens(game)[0].Id;
        game.Emit(new SummoningSicknessCleared(P0));
        if (top == "Mind Stone")
            Assert.Equal("C", TapsFor(game, golem));
        else
            Assert.True(Has(game, golem, "Flying"));
        Top(game, top == "Mind Stone" ? "Suntail Hawk" : "Mind Stone");
        Begin(game, Step.BeginCombat);
        Assert.Equal("1 3/3 Colorless Artifact Creature Golem; 1 3/3 White Artifact Creature Bird Golem", Made(game));
    }

    [Theory]
    [InlineData("Suntail Hawk", 3, true)]
    [InlineData("Suntail Hawk", 2, false)]
    [InlineData("Divination", 3, false)]
    public void Hashaton_embalms_a_discarded_creature_for_three(string card, int lands, bool done)
    {
        var game = Start();
        Assert.Equal("1/3", PT(game, Play(game, "Hashaton, Scarab's Fist", "{W}{B}")));
        Lands(game, "Island", lands);
        game.Discard(P1, Held(game, "Suntail Hawk", P1));
        var held = Held(game, card);
        game.Discard(P0, held);
        Settle(game);
        Assert.Equal((done ? "1 4/4 Black Creature Zombie" : "", done ? 3 : 0, Zone.Graveyard), (Made(game), Spent(game), In(game, held)));
        if (done)
            Assert.Equal((true, true), (Tapped(game, Tokens(game)[0].Id), Has(game, Tokens(game)[0].Id, "Flying")));
    }

    [Theory]
    [InlineData(2, true, true)]
    [InlineData(2, false, false)]
    [InlineData(1, true, false)]
    public void Minion_Reflector_copies_what_enters_for_a_turn(int lands, bool yes, bool copied)
    {
        var game = Start(new Do(yes: yes));
        Play(game, "Minion Reflector", "{5}");
        Lands(game, "Swamp", lands);
        Occur(game, "my token comes");
        Occur(game, "their creature comes");
        Assert.Equal(0, Spent(game));
        var hawk = Put(game, "Suntail Hawk");
        Count(game, hawk, "+1/+1", 1);
        Assert.Equal((copied ? "1 1/1 White Creature Bird" : "", copied ? 2 : 0), (Made(game), Spent(game)));
        Assert.True(Tokens(game).All(x => Has(game, x.Id, "Haste") && Has(game, x.Id, "Flying")));
        Assert.False(Has(game, hawk, "Haste"));
        Begin(game, Step.End, P1);
        Assert.Equal((0, Zone.Battlefield), (Tokens(game).Count, In(game, hawk)));
    }

    [Fact]
    public void Minion_Reflector_copies_what_has_left_again()
    {
        var game = Start();
        Put(game, "Minion Reflector");
        Lands(game, "Swamp", 2);
        var hawk = Put(game, "Suntail Hawk");
        game.CheckStateAndTriggers();
        game.MoveToZone(hawk, Zone.Graveyard);
        Settle(game);
        Assert.Equal("1 1/1 White Creature Bird", Made(game));
    }

    [Theory]
    [InlineData("Sorcerer's Broom", "{2}", "2/1", 3, "sacrifice", "sacrifice it", "1 2/1 Colorless Artifact Creature Spirit")]
    [InlineData("Copy Catchers", "{1}{U}", "2/1", 2, "surveil", "draw", "1 2/1 Blue Creature Faerie")]
    [InlineData("Mishra's Self-Replicator", "{5}", "2/2", 1, "artifact spell", "draw", "1 2/2 Colorless Artifact Creature AssemblyWorker")]
    public void Broom_Catchers_and_Self_Replicator_copy_themselves_for_a_price(string name, string cost, string size, int price, string what, string other, string made)
    {
        foreach (var (lands, yes, happens) in new[] { (price, true, what), (price - 1, true, what), (price, false, what), (price, true, other) })
        {
            var game = Start(new Do("Victim", yes: yes));
            var it = Play(game, name, cost);
            Assert.Equal(size, PT(game, it));
            Count(game, it, "+1/+1", 1);
            Lands(game, "Island", lands);
            Occur(game, happens, it);
            var done = lands == price && yes && happens == what;
            Assert.Equal((done ? made : "", done ? price : 0), (Made(game), Spent(game)));
            if (!done)
                continue;
            Lands(game, "Island", 2 * price);
            Occur(game, what, it);
            Assert.Equal((made.Replace("1 2/", "3 2/"), 3 * price, name == "Copy Catchers"), (Made(game), Spent(game), Has(game, Tokens(game)[0].Id, "Flying")));
        }
    }

    [Theory]
    [InlineData(true, 0, true)]
    [InlineData(false, 0, false)]
    [InlineData(true, 1, false)]
    public void Dreadfeast_Demon_eats_a_creature_to_multiply(bool prey, int whose, bool done)
    {
        var game = Start(new Do("Dreadfeast Demon|Mine", yes: false));
        var it = Play(game, "Dreadfeast Demon", "{5}{B}{B}");
        var mine = prey ? Mine(game) : default;
        Begin(game, Step.End, new PlayerId(whose));
        Assert.Equal((done ? "1 6/6 Black Creature Demon" : "", Zone.Battlefield), (Made(game), In(game, it)));
        if (prey)
            Assert.Equal(done ? Zone.Graveyard : Zone.Battlefield, In(game, mine));
        if (done)
            Assert.True(Has(game, Tokens(game)[0].Id, "Flying"));
    }

    // ---- Other tokens ----

    /// <summary>Something happens that a card waits for.</summary>
    static void Occur(Game game, string what, ObjectId it = default)
    {
        switch (what)
        {
            case "their creature dies": Dies(game, Foe(game)); return;
            case "my creature dies": Dies(game, Mine(game)); return;
            case "my creature comes": Mine(game, "Comer"); Settle(game); return;
            case "their creature comes": Foe(game, "Comer"); Settle(game); return;
            case "my legend comes": Put(game, Legend("Legend"), P0); Settle(game); return;
            case "my token comes": Spend(game, "Dragon Fodder", "{1}{R}"); Assert.Equal(2, On(game, "Goblin")); foreach (var x in Tokens(game)) game.Emit(new ObjectCeased(x.Id)); return;
            case "my life": Spend(game, "Angel's Mercy", "{2}{W}{W}"); return;
            case "their life": Spend(game, "Angel's Mercy", "{2}{W}{W}", P1); return;
            case "my discard": game.Discard(P0, Held(game, "Forest")); Settle(game); return;
            case "my creature discarded": game.Discard(P0, Put(game, Bear, P0, Zone.Hand)); Settle(game); return;
            case "their discard": game.Discard(P1, Held(game, "Forest", P1)); Settle(game); return;
            case "cycling": Pay(game, Held(game, "Censor"), "{U}", "cycling"); return;
            case "draw": Spend(game, "Opt", "{U}"); return;
            case "their draw": Spend(game, "Opt", "{U}", P1); return;
            case "surveil": Spend(game, "Consider", "{U}"); return;
            case "red spell": Spend(game, "Raid Bombardment", "{2}{R}"); return;
            case "their red spell": Spend(game, "Shock", "{R}", P1); return;
            case "artifact spell": Spend(game, Thing("Rock", "{1}", "Artifact"), "{1}"); return;
            case "creature spell": Spend(game, Bear, "{1}{G}"); return;
            case "merfolk spell": Spend(game, Creature("Fish", type: "Merfolk", cost: "{U}"), "{U}"); return;
            case "kobold spell": Spend(game, Creature("Kob", type: "Kobold", cost: "{R}"), "{R}"); return;
            case "sacrifice": game.Sacrifice(P0, Mine(game, "Victim")); Settle(game); return;
            case "their sacrifice": game.Sacrifice(P1, Foe(game, "Victim")); Settle(game); return;
            case "sacrifice it": game.Sacrifice(P0, it); Settle(game); return;
            default: throw new ArgumentException(what);
        }
    }

    [Theory]
    [InlineData("Digsite Engineer", "{2}{W}", "Forest", 2, "artifact spell", "creature spell", "1 2/2 Colorless Artifact Creature Construct", null)]
    [InlineData("Haunted Library", "{1}{W}", "Forest", 1, "their creature dies", "my creature dies", "1 1/1 White Creature Spirit", "Flying")]
    [InlineData("Spirit Bonds", "{1}{W}", "Plains", 1, "my creature comes", "my token comes", "1 1/1 White Creature Spirit", "Flying")]
    [InlineData("Spirit Bonds", "{1}{W}", "Plains", 1, "my creature comes", "their creature comes", "1 1/1 White Creature Spirit", "Flying")]
    [InlineData("Jedit Ojanen, Mercenary", "{1}{W}{U}", "Forest", 1, "my legend comes", "my creature comes", "1 2/2 Green Creature Cat Warrior", "Forestwalk")]
    [InlineData("Drake Haven", "{2}{U}", "Forest", 1, "cycling", "their discard", "1 2/2 Blue Creature Drake", "Flying")]
    [InlineData("Drake Haven", "{2}{U}", "Forest", 1, "my discard", "draw", "1 2/2 Blue Creature Drake", "Flying")]
    [InlineData("Spirit Cairn", "{2}{W}", "Plains", 1, "my discard", "draw", "1 1/1 White Creature Spirit", "Flying")]
    [InlineData("Spirit Cairn", "{2}{W}", "Plains", 1, "their discard", "their draw", "1 1/1 White Creature Spirit", "Flying")]
    [InlineData("Trudge Garden", "{2}{G}", "Plains", 2, "my life", "their life", "1 4/4 Green Creature Beast Fungus", "Trample")]
    [InlineData("Goblinslide", "{2}{R}", "Plains", 1, "draw", "creature spell", "1 1/1 Red Creature Goblin", "Haste")]
    [InlineData("Goblinslide", "{2}{R}", "Plains", 1, "artifact spell", "their draw", "1 1/1 Red Creature Goblin", "Haste")]
    [InlineData("Rohgahh, Kher Keep Overlord", "{3}{B}{R}", "Plains", 2, "kobold spell", "creature spell", "1 4/4 Red Creature Dragon", "Flying")]
    [InlineData("Myrsmith", "{1}{W}", "Swamp", 1, "artifact spell", "draw", "1 1/1 Colorless Artifact Creature Myr", null)]
    [InlineData("Wharf Infiltrator", "{1}{U}", "Swamp", 2, "my creature discarded", "my discard", "1 3/2 Colorless Creature Eldrazi Horror", null)]
    [InlineData("Emperor Mihail II", "{1}{U}{U}", "Swamp", 1, "merfolk spell", "creature spell", "1 1/1 Blue Creature Merfolk", null)]
    public void A_token_for_a_price(string name, string cost, string land, int price, string what, string other, string made, string keyword)
    {
        foreach (var (lands, yes, happens) in new[] { (price + 1, true, what), (price - 1, true, what), (price, false, what), (price, true, other) })
        {
            var game = Start(new Do(yes: yes));
            Play(game, name, cost);
            Lands(game, land, lands);
            Occur(game, happens);
            var done = lands > price && yes && happens == what;
            Assert.Equal((done ? made : "", done ? price : 0), (Made(game), Spent(game)));
            if (done && keyword is not null)
                Assert.True(Has(game, Tokens(game)[0].Id, keyword), keyword);
        }
    }

    [Fact]
    public void Digsite_Engineer_builds_before_the_artifact_is_there()
    {
        var game = Start();
        Assert.Equal("3/3", PT(game, Put(game, "Digsite Engineer")));
        Lands(game, "Plains", 2);
        Spend(game, Thing("Rock", "{1}", "Artifact"), "{1}", settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal("1 1/1 Colorless Artifact Creature Construct", Made(game));
        Settle(game);
        Put(game, Thing("Their Rock", "{1}", "Artifact"), P1);
        Assert.Equal("1 2/2 Colorless Artifact Creature Construct", Made(game));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(1)]
    [InlineData(0)]
    public void Militias_Pride_musters_a_Soldier_beside_each_attacker(int soldiers)
    {
        var game = Start();
        Assert.Equal("White Enchantment Kindred Kithkin", Looks(game, Play(game, "Militia's Pride", "{1}{W}")));
        var team = new[] { Mine(game, "One"), Mine(game, "Two") };
        Lands(game, "Plains", soldiers);
        Fight(game, team);
        Assert.Equal((soldiers == 0 ? "" : $"{soldiers} 1/1 White Creature Kithkin Soldier", soldiers, 16 - soldiers), (Made(game), Spent(game), Life(game, P1)));
        Assert.True(Tokens(game).All(x => x.Tapped));
        if (soldiers < 2)
            return;
        Next(game, P1);
        Next(game, P0);
        var before = Tokens(game).Count;
        foreach (var x in game.State.Battlefield.ToList())
            game.Emit(new Untapped(x.Id));
        Fight(game, [Tokens(game)[0].Id]);
        Assert.Equal((before, 0), (Tokens(game).Count, Spent(game)));
    }

    [Theory]
    [InlineData(2, true, 17)]
    [InlineData(2, false, 19)]
    [InlineData(1, true, 19)]
    public void Carefree_Swinemaster_brings_a_Boar_along(int lands, bool yes, int life)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Carefree Swinemaster", "{2}{G}");
        Assert.Equal("1/4", PT(game, it));
        Lands(game, "Forest", lands);
        Fight(game, [it]);
        Assert.Equal((life, life == 17 ? "1 2/2 Green Creature Boar" : "", life == 17 ? 2 : 0), (Life(game, P1), Made(game), Spent(game)));
        Assert.True(Tokens(game).All(x => x.Tapped));
    }

    [Theory]
    [InlineData(1, true, true, true)]
    [InlineData(1, true, false, false)]
    [InlineData(1, false, true, false)]
    [InlineData(0, true, true, false)]
    public void Sokenzan_Smelter_recasts_an_artifact_as_a_Construct(int lands, bool artifact, bool yes, bool done)
    {
        var game = Start(new Do(yes: yes));
        Assert.Equal("2/2", PT(game, Play(game, "Sokenzan Smelter", "{1}{R}")));
        var stone = artifact ? Put(game, Thing("Stone", "{1}", "Artifact"), P0) : default;
        Lands(game, "Swamp", lands);
        Begin(game, Step.BeginCombat, P1);
        Assert.Equal(0, Spent(game));
        Begin(game, Step.BeginCombat);
        Assert.Equal((done ? "1 3/1 Red Artifact Creature Construct" : "", done ? 1 : 0), (Made(game), Spent(game)));
        if (artifact)
            Assert.Equal(done ? Zone.Graveyard : Zone.Battlefield, In(game, stone));
        if (done)
            Assert.True(Has(game, Tokens(game)[0].Id, "Haste"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_Fantasticar_drives_on_spells_and_falls_to_pieces_with_the_fourth(bool yes)
    {
        var game = Start(new Do(yes: yes));
        // Casting it is the first noncreature spell of the turn.
        var it = Play(game, "The Fantasticar", "{3}");
        Assert.Equal(("Colorless Artifact Vehicle", true), (Looks(game, it), Has(game, it, "Flying")));
        Cast(game, Bear);
        Assert.Equal("Colorless Artifact Vehicle", Looks(game, it));
        Cast(game, "Opt");
        Assert.Equal(yes ? "4/4 Colorless Artifact Creature Vehicle" : "Colorless Artifact Vehicle", Looks(game, it));
        Cast(game, "Opt");
        Assert.Equal((Zone.Battlefield, ""), (In(game, it), Made(game)));
        Cast(game, "Opt");
        Assert.Equal((yes ? Zone.Graveyard : Zone.Battlefield, yes ? "4 4/4 Colorless Artifact Creature Construct" : ""), (In(game, it), Made(game)));
        Assert.True(Tokens(game).All(x => Has(game, x.Id, "Flying") && Has(game, x.Id, "Haste")));
    }

    [Fact]
    public void The_Fantasticar_is_a_creature_until_the_end_of_turn()
    {
        var game = Start();
        var it = Put(game, "The Fantasticar");
        Cast(game, "Opt");
        Fight(game, [it]);
        Assert.Equal(16, Life(game, P1));
        Next(game, P1);
        Assert.Equal("Colorless Artifact Vehicle", Looks(game, it));
    }

    [Theory]
    [InlineData("{3}{R}", true, 2, 4)]
    [InlineData("{2}{R}", true, 0, 2)]
    [InlineData("{R}", true, 0, 0)]
    [InlineData("{3}{R}", false, 0, 0)]
    public void Izoni_collects_evidence_for_two_Spiders_as_it_enters_and_attacks(string cost, bool yes, int first, int then)
    {
        var game = Start(new Do(yes: yes));
        var dead = Dead(game, Creature("Evidence", cost: cost));
        var it = Play(game, "Izoni, Center of the Web", "{4}{B}{G}");
        Assert.Equal(("5/4", true, first, yes && first > 0 ? Zone.Exile : Zone.Graveyard), (PT(game, it), Has(game, it, "Menace"), Tokens(game).Count, In(game, dead)));
        Dead(game, Creature("Evidence", cost: cost));
        Fight(game, [it]);
        Assert.Equal(then == 0 ? "" : $"{then} 2/1 Black Green Creature Spider", Made(game));
        Assert.True(Tokens(game).All(x => Has(game, x.Id, "Reach") && Has(game, x.Id, "Menace")));
    }

    [Fact]
    public void Izoni_eats_four_tokens_for_cards()
    {
        var game = Start(new Do("Top"));
        var it = Put(game, "Izoni, Center of the Web");
        Cast(game, "Dragon Fodder");
        Cast(game, "Raise the Alarm");
        var one = Tokens(game)[0].Id;
        game.Emit(new ObjectCeased(one));
        Mine(game);
        Assert.False(Offered(game, it, "", "surveil"));
        Cast(game, "Raise the Alarm");
        var top = Top(game, Creature("Top"));
        Pay(game, it, "", "surveil");
        Assert.Equal((1, 2, 22, Zone.Graveyard), (Tokens(game).Count, Hand(game), Life(game), In(game, top)));
    }

    [Fact]
    public void Spirit_Bonds_sells_any_Spirit_for_an_indestructible_creature()
    {
        var game = Start(new Do("Ghost|Mine"));
        var bonds = Put(game, "Spirit Bonds");
        var mine = Mine(game);
        Assert.False(Offered(game, bonds, "{1}{W}", "indestructible"));
        var ghost = Mine(game, "Ghost", type: "Spirit");
        Mine(game, "Ghost", type: "Spirit");
        Settle(game);
        Pay(game, bonds, "{1}{W}", "indestructible");
        Assert.Equal((Zone.Graveyard, true, 1), (In(game, ghost), Has(game, mine, "Indestructible"), On(game, "Ghost")));
        Next(game, P1);
        Assert.False(Has(game, mine, "Indestructible"));
    }

    [Fact]
    public void Jedit_Ojanen_brings_a_Warrior_as_he_enters_and_it_walks_in_forests()
    {
        var game = Start();
        Lands(game, "Forest", 2);
        var it = Spend(game, "Jedit Ojanen, Mercenary", "{1}{W}{U}");
        Assert.Equal(("3/3", "1 2/2 Green Creature Cat Warrior", 1), (PT(game, it), Made(game), Spent(game)));
        game.Emit(new SummoningSicknessCleared(P0));
        var (cat, wall) = (Tokens(game)[0].Id, Foe(game, "Wall", 0, 6));
        Fight(game, [cat], (wall, cat));
        Assert.Equal(20, Life(game, P1));
        game.Emit(new Untapped(cat));
        Put(game, "Forest", P1);
        Fight(game, [cat], (wall, cat));
        Assert.Equal(18, Life(game, P1));
    }

    [Fact]
    public void Drake_Haven_sees_one_event_in_a_cycled_card()
    {
        var game = Start();
        Put(game, "Drake Haven");
        Lands(game, "Forest", 3);
        Occur(game, "cycling");
        Assert.Equal(("1 2/2 Blue Creature Drake", 1, 1), (Made(game), Spent(game), Hand(game)));
    }

    [Fact]
    public void Rohgahh_leads_Kobolds_and_gathers_them_around_Dragons()
    {
        var game = Start(new Do(yes: false));
        var it = Play(game, "Rohgahh, Kher Keep Overlord", "{3}{B}{R}");
        var (mine, foe) = (Mine(game, type: "Kobold"), Foe(game, type: "Kobold"));
        Assert.Equal(("4/4", "4/4", "2/2"), (PT(game, it), PT(game, mine), PT(game, foe)));
        Spend(game, Creature("Drake", type: "Dragon", cost: "{R}"), "{R}");
        Assert.Equal(("1 2/3 Red Creature Kobold", 1), (Made(game), On(game, "Kobolds of Kher Keep")));
    }

    [Fact]
    public void Awaken_the_Sky_Tyrant_wakes_once_as_an_opponents_source_hurts_its_player()
    {
        var game = Start(new Do(yes: false));
        var it = Play(game, "Awaken the Sky Tyrant", "{3}{R}");
        Hit(game, Mine(game), P0, 1);
        var (one, two) = (Foe(game), Foe(game));
        Hit(game, one, P1, 1);
        Assert.Equal((Zone.Battlefield, ""), (In(game, it), Made(game)));
        Next(game, P1);
        Fight(game, [one, two]);
        Assert.Equal((15, Zone.Graveyard, "1 5/5 Red Creature Dragon", true), (Life(game), In(game, it), Made(game), Has(game, Tokens(game)[0].Id, "Flying")));
    }

    [Fact]
    public void Awaken_the_Sky_Tyrant_gone_wakes_nothing()
    {
        var game = Start();
        var it = Put(game, "Awaken the Sky Tyrant");
        game.DealDamage(Foe(game), TargetRef.Of(P0), 1, false);
        game.CheckStateAndTriggers();
        Assert.Equal("", Made(game));
        game.MoveToZone(it, Zone.Hand);
        Settle(game);
        Assert.Equal(("", Zone.Hand), (Made(game), In(game, it)));
    }

    const string Treasure = "1 Colorless Artifact Treasure";

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Scuzzback_Scrounger_blights_for_a_Treasure(bool yes)
    {
        var game = Start(new Do("Mine", yes: yes));
        var it = Play(game, "Scuzzback Scrounger", "{1}{R}");
        var mine = Mine(game);
        Begin(game, Step.Main2);
        Begin(game, Step.Main1, P1);
        Assert.Equal("", Made(game));
        Begin(game, Step.Main1);
        Assert.Equal(("3/2", yes ? "1/1" : "2/2", yes ? Treasure : ""), (PT(game, it), PT(game, mine), Made(game)));
        if (yes)
            Spend(game, Creature("Cub", cost: "{W}"), "");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Zhentarim_Bandit_pays_a_life_for_a_Treasure(bool yes)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Zhentarim Bandit", "{1}{B}");
        Assert.Equal("2/1", PT(game, it));
        Fight(game, [it]);
        Assert.Equal((yes ? 19 : 20, yes ? Treasure : "", 18), (Life(game), Made(game), Life(game, P1)));
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Ashnod_Flesh_Mechanist_trades_a_creature_for_a_Powerstone(bool yes, bool other)
    {
        var game = Start(new Do("Ashnod, Flesh Mechanist|Mine", yes: yes));
        var it = Play(game, "Ashnod, Flesh Mechanist", "{B}");
        Assert.Equal(("1/1", true), (PT(game, it), Has(game, it, "Deathtouch")));
        var mine = other ? Mine(game) : default;
        Fight(game, [it]);
        var done = yes && other;
        Assert.Equal((done ? "1 Colorless Artifact Powerstone" : "", Zone.Battlefield), (Made(game), In(game, it)));
        Assert.True(Tokens(game).All(x => x.Tapped) && (!done || In(game, mine) == Zone.Graveyard));
    }

    [Fact]
    public void Ashnod_Flesh_Mechanist_and_Rank_Officer_use_the_dead()
    {
        var game = Start(new Do("Ashnod, Flesh Mechanist|Stone|Dead Bear"));
        var it = Put(game, "Ashnod, Flesh Mechanist");
        Dead(game, Creature("Theirs"), P1);
        var stone = Dead(game, Thing("Stone", "{1}", "Artifact"));
        Assert.False(Offered(game, it, "{5}", "zombie"));
        var bear = Dead(game, Creature("Dead Bear"));
        Pay(game, it, "{5}", "zombie");
        Assert.Equal(("1 3/3 Colorless Artifact Creature Zombie", true, Zone.Exile, Zone.Graveyard), (Made(game), Tapped(game, Tokens(game)[0].Id), In(game, bear), In(game, stone)));
        var officer = Put(game, "Rank Officer");
        Assert.False(Offered(game, officer, "{1}{B}", "2 life"));
        bear = Dead(game, Creature("Dead Bear"));
        Pay(game, officer, "{1}{B}{T}", "2 life");
        Assert.Equal((20, 18, Zone.Exile, Zone.Graveyard), (Life(game), Life(game, P1), In(game, bear), In(game, stone)));
    }

    [Theory]
    [InlineData(1, true, "Bear", "1 2/2 Colorless Artifact Creature Robot Villain", "3/3")]
    [InlineData(1, true, "Forest", "1 2/2 Colorless Artifact Creature Robot Villain", "2/2")]
    [InlineData(0, true, "Bear", "", "3/3")]
    [InlineData(1, false, "Bear", "", "3/3")]
    public void Ultron_connives_as_he_attacks_and_builds_a_Robot(int lands, bool yes, string discarded, string made, string size)
    {
        var game = Start(new Do(discarded, yes: yes));
        var it = Play(game, "Ultron, Unlimited", "{1}{U}{B}");
        Assert.Equal(("2/2", true), (PT(game, it), Has(game, it, "Flying")));
        var bear = Put(game, Creature("Bear"), P0, Zone.Hand);
        Lands(game, "Swamp", lands);
        Fight(game, [it]);
        Assert.Equal((made, size, 1, discarded == "Bear" ? Zone.Graveyard : Zone.Hand), (Made(game), PT(game, it), Hand(game), In(game, bear)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Aether_Chaser_spends_two_energy_on_a_Servo(bool yes)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Aether Chaser", "{1}{R}");
        Assert.Equal(("2/1", true, 2), (PT(game, it), Has(game, it, "FirstStrike"), Energy(game)));
        Fight(game, [it]);
        Assert.Equal((yes ? 0 : 2, yes ? "1 1/1 Colorless Artifact Creature Servo" : ""), (Energy(game), Made(game)));
        game.Emit(new EnergyChanged(P0, 1 - Energy(game)));
        game.Emit(new Untapped(it));
        Fight(game, [it]);
        Assert.Equal((1, yes ? 1 : 0), (Energy(game), Tokens(game).Count));
    }

    [Theory]
    [InlineData(0, "{2}{G}", 1, true, true)]
    [InlineData(1, "{2}{G}", 1, true, true)]
    [InlineData(0, "{G}", 1, true, false)]
    [InlineData(0, "{2}{G}", 0, false, false)]
    public void Rebellion_of_the_Flamekin_pays_for_a_Shaman_after_any_clash(int whose, string mine, int lands, bool made, bool haste)
    {
        var game = Start();
        Assert.Equal("Red Enchantment Kindred Elemental", Looks(game, Play(game, "Rebellion of the Flamekin", "{3}{R}")));
        var skipper = Put(game, "Ringskipper", new PlayerId(whose));
        Lands(game, "Swamp", lands);
        Top(game, Creature("Top", cost: mine));
        Top(game, Creature("Their Top"), P1);
        Dies(game, skipper);
        Assert.Equal((made ? "1 3/1 Red Creature Elemental Shaman" : "", made ? 1 : 0), (Made(game), Spent(game)));
        if (!made)
            return;
        var shaman = Tokens(game)[0].Id;
        Assert.Equal(haste, Has(game, shaman, "Haste"));
        Next(game, P1);
        Assert.False(Has(game, shaman, "Haste"));
    }

    [Theory]
    [InlineData("Pack Guardian", "{2}{G}{G}", "4/3", "Forest", true, "1 2/2 Green Creature Wolf")]
    [InlineData("Pack Guardian", "{2}{G}{G}", "4/3", "Opt", true, "")]
    [InlineData("Pack Guardian", "{2}{G}{G}", "4/3", "Forest", false, "")]
    [InlineData("Rank Officer", "{3}{B}", "3/1", "Opt", true, "1 2/2 Black Creature Zombie")]
    [InlineData("Rank Officer", "{3}{B}", "3/1", "Opt", false, "")]
    [InlineData("Rank Officer", "{3}{B}", "3/1", null, true, "")]
    public void Pack_Guardian_and_Rank_Officer_trade_a_card_for_a_token(string name, string cost, string size, string card, bool yes, string made)
    {
        var game = Start(new Do(yes: yes));
        if (name == "Pack Guardian")
            Next(game, P1);
        var held = card is null ? default : Held(game, card);
        Assert.Equal(size, PT(game, Play(game, name, cost)));
        Assert.Equal(made, Made(game));
        if (card is not null)
            Assert.Equal(made == "" ? Zone.Hand : Zone.Graveyard, In(game, held));
    }

    [Theory]
    [InlineData("Theirs", true, true)]
    [InlineData("Mine", true, true)]
    [InlineData("Theirs", false, false)]
    [InlineData("Stone", true, false)]
    public void Boneclad_Necromancer_makes_a_Zombie_of_a_dead_creature(string wanted, bool yes, bool done)
    {
        var game = Start(new Do(wanted, yes: yes));
        var dead = Dead(game, wanted == "Stone" ? Thing("Stone", "{1}", "Artifact") : Creature(wanted), wanted == "Theirs" ? P1 : P0);
        Assert.Equal("3/3", PT(game, Play(game, "Boneclad Necromancer", "{3}{B}{B}")));
        Assert.Equal((done ? "1 2/2 Black Creature Zombie" : "", done ? Zone.Exile : Zone.Graveyard), (Made(game), In(game, dead)));
    }

    [Theory]
    [InlineData("Enchantment", true, true)]
    [InlineData("Enchantment", false, false)]
    [InlineData("Creature", true, false)]
    public void Aphemia_sings_for_an_enchantment_in_the_graveyard(string type, bool yes, bool done)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Aphemia, the Cacophony", "{1}{B}");
        Assert.Equal(("2/1", true), (PT(game, it), Has(game, it, "Flying")));
        var dead = Dead(game, Thing("Dead", "{1}", type));
        Begin(game, Step.End, P1);
        Assert.Equal("", Made(game));
        Begin(game, Step.End);
        Assert.Equal((done ? "1 2/2 Black Creature Zombie" : "", done ? Zone.Exile : Zone.Graveyard), (Made(game), In(game, dead)));
    }

    [Fact]
    public void Aphemia_dead_in_response_may_be_the_card_she_exiles()
    {
        var game = Start();
        var it = Put(game, "Aphemia, the Cacophony");
        game.Emit(new StepBegan(Step.End, P0));
        game.CheckStateAndTriggers();
        game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal(("1 2/2 Black Creature Zombie", Zone.Exile), (Made(game), In(game, it)));
    }

    [Theory]
    [InlineData(2, true, true, true)]
    [InlineData(2, false, true, false)]
    [InlineData(1, true, true, false)]
    [InlineData(2, true, false, false)]
    public void Killer_Service_turns_a_token_into_a_Rhino(int lands, bool yes, bool token, bool done)
    {
        var game = Start(new Do(yes: yes));
        Play(game, "Killer Service", "{2}{G}");
        Assert.Equal("1 Colorless Artifact Food", Made(game));
        if (!token)
            game.Emit(new ObjectCeased(Tokens(game)[0].Id));
        Mine(game);
        Lands(game, "Swamp", lands);
        Begin(game, Step.End, P1);
        Assert.Equal(0, Spent(game));
        Begin(game, Step.End);
        Assert.Equal((done ? "1 4/4 Green Creature Rhino Warrior" : token ? "1 Colorless Artifact Food" : "", done ? 2 : 0), (Made(game), Spent(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Wharf_Infiltrator_slips_by_and_loots(bool yes)
    {
        var game = Start(new Do("Bear", yes: yes));
        var it = Play(game, "Wharf Infiltrator", "{1}{U}");
        Assert.Equal("1/1", PT(game, it));
        var bear = Put(game, Creature("Bear"), P0, Zone.Hand);
        var foe = Foe(game);
        Lands(game, "Swamp", 2);
        Fight(game, [it], (foe, it));
        Assert.Equal((19, 1, yes ? Zone.Graveyard : Zone.Hand, yes ? "1 3/2 Colorless Creature Eldrazi Horror" : "", yes ? 39 : 40),
            (Life(game, P1), Hand(game), In(game, bear), Made(game), Library(game)));
    }

    [Theory]
    [InlineData(2, true, true)]
    [InlineData(2, false, false)]
    [InlineData(1, true, false)]
    public void Krovod_Haunch_eaten_leaves_two_Dogs(int lands, bool yes, bool dogs)
    {
        var game = Start(new Do("Mine", yes: yes));
        var it = Play(game, "Krovod Haunch", "{W}");
        Assert.Equal("White Artifact Equipment Food", Looks(game, it));
        var mine = Mine(game);
        Pay(game, it, "{2}", "equip {2}");
        Assert.Equal("4/2", PT(game, mine));
        Pool(game, "{2}");
        game.Take(Abilities(game, it).First(x => x.Text.Contains("3 life")), P0);
        Lands(game, "Plains", lands);
        Settle(game);
        Assert.Equal((23, Zone.Graveyard, dogs ? "2 1/1 White Creature Dog" : "", dogs ? 2 : 0, "2/2"), (Life(game), In(game, it), Made(game), Spent(game), PT(game, mine)));
    }

    [Fact]
    public void Emperor_Mihail_casts_Merfolk_off_the_library()
    {
        var game = Start(new Do(yes: false));
        var fish = Top(game, Creature("Fish", type: "Merfolk", cost: "{U}"));
        Assert.Empty(Ways(game, fish, "{U}"));
        var it = Play(game, "Emperor Mihail II", "{1}{U}{U}");
        Assert.Equal(("3/3", false, true), (PT(game, it), HiddenInformation.Hidden(game.State, P0).Contains(fish), HiddenInformation.Hidden(game.State, P1).Contains(fish)));
        Spend(game, fish, "{U}");
        Assert.Equal(Zone.Battlefield, In(game, fish));
        Assert.Empty(Ways(game, Top(game, Bear), "{1}{G}"));
    }

    [Fact]
    public void Fishing_Pole_lands_a_Fish_as_its_bearer_untaps()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var pole = Play(game, "Fishing Pole", "{1}");
        Assert.False(Offered(game, mine, "{1}", "bait"));
        Pay(game, pole, "{2}", "equip");
        game.Emit(new Tapped(mine));
        game.Untap(mine);
        Settle(game);
        Assert.Equal("", Made(game));
        game.Emit(new Tapped(pole));
        Assert.False(Offered(game, mine, "{1}", "bait"));
        game.Emit(new Untapped(pole));
        Pay(game, mine, "{1}{T}", "bait");
        Assert.Equal((1, true, 0), (Counters(game, pole, "bait"), Tapped(game, pole), Counters(game, mine, "bait")));
        game.Untap(mine);
        Settle(game);
        Assert.Equal((0, "1 1/1 Blue Creature Fish"), (Counters(game, pole, "bait"), Made(game)));
        game.Emit(new Tapped(mine));
        game.Untap(mine);
        Settle(game);
        Assert.Single(Tokens(game));
    }

    [Fact]
    public void Promise_of_Bunrei_is_kept_once()
    {
        var game = Start(new Do(yes: false));
        var it = Play(game, "Promise of Bunrei", "{2}{W}");
        Dies(game, Foe(game));
        Assert.Equal(Zone.Battlefield, In(game, it));
        Mine(game);
        Mine(game);
        Cast(game, "Pyroclasm");
        Assert.Equal((Zone.Graveyard, "4 1/1 Colorless Creature Spirit"), (In(game, it), Made(game)));
    }

    // ---- Damage ----

    [Theory]
    [InlineData(true, true, 4)]
    [InlineData(false, true, 0)]
    [InlineData(true, false, 0)]
    public void Kuldotha_Flamefiend_burns_an_artifact_to_divide_four_damage(bool yes, bool artifact, int total)
    {
        var game = Start(new Do("Foe|P1|Stone", yes: yes));
        var foe = Foe(game, "Foe", 4, 4);
        var stone = artifact ? Put(game, Thing("Stone", "{1}", "Artifact"), P0) : default;
        Assert.Equal("4/4", PT(game, Play(game, "Kuldotha Flamefiend", "{4}{R}{R}")));
        Assert.Equal((total, total > 0, total > 0), (Damage(game, foe) + 20 - Life(game, P1), Damage(game, foe) > 0, Life(game, P1) < 20));
        if (artifact)
            Assert.Equal(yes ? Zone.Graveyard : Zone.Battlefield, In(game, stone));
    }

    [Theory]
    [InlineData(3, true, false, 17)]
    [InlineData(3, true, true, 17)]
    [InlineData(3, false, false, 20)]
    [InlineData(2, true, false, 20)]
    public void Electropotence_lets_the_comer_deal_its_power(int lands, bool yes, bool gone, int life)
    {
        var game = Start(new Do("P1", yes: yes));
        Play(game, "Electropotence", "{2}{R}");
        Lands(game, "Mountain", lands);
        Put(game, Creature("Their Comer", 5, 5), P1);
        Settle(game);
        var comer = Put(game, Creature("Comer", 1, 2), P0);
        game.Emit(new CountersChanged(comer, "+1/+1", 2));
        game.CheckStateAndTriggers();
        if (gone)
            game.MoveToZone(comer, Zone.Graveyard);
        Settle(game);
        Assert.Equal((life, life == 17 ? 3 : 0), (Life(game, P1), Spent(game)));
        if (life == 17)
            Assert.Equal(comer, game.Log.OfType<DamageDealt>().Single().Source);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Cyclops_Gladiator_duels_before_blocks(bool yes)
    {
        var game = Start(new Do("Mine|Foe", yes: yes));
        var it = Play(game, "Cyclops Gladiator", "{1}{R}{R}{R}");
        Assert.Equal("4/4", PT(game, it));
        var (mine, foe) = (Mine(game), Foe(game, "Foe", 3, 4));
        Fight(game, [it], (foe, it));
        Assert.Equal((Zone.Graveyard, yes ? 16 : 20, 3, 0), (In(game, foe), Life(game, P1), Damage(game, it), Damage(game, mine)));
        var order = game.Log.OfType<DamageDealt>().Select(x => x.Combat).ToList();
        Assert.Equal(yes ? [false, false, true] : [true, true], order);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Sphinx_Bone_Wand_deals_more_each_time(bool yes)
    {
        var game = Start(new Do("P1", yes: yes));
        var it = Play(game, "Sphinx-Bone Wand", "{7}");
        Cast(game, Bear);
        Cast(game, "Opt", P1);
        Assert.Equal(0, Counters(game, it, "charge"));
        Cast(game, "Opt");
        Cast(game, "Divination");
        Assert.Equal((yes ? 2 : 0, yes ? 17 : 20), (Counters(game, it, "charge"), Life(game, P1)));
    }

    [Theory]
    [InlineData("Eldrazi", "{7}", true, 5)]
    [InlineData("Eldrazi", "{6}", true, 0)]
    [InlineData("Bear", "{7}", true, 0)]
    [InlineData("Eldrazi", "{7}", false, 0)]
    public void Kozileks_Return_comes_again_with_a_great_Eldrazi(string type, string cost, bool yes, int damage)
    {
        var game = Start(new Do(yes: yes));
        var (mine, foe) = (Mine(game, "Mine", 9, 9), Foe(game, "Foe", 9, 9));
        var it = Play(game, "Kozilek's Return", "{2}{R}");
        Assert.Equal((2, 2, 20), (Damage(game, mine), Damage(game, foe), Life(game, P1)));
        Assert.True(Now(game, it).Colors.IsEmpty);
        var big = Spend(game, Creature("Big", 5, 5, type, cost), cost);
        Assert.Equal((2 + damage, 2 + damage, damage > 0 ? Zone.Exile : Zone.Graveyard, Zone.Battlefield, 0), (Damage(game, mine), Damage(game, foe), In(game, it), In(game, big), Damage(game, big)));
    }

    [Theory]
    [InlineData("Searing Meditation", "{1}{R}{W}", "Forest", 2, "my life", "their life", 2)]
    [InlineData("Furnace Celebration", "{1}{R}{R}", "Forest", 2, "sacrifice", "sacrifice it", 2)]
    [InlineData("Furnace Celebration", "{1}{R}{R}", "Forest", 2, "sacrifice", "their sacrifice", 2)]
    [InlineData("Lightning Cloud", "{3}{R}", "Mountain", 1, "red spell", "draw", 1)]
    [InlineData("Lightning Cloud", "{3}{R}", "Mountain", 1, "their red spell", "their draw", 1)]
    [InlineData("Leyline of Lightning", "{2}{R}{R}", "Forest", 1, "draw", "their draw", 1)]
    [InlineData("Embersmith", "{1}{R}", "Forest", 1, "artifact spell", "creature spell", 1)]
    public void Damage_for_a_price(string name, string cost, string land, int price, string what, string other, int damage)
    {
        foreach (var (lands, yes, happens) in new[] { (price + 1, true, what), (price - 1, true, what), (price, false, what), (price, true, other) })
        {
            var game = Start(new Do("P1", yes: yes), new Do("P0"));
            var it = Play(game, name, cost);
            Lands(game, land, lands);
            var life = Life(game, P1) + (happens == "their life" ? 7 : 0);
            Occur(game, happens, it);
            var done = lands > price && yes && happens == what;
            Assert.Equal((life - (done ? damage : 0), done ? price : 0), (Life(game, P1), Spent(game)));
        }
    }

    [Theory]
    [InlineData("Searing Meditation", 2, "my life")]
    [InlineData("Furnace Celebration", 2, "sacrifice")]
    [InlineData("Lightning Cloud", 1, "red spell")]
    [InlineData("Embersmith", 1, "artifact spell")]
    public void Damage_for_a_price_to_a_creature(string name, int damage, string what)
    {
        var game = Start(new Do("Foe"));
        var it = Put(game, name);
        var foe = Foe(game, "Foe", 9, 9);
        Lands(game, "Mountain", 2);
        Occur(game, what);
        Assert.Equal((damage, it), (Damage(game, foe), game.Log.OfType<DamageDealt>().Single().Source));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Leyline_of_Lightning_may_begin_on_the_battlefield(bool yes)
    {
        IDecisionMaker[] agents = [new Do(yes: yes), new Do()];
        var game = Game.Start([Cards.DeckOf("A", (Named("Leyline of Lightning"), 1), (Cards.Basic("Forest"), 40)), Cards.DeckOf("B", (Cards.Basic("Plains"), 40))], agents, seed: 1, handSize: 1, shuffle: false);
        Assert.Equal((yes ? 1 : 0, yes ? 0 : 1), (On(game, "Leyline of Lightning"), Hand(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Throwing_Knife_may_be_thrown_by_its_attacker(bool yes)
    {
        var game = Start(out var me, "Mine");
        me.Now = new Do("Mine", yes: yes);
        var it = Play(game, "Throwing Knife", "{2}");
        var mine = Mine(game);
        var idle = Mine(game, "Idle");
        Fight(game, [idle]);
        Assert.Equal(18, Life(game, P1));
        Combat(game, Step.Main2, []);
        Pay(game, it, "{2}", "equip");
        Assert.Equal("4/2", PT(game, mine));
        me.Now = new Do("P1", yes: yes);
        Fight(game, [mine]);
        Assert.Equal((14, yes ? Zone.Graveyard : Zone.Battlefield, yes ? "2/2" : "4/2"), (Life(game, P1), In(game, it), PT(game, mine)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Clockwork_Hydra_spits_its_counters_as_it_attacks_or_blocks(bool attacks)
    {
        var game = Start(new Do("P1", yes: false));
        var it = Play(game, "Clockwork Hydra", "{5}");
        Assert.Equal("4/4", PT(game, it));
        if (!attacks)
            Next(game, P1);
        var foe = Foe(game, "Foe", 1, 9);
        if (attacks)
            Fight(game, [it]);
        else
            Fight(game, [foe], (it, foe));
        Assert.Equal((attacks ? 16 : 19, 3), (Life(game, P1), Counters(game, it)));
        game.Emit(new Untapped(it));
        Pay(game, it, "{T}", "counter");
        Assert.Equal(4, Counters(game, it));
    }

    [Fact]
    public void Clockwork_Hydra_without_counters_deals_nothing()
    {
        var game = Start(new Do("P1"));
        var it = Put(game, "Clockwork Hydra");
        Put(game, "Glorious Anthem");
        Count(game, it, "+1/+1", -4);
        Fight(game, [it]);
        Assert.Equal((Zone.Battlefield, "1/1", 19), (In(game, it), PT(game, it), Life(game, P1)));
    }

    [Theory]
    [InlineData(3, true, true)]
    [InlineData(3, false, false)]
    [InlineData(2, true, false)]
    public void Oros_scorches_what_is_not_white(int lands, bool yes, bool done)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Oros, the Avenger", "{3}{R}{W}{B}");
        Assert.Equal(("6/6", true), (PT(game, it), Has(game, it, "Flying")));
        var (mine, white, foe) = (Mine(game), Foe(game, "White", cost: "{W}"), Foe(game));
        Lands(game, "Plains", lands);
        Fight(game, [it]);
        Assert.Equal((14, done ? "Graveyard,Battlefield,Graveyard" : "Battlefield,Battlefield,Battlefield", 0, done ? 3 : 0), (Life(game, P1), Zones(game, mine, white, foe), Damage(game, it), Spent(game)));
    }

    [Fact]
    public void Ib_Halfheart_blows_up_blocked_Goblins_and_breeds_more()
    {
        var game = Start(new Do(yes: false));
        var it = Play(game, "Ib Halfheart, Goblin Tactician", "{3}{R}");
        Assert.Equal("3/2", PT(game, it));
        var (goblin, bear) = (Mine(game, "Goblin", 1, 1, "Goblin"), Mine(game));
        ObjectId[] foes = [Foe(game, "One", 0, 4), Foe(game, "Two", 0, 4), Foe(game, "Three", 0, 5), Foe(game, "Four", 0, 5)];
        Fight(game, [goblin, it, bear], (foes[0], goblin), (foes[1], goblin), (foes[2], it), (foes[3], bear));
        Assert.Equal(("Graveyard,Graveyard,Battlefield,Battlefield,Graveyard,Battlefield", 3, 2), (Zones(game, [.. foes, goblin, bear]), Damage(game, foes[2]), Damage(game, foes[3])));
        Lands(game, "Mountain", 1);
        Assert.False(Offered(game, it, "", "goblin"));
        Lands(game, "Mountain", 1);
        Pay(game, it, "", "goblin");
        Assert.Equal(("2 1/1 Red Creature Goblin", 0), (Made(game), On(game, "Mountain")));
    }

    [Theory]
    [InlineData("{2}{G}", true)]
    [InlineData("{1}{G}", false)]
    public void Fire_Juggler_burns_its_blockers_on_a_clash_won(string mine, bool won)
    {
        var game = Start();
        var it = Play(game, "Fire Juggler", "{2}{R}");
        Assert.Equal("2/2", PT(game, it));
        ObjectId[] foes = [Foe(game, "One", 0, 4), Foe(game, "Two", 0, 4), Foe(game, "Idle", 0, 4)];
        Top(game, Creature("Top", cost: mine));
        Top(game, Creature("Their Top"), P1);
        Fight(game, [it], (foes[0], it), (foes[1], it));
        Assert.Equal(won ? "Graveyard,Graveyard,Battlefield" : "Battlefield,Battlefield,Battlefield", Zones(game, foes));
    }

    [Fact]
    public void Mana_Crypt_hurts_on_a_lost_flip()
    {
        var game = Start();
        var it = Play(game, "Mana Crypt", "");
        Assert.Equal("C", TapsFor(game, it));
        game.Emit(new Untapped(it));
        Assert.Empty(Ways(game, Put(game, Thing("Big Rock", "{3}", "Artifact"), P0, Zone.Hand), ""));
        Spend(game, Thing("Rock", "{2}", "Artifact"), "");
        Assert.True(Tapped(game, it));
        foreach (var (won, whose, life) in new[] { (false, P1, 20), (true, P0, 20), (false, P0, 17) })
        {
            Toss(game, won);
            Begin(game, Step.Upkeep, whose);
            Assert.Equal((life, 20), (Life(game), Life(game, P1)));
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Furnace_Scamp_sacrificed_burns_who_it_hit(bool yes)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Furnace Scamp", "{R}");
        Assert.Equal("1/1", PT(game, it));
        Fight(game, [it]);
        Assert.Equal((yes ? 16 : 19, yes ? Zone.Graveyard : Zone.Battlefield), (Life(game, P1), In(game, it)));
    }

    [Fact]
    public void Flame_Kin_War_Scout_burns_the_first_to_enter()
    {
        var game = Start(new Do(yes: false));
        var it = Play(game, "Flame-Kin War Scout", "{3}{R}");
        Assert.Equal(("2/4", Zone.Battlefield), (PT(game, it), In(game, it)));
        var (one, two) = (Foe(game, "One", 5, 5), Mine(game, "Two", 5, 5));
        Settle(game);
        Assert.Equal((Zone.Graveyard, 4), (In(game, it), Damage(game, one) + Damage(game, two)));
        Assert.True(Damage(game, one) is 0 or 4);
    }

    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 2)]
    public void Goblin_Kaboomist_lays_a_Land_Mine_and_may_blow_himself_up(bool won, int damage)
    {
        var game = Start(new Do("Suntail Hawk|Foe"));
        var it = Play(game, "Goblin Kaboomist", "{1}{R}");
        Assert.Equal("1/2", PT(game, it));
        Count(game, it, "+1/+1", 1);
        Toss(game, won);
        Begin(game, Step.Upkeep, P1);
        Assert.Equal("", Made(game));
        Toss(game, won);
        Begin(game, Step.Upkeep);
        Assert.Equal(("1 Colorless Artifact", 1, damage, 20), (Made(game), On(game, "Land Mine"), Damage(game, it), Life(game)));
        var mine = Tokens(game)[0].Id;
        Next(game, P1);
        var (foe, flier) = (Foe(game), Put(game, "Suntail Hawk", P1));
        Assert.False(Offered(game, mine, "{R}"));
        Combat(game, Step.BeginCombat, [foe, flier]);
        Combat(game, Step.DeclareAttackers, [foe, flier]);
        Pay(game, mine, "{R}");
        Assert.Equal("Graveyard,Battlefield", Zones(game, foe, flier));
        Assert.Empty(Tokens(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Volatile_Rig_damaged_may_fall_apart(bool won)
    {
        var game = Start();
        var it = Play(game, "Volatile Rig", "{4}");
        Assert.Equal(("4/4", true), (PT(game, it), Has(game, it, "Trample")));
        var foe = Foe(game, "Foe", 9, 9);
        Toss(game, won);
        game.DealDamage(foe, TargetRef.Of(it), 1, false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal(won ? Zone.Battlefield : Zone.Graveyard, In(game, it));
        Toss(game, true);
        Settle(game);
        Assert.Equal((20, 20, 0), (Life(game), Life(game, P1), Damage(game, foe)));
    }

    [Theory]
    [InlineData(true, 20, 0)]
    [InlineData(false, 16, 4)]
    public void Volatile_Rig_dead_may_explode(bool won, int life, int damage)
    {
        var game = Start();
        var it = Put(game, "Volatile Rig");
        var (foe, mine) = (Foe(game, "Foe", 9, 9), Mine(game, "Mine", 9, 9));
        Toss(game, won);
        Dies(game, it);
        Assert.Equal((life, life, damage, damage), (Life(game), Life(game, P1), Damage(game, foe), Damage(game, mine)));
    }

    [Fact]
    public void Volatile_Rig_must_attack()
    {
        var game = Start();
        var it = Put(game, "Volatile Rig");
        Mine(game);
        Combat(game, Step.BeginCombat, []);
        Combat(game, Step.DeclareAttackers, []);
        Assert.Equal([it], game.State.Battlefield.Where(x => x.Tapped).Select(x => x.Id));
    }

    // ---- Away and back ----

    [Theory]
    [InlineData("My Relic", true, true)]
    [InlineData("My Relic", false, false)]
    [InlineData("Mine", true, false)]
    [InlineData("Their Relic", true, false)]
    public void Sentinel_of_the_Pearl_Trident_hides_a_historic_permanent(string wanted, bool yes, bool done)
    {
        var game = Start(new Do(wanted, yes: yes));
        Next(game, P1);
        ObjectId[] all = [Mine(game), Put(game, Thing("Their Relic", "{1}", "Artifact"), P1), done || !yes ? Put(game, Legend("My Relic"), P0) : Mine(game, "Other")];
        foreach (var x in all)
            Count(game, x, "charge", 1);
        Assert.Equal("3/3", PT(game, Play(game, "Sentinel of the Pearl Trident", "{4}{U}")));
        Assert.Equal(done ? "Battlefield,Battlefield,Exile" : "Battlefield,Battlefield,Battlefield", Zones(game, all));
        Begin(game, Step.End, P1);
        Assert.Equal(("Battlefield,Battlefield,Battlefield", done ? 0 : 1), (Zones(game, all), Counters(game, all[2], "charge")));
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(0, false)]
    public void Astral_Slide_moves_a_creature_out_for_each_card_cycled(int whose, bool yes)
    {
        var game = Start(new Do("Foe", yes: yes));
        Play(game, "Astral Slide", "{2}{W}");
        var foe = Foe(game);
        Cast(game, "Control Magic");
        Assert.Equal(P0, Whose(game, foe));
        game.Discard(P0, Held(game, "Forest"));
        Settle(game);
        Assert.Equal(Zone.Battlefield, In(game, foe));
        Pay(game, Held(game, "Censor", new PlayerId(whose)), "{U}", "cycling", new PlayerId(whose));
        Assert.Equal(yes ? Zone.Exile : Zone.Battlefield, In(game, foe));
        Begin(game, Step.End);
        Assert.Equal((Zone.Battlefield, yes ? P1 : P0), (In(game, foe), Whose(game, foe)));
    }

    [Fact]
    public void Astral_Slide_in_the_end_step_waits_for_the_next()
    {
        var game = Start(new Do("Foe"));
        Put(game, "Astral Slide");
        var foe = Foe(game);
        Begin(game, Step.End);
        Pay(game, Held(game, "Censor"), "{U}", "cycling");
        Assert.Equal(Zone.Exile, In(game, foe));
        Next(game, P1);
        Assert.Equal(Zone.Exile, In(game, foe));
        Begin(game, Step.End, P1);
        Assert.Equal(Zone.Battlefield, In(game, foe));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Obzedat_leaves_at_the_end_and_returns_with_haste(bool yes)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Obzedat, Ghost Council", "{1}{W}{W}{B}{B}");
        Assert.Equal(("5/5", 22, 18, false), (PT(game, it), Life(game), Life(game, P1), Has(game, it, "Haste")));
        Begin(game, Step.End, P1);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Begin(game, Step.End);
        Assert.Equal(yes ? Zone.Exile : Zone.Battlefield, In(game, it));
        Next(game, P1, Step.Upkeep);
        Assert.Equal(yes ? Zone.Exile : Zone.Battlefield, In(game, it));
        Next(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Battlefield, yes, yes ? 24 : 22, yes ? 16 : 18), (In(game, it), Has(game, it, "Haste"), Life(game), Life(game, P1)));
        Next(game, P1);
        Assert.Equal(yes, Has(game, it, "Haste"));
    }

    [Fact]
    public void Obzedat_killed_in_response_does_not_return()
    {
        var game = Start();
        var it = Put(game, "Obzedat, Ghost Council");
        game.Emit(new StepBegan(Step.End, P0));
        game.CheckStateAndTriggers();
        game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Next(game, P1, Step.Upkeep);
        Next(game, P0, Step.Upkeep);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Junkyo_Bell_rings_for_a_creature_that_dies_of_it(bool yes)
    {
        var game = Start(new Do("Foe|Mine", yes: yes));
        Play(game, "Junkyo Bell", "{4}");
        var (mine, other, foe) = (Mine(game), Mine(game, "Other"), Foe(game));
        Begin(game, Step.Upkeep, P1);
        Assert.Equal("2/2", PT(game, mine));
        Begin(game, Step.Upkeep);
        Assert.Equal((yes ? "4/4" : "2/2", "2/2"), (PT(game, mine), PT(game, other)));
        Begin(game, Step.End);
        Assert.Equal(yes ? "Graveyard,Battlefield,Battlefield" : "Battlefield,Battlefield,Battlefield", Zones(game, mine, other, foe));
    }

    // ---- Others of the kinds mended here ----

    [Theory]
    [InlineData("{2}{G}", true)]
    [InlineData("{G}", false)]
    public void Entangling_Trap_and_Sylvan_Echoes_see_a_clash_the_opponent_began(string mine, bool won)
    {
        var game = Start();
        Put(game, "Entangling Trap");
        Put(game, "Sylvan Echoes");
        var (foe, skipper) = (Foe(game), Put(game, "Ringskipper", P1));
        Top(game, Creature("Top", cost: mine));
        Top(game, Creature("Their Top"), P1);
        Dies(game, skipper);
        Assert.Equal((true, won ? 1 : 0), (Tapped(game, foe), Hand(game)));
        Next(game, P1, Step.Cleanup);
        Combat(game, Step.Untap, []);
        Assert.Equal(won, Tapped(game, foe));
    }

    [Theory]
    [InlineData(2, true, true)]
    [InlineData(1, true, false)]
    [InlineData(2, false, false)]
    public void Three_Dog_pays_and_gives_an_aura_or_does_neither(int lands, bool aura, bool done)
    {
        var game = Start();
        var (dog, other) = (Put(game, "Three Dog, Galaxy News DJ"), Mine(game));
        var it = Put(game, "Holy Strength");
        game.Emit(new Attached(it, aura ? dog : other));
        Lands(game, "Plains", lands);
        Fight(game, [dog, other]);
        Assert.Equal((done ? Zone.Graveyard : Zone.Battlefield, done ? 2 : 0), (In(game, it), Spent(game)));
        Assert.Equal(done || !aura ? "3/4" : "2/2", PT(game, other));
    }

    [Fact]
    public void Chandras_Phoenix_gone_from_the_graveyard_and_back_is_another_card()
    {
        foreach (var moved in new[] { false, true })
        {
            var game = Start(new Do("P1"));
            var it = Dead(game, "Chandra's Phoenix");
            Spend(game, "Lightning Bolt", "{R}", settle: false);
            ResolveTop(game);
            Assert.Single(game.State.Stack);
            if (moved)
            {
                game.MoveToZone(it, Zone.Exile);
                game.MoveToZone(it, Zone.Graveyard);
            }
            Settle(game);
            Assert.Equal(moved ? Zone.Graveyard : Zone.Hand, In(game, it));
        }
    }

    [Fact]
    public void Hellcat_Undying_Vigilante_returns_once_without_her_abilities()
    {
        var game = Start();
        var it = Put(game, "Hellcat, Undying Vigilante");
        var size = PT(game, it);
        Dies(game, it);
        Assert.Equal((Zone.Battlefield, 1, true), (In(game, it), Counters(game, it), Has(game, it, "Haste")));
        Assert.NotEqual(size, PT(game, it));
        Dies(game, it);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Otherworldly_Escort_returns_once_as_a_Spirit()
    {
        var game = Start();
        var it = Put(game, "Otherworldly Escort");
        Dies(game, it);
        Assert.Equal((Zone.Battlefield, 4, "4/3 White Creature Detective Spirit"), (In(game, it), Counters(game, it, "charge"), Looks(game, it)));
        Dies(game, it);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Indoctrination_Attendant_takes_back_another_permanent_for_a_Mite(bool other, bool yes)
    {
        var game = Start(new Do("Stone", yes: yes));
        ObjectId stone = default;
        if (other)
            stone = Put(game, Thing("Stone", "{1}", "Artifact"), P0);
        var foe = Foe(game);
        var it = Play(game, "Indoctrination Attendant", "{3}{W}");
        Assert.Equal(("3/4", Zone.Battlefield, Zone.Battlefield), (PT(game, it), In(game, it), In(game, foe)));
        Assert.Equal(other && yes ? "1 1/1 Colorless Artifact Creature Mite Phyrexian" : "", Made(game));
        if (other)
            Assert.Equal(yes ? Zone.Hand : Zone.Battlefield, In(game, stone));
        if (!other || !yes)
            return;
        var mite = Tokens(game)[0].Id;
        Fight(game, [it, mite]);
        Assert.Equal((16, 2), (Life(game, P1), game.P1().Poison));
        game.Emit(new Untapped(mite));
        Next(game, P1);
        Fight(game, [foe], (mite, foe));
        Assert.Equal((18, Zone.Battlefield), (Life(game), In(game, mite)));
    }

    [Theory]
    [InlineData("Small", "Exile,Graveyard,Graveyard")]
    [InlineData("Small|Least", "Exile,Exile,Graveyard")]
    [InlineData("Least", "Graveyard,Exile,Exile")]
    public void Evidence_is_of_its_players_choice(string wants, string zones)
    {
        foreach (var name in new[] { "Lamplight Phoenix", "Izoni, Center of the Web" })
        {
            var game = Start(new Do(wants));
            ObjectId[] dead = [Dead(game, Creature("Small", cost: "{4}")), Dead(game, Creature("Least", cost: "{1}")), Dead(game, Creature("Large", cost: "{6}"))];
            if (name.StartsWith("Izoni"))
                Play(game, name, "{4}{B}{G}");
            else
                Dies(game, Put(game, name));
            Assert.Equal(zones, Zones(game, dead));
        }
    }

    [Fact]
    public void Ghastly_Haunting_falls_off_what_is_no_creature_any_more()
    {
        var game = Start(new Do("Mutavault"));
        var it = Put(game, "Soul Seizer // Ghastly Haunting");
        var land = Put(game, "Mutavault", P1);
        game.Emit(new Tapped(land));
        Pay(game, land, "{1}", "becomes", by: P1);
        Fight(game, [it]);
        Assert.Equal((land, P0), (game.State.Object(it).AttachedTo, Whose(game, land)));
        Next(game, P1);
        Settle(game);
        Assert.Equal((Zone.Graveyard, P1), (In(game, it), Whose(game, land)));
    }
}
