using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 040: spells that do something for each of what is counted, take control, gain life, and give abilities until a turn ends.</summary>
public sealed class Parcel040Tests : CardPlay
{
    /// <summary>Answers each choice of targets with a list of its own ("A;B|C"), each named choice with the next of <paramref name="says"/> it offers, and the last ones from then on.</summary>
    sealed class Picks(string wants, string says = "", int? number = null, bool yes = true, params int[] shares) : IDecisionMaker
    {
        readonly Queue<string> _wants = new(wants.Split(';'));
        readonly Queue<string> _says = new(says.Split(';'));
        readonly Queue<int> _shares = new(shares);

        public Do Rest { get; } = new(wants.Split(';')[^1], number: number, says: says.Split(';')[^1], yes: yes, few: true);

        public DecisionResponse Decide(GameState state, Decision decision)
        {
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

    static Game Start(Picks first, IDecisionMaker second = null)
    {
        second ??= new Do();
        var game = CardPlay.Start(first, second);
        _agents.AddOrUpdate(game, [first.Rest, second is Picks other ? other.Rest : second]);
        return game;
    }

    static CardDefinition Body(string name, int power = 2, string keywords = "", string type = "Bear", string cost = "{1}{G}", int toughness = 9) =>
        Creature(name, power, toughness, type, cost) with { Keywords = [.. keywords.Split(' ', StringSplitOptions.RemoveEmptyEntries)], Subtypes = [.. type.Split(' ')] };

    static ObjectId Mine(Game game, string name = "Mine", int power = 2, string keywords = "", string type = "Bear", string cost = "{1}{G}", int toughness = 9) =>
        Put(game, Body(name, power, keywords, type, cost, toughness), P0);

    static ObjectId Foe(Game game, string name = "Foe", int power = 2, string keywords = "", string type = "Bear", string cost = "{1}{G}", int toughness = 9) =>
        Put(game, Body(name, power, keywords, type, cost, toughness), P1);

    static ObjectId Rock(Game game, PlayerId of, string name = "Rock", string cost = "{2}", string types = "Artifact") => Put(game, Thing(name, cost, types.Split(' ')), of);

    static void PutMany(Game game, int count, CardDefinition card, PlayerId of, Zone zone = Zone.Battlefield)
    {
        for (var i = 0; i < count; i++) Put(game, card, of, zone);
    }

    static void PutAll(Game game, PlayerId of, Zone zone, params string[] names)
    {
        foreach (var name in names) Put(game, name, of, zone);
    }

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static string Lives(Game game) => $"{Life(game)}:{Life(game, P1)}";

    static string Hands(Game game) => $"{Hand(game)}:{Hand(game, P1)}";

    static PlayerId Whose(Game game, ObjectId id) => game.State.Object(id).Controller;

    /// <summary>Who controls each: "0" or "1".</summary>
    static string Held(Game game, params ObjectId[] ids) => string.Concat(ids.Select(x => Whose(game, x).Value));

    static void Tap(Game game, params ObjectId[] ids)
    {
        foreach (var id in ids) game.Emit(new Tapped(id));
    }

    static string Taps(Game game, params ObjectId[] ids) => string.Concat(ids.Select(x => Tapped(game, x) ? "T" : "u"));

    static void Attach(Game game, ObjectId what, ObjectId to)
    {
        game.Emit(new Attached(what, to));
        Settle(game);
    }

    static int Of(Game game, Color color) => game.P0().Pool.Of(color);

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
        Assert.NotNull(way);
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

    /// <summary>Attackers are declared by the engine; whether each attacks.</summary>
    static bool Attack(Game game, params ObjectId[] attackers)
    {
        Combat(game, Step.BeginCombat, attackers);
        Combat(game, Step.DeclareAttackers, attackers);
        return attackers.All(x => game.State.Object(x).Attacking);
    }

    static string Blocks(Game game, ObjectId[] attackers, params (ObjectId Blocker, ObjectId Attacker)[] blocks)
    {
        Attack(game, attackers);
        Combat(game, Step.DeclareBlockers, attackers, blocks);
        return string.Join(",", blocks.Where(x => game.State.Object(x.Blocker).Blocks(x.Attacker)).Select(x => game.State.Object(x.Blocker).Card.Name));
    }

    static void EndStepPools(Game game) => typeof(Game).GetMethod("EmptyPools", Hidden).Invoke(game, null);

    static CardDefinition Relic => Thing("Relic", "{1}", "Artifact");

    static CardDefinition Idol => Thing("Idol", "{1}", "Enchantment");

    static CardDefinition Trick => Thing("Trick", "{1}", "Instant");

    [Theory]
    [InlineData("Relic|Idol", "Graveyard,Battlefield,Battlefield")]
    [InlineData("Own", "Battlefield,Battlefield,Battlefield")]
    public void Dismantling_Wave_destroys_up_to_one_of_the_opponent(string wants, string zones)
    {
        var game = Start(new Do(wants, few: true));
        var (relic, idol, own) = (Put(game, Relic, P1), Put(game, Idol, P1), Rock(game, P0, "Own"));
        Play(game, "Dismantling Wave", "{2}{W}");
        Assert.Equal(zones, Zones(game, relic, idol, own));
    }

    [Fact]
    public void Dismantling_Wave_cycled_destroys_all_artifacts_and_enchantments()
    {
        var game = Start();
        var (own, idol, foe, land) = (Rock(game, P0), Put(game, Idol, P1), Foe(game), Put(game, "Plains", P1));
        var wave = Put(game, "Dismantling Wave", zone: Zone.Hand);
        Pay(game, wave, "{6}{W}{W}");
        Assert.Equal(("Graveyard,Graveyard,Graveyard,Battlefield,Battlefield", 1), (Zones(game, wave, own, idol, foe, land), Hand(game)));
    }

    [Theory]
    [InlineData("Relic|Gem", "010")]
    [InlineData("Own", "110")]
    public void Bilbos_Burglaring_takes_up_to_one_artifact_for_good(string wants, string held)
    {
        var game = Start(new Do(wants, few: true));
        ObjectId[] all = [Put(game, Relic, P1), Rock(game, P1, "Gem"), Rock(game, P0, "Own")];
        Play(game, "Bilbo's Burglaring", "{4}{U}{U}");
        Turn(game, P1);
        Assert.Equal(held, Held(game, all));
    }

    [Theory]
    [InlineData("Four|Three|Jace Beleren", "1011")]
    [InlineData("Four|Jace Beleren", "1101")]
    [InlineData("Four|Rock", "1111")]
    public void Tempted_by_the_Oriq_takes_a_creature_or_planeswalker_of_mana_value_three_or_less(string wants, string held)
    {
        var game = Start(new Do(wants, few: true));
        ObjectId[] all = [Foe(game, "Four", cost: "{3}{G}"), Foe(game, "Three", cost: "{2}{G}"), Put(game, "Jace Beleren", P1), Rock(game, P1)];
        Play(game, "Tempted by the Oriq", "{1}{U}{U}{U}");
        Turn(game, P1);
        Assert.Equal(held, Held(game, all));
    }

    [Theory]
    [InlineData("Foe", false, Zone.Hand, 0)]
    [InlineData("Foe", true, Zone.Battlefield, 1)]
    [InlineData("Mine", true, Zone.Battlefield, 0)]
    public void Decoy_Gambit_returns_the_creature_unless_its_controller_has_you_draw(string wants, bool draw, Zone zone, int hand)
    {
        var game = Start(new Do(wants, few: true), new Do(yes: draw));
        var (foe, mine) = (Foe(game), Mine(game));
        Play(game, "Decoy Gambit", "{2}{U}");
        Assert.Equal((zone, Zone.Battlefield, hand), (In(game, foe), In(game, mine), Hand(game)));
    }

    [Theory]
    [InlineData(false, 2)]
    [InlineData(true, 1)]
    public void Hour_of_Eternity_makes_black_Zombies_of_the_exiled(bool gone, int made)
    {
        var game = Start(new Do("Theirs|Serra Angel|Elvish Visionary"));
        Put(game, Creature("Theirs"), P1, Zone.Graveyard);
        var (angel, elf, third) = (Put(game, "Serra Angel", zone: Zone.Graveyard), Put(game, "Elvish Visionary", zone: Zone.Graveyard), Put(game, Bear, P0, Zone.Graveyard));
        PlayX(game, "Hour of Eternity", "{4}{U}{U}{U}", settle: false);
        if (gone) game.MoveToZone(angel, Zone.Hand);
        Settle(game);
        Assert.Equal((gone ? "Hand,Exile,Graveyard" : "Exile,Exile,Graveyard", gone ? 2 : 1), (Zones(game, angel, elf, third), Hand(game)));
        Assert.Equal(Enumerable.Repeat("4/4 Black Creature Zombie", made), Tokens(game).Select(x => Looks(game, x.Id)));
        Assert.Equal((gone ? 0 : 1, 1), (Tokens(game).Count(x => x.Card.Name == "Serra Angel" && Has(game, x.Id, "Flying")), On(game, "Elvish Visionary")));
    }

    [Fact]
    public void Dread_Summons_mills_both_and_makes_a_tapped_Zombie_for_each_creature()
    {
        var game = Start();
        ObjectId[] milled = [Top(game, Bear), Top(game, "Opt"), Top(game, Bear, P1), Top(game, "Serra Angel", P1)];
        PlayX(game, "Dread Summons", "{2}{B}{B}");
        Assert.All(milled, x => Assert.Equal(Zone.Graveyard, In(game, x)));
        Assert.Equal((40, 40, 0), (Library(game), Library(game, P1), Tokens(game, P1).Count));
        Assert.Equal(Enumerable.Repeat("2/2 Black Creature Zombie", 3), Tokens(game).Select(x => Looks(game, x.Id)));
        Assert.All(Tokens(game), x => Assert.True(x.Tapped));
    }

    [Fact]
    public void Culmination_of_Studies_counts_lands_blue_and_red_cards_exiled()
    {
        var game = Start();
        ObjectId[] exiled = [Top(game, "Forest"), Top(game, "Opt"), Top(game, "Shock"), Top(game, "Electrolyze"), Top(game, "Murder")];
        PlayX(game, "Culmination of Studies", "{5}{U}{R}");
        Assert.All(exiled, x => Assert.Equal(Zone.Exile, In(game, x)));
        Assert.Equal((1, 2, "20:18", 38), (On(game, "Treasure"), Hand(game), Lives(game), Library(game)));
    }

    [Theory]
    [InlineData("A|B", 2)]
    [InlineData("A", 1)]
    [InlineData("None", 0)]
    public void Mishras_Command_trades_up_to_x_cards_and_burns_a_creature(string discarded, int count)
    {
        var game = Start(new Picks($"P0;Foe;{discarded}", "discard;to target creature"));
        foreach (var name in new[] { "A", "B", "C" }) Put(game, Creature(name), P0, Zone.Hand);
        var foe = Foe(game);
        PlayX(game, "Mishra's Command", "{2}{R}");
        Assert.Equal((3, 40 - count, count, 2), (Hand(game), Library(game), game.P0().Graveyard.Count - 1, Damage(game, foe)));
    }

    [Fact]
    public void Mishras_Command_burns_a_planeswalker_and_pumps_a_creature()
    {
        var game = Start(new Picks("Jace Beleren;Mine", "planeswalker;haste"));
        var (jace, mine, other) = (Put(game, "Jace Beleren", P1), Mine(game), Mine(game, "Other"));
        PlayX(game, "Mishra's Command", "{2}{R}");
        Assert.Equal((1, "4/9", true, "2/9"), (Counters(game, jace, "loyalty"), PT(game, mine), Has(game, mine, "Haste"), PT(game, other)));
        Turn(game, P1);
        Assert.Equal(("2/9", false), (PT(game, mine), Has(game, mine, "Haste")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void From_the_Ashes_replaces_each_nonbasic_land_destroyed_if_its_controller_likes(bool searches)
    {
        var game = Start(new Do(), new Do(yes: searches));
        ObjectId[] lands = [Put(game, "Tundra"), Put(game, "Darksteel Citadel"), Put(game, "Forest"), Put(game, "Wasteland", P1), Put(game, "Tundra", P1), Put(game, "Plains", P1)];
        Tap(game, lands[..3]);
        Play(game, "From the Ashes", "{3}{R}");
        Assert.Equal("Graveyard,Battlefield,Battlefield,Graveyard,Graveyard,Battlefield", Zones(game, lands));
        Assert.Equal((2, searches ? 3 : 1, 39, searches ? 38 : 40), (On(game, "Forest"), On(game, "Plains", P1), Library(game), Library(game, P1)));
        Assert.Equal(1 + (searches ? 3 : 1), game.State.Battlefield.Count(x => !x.Tapped));
    }

    [Fact]
    public void Heartless_Conscription_exiles_all_creatures_for_you_to_play_with_any_mana()
    {
        var game = Start();
        var (foe, mine, rock, arbor) = (Foe(game), Mine(game), Rock(game, P1), Put(game, "Dryad Arbor", P1));
        var spell = Play(game, "Heartless Conscription", "{6}{B}{B}");
        Assert.Equal("Exile,Exile,Battlefield,Exile,Exile", Zones(game, foe, mine, rock, arbor, spell));
        Turn(game, P1);
        Assert.False(CanCast(game, foe, P1));
        Turn(game, P0);
        Assert.True(CanCast(game, arbor));
        Assert.False(Castable(game, foe, "{B}"));
        Assert.True(Castable(game, foe, "{B}{R}"));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == foe), P0);
        Settle(game);
        Assert.Equal((Zone.Battlefield, P0), (In(game, foe), Whose(game, foe)));
        Assert.True(Castable(game, mine, "{B}{R}"));
    }

    [Fact]
    public void Pyretic_Charge_trades_the_hand_for_four_and_a_rush()
    {
        var game = Start();
        PutMany(game, 3, Bear, P0, Zone.Hand);
        Put(game, Bear, P1, Zone.Hand);
        var (mine, foe) = (Mine(game), Foe(game));
        Play(game, "Pyretic Charge", "{4}{R}");
        Assert.Equal(("4:1", 4, "5/9", "2/9"), (Hands(game), game.P0().Graveyard.Count, PT(game, mine), PT(game, foe)));
        Assert.Equal("2/9", PT(game, Mine(game, "Late")));
        Turn(game, P1);
        Assert.Equal("2/9", PT(game, mine));
    }

    [Fact]
    public void Pyretic_Charge_is_plotted_and_cast_free_on_a_later_turn()
    {
        var game = Start();
        var charge = Put(game, "Pyretic Charge", zone: Zone.Hand);
        As(game, charge, "plot", "{3}{R}");
        Assert.Equal(Zone.Exile, In(game, charge));
        Assert.Empty(Ways(game, charge, "{4}{R}"));
        Turn(game, P1);
        Assert.Empty(Ways(game, charge, ""));
        Turn(game, P0);
        As(game, charge, "plotted", "");
        Assert.Equal((4, Zone.Graveyard), (Hand(game), In(game, charge)));
    }

    [Theory]
    [InlineData("Mine|Beast|Ghost|Ghast", 11, 0)]
    [InlineData("Mine|Ghast", 8, 1)]
    [InlineData("Mine", 5, 2)]
    public void Devouring_Rage_grows_by_three_more_for_each_spirit_sacrificed(string wants, int power, int spirits)
    {
        var game = Start(new Do(wants, few: true));
        var (mine, beast) = (Mine(game), Mine(game, "Beast"));
        foreach (var name in new[] { "Ghost", "Ghast" }) Mine(game, name, type: "Spirit");
        Play(game, "Devouring Rage", "{4}{R}", settle: false);
        Assert.Equal(spirits, On(game, "Ghost") + On(game, "Ghast"));
        Settle(game);
        Assert.Equal(($"{power}/9", Zone.Battlefield), (PT(game, mine), In(game, beast)));
        Turn(game, P1);
        Assert.Equal("2/9", PT(game, mine));
    }

    [Theory]
    [InlineData("Creature", 14)]
    [InlineData("Artifact", 17)]
    [InlineData("Instant", 17)]
    [InlineData("Planeswalker", 20)]
    public void Blood_Oath_burns_for_each_card_of_the_chosen_type(string type, int life)
    {
        var game = Start(new Do(says: type));
        PutAll(game, P1, Zone.Hand, "Serra Angel", "Ornithopter", "Opt", "Divination");
        Play(game, "Blood Oath", "{3}{R}");
        Assert.Equal($"20:{life}", Lives(game));
        Assert.Contains(game.Log, x => x is Revealed { Objects.Count: 4 });
    }

    [Theory]
    [InlineData(true, true, "Battlefield,Battlefield,Battlefield")]
    [InlineData(false, true, "Battlefield,Graveyard,Graveyard")]
    [InlineData(true, false, "Battlefield,Graveyard,Graveyard")]
    public void Tempt_with_Immortality_returns_a_second_if_the_opponent_returns_one(bool yes, bool able, string zones)
    {
        var game = Start(new Do("One|Two"), new Do(yes: yes));
        var (one, two) = (Put(game, Creature("One"), P0, Zone.Graveyard), Put(game, Creature("Two"), P0, Zone.Graveyard));
        var theirs = Put(game, able ? Creature("Theirs") : Trick, P1, Zone.Graveyard);
        Play(game, "Tempt with Immortality", "{4}{B}");
        Assert.Equal(zones, Zones(game, one, two, theirs));
        Assert.Equal("001", Held(game, one, two, theirs));
    }

    [Theory]
    [InlineData(true, 2, 1)]
    [InlineData(false, 1, 0)]
    public void Tempt_with_Reflections_copies_twice_if_the_opponent_copies_too(bool yes, int mine, int theirs)
    {
        var game = Start(new Do("Foe|Serra Angel"), new Do(yes: yes));
        Foe(game);
        Put(game, "Serra Angel");
        Play(game, "Tempt with Reflections", "{3}{U}");
        Assert.Equal((mine, theirs), (Tokens(game).Count, Tokens(game, P1).Count));
        Assert.All(Tokens(game).Concat(Tokens(game, P1)), x => Assert.Equal(("Serra Angel", "4/4 White Creature Angel", true), (x.Card.Name, Looks(game, x.Id), Has(game, x.Id, "Flying"))));
    }

    [Theory]
    [InlineData(true, 4, 2)]
    [InlineData(false, 2, 0)]
    public void Tempt_with_Vengeance_makes_x_and_again_x(bool yes, int mine, int theirs)
    {
        var game = Start(new Do(), new Do(yes: yes));
        PlayX(game, "Tempt with Vengeance", "{2}{R}");
        Assert.Equal((mine, theirs), (Tokens(game).Count, Tokens(game, P1).Count));
        Assert.All(Tokens(game).Concat(Tokens(game, P1)), x => Assert.Equal(("1/1 Red Creature Elemental", true), (Looks(game, x.Id), Has(game, x.Id, "Haste"))));
    }

    [Theory]
    [InlineData(true, 2, 1)]
    [InlineData(false, 1, 0)]
    public void Tempt_with_Glory_puts_counters_and_again(bool yes, int mine, int theirs)
    {
        var game = Start(new Do(), new Do(yes: yes));
        ObjectId[] all = [Mine(game), Mine(game, "Other"), Foe(game)];
        Play(game, "Tempt with Glory", "{5}{W}");
        Assert.Equal([mine, mine, theirs], all.Select(x => Counters(game, x)));
    }

    [Theory]
    [InlineData(true, 2, 1)]
    [InlineData(false, 1, 0)]
    public void Tempt_with_Bunnies_draws_and_makes_a_Rabbit_and_again(bool yes, int mine, int theirs)
    {
        var game = Start(new Do(), new Do(yes: yes));
        Play(game, "Tempt with Bunnies", "{2}{W}");
        Assert.Equal((mine, theirs, $"{mine}:{theirs}"), (Tokens(game).Count, Tokens(game, P1).Count, Hands(game)));
        Assert.All(Tokens(game), x => Assert.Equal("1/1 White Creature Rabbit", Looks(game, x.Id)));
    }

    [Fact]
    public void Songs_of_the_Damned_adds_black_for_creature_cards_in_your_graveyard()
    {
        var game = Start();
        PutAll(game, P0, Zone.Graveyard, "Serra Angel", "Ornithopter", "Opt");
        PutAll(game, P1, Zone.Graveyard, "Serra Angel");
        Play(game, "Songs of the Damned", "{B}");
        Assert.Equal((2, 2), (Of(game, Color.Black), game.P0().Pool.Total));
    }

    [Fact]
    public void Grim_Flowering_draws_for_creature_cards_in_your_graveyard()
    {
        var game = Start();
        PutAll(game, P0, Zone.Graveyard, "Serra Angel", "Ornithopter", "Opt");
        PutAll(game, P1, Zone.Graveyard, "Serra Angel");
        Play(game, "Grim Flowering", "{5}{G}");
        Assert.Equal("2:0", Hands(game));
    }

    [Fact]
    public void Spoils_of_Evil_counts_an_artifact_creature_in_their_graveyard_once()
    {
        var game = Start();
        PutAll(game, P1, Zone.Graveyard, "Serra Angel", "Ornithopter", "Sol Ring", "Opt");
        PutAll(game, P0, Zone.Graveyard, "Serra Angel");
        Play(game, "Spoils of Evil", "{2}{B}");
        Assert.Equal((3, 0, "23:20"), (game.P0().Pool.Total, Colors.All.Sum(x => Of(game, x)), Lives(game)));
    }

    [Fact]
    public void Bakis_Curse_deals_two_for_each_Aura_on_a_creature()
    {
        var game = Start();
        var (two, one, none) = (Foe(game, "Two"), Mine(game, "One"), Foe(game, "None"));
        foreach (var to in new[] { two, two, one }) Attach(game, Put(game, "Holy Strength"), to);
        Attach(game, Put(game, "Bonesplitter"), none);
        Play(game, "Baki's Curse", "{2}{U}{U}");
        Assert.Equal((4, 2, 0), (Damage(game, two), Damage(game, one), Damage(game, none)));
    }

    [Theory]
    [InlineData("Cleric,Cleric Wizard", 2)]
    [InlineData("Cleric,Cleric", 1)]
    [InlineData("Cleric,Rogue,Warrior,Wizard,Wizard", 4)]
    [InlineData("Bear", 0)]
    public void Strength_of_Solidarity_counts_the_party(string party, int counters)
    {
        var game = Start(new Do("Foe|Mine"));
        var (mine, foe) = (Mine(game), Foe(game, type: "Rogue"));
        foreach (var type in party.Split(',')) Mine(game, "Member", type: type);
        Play(game, "Strength of Solidarity", "{G}");
        Assert.Equal((counters, 0), (Counters(game, mine), Counters(game, foe)));
    }

    [Fact]
    public void Rousing_Refrain_adds_lasting_red_for_their_hand_and_comes_back()
    {
        var game = Start();
        PutMany(game, 3, Bear, P1, Zone.Hand);
        PutMany(game, 1, Bear, P0, Zone.Hand);
        var refrain = Play(game, "Rousing Refrain", "{3}{R}{R}");
        Assert.Equal((3, 3, Zone.Exile, 3), (Of(game, Color.Red), game.P0().Pool.Total, In(game, refrain), Counters(game, refrain, "time")));
        EndStepPools(game);
        Assert.Equal(3, Of(game, Color.Red));
        for (var i = 2; i >= 0; i--)
        {
            Turn(game, P1);
            EndStepPools(game);
            Assert.Equal(0, game.P0().Pool.Total);
            Next(game, P0, Step.Upkeep);
            Assert.Equal(i == 0 ? 3 : i, Counters(game, refrain, "time"));
            Assert.Equal(i == 0 ? 3 : 0, Of(game, Color.Red));
        }
    }

    [Fact]
    public void Rousing_Refrain_can_be_suspended()
    {
        var game = Start();
        var refrain = Put(game, "Rousing Refrain", zone: Zone.Hand);
        As(game, refrain, "suspend", "{1}{R}");
        Assert.Equal((Zone.Exile, 3), (In(game, refrain), Counters(game, refrain, "time")));
        Next(game, P0, Step.Upkeep);
        Assert.Equal(2, Counters(game, refrain, "time"));
    }

    [Fact]
    public void Inner_Fire_adds_red_for_your_hand()
    {
        var game = Start();
        PutMany(game, 2, Bear, P0, Zone.Hand);
        PutMany(game, 3, Bear, P1, Zone.Hand);
        Play(game, "Inner Fire", "{3}{R}");
        Assert.Equal((2, 2), (Of(game, Color.Red), game.P0().Pool.Total));
    }

    [Theory]
    [InlineData(2, 2, 0)]
    [InlineData(0, 4, 1)]
    public void Thoughts_of_Ruin_takes_a_land_of_each_for_each_card_in_your_hand(int hand, int mine, int theirs)
    {
        var game = Start();
        PutMany(game, hand, Bear, P0, Zone.Hand);
        PutMany(game, 3, Bear, P1, Zone.Hand);
        PutMany(game, 4, Named("Forest"), P0);
        Put(game, "Plains", P1);
        var foe = Foe(game);
        foreach (var land in game.State.Battlefield.Where(x => x.Controller == P0).ToList()) game.Emit(new Tapped(land.Id));
        Play(game, "Thoughts of Ruin", "{2}{R}{R}");
        Assert.Equal((mine, theirs, Zone.Battlefield), (On(game, "Forest"), On(game, "Plains", P1), In(game, foe)));
    }

    [Fact]
    public void Hunted_by_The_Family_makes_a_human_or_a_copy_as_each_controller_chooses()
    {
        var game = Start(new Do("Serra Angel|Mine|Dragon"), new Picks("", "becomes a 1/1;copy"));
        var (angel, dragon, mine) = (Put(game, "Serra Angel", P1), Foe(game, "Dragon", 5, "Flying", "Dragon"), Mine(game));
        Play(game, "Hunted by The Family", "{5}{U}{U}");
        Turn(game, P1);
        Assert.Equal(("1/1 White Creature Human", false, "Serra Angel"), (Looks(game, angel), Has(game, angel, "Flying"), game.State.Object(angel).Card.Name));
        Assert.Equal(("5/9 Green Creature Dragon", true, "2/9"), (Looks(game, dragon), Has(game, dragon, "Flying"), PT(game, mine)));
        var token = Assert.Single(Tokens(game));
        Assert.Equal(("Dragon", "5/9 Green Creature Dragon", true), (token.Card.Name, Looks(game, token.Id), Has(game, token.Id, "Flying")));
        Assert.Empty(Tokens(game, P1));
    }

    [Fact]
    public void Lunar_Insight_counts_the_mana_values_of_your_nonland_permanents()
    {
        var game = Start();
        Mine(game, "Two");
        Rock(game, P0);
        Mine(game, "Three", cost: "{2}{G}");
        Foe(game, "Four", cost: "{3}{G}");
        Play(game, "Lunar Insight", "{2}{U}");
        Assert.Equal(2, Hand(game));
        Tap(game, Put(game, "Forest"));
        Play(game, "Lunar Insight", "{2}{U}");
        Assert.Equal(4, Hand(game));
        Rock(game, P0, "Zero", "{0}");
        Play(game, "Lunar Insight", "{2}{U}");
        Assert.Equal(7, Hand(game));
    }

    [Theory]
    [InlineData(false, 3)]
    [InlineData(true, 0)]
    public void Confirm_Suspicions_counters_and_makes_three_Clues(bool gone, int clues)
    {
        var game = Start(new Do("Divination"));
        Next(game, P1);
        var spell = Cast(game, "Divination", P1, settle: false);
        Play(game, "Confirm Suspicions", "{3}{U}{U}", settle: false);
        if (gone) Cast(game, "Cancel", settle: false);
        Settle(game);
        Assert.Equal((Zone.Graveyard, clues, "0:0"), (In(game, spell), On(game, "Clue"), Hands(game)));
        if (gone) return;
        Pay(game, Tokens(game)[0].Id, "{2}");
        Assert.Equal((2, "1:0"), (On(game, "Clue"), Hands(game)));
    }

    [Theory]
    [InlineData("{2}{U}", false, 0, 0)]
    [InlineData("{4}{U}{U}{U}", false, 0, 2)]
    [InlineData("{4}{U}{U}{U}", true, 2, 2)]
    public void Spell_Contortion_draws_for_each_kick_whether_or_not_two_is_paid(string mana, bool pays, int theirs, int drawn)
    {
        var game = Start(new Do("Divination"), new Do());
        Next(game, P1);
        Cast(game, "Divination", P1, settle: false);
        Pool(game, pays ? "{2}" : "{1}", P1);
        PlayX(game, "Spell Contortion", mana);
        Assert.Equal(($"{drawn}:{theirs}", pays ? 0 : 1), (Hands(game), game.State.Player(P1).Pool.Total));
    }

    [Theory]
    [InlineData("", 3, 3, 3)]
    [InlineData("Mine", 3, 1, 1)]
    public void Expansion_Algorithm_proliferates_x_times(string wants, int mine, int foes, int poison)
    {
        var game = Start(new Do(wants));
        var (my, foe) = (Mine(game), Foe(game));
        Count(game, my, "+1/+1", 1);
        Count(game, my, "charge", 1);
        Count(game, foe, "-1/-1", 1);
        game.Emit(new PoisonChanged(P1, 1));
        PlayX(game, "Expansion Algorithm", "{2}{U}{U}");
        Assert.Equal((mine, mine, foes, poison), (Counters(game, my), Counters(game, my, "charge"), Counters(game, foe, "-1/-1"), game.State.Player(P1).CountersOf("poison")));
    }

    [Fact]
    public void Domineering_Will_takes_three_nonattacking_creatures_that_must_block()
    {
        var game = Start(new Do("P0|Raider|A|B|C|D"));
        Turn(game, P1);
        var raider = Foe(game, "Raider");
        var all = new[] { "A", "B", "C", "D" }.Select(x => Foe(game, x)).ToArray();
        Tap(game, all);
        Assert.True(Attack(game, raider));
        Play(game, "Domineering Will", "{3}{U}");
        Assert.Equal(("10001", "TuuuT"), (Held(game, [raider, .. all]), Taps(game, [raider, .. all])));
        Combat(game, Step.DeclareBlockers, [raider]);
        Assert.Equal([true, true, true, false], all.Select(x => game.State.Object(x).Blocks(raider)));
        Turn(game, P0);
        Assert.Equal("11111", Held(game, [raider, .. all]));
    }

    /// <summary>Taken for the turn: mine, untapped and able to attack, and theirs again when it ends.</summary>
    static void Borrowed(Game game, params ObjectId[] ids)
    {
        Assert.Equal((new string('0', ids.Length), new string('u', ids.Length)), (Held(game, ids), Taps(game, ids)));
        Assert.All(ids, x => Assert.True(Has(game, x, "Haste")));
        Turn(game, P1);
        Assert.Equal(new string('1', ids.Length), Held(game, ids));
        Assert.All(ids, x => Assert.False(Has(game, x, "Haste")));
    }

    [Theory]
    [InlineData("{1}{R}{R}", 1)]
    [InlineData("{3}{R}{R}{R}", 2)]
    [InlineData("{5}{R}{R}{R}{R}", 3)]
    public void Harness_by_Force_costs_more_for_each_target_beyond_the_first(string mana, int taken)
    {
        var game = Start(new Do("A|B|C"));
        var all = new[] { "A", "B", "C" }.Select(x => Foe(game, x)).ToArray();
        Tap(game, all);
        PlayX(game, "Harness by Force", mana);
        Assert.Equal((new string('0', taken) + new string('1', 3 - taken), new string('u', taken) + new string('T', 3 - taken)), (Held(game, all), Taps(game, all)));
        Borrowed(game, all[..taken]);
    }

    [Theory]
    [InlineData(0, "01")]
    [InlineData(1, "00")]
    public void Spreading_Insurrection_is_copied_by_storm(int before, string held)
    {
        var game = Start(new Picks("Mine|A;B"));
        for (var i = 0; i < before; i++) Cast(game, Thing("Junk", "{0}", "Artifact"));
        ObjectId[] all = [Foe(game, "A"), Foe(game, "B")];
        Mine(game);
        Tap(game, all);
        Play(game, "Spreading Insurrection", "{4}{R}");
        Assert.Equal(held, Held(game, all));
        Borrowed(game, all[..(before + 1)]);
    }

    [Theory]
    [InlineData("{3}{R}{R}", 20)]
    [InlineData("{3}{R}", 18)]
    [InlineData("{3}", 16)]
    public void Act_of_Aggression_can_be_paid_with_life_in_their_turn(string mana, int life)
    {
        var game = Start(new Do("Mine|Foe"));
        Next(game, P1);
        var (mine, foe) = (Mine(game), Foe(game));
        Tap(game, foe, mine);
        PlayX(game, "Act of Aggression", mana);
        Assert.Equal(($"{life}:20", "T"), (Lives(game), Taps(game, mine)));
        Borrowed(game, foe);
    }

    [Fact]
    public void Broadcast_Takeover_borrows_all_their_artifacts()
    {
        var game = Start();
        var (relic, golem, own, idol) = (Put(game, Relic, P1), Rock(game, P1, "Golem", types: "Artifact Creature"), Rock(game, P0), Put(game, Idol, P1));
        Tap(game, relic, golem, own, idol);
        Play(game, "Broadcast Takeover", "{2}{R}{R}{R}");
        Assert.Equal(("01", "TT", false), (Held(game, own, idol), Taps(game, own, idol), Has(game, own, "Haste")));
        Borrowed(game, relic, golem);
    }

    [Theory]
    [InlineData("Odd", "Graveyard,Battlefield,Battlefield,Graveyard")]
    [InlineData("Even", "Battlefield,Graveyard,Graveyard,Battlefield")]
    public void Mutinous_Massacre_destroys_odd_or_even_and_borrows_the_rest(string says, string zones)
    {
        var game = Start(new Do(says: says));
        ObjectId[] all = [Foe(game, "One", cost: "{G}"), Foe(game, "Two"), Foe(game, "Zero", cost: "{0}"), Foe(game, "Three", cost: "{2}{G}")];
        var mine = Mine(game, cost: says == "Odd" ? "{1}{G}" : "{G}");
        Tap(game, [.. all, mine]);
        Play(game, "Mutinous Massacre", "{3}{B}{B}{R}{R}");
        Assert.Equal((zones, "u", true), (Zones(game, all), Taps(game, mine), Has(game, mine, "Haste")));
        Borrowed(game, all.Where(x => In(game, x) == Zone.Battlefield).ToArray());
    }

    [Theory]
    [InlineData("Claim the Firstborn", "{R}")]
    [InlineData("Wrangle", "{1}{R}")]
    public void Claim_the_Firstborn_and_Wrangle_borrow_a_small_creature(string spell, string mana)
    {
        var game = Start(new Do("Big|Small"));
        var (big, small) = (Foe(game, "Big", 5, cost: "{3}{G}"), Foe(game, "Small", 4, cost: "{2}{G}"));
        Tap(game, big, small);
        Play(game, spell, mana);
        Assert.Equal(P1, Whose(game, big));
        Borrowed(game, small);
        game.MoveToZone(small, Zone.Hand);
        Assert.False(Castable(game, Put(game, spell, zone: Zone.Hand), mana));
    }

    [Fact]
    public void Mass_Manipulation_takes_x_creatures_and_planeswalkers_for_good()
    {
        var game = Start(new Do("Rock|Foe|Jace Beleren|Other"));
        ObjectId[] all = [Rock(game, P1), Foe(game), Put(game, "Jace Beleren", P1), Foe(game, "Other")];
        PlayX(game, "Mass Manipulation", "{4}{U}{U}{U}{U}");
        Turn(game, P1);
        Assert.Equal("1001", Held(game, all));
    }

    [Theory]
    [InlineData("Harmless Offering", "{2}{R}")]
    [InlineData("Donate", "{2}{U}")]
    public void Harmless_Offering_and_Donate_give_away_a_permanent(string spell, string mana)
    {
        var game = Start(new Do("P1|Theirs|Gift"));
        ObjectId[] all = [Rock(game, P1, "Theirs"), Rock(game, P0, "Gift", types: "Enchantment"), Rock(game, P0, "Kept")];
        Play(game, spell, mana);
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal("110", Held(game, all));
    }

    [Fact]
    public void Brand_brings_home_what_you_own()
    {
        var game = Start();
        ObjectId[] all = [Mine(game), Put(game, "Forest"), Foe(game), Foe(game, "Kept")];
        foreach (var (id, to) in new[] { (all[0], P1), (all[1], P1), (all[3], P0) }) game.Emit(new ControlChanged(id, to));
        Assert.Equal("1110", Held(game, all));
        Play(game, "Brand", "{R}");
        Assert.Equal("0010", Held(game, all));
        Turn(game, P1);
        Assert.Equal("0010", Held(game, all));
        Tap(game, all[1]);
        var brand = Put(game, "Brand", zone: Zone.Hand);
        Pay(game, brand, "{2}");
        Assert.Equal((Zone.Graveyard, 1), (In(game, brand), Hand(game)));
    }

    [Fact]
    public void Wrong_Turn_gives_the_attacker_to_the_opponent_out_of_combat()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        Assert.True(Attack(game, mine));
        Play(game, "Wrong Turn", "{2}{U}");
        Assert.Equal((P1, false), (Whose(game, mine), game.State.Object(mine).Attacking));
        Combat(game, Step.DeclareBlockers, [mine]);
        Combat(game, Step.CombatDamage, [mine]);
        Turn(game, P1);
        Assert.Equal((P1, "20:20"), (Whose(game, mine), Lives(game)));
    }

    [Theory]
    [InlineData("{4}{U}{U}", false, "10", 0)]
    [InlineData("{5}{U}{U}", false, "01", 1)]
    [InlineData("{5}{U}{U}", true, "11", 0)]
    public void Blue_Suns_Twilight_takes_and_from_five_copies(string mana, bool gone, string held, int tokens)
    {
        var game = Start(new Do("Five|Four"));
        ObjectId[] all = [Foe(game, "Five", 5, cost: "{4}{G}"), Foe(game, "Four", cost: "{3}{G}")];
        PlayX(game, "Blue Sun's Twilight", mana, settle: false);
        if (gone) game.MoveToZone(all[0], Zone.Hand);
        Settle(game);
        Turn(game, P1);
        Assert.Equal((held, tokens, tokens), (Held(game, all), Tokens(game).Count, Tokens(game).Count(x => x.Card.Name == "Five" && PT(game, x.Id) == "5/9")));
    }

    [Theory]
    [InlineData(3, 0, 1)]
    [InlineData(3, 2, 3)]
    [InlineData(5, 0, 0)]
    public void Razor_Rings_gains_the_excess_damage(int toughness, int hurt, int gained)
    {
        var game = Start(new Do("Idle|Foe"));
        Next(game, P1);
        var (foe, idle) = (Foe(game, toughness: toughness), Foe(game, "Idle"));
        if (hurt > 0) Hit(game, idle, foe, hurt);
        Assert.False(CanCast(game, Put(game, "Razor Rings", zone: Zone.Hand)));
        Attack(game, foe);
        Play(game, "Razor Rings", "{1}{W}");
        Assert.Equal((toughness > 4 ? Zone.Battlefield : Zone.Graveyard, $"{20 + gained}:20", 0), (In(game, foe), Lives(game), Damage(game, idle)));
    }

    [Fact]
    public void War_Report_counts_an_artifact_creature_twice()
    {
        var game = Start();
        Mine(game);
        Foe(game);
        Rock(game, P1);
        Rock(game, P0, "Golem", types: "Artifact Creature");
        Put(game, Idol, P0);
        Play(game, "War Report", "{3}{W}");
        Assert.Equal("25:20", Lives(game));
    }

    [Theory]
    [InlineData("Crumble", "{G}", Zone.Graveyard, "20:23")]
    [InlineData("Divine Offering", "{1}{W}", Zone.Battlefield, "23:20")]
    public void Crumble_beats_regeneration_and_Divine_Offering_gains_life_even_so(string spell, string mana, Zone zone, string lives)
    {
        var game = Start(new Do("Idol|Golem"), new Do("Golem"));
        Put(game, Idol, P1);
        var golem = Rock(game, P1, "Golem", "{3}", "Artifact Creature");
        Cast(game, "Death Ward", P1);
        Play(game, spell, mana);
        Assert.Equal((zone, lives), (In(game, golem), Lives(game)));
    }

    [Fact]
    public void Divine_Offering_destroys_an_artifact()
    {
        var game = Start();
        var rock = Rock(game, P1);
        Play(game, "Divine Offering", "{1}{W}");
        Assert.Equal((Zone.Graveyard, "22:20"), (In(game, rock), Lives(game)));
    }

    [Fact]
    public void Consuming_Vapors_gains_the_toughness_and_rebounds()
    {
        var game = Start(new Do("P1"), new Do("Foe|Small"));
        Mine(game);
        var (small, foe) = (Foe(game, "Small", toughness: 3), Foe(game, power: 1));
        var vapors = Play(game, "Consuming Vapors", "{3}{B}");
        Assert.Equal(("Battlefield,Graveyard,Exile", "29:20"), (Zones(game, small, foe, vapors), Lives(game)));
        Turn(game, P1);
        Next(game, P0, Step.Upkeep);
        Assert.Equal(("Graveyard,Graveyard", "32:20", 1), (Zones(game, small, vapors), Lives(game), On(game, "Mine")));
        Begin(game, Step.Main1);
        Play(game, "Consuming Vapors", "{3}{B}");
        Assert.Equal("32:20", Lives(game));
    }

    [Theory]
    [InlineData(0, 2)]
    [InlineData(1, 4)]
    public void Study_the_Classics_adds_one_and_doubles(int before, int after)
    {
        var game = Start(new Do("Mine"));
        var (mine, other) = (Mine(game), Mine(game, "Other"));
        Count(game, mine, "+1/+1", before);
        Count(game, other, "+1/+1", 1);
        Play(game, "Study the Classics", "{2}{G}");
        Assert.Equal((after, 1, $"{20 + after}:20"), (Counters(game, mine), Counters(game, other), Lives(game)));
    }

    [Theory]
    [InlineData("Invigorating Falls", "{2}{G}{G}", 3)]
    [InlineData("Blossoming Wreath", "{G}", 2)]
    [InlineData("Gnaw to the Bone", "{2}{G}", 4)]
    [InlineData("Ancestral Tribute", "{5}{W}{W}", 6)]
    [InlineData("Gerrard's Wisdom", "{2}{W}{W}", 2)]
    public void Life_is_gained_for_cards_in_graveyards_or_hand(string spell, string mana, int gained)
    {
        var game = Start();
        PutAll(game, P0, Zone.Graveyard, "Serra Angel", "Ornithopter", "Opt");
        PutAll(game, P1, Zone.Graveyard, "Serra Angel", "Opt");
        Put(game, Bear, P0, Zone.Hand);
        PutMany(game, 3, Bear, P1, Zone.Hand);
        Play(game, spell, mana);
        Assert.Equal($"{20 + gained}:20", Lives(game));
    }

    [Theory]
    [InlineData("Gnaw to the Bone", "{2}{G}", 2)]
    [InlineData("Ancestral Tribute", "{9}{W}{W}{W}", 4)]
    public void Gnaw_to_the_Bone_and_Ancestral_Tribute_flash_back(string spell, string mana, int gained)
    {
        var game = Start();
        var card = Put(game, spell, zone: Zone.Graveyard);
        PutAll(game, P0, Zone.Graveyard, "Serra Angel", "Opt");
        Again(game, card, mana);
        Assert.Equal($"{20 + gained}:20", Lives(game));
    }

    [Fact]
    public void Dihadas_Ploy_counts_all_discarded_this_turn_with_jump_start_too()
    {
        var game = Start();
        var ploy = Play(game, "Dihada's Ploy", "{1}{U}{B}");
        Assert.Equal(("21:20", 1), (Lives(game), Hand(game)));
        As(game, ploy, "with jump-start", "{1}{U}{B}");
        Assert.Equal(("24:20", 1, Zone.Exile), (Lives(game), Hand(game), In(game, ploy)));
        Turn(game, P1);
        Turn(game, P0);
        Play(game, "Dihada's Ploy", "{1}{U}{B}");
        Assert.Equal(("25:20", 2), (Lives(game), Hand(game)));
    }

    [Theory]
    [InlineData("Foe", 4)]
    [InlineData("Jace Beleren", 3)]
    public void Flay_Essence_exiles_and_gains_life_for_counters_of_every_kind(string target, int gained)
    {
        var game = Start(new Do("Rock|" + target));
        Rock(game, P1);
        var (foe, jace) = (Foe(game), Put(game, "Jace Beleren", P1));
        Count(game, foe, "+1/+1", 3);
        Count(game, foe, "charge", 1);
        Play(game, "Flay Essence", "{1}{B}{B}");
        Assert.Equal((target == "Foe" ? "Exile,Battlefield" : "Battlefield,Exile", $"{20 + gained}:20"), (Zones(game, foe, jace), Lives(game)));
    }

    [Theory]
    [InlineData("P1", 3)]
    [InlineData("P0", 1)]
    public void Search_Warrant_reveals_a_hand_and_gains_life(string target, int cards)
    {
        var game = Start(new Do(target));
        PutMany(game, 3, Bear, P1, Zone.Hand);
        Put(game, Bear, P0, Zone.Hand);
        Play(game, "Search Warrant", "{W}{U}");
        Assert.Equal($"{20 + cards}:20", Lives(game));
        Assert.Contains(game.Log, x => x is Revealed shown && shown.Objects.Count == cards);
    }

    [Theory]
    [InlineData("P0|P1", "24:24", "26:26")]
    [InlineData("P1", "20:24", "20:26")]
    [InlineData("", "20:20", "20:20")]
    public void Any_number_of_players_gain_life_from_Reward_the_Faithful_and_Hunters_Feast(string targets, string reward, string feast)
    {
        var game = Start(new Do(targets, few: true));
        Mine(game, cost: "{3}{G}");
        Rock(game, P0);
        Foe(game, cost: "{5}{G}");
        Play(game, "Reward the Faithful", "{W}");
        Assert.Equal(reward, Lives(game));
        game = Start(new Do(targets, few: true));
        Play(game, "Hunters' Feast", "{3}{G}");
        Assert.Equal(feast, Lives(game));
    }

    [Theory]
    [InlineData("Big", 4)]
    [InlineData("Opt", 6)]
    public void Discerning_Taste_gains_the_greatest_power_left_behind(string taken, int gained)
    {
        var game = Start(new Do(taken));
        ObjectId[] looked = [Top(game, "Opt"), Top(game, "Serra Angel"), Top(game, Creature("Big", 6, 6)), Top(game, "Forest")];
        Play(game, "Discerning Taste", "{2}{B}");
        Assert.Equal((taken, $"{20 + gained}:20", 40), (game.State.Object(Assert.Single(game.P0().Hand)).Card.Name, Lives(game), Library(game)));
        Assert.Equal(3, looked.Count(x => In(game, x) == Zone.Graveyard));
    }

    [Fact]
    public void Misfortunes_Gain_gives_life_to_the_owner_not_the_controller()
    {
        var game = Start();
        var mine = Mine(game);
        game.Emit(new ControlChanged(mine, P1));
        Play(game, "Misfortune's Gain", "{3}{W}");
        Assert.Equal((Zone.Graveyard, "24:20"), (In(game, mine), Lives(game)));
    }

    [Fact]
    public void Fiery_Justice_divides_five_and_saves_the_opponent_it_would_kill()
    {
        var game = Start(new Picks("Foe|P1;P1", shares: [2, 3]));
        var (foe, other) = (Foe(game), Foe(game, "Other"));
        game.ChangeLife(P1, -17, "test");
        Play(game, "Fiery Justice", "{R}{G}{W}");
        Assert.Equal((2, 0, "20:5", false), (Damage(game, foe), Damage(game, other), Lives(game), game.State.Over));
    }

    [Theory]
    [InlineData("{W}{W}")]
    [InlineData("{B}{W}")]
    [InlineData("{B}{B}")]
    public void Revival_returns_a_creature_of_mana_value_three_or_less(string mana)
    {
        var game = Start(new Do("Four|Three"));
        var (four, three) = (Put(game, Creature("Four", cost: "{3}{G}"), P0, Zone.Graveyard), Put(game, Creature("Three", cost: "{2}{G}"), P0, Zone.Graveyard));
        PlayX(game, "Revival // Revenge", mana);
        Assert.Equal("Graveyard,Battlefield", Zones(game, four, three));
    }

    /// <summary>Casts the other half of a card where it lies for exactly this mana, and not for less.</summary>
    static void Back(Game game, ObjectId card, string mana, PlayerId? by = null, bool settle = true)
    {
        foreach (var less in TooLittle(mana))
            Assert.DoesNotContain(Ways(game, card, less, by), x => x.Alternative == Game.BackFaceCast);
        game.Take(Ways(game, card, mana, by).Single(x => x.Alternative == Game.BackFaceCast), by ?? P0);
        if (settle)
            Settle(game);
    }

    [Theory]
    [InlineData(15, "40:7")]
    [InlineData(20, "40:10")]
    public void Revenge_doubles_your_life_and_halves_theirs(int theirs, string after)
    {
        var game = Start();
        if (theirs < 20) game.ChangeLife(P1, theirs - 20, "test");
        Back(game, Put(game, "Revival // Revenge", zone: Zone.Hand), "{4}{W}{B}");
        Assert.Equal(after, Lives(game));
    }

    [Fact]
    public void Renewing_Dawn_counts_their_Mountains()
    {
        var game = Start();
        PutAll(game, P1, Zone.Battlefield, "Mountain", "Mountain", "Volcanic Island", "Plains");
        Tap(game, Put(game, "Mountain"));
        Play(game, "Renewing Dawn", "{1}{W}");
        Assert.Equal("26:20", Lives(game));
    }

    [Fact]
    public void Starlight_counts_their_black_creatures()
    {
        var game = Start();
        Foe(game, cost: "{1}{B}");
        Foe(game, cost: "{G}{B}");
        Foe(game, cost: "{1}{G}");
        Mine(game, cost: "{1}{B}");
        Rock(game, P1, cost: "{B}", types: "Enchantment");
        Play(game, "Starlight", "{1}{W}");
        Assert.Equal("26:20", Lives(game));
    }

    [Theory]
    [InlineData("P1", 24)]
    [InlineData("P0", 22)]
    public void Divine_Congregation_counts_the_creatures_of_a_player_now_or_suspended(string target, int life)
    {
        var game = Start(new Do(target));
        Mine(game);
        Foe(game);
        Foe(game);
        Play(game, "Divine Congregation", "{3}{W}");
        Assert.Equal($"{life}:20", Lives(game));
        var card = Put(game, "Divine Congregation", zone: Zone.Hand);
        As(game, card, "suspend", "{1}{W}");
        for (var left = 4; left > 0; left--)
        {
            Next(game, P0, Step.Upkeep);
            Assert.Equal((left, life), (Counters(game, card, "time"), Life(game)));
        }
        Next(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Graveyard, 2 * life - 20), (In(game, card), Life(game)));
    }

    [Theory]
    [InlineData(true, 22)]
    [InlineData(false, 20)]
    public void Take_Heart_counts_your_attackers(bool mine, int life)
    {
        var game = Start(new Do("Pumped"));
        ObjectId[] attackers = [mine ? Mine(game, "A") : Foe(game, "A"), mine ? Mine(game, "B") : Foe(game, "B")];
        var pumped = Mine(game, "Pumped");
        if (!mine) Next(game, P1);
        Assert.True(Attack(game, attackers));
        Play(game, "Take Heart", "{W}");
        Assert.Equal((life, "4/11"), (Life(game), PT(game, pumped)));
        Turn(game, P1);
        Assert.Equal("2/9", PT(game, pumped));
    }

    [Theory]
    [InlineData("", Zone.Graveyard)]
    [InlineData("Indestructible", Zone.Battlefield)]
    public void Aerial_Assault_destroys_a_tapped_creature_and_counts_your_fliers(string keywords, Zone zone)
    {
        var game = Start(new Do("Untapped|Tapped"));
        var (untapped, tapped) = (Foe(game, "Untapped", keywords: "Flying"), Foe(game, "Tapped", keywords: keywords));
        Tap(game, tapped);
        Mine(game, keywords: "Flying");
        Put(game, "Serra Angel");
        Mine(game);
        Play(game, "Aerial Assault", "{2}{W}");
        Assert.Equal((zone, Zone.Battlefield, "22:20"), (In(game, tapped), In(game, untapped), Lives(game)));
    }

    [Theory]
    [InlineData("Elf", 26)]
    [InlineData("Bear", 22)]
    public void Luminescent_Rain_counts_permanents_of_the_chosen_type(string type, int life)
    {
        var game = Start(new Do(says: type));
        Mine(game, type: "Elf");
        Mine(game, type: "Elf Bear");
        Foe(game, type: "Elf");
        Put(game, Thing("Kin", "{1}", "Kindred", "Enchantment") with { Subtypes = ["Elf"] }, P0);
        Play(game, "Luminescent Rain", "{2}{G}");
        Assert.Equal($"{life}:20", Lives(game));
    }

    [Fact]
    public void Riot_Control_counts_their_creatures_and_prevents_damage_to_you()
    {
        var game = Start();
        Next(game, P1);
        var (foe, other, mine) = (Foe(game), Foe(game, "Other"), Mine(game));
        Play(game, "Riot Control", "{2}{W}");
        Assert.Equal("22:20", Lives(game));
        Fight(game, [foe, other], (mine, other));
        Hit(game, foe, P0, 3, combat: false);
        Hit(game, mine, P1, 1);
        Assert.Equal(("22:19", 2), (Lives(game), Damage(game, mine)));
        Turn(game, P0);
        Hit(game, foe, P0, 3, combat: false);
        Assert.Equal("19:19", Lives(game));
    }

    [Theory]
    [InlineData("P1", "20:26")]
    [InlineData("P0", "26:20")]
    public void Congregate_counts_all_creatures(string target, string lives)
    {
        var game = Start(new Do(target));
        Mine(game);
        Foe(game);
        Foe(game);
        Rock(game, P0);
        Play(game, "Congregate", "{3}{W}");
        Assert.Equal(lives, Lives(game));
    }

    [Fact]
    public void Respite_counts_the_attackers_and_prevents_combat_damage()
    {
        var game = Start();
        Next(game, P1);
        var (a, b, idle, mine) = (Foe(game, "A"), Foe(game, "B"), Foe(game, "Idle"), Mine(game));
        Attack(game, a, b);
        Play(game, "Respite", "{1}{G}");
        Assert.Equal("22:20", Lives(game));
        Combat(game, Step.DeclareBlockers, [a, b], (mine, a));
        Combat(game, Step.CombatDamage, [a, b], (mine, a));
        Assert.Equal(("22:20", 0, 0), (Lives(game), Damage(game, mine), Damage(game, a)));
        Hit(game, idle, P0, 1, combat: false);
        Assert.Equal("21:20", Lives(game));
    }

    [Theory]
    [InlineData("{G}{W}", 22)]
    [InlineData("{3}", 20)]
    [InlineData("Jace Beleren", 21)]
    public void Breathe_Your_Last_gains_one_for_each_color(string target, int life)
    {
        var game = Start(new Do("Rock"));
        Rock(game, P1);
        var victim = target[0] == '{' ? Foe(game, cost: target) : Put(game, target, P1);
        Play(game, "Breathe Your Last", "{1}{B}{B}");
        Assert.Equal((Zone.Graveyard, $"{life}:20"), (In(game, victim), Lives(game)));
    }

    [Fact]
    public void Sanguine_Sacrament_gains_twice_x_and_goes_under_the_library()
    {
        var game = Start();
        var card = PlayX(game, "Sanguine Sacrament", "{3}{W}{W}");
        Assert.Equal(("26:20", card), (Lives(game), game.P0().Library[^1]));
    }

    [Theory]
    [InlineData("P1", "20:23")]
    [InlineData("P0", "23:20")]
    public void Infirmary_Healer_enters_prepared_and_casts_a_copy_of_Stream_of_Life_once(string target, string lives)
    {
        var game = Start(new Do(target));
        var healer = Play(game, "Infirmary Healer // Stream of Life", "{1}{G}");
        Assert.Equal("2/3 Green Creature Cat Cleric", Looks(game, healer));
        Assert.Empty(Ways(game, healer, "{3}"));
        game.Take(Assert.Single(Ways(game, healer, "{3}{G}")), P0);
        Settle(game);
        Assert.Equal((lives, Zone.Battlefield), (Lives(game), In(game, healer)));
        Assert.Empty(Ways(game, healer, "{3}{G}"));
    }

    [Theory]
    [InlineData("Divination", 3)]
    [InlineData("Blaze", 5)]
    public void Electrosiphon_gets_energy_for_the_mana_value(string spell, int energy)
    {
        var game = Start(new Do(spell), new Do("P0", number: 4));
        Next(game, P1);
        var card = Cast(game, spell, P1, settle: false);
        Play(game, "Electrosiphon", "{U}{U}{R}");
        Assert.Equal((Zone.Graveyard, energy, 0, "20:20", 0), (In(game, card), game.P0().Energy, game.State.Player(P1).Energy, Lives(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Cant_Stay_Away_returns_a_small_creature_that_is_exiled_if_it_dies(bool flashback)
    {
        var game = Start(new Do("Four|Three"));
        var (four, three) = (Put(game, Creature("Four", cost: "{3}{G}"), P0, Zone.Graveyard), Put(game, Creature("Three", cost: "{2}{G}"), P0, Zone.Graveyard));
        if (flashback) Again(game, Put(game, "Can't Stay Away", zone: Zone.Graveyard), "{3}{W}{B}");
        else Play(game, "Can't Stay Away", "{W}{B}");
        Assert.Equal("Graveyard,Battlefield", Zones(game, four, three));
        Turn(game, P1);
        Cast(game, "Murder", P1);
        Assert.Equal(Zone.Exile, In(game, three));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Aethermages_Touch_puts_a_creature_in_until_your_end_step(bool yes)
    {
        var game = Start(new Do("Big", yes: yes, few: true));
        Next(game, P1);
        var big = Top(game, Creature("Big", 6, 6));
        ObjectId[] rest = [Top(game, "Serra Angel"), Top(game, "Opt"), Top(game, "Forest")];
        Play(game, "Aethermage's Touch", "{2}{W}{U}");
        if (!yes)
        {
            Assert.Equal((Zone.Library, 44), (In(game, big), Library(game)));
            Assert.Equal(new[] { big }.Concat(rest).ToHashSet(), game.P0().Library.TakeLast(4).ToHashSet());
            return;
        }
        Assert.Equal((Zone.Battlefield, 43), (In(game, big), Library(game)));
        Assert.Equal(rest.ToHashSet(), game.P0().Library.TakeLast(3).ToHashSet());
        Begin(game, Step.End, P1);
        Assert.Equal(Zone.Battlefield, In(game, big));
        Next(game, P0);
        Assert.Equal(Zone.Battlefield, In(game, big));
        Begin(game, Step.End);
        Assert.Equal(Zone.Hand, In(game, big));
    }

    [Fact]
    public void Whirlwind_Technique_loots_a_player_and_airbends_two()
    {
        var game = Start(new Picks("P1;Mine|Foe;Junk"), new Do("Junk"));
        var junk = Put(game, Thing("Junk", "{9}", "Artifact"), P1, Zone.Hand);
        var (mine, foe, other) = (Mine(game, cost: "{5}{G}"), Foe(game, cost: "{5}{G}"), Foe(game, "Other"));
        Play(game, "Whirlwind Technique", "{4}{U}{U}");
        Assert.Equal(("0:2", "Graveyard,Exile,Exile,Battlefield"), (Hands(game), Zones(game, junk, mine, foe, other)));
        Assert.Empty(Ways(game, foe, "{2}"));
        Assert.Empty(Ways(game, mine, "{1}"));
        game.Take(Assert.Single(Ways(game, mine, "{2}")), P0);
        Settle(game);
        Assert.Equal(Zone.Battlefield, In(game, mine));
        Turn(game, P1);
        game.Take(Assert.Single(Ways(game, foe, "{2}", P1)), P1);
        Settle(game);
        Assert.Equal((Zone.Battlefield, P1), (In(game, foe), Whose(game, foe)));
    }

    static bool CanTurnUp(Game game, ObjectId id, string mana)
    {
        Pool(game, mana);
        game.Emit(new PriorityGiven(P0));
        return game.LegalActions(P0).OfType<TurnFaceUp>().Any(x => x.Permanent == id);
    }

    [Fact]
    public void Ethereal_Ambush_manifests_two()
    {
        var game = Start();
        var (opt, angel) = (Top(game, "Opt"), Top(game, "Serra Angel"));
        Next(game, P1);
        Play(game, "Ethereal Ambush", "{3}{G}{U}");
        Assert.All(new[] { opt, angel }, x => Assert.Equal((true, "2/2 Colorless Creature"), (game.State.Object(x).FaceDown, Looks(game, x))));
        Assert.Equal((false, false, true), (CanTurnUp(game, opt, "{5}{U}"), CanTurnUp(game, angel, "{4}{W}"), CanTurnUp(game, angel, "{3}{W}{W}")));
        game.Take(game.LegalActions(P0).OfType<TurnFaceUp>().Single(x => x.Permanent == angel), P0);
        Assert.Equal("4/4 White Creature Angel", Looks(game, angel));
    }

    [Fact]
    public void Inaction_Injunction_detains_until_your_next_turn_and_draws()
    {
        var game = Start(new Do("Mine|Prodigal Pyromancer"));
        var (mine, tim) = (Mine(game), Put(game, "Prodigal Pyromancer", P1));
        Assert.True(Offered(game, tim, by: P1));
        Play(game, "Inaction Injunction", "{1}{U}");
        Assert.Equal((1, false), (Hand(game), Offered(game, tim, by: P1)));
        Assert.Equal("", Blocks(game, [mine], (tim, mine)));
        Turn(game, P1);
        Assert.Equal((false, false), (Offered(game, tim, by: P1), Attack(game, tim)));
        Turn(game, P0);
        Assert.Equal(("Prodigal Pyromancer", true), (Blocks(game, [mine], (tim, mine)), Offered(game, tim, by: P1)));
    }

    [Theory]
    [InlineData(false, 0, true)]
    [InlineData(true, 2, true)]
    [InlineData(false, 0, false)]
    public void Reasonable_Doubt_taxes_a_spell_and_suspects_up_to_one_creature(bool pays, int drawn, bool suspects)
    {
        var game = Start(new Picks(suspects ? "Divination;Foe" : "Divination;"));
        Next(game, P1);
        var foe = Foe(game);
        Cast(game, "Divination", P1, settle: false);
        Pool(game, pays ? "{2}" : "{1}", P1);
        Play(game, "Reasonable Doubt", "{1}{U}");
        Assert.Equal((drawn, suspects), (Hand(game, P1), Has(game, foe, "Menace")));
        Turn(game, P0);
        var mine = Mine(game);
        Assert.Equal(suspects ? "" : "Foe", Blocks(game, [mine], (foe, mine)));
    }

    [Theory]
    [InlineData(true, "{4}{U}{U}{U}")]
    [InlineData(false, "{7}{U}{U}{U}")]
    public void Hurkyls_Final_Meditation_returns_all_and_ends_the_turn(bool yours, string mana)
    {
        var game = Start();
        if (!yours) Next(game, P1);
        var (mine, stolen, foe, land) = (Mine(game), Rock(game, P1), Foe(game), Put(game, "Plains", P1));
        game.Emit(new ControlChanged(stolen, P0));
        Cast(game, "Opt", settle: false);
        var opt = game.State.Stack[^1].Spell.Value;
        var spell = Play(game, "Hurkyl's Final Meditation", mana);
        Assert.Equal("Hand,Hand,Hand,Battlefield,Exile,Exile", Zones(game, mine, stolen, foe, land, spell, opt));
        Assert.Equal(("1:2", true), (Hands(game), (bool)typeof(Game).GetField("_turnEnding", Hidden).GetValue(game)));
    }

    [Fact]
    public void Tlincalli_Hunter_casts_one_creature_a_turn_free_from_exile()
    {
        var game = Start(new Do("Serra Angel|Second"));
        var (angel, second) = (Put(game, "Serra Angel", zone: Zone.Graveyard), Put(game, Creature("Second"), P0, Zone.Graveyard));
        foreach (var card in new[] { "First", "Next" })
            Back(game, Put(game, "Tlincalli Hunter // Retrieve Prey", zone: Zone.Hand), "{1}{G}");
        Assert.Equal("Exile,Exile", Zones(game, angel, second));
        Assert.Empty(Ways(game, angel, ""));
        var hunter = Play(game, "Tlincalli Hunter // Retrieve Prey", "{5}{G}{G}");
        Assert.Equal(("7/7", true), (PT(game, hunter), Has(game, hunter, "Trample")));
        game.Take(Ways(game, angel, "").First(), P0);
        Settle(game);
        Assert.Equal(Zone.Battlefield, In(game, angel));
        Assert.Empty(Ways(game, second, ""));
        Assert.NotEmpty(Ways(game, second, "{1}{G}"));
        Turn(game, P1);
        Turn(game, P0);
        Assert.NotEmpty(Ways(game, second, ""));
    }

    [Fact]
    public void Retrieve_Prey_lets_the_card_be_cast_until_the_end_of_your_next_turn()
    {
        var game = Start(new Do("Theirs|Opt|Dead"));
        Put(game, Creature("Theirs"), P1, Zone.Graveyard);
        Put(game, "Opt", zone: Zone.Graveyard);
        var dead = Put(game, Creature("Dead"), P0, Zone.Graveyard);
        var hunter = Put(game, "Tlincalli Hunter // Retrieve Prey", zone: Zone.Hand);
        Back(game, hunter, "{1}{G}");
        Assert.Equal("Exile,Exile", Zones(game, dead, hunter));
        Assert.NotEmpty(Ways(game, hunter, "{5}{G}{G}"));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Empty(Ways(game, dead, "{1}"));
        Assert.NotEmpty(Ways(game, dead, "{1}{G}"));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Empty(Ways(game, dead, "{1}{G}"));
        Assert.NotEmpty(Ways(game, hunter, "{5}{G}{G}"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Lidless_Gaze_lets_you_play_the_top_cards_with_any_mana(bool flashback)
    {
        var game = Start();
        var (land, angel) = (Top(game, "Forest"), Top(game, "Serra Angel", P1));
        if (flashback) Again(game, Put(game, "Lidless Gaze", zone: Zone.Graveyard), "{2}{B}{R}");
        else Play(game, "Lidless Gaze", "{2}{B}{R}");
        Assert.Equal(("Exile,Exile", 40), (Zones(game, land, angel), Library(game, P1)));
        Assert.True(CanCast(game, land));
        Turn(game, P1);
        Assert.False(CanCast(game, angel, P1));
        Turn(game, P0);
        Assert.True(CanCast(game, land));
        Assert.True(Castable(game, angel, "{B}{B}{B}{B}{B}"));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal((false, false), (CanCast(game, land), CanCast(game, angel)));
    }

    [Fact]
    public void Failure_returns_a_spell_and_Comply_forbids_its_name_until_your_next_turn()
    {
        var game = Start(new Do("Divination", says: "Divination"));
        Next(game, P1);
        var spell = Cast(game, "Divination", P1, settle: false);
        var card = PlayX(game, "Failure // Comply", "{1}{U}");
        Assert.Equal((Zone.Hand, Zone.Graveyard, 1), (In(game, spell), In(game, card), Hand(game, P1)));
        Turn(game, P0);
        Back(game, card, "{W}");
        Assert.Equal(Zone.Exile, In(game, card));
        Assert.True(CanCast(game, Put(game, "Divination", zone: Zone.Hand)));
        Turn(game, P1);
        Assert.Equal((false, true), (CanCast(game, spell, P1), CanCast(game, Put(game, Bear, P1, Zone.Hand), P1)));
        Turn(game, P0);
        Turn(game, P1);
        Assert.True(CanCast(game, spell, P1));
        Assert.DoesNotContain(Ways(game, Put(game, "Failure // Comply", zone: Zone.Hand), "{W}"), x => x.Alternative == Game.BackFaceCast);
    }

    [Fact]
    public void Chronomantic_Escape_keeps_even_later_creatures_from_attacking_you_until_your_next_turn()
    {
        var game = Start();
        var jace = Put(game, "Jace Beleren");
        var foe = Foe(game);
        var spell = Play(game, "Chronomantic Escape", "{4}{W}{W}");
        Assert.Equal((Zone.Exile, 3), (In(game, spell), Counters(game, spell, "time")));
        Turn(game, P1);
        var late = Foe(game, "Late", keywords: "Haste");
        Fight(game, [foe, late]);
        Assert.Equal((20, true), (Life(game), In(game, jace) != Zone.Battlefield || Counters(game, jace, "loyalty") == 3));
        Next(game, P0, Step.Upkeep);
        Assert.Equal(2, Counters(game, spell, "time"));
        Turn(game, P1);
        Fight(game, [foe, late]);
        Assert.Equal(16, Life(game));
    }

    [Fact]
    public void Chronomantic_Escape_can_be_suspended()
    {
        var game = Start();
        var foe = Foe(game);
        var spell = Put(game, "Chronomantic Escape", zone: Zone.Hand);
        As(game, spell, "suspend", "{2}{W}");
        Assert.Equal((Zone.Exile, 3), (In(game, spell), Counters(game, spell, "time")));
        for (var i = 0; i < 3; i++) Next(game, P0, Step.Upkeep);
        Turn(game, P1);
        Fight(game, [foe]);
        Assert.Equal((3, 20), (Counters(game, spell, "time"), Life(game)));
    }

    [Fact]
    public void Taunt_from_the_Rampart_goads_and_stops_blocks_until_your_next_turn()
    {
        var game = Start();
        var (foe, other, mine) = (Foe(game), Foe(game, "Other"), Mine(game));
        Play(game, "Taunt from the Rampart", "{3}{R}{W}");
        Assert.Equal("", Blocks(game, [mine], (foe, mine), (other, mine)));
        Turn(game, P1);
        var late = Foe(game, "Late");
        Combat(game, Step.BeginCombat, []);
        Combat(game, Step.DeclareAttackers, []);
        Assert.Equal((true, true, false), (game.State.Object(foe).Attacking, game.State.Object(other).Attacking, game.State.Object(late).Attacking));
        Turn(game, P0);
        foreach (var id in new[] { foe, other }) game.Emit(new Untapped(id));
        Assert.Equal("Foe", Blocks(game, [mine], (foe, mine)));
        Turn(game, P1);
        Combat(game, Step.BeginCombat, []);
        Combat(game, Step.DeclareAttackers, []);
        Assert.False(game.State.Object(foe).Attacking);
    }

    /// <summary>What tapping a land for mana adds to an empty pool.</summary>
    static int Yield(Game game, ObjectId land)
    {
        game.Emit(new Untapped(land));
        Pool(game, "");
        game.TapsForManaByHand = [P0];
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<TapForMana>().First(x => x.Source == land), P0);
        game.TapsForManaByHand = [];
        return game.P0().Pool.Total;
    }

    [Fact]
    public void Pyre_Rhymer_has_prowess_and_its_Molten_Tide_doubles_Mountains()
    {
        var game = Start();
        var (mountain, forest) = (Put(game, "Mountain"), Put(game, "Forest"));
        Tap(game, mountain, forest);
        var rhymer = Play(game, "Pyre Rhymer // Molten Tide", "{1}{R}{R}");
        Assert.Equal("3/3", PT(game, rhymer));
        Assert.Equal((1, 1), (Yield(game, mountain), Yield(game, forest)));
        As(game, rhymer, "a copy of its spell", "{R}");
        Assert.Equal("4/4", PT(game, rhymer));
        Assert.Empty(Ways(game, rhymer, "{R}"));
        Assert.Equal((2, 1, 0), (Yield(game, mountain), Yield(game, forest), Of(game, Color.Red)));
        Tap(game, forest);
        game.Emit(new Untapped(mountain));
        Assert.True(Castable(game, Put(game, Creature("Two", cost: "{R}{R}"), P0, Zone.Hand), ""));
        Turn(game, P1);
        Assert.Equal(("3/3", 1), (PT(game, rhymer), Yield(game, mountain)));
    }

    [Fact]
    public void Bonus_Round_has_each_player_copy_their_instants_and_sorceries()
    {
        var game = Start(new Picks("P1;Foe"), new Do("P0"));
        var foe = Foe(game);
        Play(game, "Bonus Round", "{1}{R}{R}");
        Cast(game, "Shock");
        Assert.Equal(("20:18", 2), (Lives(game), Damage(game, foe)));
        Cast(game, "Shock", P1);
        Assert.Equal("16:18", Lives(game));
        Cast(game, Creature("Mine"));
        Assert.Equal(1, On(game, "Mine"));
        Turn(game, P1);
        Cast(game, "Shock", P1);
        Assert.Equal("14:18", Lives(game));
    }

    [Theory]
    [InlineData(true, 3)]
    [InlineData(false, 1)]
    public void Benefactors_Draught_untaps_all_and_draws_for_their_blockers(bool yours, int cards)
    {
        var game = Start();
        if (!yours) Next(game, P1);
        var (mine, my, foe, his) = (Mine(game), Mine(game, "My"), Foe(game), Foe(game, "His"));
        Tap(game, mine, my, foe, his);
        Play(game, "Benefactor's Draught", "{1}{G}");
        Assert.Equal(("uuuu", 1), (Taps(game, mine, my, foe, his), Hand(game)));
        if (yours) Assert.Equal("Foe,His", Blocks(game, [mine, my], (foe, mine), (his, mine)));
        else Assert.Equal("Mine,My", Blocks(game, [foe, his], (mine, foe), (my, his)));
        Assert.Equal(cards, Hand(game));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal("Foe", Blocks(game, [mine], (foe, mine)));
        Assert.Equal(cards, Hand(game));
    }

    [Fact]
    public void Spiritualize_gains_life_for_all_damage_the_creature_deals_this_turn()
    {
        var game = Start(new Do("Foe"));
        var (foe, mine) = (Foe(game), Mine(game));
        Play(game, "Spiritualize", "{2}{W}");
        Assert.Equal(1, Hand(game));
        Hit(game, foe, P0, 3, combat: false);
        Assert.Equal("20:20", Lives(game));
        Hit(game, foe, mine, 4);
        Hit(game, mine, P1, 2);
        Assert.Equal("24:18", Lives(game));
        Turn(game, P1);
        Hit(game, foe, P0, 3);
        Assert.Equal("21:18", Lives(game));
    }

    [Fact]
    public void Rain_of_Filth_lets_your_lands_be_sacrificed_for_black()
    {
        var game = Start();
        var (forest, island, plains) = (Put(game, "Forest"), Put(game, "Island"), Put(game, "Plains", P1));
        Tap(game, forest, island, plains);
        Play(game, "Rain of Filth", "{B}");
        var late = Put(game, "Swamp");
        Assert.Equal((false, false), (Offered(game, late), Offered(game, plains, by: P1)));
        Pool(game, "");
        game.Take(Assert.Single(Abilities(game, forest)), P0);
        Assert.Equal((Zone.Graveyard, 1, 1), (In(game, forest), Of(game, Color.Black), game.P0().Pool.Total));
        Turn(game, P1);
        Assert.False(Offered(game, island));
    }

    [Fact]
    public void Dragonrage_adds_red_for_attackers_that_can_then_be_pumped()
    {
        var game = Start();
        var (a, b, idle) = (Mine(game, "A"), Mine(game, "B"), Mine(game, "Idle"));
        Attack(game, a, b);
        Play(game, "Dragonrage", "{2}{R}");
        Assert.Equal((2, 2), (Of(game, Color.Red), game.P0().Pool.Total));
        Pay(game, a, "{R}");
        Pay(game, a, "{R}");
        Assert.Equal(("4/9", "2/9", false, true), (PT(game, a), PT(game, b), Offered(game, idle, "{R}"), Offered(game, b, "{R}")));
        Turn(game, P1);
        Assert.Equal(("2/9", false), (PT(game, a), Offered(game, a, "{R}")));
    }

    [Theory]
    [InlineData("Run Wild", "{G}", "{G}", true)]
    [InlineData("Resuscitate", "{1}{G}", "{1}", false)]
    public void Run_Wild_and_Resuscitate_let_a_creature_be_regenerated(string spell, string mana, string cost, bool one)
    {
        var game = Start(new Do("Mine"), new Do("Mine"));
        var (mine, other, foe) = (Mine(game), Mine(game, "Other"), Foe(game));
        Play(game, spell, mana);
        Assert.Equal((one, !one, false, false), (Has(game, mine, "Trample"), Offered(game, other, cost), Offered(game, foe, cost, by: P1), Offered(game, Mine(game, "Late"), cost)));
        Pay(game, mine, cost);
        Cast(game, "Murder", P1);
        Assert.Equal((Zone.Battlefield, true), (In(game, mine), Tapped(game, mine)));
        Cast(game, "Murder", P1);
        Assert.Equal(Zone.Graveyard, In(game, mine));
        Turn(game, P1);
        Assert.False(Offered(game, other, cost));
    }

    [Fact]
    public void Divergent_Growth_has_your_lands_make_any_color()
    {
        var game = Start();
        var (forest, plains) = (Put(game, "Forest"), Put(game, "Plains", P1));
        Tap(game, forest);
        Play(game, "Divergent Growth", "{G}");
        Assert.Equal(("BGRUW", "W"), (string.Concat(TapsFor(game, forest).Where(char.IsLetter).Distinct()), string.Concat(TapsFor(game, plains).Where(char.IsLetter))));
        Assert.Equal("G", string.Concat(TapsFor(game, Put(game, "Forest")).Where(char.IsLetter)));
        Turn(game, P1);
        Assert.Equal("G", string.Concat(TapsFor(game, forest).Where(char.IsLetter)));
    }

    [Fact]
    public void Psychic_Trance_has_your_Wizards_counter_spells()
    {
        var game = Start(new Do("Divination"));
        Next(game, P1);
        var (wizard, bear, foe) = (Mine(game, type: "Wizard"), Mine(game, "Bear"), Foe(game, type: "Wizard"));
        Play(game, "Psychic Trance", "{2}{U}{U}");
        var spell = Cast(game, "Divination", P1, settle: false);
        Assert.Equal((false, false), (Offered(game, bear), Offered(game, foe, by: P1)));
        Pay(game, wizard, "{T}");
        Assert.Equal((Zone.Graveyard, 0), (In(game, spell), Hand(game, P1)));
        Turn(game, P0);
        Cast(game, "Opt", settle: false);
        Assert.False(Offered(game, wizard));
    }

    [Theory]
    [InlineData("Gruesome Slaughter", "{6}", "{3}", "{1}{G}", true, false, false)]
    [InlineData("Brawl", "{3}{R}{R}", "{1}{G}", "{1}{G}", true, true, false)]
    [InlineData("Flame Fusillade", "{3}{R}", "{1}{G}", "{1}{G}", true, false, true)]
    [InlineData("Shoving Match", "{2}{U}", "{1}{G}", "{1}{G}", true, true, false)]
    public void Creatures_tap_to_hurt_or_tap_another_this_turn(string spell, string mana, string cost, string otherCost, bool mine, bool theirs, bool land)
    {
        var game = Start(new Do("Foe"));
        var (fighter, other, foe, forest) = (Mine(game, "Fighter", 3, cost: cost), Mine(game, "Other", cost: otherCost), Foe(game, cost: cost), Put(game, "Forest"));
        Tap(game, forest);
        Play(game, spell, mana);
        game.Emit(new Untapped(forest));
        Assert.Equal((mine, cost == otherCost, theirs, land, false), (Offered(game, fighter), Offered(game, other), Offered(game, foe, by: P1), Offered(game, forest), Offered(game, Mine(game, "Late", cost: cost))));
        Pay(game, fighter, "{T}");
        Assert.Equal((spell == "Shoving Match", spell is "Shoving Match" ? 0 : spell is "Flame Fusillade" ? 1 : 3), (Tapped(game, foe), Damage(game, foe)));
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(Offered(game, fighter));
    }

    [Fact]
    public void Flame_Fusillade_lets_a_land_hit_a_player()
    {
        var game = Start(new Do("P1"));
        var forest = Put(game, "Forest");
        Tap(game, forest);
        Play(game, "Flame Fusillade", "{3}{R}");
        game.Emit(new Untapped(forest));
        Pay(game, forest, "{T}");
        Assert.Equal("20:19", Lives(game));
    }

    [Theory]
    [InlineData("Infuse with Vitality", "{B}{G}", "2/9", "22:20", 0)]
    [InlineData("Feign Death", "{B}", "3/10", "20:20", 0)]
    [InlineData("Verdant Rebirth", "{1}{G}", "", "20:20", 1)]
    public void A_creature_that_dies_this_turn_comes_back_to_its_owner_once(string spell, string mana, string pt, string lives, int drawn)
    {
        var game = Start(new Do("Foe"));
        var (foe, other) = (Foe(game), Mine(game, "Other"));
        game.Emit(new ControlChanged(foe, P0));
        Play(game, spell, mana);
        Assert.Equal((spell == "Infuse with Vitality", lives, drawn), (Has(game, foe, "Deathtouch"), Lives(game), Hand(game)));
        Dies(game, other);
        Assert.Equal(Zone.Graveyard, In(game, other));
        Dies(game, foe);
        if (pt == "")
        {
            Assert.Equal((Zone.Hand, 1), (In(game, foe), Hand(game, P1)));
            return;
        }
        Assert.Equal((Zone.Battlefield, P1, true, pt), (In(game, foe), Whose(game, foe), Tapped(game, foe), PT(game, foe)));
        Dies(game, foe);
        Assert.Equal(Zone.Graveyard, In(game, foe));
    }

    [Theory]
    [InlineData("Infuse with Vitality")]
    [InlineData("Feign Death")]
    [InlineData("Verdant Rebirth")]
    [InlineData("Not Dead After All")]
    [InlineData("Showstopper")]
    public void A_creature_that_dies_a_turn_later_stays_dead(string spell)
    {
        var game = Start(new Do("Mine|Foe"));
        var (mine, foe) = (Mine(game), Foe(game));
        Cast(game, spell);
        Turn(game, P1);
        Dies(game, mine);
        Assert.Equal((Zone.Graveyard, 0), (In(game, mine), Damage(game, foe)));
    }

    [Theory]
    [InlineData("{W}", 1)]
    [InlineData("{1}{W}", 2)]
    public void Launch_the_Fleet_has_each_target_bring_a_Soldier(string mana, int soldiers)
    {
        var game = Start(new Do("A|B"));
        var (a, b) = (Mine(game, "A"), Mine(game, "B"));
        PlayX(game, "Launch the Fleet", mana);
        Attack(game, a, b);
        Assert.Equal(Enumerable.Repeat("1/1 White Creature Soldier", soldiers), Tokens(game).Select(x => Looks(game, x.Id)));
        Assert.All(Tokens(game), x => Assert.True(x.Tapped && x.Attacking));
        Combat(game, Step.DeclareBlockers, [a, b]);
        Combat(game, Step.CombatDamage, [a, b]);
        Assert.Equal(16 - soldiers, Life(game, P1));
        Turn(game, P1);
        Turn(game, P0);
        Attack(game, a, b);
        Assert.Equal(soldiers, Tokens(game).Count);
    }

    [Theory]
    [InlineData("Mine;Foe", 2)]
    [InlineData("Mine;", 0)]
    public void Legolass_Quick_Reflexes_shoots_as_it_is_tapped_and_cant_be_answered(string wants, int damage)
    {
        var game = Start(new Picks(wants));
        var (mine, foe) = (Mine(game), Foe(game));
        Tap(game, mine);
        var (shock, shaman) = (Put(game, "Shock", P1, Zone.Hand), Put(game, "Prodigal Pyromancer", P1));
        Assert.Equal((true, true), (CanCast(game, shock, P1), Offered(game, shaman, by: P1)));
        Play(game, "Legolas's Quick Reflexes", "{G}", settle: false);
        Assert.Equal((false, false), (CanCast(game, shock, P1), Offered(game, shaman, by: P1)));
        Settle(game);
        Assert.Equal((false, true, true), (Tapped(game, mine), Has(game, mine, "Reach"), Has(game, mine, "Hexproof")));
        game.Tap(mine);
        Settle(game);
        Assert.Equal(damage, Damage(game, foe));
        Turn(game, P1);
        Assert.False(Has(game, mine, "Reach") || Has(game, mine, "Hexproof"));
        game.Emit(new Untapped(mine));
        game.Tap(mine);
        Settle(game);
        Assert.Equal(0, Damage(game, foe));
    }

    [Fact]
    public void Showstopper_has_each_of_your_dying_creatures_burn_theirs()
    {
        var game = Start(new Do("Safe|Foe"));
        var (one, two, safe, foe) = (Mine(game, "One"), Mine(game, "Two"), Mine(game, "Safe"), Foe(game));
        Play(game, "Showstopper", "{1}{B}{R}");
        Dies(game, one);
        Assert.Equal((2, 0), (Damage(game, foe), Damage(game, safe)));
        Dies(game, two);
        Assert.Equal(4, Damage(game, foe));
        Dies(game, Mine(game, "Late"));
        Assert.Equal(4, Damage(game, foe));
    }

    [Fact]
    public void Driven_draws_and_Despair_discards_for_combat_damage_to_a_player()
    {
        var game = Start();
        PutMany(game, 3, Bear, P1, Zone.Hand);
        var (mine, my) = (Mine(game), Mine(game, "My"));
        var card = PlayX(game, "Driven // Despair", "{1}{G}");
        Assert.Equal((true, true, false), (Has(game, mine, "Trample"), Has(game, my, "Trample"), Has(game, mine, "Menace")));
        Hit(game, mine, P1, 1, combat: false);
        Assert.Equal("0:3", Hands(game));
        Back(game, card, "{1}{B}");
        Assert.Equal((Zone.Exile, true), (In(game, card), Has(game, mine, "Menace")));
        Fight(game, [mine, my]);
        Assert.Equal("2:1", Hands(game));
        Turn(game, P1);
        Turn(game, P0);
        Fight(game, [mine, my]);
        Assert.Equal(("2:1", false, false), (Hands(game), Has(game, mine, "Menace"), Has(game, mine, "Trample")));
    }

    [Fact]
    public void Open_into_Wonder_makes_x_unblockable_creatures_that_draw()
    {
        var game = Start(new Do("A|B|C"));
        var (a, b, c, foe, his) = (Mine(game, "A"), Mine(game, "B"), Mine(game, "C"), Foe(game), Foe(game, "His"));
        PlayX(game, "Open into Wonder", "{2}{U}{U}");
        Hit(game, a, P1, 1, combat: false);
        Assert.Equal(0, Hand(game));
        Fight(game, [a, b, c], (foe, a), (his, b));
        Assert.Equal((2, 13), (Hand(game), Life(game, P1)));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal("Foe", Blocks(game, [a], (foe, a)));
    }

    [Theory]
    [InlineData(true, Zone.Hand)]
    [InlineData(false, Zone.Battlefield)]
    public void Arm_with_Aether_may_return_a_creature_for_any_damage_to_the_opponent(bool yes, Zone zone)
    {
        var game = Start(new Do("Mine|Foe", yes: yes, few: !yes));
        var (mine, foe, other) = (Mine(game), Foe(game), Foe(game, "Other"));
        Play(game, "Arm with Aether", "{2}{U}");
        Hit(game, mine, other, 1);
        Assert.Equal(Zone.Battlefield, In(game, foe));
        Hit(game, mine, P1, 1, combat: false);
        Assert.Equal((zone, Zone.Battlefield, Zone.Battlefield), (In(game, foe), In(game, mine), In(game, other)));
        Turn(game, P1);
        Hit(game, mine, P1, 1);
        Assert.Equal(Zone.Battlefield, In(game, other));
    }

    [Theory]
    [InlineData(true, 4)]
    [InlineData(false, 0)]
    public void Commando_Raid_may_have_it_hit_a_creature_too(bool yes, int damage)
    {
        var game = Start(new Do("Foe|Mine", yes: yes));
        var (mine, foe) = (Mine(game, power: 4), Foe(game));
        Play(game, "Commando Raid", "{2}{R}");
        Hit(game, mine, P1, 1, combat: false);
        Assert.Equal(0, Damage(game, foe));
        Fight(game, [mine]);
        Assert.Equal((damage, 0, 15), (Damage(game, foe), Damage(game, mine), Life(game, P1)));
        Turn(game, P1);
        Turn(game, P0);
        Fight(game, [mine]);
        Assert.Equal(0, Damage(game, foe));
    }

    [Fact]
    public void Strength_of_Will_turns_damage_into_counters()
    {
        var game = Start(new Do("Foe|Mine"), new Do("Mine"));
        var (mine, foe) = (Mine(game, toughness: 2), Foe(game));
        Play(game, "Strength of Will", "{1}{G}");
        Assert.Equal((true, false), (Has(game, mine, "Indestructible"), Has(game, foe, "Indestructible")));
        Hit(game, foe, mine, 3);
        Assert.Equal((Zone.Battlefield, "5/5"), (In(game, mine), PT(game, mine)));
        Cast(game, "Murder", P1);
        Assert.Equal(Zone.Battlefield, In(game, mine));
        Turn(game, P1);
        Hit(game, foe, mine, 1);
        Assert.Equal(("5/5", false), (PT(game, mine), Has(game, mine, "Indestructible")));
    }

    [Fact]
    public void Not_Dead_After_All_returns_it_tapped_with_a_Wicked_Role()
    {
        var game = Start(new Do("Foe|Mine"));
        var mine = Mine(game);
        Foe(game);
        Play(game, "Not Dead After All", "{B}");
        Dies(game, mine);
        Assert.Equal((Zone.Battlefield, true, "3/10"), (In(game, mine), Tapped(game, mine), PT(game, mine)));
        var role = Assert.Single(Tokens(game));
        Assert.Equal((mine, "Colorless Enchantment Aura Role", "20:20"), (role.AttachedTo.Value, Looks(game, role.Id), Lives(game)));
        Dies(game, mine);
        Assert.Equal((Zone.Graveyard, 0, "20:19"), (In(game, mine), Tokens(game).Count, Lives(game)));
    }

    [Fact]
    public void Apex_of_Power_exiles_seven_to_cast_and_adds_ten_of_a_color()
    {
        var game = Start(new Do(says: "Blue"));
        var (land, angel, opt) = (Top(game, "Forest"), Top(game, "Serra Angel"), Top(game, "Divination"));
        Play(game, "Apex of Power", "{7}{R}{R}{R}");
        Assert.Equal((10, 10, 36), (Of(game, Color.Blue), game.P0().Pool.Total, Library(game)));
        Assert.Equal((false, false, true), (CanCast(game, land), Castable(game, angel, "{10}"), Castable(game, angel, "{3}{W}{W}")));
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(CanCast(game, opt));
    }

    [Fact]
    public void Apex_of_Power_cast_from_exile_adds_no_mana()
    {
        var game = Start(new Do(says: "Blue"));
        var apex = Top(game, "Apex of Power");
        Cast(game, "Lidless Gaze");
        game.Take(Ways(game, apex, "{7}{R}{R}{R}").First(), P0);
        Settle(game);
        Assert.Equal((0, 33), (game.P0().Pool.Total, Library(game)));
        Assert.Equal(Zone.Graveyard, In(game, apex));
    }

    static bool Is(Game game, ObjectId id, params string[] types) => types.All(Now(game, id).IsOfNamedType);

    [Fact]
    public void Volatile_Claws_pumps_your_creatures_of_every_type()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        Play(game, "Volatile Claws", "{2}{R}");
        Assert.Equal(("4/9", "2/9", true, false), (PT(game, mine), PT(game, foe), Is(game, mine, "Bear", "Goblin", "Elf"), Is(game, foe, "Goblin")));
        Assert.Equal("2/9", PT(game, Mine(game, "Late")));
        Turn(game, P1);
        Assert.Equal(("2/9", false), (PT(game, mine), Is(game, mine, "Goblin")));
    }

    [Fact]
    public void Wings_of_Velis_Vel_is_every_type_and_makes_a_flying_four_four_of_every_type()
    {
        var game = Start(new Do("Foe"));
        var (mine, foe) = (Mine(game), Foe(game, power: 6));
        Count(game, foe, "+1/+1", 1);
        var card = Play(game, "Wings of Velis Vel", "{1}{U}");
        Assert.True(Is(game, card, "Goblin", "Shapeshifter"));
        Assert.Equal(("5/5", true, true, false), (PT(game, foe), Has(game, foe, "Flying"), Is(game, foe, "Bear", "Goblin"), Has(game, mine, "Flying")));
        Turn(game, P1);
        Assert.Equal(("7/10", false, false), (PT(game, foe), Has(game, foe, "Flying"), Is(game, foe, "Goblin")));
    }

    [Fact]
    public void Polymorphists_Jest_makes_blue_Frogs_of_a_players_creatures()
    {
        var game = Start(new Do("P1"));
        var (angel, golem, mine) = (Put(game, "Serra Angel", P1), Rock(game, P1, "Golem", types: "Artifact Creature"), Mine(game));
        Count(game, angel, "+1/+1", 1);
        Play(game, "Polymorphist's Jest", "{1}{U}{U}");
        Assert.Equal(("2/2 Blue Creature Frog", "1/1 Blue Artifact Creature Frog", "2/9 Green Creature Bear"), (Looks(game, angel), Looks(game, golem), Looks(game, mine)));
        Assert.False(Has(game, angel, "Flying") || Has(game, angel, "Vigilance"));
        Assert.True(Has(game, Put(game, "Serra Angel", P1), "Flying"));
        Turn(game, P1);
        Assert.Equal(("5/5 White Creature Angel", true), (Looks(game, angel), Has(game, angel, "Flying")));
    }

    [Fact]
    public void Mordenkainens_Polymorph_makes_a_Dragon_that_keeps_its_abilities()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, keywords: "Trample");
        var other = Foe(game, "Other");
        Count(game, foe, "+1/+1", 1);
        Play(game, "Mordenkainen's Polymorph", "{1}{U}");
        Assert.Equal(("5/5 Green Creature Dragon", true, true, "2/9 Green Creature Bear"), (Looks(game, foe), Has(game, foe, "Flying"), Has(game, foe, "Trample"), Looks(game, other)));
        Turn(game, P1);
        Assert.Equal(("3/10 Green Creature Bear", false), (Looks(game, foe), Has(game, foe, "Flying")));
    }

    [Theory]
    [InlineData("Rock", "4/4 Colorless Artifact Creature")]
    [InlineData("Mine", "4/4 Green Artifact Creature Bear")]
    public void I_Am_Iron_Man_animates_an_artifact_or_arms_a_creature(string target, string looks)
    {
        var game = Start(new Do("Idol|" + target));
        var it = target == "Rock" ? Rock(game, P0) : Mine(game);
        Put(game, Idol, P1);
        var before = Looks(game, it);
        Play(game, "I Am Iron Man", "{2}{U}");
        Assert.Equal((looks, true, 1), (Looks(game, it), Has(game, it, "Flying"), Hand(game)));
        Turn(game, P1);
        Assert.Equal((before, false), (Looks(game, it), Has(game, it, "Flying")));
    }

    [Theory]
    [InlineData("Chain of Smog", "{1}{B}")]
    [InlineData("Chain of Acid", "{3}{G}")]
    public void Chain_of_Smog_and_Chain_of_Acid_are_copied_by_the_player_they_hit(string spell, string mana)
    {
        var game = Start(new Do("P1|Theirs", no: "copy"), new Do("P0|Mine"));
        var (mine, theirs) = (Rock(game, P0, "Mine"), Rock(game, P1, "Theirs"));
        PutMany(game, 3, Bear, P0, Zone.Hand);
        PutMany(game, 3, Bear, P1, Zone.Hand);
        Play(game, spell, mana);
        Assert.Equal(P1, Assert.Single(game.Log.OfType<SpellCopied>()).Item.Controller);
        Assert.Equal(spell == "Chain of Smog" ? ("1:1", "Battlefield,Battlefield") : ("3:3", "Graveyard,Graveyard"), (Hands(game), Zones(game, mine, theirs)));
    }

    [Fact]
    public void A_Triskelavite_is_sacrificed_by_who_controls_it_for_one_damage()
    {
        var game = Start(second: new Do("P0"));
        var maker = Put(game, "Triskelavus");
        Pay(game, maker, "{1}");
        var token = Assert.Single(Tokens(game)).Id;
        Assert.Equal((2, "1/1 Colorless Artifact Creature Triskelavite", true), (Counters(game, maker), Looks(game, token), Has(game, token, "Flying")));
        game.Emit(new ControlChanged(token, P1));
        Assert.False(Offered(game, token));
        Pay(game, token, by: P1);
        Assert.Equal((0, "19:20"), (Tokens(game, P1).Count, Lives(game)));
    }

    [Fact]
    public void Boneshard_Slasher_with_threshold_is_sacrificed_when_targeted()
    {
        var game = Start(new Do("Boneshard Slasher"));
        var slasher = Put(game, "Boneshard Slasher");
        PutMany(game, 6, Bear, P0, Zone.Graveyard);
        Cast(game, "Giant Growth");
        Assert.Equal((Zone.Battlefield, "6/6"), (In(game, slasher), PT(game, slasher)));
        Cast(game, "Giant Growth");
        Assert.Equal(Zone.Graveyard, In(game, slasher));
    }
}
