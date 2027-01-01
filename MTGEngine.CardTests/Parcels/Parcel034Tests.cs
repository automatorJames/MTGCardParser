namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 034: spells that bring cards back from graveyards, put permanents into hands and libraries, forbid spells for a turn, and choose as they resolve.</summary>
public sealed class Parcel034Tests : CardPlay
{
    static CardDefinition Body(string name, int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}", string keywords = "") =>
        Creature(name, power, toughness, type, cost) with { Subtypes = [.. type.Split(' ')], Keywords = [.. keywords.Split(' ', StringSplitOptions.RemoveEmptyEntries)] };

    static ObjectId Mine(Game game, int power = 2, int toughness = 2, string name = "Mine", string type = "Bear", string cost = "{1}{G}", string keywords = "") => Put(game, Body(name, power, toughness, type, cost, keywords), P0);

    static ObjectId Foe(Game game, int power = 2, int toughness = 2, string name = "Foe", string type = "Bear", string cost = "{1}{G}", string keywords = "") => Put(game, Body(name, power, toughness, type, cost, keywords), P1);

    static CardDefinition Rock(string name = "Rock", string cost = "{1}") => Thing(name, cost, "Artifact");

    static CardDefinition Aura(string name = "Aurora", string cost = "{2}{W}") => Thing(name, cost, "Enchantment");

    /// <summary>An instant that does nothing, to be cast at any time.</summary>
    static CardDefinition Spark(string name = "Spark", string cost = "{1}") => Thing(name, cost, "Instant") with { Colors = [.. ManaCost.Parse(cost).Colored.Keys] };

    static CardDefinition Rite(string name = "Rite", string cost = "{1}") => Thing(name, cost, "Sorcery");

    static ObjectId Bury(Game game, CardDefinition card, PlayerId? who = null) => Put(game, card, who ?? P0, Zone.Graveyard);

    static ObjectId Hold(Game game, CardDefinition card, PlayerId? who = null) => Put(game, card, who ?? P0, Zone.Hand);

    static ObjectId[] Lands(Game game, int count, string name = "Forest", PlayerId? who = null) => [.. Enumerable.Range(0, count).Select(_ => Put(game, name, who))];

    /// <summary>Puts these on top of a library, the first of them topmost.</summary>
    static ObjectId[] Stack(Game game, PlayerId who, params CardDefinition[] cards) => [.. cards.Reverse().Select(x => Top(game, x, who)).ToList().AsEnumerable().Reverse()];

    static string Names(Game game, IEnumerable<ObjectId> ids) => string.Join("|", ids.Select(x => game.State.Object(x).Card.Name));

    static string Sorted(Game game, IEnumerable<ObjectId> ids) => string.Join("|", ids.Select(x => game.State.Object(x).Card.Name).Order(StringComparer.Ordinal));

    static string OnTop(Game game, int count, PlayerId? of = null) => Names(game, game.State.Player(of ?? P0).Library.Take(count));

    static string AtBottom(Game game, int count, PlayerId? of = null) => Sorted(game, game.State.Player(of ?? P0).Library.TakeLast(count));

    static string InHand(Game game, PlayerId? of = null) => Sorted(game, game.State.Player(of ?? P0).Hand);

    static string Graveyard(Game game, PlayerId? of = null) => Sorted(game, game.State.Player(of ?? P0).Graveyard);

    static string Board(Game game, PlayerId? of = null) => Sorted(game, game.State.Battlefield.Where(x => x.Controller == (of ?? P0)).Select(x => x.Id));

    static string Lives(Game game) => $"{Life(game)}:{Life(game, P1)}";

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static PlayerId Whose(Game game, ObjectId id) => game.State.Object(id).Controller;

    static string Made(Game game, PlayerId? of = null) => string.Join("; ", Tokens(game, of).Select(x => Looks(game, x.Id)).Order());

    static void Give(Game game, ObjectId id, PlayerId to)
    {
        game.Emit(new ControlChanged(id, to));
        Settle(game);
    }

    /// <summary>Leaves this many cards in a library.</summary>
    static void Deplete(Game game, int left = 0, PlayerId? of = null)
    {
        foreach (var id in game.State.Player(of ?? P0).Library.Skip(left).ToList()) game.MoveToZone(id, Zone.Exile);
    }

    /// <summary>From now on this player answers so.</summary>
    static void Wants(Game game, string wants = "", PlayerId? who = null, string no = null, int? number = null, string says = null, bool yes = true, bool few = false) =>
        ((IDecisionMaker[])typeof(Game).GetField("_agents", Hidden).GetValue(game))[(who ?? P0).Value] = new Do(wants, no, number, says, yes, few);

    /// <summary>Answers as another does, and keeps the names of what was offered at each choice among objects.</summary>
    sealed class Noting(IDecisionMaker by) : IDecisionMaker
    {
        public List<string> Offered { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseTargets targets)
                Offered.Add(string.Join("|", targets.Candidates.Select(x => x.IsPlayer ? "P" + x.Player.Value.Value : state.Object(x.Object.Value).Card.Name).Order(StringComparer.Ordinal)));
            return by.Decide(state, decision);
        }
    }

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

    static CastSpell Way(Game game, ObjectId card, string mana, string way = null, PlayerId? by = null)
    {
        var who = by ?? P0;
        Pool(game, mana, who);
        game.Emit(new PriorityGiven(who));
        return game.LegalActions(who).OfType<CastSpell>().FirstOrDefault(x => x.Card == card
            && (way switch { null => x.Alternative == -1, "back" => x.Alternative == Game.BackFaceCast, "fused" => x.Alternative == Game.FusedCast, _ => Game.AlternativeName(x.Alternative) == way }));
    }

    /// <summary>
    /// Casts a card with just this mana in the pool, whatever part of it is for {X}, in the way named ("with escape", "back", "fused"); <paramref name="exact"/>
    /// also sees that less isn't enough.
    /// </summary>
    static ObjectId Spend(Game game, ObjectId card, string mana, string way = null, PlayerId? by = null, bool settle = true, bool exact = false)
    {
        var who = by ?? P0;
        if (exact)
            foreach (var less in TooLittle(mana)) Assert.Null(Way(game, card, less, way, who));
        var cast = Way(game, card, mana, way, who);
        Assert.NotNull(cast);
        game.Take(cast, who);
        Assert.Equal(0, game.State.Player(who).Pool.Total);
        if (settle) Settle(game);
        return card;
    }

    static ObjectId Spend(Game game, string card, string mana, string way = null, PlayerId? by = null, bool settle = true, bool exact = false) => Spend(game, Hold(game, Named(card), by), mana, way, by, settle, exact);

    /// <summary>Activates an ability of a creature that regenerates, for the player who has it.</summary>
    static ObjectId Regenerating(Game game, string name, PlayerId who)
    {
        var id = Put(game, name, who);
        Use(game, id, "", who);
        return id;
    }

    /// <summary>Casts a spell that the other player answers with a Counterspell.</summary>
    static ObjectId Opposed(Game game, CardDefinition card)
    {
        var id = Cast(game, card, settle: false);
        Cast(game, "Counterspell", P1);
        return id;
    }

    [Fact]
    public void Ever_After_brings_back_two_creatures_as_black_Zombies_and_goes_to_the_bottom()
    {
        var notes = new Noting(new Do("Dead|Golem|Third"));
        var game = Start(notes);
        ObjectId[] cards = [Bury(game, Body("Dead")), Bury(game, Thing("Golem", "{3}", "Artifact", "Creature") with { Subtypes = ["Golem"] }), Bury(game, Body("Third")), Bury(game, Rock()), Bury(game, Body("Theirs"), P1)];
        var it = Play(game, "Ever After", "{4}{B}{B}");
        Assert.Equal("Dead|Golem|Third", notes.Offered[0]);
        Assert.Equal(("2/2 Black Green Creature Bear Zombie", "2/2 Black Artifact Creature Golem Zombie", Zone.Graveyard), (Looks(game, cards[0]), Looks(game, cards[1]), In(game, cards[2])));
        Assert.Equal(it, game.P0().Library.Last());
        Turn(game, P1);
        Assert.Equal("2/2 Black Green Creature Bear Zombie", Looks(game, cards[0]));
        game.MoveToZone(cards[0], Zone.Hand);
        game.MoveToZone(cards[0], Zone.Battlefield);
        Assert.Equal("2/2 Green Creature Bear", Looks(game, cards[0]));
    }

    [Fact]
    public void Ever_After_without_a_target_still_goes_to_the_bottom()
    {
        var game = Start();
        var it = Play(game, "Ever After", "{4}{B}{B}");
        Assert.Equal((it, 41), (game.P0().Library.Last(), Library(game)));
    }

    [Fact]
    public void Chaoslace_reddens_a_permanent_for_good()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, cost: "{W}{U}");
        Play(game, "Chaoslace", "{R}");
        Turn(game, P1);
        Assert.Equal("2/2 Red Creature Bear", Looks(game, foe));
    }

    [Fact]
    public void Chaoslace_reddens_a_spell_and_the_permanent_it_becomes()
    {
        var game = Start(new Do("Body"));
        var spell = Cast(game, Body("Body"), settle: false);
        Spend(game, "Chaoslace", "{R}", settle: false);
        ResolveTop(game);
        Assert.Equal((Zone.Stack, "Red"), (In(game, spell), string.Join(" ", Now(game, spell).Colors)));
        Settle(game);
        Assert.Equal("2/2 Red Creature Bear", Looks(game, spell));
    }

    [Theory]
    [InlineData(true, 20)]
    [InlineData(false, 18)]
    public void Valor_Made_Real_lets_one_creature_block_them_all_for_a_turn(bool cast, int life)
    {
        var game = Start(new Do("Wall"));
        var wall = Mine(game, 0, 9, "Wall");
        ObjectId[] foes = [Foe(game, 1, 1), Foe(game, 1, 1), Foe(game, 1, 1)];
        Turn(game, P1);
        if (cast) Play(game, "Valor Made Real", "{W}");
        Fight(game, foes, [.. foes.Select(x => (wall, x))]);
        Assert.Equal((life, life - 17), (Life(game), Damage(game, wall)));
        Turn(game, P0);
        Turn(game, P1, Step.Untap, Step.Main1);
        Fight(game, foes, [.. foes.Select(x => (wall, x))]);
        Assert.Equal((life - 2, 1), (Life(game), Damage(game, wall)));
    }

    [Theory]
    [InlineData("cast", Zone.Graveyard)]
    [InlineData("not cast", Zone.Battlefield)]
    [InlineData("cast the turn before", Zone.Battlefield)]
    public void Gravebind_stops_regeneration_for_a_turn(string how, Zone zone)
    {
        var game = Start(new Do("Drudge Skeletons"));
        var it = Put(game, "Drudge Skeletons", P1);
        if (how == "cast the turn before")
        {
            Play(game, "Gravebind", "{B}");
            Turn(game, P1);
        }
        Use(game, it, "", P1);
        if (how == "cast") Play(game, "Gravebind", "{B}");
        Cast(game, "Murder");
        Assert.Equal(zone, In(game, it));
    }

    [Fact]
    public void Gravebind_draws_a_card_in_the_next_upkeep()
    {
        var game = Start();
        Foe(game);
        Play(game, "Gravebind", "{B}");
        Assert.Equal(0, Hand(game));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal((1, 0), (Hand(game), Hand(game, P1)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(1, Hand(game));
    }

    [Theory]
    [InlineData("Incinerate", "{1}{R}", 3, Zone.Graveyard)]
    [InlineData("Engulfing Flames", "{R}", 1, Zone.Graveyard)]
    [InlineData("Lightning Bolt", "{R}", 3, Zone.Battlefield)]
    public void Burnt_by_it_a_creature_cannot_be_regenerated_this_turn(string card, string mana, int damage, Zone zone)
    {
        var game = Start(new Do("Skeletal Wurm"));
        var wurm = Regenerating(game, "Skeletal Wurm", P1);
        Play(game, card, mana);
        Assert.Equal((Zone.Battlefield, damage), (In(game, wurm), Damage(game, wurm)));
        Cast(game, "Murder");
        Assert.Equal(zone, In(game, wurm));
    }

    [Theory]
    [InlineData("Incinerate", "{1}{R}", Zone.Battlefield)]
    [InlineData("Engulfing Flames", "{R}", Zone.Graveyard)]
    public void Of_damage_prevented_only_Engulfing_Flames_stops_regeneration(string card, string mana, Zone zone)
    {
        var game = Start(new Do("Skeletal Wurm"), new Do("Skeletal Wurm", says: "prevent"));
        var wurm = Regenerating(game, "Skeletal Wurm", P1);
        Cast(game, "Healing Salve", P1);
        Play(game, card, mana);
        Assert.Equal(0, Damage(game, wurm));
        Cast(game, "Murder");
        Assert.Equal(zone, In(game, wurm));
    }

    [Fact]
    public void Incinerate_burns_a_player_or_kills_past_a_shield()
    {
        var game = Start(new Do("P1"));
        var it = Regenerating(game, "Drudge Skeletons", P1);
        Play(game, "Incinerate", "{1}{R}");
        Assert.Equal(("20:17", Zone.Battlefield), (Lives(game), In(game, it)));
        Wants(game, "Drudge Skeletons");
        Play(game, "Incinerate", "{1}{R}");
        Assert.Equal(("20:17", Zone.Graveyard), (Lives(game), In(game, it)));
    }

    [Fact]
    public void Flamebreak_burns_players_and_all_that_does_not_fly_past_regeneration()
    {
        var game = Start();
        var (skeletons, wurm) = (Regenerating(game, "Drudge Skeletons", P1), Regenerating(game, "Skeletal Wurm", P1));
        var (mine, flier, big) = (Mine(game), Foe(game, name: "Flier", keywords: "Flying"), Mine(game, 4, 4));
        Play(game, "Flamebreak", "{R}{R}{R}");
        Assert.Equal(("17:17", "Graveyard,Graveyard,Battlefield,Battlefield,Battlefield"), (Lives(game), Zones(game, mine, skeletons, flier, big, wurm)));
        Assert.Equal((0, 3, 3), (Damage(game, flier), Damage(game, big), Damage(game, wurm)));
        Wants(game, "Skeletal Wurm");
        Cast(game, "Murder");
        Assert.Equal(Zone.Graveyard, In(game, wurm));
    }

    [Fact]
    public void Engulfing_Flames_burns_again_from_the_graveyard()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 5, 5);
        var it = Play(game, "Engulfing Flames", "{R}");
        Assert.Equal((1, Zone.Graveyard), (Damage(game, foe), In(game, it)));
        Spend(game, it, "{3}{R}", "with flashback", exact: true);
        Assert.Equal((2, Zone.Exile), (Damage(game, foe), In(game, it)));
    }

    [Fact]
    public void Overmaster_protects_the_next_instant_or_sorcery_and_no_other()
    {
        var game = Start(new Do("P1"));
        Play(game, "Overmaster", "{R}");
        Assert.Equal(1, Hand(game));
        Assert.Equal(Zone.Graveyard, In(game, Opposed(game, Bear)));
        Opposed(game, Named("Lightning Bolt"));
        Assert.Equal(17, Life(game, P1));
        Opposed(game, Named("Lightning Bolt"));
        Assert.Equal(17, Life(game, P1));
    }

    [Theory]
    [InlineData("Overmaster", "{R}")]
    [InlineData("Insist", "{G}")]
    public void It_protects_nothing_in_a_later_turn(string card, string mana)
    {
        var game = Start(new Do("P1"));
        Play(game, card, mana);
        Turn(game, P1);
        Turn(game, P0);
        Opposed(game, Named("Lightning Bolt"));
        Assert.Equal((20, Zone.Graveyard), (Life(game, P1), In(game, Opposed(game, Bear))));
    }

    [Fact]
    public void Insist_protects_the_next_creature_spell_and_no_other()
    {
        var game = Start(new Do("P1"));
        Play(game, "Insist", "{G}");
        Assert.Equal(1, Hand(game));
        Opposed(game, Named("Lightning Bolt"));
        Assert.Equal(20, Life(game, P1));
        Assert.Equal((Zone.Battlefield, Zone.Graveyard), (In(game, Opposed(game, Bear)), In(game, Opposed(game, Bear))));
    }

    [Theory]
    [InlineData(5, 1, "Battlefield")]
    [InlineData(2, 2, "Graveyard")]
    public void Call_In_a_Professional_burns_past_shield_counters(int toughness, int shields, string zone)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 2, toughness);
        Count(game, foe, "shield", shields);
        Play(game, "Call In a Professional", "{2}{R}");
        Assert.Equal(zone, Zones(game, foe));
        if (toughness == 5) Assert.Equal((3, 0), (Damage(game, foe), Counters(game, foe, "shield")));
    }

    [Fact]
    public void Call_In_a_Professional_forbids_gaining_life_and_preventing_damage_for_a_turn()
    {
        var game = Start(new Do("P1"));
        var mine = Mine(game);
        Play(game, "Call In a Professional", "{2}{R}");
        Cast(game, "Angel's Mercy");
        Cast(game, "Angel's Mercy", P1);
        Assert.Equal("20:17", Lives(game));
        Cast(game, "Fog", P1);
        Fight(game, [mine]);
        Assert.Equal("20:15", Lives(game));
        Turn(game, P1);
        Cast(game, "Angel's Mercy");
        Cast(game, "Angel's Mercy", P1);
        Cast(game, "Fog", P1);
        Turn(game, P0, Step.Untap, Step.Main1);
        Cast(game, "Fog", P1);
        Fight(game, [mine]);
        Assert.Equal("27:22", Lives(game));
    }

    [Fact]
    public void Sphinxs_Decree_forbids_instants_and_sorceries_in_their_next_turn_alone()
    {
        var game = Start();
        ObjectId[] theirs = [Hold(game, Spark(), P1), Hold(game, Rite(), P1), Hold(game, Bear, P1)];
        var mine = Hold(game, Spark());
        string Can() => string.Concat(theirs.Select(x => CanCast(game, x, P1) ? "y" : "n"));
        Play(game, "Sphinx's Decree", "{1}{W}");
        Assert.Equal("ynn", Can());
        Turn(game, P1);
        Assert.Equal(("nny", true), (Can(), CanCast(game, mine)));
        Turn(game, P0);
        Assert.Equal("ynn", Can());
        Turn(game, P1);
        Assert.Equal("yyy", Can());
    }

    [Fact]
    public void Irencrag_Feat_makes_seven_red_mana_for_one_more_spell()
    {
        var game = Start();
        Cast(game, Spark());
        Play(game, "Irencrag Feat", "{1}{R}{R}{R}");
        Assert.Equal((7, 7), (game.P0().Pool.Of(Color.Red), game.P0().Pool.Total));
        ObjectId[] held = [Hold(game, Bear), Hold(game, Spark()), Hold(game, Named("Forest"))];
        var theirs = Hold(game, Spark(), P1);
        Assert.True(CanCast(game, held[0]) && CanCast(game, held[1]));
        Cast(game, Spark());
        Assert.Equal((false, false, true, true), (CanCast(game, held[0]), CanCast(game, held[1]), CanCast(game, held[2]), CanCast(game, theirs, P1)));
        Turn(game, P1);
        Assert.True(CanCast(game, held[1]));
    }

    [Fact]
    public void Calamitys_Wake_exiles_graveyards_and_forbids_noncreature_spells_this_turn()
    {
        var game = Start();
        ObjectId[] dead = [Bury(game, Rock()), Bury(game, Bear, P1), Bury(game, Spark(), P1)];
        var (mine, theirs, bear) = (Hold(game, Rock()), Hold(game, Spark(), P1), Hold(game, Bear));
        var it = Play(game, "Calamity's Wake", "{1}{W}");
        Assert.Equal("Exile,Exile,Exile,Exile", Zones(game, [.. dead, it]));
        Assert.Equal((false, false, true), (CanCast(game, mine), CanCast(game, theirs, P1), CanCast(game, bear)));
        Turn(game, P1);
        Assert.True(CanCast(game, theirs, P1));
    }

    [Theory]
    [InlineData("P0")]
    [InlineData("P1")]
    public void Cease_Fire_keeps_a_player_from_casting_creatures_this_turn(string who)
    {
        var game = Start(new Do(who));
        var spell = Cast(game, Bear, settle: false);
        Play(game, "Cease-Fire", "{2}{W}");
        Assert.Equal((Zone.Battlefield, 1), (In(game, spell), Hand(game)));
        var flash = Body("Ambush", keywords: "Flash");
        ObjectId[] mine = [Hold(game, flash), Hold(game, Spark())], theirs = [Hold(game, flash, P1), Hold(game, Spark(), P1)];
        Assert.Equal((who == "P1", true, who == "P0", true), (CanCast(game, mine[0]), CanCast(game, mine[1]), CanCast(game, theirs[0], P1), CanCast(game, theirs[1], P1)));
        Turn(game, P1);
        Assert.True(CanCast(game, mine[0]) && CanCast(game, theirs[0], P1));
    }

    [Theory]
    [InlineData("Dreadbore", true)]
    [InlineData("Abrupt Decay", false)]
    public void Permission_Denied_counters_and_silences_even_when_it_cannot_counter(string spell, bool counters)
    {
        var game = Start(new Do(spell), new Do("Mine"));
        var mine = Mine(game);
        Turn(game, P1);
        Cast(game, spell, P1, settle: false);
        Play(game, "Permission Denied", "{W}{U}");
        Assert.Equal(counters ? Zone.Battlefield : Zone.Graveyard, In(game, mine));
        ObjectId[] theirs = [Hold(game, Spark(), P1), Hold(game, Rock(), P1), Hold(game, Bear, P1)];
        Assert.Equal((false, false, true, true), (CanCast(game, theirs[0], P1), CanCast(game, theirs[1], P1), CanCast(game, theirs[2], P1), CanCast(game, Hold(game, Spark()))));
        Turn(game, P0);
        Assert.True(CanCast(game, theirs[0], P1));
    }

    [Fact]
    public void Permission_Denied_has_no_say_on_a_creature_spell()
    {
        var game = Start();
        Turn(game, P1);
        Cast(game, Bear, P1, settle: false);
        Assert.False(CanCast(game, Hold(game, Named("Permission Denied"))));
    }

    [Fact]
    public void Mind_Bend_makes_a_Forest_an_Island_for_good()
    {
        var game = Start(new Do("Forest", says: "Island"));
        var land = Put(game, "Forest", P1);
        Play(game, "Mind Bend", "{U}");
        Turn(game, P1);
        Assert.Equal(("U", "Colorless Land Island", "Forest"), (TapsFor(game, land), Looks(game, land), game.State.Object(land).Card.Name));
    }

    [Fact]
    public void Mind_Bend_changes_what_a_knight_is_protected_from()
    {
        var game = Start(new Do("White Knight", says: "Red"));
        Put(game, "White Knight", P1);
        var (black, red) = (Hold(game, Named("Murder")), Hold(game, Named("Engulfing Flames")));
        Assert.Equal((false, true), (CanCast(game, black), CanCast(game, red)));
        Play(game, "Mind Bend", "{U}");
        Turn(game, P1);
        Assert.Equal((true, false), (CanCast(game, black), CanCast(game, red)));
    }

    [Theory]
    [InlineData("Forest", false)]
    [InlineData("Island", true)]
    public void Mind_Bend_turns_forestwalk_into_islandwalk(string land, bool unblocked)
    {
        var game = Start(new Do("Shanodin Dryads", says: "Island"));
        var (dryads, foe) = (Put(game, "Shanodin Dryads"), Foe(game));
        Put(game, land, P1);
        Play(game, "Mind Bend", "{U}");
        Fight(game, [dryads], (foe, dryads));
        Assert.Equal(unblocked ? 19 : 20, Life(game, P1));
    }

    [Theory]
    [InlineData("P0", 2, 2)]
    [InlineData("P1", 0, 4)]
    public void Roiling_Waters_returns_two_of_their_creatures_and_a_player_draws_two(string who, int mine, int theirs)
    {
        var notes = new Noting(new Do("Foe|Other|Mine|" + who));
        var game = Start(notes);
        ObjectId[] all = [Foe(game), Foe(game, name: "Other"), Foe(game, name: "Third"), Mine(game)];
        Play(game, "Roiling Waters", "{5}{U}{U}");
        Assert.Equal(["Foe|Other|Third", "P0|P1"], notes.Offered);
        Assert.Equal(("Hand,Hand,Battlefield,Battlefield", mine, theirs), (Zones(game, all), Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Roiling_Waters_only_draws_where_there_is_no_creature()
    {
        var game = Start(new Do("P0"));
        Play(game, "Roiling Waters", "{5}{U}{U}");
        Assert.Equal(2, Hand(game));
    }

    [Fact]
    public void Plow_Under_puts_two_lands_on_top_of_their_owners_libraries()
    {
        var game = Start(new Do("Mountain|Island"));
        var (mine, theirs) = (Put(game, "Mountain"), Put(game, "Island", P1));
        Give(game, mine, P1);
        Play(game, "Plow Under", "{3}{G}{G}");
        Assert.Equal(("Mountain|Forest", "Island|Plains"), (OnTop(game, 2), OnTop(game, 2, P1)));
        Put(game, "Island", P1);
        Foe(game);
        Assert.False(CanCast(game, Hold(game, Named("Plow Under"))));
    }

    [Fact]
    public void Plow_Under_costs_them_two_draws()
    {
        var game = Start();
        ObjectId[] lands = [Put(game, "Mountain", P1), Put(game, "Island", P1)];
        Play(game, "Plow Under", "{3}{G}{G}");
        Turn(game, P1, Step.Draw);
        Turn(game, P0);
        Turn(game, P1, Step.Draw);
        Assert.Equal("Island|Mountain", InHand(game, P1));
    }

    [Fact]
    public void Essence_Fracture_returns_two_creatures_to_their_owners()
    {
        var game = Start(new Do("Foe|Other"));
        var stolen = Foe(game, name: "Other");
        Give(game, stolen, P0);
        Assert.False(CanCast(game, Hold(game, Named("Essence Fracture"))));
        var (foe, mine) = (Foe(game), Mine(game));
        Play(game, "Essence Fracture", "{3}{U}{U}");
        Assert.Equal(("Foe|Other", Zone.Battlefield), (InHand(game, P1), In(game, mine)));
    }

    [Fact]
    public void Essence_Fracture_is_cycled()
    {
        var game = Start();
        var it = Hold(game, Named("Essence Fracture"));
        Pay(game, it, "{2}{U}");
        Assert.Equal((Zone.Graveyard, 1), (In(game, it), Hand(game)));
    }

    [Fact]
    public void Aether_Gale_needs_six_nonland_permanents_and_returns_those_still_there()
    {
        var notes = new Noting(new Do("A|B|C|D|E|Mine"));
        var game = Start(notes);
        ObjectId[] five = [Foe(game, name: "A"), Foe(game, name: "B"), Put(game, Rock("C"), P1), Put(game, Aura("D"), P1), Put(game, Rock("E"), P1)];
        Lands(game, 3, "Forest", P1);
        Assert.False(CanCast(game, Hold(game, Named("Aether Gale"))));
        var (mine, rest) = (Mine(game), Foe(game, name: "Rest"));
        Spend(game, "Aether Gale", "{3}{U}{U}", settle: false, exact: true);
        Assert.Equal("A|B|C|D|E|Mine|Rest", notes.Offered[0]);
        game.MoveToZone(five[0], Zone.Graveyard);
        Settle(game);
        Assert.Equal("Graveyard,Hand,Hand,Hand,Hand,Hand,Battlefield", Zones(game, [.. five, mine, rest]));
    }

    [Theory]
    [InlineData("Swamp|Forest", "Swamp", "Forest")]
    [InlineData("Swamp|Rock", "Swamp", "Rock")]
    [InlineData("Rock|Bolt", "", "Bolt|Rock")]
    public void Mind_Roots_takes_a_land_they_discarded(string discards, string taken, string left)
    {
        var notes = new Noting(new Do("P1|Mountain|Swamp"));
        var game = Start(notes, new Do(discards));
        foreach (var card in new[] { Named("Forest"), Named("Swamp"), Rock(), Spark("Bolt") }) Hold(game, card, P1);
        Bury(game, Named("Mountain"), P1);
        Play(game, "Mind Roots", "{1}{B}{G}");
        Assert.Equal((taken, string.Join("|", (left + "|Mountain").Split('|').Order()), 2), (Board(game), Graveyard(game, P1), Hand(game, P1)));
        if (taken != "") Assert.True(game.State.Battlefield.Single().Tapped);
    }

    [Fact]
    public void Mind_Roots_need_not_take_the_land()
    {
        var game = Start(new Do("P1", few: true), new Do("Swamp|Forest"));
        foreach (var card in new[] { "Forest", "Swamp" }) Hold(game, Named(card), P1);
        Play(game, "Mind Roots", "{1}{B}{G}");
        Assert.Equal((2, ""), (game.P1().Graveyard.Count, Board(game)));
    }

    [Fact]
    public void Collected_Company_puts_two_small_creatures_of_six_cards_onto_the_battlefield()
    {
        var notes = new Noting(new Do("Seventh|Four|Three|One|Two"));
        var game = Start(notes);
        Stack(game, P0, Body("Three", cost: "{2}{G}"), Body("Four", cost: "{3}{G}"), Rock(), Body("One", cost: "{G}"), Body("Two"), Named("Island"), Body("Seventh"));
        Play(game, "Collected Company", "{3}{G}");
        Assert.Equal("One|Three|Two", notes.Offered[0]);
        Assert.Equal(("One|Three", "Seventh", "Four|Island|Rock|Two", 45), (Board(game), OnTop(game, 1), AtBottom(game, 4), Library(game)));
    }

    [Fact]
    public void Aphetto_Dredging_returns_three_creature_cards_of_one_type()
    {
        var notes = new Noting(new Do("Bear|G1|G2|G3|G4", says: "Goblin"));
        var game = Start(notes);
        foreach (var card in new[] { Body("Bear"), Body("G1", type: "Goblin"), Body("G2", type: "Elf Goblin"), Body("G3", type: "Goblin"), Body("G4", type: "Goblin"), Rock() }) Bury(game, card);
        Bury(game, Body("G5", type: "Goblin"), P1);
        Play(game, "Aphetto Dredging", "{3}{B}");
        Assert.Equal("G1|G2|G3", InHand(game));
        Assert.Equal("G1|G2|G3|G4", notes.Offered[^1]);
    }

    [Fact]
    public void Vastlands_Scavenger_enters_prepared_and_binds_a_milled_creature_to_life_once()
    {
        var notes = new Noting(new Do("Old|M1|M2"));
        var game = Start(notes);
        Bury(game, Body("Old"));
        Stack(game, P0, Rock(), Body("M2"), Named("Island"), Body("M1"), Rock(), Rock(), Rock(), Body("Eighth"));
        var it = Play(game, "Vastlands Scavenger // Bind to Life", "{1}{G}{G}");
        Assert.Equal((true, "4/4"), (Has(game, it, "Deathtouch"), PT(game, it)));
        Mana(game);
        game.Emit(new PriorityGiven(P0));
        var copies = game.LegalActions(P0).OfType<CastSpell>().ToList();
        Assert.Single(copies);
        Spend(game, copies[0].Card, "{4}{G}", Game.AlternativeName(copies[0].Alternative), exact: true);
        Assert.Equal("M1|M2", notes.Offered[^1]);
        Assert.Equal((1, 0, 7, "Eighth"), (On(game, "M1"), On(game, "M2"), game.P0().Graveyard.Count, OnTop(game, 1)));
        Mana(game);
        game.Emit(new PriorityGiven(P0));
        Assert.Empty(game.LegalActions(P0).OfType<CastSpell>());
    }

    [Theory]
    [InlineData("Seventh|Mountain|Swamp", "Mountain|Swamp")]
    [InlineData("Swamp", "Swamp")]
    public void Cartographers_Survey_puts_two_lands_of_seven_cards_onto_the_battlefield_tapped(string wants, string taken)
    {
        var notes = new Noting(new Do(wants));
        var game = Start(notes);
        Stack(game, P0, Rock(), Named("Mountain"), Bear, Named("Swamp"), Named("Island"), Rock(), Rock(), Body("Eighth"));
        Play(game, "Cartographer's Survey", "{3}{G}");
        Assert.Equal("Island|Mountain|Swamp", notes.Offered[0]);
        Assert.Equal((taken, "Eighth"), (Board(game), OnTop(game, 1)));
        Assert.All(game.State.Battlefield, x => Assert.True(x.Tapped));
        Assert.Contains("Island", AtBottom(game, 7 - taken.Split('|').Length));
    }

    [Fact]
    public void Deploy_the_Gatewatch_puts_two_planeswalkers_of_seven_cards_onto_the_battlefield()
    {
        var notes = new Noting(new Do("Jace Beleren|Liliana Vess"));
        var game = Start(notes);
        Stack(game, P0, Rock(), Named("Jace Beleren"), Bear, Named("Liliana Vess"), Named("Chandra Nalaar"), Rock(), Rock(), Named("Garruk Wildspeaker"));
        Play(game, "Deploy the Gatewatch", "{4}{W}{W}");
        Assert.Equal("Chandra Nalaar|Jace Beleren|Liliana Vess", notes.Offered[0]);
        Assert.Equal(("Jace Beleren|Liliana Vess", "Garruk Wildspeaker"), (Board(game), OnTop(game, 1)));
        Assert.Equal([3, 5], game.State.Battlefield.Select(x => x.CountersOf("loyalty")).Order());
        Assert.Contains("Chandra Nalaar", AtBottom(game, 5));
    }

    [Theory]
    [InlineData("{1}{W}")]
    [InlineData("{1}{B}")]
    public void Push_destroys_a_tapped_creature(string mana)
    {
        var game = Start();
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        var it = Hold(game, Named("Push // Pull"));
        Assert.Null(Way(game, it, mana));
        game.Emit(new Tapped(foe));
        Spend(game, it, mana, exact: true);
        Assert.Equal("Graveyard,Battlefield", Zones(game, foe, other));
    }

    [Theory]
    [InlineData("T1|M1|T2|M2", "T1|T2")]
    [InlineData("M1|T1|M2|T2", "M1|M2")]
    [InlineData("M1|T1", "M1")]
    public void Pull_borrows_two_creature_cards_of_one_graveyard(string wants, string taken)
    {
        var game = Start(new Do(wants, few: true));
        foreach (var name in new[] { "M1", "M2" }) Bury(game, Body(name));
        foreach (var name in new[] { "T1", "T2" }) Bury(game, Body(name), P1);
        var it = Spend(game, "Push // Pull", "{4}{B}{R}", "back", exact: true);
        Assert.Equal((taken, Zone.Graveyard), (Board(game), In(game, it)));
        Assert.All(game.State.Battlefield, x => Assert.True(Has(game, x.Id, "Haste")));
        Begin(game, Step.End);
        Assert.Equal(("", "M1|M2|Push // Pull", "T1|T2"), (Board(game), Graveyard(game).Replace("Push", "Push // Pull").Replace("Push // Pull // Pull", "Push // Pull"), Graveyard(game, P1)));
    }

    [Theory]
    [InlineData(3, 2, 2)]
    [InlineData(1, 1, 1)]
    public void Make_a_Wish_returns_two_cards_at_random_but_never_itself(int buried, int hand, int left)
    {
        var game = Start();
        for (var i = 0; i < buried; i++) Bury(game, Rock("R" + i));
        var it = Play(game, "Make a Wish", "{3}{G}");
        Assert.Equal((hand, left, Zone.Graveyard), (Hand(game), game.P0().Graveyard.Count, In(game, it)));
    }

    [Theory]
    [InlineData(false, 3)]
    [InlineData(true, 2)]
    public void Vengeful_Regrowth_makes_a_Plant_for_each_land_it_returns(bool response, int count)
    {
        var notes = new Noting(new Do("Forest|Island|Swamp"));
        var game = Start(notes);
        var lands = new[] { "Forest", "Island", "Swamp", "Mountain" }.Select(x => Bury(game, Named(x))).ToList();
        Bury(game, Rock());
        Spend(game, "Vengeful Regrowth", "{4}{G}{G}", settle: false, exact: true);
        Assert.Equal("Forest|Island|Mountain|Swamp", notes.Offered[0]);
        if (response) game.MoveToZone(lands[0], Zone.Exile);
        Settle(game);
        Assert.Equal(string.Join("; ", Enumerable.Repeat("4/2 Green Creature Plant Warrior", count)), Made(game));
        Assert.All(Tokens(game), x => Assert.True(Has(game, x.Id, "Reach") && !x.Tapped));
        Assert.Equal(count, game.State.Battlefield.Count(x => !x.IsToken && x.Tapped));
        Assert.Equal(Zone.Graveyard, In(game, lands[3]));
    }

    [Fact]
    public void Vengeful_Regrowth_has_flashback()
    {
        var game = Start();
        var (land, it) = (Bury(game, Named("Forest")), Bury(game, Named("Vengeful Regrowth")));
        Spend(game, it, "{6}{G}{G}", "with flashback", exact: true);
        Assert.Equal(("Battlefield,Exile", 1), (Zones(game, land, it), Tokens(game).Count));
    }

    [Fact]
    public void Reinforcements_puts_three_creature_cards_on_top_of_the_library()
    {
        var notes = new Noting(new Do("A|B|C"));
        var game = Start(notes);
        foreach (var name in new[] { "D", "A", "B", "C" }) Bury(game, Body(name));
        Bury(game, Rock());
        Bury(game, Body("Theirs"), P1);
        Play(game, "Reinforcements", "{W}");
        Assert.Equal("A|B|C|D", notes.Offered[0]);
        Assert.Equal(("A|B|C", 43, "D|Reinforcements|Rock"), (Sorted(game, game.P0().Library.Take(3)), Library(game), Graveyard(game)));
    }

    [Fact]
    public void Sacred_Excavation_returns_two_cards_with_cycling_of_any_kind()
    {
        var notes = new Noting(new Do("Infernal Rebirth|Essence Fracture"));
        var game = Start(notes);
        foreach (var name in new[] { "Infernal Rebirth", "Essence Fracture", "Divination" }) Bury(game, Named(name));
        Bury(game, Named("Essence Fracture"), P1);
        Play(game, "Sacred Excavation", "{3}{U}");
        Assert.Equal(("Essence Fracture|Infernal Rebirth", "Essence Fracture|Infernal Rebirth"), (notes.Offered[0], InHand(game)));
    }

    [Theory]
    [InlineData("Spark", "Spark")]
    [InlineData("Rite", "Rite")]
    [InlineData("Sprite", "Sprite")]
    public void Free_the_Fae_takes_a_milled_instant_sorcery_or_Faerie_and_Picklock_Prankster_follows(string wants, string taken)
    {
        var notes = new Noting(new Do("Old|" + wants));
        var game = Start(notes);
        Bury(game, Spark("Old"));
        Stack(game, P0, Spark(), Rite(), Body("Sprite", type: "Faerie"), Bear, Spark("Fifth"));
        var it = Spend(game, "Picklock Prankster // Free the Fae", "{1}{U}", "back", exact: true);
        Assert.Equal("Rite|Spark|Sprite", notes.Offered[^1]);
        Assert.Equal((taken, 4, "Fifth", Zone.Exile), (InHand(game), game.P0().Graveyard.Count, OnTop(game, 1), In(game, it)));
        Spend(game, it, "{1}{U}", exact: true);
        Assert.Equal(("1/3", true, true), (PT(game, it), Has(game, it, "Flying"), Has(game, it, "Vigilance")));
    }

    [Fact]
    public void Bramble_Familiar_makes_mana_and_returns_for_a_card()
    {
        var game = Start(new Do("Rock"));
        var it = Play(game, "Bramble Familiar // Fetch Quest", "{1}{G}");
        Assert.Equal("G", TapsFor(game, it));
        Assert.False(Offered(game, it, "{1}{G}"));
        var rock = Hold(game, Rock());
        Give(game, it, P1);
        Give(game, it, P0);
        game.Emit(new SummoningSicknessCleared(P0));
        Pay(game, it, "{1}{G}{T}");
        Assert.Equal("Hand,Graveyard", Zones(game, it, rock));
    }

    [Theory]
    [InlineData("Beast")]
    [InlineData("Aurora")]
    [InlineData("Island")]
    public void Fetch_Quest_puts_a_milled_permanent_onto_the_battlefield_before_Bramble_Familiar(string wants)
    {
        var notes = new Noting(new Do("Old|Rock|" + wants));
        var game = Start(notes);
        Bury(game, Body("Old"));
        Stack(game, P0, Rock(), Body("Beast"), Aura(), Named("Island"), Spark(), Rock(), Rock(), Body("Eighth"));
        var it = Spend(game, "Bramble Familiar // Fetch Quest", "{5}{G}{G}", "back", exact: true);
        Assert.Equal("Aurora|Beast|Island", notes.Offered[^1]);
        Assert.Equal((wants, 7, Zone.Exile), (Board(game), game.P0().Graveyard.Count, In(game, it)));
        Spend(game, it, "{1}{G}");
        Assert.Equal(Zone.Battlefield, In(game, it));
    }

    [Theory]
    [InlineData("Jace Beleren")]
    [InlineData("Theirs")]
    public void Yawgmoths_Vile_Offering_takes_a_card_from_any_graveyard_and_destroys(string wants)
    {
        var notes = new Noting(new Do(wants + "|Foe"));
        var game = Start(notes);
        Bury(game, Named("Jace Beleren"));
        Bury(game, Rock());
        Bury(game, Body("Theirs"), P1);
        var foe = Foe(game);
        var it = Hold(game, Named("Yawgmoth's Vile Offering"));
        Assert.Null(Way(game, it, "{4}{B}"));
        Put(game, Body("Legend") with { Supertypes = ["Legendary"] }, P0);
        Put(game, Rock(), P1);
        Spend(game, it, "{4}{B}", exact: true);
        Assert.Equal(["Jace Beleren|Theirs", "Foe|Legend"], notes.Offered);
        Assert.Equal((1, Zone.Graveyard, Zone.Exile), (On(game, wants), In(game, foe), In(game, it)));
    }

    [Theory]
    [InlineData("Rite|Old", false, "Old|Rite")]
    [InlineData("Spark", true, "Spark")]
    public void Bond_of_Insight_mills_everyone_and_returns_two_spells(string wants, bool few, string taken)
    {
        var notes = new Noting(new Do(wants, few: few));
        var game = Start(notes);
        Bury(game, Spark("Old"));
        Bury(game, Spark("Theirs"), P1);
        Stack(game, P0, Spark(), Rock(), Rite(), Bear, Spark("Fifth"));
        var it = Play(game, "Bond of Insight", "{3}{U}");
        Assert.Equal("Old|Rite|Spark", notes.Offered[0]);
        Assert.Equal((taken, 5 - taken.Split('|').Length, 5, Zone.Exile), (InHand(game), game.P0().Graveyard.Count, game.P1().Graveyard.Count, In(game, it)));
    }

    [Theory]
    [InlineData("Old", "Old")]
    [InlineData("", "Forest")]
    public void Treason_of_Isengard_puts_a_spell_back_and_makes_an_Orc_Army(string buried, string top)
    {
        var game = Start();
        if (buried != "") Bury(game, Rite(buried));
        Bury(game, Rock());
        Play(game, "Treason of Isengard", "{2}{U}");
        Assert.Equal((top, "2/2 Black Creature Army Orc"), (OnTop(game, 1), Made(game)));
    }

    [Fact]
    public void Treason_of_Isengard_makes_the_Army_you_have_an_Orc()
    {
        var game = Start();
        var army = Mine(game, 1, 1, "Army", "Zombie Army", "{B}");
        Play(game, "Treason of Isengard", "{2}{U}");
        Assert.Equal(("3/3 Black Creature Army Orc Zombie", 2, 0), (Looks(game, army), Counters(game, army), Tokens(game).Count));
    }

    [Theory]
    [InlineData("Rock")]
    [InlineData("Aurora")]
    [InlineData("")]
    public void Campus_Renovation_returns_an_artifact_or_enchantment_and_lends_two_cards_until_your_next_turn_ends(string wants)
    {
        var notes = new Noting(new Do(wants, few: true));
        var game = Start(notes);
        foreach (var card in new[] { Rock(), Aura(), Bear, Named("Forest") }) Bury(game, card);
        var lent = Stack(game, P0, Spark("First"), Named("Mountain"), Spark("Third"));
        Play(game, "Campus Renovation", "{3}{R}{W}");
        Assert.Equal("Aurora|Rock", notes.Offered[0]);
        Assert.Equal((wants, "Exile,Exile,Library"), (Board(game), Zones(game, lent)));
        Assert.True(CanCast(game, lent[0]) && CanCast(game, lent[1]));
        Assert.False(CanCast(game, lent[2]));
        Turn(game, P1);
        Assert.True(CanCast(game, lent[0]));
        Turn(game, P0);
        Assert.True(CanCast(game, lent[0]) && CanCast(game, lent[1]));
        Turn(game, P1);
        Assert.False(CanCast(game, lent[0]));
    }

    [Fact]
    public void Misinformation_stacks_three_cards_of_their_graveyard_on_their_library()
    {
        var (notes, theirs) = (new Noting(new Do("C|A|B")), new Noting(new Do()));
        var game = Start(notes, theirs);
        foreach (var name in new[] { "A", "B", "C", "D" }) Bury(game, Rock(name), P1);
        Bury(game, Rock("Mine"));
        Play(game, "Misinformation", "{B}");
        Assert.Equal(("A|B|C|D", "D"), (notes.Offered[0], Graveyard(game, P1)));
        Assert.Equal("A|B|C", Sorted(game, game.P1().Library.Take(3)));
        Assert.Empty(theirs.Offered);
    }

    [Theory]
    [InlineData("Restock", "{3}{G}{G}")]
    [InlineData("Seeds of Renewal", "{5}{G}")]
    public void It_returns_two_cards_of_any_kind_and_is_exiled(string card, string mana)
    {
        var notes = new Noting(new Do("Forest|Spark"));
        var game = Start(notes);
        foreach (var x in new[] { Rock(), Spark(), Named("Forest") }) Bury(game, x);
        Bury(game, Rock("Theirs"), P1);
        var it = Spend(game, card, mana, exact: true);
        Assert.Equal(("Forest|Rock|Spark", "Forest|Spark", Zone.Exile), (notes.Offered[0], InHand(game), In(game, it)));
    }

    [Theory]
    [InlineData("Restock", false)]
    [InlineData("Seeds of Renewal", true)]
    public void Only_up_to_two_targets_may_be_one(string card, bool castable)
    {
        var game = Start();
        var (it, rock) = (Hold(game, Named(card)), Bury(game, Rock()));
        Assert.Equal(castable, CanCast(game, it));
        if (!castable) return;
        Spend(game, it, "{5}{G}");
        Assert.Equal(Zone.Hand, In(game, rock));
    }

    [Fact]
    public void Rise_of_the_Dark_Realms_raises_every_creature_card()
    {
        var game = Start();
        foreach (var who in new[] { P0, P1 })
            foreach (var card in new[] { Body("Dead"), Body("Other"), Rock(), Named("Jace Beleren") }) Bury(game, card, who);
        Play(game, "Rise of the Dark Realms", "{7}{B}{B}");
        Assert.Equal(("Dead|Dead|Other|Other", "", "Jace Beleren|Rock"), (Board(game), Board(game, P1), Graveyard(game, P1)));
    }

    [Fact]
    public void Scapegoat_sacrifices_one_and_returns_any_number()
    {
        var notes = new Noting(new Do("Goat|A|Stolen"));
        var game = Start(notes);
        Foe(game);
        Assert.False(CanCast(game, Hold(game, Named("Scapegoat"))));
        var (goat, a, b, stolen) = (Mine(game, name: "Goat"), Mine(game, name: "A"), Mine(game, name: "B"), Foe(game, name: "Stolen"));
        Give(game, stolen, P0);
        var it = Spend(game, "Scapegoat", "{W}", settle: false, exact: true);
        Assert.Equal((Zone.Graveyard, "A|B|Goat|Stolen"), (In(game, goat), notes.Offered[0]));
        Settle(game);
        Assert.Equal(("Hand,Battlefield,Hand", "Stolen"), (Zones(game, a, b, stolen), InHand(game, P1)));
    }

    [Theory]
    [InlineData("{U}", 1)]
    [InlineData("{U}{U}", 2)]
    [InlineData("{U}{U}{U}", 3)]
    public void Kioras_Dismissal_costs_a_blue_mana_for_each_enchantment(string mana, int count)
    {
        var game = Start(new Do("A|B|C"));
        ObjectId[] all = [Put(game, Aura("A"), P1), Put(game, Aura("B"), P0), Put(game, Aura("C"), P1)];
        var rock = Put(game, Rock(), P1);
        Spend(game, "Kiora's Dismissal", mana);
        Assert.Equal((count, Zone.Battlefield), (all.Count(x => In(game, x) == Zone.Hand), In(game, rock)));
    }

    [Theory]
    [InlineData("Five|Four|One|Naught", "Five|Four|Naught|One")]
    [InlineData("Five|Four|Three", "Five|Four")]
    [InlineData("Big|One", "One")]
    public void Reunion_of_the_House_reunites_ten_power_at_most(string wants, string taken)
    {
        var game = Start(new Do(wants, few: true));
        foreach (var (name, power) in new[] { ("Five", 5), ("Four", 4), ("Three", 3), ("One", 1), ("Naught", 0), ("Big", 11) }) Bury(game, Body(name, power, 5));
        var it = Play(game, "Reunion of the House", "{5}{W}{W}");
        Assert.Equal((taken, Zone.Exile), (Board(game), In(game, it)));
    }

    [Fact]
    public void Eerie_Ultimatum_returns_permanents_of_different_names()
    {
        var game = Start();
        foreach (var card in new[] { Rock("Twin"), Rock("Twin"), Bear, Aura(), Named("Forest"), Named("Forest"), Named("Jace Beleren"), Spark() }) Bury(game, card);
        Bury(game, Rock("Theirs"), P1);
        Play(game, "Eerie Ultimatum", "{W}{W}{B}{B}{B}{G}{G}");
        Assert.Equal(("Aurora|Forest|Jace Beleren|Test Bear|Twin", "Eerie Ultimatum|Forest|Spark|Twin"), (Board(game), Graveyard(game)));
    }

    [Fact]
    public void Eerie_Ultimatum_returns_as_few_as_you_like()
    {
        var game = Start(new Do("Rock", few: true));
        Bury(game, Rock());
        Bury(game, Bear);
        Play(game, "Eerie Ultimatum", "{W}{W}{B}{B}{B}{G}{G}");
        Assert.Equal("Rock", Board(game));
    }

    [Fact]
    public void Bone_Harvest_stacks_creature_cards_and_draws_one_in_the_next_upkeep()
    {
        var notes = new Noting(new Do("A|B|C|D"));
        var game = Start(notes);
        foreach (var name in new[] { "A", "B", "C", "D", "E" }) Bury(game, Body(name));
        Bury(game, Rock());
        Play(game, "Bone Harvest", "{2}{B}");
        Assert.Equal(("A|B|C|D|E", "A|B|C|D", 0), (notes.Offered[0], Sorted(game, game.P0().Library.Take(4)), Hand(game)));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal((1, 43), (Hand(game), Library(game)));
    }

    [Theory]
    [InlineData("Foe|Mine", "Hand,Hand,Battlefield")]
    [InlineData("Foe", "Hand,Battlefield,Battlefield")]
    public void Counterintelligence_returns_one_or_two_creatures(string wants, string zones)
    {
        var game = Start(new Do(wants));
        var it = Hold(game, Named("Counterintelligence"));
        Put(game, Rock(), P1);
        Assert.False(CanCast(game, it));
        ObjectId[] all = [Foe(game), Mine(game), Foe(game, name: "Other")];
        Spend(game, it, "{2}{U}{U}", exact: true);
        Assert.Equal(zones, Zones(game, all));
    }

    [Fact]
    public void Command_of_Unsummoning_answers_an_attack_as_it_is_declared()
    {
        var notes = new Noting(new Do("A|B"));
        var game = Start(notes);
        ObjectId[] all = [Foe(game, name: "A"), Foe(game, name: "B"), Foe(game, name: "C"), Foe(game, name: "Home")];
        var it = Hold(game, Named("Command of Unsummoning"));
        Turn(game, P1);
        Assert.False(CanCast(game, it));
        Combat(game, Step.BeginCombat, all[..3]);
        Assert.False(CanCast(game, it));
        Combat(game, Step.DeclareAttackers, all[..3]);
        Assert.True(CanCast(game, it));
        Combat(game, Step.DeclareBlockers, all[..3]);
        Assert.False(CanCast(game, it));
        game.Emit(new StepBegan(Step.DeclareAttackers, P1));
        Spend(game, it, "{2}{U}", exact: true);
        Assert.Equal(("A|B|C", "Hand,Hand,Battlefield,Battlefield"), (notes.Offered[^1], Zones(game, all)));
    }

    [Fact]
    public void Command_of_Unsummoning_is_not_for_your_own_attack()
    {
        var game = Start();
        var mine = Mine(game);
        var it = Hold(game, Named("Command of Unsummoning"));
        Combat(game, Step.BeginCombat, [mine]);
        Combat(game, Step.DeclareAttackers, [mine]);
        Assert.False(CanCast(game, it));
    }

    [Theory]
    [InlineData("A|B", "A|B")]
    [InlineData("A", "A")]
    public void Leonardos_Technique_returns_one_or_two_small_creature_cards(string wants, string taken)
    {
        var notes = new Noting(new Do(wants));
        var game = Start(notes);
        foreach (var card in new[] { Body("A", cost: "{2}{G}"), Body("B"), Body("C", cost: "{G}"), Body("Big", cost: "{3}{G}"), Rock() }) Bury(game, card);
        Play(game, "Leonardo's Technique", "{3}{W}");
        Assert.Equal(("A|B|C", taken), (notes.Offered[0], Board(game)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Leonardos_Technique_is_sneaked_in_for_an_unblocked_attacker(bool blocked)
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        var dead = Bury(game, Body("Dead"));
        var it = Hold(game, Named("Leonardo's Technique"));
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers })
        {
            Combat(game, step, [mine]);
            Assert.Null(Way(game, it, "{1}{W}", "with sneak"));
        }
        Combat(game, Step.DeclareBlockers, [mine], blocked ? [(foe, mine)] : []);
        if (blocked)
        {
            Assert.Null(Way(game, it, "{1}{W}", "with sneak"));
            return;
        }
        Spend(game, it, "{1}{W}", "with sneak", exact: true);
        Assert.Equal("Hand,Battlefield,Graveyard", Zones(game, mine, dead, it));
    }

    [Theory]
    [InlineData("A|B", "A|B")]
    [InlineData("A", "A")]
    public void Infernal_Rebirth_returns_one_or_two_creature_cards_to_the_hand(string wants, string taken)
    {
        var game = Start(new Do(wants));
        var it = Hold(game, Named("Infernal Rebirth"));
        Bury(game, Rock());
        Assert.False(CanCast(game, it));
        foreach (var name in new[] { "A", "B", "C" }) Bury(game, Body(name));
        Spend(game, it, "{3}{B}", exact: true);
        Assert.Equal(taken, InHand(game));
    }

    [Fact]
    public void Infernal_Rebirth_fetches_a_basic_land()
    {
        var notes = new Noting(new Do("Swamp"));
        var game = Start(notes);
        Deplete(game, 1);
        foreach (var name in new[] { "Swamp", "Karakas" }) Top(game, name);
        var it = Hold(game, Named("Infernal Rebirth"));
        Pay(game, it, "{2}");
        Assert.Equal(("Forest|Swamp", "Swamp", Zone.Graveyard), (notes.Offered[^1], InHand(game), In(game, it)));
    }

    [Fact]
    public void Lich_Knights_Conquest_trades_artifacts_enchantments_and_tokens_for_creature_cards()
    {
        var notes = new Noting(new Do("Rock|Golem|Aurora|D1|D2"));
        var game = Start(notes);
        foreach (var name in new[] { "D1", "D2", "D3" }) Bury(game, Body(name));
        foreach (var card in new[] { Rock(), Aura(), Bear, Thing("Moor", "{0}", "Land"), Thing("Golem", "{3}", "Artifact", "Creature") }) Put(game, card, P0);
        Cast(game, "Raise the Alarm");
        Put(game, Rock("Theirs"), P1);
        Play(game, "Lich-Knights' Conquest", "{4}{B}");
        Assert.Equal("Aurora|Golem|Rock|Soldier|Soldier", notes.Offered[0]);
        Assert.Equal(("D1|D2|Golem|Moor|Soldier|Soldier|Test Bear", "Aurora|D3|Lich-Knights' Conquest|Raise the Alarm|Rock"), (Board(game), Graveyard(game)));
    }

    [Fact]
    public void Lich_Knights_Conquest_may_cost_nothing()
    {
        var game = Start(new Do("nothing", few: true, number: 0));
        Bury(game, Bear);
        Put(game, Rock(), P0);
        Play(game, "Lich-Knights' Conquest", "{4}{B}");
        Assert.Equal("Rock", Board(game));
    }

    [Fact]
    public void Aether_Tide_discards_as_many_creature_cards_as_it_returns_creatures()
    {
        var game = Start(new Do("F1|F2|F3|C1|C2"));
        ObjectId[] foes = [Foe(game, name: "F1"), Foe(game, name: "F2"), Foe(game, name: "F3")];
        ObjectId[] held = [Hold(game, Body("C1")), Hold(game, Body("C2")), Hold(game, Rock()), Hold(game, Body("C3"))];
        Spend(game, "Aether Tide", "{2}{U}");
        Assert.Equal(("Hand,Hand,Battlefield", "Graveyard,Graveyard,Hand,Hand"), (Zones(game, foes), Zones(game, held)));
    }

    [Fact]
    public void Aether_Tide_is_no_larger_than_the_creature_cards_in_hand()
    {
        var game = Start(new Do("F1|F2"));
        ObjectId[] foes = [Foe(game, name: "F1"), Foe(game, name: "F2")];
        ObjectId[] held = [Hold(game, Body("C1")), Hold(game, Rock())];
        var cast = Way(game, Hold(game, Named("Aether Tide")), "{2}{U}");
        game.Take(cast, P0);
        Settle(game);
        Assert.Equal(("Hand,Battlefield", "Graveyard,Hand"), (Zones(game, foes), Zones(game, held)));
    }

    [Fact]
    public void Distorting_Wake_returns_X_nonland_permanents()
    {
        var notes = new Noting(new Do("Foe|Rock|Mine"));
        var game = Start(notes);
        ObjectId[] all = [Foe(game), Put(game, Rock(), P1), Mine(game), Put(game, "Forest", P1)];
        Spend(game, "Distorting Wake", "{2}{U}{U}{U}");
        Assert.Equal(("Foe|Mine|Rock", "Hand,Hand,Battlefield,Battlefield"), (notes.Offered[0], Zones(game, all)));
    }

    [Theory]
    [InlineData("{2}{W}{W}", 0)]
    [InlineData("{W}{W}", 2)]
    [InlineData("{1}", 3)]
    public void Return_to_the_Ranks_returns_X_small_creature_cards_with_convoke(string mana, int helpers)
    {
        var notes = new Noting(new Do("A|B|C"));
        var game = Start(notes);
        foreach (var card in new[] { Body("A"), Body("B", cost: "{W}"), Body("C"), Body("Big", cost: "{2}{W}"), Rock() }) Bury(game, card);
        var tapped = Enumerable.Range(0, helpers).Select(_ => Mine(game, name: "Helper", cost: "{W}")).ToList();
        Spend(game, "Return to the Ranks", mana);
        Assert.Equal((2, 0), (On(game, "A") + On(game, "B") + On(game, "C"), On(game, "Big")));
        Assert.All(tapped, x => Assert.True(Tapped(game, x)));
        Assert.Contains("A|B|C", notes.Offered);
    }

    [Theory]
    [InlineData(3, 2)]
    [InlineData(1, 1)]
    public void Reap_the_Past_returns_X_cards_at_random_and_is_exiled(int buried, int hand)
    {
        var game = Start();
        for (var i = 0; i < buried; i++) Bury(game, Rock("R" + i));
        var it = Spend(game, "Reap the Past", "{2}{R}{G}");
        Assert.Equal((hand, buried - hand, Zone.Exile), (Hand(game), game.P0().Graveyard.Count, In(game, it)));
    }

    [Fact]
    public void Death_Denied_returns_X_creature_cards_to_the_hand()
    {
        var notes = new Noting(new Do("A|B|C"));
        var game = Start(notes);
        foreach (var card in new[] { Body("A"), Body("B"), Body("C"), Rock() }) Bury(game, card);
        Turn(game, P1);
        Spend(game, "Death Denied", "{2}{B}{B}");
        Assert.Equal(("A|B|C", "A|B"), (notes.Offered[0], InHand(game)));
    }

    [Fact]
    public void Back_in_Town_returns_X_outlaws()
    {
        var notes = new Noting(new Do("Pirate|Rogue"));
        var game = Start(notes);
        foreach (var type in new[] { "Assassin", "Mercenary", "Pirate", "Rogue", "Warlock", "Bear", "Knight" }) Bury(game, Body(type, type: type));
        Spend(game, "Back in Town", "{2}{2}{B}");
        Assert.Equal(("Assassin|Mercenary|Pirate|Rogue|Warlock", "Pirate|Rogue"), (notes.Offered[0], Board(game)));
    }

    [Theory]
    [InlineData("{2}{W}{W}{W}", "Axe|Cub")]
    [InlineData("{W}{W}{W}", "")]
    public void Kaylas_Reconstruction_puts_X_small_artifacts_and_creatures_onto_the_battlefield(string mana, string taken)
    {
        var notes = new Noting(new Do("Engine|Axe|Cub|Ant"));
        var game = Start(notes);
        Stack(game, P0, Rock("Axe", "{3}"), Rock("Engine", "{4}"), Body("Cub"), Aura(), Body("Ant", cost: "{G}"), Spark(), Named("Forest"), Rock("Eighth"));
        Spend(game, "Kayla's Reconstruction", mana);
        Assert.Equal((taken, "Eighth"), (Board(game), OnTop(game, 1)));
        if (taken != "") Assert.Equal(("Ant|Axe|Cub", "Ant|Aurora|Engine|Forest|Spark"), (notes.Offered[0], AtBottom(game, 5)));
    }

    [Fact]
    public void Divergent_Equation_pays_twice_for_each_spell_it_returns()
    {
        var notes = new Noting(new Do("A|B|C"));
        var game = Start(notes);
        foreach (var card in new[] { Spark("A"), Rite("B"), Spark("C"), Rock() }) Bury(game, card);
        var it = Spend(game, "Divergent Equation", "{4}{U}");
        Assert.Equal(("A|B|C", "A|B", Zone.Exile), (notes.Offered[0], InHand(game), In(game, it)));
    }

    [Fact]
    public void Divergent_Equation_may_return_fewer()
    {
        var game = Start(new Do("A"));
        foreach (var card in new[] { Spark("A"), Rite("B") }) Bury(game, card);
        Spend(game, "Divergent Equation", "{4}{U}");
        Assert.Equal("A", InHand(game));
    }

    [Theory]
    [InlineData(2, "G1|G2|H3", "G3|H1|H2")]
    [InlineData(0, "H1|H2|H3", "G1|G2|G3")]
    public void Nostalgic_Dreams_trades_cards_in_hand_for_cards_in_the_graveyard(int x, string hand, string left)
    {
        var notes = new Noting(new Do("G1|G2|H1|H2", number: x));
        var game = Start(notes);
        foreach (var name in new[] { "G1", "G2", "G3" }) Bury(game, Rock(name));
        foreach (var name in new[] { "H1", "H2", "H3" }) Hold(game, Rock(name));
        var it = Spend(game, "Nostalgic Dreams", "{G}{G}", exact: true);
        Assert.Equal((hand, left, Zone.Exile), (InHand(game), Graveyard(game), In(game, it)));
        if (x > 0) Assert.Contains("G1|G2|G3", notes.Offered);
        Assert.DoesNotContain(notes.Offered, o => o.Contains('G') && o.Contains('H'));
    }

    [Fact]
    public void Entry_Denied_returns_a_small_creature_that_is_not_yours_and_Belunas_Gatekeeper_follows()
    {
        var notes = new Noting(new Do("Foe"));
        var game = Start(notes);
        var foe = Foe(game, cost: "{2}{G}");
        Foe(game, name: "Small", cost: "{G}");
        Foe(game, name: "Big", cost: "{3}{G}");
        Mine(game);
        var it = Spend(game, "Beluna's Gatekeeper // Entry Denied", "{1}{U}", "back", exact: true);
        Assert.Equal(("Foe|Small", "Hand,Exile"), (notes.Offered[0], Zones(game, foe, it)));
        Spend(game, it, "{5}{U}", exact: true);
        Assert.Equal("6/5 Blue Creature Giant Soldier", Looks(game, it));
    }

    [Fact]
    public void Diviner_of_Victory_casts_Unwind_History_once_and_grows_with_it()
    {
        var notes = new Noting(new Do("Foe"));
        var game = Start(notes);
        var foe = Foe(game, cost: "{2}{G}");
        Foe(game, name: "Big", cost: "{3}{G}");
        Mine(game);
        var it = Play(game, "Diviner of Victory // Unwind History", "{U}");
        Mana(game);
        game.Emit(new PriorityGiven(P0));
        var copy = Assert.Single(game.LegalActions(P0).OfType<CastSpell>());
        Spend(game, copy.Card, "{1}{U}", Game.AlternativeName(copy.Alternative), exact: true);
        Assert.Equal(("Foe", Zone.Hand, "2/2"), (notes.Offered[0], In(game, foe), PT(game, it)));
        Mana(game);
        game.Emit(new PriorityGiven(P0));
        Assert.Empty(game.LegalActions(P0).OfType<CastSpell>());
        Cast(game, "Opt");
        Cast(game, "Opt", P1);
        Assert.Equal("3/3", PT(game, it));
        Turn(game, P1);
        Assert.Equal("1/1", PT(game, it));
    }

    [Theory]
    [InlineData("P1", "Hand,Hand,Hand,Battlefield,Battlefield")]
    [InlineData("P0", "Battlefield,Battlefield,Battlefield,Battlefield,Hand")]
    public void Rivers_Rebuke_returns_what_a_player_controls(string who, string zones)
    {
        var game = Start(new Do(who));
        ObjectId[] all = [Foe(game), Put(game, Rock(), P1), Mine(game, name: "Lent"), Put(game, "Forest", P1), Mine(game)];
        Give(game, all[2], P1);
        Play(game, "River's Rebuke", "{4}{U}{U}");
        Assert.Equal(zones, Zones(game, all));
        if (who == "P1") Assert.Equal("Lent", InHand(game));
    }

    [Fact]
    public void Part_the_Veil_returns_all_your_creatures_to_their_owners()
    {
        var game = Start();
        ObjectId[] all = [Mine(game), Foe(game, name: "Stolen"), Foe(game), Put(game, Rock(), P0)];
        Give(game, all[1], P0);
        Turn(game, P1);
        Play(game, "Part the Veil", "{3}{U}");
        Assert.Equal(("Hand,Hand,Battlefield,Battlefield", "Stolen"), (Zones(game, all), InHand(game, P1)));
    }

    [Theory]
    [InlineData(null, "{U}", "Mine|Rock")]
    [InlineData("with cleave", "{1}{U}", "Foe|Mine|Rock")]
    public void Alchemists_Retrieval_returns_only_yours_unless_cleft(string way, string mana, string offered)
    {
        var notes = new Noting(new Do("Foe|Mine"));
        var game = Start(notes);
        ObjectId[] all = [Mine(game), Foe(game)];
        Put(game, Rock(), P0);
        Put(game, "Forest");
        game.Emit(new Tapped(game.State.Battlefield.Last().Id));
        Spend(game, "Alchemist's Retrieval", mana, way, exact: true);
        Assert.Equal((offered, way is null ? "Hand,Battlefield" : "Battlefield,Hand"), (notes.Offered[0], Zones(game, all)));
    }

    [Fact]
    public void Saving_Grasp_saves_what_you_own_even_from_their_side()
    {
        var notes = new Noting(new Do("Lent"));
        var game = Start(notes);
        ObjectId[] all = [Mine(game, name: "Lent"), Foe(game, name: "Stolen"), Mine(game)];
        Give(game, all[0], P1);
        Give(game, all[1], P0);
        var it = Play(game, "Saving Grasp", "{U}");
        Assert.Equal(("Lent|Mine", "Hand,Battlefield,Battlefield", "Lent"), (notes.Offered[0], Zones(game, all), InHand(game)));
        Spend(game, it, "{W}", "with flashback", exact: true);
        Assert.Equal((Zone.Hand, Zone.Exile), (In(game, all[2]), In(game, it)));
    }

    [Fact]
    public void Hallowed_Burial_puts_all_creatures_at_the_bottom()
    {
        var game = Start();
        foreach (var name in new[] { "A", "B" }) Mine(game, name: name);
        Give(game, Foe(game, name: "Stolen"), P0);
        Foe(game);
        var rock = Put(game, Rock(), P0);
        Put(game, Body("Steel", keywords: "Indestructible"), P1);
        Cast(game, "Raise the Alarm");
        Play(game, "Hallowed Burial", "{3}{W}{W}");
        Assert.Equal(("A|B", "Foe|Steel|Stolen", "Rock", 42), (AtBottom(game, 2), AtBottom(game, 3, P1), Board(game), Library(game)));
    }

    [Theory]
    [InlineData("Rock", 40, 3)]
    [InlineData("Legend", 40, 3)]
    [InlineData("History of Benalia", 40, 3)]
    [InlineData("Rock", 2, 2)]
    public void Lost_to_Legend_buries_a_historic_permanent_three_cards_deep(string wants, int library, int depth)
    {
        var notes = new Noting(new Do(wants));
        var game = Start(notes);
        Deplete(game, library, P1);
        ObjectId[] all = [Put(game, Rock(), P1), Put(game, Body("Legend") with { Supertypes = ["Legendary"] }, P1), Put(game, "History of Benalia", P1)];
        Foe(game);
        Put(game, "Karakas", P1);
        var it = all.Single(x => game.State.Object(x).Card.Name == wants);
        Play(game, "Lost to Legend", "{W}{W}");
        Assert.Equal("History of Benalia|Legend|Rock", notes.Offered[0]);
        Assert.Equal((depth, library + 1), (game.P1().Library.IndexOf(it), Library(game, P1)));
    }

    [Fact]
    public void Return_to_the_Light_Realms_returns_every_nonland_permanent_card()
    {
        var game = Start();
        foreach (var card in new[] { Rock(), Rock(), Bear, Aura(), Named("Jace Beleren"), Named("Forest"), Spark() }) Bury(game, card);
        Bury(game, Bear, P1);
        Play(game, "Return to the Light Realms", "{7}{W}{W}");
        Assert.Equal(("Aurora|Jace Beleren|Rock|Rock|Test Bear", 3, 1), (Board(game), game.P0().Graveyard.Count, game.P1().Graveyard.Count));
    }

    [Fact]
    public void Restoration_Seminar_comes_again_in_each_first_main_phase()
    {
        var notes = new Noting(new Do("A|B|C"));
        var game = Start(notes);
        foreach (var card in new[] { Rock("A"), Aura("B"), Body("C"), Named("Forest"), Spark() }) Bury(game, card);
        var it = Play(game, "Restoration Seminar", "{5}{W}{W}");
        Assert.Equal(("A|B|C", "A", Zone.Exile), (notes.Offered[0], Board(game), In(game, it)));
        Turn(game, P1);
        Assert.Equal("A", Board(game));
        Turn(game, P0);
        Assert.Equal(("A|B", Zone.Exile), (Board(game), In(game, it)));
        Combat(game, Step.Main2, []);
        Assert.Equal("A|B", Board(game));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal("A|B|C", Board(game));
    }

    [Theory]
    [InlineData("{2}{U}", "Foe|Gear", "Foe")]
    [InlineData("{U}", "Soldier|Soldier", "Soldier")]
    public void Repeal_returns_a_permanent_of_just_that_mana_value_and_draws(string mana, string offered, string wants)
    {
        var notes = new Noting(new Do(wants));
        var game = Start(notes);
        foreach (var card in new[] { Body("Foe"), Rock("Gear", "{2}"), Rock("One"), Body("Three", cost: "{3}"), Named("Forest") }) Put(game, card, P1);
        Cast(game, "Raise the Alarm", P1);
        Spend(game, "Repeal", mana);
        Assert.Equal((offered, 1, wants == "Foe" ? 1 : 0, wants == "Foe" ? 2 : 1), (notes.Offered[0], Hand(game), Hand(game, P1), Tokens(game, P1).Count));
    }

    [Fact]
    public void Displacement_Wave_returns_all_of_that_mana_value_or_less()
    {
        var game = Start();
        ObjectId[] all = [Foe(game), Put(game, Rock("One"), P0), Foe(game, cost: "{2}{G}"), Put(game, "Forest", P1)];
        Cast(game, "Raise the Alarm", P1);
        Spend(game, "Displacement Wave", "{2}{U}{U}");
        Assert.Equal(("Hand,Hand,Battlefield,Battlefield", 0), (Zones(game, all), Tokens(game, P1).Count));
    }

    [Fact]
    public void Aetherize_returns_all_attackers()
    {
        var game = Start();
        ObjectId[] all = [Foe(game), Mine(game, name: "Lent"), Foe(game, name: "Home"), Mine(game)];
        Give(game, all[1], P1);
        Turn(game, P1);
        Combat(game, Step.BeginCombat, all[..2]);
        Combat(game, Step.DeclareAttackers, all[..2]);
        Play(game, "Aetherize", "{3}{U}");
        Assert.Equal(("Hand,Hand,Battlefield,Battlefield", "Lent", "Foe"), (Zones(game, all), InHand(game), InHand(game, P1)));
    }

    [Theory]
    [InlineData(true, "20:25")]
    [InlineData(false, "25:20")]
    public void Condemn_buries_an_attacker_and_its_controller_gains_its_toughness(bool theirs, string lives)
    {
        var notes = new Noting(new Do());
        var game = Start(notes);
        var it = theirs ? Foe(game, 3, 3) : Mine(game, 3, 3);
        Foe(game, name: "Home");
        Count(game, it, "+1/+1", 2);
        Turn(game, theirs ? P1 : P0);
        Combat(game, Step.BeginCombat, [it]);
        Combat(game, Step.DeclareAttackers, [it]);
        Play(game, "Condemn", "{W}");
        Assert.Equal((theirs ? "Foe" : "Mine", lives, it), (notes.Offered[0], Lives(game), game.State.Player(theirs ? P1 : P0).Library.Last()));
    }

    [Fact]
    public void Condemn_pays_the_controller_and_buries_it_with_the_owner()
    {
        var game = Start();
        var it = Mine(game, 1, 4);
        Give(game, it, P1);
        Turn(game, P1);
        Combat(game, Step.BeginCombat, [it]);
        Combat(game, Step.DeclareAttackers, [it]);
        Play(game, "Condemn", "{W}");
        Assert.Equal(("20:24", it), (Lives(game), game.P0().Library.Last()));
    }

    [Theory]
    [InlineData("{2}{W}{B}{W}", "Two|Zwei")]
    [InlineData("{B}{B}{B}", "Hangarback Walker")]
    public void Immortal_Servitude_returns_each_creature_card_of_just_that_mana_value(string mana, string taken)
    {
        var game = Start();
        foreach (var card in new[] { Body("Two"), Body("Zwei", cost: "{W}{B}"), Body("One", cost: "{W}"), Body("Three", cost: "{3}"), Rock("Gear", "{2}"), Named("Hangarback Walker") }) Bury(game, card);
        Bury(game, Body("Theirs"), P1);
        Put(game, "Glorious Anthem");
        Spend(game, "Immortal Servitude", mana);
        Assert.Equal(taken, Board(game).Replace("Glorious Anthem|", ""));
    }

    /// <summary>Puts an Aura, or what is attached likewise, onto a creature.</summary>
    static ObjectId Wear(Game game, string attachment, ObjectId on, PlayerId? by = null)
    {
        var id = Hold(game, Named(attachment), by);
        game.MoveToZone(id, Zone.Battlefield, by ?? P0, attachTo: on);
        Settle(game);
        return id;
    }

    [Theory]
    [InlineData("{2}{B}", 20)]
    [InlineData("{2}", 18)]
    public void Postmortem_Lunge_lends_a_creature_of_that_mana_value_for_a_turn(string mana, int life)
    {
        var notes = new Noting(new Do("A", number: 2));
        var game = Start(notes);
        foreach (var card in new[] { Body("A"), Body("B"), Body("One", cost: "{G}"), Body("Three", cost: "{2}{G}"), Rock("Two", "{2}") }) Bury(game, card);
        Spend(game, "Postmortem Lunge", mana);
        var it = game.State.Battlefield.Single().Id;
        Assert.Equal(("A|B", "A", true, life), (notes.Offered[0], Board(game), Has(game, it, "Haste"), Life(game)));
        Begin(game, Step.End);
        Assert.Equal(Zone.Exile, In(game, it));
    }

    [Fact]
    public void Postmortem_Lunge_leaves_it_where_it_went()
    {
        var game = Start();
        var it = Bury(game, Bear);
        Spend(game, "Postmortem Lunge", "{2}{B}");
        Dies(game, it);
        Begin(game, Step.End);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Raise_the_Past_returns_all_small_creature_cards()
    {
        var game = Start();
        foreach (var card in new[] { Body("A"), Body("B"), Body("One", cost: "{G}"), Body("Three", cost: "{2}{G}"), Rock() }) Bury(game, card);
        Bury(game, Body("Theirs"), P1);
        Play(game, "Raise the Past", "{2}{W}{W}");
        Assert.Equal("A|B|One", Board(game));
    }

    [Theory]
    [InlineData("Helping Hand", "{W}", true, "2/2")]
    [InlineData("Generous Revival", "{2}{W}", false, "3/3")]
    public void It_returns_a_creature_card_of_mana_value_three_or_less(string card, string mana, bool tapped, string size)
    {
        var notes = new Noting(new Do("Three"));
        var game = Start(notes);
        foreach (var x in new[] { Body("Three", cost: "{2}{G}"), Body("Two"), Body("Four", cost: "{3}{G}"), Rock() }) Bury(game, x);
        Bury(game, Body("Theirs"), P1);
        Play(game, card, mana);
        var it = game.State.Battlefield.Single().Id;
        Assert.Equal(("Three|Two", "Three", tapped, size, tapped ? 0 : 1), (notes.Offered[0], Board(game), Tapped(game, it), PT(game, it), Counters(game, it)));
    }

    [Fact]
    public void Generous_Revival_has_flashback()
    {
        var game = Start();
        var (bear, it) = (Bury(game, Bear), Bury(game, Named("Generous Revival")));
        Spend(game, it, "{4}{W}", "with flashback", exact: true);
        Assert.Equal((1, Zone.Exile), (Counters(game, bear), In(game, it)));
    }

    [Theory]
    [InlineData("{6}{B}{B}", 0)]
    [InlineData("{3}{B}", 4)]
    public void Bloodline_Bidding_returns_all_of_a_creature_type_with_convoke(string mana, int helpers)
    {
        var game = Start(new Do(says: "Goblin"));
        foreach (var (name, type) in new[] { ("G1", "Goblin"), ("G2", "Goblin Wizard"), ("Elf", "Elf"), ("Shifter", "Shapeshifter") }) Bury(game, Body(name, type: type, keywords: name == "Shifter" ? "Changeling" : ""));
        Bury(game, Body("Theirs", type: "Goblin"), P1);
        var tapped = Enumerable.Range(0, helpers).Select(_ => Mine(game, name: "Helper", cost: "{B}")).ToList();
        Spend(game, "Bloodline Bidding", mana, exact: helpers == 0);
        Assert.Equal("G1|G2|Shifter", Board(game).Replace("Helper|", "").Replace("|Helper", ""));
        Assert.All(tapped, x => Assert.True(Tapped(game, x)));
    }

    [Fact]
    public void Faiths_Reward_returns_what_went_to_your_graveyard_from_the_battlefield_this_turn()
    {
        var game = Start();
        var old = Mine(game, name: "Old");
        Dies(game, old);
        Turn(game, P1);
        ObjectId[] all = [Mine(game), Put(game, Rock(), P0), Put(game, "Forest"), Foe(game, name: "Stolen"), Foe(game), Mine(game, name: "Lent")];
        Give(game, all[3], P0);
        Give(game, all[5], P1);
        foreach (var id in all) Dies(game, id);
        var thrown = Hold(game, Rock("Thrown"));
        game.MoveToZone(thrown, Zone.Graveyard);
        Play(game, "Faith's Reward", "{3}{W}");
        Assert.Equal(("Forest|Lent|Mine|Rock", "", Zone.Graveyard, Zone.Graveyard), (Board(game), Board(game, P1), In(game, old), In(game, thrown)));
    }

    [Fact]
    public void Planar_Birth_returns_all_basic_lands_tapped_to_their_owners()
    {
        var game = Start();
        foreach (var card in new[] { Named("Forest"), Named("Island"), Named("Karakas"), Bear }) Bury(game, card);
        foreach (var card in new[] { Named("Plains"), Named("Karakas") }) Bury(game, card, P1);
        Play(game, "Planar Birth", "{1}{W}");
        Assert.Equal(("Forest|Island", "Plains"), (Board(game), Board(game, P1)));
        Assert.All(game.State.Battlefield, x => Assert.True(x.Tapped));
    }

    [Theory]
    [InlineData("P0", 9, 0)]
    [InlineData("P1", 1, 8)]
    public void Breaking_mills_eight_cards(string who, int mine, int theirs)
    {
        var game = Start(new Do(who));
        Spend(game, "Breaking // Entering", "{U}{B}", exact: true);
        Assert.Equal((mine, theirs), (game.P0().Graveyard.Count, game.P1().Graveyard.Count));
    }

    [Fact]
    public void Entering_takes_a_creature_card_of_any_graveyard_with_haste_for_a_turn()
    {
        var notes = new Noting(new Do("Theirs"));
        var game = Start(notes);
        Bury(game, Body("Ours"));
        Bury(game, Rock());
        var it = Bury(game, Body("Theirs"), P1);
        Spend(game, "Breaking // Entering", "{4}{B}{R}", "back", exact: true);
        Assert.Equal(("Ours|Theirs", "Theirs", true), (notes.Offered[^1], Board(game), Has(game, it, "Haste")));
        Turn(game, P1);
        Assert.Equal(("Theirs", false), (Board(game), Has(game, it, "Haste")));
    }

    [Fact]
    public void Breaking_and_Entering_fused_take_what_was_just_milled()
    {
        var game = Start(new Do("P1|Milled"));
        Stack(game, P1, Rock(), Body("Milled"));
        Spend(game, "Breaking // Entering", "{4}{U}{B}{B}{R}", "fused", exact: true);
        Assert.Equal(("Milled", 7, 1), (Board(game), game.P1().Graveyard.Count, game.P0().Graveyard.Count));
    }

    [Theory]
    [InlineData("Disturbing Plot", "{1}{B}", "{B}", true)]
    [InlineData("Mine Excavation", "{1}{W}", "{W}", true)]
    [InlineData("Disturbing Plot", "{1}{B}", "{G}", false)]
    public void It_returns_a_card_of_any_graveyard_and_conspires(string card, string mana, string helpers, bool copied)
    {
        var notes = new Noting(new Do("A"));
        var game = Start(notes);
        ObjectId[] tapped = [Mine(game, cost: helpers), Mine(game, cost: helpers)];
        var creatures = card == "Disturbing Plot";
        Func<string, CardDefinition> make = name => creatures ? Body(name) : name == "B" ? Aura(name) : Rock(name);
        ObjectId[] cards = [Bury(game, make("A"), P1), Bury(game, make("B")), Bury(game, creatures ? Rock("No") : Body("No"), P1)];
        Play(game, card, mana, settle: false);
        Assert.Equal("A|B", notes.Offered.First(x => x.Contains('A')));
        Wants(game, "B");
        Settle(game);
        Assert.Equal(copied ? "Hand,Hand,Graveyard" : "Hand,Graveyard,Graveyard", Zones(game, cards));
        Assert.Equal((copied, copied, "A"), (Tapped(game, tapped[0]), Tapped(game, tapped[1]), InHand(game, P1)));
    }

    [Fact]
    public void Mine_Excavation_need_not_conspire()
    {
        var game = Start(new Do(no: "Conspire"));
        var helpers = new[] { Mine(game, cost: "{W}"), Mine(game, cost: "{W}") };
        ObjectId[] cards = [Bury(game, Rock()), Bury(game, Rock())];
        Play(game, "Mine Excavation", "{1}{W}");
        Assert.Equal((1, false), (Hand(game), Tapped(game, helpers[0])));
    }

    [Theory]
    [InlineData("bounced")]
    [InlineData("killed")]
    [InlineData("robbed of its counter")]
    public void From_the_Catacombs_takes_a_creature_that_will_be_exiled_and_the_initiative(string how)
    {
        var notes = new Noting(new Do("Theirs|Forest"));
        var game = Start(notes);
        Bury(game, Body("Ours"));
        Bury(game, Rock());
        var it = Bury(game, Body("Theirs"), P1);
        Play(game, "From the Catacombs", "{3}{B}{B}");
        Assert.Equal(("Ours|Theirs", "Theirs", 1), (notes.Offered[0], Board(game), Counters(game, it, "corpse")));
        Assert.Equal((P0, "Forest"), (game.State.Initiative, InHand(game)));
        if (how == "robbed of its counter") Count(game, it, "corpse", -1);
        if (how == "killed") Dies(game, it);
        else Cast(game, "Unsummon");
        Assert.Equal((Zone.Exile, P1), (In(game, it), game.State.Object(it).Owner));
    }

    [Fact]
    public void From_the_Catacombs_escapes_again_and_again()
    {
        var game = Start(new Do("Dead|Forest"));
        for (var i = 0; i < 4; i++) Bury(game, Rock());
        var (dead, it) = (Bury(game, Body("Dead"), P1), Bury(game, Named("From the Catacombs")));
        Assert.Null(Way(game, it, "{3}{B}{B}", "with escape"));
        Bury(game, Rock());
        Spend(game, it, "{3}{B}{B}", "with escape", exact: true);
        Assert.Equal(("Battlefield,Graveyard", 1, 5), (Zones(game, dead, it), game.P0().Graveyard.Count, game.P0().Exile.Count));
    }

    [Fact]
    public void Wisdom_of_Ages_returns_all_spells_and_lets_you_hold_them_for_the_rest_of_the_game()
    {
        var game = Start();
        for (var i = 0; i < 5; i++) { Bury(game, Spark()); Bury(game, Rite()); Hold(game, Rock(), P1); Hold(game, Rock(), P1); }
        Bury(game, Rock());
        Bury(game, Spark("Theirs"), P1);
        var it = Play(game, "Wisdom of Ages", "{4}{U}{U}{U}");
        Assert.Equal((10, "Rock", Zone.Exile), (Hand(game), Graveyard(game), In(game, it)));
        Turn(game, P1);
        Assert.Equal(10, Hand(game));
        Turn(game, P0);
        Assert.Equal(7, Hand(game, P1));
        Turn(game, P1);
        Assert.Equal(10, Hand(game));
    }

    [Theory]
    [InlineData(true, 40, "Milled", "Milled|Old")]
    [InlineData(false, 40, "Old", "Old")]
    [InlineData(true, 2, "Old", "Old")]
    public void Summon_Undead_may_mill_three_and_returns_a_creature_card_anyway(bool yes, int library, string taken, string offered)
    {
        var notes = new Noting(new Do("Milled|Old", yes: yes));
        var game = Start(notes);
        Bury(game, Body("Old"));
        Bury(game, Rock());
        if (library == 2) Deplete(game, 1);
        else Stack(game, P0, Rock(), Rock());
        Top(game, Body("Milled"));
        var before = Library(game);
        Play(game, "Summon Undead", "{4}{B}");
        Assert.Equal((taken, offered, offered == "Old" ? before : before - 3), (Board(game), notes.Offered.DefaultIfEmpty(offered).Last(), Library(game)));
    }

    /// <summary>Of the results offered takes the first or the last, and keeps them.</summary>
    sealed class Roller(bool last, IDecisionMaker by) : IDecisionMaker
    {
        public List<int> Results { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is not ChooseOne one || !int.TryParse(one.Options[0], out _)) return by.Decide(state, decision);
            Results.AddRange(one.Options.Select(int.Parse));
            return DecisionResponse.Choose(last ? 1 : 0);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Grave_Endeavor_shares_two_dice_between_counters_and_life(bool last)
    {
        var roller = new Roller(last, new Do("Dead"));
        var game = Start(roller);
        var it = Bury(game, Body("Dead"));
        Bury(game, Rock());
        Play(game, "Grave Endeavor", "{5}{B}{B}");
        Assert.Equal(2, roller.Results.Distinct().Count());
        Assert.All(roller.Results, x => Assert.InRange(x, 1, 10));
        var (kept, other) = last ? (roller.Results[1], roller.Results[0]) : (roller.Results[0], roller.Results[1]);
        Assert.Equal((Zone.Battlefield, kept, $"{20 + other}:{20 - other}"), (In(game, it), Counters(game, it), Lives(game)));
    }

    [Fact]
    public void Writ_of_Return_is_cast_again_by_the_creature_it_is_encoded_on()
    {
        var game = Start(new Do("Mine|A|B|C"));
        var mine = Mine(game);
        ObjectId[] dead = [Bury(game, Body("A")), Bury(game, Body("B")), Bury(game, Body("C"))];
        Bury(game, Body("Theirs"), P1);
        var it = Play(game, "Writ of Return", "{3}{B}{B}");
        Assert.Equal(("Battlefield,Graveyard,Graveyard", true, Zone.Exile), (Zones(game, dead), Tapped(game, dead[0]), In(game, it)));
        Fight(game, [mine]);
        Assert.Equal(("Battlefield,Battlefield,Graveyard", true, Zone.Exile), (Zones(game, dead), Tapped(game, dead[1]), In(game, it)));
        Fight(game, [dead[0]]);
        Assert.Equal(Zone.Graveyard, In(game, dead[2]));
    }

    [Fact]
    public void Writ_of_Return_may_go_to_the_graveyard()
    {
        var game = Start(new Do("A", yes: false));
        Mine(game);
        Bury(game, Body("A"));
        Assert.Equal(Zone.Graveyard, In(game, Play(game, "Writ of Return", "{3}{B}{B}")));
    }

    [Theory]
    [InlineData("Dead")]
    [InlineData("Rock")]
    [InlineData("Forest")]
    public void Mend_the_Wilds_puts_a_permanent_card_on_top_for_Woodland_Acolyte_to_draw(string wants)
    {
        var notes = new Noting(new Do(wants));
        var game = Start(notes);
        foreach (var card in new[] { Body("Dead"), Rock(), Named("Forest"), Spark() }) Bury(game, card);
        Bury(game, Rock("Theirs"), P1);
        var it = Spend(game, "Woodland Acolyte // Mend the Wilds", "{G}", "back", exact: true);
        Assert.Equal(("Dead|Forest|Rock", wants, Zone.Exile), (notes.Offered[0], OnTop(game, 1), In(game, it)));
        Spend(game, it, "{2}{W}", exact: true);
        Assert.Equal((wants, "2/2"), (InHand(game), PT(game, it)));
    }

    [Theory]
    [InlineData("Dead")]
    [InlineData("Forest")]
    public void Perennation_returns_a_permanent_that_lasts(string wants)
    {
        var notes = new Noting(new Do(wants));
        var game = Start(notes);
        foreach (var card in new[] { Body("Dead"), Named("Forest"), Spark() }) Bury(game, card);
        Play(game, "Perennation", "{3}{W}{B}{G}");
        var it = game.State.Battlefield.Single().Id;
        Assert.Equal(("Dead|Forest", wants, 1, 1), (notes.Offered[0], Board(game), Counters(game, it, "hexproof"), Counters(game, it, "indestructible")));
        Assert.True(Has(game, it, "Hexproof") && Has(game, it, "Indestructible"));
    }

    [Fact]
    public void Unbreakable_Bond_returns_a_creature_with_lifelink()
    {
        var notes = new Noting(new Do("Dead"));
        var game = Start(notes);
        var it = Bury(game, Body("Dead"));
        Bury(game, Rock());
        Bury(game, Body("Theirs"), P1);
        Play(game, "Unbreakable Bond", "{4}{B}");
        Assert.Equal(("Dead", 1), (notes.Offered[0], Counters(game, it, "lifelink")));
        Hit(game, it, P1, 2);
        Assert.Equal("22:18", Lives(game));
    }

    [Theory]
    [InlineData(2, "Gear|Two")]
    [InlineData(0, "Mox")]
    [InlineData(5, "")]
    public void Fix_Whats_Broken_pays_life_for_all_of_that_mana_value(int x, string taken)
    {
        var game = Start(new Do(number: x));
        foreach (var card in new[] { Body("Two"), Rock("Gear", "{2}"), Rock(), Aura("Two Aura", "{2}"), Rock("Mox", "{0}"), Named("Forest"), Body("Three", cost: "{3}") }) Bury(game, card);
        Bury(game, Body("Theirs"), P1);
        Play(game, "Fix What's Broken", "{2}{W}{B}");
        Assert.Equal((20 - x, taken), (Life(game), Board(game)));
    }

    [Theory]
    [InlineData(false, 2)]
    [InlineData(true, 0)]
    public void Stolen_by_the_Fae_leaves_as_many_Faeries_as_its_mana_value(bool gone, int count)
    {
        var notes = new Noting(new Do("Foe"));
        var game = Start(notes);
        var foe = Foe(game);
        Foe(game, name: "Three", cost: "{3}");
        Put(game, Rock("Gear", "{2}"), P1);
        Spend(game, "Stolen by the Fae", "{2}{U}{U}", settle: false);
        Assert.Equal("Foe", notes.Offered[0]);
        if (gone) game.MoveToZone(foe, Zone.Graveyard);
        Settle(game);
        Assert.Equal((gone ? Zone.Graveyard : Zone.Hand, string.Join("; ", Enumerable.Repeat("1/1 Blue Creature Faerie", count))), (In(game, foe), Made(game)));
        Assert.All(Tokens(game), x => Assert.True(Has(game, x.Id, "Flying")));
    }

    [Theory]
    [InlineData("Spell", false)]
    [InlineData("Rock", true)]
    public void Divide_by_Zero_returns_a_spell_or_permanent_and_you_learn(string wants, bool learns)
    {
        var notes = new Noting(new Do(wants + "|Spare", yes: learns));
        var game = Start(notes);
        Cast(game, "Raise the Alarm", P1);
        Put(game, Rock(), P1);
        Put(game, Rock("Mox", "{0}"), P1);
        Put(game, "Forest", P1);
        var spare = Hold(game, Rock("Spare"));
        Cast(game, Body("Spell", keywords: "Flash"), P1, settle: false);
        Play(game, "Divide by Zero", "{2}{U}", settle: false);
        Assert.Equal("Rock|Spell", notes.Offered[0]);
        Settle(game);
        Assert.Equal((wants, wants == "Spell" ? 0 : 1, 1), (InHand(game, P1), On(game, "Spell", P1), Hand(game)));
        Assert.Equal(learns ? Zone.Graveyard : Zone.Hand, In(game, spare));
    }

    [Fact]
    public void Ascend_from_Avernus_returns_creatures_and_planeswalkers_of_X_or_less()
    {
        var game = Start();
        foreach (var card in new[] { Body("Two"), Body("One", cost: "{G}"), Named("Jace Beleren"), Named("Liliana Vess"), Body("Four", cost: "{4}"), Rock() }) Bury(game, card);
        Bury(game, Body("Theirs"), P1);
        var it = Spend(game, "Ascend from Avernus", "{3}{W}{W}{W}");
        Assert.Equal(("Jace Beleren|One|Two", Zone.Exile), (Board(game), In(game, it)));
    }

    [Theory]
    [InlineData("Eternal Isolation", "{1}{W}", "Four|Giant")]
    [InlineData("Forced Landing", "{1}{G}", "Bird|Giant")]
    public void It_puts_such_a_creature_at_the_bottom(string card, string mana, string offered)
    {
        var notes = new Noting(new Do("Giant"));
        var game = Start(notes);
        var it = Foe(game, 5, 5, "Giant", keywords: "Flying");
        Foe(game, 4, 4, "Four");
        Foe(game, 3, 9, "Three");
        Mine(game, 1, 1, "Bird", keywords: "Flying");
        Give(game, it, P0);
        Play(game, card, mana);
        Assert.Equal((offered, it), (notes.Offered[0], game.P1().Library.Last()));
    }

    [Fact]
    public void Engulf_the_Shore_counts_your_Islands()
    {
        var game = Start();
        Lands(game, 2, "Island");
        Lands(game, 3, "Island", P1);
        foreach (var id in game.State.Battlefield.Select(x => x.Id).ToList()) game.Emit(new Tapped(id));
        ObjectId[] all = [Foe(game, 9, 1), Mine(game, 2, 2), Foe(game, 1, 3), Foe(game, 1, 1, "Grown")];
        Count(game, all[3], "+1/+1", 2);
        Play(game, "Engulf the Shore", "{3}{U}");
        Assert.Equal("Hand,Hand,Battlefield,Battlefield", Zones(game, all));
    }

    [Fact]
    public void Raise_the_Palisade_returns_all_but_one_creature_type()
    {
        var game = Start(new Do(says: "Goblin"));
        ObjectId[] all = [Foe(game, type: "Goblin"), Foe(game), Mine(game, type: "Elf Goblin"), Mine(game, type: "Elf"), Put(game, Rock(), P0)];
        Cast(game, "Raise the Alarm");
        Play(game, "Raise the Palisade", "{4}{U}");
        Assert.Equal(("Battlefield,Hand,Battlefield,Hand,Battlefield", 0), (Zones(game, all), Tokens(game).Count));
    }

    [Theory]
    [InlineData("Green", "Hand,Hand,Battlefield,Battlefield,Battlefield")]
    [InlineData("White", "Battlefield,Hand,Hand,Battlefield,Battlefield")]
    public void Wash_Out_returns_all_permanents_of_a_color(string color, string zones)
    {
        var game = Start(new Do(says: color));
        ObjectId[] all = [Foe(game), Mine(game, cost: "{G}{W}"), Put(game, Aura() with { Colors = [Color.White] }, P1), Put(game, Rock(), P1), Put(game, "Forest", P1)];
        Play(game, "Wash Out", "{3}{U}");
        Assert.Equal(zones, Zones(game, all));
    }

    [Theory]
    [InlineData(null, "{1}{U}", "Were|Wolf")]
    [InlineData("with cleave", "{3}{U}", "Foe|Were|Wolf")]
    public void Lunar_Rejection_returns_a_Wolf_or_Werewolf_or_cleft_any_creature_and_draws(string way, string mana, string offered)
    {
        var notes = new Noting(new Do("Foe|Were"));
        var game = Start(notes);
        ObjectId[] all = [Foe(game), Foe(game, name: "Were", type: "Human Werewolf"), Mine(game, name: "Wolf", type: "Wolf")];
        Put(game, Rock(), P1);
        Spend(game, "Lunar Rejection", mana, way, exact: true);
        Assert.Equal((offered, way is null ? "Battlefield,Hand,Battlefield" : "Hand,Battlefield,Battlefield", 1), (notes.Offered[0], Zones(game, all), Hand(game)));
    }

    [Theory]
    [InlineData("Dead")]
    [InlineData("Aurora")]
    public void Crime_takes_a_creature_or_enchantment_card_of_an_opponent(string wants)
    {
        var notes = new Noting(new Do(wants));
        var game = Start(notes);
        foreach (var card in new[] { Body("Dead"), Aura(), Rock() }) Bury(game, card, P1);
        Bury(game, Body("Ours"));
        Spend(game, "Crime // Punishment", "{3}{W}{B}", exact: true);
        Assert.Equal(("Aurora|Dead", wants), (notes.Offered[0], Board(game)));
    }

    [Fact]
    public void Punishment_destroys_all_of_that_mana_value()
    {
        var game = Start();
        ObjectId[] all = [Foe(game), Mine(game), Put(game, Rock("Gear", "{2}"), P1), Put(game, Aura("Light", "{1}{W}"), P1), Foe(game, cost: "{G}"), Put(game, Rock(), P0), Put(game, Thing("Walker", "{2}", "Planeswalker"), P1)];
        Count(game, all[6], "loyalty", 3);
        Spend(game, "Crime // Punishment", "{2}{B}{G}", "back");
        Assert.Equal("Graveyard,Graveyard,Graveyard,Graveyard,Battlefield,Battlefield", Zones(game, all[..6]));
    }

    [Theory]
    [InlineData("Dead")]
    [InlineData("Rock")]
    public void Beacon_of_Unrest_takes_a_card_and_is_shuffled_away(string wants)
    {
        var notes = new Noting(new Do(wants));
        var game = Start(notes);
        foreach (var card in new[] { Body("Dead"), Aura(), Rock() }) Bury(game, card, P1);
        Bury(game, Rock("Ours"));
        var it = Play(game, "Beacon of Unrest", "{3}{B}{B}");
        Assert.Equal(("Dead|Ours|Rock", wants, Zone.Library, 41), (notes.Offered[0], Board(game), In(game, it), Library(game)));
        Assert.Contains(game.Log, x => x is LibraryShuffled { Player: var player } && player == P0);
    }

    [Theory]
    [InlineData("Dead")]
    [InlineData("Heart of Kiran")]
    public void Back_on_Track_returns_a_creature_or_Vehicle_and_a_Pilot_who_crews_well(string wants)
    {
        var notes = new Noting(new Do(wants + "|Pilot"));
        var game = Start(notes);
        foreach (var card in new[] { Body("Dead"), Named("Heart of Kiran"), Rock() }) Bury(game, card);
        Play(game, "Back on Track", "{4}{B}");
        Assert.Equal(("Dead|Heart of Kiran", 1, "1/1 Colorless Creature Pilot"), (notes.Offered[0], On(game, wants), Made(game)));
        if (wants == "Dead") return;
        var vehicle = game.State.Battlefield.Single(x => x.Card.Name == wants).Id;
        Use(game, vehicle, "crew");
        Assert.Contains("Creature", Now(game, vehicle).Types);
        Assert.True(Tokens(game)[0].Tapped);
    }

    [Theory]
    [InlineData("Giant Beaver", true)]
    [InlineData("Seraphic Steed", false)]
    public void The_Pilot_of_Back_on_Track_saddles_three_but_not_four(string mount, bool can)
    {
        var game = Start();
        var bear = Bury(game, Bear);
        Play(game, "Back on Track", "{4}{B}");
        game.Emit(new Tapped(bear));
        Assert.Equal(can, Abilities(game, Put(game, mount)).Any(x => x.Text.Contains("saddle", StringComparison.OrdinalIgnoreCase)));
    }

    [Fact]
    public void Restore_the_Peace_returns_the_creatures_that_dealt_damage_this_turn()
    {
        var game = Start();
        ObjectId[] all = [Mine(game), Foe(game), Foe(game, name: "Idle"), Foe(game, name: "Dead"), Foe(game, name: "Yesterday")];
        Hit(game, all[4], P0, 1);
        Turn(game, P1);
        Turn(game, P0, Step.Untap, Step.Main1);
        Fight(game, [all[0]]);
        Hit(game, all[1], all[2], 1);
        Hit(game, all[3], P0, 1);
        Dies(game, all[3]);
        Play(game, "Restore the Peace", "{1}{W}{U}");
        Assert.Equal("Hand,Hand,Battlefield,Graveyard,Battlefield", Zones(game, all));
    }

    [Fact]
    public void Wave_Goodbye_spares_creatures_with_a_counter()
    {
        var game = Start();
        ObjectId[] all = [Mine(game), Foe(game), Mine(game), Foe(game), Put(game, Rock(), P0)];
        Count(game, all[0], "+1/+1", 1);
        Count(game, all[1], "+1/+1", 2);
        Count(game, all[2], "shield", 1);
        Play(game, "Wave Goodbye", "{2}{U}{U}");
        Assert.Equal("Battlefield,Battlefield,Hand,Hand,Battlefield", Zones(game, all));
    }

    [Theory]
    [InlineData("top", 0)]
    [InlineData("bottom", 40)]
    public void Not_Forgotten_puts_a_card_on_the_top_or_bottom_and_makes_a_Spirit(string says, int at)
    {
        var notes = new Noting(new Do("Spark", yes: says == "top"));
        var game = Start(notes, new Do(yes: says != "top"));
        var it = Bury(game, Spark(), P1);
        Bury(game, Rock());
        Play(game, "Not Forgotten", "{1}{W}");
        Assert.Equal(("Rock|Spark", at, "1/1 White Creature Spirit", ""), (notes.Offered[0], game.P1().Library.IndexOf(it), Made(game), Made(game, P1)));
        Assert.True(Has(game, Tokens(game)[0].Id, "Flying"));
    }

    [Fact]
    public void False_Mourning_puts_any_card_back_on_top()
    {
        var notes = new Noting(new Do("Spark"));
        var game = Start(notes);
        foreach (var card in new[] { Spark(), Rock(), Named("Forest") }) Bury(game, card);
        Bury(game, Rock("Theirs"), P1);
        Play(game, "False Mourning", "{G}");
        Assert.Equal(("Forest|Rock|Spark", "Spark"), (notes.Offered[0], OnTop(game, 1)));
    }

    [Fact]
    public void Continue_returns_four_creatures_that_died_this_turn()
    {
        var notes = new Noting(new Do("A|B|C|D"));
        var game = Start(notes);
        Dies(game, Mine(game, name: "Old"));
        Turn(game, P1);
        foreach (var name in new[] { "A", "B", "C", "D", "E" }) Dies(game, Mine(game, name: name));
        Dies(game, Foe(game));
        Dies(game, Put(game, Rock(), P0));
        game.MoveToZone(Hold(game, Body("Thrown")), Zone.Graveyard);
        Play(game, "Continue?", "{1}{W}");
        Assert.Equal(("A|B|C|D|E", "A|B|C|D"), (notes.Offered[0], Board(game)));
    }

    [Fact]
    public void Retrieve_takes_a_creature_and_another_permanent_card()
    {
        var notes = new Noting(new Do("Golem|Forest"));
        var game = Start(notes);
        foreach (var card in new[] { Body("Dead"), Thing("Golem", "{3}", "Artifact", "Creature"), Rock(), Named("Forest"), Spark() }) Bury(game, card);
        var it = Play(game, "Retrieve", "{2}{G}");
        Assert.Equal(["Dead|Golem", "Forest|Rock"], notes.Offered);
        Assert.Equal(("Forest|Golem", Zone.Exile), (InHand(game), In(game, it)));
    }

    [Theory]
    [InlineData("", "{4}{B}{B}")]
    [InlineData("Cleric|Cleric|Bear|Rogue", "{2}{B}{B}")]
    [InlineData("Cleric|Rogue|Warrior|Wizard|Cleric Wizard", "{B}{B}")]
    public void Thwart_the_Grave_is_cheaper_for_a_party_and_returns_two(string party, string mana)
    {
        var notes = new Noting(new Do("Dead|Priest"));
        var game = Start(notes);
        foreach (var type in party.Split('|', StringSplitOptions.RemoveEmptyEntries)) Mine(game, name: type, type: type);
        Foe(game, type: "Wizard");
        foreach (var (name, type) in new[] { ("Dead", "Bear"), ("Priest", "Cleric"), ("Knave", "Rogue") }) Bury(game, Body(name, type: type));
        Bury(game, Rock());
        Play(game, "Thwart the Grave", mana);
        Assert.Equal("Dead|Knave|Priest", notes.Offered[0]);
        Assert.Equal((1, 1, 0), (On(game, "Dead"), On(game, "Priest"), On(game, "Knave")));
        Assert.Equal("Knave|Priest", notes.Offered[1]);
    }

    [Theory]
    [InlineData("{4}{U}", 0)]
    [InlineData("{1}{U}", 3)]
    public void Rite_of_Undoing_returns_one_of_each_side_with_delve(string mana, int buried)
    {
        var notes = new Noting(new Do("Foe|Mine"));
        var game = Start(notes);
        for (var i = 0; i < buried; i++) Bury(game, Rock("R" + i));
        var it = Hold(game, Named("Rite of Undoing"));
        var foe = Foe(game);
        Put(game, Rock(), P1);
        Assert.Null(Way(game, it, "{4}{U}"));
        ObjectId[] all = [foe, Mine(game)];
        Put(game, Aura(), P0);
        Spend(game, it, mana, exact: true);
        Assert.Contains("Aurora|Mine", notes.Offered);
        Assert.Contains("Foe|Rock", notes.Offered);
        Assert.Equal(("Hand,Hand", buried), (Zones(game, all), game.P0().Exile.Count));
    }

    [Fact]
    public void Word_of_Undoing_takes_your_white_Auras_along()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 5, 5);
        ObjectId[] auras = [Wear(game, "Holy Strength", foe), Wear(game, "Holy Strength", foe), Wear(game, "Unholy Strength", foe), Wear(game, "Pacifism", foe, P1)];
        var elsewhere = Wear(game, "Holy Strength", Mine(game));
        Play(game, "Word of Undoing", "{U}");
        Assert.Equal(("Hand", "Hand,Hand,Graveyard,Graveyard", "Battlefield"), (Zones(game, foe), Zones(game, auras), Zones(game, elsewhere)));
        Assert.Equal("Holy Strength|Holy Strength", InHand(game));
    }

    [Fact]
    public void Churning_Eddy_returns_a_creature_and_a_land()
    {
        var game = Start(new Do("Foe|Island"));
        var it = Hold(game, Named("Churning Eddy"));
        var foe = Foe(game);
        Assert.False(CanCast(game, it));
        ObjectId[] all = [foe, Put(game, "Island", P1), Put(game, "Forest", P1), Mine(game)];
        Spend(game, it, "{3}{U}", exact: true);
        Assert.Equal("Hand,Hand,Battlefield,Battlefield", Zones(game, all));
    }

    [Fact]
    public void Echoing_Truth_returns_all_of_one_name()
    {
        var game = Start(new Do("Twin"));
        ObjectId[] all = [Foe(game, name: "Twin"), Mine(game, name: "Twin"), Foe(game)];
        Cast(game, "Raise the Alarm", P1);
        Play(game, "Echoing Truth", "{1}{U}");
        Assert.Equal(("Hand,Hand,Battlefield", 2), (Zones(game, all), Tokens(game, P1).Count));
        Wants(game, "Soldier");
        Play(game, "Echoing Truth", "{1}{U}");
        Assert.Empty(Tokens(game, P1));
    }

    [Theory]
    [InlineData(true, "Battlefield")]
    [InlineData(false, "Hand")]
    public void Ashayas_Enduring_Bond_discovers_for_the_mana_spent(bool yes, string zone)
    {
        var game = Start(new Do(yes: yes));
        var it = Hold(game, Named("Ashaya's Enduring Bond"));
        Assert.Null(Way(game, it, "{1}{R}{G}"));
        Put(game, Body("Legend") with { Supertypes = ["Legendary"] }, P0);
        var found = Stack(game, P0, Named("Forest"), Body("Four", cost: "{4}"), Body("Three", cost: "{3}"), Rock());
        Spend(game, it, "{1}{R}{G}", exact: true);
        Assert.Equal($"Library,Library,{zone},Library", Zones(game, found));
        Assert.Equal(("Rock", "Forest|Four"), (OnTop(game, 1), AtBottom(game, 2)));
    }

    [Fact]
    public void Dredge_the_Mire_takes_the_creature_card_they_choose()
    {
        var theirs = new Noting(new Do("Weak"));
        var game = Start(new Do("Strong"), theirs);
        foreach (var card in new[] { Body("Strong", 9, 9), Body("Weak", 1, 1), Rock() }) Bury(game, card, P1);
        Bury(game, Body("Ours"));
        Play(game, "Dredge the Mire", "{3}{B}");
        Assert.Equal(("Strong|Weak", "Weak"), (theirs.Offered[0], Board(game)));
    }

    [Theory]
    [InlineData(null, "{B}", "One|Two", "Two")]
    [InlineData("with cleave", "{2}{B}", "One|Three|Two", "Three")]
    public void Dread_Fugue_takes_a_small_card_or_cleft_any_nonland_card(string way, string mana, string offered, string taken)
    {
        var notes = new Noting(new Do("P1|Three|Two"));
        var game = Start(notes);
        foreach (var card in new[] { Body("Two"), Rock("One"), Body("Three", cost: "{3}"), Named("Forest") }) Hold(game, card, P1);
        Spend(game, "Dread Fugue", mana, way, exact: true);
        Assert.Equal((offered, taken), (notes.Offered[^1], Graveyard(game, P1)));
    }

    [Theory]
    [InlineData("Harsh Scrutiny", "{B}", "Three|Two", "Two")]
    [InlineData("Pelakka Predation // Pelakka Caverns", "{2}{B}", "Four|Three", "Four")]
    public void It_takes_such_a_card_from_the_hand_of_an_opponent(string card, string mana, string offered, string taken)
    {
        var notes = new Noting(new Do("P1|Four|Two"));
        var game = Start(notes);
        foreach (var x in new[] { Body("Two"), Rock("One"), Body("Three", cost: "{3}"), Rock("Four", "{4}"), Named("Forest") }) Hold(game, x, P1);
        Play(game, card, mana);
        Assert.DoesNotContain(notes.Offered, x => x.Contains("P0"));
        Assert.Contains(offered, notes.Offered);
        Assert.Equal(taken, Graveyard(game, P1));
    }

    [Fact]
    public void Harsh_Scrutiny_scries_even_if_there_is_no_creature_card()
    {
        var game = Start(new Do("P1|First"));
        Hold(game, Rock(), P1);
        var it = Top(game, Rock("First"));
        Play(game, "Harsh Scrutiny", "{B}");
        Assert.Equal((1, it), (Hand(game, P1), game.P0().Library.Last()));
    }

    [Fact]
    public void Pelakka_Caverns_enters_tapped_and_makes_black_mana()
    {
        var game = Start();
        var it = Hold(game, Named("Pelakka Predation // Pelakka Caverns"));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<PlayLand>().Single(x => x.Card == it && x.Back), P0);
        Settle(game);
        Assert.True(Tapped(game, it));
        Assert.Equal("B", TapsFor(game, it));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Fell_Beasts_Shriek_taps_and_goads_the_creature_they_choose(bool spliced)
    {
        var game = Start(new Do("P1|Foe"), new Do("Weak"));
        ObjectId[] all = [Foe(game, 3, 3), Foe(game, 1, 1, "Weak"), Mine(game)];
        if (spliced)
        {
            var it = Hold(game, Named("Fell Beast's Shriek"));
            var bolt = Hold(game, Named("Lightning Bolt"));
            Spend(game, bolt, "{2}{U}{R}{R}");
            Assert.Equal(("20:17", Zone.Hand), (Lives(game), In(game, it)));
        }
        else Play(game, "Fell Beast's Shriek", "{U}{R}");
        Assert.Equal("False True False", string.Join(" ", all.Select(x => Tapped(game, x))));
        Turn(game, P1, Step.Untap, Step.Main1);
        Fight(game, []);
        Assert.Equal(19, Life(game));
        Turn(game, P0);
        Turn(game, P1, Step.Untap, Step.Main1);
        Fight(game, []);
        Assert.Equal(19, Life(game));
    }

    [Theory]
    [InlineData("Mine", false, "Battlefield,Graveyard,Graveyard,Battlefield")]
    [InlineData("Foe", false, "Graveyard,Battlefield,Graveyard,Battlefield")]
    [InlineData("nothing", true, "Graveyard,Graveyard,Graveyard,Battlefield")]
    public void Duneblast_destroys_all_creatures_but_one_at_most(string wants, bool few, string zones)
    {
        var game = Start(new Do(wants, few: few));
        ObjectId[] all = [Mine(game), Foe(game), Mine(game, name: "Other"), Put(game, Rock(), P0)];
        Play(game, "Duneblast", "{4}{W}{B}{G}");
        Assert.Equal(zones, Zones(game, all));
    }

    [Fact]
    public void Cytoshape_makes_a_creature_another_until_end_of_turn()
    {
        var notes = new Noting(new Do("Ogre"));
        var game = Start(new Do("Legend"));
        var legend = Put(game, Body("Legend") with { Supertypes = ["Legendary"] }, P0);
        Foe(game, 5, 4, "Ogre", "Ogre", "{R}", "Trample");
        Count(game, legend, "+1/+1", 1);
        Play(game, "Cytoshape", "{1}{G}{U}", settle: false);
        ((IDecisionMaker[])typeof(Game).GetField("_agents", Hidden).GetValue(game))[0] = notes;
        Settle(game);
        Assert.DoesNotContain(notes.Offered, x => x.Contains("Legend"));
        Assert.Equal(("6/5 Red Creature Ogre", true, "Ogre"), (Looks(game, legend), Has(game, legend, "Trample"), game.State.Object(legend).Card.Name));
        Turn(game, P1);
        Assert.Equal(("3/3 Green Creature Bear", "Legend"), (Looks(game, legend), game.State.Object(legend).Card.Name));
    }

    [Fact]
    public void Brought_Back_returns_two_permanents_lost_this_turn_tapped()
    {
        var notes = new Noting(new Do("Forest|Mine"));
        var game = Start(notes);
        Dies(game, Mine(game, name: "Old"));
        Turn(game, P1);
        ObjectId[] all = [Mine(game), Put(game, "Forest"), Put(game, Rock(), P0)];
        foreach (var id in all) Dies(game, id);
        Dies(game, Foe(game));
        Bury(game, Spark());
        game.MoveToZone(Hold(game, Rock("Thrown")), Zone.Graveyard);
        Play(game, "Brought Back", "{W}{W}");
        Assert.Equal(("Forest|Mine|Rock", "Forest|Mine"), (notes.Offered[0], Board(game)));
        Assert.All(game.State.Battlefield, x => Assert.True(x.Tapped));
    }

    [Fact]
    public void Turn_the_Earth_shuffles_cards_back_and_gains_life_twice()
    {
        var game = Start(new Do("A|B|C|D"));
        ObjectId[] cards = [Bury(game, Rock("A")), Bury(game, Spark("B"), P1), Bury(game, Rock("C"), P1), Bury(game, Rock("D"), P1)];
        var it = Play(game, "Turn the Earth", "{G}");
        Assert.Equal(("Library,Library,Library,Graveyard", 41, 42, 22), (Zones(game, cards), Library(game), Library(game, P1), Life(game)));
        Assert.Equal([P0, P1], game.Log.OfType<LibraryShuffled>().Where(x => x.EffectOf is not null).Select(x => x.Player).Order(Comparer<PlayerId>.Create((a, b) => a.Value - b.Value)));
        Wants(game, "nothing", few: true);
        Spend(game, it, "{1}{G}", "with flashback", exact: true);
        Assert.Equal((Zone.Graveyard, 24, Zone.Exile), (In(game, cards[3]), Life(game), In(game, it)));
    }

    [Fact]
    public void Crush_Underfoot_has_your_Giant_deal_the_damage()
    {
        var notes = new Noting(new Do("Foe|Small"));
        var game = Start(notes);
        var foe = Foe(game, 1, 9);
        Foe(game, 9, 9, "Theirs", "Giant");
        Mine(game, 3, 3, "Small", "Giant", keywords: "Lifelink");
        Mine(game, 6, 6, "Large", "Giant");
        Mine(game, 7, 7);
        Play(game, "Crush Underfoot", "{1}{R}");
        Assert.Equal((3, 23), (Damage(game, foe), Life(game)));
        Assert.Contains("Large|Small", notes.Offered);
    }

    [Fact]
    public void Crush_Underfoot_without_a_Giant_does_nothing()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 1, 9);
        Mine(game, 7, 7);
        Play(game, "Crush Underfoot", "{1}{R}");
        Assert.Equal(0, Damage(game, foe));
    }

    [Theory]
    [InlineData(null, "{2}{U}", "3/3 Colorless Artifact Creature Golem")]
    [InlineData("with overload", "{6}{U}", "1/1 Colorless Artifact Creature Golem; 3/3 Colorless Artifact Creature Golem")]
    public void March_of_Progress_copies_one_artifact_creature_or_each(string way, string mana, string made)
    {
        static CardDefinition Golem(string name, int size) => Thing(name, "{3}", "Artifact", "Creature") with { Subtypes = ["Golem"], Power = size, Toughness = size };
        var notes = new Noting(new Do("Big"));
        var game = Start(notes);
        Count(game, Put(game, Golem("Big", 3), P0), "+1/+1", 2);
        Put(game, Golem("Little", 1) with { Keywords = ["Shroud"] }, P0);
        Put(game, Golem("Theirs", 7), P1);
        Mine(game);
        Put(game, Rock(), P0);
        Spend(game, "March of Progress", mana, way, exact: true);
        Assert.Equal(made, Made(game));
        if (way is null) Assert.Equal("Big", notes.Offered[0]);
        else Assert.Empty(notes.Offered);
    }

    [Theory]
    [InlineData(0, "Four")]
    [InlineData(4, "Five|Four")]
    [InlineData(3, "Four")]
    public void Too_Evil_to_Stay_Dead_returns_any_creature_with_teamwork(int power, string offered)
    {
        var notes = new Noting(new Do("Helper|Five|Four"));
        var game = Start(notes);
        foreach (var card in new[] { Body("Four", cost: "{4}"), Body("Five", cost: "{5}"), Rock() }) Bury(game, card);
        ObjectId[] helpers = power == 0 ? [] : [Mine(game, 1, 1, "Helper"), Mine(game, power - 1, 1, "Helper")];
        Play(game, "Too Evil to Stay Dead", "{2}{B}");
        Assert.Contains(offered, notes.Offered);
        Assert.Equal((1, 0), power == 4 ? (On(game, "Five"), On(game, "Four")) : (On(game, "Four"), On(game, "Five")));
        Assert.All(helpers, x => Assert.Equal(power == 4, Tapped(game, x)));
    }

    [Fact]
    public void Grim_Return_takes_a_creature_that_died_this_turn()
    {
        var notes = new Noting(new Do("Foe"));
        var game = Start(notes);
        Dies(game, Foe(game, name: "Old"));
        Turn(game, P1);
        Dies(game, Foe(game));
        Dies(game, Mine(game));
        Dies(game, Put(game, Rock(), P1));
        game.MoveToZone(Hold(game, Body("Thrown"), P1), Zone.Graveyard);
        Play(game, "Grim Return", "{2}{B}");
        Assert.Equal(("Foe|Mine", "Foe"), (notes.Offered[0], Board(game)));
    }

    [Theory]
    [InlineData("A", "Y")]
    [InlineData("B", "Z")]
    public void Hallowed_Burial_lets_each_owner_order_their_own(string mine, string theirs)
    {
        var game = Start(new Do(says: mine), new Do(says: theirs));
        foreach (var name in new[] { "A", "B" }) Mine(game, name: name);
        foreach (var name in new[] { "Y", "Z" }) Foe(game, name: name);
        Play(game, "Hallowed Burial", "{3}{W}{W}");
        Assert.Equal((mine == "A" ? "A|B" : "B|A", theirs == "Y" ? "Y|Z" : "Z|Y"), (Names(game, game.P0().Library.TakeLast(2)), Names(game, game.P1().Library.TakeLast(2))));
    }

    [Theory]
    [InlineData("Plow Under", "{3}{G}{G}", "B", "A", "A")]
    [InlineData("Misinformation", "{B}", "B", "A", "B")]
    public void The_right_player_orders_the_cards_on_their_library(string card, string mana, string you, string they, string top)
    {
        var game = Start(new Do(says: you), new Do(says: they));
        foreach (var name in new[] { "A", "B" }) Put(game, Thing(name, "{0}", "Land"), P1, card == "Plow Under" ? Zone.Battlefield : Zone.Graveyard);
        Play(game, card, mana);
        Assert.Equal(top, OnTop(game, 1, P1));
    }

    [Theory]
    [InlineData("Cartographer's Survey", "{3}{G}")]
    [InlineData("Deploy the Gatewatch", "{4}{W}{W}")]
    [InlineData("Kayla's Reconstruction", "{W}{W}{W}")]
    public void It_leaves_the_rest_in_an_order_nobody_knows(string card, string mana)
    {
        var orders = new HashSet<string>();
        var game = Start(new Do("nothing", few: true));
        for (var i = 0; i < 6; i++)
        {
            Stack(game, P0, [.. Enumerable.Range(0, 7).Select(x => Rock("R" + x))]);
            Play(game, card, mana);
            orders.Add(Names(game, game.P0().Library.TakeLast(7)));
        }
        Assert.InRange(orders.Count, 2, 6);
    }

    [Fact]
    public void Permission_Denied_without_its_target_silences_nobody()
    {
        var game = Start(new Do("Spark"));
        var spell = Cast(game, Spark(), P1, settle: false);
        Play(game, "Permission Denied", "{W}{U}", settle: false);
        Cast(game, "Counterspell");
        Assert.Equal(Zone.Graveyard, In(game, spell));
        Assert.True(CanCast(game, Hold(game, Spark(), P1), P1));
    }

    [Fact]
    public void Pull_does_not_sacrifice_what_another_player_controls_by_then()
    {
        var game = Start();
        ObjectId[] cards = [Bury(game, Body("A"), P1), Bury(game, Body("B"), P1)];
        Spend(game, "Push // Pull", "{4}{B}{R}", "back");
        Give(game, cards[0], P1);
        Begin(game, Step.End);
        Assert.Equal("Battlefield,Graveyard", Zones(game, cards));
    }

    [Fact]
    public void Writ_of_Return_serves_whoever_controls_the_creature()
    {
        var game = Start(new Do("Mine|A"), new Do("Theirs"));
        var mine = Mine(game);
        ObjectId[] dead = [Bury(game, Body("A")), Bury(game, Body("B")), Bury(game, Body("Theirs"), P1)];
        Play(game, "Writ of Return", "{3}{B}{B}");
        Give(game, mine, P1);
        Turn(game, P1, Step.Untap, Step.Main1);
        Fight(game, [mine]);
        Assert.Equal(("Battlefield,Graveyard,Battlefield", P1), (Zones(game, dead), Whose(game, dead[2])));
    }

    [Fact]
    public void Divide_by_Zero_cannot_save_a_flashed_back_spell_from_exile()
    {
        var game = Start(new Do("Engulfing Flames"), new Do("Mine"));
        var mine = Mine(game);
        var spell = Bury(game, Named("Engulfing Flames"), P1);
        Spend(game, spell, "{3}{R}", "with flashback", P1, settle: false);
        Play(game, "Divide by Zero", "{2}{U}");
        Assert.Equal((Zone.Exile, 0), (In(game, spell), Damage(game, mine)));
    }

    [Theory]
    [InlineData(0, "{1}{R}{G}", "Library,Library,Battlefield")]
    [InlineData(1, "{2}{R}{G}", "Library,Hand,Library")]
    public void Ashayas_Enduring_Bond_counts_what_a_tax_adds_and_what_it_finds_is_taxed_too(int taxes, string mana, string zones)
    {
        var game = Start();
        Put(game, Body("Legend") with { Supertypes = ["Legendary"] }, P0);
        for (var i = 0; i < taxes; i++) Put(game, "Sphere of Resistance", P1);
        var cards = Stack(game, P0, Body("Five", cost: "{5}"), Body("Four", cost: "{4}"), Body("Three", cost: "{3}"));
        Spend(game, "Ashaya's Enduring Bond", mana, exact: true);
        Assert.Equal(zones, Zones(game, cards));
    }

    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 40)]
    public void Arashin_Sovereign_asks_the_one_who_controlled_it(bool top, int at)
    {
        var game = Start(new Do(no: top ? null : "on top of its owner's library?"), new Do(yes: !top));
        var it = Put(game, "Arashin Sovereign", P1);
        Give(game, it, P0);
        Dies(game, it);
        Assert.Equal(at, game.P1().Library.IndexOf(it));
    }

    [Fact]
    public void Nefarious_Lich_has_you_choose_the_cards_to_exile()
    {
        var game = Start(new Do("B|C"));
        Put(game, "Nefarious Lich");
        ObjectId[] dead = [Bury(game, Rock("A")), Bury(game, Rock("B")), Bury(game, Rock("C")), Bury(game, Rock("D"))];
        Hit(game, Foe(game), P0, 2);
        Assert.Equal(("Graveyard,Exile,Exile,Graveyard", 20, false), (Zones(game, dead), Life(game), game.P0().Lost));
    }

    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 40)]
    public void Hinder_puts_the_countered_spell_where_its_caster_says(bool top, int at)
    {
        var game = Start(new Do("Spark", no: top ? null : "on top of its owner's library?"), new Do(yes: !top));
        var spell = Cast(game, Spark(), P1, settle: false);
        Play(game, "Hinder", "{1}{U}{U}");
        Assert.Equal((at, 20), (game.P1().Library.IndexOf(spell), Life(game)));
    }

    [Fact]
    public void Rejoin_the_Fight_returns_what_the_opponent_chooses()
    {
        var game = Start(new Do("Strong"), new Do("Weak"));
        var dead = new[] { Bury(game, Body("Strong")), Bury(game, Body("Weak")) };
        Play(game, "Rejoin the Fight", "{5}{B}");
        Assert.Equal("Graveyard,Battlefield", Zones(game, dead));
    }

    [Fact]
    public void Worldpurge_leaves_each_player_the_cards_they_choose()
    {
        var game = Start(new Do("Mine|Kept", few: true), new Do("Foe", few: true));
        ObjectId[] mine = [Mine(game), Hold(game, Rock("Kept")), Hold(game, Rock("Lost"))];
        ObjectId[] theirs = [Foe(game), Hold(game, Rock("Gone"), P1)];
        Play(game, "Worldpurge", "{4}{W}{W}{U}{U}");
        Assert.Equal(("Hand,Hand,Library", "Hand,Library"), (Zones(game, mine), Zones(game, theirs)));
        Assert.Equal((41, 41), (game.P0().Library.Count, game.P1().Library.Count));
    }
}
