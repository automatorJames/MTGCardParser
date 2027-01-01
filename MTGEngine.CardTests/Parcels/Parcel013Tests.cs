using System.Runtime.CompilerServices;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 013: activated abilities, by what they cost ({T}, {Q}, mana alone) and what they do to a target, to their source or to a card in a graveyard.</summary>
public sealed class Parcel013Tests : CardPlay
{
    /// <summary>Grants each wish once, to the first choice that offers it ("A|B": as many of them as may be; "": none); the rest is chosen as <see cref="Now"/> chooses.</summary>
    sealed class Voice(Do now) : IDecisionMaker
    {
        public Do Now = now;
        public List<string> Left = [];
        public Func<ChooseOne, int> Among = null;
        public readonly List<Decision> Asked = [];
        public readonly List<string> Offered = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Asked.Add(decision);
            if (decision is ChooseTargets offered)
                Offered.Add(string.Join(",", offered.Candidates.Select(x => NameOf(state, x)).Order()));
            if (decision is ChooseOne one && Among is not null)
                return DecisionResponse.Choose(Among(one));
            if (decision is ChooseTargets targets && Left.Count > 0)
            {
                var names = Left[0].Split('|').ToList();
                var found = targets.Candidates.Where(x => names.Contains(NameOf(state, x))).OrderBy(x => names.IndexOf(NameOf(state, x))).Take(targets.Max).ToList();
                if (found.Count > 0 || Left[0] == "" && targets.Min == 0)
                {
                    Left.RemoveAt(0);
                    return DecisionResponse.Of(found);
                }
            }
            return Now.Decide(state, decision);
        }

        static string NameOf(GameState state, TargetRef x) => x.IsPlayer ? "P" + x.Player.Value.Value : x.IsObject ? state.Object(x.Object.Value)?.Card.Name : null;
    }

    static readonly ConditionalWeakTable<Game, Voice[]> _voices = [];

    static Game Open(Do mine = null, Do theirs = null)
    {
        Voice[] voices = [new(mine ?? new Do()), new(theirs ?? new Do())];
        var game = Start(voices[0], voices[1]);
        _voices.Add(game, voices);
        _agents.AddOrUpdate(game, [voices[0].Now, voices[1].Now]);
        return game;
    }

    static Voice Of(Game game, PlayerId? who = null) => _voices.TryGetValue(game, out var voices) ? voices[(who ?? P0).Value] : null;

    static void Say(Game game, Do now, PlayerId? who = null)
    {
        Of(game, who).Now = now;
        _agents.AddOrUpdate(game, [Of(game, P0).Now, Of(game, P1).Now]);
    }

    static void Want(Game game, params string[] wishes) => Of(game).Left = [.. wishes];

    /// <summary>The names offered in the choice of targets or cards made last, or so many before it.</summary>
    static string Offered(Game game, int before = 0) => Of(game).Offered[^(before + 1)];

    /// <summary>Pays {Q} and this mana, after seeing that it isn't offered untapped or for less.</summary>
    static void PayQ(Game game, ObjectId source, string mana, string text = "", bool settle = true)
    {
        game.Emit(new Untapped(source));
        Assert.False(Offered(game, source, mana, text), "offered while untapped");
        game.Emit(new Tapped(source));
        Pay(game, source, mana, text, settle: settle);
        if (In(game, source) == Zone.Battlefield)
            Assert.False(Tapped(game, source));
    }

    static void Untap(Game game, params ObjectId[] ids)
    {
        foreach (var id in ids)
            game.Emit(new Untapped(id));
    }

    static void Tap(Game game, params ObjectId[] ids)
    {
        foreach (var id in ids)
            game.Emit(new Tapped(id));
    }

    /// <summary>The next turn, of this player, from its untap step on.</summary>
    static void Wake(Game game, PlayerId who)
    {
        typeof(Game).GetMethod("Cleanup", Hidden).Invoke(game, null);
        game.Emit(new TurnBegan(game.State.Turn + 1, who));
        Combat(game, Step.Untap, []);
    }

    static LegalAction Playing(Game game, ObjectId card, string mana, PlayerId? by = null)
    {
        Pool(game, mana, by);
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).FirstOrDefault(x => x is CastSpell cast && cast.Card == card || x is PlayLand land && land.Card == card);
    }

    static bool Playable(Game game, ObjectId card, string mana, PlayerId? by = null) => Playing(game, card, mana, by) is not null;

    static void PlayFor(Game game, ObjectId card, string mana, PlayerId? by = null, bool settle = true)
    {
        game.Take(Playing(game, card, mana, by), by ?? P0);
        if (settle)
            Settle(game);
    }

    static void Destroy(Game game, ObjectId id)
    {
        game.Destroy(id);
        Settle(game);
    }

    static CardDefinition Widget => Thing("Widget", "{2}", "Artifact");

    static CardDefinition Robot => Thing("Robot", "{3}", "Artifact", "Creature");

    static CardDefinition Giant => Creature("Hill Giant", 3, 3, "Giant", "{3}{R}");

    static CardDefinition Hero => Creature("Paragon", 2, 2, "Hero", "{2}{W}");

    static CardDefinition TokenOf(CardDefinition card) => card with { IsToken = true };

    static CardDefinition Legend => Creature("Old Hound", 2, 2, "Dog", "{W}") with { Supertypes = ["Legendary"] };

    /// <summary>Whether a point of damage from a source of that color does nothing to it.</summary>
    static bool Shielded(Game game, ObjectId id, string color)
    {
        var before = game.State.Object(id).Damage;
        var source = Put(game, Creature(color + " Foe", 1, 1, cost: "{" + ManaCost.Symbol(Colors.OfName(color).Value) + "}"), P1);
        Hit(game, source, id, 1);
        return game.State.Object(id).Damage == before;
    }

    // ---- {T}: cards from libraries, graveyards and hands ------------------------------------------------------------------

    [Fact]
    public void Oracles_Vault_lets_the_card_be_played_that_turn_for_its_cost()
    {
        var game = Open();
        var vault = Play(game, "Oracle's Vault", "{4}");
        var card = Top(game, "Divination");
        Pay(game, vault, "{2}{T}", "{2}");
        Assert.Equal((Zone.Exile, 1), (In(game, card), Counters(game, vault, "brick")));
        Assert.False(Playable(game, card, "{1}{U}"));
        Assert.False(Playable(game, card, "{2}{U}", P1));
        Dies(game, vault);
        Assert.True(Playable(game, card, "{2}{U}"));
        Next(game, P1);
        Next(game, P0);
        Assert.False(Playable(game, card, "{2}{U}"));
    }

    [Fact]
    public void Oracles_Vault_with_three_bricks_lets_it_be_cast_for_nothing()
    {
        var game = Open();
        var vault = Put(game, "Oracle's Vault");
        var card = Top(game, "Divination");
        Count(game, vault, "brick", 2);
        Assert.False(Offered(game, vault, "", "without paying"));
        Count(game, vault, "brick", 1);
        Pay(game, vault, "{T}", "without paying");
        Assert.Equal((Zone.Exile, 3), (In(game, card), Counters(game, vault, "brick")));
        PlayFor(game, card, "");
        Assert.Equal((2, Zone.Graveyard), (Hand(game), In(game, card)));
    }

    [Theory]
    [InlineData("Opt", false, Zone.Library, 1)]
    [InlineData("Opt", true, Zone.Graveyard, 1)]
    [InlineData("Forest", false, Zone.Hand, 0)]
    public void Deadeye_Tracker_exiles_two_of_their_cards_and_explores(string top, bool bury, Zone to, int counters)
    {
        var game = Open(new Do(no: bury ? null : "graveyard"));
        var tracker = Play(game, "Deadeye Tracker", "{B}");
        var mine = Put(game, Bear, P0, Zone.Graveyard);
        Put(game, Bear, P0, Zone.Graveyard);
        var one = Put(game, "Shock", P1, Zone.Graveyard);
        Assert.False(Offered(game, tracker, "{1}{B}"));
        var two = Put(game, "Divination", P1, Zone.Graveyard);
        var card = Top(game, top);
        Pay(game, tracker, "{1}{B}{T}");
        Assert.Equal("Exile,Exile,Graveyard", Zones(game, one, two, mine));
        Assert.Equal((to, counters), (In(game, card), Counters(game, tracker)));
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 0)]
    public void Deadeye_Tracker_explores_while_one_of_the_two_is_still_there(int gone, int counters)
    {
        var game = Open(new Do(no: "graveyard"));
        var tracker = Put(game, "Deadeye Tracker");
        ObjectId[] cards = [Put(game, "Shock", P1, Zone.Graveyard), Put(game, "Divination", P1, Zone.Graveyard)];
        Top(game, "Opt");
        Pay(game, tracker, "{1}{B}{T}", settle: false);
        foreach (var card in cards.Take(gone))
            game.MoveToZone(card, Zone.Hand);
        Settle(game);
        Assert.Equal((counters, 2 - gone), (Counters(game, tracker), cards.Count(x => In(game, x) == Zone.Exile)));
    }

    [Fact]
    public void Conversion_Chamber_turns_artifact_cards_into_golems()
    {
        var game = Open();
        var chamber = Play(game, "Conversion Chamber", "{3}");
        Put(game, "Shock", P1, Zone.Graveyard);
        Assert.False(Offered(game, chamber, "{2}", "exile"));
        var card = Put(game, "Ornithopter", P1, Zone.Graveyard);
        Assert.False(Offered(game, chamber, "{2}", "golem"));
        Pay(game, chamber, "{2}{T}", "exile");
        Assert.Equal((Zone.Exile, 1), (In(game, card), Counters(game, chamber, "charge")));
        Untap(game, chamber);
        Pay(game, chamber, "{2}{T}", "golem");
        Assert.Equal("3/3 Colorless Artifact Creature Golem Phyrexian", Looks(game, Assert.Single(Tokens(game)).Id));
        Assert.Equal(0, Counters(game, chamber, "charge"));
    }

    [Fact]
    public void Conversion_Chamber_gets_no_counter_when_the_card_is_gone()
    {
        var game = Open();
        var chamber = Put(game, "Conversion Chamber");
        var card = Put(game, "Ornithopter", P0, Zone.Graveyard);
        Pay(game, chamber, "{2}{T}", "exile", settle: false);
        game.MoveToZone(card, Zone.Hand);
        Settle(game);
        Assert.Equal((0, Zone.Hand), (Counters(game, chamber, "charge"), In(game, card)));
    }

    [Fact]
    public void Insight_Engine_draws_one_more_each_time()
    {
        var game = Open();
        var engine = Play(game, "Insight Engine", "{2}{U}");
        Pay(game, engine, "{2}{T}");
        Assert.Equal((1, 1), (Hand(game), Counters(game, engine, "charge")));
        Untap(game, engine);
        Pay(game, engine, "{2}{T}");
        Assert.Equal((3, 2), (Hand(game), Counters(game, engine, "charge")));
        Untap(game, engine);
        Pay(game, engine, "{2}{T}", settle: false);
        Dies(game, engine);
        Assert.Equal(5, Hand(game));
    }

    [Fact]
    public void Joven_and_Chandler_grow_by_the_mana_value_of_artifacts_that_are_lost()
    {
        var game = Open();
        var thieves = Play(game, "Joven and Chandler", "{2}{R}{R}{R}");
        Dies(game, Put(game, "Mind Stone", P1));
        Assert.Equal(2, Counters(game, thieves));
        Dies(game, Put(game, Robot, P0));
        Dies(game, Put(game, Giant, P0));
        Dies(game, Put(game, TokenOf(Thing("Clue", "", "Artifact")), P0));
        var spent = Put(game, Widget, P0, Zone.Hand);
        game.MoveToZone(spent, Zone.Graveyard);
        Settle(game);
        Assert.Equal(5, Counters(game, thieves));
    }

    [Fact]
    public void Joven_and_Chandler_borrow_an_artifact_for_a_turn()
    {
        var game = Open();
        var thieves = Put(game, "Joven and Chandler");
        var bear = Put(game, Bear, P1);
        Assert.False(Offered(game, thieves, "{R}{R}{R}"));
        var robot = Put(game, Robot, P1);
        Tap(game, robot, bear);
        Pay(game, thieves, "{R}{R}{R}{T}");
        Assert.Equal((P0, false, true), (game.State.Object(robot).Controller, Tapped(game, robot), Has(game, robot, "Haste")));
        Fight(game, [robot]);
        Assert.Equal(18, Life(game, P1));
        Next(game, P1);
        Assert.Equal((P1, false), (game.State.Object(robot).Controller, Has(game, robot, "Haste")));
    }

    [Fact]
    public void Vampire_Neonate_drains_a_life()
    {
        var game = Open();
        Pay(game, Play(game, "Vampire Neonate", "{B}"), "{2}{T}");
        Assert.Equal((21, 19), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData("Red", "Green")]
    [InlineData("Green", "Red")]
    public void Stormscape_Master_protects_from_the_color_of_your_choice(string chosen, string other)
    {
        var game = Open(new Do(says: chosen), new Do(says: other));
        var master = Play(game, "Stormscape Master", "{2}{U}{U}");
        var giant = Put(game, Giant, P1);
        Want(game, "Hill Giant");
        Pay(game, master, "{W}{W}{T}", "protection");
        Assert.True(Shielded(game, giant, chosen));
        Assert.False(Shielded(game, giant, other));
        Next(game, P1);
        Assert.False(Shielded(game, giant, chosen));
    }

    [Fact]
    public void Stormscape_Master_drains_two()
    {
        var game = Open();
        Want(game, "P1");
        Pay(game, Put(game, "Stormscape Master"), "{B}{B}{T}", "loses 2");
        Assert.Equal((22, 18), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Luxa_River_Shrine_pays_better_once_it_has_three_bricks()
    {
        var game = Open();
        var shrine = Play(game, "Luxa River Shrine", "{3}");
        for (var i = 1; i <= 3; i++)
        {
            Assert.False(Offered(game, shrine, "", "2 life"));
            Pay(game, shrine, "{1}{T}", "1 life");
            Assert.Equal((20 + i, i), (Life(game), Counters(game, shrine, "brick")));
            Untap(game, shrine);
        }
        Pay(game, shrine, "{T}", "2 life");
        Assert.Equal((25, 3), (Life(game), Counters(game, shrine, "brick")));
    }

    [Theory]
    [InlineData(false, Zone.Library, 43)]
    [InlineData(true, Zone.Exile, 42)]
    public void Elixir_of_Immortality_is_shuffled_away_with_the_graveyard(bool gone, Zone to, int library)
    {
        var game = Open();
        var elixir = Play(game, "Elixir of Immortality", "{1}");
        Put(game, "Shock", P0, Zone.Graveyard);
        Put(game, Bear, P0, Zone.Graveyard);
        Put(game, Bear, P1, Zone.Graveyard);
        Pay(game, elixir, "{2}{T}", settle: false);
        if (gone)
            game.MoveToZone(elixir, Zone.Exile);
        Settle(game);
        Assert.Equal((25, to, library, 0, 1), (Life(game), In(game, elixir), Library(game), game.P0().Graveyard.Count, game.P1().Graveyard.Count));
        Assert.Equal(P0, Assert.Single(game.Log.OfType<LibraryShuffled>()).Player);
    }

    [Fact]
    public void Elixir_of_Immortality_goes_to_its_owners_library()
    {
        var game = Open();
        var elixir = Put(game, "Elixir of Immortality", P1);
        game.Emit(new ControlChanged(elixir, P0));
        Put(game, "Shock", P0, Zone.Graveyard);
        Put(game, "Shock", P1, Zone.Graveyard);
        Pay(game, elixir, "{2}{T}");
        Assert.Equal((41, 41, 0, 1), (Library(game), Library(game, P1), game.P0().Graveyard.Count, game.P1().Graveyard.Count));
        Assert.Contains(elixir, game.P1().Library);
    }

    [Fact]
    public void Life_Matrix_gives_a_counter_to_regenerate_with()
    {
        var game = Open();
        var matrix = Play(game, "Life Matrix", "{4}");
        var bear = Put(game, Bear, P1);
        Assert.False(Offered(game, matrix, "{4}"));
        Next(game, P1, Step.Upkeep);
        Assert.False(Offered(game, matrix, "{4}"));
        Next(game, P0, Step.Upkeep);
        Pay(game, matrix, "{4}{T}");
        Assert.Equal(1, Counters(game, bear, "matrix"));
        Next(game, P1);
        Assert.False(Offered(game, bear, "", "regenerate"));
        Pay(game, bear, "", "regenerate", P1);
        Assert.Equal(0, Counters(game, bear, "matrix"));
        Assert.False(Offered(game, bear, "", "regenerate", P1));
        Destroy(game, bear);
        Assert.Equal((Zone.Battlefield, true), (In(game, bear), Tapped(game, bear)));
        Destroy(game, bear);
        Assert.Equal(Zone.Graveyard, In(game, bear));
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 1)]
    public void Joo_Dee_makes_another_of_herself_and_gives_something_up(bool widget, int left)
    {
        var game = Open();
        var joo = Play(game, "Joo Dee, One of Many", "{1}{B}");
        var artifact = widget ? Put(game, Widget, P0) : default;
        var card = Top(game, "Opt");
        OnlyAsASorcery(game, joo, "{B}");
        Want(game, "Widget");
        Pay(game, joo, "{B}{T}");
        Assert.Equal((Zone.Graveyard, left), (In(game, card), On(game, "Joo Dee, One of Many")));
        if (widget)
        {
            Assert.Equal(Zone.Graveyard, In(game, artifact));
            var copy = Assert.Single(Tokens(game)).Id;
            Assert.Equal(("2/2 Black Creature Advisor Human", false), (Looks(game, copy), Tapped(game, copy)));
            game.Emit(new SummoningSicknessCleared(P0));
            Assert.True(Offered(game, copy, "{B}"));
        }
    }

    [Theory]
    [InlineData("Shock|Lightning Bolt", 18)]
    [InlineData("Shock", 19)]
    [InlineData("", 20)]
    public void Cinder_Seer_burns_for_each_red_card_revealed(string shown, int life)
    {
        var game = Open();
        var seer = Play(game, "Cinder Seer", "{3}{R}");
        foreach (var name in new[] { "Shock", "Lightning Bolt", "Opt" })
            Put(game, name, P0, Zone.Hand);
        Want(game, "P1", shown);
        Pay(game, seer, "{2}{R}{T}");
        Assert.Equal((life, 3), (Life(game, P1), Hand(game)));
        Assert.Equal("Lightning Bolt,Shock", Offered(game));
    }

    [Theory]
    [InlineData("Giant Growth|Llanowar Elves", "4/4")]
    [InlineData("", "2/2")]
    public void Ivy_Seer_grows_a_creature_for_each_green_card_revealed(string shown, string size)
    {
        var game = Open();
        var seer = Play(game, "Ivy Seer", "{3}{G}");
        foreach (var name in new[] { "Giant Growth", "Llanowar Elves", "Opt" })
            Put(game, name, P0, Zone.Hand);
        var bear = Put(game, Bear, P1);
        Want(game, "Test Bear", shown);
        Pay(game, seer, "{2}{G}{T}");
        Assert.Equal((size, 3), (PT(game, bear), Hand(game)));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, bear));
    }

    [Theory]
    [InlineData("{1}{U}", true, Zone.Graveyard)]
    [InlineData("{1}{B}", false, Zone.Library)]
    public void Lurking_Informant_may_bury_the_top_card(string cost, bool yes, Zone to)
    {
        var game = Open(new Do(yes: yes));
        var informant = Play(game, "Lurking Informant", cost);
        var card = Top(game, "Shock", P1);
        Want(game, "P1", yes ? "Shock" : "");
        Pay(game, informant, "{2}{T}");
        Assert.Equal((to, 40), (In(game, card), Library(game)));
        if (!yes)
            Assert.Equal(card, game.P1().Library[0]);
    }

    [Fact]
    public void Orcish_Librarian_exiles_four_of_the_top_eight()
    {
        var game = Open();
        var orc = Play(game, "Orcish Librarian", "{1}{R}");
        var ninth = Top(game, "Divination");
        var eight = Enumerable.Range(0, 8).Select(_ => Top(game, "Shock")).ToList();
        Pay(game, orc, "{R}{T}");
        var exiled = eight.Where(x => In(game, x) == Zone.Exile).ToList();
        Assert.Equal((4, 45), (exiled.Count, Library(game)));
        Assert.Equal(eight.Except(exiled).ToHashSet(), game.P0().Library.Take(4).ToHashSet());
        Assert.Equal(ninth, game.P0().Library[4]);
        Assert.NotEqual(eight.Take(4), exiled);
    }

    [Fact]
    public void The_Mana_Rig_makes_a_powerstone_for_a_multicolored_spell()
    {
        var game = Open();
        Play(game, "The Mana Rig", "{3}");
        Cast(game, "Shock");
        Assert.Empty(Tokens(game));
        Put(game, Bear, P1);
        Cast(game, "Terminate", P1);
        Assert.Empty(Tokens(game));
        Put(game, Bear, P1);
        Cast(game, "Terminate");
        var stone = Assert.Single(Tokens(game)).Id;
        Assert.Equal(("Colorless Artifact Powerstone", true), (Looks(game, stone), Tapped(game, stone)));
        Assert.Equal("C", TapsFor(game, stone));
        var creature = Put(game, Creature("Drone", 1, 1, cost: "{1}"), P0, Zone.Hand);
        var artifact = Put(game, Thing("Trinket", "{1}", "Artifact"), P0, Zone.Hand);
        Assert.Equal((false, true), (Playable(game, creature, ""), Playable(game, artifact, "")));
    }

    [Theory]
    [InlineData("Opt|Shock", 2)]
    [InlineData("Shock", 1)]
    [InlineData("", 0)]
    public void The_Mana_Rig_takes_up_to_two_of_the_top_x(string taken, int hand)
    {
        var game = Open();
        var rig = Put(game, "The Mana Rig");
        var fourth = Top(game, "Divination");
        ObjectId[] three = [Top(game, "Opt"), Top(game, "Shock"), Top(game, "Murder")];
        Want(game, taken);
        Pay(game, rig, "{9}{T}", "{x}{x}{x}", x: true);
        Assert.Equal(hand, Hand(game));
        Assert.Equal(fourth, game.P0().Library[0]);
        Assert.Equal(three.Where(x => In(game, x) != Zone.Hand).ToHashSet(), game.P0().Library.TakeLast(3 - hand).ToHashSet());
        if (taken != "")
            Assert.All(taken.Split('|'), x => Assert.NotNull(game.Find(x, Zone.Hand)));
    }

    [Theory]
    [InlineData(3, 1)]
    [InlineData(0, 0)]
    public void Hired_Torturer_makes_them_lose_two_and_show_a_card(int cards, int shown)
    {
        var game = Open();
        var torturer = Play(game, "Hired Torturer", "{2}{B}");
        for (var i = 0; i < cards; i++)
            Put(game, "Shock", P1, Zone.Hand);
        Assert.True(Has(game, torturer, "Defender"));
        Pay(game, torturer, "{3}{B}{T}");
        Assert.Equal((18, 20, cards), (Life(game, P1), Life(game), Hand(game, P1)));
        Assert.Equal(shown, game.Log.OfType<Revealed>().Sum(x => x.Objects.Count));
    }

    [Fact]
    public void Thoughtcutter_Agent_takes_a_life_and_shows_the_whole_hand()
    {
        var game = Open();
        var agent = Play(game, "Thoughtcutter Agent", "{U}{B}");
        ObjectId[] hand = [Put(game, "Shock", P1, Zone.Hand), Put(game, "Opt", P1, Zone.Hand)];
        Want(game, "P1");
        Pay(game, agent, "{U}{B}{T}");
        Assert.Equal((19, 20), (Life(game, P1), Life(game)));
        Assert.Equal(hand.ToHashSet(), game.Log.OfType<Revealed>().SelectMany(x => x.Objects).ToHashSet());
    }

    [Theory]
    [InlineData("Opt", true, Zone.Hand)]
    [InlineData("Divination", false, Zone.Graveyard)]
    [InlineData("Ornithopter", true, Zone.Graveyard)]
    public void Leyline_Dowser_may_keep_a_spell_it_mills(string top, bool yes, Zone to)
    {
        var game = Open(new Do(yes: yes, few: !yes));
        var dowser = Play(game, "Leyline Dowser", "{2}");
        var buried = Put(game, "Shock", P0, Zone.Graveyard);
        var card = Top(game, top);
        Want(game, yes ? "Opt" : "");
        Pay(game, dowser, "{1}{T}", "mill");
        Assert.Equal((to, Zone.Graveyard, 40), (In(game, card), In(game, buried), Library(game)));
    }

    [Fact]
    public void Leyline_Dowser_is_untapped_by_a_legendary_creature()
    {
        var game = Open();
        var dowser = Put(game, "Leyline Dowser");
        Tap(game, dowser);
        var bear = Put(game, Bear, P0);
        Assert.False(Offered(game, dowser, "", "untap this"));
        var hound = Cast(game, Legend);
        Pay(game, dowser, "", "untap this");
        Assert.Equal((false, true, false), (Tapped(game, dowser), Tapped(game, hound), Tapped(game, bear)));
        Tap(game, dowser);
        Assert.False(Offered(game, dowser, "", "untap this"));
    }

    [Theory]
    [InlineData("Paragon")]
    [InlineData("Glorious Anthem")]
    [InlineData("")]
    public void Rick_Jones_mills_four_for_a_hero_or_an_enchantment(string taken)
    {
        var game = Open(new Do(yes: taken != ""));
        var rick = Play(game, "Rick Jones, Destined Sidekick", "{G}");
        var old = Put(game, Creature("Old Hero", 1, 1, "Hero"), P0, Zone.Graveyard);
        foreach (var card in new[] { Hero, Named("Glorious Anthem"), Named("Shock"), Bear })
            Top(game, card);
        Want(game, taken);
        Pay(game, rick, "{3}{T}");
        Assert.Equal((taken == "" ? 0 : 1, 40, Zone.Graveyard), (Hand(game), Library(game), In(game, old)));
        if (taken != "")
            Assert.NotNull(game.Find(taken, Zone.Hand));
        if (taken != "")
            Assert.Equal("Glorious Anthem,Paragon", Offered(game));
    }

    [Theory]
    [InlineData(true, "Llanowar Elves", 1, Zone.Graveyard)]
    [InlineData(true, "Serra Angel", 1, Zone.Graveyard)]
    [InlineData(false, "Serra Angel", 0, Zone.Battlefield)]
    public void Eden_is_given_up_for_another_permanent_card(bool yes, string taken, int hand, Zone eden)
    {
        var game = Open(new Do(yes: yes));
        var land = PlayLand(game, "Eden, Seat of the Sanctum");
        Assert.Equal("C", TapsFor(game, land));
        Put(game, "Serra Angel", P0, Zone.Graveyard);
        Top(game, "Shock");
        Top(game, "Llanowar Elves");
        Want(game, taken);
        Pay(game, land, "{5}{T}", "mill");
        Assert.Equal((hand, 40, eden), (Hand(game), Library(game), In(game, land)));
        if (yes)
            Assert.NotNull(game.Find(taken, Zone.Hand));
    }

    [Fact]
    public void Eden_doesnt_return_itself_or_a_spell()
    {
        var game = Open();
        var land = Put(game, "Eden, Seat of the Sanctum");
        Top(game, "Shock");
        Top(game, "Opt");
        Pay(game, land, "{5}{T}", "mill");
        Assert.Equal((0, Zone.Graveyard), (Hand(game), In(game, land)));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Soldevi_Heretic_prevents_two_and_they_may_draw(bool draws, int hand)
    {
        var game = Open(theirs: new Do(yes: draws));
        var heretic = Play(game, "Soldevi Heretic", "{2}{U}");
        var giant = Put(game, Giant, P0);
        Want(game, "Hill Giant", "P1");
        Pay(game, heretic, "{W}{T}");
        Assert.Equal((hand, 0), (Hand(game, P1), Hand(game)));
        var foe = Put(game, Bear, P1);
        Hit(game, foe, giant, 1);
        Assert.Equal(0, game.State.Object(giant).Damage);
        Hit(game, foe, giant, 2);
        Assert.Equal(1, game.State.Object(giant).Damage);
    }

    [Fact]
    public void Sarevoks_Tome_takes_the_initiative_and_makes_two_mana_with_it()
    {
        var game = Open();
        var tome = Play(game, "Sarevok's Tome", "{4}");
        Assert.Equal((P0, 1), (game.State.Initiative, game.P0().DungeonRoom));
        Assert.Equal("C", TapsFor(game, tome));
        Assert.Equal((0, 2), (Makes(game, tome, Color.White), Makes(game, tome)));
        game.Emit(new TookInitiative(P1));
        Assert.Equal(1, Makes(game, tome));
    }

    /// <summary>What it adds to an empty pool when tapped for mana: of that color, or in all.</summary>
    static int Makes(Game game, ObjectId source, Color? color = null)
    {
        Untap(game, source);
        game.TapsForManaByHand = [P0];
        Pool(game, "");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<TapForMana>().First(x => x.Source == source), P0);
        game.TapsForManaByHand = [];
        return color is { } only ? game.P0().Pool.Of(only) : game.P0().Pool.Total;
    }

    [Theory]
    [InlineData(true, 2, Zone.Graveyard)]
    [InlineData(false, 0, Zone.Exile)]
    public void Sarevoks_Tome_casts_a_spell_from_the_library_after_a_dungeon(bool yes, int hand, Zone to)
    {
        var game = Open(new Do(yes: yes));
        var tome = Enter(game, "Sarevok's Tome");
        foreach (var land in game.P0().Hand)
            game.MoveToZone(land, Zone.Library);
        var fourth = Top(game, "Shock");
        var spell = Top(game, "Divination");
        ObjectId[] lands = [Top(game, "Forest"), Top(game, "Island")];
        Assert.False(Offered(game, tome, "{3}", "exile"));
        game.Emit(new DungeonCompleted(P0, "Undercity"));
        Pay(game, tome, "{3}{T}", "exile");
        Assert.Equal((hand, to, "Exile,Exile"), (Hand(game), In(game, spell), Zones(game, lands)));
        Assert.Equal(yes ? Zone.Hand : Zone.Library, In(game, fourth));
    }

    [Theory]
    [InlineData("Ornate Kanzashi", "{5}", "Shock", "{R}", 0)]
    [InlineData("Ornate Kanzashi", "{5}", "Mountain", "", 0)]
    [InlineData("Knacksaw Clique", "{3}{U}", "Shock", "{R}", 1)]
    [InlineData("Knacksaw Clique", "{3}{U}", "Mountain", "", 1)]
    public void The_top_card_of_their_library_may_be_played_this_turn(string name, string cost, string top, string mana, int untaps)
    {
        var game = Open();
        var it = Play(game, name, cost);
        ObjectId[] cards = [Top(game, top, P1), Top(game, top, P1)];
        if (untaps == 1)
        {
            Assert.True(Has(game, it, "Flying"));
            PayQ(game, it, "{1}{U}");
            PayQ(game, it, "{1}{U}");
        }
        else
        {
            Pay(game, it, "{2}{T}");
            Untap(game, it);
            Pay(game, it, "{2}{T}");
        }
        Assert.Equal("Exile,Exile", Zones(game, cards));
        Assert.False(Playable(game, cards[0], mana, P1));
        Assert.Equal(mana == "", Playable(game, cards[0], ""));
        Want(game, "P1");
        PlayFor(game, cards[0], mana);
        if (mana == "")
            Assert.Equal((Zone.Battlefield, P0), (In(game, cards[0]), game.State.Object(cards[0]).Controller));
        else
            Assert.Equal((Zone.Graveyard, 18), (In(game, cards[0]), Life(game, P1)));
        Next(game, P1);
        Next(game, P0);
        Assert.False(Playable(game, cards[1], mana));
    }

    [Theory]
    [InlineData("Blinking Spirit", "")]
    [InlineData("Cerulean Sphinx", "{U}")]
    public void What_has_died_in_response_isnt_fetched_from_the_graveyard(string name, string mana)
    {
        var game = Open();
        var it = Put(game, name);
        Pay(game, it, mana, settle: false);
        Dies(game, it);
        Assert.Equal(Zone.Graveyard, In(game, it));
        var other = Put(game, name);
        Pay(game, other, mana);
        Assert.Equal(name == "Blinking Spirit" ? Zone.Hand : Zone.Library, In(game, other));
    }

    [Theory]
    [InlineData(false, Zone.Library)]
    [InlineData(true, Zone.Graveyard)]
    public void Floodpits_Drowner_is_shuffled_away_with_its_prey(bool dies, Zone to)
    {
        var game = Open();
        var drowner = Put(game, "Floodpits Drowner");
        var giant = Put(game, Giant, P1);
        Count(game, giant, "stun", 1);
        Pay(game, drowner, "{1}{U}{T}", settle: false);
        if (dies)
            game.MoveToZone(drowner, Zone.Graveyard);
        Settle(game);
        Assert.Equal((to, Zone.Library), (In(game, drowner), In(game, giant)));
    }

    // ---- {T}: something happens to a permanent -----------------------------------------------------------------------------

    [Theory]
    [InlineData(false, true, true)]
    [InlineData(true, true, false)]
    [InlineData(true, false, true)]
    [InlineData(false, false, false)]
    public void Vedalken_Anatomist_shrinks_a_creature_and_may_turn_it(bool tapped, bool yes, bool after)
    {
        var game = Open(new Do(yes: yes, says: tapped ? "untap" : null));
        var anatomist = Play(game, "Vedalken Anatomist", "{2}{U}");
        var giant = Put(game, Giant, P1);
        if (tapped)
            Tap(game, giant);
        Want(game, "Hill Giant");
        Pay(game, anatomist, "{2}{U}{T}");
        Assert.Equal((1, after), (Counters(game, giant, "-1/-1"), Tapped(game, giant)));
    }

    [Fact]
    public void Ebony_Horse_takes_an_attacker_out_of_harm()
    {
        var game = Open();
        var horse = Play(game, "Ebony Horse", "{3}");
        var bear = Put(game, Bear, P0);
        var other = Put(game, Creature("Other Bear"), P0);
        var giant = Put(game, Giant, P1);
        Assert.False(Offered(game, horse, "{2}"));
        ObjectId[] attackers = [bear, other];
        (ObjectId, ObjectId)[] blocks = [(giant, bear)];
        Combat(game, Step.BeginCombat, attackers, blocks);
        Combat(game, Step.DeclareAttackers, attackers, blocks);
        Combat(game, Step.DeclareBlockers, attackers, blocks);
        Want(game, "Test Bear");
        Pay(game, horse, "{2}{T}");
        Assert.Equal((false, true), (Tapped(game, bear), Tapped(game, other)));
        Combat(game, Step.CombatDamage, attackers, blocks);
        Assert.Equal((0, 0, Zone.Battlefield, 18), (game.State.Object(bear).Damage, game.State.Object(giant).Damage, In(game, bear), Life(game, P1)));
    }

    [Fact]
    public void Patriot_shields_another_creature()
    {
        var game = Open();
        var patriot = Play(game, "Patriot, Shield Wielder", "{1}{W}");
        Put(game, Giant, P1);
        Assert.False(Offered(game, patriot, "{2}"));
        var bear = Put(game, Bear, P0);
        Pay(game, patriot, "{2}{T}");
        Assert.Equal(("4/2", true), (PT(game, bear), Has(game, bear, "Hexproof")));
        Next(game, P1);
        Assert.Equal(("2/2", false), (PT(game, bear), Has(game, bear, "Hexproof")));
    }

    [Fact]
    public void Swarm_Guildmage_makes_your_creatures_menacing_for_a_turn()
    {
        var game = Open();
        var mage = Play(game, "Swarm Guildmage", "{B}{G}");
        var bear = Put(game, Bear, P0);
        ObjectId[] foes = [Put(game, Giant, P1), Put(game, Giant, P1)];
        Pay(game, mage, "{4}{B}{T}", "menace");
        Assert.Equal(("3/2", "3/2", "3/3"), (PT(game, bear), PT(game, mage), PT(game, foes[0])));
        Assert.False(Has(game, foes[0], "Menace"));
        Fight(game, [bear], (foes[0], bear));
        Assert.Equal(17, Life(game, P1));
        Next(game, P1);
        Assert.Equal(("2/2", false), (PT(game, bear), Has(game, bear, "Menace")));
        Next(game, P0);
        Untap(game, mage);
        Pay(game, mage, "{1}{G}{T}", "gain 2 life");
        Assert.Equal(22, Life(game));
    }

    [Fact]
    public void Inside_Source_sends_the_detective_out()
    {
        var game = Open();
        var source = Play(game, "Inside Source", "{2}{W}");
        var detective = Assert.Single(Tokens(game)).Id;
        Assert.Equal("2/2 White Blue Creature Detective", Looks(game, detective));
        Put(game, Bear, P0);
        Put(game, Creature("Their Sleuth", type: "Detective"), P1);
        OnlyAsASorcery(game, source, "{3}");
        Pay(game, source, "{3}{T}");
        Assert.Equal("4/2", PT(game, detective));
        Fight(game, [detective]);
        Assert.Equal((16, false), (Life(game, P1), Tapped(game, detective)));
        Next(game, P1);
        Assert.Equal(("2/2", false), (PT(game, detective), Has(game, detective, "Vigilance")));
    }

    [Fact]
    public void Wose_Pathfinder_adds_mana_or_makes_another_creature_big()
    {
        var game = Open();
        var wose = Play(game, "Wose Pathfinder", "{1}{G}");
        Assert.Equal("BGRUW", TapsFor(game, wose));
        Assert.False(Offered(game, wose, "{6}{G}", "+3/+3"));
        var bear = Put(game, Bear, P0);
        var giant = Put(game, Giant, P1);
        Want(game, "Test Bear");
        Pay(game, wose, "{6}{G}{T}", "+3/+3");
        Fight(game, [bear], (giant, bear));
        Assert.Equal((18, "5/5"), (Life(game, P1), PT(game, bear)));
        Next(game, P1);
        Assert.Equal(("2/2", false), (PT(game, bear), Has(game, bear, "Trample")));
    }

    [Fact]
    public void Kessig_Wolf_Run_gives_power_for_mana()
    {
        var game = Open();
        var run = PlayLand(game, "Kessig Wolf Run");
        var bear = Put(game, Bear, P0);
        var giant = Put(game, Giant, P1);
        Assert.Equal("C", TapsFor(game, run));
        Assert.False(Offered(game, run, "{4}{R}", "gets"));
        Want(game, "Test Bear");
        Pay(game, run, "{4}{R}{G}{T}", "gets", x: true);
        Assert.Equal("6/2", PT(game, bear));
        Fight(game, [bear], (giant, bear));
        Assert.Equal(17, Life(game, P1));
    }

    [Fact]
    public void Kessig_Wolf_Runs_gift_ends_with_the_turn_and_x_may_be_zero()
    {
        var game = Open();
        var run = Put(game, "Kessig Wolf Run");
        var bear = Put(game, Bear, P0);
        Pay(game, run, "{R}{G}{T}", "gets");
        Assert.Equal(("2/2", true), (PT(game, bear), Has(game, bear, "Trample")));
        Next(game, P1);
        Assert.False(Has(game, bear, "Trample"));
    }

    [Fact]
    public void Sandstorm_Salvager_builds_up_its_tokens()
    {
        var game = Open();
        var salvager = Play(game, "Sandstorm Salvager", "{2}{G}");
        var golem = Assert.Single(Tokens(game)).Id;
        Assert.Equal("3/3 Colorless Artifact Creature Golem", Looks(game, golem));
        var second = Put(game, TokenOf(Creature("Saproling", 1, 1)), P0);
        var trinket = Put(game, TokenOf(Widget), P0);
        var theirs = Put(game, TokenOf(Creature("Saproling", 1, 1)), P1);
        var bear = Put(game, Bear, P0);
        Pay(game, salvager, "{2}{T}");
        Assert.Equal("4/4,2/2,1/1,2/2", string.Join(",", new[] { golem, second, theirs, bear }.Select(x => PT(game, x))));
        Assert.Equal((0, true, true, false, false), (Counters(game, trinket), Has(game, golem, "Trample"), Has(game, second, "Trample"), Has(game, theirs, "Trample"), Has(game, bear, "Trample")));
        Next(game, P1);
        Assert.Equal(("4/4", false), (PT(game, golem), Has(game, golem, "Trample")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Everglove_Courier_keeps_an_elf_strong_while_it_stays_tapped(bool stays)
    {
        var game = Open();
        var courier = Play(game, "Everglove Courier", "{2}{G}");
        Put(game, Bear, P0);
        var elf = Put(game, Creature("Elf Scout", 1, 1, "Elf"), P0);
        Want(game, "Elf Scout");
        Pay(game, courier, "{2}{G}{T}");
        Assert.Equal("Elf Scout,Everglove Courier", Offered(game));
        Assert.Equal(("3/3", true), (PT(game, elf), Has(game, elf, "Trample")));
        Wake(game, P1);
        Assert.True(Tapped(game, courier));
        Say(game, new Do(no: stays ? "Untap" : null));
        Wake(game, P0);
        Assert.Equal((stays, stays ? "3/3" : "1/1", stays), (Tapped(game, courier), PT(game, elf), Has(game, elf, "Trample")));
    }

    static void WantOf(Game game, PlayerId who, params string[] wishes) => Of(game, who).Left = [.. wishes];

    /// <summary>Answers each choice among options with the next of these still offered, then with the option that is no color ("no more"), then with the first.</summary>
    static void Choose(Game game, params string[] options)
    {
        var left = options.ToList();
        Of(game).Among = one =>
        {
            foreach (var wish in left)
                if (one.Options.FindIndex(x => x.Equals(wish, StringComparison.OrdinalIgnoreCase)) is var at and >= 0)
                {
                    left.Remove(wish);
                    return at;
                }
            return Math.Max(0, one.Options.FindIndex(x => Colors.OfName(x) is null));
        };
    }

    static void ToBlocks(Game game, ObjectId[] attackers, params (ObjectId, ObjectId)[] blocks)
    {
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers })
            Combat(game, step, attackers, blocks);
    }

    static void ToDamage(Game game, ObjectId[] attackers, params (ObjectId, ObjectId)[] blocks)
    {
        foreach (var step in new[] { Step.CombatDamage, Step.EndCombat })
            Combat(game, step, attackers, blocks);
        game.Emit(new CombatEnded());
    }

    /// <summary>Which of these block the attacker when all of them would like to; the combat ends before damage.</summary>
    static ObjectId[] Blockers(Game game, ObjectId attacker, params ObjectId[] blockers)
    {
        ToBlocks(game, [attacker], [.. blockers.Select(x => (x, attacker))]);
        Assert.True(game.State.Object(attacker).Attacking);
        ObjectId[] blocked = [.. blockers.Where(x => game.State.Object(x).Blocking == attacker)];
        game.Emit(new CombatEnded());
        Untap(game, attacker);
        game.Emit(new StepBegan(Step.Main1, game.State.ActivePlayer));
        return blocked;
    }

    static string Name(Game game, ObjectId id) => game.State.Object(id).Card.Name;

    static ObjectId? Wearer(Game game, ObjectId id) => game.State.Object(id).AttachedTo;

    static CardDefinition Kind(string kind) => kind switch
    {
        "Small" => Bear,
        "Big" => Giant,
        "Wall" => Named("Wall of Swords"),
        "Haste" => Named("Raging Goblin"),
        "Flyer" => Named("Serra Angel"),
        "Human" => Creature("Villager", 1, 1, "Human", "{W}"),
        "Cheap" => Creature("Cheap One", 5, 5, cost: "{G}"),
        "Strong" => Creature("Strong One", 4, 1, cost: "{4}"),
        _ => Creature(kind + " One", 2, 2, kind),
    };

    [Fact]
    public void Sensei_Golden_Tail_trains_a_samurai_for_good()
    {
        var game = Open();
        var sensei = Play(game, "Sensei Golden-Tail", "{1}{W}");
        var bear = Put(game, Bear, P0);
        var giant = Put(game, Giant, P1);
        ToBlocks(game, [sensei], (giant, sensei));
        Assert.Equal("3/2", PT(game, sensei));
        game.Emit(new CombatEnded());
        Untap(game, sensei);
        OnlyAsASorcery(game, sensei, "{1}{W}");
        Want(game, "Test Bear");
        Pay(game, sensei, "{1}{W}{T}");
        Assert.Equal((1, "2/2 Green Creature Bear Samurai"), (Counters(game, bear, "training"), Looks(game, bear)));
        Next(game, P1);
        Next(game, P0);
        ToBlocks(game, [bear], (giant, bear));
        Assert.Equal("3/3", PT(game, bear));
        game.Emit(new CombatEnded());
        Untap(game, bear);
        Next(game, P1);
        ToBlocks(game, [giant], (bear, giant));
        Assert.Equal(("3/3", true), (PT(game, bear), Now(game, bear).Subtypes.Contains("Samurai")));
    }

    [Fact]
    public void Anthroplasm_is_made_anew_with_x_counters()
    {
        var game = Open();
        var plasm = Play(game, "Anthroplasm", "{2}{U}{U}");
        Assert.Equal((2, "2/2"), (Counters(game, plasm), PT(game, plasm)));
        Count(game, plasm, "+1/+1", 1);
        Pay(game, plasm, "{5}{T}", x: true);
        Assert.Equal("5/5", PT(game, plasm));
        Untap(game, plasm);
        Pay(game, plasm, "{T}");
        Assert.Equal(Zone.Graveyard, In(game, plasm));
    }

    [Theory]
    [InlineData("Llanowar Elves", 2)]
    [InlineData("Serra Angel", 1)]
    public void Assembly_Hall_finds_another_of_the_creature_shown(string found, int hand)
    {
        var game = Open();
        var hall = Play(game, "Assembly Hall", "{5}");
        Put(game, "Shock", P0, Zone.Hand);
        Put(game, "Shock", P0, Zone.Library);
        Put(game, "Llanowar Elves", P0, Zone.Hand);
        var card = Put(game, found, P0, Zone.Library);
        Pay(game, hall, "{4}{T}");
        Assert.Equal((hand + 1, hand == 2 ? Zone.Hand : Zone.Library), (Hand(game), In(game, card)));
        Assert.Contains(game.Log.OfType<LibraryShuffled>(), x => x.Player == P0);
    }

    [Theory]
    [InlineData("Opt|Divination", "{2}", true, 2)]
    [InlineData("Opt|Divination", "{2}", false, 0)]
    [InlineData("Opt|Divination", "{1}", true, 0)]
    [InlineData("Opt", "{1}", true, 2)]
    [InlineData("", "", true, 2)]
    public void Brine_Seer_counters_unless_its_controller_pays_for_the_blue_cards(string shown, string mana, bool pays, int drawn)
    {
        var game = Open(theirs: new Do(yes: pays));
        var seer = Play(game, "Brine Seer", "{3}{U}");
        foreach (var name in new[] { "Opt", "Divination", "Shock" })
            Put(game, name, P0, Zone.Hand);
        Next(game, P1);
        Cast(game, "Divination", P1, settle: false);
        Want(game, "Divination", shown);
        Pay(game, seer, "{2}{U}{T}", settle: false);
        Pool(game, mana, P1);
        Settle(game);
        Assert.Equal(drawn, Hand(game, P1));
        if (drawn > 0)
            Assert.Equal(0, game.P1().Pool.Total);
    }

    [Fact]
    public void Madblind_Mountain_shuffles_with_two_red_permanents()
    {
        var game = Open();
        var mountain = PlayLand(game, "Madblind Mountain");
        Assert.True(Tapped(game, mountain));
        Assert.Equal("R", TapsFor(game, mountain));
        Put(game, Giant, P0);
        Put(game, Giant, P1);
        Assert.False(Offered(game, mountain, "{R}"));
        Put(game, Giant, P0);
        var top = Top(game, "Shock");
        var before = game.P0().Library;
        Pay(game, mountain, "{R}{T}");
        Assert.NotEqual(before, game.P0().Library);
        Assert.Equal(before.ToHashSet(), game.P0().Library.ToHashSet());
        Assert.Contains(top, game.P0().Library);
    }

    [Theory]
    [InlineData(false, 41, 40)]
    [InlineData(true, 40, 41)]
    public void Rishadan_Pawnshop_shuffles_a_card_into_its_owners_library(bool stolen, int mine, int theirs)
    {
        var game = Open();
        var shop = Play(game, "Rishadan Pawnshop", "{2}");
        Put(game, TokenOf(Bear), P0);
        Put(game, Giant, P1);
        var bear = Put(game, Bear, stolen ? P1 : P0);
        if (stolen)
            game.Emit(new ControlChanged(bear, P0));
        Want(game, "Test Bear");
        Pay(game, shop, "{2}{T}");
        Assert.Equal("Rishadan Pawnshop,Test Bear", Offered(game));
        Assert.Equal((Zone.Library, mine, theirs, 1), (In(game, bear), Library(game), Library(game, P1), Tokens(game).Count));
    }

    [Theory]
    [InlineData("{5}{T}", 2)]
    [InlineData("{3}{T}", 1)]
    public void Floodwater_Dam_taps_x_lands(string mana, int x)
    {
        var game = Open();
        var dam = Play(game, "Floodwater Dam", "{3}");
        ObjectId[] lands = [.. Enumerable.Range(0, 3).Select(_ => Put(game, "Plains", P1))];
        var bear = Put(game, Bear, P1);
        Pay(game, dam, mana, x: true);
        Assert.Equal((x, false), (lands.Count(y => Tapped(game, y)), Tapped(game, bear)));
    }

    [Theory]
    [InlineData("Avacynian Priest", "{1}{W}", "{1}{T}", "Human", "Small")]
    [InlineData("Law-Rune Enforcer", "{W}", "{1}{T}", "Cheap", "Small")]
    [InlineData("Syndicate Guildmage", "{W}{B}", "{1}{W}{T}", "Big", "Strong")]
    [InlineData("Dromoka Dunecaster", "{W}", "{1}{W}{T}", "Flyer", "Big")]
    public void A_creature_of_the_kind_is_tapped(string name, string cost, string mana, string not, string fits)
    {
        var game = Open();
        var it = Play(game, name, cost);
        var wrong = Put(game, Kind(not), P1);
        var right = Put(game, Kind(fits), P1);
        Put(game, Creature("Another", 4, 4), P1);
        Want(game, Name(game, right));
        Pay(game, it, mana, "tap target");
        Assert.Equal((true, false), (Tapped(game, right), Tapped(game, wrong)));
        Assert.Contains(Name(game, right), Offered(game));
        Assert.DoesNotContain(Name(game, wrong), Offered(game));
    }

    [Fact]
    public void Syndicate_Guildmage_deals_two_to_the_opponent()
    {
        var game = Open();
        Want(game, "P1");
        Pay(game, Put(game, "Syndicate Guildmage"), "{4}{B}{T}", "2 damage");
        Assert.Equal((18, 20), (Life(game, P1), Life(game)));
    }

    [Theory]
    [InlineData("{1}", true, Zone.Battlefield)]
    [InlineData("{1}", false, Zone.Hand)]
    [InlineData("", true, Zone.Hand)]
    public void Erratic_Portal_returns_a_creature_unless_a_mana_is_paid(string mana, bool pays, Zone to)
    {
        var game = Open(theirs: new Do(yes: pays));
        var portal = Play(game, "Erratic Portal", "{4}");
        var bear = Put(game, Bear, P1);
        Pay(game, portal, "{1}{T}", settle: false);
        Pool(game, mana, P1);
        Pool(game, "{1}");
        Settle(game);
        Assert.Equal((to, 1), (In(game, bear), game.P0().Pool.Total));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Scarwood_Bandits_hold_an_artifact_unless_two_is_paid(bool pays)
    {
        var game = Open(theirs: new Do(yes: pays));
        var bandits = Play(game, "Scarwood Bandits", "{2}{G}{G}");
        var widget = Put(game, Widget, P1);
        Pay(game, bandits, "{2}{G}{T}", settle: false);
        Pool(game, "{2}", P1);
        Settle(game);
        Assert.Equal(pays ? P1 : P0, game.State.Object(widget).Controller);
        Next(game, P1);
        Next(game, P0);
        Assert.Equal(pays ? P1 : P0, game.State.Object(widget).Controller);
        Untap(game, bandits);
        var foe = Put(game, Bear, P1);
        Assert.Equal([foe], Blockers(game, bandits, foe));
        Put(game, "Forest", P1);
        Assert.Empty(Blockers(game, bandits, foe));
        Dies(game, bandits);
        Assert.Equal(P1, game.State.Object(widget).Controller);
    }

    [Theory]
    [InlineData("{2}{T}", 2)]
    [InlineData("{1}{T}", 1)]
    public void Synod_Artificer_taps_or_untaps_x_artifacts(string mana, int x)
    {
        var game = Open();
        var artificer = Play(game, "Synod Artificer", "{2}{U}");
        ObjectId[] widgets = [.. Enumerable.Range(0, 3).Select(i => Put(game, Widget, i == 0 ? P0 : P1))];
        var robot = Put(game, Robot, P1);
        Pay(game, artificer, mana, "{t}: tap x", x: true);
        Assert.Equal((x, false), (widgets.Count(y => Tapped(game, y)), Tapped(game, robot)));
        Assert.DoesNotContain("Robot", Offered(game));
        Tap(game, [.. widgets, robot]);
        Untap(game, artificer);
        Pay(game, artificer, mana, "untap x", x: true);
        Assert.Equal((x, true), (widgets.Count(y => !Tapped(game, y)), Tapped(game, robot)));
    }

    [Fact]
    public void Myr_Galvanizer_strengthens_and_untaps_the_other_myr()
    {
        var game = Open();
        var galvanizer = Play(game, "Myr Galvanizer", "{3}");
        var myr = Put(game, Kind("Myr"), P0);
        var second = Put(game, Kind("Myr"), P0);
        var bear = Put(game, Bear, P0);
        var theirs = Put(game, Kind("Myr"), P1);
        Assert.Equal("2/2,3/3,2/2,2/2", string.Join(",", new[] { galvanizer, myr, bear, theirs }.Select(x => PT(game, x))));
        Tap(game, myr, second, bear, theirs);
        Pay(game, galvanizer, "{1}{T}");
        Assert.Equal((false, false, true, true, true), (Tapped(game, myr), Tapped(game, second), Tapped(game, bear), Tapped(game, theirs), Tapped(game, galvanizer)));
    }

    [Fact]
    public void Saryth_guards_the_untapped_and_arms_the_tapped()
    {
        var game = Open();
        var saryth = Play(game, "Saryth, the Viper's Fang", "{2}{G}{G}");
        Assert.False(Offered(game, saryth, "{1}"));
        var bear = Put(game, Bear, P0);
        var land = Put(game, "Forest");
        var theirs = Put(game, Giant, P1);
        Tap(game, land);
        Assert.Equal((true, false, false, false), (Has(game, bear, "Hexproof"), Has(game, bear, "Deathtouch"), Has(game, saryth, "Hexproof"), Has(game, theirs, "Hexproof")));
        Tap(game, bear);
        Assert.Equal((false, true, false), (Has(game, bear, "Hexproof"), Has(game, bear, "Deathtouch"), Has(game, land, "Deathtouch")));
        Want(game, "Forest");
        Pay(game, saryth, "{1}{T}");
        Assert.Equal("Forest,Test Bear", Offered(game));
        Assert.Equal((false, true, false), (Tapped(game, land), Tapped(game, bear), Has(game, saryth, "Deathtouch")));
    }

    [Fact]
    public void Patriars_Seal_makes_mana_or_untaps_a_legend()
    {
        var game = Open();
        var seal = Play(game, "Patriar's Seal", "{3}");
        Assert.Equal("BGRUW", TapsFor(game, seal));
        var bear = Put(game, Bear, P0);
        Put(game, Legend, P1);
        Tap(game, bear);
        Assert.False(Offered(game, seal, "{1}", "untap"));
        var hound = Put(game, Legend, P0);
        Tap(game, hound);
        Pay(game, seal, "{1}{T}", "untap");
        Assert.Equal((false, true), (Tapped(game, hound), Tapped(game, bear)));
    }

    // ---- {Q} ------------------------------------------------------------------------------------------------------------------

    [Fact]
    public void Pili_Pala_untaps_for_mana_of_any_color()
    {
        var game = Open();
        var pala = Play(game, "Pili-Pala", "{2}");
        Assert.True(Has(game, pala, "Flying"));
        foreach (var color in Colors.All)
        {
            Say(game, new Do(says: color.ToString()));
            PayAtOnce(game, pala, color);
        }
    }

    /// <summary>{2}, {Q}: the mana is there without the ability having been on the stack.</summary>
    static void PayAtOnce(Game game, ObjectId source, Color color)
    {
        game.TapsForManaByHand = [P0];
        game.Emit(new Untapped(source));
        Assert.Null(Making(game, source, "{2}"));
        game.Emit(new Tapped(source));
        Assert.Null(Making(game, source, "{1}"));
        game.Take(Making(game, source, "{2}", color), P0);
        game.TapsForManaByHand = [];
        Assert.Empty(game.State.Stack);
        Assert.Equal((1, 1, false), (game.P0().Pool.Total, game.P0().Pool.Of(color), Tapped(game, source)));
    }

    static LegalAction Making(Game game, ObjectId source, string mana, Color? color = null)
    {
        Pool(game, mana);
        game.Emit(new PriorityGiven(P0));
        var actions = game.LegalActions(P0);
        return actions.OfType<TapForMana>().FirstOrDefault(x => x.Source == source && (color is null || x.Color == color)) ?? (LegalAction)actions.OfType<ActivateAbility>().FirstOrDefault(x => x.Source == source);
    }

    [Fact]
    public void Order_of_Whiteclay_brings_back_a_small_creature()
    {
        var game = Open();
        var order = Play(game, "Order of Whiteclay", "{1}{W}{W}");
        Put(game, Giant, P0, Zone.Graveyard);
        Put(game, Widget, P0, Zone.Graveyard);
        Put(game, Bear, P1, Zone.Graveyard);
        Tap(game, order);
        Assert.False(Offered(game, order, "{1}{W}{W}"));
        var card = Put(game, Creature("Threefold", 3, 3, cost: "{2}{G}"), P0, Zone.Graveyard);
        PayQ(game, order, "{1}{W}{W}");
        Assert.Equal((Zone.Battlefield, P0, false), (In(game, card), game.State.Object(card).Controller, Tapped(game, card)));
    }

    [Fact]
    public void Patrol_Signaler_calls_a_soldier()
    {
        var game = Open();
        PayQ(game, Play(game, "Patrol Signaler", "{1}{W}"), "{1}{W}");
        Assert.Equal("1/1 White Creature Kithkin Soldier", Looks(game, Assert.Single(Tokens(game)).Id));
    }

    [Fact]
    public void Hateflayer_deals_its_power_as_counters_to_a_creature()
    {
        var game = Open();
        var hate = Play(game, "Hateflayer", "{5}{R}{R}");
        var wall = Put(game, Creature("Colossus", 8, 8), P1);
        Count(game, hate, "+1/+1", 1);
        Want(game, "Colossus");
        PayQ(game, hate, "{2}{R}");
        Assert.Equal((6, 0, "2/2"), (Counters(game, wall, "-1/-1"), game.State.Object(wall).Damage, PT(game, wall)));
        Want(game, "P1");
        PayQ(game, hate, "{2}{R}");
        Assert.Equal(14, Life(game, P1));
    }

    [Theory]
    [InlineData("{1}{G}{U}", "{2}{G}")]
    [InlineData("{1}{U}{U}", "{2}{U}")]
    public void Gilder_Bairn_doubles_every_kind_of_counter(string cost, string mana)
    {
        var game = Open();
        var bairn = Play(game, "Gilder Bairn", cost);
        var robot = Put(game, Robot, P1);
        Count(game, robot, "charge", 2);
        Count(game, robot, "+1/+1", 3);
        Count(game, bairn, "+1/+1", 1);
        Want(game, "Robot");
        PayQ(game, bairn, mana);
        Assert.Equal((4, 6, 1), (Counters(game, robot, "charge"), Counters(game, robot), Counters(game, bairn)));
    }

    [Fact]
    public void Leech_Bonder_moves_its_counters_to_others()
    {
        var game = Open();
        var bonder = Play(game, "Leech Bonder", "{2}{U}");
        Assert.Equal(("1/1", 2), (PT(game, bonder), Counters(game, bonder, "-1/-1")));
        var bear = Put(game, Bear, P1);
        Want(game, "Leech Bonder", "Test Bear");
        PayQ(game, bonder, "{U}");
        Assert.Equal(("2/2", "1/1"), (PT(game, bonder), PT(game, bear)));
        Assert.DoesNotContain("Leech Bonder", Offered(game));
    }

    [Theory]
    [InlineData("charge", false, 0, 1)]
    [InlineData("+1/+1", false, 1, 0)]
    [InlineData("charge", true, 0, 0)]
    public void Leech_Bonder_moves_any_counter_unless_a_target_is_gone(string kind, bool gone, int plus, int charge)
    {
        var game = Open(new Do(number: kind == "charge" ? 0 : null));
        var bonder = Put(game, "Leech Bonder");
        var giant = Put(game, Giant, P1);
        var bear = Put(game, Bear, P0);
        Count(game, giant, "charge", 1);
        Count(game, giant, "+1/+1", 1);
        Want(game, "Hill Giant", "Test Bear");
        PayQ(game, bonder, "{U}", settle: false);
        if (gone)
            game.MoveToZone(bear, Zone.Hand);
        Settle(game);
        Assert.Equal((plus, charge), (Counters(game, bear), Counters(game, bear, "charge")));
        Assert.Equal((1 - plus, 1 - charge), (Counters(game, giant), Counters(game, giant, "charge")));
    }

    [Fact]
    public void Merrow_Wavebreakers_fly_for_a_turn()
    {
        var game = Open();
        var merrow = Play(game, "Merrow Wavebreakers", "{4}{U}");
        Assert.False(Has(game, merrow, "Flying"));
        PayQ(game, merrow, "{1}{U}");
        Assert.Empty(Blockers(game, merrow, Put(game, Bear, P1)));
        Next(game, P1);
        Assert.False(Has(game, merrow, "Flying"));
    }

    [Fact]
    public void Pale_Wayfarer_has_the_creatures_controller_choose_the_color()
    {
        var game = Open(new Do(says: "Green"), new Do(says: "Red"));
        var spirit = Play(game, "Pale Wayfarer", "{5}{W}{W}");
        var giant = Put(game, Giant, P1);
        Want(game, "Hill Giant");
        PayQ(game, spirit, "{2}{W}{W}");
        Assert.Equal((true, false), (Shielded(game, giant, "Red"), Shielded(game, giant, "Green")));
        Next(game, P1);
        Assert.False(Shielded(game, giant, "Red"));
    }

    [Theory]
    [InlineData("{3}{U}", "{1}{B}")]
    [InlineData("{3}{B}", "{1}{U}")]
    public void Merrow_Grimeblotter_takes_two_power(string cost, string mana)
    {
        var game = Open();
        var merrow = Play(game, "Merrow Grimeblotter", cost);
        var giant = Put(game, Giant, P1);
        Want(game, "Hill Giant");
        PayQ(game, merrow, mana);
        Assert.Equal("1/3", PT(game, giant));
        Next(game, P1);
        Assert.Equal("3/3", PT(game, giant));
    }

    [Theory]
    [InlineData("{2}{R}", "{1}{W}")]
    [InlineData("{2}{W}", "{1}{R}")]
    public void Duergar_Mine_Captain_spurs_the_attackers(string cost, string mana)
    {
        var game = Open();
        var captain = Play(game, "Duergar Mine-Captain", cost);
        var bear = Put(game, Bear, P0);
        var idle = Put(game, Bear, P0);
        Combat(game, Step.BeginCombat, [captain, bear]);
        Combat(game, Step.DeclareAttackers, [captain, bear]);
        PayQ(game, captain, mana);
        Assert.Equal("3/1,3/2,2/2", string.Join(",", new[] { captain, bear, idle }.Select(x => PT(game, x))));
        ToDamage(game, [captain, bear]);
        Assert.Equal(14, Life(game, P1));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, bear));
    }

    [Fact]
    public void Safehold_Sentry_gains_two_toughness()
    {
        var game = Open();
        var sentry = Play(game, "Safehold Sentry", "{1}{W}");
        PayQ(game, sentry, "{2}{W}");
        Assert.Equal("2/4", PT(game, sentry));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, sentry));
    }

    [Fact]
    public void Farmstead_Gleaner_untaps_only_by_its_own_ability()
    {
        var game = Open();
        var gleaner = Play(game, "Farmstead Gleaner", "{3}");
        var bear = Put(game, Bear, P0);
        Tap(game, gleaner, bear);
        Wake(game, P0);
        Assert.Equal((true, false), (Tapped(game, gleaner), Tapped(game, bear)));
        PayQ(game, gleaner, "{2}");
        Assert.Equal((1, "3/3"), (Counters(game, gleaner), PT(game, gleaner)));
    }

    [Theory]
    [InlineData("{W}{W}", "{U}", true, Zone.Exile)]
    [InlineData("{W}{U}", "{W}", false, Zone.Library)]
    public void Puresight_Merrow_may_exile_the_top_card(string cost, string mana, bool yes, Zone to)
    {
        var game = Open(new Do(yes: yes, few: !yes));
        var merrow = Play(game, "Puresight Merrow", cost);
        var card = Top(game, "Shock");
        if (!yes)
            Want(game, "");
        PayQ(game, merrow, mana);
        Assert.Equal((to, yes ? 40 : 41), (In(game, card), Library(game)));
        if (!yes)
            Assert.Equal(card, game.P0().Library[0]);
    }

    [Theory]
    [InlineData("{2}{W}", "{1}{U}")]
    [InlineData("{2}{U}", "{1}{W}")]
    public void Silkbind_Faerie_taps_a_creature(string cost, string mana)
    {
        var game = Open();
        var faerie = Play(game, "Silkbind Faerie", cost);
        var giant = Put(game, Giant, P1);
        Want(game, "Hill Giant");
        PayQ(game, faerie, mana);
        Assert.Equal((true, true), (Tapped(game, giant), Has(game, faerie, "Flying")));
    }

    // ---- What becomes a creature, a copy, another color or type ----------------------------------------------------------------

    [Fact]
    public void Dire_Mimic_is_a_treasure_that_bites()
    {
        var game = Open();
        Next(game, P1);
        var mimic = Play(game, "Dire Mimic", "{2}");
        Next(game, P0);
        Assert.Equal("Colorless Artifact Treasure", Looks(game, mimic));
        Tap(game, mimic);
        Pay(game, mimic, "{3}", "becomes");
        Untap(game, mimic);
        Assert.Equal("5/5 Colorless Artifact Creature Shapeshifter Treasure", Looks(game, mimic));
        Fight(game, [mimic]);
        Assert.Equal(15, Life(game, P1));
        Next(game, P1);
        Assert.Equal("Colorless Artifact Treasure", Looks(game, mimic));
        Untap(game, mimic);
        var elves = Put(game, "Shock", P0, Zone.Hand);
        Assert.False(Playable(game, Put(game, "Murder", P0, Zone.Hand), ""));
        Want(game, "P1");
        PlayFor(game, elves, "");
        Assert.Equal((Zone.Graveyard, 13), (In(game, mimic), Life(game, P1)));
    }

    [Fact]
    public void Testament_of_Faith_becomes_a_wall_of_x()
    {
        var game = Open();
        var testament = Play(game, "Testament of Faith", "{W}");
        Pay(game, testament, "{4}", x: true);
        Assert.Equal(("4/4 White Creature Enchantment Wall", true), (Looks(game, testament), Has(game, testament, "Defender")));
        Next(game, P1);
        Assert.Equal(("White Enchantment", false), (Looks(game, testament), Has(game, testament, "Defender")));
        Pay(game, testament, "");
        Assert.Equal(Zone.Graveyard, In(game, testament));
    }

    [Fact]
    public void Still_Life_becomes_a_centaur()
    {
        var game = Open();
        var still = Play(game, "Still Life", "{1}{G}{G}");
        Pay(game, still, "{G}{G}");
        Assert.Equal("4/3 Green Creature Enchantment Centaur", Looks(game, still));
        Fight(game, [still]);
        Assert.Equal(16, Life(game, P1));
        Next(game, P1);
        Assert.Equal("Green Enchantment", Looks(game, still));
    }

    [Fact]
    public void Peacewalker_Colossus_wakes_another_vehicle()
    {
        var game = Open();
        var colossus = Play(game, "Peacewalker Colossus", "{3}");
        Put(game, "Smuggler's Copter", P1);
        Assert.False(Offered(game, colossus, "{1}{W}", "another"));
        var copter = Put(game, "Smuggler's Copter");
        Pay(game, colossus, "{1}{W}", "another");
        Assert.Equal(("3/3 Colorless Artifact Creature Vehicle", "Colorless Artifact Vehicle"), (Looks(game, copter), Looks(game, colossus)));
        Fight(game, [copter]);
        Assert.Equal(17, Life(game, P1));
        Next(game, P1);
        Assert.Equal("Colorless Artifact Vehicle", Looks(game, copter));
        var giant = Put(game, Giant, P0);
        Assert.False(Offered(game, colossus, "", "crew"));
        var cheap = Put(game, Kind("Cheap"), P0);
        Want(game, "Cheap One");
        Pay(game, colossus, "", "crew");
        Assert.Equal(("6/6", true, false), (PT(game, colossus), Tapped(game, cheap), Tapped(game, giant)));
    }

    [Fact]
    public void Alloy_Animist_animates_an_artifact()
    {
        var game = Open();
        var animist = Play(game, "Alloy Animist", "{G}");
        Put(game, Widget, P1);
        Put(game, Robot, P0);
        Assert.False(Offered(game, animist, "{2}{G}"));
        var sword = Put(game, "Bonesplitter");
        Pay(game, animist, "{2}{G}");
        Assert.Equal("4/4 Colorless Artifact Creature Equipment", Looks(game, sword));
        Next(game, P1);
        Assert.Equal("Colorless Artifact Equipment", Looks(game, sword));
    }

    [Fact]
    public void Ride_the_Shoopuf_grows_a_creature_with_each_land_and_becomes_a_beast_for_good()
    {
        var game = Open();
        var ride = Play(game, "Ride the Shoopuf", "{1}{G}");
        var bear = Put(game, Bear, P0);
        PlayLand(game, "Forest");
        Assert.Equal(1, Counters(game, bear));
        Tap(game, game.Find("Forest", Zone.Battlefield).Id);
        Pay(game, ride, "{5}{G}{G}");
        Assert.Equal("7/7 Green Creature Enchantment Beast", Looks(game, ride));
        Next(game, P1);
        Next(game, P0);
        Assert.Equal("7/7 Green Creature Enchantment Beast", Looks(game, ride));
        Fight(game, [ride]);
        Assert.Equal(13, Life(game, P1));
    }

    [Fact]
    public void Stalking_Stones_rise_for_good_and_are_still_a_land()
    {
        var game = Open();
        var stones = PlayLand(game, "Stalking Stones");
        Assert.Equal("C", TapsFor(game, stones));
        Tap(game, stones);
        Pay(game, stones, "{6}", "becomes");
        Next(game, P1);
        Wake(game, P0);
        Assert.Equal("3/3 Colorless Artifact Creature Land Elemental", Looks(game, stones));
        Assert.Equal("C", TapsFor(game, stones));
        Fight(game, [stones]);
        Assert.Equal(17, Life(game, P1));
    }

    [Fact]
    public void Kazuuls_Toll_Collector_takes_up_your_equipment()
    {
        var game = Open();
        var ogre = Play(game, "Kazuul's Toll Collector", "{2}{R}");
        Put(game, "Bonesplitter", P1);
        Assert.False(Offered(game, ogre));
        var sword = Put(game, "Bonesplitter");
        var bear = Put(game, Bear, P0);
        game.Emit(new Attached(sword, bear));
        OnlyAsASorcery(game, ogre, "");
        Pay(game, ogre);
        Assert.Equal((ogre, "5/2", "2/2"), (Wearer(game, sword), PT(game, ogre), PT(game, bear)));
    }

    [Fact]
    public void Kjeldoran_Pride_moves_to_another_creature()
    {
        var game = Open();
        var bear = Put(game, Bear, P0);
        var pride = Play(game, "Kjeldoran Pride", "{1}{W}");
        Assert.Equal(("3/4", bear), (PT(game, bear), Wearer(game, pride)));
        Assert.False(Offered(game, pride, "{2}{U}"));
        var giant = Put(game, Giant, P1);
        Pay(game, pride, "{2}{U}");
        Assert.Equal(("2/2", "4/5", giant), (PT(game, bear), PT(game, giant), Wearer(game, pride)));
        Next(game, P1);
        Assert.Equal("4/5", PT(game, giant));
    }

    [Theory]
    [InlineData("Shapesharer")]
    [InlineData("Shapeshifter One")]
    public void Shapesharer_makes_a_shapeshifter_a_copy_until_your_next_turn(string shifter)
    {
        var game = Open();
        var sharer = Play(game, "Shapesharer", "{1}{U}");
        Assert.True(Has(game, sharer, "Changeling"));
        var other = Put(game, Kind("Shapeshifter"), P1);
        var it = shifter == "Shapesharer" ? sharer : other;
        Put(game, Giant, P1);
        var before = PT(game, it);
        Want(game, shifter, "Hill Giant");
        Pay(game, sharer, "{2}{U}");
        Assert.Equal("Shapesharer,Shapeshifter One", Offered(game, 1));
        Assert.Equal(("3/3 Red Creature Giant", "Hill Giant", false), (Looks(game, it), Name(game, it), Has(game, it, "Changeling")));
        Wake(game, P1);
        Assert.Equal("3/3 Red Creature Giant", Looks(game, it));
        Wake(game, P0);
        Assert.Equal((before, shifter), (PT(game, it), Name(game, it)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Shapesharer_does_nothing_when_a_target_is_gone(int gone)
    {
        var game = Open();
        var sharer = Put(game, "Shapesharer");
        ObjectId[] targets = [Put(game, Kind("Shapeshifter"), P1), Put(game, Giant, P1)];
        Want(game, "Shapeshifter One", "Hill Giant");
        Pay(game, sharer, "{2}{U}", settle: false);
        game.MoveToZone(targets[gone], Zone.Graveyard);
        Settle(game);
        Assert.Equal(gone == 0 ? "3/3 Red Creature Giant" : "2/2 Green Creature Shapeshifter", Looks(game, targets[1 - gone]));
    }

    [Theory]
    [InlineData("Serra Angel", "4/4 White Creature Angel")]
    [InlineData("Widget", "Colorless Artifact")]
    public void Impossible_Man_copies_any_permanent_but_keeps_his_name(string copied, string looks)
    {
        var game = Open();
        var man = Play(game, "Impossible Man", "{2}{U}");
        Assert.True(Has(game, man, "Flying"));
        Assert.False(Offered(game, man, "{2}{U}"));
        Put(game, copied == "Widget" ? Widget : Named(copied), P1);
        Pay(game, man, "{2}{U}");
        Assert.Equal((looks, "Impossible Man", copied == "Serra Angel"), (Looks(game, man), Name(game, man), Has(game, man, "Vigilance")));
        Next(game, P1);
        Assert.Equal("1/4 Blue Creature Alien Shapeshifter", Looks(game, man));
    }

    [Fact]
    public void Likeness_Looter_becomes_a_creature_from_your_graveyard()
    {
        var game = Open();
        var looter = Play(game, "Likeness Looter", "{U}{B}");
        Assert.True(Has(game, looter, "Flying"));
        Pay(game, looter, "{T}", "draw");
        Assert.Equal((0, 1, 39), (Hand(game), game.P0().Graveyard.Count, Library(game)));
        Put(game, Bear, P0, Zone.Graveyard);
        Put(game, "Serra Angel", P0, Zone.Graveyard);
        Put(game, Creature("Their Bear"), P1, Zone.Graveyard);
        OnlyAsASorcery(game, looter, "{2}", "copy");
        Pay(game, looter, "{2}", "copy", x: true);
        Assert.Equal(("2/2 Green Creature Bear", true, "Test Bear"), (Looks(game, looter), Has(game, looter, "Flying"), Name(game, looter)));
        Next(game, P1);
        Next(game, P0);
        Assert.Equal("Test Bear", Name(game, looter));
        Assert.False(Offered(game, looter, "", "draw"));
        Pay(game, looter, "{5}", "copy", x: true);
        Assert.Equal(("4/4 White Creature Angel", true), (Looks(game, looter), Offered(game, looter, "{2}", "copy")));
    }

    [Fact]
    public void Indigo_Faerie_adds_blue()
    {
        var game = Open();
        var faerie = Play(game, "Indigo Faerie", "{1}{U}");
        var giant = Put(game, Giant, P1);
        var widget = Put(game, Widget, P1);
        Want(game, "Hill Giant");
        Pay(game, faerie, "{U}");
        Want(game, "Widget");
        Pay(game, faerie, "{U}");
        Assert.Equal(("3/3 Blue Red Creature Giant", "Blue Artifact", true), (Looks(game, giant), Looks(game, widget), Has(game, faerie, "Flying")));
        Next(game, P1);
        Assert.Equal(("3/3 Red Creature Giant", "Colorless Artifact"), (Looks(game, giant), Looks(game, widget)));
    }

    [Theory]
    [InlineData("Red")]
    [InlineData("Black,White")]
    [InlineData("Black,Red,White")]
    public void Swirling_Spriggan_gives_the_colors_of_your_choice(string colors)
    {
        var game = Open();
        var goblin = Play(game, "Swirling Spriggan", "{2}{G}{G}");
        var bear = Put(game, Bear, P0);
        Put(game, Giant, P1);
        Want(game, "Test Bear");
        Choose(game, colors.Split(','));
        Pay(game, goblin, "{G}{U}");
        Assert.Equal("Swirling Spriggan,Test Bear", Offered(game));
        Assert.Equal(colors, string.Join(",", Now(game, bear).Colors.Select(x => x.ToString()).Order()));
        Next(game, P1);
        Assert.Equal([Color.Green], Now(game, bear).Colors);
    }

    [Theory]
    [InlineData("Scuttlemutt")]
    [InlineData("Quickchange")]
    [InlineData("Prismatic Lace")]
    [InlineData("Prismwake Merrow")]
    [InlineData("Shyft")]
    public void Others_give_several_colors_too(string name)
    {
        var game = Open();
        var it = name == "Shyft" ? Put(game, name) : Put(game, Bear, P1);
        Choose(game, "Blue", "Red", "White");
        Want(game, "Test Bear");
        if (name == "Scuttlemutt")
            Pay(game, Put(game, name), "{T}", "color or colors");
        else if (name == "Shyft")
            Begin(game, Step.Upkeep);
        else
            Cast(game, name);
        Assert.Equal("Blue,Red,White", string.Join(",", Now(game, it).Colors.Select(x => x.ToString()).Order()));
        Next(game, P1);
        Assert.Equal(name is "Shyft" or "Prismatic Lace" ? 3 : 1, Now(game, it).Colors.Count);
    }

    [Theory]
    [InlineData("Red")]
    [InlineData("Black,White")]
    public void Dream_Coat_dyes_once_a_turn_and_for_good(string colors)
    {
        var game = Open();
        var bear = Put(game, Bear, P0);
        var coat = Play(game, "Dream Coat", "{U}");
        Choose(game, colors.Split(','));
        Pay(game, coat);
        Assert.Equal(colors, string.Join(",", Now(game, bear).Colors.Select(x => x.ToString()).Order()));
        Assert.False(Offered(game, coat));
        Next(game, P1);
        Assert.Equal(colors, string.Join(",", Now(game, bear).Colors.Select(x => x.ToString()).Order()));
        Choose(game, "Blue");
        Pay(game, coat);
        Assert.Equal([Color.Blue], Now(game, bear).Colors);
    }

    [Fact]
    public void Cloudchaser_Kestrel_destroys_an_enchantment_and_paints_white()
    {
        var game = Open();
        var anthem = Put(game, "Glorious Anthem", P1);
        var widget = Put(game, Widget, P1);
        var kestrel = Play(game, "Cloudchaser Kestrel", "{1}{W}{W}");
        Assert.Equal((Zone.Graveyard, Zone.Battlefield, true), (In(game, anthem), In(game, widget), Has(game, kestrel, "Flying")));
        var giant = Put(game, Giant, P1);
        Want(game, "Hill Giant");
        Pay(game, kestrel, "{W}");
        Assert.Equal("3/3 White Creature Giant", Looks(game, giant));
        Want(game, "Widget");
        Pay(game, kestrel, "{W}");
        Assert.Equal("White Artifact", Looks(game, widget));
        Next(game, P1);
        Assert.Equal("3/3 Red Creature Giant", Looks(game, giant));
    }

    [Fact]
    public void Cloudchaser_Kestrel_must_destroy_your_own_enchantment()
    {
        var game = Open();
        var anthem = Put(game, "Glorious Anthem");
        Play(game, "Cloudchaser Kestrel", "{1}{W}{W}");
        Assert.Equal(Zone.Graveyard, In(game, anthem));
    }

    [Fact]
    public void Mistform_Mask_changes_the_creature_type()
    {
        var game = Open(new Do(says: "Goblin"));
        var bear = Put(game, Bear, P0);
        var mask = Play(game, "Mistform Mask", "{1}{U}");
        Pay(game, mask, "{1}");
        Assert.Equal("2/2 Green Creature Goblin", Looks(game, bear));
        Next(game, P1);
        Assert.Equal("2/2 Green Creature Bear", Looks(game, bear));
    }

    [Fact]
    public void Grand_Architect_paints_artifact_creatures_blue()
    {
        var game = Open();
        var architect = Play(game, "Grand Architect", "{1}{U}{U}");
        var robot = Put(game, Robot, P0);
        Put(game, Widget, P0);
        Put(game, Bear, P0);
        Pay(game, architect, "{U}", "blue until");
        Assert.Equal(("3/3 Blue Artifact Creature", "1/3"), (Looks(game, robot), PT(game, architect)));
        Next(game, P1);
        Assert.Equal("2/2 Colorless Artifact Creature", Looks(game, robot));
    }

    [Fact]
    public void Grand_Architects_mana_is_for_artifacts()
    {
        var game = Open();
        Put(game, "Grand Architect");
        Cast(game, Creature("Merfolk", 1, 1, "Merfolk", "{U}"));
        var artifact = Put(game, Thing("Engine", "{4}", "Artifact"), P0, Zone.Hand);
        var bigger = Put(game, Thing("Great Engine", "{5}", "Artifact"), P0, Zone.Hand);
        var creature = Put(game, Creature("Drone", 1, 1, cost: "{2}"), P0, Zone.Hand);
        Assert.Equal((true, false, false), (Playable(game, artifact, ""), Playable(game, bigger, ""), Playable(game, creature, "")));
        PlayFor(game, artifact, "");
        Assert.Equal((Zone.Battlefield, 2), (In(game, artifact), game.State.Battlefield.Count(x => x.Tapped)));
    }

    [Fact]
    public void Mana_for_artifacts_pays_for_abilities_too()
    {
        var game = Open();
        var architect = Put(game, "Grand Architect");
        var neonate = Put(game, "Vampire Neonate");
        var engine = Put(game, "Insight Engine");
        Assert.Equal((true, false), (Offered(game, engine, ""), Offered(game, neonate, "")));
        Tap(game, architect);
        Assert.False(Offered(game, engine, ""));
        Put(game, "The Mana Rig");
        Cast(game, "Terminate");
        Untap(game, Assert.Single(Tokens(game)).Id);
        Assert.Equal((true, false), (Offered(game, neonate, "{1}"), Offered(game, neonate, "")));
    }

    // ---- Combat, regeneration, spells ------------------------------------------------------------------------------------------

    [Fact]
    public void Wakestone_Gargoyle_lets_defenders_attack()
    {
        var game = Open();
        var gargoyle = Play(game, "Wakestone Gargoyle", "{3}{W}");
        var wall = Put(game, "Wall of Swords");
        var theirs = Put(game, "Wall of Swords", P1);
        Fight(game, [gargoyle, wall]);
        Assert.Equal(20, Life(game, P1));
        Begin(game, Step.Main2);
        Pay(game, gargoyle, "{1}{W}");
        Fight(game, [gargoyle, wall]);
        Assert.Equal((14, true), (Life(game, P1), Has(game, gargoyle, "Flying")));
        Next(game, P1);
        Fight(game, [theirs]);
        Assert.Equal(20, Life(game));
        Next(game, P0);
        Untap(game, gargoyle, wall);
        Fight(game, [gargoyle, wall]);
        Assert.Equal(14, Life(game, P1));
    }

    [Theory]
    [InlineData(true, Zone.Graveyard)]
    [InlineData(false, Zone.Battlefield)]
    public void Furnace_Brood_stops_regeneration_for_a_turn(bool used, Zone to)
    {
        var game = Open();
        var brood = Play(game, "Furnace Brood", "{3}{R}");
        var bones = Put(game, "Drudge Skeletons", P1);
        Pay(game, bones, "{B}", by: P1);
        if (used)
        {
            Want(game, "Drudge Skeletons");
            Pay(game, brood, "{R}");
        }
        Destroy(game, bones);
        Assert.Equal(to, In(game, bones));
    }

    [Fact]
    public void Furnace_Broods_ban_is_over_the_next_turn()
    {
        var game = Open();
        var bones = Put(game, "Drudge Skeletons", P1);
        Want(game, "Drudge Skeletons");
        Pay(game, Put(game, "Furnace Brood"), "{R}");
        Next(game, P1);
        Pay(game, bones, "{B}", by: P1);
        Destroy(game, bones);
        Assert.Equal(Zone.Battlefield, In(game, bones));
    }

    [Theory]
    [InlineData("{R}", true, 2)]
    [InlineData("{G}", true, 2)]
    [InlineData("{G}", false, 0)]
    public void Vexing_Shusher_keeps_a_spell_from_being_countered(string mana, bool used, int drawn)
    {
        var game = Open();
        var shusher = Put(game, "Vexing Shusher");
        Cast(game, "Divination", settle: false);
        if (used)
        {
            Pay(game, shusher, mana, settle: false);
            ResolveTop(game);
        }
        Cast(game, "Counterspell", P1);
        Assert.Equal((drawn, Zone.Graveyard), (Hand(game), game.Find("Counterspell").Zone));
    }

    [Theory]
    [InlineData("{R}{R}")]
    [InlineData("{R}{G}")]
    public void Vexing_Shusher_cant_be_countered_itself(string cost)
    {
        var game = Open();
        var shusher = Play(game, "Vexing Shusher", cost, settle: false);
        Cast(game, "Counterspell", P1);
        Assert.Equal(Zone.Battlefield, In(game, shusher));
    }

    [Fact]
    public void Torchling_turns_a_spell_to_another()
    {
        var game = Open();
        var torchling = Play(game, "Torchling", "{3}{R}{R}");
        var bear = Put(game, Bear, P1);
        WantOf(game, P1, "Test Bear");
        var first = Cast(game, "Shock", P1, settle: false);
        Assert.False(Offered(game, torchling, "{R}", "change"));
        WantOf(game, P1, "Torchling");
        var second = Cast(game, "Lightning Bolt", P1, settle: false);
        Want(game, "Lightning Bolt", "Test Bear");
        Pay(game, torchling, "{R}", "change", settle: false);
        ResolveTop(game);
        ResolveTop(game);
        Assert.Equal((Zone.Graveyard, Zone.Battlefield, 0), (In(game, bear), In(game, torchling), game.State.Object(torchling).Damage));
    }

    [Fact]
    public void Torchling_untaps_shifts_and_draws_a_blocker()
    {
        var game = Open();
        var torchling = Put(game, "Torchling");
        var bear = Put(game, Bear, P1);
        Tap(game, torchling);
        Pay(game, torchling, "{R}", "untap");
        Assert.False(Tapped(game, torchling));
        Pay(game, torchling, "{1}", "+1/-1");
        Assert.Equal("4/2", PT(game, torchling));
        Pay(game, torchling, "{1}", "-1/+1");
        Pay(game, torchling, "{1}", "-1/+1");
        Assert.Equal("2/4", PT(game, torchling));
        Want(game, "Test Bear");
        Pay(game, torchling, "{R}", "blocks");
        ToBlocks(game, [torchling]);
        Assert.Equal(torchling, game.State.Object(bear).Blocking);
        Next(game, P1);
        Assert.Equal("3/3", PT(game, torchling));
    }

    [Theory]
    [InlineData("Forest|Island", 2)]
    [InlineData("Swamp", 1)]
    [InlineData("", 0)]
    public void Patron_of_the_Moon_puts_up_to_two_lands_down_tapped(string lands, int count)
    {
        var game = Open();
        var patron = Play(game, "Patron of the Moon", "{5}{U}{U}");
        foreach (var name in new[] { "Forest", "Island", "Swamp", "Shock" })
            Put(game, name, P0, Zone.Hand);
        Want(game, lands);
        Pay(game, patron, "{1}");
        Assert.Equal((count, 4 - count, true), (game.State.Battlefield.Count(x => x.Card.IsLand && x.Tapped), Hand(game), Has(game, patron, "Flying")));
        Assert.Equal("Forest,Island,Swamp", Offered(game));
    }

    [Fact]
    public void Patron_of_the_Moon_takes_a_moonfolk_as_an_offering()
    {
        var game = Open();
        var moonfolk = Put(game, "Soratami Rainshaper");
        var patron = Put(game, "Patron of the Moon", P0, Zone.Hand);
        Next(game, P1);
        Assert.False(Playable(game, patron, "{2}{U}"));
        Assert.False(Playable(game, patron, "{4}"));
        PlayFor(game, patron, "{3}{U}");
        Assert.Equal((Zone.Battlefield, Zone.Graveyard, 0), (In(game, patron), In(game, moonfolk), game.P0().Pool.Total));
        Assert.False(Playable(game, Put(game, "Patron of the Moon", P0, Zone.Hand), "{5}{U}{U}"));
    }

    [Fact]
    public void Nemesis_Phoenix_flies_and_never_returns_against_one_opponent()
    {
        var game = Open();
        var phoenix = Play(game, "Nemesis Phoenix", "{3}{R}{R}");
        Assert.Equal(("4/2", true), (PT(game, phoenix), Has(game, phoenix, "Flying")));
        Dies(game, phoenix);
        ObjectId[] pair = [Put(game, Bear, P0), Put(game, Giant, P0)];
        Assert.False(Offered(game, phoenix, "{2}{R}"));
        Combat(game, Step.BeginCombat, pair);
        Combat(game, Step.DeclareAttackers, pair);
        Assert.False(Offered(game, phoenix, "{2}{R}"));
    }

    // ---- From the graveyard ----------------------------------------------------------------------------------------------------

    const string Garland = "Garland, Knight of Cornelia // Chaos, the Endless";

    [Fact]
    public void Garland_surveils_for_noncreature_spells()
    {
        var game = Open();
        Play(game, Garland, "{B}{R}");
        var top = Top(game, "Opt");
        Cast(game, Bear);
        Assert.Equal(Zone.Library, In(game, top));
        Cast(game, Widget);
        Assert.Equal(Zone.Graveyard, In(game, top));
    }

    [Fact]
    public void Garland_returns_as_Chaos_who_goes_under_the_library()
    {
        var game = Open();
        var garland = Put(game, Garland, P0, Zone.Graveyard);
        OnlyAsASorcery(game, garland, "{3}{B}{B}{R}{R}");
        Pay(game, garland, "{3}{B}{B}{R}{R}");
        Assert.Equal(("5/5", true, true), (PT(game, garland), Has(game, garland, "Flying"), Now(game, garland).Subtypes.Contains("Demon")));
        Dies(game, garland);
        Assert.Equal((Zone.Library, garland), (In(game, garland), game.P0().Library[^1]));
        Assert.False(Offered(game, garland, "{3}{B}{B}{R}{R}"));
    }

    [Theory]
    [InlineData("Retrofitted Transmogrant", "{B}", "{3}{B}", "3/3", "+1/+1", 2)]
    [InlineData("Relentless X-ATM092", "{6}", "{8}", "6/5", "finality", 1)]
    public void It_returns_from_the_graveyard_tapped_with_counters(string name, string cost, string mana, string size, string counter, int count)
    {
        var game = Open();
        var it = Play(game, name, cost);
        Assert.False(Offered(game, it, mana));
        Dies(game, it);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Pay(game, it, mana);
        Assert.Equal((Zone.Battlefield, true, size, count), (In(game, it), Tapped(game, it), PT(game, it), Counters(game, it, counter)));
        Dies(game, it);
        Assert.Equal(counter == "finality" ? Zone.Exile : Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Relentless_X_ATM092_takes_three_to_block()
    {
        var game = Open();
        var spider = Put(game, "Relentless X-ATM092");
        ObjectId[] foes = [.. Enumerable.Range(0, 3).Select(_ => Put(game, Bear, P1))];
        Assert.Equal((0, 3), (Blockers(game, spider, foes[..2]).Length, Blockers(game, spider, foes).Length));
    }

    [Theory]
    [InlineData("Eagle's Rescue", "{2}{W}{U}", "{2}{U}{U}", "4/4", "3/3")]
    [InlineData("Eagle's Rescue", "{2}{W}{W}", "{2}{W}{U}", "4/4", "3/3")]
    [InlineData("Gryff's Boon", "{W}", "{3}{W}", "3/2", "2/1")]
    public void An_aura_returns_from_the_graveyard_onto_a_creature(string name, string cost, string mana, string size, string small)
    {
        var game = Open();
        var bear = Put(game, Bear, P0);
        var aura = Play(game, name, cost);
        Assert.Equal((size, true, bear), (PT(game, bear), Has(game, bear, "Flying"), Wearer(game, aura)));
        Destroy(game, aura);
        Assert.False(Has(game, bear, "Flying"));
        var weak = Put(game, Creature("Weakling", 1, 1), P0);
        OnlyAsASorcery(game, aura, mana);
        Want(game, "Weakling");
        Pay(game, aura, mana);
        Assert.Equal((small, true, weak), (PT(game, weak), Has(game, weak, "Flying"), Wearer(game, aura)));
        Assert.Equal(name == "Gryff's Boon", Offered(game).Contains("Test Bear"));
    }

    [Theory]
    [InlineData("Eagle's Rescue", "{2}{U}{U}", false)]
    [InlineData("Gryff's Boon", "{3}{W}", true)]
    public void An_aura_stays_in_the_graveyard_without_its_target(string name, string mana, bool theirs)
    {
        var game = Open();
        var aura = Put(game, name, P0, Zone.Graveyard);
        var weak = Put(game, Creature("Weakling", 1, 1), P1);
        Assert.Equal(theirs, Offered(game, aura, mana));
        if (!theirs)
            weak = Put(game, Creature("Weakling", 1, 1), P0);
        Pay(game, aura, mana, settle: false);
        game.MoveToZone(weak, Zone.Hand);
        Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, aura));
    }

    // ---- What goes back to a hand, a library or the battlefield ----------------------------------------------------------------

    [Fact]
    public void Aegis_Automaton_returns_another_creature_of_yours()
    {
        var game = Open();
        var automaton = Play(game, "Aegis Automaton", "{2}");
        Put(game, Giant, P1);
        Assert.False(Offered(game, automaton, "{4}{W}"));
        var bear = Put(game, Bear, P1);
        game.Emit(new ControlChanged(bear, P0));
        Pay(game, automaton, "{4}{W}");
        Assert.Equal((Zone.Hand, 1, 0), (In(game, bear), Hand(game, P1), Hand(game)));
    }

    [Fact]
    public void Drafna_returns_an_artifact_or_copies_one_being_cast()
    {
        var game = Open();
        var drafna = Play(game, "Drafna, Founder of Lat-Nam", "{1}{U}");
        Put(game, Robot, P1);
        Assert.False(Offered(game, drafna, "{1}{U}", "return"));
        var widget = Put(game, Widget, P0);
        Pay(game, drafna, "{1}{U}", "return");
        Assert.Equal(Zone.Hand, In(game, widget));
        Cast(game, Bear, settle: false);
        Assert.False(Offered(game, drafna, "{3}", "copy"));
        Settle(game);
        PlayFor(game, widget, "{2}", settle: false);
        Pay(game, drafna, "{3}{T}", "copy");
        Assert.Equal((2, 1), (On(game, "Widget"), Tokens(game).Count));
    }

    [Theory]
    [InlineData("{W}")]
    [InlineData("{B}")]
    public void Escape_Routes_saves_a_white_or_black_creature(string color)
    {
        var game = Open();
        var routes = Play(game, "Escape Routes", "{2}{U}");
        Put(game, Bear, P0);
        Put(game, Creature("Theirs", cost: color), P1);
        Assert.False(Offered(game, routes, "{2}{U}"));
        var mine = Put(game, Creature("Mine", cost: color), P0);
        Pay(game, routes, "{2}{U}");
        Assert.Equal(Zone.Hand, In(game, mine));
    }

    [Fact]
    public void Mercenary_Informer_puts_a_mercenary_under_a_library()
    {
        var game = Open();
        var informer = Play(game, "Mercenary Informer", "{2}{W}");
        Assert.False(CanCast(game, Put(game, "Murder", P1, Zone.Hand), P1));
        Assert.True(CanCast(game, Put(game, "Unsummon", P1, Zone.Hand), P1));
        Put(game, TokenOf(Creature("Hired Token", type: "Mercenary")), P1);
        Put(game, Bear, P1);
        var hired = Put(game, Creature("Hired Blade", type: "Mercenary"), P1);
        Want(game, "Hired Blade");
        Pay(game, informer, "{2}{W}");
        Assert.Equal("Hired Blade,Mercenary Informer", Offered(game));
        Assert.Equal(hired, game.P1().Library[^1]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Shattered_Ego_puts_the_creature_third_from_the_top(bool auraGone)
    {
        var game = Open();
        var giant = Put(game, Giant, P1);
        var aura = Play(game, "Shattered Ego", "{U}");
        Assert.Equal("0/3", PT(game, giant));
        Pay(game, aura, "{3}{U}{U}", settle: false);
        if (auraGone)
            Destroy(game, aura);
        Settle(game);
        Assert.Equal((giant, Zone.Graveyard), (game.P1().Library[2], In(game, aura)));
    }

    [Fact]
    public void Sun_Clasp_returns_the_creature_to_its_owner()
    {
        var game = Open();
        var giant = Put(game, Giant, P1);
        var aura = Play(game, "Sun Clasp", "{1}{W}");
        Assert.Equal("4/6", PT(game, giant));
        Pay(game, aura, "{W}");
        Assert.Equal((Zone.Hand, 1, Zone.Graveyard), (In(game, giant), Hand(game, P1), In(game, aura)));
    }

    [Fact]
    public void Disappear_takes_the_creature_and_itself_back()
    {
        var game = Open();
        var giant = Put(game, Giant, P1);
        var aura = Play(game, "Disappear", "{2}{U}{U}");
        Assert.Equal(giant, Wearer(game, aura));
        Pay(game, aura, "{U}");
        Assert.Equal((Zone.Hand, Zone.Hand, 1, 1), (In(game, giant), In(game, aura), Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Disappear_destroyed_in_response_stays_in_the_graveyard()
    {
        var game = Open();
        var giant = Put(game, Giant, P1);
        var aura = Play(game, "Disappear", "{2}{U}{U}");
        Pay(game, aura, "{U}", settle: false);
        Destroy(game, aura);
        Assert.Equal((Zone.Hand, Zone.Graveyard), (In(game, giant), In(game, aura)));
    }

    [Fact]
    public void Auriok_Salvagers_pick_up_a_cheap_artifact()
    {
        var game = Open();
        var salvagers = Play(game, "Auriok Salvagers", "{3}{W}");
        Put(game, Widget, P0, Zone.Graveyard);
        Put(game, "Shock", P0, Zone.Graveyard);
        Put(game, "Bonesplitter", P1, Zone.Graveyard);
        Assert.False(Offered(game, salvagers, "{1}{W}"));
        var card = Put(game, "Bonesplitter", P0, Zone.Graveyard);
        Pay(game, salvagers, "{1}{W}");
        Assert.Equal(Zone.Hand, In(game, card));
    }

    [Fact]
    public void Sisters_of_Stone_Death_turn_their_foes_to_statues()
    {
        var game = Open();
        var sisters = Play(game, "Sisters of Stone Death", "{4}{B}{B}{G}{G}");
        var giant = Put(game, Giant, P1);
        var idle = Put(game, Bear, P1);
        Put(game, Creature("Elsewhere"), P1, Zone.Exile);
        Assert.False(Offered(game, sisters, "{B}{G}", "exile target"));
        Want(game, "Hill Giant");
        Pay(game, sisters, "{G}", "blocks");
        ToBlocks(game, [sisters]);
        Assert.Equal(sisters, game.State.Object(giant).Blocking);
        Pay(game, sisters, "{2}{B}", "onto the battlefield");
        Assert.Equal(Zone.Exile, game.Find("Elsewhere").Zone);
        Pay(game, sisters, "{B}{G}", "exile target");
        Assert.Equal((Zone.Exile, Zone.Battlefield), (In(game, giant), In(game, idle)));
        Pay(game, sisters, "{2}{B}", "onto the battlefield");
        Assert.Equal((Zone.Battlefield, P0, Zone.Exile), (In(game, giant), game.State.Object(giant).Controller, game.Find("Elsewhere").Zone));
    }

    [Fact]
    public void Sisters_of_Stone_Death_exile_what_they_block()
    {
        var game = Open();
        var sisters = Put(game, "Sisters of Stone Death");
        var giant = Put(game, Giant, P1);
        Next(game, P1);
        ToBlocks(game, [giant], (sisters, giant));
        Pay(game, sisters, "{B}{G}", "exile target");
        Assert.Equal(Zone.Exile, In(game, giant));
    }

    [Fact]
    public void Endbringers_Revel_serves_any_player_as_a_sorcery()
    {
        var game = Open();
        var revel = Play(game, "Endbringer's Revel", "{2}{B}");
        Put(game, Widget, P0, Zone.Graveyard);
        Assert.False(Offered(game, revel, "{4}"));
        var mine = Put(game, Bear, P0, Zone.Graveyard);
        var theirs = Put(game, Giant, P1, Zone.Graveyard);
        Assert.False(Offered(game, revel, "{4}", by: P1));
        OnlyAsASorcery(game, revel, "{4}");
        Want(game, "Hill Giant");
        Pay(game, revel, "{4}");
        Assert.Equal((Zone.Hand, 1), (In(game, theirs), Hand(game, P1)));
        Next(game, P1);
        Assert.False(Offered(game, revel, "{4}"));
        Pay(game, revel, "{4}", by: P1);
        Assert.Equal((Zone.Hand, 1), (In(game, mine), Hand(game)));
    }

    [Fact]
    public void Kenrith_has_a_gift_of_each_color()
    {
        var game = Open();
        var kenrith = Play(game, "Kenrith, the Returned King", "{4}{W}");
        var giant = Put(game, Giant, P1);
        Pay(game, kenrith, "{R}");
        var late = Put(game, Bear, P0);
        Assert.Equal((true, true, true, false), (Has(game, giant, "Trample"), Has(game, giant, "Haste"), Has(game, kenrith, "Haste"), Has(game, late, "Haste")));
        Want(game, "Hill Giant");
        Pay(game, kenrith, "{1}{G}");
        Assert.Equal(1, Counters(game, giant));
        Want(game, "P1");
        Pay(game, kenrith, "{2}{W}");
        Want(game, "P1");
        Pay(game, kenrith, "{3}{U}");
        Assert.Equal((25, 20, 1, 0), (Life(game, P1), Life(game), Hand(game, P1), Hand(game)));
        var card = Put(game, Bear, P1, Zone.Graveyard);
        Pay(game, kenrith, "{4}{B}");
        Assert.Equal((Zone.Battlefield, P1), (In(game, card), game.State.Object(card).Controller));
        Next(game, P1);
        Assert.False(Has(game, giant, "Trample"));
    }

    [Fact]
    public void Gravewaker_wakes_the_dead_of_your_graveyard_tapped()
    {
        var game = Open();
        var gravewaker = Play(game, "Gravewaker", "{4}{B}{B}");
        Put(game, Giant, P1, Zone.Graveyard);
        Assert.False(Offered(game, gravewaker, "{5}{B}{B}"));
        var bear = Put(game, Bear, P0, Zone.Graveyard);
        Pay(game, gravewaker, "{5}{B}{B}");
        Assert.Equal((Zone.Battlefield, true, true), (In(game, bear), Tapped(game, bear), Has(game, gravewaker, "Flying")));
    }

    [Fact]
    public void Groundskeeper_returns_a_basic_land()
    {
        var game = Open();
        var keeper = Play(game, "Groundskeeper", "{G}");
        Put(game, "Kessig Wolf Run", P0, Zone.Graveyard);
        Put(game, "Forest", P1, Zone.Graveyard);
        Assert.False(Offered(game, keeper, "{1}{G}"));
        var island = Put(game, "Island", P0, Zone.Graveyard);
        Pay(game, keeper, "{1}{G}");
        Assert.Equal(Zone.Hand, In(game, island));
    }

    [Fact]
    public void Hakim_puts_on_an_aura_in_your_upkeep_and_casts_them_off()
    {
        var game = Open();
        var hakim = Play(game, "Hakim, Loreweaver", "{3}{U}{U}");
        var strength = Put(game, "Holy Strength", P0, Zone.Graveyard);
        Assert.False(Offered(game, hakim, "{U}{U}", "return"));
        Next(game, P1, Step.Upkeep);
        Assert.False(Offered(game, hakim, "{U}{U}", "return"));
        Next(game, P0, Step.Upkeep);
        Pay(game, hakim, "{U}{U}", "return");
        Assert.Equal((hakim, "3/6"), (Wearer(game, strength), PT(game, hakim)));
        var second = Put(game, "Holy Strength", P0, Zone.Graveyard);
        Assert.False(Offered(game, hakim, "{U}{U}", "return"));
        game.MoveToZone(second, Zone.Battlefield, P0, attachTo: hakim);
        var bear = Put(game, Bear, P0);
        var elsewhere = Put(game, "Holy Strength", P0, Zone.Hand);
        game.MoveToZone(elsewhere, Zone.Battlefield, P0, attachTo: bear);
        Pay(game, hakim, "{U}{U}{T}", "destroy");
        Assert.Equal(("Graveyard,Graveyard,Battlefield", true), (Zones(game, strength, second, elsewhere), Has(game, hakim, "Flying")));
    }

    [Fact]
    public void Hakim_cant_wear_an_aura_for_lands()
    {
        var game = Open();
        var hakim = Put(game, "Hakim, Loreweaver");
        Put(game, "Forest");
        var growth = Put(game, "Wild Growth", P0, Zone.Graveyard);
        Begin(game, Step.Upkeep);
        Tap(game, game.Find("Forest", Zone.Battlefield).Id);
        Pay(game, hakim, "{U}{U}", "return");
        Assert.Equal(Zone.Graveyard, In(game, growth));
    }

    [Theory]
    [InlineData("Widget")]
    [InlineData("Shock")]
    [InlineData("Divination")]
    public void Keeper_of_the_Cadence_puts_a_card_under_its_owners_library(string name)
    {
        var game = Open();
        var keeper = Play(game, "Keeper of the Cadence", "{4}{U}");
        Put(game, Bear, P0, Zone.Graveyard);
        Put(game, "Glorious Anthem", P1, Zone.Graveyard);
        Assert.False(Offered(game, keeper, "{3}"));
        var card = Put(game, name == "Widget" ? Widget : Named(name), P1, Zone.Graveyard);
        Pay(game, keeper, "{3}");
        Assert.Equal(card, game.P1().Library[^1]);
    }

    [Fact]
    public void Sandman_is_as_large_as_your_lands_and_returns_with_one()
    {
        var game = Open();
        ObjectId[] lands = [.. Enumerable.Range(0, 3).Select(_ => Put(game, "Forest"))];
        Tap(game, lands);
        Put(game, "Forest", P1);
        var sandman = Play(game, "Sandman, Shifting Scoundrel", "{1}{G}{G}");
        Assert.Equal("3/3", PT(game, sandman));
        var (small, big) = (Put(game, Bear, P1), Put(game, Giant, P1));
        Assert.Equal([big], Blockers(game, sandman, small, big));
        Dies(game, sandman);
        Assert.False(Offered(game, sandman, "{3}{G}{G}"));
        var land = Put(game, "Island", P0, Zone.Graveyard);
        Pay(game, sandman, "{3}{G}{G}");
        Assert.Equal(("Battlefield,Battlefield", true, true, "4/4"), (Zones(game, sandman, land), Tapped(game, sandman), Tapped(game, land), PT(game, sandman)));
    }

    [Fact]
    public void Sandman_stays_dead_when_the_land_is_gone()
    {
        var game = Open();
        var sandman = Put(game, "Sandman, Shifting Scoundrel", P0, Zone.Graveyard);
        var land = Put(game, "Island", P0, Zone.Graveyard);
        Put(game, "Forest");
        Tap(game, game.Find("Forest", Zone.Battlefield).Id);
        Pay(game, sandman, "{3}{G}{G}", settle: false);
        game.MoveToZone(land, Zone.Exile);
        Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, sandman));
    }

    // ---- Who may block ---------------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData("Cavern Stomper", "{4}{G}{G}", "{3}{G}", "Small", "Big", false)]
    [InlineData("Tin Street Dodger", "{R}", "{R}", "Small", "Wall", false)]
    [InlineData("Gingerbrute", "{1}", "{1}", "Small", "Haste", false)]
    [InlineData("Sabertooth Alley Cat", "{1}{R}{R}", "{1}{R}", "Small", "Wall", false)]
    [InlineData("Ghirapur Guide", "{2}{G}", "{2}{G}", "Small", "Big", true)]
    [InlineData("Departed Deckhand", "{1}{U}", "{3}{U}", "Small", "Spirit", true)]
    public void Only_some_may_block_it_this_turn(string name, string cost, string mana, string not, string may, bool another)
    {
        var game = Open();
        var it = Play(game, name, cost);
        var attacker = another ? Put(game, Creature("Runner", 1, 1), P0) : it;
        var (barred, free) = (Put(game, Kind(not), P1), Put(game, Kind(may), P1));
        Assert.Equal([barred, free], Blockers(game, attacker, barred, free));
        Want(game, "Runner");
        Pay(game, it, mana, "block");
        Assert.Equal([free], Blockers(game, attacker, barred, free));
        Next(game, P1);
        Next(game, P0);
        Assert.Equal([barred, free], Blockers(game, attacker, barred, free));
    }

    [Fact]
    public void Sabertooth_Alley_Cats_blockers_with_defender_only()
    {
        var game = Open();
        var cat = Put(game, "Sabertooth Alley Cat");
        ToBlocks(game, []);
        Assert.True(game.State.Object(cat).Attacking);
    }

    [Fact]
    public void Departed_Deckhand_is_blocked_by_spirits_and_departs_when_targeted()
    {
        var game = Open();
        var deckhand = Put(game, "Departed Deckhand");
        var (bear, spirit) = (Put(game, Bear, P1), Put(game, Kind("Spirit"), P1));
        Assert.Equal([spirit], Blockers(game, deckhand, bear, spirit));
        Assert.False(Offered(game, deckhand, "{3}{U}"));
        Want(game, "Departed Deckhand");
        Cast(game, "Giant Growth", settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal(Zone.Graveyard, In(game, deckhand));
    }

    [Fact]
    public void Cavern_Stomper_scries_two()
    {
        var game = Open();
        ObjectId[] top = [Top(game, "Shock"), Top(game, "Opt")];
        Want(game, "Opt|Shock");
        Play(game, "Cavern Stomper", "{4}{G}{G}");
        Assert.Equal(top.ToHashSet(), game.P0().Library.TakeLast(2).ToHashSet());
    }

    [Fact]
    public void Gingerbrute_and_Tin_Street_Dodger_are_hasty_and_one_is_food()
    {
        var game = Open();
        Fight(game, [Cast(game, "Tin Street Dodger")]);
        Assert.Equal(19, Life(game, P1));
        game = Open();
        var brute = Cast(game, "Gingerbrute");
        Fight(game, [brute]);
        Assert.Equal(19, Life(game, P1));
        Untap(game, brute);
        Pay(game, brute, "{2}{T}", "3 life");
        Assert.Equal((23, Zone.Graveyard), (Life(game), In(game, brute)));
    }

    [Fact]
    public void Auriok_Siege_Sled_picks_its_blocker_or_bars_it()
    {
        var game = Open();
        var sled = Play(game, "Auriok Siege Sled", "{6}");
        var robot = Put(game, Robot, P1);
        var bear = Put(game, Bear, P1);
        Want(game, "Robot");
        Pay(game, sled, "{1}", "blocks this creature");
        Assert.Equal("Auriok Siege Sled,Robot", Offered(game));
        ToBlocks(game, [sled]);
        Assert.Equal((sled, null), (game.State.Object(robot).Blocking, game.State.Object(bear).Blocking));
        game.Emit(new CombatEnded());
        Untap(game, sled);
        game.Emit(new StepBegan(Step.Main2, P0));
        Want(game, "Robot");
        Pay(game, sled, "{1}", "can't block");
        Assert.Equal([bear], Blockers(game, sled, robot, bear));
        var other = Put(game, Bear, P0);
        Assert.Equal([robot], Blockers(game, other, robot));
        Next(game, P1);
        Next(game, P0);
        Assert.Equal([robot], Blockers(game, sled, robot));
    }

    [Theory]
    [InlineData("Goblin", true)]
    [InlineData("Orc", true)]
    [InlineData("Pirate", true)]
    [InlineData("Bear", false)]
    public void Corsairs_of_Umbar_slip_their_kind_past_blockers(string type, bool fits)
    {
        var game = Open();
        var corsairs = Play(game, "Corsairs of Umbar", "{3}{U}");
        var runner = Put(game, Creature("Runner", 1, 1, type), P0);
        var giant = Put(game, Giant, P1);
        Want(game, "Runner");
        Pay(game, corsairs, "{2}{U}");
        Assert.Equal(fits ? [] : [giant], Blockers(game, runner, giant));
    }

    [Fact]
    public void Corsairs_of_Umbar_amass_three_orcs()
    {
        var game = Open();
        var corsairs = Put(game, "Corsairs of Umbar");
        Hit(game, corsairs, P1, 3, combat: false);
        Assert.Empty(Tokens(game));
        Fight(game, [corsairs]);
        var army = Assert.Single(Tokens(game)).Id;
        Assert.Equal(("3/3 Black Creature Army Orc", 3), (Looks(game, army), Counters(game, army)));
        Untap(game, corsairs);
        Fight(game, [corsairs]);
        Assert.Equal(6, Counters(game, Assert.Single(Tokens(game)).Id));
    }

    [Fact]
    public void Chainwhip_Cyclops_keeps_a_creature_from_blocking()
    {
        var game = Open();
        var cyclops = Play(game, "Chainwhip Cyclops", "{4}{R}");
        var (giant, bear) = (Put(game, Giant, P1), Put(game, Bear, P1));
        Want(game, "Hill Giant");
        Pay(game, cyclops, "{3}{R}");
        Assert.Equal([bear], Blockers(game, cyclops, giant, bear));
        Next(game, P1);
        Next(game, P0);
        Assert.Equal([giant], Blockers(game, cyclops, giant));
    }

    [Fact]
    public void Manacles_of_Decay_hold_wither_and_bar()
    {
        var game = Open();
        var giant = Put(game, Giant, P1);
        var manacles = Play(game, "Manacles of Decay", "{1}{W}");
        var bear = Put(game, Bear, P0);
        Assert.Equal([giant], Blockers(game, bear, giant));
        Pay(game, manacles, "{R}");
        Assert.Empty(Blockers(game, bear, giant));
        Pay(game, manacles, "{B}");
        Assert.Equal("2/2", PT(game, giant));
        Next(game, P1);
        Assert.Equal("3/3", PT(game, giant));
        Fight(game, [giant]);
        Assert.Equal(20, Life(game));
        Next(game, P0);
        Assert.Equal([giant], Blockers(game, bear, giant));
    }

    [Fact]
    public void Immobilizer_Eldrazi_stops_the_tougher_than_strong()
    {
        var game = Open();
        var eldrazi = Play(game, "Immobilizer Eldrazi", "{1}{R}");
        Assert.Equal("2/1 Colorless Creature Drone Eldrazi", Looks(game, eldrazi));
        var tough = Put(game, Creature("Tough", 2, 3), P1);
        var even = Put(game, Bear, P1);
        Assert.Equal((false, false), (Offered(game, eldrazi, "{U}{U}{U}"), Offered(game, eldrazi, "{2}")));
        Pay(game, eldrazi, "{2}{C}", x: true);
        Assert.Equal([even], Blockers(game, eldrazi, tough, even));
        Count(game, even, "+0/+1", 1);
        Count(game, tough, "+1/+0", 1);
        Assert.Equal([tough], Blockers(game, eldrazi, tough, even));
        Next(game, P1);
        Next(game, P0);
        Assert.Equal([tough, even], Blockers(game, eldrazi, tough, even));
    }

    [Fact]
    public void Lesser_Werewolf_trades_its_power_for_their_toughness()
    {
        var game = Open();
        var wolf = Play(game, "Lesser Werewolf", "{3}{B}");
        var giant = Put(game, Giant, P1);
        Assert.False(Offered(game, wolf, "{B}"));
        Combat(game, Step.BeginCombat, [wolf], (giant, wolf));
        Combat(game, Step.DeclareAttackers, [wolf], (giant, wolf));
        Assert.False(Offered(game, wolf, "{B}"));
        Combat(game, Step.DeclareBlockers, [wolf], (giant, wolf));
        Pay(game, wolf, "{B}");
        Assert.Equal(("1/4", "3/2", 1), (PT(game, wolf), PT(game, giant), Counters(game, giant, "-0/-1")));
        Pay(game, wolf, "{B}");
        Pay(game, wolf, "{B}");
        Assert.Equal(("0/4", "3/1"), (PT(game, wolf), PT(game, giant)));
        Next(game, P1);
        Assert.Equal(("2/4", "3/1"), (PT(game, wolf), PT(game, giant)));
    }

    // ---- Conditions and stages ---------------------------------------------------------------------------------------------------

    [Fact]
    public void Idle_Thoughts_draws_only_for_an_empty_hand()
    {
        var game = Open();
        var thoughts = Play(game, "Idle Thoughts", "{3}{U}");
        Pay(game, thoughts, "{2}");
        Assert.Equal(1, Hand(game));
        Pay(game, thoughts, "{2}");
        Assert.Equal(1, Hand(game));
    }

    [Fact]
    public void Iron_Man_Armor_is_worn_or_walks_alone()
    {
        var game = Open();
        var bear = Put(game, Bear, P0);
        var armor = Play(game, "Iron Man Armor", "{3}");
        Assert.Equal((bear, "4/3", true), (Wearer(game, armor), PT(game, bear), Has(game, bear, "Flying")));
        Put(game, Widget, P0);
        Put(game, Widget, P1);
        Pay(game, armor, "{2}", "becomes");
        Assert.Equal(("2/2 Colorless Artifact Creature Construct Equipment Hero", true, null), (Looks(game, armor), Has(game, armor, "Flying"), Wearer(game, armor)));
        Assert.Equal("2/2", PT(game, bear));
        Pay(game, armor, "{2}", "becomes");
        Assert.Equal("2/2", PT(game, armor));
        Next(game, P1);
        Next(game, P0);
        Assert.Equal("Colorless Artifact Equipment", Looks(game, armor));
        Pay(game, armor, "{2}", "equip {");
        Assert.Equal(("4/3", bear), (PT(game, bear), Wearer(game, armor)));
    }

    [Theory]
    [InlineData("{G}", "{1}{W}{W}", "{3}{G}{G}{W}")]
    [InlineData("{W}", "{1}{G}{W}", "{3}{W}{W}{W}")]
    public void Figure_of_Fable_becomes_scout_soldier_and_avatar(string first, string second, string third)
    {
        var game = Open();
        var figure = Play(game, "Figure of Fable", first);
        Pay(game, figure, second, "soldier with");
        Assert.Equal("1/1 Green White Creature Kithkin", Looks(game, figure).Replace("White Green", "Green White"));
        Pay(game, figure, first, "scout with");
        Next(game, P1);
        Assert.Equal(("2/3", "Kithkin Scout"), (PT(game, figure), string.Join(" ", Now(game, figure).Subtypes.Order())));
        Pay(game, figure, third, "avatar");
        Assert.Equal("2/3", PT(game, figure));
        Pay(game, figure, second, "soldier with");
        Assert.Equal(("4/5", "Kithkin Soldier"), (PT(game, figure), string.Join(" ", Now(game, figure).Subtypes.Order())));
        Assert.False(Shielded(game, figure, "Red"));
        Pay(game, figure, third, "avatar");
        Next(game, P0);
        Assert.Equal(("7/8", "Avatar Kithkin"), (PT(game, figure), string.Join(" ", Now(game, figure).Subtypes.Order())));
        Assert.True(Shielded(game, figure, "Red"));
        Assert.Empty(Blockers(game, figure, Put(game, Giant, P1)));
        var mine = Put(game, Giant, P0);
        Hit(game, mine, figure, 1);
        Assert.Equal(1, game.State.Object(figure).Damage);
    }

    [Theory]
    [InlineData("{1}{W}", "{2}{W}{B}", "{3}{B}{B}{B}")]
    [InlineData("{1}{B}", "{2}{B}{B}", "{3}{W}{W}{B}")]
    public void Warden_of_the_First_Tree_becomes_warrior_and_spirit(string first, string second, string third)
    {
        var game = Open();
        var warden = Play(game, "Warden of the First Tree", "{G}");
        string Types() => string.Join(" ", Now(game, warden).Subtypes.Order());
        Pay(game, warden, second, "lifelink");
        Pay(game, warden, third, "five");
        Assert.Equal(("1/1", "Human", false), (PT(game, warden), Types(), Has(game, warden, "Lifelink")));
        Pay(game, warden, first, "3/3");
        Next(game, P1);
        Assert.Equal(("3/3", "Human Warrior"), (PT(game, warden), Types()));
        Pay(game, warden, third, "five");
        Assert.Equal("3/3", PT(game, warden));
        Pay(game, warden, second, "lifelink");
        Next(game, P0);
        Assert.Equal(("3/3", "Human Spirit Warrior", true, true), (PT(game, warden), Types(), Has(game, warden, "Trample"), Has(game, warden, "Lifelink")));
        Pay(game, warden, third, "five");
        Assert.Equal((5, "8/8"), (Counters(game, warden), PT(game, warden)));
    }
}
