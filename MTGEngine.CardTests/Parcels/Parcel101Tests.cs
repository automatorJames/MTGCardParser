namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 101: abilities whose cost is lands returned, cards discarded or exiled, life, energy or counters, or something sacrificed.</summary>
public sealed class Parcel101Tests : CardPlay
{
    static CardDefinition Relic => Thing("Relic", "{1}", "Artifact");

    static CardDefinition Trick => Thing("Trick", "{1}", "Instant");

    static CardDefinition Legend(string name, int power = 2, int toughness = 2, string cost = "{1}{G}") => Creature(name, power, toughness, "Human", cost) with { Supertypes = ["Legendary"] };

    static ObjectId Mine(Game game, string name = "Mine", int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}") => Put(game, Creature(name, power, toughness, type, cost), P0);

    static ObjectId Foe(Game game, string name = "Foe", int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}") => Put(game, Creature(name, power, toughness, type, cost), P1);

    static ObjectId Hold(Game game, CardDefinition card, PlayerId? of = null) => Put(game, card, of ?? P0, Zone.Hand);

    static ObjectId Bury(Game game, CardDefinition card, PlayerId? of = null) => Put(game, card, of ?? P0, Zone.Graveyard);

    static ObjectId Tap(Game game, ObjectId id)
    {
        game.Emit(new Tapped(id));
        return id;
    }

    /// <summary>A land put down tapped, so that it pays for nothing.</summary>
    static ObjectId Land(Game game, string name = "Forest", PlayerId? of = null) => Tap(game, Put(game, name, of));

    static ObjectId[] Lands(Game game, int count, string name = "Forest", PlayerId? of = null) => [.. Enumerable.Range(0, count).Select(_ => Land(game, name, of))];

    static ObjectId Token(Game game, string predefined, PlayerId? of = null)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.CreateToken(new TokenSpec(Predefined: predefined), of ?? P0);
        game.CheckStateAndTriggers();
        return id;
    }

    static ObjectId Small(Game game, string name, int power, int toughness, string type = "Bear", PlayerId? of = null) => Put(game, Creature(name, power, toughness, type) with { IsToken = true }, of ?? P0);

    /// <summary>What each token of a player is, "2/2 Green Creature Wolf", in order.</summary>
    static string Made(Game game, PlayerId? of = null) => string.Join("; ", Tokens(game, of).Select(x => Looks(game, x.Id)).Order());

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static PlayerId Whose(Game game, ObjectId id) => game.State.Object(id).Controller;

    static int Energy(Game game) => game.P0().Energy;

    static int Exiles(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Exile.Count;

    static int Buried(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Graveyard.Count;

    static void Ready(Game game, params ObjectId[] ids)
    {
        foreach (var id in ids)
            game.Emit(new Untapped(id));
    }

    /// <summary>A player's next turn, its untap step carried out.</summary>
    static void Turn(Game game, PlayerId player)
    {
        Next(game, player, Step.Cleanup);
        Combat(game, Step.Untap, []);
        Begin(game, Step.Main1, player);
    }

    static LegalAction Way(Game game, ObjectId card, PlayerId? by = null)
    {
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).FirstOrDefault(x => x is CastSpell cast && cast.Card == card || x is PlayLand land && land.Card == card);
    }

    /// <summary>Whether a card can be cast or played, from wherever it is, with just this mana.</summary>
    static bool MayPlay(Game game, ObjectId card, string mana, PlayerId? by = null)
    {
        Pool(game, mana, by);
        return Way(game, card, by) is not null;
    }

    /// <summary>Casts or plays a card from where it is with the mana that is there, all of which it takes.</summary>
    static void PlayFrom(Game game, ObjectId card, string mana = null, PlayerId? by = null, bool settle = true)
    {
        if (mana is not null)
            Pool(game, mana, by);
        var way = Way(game, card, by);
        Assert.True(way is not null, "can't be played");
        game.Take(way, by ?? P0);
        Assert.Equal(0, game.State.Player(by ?? P0).Pool.Total);
        if (settle)
            Settle(game);
    }

    /// <summary>Casts a card from the hand with just this mana, all of which it takes: for X, hybrid and other faces.</summary>
    static ObjectId Spending(Game game, string name, string mana, bool back = false)
    {
        var card = Hold(game, Named(name));
        Pool(game, mana);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card && Game.CastsBack(x.Alternative) == back), P0);
        Assert.Equal(0, game.P0().Pool.Total);
        Settle(game);
        game.Emit(new SummoningSicknessCleared(P0));
        return card;
    }

    /// <summary>Activates a mana ability without letting anything resolve, and says what is in the pool after it: "BB", "C".</summary>
    static string Makes(Game game, ObjectId source, string mana = "", string text = "add")
    {
        Assert.True(Offered(game, source, mana, text), "not offered");
        game.Take(Abilities(game, source).First(x => x.Text.Contains(text, StringComparison.OrdinalIgnoreCase)), P0);
        Assert.Empty(game.State.Stack);
        return InPool(game);
    }

    static string InPool(Game game, PlayerId? of = null)
    {
        var pool = game.State.Player(of ?? P0).Pool;
        return string.Concat(Colors.All.Select(x => string.Concat(Enumerable.Repeat(ManaCost.Symbol(x), pool.Of(x))))) + new string('C', pool.Colorless);
    }

    /// <summary>Whether a creature attacks in the combat of its controller's turn.</summary>
    static bool Attacks(Game game, ObjectId attacker, bool asked = true)
    {
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers })
            Combat(game, step, asked ? [attacker] : []);
        var attacks = game.State.Object(attacker).Attacking;
        game.Emit(new CombatEnded());
        game.Emit(new Untapped(attacker));
        return attacks;
    }

    static bool Blocks(Game game, ObjectId blocker, ObjectId attacker)
    {
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers })
            Combat(game, step, [attacker], (blocker, attacker));
        Assert.True(game.State.Object(attacker).Attacking, "didn't attack");
        var blocked = game.State.Object(blocker).Blocking == attacker;
        game.Emit(new CombatEnded());
        game.Emit(new Untapped(attacker));
        return blocked;
    }

    static bool Targetable(Game game, ObjectId id, string with, PlayerId by)
    {
        Mana(game, 4, by);
        var spell = Hold(game, Named(with), by);
        game.Emit(new PriorityGiven(by));
        var can = game.LegalActions(by).OfType<CastSpell>().Any(x => x.Card == spell);
        game.MoveToZone(spell, Zone.Library);
        return can;
    }

    static void Loses(Game game, int life, PlayerId? who = null) => game.Emit(new LifeChanged(who ?? P0, -life, "test"));

    /// <summary>Pays costs with the names of <paramref name="pays"/>, answers each choice of targets with the next of <paramref name="aims"/> ("A|B;C", the last again and again) and each choice among options likewise with <paramref name="says"/>, and names the card <paramref name="types"/>.</summary>
    sealed class Mind(string aims = "", string pays = "", string types = null, string says = null, int? number = null, string no = null, bool yes = true, bool few = false) : IDecisionMaker
    {
        readonly Queue<string> _aims = new(aims.Split(';')), _says = new((says ?? "").Split(';'));

        public readonly Do Fights = new();

        public List<string> Prompts { get; } = [];

        static string Next(Queue<string> answers) => answers.Count > 1 ? answers.Dequeue() : answers.Peek();

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Prompts.Add(decision.Prompt);
            return decision switch
            {
                ChooseAttackers or ChooseBlockers => Fights.Decide(state, decision),
                ChooseOne { AnyName: not null } when types is not null => new DecisionResponse(Text: types),
                ChooseTargets { Paying: not null } => new Do(pays).Decide(state, decision),
                ChooseTargets => new Do(Next(_aims), few: few).Decide(state, decision),
                ChooseOne => new Do(says: says is null ? null : Next(_says)).Decide(state, decision),
                _ => new Do("", no, number, yes: yes).Decide(state, decision),
            };
        }
    }

    static Game Open(IDecisionMaker first = null, IDecisionMaker second = null)
    {
        (first, second) = (first ?? new Do(), second ?? new Do());
        var game = Start(first, second);
        _agents.AddOrUpdate(game, [.. new[] { first, second }.Select(x => x is Mind mind ? mind.Fights : x)]);
        return game;
    }

    // ---- Lands returned ------------------------------------------------------------------------------------------

    [Fact]
    public void Multani_Yavimayas_Avatar_grows_with_lands_and_comes_back_for_two_of_them()
    {
        var game = Open(new Mind(pays: "Island|Swamp"));
        var (kept, island) = (Land(game), Land(game, "Island", P1));
        game.Emit(new ControlChanged(island, P0));
        var swamp = Land(game, "Swamp");
        Bury(game, Named("Mountain"));
        Bury(game, Named("Mountain"), P1);
        Put(game, "Plains", P1);
        var it = Play(game, "Multani, Yavimaya's Avatar", "{4}{G}{G}");
        Assert.Equal(("4/4", true, true), (PT(game, it), Has(game, it, "Reach"), Has(game, it, "Trample")));
        Dies(game, it);
        Pay(game, it, "{1}{G}");
        Assert.Equal("Battlefield,Hand,Hand,Hand", Zones(game, kept, island, swamp, it));
        Assert.Contains(island, game.P1().Hand);
        game.MoveToZone(it, Zone.Graveyard);
        Assert.False(Offered(game, it, "{1}{G}"));
    }

    [Fact]
    public void Icebreaker_Kraken_costs_less_for_snow_lands_and_freezes_artifacts_and_creatures()
    {
        var game = Open();
        Lands(game, 4, "Snow-Covered Island");
        Lands(game, 2, "Island");
        ObjectId foe = Tap(game, Foe(game)), relic = Tap(game, Put(game, Relic, P1)), land = Land(game, "Plains", P1), mine = Tap(game, Mine(game));
        var it = Play(game, "Icebreaker Kraken", "{6}{U}{U}");
        var later = Tap(game, Foe(game, "Later"));
        Dies(game, it);
        Turn(game, P1);
        Assert.Equal((true, true, true, false), (Tapped(game, foe), Tapped(game, relic), Tapped(game, later), Tapped(game, land)));
        Turn(game, P0);
        Assert.False(Tapped(game, mine));
        Turn(game, P1);
        Assert.Equal((false, false, false), (Tapped(game, foe), Tapped(game, relic), Tapped(game, later)));
    }

    [Theory]
    [InlineData("Snow-Covered Island", true)]
    [InlineData("Island", false)]
    public void Icebreaker_Kraken_goes_back_to_the_hand_for_three_snow_lands(string third, bool offered)
    {
        var game = Open();
        var it = Enter(game, "Icebreaker Kraken");
        var lands = Lands(game, 2, "Snow-Covered Island").Append(Land(game, third)).ToArray();
        Assert.Equal(offered, Offered(game, it));
        if (!offered)
            return;
        Pay(game, it);
        Assert.Equal("Hand,Hand,Hand,Hand", Zones(game, [it, .. lands]));
    }

    [Theory]
    [InlineData("relic", 1)]
    [InlineData("theirs", 1)]
    [InlineData("relic theirs", 1)]
    [InlineData("creature", 0)]
    [InlineData("buried", 0)]
    public void Tameshi_Reality_Architect_draws_once_a_turn_for_noncreature_permanents_returned(string what, int drawn)
    {
        var game = Open();
        Play(game, "Tameshi, Reality Architect", "{2}{U}");
        var library = Library(game);
        void Returns()
        {
            foreach (var id in what.Split(' ').Select(x => x switch { "relic" => Put(game, Relic, P0), "theirs" => Put(game, Relic, P1), "creature" => Mine(game), _ => Bury(game, Relic) }).ToList())
                game.MoveToZone(id, Zone.Hand);
            Settle(game);
        }
        Returns();
        Assert.Equal(drawn, library - Library(game));
        Returns();
        Assert.Equal(drawn, library - Library(game));
        Next(game, P1);
        Returns();
        Assert.Equal(2 * drawn, library - Library(game));
    }

    [Fact]
    public void Tameshi_Reality_Architect_returns_an_artifact_or_enchantment_of_mana_value_X_or_less()
    {
        var game = Open(new Mind("Big|Beast|Vase", number: 2));
        var it = Enter(game, "Tameshi, Reality Architect");
        var vase = Bury(game, Thing("Vase", "{2}", "Enchantment"));
        var (big, beast, theirs) = (Bury(game, Thing("Big", "{3}", "Artifact")), Bury(game, Creature("Beast")), Bury(game, Thing("Vase", "{2}", "Artifact"), P1));
        Assert.False(Offered(game, it, "{2}{W}"));
        var land = Land(game);
        OnlyAsASorcery(game, it, "{2}{W}");
        Pay(game, it, "{2}{W}", x: true);
        Assert.Equal("Battlefield,Graveyard,Graveyard,Graveyard,Hand", Zones(game, vase, big, beast, theirs, land));
        Assert.Equal(2, Hand(game));
    }

    [Fact]
    public void Trench_Behemoth_untaps_and_hides_for_a_land()
    {
        var game = Open();
        var it = Tap(game, Play(game, "Trench Behemoth", "{5}{U}{U}"));
        Assert.False(Offered(game, it));
        var land = Land(game);
        Pay(game, it);
        Assert.Equal((Zone.Hand, false, true), (In(game, land), Tapped(game, it), Has(game, it, "Hexproof")));
        Next(game, P1);
        Assert.False(Has(game, it, "Hexproof"));
    }

    [Fact]
    public void Trench_Behemoth_makes_a_creature_attack_once_for_a_land_of_yours()
    {
        var game = Open(new Mind("Mine|Foe"));
        Enter(game, "Trench Behemoth");
        Mine(game);
        var (foe, other) = (Foe(game), Foe(game, "Other"));
        PlayLand(game, "Forest");
        Turn(game, P1);
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers })
            Combat(game, step, []);
        Assert.Equal((true, false), (game.State.Object(foe).Attacking, game.State.Object(other).Attacking));
        game.Emit(new CombatEnded());
        Turn(game, P0);
        Turn(game, P1);
        Assert.False(Attacks(game, foe, asked: false));
    }

    [Fact]
    public void Quirion_Ranger_returns_any_Forest_once_a_turn_to_untap_a_creature()
    {
        var game = Open(new Mind("Mine"));
        var it = Play(game, "Quirion Ranger", "{G}");
        var mine = Tap(game, Mine(game));
        Land(game, "Plains");
        Assert.False(Offered(game, it));
        var (bayou, forest) = (Land(game, "Bayou"), Put(game, "Forest", P1));
        Pay(game, it);
        Assert.Equal((Zone.Hand, false, Zone.Battlefield), (In(game, bayou), Tapped(game, mine), In(game, forest)));
        Land(game);
        Assert.False(Offered(game, it));
        Next(game, P1);
        Assert.True(Offered(game, it));
    }

    [Theory]
    [InlineData("theirs", Zone.Exile)]
    [InlineData("mine", Zone.Graveyard)]
    [InlineData("relic", Zone.Graveyard)]
    public void Shelob_Dread_Weaver_exiles_creatures_of_the_opponents_that_die(string what, Zone zone)
    {
        var game = Open();
        Play(game, "Shelob, Dread Weaver", "{3}{B}");
        var id = what switch { "theirs" => Foe(game), "mine" => Mine(game), _ => Put(game, Relic, P1) };
        Dies(game, id);
        Assert.Equal(zone, In(game, id));
    }

    [Fact]
    public void Shelob_Dread_Weaver_grows_for_a_card_she_exiled()
    {
        var game = Open(new Mind(pays: "Other"));
        var it = Enter(game, "Shelob, Dread Weaver");
        Put(game, Creature("Elsewhere"), P1, Zone.Exile);
        Dies(game, Small(game, "Spawn", 1, 1, of: P1));
        Assert.False(Offered(game, it, "{2}{B}", "counters"));
        var (foe, other) = (Foe(game), Foe(game, "Other"));
        Dies(game, foe);
        Dies(game, other);
        Pay(game, it, "{2}{B}", "counters");
        Assert.Equal(("Exile,Graveyard", "5/5", 1), (Zones(game, foe, other), PT(game, it), Hand(game)));
        Assert.Contains(other, game.P1().Graveyard);
    }

    [Fact]
    public void Shelob_Dread_Weaver_takes_an_exiled_creature_of_mana_value_X()
    {
        var game = Open(new Mind("Big|Elsewhere|Foe", number: 2));
        var it = Enter(game, "Shelob, Dread Weaver");
        var elsewhere = Put(game, Creature("Elsewhere"), P1, Zone.Exile);
        var (foe, big) = (Foe(game), Foe(game, "Big", cost: "{2}{G}"));
        Dies(game, foe);
        Dies(game, big);
        Pay(game, it, "{2}{1}{B}", "tapped", x: true);
        Assert.Equal(("Battlefield,Exile,Exile", P0, true), (Zones(game, foe, big, elsewhere), Whose(game, foe), Tapped(game, foe)));
    }

    // ---- Cards put into graveyards, discarded ----------------------------------------------------------------------

    [Theory]
    [InlineData("Shock", 20, 0)]
    [InlineData("Opt", 18, 1)]
    public void Jesters_Scepter_counters_a_spell_with_the_name_of_an_exiled_card(string paid, int life, int resolved)
    {
        var game = Open(new Mind("P1", paid), new Do("P0"));
        var deep = Top(game, "Shock", P1);
        var cards = new[] { Top(game, "Opt", P1), Top(game, "Plains", P1), Top(game, "Plains", P1), Top(game, "Plains", P1), Top(game, "Shock", P1) };
        var it = Play(game, "Jester's Scepter", "{3}");
        Assert.Equal(("Exile,Exile,Exile,Exile,Exile", Zone.Library), (Zones(game, cards), In(game, deep)));
        Assert.All(cards, x => Assert.Equal((true, true, false), (game.State.Object(x).FaceDown, game.State.Object(x).IsKnownTo(P0), game.State.Object(x).IsKnownTo(P1))));
        var spell = Cast(game, "Shock", P1, settle: false);
        Pay(game, it, "{2}{T}");
        Assert.Equal((Zone.Graveyard, 4, life), (In(game, cards.Single(x => game.State.Object(x).Card.Name == paid)), cards.Count(x => In(game, x) == Zone.Exile), Life(game)));
        Assert.Equal((Zone.Graveyard, 1 - resolved), (In(game, spell), game.Log.OfType<Countered>().Count()));
    }

    [Fact]
    public void Fauna_Shaman_trades_a_creature_card_for_another()
    {
        var game = Open(new Mind("Tome|Found", "Trick|Held"));
        var it = Play(game, "Fauna Shaman", "{1}{G}");
        var trick = Hold(game, Trick);
        Put(game, Thing("Tome", "{1}", "Artifact"), P0, Zone.Library);
        var found = Put(game, Creature("Found"), P0, Zone.Library);
        Assert.False(Offered(game, it, "{G}"));
        var held = Hold(game, Creature("Held"));
        Pay(game, it, "{G}{T}");
        Assert.Equal(("Hand,Hand,Graveyard", 2), (Zones(game, trick, found, held), Hand(game)));
        Assert.Contains(game.Log.OfType<Revealed>(), x => x.Objects.Contains(found));
    }

    [Theory]
    [InlineData("Forest", "Jungle Shrine", 1)]
    [InlineData("Sanctum of Stone Fangs", "Sanctum of Stone Fangs", 2)]
    public void Sanctum_of_Shattered_Heights_deals_damage_for_each_Shrine(string discarded, string beside, int damage)
    {
        var game = Open(new Mind("P1|Foe"));
        var it = Play(game, "Sanctum of Shattered Heights", "{2}{R}");
        Put(game, beside);
        Put(game, "Sanctum of Stone Fangs", P1);
        var foe = Foe(game, toughness: 5);
        var creature = Hold(game, Bear);
        foreach (var land in game.State.Battlefield.Where(x => x.Card.Name == "Jungle Shrine").ToList())
            Tap(game, land.Id);
        Assert.False(Offered(game, it, "{1}"));
        var card = Hold(game, Named(discarded));
        Pay(game, it, "{1}");
        Assert.Equal((damage, Zone.Graveyard, Zone.Hand), (Damage(game, foe), In(game, card), In(game, creature)));
    }

    [Fact]
    public void Sanctum_of_Shattered_Heights_hits_planeswalkers_but_not_players()
    {
        var game = Open();
        var it = Enter(game, "Sanctum of Shattered Heights");
        Hold(game, Named("Forest"));
        Assert.False(Offered(game, it, "{1}"));
        var walker = Put(game, "Jace Beleren", P1);
        var loyalty = Counters(game, walker, "loyalty");
        Pay(game, it, "{1}");
        Assert.Equal(1, loyalty - Counters(game, walker, "loyalty"));
    }

    [Fact]
    public void Harvester_of_Misery_shrinks_all_others_or_one_from_the_hand()
    {
        var game = Open(new Mind("Foe"));
        ObjectId mine = Mine(game, power: 3, toughness: 3), foe = Foe(game, power: 3, toughness: 3), small = Foe(game, "Small");
        var it = Play(game, "Harvester of Misery", "{3}{B}{B}");
        Assert.Equal(("5/4", "1/1", "1/1", Zone.Graveyard, true), (PT(game, it), PT(game, mine), PT(game, foe), In(game, small), Has(game, it, "Menace")));
        Next(game, P1);
        Assert.Equal("3/3", PT(game, foe));
        Assert.False(Offered(game, it, "{1}{B}"));
        var held = Hold(game, Named("Harvester of Misery"));
        Pay(game, held, "{1}{B}");
        Assert.Equal((Zone.Graveyard, "1/1", "3/3"), (In(game, held), PT(game, foe), PT(game, mine)));
        Next(game, P0);
        Assert.Equal("3/3", PT(game, foe));
    }

    [Theory]
    [InlineData("Bayou|Hostile Desert", "Hostile Desert")]
    [InlineData("Bayou|Swamp", "Swamp")]
    public void Spinewoods_Armadillo_finds_a_basic_land_or_a_Desert_from_the_hand(string wants, string found)
    {
        var game = Open(new Mind(wants));
        foreach (var land in new[] { "Bayou", "Hostile Desert", "Swamp" })
            Put(game, land, P0, Zone.Library);
        var it = Hold(game, Named("Spinewoods Armadillo"));
        Pay(game, it, "{1}{G}");
        Assert.Equal((Zone.Graveyard, 23, found), (In(game, it), Life(game), game.State.Object(Assert.Single(game.P0().Hand)).Card.Name));
        Assert.Contains(game.Log.OfType<Revealed>(), x => x.Objects.SequenceEqual(game.P0().Hand));
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 0)]
    public void Spinewoods_Armadillo_wards_itself_with_three_mana(bool pays, int damage)
    {
        var game = Open(second: new Do("Spinewoods Armadillo", yes: pays));
        var it = Play(game, "Spinewoods Armadillo", "{4}{G}{G}");
        Assert.True(Has(game, it, "Reach"));
        Cast(game, "Shock", P1);
        Assert.Equal(damage, Damage(game, it));
    }

    [Theory]
    [InlineData("Shock", 1, 8)]
    [InlineData("Murder", 0, 49)]
    public void Divining_Witch_digs_for_the_card_named_beneath_six(string named, int found, int exiled)
    {
        var game = Open(new Mind(types: named));
        game.CardNamed = Named;
        var shock = Top(game, "Shock");
        Top(game, "Opt");
        Top(game, "Opt");
        var early = Top(game, "Shock");
        for (var i = 0; i < 5; i++)
            Top(game, "Plains");
        var it = Play(game, "Divining Witch", "{1}{B}");
        var held = Hold(game, Bear);
        Pay(game, it, "{1}{B}{T}");
        Assert.Equal((found, exiled, 49 - found - exiled), (Hand(game), Exiles(game), Library(game)));
        Assert.Equal(("Graveyard,Exile", found == 1 ? Zone.Hand : Zone.Exile), (Zones(game, held, early), In(game, shock)));
    }

    [Theory]
    [InlineData("Shock", "{R}")]
    [InlineData("Mountain", "")]
    public void Faldorn_Dread_Wolf_Herald_plays_the_top_card_from_exile_and_makes_a_wolf(string top, string mana)
    {
        var game = Open(new Mind("P1"));
        var it = Play(game, "Faldorn, Dread Wolf Herald", "{1}{R}{G}");
        Cast(game, "Shock");
        Assert.Equal("", Made(game));
        var (kept, card) = (Top(game, top), Top(game, top));
        var held = Hold(game, Bear);
        Pay(game, it, "{1}{T}");
        Assert.Equal("Graveyard,Exile", Zones(game, held, card));
        PlayFrom(game, card, mana);
        Assert.Equal("2/2 Green Creature Wolf", Made(game));
        if (top == "Mountain")
            Tap(game, card);
        Ready(game, it);
        Hold(game, Bear);
        Pay(game, it, "{1}{T}");
        Assert.Equal((Zone.Exile, top == "Shock"), (In(game, kept), MayPlay(game, kept, mana)));
        Next(game, P0);
        Assert.False(MayPlay(game, kept, mana));
    }

    [Theory]
    [InlineData("Foe", 1, 1)]
    [InlineData("Foe", 2, 0)]
    [InlineData("P1", 1, 0)]
    public void Vikya_Scorching_Stalwart_untaps_to_deal_her_power_and_draws_for_the_excess(string target, int toughness, int drawn)
    {
        var game = Open(new Mind(target));
        var it = Play(game, "Vikya, Scorching Stalwart", "{2}{W}");
        var foe = Foe(game, toughness: toughness);
        var held = Hold(game, Bear);
        Assert.False(Offered(game, it, "{4}{R}"));
        Tap(game, it);
        Pay(game, it, "{4}{R}");
        Assert.Equal((false, Zone.Graveyard, drawn), (Tapped(game, it), In(game, held), Hand(game)));
        Assert.Equal(target == "P1" ? (18, Zone.Battlefield) : (20, Zone.Graveyard), (Life(game, P1), In(game, foe)));
    }

    [Fact]
    public void Vikya_Scorching_Stalwart_trains_beside_a_stronger_creature()
    {
        var game = Open();
        var (it, mine) = (Enter(game, "Vikya, Scorching Stalwart"), Mine(game, power: 3));
        Fight(game, [it]);
        Assert.Equal("2/4", PT(game, it));
        Ready(game, it);
        Fight(game, [it, mine]);
        Assert.Equal("3/5", PT(game, it));
    }

    [Theory]
    [InlineData("Red", false, true)]
    [InlineData("Black", true, false)]
    public void Mondo_Gecko_becomes_a_color_and_is_hexproof_from_it(string color, bool burnt, bool murdered)
    {
        var game = Open(new Mind(says: color));
        var it = Play(game, "Mondo Gecko", "{1}{U}{U}");
        Assert.False(Offered(game, it, "{1}"));
        var held = Hold(game, Bear);
        Pay(game, it, "{1}");
        Assert.Equal((Zone.Graveyard, $"2/3 {color} Creature Lizard Mutant"), (In(game, held), Looks(game, it)));
        Assert.Equal((burnt, murdered), (Targetable(game, it, "Scorching Dragonfire", P1), Targetable(game, it, "Murder", P1)));
        Assert.True(Targetable(game, it, color == "Red" ? "Scorching Dragonfire" : "Murder", P0));
        Next(game, P1);
        Assert.Equal((true, true, "2/3 Blue Creature Lizard Mutant"), (Targetable(game, it, "Scorching Dragonfire", P1), Targetable(game, it, "Murder", P1), Looks(game, it)));
    }

    [Fact]
    public void Mondo_Gecko_draws_for_each_color_among_your_permanents_when_it_hits()
    {
        var game = Open();
        var it = Enter(game, "Mondo Gecko");
        Mine(game, cost: "{G}{B}");
        Mine(game, "Green");
        Put(game, Relic, P0);
        Foe(game, cost: "{R}");
        Fight(game, [it]);
        Assert.Equal((18, 3), (Life(game, P1), Hand(game)));
    }

    [Fact]
    public void Pestilent_Cauldron_makes_pests_and_mills_for_the_life_gained()
    {
        var game = Open();
        var it = Play(game, "Pestilent Cauldron // Restorative Burst", "{2}{B}");
        Assert.False(Offered(game, it, "", "Pest"));
        var held = Hold(game, Bear);
        Pay(game, it, "{T}", "Pest");
        Assert.Equal((Zone.Graveyard, "1/1 Black Green Creature Pest"), (In(game, held), Made(game)));
        Dies(game, Tokens(game)[0].Id);
        Assert.Equal(21, Life(game));
        Loses(game, 4);
        game.Emit(new LifeChanged(P0, 2, "test"));
        var (library, mine) = (Library(game, P1), Library(game));
        Ready(game, it);
        Pay(game, it, "{1}{T}", "mills");
        Assert.Equal((3, 3, mine), (library - Library(game, P1), Buried(game, P1), Library(game)));
    }

    [Fact]
    public void Pestilent_Cauldron_exiles_four_cards_of_one_graveyard()
    {
        var game = Open();
        var it = Enter(game, "Pestilent Cauldron // Restorative Burst");
        for (var i = 0; i < 3; i++)
        {
            Bury(game, Bear);
            Bury(game, Bear, P1);
        }
        Assert.False(Offered(game, it, "{4}", "exile four"));
        Bury(game, Trick, P1);
        Pay(game, it, "{4}{T}", "exile four");
        Assert.Equal((4, 0, 3, 1), (Exiles(game, P1), Buried(game, P1), Buried(game), Hand(game)));
    }

    [Fact]
    public void Restorative_Burst_returns_two_permanent_cards_and_heals_both()
    {
        var game = Open(new Mind("Trick|Relic|Dead|Jace Beleren"));
        ObjectId trick = Bury(game, Trick), relic = Bury(game, Relic), dead = Bury(game, Creature("Dead")), land = Bury(game, Named("Forest")), walker = Bury(game, Named("Jace Beleren"));
        var it = Spending(game, "Pestilent Cauldron // Restorative Burst", "{3}{G}{G}", back: true);
        Assert.Equal("Graveyard,Graveyard,Hand,Graveyard,Hand,Exile", Zones(game, trick, relic, dead, land, walker, it));
        Assert.Equal((24, 24), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Restorative_Burst_may_return_a_land_alone()
    {
        var game = Open();
        var land = Bury(game, Named("Forest"));
        Spending(game, "Pestilent Cauldron // Restorative Burst", "{3}{G}{G}", back: true);
        Assert.Equal(Zone.Hand, In(game, land));
    }

    [Fact]
    public void Wild_Mongrel_grows_and_changes_color_for_a_card()
    {
        var game = Open(new Mind(says: "Blue"));
        var it = Play(game, "Wild Mongrel", "{1}{G}");
        Assert.False(Offered(game, it));
        var held = Hold(game, Bear);
        Pay(game, it);
        Assert.Equal((Zone.Graveyard, "3/3 Blue Creature Dog"), (In(game, held), Looks(game, it)));
        Next(game, P1);
        Assert.Equal("2/2 Green Creature Dog", Looks(game, it));
    }

    [Fact]
    public void Birgi_God_of_Storytelling_keeps_the_red_mana_of_spells_through_the_turn()
    {
        var game = Open(new Mind("P1"));
        var it = Spending(game, "Birgi, God of Storytelling // Harnfel, Horn of Bounty", "{2}{R}");
        Assert.Equal("3/3 Red Creature God", Looks(game, it));
        Pool(game, "");
        var shock = Hold(game, Named("Shock"));
        PlayFrom(game, shock, "{R}");
        Assert.Equal("R", InPool(game));
        game.Emit(new ManaAdded(P0, Color.Green, 1));
        Combat(game, Step.BeginCombat, []);
        Combat(game, Step.Main2, []);
        Assert.Equal("R", InPool(game));
        Cast(game, "Shock", P1);
        Assert.Equal("R", InPool(game));
        Turn(game, P1);
        Assert.Equal("", InPool(game));
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 1)]
    public void Birgi_God_of_Storytelling_lets_creatures_boast_twice(bool there, int times)
    {
        var game = Open();
        if (there)
            Enter(game, "Birgi, God of Storytelling // Harnfel, Horn of Bounty");
        var braggart = Enter(game, "Axgard Braggart");
        Combat(game, Step.BeginCombat, []);
        Combat(game, Step.DeclareAttackers, [braggart]);
        for (var i = 0; i < times; i++)
            Pay(game, braggart, "{1}{W}");
        Assert.Equal((times, false), (Counters(game, braggart), Offered(game, braggart, "{1}{W}")));
    }

    [Fact]
    public void Harnfel_Horn_of_Bounty_exiles_two_to_play_this_turn()
    {
        var game = Open(new Mind("P1", "Bolt"));
        var it = Spending(game, "Birgi, God of Storytelling // Harnfel, Horn of Bounty", "{4}{R}", back: true);
        Assert.Equal("Red Artifact", Looks(game, it));
        Assert.False(Offered(game, it));
        var (deep, land, shock) = (Top(game, "Shock"), Top(game, "Mountain"), Top(game, "Shock"));
        var held = Hold(game, Named("Shock"));
        Pay(game, it);
        Assert.Equal("Graveyard,Exile,Exile,Library", Zones(game, held, land, shock, deep));
        Assert.False(MayPlay(game, held, "{R}"));
        PlayFrom(game, shock, "{R}");
        Assert.True(MayPlay(game, land, ""));
        Next(game, P0);
        Assert.Equal((18, false), (Life(game, P1), MayPlay(game, land, "")));
    }

    // ---- Cards exiled from graveyards and libraries ----------------------------------------------------------------

    [Theory]
    [InlineData("mine mine", true)]
    [InlineData("theirs theirs", true)]
    [InlineData("mine theirs", false)]
    [InlineData("mine relic", false)]
    public void Night_Soil_makes_a_saproling_of_two_creature_cards_of_one_graveyard(string cards, bool offered)
    {
        var game = Open();
        var it = Play(game, "Night Soil", "{G}{G}");
        var ids = cards.Split(' ').Select(x => Bury(game, x == "relic" ? Relic : Bear, x == "theirs" ? P1 : P0)).ToArray();
        Assert.Equal(offered, Offered(game, it, "{1}"));
        if (!offered)
            return;
        Pay(game, it, "{1}");
        Assert.Equal(("Exile,Exile", "1/1 Green Creature Saproling"), (Zones(game, ids), Made(game)));
    }

    [Fact]
    public void Despoiler_of_Souls_comes_back_for_two_other_creature_cards()
    {
        var game = Open();
        var it = Play(game, "Despoiler of Souls", "{B}{B}");
        var foe = Foe(game);
        Assert.False(Offered(game, it, "{B}{B}"));
        Next(game, P1);
        Assert.False(Blocks(game, it, foe));
        Dies(game, it);
        var one = Bury(game, Bear);
        Bury(game, Relic);
        Bury(game, Bear, P1);
        Assert.False(Offered(game, it, "{B}{B}"));
        var two = Bury(game, Bear);
        Pay(game, it, "{B}{B}");
        Assert.Equal("Battlefield,Exile,Exile", Zones(game, it, one, two));
    }

    [Fact]
    public void Thought_Lash_prevents_one_damage_for_each_card_exiled()
    {
        var game = Open();
        var it = Play(game, "Thought Lash", "{2}{U}{U}");
        var (foe, mine, library) = (Foe(game), Mine(game), Library(game));
        Pay(game, it);
        Pay(game, it);
        Assert.Equal((2, 2), (library - Library(game), Exiles(game)));
        Hit(game, foe, mine, 1);
        Hit(game, foe, P1, 1);
        Assert.Equal((1, 19), (Damage(game, mine), Life(game, P1)));
        Hit(game, foe, P0, 3);
        Assert.Equal(19, Life(game));
        Pay(game, it);
        Next(game, P1);
        Hit(game, foe, P0, 1);
        Assert.Equal(18, Life(game));
        foreach (var card in game.P0().Library)
            game.MoveToZone(card, Zone.Exile);
        Assert.False(Offered(game, it));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Thought_Lash_exiles_the_library_when_its_upkeep_is_not_paid(bool pays)
    {
        var game = Open(new Do(yes: pays));
        var it = Enter(game, "Thought Lash");
        var library = Library(game);
        Begin(game, Step.Upkeep);
        Assert.Equal(pays ? (Zone.Battlefield, library - 1) : (Zone.Graveyard, 0), (In(game, it), Library(game)));
        if (!pays)
            return;
        Begin(game, Step.Upkeep);
        Assert.Equal((2, library - 3), (Counters(game, it, "age"), Library(game)));
    }

    [Fact]
    public void Matoc_Lavamancer_deals_two_to_another_target_and_exiles_a_card_to_play()
    {
        var game = Open(new Mind("Matoc, Lavamancer|Foe"));
        var it = Play(game, "Matoc, Lavamancer", "{3}{R}");
        var foe = Foe(game, toughness: 3);
        Bury(game, Bear);
        Bury(game, Bear, P1);
        Assert.False(Offered(game, it, "{R}"));
        Bury(game, Bear);
        var (deep, shock) = (Top(game, "Shock"), Top(game, "Shock"));
        Pay(game, it, "{R}{T}");
        Assert.Equal((2, 0, 2, "Exile,Library"), (Damage(game, foe), Buried(game), Exiles(game) - 1, Zones(game, shock, deep)));
        Hit(game, it, P1, 3);
        Hit(game, foe, P1, 2);
        Assert.Equal(Zone.Library, In(game, deep));
        Assert.True(MayPlay(game, shock, "{R}"));
        Turn(game, P1);
        Turn(game, P0);
        Assert.True(MayPlay(game, shock, "{R}"));
        Turn(game, P1);
        Assert.False(MayPlay(game, shock, "{R}"));
    }

    [Theory]
    [InlineData("P1")]
    [InlineData("Foe")]
    public void Grim_Lavamancer_deals_two_for_two_cards_of_your_graveyard(string target)
    {
        var game = Open(new Mind(target));
        var it = Play(game, "Grim Lavamancer", "{R}");
        var foe = Foe(game, toughness: 3);
        Bury(game, Bear);
        Bury(game, Bear, P1);
        Assert.False(Offered(game, it, "{R}"));
        Bury(game, Named("Forest"));
        Pay(game, it, "{R}{T}");
        Assert.Equal(target == "P1" ? (18, 0) : (20, 2), (Life(game, P1), Damage(game, foe)));
        Assert.Equal((0, 2, 1), (Buried(game), Exiles(game), Buried(game, P1)));
    }

    static ObjectId Palace(Game game, string name)
    {
        var it = PlayLand(game, name);
        Assert.Equal((true, "U"), (Tapped(game, it), TapsFor(game, it)));
        for (var i = 0; i < 6; i++)
            Bury(game, Bear);
        Ready(game, it);
        Assert.False(Offered(game, it, "{1}{U}", "exile seven"));
        Bury(game, Bear);
        Assert.Equal("U", Makes(game, it, "{1}{U}", "exile seven"));
        Assert.Equal((7, 0, true), (Exiles(game), Buried(game), Tapped(game, it)));
        return it;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Sunken_Palace_copies_the_spell_its_mana_is_spent_on(bool anew)
    {
        var game = Open(new Mind(anew ? "Foe;Other" : "Foe", no: anew ? null : "new target"));
        var (foe, other) = (Foe(game), Foe(game, "Other"));
        Palace(game, "Sunken Palace");
        PlayFrom(game, Hold(game, Named("Unsummon")));
        Assert.Equal((Zone.Hand, anew ? Zone.Hand : Zone.Battlefield), (In(game, foe), In(game, other)));
        PlayFrom(game, Hold(game, Named("Opt")), "{U}");
        Assert.Equal(1, Hand(game));
    }

    [Fact]
    public void Sunken_Palace_copies_the_ability_its_mana_is_spent_on()
    {
        var game = Open();
        var mage = Enter(game, "Azure Mage");
        Palace(game, "Sunken Palace");
        game.Emit(new ManaAdded(P0, null, 3));
        game.Take(Abilities(game, mage).Single(), P0);
        Settle(game);
        Assert.Equal(2, Hand(game));
    }

    [Fact]
    public void Psychatog_eats_the_hand_and_the_graveyard()
    {
        var game = Open();
        var it = Play(game, "Psychatog", "{1}{U}{B}");
        Assert.False(Offered(game, it, text: "discard"));
        Hold(game, Bear);
        Pay(game, it, text: "discard");
        Assert.Equal(("2/3", 1), (PT(game, it), Buried(game)));
        Assert.False(Offered(game, it, text: "exile"));
        Bury(game, Trick);
        Pay(game, it, text: "exile");
        Assert.Equal(("3/4", 0, 2), (PT(game, it), Buried(game), Exiles(game)));
        Next(game, P1);
        Assert.Equal("1/2", PT(game, it));
    }

    [Fact]
    public void Onakke_Oathkeeper_returns_a_planeswalker_card_from_the_graveyard()
    {
        var game = Open(new Mind("Dead|Jace Beleren"));
        var it = Play(game, "Onakke Oathkeeper", "{1}{W}");
        var dead = Bury(game, Creature("Dead"));
        Bury(game, Named("Jace Beleren"), P1);
        Dies(game, it);
        Assert.False(Offered(game, it, "{4}{W}{W}"));
        var walker = Bury(game, Named("Jace Beleren"));
        Pay(game, it, "{4}{W}{W}");
        Assert.Equal(("Exile,Battlefield,Graveyard", 3), (Zones(game, it, walker, dead), Counters(game, walker, "loyalty")));
    }

    sealed class Raider(ObjectId walker) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision is ChooseAttackers attackers
            ? new DecisionResponse(Attacks: [.. attackers.Candidates.Select(x => (x, TargetRef.Of(walker)))])
            : new Do().Decide(state, decision);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Onakke_Oathkeeper_taxes_attacks_on_your_planeswalkers(int mana)
    {
        var game = Open(second: new Raider(new ObjectId(Open().State.NextObjectId)));
        var walker = Put(game, "Jace Beleren");
        Enter(game, "Onakke Oathkeeper");
        var (foe, other) = (Foe(game), Foe(game, "Other"));
        Turn(game, P1);
        Combat(game, Step.BeginCombat, []);
        Pool(game, $"{{{mana}}}", P1);
        Combat(game, Step.DeclareAttackers, []);
        Assert.Equal((mana, 0), (new[] { foe, other }.Count(x => game.State.Object(x).Attacking && game.State.Object(x).AttackTarget == TargetRef.Of(walker)), game.P1().Pool.Total));
    }

    [Fact]
    public void Cobbled_Lancer_is_cast_for_a_creature_card_and_draws_from_the_graveyard()
    {
        var game = Open();
        Bury(game, Trick);
        Assert.False(MayPlay(game, Hold(game, Named("Cobbled Lancer")), "{U}"));
        var dead = Bury(game, Bear);
        var it = Play(game, "Cobbled Lancer", "{U}");
        Assert.Equal("Battlefield,Exile", Zones(game, it, dead));
        Assert.False(Offered(game, it, "{3}{U}"));
        Dies(game, it);
        var hand = Hand(game);
        Pay(game, it, "{3}{U}");
        Assert.Equal((Zone.Exile, 1), (In(game, it), Hand(game) - hand));
    }

    [Fact]
    public void Stone_Docent_gains_life_and_surveils_from_the_graveyard()
    {
        var game = Open();
        var it = Play(game, "Stone Docent", "{1}{W}");
        Dies(game, it);
        var top = Top(game, Trick);
        OnlyAsASorcery(game, it, "{W}");
        Pay(game, it, "{W}");
        Assert.Equal((Zone.Exile, 22), (In(game, it), Life(game)));
        var surveilled = game.Log.OfType<Scryed>().Single(x => x.Surveil);
        Assert.Equal((P0, top), (surveilled.Player, surveilled.Top.Concat(surveilled.Bottom).Single()));
    }

    [Theory]
    [InlineData("{1}{U}", 20, true)]
    [InlineData("{1}", 18, false)]
    public void Synthesis_Pod_turns_a_spell_into_one_of_the_opponents_of_one_more(string mana, int life, bool casts)
    {
        var game = Open(new Mind(yes: casts));
        var it = Spending(game, "Synthesis Pod", "{3}{U}");
        Assert.False(Offered(game, it, mana));
        var deep = Top(game, Creature("Deep"), P1);
        var two = Top(game, Creature("Two"), P1);
        var (one, land) = (Top(game, Trick, P1), Top(game, "Plains", P1));
        var opt = Cast(game, "Opt", settle: false);
        Assert.True(Offered(game, it, mana));
        game.Take(Abilities(game, it).Single(), P0);
        Assert.Equal((Zone.Exile, 0, true, life), (In(game, opt), game.P0().Pool.Total, Tapped(game, it), Life(game)));
        Settle(game);
        Assert.Equal(("Exile,Library,Library,Library", casts ? Zone.Battlefield : Zone.Exile, 0), (Zones(game, opt, one, land, deep), In(game, two), Hand(game)));
        if (casts)
            Assert.Equal((P0, P1), (Whose(game, two), game.State.Object(two).Owner));
        Assert.Contains(game.Log.OfType<LibraryShuffled>(), x => x.Player == P1 && x.Order.Count == 43);
    }

    [Fact]
    public void Hostile_Desert_becomes_an_elemental_for_a_land_card()
    {
        var game = Open();
        var it = PlayLand(game, "Hostile Desert");
        Assert.Equal("C", TapsFor(game, it));
        Bury(game, Bear);
        Tap(game, it);
        Assert.False(Offered(game, it, "{2}"));
        var land = Bury(game, Named("Forest"));
        Pay(game, it, "{2}");
        Assert.Equal(("3/4 Colorless Creature Land Desert Elemental", Zone.Exile), (Looks(game, it), In(game, land)));
        Next(game, P1);
        Assert.Equal("Colorless Land Desert", Looks(game, it));
    }

    [Theory]
    [InlineData("Bear", "{G}", true)]
    [InlineData("Relic", "", false)]
    [InlineData("Fireball", "{R}", false)]
    public void Titans_Nest_pays_only_for_colored_spells_without_X(string spell, string mana, bool castable)
    {
        var game = Open(new Mind("P1"));
        var it = Play(game, "Titans' Nest", "{1}{B}{G}{U}");
        Assert.False(Offered(game, it));
        var dead = Bury(game, Bear);
        Pool(game, mana);
        game.Emit(new PriorityGiven(P0));
        game.Take(Abilities(game, it).Single(), P0);
        Assert.Equal((Zone.Exile, 0), (In(game, dead), game.State.Stack.Count));
        var card = Hold(game, spell switch { "Bear" => Bear, "Relic" => Relic, _ => Named(spell) });
        var way = Way(game, card) as CastSpell;
        if (spell == "Fireball")
            Assert.Equal(0, way?.MaxX ?? 0);
        else
            Assert.Equal(castable, way is not null);
        if (castable)
            PlayFrom(game, card);
    }

    [Fact]
    public void Titans_Nest_surveils_in_your_upkeep()
    {
        var game = Open();
        Enter(game, "Titans' Nest");
        Begin(game, Step.Upkeep, P1);
        Assert.Empty(game.Log.OfType<Scryed>());
        Next(game, P0, Step.Upkeep);
        Assert.Equal((true, P0), (game.Log.OfType<Scryed>().Single().Surveil, game.Log.OfType<Scryed>().Single().Player));
    }

    // ---- The source exiled -----------------------------------------------------------------------------------------

    [Fact]
    public void Karns_Sylex_destroys_nonland_permanents_of_mana_value_X_or_less()
    {
        var game = Open(new Mind(number: 2));
        var it = Play(game, "Karn's Sylex", "{3}");
        Assert.True(Tapped(game, it));
        Ready(game, it);
        ObjectId mine = Mine(game), relic = Put(game, Relic, P1), big = Foe(game, "Big", cost: "{2}{G}"), land = Land(game);
        OnlyAsASorcery(game, it, "{2}");
        Pay(game, it, "{2}", x: true);
        Assert.Equal("Exile,Graveyard,Graveyard,Battlefield,Battlefield", Zones(game, it, mine, relic, big, land));
    }

    [Fact]
    public void Karns_Sylex_forbids_paying_life_but_for_mana()
    {
        var game = Open();
        var vanguard = Put(game, "Adanto Vanguard");
        var land = Put(game, "Ifnir Deadlands");
        var theirs = Put(game, "Adanto Vanguard", P1);
        var pod = Hold(game, Named("Synthesis Pod"));
        Tap(game, land);
        Assert.True(Offered(game, vanguard) && Offered(game, theirs, by: P1) && MayPlay(game, pod, "{3}"));
        Enter(game, "Karn's Sylex");
        Assert.False(Offered(game, vanguard) || Offered(game, theirs, by: P1) || MayPlay(game, pod, "{3}"));
        Assert.True(MayPlay(game, pod, "{3}{U}"));
        Ready(game, land);
        Assert.Equal(("B", 19), (Makes(game, land, text: "pay 1 life"), Life(game)));
    }

    [Fact]
    public void Plaza_of_Heroes_protects_a_legendary_creature()
    {
        var game = Open(new Mind("Mine|Hero"));
        var it = PlayLand(game, "Plaza of Heroes");
        var mine = Mine(game);
        Assert.False(Offered(game, it, "{3}"));
        var hero = Put(game, Legend("Hero"), P0);
        Pay(game, it, "{3}{T}");
        Assert.Equal((Zone.Exile, true, true, false), (In(game, it), Has(game, hero, "Hexproof"), Has(game, hero, "Indestructible"), Has(game, mine, "Hexproof")));
        Next(game, P1);
        Assert.False(Has(game, hero, "Hexproof") || Has(game, hero, "Indestructible"));
    }

    [Theory]
    [InlineData(true, "{W}", false, true)]
    [InlineData(false, "{W}", false, false)]
    [InlineData(false, "{1}", false, true)]
    [InlineData(false, "{B}", true, true)]
    [InlineData(false, "{W}", true, false)]
    public void Plaza_of_Heroes_makes_any_color_for_legends_and_the_colors_of_legends(bool legendary, string cost, bool beside, bool castable)
    {
        var game = Open();
        Put(game, "Plaza of Heroes");
        Mine(game, cost: "{W}");
        if (beside)
            Put(game, Legend("Hero", cost: "{B}"), P0);
        var card = Hold(game, legendary ? Legend("New", cost: cost) : Creature("New", cost: cost));
        Assert.Equal(castable, MayPlay(game, card, ""));
    }

    [Theory]
    [InlineData(90, false)]
    [InlineData(91, true)]
    public void Bilbo_Birthday_Celebrant_throws_his_party_at_eleventy_one(int gained, bool offered)
    {
        var game = Open();
        var it = Play(game, "Bilbo, Birthday Celebrant", "{W}{B}{G}");
        game.Emit(new LifeChanged(P0, gained, "test"));
        var guests = new[] { Put(game, Creature("One"), P0, Zone.Library), Put(game, Creature("Two"), P0, Zone.Library), Put(game, Creature("Three"), P0, Zone.Library) };
        var relic = Put(game, Relic, P0, Zone.Library);
        Assert.Equal(offered, Offered(game, it, "{2}{W}{B}{G}"));
        if (!offered)
            return;
        Pay(game, it, "{2}{W}{B}{G}{T}");
        Assert.Equal("Exile,Library,Battlefield,Battlefield,Battlefield", Zones(game, [it, relic, .. guests]));
    }

    [Fact]
    public void Bilbo_Birthday_Celebrant_adds_one_to_life_gained()
    {
        var game = Open(second: new Do("P1"));
        Enter(game, "Bilbo, Birthday Celebrant");
        Cast(game, "Healing Salve");
        Cast(game, "Healing Salve", P1);
        Assert.Equal((24, 23), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData(5, false)]
    [InlineData(6, true)]
    public void Metallurgic_Summonings_returns_all_instants_and_sorceries_with_six_artifacts(int artifacts, bool offered)
    {
        var game = Open(new Mind("P1"));
        var it = Play(game, "Metallurgic Summonings", "{3}{U}{U}");
        var shock = Cast(game, "Lightning Strike");
        Assert.Equal("2/2 Colorless Artifact Creature Construct", Made(game));
        Cast(game, Relic);
        Cast(game, "Healing Salve", P1);
        Assert.Single(Tokens(game));
        for (var i = 2; i < artifacts; i++)
            Put(game, Relic, P0);
        Put(game, Relic, P1);
        ObjectId sorcery = Bury(game, Thing("Rite", "{1}", "Sorcery")), dead = Bury(game, Bear);
        Assert.Equal(offered, Offered(game, it, "{3}{U}{U}"));
        if (!offered)
            return;
        Pay(game, it, "{3}{U}{U}");
        Assert.Equal(("Exile,Hand,Hand,Graveyard", 1), (Zones(game, it, shock, sorcery, dead), Buried(game, P1)));
    }

    [Fact]
    public void Defenders_of_Humanity_come_twice_but_not_beside_creatures()
    {
        var game = Open(new Mind(number: 2));
        var it = Spending(game, "Defenders of Humanity", "{4}{W}");
        const string warriors = "2/2 White Creature Astartes Warrior; 2/2 White Creature Astartes Warrior";
        Assert.Equal(warriors, Made(game));
        Assert.All(Tokens(game), x => Assert.True(Has(game, x.Id, "Vigilance")));
        Assert.False(Offered(game, it, "{4}{W}"));
        foreach (var token in Tokens(game))
            game.MoveToZone(token.Id, Zone.Exile);
        Foe(game);
        Settle(game);
        Begin(game, Step.Upkeep, P1);
        game.Emit(new TurnBegan(2, P1));
        Assert.False(Offered(game, it, "{4}{W}"));
        game.Emit(new TurnBegan(3, P0));
        Begin(game, Step.Upkeep);
        Assert.True(Offered(game, it, "{4}{W}"));
        Pay(game, it, "{4}{W}", x: true);
        Assert.Equal((Zone.Exile, warriors), (In(game, it), Made(game)));
        Assert.All(Tokens(game), x => Assert.True(Has(game, x.Id, "Vigilance")));
    }

    [Theory]
    [InlineData("stays", Zone.Graveyard, Zone.Battlefield)]
    [InlineData("dies", Zone.Graveyard, Zone.Exile)]
    [InlineData("stolen", Zone.Battlefield, Zone.Exile)]
    public void Shifty_Doppelganger_lends_its_place_to_a_creature_card_for_a_turn(string what, Zone beast, Zone after)
    {
        var game = Open(new Mind("Relic|Beast"));
        var it = Play(game, "Shifty Doppelganger", "{2}{U}");
        var (relic, card) = (Hold(game, Relic), Hold(game, Creature("Beast")));
        Pay(game, it, "{3}{U}");
        Assert.Equal(("Exile,Hand,Battlefield", true), (Zones(game, it, relic, card), Has(game, card, "Haste")));
        if (what == "dies")
            Dies(game, card);
        if (what == "stolen")
            game.Emit(new ControlChanged(card, P1));
        Begin(game, Step.End);
        Assert.Equal((beast, after), (In(game, card), In(game, it)));
    }

    [Fact]
    public void Shifty_Doppelganger_stays_exiled_when_nothing_takes_its_place()
    {
        var game = Open(new Mind(yes: false));
        var it = Enter(game, "Shifty Doppelganger");
        var card = Hold(game, Creature("Beast"));
        Pay(game, it, "{3}{U}");
        Begin(game, Step.End);
        Assert.Equal("Exile,Hand", Zones(game, it, card));
    }

    [Fact]
    public void Aeon_Engine_is_exiled_and_two_players_still_take_turns()
    {
        var game = Open();
        var it = Play(game, "Aeon Engine", "{5}");
        Assert.True(Tapped(game, it));
        Ready(game, it);
        Pay(game, it, "{T}");
        Assert.Equal((Zone.Exile, P0), (In(game, it), game.State.ActivePlayer));
    }

    [Theory]
    [InlineData("Hero", false, true)]
    [InlineData("Hero", true, false)]
    [InlineData("Plain", false, false)]
    public void Senu_Keen_Eyed_Protector_comes_back_beside_an_unblocked_legend(string attacker, bool blocked, bool back)
    {
        var game = Open();
        var it = Play(game, "Senu, Keen-Eyed Protector", "{1}{W}");
        Assert.True(Has(game, it, "Flying") && Has(game, it, "Vigilance"));
        Pay(game, it, "{T}");
        var scried = game.Log.OfType<Scryed>().Single();
        Assert.Equal((Zone.Exile, 22, 2, false), (In(game, it), Life(game), scried.Top.Count + scried.Bottom.Count, scried.Surveil));
        var mine = Put(game, attacker == "Hero" ? Legend("Hero") : Creature("Plain"), P0);
        var foe = Foe(game);
        (ObjectId, ObjectId)[] blocks = blocked ? [(foe, mine)] : [];
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers })
            Combat(game, step, [mine], blocks);
        Assert.Equal((back, back), (In(game, it) == Zone.Battlefield, game.State.Object(it).Attacking));
        Combat(game, Step.CombatDamage, [mine], blocks);
        Assert.Equal(20 - (blocked ? 0 : 2) - (back ? 2 : 0), Life(game, P1));
    }

    [Fact]
    public void Selfless_Glyphweaver_makes_your_creatures_indestructible()
    {
        var game = Open();
        var it = Spending(game, "Selfless Glyphweaver // Deadly Vanity", "{2}{W}");
        Assert.Equal("2/3 White Creature Cleric Human", Looks(game, it));
        var (mine, foe) = (Mine(game), Foe(game));
        Pay(game, it);
        var later = Mine(game, "Later");
        Assert.Equal((Zone.Exile, true, false, false), (In(game, it), Has(game, mine, "Indestructible"), Has(game, foe, "Indestructible"), Has(game, later, "Indestructible")));
        Next(game, P1);
        Assert.False(Has(game, mine, "Indestructible"));
    }

    [Theory]
    [InlineData("Foe")]
    [InlineData("Jace Beleren")]
    public void Deadly_Vanity_spares_one_creature_or_planeswalker(string spared)
    {
        var game = Open(new Mind($"Relic|{spared}"));
        ObjectId[] all = [Mine(game), Foe(game), Put(game, "Jace Beleren", P1)];
        var relic = Put(game, Relic, P1);
        Spending(game, "Selfless Glyphweaver // Deadly Vanity", "{5}{B}{B}{B}", back: true);
        Assert.Equal(spared, game.State.Object(Assert.Single(all, x => In(game, x) == Zone.Battlefield)).Card.Name);
        Assert.Equal(Zone.Battlefield, In(game, relic));
    }

    [Fact]
    public void Zombie_Assassin_destroys_a_nonblack_creature_beyond_regeneration()
    {
        var game = Open(new Mind("Dark|River Boa"));
        var it = Play(game, "Zombie Assassin", "{4}{B}");
        var dark = Foe(game, "Dark", cost: "{B}");
        var boa = Put(game, "River Boa", P1);
        Use(game, boa, "regenerate", P1);
        Bury(game, Bear);
        Bury(game, Bear, P1);
        Assert.False(Offered(game, it));
        Bury(game, Trick);
        Pay(game, it, "{T}");
        Assert.Equal(("Exile,Graveyard,Battlefield", 3, 0), (Zones(game, it, boa, dark), Exiles(game), Buried(game)));
    }

    // ---- Life paid -------------------------------------------------------------------------------------------------

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Forsworn_Paladin_makes_treasures_and_poisons_with_their_mana(bool treasure)
    {
        var game = Open(new Mind("Mine", says: "Black"));
        var it = Play(game, "Forsworn Paladin", "{B}");
        Assert.True(Has(game, it, "Menace"));
        Pay(game, it, "{1}{B}{T}", "Treasure");
        Assert.Equal((19, 1), (Life(game), On(game, "Treasure")));
        var mine = Mine(game);
        if (treasure)
            Assert.Equal("B", Makes(game, Tokens(game)[0].Id));
        else
            Pool(game, "{B}");
        game.Emit(new ManaAdded(P0, null, 2));
        game.Take(Abilities(game, it).Single(x => x.Text.Contains("+2/+0")), P0);
        Settle(game);
        Assert.Equal(("4/2", treasure, treasure ? 0 : 1), (PT(game, mine), Has(game, mine, "Deathtouch"), On(game, "Treasure")));
        Next(game, P1);
        Assert.Equal(("2/2", false), (PT(game, mine), Has(game, mine, "Deathtouch")));
    }

    [Fact]
    public void Griselbrand_draws_seven_for_seven_life()
    {
        var game = Open();
        var it = Play(game, "Griselbrand", "{4}{B}{B}{B}{B}");
        Assert.True(Has(game, it, "Flying") && Has(game, it, "Lifelink"));
        Pay(game, it);
        Assert.Equal((13, 7), (Life(game), Hand(game)));
        Pay(game, it);
        Assert.Equal((6, 14), (Life(game), Hand(game)));
        Assert.False(Offered(game, it));
    }

    [Fact]
    public void Adanto_Vanguard_is_bigger_while_attacking()
    {
        var game = Open();
        var it = Play(game, "Adanto Vanguard", "{1}{W}");
        var foe = Foe(game);
        Assert.Equal("1/1", PT(game, it));
        Combat(game, Step.BeginCombat, []);
        Combat(game, Step.DeclareAttackers, [it]);
        Assert.Equal("3/1", PT(game, it));
        Combat(game, Step.DeclareBlockers, [it]);
        Combat(game, Step.CombatDamage, [it]);
        Assert.Equal(17, Life(game, P1));
        game.Emit(new CombatEnded());
        Ready(game, it);
        Turn(game, P1);
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers })
            Combat(game, step, [foe], (it, foe));
        Assert.Equal((foe, "1/1"), (game.State.Object(it).Blocking, PT(game, it)));
    }

    [Fact]
    public void Adanto_Vanguard_is_indestructible_for_four_life()
    {
        var game = Open(new Mind("Adanto Vanguard"));
        var it = Enter(game, "Adanto Vanguard");
        Pay(game, it);
        Assert.Equal((16, true), (Life(game), Has(game, it, "Indestructible")));
        Cast(game, "Murder");
        Assert.Equal(Zone.Battlefield, In(game, it));
        Next(game, P1);
        Assert.False(Has(game, it, "Indestructible"));
        Loses(game, 13);
        Assert.False(Offered(game, it));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Aether_Storm_stops_creature_spells_until_either_player_pays(int payer)
    {
        var game = Open();
        var (mine, robot, theirs) = (Hold(game, Bear), Hold(game, Thing("Robot", "{2}", "Artifact", "Creature")), Hold(game, Creature("Theirs") with { Keywords = ["Flash"] }, P1));
        Assert.True(MayPlay(game, mine, "{1}{G}") && MayPlay(game, theirs, "{1}{G}", P1));
        var it = Play(game, "Aether Storm", "{3}{U}");
        Assert.False(MayPlay(game, mine, "{1}{G}") || MayPlay(game, robot, "{2}") || MayPlay(game, theirs, "{1}{G}", P1));
        Assert.True(MayPlay(game, Hold(game, Relic), "{1}"));
        var who = new PlayerId(payer);
        Pay(game, it, by: who);
        Assert.Equal((Zone.Graveyard, 16, 20), (In(game, it), Life(game, who), Life(game, payer == 0 ? P1 : P0)));
        Assert.True(MayPlay(game, mine, "{1}{G}"));
    }

    [Fact]
    public void Scientist_Supreme_copies_an_activated_ability_of_an_artifact()
    {
        var game = Open(new Mind("P1;Rod of Ruin;Foe"));
        var it = Play(game, "Scientist Supreme of A.I.M.", "{U}{B}");
        var foe = Foe(game, toughness: 4);
        var (rod, mage, theirs) = (Put(game, "Rod of Ruin"), Put(game, "Azure Mage"), Put(game, "Rod of Ruin", P1));
        Assert.False(Offered(game, it));
        Pay(game, mage, "{3}{U}", settle: false);
        Pay(game, theirs, "{3}{T}", by: P1, settle: false);
        Assert.False(Offered(game, it));
        Settle(game);
        var (life, mine) = (Life(game, P1), Life(game));
        Pay(game, rod, "{3}{T}", settle: false);
        Pay(game, it);
        Assert.Equal((life - 1, mine - 2, 1), (Life(game, P1), Life(game), Damage(game, foe)));
        Ready(game, rod);
        Pay(game, rod, "{3}{T}", settle: false);
        Assert.False(Offered(game, it));
        Settle(game);
        Next(game, P1);
        Ready(game, rod);
        Pay(game, rod, "{3}{T}", settle: false);
        Assert.False(Offered(game, it));
    }

    [Fact]
    public void Scientist_Supreme_copies_a_triggered_ability_of_an_artifact()
    {
        var game = Open();
        var it = Enter(game, "Scientist Supreme of A.I.M.");
        Cast(game, "Alchemist's Vial", settle: false);
        ResolveTop(game);
        Assert.Equal(0, Hand(game));
        Pay(game, it);
        Assert.Equal(2, Hand(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Necropotence_gives_the_exiled_card_at_your_own_end_step(bool stays)
    {
        var game = Open();
        var it = Play(game, "Necropotence", "{B}{B}{B}");
        Next(game, P1);
        var (first, second) = (game.P0().Library[0], game.P0().Library[1]);
        Pay(game, it);
        Assert.Equal((19, Zone.Exile, true, false), (Life(game), In(game, first), game.State.Object(first).FaceDown, game.State.Object(first).IsKnownTo(P0)));
        if (!stays)
            Dies(game, it);
        Begin(game, Step.End, P1);
        Assert.Equal(Zone.Exile, In(game, first));
        Next(game, P0);
        Assert.Equal(Zone.Exile, In(game, first));
        Begin(game, Step.End);
        Assert.Equal("Hand,Library", Zones(game, first, second));
    }

    [Fact]
    public void Necropotence_skips_your_draw_and_exiles_what_you_discard()
    {
        var game = Open();
        Enter(game, "Necropotence");
        Turn(game, P1);
        Combat(game, Step.Draw, []);
        Assert.Equal(1, Hand(game, P1));
        Turn(game, P0);
        Combat(game, Step.Draw, []);
        Assert.Equal(0, Hand(game));
        var held = Hold(game, Bear);
        Pay(game, Enter(game, "Wild Mongrel"));
        Assert.Equal(Zone.Exile, In(game, held));
    }

    [Fact]
    public void Phyrexian_Colossus_untaps_for_eight_life_only()
    {
        var game = Open();
        var it = Tap(game, Play(game, "Phyrexian Colossus", "{7}"));
        Turn(game, P0);
        Assert.True(Tapped(game, it));
        Pay(game, it);
        Assert.Equal((false, 12), (Tapped(game, it), Life(game)));
        Loses(game, 5);
        Assert.False(Offered(game, it));
    }

    [Theory]
    [InlineData(2, 12)]
    [InlineData(3, 20)]
    public void Phyrexian_Colossus_takes_three_to_block(int blockers, int life)
    {
        var game = Open();
        var it = Enter(game, "Phyrexian Colossus");
        Fight(game, [it], [.. Enumerable.Range(0, blockers).Select(_ => (Foe(game), it))]);
        Assert.Equal(life, Life(game, P1));
    }

    // ---- Energy ----------------------------------------------------------------------------------------------------

    static void Charge(Game game, int energy) => game.Emit(new EnergyChanged(P0, energy - Energy(game)));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Aetherworks_Marvel_casts_one_of_the_top_six_cards(bool casts)
    {
        var game = Open(new Mind("Shock|P1", yes: casts));
        var it = Play(game, "Aetherworks Marvel", "{4}");
        Dies(game, Mine(game));
        Dies(game, Small(game, "Spawn", 1, 1));
        Dies(game, Foe(game));
        Assert.Equal(2, Energy(game));
        var seventh = Top(game, "Shock");
        ObjectId[] six = [Top(game, "Forest"), Top(game, "Forest"), Top(game, "Shock"), Top(game, "Forest"), Top(game, "Murder"), Top(game, "Forest")];
        Charge(game, 5);
        Assert.False(Offered(game, it));
        Charge(game, 6);
        Pay(game, it, "{T}");
        Assert.Equal((0, casts ? 18 : 20), (Energy(game), Life(game, P1)));
        Assert.Equal((seventh, casts ? Zone.Graveyard : Zone.Library), (game.P0().Library[0], In(game, six[2])));
        Assert.Equal(six.Where(x => !casts || x != six[2]).OrderBy(x => x.Value), game.P0().Library.TakeLast(casts ? 5 : 6).OrderBy(x => x.Value));
    }

    [Theory]
    [InlineData(5, 5)]
    [InlineData(1, 3)]
    public void Peema_Aether_Seer_gives_energy_equal_to_the_greatest_power(int beside, int energy)
    {
        var game = Open();
        Mine(game, power: beside);
        Foe(game, power: 7);
        Play(game, "Peema Aether-Seer", "{3}{G}");
        Assert.Equal(energy, Energy(game));
    }

    [Fact]
    public void Peema_Aether_Seer_makes_a_creature_block()
    {
        var game = Open(new Mind("Foe"));
        var it = Enter(game, "Peema Aether-Seer");
        var (foe, other) = (Foe(game), Foe(game, "Other"));
        Pay(game, it);
        Assert.Equal(0, Energy(game));
        Assert.False(Offered(game, it));
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers })
            Combat(game, step, [it]);
        Assert.Equal((it, null), (game.State.Object(foe).Blocking, game.State.Object(other).Blocking));
        game.Emit(new CombatEnded());
        Turn(game, P0);
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers })
            Combat(game, step, [it]);
        Assert.Equal((true, null), (game.State.Object(it).Attacking, game.State.Object(foe).Blocking));
    }

    [Fact]
    public void Spontaneous_Artist_hurries_a_creature_for_energy()
    {
        var game = Open(new Mind("Test Bear"));
        var it = Play(game, "Spontaneous Artist", "{3}{R}");
        Assert.Equal(1, Energy(game));
        var bear = Cast(game, Bear);
        Assert.False(Attacks(game, bear));
        Combat(game, Step.Main2, []);
        Pay(game, it);
        Assert.Equal((0, true), (Energy(game), Has(game, bear, "Haste")));
        Assert.True(Attacks(game, bear));
        Next(game, P1);
        Assert.False(Has(game, bear, "Haste") || Offered(game, it));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Rex_Cyber_Hound_eats_a_brain_and_has_its_abilities(int owner)
    {
        var game = Open(new Mind("Trick|Grim Lavamancer;P1"));
        var it = Play(game, "Rex, Cyber-Hound", "{1}{W}{U}");
        Fight(game, [it]);
        Assert.Equal((18, 2, 0, 2), (Life(game, P1), Buried(game, P1), Buried(game), Energy(game)));
        Combat(game, Step.Main2, []);
        Bury(game, Trick, P1);
        Assert.False(Offered(game, it));
        var brain = Bury(game, Named("Grim Lavamancer"), new PlayerId(owner));
        Begin(game, Step.Upkeep);
        Assert.False(Offered(game, it));
        Begin(game, Step.Main1);
        Pay(game, it);
        Assert.Equal((Zone.Exile, 1, 0), (In(game, brain), Counters(game, brain, "brain"), Energy(game)));
        Put(game, Named("Azure Mage"), P0, Zone.Exile);
        Assert.Empty(Abilities(game, it));
        Ready(game, it);
        Bury(game, Bear);
        Bury(game, Bear);
        Pay(game, it, "{R}{T}");
        Assert.Equal((16, 0), (Life(game, P1), Buried(game)));
    }

    [Fact]
    public void Bristling_Hydra_grows_and_hides_for_three_energy()
    {
        var game = Open();
        var it = Play(game, "Bristling Hydra", "{2}{G}{G}");
        Assert.Equal(3, Energy(game));
        Pay(game, it);
        Assert.Equal((0, "5/4", 1, true), (Energy(game), PT(game, it), Counters(game, it), Has(game, it, "Hexproof")));
        Charge(game, 2);
        Assert.False(Offered(game, it));
        Next(game, P1);
        Assert.Equal(("5/4", false), (PT(game, it), Has(game, it, "Hexproof")));
    }

    // ---- Counters --------------------------------------------------------------------------------------------------

    [Fact]
    public void Netherborn_Altar_costs_three_life_for_each_soul_counter()
    {
        var game = Open();
        var it = Play(game, "Netherborn Altar", "{1}{B}");
        Pay(game, it, "{T}");
        Assert.Equal((1, 17), (Counters(game, it, "soul"), Life(game)));
        Ready(game, it);
        Pay(game, it, "{T}", settle: false);
        Assert.Equal((2, 17), (Counters(game, it, "soul"), Life(game)));
        Settle(game);
        Assert.Equal(11, Life(game));
        Ready(game, it);
        Pay(game, it, "{T}", settle: false);
        Dies(game, it);
        Assert.Equal(2, Life(game));
    }

    [Fact]
    public void Tayam_Luminous_Enigma_gives_vigilance_counters_and_takes_three_to_return_a_permanent()
    {
        var game = Open(new Mind("Big|Trick|Deep|Two"));
        var it = Play(game, "Tayam, Luminous Enigma", "{1}{W}{B}{G}");
        Assert.Equal(0, Counters(game, it, "vigilance"));
        var (bear, foe) = (Cast(game, Bear), Foe(game));
        Assert.Equal((1, 0, true), (Counters(game, bear, "vigilance"), Counters(game, foe, "vigilance"), Has(game, bear, "Vigilance")));
        Count(game, foe, "+1/+1", 3);
        Count(game, it, "charge", 1);
        Assert.False(Offered(game, it, "{3}"));
        var another = Cast(game, Creature("Another"));
        var deep = Top(game, Creature("Deep"));
        ObjectId[] milled = [Top(game, Creature("Big", cost: "{2}{G}{G}")), Top(game, Trick), Top(game, Thing("Two", "{3}", "Enchantment"))];
        Pay(game, it, "{3}");
        Assert.Equal((0, 0, 0, 3), (Counters(game, bear, "vigilance"), Counters(game, it, "charge"), Counters(game, another, "vigilance"), Counters(game, foe)));
        Assert.Equal(("Graveyard,Graveyard,Battlefield", Zone.Library), (Zones(game, milled), In(game, deep)));
    }

    [Theory]
    [InlineData(0, true, Zone.Hand)]
    [InlineData(1, true, Zone.Battlefield)]
    [InlineData(1, false, Zone.Hand)]
    public void Scholar_of_New_Horizons_finds_a_Plains_card(int theirs, bool yes, Zone zone)
    {
        var game = Open(new Mind("Forest|Savannah", yes: yes));
        var it = Play(game, "Scholar of New Horizons", "{1}{W}");
        Assert.Equal("2/2", PT(game, it));
        Land(game);
        Lands(game, 1 + theirs, of: P1);
        var savannah = Put(game, "Savannah", P0, Zone.Library);
        Pay(game, it, "{T}");
        Assert.Equal(("1/1", zone), (PT(game, it), In(game, savannah)));
        if (zone == Zone.Battlefield)
            Assert.True(Tapped(game, savannah));
        Assert.Contains(game.Log.OfType<Revealed>(), x => x.Objects.Contains(savannah));
        Ready(game, it);
        Assert.False(Offered(game, it));
        var relic = Put(game, Relic, P1);
        Count(game, relic, "charge", 1);
        Assert.False(Offered(game, it));
        var mine = Put(game, Relic, P0);
        Count(game, mine, "charge", 1);
        Pay(game, it, "{T}");
        Assert.Equal(0, Counters(game, mine, "charge"));
    }

    [Fact]
    public void Flitterwing_Nuisance_draws_for_each_creature_that_hits_this_turn()
    {
        var game = Open();
        var it = Play(game, "Flitterwing Nuisance", "{U}");
        Assert.Equal(("1/1", 1, true), (PT(game, it), Counters(game, it, "-1/-1"), Has(game, it, "Flying")));
        Pay(game, it, "{2}{U}");
        Assert.Equal("2/2", PT(game, it));
        Assert.False(Offered(game, it, "{2}{U}"));
        var (mine, blocked, foe) = (Mine(game), Mine(game, "Blocked"), Foe(game));
        Hit(game, mine, P1, 1, combat: false);
        Assert.Equal(0, Hand(game));
        Fight(game, [it, mine, blocked], (foe, blocked));
        Assert.Equal((15, 2), (Life(game, P1), Hand(game)));
        Turn(game, P0);
        Fight(game, [it]);
        Assert.Equal((13, 2), (Life(game, P1), Hand(game)));
    }

    [Fact]
    public void Flitterwing_Nuisance_draws_for_damage_to_a_planeswalker_too()
    {
        var game = Open(new Raider(new ObjectId(Open().State.NextObjectId)));
        var walker = Put(game, "Jace Beleren", P1);
        var it = Enter(game, "Flitterwing Nuisance");
        Pay(game, it, "{2}{U}");
        Fight(game, [it]);
        Assert.Equal((1, 1, 20), (Counters(game, walker, "loyalty"), Hand(game), Life(game, P1)));
    }

    [Fact]
    public void Ulasht_the_Hate_Seed_spends_the_counters_of_red_and_green_company()
    {
        var game = Open(new Mind("P1|Foe", says: "damage;token"));
        Mine(game, "Red", cost: "{R}");
        Mine(game, "Green", cost: "{G}");
        Mine(game, "Both", cost: "{R}{G}");
        Mine(game, "Blue", cost: "{U}");
        var foe = Foe(game);
        var it = Play(game, "Ulasht, the Hate Seed", "{2}{R}{G}");
        Assert.Equal("4/4", PT(game, it));
        Pay(game, it, "{1}");
        Assert.Equal((1, "3/3", 0), (Damage(game, foe), PT(game, it), Tokens(game).Count));
        Pay(game, it, "{1}");
        Assert.Equal((1, "2/2", "1/1 Green Creature Saproling"), (Damage(game, foe), PT(game, it), Made(game)));
    }

    [Theory]
    [InlineData(4, 4)]
    [InlineData(5, 10)]
    public void Apocalypse_Hydra_doubles_from_five_and_shoots(int x, int counters)
    {
        var game = Open(new Mind("P1"));
        var it = Spending(game, "Apocalypse Hydra", $"{{{x}}}{{R}}{{G}}");
        Assert.Equal((counters, $"{counters}/{counters}"), (Counters(game, it), PT(game, it)));
        Pay(game, it, "{1}{R}");
        Assert.Equal((counters - 1, 19), (Counters(game, it), Life(game, P1)));
    }

    [Fact]
    public void Deathbringer_Thoctar_shoots_with_counters_for_the_dead()
    {
        var game = Open(new Mind("Foe"));
        var it = Play(game, "Deathbringer Thoctar", "{4}{B}{R}");
        Assert.False(Offered(game, it));
        Dies(game, Foe(game));
        Dies(game, Mine(game));
        Dies(game, Put(game, Relic, P0));
        Assert.Equal("5/5", PT(game, it));
        var foe = Foe(game, toughness: 1);
        Pay(game, it);
        Assert.Equal((Zone.Graveyard, "5/5"), (In(game, foe), PT(game, it)));
        var big = Foe(game, toughness: 3);
        Pay(game, it);
        Assert.Equal((1, "4/4"), (Damage(game, big), PT(game, it)));
    }

    [Fact]
    public void Deathbringer_Thoctar_may_stay_as_it_is()
    {
        var game = Open(new Mind(yes: false));
        var it = Enter(game, "Deathbringer Thoctar");
        Dies(game, Foe(game));
        Assert.Equal("3/3", PT(game, it));
    }

    [Fact]
    public void Kurbis_Harvest_Celebrant_shields_another_creature_with_a_counter()
    {
        var game = Open(new Mind("Kurbis, Harvest Celebrant|Plain|Mine"));
        var it = Spending(game, "Kurbis, Harvest Celebrant", "{3}{G}{G}");
        Assert.Equal("5/5", PT(game, it));
        var (foe, plain) = (Foe(game), Mine(game, "Plain"));
        Assert.False(Offered(game, it));
        var mine = Mine(game);
        Count(game, mine, "+1/+1", 1);
        Pay(game, it);
        Assert.Equal("4/4", PT(game, it));
        Count(game, mine, "+1/+1", -1);
        Hit(game, foe, mine, 5);
        Hit(game, foe, mine, 5);
        Hit(game, foe, plain, 1);
        Assert.Equal((0, Zone.Battlefield, 1), (Damage(game, mine), In(game, mine), Damage(game, plain)));
        Next(game, P1);
        Hit(game, foe, mine, 1);
        Assert.Equal(1, Damage(game, mine));
    }

    [Fact]
    public void Kurbis_Harvest_Celebrant_enters_with_two_counters_for_no_X()
    {
        var game = Open();
        Assert.Equal("2/2", PT(game, Spending(game, "Kurbis, Harvest Celebrant", "{G}{G}")));
    }

    [Fact]
    public void Font_of_Agonies_fills_with_life_paid_and_destroys_for_four()
    {
        var game = Open(new Mind("Foe"));
        var it = Play(game, "Font of Agonies", "{B}");
        var foe = Foe(game);
        Hit(game, foe, P0, 3);
        Put(game, "Adanto Vanguard", P1);
        Pay(game, game.State.Battlefield.Single(x => x.Card.Name == "Adanto Vanguard").Id, by: P1);
        Assert.Equal(0, Counters(game, it, "blood"));
        var land = PlayLand(game, "Ifnir Deadlands");
        Assert.Equal("B", Makes(game, land, text: "pay 1 life"));
        Settle(game);
        Assert.Equal(1, Counters(game, it, "blood"));
        Count(game, it, "blood", 2);
        Assert.False(Offered(game, it, "{1}{B}"));
        Pay(game, Enter(game, "Adanto Vanguard"));
        Assert.Equal(7, Counters(game, it, "blood"));
        Pay(game, it, "{1}{B}");
        Assert.Equal((3, Zone.Graveyard), (Counters(game, it, "blood"), In(game, foe)));
    }

    [Fact]
    public void Otherworldly_Escort_comes_back_as_a_spirit_and_punishes_who_hurt_you()
    {
        var game = Open(new Mind("Other|Foe"));
        var (foe, other) = (Foe(game), Foe(game, "Other"));
        Next(game, P1);
        var held = Hold(game, Named("Otherworldly Escort"));
        PlayFrom(game, held, "{3}{W}");
        Assert.Equal("4/3 White Creature Detective Human", Looks(game, held));
        Dies(game, held);
        Assert.Equal(("4/3 White Creature Detective Spirit", 4), (Looks(game, held), Counters(game, held, "charge")));
        game.Emit(new SummoningSicknessCleared(P0));
        Hit(game, other, held, 1);
        Assert.False(Offered(game, held, "{1}{W}"));
        Hit(game, foe, P0, 1);
        Pay(game, held, "{1}{W}{T}");
        Assert.Equal(("Graveyard,Battlefield", 3), (Zones(game, foe, other), Counters(game, held, "charge")));
        Hit(game, other, P0, 1);
        Next(game, P0);
        Ready(game, held);
        Assert.False(Offered(game, held, "{1}{W}"));
        Dies(game, held);
        Assert.Equal(Zone.Graveyard, In(game, held));
    }

    [Fact]
    public void Angelheart_Vial_turns_damage_into_life_and_a_card()
    {
        var game = Open();
        var it = Play(game, "Angelheart Vial", "{5}");
        var foe = Foe(game);
        Hit(game, foe, P0, 3);
        Hit(game, foe, P1, 3);
        Assert.Equal(3, Counters(game, it, "charge"));
        Assert.False(Offered(game, it, "{2}"));
        Hit(game, foe, P0, 2, combat: false);
        Pay(game, it, "{2}{T}");
        Assert.Equal((1, 17, 1), (Counters(game, it, "charge"), Life(game), Hand(game)));
    }

    [Theory]
    [InlineData(false, 20, 1)]
    [InlineData(true, 20, 0)]
    public void Delifs_Cube_trades_the_damage_of_an_unblocked_attacker_for_a_counter(bool blocked, int life, int counters)
    {
        var game = Open(new Mind("Foe|Mine"));
        var it = Play(game, "Delif's Cube", "{1}");
        var (mine, foe) = (Mine(game), Foe(game, toughness: 3));
        Pay(game, it, "{2}{T}", "cube counter on");
        Fight(game, [mine], blocked ? [(foe, mine)] : []);
        Assert.Equal((life, counters, blocked ? 2 : 0), (Life(game, P1), Counters(game, it, "cube"), Damage(game, foe)));
        Turn(game, P0);
        if (blocked)
            return;
        Fight(game, [mine]);
        Assert.Equal((18, 1), (Life(game, P1), Counters(game, it, "cube")));
    }

    [Fact]
    public void Delifs_Cube_regenerates_a_creature_for_a_cube_counter()
    {
        var game = Open(new Mind("Foe"), new Do("Foe"));
        var it = Enter(game, "Delif's Cube");
        var foe = Foe(game);
        Assert.False(Offered(game, it, "{2}", "regenerate"));
        Count(game, it, "cube", 1);
        Pay(game, it, "{2}", "regenerate");
        Assert.Equal(0, Counters(game, it, "cube"));
        Cast(game, "Murder", P1);
        Assert.Equal((Zone.Battlefield, true), (In(game, foe), Tapped(game, foe)));
        Cast(game, "Murder", P1);
        Assert.Equal(Zone.Graveyard, In(game, foe));
    }

    [Fact]
    public void Rasputin_Dreamweaver_spends_dreams_on_mana_and_shields()
    {
        var game = Open();
        var it = Play(game, "Rasputin Dreamweaver", "{4}{W}{U}");
        Assert.Equal(7, Counters(game, it, "dream"));
        Assert.Equal(("C", 6), (Makes(game, it), Counters(game, it, "dream")));
        Pay(game, it, text: "prevent");
        Assert.Equal(5, Counters(game, it, "dream"));
        var foe = Foe(game);
        Hit(game, foe, it, 1);
        Assert.Equal((Zone.Battlefield, 0), (In(game, it), Damage(game, it)));
        Pay(game, it, text: "prevent");
        Next(game, P1);
        Hit(game, foe, it, 1);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData(false, 3, 4)]
    [InlineData(true, 3, 3)]
    [InlineData(false, 7, 7)]
    public void Rasputin_Dreamweaver_dreams_again_after_a_turn_begun_untapped(bool tapped, int before, int after)
    {
        var game = Open();
        var it = Enter(game, "Rasputin Dreamweaver");
        Count(game, it, "dream", before - 7);
        if (tapped)
            Tap(game, it);
        typeof(Game).GetMethod("Cleanup", Hidden).Invoke(game, null);
        game.Emit(new TurnBegan(game.State.Turn + 1, P0));
        game.Emit(new TurnBeganWith([.. game.State.Battlefield.Select(x => new PermanentAtTurnStart(x.Id, x.Controller, x.Tapped, x.ZoneChangeCount))]));
        Combat(game, Step.Untap, []);
        Combat(game, Step.Upkeep, []);
        Assert.Equal(after, Counters(game, it, "dream"));
        Count(game, it, "dream", 9);
        Assert.Equal(7, Counters(game, it, "dream"));
    }

    [Fact]
    public void Peter_Parkers_Camera_copies_an_ability_with_new_targets()
    {
        var game = Open(new Mind("P1;Grim Lavamancer;Foe"));
        var it = Play(game, "Peter Parker's Camera", "{1}");
        Assert.Equal(3, Counters(game, it, "film"));
        var (foe, mine) = (Foe(game, toughness: 3), Put(game, "Grim Lavamancer"));
        Assert.False(Offered(game, it, "{2}"));
        Bury(game, Bear);
        Bury(game, Bear);
        Pay(game, mine, "{R}{T}", settle: false);
        Pay(game, it, "{2}{T}");
        Assert.Equal((2, 18, 2), (Counters(game, it, "film"), Life(game, P1), Damage(game, foe)));
    }

    [Fact]
    public void Peter_Parkers_Camera_copies_triggers_too_but_only_yours()
    {
        var game = Open();
        var it = Enter(game, "Peter Parker's Camera");
        Next(game, P1);
        Cast(game, "Alchemist's Vial", P1, settle: false);
        ResolveTop(game);
        Assert.False(Offered(game, it, "{2}"));
        Settle(game);
        Next(game, P0);
        Cast(game, "Alchemist's Vial", settle: false);
        ResolveTop(game);
        Pay(game, it, "{2}{T}");
        Assert.Equal((2, 1), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Argent_Dais_fills_when_two_attack_and_exiles_for_two_cards()
    {
        var game = Open(new Mind("Argent Dais|Forest|Foe"));
        var it = Play(game, "Argent Dais", "{1}{W}");
        var (mine, other, foe, second) = (Mine(game), Mine(game, "Other"), Foe(game), Foe(game, "Second"));
        Land(game);
        Assert.Equal(2, Counters(game, it, "oil"));
        Fight(game, [mine]);
        Assert.Equal(2, Counters(game, it, "oil"));
        Ready(game, mine);
        Fight(game, [mine, other]);
        Assert.Equal(3, Counters(game, it, "oil"));
        Next(game, P1);
        Fight(game, [foe, second]);
        Assert.Equal(4, Counters(game, it, "oil"));
        Pay(game, it, "{2}{T}");
        Assert.Equal((2, Zone.Exile, 2, 0), (Counters(game, it, "oil"), In(game, foe), Hand(game, P1), Hand(game)));
    }

    [Fact]
    public void Staff_of_the_Storyteller_counts_the_making_of_creature_tokens()
    {
        var game = Open();
        var it = Play(game, "Staff of the Storyteller", "{1}{W}");
        Assert.Equal(("1/1 White Creature Spirit", true, 1), (Made(game), Has(game, Tokens(game)[0].Id, "Flying"), Counters(game, it, "story")));
        Cast(game, "Gather the Townsfolk");
        Next(game, P1);
        Cast(game, "Gather the Townsfolk", P1);
        Tap(game, Token(game, "Treasure"));
        Settle(game);
        Assert.Equal(2, Counters(game, it, "story"));
        Pay(game, it, "{W}{T}");
        Assert.Equal((1, 1), (Counters(game, it, "story"), Hand(game)));
    }

    [Theory]
    [InlineData(true, 2, 0)]
    [InlineData(false, 0, 2)]
    public void Pursuit_of_Knowledge_may_study_instead_of_drawing(bool yes, int studied, int drawn)
    {
        var game = Open(new Mind(yes: yes));
        var it = Play(game, "Pursuit of Knowledge", "{3}{W}");
        Cast(game, "Divination");
        Next(game, P1);
        Cast(game, "Divination", P1);
        Assert.Equal((studied, drawn, 2), (Counters(game, it, "study"), Hand(game), Hand(game, P1)));
        Assert.False(Offered(game, it));
        Count(game, it, "study", 4 - studied);
        Pay(game, it);
        Assert.Equal((Zone.Graveyard, drawn + 7), (In(game, it), Hand(game)));
    }

    [Fact]
    public void Investigators_Journal_draws_for_each_suspect()
    {
        var game = Open();
        Mine(game);
        Foe(game);
        Foe(game);
        Foe(game);
        var it = Play(game, "Investigator's Journal", "{2}");
        Assert.Equal(3, Counters(game, it, "suspect"));
        Pay(game, it, "{2}{T}", "suspect counter");
        Assert.Equal((2, 1), (Counters(game, it, "suspect"), Hand(game)));
        Count(game, it, "suspect", -2);
        Ready(game, it);
        Assert.False(Offered(game, it, "{2}", "suspect counter"));
        Pay(game, it, "{2}", "sacrifice");
        Assert.Equal((Zone.Graveyard, 2), (In(game, it), Hand(game)));
    }

    [Fact]
    public void Jar_of_Eyeballs_looks_at_as_many_cards_as_it_had_eyes()
    {
        var game = Open(new Mind("Deep|Third"));
        var it = Play(game, "Jar of Eyeballs", "{3}");
        Dies(game, Mine(game));
        Dies(game, Mine(game));
        Dies(game, Foe(game));
        Assert.Equal(4, Counters(game, it, "eyeball"));
        ObjectId deep = Top(game, Creature("Deep")), fourth = Top(game, "Shock"), third = Top(game, Creature("Third")), second = Top(game, "Shock"), first = Top(game, "Opt");
        Pay(game, it, "{3}{T}");
        Assert.Equal((0, third, deep), (Counters(game, it, "eyeball"), game.P0().Hand.Single(), game.P0().Library[0]));
        Assert.Equal([first, second, fourth], game.P0().Library.TakeLast(3).OrderByDescending(x => x.Value));
        Ready(game, it);
        Pay(game, it, "{3}{T}");
        Assert.Equal((1, deep), (Hand(game), game.P0().Library[0]));
    }

    [Fact]
    public void Brain_in_a_Jar_casts_what_matches_its_charge_and_scries_it_away()
    {
        var game = Open(new Mind("Lightning Strike|Shock|P1", number: 2));
        var it = Play(game, "Brain in a Jar", "{2}");
        var (shock, strike) = (Hold(game, Named("Shock")), Hold(game, Named("Lightning Strike")));
        Pay(game, it, "{1}{T}", "then you may cast");
        Assert.Equal((1, "Graveyard,Hand", 18), (Counters(game, it, "charge"), Zones(game, shock, strike), Life(game, P1)));
        Count(game, it, "charge", 2);
        Ready(game, it);
        Pay(game, it, "{3}{T}", "scry");
        var scried = game.Log.OfType<Scryed>().Single();
        Assert.Equal((1, 2), (Counters(game, it, "charge"), scried.Top.Count + scried.Bottom.Count));
    }

    [Theory]
    [InlineData("Molten Slagheap", "Black;Red;Red", "BRR")]
    [InlineData("Fungal Reaches", "Red;Red;Green", "RRG")]
    [InlineData("Saltcrusted Steppe", "White;Green;White", "WWG")]
    [InlineData("Calciform Pools", "Blue;White;Blue", "WUU")]
    public void Storage_lands_give_back_what_was_stored_in_two_colors(string name, string says, string made)
    {
        var game = Open(new Mind(says: says, number: 3));
        var it = PlayLand(game, name);
        Assert.Equal("C", TapsFor(game, it));
        Ready(game, it);
        Pay(game, it, "{1}{T}", "storage counter on");
        Assert.Equal((1, 0), (Counters(game, it, "storage"), game.P0().Pool.Total));
        Count(game, it, "storage", 3);
        Assert.Equal(made.Order(), Makes(game, it, "{1}", "remove").Order());
        Assert.Equal(1, Counters(game, it, "storage"));
        Assert.True(Tapped(game, it));
    }

    [Fact]
    public void Night_Dealings_finds_a_nonland_card_of_the_damage_dealt()
    {
        var game = Open(new Mind("Forest|One|Two", number: 2));
        var it = Play(game, "Night Dealings", "{2}{B}{B}");
        var (mine, foe) = (Mine(game), Foe(game));
        Hit(game, mine, P1, 3);
        Hit(game, mine, P0, 1);
        Hit(game, mine, foe, 1);
        Hit(game, foe, P0, 1);
        Assert.Equal(3, Counters(game, it, "theft"));
        var (one, two) = (Put(game, Creature("One", cost: "{G}"), P0, Zone.Library), Put(game, Creature("Two"), P0, Zone.Library));
        Pay(game, it, "{2}{B}{B}", x: true);
        Assert.Equal((1, "Library,Hand", 1), (Counters(game, it, "theft"), Zones(game, one, two), Hand(game)));
        Assert.Contains(game.Log.OfType<Revealed>(), x => x.Objects.Contains(two));
    }

    // ---- Permanents sacrificed -------------------------------------------------------------------------------------

    [Fact]
    public void Eater_of_Hope_regenerates_for_another_creature()
    {
        var game = Open(second: new Do("Eater of Hope"));
        var it = Play(game, "Eater of Hope", "{5}{B}{B}");
        Assert.True(Has(game, it, "Flying"));
        Foe(game);
        Assert.False(Offered(game, it, "{B}", "regenerate"));
        var mine = Mine(game);
        Pay(game, it, "{B}", "regenerate");
        Assert.Equal(Zone.Graveyard, In(game, mine));
        Dies(game, Mine(game, "Later"));
        game.DestroyTogether([it], false);
        Settle(game);
        Assert.Equal((Zone.Battlefield, true), (In(game, it), Tapped(game, it)));
        game.DestroyTogether([it], false);
        Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Eater_of_Hope_destroys_a_creature_for_two_others()
    {
        var game = Open(new Mind("Foe"));
        var it = Enter(game, "Eater of Hope");
        var (foe, mine) = (Foe(game), Mine(game));
        Assert.False(Offered(game, it, "{2}{B}", "destroy"));
        var other = Mine(game, "Other");
        Pay(game, it, "{2}{B}", "destroy");
        Assert.Equal("Battlefield,Graveyard,Graveyard,Graveyard", Zones(game, it, mine, other, foe));
    }

    [Theory]
    [InlineData("P1", 20, 18, 1)]
    [InlineData("none", 20, 20, 2)]
    [InlineData("P0|P1", 18, 18, 1)]
    public void Priest_of_Forgotten_Gods_drains_any_number_of_players(string target, int mine, int theirs, int left)
    {
        var game = Open(new Mind(target, "One|Two", few: target == "none"), new Do("Foe"));
        var it = Play(game, "Priest of Forgotten Gods", "{1}{B}");
        ObjectId one = Mine(game, "One"), foe = Foe(game), other = Foe(game, "Other");
        Assert.False(Offered(game, it));
        var two = Mine(game, "Two");
        Pool(game, "");
        Pay(game, it, "{T}", settle: false);
        Assert.Equal(("Graveyard,Graveyard", 0), (Zones(game, one, two), Hand(game)));
        Settle(game);
        Assert.Equal((mine, theirs, left), (Life(game), Life(game, P1), new[] { foe, other }.Count(x => In(game, x) == Zone.Battlefield)));
        Assert.Equal(("BB", 1, mine == 20), (InPool(game), Hand(game), In(game, it) == Zone.Battlefield));
    }

    [Fact]
    public void Preston_the_Vanisher_copies_creatures_that_were_not_cast()
    {
        var game = Open();
        Play(game, "Preston, the Vanisher", "{3}{W}");
        Cast(game, Creature("Cast"));
        Small(game, "Spawn", 1, 1);
        Foe(game);
        Settle(game);
        Assert.Equal("1/1 Green Creature Bear", Made(game));
        Mine(game, "Put", 3, 3);
        Settle(game);
        Assert.Equal("0/1 White Creature Illusion; 1/1 Green Creature Bear", Made(game));
        Assert.Equal(2, On(game, "Put"));
    }

    [Fact]
    public void Preston_the_Vanisher_exiles_a_nonland_permanent_for_five_Illusions()
    {
        var game = Open(new Mind("Plains|Relic"));
        var phantom = Mine(game, "Phantom", type: "Illusion");
        Mine(game);
        var it = Enter(game, "Preston, the Vanisher");
        foreach (var token in Tokens(game))
            game.MoveToZone(token.Id, Zone.Exile);
        var (land, relic) = (Land(game, "Plains", P1), Put(game, Relic, P1));
        for (var i = 0; i < 3; i++)
            Small(game, "Ghost", 0, 1, "Illusion");
        Small(game, "Ghost", 0, 1, "Illusion", P1);
        Assert.False(Offered(game, it, "{1}{W}"));
        Small(game, "Ghost", 0, 1, "Illusion");
        Pay(game, it, "{1}{W}");
        Assert.Equal(("Battlefield,Exile,Graveyard", 0, 1), (Zones(game, land, relic, phantom), On(game, "Ghost"), On(game, "Mine")));
    }

    [Fact]
    public void Pippin_Warden_of_Isengard_finds_Merry_and_cooks()
    {
        var game = Open(new Mind("P0|Merry, Warden of Isengard"));
        var merry = Put(game, "Merry, Warden of Isengard", P0, Zone.Library);
        var it = Play(game, "Pippin, Warden of Isengard", "{B}{G}");
        Assert.Equal(Zone.Hand, In(game, merry));
        Pay(game, it, "{1}{T}", "create");
        Assert.Equal(1, On(game, "Food"));
    }

    [Fact]
    public void Pippin_Warden_of_Isengard_feeds_four_foods_to_the_others()
    {
        var game = Open();
        var it = Enter(game, "Pippin, Warden of Isengard");
        var cookie = Enter(game, "Tough Cookie");
        Token(game, "Food");
        Assert.Equal(2, On(game, "Food"));
        Assert.False(Offered(game, it, "", "sacrifice"));
        Token(game, "Food");
        var (mine, foe) = (Mine(game), Foe(game));
        OnlyAsASorcery(game, it, "", "sacrifice");
        Pay(game, it, "{T}", "sacrifice");
        var later = Mine(game, "Later");
        Assert.Equal((0, Zone.Graveyard), (On(game, "Food"), In(game, cookie)));
        Assert.Equal(("5/5", true, "2/2", "2/2", "2/2"), (PT(game, mine), Has(game, mine, "Haste"), PT(game, it), PT(game, foe), PT(game, later)));
        Next(game, P1);
        Assert.Equal(("2/2", false), (PT(game, mine), Has(game, mine, "Haste")));
    }

    [Fact]
    public void Biolume_Egg_hatches_when_sacrificed_and_swims_past_for_two_Islands()
    {
        var game = Open(new Mind(pays: "Biolume Egg // Biolume Serpent|Biolume Egg"));
        var it = Play(game, "Biolume Egg // Biolume Serpent", "{2}{U}");
        var scried = game.Log.OfType<Scryed>().Single();
        Assert.Equal(("0/4", true, 2), (PT(game, it), Has(game, it, "Defender"), scried.Top.Count + scried.Bottom.Count));
        Pay(game, Put(game, "Viscera Seer"));
        Assert.Equal(Zone.Graveyard, In(game, it));
        Begin(game, Step.End);
        Assert.Equal((Zone.Battlefield, "4/4 Blue Creature Serpent"), (In(game, it), Looks(game, it)));
        Turn(game, P0);
        var foe = Foe(game);
        Land(game, "Island");
        Land(game, "Forest");
        Assert.False(Offered(game, it));
        Assert.True(Blocks(game, foe, it));
        Turn(game, P0);
        var tropical = Land(game, "Tropical Island");
        Pay(game, it);
        Assert.Equal((Zone.Graveyard, 0, 1), (In(game, tropical), On(game, "Island"), On(game, "Forest")));
        Assert.False(Blocks(game, foe, it));
        Turn(game, P0);
        Assert.True(Blocks(game, foe, it));
    }

    [Fact]
    public void Biolume_Egg_stays_dead_when_it_was_not_sacrificed()
    {
        var game = Open();
        var it = Enter(game, "Biolume Egg // Biolume Serpent");
        Dies(game, it);
        Begin(game, Step.End);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Jolene_the_Plunder_Queen_trades_five_treasures_for_five_counters()
    {
        var game = Open();
        var it = Play(game, "Jolene, the Plunder Queen", "{2}{R}{G}");
        var foe = Foe(game);
        Fight(game, [it]);
        Assert.Equal((2, 0), (On(game, "Treasure"), On(game, "Treasure", P1)));
        Token(game, "Treasure");
        Token(game, "Treasure", P1);
        Assert.Equal((4, 1), (On(game, "Treasure"), On(game, "Treasure", P1)));
        Turn(game, P1);
        Fight(game, [foe]);
        Assert.Equal((4, 1), (On(game, "Treasure"), On(game, "Treasure", P1)));
        Assert.False(Offered(game, it));
        Token(game, "Treasure");
        Pay(game, it);
        Assert.Equal((1, "7/7"), (On(game, "Treasure"), PT(game, it)));
    }

    [Fact]
    public void Bolass_Citadel_plays_the_top_card_for_life()
    {
        var game = Open(new Mind("P1"));
        bool Hides(PlayerId from) => HiddenInformation.Hidden(game.State, from).Contains(game.P0().Library[0]);
        Assert.True(Hides(P0));
        Play(game, "Bolas's Citadel", "{3}{B}{B}{B}");
        Assert.Equal((false, true), (Hides(P0), Hides(P1)));
        var (land, strike) = (Top(game, "Mountain"), Top(game, "Lightning Strike"));
        Assert.True(MayPlay(game, strike, ""));
        PlayFrom(game, strike, "");
        Assert.Equal((18, 17), (Life(game), Life(game, P1)));
        PlayFrom(game, land, "");
        Assert.Equal((Zone.Battlefield, 18), (In(game, land), Life(game)));
        var big = Top(game, "Lightning Strike");
        Loses(game, 17);
        Assert.False(MayPlay(game, big, "{1}{R}"));
    }

    [Fact]
    public void Bolass_Citadel_drains_ten_for_ten_nonland_permanents()
    {
        var game = Open();
        var it = Enter(game, "Bolas's Citadel");
        Lands(game, 3);
        for (var i = 0; i < 8; i++)
            Put(game, Relic, P0);
        Put(game, Relic, P1);
        Assert.False(Offered(game, it));
        Put(game, Relic, P0);
        Pay(game, it, "");
        Assert.Equal((10, 20, 0, 3, Zone.Graveyard, 1), (Life(game, P1), Life(game), On(game, "Relic"), On(game, "Forest"), In(game, it), On(game, "Relic", P1)));
    }

    [Theory]
    [InlineData("Bear", 1)]
    [InlineData("Angel", 4)]
    public void Shilgengar_Sire_of_Famine_bleeds_angels_for_their_toughness(string type, int blood)
    {
        var game = Open();
        var it = Play(game, "Shilgengar, Sire of Famine", "{3}{B}{B}");
        Assert.True(Has(game, it, "Flying"));
        Assert.False(Offered(game, it, text: "create"));
        Mine(game, toughness: 4, type: type);
        Pay(game, it, text: "create");
        Assert.Equal((blood, 0), (On(game, "Blood"), On(game, "Mine")));
    }

    [Theory]
    [InlineData("{W}{W}{W}", true)]
    [InlineData("{W}{B}{B}", true)]
    [InlineData("{W}{B}{1}", false)]
    public void Shilgengar_Sire_of_Famine_returns_all_the_dead_as_vampires(string mana, bool offered)
    {
        var game = Open();
        var it = Enter(game, "Shilgengar, Sire of Famine");
        for (var i = 0; i < 5; i++)
            Token(game, "Blood");
        ObjectId one = Bury(game, Creature("One")), two = Bury(game, Creature("Two")), relic = Bury(game, Relic), theirs = Bury(game, Bear, P1);
        Assert.False(Offered(game, it, mana, "return"));
        Token(game, "Blood");
        Assert.Equal(offered, Offered(game, it, mana, "return"));
        if (!offered)
            return;
        Pay(game, it, mana, "return", x: true);
        Assert.Equal(("Battlefield,Battlefield,Graveyard,Graveyard", 0), (Zones(game, one, two, relic, theirs), On(game, "Blood")));
        Assert.Equal((1, "2/2 Green Creature Bear Vampire"), (Counters(game, one, "finality"), Looks(game, two)));
        Dies(game, one);
        Assert.Equal(Zone.Exile, In(game, one));
    }

    [Fact]
    public void Restless_Bloodseeker_drinks_and_turns_into_a_reveler()
    {
        var game = Open();
        var it = Play(game, "Restless Bloodseeker // Bloodsoaked Reveler", "{1}{B}");
        Begin(game, Step.End);
        Assert.Equal(0, On(game, "Blood"));
        game.Emit(new LifeChanged(P0, 1, "test"));
        Begin(game, Step.End);
        Assert.Equal(1, On(game, "Blood"));
        Assert.False(Offered(game, it));
        Token(game, "Blood");
        OnlyAsASorcery(game, it, "");
        Pay(game, it);
        Assert.Equal((0, "3/3 Black Creature Vampire"), (On(game, "Blood"), Looks(game, it)));
        Pay(game, it, "{4}{B}");
        Assert.Equal((23, 18), (Life(game), Life(game, P1)));
        Begin(game, Step.End);
        Assert.Equal(1, On(game, "Blood"));
        Next(game, P0);
        Begin(game, Step.End);
        Assert.Equal(1, On(game, "Blood"));
    }

    [Fact]
    public void Chatterfang_Squirrel_General_adds_squirrels_to_tokens_and_throws_them()
    {
        var game = Open(new Mind("Foe", number: 3));
        var it = Play(game, "Chatterfang, Squirrel General", "{2}{G}");
        Cast(game, "Raise the Alarm");
        Token(game, "Treasure", P1);
        Assert.Equal(("1/1 Green Creature Squirrel; 1/1 Green Creature Squirrel; 1/1 White Creature Soldier; 1/1 White Creature Soldier", 1), (Made(game), Tokens(game, P1).Count));
        var foe = Foe(game, power: 4, toughness: 4);
        Pay(game, it, "{B}");
        Assert.Equal(("7/1", 0, Zone.Graveyard), (PT(game, foe), Tokens(game).Count(x => x.Card.Subtypes.Contains("Squirrel")), In(game, it)));
        Next(game, P1);
        Assert.Equal("4/4", PT(game, foe));
    }

    [Theory]
    [InlineData("Forest", false)]
    [InlineData("Plains", true)]
    public void Chatterfang_Squirrel_General_walks_through_forests(string land, bool blocked)
    {
        var game = Open();
        var it = Enter(game, "Chatterfang, Squirrel General");
        Land(game, land, P1);
        Assert.Equal(blocked, Blocks(game, Foe(game), it));
    }

    [Fact]
    public void Lonis_Cryptozoologist_investigates_for_other_nontoken_creatures()
    {
        var game = Open();
        var it = Play(game, "Lonis, Cryptozoologist", "{G}{U}");
        Assert.Equal(0, On(game, "Clue"));
        Cast(game, Bear);
        Small(game, "Spawn", 1, 1);
        Foe(game);
        Put(game, Relic, P0);
        Settle(game);
        Assert.Equal(1, On(game, "Clue"));
    }

    [Theory]
    [InlineData("Shock|Plains|Big|Two", 2, true)]
    [InlineData("Shock|Plains|Big|Two", 1, false)]
    public void Lonis_Cryptozoologist_takes_a_permanent_from_the_top_of_their_library(string wants, int clues, bool taken)
    {
        var game = Open(new Mind(wants, number: clues));
        var it = Enter(game, "Lonis, Cryptozoologist");
        Token(game, "Clue");
        Token(game, "Clue");
        ObjectId deep = Top(game, Creature("Deep"), P1), two = Top(game, Creature("Two"), P1), big = Top(game, Creature("Big", cost: "{2}{G}"), P1);
        if (clues == 1)
            game.Emit(new LibraryShuffled(P1, game.P1().Library.Remove(big).Remove(two).InsertRange(0, [two, big])));
        Pay(game, it, "{T}", "target opponent");
        Assert.Equal((1, taken ? Zone.Battlefield : Zone.Library), (On(game, "Clue"), In(game, two)));
        if (taken)
            Assert.Equal((P0, big, deep), (Whose(game, two), game.P1().Library[^1], game.P1().Library[0]));
        else
            Assert.Equal((two, big), (game.P1().Library[^1], game.P1().Library[0]));
    }

    [Fact]
    public void Bag_of_Devouring_keeps_what_you_sacrifice_and_gives_it_back()
    {
        var game = Open(new Mind("One|Three", "One|Two|Three|Spawn"));
        var it = Play(game, "Bag of Devouring", "{B}");
        Assert.False(Offered(game, it, "{2}"));
        ObjectId one = Mine(game, "One"), two = Mine(game, "Two"), three = Put(game, Thing("Three", "{1}", "Artifact"), P0);
        foreach (var i in Enumerable.Range(1, 3))
        {
            Ready(game, it);
            Pay(game, it, "{2}{T}", "another artifact or creature");
            Assert.Equal(i, Hand(game));
        }
        Assert.Equal("Exile,Exile,Exile", Zones(game, one, two, three));
        var spare = Mine(game, "Spare");
        Dies(game, spare);
        Assert.Equal(Zone.Graveyard, In(game, spare));
        Ready(game, it);
        while (game.Rng.Copy().Next(1, 11) != 2)
            game.Rng.Next(1, 11);
        Pay(game, it, "{3}{T}", "roll");
        Assert.Equal("Graveyard,Hand,Exile,Hand", Zones(game, it, one, two, three));
    }

    [Theory]
    [InlineData("Robot|One|Two|Three", "One|Two")]
    [InlineData("Three|One|Two", "Three")]
    public void Smelting_Vat_recasts_an_artifact_as_two_no_dearer(string wants, string put)
    {
        var game = Open(new Mind(wants, "Scrap"));
        var it = Play(game, "Smelting Vat", "{4}");
        Assert.False(Offered(game, it, "{1}"));
        Put(game, Thing("Scrap", "{4}", "Artifact"), P0);
        var ninth = Top(game, Relic);
        foreach (var name in new[] { "Opt", "Shock", "Forest", "Forest" })
            Top(game, name);
        foreach (var card in new[] { Thing("One", "{2}", "Artifact"), Thing("Two", "{2}", "Artifact"), Thing("Three", "{3}", "Artifact"), Thing("Robot", "{1}", "Artifact", "Creature") })
            Top(game, card);
        Pay(game, it, "{1}{T}");
        Assert.Equal(put, string.Join("|", game.State.Battlefield.Where(x => x.Card.Name is "One" or "Two" or "Three" or "Robot").Select(x => x.Card.Name).Order()));
        Assert.Equal((ninth, 1), (game.P0().Library[0], Buried(game)));
        Assert.Equal(8 - put.Split('|').Length, game.P0().Library.TakeLast(8).Count(x => x.Value > ninth.Value));
    }

    [Fact]
    public void Jalira_Master_Polymorphist_turns_a_creature_into_the_next_one()
    {
        var game = Open();
        var it = Play(game, "Jalira, Master Polymorphist", "{3}{U}");
        Assert.False(Offered(game, it, "{2}{U}"));
        var mine = Mine(game);
        ObjectId deep = Top(game, Creature("Deep")), next = Top(game, Creature("Next")), legend = Top(game, Legend("Hero")), relic = Top(game, Relic);
        Pay(game, it, "{2}{U}{T}");
        Assert.Equal(("Graveyard,Battlefield", deep), (Zones(game, mine, next), game.P0().Library[0]));
        Assert.Equal([relic, legend], game.P0().Library.TakeLast(2).OrderByDescending(x => x.Value));
    }

    [Fact]
    public void The_Ever_Changing_Dane_becomes_what_it_eats_and_can_go_on()
    {
        var game = Open();
        var it = Play(game, "The Ever-Changing 'Dane", "{W}{U}{B}");
        Assert.False(Offered(game, it, "{1}"));
        var mine = Mine(game, "Ogre", 5, 4, "Ogre", "{R}");
        Count(game, mine, "+1/+1", 2);
        Count(game, it, "+1/+1", 1);
        Pay(game, it, "{1}");
        Assert.Equal((Zone.Graveyard, "Ogre", "6/5 Red Creature Ogre"), (In(game, mine), game.State.Object(it).Card.Name, Looks(game, it)));
        Next(game, P1);
        Put(game, "Serra Angel");
        Pay(game, it, "{1}");
        Assert.Equal(("5/5", true, true), (PT(game, it), Has(game, it, "Flying"), Has(game, it, "Vigilance")));
        Mine(game);
        Assert.True(Offered(game, it, "{1}"));
    }

    [Fact]
    public void Demon_of_Fates_Design_casts_an_enchantment_a_turn_for_life()
    {
        var game = Open();
        var it = Play(game, "Demon of Fate's Design", "{4}{B}{B}");
        Assert.True(Has(game, it, "Flying") && Has(game, it, "Trample"));
        ObjectId first = Hold(game, Thing("First", "{3}", "Enchantment")), second = Hold(game, Thing("Second", "{1}", "Enchantment")), relic = Hold(game, Relic);
        Assert.False(MayPlay(game, relic, ""));
        PlayFrom(game, first, "");
        Assert.Equal((Zone.Battlefield, 17, false), (In(game, first), Life(game), MayPlay(game, second, "")));
        Turn(game, P0);
        Assert.True(MayPlay(game, second, ""));
    }

    [Fact]
    public void Demon_of_Fates_Design_grows_by_the_mana_value_of_an_enchantment()
    {
        var game = Open();
        var it = Enter(game, "Demon of Fate's Design");
        Put(game, Relic, P0);
        Assert.False(Offered(game, it, "{2}{B}"));
        var idol = Put(game, Thing("Idol", "{3}", "Enchantment"), P0);
        Pay(game, it, "{2}{B}");
        Assert.Equal((Zone.Graveyard, "9/6"), (In(game, idol), PT(game, it)));
        Next(game, P1);
        Assert.Equal("6/6", PT(game, it));
    }

    [Theory]
    [InlineData(true, "Graveyard", 17)]
    [InlineData(false, "Hand", 20)]
    public void Sivriss_Nightmare_Speaker_mills_a_card_for_you_unless_they_pay(bool pays, string zone, int life)
    {
        var game = Open(second: new Do(yes: pays));
        var it = Play(game, "Sivriss, Nightmare Speaker", "{3}{B}");
        Foe(game);
        Assert.False(Offered(game, it));
        Put(game, Relic, P0);
        var (second, first) = (Top(game, "Opt"), Top(game, "Shock"));
        Pay(game, it, "{T}");
        Assert.Equal(($"{zone},Library", life, 0), (Zones(game, first, second), Life(game, P1), On(game, "Relic")));
        Assert.Contains(game.Log.OfType<Milled>(), x => x.Card == first);
        Ready(game, it);
        var mine = Mine(game);
        Pay(game, it, "{T}");
        Assert.Equal(Zone.Graveyard, In(game, mine));
    }

    [Theory]
    [InlineData(6, 1, 1)]
    [InlineData(7, 2, 2)]
    [InlineData(8, 2, 2)]
    public void Zimone_and_Dina_draw_and_put_lands_down_twice_with_eight(int lands, int drawn, int put)
    {
        var game = Open(new Mind("Test Bear|Swamp"));
        var it = Play(game, "Zimone and Dina", "{B}{G}{U}");
        Assert.False(Offered(game, it));
        var mine = Mine(game);
        Lands(game, lands, "Island");
        var held = new[] { Hold(game, Named("Swamp")), Hold(game, Named("Swamp")), Hold(game, Named("Swamp")), Hold(game, Bear) };
        Pay(game, it, "{T}");
        Assert.Equal((Zone.Graveyard, put, 4 + drawn - put), (In(game, mine), On(game, "Swamp"), Hand(game)));
        Assert.All(held.Where(x => In(game, x) == Zone.Battlefield), x => Assert.True(Tapped(game, x)));
        Assert.Equal(drawn == 2 ? (22, 18) : (20, 20), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Zimone_and_Dina_drain_for_the_second_card_of_a_turn_alone()
    {
        var game = Open();
        Enter(game, "Zimone and Dina");
        foreach (var (who, life) in new[] { (P0, 20), (P0, 18), (P0, 18), (P1, 18), (P1, 18) })
        {
            game.Draw(who, 1);
            Settle(game);
            Assert.Equal((life, 40 - life), (Life(game, P1), Life(game)));
        }
        Next(game, P1);
        game.Draw(P0, 2);
        Settle(game);
        Assert.Equal((16, 24), (Life(game, P1), Life(game)));
    }

    [Theory]
    [InlineData(false, "")]
    [InlineData(true, "2/2 Black Creature Army Orc")]
    public void Grima_Wormtongue_sacrifices_for_a_life_and_for_legends_an_army(bool legend, string army)
    {
        var game = Open(new Mind("P1"), new Do("P1"));
        var it = Play(game, "Gríma Wormtongue", "{2}{B}");
        Assert.False(Offered(game, it));
        var mine = legend ? Put(game, Legend("Hero"), P0) : Mine(game);
        Pay(game, it, "{T}");
        Assert.Equal((Zone.Graveyard, 19, army), (In(game, mine), Life(game, P1), Made(game)));
        Cast(game, "Healing Salve", P1);
        Assert.Equal(19, Life(game, P1));
        game.MoveToZone(it, Zone.Exile);
        Cast(game, "Healing Salve", P1);
        Assert.Equal(22, Life(game, P1));
    }

    [Fact]
    public void Bound_by_Moonsilver_binds_a_creature_and_moves_for_a_permanent()
    {
        var game = Open(new Mind("Foe;Other"));
        ObjectId foe = Foe(game), other = Foe(game, "Other"), mine = Mine(game);
        var it = Play(game, "Bound by Moonsilver", "{2}{W}");
        Assert.Equal(foe, game.State.Object(it).AttachedTo);
        Assert.False(Blocks(game, foe, mine));
        game.MoveToZone(mine, Zone.Exile);
        Assert.False(Offered(game, it));
        var land = Land(game);
        OnlyAsASorcery(game, it, "");
        Pay(game, it);
        Assert.Equal((Zone.Graveyard, other), (In(game, land), game.State.Object(it).AttachedTo.Value));
        Land(game);
        Assert.False(Offered(game, it));
        Next(game, P0);
        Assert.True(Offered(game, it));
        Turn(game, P1);
        Assert.Equal((true, false), (Attacks(game, foe), Attacks(game, other)));
    }

    [Fact]
    public void Bound_by_Moonsilver_keeps_a_creature_from_transforming()
    {
        var game = Open(new Mind("Restless Bloodseeker // Bloodsoaked Reveler|Restless Bloodseeker"));
        var seeker = Enter(game, "Restless Bloodseeker // Bloodsoaked Reveler");
        Play(game, "Bound by Moonsilver", "{2}{W}");
        Token(game, "Blood");
        Token(game, "Blood");
        Pay(game, seeker);
        Assert.Equal(("1/3", false), (PT(game, seeker), game.State.Object(seeker).Transformed));
    }

    [Fact]
    public void Tomb_Tyrant_raises_a_zombie_card_at_random()
    {
        var game = Open(new Mind(pays: "Mine"));
        var it = Play(game, "Tomb Tyrant", "{3}{B}");
        var (zombie, mine) = (Mine(game, "Walker", type: "Zombie"), Mine(game));
        Foe(game, type: "Zombie");
        Assert.Equal(("3/3", "3/3", "2/2"), (PT(game, it), PT(game, zombie), PT(game, mine)));
        ObjectId[] dead = [Bury(game, Creature("One", type: "Zombie")), Bury(game, Creature("Two", type: "Zombie"))];
        Bury(game, Bear);
        Bury(game, Creature("Theirs", type: "Zombie"), P1);
        Assert.False(Offered(game, it, "{2}{B}"));
        dead = [.. dead, Bury(game, Creature("Three", type: "Zombie"))];
        game.Emit(new TurnBegan(2, P1));
        Assert.False(Offered(game, it, "{2}{B}"));
        game.Emit(new TurnBegan(3, P0));
        Pay(game, it, "{2}{B}{T}");
        Assert.Equal((Zone.Graveyard, 1), (In(game, mine), dead.Count(x => In(game, x) == Zone.Battlefield)));
    }

    [Fact]
    public void Trading_Post_trades_cards_life_creatures_and_artifacts()
    {
        var game = Open(new Mind("Test Bear|Scrap", "Test Bear|Goat"));
        var it = Play(game, "Trading Post", "{4}");
        Assert.False(Offered(game, it, "{1}", "discard"));
        var held = Hold(game, Bear);
        Pay(game, it, "{1}{T}", "discard");
        Assert.Equal((Zone.Graveyard, 24), (In(game, held), Life(game)));
        Ready(game, it);
        Pay(game, it, "{1}{T}", "pay 1 life");
        Assert.Equal((23, "0/1 White Creature Goat"), (Life(game), Made(game)));
        Ready(game, it);
        Assert.False(Offered(game, it, "{1}", "sacrifice a creature"));
        var (scrap, theirs) = (Bury(game, Thing("Scrap", "{2}", "Artifact")), Bury(game, Thing("Scrap", "{2}", "Artifact"), P1));
        Pay(game, it, "{1}{T}", "sacrifice a creature");
        Assert.Equal(("Hand,Graveyard,Graveyard", 0), (Zones(game, scrap, held, theirs), Tokens(game).Count));
        Ready(game, it);
        Pay(game, it, "{1}{T}", "sacrifice an artifact");
        Assert.Equal((Zone.Graveyard, 2), (In(game, it), Hand(game)));
    }

    [Theory]
    [InlineData("Creature", true, true)]
    [InlineData("Artifact", true, true)]
    [InlineData("Creature", false, false)]
    [InlineData("Instant", true, false)]
    public void Sidequest_Catch_a_Fish_finds_food_on_top(string type, bool yes, bool caught)
    {
        var game = Open(new Mind(yes: yes));
        var it = Play(game, "Sidequest: Catch a Fish // Cooking Campsite", "{2}{W}");
        var top = Top(game, Thing("Fish", "{1}", type));
        Begin(game, Step.Upkeep);
        Assert.Equal(caught ? (Zone.Hand, 1, true) : (Zone.Library, 0, false), (In(game, top), On(game, "Food"), game.State.Object(it).Transformed));
        if (caught)
            Assert.Equal("Colorless Land", Looks(game, it));
    }

    static ObjectId Flipped(Game game, string name)
    {
        var it = Put(game, name);
        game.Transform(it);
        Settle(game);
        return it;
    }

    [Fact]
    public void Cooking_Campsite_feeds_all_your_creatures()
    {
        var game = Open();
        var it = Flipped(game, "Sidequest: Catch a Fish // Cooking Campsite");
        Assert.Equal("W", TapsFor(game, it));
        var (mine, other, foe) = (Mine(game), Mine(game, "Other"), Foe(game));
        Tap(game, it);
        Assert.False(Offered(game, it, "{3}", "sacrifice"));
        var relic = Put(game, Relic, P0);
        game.Emit(new Untapped(it));
        Begin(game, Step.Upkeep);
        Assert.False(Offered(game, it, "{3}", "sacrifice"));
        Begin(game, Step.Main1);
        Pool(game, "{3}");
        game.Take(Abilities(game, it).Single(x => x.Text.Contains("sacrifice", StringComparison.OrdinalIgnoreCase)), P0);
        Settle(game);
        Assert.Equal((Zone.Graveyard, "3/3", "3/3", "2/2", true), (In(game, relic), PT(game, mine), PT(game, other), PT(game, foe), Tapped(game, it)));
    }

    [Fact]
    public void Ifnir_Deadlands_withers_a_creature_of_an_opponent()
    {
        var game = Open(new Mind("Mine|Foe", "Ifnir Deadlands"));
        var it = PlayLand(game, "Ifnir Deadlands");
        Assert.Contains("C", TapsFor(game, it));
        Ready(game, it);
        Assert.Equal(("B", 19), (Makes(game, it, text: "pay 1 life"), Life(game)));
        Ready(game, it);
        Mine(game);
        Assert.False(Offered(game, it, "{2}{B}{B}", "sacrifice"));
        var foe = Foe(game, toughness: 3);
        OnlyAsASorcery(game, it, "{2}{B}{B}", "sacrifice");
        Pool(game, "{2}{B}{B}");
        game.Take(Abilities(game, it).Single(x => x.Text.Contains("sacrifice", StringComparison.OrdinalIgnoreCase)), P0);
        Settle(game);
        Assert.Equal((Zone.Graveyard, 2, "0/1"), (In(game, it), Counters(game, foe, "-1/-1"), PT(game, foe)));
    }

    [Fact]
    public void Hostile_Hostel_turns_into_an_inn_at_the_third_guest()
    {
        var game = Open();
        var it = PlayLand(game, "Hostile Hostel // Creeping Inn");
        Assert.Equal("C", TapsFor(game, it));
        Foe(game);
        Assert.False(Offered(game, it, "{2}", "sacrifice"));
        for (var i = 1; i <= 3; i++)
        {
            Ready(game, it);
            var mine = Mine(game);
            OnlyAsASorcery(game, it, "{1}", "sacrifice");
            Pool(game, "{1}");
            game.Take(Abilities(game, it).Single(x => x.Text.Contains("sacrifice", StringComparison.OrdinalIgnoreCase)), P0);
            Settle(game);
            Assert.Equal((Zone.Graveyard, i % 3, i < 3), (In(game, mine), Counters(game, it, "soul"), Tapped(game, it)));
        }
        Assert.Equal("3/7 Black Artifact Creature Construct Horror", Looks(game, it));
    }

    [Fact]
    public void Creeping_Inn_drains_for_its_guests_and_phases_out()
    {
        var game = Open();
        var it = Flipped(game, "Hostile Hostel // Creeping Inn");
        Bury(game, Bear);
        Bury(game, Bear);
        for (var i = 1; i <= 3; i++)
        {
            Fight(game, [it], (Foe(game, $"Wall {i}", 0, 9), it));
            Ready(game, it);
            Combat(game, Step.Main2, []);
            Assert.Equal(new[] { 21, 23, 23 }[i - 1], Life(game));
            Assert.Equal(40 - Life(game), Life(game, P1));
        }
        Pay(game, it, "{4}");
        Assert.True(game.State.Object(it).PhasedOut);
    }

    [Fact]
    public void Wick_the_Whorled_Mind_raises_a_snail_and_throws_it()
    {
        var game = Open();
        var it = Play(game, "Wick, the Whorled Mind", "{3}{B}");
        Assert.Equal("1/1 Black Creature Snail", Made(game));
        Mine(game, "Rat", type: "Rat");
        Settle(game);
        Mine(game);
        Foe(game, "Their Rat", type: "Rat");
        Settle(game);
        Assert.Equal("2/2 Black Creature Snail", Made(game));
        Pay(game, it, "{U}{B}{R}");
        Assert.Equal((18, 2, 0), (Life(game, P1), Hand(game), Tokens(game).Count));
        Assert.False(Offered(game, it, "{U}{B}{R}"));
    }

    [Fact]
    public void Gyome_Master_Chef_cooks_for_who_came_and_saves_a_creature()
    {
        var game = Open(new Mind("Foe"));
        var it = Play(game, "Gyome, Master Chef", "{2}{B}{G}");
        Assert.True(Has(game, it, "Trample"));
        Dies(game, Cast(game, Bear));
        Small(game, "Spawn", 1, 1);
        var foe = Foe(game);
        Assert.False(Offered(game, it, "{1}"));
        Begin(game, Step.End, P1);
        Assert.Equal(0, On(game, "Food"));
        Begin(game, Step.End);
        Assert.Equal(2, On(game, "Food"));
        Pay(game, it, "{1}");
        Assert.Equal((1, true, true), (On(game, "Food"), Has(game, foe, "Indestructible"), Tapped(game, foe)));
        Next(game, P1);
        Assert.False(Has(game, foe, "Indestructible"));
    }

    [Fact]
    public void Evolutionary_Leap_finds_the_next_creature_card()
    {
        var game = Open();
        var it = Play(game, "Evolutionary Leap", "{1}{G}");
        Assert.False(Offered(game, it, "{G}"));
        var mine = Mine(game);
        ObjectId deep = Top(game, Creature("Deep")), next = Top(game, Creature("Next")), shock = Top(game, "Shock"), opt = Top(game, "Opt");
        Pay(game, it, "{G}");
        Assert.Equal(("Graveyard,Hand,Library", deep), (Zones(game, mine, next, deep), game.P0().Library[0]));
        Assert.Equal([opt, shock], game.P0().Library.TakeLast(2).OrderByDescending(x => x.Value));
    }

    [Fact]
    public void Evendo_Brushrazer_burns_lands_for_mana_and_cards()
    {
        var game = Open(new Mind("P1"));
        var it = Play(game, "Evendo Brushrazer", "{2}{R}");
        Assert.False(Offered(game, it));
        var (second, first, land) = (Top(game, "Shock"), Top(game, "Shock"), Land(game));
        Assert.Equal("RR", Makes(game, it));
        Settle(game);
        Assert.Equal(("Graveyard,Exile,Library", true), (Zones(game, land, first, second), MayPlay(game, first, "{R}")));
        Turn(game, P1);
        Land(game);
        Ready(game, it);
        Assert.Equal("RR", Makes(game, it));
        Settle(game);
        Assert.Equal((Zone.Exile, false), (In(game, second), MayPlay(game, second, "{R}")));
        Turn(game, P0);
        Assert.False(MayPlay(game, first, "{R}"));
        Land(game);
        Makes(game, it);
        Settle(game);
        PlayFrom(game, first, "{R}");
        Assert.Equal(18, Life(game, P1));
    }

    [Theory]
    [InlineData("Red;Green;Red", "RRG")]
    [InlineData("Green", "GGG")]
    public void Goblin_Clearcutter_makes_three_mana_of_a_Forest(string says, string made)
    {
        var game = Open(new Mind(says: says));
        var it = Play(game, "Goblin Clearcutter", "{3}{R}");
        Land(game, "Plains");
        Assert.False(Offered(game, it));
        var bayou = Land(game, "Bayou");
        Assert.Equal(made.Order(), Makes(game, it).Order());
        Assert.Equal((Zone.Graveyard, true), (In(game, bayou), Tapped(game, it)));
    }

    [Fact]
    public void Krenko_Baron_of_Tin_Street_grows_goblins_and_buys_more()
    {
        var game = Open();
        var it = Play(game, "Krenko, Baron of Tin Street", "{2}{R}");
        Assert.True(Has(game, it, "Haste"));
        ObjectId goblin = Mine(game, "Goblin", type: "Goblin"), mine = Mine(game), theirs = Foe(game, type: "Goblin");
        Assert.False(Offered(game, it));
        Put(game, Relic, P0);
        Pay(game, it, "{T}");
        Assert.Equal((1, 1, 0, 0, 0), (Counters(game, it), Counters(game, goblin), Counters(game, mine), Counters(game, theirs), Tokens(game).Count));
        Pool(game, "{R}");
        Dies(game, Put(game, Relic, P1));
        Assert.Equal(("1/1 Red Creature Goblin", true, 0), (Made(game), Has(game, Tokens(game)[0].Id, "Haste"), game.P0().Pool.Total));
        Next(game, P1);
        Assert.False(Has(game, Tokens(game)[0].Id, "Haste"));
    }

    [Fact]
    public void Oni_Cult_Anvil_hammers_artifacts_into_constructs_and_pain()
    {
        var game = Open(new Mind(pays: "Relic"));
        var it = Play(game, "Oni-Cult Anvil", "{B}{R}");
        Put(game, Relic, P0);
        Pay(game, it, "{T}");
        Assert.Equal((19, 21, "1/1 Colorless Artifact Creature Construct", 0), (Life(game, P1), Life(game), Made(game), On(game, "Relic")));
        game.MoveToZone(Put(game, Relic, P0), Zone.Exile);
        Settle(game);
        Assert.Single(Tokens(game));
        Next(game, P1);
        game.MoveToZone(Put(game, Relic, P0), Zone.Exile);
        Settle(game);
        Assert.Single(Tokens(game));
        Next(game, P0);
        game.MoveToZone(Put(game, Relic, P0), Zone.Exile);
        Settle(game);
        Assert.Equal(2, Tokens(game).Count);
    }

    [Fact]
    public void Ashnods_Altar_makes_two_mana_of_a_creature()
    {
        var game = Open();
        var it = Play(game, "Ashnod's Altar", "{3}");
        Foe(game);
        Assert.False(Offered(game, it));
        var mine = Mine(game);
        Assert.Equal(("CC", Zone.Graveyard, false), (Makes(game, it), In(game, mine), Tapped(game, it)));
    }

    [Fact]
    public void Cauldron_Familiar_drains_and_comes_back_for_a_food()
    {
        var game = Open();
        var it = Play(game, "Cauldron Familiar", "{B}");
        Assert.Equal((19, 21), (Life(game, P1), Life(game)));
        Token(game, "Food");
        Assert.False(Offered(game, it));
        Dies(game, it);
        Pay(game, it);
        Assert.Equal((Zone.Battlefield, 0, 18, 22), (In(game, it), On(game, "Food"), Life(game, P1), Life(game)));
        Dies(game, it);
        Assert.False(Offered(game, it));
    }

    [Fact]
    public void Dark_Heart_of_the_Wood_gains_three_for_a_Forest()
    {
        var game = Open();
        var it = Play(game, "Dark Heart of the Wood", "{B}{G}");
        Land(game, "Plains");
        Assert.False(Offered(game, it));
        var bayou = Land(game, "Bayou");
        Pay(game, it);
        Assert.Equal((Zone.Graveyard, 23), (In(game, bayou), Life(game)));
    }

    [Fact]
    public void Phantatog_eats_enchantments_and_cards()
    {
        var game = Open();
        var it = Play(game, "Phantatog", "{1}{W}{U}");
        Put(game, Relic, P0);
        Assert.False(Offered(game, it));
        var idol = Put(game, Thing("Idol", "{1}", "Enchantment"), P0);
        Pay(game, it, text: "sacrifice");
        Assert.Equal((Zone.Graveyard, "2/3"), (In(game, idol), PT(game, it)));
        var held = Hold(game, Bear);
        Pay(game, it, text: "discard");
        Assert.Equal((Zone.Graveyard, "3/4"), (In(game, held), PT(game, it)));
        Next(game, P1);
        Assert.Equal("1/2", PT(game, it));
    }

    [Fact]
    public void Wicked_Wolf_fights_and_eats()
    {
        var game = Open(new Mind("Mine|Foe"));
        var foe = Foe(game);
        var it = Play(game, "Wicked Wolf", "{2}{G}{G}");
        Assert.Equal((Zone.Graveyard, 2), (In(game, foe), Damage(game, it)));
        Assert.False(Offered(game, it));
        Token(game, "Food");
        Pay(game, it);
        Assert.Equal(("4/4", 1, true, true, 0), (PT(game, it), Counters(game, it), Has(game, it, "Indestructible"), Tapped(game, it), On(game, "Food")));
        Next(game, P1);
        Assert.Equal(("4/4", false), (PT(game, it), Has(game, it, "Indestructible")));
    }

    [Theory]
    [InlineData("{W}", "gain", 24, 20)]
    [InlineData("{B}", "loses", 20, 17)]
    public void Starlit_Sanctum_turns_a_Cleric_into_life_or_its_loss(string mana, string text, int mine, int theirs)
    {
        var game = Open(new Mind("P1", "Priest"));
        var it = PlayLand(game, "Starlit Sanctum");
        Assert.Equal("C", TapsFor(game, it));
        Ready(game, it);
        Mine(game);
        Assert.False(Offered(game, it, mana, text));
        var priest = Mine(game, "Priest", 2, 3, "Cleric");
        Count(game, priest, "+1/+1", 1);
        Assert.False(Offered(game, it, mana == "{W}" ? "{B}" : "{W}", text));
        Pay(game, it, mana + "{T}", text);
        Assert.Equal((Zone.Graveyard, mine, theirs), (In(game, priest), Life(game), Life(game, P1)));
    }

    [Fact]
    public void Diamond_Kaleidoscope_makes_prisms_and_mana_of_them()
    {
        var game = Open(new Mind(says: "Blue"));
        var it = Play(game, "Diamond Kaleidoscope", "{4}");
        Mine(game, "Crystal", type: "Prism");
        Assert.False(Offered(game, it, "", "sacrifice"));
        Pay(game, it, "{3}{T}", "create");
        Assert.Equal("0/1 Colorless Artifact Creature Prism", Made(game));
        Assert.Equal(("U", 0, 1), (Makes(game, it, text: "sacrifice"), Tokens(game).Count, On(game, "Crystal")));
    }

    [Fact]
    public void Caribou_Range_raises_caribou_on_a_land_and_eats_them()
    {
        var game = Open(new Mind("Plains"));
        Land(game, "Plains", P1);
        var land = Land(game, "Plains");
        var it = Play(game, "Caribou Range", "{2}{W}{W}");
        Assert.Equal(land, game.State.Object(it).AttachedTo);
        Mine(game, "Wild Caribou", type: "Caribou");
        Assert.False(Offered(game, it));
        Ready(game, land);
        Pool(game, "{W}{W}");
        game.Take(Abilities(game, land).Single(x => x.Text.Contains("Caribou", StringComparison.OrdinalIgnoreCase)), P0);
        Settle(game);
        Assert.Equal(("0/1 White Creature Caribou", true), (Made(game), Tapped(game, land)));
        Pay(game, it);
        Assert.Equal((21, 0, 1), (Life(game), Tokens(game).Count, On(game, "Wild Caribou")));
    }

    [Fact]
    public void Ronin_Shadow_Stalker_pays_life_for_equipment_mana_once_a_turn()
    {
        var game = Open(new Mind(says: "Red"));
        var it = Play(game, "Ronin, Shadow Stalker", "{2}{B}");
        void Take()
        {
            Pool(game, "");
            game.Take(Abilities(game, it).Single(x => x.Text.Contains("2 life", StringComparison.OrdinalIgnoreCase)), P0);
        }
        Take();
        Assert.Equal((18, 0), (Life(game), game.State.Stack.Count));
        var (splitter, relic, rod) = (Hold(game, Named("Bonesplitter")), Hold(game, Relic), Put(game, "Rod of Ruin"));
        game.Emit(new ManaAdded(P0, null, 1));
        Assert.Empty(Abilities(game, rod));
        game.Emit(new PoolEmptied(P0));
        Next(game, P0);
        Take();
        Assert.Null(Way(game, relic));
        game.Take(Way(game, splitter), P0);
        Settle(game);
        game.Take(Abilities(game, splitter).Single(), P0);
        Settle(game);
        Assert.Equal((it, "5/3"), (game.State.Object(splitter).AttachedTo.Value, PT(game, it)));
        Assert.Empty(Abilities(game, splitter));
        Assert.False(Offered(game, it, "", "2 life"));
        Next(game, P1);
        Assert.True(Offered(game, it, "", "2 life"));
    }

    [Fact]
    public void Ronin_Shadow_Stalker_throws_the_equipment_he_wears()
    {
        var game = Open(new Mind("Foe"));
        var it = Enter(game, "Ronin, Shadow Stalker");
        var (foe, splitter) = (Foe(game, power: 6, toughness: 6), Put(game, "Bonesplitter"));
        Assert.False(Offered(game, it, "", "sacrifice"));
        game.Emit(new Attached(splitter, it));
        OnlyAsASorcery(game, it, "", "sacrifice");
        Pay(game, it, "{T}", "sacrifice");
        Assert.Equal((Zone.Graveyard, "2/2"), (In(game, splitter), PT(game, foe)));
        Next(game, P1);
        Assert.Equal("6/6", PT(game, foe));
    }

    [Fact]
    public void Apple_of_Eden_lends_you_the_hand_of_an_opponent_for_a_turn()
    {
        var game = Open(new Mind("P1"));
        var it = Play(game, "Apple of Eden, Isu Relic", "{4}");
        ObjectId shock = Hold(game, Named("Shock"), P1), land = Hold(game, Named("Mountain"), P1), opt = Hold(game, Named("Opt"), P1), mine = Hold(game, Named("Shock"));
        OnlyAsASorcery(game, it, "");
        Pay(game, it, "{T}");
        Assert.Equal((Zone.Graveyard, 16, "Exile,Exile,Exile,Hand"), (In(game, it), Life(game), Zones(game, shock, land, opt, mine)));
        Assert.All([shock, land, opt], x => Assert.Equal((true, true), (game.State.Object(x).FaceDown, game.State.Object(x).IsKnownTo(P0))));
        PlayFrom(game, mine, "{R}");
        Assert.Equal(0, Hand(game, P1));
        PlayFrom(game, shock, "{G}");
        Assert.Equal((16, 1, 0), (Life(game, P1), Hand(game, P1), Hand(game)));
        PlayFrom(game, land, "");
        Assert.Equal((P0, 2), (Whose(game, land), Hand(game, P1)));
        Begin(game, Step.End);
        Assert.Equal(("Graveyard,Hand", 3), (Zones(game, shock, opt), Hand(game, P1)));
        Assert.Contains(opt, game.P1().Hand);
        Assert.False(MayPlay(game, opt, "{U}"));
    }

    [Fact]
    public void Chromatic_Star_makes_a_mana_and_draws()
    {
        var game = Open(new Mind(says: "White"));
        var it = Play(game, "Chromatic Star", "{1}");
        Tap(game, it);
        Assert.False(Offered(game, it, "{1}"));
        Ready(game, it);
        Assert.Equal(("W", Zone.Graveyard), (Makes(game, it, "{1}"), In(game, it)));
        Settle(game);
        Assert.Equal(1, Hand(game));
        Dies(game, Put(game, "Chromatic Star"));
        game.MoveToZone(Put(game, "Chromatic Star"), Zone.Exile);
        Settle(game);
        Assert.Equal(2, Hand(game));
    }

    [Fact]
    public void Bag_of_Holding_keeps_what_you_discard_and_gives_it_all_back()
    {
        var game = Open(new Mind("First", "First"));
        var it = Play(game, "Bag of Holding", "{1}");
        var first = Hold(game, Creature("First"));
        Pay(game, it, "{2}{T}", "draw a card");
        Assert.Equal((Zone.Exile, 1), (In(game, first), Hand(game)));
        var second = Hold(game, Creature("Second"));
        game.MoveToZone(game.P0().Hand.Single(x => x != second), Zone.Library);
        Pay(game, Enter(game, "Wild Mongrel"));
        Assert.Equal(Zone.Exile, In(game, second));
        var elsewhere = Put(game, Bear, P0, Zone.Exile);
        Ready(game, it);
        Pay(game, it, "{4}{T}", "return all");
        Assert.Equal("Graveyard,Hand,Hand,Exile", Zones(game, it, first, second, elsewhere));
    }

    [Fact]
    public void Alchemists_Vial_draws_and_holds_a_creature_back()
    {
        var game = Open(new Mind("Foe"));
        var it = Play(game, "Alchemist's Vial", "{2}");
        Assert.Equal(1, Hand(game));
        var (foe, mine) = (Foe(game), Mine(game));
        Pay(game, it, "{1}{T}");
        Assert.Equal(Zone.Graveyard, In(game, it));
        Assert.False(Blocks(game, foe, mine));
        Turn(game, P0);
        Assert.True(Blocks(game, foe, mine));
        Turn(game, P1);
        Pay(game, Put(game, "Alchemist's Vial"), "{1}{T}");
        Assert.False(Attacks(game, foe));
        Turn(game, P1);
        Assert.True(Attacks(game, foe));
    }

    // ---- Siblings of what was mended -------------------------------------------------------------------------------

    [Theory]
    [InlineData("P1", Zone.Graveyard, 17)]
    [InlineData("none", Zone.Battlefield, 20)]
    public void Will_of_the_Abzan_takes_nothing_of_yours_without_a_target(string target, Zone foe, int life)
    {
        var game = Open(new Mind(target, few: target == "none", says: "sacrifice"));
        var (mine, theirs) = (Mine(game), Foe(game));
        Cast(game, "Will of the Abzan");
        Assert.Equal((Zone.Battlefield, foe, life, 20), (In(game, mine), In(game, theirs), Life(game, P1), Life(game)));
    }

    [Theory]
    [InlineData("Knowledge Vault")]
    [InlineData("Necropotence")]
    public void Cards_exiled_face_down_are_seen_by_no_one(string name)
    {
        var game = Open();
        var it = Enter(game, name);
        var top = game.P0().Library[0];
        Use(game, it, "face down");
        Assert.Equal((Zone.Exile, true, false, false), (In(game, top), game.State.Object(top).FaceDown, game.State.Object(top).IsKnownTo(P0), game.State.Object(top).IsKnownTo(P1)));
    }

    [Fact]
    public void Suppress_does_not_show_the_hand_it_exiles()
    {
        var game = Open(new Mind("P1"));
        var held = Hold(game, Bear, P1);
        Cast(game, "Suppress");
        Assert.Equal((Zone.Exile, true, false, false), (In(game, held), game.State.Object(held).FaceDown, game.State.Object(held).IsKnownTo(P0), game.State.Object(held).IsKnownTo(P1)));
        Next(game, P1, Step.Upkeep);
        Begin(game, Step.End, P1);
        Assert.Equal((Zone.Hand, true, false), (In(game, held), game.State.Object(held).IsKnownTo(P1), game.State.Object(held).IsKnownTo(P0)));
    }

    [Fact]
    public void Deathrite_Shaman_exiles_a_land_with_an_ability_that_uses_the_stack()
    {
        var game = Open(new Mind(says: "Blue"));
        var it = Enter(game, "Deathrite Shaman");
        var land = Bury(game, Named("Forest"), P1);
        Pay(game, it, "{T}", "land card", settle: false);
        Assert.Equal((Zone.Graveyard, 1), (In(game, land), game.State.Stack.Count));
        Settle(game);
        Assert.Equal((Zone.Exile, "U"), (In(game, land), InPool(game)));
    }
}
