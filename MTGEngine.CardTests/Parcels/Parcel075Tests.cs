namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 075: triggers that make a player sacrifice, searches of the library, mana and more combats from triggers, and things that become creatures.</summary>
public sealed class Parcel075Tests : CardPlay
{
    const int Mutate = -30, Warp = -12, FaceDown = -3, Escape = -16;

    static ObjectId Mine(Game game, int power = 2, int toughness = 2, string name = "Mine", string type = "Bear", string cost = "{1}{G}") => Put(game, Creature(name, power, toughness, type, cost), P0);

    static ObjectId Foe(Game game, int power = 2, int toughness = 2, string name = "Foe", string type = "Bear", string cost = "{1}{G}") => Put(game, Creature(name, power, toughness, type, cost), P1);

    static ObjectId[] Lands(Game game, PlayerId of, params string[] names) => [.. names.Select(x => Put(game, x, of))];

    /// <summary>"Rat 2/2 {B}" is a creature of that type, "Artifact {2}" a permanent of that kind, each named by its first word; anything else a card of the corpus.</summary>
    static CardDefinition Any(string what)
    {
        var words = what.Split(' ');
        if (words.Length == 3 && words[1].Split('/') is [var power, var toughness] && int.TryParse(power, out var p))
            return Creature(words[0], p, int.Parse(toughness), words[0], words[2]);
        if (words is [("Artifact" or "Enchantment" or "Sorcery" or "Instant" or "Planeswalker") and var type, var cost])
            return Thing(type, cost, type) with { Power = null, Toughness = null };
        return Named(what);
    }

    /// <summary>Such a card in some zone; a land of player 0's on the battlefield is tapped, so that it pays for nothing.</summary>
    static ObjectId Add(Game game, string what, PlayerId? of = null, Zone zone = Zone.Battlefield)
    {
        var id = Put(game, Any(what), of ?? P0, zone);
        if (zone == Zone.Battlefield && of != P1 && game.State.Object(id).Card.IsLand)
            game.Emit(new Tapped(id));
        return id;
    }

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static string Lives(Game game) => $"{Life(game)}:{Life(game, P1)}";

    static string Hands(Game game) => $"{Hand(game)}:{Hand(game, P1)}";

    static string Gone(Game game, params ObjectId[] ids) => string.Join(",", ids.Where(x => In(game, x) != Zone.Battlefield).Select(x => game.State.Object(x).Card.Name));

    static ObjectId Spend(Game game, ObjectId card, string mana, int alternative = -1, PlayerId? by = null, bool settle = true)
    {
        var who = by ?? P0;
        Pool(game, mana, who);
        game.Emit(new PriorityGiven(who));
        game.Take(game.LegalActions(who).OfType<CastSpell>().First(x => x.Card == card && x.Alternative == alternative), who);
        Assert.Equal(0, game.State.Player(who).Pool.Total);
        if (settle)
            Settle(game);
        game.Emit(new SummoningSicknessCleared(who));
        return card;
    }

    static ObjectId Spend(Game game, string name, string mana, int alternative = -1, PlayerId? by = null, bool settle = true) => Spend(game, Put(game, name, by ?? P0, Zone.Hand), mana, alternative, by, settle);

    static void Leaves(Game game, ObjectId id, Zone to)
    {
        game.MoveToZone(id, to);
        Settle(game);
    }

    // ---- Sacrifices ----

    [Theory]
    [InlineData(true, "Mine")]
    [InlineData(false, "")]
    public void Ugins_Construct_costs_you_a_colored_permanent(bool colored, string gone)
    {
        var game = Start(new Do("Ugin's Construct|Artifact|Swamp|Foe|Mine"));
        var (widget, land, foe) = (Add(game, "Artifact {2}"), Add(game, "Swamp"), Foe(game));
        ObjectId[] mine = colored ? [Mine(game)] : [];
        var it = Play(game, "Ugin's Construct", "{4}");
        Assert.Equal((gone, "4/5"), (Gone(game, [it, widget, land, foe, .. mine]), PT(game, it)));
    }

    [Theory]
    [InlineData(0, "Island")]
    [InlineData(1, "Plains")]
    public void Stoneshaker_Shaman_costs_each_player_an_untapped_land(int turn, string gone)
    {
        var game = Start(new Do("Mountain|Mine|Island|Plains"), new Do("Mountain|Foe|Plains|Island"));
        Play(game, "Stoneshaker Shaman", "{2}{R}");
        var ids = Lands(game, P0, "Mountain", "Swamp", "Island").Concat(Lands(game, P1, "Mountain", "Forest", "Plains")).Append(Mine(game)).Append(Foe(game)).ToArray();
        if (turn == 1)
            Next(game, P1);
        Assert.Equal("", Gone(game, ids));
        game.Emit(new Tapped(ids[0]));
        game.Emit(new Tapped(ids[3]));
        Begin(game, Step.End, turn == 0 ? P0 : P1);
        Assert.Equal(gone, Gone(game, ids));
    }

    [Theory]
    [InlineData(0, "Elf")]
    [InlineData(1, "Rat")]
    public void Defiler_of_Souls_costs_each_player_a_creature_of_one_color(int turn, string gone)
    {
        var game = Start(new Do("Defiler of Souls|Gold|Golem|Enchantment|Elf|Rat"), new Do("Gold|Golem|Enchantment|Rat|Elf"));
        var it = Play(game, "Defiler of Souls", "{3}{B}{B}{R}");
        var ids = new[] { P0, P1 }.SelectMany(who => new[] { "Gold 1/1 {G}{W}", "Golem 1/1 {3}", "Enchantment {W}", "Rat 1/1 {B}", "Elf 1/1 {G}" }.Select(x => Add(game, x, who))).Append(it).ToArray();
        Next(game, turn == 0 ? P0 : P1, Step.Upkeep);
        Assert.Equal((gone, true), (Gone(game, ids), Has(game, it, "Flying")));
        Assert.Contains(ids.Single(x => In(game, x) == Zone.Graveyard), game.State.Player(turn == 0 ? P0 : P1).Graveyard);
    }

    [Fact]
    public void Dystopia_costs_life_and_a_green_or_white_permanent_each_upkeep()
    {
        var game = Start(new Do("Dystopia|Forest|Artifact|Rat|Mine"), new Do("Forest|Artifact|Rat|Cleric|Foe"));
        var it = Play(game, "Dystopia", "{1}{B}{B}");
        var ids = new[] { Add(game, "Forest"), Add(game, "Artifact {1}"), Add(game, "Rat 1/1 {B}"), Mine(game), Add(game, "Forest", P1), Add(game, "Rat 1/1 {B}", P1), Foe(game), Add(game, "Cleric 1/1 {W}", P1), it };
        Next(game, P1, Step.Upkeep);
        Assert.Equal(("Cleric", "20:20", 0), (Gone(game, ids), Lives(game), Counters(game, it, "age")));
        Next(game, P0, Step.Upkeep);
        Assert.Equal(("Mine,Cleric", "19:20", 1), (Gone(game, ids), Lives(game), Counters(game, it, "age")));
        Next(game, P0, Step.Upkeep);
        Assert.Equal(("Mine,Cleric", "17:20", 2), (Gone(game, ids), Lives(game), Counters(game, it, "age")));
    }

    [Fact]
    public void Dystopia_is_gone_when_its_upkeep_isnt_paid()
    {
        var game = Start(new Do(yes: false));
        var it = Play(game, "Dystopia", "{1}{B}{B}");
        Next(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Graveyard, 20), (In(game, it), Life(game)));
    }

    [Theory]
    [InlineData("Giant Growth", 0, "Island")]
    [InlineData("Shock", 1, "Plains")]
    [InlineData("Prodigal Sorcerer", 1, "Plains")]
    [InlineData("Giant Growth on another", 0, "")]
    public void Lava_Runner_costs_a_land_of_whoever_targets_it(string what, int by, string gone)
    {
        var wants = what.EndsWith("another") ? "Mine" : "Lava Runner";
        var game = Start(new Do(wants + "|Island|Plains"), new Do(wants + "|Plains|Island"));
        Mine(game);
        var ids = Lands(game, P0, "Plains", "Island").Concat(Lands(game, P1, "Island", "Plains")).ToArray();
        foreach (var id in ids)
            game.Emit(new Tapped(id));
        var it = Play(game, "Lava Runner", "{1}{R}{R}");
        Assert.True(Has(game, it, "Haste"));
        var who = by == 0 ? P0 : P1;
        if (what == "Prodigal Sorcerer")
            Pay(game, Put(game, what, P1), "{T}", by: P1);
        else
            Cast(game, what.Replace(" on another", ""), who);
        Assert.Equal(gone, Gone(game, ids));
        if (gone != "")
            Assert.Contains(ids.Single(x => In(game, x) == Zone.Graveyard), game.State.Player(who).Graveyard);
    }

    [Theory]
    [InlineData("mine", 0)]
    [InlineData("theirs", 1)]
    [InlineData("mine under them", 1)]
    public void Burning_Sands_costs_the_dead_creatures_controller_a_land(string whose, int pays)
    {
        var game = Start(new Do("Artifact|Island"), new Do("Artifact|Island"));
        Play(game, "Burning Sands", "{3}{R}{R}");
        var ids = Lands(game, P0, "Plains", "Island").Concat(Lands(game, P1, "Plains", "Island")).Append(Add(game, "Artifact {1}")).Append(Add(game, "Artifact {1}", P1)).ToArray();
        var dies = whose == "theirs" ? Foe(game) : Mine(game);
        if (whose == "mine under them")
            game.Emit(new ControlChanged(dies, P1));
        Dies(game, ids[4]);
        Assert.Equal("Artifact", Gone(game, ids));
        Dies(game, dies);
        Assert.Equal("Island,Artifact", Gone(game, ids));
        Assert.Contains(ids[pays == 0 ? 1 : 3], game.State.Player(pays == 0 ? P0 : P1).Graveyard);
    }

    [Theory]
    [InlineData(0, "Artifact|Test Bear|Island", "Test Bear")]
    [InlineData(1, "Artifact|Island|Test Bear", "Island")]
    [InlineData(1, "Foe", "Foe")]
    public void Tainted_Aether_costs_a_creature_or_land_for_each_creature_that_enters(int by, string choice, string gone)
    {
        var game = Start(new Do(by == 0 ? choice : "Mine"), new Do(by == 1 ? choice : "Foe"));
        var who = by == 0 ? P0 : P1;
        List<ObjectId> ids = [Add(game, "Island"), Add(game, "Island", P1), Add(game, "Artifact {1}", who), Put(game, Creature(by == 0 ? "Mine" : "Foe"), who)];
        Play(game, "Tainted Aether", "{2}{B}{B}");
        if (by == 1)
            Next(game, P1);
        Cast(game, Thing("Thing", "{1}", "Enchantment"), who);
        Assert.Equal("", Gone(game, [.. ids]));
        ids.Add(Cast(game, Bear, who));
        Assert.Equal(gone, Gone(game, [.. ids]));
        Assert.Contains(ids.Single(x => In(game, x) == Zone.Graveyard), game.State.Player(who).Graveyard);
    }

    [Theory]
    [InlineData("dies", "Foe,Second")]
    [InlineData("bounced", "Foe,Second")]
    [InlineData("exiled under them", "Foe,Second")]
    [InlineData("aura dies", "")]
    public void Funeral_March_costs_its_controller_a_second_creature(string how, string gone)
    {
        var game = Start(new Do("Foe|Mine"), new Do("Swamp|Mine|Second"));
        var host = how.EndsWith("under them") ? Mine(game, name: "Foe") : Foe(game);
        if (how.EndsWith("under them"))
            game.Emit(new ControlChanged(host, P1));
        ObjectId[] ids = [host, Foe(game, name: "Third"), Foe(game, name: "Second"), Mine(game), Add(game, "Swamp", P1)];
        var it = Play(game, "Funeral March", "{1}{B}{B}");
        Assert.Equal(host, game.State.Object(it).AttachedTo);
        Leaves(game, how == "aura dies" ? it : host, how.StartsWith("bounced") ? Zone.Hand : how.StartsWith("exiled") ? Zone.Exile : Zone.Graveyard);
        Assert.Equal((gone, Zone.Graveyard), (Gone(game, ids), In(game, it)));
    }

    [Theory]
    [InlineData("Nefarox", "Second", 14)]
    [InlineData("Nefarox and Mine", "", 13)]
    [InlineData("Mine", "", 17)]
    public void Nefarox_attacking_alone_costs_the_defender_a_creature(string who, string gone, int life)
    {
        var game = Start(new Do("Foe"), new Do("Swamp|Mine|Second"));
        ObjectId[] ids = [Foe(game), Foe(game, name: "Second"), Mine(game), Add(game, "Swamp", P1)];
        var it = Play(game, "Nefarox, Overlord of Grixis", "{4}{B}{B}");
        Fight(game, [.. new[] { it }.Where(_ => who.StartsWith("Nefarox")), .. ids[2..3].Where(_ => who.EndsWith("Mine"))]);
        Assert.Equal((gone, life, true), (Gone(game, ids), Life(game, P1), Has(game, it, "Flying")));
    }

    [Theory]
    [InlineData(true, "Island", 20)]
    [InlineData(false, "", 16)]
    public void Thresher_Beast_costs_the_defender_a_land_when_blocked(bool blocked, string gone, int life)
    {
        var game = Start(new Do("Plains"), new Do("Foe|Artifact|Island"));
        var foe = Foe(game, 0, 9);
        ObjectId[] ids = [foe, Add(game, "Artifact {1}", P1), .. Lands(game, P1, "Plains", "Island"), Add(game, "Plains"), Add(game, "Island")];
        var it = Play(game, "Thresher Beast", "{3}{G}{G}");
        Fight(game, [it], blocked ? [(foe, it)] : []);
        Assert.Equal((gone, life), (Gone(game, ids), Life(game, P1)));
        Assert.All(ids[4..], x => Assert.Equal(Zone.Battlefield, In(game, x)));
    }

    [Theory]
    [InlineData("Dictate of Erebos", "{3}{B}{B}")]
    [InlineData("Grave Pact", "{1}{B}{B}{B}")]
    [InlineData("Butcher of Malakir", "{5}{B}{B}")]
    public void Dictate_of_Erebos_Grave_Pact_and_Butcher_of_Malakir_make_them_mourn_too(string name, string cost)
    {
        var game = Start(new Do("Foe|Other"), new Do("Artifact|Other|Second"));
        var it = Play(game, name, cost);
        ObjectId[] ids = [Foe(game), Foe(game, name: "Second"), Add(game, "Artifact {1}", P1), Mine(game, name: "Other")];
        Dies(game, Add(game, "Artifact {1}"));
        Dies(game, ids[0]);
        Assert.Equal("Foe", Gone(game, ids));
        Foe(game);
        Dies(game, Put(game, Creature("Token") with { IsToken = true }, P0));
        Assert.Equal("Foe,Second", Gone(game, ids));
        if (name != "Butcher of Malakir")
            return;
        Assert.True(Has(game, it, "Flying"));
        Assert.Equal(1, On(game, "Foe", P1));
        Dies(game, it);
        Assert.Equal((0, Zone.Battlefield), (On(game, "Foe", P1), In(game, ids[3])));
    }

    [Theory]
    [InlineData("Dictate of Erebos", true)]
    [InlineData("Grave Pact", false)]
    public void Dictate_of_Erebos_has_flash(string name, bool flash)
    {
        var game = Start();
        var it = Put(game, name, P0, Zone.Hand);
        Next(game, P1);
        Assert.Equal(flash, CanCast(game, it));
    }

    [Fact]
    public void Pyretic_Prankster_turns_and_its_death_then_costs_them_an_artifact_or_creature()
    {
        var game = Start(new Do("Foe"), new Do("Island|Enchantment|Artifact|Foe"));
        var first = Play(game, "Pyretic Prankster // Glistening Goremonger", "{1}{R}");
        ObjectId[] ids = [Foe(game), Add(game, "Artifact {1}", P1), Add(game, "Enchantment {1}", P1), Add(game, "Island", P1), Add(game, "Artifact {1}")];
        Assert.Equal("2/1", PT(game, first));
        Dies(game, first);
        Assert.Equal("", Gone(game, ids));
        var it = Enter(game, "Pyretic Prankster // Glistening Goremonger");
        Assert.False(Offered(game, it, "{2}"));
        OnlyAsASorcery(game, it, "{3}");
        Pool(game, "{3}{B}");
        game.Take(Abilities(game, it).Single(), P0);
        Settle(game);
        Assert.Equal((20, 0, "3/2"), (Life(game), game.P0().Pool.Total, PT(game, it)));
        Dies(game, it);
        Assert.Equal("Artifact", Gone(game, ids));
        Assert.Contains(ids[1], game.P1().Graveyard);
    }

    [Fact]
    public void Pyretic_Prankster_turns_for_life()
    {
        var game = Start();
        var it = Enter(game, "Pyretic Prankster // Glistening Goremonger");
        Pool(game, "{3}");
        game.Take(Abilities(game, it).Single(), P0);
        Settle(game);
        Assert.Equal((18, true), (Life(game), game.State.Object(it).Transformed));
    }

    [Theory]
    [InlineData("Mine", "Second,Mine")]
    [InlineData("Rot-Tide Gargantua", "Second,Rot-Tide Gargantua")]
    [InlineData("", "")]
    public void Rot_Tide_Gargantua_costs_them_a_creature_when_it_exploits(string exploited, string gone)
    {
        var game = Start(new Do(exploited, yes: exploited != ""), new Do("Artifact|Second"));
        ObjectId[] ids = [Foe(game), Foe(game, name: "Second"), Add(game, "Artifact {1}", P1), Mine(game)];
        var it = Play(game, "Rot-Tide Gargantua", "{3}{B}{B}");
        Assert.Equal((gone, "5/4"), (Gone(game, [.. ids, it]), exploited.StartsWith("Rot") ? "5/4" : PT(game, it)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Chittering_Harvester_costs_them_a_creature_as_it_mutates(bool mutates)
    {
        var game = Start(new Do("Human|Mine"), new Do("Second"));
        var (mine, human) = (Mine(game), Add(game, "Human 1/1 {W}"));
        ObjectId[] ids = [Foe(game), Foe(game, name: "Second"), human];
        if (mutates)
            Spend(game, "Chittering Harvester", "{4}{B}", Mutate);
        else
            Play(game, "Chittering Harvester", "{5}{B}");
        Assert.Equal((mutates ? "Second" : "", mutates ? "4/6" : "2/2", 1), (Gone(game, ids), PT(game, mine), On(game, "Chittering Harvester")));
    }

    [Fact]
    public void Abyssal_Gatekeeper_takes_a_creature_of_each_player_with_it()
    {
        var game = Start(new Do("Foe|Second|Island|Mine"), new Do("Mine|Other|Island|Second"));
        ObjectId[] ids = [Mine(game, name: "Other"), Mine(game), Add(game, "Island"), Foe(game), Foe(game, name: "Second"), Add(game, "Island", P1)];
        var it = Play(game, "Abyssal Gatekeeper", "{1}{B}");
        Assert.Equal("", Gone(game, ids));
        Dies(game, it);
        Assert.Equal("Mine,Second", Gone(game, ids));
    }

    [Fact]
    public void Ruthless_Deathfang_makes_them_sacrifice_as_you_do()
    {
        var game = Start(new Do("Mine|Foe"), new Do("Mine|Artifact|Second"));
        var it = Play(game, "Ruthless Deathfang", "{4}{U}{B}");
        ObjectId[] ids = [Foe(game), Foe(game, name: "Second"), Add(game, "Artifact {1}", P1)];
        Dies(game, Mine(game));
        var theirs = Put(game, "Viscera Seer", P1);
        Pay(game, theirs, by: P1);
        var before = Gone(game, ids);
        Assert.DoesNotContain(it, game.P0().Graveyard);
        foreach (var id in ids.Where(x => In(game, x) != Zone.Battlefield).ToList())
            game.MoveToZone(id, Zone.Battlefield);
        Assert.Equal("Second", before);
        Mine(game);
        Pay(game, Put(game, "Viscera Seer"));
        Assert.Equal(("Second", 0, true), (Gone(game, ids), On(game, "Mine"), Has(game, it, "Flying")));
    }

    [Fact]
    public void Crude_Bent_Blade_costs_them_a_creature_and_arms_yours()
    {
        var game = Start(new Do("Foe|Mine"), new Do("Mine|Second"));
        ObjectId[] ids = [Foe(game), Foe(game, name: "Second"), Mine(game)];
        var it = Play(game, "Crude Bent Blade", "{2}{B}");
        Assert.Equal(("Second", "2/2"), (Gone(game, ids), PT(game, ids[2])));
        OnlyAsASorcery(game, it, "{2}");
        Pay(game, it, "{2}");
        Assert.Equal("4/3", PT(game, ids[2]));
    }

    [Theory]
    [InlineData("Destructive Urge", "{1}{R}{R}", "Island")]
    [InlineData("Akki Underminer", "{3}{R}", "Artifact")]
    public void Destructive_Urge_and_Akki_Underminer_cost_them_a_permanent_by_combat_damage(string name, string cost, string gone)
    {
        var game = Start(new Do("Mine"), new Do("Mine|Artifact|Island"));
        var mine = Mine(game);
        ObjectId[] ids = [Foe(game, 0, 9), Add(game, "Artifact {1}", P1), .. Lands(game, P1, "Plains", "Island")];
        var it = Play(game, name, cost);
        var hits = name == "Akki Underminer" ? it : mine;
        Hit(game, hits, P1, 1, combat: false);
        Fight(game, [hits], (ids[0], hits));
        Assert.Equal("", Gone(game, ids));
        game.Emit(new Untapped(hits));
        Fight(game, [hits]);
        Assert.Equal(gone, Gone(game, ids));
    }

    [Theory]
    [InlineData("attack", "Island")]
    [InlineData("Shock", "Island")]
    [InlineData("my Shock", "")]
    [InlineData("Shock Mine", "")]
    public void Michiko_Konda_costs_them_a_permanent_when_they_hurt_you(string how, string gone)
    {
        var game = Start(new Do("P0"), new Do(how == "Shock Mine" ? "Mine" : "P0|Mine|Island"));
        var it = Play(game, "Michiko Konda, Truth Seeker", "{3}{W}");
        ObjectId[] ids = [Mine(game, 2, 3), Foe(game), Add(game, "Island"), Add(game, "Artifact {1}", P1), Add(game, "Island", P1)];
        if (how == "attack")
        {
            Next(game, P1);
            Fight(game, [ids[1]]);
        }
        else
            Cast(game, "Shock", how == "my Shock" ? P0 : P1);
        Assert.Equal((gone, "2/2", how == "Shock Mine" ? 20 : 18), (Gone(game, ids), PT(game, it), Life(game)));
        Assert.Equal(Zone.Battlefield, In(game, ids[2]));
    }

    [Fact]
    public void Witch_king_costs_the_defender_its_least_creature()
    {
        var game = Start(new Do("Two"), new Do("Big|Mine|Second"));
        ObjectId[] ids = [Mine(game, 0, 1), Foe(game, 1, 5, "Two"), Foe(game, 1, 1, "Second"), Foe(game, 3, 1, "Big")];
        var it = Play(game, "Witch-king, Bringer of Ruin", "{4}{B}{B}");
        Fight(game, [ids[0]]);
        Assert.Equal("", Gone(game, ids));
        Fight(game, [it]);
        Assert.Equal(("Second", 15, true), (Gone(game, ids), Life(game, P1), Has(game, it, "Flying")));
    }

    [Fact]
    public void Demonic_Taskmaster_demands_another_creature_each_upkeep()
    {
        var game = Start(new Do("Demonic Taskmaster|Foe|Artifact|Mine"));
        var it = Play(game, "Demonic Taskmaster", "{2}{B}");
        ObjectId[] ids = [Mine(game, name: "Other"), Mine(game), Foe(game), Add(game, "Artifact {1}"), it];
        Next(game, P1, Step.Upkeep);
        Assert.Equal("", Gone(game, ids));
        Next(game, P0, Step.Upkeep);
        Assert.Equal("Mine", Gone(game, ids));
        Next(game, P0, Step.Upkeep);
        Next(game, P0, Step.Upkeep);
        Assert.Equal(("Other,Mine", true), (Gone(game, ids), Has(game, it, "Flying")));
    }

    [Theory]
    [InlineData("Island", 0, "Fish")]
    [InlineData("Fish 1/1 {U}", 1, "Island")]
    [InlineData("Swamp", 1, "Rat")]
    [InlineData("Rat 1/1 {B}", 0, "Rat")]
    [InlineData("Watery Grave", 0, "Fish,Rat")]
    [InlineData("Forest", 0, "")]
    [InlineData("Elf 1/1 {G}", 1, "")]
    public void Natures_Wrath_costs_an_island_or_blue_or_a_swamp_or_black(string what, int by, string gone)
    {
        var who = by == 0 ? P0 : P1;
        var wants = "Elf|Forest|" + (what.StartsWith("Fish") ? "Island" : "Fish|Rat");
        var game = Start(new Do(by == 0 ? wants : ""), new Do(by == 1 ? wants : ""));
        ObjectId[] ids = [.. new[] { P0, P1 }.SelectMany(x => new[] { "Forest", "Island", "Swamp", "Fish 1/1 {U}", "Rat 1/1 {B}", "Elf 1/1 {G}" }.Select(y => Add(game, y, x)))];
        Enter(game, "Nature's Wrath");
        if (by == 1)
            Next(game, P1);
        if (Any(what).IsLand)
        {
            var land = Put(game, what, who, Zone.Hand);
            game.Emit(new PriorityGiven(who));
            game.Take(game.LegalActions(who).OfType<PlayLand>().First(x => x.Card == land), who);
            Settle(game);
        }
        else
            Cast(game, Any(what), who);
        var dead = ids.Where(x => In(game, x) != Zone.Battlefield).ToList();
        Assert.Equal(gone, string.Join(",", dead.Select(x => game.State.Object(x).Card.Name)));
        Assert.All(dead, x => Assert.Equal(who, game.State.Object(x).Owner));
    }

    [Theory]
    [InlineData("{G}", Zone.Battlefield)]
    [InlineData("{R}", Zone.Graveyard)]
    public void Natures_Wrath_wants_green_mana_each_upkeep(string mana, Zone zone)
    {
        var game = Start();
        var it = Play(game, "Nature's Wrath", "{4}{G}{G}");
        Next(game, P1, Step.Upkeep);
        Assert.Equal(Zone.Battlefield, In(game, it));
        game.Emit(new TurnBegan(game.State.Turn + 1, P0));
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Pool(game, mana);
        Settle(game);
        Assert.Equal((zone, mana == "{G}" ? 0 : 1), (In(game, it), game.P0().Pool.Total));
    }

    [Theory]
    [InlineData("vanishes", "Darksteel Plate", Zone.Graveyard)]
    [InlineData("bounced", "Darksteel Plate", Zone.Graveyard)]
    [InlineData("bounced", "Island", Zone.Graveyard)]
    [InlineData("stays", "Island", Zone.Battlefield)]
    public void Reality_Acid_takes_the_permanent_with_it(string how, string host, Zone zone)
    {
        var game = Start(new Do(host), new Do("Foe"));
        var (target, other) = (Put(game, host, P1), Foe(game));
        var it = Play(game, "Reality Acid", "{2}{U}");
        Assert.Equal((3, target), (Counters(game, it, "time"), game.State.Object(it).AttachedTo));
        if (how == "bounced")
            Leaves(game, it, Zone.Hand);
        else
            for (var i = 2; i >= (how == "stays" ? 1 : 0); i--)
            {
                Next(game, P1, Step.Upkeep);
                Next(game, P0, Step.Upkeep);
                if (i > 0)
                    Assert.Equal((i, Zone.Battlefield), (Counters(game, it, "time"), In(game, target)));
            }
        Assert.Equal((zone, Zone.Battlefield), (In(game, target), In(game, other)));
    }

    [Theory]
    [InlineData("Snow-Covered Island", 15)]
    [InlineData("Island", 20)]
    public void Ronom_Serpent_attacks_over_snow_alone(string land, int life)
    {
        var game = Start();
        Add(game, "Snow-Covered Island");
        Put(game, land, P1);
        var it = Play(game, "Ronom Serpent", "{5}{U}");
        Fight(game, [it]);
        Assert.Equal((life, Zone.Battlefield), (Life(game, P1), In(game, it)));
    }

    [Fact]
    public void Ronom_Serpent_is_gone_with_the_last_snow_land()
    {
        var game = Start();
        var (land, second) = (Add(game, "Snow-Covered Island"), Add(game, "Snow-Covered Island"));
        Lands(game, P1, "Snow-Covered Island");
        Add(game, "Island");
        var it = Play(game, "Ronom Serpent", "{5}{U}");
        Dies(game, land);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Dies(game, second);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData("Green", true)]
    [InlineData("Red", false)]
    public void Lurebound_Scarecrow_stands_while_you_have_its_color(string color, bool stays)
    {
        var game = Start(new Do(says: color));
        var mine = Mine(game);
        Foe(game, cost: "{G}{R}");
        var it = Play(game, "Lurebound Scarecrow", "{3}");
        Assert.Equal(stays ? Zone.Battlefield : Zone.Graveyard, In(game, it));
        if (!stays)
            return;
        Mine(game, cost: "{R}");
        Dies(game, mine);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData("alone")]
    [InlineData("artifact")]
    [InlineData("another's counter")]
    public void Phylactery_Lich_lives_by_its_phylactery(string how)
    {
        var game = Start(new Do("Foe|Mine|Artifact"));
        var (theirs, mine) = (Add(game, "Artifact {1}", P1), Mine(game));
        ObjectId? rock = how == "artifact" ? Add(game, "Artifact {1}") : null;
        if (how == "another's counter")
            Count(game, mine, "phylactery", 1);
        var it = Play(game, "Phylactery Lich", "{B}{B}{B}");
        Assert.Equal((how == "alone" ? Zone.Graveyard : Zone.Battlefield, 0), (In(game, it), Counters(game, theirs, "phylactery")));
        if (how == "alone")
            return;
        Assert.True(Has(game, it, "Indestructible"));
        if (rock is { } phylactery)
            Assert.Equal((1, 0), (Counters(game, phylactery, "phylactery"), Counters(game, mine, "phylactery")));
        Dies(game, rock ?? mine);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData("Mountain", 19)]
    [InlineData("Forest", 20)]
    public void Goblins_of_the_Flarg_walk_mountains(string land, int life)
    {
        var game = Start();
        Put(game, land, P1);
        var foe = Foe(game, 0, 3);
        var it = Play(game, "Goblins of the Flarg", "{R}");
        Fight(game, [it], (foe, it));
        Assert.Equal(life, Life(game, P1));
    }

    [Fact]
    public void Goblins_of_the_Flarg_wont_stay_with_your_dwarves()
    {
        var game = Start();
        Foe(game, type: "Dwarf");
        var it = Play(game, "Goblins of the Flarg", "{R}");
        Assert.Equal(Zone.Battlefield, In(game, it));
        Mine(game, type: "Dwarf");
        Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData(3, 0, false)]
    [InlineData(2, 0, true)]
    [InlineData(3, 1, true)]
    public void Endangered_Armodon_is_gone_beside_a_small_creature(int toughness, int counters, bool gone)
    {
        var game = Start();
        Foe(game, 1, 1);
        var it = Play(game, "Endangered Armodon", "{2}{G}{G}");
        Assert.Equal("4/5", PT(game, it));
        var mine = Mine(game, 2, toughness);
        if (counters > 0)
            Count(game, mine, "-1/-1", counters);
        Settle(game);
        Assert.Equal(gone ? Zone.Graveyard : Zone.Battlefield, In(game, it));
    }

    [Theory]
    [InlineData("Illusory Demon", "{1}{U}{B}", "Opt", 0, true)]
    [InlineData("Illusory Demon", "{1}{U}{B}", "Opt", 1, false)]
    [InlineData("Skittering Horror", "{2}{B}", "Opt", 0, false)]
    [InlineData("Skittering Horror", "{2}{B}", "Elf 1/1 {G}", 0, true)]
    [InlineData("Skittering Horror", "{2}{B}", "Elf 1/1 {G}", 1, false)]
    [InlineData("Straw Golem", "{1}", "Elf 1/1 {G}", 1, true)]
    [InlineData("Straw Golem", "{1}", "Elf 1/1 {G}", 0, false)]
    [InlineData("Straw Golem", "{1}", "Opt", 1, false)]
    [InlineData("Juju Bubble", "{1}", "Opt", 0, true)]
    [InlineData("Juju Bubble", "{1}", "Opt", 1, false)]
    [InlineData("Juju Bubble", "{1}", "Island", 0, true)]
    [InlineData("Juju Bubble", "{1}", "Island", 1, false)]
    public void Illusory_Demon_Skittering_Horror_Straw_Golem_and_Juju_Bubble_cant_bear_a_spell(string name, string cost, string what, int by, bool gone)
    {
        var game = Start();
        var it = Play(game, name, cost);
        Assert.Equal((Zone.Battlefield, name == "Illusory Demon"), (In(game, it), Has(game, it, "Flying")));
        var who = by == 0 ? P0 : P1;
        if (by == 1)
            Next(game, P1);
        var card = Put(game, Any(what), who, Zone.Hand);
        Mana(game, 4, who);
        game.Emit(new PriorityGiven(who));
        game.Take(game.LegalActions(who).First(x => x is CastSpell cast && cast.Card == card || x is PlayLand land && land.Card == card), who);
        game.CheckStateAndTriggers();
        if (gone)
            ResolveTop(game);
        Assert.Equal((gone ? Zone.Graveyard : Zone.Battlefield, what == "Island" ? 0 : 1), (In(game, it), game.State.Stack.Count));
    }

    [Fact]
    public void Juju_Bubble_wants_more_each_upkeep_and_gives_life()
    {
        var game = Start(new Do(no: "Pattern"));
        var it = Play(game, "Juju Bubble", "{1}");
        Pay(game, it, "{2}");
        Assert.Equal(21, Life(game));
        void Upkeep(string mana)
        {
            game.Emit(new TurnBegan(game.State.Turn + 1, P0));
            game.Emit(new StepBegan(Step.Upkeep, P0));
            Pool(game, mana);
            Settle(game);
        }
        Upkeep("{1}");
        Assert.Equal((Zone.Battlefield, 1, 0), (In(game, it), Counters(game, it, "age"), game.P0().Pool.Total));
        Upkeep("{1}");
        Assert.Equal((Zone.Graveyard, 1), (In(game, it), game.P0().Pool.Total));
    }

    [Theory]
    [InlineData("Giant Growth", "Mine", true)]
    [InlineData("Prodigal Sorcerer", "Mine", true)]
    [InlineData("Giant Growth", "Other", false)]
    public void Illusionary_Armor_cant_bear_a_target(string what, string target, bool gone)
    {
        var game = Start(new Do("Mine"), new Do(target));
        var mine = Mine(game);
        Mine(game, name: "Other");
        var it = Play(game, "Illusionary Armor", "{4}{U}");
        Assert.Equal(("6/6", mine), (PT(game, mine), game.State.Object(it).AttachedTo));
        if (what == "Prodigal Sorcerer")
            Pay(game, Put(game, what, P1), "{T}", by: P1);
        else
            Cast(game, what, P1);
        Assert.Equal(gone ? Zone.Graveyard : Zone.Battlefield, In(game, it));
    }

    [Fact]
    public void Spiritual_Asylum_shrouds_your_side_until_you_attack()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        var (land, rock, theirs) = (Add(game, "Island"), Add(game, "Artifact {1}"), Add(game, "Island", P1));
        var it = Play(game, "Spiritual Asylum", "{2}{W}{W}");
        Assert.Equal((true, true, false, false, false), (Has(game, mine, "Shroud"), Has(game, land, "Shroud"), Has(game, rock, "Shroud"), Has(game, foe, "Shroud"), Has(game, theirs, "Shroud")));
        Next(game, P1);
        Fight(game, [foe]);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Next(game, P0);
        Fight(game, [mine]);
        Assert.Equal((Zone.Graveyard, false), (In(game, it), Has(game, mine, "Shroud")));
    }

    [Fact]
    public void Sleep_Magic_holds_a_creature_until_it_is_hurt()
    {
        var game = Start(new Do("Foe"), new Do("Foe"));
        var foe = Foe(game, 2, 3);
        var it = Play(game, "Sleep Magic", "{U}");
        Assert.True(Tapped(game, foe));
        void Untaps()
        {
            Next(game, P1, Step.Untap);
            Combat(game, Step.Untap, []);
        }
        Untaps();
        Assert.True(Tapped(game, foe));
        Hit(game, foe, Mine(game), 1);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Hit(game, it, foe, 1);
        Assert.Equal((Zone.Graveyard, true), (In(game, it), Tapped(game, foe)));
        Untaps();
        Assert.False(Tapped(game, foe));
    }

    [Theory]
    [InlineData("P1", 17, Zone.Battlefield)]
    [InlineData("Foe", 20, Zone.Graveyard)]
    public void Goblin_Boom_Keg_blows_up_in_your_upkeep(string target, int life, Zone zone)
    {
        var game = Start(new Do(target));
        var foe = Foe(game, 3, 3);
        var it = Play(game, "Goblin Boom Keg", "{4}");
        Next(game, P1, Step.Upkeep);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Next(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Graveyard, life, zone), (In(game, it), Life(game, P1), In(game, foe)));
    }

    [Fact]
    public void Goblin_Boom_Keg_blows_up_when_destroyed()
    {
        var game = Start(new Do("P1"), new Do("Goblin Boom Keg"));
        Enter(game, "Goblin Boom Keg");
        Cast(game, "Disenchant", P1);
        Assert.Equal(17, Life(game, P1));
    }

    // ---- Searches ----

    /// <summary>Answers as another does, and keeps what each search offered: "0: Forest,Island ≤1".</summary>
    sealed class Seeker(IDecisionMaker by, List<string> offers) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseTargets { Prompt: "Search: choose cards" } search)
                offers.Add($"{search.Player.Value}: {string.Join(",", search.Candidates.Select(x => state.Object(x.Object.Value).Card.Name).Distinct().Order(StringComparer.Ordinal))} ≤{search.Max}");
            return by.Decide(state, decision);
        }
    }

    static (Game Game, List<string> Offers) Seek(Do first = null, Do second = null)
    {
        (first, second) = (first ?? new Do(), second ?? new Do());
        List<string> offers = [];
        var game = Start(new Seeker(first, offers), new Seeker(second, offers));
        _agents.Remove(game);
        _agents.Add(game, [first, second]);
        return (game, offers);
    }

    static string Told(List<string> offers) => string.Join(" / ", offers);

    /// <summary>Puts cards, named with ";" between, into a library.</summary>
    static ObjectId[] Stock(Game game, string cards, PlayerId? of = null) => [.. cards.Split(';', StringSplitOptions.RemoveEmptyEntries).Select(x => Add(game, x, of, Zone.Library))];

    static string Shuffles(Game game) => string.Join(":", new[] { P0, P1 }.Select(x => game.Log.OfType<LibraryShuffled>().Count(y => y.Player == x)));

    /// <summary>What left the libraries and where it is: "Hand Island", "Tapped Forest"; the cards of the hand that everyone has seen are "Shown".</summary>
    static string Fetched(Game game)
    {
        var shown = game.Log.OfType<Revealed>().Where(x => x.To is null).SelectMany(x => x.Objects).ToHashSet();
        return string.Join(",", game.Log.OfType<ZoneMoved>().Where(x => x.From == Zone.Library).Select(x => game.State.Object(x.Object)).DistinctBy(x => x.Id)
            .Select(x => $"{(x.Zone == Zone.Hand && shown.Contains(x.Id) ? "Shown" : x.Zone == Zone.Battlefield ? x.Tapped ? "Tapped" : "Untapped" : x.Zone)} {x.Card.Name}{(x.Controller == P1 ? "'" : "")}")
            .Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("Fierce Empath", "{2}{G}", "Elephant 6/6 {5}{G};Ox 4/4 {4}{G};Wurm 7/7 {6}{G};Akroma's Memorial", "Elephant,Wurm ≤1", "Shown Elephant")]
    [InlineData("Ranger-Captain of Eos", "{1}{W}{W}", "Rat 1/1 {B};Ornithopter;Ox 2/2 {1}{W};Opt", "Ornithopter,Rat ≤1", "Shown Rat")]
    [InlineData("Ranger of Eos", "{3}{W}", "Rat 1/1 {B};Ornithopter;Elk 1/1 {G};Ox 2/2 {1}{W};Opt", "Elk,Ornithopter,Rat ≤2", "Shown Elk,Shown Rat")]
    [InlineData("Recruiter of the Guard", "{2}{W}", "Rat 5/2 {5}{B};Ox 1/3 {W};Artifact {1}", "Rat ≤1", "Shown Rat")]
    [InlineData("Shield-Wall Sentinel", "{4}", "Wall of Omens;Rat 1/1 {B};Gatecreeper Vine", "Gatecreeper Vine,Wall of Omens ≤1", "Shown Wall of Omens")]
    [InlineData("District Guide", "{2}{G}", "Boros Guildgate;Taiga;Island;Rat 1/1 {B}", "Boros Guildgate,Forest,Island ≤1", "Shown Boros Guildgate")]
    [InlineData("Gatecreeper Vine", "{1}{G}", "Boros Guildgate;Taiga;Island;Rat 1/1 {B}", "Boros Guildgate,Forest,Island ≤1", "Shown Island")]
    [InlineData("Howling Wolf", "{2}{G}{G}", "Howling Wolf;Howling Wolf;Howling Wolf;Howling Wolf;Wolf 2/2 {G}", "Howling Wolf ≤3", "Shown Howling Wolf,Shown Howling Wolf,Shown Howling Wolf")]
    [InlineData("Battalion Foot Soldier", "{2}{W}", "Battalion Foot Soldier;Battalion Foot Soldier;Battalion Foot Soldier;Battalion Foot Soldier;Rat 1/1 {B}", "Battalion Foot Soldier ≤4", "Shown Battalion Foot Soldier,Shown Battalion Foot Soldier,Shown Battalion Foot Soldier,Shown Battalion Foot Soldier")]
    [InlineData("Micromancer", "{3}{U}", "Opt;Blaze;Think Twice;Rat 1/1 {B};Artifact {1}", "Blaze,Opt ≤1", "Shown Blaze")]
    [InlineData("Spellseeker", "{2}{U}", "Opt;Think Twice;Divination;Rat 1/1 {B};Artifact {1}", "Opt,Think Twice ≤1", "Shown Think Twice")]
    [InlineData("Caradora, Heart of Alacria", "{2}{G}{W}", "Bridled Bighorn;Smuggler's Copter;Rat 1/1 {B};Artifact {1}", "Bridled Bighorn,Smuggler's Copter ≤1", "Shown Smuggler's Copter")]
    [InlineData("Maximus, Knight Apparent", "{3}{R}", "Lightning Greaves;Bonesplitter;Darksteel Plate;Artifact {2}", "Lightning Greaves ≤1", "Shown Lightning Greaves")]
    [InlineData("Mycosynth Wellspring", "{2}", "Island;Taiga;Rat 1/1 {B}", "Forest,Island ≤1", "Shown Island")]
    [InlineData("Imperial Recruiter", "{2}{R}", "Rat 2/5 {5}{B};Ox 3/1 {W};Artifact {1}", "Rat ≤1", "Shown Rat")]
    [InlineData("Abzan Monument", "{2}", "Plains;Swamp;Island;Mountain;Bayou", "Forest,Plains,Swamp ≤1", "Shown Swamp")]
    [InlineData("Starfield Shepherd", "{3}{W}{W}", "Plains;Island;Snowfield Sinkhole;Rat 1/1 {B};Ox 2/2 {1}{W};Artifact {1}", "Plains,Rat ≤1", "Shown Plains")]
    [InlineData("Outcaster Greenblade", "{2}{G}", "Desert;Island;Taiga;Rat 1/1 {B}", "Desert,Forest,Island ≤1", "Shown Desert")]
    [InlineData("Rune-Scarred Demon", "{5}{B}{B}", "Opt;Rat 1/1 {B}", "Forest,Opt,Rat ≤1", "Hand Opt")]
    [InlineData("Woodland Bellower", "{4}{G}{G}", "Elk 3/3 {2}{G};Ox 2/2 {W};Kodama of the West Tree;Wurm 4/4 {3}{G};Gold 1/1 {G}{W};Giant Growth", "Elk,Gold ≤1", "Untapped Gold")]
    [InlineData("Captain America, Liberator", "{3}{W}{W}", "Bonesplitter;Darksteel Plate;Hexplate Wallbreaker;Artifact {1}", "Bonesplitter,Darksteel Plate ≤1", "Untapped Darksteel Plate")]
    [InlineData("Quandrix Cultivator", "{1}{G}{G}{U}", "Island;Plains;Taiga", "Forest,Island ≤1", "Untapped Island")]
    [InlineData("Quandrix Cultivator", "{1}{G}{U}{U}", "Island;Plains;Taiga", "Forest,Island ≤1", "Untapped Island")]
    [InlineData("Scampering Surveyor", "{4}", "Hidden Courtyard;Island;Taiga;Rat 1/1 {B}", "Forest,Hidden Courtyard,Island ≤1", "Tapped Hidden Courtyard")]
    [InlineData("Wood Elves", "{2}{G}", "Taiga;Island;Elk 1/1 {G}", "Forest,Taiga ≤1", "Untapped Taiga")]
    [InlineData("Primeval Titan", "{4}{G}{G}", "Reliquary Tower;Island;Rat 1/1 {B}", "Forest,Island,Reliquary Tower ≤2", "Tapped Island,Tapped Reliquary Tower")]
    [InlineData("Phantom Carriage", "{4}{U}{U}", "Think Twice;Baithook Angler // Hook-Haunt Drifter;Opt;Rat 1/1 {B}", "Baithook Angler // Hook-Haunt Drifter,Think Twice ≤1", "Graveyard Baithook Angler // Hook-Haunt Drifter")]
    [InlineData("Iname, Death Aspect", "{4}{B}{B}", "Spirit 1/1 {W};Kodama of the West Tree;Changeling Outcast;Rat 1/1 {B}", "Changeling Outcast,Kodama of the West Tree,Spirit ≤3", "Graveyard Changeling Outcast,Graveyard Kodama of the West Tree,Graveyard Spirit")]
    [InlineData("Disciples of Gix", "{4}{B}{B}", "Artifact {1};Bonesplitter;Ornithopter;Darksteel Plate;Rat 1/1 {B}", "Artifact,Bonesplitter,Darksteel Plate,Ornithopter ≤3", "Graveyard Artifact,Graveyard Bonesplitter,Graveyard Ornithopter")]
    [InlineData("Gravebreaker Lamia", "{4}{B}", "Opt;Rat 1/1 {B}", "Forest,Opt,Rat ≤1", "Graveyard Rat")]
    public void A_creature_or_artifact_entering_fetches_what_it_names(string name, string cost, string stock, string offers, string fetched)
    {
        var picks = string.Join("|", fetched.Split(',').Select(x => x[(x.IndexOf(' ') + 1)..]));
        var (game, offered) = Seek(new Do(picks));
        Stock(game, stock);
        Stock(game, stock, P1);
        var it = Play(game, name, cost);
        Assert.Equal(("0: " + offers, fetched, "1:0"), (offered[0], Fetched(game), Shuffles(game)));
        Assert.Equal((1, true), (offered.Count, In(game, it) == Zone.Battlefield));
    }

    [Theory]
    [InlineData("Fierce Empath", "Elephant 6/6 {5}{G}", true)]
    [InlineData("Ranger-Captain of Eos", "Rat 1/1 {B}", true)]
    [InlineData("Ranger of Eos", "Rat 1/1 {B}", true)]
    [InlineData("Recruiter of the Guard", "Rat 1/1 {B}", true)]
    [InlineData("Shield-Wall Sentinel", "Wall of Omens", true)]
    [InlineData("District Guide", "", true)]
    [InlineData("Gatecreeper Vine", "", true)]
    [InlineData("Howling Wolf", "Howling Wolf", true)]
    [InlineData("Battalion Foot Soldier", "Battalion Foot Soldier", true)]
    [InlineData("Micromancer", "Opt", true)]
    [InlineData("Spellseeker", "Opt", true)]
    [InlineData("Alpine Houndmaster", "Igneous Cur", true)]
    [InlineData("Caradora, Heart of Alacria", "Smuggler's Copter", true)]
    [InlineData("Maximus, Knight Apparent", "Lightning Greaves", true)]
    [InlineData("Mycosynth Wellspring", "", true)]
    [InlineData("Woodland Bellower", "Elf 1/1 {G}", true)]
    [InlineData("Captain America, Liberator", "Bonesplitter", true)]
    [InlineData("Quandrix Cultivator", "", true)]
    [InlineData("Yavimaya Dryad", "", true)]
    [InlineData("Primeval Titan", "", true)]
    [InlineData("Phantom Carriage", "Think Twice", true)]
    [InlineData("Iname, Death Aspect", "Spirit 1/1 {W}", true)]
    [InlineData("Hoarding Dragon", "Bonesplitter", true)]
    [InlineData("Scampering Surveyor", "", false)]
    [InlineData("Wood Elves", "", false)]
    [InlineData("Disciples of Gix", "Bonesplitter", false)]
    [InlineData("Gravebreaker Lamia", "", false)]
    [InlineData("Imperial Recruiter", "Rat 1/1 {B}", false)]
    [InlineData("Abzan Monument", "", false)]
    [InlineData("Outcaster Greenblade", "", false)]
    [InlineData("Starfield Shepherd", "Rat 1/1 {B}", false)]
    [InlineData("Rune-Scarred Demon", "", false)]
    [InlineData("Endless Horizons", "Plains", false)]
    [InlineData("Skyship Weatherlight", "Bonesplitter", false)]
    [InlineData("Dwarven Recruiter", "Dwarven Recruiter", false)]
    public void Only_who_may_search_can_decline_it(string name, string stock, bool may)
    {
        var (game, offered) = Seek(new Do(yes: false));
        Stock(game, stock);
        Enter(game, name);
        Assert.Equal((may ? 0 : 1, may ? "0:0" : "1:0"), (offered.Count, Shuffles(game)));
    }

    [Fact]
    public void The_keywords_beside_the_searches_are_there()
    {
        var game = Start(new Do(yes: false));
        Assert.All(new[] { ("Shield-Wall Sentinel", "Defender"), ("Gatecreeper Vine", "Defender"), ("Rune-Scarred Demon", "Flying"), ("Starfield Shepherd", "Flying"), ("Gravebreaker Lamia", "Lifelink"), ("Primeval Titan", "Trample"), ("Phantom Carriage", "Flying"), ("Maximus, Knight Apparent", "Trample"), ("Hoarding Dragon", "Flying"), ("Imperial Hellkite", "Flying"), ("Ratcatcher", "Fear"), ("Kodama of the West Tree", "Reach"), ("Sidisi, Undead Vizier", "Deathtouch"), ("Hexhaven Invigorator", "Vigilance"), ("Zur the Enchanter", "Flying"), ("Yavimaya Dryad", "Forestwalk"), ("Avatar of Growth", "Trample"), ("Gloryheath Lynx", "Lifelink"), ("Guardian Sunmare", "Ward") },
            x => Assert.True(Has(game, Enter(game, x.Item1), x.Item2), x.Item1));
    }

    [Theory]
    [InlineData("Primal Druid", "{1}{G}", "Island;Taiga", "Forest,Island ≤1", "Tapped Island", true)]
    [InlineData("Seedguide Ash", "{4}{G}", "Taiga;Taiga;Bayou;Island", "Bayou,Forest,Taiga ≤3", "Tapped Bayou,Tapped Taiga,Tapped Taiga", true)]
    [InlineData("Draconic Muralists", "{3}{G}", "Dragon Whelp;Changeling Outcast;Rat 1/1 {B}", "Changeling Outcast,Dragon Whelp ≤1", "Shown Dragon Whelp", true)]
    [InlineData("Yavimaya Elder", "{1}{G}{G}", "Island;Swamp;Taiga", "Forest,Island,Swamp ≤2", "Shown Island,Shown Swamp", true)]
    [InlineData("Rootless Yew", "{3}{G}{G}", "Elephant 6/1 {G};Wall 0/7 {G};Ox 5/5 {G};Akroma's Memorial", "Elephant,Wall ≤1", "Shown Wall", false)]
    public void A_creature_dying_fetches_what_it_names(string name, string cost, string stock, string offers, string fetched, bool may)
    {
        var picks = string.Join("|", fetched.Split(',').Select(x => x[(x.IndexOf(' ') + 1)..]));
        foreach (var yes in new[] { true, false })
        {
            var (game, offered) = Seek(new Do(picks, yes: yes));
            Stock(game, stock);
            var it = Play(game, name, cost);
            Assert.Empty(offered);
            Dies(game, it);
            var searched = yes || !may;
            Assert.Equal((searched ? "0: " + offers : "", searched ? fetched : "", searched ? "1:0" : "0:0"), (Told(offered), Fetched(game), Shuffles(game)));
        }
    }

    [Fact]
    public void Yavimaya_Elder_is_sacrificed_for_a_card_and_two_lands()
    {
        var (game, _) = Seek(new Do("Island|Swamp"));
        Stock(game, "Island;Swamp");
        var it = Put(game, "Yavimaya Elder");
        Pay(game, it, "{2}");
        Assert.Equal((Zone.Graveyard, 3), (In(game, it), Hand(game)));
    }

    [Fact]
    public void Mycosynth_Wellspring_fetches_again_as_it_goes()
    {
        var (game, offered) = Seek(new Do("Island|Swamp"));
        Stock(game, "Island;Swamp;Taiga");
        var it = Enter(game, "Mycosynth Wellspring");
        Leaves(game, it, Zone.Hand);
        Assert.Single(offered);
        game.MoveToZone(it, Zone.Battlefield);
        Settle(game);
        Dies(game, it);
        Assert.Equal((3, "Shown Forest,Shown Island,Shown Swamp"), (offered.Count, Fetched(game)));
    }

    [Fact]
    public void Alpine_Houndmaster_calls_a_dog_of_each_kind_and_leads_the_pack()
    {
        var (game, offered) = Seek(new Do("Alpine Watchdog|Igneous Cur"));
        Stock(game, "Alpine Watchdog;Alpine Watchdog;Igneous Cur;Igneous Cur;Dog 1/1 {W}");
        var it = Play(game, "Alpine Houndmaster", "{R}{W}");
        Assert.Equal(("Shown Alpine Watchdog,Shown Igneous Cur", "1:0"), (Fetched(game), Shuffles(game)));
        Assert.DoesNotContain(offered, x => x.Contains("Dog,") || x.Contains("Forest"));
        var (first, second) = (Mine(game), Mine(game));
        Mine(game);
        Fight(game, [it, first, second]);
        Assert.Equal(("4/2", 12), (PT(game, it), Life(game, P1)));
        Next(game, P1);
        Next(game, P0);
        game.Emit(new Untapped(it));
        Fight(game, [it]);
        Assert.Equal(("2/2", 10), (PT(game, it), Life(game, P1)));
    }

    [Theory]
    [InlineData("Alpine Watchdog", "Shown Alpine Watchdog")]
    [InlineData("Igneous Cur", "Shown Igneous Cur")]
    public void Alpine_Houndmaster_finds_one_dog_where_there_is_one(string stock, string fetched)
    {
        var (game, _) = Seek();
        Stock(game, stock);
        Enter(game, "Alpine Houndmaster");
        Assert.Equal(fetched, Fetched(game));
    }

    [Fact]
    public void Caradora_adds_a_counter_to_those_put_on_your_creatures_and_vehicles()
    {
        var game = Start();
        ObjectId[] ids = [Mine(game), Foe(game), Put(game, "Smuggler's Copter"), Add(game, "Artifact {1}")];
        Count(game, ids[0], "charge", 1);
        foreach (var id in ids)
            Count(game, id, "+1/+1", 1);
        Enter(game, "Caradora, Heart of Alacria");
        Cast(game, "Steady Progress");
        Assert.Equal([3, 2, 3, 2, 2], [.. ids.Select(x => Counters(game, x)), Counters(game, ids[0], "charge")]);
    }

    [Fact]
    public void Maximus_melts_an_artifact_for_energy()
    {
        var game = Start(new Do("Mine|Artifact"));
        Mine(game);
        var it = Play(game, "Maximus, Knight Apparent", "{3}{R}");
        Assert.False(Offered(game, it, "{1}"));
        Add(game, "Artifact {1}");
        Pay(game, it, "{1}");
        Assert.Equal((2, 0, 1), (game.P0().Energy, On(game, "Artifact"), On(game, "Mine")));
    }

    [Fact]
    public void Ranger_Captain_of_Eos_silences_your_opponents_for_the_turn()
    {
        var game = Start();
        var it = Play(game, "Ranger-Captain of Eos", "{1}{W}{W}");
        var (shock, golem, mine) = (Put(game, "Shock", P1, Zone.Hand), Put(game, "Ambush Viper", P1, Zone.Hand), Put(game, "Shock", P0, Zone.Hand));
        Assert.True(CanCast(game, shock, P1));
        Pay(game, it);
        Assert.Equal((Zone.Graveyard, false, true, true), (In(game, it), CanCast(game, shock, P1), CanCast(game, golem, P1), CanCast(game, mine)));
        Next(game, P1);
        Assert.True(CanCast(game, shock, P1));
    }

    [Theory]
    [InlineData(true, "Shown Elf")]
    [InlineData(false, "")]
    public void Pattern_Matcher_finds_the_double_of_another_creature_of_yours(bool elf, string fetched)
    {
        var (game, offered) = Seek(new Do("Pattern Matcher|Artifact|Foe|Elf"));
        if (elf)
            Add(game, "Elf 1/1 {G}");
        Foe(game);
        Add(game, "Artifact {1}");
        Stock(game, "Elf 1/1 {G};Rat 1/1 {B};Pattern Matcher;Artifact {1}");
        Put(game, Creature("Foe"), P0, Zone.Library);
        Play(game, "Pattern Matcher", "{4}");
        Assert.Equal((elf ? "0: Elf ≤1" : "", fetched, "1:0"), (Told(offered), Fetched(game), Shuffles(game)));
    }

    [Theory]
    [InlineData("mine", "Shown Elf")]
    [InlineData("token", "")]
    [InlineData("theirs", "")]
    public void Remembrance_finds_the_double_of_your_dead(string whose, string fetched)
    {
        var (game, offered) = Seek(new Do("Rat|Elf"));
        Play(game, "Remembrance", "{3}{W}");
        Stock(game, "Elf 1/1 {G};Rat 1/1 {B}");
        Dies(game, Put(game, Any("Elf 1/1 {G}") with { IsToken = whose == "token" }, whose == "theirs" ? P1 : P0));
        Assert.Equal((fetched == "" ? "" : "0: Elf ≤1", fetched), (Told(offered), Fetched(game)));
    }

    [Theory]
    [InlineData(2, false, "{4}{U}")]
    [InlineData(2, true, "{3}{U}")]
    public void Frostpyre_Arcanist_finds_what_you_have_cast_before(int copies, bool giant, string cost)
    {
        var (game, offered) = Seek(new Do("Shock|Rat|Opt"));
        if (giant)
        {
            Mine(game, type: "Giant");
            Mine(game, type: "Wizard");
        }
        Foe(game, type: "Giant");
        Stock(game, string.Join(";", Enumerable.Repeat("Opt", copies)) + ";Shock;Rat 1/1 {B}");
        Add(game, "Opt", zone: Zone.Graveyard);
        Add(game, "Rat 1/1 {B}", zone: Zone.Graveyard);
        Add(game, "Shock", P1, Zone.Graveyard);
        var it = Play(game, "Frostpyre Arcanist", cost);
        Assert.Equal(("0: Opt ≤1", "Shown Opt", "1:0", "2/5"), (Told(offered), Fetched(game), Shuffles(game), PT(game, it)));
    }

    [Theory]
    [InlineData(0, "{G}{G}", 0, "")]
    [InlineData(2, "{2}{G}{G}", 2, "Shown Island,Shown Swamp")]
    [InlineData(4, "{4}{G}{G}", 3, "Shown Forest,Shown Island,Shown Swamp")]
    public void Fblthp_finds_x_different_basics(int x, string mana, int most, string fetched)
    {
        var (game, offered) = Seek(new Do("Island|Swamp|Forest", number: x));
        Stock(game, "Island;Island;Swamp;Swamp;Taiga");
        var it = Spend(game, "Fblthp, Knows the Way", mana);
        Assert.Equal((x == 0 ? "" : $"0: Forest,Island,Swamp ≤{most}", fetched, "1:0"), (Told(offered), Fetched(game), Shuffles(game)));
        Lands(game, P0, "Island", "Island", "Taiga");
        Lands(game, P1, "Swamp");
        Assert.Equal("3/2", PT(game, it));
    }

    [Fact]
    public void Starfield_Shepherd_warps_in_and_out()
    {
        var (game, offered) = Seek();
        var it = Spend(game, "Starfield Shepherd", "{1}{W}", Warp);
        Assert.Equal((Zone.Battlefield, 0), (In(game, it), offered.Count));
        Combat(game, Step.End, []);
        Assert.Equal((Zone.Exile, false), (In(game, it), CanCast(game, it)));
        Next(game, P1);
        Next(game, P0);
        Spend(game, it, "{3}{W}{W}");
        Combat(game, Step.End, []);
        Assert.Equal(Zone.Battlefield, In(game, it));
    }

    [Fact]
    public void Outcaster_Greenblade_grows_with_your_deserts()
    {
        var game = Start();
        var it = Enter(game, "Outcaster Greenblade");
        Lands(game, P1, "Desert");
        Lands(game, P0, "Island");
        Assert.Equal("1/2", PT(game, it));
        Lands(game, P0, "Desert", "Desert");
        Assert.Equal("3/4", PT(game, it));
    }

    [Fact]
    public void Abzan_Monument_becomes_a_spirit_as_tough_as_your_toughest()
    {
        var game = Start();
        var it = Enter(game, "Abzan Monument");
        Mine(game, 7, 1);
        Mine(game, 1, 4);
        Foe(game, 1, 9);
        OnlyAsASorcery(game, it, "{1}{W}{B}{G}");
        Pay(game, it, "{1}{W}{B}{G}{T}");
        Assert.Equal((Zone.Graveyard, "4/4 White Creature Spirit"), (In(game, it), Looks(game, Tokens(game).Single().Id)));
    }

    [Theory]
    [InlineData("P0", "Tapped Taiga")]
    [InlineData("P1", "Tapped Taiga'")]
    public void Yavimaya_Dryad_gives_a_forest_to_the_target_player(string player, string fetched)
    {
        var (game, offered) = Seek(new Do($"{player}|Taiga"));
        Stock(game, "Taiga;Island");
        var it = Play(game, "Yavimaya Dryad", "{1}{G}{G}");
        Assert.Equal(("0: Forest,Taiga ≤1", fetched, "1:0"), (Told(offered), Fetched(game), Shuffles(game)));
        var foe = Foe(game);
        Fight(game, [it], (foe, it));
        Assert.Equal(player == "P1" ? 18 : 20, Life(game, P1));
    }

    [Theory]
    [InlineData(true, true, "1:1")]
    [InlineData(true, false, "1:0")]
    [InlineData(false, true, "0:1")]
    public void Jungle_Wayfinder_lets_each_player_find_a_basic(bool mine, bool theirs, string shuffles)
    {
        var (game, offered) = Seek(new Do("Island", yes: mine), new Do("Swamp", yes: theirs));
        Stock(game, "Island;Taiga");
        Stock(game, "Swamp;Taiga", P1);
        Play(game, "Jungle Wayfinder", "{2}{G}");
        Assert.Equal((string.Join(" / ", new[] { mine ? "0: Forest,Island ≤1" : "", theirs ? "1: Plains,Swamp ≤1" : "" }.Where(x => x != "")), string.Join(",", new[] { mine ? "Shown Island" : "", theirs ? "Shown Swamp'" : "" }.Where(x => x != "")), shuffles), (Told(offered), Fetched(game), Shuffles(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Old_Growth_Dryads_let_your_opponent_find_a_basic(bool yes)
    {
        var (game, offered) = Seek(new Do("Island"), new Do("Swamp", yes: yes));
        Stock(game, "Island");
        Stock(game, "Swamp;Taiga", P1);
        var it = Play(game, "Old-Growth Dryads", "{G}");
        Assert.Equal((yes ? "1: Plains,Swamp ≤1" : "", yes ? "Tapped Swamp'" : "", yes ? "0:1" : "0:0", "3/3"), (Told(offered), Fetched(game), Shuffles(game), PT(game, it)));
    }

    [Fact]
    public void Avatar_of_Growth_is_cheaper_for_your_opponent_and_gives_each_two_basics()
    {
        var (game, offered) = Seek(new Do("Island|Swamp", yes: false), new Do("Swamp|Island"));
        Stock(game, "Island;Swamp;Taiga");
        Stock(game, "Swamp;Island;Taiga", P1);
        Play(game, "Avatar of Growth", "{3}{G}{G}");
        Assert.Equal(("0: Forest,Island,Swamp ≤2 / 1: Island,Plains,Swamp ≤2", "Untapped Island,Untapped Island',Untapped Swamp,Untapped Swamp'", "1:1"), (Told(offered), Fetched(game), Shuffles(game)));
    }

    [Theory]
    [InlineData("One with Nature", "{G}")]
    [InlineData("Centaur Rootcaster", "{3}{G}")]
    public void One_with_Nature_and_Centaur_Rootcaster_find_a_basic_by_combat_damage(string name, string cost)
    {
        var (game, offered) = Seek(new Do("Mine|Island"));
        var (mine, foe) = (Mine(game), Foe(game, 0, 9));
        Stock(game, "Island;Taiga");
        var it = Play(game, name, cost);
        var hits = name == "One with Nature" ? mine : it;
        Hit(game, hits, P1, 1, combat: false);
        Fight(game, [hits], (foe, hits));
        Assert.Empty(offered);
        game.Emit(new Untapped(hits));
        Fight(game, [hits]);
        Assert.Equal(("0: Forest,Island ≤1", "Tapped Island", "1:0"), (Told(offered), Fetched(game), Shuffles(game)));
    }

    [Theory]
    [InlineData("One with Nature")]
    [InlineData("Centaur Rootcaster")]
    [InlineData("Higure, the Still Wind")]
    public void They_neednt_search_by_combat_damage(string name)
    {
        var (game, offered) = Seek(new Do("Mine", yes: false));
        var mine = Mine(game);
        Stock(game, "Ninja of the Deep Hours");
        var it = Cast(game, name);
        game.Emit(new SummoningSicknessCleared(P0));
        Fight(game, [name == "One with Nature" ? mine : it]);
        Assert.Equal((0, "0:0", true), (offered.Count, Shuffles(game), Life(game, P1) < 20));
    }

    [Fact]
    public void Higure_sneaks_in_finds_a_ninja_and_hides_another()
    {
        var (game, offered) = Seek(new Do("Fallen Shinobi|Foe|Ninja"));
        var (mine, foe) = (Mine(game), Foe(game, 0, 9));
        Stock(game, "Fallen Shinobi;Changeling Outcast;Rat 1/1 {B}");
        var it = Put(game, "Higure, the Still Wind", zone: Zone.Hand);
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers })
            Combat(game, step, [mine]);
        Pay(game, it, "{2}{U}{U}");
        Assert.Equal(("Hand,Battlefield", true, true), (Zones(game, mine, it), Tapped(game, it), game.State.Object(it).Attacking));
        Combat(game, Step.CombatDamage, [mine]);
        Assert.Equal((17, "0: Changeling Outcast,Fallen Shinobi ≤1", "Shown Fallen Shinobi", "1:0"), (Life(game, P1), Told(offered), Fetched(game), Shuffles(game)));
        game.Emit(new CombatEnded());
        Mine(game, name: "Bear");
        var ninja = Mine(game, 1, 1, "Ninja", "Ninja");
        Pay(game, it, "{2}");
        Fight(game, [ninja], (foe, ninja));
        Assert.Equal(16, Life(game, P1));
        Next(game, P0);
        game.Emit(new Untapped(ninja));
        Fight(game, [ninja], (foe, ninja));
        Assert.Equal(16, Life(game, P1));
    }

    [Theory]
    [InlineData("plain", "", 18)]
    [InlineData("counter", "Tapped Island", 19)]
    [InlineData("equipment", "Tapped Island", 19)]
    [InlineData("my aura", "Tapped Island", 19)]
    [InlineData("their aura", "", 20)]
    public void Kodama_of_the_West_Tree_lets_the_modified_trample_and_find_land(string how, string fetched, int life)
    {
        var (game, offered) = Seek(new Do("Mine|Island", yes: false), new Do("Mine"));
        var it = Play(game, "Kodama of the West Tree", "{2}{G}");
        Assert.Equal("3/3", PT(game, it));
        var mine = Mine(game);
        Stock(game, "Island;Taiga");
        if (how == "counter")
            Count(game, mine, "charge", 1);
        else if (how == "equipment")
            game.Emit(new Attached(Put(game, "Whispersilk Cloak"), mine));
        else if (how.EndsWith("aura"))
            game.Emit(new Attached(Put(game, "Pacifism", how == "my aura" ? P0 : P1), mine));
        Assert.Equal(fetched != "", Has(game, mine, "Trample"));
        if (how.EndsWith("aura"))
        {
            Hit(game, mine, P1, 1);
            Assert.Equal((fetched, how == "my aura" ? "1:0" : "0:0"), (Fetched(game), Shuffles(game)));
            return;
        }
        var foe = Foe(game, 0, 1);
        Fight(game, [mine], how == "counter" ? [(foe, mine)] : []);
        Assert.Equal((fetched, fetched == "" ? 0 : 1, how == "equipment" ? 18 : life), (Fetched(game), offered.Count, Life(game, P1)));
    }

    [Theory]
    [InlineData(true, "Tapped Island,Tapped Taiga")]
    [InlineData(false, "")]
    public void Primeval_Titan_finds_two_more_lands_as_it_attacks(bool yes, string fetched)
    {
        var (game, offered) = Seek(new Do("Island|Taiga", yes: yes));
        var it = Put(game, "Primeval Titan");
        Settle(game);
        offered.Clear();
        var before = game.State.Battlefield.Count(x => x.Card.IsLand);
        Stock(game, "Island;Taiga");
        Fight(game, [it]);
        Assert.Equal((yes ? "0: Forest,Island,Taiga ≤2" : "", yes ? 2 : 0, 14), (Told(offered), game.State.Battlefield.Count(x => x.Card.IsLand) - before, Life(game, P1)));
        Assert.All(fetched.Split(',', StringSplitOptions.RemoveEmptyEntries), x => Assert.Contains(x, Fetched(game)));
    }

    [Fact]
    public void Lumbering_Worldwagon_finds_land_as_it_comes_and_goes_and_grows_with_it()
    {
        var (game, offered) = Seek(new Do("Island|Swamp|Four"));
        Stock(game, "Island;Swamp;Taiga");
        Lands(game, P1, "Swamp", "Swamp");
        var it = Play(game, "Lumbering Worldwagon", "{2}{G}");
        Assert.Equal(("0: Forest,Island,Swamp ≤1", "Tapped Island", "1:0"), (Told(offered), Fetched(game), Shuffles(game)));
        Mine(game, 3, 3);
        Assert.False(Offered(game, it, "", "crew"));
        Mine(game, 1, 1, "Four");
        Pay(game, it, "", "crew");
        Assert.Equal("1/4", PT(game, it));
        game.Emit(new SummoningSicknessCleared(P0));
        Fight(game, [it]);
        Assert.Equal((18, "Tapped Island,Tapped Swamp", "2/4"), (Life(game, P1), Fetched(game), PT(game, it)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Bitterthorn_lives_and_its_bearer_finds_land(bool yes)
    {
        var (game, offered) = Seek(new Do("Mine|Island", yes: yes));
        Stock(game, "Island;Taiga");
        var it = Play(game, "Bitterthorn, Nissa's Animus", "{3}");
        var germ = Tokens(game).Single().Id;
        Assert.Equal(("1/1 Black Creature Germ Phyrexian", germ), (Looks(game, germ), game.State.Object(it).AttachedTo));
        game.Emit(new SummoningSicknessCleared(P0));
        Fight(game, [germ]);
        Assert.Equal((yes ? "0: Forest,Island ≤1" : "", yes ? "Tapped Island" : "", 19), (Told(offered), Fetched(game), Life(game, P1)));
        var mine = Mine(game);
        Begin(game, Step.Main2);
        Pay(game, it, "{3}");
        Assert.Equal(("3/3", Zone.Battlefield), (PT(game, mine), In(game, it)));
        Assert.Empty(Tokens(game));
    }

    [Theory]
    [InlineData("wall", "Tapped Island")]
    [InlineData("bear", "")]
    [InlineData("their wall", "")]
    public void Rampart_Architect_builds_walls_and_finds_land_when_they_fall(string dies, string fetched)
    {
        var (game, offered) = Seek(new Do("Island"));
        Stock(game, "Island;Taiga");
        var it = Play(game, "Rampart Architect", "{3}{G}");
        var wall = Tokens(game).Single().Id;
        Assert.Equal(("1/3 White Creature Wall", true), (Looks(game, wall), Has(game, wall, "Defender")));
        Fight(game, [it]);
        Assert.Equal(2, Tokens(game).Count);
        Dies(game, dies == "wall" ? wall : dies == "bear" ? Mine(game) : Put(game, "Wall of Omens", P1));
        Assert.Equal((fetched == "" ? "" : "0: Forest,Island ≤1", fetched), (Told(offered), Fetched(game)));
    }

    [Theory]
    [InlineData("Elk 1/1 {G}", 0, true, "Tapped Taiga")]
    [InlineData("Elk 1/1 {G}", 0, false, "")]
    [InlineData("Artifact {1}", 0, true, "")]
    [InlineData("Elk 1/1 {G}", 1, true, "")]
    public void Karametra_finds_a_forest_or_plains_for_each_creature_spell(string spell, int by, bool yes, string fetched)
    {
        var (game, offered) = Seek(new Do("Taiga", yes: yes));
        Stock(game, "Taiga;Snowfield Sinkhole;Island");
        var it = Play(game, "Karametra, God of Harvests", "{3}{G}{W}");
        if (by == 1)
            Next(game, P1);
        Cast(game, Any(spell), by == 0 ? P0 : P1);
        Assert.Equal((fetched == "" ? "" : "0: Forest,Snowfield Sinkhole,Taiga ≤1", fetched, true), (Told(offered), Fetched(game), Has(game, it, "Indestructible")));
    }

    [Theory]
    [InlineData("{G}{G}{G}{G}", false)]
    [InlineData("{G}{G}{G}{W}{W}", true)]
    [InlineData("{G}{G}{G}{B}{B}", false)]
    public void Karametra_is_a_creature_with_devotion_of_seven(string cost, bool creature)
    {
        var game = Start();
        var it = Enter(game, "Karametra, God of Harvests");
        Put(game, Thing("Aurora", cost, "Enchantment"), P0);
        Assert.Equal(creature ? "6/7" : "", creature ? PT(game, it) : Now(game, it).Types.Contains("Creature") ? "creature" : "");
    }

    [Theory]
    [InlineData(3, true, "Tapped Island,Tapped Swamp,Tapped Taiga")]
    [InlineData(1, true, "Tapped Island")]
    [InlineData(2, false, "")]
    public void Hexhaven_Invigorator_finds_as_many_lands_as_it_took_damage(int damage, bool yes, string fetched)
    {
        var (game, offered) = Seek(new Do("Island|Swamp|Taiga", yes: yes));
        Stock(game, "Island;Swamp;Taiga;Rat 1/1 {B}");
        var it = Play(game, "Hexhaven Invigorator", "{G}{G}{G}{G}");
        Hit(game, Foe(game), it, damage);
        Assert.Equal((yes ? $"0: Forest,Island,Swamp,Taiga ≤{damage}" : "", fetched, "6/6"), (Told(offered), Fetched(game), PT(game, it)));
    }

    [Theory]
    [InlineData("theirs", "Untapped Elk'")]
    [InlineData("mine under them", "Untapped Elk'")]
    [InlineData("mine", "Untapped Elk")]
    public void Pattern_of_Rebirth_gives_the_dead_creatures_controller_another(string whose, string fetched)
    {
        var (game, offered) = Seek(new Do("Host|Elk"), new Do("Elk"));
        var host = Put(game, Creature("Host"), whose == "theirs" ? P1 : P0);
        if (whose == "mine under them")
            game.Emit(new ControlChanged(host, P1));
        Stock(game, "Elk 5/5 {5}{G};Artifact {1}");
        Stock(game, "Elk 5/5 {5}{G};Artifact {1}", P1);
        Play(game, "Pattern of Rebirth", "{3}{G}");
        Dies(game, host);
        Assert.Equal((whose == "mine" ? "0: Elk ≤1" : "1: Elk ≤1", fetched, whose == "mine" ? "1:0" : "0:1"), (Told(offered), Fetched(game), Shuffles(game)));
    }

    [Theory]
    [InlineData(false, Zone.Graveyard)]
    [InlineData(true, Zone.Hand)]
    public void Pattern_of_Rebirth_neednt_be_used_and_wants_a_death(bool yes, Zone to)
    {
        var (game, offered) = Seek(null, new Do("Elk", yes: yes));
        var host = Foe(game);
        Stock(game, "Elk 5/5 {5}{G}", P1);
        Cast(game, "Pattern of Rebirth");
        Leaves(game, host, to);
        Assert.Empty(offered);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Zur_finds_an_enchantment_as_it_attacks(bool yes)
    {
        var (game, offered) = Seek(new Do("Mine|Holy Strength", yes: yes));
        Stock(game, "Holy Strength;Oblivion Ring;Mind Control;Artifact {1};Shock");
        var it = Play(game, "Zur the Enchanter", "{1}{W}{U}{B}");
        var mine = Mine(game);
        Fight(game, [it]);
        Assert.Equal((yes ? "0: Holy Strength,Oblivion Ring ≤1" : "", yes ? "Untapped Holy Strength" : "", yes ? "1:0" : "0:0", 19), (Told(offered), Fetched(game), Shuffles(game), Life(game, P1)));
        Assert.Equal(yes ? "3/4" : "2/2", PT(game, mine));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void Captain_America_brings_a_soldier_for_each_equipment_on_him(int worn)
    {
        var game = Start(new Do(yes: false));
        var it = Enter(game, "Captain America, Liberator");
        var other = Mine(game);
        game.Emit(new Attached(Put(game, "Bonesplitter"), other));
        for (var i = 0; i < worn; i++)
            game.Emit(new Attached(Put(game, "Lightning Greaves"), it));
        Fight(game, [it]);
        Assert.Equal(Enumerable.Repeat("1/1 White Creature Soldier", worn), Tokens(game).Select(x => Looks(game, x.Id)));
    }

    [Fact]
    public void Growth_Chamber_Guardian_adapts_and_finds_its_kind()
    {
        var (game, offered) = Seek();
        Stock(game, "Growth-Chamber Guardian;Growth-Chamber Guardian;Elf 1/1 {G}");
        var it = Play(game, "Growth-Chamber Guardian", "{1}{G}");
        Pay(game, it, "{2}{G}");
        Assert.Equal((2, "0: Growth-Chamber Guardian ≤1", "Shown Growth-Chamber Guardian", "1:0"), (Counters(game, it), Told(offered), Fetched(game), Shuffles(game)));
        Pay(game, it, "{2}{G}");
        Assert.Equal((2, 1), (Counters(game, it), offered.Count));
        Count(game, it, "charge", 1);
        Count(game, Mine(game), "+1/+1", 1);
        Assert.Single(offered);
        Count(game, it, "+1/+1", 1);
        Assert.Equal(2, offered.Count);
    }

    [Fact]
    public void Trail_of_Mystery_follows_what_is_face_down()
    {
        var (game, offered) = Seek(new Do("Island"));
        Stock(game, "Island;Taiga");
        Play(game, "Trail of Mystery", "{1}{G}");
        Cast(game, Bear);
        Assert.Empty(offered);
        var trickster = Spend(game, "Willbender", "{3}", FaceDown);
        Assert.Equal(("0: Forest,Island ≤1", "Shown Island", "1:0"), (Told(offered), Fetched(game), Shuffles(game)));
        TurnUp(game, trickster, "{1}{U}");
        Assert.Equal((1, "3/4"), (offered.Count, PT(game, trickster)));
        Next(game, P1);
        Assert.Equal("1/2", PT(game, trickster));
        Spend(game, "Branch of Vitu-Ghazi", "{3}", FaceDown, P1);
        Assert.Single(offered);
    }

    static bool CanTurnUp(Game game, ObjectId card, string mana)
    {
        Pool(game, mana);
        game.Emit(new PriorityGiven(P0));
        return game.LegalActions(P0).OfType<TurnFaceUp>().Any(x => x.Permanent == card);
    }

    static void TurnUp(Game game, ObjectId card, string mana)
    {
        foreach (var less in TooLittle(mana))
            Assert.False(CanTurnUp(game, card, less), $"turned up for {less}");
        Assert.True(CanTurnUp(game, card, mana));
        game.Take(game.LegalActions(P0).OfType<TurnFaceUp>().First(x => x.Permanent == card), P0);
        Settle(game);
        Assert.False(game.State.Object(card).FaceDown);
    }

    [Theory]
    [InlineData("Imperial Hellkite", "{6}{R}{R}", "Dragon Whelp;Changeling Outcast;Rat 1/1 {B}", "Changeling Outcast,Dragon Whelp ≤1", "Shown Dragon Whelp", true)]
    [InlineData("Imperial Hellkite", "{6}{R}{R}", "Dragon Whelp;Changeling Outcast;Rat 1/1 {B}", "", "", false)]
    [InlineData("Nervous Gardener", "{G}", "Taiga;Tolaria West;Island;Rat 1/1 {B}", "Forest,Island,Taiga ≤1", "Shown Taiga", true)]
    [InlineData("Nervous Gardener", "{G}", "Taiga;Tolaria West;Island;Rat 1/1 {B}", "Forest,Island,Taiga ≤1", "Shown Taiga", false)]
    public void Imperial_Hellkite_and_Nervous_Gardener_search_as_they_are_unmasked(string name, string cost, string stock, string offers, string fetched, bool yes)
    {
        var (game, offered) = Seek(new Do("Dragon Whelp|Taiga", yes: yes));
        Stock(game, stock);
        var it = Spend(game, name, "{3}", FaceDown);
        Assert.Equal(("2/2", 0, name == "Nervous Gardener"), (PT(game, it), offered.Count, Has(game, it, "Ward")));
        TurnUp(game, it, cost);
        Assert.Equal((offers == "" ? "" : "0: " + offers, fetched), (Told(offered), Fetched(game)));
        var other = Play(game, name, name == "Nervous Gardener" ? "{1}{G}" : "{5}{R}{R}");
        Assert.Equal((offers == "" ? 0 : 1, name == "Nervous Gardener" ? "2/2" : "6/6"), (offered.Count, PT(game, other)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Ratcatcher_catches_a_rat_each_upkeep(bool yes)
    {
        var (game, offered) = Seek(new Do("Typhoid Rats", yes: yes));
        Stock(game, "Typhoid Rats;Changeling Outcast;Elf 1/1 {G}");
        Play(game, "Ratcatcher", "{4}{B}{B}");
        Next(game, P1, Step.Upkeep);
        Assert.Empty(offered);
        Next(game, P0, Step.Upkeep);
        Assert.Equal((yes ? "0: Changeling Outcast,Typhoid Rats ≤1" : "", yes ? "Shown Typhoid Rats" : ""), (Told(offered), Fetched(game)));
    }

    [Theory]
    [InlineData("Mine", "Hand Opt")]
    [InlineData("Sidisi, Undead Vizier", "Hand Opt")]
    [InlineData("", "")]
    public void Sidisi_finds_any_card_for_an_exploited_creature(string exploited, string fetched)
    {
        var (game, offered) = Seek(new Do(exploited + "|Opt", yes: exploited != ""));
        Stock(game, "Opt;Rat 1/1 {B}");
        var mine = Mine(game);
        var it = Play(game, "Sidisi, Undead Vizier", "{3}{B}{B}");
        Assert.Equal((exploited == "" ? "" : "0: Forest,Opt,Rat ≤1", fetched, exploited == "Mine", exploited.StartsWith("Sidisi")), (Told(offered), Fetched(game), In(game, mine) == Zone.Graveyard, In(game, it) == Zone.Graveyard));
    }

    [Theory]
    [InlineData(true, "Exile Ornithopter,Hand Bonesplitter")]
    [InlineData(false, "Exile Bonesplitter,Exile Ornithopter")]
    public void Hoarding_Dragon_hoards_an_artifact_until_it_dies(bool yes, string fetched)
    {
        var (game, offered) = Seek(new Do("Bonesplitter", no: yes ? null : "hand"));
        Stock(game, "Bonesplitter;Ornithopter;Rat 1/1 {B}");
        var it = Play(game, "Hoarding Dragon", "{3}{R}{R}");
        Assert.Equal(("0: Bonesplitter,Ornithopter ≤1", "Exile Bonesplitter", "1:0"), (Told(offered), Fetched(game), Shuffles(game)));
        Enter(game, "Hoarding Dragon");
        Dies(game, it);
        Assert.Equal(fetched, Fetched(game));
    }

    [Theory]
    [InlineData("Migratory Greathorn", "{2}{G}", true, "Tapped Island")]
    [InlineData("Migratory Greathorn", "{3}{G}", false, "")]
    public void Migratory_Greathorn_finds_a_basic_as_it_mutates(string name, string cost, bool mutates, string fetched)
    {
        var (game, offered) = Seek(new Do("Human|Mine|Island", yes: mutates));
        Add(game, "Human 1/1 {W}");
        var mine = Mine(game);
        Stock(game, "Island;Taiga");
        Spend(game, name, cost, mutates ? Mutate : -1);
        Assert.Equal((fetched, mutates ? "3/4" : "2/2", mutates ? 1 : 0), (Fetched(game), PT(game, mine), offered.Count));
    }

    [Fact]
    public void Invasion_of_Zendikar_finds_two_basics_and_is_defeated_into_a_land_creature()
    {
        var (game, offered) = Seek(new Do("Island|Swamp"));
        Stock(game, "Island;Swamp;Taiga");
        var it = Play(game, "Invasion of Zendikar // Awakened Skyclave", "{3}{G}");
        Assert.Equal(("0: Forest,Island,Swamp ≤2", "Tapped Island,Tapped Swamp", "1:0", 3), (Told(offered), Fetched(game), Shuffles(game), Counters(game, it, "defense")));
        Hit(game, Mine(game), it, 2);
        Assert.Equal(1, Counters(game, it, "defense"));
        Hit(game, Mine(game), it, 1);
        Assert.Equal(("4/4 Green Creature Land Elemental", true, true, "BGRUW"), (Looks(game, it), Has(game, it, "Vigilance"), Has(game, it, "Haste"), TapsFor(game, it)));
    }

    [Theory]
    [InlineData("King", 1, "Tapped Island")]
    [InlineData("Bears", 2, "Tapped Island,Tapped Swamp")]
    [InlineData("small", 0, "")]
    public void The_Earth_King_finds_a_land_for_each_great_attacker(string who, int most, string fetched)
    {
        var (game, offered) = Seek(new Do("Island|Swamp", yes: false));
        Stock(game, "Island;Swamp;Taiga");
        var it = Play(game, "The Earth King", "{3}{G}");
        var bear = Tokens(game).Single().Id;
        Assert.Equal(("4/4 Green Creature Bear", "2/2"), (Looks(game, bear), PT(game, it)));
        game.Emit(new SummoningSicknessCleared(P0));
        var (big, small) = (Mine(game, 5, 5), Mine(game, 3, 9));
        Fight(game, who == "King" ? [it, bear, small] : who == "Bears" ? [bear, big] : [it, small]);
        Assert.Equal((most == 0 ? "" : $"0: Forest,Island,Swamp ≤{most}", fetched, most == 0 ? "0:0" : "1:0"), (Told(offered), Fetched(game), Shuffles(game)));
    }

    [Theory]
    [InlineData("Guardian Sunmare", "{3}{W}{W}", 4, "Bonesplitter;Mind Control;Taiga;Shock;Rat 1/1 {B}", "Bonesplitter,Rat ≤1", "Untapped Rat")]
    [InlineData("Gloryheath Lynx", "{1}{W}", 2, "Plains;Snowfield Sinkhole;Island", "Plains ≤1", "Shown Plains")]
    public void Guardian_Sunmare_and_Gloryheath_Lynx_search_when_ridden(string name, string cost, int saddle, string stock, string offers, string fetched)
    {
        var (game, offered) = Seek(new Do("Rider|Rat|Plains", yes: false));
        Stock(game, stock);
        var it = Play(game, name, cost);
        Fight(game, [it]);
        Assert.Empty(offered);
        game.Emit(new Untapped(it));
        Begin(game, Step.Main2);
        Mine(game, saddle - 1, 1, "Weak");
        Assert.False(Offered(game, it, "", "saddle"));
        var rider = Mine(game, saddle, 1, "Rider");
        OnlyAsASorcery(game, it, "", "saddle");
        Pay(game, it, "", "saddle");
        Assert.True(Tapped(game, rider));
        Fight(game, [it]);
        Assert.Equal(("0: " + offers, fetched, "1:0"), (Told(offered), Fetched(game), Shuffles(game)));
        Next(game, P1);
        Next(game, P0);
        game.Emit(new Untapped(it));
        Fight(game, [it]);
        Assert.Single(offered);
    }

    [Theory]
    [InlineData("{R}", Zone.Battlefield)]
    [InlineData("{2}{R}", Zone.Graveyard)]
    public void Guardian_Sunmare_is_warded(string mana, Zone zone)
    {
        var game = Start(null, new Do("Guardian Sunmare"));
        var it = Put(game, "Guardian Sunmare");
        Count(game, it, "-1/-1", 3);
        var shock = Put(game, "Shock", P1, Zone.Hand);
        Pool(game, mana, P1);
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == shock), P1);
        Settle(game);
        Assert.Equal(zone, In(game, it));
    }

    [Fact]
    public void Gravebreaker_Lamia_eases_spells_from_your_graveyard()
    {
        var game = Start();
        var (spell, hand) = (Put(game, "Think Twice", zone: Zone.Graveyard), Put(game, "Think Twice", zone: Zone.Hand));
        bool Can(ObjectId card, string mana)
        {
            Pool(game, mana);
            game.Emit(new PriorityGiven(P0));
            return game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card);
        }
        Assert.False(Can(spell, "{1}{U}"));
        Enter(game, "Gravebreaker Lamia");
        Assert.Equal((true, false, false, true), (Can(spell, "{1}{U}"), Can(spell, "{U}"), Can(hand, "{U}"), Can(hand, "{1}{U}")));
    }

    [Fact]
    public void Endless_Horizons_gives_its_plains_back_one_each_upkeep()
    {
        var (game, offered) = Seek();
        Stock(game, "Plains;Plains;Plains;Snowfield Sinkhole;Island");
        var it = Play(game, "Endless Horizons", "{3}{W}");
        Assert.Equal(("0: Plains,Snowfield Sinkhole ≤4", "Exile Plains,Exile Plains,Exile Plains,Exile Snowfield Sinkhole", "1:0"), (Told(offered), Fetched(game), Shuffles(game)));
        Next(game, P1, Step.Upkeep);
        Assert.Equal("0:0", Hands(game));
        Next(game, P0, Step.Upkeep);
        Assert.Equal((1, 3), (Hand(game), game.State.Objects.Values.Count(x => x.Zone == Zone.Exile)));
        Next(game, P0, Step.Upkeep);
        Assert.Equal(2, Hand(game));
        game.Emit(new ControlChanged(it, P1));
        Next(game, P1, Step.Upkeep);
        Assert.Equal("2:0", Hands(game));
        game.Emit(new ControlChanged(it, P0));
        Leaves(game, it, Zone.Hand);
        game.MoveToZone(it, Zone.Battlefield);
        Next(game, P0, Step.Upkeep);
        Assert.Equal(2, game.State.Objects.Values.Count(x => x.Zone == Zone.Exile));
    }

    [Fact]
    public void Endless_Horizons_neednt_give_a_plains()
    {
        var game = Start(new Do(yes: false));
        Stock(game, "Plains");
        Enter(game, "Endless Horizons");
        Next(game, P0, Step.Upkeep);
        Assert.Equal((0, 1), (Hand(game), game.State.Objects.Values.Count(x => x.Zone == Zone.Exile)));
    }

    [Fact]
    public void Skyship_Weatherlight_loads_and_unloads_at_random()
    {
        var (game, offered) = Seek();
        Stock(game, "Bonesplitter;Rat 1/1 {B};Ornithopter;Shock");
        Put(game, Any("Elk 1/1 {G}"), P0, Zone.Exile);
        var it = Play(game, "Skyship Weatherlight", "{4}");
        Assert.Equal(("0: Bonesplitter,Ornithopter,Rat ≤3", "Exile Bonesplitter,Exile Ornithopter,Exile Rat", "1:0"), (Told(offered), Fetched(game), Shuffles(game)));
        for (var i = 1; i <= 3; i++)
        {
            Pay(game, it, "{4}{T}");
            Assert.Equal((i, 3 - i), (Hand(game), Fetched(game).Split(',').Count(x => x.StartsWith("Exile"))));
            game.Emit(new Untapped(it));
        }
        Pool(game, "{4}");
        if (Abilities(game, it).FirstOrDefault() is { } again)
            game.Take(again, P0);
        Settle(game);
        Assert.Equal(3, Hand(game));
    }

    [Fact]
    public void Dwarven_Recruiter_stacks_the_dwarves_on_top()
    {
        var (game, offered) = Seek();
        Stock(game, "Dwarven Recruiter;Dwarf 1/1 {R};Changeling Outcast;Rat 1/1 {B}");
        Play(game, "Dwarven Recruiter", "{2}{R}");
        Assert.Equal(("0: Changeling Outcast,Dwarf,Dwarven Recruiter ≤3", "1:0", 44), (Told(offered), Shuffles(game), Library(game)));
        Assert.Equal(["Changeling Outcast", "Dwarf", "Dwarven Recruiter"], game.P0().Library.Take(3).Select(x => game.State.Object(x).Card.Name).Order());
        Assert.Equal(3, game.Log.OfType<Revealed>().Last().Objects.Count);
    }

    // ---- Mana ----

    static string Pooled(Game game, PlayerId? of = null)
    {
        var pool = game.State.Player(of ?? P0).Pool;
        return string.Concat(Colors.All.Select(x => new string(ManaCost.Symbol(x)[0], pool.Of(x)))) + new string('C', pool.Total - Colors.All.Sum(x => pool.Of(x)));
    }

    static int Combats(Game game) => game.State.ThisTurnEventList.Count(x => x is StepBegan { Step: Step.BeginCombat });

    [Fact]
    public void Colossal_Plow_reaps_mana_that_lasts_the_turn()
    {
        var game = Start();
        var it = Play(game, "Colossal Plow", "{2}");
        Mine(game, 5, 5);
        Assert.False(Offered(game, it, "", "crew"));
        Mine(game, 1, 1);
        Pay(game, it, "", "crew");
        Pool(game, "");
        Combat(game, Step.BeginCombat, [it]);
        Combat(game, Step.DeclareAttackers, [it]);
        Assert.Equal(("WWW", 23, "6/3"), (Pooled(game), Life(game), PT(game, it)));
        game.Emit(new ManaAdded(P0, Color.Green, 2));
        Combat(game, Step.DeclareBlockers, [it]);
        Combat(game, Step.CombatDamage, [it]);
        Combat(game, Step.Main2, []);
        Assert.Equal(("WWW", 14), (Pooled(game), Life(game, P1)));
        Combat(game, Step.End, []);
        Assert.Equal("WWW", Pooled(game));
        game.PlayTurn(P1);
        Assert.Equal("", Pooled(game));
    }

    [Theory]
    [InlineData("Davvol, Evincar of Rath", "{2}{B}{G}", 19, "B")]
    [InlineData("Carnival of Souls", "{1}{B}", 18, "BB")]
    public void Davvol_and_Carnival_of_Souls_pay_life_for_black_mana(string name, string cost, int life, string mana)
    {
        var game = Start();
        Play(game, name, cost);
        Pool(game, "");
        Assert.Equal((20, ""), (Life(game), Pooled(game)));
        Mine(game);
        Add(game, "Artifact {1}");
        Foe(game);
        Settle(game);
        Assert.Equal((life, 20, mana), (Life(game), Life(game, P1), Pooled(game)));
    }

    [Fact]
    public void Su_Chi_Cave_Guard_leaves_eight_mana_for_the_turn()
    {
        var game = Start();
        var it = Play(game, "Su-Chi Cave Guard", "{8}");
        Assert.Equal(("8/8", true), (PT(game, it), Has(game, it, "Vigilance")));
        Dies(game, it);
        Assert.Equal("CCCCCCCC", Pooled(game));
        game.Emit(new ManaAdded(P0, Color.Green, 2));
        Combat(game, Step.BeginCombat, []);
        Combat(game, Step.End, []);
        Assert.Equal("CCCCCCCC", Pooled(game));
        game.PlayTurn(P1);
        Assert.Equal("", Pooled(game));
    }

    [Theory]
    [InlineData("{1}{B}{B}{3}", Zone.Battlefield)]
    [InlineData("{1}{B}{B}{4}", Zone.Graveyard)]
    public void Su_Chi_Cave_Guard_is_warded(string mana, Zone zone)
    {
        var game = Start(null, new Do("Su-Chi Cave Guard"));
        var it = Put(game, "Su-Chi Cave Guard");
        var murder = Put(game, "Murder", P1, Zone.Hand);
        Pool(game, mana, P1);
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == murder), P1);
        Settle(game);
        Assert.Equal((zone, Zone.Graveyard), (In(game, it), In(game, murder)));
    }

    [Fact]
    public void Crime_Novelist_profits_from_sacrificed_artifacts()
    {
        var game = Start(new Do("Artifact|Mine"));
        var it = Play(game, "Crime Novelist", "{2}{R}");
        Dies(game, Add(game, "Artifact {1}"));
        Mine(game);
        Pay(game, Put(game, "Viscera Seer"));
        Assert.Equal((0, ""), (Counters(game, it), Pooled(game)));
        Add(game, "Artifact {1}");
        Pay(game, Put(game, "Maximus, Knight Apparent"), "{1}");
        Assert.Equal((1, "2/4", "R"), (Counters(game, it), PT(game, it), Pooled(game)));
    }

    [Fact]
    public void The_Vision_and_Scarlet_Witch_draw_power_from_your_spells()
    {
        var game = Start();
        var it = Play(game, "The Vision and Scarlet Witch", "{2}{R}{R}");
        Assert.Equal((0, "", true), (Counters(game, it), Pooled(game), Has(game, it, "Flying")));
        Spend(game, Put(game, Any("Artifact {1}"), P0, Zone.Hand), "{1}", settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal((1, "4/4", "R", 1), (Counters(game, it), PT(game, it), Pooled(game), game.State.Stack.Count));
        Settle(game);
        Cast(game, "Opt", P1);
        Assert.Equal(1, Counters(game, it));
    }

    [Fact]
    public void Tanuki_Transplanter_makes_mana_of_its_power_or_its_bearers()
    {
        var game = Start(new Do("Mine", says: "unattach"));
        var it = Play(game, "Tanuki Transplanter", "{3}{G}");
        Pool(game, "");
        Combat(game, Step.BeginCombat, [it]);
        Combat(game, Step.DeclareAttackers, [it]);
        Assert.Equal(("GG", "2/4"), (Pooled(game), PT(game, it)));
        Combat(game, Step.DeclareBlockers, [it]);
        Combat(game, Step.CombatDamage, [it]);
        Combat(game, Step.EndCombat, []);
        game.Emit(new CombatEnded());
        Combat(game, Step.Main2, []);
        Assert.Equal(("GG", 18), (Pooled(game), Life(game, P1)));
        Next(game, P1);
        Next(game, P0);
        var mine = Mine(game, 5, 5);
        OnlyAsASorcery(game, it, "{3}");
        Pay(game, it, "{3}");
        Assert.Equal((mine, false, "5/5"), (game.State.Object(it).AttachedTo, Now(game, it).Types.Contains("Creature"), PT(game, mine)));
        Pool(game, "");
        Combat(game, Step.BeginCombat, [mine]);
        Combat(game, Step.DeclareAttackers, [mine]);
        Assert.Equal("GGGGG", Pooled(game));
        Combat(game, Step.EndCombat, []);
        game.Emit(new CombatEnded());
        Combat(game, Step.Main2, []);
        Pay(game, it, "{3}");
        Assert.Equal((null, "2/4"), (game.State.Object(it).AttachedTo, PT(game, it)));
    }

    [Fact]
    public void Branch_of_Vitu_Ghazi_hides_as_a_creature_and_bursts_with_mana()
    {
        var game = Start(new Do(says: "Blue"));
        var it = Spend(game, "Branch of Vitu-Ghazi", "{3}", FaceDown);
        Assert.Equal(("2/2 Colorless Creature", true), (Looks(game, it), Has(game, it, "Ward")));
        TurnUp(game, it, "{3}");
        Assert.Equal(("UU", "Colorless Land", "C"), (Pooled(game), Looks(game, it), TapsFor(game, it)));
    }

    [Fact]
    public void Branch_of_Vitu_Ghazis_mana_lasts_the_turn()
    {
        var game = Start(new Do(says: "Blue"));
        var it = Put(game, "Branch of Vitu-Ghazi", zone: Zone.Hand);
        game.Emit(new ZoneMoved(it, Zone.Hand, Zone.Battlefield, P0));
        game.Emit(new TurnedFace(it, true));
        TurnUp(game, it, "{3}");
        game.Emit(new ManaAdded(P0, Color.Green, 2));
        Combat(game, Step.BeginCombat, []);
        Combat(game, Step.End, []);
        Assert.Equal("UU", Pooled(game));
        game.PlayTurn(P1);
        Assert.Equal("", Pooled(game));
    }

    [Fact]
    public void Savage_Ventmaws_mana_lasts_and_other_mana_is_spent_first()
    {
        var game = Start();
        var it = Play(game, "Savage Ventmaw", "{4}{R}{G}");
        var dragon = Put(game, "Shivan Dragon");
        game.Emit(new SummoningSicknessCleared(P0));
        Pool(game, "");
        Combat(game, Step.BeginCombat, [it]);
        Combat(game, Step.DeclareAttackers, [it]);
        Assert.Equal("RRRGGG", Pooled(game));
        game.Emit(new ManaAdded(P0, Color.Red, 2));
        game.Emit(new ManaAdded(P0, Color.Blue, 1));
        Breathe();
        Assert.Equal(("6/5", "URRRRGGG"), (PT(game, dragon), Pooled(game)));
        Combat(game, Step.DeclareBlockers, [it]);
        Assert.Equal("RRRGGG", Pooled(game));
        Breathe();
        Combat(game, Step.End, []);
        Assert.Equal("RRGGG", Pooled(game));
        game.PlayTurn(P1);
        Assert.Equal("", Pooled(game));

        void Breathe()
        {
            game.Emit(new PriorityGiven(P0));
            game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == dragon), P0);
            Settle(game);
        }
    }

    [Fact]
    public void Frost_Breath_holds_a_creature_through_an_extra_turn()
    {
        var game = Start(new Do("Wall of Stone"));
        var foe = Put(game, "Wall of Stone", P1);
        Spend(game, "Frost Breath", "{2}{U}");
        Assert.True(Tapped(game, foe));
        game.PlayTurn(P0);
        game.PlayTurn(P0);
        game.PlayTurn(P1);
        Assert.True(Tapped(game, foe));
        game.PlayTurn(P1);
        Assert.False(Tapped(game, foe));
    }

    [Fact]
    public void Zoetic_Cavern_hides_as_a_creature_too()
    {
        var game = Start();
        var it = Spend(game, "Zoetic Cavern", "{3}", FaceDown);
        Assert.Equal("2/2 Colorless Creature", Looks(game, it));
        TurnUp(game, it, "{2}");
        Assert.Equal(("Colorless Land", "C"), (Looks(game, it), TapsFor(game, it)));
    }

    [Fact]
    public void Branch_of_Vitu_Ghazi_is_played_as_a_land()
    {
        var game = Start();
        var it = PlayLand(game, "Branch of Vitu-Ghazi");
        Assert.Equal(("", "C"), (Pooled(game), TapsFor(game, it)));
    }

    [Theory]
    [InlineData("Snow-Covered Island", 0, "UU", true)]
    [InlineData("Snow-Covered Island", 1, "UU", true)]
    [InlineData("Island", 0, "U", false)]
    public void Winters_Night_doubles_snow_mana_and_freezes_the_land(string land, int whose, string mana, bool held)
    {
        var game = Start();
        Play(game, "Winter's Night", "{R}{G}{W}");
        var who = whose == 0 ? P0 : P1;
        var it = Put(game, land, who);
        var idle = Put(game, land, who);
        game.TapsForManaByHand = [who];
        Pool(game, "", who);
        game.Emit(new PriorityGiven(who));
        game.Take(game.LegalActions(who).OfType<TapForMana>().First(x => x.Source == it), who);
        game.TapsForManaByHand = [];
        Settle(game);
        Assert.Equal((mana, ""), (Pooled(game, who), Pooled(game, whose == 0 ? P1 : P0)));
        game.Emit(new Tapped(idle));
        game.PlayTurn(whose == 0 ? P1 : P0);
        Assert.True(Tapped(game, it));
        game.PlayTurn(who);
        Assert.Equal((held, false), (Tapped(game, it), Tapped(game, idle)));
        game.PlayTurn(whose == 0 ? P1 : P0);
        game.PlayTurn(who);
        Assert.False(Tapped(game, it));
    }

    [Fact]
    public void Winters_Night_takes_the_worlds_place()
    {
        var game = Start();
        var old = Play(game, "Winter's Night", "{R}{G}{W}");
        var it = Play(game, "Winter's Night", "{R}{G}{W}");
        Assert.Equal("Graveyard,Battlefield", Zones(game, old, it));
    }

    // ---- More combats ----

    [Theory]
    [InlineData(true, 8, 2)]
    [InlineData(false, 18, 1)]
    public void Hexplate_Wallbreaker_fights_twice(bool rebel, int life, int combats)
    {
        var agent = new Do("Mine");
        var game = Start(agent);
        var it = Play(game, "Hexplate Wallbreaker", "{3}{R}{R}");
        var token = Tokens(game).Single().Id;
        Assert.Equal(("4/4 Red Creature Rebel", token), (Looks(game, token), game.State.Object(it).AttachedTo));
        var mine = Mine(game);
        agent.Attacking = rebel ? [token, mine] : [mine];
        game.PlayTurn(P0);
        Assert.Equal((life, combats), (Life(game, P1), Combats(game)));
        Begin(game, Step.Main1);
        Pay(game, it, "{3}{R}");
        Assert.Equal(("4/4", "2/2"), (PT(game, mine), PT(game, token)));
    }

    [Theory]
    [InlineData("legend", 2)]
    [InlineData("two in turn", 2)]
    [InlineData("bear", 1)]
    public void Eomer_avenges_a_fallen_legend_once_a_turn(string who, int combats)
    {
        var (agent, other) = (new Do(), new Do());
        var game = Start(agent, other);
        var it = Play(game, "Éomer, Marshal of Rohan", "{2}{R}{R}");
        Assert.True(Has(game, it, "Haste"));
        ObjectId Falls(string name) => Put(game, Creature(name, 1, 1) with { Supertypes = who == "bear" ? [] : ["Legendary"] }, P0);
        var (first, second) = (Falls("First"), who == "two in turn" ? Falls("Second") : Mine(game, 1, 1));
        var foe = Foe(game, 5, 5);
        agent.Attacking = [it, first, second];
        other.Blocking = [(foe, first), (foe, second)];
        game.PlayTurn(P0);
        Assert.Equal((combats == 2 ? 11 : 15, combats, Zone.Graveyard), (Life(game, P1), Combats(game), In(game, first)));
    }

    [Theory]
    [InlineData(true, 9, 2)]
    [InlineData(false, 12, 1)]
    public void Akki_Battle_Squad_sends_the_modified_again_once_a_turn(bool modified, int life, int combats)
    {
        var game = Start();
        var it = Play(game, "Akki Battle Squad", "{5}{R}");
        Assert.Equal("6/6", PT(game, it));
        var mine = Mine(game, 1, 1);
        Mine(game, 1, 1, "Plain");
        if (modified)
            Count(game, mine, "+1/+1", 1);
        game.PlayTurn(P0);
        Assert.Equal((life, combats), (Life(game, P1), Combats(game)));
    }

    [Fact]
    public void Bloodthirster_hits_a_player_but_once_a_turn()
    {
        var agent = new Do();
        var game = Start(agent);
        var it = Play(game, "Bloodthirster", "{5}{R}");
        Assert.True(Has(game, it, "Flying") && Has(game, it, "Trample"));
        game.PlayTurn(P0);
        Assert.Equal((14, 2, false), (Life(game, P1), Combats(game), Tapped(game, it)));
        game.PlayTurn(P0);
        Assert.Equal((8, 2), (Life(game, P1), Combats(game)));
        agent.Attacking = [];
        game.PlayTurn(P0);
        Assert.Equal(1, Combats(game));
    }

    [Theory]
    [InlineData(1, 18, 1)]
    [InlineData(2, 14, 2)]
    [InlineData(3, 8, 3)]
    public void Breath_of_Fury_burns_a_creature_for_each_new_combat(int creatures, int life, int combats)
    {
        var game = Start(new Do("Mine|Second|Third"));
        ObjectId[] mine = [.. new[] { "Mine", "Second", "Third" }.Take(creatures).Select(x => Mine(game, name: x))];
        Foe(game);
        var it = Play(game, "Breath of Fury", "{2}{R}{R}");
        game.PlayTurn(P0);
        Assert.Equal((life, combats, Zone.Graveyard), (Life(game, P1), Combats(game), In(game, it)));
        Assert.All(mine, x => Assert.Equal(Zone.Graveyard, In(game, x)));
    }

    // ---- Becoming a creature ----

    [Fact]
    public void Living_Brain_wakes_an_artifact_for_your_combat()
    {
        var game = Start(new Do("Bonesplitter|Theirs|Artifact"));
        Put(game, Thing("Theirs", "{1}", "Artifact"), P1);
        Put(game, "Bonesplitter");
        var rock = Add(game, "Artifact {1}");
        var it = Play(game, "Living Brain, Mechanical Marvel", "{4}");
        game.Emit(new Tapped(rock));
        Next(game, P1);
        Combat(game, Step.BeginCombat, []);
        Assert.True(Tapped(game, rock));
        Next(game, P0);
        Fight(game, [it, rock]);
        Assert.Equal(("3/3 Colorless Artifact Creature", 14), (Looks(game, rock), Life(game, P1)));
        Next(game, P1);
        Assert.Equal("Colorless Artifact", Looks(game, rock));
    }

    [Theory]
    [InlineData("Mine", "5/5 Green Artifact Creature Bear")]
    [InlineData("Foe", "5/5 Green Artifact Creature Bear")]
    [InlineData("Artifact", "5/5 Colorless Artifact Creature")]
    public void Iron_Man_arms_a_creature_or_artifact_for_good(string target, string looks)
    {
        var game = Start(new Do("Island|" + target));
        ObjectId[] ids = [Mine(game), Foe(game), Add(game, "Artifact {1}"), Add(game, "Island")];
        var it = Play(game, "Iron Man, Futurist Paragon", "{4}{U}{U}");
        Combat(game, Step.BeginCombat, []);
        var chosen = ids.Single(x => game.State.Object(x).Card.Name == target);
        Assert.Equal((looks, true), (Looks(game, chosen), Has(game, chosen, "Flying")));
        Next(game, P1);
        Assert.Equal((looks, true, true, "5/5"), (Looks(game, chosen), Has(game, chosen, "Flying"), Has(game, it, "Flying"), PT(game, it)));
    }

    [Theory]
    [InlineData("Glacial Ray", 0, true)]
    [InlineData("Spirit 1/1 {W}", 0, true)]
    [InlineData("Shock", 0, false)]
    [InlineData("Spirit 1/1 {W}", 1, false)]
    public void Soilshaper_wakes_a_land_for_spirits_and_arcana(string spell, int by, bool wakes)
    {
        var game = Start(new Do("Island|P1"), new Do("P0"));
        var land = Add(game, "Island");
        var it = Play(game, "Soilshaper", "{1}{G}");
        if (by == 1)
            Next(game, P1);
        Cast(game, Any(spell), by == 0 ? P0 : P1);
        Assert.Equal((wakes ? "3/3 Colorless Creature Land Island" : "Colorless Land Island", "1/1"), (Looks(game, land), PT(game, it)));
        Next(game, P1);
        Assert.Equal("Colorless Land Island", Looks(game, land));
    }

    [Fact]
    public void Mizzium_Tank_rolls_and_grows_with_noncreature_spells()
    {
        var game = Start(new Do("P1"), new Do("P1"));
        var it = Play(game, "Mizzium Tank", "{1}{R}{R}");
        Cast(game, Bear);
        Cast(game, "Shock", P1);
        Assert.Equal("Red Artifact Vehicle", Looks(game, it));
        Cast(game, "Shock");
        Assert.Equal(("4/3 Red Artifact Creature Vehicle", true), (Looks(game, it), Has(game, it, "Trample")));
        Cast(game, "Shock");
        Assert.Equal("5/4", PT(game, it));
        Next(game, P0);
        Assert.Equal("Red Artifact Vehicle", Looks(game, it));
        Pay(game, it, "", "crew");
        Assert.Equal("3/2 Red Artifact Creature Vehicle", Looks(game, it));
    }

    [Theory]
    [InlineData("Taiga", 0, "Colorless Land Forest Mountain", "4/5 Green Creature Land Forest Mountain Treefolk")]
    [InlineData("Forest", 1, "Colorless Land Forest", "4/5 Green Creature Land Forest Treefolk")]
    public void Awakener_Druid_wakes_a_forest_while_it_stays(string land, int whose, string before, string after)
    {
        var game = Start(new Do("Island|" + land));
        Add(game, "Island");
        var forest = Add(game, land, whose == 0 ? P0 : P1);
        var it = Play(game, "Awakener Druid", "{2}{G}");
        Next(game, P1);
        Assert.Equal((after, "1/1"), (Looks(game, forest), PT(game, it)));
        Leaves(game, it, Zone.Hand);
        Assert.Equal(before, Looks(game, forest));
    }

    [Fact]
    public void Awakener_Druid_gone_too_soon_wakes_nothing()
    {
        var game = Start();
        var forest = Add(game, "Forest");
        var it = Put(game, "Awakener Druid");
        game.CheckStateAndTriggers();
        Assert.Single(game.State.Stack);
        Dies(game, it);
        Assert.Equal("Colorless Land Forest", Looks(game, forest));
    }

    [Theory]
    [InlineData("{1}{U}", Zone.Battlefield)]
    [InlineData("{1}{R}", Zone.Graveyard)]
    public void Veiled_Apparition_shows_itself_when_they_cast_a_spell(string mana, Zone zone)
    {
        var game = Start();
        var it = Play(game, "Veiled Apparition", "{1}{U}");
        Cast(game, "Opt");
        Assert.Equal("Blue Enchantment", Looks(game, it));
        Cast(game, "Opt", P1, settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal(("3/3 Blue Creature Illusion", true, 1), (Looks(game, it), Has(game, it, "Flying"), game.State.Stack.Count));
        Settle(game);
        Cast(game, "Opt", P1);
        Next(game, P1, Step.Upkeep);
        Assert.Equal("3/3 Blue Creature Illusion", Looks(game, it));
        game.Emit(new TurnBegan(game.State.Turn + 1, P0));
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Pool(game, mana);
        Settle(game);
        Assert.Equal((zone, zone == Zone.Battlefield ? 0 : 2), (In(game, it), game.P0().Pool.Total));
    }

    [Fact]
    public void Depthshaker_Titan_wakes_your_artifacts_until_the_end_step()
    {
        var game = Start(new Do("Theirs|Artifact|Bonesplitter|Copter"));
        ObjectId[] ids = [Add(game, "Artifact {1}"), Put(game, "Bonesplitter"), Put(game, Thing("Theirs", "{1}", "Artifact"), P1), Put(game, "Ornithopter"), Mine(game)];
        var it = Play(game, "Depthshaker Titan", "{5}{R}{R}");
        Assert.Equal(("3/3 Colorless Artifact Creature", "3/3 Colorless Artifact Creature Equipment", "Colorless Artifact", "0/2"), (Looks(game, ids[0]), Looks(game, ids[1]), Looks(game, ids[2]), PT(game, ids[3])));
        Assert.All(new[] { it, ids[0], ids[1], ids[3] }, x => Assert.True(Has(game, x, "Melee") && Has(game, x, "Trample") && Has(game, x, "Haste")));
        Assert.False(Has(game, ids[4], "Haste"));
        Fight(game, [it, ids[0], ids[3]]);
        Assert.Equal(20 - 6 - 4 - 1, Life(game, P1));
        Combat(game, Step.End, []);
        Assert.Equal("Artifact,Bonesplitter", Gone(game, [.. ids, it]));
    }

    [Fact]
    public void Depthshaker_Titan_may_wake_none()
    {
        var game = Start(new Do(few: true));
        var rock = Add(game, "Artifact {1}");
        Play(game, "Depthshaker Titan", "{5}{R}{R}");
        Combat(game, Step.End, []);
        Assert.Equal("Colorless Artifact", Looks(game, rock));
    }

    [Fact]
    public void Ageless_Sentinels_take_wing_after_a_block()
    {
        var game = Start();
        var it = Play(game, "Ageless Sentinels", "{3}{W}");
        Assert.Equal(("4/4 White Creature Wall", true), (Looks(game, it), Has(game, it, "Flying")));
        Fight(game, [it]);
        Assert.Equal(20, Life(game, P1));
        Next(game, P1);
        var foe = Foe(game, 1, 1);
        Fight(game, [foe], (it, foe));
        Next(game, P0);
        Assert.Equal(("4/4 White Creature Bird Giant", false, true), (Looks(game, it), Has(game, it, "Defender"), Has(game, it, "Flying")));
        Fight(game, [it]);
        Assert.Equal(16, Life(game, P1));
    }

    [Fact]
    public void Cloudform_lifts_the_card_it_manifests()
    {
        var game = Start(null, new Do("Test Bear"));
        var top = Top(game, Bear);
        var it = Play(game, "Cloudform", "{1}{U}{U}");
        Assert.Equal((Zone.Battlefield, true, "2/2 Colorless Creature", top, "Blue Enchantment Aura"), (In(game, top), game.State.Object(top).FaceDown, Looks(game, top), game.State.Object(it).AttachedTo, Looks(game, it)));
        Assert.True(Has(game, top, "Flying") && Has(game, top, "Hexproof"));
        TurnUp(game, top, "{1}{G}");
        Assert.Equal(("2/2 Green Creature Bear", true, top), (Looks(game, top), Has(game, top, "Flying"), game.State.Object(it).AttachedTo));
        Dies(game, top);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Cloudform_without_a_library_is_lost()
    {
        var game = Start();
        game.Emit(new LibraryShuffled(P0, []));
        Assert.Equal(Zone.Graveyard, In(game, Play(game, "Cloudform", "{1}{U}{U}")));
    }

    // ---- Equipment that attaches itself ----

    [Theory]
    [InlineData("Hidden Blade", "{2}", "Assassin", "3/2", "FirstStrike", "Deathtouch", true)]
    [InlineData("Hidden Blade", "{2}", "Bear", "3/2", "FirstStrike", "Deathtouch", false)]
    [InlineData("Barbed Bloodletter", "{1}{B}", "Bear", "3/4", "", "Wither", true)]
    [InlineData("Galadhrim Bow", "{2}{G}", "Bear", "3/4", "Reach", "", false)]
    public void Hidden_Blade_Barbed_Bloodletter_and_Galadhrim_Bow_jump_into_the_hand(string name, string cost, string type, string pt, string keyword, string fleeting, bool gained)
    {
        var game = Start(new Do("Foe|Mine"));
        var (mine, second) = (Mine(game, type: type), Mine(game, name: "Second"));
        Foe(game);
        var held = Put(game, name, zone: Zone.Hand);
        Next(game, P1);
        game.Emit(new Tapped(mine));
        foreach (var less in TooLittle(cost))
            Assert.False(Castable(game, held, less));
        var it = Spend(game, held, cost);
        Assert.Equal((mine, pt, name != "Galadhrim Bow"), (game.State.Object(it).AttachedTo, PT(game, mine), Tapped(game, mine)));
        Assert.True(keyword == "" || Has(game, mine, keyword));
        Assert.True(fleeting == "" || Has(game, mine, fleeting) == gained);
        Next(game, P0);
        Assert.True((keyword == "" || Has(game, mine, keyword)) && !Has(game, mine, "Deathtouch") && !Has(game, mine, "Wither"));
        Dies(game, mine);
        Cast(game, Bear);
        Mine(game, name: "Mine");
        Pay(game, it, "{2}");
        Assert.NotEqual(second, game.State.Object(it).AttachedTo);
        Assert.Equal(1, game.State.Battlefield.Count(x => PT(game, x.Id) == pt && x.Controller == P0 && x.Card.Name == "Mine"));
    }

    [Fact]
    public void Barbed_Bloodletter_withers()
    {
        var game = Start(new Do("Mine"));
        var (mine, foe) = (Mine(game), Foe(game, 0, 5));
        Cast(game, "Barbed Bloodletter");
        Fight(game, [mine], (foe, mine));
        Assert.Equal((3, 0), (Counters(game, foe, "-1/-1"), Damage(game, foe)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Novel_Nunchaku_picks_a_fight(bool fights)
    {
        var game = Start(new Do(fights ? "Other|Mine|Foe" : "Mine", few: true));
        var mine = Mine(game, name: "Mine");
        var foe = Foe(game, 1, 6);
        var it = Play(game, "Novel Nunchaku", "{2}{G}");
        Assert.Equal((mine, "3/3", true), (game.State.Object(it).AttachedTo, PT(game, mine), Has(game, mine, "Trample")));
        Assert.Equal(fights ? (3, 1) : (0, 0), (Damage(game, foe), Damage(game, mine)));
        if (!fights)
            return;
        Mine(game, name: "Other");
        Pay(game, it, "{3}");
        Assert.Equal(("2/2", 3), (PT(game, mine), Damage(game, foe)));
    }

    [Fact]
    public void Novel_Nunchaku_fights_with_what_it_is_on_alone()
    {
        var game = Start(new Do("Mine|Foe"));
        var (mine, foe) = (Mine(game), Foe(game, 1, 6));
        var it = Put(game, "Novel Nunchaku");
        game.CheckStateAndTriggers();
        Dies(game, mine);
        Assert.Equal((0, null), (Damage(game, foe), game.State.Object(it).AttachedTo));
    }

    [Theory]
    [InlineData("Mine|Foe", "Foe", true)]
    [InlineData("Mine|Second", "Second", true)]
    [InlineData("Foe", "Foe", false)]
    public void Phantom_Blade_arms_one_and_destroys_another(string wants, string gone, bool armed)
    {
        var game = Start(new Do(wants, few: true));
        ObjectId[] ids = armed ? [Mine(game), Mine(game, name: "Second"), Foe(game)] : [Foe(game)];
        var it = Play(game, "Phantom Blade", "{4}{B}");
        Assert.Equal((gone, armed ? ids[0] : (ObjectId?)null), (Gone(game, ids), game.State.Object(it).AttachedTo));
        if (armed)
            Assert.Equal(("3/3", true), (PT(game, ids[0]), Has(game, ids[0], "Menace")));
    }

    [Fact]
    public void Phantom_Blade_is_equipped_for_two()
    {
        var game = Start(new Do("Mine"));
        var it = Enter(game, "Phantom Blade");
        var mine = Mine(game);
        Pay(game, it, "{2}");
        var foe = Foe(game);
        Foe(game);
        Fight(game, [mine], (foe, mine));
        Assert.Equal((17, "3/3"), (Life(game, P1), PT(game, mine)));
    }
}
