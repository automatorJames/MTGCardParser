namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of the cards of parcel 018: "{T}:" on and off, spells and abilities allowed only at times, additional and alternative costs, and Sagas.</summary>
public sealed class Parcel018Tests : CardPlay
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

    static Game Start(Picks picks, IDecisionMaker second = null)
    {
        second ??= new Do();
        var game = Start((IDecisionMaker)picks, second);
        _agents.AddOrUpdate(game, [picks.Rest, second]);
        return game;
    }

    /// <summary>Plays the turn as Do, but takes the first action that is wanted as soon as it may.</summary>
    sealed class Takes(Func<GameState, LegalAction, bool> wanted, string says = null) : IDecisionMaker
    {
        readonly Do _rest = new(says: says);

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseAction choice && choice.Options.FindIndex(x => wanted(state, x)) is >= 0 and var at ? DecisionResponse.Choose(at) : _rest.Decide(state, decision);
    }

    static CardDefinition Body(string name, int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}", string keywords = "", string also = null, string super = null)
    {
        var card = Creature(name, power, toughness, type, cost) with { Keywords = [.. keywords.Split(' ', StringSplitOptions.RemoveEmptyEntries)] };
        if (also is not null) card = card with { Types = [also, "Creature"] };
        return super is null ? card : card with { Supertypes = [super] };
    }

    static ObjectId Mine(Game game, string name = "Mine", int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}", string keywords = "", string also = null, string super = null) =>
        Put(game, Body(name, power, toughness, type, cost, keywords, also, super), P0);

    static ObjectId Foe(Game game, string name = "Foe", int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}", string keywords = "", string also = null, string super = null) =>
        Put(game, Body(name, power, toughness, type, cost, keywords, also, super), P1);

    static ObjectId Hold(Game game, CardDefinition card, PlayerId? of = null) => Put(game, card, of ?? P0, Zone.Hand);

    static ObjectId Hold(Game game, string card, PlayerId? of = null) => Hold(game, Named(card), of);

    static ObjectId Bury(Game game, CardDefinition card, PlayerId? of = null) => Put(game, card, of ?? P0, Zone.Graveyard);

    static CardDefinition Relic(string name = "Relic", string cost = "{1}") => Thing(name, cost, "Artifact") with { Power = null, Toughness = null };

    static CardDefinition Rite(string name = "Rite", string cost = "{1}") => Thing(name, cost, "Sorcery") with { Power = null, Toughness = null };

    static CardDefinition Trick(string name = "Trick", string cost = "{1}") => Thing(name, cost, "Instant") with { Power = null, Toughness = null };

    static CardDefinition Charm(string name = "Charm", string cost = "{1}") => Thing(name, cost, "Enchantment") with { Power = null, Toughness = null };

    /// <summary>Puts these on top of a library, the first on top of all.</summary>
    static ObjectId[] Deck(Game game, PlayerId of, params CardDefinition[] cards) => [.. cards.Reverse().Select(x => Top(game, x, of)).ToList().AsEnumerable().Reverse()];

    static ObjectId[] Deck(Game game, params CardDefinition[] cards) => Deck(game, P0, cards);

    static ObjectId[] Lands(Game game, string name, int count, PlayerId? of = null) => [.. Enumerable.Range(0, count).Select(_ => Put(game, name, of))];

    static int Left(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Pool.Total;

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static PlayerId Controls(Game game, ObjectId id) => game.State.Object(id).Controller;

    static string Lives(Game game) => $"{Life(game)}:{Life(game, P1)}";

    static string Hands(Game game) => $"{Hand(game)}:{Hand(game, P1)}";

    static bool Shown(Game game, ObjectId id) => game.Log.OfType<Revealed>().Any(x => x.To is null && x.Objects.Contains(id));

    static int Shuffles(Game game, PlayerId? of = null) => game.Log.OfType<LibraryShuffled>().Count(x => x.Player == (of ?? P0));

    static void Gain(Game game, int amount, PlayerId? who = null)
    {
        game.ChangeLife(who ?? P0, amount, "test");
        Settle(game);
    }

    static string Words(Game game, ObjectId id, params string[] keywords) => string.Join(",", keywords.Where(x => Has(game, id, x)));

    static string Made(Game game, PlayerId? of = null) => string.Join(", ", Tokens(game, of).Select(x => Looks(game, x.Id)));

    static void Tap(Game game, params ObjectId[] ids)
    {
        foreach (var id in ids) game.Emit(new Tapped(id));
    }

    static string Turned(Game game, params ObjectId[] ids) => string.Concat(ids.Select(x => Tapped(game, x) ? "T" : "-"));

    static void Bounce(Game game, ObjectId id)
    {
        game.MoveToZone(id, Zone.Hand);
        Settle(game);
    }

    /// <summary>A turn of each player later, what came this turn has been there since an earlier one.</summary>
    static void Round(Game game)
    {
        Next(game, P1);
        Next(game, P0);
    }

    /// <summary>Player 0's answers from here on.</summary>
    static void Answers(Game game, IDecisionMaker with) =>
        _agents.GetValue(game, _ => [])[0] = ((IDecisionMaker[])typeof(Game).GetField("_agents", Hidden).GetValue(game))[0] = with;

    /// <summary>The ways offered to cast a card with just this mana in the pool: for its mana cost, or another way.</summary>
    static List<CastSpell> Ways(Game game, ObjectId card, string mana, bool other = false, PlayerId? by = null)
    {
        Pool(game, mana, by);
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).OfType<CastSpell>().Where(x => x.Card == card && x.Alternative != -1 == other).ToList();
    }

    static bool Can(Game game, ObjectId card, string mana, bool other = false, PlayerId? by = null) => Ways(game, card, mana, other, by).Count > 0;

    /// <summary>Casts a card from wherever it is with just this mana in the pool, all of which goes into it.</summary>
    static ObjectId Spend(Game game, ObjectId card, string mana, bool other = false, bool settle = true, PlayerId? by = null)
    {
        var ways = Ways(game, card, mana, other, by);
        Assert.True(ways.Count > 0, $"not castable for {mana}");
        game.Take(ways[0], by ?? P0);
        Assert.Equal(0, Left(game, by));
        if (settle) Settle(game);
        return card;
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

    /// <summary>The turn's lore counter, given by the engine as the first main phase begins, and the chapter it brings.</summary>
    static void Page(Game game) => Combat(game, Step.Main1, null);

    /// <summary>A Saga with its first chapters told in an earlier turn, the next to come with <see cref="Page"/>.</summary>
    static ObjectId Told(Game game, string name, int chapters)
    {
        var it = Enter(game, name);
        if (chapters > 1) Count(game, it, "lore", chapters - 1);
        Round(game);
        return it;
    }

    // ---- "{T}:" and nothing more to pay ----

    [Fact]
    public void Jhoira_Ageless_Innovator_puts_in_artifacts_as_costly_as_her_counters()
    {
        var game = Start(new Do("Man|Big|Gear"));
        ObjectId[] held = [Hold(game, Creature("Man", cost: "{1}")), Hold(game, Relic("Big", "{4}")), Hold(game, Relic("Gear", "{2}"))];
        var it = Play(game, "Jhoira, Ageless Innovator", "{U}{R}");
        Pay(game, it, "{T}");
        Assert.Equal((2, "Hand,Hand,Battlefield"), (Counters(game, it, "ingenuity"), Zones(game, held)));
        game.Untap(it);
        Pay(game, it, "{T}");
        Assert.Equal((4, "Hand,Battlefield,Battlefield"), (Counters(game, it, "ingenuity"), Zones(game, held)));
    }

    [Theory]
    [InlineData(true, "Hand,Battlefield")]
    [InlineData(false, "Hand,Hand")]
    public void Jhoira_Ageless_Innovator_counts_what_she_had_when_she_left(bool yes, string zones)
    {
        var game = Start(new Do("Big|Gear", yes: yes, few: !yes));
        ObjectId[] held = [Hold(game, Relic("Big", "{3}")), Hold(game, Relic("Gear", "{2}"))];
        var it = Put(game, "Jhoira, Ageless Innovator");
        Count(game, it, "ingenuity", 2);
        Pay(game, it, "{T}", settle: false);
        game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal(zones, Zones(game, held));
    }

    [Fact]
    public void Ellyn_Harbreeze_looks_at_a_card_for_each_token_its_controller_made_this_turn()
    {
        var game = Start(new Do("Third|Second"));
        Cast(game, "Raise the Alarm");
        Cast(game, "Raise the Alarm", P1);
        Dies(game, Tokens(game)[0].Id);
        var it = Play(game, "Ellyn Harbreeze, Busybody", "{3}{W}");
        var deck = Deck(game, Relic("First"), Relic("Second"), Relic("Third"));
        Pay(game, it, "{T}");
        Assert.Equal((Zone.Hand, 1, deck[2], deck[0]), (In(game, deck[1]), Hand(game), game.P0().Library[0], game.P0().Library[^1]));
        Round(game);
        game.Untap(it);
        Pay(game, it, "{T}");
        Assert.Equal((1, deck[2]), (Hand(game), game.P0().Library[0]));
    }

    [Fact]
    public void Maze_of_Shadows_takes_an_attacker_with_shadow_out_of_the_damage()
    {
        var game = Start(new Do("Idle|Man|Shade"));
        var it = PlayLand(game, "Maze of Shadows");
        Assert.Equal("C", TapsFor(game, it));
        var (idle, man, shade) = (Foe(game, "Idle", keywords: "Shadow"), Foe(game, "Man"), Foe(game, "Shade", 3, 3, keywords: "Shadow"));
        var mine = Mine(game, keywords: "Shadow");
        Next(game, P1);
        Assert.False(Offered(game, it, "", "untap"));
        ObjectId[] both = [man, shade];
        Combat(game, Step.BeginCombat, both);
        Combat(game, Step.DeclareAttackers, both);
        Assert.Equal("-TT", Turned(game, idle, man, shade));
        Pay(game, it, "{T}", "untap");
        Assert.Equal("-T-", Turned(game, idle, man, shade));
        Combat(game, Step.DeclareBlockers, both, (mine, shade));
        Combat(game, Step.CombatDamage, both, (mine, shade));
        Assert.Equal((18, 0, 0), (Life(game), Damage(game, mine), Damage(game, shade)));
        Hit(game, shade, P0, 3, combat: false);
        Hit(game, mine, shade, 1);
        Assert.Equal((15, 1), (Life(game), Damage(game, shade)));
    }

    [Fact]
    public void Kavaron_Turbodrone_speeds_up_a_creature_of_its_controller()
    {
        var game = Start(new Do("Foe|Mine"));
        var it = Play(game, "Kavaron Turbodrone", "{2}{R}");
        var (mine, foe) = (Mine(game), Foe(game));
        OnlyAsASorcery(game, it, "");
        Pay(game, it, "{T}");
        Assert.Equal(("3/3", true, "2/2"), (PT(game, mine), Has(game, mine, "Haste"), PT(game, foe)));
        Next(game, P1);
        Assert.Equal(("2/2", false), (PT(game, mine), Has(game, mine, "Haste")));
    }

    [Fact]
    public void Power_Matrix_gives_a_creature_three_abilities()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Power Matrix", "{4}");
        var mine = Mine(game);
        Next(game, P1);
        Pay(game, it, "{T}");
        string[] words = ["Flying", "FirstStrike", "Trample"];
        Assert.Equal(("3/3", "Flying,FirstStrike,Trample"), (PT(game, mine), Words(game, mine, words)));
        Next(game, P0);
        Assert.Equal(("2/2", ""), (PT(game, mine), Words(game, mine, words)));
    }

    [Theory]
    [InlineData(true, Zone.Graveyard)]
    [InlineData(false, Zone.Battlefield)]
    public void Heart_Wolf_dies_with_the_dwarf_it_helped_this_turn(bool thisTurn, Zone zone)
    {
        var game = Start(new Do("Mine|Dwarf"));
        var it = Play(game, "Heart Wolf", "{3}{R}");
        Assert.True(Has(game, it, "FirstStrike"));
        var mine = Mine(game);
        var dwarf = Mine(game, "Dwarf", type: "Dwarf");
        Assert.False(Offered(game, it));
        Combat(game, Step.BeginCombat, []);
        Pay(game, it, "{T}");
        Assert.Equal(("4/2", true, "2/2"), (PT(game, dwarf), Has(game, dwarf, "FirstStrike"), PT(game, mine)));
        if (!thisTurn) Next(game, P1);
        Bounce(game, mine);
        Bounce(game, dwarf);
        Assert.Equal(zone, In(game, it));
    }

    [Fact]
    public void Leering_Gargoyle_lands_to_block()
    {
        var game = Start();
        var it = Play(game, "Leering Gargoyle", "{1}{W}{U}");
        Assert.Equal(("2/2", true), (PT(game, it), Has(game, it, "Flying")));
        Pay(game, it, "{T}");
        Assert.Equal(("0/4", false), (PT(game, it), Has(game, it, "Flying")));
        Next(game, P1);
        Assert.Equal(("2/2", true), (PT(game, it), Has(game, it, "Flying")));
    }

    [Theory]
    [InlineData(false, "1/1", "2/2")]
    [InlineData(true, "2/2", null)]
    public void Serrated_Biskelion_shrinks_itself_and_another(bool gone, string own, string theirs)
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Serrated Biskelion", "{3}");
        var foe = Foe(game, power: 3, toughness: 3);
        Pay(game, it, "{T}", settle: false);
        if (gone) game.MoveToZone(foe, Zone.Hand);
        Settle(game);
        Assert.Equal(own, PT(game, it));
        if (!gone) Assert.Equal((theirs, 1), (PT(game, foe), Counters(game, foe, "-1/-1")));
    }

    [Fact]
    public void Wishing_Well_casts_the_card_that_costs_as_much_as_its_coins()
    {
        var game = Start(new Do("Man|Two|Lightning Bolt|P1"));
        var it = Play(game, "Wishing Well", "{3}{U}");
        Bury(game, Creature("Man", cost: "{G}"));
        var two = Bury(game, Rite("Two", "{2}"));
        var bolt = Bury(game, Named("Lightning Bolt"));
        OnlyAsASorcery(game, it, "");
        Pay(game, it, "{T}");
        Assert.Equal((1, 17, Zone.Exile, Zone.Graveyard), (Counters(game, it, "coin"), Life(game, P1), In(game, bolt), In(game, two)));
        game.Untap(it);
        Pay(game, it, "{T}");
        Assert.Equal((2, Zone.Exile, 1), (Counters(game, it, "coin"), In(game, two), game.Log.OfType<SpellCast>().Count(x => x.Item.Source == two)));
    }

    [Fact]
    public void Wishing_Well_lets_the_card_lie_if_its_controller_likes()
    {
        var game = Start(new Do("Lightning Bolt|P1", yes: false));
        var it = Put(game, "Wishing Well");
        var bolt = Bury(game, Named("Lightning Bolt"));
        Pay(game, it, "{T}");
        Assert.Equal((1, 20, Zone.Graveyard), (Counters(game, it, "coin"), Life(game, P1), In(game, bolt)));
    }

    [Fact]
    public void The_Darkhold_draws_for_its_sins_and_levels_the_life_totals()
    {
        var game = Start();
        var it = Play(game, "The Darkhold", "{1}{B}{B}");
        Pay(game, it, "{T}", "sin counter");
        Assert.Equal((1, 1, "19:20"), (Counters(game, it, "sin"), Hand(game), Lives(game)));
        game.Untap(it);
        Pay(game, it, "{T}", "sin counter");
        Assert.Equal((2, 3, "16:20"), (Counters(game, it, "sin"), Hand(game), Lives(game)));
        game.Untap(it);
        OnlyAsASorcery(game, it, "{6}{B}{B}", "lowest");
        Pay(game, it, "{6}{B}{B}{T}", "lowest");
        Assert.Equal("16:16", Lives(game));
        Gain(game, 5);
        game.Untap(it);
        Pay(game, it, "{6}{B}{B}{T}", "lowest");
        Assert.Equal("16:16", Lives(game));
    }

    [Theory]
    [InlineData(6, false)]
    [InlineData(7, true)]
    public void Thaumatic_Compass_finds_a_basic_land_and_turns_with_seven(int lands, bool turns)
    {
        var game = Start(new Do("Ice Floe|Forest"));
        var it = Play(game, "Thaumatic Compass // Spires of Orazca", "{2}");
        var deck = Deck(game, Named("Ice Floe"), Named("Forest"));
        var shuffles = Shuffles(game);
        Pay(game, it, "{3}{T}");
        Assert.Equal((Zone.Library, 1, shuffles + 1), (In(game, deck[0]), Hand(game), Shuffles(game)));
        var found = game.P0().Hand[0];
        Assert.Equal(("Forest", true), (game.State.Object(found).Card.Name, Shown(game, found)));
        foreach (var land in Lands(game, "Forest", lands)) Tap(game, land);
        Lands(game, "Plains", 2, P1);
        game.Untap(it);
        Next(game, P1);
        Begin(game, Step.End, P1);
        Assert.Equal("Colorless Artifact", Looks(game, it));
        Next(game, P0);
        Begin(game, Step.End);
        Assert.Equal(turns ? "Colorless Land" : "Colorless Artifact", Looks(game, it));
        if (turns) Assert.Equal("C", TapsFor(game, it));
    }

    [Fact]
    public void Spires_of_Orazca_sends_an_attacker_home()
    {
        var game = Start(new Do("Mine|Foe"));
        var it = Put(game, "Thaumatic Compass // Spires of Orazca");
        Lands(game, "Forest", 7);
        Begin(game, Step.End);
        var (foe, other, mine) = (Foe(game, power: 5), Foe(game, "Other"), Mine(game));
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        Attack(game, mine);
        Assert.False(Offered(game, it, "", "untap"));
        game.Emit(new CombatEnded());
        Next(game, P1);
        ObjectId[] all = [foe, other];
        Combat(game, Step.BeginCombat, all);
        Combat(game, Step.DeclareAttackers, all);
        Pay(game, it, "{T}", "untap");
        Assert.Equal(("-T", false, true), (Turned(game, all), game.State.Object(foe).Attacking, game.State.Object(other).Attacking));
        Combat(game, Step.DeclareBlockers, all);
        Combat(game, Step.CombatDamage, all);
        Assert.Equal(18, Life(game));
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(1, false)]
    public void Arcum_Dagsson_has_the_controller_change_an_artifact_creature(int whose, bool yes)
    {
        var who = new PlayerId(whose);
        var game = Start(new Do("Man|Gear|Golem|Machine"), new Do("Machine|Gear", yes: yes, few: true));
        var it = Play(game, "Arcum Dagsson", "{3}{U}");
        Put(game, Relic("Gear"), P0);
        Foe(game, "Man");
        var golem = Put(game, Body("Golem", also: "Artifact"), who);
        ObjectId[] deck = [Top(game, Relic("Gear"), who), Top(game, Body("Machine", also: "Artifact"), who)];
        var shuffles = Shuffles(game, who);
        Pay(game, it, "{T}");
        Assert.Equal((Zone.Graveyard, 1), (In(game, golem), game.Log.OfType<Sacrificed>().Count()));
        Assert.Equal(yes ? "Battlefield,Library" : "Library,Library", Zones(game, deck));
        if (yes) Assert.Equal((who, shuffles + 1), (Controls(game, deck[0]), Shuffles(game, who)));
    }

    [Fact]
    public void Touchstone_taps_an_artifact_of_another()
    {
        var game = Start(new Do("Mine|Foe|Gear"));
        var it = Play(game, "Touchstone", "{2}");
        var mine = Put(game, Relic("Mine"), P0);
        Assert.False(Offered(game, it));
        var foe = Foe(game);
        var gear = Put(game, Relic("Gear"), P1);
        Pay(game, it, "{T}");
        Assert.Equal("--T", Turned(game, mine, foe, gear));
    }

    [Fact]
    public void Sunstrike_Legionnaire_rises_only_when_another_creature_comes()
    {
        var game = Start(new Do("Big|Foe"));
        var it = Play(game, "Sunstrike Legionnaire", "{1}{W}");
        var mine = Mine(game);
        Settle(game);
        Tap(game, it, mine);
        UntapStep(game, P0);
        Assert.Equal("T-", Turned(game, it, mine));
        Put(game, Relic(), P0);
        Settle(game);
        Assert.True(Tapped(game, it));
        var (foe, big) = (Foe(game, cost: "{2}{G}"), Foe(game, "Big", cost: "{3}{G}"));
        Settle(game);
        Assert.False(Tapped(game, it));
        Pay(game, it, "{T}");
        Assert.Equal("T-", Turned(game, foe, big));
    }

    [Theory]
    [InlineData("Aysen Bureaucrats", 2, 5, 3, 1, false)]
    [InlineData("Aysen Bureaucrats", 2, 5, 3, 1, true)]
    [InlineData("Errant Doomsayers", 5, 2, 1, 3, false)]
    [InlineData("Errant Doomsayers", 5, 2, 1, 3, true)]
    public void Aysen_Bureaucrats_and_Errant_Doomsayers_tap_a_weak_creature(string name, int power, int toughness, int tooPower, int tooToughness, bool grows)
    {
        var game = Start(new Do("Big|Foe"));
        var it = Play(game, name, "{1}{W}");
        var big = Foe(game, "Big", tooPower, tooToughness);
        var foe = Foe(game, "Foe", power, toughness);
        Pay(game, it, "{T}", settle: false);
        if (grows) game.Emit(new CountersChanged(foe, "+1/+1", 1));
        Settle(game);
        Assert.Equal(grows ? "--" : "-T", Turned(game, big, foe));
    }

    [Theory]
    [InlineData(0, "{W}")]
    [InlineData(1, "{2}{W}")]
    [InlineData(2, "{4}{W}")]
    public void Progenitor_Exarch_incubates_three_x_times_and_hatches_what_it_laid(int x, string mana)
    {
        var game = Start(new Do(number: x));
        var it = Spend(game, Hold(game, "Progenitor Exarch"), mana);
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal("1/2", PT(game, it));
        Assert.Equal(x, Tokens(game).Count);
        Assert.All(Tokens(game), t => Assert.Equal(("Colorless Artifact Incubator", 3), (Looks(game, t.Id), Counters(game, t.Id))));
        Assert.Equal(x > 0, Offered(game, it));
        if (x == 0) return;
        Pay(game, it, "{T}");
        Assert.Single(Tokens(game), t => Looks(game, t.Id) == "3/3 Colorless Artifact Creature Phyrexian");
        if (x == 1) return;
        Pay(game, Tokens(game).Single(t => Looks(game, t.Id) == "Colorless Artifact Incubator").Id, "{2}");
        Assert.All(Tokens(game), t => Assert.Equal("3/3", PT(game, t.Id)));
    }

    [Theory]
    [InlineData("{1}", true, Zone.Battlefield)]
    [InlineData("{1}", false, Zone.Graveyard)]
    [InlineData("", true, Zone.Graveyard)]
    public void Disruptive_Pitmage_counters_a_spell_unless_one_is_paid(string mana, bool pays, Zone zone)
    {
        var game = Start(new Do("Spell"), new Do(yes: pays));
        var it = Play(game, "Disruptive Pitmage", "{2}{U}");
        var spell = Cast(game, Body("Spell", keywords: "Flash"), P1, settle: false);
        Pool(game, mana, P1);
        Pay(game, it, "{T}");
        Assert.Equal((zone, zone == Zone.Battlefield || mana == "" ? 0 : 1), (In(game, spell), Left(game, P1)));
    }

    [Fact]
    public void Disruptive_Pitmage_morphs_for_blue()
    {
        var game = Start();
        var it = Hold(game, "Disruptive Pitmage");
        Assert.False(Can(game, it, "{2}", true));
        Spend(game, it, "{3}", true);
        Assert.Equal(("2/2 Colorless Creature", true), (Looks(game, it), game.State.Object(it).FaceDown));
        foreach (var mana in new[] { "{1}", "{U}" })
        {
            Pool(game, mana);
            game.Emit(new PriorityGiven(P0));
            Assert.Equal(mana == "{U}", game.LegalActions(P0).OfType<TurnFaceUp>().Any(x => x.Permanent == it));
        }
        game.Take(game.LegalActions(P0).OfType<TurnFaceUp>().Single(x => x.Permanent == it), P0);
        Assert.Equal(("1/1 Blue Creature Human Wizard", 0), (Looks(game, it), Left(game)));
    }

    // ---- untapping ----

    [Fact]
    public void Argothian_Elder_untaps_two_lands_and_not_one()
    {
        var game = Start(new Do("Mine|Forest|Plains"));
        var it = Play(game, "Argothian Elder", "{3}{G}");
        Mine(game);
        var forest = Put(game, "Forest");
        Assert.False(Offered(game, it));
        ObjectId[] lands = [forest, Put(game, "Plains", P1), Put(game, "Island")];
        Tap(game, lands);
        Pay(game, it, "{T}");
        Assert.Equal("--T", Turned(game, lands));
    }

    [Fact]
    public void Ioreth_untaps_another_permanent_or_two_other_legends()
    {
        var game = Start(new Do("Ioreth of the Healing House|Gear|Mine|Anna|Bert"));
        var it = Play(game, "Ioreth of the Healing House", "{2}{U}");
        Assert.False(Offered(game, it, "", "permanent"));
        ObjectId[] all = [Put(game, Relic("Gear"), P0), Mine(game), Mine(game, "Anna", super: "Legendary")];
        Tap(game, all);
        Assert.False(Offered(game, it, "", "legendary"));
        all = [.. all, Foe(game, "Bert", super: "Legendary")];
        Tap(game, all);
        Pay(game, it, "{T}", "legendary");
        Assert.Equal("TT--T", Turned(game, [.. all, it]));
        game.Untap(it);
        Pay(game, it, "{T}", "another target permanent");
        Assert.Equal("-T--T", Turned(game, [.. all, it]));
    }

    [Fact]
    public void Rime_Tender_untaps_another_snow_permanent()
    {
        var game = Start(new Do("Rime Tender|Forest|Snow-Covered Forest"));
        var it = Play(game, "Rime Tender", "{1}{G}");
        var forest = Put(game, "Forest");
        Assert.False(Offered(game, it));
        var snow = Put(game, "Snow-Covered Forest");
        Tap(game, forest, snow);
        Pay(game, it, "{T}");
        Assert.Equal("TT-", Turned(game, it, forest, snow));
    }

    [Fact]
    public void Second_Wind_taps_and_untaps_the_creature_it_is_on()
    {
        var game = Start(new Do("Foe"));
        var (foe, other) = (Foe(game), Foe(game, "Other"));
        var it = Play(game, "Second Wind", "{2}{U}");
        Assert.Equal(foe, game.State.Object(it).AttachedTo);
        Assert.False(Offered(game, it, by: P1));
        Pay(game, it, "{T}", "{T}: tap");
        Assert.Equal("T-", Turned(game, foe, other));
        game.Untap(it);
        Tap(game, other);
        Pay(game, it, "{T}", "untap");
        Assert.Equal("-T", Turned(game, foe, other));
    }

    [Fact]
    public void Patron_of_the_Orochi_untaps_forests_and_green_creatures_once_a_turn()
    {
        var game = Start();
        var it = Play(game, "Patron of the Orochi", "{6}{G}{G}");
        ObjectId[] all = [Put(game, "Forest"), Put(game, "Bayou", P1), Foe(game), Mine(game, "Both", cost: "{G}{W}"), Put(game, "Plains"), Mine(game, "White", cost: "{W}"), Put(game, Relic(cost: "{G}"), P0)];
        Tap(game, all);
        Pay(game, it, "{T}");
        Assert.Equal("----TTT", Turned(game, all));
        game.Untap(it);
        Assert.False(Offered(game, it));
        Next(game, P1);
        Assert.True(Offered(game, it));
    }

    [Fact]
    public void Patron_of_the_Orochi_is_cast_at_any_time_for_a_snake()
    {
        var game = Start(new Do("Mine|Snake"));
        var it = Hold(game, "Patron of the Orochi");
        Mine(game);
        Foe(game, "Theirs", type: "Snake");
        Next(game, P1);
        Assert.False(Can(game, it, "{6}{G}{G}", true));
        var snake = Mine(game, "Snake", type: "Snake");
        Assert.Equal((false, false, false), (Can(game, it, "{6}{G}{G}"), Can(game, it, "{4}{G}", true), Can(game, it, "{6}", true)));
        Spend(game, it, "{5}{G}", true);
        Assert.Equal("Battlefield,Graveyard", Zones(game, it, snake));
    }

    // ---- "Cast this spell only" ----

    [Fact]
    public void Feast_of_Blood_wants_two_vampires()
    {
        var game = Start(new Do("Foe"));
        var it = Hold(game, "Feast of Blood");
        var foe = Foe(game, type: "Vampire");
        Mine(game, type: "Vampire");
        Assert.False(Can(game, it, "{1}{B}"));
        Mine(game, type: "Vampire");
        Spend(game, it, "{1}{B}");
        Assert.Equal((Zone.Graveyard, 24), (In(game, foe), Life(game)));
    }

    [Theory]
    [InlineData(true, "Hand,Battlefield")]
    [InlineData(false, "Hand,Hand")]
    public void Lure_of_Prey_answers_a_creature_spell_of_the_opponent(bool yes, string zones)
    {
        var game = Start(new Do("Red|Green", yes: yes, few: true));
        ObjectId[] held = [Hold(game, Creature("Red", cost: "{R}")), Hold(game, Creature("Green"))];
        var it = Hold(game, "Lure of Prey");
        Cast(game, Creature("Own"));
        Cast(game, Trick(), P1);
        Foe(game);
        Assert.False(Can(game, it, "{2}{G}{G}"));
        Cast(game, Body("Prey", cost: "{2}", keywords: "Flash"), P1);
        Spend(game, it, "{2}{G}{G}");
        Assert.Equal(zones, Zones(game, held));
        var again = Hold(game, "Lure of Prey");
        Assert.True(Can(game, again, "{2}{G}{G}"));
        Next(game, P1);
        Assert.False(Can(game, again, "{2}{G}{G}"));
    }

    [Fact]
    public void Talaras_Battalion_follows_another_green_spell()
    {
        var game = Start();
        var it = Hold(game, "Talara's Battalion");
        Cast(game, Creature("Red", cost: "{R}"));
        Cast(game, Trick(cost: "{G}"), P1);
        Mine(game);
        Assert.False(Can(game, it, "{1}{G}"));
        Cast(game, Trick(cost: "{G}"));
        Spend(game, it, "{1}{G}");
        Assert.Equal(("4/3", true), (PT(game, it), Has(game, it, "Trample")));
        var second = Hold(game, "Talara's Battalion");
        Round(game);
        Assert.False(Can(game, second, "{1}{G}"));
    }

    [Fact]
    public void Reset_comes_after_the_opponents_upkeep()
    {
        var game = Start();
        var it = Hold(game, "Reset");
        ObjectId[] all = [.. Lands(game, "Island", 2), Put(game, "Plains", P1), Mine(game)];
        Assert.False(Can(game, it, "{U}{U}"));
        Next(game, P1, Step.Upkeep);
        Assert.False(Can(game, it, "{U}{U}"));
        Begin(game, Step.Draw, P1);
        Assert.True(Can(game, it, "{U}{U}"));
        Begin(game, Step.End, P1);
        Tap(game, all);
        Spend(game, it, "{U}{U}");
        Assert.Equal("--TT", Turned(game, all));
    }

    [Theory]
    [InlineData("double strike", true, "T-")]
    [InlineData("untap", false, "--")]
    public void Savage_Beating_does_one_thing_in_its_controllers_combat(string says, bool strikes, string turned)
    {
        var game = Start(new Do(says: says, yes: false));
        var it = Hold(game, "Savage Beating");
        var (mine, other, foe) = (Mine(game), Mine(game, "Other"), Foe(game));
        Assert.False(Can(game, it, "{3}{R}{R}"));
        Combat(game, Step.BeginCombat, [mine]);
        Combat(game, Step.DeclareAttackers, [mine]);
        Spend(game, it, "{3}{R}{R}");
        Assert.Equal((strikes, strikes, false, turned), (Has(game, mine, "DoubleStrike"), Has(game, other, "DoubleStrike"), Has(game, foe, "DoubleStrike"), Turned(game, mine, other)));
        var second = Hold(game, "Savage Beating");
        Assert.True(Can(game, second, "{3}{R}{R}"));
        game.Emit(new CombatEnded());
        Next(game, P1);
        Combat(game, Step.BeginCombat, []);
        Assert.Equal((false, false), (Can(game, second, "{3}{R}{R}"), Has(game, mine, "DoubleStrike")));
    }

    [Theory]
    [InlineData(5, "double strike", 1, 16)]
    [InlineData(5, "untap", 2, 16)]
    [InlineData(7, "untap", 2, 12)]
    public void Savage_Beating_has_them_fight_again(int lands, string says, int combats, int life)
    {
        var game = Start(new Takes((state, x) => x is CastSpell && state.Battlefield.Any(o => o.Attacking), says));
        var it = Hold(game, "Savage Beating");
        Mine(game);
        Lands(game, "Mountain", lands);
        game.PlayTurn(P0);
        Assert.Equal((Zone.Graveyard, combats, life), (In(game, it), game.StepsBegunThisTurn(Step.BeginCombat), Life(game, P1)));
    }

    [Theory]
    [InlineData(0, 20, 0)]
    [InlineData(6, 14, 6)]
    public void Necrologia_trades_life_for_cards_in_its_controllers_end_step(int x, int life, int cards)
    {
        var game = Start(new Do(number: x));
        var it = Hold(game, "Necrologia");
        Assert.False(Can(game, it, "{3}{B}{B}"));
        Next(game, P1);
        Begin(game, Step.End, P1);
        Assert.False(Can(game, it, "{3}{B}{B}"));
        Next(game, P0);
        Begin(game, Step.End);
        Assert.False(Can(game, it, "{4}{B}"));
        Spend(game, it, "{3}{B}{B}", settle: false);
        Assert.Equal((life, 0), (Life(game), Hand(game)));
        Settle(game);
        Assert.Equal((life, cards), (Life(game), Hand(game)));
    }

    // ---- "Activate only if" ----

    [Fact]
    public void Bloodshot_Trainee_needs_four_power_only_to_begin()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Bloodshot Trainee", "{3}{R}");
        var foe = Foe(game, toughness: 9);
        Count(game, it, "+1/+1", 1);
        Assert.False(Offered(game, it));
        Count(game, it, "+1/+1", 1);
        Pay(game, it, "{T}", settle: false);
        game.Emit(new CountersChanged(it, "+1/+1", -2));
        Settle(game);
        Assert.Equal(("2/3", 4), (PT(game, it), Damage(game, foe)));
    }

    [Fact]
    public void Kuldotha_Phoenix_returns_in_its_owners_upkeep_to_three_artifacts()
    {
        var game = Start();
        var it = Play(game, "Kuldotha Phoenix", "{2}{R}{R}{R}");
        Assert.Equal("Flying,Haste", Words(game, it, "Flying", "Haste"));
        Put(game, Relic(), P0);
        Put(game, Relic(), P0);
        Put(game, Relic(), P1);
        Dies(game, it);
        Begin(game, Step.Upkeep);
        Assert.False(Offered(game, it, "{4}"));
        Put(game, Relic(), P0);
        Begin(game, Step.Main1);
        Assert.False(Offered(game, it, "{4}"));
        Next(game, P1, Step.Upkeep);
        Assert.False(Offered(game, it, "{4}"));
        Next(game, P0, Step.Upkeep);
        Pay(game, it, "{4}");
        Assert.Equal(Zone.Battlefield, In(game, it));
        Assert.False(Offered(game, it, "{4}"));
    }

    [Fact]
    public void Heidar_returns_a_permanent_to_its_owner_with_four_snow_permanents()
    {
        var game = Start(new Do("Taken"));
        var it = Play(game, "Heidar, Rimewind Master", "{4}{U}");
        var taken = Foe(game, "Taken");
        game.Emit(new ControlChanged(taken, P0));
        Tap(game, Lands(game, "Snow-Covered Forest", 3));
        Put(game, "Snow-Covered Plains", P1);
        Assert.False(Offered(game, it, "{2}"));
        Mine(game, super: "Snow");
        Pay(game, it, "{2}{T}");
        Assert.Equal((Zone.Hand, "0:1"), (In(game, taken), Hands(game)));
    }

    [Fact]
    public void Security_Detail_sends_one_soldier_a_turn_where_there_is_nobody()
    {
        var game = Start();
        var it = Play(game, "Security Detail", "{3}{W}");
        Foe(game);
        var mine = Mine(game);
        Assert.False(Offered(game, it, "{W}{W}"));
        Dies(game, mine);
        Pay(game, it, "{W}{W}");
        Assert.Equal("1/1 White Creature Soldier", Made(game));
        Dies(game, Tokens(game)[0].Id);
        Assert.False(Offered(game, it, "{W}{W}"));
        Next(game, P1);
        Assert.True(Offered(game, it, "{W}{W}"));
        Mine(game);
        Assert.False(Offered(game, it, "{W}{W}"));
    }

    [Fact]
    public void Kjeldoran_Guard_minds_the_snow_of_the_defending_player()
    {
        var game = Start();
        var it = Play(game, "Kjeldoran Guard", "{1}{W}");
        var snow = Put(game, "Snow-Covered Plains");
        Assert.False(Offered(game, it));
        Combat(game, Step.BeginCombat, []);
        Assert.True(Offered(game, it));
        Put(game, "Snow-Covered Plains", P1);
        Assert.False(Offered(game, it));
        game.Emit(new CombatEnded());
        Next(game, P1);
        Combat(game, Step.BeginCombat, []);
        Assert.False(Offered(game, it));
        Bounce(game, snow);
        Assert.True(Offered(game, it));
    }

    [Theory]
    [InlineData(true, Zone.Graveyard)]
    [InlineData(false, Zone.Battlefield)]
    public void Kjeldoran_Guard_falls_with_the_creature_it_helped_this_turn(bool thisTurn, Zone zone)
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Kjeldoran Guard", "{1}{W}");
        var mine = Mine(game);
        Combat(game, Step.BeginCombat, []);
        Pay(game, it, "{T}");
        Assert.Equal("3/3", PT(game, mine));
        if (!thisTurn) Next(game, P1);
        Assert.Equal(thisTurn ? "3/3" : "2/2", PT(game, mine));
        Bounce(game, mine);
        Assert.Equal(zone, In(game, it));
    }

    [Fact]
    public void Coffin_Puppets_rise_in_the_upkeep_for_two_lands_even_the_last_swamp()
    {
        var game = Start(new Do("Swamp|Forest"));
        var it = Play(game, "Coffin Puppets", "{3}{B}{B}");
        Dies(game, it);
        var forests = Lands(game, "Forest", 2);
        Put(game, "Swamp", P1);
        Begin(game, Step.Upkeep);
        Assert.False(Offered(game, it));
        var swamp = Put(game, "Swamp");
        Assert.True(Offered(game, it));
        Begin(game, Step.Main1);
        Assert.False(Offered(game, it));
        Next(game, P1, Step.Upkeep);
        Assert.False(Offered(game, it));
        Next(game, P0, Step.Upkeep);
        Pay(game, it);
        Assert.Equal("Battlefield,Graveyard,Graveyard,Battlefield", Zones(game, it, swamp, forests[0], forests[1]));
    }

    [Fact]
    public void Coffin_Puppets_cannot_rise_for_a_single_swamp()
    {
        var game = Start();
        var it = Bury(game, Named("Coffin Puppets"));
        Put(game, "Swamp");
        Begin(game, Step.Upkeep);
        Assert.False(Offered(game, it));
    }

    [Fact]
    public void Heron_Blessed_Geist_leaves_two_spirits_beside_an_enchantment()
    {
        var game = Start();
        var it = Play(game, "Heron-Blessed Geist", "{4}{W}");
        Assert.True(Has(game, it, "Flying"));
        Dies(game, it);
        Put(game, Charm(), P1);
        Assert.False(Offered(game, it, "{3}{W}"));
        Put(game, Charm(), P0);
        OnlyAsASorcery(game, it, "{3}{W}");
        Pay(game, it, "{3}{W}");
        Assert.Equal((Zone.Exile, "1/1 White Creature Spirit, 1/1 White Creature Spirit"), (In(game, it), Made(game)));
        Assert.All(Tokens(game), x => Assert.True(Has(game, x.Id, "Flying")));
    }

    [Fact]
    public void Skitterskin_regenerates_beside_another_colorless_creature()
    {
        var game = Start(new Do(), new Do("Skitterskin"));
        var it = Play(game, "Skitterskin", "{3}{B}");
        Assert.Equal("4/3 Colorless Creature Drone Eldrazi", Looks(game, it));
        Mine(game);
        Foe(game, cost: "{2}");
        Put(game, Relic(), P0);
        Assert.False(Offered(game, it, "{1}{B}"));
        var golem = Mine(game, "Golem", cost: "{2}");
        Pay(game, it, "{1}{B}", settle: false);
        game.MoveToZone(golem, Zone.Graveyard);
        Settle(game);
        Cast(game, "Murder", P1);
        Assert.Equal((Zone.Battlefield, true), (In(game, it), Tapped(game, it)));
        Cast(game, "Murder", P1);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Skitterskin_cannot_block()
    {
        var game = Start();
        var it = Put(game, "Skitterskin");
        var foe = Foe(game);
        Next(game, P1);
        Fight(game, [foe], (it, foe));
        Assert.Equal((18, 0), (Life(game), Damage(game, it)));
    }

    [Fact]
    public void Kongmings_Contraptions_shoots_as_its_controller_is_attacked()
    {
        var game = Start(new Do("Idle|Foe"));
        var it = Play(game, "Kongming's Contraptions", "{3}{W}");
        var (idle, foe, mine) = (Foe(game, "Idle", toughness: 9), Foe(game, toughness: 9), Mine(game));
        Combat(game, Step.BeginCombat, [mine]);
        Combat(game, Step.DeclareAttackers, [mine]);
        Assert.False(Offered(game, it));
        game.Emit(new CombatEnded());
        Next(game, P1);
        Combat(game, Step.BeginCombat, [foe]);
        Assert.False(Offered(game, it));
        Combat(game, Step.DeclareAttackers, [foe]);
        Assert.True(Offered(game, it));
        Combat(game, Step.DeclareBlockers, [foe]);
        Assert.False(Offered(game, it));
        game.Emit(new CombatEnded());
        Round(game);
        Next(game, P1);
        game.Untap(foe);
        Combat(game, Step.BeginCombat, [foe]);
        Combat(game, Step.DeclareAttackers, [foe]);
        Pay(game, it, "{T}");
        Assert.Equal((0, 2), (Damage(game, idle), Damage(game, foe)));
    }

    [Theory]
    [InlineData("Kongming's Contraptions", true)]
    [InlineData("Kongming's Contraptions", false)]
    [InlineData("Warrior's Stand", true)]
    [InlineData("Warrior's Stand", false)]
    public void Kongmings_Contraptions_sleeps_while_only_a_planeswalker_is_attacked(string name, bool player)
    {
        var game = Start();
        var it = Put(game, Named(name), P0, name.StartsWith("Kong") ? Zone.Battlefield : Zone.Hand);
        var walker = Put(game, "Xenagos, the Reveler");
        var foe = Foe(game);
        Next(game, P1);
        game.Emit(new StepBegan(Step.DeclareAttackers, P1));
        game.Emit(new Tapped(foe));
        game.Emit(new AttackersDeclared(P1, [foe], System.Collections.Immutable.ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(foe, player ? TargetRef.Of(P0) : TargetRef.Of(walker))));
        Settle(game);
        Assert.Equal(player, name.StartsWith("Kong") ? Offered(game, it) : Can(game, it, "{1}{W}"));
    }

    [Fact]
    public void Arcums_Sleigh_runs_over_the_snow_of_the_defending_player()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Arcum's Sleigh", "{1}");
        var mine = Mine(game);
        Tap(game, Put(game, "Snow-Covered Plains"));
        Combat(game, Step.BeginCombat, [mine]);
        Assert.False(Offered(game, it, "{2}"));
        Put(game, "Snow-Covered Plains", P1);
        Begin(game, Step.Main1);
        Assert.False(Offered(game, it, "{2}"));
        Combat(game, Step.BeginCombat, [mine]);
        Pay(game, it, "{2}{T}");
        Combat(game, Step.DeclareAttackers, [mine]);
        Assert.Equal((true, false), (game.State.Object(mine).Attacking, Tapped(game, mine)));
        game.Emit(new CombatEnded());
        Next(game, P1);
        Assert.False(Has(game, mine, "Vigilance"));
    }

    /// <summary>Names these colors one after the other.</summary>
    sealed class Colored(params string[] colors) : IDecisionMaker
    {
        int _next;

        public DecisionResponse Decide(GameState state, Decision decision) => new Do(says: decision is ChooseOne ? colors[_next++] : null).Decide(state, decision);
    }

    [Fact]
    public void Baxter_Building_makes_mana_of_any_mixture_and_draws_beside_a_tough_creature()
    {
        var game = Start();
        var it = PlayLand(game, "Baxter Building");
        Assert.Equal("C", TapsFor(game, it));
        game.TapsForManaByHand = [P0];
        Pool(game, "{4}");
        game.Emit(new PriorityGiven(P0));
        Answers(game, new Colored("White", "Blue", "Red", "Red"));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Single(x => x.Source == it), P0);
        game.TapsForManaByHand = [];
        Assert.Equal((true, 4, 1, 1, 2, 0), (Tapped(game, it), Left(game), game.P0().Pool.Of(Color.White), game.P0().Pool.Of(Color.Blue), game.P0().Pool.Of(Color.Red), game.State.Stack.Count));
        game.Untap(it);
        Foe(game, toughness: 4);
        Mine(game, toughness: 3);
        Assert.False(Offered(game, it, "{4}", "draw"));
        Mine(game, toughness: 4);
        Pay(game, it, "{4}{T}", "draw");
        Assert.Equal(1, Hand(game));
    }

    [Theory]
    [InlineData("{1}{G}", "{U}")]
    [InlineData("{1}{U}", "{G}")]
    public void Groundling_Pouncer_rises_once_a_turn_against_a_flier(string cost, string mana)
    {
        var game = Start();
        var it = Hold(game, "Groundling Pouncer");
        Assert.False(Can(game, it, "{1}{R}"));
        Spend(game, it, cost);
        Mine(game, keywords: "Flying");
        Foe(game);
        Assert.False(Offered(game, it, mana));
        var flier = Foe(game, "Flier", keywords: "Flying");
        Assert.False(Offered(game, it, "{R}"));
        Pay(game, it, mana, settle: false);
        game.MoveToZone(flier, Zone.Graveyard);
        Settle(game);
        Foe(game, "Flier", keywords: "Flying");
        Assert.Equal(("3/4", true, false), (PT(game, it), Has(game, it, "Flying"), Offered(game, it, mana)));
        Next(game, P1);
        Assert.Equal(("2/1", false, true), (PT(game, it), Has(game, it, "Flying"), Offered(game, it, mana)));
    }

    [Fact]
    public void Celestial_Enforcer_taps_with_a_flier_beside_it()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Celestial Enforcer", "{2}{W}");
        var foe = Foe(game, keywords: "Flying");
        Mine(game);
        Assert.False(Offered(game, it, "{1}{W}"));
        Mine(game, keywords: "Flying");
        Pay(game, it, "{1}{W}{T}");
        Assert.True(Tapped(game, foe));
    }

    [Theory]
    [InlineData(6, false)]
    [InlineData(7, true)]
    public void Uchbenbak_returns_as_one_of_eight_permanent_cards_and_only_once(int others, bool can)
    {
        var game = Start();
        var it = Play(game, "Uchbenbak, the Great Mistake", "{3}{U}{B}");
        Assert.Equal("Vigilance,Menace", Words(game, it, "Vigilance", "Menace"));
        Dies(game, it);
        for (var i = 0; i < others; i++) Bury(game, i % 3 == 0 ? Named("Forest") : i % 3 == 1 ? Relic() : Creature("Man"));
        for (var i = 0; i < 4; i++) Bury(game, i % 2 == 0 ? Rite() : Trick());
        for (var i = 0; i < 8; i++) Bury(game, Relic(), P1);
        Assert.Equal(can, Offered(game, it, "{4}{U}{B}"));
        if (!can) return;
        OnlyAsASorcery(game, it, "{4}{U}{B}");
        Pay(game, it, "{4}{U}{B}");
        Assert.Equal((Zone.Battlefield, 1), (In(game, it), Counters(game, it, "finality")));
        Dies(game, it);
        Assert.Equal(Zone.Exile, In(game, it));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Grizzled_Wolverine_rages_once_when_it_is_blocked(bool blocked)
    {
        var game = Start();
        var it = Play(game, "Grizzled Wolverine", "{1}{R}{R}");
        var (mine, foe, other) = (Mine(game), Foe(game, toughness: 9), Foe(game, toughness: 9));
        ObjectId[] all = [it, mine];
        (ObjectId, ObjectId)[] blocks = blocked ? [(foe, it), (other, it)] : [(foe, mine)];
        Combat(game, Step.BeginCombat, all);
        Combat(game, Step.DeclareAttackers, all);
        Assert.False(Offered(game, it, "{R}"));
        Combat(game, Step.DeclareBlockers, all, blocks);
        Assert.Equal(blocked, Offered(game, it, "{R}"));
        if (!blocked) return;
        Pay(game, it, "{R}");
        Assert.Equal(("4/2", false), (PT(game, it), Offered(game, it, "{R}")));
        Combat(game, Step.CombatDamage, all, blocks);
        Assert.Equal((4, false), (Damage(game, foe) + Damage(game, other), Offered(game, it, "{R}")));
    }

    [Fact]
    public void Grizzled_Wolverine_has_but_its_own_step()
    {
        var game = Start();
        var it = Put(game, "Grizzled Wolverine");
        var foe = Foe(game, power: 0, toughness: 9);
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers, Step.CombatDamage })
        {
            Combat(game, step, [it], (foe, it));
            Assert.Equal(step == Step.DeclareBlockers, Offered(game, it, "{R}"));
        }
    }

    [Fact]
    public void Merfolk_Windrobber_mills_a_card_and_goes_for_one_at_eight()
    {
        var game = Start();
        var it = Play(game, "Merfolk Windrobber", "{U}");
        Assert.True(Has(game, it, "Flying"));
        for (var i = 0; i < 7; i++) Bury(game, Rite(), P1);
        for (var i = 0; i < 9; i++) Bury(game, Rite());
        Hit(game, it, P1, 1, combat: false);
        Assert.False(Offered(game, it));
        Fight(game, [it]);
        Assert.Equal((18, 39, 40, 8), (Life(game, P1), Library(game, P1), Library(game), game.P1().Graveyard.Count));
        Pay(game, it);
        Assert.Equal((Zone.Graveyard, 1), (In(game, it), Hand(game)));
    }

    [Fact]
    public void Resonating_Lute_doubles_lands_for_instants_and_sorceries()
    {
        var game = Start();
        var it = Play(game, "Resonating Lute", "{2}{U}{R}");
        Put(game, "Forest", P1);
        Assert.False(Affords(game, Rite(cost: "{U}")));
        Put(game, "Forest");
        Assert.Equal((true, true, false, false), (Affords(game, Rite(cost: "{U}{U}")), Affords(game, Trick(cost: "{W}{W}")), Affords(game, Rite(cost: "{U}{R}")), Affords(game, Rite(cost: "{U}{U}{U}"))));
        Assert.Equal((false, false, true), (Affords(game, Relic(cost: "{U}")), Affords(game, Creature("Man", cost: "{G}{G}")), Affords(game, Creature("Man", cost: "{G}"))));
        game.Draw(P0, 6);
        Assert.False(Offered(game, it));
        game.Draw(P0, 1);
        Pay(game, it, "{T}");
        Assert.Equal(8, Hand(game));
    }

    [Fact]
    public void Kitsune_Bonesetter_prevents_three_with_the_fuller_hand()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Kitsune Bonesetter", "{2}{W}");
        var (mine, foe) = (Mine(game, toughness: 9), Foe(game));
        game.Draw(P0, 1);
        game.Draw(P1, 1);
        Assert.False(Offered(game, it));
        game.Draw(P0, 1);
        Pay(game, it, "{T}");
        Hit(game, foe, mine, 2);
        Hit(game, foe, mine, 3);
        Assert.Equal(2, Damage(game, mine));
        game.Untap(it);
        Pay(game, it, "{T}");
        Next(game, P1);
        Hit(game, foe, mine, 1);
        Assert.Equal(1, Damage(game, mine));
    }

    [Fact]
    public void Library_of_Alexandria_draws_from_just_seven()
    {
        var game = Start();
        var it = PlayLand(game, "Library of Alexandria");
        Assert.Equal("C", TapsFor(game, it));
        game.Draw(P0, 6);
        game.Draw(P1, 7);
        Assert.False(Offered(game, it, "", "draw"));
        game.Draw(P0, 1);
        Pay(game, it, "{T}", "draw");
        game.Untap(it);
        Assert.Equal((8, false), (Hand(game), Offered(game, it, "", "draw")));
    }

    [Fact]
    public void Dread_Wanderer_comes_back_to_an_all_but_empty_hand()
    {
        var game = Start();
        var it = Play(game, "Dread Wanderer", "{B}");
        Assert.True(Tapped(game, it));
        Dies(game, it);
        game.Draw(P0, 2);
        Assert.False(Offered(game, it, "{2}{B}"));
        Bounce(game, game.P0().Hand[0]);
        game.MoveToZone(game.P0().Hand[0], Zone.Library);
        OnlyAsASorcery(game, it, "{2}{B}");
        Pay(game, it, "{2}{B}");
        Assert.Equal((Zone.Battlefield, true, 1), (In(game, it), Tapped(game, it), Hand(game)));
    }

    [Fact]
    public void Gutterbones_comes_to_hand_when_an_opponent_lost_life()
    {
        var game = Start();
        var it = Play(game, "Gutterbones", "{B}");
        Assert.True(Tapped(game, it));
        Dies(game, it);
        Gain(game, -1);
        Gain(game, 1, P1);
        Assert.False(Offered(game, it, "{1}{B}"));
        Gain(game, -1, P1);
        Assert.True(Offered(game, it, "{1}{B}"));
        Next(game, P1);
        Gain(game, -1, P1);
        Assert.False(Offered(game, it, "{1}{B}"));
        Next(game, P0, Step.Upkeep);
        Assert.False(Offered(game, it, "{1}{B}"));
        Gain(game, -1, P1);
        Pay(game, it, "{1}{B}");
        Assert.Equal(Zone.Hand, In(game, it));
    }

    [Fact]
    public void Brackish_Trudge_comes_to_hand_when_its_owner_gained_life()
    {
        var game = Start();
        var it = Play(game, "Brackish Trudge", "{2}{B}");
        Assert.True(Tapped(game, it));
        Dies(game, it);
        Gain(game, 1, P1);
        Gain(game, -1);
        Assert.False(Offered(game, it, "{1}{B}"));
        Gain(game, 1);
        Next(game, P1);
        Assert.False(Offered(game, it, "{1}{B}"));
        Gain(game, 1);
        Pay(game, it, "{1}{B}");
        Assert.Equal(Zone.Hand, In(game, it));
    }

    [Theory]
    [InlineData(0, "Bear", false, true)]
    [InlineData(0, "Bear", true, true)]
    [InlineData(0, "Skeleton", false, false)]
    [InlineData(1, "Bear", false, false)]
    public void Cult_Conscript_follows_one_who_was_no_skeleton(int whose, string type, bool token, bool can)
    {
        var game = Start();
        var it = Play(game, "Cult Conscript", "{B}");
        Assert.True(Tapped(game, it));
        Dies(game, it);
        Assert.False(Offered(game, it, "{1}{B}"));
        if (token) Cast(game, "Raise the Alarm");
        Dies(game, token ? Tokens(game)[0].Id : Put(game, Body("Dead", type: type), new PlayerId(whose)));
        Assert.Equal(can, Offered(game, it, "{1}{B}"));
        if (!can) return;
        Next(game, P1);
        Assert.False(Offered(game, it, "{1}{B}"));
        Dies(game, Mine(game));
        Pay(game, it, "{1}{B}");
        Assert.Equal((Zone.Battlefield, true), (In(game, it), Tapped(game, it)));
    }

    [Fact]
    public void Diamond_City_gives_its_shield_away_when_two_creatures_came()
    {
        var game = Start(new Do("Mine"), new Do("Mine"));
        Mine(game, "Old");
        Round(game);
        var it = PlayLand(game, "Diamond City");
        Assert.Equal(("C", 1), (TapsFor(game, it), Counters(game, it, "shield")));
        var mine = Mine(game);
        Foe(game);
        Assert.False(Offered(game, it, "", "move"));
        Mine(game, "New");
        Pay(game, it, "{T}", "move");
        Assert.Equal((0, 1), (Counters(game, it, "shield"), Counters(game, mine, "shield")));
        game.Untap(it);
        Pay(game, it, "{T}", "move");
        Assert.Equal((0, 1), (Counters(game, it, "shield"), Counters(game, mine, "shield")));
        Cast(game, "Murder", P1);
        Assert.Equal((Zone.Battlefield, 0), (In(game, mine), Counters(game, mine, "shield")));
        game.Untap(it);
        Next(game, P1);
        Assert.False(Offered(game, it, "", "move"));
    }

    [Fact]
    public void Diamond_City_is_shielded_itself()
    {
        var game = Start(new Do(), new Do("Diamond City"));
        var it = PlayLand(game, "Diamond City");
        Next(game, P1);
        Cast(game, "Stone Rain", P1);
        Assert.Equal((Zone.Battlefield, 0), (In(game, it), Counters(game, it, "shield")));
        Cast(game, "Stone Rain", P1);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    public void Minas_Tirith_is_ready_for_a_legendary_creature_and_draws_after_two_attacked(int whose, bool tapped)
    {
        var game = Start();
        var lord = Put(game, Body("Lord", super: "Legendary"), new PlayerId(whose));
        Put(game, Relic() with { Supertypes = ["Legendary"] }, P0);
        var it = PlayLand(game, "Minas Tirith");
        Assert.Equal((tapped, "W"), (Tapped(game, it), TapsFor(game, it)));
        var (one, two) = (Mine(game), Mine(game));
        Fight(game, [one]);
        Assert.False(Offered(game, it, "{1}{W}", "draw"));
        Next(game, P1);
        Fight(game, [Foe(game), Foe(game)]);
        Assert.False(Offered(game, it, "{1}{W}", "draw"));
        Next(game, P0);
        game.Untap(one);
        Fight(game, [one, two]);
        Dies(game, one);
        Combat(game, Step.Main2, []);
        Pay(game, it, "{1}{W}{T}", "draw");
        Assert.Equal(1, Hand(game));
        game.Untap(it);
        Next(game, P1);
        Assert.False(Offered(game, it, "{1}{W}", "draw"));
    }

    [Fact]
    public void Essence_Anchor_surveils_and_gives_a_body_when_a_card_left_the_graveyard()
    {
        var game = Start(new Do("Sunk"));
        var it = Play(game, "Essence Anchor", "{2}{U}");
        var top = Top(game, Relic("Sunk"));
        Next(game, P1, Step.Upkeep);
        Assert.Equal(Zone.Library, In(game, top));
        Next(game, P0, Step.Upkeep);
        Assert.Equal(Zone.Graveyard, In(game, top));
        game.MoveToZone(Bury(game, Rite(), P1), Zone.Exile);
        Assert.False(Offered(game, it));
        game.MoveToZone(top, Zone.Exile);
        Pay(game, it, "{T}");
        Assert.Equal("2/2 Black Creature Druid Zombie", Made(game));
        game.Untap(it);
        Next(game, P1);
        game.MoveToZone(Bury(game, Rite()), Zone.Exile);
        Assert.False(Offered(game, it));
    }

    [Fact]
    public void Seeker_of_Insight_loots_after_a_noncreature_spell()
    {
        var game = Start(new Do("Junk"));
        var it = Play(game, "Seeker of Insight", "{1}{U}");
        Cast(game, Trick(), P1);
        Cast(game, Creature("Man"));
        Assert.False(Offered(game, it));
        var junk = Hold(game, Relic("Junk"));
        Cast(game, Relic(), settle: false);
        Pay(game, it, "{T}");
        Assert.Equal((Zone.Graveyard, 1, 39), (In(game, junk), Hand(game), Library(game)));
        game.Untap(it);
        Next(game, P1);
        Assert.False(Offered(game, it));
    }

    [Fact]
    public void Hall_of_Oracles_makes_any_color_and_grows_a_creature_after_an_instant_or_sorcery()
    {
        var game = Start(new Do("Mine"));
        var it = PlayLand(game, "Hall of Oracles");
        Assert.Equal(("C", false), (TapsFor(game, it), Affords(game, Relic(cost: "{U}"))));
        game.Untap(it);
        var forest = Put(game, "Forest");
        Assert.Equal((true, false), (Affords(game, Relic(cost: "{U}")), Affords(game, Relic(cost: "{U}{G}"))));
        Tap(game, forest);
        var mine = Mine(game);
        Cast(game, Relic());
        Cast(game, Trick(), P1);
        Assert.False(Offered(game, it, "", "counter"));
        Cast(game, Rite());
        OnlyAsASorcery(game, it, "", "counter");
        Pay(game, it, "{T}", "counter");
        Assert.Equal(1, Counters(game, mine));
        game.Untap(it);
        Round(game);
        Assert.False(Offered(game, it, "", "counter"));
    }

    [Fact]
    public void Detectives_Satchel_brings_two_clues_and_a_thopter_for_one_used()
    {
        var game = Start();
        var it = Play(game, "Detective's Satchel", "{2}{U}{R}");
        Assert.Equal("Colorless Artifact Clue, Colorless Artifact Clue", Made(game));
        Enter(game, "Detective's Satchel", P1);
        Pay(game, Tokens(game, P1)[0].Id, "{2}", by: P1);
        Assert.Equal((false, "0:1"), (Offered(game, it), Hands(game)));
        var clues = Tokens(game).Select(x => x.Id).ToArray();
        Pay(game, clues[0], "{2}");
        Assert.Equal("1:1", Hands(game));
        Pay(game, it, "{T}");
        var thopter = Tokens(game).Single(x => x.Id != clues[1]).Id;
        Assert.Equal(("1/1 Colorless Artifact Creature Thopter", true), (Looks(game, thopter), Has(game, thopter, "Flying")));
        game.Untap(it);
        Next(game, P1);
        Assert.False(Offered(game, it));
    }

    [Theory]
    [InlineData(true, "6/6")]
    [InlineData(false, "3/3")]
    public void Skarrgan_Firebird_thirsts_and_returns_when_an_opponent_was_dealt_damage(bool hurt, string looks)
    {
        var game = Start();
        var foe = Foe(game);
        Gain(game, -2, P1);
        Hit(game, foe, P0, 1);
        if (hurt) Hit(game, foe, P1, 1);
        var it = Play(game, "Skarrgan Firebird", "{4}{R}{R}");
        Assert.Equal((looks, true), (PT(game, it), Has(game, it, "Flying")));
        Dies(game, it);
        Assert.Equal(hurt, Offered(game, it, "{R}{R}{R}"));
        Next(game, P1);
        Assert.False(Offered(game, it, "{R}{R}{R}"));
        Hit(game, foe, P1, 1, combat: false);
        Pay(game, it, "{R}{R}{R}");
        Assert.Equal(Zone.Hand, In(game, it));
    }

    [Fact]
    public void Tablet_of_Compleation_gathers_oil_for_mana_and_cards()
    {
        var game = Start();
        var it = Play(game, "Tablet of Compleation", "{2}");
        for (var i = 0; i < 5; i++)
        {
            Assert.Equal((i, i < 2 ? "" : "C", false), (Counters(game, it, "oil"), TapsFor(game, it), Offered(game, it, "{1}", "draw")));
            Pay(game, it, "{T}", "oil counter on");
            game.Untap(it);
        }
        Pay(game, it, "{1}{T}", "draw");
        Assert.Equal((5, 1), (Counters(game, it, "oil"), Hand(game)));
    }

    [Fact]
    public void Ghost_Town_returns_to_its_owner_in_another_turn()
    {
        var game = Start();
        var it = PlayLand(game, "Ghost Town");
        Assert.Equal(("C", false), (TapsFor(game, it), Offered(game, it, "", "return")));
        Next(game, P1);
        Pay(game, it, "", "return");
        Assert.Equal((Zone.Hand, "1:0"), (In(game, it), Hands(game)));
    }

    [Theory]
    [InlineData(0, Zone.Battlefield, true)]
    [InlineData(0, Zone.Graveyard, true)]
    [InlineData(1, Zone.Battlefield, false)]
    [InlineData(1, Zone.Graveyard, false)]
    public void Wall_of_Forgotten_Pharaohs_burns_a_player_from_the_desert(int whose, Zone zone, bool can)
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Wall of Forgotten Pharaohs", "{2}");
        Assert.Equal((true, false), (Has(game, it, "Defender"), Offered(game, it)));
        Put(game, Thing("Dunes", "", "Land") with { Subtypes = ["Desert"] }, new PlayerId(whose), zone);
        Assert.Equal(can, Offered(game, it));
        if (!can) return;
        Pay(game, it, "{T}");
        Assert.Equal("20:19", Lives(game));
    }

    [Fact]
    public void Dreadlight_Monstrosity_slips_past_when_its_controller_has_a_card_in_exile()
    {
        var game = Start();
        var it = Play(game, "Dreadlight Monstrosity", "{4}{U}{U}");
        var foe = Foe(game, toughness: 9);
        Put(game, Relic(), P1, Zone.Exile);
        Assert.False(Offered(game, it, "{3}{U}{U}"));
        Put(game, Relic(), P0, Zone.Exile);
        Fight(game, [it], (foe, it));
        Assert.Equal((20, 5), (Life(game, P1), Damage(game, foe)));
        game.Untap(it);
        Pay(game, it, "{3}{U}{U}");
        Fight(game, [it], (foe, it));
        Assert.Equal((15, 5), (Life(game, P1), Damage(game, foe)));
        Round(game);
        Fight(game, [it], (foe, it));
        Assert.Equal(15, Life(game, P1));
    }

    [Theory]
    [InlineData("{1}", Zone.Battlefield)]
    [InlineData("{2}", Zone.Graveyard)]
    public void Dreadlight_Monstrosity_is_warded_by_two(string mana, Zone zone)
    {
        var game = Start(new Do(), new Do("Dreadlight Monstrosity"));
        var it = Put(game, "Dreadlight Monstrosity");
        Cast(game, "Murder", P1, settle: false);
        Pool(game, mana, P1);
        Settle(game);
        Assert.Equal(zone, In(game, it));
    }

    [Theory]
    [InlineData(Zone.Battlefield, 0, "{1}{G}")]
    [InlineData(Zone.Hand, 0, "{1}{G}")]
    [InlineData(Zone.Battlefield, 1, "{3}{G}")]
    [InlineData(Zone.Graveyard, 0, "{3}{G}")]
    public void Lys_Alana_Dignitary_beholds_an_elf_or_costs_more(Zone zone, int whose, string mana)
    {
        var game = Start(new Do("Elf"));
        Put(game, Body("Elf", type: "Elf"), new PlayerId(whose), zone);
        Hold(game, Creature("Man"));
        var it = Hold(game, "Lys Alana Dignitary");
        Assert.Equal(mana == "{1}{G}", Can(game, it, "{2}{G}"));
        Spend(game, it, mana);
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal((Zone.Battlefield, zone == Zone.Graveyard, false), (In(game, it), Affords(game, Relic(cost: "{G}{G}")), Affords(game, Relic(cost: "{G}{G}{G}"))));
        Assert.Equal(zone == Zone.Graveyard ? "G" : "", TapsFor(game, it));
    }

    [Fact]
    public void Well_of_Knowledge_serves_each_player_in_their_own_draw_step()
    {
        var game = Start();
        var it = Play(game, "Well of Knowledge", "{3}");
        Assert.False(Offered(game, it, "{2}"));
        Begin(game, Step.Draw);
        Pay(game, it, "{2}");
        Pay(game, it, "{2}");
        Assert.Equal(("2:0", false), (Hands(game), Offered(game, it, "{2}", by: P1)));
        Next(game, P1, Step.Upkeep);
        Assert.False(Offered(game, it, "{2}", by: P1));
        Begin(game, Step.Draw, P1);
        Pay(game, it, "{2}", by: P1);
        Assert.Equal(("2:1", false), (Hands(game), Offered(game, it, "{2}")));
    }

    // ---- additional costs ----

    [Theory]
    [InlineData(3, 3, 2, 1)]
    [InlineData(3, 2, 1, 1)]
    [InlineData(0, 0, 0, 0)]
    public void Infernal_Harvest_shares_out_as_much_as_swamps_return(int swamps, int x, int one, int two)
    {
        var game = Start(new Picks("Swamp|One|Two", x, null, one, two));
        var it = Hold(game, "Infernal Harvest");
        Lands(game, "Swamp", swamps);
        Put(game, "Swamp", P1);
        Put(game, "Forest");
        ObjectId[] foes = [Foe(game, "One", toughness: 9), Foe(game, "Two", toughness: 9), Foe(game, "Three", toughness: 9)];
        foreach (var id in game.State.Battlefield) Tap(game, id.Id);
        Spend(game, it, "{1}{B}", settle: false);
        Assert.Equal((x, swamps - x, 1), (Hand(game), On(game, "Swamp"), On(game, "Swamp", P1)));
        Settle(game);
        Assert.Equal($"{one} {two} 0", string.Join(" ", foes.Select(f => Damage(game, f))));
    }

    [Fact]
    public void Processor_Assault_puts_a_card_back_from_the_opponents_exile()
    {
        var game = Start(new Do("Mine|Theirs|Foe"));
        var it = Hold(game, "Processor Assault");
        Assert.Empty(Now(game, it).Colors);
        var foe = Foe(game, toughness: 9);
        Put(game, Relic("Mine"), P0, Zone.Exile);
        Assert.False(Can(game, it, "{1}{R}"));
        var theirs = Put(game, Relic("Theirs"), P1, Zone.Exile);
        Spend(game, it, "{1}{R}", settle: false);
        Assert.Equal((Zone.Graveyard, 1), (In(game, theirs), game.P1().Graveyard.Count));
        Settle(game);
        Assert.Equal(5, Damage(game, foe));
    }

    [Theory]
    [InlineData("sacrifice", Zone.Graveyard, Zone.Hand)]
    [InlineData("discard", Zone.Battlefield, Zone.Graveyard)]
    public void Minion_Missile_costs_a_creature_or_a_card(string says, Zone creature, Zone card)
    {
        var game = Start(new Do("Foe", says: says));
        var it = Hold(game, "Minion Missile");
        var foe = Foe(game);
        Assert.False(Can(game, it, "{1}{B}"));
        var mine = Mine(game);
        Assert.True(Can(game, it, "{1}{B}"));
        var held = Hold(game, Relic());
        Answers(game, new InTurn(says, "Foe", "Mine|Relic"));
        Spend(game, it, "{1}{B}", settle: false);
        Assert.Equal((creature, card, Zone.Battlefield), (In(game, mine), In(game, held), In(game, foe)));
        Settle(game);
        Assert.Equal((Zone.Graveyard, "20:18"), (In(game, foe), Lives(game)));
    }

    /// <summary>Picks the named targets one choice after the other, the last from then on.</summary>
    sealed class InTurn(string says, params string[] names) : IDecisionMaker
    {
        int _next;

        public DecisionResponse Decide(GameState state, Decision decision) =>
            new Do(decision is ChooseTargets ? names[Math.Min(_next++, names.Length - 1)] : names[^1], says: says).Decide(state, decision);
    }

    [Fact]
    public void Acceptable_Losses_costs_a_card_at_random()
    {
        var discarded = new HashSet<string>();
        for (var i = 0; i < 12; i++)
        {
            var game = Start(new Do("Foe|A"));
            var it = Hold(game, "Acceptable Losses");
            var foe = Foe(game, toughness: 9);
            Assert.False(Can(game, it, "{3}{R}"));
            foreach (var name in new[] { "A", "B", "C" }) Hold(game, Relic(name));
            for (var skip = i; skip > 0; skip--) game.Rng.Next();
            Spend(game, it, "{3}{R}", settle: false);
            Assert.Equal(2, Hand(game));
            discarded.Add(game.State.Object(Assert.Single(game.P0().Graveyard)).Card.Name);
            Settle(game);
            Assert.Equal(5, Damage(game, foe));
        }
        Assert.True(discarded.Count > 1);
    }

    [Fact]
    public void Magmatic_Insight_costs_a_land_card()
    {
        var game = Start(new Do("Relic|Plains"));
        var it = Hold(game, "Magmatic Insight");
        Hold(game, Relic());
        Assert.False(Can(game, it, "{R}"));
        var land = Hold(game, "Plains");
        Spend(game, it, "{R}", settle: false);
        Assert.Equal((Zone.Graveyard, 1), (In(game, land), Hand(game)));
        Settle(game);
        Assert.Equal(3, Hand(game));
    }

    [Fact]
    public void Skaab_Goliath_is_sewn_from_two_creature_cards()
    {
        var game = Start(new Do("One|Two"));
        var it = Hold(game, "Skaab Goliath");
        ObjectId[] dead = [Bury(game, Creature("One")), Bury(game, Rite()), Bury(game, Creature("Theirs"), P1)];
        Assert.False(Can(game, it, "{5}{U}"));
        dead = [.. dead, Bury(game, Creature("Two")), Bury(game, Creature("Three"))];
        Spend(game, it, "{5}{U}");
        Assert.Equal("Exile,Graveyard,Graveyard,Exile,Graveyard", Zones(game, dead));
        Assert.Equal(("6/9", true), (PT(game, it), Has(game, it, "Trample")));
    }

    [Theory]
    [InlineData(2, "3/3")]
    [InlineData(0, "5/5")]
    [InlineData(5, null)]
    public void Chill_Haunting_weakens_by_the_creature_cards_exiled(int x, string looks)
    {
        var game = Start(new Do("Foe|Dead", number: x));
        var it = Hold(game, "Chill Haunting");
        var foe = Foe(game, power: 5, toughness: 5);
        for (var i = 0; i < 5; i++) Bury(game, Creature("Dead"));
        Bury(game, Rite());
        Spend(game, it, "{1}{B}", settle: false);
        Assert.Equal(x, game.State.InZone(Zone.Exile, P0).Count());
        Settle(game);
        if (looks is null)
        {
            Assert.Equal(Zone.Graveyard, In(game, foe));
            return;
        }
        Assert.Equal(looks, PT(game, foe));
        Next(game, P1);
        Assert.Equal("5/5", PT(game, foe));
    }

    [Theory]
    [InlineData(true, 3, 17, "Graveyard,Graveyard")]
    [InlineData(false, 1, 19, "Battlefield,Battlefield")]
    public void Plumb_the_Forbidden_is_copied_for_each_creature_sacrificed(bool gives, int cards, int life, string zones)
    {
        var game = Start(new Do(gives ? "One|Two" : "", yes: gives, few: true, number: gives ? null : 0));
        ObjectId[] mine = [Mine(game, "One"), Mine(game, "Two")];
        var it = Hold(game, "Plumb the Forbidden");
        Spend(game, it, "{1}{B}", settle: false);
        Assert.Equal((zones, 0), (Zones(game, mine), Hand(game)));
        Settle(game);
        Assert.Equal((cards, life, 20), (Hand(game), Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData(0, "{8}{R}{R}", "{7}{R}{R}")]
    [InlineData(3, "{5}{R}{R}", "{4}{R}{R}")]
    [InlineData(9, "{R}{R}", "{1}{R}")]
    public void Explosive_Singularity_is_cheaper_for_each_creature_tapped(int creatures, string mana, string less)
    {
        var game = Start(new Do("P1|Mine"));
        var it = Hold(game, "Explosive Singularity");
        ObjectId[] mine = [.. Enumerable.Range(0, creatures).Select(_ => Mine(game))];
        Tap(game, Mine(game, "Tired"));
        Foe(game);
        Assert.False(Can(game, it, less));
        Spend(game, it, mana);
        Assert.Equal("20:10", Lives(game));
        Assert.Equal(creatures, mine.Count(x => Tapped(game, x)));
    }

    [Theory]
    [InlineData(3, true)]
    [InlineData(2, false)]
    public void Fumarole_costs_three_life_for_a_creature_and_a_land(int life, bool can)
    {
        var game = Start(new Do("Foe|Plains"));
        var it = Hold(game, "Fumarole");
        var (foe, land) = (Foe(game), Put(game, "Plains", P1));
        Gain(game, life - 20);
        Assert.Equal(can, Can(game, it, "{3}{B}{R}"));
        if (!can) return;
        Gain(game, 5);
        Spend(game, it, "{3}{B}{R}", settle: false);
        Assert.Equal((5, "Battlefield,Battlefield"), (Life(game), Zones(game, foe, land)));
        Settle(game);
        Assert.Equal("Graveyard,Graveyard", Zones(game, foe, land));
    }

    [Fact]
    public void Fumarole_needs_both_targets()
    {
        var game = Start();
        var it = Hold(game, "Fumarole");
        Foe(game);
        Assert.False(Can(game, it, "{3}{B}{R}"));
        Put(game, "Plains", P1);
        Assert.True(Can(game, it, "{3}{B}{R}"));
    }

    [Fact]
    public void Lethal_Sting_hurts_a_creature_of_its_caster()
    {
        var game = Start(new Do("Foe|Mine"));
        var it = Hold(game, "Lethal Sting");
        var foe = Foe(game, toughness: 9);
        Assert.False(Can(game, it, "{2}{B}"));
        var mine = Mine(game);
        Spend(game, it, "{2}{B}", settle: false);
        Assert.Equal((1, "1/1", Zone.Battlefield), (Counters(game, mine, "-1/-1"), PT(game, mine), In(game, foe)));
        Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, foe));
    }

    [Theory]
    [InlineData(5, 3)]
    [InlineData(2, 1)]
    [InlineData(0, 0)]
    public void Tectonic_Split_breaks_half_the_lands_and_triples_the_others(int lands, int gone)
    {
        var game = Start(new Do("Forest"));
        var it = Hold(game, "Tectonic Split");
        var all = Lands(game, "Forest", lands);
        Tap(game, all);
        var theirs = Lands(game, "Plains", 2, P1);
        Spend(game, it, "{4}{G}{G}");
        Assert.Equal((gone, 2, true), (all.Count(x => In(game, x) == Zone.Graveyard), On(game, "Plains", P1), Has(game, it, "Hexproof")));
        if (lands == 0) return;
        game.Untap(all.First(x => In(game, x) == Zone.Battlefield));
        Assert.Equal((true, false, false), (Affords(game, Relic(cost: "{U}{U}{U}")), Affords(game, Relic(cost: "{U}{U}{R}")), Affords(game, Relic(cost: "{U}{U}{U}{U}"))));
        Assert.Equal("W", TapsFor(game, theirs[0]));
    }

    [Fact]
    public void Soulblast_deals_the_power_of_all_its_caster_gives_up()
    {
        var game = Start(new Do("P1"));
        var it = Hold(game, "Soulblast");
        ObjectId[] mine = [Mine(game, power: 3), Mine(game)];
        Count(game, mine[1], "+1/+1", 1);
        var foe = Foe(game, power: 7);
        Spend(game, it, "{3}{R}{R}{R}", settle: false);
        Assert.Equal(("Graveyard,Graveyard", Zone.Battlefield, 20), (Zones(game, mine), In(game, foe), Life(game, P1)));
        Settle(game);
        Assert.Equal("20:14", Lives(game));
        Spend(game, Hold(game, "Soulblast"), "{3}{R}{R}{R}");
        Assert.Equal("20:14", Lives(game));
    }

    [Theory]
    [InlineData(2, "Graveyard,Graveyard,Battlefield")]
    [InlineData(0, "Battlefield,Battlefield,Battlefield")]
    public void Immoral_Bargain_destroys_as_many_as_were_sacrificed(int x, string zones)
    {
        var game = Start(new InTurnX(x, "Plains|Gear|Foe", "Mine"));
        var it = Hold(game, "Immoral Bargain");
        ObjectId[] mine = [Mine(game), Mine(game), Mine(game)];
        Put(game, "Plains", P1);
        ObjectId[] theirs = [Put(game, Relic("Gear"), P1), Foe(game), Foe(game, "Other")];
        Spend(game, it, "{1}{B}{G}", settle: false);
        Assert.Equal(x, mine.Count(m => In(game, m) == Zone.Graveyard));
        Settle(game);
        Assert.Equal((zones, 1), (Zones(game, theirs), On(game, "Plains", P1)));
    }

    /// <summary>A number X, and the names of what is targeted or paid: each choice takes those of the first list that has any on offer.</summary>
    sealed class InTurnX(int x, params string[] lists) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseTargets { Candidates: var offered })
                foreach (var list in lists)
                    if (offered.Any(o => o.IsObject && list.Split('|').Contains(state.Object(o.Object.Value).Card.Name)))
                        return new Do(list, number: x).Decide(state, decision);
            return new Do(number: x).Decide(state, decision);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Nahiris_Sacrifice_shares_out_the_mana_value_of_what_it_cost(bool artifact)
    {
        var game = Start(new Picks("One|Two;Charm|Gift", 4, null, 3, 1));
        var it = Hold(game, "Nahiri's Sacrifice");
        Put(game, Charm(cost: "{4}"), P0);
        var small = Mine(game, "Small");
        var gift = Put(game, artifact ? Relic("Gift", "{4}") : Creature("Gift", cost: "{3}{G}"), P0);
        ObjectId[] foes = [Foe(game, "One", toughness: 9), Foe(game, "Two", toughness: 9), Foe(game, "Three", toughness: 9)];
        Spend(game, it, "{1}{R}", settle: false);
        Assert.Equal((Zone.Graveyard, Zone.Battlefield, 1), (In(game, gift), In(game, small), On(game, "Charm")));
        Settle(game);
        Assert.Equal("3 1 0", string.Join(" ", foes.Select(f => Damage(game, f))));
    }

    [Theory]
    [InlineData(3, 2)]
    [InlineData(1, 2)]
    [InlineData(9, 5)]
    public void Nahiris_Sacrifice_has_an_x_there_is_something_for(int wanted, int x)
    {
        var game = Start(new Do("Foe", number: wanted, few: true));
        var it = Hold(game, "Nahiri's Sacrifice");
        var foe = Foe(game, toughness: 9);
        Put(game, Charm(cost: "{3}"), P0);
        Assert.False(Can(game, it, "{1}{R}"));
        Put(game, Relic("Two", "{2}"), P0);
        Put(game, Relic("Five", "{5}"), P0);
        Spend(game, it, "{1}{R}");
        Assert.Equal((x, x == 2 ? 0 : 1), (Damage(game, foe), On(game, "Two")));
    }

    [Fact]
    public void Savage_Order_trades_a_strong_creature_for_a_dinosaur()
    {
        var game = Start(new Do("Weak|Strong|Man|Rex"));
        var it = Hold(game, "Savage Order");
        Foe(game, power: 9);
        var weak = Mine(game, "Weak", 3);
        Assert.False(Can(game, it, "{2}{G}{G}"));
        var strong = Mine(game, "Strong", 4);
        var deck = Deck(game, Creature("Man"), Creature("Rex", 6, 6, "Dinosaur"));
        var shuffles = Shuffles(game);
        Spend(game, it, "{2}{G}{G}", settle: false);
        Assert.Equal("Battlefield,Graveyard", Zones(game, weak, strong));
        Settle(game);
        Assert.Equal(("Library,Battlefield", true, shuffles + 1), (Zones(game, deck), Has(game, deck[1], "Indestructible"), Shuffles(game)));
        Next(game, P1);
        Assert.True(Has(game, deck[1], "Indestructible"));
        Next(game, P0);
        Assert.False(Has(game, deck[1], "Indestructible"));
    }

    [Fact]
    public void Treacherous_Greed_costs_a_creature_that_dealt_damage_this_turn()
    {
        var game = Start(new Do("Idle|Biter"));
        var it = Hold(game, "Treacherous Greed");
        var (idle, biter, foe) = (Mine(game, "Idle"), Mine(game, "Biter"), Foe(game));
        Hit(game, biter, P1, 1);
        Hit(game, foe, P0, 1);
        Round(game);
        Assert.False(Can(game, it, "{1}{W}{B}"));
        Hit(game, foe, P0, 1);
        Assert.False(Can(game, it, "{1}{W}{B}"));
        Hit(game, biter, foe, 1);
        Spend(game, it, "{1}{W}{B}", settle: false);
        Assert.Equal("Battlefield,Graveyard", Zones(game, idle, biter));
        Settle(game);
        Assert.Equal(("21:16", 3), (Lives(game), Hand(game)));
    }

    [Theory]
    [InlineData("One|Two|Mine", "2/2 2/2")]
    [InlineData("Mine|One", "2/2 15/15")]
    public void Ruthless_Disposal_costs_a_card_and_a_creature_for_two(string targets, string looks)
    {
        var game = Start(new InTurn(null, targets, "Mine|Junk"));
        var it = Hold(game, "Ruthless Disposal");
        ObjectId[] foes = [Foe(game, "One", 15, 15), Foe(game, "Two", 15, 15)];
        var junk = Hold(game, Relic("Junk"));
        Assert.False(Can(game, it, "{4}{B}"));
        var mine = Mine(game);
        Spend(game, it, "{4}{B}", settle: false);
        Assert.Equal("Graveyard,Graveyard", Zones(game, mine, junk));
        Settle(game);
        Assert.Equal(looks, string.Join(" ", foes.Select(x => PT(game, x))));
        Next(game, P1);
        Assert.Equal("15/15", PT(game, foes[0]));
        Mine(game);
        Assert.False(Can(game, Hold(game, "Ruthless Disposal"), "{4}{B}"));
    }

    [Theory]
    [InlineData("discard", true, Zone.Graveyard, 20)]
    [InlineData("life", true, Zone.Hand, 17)]
    [InlineData("life", false, Zone.Hand, 17)]
    public void Bitter_Triumph_costs_a_card_or_three_life(string says, bool creature, Zone zone, int life)
    {
        var game = Start(new Do("Foe|Junk", says: says));
        var it = Hold(game, "Bitter Triumph");
        var junk = Hold(game, Relic("Junk"));
        var foe = creature ? Foe(game) : Put(game, Named("Xenagos, the Reveler") with { Name = "Foe" }, P1);
        Spend(game, it, "{1}{B}", settle: false);
        Assert.Equal((zone, life), (In(game, junk), Life(game)));
        Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, foe));
    }

    [Fact]
    public void Bitter_Triumph_must_be_paid_for()
    {
        var game = Start();
        var it = Hold(game, "Bitter Triumph");
        Foe(game);
        Assert.True(Can(game, it, "{1}{B}"));
        Gain(game, -18);
        Assert.False(Can(game, it, "{1}{B}"));
        Hold(game, Relic());
        Assert.True(Can(game, it, "{1}{B}"));
    }

    [Theory]
    [InlineData(2, "{2}{W}", 0)]
    [InlineData(1, "{3}{W}{W}", 1)]
    [InlineData(2, "{3}{W}{W}", 2)]
    public void Soaring_Stoneglider_costs_two_cards_of_the_graveyard_or_more_mana(int cards, string mana, int left)
    {
        var game = Start(new Do(says: left == 2 ? "{W}" : "exile"));
        var it = Hold(game, "Soaring Stoneglider");
        for (var i = 0; i < cards; i++) Bury(game, Rite());
        Bury(game, Rite(), P1);
        if (cards < 2) Assert.False(Can(game, it, "{4}{W}"));
        Spend(game, it, mana);
        Assert.Equal((left, "4/3", "Flying,Vigilance"), (game.P0().Graveyard.Count, PT(game, it), Words(game, it, "Flying", "Vigilance")));
    }

    [Theory]
    [InlineData("life", null, 15)]
    [InlineData("sacrifice", "Mine", 20)]
    [InlineData("sacrifice", "Charm", 20)]
    public void Final_Payment_costs_five_life_or_a_creature_or_an_enchantment(string says, string given, int life)
    {
        var game = Start(new Do($"Foe|Relic|{given ?? "Mine"}", says: says));
        var it = Hold(game, "Final Payment");
        ObjectId[] mine = [Mine(game), Put(game, Charm(), P0), Put(game, Relic(), P0)];
        var foe = Foe(game);
        Spend(game, it, "{W}{B}", settle: false);
        Assert.Equal((life, given), (Life(game), mine.Where(x => In(game, x) == Zone.Graveyard).Select(x => game.State.Object(x).Card.Name).SingleOrDefault()));
        Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, foe));
        Gain(game, 4 - Life(game));
        foreach (var x in mine.Take(2)) Bounce(game, x);
        Foe(game);
        Assert.False(Can(game, Hold(game, "Final Payment"), "{W}{B}"));
    }

    [Theory]
    [InlineData("life", "{R}", "15:17")]
    [InlineData("{2}", "{2}{R}", "20:17")]
    public void Redirect_Lightning_turns_a_bolt_for_five_life_or_two_mana(string says, string mana, string lives)
    {
        var game = Start(new Do("Lightning Bolt|P1", says: says), new Do("P0"));
        var it = Hold(game, "Redirect Lightning");
        Cast(game, "Lightning Bolt", P1, settle: false);
        Spend(game, it, mana);
        Assert.Equal(lives, Lives(game));
    }

    [Fact]
    public void Redirect_Lightning_wants_a_single_target_and_its_cost()
    {
        var game = Start(new Do(), new Do("One|Two"));
        var it = Hold(game, "Redirect Lightning");
        Cast(game, Trick(), P1, settle: false);
        Assert.False(Can(game, it, "{2}{R}"));
        Settle(game);
        Mine(game, "One");
        Mine(game, "Two");
        Cast(game, "Electrolyze", P1, settle: false);
        Assert.False(Can(game, it, "{2}{R}"));
        Settle(game);
        Gain(game, 4 - Life(game));
        Cast(game, "Lightning Bolt", P1, settle: false);
        Assert.Equal((false, true), (Can(game, it, "{1}{R}"), Can(game, it, "{2}{R}")));
    }

    [Theory]
    [InlineData("{4}", null, "{4}{B}")]
    [InlineData("sacrifice", "Mine", "{B}")]
    [InlineData("sacrifice", "Relic", "{B}")]
    public void Annihilating_Glare_costs_four_or_an_artifact_or_creature(string says, string given, string mana)
    {
        var game = Start(new Do($"Foe|Charm|{given ?? "Mine"}", says: says));
        var it = Hold(game, "Annihilating Glare");
        var foe = given == "Relic" ? Put(game, Named("Xenagos, the Reveler") with { Name = "Foe" }, P1) : Foe(game);
        Put(game, Charm(), P0);
        Assert.Equal((false, true), (Can(game, it, "{3}{B}"), Can(game, it, "{4}{B}")));
        ObjectId[] mine = [Mine(game), Put(game, Relic(), P0)];
        Spend(game, it, mana, settle: false);
        Assert.Equal(given, mine.Where(x => In(game, x) == Zone.Graveyard).Select(x => game.State.Object(x).Card.Name).SingleOrDefault());
        Settle(game);
        Assert.Equal((Zone.Graveyard, 1), (In(game, foe), On(game, "Charm")));
    }

    [Theory]
    [InlineData("tap", "{U}{U}", true)]
    [InlineData("{1}", "{1}{U}{U}", false)]
    public void Disruption_Protocol_taps_an_artifact_or_costs_one_more(string says, string mana, bool taps)
    {
        var game = Start(new Do("Man|Gear", says: says));
        var it = Hold(game, "Disruption Protocol");
        var gear = Put(game, Relic("Gear"), P0);
        Put(game, Relic("Gear"), P1);
        var man = Cast(game, Body("Man", keywords: "Flash"), P1, settle: false);
        Tap(game, gear);
        Assert.False(Can(game, it, "{U}{U}"));
        game.Untap(gear);
        Spend(game, it, mana);
        Assert.Equal((taps, Zone.Graveyard), (Tapped(game, gear), In(game, man)));
    }

    [Theory]
    [InlineData("blight", "{1}{B}", 1)]
    [InlineData("{3}", "{4}{B}", 0)]
    public void Bogslithers_Embrace_blights_or_costs_three_more(string says, string mana, int counters)
    {
        var game = Start(new Do("Foe|Mine", says: says));
        var it = Hold(game, "Bogslither's Embrace");
        var foe = Foe(game);
        Assert.Equal((false, true), (Can(game, it, "{3}{B}"), Can(game, it, "{4}{B}")));
        var mine = Mine(game);
        Spend(game, it, mana, settle: false);
        Assert.Equal((counters, 0), (Counters(game, mine, "-1/-1"), Counters(game, foe, "-1/-1")));
        Settle(game);
        Assert.Equal(Zone.Exile, In(game, foe));
    }

    [Theory]
    [InlineData(3, 0, "{1}{B}", 0)]
    [InlineData(2, 1, "{1}{B}", 2)]
    [InlineData(2, 0, "{1}{B}{B}", 2)]
    [InlineData(4, 1, "{1}{B}{B}", 4)]
    public void Feed_the_Cycle_forages_or_costs_one_more(int cards, int foods, string mana, int left)
    {
        var game = Start(new Do("Foe|Pie|Rite", says: mana == "{1}{B}" ? "forage" : "{B}"));
        var it = Hold(game, "Feed the Cycle");
        var foe = Foe(game);
        for (var i = 0; i < cards; i++) Bury(game, Rite());
        for (var i = 0; i < foods; i++) Put(game, Relic("Pie") with { Subtypes = ["Food"] }, P0);
        Put(game, Relic("Pie") with { Subtypes = ["Food"] }, P1);
        if (cards < 3 && foods == 0) Assert.False(Can(game, it, "{2}{B}"));
        Spend(game, it, mana, settle: false);
        Assert.Equal((left, mana == "{1}{B}" ? 0 : foods), (game.P0().Graveyard.Count(x => game.State.Object(x).Card.Name == "Rite"), On(game, "Pie")));
        Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, foe));
    }

    // ---- another way to pay ----

    [Fact]
    public void Fieldmist_Borderpost_comes_for_one_and_a_basic_land()
    {
        var game = Start(new Do("Bayou|Forest"));
        var it = Hold(game, "Fieldmist Borderpost");
        Tap(game, Put(game, "Bayou"), Put(game, "Forest", P1));
        Assert.Equal((true, false), (Can(game, it, "{1}{W}{U}"), Can(game, it, "{1}", true)));
        var land = Put(game, "Forest");
        Tap(game, land);
        Assert.False(Can(game, it, "", true));
        Spend(game, it, "{1}", true, settle: false);
        Assert.Equal(Zone.Hand, In(game, land));
        Settle(game);
        Assert.True(Tapped(game, it));
        Assert.True(Tapped(game, Play(game, "Fieldmist Borderpost", "{1}{W}{U}")));
        Assert.Equal("UW", TapsFor(game, it));
    }

    [Fact]
    public void Stalwart_Valkyrie_comes_for_less_over_a_dead_creature()
    {
        var game = Start(new Do("Rite|Dead"));
        var it = Hold(game, "Stalwart Valkyrie");
        Bury(game, Rite());
        Bury(game, Creature("Theirs"), P1);
        Assert.False(Can(game, it, "{1}{W}", true));
        var dead = Bury(game, Creature("Dead"));
        Assert.Equal((false, false), (Can(game, it, "{2}", true), Can(game, it, "{1}{W}")));
        Spend(game, it, "{1}{W}", true);
        Assert.Equal((Zone.Exile, "3/2", true), (In(game, dead), PT(game, it), Has(game, it, "Flying")));
        Play(game, "Stalwart Valkyrie", "{3}{W}");
    }

    [Theory]
    [InlineData("Demon of Death's Gate", "{6}{B}{B}{B}", "9/9", "Flying,Trample", 14)]
    [InlineData("Delraich", "{6}{B}", "6/6", "Trample", 20)]
    public void Demon_of_Deaths_Gate_and_Delraich_come_for_three_black_creatures(string name, string cost, string looks, string words, int life)
    {
        var game = Start(new Do("Green|Black"));
        var it = Hold(game, name);
        ObjectId[] mine = [Mine(game, "Green"), .. Enumerable.Range(0, 2).Select(_ => Mine(game, "Black", cost: "{B}"))];
        Foe(game, "Black", cost: "{B}");
        Assert.False(Can(game, it, "", true));
        mine = [.. mine, Mine(game, "Black", cost: "{B}{G}")];
        if (life < 20)
        {
            Gain(game, -15);
            Assert.False(Can(game, it, "", true));
            Gain(game, 15);
        }
        Spend(game, it, "", true);
        Assert.Equal(("Battlefield,Graveyard,Graveyard,Graveyard", life), (Zones(game, mine), Life(game)));
        Assert.Equal((looks, words), (PT(game, it), Words(game, it, "Flying", "Trample")));
        Play(game, name, cost);
    }

    [Fact]
    public void Sephara_comes_for_four_fliers_and_makes_the_others_indestructible()
    {
        var game = Start(new Do("Ground|Flier"));
        var it = Hold(game, "Sephara, Sky's Blade");
        var ground = Mine(game, "Ground");
        ObjectId[] fliers = [.. Enumerable.Range(0, 3).Select(_ => Mine(game, "Flier", keywords: "Flying"))];
        Tap(game, Mine(game, "Flier", keywords: "Flying"));
        var foe = Foe(game, "Flier", keywords: "Flying");
        Assert.False(Can(game, it, "{W}", true));
        fliers = [.. fliers, Mine(game, "Flier", keywords: "Flying")];
        Assert.False(Can(game, it, "{1}", true));
        Spend(game, it, "{W}", true);
        Assert.Equal(("TTTT", false), (Turned(game, fliers), Tapped(game, ground)));
        Assert.Equal(("7/7", "Flying,Lifelink"), (PT(game, it), Words(game, it, "Flying", "Lifelink", "Indestructible")));
        Assert.All(fliers, x => Assert.True(Has(game, x, "Indestructible")));
        Assert.Equal((false, false), (Has(game, ground, "Indestructible"), Has(game, foe, "Indestructible")));
        game.Destroy(fliers[0]);
        Assert.Equal(Zone.Battlefield, In(game, fliers[0]));
        Bounce(game, it);
        Play(game, "Sephara, Sky's Blade", "{4}{W}{W}{W}");
    }

    [Fact]
    public void Zahid_comes_for_less_when_an_artifact_is_tapped()
    {
        var game = Start(new Do("Mine|Lamp"));
        var it = Hold(game, "Zahid, Djinn of the Lamp");
        var mine = Mine(game);
        Put(game, Relic("Lamp"), P1);
        var lamp = Put(game, Relic("Lamp"), P0);
        Tap(game, lamp);
        Assert.False(Can(game, it, "{3}{U}", true));
        game.Untap(lamp);
        Assert.Equal((false, false), (Can(game, it, "{2}{U}", true), Can(game, it, "{4}", true)));
        Spend(game, it, "{3}{U}", true);
        Assert.Equal(("T-", "5/6", true), (Turned(game, lamp, mine), PT(game, it), Has(game, it, "Flying")));
        Bounce(game, it);
        Play(game, "Zahid, Djinn of the Lamp", "{4}{U}{U}");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Ensnare_taps_all_creatures_for_mana_or_two_islands(bool islands)
    {
        var game = Start(new Do("Forest|Island"));
        var it = Hold(game, "Ensnare");
        ObjectId[] all = [Mine(game), Foe(game), Put(game, Relic(), P1)];
        Tap(game, [Put(game, "Forest"), Put(game, "Island"), Put(game, "Island", P1)]);
        Assert.False(Can(game, it, "", true));
        Tap(game, Put(game, "Island"));
        if (islands) Spend(game, it, "", true);
        else
        {
            Assert.False(Can(game, it, "{2}{U}"));
            Spend(game, it, "{3}{U}");
        }
        Assert.Equal(("TT-", islands ? 2 : 0), (Turned(game, all), Hand(game)));
    }

    static int Energy(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).CountersOf("energy");

    [Fact]
    public void Nissa_Worldsoul_Speaker_pays_for_permanent_spells_with_energy()
    {
        var game = Start();
        Play(game, "Nissa, Worldsoul Speaker", "{3}{G}");
        Put(game, "Forest", P1);
        Settle(game);
        Assert.Equal(0, Energy(game));
        ObjectId[] held = [Hold(game, Creature("Giant", cost: "{8}{G}{G}")), Hold(game, Relic(cost: "{9}")), Hold(game, Rite(cost: "{9}"))];
        for (var i = 1; i < 5; i++)
        {
            Assert.DoesNotContain(held, x => Can(game, x, "", true));
            Tap(game, Put(game, "Forest"));
            Settle(game);
            Assert.Equal(2 * i, Energy(game));
        }
        Assert.Equal((true, true, false), (Can(game, held[0], "", true), Can(game, held[1], "", true), Can(game, held[2], "", true)));
        var theirs = Hold(game, Body("Theirs", keywords: "Flash"), P1);
        Assert.False(Can(game, theirs, "", true, P1));
        Spend(game, held[0], "", true);
        Assert.Equal((0, Zone.Battlefield, false), (Energy(game), In(game, held[0]), Can(game, held[1], "", true)));
    }

    [Theory]
    [InlineData(2, 2, 3)]
    [InlineData(3, 0, 6)]
    [InlineData(7, 1, 9)]
    public void Reiterating_Bolt_is_replicated_for_energy(int energy, int left, int damage)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, toughness: 19);
        game.Emit(new EnergyChanged(P0, energy));
        Play(game, "Reiterating Bolt", "{1}{R}");
        Assert.Equal((left, damage), (Energy(game), Damage(game, foe)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void Exterminate_is_replicated_by_tapping_daleks(int daleks)
    {
        var game = Start(new Picks("One;Two;Three"));
        for (var i = 0; i < daleks; i++) Mine(game, "Dalek", type: "Dalek");
        Tap(game, Mine(game, "Idle", type: "Dalek"));
        Mine(game, "Bear");
        ObjectId[] foes = [Foe(game, "One"), Foe(game, "Two"), Foe(game, "Three")];
        Play(game, "Exterminate!", Named("Exterminate!").ManaCost.ToString());
        Assert.Equal((daleks + 1, 20 - 3 * (daleks + 1)), (foes.Count(x => In(game, x) == Zone.Graveyard), Life(game, P1)));
        Assert.Equal(daleks, game.State.Battlefield.Count(x => x.Card.Name == "Dalek" && x.Tapped));
    }

    [Fact]
    public void Conspiracy_Unraveler_collects_evidence_of_ten_for_any_spell()
    {
        var game = Start(new Do("P1|A|B"));
        var it = Play(game, "Conspiracy Unraveler", "{5}{U}{U}");
        Assert.Equal(("6/6", true), (PT(game, it), Has(game, it, "Flying")));
        var bolt = Hold(game, "Lightning Bolt");
        ObjectId[] dead = [Bury(game, Relic("A", "{5}")), Bury(game, Creature("B", cost: "{3}{G}"))];
        Bury(game, Relic("Theirs", "{9}"), P1);
        Assert.False(Can(game, bolt, "", true));
        dead = [.. dead, Bury(game, Rite("C", "{1}"))];
        Spend(game, bolt, "", true);
        Assert.Equal(("20:17", "Exile,Exile,Exile"), (Lives(game), Zones(game, dead)));
        var man = Hold(game, Creature("Man", cost: "{9}"));
        Assert.False(Can(game, man, "", true));
        Bury(game, Relic("D", "{10}"));
        Spend(game, man, "", true);
        Assert.Equal(Zone.Battlefield, In(game, man));
    }

    // ---- Sagas ----

    [Theory]
    [InlineData("Junk", "1/1 White Creature Human Soldier")]
    [InlineData("Plains", "")]
    public void The_Mountain_kings_Return_recruits_raises_and_strengthens(string discarded, string made)
    {
        var game = Start(new Do($"{discarded}|Big|Theirs|Small"));
        ObjectId[] held = [Hold(game, Relic("Junk")), Hold(game, "Plains")];
        ObjectId[] dead = [Bury(game, Creature("Big", cost: "{3}{G}")), Bury(game, Creature("Theirs"), P1), Bury(game, Creature("Small", cost: "{2}{G}"))];
        var it = Play(game, "The Mountain-king's Return", "{2}{W}");
        Assert.Equal((2, made, Zone.Graveyard), (Hand(game), Made(game), In(game, held[discarded == "Junk" ? 0 : 1])));
        Page(game);
        Assert.Equal("Graveyard,Graveyard,Battlefield", Zones(game, dead));
        Page(game);
        Assert.Equal((1, Zone.Graveyard), (Counters(game, dead[2]), In(game, it)));
    }

    [Theory]
    [InlineData(3, 2)]
    [InlineData(4, 1)]
    public void Summon_Fenrir_howls_for_the_next_creature_and_draws_for_the_strongest(int power, int cards)
    {
        var game = Start(new Do("Ice Floe|Forest"));
        var deck = Deck(game, Named("Ice Floe"), Named("Forest"));
        var it = Play(game, "Summon: Fenrir", "{2}{G}");
        Assert.Equal(("3/2", Zone.Library, 1), (PT(game, it), In(game, deck[0]), On(game, "Forest")));
        Assert.True(game.State.Battlefield.Single(x => x.Card.Name == "Forest").Tapped);
        Page(game);
        Cast(game, Relic());
        ObjectId[] came = [Cast(game, Creature("First")), Cast(game, Creature("Second"))];
        Assert.Equal((1, 0), (Counters(game, came[0]), Counters(game, came[1])));
        Foe(game, power: power);
        game.Draw(P0, 1);
        Page(game);
        Assert.Equal((cards, Zone.Graveyard), (Hand(game), In(game, it)));
    }

    [Fact]
    public void Summon_Fenrir_howls_for_this_turn_alone()
    {
        var game = Start();
        Told(game, "Summon: Fenrir", 1);
        Page(game);
        Round(game);
        Assert.Equal(0, Counters(game, Cast(game, Creature("Late"))));
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 0)]
    public void The_First_Iroan_Games_reward_a_strong_creature(bool strong, int cards)
    {
        var game = Start(new Do("Foe|Human Soldier"));
        Foe(game, power: 4);
        var it = Play(game, "The First Iroan Games", "{2}{G}");
        var soldier = Assert.Single(Tokens(game)).Id;
        Assert.Equal("1/1 White Creature Human Soldier", Looks(game, soldier));
        Page(game);
        Assert.Equal("4/4", PT(game, soldier));
        if (!strong) Count(game, soldier, "-1/-1", 1);
        Page(game);
        Assert.Equal(cards, Hand(game));
        Page(game);
        var gold = Tokens(game).Single(x => x.Id != soldier).Id;
        Assert.Equal((Zone.Graveyard, "Colorless Artifact Gold"), (In(game, it), Looks(game, gold)));
        Assert.All(new[] { "{W}", "{B}", "{R}", "{G}" }, x => Assert.True(Affords(game, Relic(cost: x))));
        Tap(game, gold);
        Spend(game, Hold(game, Relic(cost: "{U}")), "");
        Assert.Equal([soldier], Tokens(game).Select(x => x.Id));
    }

    [Theory]
    [InlineData("creature", 0, 1)]
    [InlineData("lesson", 0, 1)]
    [InlineData("rite", 0, 0)]
    [InlineData("creature", 1, 0)]
    public void Leaves_from_the_Vine_mills_feeds_grows_and_draws(string milled, int whose, int cards)
    {
        var game = Start(new Do("Foe|One|Two"));
        ObjectId[] mine = [Mine(game, "One"), Mine(game, "Two"), Mine(game, "Three"), Foe(game)];
        Deck(game, Rite(), Relic(), Relic());
        var it = Play(game, "Leaves from the Vine", "{1}{G}");
        Assert.Equal((3, "Colorless Artifact Food", 40), (game.P0().Graveyard.Count, Made(game), Library(game)));
        Page(game);
        Assert.Equal("1 1 0 0", string.Join(" ", mine.Select(x => Counters(game, x))));
        Bury(game, milled switch { "creature" => Creature("Man"), "lesson" => Rite() with { Subtypes = ["Lesson"] }, _ => Rite() }, new PlayerId(whose));
        Page(game);
        Assert.Equal((cards, Zone.Graveyard), (Hand(game), In(game, it)));
        Pay(game, Tokens(game)[0].Id, "{2}{T}");
        Assert.Equal((23, 0), (Life(game), Tokens(game).Count));
    }

    [Fact]
    public void Three_Blind_Mice_run_after_each_other()
    {
        var game = Start(new Do("Mine|Theirs|Mouse"));
        var mine = Mine(game);
        Cast(game, "Raise the Alarm", P1);
        var it = Play(game, "Three Blind Mice", "{2}{W}");
        var mouse = Assert.Single(Tokens(game)).Id;
        Count(game, mouse, "+1/+1", 1);
        Page(game);
        Assert.Equal("2/2 White Creature Mouse, 1/1 White Creature Mouse", Made(game));
        Page(game);
        Assert.Equal((3, 2), (Tokens(game).Count, Tokens(game, P1).Count));
        Page(game);
        Assert.Equal((Zone.Graveyard, "3/3", true), (In(game, it), PT(game, mine), Has(game, mine, "Vigilance")));
        Assert.All(Tokens(game), x => Assert.Equal((x.Id == mouse ? "3/3" : "2/2", true), (PT(game, x.Id), Has(game, x.Id, "Vigilance"))));
        Assert.All(Tokens(game, P1), x => Assert.Equal(("1/1", false), (PT(game, x.Id), Has(game, x.Id, "Vigilance"))));
        Next(game, P1);
        Assert.Equal(("2/2", false), (PT(game, mine), Has(game, mine, "Vigilance")));
    }

    [Fact]
    public void City_of_Death_copies_a_token_five_times_but_no_saga()
    {
        var game = Start(new Do("Mine|Summon: Fat Chocobo|Treasure"));
        var saga = Put(game, "Summon: Fat Chocobo");
        Cast(game, "Cackling Counterpart");
        Bounce(game, saga);
        Assert.Contains(Tokens(game), x => x.Card.Name == "Summon: Fat Chocobo");
        Mine(game);
        var it = Play(game, "City of Death", "{2}{G}");
        for (var treasures = 1; treasures < 6; treasures++)
        {
            Assert.Equal((treasures, Zone.Battlefield), (Tokens(game).Count(x => Looks(game, x.Id) == "Colorless Artifact Treasure"), In(game, it)));
            Page(game);
        }
        Assert.Equal((6, Zone.Graveyard), (Tokens(game).Count(x => Looks(game, x.Id) == "Colorless Artifact Treasure"), In(game, it)));
    }

    [Fact]
    public void Summon_Fat_Chocobo_brings_a_bird_and_tramples_three_times()
    {
        var game = Start();
        var mine = Mine(game);
        var foe = Foe(game);
        var it = Play(game, "Summon: Fat Chocobo", "{4}{G}");
        var bird = Assert.Single(Tokens(game)).Id;
        Assert.Equal(("4/4", "2/2 Green Creature Bird", false), (PT(game, it), Looks(game, bird), Has(game, mine, "Trample")));
        Put(game, "Plains", P1);
        Settle(game);
        Assert.Equal("2/2", PT(game, bird));
        PlayLand(game, "Forest");
        Assert.Equal(("3/2", "4/4"), (PT(game, bird), PT(game, it)));
        for (var i = 0; i < 3; i++)
        {
            Round(game);
            Assert.Equal(("2/2", false, Zone.Battlefield), (PT(game, bird), Has(game, mine, "Trample"), In(game, it)));
            Page(game);
            Assert.Equal((true, true, false), (Has(game, mine, "Trample"), Has(game, bird, "Trample"), Has(game, foe, "Trample")));
        }
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Summon_Esper_Ramuh_judges_by_the_graveyard_and_helps_wizards()
    {
        var game = Start(new Do("Mine|Foe"));
        var (mine, wizard, foe, theirs) = (Mine(game), Mine(game, "Apprentice", type: "Wizard"), Foe(game, toughness: 9), Foe(game, "Theirs", type: "Wizard"));
        foreach (var card in new[] { Rite(), Trick(), Relic(), Creature("Man"), Named("Forest") }) Bury(game, card);
        Bury(game, Rite(), P1);
        var it = Play(game, "Summon: Esper Ramuh", "{2}{R}{R}");
        Assert.Equal((3, 0, "3/3"), (Damage(game, foe), Damage(game, mine), PT(game, it)));
        Page(game);
        Assert.Equal(("4/3", "3/2", "2/2", "2/2"), (PT(game, it), PT(game, wizard), PT(game, mine), PT(game, theirs)));
        Round(game);
        Assert.Equal("2/2", PT(game, wizard));
        Page(game);
        Assert.Equal(("3/2", Zone.Graveyard), (PT(game, wizard), In(game, it)));
    }

    [Fact]
    public void Avengers_Under_Siege_bring_villains_hurt_the_others_and_pay()
    {
        var game = Start();
        ObjectId[] all = [Mine(game, toughness: 9), Foe(game, toughness: 9), Foe(game, "Theirs", 2, 9, "Villain")];
        var it = Play(game, "Avengers: Under Siege", "{2}{B}{R}");
        Assert.Equal("2/1 Black Creature Villain, 2/1 Black Creature Villain", Made(game));
        Assert.All(Tokens(game), x => Assert.True(Has(game, x.Id, "Menace")));
        Page(game);
        Assert.Equal(("2 2 0", "20:18", 2), (string.Join(" ", all.Select(x => Damage(game, x))), Lives(game), Tokens(game).Count));
        Mine(game, "Third", type: "Villain");
        Page(game);
        Assert.Equal((Zone.Graveyard, 3), (In(game, it), Tokens(game).Count(x => Looks(game, x.Id) == "Colorless Artifact Treasure")));
    }

    [Fact]
    public void Summon_GF_Cerberus_copies_the_next_spell_once_and_then_twice()
    {
        var game = Start(new Do("Sunk|P1"));
        var top = Top(game, Relic("Sunk"));
        var it = Play(game, "Summon: G.F. Cerberus", "{2}{R}{R}");
        Assert.Equal((Zone.Graveyard, "3/3"), (In(game, top), PT(game, it)));
        Page(game);
        Cast(game, Creature("Man"));
        Assert.Equal(1, On(game, "Man"));
        Cast(game, "Lightning Bolt");
        Assert.Equal(14, Life(game, P1));
        Cast(game, "Lightning Bolt");
        Assert.Equal(11, Life(game, P1));
        Page(game);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Cast(game, "Lightning Bolt");
        Assert.Equal(2, Life(game, P1));
    }

    [Theory]
    [InlineData(1, "17:17")]
    [InlineData(2, "14:17")]
    public void Summon_GF_Cerberus_lets_each_copy_find_its_own_target(int chapters, string lives)
    {
        var game = Start();
        Told(game, "Summon: G.F. Cerberus", chapters);
        Page(game);
        Answers(game, new InTurn(null, "P1", "P0"));
        Cast(game, "Lightning Bolt");
        Assert.Equal(lives, Lives(game));
        Round(game);
        Cast(game, "Lightning Bolt", P1);
        Assert.Equal(lives.Split(':')[1], $"{Life(game, P1)}");
    }

    [Fact]
    public void The_Witchs_Vanity_destroys_feeds_and_makes_wicked()
    {
        var game = Start(new Do("Mine|Big|Foe"));
        ObjectId[] all = [Mine(game), Foe(game, "Big", cost: "{2}{G}"), Foe(game)];
        var it = Play(game, "The Witch's Vanity", "{1}{B}");
        Assert.Equal("Battlefield,Battlefield,Graveyard", Zones(game, all));
        Page(game);
        Assert.Equal("Colorless Artifact Food", Made(game));
        Page(game);
        var role = Tokens(game).Single(x => x.Card.Subtypes.Contains("Role"));
        Assert.Equal((Zone.Graveyard, "Wicked", all[0], "3/3"), (In(game, it), role.Card.Name, role.AttachedTo.Value, PT(game, all[0])));
        Dies(game, all[0]);
        Assert.Equal(("20:19", 1), (Lives(game), Tokens(game).Count));
    }

    [Fact]
    public void Elspeths_Nightmare_destroys_plucks_and_buries_the_graveyard()
    {
        var game = Start(new Do("Strong|Mine|Foe|Man|Plains|Gear"), new Do("Other"));
        ObjectId[] all = [Mine(game), Foe(game, "Strong", 3), Foe(game)];
        var it = Play(game, "Elspeth's Nightmare", "{2}{B}");
        Assert.Equal("Battlefield,Battlefield,Graveyard", Zones(game, all));
        ObjectId[] held = [Hold(game, Creature("Man"), P1), Hold(game, "Plains", P1), Hold(game, Rite("Other"), P1), Hold(game, Relic("Gear"), P1)];
        Page(game);
        Assert.Equal("Hand,Hand,Hand,Graveyard", Zones(game, held));
        Assert.All(held, x => Assert.True(Shown(game, x)));
        var mine = Bury(game, Rite());
        Page(game);
        Assert.Equal(("Exile,Exile", Zone.Graveyard, Zone.Graveyard), (Zones(game, all[2], held[3]), In(game, mine), In(game, it)));
    }

    [Fact]
    public void Vault_75_expels_the_strong_and_trains_its_controllers_creatures_twice()
    {
        var game = Start();
        ObjectId[] all = [Mine(game, power: 4), Foe(game, power: 5), Mine(game, power: 3, toughness: 4), Foe(game, power: 3)];
        var it = Play(game, "Vault 75: Middle School", "{2}{W}{W}");
        Assert.Equal("Exile,Exile,Battlefield,Battlefield", Zones(game, all));
        Page(game);
        Assert.Equal(("4/5", "3/2"), (PT(game, all[2]), PT(game, all[3])));
        Page(game);
        Assert.Equal(("5/6", "3/2", Zone.Graveyard), (PT(game, all[2]), PT(game, all[3]), In(game, it)));
    }

    [Fact]
    public void Fall_of_the_Impostor_exiles_one_of_their_strongest()
    {
        var game = Start(new Do("Mine|Weak|Second|First"));
        ObjectId[] all = [Mine(game, power: 9), Foe(game, "Weak"), Foe(game, "First", 5), Foe(game, "Second", 5, keywords: "Hexproof")];
        var it = Play(game, "Fall of the Impostor", "{1}{G}{W}");
        Page(game);
        Assert.Equal("2 0 0 0", string.Join(" ", all.Select(x => Counters(game, x))));
        Page(game);
        Assert.Equal(("Battlefield,Battlefield,Battlefield,Exile", Zone.Graveyard), (Zones(game, all), In(game, it)));
    }

    [Theory]
    [InlineData("Crackling Doom", "{R}{W}{B}", "20:18")]
    [InlineData("Break Under Pressure", null, "22:20")]
    public void Crackling_Doom_takes_the_strongest_of_the_opponents_own(string name, string mana, string lives)
    {
        var game = Start(new Do("Mine|Second|First", number: 0), new Do("Mine|Weak|Second|First"));
        ObjectId[] all = [Mine(game, power: 5, cost: "{5}"), Foe(game, "Weak"), Foe(game, "First", 5, cost: "{5}"), Foe(game, "Second", 5, cost: "{5}")];
        Play(game, name, mana ?? Named(name).ManaCost.ToString());
        Assert.Equal(("Battlefield,Battlefield,Battlefield,Graveyard", lives), (Zones(game, all), Lives(game)));
    }

    [Theory]
    [InlineData(2, 0)]
    [InlineData(3, 1)]
    public void Historians_Wisdom_draws_on_a_creature_as_strong_as_any(int power, int drawn)
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game, power: power);
        Foe(game, power: 5);
        Play(game, "Historian's Wisdom", "{2}{G}");
        Assert.Equal(drawn, Hand(game));
        Assert.Equal($"{power + 2}/3", PT(game, mine));
    }

    [Fact]
    public void Arni_Slays_the_Troll_fights_makes_red_mana_and_gains_life()
    {
        var game = Start(new Do("Mine|Foe"));
        var (mine, foe) = (Mine(game, toughness: 5), Foe(game, power: 3, toughness: 5));
        var it = Play(game, "Arni Slays the Troll", "{R}{G}");
        Assert.Equal((3, 2), (Damage(game, mine), Damage(game, foe)));
        Pool(game, "");
        Count(game, it, "lore", 1);
        Assert.Equal((1, 1, "4/7"), (Left(game), game.P0().Pool.Of(Color.Red), PT(game, mine)));
        Foe(game, "Huge", 9);
        Page(game);
        Assert.Equal((24, Zone.Graveyard), (Life(game), In(game, it)));
    }

    [Theory]
    [InlineData("Arni Slays the Troll", "{R}{G}")]
    [InlineData("Amok Time", "{2}{G}")]
    public void Arni_Slays_the_Troll_and_Amok_Time_need_nobody_to_fight(string name, string cost)
    {
        var game = Start(new Do("Mine", few: true));
        var (mine, foe) = (Mine(game), Foe(game));
        Play(game, name, cost);
        Assert.Equal((0, 0), (Damage(game, mine), Damage(game, foe)));
    }

    [Fact]
    public void Amok_Time_fights_gains_life_and_returns_a_creature_card()
    {
        var game = Start(new Do("Mine|Foe|Rite|Dead"));
        var (mine, foe) = (Mine(game, toughness: 5), Foe(game, power: 3, toughness: 5));
        Mine(game, "Other");
        var it = Play(game, "Amok Time", "{2}{G}");
        Assert.Equal((3, 2), (Damage(game, mine), Damage(game, foe)));
        Page(game);
        Assert.Equal("23:20", Lives(game));
        ObjectId[] dead = [Bury(game, Rite()), Bury(game, Creature("Dead"))];
        Page(game);
        Assert.Equal(("Graveyard,Hand", Zone.Graveyard), (Zones(game, dead), In(game, it)));
    }

    [Fact]
    public void Summon_Shiva_freezes_and_draws_for_the_tapped()
    {
        var game = Start(new Do("Mine|Foe"));
        ObjectId[] all = [Mine(game), Foe(game), Foe(game, "Other")];
        Tap(game, all[0]);
        var it = Play(game, "Summon: Shiva", "{3}{U}{U}");
        Assert.Equal(("4/5", "TT-", 1), (PT(game, it), Turned(game, all), Counters(game, all[1], "stun")));
        UntapStep(game, P1);
        Assert.Equal(("TT-", 0), (Turned(game, all), Counters(game, all[1], "stun")));
        UntapStep(game, P1);
        Assert.Equal("T--", Turned(game, all));
        Next(game, P0);
        Page(game);
        Assert.Equal(("TT-", 1), (Turned(game, all), Counters(game, all[1], "stun")));
        Tap(game, all[2], Put(game, Relic(), P1));
        Page(game);
        Assert.Equal((2, Zone.Graveyard), (Hand(game), In(game, it)));
    }

    [Theory]
    [InlineData(2, 2)]
    [InlineData(3, 0)]
    public void Birth_of_the_Imperium_outnumbers_the_opponent(int foes, int cards)
    {
        var game = Start(new Do(), new Do("Foe"));
        for (var i = 0; i < foes; i++) Foe(game, i == 0 ? "Foe" : "Other");
        var mine = Mine(game);
        var it = Play(game, "Birth of the Imperium", "{2}{W}{U}{B}");
        Assert.Equal(("2/2 White Creature Astartes Warrior", true, 0), (Made(game), Has(game, Tokens(game)[0].Id, "Vigilance"), Tokens(game, P1).Count));
        Page(game);
        Assert.Equal((0, foes - 1, Zone.Battlefield), (On(game, "Foe", P1), On(game, "Other", P1), In(game, mine)));
        Page(game);
        Assert.Equal(($"{cards}:0", Zone.Graveyard), (Hands(game), In(game, it)));
    }

    [Theory]
    [InlineData("{3}", "00")]
    [InlineData("{4}", "01")]
    public void The_Super_Hero_Civil_War_wins_over_two_of_total_mana_value_six(string second, string controls)
    {
        var game = Start(new Do("One|Two"));
        ObjectId[] foes = [Foe(game, "One", cost: "{3}"), Foe(game, "Two", cost: second)];
        var it = Play(game, "The Super Hero Civil War", "{3}{R}{W}");
        Assert.Equal(controls, string.Concat(foes.Select(x => Controls(game, x).Value)));
        Next(game, P1);
        Assert.Equal(controls, string.Concat(foes.Select(x => Controls(game, x).Value)));
        Bounce(game, it);
        Assert.Equal("11", string.Concat(foes.Select(x => Controls(game, x).Value)));
    }

    [Fact]
    public void The_Super_Hero_Civil_War_arms_and_ends_in_a_fight()
    {
        var game = Start(new Do("One|Foe"));
        var it = Told(game, "The Super Hero Civil War", 1);
        Assert.Equal(Zone.Battlefield, In(game, it));
        var (mine, foe) = (Mine(game, "One", toughness: 5), Foe(game, power: 1, toughness: 5));
        Page(game);
        Assert.Equal(("3/6", true, "1/5", false), (PT(game, mine), Has(game, mine, "Vigilance"), PT(game, foe), Has(game, foe, "Vigilance")));
        Round(game);
        Assert.Equal("2/5", PT(game, mine));
        Page(game);
        Assert.Equal((1, 2, Zone.Graveyard), (Damage(game, mine), Damage(game, foe), In(game, it)));
    }

    [Fact]
    public void The_Super_Hero_Civil_War_wins_nobody_once_it_is_gone()
    {
        var game = Start(new Do("One"));
        var foe = Foe(game, "One");
        var it = Cast(game, "The Super Hero Civil War", settle: false);
        ResolveTop(game);
        Assert.Single(game.State.Stack);
        game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal(P1, Controls(game, foe));
    }

    [Fact]
    public void The_Fall_of_Lord_Konda_gives_back_what_is_owned_and_leaves_a_fragment()
    {
        var game = Start(new Do("Mine|Small|Big"));
        ObjectId[] all = [Mine(game, cost: "{4}"), Foe(game, "Small", cost: "{3}"), Foe(game, "Big", cost: "{4}")];
        var it = Play(game, "The Fall of Lord Konda // Fragment of Konda", "{2}{W}");
        Assert.Equal("Battlefield,Battlefield,Exile", Zones(game, all));
        var land = Put(game, "Plains", P1);
        game.Emit(new ControlChanged(all[0], P1));
        game.Emit(new ControlChanged(all[1], P0));
        game.Emit(new ControlChanged(land, P0));
        Page(game);
        Assert.Equal((P0, P1, P1, P0), (Controls(game, all[0]), Controls(game, all[1]), Controls(game, land), Controls(game, it)));
        Page(game);
        Assert.Equal((Zone.Battlefield, "1/3 White Creature Enchantment Human Noble", true, 0), (In(game, it), Looks(game, it), Has(game, it, "Defender"), Counters(game, it, "lore")));
        Dies(game, it);
        Assert.Equal((Zone.Graveyard, 1), (In(game, it), Hand(game)));
    }

    [Fact]
    public void Down_in_the_Valley_elves_come_with_each_land()
    {
        var game = Start(new Do("Ice Floe|Forest"));
        var deck = Deck(game, Named("Ice Floe"), Named("Forest"));
        var it = Play(game, "Down in the Valley", "{2}{G}");
        Assert.Equal((Zone.Library, 1), (In(game, deck[0]), Hand(game)));
        Assert.True(Shown(game, game.P0().Hand[0]));
        PlayLand(game, "Plains");
        Assert.Empty(Tokens(game));
        Page(game);
        Put(game, "Plains", P1);
        Settle(game);
        Assert.Empty(Tokens(game));
        Put(game, "Plains");
        Settle(game);
        Round(game);
        Put(game, "Plains");
        Settle(game);
        Assert.Equal("1/1 Green Creature Elf, 1/1 Green Creature Elf", Made(game));
        var (mine, foe) = (Mine(game), Foe(game, type: "Elf"));
        for (var i = 0; i < 2; i++)
        {
            Page(game);
            Assert.All(Tokens(game), x => Assert.Equal(("2/1", true), (PT(game, x.Id), Has(game, x.Id, "Vigilance"))));
            Assert.Equal(("2/2", "2/2"), (PT(game, mine), PT(game, foe)));
            Assert.Equal(i == 0 ? Zone.Battlefield : Zone.Graveyard, In(game, it));
            Round(game);
            Assert.Equal("1/1", PT(game, Tokens(game)[0].Id));
        }
        Put(game, "Plains");
        Settle(game);
        Assert.Equal(2, Tokens(game).Count);
    }

}
