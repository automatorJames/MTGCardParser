namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of the cards of parcel 073: triggers that put counters on something.</summary>
public sealed class Parcel073Tests : CardPlay
{
    /// <summary>A 2/2 "Mine" for player 0 and a 2/2 "Foe" for player 1.</summary>
    static (ObjectId Mine, ObjectId Foe) Pair(Game game) => (Put(game, Creature("Mine"), P0), Put(game, Creature("Foe"), P1));

    static ObjectId Play(Game game, string land, PlayerId? by = null)
    {
        var id = Put(game, land, by, Zone.Hand);
        game.Emit(new PriorityGiven(by ?? P0));
        game.Take(game.LegalActions(by ?? P0).OfType<PlayLand>().First(x => x.Card == id), by ?? P0);
        Settle(game);
        return id;
    }

    /// <summary>Casts a card where it lies, in the way asked for: the first that isn't the plain one, or the plain one.</summary>
    static void CastFrom(Game game, ObjectId id, bool other = false, PlayerId? by = null, int each = 4)
    {
        var player = by ?? P0;
        Mana(game, each, player);
        game.Emit(new PriorityGiven(player));
        game.Take(game.LegalActions(player).OfType<CastSpell>().First(x => x.Card == id && (x.Alternative != -1) == other), player);
        Settle(game);
    }

    static ObjectId CastAs(Game game, string card, bool other)
    {
        var id = Put(game, card, zone: Zone.Hand);
        CastFrom(game, id, other);
        return id;
    }

    static void Ready(Game game, ObjectId id)
    {
        game.Emit(new Untapped(id));
        game.Emit(new SummoningSicknessCleared(game.State.Object(id).Controller));
    }

    static List<TapForMana> ManaOf(Game game, ObjectId source, PlayerId? by = null)
    {
        game.TapsForManaByHand = [by ?? P0];
        game.Emit(new PriorityGiven(by ?? P0));
        var ways = game.LegalActions(by ?? P0).OfType<TapForMana>().Where(x => x.Source == source).ToList();
        game.TapsForManaByHand = [];
        return ways;
    }

    static string Taps(Game game, ObjectId source)
    {
        Ready(game, source);
        return string.Join(",", ManaOf(game, source).Select(x => x.Color is { } c ? ManaCost.Symbol(c) : "C").Order());
    }

    static ObjectId Wear(Game game, string attachment, ObjectId on, PlayerId? of = null)
    {
        var id = Put(game, attachment, of);
        game.Emit(new Attached(id, on));
        Settle(game);
        return id;
    }

    static void Draws(Game game, int count, PlayerId? who = null)
    {
        game.Draw(who ?? P0, count);
        Settle(game);
    }

    static void Discards(Game game, string card, PlayerId? who = null)
    {
        game.Discard(who ?? P0, Put(game, card, who, Zone.Hand));
        Settle(game);
    }

    /// <summary>A whole combat as <see cref="CardPlay.Fight"/> has it, but what triggers on first-strike damage resolves before the regular damage, and combat ends.</summary>
    static void Battle(Game game, ObjectId[] attackers, params (ObjectId Blocker, ObjectId Attacker)[] blocks)
    {
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers })
            Combat(game, step, attackers, blocks);
        Strikes(game);
        Combat(game, Step.EndCombat, attackers, blocks);
        game.Emit(new CombatEnded());
    }

    static void Strikes(Game game)
    {
        Begin(game, Step.CombatDamage, game.State.ActivePlayer);
        var damage = typeof(Game).GetMethod("CombatDamage", Hidden);
        var again = (bool)damage.Invoke(game, [false, true]);
        Settle(game);
        if (again)
            damage.Invoke(game, [true, true]);
        Settle(game);
    }

    static (int, int) Both(Game game, ObjectId one, ObjectId two) => (Counters(game, one), Counters(game, two));

    [Fact]
    public void Necklace_of_Girion_sees_my_green_spells_and_my_Forests()
    {
        var game = Start(new Do("Foe|Mine"));
        var (mine, foe) = Pair(game);
        var it = Cast(game, "Necklace of Girion");
        Assert.Equal((0, "G"), (Counters(game, mine), Taps(game, it)));
        Cast(game, Creature("Elf"));
        Assert.Equal((1, 0), Both(game, mine, foe));
        Cast(game, Creature("Goblin", cost: "{1}{R}"));
        Cast(game, "Giant Growth", P1);
        Enter(game, "Forest", P1);
        Enter(game, "Plains");
        Assert.Equal((1, 0), Both(game, mine, foe));
        Enter(game, "Forest");
        Assert.Equal((2, 0), Both(game, mine, foe));
    }

    [Theory]
    [InlineData("Mine", "2/2", 1, 0)]
    [InlineData("Restless Bivouac", "3/3", 0, 1)]
    public void Restless_Bivouac_attacks_as_an_ox_and_grows_a_creature(string target, string pt, int onMine, int onIt)
    {
        var game = Start(new Do("Foe|" + target));
        var (mine, foe) = Pair(game);
        var it = Play(game, "Restless Bivouac");
        Assert.True(game.State.Object(it).Tapped);
        Assert.Equal("R,W", Taps(game, it));
        Use(game, it, "becomes");
        var now = Now(game, it);
        Assert.Equal(("2/2", true, true, true), (PT(game, it), now.Types.Contains("Land"), now.Types.Contains("Creature"), now.Subtypes.Contains("Ox")));
        Assert.True(now.Colors.SetEquals([Color.Red, Color.White]));
        Ready(game, it);
        Battle(game, [it]);
        Assert.Equal((pt, onMine, onIt, 0, 18 - onIt), (PT(game, it), Counters(game, mine), Counters(game, it), Counters(game, foe), Life(game, P1)));
        Next(game, P1);
        Assert.Equal((false, true, onIt), (Now(game, it).Types.Contains("Creature"), Now(game, it).Types.Contains("Land"), Counters(game, it)));
    }

    [Fact]
    public void Reputable_Merchant_grows_a_creature_coming_and_going()
    {
        var game = Start(new Do("Foe|Mine"));
        var (mine, foe) = Pair(game);
        var it = Cast(game, "Reputable Merchant");
        Assert.Equal((1, 0), Both(game, mine, foe));
        Dies(game, it);
        Assert.Equal((2, 0), Both(game, mine, foe));
    }

    [Fact]
    public void Shadewing_Laureate_mourns_other_fliers_of_mine()
    {
        var game = Start(new Do("Foe|Mine"));
        var (mine, foe) = Pair(game);
        var it = Cast(game, "Shadewing Laureate");
        Assert.True(Has(game, it, "Flying"));
        Dies(game, Put(game, "Storm Crow"));
        Assert.Equal((1, 0), Both(game, mine, foe));
        Dies(game, Put(game, Bear, P0));
        Dies(game, Put(game, "Storm Crow", P1));
        Assert.Equal((1, 0), Both(game, mine, foe));
        var lifted = Put(game, Bear, P0);
        Wear(game, "Flight", lifted);
        Dies(game, lifted);
        Assert.Equal((2, 0), Both(game, mine, foe));
        Dies(game, it);
        Assert.Equal((2, 0), Both(game, mine, foe));
    }

    [Fact]
    public void Goblin_Assault_Team_dying_grows_only_a_creature_that_lives_on()
    {
        var game = Start(new Do("Foe|Mine|Big"));
        var (mine, foe) = Pair(game);
        var big = Put(game, Creature("Big", 4, 4), P0);
        var it = Cast(game, "Goblin Assault Team");
        Assert.True(Has(game, it, "Haste"));
        Dies(game, it);
        Assert.Equal((1, 0, 0), (Counters(game, mine), Counters(game, foe), Counters(game, big)));
        Count(game, mine, "+1/+1", -1);
        var second = Cast(game, "Goblin Assault Team");
        Cast(game, "Pyroclasm");
        Assert.Equal(("Graveyard,Graveyard", 1), (Zones(game, mine, second), Counters(game, big)));
    }

    [Fact]
    public void Odrics_Outrider_sees_itself_and_others_of_mine_die()
    {
        var game = Start(new Do("Foe|Mine"));
        var (mine, foe) = Pair(game);
        var it = Cast(game, "Odric's Outrider");
        Dies(game, Put(game, Bear, P0));
        Assert.Equal((1, 0), Both(game, mine, foe));
        Dies(game, Put(game, Bear, P1));
        Assert.Equal((1, 0), Both(game, mine, foe));
        Dies(game, it);
        Assert.Equal((2, 0), Both(game, mine, foe));
    }

    [Fact]
    public void Builders_Talent_goes_up_its_levels()
    {
        var game = Start(new Do("Foe|Mine|Ornithopter|Sol Ring"));
        var (mine, foe) = Pair(game);
        var it = Cast(game, "Builder's Talent");
        var wall = Assert.Single(Tokens(game)).Id;
        Assert.Equal(("0/4", true, true), (PT(game, wall), Has(game, wall, "Defender"), Now(game, wall).Subtypes.Contains("Wall")));
        Assert.True(Now(game, wall).Colors.SetEquals([Color.White]));
        Enter(game, "Sol Ring");
        Assert.Equal(0, Counters(game, mine));
        Mana(game);
        Assert.Contains("level 2", Assert.Single(Abilities(game, it)).Text, StringComparison.OrdinalIgnoreCase);
        Use(game, it, "level 2");
        Enter(game, "Icy Manipulator");
        Assert.Equal((1, 0), Both(game, mine, foe));
        Enter(game, "Ornithopter");
        Enter(game, "Forest");
        Enter(game, "Icy Manipulator", P1);
        Assert.Equal(1, Counters(game, mine));
        Put(game, "Bonesplitter", zone: Zone.Graveyard);
        Put(game, "Icy Manipulator", zone: Zone.Graveyard);
        Cast(game, "Open the Vaults");
        Assert.Equal((1, 2), (On(game, "Bonesplitter"), Counters(game, mine)));
        var bird = Put(game, "Ornithopter", zone: Zone.Graveyard);
        var ring = Put(game, "Sol Ring", zone: Zone.Graveyard);
        Use(game, it, "level 3");
        Assert.Equal(("Graveyard,Battlefield", 3), (Zones(game, bird, ring), Counters(game, mine)));
    }

    [Fact]
    public void Olag_and_Miau_join_cats_and_zombies()
    {
        var game = Start(new Do("Foe|Zom|Tom"));
        var cat = Put(game, Creature("Tom", type: "Cat"), P0);
        var zombie = Put(game, Creature("Zom", type: "Zombie"), P0);
        var foe = Put(game, Creature("Foe", type: "Cat"), P1);
        var it = Cast(game, "Olag and Miau, New Friends");
        Assert.Equal((0, 0), Both(game, cat, zombie));
        var second = Put(game, Creature("Ghoul", type: "Zombie"), P0);
        Settle(game);
        Assert.Equal((1, 0), Both(game, cat, zombie));
        Put(game, Creature("Kitten", type: "Cat"), P0);
        Settle(game);
        Assert.Equal((1, 1), Both(game, cat, zombie));
        var theirs = Put(game, Creature("Foe", type: "Zombie"), P1);
        Settle(game);
        Assert.Equal((1, 1, 0), (Counters(game, cat), Counters(game, zombie), Counters(game, foe)));
        foreach (var tapped in new[] { it, second, theirs, Put(game, Bear, P0) })
            game.Emit(new Tapped(tapped));
        Begin(game, Step.End);
        Assert.Equal((20, 18), (Life(game), Life(game, P1)));
        Begin(game, Step.End, P1);
        Assert.Equal((20, 18), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData(3, 0, false, 1)]
    [InlineData(2, 3, true, 0)]
    public void Idyllic_Grange_wants_three_other_Plains_of_mine(int plains, int theirs, bool tapped, int counters)
    {
        var game = Start(new Do("Foe|Mine"));
        var (mine, foe) = Pair(game);
        for (var i = 0; i < 3; i++)
        {
            if (i < plains) Put(game, "Plains");
            if (i < theirs) Put(game, "Plains", P1);
        }
        var it = Play(game, "Idyllic Grange");
        Assert.Equal((tapped, counters, 0), (game.State.Object(it).Tapped, Counters(game, mine), Counters(game, foe)));
        Assert.Equal("W", Taps(game, it));
    }

    [Fact]
    public void Long_Feng_sees_my_other_creatures_and_my_lands_go()
    {
        var game = Start(new Do("Foe|Mine"));
        var (mine, foe) = Pair(game);
        var it = Cast(game, "Long Feng, Grand Secretariat");
        Dies(game, Put(game, Bear, P0));
        Assert.Equal(1, Counters(game, mine));
        Dies(game, Put(game, "Forest"));
        Assert.Equal(2, Counters(game, mine));
        Cast(game, "Raise the Alarm");
        Dies(game, Tokens(game)[0].Id);
        Assert.Equal(3, Counters(game, mine));
        Dies(game, Put(game, "Forest", P1));
        Dies(game, Put(game, Bear, P1));
        Dies(game, Put(game, "Sol Ring"));
        Discards(game, "Forest");
        game.MoveToZone(Put(game, Bear, P0), Zone.Hand);
        Settle(game);
        Dies(game, it);
        Assert.Equal((3, 0), Both(game, mine, foe));
    }

    [Fact]
    public void Hardened_Academic_sees_my_graveyard_left()
    {
        var game = Start(new Do("Foe|Mine|P0"), new Do("P1"));
        var (mine, foe) = Pair(game);
        var it = Cast(game, "Hardened Academic");
        Assert.Equal((true, true, false), (Has(game, it, "Flying"), Has(game, it, "Haste"), Has(game, it, "Lifelink")));
        Put(game, Bear, P0, Zone.Hand);
        Use(game, it, "lifelink");
        Assert.Equal((0, true, 0), (Hand(game), Has(game, it, "Lifelink"), Counters(game, mine)));
        Put(game, Bear, P0, Zone.Graveyard);
        Put(game, Bear, P1, Zone.Graveyard);
        Use(game, Put(game, "Tormod's Crypt", P1), by: P1);
        Assert.Equal(0, game.P1().Graveyard.Count(x => game.State.Object(x).Card.Name == "Test Bear"));
        Assert.Equal(0, Counters(game, mine));
        Use(game, Put(game, "Tormod's Crypt"));
        Assert.Equal((0, 1, 0), (game.P0().Graveyard.Count, Counters(game, mine), Counters(game, foe)));
        Put(game, Bear, P0, Zone.Graveyard);
        Cast(game, "Raise Dead");
        Assert.Equal((1, 2), (Hand(game), Counters(game, mine)));
        Next(game, P1);
        Assert.False(Has(game, it, "Lifelink"));
    }

    [Fact]
    public void Invasion_of_Moag_defeated_becomes_Dryads()
    {
        var game = Start(new Do("Foe|Mine"));
        var (mine, foe) = Pair(game);
        var it = Cast(game, "Invasion of Moag // Bloomwielder Dryads");
        Assert.Equal((5, 1, 0), (Counters(game, it, "defense"), Counters(game, mine), Counters(game, foe)));
        Hit(game, mine, it, 5);
        Assert.Equal((Zone.Battlefield, 1, "3/3", true), (In(game, it), On(game, "Bloomwielder Dryads"), PT(game, it), Has(game, it, "Ward")));
        Begin(game, Step.End);
        Assert.Equal((2, 0), Both(game, mine, foe));
        Next(game, P1, Step.End);
        Assert.Equal((2, 0), Both(game, mine, foe));
    }

    [Fact]
    public void Lady_Spider_grows_a_spider_for_each_discard()
    {
        var game = Start(new Do("Foe|Mine|Web"));
        var (mine, _) = Pair(game);
        var web = Put(game, Creature("Web", type: "Spider"), P0);
        var foe = Put(game, Creature("Foe", type: "Spider"), P1);
        Assert.True(Has(game, Cast(game, "Lady Spider, Maybelle Reilly"), "Reach"));
        Cast(game, "Faithless Looting");
        Assert.Equal((2, 0, 0), (Counters(game, web), Counters(game, mine), Counters(game, foe)));
        Discards(game, "Shock", P1);
        Assert.Equal(2, Counters(game, web));
    }

    [Fact]
    public void Jace_Arcane_Strategist_sees_the_second_card_of_each_turn()
    {
        var game = Start(new Do("Foe|Mine"));
        var (mine, foe) = Pair(game);
        var it = Cast(game, "Jace, Arcane Strategist");
        Use(game, it, "draw a card");
        Assert.Equal((5, 1, 0), (Counters(game, it, "loyalty"), Hand(game), Counters(game, mine)));
        Draws(game, 1);
        Assert.Equal((1, 0), Both(game, mine, foe));
        Draws(game, 2);
        Assert.Equal(1, Counters(game, mine));
        Next(game, P1);
        Draws(game, 2, P1);
        Assert.Equal(1, Counters(game, mine));
        Draws(game, 3);
        Assert.Equal(2, Counters(game, mine));
    }

    [Fact]
    public void Jace_Arcane_Strategist_lets_creatures_through_also_those_that_come_later()
    {
        var game = Start();
        var (mine, foe) = Pair(game);
        var other = Put(game, Creature("Foe"), P1);
        var it = Enter(game, "Jace, Arcane Strategist");
        Count(game, it, "loyalty", 3);
        Use(game, it, "blocked");
        Assert.Equal(Zone.Graveyard, In(game, it));
        var late = Put(game, Bear, P0);
        Battle(game, [mine, late], (foe, mine), (other, late));
        Assert.Equal(16, Life(game, P1));
        Next(game, P1);
        Next(game, P0);
        Ready(game, mine);
        Battle(game, [mine], (foe, mine));
        Assert.Equal(16, Life(game, P1));
    }

    [Fact]
    public void Primeval_Bounty_rewards_each_kind_of_play()
    {
        var game = Start(new Do("Foe|Mine"), new Do("Foe"));
        var (mine, foe) = Pair(game);
        Cast(game, "Primeval Bounty");
        Assert.Empty(Tokens(game));
        Cast(game, Bear);
        var beast = Assert.Single(Tokens(game)).Id;
        Assert.Equal(("3/3", true, 0), (PT(game, beast), Now(game, beast).Subtypes.Contains("Beast"), Counters(game, mine)));
        Assert.True(Now(game, beast).Colors.SetEquals([Color.Green]));
        Cast(game, "Sol Ring");
        Assert.Equal((3, 0, 1), (Counters(game, mine), Counters(game, foe), Tokens(game).Count));
        Cast(game, "Giant Growth", P1);
        Enter(game, "Forest", P1);
        Assert.Equal((3, 20), (Counters(game, mine), Life(game)));
        Play(game, "Forest");
        Assert.Equal((3, 23), (Counters(game, mine), Life(game)));
    }

    [Fact]
    public void Acid_Spewer_Dragon_unmasked_grows_the_other_dragons()
    {
        var game = Start();
        var (mine, _) = Pair(game);
        var dragon = Put(game, Creature("Wyrm", type: "Dragon"), P0);
        var foe = Put(game, Creature("Foe", type: "Dragon"), P1);
        var it = CastAs(game, "Acid-Spewer Dragon", other: true);
        Assert.Equal((true, "2/2", false), (game.State.Object(it).FaceDown, PT(game, it), Has(game, it, "Flying")));
        Mana(game);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<TurnFaceUp>().Single(x => x.Permanent == it), P0);
        Settle(game);
        Assert.Equal((false, "4/4", true, true), (game.State.Object(it).FaceDown, PT(game, it), Has(game, it, "Flying"), Has(game, it, "Deathtouch")));
        Assert.Equal((1, 1, 0, 0), (Counters(game, it), Counters(game, dragon), Counters(game, foe), Counters(game, mine)));
        Assert.Equal((1, "3/3"), (Counters(game, dragon), PT(game, Cast(game, "Acid-Spewer Dragon"))));
    }

    [Fact]
    public void Drana_helps_the_attackers_who_strike_after_her()
    {
        var game = Start();
        var (mine, foe) = Pair(game);
        var home = Put(game, Bear, P0);
        var it = Cast(game, "Drana, Liberator of Malakir");
        Ready(game, it);
        Battle(game, [it, mine]);
        Assert.Equal((15, 1, 1, 0, 0), (Life(game, P1), Counters(game, it), Counters(game, mine), Counters(game, home), Counters(game, foe)));
    }

    [Fact]
    public void Light_of_the_Legion_mentors_the_lesser_and_leaves_light_to_the_white()
    {
        var game = Start(new Do("Foe|Big|Mine"));
        var (mine, _) = Pair(game);
        var white = Put(game, Creature("White", cost: "{1}{W}"), P0);
        var foe = Put(game, Creature("Foe", cost: "{1}{W}"), P1);
        var big = Put(game, Creature("Big", 5, 5), P0);
        var it = Cast(game, "Light of the Legion");
        Assert.Equal(("5/5", true), (PT(game, it), Has(game, it, "Flying")));
        Ready(game, it);
        Battle(game, [it, mine, big]);
        Assert.Equal((1, 0, 0), (Counters(game, mine), Counters(game, big), Counters(game, white)));
        Dies(game, it);
        Assert.Equal((1, 1, 0, 0), (Counters(game, white), Counters(game, mine), Counters(game, foe), Counters(game, big)));
    }

    [Fact]
    public void Chishiro_grows_what_is_modified()
    {
        var game = Start(new Do("Mine"));
        var (mine, foe) = Pair(game);
        ObjectId[] others = [.. Enumerable.Range(0, 4).Select(_ => Put(game, Bear, P0))];
        var it = Cast(game, "Chishiro, the Shattered Blade");
        Cast(game, "Holy Strength");
        var spirit = Assert.Single(Tokens(game)).Id;
        Assert.Equal(("2/2", true, true), (PT(game, spirit), Has(game, spirit, "Menace"), Now(game, spirit).Subtypes.Contains("Spirit")));
        Assert.True(Now(game, spirit).Colors.SetEquals([Color.Red]));
        Wear(game, "Bonesplitter", others[0]);
        Assert.Equal(2, Tokens(game).Count);
        Cast(game, "Sol Ring");
        Wear(game, "Bonesplitter", others[1], P1);
        Wear(game, "Holy Strength", others[2], P1);
        Count(game, others[3], "stun", 1);
        Count(game, foe, "stun", 1);
        Assert.Equal(2, Tokens(game).Count);
        Begin(game, Step.End, P1);
        Assert.Equal(0, Counters(game, mine));
        Begin(game, Step.End);
        Assert.Equal("1,1,1,0,1,0,0,0", string.Join(",", others.Prepend(mine).Append(it).Append(spirit).Append(foe).Select(x => Counters(game, x))));
    }

    [Fact]
    public void Expanding_Ooze_adapts_once_and_grows_the_modified()
    {
        var game = Start(new Do("Foe|Plain|Mine"));
        var (mine, foe) = Pair(game);
        var plain = Put(game, Creature("Plain"), P0);
        var it = Cast(game, "Expanding Ooze");
        Use(game, it, "adapt");
        Use(game, it, "adapt");
        Assert.Equal((1, "4/4"), (Counters(game, it), PT(game, it)));
        Count(game, mine, "stun", 1);
        Count(game, foe, "stun", 1);
        Ready(game, it);
        Battle(game, [it]);
        Assert.Equal((1, 0, 0, 1), (Counters(game, mine), Counters(game, plain), Counters(game, foe), Counters(game, it)));
    }

    [Fact]
    public void Haazda_Vigilante_grows_the_small()
    {
        var game = Start(new Do("Foe|Haazda Vigilante|Mine|Small"));
        var (mine, foe) = Pair(game);
        var small = Put(game, Creature("Small", 1, 1), P0);
        var it = Cast(game, "Haazda Vigilante");
        Assert.Equal((1, 0, 0, 0), (Counters(game, mine), Counters(game, small), Counters(game, foe), Counters(game, it)));
        Ready(game, it);
        Battle(game, [it]);
        Assert.Equal((1, 1, 0, 0), (Counters(game, mine), Counters(game, small), Counters(game, foe), Counters(game, it)));
    }

    [Fact]
    public void Pileated_Provisioner_grows_one_on_the_ground()
    {
        var game = Start(new Do("Foe|Storm Crow|Pileated Provisioner|Mine"));
        var (mine, foe) = Pair(game);
        var crow = Put(game, "Storm Crow");
        var it = Cast(game, "Pileated Provisioner");
        Assert.Equal((true, 1, 0, 0), (Has(game, it, "Flying"), Counters(game, mine), Counters(game, foe), Counters(game, crow)));
    }

    [Fact]
    public void Plumecreed_Mentor_sees_fliers_come_itself_too()
    {
        var game = Start(new Do("Foe|Storm Crow|Plumecreed Mentor|Mine"));
        var (mine, foe) = Pair(game);
        var it = Cast(game, "Plumecreed Mentor");
        Assert.Equal((true, 1), (Has(game, it, "Flying"), Counters(game, mine)));
        Cast(game, "Storm Crow");
        Assert.Equal(2, Counters(game, mine));
        Cast(game, Bear);
        Enter(game, "Storm Crow", P1);
        Assert.Equal((2, 0), Both(game, mine, foe));
    }

    [Fact]
    public void Kibo_gives_bananas_and_likes_them_eaten()
    {
        var game = Start(new Do(says: "R"));
        var (mine, _) = Pair(game);
        var ape = Put(game, Creature("Kong", type: "Ape"), P0);
        var foe = Put(game, Creature("Foe", type: "Ape"), P1);
        var it = Cast(game, "Kibo, Uktabi Prince");
        Ready(game, it);
        Use(game, it, "banana");
        var ours = Assert.Single(Tokens(game));
        var theirs = Assert.Single(Tokens(game, P1));
        Assert.Equal(("Banana", "Banana", 0), (ours.Card.Name, theirs.Card.Name, Now(game, ours.Id).Colors.Count));
        Assert.Contains("Artifact", Now(game, theirs.Id).Types);
        game.Emit(new PoolEmptied(P0));
        game.Take(Assert.Single(Abilities(game, ours.Id)), P0);
        Settle(game);
        Assert.Equal((0, 1), (game.P0().Pool.Of(Color.Green), game.P0().Pool.Of(Color.Red)));
        Assert.Equal((22, 0, 0, 0), (Life(game), Tokens(game).Count, Counters(game, ape), Counters(game, it)));
        game.Take(Assert.Single(Abilities(game, theirs.Id, P1)), P1);
        Settle(game);
        Assert.Equal((22, 1, 1, 0, 0), (Life(game, P1), Counters(game, ape), Counters(game, it), Counters(game, mine), Counters(game, foe)));
        var ring = Put(game, "Sol Ring", P1);
        Ready(game, it);
        Battle(game, [it]);
        Assert.Equal((Zone.Graveyard, 2, 2, 18), (In(game, ring), Counters(game, ape), Counters(game, it), Life(game, P1)));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Pawpatch_Recruit_may_bring_offspring(bool pays, int tokens)
    {
        var game = Start(new Do(yes: pays));
        var it = Cast(game, "Pawpatch Recruit");
        Assert.Equal((tokens, "2/1", true), (Tokens(game).Count, PT(game, it), Has(game, it, "Trample")));
        Assert.All(Tokens(game), x => Assert.Equal(("Pawpatch Recruit", "1/1", true), (x.Card.Name, PT(game, x.Id), Has(game, x.Id, "Trample"))));
    }

    [Fact]
    public void Pawpatch_Recruit_grows_another_than_the_one_they_target()
    {
        var game = Start(new Do("Foe|Mine|Pawpatch Recruit"), new Do("Mine"));
        var (mine, foe) = Pair(game);
        var it = Put(game, "Pawpatch Recruit");
        Cast(game, "Giant Growth", P1);
        Assert.Equal((0, 1, 0), (Counters(game, mine), Counters(game, it), Counters(game, foe)));
        Use(game, Put(game, "Prodigal Sorcerer", P1), by: P1);
        Assert.Equal((0, 2), Both(game, mine, it));
        Cast(game, "Holy Strength");
        Assert.Equal((0, 2), Both(game, mine, it));
    }

    [Fact]
    public void Pawpatch_Recruit_targeted_itself_grows_another()
    {
        var game = Start(new Do("Foe|Pawpatch Recruit|Mine"), new Do("Pawpatch Recruit"));
        var (mine, foe) = Pair(game);
        var it = Put(game, "Pawpatch Recruit");
        Cast(game, "Giant Growth", P1);
        Assert.Equal((1, 0, 0), (Counters(game, mine), Counters(game, it), Counters(game, foe)));
    }

    [Fact]
    public void Coiling_Stalker_comes_by_ninjutsu_and_grows_one_without_a_counter()
    {
        var game = Start(new Do("Foe|Grown|Mine"));
        var (mine, foe) = Pair(game);
        var attacker = Put(game, Bear, P0);
        var grown = Put(game, Creature("Grown"), P0);
        Count(game, grown, "+1/+1", 1);
        var it = Put(game, "Coiling Stalker", zone: Zone.Hand);
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers })
            Combat(game, step, [attacker]);
        Mana(game);
        game.Take(Assert.Single(Abilities(game, it)), P0);
        Settle(game);
        Assert.Equal(("Battlefield,Hand", true, true), (Zones(game, it, attacker), game.State.Object(it).Tapped, game.State.Object(it).Attacking));
        Combat(game, Step.CombatDamage, [attacker]);
        Assert.Equal((18, 1, 1, 0), (Life(game, P1), Counters(game, mine), Counters(game, grown), Counters(game, foe)));
        Begin(game, Step.Main2);
        Assert.Equal(Zone.Battlefield, In(game, Cast(game, "Coiling Stalker")));
    }

    [Fact]
    public void Patron_of_the_Valiant_adds_to_the_grown()
    {
        var game = Start();
        var (mine, foe) = Pair(game);
        var plain = Put(game, Bear, P0);
        Count(game, mine, "+1/+1", 2);
        Count(game, foe, "+1/+1", 1);
        var it = Cast(game, "Patron of the Valiant");
        Assert.Equal((3, 0, 1, 0, true), (Counters(game, mine), Counters(game, plain), Counters(game, foe), Counters(game, it), Has(game, it, "Flying")));
    }

    [Fact]
    public void Iron_Man_Armored_Avenger_grows_by_cards_and_lifts_the_modified()
    {
        var game = Start(new Do("Foe"));
        var (mine, foe) = Pair(game);
        var plain = Put(game, Bear, P0);
        var other = Put(game, Creature("Wall", 0, 9), P1);
        var it = Cast(game, "Iron Man, Armored Avenger");
        Draws(game, 1);
        Assert.Equal(1, Counters(game, foe));
        Draws(game, 2);
        Draws(game, 1, P1);
        Assert.Equal((3, 0), Both(game, foe, it));
        Count(game, mine, "+1/+1", 1);
        Ready(game, it);
        Assert.True(Has(game, it, "Flying"));
        Combat(game, Step.DeclareAttackers, [it, mine, plain]);
        Assert.Equal((true, false), (Has(game, mine, "Flying"), Has(game, plain, "Flying")));
        Combat(game, Step.DeclareBlockers, [], (foe, mine), (other, plain));
        Combat(game, Step.CombatDamage, []);
        Assert.Equal(15, Life(game, P1));
        Next(game, P1);
        Assert.False(Has(game, mine, "Flying"));
    }

    [Theory]
    [InlineData(true, Zone.Battlefield, 1)]
    [InlineData(false, Zone.Graveyard, 2)]
    public void Hunting_Moa_echoes(bool pays, Zone zone, int counters)
    {
        var game = Start(new Do("Foe", yes: pays));
        var (_, foe) = Pair(game);
        for (var i = 0; i < 3; i++)
            Put(game, "Forest");
        var it = Cast(game, "Hunting Moa");
        Assert.Equal(1, Counters(game, foe));
        Next(game, P1, Step.Upkeep);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Next(game, P0, Step.Upkeep);
        Assert.Equal((zone, counters), (In(game, it), Counters(game, foe)));
    }

    [Fact]
    public void Koth_of_the_Homestead_gains_life_and_grows_by_Plains()
    {
        var game = Start(new Do("Foe"));
        var (_, foe) = Pair(game);
        Cast(game, "Koth of the Homestead");
        Play(game, "Plains");
        Assert.Equal((21, 1), (Life(game), Counters(game, foe)));
        Enter(game, "Forest");
        Enter(game, "Plains", P1);
        Assert.Equal((22, 1), (Life(game), Counters(game, foe)));
    }

    [Fact]
    public void Rocksteady_fetches_Bebop_and_grows_by_cards_not_tokens()
    {
        var game = Start(new Do("P0|Foe"));
        var (_, foe) = Pair(game);
        var bebop = Top(game, "Bebop, Skull & Crossbones");
        var it = Cast(game, "Rocksteady, Mutant Marauder");
        Assert.Equal((Zone.Hand, true, 0), (In(game, bebop), Has(game, it, "Trample"), Counters(game, foe)));
        Cast(game, Bear);
        Assert.Equal(1, Counters(game, foe));
        Cast(game, "Raise the Alarm");
        Put(game, Bear, P1);
        Settle(game);
        Assert.Equal(1, Counters(game, foe));
    }

    [Fact]
    public void Ivy_Lane_Denizen_sees_other_green_creatures_come()
    {
        var game = Start(new Do("Foe"));
        var (_, foe) = Pair(game);
        Cast(game, "Ivy Lane Denizen");
        Assert.Equal(0, Counters(game, foe));
        Cast(game, Bear);
        Assert.Equal(1, Counters(game, foe));
        Cast(game, Creature("Goblin", cost: "{1}{R}"));
        Put(game, Bear, P1);
        Settle(game);
        Assert.Equal(1, Counters(game, foe));
    }

    [Fact]
    public void Roxxon_Brutes_sees_the_second_card_and_cycles_for_a_land()
    {
        var game = Start(new Do("Foe"));
        var (_, foe) = Pair(game);
        Assert.True(Has(game, Cast(game, "Roxxon Brutes"), "Menace"));
        Draws(game, 1);
        Assert.Equal(0, Counters(game, foe));
        Draws(game, 2);
        Assert.Equal(1, Counters(game, foe));
        var second = Put(game, "Roxxon Brutes", zone: Zone.Hand);
        var library = Library(game);
        Use(game, second);
        Assert.Equal((Zone.Graveyard, 4, library - 1, 1), (In(game, second), Hand(game), Library(game), Counters(game, foe)));
    }

    [Fact]
    public void Arwen_Undomiel_grows_a_creature_by_scrying()
    {
        var game = Start(new Do("Foe"));
        var (_, foe) = Pair(game);
        var it = Cast(game, "Arwen Undómiel");
        Use(game, it, "scry");
        Assert.Equal(1, Counters(game, foe));
        Assert.Equal(2, game.Log.OfType<Scryed>().Sum(x => x.Top.Count + x.Bottom.Count));
        Cast(game, "Opt");
        Assert.Equal(2, Counters(game, foe));
        Cast(game, "Opt", P1);
        Assert.Equal(2, Counters(game, foe));
    }

    [Fact]
    public void Generous_Visitor_sees_my_enchantment_spells()
    {
        var game = Start(new Do("Foe"));
        var (_, foe) = Pair(game);
        Cast(game, "Generous Visitor");
        Cast(game, "Holy Strength");
        Assert.Equal(1, Counters(game, foe));
        Cast(game, "Sol Ring");
        Enter(game, "Glorious Anthem");
        Next(game, P1);
        Cast(game, "Glorious Anthem", P1);
        Assert.Equal(1, Counters(game, foe));
    }

    [Fact]
    public void Briarknit_Kami_sees_Spirit_and_Arcane_spells()
    {
        var game = Start(new Do("P1|Foe"));
        var (_, foe) = Pair(game);
        Cast(game, "Briarknit Kami");
        Assert.Equal(0, Counters(game, foe));
        Cast(game, Creature("Ghost", type: "Spirit"));
        Assert.Equal(1, Counters(game, foe));
        Cast(game, "Lava Spike");
        Assert.Equal((2, 17), (Counters(game, foe), Life(game, P1)));
        Cast(game, Bear);
        Cast(game, "Opt");
        Assert.Equal(2, Counters(game, foe));
    }

    [Fact]
    public void Ghost_Lantern_goes_on_an_adventure_and_then_lights_the_equipped()
    {
        var game = Start(new Do("Test Bear|Mine"));
        var (mine, foe) = Pair(game);
        var bear = Put(game, Bear, P0, Zone.Graveyard);
        var it = CastAs(game, "Ghost Lantern // Bind Spirit", other: true);
        Assert.Equal("Hand,Exile", Zones(game, bear, it));
        Assert.True(CanCast(game, it));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == it), P0);
        Settle(game);
        Assert.Equal(1, On(game, "Ghost Lantern // Bind Spirit"));
        Dies(game, Put(game, Bear, P0));
        Assert.Equal(0, Counters(game, mine));
        Use(game, it, "equip");
        Dies(game, Put(game, Bear, P0));
        Assert.Equal((1, 0), Both(game, mine, foe));
        Dies(game, Put(game, Bear, P1));
        Assert.Equal(1, Counters(game, mine));
    }

    [Fact]
    public void Sadistic_Glee_sees_every_creature_die()
    {
        var game = Start(new Do("Mine"));
        var (mine, foe) = Pair(game);
        Cast(game, "Sadistic Glee");
        Dies(game, foe);
        Assert.Equal(1, Counters(game, mine));
        Dies(game, Put(game, Bear, P0));
        Dies(game, Put(game, "Sol Ring"));
        Assert.Equal(2, Counters(game, mine));
    }

    [Fact]
    public void Tarrians_Soulcleaver_sees_artifacts_and_creatures_of_anyone_go()
    {
        var game = Start(new Do("Mine"));
        var (mine, foe) = Pair(game);
        var it = Cast(game, "Tarrian's Soulcleaver");
        Use(game, it, "equip");
        Assert.Equal((mine, true), (game.State.Object(it).AttachedTo, Has(game, mine, "Vigilance")));
        Dies(game, foe);
        Assert.Equal(1, Counters(game, mine));
        Dies(game, Put(game, "Sol Ring", P1));
        Assert.Equal(2, Counters(game, mine));
        Dies(game, Put(game, "Forest"));
        Dies(game, Put(game, "Glorious Anthem"));
        Discards(game, "Ornithopter");
        Assert.Equal(2, Counters(game, mine));
        Dies(game, it);
        Assert.Equal((2, false), (Counters(game, mine), Has(game, mine, "Vigilance")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Primal_Cocoon_feeds_until_a_fight(bool blocks)
    {
        var game = Start(new Do("Mine"));
        var (mine, foe) = Pair(game);
        var it = Cast(game, "Primal Cocoon");
        Next(game, P1, Step.Upkeep);
        Assert.Equal(0, Counters(game, mine));
        Next(game, P0, Step.Upkeep);
        Assert.Equal((1, Zone.Battlefield), (Counters(game, mine), In(game, it)));
        if (blocks)
        {
            Next(game, P1);
            Battle(game, [foe], (mine, foe));
        }
        else
            Battle(game, [mine]);
        Assert.Equal((1, Zone.Graveyard, Zone.Battlefield), (Counters(game, mine), In(game, it), In(game, mine)));
    }

    [Fact]
    public void Predatory_Hunger_sees_their_creature_spells()
    {
        var game = Start(new Do("Mine"));
        var (mine, _) = Pair(game);
        Cast(game, "Predatory Hunger");
        Cast(game, Bear);
        Next(game, P1);
        Cast(game, "Sol Ring", P1);
        Assert.Equal(0, Counters(game, mine));
        Cast(game, Bear, P1);
        Assert.Equal(1, Counters(game, mine));
    }

    [Fact]
    public void Fangren_Firstborn_grows_every_attacker()
    {
        var game = Start();
        var (mine, foe) = Pair(game);
        var home = Put(game, Bear, P0);
        var it = Cast(game, "Fangren Firstborn");
        Ready(game, it);
        Battle(game, [it, mine]);
        Assert.Equal((1, 1, 0, 0, 12), (Counters(game, it), Counters(game, mine), Counters(game, home), Counters(game, foe), Life(game, P1)));
    }

    [Fact]
    public void Oran_Rief_Ooze_grows_the_grown_attackers()
    {
        var game = Start(new Do("Foe|Mine"));
        var (mine, foe) = Pair(game);
        var plain = Put(game, Bear, P0);
        var home = Put(game, Bear, P0);
        Count(game, home, "+1/+1", 1);
        var it = Cast(game, "Oran-Rief Ooze");
        Assert.Equal((1, 0), Both(game, mine, foe));
        Ready(game, it);
        Battle(game, [it, mine, plain]);
        Assert.Equal((2, 0, 0, 1), (Counters(game, mine), Counters(game, it), Counters(game, plain), Counters(game, home)));
    }

    [Theory]
    [InlineData("Foe", 0, 1)]
    [InlineData("Mine", 1, 0)]
    public void Erithizon_lets_the_defender_choose(string theirs, int onMine, int onFoe)
    {
        var game = Start(new Do("Erithizon"), new Do(theirs));
        var (mine, foe) = Pair(game);
        var it = Cast(game, "Erithizon");
        Ready(game, it);
        Battle(game, [it]);
        Assert.Equal((onMine, onFoe, 0), (Counters(game, mine), Counters(game, foe), Counters(game, it)));
    }

    [Fact]
    public void Mabel_grows_who_came_this_turn()
    {
        var game = Start(new Do("Mine|Foe|Test Bear|Mabel, Valley Hero"));
        var (mine, foe) = Pair(game);
        Next(game, P1);
        Next(game, P0);
        var it = Cast(game, "Mabel, Valley Hero");
        Assert.Equal((0, 0, 1), (Counters(game, mine), Counters(game, foe), Counters(game, it)));
        var bear = Cast(game, Bear);
        Assert.Equal((0, 1, 1), (Counters(game, mine), Counters(game, bear), Counters(game, it)));
        Put(game, Creature("Late"), P1);
        Settle(game);
        Assert.Equal((1, 1), Both(game, bear, it));
    }

    [Fact]
    public void Black_Panther_rewards_the_lone_attacker()
    {
        var game = Start();
        var (mine, foe) = Pair(game);
        var it = Cast(game, "Black Panther, Claws of Bast");
        Ready(game, it);
        Battle(game, [it, mine]);
        Assert.Equal((0, 0, 23), (Counters(game, it), Counters(game, mine), Life(game)));
        Next(game, P1);
        Battle(game, [foe]);
        Next(game, P0);
        Ready(game, mine);
        Battle(game, [mine]);
        Assert.Equal((0, 1, 0), (Counters(game, it), Counters(game, mine), Counters(game, foe)));
        Next(game, P0);
        Ready(game, it);
        Battle(game, [it]);
        Assert.Equal((1, 1, 25), (Counters(game, it), Counters(game, mine), Life(game)));
    }

    [Fact]
    public void Gleam_of_Battle_grows_each_attacker_of_mine()
    {
        var game = Start();
        var (mine, foe) = Pair(game);
        var other = Put(game, Bear, P0);
        var home = Put(game, Bear, P0);
        Cast(game, "Gleam of Battle");
        Battle(game, [mine, other]);
        Next(game, P1);
        Battle(game, [foe]);
        Assert.Equal((1, 1, 0, 0, 14), (Counters(game, mine), Counters(game, other), Counters(game, home), Counters(game, foe), Life(game, P1)));
    }

    [Fact]
    public void White_Widow_rewards_deathtouch_that_reaches_a_player()
    {
        var game = Start();
        var (mine, foe) = Pair(game);
        var rats = Put(game, "Typhoid Rats");
        var blocked = Put(game, Creature("Snake", 1, 5), P0);
        Count(game, blocked, "deathtouch", 1);
        var it = Cast(game, "White Widow, Yelena Belova");
        Ready(game, it);
        Battle(game, [it, rats, mine, blocked], (foe, blocked));
        Assert.Equal((1, 1, 0, 0), (Counters(game, it), Counters(game, rats), Counters(game, mine), Counters(game, blocked)));
        Assert.Equal((Zone.Graveyard, 16), (In(game, foe), Life(game, P1)));
        Hit(game, rats, P1, 1, combat: false);
        Assert.Equal(1, Counters(game, rats));
    }

    [Fact]
    public void Good_Fortune_Unicorn_greets_others_of_mine()
    {
        var game = Start();
        var it = Cast(game, "Good-Fortune Unicorn");
        var mine = Cast(game, Bear);
        var foe = Put(game, Bear, P1);
        Cast(game, "Raise the Alarm");
        Assert.Equal((0, 1, 0), (Counters(game, it), Counters(game, mine), Counters(game, foe)));
        Assert.Equal("1,1", string.Join(",", Tokens(game).Select(x => Counters(game, x.Id))));
    }

    [Fact]
    public void Securitron_Squadron_comes_in_threes_and_each_salutes_the_tokens()
    {
        var game = Start();
        var it = Put(game, "Securitron Squadron", zone: Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Red, 3));
        CastFrom(game, it, each: 1);
        Assert.Equal((0, true), (Counters(game, it), Has(game, it, "Vigilance")));
        Assert.Equal("5/5,5/5", string.Join(",", Tokens(game).Select(x => PT(game, x.Id))));
        Put(game, Bear, P0);
        Cast(game, "Raise the Alarm", P1);
        Assert.Equal((0, 0), (game.State.Battlefield.Where(x => !x.IsToken && x.Controller == P0).Sum(x => Counters(game, x.Id)), Tokens(game, P1).Sum(x => Counters(game, x.Id))));
    }

    [Theory]
    [InlineData(2, false, 2)]
    [InlineData(3, false, 0)]
    [InlineData(2, true, 0)]
    public void Serra_Redeemer_raises_the_weak(int power, bool anthem, int counters)
    {
        var game = Start();
        var it = Cast(game, "Serra Redeemer");
        Assert.Equal((0, true), (Counters(game, it), Has(game, it, "Flying")));
        if (anthem)
            Enter(game, "Glorious Anthem");
        Assert.Equal(counters, Counters(game, Cast(game, Creature("Mine", power, 1))));
        var foe = Put(game, Creature("Foe", 1, 1), P1);
        Settle(game);
        Assert.Equal(0, Counters(game, foe));
    }

    [Fact]
    public void Rite_of_Passage_grows_the_hurt_who_live()
    {
        var game = Start();
        var (mine, foe) = Pair(game);
        var other = Put(game, Creature("Foe"), P1);
        var big = Put(game, Creature("Big", 1, 9), P0);
        Cast(game, "Rite of Passage");
        Hit(game, foe, mine, 1);
        Hit(game, mine, foe, 1);
        Assert.Equal((1, 0), Both(game, mine, foe));
        Battle(game, [big], (foe, big), (other, big));
        Assert.Equal((1, 4), (Counters(game, big), game.State.Object(big).Damage));
        Hit(game, foe, mine, 2);
        Assert.Equal(Zone.Graveyard, In(game, mine));
    }

    [Fact]
    public void Norns_Inquisitor_welcomes_the_newly_Phyrexian()
    {
        var game = Start();
        var it = Cast(game, "Norn's Inquisitor");
        var egg = Assert.Single(Tokens(game)).Id;
        Assert.Equal((2, false), (Counters(game, egg), Now(game, egg).Types.Contains("Creature")));
        Use(game, egg, "transform");
        Assert.Equal(("3/3", true, 0), (PT(game, egg), Now(game, egg).Subtypes.Contains("Phyrexian"), Counters(game, it)));
        var delver = Put(game, "Delver of Secrets // Insectile Aberration");
        game.Emit(new Transformed(delver));
        Settle(game);
        Assert.Equal((true, 0), (game.State.Object(delver).Transformed, Counters(game, delver)));
    }

    [Fact]
    public void Shadowed_Caravel_grows_by_exploring_and_is_crewed()
    {
        var game = Start();
        var it = Cast(game, "Shadowed Caravel");
        Cast(game, "Merfolk Branchwalker");
        Assert.Equal((1, false), (Counters(game, it), Now(game, it).Types.Contains("Creature")));
        Enter(game, "Merfolk Branchwalker", P1);
        Assert.Equal(1, Counters(game, it));
        Use(game, it, "crew");
        Assert.Equal((true, "3/3"), (Now(game, it).Types.Contains("Creature"), PT(game, it)));
        Next(game, P1);
        Assert.DoesNotContain("Creature", Now(game, it).Types);
    }

    [Fact]
    public void Inspired_Tethermage_empowers_Jace_and_grows()
    {
        var game = Start();
        var it = Cast(game, "Inspired Tethermage");
        Use(game, it, "empower");
        var jace = Assert.Single(Tokens(game)).Id;
        Assert.Equal((2, 1, true, true), (Counters(game, jace, "loyalty"), Counters(game, it), Now(game, jace).Types.Contains("Planeswalker"), Now(game, jace).Subtypes.Contains("Jace")));
        Assert.True(Now(game, jace).Colors.SetEquals([Color.Blue]));
        Use(game, it, "empower");
        Assert.Equal((1, 4, 2), (Tokens(game).Count, Counters(game, jace, "loyalty"), Counters(game, it)));
        Use(game, jace, "draw");
        Assert.Equal((1, 1, 2), (Hand(game), Counters(game, jace, "loyalty"), Counters(game, it)));
        var beleren = Cast(game, "Jace Beleren");
        Assert.Equal(3, Counters(game, it));
        Use(game, beleren, "each player draws");
        Assert.Equal((5, 4), (Counters(game, beleren, "loyalty"), Counters(game, it)));
        Next(game, P1);
        Cast(game, "Jace Beleren", P1);
        Assert.Equal(4, Counters(game, it));
        Next(game, P0);
        Use(game, jace, "surveil");
        Assert.Contains(game.Log.OfType<Scryed>(), x => x.Surveil && x.Player == P0);
        Assert.Equal(4, Counters(game, it));
    }

    [Fact]
    public void Knight_of_Wundagore_grows_once_a_turn_with_another()
    {
        var game = Start(new Do("Mine"), new Do("Mine"));
        var (mine, _) = Pair(game);
        var it = Cast(game, "Knight of Wundagore");
        Assert.True(Has(game, it, "Trample"));
        Cast(game, "Battlegrowth", P1);
        Assert.Equal((1, 0), Both(game, mine, it));
        Cast(game, "Battlegrowth");
        Assert.Equal((2, 1), Both(game, mine, it));
        Cast(game, "Battlegrowth");
        Assert.Equal((3, 1), Both(game, mine, it));
        Next(game, P1);
        Cast(game, "Battlegrowth");
        Assert.Equal((4, 2), Both(game, mine, it));
    }

    [Fact]
    public void Knight_of_Wundagore_is_not_another_creature()
    {
        var game = Start(new Do("Knight of Wundagore"));
        var it = Put(game, "Knight of Wundagore");
        Cast(game, "Battlegrowth");
        Assert.Equal(1, Counters(game, it));
    }

    [Fact]
    public void Ashad_gives_the_first_artifact_spell_casualty()
    {
        var game = Start(new Do("Small|Mine|Test Bear"));
        var (mine, _) = Pair(game);
        var small = Put(game, Creature("Small", 1, 1), P0);
        var it = Cast(game, "Ashad, the Lone Cyberman");
        var bear = Cast(game, Bear);
        Assert.Equal(Zone.Battlefield, In(game, mine));
        Cast(game, "Sol Ring");
        Assert.Equal(("Graveyard,Battlefield,Battlefield", 2, 1, 1), (Zones(game, mine, small, bear), On(game, "Sol Ring"), Tokens(game).Count, Counters(game, it)));
        Cast(game, "Sol Ring");
        Assert.Equal((Zone.Battlefield, 3, 1), (In(game, bear), On(game, "Sol Ring"), Counters(game, it)));
        Next(game, P1);
        Next(game, P0);
        Cast(game, "Sol Ring");
        Assert.Equal((Zone.Graveyard, 5, 2), (In(game, bear), On(game, "Sol Ring"), Counters(game, it)));
    }

    [Fact]
    public void Ashad_needs_not_be_given_a_creature()
    {
        var game = Start(new Do(yes: false, few: true));
        var (mine, _) = Pair(game);
        var it = Put(game, "Ashad, the Lone Cyberman");
        Cast(game, "Sol Ring");
        Assert.Equal((Zone.Battlefield, 1, 0), (In(game, mine), On(game, "Sol Ring"), Counters(game, it)));
    }

    [Fact]
    public void Merchant_of_Venom_profits_from_every_sacrifice()
    {
        var game = Start(new Do("Mine"), new Do("Foe"));
        var (mine, foe) = Pair(game);
        var it = Cast(game, "Merchant of Venom");
        Assert.Equal(("Graveyard,Graveyard", 2, true), (Zones(game, mine, foe), Counters(game, it), Has(game, it, "Menace")));
        Use(game, Put(game, "Tormod's Crypt", P1), by: P1);
        Assert.Equal(3, Counters(game, it));
        Dies(game, Put(game, Bear, P1));
        Assert.Equal(3, Counters(game, it));
    }

    [Fact]
    public void Wandertale_Mentor_grows_with_the_fourth_mana_spent_on_spells()
    {
        var game = Start(new Do("Wandertale Mentor"));
        var it = Cast(game, "Wandertale Mentor");
        Assert.Equal("G,R", Taps(game, it));
        Use(game, Put(game, "Bonesplitter"), "equip");
        Use(game, Put(game, "Bonesplitter"), "equip");
        Cast(game, Thing("Trinket", "{1}", "Artifact"));
        Assert.Equal(0, Counters(game, it));
        Cast(game, Thing("Rock", "{2}", "Artifact"));
        Assert.Equal(1, Counters(game, it));
        Cast(game, Thing("Boulder", "{4}", "Artifact"));
        Assert.Equal(1, Counters(game, it));
        Next(game, P1);
        Cast(game, "Giant Growth");
        Assert.Equal(1, Counters(game, it));
        Next(game, P0);
        Cast(game, Thing("Boulder", "{4}", "Artifact"));
        Assert.Equal(2, Counters(game, it));
    }

    [Fact]
    public void Mossdog_grows_when_they_target_it()
    {
        var game = Start(new Do("Mossdog"), new Do("Mossdog"));
        var it = Cast(game, "Mossdog");
        Cast(game, "Giant Growth");
        Assert.Equal(0, Counters(game, it));
        Cast(game, "Giant Growth", P1);
        Use(game, Put(game, "Prodigal Sorcerer", P1), by: P1);
        Assert.Equal(2, Counters(game, it));
    }

    [Fact]
    public void Angelic_Cub_grows_with_the_first_targeting_of_each_turn()
    {
        var game = Start(new Do("Angelic Cub"), new Do("Angelic Cub"));
        var it = Cast(game, "Angelic Cub");
        Cast(game, "Giant Growth", P1);
        Assert.Equal(1, Counters(game, it));
        Cast(game, "Giant Growth");
        Assert.Equal(1, Counters(game, it));
        Next(game, P1);
        Cast(game, "Giant Growth");
        Assert.Equal((2, false), (Counters(game, it), Has(game, it, "Flying")));
        Next(game, P0);
        Use(game, Put(game, "Prodigal Sorcerer", P1), by: P1);
        Assert.Equal((3, true), (Counters(game, it), Has(game, it, "Flying")));
    }

    [Fact]
    public void Wildwood_Scourge_grows_with_others_that_are_no_hydras()
    {
        var game = Start(new Do("Mine", number: 3));
        var (mine, foe) = Pair(game);
        var hydra = Put(game, Creature("Hydra", type: "Hydra"), P0);
        var it = Cast(game, "Wildwood Scourge");
        Assert.Equal("3/3", PT(game, it));
        Cast(game, "Battlegrowth");
        Assert.Equal(4, Counters(game, it));
        Count(game, mine, "+1/+1", 3);
        Assert.Equal(5, Counters(game, it));
        Count(game, hydra, "+1/+1", 1);
        Count(game, foe, "+1/+1", 1);
        Count(game, mine, "stun", 1);
        Assert.Equal(5, Counters(game, it));
        Cast(game, "Explorer's Cache");
        Assert.Equal(5, Counters(game, it));
        Cast(game, "Servant of the Scale");
        Assert.Equal(6, Counters(game, it));
    }

    [Theory]
    [InlineData(4, 20, Zone.Graveyard, 12)]
    [InlineData(3, 18, Zone.Battlefield, 20)]
    public void Slumbering_Dragon_wakes_with_five_counters(int counters, int life, Zone foes, int theirs)
    {
        var game = Start();
        var (_, foe) = Pair(game);
        var it = Cast(game, "Slumbering Dragon");
        Count(game, it, "+1/+1", counters);
        Ready(game, it);
        Battle(game, [it]);
        Assert.Equal((20, true), (Life(game, P1), Has(game, it, "Flying")));
        Next(game, P1);
        Battle(game, [foe], (it, foe));
        Assert.Equal((counters + 1, life, foes), (Counters(game, it), Life(game), In(game, foe)));
        Next(game, P0);
        Ready(game, it);
        Battle(game, [it]);
        Assert.Equal((counters + 1, theirs), (Counters(game, it), Life(game, P1)));
    }

    [Fact]
    public void Slumbering_Dragon_counts_each_attacker()
    {
        var game = Start();
        var (_, foe) = Pair(game);
        var other = Put(game, Bear, P1);
        var it = Put(game, "Slumbering Dragon");
        Next(game, P1);
        Battle(game, [foe, other]);
        Assert.Equal(2, Counters(game, it));
    }

    [Fact]
    public void Gideons_Avenger_sees_their_creatures_tap()
    {
        var game = Start(new Do("Foe"));
        var (mine, foe) = Pair(game);
        var it = Cast(game, "Gideon's Avenger");
        Use(game, Put(game, "Icy Manipulator"));
        Assert.Equal(1, Counters(game, it));
        Battle(game, [mine]);
        game.Tap(Put(game, "Plains", P1));
        Settle(game);
        game.MoveToZone(Put(game, Bear, P1, Zone.Hand), Zone.Battlefield, P1, tapped: true);
        Settle(game);
        Assert.Equal(1, Counters(game, it));
        Next(game, P1);
        Ready(game, foe);
        Battle(game, [foe]);
        Assert.Equal((2, 18), (Counters(game, it), Life(game)));
    }

    [Fact]
    public void Mirri_the_Cursed_grows_before_they_strike_back()
    {
        var game = Start();
        var foe = Put(game, Creature("Foe", 2, 5), P1);
        Wear(game, "Flight", foe, P1);
        var it = Cast(game, "Mirri the Cursed");
        Assert.Equal((true, true), (Has(game, it, "Haste"), Has(game, it, "FirstStrike")));
        Battle(game, [it], (foe, it));
        Assert.Equal(("Battlefield,Battlefield", "4/3", 3, 20), (Zones(game, it, foe), PT(game, it), game.State.Object(foe).Damage, Life(game, P1)));
        Next(game, P1);
        Next(game, P0);
        Ready(game, it);
        Battle(game, [it]);
        Assert.Equal((1, 16), (Counters(game, it), Life(game, P1)));
    }

    [Fact]
    public void Dreadhorde_Butcher_grows_by_reaching_a_player_or_planeswalker()
    {
        var game = Start(new Do("P1"));
        var it = Cast(game, "Dreadhorde Butcher");
        Battle(game, [it]);
        Assert.Equal((1, 19), (Counters(game, it), Life(game, P1)));
        var jace = Enter(game, "Jace Beleren", P1);
        game.DealDamage(it, TargetRef.Of(jace), 1, combat: true);
        Settle(game);
        Assert.Equal((2, 2), (Counters(game, it), Counters(game, jace, "loyalty")));
        Hit(game, it, P1, 1, combat: false);
        Assert.Equal((2, 18), (Counters(game, it), Life(game, P1)));
        Dies(game, it);
        Assert.Equal(15, Life(game, P1));
    }

    [Fact]
    public void Spiritmonger_grows_regenerates_and_changes_color()
    {
        var game = Start(new Do(says: "Blue"));
        var foe = Put(game, Creature("Foe", 2, 9), P1);
        var it = Cast(game, "Spiritmonger");
        Hit(game, it, foe, 1);
        Assert.Equal((1, "7/7"), (Counters(game, it), PT(game, it)));
        Hit(game, it, P1, 1);
        Hit(game, foe, it, 1);
        Assert.Equal(1, Counters(game, it));
        Use(game, it, "color");
        Assert.True(Now(game, it).Colors.SetEquals([Color.Blue]));
        Use(game, it, "regenerate");
        game.Destroy(it);
        Settle(game);
        Assert.Equal((Zone.Battlefield, true), (In(game, it), game.State.Object(it).Tapped));
        Next(game, P1);
        Assert.True(Now(game, it).Colors.SetEquals([Color.Black, Color.Green]));
        game.Destroy(it);
        Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void The_Thing_grows_once_for_all_heroes_that_hit()
    {
        var game = Start();
        var hero = Put(game, Creature("Hero", type: "Hero"), P0);
        var (mine, foe) = Pair(game);
        var it = Cast(game, "The Thing, Ben Grimm");
        Assert.True(Has(game, it, "Trample"));
        Ready(game, it);
        Battle(game, [it, hero]);
        Assert.Equal((2, 11), (Counters(game, it), Life(game, P1)));
        Hit(game, hero, P1, 1, combat: false);
        Assert.Equal(4, Counters(game, it));
        Hit(game, mine, P1, 1);
        Hit(game, hero, foe, 1);
        Hit(game, Put(game, Creature("Hero", type: "Hero"), P1), P0, 1);
        Assert.Equal(4, Counters(game, it));
    }

    [Fact]
    public void Vengeful_Townsfolk_counts_deaths_at_once_as_one()
    {
        var game = Start();
        Pair(game);
        Put(game, Bear, P0);
        var it = Cast(game, "Vengeful Townsfolk");
        Cast(game, "Pyroclasm");
        Assert.Equal((1, 0), (Counters(game, it), On(game, "Mine") + On(game, "Test Bear") + On(game, "Foe", P1)));
        Dies(game, Put(game, Bear, P1));
        Assert.Equal(1, Counters(game, it));
        Dies(game, Put(game, Bear, P0));
        Assert.Equal(2, Counters(game, it));
    }

    [Fact]
    public void Sengir_Connoisseur_tastes_once_a_turn()
    {
        var game = Start();
        var (_, foe) = Pair(game);
        var it = Cast(game, "Sengir Connoisseur");
        Dies(game, foe);
        Assert.Equal((1, true), (Counters(game, it), Has(game, it, "Flying")));
        Dies(game, Put(game, Bear, P0));
        Assert.Equal(1, Counters(game, it));
        Next(game, P1);
        Dies(game, Put(game, Bear, P0));
        Assert.Equal(2, Counters(game, it));
    }

    [Fact]
    public void Ondu_Knotmaster_throws_a_line_and_mourns_the_modified()
    {
        var game = Start(new Do("Mine|Other"));
        var (mine, foe) = Pair(game);
        var other = Put(game, Creature("Other"), P0);
        var it = CastAs(game, "Ondu Knotmaster // Throw a Line", other: true);
        Assert.Equal((1, 1, Zone.Exile), (Counters(game, mine), Counters(game, other), In(game, it)));
        Assert.True(CanCast(game, it));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == it), P0);
        Settle(game);
        Assert.Equal((Zone.Battlefield, true), (In(game, it), Has(game, it, "Lifelink")));
        Dies(game, mine);
        Assert.Equal(2, Counters(game, it));
        Dies(game, Put(game, Bear, P0));
        Count(game, foe, "+1/+1", 1);
        Dies(game, foe);
        Assert.Equal(2, Counters(game, it));
    }

    [Fact]
    public void Throw_a_Line_may_give_both_to_one()
    {
        var game = Start(new Do("Mine"));
        var (mine, _) = Pair(game);
        CastAs(game, "Ondu Knotmaster // Throw a Line", other: true);
        Assert.Equal(2, Counters(game, mine));
    }

    [Fact]
    public void Explorers_Cache_takes_and_gives_counters()
    {
        var game = Start(new Do("Foe"));
        var (mine, foe) = Pair(game);
        var it = Cast(game, "Explorer's Cache");
        Assert.Equal(2, Counters(game, it));
        Dies(game, Put(game, Bear, P0));
        Assert.Equal(2, Counters(game, it));
        Count(game, mine, "+1/+1", 1);
        Dies(game, mine);
        Assert.Equal(3, Counters(game, it));
        Use(game, it, "move");
        Assert.Equal((2, 1, true), (Counters(game, it), Counters(game, foe), game.State.Object(it).Tapped));
        Dies(game, foe);
        Assert.Equal(2, Counters(game, it));
        Put(game, Creature("Foe"), P1);
        Ready(game, it);
        Next(game, P1);
        Assert.Empty(Abilities(game, it));
    }

    [Fact]
    public void Lumberknot_grows_with_every_death()
    {
        var game = Start(null, new Do("Lumberknot|Foe"));
        var (mine, foe) = Pair(game);
        var it = Cast(game, "Lumberknot");
        Cast(game, "Unsummon", P1);
        Assert.Equal(("Battlefield,Hand", true), (Zones(game, it, foe), Has(game, it, "Hexproof")));
        Dies(game, Put(game, Bear, P1));
        Dies(game, mine);
        Dies(game, Put(game, "Sol Ring"));
        Assert.Equal(2, Counters(game, it));
    }

    [Fact]
    public void Village_Cannibals_eat_humans()
    {
        var game = Start();
        var it = Cast(game, "Village Cannibals");
        Dies(game, Put(game, Creature("Man", type: "Human"), P0));
        Dies(game, Put(game, Creature("Man", type: "Human"), P1));
        Dies(game, Put(game, Bear, P1));
        Assert.Equal(2, Counters(game, it));
    }

    [Fact]
    public void Grismold_sows_and_reaps_plants()
    {
        var game = Start();
        var it = Cast(game, "Grismold, the Dreadsower");
        Begin(game, Step.End);
        var (mine, theirs) = (Assert.Single(Tokens(game)).Id, Assert.Single(Tokens(game, P1)).Id);
        Assert.Equal(("1/1", "1/1", true, true), (PT(game, mine), PT(game, theirs), Now(game, theirs).Subtypes.Contains("Plant"), Has(game, it, "Trample")));
        Assert.True(Now(game, mine).Colors.SetEquals([Color.Green]));
        Dies(game, theirs);
        Assert.Equal(1, Counters(game, it));
        Dies(game, mine);
        Dies(game, Put(game, Bear, P0));
        Assert.Equal(2, Counters(game, it));
        Next(game, P1, Step.End);
        Assert.Empty(Tokens(game));
    }

    [Fact]
    public void Trophy_Hunter_collects_the_fliers_it_shot()
    {
        var game = Start(new Do("Foe|Bird"));
        var (_, foe) = Pair(game);
        ObjectId Bird()
        {
            var id = Put(game, Creature("Bird", 2, 3), P1);
            Wear(game, "Flight", id, P1);
            return id;
        }
        var bird = Bird();
        var it = Cast(game, "Trophy Hunter");
        Use(game, it, "1 damage");
        Assert.Equal((1, 0), (game.State.Object(bird).Damage, game.State.Object(foe).Damage));
        Hit(game, it, foe, 1);
        Dies(game, foe);
        Dies(game, Bird());
        Assert.Equal(0, Counters(game, it));
        Dies(game, bird);
        Assert.Equal(1, Counters(game, it));
        var later = Bird();
        Hit(game, it, later, 1);
        Next(game, P1);
        Dies(game, later);
        Assert.Equal(1, Counters(game, it));
    }

    [Theory]
    [InlineData("Soulcatcher", "Flying", "Storm Crow")]
    [InlineData("Dauthi Ghoul", "Shadow", "Dauthi Slayer")]
    public void Soulcatcher_and_Dauthi_Ghoul_grow_with_the_deaths_of_their_like(string name, string keyword, string like)
    {
        var game = Start();
        var it = Cast(game, name);
        Assert.True(Has(game, it, keyword));
        Dies(game, Put(game, like, P1));
        Dies(game, Put(game, like));
        Dies(game, Put(game, Bear, P1));
        Assert.Equal(2, Counters(game, it));
    }

    [Fact]
    public void Elvish_Archivist_files_one_of_each_a_turn()
    {
        var game = Start();
        var it = Cast(game, "Elvish Archivist");
        Enter(game, "Sol Ring", P1);
        Assert.Equal("0/1", PT(game, it));
        Enter(game, "Sol Ring");
        Enter(game, "Icy Manipulator");
        Assert.Equal(("2/3", 0), (PT(game, it), Hand(game)));
        Enter(game, "Gleam of Battle");
        Enter(game, "Rite of Passage");
        Assert.Equal((2, 1), (Counters(game, it), Hand(game)));
        Next(game, P1);
        Enter(game, "Sol Ring");
        Enter(game, "Gleam of Battle");
        Assert.Equal((4, 2), (Counters(game, it), Hand(game)));
    }

    [Fact]
    public void Tidus_grows_with_artifacts_and_taps_a_defender()
    {
        var game = Start(new Do("Mine|Foe"));
        var (mine, foe) = Pair(game);
        var it = Cast(game, "Tidus, Blitzball Star");
        Cast(game, "Sol Ring");
        Enter(game, "Sol Ring", P1);
        Assert.Equal(1, Counters(game, it));
        Ready(game, it);
        Battle(game, [it], (foe, it));
        Assert.Equal((true, false, 17), (game.State.Object(foe).Tapped, game.State.Object(mine).Tapped, Life(game, P1)));
    }

    [Fact]
    public void Gimli_welcomes_legends_and_strikes_twice_for_treasure()
    {
        var game = Start();
        var it = Cast(game, "Gimli of the Glittering Caves");
        Cast(game, "Tidus, Blitzball Star");
        Cast(game, Bear);
        Enter(game, "Tidus, Blitzball Star", P1);
        Cast(game, "Tarrian's Soulcleaver");
        Assert.Equal(1, Counters(game, it));
        Ready(game, it);
        Battle(game, [it]);
        Assert.Equal((16, "Treasure,Treasure"), (Life(game, P1), string.Join(",", Tokens(game).Select(x => x.Card.Name))));
    }

    [Fact]
    public void Nesting_Dovehawk_populates_each_combat_of_mine()
    {
        var game = Start();
        var it = Cast(game, "Nesting Dovehawk");
        Begin(game, Step.BeginCombat);
        Assert.Equal((0, 0, true), (Tokens(game).Count, Counters(game, it), Has(game, it, "Flying")));
        Cast(game, "Raise the Alarm");
        Cast(game, "Raise the Alarm", P1);
        Assert.Equal(2, Counters(game, it));
        Begin(game, Step.BeginCombat);
        Assert.Equal((3, 3, "1/1"), (Tokens(game).Count, Counters(game, it), PT(game, Tokens(game)[^1].Id)));
        Next(game, P1, Step.BeginCombat);
        Enter(game, "Storm Crow");
        Assert.Equal((3, 3), (Tokens(game).Count, Counters(game, it)));
    }

    [Fact]
    public void Kronch_Wrangler_sees_the_mighty_come()
    {
        var game = Start();
        var it = Cast(game, "Kronch Wrangler");
        Assert.True(Has(game, it, "Trample"));
        Cast(game, Creature("Three", 3, 3));
        Put(game, Creature("Foe", 5, 5), P1);
        Settle(game);
        Assert.Equal(0, Counters(game, it));
        Cast(game, Creature("Four", 4, 4));
        Assert.Equal(1, Counters(game, it));
        Enter(game, "Glorious Anthem");
        Cast(game, Creature("Three", 3, 3));
        Assert.Equal(2, Counters(game, it));
    }

    [Fact]
    public void Bloodline_Pretender_greets_the_chosen_type()
    {
        var game = Start(new Do(says: "Elf"));
        var it = Cast(game, "Bloodline Pretender");
        Assert.Equal((0, true), (Counters(game, it), Now(game, it).Subtypes.Contains("Goat") || Has(game, it, "Changeling")));
        Cast(game, Creature("Legolas", type: "Elf"));
        Assert.Equal(1, Counters(game, it));
        Cast(game, Bear);
        Put(game, Creature("Foe", type: "Elf"), P1);
        Settle(game);
        Assert.Equal(1, Counters(game, it));
        Cast(game, "Bloodline Pretender");
        Assert.Equal(2, Counters(game, it));
    }

    [Fact]
    public void Kazarov_grows_with_their_wounds()
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe", 2, 9), P1);
        Put(game, Creature("Other", 2, 9), P1);
        var mine = Put(game, Creature("Mine", 2, 9), P0);
        var it = Cast(game, "Kazarov, Sengir Pureblood");
        Use(game, it, "2 damage");
        Assert.Equal((1, 2, true), (Counters(game, it), game.State.Object(foe).Damage, Has(game, it, "Flying")));
        Hit(game, foe, mine, 1);
        Hit(game, foe, P1, 1);
        Assert.Equal(1, Counters(game, it));
        Cast(game, "Pyroclasm");
        Assert.Equal(3, Counters(game, it));
    }

    [Fact]
    public void Fungusaur_grows_once_for_damage_dealt_at_once()
    {
        var game = Start();
        ObjectId[] foes = [Put(game, Creature("Foe", 1, 1), P1), Put(game, Creature("Foe", 1, 1), P1)];
        var it = Cast(game, "Fungusaur");
        Hit(game, foes[0], it, 1);
        Assert.Equal((1, "3/3"), (Counters(game, it), PT(game, it)));
        Next(game, P0);
        Ready(game, it);
        Count(game, it, "+1/+1", 2);
        Battle(game, [it], (foes[0], it), (foes[1], it));
        Assert.Equal((4, 2), (Counters(game, it), game.State.Object(it).Damage));
        Hit(game, it, P1, 1);
        Assert.Equal(4, Counters(game, it));
    }

    [Fact]
    public void Savior_of_the_Sleeping_wakes_when_enchantments_go()
    {
        var game = Start(new Do("Mine|Holy Strength"));
        var (mine, foe) = Pair(game);
        var it = Cast(game, "Savior of the Sleeping");
        Assert.True(Has(game, it, "Vigilance"));
        Cast(game, "Holy Strength");
        Cast(game, "Disenchant");
        Assert.Equal(1, Counters(game, it));
        Wear(game, "Holy Strength", foe, P1);
        Dies(game, foe);
        Discards(game, "Holy Strength");
        Dies(game, Put(game, "Sol Ring"));
        Assert.Equal(1, Counters(game, it));
        Cast(game, "Holy Strength");
        Dies(game, mine);
        Assert.Equal(2, Counters(game, it));
    }

    [Fact]
    public void Aven_Farseer_sees_masks_fall()
    {
        var game = Start();
        var it = Cast(game, "Aven Farseer");
        var hidden = Put(game, "Willbender", P1, Zone.Hand);
        game.EnterFaceDown(hidden, P1);
        Settle(game);
        Assert.Equal((0, true, true), (Counters(game, it), Has(game, it, "Flying"), game.State.Object(hidden).FaceDown));
        Mana(game, 4, P1);
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<TurnFaceUp>().Single(), P1);
        Settle(game);
        Assert.Equal((1, false), (Counters(game, it), game.State.Object(hidden).FaceDown));
    }

    [Theory]
    [InlineData("Attuned Hunter", 2)]
    [InlineData("Spirit Mascot", 3)]
    public void Attuned_Hunter_and_Spirit_Mascot_see_my_graveyard_left(string name, int inTheirTurnToo)
    {
        var game = Start(new Do("P0"), new Do("P0"));
        var it = Cast(game, name);
        Assert.Equal(name == "Attuned Hunter", Has(game, it, "Trample"));
        Put(game, Bear, P0, Zone.Graveyard);
        Cast(game, "Raise Dead");
        Assert.Equal(1, Counters(game, it));
        Put(game, Bear, P0, Zone.Graveyard);
        Use(game, Put(game, "Tormod's Crypt"));
        Assert.Equal((2, 0), (Counters(game, it), game.P0().Graveyard.Count));
        Put(game, Bear, P1, Zone.Graveyard);
        game.MoveToZone(game.P1().Graveyard[0], Zone.Exile);
        Settle(game);
        Assert.Equal(2, Counters(game, it));
        Next(game, P1);
        Put(game, Bear, P0, Zone.Graveyard);
        Put(game, Bear, P0, Zone.Graveyard);
        Use(game, Put(game, "Tormod's Crypt", P1), by: P1);
        Assert.Equal((inTheirTurnToo, 0), (Counters(game, it), game.P0().Graveyard.Count));
    }

    [Fact]
    public void Cyan_costs_less_for_the_fallen_and_avenges_them()
    {
        var game = Start(new Do("P0"));
        Put(game, Bear, P0, Zone.Graveyard);
        Put(game, "Sol Ring", zone: Zone.Graveyard);
        Put(game, Bear, P1, Zone.Graveyard);
        var it = Put(game, "Cyan, Vengeful Samurai", zone: Zone.Hand);
        Mana(game, 1);
        game.Emit(new PriorityGiven(P0));
        Assert.DoesNotContain(game.LegalActions(P0), x => x is CastSpell cast && cast.Card == it);
        Put(game, Bear, P0, Zone.Graveyard);
        CastFrom(game, it, each: 0);
        Assert.Equal((Zone.Battlefield, true, 0), (In(game, it), Has(game, it, "DoubleStrike"), Counters(game, it)));
        Use(game, Put(game, "Tormod's Crypt"));
        Assert.Equal((1, 0), (Counters(game, it), game.P0().Graveyard.Count));
        game.MoveToZone(Put(game, "Sol Ring", zone: Zone.Graveyard), Zone.Exile);
        game.MoveToZone(Put(game, Bear, P1, Zone.Graveyard), Zone.Exile);
        Settle(game);
        Assert.Equal(1, Counters(game, it));
    }

    [Theory]
    [InlineData("Imperial Cosmographer", 0, 2)]
    [InlineData("Flaming Fist Officer", 1, 1)]
    public void Imperial_Cosmographer_and_Flaming_Fist_Officer_see_others_leave(string name, int dying, int going)
    {
        var game = Start(new Do("Mine"));
        var (mine, foe) = Pair(game);
        var it = Cast(game, name);
        Assert.Equal(name == "Imperial Cosmographer", Has(game, it, "Vigilance"));
        Cast(game, "Unsummon");
        Assert.Equal((Zone.Hand, going), (In(game, mine), Counters(game, it)));
        Dies(game, Put(game, Bear, P0));
        Assert.Equal(going + dying, Counters(game, it));
        Put(game, Creature("Mine"), P0);
        Cast(game, "Swords to Plowshares");
        Assert.Equal(2 * going + dying, Counters(game, it));
        game.MoveToZone(foe, Zone.Hand);
        game.MoveToZone(Put(game, "Sol Ring"), Zone.Hand);
        Settle(game);
        Assert.Equal(2 * going + dying, Counters(game, it));
    }

    [Fact]
    public void Boomer_Scrapper_makes_junk_and_grows_as_it_is_used()
    {
        var game = Start(new Do("P1"));
        var it = Cast(game, "Boomer Scrapper");
        var junk = Assert.Single(Tokens(game));
        Assert.Equal((19, "Junk", 0), (Life(game), junk.Card.Name, Counters(game, it)));
        Ready(game, it);
        Battle(game, [it]);
        Assert.Equal((18, 2, 19), (Life(game), Tokens(game).Count, Life(game, P1)));
        Assert.Empty(Abilities(game, junk.Id));
        Begin(game, Step.Main2);
        var shock = Top(game, "Shock");
        Use(game, junk.Id);
        Assert.Equal((Zone.Exile, 1, 1), (In(game, shock), Counters(game, it), Tokens(game).Count));
        Assert.True(CanCast(game, shock));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == shock), P0);
        Settle(game);
        Assert.Equal(17, Life(game, P1));
        var second = Top(game, "Shock");
        Use(game, Tokens(game)[0].Id);
        Assert.Equal(2, Counters(game, it));
        Next(game, P1);
        Assert.False(CanCast(game, second));
        Cast(game, "Raise the Alarm", P1);
        Dies(game, Tokens(game, P1)[0].Id);
        Dies(game, Put(game, Bear, P0));
        Assert.Equal(2, Counters(game, it));
    }

    [Fact]
    public void Costume_Closet_dresses_and_takes_back()
    {
        var game = Start(new Do("Foe|Mine"));
        var (mine, foe) = Pair(game);
        var it = Cast(game, "Costume Closet");
        Assert.Equal(2, Counters(game, it));
        Use(game, it, "move");
        Assert.Equal((1, 0, 1), (Counters(game, mine), Counters(game, foe), Counters(game, it)));
        game.MoveToZone(mine, Zone.Hand);
        Settle(game);
        Assert.Equal(2, Counters(game, it));
        Dies(game, Put(game, Bear, P0));
        Count(game, foe, "+1/+1", 1);
        Dies(game, foe);
        Assert.Equal(2, Counters(game, it));
        var worn = Put(game, Creature("Mine"), P0);
        Wear(game, "Bonesplitter", worn);
        Dies(game, worn);
        Assert.Equal(3, Counters(game, it));
        Put(game, Creature("Mine"), P0);
        Ready(game, it);
        Next(game, P1);
        Assert.Empty(Abilities(game, it));
    }

    [Fact]
    public void Super_Shredder_grows_with_everything_that_leaves()
    {
        var game = Start();
        var (mine, foe) = Pair(game);
        var it = Cast(game, "Super Shredder");
        Assert.True(Has(game, it, "Menace"));
        Dies(game, Put(game, "Forest"));
        game.MoveToZone(foe, Zone.Hand);
        Settle(game);
        Cast(game, "Raise the Alarm");
        Dies(game, Tokens(game)[0].Id);
        Assert.Equal(3, Counters(game, it));
        Discards(game, "Forest");
        Assert.Equal((3, Zone.Battlefield), (Counters(game, it), In(game, mine)));
    }

    [Fact]
    public void Twilight_Drover_turns_lost_tokens_into_spirits()
    {
        var game = Start();
        var (mine, _) = Pair(game);
        var it = Cast(game, "Twilight Drover");
        Cast(game, "Raise the Alarm");
        Cast(game, "Raise the Alarm", P1);
        Assert.Empty(Abilities(game, it));
        Dies(game, Tokens(game)[0].Id);
        game.MoveToZone(Tokens(game, P1)[0].Id, Zone.Hand);
        Settle(game);
        Dies(game, mine);
        Assert.Equal(2, Counters(game, it));
        Use(game, it);
        var spirits = Tokens(game).Where(x => x.Card.Subtypes.Contains("Spirit")).ToList();
        Assert.Equal((1, 2), (Counters(game, it), spirits.Count));
        Assert.All(spirits, x => Assert.Equal(("1/1", true, true), (PT(game, x.Id), Has(game, x.Id, "Flying"), Now(game, x.Id).Colors.SetEquals([Color.White]))));
    }

    [Fact]
    public void The_Haunt_of_Hightower_feeds_on_their_graveyard()
    {
        var game = Start(new Do("P1"));
        var card = Put(game, "Forest", P1, Zone.Hand);
        var it = Cast(game, "The Haunt of Hightower");
        Assert.Equal((true, true), (Has(game, it, "Flying"), Has(game, it, "Lifelink")));
        Ready(game, it);
        Battle(game, [it]);
        Assert.Equal((Zone.Graveyard, 1, 16, 24), (In(game, card), Counters(game, it), Life(game, P1), Life(game)));
        Begin(game, Step.Main2);
        Cast(game, "Tome Scour");
        Assert.Equal(6, Counters(game, it));
        Dies(game, Put(game, Bear, P1));
        Assert.Equal(7, Counters(game, it));
        Cast(game, "Raise the Alarm", P1);
        Assert.Equal(8, Counters(game, it));
        Dies(game, Tokens(game, P1)[0].Id);
        Dies(game, Put(game, Bear, P0));
        Assert.Equal(8, Counters(game, it));
    }

    [Fact]
    public void Jo_Grant_cycles_what_is_historic()
    {
        var game = Start();
        var ring = Put(game, "Sol Ring", zone: Zone.Hand);
        var bear = Put(game, Bear, P0, Zone.Hand);
        var theirs = Put(game, "Sol Ring", P1, Zone.Hand);
        var it = Cast(game, "Jo Grant");
        Mana(game);
        Mana(game, 4, P1);
        Assert.Equal((1, 0, 0), (Abilities(game, ring).Count, Abilities(game, bear).Count, Abilities(game, theirs, P1).Count));
        Use(game, ring);
        Assert.Equal((Zone.Graveyard, 2, 1), (In(game, ring), Hand(game), Counters(game, it)));
        Discards(game, "Sol Ring");
        Assert.Equal(1, Counters(game, it));
    }

    [Fact]
    public void Flourishing_Fox_grows_as_another_card_is_cycled()
    {
        var game = Start();
        var it = Cast(game, "Flourishing Fox");
        var second = Put(game, "Flourishing Fox", zone: Zone.Hand);
        Use(game, second);
        Assert.Equal((Zone.Graveyard, 1, 1), (In(game, second), Hand(game), Counters(game, it)));
        Discards(game, "Flourishing Fox");
        Use(game, Put(game, "Flourishing Fox", P1, Zone.Hand), by: P1);
        Assert.Equal(1, Counters(game, it));
    }

    [Fact]
    public void Dirtcowl_Wurm_sees_their_land_played()
    {
        var game = Start();
        var it = Cast(game, "Dirtcowl Wurm");
        Play(game, "Forest");
        Enter(game, "Plains", P1);
        Assert.Equal(0, Counters(game, it));
        Next(game, P1);
        Play(game, "Plains", P1);
        Assert.Equal(1, Counters(game, it));
    }

    [Fact]
    public void Wyll_rolls_one_die_more_and_grows()
    {
        List<int> Rolled(bool wyll, int times)
        {
            var game = Start();
            var it = wyll ? Cast(game, "Wyll, Blade of Frontiers") : default;
            for (var i = 0; i < times; i++)
                Cast(game, "Swarming Goblins");
            if (wyll)
                Assert.Equal(times, Counters(game, it));
            return [.. game.Log.OfType<MTGEngine.Core.ChoiceMade>().Where(x => x.Prompt == "d20" && x.Player == P0).Select(x => int.Parse(x.Choice))];
        }
        var plain = Rolled(false, 8);
        Assert.Equal(plain.Chunk(2).Select(x => x.Max()), Rolled(true, 4));
        Assert.Contains(plain.Chunk(2), x => x[1] > x[0]);
    }

    [Fact]
    public void Chance_Met_Elves_grow_once_a_turn_by_scrying()
    {
        var game = Start();
        var it = Cast(game, "Chance-Met Elves");
        Cast(game, "Opt");
        Cast(game, "Opt");
        Assert.Equal(1, Counters(game, it));
        Next(game, P1);
        Cast(game, "Opt", P1);
        Assert.Equal(1, Counters(game, it));
        Cast(game, "Opt");
        Assert.Equal(2, Counters(game, it));
    }

    [Theory]
    [InlineData("Ishai, Ojutai Dragonspeaker", "0,0,0,1,2,3", "Flying")]
    [InlineData("Steelburr Champion", "0,0,0,0,1,2", "Vigilance")]
    [InlineData("Citanul Druid", "0,0,0,0,1,1", null)]
    [InlineData("Managorger Hydra", "1,2,3,4,5,6", "Trample")]
    [InlineData("Medusa, Inhuman Queen", "0,1,2,2,3,4", "Reach")]
    [InlineData("Titania's Chosen", "1,1,2,3,3,4", null)]
    public void Ishai_Steelburr_Champion_Citanul_Druid_Managorger_Hydra_Medusa_and_Titanias_Chosen_count_spells(string name, string counts, string keyword)
    {
        var game = Start(new Do(yes: false), new Do());
        var it = Cast(game, name);
        // A creature, an artifact and an instant, all but the artifact green, cast in my turn, then the same by them in theirs.
        var after = new List<int>();
        foreach (var player in new[] { P0, P1 })
        {
            if (player == P1)
                Next(game, P1);
            foreach (var card in new[] { Creature("Green"), Thing("Ring", "{1}", "Artifact"), Named("Giant Growth") })
            {
                Cast(game, card, player);
                after.Add(Counters(game, it));
            }
        }
        Assert.Equal(counts, string.Join(",", after));
        if (keyword is not null)
            Assert.True(Has(game, it, keyword));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Steelburr_Champion_may_bring_offspring(bool pays, int tokens)
    {
        var game = Start(new Do(yes: pays));
        Assert.Equal("1/1", PT(game, Cast(game, "Steelburr Champion")));
        Assert.Equal(tokens, Tokens(game).Count);
        Cast(game, "Giant Growth", P1);
        Assert.All(Tokens(game), x => Assert.Equal((1, "Steelburr Champion", true), (Counters(game, x.Id), x.Card.Name, Has(game, x.Id, "Vigilance"))));
    }

    [Fact]
    public void Witchstalker_punishes_blue_and_black_in_my_turn()
    {
        var game = Start(new Do("Foe"), new Do("Foe"));
        for (var i = 0; i < 6; i++)
            Put(game, Creature("Foe"), P1);
        var it = Cast(game, "Witchstalker");
        Assert.True(Has(game, it, "Hexproof"));
        Cast(game, "Unsummon", P1);
        Assert.Equal(1, Counters(game, it));
        Cast(game, "Murder", P1);
        Assert.Equal(2, Counters(game, it));
        Cast(game, "Giant Growth", P1);
        Cast(game, "Murder");
        Next(game, P1);
        Cast(game, "Unsummon", P1);
        Assert.Equal(2, Counters(game, it));
    }

    [Fact]
    public void TChalla_makes_vibranium_and_likes_great_artifacts()
    {
        var game = Start();
        var it = Cast(game, "T'Challa, the Black Panther");
        var token = Assert.Single(Tokens(game));
        Assert.Equal(("Vibranium", true, true, true), (token.Card.Name, token.Tapped, Has(game, token.Id, "Indestructible"), Now(game, token.Id).Types.Contains("Artifact")));
        Cast(game, Thing("Three", "{3}", "Artifact"));
        Cast(game, Creature("Four", cost: "{3}{G}"));
        Assert.Equal(0, Counters(game, it));
        Cast(game, Thing("Four", "{4}", "Artifact"));
        Assert.Equal(2, Counters(game, it));
        Ready(game, it);
        Battle(game, [it]);
        Assert.Equal((2, 16), (Tokens(game).Count, Life(game, P1)));
        Next(game, P0);
        Ready(game, token.Id);
        game.Emit(new PoolEmptied(P0));
        game.Emit(new PriorityGiven(P0));
        var artifact = Put(game, Thing("Trinket", "{1}", "Artifact"), P0, Zone.Hand);
        var creature = Put(game, Creature("Rat", cost: "{1}"), P0, Zone.Hand);
        Assert.Equal([artifact], game.LegalActions(P0).OfType<CastSpell>().Select(x => x.Card));
        Assert.Equal(Zone.Hand, In(game, creature));
    }

    [Fact]
    public void Wandermare_likes_creature_spells_with_an_adventure()
    {
        var game = Start(new Do("P1"));
        Pair(game);
        var it = Cast(game, "Wandermare");
        Cast(game, Bear);
        CastAs(game, "Bonecrusher Giant // Stomp", other: true);
        CastAs(game, "Ghost Lantern // Bind Spirit", other: false);
        Assert.Equal(0, Counters(game, it));
        CastAs(game, "Bonecrusher Giant // Stomp", other: false);
        Assert.Equal(1, Counters(game, it));
    }

    [Fact]
    public void Brineborn_Cutthroat_grows_with_my_spells_in_their_turn()
    {
        var game = Start();
        Next(game, P1);
        var it = Cast(game, "Brineborn Cutthroat");
        Assert.Equal((Zone.Battlefield, 0), (In(game, it), Counters(game, it)));
        Cast(game, "Giant Growth");
        Assert.Equal(1, Counters(game, it));
        Cast(game, "Giant Growth", P1);
        Next(game, P0);
        Cast(game, "Giant Growth");
        Assert.Equal(1, Counters(game, it));
    }

    [Fact]
    public void Diamond_Knight_likes_the_chosen_color()
    {
        var game = Start(new Do("P1", says: "Red"), new Do("P0"));
        var it = Cast(game, "Diamond Knight");
        Assert.True(Has(game, it, "Vigilance"));
        Cast(game, Bear);
        Assert.Equal(0, Counters(game, it));
        Cast(game, "Shock");
        Assert.Equal(1, Counters(game, it));
        Cast(game, "Shock", P1);
        Assert.Equal(1, Counters(game, it));
    }

    [Theory]
    [InlineData("Mine", false, 1)]
    [InlineData("Foe", false, 0)]
    [InlineData("P0", false, 0)]
    [InlineData("Mine", true, 0)]
    public void Mockingbird_likes_spells_that_target_mine(string target, bool theirs, int counters)
    {
        var game = Start(new Do(target), new Do(target));
        Pair(game);
        var it = Cast(game, "Mockingbird, Ace Agent");
        Cast(game, "Shock", theirs ? P1 : P0);
        Assert.Equal((counters, true), (Counters(game, it), Has(game, it, "DoubleStrike")));
    }

    [Theory]
    [InlineData("P1", false, 1)]
    [InlineData("Foe", false, 1)]
    [InlineData("Mine", false, 0)]
    [InlineData("P0", false, 0)]
    [InlineData("P1", true, 0)]
    public void Danitha_likes_spells_that_target_them(string target, bool theirs, int counters)
    {
        var game = Start(new Do(target), new Do(target));
        Pair(game);
        var it = Cast(game, "Danitha, Spear of Agony");
        Cast(game, "Shock", theirs ? P1 : P0);
        Assert.Equal((counters, true), (Counters(game, it), Has(game, it, "FirstStrike")));
    }

    [Fact]
    public void Danitha_counts_a_spell_with_two_targets_once()
    {
        var game = Start(new Do("Foe"));
        Pair(game);
        Put(game, Creature("Foe"), P1);
        var it = Put(game, "Danitha, Spear of Agony");
        CastAs(game, "Ondu Knotmaster // Throw a Line", other: true);
        Assert.Equal((1, 2), (Counters(game, it), game.State.Battlefield.Where(x => x.Controller == P1).Sum(x => Counters(game, x.Id))));
    }

    [Fact]
    public void Baron_Sengir_drinks_and_keeps_his_own_alive()
    {
        var game = Start(new Do("Baron Sengir|Mine|Vamp"));
        var (mine, foe) = Pair(game);
        var vamp = Put(game, Creature("Vamp", type: "Vampire"), P0);
        var it = Cast(game, "Baron Sengir");
        Dies(game, Put(game, Bear, P1));
        Hit(game, it, foe, 1);
        Dies(game, foe);
        Assert.Equal((1, "7/7", true), (Counters(game, it, "+2/+2"), PT(game, it), Has(game, it, "Flying")));
        Ready(game, it);
        Use(game, it, "regenerate");
        game.Destroy(vamp);
        game.Destroy(mine);
        Settle(game);
        Assert.Equal(("Battlefield,Graveyard", true, 1), (Zones(game, vamp, mine), game.State.Object(vamp).Tapped, Counters(game, it, "+2/+2")));
    }

    [Fact]
    public void Shield_Sphere_wears_down_as_it_blocks()
    {
        var game = Start();
        var (_, foe) = Pair(game);
        var it = Cast(game, "Shield Sphere", each: 0);
        Ready(game, it);
        Battle(game, [it]);
        Assert.Equal(("0/6", true), (PT(game, it), Has(game, it, "Defender")));
        Next(game, P1);
        Battle(game, [foe], (it, foe));
        Assert.Equal(("0/5", 1, 20), (PT(game, it), Counters(game, it, "-0/-1"), Life(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Greater_Werewolf_maims_who_fought_it(bool blocks)
    {
        var game = Start();
        ObjectId[] foes = [.. Enumerable.Range(0, 3).Select(_ => Put(game, Creature("Foe", 1, 8), P1))];
        var (mine, _) = Pair(game);
        var it = Cast(game, "Greater Werewolf");
        Ready(game, it);
        if (blocks)
        {
            Next(game, P1);
            Battle(game, [foes[0], foes[2]], (it, foes[0]), (mine, foes[2]));
            Assert.Equal("1/6,1/8,1/8", string.Join(",", foes.Select(x => PT(game, x))));
        }
        else
        {
            Battle(game, [it, mine], (foes[0], it), (foes[1], it), (foes[2], mine));
            Assert.Equal("1/6,1/6,1/8", string.Join(",", foes.Select(x => PT(game, x))));
        }
        Assert.Equal((0, "2/4"), (Counters(game, mine, "-0/-2"), PT(game, it)));
    }

    [Fact]
    public void Spirit_Shackle_hurts_the_tapped()
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe", 2, 5), P1);
        var other = Put(game, Bear, P1);
        Cast(game, "Spirit Shackle");
        game.Tap(other);
        Settle(game);
        Assert.Equal("2/5", PT(game, foe));
        game.Tap(foe);
        Settle(game);
        Assert.Equal(("2/3", 1), (PT(game, foe), Counters(game, foe, "-0/-2")));
        Ready(game, foe);
        Next(game, P1);
        Battle(game, [foe]);
        Assert.Equal(("2/1", "2/2"), (PT(game, foe), PT(game, other)));
    }

    [Fact]
    public void Spitting_Dilophosaurus_blinds_the_spat_on()
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe", 2, 5), P1);
        var other = Put(game, Bear, P1);
        var mine = Put(game, Bear, P0);
        var it = Cast(game, "Spitting Dilophosaurus");
        Assert.Equal("1/4", PT(game, foe));
        Ready(game, it);
        Battle(game, [it, mine], (foe, it), (other, mine));
        Assert.Equal(("0/3", 17), (PT(game, foe), Life(game, P1)));
        var wounded = Put(game, Creature("Wounded", 3, 9), P0);
        Count(game, wounded, "-1/-1", 1);
        Next(game, P1);
        Ready(game, foe);
        Count(game, foe, "+1/+1", 5);
        Battle(game, [foe], (wounded, foe));
        Assert.Equal(20, Life(game));
    }

    [Fact]
    public void Spitting_Dilophosaurus_may_spare_everyone()
    {
        var game = Start(new Do(few: true));
        var (mine, foe) = Pair(game);
        var it = Cast(game, "Spitting Dilophosaurus");
        Assert.Equal(0, Counters(game, foe, "-1/-1") + Counters(game, mine, "-1/-1") + Counters(game, it, "-1/-1"));
    }

    [Theory]
    [InlineData(false, "1/1")]
    [InlineData(true, "2/2")]
    public void Bile_Vial_Boggart_dies_and_may_wound(bool few, string pt)
    {
        var game = Start(new Do(few ? "" : "Foe", few: few));
        var (mine, foe) = Pair(game);
        var it = Cast(game, "Bile-Vial Boggart");
        Dies(game, it);
        Assert.Equal((pt, "2/2"), (PT(game, foe), PT(game, mine)));
    }

    [Fact]
    public void Nightmare_Sower_wounds_with_my_spells_in_their_turn()
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe", 5, 5), P1);
        var it = Cast(game, "Nightmare Sower");
        Assert.Equal((true, true), (Has(game, it, "Flying"), Has(game, it, "Lifelink")));
        Cast(game, "Opt");
        Assert.Equal(0, Counters(game, foe, "-1/-1"));
        Next(game, P1);
        Cast(game, "Opt", P1);
        Assert.Equal(0, Counters(game, foe, "-1/-1"));
        Cast(game, "Opt");
        Assert.Equal((1, "4/4"), (Counters(game, foe, "-1/-1"), PT(game, foe)));
    }

    [Fact]
    public void Contagion_Engine_infects_one_side_and_spreads_twice()
    {
        var game = Start(new Do("P1|Foe"));
        ObjectId[] foes = [Put(game, Creature("Foe", 5, 5), P1), Put(game, Creature("Foe", 5, 5), P1)];
        var ring = Put(game, "Sol Ring", P1);
        var mine = Put(game, Creature("Mine", 5, 5), P0);
        Count(game, mine, "+1/+1", 1);
        var it = Cast(game, "Contagion Engine");
        Assert.Equal(("4/4", "4/4", 0, "6/6"), (PT(game, foes[0]), PT(game, foes[1]), Counters(game, ring, "-1/-1"), PT(game, mine)));
        Use(game, it, "proliferate");
        Assert.Equal(("2/2", "2/2", "6/6", true), (PT(game, foes[0]), PT(game, foes[1]), PT(game, mine), game.State.Object(it).Tapped));
    }

    [Fact]
    public void Channeler_Initiate_burdens_one_of_mine_and_makes_mana_of_its_own_counters()
    {
        var game = Start(new Do("Foe|Mine", says: "Blue"));
        var foe = Put(game, Creature("Foe", 5, 5), P1);
        var mine = Put(game, Creature("Mine", 5, 5), P0);
        var it = Cast(game, "Channeler Initiate");
        Assert.Equal(("2/2", "5/5", "3/4"), (PT(game, mine), PT(game, foe), PT(game, it)));
        Ready(game, it);
        Assert.Empty(Abilities(game, it));
        Count(game, it, "-1/-1", 2);
        game.Emit(new PoolEmptied(P0));
        game.Take(Assert.Single(Abilities(game, it)), P0);
        Assert.Equal((1, true, 1), (Counters(game, it, "-1/-1"), game.State.Object(it).Tapped, game.P0().Pool.Of(Color.Blue)));
    }

    [Fact]
    public void Channeler_Initiate_may_carry_the_burden_itself()
    {
        var game = Start(new Do("Channeler Initiate"));
        Assert.Equal("0/1", PT(game, Cast(game, "Channeler Initiate")));
    }

    [Theory]
    [InlineData("Costume Closet", "nothing", 1, 1)]
    [InlineData("Explorer's Cache", "empty", 0, 0)]
    [InlineData("Explorer's Cache", "target gone", 2, 0)]
    [InlineData("Explorer's Cache", "source gone", 0, 0)]
    [InlineData("Costume Closet", "empty", 0, 0)]
    [InlineData("Costume Closet", "target gone", 2, 0)]
    [InlineData("Costume Closet", "source gone", 0, 0)]
    public void Explorers_Cache_and_Costume_Closet_move_only_a_counter_there_is_to_one_who_is_there(string name, string missing, int left, int moved)
    {
        var game = Start(new Do("Mine"));
        var (mine, _) = Pair(game);
        var it = Enter(game, name);
        if (missing == "empty")
            Count(game, it, "+1/+1", -2);
        game.Take(Assert.Single(Abilities(game, it)), P0);
        if (missing.EndsWith("gone"))
            game.MoveToZone(missing[0] == 't' ? mine : it, Zone.Hand);
        Settle(game);
        Assert.Equal((left, moved), (Counters(game, it), Counters(game, mine)));
    }

    [Fact]
    public void Pawpatch_Recruit_answers_for_each_creature_of_mine_a_spell_targets()
    {
        var game = Start(new Do("Foe|Mine|Pawpatch Recruit"), new Do("Mine|Pawpatch Recruit"));
        var (mine, foe) = Pair(game);
        var it = Put(game, "Pawpatch Recruit");
        Next(game, P1);
        CastFrom(game, Put(game, "Ondu Knotmaster // Throw a Line", P1, Zone.Hand), other: true, by: P1);
        Assert.Equal((2, 2, 0), (Counters(game, mine), Counters(game, it), Counters(game, foe)));
    }

    [Fact]
    public void Slumbering_Dragon_guards_a_planeswalker_too()
    {
        var game = Start();
        var (_, foe) = Pair(game);
        var it = Put(game, "Slumbering Dragon");
        var jace = Enter(game, "Jace Beleren");
        Next(game, P1);
        game.Emit(new StepBegan(Step.DeclareAttackers, P1));
        game.Emit(new AttackersDeclared(P1, [foe], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(foe, TargetRef.Of(jace))));
        Settle(game);
        Assert.Equal(1, Counters(game, it));
    }

    [Fact]
    public void Rite_of_Replication_kicked_makes_five_who_see_each_other_enter()
    {
        var game = Start(new Do("Soul Warden"));
        Enter(game, "Soul Warden");
        Cast(game, "Rite of Replication", each: 9);
        Assert.Equal((5, 45), (Tokens(game).Count, Life(game)));
    }

    [Fact]
    public void Rite_of_Replication_kicked_makes_five_who_dont_grow_each_other()
    {
        var game = Start(new Do("Master Biomancer"));
        Enter(game, "Master Biomancer");
        Cast(game, "Rite of Replication", each: 9);
        Assert.Equal("2,2,2,2,2", string.Join(",", Tokens(game).Select(x => Counters(game, x.Id))));
    }
}
