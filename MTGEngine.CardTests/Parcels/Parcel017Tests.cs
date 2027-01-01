using System.Collections.Immutable;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of the cards of parcel 017: what "{T}:" alone does, from mana counted in Elves to damage turned aside, cards exiled face down and creatures that flip.</summary>
public sealed class Parcel017Tests : CardPlay
{
    static ObjectId Mine(Game game, string name = "Mine", int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}") => Put(game, Creature(name, power, toughness, type, cost), P0);

    static ObjectId Foe(Game game, string name = "Foe", int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}") => Put(game, Creature(name, power, toughness, type, cost), P1);

    static ObjectId Hold(Game game, CardDefinition card, PlayerId? of = null) => Put(game, card, of ?? P0, Zone.Hand);

    static ObjectId Bury(Game game, CardDefinition card, PlayerId? of = null) => Put(game, card, of ?? P0, Zone.Graveyard);

    static CardDefinition Relic(string name = "Relic", string cost = "{1}") => Thing(name, cost, "Artifact") with { Power = null, Toughness = null };

    static CardDefinition Rite(string name = "Rite", string cost = "{1}") => Thing(name, cost, "Sorcery") with { Power = null, Toughness = null };

    static CardDefinition Walker(string name, string type) => Thing(name, "{3}", "Planeswalker") with { Power = null, Toughness = null, Subtypes = [type] };

    /// <summary>Puts these on top of a library, the first on top of all.</summary>
    static ObjectId[] Deck(Game game, PlayerId of, params CardDefinition[] cards) => [.. cards.Reverse().Select(x => Top(game, x, of)).ToList().AsEnumerable().Reverse()];

    static ObjectId[] Deck(Game game, params CardDefinition[] cards) => Deck(game, P0, cards);

    static string OnTop(Game game, int count = 1) => string.Join(",", game.P0().Library.Take(count).Select(x => game.State.Object(x).Card.Name));

    static int Left(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Pool.Total;

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static string Lives(Game game) => $"{Life(game)}:{Life(game, P1)}";

    static string Hands(Game game) => $"{Hand(game)}:{Hand(game, P1)}";

    static bool Known(Game game, ObjectId id, PlayerId? to = null) => game.State.Object(id).IsKnownTo(to ?? P0);

    static bool Shown(Game game, ObjectId id) => game.Log.OfType<Revealed>().Any(x => x.To is null && x.Objects.Contains(id));

    static void Gain(Game game, int amount, PlayerId? who = null)
    {
        game.ChangeLife(who ?? P0, amount, "test");
        Settle(game);
    }

    static string Words(Game game, ObjectId id, params string[] keywords) => string.Join(",", keywords.Where(x => Has(game, id, x)));

    /// <summary>A turn of each player later, what came this turn has been there since an earlier one.</summary>
    static void Round(Game game)
    {
        Next(game, P1);
        Next(game, P0);
    }

    /// <summary>Player 0's answers from here on.</summary>
    static void Answers(Game game, Do with) =>
        _agents.GetValue(game, _ => [])[0] = ((IDecisionMaker[])typeof(Game).GetField("_agents", Hidden).GetValue(game))[0] = with;

    /// <summary>The next coin comes up as told.</summary>
    static void Toss(Game game, bool won)
    {
        while (game.Rng.Copy().Next(2) == 0 != won) game.Rng.Next();
    }

    static List<CastSpell> Ways(Game game, ObjectId card, string mana, PlayerId? by = null)
    {
        Pool(game, mana, by);
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).OfType<CastSpell>().Where(x => x.Card == card).ToList();
    }

    /// <summary>Casts a card from wherever it is with just this mana in the pool, all of which goes into it.</summary>
    static ObjectId Spend(Game game, ObjectId card, string mana, bool settle = true)
    {
        game.Take(Ways(game, card, mana).First(), P0);
        Assert.Equal(0, Left(game));
        if (settle) Settle(game);
        return card;
    }

    /// <summary>The mana in a pool, "BBG" or "CC".</summary>
    static string Pooled(Game game, PlayerId? of = null)
    {
        var pool = game.State.Player(of ?? P0).Pool;
        return string.Concat(Colors.All.Select(x => string.Concat(Enumerable.Repeat(ManaCost.Symbol(x), pool.Of(x))))) + new string('C', pool.Colorless);
    }

    /// <summary>Makes mana of an untapped source, nothing using the stack: what is in the pool then, or null if it can't.</summary>
    static string Makes(Game game, ObjectId source, Color? color = null, string text = "add")
    {
        game.Emit(new Untapped(source));
        Pool(game, "");
        game.TapsForManaByHand = [P0];
        game.Emit(new PriorityGiven(P0));
        var actions = game.LegalActions(P0);
        var action = actions.OfType<TapForMana>().FirstOrDefault(x => x.Source == source && x.Color == color)
            ?? (LegalAction)actions.OfType<ActivateAbility>().FirstOrDefault(x => x.Source == source && x.Text.Contains(text, StringComparison.OrdinalIgnoreCase));
        if (action is ActivateAbility { Text: var words } && color is { } wanted)
            Answers(game, new Do(says: words.Contains(" color", StringComparison.OrdinalIgnoreCase) ? wanted.ToString() : $"{{{ManaCost.Symbol(wanted)}}}"));
        if (action is not null)
            game.Take(action, P0);
        game.TapsForManaByHand = [];
        if (action is null)
            return null;
        Assert.Empty(game.State.Stack);
        Assert.True(Tapped(game, source));
        return Pooled(game);
    }

    /// <summary>Whether what is untapped pays for this card, with nothing in the pool.</summary>
    static bool Affords(Game game, CardDefinition card)
    {
        var id = Hold(game, card);
        var can = Castable(game, id, "");
        game.MoveToZone(id, Zone.Exile);
        return can;
    }

    /// <summary>A player's untap step, as the game does it.</summary>
    static void UntapStep(Game game, PlayerId player)
    {
        Next(game, player, Step.Untap);
        Combat(game, Step.Untap, []);
    }

    /// <summary>Who attacks when each player would rather stay at home.</summary>
    static ObjectId[] Forced(Game game)
    {
        Combat(game, Step.BeginCombat, []);
        Combat(game, Step.DeclareAttackers, []);
        ObjectId[] all = [.. game.State.Battlefield.Where(x => x.Attacking).Select(x => x.Id)];
        game.Emit(new CombatEnded());
        return all;
    }

    // ---- "until end of turn" given to lands, cards in a graveyard and exiled cards ----

    [Fact]
    public void Navigators_Compass_gives_a_land_of_its_controller_a_basic_land_type_beside_its_own()
    {
        var game = Start(new Do("Ice Floe|Azorius Guildgate", says: "Swamp"));
        var theirs = Put(game, "Ice Floe", P1);
        var it = Play(game, "Navigator's Compass", "{1}");
        var land = Put(game, "Azorius Guildgate");
        Assert.Equal((23, "UW"), (Life(game), TapsFor(game, land)));
        Pay(game, it, "{T}");
        Assert.Equal(("BUW", "Colorless Land Gate Swamp", "Colorless Land"), (TapsFor(game, land), Looks(game, land), Looks(game, theirs)));
        Next(game, P1);
        Assert.Equal(("UW", "Colorless Land Gate"), (TapsFor(game, land), Looks(game, land)));
    }

    [Theory]
    [InlineData(4, true)]
    [InlineData(3, false)]
    public void The_Grim_Captains_Locker_lets_creature_cards_escape_over_four_others(int others, bool can)
    {
        var game = Start();
        var it = Play(game, "The Grim Captain's Locker", "{3}{B}");
        var top = Top(game, Relic("Sunk"));
        Pay(game, it, "{T}", "surveil");
        Assert.Equal(Zone.Graveyard, In(game, top));
        game.Untap(it);
        var ghoul = Bury(game, Creature("Ghoul", cost: "{7}{U}"));
        var theirs = Bury(game, Creature("Theirs"), P1);
        ObjectId[] rest = [top, .. Enumerable.Range(1, others - 1).Select(_ => Bury(game, Rite()))];
        Assert.Empty(Ways(game, ghoul, "{3}{B}"));
        Pay(game, it, "{T}", "creature card");
        Assert.Equal((can ? 1 : 0, 0, 0, 0), (Ways(game, ghoul, "{3}{B}").Count, Ways(game, ghoul, "{4}").Count, Ways(game, rest[1], "{3}{B}").Count, Ways(game, theirs, "{3}{B}").Count));
        if (!can) return;
        Spend(game, ghoul, "{3}{B}");
        Assert.Equal(Zone.Battlefield, In(game, ghoul));
        Assert.All(rest, x => Assert.Equal(Zone.Exile, In(game, x)));
    }

    [Fact]
    public void The_Grim_Captains_Locker_opens_this_turn_for_what_lies_there_already()
    {
        var game = Start();
        var it = Put(game, "The Grim Captain's Locker");
        var ghoul = Bury(game, Creature("Ghoul"));
        for (var i = 0; i < 6; i++) Bury(game, Rite());
        Pay(game, it, "{T}", "creature card");
        var late = Bury(game, Creature("Late"));
        Assert.Equal((1, 0), (Ways(game, ghoul, "{3}{B}").Count, Ways(game, late, "{3}{B}").Count));
        Round(game);
        Assert.Empty(Ways(game, ghoul, "{3}{B}"));
    }

    [Theory]
    [InlineData(0, 17)]
    [InlineData(2, 19)]
    public void Herd_Heirloom_lends_trample_and_a_card_to_what_had_power_four(int weaker, int life)
    {
        var game = Start(new Do("Small|Big"));
        var it = Play(game, "Herd Heirloom", "{1}{G}");
        Assert.All(new[] { "{W}", "{U}", "{B}", "{R}", "{G}", "{1}" }, x => Assert.True(Affords(game, Creature("Cub", cost: x))));
        Assert.Equal((false, false), (Affords(game, Relic()), Affords(game, Creature("Big Cub", cost: "{2}"))));
        var hand = Hand(game);
        var small = Mine(game, "Small", 3);
        var big = Mine(game, "Big", 4, 4);
        var chump = Foe(game, "Chump", 1, 1);
        Pay(game, it, "{T}", "trample");
        Assert.Equal((true, false), (Has(game, big, "Trample"), Has(game, small, "Trample")));
        if (weaker > 0) Count(game, big, "-1/-1", weaker);
        Fight(game, [big], (chump, big));
        Assert.Equal((life, hand + 1), (Life(game, P1), Hand(game)));
        Round(game);
        Fight(game, [big]);
        Assert.Equal((false, hand + 1), (Has(game, big, "Trample"), Hand(game)));
    }

    [Fact]
    public void Kaylas_Music_Box_hides_cards_and_plays_its_controllers_own()
    {
        var game = Start();
        var it = Play(game, "Kayla's Music Box", "{2}");
        var mine = Top(game, Creature("Melody"));
        Pay(game, it, "{W}{T}", "top card");
        Assert.Equal((Zone.Exile, true, true, false), (In(game, mine), game.State.Object(mine).FaceDown, Known(game, mine), Known(game, mine, P1)));
        game.Emit(new ControlChanged(it, P1));
        var theirs = Top(game, Creature("Discord"), P1);
        game.Untap(it);
        Pay(game, it, "{W}{T}", "top card", P1);
        Assert.Equal((Zone.Exile, false), (In(game, theirs), Known(game, theirs)));
        game.Emit(new ControlChanged(it, P0));
        game.Untap(it);
        Assert.False(CanCast(game, mine));
        Pay(game, it, "{T}", "you may play");
        Assert.Equal((true, false), (CanCast(game, mine), CanCast(game, theirs)));
        Round(game);
        Assert.False(CanCast(game, mine));
        Pay(game, it, "{T}", "you may play");
        Spend(game, mine, "{1}{G}");
        Assert.Equal(Zone.Battlefield, In(game, mine));
    }

    // ---- X counted ----

    [Theory]
    [InlineData(0, false, "3/3")]
    [InlineData(2, false, "5/5")]
    [InlineData(2, true, "5/5")]
    public void Auriok_Bladewarden_lends_its_power_even_when_it_is_gone(int counters, bool gone, string looks)
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Auriok Bladewarden", "{1}{W}");
        var mine = Mine(game);
        if (counters > 0) Count(game, it, "+1/+1", counters);
        Pay(game, it, "{T}", settle: false);
        if (gone) game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal(looks, PT(game, mine));
        if (!gone) Count(game, it, "+1/+1", 3);
        Assert.Equal(looks, PT(game, mine));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Fact]
    public void Harabaz_Druid_makes_a_mana_for_each_ally_of_its_controller()
    {
        var game = Start();
        var it = Play(game, "Harabaz Druid", "{1}{G}");
        Assert.Equal("U", Makes(game, it, Color.Blue));
        Mine(game, "Friend", type: "Ally");
        Mine(game);
        Foe(game, type: "Ally");
        Assert.Equal(("BGRUW", "RR"), (TapsFor(game, it), Makes(game, it, Color.Red)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Elvish_Branchbender_wakes_a_forest_as_big_as_its_controllers_elves(int whose)
    {
        var game = Start(new Do("Island|Forest"));
        Put(game, "Island", P1);
        var it = Play(game, "Elvish Branchbender", "{2}{G}");
        var forest = Put(game, "Forest", new PlayerId(whose));
        Mine(game, type: "Elf");
        Foe(game, type: "Elf");
        Pay(game, it, "{T}");
        Assert.Equal(("2/2 Colorless Creature Land Forest Treefolk", "G"), (Looks(game, forest), TapsFor(game, forest)));
        Mine(game, type: "Elf");
        Assert.Equal("2/2", PT(game, forest));
        Next(game, P1);
        Assert.Equal("Colorless Land Forest", Looks(game, forest));
    }

    [Fact]
    public void Krenko_Mob_Boss_doubles_the_goblins_of_his_controller()
    {
        var game = Start();
        var it = Play(game, "Krenko, Mob Boss", "{2}{R}{R}");
        Foe(game, type: "Goblin");
        Mine(game);
        foreach (var made in new[] { 1, 3, 7 })
        {
            Pay(game, it, "{T}");
            Assert.Equal(made, Tokens(game).Count);
            game.Untap(it);
        }
        Assert.All(Tokens(game), x => Assert.Equal("1/1 Red Creature Goblin", Looks(game, x.Id)));
        Assert.Empty(Tokens(game, P1));
    }

    [Fact]
    public void Silvergill_Douser_counts_merfolk_and_faeries_once_each()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Silvergill Douser", "{1}{U}");
        Mine(game, type: "Faerie");
        Put(game, Creature("Both") with { Subtypes = ["Merfolk", "Faerie"] }, P0);
        Mine(game);
        Foe(game, "Theirs", type: "Merfolk");
        var foe = Foe(game, power: 5, toughness: 5);
        Pay(game, it, "{T}");
        Mine(game, type: "Merfolk");
        Assert.Equal("2/5", PT(game, foe));
        Next(game, P1);
        Assert.Equal("5/5", PT(game, foe));
    }

    [Fact]
    public void Wirewood_Channeler_makes_a_mana_for_each_elf_there_is()
    {
        var game = Start();
        var it = Play(game, "Wirewood Channeler", "{3}{G}");
        Mine(game, type: "Elf");
        Foe(game, type: "Elf");
        Foe(game);
        Assert.Equal(("BGRUW", "BBB"), (TapsFor(game, it), Makes(game, it, Color.Black)));
    }

    [Fact]
    public void Sparksmith_burns_a_creature_and_its_controller_for_each_goblin()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Sparksmith", "{1}{R}");
        Foe(game, "Other", type: "Goblin");
        var foe = Foe(game, toughness: 5);
        Pay(game, it, "{T}");
        Assert.Equal((2, "18:20"), (Damage(game, foe), Lives(game)));
        game.Untap(it);
        Pay(game, it, "{T}", settle: false);
        game.MoveToZone(foe, Zone.Hand);
        Settle(game);
        Assert.Equal("18:20", Lives(game));
    }

    [Fact]
    public void Battlefield_Medic_prevents_as_much_as_there_are_clerics()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Battlefield Medic", "{1}{W}");
        var mine = Mine(game, toughness: 9);
        var foe = Foe(game, type: "Cleric");
        Pay(game, it, "{T}");
        Foe(game, type: "Cleric");
        Hit(game, foe, mine, 1);
        Hit(game, foe, mine, 3);
        Assert.Equal(2, Damage(game, mine));
        game.Untap(it);
        Pay(game, it, "{T}");
        Next(game, P1);
        Hit(game, foe, mine, 3);
        Assert.Equal(3, Damage(game, mine));
    }

    [Fact]
    public void Timberwatch_Elf_counts_every_elf_as_it_resolves()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Timberwatch Elf", "{2}{G}");
        var mine = Mine(game);
        Foe(game, type: "Elf");
        Pay(game, it, "{T}", settle: false);
        Mine(game, "Third", type: "Elf");
        Settle(game);
        Assert.Equal("5/5", PT(game, mine));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Grindclock_mills_by_its_counters_even_when_it_is_gone(bool gone)
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Grindclock", "{2}");
        for (var i = 0; i < 3; i++)
        {
            Pay(game, it, "{T}", "put a charge counter");
            game.Untap(it);
        }
        Assert.Equal(3, Counters(game, it, "charge"));
        Pay(game, it, "{T}", "mills", settle: false);
        if (gone) game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal((40, 37), (Library(game), Library(game, P1)));
    }

    [Fact]
    public void Bloodthirsty_Ogre_shrinks_by_its_devotion_beside_a_demon()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Bloodthirsty Ogre", "{2}{B}");
        var foe = Foe(game, power: 5, toughness: 5);
        for (var i = 0; i < 2; i++)
        {
            Pay(game, it, "{T}", "devotion counter on");
            game.Untap(it);
        }
        Assert.Equal(2, Counters(game, it, "devotion"));
        Foe(game, "Theirs", type: "Demon");
        Assert.False(Offered(game, it, "", "-x/-x"));
        Mine(game, type: "Demon");
        Pay(game, it, "{T}", "-x/-x");
        Assert.Equal("3/3", PT(game, foe));
        Next(game, P1);
        Assert.Equal("5/5", PT(game, foe));
    }

    [Fact]
    public void Deathbloom_Ritualist_makes_a_mana_for_each_creature_card_in_the_graveyard()
    {
        var game = Start();
        var it = Play(game, "Deathbloom Ritualist", "{3}{B}{G}");
        Assert.Equal("", Makes(game, it, Color.White) ?? "");
        Bury(game, Creature("One"));
        Bury(game, Creature("Two"));
        Bury(game, Rite());
        Bury(game, Creature("Theirs"), P1);
        Assert.Equal("WW", Makes(game, it, Color.White));
    }

    [Theory]
    [InlineData("scry", 0, 20, 2)]
    [InlineData("damage", 3, 20, 0)]
    [InlineData("life", 0, 23, 0)]
    public void Gnostro_counts_the_spells_his_controller_has_cast_this_turn(string mode, int damage, int life, int down)
    {
        var game = Start(new Do("Foe", says: mode));
        var it = Play(game, "Gnostro, Voice of the Crags", "{1}{U}{R}{W}");
        Cast(game, Relic());
        Cast(game, Relic());
        Cast(game, Relic() with { Keywords = ["Flash"] }, P1);
        var foe = Foe(game, toughness: 5);
        var deck = Deck(game, Relic("A"), Relic("B"), Relic("C"), Relic("D"));
        Pay(game, it, "{T}");
        Assert.Equal((damage, life, down == 0 ? "A" : "D"), (Damage(game, foe), Life(game), OnTop(game)));
        Assert.Equal(down == 0 ? 0 : 3, game.P0().Library.TakeLast(3).Count(deck.Contains));
    }

    [Fact]
    public void Accomplished_Alchemist_makes_the_life_gained_this_turn_into_mana()
    {
        var game = Start();
        var it = Play(game, "Accomplished Alchemist", "{3}{G}");
        Assert.Equal(("BGRUW", false), (TapsFor(game, it), Affords(game, Relic(cost: "{2}"))));
        Gain(game, 2);
        Gain(game, 1);
        Gain(game, -3);
        Gain(game, 5, P1);
        Assert.Equal((true, true, false), (Affords(game, Creature("Blue", cost: "{U}{U}{U}")), Affords(game, Creature("Red", cost: "{R}")), Affords(game, Relic(cost: "{4}"))));
        Spend(game, Hold(game, Creature("Green", cost: "{G}{G}{G}")), "");
        Assert.Equal((true, 1), (Tapped(game, it), On(game, "Green")));
        Round(game);
        Assert.False(Affords(game, Relic(cost: "{2}")));
    }

    [Theory]
    [InlineData("Will, Scion of Peace", "{1}{W}{U}", 1, "{4}{W}", "{4}{U}", "{4}{B}", "Vigilance")]
    [InlineData("Rowan, Scion of War", "{1}{B}{R}", -1, "{4}{B}", "{4}{R}", "{4}{W}", "Menace")]
    public void Will_and_Rowan_make_spells_of_their_colors_cheaper_by_the_life_gained_or_lost(string name, string cost, int way, string first, string second, string other, string keyword)
    {
        var game = Start();
        var it = Play(game, name, cost);
        Assert.True(Has(game, it, keyword));
        Gain(game, 3 * way);
        Gain(game, -4 * way);
        Gain(game, 2 * way, P1);
        OnlyAsASorcery(game, it, "");
        Pay(game, it, "{T}");
        Gain(game, 1 * way);
        ObjectId[] held = [.. new[] { first, second, other }.Select((x, i) => Hold(game, Creature("Held" + i, cost: x)))];
        string Colored(string x) => x[^3..];
        Assert.Equal((false, true, true, false, true), (Castable(game, held[0], Colored(first)), Castable(game, held[0], "{1}" + Colored(first)), Castable(game, held[1], "{1}" + Colored(second)),
            Castable(game, held[2], "{3}" + Colored(other)), Castable(game, held[2], other)));
        Spend(game, held[0], "{1}" + Colored(first));
        Spend(game, held[1], "{1}" + Colored(second));
        var wide = Hold(game, Creature("Wide", cost: "{1}" + Colored(first) + Colored(first)));
        Assert.Equal((false, true), (Castable(game, wide, Colored(first)), Castable(game, wide, Colored(first) + Colored(first))));
        var late = Hold(game, Creature("Late", cost: first));
        Round(game);
        Assert.Equal((false, true), (Castable(game, late, "{1}" + Colored(first)), Castable(game, late, first)));
    }

    [Fact]
    public void Arbor_Adherent_makes_mana_by_the_greatest_toughness_beside_it()
    {
        var game = Start();
        var it = Play(game, "Arbor Adherent", "{3}{G}");
        Assert.Equal(("BGRUW", false), (TapsFor(game, it), Affords(game, Relic(cost: "{2}"))));
        Mine(game, toughness: 3);
        Mine(game, power: 7, toughness: 1);
        Foe(game, toughness: 6);
        Assert.Equal((true, false), (Affords(game, Creature("Red", cost: "{R}{R}{R}")), Affords(game, Relic(cost: "{4}"))));
        Spend(game, Hold(game, Creature("Blue", cost: "{U}{U}{U}")), "");
        Assert.Equal((true, 1), (Tapped(game, it), On(game, "Blue")));
    }

    [Fact]
    public void Sage_of_the_Maze_wakes_a_land_by_twice_the_gates()
    {
        var game = Start(new Do("Island|Forest"));
        Put(game, "Island", P1);
        var land = Put(game, "Forest");
        game.Emit(new Tapped(land));
        var it = Play(game, "Sage of the Maze", "{2}{G}");
        Assert.Equal((true, true, false), (Affords(game, Creature("Mixed", cost: "{U}{R}")), Affords(game, Creature("Same", cost: "{B}{B}")), Affords(game, Relic(cost: "{3}"))));
        var gate = Enter(game, "Azorius Guildgate");
        game.Emit(new Untapped(gate));
        OnlyAsASorcery(game, it, "", "citizen");
        game.Emit(new Tapped(it));
        Pay(game, it, "", "untap this creature");
        Assert.Equal((false, true, false), (Tapped(game, it), Tapped(game, gate), Offered(game, it, "", "untap this creature")));
        game.Emit(new Untapped(gate));
        Pay(game, it, "{T}", "citizen");
        Assert.Equal(("2/2 Colorless Creature Land Citizen Forest", true), (Looks(game, land), Has(game, land, "Haste")));
        Next(game, P1);
        Assert.Equal("Colorless Land Forest", Looks(game, land));
        Next(game, P0);
        game.Emit(new Untapped(it));
        game.MoveToZone(gate, Zone.Hand);
        Pay(game, it, "{T}", "citizen");
        Assert.Equal(Zone.Graveyard, In(game, land));
    }

    // ---- looking ----

    [Fact]
    public void Orcish_Spy_looks_at_three_cards_of_a_library()
    {
        var game = Start(new Do("P1"));
        var deck = Deck(game, P1, Relic("A"), Relic("B"), Relic("C"), Relic("D"));
        var it = Play(game, "Orcish Spy", "{R}");
        Pay(game, it, "{T}");
        Assert.Equal("True,True,True,False", string.Join(",", deck.Select(x => Known(game, x))));
        Assert.Equal(deck, game.P1().Library.Take(4));
        Assert.False(Known(game, deck[0], P1));
    }

    [Fact]
    public void Glasses_of_Urza_look_at_a_hand()
    {
        var game = Start(new Do("P1"));
        ObjectId[] held = [Hold(game, Relic("A"), P1), Hold(game, Relic("B"), P1)];
        var it = Play(game, "Glasses of Urza", "{1}");
        Assert.DoesNotContain(held, x => Known(game, x));
        Pay(game, it, "{T}");
        var late = Hold(game, Relic("C"), P1);
        Assert.Equal((true, true, false), (Known(game, held[0]), Known(game, held[1]), Known(game, late)));
    }

    // ---- each player, each creature ----

    [Fact]
    public void Stern_Judge_fines_each_player_for_their_own_swamps()
    {
        var game = Start();
        var it = Play(game, "Stern Judge", "{2}{W}");
        Put(game, "Swamp");
        for (var i = 0; i < 3; i++) Put(game, "Swamp", P1);
        Put(game, "Plains", P1);
        Pay(game, it, "{T}");
        Assert.Equal("19:17", Lives(game));
    }

    [Fact]
    public void Shepherd_of_Rot_drains_each_player_for_every_zombie()
    {
        var game = Start();
        var it = Play(game, "Shepherd of Rot", "{1}{B}");
        Foe(game, type: "Zombie");
        Foe(game);
        Mine(game, type: "Zombie");
        Pay(game, it, "{T}");
        Assert.Equal("17:17", Lives(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Goblin_Diplomats_send_every_creature_to_the_attack_even_one_that_comes_later(bool mine)
    {
        var game = Start();
        var it = Play(game, "Goblin Diplomats", "{1}{R}");
        ObjectId[] all = [Mine(game), Foe(game)];
        if (!mine) Next(game, P1);
        Pay(game, it, "{T}");
        var late = mine ? Mine(game, "Late") : Foe(game, "Late");
        Assert.Equal([all[mine ? 0 : 1], late], Forced(game));
        Round(game);
        Assert.Empty(Forced(game));
    }

    [Fact]
    public void Courtly_Provocateur_makes_a_creature_attack()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Courtly Provocateur", "{2}{U}");
        Foe(game, "Other");
        var foe = Foe(game);
        Next(game, P1);
        Pay(game, it, "{T}", "attacks");
        Assert.Equal([foe], Forced(game));
    }

    [Fact]
    public void Courtly_Provocateur_makes_a_creature_block()
    {
        var game = Start(new Do("Foe"));
        var it = Put(game, "Courtly Provocateur");
        var mine = Mine(game);
        var other = Foe(game, "Other", toughness: 9);
        var foe = Foe(game, toughness: 9);
        Pay(game, it, "{T}", "blocks");
        Fight(game, [mine]);
        Assert.Equal((2, 0, 20), (Damage(game, foe), Damage(game, other), Life(game, P1)));
    }

    // ---- a card of the graveyard, tapping and untapping ----

    [Fact]
    public void Zul_Ashur_raises_a_zombie_card_for_its_cost_this_turn()
    {
        var game = Start(new Do("Theirs|Man|Ghoul"));
        var it = Play(game, "Zul Ashur, Lich Lord", "{1}{B}");
        var ghoul = Bury(game, Creature("Ghoul", type: "Zombie", cost: "{2}{B}"));
        var man = Bury(game, Creature("Man", cost: "{2}{B}"));
        var theirs = Bury(game, Creature("Theirs", type: "Zombie", cost: "{2}{B}"), P1);
        Pay(game, it, "{T}");
        Assert.Equal((0, 0, 0, 1), (Ways(game, man, "{2}{B}").Count, Ways(game, theirs, "{2}{B}").Count, Ways(game, ghoul, "{1}{B}").Count, Ways(game, ghoul, "{2}{B}").Count));
        Round(game);
        Assert.Empty(Ways(game, ghoul, "{2}{B}"));
        Pay(game, it, "{T}");
        Spend(game, ghoul, "{2}{B}");
        Assert.Equal(Zone.Battlefield, In(game, ghoul));
    }

    [Theory]
    [InlineData(true, 18, Zone.Graveyard)]
    [InlineData(false, 20, Zone.Battlefield)]
    public void Zul_Ashur_is_warded_by_two_life(bool pays, int life, Zone zone)
    {
        var game = Start(second: new Do("Zul Ashur, Lich Lord", yes: pays));
        var it = Put(game, "Zul Ashur, Lich Lord");
        Cast(game, "Lightning Bolt", P1);
        Assert.Equal((life, zone), (Life(game, P1), In(game, it)));
    }

    [Theory]
    [InlineData("Hyperion Blacksmith", "{1}{R}{R}", false, "Tap ", true, true)]
    [InlineData("Hyperion Blacksmith", "{1}{R}{R}", true, "Untap", true, false)]
    [InlineData("Hyperion Blacksmith", "{1}{R}{R}", false, "Tap ", false, false)]
    [InlineData("Fatestitcher", "{3}{U}", false, "Tap ", true, true)]
    [InlineData("Fatestitcher", "{3}{U}", true, "Untap", true, false)]
    [InlineData("Fatestitcher", "{3}{U}", true, "Untap", false, true)]
    public void Hyperion_Blacksmith_and_Fatestitcher_tap_or_untap(string name, string cost, bool tapped, string says, bool yes, bool after)
    {
        var game = Start(new Do(name == "Fatestitcher" ? "Fatestitcher|Gear" : "Mine|Foe|Gear", says: says, yes: yes));
        var it = Play(game, name, cost);
        Put(game, Relic("Mine"), P0);
        Foe(game);
        var gear = Put(game, Relic("Gear"), P1);
        if (tapped) game.Emit(new Tapped(gear));
        Pay(game, it, "{T}");
        Assert.Equal((after, true), (Tapped(game, gear), Tapped(game, it)));
    }

    [Fact]
    public void Fatestitcher_is_unearthed_for_a_turn()
    {
        var game = Start();
        var it = Bury(game, Named("Fatestitcher"));
        OnlyAsASorcery(game, it, "{U}", "unearth");
        Pay(game, it, "{U}", "unearth");
        Assert.Equal((Zone.Battlefield, true), (In(game, it), Has(game, it, "Haste")));
        Begin(game, Step.End);
        Assert.Equal(Zone.Exile, In(game, it));
    }

    // ---- damage prevented ----

    [Fact]
    public void Abuna_Acolyte_prevents_one_or_two_damage()
    {
        var game = Start(new Do("Mine|Golem"));
        var it = Play(game, "Abuna Acolyte", "{1}{W}");
        var mine = Mine(game, toughness: 9);
        var golem = Put(game, Creature("Golem", 2, 9) with { Types = ["Artifact", "Creature"] }, P0);
        var foe = Foe(game);
        Pay(game, it, "{T}", "1 damage");
        game.Untap(it);
        Pay(game, it, "{T}", "2 damage");
        Hit(game, foe, mine, 3);
        Hit(game, foe, golem, 1);
        Hit(game, foe, golem, 3);
        Assert.Equal((2, 2), (Damage(game, mine), Damage(game, golem)));
        Answers(game, new Do("P0"));
        game.Untap(it);
        Pay(game, it, "{T}", "1 damage");
        Hit(game, foe, P0, 3);
        Assert.Equal(18, Life(game));
    }

    [Fact]
    public void Reinforced_Bulwark_prevents_one_damage_to_its_controller()
    {
        var game = Start();
        var it = Play(game, "Reinforced Bulwark", "{3}");
        var foe = Foe(game);
        Assert.True(Has(game, it, "Defender"));
        Pay(game, it, "{T}");
        Hit(game, foe, it, 1);
        Hit(game, foe, P1, 1);
        Hit(game, foe, P0, 3);
        Hit(game, foe, P0, 1);
        Assert.Equal((1, "17:19"), (Damage(game, it), Lives(game)));
    }

    [Fact]
    public void Kitsune_Palliator_shields_every_creature_and_player_of_the_moment()
    {
        var game = Start();
        var it = Play(game, "Kitsune Palliator", "{2}{W}");
        ObjectId[] all = [Mine(game, toughness: 9), Foe(game, toughness: 9)];
        Pay(game, it, "{T}");
        var late = Mine(game, "Late", toughness: 9);
        foreach (var id in all.Append(late)) Hit(game, all[1], id, 2);
        foreach (var player in new[] { P0, P1 }) Hit(game, all[1], player, 2);
        Hit(game, all[1], all[0], 1);
        Assert.Equal((2, 1, 2, "19:19"), (Damage(game, all[0]), Damage(game, all[1]), Damage(game, late), Lives(game)));
    }

    [Fact]
    public void Kitsune_Healer_shields_a_legendary_creature_from_everything()
    {
        var game = Start(new Do("Mine|Hero"));
        var it = Play(game, "Kitsune Healer", "{3}{W}");
        var mine = Mine(game, toughness: 9);
        var hero = Put(game, Creature("Hero", 2, 9) with { Supertypes = ["Legendary"] }, P0);
        var foe = Foe(game);
        Pay(game, it, "{T}", "1 damage");
        game.Untap(it);
        Pay(game, it, "{T}", "all damage");
        Hit(game, foe, mine, 3);
        Hit(game, foe, hero, 3);
        Hit(game, foe, hero, 4);
        Assert.Equal((2, 0), (Damage(game, mine), Damage(game, hero)));
        Next(game, P1);
        Hit(game, foe, hero, 4);
        Assert.Equal(4, Damage(game, hero));
    }

    // ---- base power and toughness, keywords for a turn ----

    [Theory]
    [InlineData("power", "2/6")]
    [InlineData("toughness", "6/2")]
    public void Vhati_il_Dal_makes_a_base_power_or_toughness_one(string says, string looks)
    {
        var game = Start(new Do("Foe", says: says));
        var it = Play(game, "Vhati il-Dal", "{2}{B}{G}");
        var foe = Foe(game, power: 5, toughness: 5);
        Count(game, foe, "+1/+1", 1);
        Pay(game, it, "{T}");
        Assert.Equal(looks, PT(game, foe));
        Next(game, P1);
        Assert.Equal("6/6", PT(game, foe));
    }

    [Fact]
    public void Singing_Tree_charms_an_attacker()
    {
        var game = Start(new Do("Idle|Foe"));
        var it = Play(game, "Singing Tree", "{3}{G}");
        var idle = Foe(game, "Idle");
        var foe = Foe(game, power: 5, toughness: 5);
        Next(game, P1);
        Assert.False(Offered(game, it));
        Attack(game, foe);
        Pay(game, it, "{T}");
        Assert.Equal(("0/5", "2/2"), (PT(game, foe), PT(game, idle)));
        Count(game, foe, "+1/+1", 1);
        Assert.Equal("1/6", PT(game, foe));
        Next(game, P0);
        Assert.Equal("6/6", PT(game, foe));
    }

    [Fact]
    public void Island_of_Wak_Wak_weakens_a_flier_and_is_no_island()
    {
        var game = Start(new Do("Ground|Flier"));
        var it = PlayLand(game, "Island of Wak-Wak");
        Assert.Equal(("Colorless Land", ""), (Looks(game, it), TapsFor(game, it)));
        var ground = Foe(game, "Ground");
        var flier = Put(game, Creature("Flier", 4, 4) with { Keywords = ["Flying"] }, P1);
        Count(game, flier, "+1/+1", 1);
        Pay(game, it, "{T}");
        Assert.Equal(("1/5", "2/2"), (PT(game, flier), PT(game, ground)));
        Next(game, P1);
        Assert.Equal("5/5", PT(game, flier));
    }

    [Fact]
    public void Serendib_Sorcerer_makes_another_creature_zero_two()
    {
        var game = Start(new Do("Serendib Sorcerer|Foe"));
        var it = Play(game, "Serendib Sorcerer", "{1}{U}{U}");
        Assert.False(Offered(game, it));
        var foe = Foe(game, power: 5, toughness: 5);
        Pay(game, it, "{T}");
        Assert.Equal(("0/2", "1/1"), (PT(game, foe), PT(game, it)));
        Next(game, P1);
        Assert.Equal("5/5", PT(game, foe));
    }

    [Theory]
    [InlineData("flying", "FirstStrike,Trample,Reach")]
    [InlineData("first", "Flying,Trample,Reach")]
    [InlineData("trample", "Flying,FirstStrike,Reach")]
    public void Walking_Sponge_soaks_up_one_ability_of_its_controllers_choice(string says, string left)
    {
        var game = Start(new Do("Foe", says: says));
        var it = Play(game, "Walking Sponge", "{1}{U}");
        var foe = Put(game, Creature("Foe") with { Keywords = ["Flying", "FirstStrike", "Trample", "Reach"] }, P1);
        Pay(game, it, "{T}");
        string[] all = ["Flying", "FirstStrike", "Trample", "Reach"];
        Assert.Equal(left, Words(game, foe, all));
        Next(game, P1);
        Assert.Equal("Flying,FirstStrike,Trample,Reach", Words(game, foe, all));
    }

    [Fact]
    public void Crashing_Drawbridge_hastens_the_creatures_there_are()
    {
        var game = Start();
        var it = Play(game, "Crashing Drawbridge", "{2}");
        var mine = Mine(game);
        var foe = Foe(game);
        Pay(game, it, "{T}");
        var late = Mine(game, "Late");
        Assert.Equal((true, true, true, false, false), (Has(game, it, "Defender"), Has(game, it, "Haste"), Has(game, mine, "Haste"), Has(game, foe, "Haste"), Has(game, late, "Haste")));
        Next(game, P1);
        Assert.False(Has(game, mine, "Haste"));
    }

    [Theory]
    [InlineData("Raccoon Rallier", "{1}{R}", "", "Theirs")]
    [InlineData("Hotfoot Gnome", "{2}{R}", "Haste", "Hotfoot Gnome")]
    [InlineData("Akki Drillmaster", "{2}{R}", "", null)]
    [InlineData("Bloodthorn Taunter", "{1}{R}", "Haste", "Weak")]
    public void Raccoon_Rallier_Hotfoot_Gnome_Akki_Drillmaster_and_Bloodthorn_Taunter_hasten_a_creature(string name, string cost, string own, string barred)
    {
        var game = Start(new Do($"{barred}|Target"));
        var it = Play(game, name, cost);
        Assert.Equal(own, Words(game, it, "Haste"));
        if (barred == "Theirs") Foe(game, barred);
        if (barred == "Weak") Mine(game, barred, 4);
        var target = Mine(game, "Target", 5);
        if (name == "Raccoon Rallier") OnlyAsASorcery(game, it, "");
        Pay(game, it, "{T}");
        Assert.True(Has(game, target, "Haste"));
        Assert.Equal(own == "" ? 1 : 2, game.State.Battlefield.Count(x => Has(game, x.Id, "Haste")));
        Next(game, P1);
        Assert.False(Has(game, target, "Haste"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Bloodthorn_Taunter_looks_at_the_power_again_but_not_afterwards(bool before)
    {
        var game = Start(new Do("Strong"));
        var it = Put(game, "Bloodthorn Taunter");
        var strong = Mine(game, "Strong", 5, 5);
        Pay(game, it, "{T}", settle: false);
        if (before) game.Emit(new CountersChanged(strong, "-1/-1", 1));
        Settle(game);
        if (!before) Count(game, strong, "-1/-1", 1);
        Assert.Equal(!before, Has(game, strong, "Haste"));
    }

    [Theory]
    [InlineData("{1}{B}", "{B}")]
    [InlineData("{1}{R}", "{R}")]
    public void Sootstoke_Kindler_hastens_a_black_or_red_creature(string pays, string color)
    {
        var game = Start(new Do("Green|Target"));
        var it = Hold(game, Named("Sootstoke Kindler"));
        Assert.False(Castable(game, it, "{1}{G}"));
        Spend(game, it, pays);
        Assert.True(Has(game, it, "Haste"));
        var green = Foe(game, "Green");
        var target = Mine(game, "Target", cost: color);
        Pay(game, it, "{T}");
        Assert.Equal((true, false), (Has(game, target, "Haste"), Has(game, green, "Haste")));
        Next(game, P1);
        Assert.False(Has(game, target, "Haste"));
    }

    [Fact]
    public void Gnarlroot_Trapper_makes_mana_for_elves_and_poisons_an_attacking_one()
    {
        var game = Start(new Do("Idle|Man|Theirs|Elf"));
        var it = Play(game, "Gnarlroot Trapper", "{B}");
        Assert.Equal((false, false), (Affords(game, Creature("Cub", cost: "{G}")), Affords(game, Relic())));
        Spend(game, Hold(game, Creature("Idle", type: "Elf", cost: "{G}")), "");
        Assert.Equal((19, true, 1), (Life(game), Tapped(game, it), On(game, "Idle")));
        var elf = Mine(game, "Elf", 1, 1, "Elf");
        var man = Mine(game, "Man");
        var wall = Foe(game, toughness: 9);
        game.Untap(it);
        Assert.False(Offered(game, it, "", "deathtouch"));
        Combat(game, Step.BeginCombat, [elf, man]);
        Combat(game, Step.DeclareAttackers, [elf, man]);
        Pay(game, it, "{T}", "deathtouch");
        Assert.Equal((true, false), (Has(game, elf, "Deathtouch"), Has(game, man, "Deathtouch")));
        Combat(game, Step.DeclareBlockers, [elf, man], (wall, elf));
        Combat(game, Step.CombatDamage, [elf, man], (wall, elf));
        Assert.Equal(Zone.Graveyard, In(game, wall));
    }

    [Theory]
    [InlineData(3, "Graveyard,Graveyard,Graveyard,Battlefield,Battlefield")]
    [InlineData(9, "Graveyard,Graveyard,Graveyard,Graveyard,Graveyard")]
    public void Dralnu_gives_up_permanents_for_damage_to_him(int damage, string zones)
    {
        var game = Start(new Do("A|B|C|D|Dralnu, Lich Lord"));
        var it = Play(game, "Dralnu, Lich Lord", "{3}{U}{B}");
        ObjectId[] all = [.. new[] { "A", "B", "C", "D" }.Select(x => Put(game, Relic(x), P0)), it];
        var foe = Foe(game);
        Hit(game, foe, it, damage);
        Assert.Equal((zones, 0, Zone.Battlefield), (Zones(game, all), Damage(game, it), In(game, foe)));
    }

    [Fact]
    public void Dralnu_lets_an_instant_or_sorcery_card_flash_back_for_its_mana_cost()
    {
        var game = Start(new Do("Man|Theirs|Lightning Bolt|P1"));
        var it = Put(game, "Dralnu, Lich Lord");
        Bury(game, Creature("Man"));
        Bury(game, Rite("Theirs"), P1);
        var rite = Bury(game, Rite());
        var bolt = Bury(game, Named("Lightning Bolt"));
        Assert.Empty(Ways(game, bolt, "{R}"));
        Pay(game, it, "{T}");
        Assert.Equal((0, 0), (Ways(game, bolt, "{W}").Count, Ways(game, rite, "{1}").Count));
        Spend(game, bolt, "{R}");
        Assert.Equal(("20:17", Zone.Exile), (Lives(game), In(game, bolt)));
        game.Untap(it);
        Answers(game, new Do("Rite"));
        Pay(game, it, "{T}");
        Assert.Single(Ways(game, rite, "{1}"));
        Round(game);
        Assert.Empty(Ways(game, rite, "{1}"));
    }

    // ---- a team grows ----

    [Fact]
    public void Oakhame_Ranger_is_brought_back_after_two_humans_and_rallies_them()
    {
        var game = Start();
        var it = Hold(game, Named("Oakhame Ranger // Bring Back"));
        Assert.Empty(Ways(game, it, "{G}{G}{W}"));
        Pool(game, "{G}{G}{W}{W}");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == it && x.Alternative == Game.BackFaceCast), P0);
        Settle(game);
        Assert.Equal(Zone.Exile, In(game, it));
        Assert.Equal(["1/1 White Creature Human", "1/1 White Creature Human"], Tokens(game).Select(x => Looks(game, x.Id)));
        Spend(game, it, "{W}{W}{W}{W}");
        game.Emit(new SummoningSicknessCleared(P0));
        var foe = Foe(game);
        Pay(game, it, "{T}");
        var late = Mine(game, "Late");
        Assert.Equal(("3/3", "2/2", "2/2"), (PT(game, it), PT(game, foe), PT(game, late)));
        Assert.All(Tokens(game), x => Assert.Equal("2/2", PT(game, x.Id)));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, it));
    }

    [Theory]
    [InlineData("Faerie Noble", "{2}{G}", "1/2", "Faerie", false)]
    [InlineData("Sprite Noble", "{1}{U}{U}", "2/2", "Bear", true)]
    public void Faerie_Noble_and_Sprite_Noble_lead_others_of_their_kind(string name, string cost, string own, string type, bool flies)
    {
        var game = Start();
        var it = Play(game, name, cost);
        CardDefinition Kin(string called) => Creature(called, type: type) with { Keywords = flies ? ["Flying"] : [] };
        var kin = Put(game, Kin("Kin"), P0);
        var other = Mine(game);
        var foe = Put(game, Kin("Foe"), P1);
        Assert.Equal((own, "2/3", "2/2", "2/2", true), (PT(game, it), PT(game, kin), PT(game, other), PT(game, foe), Has(game, it, "Flying")));
        Pay(game, it, "{T}");
        var late = Put(game, Kin("Late"), P0);
        Assert.Equal((own, "3/3", "2/2", "2/2", "2/3"), (PT(game, it), PT(game, kin), PT(game, other), PT(game, foe), PT(game, late)));
        Next(game, P1);
        Assert.Equal("2/3", PT(game, kin));
    }

    [Fact]
    public void Pendelhaven_Elder_grows_what_is_one_one_just_then()
    {
        var game = Start();
        var it = Play(game, "Pendelhaven Elder", "{1}{G}");
        var small = Mine(game, "Small", 1, 1);
        var big = Mine(game);
        var shrunk = Mine(game, "Shrunk");
        Count(game, shrunk, "-1/-1", 1);
        var grown = Mine(game, "Grown", 1, 1);
        Count(game, grown, "+1/+1", 1);
        var foe = Foe(game, power: 1, toughness: 1);
        Pay(game, it, "{T}");
        var late = Mine(game, "Late", 1, 1);
        Assert.Equal("2/3,2/3,2/2,2/3,2/2,1/1,1/1", string.Join(",", new[] { it, small, big, shrunk, grown, foe, late }.Select(x => PT(game, x))));
        Next(game, P1);
        Assert.Equal("1/1", PT(game, small));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(0)]
    public void Canopy_Crawler_amplified_by_beasts_lends_its_counters(int beasts)
    {
        var game = Start(new Do("Mine|Beast"));
        for (var i = 0; i < beasts; i++) Hold(game, Creature("Beast", type: "Beast", cost: "{9}"));
        Hold(game, Creature("Other", cost: "{9}"));
        Hold(game, Creature("Theirs", type: "Beast", cost: "{9}"), P1);
        var it = Play(game, "Canopy Crawler", "{3}{G}");
        Assert.Equal((beasts, $"{2 + beasts}/{2 + beasts}"), (Counters(game, it), PT(game, it)));
        var mine = Mine(game);
        Pay(game, it, "{T}");
        Count(game, it, "+1/+1", 1);
        Assert.Equal($"{2 + beasts}/{2 + beasts}", PT(game, mine));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Fact]
    public void Anaba_Ancestor_helps_another_minotaur()
    {
        var game = Start(new Do("Anaba Ancestor|Mine|Bull"));
        var it = Play(game, "Anaba Ancestor", "{1}{R}");
        var mine = Mine(game);
        Assert.False(Offered(game, it));
        var bull = Foe(game, "Bull", type: "Minotaur");
        Pay(game, it, "{T}");
        Assert.Equal(("3/3", "1/1", "2/2"), (PT(game, bull), PT(game, it), PT(game, mine)));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, bull));
    }

    [Fact]
    public void Blood_Age_General_leads_the_spirits_that_are_attacking()
    {
        var game = Start();
        var it = Play(game, "Blood Age General", "{1}{R}");
        var spirit = Mine(game, "Spirit", type: "Spirit");
        var idle = Mine(game, "Idle", type: "Spirit");
        var bear = Mine(game);
        Combat(game, Step.BeginCombat, [spirit, bear]);
        Combat(game, Step.DeclareAttackers, [spirit, bear]);
        Pay(game, it, "{T}");
        game.Emit(new CombatEnded());
        Assert.Equal(("3/2", "2/2", "2/2"), (PT(game, spirit), PT(game, idle), PT(game, bear)));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, spirit));
    }

    [Fact]
    public void Flowstone_Embrace_is_tapped_by_its_own_controller()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, power: 1, toughness: 4);
        var it = Play(game, "Flowstone Embrace", "{1}{R}");
        Assert.Equal((foe, false), (game.State.Object(it).AttachedTo, Offered(game, it, by: P1)));
        Pay(game, it, "{T}");
        Assert.Equal(("3/2", false), (PT(game, foe), Tapped(game, foe)));
        game.Untap(it);
        Next(game, P1);
        Assert.Equal("1/4", PT(game, foe));
        Pay(game, it, "{T}");
        game.Untap(it);
        Pay(game, it, "{T}");
        Assert.Equal((Zone.Graveyard, Zone.Graveyard), (In(game, foe), In(game, it)));
    }

    [Fact]
    public void Skyshroud_Archer_shoots_at_fliers()
    {
        var game = Start(new Do("Ground|Flier"));
        var it = Play(game, "Skyshroud Archer", "{G}");
        Foe(game, "Ground");
        Assert.False(Offered(game, it));
        var flier = Put(game, Creature("Flier") with { Keywords = ["Flying"] }, P1);
        Pay(game, it, "{T}");
        Assert.Equal("1/1", PT(game, flier));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, flier));
    }

    [Theory]
    [InlineData("Attacker")]
    [InlineData("Blocker")]
    public void Angelic_Page_helps_an_attacker_or_a_blocker(string helped)
    {
        var game = Start(new Do("Idle|" + helped));
        var it = Play(game, "Angelic Page", "{1}{W}");
        Assert.True(Has(game, it, "Flying"));
        Mine(game, "Idle");
        var attacker = Mine(game, "Attacker");
        var blocker = Foe(game, "Blocker");
        Assert.False(Offered(game, it));
        Combat(game, Step.BeginCombat, [attacker]);
        Combat(game, Step.DeclareAttackers, [attacker]);
        Combat(game, Step.DeclareBlockers, [attacker], (blocker, attacker));
        Pay(game, it, "{T}");
        var target = helped == "Attacker" ? attacker : blocker;
        Assert.Equal("3/3", PT(game, target));
        Combat(game, Step.CombatDamage, [attacker], (blocker, attacker));
        Assert.Equal((Zone.Battlefield, 2), (In(game, target), Damage(game, target)));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, target));
    }

    [Fact]
    public void Boa_Constrictor_doubles_up_for_a_turn()
    {
        var game = Start();
        var it = Play(game, "Boa Constrictor", "{4}{G}");
        Assert.Equal("3/3", PT(game, it));
        Pay(game, it, "{T}");
        Assert.Equal("6/6", PT(game, it));
        Next(game, P1);
        Assert.Equal("3/3", PT(game, it));
    }

    [Fact]
    public void Agent_Phil_Coulson_strengthens_each_other_hero_of_his_controller()
    {
        var game = Start();
        var it = Play(game, "Agent Phil Coulson", "{1}{W}");
        ObjectId[] all = [it, Mine(game, "A", type: "Hero"), Mine(game, "B", type: "Hero"), Mine(game), Foe(game, type: "Hero")];
        Pay(game, it, "{T}");
        Assert.Equal(("0,1,1,0,0", true), (string.Join(",", all.Select(x => Counters(game, x))), Has(game, it, "Vigilance")));
    }

    // ---- what entered this turn, counters ----

    [Fact]
    public void Oran_Rief_grows_each_green_creature_that_entered_this_turn()
    {
        var game = Start();
        var old = Mine(game, "Old");
        Round(game);
        var it = PlayLand(game, "Oran-Rief, the Vastwood");
        Assert.Equal((true, "G"), (Tapped(game, it), TapsFor(game, it)));
        ObjectId[] all = [old, Mine(game), Foe(game), Mine(game, "Red", cost: "{R}")];
        Pay(game, it, "{T}", "counter");
        Assert.Equal("0,1,1,0", string.Join(",", all.Select(x => Counters(game, x))));
    }

    [Fact]
    public void Ruins_of_Oran_Rief_grow_a_colorless_creature_that_entered_this_turn()
    {
        var game = Start(new Do("Old|Green|New"));
        var old = Mine(game, "Old", cost: "{2}");
        Round(game);
        var it = PlayLand(game, "Ruins of Oran-Rief");
        Assert.Equal((true, "C"), (Tapped(game, it), TapsFor(game, it)));
        var green = Mine(game, "Green");
        Assert.False(Offered(game, it, "", "counter"));
        var made = Foe(game, "New", cost: "{2}");
        Pay(game, it, "{T}", "counter");
        Assert.Equal((1, 0, 0), (Counters(game, made), Counters(game, green), Counters(game, old)));
    }

    [Theory]
    [InlineData(true, Zone.Graveyard, 1)]
    [InlineData(false, Zone.Battlefield, 1)]
    [InlineData(true, Zone.Graveyard, 0)]
    public void Cathedral_Acolyte_marks_a_newcomer_and_wards_what_has_counters(bool pays, Zone zone, int counters)
    {
        var game = Start(new Do("Old|New"), new Do("New", yes: pays));
        var old = Mine(game, "Old");
        Round(game);
        var it = Play(game, "Cathedral Acolyte", "{1}{G}");
        var made = Mine(game, "New");
        if (counters > 0) Pay(game, it, "{T}");
        Assert.Equal((counters, 0), (Counters(game, made), Counters(game, old)));
        var foe = Foe(game);
        Count(game, foe, "+1/+1", 1);
        Assert.Equal((counters > 0, false, false, false), (Has(game, made, "Ward"), Has(game, old, "Ward"), Has(game, it, "Ward"), Has(game, foe, "Ward")));
        Mana(game, 1, P1);
        Cast(game, "Lightning Bolt", P1, each: 0);
        Assert.Equal((zone, counters > 0 && pays ? 3 : 4), (In(game, made), Left(game, P1)));
    }

    [Fact]
    public void Skeleton_Ship_withers_creatures_while_there_is_an_island()
    {
        var game = Start(new Do("Foe"));
        var island = Put(game, "Island");
        game.Emit(new Tapped(island));
        Put(game, "Island", P1);
        var it = Play(game, "Skeleton Ship", "{3}{U}{B}");
        var foe = Foe(game);
        Pay(game, it, "{T}");
        Assert.Equal((Zone.Battlefield, 1, "1/1"), (In(game, it), Counters(game, foe, "-1/-1"), PT(game, foe)));
        game.MoveToZone(island, Zone.Graveyard);
        Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Bounty_Hunter_marks_a_nonblack_creature_and_kills_what_is_marked()
    {
        var game = Start(new Do("Black|Foe"));
        var it = Play(game, "Bounty Hunter", "{2}{B}{B}");
        var black = Foe(game, "Black", cost: "{B}");
        var foe = Foe(game);
        Assert.False(Offered(game, it, "", "destroy"));
        Pay(game, it, "{T}", "put a bounty");
        Assert.Equal((1, 0), (Counters(game, foe, "bounty"), Counters(game, black, "bounty")));
        game.Untap(it);
        Pay(game, it, "{T}", "destroy");
        Assert.Equal((Zone.Graveyard, Zone.Battlefield), (In(game, foe), In(game, black)));
    }

    // ---- damage turned aside ----

    [Theory]
    [InlineData(false, 3, 3)]
    [InlineData(true, 6, 0)]
    public void Razia_turns_three_damage_onto_another_creature(bool gone, int kept, int passed)
    {
        var game = Start(new Do("Mine|Foe"));
        var it = Play(game, "Razia, Boros Archangel", "{4}{R}{R}{W}{W}");
        Assert.Equal("Flying,Vigilance,Haste", Words(game, it, "Flying", "Vigilance", "Haste"));
        var mine = Mine(game, toughness: 9);
        var foe = Foe(game, toughness: 9);
        Pay(game, it, "{T}");
        game.MoveToZone(it, Zone.Graveyard);
        if (gone) game.MoveToZone(foe, Zone.Hand);
        var other = Foe(game, "Other");
        Hit(game, other, mine, 2);
        Hit(game, other, mine, 4);
        Assert.Equal((kept, passed), (Damage(game, mine), gone ? 0 : Damage(game, foe)));
        Next(game, P1);
        Hit(game, other, mine, 1);
        Assert.Equal(1, Damage(game, mine));
    }

    [Theory]
    [InlineData(false, 3, 16)]
    [InlineData(true, 0, 13)]
    public void Kjeldoran_Royal_Guard_takes_the_blows_of_unblocked_creatures(bool gone, int onGuard, int life)
    {
        var game = Start();
        var it = Play(game, "Kjeldoran Royal Guard", "{3}{W}{W}");
        var chump = Mine(game, "Chump", 1, 1);
        var free = Foe(game, "Free", 3);
        var trampler = Put(game, Creature("Trampler", 5, 5) with { Keywords = ["Trample"] }, P1);
        Next(game, P1);
        Pay(game, it, "{T}");
        if (gone) game.MoveToZone(it, Zone.Hand);
        Fight(game, [free, trampler], (chump, trampler));
        Assert.Equal(life, Life(game));
        if (!gone) Assert.Equal(onGuard, Damage(game, it));
        Hit(game, free, P0, 2, combat: false);
        Assert.Equal(life - 2, Life(game));
    }

    [Fact]
    public void Oracles_Attendants_take_all_damage_of_one_source_for_a_creature()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Oracle's Attendants", "{3}{W}");
        var mine = Mine(game, toughness: 9);
        var foe = Foe(game);
        var other = Foe(game, "Other");
        Pay(game, it, "{T}", settle: false);
        Answers(game, new Do("Foe"));
        Settle(game);
        Hit(game, foe, mine, 1);
        Hit(game, foe, mine, 2);
        Hit(game, other, mine, 3);
        Hit(game, foe, P0, 1);
        Assert.Equal((3, 3, 19), (Damage(game, mine), Damage(game, it), Life(game)));
        Next(game, P1);
        Hit(game, foe, mine, 1);
        Assert.Equal((1, 0), (Damage(game, mine), Damage(game, it)));
    }

    [Fact]
    public void Elephant_Graveyard_regenerates_an_elephant()
    {
        var game = Start(new Do("Mine|Elephant"));
        var it = PlayLand(game, "Elephant Graveyard");
        Assert.Equal("C", TapsFor(game, it));
        Mine(game);
        Assert.False(Offered(game, it, "", "regenerate"));
        var elephant = Foe(game, "Elephant", type: "Elephant");
        Pay(game, it, "{T}", "regenerate");
        Hit(game, it, elephant, 5);
        Assert.Equal((Zone.Battlefield, true, 0), (In(game, elephant), Tapped(game, elephant), Damage(game, elephant)));
        Hit(game, it, elephant, 5);
        Assert.Equal(Zone.Graveyard, In(game, elephant));
    }

    [Fact]
    public void Opal_Eye_takes_the_next_blow_of_one_source_upon_himself()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Opal-Eye, Konda's Yojimbo", "{1}{W}{W}");
        Assert.True(Has(game, it, "Defender"));
        var foe = Foe(game);
        var other = Foe(game, "Other");
        Pay(game, it, "{T}", "source of your choice");
        Pay(game, it, "{1}{W}", "prevent");
        Hit(game, other, P0, 1);
        Hit(game, foe, P0, 3);
        Assert.Equal((19, 2), (Life(game), Damage(game, it)));
        Hit(game, foe, P0, 3);
        Assert.Equal((16, 2), (Life(game), Damage(game, it)));
    }

    [Fact]
    public void Opal_Eye_has_bushido_as_he_blocks()
    {
        var game = Start();
        var it = Put(game, "Opal-Eye, Konda's Yojimbo");
        var foe = Foe(game);
        Next(game, P1);
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers }) Combat(game, step, [foe], (it, foe));
        Assert.Equal("2/5", PT(game, it));
        Next(game, P0);
        Assert.Equal("1/4", PT(game, it));
    }

    // ---- searches and mana with more to it ----

    [Fact]
    public void Captain_Sisay_finds_a_legendary_card()
    {
        var game = Start(new Do("Plain|Legend"));
        var it = Play(game, "Captain Sisay", "{2}{G}{W}");
        var deck = Deck(game, Relic("Plain"), Relic("Legend") with { Supertypes = ["Legendary"] });
        Pay(game, it, "{T}");
        Assert.Equal(("Library,Hand", true), (Zones(game, deck), Known(game, deck[1], P1)));
        Assert.Contains(game.Log, x => x is LibraryShuffled { Player: var who } shuffled && who == P0 && shuffled.Order.Count == 41);
    }

    [Theory]
    [InlineData("Tower Worker", "{3}", "Mine Worker", "Power Plant Worker")]
    [InlineData("Mine Worker", "{2}", "Power Plant Worker", "Tower Worker")]
    public void Tower_Worker_and_Mine_Worker_do_more_in_company(string name, string cost, string first, string second)
    {
        var game = Start();
        var it = Play(game, name, cost);
        string Work()
        {
            game.Emit(new Untapped(it));
            var life = Life(game);
            if (name == "Tower Worker") return Makes(game, it);
            Pay(game, it, "{T}");
            return new string('C', Life(game) - life);
        }
        Assert.Equal((name == "Tower Worker", "C"), (Has(game, it, "Reach"), Work()));
        Put(game, first);
        Put(game, second, P1);
        Assert.Equal("C", Work());
        Put(game, second);
        Assert.Equal("CCC", Work());
    }

    [Fact]
    public void Black_Tom_Cassidy_gains_life_beside_another_mutant()
    {
        var game = Start();
        var it = Play(game, "Black Tom Cassidy", "{1}{G}");
        Foe(game, type: "Mutant");
        Assert.Equal(("G", 20), (Makes(game, it, Color.Green), Life(game)));
        Mine(game, type: "Mutant");
        Assert.Equal(("G", 21), (Makes(game, it, Color.Green), Life(game)));
    }

    [Fact]
    public void Avid_Reclaimer_gains_life_beside_nissa()
    {
        var game = Start();
        var it = Play(game, "Avid Reclaimer", "{2}{G}");
        Put(game, "Nissa, Voice of Zendikar", P1);
        Put(game, "Tezzeret the Seeker");
        Assert.Equal(("U", 20), (Makes(game, it, Color.Blue), Life(game)));
        Put(game, "Nissa, Voice of Zendikar");
        Assert.Equal(("G", 22), (Makes(game, it, Color.Green), Life(game)));
    }

    [Fact]
    public void Raucous_Audience_and_Ilysian_Caryatid_make_two_mana_before_something_strong()
    {
        var game = Start();
        var it = Play(game, "Raucous Audience", "{1}{G}");
        game.Emit(new Tapped(it));
        var plant = Play(game, "Ilysian Caryatid", "{1}{G}");
        Mine(game, power: 3);
        Foe(game, power: 4);
        Assert.Equal(("G", "U"), (Makes(game, it, Color.Green), Makes(game, plant, Color.Blue)));
        Mine(game, power: 4);
        Assert.Equal(("GG", "RR"), (Makes(game, it, Color.Green), Makes(game, plant, Color.Red)));
    }

    [Fact]
    public void Undermountain_Adventurer_makes_six_mana_after_a_dungeon()
    {
        var game = Start();
        var it = Play(game, "Undermountain Adventurer", "{3}{G}");
        Assert.True(Has(game, it, "Vigilance"));
        Assert.Contains(game.Log, x => x is TookInitiative { Player: var who } && who == P0);
        game.Emit(new DungeonCompleted(P1, Game.Undercity));
        Assert.Equal("GG", Makes(game, it, Color.Green));
        game.Emit(new DungeonCompleted(P0, Game.Undercity));
        Assert.Equal("GGGGGG", Makes(game, it, Color.Green));
    }

    [Fact]
    public void River_of_Tears_runs_black_once_a_land_is_played()
    {
        var game = Start();
        var it = Put(game, "River of Tears");
        Put(game, "Forest");
        Assert.Equal(("U", "U"), (TapsFor(game, it), Makes(game, it, Color.Blue)));
        PlayLand(game, "River of Tears");
        Assert.Equal(("B", "B"), (TapsFor(game, it), Makes(game, it, Color.Black)));
        Round(game);
        Assert.Equal("U", TapsFor(game, it));
    }

    [Fact]
    public void Witch_Engine_changes_hands_for_four_black_mana()
    {
        var game = Start();
        var it = Play(game, "Witch Engine", "{5}{B}");
        var foe = Foe(game, toughness: 9);
        var swamp = Put(game, "Swamp", P1);
        Fight(game, [it], (foe, it));
        Assert.Equal((16, 0), (Life(game, P1), Damage(game, foe)));
        game.MoveToZone(swamp, Zone.Hand);
        game.Untap(it);
        Fight(game, [it], (foe, it));
        Assert.Equal((16, 4), (Life(game, P1), Damage(game, foe)));
        game.Untap(it);
        Pay(game, it, "{T}", settle: false);
        Assert.Single(game.State.Stack);
        Settle(game);
        Assert.Equal(("BBBB", P1), (Pooled(game), game.State.Object(it).Controller));
    }

    [Fact]
    public void Grove_of_the_Burnwillows_heals_the_other_player()
    {
        var game = Start();
        var it = PlayLand(game, "Grove of the Burnwillows");
        Assert.Equal(("C", "20:20"), (Makes(game, it), Lives(game)));
        Assert.Equal(("R", "20:21"), (Makes(game, it, Color.Red), Lives(game)));
        Assert.Equal(("G", "20:22"), (Makes(game, it, Color.Green), Lives(game)));
    }

    [Theory]
    [InlineData("Dragon", true, "C")]
    [InlineData("Dragon", false, "C")]
    [InlineData("Bear", true, "A")]
    public void Lapis_Orb_scries_when_its_mana_calls_a_dragon(string type, bool byHand, string top)
    {
        var game = Start();
        var it = Play(game, "Lapis Orb of Dragonkind", "{2}{U}");
        Deck(game, Relic("A"), Relic("B"), Relic("C"));
        var card = Hold(game, Creature("Called", type: type, cost: "{U}"));
        if (byHand) Assert.Equal("U", Makes(game, it, Color.Blue));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == card), P0);
        game.CheckStateAndTriggers();
        Assert.Equal((type == "Dragon" ? 2 : 1, true), (game.State.Stack.Count, Tapped(game, it)));
        ResolveTop(game);
        Assert.Equal((top, type == "Dragon" ? Zone.Stack : Zone.Battlefield), (OnTop(game), In(game, card)));
    }

    [Theory]
    [InlineData(Zone.Library)]
    [InlineData(Zone.Hand)]
    [InlineData(Zone.Graveyard)]
    public void Shaun_and_Rebecca_find_the_Animus_and_mill_for_their_mana(Zone zone)
    {
        var game = Start(new Do("The Animus"));
        var animus = Put(game, "The Animus", P0, zone);
        var it = Play(game, "Shaun & Rebecca, Agents", "{1}{G}{W}{U}");
        Assert.Equal((Zone.Battlefield, true), (In(game, animus), Has(game, it, "Vigilance")));
        var library = Library(game);
        Pool(game, "");
        game.TapsForManaByHand = [P0];
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).Single(x => x is TapForMana tap && tap.Source == it || x is ActivateAbility use && use.Source == it), P0);
        game.TapsForManaByHand = [];
        Assert.Equal(("C", library), (Pooled(game), Library(game)));
        Settle(game);
        Assert.Equal(library - 2, Library(game));
    }

    [Fact]
    public void Grand_Coliseum_hurts_for_colored_mana()
    {
        var game = Start();
        var it = PlayLand(game, "Grand Coliseum");
        Assert.True(Tapped(game, it));
        Assert.Equal(("C", 20), (Makes(game, it), Life(game)));
        Assert.Equal(("W", 19), (Makes(game, it, Color.White), Life(game)));
    }

    [Theory]
    [InlineData("Llanowar Loamspeaker", "{1}{G}", "Island|Forest", "Forest", 0, "3/3 Colorless Creature Land Elemental Forest", true)]
    [InlineData("Balduvian Conjurer", "{1}{U}", "Forest|Snow-Covered Forest", "Snow-Covered Forest", 1, "2/2 Colorless Creature Land Forest", false)]
    public void Llanowar_Loamspeaker_and_Balduvian_Conjurer_wake_a_land(string name, string cost, string wants, string land, int whose, string looks, bool sorcery)
    {
        var game = Start(new Do(wants));
        var it = Play(game, name, cost);
        if (sorcery) Assert.Equal("BGRUW", TapsFor(game, it));
        Put(game, sorcery ? "Island" : "Forest", P1);
        var target = Put(game, land, new PlayerId(whose));
        if (sorcery) OnlyAsASorcery(game, it, "", "becomes");
        Pay(game, it, "{T}", "becomes");
        Assert.Equal((looks, sorcery, "G"), (Looks(game, target), Has(game, target, "Haste"), TapsFor(game, target)));
        Next(game, P1);
        Assert.Equal("Colorless Land Forest", Looks(game, target));
    }

    // ---- destruction, the Advocates ----

    [Fact]
    public void Despotic_Scepter_destroys_what_its_controller_owns_for_good()
    {
        var game = Start(new Do("Foe|Drudge Skeletons"));
        var it = Play(game, "Despotic Scepter", "{1}");
        var foe = Foe(game);
        game.Emit(new ControlChanged(foe, P0));
        var bones = Put(game, "Drudge Skeletons");
        Pay(game, bones, "{B}");
        game.Emit(new ControlChanged(bones, P1));
        Pay(game, it, "{T}");
        Assert.Equal((Zone.Battlefield, Zone.Graveyard), (In(game, foe), In(game, bones)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Rashida_Scalebane_slays_a_fighting_dragon_for_its_power(bool attacks)
    {
        var game = Start(new Do("Idle|Mine|Foe|Dragon"));
        var it = Play(game, "Rashida Scalebane", "{3}{W}{W}");
        var mine = Mine(game);
        Put(game, Creature("Idle", type: "Dragon"), P1);
        var dragon = Put(game, Named("Drudge Skeletons") with { Name = "Dragon", Subtypes = ["Dragon"] }, P1);
        Count(game, dragon, "+1/+1", 4);
        Pay(game, dragon, "{B}", by: P1);
        if (attacks) Next(game, P1);
        Pay(game, dragon, "{B}", by: P1);
        Assert.False(Offered(game, it));
        var (from, to) = attacks ? (dragon, mine) : (mine, dragon);
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers }) Combat(game, step, [from], (to, from));
        Pay(game, it, "{T}");
        Assert.Equal((Zone.Graveyard, Zone.Battlefield, 25), (In(game, dragon), In(game, mine), Life(game)));
    }

    [Theory]
    [InlineData("Pulsemage Advocate", "{2}{W}", 3)]
    [InlineData("Nullmage Advocate", "{2}{G}", 2)]
    [InlineData("Spurnmage Advocate", "{W}", 2)]
    [InlineData("Shieldmage Advocate", "{2}{W}", 1)]
    [InlineData("Forcemage Advocate", "{1}{G}", 1)]
    public void Pulsemage_Nullmage_Spurnmage_Shieldmage_and_Forcemage_Advocate_plead_for_cards_of_the_opponent(string name, string cost, int count)
    {
        var game = Start(new Do("A|B|C|D|Idle|Mine|Helped"));
        var it = Play(game, name, cost);
        ObjectId[] own = [Bury(game, Rite("Mine")), Bury(game, Rite("Mine")), Bury(game, Rite("Mine"))];
        Foe(game, "Idle");
        var helped = name switch
        {
            "Pulsemage Advocate" => Bury(game, Creature("Helped")),
            "Nullmage Advocate" => Put(game, Relic("Helped"), P1),
            "Forcemage Advocate" => Mine(game, "Helped"),
            _ => Foe(game, "Helped"),
        };
        if (name == "Spurnmage Advocate")
        {
            Next(game, P1);
            Attack(game, helped);
        }
        var theirs = new List<ObjectId>();
        foreach (var card in new[] { "A", "B", "C", "D" }.Take(count + 1))
        {
            if (theirs.Count < count) Assert.False(Offered(game, it));
            theirs.Add(Bury(game, Rite(card), P1));
        }
        if (name == "Forcemage Advocate") Answers(game, new Do("A|Helped"));
        Pay(game, it, "{T}", settle: false);
        if (name == "Shieldmage Advocate") Answers(game, new Do("Helped"));
        Settle(game);
        Assert.Equal((count, 0), (Hand(game, P1), Hand(game)));
        Assert.Equal(Zone.Graveyard, In(game, theirs[^1]));
        Assert.All(own, x => Assert.Equal(Zone.Graveyard, In(game, x)));
        switch (name)
        {
            case "Pulsemage Advocate": Assert.Equal((Zone.Battlefield, P0), (In(game, helped), game.State.Object(helped).Controller)); break;
            case "Forcemage Advocate": Assert.Equal(1, Counters(game, helped)); break;
            case "Shieldmage Advocate": break;
            default: Assert.Equal(Zone.Graveyard, In(game, helped)); break;
        }
    }

    [Fact]
    public void Spurnmage_Advocate_still_strikes_when_the_cards_are_gone()
    {
        var game = Start(new Do("A|B|Foe"));
        var it = Put(game, "Spurnmage Advocate");
        ObjectId[] cards = [Bury(game, Rite("A"), P1), Bury(game, Rite("B"), P1)];
        var foe = Foe(game);
        Next(game, P1);
        Attack(game, foe);
        Pay(game, it, "{T}", settle: false);
        foreach (var card in cards) game.MoveToZone(card, Zone.Exile);
        Settle(game);
        Assert.Equal(("Exile,Exile", Zone.Graveyard), (Zones(game, cards), In(game, foe)));
    }

    [Fact]
    public void Shieldmage_Advocate_prevents_everything_one_source_would_deal_to_its_target()
    {
        var game = Start(new Do("A|P0"));
        var it = Put(game, "Shieldmage Advocate");
        Bury(game, Rite("A"), P1);
        var foe = Foe(game);
        var other = Foe(game, "Other");
        Pay(game, it, "{T}", settle: false);
        Answers(game, new Do("Foe"));
        Settle(game);
        Hit(game, foe, P0, 2);
        Hit(game, foe, P0, 3);
        Hit(game, foe, P1, 1);
        Hit(game, other, P0, 1);
        Assert.Equal("19:19", Lives(game));
        Next(game, P1);
        Hit(game, foe, P0, 2);
        Assert.Equal(17, Life(game));
    }

    // ---- cards named, drawn, exiled ----

    [Fact]
    public void Wood_Sage_takes_the_cards_of_the_name_out_of_four()
    {
        var game = Start(new Do(says: "Gem"));
        var it = Play(game, "Wood Sage", "{G}{U}");
        Foe(game, "Bear Foe");
        Foe(game, "Gem");
        var deck = Deck(game, Creature("Gem"), Creature("Bear Foe"), Creature("Gem"), Rite(), Creature("Gem"));
        Pay(game, it, "{T}");
        Assert.Equal(("Hand,Graveyard,Hand,Graveyard,Library", true), (Zones(game, deck), Known(game, deck[0], P1)));
    }

    [Theory]
    [InlineData("Island", true, "Treasure")]
    [InlineData("Rite", true, "Rogue")]
    [InlineData("Rite", false, "")]
    public void Currency_Converter_exchanges_discarded_cards(string discarded, bool exiles, string token)
    {
        var game = Start(new Do(discarded, yes: exiles));
        var it = Play(game, "Currency Converter", "{1}");
        var card = Hold(game, discarded == "Rite" ? Rite() : Named(discarded));
        Pay(game, it, "{2}{T}", "draw a card");
        Assert.Equal((1, exiles ? Zone.Exile : Zone.Graveyard), (Hand(game), In(game, card)));
        for (var i = 0; i < 2; i++)
        {
            game.Untap(it);
            Pay(game, it, "{T}", "put a card exiled");
            Assert.Equal((Zone.Graveyard, token), (In(game, card), string.Join(",", Tokens(game).Select(x => x.Card.Name))));
        }
        if (token == "Rogue") Assert.Equal("2/2 Black Creature Rogue", Looks(game, Tokens(game)[0].Id));
    }

    [Fact]
    public void Survivor_of_the_Unseen_draws_two_and_puts_one_back_at_a_growing_price()
    {
        var game = Start(new Do("Old"));
        var it = Play(game, "Survivor of the Unseen", "{2}{U}");
        var old = Hold(game, Relic("Old"));
        var deck = Deck(game, Relic("A"), Relic("B"));
        Pay(game, it, "{T}");
        Assert.Equal(("Hand,Hand", "Old", Zone.Library), (Zones(game, deck), OnTop(game), In(game, old)));
        Pool(game, "{3}");
        Begin(game, Step.Upkeep);
        Assert.Equal((Zone.Battlefield, 1, 1), (In(game, it), Counters(game, it, "age"), Left(game)));
        Pool(game, "{3}");
        Begin(game, Step.Upkeep);
        Assert.Equal((Zone.Graveyard, 3), (In(game, it), Left(game)));
    }

    [Theory]
    [InlineData(false, Zone.Library, "Sensei's Divining Top")]
    [InlineData(true, Zone.Graveyard, "B")]
    public void Senseis_Divining_Top_looks_orders_and_goes_back(bool gone, Zone zone, string top)
    {
        var game = Start(new Do(says: "C"));
        var it = Play(game, "Sensei's Divining Top", "{1}");
        var deck = Deck(game, Relic("A"), Relic("B"), Relic("C"), Relic("D"));
        Pay(game, it, "{1}", "look at the top three");
        Assert.Equal(("C,A,B,D", false, false), (OnTop(game, 4), Tapped(game, it), Known(game, deck[3])));
        Assert.All(deck[..3], x => Assert.Equal((true, false), (Known(game, x), Known(game, x, P1))));
        Answers(game, new Do(says: "A"));
        Pay(game, it, "{1}", "look at the top three");
        Pay(game, it, "{T}", "draw a card", settle: false);
        if (gone) game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal((Zone.Hand, zone), (In(game, deck[0]), In(game, it)));
        Assert.Equal(gone ? "C" : top, OnTop(game));
    }

    [Fact]
    public void Cauldron_of_Souls_brings_back_any_number_of_creatures_once()
    {
        var game = Start(new Do("Mine|Foe|Marked"));
        var it = Play(game, "Cauldron of Souls", "{5}");
        ObjectId[] all = [Mine(game, toughness: 3), Foe(game, toughness: 3), Mine(game, "Marked", toughness: 4), Mine(game, "Left Out")];
        Count(game, all[2], "-1/-1", 1);
        Pay(game, it, "{T}");
        Assert.Equal("True,True,True,False", string.Join(",", all.Select(x => Has(game, x, "Persist"))));
        foreach (var id in all) Dies(game, id);
        Assert.Equal("Battlefield,Battlefield,Graveyard,Graveyard", Zones(game, all));
        Assert.Equal(("1/2", "1/2", P1), (PT(game, all[0]), PT(game, all[1]), game.State.Object(all[1]).Controller));
        Dies(game, all[0]);
        Assert.Equal(Zone.Graveyard, In(game, all[0]));
        game.Untap(it);
        Count(game, all[1], "-1/-1", -1);
        Pay(game, it, "{T}");
        Next(game, P1);
        Dies(game, all[1]);
        Assert.Equal(Zone.Graveyard, In(game, all[1]));
    }

    [Theory]
    [InlineData(true, "{1}", "", 0)]
    [InlineData(false, "{1}", "U", 1)]
    [InlineData(true, "", "U", 0)]
    public void Rhystic_Cave_makes_mana_unless_someone_pays(bool pays, string theirs, string made, int left)
    {
        var game = Start(second: new Do(yes: pays));
        var it = PlayLand(game, "Rhystic Cave");
        Assert.False(Affords(game, Relic()));
        Pool(game, theirs, P1);
        Assert.Equal((made, left), (Makes(game, it, Color.Blue), Left(game, P1)));
    }

    [Theory]
    [InlineData("Creature", "Elf", Zone.Hand)]
    [InlineData("Creature", "Bear", Zone.Graveyard)]
    [InlineData("Sorcery", "", Zone.Graveyard)]
    public void Bloodline_Shaman_takes_a_creature_card_of_the_type(string kind, string type, Zone zone)
    {
        var game = Start(new Do(says: "Elf"));
        var it = Play(game, "Bloodline Shaman", "{1}{G}");
        var top = Top(game, kind == "Creature" ? Creature("Top", type: type) : Rite());
        Pay(game, it, "{T}");
        Assert.Equal((zone, true), (In(game, top), Shown(game, top)));
    }

    [Fact]
    public void Apocalypse_Runner_lets_a_small_creature_slip_by_and_is_crewed()
    {
        var game = Start(new Do("Foe|Big|Small"));
        var it = Play(game, "Apocalypse Runner", "{2}{B}{R}");
        Assert.Equal("Black Red Artifact Vehicle", Looks(game, it));
        var foe = Foe(game);
        var small = Mine(game, "Small");
        Assert.False(Offered(game, it, "", "crew"));
        var big = Mine(game, "Big", 3);
        Pay(game, it, "{T}", "lifelink");
        Assert.Equal((true, false), (Has(game, small, "Lifelink"), Has(game, big, "Lifelink")));
        Count(game, small, "+1/+1", 2);
        Fight(game, [small], (foe, small));
        Assert.Equal("24:16", Lives(game));
        Pay(game, it, "", "crew");
        Assert.Equal(("6/5 Black Red Artifact Creature Vehicle", true), (Looks(game, it), Tapped(game, big)));
        Next(game, P1);
        Assert.Equal((false, "Black Red Artifact Vehicle"), (Has(game, small, "Lifelink"), Looks(game, it)));
        Next(game, P0);
        Fight(game, [small], (foe, small));
        Assert.Equal("24:16", Lives(game));
    }

    [Theory]
    [InlineData(2, 20, false)]
    [InlineData(1, 1, true)]
    [InlineData(0, 20, true)]
    public void Doctor_Doom_wins_once_his_controllers_library_is_empty(int cards, int life, bool wins)
    {
        var game = Start();
        var it = Play(game, "Doctor Doom, Unrivaled", "{2}{B}{B}");
        Assert.True(Has(game, it, "Lifelink"));
        foreach (var id in game.P0().Library.Skip(cards)) game.MoveToZone(id, Zone.Exile);
        Gain(game, life - 20);
        Pay(game, it, "{T}");
        Assert.Equal((Math.Min(cards, 1), life - 1, wins, wins), (Hand(game), Life(game), game.State.Over, game.State.Winner == P0));
    }

    // ---- two faces ----

    [Theory]
    [InlineData(28, false)]
    [InlineData(29, true)]
    public void Chalice_of_Life_turns_to_death_ten_life_up(int life, bool turns)
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Chalice of Life // Chalice of Death", "{3}");
        Gain(game, life - 20);
        Pay(game, it, "{T}");
        Assert.Equal((life + 1, turns), (Life(game), game.State.Object(it).Transformed));
        game.Untap(it);
        Pay(game, it, "{T}");
        Assert.Equal(turns ? $"{life + 1}:15" : $"{life + 2}:20", Lives(game));
    }

    [Theory]
    [InlineData(8, true, 9, false)]
    [InlineData(9, true, 10, true)]
    [InlineData(10, false, 10, true)]
    public void Budoka_Gardener_plants_lands_and_flips_at_ten(int lands, bool plants, int after, bool flips)
    {
        var game = Start(new Do("Island", yes: plants));
        var it = Play(game, "Budoka Gardener // Dokai, Weaver of Life", "{1}{G}");
        for (var i = 0; i < lands; i++) game.Emit(new Tapped(Put(game, "Forest")));
        Put(game, "Forest", P1);
        var held = Hold(game, Named("Island"));
        Pay(game, it, "{T}");
        Assert.Equal((after, plants ? Zone.Battlefield : Zone.Hand), (game.State.Battlefield.Count(x => x.Card.IsLand && x.Controller == P0), In(game, held)));
        Assert.Equal(flips ? "3/3 Green Creature Human Monk" : "2/1 Green Creature Human Monk", Looks(game, it));
        if (plants) game.Emit(new Tapped(held));
        game.Untap(it);
        if (!flips) return;
        Pay(game, it, "{4}{G}{G}{T}");
        Assert.Equal("10/10 Green Creature Elemental", Looks(game, Assert.Single(Tokens(game)).Id));
        Put(game, "Forest");
        Assert.Equal("10/10", PT(game, Tokens(game)[0].Id));
    }

    [Theory]
    [InlineData(null, 19)]
    [InlineData("P1", 19)]
    [InlineData("P0", 17)]
    public void Tezzerets_Simulacrum_drains_more_beside_tezzeret(string whose, int life)
    {
        var game = Start();
        var it = Play(game, "Tezzeret's Simulacrum", "{3}");
        if (whose is not null) Put(game, "Tezzeret the Seeker", whose == "P0" ? P0 : P1);
        Pay(game, it, "{T}");
        Assert.Equal($"20:{life}", Lives(game));
    }

    // ---- the top of the library ----

    [Theory]
    [InlineData("Fa'adiyah Seer", "{1}{G}", true, Zone.Hand)]
    [InlineData("Fa'adiyah Seer", "{1}{G}", false, Zone.Graveyard)]
    [InlineData("Skyward Eye Prophets", "{3}{G}{W}{U}", true, Zone.Battlefield)]
    [InlineData("Skyward Eye Prophets", "{3}{G}{W}{U}", false, Zone.Hand)]
    public void Faadiyah_Seer_and_Skyward_Eye_Prophets_sort_lands_from_the_rest(string name, string cost, bool land, Zone zone)
    {
        var game = Start(new Do("Held"));
        var it = Play(game, name, cost);
        var held = Hold(game, Relic("Held"));
        var top = Top(game, land ? Named("Island") : Relic("Top"));
        Pay(game, it, "{T}");
        Assert.Equal((zone, Zone.Hand, true), (In(game, top), In(game, held), Shown(game, top)));
        Assert.Equal(name == "Skyward Eye Prophets", Has(game, it, "Vigilance"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Iron_Lad_sees_the_top_card_and_draws_an_artifact(bool artifact)
    {
        var game = Start();
        var it = Play(game, "Iron Lad, Diverging Destiny", "{2}{U}");
        var top = Top(game, artifact ? Relic("Top") : Rite("Top"));
        Settle(game);
        Assert.Equal(("Flying,Vigilance", true, false), (Words(game, it, "Flying", "Vigilance"), Known(game, top), Known(game, top, P1)));
        Pay(game, it, "{T}");
        Assert.Equal((artifact ? Zone.Hand : Zone.Library, true), (In(game, top), Known(game, top, P1)));
    }

    [Theory]
    [InlineData(true, true, Zone.Hand, true)]
    [InlineData(true, false, Zone.Library, false)]
    [InlineData(false, true, Zone.Library, false)]
    public void Dryad_Greenseeker_may_take_a_land_from_the_top(bool land, bool yes, Zone zone, bool shown)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Dryad Greenseeker", "{1}{G}");
        var top = Top(game, land ? Named("Island") : Relic("Top"));
        Pay(game, it, "{T}");
        Assert.Equal((zone, true, shown), (In(game, top), Known(game, top), Known(game, top, P1)));
        if (zone == Zone.Library) Assert.Equal(top, game.P0().Library[0]);
    }

    [Theory]
    [InlineData("Lightning Bolt", 1)]
    [InlineData("Rite", 1)]
    [InlineData("Man", 0)]
    public void Oriq_Loremage_learns_from_the_instant_or_sorcery_it_buries(string card, int counters)
    {
        var game = Start(new Do(card));
        var it = Play(game, "Oriq Loremage", "{2}{B}{B}");
        Deck(game, Named("Lightning Bolt"), Rite(), Creature("Man"));
        Pay(game, it, "{T}");
        Assert.Equal([card], game.P0().Graveyard.Select(x => game.State.Object(x).Card.Name));
        Assert.Equal((counters, 42), (Counters(game, it), Library(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Griffin_Canyon_wakes_a_griffin(bool tapped)
    {
        var game = Start(new Do("Mine|Griffin"));
        var it = PlayLand(game, "Griffin Canyon");
        Assert.Equal("C", TapsFor(game, it));
        Mine(game);
        Assert.False(Offered(game, it, "", "griffin"));
        var griffin = Foe(game, "Griffin", type: "Griffin");
        if (tapped) game.Emit(new Tapped(griffin));
        Pay(game, it, "{T}", "griffin");
        Assert.Equal((false, "3/3"), (Tapped(game, griffin), PT(game, griffin)));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, griffin));
    }

    // ---- coins and mills ----

    [Theory]
    [InlineData(true, 18, Zone.Battlefield)]
    [InlineData(false, 20, Zone.Graveyard)]
    public void Goblin_Bangchuckers_hit_the_target_or_themselves(bool won, int life, Zone zone)
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Goblin Bangchuckers", "{2}{R}{R}");
        Toss(game, won);
        Pay(game, it, "{T}");
        Assert.Equal((life, zone), (Life(game, P1), In(game, it)));
    }

    [Theory]
    [InlineData(true, "Graveyard,Graveyard,Graveyard,Battlefield")]
    [InlineData(false, "Battlefield,Battlefield,Battlefield,Battlefield")]
    public void Boompile_blows_up_everything_but_lands(bool won, string zones)
    {
        var game = Start();
        var it = Play(game, "Boompile", "{4}");
        ObjectId[] all = [it, Mine(game), Put(game, Relic(), P1), Put(game, "Forest", P1)];
        Toss(game, won);
        Pay(game, it, "{T}");
        Assert.Equal(zones, Zones(game, all));
    }

    [Theory]
    [InlineData("colorless creature", true)]
    [InlineData("green creature", false)]
    [InlineData("colorless artifact", false)]
    public void Grizzled_Angler_reels_in_a_colorless_creature(string second, bool turns)
    {
        var game = Start();
        var it = Play(game, "Grizzled Angler // Grisly Anglerfish", "{2}{U}");
        Bury(game, Creature("Theirs", cost: "{5}"), P1);
        var deck = Deck(game, Rite(), second == "colorless artifact" ? Relic() : Creature("Catch", cost: second == "green creature" ? "{G}" : "{5}"), Relic("Next"));
        Pay(game, it, "{T}");
        Assert.Equal(("Graveyard,Graveyard,Library", turns ? "4/5 Colorless Creature Eldrazi Fish" : "2/3 Blue Creature Human"), (Zones(game, deck), Looks(game, it)));
        if (!turns) return;
        Mine(game);
        var foe = Foe(game);
        game.Untap(it);
        Pay(game, it, "{6}");
        Assert.Empty(Forced(game));
        Next(game, P1);
        Assert.Empty(Forced(game));
        Pay(game, it, "{6}");
        Assert.Equal([foe], Forced(game));
    }

    [Theory]
    [InlineData("Island", true, Zone.Hand, 20)]
    [InlineData("Island", false, Zone.Graveyard, 20)]
    [InlineData("Lesson", true, Zone.Graveyard, 22)]
    [InlineData("Rite", true, Zone.Graveyard, 20)]
    public void Sparring_Dummy_keeps_lands_and_gains_from_lessons(string card, bool yes, Zone zone, int life)
    {
        var game = Start(new Do(yes: yes, few: !yes));
        var it = Play(game, "Sparring Dummy", "{1}{G}");
        Assert.True(Has(game, it, "Defender"));
        var top = Top(game, card == "Island" ? Named(card) : Rite(card) with { Subtypes = card == "Lesson" ? ["Lesson"] : [] });
        Pay(game, it, "{T}");
        Assert.Equal((zone, life), (In(game, top), Life(game)));
    }

    // ---- damage ----

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Karplusan_Yeti_trades_blows_even_from_beyond(bool gone)
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Karplusan Yeti", "{3}{R}{R}");
        var foe = Foe(game, power: 1, toughness: 9);
        Count(game, it, "+1/+1", 1);
        Pay(game, it, "{T}", settle: false);
        if (gone) game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal((4, gone ? 0 : 1), (Damage(game, foe), Damage(game, it)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Reveka_strikes_for_two_and_sleeps_through_her_controllers_next_untap_step(bool stolen)
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Reveka, Wizard Savant", "{2}{U}{U}");
        Pay(game, it, "{T}");
        Assert.Equal(18, Life(game, P1));
        if (stolen) game.Emit(new ControlChanged(it, P1));
        UntapStep(game, P1);
        Assert.Equal(!stolen, Tapped(game, it));
        if (stolen) return;
        UntapStep(game, P0);
        Assert.True(Tapped(game, it));
        UntapStep(game, P0);
        Assert.False(Tapped(game, it));
    }

    [Fact]
    public void Rakdos_Ickspitter_hurts_a_creature_and_its_controller()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Rakdos Ickspitter", "{1}{B}{R}");
        var foe = Foe(game);
        Pay(game, it, "{T}");
        Assert.Equal((1, "20:19"), (Damage(game, foe), Lives(game)));
        Answers(game, new Do("Mine"));
        Mine(game, toughness: 1);
        game.Untap(it);
        Pay(game, it, "{T}");
        Assert.Equal((0, "19:19"), (On(game, "Mine"), Lives(game)));
    }

    [Theory]
    [InlineData("Relic")]
    [InlineData("Island")]
    public void Voltaic_Visionary_is_charged_by_the_card_it_exiled(string card)
    {
        var game = Start();
        var it = Play(game, "Voltaic Visionary // Volt-Charged Berserker", "{1}{R}");
        var top = Top(game, card == "Relic" ? Relic() : Named(card));
        OnlyAsASorcery(game, it, "");
        Pay(game, it, "{T}");
        Assert.Equal((18, Zone.Exile, true), (Life(game), In(game, top), CanCast(game, top)));
        Cast(game, Relic("Other"));
        Assert.Equal("3/1 Red Creature Human Wizard", Looks(game, it));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).Single(x => x is CastSpell cast && cast.Card == top || x is PlayLand land && land.Card == top), P0);
        game.CheckStateAndTriggers();
        Assert.Equal(card == "Relic" ? 2 : 1, game.State.Stack.Count);
        ResolveTop(game);
        Assert.Equal(("4/3 Red Creature Berserker Human", card == "Relic" ? Zone.Stack : Zone.Battlefield), (Looks(game, it), In(game, top)));
        Settle(game);
        var foe = Foe(game);
        Next(game, P1);
        game.Emit(new Untapped(it));
        Fight(game, [foe], (it, foe));
        Assert.Equal((16, 0), (Life(game), Damage(game, it)));
    }

    [Fact]
    public void Voltaic_Visionary_offers_its_card_for_the_turn_alone()
    {
        var game = Start();
        var it = Put(game, "Voltaic Visionary // Volt-Charged Berserker");
        var top = Top(game, Relic());
        Pay(game, it, "{T}");
        Assert.True(CanCast(game, top));
        Round(game);
        Assert.False(CanCast(game, top));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Stone_Giant_throws_a_lighter_creature_to_its_doom(bool stolen)
    {
        var game = Start(new Do("Foe|Heavy|Mine"));
        var it = Play(game, "Stone Giant", "{2}{R}{R}");
        Foe(game);
        var heavy = Mine(game, "Heavy", 1, 3);
        var mine = Mine(game, power: 9);
        Pay(game, it, "{T}");
        Assert.Equal((true, false), (Has(game, mine, "Flying"), Has(game, heavy, "Flying")));
        if (stolen) game.Emit(new ControlChanged(mine, P1));
        Count(game, mine, "+1/+1", 5);
        Assert.Equal(Zone.Battlefield, In(game, mine));
        Begin(game, Step.End);
        Assert.Equal((Zone.Graveyard, Zone.Battlefield), (In(game, mine), In(game, heavy)));
    }

    [Fact]
    public void Skirk_Alarmist_turns_a_creature_up_for_the_rest_of_the_turn()
    {
        var game = Start(new Do("Mine|Theirs|Hidden"));
        var it = Play(game, "Skirk Alarmist", "{1}{R}");
        Assert.True(Has(game, it, "Haste"));
        Mine(game);
        game.Emit(new TurnedFace(Foe(game, "Theirs"), true));
        Assert.False(Offered(game, it));
        var hidden = Mine(game, "Hidden", 5, 4);
        game.Emit(new TurnedFace(hidden, true));
        Assert.Equal("2/2", PT(game, hidden));
        Pay(game, it, "{T}");
        Assert.Equal((false, "5/4"), (game.State.Object(hidden).FaceDown, PT(game, hidden)));
        Begin(game, Step.End);
        Assert.Equal((Zone.Graveyard, Zone.Battlefield), (In(game, hidden), In(game, it)));
    }

    [Fact]
    public void Lore_Broker_has_each_player_draw_and_discard()
    {
        var game = Start(new Do("Old"), new Do("Old"));
        var it = Play(game, "Lore Broker", "{1}{U}");
        ObjectId[] old = [Hold(game, Relic("Old")), Hold(game, Relic("Old"), P1)];
        Pay(game, it, "{T}");
        Assert.Equal(("1:1", "Graveyard,Graveyard", 39, 39), (Hands(game), Zones(game, old), Library(game), Library(game, P1)));
    }

    // ---- held down ----

    [Fact]
    public void Mana_Leech_holds_a_land_while_it_stays_tapped()
    {
        var game = Start(new Do("Swamp", no: "Untap Mana Leech"));
        var it = Play(game, "Mana Leech", "{2}{B}");
        var swamp = Put(game, "Swamp", P1);
        Pay(game, it, "{T}");
        Assert.True(Tapped(game, swamp));
        for (var i = 0; i < 2; i++)
        {
            UntapStep(game, P1);
            UntapStep(game, P0);
            Assert.Equal((true, true), (Tapped(game, swamp), Tapped(game, it)));
        }
        Answers(game, new Do());
        UntapStep(game, P0);
        Assert.Equal((true, false), (Tapped(game, swamp), Tapped(game, it)));
        UntapStep(game, P1);
        Assert.False(Tapped(game, swamp));
    }

    [Fact]
    public void Ice_Floe_strands_an_attacker_without_flying()
    {
        var game = Start(new Do("Idle|Flier|Foe", no: "Untap Ice Floe"));
        var it = PlayLand(game, "Ice Floe");
        Foe(game, "Idle");
        var flier = Put(game, Creature("Flier") with { Keywords = ["Flying"] }, P1);
        var foe = Foe(game);
        Next(game, P1);
        Attack(game, flier);
        Assert.False(Offered(game, it));
        Attack(game, flier, foe);
        game.Emit(new Untapped(foe));
        Pay(game, it, "{T}");
        Assert.Equal((true, true), (Tapped(game, foe), game.State.Object(foe).Attacking));
        game.Emit(new CombatEnded());
        for (var i = 0; i < 2; i++)
        {
            UntapStep(game, P0);
            UntapStep(game, P1);
            Assert.Equal((true, true, false), (Tapped(game, it), Tapped(game, foe), Tapped(game, flier)));
        }
        Answers(game, new Do());
        UntapStep(game, P0);
        UntapStep(game, P1);
        Assert.Equal((false, false), (Tapped(game, it), Tapped(game, foe)));
    }

    // ---- exiled for later ----

    [Fact]
    public void Bane_Alley_Broker_hides_cards_and_hands_back_its_own()
    {
        var game = Start(new Do("Secret|Other"));
        var it = Play(game, "Bane Alley Broker", "{1}{U}{B}");
        var twin = Put(game, "Bane Alley Broker");
        var secret = Hold(game, Relic("Secret"));
        Pay(game, it, "{T}", "draw a card");
        Assert.Equal((1, Zone.Exile, true, true, false), (Hand(game), In(game, secret), game.State.Object(secret).FaceDown, Known(game, secret), Known(game, secret, P1)));
        Pay(game, twin, "{U}{B}{T}", "return a card");
        Assert.Equal(Zone.Exile, In(game, secret));
        game.Untap(twin);
        foreach (var id in game.P0().Hand) game.MoveToZone(id, Zone.Graveyard);
        var other = Top(game, Relic("Other"));
        Pay(game, twin, "{T}", "draw a card");
        Assert.Equal((0, Zone.Exile), (Hand(game), In(game, other)));
        game.Untap(it);
        Pay(game, it, "{U}{B}{T}", "return a card");
        Assert.Equal((Zone.Hand, 1, Zone.Exile), (In(game, secret), Hand(game), In(game, other)));
    }

    [Fact]
    public void Bane_Alley_Broker_serves_whoever_controls_it()
    {
        var game = Start(new Do("Secret"));
        var it = Put(game, "Bane Alley Broker");
        var secret = Hold(game, Relic("Secret"));
        Pay(game, it, "{T}", "draw a card");
        game.Emit(new ControlChanged(it, P1));
        game.Emit(new SummoningSicknessCleared(P1));
        game.Untap(it);
        Settle(game);
        Assert.True(Known(game, secret, P1));
        Pay(game, it, "{U}{B}{T}", "return a card", P1);
        Assert.Equal((Zone.Hand, "2:0"), (In(game, secret), Hands(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Yasmin_Khan_lends_a_card_until_her_controllers_next_end_step(bool mine)
    {
        var game = Start();
        var it = Play(game, "Yasmin Khan", "{3}{R}");
        var top = Top(game, Relic() with { Keywords = ["Flash"] });
        if (!mine) Next(game, P1);
        Pay(game, it, "{T}");
        Assert.Equal((Zone.Exile, true), (In(game, top), CanCast(game, top)));
        if (!mine)
        {
            Begin(game, Step.End, P1);
            Assert.True(CanCast(game, top));
            Next(game, P0);
            Assert.True(CanCast(game, top));
        }
        Begin(game, Step.End, P0);
        Assert.False(CanCast(game, top));
    }

    [Fact]
    public void Shauku_attacks_only_alone_and_feeds_on_others()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Shauku, Endbringer", "{5}{B}{B}");
        Assert.True(Has(game, it, "Flying"));
        var foe = Foe(game);
        Begin(game, Step.Upkeep, P1);
        Assert.Equal(20, Life(game));
        Begin(game, Step.Upkeep);
        Assert.Equal(17, Life(game));
        Fight(game, [it]);
        Assert.Equal((20, false), (Life(game, P1), Tapped(game, it)));
        Pay(game, it, "{T}");
        Assert.Equal((Zone.Exile, 1, "6/6"), (In(game, foe), Counters(game, it), PT(game, it)));
        game.Untap(it);
        Fight(game, [it]);
        Assert.Equal(14, Life(game, P1));
    }

    // ---- cards revealed for mana, and the rest ----

    [Fact]
    public void Sacellum_Godspeaker_and_Metalworker_make_mana_for_cards_revealed()
    {
        var game = Start();
        var druid = Play(game, "Sacellum Godspeaker", "{2}{G}");
        var worker = Play(game, "Metalworker", "{3}");
        ObjectId[] held = [Hold(game, Creature("Big", 5)), Hold(game, Creature("Bigger", 7)), Hold(game, Creature("Small", 4)), Hold(game, Relic()), Hold(game, Creature("Golem", 1) with { Types = ["Artifact", "Creature"] }), Hold(game, Rite())];
        Assert.Equal("GG", Makes(game, druid));
        Assert.Equal("True,True,False,False,False,False", string.Join(",", held.Select(x => Known(game, x, P1))));
        Assert.Equal("CCCC", Makes(game, worker));
        Assert.Equal("True,True,False,True,True,False", string.Join(",", held.Select(x => Known(game, x, P1))));
        Answers(game, new Do(few: true));
        Assert.Equal(("", ""), (Makes(game, druid) ?? "", Makes(game, worker) ?? ""));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Traveling_Minister_encourages_a_creature(bool gone)
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Traveling Minister", "{W}");
        var mine = Mine(game);
        OnlyAsASorcery(game, it, "");
        Pay(game, it, "{T}", settle: false);
        if (gone) game.MoveToZone(mine, Zone.Hand);
        Settle(game);
        Assert.Equal(gone ? 20 : 21, Life(game));
        if (gone) return;
        Assert.Equal("3/2", PT(game, mine));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Fact]
    public void Cloudspire_Coordinator_hires_pilots_for_the_vehicles_and_mounts_of_the_turn()
    {
        var game = Start();
        CardDefinition Car(string name) => Relic(name) with { Subtypes = ["Vehicle"] };
        Put(game, Car("Old"), P0);
        Round(game);
        Deck(game, Relic("A"), Relic("B"), Relic("C"));
        var it = Play(game, "Cloudspire Coordinator", "{R}{W}");
        Assert.Equal("C", OnTop(game));
        Put(game, Car("Theirs"), P1);
        Put(game, Relic(), P0);
        var horse = Mine(game, "Horse", type: "Mount");
        var runner = Put(game, "Apocalypse Runner");
        game.Emit(new Tapped(horse));
        Pay(game, it, "{T}");
        var pilots = Tokens(game);
        Assert.Equal(["1/1 Colorless Creature Pilot", "1/1 Colorless Creature Pilot"], pilots.Select(x => Looks(game, x.Id)));
        game.Emit(new Tapped(pilots[0].Id));
        game.Emit(new Tapped(it));
        Pay(game, runner, "", "crew");
        Assert.Equal((true, "6/5"), (Tapped(game, pilots[1].Id), PT(game, runner)));
    }

    [Fact]
    public void Vastwood_Animist_wakes_a_land_as_big_as_the_allies_are_many()
    {
        var game = Start(new Do("Island|Forest"));
        var it = Play(game, "Vastwood Animist", "{2}{G}");
        Put(game, "Island", P1);
        var land = Put(game, "Forest");
        Mine(game, type: "Ally");
        Foe(game, type: "Ally");
        Pay(game, it, "{T}");
        Mine(game, type: "Ally");
        Assert.Equal(("2/2 Colorless Creature Land Elemental Forest", "G"), (Looks(game, land), TapsFor(game, land)));
        Next(game, P1);
        Assert.Equal("Colorless Land Forest", Looks(game, land));
    }

    [Fact]
    public void Empowered_Autogenerator_makes_one_more_each_time()
    {
        var game = Start();
        var it = Play(game, "Empowered Autogenerator", "{4}");
        Assert.True(Tapped(game, it));
        foreach (var made in new[] { "U", "UU", "UUU" })
            Assert.Equal((made, made.Length), (Makes(game, it, Color.Blue), Counters(game, it, "charge")));
    }

    // ---- siblings of what was mended ----

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Arbalest_Elite_sleeps_through_its_controllers_untap_step_alone(bool stolen)
    {
        var game = Start(new Do("Foe"));
        var it = Put(game, "Arbalest Elite");
        var foe = Foe(game, toughness: 9);
        Attack(game, foe);
        Pay(game, it, "{2}{W}{T}");
        Assert.Equal(3, Damage(game, foe));
        if (stolen) game.Emit(new ControlChanged(it, P1));
        UntapStep(game, P1);
        Assert.Equal(!stolen, Tapped(game, it));
        UntapStep(game, P0);
        Assert.Equal(!stolen, Tapped(game, it));
        UntapStep(game, P0);
        Assert.False(Tapped(game, it));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Oketras_Avenger_exerted_untaps_for_another_controller(bool stolen)
    {
        var game = Start();
        var it = Put(game, "Oketra's Avenger");
        Combat(game, Step.BeginCombat, [it]);
        Combat(game, Step.DeclareAttackers, [it]);
        game.Emit(new CombatEnded());
        if (stolen) game.Emit(new ControlChanged(it, P1));
        UntapStep(game, stolen ? P1 : P0);
        Assert.Equal(!stolen, Tapped(game, it));
        UntapStep(game, P0);
        Assert.False(Tapped(game, it));
    }
}
