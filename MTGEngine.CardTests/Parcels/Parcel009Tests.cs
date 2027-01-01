namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 009: permanents that are sacrificed for what they do, from the Skullbombs and Puzzleknots to the Crowns and the bodyguards.</summary>
public sealed class Parcel009Tests : CardPlay
{
    static CardDefinition Plain(string name, string cost, string type, string subtype = null) => Thing(name, cost, type.Split(' ')) with { Power = null, Toughness = null, Subtypes = subtype is null ? [] : [subtype] };

    static CardDefinition Relic(string name = "Relic", string cost = "{1}") => Plain(name, cost, "Artifact");

    static CardDefinition Idol(string name = "Idol", string cost = "{1}") => Plain(name, cost, "Enchantment");

    static ObjectId Mine(Game game, string name = "Mine", int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}") => Put(game, Creature(name, power, toughness, type, cost), P0);

    static ObjectId Foe(Game game, string name = "Foe", int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}") => Put(game, Creature(name, power, toughness, type, cost), P1);

    static ObjectId Flyer(Game game, string name = "Flyer", int toughness = 2, PlayerId? of = null)
    {
        var card = Creature(name, 2, toughness);
        return Put(game, card with { Keywords = card.Keywords.Add("Flying") }, of ?? P1);
    }

    static ObjectId Bury(Game game, CardDefinition card, PlayerId? of = null) => Put(game, card, of ?? P0, Zone.Graveyard);

    static ObjectId Hold(Game game, CardDefinition card, PlayerId? of = null) => Put(game, card, of ?? P0, Zone.Hand);

    static ObjectId Shelve(Game game, CardDefinition card, PlayerId? of = null) => Put(game, card, of ?? P0, Zone.Library);

    static ObjectId Land(Game game, string name, PlayerId? of = null)
    {
        var id = Put(game, name, of);
        game.Emit(new Tapped(id));
        return id;
    }

    /// <summary>Puts cards on top of a library, the first named topmost.</summary>
    static ObjectId[] Deck(Game game, params CardDefinition[] cards)
    {
        var ids = cards.Reverse().Select(x => Top(game, x)).ToList();
        ids.Reverse();
        return [.. ids];
    }

    static ObjectId Wear(Game game, string aura, ObjectId on, PlayerId? by = null)
    {
        var id = Put(game, aura, by, Zone.Hand);
        game.MoveToZone(id, Zone.Battlefield, by ?? P0, attachTo: on);
        Settle(game);
        return id;
    }

    static void Make(Game game, string token, int count = 1, PlayerId? of = null)
    {
        for (var i = 0; i < count; i++)
            game.CreateToken(new TokenSpec(Predefined: token), of ?? P0);
        Settle(game);
    }

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static string Damages(Game game, params ObjectId[] ids) => string.Join(" ", ids.Select(x => Damage(game, x)));

    static PlayerId Whose(Game game, ObjectId id) => game.State.Object(id).Controller;

    static string PTs(Game game, params ObjectId[] ids) => string.Join(" ", ids.Select(x => PT(game, x)));

    static string Lives(Game game) => $"{Life(game)}:{Life(game, P1)}";

    static string Hands(Game game) => $"{Hand(game)}:{Hand(game, P1)}";

    static int Buried(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Graveyard.Count;

    static string Words(Game game, ObjectId id, params string[] keywords) => string.Join(",", keywords.Where(x => Has(game, id, x)));

    /// <summary>What each token of a player is, "2/2 Black Creature Zombie", in order.</summary>
    static string Made(Game game, PlayerId? of = null) => string.Join("; ", Tokens(game, of).Select(x => Looks(game, x.Id)).Order());

    static bool Shuffled(Game game, PlayerId? whose = null) => game.Log.OfType<LibraryShuffled>().Any(x => x.Player == (whose ?? P0) && x.EffectOf is not null);

    static bool Showed(Game game, ObjectId card) => game.Log.OfType<Revealed>().Any(x => x.Objects.Contains(card));

    static string OnTop(Game game, int count = 1, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Library.Take(count).Select(x => game.State.Object(x).Card.Name));

    /// <summary>How many cards were looked at in each scry (or surveil).</summary>
    static string Scried(Game game, bool surveil = false) => string.Join(",", game.Log.OfType<Scryed>().Where(x => x.Surveil == surveil).Select(x => x.Top.Count + x.Bottom.Count));

    /// <summary>From now on this player answers so.</summary>
    static void Wants(Game game, string wants = "", PlayerId? who = null, string no = null, int? number = null, string says = null, bool yes = true, bool few = false) =>
        Answers(game, new Do(wants, no, number, says, yes, few), who);

    static void Answers(Game game, IDecisionMaker agent, PlayerId? who = null)
    {
        var at = (who ?? P0).Value;
        ((IDecisionMaker[])typeof(Game).GetField("_agents", Hidden).GetValue(game))[at] = agent;
        _agents.GetValue(game, _ => [])[at] = agent;
    }

    /// <summary>Answers each choice of targets in turn with the next of these names, "" being none.</summary>
    sealed class Aims(params string[] wants) : IDecisionMaker
    {
        readonly Queue<string> _wants = new(wants);

        public DecisionResponse Decide(GameState state, Decision decision) =>
            new Do(decision is ChooseTargets && _wants.Count > 0 ? _wants.Dequeue() : "", few: true).Decide(state, decision);
    }

    /// <summary>Uses an ability for exactly its mana, its source being sacrificed as it is paid.</summary>
    static void Give(Game game, ObjectId it, string mana, string text = "", bool settle = true, bool x = false, PlayerId? by = null)
    {
        Pay(game, it, mana, text, by, settle: false, x: x);
        Assert.NotEqual(Zone.Battlefield, In(game, it));
        if (settle)
            Settle(game);
    }

    /// <summary>Casts a card from the hand with just this mana, all of which it must take: what X or sunburst is for.</summary>
    static ObjectId Spending(Game game, string name, string mana)
    {
        var card = Put(game, name, P0, Zone.Hand);
        Assert.True(Castable(game, card, mana), "not castable");
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card && x.Alternative == -1), P0);
        Assert.Equal(0, game.P0().Pool.Total);
        Settle(game);
        game.Emit(new SummoningSicknessCleared(P0));
        return card;
    }

    /// <summary>The other player casts a card in any step of any turn.</summary>
    static ObjectId Theirs(Game game, CardDefinition card, bool settle = true) => Cast(game, card with { Keywords = card.Keywords.Add("Flash") }, P1, settle: settle);

    /// <summary>Goes as far as the declared attack; <see cref="Finish"/> fights it out.</summary>
    static void Charge(Game game, params ObjectId[] attackers)
    {
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers })
            Combat(game, step, attackers);
        Assert.All(attackers, x => Assert.True(game.State.Object(x).Attacking));
    }

    static void Meet(Game game, params (ObjectId Blocker, ObjectId Attacker)[] blocks)
    {
        Combat(game, Step.DeclareBlockers, [], blocks);
        Assert.All(blocks, x => Assert.Equal(x.Attacker, game.State.Object(x.Blocker).Blocking));
    }

    static void Finish(Game game)
    {
        foreach (var step in new[] { Step.CombatDamage, Step.EndCombat })
            Combat(game, step, []);
        game.Emit(new CombatEnded());
    }

    static bool Attacks(Game game, ObjectId attacker)
    {
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers })
            Combat(game, step, [attacker]);
        var attacks = game.State.Object(attacker).Attacking;
        game.Emit(new CombatEnded());
        game.Emit(new Untapped(attacker));
        return attacks;
    }

    /// <summary>Whether these creatures of the other player may all block an attacker.</summary>
    static bool Blocks(Game game, ObjectId attacker, params ObjectId[] blockers)
    {
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers })
            Combat(game, step, [attacker], [.. blockers.Select(x => (x, attacker))]);
        Assert.True(game.State.Object(attacker).Attacking, "didn't attack");
        var blocked = blockers.All(x => game.State.Object(x).Blocking == attacker);
        game.Emit(new CombatEnded());
        game.Emit(new Untapped(attacker));
        return blocked;
    }

    static string Pooled(Game game, PlayerId? of = null)
    {
        var pool = game.State.Player(of ?? P0).Pool;
        return string.Concat(Colors.All.Select(x => string.Concat(Enumerable.Repeat(ManaCost.Symbol(x), pool.Of(x))))) + new string('C', pool.Colorless);
    }

    /// <summary>Makes mana of a source with this much in the pool, nothing using the stack: what is in the pool then, or null if it can't.</summary>
    static string Makes(Game game, ObjectId source, Color? color = null, string mana = "", string text = "add")
    {
        Pool(game, mana);
        game.TapsForManaByHand = [P0];
        game.Emit(new PriorityGiven(P0));
        var actions = game.LegalActions(P0);
        var action = (LegalAction)actions.OfType<TapForMana>().FirstOrDefault(x => x.Source == source && x.Color == color)
            ?? actions.OfType<ActivateAbility>().FirstOrDefault(x => x.Source == source && x.Text.Contains(text, StringComparison.OrdinalIgnoreCase));
        if (action is not null)
            game.Take(action, P0);
        game.TapsForManaByHand = [];
        if (action is not null)
            Assert.Empty(game.State.Stack);
        return action is null ? null : Pooled(game);
    }

    static void Roll(Game game, int number)
    {
        while (game.Rng.Copy().Next(1, 21) != number) game.Rng.Next(1, 21);
    }

    static void Toss(Game game, bool won)
    {
        while (game.Rng.Copy().Next(2) == 0 != won) game.Rng.Next();
    }

    /// <summary>A land played that comes tapped and makes one color of mana; untapped for what follows.</summary>
    static ObjectId Slow(Game game, string name, string makes)
    {
        var it = PlayLand(game, name);
        Assert.True(Tapped(game, it));
        Assert.Equal(makes, TapsFor(game, it));
        game.Emit(new Untapped(it));
        return it;
    }

    /// <summary>Whether a destroying blow only taps this creature, and the next one buries it.</summary>
    static bool RegeneratesOnce(Game game, ObjectId by, ObjectId id)
    {
        Hit(game, by, id, 9);
        var lives = In(game, id) == Zone.Battlefield && Tapped(game, id) && Damage(game, id) == 0;
        Hit(game, by, id, 9);
        return lives && In(game, id) == Zone.Graveyard;
    }

    [Fact]
    public void Hoarders_Overflow_gains_a_stash_as_it_enters_and_with_the_fourth_mana_spent_each_turn()
    {
        var game = Start();
        var it = Play(game, "Hoarder's Overflow", "{1}{R}");
        Assert.Equal(1, Counters(game, it, "stash"));
        Cast(game, Creature("One", cost: "{W}"));
        Theirs(game, Creature("Theirs", cost: "{3}{G}"));
        Assert.Equal(1, Counters(game, it, "stash"));
        Cast(game, Creature("Two", cost: "{1}{W}"));
        Assert.Equal(2, Counters(game, it, "stash"));
        Cast(game, Creature("Three", cost: "{3}{G}"));
        Assert.Equal(2, Counters(game, it, "stash"));
        Next(game, P0);
        Cast(game, Creature("Four", cost: "{3}{G}"));
        Assert.Equal(3, Counters(game, it, "stash"));
    }

    [Theory]
    [InlineData(3)]
    [InlineData(0)]
    public void Hoarders_Overflow_trades_your_hand_for_as_many_cards_as_it_stashed(int stash)
    {
        var game = Start();
        var it = Enter(game, "Hoarder's Overflow");
        Count(game, it, "stash", stash - 1);
        ObjectId[] held = [Hold(game, Creature("A")), Hold(game, Creature("B")), Hold(game, Creature("Theirs"), P1)];
        Give(game, it, "{1}{R}");
        Assert.Equal(("Graveyard,Graveyard,Hand", $"{stash}:1"), (Zones(game, held), Hands(game)));
    }

    [Theory]
    [InlineData(0, "{6}{R}")]
    [InlineData(2, "{4}{R}")]
    [InlineData(8, "{R}")]
    public void Vindictive_Flamestoker_oils_up_with_noncreature_spells_and_gives_four_new_cards(int spells, string mana)
    {
        var game = Start();
        var it = Play(game, "Vindictive Flamestoker", "{R}");
        for (var i = 0; i < spells; i++) Cast(game, Relic());
        Cast(game, Creature("Hound"));
        Theirs(game, Relic());
        Assert.Equal(spells, Counters(game, it, "oil"));
        var held = Hold(game, Creature("Junk"));
        Give(game, it, mana);
        Assert.Equal((Zone.Graveyard, "4:0"), (In(game, held), Hands(game)));
    }

    [Theory]
    [InlineData("Discordant Dirge", "{3}{B}{B}", "verse")]
    [InlineData("War Dance", "{G}", "verse")]
    [InlineData("Lilting Refrain", "{1}{U}", "verse")]
    [InlineData("Golden Urn", "{1}", "charge")]
    [InlineData("Legacy's Allure", "{U}{U}", "treasure")]
    public void Discordant_Dirge_War_Dance_Lilting_Refrain_Golden_Urn_and_Legacys_Allure_may_gain_a_counter_in_your_upkeep(string name, string cost, string kind)
    {
        var game = Start();
        var it = Play(game, name, cost);
        Next(game, P1, Step.Upkeep);
        Assert.Equal(0, Counters(game, it, kind));
        Next(game, P0, Step.Upkeep);
        Assert.Equal(1, Counters(game, it, kind));
        Wants(game, yes: false);
        Next(game, P0, Step.Upkeep);
        Assert.Equal(1, Counters(game, it, kind));
    }

    [Theory]
    [InlineData(2, "A|B|C", "Graveyard,Graveyard,Hand")]
    [InlineData(2, "B", "Hand,Graveyard,Hand")]
    [InlineData(0, "A|B|C", "Hand,Hand,Hand")]
    public void Discordant_Dirge_takes_up_to_a_card_for_each_verse(int verses, string wants, string zones)
    {
        var game = Start(new Do(wants, few: true), new Do("C"));
        var it = Enter(game, "Discordant Dirge");
        Count(game, it, "verse", verses);
        ObjectId[] held = [Hold(game, Creature("A"), P1), Hold(game, Cards.Basic("Plains") with { Name = "B" }, P1), Hold(game, Creature("C"), P1)];
        Hold(game, Creature("Mine"));
        Give(game, it, "{B}");
        Assert.Equal((zones, 1), (Zones(game, held), Hand(game)));
        Assert.All(held.Where(x => In(game, x) == Zone.Hand), x => Assert.True(game.State.Object(x).IsKnownTo(P0)));
    }

    [Fact]
    public void Metalspinners_Puzzleknot_draws_for_a_life_twice()
    {
        var game = Start();
        var it = Play(game, "Metalspinner's Puzzleknot", "{2}");
        Assert.Equal(("19:20", "1:0"), (Lives(game), Hands(game)));
        Give(game, it, "{2}{B}");
        Assert.Equal(("18:20", "2:0"), (Lives(game), Hands(game)));
    }

    [Theory]
    [InlineData("P1", 39, 37)]
    [InlineData("P0", 36, 40)]
    public void Vessel_of_Paramnesia_mills_three_and_draws(string who, int mine, int theirs)
    {
        var game = Start(new Do(who));
        var it = Play(game, "Vessel of Paramnesia", "{1}{U}");
        Give(game, it, "{U}");
        Assert.Equal((mine, theirs, "1:0", who == "P1" ? 3 : 0, who == "P1" ? 1 : 4), (Library(game), Library(game, P1), Hands(game), Buried(game, P1), Buried(game)));
    }

    [Theory]
    [InlineData("Basilica Skullbomb")]
    [InlineData("Furnace Skullbomb")]
    public void Basilica_and_Furnace_Skullbomb_draw_for_1(string name)
    {
        var game = Start();
        var it = Play(game, name, "{1}");
        Give(game, it, "{1}");
        Assert.Equal("1:0", Hands(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Basilica_Skullbomb_raises_your_creature_and_draws_if_it_is_still_there(bool there)
    {
        var game = Start(new Do("Foe|Mine"));
        var it = Play(game, "Basilica Skullbomb", "{1}");
        Foe(game);
        Assert.False(Offered(game, it, "{2}{W}", "gets"));
        var mine = Mine(game);
        OnlyAsASorcery(game, it, "{2}{W}", "gets");
        Give(game, it, "{2}{W}", "gets", settle: false);
        if (!there) game.MoveToZone(mine, Zone.Graveyard);
        Settle(game);
        Assert.Equal(there ? 1 : 0, Hand(game));
        if (!there) return;
        Assert.Equal(("4/4", true), (PT(game, mine), Has(game, mine, "Flying")));
        Next(game, P1);
        Assert.Equal(("2/2", false), (PT(game, mine), Has(game, mine, "Flying")));
    }

    [Theory]
    [InlineData("Mine", true)]
    [InlineData("Mine", false)]
    [InlineData("Relic", true)]
    public void Furnace_Skullbomb_oils_your_artifact_or_creature_and_draws_if_it_is_still_there(string aim, bool there)
    {
        var game = Start(new Do("Foe|Idol|" + aim));
        var it = Play(game, "Furnace Skullbomb", "{1}");
        Foe(game);
        Put(game, Idol(), P0);
        var mine = Put(game, aim == "Mine" ? Creature("Mine") : Relic(), P0);
        OnlyAsASorcery(game, it, "{1}{R}", "oil");
        Give(game, it, "{1}{R}", "oil", settle: false);
        if (!there) game.MoveToZone(mine, Zone.Graveyard);
        Settle(game);
        Assert.Equal((there ? 1 : 0, there ? 2 : 0), (Hand(game), Counters(game, mine, "oil")));
    }

    [Theory]
    [InlineData("", "P0 P1")]
    [InlineData("before", "P1 P1")]
    [InlineData("after", "P0 P1")]
    public void Smelt_Ward_Ignus_borrows_a_creature_with_power_3_or_less(string grown, string whose)
    {
        var game = Start(new Do("Big|Foe"));
        var it = Play(game, "Smelt-Ward Ignus", "{1}{R}");
        Foe(game, "Big", 4, 4);
        var foe = Foe(game, "Foe", 3, 3);
        game.Emit(new Tapped(foe));
        OnlyAsASorcery(game, it, "{2}{R}");
        Give(game, it, "{2}{R}", settle: false);
        if (grown == "before") Count(game, foe, "+1/+1", 1);
        Settle(game);
        if (grown == "after") Count(game, foe, "+1/+1", 1);
        var now = Whose(game, foe);
        Assert.Equal((grown == "before", grown != "before"), (Tapped(game, foe), Has(game, foe, "Haste")));
        if (grown != "before") Assert.True(Attacks(game, foe));
        Next(game, P1);
        Assert.Equal((whose, false), ($"P{now.Value} P{Whose(game, foe).Value}", Has(game, foe, "Haste")));
    }

    [Fact]
    public void Woodweavers_Puzzleknot_gives_3_life_and_3_energy_twice()
    {
        var game = Start();
        var it = Play(game, "Woodweaver's Puzzleknot", "{2}");
        Assert.Equal(("23:20", 3, 0), (Lives(game), game.P0().Energy, game.P1().Energy));
        Give(game, it, "{2}{G}");
        Assert.Equal(("26:20", 6, 0), (Lives(game), game.P0().Energy, game.P1().Energy));
    }

    [Theory]
    [InlineData("P1", "21:19")]
    [InlineData("P0", "20:20")]
    public void Entropic_Eidolon_drains_one_and_comes_back_for_a_multicolored_spell(string who, string lives)
    {
        var game = Start(new Do(who));
        var it = Play(game, "Entropic Eidolon", "{3}{B}");
        Give(game, it, "{B}");
        Assert.Equal((lives, who == "P0" ? 1 : 0), (Lives(game), game.P0().LifeLostThisTurn));
        Cast(game, Creature("Plain", cost: "{W}"));
        Theirs(game, Creature("Gold", cost: "{W}{U}"));
        Assert.Equal(Zone.Graveyard, In(game, it));
        Wants(game, yes: false);
        Cast(game, Creature("Gold", cost: "{W}{U}"));
        Assert.Equal(Zone.Graveyard, In(game, it));
        Wants(game);
        Cast(game, Creature("Gold", cost: "{W}{U}"));
        Assert.Equal(Zone.Hand, In(game, it));
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 0)]
    public void Return_of_the_Mole_Man_may_mill_two_for_a_land_of_yours(bool yes, int milled)
    {
        var game = Start(new Do(yes: yes));
        Play(game, "Return of the Mole Man", "{1}{G}");
        Put(game, "Plains", P1);
        Settle(game);
        Assert.Equal((0, 0), (Buried(game), Buried(game, P1)));
        PlayLand(game, "Forest");
        Assert.Equal((milled, 40 - milled, 0), (Buried(game), Library(game), Buried(game, P1)));
    }

    [Fact]
    public void Return_of_the_Mole_Man_makes_a_Moloid_for_each_permanent_card_itself_among_them()
    {
        var game = Start();
        var it = Enter(game, "Return of the Mole Man");
        Bury(game, Creature("Dead"));
        Bury(game, Cards.Basic("Forest"));
        Bury(game, Named("Shock"));
        Bury(game, Named("Divination"));
        Bury(game, Creature("Theirs"), P1);
        OnlyAsASorcery(game, it, "{5}{G}");
        Give(game, it, "{5}{G}");
        Assert.Equal("1/1 Green Creature Minion; 1/1 Green Creature Minion; 1/1 Green Creature Minion", Made(game));
        Assert.All(Tokens(game), x => Assert.Equal("Moloid", x.Card.Name, ignoreCase: true));
        var tokens = Tokens(game);
        game.Emit(new SummoningSicknessCleared(P0));
        Fight(game, [tokens[0].Id, tokens[1].Id]);
        Assert.Equal((38, 7), (Library(game), Buried(game)));
        Wants(game, yes: false);
        Begin(game, Step.Main2);
        Fight(game, [tokens[2].Id]);
        Assert.Equal(38, Library(game));
    }

    [Theory]
    [InlineData(true, "Graveyard,Hand,Graveyard,Graveyard,Library", 2)]
    [InlineData(false, "Graveyard,Graveyard,Graveyard,Graveyard,Library", 1)]
    public void Eerie_Gravestone_draws_and_digs_up_a_creature_of_the_four_milled(bool yes, string zones, int hand)
    {
        var game = Start(new Do(yes ? "Old|Relic|Hound" : "", yes: yes, few: !yes));
        Bury(game, Creature("Old"));
        var it = Play(game, "Eerie Gravestone", "{2}");
        Assert.Equal(1, Hand(game));
        var cards = Deck(game, Relic(), Creature("Hound"), Creature("C"), Named("Shock"), Creature("Fifth"));
        Give(game, it, "{1}{B}");
        Assert.Equal((zones, hand), (Zones(game, cards), Hand(game)));
    }

    [Fact]
    public void Enslaved_Dwarf_arms_a_black_creature()
    {
        var game = Start(new Do("Foe|Dark"));
        var it = Play(game, "Enslaved Dwarf", "{R}");
        var foe = Foe(game);
        Assert.False(Offered(game, it, "{R}"));
        var dark = Foe(game, "Dark", cost: "{B}{G}");
        Give(game, it, "{R}");
        Assert.Equal(("3/2 2/2", true, false), (PTs(game, dark, foe), Has(game, dark, "FirstStrike"), Has(game, foe, "FirstStrike")));
        Next(game, P1);
        Assert.Equal(("2/2", false), (PT(game, dark), Has(game, dark, "FirstStrike")));
    }

    [Theory]
    [InlineData("Boggart Forager", "{R}", "{R}", "P1")]
    [InlineData("Boggart Forager", "{R}", "{R}", "P0")]
    [InlineData("Lantern of Insight", "{1}", "{T}", "P1")]
    [InlineData("Lantern of Insight", "{1}", "{T}", "P0")]
    public void Boggart_Forager_and_Lantern_of_Insight_shuffle_a_library(string name, string cost, string mana, string who)
    {
        var game = Start(new Do(who));
        var it = Play(game, name, cost);
        Give(game, it, mana);
        Assert.Equal((who == "P0", who == "P1", 40, 40), (Shuffled(game), Shuffled(game, P1), Library(game), Library(game, P1)));
    }

    [Theory]
    [InlineData("Wizard Replica", "{3}", 2, "")]
    [InlineData("Malevolent Hermit // Benevolent Geist", "{1}{U}", 3, "Hound")]
    [InlineData("Diversion Unit", "{1}{U}", 3, "Hound|Relic")]
    public void Wizard_Replica_Malevolent_Hermit_and_Diversion_Unit_counter_a_spell_unless_its_price_is_paid(string name, string cost, int price, string safe)
    {
        foreach (var (has, pays) in new[] { (price, true), (price, false), (price - 1, true) })
        {
            var game = Start(new Do(), new Do(yes: pays));
            var it = Play(game, name, cost);
            Assert.Equal(!name.StartsWith("Malevolent"), Has(game, it, "Flying"));
            foreach (var other in new[] { "Hound", "Relic" })
            {
                Theirs(game, other == "Hound" ? Creature(other) : Relic(), settle: false);
                Assert.Equal(!safe.Contains(other), Offered(game, it, "{U}"));
                Settle(game);
            }
            Theirs(game, Named("Divination"), settle: false);
            Give(game, it, "{U}", settle: false);
            Pool(game, $"{{{has}}}", P1);
            Settle(game);
            var paid = has == price && pays;
            Assert.Equal((paid ? 2 : 0, paid ? 0 : has), (Hand(game, P1), game.P1().Pool.Total));
        }
    }

    /// <summary>Casts a card from where it lies for exactly this mana, after seeing that less isn't enough.</summary>
    static void Again(Game game, ObjectId card, string mana, bool settle = true)
    {
        List<CastSpell> Ways(string pool)
        {
            Pool(game, pool);
            game.Emit(new PriorityGiven(P0));
            return [.. game.LegalActions(P0).OfType<CastSpell>().Where(x => x.Card == card)];
        }
        Assert.All(TooLittle(mana), x => Assert.Empty(Ways(x)));
        game.Take(Ways(mana).Single(), P0);
        Assert.Equal(0, game.P0().Pool.Total);
        if (settle) Settle(game);
    }

    [Fact]
    public void Benevolent_Geist_comes_from_the_graveyard_and_keeps_your_noncreature_spells_from_being_countered()
    {
        var game = Start();
        var it = Bury(game, Named("Malevolent Hermit // Benevolent Geist"));
        Again(game, it, "{2}{U}");
        Assert.Equal(("2/2 Blue Creature Spirit Wizard", true), (Looks(game, it), Has(game, it, "Flying")));
        ObjectId Countered(CardDefinition card, PlayerId by)
        {
            var spell = by == P0 ? Cast(game, card, settle: false) : Theirs(game, card, settle: false);
            Cast(game, "Counterspell", by == P0 ? P1 : P0);
            return spell;
        }
        ObjectId[] spells = [Countered(Relic(), P0), Countered(Creature("Hound"), P0), Countered(Relic(), P1)];
        Assert.Equal("Battlefield,Graveyard,Graveyard", Zones(game, spells));
        Dies(game, it);
        Assert.Equal(Zone.Exile, In(game, it));
    }

    [Fact]
    public void Benevolent_Geist_is_exiled_when_it_is_countered()
    {
        var game = Start();
        var it = Bury(game, Named("Malevolent Hermit // Benevolent Geist"));
        Again(game, it, "{2}{U}", settle: false);
        Cast(game, "Counterspell", P1);
        Assert.Equal(Zone.Exile, In(game, it));
    }

    [Fact]
    public void Riptide_Chronologist_untaps_one_creature_type()
    {
        var game = Start(new Do(says: "Elf"));
        var it = Play(game, "Riptide Chronologist", "{3}{U}{U}");
        ObjectId[] all = [Mine(game, type: "Elf"), Foe(game, type: "Elf"), Mine(game), Foe(game)];
        foreach (var x in all) game.Emit(new Tapped(x));
        Give(game, it, "{U}");
        Assert.Equal([false, false, true, true], all.Select(x => Tapped(game, x)));
    }

    [Fact]
    public void Mishras_Groundbreaker_makes_a_land_a_creature_for_good()
    {
        var game = Start(new Do("Relic|Plains"));
        var it = Play(game, "Mishra's Groundbreaker", "{4}");
        Put(game, Relic(), P1);
        Assert.False(Offered(game, it));
        var made = Put(game, "Plains", P1);
        Give(game, it, "{T}");
        for (var i = 0; i < 2; i++)
        {
            Assert.Equal(("3/3 Colorless Artifact Creature Land Plains", "W"), (Looks(game, made), TapsFor(game, made)));
            Next(game, P1);
            Next(game, P0);
        }
    }

    [Fact]
    public void Petrified_Field_returns_a_land_card()
    {
        var game = Start(new Do("Dead|Theirs|Marsh"));
        var it = PlayLand(game, "Petrified Field");
        Assert.Equal("C", TapsFor(game, it));
        game.Emit(new Untapped(it));
        ObjectId dead = Bury(game, Creature("Dead")), theirs = Bury(game, Cards.Basic("Plains") with { Name = "Theirs" }, P1);
        Assert.False(Offered(game, it, "", "return"));
        var marsh = Bury(game, Cards.Basic("Swamp") with { Name = "Marsh" });
        Give(game, it, "{T}", "return");
        Assert.Equal(("Graveyard,Graveyard,Hand", Zone.Graveyard), (Zones(game, dead, theirs, marsh), In(game, it)));
    }

    [Fact]
    public void Cephalid_Pathmage_slips_by_and_lets_another_slip_by_this_turn()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Cephalid Pathmage", "{2}{U}");
        ObjectId mine = Mine(game), other = Mine(game, "Other"), foe = Foe(game);
        Assert.Equal((false, true), (Blocks(game, it, foe), Blocks(game, mine, foe)));
        Give(game, it, "{T}");
        Assert.Equal((false, true), (Blocks(game, mine, foe), Blocks(game, other, foe)));
        Next(game, P1);
        Next(game, P0);
        Assert.True(Blocks(game, mine, foe));
    }

    [Theory]
    [InlineData("", false)]
    [InlineData("before", true)]
    [InlineData("after", false)]
    public void Escape_Tunnel_lets_a_creature_with_power_2_or_less_slip_by(string grown, bool blocked)
    {
        var game = Start(new Do("Big|Mine"));
        var it = PlayLand(game, "Escape Tunnel");
        Mine(game, "Big", 3, 3);
        Assert.False(Offered(game, it, "", "can't be blocked"));
        ObjectId mine = Mine(game), foe = Foe(game);
        Give(game, it, "{T}", "can't be blocked", settle: false);
        if (grown == "before") Count(game, mine, "+1/+1", 1);
        Settle(game);
        if (grown == "after") Count(game, mine, "+1/+1", 1);
        Assert.Equal(blocked, Blocks(game, mine, foe));
        Next(game, P1);
        Next(game, P0);
        Assert.True(Blocks(game, mine, foe));
    }

    [Theory]
    [InlineData("Escape Tunnel", "", "search", "Plains", Zone.Battlefield, true)]
    [InlineData("Bountiful Landscape", "", "search", "Island", Zone.Battlefield, true)]
    [InlineData("Bad River", "", "search", "Marsh", Zone.Battlefield, false)]
    [InlineData("Renegade Map", "{1}", "search", "Plains", Zone.Hand, false)]
    public void Escape_Tunnel_Bountiful_Landscape_Bad_River_and_Renegade_Map_find_a_land(string name, string cost, string text, string found, Zone zone, bool tapped)
    {
        var game = Start(new Do("Marsh|Plains|Island|Swamp"));
        var it = cost == "" ? PlayLand(game, name) : Play(game, name, cost);
        Assert.Equal(name is "Bad River" or "Renegade Map", Tapped(game, it));
        ObjectId[] cards = [Shelve(game, Cards.Basic("Swamp") with { Name = "Marsh", Supertypes = [] }), Shelve(game, Cards.Basic("Plains")), Shelve(game, Cards.Basic("Island")), Shelve(game, Cards.Basic("Swamp"))];
        Give(game, it, "{T}", text);
        var got = cards.Single(x => In(game, x) != Zone.Library);
        Assert.Equal((found, zone, tapped, true, 43), (game.State.Object(got).Card.Name, In(game, got), Tapped(game, got), Shuffled(game), Library(game)));
        if (zone == Zone.Hand) Assert.True(Showed(game, got));
    }

    [Fact]
    public void Bountiful_Landscape_makes_colorless_mana_and_cycles()
    {
        var game = Start();
        Assert.Equal("C", TapsFor(game, PlayLand(game, "Bountiful Landscape")));
        var it = Hold(game, Named("Bountiful Landscape"));
        Pay(game, it, "{G}{U}{R}");
        Assert.Equal((Zone.Graveyard, 1), (In(game, it), Hand(game)));
    }

    [Theory]
    [InlineData(2, true)]
    [InlineData(3, false)]
    public void Fabled_Passage_untaps_the_land_if_that_makes_four(int others, bool tapped)
    {
        var game = Start(new Do("Marsh|Plains"));
        for (var i = 0; i < others; i++) Land(game, "Forest");
        for (var i = 0; i < 4; i++) Land(game, "Forest", P1);
        var it = PlayLand(game, "Fabled Passage");
        ObjectId marsh = Shelve(game, Cards.Basic("Swamp") with { Name = "Marsh", Supertypes = [] }), plains = Shelve(game, Cards.Basic("Plains"));
        Give(game, it, "{T}");
        Assert.Equal(("Library,Battlefield", tapped, true), (Zones(game, marsh, plains), Tapped(game, plains), Shuffled(game)));
        Assert.Equal(others, game.State.Battlefield.Count(x => x.Controller == P0 && x.Card.Name == "Forest" && x.Tapped));
    }

    [Fact]
    public void Panic_Spellbomb_keeps_a_creature_from_blocking_this_turn()
    {
        var game = Start(new Do("Foe", yes: false));
        var it = Play(game, "Panic Spellbomb", "{1}");
        ObjectId mine = Mine(game), foe = Foe(game), other = Foe(game, "Other");
        Give(game, it, "{T}");
        Assert.Equal((false, true), (Blocks(game, mine, foe), Blocks(game, mine, other)));
        Next(game, P1);
        Next(game, P0);
        Assert.True(Blocks(game, mine, foe));
    }

    [Theory]
    [InlineData("Panic Spellbomb", "{R}")]
    [InlineData("Nihil Spellbomb", "{B}")]
    public void Panic_and_Nihil_Spellbomb_give_a_card_for_a_mana_whenever_they_die(string name, string mana)
    {
        foreach (var (pool, yes, used, drawn) in new[] { (mana, true, true, 1), (mana, false, true, 0), ("{1}", true, true, 0), (mana, true, false, 1) })
        {
            var game = Start(new Do("Foe|P1", yes: yes));
            Foe(game);
            var it = Enter(game, name);
            if (used) Give(game, it, "{T}", settle: false);
            else game.MoveToZone(it, Zone.Graveyard);
            Pool(game, pool);
            Settle(game);
            Assert.Equal((drawn, 1 - drawn), (Hand(game), game.P0().Pool.Total));
        }
    }

    [Theory]
    [InlineData("P1", "Exile,Graveyard")]
    [InlineData("P0", "Graveyard,Exile")]
    public void Nihil_Spellbomb_exiles_one_graveyard(string who, string zones)
    {
        var game = Start(new Do(who, yes: false));
        var it = Play(game, "Nihil Spellbomb", "{1}");
        ObjectId theirs = Bury(game, Creature("Theirs"), P1), mine = Bury(game, Creature("Mine"));
        Give(game, it, "{T}");
        Assert.Equal((zones, who == "P0" ? Zone.Exile : Zone.Graveyard), (Zones(game, theirs, mine), In(game, it)));
    }

    [Fact]
    public void Daring_Apprentice_counters_any_spell()
    {
        foreach (var card in new[] { Creature("Hound"), Relic(), Named("Divination") })
        {
            var game = Start();
            var it = Play(game, "Daring Apprentice", "{1}{U}{U}");
            Assert.False(Offered(game, it));
            var spell = Theirs(game, card, settle: false);
            Give(game, it, "{T}");
            Assert.Equal((Zone.Graveyard, 0), (In(game, spell), Hand(game, P1)));
        }
    }

    [Theory]
    [InlineData("P1", 0, "20:18", 0)]
    [InlineData("Foe", 2, "20:20", 4)]
    public void Ghitu_Fire_Eater_burns_with_the_power_it_had(string aim, int grown, string lives, int damage)
    {
        var game = Start(new Do(aim));
        var it = Play(game, "Ghitu Fire-Eater", "{2}{R}");
        var foe = Foe(game, "Foe", 2, 9);
        Count(game, it, "+1/+1", grown);
        Give(game, it, "{T}");
        Assert.Equal((lives, damage), (Lives(game), Damage(game, foe)));
    }

    [Theory]
    [InlineData("P1", 3, "20:17", 0)]
    [InlineData("Foe", 2, "20:20", 2)]
    [InlineData("P1", 0, "20:20", 0)]
    public void Magma_Mine_builds_up_pressure_and_blows(string aim, int pressure, string lives, int damage)
    {
        var game = Start(new Do(aim));
        var it = Play(game, "Magma Mine", "{1}");
        var foe = Foe(game, "Foe", 2, 9);
        for (var i = 0; i < pressure; i++) Pay(game, it, "{4}", "put a pressure");
        Assert.Equal(pressure, Counters(game, it, "pressure"));
        Give(game, it, "{T}", "damage");
        Assert.Equal((lives, damage), (Lives(game), Damage(game, foe)));
    }

    [Theory]
    [InlineData("Dive Bomber", "{3}{W}", "{T}", "Mine", "2 0 0")]
    [InlineData("Dive Bomber", "{3}{W}", "{T}", "Foe", "0 2 0")]
    [InlineData("Duergar Assailant", "{R}", "", "Mine", "1 0 0")]
    [InlineData("Duergar Assailant", "{W}", "", "Foe", "0 1 0")]
    public void Dive_Bomber_and_Duergar_Assailant_strike_an_attacker_or_a_blocker(string name, string cost, string mana, string aim, string damages)
    {
        var game = Start(new Do("Idle|" + aim));
        var it = Play(game, name, cost);
        Assert.Equal(name == "Dive Bomber", Has(game, it, "Flying"));
        ObjectId mine = Mine(game, "Mine", 1, 9), foe = Foe(game, "Foe", 1, 9), idle = Foe(game, "Idle", 1, 9);
        Assert.False(Offered(game, it));
        Charge(game, mine);
        Meet(game, (foe, mine));
        Give(game, it, mana);
        Assert.Equal(damages, Damages(game, mine, foe, idle));
    }

    [Fact]
    public void Goblin_Digging_Team_destroys_a_Wall()
    {
        var game = Start(new Do("Foe|Rampart"));
        var it = Play(game, "Goblin Digging Team", "{R}");
        var foe = Foe(game);
        Assert.False(Offered(game, it));
        var wall = Foe(game, "Rampart", 0, 8, "Wall");
        Give(game, it, "{T}");
        Assert.Equal("Battlefield,Graveyard", Zones(game, foe, wall));
    }

    [Fact]
    public void Scourglass_destroys_all_but_artifacts_and_lands_in_your_upkeep()
    {
        var game = Start();
        var it = Play(game, "Scourglass", "{3}{W}{W}");
        ObjectId[] all = [Mine(game), Foe(game), Put(game, Idol(), P1), Enter(game, "Jace Beleren", P1), Put(game, Relic(), P0), Enter(game, "Ornithopter", P1), Land(game, "Forest"), Land(game, "Plains", P1)];
        Assert.False(Offered(game, it));
        Next(game, P1, Step.Upkeep);
        Assert.False(Offered(game, it));
        Next(game, P0, Step.Draw);
        Assert.False(Offered(game, it));
        Next(game, P0, Step.Upkeep);
        Give(game, it, "{T}");
        Assert.Equal("Graveyard,Graveyard,Graveyard,Graveyard,Battlefield,Battlefield,Battlefield,Battlefield", Zones(game, all));
    }

    [Fact]
    public void Mine_Bearer_destroys_an_attacker()
    {
        var game = Start(new Do("Idle|Foe"));
        var it = Play(game, "Mine Bearer", "{2}{W}");
        ObjectId foe = Foe(game), idle = Foe(game, "Idle");
        Next(game, P1);
        Assert.False(Offered(game, it));
        Charge(game, foe);
        Give(game, it, "{T}");
        Assert.Equal("Graveyard,Battlefield", Zones(game, foe, idle));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Skyshooter_destroys_a_flying_attacker_or_blocker(bool attacks)
    {
        var game = Start(new Do("Foe|Idle|Mine|Flyer"));
        var it = Play(game, "Skyshooter", "{1}{G}");
        Assert.True(Has(game, it, "Reach"));
        ObjectId foe = Foe(game), flyer = Flyer(game), idle = Flyer(game, "Idle"), mine = Mine(game), other = Mine(game, "Other");
        Assert.False(Offered(game, it));
        if (attacks)
        {
            Next(game, P1);
            Charge(game, foe, flyer);
        }
        else
        {
            Charge(game, mine, other);
            Meet(game, (foe, mine), (flyer, other));
        }
        Give(game, it, "{T}");
        Assert.Equal("Battlefield,Graveyard,Battlefield,Battlefield", Zones(game, foe, flyer, idle, mine));
    }

    [Fact]
    public void Lilianas_Steward_makes_an_opponent_discard_a_card_of_their_choice()
    {
        var game = Start(new Do("A"), new Do("B"));
        var it = Play(game, "Liliana's Steward", "{B}");
        ObjectId[] held = [Hold(game, Creature("A"), P1), Hold(game, Creature("B"), P1), Hold(game, Creature("Mine"))];
        OnlyAsASorcery(game, it, "");
        Give(game, it, "{T}");
        Assert.Equal("Hand,Graveyard,Hand", Zones(game, held));
    }

    [Theory]
    [InlineData("Foe")]
    [InlineData("Mine")]
    public void Sleeper_Dart_draws_and_keeps_a_creature_tapped_once(string aim)
    {
        var game = Start(new Do(aim));
        var it = Play(game, "Sleeper Dart", "{2}");
        Assert.Equal("1:0", Hands(game));
        ObjectId foe = Foe(game), mine = Mine(game), other = aim == "Foe" ? Foe(game, "Other") : Mine(game, "Other");
        foreach (var x in new[] { foe, mine, other }) game.Emit(new Tapped(x));
        var (slept, who) = aim == "Foe" ? (foe, P1) : (mine, P0);
        Give(game, it, "{T}");
        Assert.True(Tapped(game, slept));
        foreach (var still in new[] { true, false })
            foreach (var turn in new[] { P1, P0 })
            {
                Next(game, turn, Step.Untap);
                Combat(game, Step.Untap, []);
                if (turn == who) Assert.Equal((still, false), (Tapped(game, slept), Tapped(game, other)));
            }
    }

    [Fact]
    public void Lawbringer_exiles_a_red_creature()
    {
        var game = Start(new Do("Foe|Red"));
        var it = Play(game, "Lawbringer", "{2}{W}");
        var foe = Foe(game);
        Assert.False(Offered(game, it));
        var red = Foe(game, "Red", cost: "{R}{G}");
        Give(game, it, "{T}");
        Assert.Equal("Battlefield,Exile", Zones(game, foe, red));
    }

    [Fact]
    public void Soul_Guide_Lantern_exiles_a_card_and_then_an_opponents_graveyard()
    {
        var game = Start(new Do("Ours"));
        ObjectId[] dead = [Bury(game, Creature("A"), P1), Bury(game, Creature("B"), P1), Bury(game, Creature("Ours")), Bury(game, Creature("C"))];
        var it = Play(game, "Soul-Guide Lantern", "{1}");
        Assert.Equal("Graveyard,Graveyard,Exile,Graveyard", Zones(game, dead));
        Give(game, it, "{T}", "exile each");
        Assert.Equal("Exile,Exile,Exile,Graveyard", Zones(game, dead));
    }

    [Fact]
    public void Soul_Guide_Lantern_may_be_a_card_instead()
    {
        var game = Start();
        var dead = Bury(game, Creature("A"), P1);
        var it = Enter(game, "Soul-Guide Lantern");
        var left = Bury(game, Creature("B"), P1);
        Give(game, it, "{1}{T}", "draw");
        Assert.Equal(("Exile,Graveyard", "1:0"), (Zones(game, dead, left), Hands(game)));
    }

    [Theory]
    [InlineData(3, "23:20")]
    [InlineData(0, "20:20")]
    public void Golden_Urn_gives_a_life_for_each_charge(int charges, string lives)
    {
        var game = Start();
        var it = Enter(game, "Golden Urn");
        Count(game, it, "charge", charges);
        Give(game, it, "{T}");
        Assert.Equal(lives, Lives(game));
    }

    [Theory]
    [InlineData(false, "27:16")]
    [InlineData(true, "20:16")]
    public void Tainted_Sigil_gives_back_all_life_lost_this_turn(bool later, string lives)
    {
        var game = Start();
        var foe = Foe(game);
        Hit(game, foe, P0, 2);
        game.Emit(new LifeChanged(P0, -1, "lost"));
        game.Emit(new LifeChanged(P0, 3, "gained"));
        Hit(game, foe, P1, 4);
        var it = Play(game, "Tainted Sigil", "{1}{W}{B}");
        if (later) Next(game, P1);
        Give(game, it, "{T}");
        Assert.Equal(lives, Lives(game));
    }

    [Theory]
    [InlineData("{T}", "4 life", "24:20")]
    [InlineData("{8}{T}", "8 life", "28:20")]
    public void Elixir_of_Vitality_comes_tapped_and_gives_4_or_8_life(string mana, string text, string lives)
    {
        var game = Start();
        var it = Play(game, "Elixir of Vitality", "{4}");
        Assert.True(Tapped(game, it));
        Give(game, it, mana, text);
        Assert.Equal(lives, Lives(game));
    }

    [Theory]
    [InlineData("{2}{G}", 3)]
    [InlineData("", 0)]
    public void Living_Armor_toughens_a_creature_by_its_mana_value(string cost, int value)
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Living Armor", "{4}");
        var foe = Foe(game, cost: cost);
        Give(game, it, "{T}");
        Next(game, P1);
        Assert.Equal((value, $"2/{2 + value}"), (Counters(game, foe, "+0/+1"), PT(game, foe)));
    }

    [Theory]
    [InlineData(3, "UUU")]
    [InlineData(0, "")]
    public void Glittering_Stockpile_makes_red_mana_and_pays_out_its_stash(int stashed, string mana)
    {
        var game = Start(new Do(says: "blue"));
        var it = Play(game, "Glittering Stockpile", "{2}{R}");
        Assert.Equal("Red Artifact Treasure", Looks(game, it));
        for (var i = 1; i <= stashed; i++)
        {
            Assert.Equal(("R", true, i), (Makes(game, it, text: "add {r}"), Tapped(game, it), Counters(game, it, "stash")));
            game.Emit(new Untapped(it));
        }
        Assert.Equal((mana, Zone.Graveyard), (Makes(game, it, text: "any one color"), In(game, it)));
    }

    [Fact]
    public void Quicksand_weakens_an_attacker_on_the_ground()
    {
        var game = Start(new Do("Idle|Flyer|Foe"));
        var it = PlayLand(game, "Quicksand");
        Assert.Equal("C", TapsFor(game, it));
        ObjectId foe = Foe(game, "Foe", 3, 4), idle = Foe(game, "Idle"), flyer = Flyer(game, toughness: 4);
        Next(game, P1);
        Charge(game, flyer);
        Assert.False(Offered(game, it, "", "gets"));
        game.Emit(new CombatEnded());
        game.Emit(new Untapped(flyer));
        Charge(game, foe, flyer);
        Give(game, it, "{T}", "gets");
        Assert.Equal("2/2 2/2 2/4", PTs(game, foe, idle, flyer));
        Next(game, P0);
        Assert.Equal("3/4", PT(game, foe));
    }

    [Fact]
    public void Armor_Thrull_leaves_a_plus_1_plus_2_counter()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Armor Thrull", "{2}{B}");
        ObjectId foe = Foe(game), other = Foe(game, "Other");
        Give(game, it, "{T}");
        Next(game, P1);
        Assert.Equal(("3/4 2/2", 1, 0), (PTs(game, foe, other), Counters(game, foe, "+1/+2"), Counters(game, foe)));
    }

    [Theory]
    [InlineData("Theirs|Ours", true, Zone.Library, 1)]
    [InlineData("", true, Zone.Graveyard, 1)]
    [InlineData("Theirs|Ours", false, Zone.Hand, 0)]
    public void Conjurers_Bauble_buries_up_to_one_card_under_your_library_and_draws(string aim, bool there, Zone zone, int drawn)
    {
        var game = Start(new Do(aim, few: true));
        var it = Play(game, "Conjurer's Bauble", "{1}");
        ObjectId ours = Bury(game, Creature("Ours")), theirs = Bury(game, Creature("Theirs"), P1);
        if (aim == "") Answers(game, new Aims(""));
        Give(game, it, "{T}", settle: false);
        if (!there) game.MoveToZone(ours, Zone.Hand);
        Settle(game);
        Assert.Equal((zone, Zone.Graveyard, drawn + (there ? 0 : 1)), (In(game, ours), In(game, theirs), Hand(game)));
        Assert.Equal(zone == Zone.Library, game.P0().Library[^1] == ours);
    }

    [Theory]
    [InlineData("", 1)]
    [InlineData("Swamp", 1)]
    [InlineData("P1", 1)]
    [InlineData("P0", 2)]
    [InlineData("late", 2)]
    public void Gangrenous_Zombies_burn_everything_harder_with_a_snow_covered_Swamp(string swamp, int damage)
    {
        var game = Start();
        var it = Play(game, "Gangrenous Zombies", "{1}{B}{B}");
        ObjectId mine = Mine(game, "Mine", 2, 5), foe = Foe(game, "Foe", 2, 5);
        if (swamp == "Swamp") Put(game, "Swamp");
        else if (swamp is "P0" or "P1") Put(game, "Snow-Covered Swamp", swamp == "P0" ? P0 : P1);
        Give(game, it, "{T}", settle: false);
        if (swamp == "late") Put(game, "Snow-Covered Swamp");
        Settle(game);
        Assert.Equal(($"{damage} {damage}", $"{20 - damage}:{20 - damage}"), (Damages(game, mine, foe), Lives(game)));
    }

    [Theory]
    [InlineData("P1")]
    [InlineData("P0")]
    public void Mishras_Bauble_looks_at_a_top_card_and_draws_in_the_next_upkeep(string who)
    {
        var game = Start(new Do(who));
        var it = Spending(game, "Mishra's Bauble", "");
        var whose = who == "P1" ? P1 : P0;
        ObjectId top = game.State.Player(whose).Library[0], second = game.State.Player(whose).Library[1], other = game.State.Player(whose == P0 ? P1 : P0).Library[0];
        Give(game, it, "{T}");
        bool Knows(ObjectId card, PlayerId viewer) => game.State.Object(card).IsKnownTo(viewer);
        Assert.Equal((true, false, false, false), (Knows(top, P0), Knows(top, P1), Knows(second, P0), Knows(other, P0)));
        Begin(game, Step.End);
        Assert.Equal("0:0", Hands(game));
        Next(game, P1, Step.Upkeep);
        Assert.Equal("1:0", Hands(game));
        Next(game, P0, Step.Upkeep);
        Assert.Equal("1:0", Hands(game));
    }

    [Fact]
    public void Orazca_Relic_gives_3_life_and_a_card_with_the_citys_blessing()
    {
        var game = Start();
        var it = Play(game, "Orazca Relic", "{3}");
        Assert.Equal("C", TapsFor(game, it));
        for (var i = 0; i < 10; i++) Land(game, "Plains", P1);
        List<ObjectId> lands = [.. Enumerable.Range(0, 8).Select(_ => Land(game, "Forest"))];
        Settle(game);
        Assert.Equal((false, false), (game.P0().CitysBlessing, Offered(game, it, "", "3 life")));
        Land(game, "Forest");
        Settle(game);
        Assert.Equal((true, false), (game.P0().CitysBlessing, game.P1().CitysBlessing));
        foreach (var land in lands) game.MoveToZone(land, Zone.Graveyard);
        Give(game, it, "{T}", "3 life");
        Assert.Equal(("23:20", "1:0"), (Lives(game), Hands(game)));
    }

    [Fact]
    public void Shrine_of_Piercing_Vision_charges_in_your_upkeep_and_with_your_blue_spells()
    {
        var game = Start();
        var it = Play(game, "Shrine of Piercing Vision", "{2}");
        Next(game, P1, Step.Upkeep);
        Assert.Equal(0, Counters(game, it, "charge"));
        Next(game, P0, Step.Upkeep);
        Assert.Equal(1, Counters(game, it, "charge"));
        Begin(game, Step.Main1);
        Cast(game, Creature("Red", cost: "{R}"));
        Theirs(game, Creature("Blue", cost: "{U}"));
        Assert.Equal(1, Counters(game, it, "charge"));
        Cast(game, Creature("Blue", cost: "{U}"));
        Assert.Equal(2, Counters(game, it, "charge"));
    }

    [Theory]
    [InlineData(2, "Library,Hand,Library")]
    [InlineData(3, "Library,Library,Hand")]
    [InlineData(0, "Library,Library,Library")]
    public void Shrine_of_Piercing_Vision_keeps_one_of_x_cards(int charges, string zones)
    {
        var game = Start(new Do("C|B"));
        var it = Enter(game, "Shrine of Piercing Vision");
        Count(game, it, "charge", charges);
        var cards = Deck(game, Creature("A"), Creature("B"), Creature("C"));
        Give(game, it, "{T}");
        Assert.Equal((zones, charges > 0 ? 1 : 0), (Zones(game, cards), Hand(game)));
        var library = game.P0().Library;
        Assert.Equal(charges == 0 ? [0, 1, 2] : charges == 2 ? [41] : new[] { 40, 41 }, cards.Where(x => In(game, x) == Zone.Library && (charges != 2 || x == cards[0])).Select(x => library.IndexOf(x)).Order());
    }

    [Fact]
    public void Lantern_of_Insight_shows_the_top_cards()
    {
        var game = Start();
        ObjectId mine = Top(game, Creature("A")), theirs = Top(game, Creature("B"), P1);
        bool All(ObjectId card) => game.State.PlayerIds.All(game.State.Object(card).IsKnownTo);
        Assert.False(All(mine) || All(theirs));
        Play(game, "Lantern of Insight", "{1}");
        Assert.Equal((true, true, false, false), (All(mine), All(theirs), All(game.P0().Library[1]), All(game.P1().Library[1])));
        game.MoveToZone(mine, Zone.Graveyard);
        Settle(game);
        Assert.True(All(game.P0().Library[0]));
    }

    [Fact]
    public void Llanowar_Druid_untaps_all_Forests()
    {
        var game = Start();
        var it = Play(game, "Llanowar Druid", "{1}{G}");
        ObjectId[] lands = [Land(game, "Forest"), Land(game, "Forest", P1), Land(game, "Plains"), Mine(game)];
        game.Emit(new Tapped(lands[3]));
        Give(game, it, "{T}");
        Assert.Equal([false, false, true, true], lands.Select(x => Tapped(game, x)));
    }

    [Fact]
    public void Aven_Augur_returns_up_to_two_creatures_in_your_upkeep()
    {
        var game = Start(new Do("A|B|C"));
        var it = Play(game, "Aven Augur", "{3}{U}");
        Assert.True(Has(game, it, "Flying"));
        ObjectId[] all = [Foe(game, "A"), Mine(game, "B"), Foe(game, "C")];
        Assert.False(Offered(game, it));
        Next(game, P1, Step.Upkeep);
        Assert.False(Offered(game, it));
        Next(game, P0, Step.Upkeep);
        Give(game, it, "");
        Assert.Equal(("Hand,Hand,Battlefield", "1:1"), (Zones(game, all), Hands(game)));
    }

    [Theory]
    [InlineData("Mine", "1:0")]
    [InlineData("Lent", "0:1")]
    public void Kami_of_Twisted_Reflection_returns_a_creature_you_control_to_its_owner(string aim, string hands)
    {
        var game = Start(new Do("Foe|" + aim));
        var it = Play(game, "Kami of Twisted Reflection", "{1}{U}{U}");
        ObjectId foe = Foe(game), lent = Foe(game, "Lent"), mine = Mine(game);
        Wear(game, "Control Magic", lent);
        Give(game, it, "");
        Assert.Equal((hands, Zone.Battlefield, Zone.Hand), (Hands(game), In(game, foe), In(game, aim == "Mine" ? mine : lent)));
    }

    [Fact]
    public void Angelic_Shield_toughens_yours_and_returns_any_creature()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Angelic Shield", "{W}{U}");
        ObjectId mine = Mine(game), foe = Foe(game);
        Assert.Equal("2/3 2/2", PTs(game, mine, foe));
        Give(game, it, "", settle: false);
        Assert.Equal(("2/2", Zone.Battlefield), (PT(game, mine), In(game, foe)));
        Settle(game);
        Assert.Equal(("0:1", Zone.Battlefield), (Hands(game), In(game, mine)));
    }

    [Fact]
    public void Phantom_Wings_lift_a_creature_and_carry_it_home()
    {
        var game = Start(new Do("Foe"));
        ObjectId other = Foe(game, "Other"), foe = Foe(game);
        var it = Play(game, "Phantom Wings", "{1}{U}");
        Assert.Equal((foe, true, false), (game.State.Object(it).AttachedTo.Value, Has(game, foe, "Flying"), Has(game, other, "Flying")));
        Give(game, it, "");
        Assert.Equal(("Hand,Battlefield", "0:1"), (Zones(game, foe, other), Hands(game)));
    }

    [Fact]
    public void Cold_Storage_keeps_your_creatures_and_returns_the_creature_cards_to_you()
    {
        var game = Start(new Do("Soil"));
        var it = Play(game, "Cold Storage", "{4}");
        var soil = Put(game, Cards.Basic("Forest") with { Name = "Soil" }, P0);
        Use(game, Enter(game, "Mishra's Groundbreaker"));
        game.Emit(new Tapped(soil));
        ObjectId mine = Mine(game), lent = Foe(game, "Lent"), token = Put(game, Creature("Token") with { IsToken = true }, P0), foe = Foe(game), stray = Put(game, Creature("Stray"), P0, Zone.Exile);
        Wear(game, "Control Magic", lent);
        foreach (var aim in new[] { "Mine", "Lent", "Token", "Soil" })
        {
            Wants(game, "Foe|" + aim);
            Pay(game, it, "{3}", "exile target");
            Assert.Equal(0, On(game, aim));
        }
        Assert.False(Offered(game, it, "{3}", "exile target"));
        Give(game, it, "", "return each");
        Assert.Equal("Battlefield,Battlefield,Exile,Battlefield,Exile", Zones(game, mine, lent, soil, foe, stray));
        Assert.Equal((P0, P0, 0), (Whose(game, mine), Whose(game, lent), On(game, "Token")));
    }

    [Fact]
    public void No_Rest_for_the_Wicked_returns_what_died_this_turn()
    {
        var game = Start();
        ObjectId[] all = [Mine(game, "Old"), Mine(game, "Early"), Mine(game, "Late"), Foe(game), Put(game, Relic(), P0), Hold(game, Creature("Junk"))];
        Dies(game, all[0]);
        Next(game, P0);
        Dies(game, all[1]);
        var it = Play(game, "No Rest for the Wicked", "{1}{B}");
        foreach (var x in all[2..]) Dies(game, x);
        Give(game, it, "");
        Assert.Equal("Graveyard,Hand,Hand,Graveyard,Graveyard,Graveyard", Zones(game, all));
    }

    [Fact]
    public void Atzocan_Seer_makes_any_color_and_returns_a_Dinosaur_card()
    {
        var game = Start(new Do("Hound|Theirs|Rex"));
        var it = Play(game, "Atzocan Seer", "{1}{G}{W}");
        Assert.Equal("BGRUW", TapsFor(game, it));
        game.Emit(new Tapped(it));
        ObjectId hound = Bury(game, Creature("Hound")), theirs = Bury(game, Creature("Theirs", type: "Dinosaur"), P1);
        Assert.False(Offered(game, it, "", "return"));
        var rex = Bury(game, Creature("Rex", type: "Dinosaur"));
        Give(game, it, "", "return");
        Assert.Equal("Graveyard,Graveyard,Hand", Zones(game, hound, theirs, rex));
    }

    [Fact]
    public void Loyal_Retainers_bring_back_a_legend_before_the_attack()
    {
        var game = Start(new Do("Plain|Relic|Theirs|Queen"));
        var it = Play(game, "Loyal Retainers", "{2}{W}");
        var mine = Mine(game);
        ObjectId[] dead = [Bury(game, Creature("Plain")), Bury(game, Relic() with { Supertypes = ["Legendary"] }), Bury(game, Creature("Theirs") with { Supertypes = ["Legendary"] }, P1)];
        Assert.False(Offered(game, it));
        var queen = Bury(game, Creature("Queen") with { Supertypes = ["Legendary"] });
        Assert.True(Offered(game, it));
        Combat(game, Step.BeginCombat, []);
        Assert.True(Offered(game, it));
        Combat(game, Step.DeclareAttackers, [mine]);
        Assert.False(Offered(game, it));
        game.Emit(new CombatEnded());
        Begin(game, Step.Main2);
        Assert.False(Offered(game, it));
        Next(game, P1);
        Assert.False(Offered(game, it));
        Next(game, P0, Step.Upkeep);
        Give(game, it, "");
        Assert.Equal(("Graveyard,Graveyard,Graveyard,Battlefield", P0), (Zones(game, [.. dead, queen]), Whose(game, queen)));
    }

    [Fact]
    public void Unyaro_Griffin_counters_a_red_instant_or_sorcery()
    {
        foreach (var (spell, counters) in new[] { ("Giant Growth", false), ("Hound", false), ("Shock", true), ("Lava Axe", true) })
        {
            var game = Start(new Do(), new Do("P0"));
            var it = Play(game, "Unyaro Griffin", "{3}{W}");
            Assert.True(Has(game, it, "Flying"));
            var card = Theirs(game, spell == "Hound" ? Creature("Hound", cost: "{R}") : Named(spell), settle: false);
            Assert.Equal(counters, Offered(game, it));
            if (!counters) continue;
            Give(game, it, "");
            Assert.Equal((Zone.Graveyard, "20:20"), (In(game, card), Lives(game)));
        }
    }

    [Theory]
    [InlineData("Shock", "P0", true)]
    [InlineData("Shock", "Mine", false)]
    [InlineData("Arc Lightning", "P0|Mine|Other", true)]
    [InlineData("Divination", "", false)]
    public void Cerulean_Drake_counters_a_spell_that_targets_you(string spell, string aim, bool counters)
    {
        var game = Start(new Do(), new Do(aim));
        var it = Play(game, "Cerulean Drake", "{1}{U}");
        ObjectId mine = Mine(game), other = Mine(game, "Other");
        Theirs(game, Named(spell), settle: false);
        Assert.Equal(counters, Offered(game, it));
        if (!counters) return;
        Give(game, it, "");
        Assert.Equal(("20:20", "0 0"), (Lives(game), Damages(game, mine, other)));
    }

    [Fact]
    public void Cerulean_Drake_flies_and_is_protected_from_red()
    {
        var game = Start();
        ObjectId red = Foe(game, cost: "{R}"), green = Foe(game, "Green");
        var it = Play(game, "Cerulean Drake", "{1}{U}");
        Assert.True(Has(game, it, "Flying"));
        Wants(game, "Cerulean Drake|Foe", P1);
        Cast(game, "Shock", P1);
        Assert.Equal((Zone.Battlefield, Zone.Graveyard), (In(game, it), In(game, red)));
        red = Foe(game, "Red", cost: "{R}");
        Hit(game, red, it, 3);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Hit(game, green, it, 1);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData("A", true, 20, "3 0")]
    [InlineData("P1|A", true, 18, "1 0")]
    [InlineData("P1|A", false, 18, "0")]
    [InlineData("P1|A|B", true, 19, "1 1")]
    public void Mogg_Mob_divides_3_damage(string aims, bool there, int life, string damages)
    {
        var game = Start(new Do(aims, number: aims == "P1|A" ? 2 : null));
        var it = Play(game, "Mogg Mob", "{R}{R}{R}");
        ObjectId a = Foe(game, "A", 2, 9), b = Foe(game, "B", 2, 9);
        Give(game, it, "", settle: false);
        if (!there) game.MoveToZone(a, Zone.Hand);
        Settle(game);
        Assert.Equal((life, damages), (Life(game, P1), there ? Damages(game, a, b) : Damages(game, b)));
    }

    [Fact]
    public void Aerie_Ouphes_shoot_down_a_flyer_with_the_power_they_had_and_persist_once()
    {
        var game = Start(new Do("Foe|Flyer"));
        var it = Play(game, "Aerie Ouphes", "{4}{G}");
        Foe(game);
        Assert.False(Offered(game, it));
        var flyer = Flyer(game, toughness: 20);
        Count(game, it, "+1/+1", 1);
        Give(game, it, "");
        Assert.Equal((4, Zone.Battlefield, 1, "2/2"), (Damage(game, flyer), In(game, it), Counters(game, it, "-1/-1"), PT(game, it)));
        Give(game, it, "");
        Assert.Equal((6, Zone.Graveyard), (Damage(game, flyer), In(game, it)));
    }

    [Fact]
    public void Downdraft_grounds_a_creature_or_hurts_all_that_fly()
    {
        var game = Start(new Do("Flyer"));
        var it = Play(game, "Downdraft", "{2}{G}");
        ObjectId flyer = Flyer(game, toughness: 9), mine = Flyer(game, "Mine", 9, P0), foe = Foe(game, "Foe", 2, 9);
        Pay(game, it, "{G}", "loses flying");
        Assert.Equal((false, true), (Has(game, flyer, "Flying"), Has(game, mine, "Flying")));
        Next(game, P1);
        Assert.True(Has(game, flyer, "Flying"));
        Give(game, it, "", "2 damage");
        Assert.Equal(("2 2 0", "20:20"), (Damages(game, flyer, mine, foe), Lives(game)));
    }

    [Theory]
    [InlineData(true, 9, Zone.Hand)]
    [InlineData(false, 19, Zone.Exile)]
    public void Garzas_Assassin_kills_a_nonblack_creature_and_is_recovered_for_half_your_life(bool yes, int life, Zone zone)
    {
        var asked = new Asked(new Do("Dark|Foe", yes: yes));
        var game = Start(asked);
        var it = Play(game, "Garza's Assassin", "{B}{B}{B}");
        var dark = Foe(game, "Dark", cost: "{B}{G}");
        Assert.False(Offered(game, it));
        ObjectId foe = Foe(game), mine = Mine(game);
        game.Emit(new LifeChanged(P0, -1, "lost"));
        Give(game, it, "");
        Assert.Equal("Battlefield,Graveyard,Graveyard", Zones(game, dark, foe, it));
        game.MoveToZone(Hold(game, Creature("Junk")), Zone.Graveyard);
        Dies(game, Put(game, Relic(), P0));
        Assert.Equal((19, Zone.Graveyard), (Life(game), In(game, it)));
        Dies(game, mine);
        Assert.Equal((life, zone), (Life(game), In(game, it)));
        Assert.Equal("You may pay half your life, rounded up, to return Garza's Assassin from your graveyard to your hand; otherwise it's exiled?", asked.Prompts[^1]);
    }

    [Fact]
    public void Daraja_Griffin_destroys_a_black_creature()
    {
        var game = Start(new Do("Foe|Dark"));
        var it = Play(game, "Daraja Griffin", "{3}{W}");
        Assert.True(Has(game, it, "Flying"));
        var foe = Foe(game);
        Assert.False(Offered(game, it));
        var dark = Foe(game, "Dark", cost: "{B}{G}");
        Give(game, it, "");
        Assert.Equal("Battlefield,Graveyard", Zones(game, foe, dark));
    }

    [Theory]
    [InlineData("Relic", "Graveyard,Battlefield")]
    [InlineData("Idol", "Battlefield,Graveyard")]
    public void Guerrilla_Gorilla_destroys_a_noncreature_artifact_or_enchantment(string aim, string zones)
    {
        var game = Start(new Do("Foe|Robot|Nymph|" + aim));
        var it = Play(game, "Guerrilla Gorilla", "{1}{G}");
        Assert.True(Has(game, it, "Reach"));
        Foe(game);
        Put(game, Thing("Robot", "{2}", "Artifact", "Creature"), P1);
        Put(game, Thing("Nymph", "{2}", "Enchantment", "Creature"), P1);
        Assert.False(Offered(game, it));
        ObjectId relic = Put(game, Relic(), P1), idol = Put(game, Idol(), P1);
        OnlyAsASorcery(game, it, "");
        Give(game, it, "");
        Assert.Equal((zones, 1, 1), (Zones(game, relic, idol), On(game, "Robot", P1), On(game, "Nymph", P1)));
    }

    [Fact]
    public void Augur_of_Skulls_takes_two_cards_in_your_upkeep()
    {
        var game = Start(new Do("P1|A"), new Do("B|C"));
        var it = Play(game, "Augur of Skulls", "{1}{B}");
        ObjectId[] held = [Hold(game, Creature("A"), P1), Hold(game, Creature("B"), P1), Hold(game, Creature("C"), P1)];
        Hold(game, Creature("Mine"));
        Assert.False(Offered(game, it, "", "discards"));
        Next(game, P1, Step.Upkeep);
        Assert.False(Offered(game, it, "", "discards"));
        Next(game, P0, Step.Upkeep);
        Give(game, it, "", "discards");
        Assert.Equal(("Hand,Graveyard,Graveyard", "1:1"), (Zones(game, held), Hands(game)));
    }

    [Fact]
    public void Augur_of_Skulls_regenerates()
    {
        var game = Start();
        var it = Enter(game, "Augur of Skulls");
        var strong = Foe(game, "Strong", 9, 9);
        Pay(game, it, "{1}{B}", "regenerate");
        Assert.True(RegeneratesOnce(game, strong, it));
    }

    [Theory]
    [InlineData("Theirs", "Exile,Graveyard,Graveyard")]
    [InlineData("Ours", "Graveyard,Graveyard,Exile")]
    public void Crypt_Creeper_exiles_a_card_from_any_graveyard(string aim, string zones)
    {
        var game = Start(new Do("Crypt Creeper|" + aim));
        var it = Play(game, "Crypt Creeper", "{1}{B}");
        Assert.False(Offered(game, it));
        ObjectId[] dead = [Bury(game, Creature("Theirs"), P1), Bury(game, Creature("B"), P1), Bury(game, Creature("Ours"))];
        Give(game, it, "");
        Assert.Equal((zones, Zone.Graveyard), (Zones(game, dead), In(game, it)));
    }

    [Theory]
    [InlineData("P1", "Exile,Exile,Graveyard")]
    [InlineData("P0", "Graveyard,Graveyard,Exile")]
    public void Remorseful_Cleric_exiles_a_graveyard(string who, string zones)
    {
        var game = Start(new Do(who));
        var it = Play(game, "Remorseful Cleric", "{1}{W}");
        Assert.True(Has(game, it, "Flying"));
        ObjectId[] dead = [Bury(game, Creature("Theirs"), P1), Bury(game, Creature("B"), P1), Bury(game, Creature("Ours"))];
        Give(game, it, "");
        Assert.Equal((zones, who == "P0" ? Zone.Exile : Zone.Graveyard), (Zones(game, dead), In(game, it)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("before")]
    [InlineData("after")]
    public void Legacys_Allure_wins_a_creature_no_stronger_than_its_treasures(string grown)
    {
        var game = Start(new Do("Big|Foe"));
        var it = Enter(game, "Legacy's Allure");
        Count(game, it, "treasure", 3);
        var big = Foe(game, "Big", 4, 4);
        Assert.False(Offered(game, it));
        var foe = Foe(game, "Foe", 3, 3);
        Give(game, it, "", settle: false);
        if (grown == "before") Count(game, foe, "+1/+1", 1);
        Settle(game);
        if (grown == "after") Count(game, foe, "+1/+1", 1);
        for (var i = 0; i < 2; i++)
        {
            Assert.Equal((grown == "before" ? P1 : P0, P1), (Whose(game, foe), Whose(game, big)));
            Next(game, P1);
        }
    }

    [Theory]
    [InlineData("P1", "3/3", "23:19")]
    [InlineData("P0", "2/2", "21:20")]
    [InlineData("", "2/2", "22:20")]
    public void Gristleback_is_bloodthirsty_and_gives_life_equal_to_its_power(string hurt, string size, string lives)
    {
        var game = Start();
        var foe = Foe(game);
        if (hurt != "") Hit(game, foe, hurt == "P1" ? P1 : P0, 1);
        var it = Play(game, "Gristleback", "{2}{G}");
        Assert.Equal(size, PT(game, it));
        Give(game, it, "");
        Assert.Equal(lives, Lives(game));
    }

    [Theory]
    [InlineData(false, "23:16")]
    [InlineData(true, "18:16")]
    public void Children_of_Korlis_give_back_the_life_you_lost_this_turn(bool later, string lives)
    {
        var game = Start();
        var foe = Foe(game);
        Hit(game, foe, P0, 4);
        game.Emit(new LifeChanged(P0, -1, "lost"));
        game.Emit(new LifeChanged(P0, 3, "gained"));
        Hit(game, foe, P1, 4);
        var it = Play(game, "Children of Korlis", "{W}");
        if (later) Next(game, P1);
        Give(game, it, "");
        Assert.Equal(lives, Lives(game));
    }

    [Fact]
    public void Bighorner_Rancher_makes_mana_for_the_greatest_power_and_life_for_the_greatest_toughness_of_the_others()
    {
        var game = Start();
        var it = Play(game, "Bighorner Rancher", "{4}{G}");
        Foe(game, "Foe", 9, 9);
        Assert.Equal((true, "GG"), (Has(game, it, "Vigilance"), Makes(game, it, Color.Green)));
        game.Emit(new Untapped(it));
        Mine(game, "Strong", 4, 1);
        Mine(game, "Tough", 1, 3);
        Assert.Equal(("GGGG", true), (Makes(game, it, Color.Green), Tapped(game, it)));
        Give(game, it, "", "gain life");
        Assert.Equal("23:20", Lives(game));
        Give(game, Enter(game, "Bighorner Rancher"), "", "gain life");
        Assert.Equal("26:20", Lives(game));
    }

    [Fact]
    public void Bighorner_Rancher_alone_gives_no_life()
    {
        var game = Start();
        var it = Enter(game, "Bighorner Rancher");
        Foe(game, "Foe", 9, 9);
        Give(game, it, "", "gain life");
        Assert.Equal("20:20", Lives(game));
    }

    [Fact]
    public void Augur_il_Vec_walks_in_shadow_and_gives_4_life_in_your_upkeep()
    {
        var game = Start();
        var it = Play(game, "Augur il-Vec", "{1}{W}");
        var foe = Foe(game);
        Assert.Equal((true, false), (Has(game, it, "Shadow"), Blocks(game, it, foe)));
        Begin(game, Step.Main2);
        Assert.False(Offered(game, it));
        Next(game, P1, Step.Upkeep);
        Assert.False(Offered(game, it));
        Next(game, P0, Step.Upkeep);
        Give(game, it, "");
        Assert.Equal("24:20", Lives(game));
    }

    [Fact]
    public void Icatian_Moneychanger_lends_3_and_pays_back_with_interest()
    {
        var game = Start();
        var it = Play(game, "Icatian Moneychanger", "{W}");
        Assert.Equal(("17:20", 3, 3), (Lives(game), Counters(game, it, "credit"), game.Log.OfType<DamageDealt>().Single(x => x.Source == it).Amount));
        Assert.False(Offered(game, it));
        Next(game, P1, Step.Upkeep);
        Assert.Equal((3, false), (Counters(game, it, "credit"), Offered(game, it)));
        Next(game, P0, Step.Upkeep);
        Assert.Equal(4, Counters(game, it, "credit"));
        Give(game, it, "");
        Assert.Equal("21:20", Lives(game));
    }

    static List<GameObject> Manifested(Game game) => [.. game.State.Battlefield.Where(x => x.FaceDown && x.Controller == P0)];

    [Fact]
    public void Whisperwood_Elemental_manifests_a_card_each_end_step_of_yours()
    {
        var game = Start();
        var it = Play(game, "Whisperwood Elemental", "{3}{G}{G}");
        Assert.Equal("4/4", PT(game, it));
        var cards = Deck(game, Creature("Giant", 7, 7, cost: "{2}{G}"), Relic());
        Next(game, P1, Step.End);
        Assert.Empty(Manifested(game));
        foreach (var card in cards)
        {
            Next(game, P0, Step.End);
            Assert.Equal((Zone.Battlefield, true, "2/2 Colorless Creature", P0), (In(game, card), game.State.Object(card).FaceDown, Looks(game, card), Whose(game, card)));
        }
        List<TurnFaceUp> Turning(string mana)
        {
            Pool(game, mana);
            game.Emit(new PriorityGiven(P0));
            return [.. game.LegalActions(P0).OfType<TurnFaceUp>()];
        }
        Assert.Empty(Turning("{3}"));
        Assert.Equal(cards[0], Turning("{2}{G}").Single().Permanent);
        game.Take(Turning("{2}{G}").Single(), P0);
        Assert.Equal(("7/7 Green Creature Bear", 0), (Looks(game, cards[0]), game.P0().Pool.Total));
    }

    [Fact]
    public void Whisperwood_Elemental_has_your_face_up_creatures_leave_a_manifest_this_turn()
    {
        var game = Start();
        var it = Enter(game, "Whisperwood Elemental");
        Begin(game, Step.End);
        var below = Manifested(game).Single().Id;
        ObjectId mine = Mine(game), other = Mine(game, "Other"), token = Put(game, Creature("Token") with { IsToken = true }, P0), foe = Foe(game);
        Give(game, it, "");
        var late = Mine(game, "Late");
        foreach (var x in new[] { token, foe, late, below }) Dies(game, x);
        Assert.Empty(Manifested(game));
        var top = game.P0().Library[0];
        Dies(game, mine);
        Assert.Equal((top, Zone.Graveyard), (Manifested(game).Single().Id, In(game, mine)));
        Next(game, P1);
        Dies(game, other);
        Assert.Single(Manifested(game));
    }

    [Theory]
    [InlineData(3, "5/5")]
    [InlineData(0, "2/2")]
    public void War_Dance_pumps_a_creature_for_its_verses(int verses, string size)
    {
        var game = Start(new Do("Mine"));
        var it = Enter(game, "War Dance");
        Count(game, it, "verse", verses);
        ObjectId mine = Mine(game), other = Mine(game, "Other");
        Give(game, it, "");
        Assert.Equal((size, "2/2"), (PT(game, mine), PT(game, other)));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Theory]
    [InlineData(2, true, true)]
    [InlineData(2, false, false)]
    [InlineData(1, true, false)]
    public void Lilting_Refrain_counters_unless_a_mana_is_paid_for_each_verse(int has, bool pays, bool paid)
    {
        var game = Start(new Do(), new Do(yes: pays));
        var it = Enter(game, "Lilting Refrain");
        Count(game, it, "verse", 2);
        var spell = Theirs(game, Creature("Hound"), settle: false);
        Give(game, it, "", settle: false);
        Pool(game, $"{{{has}}}", P1);
        Settle(game);
        Assert.Equal((paid ? Zone.Battlefield : Zone.Graveyard, paid ? 0 : has), (In(game, spell), game.P1().Pool.Total));
    }

    [Theory]
    [InlineData("Bile Urchin", "P1", "20:19")]
    [InlineData("Bile Urchin", "P0", "19:20")]
    [InlineData("Death Cultist", "P1", "21:19")]
    [InlineData("Death Cultist", "P0", "20:20")]
    public void Bile_Urchin_and_Death_Cultist_take_a_life(string name, string who, string lives)
    {
        var game = Start(new Do(who));
        var it = Play(game, name, "{B}");
        Give(game, it, "");
        Assert.Equal((lives, 1), (Lives(game), (who == "P0" ? game.P0() : game.P1()).LifeLostThisTurn));
        Assert.Empty(game.Log.OfType<DamageDealt>());
    }

    [Fact]
    public void Morgue_Thrull_mills_three_of_your_cards()
    {
        var game = Start();
        var it = Play(game, "Morgue Thrull", "{2}{B}");
        Give(game, it, "");
        Assert.Equal((37, 4, 40), (Library(game), Buried(game), Library(game, P1)));
    }

    [Theory]
    [InlineData("P1", true, "20:18", 0)]
    [InlineData("Foe", true, "20:20", 2)]
    [InlineData("P1", false, "18:20", 0)]
    public void Goblin_Flectomancer_may_turn_a_spell_on_another_target(string anew, bool yes, string lives, int damage)
    {
        var game = Start(new Do("Hound|Shock|" + anew, yes: yes), new Do("P0"));
        var it = Play(game, "Goblin Flectomancer", "{U}{R}{R}");
        var foe = Foe(game, "Foe", 2, 9);
        Theirs(game, Creature("Hound"), settle: false);
        Assert.False(Offered(game, it));
        Cast(game, "Shock", P1, settle: false);
        Give(game, it, "");
        Assert.Equal((lives, damage), (Lives(game), Damage(game, foe)));
    }

    [Fact]
    public void Goblin_Flectomancer_can_aim_at_a_spell_without_targets()
    {
        var game = Start();
        var it = Play(game, "Goblin Flectomancer", "{U}{R}{R}");
        Theirs(game, Named("Divination"), settle: false);
        Give(game, it, "");
        Assert.Equal("0:2", Hands(game));
    }

    [Theory]
    [InlineData(true, "Hand,Battlefield")]
    [InlineData(false, "Hand,Hand")]
    public void Krosan_Wayfarer_may_lay_a_land(bool yes, string zones)
    {
        var game = Start(new Do(yes ? "Hound|Soil" : "", yes: yes, few: !yes));
        var it = Play(game, "Krosan Wayfarer", "{G}");
        ObjectId hound = Hold(game, Creature("Hound")), soil = Hold(game, Cards.Basic("Forest") with { Name = "Soil" });
        Give(game, it, "");
        Assert.Equal((zones, 0), (Zones(game, hound, soil), game.P0().LandsPlayedThisTurn));
        if (yes) Assert.False(Tapped(game, soil));
    }

    [Theory]
    [InlineData(false, "tap", true, true)]
    [InlineData(true, "untap", true, false)]
    [InlineData(false, "tap", false, false)]
    [InlineData(true, "untap", false, true)]
    public void Teardrop_Kami_may_tap_or_untap_a_creature(bool tapped, string says, bool yes, bool after)
    {
        var game = Start(new Do("Foe", says: says, yes: yes));
        var it = Play(game, "Teardrop Kami", "{U}");
        var foe = Foe(game);
        if (tapped) game.Emit(new Tapped(foe));
        Give(game, it, "");
        Assert.Equal(after, Tapped(game, foe));
    }

    [Fact]
    public void Kami_of_False_Hope_stops_all_combat_damage_this_turn()
    {
        var game = Start();
        var it = Play(game, "Kami of False Hope", "{W}");
        ObjectId a = Mine(game, "A"), b = Mine(game, "B"), foe = Foe(game);
        Give(game, it, "");
        Fight(game, [a, b], (foe, a));
        Assert.Equal(("20:20", "0 0 0"), (Lives(game), Damages(game, a, b, foe)));
        Hit(game, foe, P0, 1, combat: false);
        Assert.Equal("19:20", Lives(game));
        Next(game, P1);
        Fight(game, [foe]);
        Assert.Equal("17:20", Lives(game));
    }

    [Fact]
    public void Resistance_Fighter_stops_one_creatures_combat_damage_this_turn()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Resistance Fighter", "{W}");
        ObjectId foe = Foe(game, "Foe", 3, 9), other = Foe(game, "Other", 1, 9), mine = Mine(game, "Mine", 2, 9);
        Next(game, P1);
        Give(game, it, "");
        Fight(game, [foe, other], (mine, foe));
        Assert.Equal(("19:20", "0 2"), (Lives(game), Damages(game, mine, foe)));
        Hit(game, foe, P0, 1, combat: false);
        Assert.Equal("18:20", Lives(game));
        Next(game, P0);
        Next(game, P1);
        game.Emit(new Untapped(foe));
        Fight(game, [foe]);
        Assert.Equal("15:20", Lives(game));
    }

    [Fact]
    public void Earth_Kingdom_Protectors_shield_another_Ally_this_turn()
    {
        var game = Start(new Do("Earth Kingdom Protectors|Foe|Bear|Mine"));
        var it = Play(game, "Earth Kingdom Protectors", "{W}");
        Assert.True(Has(game, it, "Vigilance"));
        ObjectId foe = Foe(game, type: "Ally"), bear = Mine(game, "Bear");
        Assert.False(Offered(game, it));
        var mine = Mine(game, type: "Ally");
        Give(game, it, "");
        foreach (var x in new[] { mine, foe, bear }) Hit(game, foe, x, 9);
        Assert.Equal("Battlefield,Graveyard,Graveyard", Zones(game, mine, foe, bear));
        Next(game, P1);
        Hit(game, mine, mine, 9);
        Assert.Equal(Zone.Graveyard, In(game, mine));
    }

    [Fact]
    public void Gustrider_Exuberant_lifts_your_strong_creatures()
    {
        var game = Start();
        var it = Play(game, "Gustrider Exuberant", "{2}{W}");
        Assert.True(Has(game, it, "Flying"));
        ObjectId five = Mine(game, "Five", 5, 5), six = Mine(game, "Six", 6, 6), four = Mine(game, "Four", 4, 4), foe = Foe(game, "Foe", 7, 7);
        Give(game, it, "");
        var late = Mine(game, "Late", 7, 7);
        Count(game, five, "-1/-1", 1);
        Count(game, four, "+1/+1", 1);
        Assert.Equal([true, true, false, false, false], new[] { five, six, four, foe, late }.Select(x => Has(game, x, "Flying")));
        Next(game, P1);
        Assert.False(Has(game, six, "Flying"));
    }

    [Fact]
    public void Lena_raises_a_Soldier_for_each_nontoken_creature()
    {
        var game = Start();
        Mine(game);
        Mine(game, "Other");
        Put(game, Creature("Token") with { IsToken = true }, P0);
        Foe(game);
        Play(game, "Lena, Selfless Champion", "{4}{W}{W}");
        Assert.Equal("1/1 White Creature Soldier; 1/1 White Creature Soldier; 1/1 White Creature Soldier; 2/2 Green Creature Bear", Made(game));
    }

    [Theory]
    [InlineData(0, "True,False,False,False,False")]
    [InlineData(1, "True,True,False,False,False")]
    public void Lena_protects_your_creatures_weaker_than_she_was(int counters, string safe)
    {
        var game = Start();
        var it = Put(game, "Lena, Selfless Champion");
        Count(game, it, "+1/+1", counters);
        ObjectId two = Mine(game, "Two", 2, 2), three = Mine(game, "Three", 3, 3), four = Mine(game, "Four", 4, 4), foe = Foe(game, "Foe", 1, 1);
        Give(game, it, "", settle: false);
        Settle(game);
        var late = Mine(game, "Late", 1, 1);
        Count(game, two, "+1/+1", 5);
        Assert.Equal(safe, string.Join(",", new[] { two, three, four, foe, late }.Select(x => Has(game, x, "Indestructible"))));
        Next(game, P1);
        Assert.False(Has(game, two, "Indestructible"));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Bulwark_Ox_puts_a_counter_when_it_attacks_saddled(bool saddled, int counters)
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Bulwark Ox", "{1}{W}");
        Assert.False(Offered(game, it, "", "saddle"));
        ObjectId mine = Mine(game, "Mine", 1, 1), foe = Foe(game);
        OnlyAsASorcery(game, it, "", "saddle");
        if (saddled)
        {
            Pay(game, it, "", "saddle");
            Assert.True(Tapped(game, mine));
        }
        Fight(game, [it]);
        Assert.Equal((counters, 0, 0), (Counters(game, mine), Counters(game, it), Counters(game, foe)));
    }

    [Fact]
    public void Bulwark_Ox_protects_your_creatures_with_any_counters()
    {
        var game = Start();
        var it = Enter(game, "Bulwark Ox");
        ObjectId[] all = [Mine(game, "A"), Mine(game, "B"), Mine(game, "C"), Foe(game)];
        Count(game, all[0], "+1/+1", 1);
        Count(game, all[1], "stun", 1);
        Count(game, all[3], "+1/+1", 1);
        Give(game, it, "", "sacrifice");
        Assert.Equal(["Hexproof,Indestructible", "Hexproof,Indestructible", "", ""], all.Select(x => Words(game, x, "Hexproof", "Indestructible")));
        Next(game, P1);
        Assert.Equal("", Words(game, all[0], "Hexproof", "Indestructible"));
    }

    [Fact]
    public void Ollenbock_Escort_guards_a_creature_with_a_plus_1_counter()
    {
        var game = Start(new Do("Foe|Plain|Mine"));
        var it = Play(game, "Ollenbock Escort", "{W}");
        Assert.True(Has(game, it, "Vigilance"));
        ObjectId foe = Foe(game), plain = Mine(game, "Plain"), mine = Mine(game);
        Count(game, foe, "+1/+1", 1);
        Count(game, plain, "charge", 1);
        Assert.False(Offered(game, it));
        Count(game, mine, "+1/+1", 1);
        Give(game, it, "");
        Count(game, mine, "+1/+1", -1);
        Assert.Equal(["Lifelink,Indestructible", "", ""], new[] { mine, plain, foe }.Select(x => Words(game, x, "Lifelink", "Indestructible")));
        Next(game, P1);
        Assert.Equal("", Words(game, mine, "Lifelink", "Indestructible"));
    }

    [Fact]
    public void Torch_Courier_hurries_another_creature()
    {
        var game = Start(new Do("Torch Courier|Foe"));
        var it = Play(game, "Torch Courier", "{R}");
        Assert.Equal((true, false), (Has(game, it, "Haste"), Offered(game, it)));
        ObjectId foe = Foe(game), other = Foe(game, "Other");
        Give(game, it, "");
        Assert.Equal((true, false), (Has(game, foe, "Haste"), Has(game, other, "Haste")));
        Next(game, P1);
        Assert.False(Has(game, foe, "Haste"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Dauntless_Bodyguard_shields_the_chosen_creature_only(bool stays)
    {
        var game = Start(new Do("Dauntless Bodyguard|Foe|Ward"));
        ObjectId foe = Foe(game), other = Mine(game, "Other"), ward = Mine(game, "Ward");
        var it = Play(game, "Dauntless Bodyguard", "{W}");
        if (!stays)
        {
            game.MoveToZone(ward, Zone.Exile);
            game.MoveToZone(ward, Zone.Battlefield);
            Settle(game);
        }
        Give(game, it, "");
        Assert.Equal([stays, false, false], new[] { ward, other, foe }.Select(x => Has(game, x, "Indestructible")));
        Next(game, P1);
        Assert.False(Has(game, ward, "Indestructible"));
    }

    [Theory]
    [InlineData("Crown of Ascension", "{1}{U}", "2/2", "Flying", "2/2", "Flying")]
    [InlineData("Crown of Suspicion", "{1}{B}", "4/1", "", "4/1", "")]
    [InlineData("Crown of Fury", "{1}{R}", "3/2", "FirstStrike", "3/2", "FirstStrike")]
    public void Crown_of_Ascension_Suspicion_and_Fury_pass_to_all_of_the_creatures_kind(string name, string cost, string size, string words, string after, string gained)
    {
        var game = Start(new Do("Foe"));
        ObjectId foe = Foe(game, type: "Elf"), kin = Foe(game, "Kin", type: "Elf"), mine = Mine(game, type: "Elf"), bear = Mine(game, "Bear");
        string Of(ObjectId x) => $"{PT(game, x)} {Words(game, x, "Flying", "FirstStrike")}".Trim();
        string One = $"{size} {words}".Trim(), All = $"{after} {gained}".Trim();
        var it = Play(game, name, cost);
        Assert.Equal([One, "2/2", "2/2", "2/2"], new[] { foe, kin, mine, bear }.Select(Of));
        Give(game, it, "");
        var late = Mine(game, "Late", type: "Elf");
        Assert.Equal([All, All, All, "2/2", "2/2"], new[] { foe, kin, mine, bear, late }.Select(Of));
        Next(game, P1);
        Assert.Equal(["2/2", "2/2"], new[] { foe, mine }.Select(Of));
    }

    /// <summary>The damage a creature takes of 1 from each of these sources, one after the other.</summary>
    static string Takes(Game game, ObjectId it, params ObjectId[] from)
    {
        List<int> taken = [];
        foreach (var source in from)
        {
            var before = Damage(game, it);
            Hit(game, source, it, 1);
            taken.Add(Damage(game, it) - before);
        }
        return string.Concat(taken);
    }

    [Fact]
    public void Crown_of_Awe_protects_from_black_and_red_and_passes_to_all_of_the_creatures_kind()
    {
        var game = Start(new Do("Mine"));
        ObjectId[] from = [Foe(game, "Black", cost: "{B}"), Foe(game, "Red", cost: "{R}"), Foe(game, "Green")];
        ObjectId mine = Mine(game, "Mine", 2, 20, "Elf"), kin = Foe(game, "Kin", 2, 20, "Elf"), bear = Mine(game, "Bear", 2, 20);
        var it = Play(game, "Crown of Awe", "{1}{W}");
        Assert.Equal(("001", "111"), (Takes(game, mine, from), Takes(game, kin, from)));
        Give(game, it, "");
        Assert.Equal(("001", "001", "111"), (Takes(game, mine, from), Takes(game, kin, from), Takes(game, bear, from)));
        Next(game, P1);
        Assert.Equal(("111", "111"), (Takes(game, mine, from), Takes(game, kin, from)));
    }

    [Fact]
    public void Benevolent_Bodyguard_protects_your_creature_from_a_color()
    {
        var game = Start(new Do("Foe|Mine", says: "red"));
        var it = Play(game, "Benevolent Bodyguard", "{W}");
        ObjectId[] from = [Foe(game, "Black", cost: "{B}"), Foe(game, "Red", cost: "{R}"), Foe(game)];
        ObjectId mine = Mine(game, "Mine", 2, 20), other = Mine(game, "Other", 2, 20);
        Give(game, it, "");
        Assert.Equal(("101", "111"), (Takes(game, mine, from), Takes(game, other, from)));
        Next(game, P1);
        Assert.Equal("111", Takes(game, mine, from));
    }

    [Fact]
    public void Cephalid_Snitch_takes_away_protection_from_black_alone()
    {
        var game = Start(new Do("Paladin en-Vec"));
        ObjectId[] from = [Mine(game, "Black", cost: "{B}"), Mine(game, "Red", cost: "{R}"), Mine(game)];
        ObjectId knight = Put(game, "Paladin en-Vec", P1), other = Put(game, "White Knight", P1);
        Count(game, knight, "+1/+1", 9);
        Count(game, other, "+1/+1", 9);
        Assert.Equal("001", Takes(game, knight, from));
        var it = Play(game, "Cephalid Snitch", "{1}{U}");
        Give(game, it, "");
        Assert.Equal(("101", "011"), (Takes(game, knight, from), Takes(game, other, from)));
        Next(game, P1);
        Assert.Equal("001", Takes(game, knight, from));
    }

    [Theory]
    [InlineData(true, Zone.Hand)]
    [InlineData(false, Zone.Graveyard)]
    public void Burr_Grafter_pumps_a_creature_and_may_call_back_a_Spirit(bool yes, Zone zone)
    {
        var game = Start(new Do("Four|Hound|Mine|Three", yes: yes));
        var it = Play(game, "Burr Grafter", "{3}{G}");
        ObjectId mine = Mine(game), three = Bury(game, Creature("Three", type: "Spirit", cost: "{2}{G}")), four = Bury(game, Creature("Four", type: "Spirit", cost: "{3}{G}")), hound = Bury(game, Creature("Hound"));
        Give(game, it, "");
        Assert.Equal(("4/4", "Graveyard,Graveyard,Graveyard"), (PT(game, mine), Zones(game, it, four, hound)));
        Assert.Equal(zone, In(game, three));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Briar_Shield_gives_1_and_then_3_for_the_turn(bool frail)
    {
        var game = Start(new Do("Foe"));
        ObjectId foe = Foe(game), other = Foe(game, "Other");
        var it = Play(game, "Briar Shield", "{G}");
        if (frail) Count(game, foe, "-1/-1", 2);
        Assert.Equal((frail ? "1/1" : "3/3", "2/2"), (PT(game, foe), PT(game, other)));
        Give(game, it, "");
        if (frail)
        {
            Assert.Equal(Zone.Graveyard, In(game, foe));
            return;
        }
        Assert.Equal("5/5 2/2", PTs(game, foe, other));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, foe));
    }

    [Fact]
    public void Fume_Spitter_withers_a_creature()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Fume Spitter", "{B}");
        ObjectId foe = Foe(game), other = Foe(game, "Other");
        Give(game, it, "");
        Next(game, P1);
        Assert.Equal((1, "1/1 2/2"), (Counters(game, foe, "-1/-1"), PTs(game, foe, other)));
    }

    [Fact]
    public void Coretapper_charges_an_artifact_by_one_or_by_two()
    {
        var game = Start(new Do("Foe|Relic"));
        var it = Play(game, "Coretapper", "{2}");
        Foe(game);
        var relic = Put(game, Relic(), P1);
        Pay(game, it, "{T}", "put a charge counter");
        Assert.Equal((1, 0), (Counters(game, relic, "charge"), Counters(game, it, "charge")));
        Give(game, it, "", "two charge");
        Assert.Equal(3, Counters(game, relic, "charge"));
    }

    [Fact]
    public void Full_Moons_Rise_strengthens_your_Werewolves_and_regenerates_them()
    {
        var game = Start();
        var it = Play(game, "Full Moon's Rise", "{1}{G}");
        ObjectId a = Mine(game, "A", type: "Werewolf"), b = Mine(game, "B", type: "Werewolf"), bear = Mine(game), foe = Foe(game, type: "Werewolf"), strong = Foe(game, "Strong", 9, 9);
        Assert.Equal("3/2 3/2 2/2 2/2", PTs(game, a, b, bear, foe));
        Assert.Equal(["Trample", "", ""], new[] { a, bear, foe }.Select(x => Words(game, x, "Trample")));
        Give(game, it, "");
        Assert.Equal(("2/2", false), (PT(game, a), Has(game, a, "Trample")));
        Assert.Equal([true, true, false, false], new[] { a, b, bear, foe }.Select(x => RegeneratesOnce(game, strong, x)));
    }

    [Fact]
    public void Vampire_Hexmage_takes_every_counter_off_a_permanent()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Vampire Hexmage", "{B}{B}");
        Assert.True(Has(game, it, "FirstStrike"));
        ObjectId foe = Foe(game), other = Foe(game, "Other"), jace = Enter(game, "Jace Beleren", P1);
        Count(game, foe, "+1/+1", 2);
        Count(game, foe, "charge", 3);
        Count(game, other, "+1/+1", 1);
        Give(game, it, "");
        Assert.Equal((0, 0, 1), (Counters(game, foe), Counters(game, foe, "charge"), Counters(game, other)));
        Wants(game, "Jace Beleren");
        Give(game, Enter(game, "Vampire Hexmage"), "");
        Assert.Equal(Zone.Graveyard, In(game, jace));
    }

    [Theory]
    [InlineData("P0")]
    [InlineData("Mine")]
    public void Sanctum_Guardian_stops_a_source_once_from_hurting_one_target(string aim)
    {
        var game = Start(new Aims(aim, "Foe"));
        ObjectId foe = Foe(game), other = Foe(game, "Other"), mine = Mine(game, "Mine", 2, 20);
        var it = Play(game, "Sanctum Guardian", "{1}{W}{W}");
        Give(game, it, "");
        int Taken(ObjectId by, bool it)
        {
            var before = Life(game) - Damage(game, mine);
            if (it == (aim == "P0")) Hit(game, by, P0, 2);
            else Hit(game, by, mine, 2);
            return before - (Life(game) - Damage(game, mine));
        }
        Assert.Equal((2, 2, 0, 2), (Taken(other, true), Taken(foe, false), Taken(foe, true), Taken(foe, true)));
    }

    [Fact]
    public void Sanctum_Guardian_watches_for_this_turn_only()
    {
        var game = Start(new Aims("P0", "Foe"));
        var foe = Foe(game);
        Give(game, Enter(game, "Sanctum Guardian"), "");
        Next(game, P1);
        Hit(game, foe, P0, 2);
        Assert.Equal(18, Life(game));
    }

    [Fact]
    public void Kithkin_Armor_keeps_the_strong_from_blocking_and_stops_a_source_once()
    {
        var game = Start(new Do("Mine"));
        ObjectId mine = Mine(game, "Mine", 2, 20), weak = Foe(game, "Weak", 2, 9), strong = Foe(game, "Strong", 3, 9), other = Mine(game, "Other", 2, 20);
        var it = Play(game, "Kithkin Armor", "{W}");
        Assert.Equal((true, false), (Blocks(game, mine, weak), Blocks(game, mine, strong)));
        Wants(game, "Strong");
        Give(game, it, "");
        Assert.Equal(("1", "1", "011"), (Takes(game, mine, weak), Takes(game, other, strong), Takes(game, mine, strong, strong, weak)));
        Assert.True(Blocks(game, mine, strong));
    }

    [Fact]
    public void Elsewhere_Flask_draws_and_turns_your_lands_into_one_type_for_the_turn()
    {
        var game = Start(new Do(says: "Island"));
        var it = Play(game, "Elsewhere Flask", "{2}");
        Assert.Equal("1:0", Hands(game));
        ObjectId forest = Land(game, "Forest"), sand = Land(game, "Quicksand"), theirs = Land(game, "Plains", P1);
        Give(game, it, "");
        Assert.Equal(("U", "U", "W"), (TapsFor(game, forest), TapsFor(game, sand), TapsFor(game, theirs)));
        Assert.Equal(("Colorless Land Island", "Colorless Land Island", "Quicksand"), (Looks(game, forest), Looks(game, sand), game.State.Object(sand).Card.Name));
        Next(game, P1);
        Assert.Equal(("G", "C"), (TapsFor(game, forest), TapsFor(game, sand)));
    }

    [Fact]
    public void Seal_of_Doom_destroys_a_nonblack_creature_past_regeneration()
    {
        var game = Start(new Do("Dark|Uthden Troll"));
        var it = Play(game, "Seal of Doom", "{2}{B}");
        var dark = Foe(game, "Dark", cost: "{B}{G}");
        Assert.False(Offered(game, it));
        var troll = Put(game, "Uthden Troll", P1);
        Pay(game, troll, "{R}", by: P1);
        Give(game, it, "");
        Assert.Equal("Battlefield,Graveyard", Zones(game, dark, troll));
    }

    [Fact]
    public void Salvager_of_Ruin_returns_a_permanent_card_that_died_this_turn()
    {
        var game = Start(new Do("Old|Thrown|Shock|Foe|Salvager of Ruin|Soil"));
        ObjectId old = Mine(game, "Old"), foe = Foe(game), soil = Put(game, Cards.Basic("Forest") with { Name = "Soil" }, P0), thrown = Hold(game, Creature("Thrown"));
        Dies(game, old);
        Next(game, P0);
        foreach (var x in new[] { foe, thrown, Hold(game, Named("Shock")) }) Dies(game, x);
        var it = Enter(game, "Salvager of Ruin");
        Assert.False(Offered(game, it));
        Dies(game, soil);
        it = Play(game, "Salvager of Ruin", "{3}");
        Give(game, it, "");
        Assert.Equal(("Graveyard,Graveyard,Graveyard,Hand,Graveyard", "1:0"), (Zones(game, old, foe, thrown, soil, it), Hands(game)));
    }

    [Theory]
    [InlineData("P1", "Hand,Graveyard,Hand")]
    [InlineData("P0", "Hand,Hand,Graveyard")]
    public void Seers_Vision_shows_their_hand_and_takes_a_card_of_your_choice(string who, string zones)
    {
        var game = Start(new Do(who + "|B|Mine"), new Do("A"));
        ObjectId a = Hold(game, Creature("A"), P1), mine = Hold(game, Creature("Mine"));
        Assert.False(game.State.Object(a).IsKnownTo(P0));
        var it = Play(game, "Seer's Vision", "{2}{U}{B}");
        var b = Hold(game, Cards.Basic("Plains") with { Name = "B" }, P1);
        Settle(game);
        Assert.Equal((true, true, false), (game.State.Object(a).IsKnownTo(P0), game.State.Object(b).IsKnownTo(P0), game.State.Object(mine).IsKnownTo(P1)));
        OnlyAsASorcery(game, it, "");
        Give(game, it, "");
        Assert.Equal(zones, Zones(game, a, b, mine));
    }

    [Theory]
    [InlineData(3, 0, true)]
    [InlineData(2, 1, true)]
    [InlineData(1, 0, false)]
    public void Gore_Vassal_shrinks_a_creature_and_regenerates_what_survives(int toughness, int hurt, bool lives)
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Gore Vassal", "{2}{W}");
        ObjectId strong = Foe(game, "Strong", 9, 9), foe = Foe(game, "Foe", 2, toughness);
        if (hurt > 0) Hit(game, strong, foe, hurt);
        Give(game, it, "");
        Assert.Equal(lives ? Zone.Battlefield : Zone.Graveyard, In(game, foe));
        if (!lives) return;
        Assert.Equal((1, 0, hurt > 0), (Counters(game, foe, "-1/-1"), Damage(game, foe), Tapped(game, foe)));
        if (hurt == 0) Assert.True(RegeneratesOnce(game, strong, foe));
        else
        {
            Hit(game, strong, foe, 9);
            Assert.Equal(Zone.Graveyard, In(game, foe));
        }
    }

    [Fact]
    public void Goblin_Skycutter_hurts_and_grounds_a_flyer()
    {
        var game = Start(new Do("Foe|Flyer"));
        var it = Play(game, "Goblin Skycutter", "{1}{R}");
        Foe(game);
        Assert.False(Offered(game, it));
        ObjectId flyer = Flyer(game, toughness: 9), other = Flyer(game, "Other", 9);
        Give(game, it, "");
        Assert.Equal(("2 0", false, true), (Damages(game, flyer, other), Has(game, flyer, "Flying"), Has(game, other, "Flying")));
        Next(game, P1);
        Assert.True(Has(game, flyer, "Flying"));
    }

    [Theory]
    [InlineData("Junk", "Graveyard,Hand")]
    [InlineData("New", "Hand,Graveyard")]
    public void Hapless_Researcher_draws_and_then_discards(string discarded, string zones)
    {
        var game = Start(new Do(discarded));
        var it = Play(game, "Hapless Researcher", "{U}");
        var junk = Hold(game, Creature("Junk"));
        var drawn = Deck(game, Creature("New"), Creature("Next"));
        Give(game, it, "");
        Assert.Equal((zones, Zone.Library), (Zones(game, junk, drawn[0]), In(game, drawn[1])));
    }

    [Fact]
    public void Cryptex_unlocks_with_evidence_and_makes_mana()
    {
        var game = Start(new Do("Three", says: "blue"));
        var it = Play(game, "Cryptex", "{2}");
        ObjectId two = Bury(game, Creature("Two")), theirs = Bury(game, Creature("Theirs", cost: "{8}{G}"), P1);
        Assert.Null(Makes(game, it, Color.Blue));
        var three = Bury(game, Creature("Three", cost: "{2}{G}"));
        Assert.Equal(("U", true, 1), (Makes(game, it, Color.Blue), Tapped(game, it), Counters(game, it, "unlock")));
        Assert.Equal("Graveyard,Graveyard,Exile", Zones(game, two, theirs, three));
    }

    [Fact]
    public void Cryptex_opens_with_five_counters()
    {
        var game = Start(new Do());
        var it = Enter(game, "Cryptex");
        Count(game, it, "unlock", 4);
        Assert.False(Offered(game, it, "", "surveil"));
        Count(game, it, "unlock", 1);
        Give(game, it, "", "surveil");
        Assert.Equal(("3", "3:0"), (Scried(game, true), Hands(game)));
        Assert.Equal(typeof(Scryed), game.Log.First(x => x is Scryed or Drew).GetType());
    }

    [Theory]
    [InlineData("P1", "{0}", 4, false)]
    [InlineData("P1", "{1}", 4, true)]
    [InlineData("P0", "{0}", 4, true)]
    public void Boromir_counters_an_opponents_spell_no_mana_was_spent_on(string who, string cost, int each, bool resolves)
    {
        var game = Start();
        Assert.True(Has(game, Play(game, "Boromir, Warden of the Tower", "{2}{W}"), "Vigilance"));
        var card = Relic("Relic", cost) with { Keywords = ["Flash"] };
        var spell = Cast(game, card, who == "P1" ? P1 : P0, each);
        Assert.Equal(resolves ? Zone.Battlefield : Zone.Graveyard, In(game, spell));
    }

    [Fact]
    public void Boromir_gives_his_life_for_your_creatures_and_the_Ring_tempts_you()
    {
        var game = Start(new Do("Foe|Mine"));
        ObjectId mine = Mine(game), other = Mine(game, "Other"), foe = Foe(game);
        Give(game, Enter(game, "Boromir, Warden of the Tower"), "");
        foreach (var x in new[] { mine, other, foe }) Hit(game, foe, x, 9);
        Assert.Equal("Battlefield,Battlefield,Graveyard", Zones(game, mine, other, foe));
        Assert.Equal((1, (ObjectId?)mine, 0), (game.P0().RingTempted, game.P0().RingBearer, game.P1().RingTempted));
        Next(game, P1);
        Assert.False(Has(game, other, "Indestructible"));
    }

    [Theory]
    [InlineData(5, "5/5 Green Creature Treefolk; 5/5 Green Creature Treefolk; 5/5 Green Creature Treefolk")]
    [InlineData(0, "")]
    public void Assemble_the_Entmoot_raises_three_Treefolk_as_large_as_the_life_you_gained(int gained, string made)
    {
        var game = Start();
        var it = Play(game, "Assemble the Entmoot", "{3}{G}");
        ObjectId mine = Mine(game), foe = Foe(game);
        Assert.Equal((true, false), (Has(game, mine, "Reach"), Has(game, foe, "Reach")));
        if (gained > 0) game.Emit(new LifeChanged(P0, gained, "gained"));
        game.Emit(new LifeChanged(P0, -3, "lost"));
        game.Emit(new LifeChanged(P1, 2, "gained"));
        Give(game, it, "");
        Assert.Equal((made, false), (Made(game), Has(game, mine, "Reach")));
        Assert.All(Tokens(game), x => Assert.Equal((true, 1, true), (x.Tapped, x.CountersOf("reach"), Has(game, x.Id, "Reach"))));
    }

    [Fact]
    public void Suicidal_Charge_weakens_their_creatures_and_drives_them_to_attack()
    {
        var game = Start();
        var it = Play(game, "Suicidal Charge", "{3}{B}{R}");
        ObjectId a = Foe(game, "A"), small = Foe(game, "Small", 1, 1), mine = Mine(game);
        Next(game, P1);
        Give(game, it, "");
        var late = Foe(game, "Late");
        Assert.Equal(("1/1 2/2 2/2", Zone.Graveyard), (PTs(game, a, mine, late), In(game, small)));
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers }) Combat(game, step, []);
        Assert.Equal((true, false), (game.State.Object(a).Attacking, game.State.Object(late).Attacking));
        game.Emit(new CombatEnded());
        Next(game, P0);
        Next(game, P1);
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers }) Combat(game, step, []);
        Assert.Equal((false, "2/2"), (game.State.Object(a).Attacking, PT(game, a)));
    }

    [Fact]
    public void Hakoda_sees_the_top_card_and_casts_Allies_from_there()
    {
        var game = Start();
        var it = Play(game, "Hakoda, Selfless Commander", "{3}{W}");
        Assert.True(Has(game, it, "Vigilance"));
        var bear = Top(game, Creature("Bear"));
        Settle(game);
        Assert.Equal((true, false, false), (game.State.Object(bear).IsKnownTo(P0), game.State.Object(bear).IsKnownTo(P1), CanCast(game, bear)));
        var second = Top(game, Creature("Second", type: "Ally"));
        var ally = Top(game, Creature("Friend", type: "Ally"));
        Assert.False(CanCast(game, second));
        Again(game, ally, "{1}{G}");
        Assert.Equal((Zone.Battlefield, true), (In(game, ally), CanCast(game, second)));
    }

    [Fact]
    public void Hakoda_gives_his_life_for_your_creatures()
    {
        var game = Start();
        var it = Enter(game, "Hakoda, Selfless Commander");
        ObjectId mine = Mine(game), foe = Foe(game);
        Give(game, it, "");
        var late = Mine(game, "Late");
        Assert.Equal(("2/7 2/2 2/2", true, false, false), (PTs(game, mine, foe, late), Has(game, mine, "Indestructible"), Has(game, foe, "Indestructible"), Has(game, late, "Indestructible")));
        Next(game, P1);
        Assert.Equal(("2/2", false), (PT(game, mine), Has(game, mine, "Indestructible")));
    }

    [Fact]
    public void Hajar_gives_his_life_for_your_legends()
    {
        var game = Start();
        var it = Play(game, "Hajar, Loyal Bodyguard", "{R}{G}");
        var queen = Creature("Queen") with { Supertypes = ["Legendary"] };
        ObjectId mine = Put(game, queen, P0), plain = Mine(game), foe = Put(game, queen, P1);
        Give(game, it, "");
        Assert.Equal("3/2 2/2 2/2", PTs(game, mine, plain, foe));
        Assert.Equal([true, false, false], new[] { mine, plain, foe }.Select(x => Has(game, x, "Indestructible")));
        Next(game, P1);
        Assert.Equal(("2/2", false), (PT(game, mine), Has(game, mine, "Indestructible")));
    }

    [Fact]
    public void Llanowar_Augur_pumps_a_creature_in_your_upkeep()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Llanowar Augur", "{G}");
        ObjectId mine = Mine(game), other = Mine(game, "Other");
        Assert.False(Offered(game, it));
        Next(game, P1, Step.Upkeep);
        Assert.False(Offered(game, it));
        Next(game, P0, Step.Upkeep);
        Give(game, it, "");
        Assert.Equal(("5/5 2/2", true, false), (PTs(game, mine, other), Has(game, mine, "Trample"), Has(game, other, "Trample")));
        Next(game, P1);
        Assert.Equal(("2/2", false), (PT(game, mine), Has(game, mine, "Trample")));
    }

    [Fact]
    public void Brass_Talon_Chimera_becomes_part_of_another_Chimera_for_good()
    {
        var game = Start(new Do("Bear|Foe"));
        var it = Play(game, "Brass-Talon Chimera", "{4}");
        Assert.True(Has(game, it, "FirstStrike"));
        ObjectId bear = Foe(game, "Bear"), foe = Foe(game, type: "Chimera");
        Give(game, it, "");
        for (var i = 0; i < 2; i++)
        {
            Assert.Equal(("2/2 4/4", 1, 0, true, false), (PTs(game, bear, foe), Counters(game, foe, "+2/+2"), Counters(game, foe), Has(game, foe, "FirstStrike"), Has(game, bear, "FirstStrike")));
            Next(game, P1);
        }
    }

    [Fact]
    public void Cinder_Shade_back_from_the_dead_has_dealt_damage_with_the_power_it_had()
    {
        var game = Start(new Do("Foe"));
        Put(game, "Mikaeus, the Unhallowed");
        var it = Enter(game, "Cinder Shade");
        var foe = Foe(game, "Foe", 2, 20);
        for (var i = 0; i < 3; i++) Pay(game, it, "{B}");
        Assert.Equal("5/5", PT(game, it));
        Give(game, it, "{R}");
        Assert.Equal((5, Zone.Battlefield, "3/3"), (Damage(game, foe), In(game, it), PT(game, it)));
    }

    [Theory]
    [InlineData(Zone.Battlefield)]
    [InlineData(Zone.Graveyard)]
    public void Packsong_Pup_gives_life_for_the_power_it_died_with_though_it_has_come_back(Zone now)
    {
        var game = Start();
        var it = Enter(game, "Packsong Pup");
        Count(game, it, "+1/+1", 3);
        game.MoveToZone(it, Zone.Graveyard);
        game.CheckStateAndTriggers();
        if (now == Zone.Battlefield) game.MoveToZone(it, now);
        Settle(game);
        Assert.Equal((now, "24:20"), (In(game, it), Lives(game)));
    }

    [Theory]
    [InlineData(true, Zone.Hand)]
    [InlineData(false, Zone.Exile)]
    public void Controvert_is_recovered_for_mana_and_says_so(bool yes, Zone zone)
    {
        var asked = new Asked(new Do(yes: yes));
        var game = Start(asked);
        var it = Bury(game, Named("Controvert"));
        Pool(game, "{2}{U}{U}");
        Dies(game, Mine(game));
        Assert.Equal((zone, yes ? 0 : 4), (In(game, it), game.P0().Pool.Total));
        Assert.Equal("You may pay {2}{U}{U} to return Controvert from your graveyard to your hand; otherwise it's exiled?", asked.Prompts[^1]);
    }
}
