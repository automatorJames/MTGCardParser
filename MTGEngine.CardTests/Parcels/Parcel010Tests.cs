namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 010: costs that tap, untap or sacrifice others, counters removed as a cost, waterbend, blight, forage and the like.</summary>
public sealed class Parcel010Tests : CardPlay
{
    /// <summary>Each wish is granted once, to the first choice that offers it; the rest is chosen as <see cref="Do"/> chooses.</summary>
    sealed class InTurn(params string[] wishes) : IDecisionMaker
    {
        readonly List<string> _left = [.. wishes];
        readonly Do _rest = new();

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseTargets { Candidates: [{ IsAbility: true }, ..] } abilities)
                return DecisionResponse.Of(abilities.Candidates.Take(abilities.Max));
            if (decision is ChooseTargets targets && _left.Count > 0)
            {
                var found = targets.Candidates.Where(x => _left[0] == (x.IsPlayer ? "P" + x.Player.Value.Value : x.IsObject ? state.Object(x.Object.Value).Card.Name : "")).Take(1).ToList();
                if (found.Count > 0)
                {
                    _left.RemoveAt(0);
                    return DecisionResponse.Of(found);
                }
            }
            return _rest.Decide(state, decision);
        }
    }

    /// <summary>Everything of the player untapped and free of summoning sickness.</summary>
    static void Rest(Game game, PlayerId? who = null)
    {
        foreach (var x in game.State.Battlefield.Where(x => x.Controller == (who ?? P0) && x.Tapped).ToList())
            game.Emit(new Untapped(x.Id));
        game.Emit(new SummoningSicknessCleared(who ?? P0));
    }

    static ObjectId Ready(Game game, string name, PlayerId? who = null)
    {
        var id = Cast(game, name, who);
        Assert.Equal(Zone.Battlefield, In(game, id));
        game.Emit(new SummoningSicknessCleared(who ?? P0));
        return id;
    }

    static ObjectId Land(Game game, string name)
    {
        var id = Put(game, name, P0, Zone.Hand);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<PlayLand>().First(x => x.Card == id), P0);
        Settle(game);
        return id;
    }

    static CardDefinition Kind(string kind) => kind switch
    {
        "Artifact" => Thing("Widget", "{2}", "Artifact"),
        "Enchantment" => Thing("Aurora", "{2}", "Enchantment"),
        "White" => Creature("White One", 1, 1, cost: "{W}"),
        "Red" => Creature("Red One", 1, 1, cost: "{R}"),
        "Blue" => Creature("Blue One", 1, 1, cost: "{U}"),
        "Token" => Creature("Token One", 1, 1) with { IsToken = true },
        "Desert" => Named("Desert"),
        "Gate" => Named("Azorius Guildgate"),
        "Creature" => Creature("Extra", 1, 1),
        _ => Creature(kind + " One", 1, 1, kind),
    };

    static CardDefinition Giant => Creature("Hill Giant", 3, 3, "Giant", "{3}{R}");

    static CardDefinition Hound => Creature("Hound", 2, 2, "Dog", "{W}") with { Supertypes = ["Legendary"] };

    static ObjectId[] Band(Game game, int n, string kind = "Creature", PlayerId? of = null)
    {
        ObjectId[] band = [.. Enumerable.Range(0, n).Select(_ => Put(game, Kind(kind), of ?? P0))];
        foreach (var gate in band.Where(x => game.State.Object(x).Tapped))
            game.Emit(new Untapped(gate));
        return band;
    }

    static void Tap(Game game, params ObjectId[] ids)
    {
        foreach (var id in ids)
            game.Emit(new Tapped(id));
    }

    static int Tapped(Game game, params ObjectId[] ids) => ids.Count(x => game.State.Object(x).Tapped);

    static bool Is(Game game, ObjectId id) => game.State.Object(id).Tapped;

    static bool Can(Game game, ObjectId source, string text = "", PlayerId? by = null)
    {
        Mana(game, 4, by);
        return Abilities(game, source, by).Any(x => x.Text.Contains(text, StringComparison.OrdinalIgnoreCase));
    }

    static void Broke(Game game, PlayerId? who = null) => game.Emit(new PoolEmptied(who ?? P0));

    static int Pool(Game game, PlayerId? who = null) => game.State.Player(who ?? P0).Pool.Total;

    /// <summary>Whether it's offered with the mana there is, and what comes of it.</summary>
    static bool Try(Game game, ObjectId source, string text = "", PlayerId? by = null)
    {
        if (Abilities(game, source, by).FirstOrDefault(x => x.Text.Contains(text, StringComparison.OrdinalIgnoreCase)) is not { } found)
            return false;
        game.Take(found, by ?? P0);
        Settle(game);
        return true;
    }

    /// <summary>The mana a source makes by hand, in the color asked for; -1 when it can't.</summary>
    static int Makes(Game game, ObjectId source, Color? color = null, string text = "add")
    {
        game.TapsForManaByHand = [P0];
        game.Emit(new PriorityGiven(P0));
        var before = color is { } c ? game.State.Player(P0).Pool.Of(c) : Pool(game);
        var actions = game.LegalActions(P0);
        LegalAction action = actions.OfType<TapForMana>().FirstOrDefault(x => x.Source == source && (color is null || x.Color == color));
        action ??= actions.OfType<ActivateAbility>().FirstOrDefault(x => x.Source == source && x.Text.Contains(text, StringComparison.OrdinalIgnoreCase));
        if (action is not null)
            game.Take(action, P0);
        game.TapsForManaByHand = [];
        return action is null ? -1 : (color is { } d ? game.State.Player(P0).Pool.Of(d) : Pool(game)) - before;
    }

    static string Look(GameObject token, Game game)
    {
        var now = Now(game, token.Id);
        return $"{now.Power}/{now.Toughness} {string.Join("", now.Colors.Order())} {string.Join(" ", now.Subtypes.Order())}";
    }

    // ---- What is tapped for a cost: just so many of the kind, the source among them where it may be, no others -----------

    [Theory]
    [InlineData("Meria, Scholar of Antiquity", "exile", "Artifact", 2)]
    [InlineData("Gallows at Willow Hill", "destroy", "Human", 3)]
    [InlineData("Symbiotic Deployment", "draw", "Creature", 2)]
    [InlineData("Sanctuary Lockdown", "tap target", "Human", 2)]
    [InlineData("Harmonized Trio // Brainstorm", "prepared", "Creature", 2)]
    [InlineData("Keeper of the Nine Gales", "return", "Bird", 2)]
    [InlineData("Hand of Justice", "destroy", "White", 3)]
    [InlineData("Devout Chaplain", "exile", "Human", 2)]
    [InlineData("Myr Turbine", "search", "Myr", 5)]
    [InlineData("Lathril, Blade of the Elves", "10 life", "Elf", 10)]
    [InlineData("Tangle Tumbler", "becomes", "Token", 2)]
    [InlineData("Dermotaxi", "copy", "Creature", 2)]
    [InlineData("Gravespawn Sovereign", "put target", "Zombie", 4)]
    [InlineData("Whirler Rogue", "blocked", "Artifact", 2)]
    [InlineData("Voice of the Woods", "create", "Elf", 4)]
    [InlineData("Prosperous Partnership", "treasure", "Creature", 3)]
    [InlineData("Ghirapur Aether Grid", "damage", "Artifact", 2)]
    [InlineData("Sunshot Militia", "damage", "Artifact", 1)]
    [InlineData("Sunshot Militia", "damage", "Creature", 1)]
    [InlineData("Skirk Fire Marshal", "damage", "Goblin", 4)]
    [InlineData("Nullmage Shepherd", "destroy", "Creature", 3)]
    [InlineData("Catapult Master", "exile", "Soldier", 4)]
    [InlineData("Gilt-Leaf Archdruid", "gain control", "Druid", 6)]
    [InlineData("Ancestor's Prophet", "10 life", "Cleric", 4)]
    [InlineData("Larder Zombie", "surveil", "Creature", 2)]
    [InlineData("Siege Zombie", "loses", "Creature", 2)]
    [InlineData("Persistent Petitioners", "twelve", "Advisor", 3)]
    [InlineData("Crookclaw Elder", "draw", "Bird", 1)]
    [InlineData("Crookclaw Elder", "flying", "Wizard", 1)]
    [InlineData("Goldfury Strider", "+2/+0", "Artifact", 1)]
    [InlineData("Goldfury Strider", "+2/+0", "Creature", 1)]
    [InlineData("Root-Kin Ally", "+2/+2", "Creature", 1)]
    [InlineData("Kumena, Tyrant of Orazca", "blocked", "Merfolk", 1)]
    [InlineData("Kumena, Tyrant of Orazca", "draw", "Merfolk", 2)]
    [InlineData("Kumena, Tyrant of Orazca", "counter", "Merfolk", 4)]
    [InlineData("Captivating Vampire", "gain control", "Vampire", 4)]
    [InlineData("Warden of the Inner Sky", "scry", "Artifact", 2)]
    [InlineData("Kithkeeper", "+3/+0", "Creature", 2)]
    [InlineData("Baylen, the Haymaker", "draw", "Token", 3)]
    [InlineData("Baylen, the Haymaker", "counter", "Token", 4)]
    [InlineData("Supreme Inquisitor", "search", "Wizard", 4)]
    [InlineData("Shacklegeist", "tap target", "Spirit", 1)]
    [InlineData("Aphetto Grifter", "tap target", "Wizard", 1)]
    [InlineData("Clock of Omens", "untap", "Artifact", 1)]
    [InlineData("Altar Golem", "untap", "Creature", 4)]
    [InlineData("Ranger's Hawk", "venture", "Creature", 1)]
    [InlineData("Network Terminal", "draw", "Artifact", 1)]
    [InlineData("Wanderbrine Trapper", "tap target", "Creature", 1)]
    [InlineData("Black Oak of Odunos", "+1/+1", "Creature", 1)]
    [InlineData("Veteran Warleader", "gains", "Ally", 1)]
    [InlineData("Shadow Stinger", "deathtouch", "Rogue", 1)]
    [InlineData("Selesnya Evangel", "create", "Creature", 1)]
    [InlineData("Revelsong Horn", "+1/+1", "Creature", 1)]
    [InlineData("Dune Diviner", "gain", "Desert", 1)]
    [InlineData("Chosen of Markov // Markov's Servant", "transform", "Vampire", 1)]
    [InlineData("Crackling Perimeter", "damage", "Gate", 1)]
    [InlineData("Crackleburr", "3 damage", "Red", 2)]
    public void A_cost_taps_just_so_many_of_its_kind(string card, string text, string kind, int others)
    {
        var game = Start();
        foreach (var x in new[] { "Creature", "Artifact", "Enchantment" })
            Put(game, Kind(x), P1);
        Put(game, Bear, P1, Zone.Graveyard);
        var source = Put(game, card);
        Band(game, 12, kind, P1);
        var artifactsToo = card is "Sunshot Militia" or "Goldfury Strider" or "Warden of the Inner Sky";
        ObjectId[] wrong = [.. Band(game, 3, "Enchantment"), .. kind == "Artifact" || artifactsToo ? [] : Band(game, 12, "Artifact"), .. kind == "Creature" || artifactsToo ? [] : Band(game, 12)];
        var band = Band(game, others - 1, kind);
        Assert.False(Can(game, source, text));
        band = [.. band, .. Band(game, 1, kind)];
        Assert.True(Can(game, source, text));
        Use(game, source, text);
        Assert.Contains(game.Log, x => x is Tapped tapped && tapped.Object == band[0]);
        Assert.Equal(others, band.Count(x => game.Log.Any(y => y is Tapped tapped && tapped.Object == x)));
        Assert.DoesNotContain(game.Log, x => x is Tapped tapped && wrong.Contains(tapped.Object));
    }

    // ---- Sacrifices and counters -------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(true, 17, 3)]
    [InlineData(false, 20, 4)]
    public void Cursecatcher_counters_a_spell_that_isnt_paid_for(bool pays, int life, int left)
    {
        var game = Start(new Do(), new Do("P0", yes: pays));
        var catcher = Ready(game, "Cursecatcher");
        var bolt = Cast(game, "Lightning Bolt", P1, each: 1, settle: false);
        Use(game, catcher);
        Assert.Equal((life, left, Zone.Graveyard, Zone.Graveyard), (Life(game), Pool(game, P1), In(game, bolt), In(game, catcher)));
    }

    [Theory]
    [InlineData("Divination", true)]
    [InlineData("Hill Giant", false)]
    public void Cursecatcher_targets_an_instant_or_sorcery(string spell, bool can)
    {
        var game = Start();
        var catcher = Put(game, "Cursecatcher");
        Assert.False(Can(game, catcher));
        Cast(game, spell == "Hill Giant" ? Giant : Named(spell), settle: false);
        Assert.Equal(can, Can(game, catcher));
    }

    [Theory]
    [InlineData(true, 18, 0)]
    [InlineData(false, 20, 1)]
    public void Dwarven_Scorcher_burns_the_creature_or_its_controller(bool takes, int life, int damage)
    {
        var game = Start(new Do(), new Do(yes: takes));
        var foe = Put(game, Creature("Foe", 2, 5), P1);
        var scorcher = Ready(game, "Dwarven Scorcher");
        Use(game, scorcher);
        Assert.Equal((life, damage, 20, Zone.Graveyard), (Life(game, P1), game.State.Object(foe).Damage, Life(game), In(game, scorcher)));
    }

    [Fact]
    public void Great_Hall_of_Starnheim_turns_a_creature_into_an_angel()
    {
        var game = Start();
        var hall = Land(game, "Great Hall of Starnheim");
        Assert.True(Is(game, hall));
        Rest(game);
        Assert.Equal(1, Makes(game, hall, Color.Black));
        Rest(game);
        Assert.False(Can(game, hall, "create"));
        var bear = Put(game, Bear, P0);
        Begin(game, Step.BeginCombat);
        Assert.False(Can(game, hall, "create"));
        Combat(game, Step.Main2, []);
        Use(game, hall, "create");
        var angel = Assert.Single(Tokens(game));
        Assert.Equal(("4/4 White Angel Warrior", true, true), (Look(angel, game), Has(game, angel.Id, "Flying"), Has(game, angel.Id, "Vigilance")));
        Assert.Equal("Graveyard,Graveyard", Zones(game, hall, bear));
    }

    [Fact]
    public void Jarad_drains_by_the_power_the_creature_had()
    {
        var game = Start(new Do("Ox"));
        Put(game, Bear, P1, Zone.Graveyard);
        Put(game, "Lightning Bolt", P0, Zone.Graveyard);
        var jarad = Ready(game, "Jarad, Golgari Lich Lord");
        Assert.Equal("2/2", PT(game, jarad));
        Assert.False(Can(game, jarad));
        var ox = Put(game, Creature("Ox", 3, 3), P0);
        Count(game, ox, "+1/+1", 2);
        Use(game, jarad);
        Assert.Equal((15, 20, "3/3", Zone.Graveyard), (Life(game, P1), Life(game), PT(game, jarad), In(game, ox)));
    }

    [Theory]
    [InlineData("Swamp", "Forest", true)]
    [InlineData("Overgrown Tomb", "Overgrown Tomb", true)]
    [InlineData("Overgrown Tomb", "Island", false)]
    [InlineData("Swamp", "Swamp", false)]
    public void Jarad_Golgari_Lich_Lord_comes_back_for_a_swamp_and_a_forest(string one, string two, bool can)
    {
        var game = Start();
        var jarad = Put(game, "Jarad, Golgari Lich Lord", P0, Zone.Graveyard);
        ObjectId[] lands = [Put(game, one), Put(game, two)];
        Assert.Equal(can, Try(game, jarad, "return"));
        Assert.Equal(can ? "Hand,Graveyard,Graveyard" : "Graveyard,Battlefield,Battlefield", Zones(game, jarad, lands[0], lands[1]));
    }

    static string Order(Game game, int turns)
    {
        var before = game.Log.OfType<TurnBegan>().Count();
        game.Run(game.State.Turn + turns);
        return string.Join(",", game.Log.OfType<TurnBegan>().Skip(before).Select(x => x.Player.Value));
    }

    [Theory]
    [InlineData("skip", "1,1,0")]
    [InlineData("extra", "0,1,0")]
    [InlineData("both", "1,0,1")]
    public void Magosi_gives_a_turn_for_one_skipped(string which, string order)
    {
        var game = Start();
        var magosi = Land(game, "Magosi, the Waterveil");
        Assert.True(Is(game, magosi));
        Rest(game);
        Assert.False(Can(game, magosi, "extra"));
        if (which == "extra")
            Count(game, magosi, "eon", 1);
        else
        {
            Use(game, magosi, "skip");
            Assert.Equal(1, Counters(game, magosi, "eon"));
            Rest(game);
        }
        if (which != "skip")
        {
            Use(game, magosi, "extra");
            Assert.Equal(Zone.Hand, In(game, magosi));
        }
        Assert.Equal(order, Order(game, 3));
    }

    [Fact]
    public void Magosi_the_Waterveil_makes_blue_mana()
    {
        var game = Start();
        var magosi = Put(game, "Magosi, the Waterveil");
        Assert.Equal(-1, Makes(game, magosi));
        Rest(game);
        Assert.Equal(1, Makes(game, magosi, Color.Blue));
    }

    [Fact]
    public void Hellion_Crucible_hatches_after_two_counters()
    {
        var game = Start();
        var crucible = Land(game, "Hellion Crucible");
        Assert.Equal(1, Makes(game, crucible));
        for (var i = 1; i <= 2; i++)
        {
            Rest(game);
            Assert.False(Can(game, crucible, "create"));
            Use(game, crucible, "put a pressure");
            Assert.Equal((i, true), (Counters(game, crucible, "pressure"), Is(game, crucible)));
        }
        Rest(game);
        Use(game, crucible, "create");
        var hellion = Assert.Single(Tokens(game));
        Assert.Equal(("4/4 Red Hellion", true, Zone.Graveyard), (Look(hellion, game), Has(game, hellion.Id, "Haste"), In(game, crucible)));
    }

    /// <summary>The enchantment cast, three lands played for its landfall, and nothing to do with two counters.</summary>
    static ObjectId Expedition(Game game, string name)
    {
        var quest = Ready(game, name);
        for (var i = 1; i <= 3; i++)
        {
            Assert.False(Can(game, quest));
            Put(game, "Island");
            Settle(game);
            Assert.Equal(i, Counters(game, quest, "quest"));
        }
        Put(game, "Island", P1);
        Settle(game);
        Assert.Equal(3, Counters(game, quest, "quest"));
        Use(game, quest);
        Assert.Equal(Zone.Graveyard, In(game, quest));
        return quest;
    }

    [Theory]
    [InlineData("Soul Stair Expedition")]
    [InlineData("Quest for the Gravelord")]
    public void A_quest_counter_may_be_left_off(string name)
    {
        var game = Start(new Do(yes: false));
        var quest = Put(game, name);
        Put(game, "Island");
        Dies(game, Put(game, Bear, P0));
        Assert.Equal(0, Counters(game, quest, "quest"));
    }

    [Theory]
    [InlineData("Veteran's Voice", "+2/+1")]
    [InlineData("Betrothed of Fire", "enchanted creature")]
    public void An_aura_whose_cost_is_the_enchanted_creature_takes_no_other(string name, string text)
    {
        var game = Start(new InTurn("Host"));
        var host = Put(game, Creature("Host", 1, 1), P0);
        var aura = Cast(game, name);
        var others = Band(game, 2);
        Assert.Equal(host, game.State.Object(aura).AttachedTo);
        Use(game, aura, text);
        Assert.True(In(game, host) == Zone.Graveyard || Is(game, host));
        Assert.Equal((0, "Battlefield,Battlefield"), (Tapped(game, others), Zones(game, others)));
    }

    [Fact]
    public void Soul_Stair_Expedition_brings_back_two_of_your_creatures()
    {
        var game = Start();
        var theirs = Put(game, Bear, P1, Zone.Graveyard);
        var spell = Put(game, "Lightning Bolt", P0, Zone.Graveyard);
        ObjectId[] mine = [.. Enumerable.Range(0, 3).Select(_ => Put(game, Bear, P0, Zone.Graveyard))];
        Expedition(game, "Soul Stair Expedition");
        Assert.Equal((2, 2, "Graveyard,Graveyard"), (Hand(game), mine.Count(x => In(game, x) == Zone.Hand), Zones(game, theirs, spell)));
    }

    [Fact]
    public void Quest_for_the_Gravelord_counts_every_creature_that_dies()
    {
        var game = Start();
        var quest = Ready(game, "Quest for the Gravelord");
        Dies(game, Put(game, Bear, P0));
        Dies(game, Put(game, Bear, P1));
        Dies(game, Put(game, Kind("Artifact"), P0));
        Assert.Equal(2, Counters(game, quest, "quest"));
        Assert.False(Can(game, quest));
        Dies(game, Put(game, Kind("Token"), P1));
        Use(game, quest);
        Assert.Equal(("5/5 Black Giant Zombie", Zone.Graveyard), (Look(Assert.Single(Tokens(game)), game), In(game, quest)));
    }

    [Fact]
    public void Sunspring_Expedition_gains_eight()
    {
        var game = Start();
        Expedition(game, "Sunspring Expedition");
        Assert.Equal((28, 20), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData("P0", 0, 1)]
    [InlineData("P1", 6, 0)]
    public void Quest_for_Ancient_Secrets_shuffles_away_a_graveyard(string whose, int mine, int theirs)
    {
        var game = Start(new Do(whose));
        var quest = Ready(game, "Quest for Ancient Secrets");
        Put(game, Bear, P0, Zone.Graveyard);
        Settle(game);
        Dies(game, Put(game, Bear, P0));
        game.MoveToZone(game.P0().Library[0], Zone.Graveyard);
        Settle(game);
        Assert.Equal(3, Counters(game, quest, "quest"));
        Dies(game, Put(game, Kind("Token"), P0));
        Put(game, Bear, P1, Zone.Graveyard);
        Settle(game);
        Assert.Equal(3, Counters(game, quest, "quest"));
        Cast(game, "Divination");
        Assert.Equal(4, Counters(game, quest, "quest"));
        Assert.False(Can(game, quest));
        Cast(game, "Divination");
        var libraries = (Library(game), Library(game, P1));
        Use(game, quest);
        Assert.Equal((mine, theirs), (game.P0().Graveyard.Count, game.P1().Graveyard.Count));
        Assert.Equal((libraries.Item1 + 6 - mine, libraries.Item2 + 1 - theirs), (Library(game), Library(game, P1)));
    }

    [Fact]
    public void Quest_for_the_Gemblades_wants_combat_damage_to_a_creature()
    {
        var game = Start(new Do("Mine"));
        var quest = Ready(game, "Quest for the Gemblades");
        var mine = Put(game, Creature("Mine", 2, 6), P0);
        var foe = Put(game, Creature("Foe", 1, 9), P1);
        Hit(game, mine, foe, 1);
        Fight(game, [mine]);
        Assert.Equal((0, 18), (Counters(game, quest, "quest"), Life(game, P1)));
        Assert.False(Can(game, quest));
        Rest(game);
        Combat(game, Step.Main2, []);
        Fight(game, [mine], (foe, mine));
        Assert.Equal(1, Counters(game, quest, "quest"));
        Use(game, quest);
        Assert.Equal((4, "6/10", Zone.Graveyard), (Counters(game, mine), PT(game, mine), In(game, quest)));
    }

    [Fact]
    public void Quest_for_Pure_Flame_doubles_your_damage_for_a_turn()
    {
        var game = Start(new Do("P1"), new Do("P0"));
        var quest = Ready(game, "Quest for Pure Flame");
        Cast(game, "Lightning Bolt");
        Assert.Equal(1, Counters(game, quest, "quest"));
        Cast(game, "Lightning Bolt", P1);
        Hit(game, Put(game, Bear, P0), Put(game, Creature("Foe", 1, 9), P1), 1);
        Assert.Equal(1, Counters(game, quest, "quest"));
        var bear = Put(game, Bear, P0);
        Hit(game, bear, P1, 2);
        Hit(game, bear, P1, 2, combat: false);
        Assert.Equal((3, 13, 17), (Counters(game, quest, "quest"), Life(game, P1), Life(game)));
        Assert.False(Can(game, quest));
        Count(game, quest, "quest", 1);
        Use(game, quest);
        Cast(game, "Lightning Bolt");
        Cast(game, "Lightning Bolt", P1);
        var foe = Put(game, Creature("Tough", 1, 9), P1);
        Hit(game, bear, foe, 2);
        Hit(game, bear, P0, 1);
        Assert.Equal((7, 12, 4), (Life(game, P1), Life(game), game.State.Object(foe).Damage));
        Next(game, P1);
        Cast(game, "Lightning Bolt");
        Assert.Equal(4, Life(game, P1));
    }

    [Fact]
    public void Khalni_Heart_Expedition_fetches_two_basics_tapped()
    {
        var game = Start();
        Put(game, "Overgrown Tomb", P0, Zone.Library);
        Expedition(game, "Khalni Heart Expedition");
        var forests = game.State.Battlefield.Where(x => x.Card.Name == "Forest").ToList();
        Assert.Equal((2, true, 39), (forests.Count, forests.All(x => x.Tapped), Library(game)));
        Assert.Contains(game.Log, x => x is LibraryShuffled { Player: var who } && who == P0);
    }

    [Fact]
    public void Zektar_Shrine_Expedition_makes_an_elemental_for_a_turn()
    {
        var game = Start();
        Expedition(game, "Zektar Shrine Expedition");
        var token = Assert.Single(Tokens(game));
        Assert.Equal(("7/1 Red Elemental", true, true), (Look(token, game), Has(game, token.Id, "Trample"), Has(game, token.Id, "Haste")));
        var foe = Put(game, Bear, P1);
        Fight(game, [token.Id], (foe, token.Id));
        Assert.Equal(15, Life(game, P1));

        game = Start();
        Expedition(game, "Zektar Shrine Expedition");
        Begin(game, Step.End);
        Assert.Empty(Tokens(game));
        Assert.Contains(game.Log, x => x is ZoneMoved { To: Zone.Exile });
    }

    // ---- Tapping others ------------------------------------------------------------------------------------------------------

    [Fact]
    public void Meria_taps_artifacts_for_mana_and_cards()
    {
        var game = Start();
        var meria = Ready(game, "Meria, Scholar of Antiquity");
        Broke(game);
        Put(game, Kind("Artifact") with { IsToken = true }, P0);
        Assert.Equal(-1, Makes(game, meria));
        var widgets = Band(game, 2, "Artifact");
        Assert.Equal((1, 1, false), (Makes(game, meria, Color.Green), Tapped(game, widgets), Is(game, meria)));
        Assert.False(Can(game, meria, "exile"));
        Rest(game);
        var top = Top(game, Bear);
        Use(game, meria, "exile");
        Assert.Equal((Zone.Exile, 2, true), (In(game, top), Tapped(game, widgets), CanCast(game, top)));
        Rest(game);
        var land = Top(game, "Island");
        Use(game, meria, "exile");
        Assert.True(CanCast(game, land));
        Next(game, P1);
        Next(game, P0);
        Assert.False(CanCast(game, top));
        Assert.False(CanCast(game, land));
    }

    [Fact]
    public void Spring_Loaded_Sawblades_cut_a_tapped_creature()
    {
        var game = Start();
        var tapped = Put(game, Creature("Tapped", 2, 6), P1);
        var idle = Put(game, Creature("Idle", 2, 6), P1);
        var mine = Put(game, Creature("Mine", 2, 6), P0);
        Next(game, P1);
        Tap(game, tapped, mine);
        Cast(game, "Spring-Loaded Sawblades // Bladewheel Chariot");
        Assert.Equal((5, 0, 0), (game.State.Object(tapped).Damage, game.State.Object(idle).Damage, game.State.Object(mine).Damage));
    }

    [Fact]
    public void Spring_Loaded_Sawblades_are_crafted_into_the_Bladewheel_Chariot()
    {
        var game = Start();
        var blades = Ready(game, "Spring-Loaded Sawblades // Bladewheel Chariot");
        Assert.False(Can(game, blades, "craft"));
        var widget = Put(game, Kind("Artifact"), P0, Zone.Graveyard);
        Use(game, blades);
        Assert.Equal(("Bladewheel Chariot", Zone.Exile, false), (game.State.Object(blades).Card.Name, In(game, widget), Now(game, blades).IsCreature));
        Assert.False(Can(game, blades));
        var one = Band(game, 1, "Artifact");
        Assert.False(Can(game, blades));
        var two = Band(game, 1, "Artifact");
        Use(game, blades);
        Assert.Equal((2, true, "5/5", false), (Tapped(game, one[0], two[0]), Now(game, blades).IsCreature, PT(game, blades), Is(game, blades)));
        Next(game, P1);
        Assert.False(Now(game, blades).IsCreature);
        var bear = Put(game, Bear, P0);
        Use(game, blades, "crew");
        Assert.Equal((true, true), (Now(game, blades).IsCreature, Is(game, bear)));
    }

    [Theory]
    [InlineData(false, Zone.Graveyard)]
    [InlineData(true, Zone.Battlefield)]
    public void Gallows_at_Willow_Hill_leave_a_spirit_to_the_creatures_controller(bool indestructible, Zone zone)
    {
        var game = Start(new Do("Foe|Darksteel Colossus"));
        var gallows = Ready(game, "Gallows at Willow Hill");
        Band(game, 3, "Human");
        var foe = indestructible ? Put(game, "Darksteel Colossus", P1) : Put(game, Creature("Foe"), P1);
        Use(game, gallows);
        var spirit = Assert.Single(Tokens(game, P1));
        Assert.Equal((zone, "1/1 White Spirit", true, 0, true), (In(game, foe), Look(spirit, game), Has(game, spirit.Id, "Flying"), Tokens(game).Count, Is(game, gallows)));
    }

    [Fact]
    public void Symbiotic_Deployment_draws_for_two_creatures_and_not_in_the_draw_step()
    {
        var game = Start();
        var deployment = Ready(game, "Symbiotic Deployment");
        Next(game, P1);
        Combat(game, Step.Draw, []);
        Next(game, P0);
        Combat(game, Step.Draw, []);
        Assert.Equal((0, 1), (Hand(game), Hand(game, P1)));
        Begin(game, Step.Main1);
        Band(game, 2);
        Use(game, deployment);
        Assert.Equal(1, Hand(game));
        Assert.False(Can(game, deployment));
    }

    [Fact]
    public void Templar_Knight_and_four_more_attack_for_a_relic()
    {
        var game = Start();
        var ring = Put(game, "Sol Ring", P0, Zone.Library);
        var amber = Put(game, "Mox Amber", P0, Zone.Library);
        var first = Ready(game, "Templar Knight");
        ObjectId[] knights = [first, .. Enumerable.Range(0, 4).Select(_ => Put(game, "Templar Knight"))];
        Assert.False(Can(game, first));
        Combat(game, Step.BeginCombat, knights[..4]);
        Combat(game, Step.DeclareAttackers, knights[..4]);
        Assert.Equal((0, 4), (Tapped(game, knights), knights.Count(x => game.State.Object(x).Attacking)));
        Assert.False(Can(game, first));
        Combat(game, Step.EndCombat, []);
        Combat(game, Step.Main2, []);
        Combat(game, Step.BeginCombat, knights);
        Combat(game, Step.DeclareAttackers, knights);
        Use(game, first);
        Assert.Equal((5, "Battlefield,Library"), (Tapped(game, knights), Zones(game, amber, ring)));
    }

    [Fact]
    public void Sigil_Tracer_copies_a_spell_for_another_target()
    {
        var game = Start(new Do("P1"), new Do("P0"));
        var tracer = Cast(game, "Sigil Tracer");
        Cast(game, "Lightning Bolt", P1, settle: false);
        Assert.False(Can(game, tracer));
        Band(game, 1, "Wizard");
        Assert.True(Can(game, tracer));
        Use(game, tracer);
        Assert.Equal((17, 17, true), (Life(game), Life(game, P1), Is(game, tracer)));
    }

    [Fact]
    public void Sigil_Tracer_wants_an_instant_or_sorcery()
    {
        var game = Start();
        var tracer = Put(game, "Sigil Tracer");
        Band(game, 1, "Wizard");
        Cast(game, Giant, settle: false);
        Assert.False(Can(game, tracer));
    }

    [Fact]
    public void Sanctuary_Lockdown_raises_humans_and_taps_a_foe()
    {
        var game = Start();
        var foe = Put(game, Kind("Human"), P1);
        var lockdown = Ready(game, "Sanctuary Lockdown");
        var humans = Band(game, 2, "Human");
        var other = Band(game, 1);
        Assert.Equal("2/2 1/1 1/1", $"{PT(game, humans[0])} {PT(game, other[0])} {PT(game, foe)}");
        Use(game, lockdown);
        Assert.Equal((true, 2, 0), (Is(game, foe), Tapped(game, humans), Tapped(game, other)));
    }

    [Fact]
    public void Harmonized_Trio_prepares_a_Brainstorm()
    {
        var game = Start();
        var trio = Ready(game, "Harmonized Trio // Brainstorm");
        Assert.False(CanCast(game, trio));
        Band(game, 1);
        Assert.False(Can(game, trio));
        Band(game, 1);
        Use(game, trio);
        Assert.True(CanCast(game, trio));
        ObjectId[] top = [Top(game, "Island"), Top(game, "Swamp"), Top(game, "Mountain")];
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == trio), P0);
        Settle(game);
        Assert.Equal((1, 39 + 3, 2), (Hand(game), Library(game), top.Count(x => game.P0().Library.Take(2).Contains(x))));
        Assert.False(CanCast(game, trio));
        Assert.Equal(Zone.Battlefield, In(game, trio));
    }

    [Fact]
    public void Keeper_of_the_Nine_Gales_returns_a_permanent_to_its_owner()
    {
        var game = Start(new Do("Lent"));
        var keeper = Ready(game, "Keeper of the Nine Gales");
        Assert.True(Has(game, keeper, "Flying"));
        Band(game, 2, "Bird");
        var lent = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(lent, Kind("Enchantment") with { Name = "Lent" }, P1, P0, Zone.Battlefield)));
        Use(game, keeper);
        Assert.Equal((Zone.Hand, 1, 0), (In(game, lent), Hand(game, P1), Hand(game)));
    }

    [Fact]
    public void Hand_of_Justice_may_destroy_one_of_those_it_taps()
    {
        var game = Start(new Do("White One"));
        var hand = Ready(game, "Hand of Justice");
        var white = Band(game, 3, "White");
        Use(game, hand);
        Assert.Equal((1, true), (white.Count(x => In(game, x) == Zone.Graveyard), Is(game, hand)));
    }

    [Theory]
    [InlineData("Artifact", true)]
    [InlineData("Enchantment", true)]
    [InlineData("Creature", false)]
    public void Devout_Chaplain_exiles_an_artifact_or_enchantment(string kind, bool can)
    {
        var game = Start();
        var chaplain = Ready(game, "Devout Chaplain");
        Band(game, 2, "Human");
        var it = Band(game, 1, kind, P1)[0];
        Assert.Equal(can, Try(game, chaplain));
        Assert.Equal(can ? Zone.Exile : Zone.Battlefield, In(game, it));
    }

    [Fact]
    public void Myr_Turbine_makes_a_myr_and_fetches_another()
    {
        var game = Start();
        var bear = Put(game, Bear, P0, Zone.Library);
        var superion = Put(game, "Myr Superion", P0, Zone.Library);
        var turbine = Ready(game, "Myr Turbine");
        Use(game, turbine, "create");
        var myr = Assert.Single(Tokens(game));
        Assert.Equal(("1/1  Myr", true, true), (Look(myr, game), Now(game, myr.Id).Types.Contains("Artifact"), Is(game, turbine)));
        Rest(game);
        Band(game, 4, "Myr");
        Use(game, turbine, "search");
        Assert.Equal("Battlefield,Library", Zones(game, superion, bear));
    }

    [Fact]
    public void Lathril_makes_elves_by_the_damage_and_drains_ten()
    {
        var game = Start();
        var lathril = Ready(game, "Lathril, Blade of the Elves");
        Count(game, lathril, "+1/+1", 1);
        var foe = Put(game, Bear, P1);
        Fight(game, [lathril], (foe, lathril));
        Assert.Equal((17, 3, "1/1 Green Elf Warrior"), (Life(game, P1), Tokens(game).Count, Look(Tokens(game)[0], game)));
        Hit(game, lathril, P1, 1, combat: false);
        Assert.Equal(3, Tokens(game).Count);
        Rest(game);
        Band(game, 6, "Elf");
        Assert.False(Can(game, lathril));
        Band(game, 1, "Elf");
        Use(game, lathril);
        Assert.Equal((6, 30), (Life(game, P1), Life(game)));
    }

    [Fact]
    public void The_Cabbage_Merchant_trades_in_food()
    {
        var game = Start(new Do("P1", says: "Blue"), new Do("P0"));
        var merchant = Ready(game, "The Cabbage Merchant");
        Cast(game, "Lightning Bolt");
        Next(game, P1);
        Cast(game, Giant, P1);
        Assert.Empty(Tokens(game));
        Cast(game, "Divination", P1);
        Cast(game, "Sol Ring", P1);
        Assert.Equal((2, 0), (On(game, "Food"), On(game, "Food", P1)));
        Broke(game);
        Assert.Equal((1, 2), (Makes(game, merchant, Color.Blue), Tokens(game).Count(x => x.Tapped)));
        Assert.Equal(-1, Makes(game, merchant));
        var giant = game.Find("Hill Giant", Zone.Battlefield).Id;
        Rest(game, P1);
        Fight(game, [giant]);
        Assert.Equal((17, 1), (Life(game), On(game, "Food")));
        Hit(game, giant, P0, 1, combat: false);
        Assert.Equal(1, On(game, "Food"));
    }

    [Fact]
    public void Tangle_Tumbler_is_driven_by_tokens()
    {
        var game = Start(new Do("Mine"));
        var tumbler = Cast(game, "Tangle Tumbler");
        var mine = Put(game, Creature("Mine"), P0);
        Use(game, tumbler, "counter");
        Assert.Equal((1, true, false), (Counters(game, mine), Is(game, tumbler), Now(game, tumbler).IsCreature));
        Rest(game);
        Band(game, 1, "Token");
        Assert.False(Can(game, tumbler, "becomes"));
        game.CreateToken(new TokenSpec(Predefined: "Treasure"), P0);
        Use(game, tumbler, "becomes");
        Assert.Equal((true, "6/6", true, 2), (Now(game, tumbler).IsCreature, PT(game, tumbler), Has(game, tumbler, "Vigilance"), Tokens(game).Count(x => x.Tapped)));
        Next(game, P1);
        Assert.False(Now(game, tumbler).IsCreature);
    }

    [Fact]
    public void Dermotaxi_drives_as_the_creature_it_exiled()
    {
        var game = Start(new Do("Serra Angel"));
        var angel = Put(game, "Serra Angel", P1, Zone.Graveyard);
        var bolt = Put(game, "Lightning Bolt", P1, Zone.Graveyard);
        var taxi = Cast(game, "Dermotaxi");
        Assert.Equal(("Exile,Graveyard", false), (Zones(game, angel, bolt), Now(game, taxi).IsCreature));
        Band(game, 2);
        Use(game, taxi);
        var now = Now(game, taxi);
        Assert.Equal(("4/4", true, "Angel Vehicle", true, true), (PT(game, taxi), Has(game, taxi, "Flying"), string.Join(" ", now.Subtypes.Order()), now.Types.Contains("Artifact"), now.IsCreature));
        Assert.Equal("Serra Angel", game.State.Object(taxi).Card.Name);
        Next(game, P1);
        Assert.Equal(("Dermotaxi", false), (game.State.Object(taxi).Card.Name, Now(game, taxi).IsCreature));
    }

    [Fact]
    public void Dermotaxi_without_an_exiled_card_stays_what_it_is()
    {
        var game = Start();
        var taxi = Cast(game, "Dermotaxi");
        Band(game, 2);
        Use(game, taxi);
        Assert.Equal(("Dermotaxi", false), (game.State.Object(taxi).Card.Name, Now(game, taxi).IsCreature));
    }

    [Fact]
    public void Deathless_Ancient_is_called_back_by_three_vampires()
    {
        var game = Start();
        var ancient = Ready(game, "Deathless Ancient");
        Assert.True(Has(game, ancient, "Flying"));
        Band(game, 3, "Vampire");
        Assert.False(Can(game, ancient));
        Dies(game, ancient);
        Assert.True(Can(game, ancient));
        Tap(game, game.Find("Vampire One").Id);
        Assert.False(Can(game, ancient));
        Rest(game);
        Use(game, ancient);
        Assert.Equal((Zone.Hand, 3), (In(game, ancient), game.State.Battlefield.Count(x => x.Tapped)));
    }

    [Fact]
    public void Gravespawn_Sovereign_raises_a_creature_from_any_graveyard()
    {
        var game = Start();
        var sovereign = Cast(game, "Gravespawn Sovereign");
        Band(game, 4, "Zombie");
        var giant = Put(game, Giant, P1, Zone.Graveyard);
        Use(game, sovereign);
        Assert.Equal((Zone.Battlefield, P0, P1, true), (In(game, giant), game.State.Object(giant).Controller, game.State.Object(giant).Owner, Is(game, sovereign)));
    }

    [Fact]
    public void Whirler_Rogue_slips_a_creature_past_the_blockers()
    {
        var game = Start(new Do("Mine"));
        var rogue = Ready(game, "Whirler Rogue");
        var thopters = Tokens(game);
        Assert.Equal((2, "1/1  Thopter", true, true), (thopters.Count, Look(thopters[0], game), Has(game, thopters[0].Id, "Flying"), Now(game, thopters[0].Id).Types.Contains("Artifact")));
        var mine = Put(game, Creature("Mine"), P0);
        var foe = Put(game, Bear, P1);
        Use(game, rogue);
        Assert.Equal(2, Tapped(game, thopters[0].Id, thopters[1].Id));
        Fight(game, [mine], (foe, mine));
        Assert.Equal(18, Life(game, P1));
        Next(game, P1);
        Next(game, P0);
        Rest(game);
        Fight(game, [mine], (foe, mine));
        Assert.Equal(18, Life(game, P1));
    }

    [Fact]
    public void Voice_of_the_Woods_calls_an_elemental()
    {
        var game = Start();
        var voice = Cast(game, "Voice of the Woods");
        Band(game, 4, "Elf");
        Use(game, voice);
        var token = Assert.Single(Tokens(game));
        Assert.Equal(("7/7 Green Elemental", true), (Look(token, game), Has(game, token.Id, "Trample")));
    }

    [Fact]
    public void Prosperous_Partnership_turns_citizens_into_treasure()
    {
        var game = Start();
        var partnership = Cast(game, "Prosperous Partnership");
        Assert.Equal((2, "1/1 WhiteGreen Citizen"), (Tokens(game).Count, Look(Tokens(game)[0], game)));
        Assert.False(Can(game, partnership));
        Band(game, 1);
        Use(game, partnership);
        Assert.Equal((1, 3), (On(game, "Treasure"), game.State.Battlefield.Count(x => x.Tapped)));
    }

    [Theory]
    [InlineData("P1", 19, 0)]
    [InlineData("Foe", 20, 1)]
    public void Ghirapur_Aether_Grid_shocks_anything(string target, int life, int damage)
    {
        var game = Start(new Do(target));
        var grid = Cast(game, "Ghirapur Aether Grid");
        var foe = Put(game, Creature("Foe", 2, 4), P1);
        Band(game, 2, "Artifact");
        Use(game, grid);
        Assert.Equal((life, damage), (Life(game, P1), game.State.Object(foe).Damage));
    }

    [Fact]
    public void Catapult_Squad_shoots_who_fights()
    {
        var game = Start();
        var squad = Cast(game, "Catapult Squad");
        var soldier = Band(game, 1, "Soldier")[0];
        var foe = Put(game, Creature("Foe", 1, 5), P1);
        var idle = Put(game, Creature("Idle", 1, 5), P1);
        var mine = Put(game, Creature("Mine", 1, 5), P0);
        Assert.False(Can(game, squad));
        Combat(game, Step.BeginCombat, [mine]);
        Combat(game, Step.DeclareAttackers, [mine]);
        Combat(game, Step.DeclareBlockers, [mine], (foe, mine));
        Use(game, squad);
        Assert.Equal((2, 0, 2), (game.State.Object(foe).Damage, game.State.Object(idle).Damage, Tapped(game, squad, soldier)));
    }

    [Fact]
    public void Sunshot_Militia_shoots_at_sorcery_speed()
    {
        var game = Start();
        var militia = Cast(game, "Sunshot Militia");
        Band(game, 1, "Artifact");
        Begin(game, Step.BeginCombat);
        Assert.False(Can(game, militia));
        Combat(game, Step.Main2, []);
        Use(game, militia);
        Assert.Equal((19, 20), (Life(game, P1), Life(game)));
    }

    [Fact]
    public void Skirk_Fire_Marshal_burns_all_but_itself()
    {
        var game = Start();
        var marshal = Cast(game, "Skirk Fire Marshal");
        var goblins = Band(game, 4, "Goblin");
        var foe = Put(game, Creature("Foe", 10, 10), P1);
        var giant = Put(game, Creature("Giant", 11, 11), P1);
        Use(game, marshal);
        Assert.Equal((10, 10, "Battlefield,Graveyard,Graveyard,Battlefield"), (Life(game), Life(game, P1), Zones(game, marshal, goblins[0], foe, giant)));
        Assert.Equal((0, 10), (game.State.Object(marshal).Damage, game.State.Object(giant).Damage));
    }

    [Theory]
    [InlineData("Artifact", true)]
    [InlineData("Enchantment", true)]
    [InlineData("Creature", false)]
    public void Nullmage_Shepherd_destroys_an_artifact_or_enchantment(string kind, bool can)
    {
        var game = Start();
        var shepherd = Cast(game, "Nullmage Shepherd");
        Band(game, 3);
        var it = Band(game, 1, kind, P1)[0];
        Assert.Equal(can, Try(game, shepherd));
        Assert.Equal(can ? Zone.Graveyard : Zone.Battlefield, In(game, it));
    }

    [Fact]
    public void Catapult_Master_exiles_a_creature()
    {
        var game = Start();
        var master = Cast(game, "Catapult Master");
        Band(game, 4, "Soldier");
        var foe = Put(game, "Darksteel Colossus", P1);
        Use(game, master);
        Assert.Equal(Zone.Exile, In(game, foe));
    }

    [Fact]
    public void Gilt_Leaf_Archdruid_takes_all_the_lands()
    {
        var game = Start(new Do("P1"));
        var archdruid = Cast(game, "Gilt-Leaf Archdruid");
        Assert.Equal(0, Hand(game));
        Cast(game, "Llanowar Elves");
        Assert.Equal(1, Hand(game));
        Cast(game, Giant);
        Assert.Equal(1, Hand(game));
        Band(game, 5, "Druid");
        ObjectId[] lands = [Put(game, "Island", P1), Put(game, "Overgrown Tomb", P1)];
        var ring = Put(game, "Sol Ring", P1);
        Use(game, archdruid);
        Assert.Equal((P0, P0, P1), (game.State.Object(lands[0]).Controller, game.State.Object(lands[1]).Controller, game.State.Object(ring).Controller));
        Dies(game, archdruid);
        Next(game, P1);
        Assert.Equal(P0, game.State.Object(lands[0]).Controller);
    }

    [Fact]
    public void Ancestors_Prophet_gains_ten()
    {
        var game = Start();
        var prophet = Cast(game, "Ancestor's Prophet");
        Band(game, 4, "Cleric");
        Use(game, prophet);
        Assert.Equal((30, 20), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData(true, Zone.Library)]
    [InlineData(false, Zone.Graveyard)]
    public void Larder_Zombie_surveils(bool keep, Zone zone)
    {
        var game = Start(new Do(few: keep));
        var larder = Cast(game, "Larder Zombie");
        Assert.True(Has(game, larder, "Defender"));
        Band(game, 2);
        var top = Top(game, Bear);
        Use(game, larder);
        Assert.Equal((zone, 0), (In(game, top), Hand(game)));
    }

    [Fact]
    public void Siege_Zombie_costs_the_opponent_a_life()
    {
        var game = Start();
        var siege = Cast(game, "Siege Zombie");
        Band(game, 2);
        Use(game, siege);
        Assert.Equal((19, 20), (Life(game, P1), Life(game)));
    }

    [Fact]
    public void Persistent_Petitioners_mill_one_or_twelve()
    {
        var game = Start(new Do("P1"));
        var first = Ready(game, "Persistent Petitioners");
        Use(game, first, "mills a card");
        Assert.Equal((39, true), (Library(game, P1), Is(game, first)));
        for (var i = 0; i < 3; i++) Put(game, "Persistent Petitioners");
        Assert.False(Can(game, first, "twelve"));
        Rest(game);
        Use(game, first, "twelve");
        Assert.Equal((27, 40), (Library(game, P1), Library(game)));
    }

    [Fact]
    public void Crookclaw_Elder_draws_for_birds_and_lifts_for_wizards()
    {
        var game = Start(new Do("Mine"));
        var elder = Cast(game, "Crookclaw Elder");
        Assert.True(Has(game, elder, "Flying"));
        Band(game, 1, "Bird");
        Use(game, elder, "draw");
        Assert.Equal(1, Hand(game));
        Rest(game);
        Band(game, 1, "Wizard");
        var mine = Put(game, Creature("Mine"), P0);
        Use(game, elder, "flying");
        Assert.True(Has(game, mine, "Flying"));
        Next(game, P1);
        Assert.False(Has(game, mine, "Flying"));
    }

    [Fact]
    public void Goldfury_Strider_urges_a_creature_on()
    {
        var game = Start(new Do("Mine"));
        var strider = Cast(game, "Goldfury Strider");
        Assert.True(Has(game, strider, "Trample"));
        var mine = Put(game, Creature("Mine"), P0);
        Begin(game, Step.BeginCombat);
        Assert.False(Can(game, strider));
        Combat(game, Step.Main2, []);
        Use(game, strider);
        Assert.Equal("4/2", PT(game, mine));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Fact]
    public void Root_Kin_Ally_is_convoked_and_grows()
    {
        var game = Start();
        var helpers = Band(game, 6);
        var ally = Put(game, "Root-Kin Ally", P0, Zone.Hand);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == ally), P0);
        Settle(game);
        Assert.Equal((Zone.Battlefield, 6), (In(game, ally), Tapped(game, helpers)));
        Rest(game);
        Use(game, ally);
        Use(game, ally);
        Assert.Equal("7/7", PT(game, ally));
        Next(game, P1);
        Assert.Equal("3/3", PT(game, ally));
    }

    [Fact]
    public void Kumena_leads_the_merfolk()
    {
        var game = Start();
        var kumena = Ready(game, "Kumena, Tyrant of Orazca");
        Assert.False(Can(game, kumena));
        var merfolk = Band(game, 4, "Merfolk");
        var bear = Put(game, Bear, P0);
        var theirs = Band(game, 1, "Merfolk", P1)[0];
        Use(game, kumena, "blocked");
        Assert.Equal((1, false), (Tapped(game, merfolk), Is(game, kumena)));
        Rest(game);
        Use(game, kumena, "draw");
        Assert.Equal(1, Hand(game));
        Rest(game);
        Use(game, kumena, "counter");
        Assert.Equal("3/5 2/2 2/2 2/2 2/2 2/2 1/1", $"{PT(game, kumena)} {string.Join(" ", merfolk.Select(x => PT(game, x)))} {PT(game, bear)} {PT(game, theirs)}");
        Rest(game);
        Fight(game, [kumena], (theirs, kumena));
        Assert.Equal(17, Life(game, P1));
    }

    [Fact]
    public void Captivating_Vampire_makes_the_creature_a_vampire_of_its_own()
    {
        var game = Start();
        var foe = Put(game, Creature("Foe"), P1);
        var vampire = Cast(game, "Captivating Vampire");
        var band = Band(game, 4, "Vampire");
        Assert.Equal("2/2 2/2", $"{PT(game, vampire)} {PT(game, band[0])}");
        Use(game, vampire);
        Assert.Equal((P0, "3/3", "Bear Vampire"), (game.State.Object(foe).Controller, PT(game, foe), string.Join(" ", Now(game, foe).Subtypes.Order())));
        Dies(game, vampire);
        Next(game, P1);
        Assert.Equal((P0, "2/2", "Bear Vampire"), (game.State.Object(foe).Controller, PT(game, foe), string.Join(" ", Now(game, foe).Subtypes.Order())));
    }

    static void Arrives(Game game, string name, PlayerId? whose = null)
    {
        Put(game, name, whose);
        game.CheckStateAndTriggers();
        Assert.Single(game.State.Stack);
    }

    [Fact]
    public void Kirol_copies_a_trigger_of_yours_once_a_turn()
    {
        var game = Start(new InTurn());
        var kirol = Cast(game, "Kirol, Attentive First-Year");
        Band(game, 5);
        Assert.False(Can(game, kirol));
        Arrives(game, "Elvish Visionary", P1);
        Assert.False(Can(game, kirol));
        Settle(game);
        Arrives(game, "Elvish Visionary");
        Use(game, kirol);
        Assert.Equal((2, 1), (Hand(game), Hand(game, P1)));
        Arrives(game, "Elvish Visionary");
        Assert.False(Can(game, kirol));
        Settle(game);
        Next(game, P1);
        Arrives(game, "Elvish Visionary");
        Assert.True(Can(game, kirol));
    }

    [Fact]
    public void Kirol_gives_the_copy_another_target()
    {
        var game = Start(new InTurn("One", "Two"));
        var kirol = Cast(game, "Kirol, Attentive First-Year");
        Band(game, 1);
        ObjectId[] foes = [Put(game, Creature("One"), P1), Put(game, Creature("Two"), P1), Put(game, Creature("Three"), P1)];
        Arrives(game, "Flametongue Kavu");
        Use(game, kirol);
        Assert.Equal("Graveyard,Graveyard,Battlefield", Zones(game, foes));
    }

    [Fact]
    public void Warden_of_the_Inner_Sky_flies_with_three_counters_of_any_kind()
    {
        var game = Start(new Do(few: true));
        var warden = Cast(game, "Warden of the Inner Sky");
        Band(game, 1, "Artifact");
        Band(game, 1);
        Begin(game, Step.BeginCombat);
        Assert.False(Can(game, warden));
        Combat(game, Step.Main2, []);
        Use(game, warden);
        Assert.Equal((1, "2/3", 3), (Counters(game, warden), PT(game, warden), game.State.Battlefield.Count(x => x.Tapped)));
        Assert.Contains(game.Log, x => x is Scryed { Surveil: false } scryed && scryed.Player == P0);
        Count(game, warden, "charge", 1);
        Assert.False(Has(game, warden, "Flying"));
        Count(game, warden, "charge", 1);
        Assert.Equal((true, true), (Has(game, warden, "Flying"), Has(game, warden, "Vigilance")));
        Count(game, warden, "charge", -1);
        Assert.False(Has(game, warden, "Vigilance"));
    }

    [Fact]
    public void Kithkeeper_counts_the_colors_of_your_permanents()
    {
        var game = Start();
        Put(game, Kind("Red"), P0);
        Put(game, Creature("Gold", cost: "{R}{G}"), P0);
        Put(game, Kind("Blue"), P1);
        Put(game, "Island");
        var keeper = Cast(game, "Kithkeeper");
        Assert.Equal((3, "1/1 WhiteGreen Kithkin"), (Tokens(game).Count, Look(Tokens(game)[0], game)));
        Use(game, keeper);
        Assert.Equal(("6/3", true), (PT(game, keeper), Has(game, keeper, "Flying")));
        Next(game, P1);
        Assert.Equal(("3/3", false), (PT(game, keeper), Has(game, keeper, "Flying")));
    }

    [Fact]
    public void Baylen_the_Haymaker_hauls_with_tokens()
    {
        var game = Start(new Do(says: "Black"));
        var baylen = Cast(game, "Baylen, the Haymaker");
        Broke(game);
        Band(game, 2);
        var tokens = Band(game, 1, "Token");
        Assert.Equal(-1, Makes(game, baylen));
        tokens = [.. tokens, .. Band(game, 3, "Token")];
        Assert.Equal((1, 2), (Makes(game, baylen, Color.Black), Tapped(game, tokens)));
        Rest(game);
        Use(game, baylen, "draw");
        Assert.Equal((1, 3), (Hand(game), Tapped(game, tokens)));
        Rest(game);
        Use(game, baylen, "counter");
        Assert.Equal((3, "7/6", true, 4), (Counters(game, baylen), PT(game, baylen), Has(game, baylen, "Trample"), Tapped(game, tokens)));
        Next(game, P1);
        Assert.Equal(("7/6", false), (PT(game, baylen), Has(game, baylen, "Trample")));
    }

    [Fact]
    public void Benthicore_untaps_behind_a_shroud()
    {
        var game = Start();
        var benthicore = Cast(game, "Benthicore");
        Assert.Equal((2, "1/1 Blue Merfolk Wizard"), (Tokens(game).Count, Look(Tokens(game)[0], game)));
        Tap(game, benthicore);
        Use(game, benthicore);
        Assert.Equal((false, true, 2), (Is(game, benthicore), Has(game, benthicore, "Shroud"), Tokens(game).Count(x => x.Tapped)));
        Assert.False(Can(game, benthicore));
        Next(game, P1);
        Assert.False(Has(game, benthicore, "Shroud"));
    }

    [Theory]
    [InlineData("P1", 35, 40, 5)]
    [InlineData("P0", 40, 35, 5)]
    public void Supreme_Inquisitor_exiles_five_of_a_library(string whose, int theirs, int mine, int exiled)
    {
        var game = Start(new Do(whose));
        var inquisitor = Cast(game, "Supreme Inquisitor");
        Band(game, 4, "Wizard");
        Use(game, inquisitor);
        Assert.Equal((theirs, mine, exiled), (Library(game, P1), Library(game), game.P0().Exile.Count + game.P1().Exile.Count));
        Assert.Contains(game.Log, x => x is LibraryShuffled shuffled && shuffled.Player == (whose == "P1" ? P1 : P0));
    }

    [Fact]
    public void Shacklegeist_blocks_only_fliers_and_taps_what_isnt_yours()
    {
        var game = Start();
        var mine = Put(game, Creature("Mine"), P0);
        var geist = Cast(game, "Shacklegeist");
        Band(game, 1, "Spirit");
        Assert.False(Can(game, geist));
        var foe = Put(game, Creature("Foe"), P1);
        Use(game, geist);
        Assert.Equal((true, false), (Is(game, foe), Is(game, mine)));
        Next(game, P1);
        Rest(game);
        Rest(game, P1);
        Fight(game, [foe], (geist, foe));
        Assert.Equal(18, Life(game));
        var angel = Put(game, "Serra Angel", P1);
        Combat(game, Step.Main2, []);
        Fight(game, [angel], (geist, angel));
        Assert.Equal((18, Zone.Graveyard), (Life(game), In(game, geist)));
    }

    [Theory]
    [InlineData("Island")]
    [InlineData("Sol Ring")]
    public void Aphetto_Grifter_taps_any_permanent(string name)
    {
        var game = Start();
        var grifter = Cast(game, "Aphetto Grifter");
        Band(game, 1, "Wizard");
        var it = Put(game, name, P1);
        Use(game, grifter);
        Assert.True(Is(game, it));
    }

    [Fact]
    public void Clock_of_Omens_untaps_an_artifact()
    {
        var game = Start(new Do("Sol Ring"));
        var clock = Cast(game, "Clock of Omens");
        var ring = Put(game, "Sol Ring");
        Tap(game, ring);
        var widget = Band(game, 1, "Artifact")[0];
        Use(game, clock);
        Assert.Equal((false, 2), (Is(game, ring), Tapped(game, clock, widget)));
    }

    [Fact]
    public void Altar_Golem_is_as_big_as_the_crowd_and_needs_it_to_untap()
    {
        var game = Start();
        Band(game, 2, of: P1);
        var golem = Cast(game, "Altar Golem");
        var extra = Band(game, 2);
        Assert.Equal(("5/5", true), (PT(game, golem), Has(game, golem, "Trample")));
        Tap(game, golem, extra[0]);
        Next(game, P1);
        Next(game, P0);
        Combat(game, Step.Untap, []);
        Assert.Equal((true, false), (Is(game, golem), Is(game, extra[0])));
        Begin(game, Step.Main1);
        Band(game, 2);
        Assert.False(Can(game, golem));
        Band(game, 1);
        Use(game, golem);
        Assert.Equal((false, 5, "8/8"), (Is(game, golem), game.State.Battlefield.Count(x => x.Tapped), PT(game, golem)));
    }

    [Theory]
    [InlineData(2, 2, true)]
    [InlineData(2, 3, false)]
    [InlineData(0, 0, true)]
    public void Aryel_destroys_up_to_the_power_of_her_knights(int x, int power, bool dies)
    {
        var game = Start(new Do("Foe", number: x));
        var aryel = Ready(game, "Aryel, Knight of Windgrace");
        Assert.True(Has(game, aryel, "Vigilance"));
        Use(game, aryel, "create");
        var token = Assert.Single(Tokens(game));
        Assert.Equal(("2/2 White Knight", true), (Look(token, game), Has(game, token.Id, "Vigilance")));
        Rest(game);
        var knights = Band(game, 2, "Knight");
        var foe = Put(game, Creature("Foe", power, 4), P1);
        Put(game, Creature("Small", 0, 4), P1);
        Use(game, aryel, "destroy");
        Assert.Equal((dies ? Zone.Graveyard : Zone.Battlefield, x, true), (In(game, foe), Tapped(game, [.. knights, token.Id]), Is(game, aryel)));
    }

    [Fact]
    public void Secluded_Starforge_arms_a_creature_with_the_artifacts_tapped()
    {
        var game = Start(new Do("Mine", number: 2));
        var forge = Land(game, "Secluded Starforge");
        Assert.Equal(1, Makes(game, forge));
        Rest(game);
        Use(game, forge, "create");
        Assert.Equal("2/2  Robot", Look(Assert.Single(Tokens(game)), game));
        Assert.Contains("Artifact", Now(game, Tokens(game)[0].Id).Types);
        Rest(game);
        var widgets = Band(game, 2, "Artifact");
        var mine = Put(game, Creature("Mine"), P0);
        Begin(game, Step.BeginCombat);
        Assert.False(Can(game, forge, "+x/+0"));
        Combat(game, Step.Main2, []);
        Use(game, forge, "+x/+0");
        Assert.Equal(("4/2", 2, true), (PT(game, mine), Tapped(game, [.. widgets, Tokens(game)[0].Id]), Is(game, forge)));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Theory]
    [InlineData(3, 1, 2)]
    [InlineData(1, 1, 0)]
    [InlineData(0, 0, 0)]
    public void Glacian_looks_as_deep_as_the_artifacts_tapped(int x, int hand, int graveyard)
    {
        var game = Start(new Do(number: x));
        var glacian = Ready(game, "Glacian, Powerstone Engineer");
        var widgets = Band(game, 4, "Artifact");
        Use(game, glacian);
        Assert.Equal((hand, graveyard, 40 - x, x), (Hand(game), game.P0().Graveyard.Count, Library(game), Tapped(game, widgets)));
    }

    [Fact]
    public void Rangers_Hawk_scouts_a_dungeon()
    {
        var game = Start();
        Band(game, 1);
        var hawk = Cast(game, "Ranger's Hawk");
        Assert.Equal((true, false), (Has(game, hawk, "Flying"), Can(game, hawk)));
        Rest(game);
        Begin(game, Step.BeginCombat);
        Assert.False(Can(game, hawk));
        Combat(game, Step.Main2, []);
        Use(game, hawk);
        Assert.Equal((1, true), (game.P0().DungeonRoom, game.P0().Dungeon is not null));
        Rest(game);
        Use(game, hawk);
        Assert.NotEqual(1, game.P0().DungeonRoom);
    }

    [Fact]
    public void Dungeon_Descent_is_led_by_a_legend()
    {
        var game = Start();
        var descent = Land(game, "Dungeon Descent");
        Assert.True(Is(game, descent));
        Rest(game);
        Assert.Equal(1, Makes(game, descent));
        Rest(game);
        Band(game, 2);
        Assert.False(Can(game, descent));
        var legend = Put(game, Hound, P0);
        Begin(game, Step.BeginCombat);
        Assert.False(Can(game, descent));
        Combat(game, Step.Main2, []);
        Use(game, descent);
        Assert.Equal((1, true, true), (game.P0().DungeonRoom, Is(game, legend), Is(game, descent)));
    }

    [Fact]
    public void Network_Terminal_loots()
    {
        var game = Start();
        var terminal = Cast(game, "Network Terminal");
        Broke(game);
        Assert.Equal(1, Makes(game, terminal, Color.Red));
        Rest(game);
        var widget = Band(game, 1, "Artifact")[0];
        Use(game, terminal);
        Assert.Equal((0, 1, 39, 2), (Hand(game), game.P0().Graveyard.Count, Library(game), Tapped(game, terminal, widget)));
    }

    [Fact]
    public void Wanderbrine_Trapper_taps_an_opponents_creature()
    {
        var game = Start();
        var trapper = Ready(game, "Wanderbrine Trapper");
        Band(game, 1);
        Assert.False(Can(game, trapper));
        var foe = Put(game, Creature("Foe"), P1);
        Use(game, trapper);
        Assert.Equal((true, true), (Is(game, foe), Is(game, trapper)));
    }

    [Fact]
    public void Black_Oak_of_Odunos_grows_for_another_creature()
    {
        var game = Start();
        var oak = Cast(game, "Black Oak of Odunos");
        Assert.True(Has(game, oak, "Defender"));
        Assert.False(Can(game, oak));
        Band(game, 1);
        Use(game, oak);
        Assert.Equal(("1/6", false), (PT(game, oak), Is(game, oak)));
        Next(game, P1);
        Assert.Equal("0/5", PT(game, oak));
    }

    [Theory]
    [InlineData("first strike")]
    [InlineData("vigilance")]
    [InlineData("trample")]
    public void Veteran_Warleader_gains_the_ability_you_choose(string choice)
    {
        var game = Start(new Do(says: choice));
        Band(game, 3, of: P1);
        var warleader = Cast(game, "Veteran Warleader");
        Assert.Equal(("1/1", false), (PT(game, warleader), Can(game, warleader)));
        Band(game, 1, "Ally");
        Assert.Equal("2/2", PT(game, warleader));
        Use(game, warleader);
        foreach (var keyword in new[] { "First strike", "Vigilance", "Trample" })
            Assert.Equal(keyword.Equals(choice, StringComparison.OrdinalIgnoreCase), Now(game, warleader).Keywords.Any(x => x.Replace(" ", "").Equals(keyword.Replace(" ", ""), StringComparison.OrdinalIgnoreCase)));
        Next(game, P1);
        Assert.Empty(Now(game, warleader).Keywords);
    }

    [Fact]
    public void Shadow_Stinger_kills_what_it_touches_and_mills_three()
    {
        var game = Start();
        var stinger = Ready(game, "Shadow Stinger");
        Assert.False(Can(game, stinger));
        Band(game, 1, "Rogue");
        Fight(game, [stinger]);
        Assert.Equal((19, 37), (Life(game, P1), Library(game, P1)));
        Rest(game);
        Use(game, stinger);
        var foe = Put(game, Creature("Foe", 1, 9), P1);
        Combat(game, Step.Main2, []);
        Fight(game, [stinger], (foe, stinger));
        Assert.Equal((Zone.Graveyard, 37), (In(game, foe), Library(game, P1)));
        Next(game, P1);
        Assert.False(Has(game, stinger, "Deathtouch"));
    }

    [Fact]
    public void Selesnya_Evangel_makes_a_saproling()
    {
        var game = Start();
        var evangel = Ready(game, "Selesnya Evangel");
        Assert.False(Can(game, evangel));
        var bear = Put(game, Bear, P0);
        Use(game, evangel);
        Assert.Equal(("1/1 Green Saproling", 2), (Look(Assert.Single(Tokens(game)), game), Tapped(game, bear, evangel)));
    }

    [Fact]
    public void Unerring_Sling_hurls_the_power_of_the_creature_tapped()
    {
        var game = Start();
        var sling = Cast(game, "Unerring Sling");
        var thrower = Put(game, Creature("Thrower", 3, 3), P0);
        var angel = Put(game, "Serra Angel", P1);
        var bear = Put(game, Bear, P1);
        Assert.False(Can(game, sling));
        Next(game, P1);
        Combat(game, Step.BeginCombat, [bear]);
        Combat(game, Step.DeclareAttackers, [bear]);
        Assert.False(Can(game, sling));
        Combat(game, Step.EndCombat, []);
        Combat(game, Step.Main2, []);
        Combat(game, Step.BeginCombat, [angel]);
        Combat(game, Step.DeclareAttackers, [angel]);
        Use(game, sling);
        Assert.Equal((3, true, true), (game.State.Object(angel).Damage, Is(game, thrower), Is(game, sling)));
    }

    [Fact]
    public void Revelsong_Horn_cheers_a_creature()
    {
        var game = Start(new Do("Mine"));
        var horn = Cast(game, "Revelsong Horn");
        var mine = Put(game, Creature("Mine"), P0);
        Use(game, horn);
        Assert.Equal(("3/3", 2), (PT(game, mine), Tapped(game, mine, horn)));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Fact]
    public void Dune_Diviner_gains_life_for_a_desert()
    {
        var game = Start();
        var diviner = Cast(game, "Dune Diviner");
        Put(game, "Island");
        Assert.False(Can(game, diviner));
        var desert = Put(game, "Desert");
        Use(game, diviner);
        Assert.Equal((21, true, false), (Life(game), Is(game, desert), Is(game, diviner)));
    }

    [Fact]
    public void Aura_of_Dominion_untaps_the_enchanted_creature()
    {
        var game = Start(new Do("Mine"));
        var mine = Put(game, Creature("Mine"), P0);
        var aura = Cast(game, "Aura of Dominion");
        Assert.Equal(mine, game.State.Object(aura).AttachedTo);
        Assert.True(Can(game, aura));
        Use(game, aura);
        Assert.False(Is(game, mine));
        Tap(game, mine);
        Assert.False(Can(game, aura));
        var other = Band(game, 1)[0];
        Use(game, aura);
        Assert.Equal((false, true), (Is(game, mine), Is(game, other)));
    }

    [Fact]
    public void Chosen_of_Markov_becomes_the_servant()
    {
        var game = Start();
        var chosen = Ready(game, "Chosen of Markov // Markov's Servant");
        var vampire = Band(game, 1, "Vampire")[0];
        Use(game, chosen);
        Assert.Equal(("Markov's Servant", "4/4", 2, true), (game.State.Object(chosen).Card.Name, PT(game, chosen), Tapped(game, chosen, vampire), Now(game, chosen).Subtypes.Contains("Vampire")));
    }

    [Fact]
    public void Relic_of_Legends_draws_mana_from_a_legend()
    {
        var game = Start(new Do(says: "Blue"));
        var relic = Cast(game, "Relic of Legends");
        Broke(game);
        Assert.Equal((1, true), (Makes(game, relic, Color.White), Is(game, relic)));
        Band(game, 1);
        Put(game, "Mox Amber");
        Assert.Equal(-1, Makes(game, relic));
        var hound = Put(game, Hound, P0);
        Assert.Equal((1, true), (Makes(game, relic, Color.Blue), Is(game, hound)));
    }

    [Fact]
    public void Zombie_Trailblazer_walks_through_the_swamp_it_makes()
    {
        var game = Start(new Do("Island|Mine"));
        var island = Put(game, "Island", P1);
        var mine = Put(game, Creature("Mine"), P0);
        var foe = Put(game, Bear, P1);
        var trailblazer = Ready(game, "Zombie Trailblazer");
        Band(game, 1, "Zombie");
        Use(game, trailblazer, "land");
        Assert.Equal("Swamp", string.Join(" ", Now(game, island).Subtypes));
        Use(game, trailblazer, "swampwalk");
        Assert.False(Can(game, trailblazer));
        Fight(game, [mine], (foe, mine));
        Assert.Equal(18, Life(game, P1));
        Next(game, P1);
        Assert.Equal("Island", string.Join(" ", Now(game, island).Subtypes));
        Next(game, P0);
        Rest(game);
        Fight(game, [mine], (foe, mine));
        Assert.Equal(18, Life(game, P1));
    }

    [Fact]
    public void Galecaster_Colossus_blows_away_what_isnt_yours_or_a_land()
    {
        var game = Start();
        var colossus = Cast(game, "Galecaster Colossus");
        Put(game, "Island", P1);
        Assert.False(Can(game, colossus));
        var ring = Put(game, "Sol Ring", P1);
        Use(game, colossus);
        Assert.Equal((Zone.Hand, 1, true), (In(game, ring), Hand(game, P1), Is(game, colossus)));
    }

    [Fact]
    public void Crackling_Perimeter_shocks_for_a_gate()
    {
        var game = Start();
        var perimeter = Cast(game, "Crackling Perimeter");
        Put(game, "Island");
        Assert.False(Can(game, perimeter));
        var gate = Put(game, "Azorius Guildgate");
        Rest(game);
        Use(game, perimeter);
        Assert.Equal((19, 20, true), (Life(game, P1), Life(game), Is(game, gate)));
    }

    [Fact]
    public void Azami_Lady_of_Scrolls_taps_wizards_for_cards()
    {
        var game = Start();
        var azami = Cast(game, "Azami, Lady of Scrolls");
        Band(game, 2);
        var wizard = Band(game, 1, "Wizard")[0];
        Use(game, azami);
        Use(game, azami);
        Assert.Equal((2, 2, false), (Hand(game), Tapped(game, azami, wizard), Can(game, azami)));
    }

    [Fact]
    public void Field_Surgeon_prevents_one()
    {
        var game = Start(new Do("Mine"));
        var surgeon = Cast(game, "Field Surgeon");
        var mine = Put(game, Creature("Mine", 2, 5), P0);
        Use(game, surgeon);
        Hit(game, surgeon, mine, 3);
        Assert.Equal(2, game.State.Object(mine).Damage);
        Hit(game, surgeon, mine, 1);
        Assert.Equal(3, game.State.Object(mine).Damage);
        Use(game, surgeon);
        Next(game, P1);
        Hit(game, surgeon, mine, 1);
        Assert.Equal(1, game.State.Object(mine).Damage);
    }

    [Fact]
    public void Mothdust_Changeling_is_everything_and_flies()
    {
        var game = Start();
        var changeling = Cast(game, "Mothdust Changeling");
        Assert.False(Has(game, changeling, "Flying"));
        Use(game, changeling);
        Assert.Equal((true, true), (Has(game, changeling, "Flying"), Is(game, changeling)));
        var azami = Put(game, "Azami, Lady of Scrolls");
        Rest(game);
        Tap(game, azami);
        Assert.True(Can(game, azami));
        Next(game, P1);
        Assert.False(Has(game, changeling, "Flying"));
    }

    [Fact]
    public void Dwarven_Bloodboiler_boils_with_dwarves_and_itself()
    {
        var game = Start(new Do("Mine"));
        var boiler = Cast(game, "Dwarven Bloodboiler");
        var mine = Put(game, Creature("Mine"), P0);
        Use(game, boiler);
        Assert.Equal(("4/2", true, false), (PT(game, mine), Is(game, boiler), Can(game, boiler)));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Theory]
    [InlineData(Zone.Library)]
    [InlineData(Zone.Graveyard)]
    public void Arachnus_Spinner_webs_a_creature(Zone from)
    {
        var game = Start();
        var spinner = Cast(game, "Arachnus Spinner");
        Assert.True(Has(game, spinner, "Reach"));
        var foe = Put(game, Creature("Foe"), P1);
        var web = Put(game, "Arachnus Web", P0, from);
        Use(game, spinner);
        Assert.Equal((Zone.Battlefield, foe, true), (In(game, web), game.State.Object(web).AttachedTo.Value, Is(game, spinner)));
        Rest(game, P1);
        Next(game, P1);
        Fight(game, [foe]);
        Assert.Equal(20, Life(game));
    }

    [Fact]
    public void Aboshan_taps_one_or_all_that_dont_fly()
    {
        var game = Start(new Do("Island"));
        var island = Put(game, "Island", P1);
        var aboshan = Cast(game, "Aboshan, Cephalid Emperor");
        Use(game, aboshan, "target");
        Assert.Equal((true, true), (Is(game, island), Is(game, aboshan)));
        Rest(game);
        Rest(game, P1);
        var mine = Put(game, Bear, P0);
        var foe = Put(game, Bear, P1);
        var angel = Put(game, "Serra Angel", P1);
        Use(game, aboshan, "all");
        Assert.Equal((3, 0), (Tapped(game, aboshan, mine, foe), Tapped(game, angel, island)));
    }

    [Theory]
    [InlineData(true, Zone.Battlefield, 1)]
    [InlineData(false, Zone.Graveyard, 2)]
    public void Patron_Wizard_counters_a_spell_that_isnt_paid_for(bool pays, Zone zone, int left)
    {
        var game = Start(null, new Do(yes: pays));
        var patron = Cast(game, "Patron Wizard");
        Assert.False(Can(game, patron));
        Next(game, P1);
        var bear = Put(game, Bear, P1, Zone.Hand);
        game.Emit(new ManaAdded(P1, Color.Green, 4));
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == bear), P1);
        Use(game, patron);
        Assert.Equal((zone, left, true), (In(game, bear), Pool(game, P1), Is(game, patron)));
    }

    [Fact]
    public void Earthcraft_untaps_a_basic_land()
    {
        var game = Start();
        var earthcraft = Cast(game, "Earthcraft");
        var creature = Cast(game, Bear);
        var tomb = Put(game, "Overgrown Tomb");
        Tap(game, tomb);
        Assert.False(Can(game, earthcraft));
        var island = Put(game, "Island");
        Tap(game, island);
        Use(game, earthcraft);
        Assert.Equal((false, true, true), (Is(game, island), Is(game, tomb), Is(game, creature)));
    }

    [Fact]
    public void Radiant_is_protected_from_the_color_chosen()
    {
        var game = Start(new Do(says: "Red"));
        var radiant = Cast(game, "Radiant, Serra Archangel");
        Assert.True(Has(game, radiant, "Flying"));
        Band(game, 1);
        Assert.False(Can(game, radiant));
        var angel = Put(game, "Serra Angel");
        Use(game, radiant);
        Assert.Equal((true, false), (Is(game, angel), Is(game, radiant)));
        bool Targeted(string spell)
        {
            var it = Put(game, spell, P1, Zone.Hand);
            Mana(game, 4, P1);
            game.Emit(new PriorityGiven(P1));
            return game.LegalActions(P1).OfType<CastSpell>().Any(x => x.Card == it);
        }
        game.MoveToZone(angel, Zone.Exile);
        game.MoveToZone(game.Find("Extra", Zone.Battlefield).Id, Zone.Exile);
        Assert.Equal((false, true), (Targeted("Skred"), Targeted("Unsummon")));
        Hit(game, Put(game, Kind("Red"), P1), radiant, 2);
        Hit(game, Put(game, Kind("Blue"), P1), radiant, 1);
        Assert.Equal(1, game.State.Object(radiant).Damage);
        Next(game, P1);
        Hit(game, Put(game, Kind("Red"), P1), radiant, 2);
        Assert.Equal(2, game.State.Object(radiant).Damage);
    }

    [Fact]
    public void Impelled_Giant_is_hurled_by_the_power_at_resolution()
    {
        var game = Start(new Do("Red One"));
        var giant = Cast(game, "Impelled Giant");
        Assert.True(Has(game, giant, "Trample"));
        Band(game, 1);
        Assert.False(Can(game, giant));
        var red = Put(game, Creature("Red One", 2, 2, cost: "{R}"), P0);
        Use(game, giant);
        Assert.Equal(("5/3", true, false), (PT(game, giant), Is(game, red), Is(game, giant)));
        Rest(game);
        Mana(game);
        game.Take(Abilities(game, giant).Single(), P0);
        Count(game, red, "+1/+1", 2);
        Settle(game);
        Assert.Equal("9/3", PT(game, giant));
        Next(game, P1);
        Assert.Equal("3/3", PT(game, giant));
    }

    [Fact]
    public void Earthlore_strengthens_a_blocker()
    {
        var game = Start(new Do("Island"));
        Put(game, "Island", P1);
        Put(game, "Plains", P1);
        var land = Put(game, "Island");
        var lore = Cast(game, "Earthlore");
        Assert.Equal(land, game.State.Object(lore).AttachedTo);
        var mine = Put(game, Creature("Mine"), P0);
        var foe = Put(game, Creature("Foe"), P1);
        Assert.False(Can(game, lore));
        Next(game, P1);
        Combat(game, Step.BeginCombat, [foe]);
        Combat(game, Step.DeclareAttackers, [foe]);
        Assert.False(Can(game, lore));
        Combat(game, Step.DeclareBlockers, [foe], (mine, foe));
        Use(game, lore);
        Assert.Equal(("3/4", "2/2", true, false), (PT(game, mine), PT(game, foe), Is(game, land), Can(game, lore)));
        Next(game, P0);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Fact]
    public void Krovikan_Plague_weakens_the_carrier_with_each_shot()
    {
        var game = Start(new Do("P1|Mine"));
        var wall = Put(game, Creature("Mine", 0, 5, "Wall"), P0);
        Put(game, Creature("Mine", 2, 9), P1);
        var plague = Put(game, "Krovikan Plague", P0, Zone.Hand);
        Assert.False(CanCast(game, plague));
        var mine = Put(game, Creature("Mine", 2, 5), P0);
        Assert.True(CanCast(game, plague));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == plague), P0);
        Settle(game);
        Assert.Equal((mine, 0), (game.State.Object(plague).AttachedTo.Value, Hand(game)));
        Use(game, plague);
        Assert.Equal((19, "2/4", 1, true, false), (Life(game, P1), PT(game, mine), Counters(game, mine, "-0/-1"), Is(game, mine), Can(game, plague)));
        Next(game, P1, Step.Upkeep);
        Assert.Equal(1, Hand(game));
        Next(game, P0, Step.Upkeep);
        Assert.Equal((1, "2/4", false), (Hand(game), PT(game, mine), Is(game, wall)));
    }

    [Fact]
    public void Natures_Chosen_untaps_once_a_turn_each_way()
    {
        var game = Start(new InTurn("Mine", "Sol Ring"));
        var mine = Put(game, Creature("Mine", cost: "{W}"), P0);
        var chosen = Cast(game, "Nature's Chosen");
        Assert.Equal(mine, game.State.Object(chosen).AttachedTo);
        Broke(game);
        Tap(game, mine);
        Assert.True(Try(game, chosen, "enchanted creature"));
        Assert.False(Is(game, mine));
        Tap(game, mine);
        Assert.Empty(Abilities(game, chosen));
        Rest(game);
        var ring = Put(game, "Sol Ring", P1);
        var other = Band(game, 1, "White")[0];
        Tap(game, ring);
        Assert.True(Try(game, chosen, "target"));
        Assert.Equal((false, true, false), (Is(game, ring), Is(game, mine), Is(game, other)));
        Rest(game);
        Assert.DoesNotContain(Abilities(game, chosen), x => x.Text.Contains("target", StringComparison.OrdinalIgnoreCase));
        Next(game, P1);
        Tap(game, mine);
        Assert.Empty(Abilities(game, chosen));
        Rest(game);
        Assert.Single(Abilities(game, chosen));
    }

    [Fact]
    public void Natures_Chosen_wants_a_white_creature_to_tap()
    {
        var game = Start(new Do("Mine|Sol Ring"));
        Put(game, Creature("Mine", cost: "{U}"), P0);
        var ring = Put(game, "Sol Ring", P1);
        var chosen = Cast(game, "Nature's Chosen");
        Tap(game, ring);
        Assert.DoesNotContain(Abilities(game, chosen), x => x.Text.Contains("target", StringComparison.OrdinalIgnoreCase));
        Assert.Single(Abilities(game, chosen));
    }

    [Fact]
    public void Halo_Fountain_untaps_for_citizens_cards_and_the_game()
    {
        var game = Start();
        var fountain = Cast(game, "Halo Fountain");
        var band = Band(game, 14);
        Tap(game, Band(game, 2, of: P1));
        Assert.False(Can(game, fountain));
        Tap(game, band[0]);
        Assert.False(Can(game, fountain, "draw"));
        Use(game, fountain, "create");
        Assert.Equal(("1/1 WhiteGreen Citizen", 0, true), (Look(Assert.Single(Tokens(game)), game), Tapped(game, band), Is(game, fountain)));
        Rest(game);
        Tap(game, band[..2]);
        Use(game, fountain, "draw");
        Assert.Equal((1, 0), (Hand(game), Tapped(game, band)));
        Rest(game);
        Tap(game, band);
        Assert.False(Can(game, fountain, "win"));
        Tap(game, Tokens(game)[0].Id);
        Mana(game);
        game.Take(Abilities(game, fountain).First(x => x.Text.Contains("win", StringComparison.OrdinalIgnoreCase)), P0);
        Assert.False(game.State.Over);
        Settle(game);
        Assert.Equal((true, P0), (game.State.Over, game.State.Winner));
    }

    [Fact]
    public void Crackleburr_burns_with_red_and_returns_with_blue()
    {
        var game = Start(new Do("P1"));
        var red = Band(game, 2, "Red");
        var burr = Cast(game, "Crackleburr");
        Assert.False(Can(game, burr));
        game.Emit(new SummoningSicknessCleared(P0));
        Use(game, burr, "3 damage");
        Assert.Equal((17, 3), (Life(game, P1), Tapped(game, [burr, .. red])));
        var foe = Put(game, Creature("Foe"), P1);
        var blue = Band(game, 2, "Blue");
        Assert.False(Can(game, burr));
        Tap(game, blue[0]);
        Assert.False(Can(game, burr));
        Tap(game, blue[1]);
        Use(game, burr, "return");
        Assert.Equal((Zone.Hand, 0, 2), (In(game, foe), Tapped(game, [burr, .. blue]), Tapped(game, red)));
    }

    [Theory]
    [InlineData("Lightning Bolt", true)]
    [InlineData("Giant Growth", true)]
    [InlineData("Unsummon", false)]
    public void Tidal_Control_counters_red_or_green(string spell, bool can)
    {
        var game = Start(new Do(), new Do("P0|Test Bear"));
        var bear = Put(game, Bear, P1);
        var tide = Cast(game, "Tidal Control");
        Broke(game);
        Assert.Empty(Abilities(game, tide));
        var it = Cast(game, spell, P1, settle: false);
        Assert.Equal(can, Try(game, tide));
        Assert.Equal((can ? 18 : 20, can ? Zone.Graveyard : Zone.Stack), (Life(game), In(game, it)));
        Assert.Equal((Zone.Battlefield, "2/2"), (In(game, bear), PT(game, bear)));
    }

    [Theory]
    [InlineData(true, 20)]
    [InlineData(false, 18)]
    public void Tidal_Control_may_be_used_by_any_player_for_life_or_mana(bool mana, int life)
    {
        var game = Start(null, new Do(says: mana ? "{2}" : "life"));
        var tide = Cast(game, "Tidal Control");
        var bear = Cast(game, Bear, settle: false);
        if (mana)
            game.Emit(new ManaAdded(P1, Color.White, 2));
        Assert.True(Try(game, tide, by: P1));
        Assert.Equal((Zone.Graveyard, life, 0, 20), (In(game, bear), Life(game, P1), Pool(game, P1), Life(game)));
    }

    [Theory]
    [InlineData(true, Zone.Battlefield)]
    [InlineData(false, Zone.Graveyard)]
    public void Tidal_Control_asks_more_each_upkeep(bool pays, Zone zone)
    {
        var game = Start(new Do(yes: pays));
        var tide = Cast(game, "Tidal Control");
        Broke(game);
        game.Emit(new ManaAdded(P0, Color.White, 6));
        Begin(game, Step.Upkeep);
        Assert.Equal((zone, pays ? 4 : 6), (In(game, tide), Pool(game)));
        if (!pays) return;
        Begin(game, Step.Upkeep);
        Assert.Equal((2, 0), (Counters(game, tide, "age"), Pool(game)));
    }

    // ---- The shards: two ways to pay -----------------------------------------------------------------------------------------

    [Theory]
    [InlineData("Skeleton Shard", Color.Black)]
    [InlineData("Granite Shard", Color.Red)]
    [InlineData("Pearl Shard", Color.White)]
    [InlineData("Heartwood Shard", Color.Green)]
    public void A_shard_is_paid_with_three_or_one_of_its_color(string name, Color color)
    {
        foreach (var (paid, amount, can) in new[] { (color, 1, true), (Color.Blue, 1, false), (Color.Blue, 2, false), (Color.Blue, 3, true) })
        {
            var game = Start();
            var shard = Cast(game, name);
            Put(game, "Myr Superion", P0, Zone.Graveyard);
            Put(game, Bear, P0);
            Broke(game);
            game.Emit(new ManaAdded(P0, paid, amount));
            Assert.Equal(can, Try(game, shard));
            Assert.Equal((can, can ? 0 : amount), (Is(game, shard), Pool(game)));
        }
    }

    [Fact]
    public void Skeleton_Shard_returns_an_artifact_creature()
    {
        var game = Start();
        var shard = Put(game, "Skeleton Shard");
        Put(game, Bear, P0, Zone.Graveyard);
        Put(game, "Sol Ring", P0, Zone.Graveyard);
        Put(game, "Myr Superion", P1, Zone.Graveyard);
        Assert.False(Can(game, shard));
        var myr = Put(game, "Myr Superion", P0, Zone.Graveyard);
        Use(game, shard);
        Assert.Equal(Zone.Hand, In(game, myr));
    }

    [Theory]
    [InlineData("P1", 19, 0)]
    [InlineData("Foe", 20, 1)]
    public void Granite_Shard_shocks_anything(string target, int life, int damage)
    {
        var game = Start(new Do(target));
        var foe = Put(game, Creature("Foe", 2, 4), P1);
        Use(game, Put(game, "Granite Shard"));
        Assert.Equal((life, damage), (Life(game, P1), game.State.Object(foe).Damage));
    }

    [Theory]
    [InlineData("P0", 19, 3)]
    [InlineData("Mine", 17, 1)]
    public void Pearl_Shard_prevents_two(string target, int life, int damage)
    {
        var game = Start(new Do(target));
        var mine = Put(game, Creature("Mine", 2, 5), P0);
        var foe = Put(game, Bear, P1);
        Use(game, Put(game, "Pearl Shard"));
        Hit(game, foe, P0, 3);
        Hit(game, foe, mine, 3);
        Assert.Equal((life, damage), (Life(game), game.State.Object(mine).Damage));
    }

    [Fact]
    public void Heartwood_Shard_gives_trample()
    {
        var game = Start(new Do("Mine"));
        var mine = Put(game, Creature("Mine"), P0);
        Use(game, Put(game, "Heartwood Shard"));
        Assert.True(Has(game, mine, "Trample"));
        Next(game, P1);
        Assert.False(Has(game, mine, "Trample"));
    }

    // ---- Keyword costs ---------------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData("Untap", true)]
    [InlineData(null, false)]
    public void Hedge_Whisperer_animates_a_land_while_it_stays_tapped(string no, bool stays)
    {
        var game = Start(new Do("Island", no: no));
        var whisperer = Ready(game, "Hedge Whisperer");
        var island = Put(game, "Island");
        var evidence = Put(game, Bear, P0, Zone.Graveyard);
        Assert.False(Can(game, whisperer));
        Put(game, Bear, P0, Zone.Graveyard);
        Begin(game, Step.BeginCombat);
        Assert.False(Can(game, whisperer));
        Combat(game, Step.Main2, []);
        Use(game, whisperer);
        var now = Now(game, island);
        Assert.Equal(("5/5", "Boar Island Plant", true, true, true), (PT(game, island), string.Join(" ", now.Subtypes.Order()), now.IsCreature, now.Types.Contains("Land"), Has(game, island, "Haste")));
        Assert.Equal((Color.Green, Zone.Exile, 0), (now.Colors.Single(), In(game, evidence), game.P0().Graveyard.Count));
        Next(game, P1);
        Assert.True(Now(game, island).IsCreature);
        Next(game, P0);
        Combat(game, Step.Untap, []);
        Assert.Equal((stays, stays), (Is(game, whisperer), Now(game, island).IsCreature));
    }

    [Fact]
    public void Hedge_Whisperer_gone_animates_nothing()
    {
        var game = Start(new Do("Island"));
        var whisperer = Ready(game, "Hedge Whisperer");
        var island = Put(game, "Island");
        Put(game, Giant, P0, Zone.Graveyard);
        Mana(game);
        game.Take(Abilities(game, whisperer).Single(), P0);
        game.MoveToZone(whisperer, Zone.Graveyard);
        Settle(game);
        Assert.False(Now(game, island).IsCreature);
    }

    [Fact]
    public void Evershrikes_Gift_comes_back_for_a_blight()
    {
        var game = Start(new Do("Mine"));
        var mine = Put(game, Creature("Mine", 2, 3), P0);
        var gift = Cast(game, "Evershrike's Gift");
        Assert.Equal(("3/3", true, false), (PT(game, mine), Has(game, mine, "Flying"), Can(game, gift)));
        Dies(game, gift);
        Begin(game, Step.BeginCombat);
        Assert.False(Can(game, gift));
        Combat(game, Step.Main2, []);
        Use(game, gift);
        Assert.Equal((Zone.Hand, "0/1", 2), (In(game, gift), PT(game, mine), Counters(game, mine, "-1/-1")));
        Dies(game, gift);
        Use(game, gift);
        Assert.Equal((Zone.Hand, Zone.Graveyard), (In(game, gift), In(game, mine)));
        Dies(game, gift);
        Put(game, Bear, P1);
        Assert.False(Can(game, gift));
    }

    [Theory]
    [InlineData(1, 1, 1, 39)]
    [InlineData(0, 0, 0, 40)]
    public void Gristle_Glutton_draws_only_for_a_discard(int held, int hand, int graveyard, int library)
    {
        var game = Start(new Do("Gristle Glutton"));
        var glutton = Ready(game, "Gristle Glutton");
        for (var i = 0; i < held; i++) Put(game, Bear, P0, Zone.Hand);
        Use(game, glutton);
        Assert.Equal((hand, graveyard, library), (Hand(game), game.P0().Graveyard.Count, Library(game)));
        Assert.Equal(("0/2", true), (PT(game, glutton), Is(game, glutton)));
    }

    /// <summary>A waterbend ability with no mana: not with one helper too few, then with creatures and artifacts for all of it.</summary>
    static ObjectId[] Bends(Game game, ObjectId source, int cost, string text = "")
    {
        Broke(game);
        ObjectId[] helpers = [.. Band(game, 1, "Artifact"), .. Band(game, cost - 2)];
        var all = game.State.Battlefield.Where(x => x.Controller == P0 && !x.Tapped && x.Id != source && !helpers.Contains(x.Id)).Select(x => x.Id).ToArray();
        Tap(game, [.. all, source]);
        Assert.False(Try(game, source, text));
        helpers = [.. helpers, .. Band(game, 1)];
        Assert.True(Try(game, source, text));
        Assert.Equal(cost, Tapped(game, helpers));
        return helpers;
    }

    [Theory]
    [InlineData(true, 1, 2)]
    [InlineData(false, 2, 0)]
    public void Yue_casts_a_noncreature_spell_for_free(bool casts, int hand, int drawn)
    {
        var game = Start(new Do("Divination", yes: casts));
        var yue = Ready(game, "Yue, the Moon Spirit");
        Assert.Equal((true, true), (Has(game, yue, "Flying"), Has(game, yue, "Vigilance")));
        Broke(game);
        var spell = Put(game, "Divination", P0, Zone.Hand);
        var giant = Put(game, Giant, P0, Zone.Hand);
        var helpers = Band(game, 4);
        Assert.False(Try(game, yue));
        helpers = [.. helpers, .. Band(game, 1, "Artifact")];
        Assert.True(Try(game, yue));
        Assert.Equal((hand + drawn, Zone.Hand, casts ? Zone.Graveyard : Zone.Hand, 5, true), (Hand(game), In(game, giant), In(game, spell), Tapped(game, helpers), Is(game, yue)));
    }

    [Fact]
    public void Watery_Grasp_holds_a_creature_and_drowns_it()
    {
        var game = Start();
        var foe = Put(game, Creature("Foe"), P1);
        var free = Put(game, Creature("Free"), P1);
        var grasp = Cast(game, "Watery Grasp", settle: false);
        Settle(game);
        var held = game.State.Object(grasp).AttachedTo.Value;
        Tap(game, foe, free);
        Next(game, P1);
        Combat(game, Step.Untap, []);
        Assert.Equal((true, 1), (Is(game, held), Tapped(game, foe, free)));
        Bends(game, grasp, 5);
        Assert.Equal((Zone.Library, Zone.Graveyard, 41), (In(game, held), In(game, grasp), Library(game, P1)));
        Assert.Contains(game.Log, x => x is LibraryShuffled shuffled && shuffled.Player == P1);
    }

    [Fact]
    public void Flexible_Waterbender_changes_its_base()
    {
        var game = Start();
        var bender = Ready(game, "Flexible Waterbender");
        Assert.True(Has(game, bender, "Vigilance"));
        Count(game, bender, "+1/+1", 1);
        Bends(game, bender, 3);
        Assert.Equal("6/3", PT(game, bender));
        Next(game, P1);
        Assert.Equal("3/6", PT(game, bender));
        Use(game, bender);
        Assert.Equal("6/3", PT(game, bender));
    }

    [Fact]
    public void Ruthless_Waterbender_grows_on_your_turn()
    {
        var game = Start();
        var bender = Ready(game, "Ruthless Waterbender");
        Bends(game, bender, 2);
        Use(game, bender);
        Assert.Equal("3/5", PT(game, bender));
        Next(game, P1);
        Assert.Equal(("1/3", false), (PT(game, bender), Can(game, bender)));
    }

    [Fact]
    public void Foggy_Swamp_Vinebender_grows_out_of_reach()
    {
        var game = Start();
        var bender = Ready(game, "Foggy Swamp Vinebender");
        Bends(game, bender, 5);
        Assert.Equal((1, "5/4"), (Counters(game, bender), PT(game, bender)));
        var two = Put(game, Creature("Two", 2, 2), P1);
        var three = Put(game, Creature("Three", 3, 3), P1);
        Rest(game);
        Fight(game, [bender], (two, bender));
        Assert.Equal(15, Life(game, P1));
        Rest(game);
        Combat(game, Step.Main2, []);
        Fight(game, [bender], (three, bender));
        Assert.Equal((15, Zone.Graveyard), (Life(game, P1), In(game, three)));
        Next(game, P1);
        Assert.False(Can(game, bender));
    }

    [Fact]
    public void Water_Tribe_Rallier_rallies_a_small_creature()
    {
        var game = Start();
        var rallier = Ready(game, "Water Tribe Rallier");
        var deep = Top(game, Creature("Deep", 1, 1));
        var big = Top(game, Creature("Big", 4, 1));
        var small = Top(game, Creature("Small", 3, 9));
        var spell = Top(game, "Divination");
        var ring = Top(game, "Sol Ring");
        Bends(game, rallier, 5);
        Assert.Equal((1, Zone.Hand), (Hand(game), In(game, small)));
        Assert.Equal(deep, game.P0().Library[0]);
        Assert.Equal(new[] { big, spell, ring }.OrderBy(x => x.Value), game.P0().Library.TakeLast(3).OrderBy(x => x.Value));
        Assert.Contains(game.Log, x => x is Revealed);
    }

    [Fact]
    public void Aangs_Iceberg_holds_a_permanent_until_it_melts()
    {
        var game = Start(new Do("Foe", few: true));
        var foe = Put(game, Creature("Foe"), P1);
        Next(game, P1);
        var iceberg = Cast(game, "Aang's Iceberg");
        Assert.Equal(Zone.Exile, In(game, foe));
        Bends(game, iceberg, 3);
        Assert.Equal((Zone.Graveyard, Zone.Battlefield, P1), (In(game, iceberg), In(game, foe), game.State.Object(foe).Controller));
        Assert.Contains(game.Log, x => x is Scryed scryed && scryed.Player == P0 && scryed.Top.Count + scryed.Bottom.Count == 2);
    }

    [Fact]
    public void Aangs_Iceberg_may_take_nothing_and_no_land()
    {
        var game = Start(new Do(few: true));
        Put(game, "Island", P1);
        var foe = Put(game, Creature("Foe"), P1);
        var iceberg = Cast(game, "Aang's Iceberg");
        Assert.Equal("Battlefield,Battlefield", Zones(game, iceberg, foe));

        game = Start(new Do("Island|Aang's Iceberg"));
        var island = Put(game, "Island", P1);
        iceberg = Cast(game, "Aang's Iceberg");
        Assert.Equal("Battlefield,Battlefield", Zones(game, iceberg, island));
    }

    [Fact]
    public void Aangs_Iceberg_gone_scries_nothing()
    {
        var game = Start(new Do(few: true));
        var iceberg = Cast(game, "Aang's Iceberg");
        Mana(game);
        game.Take(Abilities(game, iceberg).Single(), P0);
        game.MoveToZone(iceberg, Zone.Hand);
        Settle(game);
        Assert.DoesNotContain(game.Log, x => x is Scryed);
    }

    [Fact]
    public void Geyser_Leaper_loots()
    {
        var game = Start();
        var leaper = Ready(game, "Geyser Leaper");
        Assert.True(Has(game, leaper, "Flying"));
        Bends(game, leaper, 4);
        Assert.Equal((0, 1, 39), (Hand(game), game.P0().Graveyard.Count, Library(game)));
    }

    [Theory]
    [InlineData(3, false, true)]
    [InlineData(2, false, false)]
    [InlineData(2, true, true)]
    public void Thornvault_Forager_forages_for_two_mana(int graves, bool food, bool can)
    {
        var game = Start();
        var forager = Ready(game, "Thornvault Forager");
        for (var i = 0; i < graves; i++) Put(game, Bear, P0, Zone.Graveyard);
        if (food) game.CreateToken(new TokenSpec(Predefined: "Food"), P0);
        Broke(game);
        Assert.Equal(can, Abilities(game, forager).Any(x => x.Text.Contains("two mana", StringComparison.OrdinalIgnoreCase)));
        if (!can) return;
        Assert.True(Try(game, forager, "two mana"));
        Assert.Equal((true, 0, 2), (Is(game, forager), On(game, "Food"), Pool(game)));
        Assert.Equal(graves - (food ? 0 : 3), game.P0().Graveyard.Count);
        Assert.Equal(food ? 0 : 3, game.P0().Exile.Count);
    }

    [Fact]
    public void Thornvault_Forager_makes_green_and_finds_a_squirrel()
    {
        var game = Start();
        var bear = Put(game, Bear, P0, Zone.Library);
        var squirrel = Put(game, Kind("Squirrel"), P0, Zone.Library);
        var forager = Ready(game, "Thornvault Forager");
        Assert.Equal(1, Makes(game, forager, Color.Green));
        Rest(game);
        Use(game, forager, "search");
        Assert.Equal("Hand,Library", Zones(game, squirrel, bear));
    }

    // ---- Lasting changes and copies ----------------------------------------------------------------------------------------------

    [Fact]
    public void Quirion_Druid_wakes_a_land_for_good()
    {
        var game = Start(new Do("Island"));
        var druid = Ready(game, "Quirion Druid");
        var island = Put(game, "Island");
        Use(game, druid);
        Dies(game, druid);
        Next(game, P1);
        Next(game, P0);
        var now = Now(game, island);
        Assert.Equal(("2/2", true, true, Color.Green, 1), (PT(game, island), now.IsCreature, now.Types.Contains("Land"), now.Colors.Single(), Makes(game, island, Color.Blue)));
    }

    [Fact]
    public void Crown_of_the_Ages_moves_an_aura_to_another_creature()
    {
        var game = Start(new InTurn("Mine", "Holy Strength", "Invisible Stalker"));
        var mine = Put(game, Creature("Mine"), P0);
        var stalker = Put(game, "Invisible Stalker", P1);
        var crown = Ready(game, "Crown of the Ages");
        Assert.False(Can(game, crown));
        var aura = Cast(game, "Holy Strength");
        Assert.Equal("3/4", PT(game, mine));
        Use(game, crown);
        Assert.Equal((stalker, "2/2", "2/3"), (game.State.Object(aura).AttachedTo.Value, PT(game, mine), PT(game, stalker)));
    }

    [Fact]
    public void Crown_of_the_Ages_doesnt_move_an_aura_from_a_land()
    {
        var game = Start(new Do("Island"));
        Put(game, "Island");
        Put(game, Creature("Mine"), P0);
        var crown = Put(game, "Crown of the Ages");
        Cast(game, "Wild Growth");
        Assert.False(Can(game, crown));
    }

    [Fact]
    public void Shuri_makes_one_artifact_a_copy_of_another()
    {
        var game = Start(new InTurn("Sol Ring", "Mox Amber"));
        var shuri = Ready(game, "Shuri, Wakandan Inventor");
        Broke(game);
        var ring = Put(game, "Sol Ring", P0, Zone.Hand);
        var bears = Put(game, Bear, P0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Green, 1));
        game.Emit(new PriorityGiven(P0));
        Assert.DoesNotContain(game.LegalActions(P0), x => x is CastSpell spell && spell.Card == bears);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == ring), P0);
        Settle(game);
        Assert.Equal((Zone.Battlefield, 1), (In(game, ring), Pool(game)));
        Put(game, "Mox Amber", P1);
        Assert.False(Can(game, shuri));
        var amber = Put(game, "Mox Amber");
        Begin(game, Step.BeginCombat);
        Assert.False(Can(game, shuri));
        Combat(game, Step.Main2, []);
        Use(game, shuri);
        Assert.Equal((2, "Battlefield,Battlefield"), (On(game, "Mox Amber"), Zones(game, ring, amber)));
        Assert.Equal((false, true), (Now(game, ring).Supertypes.Contains("Legendary"), Now(game, amber).Supertypes.Contains("Legendary")));
        Next(game, P1);
        Assert.Equal("Sol Ring", game.State.Object(ring).Card.Name);
    }

    [Theory]
    [InlineData(1, "Sol Ring", false)]
    [InlineData(4, "Clock of Omens", false)]
    [InlineData(2, "The Mycosynth Gardens", true)]
    public void The_Mycosynth_Gardens_become_an_artifact_of_mana_value_x(int x, string name, bool land)
    {
        var game = Start(new Do("Sol Ring|Clock of Omens", number: x));
        var gardens = Land(game, "The Mycosynth Gardens");
        Assert.Equal(1, Makes(game, gardens));
        Rest(game);
        Put(game, "Sol Ring");
        Put(game, "Clock of Omens");
        Put(game, Kind("Artifact") with { IsToken = true }, P0);
        Put(game, Thing("Theirs", "{2}", "Artifact"), P1);
        if (!land)
            Use(game, gardens, "copy");
        else if (Can(game, gardens, "copy"))
            Use(game, gardens, "copy");
        Next(game, P1);
        Assert.Equal((name, land, !land), (game.State.Object(gardens).Card.Name, Now(game, gardens).Types.Contains("Land"), Now(game, gardens).Types.Contains("Artifact")));
    }

    [Fact]
    public void The_Mycosynth_Gardens_filter_mana()
    {
        var game = Start();
        var gardens = Put(game, "The Mycosynth Gardens");
        var forest = Put(game, "Forest");
        var bolt = Put(game, "Lightning Bolt", P0, Zone.Hand);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == bolt), P0);
        Settle(game);
        Assert.Equal((Zone.Graveyard, 2), (In(game, bolt), Tapped(game, gardens, forest)));
    }

    [Fact]
    public void Guidelight_Matrix_saddles_a_mount()
    {
        var game = Start();
        var matrix = Cast(game, "Guidelight Matrix");
        Assert.Equal(1, Hand(game));
        var bighorn = Put(game, "Bridled Bighorn");
        Fight(game, [bighorn]);
        Assert.Empty(Tokens(game));
        Begin(game, Step.EndCombat);
        Assert.False(Can(game, matrix));
        Combat(game, Step.Main2, []);
        Rest(game);
        Use(game, matrix, "mount");
        Fight(game, [bighorn]);
        Assert.Equal((1, true), (Tokens(game).Count, Is(game, matrix)));
        Next(game, P1);
        Next(game, P0);
        Rest(game);
        Fight(game, [bighorn]);
        Assert.Single(Tokens(game));
    }

    [Fact]
    public void Guidelight_Matrix_drives_a_vehicle()
    {
        var game = Start();
        var matrix = Put(game, "Guidelight Matrix");
        Put(game, "Smuggler's Copter", P1);
        Assert.False(Can(game, matrix, "vehicle"));
        var copter = Put(game, "Smuggler's Copter");
        Begin(game, Step.BeginCombat);
        Assert.False(Can(game, matrix, "mount"));
        Use(game, matrix, "vehicle");
        Assert.Equal((true, "3/3", true), (Now(game, copter).IsCreature, PT(game, copter), Now(game, copter).Types.Contains("Artifact")));
        Next(game, P1);
        Assert.False(Now(game, copter).IsCreature);
    }

    [Fact]
    public void The_copy_of_Harmonized_Trios_Brainstorm_is_cast_from_exile()
    {
        var game = Start();
        Put(game, "Nalfeshnee");
        var trio = Put(game, "Harmonized Trio // Brainstorm");
        Band(game, 2);
        Use(game, trio);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == trio), P0);
        Settle(game);
        Assert.Equal((2, 38), (Hand(game), Library(game)));
    }

    [Theory]
    [InlineData("Ulvenwald Tracker")]
    [InlineData("Leech Bonder")]
    [InlineData("Combine Guildmage")]
    public void An_ability_with_another_target_wants_two_of_them(string name)
    {
        var game = Start();
        var it = Put(game, name);
        if (name == "Leech Bonder") Tap(game, it);
        Mana(game);
        Assert.DoesNotContain(Abilities(game, it), x => x.Text.Contains("another", StringComparison.OrdinalIgnoreCase) || x.Text.Contains("second", StringComparison.OrdinalIgnoreCase));
        Band(game, 1);
        Assert.Contains(Abilities(game, it), x => x.Text.Contains("another", StringComparison.OrdinalIgnoreCase) || x.Text.Contains("second", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Codie_prepares_the_band_and_copies_what_it_plays()
    {
        var game = Start();
        var codie = Ready(game, "Codie, Ravenous Codex");
        var trio = Put(game, "Harmonized Trio // Brainstorm");
        var theirs = Put(game, "Harmonized Trio // Brainstorm", P1);
        var bear = Put(game, Bear, P0);
        Use(game, codie);
        Assert.Equal((true, false, false), (CanCast(game, trio), CanCast(game, theirs, P1), CanCast(game, bear)));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == trio), P0);
        Settle(game);
        Assert.Equal((2, 38), (Hand(game), Library(game)));
        Cast(game, "Divination");
        Assert.Equal(4, Hand(game));
    }

    [Fact]
    public void Alchors_Tomb_paints_a_permanent_for_good()
    {
        var game = Start(new Do("Mine", says: "Blue"));
        var tomb = Cast(game, "Alchor's Tomb");
        Put(game, Creature("Mine", cost: "{R}"), P1);
        var mine = Put(game, Creature("Mine", cost: "{R}{G}"), P0);
        Use(game, tomb);
        Dies(game, tomb);
        Next(game, P1);
        Next(game, P0);
        Assert.Equal(Color.Blue, Assert.Single(Now(game, mine).Colors));
    }
}
