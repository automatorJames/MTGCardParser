namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of the cards of parcel 028: ability words (landfall, heroic, inspired and the like) and planeswalkers.</summary>
public sealed class Parcel028Tests : CardPlay
{
    static readonly CardDefinition Shrine = Thing("Shrine", "{G}", "Enchantment"), Trinket = Thing("Trinket", "{1}", "Artifact"), Junk = Thing("Junk", "{3}", "Sorcery");

    static ObjectId[] Many(Game game, CardDefinition card, int count, PlayerId? of = null, Zone zone = Zone.Battlefield) =>
        [.. Enumerable.Range(0, count).Select(_ => Put(game, card, of ?? P0, zone))];

    static ObjectId Foe(Game game, int power = 2, int toughness = 2, string name = "Theirs", string cost = "{1}{G}") => Put(game, Creature(name, power, toughness, cost: cost), P1);

    static ObjectId Mine(Game game, int power = 2, int toughness = 2, string name = "Mine", string type = "Bear") => Put(game, Creature(name, power, toughness, type), P0);

    /// <summary>Plays a land from the hand, with 20 mana for what triggers.</summary>
    static ObjectId Land(Game game, string name = "Forest", bool mana = true)
    {
        var id = Put(game, name, P0, Zone.Hand);
        game.Emit(new TurnBegan(game.State.Turn, game.State.ActivePlayer));
        game.Emit(new StepBegan(Step.Main1, game.State.ActivePlayer));
        if (mana) Mana(game);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<PlayLand>().First(x => x.Card == id), P0);
        Settle(game);
        return id;
    }

    static ObjectId CastOf(Game game, string name, string mana, bool settle = true)
    {
        var id = Put(game, name, P0, Zone.Hand);
        foreach (var symbol in mana)
            game.Emit(new ManaAdded(P0, Colors.OfSymbol(symbol.ToString()), 1));
        Take(game, id);
        if (settle) Settle(game);
        return id;
    }

    /// <summary>Casts a card from wherever it is, with the mana at hand.</summary>
    static void Take(Game game, ObjectId id)
    {
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == id), P0);
    }

    static ObjectId CastFrom(Game game, string name, Zone zone)
    {
        var id = Put(game, name, P0, zone);
        Mana(game);
        Take(game, id);
        Settle(game);
        return id;
    }

    static void Ready(Game game) => game.Emit(new SummoningSicknessCleared(P0));

    /// <summary>Taps it, and lets its controller's untap step untap it.</summary>
    static void Inspire(Game game, ObjectId id)
    {
        game.Emit(new Tapped(id));
        Turn(game, P0);
    }

    /// <summary>The next turn from its untap step on, as the engine begins it.</summary>
    static void Turn(Game game, PlayerId player, Step to = Step.Untap)
    {
        typeof(Game).GetMethod("Cleanup", Hidden).Invoke(game, null);
        game.Emit(new TurnBegan(game.State.Turn + 1, player));
        Combat(game, Step.Untap, []);
        if (to != Step.Untap)
        {
            Mana(game);
            Begin(game, to, player);
        }
    }

    static bool Tapped(Game game, ObjectId id) => game.State.Object(id).Tapped;

    static string Names(Game game, IEnumerable<ObjectId> ids) => string.Join(",", ids.Select(x => game.State.Object(x).Card.Name));

    static bool Blocked(Game game, ObjectId attacker, ObjectId blocker)
    {
        Combat(game, Step.BeginCombat, [attacker]);
        Combat(game, Step.DeclareAttackers, [attacker]);
        Assert.True(game.State.Object(attacker).Attacking);
        Combat(game, Step.DeclareBlockers, [attacker], (blocker, attacker));
        return game.State.Object(blocker).Blocking == attacker;
    }

    static void Speed(Game game, int speed) => game.Emit(new SpeedChanged(P0, speed, game.State.Turn));

    [Theory]
    [InlineData(4, "Hand,Battlefield")]
    [InlineData(5, "Battlefield,Hand")]
    public void Composer_of_Spring_puts_a_land_or_with_six_enchantments_a_creature(int others, string zones)
    {
        var game = Start(new Do("Test Bear|Forest"));
        Cast(game, "Composer of Spring");
        Many(game, Shrine, others);
        Many(game, Shrine, 3, P1);
        Settle(game);
        var bear = Put(game, Bear, P0, Zone.Hand);
        var land = Put(game, "Forest", P0, Zone.Hand);
        foreach (var early in game.P0().Hand.Where(x => x != bear && x != land).ToList()) game.MoveToZone(early, Zone.Exile);
        Cast(game, Shrine);
        Assert.Equal(zones, Zones(game, bear, land));
        Assert.True(Tapped(game, others == 4 ? land : bear));
    }

    [Theory]
    [InlineData(4, "3/3")]
    [InlineData(5, "6/6")]
    public void Genemorph_Imago_sets_base_power_and_toughness(int lands, string size)
    {
        var game = Start(new Do("Theirs"));
        var imago = Cast(game, "Genemorph Imago");
        var foe = Foe(game, 8, 8);
        Many(game, Named("Forest"), lands);
        Many(game, Named("Plains"), 3, P1);
        Settle(game);
        Assert.Equal("3/3", PT(game, foe));
        Land(game);
        Assert.Equal((size, true), (PT(game, foe), Has(game, imago, "Flying")));
        Count(game, foe, "+1/+1", 1);
        Next(game, P1);
        Assert.Equal("9/9", PT(game, foe));
    }

    [Theory]
    [InlineData(6, 0, "Plant 0/1")]
    [InlineData(5, 3, "Plant 0/1")]
    [InlineData(6, 1, "Zombie 2/2")]
    public void Necrobloom_makes_a_plant_or_with_seven_names_a_zombie(int names, int copies, string made)
    {
        var game = Start();
        string[] lands = ["Plains", "Island", "Swamp", "Mountain", "Taiga", "Tundra"];
        foreach (var land in lands.Take(names)) Put(game, land);
        Many(game, Named("Plains"), copies);
        if (names + copies == 6) Put(game, "Forest", P1);
        Cast(game, "The Necrobloom");
        Land(game, names == 6 && copies == 0 ? "Tundra" : "Forest");
        var token = Assert.Single(Tokens(game));
        Assert.Equal((made, made[0] == 'P' ? Color.Green : Color.Black), ($"{token.Card.Subtypes.Single()} {PT(game, token.Id)}", Now(game, token.Id).Colors.Single()));
    }

    [Theory]
    [InlineData(true, "Hand,Graveyard", 38)]
    [InlineData(false, "Graveyard,Graveyard", 39)]
    public void Necrobloom_gives_lands_in_the_graveyard_dredge(bool yes, string zones, int library)
    {
        var game = Start(new Do(yes: yes));
        Cast(game, "The Necrobloom");
        var land = Put(game, "Taiga", P0, Zone.Graveyard);
        var bear = Put(game, Bear, P0, Zone.Graveyard);
        game.Draw(P0, 1);
        Assert.Equal((zones, library), (Zones(game, land, bear), Library(game)));
        Assert.Equal((1, yes ? 3 : 2), (Hand(game), game.P0().Graveyard.Count));
    }

    [Theory]
    [InlineData("B", 1)]
    [InlineData("Leinore, Autumn Sovereign", 0)]
    public void Leinore_draws_when_the_counter_makes_three_powers(string counted, int drawn)
    {
        var game = Start(new Do(counted));
        var leinore = Cast(game, "Leinore, Autumn Sovereign");
        Mine(game, 1, 1, "A");
        var b = Mine(game, 1, 1, "B");
        Foe(game, 5, 5);
        Combat(game, Step.BeginCombat, []);
        Assert.Equal((1, drawn), (Counters(game, counted == "B" ? b : leinore), Hand(game)));
        Next(game, P1, Step.BeginCombat);
        Assert.Equal(drawn, Hand(game));
    }

    [Fact]
    public void Flamewake_Phoenix_flies_hastily_and_must_attack()
    {
        var game = Start();
        var phoenix = Cast(game, "Flamewake Phoenix");
        var bear = Mine(game);
        Assert.True(Has(game, phoenix, "Flying"));
        Fight(game, []);
        Assert.Equal((18, true, false), (Life(game, P1), Tapped(game, phoenix), Tapped(game, bear)));
    }

    [Theory]
    [InlineData(4, true, true, Zone.Battlefield)]
    [InlineData(3, true, true, Zone.Graveyard)]
    [InlineData(4, false, true, Zone.Graveyard)]
    [InlineData(4, true, false, Zone.Graveyard)]
    public void Flamewake_Phoenix_returns_for_a_red_mana_with_a_strong_creature(int power, bool pays, bool mine, Zone zone)
    {
        var game = Start(new Do(yes: pays));
        var phoenix = Put(game, "Flamewake Phoenix", P0, Zone.Graveyard);
        var land = Put(game, "Mountain");
        Mine(game, power, 4);
        if (!mine) Next(game, P1);
        Combat(game, Step.BeginCombat, []);
        Assert.Equal((zone, zone == Zone.Battlefield), (In(game, phoenix), Tapped(game, land)));
    }

    [Theory]
    [InlineData(false, "19/19")]
    [InlineData(true, "7/7")]
    public void Tragic_Banshee_shrinks_more_after_a_death(bool died, string size)
    {
        var game = Start();
        var foe = Foe(game, 20, 20);
        if (died) Dies(game, Foe(game));
        Cast(game, "Tragic Banshee");
        Assert.Equal(size, PT(game, foe));
        Next(game, P1);
        Assert.Equal("20/20", PT(game, foe));
    }

    [Theory]
    [InlineData(true, true, 39, Zone.Graveyard)]
    [InlineData(true, false, 40, Zone.Hand)]
    [InlineData(false, true, 40, Zone.Hand)]
    public void Shipwreck_Looter_loots_after_an_attack(bool attacked, bool yes, int library, Zone zone)
    {
        var game = Start(new Do("Junk", yes: yes));
        var bear = Mine(game);
        if (attacked) Fight(game, [bear]);
        Begin(game, Step.Main2);
        var junk = Put(game, Junk, P0, Zone.Hand);
        Cast(game, "Shipwreck Looter");
        Assert.Equal((library, zone), (Library(game), In(game, junk)));
    }

    [Theory]
    [InlineData(true, true, true, 39, Zone.Graveyard)]
    [InlineData(true, false, true, 40, Zone.Hand)]
    [InlineData(false, true, true, 40, Zone.Hand)]
    [InlineData(true, true, false, 40, Zone.Hand)]
    public void Marauding_Looter_loots_at_the_end_of_a_turn_of_attack(bool attacked, bool yes, bool mine, int library, Zone zone)
    {
        var game = Start(new Do("Junk", yes: yes));
        Cast(game, "Marauding Looter");
        var bear = Mine(game);
        if (attacked) Fight(game, [bear]);
        var junk = Put(game, Junk, P0, Zone.Hand);
        if (!mine) Next(game, P1);
        Begin(game, Step.End, mine ? P0 : P1);
        Assert.Equal((library, zone), (Library(game), In(game, junk)));
    }

    [Theory]
    [InlineData("Test Bear", null, true, Zone.Hand)]
    [InlineData("Test Bear", "reveal", true, Zone.Graveyard)]
    [InlineData("Junk", null, true, Zone.Graveyard)]
    [InlineData("Junk", null, false, Zone.Library)]
    public void Territory_Culler_takes_a_creature_or_may_bin_the_card(string top, string no, bool yes, Zone zone)
    {
        var game = Start(new Do(no: no, yes: yes));
        var culler = Cast(game, "Territory Culler");
        Assert.Empty(Now(game, culler).Colors);
        Assert.True(Has(game, culler, "Reach"));
        var card = Top(game, top == "Junk" ? Junk : Bear);
        Land(game);
        Assert.Equal(zone, In(game, card));
        if (zone == Zone.Library) Assert.Equal(card, game.P0().Library[0]);
    }

    [Theory]
    [InlineData(6, 0, 7)]
    [InlineData(7, 1, 7)]
    public void Shoreline_Looter_discards_below_threshold(int graves, int hand, int after)
    {
        var game = Start();
        var looter = Cast(game, "Shoreline Looter");
        Ready(game);
        var foe = Foe(game);
        Many(game, Bear, graves, zone: Zone.Graveyard);
        Assert.False(Blocked(game, looter, foe));
        Clash(game);
        Assert.Equal((19, 39, hand, after), (Life(game, P1), Library(game), Hand(game), game.P0().Graveyard.Count));
    }

    [Theory]
    [InlineData(4, true, 2)]
    [InlineData(3, true, 1)]
    [InlineData(4, false, 1)]
    public void Mendicant_Core_copies_an_artifact_spell_at_max_speed(int speed, bool pays, int trinkets)
    {
        var game = Start(new Do(yes: pays));
        var core = Cast(game, "Mendicant Core, Guidelight");
        Assert.Equal(("1/3", 1), (PT(game, core), game.P0().Speed));
        Put(game, Trinket, P1);
        Speed(game, speed);
        Cast(game, Trinket);
        Assert.Equal((trinkets, trinkets - 1, $"{1 + trinkets}/3"), (On(game, "Trinket"), Tokens(game).Count, PT(game, core)));
        Cast(game, Bear);
        Assert.Equal(1, On(game, "Test Bear"));
    }

    [Fact]
    public void Mendicant_Core_starts_engines_that_quicken_once_a_turn()
    {
        var game = Start();
        var core = Cast(game, "Mendicant Core, Guidelight");
        Hit(game, core, P1, 1);
        Hit(game, core, P1, 1);
        Assert.Equal(2, game.P0().Speed);
        Next(game, P1);
        Hit(game, core, P1, 1);
        Assert.Equal(2, game.P0().Speed);
    }

    [Theory]
    [InlineData(true, Zone.Exile)]
    [InlineData(false, Zone.Battlefield)]
    public void King_Macar_turns_a_creature_into_gold(bool yes, Zone zone)
    {
        var game = Start(new Do("Theirs|P1", yes: yes));
        var macar = Cast(game, "King Macar, the Gold-Cursed");
        var foe = Foe(game);
        Inspire(game, macar);
        Assert.Equal((zone, yes ? 1 : 0, 0), (In(game, foe), Tokens(game).Count, Tokens(game, P1).Count));
        if (!yes) return;
        var gold = Assert.Single(Tokens(game));
        Assert.Equal("Gold", gold.Card.Name);
        var bolt = Put(game, "Lightning Bolt", P0, Zone.Hand);
        game.Emit(new StepBegan(Step.Main1, P0));
        Take(game, bolt);
        Settle(game);
        Assert.Equal((17, 0), (Life(game, P1), Tokens(game).Count));
    }

    [Theory]
    [InlineData("{G}", false)]
    [InlineData("{B}", true)]
    public void Forlorn_Pseudamma_intimidates(string cost, bool blocked)
    {
        var game = Start();
        var pseudamma = Cast(game, "Forlorn Pseudamma");
        Ready(game);
        Assert.Equal(blocked, Blocked(game, pseudamma, Foe(game, cost: cost)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Forlorn_Pseudamma_pays_for_a_zombie(bool pays)
    {
        var game = Start(new Do(yes: pays));
        var pseudamma = Cast(game, "Forlorn Pseudamma");
        var lands = Many(game, Named("Swamp"), 3);
        Inspire(game, pseudamma);
        Assert.Equal(pays ? 3 : 0, lands.Count(x => Tapped(game, x)));
        if (!pays) { Assert.Empty(Tokens(game)); return; }
        var now = Now(game, Assert.Single(Tokens(game)).Id);
        Assert.Equal((2, 2, Color.Black, "Zombie"), (now.Power, now.Toughness, now.Colors.Single(), now.Subtypes.Single()));
        Assert.Superset(new HashSet<string> { "Creature", "Enchantment" }, now.Types.ToHashSet());
    }

    [Fact]
    public void Grovetender_Druids_pay_for_a_plant_with_each_ally()
    {
        var game = Start();
        Cast(game, "Grovetender Druids");
        var plant = Now(game, Assert.Single(Tokens(game)).Id);
        Assert.Equal((1, 1, "Plant", Color.Green), (plant.Power, plant.Toughness, plant.Subtypes.Single(), plant.Colors.Single()));
        var mana = game.P0().Pool.Total;
        Mine(game, type: "Ally"); Settle(game);
        Assert.Equal((2, mana - 1), (Tokens(game).Count, game.P0().Pool.Total));
        Mine(game); Put(game, Creature("Foreign", type: "Ally"), P1); Settle(game);
        Assert.Equal(2, Tokens(game).Count);
    }

    [Theory]
    [InlineData("WWWUUBB", true, 1, 2)]
    [InlineData("WWWUUUU", true, 0, 2)]
    [InlineData("WWUUBRG", true, 3, 2)]
    [InlineData("CCCCCCC", true, 0, 0)]
    [InlineData("WWWUUBB", false, 0, 0)]
    public void Transcendent_Archaic_draws_for_colors_and_then_discards(string mana, bool yes, int hand, int graves)
    {
        var game = Start(new Do(yes: yes));
        var archaic = CastOf(game, "Transcendent Archaic", mana);
        Assert.Equal((hand, graves, 40 - hand - graves), (Hand(game), game.P0().Graveyard.Count, Library(game)));
        Assert.True(Has(game, archaic, "Vigilance"));
    }

    [Theory]
    [InlineData(true, 39, Zone.Graveyard)]
    [InlineData(false, 40, Zone.Hand)]
    public void Shoal_Kraken_loots_with_an_enchantment(bool yes, int library, Zone zone)
    {
        var game = Start(new Do("Junk", yes: yes));
        Cast(game, "Shoal Kraken");
        var junk = Put(game, Junk, P0, Zone.Hand);
        Put(game, Shrine, P1); Mine(game); Settle(game);
        Assert.Equal(40, Library(game));
        Cast(game, Shrine);
        Assert.Equal((library, zone), (Library(game), In(game, junk)));
    }

    [Fact]
    public void Whiskerquill_Scribe_rummages_once_each_turn()
    {
        var game = Start(new Do("Whiskerquill Scribe|Junk"), new Do("Whiskerquill Scribe"));
        Cast(game, "Whiskerquill Scribe");
        Cast(game, "Giant Growth");
        Assert.Equal(40, Library(game));
        Next(game, P1);
        Many(game, Junk, 3, zone: Zone.Hand);
        Cast(game, "Giant Growth", P1);
        Assert.Equal(40, Library(game));
        Cast(game, "Giant Growth");
        Cast(game, "Giant Growth");
        Assert.Equal((39, 3, 1), (Library(game), Hand(game), game.P0().Graveyard.Count(x => game.State.Object(x).Card.Name == "Junk")));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Seers_Sundial_sells_a_card_for_two(bool pays, int drawn)
    {
        var game = Start(new Do(yes: pays));
        Cast(game, "Seer's Sundial");
        Land(game);
        Assert.Equal((drawn, 40 - drawn), (Hand(game), Library(game)));
        var mana = game.P0().Pool.Total;
        Enter(game, "Forest");
        Assert.Equal(mana - 2 * drawn, game.P0().Pool.Total);
        Enter(game, "Plains", P1);
        Assert.Equal(2 * drawn, Hand(game));
    }

    [Theory]
    [InlineData(true, 17, 3)]
    [InlineData(false, 20, 0)]
    public void Ob_Nixilis_the_Fallen_grows_by_the_life_he_takes(bool yes, int life, int counters)
    {
        var game = Start(new Do("P1", yes: yes));
        var nixilis = Cast(game, "Ob Nixilis, the Fallen");
        Land(game);
        Assert.Equal((life, 20, counters), (Life(game, P1), Life(game), Counters(game, nixilis)));
    }

    [Theory]
    [InlineData(true, true, 2)]
    [InlineData(false, true, 0)]
    [InlineData(true, false, 0)]
    public void Murasa_Ranger_pays_four_for_two_counters(bool yes, bool mana, int counters)
    {
        var game = Start(new Do(yes: yes));
        var ranger = CastOf(game, "Murasa Ranger", "GGGG");
        Land(game, mana: mana);
        Assert.Equal(counters, Counters(game, ranger));
    }

    [Theory]
    [InlineData(3)]
    [InlineData(0)]
    public void Hero_of_Leina_Tower_grows_by_the_mana_paid(int x)
    {
        var game = Start(new Do("Hero of Leina Tower", number: x));
        var hero = Cast(game, "Hero of Leina Tower");
        var mana = game.P0().Pool.Total;
        Cast(game, "Giant Growth");
        Assert.Equal((x, $"{4 + x}/{4 + x}", mana + 20 - 1 - x), (Counters(game, hero), PT(game, hero), game.P0().Pool.Total));
    }

    [Theory]
    [InlineData("Test Bear", "Match", Zone.Graveyard)]
    [InlineData("Ornithopter", "Forest", Zone.Graveyard)]
    [InlineData("Forest", "", Zone.Hand)]
    public void Disciple_of_Deceit_trades_a_card_for_one_as_dear(string held, string found, Zone zone)
    {
        var game = Start(new Do());
        var disciple = Cast(game, "Disciple of Deceit");
        var card = Put(game, held == "Test Bear" ? Bear : Named(held), P0, Zone.Hand);
        Put(game, Thing("Match", "{R}{R}", "Sorcery"), P0, Zone.Library);
        Put(game, Junk, P0, Zone.Library);
        Inspire(game, disciple);
        Assert.Equal((zone, zone == Zone.Hand ? "Forest" : found), (In(game, card), Names(game, game.P0().Hand)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Munda_puts_allies_on_top_and_the_rest_at_the_bottom(bool yes)
    {
        var game = Start(new Do("Ally A|Ally B", yes: yes));
        Top(game, Creature("Ally B", type: "Ally")); Top(game, Junk); Top(game, Creature("Ally A", type: "Ally")); Top(game, Bear);
        var munda = Cast(game, "Munda, Ambush Leader");
        Assert.True(Has(game, munda, "Haste"));
        var library = game.P0().Library;
        if (!yes) { Assert.Equal("Test Bear,Ally A,Junk,Ally B", Names(game, library.Take(4))); return; }
        Assert.Equal(["Ally A", "Ally B"], library.Take(2).Select(x => game.State.Object(x).Card.Name).Order());
        Assert.Equal(["Junk", "Test Bear"], library.TakeLast(2).Select(x => game.State.Object(x).Card.Name).Order());
        var top = library.Take(4).ToList();
        Mine(game); Settle(game);
        Assert.Equal(top, game.P0().Library.Take(4));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Akoum_Stonewaker_pays_for_a_fleeting_elemental(bool pays)
    {
        var game = Start(new Do(yes: pays));
        Cast(game, "Akoum Stonewaker");
        Land(game);
        if (!pays) { Assert.Empty(Tokens(game)); return; }
        var token = Assert.Single(Tokens(game)).Id;
        Assert.Equal(("3/1", true, true, "Elemental"), (PT(game, token), Has(game, token, "Trample"), Has(game, token, "Haste"), Now(game, token).Subtypes.Single()));
        Fight(game, [token]);
        Assert.Equal(17, Life(game, P1));
        Begin(game, Step.End);
        Assert.Empty(Tokens(game));
    }

    [Fact]
    public void Aligned_Heart_makes_a_monk_for_each_rally_counter()
    {
        var game = Start(new Do("P1"));
        var heart = Cast(game, "Aligned Heart");
        Cast(game, Bear);
        Assert.Equal((1, 1), (Counters(game, heart, "rally"), Tokens(game).Count));
        Cast(game, Bear);
        Assert.Single(Tokens(game));
        Next(game, P0);
        Cast(game, Bear);
        Assert.Single(Tokens(game));
        Cast(game, Bear);
        Assert.Equal((2, 3), (Counters(game, heart, "rally"), Tokens(game).Count));
        var monk = Tokens(game)[0].Id;
        Assert.Equal(("1/1", "Monk", Color.White), (PT(game, monk), Now(game, monk).Subtypes.Single(), Now(game, monk).Colors.Single()));
        Cast(game, "Shock");
        Assert.Equal(["2/2", "2/2", "2/2"], Tokens(game).Select(x => PT(game, x.Id)));
        Next(game, P1);
        Assert.Equal("1/1", PT(game, monk));
        Cast(game, Creature("One"), P1); Cast(game, Creature("Two"), P1);
        Assert.Equal(3, Tokens(game).Count);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Cori_Steel_Cutter_may_jump_to_the_new_monk(bool yes)
    {
        var game = Start(new Do("Mine", yes: yes));
        var cutter = Cast(game, "Cori-Steel Cutter");
        var mine = Mine(game);
        Use(game, cutter, "equip");
        Assert.Equal(("3/3", true, true), (PT(game, mine), Has(game, mine, "Trample"), Has(game, mine, "Haste")));
        Cast(game, Bear);
        var monk = Assert.Single(Tokens(game)).Id;
        Assert.Equal((yes ? monk : mine, yes ? "2/2" : "1/1", yes ? "2/2" : "3/3"), (game.State.Object(cutter).AttachedTo, PT(game, monk), PT(game, mine)));
        Assert.True(Has(game, monk, "Prowess"));
        Cast(game, Bear);
        Assert.Single(Tokens(game));
    }

    [Theory]
    [InlineData(2, 10, 23)]
    [InlineData(1, 15, 20)]
    public void Firemane_Avenger_helixes_with_a_battalion(int others, int theirs, int mine)
    {
        var game = Start(new Do("P1"));
        var avenger = Cast(game, "Firemane Avenger");
        Ready(game);
        Fight(game, [avenger, .. Many(game, Bear, others)]);
        Assert.Equal((theirs, mine, true), (Life(game, P1), Life(game), Has(game, avenger, "Flying")));
    }

    [Fact]
    public void Flaming_Tyrannosaurus_burns_for_spells_from_elsewhere_and_as_it_dies()
    {
        var game = Start(new Do("P1"));
        var rex = Cast(game, "Flaming Tyrannosaurus");
        Assert.True(Has(game, rex, "Menace"));
        Cast(game, "Opt");
        Assert.Equal((20, 0), (Life(game, P1), Counters(game, rex)));
        CastFrom(game, "Think Twice", Zone.Graveyard);
        Assert.Equal((17, "6/6"), (Life(game, P1), PT(game, rex)));
        Dies(game, rex);
        Assert.Equal((11, 20), (Life(game, P1), Life(game)));
    }

    [Fact]
    public void Cori_Mountain_Stalwart_drains_with_the_second_spell()
    {
        var game = Start();
        Cast(game, "Cori Mountain Stalwart");
        Cast(game, Bear);
        Assert.Equal((18, 22), (Life(game, P1), Life(game)));
        Cast(game, Bear);
        Next(game, P1);
        Cast(game, Bear, P1); Cast(game, Bear, P1);
        Assert.Equal((18, 22), (Life(game, P1), Life(game)));
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(0, 0)]
    public void Memory_Worm_swaps_a_card_of_the_burned_player(int held, int graves)
    {
        var game = Start(new Do("P1"));
        var worm = Cast(game, "Memory Worm");
        Many(game, Junk, held, P1, Zone.Hand);
        Cast(game, "Opt");
        Assert.Equal(20, Life(game, P1));
        CastFrom(game, "Think Twice", Zone.Graveyard);
        Assert.Equal((18, graves, 1, 39, 1), (Life(game, P1), game.P1().Graveyard.Count, Hand(game, P1), Library(game, P1), Counters(game, worm)));
    }

    [Theory]
    [InlineData(0, "Taiga,Forest,Plains", 20)]
    [InlineData(1, "Plains,Plains", 18)]
    [InlineData(1, "", 17)]
    public void Collapsing_Borders_weighs_each_players_own_domain(int whose, string lands, int life)
    {
        var game = Start();
        Cast(game, "Collapsing Borders");
        PlayerId player = new(whose);
        foreach (var land in lands.Split(',', StringSplitOptions.RemoveEmptyEntries)) Put(game, land, player);
        Put(game, "Island", player == P0 ? P1 : P0);
        Next(game, player, Step.Upkeep);
        Assert.Equal((life, 20), (Life(game, player), Life(game, player == P0 ? P1 : P0)));
        Assert.Equal(lands == "" ? 0 : player == P0 ? 3 : 1, game.State.Player(player).LifeGainedThisTurn);
    }

    [Fact]
    public void Skybind_blinks_with_itself_and_each_enchantment_and_gives_back_to_the_owner()
    {
        var game = Start(new Do("Theirs"));
        var foe = Put(game, Creature("Theirs"), P1);
        game.MoveToZone(foe, Zone.Exile);
        game.MoveToZone(foe, Zone.Battlefield, P0);
        Settle(game);
        Assert.Equal(P0, game.State.Object(foe).Controller);
        Cast(game, "Skybind");
        Assert.Equal(Zone.Exile, In(game, foe));
        Begin(game, Step.End);
        Assert.Equal((Zone.Battlefield, P1), (In(game, foe), game.State.Object(foe).Controller));
        Next(game, P0);
        Enter(game, "Glorious Anthem", P1);
        Assert.Equal(Zone.Battlefield, In(game, foe));
        Cast(game, "Glorious Anthem");
        Assert.Equal(Zone.Exile, In(game, foe));
    }

    [Theory]
    [InlineData(2, 1, 2)]
    [InlineData(0, 0, 1)]
    public void Siren_of_the_Silent_Song_discards_and_mills(int held, int hand, int graves)
    {
        var game = Start();
        var siren = Cast(game, "Siren of the Silent Song");
        Many(game, Junk, held, P1, Zone.Hand);
        Inspire(game, siren);
        Assert.Equal((hand, graves, 39, 40), (Hand(game, P1), game.P1().Graveyard.Count, Library(game, P1), Library(game)));
        Assert.True(Has(game, siren, "Flying"));
    }

    [Fact]
    public void Wavecrash_Triton_keeps_a_creature_tapped_through_one_untap_step()
    {
        var game = Start(new Do("Wavecrash Triton|Theirs"));
        Cast(game, "Wavecrash Triton");
        var foe = Foe(game);
        var other = Foe(game, name: "Other");
        game.Emit(new Tapped(other));
        Cast(game, "Giant Growth");
        Assert.True(Tapped(game, foe));
        Turn(game, P1);
        Assert.Equal((true, false), (Tapped(game, foe), Tapped(game, other)));
        Turn(game, P0);
        Turn(game, P1);
        Assert.False(Tapped(game, foe));
    }

    [Theory]
    [InlineData("Junk", "Junk", 2)]
    [InlineData("Forest", "Junk", 1)]
    [InlineData("Forest", "Forest", 0)]
    public void Storm_Fleet_Negotiator_maps_the_nonland_cards_revealed(string mine, string theirs, int maps)
    {
        var game = Start(new Do("Storm Fleet Negotiator"));
        var siren = Cast(game, "Storm Fleet Negotiator");
        Ready(game);
        Top(game, mine == "Junk" ? Junk : Named(mine)); Top(game, theirs == "Junk" ? Junk : Named(theirs), P1);
        Fight(game, [siren]);
        Assert.Equal((maps, 1, 1, 18, true), (On(game, "Map"), Hand(game), Hand(game, P1), Life(game, P1), Has(game, siren, "Flying")));
        Assert.Equal((mine, theirs), (Names(game, game.P0().Hand), Names(game, game.P1().Hand)));
        if (maps == 0) return;
        Begin(game, Step.Main2);
        Top(game, "Mountain");
        Use(game, game.Find("Map").Id);
        Assert.Equal((maps - 1, 2, 0), (On(game, "Map"), Hand(game), Counters(game, siren)));
    }

    [Fact]
    public void Tatyova_gains_and_draws_with_your_lands()
    {
        var game = Start();
        Cast(game, "Tatyova, Benthic Druid");
        Enter(game, "Plains", P1);
        Land(game);
        Assert.Equal((21, 1, 39), (Life(game), Hand(game), Library(game)));
    }

    [Theory]
    [InlineData(2, "{2}{G}", 0, 9, Zone.Battlefield)]
    [InlineData(2, "{3}{G}", 0, 13, Zone.Hand)]
    [InlineData(2, "{3}{G}", 1, 8, Zone.Battlefield)]
    [InlineData(1, "{2}{G}", 0, 15, Zone.Hand)]
    public void Paladin_Elizabeth_Taggerdy_brings_a_creature_no_dearer_than_her_power(int others, string cost, int counters, int life, Zone zone)
    {
        var game = Start(new Do("Recruit"));
        var paladin = Cast(game, "Paladin Elizabeth Taggerdy");
        Ready(game);
        Count(game, paladin, "+1/+1", counters);
        var recruit = Put(game, Creature("Recruit", 4, 4, cost: cost), P0, Zone.Hand);
        ObjectId[] attackers = [paladin, .. Many(game, Bear, others)];
        Combat(game, Step.BeginCombat, attackers);
        Combat(game, Step.DeclareAttackers, attackers);
        Assert.Equal((zone, zone == Zone.Battlefield, zone == Zone.Battlefield), (In(game, recruit), Tapped(game, recruit), game.State.Object(recruit).Attacking));
        Assert.Equal(others == 2 ? 39 : 40, Library(game));
        Combat(game, Step.DeclareBlockers, attackers);
        Combat(game, Step.CombatDamage, attackers);
        Assert.Equal(life, Life(game, P1));
    }

    [Theory]
    [InlineData(4, 1, 19)]
    [InlineData(3, 0, 20)]
    public void Chief_Warg_draws_once_when_attacking_with_a_strong_creature_about(int power, int hand, int life)
    {
        var game = Start();
        var warg = Cast(game, "The Chief Warg");
        Mine(game, power, 4);
        Ready(game);
        Assert.True(Has(game, warg, "Menace"));
        Fight(game, [warg, .. Many(game, Bear, 1)]);
        Assert.Equal((hand, life, 15), (Hand(game), Life(game), Life(game, P1)));
    }

    [Fact]
    public void Cleon_lends_a_card_until_the_end_of_your_next_turn()
    {
        var game = Start(new Do("Cleon, Merry Champion|P1"));
        var cleon = Cast(game, "Cleon, Merry Champion");
        Assert.True(Has(game, cleon, "DoubleStrike"));
        var shock = Top(game, "Shock");
        Cast(game, "Giant Growth");
        Assert.Equal((Zone.Exile, true, false), (In(game, shock), CanCast(game, shock), CanCast(game, shock, P1)));
        var land = Top(game, "Mountain");
        Cast(game, "Giant Growth");
        Next(game, P1);
        Assert.True(CanCast(game, shock));
        Assert.False(CanCast(game, land));
        Next(game, P0);
        Assert.True(CanCast(game, shock));
        Assert.True(CanCast(game, land));
        Next(game, P1);
        Assert.False(CanCast(game, shock));
    }

    [Theory]
    [InlineData(4, true)]
    [InlineData(3, false)]
    public void Endrider_Spikespitter_lends_a_card_for_the_turn_at_max_speed(int speed, bool exiled)
    {
        var game = Start();
        var driver = Cast(game, "Endrider Spikespitter");
        Assert.Equal((1, true), (game.P0().Speed, Has(game, driver, "Reach")));
        var shock = Top(game, "Shock");
        Speed(game, speed);
        Next(game, P1, Step.Upkeep);
        Assert.Equal(Zone.Library, In(game, shock));
        Next(game, P0, Step.Upkeep);
        Assert.Equal((exiled ? Zone.Exile : Zone.Library, exiled), (In(game, shock), CanCast(game, shock)));
        Next(game, P1);
        Assert.False(CanCast(game, shock));
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(3, true)]
    public void Glissas_Retriever_hastens_with_toxic_past_small_blockers(int power, bool blocked)
    {
        var game = Start();
        var retriever = Cast(game, "Glissa's Retriever");
        Assert.Equal(blocked, Blocked(game, retriever, Foe(game, power, 9)));
        Clash(game);
        Assert.Equal(blocked ? (20, 0) : (14, 3), (Life(game, P1), game.P1().Poison));
    }

    [Theory]
    [InlineData(3, 1)]
    [InlineData(2, 0)]
    public void Glissas_Retriever_fetches_when_an_opponent_is_corrupted(int poison, int hand)
    {
        var game = Start();
        var retriever = Cast(game, "Glissa's Retriever");
        Many(game, Junk, 3, zone: Zone.Graveyard);
        game.Emit(new PoisonChanged(P1, poison));
        Dies(game, retriever);
        Assert.Equal((Zone.Exile, hand, 3 - hand), (In(game, retriever), Hand(game), game.P0().Graveyard.Count));
    }

    [Fact]
    public void Akroan_Conscriptor_borrows_a_creature_for_the_turn()
    {
        var game = Start(new Do("Akroan Conscriptor|Theirs"));
        var conscriptor = Cast(game, "Akroan Conscriptor");
        var foe = Foe(game);
        game.Emit(new Tapped(foe));
        Cast(game, "Giant Growth");
        Assert.Equal((P0, false, true, "6/5"), (game.State.Object(foe).Controller, Tapped(game, foe), Has(game, foe, "Haste"), PT(game, conscriptor)));
        Fight(game, [foe]);
        Assert.Equal(18, Life(game, P1));
        Next(game, P1);
        Assert.Equal((P1, false), (game.State.Object(foe).Controller, Has(game, foe, "Haste")));
    }

    [Fact]
    public void Servant_of_Tymaret_drains_as_it_untaps_and_regenerates()
    {
        var game = Start();
        var servant = Cast(game, "Servant of Tymaret");
        Inspire(game, servant);
        Assert.Equal((19, 21), (Life(game, P1), Life(game)));
        Use(game, servant, "regenerate");
        game.Destroy(servant); Settle(game);
        Assert.Equal((Zone.Battlefield, true), (In(game, servant), Tapped(game, servant)));
        game.Destroy(servant); Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, servant));
    }

    [Fact]
    public void Tormented_Hero_enters_tapped_and_drains_when_targeted()
    {
        var game = Start(new Do("Tormented Hero"), new Do("Tormented Hero"));
        var hero = Cast(game, "Tormented Hero");
        Assert.True(Tapped(game, hero));
        Cast(game, "Giant Growth", P1);
        Assert.Equal((20, 20), (Life(game, P1), Life(game)));
        Cast(game, "Giant Growth");
        Assert.Equal((19, 21), (Life(game, P1), Life(game)));
    }

    [Theory]
    [InlineData(4, 18, 22)]
    [InlineData(3, 20, 20)]
    public void Embalmed_Ascendant_drains_for_its_dead_at_max_speed(int speed, int theirs, int mine)
    {
        var game = Start();
        var ascendant = Cast(game, "Embalmed Ascendant");
        var zombie = Assert.Single(Tokens(game)).Id;
        Assert.Equal(("2/2", "Zombie", 1), (PT(game, zombie), Now(game, zombie).Subtypes.Single(), game.P0().Speed));
        Speed(game, speed);
        Dies(game, Foe(game));
        Dies(game, zombie);
        Dies(game, ascendant);
        Assert.Equal((theirs, mine), (Life(game, P1), Life(game)));
    }

    [Theory]
    [InlineData("Lightning Bolt", "Theirs", 19, 21)]
    [InlineData("Lightning Bolt", "P1", 17, 20)]
    [InlineData("Naturalize", "Trinket", 20, 20)]
    [InlineData("Holy Strength", "Mine", 20, 20)]
    public void Melancholic_Poet_drains_for_an_instant_at_a_creature(string spell, string target, int theirs, int mine)
    {
        var game = Start(new Do(target));
        Cast(game, "Melancholic Poet");
        Foe(game); Mine(game); Put(game, Trinket, P1);
        Cast(game, spell);
        Assert.Equal((theirs, mine), (Life(game, P1), Life(game)));
    }

    [Fact]
    public void Rabaroo_Troop_flies_with_your_lands_and_cycles_for_plains()
    {
        var game = Start();
        var troop = Cast(game, "Rabaroo Troop");
        Enter(game, "Plains", P1);
        Assert.False(Has(game, troop, "Flying"));
        Land(game);
        Assert.Equal((21, true), (Life(game), Has(game, troop, "Flying")));
        Next(game, P1);
        Assert.False(Has(game, troop, "Flying"));
        var cycled = Put(game, "Rabaroo Troop", P0, Zone.Hand);
        var tundra = Put(game, "Tundra", P0, Zone.Library);
        Use(game, cycled);
        Assert.Equal((Zone.Graveyard, Zone.Hand, 1), (In(game, cycled), In(game, tundra), Hand(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Veteran_Guardmouse_strikes_first_and_scries_once_a_turn(bool bottom)
    {
        var game = Start(new Do(bottom ? "Veteran Guardmouse|Junk" : "Veteran Guardmouse", few: !bottom), new Do("Veteran Guardmouse"));
        var mouse = Cast(game, "Veteran Guardmouse");
        var junk = Top(game, Junk);
        Cast(game, "Giant Growth", P1);
        Assert.Equal("6/7", PT(game, mouse));
        Cast(game, "Giant Growth");
        Assert.Equal(("10/10", true), (PT(game, mouse), Has(game, mouse, "FirstStrike")));
        var library = game.P0().Library;
        Assert.Equal(junk, bottom ? library[^1] : library[0]);
        Cast(game, "Giant Growth");
        Assert.Equal("13/13", PT(game, mouse));
        Next(game, P1);
        Assert.Equal(("3/4", false), (PT(game, mouse), Has(game, mouse, "FirstStrike")));
    }

    [Theory]
    [InlineData(true, Zone.Graveyard)]
    [InlineData(false, Zone.Library)]
    public void Inkling_Mascot_flies_and_surveils(bool bin, Zone zone)
    {
        var game = Start(new Do(bin ? "Theirs|Junk" : "Theirs", few: !bin));
        var mascot = Cast(game, "Inkling Mascot");
        Foe(game);
        var junk = Top(game, Junk);
        Cast(game, "Angel's Mercy");
        Assert.False(Has(game, mascot, "Flying"));
        Cast(game, "Shock");
        Assert.Equal((zone, true), (In(game, junk), Has(game, mascot, "Flying")));
        Next(game, P1);
        Assert.False(Has(game, mascot, "Flying"));
    }

    [Theory]
    [InlineData(2, 1)]
    [InlineData(1, 0)]
    public void Falcon_Joaquin_Torres_grows_and_scries_with_a_battalion(int others, int counters)
    {
        var game = Start(new Do("Junk"));
        var falcon = Cast(game, "Falcon, Joaquin Torres");
        Ready(game);
        var junk = Top(game, Junk);
        Assert.True(Has(game, falcon, "Flying"));
        Fight(game, [falcon, .. Many(game, Bear, others)]);
        Assert.Equal((counters, 22 + counters, 18 - 2 * others - counters), (Counters(game, falcon), Life(game), Life(game, P1)));
        Assert.Equal(junk, counters == 1 ? game.P0().Library[^1] : game.P0().Library[0]);
    }

    [Fact]
    public void Poised_Practitioner_grows_and_scries_with_the_second_spell()
    {
        var game = Start(new Do("Junk"));
        var monk = Cast(game, "Poised Practitioner");
        var junk = Top(game, Junk);
        Cast(game, Bear);
        Assert.Equal((1, junk), (Counters(game, monk), game.P0().Library[^1]));
        Cast(game, Bear);
        Assert.Equal(1, Counters(game, monk));
        Next(game, P0);
        Cast(game, Bear);
        Assert.Equal(1, Counters(game, monk));
    }

    [Fact]
    public void Battlewise_Hoplite_grows_and_scries_when_targeted()
    {
        var game = Start(new Do("Battlewise Hoplite|Junk"), new Do("Battlewise Hoplite"));
        var hoplite = Cast(game, "Battlewise Hoplite");
        var junk = Top(game, Junk);
        Cast(game, "Giant Growth", P1);
        Assert.Equal((0, junk), (Counters(game, hoplite), game.P0().Library[0]));
        Cast(game, "Giant Growth");
        Assert.Equal((1, junk), (Counters(game, hoplite), game.P0().Library[^1]));
    }

    [Theory]
    [InlineData("Forest,Island", "TopA", "Top A,Top B", 1)]
    [InlineData("Forest,Forest", "Top A", "Top A", 1)]
    [InlineData("Taiga,Island,Desert", "Top A|Top B", "Top A,Top B,Top C", 2)]
    [InlineData("", "", "", 0)]
    public void Sphinx_of_Clear_Skies_splits_a_card_for_each_basic_land_type(string lands, string pile, string revealed, int first)
    {
        foreach (var second in new[] { false, true })
        {
            var game = Start(new Picks(second ? 1 : 0), new Do(pile.Replace("TopA", "Top A")));
            var sphinx = Cast(game, "Sphinx of Clear Skies");
            Assert.True(Has(game, sphinx, "Flying"));
            foreach (var land in lands.Split(',', StringSplitOptions.RemoveEmptyEntries)) Put(game, land);
            Top(game, Creature("Top D")); Top(game, Creature("Top C")); Top(game, Creature("Top B")); Top(game, Creature("Top A"));
            Hit(game, sphinx, P1, 5);
            var seen = revealed.Split(',', StringSplitOptions.RemoveEmptyEntries);
            var piles = (string.Join(",", seen.Take(first)), string.Join(",", seen.Skip(first)));
            Assert.Equal(second ? (piles.Item2, piles.Item1) : piles, (string.Join(",", game.P0().Hand.Select(x => game.State.Object(x).Card.Name).Order()), string.Join(",", game.P0().Graveyard.Select(x => game.State.Object(x).Card.Name).Order())));
        }
    }

    /// <summary>As <see cref="Do"/>, but takes the option at <paramref name="index"/> of a choice.</summary>
    sealed class Picks(int index, string wants = "") : IDecisionMaker
    {
        readonly Do _rest = new(wants);

        public DecisionResponse Decide(GameState state, Decision decision) => decision is ChooseOne one ? DecisionResponse.Choose(Math.Min(index, one.Options.Count - 1)) : _rest.Decide(state, decision);
    }

    [Theory]
    [InlineData("Sphinx of Clear Skies", true, Zone.Hand)]
    [InlineData("Sphinx of Clear Skies", false, Zone.Battlefield)]
    [InlineData("Inkshape Demonstrator", true, Zone.Hand)]
    [InlineData("Inkshape Demonstrator", false, Zone.Battlefield)]
    public void Ward_of_two_is_paid_or_counters(string name, bool pays, Zone zone)
    {
        var game = Start(new Do(), new Do(name, yes: pays));
        var warded = Cast(game, name);
        var spell = Cast(game, "Unsummon", P1);
        Assert.Equal((zone, Zone.Graveyard), (In(game, warded), In(game, spell)));
        Assert.Equal(pays ? 17 : 19, game.P1().Pool.Total);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Embodiment_of_Fury_wakes_a_land_that_tramples(bool yes)
    {
        var game = Start(new Do("Mountain", yes: yes));
        var land = Put(game, "Mountain");
        var fury = Cast(game, "Embodiment of Fury");
        Assert.True(Has(game, fury, "Trample"));
        Enter(game, "Plains", P1);
        Assert.False(Now(game, land).IsCreature);
        Land(game);
        Assert.Equal((yes, false), (Now(game, land).IsCreature, Has(game, fury, "Haste")));
        if (!yes) return;
        Assert.Equal(("3/3", true, true, true), (PT(game, land), Has(game, land, "Haste"), Has(game, land, "Trample"), Now(game, land).Types.Contains("Land")));
        Assert.Superset(new HashSet<string> { "Mountain", "Elemental" }, Now(game, land).Subtypes.ToHashSet());
        Next(game, P1);
        Assert.Equal((false, false), (Now(game, land).IsCreature, Has(game, land, "Trample")));
    }

    [Fact]
    public void Favored_Hoplite_is_safe_from_damage_for_the_turn()
    {
        var game = Start(new Do("Favored Hoplite"));
        var hoplite = Cast(game, "Favored Hoplite");
        var foe = Foe(game);
        Cast(game, "Divine Favor");
        Assert.Equal((1, "3/6"), (Counters(game, hoplite), PT(game, hoplite)));
        Hit(game, foe, hoplite, 9);
        Hit(game, foe, hoplite, 9);
        Assert.Equal((Zone.Battlefield, 0), (In(game, hoplite), game.State.Object(hoplite).Damage));
        Hit(game, foe, P0, 2);
        Assert.Equal(21, Life(game));
        Next(game, P1);
        Hit(game, foe, hoplite, 9);
        Assert.Equal(Zone.Graveyard, In(game, hoplite));
    }

    [Fact]
    public void Gladiolus_fetches_a_land_whose_fall_helps_another_creature()
    {
        var game = Start(new Do("Taiga|Gladiolus Amicitia|Mine"));
        var mine = Mine(game);
        Put(game, "Taiga", P0, Zone.Library);
        var gladiolus = Cast(game, "Gladiolus Amicitia");
        var land = game.Find("Taiga");
        Assert.Equal((Zone.Battlefield, true, 40), (land.Zone, land.Tapped, Library(game)));
        Assert.Equal(("4/4", true, "6/6"), (PT(game, mine), Has(game, mine, "Trample"), PT(game, gladiolus)));
        Next(game, P1);
        Assert.Equal(("2/2", false), (PT(game, mine), Has(game, mine, "Trample")));
        Dies(game, mine);
        Foe(game);
        Enter(game, "Forest");
        Assert.Equal(("6/6", "2/2"), (PT(game, gladiolus), PT(game, game.Find("Theirs").Id)));
    }

    [Fact]
    public void Glacier_Godmaw_fetches_a_land_with_its_lander_and_rouses_all()
    {
        var game = Start();
        var godmaw = Cast(game, "Glacier Godmaw");
        var mine = Mine(game);
        var foe = Foe(game);
        Use(game, game.Find("Lander").Id);
        Assert.Equal((0, 1, 39), (Tokens(game).Count, On(game, "Forest"), Library(game)));
        Assert.True(Tapped(game, game.Find("Forest", Zone.Battlefield).Id));
        Assert.Equal(("7/7", "3/3", "2/2"), (PT(game, godmaw), PT(game, mine), PT(game, foe)));
        Assert.True(Has(game, mine, "Vigilance") && Has(game, mine, "Haste") && Has(game, godmaw, "Trample") && !Has(game, foe, "Haste"));
        var late = Mine(game);
        Assert.Equal("2/2", PT(game, late));
        Next(game, P1);
        Assert.Equal(("6/6", false), (PT(game, godmaw), Has(game, mine, "Haste")));
    }

    [Fact]
    public void Anax_and_Cymede_rally_your_creatures_when_targeted()
    {
        var game = Start(new Do("Anax and Cymede"));
        var pair = Cast(game, "Anax and Cymede");
        var mine = Mine(game);
        var foe = Foe(game);
        Cast(game, "Giant Growth");
        Assert.Equal(("7/6", "3/3", "2/2"), (PT(game, pair), PT(game, mine), PT(game, foe)));
        Assert.True(Has(game, pair, "Trample") && Has(game, mine, "Trample") && !Has(game, foe, "Trample") && Has(game, pair, "FirstStrike") && Has(game, pair, "Vigilance"));
        Next(game, P1);
        Assert.Equal(("3/2", "2/2", false), (PT(game, pair), PT(game, mine), Has(game, mine, "Trample")));
    }

    [Fact]
    public void Elegant_Entourage_helps_a_creature_other_than_itself()
    {
        var game = Start(new Do("Elegant Entourage|Mine"));
        var elves = Cast(game, "Elegant Entourage");
        Assert.Equal("4/4", PT(game, elves));
        Foe(game); Settle(game);
        var mine = Mine(game); Settle(game);
        Assert.Equal(("3/3", true, "4/4"), (PT(game, mine), Has(game, mine, "Trample"), PT(game, elves)));
        Next(game, P1);
        Assert.Equal(("2/2", false), (PT(game, mine), Has(game, mine, "Trample")));
        Next(game, P0);
        Assert.Equal("5/5", PT(game, Cast(game, "Elegant Entourage")));
    }

    [Fact]
    public void Eutropia_lifts_a_creature_with_each_enchantment()
    {
        var game = Start(new Do("Eutropia the Twice-Favored"));
        var eutropia = Cast(game, "Eutropia the Twice-Favored");
        Put(game, Shrine, P1); Settle(game);
        Assert.Equal(0, Counters(game, eutropia));
        Cast(game, Shrine);
        Assert.Equal((1, true), (Counters(game, eutropia), Has(game, eutropia, "Flying")));
        Next(game, P1);
        Assert.Equal((1, false), (Counters(game, eutropia), Has(game, eutropia, "Flying")));
    }

    [Theory]
    [InlineData(2, 1)]
    [InlineData(1, 0)]
    public void Captain_America_steels_the_attackers_of_a_battalion(int others, int counters)
    {
        var game = Start();
        var captain = Cast(game, "Captain America, Skybound");
        Ready(game);
        ObjectId[] band = [captain, .. Many(game, Bear, others)];
        var home = Mine(game, name: "Home");
        Fight(game, band);
        Assert.All(band, x => Assert.Equal((counters, counters == 1), (Counters(game, x), Has(game, x, "Indestructible"))));
        Assert.Equal((0, false), (Counters(game, home), Has(game, home, "Indestructible")));
        Assert.Equal((false, true, true), (Tapped(game, captain), Tapped(game, band[1]), Has(game, captain, "Flying")));
        Next(game, P1);
        Assert.Equal((counters, false), (Counters(game, captain), Has(game, captain, "Indestructible")));
    }

    [Fact]
    public void Earthbender_Ascension_bends_a_land_and_fetches_another()
    {
        var game = Start(new Do("Taiga|Forest"));
        var land = Put(game, "Taiga");
        var ascension = Cast(game, "Earthbender Ascension");
        Assert.Equal(("2/2", true, 1), (PT(game, land), Has(game, land, "Haste"), Counters(game, ascension, "quest")));
        Assert.Equal((39, true), (Library(game), Tapped(game, game.Find("Forest", Zone.Battlefield).Id)));
        Dies(game, land);
        Assert.Equal((Zone.Battlefield, true, false), (In(game, land), Tapped(game, land), Now(game, land).IsCreature));
        Assert.Equal(2, Counters(game, ascension, "quest"));
    }

    [Theory]
    [InlineData(2, 0)]
    [InlineData(3, 1)]
    [InlineData(6, 1)]
    public void Earthbender_Ascension_grows_a_creature_from_the_fourth_counter_on(int quests, int counters)
    {
        var game = Start(new Do("Mine"));
        var ascension = Put(game, "Earthbender Ascension");
        Settle(game);
        Count(game, ascension, "quest", quests - Counters(game, ascension, "quest"));
        var mine = Mine(game);
        Land(game);
        Assert.Equal((quests + 1, counters, counters == 1), (Counters(game, ascension, "quest"), Counters(game, mine), Has(game, mine, "Trample")));
        Next(game, P1);
        Assert.Equal((counters, false), (Counters(game, mine), Has(game, mine, "Trample")));
    }

    [Fact]
    public void Baloth_Woodcrasher_swells_with_every_land()
    {
        var game = Start();
        var baloth = Cast(game, "Baloth Woodcrasher");
        Land(game);
        Enter(game, "Forest");
        Enter(game, "Forest", P1);
        Assert.Equal(("12/12", true), (PT(game, baloth), Has(game, baloth, "Trample")));
        Next(game, P1);
        Assert.Equal(("4/4", false), (PT(game, baloth), Has(game, baloth, "Trample")));
    }

    [Fact]
    public void Inkshape_Demonstrator_gains_lifelink_with_a_spell_at_a_creature()
    {
        var game = Start(new Do("Theirs|P1"));
        var elephant = Cast(game, "Inkshape Demonstrator");
        Cast(game, "Shock");
        Assert.Equal("3/4", PT(game, elephant));
        Foe(game);
        Cast(game, "Shock");
        Assert.Equal(("4/4", true), (PT(game, elephant), Has(game, elephant, "Lifelink")));
        Ready(game);
        Fight(game, [elephant]);
        Assert.Equal((14, 24), (Life(game, P1), Life(game)));
        Next(game, P1);
        Assert.Equal(("3/4", false), (PT(game, elephant), Has(game, elephant, "Lifelink")));
    }

    [Theory]
    [InlineData("{G}", false)]
    [InlineData("{R}", true)]
    public void Akroan_Line_Breaker_intimidates_when_targeted(string cost, bool blocked)
    {
        var game = Start(new Do("Akroan Line Breaker"));
        var breaker = Cast(game, "Akroan Line Breaker");
        Cast(game, "Giant Growth");
        Assert.Equal(("7/4", true), (PT(game, breaker), Has(game, breaker, "Intimidate")));
        Ready(game);
        Assert.Equal(blocked, Blocked(game, breaker, Foe(game, 1, 9, cost: cost)));
        Next(game, P1);
        Assert.Equal(("2/1", false), (PT(game, breaker), Has(game, breaker, "Intimidate")));
    }

    [Fact]
    public void Fearless_Fledgling_grows_for_good_and_flies_for_the_turn()
    {
        var game = Start();
        var griffin = Cast(game, "Fearless Fledgling");
        Enter(game, "Forest", P1);
        Assert.Equal("1/1", PT(game, griffin));
        Land(game);
        Assert.Equal(("2/2", true), (PT(game, griffin), Has(game, griffin, "Flying")));
        Next(game, P1);
        Assert.Equal(("2/2", false), (PT(game, griffin), Has(game, griffin, "Flying")));
    }

    [Theory]
    [InlineData(2, false, "4/6")]
    [InlineData(1, true, "3/5")]
    public void Nav_Squad_Commandos_untap_with_a_battalion(int others, bool tapped, string size)
    {
        var game = Start();
        var commandos = Cast(game, "Nav Squad Commandos");
        Ready(game);
        var bears = Many(game, Bear, others);
        Fight(game, [commandos, .. bears]);
        Assert.Equal((tapped, size, true), (Tapped(game, commandos), PT(game, commandos), Tapped(game, bears[0])));
        Next(game, P1);
        Assert.Equal("3/5", PT(game, commandos));
    }

    [Fact]
    public void Claim_the_Kingdom_is_done_with_the_fourth_land()
    {
        var game = Start(new Do("Mine"));
        var plan = Cast(game, "Claim the Kingdom");
        var mine = Mine(game);
        Land(game);
        Enter(game, "Forest", P1);
        Enter(game, "Forest"); Enter(game, "Forest");
        Assert.Equal((Zone.Battlefield, 3, 3, false), (In(game, plan), Counters(game, plan, "plan"), Counters(game, mine), Has(game, mine, "Indestructible")));
        Enter(game, "Forest");
        Assert.Equal((Zone.Graveyard, 4, 1, true), (In(game, plan), Counters(game, mine), Counters(game, mine, "indestructible"), Has(game, mine, "Indestructible")));
    }

    [Fact]
    public void Grappling_Kraken_stuns()
    {
        var game = Start(new Do("Theirs"));
        Cast(game, "Grappling Kraken");
        var foe = Foe(game);
        Land(game);
        Assert.Equal((true, 1), (Tapped(game, foe), Counters(game, foe, "stun")));
        Turn(game, P1);
        Assert.Equal((true, 0), (Tapped(game, foe), Counters(game, foe, "stun")));
        Turn(game, P1);
        Assert.False(Tapped(game, foe));
    }

    [Fact]
    public void Mouse_Trapper_taps_a_creature_once_a_turn_and_has_flash()
    {
        var game = Start(new Do("Mouse Trapper|Theirs|Second"));
        Next(game, P1);
        var trapper = Cast(game, "Mouse Trapper");
        Assert.Equal(Zone.Battlefield, In(game, trapper));
        var foe = Foe(game);
        Cast(game, "Giant Growth");
        Assert.True(Tapped(game, foe));
        game.Untap(foe);
        Cast(game, "Giant Growth");
        Assert.False(Tapped(game, foe));
        Next(game, P0);
        Cast(game, "Giant Growth");
        Assert.True(Tapped(game, foe));
    }

    [Theory]
    [InlineData("Captivating Unicorn", "Shrine")]
    [InlineData("Kor Entanglers", "Friend")]
    public void Captivating_Unicorn_and_Kor_Entanglers_tap_a_creature(string name, string what)
    {
        var game = Start(new Do("Mine|Theirs"));
        var card = what == "Shrine" ? Shrine : Creature("Friend", type: "Ally");
        var foe = Foe(game);
        var mine = Mine(game);
        Cast(game, name);
        Assert.Equal(what == "Friend", Tapped(game, foe));
        game.Untap(foe);
        Put(game, card, P1); Settle(game);
        Assert.False(Tapped(game, foe));
        Cast(game, card);
        Assert.Equal((true, false), (Tapped(game, foe), Tapped(game, mine)));
    }

    [Fact]
    public void Cacophodon_untaps_a_permanent_when_dealt_damage()
    {
        var game = Start(new Do("Taiga"));
        var dinosaur = Cast(game, "Cacophodon");
        var land = Put(game, "Taiga");
        var foe = Foe(game);
        game.Emit(new Tapped(land));
        Hit(game, foe, dinosaur, 1);
        Assert.False(Tapped(game, land));
        game.Emit(new Tapped(land));
        Hit(game, foe, dinosaur, 9);
        Assert.Equal((Zone.Graveyard, false), (In(game, dinosaur), Tapped(game, land)));
    }

    [Fact]
    public void Stone_Seeder_Hierophant_untaps_lands_and_itself_with_lands()
    {
        var game = Start(new Do("Taiga"));
        var druid = Cast(game, "Stone-Seeder Hierophant");
        Ready(game);
        var land = Put(game, "Taiga"); Settle(game);
        game.Emit(new Tapped(land));
        Use(game, druid, "untap");
        Assert.Equal((false, true), (Tapped(game, land), Tapped(game, druid)));
        Assert.Empty(Abilities(game, druid));
        Enter(game, "Forest", P1);
        Assert.True(Tapped(game, druid));
        Land(game);
        Assert.False(Tapped(game, druid));
    }

    /// <summary>Activates a loyalty ability by its label ("[+1]") and its words, in its player's main phase, a new turn begun if one was used.</summary>
    static void Loyal(Game game, ObjectId walker, string label, string text = "", int with = 0)
    {
        if (with > 0) Count(game, walker, "loyalty", with - Counters(game, walker, "loyalty"));
        List<ActivateAbility> Offered() => Abilities(game, walker).Where(x => x.Text.StartsWith(label) && x.Text.Contains(text, StringComparison.OrdinalIgnoreCase)).ToList();
        if (Offered().Count == 0) Next(game, P0);
        game.Take(Offered().First(), P0);
        Settle(game);
    }

    static bool Offers(Game game, ObjectId walker, string label)
    {
        Next(game, P0);
        return Abilities(game, walker).Any(x => x.Text.StartsWith(label));
    }

    static int Loyalty(Game game, ObjectId walker) => Counters(game, walker, "loyalty");

    static ObjectId Emblem(Game game, PlayerId? of = null)
    {
        var emblem = Assert.Single(game.State.Emblems);
        Assert.Equal(of ?? P0, emblem.Controller);
        return emblem.Id;
    }

    [Fact]
    public void Ajani_Strength_of_the_Pride_gains_for_creatures_and_walkers()
    {
        var game = Start();
        var ajani = Cast(game, "Ajani, Strength of the Pride");
        Many(game, Bear, 2); Foe(game);
        Loyal(game, ajani, "[+1]");
        Assert.Equal((23, 6), (Life(game), Loyalty(game, ajani)));
        Loyal(game, ajani, "[-2]");
        var cat = Assert.Single(Tokens(game));
        Assert.Equal(("Ajani's Pridemate", "2/2", 4), (cat.Card.Name, PT(game, cat.Id), Loyalty(game, ajani)));
        Loyal(game, ajani, "[+1]");
        Assert.Equal((27, "3/3"), (Life(game), PT(game, cat.Id)));
    }

    [Theory]
    [InlineData(35, Zone.Exile)]
    [InlineData(34, Zone.Battlefield)]
    public void Ajani_Strength_of_the_Pride_sweeps_at_fifteen_life_more(int life, Zone zone)
    {
        var game = Start();
        var ajani = Cast(game, "Ajani, Strength of the Pride");
        var foe = Foe(game); var trinket = Put(game, Trinket, P1); var shrine = Put(game, Shrine, P1); var mine = Mine(game);
        game.Emit(new LifeChanged(P0, life - 20, "test"));
        Loyal(game, ajani, "[0]");
        Assert.Equal((zone, zone, zone), (In(game, ajani), In(game, foe), In(game, trinket)));
        Assert.Equal((Zone.Battlefield, Zone.Battlefield), (In(game, shrine), In(game, mine)));
    }

    [Fact]
    public void Elspeth_Storm_Slayer_doubles_tokens_and_lifts_until_your_next_turn()
    {
        var game = Start(new Do("Dear"));
        var elspeth = Cast(game, "Elspeth, Storm Slayer");
        Loyal(game, elspeth, "[+1]");
        Assert.Equal((2, "1/1", 6), (Tokens(game).Count, PT(game, Tokens(game)[0].Id), Loyalty(game, elspeth)));
        Cast(game, "Raise the Alarm", P1);
        Assert.Equal(2, Tokens(game, P1).Count);
        Loyal(game, elspeth, "[0]");
        var soldier = Tokens(game)[0].Id;
        Assert.Equal(("2/2", true), (PT(game, soldier), Has(game, soldier, "Flying")));
        Assert.Equal((0, false), (Counters(game, Tokens(game, P1)[0].Id), Has(game, Tokens(game, P1)[0].Id, "Flying")));
        Next(game, P1);
        Assert.True(Has(game, soldier, "Flying"));
        Foe(game, 9, 9); Put(game, Creature("Dear", cost: "{2}{G}"), P0);
        Assert.False(Offers(game, elspeth, "[-3]"));
        Assert.Equal(("2/2", false), (PT(game, soldier), Has(game, soldier, "Flying")));
        var dear = Put(game, Creature("Dear", cost: "{2}{G}"), P1);
        Loyal(game, elspeth, "[-3]");
        Assert.Equal((Zone.Graveyard, 1), (In(game, dear), On(game, "Dear")));
    }

    [Fact]
    public void Saheeli_Sublime_Artificer_makes_servos_and_copies_for_a_turn()
    {
        var game = Start(new Do("Trinket|Big"));
        var saheeli = Cast(game, "Saheeli, Sublime Artificer");
        Assert.Empty(Tokens(game));
        Cast(game, Bear); Cast(game, "Opt", P1);
        Assert.Empty(Tokens(game));
        var trinket = Cast(game, Trinket);
        var servo = Now(game, Assert.Single(Tokens(game)).Id);
        Assert.Equal((1, 1, 0, "Servo", true), (servo.Power, servo.Toughness, servo.Colors.Count, servo.Subtypes.Single(), servo.IsCreature && servo.Types.Contains("Artifact")));
        Mine(game, 5, 4, "Big");
        Loyal(game, saheeli, "[-2]");
        Assert.Equal(("5/4", 2, 3), (PT(game, trinket), On(game, "Big"), Loyalty(game, saheeli)));
        Assert.Superset(new HashSet<string> { "Artifact", "Creature" }, Now(game, trinket).Types.ToHashSet());
        Next(game, P1);
        Assert.Equal(("Trinket", false), (game.State.Object(trinket).Card.Name, Now(game, trinket).IsCreature));
    }

    [Fact]
    public void Ashiok_Sculptor_of_Fears_mills_raises_and_takes_all()
    {
        var game = Start(new Do("Fallen|P1"));
        var ashiok = Cast(game, "Ashiok, Sculptor of Fears");
        Loyal(game, ashiok, "[+2]");
        Assert.Equal((1, 37, 38, 6), (Hand(game), Library(game), Library(game, P1), Loyalty(game, ashiok)));
        var fallen = Put(game, Creature("Fallen"), P1, Zone.Graveyard);
        Loyal(game, ashiok, "[-5]");
        Assert.Equal((Zone.Battlefield, P0), (In(game, fallen), game.State.Object(fallen).Controller));
        var foes = new[] { Foe(game), Foe(game) };
        var trinket = Put(game, Trinket, P1);
        Loyal(game, ashiok, "[-11]", with: 12);
        Next(game, P1);
        Assert.All(foes, x => Assert.Equal(P0, game.State.Object(x).Controller));
        Assert.Equal(P1, game.State.Object(trinket).Controller);
    }

    [Fact]
    public void Ob_Nixilis_of_the_Black_Oath_drains_deals_and_leaves_an_emblem()
    {
        var game = Start(new Do("Big"));
        var nixilis = Cast(game, "Ob Nixilis of the Black Oath");
        Loyal(game, nixilis, "[+2]");
        Assert.Equal((21, 19, 5), (Life(game), Life(game, P1), Loyalty(game, nixilis)));
        Loyal(game, nixilis, "[-2]");
        var demon = Assert.Single(Tokens(game)).Id;
        Assert.Equal((19, "5/5", true, "Demon"), (Life(game), PT(game, demon), Has(game, demon, "Flying"), Now(game, demon).Subtypes.Single()));
        Loyal(game, nixilis, "[-8]", with: 8);
        Assert.Equal(Zone.Graveyard, In(game, nixilis));
        var big = Mine(game, 3, 3, "Big");
        Count(game, big, "+1/+1", 1);
        Use(game, Emblem(game));
        Assert.Equal((Zone.Graveyard, 23, 4), (In(game, big), Life(game), Hand(game)));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, -10)]
    public void Serra_the_Benevolent_keeps_you_at_one_with_a_creature(bool creature, int life)
    {
        var game = Start();
        var serra = Cast(game, "Serra the Benevolent");
        var ground = Mine(game);
        Loyal(game, serra, "[-3]");
        var angel = Assert.Single(Tokens(game)).Id;
        Assert.Equal(("4/4", true, true), (PT(game, angel), Has(game, angel, "Flying"), Has(game, angel, "Vigilance")));
        Loyal(game, serra, "[+2]");
        Assert.Equal(("5/5", "2/2"), (PT(game, angel), PT(game, ground)));
        Next(game, P1);
        Assert.Equal("4/4", PT(game, angel));
        Loyal(game, serra, "[-6]", with: 6);
        Emblem(game);
        var foe = Foe(game);
        if (!creature) { Dies(game, ground); Dies(game, angel); }
        Hit(game, foe, P0, 5);
        Assert.Equal(15, Life(game));
        Hit(game, foe, P0, 25);
        Assert.Equal((life, !creature), (Life(game), game.P0().Lost));
        if (!creature) return;
        Hit(game, foe, P0, 3);
        Assert.Equal(1, Life(game));
        game.Emit(new LifeChanged(P0, -1, "loss")); Settle(game);
        Assert.True(game.P0().Lost);
    }

    [Fact]
    public void Ajani_Steadfast_strengthens_and_shields_you_and_your_walkers()
    {
        var game = Start(new Do("Mine"));
        var ajani = Cast(game, "Ajani Steadfast");
        var mine = Mine(game); var foe = Foe(game); var other = Put(game, "Serra the Benevolent");
        Count(game, other, "loyalty", 4 - Loyalty(game, other));
        Loyal(game, ajani, "[+1]");
        Assert.Equal(("3/3", true, true, true), (PT(game, mine), Has(game, mine, "FirstStrike"), Has(game, mine, "Vigilance"), Has(game, mine, "Lifelink")));
        Loyal(game, ajani, "[-2]");
        Assert.Equal(("3/3", false, 0, 5, 3), (PT(game, mine), Has(game, mine, "Lifelink"), Counters(game, foe), Loyalty(game, other), Loyalty(game, ajani)));
        Loyal(game, ajani, "[-7]", with: 8);
        Emblem(game);
        Hit(game, foe, P0, 5); Hit(game, foe, P0, 1);
        Assert.Equal(18, Life(game));
        Hit(game, mine, P0, 5);
        Assert.Equal(17, Life(game));
        Hit(game, foe, other, 4);
        Assert.Equal(4, Loyalty(game, other));
        Hit(game, foe, P1, 5);
        Assert.Equal(15, Life(game, P1));
        Hit(game, foe, mine, 3);
        Assert.Equal(Zone.Graveyard, In(game, mine));
    }

    [Theory]
    [InlineData(0, "5/5")]
    [InlineData(1, "1/1")]
    public void Liliana_of_the_Dark_Realms_counts_swamps_and_enriches_them(int choice, string size)
    {
        var game = Start(new Picks(choice, "Theirs|Bayou"));
        var liliana = Cast(game, "Liliana of the Dark Realms");
        var found = Put(game, "Bayou", P0, Zone.Library);
        Loyal(game, liliana, "[+1]");
        Assert.Equal((Zone.Hand, 4), (In(game, found), Loyalty(game, liliana)));
        var foe = Foe(game, 3, 3);
        Put(game, "Bayou"); Put(game, "Swamp"); Put(game, "Swamp", P1);
        Loyal(game, liliana, "[-3]");
        Assert.Equal(size, PT(game, foe));
        Next(game, P1);
        Assert.Equal("3/3", PT(game, foe));
        foreach (var land in game.State.Battlefield.Where(x => x.Card.IsLand).ToList()) game.MoveToZone(land.Id, Zone.Exile);
        Loyal(game, liliana, "[-6]", with: 6);
        var swamp = Put(game, "Swamp");
        game.Emit(new TurnBegan(game.State.Turn + 1, P0)); game.Emit(new StepBegan(Step.Main1, P0));
        Assert.Equal(0, game.P0().Pool.Total);
        var spell = Put(game, Thing("Dark Thing", "{B}{B}{B}{B}", "Artifact"), P0, Zone.Hand);
        Take(game, spell); Settle(game);
        Assert.Equal((Zone.Battlefield, true), (In(game, spell), Tapped(game, swamp)));
        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == spell);
    }

    [Fact]
    public void Koth_of_the_Hammer_wakes_counts_and_arms_mountains()
    {
        var game = Start(new Do("Mountain|P1"));
        var koth = Cast(game, "Koth of the Hammer");
        var mountain = Put(game, "Mountain");
        game.Emit(new Tapped(mountain));
        Loyal(game, koth, "[+1]");
        Assert.Equal(("4/4", false, true, Color.Red), (PT(game, mountain), Tapped(game, mountain), Now(game, mountain).Types.Contains("Land"), Now(game, mountain).Colors.Single()));
        Next(game, P1);
        Assert.False(Now(game, mountain).IsCreature);
        Put(game, "Taiga"); Put(game, "Forest"); Put(game, "Mountain", P1);
        Next(game, P0);
        var red = game.P0().Pool.Colored.GetValueOrDefault(Color.Red);
        Loyal(game, koth, "[-2]");
        Assert.Equal(red + 2, game.P0().Pool.Colored[Color.Red]);
        Loyal(game, koth, "[-5]", with: 5);
        Emblem(game);
        var late = Put(game, "Mountain");
        Use(game, late, "damage");
        Assert.Equal((19, true), (Life(game, P1), Tapped(game, late)));
        Assert.DoesNotContain(Abilities(game, game.Find("Forest", Zone.Battlefield).Id), x => x.Text.Contains("damage"));
    }

    [Fact]
    public void Garruk_Cursed_Huntsman_feeds_on_wolves()
    {
        var game = Start(new Do("Theirs"));
        var garruk = Cast(game, "Garruk, Cursed Huntsman");
        var other = Put(game, "Garruk, Unleashed"); Count(game, other, "loyalty", 4 - Loyalty(game, other));
        Loyal(game, garruk, "[0]");
        var wolves = Tokens(game);
        Assert.Equal((2, "2/2"), (wolves.Count, PT(game, wolves[0].Id)));
        Assert.Equal([Color.Black, Color.Green], Now(game, wolves[0].Id).Colors.Order());
        Dies(game, wolves[0].Id);
        Assert.Equal((6, 5), (Loyalty(game, garruk), Loyalty(game, other)));
        var foe = Foe(game);
        Loyal(game, garruk, "[-3]");
        Assert.Equal((Zone.Graveyard, 1, 3), (In(game, foe), Hand(game), Loyalty(game, garruk)));
        Loyal(game, garruk, "[-6]", with: 6);
        Emblem(game);
        foe = Foe(game);
        Assert.Equal(("5/5", true, "2/2"), (PT(game, wolves[1].Id), Has(game, wolves[1].Id, "Trample"), PT(game, foe)));
    }

    [Fact]
    public void Tezzeret_the_Schemer_makes_cells_and_wakes_artifacts_for_good()
    {
        var game = Start(new Do("Theirs|Trinket"));
        var tezzeret = Cast(game, "Tezzeret the Schemer");
        Loyal(game, tezzeret, "[+1]");
        Assert.Equal((1, 0), (On(game, "Etherium Cell"), Now(game, Tokens(game)[0].Id).Colors.Count));
        var trinket = Put(game, Trinket, P0);
        var foe = Foe(game, 3, 3);
        Loyal(game, tezzeret, "[-2]");
        Assert.Equal("5/1", PT(game, foe));
        Loyal(game, tezzeret, "[-7]", with: 7);
        Emblem(game);
        Assert.False(Now(game, trinket).IsCreature);
        Begin(game, Step.BeginCombat);
        Assert.Equal(("5/5", true), (PT(game, trinket), Now(game, trinket).IsCreature && Now(game, trinket).Types.Contains("Artifact")));
        Next(game, P1, Step.BeginCombat);
        Next(game, P1);
        Assert.Equal(("5/5", 1), (PT(game, trinket), game.State.Battlefield.Count(x => x.Controller == P0 && Now(game, x.Id).IsCreature)));
        foreach (var cell in game.State.Battlefield.Where(x => x.Controller == P0 && x.Card.Name != "Etherium Cell").ToList()) game.MoveToZone(cell.Id, Zone.Exile);
        var bolt = Put(game, "Lightning Bolt", P0, Zone.Hand);
        game.Emit(new StepBegan(Step.Main1, P1));
        Take(game, bolt); Settle(game);
        Assert.Equal(0, On(game, "Etherium Cell"));
    }

    [Fact]
    public void Ajani_Adversary_of_Tyrants_grows_two_returns_the_cheap_and_leaves_cats()
    {
        var game = Start(new Do("One|Two|Cheap|Dear"));
        var ajani = Cast(game, "Ajani, Adversary of Tyrants");
        var one = Mine(game, name: "One"); var two = Mine(game, name: "Two"); var three = Mine(game, name: "Three");
        Loyal(game, ajani, "[+1]");
        Assert.Equal((1, 1, 0), (Counters(game, one), Counters(game, two), Counters(game, three)));
        var dear = Put(game, Creature("Dear", cost: "{2}{W}"), P0, Zone.Graveyard);
        Assert.False(Offers(game, ajani, "[-2]"));
        var cheap = Put(game, Creature("Cheap", cost: "{1}{W}"), P0, Zone.Graveyard);
        Loyal(game, ajani, "[-2]");
        Assert.Equal("Battlefield,Graveyard", Zones(game, cheap, dear));
        Loyal(game, ajani, "[-7]", with: 7);
        Emblem(game);
        Next(game, P1, Step.End);
        Assert.Empty(Tokens(game));
        Next(game, P0, Step.End);
        Assert.Equal((3, "1/1", true, "Cat"), (Tokens(game).Count, PT(game, Tokens(game)[0].Id), Has(game, Tokens(game)[0].Id, "Lifelink"), Now(game, Tokens(game)[0].Id).Subtypes.Single()));
    }

    [Fact]
    public void Chandra_Awakened_Inferno_cannot_be_countered_and_curses_with_an_emblem()
    {
        var game = Start();
        var chandra = Cast(game, "Chandra, Awakened Inferno", settle: false);
        Cast(game, "Counterspell", P1);
        Assert.Equal((Zone.Battlefield, 6), (In(game, chandra), Loyalty(game, chandra)));
        Loyal(game, chandra, "[+2]");
        Emblem(game, P1);
        Loyal(game, chandra, "[+2]");
        Assert.Equal(2, game.State.Emblems.Count());
        Next(game, P0, Step.Upkeep);
        Assert.Equal(20, Life(game, P1));
        Next(game, P1, Step.Upkeep);
        Assert.Equal((18, 20), (Life(game, P1), Life(game)));
    }

    [Fact]
    public void Chandra_Awakened_Inferno_burns_all_but_elementals_and_exiles_what_she_burns()
    {
        var game = Start(new Do("Theirs|Serra the Benevolent", number: 2));
        var chandra = Cast(game, "Chandra, Awakened Inferno");
        var mine = Mine(game, 3, 3); var elemental = Put(game, Creature("Fire", type: "Elemental"), P1); var big = Foe(game, 4, 4, "Sturdy");
        Loyal(game, chandra, "[-3]");
        Assert.Equal((Zone.Graveyard, Zone.Battlefield, 0, 3), (In(game, mine), In(game, elemental), game.State.Object(elemental).Damage, game.State.Object(big).Damage));
        var foe = Foe(game, 3, 3);
        Loyal(game, chandra, "[−X]", with: 6);
        Assert.Equal((Zone.Battlefield, 2, 4), (In(game, foe), game.State.Object(foe).Damage, Loyalty(game, chandra)));
        Dies(game, foe);
        Assert.Equal(Zone.Exile, In(game, foe));
        var serra = Put(game, "Serra the Benevolent", P1); Count(game, serra, "loyalty", 2 - Loyalty(game, serra));
        Loyal(game, chandra, "[−X]");
        Assert.Equal((Zone.Exile, 2), (In(game, serra), Loyalty(game, chandra)));
    }

    [Fact]
    public void Ob_Nixilis_Reignited_gives_an_emblem_that_hurts_with_every_draw()
    {
        var game = Start(new Do("Theirs|P1"));
        var nixilis = Cast(game, "Ob Nixilis Reignited");
        Loyal(game, nixilis, "[+1]");
        Assert.Equal((1, 19, 6), (Hand(game), Life(game), Loyalty(game, nixilis)));
        var foe = Foe(game);
        Loyal(game, nixilis, "[-3]");
        Assert.Equal(Zone.Graveyard, In(game, foe));
        Loyal(game, nixilis, "[-8]", with: 8);
        Emblem(game, P1);
        game.Draw(P0, 1); Settle(game);
        game.Draw(P1, 2); Settle(game);
        Assert.Equal((14, 19), (Life(game, P1), Life(game)));
    }

    [Fact]
    public void Professor_Dellian_Fel_turns_life_into_loss()
    {
        var game = Start(new Do("Theirs"));
        var fel = Cast(game, "Professor Dellian Fel");
        Loyal(game, fel, "[+2]");
        Assert.Equal((23, 7), (Life(game), Loyalty(game, fel)));
        Loyal(game, fel, "[0]");
        Assert.Equal((22, 1), (Life(game), Hand(game)));
        var foe = Foe(game);
        Loyal(game, fel, "[-3]");
        Assert.Equal((Zone.Graveyard, 20), (In(game, foe), Life(game, P1)));
        Loyal(game, fel, "[-6]", with: 9);
        Emblem(game);
        Loyal(game, fel, "[+2]");
        Assert.Equal((25, 17), (Life(game), Life(game, P1)));
        Cast(game, "Angel's Mercy", P1);
        Assert.Equal((25, 24), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Huatli_Radiant_Champion_counts_your_creatures(bool yes, int drawn)
    {
        var game = Start(new Do("Mine", yes: yes));
        var huatli = Cast(game, "Huatli, Radiant Champion");
        Loyal(game, huatli, "[+1]");
        Assert.Equal(4, Loyalty(game, huatli));
        var mine = Mine(game); Mine(game, name: "Other"); Foe(game);
        Loyal(game, huatli, "[+1]");
        Assert.Equal(7, Loyalty(game, huatli));
        Loyal(game, huatli, "[-1]");
        Assert.Equal(("4/4", 6), (PT(game, mine), Loyalty(game, huatli)));
        Mine(game, name: "Late");
        Assert.Equal("4/4", PT(game, mine));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, mine));
        Loyal(game, huatli, "[-8]", with: 8);
        Emblem(game);
        Foe(game); Settle(game);
        Assert.Equal(0, Hand(game));
        Mine(game); Settle(game);
        Assert.Equal(drawn, Hand(game));
    }

    [Theory]
    [InlineData(3, 3)]
    [InlineData(2, 2)]
    public void Garruk_Unleashed_gains_loyalty_only_while_outnumbered(int theirs, int loyalty)
    {
        var game = Start(new Do("Mine|Found"));
        var garruk = Cast(game, "Garruk, Unleashed");
        var mine = Mine(game);
        Loyal(game, garruk, "[+1]");
        Assert.Equal(("5/5", true, 5), (PT(game, mine), Has(game, mine, "Trample"), Loyalty(game, garruk)));
        Many(game, Bear, theirs, P1);
        Loyal(game, garruk, "[-2]", with: 4);
        Assert.Equal(("3/3", "Beast", loyalty), (PT(game, Assert.Single(Tokens(game)).Id), Now(game, Tokens(game)[0].Id).Subtypes.Single(), Loyalty(game, garruk)));
        Assert.Equal("2/2", PT(game, mine));
        Loyal(game, garruk, "[-7]", with: 7);
        Emblem(game);
        var found = Put(game, Creature("Found"), P0, Zone.Library);
        Next(game, P1, Step.End);
        Assert.Equal(Zone.Library, In(game, found));
        Next(game, P0, Step.End);
        Assert.Equal(Zone.Battlefield, In(game, found));
    }

    [Theory]
    [InlineData(2, 1)]
    [InlineData(3, 2)]
    public void Tezzeret_Artifice_Master_draws_two_with_three_artifacts(int artifacts, int drawn)
    {
        var game = Start(new Do("Found"));
        var tezzeret = Cast(game, "Tezzeret, Artifice Master");
        Loyal(game, tezzeret, "[+1]");
        var thopter = Assert.Single(Tokens(game)).Id;
        Assert.Equal(("1/1", true, 0, true), (PT(game, thopter), Has(game, thopter, "Flying"), Now(game, thopter).Colors.Count, Now(game, thopter).Types.Contains("Artifact")));
        Many(game, Trinket, artifacts - 1); Many(game, Trinket, 3, P1);
        Loyal(game, tezzeret, "[0]");
        Assert.Equal(drawn, Hand(game));
        Loyal(game, tezzeret, "[-9]", with: 9);
        Emblem(game);
        var found = Put(game, Thing("Found", "{9}", "Enchantment"), P0, Zone.Library);
        Next(game, P1, Step.End);
        Assert.Equal(Zone.Library, In(game, found));
        Next(game, P0, Step.End);
        Assert.Equal(Zone.Battlefield, In(game, found));
    }

    [Theory]
    [InlineData(1, 0, 20, 17)]
    [InlineData(0, 1, 20, 20)]
    [InlineData(0, 0, 20, 17)]
    public void Liliana_Waker_of_the_Dead_empties_hands_or_hurts(int mine, int theirs, int life, int foes)
    {
        var game = Start();
        var liliana = Cast(game, "Liliana, Waker of the Dead");
        Many(game, Junk, mine, zone: Zone.Hand); Many(game, Junk, theirs, P1, Zone.Hand);
        Loyal(game, liliana, "[+1]");
        Assert.Equal((0, 0, life, foes), (Hand(game), Hand(game, P1), Life(game), Life(game, P1)));
    }

    [Fact]
    public void Liliana_Waker_of_the_Dead_withers_by_her_graveyard_and_raises_each_combat()
    {
        var game = Start(new Do("Theirs|Fallen"));
        var liliana = Cast(game, "Liliana, Waker of the Dead");
        var foe = Foe(game, 5, 5);
        Many(game, Junk, 2, zone: Zone.Graveyard); Many(game, Junk, 1, P1, Zone.Graveyard);
        Loyal(game, liliana, "[-3]");
        Assert.Equal("3/3", PT(game, foe));
        Loyal(game, liliana, "[-7]", with: 7);
        Emblem(game);
        var fallen = Put(game, Creature("Fallen"), P1, Zone.Graveyard);
        Next(game, P1, Step.BeginCombat);
        Assert.Equal(Zone.Graveyard, In(game, fallen));
        Next(game, P0, Step.BeginCombat);
        Assert.Equal((Zone.Battlefield, P0, true), (In(game, fallen), game.State.Object(fallen).Controller, Has(game, fallen, "Haste")));
        Next(game, P1);
        Assert.True(Has(game, fallen, "Haste"));
    }

    static ObjectId CastFace(Game game, string name, bool back)
    {
        var id = Put(game, name, P0, Zone.Hand);
        Mana(game);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == id && x.Alternative == Game.BackFaceCast == back), P0);
        Settle(game);
        return id;
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(3, 3)]
    public void Rowan_Scholar_of_Sparks_hurts_more_after_three_draws(int drawn, int damage)
    {
        var game = Start();
        var rowan = CastFace(game, "Rowan, Scholar of Sparks // Will, Scholar of Frost", back: false);
        Assert.Equal(2, Loyalty(game, rowan));
        game.Draw(P0, drawn);
        game.Draw(P1, 3);
        Loyal(game, rowan, "[+1]");
        Assert.Equal((20 - damage, 20, 3), (Life(game, P1), Life(game), Loyalty(game, rowan)));
    }

    [Theory]
    [InlineData(true, 14)]
    [InlineData(false, 17)]
    public void Rowan_Scholar_of_Sparks_cheapens_spells_and_copies_them_for_two(bool pays, int life)
    {
        var game = Start(new Do("P1", yes: pays));
        var rowan = CastFace(game, "Rowan, Scholar of Sparks // Will, Scholar of Frost", back: false);
        var mana = game.P0().Pool.Total;
        Cast(game, "Divination");
        Assert.Equal(mana + 20 - 2, game.P0().Pool.Total);
        Cast(game, "Lightning Bolt");
        Assert.Equal((mana + 40 - 3, 17), (game.P0().Pool.Total, Life(game, P1)));
        Cast(game, Bear);
        Assert.Equal(mana + 60 - 5, game.P0().Pool.Total);
        Loyal(game, rowan, "[-4]", with: 4);
        Emblem(game);
        Next(game, P0);
        mana = game.P0().Pool.Total;
        Cast(game, "Lightning Bolt");
        Assert.Equal((life, mana + 20 - (pays ? 3 : 1)), (Life(game, P1) + 3, game.P0().Pool.Total));
    }

    [Fact]
    public void Will_Scholar_of_Frost_shrinks_draws_and_turns_permanents_into_elementals()
    {
        var game = Start(new Do("Theirs|Mine|Trinket|Taiga"));
        var will = CastFace(game, "Rowan, Scholar of Sparks // Will, Scholar of Frost", back: true);
        Assert.Equal(("Will, Scholar of Frost", 4), (game.State.Object(will).Card.Name, Loyalty(game, will)));
        var mana = game.P0().Pool.Total;
        Cast(game, "Divination");
        Assert.Equal((2, mana + 20 - 2), (Hand(game), game.P0().Pool.Total));
        var foe = Foe(game, 5, 5);
        Count(game, foe, "+1/+1", 1);
        Loyal(game, will, "[+1]");
        Assert.Equal("1/3", PT(game, foe));
        Next(game, P1);
        Assert.Equal("1/3", PT(game, foe));
        Next(game, P0);
        Assert.Equal("6/6", PT(game, foe));
        Loyal(game, will, "[-3]");
        Assert.Equal(4, Hand(game));
        var mine = Mine(game); var trinket = Put(game, Trinket, P1); var land = Put(game, "Taiga", P1);
        var shrines = Many(game, Shrine, 3, P1);
        Loyal(game, will, "[-7]", with: 8);
        Assert.Equal("Exile,Exile,Exile,Exile", Zones(game, foe, mine, trinket, land));
        Assert.All(shrines, x => Assert.Equal(Zone.Battlefield, In(game, x)));
        Assert.Equal((1, 3), (Tokens(game).Count, Tokens(game, P1).Count));
        var elemental = Now(game, Tokens(game)[0].Id);
        Assert.Equal((4, 4, "Elemental", 2), (elemental.Power, elemental.Toughness, elemental.Subtypes.Single(), elemental.Colors.Count));
    }

    [Fact]
    public void Garruk_Apex_Predator_hunts_walkers_and_creatures()
    {
        var game = Start(new Do("Serra the Benevolent|Theirs"));
        var garruk = Cast(game, "Garruk, Apex Predator");
        Assert.DoesNotContain(Abilities(game, garruk), x => x.Text.Contains("destroy another", StringComparison.OrdinalIgnoreCase));
        Loyal(game, garruk, "[+1]", "beast");
        var beast = Assert.Single(Tokens(game)).Id;
        Assert.Equal(("3/3", true, Color.Black), (PT(game, beast), Has(game, beast, "Deathtouch"), Now(game, beast).Colors.Single()));
        var serra = Put(game, "Serra the Benevolent", P1); Count(game, serra, "loyalty", 4 - Loyalty(game, serra));
        Loyal(game, garruk, "[+1]", "planeswalker");
        Assert.Equal((Zone.Graveyard, 7), (In(game, serra), Loyalty(game, garruk)));
        var foe = Foe(game, 1, 6);
        Loyal(game, garruk, "[-3]");
        Assert.Equal((Zone.Graveyard, 26, 4), (In(game, foe), Life(game), Loyalty(game, garruk)));
    }

    [Fact]
    public void Garruk_Apex_Predator_curses_an_opponent_so_attackers_swell()
    {
        var game = Start(new Do("P1"));
        var garruk = Cast(game, "Garruk, Apex Predator");
        Loyal(game, garruk, "[-8]", with: 8);
        Emblem(game, P1);
        var mine = Mine(game); var foe = Foe(game);
        Fight(game, [mine]);
        Assert.Equal(("7/7", true, 13), (PT(game, mine), Has(game, mine, "Trample"), Life(game, P1)));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, mine));
        Fight(game, [foe]);
        Assert.Equal((18, "2/2"), (Life(game), PT(game, foe)));
    }

    [Fact]
    public void Vraska_Swarms_Eminence_grows_the_deathly_and_sends_assassins()
    {
        var game = Start();
        var vraska = Cast(game, "Vraska, Swarm's Eminence");
        Loyal(game, vraska, "[-2]");
        var assassin = Assert.Single(Tokens(game)).Id;
        Assert.Equal(("1/1", true, 3), (PT(game, assassin), Has(game, assassin, "Deathtouch"), Loyalty(game, vraska)));
        var plain = Mine(game); var foe = Foe(game, 1, 9);
        Hit(game, assassin, P1, 1); Hit(game, plain, P1, 2); Hit(game, assassin, foe, 1);
        Assert.Equal((1, 0, Zone.Graveyard), (Counters(game, assassin), Counters(game, plain), In(game, foe)));
        var serra = Put(game, "Serra the Benevolent", P1); Count(game, serra, "loyalty", 9 - Loyalty(game, serra));
        Hit(game, assassin, serra, 1);
        Assert.Equal((2, Zone.Graveyard), (Counters(game, assassin), In(game, serra)));
        var theirs = Put(game, "Typhoid Rats", P1);
        Hit(game, theirs, P0, 1);
        Assert.Equal(0, Counters(game, theirs));
    }

    [Fact]
    public void Ashiok_Nightmare_Muse_haunts_bounces_and_casts_from_exile()
    {
        var game = Start(new Do("Trinket|Bait|Lost Bear|P1"), new Do("Bait"));
        var ashiok = Cast(game, "Ashiok, Nightmare Muse");
        Loyal(game, ashiok, "[+1]");
        var nightmare = Assert.Single(Tokens(game)).Id;
        Assert.Equal(("2/3", 2, 6), (PT(game, nightmare), Now(game, nightmare).Colors.Count, Loyalty(game, ashiok)));
        Ready(game);
        Fight(game, [nightmare]);
        Assert.Equal((38, 2, 40), (Library(game, P1), game.P1().Exile.Count, Library(game)));
        Next(game, P1);
        game.Untap(nightmare);
        var foe = Foe(game);
        Fight(game, [foe], (nightmare, foe));
        Assert.Equal(36, Library(game, P1));
        var trinket = Put(game, Trinket, P1); var bait = Put(game, Creature("Bait"), P1, Zone.Hand);
        Loyal(game, ashiok, "[-3]");
        Assert.Equal("Hand,Exile", Zones(game, trinket, bait));
        ObjectId[] lost = [bait, Put(game, Creature("Lost Bear"), P1, Zone.Exile), Put(game, "Lightning Bolt", P1, Zone.Exile), Put(game, Creature("Lost Bear"), P1, Zone.Exile)];
        var own = Put(game, Creature("Lost Bear"), P0, Zone.Exile);
        foreach (var held in game.State.Battlefield.Where(x => x.Card.IsLand).ToList()) game.MoveToZone(held.Id, Zone.Hand);
        Next(game, P0);
        Assert.Equal(0, game.P0().Pool.Total);
        Loyal(game, ashiok, "[-7]", with: 7);
        Assert.Equal((3, Zone.Exile), (lost.Count(x => In(game, x) != Zone.Exile), In(game, own)));
        Assert.All(lost.Where(x => In(game, x) == Zone.Battlefield), x => Assert.Equal(P0, game.State.Object(x).Controller));
    }

    [Fact]
    public void Ajani_Resolute_thrives_on_life()
    {
        var game = Start();
        var ajani = Cast(game, "Ajani Resolute");
        Loyal(game, ajani, "[0]");
        Assert.Equal((21, 3), (Life(game), Loyalty(game, ajani)));
        Cast(game, "Angel's Mercy"); Cast(game, "Angel's Mercy", P1);
        Assert.Equal((28, 4), (Life(game), Loyalty(game, ajani)));
        Loyal(game, ajani, "[-4]", with: 5);
        var cat = Assert.Single(Tokens(game));
        Assert.Equal(("Ajani's Pridemate", "2/2", 1), (cat.Card.Name, PT(game, cat.Id), Loyalty(game, ajani)));
        Loyal(game, ajani, "[0]");
        Assert.Equal(("3/3", 2), (PT(game, cat.Id), Loyalty(game, ajani)));
        Loyal(game, ajani, "[-10]", with: 10);
        Emblem(game);
        Assert.Equal(("5/5", "2/2"), (PT(game, cat.Id), PT(game, Foe(game))));
    }

    [Fact]
    public void Huatli_Dinosaur_Knight_leads_dinosaurs()
    {
        var game = Start(new Do("Rex|Theirs"));
        var huatli = Cast(game, "Huatli, Dinosaur Knight");
        var foe = Foe(game, 1, 9); Mine(game);
        Assert.DoesNotContain(Abilities(game, huatli), x => x.Text.StartsWith("[-3]"));
        var rex = Mine(game, 2, 2, "Rex", "Dinosaur");
        Loyal(game, huatli, "[+2]");
        Assert.Equal((2, 6), (Counters(game, rex), Loyalty(game, huatli)));
        Loyal(game, huatli, "[-3]");
        Assert.Equal((4, 0, 3), (game.State.Object(foe).Damage, game.State.Object(rex).Damage, Loyalty(game, huatli)));
        Loyal(game, huatli, "[-7]", with: 7);
        Assert.Equal(("8/8", "2/2"), (PT(game, rex), PT(game, game.Find("Mine").Id)));
        Next(game, P1);
        Assert.Equal("4/4", PT(game, rex));
    }

    [Fact]
    public void Koth_Fire_of_Resistance_counts_mountains()
    {
        var game = Start(new Do("Theirs|P1"));
        var koth = Cast(game, "Koth, Fire of Resistance");
        Put(game, "Taiga", P0, Zone.Library);
        var basic = Put(game, "Mountain", P0, Zone.Library);
        Loyal(game, koth, "[+2]");
        Assert.Equal((Zone.Hand, 1, 6), (In(game, basic), Hand(game), Loyalty(game, koth)));
        var foe = Foe(game, 9, 9);
        Put(game, "Mountain"); Put(game, "Taiga"); Put(game, "Forest"); Put(game, "Mountain", P1);
        Loyal(game, koth, "[-3]");
        Assert.Equal(2, game.State.Object(foe).Damage);
        Dies(game, foe);
        Loyal(game, koth, "[-7]", with: 7);
        Emblem(game);
        Enter(game, "Mountain", P1); Enter(game, "Forest");
        Assert.Equal(20, Life(game, P1));
        Land(game, "Mountain");
        Assert.Equal(16, Life(game, P1));
    }

    [Fact]
    public void Chandra_Flames_Fury_burns_creature_and_controller()
    {
        var game = Start(new Do("Theirs|P1"));
        var chandra = Cast(game, "Chandra, Flame's Fury");
        Loyal(game, chandra, "[+1]");
        Assert.Equal((18, 5), (Life(game, P1), Loyalty(game, chandra)));
        var foe = Foe(game, 1, 9);
        Loyal(game, chandra, "[-2]");
        Assert.Equal((16, 20, 4), (Life(game, P1), Life(game), game.State.Object(foe).Damage));
        var mine = Mine(game);
        Loyal(game, chandra, "[-8]", with: 8);
        Assert.Equal((6, Zone.Graveyard, Zone.Battlefield), (Life(game, P1), In(game, foe), In(game, mine)));
    }

    [Theory]
    [InlineData("Theirs", 20, 18)]
    [InlineData("Mine", 18, 20)]
    public void Chandra_Flames_Fury_burns_the_controller_of_the_creature_chosen(string target, int mine, int theirs)
    {
        var game = Start(new Do(target));
        var chandra = Cast(game, "Chandra, Flame's Fury");
        Foe(game); Mine(game);
        Loyal(game, chandra, "[-2]");
        Assert.Equal((mine, theirs, 1), (Life(game), Life(game, P1), game.State.Battlefield.Count(x => Now(game, x.Id).IsCreature)));
    }

    [Fact]
    public void Sarkhan_Dragonsoul_sears_the_other_side_and_calls_dragons()
    {
        var game = Start(new Do("P1|Dragon A|Dragon B"));
        var sarkhan = Cast(game, "Sarkhan, Dragonsoul");
        var foe = Foe(game); var mine = Mine(game);
        Loyal(game, sarkhan, "[+2]");
        Assert.Equal((19, 1, 0, 20, 7), (Life(game, P1), game.State.Object(foe).Damage, game.State.Object(mine).Damage, Life(game), Loyalty(game, sarkhan)));
        Loyal(game, sarkhan, "[-3]");
        Assert.Equal(15, Life(game, P1));
        var dragons = new[] { Put(game, Creature("Dragon A", type: "Dragon"), P0, Zone.Library), Put(game, Creature("Dragon B", type: "Dragon"), P0, Zone.Library), Put(game, Bear, P0, Zone.Library) };
        Loyal(game, sarkhan, "[-9]", with: 9);
        Assert.Equal("Battlefield,Battlefield,Library", Zones(game, dragons));
    }

    [Fact]
    public void Chandra_Bold_Pyromancer_makes_mana_and_scorches_a_side()
    {
        var game = Start(new Do("P1|Theirs"));
        var chandra = Cast(game, "Chandra, Bold Pyromancer");
        var red = game.P0().Pool.Colored[Color.Red];
        Loyal(game, chandra, "[+1]");
        Assert.Equal((18, red + 2, 6), (Life(game, P1), game.P0().Pool.Colored[Color.Red], Loyalty(game, chandra)));
        var foe = Foe(game, 3, 4); var mine = Mine(game);
        Loyal(game, chandra, "[-3]");
        Assert.Equal((3, 18), (game.State.Object(foe).Damage, Life(game, P1)));
        var serra = Put(game, "Serra the Benevolent", P1); Count(game, serra, "loyalty", 11 - Loyalty(game, serra));
        Loyal(game, chandra, "[-7]", with: 8);
        Assert.Equal((8, Zone.Graveyard, 1, Zone.Battlefield, 1), (Life(game, P1), In(game, foe), Loyalty(game, serra), In(game, mine), Loyalty(game, chandra)));
    }

    [Fact]
    public void Chandra_the_Firebrand_copies_the_next_spell_and_burns_six()
    {
        var game = Start(new Do("P1|Theirs"));
        var chandra = Cast(game, "Chandra, the Firebrand");
        Loyal(game, chandra, "[+1]");
        Assert.Equal((19, 4), (Life(game, P1), Loyalty(game, chandra)));
        Loyal(game, chandra, "[-2]");
        Cast(game, Bear);
        Assert.Equal(1, On(game, "Test Bear"));
        Cast(game, "Lightning Bolt");
        Assert.Equal(13, Life(game, P1));
        Cast(game, "Lightning Bolt");
        Assert.Equal(10, Life(game, P1));
        Loyal(game, chandra, "[-2]", with: 4);
        Next(game, P0);
        Cast(game, "Lightning Bolt");
        Assert.Equal(7, Life(game, P1));
        var foes = Enumerable.Range(0, 6).Select(_ => Foe(game, 1, 7)).ToList();
        Loyal(game, chandra, "[-6]", with: 6);
        Assert.Equal((1, 5), (Life(game, P1), foes.Count(x => game.State.Object(x).Damage == 6)));
    }

    [Fact]
    public void Elspeth_Tirel_sweeps_all_but_lands_and_tokens()
    {
        var game = Start();
        var elspeth = Cast(game, "Elspeth Tirel");
        Loyal(game, elspeth, "[-2]");
        Assert.Equal((3, "1/1", 2), (Tokens(game).Count, PT(game, Tokens(game)[0].Id), Loyalty(game, elspeth)));
        var mine = Mine(game); var foe = Foe(game); var shrine = Put(game, Shrine, P1); var land = Put(game, "Taiga", P1); var ajani = Put(game, "Ajani Steadfast");
        Count(game, ajani, "loyalty", 4 - Loyalty(game, ajani));
        Loyal(game, elspeth, "[+2]");
        Assert.Equal((24, 4), (Life(game), Loyalty(game, elspeth)));
        Loyal(game, elspeth, "[-5]", with: 6);
        Assert.Equal("Graveyard,Graveyard,Graveyard,Graveyard,Battlefield,Battlefield", Zones(game, mine, foe, shrine, ajani, land, elspeth));
        Assert.Equal((3, 1), (Tokens(game).Count, Loyalty(game, elspeth)));
    }

    [Fact]
    public void Elspeth_Suns_Champion_fells_the_strong()
    {
        var game = Start();
        var elspeth = Cast(game, "Elspeth, Sun's Champion");
        Loyal(game, elspeth, "[+1]");
        Assert.Equal((3, 5), (Tokens(game).Count, Loyalty(game, elspeth)));
        var mine = Mine(game, 4, 4); var foe = Foe(game, 3, 9); var grown = Foe(game, 3, 3);
        Count(game, grown, "+1/+1", 1);
        Loyal(game, elspeth, "[-3]");
        Assert.Equal("Graveyard,Battlefield,Graveyard", Zones(game, mine, foe, grown));
        Loyal(game, elspeth, "[-7]", with: 7);
        Emblem(game);
        var soldier = Tokens(game)[0].Id;
        Assert.Equal(("3/3", true, "3/9"), (PT(game, soldier), Has(game, soldier, "Flying"), PT(game, foe)));
    }

    [Theory]
    [InlineData("Test Bear")]
    [InlineData("Forest")]
    [InlineData("Junk")]
    public void Vivien_Reid_finds_and_downs_a_flyer(string wanted)
    {
        var game = Start(new Do(wanted + "|Bird"));
        var vivien = Cast(game, "Vivien Reid");
        var card = Top(game, wanted == "Junk" ? Junk : wanted == "Forest" ? Named("Forest") : Bear);
        Top(game, Trinket); Top(game, Trinket); Top(game, Shrine);
        Loyal(game, vivien, "[+1]");
        Assert.Equal((wanted == "Junk" ? Zone.Library : Zone.Hand, 6), (In(game, card), Loyalty(game, vivien)));
        Assert.Equal(["Shrine", "Trinket", "Trinket"], game.P0().Library.TakeLast(wanted == "Junk" ? 4 : 3).Select(x => game.State.Object(x).Card.Name).Where(x => x != "Junk").Order());
        Foe(game);
        Assert.False(Offers(game, vivien, "[-3]"));
        var bird = Put(game, "Serra Angel", P1);
        Loyal(game, vivien, "[-3]", with: 9);
        Assert.Equal(Zone.Graveyard, In(game, bird));
        var shrine = Put(game, Shrine, P1);
        Loyal(game, vivien, "[-3]");
        Assert.Equal(Zone.Graveyard, In(game, shrine));
        var mine = Mine(game);
        Loyal(game, vivien, "[-8]", with: 8);
        Emblem(game);
        Assert.True(PT(game, mine) == "4/4" && Has(game, mine, "Vigilance") && Has(game, mine, "Trample") && Has(game, mine, "Indestructible"));
    }

    [Theory]
    [InlineData("One", 3, 0, 0)]
    [InlineData("One|Two", 2, 1, 0)]
    [InlineData("One|Two|Three", 1, 1, 1)]
    public void Ajani_Mentor_of_Heroes_distributes_three_counters(string targets, int one, int two, int three)
    {
        var game = Start(new Do(targets));
        var ajani = Cast(game, "Ajani, Mentor of Heroes");
        ObjectId[] mine = [Mine(game, name: "One"), Mine(game, name: "Two"), Mine(game, name: "Three")];
        Loyal(game, ajani, "[+1]", "distribute");
        var counters = mine.Select(x => Counters(game, x)).ToArray();
        Assert.Equal([one, two, three], counters.OrderDescending());
        Assert.Equal((3, 5), (counters.Sum(), Loyalty(game, ajani)));
    }

    [Theory]
    [InlineData("Creature", true)]
    [InlineData("Planeswalker", true)]
    [InlineData("Enchantment", false)]
    public void Ajani_Mentor_of_Heroes_looks_for_a_hero_and_gains_a_hundred(string type, bool taken)
    {
        var game = Start(new Do("Found"));
        var ajani = Cast(game, "Ajani, Mentor of Heroes");
        var found = Top(game, Thing("Found", "{1}", type));
        Top(game, Junk); Top(game, Junk); Top(game, Junk);
        Loyal(game, ajani, "[+1]", "look");
        Assert.Equal((taken ? Zone.Hand : Zone.Library, taken ? 1 : 0), (In(game, found), Hand(game)));
        Assert.Equal(3, game.P0().Library.TakeLast(4).Count(x => game.State.Object(x).Card.Name == "Junk"));
        Loyal(game, ajani, "[-8]", with: 8);
        Assert.Equal(120, Life(game));
    }

    [Fact]
    public void Oko_cooks()
    {
        var game = Start(new Do("Theirs"));
        var oko = Cast(game, "Oko, Thief of Crowns");
        Loyal(game, oko, "[+2]");
        Use(game, game.Find("Food").Id);
        Assert.Equal((23, 0, 6), (Life(game), Tokens(game).Count, Loyalty(game, oko)));
    }

    [Fact]
    public void Oko_makes_elks_for_good()
    {
        var game = Start(new Do("Serra Angel|Ornithopter"));
        var oko = Cast(game, "Oko, Thief of Crowns");
        var angel = Put(game, "Serra Angel", P1);
        Count(game, angel, "+1/+1", 1);
        Loyal(game, oko, "[+1]");
        Next(game, P1);
        var elk = Now(game, angel);
        Assert.Equal((4, 4, "Elk", Color.Green, false, 5), (elk.Power, elk.Toughness, elk.Subtypes.Single(), elk.Colors.Single(), Has(game, angel, "Flying"), Loyalty(game, oko)));
        Dies(game, angel);
        var thopter = Put(game, "Ornithopter", P1);
        Loyal(game, oko, "[+1]");
        Assert.Equal(("3/3", "Creature", false), (PT(game, thopter), string.Join(",", Now(game, thopter).Types), Has(game, thopter, "Flying")));
    }

    [Theory]
    [InlineData(3, true)]
    [InlineData(4, false)]
    public void Oko_exchanges_control_for_a_creature_of_power_three_or_less(int power, bool offered)
    {
        var game = Start(new Do("Trinket|Theirs"));
        var oko = Cast(game, "Oko, Thief of Crowns");
        var trinket = Put(game, Trinket, P0);
        var foe = Foe(game, power, 3);
        Count(game, oko, "loyalty", 2);
        Assert.Equal(offered, Offers(game, oko, "[-5]"));
        if (!offered) return;
        Loyal(game, oko, "[-5]");
        Count(game, foe, "+1/+1", 3);
        Next(game, P1);
        Assert.Equal((P1, P0, 1), (game.State.Object(trinket).Controller, game.State.Object(foe).Controller, Loyalty(game, oko)));
    }

    [Fact]
    public void Teferi_Timebender_untaps_draws_and_takes_another_turn()
    {
        var game = Start(new Do("Mine"));
        var teferi = Cast(game, "Teferi, Timebender");
        var mine = Mine(game);
        game.Emit(new Tapped(mine));
        Loyal(game, teferi, "[+2]");
        Assert.Equal((false, 7), (Tapped(game, mine), Loyalty(game, teferi)));
        Loyal(game, teferi, "[-3]");
        Assert.Equal((22, 2, 4), (Life(game), Hand(game), Loyalty(game, teferi)));
        Assert.Empty(game.ExtraTurns);
        Loyal(game, teferi, "[-9]", with: 9);
        Assert.Equal([P0], game.ExtraTurns);
    }

    [Fact]
    public void Freyalise_breeds_elves_and_draws_for_the_green()
    {
        var game = Start(new Do("Trinket"));
        var freyalise = Cast(game, "Freyalise, Llanowar's Fury");
        Loyal(game, freyalise, "[+2]");
        var elf = Assert.Single(Tokens(game)).Id;
        Assert.Equal(("1/1", Color.Green, 5), (PT(game, elf), Now(game, elf).Colors.Single(), Loyalty(game, freyalise)));
        Assert.Equal(["Druid", "Elf"], Now(game, elf).Subtypes.Order());
        var trinket = Put(game, Trinket, P1);
        Loyal(game, freyalise, "[-2]");
        Assert.Equal(Zone.Graveyard, In(game, trinket));
        Mine(game); Put(game, Creature("Red", cost: "{R}"), P0); Foe(game);
        Loyal(game, freyalise, "[-6]", with: 6);
        Assert.Equal(2, Hand(game));
        game.Emit(new TurnBegan(game.State.Turn + 1, P0)); game.Emit(new StepBegan(Step.Main1, P0)); Ready(game);
        var spell = Put(game, Shrine, P0, Zone.Hand);
        Take(game, spell); Settle(game);
        Assert.Equal((Zone.Battlefield, true), (In(game, spell), Tapped(game, elf)));
    }

    [Fact]
    public void Vraska_Regal_Gorgon_grows_an_army_by_the_dead()
    {
        var game = Start(new Do("Mine|Theirs"));
        var vraska = Cast(game, "Vraska, Regal Gorgon");
        var mine = Mine(game);
        Loyal(game, vraska, "[+2]");
        Assert.Equal((1, true, 7), (Counters(game, mine), Has(game, mine, "Menace"), Loyalty(game, vraska)));
        Next(game, P1);
        Assert.False(Has(game, mine, "Menace"));
        Loyal(game, vraska, "[-3]");
        Assert.Equal(Zone.Graveyard, In(game, mine));
        Many(game, Bear, 2, zone: Zone.Graveyard); Many(game, Junk, 2, zone: Zone.Graveyard); Many(game, Bear, 2, P1, Zone.Graveyard);
        var foe = Foe(game); var a = Mine(game); var b = Mine(game);
        Loyal(game, vraska, "[-10]", with: 11);
        Assert.Equal((3, 3, 0, 1), (Counters(game, a), Counters(game, b), Counters(game, foe), Loyalty(game, vraska)));
    }

    /// <summary>Counts how often targets are asked for, and answers as <see cref="Picks"/>.</summary>
    sealed class Counting(IDecisionMaker inner) : IDecisionMaker
    {
        public int Targets;

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseTargets) Targets++;
            return inner.Decide(state, decision);
        }
    }

    [Theory]
    [InlineData("Shorecrasher Elemental", 0, "4/2")]
    [InlineData("Shorecrasher Elemental", 1, "2/4")]
    [InlineData("Brightling", 0, "4/2")]
    [InlineData("Endling", 1, "2/4")]
    public void One_or_the_other_change_of_power_and_toughness_is_chosen(string name, int choice, string size)
    {
        var game = Start(new Picks(choice));
        var shaper = Enter(game, name);
        Use(game, shaper, "+1/-1 or -1/+1");
        Assert.Equal(size, PT(game, shaper));
        Next(game, P1);
        Assert.Equal("3/3", PT(game, shaper));
    }

    [Theory]
    [InlineData(0, "7/3")]
    [InlineData(1, "3/7")]
    public void Shaper_Parasite_has_one_target_for_either_change(int choice, string size)
    {
        var agent = new Counting(new Picks(choice, "Theirs"));
        var game = Start(agent);
        var foe = Foe(game, 5, 5); Foe(game, 5, 5, "Other");
        var parasite = Put(game, "Shaper Parasite");
        game.Emit(new TurnedFace(parasite, FaceDown: true));
        Mana(game); game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<TurnFaceUp>().Single(), P0); Settle(game);
        Assert.Equal((size, 1), (PT(game, foe), agent.Targets));
    }

    [Theory]
    [InlineData(true, Zone.Exile)]
    [InlineData(false, Zone.Graveyard)]
    public void The_War_Doctor_exiles_what_its_damage_kills_and_nothing_else(bool shot, Zone zone)
    {
        var game = Start(new Do("Theirs"));
        var doctor = Enter(game, "The War Doctor");
        Count(game, doctor, "time", 2 - Counters(game, doctor, "time"));
        var foe = Foe(game, 3, 3);
        if (!shot) Hit(game, doctor, foe, 3);
        else
        {
            Fight(game, [doctor]);
            Assert.Equal((2, Zone.Battlefield), (game.State.Object(foe).Damage, In(game, foe)));
            Dies(game, foe);
        }
        Assert.Equal(zone, In(game, foe));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Teferi_Temporal_Archmages_emblem_opens_loyalty_abilities_on_their_turn(bool emblem)
    {
        var game = Start();
        var teferi = Put(game, "Teferi, Temporal Archmage");
        if (emblem) Loyal(game, teferi, "[-10]", with: 11);
        else Count(game, teferi, "loyalty", 1 - Loyalty(game, teferi));
        Next(game, P1, Step.Upkeep);
        Assert.Equal(emblem, Abilities(game, teferi).Count > 0);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Wrenn_and_Realmbreakers_emblem_opens_the_graveyard(bool emblem)
    {
        var game = Start();
        var wrenn = Put(game, "Wrenn and Realmbreaker");
        if (emblem) Loyal(game, wrenn, "[-7]", with: 8);
        else Next(game, P0);
        var bear = Put(game, Bear, P0, Zone.Graveyard); var land = Put(game, "Taiga", P0, Zone.Graveyard); var shock = Put(game, "Shock", P0, Zone.Graveyard);
        Assert.Equal((emblem, emblem, false), (CanCast(game, bear), CanCast(game, land), CanCast(game, shock)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Tamiyo_Field_Researchers_emblem_makes_spells_free(bool emblem)
    {
        var game = Start();
        var tamiyo = Put(game, "Tamiyo, Field Researcher");
        if (emblem) Loyal(game, tamiyo, "[-7]", with: 8);
        Next(game, P0);
        var junk = Put(game, Junk, P0, Zone.Hand);
        game.Emit(new PriorityGiven(P0));
        Assert.Equal((0, emblem), (game.P0().Pool.Total, game.LegalActions(P0).Any(x => x is CastSpell cast && cast.Card == junk)));
    }
}
