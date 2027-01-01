using System.Collections.Immutable;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 043: instants and sorceries. Damage prevented or dealt to another, sizes and keywords until end of turn, counters, and what a player must sacrifice, reveal or lose from a library.</summary>
public sealed class Parcel043Tests : CardPlay
{
    const int Flashback = -2, Suspend = -5, ForetellExile = -6, Foretold = -7, Overload = -15, BackFace = -26, Fused = -27;

    /// <summary>Answers each choice of targets with a list of its own ("A;B|C"), the last one from then on.</summary>
    sealed class Picks(string wants, Do rest = null) : IDecisionMaker
    {
        readonly Queue<string> _wants = new(wants.Split(';'));

        public Do Rest { get; } = rest ?? new(wants.Split(';')[^1], few: true);

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseTargets && _wants.Count > 0 ? new Do(_wants.Dequeue(), few: true).Decide(state, decision) : Rest.Decide(state, decision);
    }

    static Game Start(Picks picks, Do second = null)
    {
        second ??= new Do();
        var game = Start((IDecisionMaker)picks, second);
        _agents.AddOrUpdate(game, [picks.Rest, second]);
        return game;
    }

    static CardDefinition Body(string name, int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}", string has = "") =>
        Creature(name, power, toughness, type, cost) with { Subtypes = [.. type.Split(' ')], Keywords = [.. has.Split(' ', StringSplitOptions.RemoveEmptyEntries)] };

    static ObjectId Mine(Game game, string name = "Mine", int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}", string has = "") => Put(game, Body(name, power, toughness, type, cost, has), P0);

    static ObjectId Foe(Game game, string name = "Foe", int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}", string has = "") => Put(game, Body(name, power, toughness, type, cost, has), P1);

    static CardDefinition Token(string name = "Token", int power = 1, int toughness = 1, string type = "Bear") => Creature(name, power, toughness, type) with { IsToken = true };

    static CardDefinition Rock(string name = "Rock", string cost = "{1}") => Thing(name, cost, "Artifact");

    static CardDefinition Of(string subtype, string name, string cost, params string[] types) => Thing(name, cost, types) with { Subtypes = [subtype] };

    static CardDefinition Walker(string cost = "{3}", string name = "Walker") => Thing(name, cost, "Planeswalker") with { Loyalty = 5 };

    static ObjectId Held(Game game, CardDefinition card, PlayerId? of = null) => Put(game, card, of ?? P0, Zone.Hand);

    static ObjectId Held(Game game, string card, PlayerId? of = null) => Held(game, Named(card), of);

    static ObjectId Dead(Game game, CardDefinition card, PlayerId? of = null) => Put(game, card, of ?? P0, Zone.Graveyard);

    static ObjectId Dead(Game game, string card, PlayerId? of = null) => Dead(game, Named(card), of);

    static ObjectId[] Many(Game game, int count, CardDefinition card, PlayerId? of = null, Zone zone = Zone.Battlefield) => [.. Enumerable.Range(0, count).Select(_ => Put(game, card, of ?? P0, zone))];

    /// <summary>Lands that are tapped, so that they pay for nothing.</summary>
    static ObjectId[] Lands(Game game, int count, string name = "Forest", PlayerId? of = null)
    {
        var lands = Many(game, count, Named(name), of);
        foreach (var land in lands) game.Emit(new Tapped(land));
        return lands;
    }

    static string Lives(Game game) => $"{Life(game)}:{Life(game, P1)}";

    static string Names(Game game, IEnumerable<ObjectId> ids) => string.Join(",", ids.Select(x => game.State.Object(x).Card.Name).Order());

    static string Grave(Game game, PlayerId? of = null) => Names(game, game.State.Player(of ?? P0).Graveyard);

    static string Exiled(Game game, PlayerId? of = null) => Names(game, game.State.Player(of ?? P0).Exile);

    static string HandNames(Game game, PlayerId? of = null) => Names(game, game.State.Player(of ?? P0).Hand);

    static string Board(Game game, PlayerId? of = null) => Names(game, game.State.Battlefield.Where(x => x.Controller == (of ?? P0)).Select(x => x.Id));

    static int Hurt(Game game, ObjectId id) => game.State.Object(id).Damage;

    static string PTs(Game game, params ObjectId[] ids) => string.Join(" ", ids.Select(x => PT(game, x)));

    static PlayerId Whose(Game game, ObjectId id) => game.State.Object(id).Controller;

    /// <summary>Which of them have the keyword: "1010".</summary>
    static string Having(Game game, string keyword, params ObjectId[] ids) => string.Concat(ids.Select(x => Has(game, x, keyword) ? 1 : 0));

    /// <summary>What the tokens of a player are, each kind once with its number.</summary>
    static string Made(Game game, PlayerId? of = null) => string.Join("; ", Tokens(game, of).GroupBy(x => Looks(game, x.Id)).Select(x => $"{x.Count()} {x.Key}").Order());

    /// <summary>What goes through to each of them when the source deals it 1 damage outside combat and 2 combat damage: 3 for both, 1 or 2 for only the one.</summary>
    static string Through(Game game, ObjectId source, params object[] hit)
    {
        int Taken(object x) => x is PlayerId who ? -Life(game, who) : Hurt(game, (ObjectId)x);
        return string.Join(" ", hit.Select(x =>
        {
            var before = Taken(x);
            var to = x is PlayerId who ? TargetRef.Of(who) : TargetRef.Of((ObjectId)x);
            game.DealDamage(source, to, 1, false);
            game.DealDamage(source, to, 2, true);
            Settle(game);
            return Taken(x) - before;
        }));
    }

    /// <summary>The same, of several sources to one.</summary>
    static string Deals(Game game, object to, params ObjectId[] sources) => string.Join(" ", sources.Select(x => Through(game, x, to)));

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

    static bool For(Game game, ObjectId card, string mana, int way = -1, PlayerId? by = null)
    {
        Pool(game, mana, by);
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).Any(x => x is CastSpell cast && cast.Card == card && cast.Alternative == way);
    }

    /// <summary>Casts the card from where it is for just this mana, after seeing that less isn't enough.</summary>
    static ObjectId As(Game game, ObjectId card, string mana, int way = -1, PlayerId? by = null, bool settle = true, bool less = true)
    {
        foreach (var little in less ? TooLittle(mana) : [])
            Assert.False(For(game, card, little, way, by), $"castable for {little}");
        Assert.True(For(game, card, mana, way, by), "not offered");
        game.Take(game.LegalActions(by ?? P0).First(x => x is CastSpell cast && cast.Card == card && cast.Alternative == way), by ?? P0);
        Assert.Equal(0, game.State.Player(by ?? P0).Pool.Total);
        if (settle) Settle(game);
        return card;
    }

    static ObjectId As(Game game, string card, string mana, int way = -1, bool settle = true, bool less = true) => As(game, Held(game, card), mana, way, settle: settle, less: less);

    /// <summary>Whether what is left of a library since then lies in another order.</summary>
    static bool Shuffled(Game game, ImmutableList<ObjectId> before, PlayerId? of = null) => !before.Where(game.State.Player(of ?? P0).Library.Contains).SequenceEqual(game.State.Player(of ?? P0).Library.Where(before.Contains));

    /// <summary>Whether the other player could aim Run Afoul ("target opponent …") at you.</summary>
    static bool CanAimAtYou(Game game) => For(game, Held(game, "Run Afoul", P1), "{G}", by: P1);

    static CardDefinition Liege(string color, string name = "Torch") => Thing(name, color, "Artifact");

    // ---- damage prevented ----

    [Fact]
    public void Fleeting_Flight_lifts_a_creature_out_of_combat_damage()
    {
        var game = Start(new Do("Mine"));
        var (it, other, foe) = (Mine(game, toughness: 20), Mine(game, "Other", toughness: 20), Foe(game));
        Play(game, "Fleeting Flight", "{W}");
        Assert.Equal(("3/21 2/20", 1, "10", "1 3"), (PTs(game, it, other), Counters(game, it), Having(game, "Flying", it, other), Through(game, foe, it, other)));
        Turn(game, P1);
        Assert.Equal(("3/21", false, "3"), (PT(game, it), Has(game, it, "Flying"), Through(game, foe, it)));
    }

    [Theory]
    [InlineData("One|Two", "0 0 3")]
    [InlineData("Two", "3 0 3")]
    public void Soul_Parry_silences_one_or_two_creatures(string aims, string dealt)
    {
        var game = Start(new Do(aims));
        ObjectId[] all = [Foe(game, "One"), Foe(game, "Two"), Foe(game, "Three")];
        var wall = Mine(game, toughness: 30);
        Play(game, "Soul Parry", "{1}{W}");
        Assert.Equal((dealt, dealt), (Deals(game, P0, all), Deals(game, wall, all)));
        Turn(game, P1);
        Assert.Equal("3 3 3", Deals(game, wall, all));
    }

    [Fact]
    public void Obscuring_Haze_holds_back_the_creatures_of_the_opponent()
    {
        var game = Start();
        var (foe, mine, rock, wall) = (Foe(game), Mine(game), Put(game, Rock(), P1), Mine(game, "Wall", toughness: 30));
        var card = Held(game, "Obscuring Haze");
        Pool(game, "");
        Assert.DoesNotContain(game.LegalActions(P0), x => x is CastSpell cast && cast.Card == card);
        As(game, card, "{2}{G}");
        var late = Foe(game, "Late");
        Assert.Equal(("0 0 3 3", "0 0 3 3"), (Deals(game, P0, foe, late, mine, rock), Deals(game, wall, foe, late, mine, rock)));
        Turn(game, P1);
        Assert.Equal("3", Deals(game, P0, foe));
    }

    [Fact]
    public void Eerie_Interference_guards_you_and_your_creatures_from_creatures()
    {
        var game = Start();
        var (foe, mine, rock, wall, walker) = (Foe(game, toughness: 30), Mine(game), Put(game, Rock(), P1), Mine(game, "Wall", toughness: 30), Put(game, Walker(), P0));
        Play(game, "Eerie Interference", "{2}{W}");
        var late = Mine(game, "Late", toughness: 30);
        Assert.Equal(("0 0 0 3 3", "0 0", "3 3"), (Through(game, foe, P0, wall, late, P1, foe), Through(game, mine, P0, wall), Through(game, rock, P0, wall)));
        game.DealDamage(foe, TargetRef.Of(walker), 2, true);
        Settle(game);
        Assert.Equal(3, Counters(game, walker, "loyalty"));
        Turn(game, P1);
        Assert.Equal("3 3", Through(game, foe, P0, wall));
    }

    [Theory]
    [InlineData(0, 1, true, "0 3 3", 0, 1)]
    [InlineData(2, 0, false, "0 3 3", 2, 0)]
    [InlineData(2, 0, true, "0 0 3", 1, 0)]
    [InlineData(2, 2, true, "0 0 0", 0, 0)]
    public void Chain_of_Silence_goes_on_for_a_land_each_time(int theirs, int mine, bool yes, string dealt, int left, int leftMine)
    {
        var game = Start(new Picks("Foe;Forest;Other"), new Do("Mine", yes: yes));
        Lands(game, theirs, "Plains", P1);
        Lands(game, mine);
        ObjectId[] all = [Foe(game), Mine(game), Foe(game, "Other")];
        Play(game, "Chain of Silence", "{1}{W}");
        Assert.Equal((dealt, left, leftMine), (Deals(game, P1, all), On(game, "Plains", P1), On(game, "Forest")));
    }

    [Fact]
    public void Repel_the_Abominable_lets_only_Humans_deal_damage()
    {
        var game = Start();
        ObjectId[] all = [Foe(game), Foe(game, "Man", type: "Human"), Foe(game, "Wolf", type: "Human Werewolf"), Put(game, Rock(), P1), Mine(game)];
        var wall = Mine(game, "Wall", toughness: 30);
        Play(game, "Repel the Abominable", "{1}{W}");
        Assert.Equal(("0 3 3 0 0", "0 3 3 0 0", "0 3 3 0 0"), (Deals(game, P0, all), Deals(game, wall, all), Deals(game, P1, all)));
        Turn(game, P1);
        Assert.Equal("3", Deals(game, P0, all[0]));
    }

    [Theory]
    [InlineData("Foe", "0 3 3")]
    [InlineData("Rock", "3 0 3")]
    public void Pay_No_Heed_silences_the_source_you_choose(string wants, string dealt)
    {
        var game = Start(new Do(wants));
        ObjectId[] all = [Foe(game, has: "Hexproof"), Put(game, Rock(), P1), Foe(game, "Other")];
        Play(game, "Pay No Heed", "{W}");
        var wall = Mine(game, toughness: 30);
        Assert.Equal((dealt, dealt), (Deals(game, P1, all), Deals(game, wall, all)));
        Turn(game, P1);
        Assert.Equal("3 3 3", Deals(game, wall, all));
    }

    [Fact]
    public void Pay_No_Heed_follows_a_creature_spell_onto_the_battlefield()
    {
        var game = Start(new Do("Foe"));
        var foe = Held(game, Body("Foe"), P1);
        Turn(game, P1);
        As(game, foe, "{1}{G}", by: P1, settle: false);
        As(game, "Pay No Heed", "{W}");
        Assert.Equal((Zone.Battlefield, "0"), (In(game, foe), Deals(game, P0, foe)));
    }

    [Fact]
    public void Surge_of_Salvation_shields_you_from_aims_and_your_creatures_from_black_and_red()
    {
        var game = Start();
        var (black, red, both, green) = (Foe(game, cost: "{B}"), Put(game, Liege("{R}"), P1), Foe(game, "Both", cost: "{G}{B}"), Foe(game, "Green"));
        var (mine, rock) = (Mine(game, toughness: 50), Put(game, Rock(), P0));
        Assert.True(CanAimAtYou(game));
        Play(game, "Surge of Salvation", "{W}");
        var late = Mine(game, "Late", toughness: 50);
        Assert.False(CanAimAtYou(game));
        Assert.Equal("11000", Having(game, "Hexproof", mine, rock, late, black, red));
        Assert.Equal(("0 0 0 3", "0 0 0 3", "3 3 3 3"), (Deals(game, mine, black, red, both, green), Deals(game, late, black, red, both, green), Deals(game, P0, black, red, both, green)));
        Turn(game, P1);
        Assert.Equal((true, false, "3"), (CanAimAtYou(game), Has(game, rock, "Hexproof"), Deals(game, mine, black)));
    }

    [Theory]
    [InlineData("Dawn's Truce", "{1}{W}")]
    [InlineData("Lazotep Plating", "{1}{U}")]
    public void You_have_hexproof_together_with_your_permanents(string card, string mana)
    {
        var game = Start(new Do(no: "gift"));
        var mine = Mine(game);
        Assert.True(CanAimAtYou(game));
        Play(game, card, mana);
        Assert.Equal((false, true), (CanAimAtYou(game), Has(game, mine, "Hexproof")));
        Turn(game, P1);
        Assert.Equal((true, false), (CanAimAtYou(game), Has(game, mine, "Hexproof")));
    }

    [Theory]
    [InlineData("Duress", "{B}", false)]
    [InlineData("Lava Spike", "{R}", true)]
    public void Veil_of_Summer_hides_you_from_blue_and_black(string card, string mana, bool open)
    {
        var game = Start(second: new Do("P0"));
        Turn(game, P1);
        Held(game, Rock());
        As(game, "Veil of Summer", "{G}");
        As(game, Held(game, "Lava Spike", P1), "{R}", by: P1);
        Assert.Equal(17, Life(game));
        if (!open) Assert.False(For(game, Held(game, card, P1), mana, by: P1));
        Turn(game, P1);
        Assert.True(For(game, Held(game, "Duress", P1), "{B}", by: P1));
    }

    [Theory]
    [InlineData("{1}{G}", Zone.Battlefield)]
    [InlineData("{1}{R}", Zone.Graveyard)]
    [InlineData("{B}{G}", Zone.Graveyard)]
    public void Inquisitors_Snare_stops_an_attacker_and_destroys_a_black_or_red_one(string cost, Zone zone)
    {
        var game = Start(new Do("Foe"));
        var (foe, other, card) = (Foe(game, cost: cost), Foe(game, "Other"), Held(game, "Inquisitor's Snare"));
        Turn(game, P1);
        Assert.False(For(game, card, "{1}{W}"));
        Attack(game, foe, other);
        As(game, card, "{1}{W}");
        Assert.Equal(zone, In(game, foe));
        Clash(game);
        Assert.Equal(18, Life(game));
        if (zone == Zone.Battlefield) Dies(game, foe);
        Assert.Equal("0", Deals(game, P0, foe));
    }

    [Fact]
    public void Inquisitors_Snare_stops_a_blocker()
    {
        var game = Start(new Do("Foe|Mine"));
        var (mine, foe) = (Mine(game, power: 1, toughness: 9), Foe(game));
        Attack(game, mine);
        Block(game, (foe, mine));
        Play(game, "Inquisitor's Snare", "{1}{W}");
        Clash(game);
        Assert.Equal((0, 1, Zone.Battlefield), (Hurt(game, mine), Hurt(game, foe), In(game, foe)));
    }

    [Fact]
    public void Chameleon_Blur_guards_both_players_from_creatures()
    {
        var game = Start();
        var (foe, mine, rock) = (Foe(game), Mine(game, toughness: 30), Put(game, Rock(), P1));
        Play(game, "Chameleon Blur", "{3}{G}");
        var late = Foe(game, "Late");
        Assert.Equal(("0 0 3", "0 0", "0", "3 3"), (Through(game, foe, P0, P1, mine), Through(game, mine, P0, P1), Through(game, late, P0), Through(game, rock, P0, P1)));
        Turn(game, P1);
        Assert.Equal("3", Through(game, foe, P0));
    }

    [Fact]
    public void Redeem_guards_up_to_two_creatures()
    {
        var game = Start(new Do("Mine|Foe"));
        var (mine, foe, other, rock) = (Mine(game, toughness: 30), Foe(game, toughness: 30), Mine(game, "Other", toughness: 30), Put(game, Rock(), P1));
        Play(game, "Redeem", "{1}{W}");
        Assert.Equal(("0 0 3 3", "0"), (Through(game, rock, mine, foe, other, P0), Through(game, foe, mine)));
        Turn(game, P1);
        Assert.Equal("3", Through(game, rock, mine));
    }

    [Fact]
    public void Redeem_can_be_cast_without_a_target()
    {
        var game = Start();
        Assert.Equal(Zone.Graveyard, In(game, Play(game, "Redeem", "{1}{W}")));
    }

    [Fact]
    public void Blinding_Fog_guards_all_creatures_and_hides_yours()
    {
        var game = Start();
        var (mine, foe, rock) = (Mine(game, toughness: 30), Foe(game, toughness: 30), Put(game, Rock(), P1));
        Play(game, "Blinding Fog", "{2}{G}");
        var late = Mine(game, "Late", toughness: 30);
        Assert.Equal(("0 0 0 3", "0 0", "1000"), (Through(game, rock, mine, foe, late, P0), Through(game, foe, mine, foe), Having(game, "Hexproof", mine, foe, late, rock)));
        Turn(game, P1);
        Assert.Equal(("3", "0"), (Through(game, rock, mine), Having(game, "Hexproof", mine)));
    }

    [Fact]
    public void Indestructible_Aura_prevents_damage_but_not_destruction()
    {
        var game = Start(new Do("Mine"));
        var (mine, other, foe) = (Mine(game, toughness: 30), Mine(game, "Other", toughness: 30), Foe(game));
        Play(game, "Indestructible Aura", "{W}");
        Assert.Equal("0 3 3", Through(game, foe, mine, other, P0));
        Cast(game, "Murder");
        Assert.Equal(Zone.Graveyard, In(game, mine));
    }

    [Fact]
    public void Indestructible_Aura_ends_with_the_turn()
    {
        var game = Start(new Do("Mine"));
        var (mine, foe) = (Mine(game, toughness: 30), Foe(game));
        Play(game, "Indestructible Aura", "{W}");
        Turn(game, P1);
        Assert.Equal("3", Through(game, foe, mine));
    }

    [Theory]
    [InlineData(false, "20 18 16")]
    [InlineData(true, "18 15 13")]
    public void Festival_of_the_Guildpact_prevents_the_next_x_damage_to_you(bool later, string lives)
    {
        var game = Start();
        var (foe, mine) = (Foe(game), Mine(game, toughness: 9));
        As(game, "Festival of the Guildpact", "{3}{W}", less: false);
        Assert.Equal(1, Hand(game));
        if (later) Turn(game, P1);
        Hit(game, foe, P1, 1);
        Hit(game, foe, mine, 1);
        Assert.Equal((19, 1), (Life(game, P1), Hurt(game, mine)));
        var seen = new List<int>();
        foreach (var amount in new[] { 2, 3, 2 })
        {
            Hit(game, foe, P0, amount, amount == 3);
            seen.Add(Life(game));
        }
        Assert.Equal(lives, string.Join(" ", seen));
    }

    // ---- sizes set ----

    [Theory]
    [InlineData("P1", "2/2 1/1 2/2")]
    [InlineData("P0", "1/1 3/3 4/4")]
    public void Mass_Diminish_lasts_until_your_next_turn(string who, string sizes)
    {
        var game = Start(new Do(who));
        var (mine, foe, big) = (Mine(game), Foe(game, power: 3, toughness: 3, has: "Hexproof"), Foe(game, "Big", 3, 3));
        Count(game, big, "+1/+1", 1);
        Play(game, "Mass Diminish", "{1}{U}");
        var late = who == "P1" ? Foe(game, "Late", 5, 5) : Mine(game, "Late", 5, 5);
        Assert.Equal((sizes, "5/5"), (PTs(game, mine, foe, big), PT(game, late)));
        Turn(game, P1);
        Assert.Equal(sizes, PTs(game, mine, foe, big));
        Turn(game, P0);
        Assert.Equal("2/2 3/3 4/4", PTs(game, mine, foe, big));
    }

    [Fact]
    public void Mass_Diminish_is_cast_again_from_the_graveyard()
    {
        var game = Start(new Do("P1"));
        var (foe, card) = (Foe(game, power: 3, toughness: 3), Dead(game, "Mass Diminish"));
        As(game, card, "{3}{U}", Flashback);
        Assert.Equal(("1/1", Zone.Exile), (PT(game, foe), In(game, card)));
    }

    [Theory]
    [InlineData("{2}{G}{U}", "2/2 3/3 5/5")]
    [InlineData("{6}{U}{U}", "6/6 7/7 5/5")]
    [InlineData("{6}{G}{G}", "6/6 7/7 5/5")]
    public void Biomass_Mutation_sets_your_creatures_to_x(string mana, string sizes)
    {
        var game = Start();
        ObjectId[] all = [Mine(game, power: 4, toughness: 4), Mine(game, "Two"), Foe(game, power: 5, toughness: 5)];
        Count(game, all[1], "+1/+1", 1);
        As(game, "Biomass Mutation", mana, less: false);
        Assert.Equal((sizes, "2/2"), (PTs(game, all), PT(game, Mine(game, "Late"))));
        Turn(game, P1);
        Assert.Equal("4/4 3/3 5/5", PTs(game, all));
    }

    [Fact]
    public void Biomass_Mutation_for_nothing_kills_what_has_no_counters()
    {
        var game = Start();
        var (one, two) = (Mine(game, toughness: 9), Mine(game, "Two"));
        Count(game, two, "+1/+1", 1);
        Play(game, "Biomass Mutation", "{G}{G}");
        Assert.Equal((Zone.Graveyard, "1/1"), (In(game, one), PT(game, two)));
    }

    [Fact]
    public void Diminish_makes_a_creature_one_by_one_before_its_counters()
    {
        var game = Start(new Do("Foe"));
        var (foe, mine) = (Foe(game, power: 4, toughness: 4), Mine(game));
        Count(game, foe, "+1/+1", 1);
        Play(game, "Diminish", "{U}");
        Assert.Equal("2/2 2/2", PTs(game, foe, mine));
        Turn(game, P1);
        Assert.Equal("5/5", PT(game, foe));
    }

    [Fact]
    public void Flatline_flattens_the_creatures_of_the_opponent()
    {
        var game = Start();
        ObjectId[] all = [Foe(game, power: 4, toughness: 4), Foe(game, "Two"), Mine(game)];
        Count(game, all[1], "+1/+1", 2);
        Play(game, "Flatline", "{2}{U}");
        Assert.Equal(("0/1 2/3 2/2", "2/2"), (PTs(game, all), PT(game, Foe(game, "Late"))));
        Turn(game, P1);
        Assert.Equal("4/4 4/4 2/2", PTs(game, all));
    }

    [Theory]
    [InlineData("Big;Small", "Graveyard,Battlefield,Graveyard,Battlefield")]
    [InlineData("Big;Big", "Graveyard,Graveyard,Graveyard,Battlefield")]
    [InlineData("None;None", "Battlefield,Graveyard,Graveyard,Battlefield")]
    public void Hostile_Takeover_shrinks_one_grows_another_and_burns_all(string aims, string zones)
    {
        var game = Start(new Picks(aims));
        ObjectId[] all = [Foe(game, "Big", 9, 9), Mine(game, "Small", 1, 1), Foe(game, "Other", 3, 3), Mine(game, "Tank", 5, 5)];
        Play(game, "Hostile Takeover", "{2}{U}{B}{R}");
        Assert.Equal((zones, 3), (Zones(game, all), Hurt(game, all[3])));
        if (aims != "Big;Small") return;
        Assert.Equal(("4/4", 3), (PT(game, all[1]), Hurt(game, all[1])));
    }

    // ---- keywords for a while ----

    [Theory]
    [InlineData("{4}{G}", 4, 24)]
    [InlineData("{G}", 2, 22)]
    public void For_the_Common_Good_copies_a_token_and_steels_them_all(string mana, int tokens, int life)
    {
        var game = Start(new Do("Token"));
        var foe = Put(game, Token("Foe"), P1);
        Assert.False(For(game, Held(game, "For the Common Good"), mana));
        var (token, other, mine) = (Put(game, Token(), P0), Put(game, Token("Other", 3, 3), P0), Mine(game));
        Count(game, token, "flood", 1);
        As(game, "For the Common Good", mana, less: false);
        Assert.Equal((tokens, tokens - 1, life), (Tokens(game).Count, Tokens(game).Count(x => x.Card.Name == "Token" && PT(game, x.Id) == "1/1"), Life(game)));
        Assert.Equal(1, Tokens(game).Count(x => x.CountersOf("flood") > 0));
        Assert.All(Tokens(game), x => Assert.True(Has(game, x.Id, "Indestructible")));
        var late = Put(game, Token("Late"), P0);
        Assert.Equal("000", Having(game, "Indestructible", mine, foe, late));
        Turn(game, P1);
        Assert.Equal("11", Having(game, "Indestructible", token, other));
        Turn(game, P0);
        Assert.Equal("00", Having(game, "Indestructible", token, other));
    }

    [Theory]
    [InlineData(true, "24:20", Zone.Graveyard, false)]
    [InlineData(false, "22:20", Zone.Exile, true)]
    public void Blossoming_Calm_hides_you_until_your_next_turn_and_rebounds(bool again, string lives, Zone zone, bool open)
    {
        var game = Start(new Do(yes: again));
        Assert.True(CanAimAtYou(game));
        var card = Play(game, "Blossoming Calm", "{W}");
        Assert.Equal(("22:20", Zone.Exile, false), (Lives(game), In(game, card), CanAimAtYou(game)));
        Turn(game, P1);
        Assert.False(CanAimAtYou(game));
        Turn(game, P0, Step.Upkeep, Step.Main1);
        Assert.Equal((lives, zone, open), (Lives(game), In(game, card), CanAimAtYou(game)));
        Turn(game, P1);
        Turn(game, P0, Step.Upkeep, Step.Main1);
        Assert.Equal((lives, true), (Lives(game), CanAimAtYou(game)));
    }

    [Fact]
    public void Bond_of_Revival_returns_a_creature_with_haste_until_your_next_turn()
    {
        var game = Start(new Do("Theirs|Mine"));
        Dead(game, Body("Theirs"), P1);
        Dead(game, Rock());
        Assert.False(For(game, Held(game, "Bond of Revival"), "{4}{B}"));
        var mine = Dead(game, Body("Mine"));
        As(game, "Bond of Revival", "{4}{B}");
        Assert.Equal((Zone.Battlefield, true), (In(game, mine), Has(game, mine, "Haste")));
        Fight(game, [mine]);
        Assert.Equal(18, Life(game, P1));
        Turn(game, P1);
        Assert.True(Has(game, mine, "Haste"));
        Turn(game, P0);
        Assert.False(Has(game, mine, "Haste"));
    }

    [Fact]
    public void Sozins_Comet_gives_your_attackers_five_red_mana_each_for_the_combat()
    {
        var game = Start();
        var (one, two, foe) = (Mine(game), Mine(game, "Two"), Foe(game));
        Play(game, "Sozin's Comet", "{3}{R}{R}");
        var late = Mine(game, "Late");
        ObjectId[] all = [one, two, late];
        Combat(game, Step.BeginCombat, all);
        Combat(game, Step.DeclareAttackers, all);
        Assert.Equal((10, 10), (game.P0().Pool.Total, game.P0().Pool.Of(Color.Red)));
        game.Emit(new ManaAdded(P0, Color.Green, 1));
        foreach (var step in new[] { Step.DeclareBlockers, Step.CombatDamage })
        {
            Combat(game, step, all);
            Assert.Equal(10, game.P0().Pool.Total);
        }
        Combat(game, Step.EndCombat, all);
        game.Emit(new CombatEnded());
        Assert.Equal((0, 14), (game.P0().Pool.Total, Life(game, P1)));
        Turn(game, P1);
        Attack(game, foe);
        Assert.Equal(0, game.P0().Pool.Total + game.P1().Pool.Total);
        Turn(game, P0);
        Combat(game, Step.DeclareAttackers, [one]);
        Assert.Equal(0, game.P0().Pool.Total);
    }

    [Theory]
    [InlineData("Sozin's Comet", "{2}{R}")]
    [InlineData("Tergrid's Shadow", "{2}{B}{B}")]
    public void It_can_be_foretold_and_cast_on_a_later_turn(string name, string mana)
    {
        var game = Start();
        var card = Held(game, name);
        As(game, card, "{2}", ForetellExile);
        Assert.Equal((Zone.Exile, false), (In(game, card), For(game, card, mana, Foretold)));
        Turn(game, P1);
        Assert.Equal(name == "Tergrid's Shadow", For(game, card, mana, Foretold));
        Turn(game, P0);
        var mine = Mine(game);
        As(game, card, mana, Foretold);
        Assert.Equal(Zone.Graveyard, In(game, card));
        if (name == "Tergrid's Shadow") Assert.Equal(Zone.Graveyard, In(game, mine));
        else
        {
            Combat(game, Step.DeclareAttackers, [mine]);
            Assert.Equal(5, game.P0().Pool.Total);
        }
    }

    [Fact]
    public void Invisible_Force_Field_steels_up_to_four_of_your_permanents_and_rebounds()
    {
        var game = Start(new Do("Foe|Mine|Rock|Forest|Two"));
        var land = Put(game, "Forest");
        game.Emit(new Tapped(land));
        ObjectId[] all = [Foe(game), Mine(game), Put(game, Rock(), P0), land, Mine(game, "Two"), Mine(game, "Three")];
        var card = Play(game, "Invisible Force Field", "{1}{W}");
        Assert.Equal(("011110", Zone.Exile), (Having(game, "Indestructible", all), In(game, card)));
        Turn(game, P1);
        Assert.Equal("000000", Having(game, "Indestructible", all));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("011110", Zone.Graveyard), (Having(game, "Indestructible", all), In(game, card)));
    }

    [Theory]
    [InlineData("{2}{W}", "1000", 14)]
    [InlineData("{3}{W}{W}", "1100", 12)]
    [InlineData("{4}{W}{W}{W}", "1110", 10)]
    public void Phalanx_Formation_costs_more_for_each_further_target(string mana, string twice, int life)
    {
        var game = Start(new Do("One|Two|Three"));
        ObjectId[] all = [Mine(game, "One", 1, 1), Mine(game, "Two", 2, 2), Mine(game, "Three", 2, 2), Foe(game)];
        As(game, "Phalanx Formation", mana, less: false);
        Assert.Equal(twice, Having(game, "DoubleStrike", all));
        Fight(game, all[..3]);
        Assert.Equal(life, Life(game, P1));
        Turn(game, P1);
        Assert.Equal("0000", Having(game, "DoubleStrike", all));
    }

    [Theory]
    [InlineData("Island", 16)]
    [InlineData("Plains", 20)]
    public void Part_Water_lets_x_creatures_walk_through_islands(string land, int life)
    {
        var game = Start(new Do("Mine|Two|Three"));
        Put(game, land, P1);
        ObjectId[] all = [Mine(game), Mine(game, "Two"), Mine(game, "Three")], foes = Many(game, 3, Body("Foe", 0, 9), P1);
        As(game, "Part Water", "{4}{U}", less: false);
        Fight(game, all, (foes[0], all[0]), (foes[1], all[1]), (foes[2], all[2]));
        Assert.Equal((land == "Island" ? "0 0 2" : "2 2 2", life), (string.Join(" ", foes.Select(x => Hurt(game, x))), Life(game, P1)));
        Turn(game, P1);
        Turn(game, P0, Step.Untap, Step.Main1);
        Fight(game, all, (foes[0], all[0]), (foes[1], all[1]), (foes[2], all[2]));
        Assert.Equal(life, Life(game, P1));
    }

    [Fact]
    public void Quick_Draw_arms_your_creature_and_disarms_theirs()
    {
        var game = Start(new Do("Mine"));
        ObjectId[] foes = [Foe(game, has: "FirstStrike"), Foe(game, "Two", has: "DoubleStrike Flying")];
        Assert.False(For(game, Held(game, "Quick Draw"), "{R}"));
        ObjectId[] mine = [Mine(game), Mine(game, "Other", has: "DoubleStrike")];
        Play(game, "Quick Draw", "{R}");
        Assert.Equal(("3/3 2/2", "10", "01"), (PTs(game, mine), Having(game, "FirstStrike", mine), Having(game, "DoubleStrike", mine)));
        Assert.Equal(("00", "00", "01"), (Having(game, "FirstStrike", foes), Having(game, "DoubleStrike", foes), Having(game, "Flying", foes)));
        Assert.True(Has(game, Foe(game, "Late", has: "FirstStrike"), "FirstStrike"));
        Turn(game, P1);
        Assert.Equal(("2/2", "00", "10", "01"), (PT(game, mine[0]), Having(game, "FirstStrike", mine), Having(game, "FirstStrike", foes), Having(game, "DoubleStrike", foes)));
    }

    [Fact]
    public void Magnetic_Flux_lifts_your_artifact_creatures()
    {
        var game = Start();
        CardDefinition Golem(string name) => Thing(name, "{2}", "Artifact", "Creature");
        ObjectId[] all = [Put(game, Golem("Golem"), P0), Mine(game), Put(game, Rock(), P0), Put(game, Golem("Theirs"), P1)];
        Play(game, "Magnetic Flux", "{2}{U}");
        Assert.Equal("1000", Having(game, "Flying", all));
        Assert.False(Has(game, Put(game, Golem("Late"), P0), "Flying"));
        Turn(game, P1);
        Assert.Equal("0000", Having(game, "Flying", all));
    }

    [Fact]
    public void Earthshape_wakes_a_land_and_shields_what_is_no_stronger()
    {
        var game = Start(new Do("Plains|Forest"));
        Put(game, "Plains", P1);
        ObjectId[] all = [Lands(game, 1)[0], Mine(game), Mine(game, "Three", 3, 1), Mine(game, "Four", 4, 4), Foe(game)];
        Assert.True(CanAimAtYou(game));
        Play(game, "Earthshape", "{2}{W}");
        Assert.Equal(("3/3 Colorless Creature Land Forest", 3, true), (Looks(game, all[0]), Counters(game, all[0]), Has(game, all[0], "Haste")));
        Assert.Equal(("11100", "11100", false), (Having(game, "Hexproof", all), Having(game, "Indestructible", all), CanAimAtYou(game)));
        Turn(game, P1);
        Assert.Equal(("00000", "00000", true, "3/3"), (Having(game, "Hexproof", all), Having(game, "Indestructible", all), CanAimAtYou(game), PT(game, all[0])));
        game.Emit(new Untapped(all[0]));
        Dies(game, all[0]);
        Assert.Equal((Zone.Battlefield, true, "Colorless Land Forest"), (In(game, all[0]), Tapped(game, all[0]), Looks(game, all[0])));
    }

    [Fact]
    public void Mutational_Advantage_shields_what_has_counters_and_proliferates()
    {
        var game = Start(new Do("Mine|Rock"));
        ObjectId[] all = [Mine(game, toughness: 20), Put(game, Rock(), P0), Mine(game, "Two", toughness: 20), Foe(game, toughness: 20)];
        foreach (var (at, kind) in new[] { (0, "+1/+1"), (1, "charge"), (3, "+1/+1") }) Count(game, all[at], kind, 1);
        Play(game, "Mutational Advantage", "{1}{G}{U}");
        Assert.Equal((2, 2, 1), (Counters(game, all[0]), Counters(game, all[1], "charge"), Counters(game, all[3])));
        Count(game, all[0], "+1/+1", -2);
        Count(game, all[2], "+1/+1", 1);
        Assert.Equal(("1100", "1100", "0 3 3"), (Having(game, "Hexproof", all), Having(game, "Indestructible", all), Through(game, all[3], all[0], all[2], P0)));
        Turn(game, P1);
        Assert.Equal(("0000", "3"), (Having(game, "Hexproof", all), Through(game, all[3], all[0])));
    }

    [Theory]
    [InlineData(3, "4/4 2/2 5/5 3/3", "1010")]
    [InlineData(0, "1/1 2/2 5/5 3/3", "0010")]
    public void Sunbringers_Touch_bolsters_by_your_hand_and_lets_the_grown_trample(int cards, string sizes, string trample)
    {
        var game = Start();
        ObjectId[] all = [Mine(game, "Small", 1, 1), Mine(game), Mine(game, "Big", 4, 4), Foe(game)];
        Count(game, all[2], "+1/+1", 1);
        Count(game, all[3], "+1/+1", 1);
        Many(game, cards, Rock(), zone: Zone.Hand);
        Play(game, "Sunbringer's Touch", "{2}{G}{G}");
        Assert.Equal((sizes, trample), (PTs(game, all), Having(game, "Trample", all)));
        Turn(game, P1);
        Assert.Equal((sizes, "0000"), (PTs(game, all), Having(game, "Trample", all)));
    }

    [Fact]
    public void Exterminatus_destroys_even_the_indestructible_of_the_opponent()
    {
        var game = Start();
        ObjectId[] all = [Foe(game, has: "Indestructible"), Put(game, Rock() with { Keywords = ["Indestructible"] }, P1), Put(game, "Plains", P1), Mine(game), Mine(game, "Steel", has: "Indestructible"), Lands(game, 1)[0]];
        Play(game, "Exterminatus", "{5}{W}{B}");
        Assert.Equal("Graveyard,Graveyard,Battlefield,Graveyard,Battlefield,Battlefield", Zones(game, all));
    }

    [Fact]
    public void Barge_In_helps_an_attacker_and_lets_those_who_are_not_Human_trample()
    {
        var game = Start(new Do("Home|Man"));
        ObjectId[] all = [Mine(game, "Man", type: "Human"), Mine(game), Mine(game, "Home")];
        var card = Held(game, "Barge In");
        Assert.False(For(game, card, "{R}"));
        Attack(game, all[0], all[1]);
        As(game, card, "{R}");
        Assert.Equal(("4/4 2/2 2/2", "010"), (PTs(game, all), Having(game, "Trample", all)));
        Turn(game, P1);
        Assert.Equal(("2/2 2/2 2/2", "000"), (PTs(game, all), Having(game, "Trample", all)));
    }

    [Fact]
    public void Psychotic_Fury_needs_a_multicolored_creature_and_draws()
    {
        var game = Start(new Do("Mine|Foe"));
        Mine(game);
        Assert.False(For(game, Held(game, "Psychotic Fury"), "{1}{R}"));
        var foe = Foe(game, cost: "{W}{G}");
        var hand = Hand(game);
        Play(game, "Psychotic Fury", "{1}{R}");
        Assert.Equal((true, hand + 1), (Has(game, foe, "DoubleStrike"), Hand(game)));
        Turn(game, P1);
        Assert.False(Has(game, foe, "DoubleStrike"));
    }

    [Fact]
    public void Past_in_Flames_gives_flashback_to_the_spells_in_your_graveyard()
    {
        var game = Start(new Do("P1"));
        var (bolt, blaze, bear, theirs) = (Dead(game, "Lightning Bolt"), Dead(game, "Blaze"), Dead(game, Body("Mine")), Dead(game, "Lightning Bolt", P1));
        Play(game, "Past in Flames", "{3}{R}");
        var late = Dead(game, "Lightning Bolt");
        Assert.Equal((false, false, false), (For(game, bear, "{1}{G}", Flashback), For(game, theirs, "{R}", Flashback, P1), For(game, late, "{R}", Flashback)));
        As(game, bolt, "{R}", Flashback);
        As(game, blaze, "{4}{R}", Flashback, less: false);
        Assert.Equal((13, "Blaze,Lightning Bolt"), (Life(game, P1), Exiled(game)));
    }

    [Fact]
    public void Past_in_Flames_flashes_back_itself_and_lasts_a_turn()
    {
        var game = Start(new Do("P1"));
        var (bolt, past) = (Dead(game, "Lightning Bolt"), Dead(game, "Past in Flames"));
        Assert.False(For(game, bolt, "{R}", Flashback));
        As(game, past, "{4}{R}", Flashback);
        Assert.Equal((Zone.Exile, true), (In(game, past), For(game, bolt, "{R}", Flashback)));
        Turn(game, P1);
        Assert.False(For(game, bolt, "{R}", Flashback));
    }

    [Theory]
    [InlineData("{2}{G}", "3/3 3/3 2/2 3/3", "1101")]
    [InlineData("{G}", "2/2 2/2 2/2 3/3", "0001")]
    public void The_Crowd_Goes_Wild_supports_x_and_lets_all_with_counters_trample(string mana, string sizes, string trample)
    {
        var game = Start(new Do("Mine|Foe"));
        ObjectId[] all = [Mine(game), Foe(game), Mine(game, "Two"), Foe(game, "Grown")];
        Count(game, all[3], "+1/+1", 1);
        As(game, "The Crowd Goes Wild", mana, less: false);
        Count(game, all[2], "charge", 1);
        Assert.Equal((sizes, trample), (PTs(game, all), Having(game, "Trample", all)));
        Count(game, all[3], "+1/+1", -1);
        Count(game, all[2], "+1/+1", 1);
        Assert.Equal(trample, Having(game, "Trample", all));
        Turn(game, P1);
        Assert.Equal("0000", Having(game, "Trample", all));
    }

    // ---- protection ----

    [Theory]
    [InlineData("Prismatic Boon", "{2}{W}{U}", "Mine|Foe", "0 0 3 3")]
    [InlineData("Prismatic Boon", "{1}{W}{U}", "Mine|Foe", "0 3 3 3")]
    [InlineData("Brave the Elements", "{W}", "", "0 3 3 0")]
    [InlineData("Stave Off", "{W}", "Foe", "3 0 3 3")]
    [InlineData("Feat of Resistance", "{1}{W}", "Foe|Mine", "0 3 3 3")]
    public void Protection_from_the_chosen_color(string card, string mana, string aims, string red)
    {
        var game = Start(new Do(aims, says: "Red"));
        var (torch, lamp) = (Put(game, Liege("{R}"), P1), Put(game, Liege("{B}", "Lamp"), P1));
        ObjectId[] all = [Mine(game, toughness: 50, cost: "{W}"), Foe(game, toughness: 50, cost: "{W}"), Mine(game, "Green", toughness: 50), Mine(game, "Two", toughness: 50, cost: "{W}{U}")];
        As(game, card, mana, less: false);
        var late = Mine(game, "Late", toughness: 50, cost: "{W}");
        Assert.Equal((red, "3 3 3 3", "3"), (Through(game, torch, [.. all]), Through(game, lamp, [.. all]), Through(game, torch, late)));
        Assert.Equal(card == "Feat of Resistance" ? 1 : 0, Counters(game, all[0]));
        Turn(game, P1);
        Assert.Equal("3 3 3 3", Through(game, torch, [.. all]));
    }

    [Theory]
    [InlineData("Mine", "0 0 0 3 3")]
    [InlineData("Plain", "3 3 3 3 0")]
    public void Bathe_in_Light_reaches_all_that_share_a_color_with_its_target(string aim, string red)
    {
        var game = Start(new Do(aim, says: "Red"));
        var (torch, lamp) = (Put(game, Liege("{R}"), P1), Put(game, Liege("{B}", "Lamp"), P1));
        object[] all = [Mine(game, toughness: 50, cost: "{G}{W}"), Foe(game, toughness: 50, cost: "{W}{U}"), Mine(game, "Green", toughness: 50), Mine(game, "Red", toughness: 50, cost: "{R}"), Foe(game, "Plain", toughness: 50, cost: "{3}")];
        Put(game, Body("Golem", cost: "{2}"), P0);
        Play(game, "Bathe in Light", "{1}{W}");
        Assert.Equal((red, "3 3 3 3 3"), (Through(game, torch, all), Through(game, lamp, all)));
        Turn(game, P1);
        Assert.Equal("3 3 3 3 3", Through(game, torch, all));
    }

    // ---- stronger and weaker until end of turn ----

    [Theory]
    [InlineData("A|B", "3/2 4/3 2/2", 7, 23)]
    [InlineData("A", "3/2 3/3 2/2", 3, 23)]
    public void Tandem_Takedown_lets_up_to_two_of_yours_hit_another(string aims, string sizes, int hurt, int life)
    {
        var game = Start(new Picks(aims + ";Foe"));
        ObjectId[] all = [Mine(game, "A", has: "Lifelink"), Mine(game, "B", 3, 3), Mine(game, "C")];
        var foe = Foe(game, toughness: 9);
        Play(game, "Tandem Takedown", "{1}{G}{G}");
        Assert.Equal((sizes, hurt, life, 0), (PTs(game, all), Hurt(game, foe), Life(game), Hurt(game, all[0])));
        Turn(game, P1);
        Assert.Equal("2/2 3/3 2/2", PTs(game, all));
    }

    [Fact]
    public void Tandem_Takedown_hits_a_planeswalker_with_the_one_that_is_left()
    {
        var game = Start(new Picks("A|B;Walker"));
        var (a, b, walker) = (Mine(game, "A"), Mine(game, "B", 3, 3), Put(game, Walker(), P1));
        As(game, "Tandem Takedown", "{1}{G}{G}", settle: false);
        game.MoveToZone(b, Zone.Graveyard);
        Settle(game);
        Assert.Equal(("3/2", 2), (PT(game, a), Counters(game, walker, "loyalty")));
    }

    [Theory]
    [InlineData("One|Foe", true, "4/3 1/1 4/3", "110", 1)]
    [InlineData("One", false, "4/3 1/1 2/2", "000", 0)]
    public void Heroic_Teamwork_draws_when_the_team_is_tapped(string aims, bool team, string sizes, string tapped, int drawn)
    {
        var game = Start(new Picks(team ? "One|Two;" + aims : aims, new Do(no: team ? null : "teamwork")));
        ObjectId[] all = [Mine(game, "One"), Mine(game, "Two", 1, 1), Foe(game)];
        Play(game, "Heroic Teamwork", "{2}{W}");
        Assert.Equal((sizes, tapped, drawn), (PTs(game, all), string.Concat(all.Select(x => Tapped(game, x) ? 1 : 0)), Hand(game)));
        Turn(game, P1);
        Assert.Equal("2/2 1/1 2/2", PTs(game, all));
    }

    [Fact]
    public void Heroic_Teamwork_wants_a_power_of_three()
    {
        var game = Start(new Do("One"));
        var one = Mine(game, "One");
        Foe(game, power: 5);
        Play(game, "Heroic Teamwork", "{2}{W}");
        Assert.Equal(("4/3", false, 0), (PT(game, one), Tapped(game, one), Hand(game)));
    }

    [Theory]
    [InlineData("{U}", -1, "5/5 1/5 5/5")]
    [InlineData("{2}{U}", Overload, "5/5 1/5 1/5")]
    public void Downsize_shrinks_one_or_with_overload_each_that_is_not_yours(string mana, int way, string sizes)
    {
        var game = Start(new Do("Mine|Foe"));
        ObjectId[] all = [Mine(game, power: 5, toughness: 5), Foe(game, power: 5, toughness: 5), Foe(game, "Shy", 5, 5, has: "Hexproof")];
        As(game, "Downsize", mana, way);
        Assert.Equal(sizes, PTs(game, all));
        Turn(game, P1);
        Assert.Equal("5/5 5/5 5/5", PTs(game, all));
    }

    [Theory]
    [InlineData("One|Two", "Neutralize the Guards,One,Two", "Three")]
    [InlineData("Two", "Neutralize the Guards,Two", "One")]
    public void Neutralize_the_Guards_weakens_theirs_and_surveils_two(string wants, string buried, string top)
    {
        var game = Start(new Picks("P1;" + wants));
        foreach (var name in new[] { "Three", "Two", "One" }) Top(game, Rock(name));
        ObjectId[] all = [Mine(game), Foe(game), Foe(game, "Weak", 1, 1)];
        Play(game, "Neutralize the Guards", "{2}{B}");
        Assert.Equal(("2/2 1/1", Zone.Graveyard), (PTs(game, all[..2]), In(game, all[2])));
        Assert.Equal((buried, top), (Grave(game), game.State.Object(game.P0().Library[0]).Card.Name));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, all[1]));
    }

    [Fact]
    public void Battle_Frenzy_helps_green_creatures_more()
    {
        var game = Start();
        ObjectId[] all = [Mine(game), Mine(game, "Gold", cost: "{R}{G}"), Mine(game, "Red", cost: "{R}"), Mine(game, "Plain", cost: "{2}"), Foe(game), Foe(game, "Red", cost: "{R}")];
        Play(game, "Battle Frenzy", "{2}{R}");
        Assert.Equal("3/3 3/3 3/2 3/2 2/2 2/2", PTs(game, all));
        Turn(game, P1);
        Assert.Equal("2/2 2/2 2/2 2/2 2/2 2/2", PTs(game, all));
    }

    [Theory]
    [InlineData(false, 3, 4)]
    [InlineData(true, 0, 0)]
    public void Hunt_the_Hunter_makes_green_fight_green(bool gone, int hurt, int dealt)
    {
        var game = Start(new Do("Red|Mine|Foe"));
        var (_, mine) = (Mine(game, "Red", cost: "{R}"), Mine(game, toughness: 3));
        Foe(game, "Red", cost: "{R}");
        Assert.False(For(game, Held(game, "Hunt the Hunter"), "{G}"));
        var foe = Foe(game, power: 3, toughness: 9);
        As(game, "Hunt the Hunter", "{G}", settle: false);
        if (gone) game.MoveToZone(foe, Zone.Graveyard);
        Settle(game);
        Assert.Equal(("4/5", hurt, dealt), (PT(game, mine), Hurt(game, mine), Hurt(game, foe)));
    }

    [Fact]
    public void Rally_of_Wings_untaps_yours_and_lifts_the_fliers()
    {
        var game = Start();
        ObjectId[] all = [Mine(game), Mine(game, "Bird", has: "Flying"), Foe(game, has: "Flying"), Lands(game, 1)[0]];
        foreach (var x in all[..3]) game.Emit(new Tapped(x));
        Play(game, "Rally of Wings", "{1}{W}");
        Assert.Equal(("2/2 4/4 2/2", "0011", "2/2"), (PTs(game, all[..3]), string.Concat(all.Select(x => Tapped(game, x) ? 1 : 0)), PT(game, Mine(game, "Late", has: "Flying"))));
        Turn(game, P1);
        Assert.Equal("2/2 2/2 2/2", PTs(game, all[..3]));
    }

    [Theory]
    [InlineData("blocked")]
    [InlineData("blocking")]
    public void Tactical_Advantage_is_for_yours_in_a_blocked_fight(string how)
    {
        var game = Start(new Do("Foe|Free|Mine"));
        var (mine, free, foe, card) = (Mine(game), Mine(game, "Free"), Foe(game), Held(game, "Tactical Advantage"));
        Assert.False(For(game, card, "{W}"));
        if (how == "blocking") Turn(game, P1);
        if (how == "blocked") Attack(game, mine, free);
        else Attack(game, foe);
        Assert.False(For(game, card, "{W}"));
        Block(game, how == "blocked" ? (foe, mine) : (mine, foe));
        As(game, card, "{W}");
        Assert.Equal("4/4 2/2 2/2", PTs(game, mine, free, foe));
        Clash(game);
        Assert.Equal((Zone.Battlefield, Zone.Graveyard), (In(game, mine), In(game, foe)));
        Turn(game, P0);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Fact]
    public void Consume_Strength_takes_from_one_what_it_gives_another()
    {
        var game = Start(new Picks("Mine;Mine|Foe"));
        var mine = Mine(game, toughness: 3);
        Assert.False(For(game, Held(game, "Consume Strength"), "{1}{B}{G}"));
        var foe = Foe(game, power: 4, toughness: 4);
        Play(game, "Consume Strength", "{1}{B}{G}");
        Assert.Equal("4/5 2/2", PTs(game, mine, foe));
        Turn(game, P1);
        Assert.Equal("2/3 4/4", PTs(game, mine, foe));
    }

    [Theory]
    [InlineData("Mine;Foe", "4/4 3/3")]
    [InlineData("Mine;Mine", "4/4 2/2")]
    public void Mabels_Mettle_helps_one_more_and_up_to_one_other_less(string aims, string sizes)
    {
        var game = Start(new Picks(aims));
        var (mine, foe) = (Mine(game), Foe(game));
        Play(game, "Mabel's Mettle", "{1}{W}");
        Assert.Equal(sizes, PTs(game, mine, foe));
        Turn(game, P1);
        Assert.Equal("2/2 2/2", PTs(game, mine, foe));
    }

    [Fact]
    public void Terisiares_Devastation_makes_Powerstones_and_weakens_all_by_your_artifacts()
    {
        var game = Start();
        ObjectId[] all = [Put(game, Rock(), P0), Mine(game, power: 5, toughness: 5), Foe(game, power: 4, toughness: 4), Foe(game, "Small", 3, 3)];
        Put(game, Rock("Theirs"), P1);
        As(game, "Terisiare's Devastation", "{4}{B}{B}", less: false);
        Assert.Equal(("18:20", "2 Colorless Artifact Powerstone", true), (Lives(game), Made(game), Tokens(game).All(x => x.Tapped)));
        Assert.Equal(("2/2 1/1", Zone.Graveyard), (PTs(game, all[1], all[2]), In(game, all[3])));
        foreach (var x in Tokens(game)) game.Emit(new Untapped(x.Id));
        var (bear, thing) = (Held(game, Creature("Cheap", cost: "{1}")), Held(game, Rock("Thing", "{2}")));
        Assert.Equal((false, true), (For(game, bear, ""), For(game, thing, "")));
        Turn(game, P1);
        Assert.Equal("5/5 4/4", PTs(game, all[1], all[2]));
    }

    [Theory]
    [InlineData("Goblin", "2/2")]
    [InlineData("Elf", "4/4")]
    public void Packs_Disdain_counts_your_permanents_of_the_chosen_type(string type, string size)
    {
        var game = Start(new Do("Foe", says: type));
        var foe = Foe(game, power: 5, toughness: 5, type: "Goblin");
        Mine(game, "Goblin", type: "Goblin");
        Mine(game, "Both", type: "Elf Goblin");
        Put(game, Of("Goblin", "Kin", "{1}", "Kindred", "Enchantment"), P0);
        Play(game, "Pack's Disdain", "{1}{B}");
        Assert.Equal(size, PT(game, foe));
        Turn(game, P1);
        Assert.Equal("5/5", PT(game, foe));
    }

    [Theory]
    [InlineData("A|B", "6/6", "Battlefield,Graveyard,Graveyard")]
    [InlineData("None", "2/2", "Battlefield,Battlefield,Battlefield")]
    public void Vicious_Betrayal_grows_with_each_creature_sacrificed(string given, string size, string zones)
    {
        var game = Start(new Picks("Mine;" + given));
        ObjectId[] all = [Mine(game), Mine(game, "A"), Mine(game, "B")];
        var foe = Foe(game, "A");
        Play(game, "Vicious Betrayal", "{3}{B}{B}");
        Assert.Equal((size, zones, Zone.Battlefield), (PT(game, all[0]), Zones(game, all), In(game, foe)));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, all[0]));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Gold_Rush_grows_a_creature_with_your_Treasures(bool creature)
    {
        var game = Start();
        var mine = creature ? Mine(game) : default;
        Put(game, Token("Treasure") with { Types = ["Artifact"], Subtypes = ["Treasure"], Colors = [] }, P0);
        Put(game, Of("Treasure", "Theirs", "{1}", "Artifact"), P1);
        Play(game, "Gold Rush", "{1}{G}");
        Assert.Equal((2, 0), (On(game, "Treasure"), On(game, "Treasure", P1)));
        if (!creature) return;
        Put(game, Of("Treasure", "Later", "{1}", "Artifact"), P0);
        Assert.Equal("6/6", PT(game, mine));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Theory]
    [InlineData("Eyeblight Massacre", "{2}{B}{B}", null, "1/1 3/3 1/1 3/3")]
    [InlineData("Crippling Fear", "{2}{B}{B}", "Elf", "- 3/3 - 3/3")]
    [InlineData("Crippling Fear", "{2}{B}{B}", "Dragon", "- - - 3/3")]
    [InlineData("Outbreak", "{3}{B}", "Elf", "3/3 2/2 3/3 2/2")]
    [InlineData("Outbreak", "{3}{B}", "Dragon", "3/3 3/3 3/3 2/2")]
    public void Creatures_are_weakened_by_their_type(string card, string mana, string type, string sizes)
    {
        var game = Start(new Do(says: type));
        ObjectId[] all = [Mine(game, toughness: 3, power: 3), Mine(game, "Elf", 3, 3, "Elf"), Foe(game, power: 3, toughness: 3, type: "Human"), Foe(game, "Both", 3, 3, "Dragon Elf")];
        Play(game, card, mana);
        Assert.Equal(sizes, string.Join(" ", all.Select(x => In(game, x) == Zone.Battlefield ? PT(game, x) : "-")));
        var late = (Mine(game, "Late", 3, 3), Mine(game, "Late", 3, 3, "Elf"));
        Assert.Equal("3/3 3/3", PTs(game, late.Item1, late.Item2));
        Turn(game, P1);
        Assert.Equal("3/3", PT(game, all[3]));
    }

    [Theory]
    [InlineData("Watery Grave", true)]
    [InlineData("Forest", false)]
    public void Outbreak_can_be_paid_with_a_Swamp_card(string land, bool free)
    {
        var game = Start(new Do(land, says: "Bear"));
        var (foe, card, held) = (Foe(game), Held(game, "Outbreak"), Held(game, land));
        Assert.Equal(free, For(game, card, "", 0));
        if (!free) return;
        As(game, card, "", 0);
        Assert.Equal(("1/1", Zone.Graveyard), (PT(game, foe), In(game, held)));
    }

    [Fact]
    public void Scavenger_Regent_flies_and_asks_a_card_of_who_aims_at_it()
    {
        var game = Start(second: new Do("Scavenger Regent"));
        var it = Play(game, "Scavenger Regent // Exude Toxin", "{3}{B}");
        Assert.Equal(("4/4 Black Creature Dragon", true), (Looks(game, it), Has(game, it, "Flying")));
        var (one, two) = (Held(game, "Murder", P1), Held(game, "Murder", P1));
        As(game, one, "{1}{B}{B}", by: P1);
        Assert.Equal((Zone.Graveyard, 0), (In(game, it), Hand(game, P1)));
        var again = Enter(game, "Scavenger Regent // Exude Toxin");
        game.MoveToZone(two, Zone.Hand);
        As(game, two, "{1}{B}{B}", by: P1);
        Assert.Equal((Zone.Battlefield, Zone.Graveyard), (In(game, again), In(game, two)));
    }

    [Fact]
    public void Exude_Toxin_weakens_all_but_Dragons_and_is_shuffled_away()
    {
        var game = Start();
        ObjectId[] all = [Mine(game, power: 4, toughness: 4), Foe(game, power: 3, toughness: 3), Foe(game, "Dragon", 3, 3, "Dragon")];
        var card = As(game, "Scavenger Regent // Exude Toxin", "{3}{B}{B}", BackFace, less: false);
        Assert.Equal(("1/1 3/3", Zone.Graveyard, Zone.Library, 41), (PTs(game, all[0], all[2]), In(game, all[1]), In(game, card), Library(game)));
        Turn(game, P1);
        Assert.Equal("4/4", PT(game, all[0]));
    }

    [Theory]
    [InlineData(true, "4/2 4/2 2/2")]
    [InlineData(false, "3/2 3/2 2/2")]
    public void Mercadias_Downfall_counts_the_nonbasic_lands_of_the_one_attacked(bool mine, string sizes)
    {
        var game = Start();
        foreach (var land in new[] { "Watery Grave", "Blood Crypt", "Plains" }) Lands(game, 1, land, P1);
        Lands(game, 1, "Steam Vents");
        ObjectId[] all = [.. new[] { "One", "Two", "Home" }.Select(x => mine ? Mine(game, x) : Foe(game, x))];
        if (!mine) Turn(game, P1);
        Attack(game, all[0], all[1]);
        Play(game, "Mercadia's Downfall", "{2}{R}");
        Assert.Equal(sizes, PTs(game, all));
        Turn(game, mine ? P1 : P0);
        Assert.Equal("2/2 2/2 2/2", PTs(game, all));
    }

    [Fact]
    public void Glistening_Deluge_takes_more_from_green_and_white()
    {
        var game = Start();
        ObjectId[] all = [Mine(game, power: 4, toughness: 4), Foe(game, power: 4, toughness: 4, cost: "{W}"), Foe(game, "Two", 4, 4, cost: "{G}{W}"), Foe(game, "Red", 4, 4, cost: "{R}"), Mine(game, "Plain", 4, 4, cost: "{2}")];
        Play(game, "Glistening Deluge", "{1}{B}{B}");
        Assert.Equal("1/1 1/1 1/1 3/3 3/3", PTs(game, all));
        Turn(game, P1);
        Assert.Equal("4/4 4/4 4/4 4/4 4/4", PTs(game, all));
    }

    [Fact]
    public void Blood_Frenzy_strengthens_an_attacker_that_dies_at_the_end()
    {
        var game = Start(new Do("Home|Mine"));
        var (mine, card, again) = (Mine(game), Held(game, "Blood Frenzy"), Held(game, "Blood Frenzy"));
        Mine(game, "Home");
        Assert.False(For(game, card, "{1}{R}"));
        Combat(game, Step.DeclareAttackers, [mine]);
        As(game, card, "{1}{R}");
        Assert.Equal("6/2", PT(game, mine));
        Combat(game, Step.DeclareBlockers, [mine]);
        Assert.True(For(game, again, "{1}{R}"));
        Combat(game, Step.CombatDamage, [mine]);
        Assert.Equal((14, false, Zone.Battlefield), (Life(game, P1), For(game, again, "{1}{R}"), In(game, mine)));
        game.Emit(new CombatEnded());
        Combat(game, Step.End, []);
        Assert.Equal((Zone.Graveyard, "Home"), (In(game, mine), Board(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Executioners_Swing_needs_a_creature_that_dealt_damage(bool combat)
    {
        var game = Start(new Do("Foe"));
        var (foe, other, card) = (Foe(game, power: 7, toughness: 7), Foe(game, "Other", 7, 7), Held(game, "Executioner's Swing"));
        Assert.False(For(game, card, "{W}{B}"));
        Hit(game, other, P0, 1, combat);
        Assert.True(For(game, card, "{W}{B}"));
        Hit(game, foe, other, 1);
        As(game, card, "{W}{B}");
        Assert.Equal("2/2 7/7", PTs(game, foe, other));
        Turn(game, P1);
        Assert.Equal(("7/7", false), (PT(game, foe), For(game, Held(game, "Executioner's Swing"), "{W}{B}")));
    }

    [Fact]
    public void Hazardous_Conditions_spares_creatures_with_counters()
    {
        var game = Start();
        ObjectId[] all = [Mine(game), Foe(game, power: 3, toughness: 3), Foe(game, "Charged"), Mine(game, "Grown")];
        Count(game, all[2], "charge", 1);
        Count(game, all[3], "+1/+1", 1);
        Play(game, "Hazardous Conditions", "{2}{B}{G}");
        Count(game, all[2], "charge", -1);
        Count(game, all[1], "charge", 1);
        Assert.Equal((Zone.Graveyard, "1/1 2/2 3/3"), (In(game, all[0]), PTs(game, all[1..])));
        Turn(game, P1);
        Assert.Equal("3/3", PT(game, all[1]));
    }

    [Theory]
    [InlineData("Desert's Due", "{1}{B}", 2, "4/4")]
    [InlineData("Desert's Due", "{1}{B}", 0, "6/6")]
    [InlineData("Compound Fracture", "{B}", 2, "5/5")]
    [InlineData("Compound Fracture", "{B}", 0, "7/7")]
    public void A_creature_shrinks_by_more_for_what_you_have(string card, string mana, int count, string size)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, power: 8, toughness: 8);
        if (card == "Desert's Due")
        {
            Many(game, count, Of("Desert", "Dune", "", "Land"));
            Put(game, Of("Desert", "Dune", "", "Land"), P1);
            Lands(game, 1);
        }
        else
        {
            Many(game, count, Named(card), zone: Zone.Graveyard);
            Dead(game, card, P1);
            Dead(game, Rock());
        }
        Play(game, card, mana);
        Assert.Equal(size, PT(game, foe));
        Turn(game, P1);
        Assert.Equal("8/8", PT(game, foe));
    }

    [Fact]
    public void Bile_Blight_reaches_all_with_the_name_of_its_target()
    {
        var game = Start(new Do("Shy|Foe"));
        ObjectId[] all = [Foe(game, power: 4, toughness: 4), Mine(game, "Foe", 4, 4), Put(game, Token("Foe", 3, 3), P1), Foe(game, "Foe", 5, 5, has: "Hexproof"), Foe(game, "Other")];
        Foe(game, "Shy", has: "Hexproof");
        Play(game, "Bile Blight", "{B}{B}");
        Assert.Equal("1/1 1/1 2/2 2/2", PTs(game, all[0], all[1], all[3], all[4]));
        Assert.Empty(Tokens(game, P1));
        Turn(game, P1);
        Assert.Equal("4/4 4/4", PTs(game, all[0], all[1]));
    }

    // ---- sorceries with flash ----

    [Fact]
    public void Graveyard_Shift_has_flash_with_five_mana_values_in_your_graveyard()
    {
        var game = Start(new Do("Theirs|Mine"));
        var (card, mine) = (Held(game, "Graveyard Shift"), Dead(game, Body("Mine")));
        foreach (var x in new[] { Rock("1", "{1}"), Rock("3", "{3}"), Rock("3", "{2}{U}"), Named("Forest") }) Dead(game, x);
        foreach (var x in new[] { Body("Theirs"), Rock("7", "{7}"), Rock("8", "{8}") }) Dead(game, x, P1);
        Assert.True(For(game, card, "{4}{B}"));
        Turn(game, P1);
        Assert.False(For(game, card, "{4}{B}"));
        Dead(game, Rock("5", "{5}"));
        As(game, card, "{4}{B}");
        Assert.Equal((Zone.Battlefield, P0, "1,3,3,5,Forest,Graveyard Shift"), (In(game, mine), Whose(game, mine), Grave(game)));
    }

    [Fact]
    public void Crashing_Tide_has_flash_with_a_Merfolk_returns_a_creature_and_draws()
    {
        var game = Start(new Do("Foe"));
        var (foe, card) = (Foe(game, type: "Merfolk"), Held(game, "Crashing Tide"));
        Assert.True(For(game, card, "{2}{U}"));
        Turn(game, P1);
        Assert.False(For(game, card, "{2}{U}"));
        Mine(game, type: "Merfolk");
        game.Emit(new ControlChanged(foe, P0));
        As(game, card, "{2}{U}");
        Assert.Equal(("Foe", "Forest"), (HandNames(game, P1), HandNames(game)));
    }

    [Fact]
    public void Mutual_Destruction_has_flash_with_a_permanent_with_flash_and_takes_one_of_each()
    {
        var game = Start(new Picks("Foe;Fodder"));
        var (foe, card) = (Foe(game, has: "Flash"), Held(game, "Mutual Destruction"));
        Assert.False(For(game, card, "{B}"));
        var mine = Mine(game);
        Assert.True(For(game, card, "{B}"));
        Turn(game, P1);
        Assert.False(For(game, card, "{B}"));
        var fodder = Mine(game, "Fodder", has: "Flash");
        As(game, card, "{B}");
        Assert.Equal("Graveyard,Battlefield,Graveyard", Zones(game, foe, mine, fodder));
    }

    [Theory]
    [InlineData("P0", false)]
    [InlineData("P1", true)]
    [InlineData("Foe", true)]
    [InlineData("Mine", false)]
    public void Take_for_a_Ride_has_flash_after_a_crime(string aim, bool flash)
    {
        var game = Start(new Do(aim));
        var (foe, card) = (Foe(game, toughness: 9), Held(game, "Take for a Ride"));
        Mine(game, toughness: 9);
        Turn(game, P1);
        Assert.False(For(game, card, "{2}{R}"));
        As(game, "Lightning Bolt", "{R}");
        Assert.Equal(flash, For(game, card, "{2}{R}"));
        if (aim == "Foe")
        {
            As(game, card, "{2}{R}");
            Assert.Equal(P0, Whose(game, foe));
        }
        Turn(game, P1);
        Assert.False(For(game, Held(game, "Take for a Ride"), "{2}{R}"));
    }

    [Fact]
    public void Take_for_a_Ride_borrows_a_creature_for_the_turn()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        game.Emit(new Tapped(foe));
        Play(game, "Take for a Ride", "{2}{R}");
        Assert.Equal((P0, false, true), (Whose(game, foe), Tapped(game, foe), Has(game, foe, "Haste")));
        Turn(game, P1);
        Assert.Equal((P1, false), (Whose(game, foe), Has(game, foe, "Haste")));
    }

    [Fact]
    public void Chance_for_Glory_gives_a_turn_and_then_loses_the_game()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        Play(game, "Chance for Glory", "{1}{R}{W}");
        var late = Mine(game, "Late");
        Assert.Equal("100", Having(game, "Indestructible", mine, foe, late));
        Assert.Equal([P0], game.ExtraTurns);
        Combat(game, Step.End, []);
        Assert.False(game.P0().Lost);
        game.Run(game.State.Turn + 1);
        Assert.Equal((true, false, P0), (game.P0().Lost, game.P1().Lost, game.State.ActivePlayer));
    }

    [Fact]
    public void Chance_for_Glory_steels_your_creatures_for_good()
    {
        var game = Start();
        var mine = Mine(game);
        Play(game, "Chance for Glory", "{1}{R}{W}");
        Turn(game, P0);
        Turn(game, P1);
        Cast(game, "Day of Judgment", P1);
        Assert.Equal((Zone.Battlefield, true), (In(game, mine), Has(game, mine, "Indestructible")));
    }

    [Theory]
    [InlineData("Final Fortune", "{R}{R}")]
    [InlineData("Last Chance", "{R}{R}")]
    [InlineData("Alchemist's Gambit", "{1}{R}{R}")]
    public void The_game_is_lost_at_the_end_of_the_added_turn_alone(string card, string mana)
    {
        var game = Start();
        Play(game, card, mana);
        Combat(game, Step.End, []);
        Assert.False(game.P0().Lost);
        game.Run(game.State.Turn + 1);
        Assert.Equal((true, P0), (game.P0().Lost, game.State.ActivePlayer));
    }

    [Fact]
    public void Final_Fortune_in_the_turn_of_the_opponent_waits_for_your_added_turn()
    {
        var game = Start();
        Turn(game, P1);
        As(game, "Final Fortune", "{R}{R}");
        Combat(game, Step.End, []);
        Assert.False(game.P0().Lost);
        game.Run(game.State.Turn + 1);
        Assert.Equal((true, P0), (game.P0().Lost, game.State.ActivePlayer));
    }

    // ---- counters ----

    [Theory]
    [InlineData("{2}{G}", "1 1 0")]
    [InlineData("{1}{G}", "1 0 0")]
    public void Thrive_puts_a_counter_on_each_of_x_creatures(string mana, string counters)
    {
        var game = Start(new Do("Mine|Foe"));
        ObjectId[] all = [Mine(game), Foe(game), Mine(game, "Two")];
        As(game, "Thrive", mana, less: false);
        Assert.Equal(counters, string.Join(" ", all.Select(x => Counters(game, x))));
    }

    [Theory]
    [InlineData("P1;Mine", "Double", "0 0 1 1", "DoubleStrike", "Lifelink", false)]
    [InlineData("P0;Foe", "Lifelink", "1 1 0 0", "Lifelink", "DoubleStrike", true)]
    public void Practiced_Offense_grows_a_team_and_arms_one_creature(string aims, string says, string counters, string has, string lacks, bool back)
    {
        var game = Start(new Picks(aims, new Do(says: says)));
        ObjectId[] all = [Mine(game), Mine(game, "Two"), Foe(game), Foe(game, "Two")];
        var card = back ? As(game, Dead(game, "Practiced Offense"), "{1}{W}", Flashback) : Play(game, "Practiced Offense", "{2}{W}");
        Assert.Equal((counters, back ? "0010" : "1000", "0000", back ? Zone.Exile : Zone.Graveyard), (string.Join(" ", all.Select(x => Counters(game, x))), Having(game, has, all), Having(game, lacks, all), In(game, card)));
        Turn(game, P1);
        Assert.Equal(("0000", counters), (Having(game, has, all), string.Join(" ", all.Select(x => Counters(game, x)))));
    }

    [Fact]
    public void Humiliate_takes_a_nonland_card_you_choose_and_grows_a_creature_of_yours()
    {
        var game = Start(new Do("Plains|Mine|Gem|Foe"), new Do("Rock"));
        foreach (var x in new[] { Named("Plains"), Rock(), Rock("Gem") }) Held(game, x, P1);
        ObjectId[] all = [Mine(game), Mine(game, "Two"), Foe(game)];
        Play(game, "Humiliate", "{W}{B}");
        Assert.Equal(("Plains,Rock", "Gem", "1 0 0"), (HandNames(game, P1), Grave(game, P1), string.Join(" ", all.Select(x => Counters(game, x)))));
    }

    [Fact]
    public void Check_for_Traps_costs_them_a_life_for_an_instant()
    {
        var game = Start();
        Held(game, "Shock", P1);
        Play(game, "Check for Traps", "{1}{B}");
        Assert.Equal(("20:19", "Shock"), (Lives(game), Exiled(game, P1)));
    }

    [Fact]
    public void Humiliate_works_without_a_creature()
    {
        var game = Start();
        Held(game, Rock(), P1);
        Play(game, "Humiliate", "{W}{B}");
        Assert.Equal("Rock", Grave(game, P1));
    }

    [Theory]
    [InlineData("{2}{R}")]
    [InlineData("{2}{W}")]
    public void Fuss_grows_your_attackers(string mana)
    {
        var game = Start();
        ObjectId[] all = [Mine(game), Mine(game, "Two"), Mine(game, "Home"), Foe(game)];
        Attack(game, all[0], all[1]);
        As(game, "Fuss // Bother", mana);
        Assert.Equal("3/3 3/3 2/2 2/2", PTs(game, all));
        Turn(game, P1);
        Attack(game, all[3]);
        As(game, "Fuss // Bother", mana);
        Assert.Equal("3/3 3/3 2/2 2/2", PTs(game, all));
    }

    [Theory]
    [InlineData("{4}{W}{U}")]
    [InlineData("{4}{U}{U}")]
    public void Bother_makes_three_Thopters_and_surveils_two(string mana)
    {
        var game = Start(new Do("Two"));
        foreach (var name in new[] { "Three", "Two", "One" }) Top(game, Rock(name));
        var card = As(game, "Fuss // Bother", mana, BackFace);
        Assert.Equal(("3 1/1 Colorless Artifact Creature Thopter", true), (Made(game), Tokens(game).All(x => Has(game, x.Id, "Flying"))));
        Assert.Equal((Zone.Graveyard, true, "One"), (In(game, card), Grave(game).EndsWith(",Two"), game.State.Object(game.P0().Library[0]).Card.Name));
    }

    [Theory]
    [InlineData(Zone.Library, true, Zone.Hand)]
    [InlineData(Zone.Graveyard, true, Zone.Hand)]
    [InlineData(Zone.Library, false, Zone.Library)]
    public void Lilianas_Influence_withers_their_creatures_and_fetches_Liliana(Zone zone, bool yes, Zone then)
    {
        var game = Start(new Do("Liliana, Death Wielder|Mine", yes: yes));
        var (mine, foe, small, liliana) = (Mine(game), Foe(game, power: 3, toughness: 3), Foe(game, "Small", 1, 1), Put(game, "Liliana, Death Wielder", P0, zone));
        var before = game.P0().Library;
        Play(game, "Liliana's Influence", "{4}{B}{B}");
        Assert.Equal(("2/2 2/2", 1, Zone.Graveyard, then), (PTs(game, mine, foe), Counters(game, foe, "-1/-1"), In(game, small), In(game, liliana)));
        if (zone == Zone.Library) Assert.Equal(yes, Shuffled(game, before));
    }

    [Fact]
    public void Darkness_Descends_puts_two_counters_on_every_creature()
    {
        var game = Start();
        ObjectId[] all = [Mine(game), Mine(game, "Big", 4, 4), Foe(game, power: 3, toughness: 3)];
        Play(game, "Darkness Descends", "{2}{B}{B}");
        Assert.Equal((Zone.Graveyard, "2/2 1/1", 2), (In(game, all[0]), PTs(game, all[1..]), Counters(game, all[2], "-1/-1")));
    }

    [Fact]
    public void Choking_Fumes_withers_each_attacker()
    {
        var game = Start();
        ObjectId[] all = [Foe(game), Foe(game, "Small", 1, 1), Foe(game, "Home"), Mine(game)];
        Turn(game, P1);
        Attack(game, all[0], all[1]);
        Play(game, "Choking Fumes", "{2}{W}");
        Assert.Equal(("1/1 2/2 2/2", Zone.Graveyard, 1), (PTs(game, all[0], all[2], all[3]), In(game, all[1]), Counters(game, all[0], "-1/-1")));
    }

    [Fact]
    public void Stinging_Shot_withers_a_flier()
    {
        var game = Start(new Do("Foe|Bird"));
        Foe(game);
        Assert.False(For(game, Held(game, "Stinging Shot"), "{G}"));
        var bird = Foe(game, "Bird", 5, 5, has: "Flying");
        As(game, "Stinging Shot", "{G}");
        Assert.Equal(("2/2", 3), (PT(game, bird), Counters(game, bird, "-1/-1")));
    }

    [Fact]
    public void Stinging_Shot_can_be_cycled()
    {
        var game = Start();
        var card = Held(game, "Stinging Shot");
        Pay(game, card, "{2}", "cycling");
        Assert.Equal((Zone.Graveyard, "Forest"), (In(game, card), HandNames(game)));
    }

    [Theory]
    [InlineData(2, Zone.Graveyard)]
    [InlineData(3, Zone.Battlefield)]
    public void Puncture_Bolt_burns_and_withers(int toughness, Zone zone)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, toughness: toughness);
        Play(game, "Puncture Bolt", "{1}{R}");
        Assert.Equal(zone, In(game, foe));
        if (zone == Zone.Battlefield) Assert.Equal(("1/2", 1, 1), (PT(game, foe), Hurt(game, foe), Counters(game, foe, "-1/-1")));
    }

    [Theory]
    [InlineData("A|B;A;B", "1100", "1000", "0100")]
    [InlineData("A|B;B;B", "1100", "0100", "0100")]
    [InlineData("C;C;C", "0010", "0010", "0010")]
    public void Call_of_the_Death_Dweller_returns_two_and_arms_either(string picks, string back, string deathtouch, string menace)
    {
        var game = Start(new Picks(picks));
        ObjectId[] all = [Dead(game, Body("A", cost: "{B}")), Dead(game, Body("B", cost: "{1}{B}")), Dead(game, Body("C", cost: "{2}{B}")), Dead(game, Body("D", cost: "{3}{B}"))];
        Play(game, "Call of the Death-Dweller", "{2}{B}");
        string Armed(string kind) => string.Concat(all.Select(x => In(game, x) == Zone.Battlefield && Counters(game, x, kind) > 0 ? 1 : 0));
        Assert.Equal((back, deathtouch, menace), (string.Concat(all.Select(x => In(game, x) == Zone.Battlefield ? 1 : 0)), Armed("deathtouch"), Armed("menace")));
        Assert.Equal((deathtouch, menace), (Having(game, "Deathtouch", all), Having(game, "Menace", all)));
    }

    [Fact]
    public void Call_of_the_Death_Dweller_returns_no_more_than_three_mana_value_together()
    {
        var game = Start(new Picks("A|C;A;A"));
        ObjectId[] all = [Dead(game, Body("A", cost: "{B}")), Dead(game, Body("C", cost: "{2}{B}"))];
        Play(game, "Call of the Death-Dweller", "{2}{B}");
        Assert.Equal(1, all.Count(x => In(game, x) == Zone.Battlefield));
    }

    [Theory]
    [InlineData("Heightened Reflexes", "{R}", "FirstStrike", "3/2")]
    [InlineData("Sudden Spinnerets", "{G}", "Reach", "3/5")]
    [InlineData("Fully Grown", "{2}{G}", "Trample", "5/5")]
    [InlineData("Free from Flesh", "{R}", null, "4/4")]
    public void The_keyword_counter_outlasts_the_strength(string card, string mana, string keyword, string size)
    {
        var game = Start(new Do("Foe"));
        var (foe, mine) = (Foe(game), Mine(game));
        game.Emit(new Tapped(foe));
        Play(game, card, mana);
        Assert.Equal((size, card != "Sudden Spinnerets", "2/2"), (PT(game, foe), Tapped(game, foe), PT(game, mine)));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, foe));
        if (keyword is null) Assert.Equal(2, Counters(game, foe, "oil"));
        else Assert.Equal((true, 1), (Has(game, foe, keyword), Counters(game, foe, keyword == "FirstStrike" ? "first strike" : keyword.ToLowerInvariant())));
    }

    [Fact]
    public void Double_Jump_lifts_your_creature_and_makes_it_five_by_five()
    {
        var game = Start(new Do("Foe|Mine"));
        Foe(game);
        Assert.False(For(game, Held(game, "Double Jump // Flying Kick"), "{1}{U}"));
        var mine = Mine(game);
        Count(game, mine, "+1/+1", 1);
        As(game, "Double Jump // Flying Kick", "{1}{U}");
        Assert.Equal(("6/6", true), (PT(game, mine), Has(game, mine, "Flying")));
        Turn(game, P1);
        Assert.Equal(("3/3", true, 1), (PT(game, mine), Has(game, mine, "Flying"), Counters(game, mine, "flying")));
    }

    [Theory]
    [InlineData("{1}{R}", BackFace, 2)]
    [InlineData("{2}{U}{R}", Fused, 5)]
    public void Flying_Kick_hits_for_the_power_it_has_by_then(string mana, int way, int hurt)
    {
        var game = Start(new Do("Mine|Foe"));
        var (mine, foe) = (Mine(game), Foe(game, toughness: 9));
        As(game, "Double Jump // Flying Kick", mana, way);
        Assert.Equal((hurt, 0, way == Fused), (Hurt(game, foe), Hurt(game, mine), Has(game, mine, "Flying")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Settle_the_Score_exiles_a_creature_and_cheers_a_planeswalker(bool walker)
    {
        var game = Start(new Do("Foe|Second"));
        var foe = Foe(game);
        ObjectId[] walkers = walker ? [Put(game, Walker(), P0), Put(game, Walker(name: "Second"), P0)] : [];
        var theirs = Put(game, Walker(), P1);
        Play(game, "Settle the Score", "{2}{B}{B}");
        Assert.Equal((Zone.Exile, walker ? "5 7" : "", 5), (In(game, foe), string.Join(" ", walkers.Select(x => Counters(game, x, "loyalty"))), Counters(game, theirs, "loyalty")));
    }

    [Theory]
    [InlineData("", Zone.Graveyard)]
    [InlineData("Indestructible", Zone.Battlefield)]
    public void Blood_Curdle_destroys_and_makes_one_of_yours_menacing(string has, Zone zone)
    {
        var game = Start(new Do("Foe|Mine"));
        ObjectId[] all = [Foe(game, has: has), Mine(game), Mine(game, "Two"), Foe(game, "Three")];
        Play(game, "Blood Curdle", "{3}{B}");
        Turn(game, P1);
        Assert.Equal((zone, "0100", 1), (In(game, all[0]), Having(game, "Menace", all), Counters(game, all[1], "menace")));
    }

    [Theory]
    [InlineData("Disarm", "Graveyard,Battlefield,Battlefield", 4, 0)]
    [InlineData("Detonate", "Battlefield,Graveyard,Battlefield", 0, 4)]
    public void Megatons_Fate_disarms_or_detonates(string mode, string zones, int treasures, int rads)
    {
        var game = Start(new Do("Rock", says: mode == "Disarm" ? "artifact" : "damage"));
        ObjectId[] all = [Put(game, Rock(), P1), Foe(game, power: 8, toughness: 8), Mine(game, toughness: 9)];
        Play(game, "Megaton's Fate", "{5}{R}");
        Assert.Equal((zones, treasures, 20), (Zones(game, all), On(game, "Treasure"), Life(game, P1)));
        Assert.Equal((rads, rads, rads * 2), (game.P0().CountersOf("rad"), game.P1().CountersOf("rad"), Hurt(game, all[2])));
    }

    [Theory]
    [InlineData("Two", "1 1")]
    [InlineData("One", "2 0")]
    public void Wicked_Slumber_stuns_either_of_the_two_it_taps_each_time(string then, string stunned)
    {
        var game = Start(new Picks("One|Two;One;" + then));
        ObjectId[] all = [Foe(game, "One"), Foe(game, "Two")];
        Play(game, "Wicked Slumber", "{3}{U}");
        Assert.All(all, x => Assert.True(Tapped(game, x)));
        Assert.Equal(stunned, string.Join(" ", all.Select(x => Counters(game, x, "stun"))));
    }

    [Fact]
    public void Protection_Magic_shields_up_to_three_creatures_once()
    {
        var game = Start(new Do("One|Two|Three"));
        ObjectId[] all = [Mine(game, "One"), Mine(game, "Two"), Foe(game, "Three"), Mine(game, "Four")];
        var rock = Put(game, Rock(), P1);
        Play(game, "Protection Magic", "{1}{W}");
        Assert.Equal("1 1 1 0", string.Join(" ", all.Select(x => Counters(game, x, "shield"))));
        Turn(game, P1);
        Hit(game, rock, all[0], 5);
        Assert.Equal((0, 0, Zone.Battlefield), (Hurt(game, all[0]), Counters(game, all[0], "shield"), In(game, all[0])));
        Cast(game, "Day of Judgment", P1);
        Assert.Equal(("Graveyard,Battlefield,Battlefield,Graveyard", 0), (Zones(game, all), Counters(game, all[1], "shield")));
    }

    [Theory]
    [InlineData("{2}{U}", 4)]
    [InlineData("{U}", 0)]
    public void Procrastinate_taps_a_creature_and_stuns_it_twice_x_times(string mana, int stun)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        As(game, "Procrastinate", mana, less: false);
        Assert.Equal((true, stun), (Tapped(game, foe), Counters(game, foe, "stun")));
        Turn(game, P1, Step.Untap);
        Assert.Equal((stun > 0, Math.Max(0, stun - 1)), (Tapped(game, foe), Counters(game, foe, "stun")));
    }

    [Theory]
    [InlineData("{3}{G}{U}", "1 3/3 Blue Green Creature Fractal", 3)]
    [InlineData("{1}{U}{U}", "1 1/1 Blue Green Creature Fractal", 1)]
    [InlineData("{G}{G}", "", 0)]
    public void Fractal_Summoning_makes_a_Fractal_with_x_counters(string mana, string made, int counters)
    {
        var game = Start();
        As(game, "Fractal Summoning", mana, less: false);
        Assert.Equal((made, counters), (Made(game).Replace("Green Blue", "Blue Green"), Tokens(game).Sum(x => Counters(game, x.Id))));
    }

    [Fact]
    public void Black_Suns_Zenith_withers_all_by_x_and_is_shuffled_away()
    {
        var game = Start();
        ObjectId[] all = [Mine(game), Foe(game, power: 5, toughness: 5)];
        var card = As(game, "Black Sun's Zenith", "{2}{B}{B}", less: false);
        Assert.Equal((Zone.Graveyard, "3/3", 2, Zone.Library, 41), (In(game, all[0]), PT(game, all[1]), Counters(game, all[1], "-1/-1"), In(game, card), Library(game)));
    }

    [Fact]
    public void Nuclear_Fallout_takes_twice_x_and_leaves_x_rad_counters()
    {
        var game = Start();
        ObjectId[] all = [Mine(game, power: 4, toughness: 4), Foe(game, power: 6, toughness: 5)];
        As(game, "Nuclear Fallout", "{2}{B}{B}", less: false);
        Assert.Equal((Zone.Graveyard, "2/1", 2, 2), (In(game, all[0]), PT(game, all[1]), game.P0().CountersOf("rad"), game.P1().CountersOf("rad")));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("6/5", PT(game, all[1]));
    }

    // ---- damage dealt to another instead ----

    [Fact]
    public void Mirror_Strike_turns_an_unblocked_attacker_on_its_controller()
    {
        var game = Start(new Do("Blocked|Foe"));
        var (foe, other, blocked, mine, card) = (Foe(game, power: 3), Foe(game, "Other"), Foe(game, "Blocked"), Mine(game), Held(game, "Mirror Strike"));
        Turn(game, P1);
        Attack(game, foe, other, blocked);
        Assert.False(For(game, card, "{3}{W}"));
        Block(game, (mine, blocked));
        As(game, card, "{3}{W}");
        Clash(game);
        Assert.Equal("18:17", Lives(game));
        Hit(game, foe, P0, 1, combat: false);
        Assert.Equal("17:17", Lives(game));
        Turn(game, P0);
        Hit(game, foe, P0, 1);
        Assert.Equal("16:17", Lives(game));
    }

    [Theory]
    [InlineData(false, "20:20")]
    [InlineData(true, "18:20")]
    public void Turn_the_Tables_lets_an_attacker_take_the_combat_damage(bool gone, string lives)
    {
        var game = Start(new Do("Home|Foe"));
        var (foe, other, home, card) = (Foe(game, power: 3, toughness: 9), Foe(game, "Other"), Foe(game, "Home"), Held(game, "Turn the Tables"));
        Turn(game, P1);
        Assert.False(For(game, card, "{3}{W}{W}"));
        Attack(game, foe, other);
        As(game, card, "{3}{W}{W}");
        if (gone) Dies(game, foe);
        Clash(game);
        Assert.Equal((lives, gone ? 0 : 5, 0), (Lives(game), Hurt(game, foe), Hurt(game, home)));
        var life = Life(game);
        Hit(game, other, P0, 1, combat: false);
        Assert.Equal(life - 1, Life(game));
    }

    [Theory]
    [InlineData(false, "0 3 3", 3)]
    [InlineData(true, "3 3 3", 0)]
    public void Kor_Chant_moves_the_damage_of_one_source_to_another_creature(bool gone, string through, int taken)
    {
        var game = Start(new Picks("Mine;Other;Foe"));
        var (mine, other, foe, rock) = (Mine(game, toughness: 30), Foe(game, "Other", toughness: 30), Foe(game), Put(game, Rock(), P1));
        Play(game, "Kor Chant", "{2}{W}");
        if (gone) Dies(game, other);
        Assert.Equal((through, taken), ($"{Through(game, foe, mine)} {Through(game, rock, mine)} {Through(game, foe, P0)}", Hurt(game, other)));
        Turn(game, P1);
        Assert.Equal("3", Through(game, foe, mine));
    }

    [Theory]
    [InlineData("Lava Spike", "{R}", 17)]
    [InlineData("Pyroclasm", "{1}{R}", 14)]
    public void Reverberation_turns_a_sorcery_on_its_controller(string spell, string mana, int life)
    {
        var game = Start(second: new Do("P0"));
        ObjectId[] all = [Mine(game), Mine(game, "Two"), Foe(game)];
        Turn(game, P1);
        var bolt = As(game, Held(game, "Lightning Bolt", P1), "{R}", by: P1, settle: false);
        Assert.False(For(game, Held(game, "Reverberation"), "{2}{U}{U}"));
        Settle(game);
        Assert.Equal(17, Life(game));
        As(game, Held(game, spell, P1), mana, by: P1, settle: false);
        As(game, "Reverberation", "{2}{U}{U}");
        Assert.Equal(($"17:{life}", "0 0 0"), (Lives(game), string.Join(" ", all.Select(x => Hurt(game, x)))));
    }

    [Fact]
    public void Wrap_in_Vigor_regenerates_each_creature_of_yours_once()
    {
        var game = Start();
        ObjectId[] all = [Mine(game, toughness: 5), Mine(game, "Two"), Foe(game)];
        Hit(game, all[2], all[0], 2);
        Play(game, "Wrap in Vigor", "{1}{G}");
        var late = Mine(game, "Late");
        Cast(game, "Day of Judgment");
        Assert.Equal(("Battlefield,Battlefield,Graveyard,Graveyard", true, 0), (Zones(game, [.. all, late]), Tapped(game, all[0]), Hurt(game, all[0])));
        Cast(game, "Day of Judgment");
        Assert.Equal("Graveyard,Graveyard", Zones(game, all[..2]));
    }

    [Fact]
    public void Hapatras_Mark_hides_your_creature_and_heals_its_wounds()
    {
        var game = Start(new Do("Foe|Mine"));
        Foe(game);
        Assert.False(For(game, Held(game, "Hapatra's Mark"), "{G}"));
        var mine = Mine(game, power: 4, toughness: 4);
        Count(game, mine, "-1/-1", 2);
        Count(game, mine, "charge", 1);
        As(game, "Hapatra's Mark", "{G}");
        Assert.Equal(("4/4", 0, 1, true), (PT(game, mine), Counters(game, mine, "-1/-1"), Counters(game, mine, "charge"), Has(game, mine, "Hexproof")));
        Turn(game, P1);
        Assert.Equal(("4/4", false), (PT(game, mine), Has(game, mine, "Hexproof")));
    }

    // ---- hands, libraries and graveyards ----

    [Fact]
    public void Stinging_Vitriol_burns_and_takes_a_nonland_card()
    {
        var game = Start(new Do("Plains|Gem"), new Do("Rock"));
        foreach (var x in new[] { Named("Plains"), Rock(), Rock("Gem") }) Held(game, x, P1);
        Held(game, Rock("Gem"));
        Play(game, "Stinging Vitriol", "{B}{R}");
        Assert.Equal(("20:18", "Plains,Rock", "Gem", "Gem"), (Lives(game), HandNames(game, P1), Grave(game, P1), HandNames(game)));
    }

    [Theory]
    [InlineData(40, 7)]
    [InlineData(3, 6)]
    public void Mind_Funeral_buries_a_library_up_to_its_fourth_land(int lands, int buried)
    {
        var game = Start();
        foreach (var id in game.P1().Library.Skip(lands).ToList()) game.MoveToZone(id, Zone.Exile);
        foreach (var x in new[] { Rock("C"), Rock("B"), Named("Plains"), Rock("A") }) Top(game, x, P1);
        if (lands == 3)
            foreach (var id in game.P1().Library.TakeLast(1).ToList()) game.MoveToZone(id, Zone.Exile);
        var before = Library(game, P1);
        Play(game, "Mind Funeral", "{1}{U}{B}");
        Assert.Equal((buried, before - buried, 40), (game.P1().Graveyard.Count, Library(game, P1), Library(game)));
        Assert.StartsWith("A,B,C,Plains,Plains,Plains", Grave(game, P1));
    }

    [Fact]
    public void Venture_Forth_puts_a_land_down_and_comes_back_three_upkeeps_later()
    {
        var game = Start();
        ObjectId[] rocks = [Top(game, Rock("B")), Top(game, Rock("A"))];
        var card = Play(game, "Venture Forth", "{3}{G}");
        Assert.Equal(("Forest", false, Zone.Exile, 3), (Board(game), game.State.Battlefield.Single().Tapped, In(game, card), Counters(game, card, "time")));
        Assert.Equal(("A,B", 41), (Names(game, game.P0().Library.TakeLast(2)), Library(game)));
        for (var left = 2; left > 0; left--)
        {
            Turn(game, P1, Step.Upkeep);
            Turn(game, P0, Step.Upkeep);
            Assert.Equal((left, 1), (Counters(game, card, "time"), On(game, "Forest")));
        }
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((3, 2, Zone.Exile), (Counters(game, card, "time"), On(game, "Forest"), In(game, card)));
    }

    [Fact]
    public void Venture_Forth_can_be_suspended()
    {
        var game = Start();
        var card = As(game, "Venture Forth", "{1}{G}", Suspend);
        Assert.Equal((Zone.Exile, 3, 0), (In(game, card), Counters(game, card, "time"), On(game, "Forest")));
        for (var i = 0; i < 3; i++) Turn(game, P0, Step.Upkeep);
        Assert.Equal((1, 3), (On(game, "Forest"), Counters(game, card, "time")));
    }

    [Theory]
    [InlineData(5, 3)]
    [InlineData(1, 0)]
    public void Planar_Engineering_trades_two_lands_for_four_basics(int lands, int left)
    {
        var game = Start();
        Lands(game, lands, "Watery Grave");
        Top(game, "Blood Crypt");
        Top(game, Rock());
        var before = game.P0().Library;
        Play(game, "Planar Engineering", "{3}{G}");
        Assert.Equal((left, 4, 4), (On(game, "Watery Grave"), On(game, "Forest"), game.State.Battlefield.Count(x => x.Card.Name == "Forest" && x.Tapped)));
        Assert.Equal((38, true), (Library(game), Shuffled(game, before)));
    }

    [Fact]
    public void Consecrate_exiles_a_card_from_a_graveyard_and_draws()
    {
        var game = Start(new Do("Gem"));
        var gem = Dead(game, Rock("Gem"), P1);
        var mine = Dead(game, Rock());
        As(game, "Consecrate // Consume", "{1}{B}");
        Assert.Equal((Zone.Exile, Zone.Graveyard, "Forest"), (In(game, gem), In(game, mine), HandNames(game)));
    }

    [Fact]
    public void Consume_takes_the_strongest_creature_and_gains_its_power()
    {
        var game = Start(new Do("P1"));
        ObjectId[] all = [Mine(game, power: 9), Foe(game, power: 3), Foe(game, "Grown", 2, 2), Foe(game, "Weak", 1, 5)];
        Count(game, all[2], "+1/+1", 2);
        As(game, "Consecrate // Consume", "{2}{W}{B}", BackFace);
        Assert.Equal(("Battlefield,Battlefield,Graveyard,Battlefield", "24:20"), (Zones(game, all), Lives(game)));
    }

    [Theory]
    [InlineData("Rock", "Rock")]
    [InlineData("Aura", "Aura")]
    public void Hide_puts_an_artifact_or_enchantment_under_its_owners_library(string wants, string name)
    {
        var game = Start(new Do("Foe|" + wants));
        Foe(game);
        Assert.False(For(game, Held(game, "Hide // Seek"), "{R}{W}"));
        var it = Put(game, Thing(name, "{1}", name == "Rock" ? "Artifact" : "Enchantment"), P1);
        game.Emit(new ControlChanged(it, P0));
        As(game, "Hide // Seek", "{R}{W}");
        Assert.Equal((it, 41), (game.P1().Library[^1], Library(game, P1)));
    }

    [Fact]
    public void Seek_exiles_a_card_of_their_library_and_gains_its_mana_value()
    {
        var game = Start(new Do("Gem"));
        Top(game, Rock("Gem", "{6}"));
        var gem = Put(game, Rock("Gem", "{4}{R}"), P1, Zone.Library);
        var before = game.P1().Library;
        As(game, "Hide // Seek", "{W}{B}", BackFace);
        Assert.Equal((Zone.Exile, "25:20", 40, true), (In(game, gem), Lives(game), Library(game, P1), Shuffled(game, before, P1)));
    }

    [Theory]
    [InlineData("Nightmare Incursion", "{5}{B}", 3, 3)]
    [InlineData("Nightmare Incursion", "{5}{B}", 0, 0)]
    [InlineData("Denying Wind", "{7}{U}{U}", 0, 7)]
    public void Cards_are_exiled_from_a_library(string card, string mana, int swamps, int exiled)
    {
        var game = Start(new Do("P1"));
        Lands(game, swamps, "Swamp");
        Lands(game, 2, "Forest");
        Lands(game, 5, "Swamp", P1);
        var before = game.P1().Library;
        Play(game, card, mana);
        Assert.Equal((exiled, 40 - exiled, 40), (game.P1().Exile.Count, Library(game, P1), Library(game)));
        Assert.True(Shuffled(game, before, P1));
    }

    [Fact]
    public void Denying_Wind_takes_just_the_cards_you_want()
    {
        var game = Start(new Do("P1|Gem"));
        foreach (var x in new[] { "Gem", "Gem" }) Put(game, Rock(x), P1, Zone.Library);
        Play(game, "Denying Wind", "{7}{U}{U}");
        Assert.Equal("Gem,Gem", Exiled(game, P1));
    }

    // ---- what a player must sacrifice ----

    [Fact]
    public void Tergrids_Shadow_takes_two_creatures_of_each_player()
    {
        var game = Start(new Do("A|B"), new Do("B|C"));
        foreach (var x in new[] { "A", "B", "C" })
        {
            Mine(game, x);
            Foe(game, x);
        }
        Play(game, "Tergrid's Shadow", "{3}{B}{B}");
        Assert.Equal(("C", "A"), (Board(game), Board(game, P1)));
    }

    [Theory]
    [InlineData("{3}{B}{B}", -1, 14, 1)]
    [InlineData("{B}", 0, 12, 0)]
    public void Blasphemous_Edict_takes_thirteen_creatures_of_each_player(string mana, int way, int mine, int left)
    {
        var game = Start();
        Many(game, mine, Body("Mine"));
        var card = Held(game, "Blasphemous Edict");
        Assert.Equal(mine > 12, For(game, card, "{B}", 0));
        Foe(game);
        Assert.True(For(game, card, "{B}", 0));
        As(game, card, mana, way);
        Assert.Equal((left, 0), (On(game, "Mine"), On(game, "Foe", P1)));
    }

    [Theory]
    [InlineData(9, "{B}")]
    [InlineData(5, "{4}{B}")]
    public void Dead_Drop_is_paid_with_the_graveyard_and_takes_two_creatures(int dead, string mana)
    {
        var game = Start(new Do("P1"), new Do("A|C"));
        foreach (var x in new[] { "A", "B", "C" }) Foe(game, x);
        Mine(game);
        Many(game, dead, Rock(), zone: Zone.Graveyard);
        As(game, "Dead Drop", mana);
        Assert.Equal(("Mine", "B", dead, "Dead Drop"), (Board(game), Board(game, P1), game.P0().Exile.Count, Grave(game)));
    }

    [Theory]
    [InlineData(2, 1, 1, 0)]
    [InlineData(9, 0, 0, 0)]
    [InlineData(1, 2, 2, 1)]
    public void Devastating_Dreams_throws_x_cards_away_for_lands_and_damage(int x, int hand, int mine, int theirs)
    {
        var game = Start(new Do(number: x));
        Lands(game, 3);
        Lands(game, 2, "Plains", P1);
        ObjectId[] all = [Mine(game), Foe(game, toughness: 3)];
        Many(game, 3, Rock(), zone: Zone.Hand);
        Play(game, "Devastating Dreams", "{R}{R}");
        var thrown = Math.Min(x, 3);
        Assert.Equal((hand, mine, theirs, thrown), (Hand(game), On(game, "Forest"), On(game, "Plains", P1), game.P0().Graveyard.Count(y => game.State.Object(y).Card.Name == "Rock")));
        Assert.Equal((thrown < 2, thrown < 3), (In(game, all[0]) == Zone.Battlefield, In(game, all[1]) == Zone.Battlefield));
        if (thrown < 3) Assert.Equal(thrown, Hurt(game, all[1]));
    }

    [Theory]
    [InlineData(2, false, 1)]
    [InlineData(0, false, 0)]
    [InlineData(1, true, 1)]
    public void Visions_of_Ruin_turns_an_artifact_of_theirs_into_a_Treasure(int theirs, bool back, int treasures)
    {
        var game = Start();
        Many(game, theirs, Rock(), P1);
        Put(game, Rock(), P0);
        var card = back ? As(game, Dead(game, "Visions of Ruin"), "{8}{R}{R}", Flashback) : Play(game, "Visions of Ruin", "{3}{R}");
        Assert.Equal((theirs - treasures, treasures, 1, back ? Zone.Exile : Zone.Graveyard), (On(game, "Rock", P1), On(game, "Treasure"), On(game, "Rock"), In(game, card)));
    }

    [Fact]
    public void Renounce_the_Guilds_takes_a_multicolored_permanent_of_each_player()
    {
        var game = Start(second: new Do("Mono|Gold"));
        foreach (var (name, cost, who) in new[] { ("Banner", "{W}{B}", P0), ("Mono", "{W}", P0), ("Mono", "{1}{U}", P1), ("Gold", "{U}{B}", P1), ("Other", "{R}{G}", P1) })
            Put(game, name == "Banner" ? Thing(name, cost, "Enchantment") : Body(name, cost: cost), who);
        Play(game, "Renounce the Guilds", "{1}{W}");
        Assert.Equal(("Mono", "Mono,Other"), (Board(game), Board(game, P1)));
    }

    [Theory]
    [InlineData("{2}{G}", "Big")]
    [InlineData("{3}{G}", "Big,Small")]
    public void Exile_into_Darkness_takes_a_creature_of_mana_value_three_or_less(string cost, string left)
    {
        var game = Start(new Do("P1"), new Do("Big|Small"));
        Foe(game, "Big", cost: "{4}");
        Foe(game, "Small", cost: cost);
        Play(game, "Exile into Darkness", "{4}{B}");
        Assert.Equal(left, Board(game, P1));
    }

    [Theory]
    [InlineData(2, 1, true, Zone.Hand)]
    [InlineData(2, 2, true, Zone.Graveyard)]
    [InlineData(2, 1, false, Zone.Graveyard)]
    public void Exile_into_Darkness_returns_to_the_fuller_hand(int mine, int theirs, bool yes, Zone zone)
    {
        var game = Start(new Do(yes: yes));
        var card = Dead(game, "Exile into Darkness");
        Many(game, mine, Rock(), zone: Zone.Hand);
        Many(game, theirs, Rock(), P1, Zone.Hand);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(Zone.Graveyard, In(game, card));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(zone, In(game, card));
    }

    [Theory]
    [InlineData("Clip Wings", "{1}{G}", "Big,Bird,Shy", "20:20")]
    [InlineData("Run Afoul", "{G}", "Big,Bird,Shy", "20:20")]
    [InlineData("Self-Inflicted Wound", "{1}{B}", "Big,Shy,Two", "20:18")]
    [InlineData("Syphon Flesh", "{4}{B}", "Bird,Shy,Two", "20:20")]
    [InlineData("Flare of Malice", "{2}{B}{B}", "Big,Bird,Shy,Two", "20:20")]
    [InlineData("Break Under Pressure", "{2}{B}", "Big,Bird,Shy,Two", "22:20")]
    [InlineData("Crackling Doom", "{R}{W}{B}", "Bird,Shy,Two,Walker", "20:18")]
    public void The_opponent_sacrifices_a_creature_of_their_choice(string card, string mana, string left, string lives)
    {
        var game = Start(new Do("P1|Bird"), new Do(card == "Self-Inflicted Wound" ? "Big|Bird" : "Big|Two"));
        Foe(game, "Big", 4, 4, cost: "{3}{U}");
        Foe(game, "Bird", cost: "{W}", has: "Flying");
        Foe(game, "Two", 3, 3, cost: "{U}", has: "Flying");
        Foe(game, "Shy", 1, 1, cost: "{U}", has: "Hexproof");
        Put(game, Walker("{4}{U}"), P1);
        Mine(game, "Mine", 9, 9, cost: "{8}{G}", has: "Flying");
        Play(game, card, mana);
        Assert.Equal((left.Contains("Walker") || card is "Flare of Malice" or "Break Under Pressure" ? left : left + ",Walker", lives), (Board(game, P1), Lives(game)));
        Assert.Equal(card == "Syphon Flesh" ? "Mine,Zombie" : "Mine", Board(game).Replace(" Token", ""));
        Assert.Equal(card == "Syphon Flesh" ? "1 2/2 Black Creature Zombie" : "", Made(game));
    }

    [Theory]
    [InlineData("Clip Wings", "{1}{G}")]
    [InlineData("Run Afoul", "{G}")]
    [InlineData("Self-Inflicted Wound", "{1}{B}")]
    [InlineData("Renounce the Guilds", "{1}{W}")]
    public void Without_such_a_creature_nothing_is_sacrificed(string card, string mana)
    {
        var game = Start(new Do("P1"));
        Foe(game, cost: "{U}");
        Play(game, card, mana);
        Assert.Equal(("Foe", "20:20"), (Board(game, P1), Lives(game)));
    }

    [Fact]
    public void Syphon_Flesh_makes_no_Zombie_for_nothing()
    {
        var game = Start();
        Mine(game);
        Play(game, "Syphon Flesh", "{4}{B}");
        Assert.Equal("Mine", Board(game));
    }

    [Theory]
    [InlineData("{2}{B}", false, true)]
    [InlineData("{2}{B}", true, false)]
    [InlineData("{2}{G}", false, false)]
    public void Flare_of_Malice_can_be_paid_with_a_black_creature(string cost, bool token, bool free)
    {
        var game = Start(new Do("Mine"));
        var mine = Put(game, Body("Mine", cost: cost) with { IsToken = token }, P0);
        var (foe, low, card) = (Foe(game, cost: "{5}"), Foe(game, "Low"), Held(game, "Flare of Malice"));
        Assert.Equal(free, For(game, card, "", 0));
        if (!free) return;
        As(game, card, "", 0);
        Assert.Equal("Graveyard,Graveyard,Battlefield", Zones(game, mine, foe, low));
    }

    [Theory]
    [InlineData("attacking", "A,Home")]
    [InlineData("blocking", "A,Home")]
    public void Celestial_Flare_takes_an_attacker_or_blocker(string how, string left)
    {
        var game = Start(new Do("P1"), new Do("Home|B"));
        ObjectId[] all = [Foe(game, "A"), Foe(game, "B"), Foe(game, "Home"), Mine(game, toughness: 9), Mine(game, "Two", toughness: 9)];
        if (how == "attacking")
        {
            Turn(game, P1);
            Attack(game, all[0], all[1]);
        }
        else
        {
            Attack(game, all[3], all[4]);
            Block(game, (all[0], all[3]), (all[1], all[4]));
        }
        Play(game, "Celestial Flare", "{W}{W}");
        Assert.Equal(left, Board(game, P1));
        Clash(game);
        Assert.Equal(how == "attacking" ? "18:20" : "20:20", Lives(game));
    }

    [Fact]
    public void Celestial_Flare_takes_nothing_outside_of_combat()
    {
        var game = Start(new Do("P1"));
        Foe(game);
        Play(game, "Celestial Flare", "{W}{W}");
        Assert.Equal("Foe", Board(game, P1));
    }

    [Theory]
    [InlineData(true, 1, "Mine")]
    [InlineData(false, 0, "")]
    public void Consumed_by_Greed_takes_the_strongest_and_with_a_gift_returns_a_creature(bool gift, int drawn, string hand)
    {
        var game = Start(new Do("P1|Mine", yes: gift), new Do("Low|Big"));
        Foe(game, "Big", 1, 1, cost: "{1}");
        Count(game, Foe(game, "Grown", 2, 2), "+1/+1", 3);
        Foe(game, "Low", 4, 4, cost: "{7}");
        Dead(game, Body("Mine"));
        Play(game, "Consumed by Greed", "{1}{B}{B}");
        Assert.Equal(("Big,Low", drawn, hand), (Board(game, P1), Hand(game, P1), HandNames(game)));
    }

    [Theory]
    [InlineData("plain", "Foe,Gem,Hill")]
    [InlineData("none", "Foe")]
    [InlineData("artifact land only", "Foe")]
    [InlineData("artifact land and a land", "Foe")]
    public void Structural_Collapse_takes_an_artifact_and_a_land(string what, string left)
    {
        var game = Start(new Do("P1"), new Do("Vault|Rock|Plains"));
        Foe(game);
        Put(game, Rock("Mine"), P0);
        if (what == "plain")
            foreach (var x in new[] { Rock(), Rock("Gem"), Named("Plains"), Of("Mountain", "Hill", "", "Land") }) Put(game, x, P1);
        if (what.StartsWith("artifact")) Put(game, Thing("Vault", "", "Artifact", "Land"), P1);
        if (what.EndsWith("a land")) Put(game, "Plains", P1);
        Play(game, "Structural Collapse", "{5}{R}");
        Assert.Equal((left, "Mine", "20:18"), (Board(game, P1), Board(game), Lives(game)));
    }
}
