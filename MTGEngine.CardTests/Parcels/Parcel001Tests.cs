namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of abilities whose cost is a land returned, a card discarded, the card itself given up and the like.</summary>
public sealed class Parcel001Tests : CardPlay
{
    /// <summary>Empties the pool and puts just this mana in it.</summary>
    static void Pool(Game game, string mana, PlayerId? of = null)
    {
        var who = of ?? P0;
        game.Emit(new PoolEmptied(who));
        foreach (var symbol in Symbols(mana).Where(x => x != "T"))
            if (int.TryParse(symbol, out var generic))
                game.Emit(new ManaAdded(who, null, generic));
            else
                game.Emit(new ManaAdded(who, Colors.OfSymbol(symbol), 1));
    }

    static List<string> Symbols(string mana) => [.. mana.Split('{', '}').Where(x => x != "")];

    /// <summary>The cost with one mana less of each symbol, and with a colorless mana for each colored one.</summary>
    static IEnumerable<string> TooLittle(string mana)
    {
        var symbols = Symbols(mana).Where(x => x != "T").ToList();
        for (var i = 0; i < symbols.Count; i++)
        {
            var number = int.TryParse(symbols[i], out var generic);
            foreach (var instead in number ? [$"{{{generic - 1}}}"] : new[] { "", "{1}" })
                yield return string.Concat(symbols.Select((x, at) => at == i ? instead : $"{{{x}}}"));
        }
    }

    static bool Offered(Game game, ObjectId source, string mana = "", string text = "", PlayerId? by = null)
    {
        Pool(game, mana, by);
        return Abilities(game, source, by).Any(x => x.Text.Contains(text, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Activates an ability with exactly the mana it costs, after seeing that less (or, for {T}, its source tapped) isn't enough.</summary>
    static void Pay(Game game, ObjectId source, string mana = "", string text = "", PlayerId? by = null, bool settle = true, bool x = false, int left = 0)
    {
        var who = by ?? P0;
        foreach (var less in x ? [] : TooLittle(mana))
            Assert.False(Offered(game, source, less, text, by), $"offered for {less}");
        if (mana.Contains("{T}"))
        {
            game.Emit(new Tapped(source));
            Assert.False(Offered(game, source, mana, text, by), "offered while tapped");
            game.Emit(new Untapped(source));
        }
        Assert.True(Offered(game, source, mana, text, by), "not offered");
        game.Take(Abilities(game, source, by).First(a => a.Text.Contains(text, StringComparison.OrdinalIgnoreCase)), who);
        Assert.Equal(left, game.State.Player(who).Pool.Total);
        if (mana.Contains("{T}") && In(game, source) == Zone.Battlefield)
            Assert.True(game.State.Object(source).Tapped);
        if (settle)
            Settle(game);
    }

    static bool Castable(Game game, ObjectId card, string mana, PlayerId? by = null)
    {
        Pool(game, mana, by);
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).Any(x => x is CastSpell { Alternative: -1 } cast && cast.Card == card);
    }

    /// <summary>Casts a card from the hand for exactly its mana cost, or plays it as a land; a creature may then attack and use {T}.</summary>
    static ObjectId Play(Game game, string name, string mana, bool settle = true)
    {
        var card = Put(game, name, P0, Zone.Hand);
        foreach (var less in TooLittle(mana))
            Assert.False(Castable(game, card, less), $"castable for {less}");
        Assert.True(Castable(game, card, mana), "not castable");
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card && x.Alternative == -1), P0);
        Assert.Equal(0, game.P0().Pool.Total);
        if (settle)
            Settle(game);
        game.Emit(new SummoningSicknessCleared(P0));
        return card;
    }

    static ObjectId PlayLand(Game game, string name)
    {
        var card = Put(game, name, P0, Zone.Hand);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<PlayLand>().First(x => x.Card == card), P0);
        Settle(game);
        return card;
    }

    /// <summary>Tapped lands, so that they pay for nothing.</summary>
    static ObjectId[] Lands(Game game, int count, string name = "Island", PlayerId? owner = null)
    {
        var lands = Enumerable.Range(0, count).Select(_ => Put(game, name, owner)).ToArray();
        foreach (var land in lands)
            game.Emit(new Tapped(land));
        return lands;
    }

    static CardDefinition Legend(string name, string cost = "{2}") => Thing(name, cost, "Creature") with { Supertypes = ["Legendary"] };

    /// <summary>A card to discard, of a kind.</summary>
    static CardDefinition A(string kind) => kind switch
    {
        "creature" => Creature("Discarded", cost: "{1}{G}"),
        "black" => Creature("Discarded", cost: "{B}"),
        "Zombie" or "Elf" => Creature("Discarded", type: kind),
        "land" => Named("Swamp"),
        "legend" => Legend("Discarded"),
        "saga" => Thing("Discarded", "{2}", "Enchantment") with { Subtypes = ["Saga"] },
        "artifact" => Thing("Discarded", "{2}", "Artifact"),
        "enchantment" => Thing("Discarded", "{2}", "Enchantment"),
        _ => throw new ArgumentException(kind),
    };

    static ObjectId Hold(Game game, string kind = "enchantment", PlayerId? who = null) => Put(game, A(kind), who ?? P0, Zone.Hand);

    static ObjectId Hold(Game game, CardDefinition card, PlayerId? who = null) => Put(game, card, who ?? P0, Zone.Hand);

    static ObjectId Foe(Game game, int power = 2, int toughness = 2, string name = "Foe", string cost = "{1}{G}") => Put(game, Creature(name, power, toughness, cost: cost), P1);

    static ObjectId Mine(Game game, int power = 2, int toughness = 2, string name = "Mine") => Put(game, Creature(name, power, toughness), P0);

    static bool Tapped(Game game, ObjectId id) => game.State.Object(id).Tapped;

    /// <summary>"1/1 Blue Creature Illusion": what a permanent is.</summary>
    static string Looks(Game game, ObjectId id)
    {
        var now = Now(game, id);
        var colors = now.Colors.IsEmpty ? "Colorless" : string.Join(" ", now.Colors.OrderBy(x => x));
        return string.Join(" ", new[] { now.Types.Contains("Creature") ? PT(game, id) : "", colors, string.Join(" ", now.Types.OrderBy(x => x)), string.Join(" ", now.Subtypes.OrderBy(x => x)) }.Where(x => x != ""));
    }

    /// <summary>The colors of mana a permanent taps for, as symbols.</summary>
    static string TapsFor(Game game, ObjectId id)
    {
        var who = game.State.Object(id).Controller;
        game.TapsForManaByHand = [who];
        game.Emit(new Untapped(id));
        Pool(game, "", who);
        game.Emit(new PriorityGiven(who));
        var made = game.LegalActions(who).OfType<TapForMana>().Where(x => x.Source == id).Select(x => x.Color is { } color ? ManaCost.Symbol(color) : "C").Order();
        game.TapsForManaByHand = [];
        return string.Concat(made);
    }

    /// <summary>Not at instant speed: neither in an upkeep nor in the other player's turn, but in the main phase.</summary>
    static void OnlyAsASorcery(Game game, ObjectId source, string mana, string text = "")
    {
        Begin(game, Step.Upkeep);
        Assert.False(Offered(game, source, mana, text));
        Begin(game, Step.Main1);
        Assert.True(Offered(game, source, mana, text));
    }

    /// <summary>Murder, cast by the other player at a creature of this name.</summary>
    static void Kill(Game game, string spell = "Murder") => Cast(game, spell, P1);

    /// <summary>Answers as another does, and keeps what was asked.</summary>
    sealed class Asked(IDecisionMaker by) : IDecisionMaker
    {
        public List<string> Prompts { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Prompts.Add(decision.Prompt);
            return by.Decide(state, decision);
        }
    }

    /// <summary>A combat of its own: it's over before the turn or another combat goes on.</summary>
    static new void Fight(Game game, ObjectId[] attackers, params (ObjectId Blocker, ObjectId Attacker)[] blocks)
    {
        CardPlay.Fight(game, attackers, blocks);
        game.Emit(new CombatEnded());
    }

    // ---- Lands returned ----------------------------------------------------------------------------------------

    [Theory]
    [InlineData("Flooded Shoreline", "{U}{U}", 2, false)]
    [InlineData("Uyo, Silent Prophet", "{2}", 2, true)]
    [InlineData("Soratami Seer", "{4}", 2, true)]
    [InlineData("Pearl Lake Ancient", "", 3, false)]
    [InlineData("Moonbow Illusionist", "{2}", 1, true)]
    [InlineData("Soratami Mirror-Guard", "{2}", 1, true)]
    [InlineData("Meloku the Clouded Mirror", "{1}", 1, true)]
    [InlineData("Soramaro, First to Dream", "{4}", 1, true)]
    [InlineData("Oboro Envoy", "{2}", 1, true)]
    [InlineData("Soratami Mindsweeper", "{2}", 1, true)]
    [InlineData("Soratami Rainshaper", "{3}", 1, true)]
    [InlineData("Mina and Denn, Wildborn", "{R}{G}", 1, false)]
    [InlineData("Soratami Cloudskater", "{2}", 1, true)]
    [InlineData("Floodbringer", "{2}", 1, true)]
    [InlineData("Soratami Savant", "{3}", 1, true)]
    [InlineData("Oboro Breezecaller", "{2}", 1, true)]
    public void Lands_to_return_must_be_your_own_and_enough(string name, string mana, int lands, bool flying)
    {
        var game = Start(second: new Do("P0"));
        Hold(game);
        var it = Put(game, name);
        Mine(game);
        Lands(game, 3, "Island", P1);
        Lands(game, lands - 1);
        if (name == "Flooded Shoreline") Lands(game, 2, "Forest");
        Cast(game, "Lightning Bolt", P1, settle: false);
        Assert.Equal((flying, false), (Has(game, it, "Flying"), Offered(game, it, mana)));
        Lands(game, 1);
        Assert.True(Offered(game, it, mana));
    }

    [Fact]
    public void Flooded_Shoreline_returns_two_Islands_and_a_creature()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Flooded Shoreline", "{U}{U}");
        var foe = Foe(game);
        var lands = Lands(game, 2);
        var forest = Lands(game, 1, "Forest");
        Pay(game, it, "{U}{U}");
        Assert.Equal(("Hand,Hand,Hand,Battlefield", 1), (Zones(game, [.. lands, foe, .. forest]), Hand(game, P1)));
    }

    [Theory]
    [InlineData(null, 17, 17)]
    [InlineData("target", 14, 20)]
    public void Uyo_Silent_Prophet_copies_their_spell(string no, int mine, int theirs)
    {
        var game = Start(new Do("Lightning Bolt|P1", no), new Do("P0"));
        var uyo = Play(game, "Uyo, Silent Prophet", "{4}{U}{U}");
        var lands = Lands(game, 2);
        Cast(game, "Lightning Bolt", P1, settle: false);
        Pay(game, uyo, "{2}");
        Assert.Equal((mine, theirs, "Hand,Hand"), (Life(game), Life(game, P1), Zones(game, lands)));
    }

    [Fact]
    public void Soratami_Seer_discards_the_returned_lands_too()
    {
        var game = Start();
        var seer = Play(game, "Soratami Seer", "{4}{U}");
        var held = Hold(game);
        var lands = Lands(game, 2);
        Pay(game, seer, "{4}");
        Assert.Equal(("Graveyard,Graveyard,Graveyard", 3, 37), (Zones(game, [held, .. lands]), Hand(game), Library(game)));
    }

    [Fact]
    public void Pearl_Lake_Ancient_comes_in_their_turn_past_a_Counterspell_and_goes_home()
    {
        var game = Start(new Do("P1"), new Do("Pearl Lake Ancient"));
        Next(game, P1);
        var it = Play(game, "Pearl Lake Ancient", "{5}{U}{U}", settle: false);
        Cast(game, "Counterspell", P1);
        Assert.Equal((Zone.Battlefield, "6/7"), (In(game, it), PT(game, it)));
        Cast(game, "Lightning Bolt");
        Assert.Equal("7/8", PT(game, it));
        var lands = Lands(game, 4);
        Pay(game, it);
        Assert.Equal((Zone.Hand, 3), (In(game, it), lands.Count(x => In(game, x) == Zone.Hand)));
    }

    [Theory]
    [InlineData("Void Attendant", "{2}{G}", "{1}{G}")]
    [InlineData("Oracle of Dust", "{4}{U}", "{2}")]
    [InlineData("Cryptic Cruiser", "{3}{U}", "{2}{U}")]
    public void Processors_need_a_card_an_opponent_owns(string name, string cost, string mana)
    {
        var game = Start();
        var it = Play(game, name, cost);
        Foe(game);
        var mine = Put(game, Bear, P0, Zone.Exile);
        Assert.False(Offered(game, it, mana));
        var theirs = Put(game, Creature("Theirs"), P1, Zone.Exile);
        Pay(game, it, mana);
        Assert.Equal(("Exile,Graveyard", 1), (Zones(game, mine, theirs), game.P1().Graveyard.Count));
        Assert.Empty(Now(game, it).Colors);
    }

    [Fact]
    public void Void_Attendant_makes_a_Scion_that_gives_colorless_mana()
    {
        var game = Start();
        var it = Put(game, "Void Attendant");
        Put(game, Bear, P1, Zone.Exile);
        Pay(game, it, "{1}{G}");
        var scion = Assert.Single(Tokens(game)).Id;
        Assert.Equal("1/1 Colorless Creature Eldrazi Scion", Looks(game, scion));
        var rock = Hold(game, Thing("Rock", "{1}", "Artifact"));
        Assert.True(Castable(game, rock, ""));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == rock), P0);
        Settle(game);
        Assert.Equal((0, Zone.Battlefield), (Tokens(game).Count, In(game, rock)));
    }

    [Fact]
    public void Oracle_of_Dust_draws_before_it_discards()
    {
        var game = Start(new Do("Drawn"));
        var it = Put(game, "Oracle of Dust");
        var old = Hold(game);
        var drawn = Top(game, Creature("Drawn"));
        Put(game, Bear, P1, Zone.Exile);
        Pay(game, it, "{2}");
        Assert.Equal("Hand,Graveyard", Zones(game, old, drawn));
    }

    [Fact]
    public void Cryptic_Cruiser_taps_a_creature()
    {
        var game = Start(new Do("Foe"));
        var it = Put(game, "Cryptic Cruiser");
        var foe = Foe(game);
        Put(game, Bear, P1, Zone.Exile);
        Pay(game, it, "{2}{U}");
        Assert.True(Tapped(game, foe));
    }

    [Theory]
    [InlineData(true, "Hand,Battlefield,Battlefield")]
    [InlineData(false, "Battlefield,Hand,Hand")]
    public void Master_Transmuter_may_put_an_artifact_for_one_returned(bool yes, string zones)
    {
        var game = Start(yes ? new Do("Creature|Big|Rock") : new Do(few: true, yes: false));
        var it = Play(game, "Master Transmuter", "{3}{U}");
        var rock = Put(game, Thing("Rock", "{1}", "Artifact"), P0);
        var big = Hold(game, Thing("Big", "{9}", "Artifact"));
        var creature = Hold(game, Creature("Creature"));
        Pay(game, it, "{U}{T}");
        Assert.Equal((zones, Zone.Hand), (Zones(game, rock, big, it), In(game, creature)));
    }

    [Fact]
    public void Master_Transmuter_may_return_itself_and_come_back_untapped()
    {
        var game = Start(new Do("Master Transmuter"));
        var it = Put(game, "Master Transmuter");
        Pay(game, it, "{U}{T}");
        Assert.Equal((Zone.Battlefield, false, 0), (In(game, it), Tapped(game, it), Hand(game)));
    }

    [Fact]
    public void Moonbow_Illusionist_makes_a_Guildgate_a_Swamp_and_no_Gate_for_the_turn()
    {
        var game = Start(new Do("Boros Guildgate", says: "Swamp"));
        var it = Play(game, "Moonbow Illusionist", "{2}{U}");
        var gate = Put(game, "Boros Guildgate", P1);
        Assert.Equal("RW", TapsFor(game, gate));
        Lands(game, 1);
        Pay(game, it, "{2}");
        Assert.Equal(("Colorless Land Swamp", "B"), (Looks(game, gate), TapsFor(game, gate)));
        Next(game, P1);
        Assert.Equal(("Colorless Land Gate", "RW"), (Looks(game, gate), TapsFor(game, gate)));
    }

    [Fact]
    public void Soratami_Mirror_Guard_lets_the_small_ones_through()
    {
        var game = Start(new Do("Large|Mine"));
        var it = Play(game, "Soratami Mirror-Guard", "{3}{U}");
        var large = Mine(game, 3, 3, "Large");
        Lands(game, 1);
        Assert.False(Offered(game, it, "{2}"));
        var (wall, mine) = (Foe(game, 3, 9), Mine(game));
        Pay(game, it, "{2}");
        Fight(game, [mine, large], (wall, mine));
        Assert.Equal((15, 0), (Life(game, P1), game.State.Object(wall).Damage));
    }

    [Fact]
    public void Meloku_the_Clouded_Mirror_makes_an_Illusion_that_flies()
    {
        var game = Start();
        var it = Play(game, "Meloku the Clouded Mirror", "{4}{U}");
        Lands(game, 1);
        Pay(game, it, "{1}");
        var token = Assert.Single(Tokens(game)).Id;
        Assert.Equal(("1/1 Blue Creature Illusion", true), (Looks(game, token), Has(game, token, "Flying")));
    }

    [Fact]
    public void Soramaro_First_to_Dream_is_as_big_as_the_hand()
    {
        var game = Start();
        Hold(game);
        Hold(game);
        var it = Play(game, "Soramaro, First to Dream", "{4}{U}{U}");
        Assert.Equal("2/2", PT(game, it));
        Lands(game, 1);
        Pay(game, it, "{4}");
        Assert.Equal(("4/4", 4, 39), (PT(game, it), Hand(game), Library(game)));
    }

    [Fact]
    public void Oboro_Envoy_counts_the_hand_with_the_land_as_it_resolves()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Oboro Envoy", "{3}{U}");
        var foe = Foe(game, 5, 5);
        Hold(game);
        Lands(game, 1);
        Pay(game, it, "{2}");
        Assert.Equal("3/5", PT(game, foe));
        Hold(game);
        Assert.Equal("3/5", PT(game, foe));
        Next(game, P1);
        Assert.Equal("5/5", PT(game, foe));
    }

    [Fact]
    public void Soratami_Mindsweeper_mills_a_player_for_two()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Soratami Mindsweeper", "{3}{U}");
        Lands(game, 1);
        Pay(game, it, "{2}");
        Assert.Equal((38, 2, 40), (Library(game, P1), game.P1().Graveyard.Count, Library(game)));
    }

    [Fact]
    public void Soratami_Rainshaper_shrouds_your_creature_for_the_turn()
    {
        var game = Start(new Do("Foe|Mine"), new Do("Mine|P0"));
        var it = Play(game, "Soratami Rainshaper", "{2}{U}");
        var (mine, foe) = (Mine(game), Foe(game));
        Lands(game, 1);
        Pay(game, it, "{3}");
        Assert.Equal((true, false), (Has(game, mine, "Shroud"), Has(game, foe, "Shroud")));
        Cast(game, "Lightning Bolt", P1);
        Assert.Equal((Zone.Battlefield, 17), (In(game, mine), Life(game)));
        Next(game, P1);
        Assert.False(Has(game, mine, "Shroud"));
    }

    [Fact]
    public void Mina_and_Denn_Wildborn_give_trample_and_a_second_land()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Mina and Denn, Wildborn", "{2}{R}{G}");
        var mine = Mine(game);
        Lands(game, 1);
        Pay(game, it, "{R}{G}");
        Assert.True(Has(game, mine, "Trample"));
        PlayLand(game, "Forest");
        PlayLand(game, "Forest");
        Assert.False(CanCast(game, Hold(game, "land")));
        Next(game, P1);
        Assert.False(Has(game, mine, "Trample"));
        Assert.False(CanCast(game, Hold(game, "land")));
    }

    [Fact]
    public void Soratami_Cloudskater_draws_before_it_discards()
    {
        var game = Start(new Do("Drawn"));
        var it = Play(game, "Soratami Cloudskater", "{1}{U}");
        var drawn = Top(game, Creature("Drawn"));
        var land = Lands(game, 1)[0];
        Pay(game, it, "{2}");
        Assert.Equal("Hand,Graveyard", Zones(game, land, drawn));
    }

    [Theory]
    [InlineData("Floodbringer", true)]
    [InlineData("Oboro Breezecaller", false)]
    public void Floodbringer_taps_a_land_and_Oboro_Breezecaller_untaps_one(string name, bool tapped)
    {
        var game = Start(new Do("Swamp"));
        var it = Play(game, name, "{1}{U}");
        var swamp = Put(game, "Swamp", P1);
        if (!tapped) game.Emit(new Tapped(swamp));
        Lands(game, 1);
        Pay(game, it, "{2}");
        Assert.Equal(tapped, Tapped(game, swamp));
    }

    [Theory]
    [InlineData("{2}", true, 20)]
    [InlineData("{3}", true, 17)]
    [InlineData("{3}", false, 20)]
    public void Soratami_Savant_counters_unless_three_is_paid(string mana, bool pays, int life)
    {
        var game = Start(new Do("Lightning Bolt"), new Do("P0", yes: pays));
        var it = Play(game, "Soratami Savant", "{2}{U}{U}");
        Lands(game, 1);
        Cast(game, "Lightning Bolt", P1, settle: false);
        Pool(game, mana, P1);
        Pay(game, it, "{3}");
        Assert.Equal((life, life == 17 ? 0 : Symbols(mana).Sum(int.Parse)), (Life(game), game.P1().Pool.Total));
    }

    [Fact]
    public void Urban_Retreat_takes_a_tapped_creatures_place()
    {
        var game = Start();
        var it = Put(game, "Urban Retreat", P0, Zone.Hand);
        var mine = Mine(game);
        game.Emit(new Tapped(Foe(game)));
        Assert.False(Offered(game, it, "{2}"));
        game.Emit(new Tapped(mine));
        OnlyAsASorcery(game, it, "{2}");
        Pay(game, it, "{2}");
        Assert.Equal(("Battlefield,Hand", true, "GUW"), (Zones(game, it, mine), Tapped(game, it), TapsFor(game, it)));
        Assert.True(Tapped(game, PlayLand(game, "Urban Retreat")));
    }

    // ---- What was exiled, and cards put back ------------------------------------------------------------------

    [Fact]
    public void Void_Maw_exiles_the_dead_and_eats_only_those()
    {
        var game = Start(new Do("Foe"));
        var maw = Play(game, "Void Maw", "{4}{B}{B}");
        Put(game, Bear, P1, Zone.Exile);
        var foe = Foe(game);
        Assert.False(Offered(game, maw));
        Cast(game, "Murder");
        Assert.Equal(Zone.Exile, In(game, foe));
        Pay(game, maw);
        Assert.Equal(("6/7", true, 1), (PT(game, maw), Has(game, maw, "Trample"), game.P1().Graveyard.Count));
        Assert.Equal(Zone.Graveyard, In(game, foe));
        Assert.False(Offered(game, maw));
        Next(game, P1);
        Assert.Equal("4/5", PT(game, maw));
    }

    [Fact]
    public void Void_Maw_dying_with_others_goes_to_the_graveyard_and_they_dont()
    {
        var game = Start();
        var maw = Put(game, "Void Maw");
        var (mine, foe) = (Mine(game), Foe(game));
        Cast(game, "Wrath of God");
        Assert.Equal("Graveyard,Exile,Exile", Zones(game, maw, mine, foe));
    }

    [Fact]
    public void Leashling_goes_home_for_a_card_put_on_the_library()
    {
        var game = Start();
        var it = Play(game, "Leashling", "{6}");
        Assert.False(Offered(game, it));
        var held = Hold(game);
        Pay(game, it);
        Assert.Equal((Zone.Hand, held, 41), (In(game, it), game.P0().Library[0], Library(game)));
    }

    [Fact]
    public void Hidden_Retreat_prevents_what_one_spell_would_deal()
    {
        var game = Start(new Do("Lightning Bolt"), new Do("P0"));
        var it = Play(game, "Hidden Retreat", "{2}{W}");
        var held = Hold(game);
        Assert.False(Offered(game, it));
        Cast(game, "Lightning Bolt", P1, settle: false);
        Pay(game, it);
        Assert.Equal((20, held), (Life(game), game.P0().Library[0]));
        Cast(game, "Lightning Bolt", P1);
        Assert.Equal(17, Life(game));
    }

    [Theory]
    [InlineData("{R}")]
    [InlineData("{1}{B}")]
    public void Penance_prevents_the_next_damage_of_a_black_or_red_source(string cost)
    {
        var game = Start(new Do("Green|Red"));
        var it = Play(game, "Penance", "{2}{W}");
        var (green, red) = (Foe(game, name: "Green"), Foe(game, name: "Red", cost: cost));
        var held = Hold(game);
        Pay(game, it);
        Assert.Equal(held, game.P0().Library[0]);
        Hit(game, green, P0, 2);
        Assert.Equal(18, Life(game));
        Hit(game, red, P0, 3);
        Assert.Equal(18, Life(game));
        Hit(game, red, P0, 3);
        Assert.Equal(15, Life(game));
    }

    [Fact]
    public void Timestream_Navigator_takes_another_turn_with_the_citys_blessing()
    {
        var game = Start();
        var it = Play(game, "Timestream Navigator", "{1}{U}");
        Lands(game, 8);
        Settle(game);
        Assert.False(Offered(game, it, "{2}{U}{U}{T}"));
        Lands(game, 1);
        Settle(game);
        Pay(game, it, "{2}{U}{U}{T}");
        Assert.Equal((it, P0), (game.P0().Library[^1], Assert.Single(game.ExtraTurns)));
    }

    [Fact]
    public void Chthonian_Nightmare_pays_energy_for_the_mana_value()
    {
        var game = Start(new Do("Big|Dead"));
        var it = Play(game, "Chthonian Nightmare", "{1}{B}");
        Assert.Equal(3, game.P0().Energy);
        var fodder = Mine(game);
        var big = Put(game, Creature("Big", cost: "{3}{G}"), P0, Zone.Graveyard);
        Assert.False(Offered(game, it));
        var dead = Put(game, Creature("Dead"), P0, Zone.Graveyard);
        OnlyAsASorcery(game, it, "");
        Pay(game, it);
        Assert.Equal(("Hand,Graveyard,Graveyard,Battlefield", 1), (Zones(game, it, fodder, big, dead), game.P0().Energy));
    }

    [Fact]
    public void Recurring_Nightmare_cant_return_what_is_sacrificed()
    {
        var game = Start(new Do("Mine|Dead"));
        var it = Play(game, "Recurring Nightmare", "{2}{B}");
        var mine = Mine(game);
        Assert.False(Offered(game, it));
        var dead = Put(game, Creature("Dead"), P0, Zone.Graveyard);
        OnlyAsASorcery(game, it, "");
        Pay(game, it);
        Assert.Equal("Hand,Graveyard,Battlefield", Zones(game, it, mine, dead));
    }

    [Fact]
    public void Steelshaper_Apprentice_finds_an_Equipment()
    {
        var game = Start(new Do("Rock|Short Sword"));
        var it = Play(game, "Steelshaper Apprentice", "{2}{W}{W}");
        var (sword, rock) = (Top(game, "Short Sword"), Top(game, Thing("Rock", "{1}", "Artifact")));
        Pay(game, it, "{W}{T}");
        Assert.Equal("Hand,Hand,Library", Zones(game, it, sword, rock));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Shigeki_Jukai_Visionary_may_put_a_land_of_the_top_four(bool take)
    {
        var game = Start(new Do(take ? "Island" : "", few: true, yes: take));
        var it = Play(game, "Shigeki, Jukai Visionary", "{1}{G}");
        var fifth = Top(game, Creature("Fifth"));
        var land = Top(game, "Island");
        var rest = Enumerable.Range(0, 3).Select(_ => Top(game, Bear)).ToArray();
        Pay(game, it, "{1}{G}{T}");
        Assert.Equal("Hand,Library,Graveyard,Graveyard,Graveyard", Zones(game, [it, fifth, .. rest]));
        Assert.Equal((take ? Zone.Battlefield : Zone.Graveyard, take), (In(game, land), Tapped(game, land)));
    }

    [Theory]
    [InlineData(2, "{4}{G}{G}", "Hand,Hand,Graveyard")]
    [InlineData(1, "{2}{G}{G}", "Hand,Graveyard,Graveyard")]
    public void Shigeki_Jukai_Visionary_channelled_returns_X_nonlegendary_cards(int x, string mana, string zones)
    {
        var game = Start(new Do("Legend|One|Two", number: x));
        var it = Put(game, "Shigeki, Jukai Visionary", P0, Zone.Hand);
        var one = Put(game, Creature("One"), P0, Zone.Graveyard);
        var two = Put(game, Thing("Two", "{2}", "Artifact"), P0, Zone.Graveyard);
        var legend = Put(game, Legend("Legend"), P0, Zone.Graveyard);
        Pay(game, it, mana, x: true);
        Assert.Equal((zones, Zone.Graveyard), (Zones(game, one, two, legend), In(game, it)));
    }

    [Theory]
    [InlineData("Simic Guildgate", true)]
    [InlineData("Azorius Guildgate", false)]
    public void Mazes_End_wins_with_ten_different_Gates(string ninth, bool wins)
    {
        var game = Start(new Do("Rakdos Guildgate"));
        var it = PlayLand(game, "Maze's End");
        Assert.Equal((true, "C"), (Tapped(game, it), TapsFor(game, it)));
        foreach (var gate in new[] { "Azorius", "Boros", "Dimir", "Golgari", "Gruul", "Izzet", "Orzhov", "Selesnya" })
            Lands(game, 1, $"{gate} Guildgate");
        Lands(game, 1, ninth);
        var tenth = Top(game, "Rakdos Guildgate");
        Pay(game, it, "{3}{T}");
        Assert.Equal((Zone.Hand, Zone.Battlefield, wins, wins), (In(game, it), In(game, tenth), game.State.Over, game.State.Winner == P0));
    }

    [Fact]
    public void Grinning_Ignus_gives_mana_at_once_but_only_as_a_sorcery()
    {
        var game = Start();
        var it = Play(game, "Grinning Ignus", "{2}{R}");
        OnlyAsASorcery(game, it, "{R}");
        Pay(game, it, "{R}", settle: false, left: 3);
        var pool = game.P0().Pool;
        Assert.Equal((2, 1, 0, Zone.Hand), (pool.Colorless, pool.Of(Color.Red), game.State.Stack.Count, In(game, it)));
    }

    [Fact]
    public void Krasis_Incubation_holds_a_creature_until_it_leaves_two_counters()
    {
        var game = Start(new Do("Prodigal Sorcerer"), new Do("P0"));
        var foe = Put(game, "Prodigal Sorcerer", P1);
        var mine = Mine(game);
        var it = Play(game, "Krasis Incubation", "{2}{G}{U}");
        Assert.False(Offered(game, foe, by: P1));
        Fight(game, [mine], (foe, mine));
        Assert.Equal((18, Zone.Battlefield), (Life(game, P1), In(game, foe)));
        Next(game, P1);
        Fight(game, [foe]);
        Assert.Equal(20, Life(game));
        Pay(game, it, "{1}{G}{U}");
        Assert.Equal((Zone.Hand, "3/3", 2), (In(game, it), PT(game, foe), Counters(game, foe)));
        Assert.True(Offered(game, foe, by: P1));
    }

    [Theory]
    [InlineData(null, 17, 3)]
    [InlineData("target", 14, 0)]
    public void Rootha_Mercurial_Artist_copies_your_own_spell(string no, int life, int damage)
    {
        var game = Start(new Do("Lightning Bolt|Foe|P1", no), new Do("P1"));
        var it = Play(game, "Rootha, Mercurial Artist", "{1}{U}{R}");
        Cast(game, "Lightning Bolt", P1, settle: false);
        Assert.False(Offered(game, it, "{2}"));
        Settle(game);
        Assert.Equal(17, Life(game, P1));
        game.Emit(new LifeChanged(P1, 3, "gain"));
        Cast(game, "Lightning Bolt", settle: false);
        var foe = Foe(game, 2, 9);
        Pay(game, it, "{2}");
        Assert.Equal((Zone.Hand, life, damage), (In(game, it), Life(game, P1), game.State.Object(foe).Damage));
    }

    [Fact]
    public void Gossamer_Chains_stops_only_an_unblocked_creature()
    {
        var game = Start(new Do("Blocked|Free"));
        var it = Play(game, "Gossamer Chains", "{W}{W}");
        var (free, blocked, foe) = (Mine(game, 3, 3, "Free"), Mine(game, 2, 2, "Blocked"), Foe(game, 1, 5));
        ObjectId[] both = [free, blocked];
        Combat(game, Step.BeginCombat, both);
        Combat(game, Step.DeclareAttackers, both);
        Assert.False(Offered(game, it));
        Combat(game, Step.DeclareBlockers, both, (foe, blocked));
        Pay(game, it);
        Combat(game, Step.CombatDamage, both, (foe, blocked));
        Assert.Equal((Zone.Hand, 20, 2), (In(game, it), Life(game, P1), game.State.Object(foe).Damage));
    }

    [Fact]
    public void Mirror_Strike_finds_no_unblocked_creature_before_blocks()
    {
        var game = Start(new Do("Foe"));
        var strike = Put(game, "Mirror Strike", P0, Zone.Hand);
        var foe = Foe(game);
        Next(game, P1);
        Combat(game, Step.BeginCombat, [foe]);
        Combat(game, Step.DeclareAttackers, [foe]);
        Assert.False(CanCast(game, strike));
        Combat(game, Step.DeclareBlockers, [foe]);
        Assert.True(CanCast(game, strike));
    }

    [Theory]
    [InlineData("Broken Fall", "{2}{G}", "")]
    [InlineData("Draconian Cylix", "{3}", "{2}{T}")]
    [InlineData("Medicine Bag", "{3}", "{1}{T}")]
    public void Regenerated_once_and_not_twice(string name, string cost, string mana)
    {
        var game = Start(new Do("Mine"), new Do("Mine"));
        var it = Play(game, name, cost);
        var mine = Mine(game);
        var held = Hold(game);
        Pay(game, it, mana);
        Assert.Equal(name == "Broken Fall" ? "Hand,Hand" : "Battlefield,Graveyard", Zones(game, it, held));
        Kill(game);
        Assert.Equal((Zone.Battlefield, true), (In(game, mine), Tapped(game, mine)));
        Kill(game);
        Assert.Equal(Zone.Graveyard, In(game, mine));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(2, 2)]
    public void Attunement_discards_four_itself_among_them(int held, int left)
    {
        var game = Start(new Do("Attunement"));
        var it = Play(game, "Attunement", "{2}{U}");
        for (var i = 0; i < held; i++) Hold(game);
        Pay(game, it);
        Assert.Equal((left, 4, 37, Zone.Graveyard), (Hand(game), game.P0().Graveyard.Count, Library(game), In(game, it)));
    }

    // ---- Cards discarded --------------------------------------------------------------------------------------

    [Theory]
    [InlineData("Canyon Drake", "{2}{R}{R}", "{1}", null, "land", "3/2", "Flying")]
    [InlineData("Dwarven Strike Force", "{4}{R}", "", null, "land", "4/3", "FirstStrike,Haste")]
    [InlineData("Pardic Lancer", "{4}{R}", "", null, "land", "4/2", "FirstStrike")]
    [InlineData("Fleshgrafter", "{2}{B}", "", "creature", "artifact", "4/4", "")]
    [InlineData("Erstwhile Trooper", "{1}{B}{G}", "", "land", "creature", "4/4", "Trample")]
    [InlineData("Sanctum Spirit", "{3}{W}", "", "creature", "legend", "3/2", "Indestructible,Lifelink")]
    [InlineData("Sanctum Spirit", "{3}{W}", "", "land", "artifact", "3/2", "Indestructible,Lifelink")]
    [InlineData("Sanctum Spirit", "{3}{W}", "", "enchantment", "saga", "3/2", "Indestructible,Lifelink")]
    [InlineData("Volrath the Fallen", "{3}{B}{B}{B}", "{1}{B}", "artifact", "creature", "8/6", "")]
    [InlineData("Erebos's Emissary", "{3}{B}", "", "land", "creature", "5/5", "")]
    public void Discarding_makes_it_stronger_until_end_of_turn(string name, string cost, string mana, string wrong, string right, string then, string keywords)
    {
        var game = Start();
        var it = Play(game, name, cost);
        var (before, had) = (PT(game, it), Now(game, it).Keywords.Count);
        var kept = wrong is null ? default : Hold(game, wrong);
        Assert.False(Offered(game, it, mana));
        var held = Hold(game, right);
        Pay(game, it, mana);
        Assert.Equal((then, Zone.Graveyard, wrong is null ? 0 : 1), (PT(game, it), In(game, held), Hand(game)));
        Assert.All(keywords.Split(',', StringSplitOptions.RemoveEmptyEntries), x => Assert.True(Has(game, it, x), x));
        Next(game, P1);
        Assert.Equal((before, had), (PT(game, it), Now(game, it).Keywords.Count));
    }

    [Fact]
    public void Erstwhile_Trooper_does_so_once_each_turn()
    {
        var game = Start();
        var it = Put(game, "Erstwhile Trooper");
        Hold(game, "creature");
        Hold(game, "creature");
        Pay(game, it);
        Assert.False(Offered(game, it));
        Next(game, P1);
        Assert.True(Offered(game, it));
    }

    [Theory]
    [InlineData("Draconian Cylix", "{2}{T}", 1)]
    [InlineData("Pyromancy", "{3}", 1)]
    [InlineData("Meteor Storm", "{2}{R}{G}", 2)]
    [InlineData("Coral Helm", "{3}", 1)]
    [InlineData("Canyon Drake", "{1}", 1)]
    [InlineData("Amok", "{1}", 1)]
    [InlineData("Mage il-Vec", "{T}", 1)]
    [InlineData("Dwarven Strike Force", "", 1)]
    [InlineData("Hell-Bent Raider", "", 1)]
    [InlineData("Pardic Lancer", "", 1)]
    [InlineData("Stormbind", "{2}", 1)]
    public void A_discard_at_random_is_nobodys_choice(string name, string mana, int count)
    {
        var asked = new Asked(new Do());
        var game = Start(asked);
        var it = Put(game, name);
        Mine(game, 2, 9);
        for (var i = 1; i < count; i++) Hold(game);
        Assert.False(Offered(game, it, mana));
        for (var i = count; i < 6; i++) Hold(game);
        Pay(game, it, mana);
        Assert.Equal((5 - count, count), (Hand(game), game.P0().Graveyard.Count));
        Assert.DoesNotContain(asked.Prompts, x => x.Contains("discard", StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData("{2}{R}{R}", 16)]
    [InlineData("", 20)]
    [InlineData("{X}{R}", 19)]
    public void Pyromancy_deals_the_discarded_cards_mana_value(string cost, int life)
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Pyromancy", "{2}{R}{R}");
        Hold(game, cost == "" ? Named("Swamp") : Thing("Discarded", cost, "Sorcery"));
        Pay(game, it, "{3}");
        Assert.Equal(life, Life(game, P1));
    }

    [Fact]
    public void Meteor_Storm_deals_four_for_two_cards()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Meteor Storm", "{R}{G}");
        Hold(game);
        Hold(game);
        Pay(game, it, "{2}{R}{G}");
        Assert.Equal((16, 0), (Life(game, P1), Hand(game)));
    }

    [Fact]
    public void Coral_Helm_strengthens_a_creature_for_the_turn()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Coral Helm", "{3}");
        var foe = Foe(game);
        Hold(game);
        Pay(game, it, "{3}");
        Assert.Equal("4/4", PT(game, foe));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, foe));
    }

    [Fact]
    public void Amok_puts_a_counter_that_stays()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Amok", "{1}{R}");
        var foe = Foe(game);
        Hold(game);
        Pay(game, it, "{1}");
        Next(game, P1);
        Assert.Equal(("3/3", 1), (PT(game, foe), Counters(game, foe)));
    }

    [Theory]
    [InlineData("Mage il-Vec", "{2}{R}", "{T}")]
    [InlineData("Kris Mage", "{R}", "{R}{T}")]
    public void A_Mage_deals_one_damage_to_any_target(string name, string cost, string mana)
    {
        foreach (var at in new[] { "P1", "Foe" })
        {
            var game = Start(new Do(at));
            var it = Play(game, name, cost);
            var foe = Foe(game);
            Hold(game);
            Pay(game, it, mana);
            Assert.Equal(at == "P1" ? (19, 0) : (20, 1), (Life(game, P1), game.State.Object(foe).Damage));
        }
    }

    [Fact]
    public void Hell_Bent_Raider_cant_be_blocked_by_white()
    {
        var game = Start();
        var it = Play(game, "Hell-Bent Raider", "{1}{R}{R}");
        Assert.True(Has(game, it, "FirstStrike") && Has(game, it, "Haste"));
        var white = Foe(game, 1, 9, cost: "{W}");
        Hold(game);
        Pay(game, it);
        Fight(game, [it], (white, it));
        Assert.Equal((18, 0), (Life(game, P1), game.State.Object(white).Damage));
        Next(game, P1);
        Next(game, P0);
        game.Emit(new Untapped(it));
        Fight(game, [it], (white, it));
        Assert.Equal((18, 2), (Life(game, P1), game.State.Object(white).Damage));
    }

    [Fact]
    public void Kraul_Swarm_comes_back_from_the_graveyard_for_a_creature_card()
    {
        var game = Start();
        var it = Play(game, "Kraul Swarm", "{4}{B}");
        Hold(game, "land");
        var held = Hold(game, "creature");
        Assert.True(Has(game, it, "Flying"));
        Assert.False(Offered(game, it, "{2}{B}"));
        Dies(game, it);
        Pay(game, it, "{2}{B}");
        Assert.Equal(("Hand,Graveyard", 2), (Zones(game, it, held), Hand(game)));
        game.MoveToZone(it, Zone.Graveyard);
        Assert.False(Offered(game, it, "{2}{B}"));
    }

    [Fact]
    public void Floral_Evoker_returns_a_land_and_grows()
    {
        var game = Start(new Do("Dead|Swamp"));
        var it = Play(game, "Floral Evoker", "{2}{G}");
        Put(game, Creature("Dead"), P0, Zone.Graveyard);
        var land = Put(game, "Swamp", P0, Zone.Graveyard);
        Hold(game, "land");
        Assert.False(Offered(game, it, "{G}"));
        var held = Hold(game, "creature");
        Pay(game, it, "{G}");
        Assert.Equal(("Battlefield,Graveyard", true, "3/4"), (Zones(game, land, held), Tapped(game, land), PT(game, it)));
        Put(game, "Plains", P1);
        Settle(game);
        Assert.Equal("3/4", PT(game, it));
    }

    [Fact]
    public void Tortured_Existence_cant_return_the_card_discarded()
    {
        var game = Start(new Do("Discarded|Dead"));
        var it = Play(game, "Tortured Existence", "{B}");
        var held = Hold(game, "creature");
        Put(game, "Swamp", P0, Zone.Graveyard);
        Assert.False(Offered(game, it, "{B}"));
        var dead = Put(game, Creature("Dead"), P0, Zone.Graveyard);
        Pay(game, it, "{B}");
        Assert.Equal("Graveyard,Hand", Zones(game, held, dead));
    }

    [Fact]
    public void Living_Twister_throws_lands_and_takes_back_tapped_ones()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Living Twister", "{R}{R}{G}");
        Hold(game, "creature");
        Assert.False(Offered(game, it, "{1}{R}", "damage"));
        Hold(game, "land");
        Pay(game, it, "{1}{R}", "damage");
        Assert.Equal(18, Life(game, P1));
        var land = Put(game, "Plains", P0);
        Lands(game, 1, "Plains", P1);
        Pay(game, it, "{G}", "return");
        Assert.Equal(Zone.Battlefield, In(game, land));
        game.Emit(new Tapped(land));
        Pay(game, it, "{G}", "return");
        Assert.Equal(Zone.Hand, In(game, land));
    }

    [Theory]
    [InlineData("Artificer's Intuition", "{1}{U}", "{U}", "creature", "artifact")]
    [InlineData("Survival of the Fittest", "{1}{G}", "{G}", "artifact", "creature")]
    public void A_card_of_the_kind_finds_another(string name, string cost, string mana, string wrong, string right)
    {
        var game = Start(new Do("Discarded|Dear|Cheap|Beast"));
        var it = Play(game, name, cost);
        var (dear, cheap, beast) = (Top(game, Thing("Dear", "{2}", "Artifact")), Top(game, Thing("Cheap", "{1}", "Artifact")), Top(game, Creature("Beast")));
        Hold(game, wrong);
        Assert.False(Offered(game, it, mana));
        var held = Hold(game, right);
        Pay(game, it, mana);
        Assert.Equal((right == "artifact" ? "Library,Hand,Library" : "Library,Library,Hand", Zone.Graveyard), (Zones(game, dear, cheap, beast), In(game, held)));
    }

    [Theory]
    [InlineData("Zombie", 1)]
    [InlineData("creature", 0)]
    public void Necromancers_Stockpile_makes_a_Zombie_only_for_a_Zombie(string kind, int tokens)
    {
        var game = Start();
        var it = Play(game, "Necromancer's Stockpile", "{1}{B}");
        Hold(game, "land");
        Assert.False(Offered(game, it, "{1}{B}"));
        Hold(game, kind);
        Pay(game, it, "{1}{B}");
        Assert.Equal((2, 39, tokens), (Hand(game), Library(game), Tokens(game).Count));
        Assert.All(Tokens(game), x => Assert.Equal(("2/2 Black Creature Zombie", true), (Looks(game, x.Id), x.Tapped)));
    }

    [Fact]
    public void Selhoff_Entomber_draws_for_a_creature_card()
    {
        var game = Start();
        var it = Play(game, "Selhoff Entomber", "{1}{U}");
        Hold(game, "land");
        Assert.False(Offered(game, it, "{T}"));
        var held = Hold(game, "creature");
        Pay(game, it, "{T}");
        Assert.Equal((2, 39, Zone.Graveyard), (Hand(game), Library(game), In(game, held)));
    }

    [Fact]
    public void Lys_Alana_Scarblade_counts_your_Elves_as_it_resolves()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Lys Alana Scarblade", "{2}{B}");
        var foe = Foe(game, 5, 5);
        var elf = Put(game, Creature("Elf", type: "Elf"), P0);
        Put(game, Creature("Their Elf", type: "Elf"), P1);
        Hold(game, "creature");
        Assert.False(Offered(game, it, "{T}"));
        Hold(game, "Elf");
        Pay(game, it, "{T}");
        Assert.Equal("3/3", PT(game, foe));
        Dies(game, elf);
        Assert.Equal("3/3", PT(game, foe));
        Next(game, P1);
        Assert.Equal("5/5", PT(game, foe));
    }

    [Fact]
    public void Krovikan_Sorcerer_draws_one_for_a_card_that_isnt_black()
    {
        var game = Start();
        var it = Play(game, "Krovikan Sorcerer", "{2}{U}");
        var black = Hold(game, "black");
        Assert.Single(Abilities(game, it));
        var held = Hold(game, "creature");
        Assert.Equal(2, Abilities(game, it).Count);
        game.Take(Abilities(game, it)[0], P0);
        Settle(game);
        Assert.Equal(("Hand,Graveyard", 2, 39, true), (Zones(game, black, held), Hand(game), Library(game), Tapped(game, it)));
    }

    [Fact]
    public void Krovikan_Sorcerer_discards_one_of_the_two_drawn_for_a_black_card()
    {
        var game = Start(new Do("Old|Second"));
        var it = Put(game, "Krovikan Sorcerer");
        var second = Top(game, Creature("Second"));
        var first = Top(game, Creature("First"));
        var black = Hold(game, "black");
        Assert.Single(Abilities(game, it));
        var old = Hold(game, Creature("Old"));
        game.Take(Abilities(game, it)[1], P0);
        Settle(game);
        Assert.Equal(("Graveyard,Hand,Hand,Graveyard", 40), (Zones(game, black, old, first, second), Library(game)));
    }

    [Fact]
    public void Neurok_Prodigy_goes_home_for_an_artifact_card()
    {
        var game = Start();
        var it = Play(game, "Neurok Prodigy", "{2}{U}");
        Hold(game, "creature");
        Assert.Equal((true, false), (Has(game, it, "Flying"), Offered(game, it)));
        var held = Hold(game, "artifact");
        Pay(game, it);
        Assert.Equal("Hand,Graveyard", Zones(game, it, held));
    }

    [Fact]
    public void Ayulas_Influence_makes_a_Bear_of_a_land_card()
    {
        var game = Start();
        var it = Play(game, "Ayula's Influence", "{G}{G}{G}");
        Hold(game, "creature");
        Assert.False(Offered(game, it));
        Hold(game, "land");
        Pay(game, it);
        Assert.Equal(("2/2 Green Creature Bear", 1), (Looks(game, Assert.Single(Tokens(game)).Id), Hand(game)));
    }

    [Fact]
    public void Lotleth_Troll_grows_for_good_and_regenerates()
    {
        var game = Start(second: new Do("Lotleth Troll"));
        var it = Play(game, "Lotleth Troll", "{B}{G}");
        Hold(game, "land");
        Assert.False(Offered(game, it, "", "counter"));
        Hold(game, "creature");
        Pay(game, it, "", "counter");
        Next(game, P1);
        Assert.Equal(("3/2", true), (PT(game, it), Has(game, it, "Trample")));
        Pay(game, it, "{B}", "regenerate");
        Kill(game);
        Assert.Equal((Zone.Battlefield, true), (In(game, it), Tapped(game, it)));
        Kill(game);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Erebos_Emissary_bestowed_strengthens_the_enchanted_creature_instead()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        var it = Put(game, "Erebos's Emissary", P0, Zone.Hand);
        Pool(game, "{5}{B}");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == it && x.Alternative != -1), P0);
        Settle(game);
        Assert.Equal(("5/5", 0), (PT(game, foe), game.P0().Pool.Total));
        Hold(game, "creature");
        Pay(game, it);
        Assert.Equal("7/7", PT(game, foe));
        Dies(game, foe);
        Assert.Equal((Zone.Battlefield, "3/3"), (In(game, it), PT(game, it)));
    }

    [Fact]
    public void Key_to_the_Side_Door_wants_the_double_of_your_legend()
    {
        var game = Start();
        var it = Play(game, "Key to the Side-Door", "{1}");
        Put(game, Legend("Ours"), P0);
        Put(game, Legend("Theirs"), P1);
        Put(game, Creature("Common"), P0);
        Hold(game, Legend("Theirs"));
        Hold(game, Creature("Common"));
        Assert.False(Offered(game, it, "{1}{T}", "draw"));
        var held = Hold(game, Legend("Ours"));
        Pay(game, it, "{1}{T}", "draw");
        Assert.Equal((Zone.Graveyard, 4, 38), (In(game, held), Hand(game), Library(game)));
    }

    [Fact]
    public void Key_to_the_Side_Door_lets_a_creature_through()
    {
        var game = Start(new Do("Mine"));
        var it = Put(game, "Key to the Side-Door");
        var (mine, foe) = (Mine(game), Foe(game));
        Pay(game, it, "{2}{T}", "blocked");
        Fight(game, [mine], (foe, mine));
        Assert.Equal(18, Life(game, P1));
    }

    // ---- The card itself discarded ----------------------------------------------------------------------------

    [Fact]
    public void Magma_Opus_does_its_four_things()
    {
        var game = Start(new Do("P1|Foe|Rock"));
        var foe = Foe(game, 2, 5);
        var rock = Put(game, Thing("Rock", "{1}", "Artifact"), P1);
        Play(game, "Magma Opus", "{6}{U}{R}");
        Assert.Equal((4, true, true, 2), (20 - Life(game, P1) + game.State.Object(foe).Damage, Tapped(game, foe), Tapped(game, rock), Hand(game)));
        Assert.True(Life(game, P1) < 20 && game.State.Object(foe).Damage > 0);
        Assert.Equal("4/4 Blue Red Creature Elemental", Looks(game, Assert.Single(Tokens(game)).Id));
    }

    [Fact]
    public void Decimate_may_destroy_an_artifact_creature_as_both()
    {
        var game = Start(new Do("Golem|Aura|Swamp"));
        var golem = Put(game, Creature("Golem") with { Types = ["Artifact", "Creature"] }, P1);
        var (aura, land) = (Put(game, Thing("Aura", "{1}", "Enchantment"), P1), Put(game, "Swamp", P1));
        Play(game, "Decimate", "{2}{R}{G}");
        Assert.Equal("Graveyard,Graveyard,Graveyard", Zones(game, golem, aura, land));
    }

    [Fact]
    public void Brass_Squire_attaches_nothing_to_itself()
    {
        var game = Start(new Do("Blade"));
        var it = Put(game, "Brass Squire");
        var blade = Put(game, Creature("Blade") with { Types = ["Artifact", "Creature"], Subtypes = ["Equipment"] }, P0);
        Pay(game, it, "{T}");
        Assert.Equal((Zone.Battlefield, null), (In(game, blade), game.State.Object(blade).AttachedTo));
    }

    [Fact]
    public void Betrayal_at_the_Vault_hits_two_others()
    {
        var game = Start(new Do("Mine|One|Two"));
        var (mine, one, two) = (Mine(game, 3, 9), Foe(game, 2, 9, "One"), Foe(game, 2, 9, "Two"));
        Cast(game, "Betrayal at the Vault");
        Assert.Equal((0, 3, 3), (game.State.Object(mine).Damage, game.State.Object(one).Damage, game.State.Object(two).Damage));
    }

    [Theory]
    [InlineData("{U}{R}", true)]
    [InlineData("{R}{R}", true)]
    [InlineData("{U}{U}", true)]
    [InlineData("{1}{R}", false)]
    [InlineData("{B}{U}", false)]
    public void Magma_Opus_discarded_makes_a_Treasure(string mana, bool enough)
    {
        var game = Start();
        var it = Put(game, "Magma Opus", P0, Zone.Hand);
        Assert.Equal(enough, Offered(game, it, mana));
        if (!enough) return;
        Pay(game, it, mana);
        Assert.Equal((Zone.Graveyard, "Colorless Artifact Treasure"), (In(game, it), Looks(game, Assert.Single(Tokens(game)).Id)));
    }

    [Theory]
    [InlineData(true, 15)]
    [InlineData(false, 16)]
    public void Team_Avatar_strengthens_one_that_attacks_alone(bool alone, int life)
    {
        var game = Start();
        Play(game, "Team Avatar", "{2}{W}");
        var (mine, other) = (Mine(game), Mine(game));
        Mine(game);
        Foe(game);
        Fight(game, alone ? [mine] : [mine, other]);
        Assert.Equal(life, Life(game, P1));
        Assert.Equal(alone ? "5/5" : "2/2", PT(game, mine));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Fact]
    public void Team_Avatar_discarded_deals_damage_for_your_creatures()
    {
        var game = Start(new Do("P1|Foe"));
        var it = Put(game, "Team Avatar", P0, Zone.Hand);
        Mine(game);
        Mine(game);
        Mine(game);
        var foe = Foe(game, 2, 9);
        Pay(game, it, "{2}{W}");
        Assert.Equal((3, Zone.Graveyard, 20), (game.State.Object(foe).Damage, In(game, it), Life(game, P1)));
    }

    [Theory]
    [InlineData(true, Zone.Battlefield)]
    [InlineData(false, Zone.Hand)]
    public void Trumpeting_Carnosaur_discovers_five(bool cast, Zone zone)
    {
        var game = Start(new Do(yes: cast));
        var five = Top(game, Creature("Five", cost: "{4}{G}"));
        var six = Top(game, Creature("Six", cost: "{5}{G}"));
        var land = Top(game, "Swamp");
        var it = Play(game, "Trumpeting Carnosaur", "{4}{R}{R}");
        Assert.Equal((zone, true, "7/6"), (In(game, five), Has(game, it, "Trample"), PT(game, it)));
        Assert.Equal(new[] { six, land }.OrderBy(x => x.Value), game.P0().Library.TakeLast(2).OrderBy(x => x.Value));
    }

    [Theory]
    [InlineData("P1|Foe", 3, 4)]
    [InlineData("P1|Ajani Goldmane", 0, 1)]
    public void Trumpeting_Carnosaur_discarded_hits_a_creature_or_planeswalker(string wants, int damage, int loyalty)
    {
        var game = Start(new Do(wants));
        var it = Put(game, "Trumpeting Carnosaur", P0, Zone.Hand);
        var foe = Foe(game, 2, 9);
        var ajani = Enter(game, "Ajani Goldmane", P1);
        Pay(game, it, "{2}{R}");
        Assert.Equal((damage, loyalty, 20, Zone.Graveyard), (game.State.Object(foe).Damage, Counters(game, ajani, "loyalty"), Life(game, P1), In(game, it)));
    }

    [Fact]
    public void Gideons_Memorial_is_for_creature_tokens_and_planeswalker_spells()
    {
        var game = Start();
        var it = Play(game, "Gideon's Memorial", "{1}{W}");
        var token = Put(game, Creature("Token") with { IsToken = true }, P0);
        var theirs = Put(game, Creature("Token") with { IsToken = true }, P1);
        var mine = Mine(game);
        Assert.Equal(("3/2", "2/2", "2/2"), (PT(game, token), PT(game, theirs), PT(game, mine)));
        Assert.Equal((true, false, false), (Has(game, token, "Vigilance"), Has(game, theirs, "Vigilance"), Has(game, mine, "Vigilance")));
        var ajani = Put(game, "Ajani Goldmane", P0, Zone.Hand);
        var bear = Hold(game, Creature("Cheap", cost: "{G}"));
        Assert.Equal((true, false), (Castable(game, ajani, "{2}{W}"), Castable(game, bear, "")));
        foreach (var color in Colors.All)
            Assert.True(Castable(game, Hold(game, Thing("Walker", $"{{{ManaCost.Symbol(color)}}}", "Planeswalker")), ""));
    }

    [Fact]
    public void Gideons_Memorial_discarded_hits_an_attacker_or_blocker()
    {
        foreach (var blocks in new[] { false, true })
        {
            var game = Start(new Do("Idle|Foe"));
            var it = Put(game, "Gideon's Memorial", P0, Zone.Hand);
            var (foe, idle, mine) = (Foe(game, 1, 4), Foe(game, name: "Idle"), Mine(game, 1, 1, "Other"));
            if (!blocks) Next(game, P1);
            Assert.False(Offered(game, it, "{1}{W}"));
            ObjectId[] attackers = [blocks ? mine : foe];
            Combat(game, Step.BeginCombat, attackers);
            Combat(game, Step.DeclareAttackers, attackers);
            if (blocks) Combat(game, Step.DeclareBlockers, attackers, (foe, mine));
            Pay(game, it, "{1}{W}");
            Assert.Equal("Graveyard,Battlefield,Graveyard", Zones(game, foe, idle, it));
        }
    }

    [Fact]
    public void Steel_Wrecking_Ball_hits_a_creature_or_breaks_an_artifact()
    {
        var game = Start(new Do("P1|Foe|Rock"));
        var foe = Foe(game, 2, 9);
        Play(game, "Steel Wrecking Ball", "{5}");
        Assert.Equal(5, game.State.Object(foe).Damage);
        var rock = Put(game, Thing("Rock", "{1}", "Artifact"), P1);
        var it = Put(game, "Steel Wrecking Ball", P0, Zone.Hand);
        Pay(game, it, "{1}{R}");
        Assert.Equal("Battlefield,Graveyard,Graveyard", Zones(game, foe, rock, it));
    }

    [Fact]
    public void Sureshot_Sower_discarded_destroys_only_a_flier()
    {
        var game = Start(new Do("Foe|Serra Angel"));
        Assert.True(Has(game, Play(game, "Sureshot Sower", "{1}{G}"), "Reach"));
        var it = Put(game, "Sureshot Sower", P0, Zone.Hand);
        var foe = Foe(game);
        Assert.False(Offered(game, it, "{3}{G}"));
        var angel = Put(game, "Serra Angel", P1);
        Pay(game, it, "{3}{G}");
        Assert.Equal("Battlefield,Graveyard,Graveyard", Zones(game, foe, angel, it));
    }

    [Fact]
    public void Ultimo_Civilizations_End_has_the_opponent_sacrifice_twice()
    {
        var game = Start(second: new Do("Worse|Worst"));
        var (better, worse, worst, mine) = (Foe(game, 9, 9, "Better"), Foe(game, name: "Worse"), Foe(game, name: "Worst"), Mine(game));
        var it = Play(game, "Ultimo, Civilization's End", "{4}{B}{B}");
        Assert.Equal(("Battlefield,Graveyard,Battlefield,Battlefield", true), (Zones(game, better, worse, worst, mine), Has(game, it, "Menace")));
        var held = Put(game, "Ultimo, Civilization's End", P0, Zone.Hand);
        Pay(game, held, "{2}{B}");
        Assert.Equal("Battlefield,Graveyard,Battlefield,Graveyard", Zones(game, better, worst, mine, held));
    }

    [Fact]
    public void The_Masters_of_Evil_lead_your_other_Villains()
    {
        var game = Start();
        var (mine, theirs) = (Put(game, Creature("Mine", type: "Villain"), P0), Put(game, Creature("Theirs", type: "Villain"), P1));
        var bear = Mine(game);
        var it = Play(game, "The Masters of Evil", "{5}{B}");
        Assert.Equal(("4/3", "2/2", "2/2", "5/6"), (PT(game, mine), PT(game, theirs), PT(game, bear), PT(game, it)));
    }

    [Fact]
    public void The_Masters_of_Evil_discarded_find_a_Plan()
    {
        var game = Start(new Do("Other|Plan"));
        var plan = Top(game, Thing("Plan", "{B}", "Enchantment") with { Subtypes = ["Plan"] });
        var other = Top(game, Thing("Other", "{B}", "Enchantment"));
        var it = Put(game, "The Masters of Evil", P0, Zone.Hand);
        Pay(game, it, "{1}{B}");
        Assert.Equal("Hand,Library,Graveyard", Zones(game, plan, other, it));
    }

    [Fact]
    public void Radiant_Solar_ventures_for_itself_and_each_nontoken_creature()
    {
        var game = Start(new Do(says: "Goblin"));
        var it = Play(game, "Radiant Solar", "{5}{W}");
        Assert.Equal((1, true, true), (game.P0().DungeonRoom, Has(game, it, "Flying"), Has(game, it, "Lifelink")));
        Foe(game);
        Put(game, Thing("Rock", "{1}", "Artifact"), P0);
        Settle(game);
        Assert.Equal(1, game.P0().DungeonRoom);
        Mine(game);
        Settle(game);
        Assert.Equal((2, 1), (game.P0().DungeonRoom, Tokens(game).Count));
    }

    [Fact]
    public void Radiant_Solar_discarded_ventures_and_gains_three()
    {
        var game = Start();
        var it = Put(game, "Radiant Solar", P0, Zone.Hand);
        Pay(game, it, "{W}");
        Assert.Equal((1, 23, Zone.Graveyard), (game.P0().DungeonRoom, Life(game), In(game, it)));
    }

    [Fact]
    public void Visionarys_Dance_makes_two_Elementals_that_fly()
    {
        var game = Start();
        Play(game, "Visionary's Dance", "{5}{U}{R}");
        Assert.Equal(2, Tokens(game).Count);
        Assert.All(Tokens(game), x => Assert.Equal(("3/3 Blue Red Creature Elemental", true), (Looks(game, x.Id), Has(game, x.Id, "Flying"))));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(1)]
    public void Visionarys_Dance_discarded_takes_one_of_the_top_two(int left)
    {
        var game = Start(new Do("Second"));
        if (left == 1) game.Emit(new LibraryShuffled(P0, []));
        var it = Put(game, "Visionary's Dance", P0, Zone.Hand);
        var second = Top(game, Creature("Second"));
        var first = left == 1 ? second : Top(game, Creature("First"));
        Pay(game, it, "{2}");
        Assert.Equal((left == 1 ? "Hand,Hand" : "Graveyard,Hand", left == 1 ? 0 : 40), (Zones(game, first, second), Library(game)));
    }

    // ---- Life, mills, sacrifices and more besides the discard -------------------------------------------------

    [Fact]
    public void Sinister_Concoction_costs_a_life_a_mill_a_card_and_itself()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Sinister Concoction", "{B}");
        var foe = Foe(game);
        Assert.False(Offered(game, it, "{B}"));
        var held = Hold(game);
        Pay(game, it, "{B}");
        Assert.Equal(("Graveyard,Graveyard,Graveyard", 19, 39, 3), (Zones(game, foe, held, it), Life(game), Library(game), game.P0().Graveyard.Count));
    }

    [Fact]
    public void Bloodsoaked_Altar_makes_a_Demon()
    {
        var game = Start();
        var it = Play(game, "Bloodsoaked Altar", "{4}{B}{B}");
        var held = Hold(game);
        Foe(game);
        Assert.False(Offered(game, it, "{T}"));
        var mine = Mine(game);
        OnlyAsASorcery(game, it, "{T}");
        Pay(game, it, "{T}");
        var token = Assert.Single(Tokens(game)).Id;
        Assert.Equal(("Graveyard,Graveyard", 18, "5/5 Black Creature Demon", true), (Zones(game, held, mine), Life(game), Looks(game, token), Has(game, token, "Flying")));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(2, true)]
    public void Heirloom_Mirror_turns_with_the_third_ritual_counter(int had, bool turns)
    {
        var game = Start(new Do("Dead"));
        var it = Play(game, "Heirloom Mirror // Inherited Fiend", "{1}{B}");
        if (had > 0) Count(game, it, "ritual", had);
        Assert.False(Offered(game, it, "{1}{T}"));
        var held = Hold(game);
        OnlyAsASorcery(game, it, "{1}{T}");
        Pay(game, it, "{1}{T}");
        Assert.Equal((19, 1, 38, 2, Zone.Graveyard), (Life(game), Hand(game), Library(game), game.P0().Graveyard.Count, In(game, held)));
        Assert.Equal((turns ? 0 : 1, turns), (Counters(game, it, "ritual"), game.State.Object(it).Transformed));
        if (!turns) return;
        Assert.Equal(("4/4 Black Creature Demon", true), (Looks(game, it), Has(game, it, "Flying")));
        var dead = Put(game, Creature("Dead"), P1, Zone.Graveyard);
        Pay(game, it, "{2}{B}");
        Assert.Equal((Zone.Exile, "5/5"), (In(game, dead), PT(game, it)));
    }

    [Fact]
    public void Axiom_Engraver_draws_twice()
    {
        var game = Start();
        var it = Play(game, "Axiom Engraver", "{1}{R}");
        Assert.Equal(2, Counters(game, it, "oil"));
        Assert.False(Offered(game, it, "{T}"));
        Hold(game);
        Pay(game, it, "{T}");
        game.Emit(new Untapped(it));
        Assert.Equal((1, 39), (Counters(game, it, "oil"), Library(game)));
        Pay(game, it, "{T}");
        game.Emit(new Untapped(it));
        Assert.Equal((0, 38, 1, false), (Counters(game, it, "oil"), Library(game), Hand(game), Offered(game, it, "{T}")));
    }

    [Theory]
    [InlineData("Boros Guildgate|Island|Swamp", 2)]
    [InlineData("Island", 1)]
    public void Dreamscape_Artist_finds_up_to_two_basic_lands_untapped(string wants, int found)
    {
        var game = Start(new Do(wants));
        var it = Play(game, "Dreamscape Artist", "{1}{U}");
        var (gate, island, swamp) = (Top(game, "Boros Guildgate"), Top(game, "Island"), Top(game, "Swamp"));
        Hold(game);
        Assert.False(Offered(game, it, "{2}{U}{T}"));
        var land = Lands(game, 1, "Plains")[0];
        Pay(game, it, "{2}{U}{T}");
        Assert.Equal((found == 2 ? "Library,Battlefield,Battlefield" : "Library,Battlefield,Library", Zone.Graveyard, false), (Zones(game, gate, island, swamp), In(game, land), Tapped(game, island)));
    }

    [Fact]
    public void Falkenrath_Pit_Fighter_waits_for_an_opponents_loss()
    {
        var game = Start();
        var it = Play(game, "Falkenrath Pit Fighter", "{R}");
        Hold(game);
        Hit(game, it, P0, 1);
        Assert.False(Offered(game, it, "{1}{R}"));
        Hit(game, it, P1, 1);
        Pay(game, it, "{1}{R}");
        Assert.Equal((Zone.Graveyard, 2, 38), (In(game, it), Hand(game), Library(game)));
    }

    [Fact]
    public void Overeager_Apprentice_gives_three_black_at_once()
    {
        var game = Start();
        var it = Play(game, "Overeager Apprentice", "{2}{B}");
        Assert.False(Offered(game, it));
        var held = Hold(game);
        Pay(game, it, settle: false, left: 3);
        Assert.Equal((3, 0, "Graveyard,Graveyard"), (game.P0().Pool.Of(Color.Black), game.State.Stack.Count, Zones(game, it, held)));
    }

    [Fact]
    public void Bog_Witch_makes_three_black_of_one()
    {
        var game = Start();
        var it = Play(game, "Bog Witch", "{2}{B}");
        Assert.False(Offered(game, it, "{B}{T}"));
        var held = Hold(game);
        Pay(game, it, "{B}{T}", settle: false, left: 3);
        Assert.Equal((3, 0, Zone.Graveyard), (game.P0().Pool.Of(Color.Black), game.State.Stack.Count, In(game, held)));
    }

    [Fact]
    public void Insolent_Neonate_is_a_card_for_a_card()
    {
        var game = Start();
        var it = Play(game, "Insolent Neonate", "{R}");
        Assert.Equal((true, false), (Has(game, it, "Menace"), Offered(game, it)));
        var held = Hold(game);
        Pay(game, it);
        Assert.Equal(("Graveyard,Graveyard", 1, 39), (Zones(game, it, held), Hand(game), Library(game)));
    }

    // ---- Spellshapers and their like --------------------------------------------------------------------------

    [Theory]
    [InlineData("Selhoff Entomber", "{T}", "creature")]
    [InlineData("Toymaker", "{1}{T}", "land")]
    [InlineData("Tolarian Sentinel", "{U}{T}", "land")]
    [InlineData("Waterfront Bouncer", "{U}{T}", "land")]
    [InlineData("Undertaker", "{B}{T}", "land")]
    [InlineData("Firefright Mage", "{1}{R}{T}", "land")]
    [InlineData("Netter en-Dal", "{W}{T}", "land")]
    [InlineData("Bola Warrior", "{R}{T}", "land")]
    [InlineData("Goldmeadow Lookout", "{W}{T}", "land")]
    [InlineData("Llanowar Mentor", "{G}{T}", "land")]
    [InlineData("Cloudseeder", "{U}{T}", "land")]
    [InlineData("Skirk Ridge Exhumer", "{B}{T}", "land")]
    [InlineData("Sparkspitter", "{R}{T}", "land")]
    [InlineData("Sliversmith", "{1}{T}", "land")]
    [InlineData("Mercurial Chemister", "{R}{T}", "land")]
    [InlineData("Kris Mage", "{R}{T}", "land")]
    [InlineData("Blaster Mage", "{R}{T}", "land")]
    [InlineData("Hammer Mage", "{R}{T}", "land")]
    [InlineData("Tonic Peddler", "{W}{T}", "land")]
    [InlineData("Sophic Centaur", "{2}{G}{G}{T}", "land")]
    [InlineData("Skirsdag Supplicant", "{B}{T}", "land")]
    [InlineData("Seer of the Last Tomorrow", "{U}{T}", "land")]
    [InlineData("Instigator", "{1}{B}{B}{T}", "land")]
    [InlineData("Trickster Mage", "{U}{T}", "land")]
    [InlineData("Dawnstrider", "{G}{T}", "land")]
    [InlineData("Liliana the Faultless", "{1}{T}", "land")]
    [InlineData("Balloon Peddler", "{U}{T}", "land")]
    [InlineData("Ghost Tactician", "{W}{T}", "land")]
    [InlineData("Cackling Witch", "{B}{T}", "land")]
    [InlineData("Charm Peddler", "{W}{T}", "land")]
    [InlineData("Silverglade Pathfinder", "{1}{G}{T}", "land")]
    [InlineData("Greenseeker", "{G}{T}", "land")]
    [InlineData("Notorious Assassin", "{2}{B}{T}", "land")]
    [InlineData("Vivien's Arkbow", "{T}", "land")]
    [InlineData("Overtaker", "{3}{U}{T}", "land")]
    [InlineData("Urborg Syphon-Mage", "{2}{B}{T}", "land")]
    [InlineData("Fomori Vault", "{3}{T}", "land")]
    [InlineData("Nico Minoru, Runaway", "{2}{R}{T}", "land")]
    [InlineData("Stampede Driver", "{1}{G}{T}", "land")]
    [InlineData("Flowstone Channeler", "{1}{R}{T}", "land")]
    public void No_card_to_discard_no_ability(string name, string mana, string card)
    {
        var game = Start();
        var it = Put(game, name);
        Put(game, Thing("Rock", "{1}", "Artifact"), P0);
        Mine(game);
        Put(game, Creature("Wall", type: "Wall"), P1);
        Put(game, Bear, P0, Zone.Graveyard);
        Hold(game, who: P1);
        Assert.False(Offered(game, it, mana, name == "Fomori Vault" ? "look" : name == "Mercurial Chemister" ? "damage" : ""));
        Hold(game, card);
        Assert.True(Offered(game, it, mana, name == "Fomori Vault" ? "look" : name == "Mercurial Chemister" ? "damage" : ""));
    }

    [Theory]
    [InlineData("Alexi, Zephyr Mage", "{U}{T}")]
    [InlineData("Latulla, Keldon Overseer", "{R}{T}")]
    [InlineData("Greel, Mind Raker", "{B}{T}")]
    [InlineData("Jolrael, Empress of Beasts", "{2}{G}{T}")]
    public void One_card_isnt_two_to_discard(string name, string mana)
    {
        var game = Start();
        var it = Put(game, name);
        Hold(game);
        Assert.False(Offered(game, it, mana));
        Hold(game);
        Assert.True(Offered(game, it, mana));
    }

    [Fact]
    public void Toymaker_animates_an_artifact_for_the_turn()
    {
        var game = Start(new Do("Ornithopter|Rock"));
        var it = Play(game, "Toymaker", "{2}");
        Put(game, "Ornithopter", P1);
        var rock = Put(game, "Mox Pearl", P1);
        game.MoveToZone(rock, Zone.Graveyard);
        rock = Put(game, Thing("Rock", "{4}", "Artifact"), P1);
        Hold(game);
        Pay(game, it, "{1}{T}");
        Assert.Equal("4/4 Colorless Artifact Creature", Looks(game, rock));
        Next(game, P1);
        Assert.Equal("Colorless Artifact", Looks(game, rock));
    }

    [Fact]
    public void Deepwood_Elder_makes_X_lands_Forests()
    {
        var game = Start(new Do("Boros Guildgate|Island|Swamp", number: 2));
        var it = Play(game, "Deepwood Elder", "{G}{G}");
        var (gate, island, swamp) = (Put(game, "Boros Guildgate"), Put(game, "Island", P1), Put(game, "Swamp", P1));
        game.Emit(new Tapped(gate));
        Hold(game);
        Pay(game, it, "{2}{G}{G}{T}", x: true);
        Assert.Equal(("Colorless Land Forest", "Colorless Land Forest", "Colorless Land Swamp"), (Looks(game, gate), Looks(game, island), Looks(game, swamp)));
        Assert.Equal(("G", "G"), (TapsFor(game, gate), TapsFor(game, island)));
        Next(game, P1);
        Assert.Equal(("RW", "U"), (TapsFor(game, gate), TapsFor(game, island)));
    }

    [Fact]
    public void Alexi_Zephyr_Mage_returns_X_creatures_for_two_cards()
    {
        var game = Start(new Do("One|Two|Three", number: 2));
        var it = Play(game, "Alexi, Zephyr Mage", "{3}{U}{U}");
        var (one, two, three) = (Foe(game, name: "One"), Mine(game, name: "Two"), Foe(game, name: "Three"));
        Hold(game);
        Hold(game);
        Pay(game, it, "{2}{U}{T}", x: true);
        Assert.Equal(("Hand,Hand,Battlefield", 1, 1, 2), (Zones(game, one, two, three), Hand(game), Hand(game, P1), game.P0().Graveyard.Count));
    }

    [Theory]
    [InlineData("Tolarian Sentinel", "{3}{U}", true, "Battlefield,Hand,Graveyard")]
    [InlineData("Waterfront Bouncer", "{1}{U}", false, "Hand,Battlefield,Graveyard")]
    public void Tolarian_Sentinel_returns_a_permanent_of_yours_and_Waterfront_Bouncer_a_creature(string name, string cost, bool flying, string zones)
    {
        var game = Start(new Do("Rock|Foe"));
        var it = Play(game, name, cost);
        var foe = Foe(game);
        var rock = Put(game, Thing("Rock", "{1}", "Artifact"), P0);
        var held = Hold(game);
        Pay(game, it, "{U}{T}");
        Assert.Equal((flying, zones), (Has(game, it, "Flying"), Zones(game, foe, rock, held)));
    }

    [Fact]
    public void Undertaker_returns_a_creature_card_of_yours()
    {
        var game = Start(new Do("Discarded|Theirs|Swamp|Dead"));
        var it = Play(game, "Undertaker", "{1}{B}");
        var held = Hold(game, "creature");
        Put(game, Creature("Theirs"), P1, Zone.Graveyard);
        Put(game, "Swamp", P0, Zone.Graveyard);
        Assert.False(Offered(game, it, "{B}{T}"));
        var dead = Put(game, Creature("Dead"), P0, Zone.Graveyard);
        Pay(game, it, "{B}{T}");
        Assert.Equal("Graveyard,Hand", Zones(game, held, dead));
    }

    [Theory]
    [InlineData("Creature", "{G}", 18)]
    [InlineData("Creature", "{R}", 20)]
    [InlineData("Artifact Creature", "{2}", 20)]
    public void Firefright_Mage_leaves_only_red_and_artifact_blockers(string types, string cost, int life)
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Firefright Mage", "{R}");
        var mine = Mine(game);
        var foe = Put(game, Creature("Foe", 0, 9, cost: cost) with { Types = [.. types.Split(' ')] }, P1);
        Hold(game);
        Pay(game, it, "{1}{R}{T}");
        Fight(game, [mine], (foe, mine));
        Assert.Equal(life, Life(game, P1));
    }

    [Fact]
    public void Netter_en_Dal_keeps_a_creature_from_attacking_this_turn()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Netter en-Dal", "{W}");
        var (foe, other) = (Foe(game), Foe(game, 1, 1, "Other"));
        Hold(game);
        Next(game, P1, Step.Upkeep);
        Pay(game, it, "{W}{T}");
        Fight(game, [foe, other]);
        Assert.Equal(19, Life(game));
        Next(game, P0);
        Next(game, P1);
        Fight(game, [foe]);
        Assert.Equal(17, Life(game));
    }

    [Fact]
    public void Bola_Warrior_keeps_a_creature_from_blocking_this_turn()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Bola Warrior", "{1}{R}");
        var (mine, foe) = (Mine(game), Foe(game, 0, 9));
        Hold(game);
        Pay(game, it, "{R}{T}");
        Fight(game, [mine], (foe, mine));
        Assert.Equal(18, Life(game, P1));
        Next(game, P1);
        Next(game, P0);
        game.Emit(new Untapped(mine));
        Fight(game, [mine], (foe, mine));
        Assert.Equal(18, Life(game, P1));
    }

    [Theory]
    [InlineData("Stronghold Machinist", "Lightning Bolt", true)]
    [InlineData("Stronghold Machinist", "Pearl Lake Ancient", false)]
    [InlineData("Stronghold Biologist", "Lightning Bolt", false)]
    [InlineData("Stronghold Biologist", "Serra Angel", true)]
    public void The_Stronghold_counters_spells_of_one_kind(string name, string spell, bool counters)
    {
        var game = Start(new Do(spell), new Do("P0"));
        var it = Play(game, name, "{2}{U}");
        Hold(game);
        if (spell == "Serra Angel") Next(game, P1);
        Assert.False(Offered(game, it, "{U}{U}{T}"));
        var card = Cast(game, spell, P1, settle: false);
        Assert.Equal(counters, Offered(game, it, "{U}{U}{T}"));
        if (!counters) return;
        Pay(game, it, "{U}{U}{T}");
        Assert.Equal((Zone.Graveyard, 20), (In(game, card), Life(game)));
    }

    [Theory]
    [InlineData("Goldmeadow Lookout", "{3}{W}", "{W}{T}", "Goldmeadow Harrier", "1/1 White Creature Kithkin Soldier", "")]
    [InlineData("Llanowar Mentor", "{G}", "{G}{T}", "Llanowar Elves", "1/1 Green Creature Druid Elf", "")]
    [InlineData("Cloudseeder", "{1}{U}", "{U}{T}", "Cloud Sprite", "1/1 Blue Creature Faerie", "Flying")]
    [InlineData("Skirk Ridge Exhumer", "{1}{B}", "{B}{T}", "Festering Goblin", "1/1 Black Creature Goblin Zombie", "")]
    [InlineData("Sparkspitter", "{2}{R}", "{R}{T}", "Spark Elemental", "3/1 Red Creature Elemental", "Trample,Haste")]
    [InlineData("Sliversmith", "{2}", "{1}{T}", "Metallic Sliver", "1/1 Colorless Artifact Creature Sliver", "")]
    public void A_spellshaper_makes_the_token_named(string name, string cost, string mana, string token, string looks, string keywords)
    {
        var game = Start();
        var it = Play(game, name, cost);
        var held = Hold(game);
        Pay(game, it, mana);
        var made = Assert.Single(Tokens(game));
        Assert.Equal((token, looks, Zone.Graveyard, 0), (made.Card.Name, Looks(game, made.Id), In(game, held), made.Card.ManaCost.ManaValue));
        Assert.All(keywords.Split(',', StringSplitOptions.RemoveEmptyEntries), x => Assert.True(Has(game, made.Id, x), x));
        Assert.Equal(name == "Cloudseeder", Has(game, it, "Flying"));
    }

    static ObjectId Made(Game game, string by, string mana)
    {
        var it = Put(game, by);
        Hold(game);
        Pay(game, it, mana);
        var token = Assert.Single(Tokens(game, game.State.Object(it).Controller)).Id;
        game.Emit(new SummoningSicknessCleared(P0));
        return token;
    }

    [Fact]
    public void Goldmeadow_Lookouts_token_taps_a_creature()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        Pay(game, Made(game, "Goldmeadow Lookout", "{W}{T}"), "{W}{T}");
        Assert.True(Tapped(game, foe));
    }

    [Fact]
    public void Llanowar_Mentors_token_taps_for_green()
    {
        var game = Start();
        Assert.Equal("G", TapsFor(game, Made(game, "Llanowar Mentor", "{G}{T}")));
    }

    [Fact]
    public void Cloudseeders_token_blocks_only_fliers()
    {
        var game = Start();
        var sprite = Made(game, "Cloudseeder", "{U}{T}");
        var (foe, angel) = (Foe(game), Put(game, "Serra Angel", P1));
        Next(game, P1);
        Fight(game, [foe], (sprite, foe));
        Assert.Equal((18, Zone.Battlefield), (Life(game), In(game, sprite)));
        Fight(game, [angel], (sprite, angel));
        Assert.Equal(18, Life(game));
    }

    [Fact]
    public void Skirk_Ridge_Exhumers_token_weakens_as_it_dies()
    {
        var game = Start(new Do("Foe"));
        var goblin = Made(game, "Skirk Ridge Exhumer", "{B}{T}");
        var foe = Foe(game, 3, 3);
        Dies(game, goblin);
        Assert.Equal("2/2", PT(game, foe));
        Next(game, P1);
        Assert.Equal("3/3", PT(game, foe));
    }

    [Fact]
    public void Sparkspitters_token_is_sacrificed_at_the_end()
    {
        var game = Start();
        var spark = Made(game, "Sparkspitter", "{R}{T}");
        Fight(game, [spark]);
        Assert.Equal((17, 1), (Life(game, P1), Tokens(game).Count));
        Begin(game, Step.End);
        Assert.Empty(Tokens(game));
    }

    [Theory]
    [InlineData("{X}{1}{B}", 2)]
    [InlineData("", 0)]
    [InlineData("{4}", 4)]
    public void Mercurial_Chemister_deals_the_discarded_mana_value(string cost, int damage)
    {
        var game = Start(new Do("P1|Foe"));
        var it = Play(game, "Mercurial Chemister", "{3}{U}{R}");
        var foe = Foe(game, 2, 9);
        Hold(game, cost == "" ? Named("Swamp") : Thing("Discarded", cost, "Artifact"));
        Pay(game, it, "{R}{T}", "damage");
        Assert.Equal((damage, 20), (game.State.Object(foe).Damage, Life(game, P1)));
        game.Emit(new Untapped(it));
        Pay(game, it, "{U}{T}", "draw");
        Assert.Equal((2, 38), (Hand(game), Library(game)));
    }

    [Theory]
    [InlineData(3, "{3}{R}{T}", 17)]
    [InlineData(0, "{R}{T}", 20)]
    public void Latulla_Keldon_Overseer_deals_X_for_two_cards(int x, string mana, int life)
    {
        var game = Start(new Do("P1", number: x));
        var it = Play(game, "Latulla, Keldon Overseer", "{3}{R}{R}");
        Hold(game);
        Hold(game);
        Hold(game);
        Pay(game, it, mana, x: true);
        Assert.Equal((life, 1), (Life(game, P1), Hand(game)));
    }

    [Fact]
    public void Blaster_Mage_destroys_a_Wall()
    {
        var game = Start(new Do("Foe|Wall"));
        var it = Play(game, "Blaster Mage", "{2}{R}");
        Hold(game);
        var foe = Foe(game);
        Assert.False(Offered(game, it, "{R}{T}"));
        var wall = Put(game, Creature("Wall", type: "Wall"), P1);
        Pay(game, it, "{R}{T}");
        Assert.Equal("Battlefield,Graveyard", Zones(game, foe, wall));
    }

    [Fact]
    public void Hammer_Mage_destroys_all_artifacts_up_to_X()
    {
        var game = Start(new Do(number: 2));
        var it = Play(game, "Hammer Mage", "{1}{R}");
        var (mine, two, three, foe) = (Put(game, Thing("Mine", "{1}", "Artifact"), P0), Put(game, Thing("Two", "{2}", "Artifact"), P1), Put(game, Thing("Three", "{3}", "Artifact"), P1), Foe(game));
        Hold(game);
        Pay(game, it, "{2}{R}{T}", x: true);
        Assert.Equal("Graveyard,Graveyard,Battlefield,Battlefield", Zones(game, mine, two, three, foe));
    }

    [Theory]
    [InlineData(2, "{2}{B}{T}", 1)]
    [InlineData(4, "{4}{B}{T}", 0)]
    public void Greel_Mind_Raker_has_X_cards_discarded_at_random(int x, string mana, int left)
    {
        var asked = new Asked(new Do());
        var game = Start(new Do("P1", number: x), asked);
        var it = Play(game, "Greel, Mind Raker", "{3}{B}{B}");
        Hold(game);
        Hold(game);
        for (var i = 0; i < 3; i++) Hold(game, who: P1);
        Pay(game, it, mana, x: true);
        Assert.Equal((0, left, 3 - left), (Hand(game), Hand(game, P1), game.P1().Graveyard.Count));
        Assert.DoesNotContain(asked.Prompts, x => x.Contains("discard", StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData("Tonic Peddler", "{1}{W}", "{W}{T}", 20, 23)]
    [InlineData("Sophic Centaur", "{3}{G}", "{2}{G}{G}{T}", 24, 20)]
    [InlineData("Skirsdag Supplicant", "{2}{B}", "{B}{T}", 18, 18)]
    [InlineData("Urborg Syphon-Mage", "{2}{B}", "{2}{B}{T}", 22, 18)]
    public void Life_changes_for_a_card_discarded(string name, string cost, string mana, int mine, int theirs)
    {
        var game = Start(new Do("P1"));
        var it = Play(game, name, cost);
        for (var i = 0; i < 3; i++) Hold(game);
        Pay(game, it, mana);
        Assert.Equal((mine, theirs, 2), (Life(game), Life(game, P1), Hand(game)));
    }

    [Fact]
    public void Skirsdag_Supplicant_may_draw_the_game()
    {
        var game = Start();
        var it = Put(game, "Skirsdag Supplicant");
        Hold(game);
        game.Emit(new LifeChanged(P0, -18, "lose"));
        game.Emit(new LifeChanged(P1, -19, "lose"));
        Pay(game, it, "{B}{T}");
        Assert.Equal((true, null), (game.State.Over, game.State.Winner));
    }

    [Fact]
    public void Seer_of_the_Last_Tomorrow_mills_a_player_for_three()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Seer of the Last Tomorrow", "{2}{U}");
        Hold(game);
        Pay(game, it, "{U}{T}");
        Assert.Equal((37, 3, 40), (Library(game, P1), game.P1().Graveyard.Count, Library(game)));
    }

    [Theory]
    [InlineData(true, 16)]
    [InlineData(false, 20)]
    public void Instigator_makes_a_players_creatures_attack(bool used, int life)
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Instigator", "{1}{B}");
        Foe(game);
        Foe(game);
        Hold(game);
        Next(game, P1);
        if (used) Pay(game, it, "{1}{B}{B}{T}");
        Fight(game, []);
        Assert.Equal(life, Life(game));
    }

    [Theory]
    [InlineData("Rock", "untap", true, false, true)]
    [InlineData("Rock", "untap", true, true, false)]
    [InlineData("Foe", "tap", false, true, true)]
    [InlineData("Swamp", "tap", false, true, true)]
    public void Trickster_Mage_taps_or_untaps(string at, string says, bool before, bool after, bool yes)
    {
        var game = Start(new Do($"Aura|{at}", says: says, yes: yes));
        var it = Play(game, "Trickster Mage", "{U}");
        Put(game, Thing("Aura", "{1}", "Enchantment"), P1);
        var what = Put(game, at switch { "Rock" => Thing("Rock", "{1}", "Artifact"), "Foe" => Creature("Foe"), _ => Named("Swamp") }, P1);
        if (before) game.Emit(new Tapped(what));
        Hold(game);
        Pay(game, it, "{U}{T}");
        Assert.Equal(after, Tapped(game, what));
    }

    [Fact]
    public void Dawnstrider_prevents_all_combat_damage_of_the_turn()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Dawnstrider", "{1}{G}");
        var (free, blocked, foe) = (Mine(game), Mine(game), Foe(game));
        Hold(game);
        Pay(game, it, "{G}{T}");
        Fight(game, [free, blocked], (foe, blocked));
        Assert.Equal((20, "Battlefield,Battlefield"), (Life(game, P1), Zones(game, blocked, foe)));
        Cast(game, "Lightning Bolt");
        Assert.Equal(17, Life(game, P1));
        Next(game, P1);
        Fight(game, [foe]);
        Assert.Equal(18, Life(game));
    }

    [Fact]
    public void Liliana_the_Faultless_gains_life_and_shields_another()
    {
        var game = Start(new Do("Liliana the Faultless|Foe|Mine"));
        var it = Play(game, "Liliana the Faultless", "{W}");
        Assert.Equal(20, Life(game));
        Hold(game);
        Foe(game);
        Settle(game);
        Assert.Equal((20, false), (Life(game), Offered(game, it, "{1}{T}")));
        var mine = Mine(game);
        Settle(game);
        Assert.Equal(21, Life(game));
        Enter(game, "Ajani Goldmane");
        Assert.Equal(22, Life(game));
        Pay(game, it, "{1}{T}");
        Assert.Equal((true, false), (Has(game, mine, "Hexproof"), Has(game, it, "Hexproof")));
        Next(game, P1);
        Assert.False(Has(game, mine, "Hexproof"));
    }

    [Fact]
    public void Liliana_the_Faultless_shields_a_planeswalker_too()
    {
        var game = Start(new Do("Ajani Goldmane"));
        var it = Put(game, "Liliana the Faultless");
        var ajani = Enter(game, "Ajani Goldmane");
        Hold(game);
        Pay(game, it, "{1}{T}");
        Assert.True(Has(game, ajani, "Hexproof"));
    }

    [Theory]
    [InlineData("Balloon Peddler", "{2}{U}", "{U}{T}", 0, "2/2", "Flying")]
    [InlineData("Flowstone Channeler", "{2}{R}", "{1}{R}{T}", 0, "3/1", "Haste")]
    [InlineData("Cackling Witch", "{1}{B}", "{3}{B}{T}", 3, "5/2", "")]
    [InlineData("Cackling Witch", "{1}{B}", "{B}{T}", 0, "2/2", "")]
    public void A_target_creature_changes_until_end_of_turn(string name, string cost, string mana, int x, string then, string keyword)
    {
        var game = Start(new Do("Foe", number: x));
        var it = Play(game, name, cost);
        var foe = Foe(game);
        Hold(game);
        Pay(game, it, mana, x: name == "Cackling Witch");
        Assert.Equal((then, keyword), (PT(game, foe), string.Join(",", Now(game, foe).Keywords)));
        Next(game, P1);
        Assert.Equal(("2/2", ""), (PT(game, foe), string.Join(",", Now(game, foe).Keywords)));
    }

    [Theory]
    [InlineData("Ghost Tactician", "{4}{W}", "{W}{T}", "3/2", "3/5", false)]
    [InlineData("Stampede Driver", "{G}", "{1}{G}{T}", "3/3", "2/2", true)]
    public void Your_creatures_of_the_moment_are_stronger_until_end_of_turn(string name, string cost, string mana, string mine, string itself, bool trample)
    {
        var game = Start();
        var it = Play(game, name, cost);
        var (one, foe) = (Mine(game), Foe(game));
        Hold(game);
        Pay(game, it, mana);
        var late = Mine(game);
        Assert.Equal((mine, itself, "2/2", "2/2"), (PT(game, one), PT(game, it), PT(game, foe), PT(game, late)));
        Assert.Equal((trample, trample, false), (Has(game, one, "Trample"), Has(game, it, "Trample"), Has(game, late, "Trample")));
        Next(game, P1);
        Assert.Equal(("2/2", false), (PT(game, one), Has(game, one, "Trample")));
    }

    [Fact]
    public void Charm_Peddler_prevents_one_sources_next_damage_to_the_creature()
    {
        var game = Start(new Do("Gun|Mine"));
        var it = Play(game, "Charm Peddler", "{W}");
        var (mine, red, other) = (Mine(game, 2, 9), Put(game, Thing("Gun", "{2}", "Artifact"), P1), Foe(game, name: "Other"));
        Hold(game);
        Pay(game, it, "{W}{T}");
        Hit(game, red, P0, 1);
        Hit(game, other, mine, 1);
        Assert.Equal((19, 1), (Life(game), game.State.Object(mine).Damage));
        Hit(game, red, mine, 4);
        Assert.Equal(1, game.State.Object(mine).Damage);
        Hit(game, red, mine, 4);
        Assert.Equal(5, game.State.Object(mine).Damage);
    }

    [Theory]
    [InlineData("Silverglade Pathfinder", "{1}{G}", "{1}{G}{T}", Zone.Battlefield, true)]
    [InlineData("Greenseeker", "{G}", "{G}{T}", Zone.Hand, false)]
    public void Silverglade_Pathfinder_and_Greenseeker_find_a_basic_land(string name, string cost, string mana, Zone zone, bool tapped)
    {
        var game = Start(new Do("Boros Guildgate|Island"));
        var it = Play(game, name, cost);
        var (gate, island) = (Top(game, "Boros Guildgate"), Top(game, "Island"));
        Hold(game);
        Pay(game, it, mana);
        Assert.Equal((Zone.Library, zone, tapped, 41), (In(game, gate), In(game, island), Tapped(game, island), Library(game)));
    }

    [Fact]
    public void Jolrael_Empress_of_Beasts_makes_a_players_lands_creatures()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Jolrael, Empress of Beasts", "{3}{G}{G}");
        var (gate, mine) = (Put(game, "Boros Guildgate", P1), Lands(game, 1)[0]);
        Hold(game);
        Hold(game);
        Pay(game, it, "{2}{G}{T}");
        var late = Put(game, "Plains", P1);
        Assert.Equal(("3/3 Colorless Creature Land Gate", "RW", "Colorless Land Island", "Colorless Land Plains"), (Looks(game, gate), TapsFor(game, gate), Looks(game, mine), Looks(game, late)));
        Next(game, P1);
        Assert.Equal("Colorless Land Gate", Looks(game, gate));
    }

    [Fact]
    public void Jaya_Ballard_Task_Mage_destroys_a_blue_permanent()
    {
        var game = Start(new Do("Foe|Blue"));
        var it = Play(game, "Jaya Ballard, Task Mage", "{1}{R}{R}");
        Hold(game);
        var foe = Foe(game);
        Assert.False(Offered(game, it, "{R}{T}", "destroy"));
        var blue = Put(game, Thing("Blue", "{U}", "Enchantment"), P1);
        Pay(game, it, "{R}{T}", "destroy");
        Assert.Equal("Battlefield,Graveyard", Zones(game, foe, blue));
    }

    [Theory]
    [InlineData(true, Zone.Graveyard)]
    [InlineData(false, Zone.Battlefield)]
    public void Jaya_Ballard_Task_Mage_burns_past_regeneration(bool jaya, Zone zone)
    {
        var game = Start(new Do("Foe"), new Do("Foe"));
        var it = Put(game, "Jaya Ballard, Task Mage");
        var foe = Foe(game, 3, 3);
        Hold(game);
        Shield(game);
        if (jaya) Pay(game, it, "{1}{R}{T}", "3 damage");
        else Cast(game, "Lightning Bolt");
        Assert.Equal((zone, 20), (In(game, foe), Life(game, P1)));
    }

    /// <summary>The other player regenerates what they want.</summary>
    static void Shield(Game game) => Pay(game, Put(game, "Broken Fall", P1), by: P1);

    [Fact]
    public void Jaya_Ballard_Task_Mage_burns_everything_for_six()
    {
        var game = Start();
        var it = Put(game, "Jaya Ballard, Task Mage");
        var (mine, foe) = (Mine(game, 2, 6), Foe(game, 2, 7));
        Hold(game);
        Pay(game, it, "{5}{R}{R}{T}", "6 damage");
        Assert.Equal(("Graveyard,Graveyard,Battlefield", 6, 14, 14), (Zones(game, it, mine, foe), game.State.Object(foe).Damage, Life(game), Life(game, P1)));
    }

    [Fact]
    public void Notorious_Assassin_destroys_a_nonblack_creature_past_regeneration()
    {
        var game = Start(new Do("Black|Foe"), new Do("Foe"));
        var it = Play(game, "Notorious Assassin", "{3}{B}");
        var (black, foe) = (Foe(game, name: "Black", cost: "{B}"), Foe(game));
        Shield(game);
        Hold(game);
        Pay(game, it, "{2}{B}{T}");
        Assert.Equal("Battlefield,Graveyard", Zones(game, black, foe));
    }

    [Theory]
    [InlineData(3, "{3}{T}", true)]
    [InlineData(2, "{2}{T}", false)]
    public void Viviens_Arkbow_puts_a_creature_of_the_top_X(int x, string mana, bool found)
    {
        var game = Start(new Do("Deep|Four|Rock|Three", number: x));
        var it = Play(game, "Vivien's Arkbow", "{1}{G}");
        var deep = Top(game, Creature("Deep", cost: "{G}"));
        var (rock, four, three) = (Top(game, Thing("Rock", "{1}", "Artifact")), Top(game, Creature("Four", cost: "{3}{G}")), Top(game, Creature("Three", cost: "{2}{G}")));
        Hold(game);
        Pay(game, it, mana, x: true);
        var library = game.P0().Library;
        Assert.Equal((found ? Zone.Battlefield : Zone.Library, found ? deep : rock), (In(game, three), library[0]));
        Assert.Equal((found ? new[] { rock, four } : [four, three]).OrderBy(x => x.Value), library.TakeLast(2).OrderBy(x => x.Value));
    }

    [Theory]
    [InlineData(true, 1, 2)]
    [InlineData(true, 0, 0)]
    [InlineData(false, 1, 1)]
    public void Invasion_of_Mercadia_may_swap_a_card_for_two(bool yes, int held, int hand)
    {
        var game = Start(new Do(yes: yes));
        for (var i = 0; i < held; i++) Hold(game);
        var it = Play(game, "Invasion of Mercadia // Kyren Flamewright", "{1}{R}");
        Assert.Equal((Zone.Battlefield, hand, hand == 2 ? 38 : 40), (In(game, it), Hand(game), Library(game)));
    }

    [Fact]
    public void Invasion_of_Mercadia_defeated_is_Kyren_Flamewright()
    {
        var game = Start();
        var it = Put(game, "Invasion of Mercadia // Kyren Flamewright");
        Settle(game);
        var mine = Mine(game, 9, 9);
        game.DealDamage(mine, TargetRef.Of(it), 4, true);
        Settle(game);
        Assert.Equal("3/3 Red Creature Goblin Spellshaper", Looks(game, it));
        game.Emit(new SummoningSicknessCleared(P0));
        Hold(game);
        Pay(game, it, "{2}{R}{T}");
        Assert.Equal(2, Tokens(game).Count);
        Assert.All(Tokens(game), x => Assert.Equal(("2/1 Blue Red Creature Elemental", true), (Looks(game, x.Id), Has(game, x.Id, "Haste"))));
        Assert.Equal(("10/9", "4/3"), (PT(game, mine), PT(game, it)));
        Next(game, P1);
        Assert.Equal(("9/9", "1/1", false), (PT(game, mine), PT(game, Tokens(game)[0].Id), Has(game, mine, "Haste")));
    }

    [Fact]
    public void Avenger_en_Dal_exiles_an_attacker_for_its_toughness()
    {
        var game = Start(new Do("Idle|Foe"));
        var it = Play(game, "Avenger en-Dal", "{1}{W}");
        var (idle, foe) = (Foe(game, name: "Idle"), Foe(game, 2, 5));
        Hold(game);
        Next(game, P1);
        Assert.False(Offered(game, it, "{2}{W}{T}"));
        Combat(game, Step.BeginCombat, [foe]);
        Combat(game, Step.DeclareAttackers, [foe]);
        Pay(game, it, "{2}{W}{T}");
        Assert.Equal(("Battlefield,Exile", 20, 25), (Zones(game, idle, foe), Life(game), Life(game, P1)));
    }

    [Fact]
    public void Overtaker_borrows_a_creature_ready_to_attack()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Overtaker", "{1}{U}");
        var foe = Foe(game);
        game.Emit(new Tapped(foe));
        Hold(game);
        Pay(game, it, "{3}{U}{T}");
        Assert.Equal((P0, false, true), (game.State.Object(foe).Controller, Tapped(game, foe), Has(game, foe, "Haste")));
        Fight(game, [foe]);
        Assert.Equal(18, Life(game, P1));
        Next(game, P1);
        Assert.Equal((P1, false), (game.State.Object(foe).Controller, Has(game, foe, "Haste")));
    }

    [Theory]
    [InlineData(2, "Library,Hand,Library")]
    [InlineData(0, "Library,Library,Library")]
    public void Fomori_Vault_looks_as_deep_as_your_artifacts(int artifacts, string zones)
    {
        var game = Start(new Do("Third|Second"));
        var it = PlayLand(game, "Fomori Vault");
        Assert.Equal("C", TapsFor(game, it));
        for (var i = 0; i < artifacts; i++) Put(game, Thing("Rock", "{1}", "Artifact"), P0);
        Put(game, Thing("Rock", "{1}", "Artifact"), P1);
        var (third, second, first) = (Top(game, Creature("Third")), Top(game, Creature("Second")), Top(game, Creature("First")));
        Hold(game);
        Pay(game, it, "{3}{T}", "look");
        Assert.Equal((zones, artifacts == 2 ? third : first), (Zones(game, first, second, third), game.P0().Library[0]));
        if (artifacts == 2) Assert.Equal(first, game.P0().Library[^1]);
    }

    [Theory]
    [InlineData(true, Zone.Battlefield, 18)]
    [InlineData(false, Zone.Exile, 20)]
    public void Nico_Minoru_Runaway_casts_the_first_nonland_card(bool yes, Zone zone, int life)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Nico Minoru, Runaway", "{3}{R}");
        Assert.Equal(20, Life(game, P1));
        var (next, spell, land) = (Top(game, Creature("Next")), Top(game, Creature("Spell", cost: "{7}{G}")), Top(game, "Swamp"));
        Hold(game);
        Pay(game, it, "{2}{R}{T}");
        Assert.Equal(("Exile,Library", zone, life), (Zones(game, land, next), In(game, spell), Life(game, P1)));
    }

    // ---- From the graveyard -----------------------------------------------------------------------------------

    [Fact]
    public void Advanced_Stitchwing_comes_back_tapped_for_two_cards()
    {
        var game = Start();
        var it = Play(game, "Advanced Stitchwing", "{3}{U}{U}");
        Hold(game);
        Hold(game);
        Assert.Equal((true, false), (Has(game, it, "Flying"), Offered(game, it, "{2}{U}")));
        Dies(game, it);
        Pay(game, it, "{2}{U}");
        Assert.Equal((Zone.Battlefield, true, 0), (In(game, it), Tapped(game, it), Hand(game)));
        Dies(game, it);
        Hold(game);
        Assert.False(Offered(game, it, "{2}{U}"));
    }

    [Fact]
    public void Undead_Gladiator_returns_only_in_your_upkeep_and_cycles()
    {
        var game = Start();
        var it = Play(game, "Undead Gladiator", "{1}{B}{B}");
        Hold(game);
        Dies(game, it);
        Assert.False(Offered(game, it, "{1}{B}"));
        Next(game, P1, Step.Upkeep);
        Assert.False(Offered(game, it, "{1}{B}"));
        Next(game, P0, Step.Upkeep);
        Pay(game, it, "{1}{B}");
        Assert.Equal((Zone.Hand, 1, 1), (In(game, it), Hand(game), game.P0().Graveyard.Count));
        Pay(game, it, "{1}{B}");
        Assert.Equal((Zone.Graveyard, 1, 39), (In(game, it), Hand(game), Library(game)));
    }

    [Fact]
    public void Gastal_Thrillroller_attacks_as_it_enters_and_needs_a_crew_later()
    {
        var game = Start();
        var it = Put(game, "Gastal Thrillroller", P0, Zone.Hand);
        Pool(game, "{2}{R}");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == it), P0);
        Settle(game);
        Assert.Equal(("4/2 Red Artifact Creature Vehicle", true), (Looks(game, it), Has(game, it, "Trample") && Has(game, it, "Haste")));
        Fight(game, [it]);
        Assert.Equal(16, Life(game, P1));
        Next(game, P1);
        Assert.Equal("Red Artifact Vehicle", Looks(game, it));
        var mine = Mine(game);
        Pay(game, it, "", "crew");
        Assert.Equal((true, "4/2 Red Artifact Creature Vehicle"), (Tapped(game, mine), Looks(game, it)));
    }

    [Fact]
    public void Gastal_Thrillroller_returns_once_with_a_finality_counter()
    {
        var game = Start();
        var it = Put(game, "Gastal Thrillroller", P0, Zone.Graveyard);
        Assert.False(Offered(game, it, "{2}{R}"));
        Hold(game);
        OnlyAsASorcery(game, it, "{2}{R}");
        Pay(game, it, "{2}{R}");
        Assert.Equal((Zone.Battlefield, 1, 0, true), (In(game, it), Counters(game, it, "finality"), Hand(game), Now(game, it).IsCreature));
        Dies(game, it);
        Assert.Equal(Zone.Exile, In(game, it));
    }
}
