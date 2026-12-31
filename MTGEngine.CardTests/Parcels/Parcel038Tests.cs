using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 038: tokens with abilities of their own, damage divided, counted or dealt by creatures, sweeps, and what ends with the turn.</summary>
public sealed class Parcel038Tests : CardPlay
{
    /// <summary>Answers each choice of targets with a list of its own ("A;B|C"), the last one from then on, and shares out what is divided.</summary>
    sealed class Picks(string wants, int? number = null, string says = null, params int[] shares) : IDecisionMaker
    {
        readonly Queue<string> _wants = new(wants.Split(';'));
        readonly Queue<int> _shares = new(shares);

        public Do Rest { get; } = new(wants.Split(';')[^1], number: number, says: says, few: true);

        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets when _wants.Count > 0 => new Do(_wants.Dequeue(), few: true).Decide(state, decision),
            ChooseNumber divided when divided.Prompt.StartsWith("Divide") && _shares.Count > 0 => new(Number: _shares.Dequeue()),
            _ => Rest.Decide(state, decision),
        };
    }

    static Game Start(Picks picks, Do second = null)
    {
        second ??= new Do();
        var game = Start((IDecisionMaker)picks, second);
        _agents.AddOrUpdate(game, [picks.Rest, second]);
        return game;
    }

    /// <summary>A creature that lives through damage.</summary>
    static CardDefinition Body(string name, int power = 2, string keywords = "", string type = "Bear", string cost = "{1}{G}", int toughness = 9) =>
        Creature(name, power, toughness, type, cost) with { Keywords = [.. keywords.Split(' ', StringSplitOptions.RemoveEmptyEntries)] };

    static ObjectId Mine(Game game, string name = "Mine", int power = 2, string keywords = "", string type = "Bear", string cost = "{1}{G}", int toughness = 9) =>
        Put(game, Body(name, power, keywords, type, cost, toughness), P0);

    static ObjectId Foe(Game game, string name = "Foe", int power = 2, string keywords = "", string type = "Bear", string cost = "{1}{G}", int toughness = 9) =>
        Put(game, Body(name, power, keywords, type, cost, toughness), P1);

    static ObjectId Rock(Game game, PlayerId of, string name = "Rock", string cost = "{2}", string type = "Artifact") => Put(game, Thing(name, cost, type), of);

    static void PutMany(Game game, int count, CardDefinition card, PlayerId of, Zone zone = Zone.Battlefield)
    {
        for (var i = 0; i < count; i++) Put(game, card, of, zone);
    }

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    /// <summary>The damage on each, or where it is if not on the battlefield.</summary>
    static string Hurt(Game game, params ObjectId[] ids) => string.Join(",", ids.Select(x => In(game, x) == Zone.Battlefield ? Damage(game, x).ToString() : In(game, x).ToString()));

    static string Lives(Game game) => $"{Life(game)}:{Life(game, P1)}";

    static List<CastSpell> Ways(Game game, ObjectId card, string mana)
    {
        Pool(game, mana);
        game.Emit(new PriorityGiven(P0));
        return game.LegalActions(P0).OfType<CastSpell>().Where(x => x.Card == card).ToList();
    }

    /// <summary>Casts with exactly this mana, all of which must be spent: for costs with {X}, the most it can be.</summary>
    static ObjectId PlayX(Game game, string name, string mana, bool settle = true, Predicate<CastSpell> way = null)
    {
        var card = Put(game, name, P0, Zone.Hand);
        game.Take(Ways(game, card, mana).First(x => way is null ? x.Alternative == -1 : way(x)), P0);
        Assert.Equal(0, game.P0().Pool.Total);
        if (settle)
            Settle(game);
        return card;
    }

    /// <summary>Casts a card from the graveyard for exactly this mana, not for less; it is exiled then.</summary>
    static void Again(Game game, ObjectId card, string mana)
    {
        Assert.Equal(Zone.Graveyard, In(game, card));
        foreach (var less in TooLittle(mana))
            Assert.Empty(Ways(game, card, less));
        game.Take(Ways(game, card, mana).Single(), P0);
        Assert.Equal(0, game.P0().Pool.Total);
        Settle(game);
        Assert.Equal(Zone.Exile, In(game, card));
    }

    static string Blocks(Game game, ObjectId[] attackers, params (ObjectId Blocker, ObjectId Attacker)[] blocks)
    {
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers })
            Combat(game, step, attackers, blocks);
        return string.Join(",", blocks.Where(x => game.State.Object(x.Blocker).Blocks(x.Attacker)).Select(x => game.State.Object(x.Blocker).Card.Name));
    }

    static bool Attacks(Game game, ObjectId attacker)
    {
        Combat(game, Step.BeginCombat, [attacker]);
        Combat(game, Step.DeclareAttackers, [attacker]);
        return game.State.Object(attacker).Attacking;
    }

    /// <summary>The next turn, of this player, up to the main phase: their permanents untap and can attack.</summary>
    static void Turn(Game game, PlayerId player)
    {
        game.Emit(new CombatEnded());
        Next(game, player, Step.Untap);
        Combat(game, Step.Untap, []);
        game.Emit(new SummoningSicknessCleared(player));
        Begin(game, Step.Main1, player);
    }

    static PlayerId Whose(Game game, ObjectId id) => game.State.Object(id).Controller;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Heat_Shimmer_makes_a_hasty_copy_for_the_turn_and_a_copy_of_it_goes_too(bool again)
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe", 3, 3), P1);
        Play(game, "Heat Shimmer", "{2}{R}");
        var token = Tokens(game).Single().Id;
        Assert.Equal(("Foe", "3/3 Green Creature Bear", true, false), (game.State.Object(token).Card.Name, Looks(game, token), Has(game, token, "Haste"), Has(game, foe, "Haste")));
        if (again) Cast(game, "Cackling Counterpart");
        Assert.Equal(again ? 2 : 1, Tokens(game).Count(x => Has(game, x.Id, "Haste")));
        Begin(game, Step.End);
        Assert.Equal((0, Zone.Battlefield), (Tokens(game).Count, In(game, foe)));
    }

    [Theory]
    [InlineData("{2}{G}", 1)]
    [InlineData("{3}{G}", 0)]
    public void Here_Comes_a_New_Hero_draws_x_and_copies_up_to_x(string cost, int copies)
    {
        var game = Start(new Do("P1|Foe"));
        Put(game, Creature("Foe", 3, 4, cost: cost), P1);
        PlayX(game, "Here Comes a New Hero!", "{5}{U}");
        Assert.Equal((0, 3, copies), (Hand(game), Hand(game, P1), On(game, "Foe")));
        Assert.All(Tokens(game), x => Assert.Equal("3/4 Green Creature Bear", Looks(game, x.Id)));
    }

    [Fact]
    public void Call_the_Scions_makes_two_that_can_be_sacrificed_for_mana()
    {
        var game = Start();
        var call = Play(game, "Call the Scions", "{2}{G}");
        Assert.Empty(Now(game, call).Colors);
        Assert.Equal(["1/1 Colorless Creature Eldrazi Scion", "1/1 Colorless Creature Eldrazi Scion"], Tokens(game).Select(x => Looks(game, x.Id)));
        var three = Put(game, Thing("Three", "{3}", "Artifact"), P0, Zone.Hand);
        var two = Put(game, Thing("Two", "{2}", "Artifact"), P0, Zone.Hand);
        Assert.Equal((0, 1), (Ways(game, three, "").Count, Ways(game, two, "").Count));
        game.Take(Ways(game, two, "").Single(), P0);
        Settle(game);
        Assert.Equal((Zone.Battlefield, 0), (In(game, two), Tokens(game).Count));
    }

    [Theory]
    [InlineData("Dead", false, "Hand", 1)]
    [InlineData("", false, "Graveyard", 1)]
    [InlineData("Dead", true, "Exile", 0)]
    public void Mourners_Surprise_returns_up_to_one_and_makes_a_Mercenary(string wants, bool gone, string zone, int tokens)
    {
        var game = Start(new Picks(wants + ";Mine"));
        var dead = Put(game, Creature("Dead"), P0, Zone.Graveyard);
        var spell = Play(game, "Mourner's Surprise", "{1}{B}", settle: false);
        if (gone) game.MoveToZone(dead, Zone.Exile);
        Settle(game);
        Assert.Equal((zone, tokens), (In(game, dead).ToString(), Tokens(game).Count));
        if (tokens == 0) return;
        var (mine, foe) = (Mine(game), Foe(game));
        var token = Tokens(game).Single().Id;
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal("1/1 Red Creature Mercenary", Looks(game, token));
        OnlyAsASorcery(game, token, "{T}");
        Pay(game, token, "{T}");
        Assert.Equal(("3/9", "2/9"), (PT(game, mine), PT(game, foe)));
        Turn(game, P1);
        Assert.Equal("2/9", PT(game, mine));
    }

    [Fact]
    public void Into_the_Fae_Court_draws_three_and_its_Faerie_blocks_only_fliers()
    {
        var game = Start();
        Play(game, "Into the Fae Court", "{3}{U}{U}");
        var faerie = Tokens(game).Single().Id;
        Assert.Equal((3, "1/1 Blue Creature Faerie", true), (Hand(game), Looks(game, faerie), Has(game, faerie, "Flying")));
        var walker = Foe(game, "Walker");
        var flier = Foe(game, "Flier", keywords: "Flying");
        var other = Mine(game, "Other");
        Turn(game, P1);
        Assert.Equal("Other", Blocks(game, [walker, flier], (faerie, walker), (other, walker)));
        Turn(game, P0);
        Turn(game, P1);
        Assert.Equal("Faerie", Blocks(game, [walker, flier], (faerie, flier)));
    }

    [Theory]
    [InlineData("Foe", "Hand")]
    [InlineData("", "Battlefield")]
    public void Lost_in_the_Spirit_World_bounces_up_to_one_and_makes_a_Spirit_that_meets_only_Spirits(string wants, string zone)
    {
        var game = Start(new Do(wants, few: true));
        var foe = Foe(game);
        Play(game, "Lost in the Spirit World", "{2}{U}");
        var token = Tokens(game).Single().Id;
        Assert.Equal((zone, "1/1 Colorless Creature Spirit"), (In(game, foe).ToString(), Looks(game, token)));
        var ghost = Foe(game, "Ghost", type: "Spirit");
        var bear = Foe(game, "Bear");
        Assert.Equal("Ghost", Blocks(game, [token], (bear, token), (ghost, token)));
        Turn(game, P1);
        Assert.Equal("", Blocks(game, [bear], (token, bear)));
        Turn(game, P0);
        Turn(game, P1);
        Assert.Equal("Spirit", Blocks(game, [ghost], (token, ghost)));
    }

    [Fact]
    public void Seize_the_Storm_counts_instants_sorceries_and_flashback_in_exile()
    {
        var game = Start();
        var seize = Play(game, "Seize the Storm", "{4}{R}");
        var token = Tokens(game).Single().Id;
        Assert.Equal(("1/1 Red Creature Elemental", true), (Looks(game, token), Has(game, token, "Trample")));
        Put(game, "Lightning Bolt", P0, Zone.Graveyard);
        Put(game, Bear, P0, Zone.Graveyard);
        Put(game, "Lightning Bolt", P1, Zone.Graveyard);
        Put(game, "Lightning Bolt", P0, Zone.Exile);
        Put(game, "Think Twice", P1, Zone.Exile);
        Assert.Equal("2/2", PT(game, token));
        Put(game, "Think Twice", P0, Zone.Exile);
        Assert.Equal("3/3", PT(game, token));
        Again(game, seize, "{6}{R}");
        Assert.Equal(["3/3", "3/3"], Tokens(game).Select(x => PT(game, x.Id)));
    }

    [Fact]
    public void Wolfs_Quarry_makes_three_Boars_that_leave_Food()
    {
        var game = Start();
        Play(game, "Wolf's Quarry", "{4}{G}{G}");
        Assert.Equal(Enumerable.Repeat("1/1 Green Creature Boar", 3), Tokens(game).Select(x => Looks(game, x.Id)));
        Dies(game, Tokens(game)[0].Id);
        Assert.Equal((2, 1), (On(game, "Boar"), On(game, "Food")));
        var food = Tokens(game).Single(x => x.Card.Name == "Food").Id;
        Pay(game, food, "{2}{T}");
        Assert.Equal((23, 0), (Life(game), On(game, "Food")));
    }

    [Fact]
    public void Circle_of_Power_draws_and_its_Wizard_pings_with_lifelink_this_turn()
    {
        var game = Start();
        var wizard = Mine(game, "Wizard", type: "Wizard");
        var bear = Mine(game);
        Play(game, "Circle of Power", "{3}{B}");
        var token = Tokens(game).Single().Id;
        Assert.Equal((2, "18:20", "1/1 Black Creature Wizard"), (Hand(game), Lives(game), Looks(game, token)));
        Assert.Equal(("3/9", true, "2/9", false), (PT(game, wizard), Has(game, wizard, "Lifelink"), PT(game, bear), Has(game, bear, "Lifelink")));
        Cast(game, "Sol Ring");
        Assert.Equal("19:19", Lives(game));
        Cast(game, Creature("Late", type: "Wizard"));
        Assert.Equal(("19:19", "2/2"), (Lives(game), PT(game, game.Find("Late", Zone.Battlefield).Id)));
        Turn(game, P1);
        Cast(game, "Lightning Bolt", P1);
        var life = Life(game);
        Assert.Equal(("0/1", false), (PT(game, token), Has(game, token, "Lifelink")));
        Cast(game, "Opt");
        Assert.Equal((life, 18), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Wake_the_Dragon_takes_an_artifact_with_combat_damage()
    {
        var game = Start(new Do("Best"));
        var (best, rock) = (Rock(game, P1, "Best"), Rock(game, P1));
        var wake = Play(game, "Wake the Dragon", "{4}{B}{R}");
        var dragon = Tokens(game).Single().Id;
        Assert.Equal(("6/6 Black Red Creature Dragon", true, true), (Looks(game, dragon), Has(game, dragon, "Flying"), Has(game, dragon, "Menace")));
        Hit(game, dragon, P1, 1, combat: false);
        Assert.Equal(P1, Whose(game, best));
        game.Emit(new SummoningSicknessCleared(P0));
        Fight(game, [dragon]);
        Assert.Equal((13, P0, P1), (Life(game, P1), Whose(game, best), Whose(game, rock)));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal(P0, Whose(game, best));
        Again(game, wake, "{6}{B}{R}");
        Assert.Equal(2, Tokens(game).Count);
    }

    [Fact]
    public void Lluwen_prepares_a_Pest_and_another_for_a_creature_card()
    {
        var game = Start(new Do("Dead"));
        var lluwen = Play(game, "Lluwen, Exchange Student // Pest Friend", "{2}{B}{G}");
        Assert.Equal("3/4", PT(game, lluwen));
        Assert.Empty(Ways(game, lluwen, "{1}"));
        foreach (var mana in new[] { "{B}", "{G}" })
        {
            game.Take(Ways(game, lluwen, mana).Single(x => x.Alternative == Game.PreparedCopyCast), P0);
            Settle(game);
            Assert.Empty(Ways(game, lluwen, mana));
            if (mana == "{G}") break;
            Put(game, "Sol Ring", P0, Zone.Graveyard);
            Assert.False(Offered(game, lluwen));
            var dead = Put(game, Creature("Dead"), P0, Zone.Graveyard);
            OnlyAsASorcery(game, lluwen, "");
            Pay(game, lluwen);
            Assert.Equal(Zone.Exile, In(game, dead));
        }
        Assert.Equal(["1/1 Black Green Creature Pest", "1/1 Black Green Creature Pest"], Tokens(game).Select(x => Looks(game, x.Id)));
        game.Emit(new SummoningSicknessCleared(P0));
        Fight(game, [Tokens(game)[0].Id]);
        Assert.Equal("21:19", Lives(game));
    }

    [Fact]
    public void Call_the_Mountain_Chocobo_finds_any_Mountain_and_its_Bird_grows_with_lands()
    {
        var game = Start(new Do("Stomping Ground"));
        var dual = Put(game, "Stomping Ground", P0, Zone.Library);
        var other = Put(game, "Boros Garrison", P0, Zone.Library);
        var call = Play(game, "Call the Mountain Chocobo", "{3}{R}");
        var bird = Tokens(game).Single().Id;
        Assert.Equal((Zone.Hand, Zone.Library, 1, "2/2 Green Creature Bird"), (In(game, dual), In(game, other), Hand(game), Looks(game, bird)));
        Assert.Contains(game.Log, x => x is Revealed shown && shown.Objects.Contains(dual));
        Enter(game, "Plains", P1);
        Assert.Equal("2/2", PT(game, bird));
        var forest = PlayLand(game, "Forest");
        Assert.Equal("3/2", PT(game, bird));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, bird));
        Turn(game, P0);
        game.Tap(forest);
        Again(game, call, "{5}{R}");
        Assert.Equal((2, 1), (Tokens(game).Count, Hand(game)));
    }

    [Fact]
    public void Invasion_of_Kylem_speeds_two_and_turns_into_Warriors_that_grow_together()
    {
        var game = Start(new Do("A|B"));
        var (a, b, c) = (Put(game, Creature("A"), P0), Put(game, Creature("B"), P0), Put(game, Creature("C"), P0));
        var siege = Play(game, "Invasion of Kylem // Valor's Reach Tag Team", "{2}{R}{W}");
        Assert.Equal(["4/2 True True", "4/2 True True", "2/2 False False"], new[] { a, b, c }.Select(x => $"{PT(game, x)} {Has(game, x, "Vigilance")} {Has(game, x, "Haste")}"));
        if (Counters(game, siege, "defense") == 0) Count(game, siege, "defense", 1);
        Count(game, siege, "defense", -Counters(game, siege, "defense"));
        Assert.Equal(["3/2 White Red Creature Warrior", "3/2 White Red Creature Warrior"], Tokens(game).Select(x => Looks(game, x.Id)));
        Assert.Equal(Zone.Graveyard, In(game, siege));
        var (one, two) = (Tokens(game)[0].Id, Tokens(game)[1].Id);
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal("2/2", PT(game, a));
        Fight(game, [one, a]);
        Assert.Equal((0, 0), (Counters(game, one), Counters(game, two)));
        Turn(game, P1);
        Turn(game, P0);
        Fight(game, [one, two]);
        Assert.Equal((1, 1), (Counters(game, one), Counters(game, two)));
    }

    [Fact]
    public void Rise_of_Eagles_makes_two_Birds_and_scries()
    {
        var game = Start();
        Play(game, "Rise of Eagles", "{4}{U}{U}");
        Assert.Equal(["2/2 Blue Creature Enchantment Bird True", "2/2 Blue Creature Enchantment Bird True"], Tokens(game).Select(x => $"{Looks(game, x.Id)} {Has(game, x.Id, "Flying")}"));
        var scry = game.Log.OfType<Scryed>().Single();
        Assert.Equal((P0, 1), (scry.Player, scry.Top.Count + scry.Bottom.Count));
    }

    [Theory]
    [InlineData("Rock|Aura", "Graveyard,Graveyard,Battlefield")]
    [InlineData("Rock", "Graveyard,Battlefield,Battlefield")]
    [InlineData("Foe", "Battlefield,Battlefield,Battlefield")]
    public void Pest_Infestation_makes_twice_x_Pests_however_many_it_destroys(string wants, string zones)
    {
        var game = Start(new Picks(wants));
        var (rock, aura, foe) = (Rock(game, P1), Rock(game, P1, "Aura", "{1}{W}", "Enchantment"), Foe(game));
        PlayX(game, "Pest Infestation", "{4}{G}");
        Assert.Equal(zones, Zones(game, rock, aura, foe));
        Assert.Equal(Enumerable.Repeat("1/1 Black Green Creature Pest", 4), Tokens(game).Select(x => Looks(game, x.Id)));
        Dies(game, Tokens(game)[0].Id);
        Assert.Equal("21:20", Lives(game));
    }

    [Theory]
    [InlineData("{2}{R}{W}", 2)]
    [InlineData("{R}{W}", 0)]
    public void Form_a_Posse_makes_x_Mercenaries(string mana, int count)
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        PlayX(game, "Form a Posse", mana);
        Assert.Equal(Enumerable.Repeat("1/1 Red Creature Mercenary", count), Tokens(game).Select(x => Looks(game, x.Id)));
        if (count == 0) return;
        var token = Tokens(game)[0].Id;
        Assert.False(Offered(game, token));
        game.Emit(new SummoningSicknessCleared(P0));
        OnlyAsASorcery(game, token, "{T}");
        Pay(game, token, "{T}");
        Assert.Equal("3/9", PT(game, mine));
        Turn(game, P1);
        Assert.Equal("2/9", PT(game, mine));
    }

    [Fact]
    public void Song_of_Totentanz_makes_hasty_Rats_that_cant_block()
    {
        var game = Start();
        var mine = Mine(game);
        PlayX(game, "Song of Totentanz", "{3}{R}");
        Assert.Equal(Enumerable.Repeat("1/1 Black Creature Rat", 3), Tokens(game).Select(x => Looks(game, x.Id)));
        var late = Mine(game, "Late");
        var foe = Foe(game);
        var rat = Tokens(game)[0].Id;
        Assert.Equal((true, true, false, false), (Has(game, mine, "Haste"), Has(game, rat, "Haste"), Has(game, late, "Haste"), Has(game, foe, "Haste")));
        Fight(game, [.. Tokens(game).Select(x => x.Id)]);
        Assert.Equal(17, Life(game, P1));
        Turn(game, P1);
        Assert.False(Has(game, rat, "Haste"));
        Assert.Equal("", Blocks(game, [foe], (rat, foe)));
    }

    [Theory]
    [InlineData("{2}{B}{B}{B}{B}", 4, 3, 0)]
    [InlineData("{B}{B}{B}{B}", 4, 2, 0)]
    [InlineData("{B}{B}{B}{B}", 0, 0, 0)]
    public void Empty_the_Pits_pays_for_its_x_by_delving(string mana, int graves, int zombies, int left)
    {
        var game = Start();
        PutMany(game, graves, Bear, P0, Zone.Graveyard);
        PlayX(game, "Empty the Pits", mana);
        Assert.Equal((zombies, left, graves), (Tokens(game).Count(x => x.Tapped && Looks(game, x.Id) == "2/2 Black Creature Zombie"), game.P0().Graveyard.Count - 1, game.State.Objects.Values.Count(x => x.Zone == Zone.Exile)));
    }

    [Fact]
    public void Awaken_the_Woods_makes_lands_that_are_creatures_and_must_wait_to_tap()
    {
        var game = Start();
        PlayX(game, "Awaken the Woods", "{2}{G}{G}");
        Assert.Equal(["1/1 Green Creature Land Dryad Forest", "1/1 Green Creature Land Dryad Forest"], Tokens(game).Select(x => Looks(game, x.Id)));
        var dryad = Tokens(game)[0].Id;
        Assert.Equal("", TapsFor(game, dryad));
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal("G", TapsFor(game, dryad));
    }

    [Theory]
    [InlineData("Mine", "3/3")]
    [InlineData("", "2/2")]
    public void Twisted_Fealty_borrows_one_and_makes_up_to_one_Wicked(string wicked, string size)
    {
        var game = Start(new Picks("Foe;" + wicked + ";Foe;" + wicked));
        var (foe, mine) = (Put(game, Creature("Foe"), P1), Put(game, Creature("Mine"), P0));
        game.Tap(foe);
        Play(game, "Twisted Fealty", "{2}{R}");
        Assert.Equal((P0, false, true, size, "20:20"), (Whose(game, foe), Tapped(game, foe), Has(game, foe, "Haste"), PT(game, mine), Lives(game)));
        Assert.Equal(wicked == "" ? 0 : 1, Tokens(game).Count);
        Turn(game, P1);
        Assert.Equal((P1, false, size), (Whose(game, foe), Has(game, foe, "Haste"), PT(game, mine)));
        if (wicked == "") return;
        Turn(game, P0);
        Cast(game, "Twisted Fealty");
        Assert.Equal((1, "3/3", "20:19"), (Tokens(game).Count, PT(game, mine), Lives(game)));
    }

    [Theory]
    [InlineData("{4}{R}", "Foe|P1", "1", "20:18")]
    [InlineData("{R}", "Foe|P1", "1", "20:20")]
    [InlineData("{2}{R}", "P1", "0", "20:18")]
    public void Meteor_Shower_divides_x_plus_one(string mana, string wants, string hurt, string lives)
    {
        var game = Start(new Picks(wants, shares: 1));
        var foe = Foe(game);
        PlayX(game, "Meteor Shower", mana);
        Assert.Equal((hurt, lives), (Hurt(game, foe), Lives(game)));
    }

    [Fact]
    public void Roils_Retribution_divides_five_among_attackers_and_blockers()
    {
        var game = Start(new Picks("A|Idle|C", shares: 3));
        var (a, b, idle, c) = (Foe(game, "A"), Foe(game, "B"), Foe(game, "Idle"), Mine(game, "C"));
        Turn(game, P1);
        Attack(game, a, b);
        Block(game, (c, a));
        Play(game, "Roil's Retribution", "{3}{W}{W}");
        Assert.Equal("3,0,0,2", Hurt(game, a, b, idle, c));
    }

    [Theory]
    [InlineData("A|B|C|Walker", 1, false, "1,1,1,0")]
    [InlineData("A|B", 1, false, "1,2,0,0")]
    [InlineData("B|Walker", 1, false, "0,3,0,0")]
    [InlineData("A|B", 2, true, "2,Graveyard,0,0")]
    public void Aerial_Volley_divides_three_among_fliers(string wants, int share, bool gone, string hurt)
    {
        var game = Start(new Picks(wants, shares: [share, 1]));
        var (a, b, c, walker) = (Foe(game, "A", keywords: "Flying"), Foe(game, "B", keywords: "Flying"), Foe(game, "C", keywords: "Flying"), Foe(game, "Walker"));
        Play(game, "Aerial Volley", "{G}", settle: false);
        if (gone) game.MoveToZone(b, Zone.Graveyard);
        Settle(game);
        Assert.Equal(hurt, Hurt(game, a, b, c, walker));
    }

    [Theory]
    [InlineData("{2}{R}{R}{R}", "5,3,0")]
    [InlineData("{1}{R}{R}{R}", "8,6,0")]
    public void Meteor_Swarm_divides_eight_among_x_targets(string mana, string left)
    {
        var game = Start(new Picks("P1|Foe|Chandra Nalaar|Other", shares: 5));
        var (foe, other, walker) = (Foe(game), Foe(game, "Other"), Enter(game, "Chandra Nalaar", P1));
        PlayX(game, "Meteor Swarm", mana);
        Assert.Equal((left, 20), ($"{Damage(game, foe)},{Counters(game, walker, "loyalty")},{Damage(game, other)}", Life(game, P1)));
    }

    [Theory]
    [InlineData(false, "1,3,0,0")]
    [InlineData(true, "Graveyard,3,0,0")]
    public void Hail_of_Arrows_divides_x_among_attackers(bool gone, string hurt)
    {
        var game = Start(new Picks("A|Idle|B", shares: 1));
        var (a, b, c, idle) = (Foe(game, "A"), Foe(game, "B"), Foe(game, "C"), Foe(game, "Idle"));
        Turn(game, P1);
        Attack(game, a, b, c);
        PlayX(game, "Hail of Arrows", "{4}{W}", settle: false);
        if (gone) game.MoveToZone(a, Zone.Graveyard);
        Settle(game);
        Assert.Equal(hurt, Hurt(game, a, b, c, idle));
    }

    [Fact]
    public void Rock_Slide_divides_x_among_attackers_and_blockers_without_flying()
    {
        var game = Start(new Picks("Flier|Idle|A|C", shares: 1));
        var (a, flier, idle, c) = (Foe(game, "A"), Foe(game, "Flier", keywords: "Flying"), Foe(game, "Idle"), Mine(game, "C"));
        Turn(game, P1);
        Attack(game, a, flier);
        Block(game, (c, a));
        PlayX(game, "Rock Slide", "{3}{R}");
        Assert.Equal("1,0,0,2", Hurt(game, a, flier, idle, c));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Molten_Note_deals_the_mana_spent_and_untaps(bool gone)
    {
        var game = Start(new Do("Foe"));
        var (foe, mine) = (Foe(game, toughness: 20), Mine(game));
        game.Tap(foe);
        game.Tap(mine);
        var note = PlayX(game, "Molten Note", "{3}{R}{W}", settle: false);
        if (gone) game.MoveToZone(foe, Zone.Graveyard);
        Settle(game);
        Assert.Equal((gone ? "Graveyard" : "5", gone), (Hurt(game, foe), Tapped(game, mine)));
        if (gone) return;
        Assert.True(Tapped(game, foe));
        game.Tap(mine);
        Again(game, note, "{6}{R}{W}");
        Assert.Equal(("13", false), (Hurt(game, foe), Tapped(game, mine)));
    }

    [Theory]
    [InlineData(4, 1, 3)]
    [InlineData(1, 3, 0)]
    public void Superior_Numbers_deals_the_excess_of_creatures(int mine, int theirs, int damage)
    {
        var game = Start(new Do("Foe|P1"));
        var foe = Foe(game);
        PutMany(game, mine, Bear, P0);
        PutMany(game, theirs - 1, Bear, P1);
        Play(game, "Superior Numbers", "{G}{G}");
        Assert.Equal(damage, Damage(game, foe));
    }

    [Fact]
    public void Slash_of_Light_counts_creatures_and_Equipment()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        PutMany(game, 2, Bear, P0);
        Put(game, "Bonesplitter");
        Rock(game, P0);
        Put(game, "Bonesplitter", P1);
        Play(game, "Slash of Light", "{1}{W}");
        Assert.Equal(3, Damage(game, foe));
    }

    static CardDefinition Lesson(string name) => Thing(name, "{1}{U}", "Sorcery") with { Subtypes = ["Lesson"] };

    [Theory]
    [InlineData(false, "Exile")]
    [InlineData(true, "Graveyard")]
    public void Combustion_Technique_counts_Lessons_and_exiles_who_would_die_this_turn(bool later, string zone)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        PutMany(game, 2, Lesson("Lesson"), P0, Zone.Graveyard);
        Put(game, "Opt", P0, Zone.Graveyard);
        Put(game, Lesson("Theirs"), P1, Zone.Graveyard);
        Play(game, "Combustion Technique", "{1}{R}");
        Assert.Equal("4", Hurt(game, foe));
        if (later) Turn(game, P1);
        Dies(game, foe);
        Assert.Equal(zone, In(game, foe).ToString());
    }

    [Theory]
    [InlineData("Combustion Technique", "Exile", "Graveyard")]
    [InlineData("Blitz of the Thunder-Raptor", "Exile", "Graveyard")]
    public void Combustion_Technique_and_Blitz_exile_who_dies_of_them_and_nobody_else(string card, string zone, string others)
    {
        var game = Start(new Do("Foe"));
        var (foe, other) = (Put(game, Creature("Foe"), P1), Put(game, Creature("Other"), P1));
        PutMany(game, 2, Named("Opt"), P0, Zone.Graveyard);
        Cast(game, card);
        Dies(game, other);
        Assert.Equal((zone, others), (In(game, foe).ToString(), In(game, other).ToString()));
    }

    [Theory]
    [InlineData(2, false, "Exile")]
    [InlineData(0, false, "Exile")]
    [InlineData(2, true, "Graveyard")]
    public void Blitz_of_the_Thunder_Raptor_counts_the_graveyard_and_exiles_even_without_damage(int spells, bool later, string zone)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        for (var i = 0; i < spells; i++) Put(game, i == 0 ? "Opt" : "Divination", P0, Zone.Graveyard);
        Put(game, Bear, P0, Zone.Graveyard);
        Put(game, "Opt", P1, Zone.Graveyard);
        Play(game, "Blitz of the Thunder-Raptor", "{1}{R}");
        Assert.Equal(spells, Damage(game, foe));
        if (later) Turn(game, P1);
        Dies(game, foe);
        Assert.Equal(zone, In(game, foe).ToString());
    }

    [Fact]
    public void Blitz_of_the_Thunder_Raptor_exiles_a_planeswalker()
    {
        var game = Start(new Do("Chandra Nalaar"));
        var walker = Enter(game, "Chandra Nalaar", P1);
        PutMany(game, 6, Named("Opt"), P0, Zone.Graveyard);
        Cast(game, "Blitz of the Thunder-Raptor");
        Assert.Equal(Zone.Exile, In(game, walker));
    }

    [Fact]
    public void Volcanic_Vision_deals_the_returned_cards_mana_value_and_is_exiled()
    {
        var game = Start(new Do("Five"));
        var five = Put(game, Thing("Five", "{4}{U}", "Instant"), P0, Zone.Graveyard);
        var (foe, other, mine) = (Foe(game), Foe(game, "Other"), Mine(game));
        var vision = Play(game, "Volcanic Vision", "{5}{R}{R}");
        Assert.Equal(("5,5,0", Zone.Hand, Zone.Exile), (Hurt(game, foe, other, mine), In(game, five), In(game, vision)));
    }

    [Theory]
    [InlineData("Dead;Foe", "", "Hand", "3")]
    [InlineData("Relic;Foe", "", "Graveyard", "1")]
    [InlineData("Dead; ", "", "Hand", "0")]
    [InlineData("Dead;Foe", "Foe", "Hand", "Exile")]
    [InlineData("Dead;Foe", "Dead", "Exile", "0")]
    public void Pyretic_Rebirth_returns_a_card_and_deals_its_mana_value(string wants, string gone, string dead, string hurt)
    {
        var game = Start(new Picks(wants));
        var card = Put(game, Creature("Dead", cost: "{2}{G}"), P0, Zone.Graveyard);
        var relic = Put(game, Thing("Relic", "{1}", "Artifact"), P0, Zone.Graveyard);
        var foe = Foe(game);
        Play(game, "Pyretic Rebirth", "{2}{B}{R}", settle: false);
        if (gone != "") game.MoveToZone(gone == "Foe" ? foe : card, Zone.Exile);
        Settle(game);
        Assert.Equal((dead, hurt, wants.StartsWith("Relic")), (In(game, card).ToString(), Hurt(game, foe), In(game, relic) == Zone.Hand));
    }

    [Theory]
    [InlineData("Corpse Lunge", "{2}{B}", "4,0,0", 6)]
    [InlineData("Corpse Explosion", "{1}{B}{R}", "4,4,4", 2)]
    public void Corpse_Lunge_and_Explosion_deal_the_exiled_cards_power(string card, string mana, string hurt, int loyalty)
    {
        var game = Start(new Do("Dead|Foe"));
        var (foe, other, mine, walker) = (Foe(game), Foe(game, "Other"), Mine(game), Enter(game, "Chandra Nalaar", P1));
        Put(game, "Opt", P0, Zone.Graveyard);
        var held = Put(game, card, P0, Zone.Hand);
        Assert.False(CanCast(game, held));
        var dead = Put(game, Creature("Dead", 4, 1), P0, Zone.Graveyard);
        var spare = Put(game, Creature("Spare", 1, 1), P0, Zone.Graveyard);
        Play(game, card, mana);
        Assert.Equal((hurt, loyalty, "Exile,Graveyard", "20:20"), (Hurt(game, foe, other, mine), Counters(game, walker, "loyalty"), Zones(game, dead, spare), Lives(game)));
    }

    [Theory]
    [InlineData("", "Hand", "4")]
    [InlineData("Dead", "Exile", "0")]
    public void Lie_in_Wait_returns_a_creature_and_deals_its_power(string gone, string zone, string hurt)
    {
        var game = Start(new Do("Dead|Foe"));
        var dead = Put(game, Creature("Dead", 4, 1), P0, Zone.Graveyard);
        var foe = Foe(game);
        Play(game, "Lie in Wait", "{B}{G}{U}", settle: false);
        if (gone != "") game.MoveToZone(dead, Zone.Exile);
        Settle(game);
        Assert.Equal((zone, hurt), (In(game, dead).ToString(), Hurt(game, foe)));
    }

    [Theory]
    [InlineData("", "0,3,3", 26)]
    [InlineData("A", "0,Exile,3", 23)]
    [InlineData("Mine", "Exile,0,0", 20)]
    public void Betrayal_at_the_Vault_has_one_creature_hit_two_others(string gone, string hurt, int life)
    {
        var game = Start(new Picks("Mine;Mine|A|B"));
        var (mine, a) = (Mine(game, power: 3, keywords: "Lifelink"), Foe(game, "A"));
        var held = Put(game, "Betrayal at the Vault", P0, Zone.Hand);
        Assert.False(CanCast(game, held));
        var b = Foe(game, "B");
        Play(game, "Betrayal at the Vault", "{4}{G}{G}", settle: false);
        if (gone != "") game.MoveToZone(gone == "A" ? a : mine, Zone.Exile);
        Settle(game);
        Assert.Equal((hurt, life), (Hurt(game, mine, a, b), Life(game)));
    }

    [Fact]
    public void Spinning_Wheel_Kick_hits_x_targets()
    {
        var game = Start(new Picks("Mine;A|Chandra Nalaar"));
        var (mine, a, b, walker) = (Mine(game, power: 3, keywords: "Lifelink"), Foe(game, "A"), Foe(game, "B"), Enter(game, "Chandra Nalaar", P1));
        PlayX(game, "Spinning Wheel Kick", "{4}{G}{G}");
        Assert.Equal(("0,3,0", 3, 26), (Hurt(game, mine, a, b), Counters(game, walker, "loyalty"), Life(game)));
    }

    [Theory]
    [InlineData("Mine;Hero;Mine|Foe", "", 5)]
    [InlineData("Mine; ;Foe", "", 2)]
    [InlineData("Mine;Plain;Foe", "", 2)]
    [InlineData("Mine;Hero;Foe", "Mine", 3)]
    [InlineData("Mine;Hero;Foe", "Hero", 2)]
    public void Friendly_Rivalry_adds_up_to_one_legend(string wants, string gone, int damage)
    {
        var game = Start(new Picks(wants));
        var mine = Mine(game);
        var hero = Put(game, Body("Hero", 3) with { Supertypes = ["Legendary"] }, P0);
        Mine(game, "Plain", 4);
        var foe = Foe(game);
        Play(game, "Friendly Rivalry", "{R}{G}", settle: false);
        if (gone != "") game.MoveToZone(gone == "Mine" ? mine : hero, Zone.Exile);
        Settle(game);
        Assert.Equal(damage, Damage(game, foe));
    }

    [Theory]
    [InlineData(0, "{2}{G}", "Mine;Foe", 3)]
    [InlineData(1, "{1}{G}", "Ally|Mine;Foe", 5)]
    [InlineData(3, "{G}", "Ally|Mine;Mine|Foe", 4)]
    [InlineData(1, "{1}{G}", " ;Foe", 0)]
    public void Allies_at_Last_costs_less_for_Allies_and_sends_up_to_two(int allies, string mana, string wants, int damage)
    {
        var game = Start(new Picks(wants));
        Mine(game, power: 3);
        PutMany(game, allies, Body("Ally", type: "Ally"), P0);
        Put(game, Body("Theirs", type: "Ally"), P1);
        var foe = Foe(game);
        Play(game, "Allies at Last", mana);
        Assert.Equal(damage, Damage(game, foe));
    }

    [Theory]
    [InlineData("A|B;Foe", "", 5)]
    [InlineData("A;A|Foe", "", 2)]
    [InlineData("A|B;Foe", "A", 3)]
    public void Common_Goal_sends_one_or_two(string wants, string gone, int damage)
    {
        var game = Start(new Picks(wants));
        var a = Mine(game, "A");
        Mine(game, "B", 3);
        var foe = Foe(game);
        Play(game, "Common Goal", "{1}{G}", settle: false);
        if (gone != "") game.MoveToZone(a, Zone.Exile);
        Settle(game);
        Assert.Equal(damage, Damage(game, foe));
    }

    [Fact]
    public void Breaking_of_the_Fellowship_turns_one_on_another_and_the_Ring_tempts()
    {
        var game = Start(new Picks("Mine|Foe;Foe|Mine|Other"));
        var (mine, foe) = (Mine(game), Foe(game, power: 4));
        var held = Put(game, "Breaking of the Fellowship", P0, Zone.Hand);
        Assert.False(CanCast(game, held));
        var other = Foe(game, "Other", 1);
        Play(game, "Breaking of the Fellowship", "{1}{R}");
        Assert.Equal(("0,0,4", 1, (ObjectId?)mine, 0), (Hurt(game, mine, foe, other), game.P0().RingTempted, game.P0().RingBearer, game.P1().RingTempted));
        Assert.Contains("Legendary", Now(game, mine).Supertypes);
    }

    [Theory]
    [InlineData("Mine;Mine|Foe", "0,5")]
    [InlineData("Mine; ", "0,0")]
    public void Bionic_Blow_strengthens_by_x_before_it_strikes(string wants, string hurt)
    {
        var game = Start(new Picks(wants));
        var (mine, foe) = (Mine(game), Foe(game));
        PlayX(game, "Bionic Blow", "{3}{R}{R}");
        Assert.Equal((hurt, "5/9"), (Hurt(game, mine, foe), PT(game, mine)));
        Next(game, P1);
        Assert.Equal("2/9", PT(game, mine));
    }

    [Theory]
    [InlineData("", 5)]
    [InlineData("A", 3)]
    public void Combo_Attack_needs_two_of_yours(string gone, int damage)
    {
        var game = Start(new Picks("A|Foe|B;Foe"));
        var (a, foe) = (Mine(game, "A"), Foe(game));
        var held = Put(game, "Combo Attack", P0, Zone.Hand);
        Assert.False(CanCast(game, held));
        Mine(game, "B", 3);
        Play(game, "Combo Attack", "{2}{G}", settle: false);
        if (gone != "") game.MoveToZone(a, Zone.Exile);
        Settle(game);
        Assert.Equal(damage, Damage(game, foe));
    }

    [Theory]
    [InlineData("", "0,0,3")]
    [InlineData("Mine", "Exile,0,0")]
    public void Wing_Puncture_hits_a_flier(string gone, string hurt)
    {
        var game = Start(new Picks("Mine;Foe|Flier"));
        var (mine, foe, flier) = (Mine(game, power: 3), Foe(game), Foe(game, "Flier", keywords: "Flying"));
        Play(game, "Wing Puncture", "{G}", settle: false);
        if (gone != "") game.MoveToZone(mine, Zone.Exile);
        Settle(game);
        Assert.Equal(hurt, Hurt(game, mine, foe, flier));
    }

    [Theory]
    [InlineData(false, 16)]
    [InlineData(true, 20)]
    public void Backlash_taps_a_creature_that_hits_its_controller(bool response, int life)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, power: 4);
        game.Tap(foe);
        var held = Put(game, "Backlash", P0, Zone.Hand);
        Assert.False(CanCast(game, held));
        game.Emit(new Untapped(foe));
        Play(game, "Backlash", "{1}{B}{R}", settle: false);
        if (response) game.Tap(foe);
        Settle(game);
        Assert.Equal((true, 20, life), (Tapped(game, foe), Life(game), Life(game, P1)));
    }

    [Fact]
    public void Gravitic_Punch_hits_a_player_and_jump_starts()
    {
        var game = Start(new Do("Mine|P1"));
        Mine(game, power: 4, keywords: "Lifelink");
        var punch = Play(game, "Gravitic Punch", "{3}{R}");
        Assert.Equal("24:16", Lives(game));
        Assert.Empty(Ways(game, punch, "{3}{R}"));
        var card = Put(game, "Forest", P0, Zone.Hand);
        Again(game, punch, "{3}{R}");
        Assert.Equal(("28:12", Zone.Graveyard), (Lives(game), In(game, card)));
    }

    [Fact]
    public void Solar_Blaze_turns_each_creature_on_itself()
    {
        var game = Start();
        var (mine, foe, small) = (Mine(game, power: 3, keywords: "Lifelink"), Foe(game, power: 4), Put(game, Creature("Small", 1, 2), P1));
        Play(game, "Solar Blaze", "{2}{R}{W}");
        Assert.Equal(("3,4,1", "23:20"), (Hurt(game, mine, foe, small), Lives(game)));
    }

    [Theory]
    [InlineData("Foe", "2,0")]
    [InlineData("Mine", "0,3")]
    public void Weight_of_Spires_counts_the_controllers_nonbasic_lands(string wants, string hurt)
    {
        var game = Start(new Do(wants));
        var (foe, mine) = (Foe(game), Mine(game));
        for (var i = 0; i < 5; i++) game.Tap(Put(game, "Bayou", i < 2 ? P1 : P0));
        Put(game, "Mountain", P1);
        Play(game, "Weight of Spires", "{R}");
        Assert.Equal(hurt, Hurt(game, foe, mine));
    }

    static ObjectId Stolen(Game game, CardDefinition card)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, P0, P0, Zone.Hand)));
        game.MoveToZone(id, Zone.Battlefield, P1);
        return id;
    }

    [Fact]
    public void Builders_Bane_counts_for_each_player_the_artifacts_they_lost()
    {
        var game = Start(new Do("A|B|C|D"));
        var (a, b, d, spared) = (Rock(game, P0, "A"), Rock(game, P1, "B"), Stolen(game, Thing("D", "{2}", "Artifact")), Rock(game, P1, "Spared"));
        var c = Put(game, Thing("C", "{2}", "Artifact") with { Keywords = ["Indestructible"] }, P1);
        PlayX(game, "Builder's Bane", "{8}{R}");
        Assert.Equal(("Graveyard,Graveyard,Battlefield,Graveyard,Battlefield", "19:18"), (Zones(game, a, b, c, d, spared), Lives(game)));
    }

    [Fact]
    public void Armed_Response_counts_Equipment_against_an_attacker()
    {
        var game = Start(new Do("Idle|Foe"));
        var (foe, idle) = (Foe(game), Foe(game, "Idle"));
        PutMany(game, 2, Named("Bonesplitter"), P0);
        Put(game, "Bonesplitter", P1);
        Turn(game, P1);
        Attack(game, foe);
        Play(game, "Armed Response", "{2}{W}");
        Assert.Equal("2,0", Hurt(game, foe, idle));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Outflank_counts_your_creatures_against_an_attacker_or_blocker(bool attacks)
    {
        var game = Start(new Do("Idle|Foe"));
        var (foe, idle, mine) = (Foe(game), Foe(game, "Idle"), Mine(game));
        PutMany(game, 2, Bear, P0);
        Turn(game, attacks ? P1 : P0);
        Attack(game, attacks ? foe : mine);
        if (!attacks) Block(game, (foe, mine));
        Play(game, "Outflank", "{W}");
        Assert.Equal("3,0,0", Hurt(game, foe, idle, mine));
    }

    [Fact]
    public void Crash_Landing_grounds_a_flier_and_counts_Forests()
    {
        var game = Start(new Do("Foe|Flier"));
        var (foe, flier) = (Foe(game), Foe(game, "Flier", keywords: "Flying"));
        foreach (var land in new[] { "Forest", "Bayou", "Island" }) game.Tap(Put(game, land));
        Put(game, "Forest", P1);
        Play(game, "Crash Landing", "{2}{G}");
        Assert.Equal(("0,2", false), (Hurt(game, foe, flier), Has(game, flier, "Flying")));
        Next(game, P1);
        Assert.True(Has(game, flier, "Flying"));
    }

    [Theory]
    [InlineData(true, 18)]
    [InlineData(false, 20)]
    public void Dogpile_counts_your_attackers(bool attacking, int life)
    {
        var game = Start(new Do("P1"));
        var (a, b) = (Mine(game, "A"), Mine(game, "B"));
        Mine(game, "Idle");
        if (attacking) Attack(game, a, b);
        Play(game, "Dogpile", "{3}{R}");
        Assert.Equal(life, Life(game, P1));
    }

    [Theory]
    [InlineData("Roar of the Crowd", "{3}{R}")]
    [InlineData("Coordinated Barrage", "{W}")]
    public void Roar_of_the_Crowd_and_Coordinated_Barrage_count_permanents_of_the_type(string card, string mana)
    {
        var game = Start(new Do("Idle|Foe", says: "Goblin"));
        var (foe, bear) = (Foe(game), Mine(game));
        PutMany(game, 2, Creature("Goblin", type: "Goblin"), P0);
        Put(game, Thing("Kin", "{1}{R}", "Kindred", "Enchantment") with { Subtypes = ["Goblin"] }, P0);
        Put(game, Creature("Theirs", type: "Goblin"), P1);
        if (card.StartsWith("Coord"))
        {
            var idle = Foe(game, "Idle");
            Turn(game, P1);
            Attack(game, foe);
            Play(game, card, mana);
            Assert.Equal("3,0,0", Hurt(game, foe, idle, bear));
            return;
        }
        Play(game, card, mana);
        Assert.Equal("3,0", Hurt(game, foe, bear));
    }

    [Fact]
    public void Searing_Rays_counts_for_each_player_the_creatures_of_the_color()
    {
        var game = Start(new Do(says: "Red"));
        PutMany(game, 2, Creature("Red", cost: "{R}"), P0);
        PutMany(game, 1, Creature("Two", cost: "{R}{G}"), P1);
        PutMany(game, 4, Bear, P1);
        Rock(game, P1, cost: "{R}");
        Play(game, "Searing Rays", "{2}{R}");
        Assert.Equal("18:19", Lives(game));
    }

    [Fact]
    public void Divine_Retribution_counts_all_attackers()
    {
        var game = Start(new Do("Idle|A"));
        var (a, b, c, idle) = (Foe(game, "A"), Foe(game, "B"), Foe(game, "C"), Foe(game, "Idle"));
        Turn(game, P1);
        Attack(game, a, b, c);
        Play(game, "Divine Retribution", "{1}{W}");
        Assert.Equal("3,0,0,0", Hurt(game, a, b, c, idle));
    }

    [Fact]
    public void Volcanic_Eruption_deals_the_Mountains_put_into_a_graveyard()
    {
        var game = Start(new Do("Mountain|Hard"));
        var (foe, mine) = (Foe(game), Mine(game));
        PutMany(game, 2, Named("Mountain"), P1);
        var hard = Put(game, Named("Mountain") with { Name = "Hard", Keywords = ["Indestructible"] }, P1);
        var plains = Put(game, "Plains", P1);
        PlayX(game, "Volcanic Eruption", "{3}{U}{U}{U}");
        Assert.Equal((0, "Battlefield,Battlefield", "2,2", "18:18"), (On(game, "Mountain", P1), Zones(game, hard, plains), Hurt(game, foe, mine), Lives(game)));
    }

    [Theory]
    [InlineData("{1}{U}{U}{U}", 1, 19)]
    [InlineData("{U}{U}{U}", 2, 20)]
    public void Volcanic_Eruption_destroys_no_more_than_x(string mana, int left, int life)
    {
        var game = Start();
        PutMany(game, 2, Named("Mountain"), P1);
        PlayX(game, "Volcanic Eruption", mana);
        Assert.Equal((left, life), (On(game, "Mountain", P1), Life(game, P1)));
    }

    [Fact]
    public void Inquisition_reveals_and_counts_white_cards()
    {
        var game = Start(new Do("P1"));
        Put(game, Creature("White", cost: "{W}"), P1, Zone.Hand);
        Put(game, Creature("Both", cost: "{W}{G}"), P1, Zone.Hand);
        Put(game, Bear, P1, Zone.Hand);
        Put(game, "Plains", P1, Zone.Hand);
        Put(game, Creature("Mine", cost: "{W}"), P0, Zone.Hand);
        Play(game, "Inquisition", "{2}{B}");
        Assert.Equal(("20:18", 4), (Lives(game), game.Log.OfType<Revealed>().Single().Objects.Count));
    }

    [Theory]
    [InlineData(false, "3", 3, 3)]
    [InlineData(true, "Graveyard", 3, 0)]
    public void Fateful_Showdown_deals_the_hand_and_trades_it(bool gone, string hurt, int hand, int drawn)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        PutMany(game, 3, Named("Opt"), P0, Zone.Hand);
        Play(game, "Fateful Showdown", "{2}{R}{R}", settle: false);
        if (gone) game.MoveToZone(foe, Zone.Graveyard);
        Settle(game);
        Assert.Equal((hurt, hand, 40 - drawn, drawn), (Hurt(game, foe), Hand(game), Library(game), game.P0().Graveyard.Count(x => game.State.Object(x).Card.Name == "Opt")));
    }

    [Fact]
    public void Beacon_Bolt_counts_exile_and_graveyard_and_jump_starts()
    {
        var game = Start(new Do("Foe|Opt"));
        var foe = Foe(game, toughness: 20);
        foreach (var card in new[] { "Divination", "Shock", "Forest" }) Put(game, card, P0, Zone.Graveyard);
        Put(game, Bear, P0, Zone.Exile);
        Put(game, "Shock", P0, Zone.Exile);
        Put(game, "Shock", P1, Zone.Graveyard);
        Put(game, "Shock", P1, Zone.Exile);
        var bolt = Play(game, "Beacon Bolt", "{1}{U}{R}");
        Assert.Equal(3, Damage(game, foe));
        Put(game, "Opt", P0, Zone.Hand);
        Again(game, bolt, "{1}{U}{R}");
        Assert.Equal((7, 0), (Damage(game, foe), Hand(game)));
    }

    [Fact]
    public void Skyreaping_deals_devotion_to_green_to_fliers()
    {
        var game = Start();
        Put(game, "Steel Leaf Champion");
        Put(game, "Kitchen Finks");
        Put(game, "Steel Leaf Champion", P1);
        var (flier, mine, walker) = (Foe(game, "Flier", keywords: "Flying"), Mine(game, keywords: "Flying", cost: "{4}"), Foe(game));
        Play(game, "Skyreaping", "{1}{G}");
        Assert.Equal(("5,5,0", "22:20"), (Hurt(game, flier, mine, walker), Lives(game)));
    }

    [Theory]
    [InlineData(true, 14)]
    [InlineData(false, 20)]
    public void Torrent_of_Fire_deals_the_greatest_mana_value_you_control(bool rock, int life)
    {
        var game = Start(new Do("P1"));
        Rock(game, P1, cost: "{8}");
        if (rock) (Rock(game, P0, cost: "{6}"), Mine(game)).ToString();
        Play(game, "Torrent of Fire", "{3}{R}{R}");
        Assert.Equal(life, Life(game, P1));
    }

    [Theory]
    [InlineData("Foe|P1", "2,0", 18)]
    [InlineData("Foe", "2,0", 20)]
    public void Storm_of_Steel_hits_one_or_two(string wants, string hurt, int life)
    {
        var game = Start(new Do(wants));
        var (foe, other) = (Foe(game), Foe(game, "Other"));
        Play(game, "Storm of Steel", "{3}{R}");
        Assert.Equal((hurt, life), (Hurt(game, foe, other), Life(game, P1)));
    }

    [Theory]
    [InlineData("{2}{R}{R}{R}", "4,0", 16)]
    [InlineData("{1}{R}{R}{R}", "4,0", 20)]
    public void Meteor_Blast_hits_x_targets(string mana, string hurt, int life)
    {
        var game = Start(new Do("Foe|P1|Other"));
        var (foe, other) = (Foe(game), Foe(game, "Other"));
        PlayX(game, "Meteor Blast", mana);
        Assert.Equal((hurt, life), (Hurt(game, foe, other), Life(game, P1)));
    }

    [Fact]
    public void Electrickery_hits_one_or_overloaded_all_but_yours()
    {
        var game = Start(new Do("Mine|Veiled|Foe"));
        var (mine, veiled, foe, other) = (Mine(game), Foe(game, "Veiled", keywords: "Hexproof"), Foe(game), Foe(game, "Other"));
        PlayX(game, "Electrickery", "{R}");
        Assert.Equal("0,0,1,0", Hurt(game, mine, veiled, foe, other));
        PlayX(game, "Electrickery", "{1}{R}", way: x => x.Alternative != -1);
        Assert.Equal("0,1,2,1", Hurt(game, mine, veiled, foe, other));
    }

    static ObjectId Wear(Game game, string equipment, ObjectId on, PlayerId of)
    {
        var id = Put(game, equipment, of);
        game.Emit(new Attached(id, on));
        return id;
    }

    static CardDefinition Token(string name) => Body(name) with { IsToken = true };

    static CardDefinition Golem(string name) => Body(name, cost: "{2}") with { Types = ["Artifact", "Creature"] };

    [Theory]
    [InlineData("Simoon", "{R}{G}", "P1", "1,1,0")]
    [InlineData("Seismic Wave", "{2}{R}", "Foe;P1", "3,0,0")]
    public void Simoon_and_Seismic_Wave_hit_each_creature_of_an_opponent(string card, string mana, string wants, string hurt)
    {
        var game = Start(new Picks(wants));
        var (foe, golem, mine) = (Foe(game), Put(game, Golem("Golem"), P1), Mine(game));
        Play(game, card, mana);
        Assert.Equal((hurt, "20:20"), (Hurt(game, foe, golem, mine), Lives(game)));
    }

    [Fact]
    public void Seismic_Wave_may_hit_a_player()
    {
        var game = Start(new Do("P1"));
        var foe = Foe(game);
        Play(game, "Seismic Wave", "{2}{R}");
        Assert.Equal(("1", "20:18"), (Hurt(game, foe), Lives(game)));
    }

    [Fact]
    public void Aggravate_drives_those_it_damages_into_attacking()
    {
        var game = Start(new Do("P1"));
        var (foe, knight, mine) = (Foe(game), Put(game, "Silver Knight", P1), Mine(game));
        Turn(game, P1);
        Play(game, "Aggravate", "{3}{R}{R}");
        Assert.Equal("1,0,0", Hurt(game, foe, knight, mine));
        Combat(game, Step.BeginCombat, []);
        Combat(game, Step.DeclareAttackers, []);
        Assert.Equal((true, false), (game.State.Object(foe).Attacking, game.State.Object(knight).Attacking));
    }

    [Fact]
    public void Rile_hurts_yours_gives_trample_and_draws()
    {
        var game = Start(new Do("Foe|Mine"));
        var (foe, mine) = (Foe(game), Mine(game));
        Play(game, "Rile", "{R}");
        Assert.Equal(("0,1", true, 1), (Hurt(game, foe, mine), Has(game, mine, "Trample"), Hand(game)));
        Next(game, P1);
        Assert.False(Has(game, mine, "Trample"));
    }

    [Theory]
    [InlineData("Flier", "Graveyard,1,0,0")]
    [InlineData("Hard", "1,1,0,0")]
    public void Sagittars_Volley_shoots_one_down_and_grazes_the_other_fliers(string wants, string hurt)
    {
        var game = Start(new Do("Foe|" + wants));
        var flier = Foe(game, wants, keywords: wants == "Hard" ? "Flying Indestructible" : "Flying");
        var (other, foe, mine) = (Foe(game, "Other", keywords: "Flying"), Foe(game), Mine(game, keywords: "Flying"));
        Play(game, "Sagittars' Volley", "{2}{G}");
        Assert.Equal(hurt, Hurt(game, flier, other, foe, mine));
    }

    [Fact]
    public void Radiating_Lightning_hits_a_player_and_their_creatures()
    {
        var game = Start(new Do("P1"));
        var (foe, veiled, mine) = (Foe(game), Foe(game, "Veiled", keywords: "Hexproof"), Mine(game));
        Play(game, "Radiating Lightning", "{3}{R}");
        Assert.Equal(("1,1,0", "20:17"), (Hurt(game, foe, veiled, mine), Lives(game)));
    }

    [Theory]
    [InlineData("Chandra's Fury", "{4}{R}", "P1", "1,0", "20:16", 6)]
    [InlineData("Chandra's Fury", "{4}{R}", "Chandra Nalaar", "1,0", "20:20", 2)]
    [InlineData("Flame Wave", "{3}{R}{R}{R}{R}", "P1", "4,0", "20:16", 6)]
    [InlineData("Flame Wave", "{3}{R}{R}{R}{R}", "Chandra Nalaar", "4,0", "20:20", 2)]
    [InlineData("Bonfire of the Damned", "{6}{R}", "P1", "3,0", "20:17", 6)]
    [InlineData("Bonfire of the Damned", "{6}{R}", "Chandra Nalaar", "3,0", "20:20", 3)]
    public void Chandras_Fury_Flame_Wave_and_Bonfire_hit_the_player_or_planeswalker_and_that_sides_creatures(string card, string mana, string wants, string hurt, string lives, int loyalty)
    {
        var game = Start(new Do(wants));
        var (foe, mine, walker) = (Foe(game), Mine(game), Enter(game, "Chandra Nalaar", P1));
        PlayX(game, card, mana);
        Assert.Equal((hurt, lives, loyalty), (Hurt(game, foe, mine), Lives(game), Counters(game, walker, "loyalty")));
    }

    [Theory]
    [InlineData(false, "3", 17)]
    [InlineData(true, "0", 20)]
    public void Bonfire_of_the_Damned_is_a_miracle_only_as_the_first_card_drawn(bool second, string hurt, int life)
    {
        var game = Start(new Do("P1"));
        var foe = Foe(game);
        var bonfire = Top(game, "Bonfire of the Damned");
        if (second)
        {
            Top(game, "Forest");
            Cast(game, "Reach Through Mists");
        }
        Cast(game, "Reach Through Mists", settle: false);
        Pool(game, "{3}{R}");
        Settle(game);
        Assert.Equal((hurt, life, second ? Zone.Hand : Zone.Graveyard), (Hurt(game, foe), Life(game, P1), In(game, bonfire)));
    }

    [Fact]
    public void Bond_of_Passion_borrows_one_and_hits_another_target()
    {
        var game = Start(new Picks("Foe;Foe|P1"));
        var foe = Foe(game);
        game.Tap(foe);
        Play(game, "Bond of Passion", "{4}{R}{R}");
        Assert.Equal((P0, false, true, "0", "20:18"), (Whose(game, foe), Tapped(game, foe), Has(game, foe, "Haste"), Hurt(game, foe), Lives(game)));
        Next(game, P1);
        Assert.Equal((P1, false), (Whose(game, foe), Has(game, foe, "Haste")));
    }

    [Theory]
    [InlineData("Trick Shot", "Token;Token|Other", "6,2,0,0")]
    [InlineData("Trick Shot", "Token;Token", "6,0,0,0")]
    [InlineData("Trick Shot", "Foe;Plain", "0,0,6,0")]
    [InlineData("Conduct Electricity", "Foe;Token", "2,0,6,0")]
    [InlineData("Conduct Electricity", "Token;Token", "8,0,0,0")]
    [InlineData("Conduct Electricity", "Foe;Plain", "0,0,6,0")]
    public void Trick_Shot_and_Conduct_Electricity_spill_on_up_to_one_token(string card, string wants, string hurt)
    {
        var game = Start(new Picks(wants));
        var (token, other) = (Put(game, Token("Token"), P1), Put(game, Token("Other"), P1));
        var (foe, plain) = (Foe(game), Foe(game, "Plain"));
        Play(game, card, "{4}{R}");
        Assert.Equal(hurt, Hurt(game, token, other, foe, plain));
    }

    [Theory]
    [InlineData("Foe", "{B}", "1,0", 6, "20:19")]
    [InlineData("Mine", "{R}", "0,1", 6, "19:20")]
    [InlineData("Chandra Nalaar", "{R}", "0,0", 5, "20:19")]
    public void Carnival_hits_a_permanent_and_its_controller(string wants, string mana, string hurt, int loyalty, string lives)
    {
        var game = Start(new Do(wants));
        var (foe, mine, walker) = (Foe(game), Mine(game), Enter(game, "Chandra Nalaar", P1));
        PlayX(game, "Carnival // Carnage", mana);
        Assert.Equal((hurt, loyalty, lives), (Hurt(game, foe, mine), Counters(game, walker, "loyalty"), Lives(game)));
    }

    [Fact]
    public void Carnage_hits_an_opponent_who_discards_two()
    {
        var game = Start(new Do("P0|P1"));
        PutMany(game, 3, Bear, P1, Zone.Hand);
        PutMany(game, 1, Bear, P0, Zone.Hand);
        PlayX(game, "Carnival // Carnage", "{2}{B}{R}", way: x => x.Alternative == Game.BackFaceCast);
        Assert.Equal(("20:17", 1, 1), (Lives(game), Hand(game, P1), Hand(game)));
    }

    [Theory]
    [InlineData("P1", "18:16", 0)]
    [InlineData("Foe", "18:20", 4)]
    public void Char_burns_you_too(string wants, string lives, int damage)
    {
        var game = Start(new Do(wants));
        var foe = Foe(game);
        Play(game, "Char", "{2}{R}");
        Assert.Equal((lives, damage), (Lives(game), Damage(game, foe)));
    }

    [Theory]
    [InlineData("Foe", false, false, "3", "Graveyard")]
    [InlineData("", false, false, "0", "Graveyard")]
    [InlineData("Foe", true, false, "Exile", "Battlefield")]
    [InlineData("Foe", false, true, "0", "Battlefield")]
    public void Impractical_Joke_lets_no_damage_be_prevented_this_turn(string wants, bool gone, bool later, string hurt, string knight)
    {
        var game = Start(new Do(wants, few: true));
        var (foe, protectedOne) = (Foe(game), Put(game, "Silver Knight", P1));
        Play(game, "Impractical Joke", "{R}", settle: false);
        if (gone) game.MoveToZone(foe, Zone.Exile);
        Settle(game);
        if (later) Next(game, P1);
        Assert.Equal((hurt, Zone.Battlefield), (Hurt(game, foe), In(game, protectedOne)));
        Cast(game, "Pyroclasm", later ? P1 : P0);
        Assert.Equal(knight, In(game, protectedOne).ToString());
    }

    [Theory]
    [InlineData("Breath Weapon", "{2}{R}", "0,0,2,2,2,2,2,2")]
    [InlineData("Roast", "{1}{R}", "0,0,5,0,0,0,0,0")]
    [InlineData("Shadowstorm", "{R}", "0,0,0,2,0,0,0,0")]
    [InlineData("Evaporate", "{2}{R}", "0,0,0,0,1,1,1,0")]
    [InlineData("Flame Sweep", "{2}{R}", "0,2,2,2,2,2,2,2")]
    [InlineData("Rough // Tumble", "{1}{R}", "0,0,2,2,2,2,2,2")]
    [InlineData("Tumble", "{5}{R}", "6,6,0,0,0,0,0,0")]
    [InlineData("Magmaquake", "{3}{R}{R}", "0,0,3,3,3,3,3,3")]
    [InlineData("Corrosive Gale", "{3}{G}", "3,3,0,0,0,0,0,0")]
    [InlineData("Delete", "{3}{R}{R}", "3,3,3,3,3,3,3,0")]
    [InlineData("Borrowing the East Wind", "{3}{G}{G}", "0,0,0,3,0,0,0,0")]
    [InlineData("Rolling Earthquake", "{3}{R}", "3,3,3,0,3,3,3,3")]
    public void Sweeps_hit_just_the_creatures_they_name(string card, string mana, string hurt)
    {
        var game = Start(new Do("Dragon|Foe|Drake", number: 3));
        ObjectId[] all =
        [
            Mine(game, "Dragon", keywords: "Flying", type: "Dragon"), Foe(game, "Drake", keywords: "Flying", type: "Dragon"), Foe(game), Mine(game, "Shade", keywords: "Shadow Horsemanship"),
            Mine(game, "White", cost: "{W}"), Foe(game, "Blue", cost: "{U}"), Foe(game, "Azorius", cost: "{W}{U}"), Put(game, Golem("Golem"), P1),
        ];
        var walker = Enter(game, "Chandra Nalaar", P1);
        if (card == "Tumble") PlayX(game, "Rough // Tumble", mana, way: x => x.Alternative == Game.BackFaceCast);
        else PlayX(game, card, mana);
        Assert.Equal((hurt, card == "Magmaquake" ? 3 : 6), (Hurt(game, all), Counters(game, walker, "loyalty")));
        Assert.Equal(card is "Delete" or "Borrowing the East Wind" or "Rolling Earthquake" ? "17:17" : "20:20", Lives(game));
    }

    [Fact]
    public void Corrosive_Gale_can_be_paid_with_life()
    {
        var game = Start();
        var flier = Foe(game, keywords: "Flying");
        PlayX(game, "Corrosive Gale", "{3}");
        Assert.Equal(("3", "18:20"), (Hurt(game, flier), Lives(game)));
    }

    [Theory]
    [InlineData(true, "3,1,0", "19:20")]
    [InlineData(false, "2,0,1", "19:20")]
    public void Hail_Storm_hits_attackers_and_your_side(bool yours, string hurt, string lives)
    {
        var game = Start();
        var (mine, other, foe) = (Mine(game), Mine(game, "Other"), Foe(game));
        if (!yours) Turn(game, P1);
        Attack(game, yours ? mine : foe);
        Play(game, "Hail Storm", "{1}{G}{G}");
        Assert.Equal((yours ? hurt : "1,1,2", lives), (Hurt(game, mine, other, foe), Lives(game)));
    }

    [Fact]
    public void Calamity_of_Cinders_spares_what_convoked_it()
    {
        var game = Start();
        var (red, mine, foe, resting) = (Mine(game, "Red", cost: "{R}"), Mine(game), Foe(game), Foe(game, "Resting"));
        game.Tap(resting);
        PlayX(game, "Calamity of Cinders", "{5}{R}");
        Assert.Equal(("0,6,6,0", true, false), (Hurt(game, red, mine, foe, resting), Tapped(game, red), Tapped(game, mine)));
    }

    [Fact]
    public void Vertigo_hurts_a_flier_and_grounds_it()
    {
        var game = Start(new Do("Foe|Flier"));
        var (foe, flier) = (Foe(game), Foe(game, "Flier", keywords: "Flying"));
        Play(game, "Vertigo", "{R}");
        Assert.Equal(("0,2", false), (Hurt(game, foe, flier), Has(game, flier, "Flying")));
        Next(game, P1);
        Assert.True(Has(game, flier, "Flying"));
    }

    [Fact]
    public void Fear_Fire_Foes_burns_one_side_past_prevention()
    {
        var game = Start(new Do("Foe"));
        var (foe, knight, mine) = (Foe(game), Put(game, "Silver Knight", P1), Mine(game));
        PlayX(game, "Fear, Fire, Foes!", "{3}{R}");
        Assert.Equal("3,1,0", Hurt(game, foe, knight, mine));
    }

    [Theory]
    [InlineData(false, "22:18")]
    [InlineData(true, "20:22")]
    public void Syphon_Soul_gains_what_was_dealt(bool prevented, string lives)
    {
        var game = Start();
        if (prevented) Put(game, "Purity", P1);
        Play(game, "Syphon Soul", "{2}{B}");
        Assert.Equal(lives, Lives(game));
    }

    [Fact]
    public void Cast_Away_Doubt_draws_two_and_burns_both()
    {
        var game = Start();
        Play(game, "Cast Away Doubt", "{2}{B}");
        Assert.Equal((2, 0, "18:18"), (Hand(game), Hand(game, P1), Lives(game)));
    }

    [Fact]
    public void Mjolnirs_Might_burns_and_lends_the_top_card_until_the_end_of_your_next_turn()
    {
        var game = Start(new Do("P1"));
        var bolt = Top(game, "Lightning Bolt");
        Play(game, "Mjölnir's Might", "{3}{R}");
        Assert.Equal(("20:16", Zone.Exile, true), (Lives(game), In(game, bolt), CanCast(game, bolt)));
        Next(game, P1);
        Next(game, P0);
        Assert.True(CanCast(game, bolt));
        Next(game, P1);
        Assert.False(CanCast(game, bolt));
    }

    [Fact]
    public void Hour_of_Devastation_strips_indestructible_and_spares_Bolas()
    {
        var game = Start();
        var (hard, sturdy) = (Put(game, Body("Hard", keywords: "Indestructible", toughness: 5), P1), Mine(game, keywords: "Indestructible"));
        var (chandra, bolas) = (Enter(game, "Chandra Nalaar", P1), Enter(game, "Nicol Bolas, Planeswalker"));
        Play(game, "Hour of Devastation", "{3}{R}{R}");
        Assert.Equal(("Graveyard,5", false, 1, 5), (Hurt(game, hard, sturdy), Has(game, sturdy, "Indestructible"), Counters(game, chandra, "loyalty"), Counters(game, bolas, "loyalty")));
        Next(game, P1);
        Assert.True(Has(game, sturdy, "Indestructible"));
    }

    [Fact]
    public void Homing_Lightning_hits_the_target_and_its_namesakes()
    {
        var game = Start(new Do("Foe"));
        var (foe, veiled, mine, other) = (Foe(game), Foe(game, keywords: "Hexproof"), Mine(game, "Foe"), Foe(game, "Other"));
        Play(game, "Homing Lightning", "{2}{R}{R}");
        Assert.Equal("4,4,4,0", Hurt(game, foe, veiled, mine, other));
    }

    [Fact]
    public void Warpath_hits_blockers_and_the_blocked()
    {
        var game = Start();
        var (a, b, foe, idle) = (Mine(game, "A"), Mine(game, "B"), Foe(game), Foe(game, "Idle"));
        Attack(game, a, b);
        Block(game, (foe, a));
        Play(game, "Warpath", "{3}{R}");
        Assert.Equal("3,0,3,0", Hurt(game, a, b, foe, idle));
    }

    [Theory]
    [InlineData(true, "{G}", "Foe", "6", 6)]
    [InlineData(false, "{2}{G}", "Foe", "6", 6)]
    [InlineData(false, "{2}{G}", "Chandra Nalaar", "0", 0)]
    public void Animists_Might_doubles_the_power_and_is_cheap_for_a_legend(bool legend, string mana, string wants, string hurt, int loyalty)
    {
        var game = Start(new Picks("Mine;Mine|" + wants));
        Put(game, Body("Mine", 3) with { Supertypes = legend ? ["Legendary"] : [] }, P0);
        Put(game, Body("Theirs") with { Supertypes = ["Legendary"] }, P1);
        var (foe, walker) = (Foe(game), Enter(game, "Chandra Nalaar", P1));
        Play(game, "Animist's Might", mana);
        Assert.Equal((hurt, loyalty), (Hurt(game, foe), Counters(game, walker, "loyalty")));
    }

    [Theory]
    [InlineData(2, "{G}")]
    [InlineData(1, "{2}{G}")]
    public void Punishing_Punch_is_cheap_with_two_creature_cards_in_the_graveyard(int graves, string mana)
    {
        var game = Start(new Picks("Mine;Mine|Foe"));
        Mine(game, power: 3);
        var foe = Foe(game);
        PutMany(game, graves, Bear, P0, Zone.Graveyard);
        PutMany(game, 1, Named("Opt"), P0, Zone.Graveyard);
        PutMany(game, 2, Bear, P1, Zone.Graveyard);
        Play(game, "Punishing Punch", mana);
        Assert.Equal("6", Hurt(game, foe));
    }

    [Fact]
    public void Chaotic_Backlash_counts_white_and_blue_permanents_once_each()
    {
        var game = Start(new Do("P1"));
        Foe(game, cost: "{W}");
        Foe(game, cost: "{W}{U}");
        Foe(game);
        Rock(game, P1, "Aura", "{U}", "Enchantment");
        Mine(game, cost: "{W}");
        Play(game, "Chaotic Backlash", "{4}{R}");
        Assert.Equal("20:14", Lives(game));
    }

    [Theory]
    [InlineData("Cleric|Cleric Wizard|Cleric", 4)]
    [InlineData("Cleric|Rogue|Warrior|Wizard|Rogue|Bear", 8)]
    [InlineData("Cleric Wizard", 2)]
    [InlineData("Bear", 0)]
    public void Practiced_Tactics_deals_twice_the_party(string types, int damage)
    {
        var game = Start(new Do("Idle|Foe"));
        var (foe, idle) = (Foe(game, type: "Warrior"), Foe(game, "Idle", type: "Rogue"));
        foreach (var type in types.Split('|')) Put(game, Body(type) with { Subtypes = [.. type.Split(' ')] }, P0);
        Turn(game, P1);
        Attack(game, foe);
        Play(game, "Practiced Tactics", "{W}");
        Assert.Equal($"{damage},0", Hurt(game, foe, idle));
    }

    [Fact]
    public void Let_the_Galaxy_Burn_cascades_and_spares_what_entered_this_turn()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        Turn(game, P1);
        Turn(game, P0);
        var late = Foe(game, "Late");
        var seven = Top(game, Body("Seven", cost: "{7}"));
        var eight = Top(game, Body("Eight", cost: "{8}"));
        var forest = Top(game, "Forest");
        PlayX(game, "Let the Galaxy Burn", "{7}{R}");
        Assert.Equal("4,4,0,0", Hurt(game, mine, foe, late, seven));
        Assert.Equal([eight, forest], game.P0().Library.TakeLast(2).OrderBy(x => x.Value));
    }

    [Theory]
    [InlineData(2, "Foe|Chandra Nalaar", "5,0", 1)]
    [InlineData(2, "Foe", "5,0", 6)]
    [InlineData(1, "Foe|Other", "3,0", 6)]
    [InlineData(0, "Foe", "0,0", 6)]
    public void Nahiris_Wrath_deals_the_discarded_mana_values_to_up_to_x(int x, string wants, string hurt, int loyalty)
    {
        var game = Start(new Do("Three|Two|" + wants, number: x, few: true));
        var (foe, other, walker) = (Foe(game), Foe(game, "Other"), Enter(game, "Chandra Nalaar", P1));
        foreach (var (name, cost) in new[] { ("Two", "{2}"), ("Three", "{3}"), ("Keep", "{4}") }) Put(game, Thing(name, cost, "Artifact"), P0, Zone.Hand);
        Play(game, "Nahiri's Wrath", "{2}{R}");
        Assert.Equal((hurt, loyalty, 3 - x), (Hurt(game, foe, other), Counters(game, walker, "loyalty"), Hand(game)));
    }

    [Theory]
    [InlineData(2, "2,0", "20:18")]
    [InlineData(1, "1,0", "20:20")]
    [InlineData(0, "0,0", "20:20")]
    public void Firestorm_deals_x_to_x_targets_for_x_cards(int x, string hurt, string lives)
    {
        var game = Start(new Do("Foe|P1|Other", number: x));
        var (foe, other) = (Foe(game), Foe(game, "Other"));
        PutMany(game, 3, Bear, P0, Zone.Hand);
        Play(game, "Firestorm", "{R}");
        Assert.Equal((hurt, lives, 3 - x), (Hurt(game, foe, other), Lives(game), Hand(game)));
    }

    [Theory]
    [InlineData("P0;Foe", 2, 3, 0, "2")]
    [InlineData("P1; ", 2, 1, 2, "0")]
    public void Channeled_Force_has_a_player_draw_x_and_deals_x(string wants, int x, int hand, int theirs, string hurt)
    {
        var game = Start(new Picks(wants + ";Test Bear", number: x));
        var foe = Foe(game);
        PutMany(game, 3, Bear, P0, Zone.Hand);
        Play(game, "Channeled Force", "{2}{U}{R}");
        Assert.Equal((hand, theirs, hurt), (Hand(game), Hand(game, P1), Hurt(game, foe)));
    }

    [Fact]
    public void Sudden_Demise_hits_the_creatures_of_a_color()
    {
        var game = Start(new Do(says: "Blue"));
        var (blue, both, green) = (Mine(game, cost: "{U}"), Foe(game, cost: "{U}{G}"), Foe(game));
        PlayX(game, "Sudden Demise", "{3}{R}");
        Assert.Equal("3,3,0", Hurt(game, blue, both, green));
    }

    [Theory]
    [InlineData(2, "2,2", "18:18")]
    [InlineData(0, "0,0", "20:20")]
    public void Sickening_Dreams_hits_everything_for_the_cards_discarded(int x, string hurt, string lives)
    {
        var game = Start(new Do(number: x));
        var (mine, foe) = (Mine(game), Foe(game));
        PutMany(game, 3, Bear, P0, Zone.Hand);
        Play(game, "Sickening Dreams", "{1}{B}");
        Assert.Equal((hurt, lives, 3 - x), (Hurt(game, mine, foe), Lives(game), Hand(game)));
    }

    [Fact]
    public void Sudden_Disappearance_returns_the_cards_to_their_owners_at_the_end_step()
    {
        var game = Start(new Do("P1"));
        var (foe, rock, plains, mine) = (Foe(game), Rock(game, P1), Put(game, "Plains", P1), Mine(game));
        var (stolen, token) = (Stolen(game, Body("Stolen")), Put(game, Token("Token"), P1));
        Play(game, "Sudden Disappearance", "{5}{W}");
        Assert.Equal(("Exile,Exile,Battlefield,Battlefield,Exile", 0), (Zones(game, foe, rock, plains, mine, stolen), Tokens(game, P1).Count));
        Begin(game, Step.End);
        Assert.Equal(("Battlefield,Battlefield,Battlefield", 0, P1, P0), (Zones(game, foe, rock, stolen), Tokens(game, P1).Count, Whose(game, foe), Whose(game, stolen)));
    }

    [Fact]
    public void Storm_Kings_Thunder_copies_the_next_instant_x_times_for_new_targets()
    {
        var game = Start(new Picks("P1;Foe;P1;P1"));
        var foe = Foe(game);
        PlayX(game, "Storm King's Thunder", "{2}{R}{R}{R}");
        Cast(game, Creature("Late"));
        Cast(game, "Lightning Bolt");
        Assert.Equal(("3", 14), (Hurt(game, foe), Life(game, P1)));
        Cast(game, "Lightning Bolt");
        Assert.Equal(("3", 11), (Hurt(game, foe), Life(game, P1)));
    }

    [Fact]
    public void Storm_Kings_Thunder_waits_only_this_turn()
    {
        var game = Start(new Do("P1"));
        PlayX(game, "Storm King's Thunder", "{2}{R}{R}{R}");
        Next(game, P1);
        Cast(game, "Lightning Bolt");
        Assert.Equal(17, Life(game, P1));
    }

    [Theory]
    [InlineData(1, 4, 1)]
    [InlineData(-1, 2, 0)]
    public void Ideas_Unbound_takes_three_back_at_the_end_step(int held, int hand, int left)
    {
        var game = Start();
        PutMany(game, held, Bear, P0, Zone.Hand);
        Play(game, "Ideas Unbound", "{U}{U}");
        if (held < 0) game.MoveToZone(game.P0().Hand[0], Zone.Graveyard);
        Assert.Equal(hand, Hand(game));
        Begin(game, Step.End);
        Assert.Equal(left, Hand(game));
        PutMany(game, 3, Bear, P0, Zone.Hand);
        Next(game, P1);
        Begin(game, Step.End, P1);
        Assert.Equal(left + 3, Hand(game));
    }

    [Theory]
    [InlineData(false, "{U}{R}", "True,False,False")]
    [InlineData(true, "{3}{U}{U}{R}{R}", "True,True,False")]
    public void Corporeal_Projection_gives_myriad_to_one_or_overloaded_to_all_yours(bool overload, string mana, string myriad)
    {
        var game = Start(new Do("Mine"));
        var (mine, other, foe) = (Mine(game), Mine(game, "Other"), Foe(game));
        string Having() => string.Join(",", new[] { mine, other, foe }.Select(x => Has(game, x, "Myriad")));
        PlayX(game, "Corporeal Projection", mana, way: x => x.Alternative == -1 != overload);
        Assert.Equal(myriad, Having());
        Fight(game, [mine]);
        Assert.Equal((0, 18), (Tokens(game).Count, Life(game, P1)));
        Next(game, P1);
        Assert.Equal("False,False,False", Having());
    }

    [Fact]
    public void Mordor_on_the_March_storms_out_hasty_copies_for_the_turn()
    {
        var game = Start(new Do("One|Two|Three"));
        var dead = new[] { "One", "Two", "Three", "Four" }.Select(x => Put(game, Creature(x), P0, Zone.Graveyard)).ToArray();
        Cast(game, "Reach Through Mists");
        Cast(game, "Reach Through Mists", P1);
        Play(game, "Mordor on the March", "{3}{B}{R}");
        Assert.Equal("Exile,Exile,Exile,Graveyard", Zones(game, dead));
        Assert.Equal(["One True", "Three True", "Two True"], Tokens(game).Select(x => $"{x.Card.Name} {Has(game, x.Id, "Haste")}").Order());
        Begin(game, Step.End);
        Assert.Empty(Tokens(game));
    }

    [Fact]
    public void Waylay_makes_Knights_that_last_until_the_cleanup()
    {
        var game = Start();
        Play(game, "Waylay", "{2}{W}");
        Assert.Equal(Enumerable.Repeat("2/2 White Creature Knight", 3), Tokens(game).Select(x => Looks(game, x.Id)));
        Begin(game, Step.End);
        Assert.Equal(3, Tokens(game).Count);
        Combat(game, Step.Cleanup, []);
        Assert.Empty(Tokens(game));
    }

    [Fact]
    public void Hungry_for_More_makes_a_Vampire_for_the_turn_twice()
    {
        var game = Start();
        var hungry = Play(game, "Hungry for More", "{B}{R}");
        var token = Tokens(game).Single().Id;
        Assert.Equal(("3/1 Black Red Creature Vampire", true, true, true), (Looks(game, token), Has(game, token, "Trample"), Has(game, token, "Lifelink"), Has(game, token, "Haste")));
        Begin(game, Step.End);
        Assert.Empty(Tokens(game));
        Assert.Contains(game.Log, x => x is Sacrificed);
        Turn(game, P1);
        Turn(game, P0);
        Again(game, hungry, "{1}{B}{R}");
        Assert.Single(Tokens(game));
        Begin(game, Step.End);
        Assert.Empty(Tokens(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Cauldron_Dance_borrows_one_from_the_graveyard_and_one_from_the_hand(bool yes)
    {
        var game = Start(new Do("Dead|Held", yes: yes));
        var (dead, held) = (Put(game, Creature("Dead"), P0, Zone.Graveyard), Put(game, Creature("Held"), P0, Zone.Hand));
        var card = Put(game, "Cauldron Dance", P0, Zone.Hand);
        Assert.False(CanCast(game, card));
        game.MoveToZone(card, Zone.Exile);
        Begin(game, Step.BeginCombat);
        Play(game, "Cauldron Dance", "{4}{B}{R}");
        Assert.Equal(yes ? "Battlefield,Battlefield" : "Battlefield,Hand", Zones(game, dead, held));
        Assert.Equal((true, yes), (Has(game, dead, "Haste"), Has(game, held, "Haste")));
        Begin(game, Step.End);
        Assert.Equal(yes ? "Hand,Graveyard" : "Hand,Hand", Zones(game, dead, held));
    }

    [Theory]
    [InlineData("Rock|Aura", "Graveyard,Graveyard,0")]
    [InlineData("Aura", "0,Graveyard,0")]
    public void Force_of_Vigor_destroys_up_to_two_free_for_a_green_card_in_their_turn(string wants, string zones)
    {
        var game = Start(new Picks(wants + ";Green"));
        var (rock, aura, foe) = (Rock(game, P1), Rock(game, P1, "Aura", "{W}", "Enchantment"), Foe(game));
        var red = Put(game, Creature("Red", cost: "{R}"), P0, Zone.Hand);
        var held = Put(game, "Force of Vigor", P0, Zone.Hand);
        var green = Put(game, Creature("Green"), P0, Zone.Hand);
        Assert.Empty(Ways(game, held, ""));
        Turn(game, P1);
        game.MoveToZone(green, Zone.Exile);
        Assert.Empty(Ways(game, held, ""));
        green = Put(game, Creature("Green"), P0, Zone.Hand);
        game.MoveToZone(held, Zone.Exile);
        PlayX(game, "Force of Vigor", "", way: x => x.Alternative != -1);
        Assert.Equal((zones, "Exile,Hand"), (Hurt(game, rock, aura, foe), Zones(game, green, red)));
    }

    [Fact]
    public void Force_of_Vigor_can_be_paid_for()
    {
        var game = Start(new Do("Rock"));
        var rock = Rock(game, P1);
        Play(game, "Force of Vigor", "{2}{G}{G}");
        Assert.Equal(Zone.Graveyard, In(game, rock));
    }

    [Fact]
    public void Reckless_Spite_destroys_two_nonblack_creatures_for_five_life()
    {
        var game = Start(new Do("Black|A|B|C"));
        var black = Foe(game, "Black", cost: "{B}");
        var a = Foe(game, "A");
        var held = Put(game, "Reckless Spite", P0, Zone.Hand);
        Assert.False(CanCast(game, held));
        var (b, c) = (Foe(game, "B"), Foe(game, "C"));
        Play(game, "Reckless Spite", "{1}{B}{B}");
        Assert.Equal(("0,Graveyard,Graveyard,0", "15:20"), (Hurt(game, black, a, b, c), Lives(game)));
    }

    [Theory]
    [InlineData(9, "6")]
    [InlineData(2, "Graveyard")]
    public void Light_of_Judgment_breaks_one_Equipment_on_its_target(int toughness, string hurt)
    {
        var game = Start(new Do("Foe|Loose|Short Sword"));
        var (foe, mine) = (Foe(game, toughness: toughness), Mine(game));
        var (one, two, other) = (Wear(game, "Short Sword", foe, P1), Wear(game, "Bonesplitter", foe, P1), Wear(game, "Short Sword", mine, P0));
        Play(game, "Light of Judgment", "{4}{R}");
        Assert.Equal((hurt, "Graveyard,Battlefield,Battlefield"), (Hurt(game, foe), Zones(game, one, two, other)));
    }

    [Fact]
    public void Avalanche_destroys_x_snow_lands()
    {
        var game = Start(new Do("Plains|Snow-Covered Forest"));
        PutMany(game, 3, Named("Snow-Covered Forest"), P1);
        Put(game, "Plains", P1);
        PlayX(game, "Avalanche", "{4}{R}{R}");
        Assert.Equal((1, 1), (On(game, "Snow-Covered Forest", P1), On(game, "Plains", P1)));
    }

    [Fact]
    public void Swift_Demise_finishes_the_damaged_of_the_other_side()
    {
        var game = Start(new Do("Foe"));
        var (foe, hurt, whole, mine) = (Foe(game), Foe(game, "Hurt"), Foe(game, "Whole"), Mine(game));
        Hit(game, mine, hurt, 1);
        Hit(game, foe, mine, 1);
        Play(game, "Swift Demise", "{2}{B}");
        Assert.Equal("Graveyard,Graveyard,0,1", Hurt(game, foe, hurt, whole, mine));
    }

    [Fact]
    public void Return_of_the_Nightstalkers_raises_yours_and_destroys_your_Swamps()
    {
        var game = Start();
        var (panther, ghoul, bear, theirs) = (Put(game, "Urborg Panther", P0, Zone.Graveyard), Put(game, "Abyssal Nightstalker", P0, Zone.Graveyard), Put(game, Bear, P0, Zone.Graveyard), Put(game, "Urborg Panther", P1, Zone.Graveyard));
        ObjectId[] lands = [Put(game, "Swamp"), Put(game, "Overgrown Tomb"), Put(game, "Forest"), Put(game, "Swamp", P1)];
        foreach (var land in lands) game.Tap(land);
        Play(game, "Return of the Nightstalkers", "{5}{B}{B}");
        Assert.Equal(("Battlefield,Battlefield,Graveyard,Graveyard", "Graveyard,Graveyard,Battlefield,Battlefield"), (Zones(game, panther, ghoul, bear, theirs), Zones(game, lands)));
        Assert.Equal(P0, Whose(game, panther));
    }

    [Theory]
    [InlineData("Ruinous Ultimatum", "{R}{R}{W}{W}{W}{B}{B}", "Graveyard,Graveyard,Graveyard,Battlefield,Battlefield,Battlefield", 0)]
    [InlineData("Pest Control", "{W}{B}", "Battlefield,Graveyard,Battlefield,Battlefield,Graveyard,Battlefield", 0)]
    [InlineData("Gaze of Granite", "{2}{B}{B}{G}", "Graveyard,Graveyard,Battlefield,Battlefield,Graveyard,Graveyard", 0)]
    public void Ruinous_Ultimatum_Pest_Control_and_Gaze_of_Granite_leave_lands_and_whats_beyond_them(string card, string mana, string zones, int tokens)
    {
        var game = Start();
        ObjectId[] all = [Foe(game), Rock(game, P1, cost: "{1}"), Rock(game, P1, cost: "{3}"), Put(game, "Plains", P1), Rock(game, P0, cost: "{1}"), Mine(game)];
        Put(game, Token("Token") with { ManaCost = ManaCost.Free }, P1);
        PlayX(game, card, mana);
        Assert.Equal((zones, tokens), (Zones(game, all), Tokens(game, P1).Count));
    }

    [Fact]
    public void Pest_Control_cycles()
    {
        var game = Start();
        var held = Put(game, "Pest Control", P0, Zone.Hand);
        Pay(game, held, "{2}");
        Assert.Equal((Zone.Graveyard, 1), (In(game, held), Hand(game)));
    }

    [Theory]
    [InlineData("Agony Warp", "A;B", "-1/9", "2/6")]
    [InlineData("Agony Warp", "A;A", "-1/6", "2/9")]
    [InlineData("Martial Glory", "A;B", "5/9", "2/12")]
    public void Two_lines_that_each_say_target_have_a_target_each(string card, string wants, string a, string b)
    {
        var game = Start(new Picks(wants));
        var (one, two) = (Foe(game, "A"), Foe(game, "B"));
        Cast(game, card);
        Assert.Equal((a, b), (PT(game, one), PT(game, two)));
    }

    [Fact]
    public void Flare_still_draws_though_what_it_burned_is_gone()
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe", 1, 1), P1);
        Cast(game, "Flare");
        Assert.Equal((Zone.Graveyard, 0), (In(game, foe), Hand(game)));
        Next(game, P1, Step.Upkeep);
        Assert.Equal(1, Hand(game));
    }

    [Fact]
    public void Nostalgic_Dreams_returns_as_many_as_were_discarded()
    {
        var game = Start(new Do("One|Two|Three|Held", number: 2));
        var dead = new[] { "One", "Two", "Three" }.Select(x => Put(game, Creature(x), P0, Zone.Graveyard)).ToArray();
        PutMany(game, 2, Creature("Held"), P0, Zone.Hand);
        Cast(game, "Nostalgic Dreams");
        Assert.Equal("Hand,Hand,Graveyard", Zones(game, dead));
    }

    [Fact]
    public void Deadly_Tempest_counts_a_stolen_creature_for_who_controlled_it()
    {
        var game = Start();
        Stolen(game, Creature("Stolen"));
        Foe(game);
        Cast(game, "Deadly Tempest");
        Assert.Equal("20:18", Lives(game));
    }

    [Fact]
    public void Obliterating_Bolt_exiles_a_planeswalker()
    {
        var game = Start(new Do("Chandra Nalaar"));
        var walker = Enter(game, "Chandra Nalaar", P1);
        game.Emit(new CountersChanged(walker, "loyalty", -3));
        Cast(game, "Obliterating Bolt");
        Assert.Equal(Zone.Exile, In(game, walker));
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    public void Mutiny_needs_two_creatures_of_one_opponent(int foes, bool offered)
    {
        var game = Start();
        Mine(game);
        PutMany(game, foes, Body("Foe"), P1);
        Assert.Equal(offered, Ways(game, Put(game, "Mutiny", P0, Zone.Hand), "{R}").Count > 0);
    }

    [Fact]
    public void Aurelias_Fury_taps_only_what_it_damaged()
    {
        var game = Start(new Picks("Foe|Cho-Manno, Revolutionary", shares: [1, 1]));
        var (foe, manno) = (Foe(game), Put(game, "Cho-Manno, Revolutionary", P1));
        PlayX(game, "Aurelia's Fury", "{2}{R}{W}");
        Assert.Equal(("1,0", true, false), (Hurt(game, foe, manno), game.State.Object(foe).Tapped, game.State.Object(manno).Tapped));
    }
}
