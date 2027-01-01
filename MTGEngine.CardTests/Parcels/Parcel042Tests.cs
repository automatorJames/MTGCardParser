using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 042: spells that count power, lands and the dead, look for cards and cast them for nothing, compel blocks, and prevent combat damage.</summary>
public sealed class Parcel042Tests : CardPlay
{
    /// <summary>
    /// Answers each choice of targets with a list of its own ("A;B|C") and each named choice with the next of <paramref name="says"/> it offers, the last ones
    /// from then on; takes no more than is named ("Nothing": and says no to all), and keeps what was asked.
    /// </summary>
    sealed class Picks(string wants = "", string says = "", string no = null, int? number = null, bool yes = true, params int[] shares) : IDecisionMaker
    {
        readonly Queue<string> _wants = new(wants.Split(';'));
        readonly Queue<string> _says = new(says.Split(';'));
        readonly Queue<int> _shares = new(shares);

        public Do Rest { get; } = new(wants.Split(';')[^1], no, number, says.Split(';')[^1], yes && wants != "Nothing", few: true);

        public List<Decision> Asked { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Asked.Add(decision);
            switch (decision)
            {
                case ChooseTargets when _wants.Count > 0:
                    return new Do(_wants.Dequeue(), few: true).Decide(state, decision);
                case ChooseNumber divided when divided.Prompt.StartsWith("Divide") && _shares.Count > 0:
                    return new(Number: _shares.Dequeue());
                case ChooseOne one when _says.Count > 0 && one.Options.Any(x => x.Contains(_says.Peek(), StringComparison.OrdinalIgnoreCase)):
                    return new Do(says: _says.Dequeue()).Decide(state, decision);
                default:
                    return Rest.Decide(state, decision);
            }
        }
    }

    static Game Start(Picks first = null, Picks second = null)
    {
        first ??= new Picks();
        second ??= new Picks();
        var game = CardPlay.Start((IDecisionMaker)first, second);
        _agents.AddOrUpdate(game, [first.Rest, second.Rest]);
        return game;
    }

    static CardDefinition Body(string name, int power = 2, string keywords = "", string type = "Bear", string cost = "{1}{G}", int toughness = 9) =>
        Creature(name, power, toughness, type, cost) with { Keywords = [.. keywords.Split(' ', StringSplitOptions.RemoveEmptyEntries)], Subtypes = [.. type.Split(' ')] };

    static ObjectId Mine(Game game, string name = "Mine", int power = 2, string keywords = "", string type = "Bear", string cost = "{1}{G}", int toughness = 9) =>
        Put(game, Body(name, power, keywords, type, cost, toughness), P0);

    static ObjectId Foe(Game game, string name = "Foe", int power = 2, string keywords = "", string type = "Bear", string cost = "{1}{G}", int toughness = 9) =>
        Put(game, Body(name, power, keywords, type, cost, toughness), P1);

    static ObjectId Rock(Game game, PlayerId of, string name = "Rock", string cost = "{2}", string types = "Artifact") => Put(game, Thing(name, cost, types.Split(' ')), of);

    static ObjectId[] PutAll(Game game, PlayerId of, Zone zone, params string[] names) => [.. names.Select(x => Put(game, x, of, zone))];

    /// <summary>Puts cards on top of a library, the first of them on top.</summary>
    static ObjectId[] Stack(Game game, PlayerId of, params CardDefinition[] cards) => [.. cards.Reverse().Select(x => Top(game, x, of)).ToList().AsEnumerable().Reverse()];

    static ObjectId[] Stack(Game game, PlayerId of, params string[] names) => Stack(game, of, [.. names.Select(Named)]);

    /// <summary>Another card of this player's, outside the game.</summary>
    static ObjectId Outside(Game game, string name, PlayerId? of = null)
    {
        var id = new ObjectId(GameState.OutsideIds + game.State.OutsideOf(P0).Count() + game.State.OutsideOf(P1).Count());
        game.Emit(new ObjectCreated(new GameObject(id, Named(name), of ?? P0, of ?? P0, Zone.Outside)));
        return id;
    }

    static ObjectId Bottom(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Library[^1];

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    /// <summary>The damage on each, or where it is if not on the battlefield.</summary>
    static string Hurt(Game game, params ObjectId[] ids) => string.Join(",", ids.Select(x => In(game, x) == Zone.Battlefield ? Damage(game, x).ToString() : In(game, x).ToString()));

    static string Lives(Game game) => $"{Life(game)}:{Life(game, P1)}";

    static string Hands(Game game) => $"{Hand(game)}:{Hand(game, P1)}";

    static void SetLife(Game game, int life, PlayerId? of = null) => game.Emit(new LifeChanged(of ?? P0, life - Life(game, of), "set"));

    static PlayerId Whose(Game game, ObjectId id) => game.State.Object(id).Controller;

    static int Graves(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Graveyard.Count;

    static string Looks(Game game, IEnumerable<GameObject> all) => string.Join("; ", all.Select(x => Looks(game, x.Id)).GroupBy(x => x).Select(x => $"{x.Count()} {x.Key}"));

    /// <summary>The cards a player was shown (or all were, if revealed), by name.</summary>
    static string Shown(Game game, PlayerId? to) => string.Join(",", game.Log.OfType<Revealed>().Where(x => x.To == to).SelectMany(x => x.Objects).Distinct().Select(x => game.State.Object(x).Card.Name).Order());

    static List<CastSpell> Ways(Game game, ObjectId card, string mana, PlayerId? by = null)
    {
        Pool(game, mana, by);
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).OfType<CastSpell>().Where(x => x.Card == card).ToList();
    }

    /// <summary>Casts with exactly this mana, all of which must be spent: for costs with {X}, the most it can be.</summary>
    static ObjectId PlayX(Game game, string name, string mana, bool settle = true)
    {
        var card = Put(game, name, P0, Zone.Hand);
        game.Take(Ways(game, card, mana).First(x => x.Alternative == -1), P0);
        Assert.Equal(0, game.P0().Pool.Total);
        if (settle)
            Settle(game);
        return card;
    }

    /// <summary>Casts a card where it lies another way ("with flashback") for exactly this mana, and not for less.</summary>
    static void As(Game game, ObjectId card, string how, string mana, bool settle = true)
    {
        foreach (var less in TooLittle(mana))
            Assert.DoesNotContain(Ways(game, card, less), x => Game.AlternativeName(x.Alternative) == how);
        var way = Ways(game, card, mana).FirstOrDefault(x => Game.AlternativeName(x.Alternative) == how);
        Assert.True(way is not null, $"not offered {how}");
        game.Take(way, P0);
        Assert.Equal(0, game.P0().Pool.Total);
        if (settle)
            Settle(game);
    }

    static void Again(Game game, ObjectId card, string mana)
    {
        Assert.Equal(Zone.Graveyard, In(game, card));
        As(game, card, "with flashback", mana);
        Assert.Equal(Zone.Exile, In(game, card));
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

    /// <summary>The opponent casts a spell and it waits on the stack, their pool empty.</summary>
    static ObjectId Theirs(Game game, string card)
    {
        var id = Cast(game, card, P1, settle: false);
        Pool(game, "", P1);
        return id;
    }

    /// <summary>Which of them block, and whom, when the defending player would like to do just this.</summary>
    static string Blocks(Game game, ObjectId[] attackers, params (ObjectId Blocker, ObjectId Attacker)[] blocks)
    {
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers })
            Combat(game, step, attackers, blocks);
        return string.Join(",", from blocker in game.State.Battlefield from attacker in attackers where blocker.Blocks(attacker) select $"{blocker.Card.Name}>{game.State.Object(attacker).Card.Name}");
    }

    [Theory]
    [InlineData(3, "1 3/3 Green Creature Ooze")]
    [InlineData(-1, "")]
    public void Miming_Slime_makes_an_Ooze_as_large_as_your_greatest_power(int power, string made)
    {
        var game = Start();
        Foe(game, power: 7);
        if (power >= 0) (_, _) = (Mine(game, power: 1), Mine(game, power: power));
        Play(game, "Miming Slime", "{2}{G}");
        Mine(game, power: 8);
        Assert.Equal(made, Looks(game, Tokens(game)));
    }

    [Theory]
    [InlineData(3, "3 1/1 Green Creature Saproling")]
    [InlineData(0, "")]
    public void Fungal_Sprouting_makes_as_many_Saprolings_as_your_greatest_power(int power, string made)
    {
        var game = Start();
        (_, _, _) = (Foe(game, power: 7), Mine(game, power: 0), Mine(game, power: power));
        Play(game, "Fungal Sprouting", "{3}{G}");
        Assert.Equal((made, 0), (Looks(game, Tokens(game)), Tokens(game, P1).Count));
    }

    [Theory]
    [InlineData(false, "1,3,0")]
    [InlineData(true, "1,3,0")]
    public void Monstrous_Onslaught_divides_the_greatest_power_as_it_is_cast(bool gone, string hurt)
    {
        var game = Start(new Picks("One|Two", shares: [1, 3]));
        var (mine, one, two, three) = (Mine(game, power: 4), Foe(game, "One"), Foe(game, "Two", 6), Foe(game, "Three"));
        Play(game, "Monstrous Onslaught", "{3}{G}{G}", settle: false);
        if (gone) game.MoveToZone(mine, Zone.Hand);
        Settle(game);
        Assert.Equal(hurt, Hurt(game, one, two, three));
    }

    [Fact]
    public void Monstrous_Onslaught_has_no_more_targets_than_damage()
    {
        var game = Start(new Picks("One|Two|Three"));
        Mine(game);
        ObjectId[] foes = [Foe(game, "One"), Foe(game, "Two"), Foe(game, "Three")];
        Play(game, "Monstrous Onslaught", "{3}{G}{G}");
        Assert.Equal("1,1,0", Hurt(game, foes));
    }

    [Fact]
    public void Overwhelming_Stampede_gives_your_creatures_trample_and_the_greatest_power_this_turn()
    {
        var game = Start();
        var (big, small, foe) = (Mine(game, power: 3), Mine(game, power: 1), Foe(game, power: 8));
        Play(game, "Overwhelming Stampede", "{3}{G}{G}");
        var late = Mine(game, power: 1);
        Assert.Equal(("6/12", "4/12", "8/9", "1/9"), (PT(game, big), PT(game, small), PT(game, foe), PT(game, late)));
        Assert.Equal((true, true, false, false), (Has(game, big, "Trample"), Has(game, small, "Trample"), Has(game, foe, "Trample"), Has(game, late, "Trample")));
        Turn(game, P1);
        Assert.Equal(("3/9", false), (PT(game, big), Has(game, big, "Trample")));
    }

    [Theory]
    [InlineData(3, 3)]
    [InlineData(0, 0)]
    public void Traverse_the_Outlands_finds_up_to_as_many_basic_lands_as_your_greatest_power(int power, int found)
    {
        var game = Start(new Picks("Karplusan Forest|Forest"));
        (_, _) = (Mine(game, power: power), Foe(game, power: 7));
        var pain = Top(game, "Karplusan Forest");
        Play(game, "Traverse the Outlands", "{4}{G}");
        var lands = game.State.Battlefield.Where(x => x.Card.IsLand).ToList();
        Assert.Equal((found, Zone.Library), (lands.Count, In(game, pain)));
        Assert.All(lands, x => Assert.True(x.Tapped));
    }

    [Theory]
    [InlineData("P1", 3, "23:17")]
    [InlineData("P0", 3, "20:20")]
    [InlineData("P1", -1, "20:20")]
    public void Essence_Harvest_drains_by_your_greatest_power(string wants, int power, string lives)
    {
        var game = Start(new Picks(wants));
        Foe(game, power: 7);
        if (power >= 0) (_, _) = (Mine(game, power: power), Mine(game, power: 1));
        Play(game, "Essence Harvest", "{2}{B}");
        Assert.Equal(lives, Lives(game));
    }

    [Theory]
    [InlineData(2, "{2}", true, 17)]
    [InlineData(2, "{1}", true, 20)]
    [InlineData(2, "{2}", false, 20)]
    [InlineData(-1, "", true, 17)]
    public void Spell_Rupture_asks_for_your_greatest_power(int power, string pool, bool pays, int life)
    {
        var game = Start(new Picks("Lightning Bolt"), new Picks("P0", yes: pays));
        Foe(game, power: 7);
        if (power >= 0) (_, _) = (Mine(game, power: power), Mine(game, power: 1));
        Theirs(game, "Lightning Bolt");
        Pool(game, pool, P1);
        Play(game, "Spell Rupture", "{1}{U}");
        Assert.Equal((life, 0), (Life(game), pays && life == 17 ? game.P1().Pool.Total : 0));
    }

    [Fact]
    public void Storm_Herd_makes_a_Pegasus_for_each_of_your_life()
    {
        var game = Start();
        SetLife(game, 7);
        Play(game, "Storm Herd", "{8}{W}{W}");
        Assert.Equal("7 1/1 White Creature Pegasus", Looks(game, Tokens(game)));
        Assert.All(Tokens(game), x => Assert.True(Has(game, x.Id, "Flying")));
    }

    [Fact]
    public void Hapatos_Might_gives_zero_to_six_at_random_until_the_turn_ends()
    {
        var game = Start(new Picks("Mine"));
        var (mine, foe) = (Mine(game, power: 0), Foe(game));
        List<int> gains = [];
        for (var i = 0; i < 80; i++)
        {
            var before = Now(game, mine).Power;
            Play(game, "Hapato's Might", "{2}{B}");
            gains.Add(Now(game, mine).Power - before);
        }
        Assert.Equal([0, 1, 2, 3, 4, 5, 6], gains.Distinct().Order());
        Assert.Equal((9, "2/9"), (Now(game, mine).Toughness, PT(game, foe)));
        Turn(game, P1);
        Assert.Equal("0/9", PT(game, mine));
    }

    [Fact]
    public void Sajis_Torrent_taps_zero_to_five_creatures_you_choose_at_random()
    {
        var game = Start(new Picks("Foe"));
        var mine = Mine(game);
        ObjectId[] foes = [.. Enumerable.Range(0, 6).Select(_ => Foe(game))];
        List<int> taps = [];
        for (var i = 0; i < 80; i++)
        {
            Play(game, "Saji's Torrent", "{1}{U}");
            taps.Add(foes.Count(x => Tapped(game, x)));
            Assert.False(Tapped(game, mine));
            foreach (var foe in foes) game.Emit(new Untapped(foe));
        }
        Assert.Equal([0, 1, 2, 3, 4, 5], taps.Distinct().Order());
    }

    [Theory]
    [InlineData(false, 2)]
    [InlineData(true, 4)]
    public void Bumis_Feast_Lecture_makes_a_Food_and_earthbends_twice_the_Foods(bool had, int size)
    {
        var game = Start(new Picks("Forest"));
        var land = Put(game, "Forest");
        if (had) game.Emit(new Tapped(Enter(game, "Gilded Goose")));
        var before = Tokens(game).Count;
        game.Emit(new Tapped(land));
        Play(game, "Bumi's Feast Lecture", "{1}{G}");
        Assert.Equal((before + 1, $"{size}/{size} Colorless Creature Land Forest", true, size), (Tokens(game).Count, Looks(game, land), Has(game, land, "Haste"), Counters(game, land)));
        Dies(game, land);
        Assert.Equal((Zone.Battlefield, true, "Colorless Land Forest"), (In(game, land), Tapped(game, land), Looks(game, land)));
        Pay(game, Tokens(game)[0].Id, "{2}{T}");
        Assert.Equal(23, Life(game));
    }

    [Theory]
    [InlineData(2, "Hill Giant,Serra Angel,Shock,Volcanic Fallout")]
    [InlineData(0, "")]
    public void Pillage_the_Bog_looks_at_twice_as_many_cards_as_you_have_lands(int lands, string seen)
    {
        var game = Start(new Picks("Lightning Bolt|Shock"));
        for (var i = 0; i < lands; i++) game.Emit(new Tapped(Put(game, "Forest")));
        Put(game, "Plains", P1);
        var cards = Stack(game, P0, Creature("Hill Giant"), Named("Serra Angel"), Named("Shock"), Named("Volcanic Fallout"), Named("Lightning Bolt"));
        Play(game, "Pillage the Bog", "{B}{G}");
        Assert.Equal((seen, lands == 0 ? Zone.Library : Zone.Hand, lands == 0 ? 0 : 1), (Shown(game, P0), In(game, cards[2]), Hand(game)));
        Assert.Equal(lands == 0 ? cards[0] : cards[4], game.P0().Library[0]);
    }

    [Fact]
    public void Pillage_the_Bog_can_be_plotted_and_cast_free_on_a_later_turn()
    {
        var game = Start(new Picks("Shock"));
        Put(game, "Karplusan Forest");
        game.Emit(new Tapped(game.State.Battlefield.First().Id));
        Stack(game, P0, "Serra Angel", "Shock");
        var card = Put(game, "Pillage the Bog", zone: Zone.Hand);
        As(game, card, "plot", "{1}{B}{G}");
        Assert.Equal((Zone.Exile, 0), (In(game, card), Ways(game, card, "").Count));
        Turn(game, P1);
        Turn(game, P0);
        game.Emit(new Tapped(game.State.Battlefield.First().Id));
        As(game, card, "plotted", "");
        Assert.Equal((Zone.Graveyard, 1), (In(game, card), game.P0().Hand.Count(x => game.State.Object(x).Card.Name == "Shock")));
    }

    [Fact]
    public void Jovial_Evil_deals_twice_the_white_creatures_of_the_opponent()
    {
        var game = Start();
        (_, _, _, _, _) = (Foe(game, cost: "{W}"), Foe(game, cost: "{G}{W}"), Foe(game), Mine(game, cost: "{W}"), Rock(game, P1, cost: "{W}"));
        Play(game, "Jovial Evil", "{2}{B}");
        Assert.Equal("20:16", Lives(game));
    }

    [Theory]
    [InlineData(3, 2)]
    [InlineData(4, 2)]
    [InlineData(0, 0)]
    public void Ghoulcallers_Harvest_makes_half_as_many_Zombies_as_dead_creatures_rounded_up(int dead, int zombies)
    {
        var game = Start();
        for (var i = 0; i < dead; i++) Put(game, Bear, P0, Zone.Graveyard);
        (_, _) = (Put(game, Bear, P1, Zone.Graveyard), Put(game, "Shock", P0, Zone.Graveyard));
        Play(game, "Ghoulcaller's Harvest", "{B}{G}");
        Assert.Equal(zombies == 0 ? "" : $"{zombies} 2/2 Black Creature Zombie", Looks(game, Tokens(game)));
    }

    [Fact]
    public void Ghoulcallers_Harvest_flashed_back_makes_Zombies_that_rot_as_they_attack()
    {
        var game = Start();
        Put(game, Bear, P0, Zone.Graveyard);
        Again(game, Put(game, "Ghoulcaller's Harvest", zone: Zone.Graveyard), "{3}{B}{G}");
        var zombie = Tokens(game).Single().Id;
        var foe = Foe(game);
        Turn(game, P1);
        Assert.Equal("", Blocks(game, [foe], (zombie, foe)));
        Turn(game, P0);
        Fight(game, [zombie]);
        Assert.Equal((18, 0), (Life(game, P1), Tokens(game).Count));
    }

    [Theory]
    [InlineData("{3}{R}{R}", "Graveyard,Graveyard,Graveyard")]
    [InlineData("{4}{W}{R}{R}", "Battlefield,Graveyard,Graveyard")]
    [InlineData("{4}{U}{R}{R}", "Battlefield,Graveyard,Graveyard")]
    [InlineData("{5}{W}{U}{R}{R}", "Battlefield,Battlefield,Graveyard")]
    public void Temporal_Firestorm_phases_out_as_many_as_it_was_kicked(string mana, string zones)
    {
        var game = Start(new Picks("Mine|Jace Beleren|Third"));
        var (mine, jace, third, foe) = (Mine(game, toughness: 5), Put(game, "Jace Beleren"), Mine(game, "Third", toughness: 5), Foe(game));
        var card = PlayX(game, "Temporal Firestorm", mana);
        Assert.Equal((zones, 5, Zone.Graveyard), (Zones(game, mine, jace, third), Damage(game, foe), In(game, card)));
        Assert.Equal(zones.Split(',').Count(x => x == "Battlefield"), new[] { mine, jace }.Count(x => game.State.Object(x).PhasedOut));
    }

    [Theory]
    [InlineData("Foe|Jace Beleren|Mine", "6,Graveyard,0")]
    [InlineData("Foe", "6,Battlefield,0")]
    public void Volcanic_Salvo_costs_less_by_your_total_power_and_hits_up_to_two(string wants, string hurt)
    {
        var game = Start(new Picks(wants));
        var (foe, jace, mine, _) = (Foe(game, power: 7), Put(game, "Jace Beleren", P1), Mine(game, power: 3), Mine(game, "Other", power: 1));
        Count(game, jace, "Loyalty", 0);
        Play(game, "Volcanic Salvo", "{6}{R}{R}");
        Assert.Equal(hurt, $"{Damage(game, foe)},{In(game, jace)},{Damage(game, mine)}");
    }

    [Fact]
    public void Volcanic_Salvo_always_costs_its_red_mana()
    {
        var game = Start(new Picks("Foe"));
        var (foe, _) = (Foe(game), Mine(game, power: 15));
        Play(game, "Volcanic Salvo", "{R}{R}");
        Assert.Equal(6, Damage(game, foe));
    }

    [Fact]
    public void Lay_Bare_counters_a_spell_and_shows_its_controllers_hand()
    {
        var game = Start(new Picks("Lightning Bolt"), new Picks("P0"));
        (_, _) = (Put(game, "Serra Angel", P1, Zone.Hand), Put(game, "Shock", P0, Zone.Hand));
        var bolt = Theirs(game, "Lightning Bolt");
        Play(game, "Lay Bare", "{2}{U}{U}");
        Assert.Equal((20, Zone.Graveyard, "Serra Angel", ""), (Life(game), In(game, bolt), Shown(game, P0), Shown(game, P1)));
    }

    [Fact]
    public void Sorcerous_Sight_shows_the_opponents_hand_and_draws()
    {
        var game = Start();
        (_, _) = (Put(game, "Serra Angel", P1, Zone.Hand), Put(game, "Shock", P0, Zone.Hand));
        Play(game, "Sorcerous Sight", "{U}");
        Assert.Equal(("Serra Angel", "2:1"), (Shown(game, P0), Hands(game)));
    }

    [Theory]
    [InlineData("Foe", "20:13", Zone.Graveyard)]
    [InlineData("Rocky", "20:13", Zone.Battlefield)]
    [InlineData("Mine", "18:20", Zone.Graveyard)]
    public void Phthisis_destroys_a_creature_and_costs_its_controller_its_power_and_toughness(string wants, string lives, Zone zone)
    {
        var game = Start(new Picks(wants));
        ObjectId[] all = [Foe(game, power: 3, toughness: 4), Foe(game, "Rocky", 3, "Indestructible", toughness: 4), Mine(game, power: 1, toughness: 1)];
        Play(game, "Phthisis", "{3}{B}{B}{B}{B}");
        Assert.Equal((lives, zone), (Lives(game), In(game, all.Single(x => game.State.Object(x).Card.Name == wants))));
    }

    [Fact]
    public void Phthisis_suspended_is_cast_free_after_five_upkeeps()
    {
        var game = Start(new Picks("Foe"));
        var foe = Foe(game, power: 3, toughness: 4);
        var card = Put(game, "Phthisis", zone: Zone.Hand);
        As(game, card, "suspend", "{1}{B}");
        Assert.Equal((Zone.Exile, 5), (In(game, card), Counters(game, card, "time")));
        for (var left = 4; left >= 0; left--)
        {
            Assert.Equal(20, Life(game, P1));
            Turn(game, P1);
            Next(game, P0, Step.Upkeep);
            Assert.Equal(left, Counters(game, card, "time"));
        }
        Assert.Equal((13, Zone.Graveyard, Zone.Graveyard), (Life(game, P1), In(game, foe), In(game, card)));
    }

    [Fact]
    public void Devour_in_Shadow_kills_what_would_regenerate_and_costs_you_its_toughness()
    {
        var game = Start(new Picks("Drudge Skeletons"));
        var bones = Put(game, "Drudge Skeletons", P1);
        Count(game, bones, "+1/+1", 2);
        Use(game, bones, by: P1);
        Play(game, "Devour in Shadow", "{B}{B}");
        Assert.Equal((Zone.Graveyard, "17:20"), (In(game, bones), Lives(game)));
    }

    [Fact]
    public void Villainous_Wrath_counts_the_opponents_creatures_before_it_destroys_all()
    {
        var game = Start();
        ObjectId[] all = [Foe(game), Foe(game), Foe(game), Mine(game), Rock(game, P1)];
        Play(game, "Villainous Wrath", "{3}{B}{B}");
        Assert.Equal(("20:17", "Graveyard,Graveyard,Graveyard,Graveyard,Battlefield"), (Lives(game), Zones(game, all)));
    }

    [Theory]
    [InlineData("Foe", false, 18)]
    [InlineData("Foe", true, 17)]
    [InlineData("Rocky", false, 19)]
    public void Flesh_Allergy_counts_the_creatures_that_died_this_turn(string wants, bool earlier, int life)
    {
        var game = Start(new Picks($"{wants};Mine"));
        var (mine, other) = (Mine(game), Foe(game, "Other"));
        var target = Foe(game, wants, keywords: wants == "Rocky" ? "Indestructible" : "");
        if (earlier) Dies(game, other);
        Play(game, "Flesh Allergy", "{2}{B}{B}");
        Assert.Equal((Zone.Graveyard, wants == "Foe" ? Zone.Graveyard : Zone.Battlefield, $"20:{life}"), (In(game, mine), In(game, target), Lives(game)));
    }

    [Fact]
    public void Flesh_Allergy_needs_a_creature_to_sacrifice_and_forgets_the_dead_of_the_turn_before()
    {
        var game = Start(new Picks("Foe;Mine"));
        var (foe, dead) = (Foe(game), Foe(game, "Dead"));
        Assert.False(CanCast(game, Put(game, "Flesh Allergy", zone: Zone.Hand)));
        Dies(game, dead);
        Turn(game, P1);
        Turn(game, P0);
        Mine(game);
        Play(game, "Flesh Allergy", "{2}{B}{B}");
        Assert.Equal((Zone.Graveyard, 18), (In(game, foe), Life(game, P1)));
    }

    [Fact]
    public void Gruesome_Fate_costs_the_opponent_a_life_for_each_of_your_creatures()
    {
        var game = Start();
        (_, _, _, _) = (Mine(game), Mine(game), Foe(game), Rock(game, P0));
        Play(game, "Gruesome Fate", "{2}{B}");
        Assert.Equal("20:18", Lives(game));
    }

    [Theory]
    [InlineData(true, "22:18")]
    [InlineData(false, "20:20")]
    public void Foul_Tongue_Shriek_drains_for_each_of_your_attackers(bool attack, string lives)
    {
        var game = Start();
        var (one, two, _) = (Mine(game), Mine(game), Mine(game, "Home"));
        if (attack) Attack(game, one, two);
        Play(game, "Foul-Tongue Shriek", "{B}");
        Assert.Equal(lives, Lives(game));
    }

    [Theory]
    [InlineData("P1", "20:18")]
    [InlineData("P0", "19:20")]
    public void Burden_of_Greed_counts_the_players_tapped_artifacts(string wants, string lives)
    {
        var game = Start(new Picks(wants));
        foreach (var id in new[] { Rock(game, P1), Rock(game, P1), Rock(game, P0), Foe(game), Put(game, "Forest") }) game.Emit(new Tapped(id));
        (_, _) = (Rock(game, P1), Rock(game, P0));
        Play(game, "Burden of Greed", "{3}{B}");
        Assert.Equal(lives, Lives(game));
    }

    [Theory]
    [InlineData("P1", "20:16")]
    [InlineData("P0", "16:20")]
    public void Lilianas_Indignation_counts_the_creature_cards_it_mills(string wants, string lives)
    {
        var game = Start(new Picks(wants));
        Put(game, Bear, P0, Zone.Graveyard);
        var cards = Stack(game, P0, Bear, Named("Shock"), Named("Serra Angel"), Named("Serra Angel"));
        PlayX(game, "Liliana's Indignation", "{3}{B}");
        Assert.Equal((lives, "Graveyard,Graveyard,Graveyard,Library"), (Lives(game), Zones(game, cards)));
    }

    [Fact]
    public void Rain_of_Daggers_costs_two_life_for_each_it_destroyed()
    {
        var game = Start();
        ObjectId[] all = [Foe(game), Foe(game), Foe(game, keywords: "Indestructible"), Mine(game), Rock(game, P1)];
        Play(game, "Rain of Daggers", "{4}{B}{B}");
        Assert.Equal(("16:20", "Graveyard,Graveyard,Battlefield,Battlefield,Battlefield"), (Lives(game), Zones(game, all)));
    }

    [Theory]
    [InlineData(true, 15, 15)]
    [InlineData(false, 15, 7)]
    [InlineData(false, 20, 10)]
    public void Skull_Storm_takes_a_creature_or_half_the_life_rounded_up(bool creature, int life, int left)
    {
        var game = Start(null, new Picks("Worse"));
        SetLife(game, life, P1);
        var mine = Mine(game);
        ObjectId[] foes = creature ? [Foe(game, "Better"), Foe(game, "Worse")] : [];
        Play(game, "Skull Storm", "{7}{B}{B}");
        Assert.Equal((creature ? "Battlefield,Battlefield,Graveyard" : "Battlefield", $"20:{left}"), (Zones(game, [mine, .. foes]), Lives(game)));
    }

    [Theory]
    [InlineData(20, "{3}{B}", "17:17")]
    [InlineData(20, "{B}", "20:20")]
    public void Bond_of_Agony_costs_both_players_x_life(int life, string mana, string lives)
    {
        var game = Start();
        SetLife(game, life);
        PlayX(game, "Bond of Agony", mana);
        Assert.Equal(lives, Lives(game));
    }

    [Fact]
    public void Bond_of_Agony_has_no_greater_x_than_your_life()
    {
        var game = Start();
        SetLife(game, 4);
        var card = Put(game, "Bond of Agony", zone: Zone.Hand);
        Assert.Equal(4, Ways(game, card, "{9}{B}").Single().MaxX);
        game.Take(Ways(game, card, "{9}{B}").Single(), P0);
        Assert.Equal((0, 20, 5), (Life(game), Life(game, P1), game.P0().Pool.Total));
    }

    [Fact]
    public void Grisly_Spectacle_mills_the_power_the_creature_had()
    {
        var game = Start(new Picks("Golem|Foe"));
        var (golem, foe) = (Rock(game, P1, "Golem", types: "Artifact Creature"), Foe(game, power: 3));
        Count(game, foe, "+1/+1", 2);
        Play(game, "Grisly Spectacle", "{2}{B}{B}");
        Assert.Equal(("Battlefield,Graveyard", 6, 0), (Zones(game, golem, foe), Graves(game, P1), Library(game) - 40));
    }

    [Theory]
    [InlineData("Lightning Bolt", 20)]
    [InlineData("Volcanic Fallout", 18)]
    public void Countermand_counters_and_mills_four_even_what_cant_be_countered(string spell, int life)
    {
        var game = Start(new Picks(spell), new Picks("P0"));
        Theirs(game, spell);
        Play(game, "Countermand", "{2}{U}{U}");
        Assert.Equal((life, 5, 36), (Life(game), Graves(game, P1), Library(game, P1)));
    }

    [Theory]
    [InlineData("P1", 40, 33)]
    [InlineData("P0", 33, 40)]
    public void Space_Time_Anomaly_mills_as_many_as_your_life(string wants, int mine, int theirs)
    {
        var game = Start(new Picks(wants));
        SetLife(game, 7);
        Play(game, "Space-Time Anomaly", "{2}{W}{U}");
        Assert.Equal((mine, theirs), (Library(game), Library(game, P1)));
    }

    [Fact]
    public void Overture_mills_half_rounded_down_and_Jidoor_is_played_from_exile()
    {
        var game = Start();
        Top(game, "Shock", P1);
        const string name = "Jidoor, Aristocratic Capital // Overture";
        var card = Put(game, name, zone: Zone.Hand);
        foreach (var less in TooLittle("{4}{U}{U}")) Assert.Empty(Ways(game, card, less));
        game.Take(Ways(game, card, "{4}{U}{U}").Single(), P0);
        Settle(game);
        Assert.Equal((21, 20, Zone.Exile), (Library(game, P1), Graves(game, P1), In(game, card)));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<PlayLand>().Single(x => x.Card == card), P0);
        Assert.Equal((Zone.Battlefield, true, "U"), (In(game, card), Tapped(game, card), TapsFor(game, card)));
    }

    [Theory]
    [InlineData("Weak", 21, 40)]
    [InlineData("P1;P1", 11, 40)]
    [InlineData("P1;P0", 21, 20)]
    public void Cut_Your_Losses_mills_half_and_with_casualty_half_again(string wants, int theirs, int mine)
    {
        var game = Start(new Picks(wants == "Weak" ? "P1" : wants, no: wants == "Weak" ? "Casualty" : null));
        Top(game, "Shock", P1);
        var (weak, strong) = (Mine(game, "Weak", 1), Mine(game, "Strong"));
        Play(game, "Cut Your Losses", "{4}{U}{U}");
        Assert.Equal((theirs, mine, wants == "Weak" ? "Battlefield,Battlefield" : "Battlefield,Graveyard"), (Library(game, P1), Library(game), Zones(game, weak, strong)));
    }

    [Theory]
    [InlineData("", 0, 0, 3, 1)]
    [InlineData("Foe", 2, 1, 1, 0)]
    [InlineData("Mine", 2, 1, 1, 0)]
    public void Fate_Transfer_moves_all_counters_of_every_kind(string gone, int plus, int shield, int plusThere, int shieldThere)
    {
        var game = Start(new Picks("Foe;Mine"));
        var (foe, mine) = (Foe(game), Mine(game));
        Count(game, foe, "+1/+1", 2);
        Count(game, foe, "charge", 1);
        Count(game, mine, "+1/+1", 1);
        Play(game, "Fate Transfer", "{1}{U}", settle: false);
        if (gone != "") game.MoveToZone(gone == "Foe" ? foe : mine, Zone.Hand);
        Settle(game);
        if (gone != "Foe") Assert.Equal((plus, shield), (Counters(game, foe), Counters(game, foe, "charge")));
        if (gone != "Mine") Assert.Equal((plusThere, shieldThere), (Counters(game, mine), Counters(game, mine, "charge")));
    }

    [Fact]
    public void Irresistible_Prey_must_be_blocked_and_draws()
    {
        var game = Start(new Picks("Mine"));
        var (mine, other, _) = (Mine(game), Mine(game, "Other"), Foe(game));
        Play(game, "Irresistible Prey", "{G}");
        Assert.Equal((1, "Foe>Mine"), (Hand(game), Blocks(game, [mine, other])));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal("", Blocks(game, [mine, other]));
    }

    [Fact]
    public void Alluring_Scent_draws_every_creature_able_to_block()
    {
        var game = Start(new Picks("Mine"));
        var (mine, other, one, tired) = (Mine(game), Mine(game, "Other"), Foe(game, "One"), Foe(game, "Tired"));
        game.Emit(new Tapped(tired));
        Play(game, "Alluring Scent", "{1}{G}{G}");
        Foe(game, "Late");
        Assert.Equal("One>Mine,Late>Mine", Blocks(game, [mine, other], (one, other)));
    }

    [Theory]
    [InlineData("", "Foe>Mine")]
    [InlineData("Flying", "")]
    public void Hunt_Down_makes_one_creature_block_another(string keywords, string blocks)
    {
        var game = Start(new Picks("Foe;Mine"));
        var (mine, other, _, _) = (Mine(game, keywords: keywords), Mine(game, "Other"), Foe(game), Foe(game, "Free"));
        Play(game, "Hunt Down", "{G}");
        Assert.Equal(blocks, Blocks(game, [mine, other]));
    }

    [Fact]
    public void Declare_Dominance_strengthens_a_creature_that_all_must_block()
    {
        var game = Start(new Picks("Mine"));
        var (mine, other, one) = (Mine(game), Mine(game, "Other"), Foe(game, "One"));
        Play(game, "Declare Dominance", "{3}{G}{G}");
        Foe(game, "Two");
        Assert.Equal(("5/12", "2/9", "One>Mine,Two>Mine"), (PT(game, mine), PT(game, other), Blocks(game, [mine, other], (one, other))));
        Turn(game, P1);
        Assert.Equal("2/9", PT(game, mine));
    }

    [Theory]
    [InlineData("", "Foe>Mine")]
    [InlineData("Mine", "")]
    public void Feral_Contest_puts_a_counter_on_yours_and_another_blocks_it(string gone, string blocks)
    {
        var game = Start(new Picks("Mine;Foe"));
        var (mine, other, _, _) = (Mine(game), Mine(game, "Other"), Foe(game), Foe(game, "Free"));
        Play(game, "Feral Contest", "{3}{G}", settle: false);
        if (gone != "") game.MoveToZone(mine, Zone.Hand);
        Settle(game);
        if (gone == "") Assert.Equal(1, Counters(game, mine));
        Assert.Equal(blocks, Blocks(game, gone == "" ? [mine, other] : [other]));
    }

    [Fact]
    public void Feral_Contest_needs_two_creatures_one_of_them_yours()
    {
        var game = Start();
        Mine(game);
        var card = Put(game, "Feral Contest", zone: Zone.Hand);
        Assert.False(CanCast(game, card));
        Foe(game);
        Assert.True(CanCast(game, card));
        Dies(game, game.State.Battlefield.First(x => x.Controller == P0).Id);
        Foe(game);
        Assert.False(CanCast(game, card));
    }

    [Theory]
    [InlineData("Mine;Foe", "Foe>Mine")]
    [InlineData("Mine;Nobody", "")]
    public void Monstrous_Step_gives_seven_and_up_to_one_other_blocks(string wants, string blocks)
    {
        var game = Start(new Picks(wants));
        var (mine, other, _, _) = (Mine(game), Mine(game, "Other"), Foe(game), Foe(game, "Free"));
        Play(game, "Monstrous Step", "{4}{G}");
        Assert.Equal(("9/16", blocks), (PT(game, mine), Blocks(game, [mine, other])));
        Turn(game, P1);
        Assert.Equal("2/9", PT(game, mine));
    }

    [Fact]
    public void Monstrous_Step_is_cycled_for_two()
    {
        var game = Start();
        var card = Put(game, "Monstrous Step", zone: Zone.Hand);
        Pay(game, card, "{2}");
        Assert.Equal((Zone.Graveyard, 1), (In(game, card), Hand(game)));
    }

    [Fact]
    public void Boiling_Blood_makes_a_creature_attack_this_turn_and_draws()
    {
        var game = Start(new Picks("Foe"));
        var (foe, free) = (Foe(game), Foe(game, "Free"));
        Turn(game, P1);
        Play(game, "Boiling Blood", "{2}{R}");
        Combat(game, Step.BeginCombat, []);
        Combat(game, Step.DeclareAttackers, []);
        Assert.Equal((1, true, false), (Hand(game), game.State.Object(foe).Attacking, game.State.Object(free).Attacking));
    }

    [Fact]
    public void Predatory_Rampage_gives_three_and_each_opposing_creature_blocks_even_a_later_one()
    {
        var game = Start();
        var (one, two, foe) = (Mine(game, "One"), Mine(game, "Two"), Foe(game));
        Play(game, "Predatory Rampage", "{3}{G}{G}");
        var (late, _) = (Mine(game, "Late"), Foe(game, "Later"));
        Assert.Equal(("5/12", "5/12", "2/9", "2/9"), (PT(game, one), PT(game, two), PT(game, late), PT(game, foe)));
        var blocks = Blocks(game, [one, two, late], (foe, two)).Split(',');
        Assert.Equal(("Foe>Two", 2), (blocks[0], blocks.Length));
        Turn(game, P1);
        Assert.Equal("2/9", PT(game, one));
    }

    [Theory]
    [InlineData(true, "Graveyard,Graveyard,Battlefield,Battlefield")]
    [InlineData(false, "Graveyard,Battlefield,Battlefield,Battlefield")]
    public void Chain_of_Acid_destroys_a_noncreature_permanent_whose_controller_may_answer(bool copies, string zones)
    {
        var game = Start(new Picks("Foe|Forest", no: "copy"), new Picks("Gem", yes: copies));
        var (land, gem, mine, foe) = (Put(game, "Forest", P1), Rock(game, P0, "Gem"), Mine(game), Foe(game));
        Play(game, "Chain of Acid", "{3}{G}");
        Assert.Equal(zones, Zones(game, land, gem, mine, foe));
    }

    [Fact]
    public void Chain_of_Acid_goes_back_and_forth()
    {
        var game = Start(new Picks("Relic;Other"), new Picks("Gem;Ring"));
        ObjectId[] all = [Rock(game, P1, "Relic"), Rock(game, P1, "Other"), Rock(game, P0, "Gem"), Rock(game, P0, "Ring"), Rock(game, P0, "Last")];
        var second = game.State.Object(all[4]).Id;
        Play(game, "Chain of Acid", "{3}{G}", settle: false);
        ResolveTop(game);
        Assert.Equal("Graveyard,Battlefield,Battlefield,Battlefield,Battlefield", Zones(game, all));
        ResolveTop(game);
        Assert.Equal("Graveyard,Battlefield,Graveyard,Battlefield,Battlefield", Zones(game, all));
        ResolveTop(game);
        Assert.Equal("Graveyard,Graveyard,Graveyard,Battlefield,Battlefield", Zones(game, all));
        Assert.Equal(Zone.Battlefield, In(game, second));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Vex_counters_a_spell_and_its_controller_may_draw(bool draws, int cards)
    {
        var game = Start(new Picks("Lightning Bolt"), new Picks("P0", yes: draws));
        Theirs(game, "Lightning Bolt");
        Play(game, "Vex", "{2}{U}");
        Assert.Equal((20, 0, cards), (Life(game), Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData("{2}{U}", true, true, true, 0)]
    [InlineData("{2}{U}", false, true, false, 3)]
    [InlineData("{3}", true, true, false, 3)]
    public void Chain_Stasis_taps_a_creature_whose_controller_may_pay_to_answer(string pool, bool pays, bool foeTapped, bool mineTapped, int left)
    {
        var game = Start(new Picks("Foe", "Tap"), new Picks("Mine", "Tap", yes: pays));
        var (foe, mine) = (Foe(game), Mine(game));
        var card = Put(game, "Chain Stasis", zone: Zone.Hand);
        Pool(game, pool, P1);
        Assert.Empty(Ways(game, card, "{1}"));
        game.Take(Ways(game, card, "{U}").Single(), P0);
        Settle(game);
        Assert.Equal((foeTapped, mineTapped, left), (Tapped(game, foe), Tapped(game, mine), game.P1().Pool.Total));
    }

    [Theory]
    [InlineData("Untap", true, false)]
    [InlineData("Untap", false, true)]
    public void Chain_Stasis_may_untap_or_do_nothing(string says, bool yes, bool tapped)
    {
        var game = Start(new Picks("Mine", says, yes: yes));
        var mine = Mine(game);
        game.Emit(new Tapped(mine));
        Play(game, "Chain Stasis", "{U}");
        Assert.Equal(tapped, Tapped(game, mine));
    }

    [Fact]
    public void Grave_Consequences_lets_each_player_exile_and_counts_what_is_left()
    {
        var game = Start(new Picks("A|B"), new Picks("Nothing"));
        ObjectId[] mine = [Put(game, Creature("A"), P0, Zone.Graveyard), Put(game, Creature("B"), P0, Zone.Graveyard), Put(game, Creature("C"), P0, Zone.Graveyard)];
        for (var i = 0; i < 4; i++) Put(game, Bear, P1, Zone.Graveyard);
        Play(game, "Grave Consequences", "{1}{B}");
        Assert.Equal(("19:16", "Exile,Exile,Graveyard", 4, 1), (Lives(game), Zones(game, mine), Graves(game, P1), Hand(game)));
    }

    [Theory]
    [InlineData(true, 16, 0)]
    [InlineData(false, 20, 3)]
    public void Risk_Factor_deals_four_or_draws_three(bool takes, int life, int cards)
    {
        var game = Start(null, new Picks(yes: takes));
        Play(game, "Risk Factor", "{2}{R}");
        Assert.Equal(($"20:{life}", $"{cards}:0"), (Lives(game), Hands(game)));
    }

    [Fact]
    public void Risk_Factor_jump_starts_for_a_discarded_card()
    {
        var game = Start();
        var card = Put(game, "Risk Factor", zone: Zone.Graveyard);
        Assert.Empty(Ways(game, card, "{2}{R}"));
        var fodder = Put(game, Bear, P0, Zone.Hand);
        As(game, card, "with jump-start", "{2}{R}");
        Assert.Equal((Zone.Exile, Zone.Graveyard, 16), (In(game, card), In(game, fodder), Life(game, P1)));
    }

    [Theory]
    [InlineData(true, 15, 0)]
    [InlineData(false, 20, 5)]
    public void Predatory_Focus_has_your_creatures_hit_past_their_blockers_even_later_ones(bool yes, int life, int hurt)
    {
        var game = Start(new Picks(yes: yes));
        var (mine, foe) = (Mine(game), Foe(game, power: 0));
        Play(game, "Predatory Focus", "{3}{G}{G}");
        var late = Mine(game, "Late", 3);
        var other = Foe(game, "Other", 0);
        Fight(game, [mine, late], (foe, mine), (other, late));
        Assert.Equal((life, hurt), (Life(game, P1), Damage(game, foe) + Damage(game, other)));
    }

    [Fact]
    public void Borne_Upon_a_Wind_lets_you_cast_at_any_time_this_turn_and_draws()
    {
        var game = Start();
        var (sorcery, creature, theirs) = (Put(game, "Divination", zone: Zone.Hand), Put(game, "Serra Angel", zone: Zone.Hand), Put(game, "Divination", P1, Zone.Hand));
        Turn(game, P1);
        Begin(game, Step.EndCombat, P1);
        Assert.Equal((false, false), (CanCast(game, sorcery), CanCast(game, creature)));
        Play(game, "Borne Upon a Wind", "{1}{U}");
        Assert.Equal((3, true, true, false), (Hand(game), CanCast(game, sorcery), CanCast(game, creature), CanCast(game, theirs, P1)));
        Turn(game, P0);
        Begin(game, Step.EndCombat);
        Assert.Equal((false, false), (CanCast(game, sorcery), CanCast(game, creature)));
    }

    [Theory]
    [InlineData("Lightning Bolt;P1;P1", "20:14")]
    [InlineData("Lightning Bolt;P0;P1", "17:17")]
    public void Wild_Ricochet_turns_a_spell_around_and_copies_it(string wants, string lives)
    {
        var game = Start(new Picks(wants), new Picks("P0"));
        Theirs(game, "Lightning Bolt");
        Play(game, "Wild Ricochet", "{2}{R}{R}");
        Assert.Equal(lives, Lives(game));
    }

    [Theory]
    [InlineData("Serra Angel", 19, 9, Zone.Hand)]
    [InlineData("Nothing", 20, 10, Zone.Outside)]
    public void Death_Wish_fetches_any_card_of_yours_and_takes_half_your_life(string wants, int life, int left, Zone zone)
    {
        var game = Start(new Picks(wants));
        SetLife(game, life);
        var (angel, other) = (Outside(game, "Serra Angel"), Outside(game, "Shock"));
        var card = Play(game, "Death Wish", "{1}{B}{B}");
        Assert.Equal(((Zone?)zone, left, Zone.Exile), (game.State.Object(angel)?.Zone, Life(game), In(game, card)));
        Assert.Equal(Zone.Outside, game.State.Object(other)?.Zone);
    }

    static CardDefinition Six => Creature("Six", 6, 6, cost: "{4}{G}{G}");

    [Theory]
    [InlineData("Six|Serra Angel|Forest|Ohran Viper", "Library,Battlefield,Battlefield,Library,Library,Library")]
    [InlineData("Nothing", "Library,Library,Library,Library,Library,Library")]
    public void Storm_the_Festival_puts_up_to_two_permanents_of_the_top_five(string wants, string zones)
    {
        var game = Start(new Picks(wants));
        var cards = Stack(game, P0, Six, Named("Serra Angel"), Named("Forest"), Named("Shock"), Bear, Named("Ohran Viper"));
        Play(game, "Storm the Festival", "{3}{G}{G}{G}");
        Assert.Equal((zones, cards[5]), (Zones(game, cards), game.P0().Library[0]));
    }

    [Fact]
    public void Storm_the_Festival_is_flashed_back()
    {
        var game = Start(new Picks("Serra Angel"));
        var cards = Stack(game, P0, "Shock", "Serra Angel");
        Again(game, Put(game, "Storm the Festival", zone: Zone.Graveyard), "{7}{G}{G}{G}");
        Assert.Equal("Library,Battlefield", Zones(game, cards));
    }

    [Theory]
    [InlineData("Serra Angel;Ohran Viper", "Battlefield,Graveyard,Graveyard,Hand,Graveyard,Graveyard")]
    [InlineData("Nothing|Serra Angel", "Hand,Graveyard,Graveyard,Graveyard,Graveyard,Graveyard")]
    public void Wakanda_Forever_puts_one_indestructible_and_takes_another(string wants, string zones)
    {
        var game = Start(new Picks(wants, no: wants.StartsWith("Nothing") ? "onto the battlefield" : null));
        var cards = Stack(game, P0, "Serra Angel", "Shock", "Forest", "Ohran Viper", "Divination", "Forest");
        Play(game, "Wakanda Forever!", "{4}{G}{G}");
        Assert.Equal((zones, "Divination,Forest,Forest,Ohran Viper,Serra Angel,Shock"), (Zones(game, cards), Shown(game, null)));
        if (In(game, cards[0]) == Zone.Battlefield) Assert.Equal((true, 1), (Has(game, cards[0], "Indestructible"), Counters(game, cards[0], "indestructible")));
    }

    static CardDefinition Legend(string name, string cost) => Creature(name, 2, 2, cost: cost) with { Supertypes = ["Legendary"] };

    [Theory]
    [InlineData("{2}{G}", "mill", false, false)]
    [InlineData("{4}{G}{G}", "from your hand", false, false)]
    [InlineData("{1}{G}", "gain", false, false)]
    public void Smugglers_Surprise_costs_what_its_mode_does(string mana, string mode, bool a, bool b)
    {
        var game = Start(new Picks("Serra Angel|Ohran Viper|Forest", mode));
        var (big, small, foe) = (Mine(game, power: 4), Mine(game, power: 3), Foe(game, power: 5));
        var hand = Put(game, "Ohran Viper", zone: Zone.Hand);
        var top = Stack(game, P0, "Serra Angel", "Shock", "Forest", "Shock", "Serra Angel");
        PlayX(game, "Smuggler's Surprise", mana);
        Assert.Equal((a, b), (Has(game, small, "Hexproof"), Has(game, foe, "Indestructible")));
        Assert.Equal((mode == "gain", mode == "gain"), (Has(game, big, "Hexproof"), Has(game, big, "Indestructible")));
        Assert.Equal(mode == "from your hand" ? Zone.Battlefield : Zone.Hand, In(game, hand));
        Assert.Equal(mode == "mill" ? "Hand,Graveyard,Hand,Graveyard,Library" : "Library,Library,Library,Library,Library", Zones(game, top));
    }

    [Fact]
    public void Smugglers_Surprise_does_all_it_was_paid_for_in_order()
    {
        var game = Start(new Picks("Serra Angel|Ohran Viper"));
        var top = Stack(game, P0, "Serra Angel", "Shock", "Forest", "Ohran Viper");
        PlayX(game, "Smuggler's Surprise", "{7}{G}{G}");
        Assert.Equal(("Battlefield,Graveyard,Graveyard,Battlefield", true, true, false), (Zones(game, top), Has(game, top[0], "Hexproof"), Has(game, top[0], "Indestructible"), Has(game, top[3], "Hexproof")));
        Turn(game, P1);
        Assert.False(Has(game, top[0], "Hexproof"));
    }

    [Fact]
    public void Smugglers_Surprise_cant_be_cast_without_a_mode()
    {
        var game = Start();
        Mine(game, power: 4);
        var card = Put(game, "Smuggler's Surprise", zone: Zone.Hand);
        Assert.Equal((0, 1), (Ways(game, card, "{G}").Count, Ways(game, card, "{1}{G}").Count));
    }

    [Theory]
    [InlineData("Pacifism|Serra Angel", "Graveyard,Hand,Graveyard,Graveyard,Graveyard")]
    [InlineData("Nothing", "Graveyard,Graveyard,Graveyard,Graveyard,Graveyard")]
    public void Commune_with_the_Gods_takes_a_creature_or_enchantment(string wants, string zones)
    {
        var game = Start(new Picks(wants));
        var cards = Stack(game, P0, "Serra Angel", "Pacifism", "Forest", "Shock", "Bonesplitter");
        Play(game, "Commune with the Gods", "{1}{G}");
        Assert.Equal((zones, "Bonesplitter,Forest,Pacifism,Serra Angel,Shock"), (Zones(game, cards), Shown(game, null)));
    }

    [Theory]
    [InlineData("Hero|Forest|Titan|Serra Angel", "Battlefield,Battlefield,Graveyard,Graveyard,Library")]
    [InlineData("Nothing", "Graveyard,Graveyard,Graveyard,Graveyard,Library")]
    public void Kamahls_Druidic_Vow_puts_lands_and_legends_of_up_to_x(string wants, string zones)
    {
        var game = Start(new Picks(wants));
        var card = Put(game, "Kamahl's Druidic Vow", zone: Zone.Hand);
        Assert.False(CanCast(game, card));
        Put(game, Legend("Leader", "{G}"), P0);
        var cards = Stack(game, P0, Legend("Hero", "{3}{G}"), Named("Forest"), Legend("Titan", "{4}{G}"), Named("Serra Angel"), Named("Forest"));
        PlayX(game, "Kamahl's Druidic Vow", "{4}{G}{G}");
        Assert.Equal(zones, Zones(game, cards));
    }

    [Theory]
    [InlineData("Snow-Covered Forest|Ohran Viper|Boreal Druid|Forest|Serra Angel", "Hand,Hand,Graveyard,Graveyard,Hand,Graveyard")]
    [InlineData("Ohran Viper", "Graveyard,Hand,Graveyard,Graveyard,Graveyard,Graveyard")]
    public void Glacial_Revelation_takes_any_number_of_snow_permanents(string wants, string zones)
    {
        var game = Start(new Picks(wants));
        var cards = Stack(game, P0, "Snow-Covered Forest", "Ohran Viper", "Forest", "Serra Angel", "Boreal Druid", "Shock");
        Play(game, "Glacial Revelation", "{2}{G}");
        Assert.Equal(zones, Zones(game, cards));
    }

    [Theory]
    [InlineData("Serra Angel|Ohran Viper", "Hand,Battlefield", "Hand,Hand")]
    [InlineData("Serra Angel", "Hand,Hand", "Hand,Hand")]
    public void Surprise_Deployment_lends_a_nonwhite_creature_for_a_combat(string wants, string zones, string after)
    {
        var game = Start(new Picks(wants, yes: wants.Contains("Viper")));
        var all = PutAll(game, P0, Zone.Hand, "Serra Angel", "Ohran Viper");
        Assert.Empty(Ways(game, Put(game, "Surprise Deployment", zone: Zone.Hand), "{3}{W}"));
        Begin(game, Step.BeginCombat);
        Play(game, "Surprise Deployment", "{3}{W}");
        Assert.Equal(zones, Zones(game, all));
        Begin(game, Step.End);
        Assert.Equal(after, Zones(game, all));
    }

    [Fact]
    public void Surprise_Deployment_leaves_a_creature_that_died_where_it_is()
    {
        var game = Start(new Picks("Ohran Viper"));
        var viper = Put(game, "Ohran Viper", zone: Zone.Hand);
        Begin(game, Step.BeginCombat);
        Play(game, "Surprise Deployment", "{3}{W}");
        Dies(game, viper);
        Begin(game, Step.End);
        Assert.Equal(Zone.Graveyard, In(game, viper));
    }

    [Theory]
    [InlineData("{2}{G}{U}", "Serra Angel|Bonesplitter", "Hand,Battlefield,Library")]
    [InlineData("{4}{G}{U}", "Nothing", "Hand,Hand,Library")]
    [InlineData("{5}{G}{U}", "Serra Angel", "Battlefield,Hand,Library")]
    public void Mind_into_Matter_draws_x_and_puts_a_permanent_of_up_to_x(string mana, string wants, string zones)
    {
        var game = Start(new Picks(wants));
        var angel = Put(game, "Serra Angel", zone: Zone.Hand);
        var x = Symbols(mana).Where(s => char.IsDigit(s[0])).Sum(int.Parse);
        var cards = Stack(game, P0, [Named("Bonesplitter"), .. Enumerable.Repeat(Named("Shock"), x)]);
        PlayX(game, "Mind into Matter", mana);
        Assert.Equal(zones, Zones(game, angel, cards[0], cards[^1]));
        Assert.All(game.State.Battlefield, c => Assert.True(c.Tapped));
        Assert.Equal(zones.Contains("Battlefield") ? x : x + 1, Hand(game));
    }

    [Theory]
    [InlineData("Bonesplitter", "Battlefield,Graveyard,Graveyard")]
    [InlineData("Darksteel Ingot", "Graveyard,Battlefield,Graveyard")]
    [InlineData("Nothing", "Graveyard,Graveyard,Graveyard")]
    public void Grasping_Tentacles_mills_eight_and_may_take_an_artifact(string wants, string zones)
    {
        var game = Start(new Picks(wants));
        ObjectId[] all = [Top(game, "Bonesplitter", P1), Put(game, "Darksteel Ingot", P1, Zone.Graveyard), Put(game, "Serra Angel", P1, Zone.Graveyard)];
        Play(game, "Grasping Tentacles", "{1}{U}{B}");
        Assert.Equal((zones, 33), (Zones(game, all), Library(game, P1)));
        if (wants != "Nothing") Assert.Equal(P0, Whose(game, all.Single(x => In(game, x) == Zone.Battlefield)));
    }

    [Theory]
    [InlineData("Ohran Viper", true)]
    [InlineData("Nothing", false)]
    public void Treacherous_Urge_borrows_a_creature_from_the_opponents_hand(string wants, bool taken)
    {
        var game = Start(new Picks(wants));
        var all = PutAll(game, P1, Zone.Hand, "Ohran Viper", "Shock");
        Play(game, "Treacherous Urge", "{4}{B}");
        Assert.Equal((taken ? "Battlefield,Hand" : "Hand,Hand", "Ohran Viper,Shock"), (Zones(game, all), Shown(game, null)));
        if (taken) Assert.Equal((P0, true), (Whose(game, all[0]), Has(game, all[0], "Haste")));
        Begin(game, Step.End);
        Assert.Equal((taken ? "Graveyard,Hand" : "Hand,Hand", taken ? 1 : 0), (Zones(game, all), Graves(game, P1)));
    }

    [Theory]
    [InlineData(true, "Battlefield,Hand,Hand,Library", 2)]
    [InlineData(false, "Hand,Hand,Hand,Library", 3)]
    public void Embrace_the_Paradox_draws_three_and_may_put_a_land_tapped(bool yes, string zones, int hand)
    {
        var game = Start(new Picks("Karplusan Forest", yes: yes));
        var cards = Stack(game, P0, "Karplusan Forest", "Shock", "Serra Angel", "Shock");
        Play(game, "Embrace the Paradox", "{3}{G}{U}");
        Assert.Equal((zones, hand, yes), (Zones(game, cards), Hand(game), Tapped(game, cards[0])));
    }

    [Theory]
    [InlineData(true, true, "Library", 1)]
    [InlineData(false, true, "Hand", 1)]
    [InlineData(true, false, "", 0)]
    public void Fire_Prophecy_deals_three_and_trades_a_card_for_another(bool yes, bool holds, string zone, int hand)
    {
        var game = Start(new Picks("Foe;Serra Angel", yes: yes));
        var foe = Foe(game);
        var angel = holds ? Put(game, "Serra Angel", zone: Zone.Hand) : default;
        Play(game, "Fire Prophecy", "{1}{R}");
        Assert.Equal((3, zone, hand), (Damage(game, foe), holds ? In(game, angel).ToString() : "", Hand(game)));
        if (yes && holds) Assert.Equal(angel, Bottom(game));
        Assert.Equal(yes && holds ? 40 : 40, Library(game));
    }

    [Theory]
    [InlineData(true, "Library,Library,Library,Library", Zone.Hand, 1)]
    [InlineData(false, "Hand,Hand,Hand,Library", Zone.Graveyard, 3)]
    public void Petals_of_Insight_buries_three_and_returns_or_draws_them(bool yes, string zones, Zone zone, int hand)
    {
        var game = Start(new Picks(yes: yes));
        var cards = Stack(game, P0, "Shock", "Serra Angel", "Forest", "Bonesplitter");
        var card = Play(game, "Petals of Insight", "{4}{U}");
        Assert.Equal((zones, zone, hand, "Forest,Serra Angel,Shock"), (Zones(game, cards), In(game, card), Hand(game), Shown(game, P0)));
        if (yes) Assert.Equal((cards[3], 3), (game.P0().Library[0], game.P0().Library.TakeLast(3).Intersect(cards).Count()));
    }

    [Theory]
    [InlineData("P1", true, "Graveyard,Library")]
    [InlineData("P1", false, "Library,Library")]
    [InlineData("P0", true, "Library,Graveyard")]
    public void Eye_Spy_looks_at_a_players_top_card_and_may_bin_it(string wants, bool yes, string zones)
    {
        var game = Start(new Picks(wants, yes: yes));
        ObjectId[] cards = [Top(game, "Serra Angel", P1), Top(game, "Shock")];
        Play(game, "Eye Spy", "{U}");
        Assert.Equal((zones, wants == "P1" ? "Serra Angel" : "Shock"), (Zones(game, cards), Shown(game, P0)));
    }

    [Theory]
    [InlineData("Darksteel Myr", false)]
    [InlineData("Jace Beleren", true)]
    public void Eat_to_Extinction_exiles_and_surveils(string wants, bool bin)
    {
        var game = Start(new Picks(wants + ";" + (bin ? "Shock" : "Nothing"), yes: bin));
        var target = Put(game, wants, P1);
        var top = Top(game, "Shock");
        Play(game, "Eat to Extinction", "{3}{B}");
        Assert.Equal((Zone.Exile, bin ? Zone.Graveyard : Zone.Library), (In(game, target), In(game, top)));
        Assert.Equal(1, game.Log.OfType<Scryed>().Count(x => x.Surveil && x.Player == P0));
    }

    [Theory]
    [InlineData(true, true, 18, Zone.Exile)]
    [InlineData(false, true, 20, Zone.Graveyard)]
    [InlineData(true, false, 20, Zone.Exile)]
    public void Heated_Argument_deals_six_and_two_more_for_an_exiled_card(bool yes, bool holds, int life, Zone zone)
    {
        var game = Start(new Picks("Foe;Shock", yes: yes));
        var foe = Foe(game);
        var fuel = holds ? Put(game, "Shock", zone: Zone.Graveyard) : default;
        Play(game, "Heated Argument", "{4}{R}");
        Assert.Equal((6, $"20:{life}"), (Damage(game, foe), Lives(game)));
        if (holds) Assert.Equal(zone, In(game, fuel));
    }

    [Theory]
    [InlineData("Lightning Bolt;P1", "20:17", "Graveyard,Hand,Hand")]
    [InlineData("Serra Angel", "20:20", "Hand,Battlefield,Hand")]
    [InlineData("Nothing", "20:20", "Hand,Hand,Hand")]
    public void Extract_Brain_casts_one_of_x_cards_the_opponent_chooses(string wants, string lives, string zones)
    {
        var game = Start(new Picks(wants), new Picks("Lightning Bolt|Serra Angel"));
        var all = PutAll(game, P1, Zone.Hand, "Lightning Bolt", "Serra Angel", "Shock");
        PlayX(game, "Extract Brain", "{2}{U}{B}");
        Assert.Equal((lives, zones, "Lightning Bolt,Serra Angel"), (Lives(game), Zones(game, all), Shown(game, P0)));
        if (wants == "Serra Angel") Assert.Equal(P0, Whose(game, all[1]));
    }

    [Theory]
    [InlineData("")]
    [InlineData("1")]
    public void Arcane_Endeavor_draws_one_result_and_casts_up_to_the_other(string says)
    {
        var asked = new Picks("Spell8|Spell7|Spell6|Spell5|Spell4|Spell3|Spell2|Spell1", says);
        var game = Start(asked);
        ObjectId[] hand = [.. Enumerable.Range(1, 8).Select(x => Put(game, Thing($"Spell{x}", $"{{{x}}}", x % 2 == 0 ? "Instant" : "Sorcery"), P0, Zone.Hand))];
        Play(game, "Arcane Endeavor", "{5}{U}{U}");
        var dice = asked.Asked.OfType<ChooseOne>().Single().Options.Select(int.Parse).ToList();
        var (drawn, other) = says == "" ? (dice[0], dice[1]) : (dice[1], dice[0]);
        Assert.NotEqual(drawn, other);
        Assert.Equal((40 - drawn, $"Spell{other}"), (Library(game), string.Join(",", hand.Where(x => In(game, x) == Zone.Graveyard).Select(x => game.State.Object(x).Card.Name))));
    }

    [Theory]
    [InlineData("Divination", 2, "Graveyard,Graveyard,Graveyard")]
    [InlineData("Counterlash|Nothing", 0, "Graveyard,Graveyard,Graveyard")]
    public void Summons_of_Saruman_amasses_mills_and_casts_up_to_x(string wants, int drawn, string zones)
    {
        var game = Start(new Picks(wants, yes: wants == "Divination"));
        var cards = Stack(game, P0, "Divination", "Counterlash", "Serra Angel", "Shock");
        PlayX(game, "Summons of Saruman", "{3}{U}{R}");
        Assert.Equal(("1 3/3 Black Creature Army Orc", zones, drawn), (Looks(game, Tokens(game)), Zones(game, cards[..3]), Hand(game)));
    }

    [Fact]
    public void Summons_of_Saruman_flashed_back_exiles_x_cards_and_grows_an_Army_into_an_Orc()
    {
        var game = Start(new Picks("Serra Angel|Ohran Viper", number: 2));
        var army = Mine(game, "Dead", 1, type: "Zombie Army");
        var grave = PutAll(game, P0, Zone.Graveyard, "Serra Angel", "Ohran Viper", "Forest");
        var card = Put(game, "Summons of Saruman", zone: Zone.Graveyard);
        As(game, card, "with flashback", "{3}{U}{R}");
        Assert.Equal((Zone.Exile, "Exile,Exile,Graveyard", 38, 2, 0), (In(game, card), Zones(game, grave), Library(game), Counters(game, army), Tokens(game).Count));
        Assert.Equal("3/11 Green Creature Army Orc Zombie", Looks(game, army));
    }

    [Theory]
    [InlineData(true, "20:18", "Graveyard,Hand,Hand")]
    [InlineData(false, "20:20", "Hand,Hand,Hand")]
    public void Counterlash_casts_a_spell_sharing_a_type_with_the_one_it_counters(bool yes, string lives, string zones)
    {
        var game = Start(new Picks("Lightning Bolt;P1", yes: yes), new Picks("P0"));
        var hand = PutAll(game, P0, Zone.Hand, "Shock", "Divination", "Serra Angel");
        Theirs(game, "Lightning Bolt");
        Play(game, "Counterlash", "{4}{U}{U}");
        Assert.Equal((lives, zones), (Lives(game), Zones(game, hand)));
    }

    static void Empty(Game game, PlayerId of)
    {
        foreach (var id in game.State.Player(of).Library) game.MoveToZone(id, Zone.Exile);
    }

    [Theory]
    [InlineData("Lightning Bolt|Shock;Lightning Bolt|Shock|P1", "20:15", 0)]
    [InlineData("Six|Serra Angel", "20:20", 1)]
    public void Hazorets_Undying_Fury_casts_what_it_exiles(string wants, string lives, int angels)
    {
        var game = Start(new Picks(wants.Contains("Bolt") ? "Lightning Bolt|Shock|P1" : wants));
        Empty(game, P0);
        var cards = Stack(game, P0, Named("Lightning Bolt"), Named("Shock"), Six, Named("Serra Angel"));
        Play(game, "Hazoret's Undying Fury", "{4}{R}{R}");
        Assert.Equal((lives, Zone.Exile, angels), (Lives(game), In(game, cards[2]), On(game, "Serra Angel")));
    }

    [Fact]
    public void Hazorets_Undying_Fury_keeps_your_lands_tapped_for_one_untap_step()
    {
        var game = Start(new Picks("Nothing", yes: false));
        var (land, mine, foe) = (Put(game, "Forest"), Mine(game), Put(game, "Plains", P1));
        foreach (var id in new[] { land, mine, foe }) game.Emit(new Tapped(id));
        Play(game, "Hazoret's Undying Fury", "{4}{R}{R}");
        var late = Put(game, "Forest");
        game.Emit(new Tapped(late));
        Turn(game, P1);
        Assert.False(Tapped(game, foe));
        Turn(game, P0);
        Assert.Equal((true, true, false), (Tapped(game, land), Tapped(game, late), Tapped(game, mine)));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal((false, false), (Tapped(game, land), Tapped(game, late)));
    }

    [Fact]
    public void Villainous_Wealth_casts_the_opponents_cards_of_up_to_x()
    {
        var game = Start(new Picks("Ohran Viper|Lightning Bolt|Serra Angel|P1"));
        var cards = Stack(game, P1, "Lightning Bolt", "Serra Angel", "Ohran Viper", "Shock");
        PlayX(game, "Villainous Wealth", "{3}{B}{G}{U}");
        Assert.Equal(("20:17", "Graveyard,Exile,Battlefield,Library"), (Lives(game), Zones(game, cards)));
        Assert.Equal((P0, 1), (Whose(game, cards[2]), Graves(game, P1)));
    }

    [Fact]
    public void Arcane_Heist_casts_an_opponents_card_and_is_encoded_to_do_so_again()
    {
        var game = Start(new Picks("Lightning Bolt;P1;Mine;Shock;P1"));
        var mine = Mine(game);
        var (grave, own) = (PutAll(game, P1, Zone.Graveyard, "Lightning Bolt", "Shock", "Serra Angel"), Put(game, "Divination", zone: Zone.Graveyard));
        var heist = Play(game, "Arcane Heist", "{2}{U}{U}");
        Assert.Equal(("20:17", "Exile,Graveyard,Graveyard", Zone.Exile), (Lives(game), Zones(game, grave), In(game, heist)));
        Fight(game, [mine]);
        Assert.Equal(("20:13", "Exile,Exile,Graveyard", Zone.Exile, Zone.Graveyard), (Lives(game), Zones(game, grave), In(game, heist), In(game, own)));
    }

    [Fact]
    public void Arcane_Heist_declined_leaves_the_card_and_isnt_encoded()
    {
        var game = Start(new Picks("Lightning Bolt", yes: false));
        Mine(game);
        var bolt = Put(game, "Lightning Bolt", P1, Zone.Graveyard);
        var heist = Play(game, "Arcane Heist", "{2}{U}{U}");
        Assert.Equal(("20:20", Zone.Graveyard, Zone.Graveyard), (Lives(game), In(game, bolt), In(game, heist)));
    }

    [Theory]
    [InlineData(true, "20:17", Zone.Graveyard)]
    [InlineData(false, "20:20", Zone.Library)]
    public void Knowledge_Exploitation_casts_from_the_opponents_library_and_shuffles_it(bool yes, string lives, Zone zone)
    {
        var game = Start(new Picks("Lightning Bolt|P1", no: yes ? null : "cast"));
        var cards = Stack(game, P1, "Serra Angel", "Lightning Bolt");
        Play(game, "Knowledge Exploitation", "{5}{U}{U}");
        Assert.Equal((lives, "Library", zone), (Lives(game), Zones(game, cards[0]), In(game, cards[1])));
        Assert.Contains(game.Log.OfType<LibraryShuffled>().Skip(2), x => x.Player == P1);
    }

    [Theory]
    [InlineData("Rogue", true)]
    [InlineData("Bear", false)]
    public void Knowledge_Exploitation_has_a_prowl_cost(string type, bool prowls)
    {
        var game = Start(new Picks("Lightning Bolt|P1"));
        Top(game, "Lightning Bolt", P1);
        var mine = Mine(game, type: type);
        var card = Put(game, "Knowledge Exploitation", zone: Zone.Hand);
        Fight(game, [mine]);
        Begin(game, Step.Main2);
        Assert.Equal(prowls, Ways(game, card, "{3}{U}").Count > 0);
        if (!prowls) return;
        As(game, card, "with prowl", "{3}{U}");
        Assert.Equal("20:15", Lives(game));
    }

    [Fact]
    public void Opera_Love_Song_lends_two_cards_until_your_next_end_step()
    {
        var game = Start(new Picks(says: "exile the top two"));
        Turn(game, P1);
        var cards = Stack(game, P0, "Shock", "Forest", "Shock");
        Play(game, "Opera Love Song", "{1}{R}");
        Assert.Equal(("Exile,Exile,Library", true, false), (Zones(game, cards), CanCast(game, cards[0]), CanCast(game, cards[1])));
        Turn(game, P0);
        Assert.Equal((true, true), (CanCast(game, cards[0]), CanCast(game, cards[1])));
        Begin(game, Step.End);
        Assert.False(CanCast(game, cards[0]));
    }

    [Theory]
    [InlineData("Mine|Foe", "4/9,4/9,2/9")]
    [InlineData("Foe", "2/9,4/9,2/9")]
    public void Opera_Love_Song_gives_one_or_two_creatures_two_power(string wants, string sizes)
    {
        var game = Start(new Picks(wants, "one or two"));
        ObjectId[] all = [Mine(game), Foe(game), Foe(game, "Other")];
        Play(game, "Opera Love Song", "{1}{R}");
        Assert.Equal(sizes, string.Join(",", all.Select(x => PT(game, x))));
        Turn(game, P1);
        Assert.Equal("2/9", PT(game, all[1]));
    }

    [Theory]
    [InlineData(true, "Foe>Mine")]
    [InlineData(false, "")]
    public void Academic_Dispute_makes_a_creature_block_and_may_give_it_reach(bool reach, string blocks)
    {
        var game = Start(new Picks("Foe", no: reach ? "Learn" : "reach"));
        var (mine, foe, _) = (Mine(game, keywords: "Flying"), Foe(game), Foe(game, "Other", keywords: "Reach"));
        Play(game, "Academic Dispute", "{R}");
        Assert.Equal((reach, blocks), (Has(game, foe, "Reach"), Blocks(game, [mine])));
        Turn(game, P1);
        Assert.False(Has(game, foe, "Reach"));
    }

    [Theory]
    [InlineData("Foe;Environmental Sciences", "Hand,Outside,Hand", 2)]
    [InlineData("Foe;Serra Angel", "Outside,Outside,Graveyard", 1)]
    public void Academic_Dispute_learns(string wants, string zones, int hand)
    {
        var game = Start(new Picks(wants, no: hand == 1 ? "Lesson" : null));
        Foe(game);
        ObjectId[] all = [Outside(game, "Environmental Sciences"), Outside(game, "Shock"), Put(game, "Serra Angel", zone: Zone.Hand)];
        Play(game, "Academic Dispute", "{R}");
        Assert.Equal((zones, hand), (Zones(game, all), Hand(game)));
    }

    [Theory]
    [InlineData(true, "3/10", 1)]
    [InlineData(false, "2/9", 2)]
    public void Shed_Weakness_gives_two_and_may_remove_a_minus_counter(bool yes, string size, int left)
    {
        var game = Start(new Picks("Mine", yes: yes));
        var mine = Mine(game);
        Count(game, mine, "-1/-1", 2);
        Play(game, "Shed Weakness", "{G}");
        Assert.Equal((size, left), (PT(game, mine), Counters(game, mine, "-1/-1")));
        Turn(game, P1);
        Assert.Equal($"{2 - left}/{9 - left}", PT(game, mine));
    }

    [Theory]
    [InlineData(true, "Battlefield,Library,Battlefield,Library", Zone.Graveyard)]
    [InlineData(false, "Hand,Library,Hand,Library", Zone.Battlefield)]
    public void Thunderous_Debut_finds_two_creatures_and_bargained_puts_them_down(bool bargained, string zones, Zone rock)
    {
        var game = Start(new Picks("Rock|Serra Angel|Ohran Viper|Shock|Boreal Druid", no: bargained ? null : "Bargain:"));
        var gem = Rock(game, P0);
        var deep = Top(game, "Serra Angel");
        for (var i = 0; i < 17; i++) Top(game, "Forest");
        var cards = Stack(game, P0, "Serra Angel", "Shock", "Ohran Viper");
        Play(game, "Thunderous Debut", "{6}{G}{G}");
        Assert.Equal((zones, rock), (Zones(game, [.. cards, deep]), In(game, gem)));
        Assert.True(game.Log.OfType<LibraryShuffled>().Last() is { Player: var who, Order.Count: > 50 } && who == P0);
    }

    [Theory]
    [InlineData(true, true, "7/14", 0)]
    [InlineData(false, true, "5/12", 1)]
    [InlineData(true, false, "5/12", 0)]
    public void Insatiable_Appetite_gives_five_for_a_Food_else_three(bool yes, bool had, string size, int foods)
    {
        var game = Start(new Picks("Mine|Food", yes: yes));
        var mine = Mine(game);
        if (had) game.Emit(new Tapped(Enter(game, "Gilded Goose")));
        Play(game, "Insatiable Appetite", "{1}{G}");
        Assert.Equal((size, foods), (PT(game, mine), Tokens(game).Count));
        Turn(game, P1);
        Assert.Equal("2/9", PT(game, mine));
    }

    [Fact]
    public void Fae_of_Wishes_returns_for_two_discarded_cards()
    {
        var game = Start();
        var fae = Put(game, "Fae of Wishes // Granted", zone: Zone.Hand);
        game.Take(Ways(game, fae, "{1}{U}").Single(), P0);
        Settle(game);
        Assert.Equal(("1/4 Blue Creature Faerie Wizard", true), (Looks(game, fae), Has(game, fae, "Flying")));
        var one = Put(game, "Shock", zone: Zone.Hand);
        Assert.False(Offered(game, fae, "{1}{U}"));
        var two = Put(game, "Shock", zone: Zone.Hand);
        Pay(game, fae, "{1}{U}");
        Assert.Equal("Hand,Graveyard,Graveyard", Zones(game, fae, one, two));
    }

    [Theory]
    [InlineData("Serra Angel|Shock", "Outside,Hand")]
    [InlineData("Nothing", "Outside,Outside")]
    public void Granted_fetches_a_noncreature_card_and_the_Fae_is_cast_from_exile(string wants, string zones)
    {
        var game = Start(new Picks(wants));
        ObjectId[] outside = [Outside(game, "Serra Angel"), Outside(game, "Shock")];
        var fae = Put(game, "Fae of Wishes // Granted", zone: Zone.Hand);
        game.Take(Ways(game, fae, "{3}{U}").Single(x => Game.AlternativeName(x.Alternative) is not null || x.Alternative != -1), P0);
        Settle(game);
        Assert.Equal((0, zones, Zone.Exile), (game.P0().Pool.Total, Zones(game, outside), In(game, fae)));
        game.Take(Ways(game, fae, "{1}{U}").Single(), P0);
        Settle(game);
        Assert.Equal("1/4 Blue Creature Faerie Wizard", Looks(game, fae));
    }

    [Theory]
    [InlineData("Shock|Serra Angel|Bonesplitter", "Outside,Outside,Hand,Outside")]
    [InlineData("Shock|Serra Angel|Pacifism", "Outside,Outside,Outside,Hand")]
    public void Golden_Wish_fetches_an_artifact_or_enchantment_and_is_exiled(string wants, string zones)
    {
        var game = Start(new Picks(wants));
        ObjectId[] outside = [Outside(game, "Shock"), Outside(game, "Serra Angel"), Outside(game, "Bonesplitter"), Outside(game, "Pacifism")];
        var wish = Play(game, "Golden Wish", "{3}{W}{W}");
        Assert.Equal((zones, Zone.Exile), (Zones(game, outside), In(game, wish)));
    }

    [Theory]
    [InlineData("One|Two|Angel|Three", "Hand,Library,Hand,Library", false)]
    [InlineData("Two", "Library,Library,Hand,Library", true)]
    public void For_the_Ancestors_takes_any_number_of_the_chosen_type(string wants, string zones, bool again)
    {
        var game = Start(new Picks(wants, "Elf"));
        var cards = Stack(game, P0, Creature("One", type: "Elf"), Creature("Angel", type: "Angel"), Creature("Two", type: "Elf"), Named("Shock"), Named("Shock"), Named("Shock"), Creature("Three", type: "Elf"));
        if (again) Again(game, Put(game, "For the Ancestors", zone: Zone.Graveyard), "{3}{G}");
        else Play(game, "For the Ancestors", "{2}{G}");
        Assert.Equal((zones, cards[6]), (Zones(game, cards[..4]), game.P0().Library[0]));
    }

    [Theory]
    [InlineData("Bonesplitter|Darksteel Ingot|Serra Angel", "Hand,Library,Hand,Library")]
    [InlineData("Serra Angel|Darksteel Ingot", "Library,Library,Hand,Library")]
    public void Reality_Heist_costs_less_for_artifacts_and_finds_two(string wants, string zones)
    {
        var game = Start(new Picks(wants));
        (_, _, _, _) = (Rock(game, P0), Rock(game, P0), Rock(game, P0), Rock(game, P1));
        var cards = Stack(game, P0, "Bonesplitter", "Serra Angel", "Darksteel Ingot", "Sol Ring", "Shock", "Shock", "Shock", "Bonesplitter");
        Play(game, "Reality Heist", "{2}{U}{U}");
        Assert.Equal((zones, cards[7]), (Zones(game, cards[..4]), game.P0().Library[0]));
    }

    [Fact]
    public void You_Meet_in_a_Tavern_forms_a_party_of_any_number_of_creatures()
    {
        var game = Start(new Picks("Serra Angel|Ohran Viper|Shock|Boreal Druid", "party"));
        var cards = Stack(game, P0, "Serra Angel", "Shock", "Ohran Viper", "Forest", "Boreal Druid", "Serra Angel");
        Play(game, "You Meet in a Tavern", "{2}{G}{G}");
        Assert.Equal(("Hand,Library,Hand,Library,Hand,Library", cards[5]), (Zones(game, cards), game.P0().Library[0]));
    }

    [Fact]
    public void You_Meet_in_a_Tavern_or_starts_a_brawl()
    {
        var game = Start(new Picks(says: "brawl"));
        ObjectId[] all = [Mine(game), Mine(game), Foe(game)];
        Play(game, "You Meet in a Tavern", "{2}{G}{G}");
        Assert.Equal("4/11,4/11,2/9", string.Join(",", all.Select(x => PT(game, x))));
        Turn(game, P1);
        Assert.Equal("2/9", PT(game, all[0]));
    }

    [Theory]
    [InlineData("Foe;Count|Bat|Tired", "1,1,0", "True,True,True,False")]
    [InlineData("Foe;Bat", "0,1,0", "False,True,True,False")]
    public void Urge_to_Feed_shrinks_one_and_feeds_the_Vampires_tapped(string wants, string counters, string taps)
    {
        var game = Start(new Picks(wants));
        ObjectId[] all = [Mine(game, "Count", type: "Vampire"), Mine(game, "Bat", type: "Vampire"), Mine(game, "Tired", type: "Vampire"), Mine(game)];
        game.Emit(new Tapped(all[2]));
        var (foe, other) = (Foe(game, toughness: 3), Foe(game, "Count", type: "Vampire"));
        Play(game, "Urge to Feed", "{B}{B}");
        Assert.Equal((counters, taps, Zone.Graveyard, 0), (string.Join(",", all[..3].Select(x => Counters(game, x))), string.Join(",", all.Select(x => Tapped(game, x))), In(game, foe), Counters(game, other)));
    }

    [Fact]
    public void Urge_to_Feed_lasts_this_turn()
    {
        var game = Start(new Picks("Foe", yes: false));
        var (foe, bat) = (Foe(game, power: 4), Mine(game, type: "Vampire"));
        Play(game, "Urge to Feed", "{B}{B}");
        Assert.Equal(("1/6", false), (PT(game, foe), Tapped(game, bat)));
        Turn(game, P1);
        Assert.Equal("4/9", PT(game, foe));
    }

    [Theory]
    [InlineData(true, "1:1")]
    [InlineData(false, "3:1")]
    public void Chain_of_Smog_takes_two_cards_and_may_be_answered(bool copies, string hands)
    {
        var game = Start(new Picks("P1", no: "copy"), new Picks("P0", yes: copies));
        for (var i = 0; i < 3; i++) (_, _) = (Put(game, "Shock", P0, Zone.Hand), Put(game, "Shock", P1, Zone.Hand));
        Play(game, "Chain of Smog", "{1}{B}");
        Assert.Equal(hands, Hands(game));
    }

    [Theory]
    [InlineData("Serra Angel|Shock|Bonesplitter", "Exile,Hand,Hand,Battlefield")]
    [InlineData("Nothing", "Exile,Hand,Hand,Hand")]
    public void Divine_Gambit_exiles_and_its_controller_may_put_a_permanent(string wants, string zones)
    {
        var game = Start(new Picks("Mine|Relic"), new Picks(wants.Replace("Serra Angel|", "")));
        ObjectId[] all = [Rock(game, P1, "Relic"), .. PutAll(game, P1, Zone.Hand, "Serra Angel", "Shock", "Bonesplitter")];
        (_, _) = (Mine(game), Put(game, "Serra Angel", zone: Zone.Hand));
        Play(game, "Divine Gambit", "{W}{W}");
        Assert.Equal((zones, 1, 1), (Zones(game, all), Hand(game), game.State.Battlefield.Count(x => x.Controller == P0)));
        if (zones.Contains("Battlefield")) Assert.Equal(P1, Whose(game, all[3]));
    }

    [Theory]
    [InlineData("Jace Beleren|Shock|Plains", "Library,Hand,Hand,Battlefield")]
    [InlineData("Nothing", "Library,Hand,Hand,Hand")]
    public void Metamorphose_puts_a_permanent_on_top_and_lets_its_controller_put_another(string wants, string zones)
    {
        var game = Start(new Picks("Mine|Relic"), new Picks(wants));
        ObjectId[] all = [Rock(game, P1, "Relic"), .. PutAll(game, P1, Zone.Hand, "Jace Beleren", "Shock", "Plains")];
        Mine(game);
        Play(game, "Metamorphose", "{1}{U}");
        Assert.Equal((zones, all[0]), (Zones(game, all), game.P1().Library[0]));
    }

    static void Half(Game game, ObjectId card, string mana, Func<CastSpell, bool> which = null)
    {
        foreach (var less in TooLittle(mana)) Assert.DoesNotContain(Ways(game, card, less), x => which is null || which(x));
        game.Take(Ways(game, card, mana).First(which ?? (_ => true)), P0);
        Assert.Equal(0, game.P0().Pool.Total);
        Settle(game);
    }

    static bool Out(Game game, ObjectId id) => game.State.Object(id) is { Zone: Zone.Battlefield, PhasedOut: true };

    [Fact]
    public void Gallifrey_Falls_deals_four_to_each_and_exiles_who_would_die_this_turn()
    {
        var game = Start();
        var (small, big, free, jace) = (Foe(game, toughness: 4), Mine(game), Foe(game), Put(game, "Jace Beleren", P1));
        Half(game, Put(game, "Gallifrey Falls // No More", zone: Zone.Hand), "{4}{R}{R}");
        var late = Foe(game, "Late");
        Assert.Equal((Zone.Exile, 4, 4, Zone.Battlefield), (In(game, small), Damage(game, big), Damage(game, free), In(game, jace)));
        Dies(game, big);
        Dies(game, late);
        Turn(game, P1);
        Dies(game, free);
        Assert.Equal("Exile,Graveyard,Graveyard", Zones(game, big, late, free));
    }

    [Fact]
    public void No_More_phases_out_any_number_of_your_creatures_until_your_next_untap()
    {
        var game = Start(new Picks("One|Two|Foe"));
        ObjectId[] all = [Mine(game, "One"), Mine(game, "Two"), Mine(game, "Three"), Foe(game)];
        Half(game, Put(game, "Gallifrey Falls // No More", zone: Zone.Hand), "{2}{W}", x => x.Alternative != Game.FusedCast);
        string Gone() => string.Concat(all.Select(x => Out(game, x) ? "o" : "i"));
        Assert.Equal("ooii", Gone());
        Turn(game, P1);
        Assert.Equal("ooii", Gone());
        Turn(game, P0);
        Assert.Equal("iiii", Gone());
    }

    [Fact]
    public void Gallifrey_Falls_and_No_More_are_fused()
    {
        var game = Start(new Picks("Mine"));
        var (mine, other, foe) = (Mine(game, toughness: 4), Mine(game, "Other", toughness: 4), Foe(game, toughness: 4));
        Half(game, Put(game, "Gallifrey Falls // No More", zone: Zone.Hand), "{6}{W}{R}{R}", x => x.Alternative == Game.FusedCast);
        Assert.Equal((true, Zone.Exile, Zone.Exile), (Out(game, mine), In(game, other), In(game, foe)));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal((Zone.Battlefield, false, 0), (In(game, mine), Out(game, mine), Damage(game, mine)));
    }

    [Fact]
    public void Clever_Concealment_hides_any_nonland_permanents_with_what_they_wear()
    {
        var game = Start(new Picks("Mine|Gem|Forest|Foe|Relic"));
        var (mine, gem, land, blade, foe, relic) = (Mine(game), Rock(game, P0, "Gem"), Put(game, "Forest"), Put(game, "Bonesplitter"), Foe(game), Rock(game, P1, "Relic"));
        game.Emit(new Tapped(land));
        game.Emit(new Tapped(mine));
        game.Emit(new Attached(blade, mine));
        Play(game, "Clever Concealment", "{2}{W}{W}");
        Assert.Equal((true, true, true, false, false, false), (Out(game, mine), Out(game, gem), Out(game, blade), Out(game, land), Out(game, foe), Out(game, relic)));
        Turn(game, P1);
        Assert.True(Out(game, mine));
        Turn(game, P0);
        Assert.Equal((false, false, "4/9", mine), (Out(game, mine), Out(game, blade), PT(game, mine), game.State.Object(blade).AttachedTo));
    }

    [Theory]
    [InlineData("{W}", "{1}{W}{W}", true)]
    [InlineData("{G}", "{1}{W}{W}", true)]
    [InlineData("{G}", "{2}{W}", false)]
    [InlineData("{W}", "{2}{W}", true)]
    public void Clever_Concealment_is_convoked(string cost, string mana, bool castable)
    {
        var game = Start(new Picks("Mine"));
        var mine = Mine(game, cost: cost);
        var card = Put(game, "Clever Concealment", zone: Zone.Hand);
        Assert.Equal(castable, Ways(game, card, mana).Count > 0);
        if (!castable) return;
        game.Take(Ways(game, card, mana).First(), P0);
        Assert.True(Tapped(game, mine));
        Settle(game);
        Assert.True(Out(game, mine));
    }

    [Theory]
    [InlineData("{2}{U}", "Foe|Mine|Other", "o,o,i", 0)]
    [InlineData("{U}", "Fog|Shock;Foe|Mine|Other", "o,o,i", 1)]
    [InlineData("{1}{U}", "Foe|Mine|Other", "o,i,i", 0)]
    public void March_of_Swirling_Mist_phases_out_up_to_x_and_is_paid_with_blue_cards(string mana, string wants, string states, int exiled)
    {
        var game = Start(new Picks(wants, number: mana == "{1}{U}" ? 1 : 2, yes: exiled > 0));
        ObjectId[] all = [Foe(game), Mine(game), Foe(game, "Other")];
        var (blue, red) = (Put(game, Thing("Fog", "{U}", "Instant"), P0, Zone.Hand), Put(game, "Shock", zone: Zone.Hand));
        var card = Put(game, "March of Swirling Mist", zone: Zone.Hand);
        game.Take(Ways(game, card, mana).First(), P0);
        Settle(game);
        Assert.Equal((states, 0), (string.Join(",", all.Select(x => Out(game, x) ? "o" : "i")), game.P0().Pool.Total));
        Assert.Equal((exiled > 0 ? Zone.Exile : Zone.Hand, Zone.Hand), (In(game, blue), In(game, red)));
        Turn(game, P1);
        Assert.Equal(states.Split(',')[1] == "o", Out(game, all[1]));
        Assert.False(Out(game, all[0]));
    }

    [Theory]
    [InlineData("Foe", false)]
    [InlineData("Dark", true)]
    public void Divine_Smite_phases_out_an_opponents_creature_or_exiles_a_black_one(string wants, bool exiled)
    {
        var game = Start(new Picks("Mine|" + wants));
        (_, _, _) = (Mine(game), Foe(game), Foe(game, "Dark", cost: "{B}{G}"));
        var target = game.State.Battlefield.Single(x => x.Card.Name == wants).Id;
        Play(game, "Divine Smite", "{1}{W}");
        Assert.Equal((exiled ? Zone.Exile : Zone.Battlefield, !exiled), (In(game, target), Out(game, target)));
        Turn(game, P1);
        Assert.Equal((exiled ? Zone.Exile : Zone.Battlefield, false), (In(game, target), Out(game, target)));
    }

    [Fact]
    public void Divine_Smite_hits_a_planeswalker()
    {
        var game = Start(new Picks("Jace Beleren"));
        var jace = Put(game, "Jace Beleren", P1);
        Play(game, "Divine Smite", "{1}{W}");
        Assert.True(Out(game, jace));
    }

    [Fact]
    public void Shadow_of_Doubt_stops_every_search_this_turn_and_draws()
    {
        var game = Start(new Picks("Forest"), new Picks("Plains"));
        Play(game, "Shadow of Doubt", "{U}{B}");
        Assert.Equal((1, 39), (Hand(game), Library(game)));
        Cast(game, "Rampant Growth");
        Assert.Equal((0, 39), (On(game, "Forest"), Library(game)));
        Turn(game, P1);
        Cast(game, "Rampant Growth", P1);
        Assert.Equal(1, On(game, "Plains", P1));
    }

    [Theory]
    [InlineData("{U}{U}")]
    [InlineData("{B}{B}")]
    public void Shadow_of_Doubt_is_paid_in_either_color_and_stops_the_opponent_too(string mana)
    {
        var game = Start(null, new Picks("Plains"));
        Turn(game, P1);
        Play(game, "Shadow of Doubt", mana);
        Cast(game, "Rampant Growth", P1);
        Assert.Equal(0, On(game, "Plains", P1));
    }

    [Fact]
    public void Roar_of_Reclamation_returns_each_players_artifacts_to_them()
    {
        var game = Start();
        ObjectId[] all = [.. PutAll(game, P0, Zone.Graveyard, "Bonesplitter", "Darksteel Myr", "Serra Angel"), .. PutAll(game, P1, Zone.Graveyard, "Bonesplitter", "Shock")];
        Play(game, "Roar of Reclamation", "{5}{W}{W}");
        Assert.Equal("Battlefield,Battlefield,Graveyard,Battlefield,Graveyard", Zones(game, all));
        Assert.Equal((P0, P1), (Whose(game, all[0]), Whose(game, all[3])));
    }

    [Theory]
    [InlineData("{3}{W}{W}{B}")]
    [InlineData("{3}{B}{B}{B}")]
    public void Pyrrhic_Revival_returns_each_players_creatures_shrunken(string mana)
    {
        var game = Start();
        ObjectId[] all = [.. PutAll(game, P0, Zone.Graveyard, "Serra Angel", "Bonesplitter"), Put(game, Bear, P1, Zone.Graveyard), Put(game, Creature("Tiny", 1, 1), P1, Zone.Graveyard), Mine(game)];
        Play(game, "Pyrrhic Revival", mana);
        Assert.Equal(("Battlefield,Graveyard,Battlefield,Graveyard,Battlefield", "3/3", "1/1", "2/9", P1), (Zones(game, all), PT(game, all[0]), PT(game, all[2]), PT(game, all[4]), Whose(game, all[2])));
        Assert.Equal(1, Counters(game, all[0], "-1/-1"));
    }

    [Fact]
    public void Second_Sunrise_returns_what_left_the_battlefield_for_a_graveyard_this_turn()
    {
        var game = Start();
        var old = Mine(game, "Old");
        Dies(game, old);
        Turn(game, P1);
        Turn(game, P0);
        ObjectId[] dead = [Mine(game), Put(game, "Forest"), Foe(game), Put(game, "Pacifism", P1), Put(game, "Jace Beleren"), Rock(game, P1)];
        foreach (var id in dead) game.MoveToZone(id, Zone.Graveyard);
        var discarded = Put(game, "Serra Angel", zone: Zone.Graveyard);
        Assert.Equal(Zone.Graveyard, In(game, dead[3]));
        Play(game, "Second Sunrise", "{1}{W}{W}");
        Assert.Equal("Battlefield,Battlefield,Battlefield,Battlefield,Graveyard,Battlefield", Zones(game, [.. dead[..3], dead[5], dead[4], dead[5]]));
        Assert.Equal("Graveyard,Graveyard", Zones(game, old, discarded));
        Assert.Equal((P0, P1), (Whose(game, dead[0]), Whose(game, dead[2])));
    }

    [Theory]
    [InlineData(40, 2)]
    [InlineData(1, 1)]
    public void Lost_Hours_puts_a_nonland_card_third_from_the_top(int library, int place)
    {
        var game = Start(new Picks("P1;Plains|Serra Angel"));
        foreach (var id in game.P1().Library.Skip(library)) game.MoveToZone(id, Zone.Exile);
        var hand = PutAll(game, P1, Zone.Hand, "Shock", "Plains", "Serra Angel");
        Play(game, "Lost Hours", "{1}{B}");
        Assert.Equal(("Hand,Hand,Library", "Plains,Serra Angel,Shock", place), (Zones(game, hand), Shown(game, null), game.P1().Library.IndexOf(hand[2])));
    }

    [Theory]
    [InlineData("P1", "Graveyard,Exile,Exile,Graveyard")]
    [InlineData("P0", "Exile,Graveyard,Graveyard,Graveyard")]
    public void Mudhole_exiles_the_lands_of_one_graveyard(string wants, string zones)
    {
        var game = Start(new Picks(wants));
        ObjectId[] all = [Put(game, "Forest", zone: Zone.Graveyard), .. PutAll(game, P1, Zone.Graveyard, "Plains", "Karplusan Forest", "Shock")];
        Play(game, "Mudhole", "{2}{R}");
        Assert.Equal(zones, Zones(game, all));
    }

    [Theory]
    [InlineData("P1", "Graveyard,Exile,Exile,Graveyard")]
    [InlineData("P0", "Exile,Graveyard,Graveyard,Graveyard")]
    public void Tombfire_exiles_the_cards_with_flashback_of_one_graveyard(string wants, string zones)
    {
        var game = Start(new Picks(wants));
        ObjectId[] all = [Put(game, "Think Twice", zone: Zone.Graveyard), .. PutAll(game, P1, Zone.Graveyard, "Think Twice", "Faithless Looting", "Shock")];
        Play(game, "Tombfire", "{B}");
        Assert.Equal(zones, Zones(game, all));
    }

    [Theory]
    [InlineData("{3}{G}", "One|Two", "Exile,Battlefield,Battlefield,Battlefield")]
    [InlineData("{3}{G}", "Three|Two", "Battlefield,Exile,Battlefield,Battlefield")]
    [InlineData("{1}{G}", "One|Two|Three", "Battlefield,Battlefield,Battlefield,Exile")]
    public void Blot_Out_exiles_a_creature_or_planeswalker_of_the_greatest_mana_value_the_opponent_chooses(string cost, string wants, string zones)
    {
        var game = Start(null, new Picks(wants));
        ObjectId[] all = [Foe(game, "One", cost: cost, keywords: "Hexproof"), Foe(game, "Two", cost: cost), Foe(game, "Three", cost: "{G}"), Put(game, "Jace Beleren", P1)];
        (_, _) = (Rock(game, P1, cost: "{7}"), Mine(game, cost: "{7}"));
        Play(game, "Blot Out", "{2}{B}");
        Assert.Equal((zones, 2), (Zones(game, all), game.State.Battlefield.Count(x => x.Card.Name is "Rock" or "Mine")));
    }

    [Fact]
    public void Ruthless_Negotiation_exiles_a_card_of_the_opponents_choice_and_draws_from_the_graveyard()
    {
        var game = Start(null, new Picks("Shock|Serra Angel"));
        var hand = PutAll(game, P1, Zone.Hand, "Serra Angel", "Shock", "Forest");
        var card = Play(game, "Ruthless Negotiation", "{B}");
        Assert.Equal(("Hand,Exile,Hand", 0), (Zones(game, hand), Hand(game)));
        Again(game, card, "{4}{B}");
        Assert.Equal(("Exile,Exile,Hand", 1), (Zones(game, hand), Hand(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Strategic_Betrayal_exiles_a_creature_of_the_opponents_choice_and_their_graveyard(bool creatures)
    {
        var game = Start(null, new Picks("Two"));
        ObjectId[] foes = creatures ? [Foe(game, "One"), Foe(game, "Two")] : [];
        var grave = PutAll(game, P1, Zone.Graveyard, "Shock", "Forest");
        var mine = Put(game, "Shock", zone: Zone.Graveyard);
        Play(game, "Strategic Betrayal", "{1}{B}");
        Assert.Equal((creatures ? "Battlefield,Exile" : "", "Exile,Exile", Zone.Graveyard), (Zones(game, foes), Zones(game, grave), In(game, mine)));
    }

    static int Shuffles(Game game, PlayerId of) => game.Log.OfType<LibraryShuffled>().Count(x => x.Player == of);

    [Fact]
    public void Mnemonic_Nexus_shuffles_both_graveyards_away()
    {
        var game = Start();
        ObjectId[] all = [.. PutAll(game, P0, Zone.Graveyard, "Shock", "Forest"), .. PutAll(game, P1, Zone.Graveyard, "Shock")];
        var (mine, theirs) = (Shuffles(game, P0), Shuffles(game, P1));
        var card = Play(game, "Mnemonic Nexus", "{3}{U}");
        Assert.Equal(("Library,Library,Library", 42, 41, Zone.Graveyard), (Zones(game, all), Library(game), Library(game, P1), In(game, card)));
        Assert.True(Shuffles(game, P0) > mine && Shuffles(game, P1) > theirs);
    }

    [Theory]
    [InlineData("P1", "Graveyard,Library")]
    [InlineData("P0", "Library,Graveyard")]
    public void Blessed_Respite_shuffles_one_graveyard_away_and_prevents_combat_damage(string wants, string zones)
    {
        var game = Start(new Picks(wants));
        ObjectId[] all = [Put(game, "Shock", zone: Zone.Graveyard), Put(game, "Shock", P1, Zone.Graveyard)];
        var (mine, free, foe) = (Mine(game), Mine(game), Foe(game));
        Play(game, "Blessed Respite", "{1}{G}");
        Assert.Equal(zones, Zones(game, all));
        Fight(game, [mine, free], (foe, mine));
        Assert.Equal(("0,0,0", "20:20"), (Hurt(game, mine, free, foe), Lives(game)));
        Hit(game, mine, P1, 2, combat: false);
        Assert.Equal(18, Life(game, P1));
    }

    [Theory]
    [InlineData("Plains", "Library,Hand")]
    [InlineData("Shock", "Hand,Library")]
    public void Perish_the_Thought_shuffles_a_card_you_choose_into_the_library(string wants, string zones)
    {
        var game = Start(new Picks(wants));
        var hand = PutAll(game, P1, Zone.Hand, "Plains", "Shock");
        var before = Shuffles(game, P1);
        Play(game, "Perish the Thought", "{2}{B}");
        Assert.Equal((zones, "Plains,Shock", before + 1), (Zones(game, hand), Shown(game, null), Shuffles(game, P1)));
    }

    [Theory]
    [InlineData("Relic", "Library,Battlefield,Battlefield")]
    [InlineData("Idol", "Battlefield,Library,Battlefield")]
    public void Deglamer_shuffles_an_artifact_or_enchantment_into_its_owners_library(string wants, string zones)
    {
        var game = Start(new Picks("Foe|" + wants));
        ObjectId[] all = [Rock(game, P1, "Relic"), Rock(game, P0, "Idol", types: "Enchantment"), Foe(game)];
        game.Emit(new ControlChanged(all[0], P0));
        Play(game, "Deglamer", "{1}{G}");
        Assert.Equal((zones, wants == "Relic" ? 41 : 40), (Zones(game, all), Library(game, P1)));
    }

    [Fact]
    public void Healing_Grace_gains_three_and_prevents_three_from_the_source_chosen()
    {
        var game = Start(new Picks("P0;Foe"));
        var (foe, other) = (Foe(game), Foe(game, "Other"));
        Play(game, "Healing Grace", "{W}");
        Assert.Equal(23, Life(game));
        Hit(game, other, P0, 2);
        Assert.Equal(21, Life(game));
        Hit(game, foe, P0, 2);
        Assert.Equal(21, Life(game));
        Hit(game, foe, P0, 2, combat: false);
        Assert.Equal(20, Life(game));
        Hit(game, foe, P0, 2);
        Assert.Equal(18, Life(game));
    }

    [Theory]
    [InlineData(false, 2)]
    [InlineData(true, 5)]
    public void Healing_Grace_shields_a_creature_this_turn(bool later, int hurt)
    {
        var game = Start(new Picks("Mine;Foe"));
        var (foe, mine) = (Foe(game), Mine(game));
        Play(game, "Healing Grace", "{W}");
        if (later) Turn(game, P1);
        Hit(game, foe, mine, 5);
        Assert.Equal(hurt, Damage(game, mine));
    }

    [Fact]
    public void Serene_Sunset_keeps_x_creatures_from_dealing_combat_damage()
    {
        var game = Start(new Picks("One|Foe"));
        var (one, two, free, foe) = (Mine(game, "One"), Mine(game, "Two"), Mine(game, "Free", 3), Foe(game, toughness: 12));
        PlayX(game, "Serene Sunset", "{2}{G}");
        Fight(game, [one, two, free], (foe, two));
        Assert.Equal(("0,0,0,2", "20:17"), (Hurt(game, one, two, free, foe), Lives(game)));
    }

    [Fact]
    public void Serene_Sunset_doesnt_protect_its_targets()
    {
        var game = Start(new Picks("Mine"));
        var (mine, foe) = (Mine(game), Foe(game));
        PlayX(game, "Serene Sunset", "{1}{G}");
        Fight(game, [mine], (foe, mine));
        Assert.Equal("2,0", Hurt(game, mine, foe));
        Hit(game, mine, P1, 2, combat: false);
        Assert.Equal(18, Life(game, P1));
    }

    [Fact]
    public void Encircling_Fissure_prevents_the_combat_damage_of_the_opponents_creatures_even_later_ones()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        Turn(game, P1);
        Play(game, "Encircling Fissure", "{2}{W}");
        var late = Foe(game, "Late");
        Fight(game, [foe, late], (mine, foe));
        Assert.Equal(("0,2", "20:20"), (Hurt(game, mine, foe), Lives(game)));
        Turn(game, P0);
        Turn(game, P1);
        Fight(game, [foe, late], (mine, foe));
        Assert.Equal(("2,2", "18:20"), (Hurt(game, mine, foe), Lives(game)));
    }

    [Fact]
    public void Encircling_Fissure_awakens_a_land()
    {
        var game = Start(new Picks("P1|Forest"));
        var land = Put(game, "Forest");
        game.Emit(new Tapped(land));
        var card = Put(game, "Encircling Fissure", zone: Zone.Hand);
        As(game, card, "with awaken", "{4}{W}");
        Assert.Equal(("2/2 Colorless Creature Land Elemental Forest", 2, true, "G"), (Looks(game, land), Counters(game, land), Has(game, land, "Haste"), TapsFor(game, land)));
        var foe = Foe(game);
        Hit(game, foe, P0, 2);
        Assert.Equal(20, Life(game));
    }

    [Theory]
    [InlineData("Foe;Mine", "2,2,0,0", "18:20")]
    [InlineData("Foe;Foe", "0,2,2,0", "18:20")]
    public void Azorius_Ploy_stops_the_damage_by_one_creature_and_to_another(string wants, string hurt, string lives)
    {
        var game = Start(new Picks(wants));
        var (foe, other, free) = (Foe(game), Foe(game, "Other"), Foe(game, "Free"));
        var (mine, second) = (Mine(game), Mine(game, "Second"));
        Turn(game, P1);
        Play(game, "Azorius Ploy", "{1}{W}{W}{U}");
        Fight(game, [foe, other, free], (second, foe), (mine, other));
        Assert.Equal(lives, Lives(game));
        Assert.Equal(hurt, Hurt(game, foe, other, mine, second));
    }

    [Fact]
    public void Harmless_Assault_prevents_the_damage_of_attackers_not_of_blockers()
    {
        var game = Start();
        var (mine, foe, free) = (Mine(game), Foe(game), Foe(game));
        Turn(game, P1);
        Play(game, "Harmless Assault", "{2}{W}{W}");
        Fight(game, [foe, free], (mine, foe));
        Assert.Equal(("0,2", "20:20"), (Hurt(game, mine, foe), Lives(game)));
    }

    [Fact]
    public void Restrain_stops_one_attacker_and_draws()
    {
        var game = Start(new Picks("Home|Foe"));
        var (foe, free, _) = (Foe(game), Foe(game, "Free", 3), Foe(game, "Home"));
        Turn(game, P1);
        Combat(game, Step.BeginCombat, [foe, free]);
        Combat(game, Step.DeclareAttackers, [foe, free]);
        Play(game, "Restrain", "{2}{W}");
        Assert.Equal(1, Hand(game));
        Combat(game, Step.DeclareBlockers, [foe, free]);
        Combat(game, Step.CombatDamage, [foe, free]);
        Assert.Equal("17:20", Lives(game));
    }

    [Fact]
    public void Fog_of_War_gains_for_each_creature_and_stops_those_of_power_three_or_less()
    {
        var game = Start();
        var (weak, strong, grown, _) = (Foe(game, power: 3), Foe(game, "Strong", 4), Foe(game, "Grown", 3), Mine(game));
        Turn(game, P1);
        Play(game, "Fog of War", "{2}{G}");
        Assert.Equal("24:20", Lives(game));
        Count(game, grown, "+1/+1", 2);
        Fight(game, [weak, strong, grown]);
        Assert.Equal("15:20", Lives(game));
    }

    [Theory]
    [InlineData("Tanglesap", "{1}{G}", "17:20")]
    [InlineData("Hindervines", "{2}{G}", "16:20")]
    public void Tanglesap_and_Hindervines_let_only_some_creatures_deal_combat_damage(string card, string mana, string lives)
    {
        var game = Start();
        var (plain, trample, counted) = (Foe(game), Foe(game, "Trampler", 3, "Trample"), Foe(game, "Counted", 3));
        var (mine, second) = (Mine(game), Mine(game, "Second", keywords: "Trample"));
        Turn(game, P1);
        Play(game, card, mana);
        Count(game, counted, "+1/+1", 1);
        Fight(game, [plain, trample, counted]);
        Assert.Equal(lives, Lives(game));
        Turn(game, P0);
        game.Emit(new Untapped(plain));
        Play(game, card, mana);
        Count(game, second, card == "Hindervines" ? "+1/+1" : "charge", 1);
        Fight(game, [mine, second], (plain, second));
        Assert.Equal((card == "Hindervines" ? 3 : 2, 0, lives), (Damage(game, plain), Damage(game, second), Lives(game)));
    }

    [Fact]
    public void Moonmist_transforms_Humans_and_lets_only_Werewolves_and_Wolves_deal_damage()
    {
        var game = Start();
        var (smith, other, human, wolf, bear) = (Put(game, "Village Ironsmith // Ironfang"), Put(game, "Grizzled Outcasts // Krallenhorde Wantons", P1), Mine(game, "Human", type: "Human"), Mine(game, "Wolf", type: "Wolf"), Mine(game));
        Play(game, "Moonmist", "{1}{G}");
        Assert.Equal((true, true, false), (game.State.Object(smith).Transformed, game.State.Object(other).Transformed, game.State.Object(human).Transformed));
        var late = Mine(game, "Late", 5);
        Fight(game, [smith, human, wolf, bear, late]);
        Assert.Equal("20:15", Lives(game));
    }

    [Fact]
    public void Commencement_of_Festivities_protects_players_from_combat_damage_only()
    {
        var game = Start();
        var (mine, free, foe, jace) = (Mine(game), Mine(game), Foe(game), Put(game, "Jace Beleren", P1));
        Play(game, "Commencement of Festivities", "{1}{G}");
        Fight(game, [mine, free], (foe, mine));
        Assert.Equal(("2,2", "20:20"), (Hurt(game, mine, foe), Lives(game)));
        Hit(game, mine, P1, 2, combat: false);
        Assert.Equal((18, Zone.Battlefield), (Life(game, P1), In(game, jace)));
    }

    [Theory]
    [InlineData(true, "Foe>Mine")]
    [InlineData(false, "")]
    public void Grappling_Hook_has_a_creature_block_the_equipped_one(bool yes, string blocks)
    {
        var game = Start(new Picks("Foe", yes: yes));
        var (mine, other, _, hook) = (Mine(game), Mine(game, "Other"), Foe(game), Put(game, "Grappling Hook"));
        game.Emit(new Attached(hook, mine));
        Assert.Equal(blocks, Blocks(game, [other, mine]));
    }

    [Fact]
    public void Fighter_Class_has_a_creature_block_the_attacker()
    {
        var game = Start(new Picks("Foe"));
        var (_, mine, _, fighter) = (Mine(game, "Home"), Mine(game), Foe(game), Put(game, "Fighter Class"));
        Count(game, fighter, "class-level", 2);
        Assert.Equal("Foe>Mine", Blocks(game, [mine]));
    }

    [Fact]
    public void Igneous_Inspiration_learns_a_Lesson()
    {
        var game = Start(new Picks("Foe;Environmental Sciences"));
        var (foe, lesson) = (Foe(game), Outside(game, "Environmental Sciences"));
        Play(game, "Igneous Inspiration", "{2}{R}");
        Assert.Equal((3, Zone.Hand, "Environmental Sciences"), (Damage(game, foe), In(game, lesson), Shown(game, null)));
    }

    [Fact]
    public void Feint_stops_an_attacker_and_those_blocking_it()
    {
        var game = Start(new Picks("Mine"));
        var (mine, other, foe, second) = (Mine(game), Mine(game, "Other"), Foe(game), Foe(game, "Second"));
        ObjectId[] attackers = [mine, other];
        (ObjectId, ObjectId)[] blocks = [(foe, mine), (second, other)];
        Combat(game, Step.BeginCombat, attackers, blocks);
        Combat(game, Step.DeclareAttackers, attackers, blocks);
        Combat(game, Step.DeclareBlockers, attackers, blocks);
        Play(game, "Feint", "{R}");
        Combat(game, Step.CombatDamage, attackers, blocks);
        Assert.Equal(("0,2,0,2", true, false), (Hurt(game, mine, other, foe, second), Tapped(game, foe), Tapped(game, second)));
    }
}
