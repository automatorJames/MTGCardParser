namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 039: instants and sorceries that destroy, exile, draw, discard and copy by a measure: who may be aimed at, who is spared, and how many.</summary>
public sealed class Parcel039Tests : CardPlay
{
    /// <summary>Answers as another does, and keeps the names offered at each choice of targets.</summary>
    sealed class Seen(IDecisionMaker by) : IDecisionMaker
    {
        public List<string> Offers { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseTargets { Candidates: var offered })
                Offers.Add(string.Join(",", offered.Select(x => x.IsPlayer ? "P" + x.Player.Value.Value : x.IsObject ? state.Object(x.Object.Value).Card.Name : "ability").Order()));
            return by.Decide(state, decision);
        }
    }

    /// <summary>Takes something else at each choice of targets, in the order of the names.</summary>
    sealed class Another(string wants) : IDecisionMaker
    {
        readonly HashSet<TargetRef> _had = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is not ChooseTargets { Candidates: var offered })
                return new Do().Decide(state, decision);
            var names = wants.Split('|').ToList();
            var pick = offered.Where(x => x.IsObject && !_had.Contains(x)).OrderBy(x => (uint)names.IndexOf(state.Object(x.Object.Value).Card.Name)).Take(1).ToList();
            _had.UnionWith(pick);
            return DecisionResponse.Of(pick);
        }
    }

    static (Game Game, List<string> Offers) Watched(Do first, Do second = null)
    {
        var seen = new Seen(first);
        second ??= new Do();
        var game = Start(seen, second);
        _agents.AddOrUpdate(game, [first, second]);
        return (game, seen.Offers);
    }

    static ObjectId Held(Game game, string card, PlayerId? owner = null) => Put(game, card, owner, Zone.Hand);

    static ObjectId Held(Game game, CardDefinition card, PlayerId? owner = null) => Put(game, card, owner ?? P0, Zone.Hand);

    static ObjectId Dead(Game game, CardDefinition card, PlayerId? owner = null) => Put(game, card, owner ?? P0, Zone.Graveyard);

    static ObjectId Dead(Game game, string card, PlayerId? owner = null) => Dead(game, Named(card), owner);

    static ObjectId[] Lands(Game game, string name, int count, PlayerId? owner = null) => [.. Enumerable.Range(0, count).Select(_ => Put(game, name, owner))];

    static CardDefinition Relic(string name = "Relic", string cost = "{2}") => Thing(name, cost, "Artifact");

    static CardDefinition Charm(string name = "Charm", string cost = "{1}{W}") => Thing(name, cost, "Enchantment");

    static CardDefinition With(string keyword, CardDefinition card) => card with { Keywords = [keyword] };

    static CardDefinition Legend(string name, int power = 2, int toughness = 2) => Creature(name, power, toughness) with { Supertypes = ["Legendary"] };

    static CardDefinition Trick(string name, string cost = "{1}", string type = "Instant") => Thing(name, cost, type);

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static PlayerId Whose(Game game, ObjectId id) => game.State.Object(id).Controller;

    static int Buried(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Graveyard.Count;

    static int Pooled(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Pool.Total;

    static int Looked(Game game, bool surveil = false) => game.State.ThisTurnEventList.OfType<Scryed>().Where(x => x.Surveil == surveil).Sum(x => x.Top.Count + x.Bottom.Count);

    /// <summary>The names on the battlefield, in the order they came.</summary>
    static string Left(Game game, PlayerId? of = null) => string.Join(",", game.State.Battlefield.Where(x => of is null || x.Controller == of).OrderBy(x => x.Id.Value).Select(x => x.Card.Name));

    static string Names(Game game, IEnumerable<ObjectId> ids) => string.Join(",", ids.Select(x => game.State.Object(x).Card.Name));

    /// <summary>The untap step of a new turn of <paramref name="player"/>.</summary>
    static void Untaps(Game game, PlayerId player)
    {
        Next(game, player, Step.Untap);
        Combat(game, Step.Untap, []);
    }

    static bool Offered(Game game, ObjectId card, int way, string mana, PlayerId? by = null)
    {
        Pool(game, mana, by);
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).OfType<CastSpell>().Any(x => x.Card == card && x.Alternative == way);
    }

    /// <summary>Casts a card from where it lies, in this way, with just this mana, all of which is spent.</summary>
    static void Take(Game game, ObjectId card, string mana, int way = -1, PlayerId? by = null, bool settle = true, int left = 0)
    {
        Assert.True(Offered(game, card, way, mana, by), "not castable");
        game.Take(game.LegalActions(by ?? P0).OfType<CastSpell>().First(x => x.Card == card && x.Alternative == way), by ?? P0);
        Assert.Equal(left, Pooled(game, by));
        if (settle)
            Settle(game);
    }

    static ObjectId Take(Game game, string card, string mana, int way = -1, PlayerId? by = null, bool settle = true, int left = 0)
    {
        var id = Held(game, card, by);
        Take(game, id, mana, way, by, settle, left);
        return id;
    }

    const int FromGraveyard = -2;

    /// <summary>Permanents of many kinds, for what a spell may be aimed at or spares; those of player 0 come first.</summary>
    static void Lay(Game game)
    {
        foreach (var (card, owner) in new[]
        {
            (Creature("Small", 2, 3), P0), (With("Flying", Creature("Raven", 2, 1, cost: "{2}{B}")), P0), (With("Defender", Creature("Fence", 0, 3, cost: "{2}")), P0),
            (Creature("Thick", 3, 4, cost: "{2}{G}"), P1), (Creature("Big", 4, 2, cost: "{3}{G}"), P1), (With("Defender", Creature("Wall", 0, 5, cost: "{G}")), P1),
            (With("Flying", Creature("Jay", 1, 1, cost: "{U}")), P1), (With("Flying", Creature("Dove", 1, 1, cost: "{1}{W}")), P1), (Creature("Gold", 5, 5, cost: "{R}{G}"), P1),
            (Relic(cost: "{4}"), P1), (Relic("Engine", "{W}{B}"), P0), (Charm("Flame", "{R}"), P1), (Charm("Pact", "{U}{G}"), P0),
        })
            Put(game, card, owner);
        Put(game, "Smuggler's Copter", P1);
        Put(game, "Jace Beleren", P1);
        Put(game, "Mutavault", P1);
        Put(game, "Plains", P1);
        foreach (var x in game.State.Battlefield) game.Emit(new Tapped(x.Id));
        foreach (var x in game.State.Battlefield.Where(x => x.Card.Name is not ("Small" or "Big" or "Engine"))) game.Emit(new Untapped(x.Id));
    }

    [Theory]
    [InlineData("Your Fate Ends Here", "{2}{W}", "Big,Jace Beleren,Raven,Thick", "Thick", Zone.Graveyard, 20, 20)]
    [InlineData("Your Fate Ends Here", "{2}{W}", "Big,Jace Beleren,Raven,Thick", "Jace Beleren", Zone.Graveyard, 20, 20)]
    [InlineData("Bloodchief's Thirst", "{B}", "Dove,Gold,Jay,Small,Wall,Fence", "Gold", Zone.Graveyard, 20, 20)]
    [InlineData("Collar the Culprit", "{3}{W}", "Gold,Thick,Wall", "Thick", Zone.Graveyard, 20, 20)]
    [InlineData("Strangling Soot", "{2}{B}", "Big,Dove,Fence,Jay,Raven,Small", "Big", Zone.Graveyard, 20, 20)]
    [InlineData("Clear a Path", "{R}", "Fence,Wall", "Wall", Zone.Graveyard, 20, 20)]
    [InlineData("Wallop", "{1}{G}", "Jay,Raven", "Jay", Zone.Graveyard, 20, 20)]
    [InlineData("Defenestrate", "{2}{B}", "Big,Fence,Gold,Small,Thick,Wall", "Thick", Zone.Graveyard, 20, 20)]
    [InlineData("Mutant Chain Reaction", "{2}{G}", "Dove,Engine,Flame,Jay,Pact,Raven,Relic,Smuggler's Copter", "Flame", Zone.Graveyard, 20, 20)]
    [InlineData("Radiant Strike", "{3}{W}", "Big,Engine,Relic,Small,Smuggler's Copter", "Relic", Zone.Graveyard, 23, 20)]
    [InlineData("Radiant Strike", "{3}{W}", "Big,Engine,Relic,Small,Smuggler's Copter", "Big", Zone.Graveyard, 23, 20)]
    [InlineData("Isolate", "{W}", "Flame,Jay,Wall", "Flame", Zone.Exile, 20, 20)]
    [InlineData("Despark", "{W}{B}", "Big,Relic", "Relic", Zone.Exile, 20, 20)]
    [InlineData("Blade Banish", "{3}{W}", "Big,Gold", "Big", Zone.Exile, 20, 20)]
    [InlineData("Last Breath", "{1}{W}", "Dove,Fence,Jay,Raven,Small,Wall", "Wall", Zone.Exile, 20, 24)]
    [InlineData("Last Breath", "{1}{W}", "Dove,Fence,Jay,Raven,Small,Wall", "Small", Zone.Exile, 24, 20)]
    [InlineData("Pillar of Light", "{2}{W}", "Gold,Thick,Wall", "Wall", Zone.Exile, 20, 20)]
    [InlineData("Celestial Purge", "{1}{W}", "Engine,Flame,Gold,Raven", "Flame", Zone.Exile, 20, 20)]
    [InlineData("Radiant Purge", "{1}{W}", "Gold,Pact", "Pact", Zone.Exile, 20, 20)]
    [InlineData("Ray of Ruin", "{4}{B}", "Big,Dove,Fence,Gold,Jay,Mutavault,Raven,Small,Smuggler's Copter,Thick,Wall", "Mutavault", Zone.Exile, 20, 20)]
    [InlineData("Ray of Ruin", "{4}{B}", "Big,Dove,Fence,Gold,Jay,Mutavault,Raven,Small,Smuggler's Copter,Thick,Wall", "Smuggler's Copter", Zone.Exile, 20, 20)]
    public void One_permanent_of_the_kind_is_removed(string card, string mana, string offered, string wanted, Zone to, int mine, int theirs)
    {
        var (game, offers) = Watched(new Do(wanted));
        Lay(game);
        var (target, before) = (game.Find(wanted).Id, Left(game).Split(','));
        Play(game, card, mana);
        Assert.Equal(string.Join(",", offered.Split(',').Order()), offers[0]);
        Assert.Equal(to, In(game, target));
        Assert.Equal(before.Except([wanted]).Order(), Left(game).Split(',').Except(["Mutagen"]).Order());
        Assert.Equal((mine, theirs), (Life(game), Life(game, P1)));
        Assert.Equal((card == "Your Fate Ends Here" ? 1 : 0, card == "Ray of Ruin" ? 1 : 0), (Looked(game, surveil: true), Looked(game)));
    }

    [Fact]
    public void Bloodchiefs_Thirst_kicked_destroys_any_creature_or_planeswalker_instead()
    {
        var (game, offers) = Watched(new Do("Big"));
        Lay(game);
        Take(game, "Bloodchief's Thirst", "{2}{B}{B}");
        Assert.Equal("Big,Dove,Fence,Gold,Jace Beleren,Jay,Raven,Small,Thick,Wall", offers[0]);
        Assert.Equal((Zone.Graveyard, Zone.Battlefield), (In(game, game.Find("Big").Id), In(game, game.Find("Jay").Id)));
    }

    [Fact]
    public void Strangling_Soot_comes_back_for_six_mana()
    {
        var game = Start();
        var foe = Put(game, Bear, P1);
        var soot = Dead(game, "Strangling Soot");
        Assert.False(Offered(game, soot, FromGraveyard, "{4}{R}"));
        Take(game, soot, "{5}{R}", FromGraveyard);
        Assert.Equal("Graveyard,Exile", Zones(game, foe, soot));
    }

    [Fact]
    public void Mutant_Chain_Reaction_with_nothing_to_destroy_makes_its_token()
    {
        var game = Start();
        var bear = Put(game, Bear, P0);
        Play(game, "Mutant Chain Reaction", "{2}{G}");
        var token = Tokens(game).Single().Id;
        OnlyAsASorcery(game, token, "{1}{T}");
        Pay(game, token, "{1}{T}");
        Assert.Equal((Zone.Battlefield, "3/3", 0), (In(game, bear), PT(game, bear), Tokens(game).Count));
    }

    [Theory]
    [InlineData("Consume the Meek", "{3}{B}{B}", "Big,Relic,Engine,Flame,Pact,Smuggler's Copter,Jace Beleren,Mutavault,Plains")]
    [InlineData("Citywide Bust", "{1}{W}{W}", "Small,Raven,Fence,Big,Jay,Dove,Relic,Engine,Flame,Pact,Smuggler's Copter,Jace Beleren,Mutavault,Plains")]
    [InlineData("Whirlwind", "{2}{G}{G}", "Small,Fence,Thick,Big,Wall,Gold,Relic,Engine,Flame,Pact,Smuggler's Copter,Jace Beleren,Mutavault,Plains")]
    [InlineData("Meltdown", "{2}{R}", "Small,Raven,Fence,Thick,Big,Wall,Jay,Dove,Gold,Relic,Flame,Pact,Jace Beleren,Mutavault,Plains")]
    [InlineData("Mandate of Abaddon", "{3}{B}", "Small,Raven,Thick,Big,Gold,Relic,Engine,Flame,Pact,Smuggler's Copter,Jace Beleren,Mutavault,Plains")]
    [InlineData("In Garruk's Wake", "{7}{B}{B}", "Small,Raven,Fence,Relic,Engine,Flame,Pact,Smuggler's Copter,Mutavault,Plains")]
    public void All_of_the_kind_are_destroyed_and_the_rest_stay(string card, string mana, string left)
    {
        var (game, offers) = Watched(new Do("Raven"));
        Lay(game);
        var before = game.State.Battlefield.Select(x => x.Id).ToList();
        Take(game, card, mana);
        Assert.Equal(left, Left(game));
        Assert.All(before.Where(x => !left.Split(',').Contains(game.State.Object(x).Card.Name)), x => Assert.Equal(Zone.Graveyard, In(game, x)));
        Assert.Equal(card == "Mandate of Abaddon" ? "Fence,Raven,Small" : null, offers.FirstOrDefault());
    }

    [Theory]
    [InlineData("Consume the Meek", Zone.Graveyard)]
    [InlineData("Endemic Plague", Zone.Graveyard)]
    [InlineData("Whirlwind", Zone.Battlefield)]
    public void What_cant_be_regenerated_dies_with_its_shield(string card, Zone zone)
    {
        var game = Start(new Do("Fodder"));
        var bones = Put(game, "Drudge Skeletons");
        if (card == "Endemic Plague") Put(game, Creature("Fodder", type: "Skeleton"), P0);
        if (card == "Whirlwind") game.Emit(new CountersChanged(bones, "flying", 1));
        Use(game, bones, "regenerate");
        Cast(game, card);
        Assert.Equal(zone, In(game, bones));
        Assert.Equal(card == "Whirlwind", game.State.Object(bones).Tapped);
    }

    [Theory]
    [InlineData("Goblin|Bear", "Wolf")]
    [InlineData("Wolf", "Goblin,Bear")]
    public void Endemic_Plague_destroys_those_that_share_a_type_with_the_sacrificed_creature(string type, string left)
    {
        var game = Start(new Do("Fodder"));
        var plague = Held(game, "Endemic Plague");
        Assert.False(CanCast(game, plague));
        var fodder = Put(game, Creature("Fodder") with { Subtypes = [.. type.Split('|')] }, P0);
        foreach (var kind in new[] { "Goblin", "Bear", "Wolf" }) Put(game, Creature(kind, type: kind), kind == "Bear" ? P0 : P1);
        Take(game, plague, "{3}{B}", settle: false);
        Assert.Equal((Zone.Graveyard, "Bear,Goblin,Wolf"), (In(game, fodder), string.Join(",", Left(game).Split(',').Order())));
        Settle(game);
        Assert.Equal(left, Left(game));
    }

    [Fact]
    public void Damning_Verdict_spares_creatures_with_any_counter()
    {
        var game = Start();
        var (one, two, plain, mine) = (Put(game, Creature("One"), P1), Put(game, Creature("Two"), P0), Put(game, Creature("Plain"), P1), Put(game, Creature("Mine"), P0));
        var rock = Put(game, Relic(), P1);
        Count(game, one, "stun", 1);
        Count(game, two, "+1/+1", 1);
        Play(game, "Damning Verdict", "{3}{W}{W}");
        Assert.Equal("Battlefield,Battlefield,Graveyard,Graveyard,Battlefield", Zones(game, one, two, plain, mine, rock));
    }

    [Theory]
    [InlineData(2, "Copper,Myr", 18, Zone.Graveyard)]
    [InlineData(0, "Zero", 20, Zone.Graveyard)]
    public void Detonate_destroys_an_artifact_that_costs_x_and_burns_its_controller(int x, string offered, int life, Zone zone)
    {
        var (game, offers) = Watched(new Do("Myr|Zero", number: x));
        var myr = Put(game, Thing("Myr", "{2}", "Artifact", "Creature"), P1);
        var copper = Put(game, Relic("Copper"), P0);
        var zero = Put(game, Relic("Zero", "{0}"), P1);
        if (x == 0) Put(game, Relic("Zero", "{0}"), P0);
        Put(game, Relic("Three", "{3}"), P1);
        var jar = Put(game, "Welding Jar", P1);
        Put(game, Creature("Two"), P1);
        if (x == 0) Dies(game, jar); else Use(game, jar, by: P1);
        Take(game, "Detonate", $"{{{x}}}{{R}}");
        Assert.Equal((x == 0 ? "Zero,Zero" : offered, zone, Zone.Battlefield), (offers.Last(), In(game, x == 0 ? zero : myr), In(game, copper)));
        Assert.Equal((20, life), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Gang_Up_takes_a_creature_with_power_x_or_less()
    {
        var (game, offers) = Watched(new Do("Big", number: 4));
        Lay(game);
        Take(game, "Gang Up", "{4}{B}");
        Assert.Equal("Big,Dove,Fence,Jay,Raven,Small,Thick,Wall", offers[0]);
        Assert.Equal(Zone.Graveyard, In(game, game.Find("Big").Id));
    }

    [Fact]
    public void Mandate_of_Abaddon_counts_the_power_at_resolution_and_needs_its_target()
    {
        var game = Start(new Do("Mine"));
        var (mine, equal, less) = (Put(game, Creature("Mine", 1, 9), P0), Put(game, Creature("Equal", 3, 3), P1), Put(game, Creature("Less", 2, 2), P1));
        Cast(game, "Mandate of Abaddon", settle: false);
        Count(game, mine, "+1/+1", 2);
        Settle(game);
        Assert.Equal("Battlefield,Battlefield,Graveyard", Zones(game, mine, equal, less));
        Next(game, P0);
        Cast(game, "Mandate of Abaddon", settle: false);
        game.MoveToZone(mine, Zone.Exile);
        var late = Put(game, Creature("Late", 0, 2), P1);
        Settle(game);
        Assert.Equal(Zone.Battlefield, In(game, late));
    }

    [Fact]
    public void Cradle_to_Grave_reaches_only_nonblack_creatures_that_entered_this_turn()
    {
        var (game, offers) = Watched(new Do("New"));
        Put(game, Creature("Old"), P1);
        Next(game, P0);
        var made = Put(game, Creature("New"), P1);
        Put(game, Creature("Mine"), P0);
        Put(game, Creature("Dark", cost: "{B}"), P1);
        Put(game, Relic(), P1);
        Play(game, "Cradle to Grave", "{1}{B}");
        Assert.Equal(("Mine,New", Zone.Graveyard), (offers[0], In(game, made)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Force_of_Despair_is_free_in_their_turn_and_destroys_the_newcomers(bool theirs)
    {
        var game = Start(new Do("Dark"));
        var old = Put(game, Creature("Old"), P1);
        Next(game, theirs ? P1 : P0);
        var (one, mine, rock) = (Put(game, Creature("One"), P1), Put(game, Creature("Mine"), P0), Put(game, Relic(), P1));
        var (dark, light) = (Held(game, Trick("Dark", "{B}")), Held(game, Trick("Light", "{W}")));
        var force = Held(game, "Force of Despair");
        Pool(game, "");
        game.Emit(new PriorityGiven(P0));
        var free = game.LegalActions(P0).OfType<CastSpell>().Where(x => x.Card == force).ToList();
        Assert.Equal(theirs ? 1 : 0, free.Count);
        if (theirs) game.Take(free[0], P0); else Take(game, force, "{1}{B}{B}");
        Settle(game);
        Assert.Equal("Battlefield,Graveyard,Graveyard,Battlefield", Zones(game, old, one, mine, rock));
        Assert.Equal(theirs ? "Exile,Hand" : "Hand,Hand", Zones(game, dark, light));
    }

    /// <summary>The other player's attack: "Cheap", "Dear" and "Weak" come, "Home" stays, and "Guard" of player 0 blocks "Weak".</summary>
    static ObjectId[] Raid(Game game)
    {
        var guard = Put(game, Creature("Guard", 1, 9), P0);
        ObjectId[] them = [Put(game, Creature("Cheap", 5, 5), P1), Put(game, Creature("Dear", 2, 2, cost: "{4}{G}"), P1), Put(game, Creature("Weak", 1, 1, cost: "{G}"), P1)];
        var home = Put(game, Creature("Home", 1, 1, cost: "{G}"), P1);
        Next(game, P1);
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers })
            Combat(game, step, them, (guard, them[2]));
        Assert.All(them, x => Assert.True(game.State.Object(x).Attacking));
        Assert.True(game.State.Object(guard).Blocks(them[2]));
        return [.. them, home, guard];
    }

    [Theory]
    [InlineData("Penance Stare", "{W}", "Cheap,Weak", "Cheap")]
    [InlineData("Terashi's Verdict", "{1}{W}", "Dear,Weak", "Dear")]
    [InlineData("Puncturing Light", "{1}{W}", "Dear,Guard,Weak", "Dear")]
    public void A_creature_in_the_fight_is_destroyed(string card, string mana, string offered, string wanted)
    {
        var (game, offers) = Watched(new Do(wanted));
        Raid(game);
        offers.Clear();
        Play(game, card, mana);
        Assert.Equal((offered, Zone.Graveyard), (offers[0], In(game, game.Find(wanted).Id)));
    }

    [Fact]
    public void Fight_to_the_Death_takes_blockers_and_the_blocked_alone()
    {
        var game = Start();
        var them = Raid(game);
        Play(game, "Fight to the Death", "{R}{W}");
        Assert.Equal("Battlefield,Battlefield,Graveyard,Battlefield,Graveyard", Zones(game, them));
    }

    [Fact]
    public void You_Cannot_Pass_counts_fights_with_legendary_creatures_earlier_this_turn()
    {
        var (game, offers) = Watched(new Do("Balrog"));
        var (gandalf, guard, plain) = (Put(game, Legend("Gandalf", 0, 9), P0), Put(game, Creature("Guard", 0, 9), P0), Put(game, Creature("Plain", 0, 9), P0));
        var (balrog, king, orc, free) = (Put(game, Creature("Balrog"), P1), Put(game, Legend("King"), P1), Put(game, Creature("Orc"), P1), Put(game, Legend("Free"), P1));
        Next(game, P1);
        Fight(game, [balrog, king, orc, free], (gandalf, balrog), (guard, king), (plain, orc));
        Combat(game, Step.Main2, []);
        offers.Clear();
        Play(game, "You Cannot Pass!", "{W}");
        Assert.Equal(("Balrog,Guard", Zone.Graveyard), (offers[0], In(game, balrog)));
        Next(game, P0);
        Assert.False(CanCast(game, Held(game, "You Cannot Pass!")));
    }

    [Fact]
    public void Retaliate_destroys_every_creature_that_hurt_you()
    {
        var game = Start();
        ObjectId Of(string name, PlayerId who) => Put(game, Creature(name, 1, 9), who);
        var (fought, pinged, mine, blocked, guard, idle, atHim) = (Of("Fought", P1), Of("Pinged", P1), Of("Mine", P0), Of("Blocked", P1), Of("Guard", P0), Of("Idle", P1), Of("AtHim", P0));
        Hit(game, idle, P0, 1);
        Next(game, P1);
        Fight(game, [fought, blocked], (guard, blocked));
        Hit(game, pinged, P0, 1, combat: false);
        Hit(game, mine, P0, 1, combat: false);
        Hit(game, atHim, P1, 1, combat: false);
        Play(game, "Retaliate", "{2}{W}{W}");
        Assert.Equal("Graveyard,Graveyard,Graveyard,Battlefield,Battlefield,Battlefield,Battlefield", Zones(game, fought, pinged, mine, blocked, guard, idle, atHim));
    }

    [Theory]
    [InlineData("Avenging Arrow", "{2}{W}", "Fighter,Pinger", "Fighter", Zone.Graveyard)]
    [InlineData("Reciprocate", "{W}", "Pinger", "Pinger", Zone.Exile)]
    [InlineData("Fatal Blow", "{B}", "Struck", "Struck", Zone.Graveyard)]
    public void What_a_creature_did_or_suffered_this_turn_makes_it_a_target(string card, string mana, string offered, string wanted, Zone to)
    {
        var (game, offers) = Watched(new Do(wanted));
        var (fighter, pinger, struck, early) = (Put(game, Creature("Fighter", 1, 9), P1), Put(game, Creature("Pinger", 1, 9), P1), Put(game, Creature("Struck", 1, 9), P0), Put(game, Creature("Early", 1, 9), P1));
        Hit(game, early, P0, 1);
        Hit(game, early, early, 1);
        var spell = Held(game, card);
        Next(game, P0);
        Assert.False(CanCast(game, spell));
        Hit(game, fighter, struck, 2);
        Hit(game, pinger, P0, 1, combat: false);
        offers.Clear();
        Play(game, card, mana);
        Assert.Equal((offered, to), (offers.FirstOrDefault() ?? offered, In(game, game.Find(wanted).Id)));
    }

    [Fact]
    public void Fatal_Blow_kills_through_a_regeneration_shield()
    {
        var game = Start();
        var bones = Put(game, "Drudge Skeletons", P1);
        Count(game, bones, "+1/+1", 3);
        Hit(game, bones, bones, 1);
        Use(game, bones, "regenerate", P1);
        Cast(game, "Fatal Blow");
        Assert.Equal(Zone.Graveyard, In(game, bones));
    }

    static void Attach(Game game, ObjectId what, ObjectId to) => game.Emit(new Attached(what, to));

    static ObjectId Land(Game game, string name, PlayerId owner) => Put(game, Thing(name, "{0}", "Land"), owner);

    [Fact]
    public void Boom_destroys_a_land_of_yours_and_one_of_theirs()
    {
        var game = Start(new Do("Mine|Theirs"));
        var boom = Held(game, "Boom // Bust");
        var (mine, kept) = (Land(game, "Mine", P0), Land(game, "Kept", P0));
        Assert.False(Offered(game, boom, -1, "{1}{R}"));
        var (theirs, other) = (Land(game, "Theirs", P1), Land(game, "Other", P1));
        foreach (var x in new[] { mine, kept }) game.Tap(x);
        Take(game, boom, "{1}{R}");
        Assert.Equal("Graveyard,Battlefield,Graveyard,Battlefield", Zones(game, mine, kept, theirs, other));
    }

    [Fact]
    public void Bust_destroys_all_lands()
    {
        var game = Start();
        ObjectId[] all = [Land(game, "Mine", P0), Land(game, "Theirs", P1), Put(game, "Plains", P1), Put(game, Bear, P1), Put(game, Relic(), P0)];
        game.Tap(all[0]);
        Take(game, "Boom // Bust", "{5}{R}", Game.BackFaceCast);
        Assert.Equal("Graveyard,Graveyard,Graveyard,Battlefield,Battlefield", Zones(game, all));
    }

    [Theory]
    [InlineData("Tower|Two", "Graveyard,Graveyard,Battlefield", 7, 7, 0)]
    [InlineData("Cave|One", "Graveyard,Battlefield,Battlefield", 14, 0, 0)]
    public void Volcanic_Offering_lets_the_opponent_choose_the_second_of_each(string theirs, string lands, int one, int two, int three)
    {
        var (game, offers) = Watched(new Do("Cave|One"), new Do(theirs));
        ObjectId[] places = [Land(game, "Cave", P1), Land(game, "Tower", P1), Put(game, "Plains", P1)];
        game.Tap(Land(game, "Mine", P0));
        ObjectId[] beasts = [Put(game, Creature("One", 1, 20), P1), Put(game, Creature("Two", 1, 20), P1), Put(game, Creature("Three", 1, 20), P1)];
        Put(game, Creature("My Own", 1, 20), P0);
        Play(game, "Volcanic Offering", "{4}{R}");
        Assert.Equal(["Cave,Tower", "One,Three,Two"], offers);
        Assert.Equal(lands, Zones(game, places));
        Assert.Equal([one, two, three], beasts.Select(x => Damage(game, x)));
    }

    [Theory]
    [InlineData("Rock|Charm", "Graveyard,Graveyard,Battlefield")]
    [InlineData("Rock", "Graveyard,Battlefield,Battlefield")]
    public void Relic_Crush_destroys_one_or_two(string wants, string zones)
    {
        var game = Start(new Do(wants, few: true));
        ObjectId[] all = [Put(game, Relic("Rock"), P1), Put(game, Charm(), P1), Put(game, Relic("Other"), P1)];
        if (wants == "Rock") Dies(game, all[1]);
        if (wants == "Rock") game.MoveToZone(all[2], Zone.Exile);
        Play(game, "Relic Crush", "{4}{G}");
        Assert.Equal(wants == "Rock" ? "Graveyard,Graveyard,Exile" : zones, Zones(game, all));
    }

    [Theory]
    [InlineData("Echoing Calm", "{1}{W}", Zone.Graveyard)]
    [InlineData("Maelstrom Pulse", "{1}{B}{G}", Zone.Graveyard)]
    [InlineData("Sever the Bloodline", "{3}{B}", Zone.Exile)]
    public void Others_of_the_same_name_go_with_the_target(string card, string mana, Zone to)
    {
        var game = Start(new Do("Twin"));
        CardDefinition Of(string name) => card == "Echoing Calm" ? Charm(name) : Creature(name);
        var (one, two, mine, other) = (Put(game, Of("Twin"), P1), Put(game, Of("Twin"), P1), Put(game, Of("Twin"), P0), Put(game, Of("Other"), P1));
        var (held, dead) = (Held(game, Of("Twin"), P1), Dead(game, Of("Twin"), P1));
        Play(game, card, mana);
        Assert.Equal($"{to},{to},{to},Battlefield,Hand,Graveyard", Zones(game, one, two, mine, other, held, dead));
    }

    [Theory]
    [InlineData("Echoing Calm")]
    [InlineData("Maelstrom Pulse")]
    [InlineData("Sever the Bloodline")]
    [InlineData("Legions to Ashes")]
    public void With_the_target_gone_the_others_of_its_name_stay(string card)
    {
        var game = Start(new Do("Twin"));
        CardDefinition Of(string name) => card == "Echoing Calm" ? Charm(name) : Creature(name);
        var one = Put(game, Of("Twin"), P1);
        Put(game, Of("Other"), P1);
        Cast(game, card, settle: false);
        var two = Put(game, Of("Twin"), P1);
        game.MoveToZone(one, Zone.Hand);
        Settle(game);
        Assert.Equal(Zone.Battlefield, In(game, two));
    }

    [Fact]
    public void Echoing_Calm_is_aimed_at_enchantments_and_Maelstrom_Pulse_at_nonlands()
    {
        var (game, offers) = Watched(new Do("Flame"));
        Lay(game);
        Play(game, "Echoing Calm", "{1}{W}");
        Play(game, "Maelstrom Pulse", "{1}{B}{G}");
        Assert.Equal(["Flame,Pact", "Big,Dove,Engine,Fence,Gold,Jace Beleren,Jay,Pact,Raven,Relic,Small,Smuggler's Copter,Thick,Wall"], offers.Where(x => x != ""));
    }

    [Fact]
    public void Sever_the_Bloodline_comes_back_for_seven_mana()
    {
        var game = Start();
        var foe = Put(game, Bear, P1);
        var sever = Dead(game, "Sever the Bloodline");
        Take(game, sever, "{5}{B}{B}", FromGraveyard);
        Assert.Equal("Exile,Exile", Zones(game, foe, sever));
    }

    [Fact]
    public void Eaten_by_Spiders_takes_the_equipment_too()
    {
        var (game, offers) = Watched(new Do("Bird"));
        var (bird, bear) = (Put(game, With("Flying", Creature("Bird")), P1), Put(game, Bear, P1));
        ObjectId[] gear = [Put(game, "Bonesplitter", P1), Put(game, "Shuko", P0), Put(game, "Leonin Scimitar", P1), Put(game, "Bonesplitter", P1)];
        Put(game, With("Flying", Creature("My Bird")), P0);
        Attach(game, gear[0], bird);
        Attach(game, gear[1], bird);
        Attach(game, gear[2], bear);
        Play(game, "Eaten by Spiders", "{2}{G}");
        Assert.Equal(("Bird,My Bird", Zone.Graveyard, Zone.Battlefield), (offers[0], In(game, bird), In(game, bear)));
        Assert.Equal("Graveyard,Graveyard,Battlefield,Battlefield", Zones(game, gear));
    }

    [Fact]
    public void Mind_Shatter_discards_x_cards_nobody_chooses()
    {
        var gone = new HashSet<string>();
        for (var toss = 0; toss < 12; toss++)
        {
            var game = Start(new Do("P1", number: 1), new Do("One"));
            for (var i = 0; i < toss; i++) game.Rng.Next();
            var cards = new[] { "One", "Two", "Three" }.Select(x => Held(game, Creature(x), P1)).ToArray();
            Take(game, "Mind Shatter", "{1}{B}{B}");
            Assert.Equal((2, 1), (Hand(game, P1), Buried(game, P1)));
            gone.Add(Names(game, cards.Where(x => In(game, x) == Zone.Graveyard)));
        }
        Assert.True(gone.Count > 1);
    }

    [Theory]
    [InlineData("P1", 2, 1, 2)]
    [InlineData("P0", 5, 3, 0)]
    public void Mind_Shatter_takes_as_many_as_there_are_from_whom_it_names(string who, int x, int mine, int theirs)
    {
        var game = Start(new Do(who, number: x));
        for (var i = 0; i < 4; i++) Held(game, Bear, P1);
        Held(game, Bear);
        Take(game, "Mind Shatter", $"{{{x}}}{{B}}{{B}}");
        Assert.Equal((who == "P0" ? 0 : mine, who == "P0" ? 4 : theirs), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Tormented_Thoughts_takes_the_sacrificed_creatures_power_in_cards_they_choose()
    {
        var game = Start(new Do("P1|Fodder"), new Do("A|B|C"));
        var fodder = Put(game, Creature("Fodder", 1, 1), P0);
        Count(game, fodder, "+1/+1", 2);
        Put(game, Creature("Kept", 6, 6), P0);
        var cards = new[] { "E", "C", "D", "B", "A" }.Select(x => Held(game, Creature(x), P1)).ToArray();
        Take(game, "Tormented Thoughts", "{2}{B}");
        Assert.Equal(("Hand,Graveyard,Hand,Graveyard,Graveyard", Zone.Graveyard), (Zones(game, cards), In(game, fodder)));
    }

    [Theory]
    [InlineData("P1", false, 6, 3)]
    [InlineData("P0|P1", false, 3, 3)]
    [InlineData("", true, 6, 6)]
    public void Cabal_Conditioning_measures_the_greatest_mana_value_of_yours(string who, bool few, int mine, int theirs)
    {
        var game = Start(new Do(who, few: few), new Do());
        for (var i = 0; i < 6; i++)
        {
            Held(game, Bear);
            Held(game, Bear, P1);
        }
        Put(game, Relic(cost: "{3}"), P0);
        Put(game, Bear, P0);
        Put(game, Relic(cost: "{5}"), P1);
        Play(game, "Cabal Conditioning", "{6}{B}");
        Assert.Equal((mine, theirs), (Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData(true, 2, 1)]
    [InlineData(false, 1, 2)]
    public void Assassins_Strike_costs_the_creatures_controller_a_card(bool theirs, int mine, int his)
    {
        var game = Start(new Do("Victim"), new Do("Worst"));
        var victim = Put(game, Creature("Victim"), theirs ? P1 : P0);
        Put(game, Bear, theirs ? P0 : P1);
        foreach (var who in new[] { P0, P1 }) { Held(game, Creature("Best"), who); Held(game, Creature("Worst"), who); }
        Play(game, "Assassin's Strike", "{4}{B}{B}");
        Assert.Equal((Zone.Graveyard, mine, his), (In(game, victim), Hand(game), Hand(game, P1)));
        if (theirs) Assert.Equal(Zone.Hand, In(game, game.State.Objects.Values.First(x => x.Card.Name == "Best" && x.Owner == P1).Id));
    }

    [Theory]
    [InlineData(2, 1, 2)]
    [InlineData(0, 0, 1)]
    public void Syphon_Mind_draws_only_for_a_card_discarded(int held, int left, int mine)
    {
        var game = Start();
        for (var i = 0; i < held; i++) Held(game, Bear, P1);
        Held(game, Bear);
        Play(game, "Syphon Mind", "{3}{B}");
        Assert.Equal((left, mine), (Hand(game, P1), Hand(game)));
    }

    [Theory]
    [InlineData("Blightning", "{1}{B}{R}", "P1", 17, 3, 2)]
    [InlineData("Blightning", "{1}{B}{R}", "Jace Beleren", 20, 0, 2)]
    [InlineData("Rakdos's Return", "{1}{B}{R}", "P1", 19, 3, 3)]
    [InlineData("Rakdos's Return", "{3}{B}{R}", "Jace Beleren", 20, 0, 1)]
    public void A_planeswalkers_controller_discards_for_it(string card, string mana, string wants, int life, int loyalty, int hand)
    {
        var (game, offers) = Watched(new Do(wants, number: mana[1] - '0'));
        var jace = Put(game, "Jace Beleren", P1);
        for (var i = 0; i < 4; i++) { Held(game, Bear, P1); Held(game, Bear); }
        Take(game, card, mana);
        Assert.Equal(card == "Blightning" ? "Jace Beleren,P0,P1" : "Jace Beleren,P1", offers[0]);
        Assert.Equal((life, loyalty, hand, 4), (Life(game, P1), Counters(game, jace, "loyalty"), Hand(game, P1), Hand(game)));
    }

    [Fact]
    public void Elusive_Otter_grows_with_noncreature_spells_and_past_weaker_blockers()
    {
        var game = Start();
        var otter = Play(game, "Elusive Otter // Grove's Bounty", "{U}");
        var (weak, equal) = (Put(game, Creature("Weak", 1, 9), P1), Put(game, Creature("Equal", 2, 9), P1));
        Cast(game, Bear);
        Assert.Equal("1/1", PT(game, otter));
        Cast(game, Trick("Any"));
        Assert.Equal("2/2", PT(game, otter));
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers })
            Combat(game, step, [otter], (weak, otter), (equal, otter));
        Assert.Equal((false, true), (game.State.Object(weak).Blocks(otter), game.State.Object(equal).Blocks(otter)));
        Next(game, P1);
        Assert.Equal("1/1", PT(game, otter));
    }

    [Theory]
    [InlineData("One|Two", 1, 1)]
    [InlineData("Two", 0, 2)]
    public void Groves_Bounty_distributes_x_counters_and_leaves_the_otter_to_be_cast(string wants, int one, int two)
    {
        var (game, offers) = Watched(new Do(wants, number: 2, few: true));
        var (first, second) = (Put(game, Creature("One"), P0), Put(game, Creature("Two"), P0));
        Put(game, Creature("Foe"), P1);
        var card = Held(game, "Elusive Otter // Grove's Bounty");
        Take(game, card, "{2}{G}", Game.BackFaceCast);
        Assert.Equal(("One,Two", 2, Zone.Exile), (offers[0], Counters(game, first) + Counters(game, second), In(game, card)));
        Assert.Equal((one, two), (Counters(game, first), Counters(game, second)));
        Take(game, card, "{U}");
        Assert.Equal((Zone.Battlefield, "1/1"), (In(game, card), PT(game, card)));
    }

    [Theory]
    [InlineData("Splendid Agony", "{2}{B}", "One|Two", "4/4", "4/4")]
    [InlineData("Splendid Agony", "{2}{B}", "One", "3/3", "5/5")]
    [InlineData("Contagion", "{3}{B}{B}", "One|Two", "3/4", "3/4")]
    [InlineData("Contagion", "{3}{B}{B}", "One", "1/3", "5/5")]
    public void Two_shrinking_counters_fall_on_one_creature_or_two(string card, string mana, string wants, string one, string two)
    {
        var game = Start(new Do(wants, few: true));
        var (first, second) = (Put(game, Creature("One", 5, 5), P1), Put(game, Creature("Two", 5, 5), P0));
        Play(game, card, mana);
        Assert.Equal((one, two), (PT(game, first), PT(game, second)));
        Next(game, P1);
        Assert.Equal(one, PT(game, first));
    }

    [Fact]
    public void Contagion_costs_a_life_and_a_black_card_instead()
    {
        var game = Start(new Do("Foe|Dark"));
        var foe = Put(game, Creature("Foe", 3, 3), P1);
        var contagion = Held(game, "Contagion");
        var light = Held(game, Trick("Light", "{W}"));
        IEnumerable<CastSpell> Ways()
        {
            Pool(game, "");
            game.Emit(new PriorityGiven(P0));
            return game.LegalActions(P0).OfType<CastSpell>().Where(x => x.Card == contagion);
        }
        Assert.Empty(Ways());
        var dark = Held(game, Trick("Dark", "{B}"));
        game.Take(Ways().Single(), P0);
        Settle(game);
        Assert.Equal(("Exile,Hand", 19, 2), (Zones(game, dark, light), Life(game), Counters(game, foe, "-2/-1")));
    }

    [Theory]
    [InlineData("{2}", true, 2)]
    [InlineData("{3}", true, 0)]
    [InlineData("{3}", false, 3)]
    public void Reduce_counters_a_spell_unless_three_is_paid(string mana, bool pays, int left)
    {
        var game = Start(null, new Do(yes: pays));
        Next(game, P1);
        var foe = Cast(game, Creature("Foe"), P1, settle: false);
        Pool(game, mana, P1);
        Take(game, "Reduce // Rubble", "{2}{U}");
        Assert.Equal((left == 0 ? Zone.Battlefield : Zone.Graveyard, left), (In(game, foe), Pooled(game, P1)));
    }

    [Fact]
    public void Rubble_is_cast_from_the_graveyard_alone_and_holds_three_lands()
    {
        var game = Start(new Do("A|B|C"));
        var card = Held(game, "Reduce // Rubble");
        Mana(game);
        game.Emit(new PriorityGiven(P0));
        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == card);
        var lands = "A,B,C,D".Split(',').Select(x => Land(game, x, x == "C" ? P0 : P1)).ToArray();
        foreach (var x in lands) game.Tap(x);
        game.MoveToZone(card, Zone.Graveyard);
        Take(game, card, "{2}{R}", Game.BackFaceCast);
        Assert.Equal(Zone.Exile, In(game, card));
        Untaps(game, P1);
        Assert.Equal([true, true, true, false], lands.Select(x => Tapped(game, x)));
        Untaps(game, P0);
        Assert.Equal([true, true, true, false], lands.Select(x => Tapped(game, x)));
        Untaps(game, P1);
        Untaps(game, P0);
        Assert.Equal([false, false, false, false], lands.Select(x => Tapped(game, x)));
    }

    [Theory]
    [InlineData("Exhaustion", "{2}{U}", true)]
    [InlineData("Mana Vapors", "{1}{U}", false)]
    public void Their_lands_stay_tapped_also_those_that_came_later(string card, string mana, bool creatures)
    {
        var (game, offers) = Watched(new Do("P1"));
        ObjectId[] theirs = [Land(game, "Land", P1), Put(game, Creature("Foe"), P1), Put(game, Relic(), P1)];
        var mine = Land(game, "Mine", P0);
        foreach (var x in theirs.Append(mine)) game.Tap(x);
        Play(game, card, mana);
        Assert.Equal(creatures ? null : "P0,P1", offers.FirstOrDefault(x => x != "P1"));
        var late = Land(game, "Late", P1);
        game.Tap(late);
        Untaps(game, P1);
        Assert.Equal([true, creatures, false, true], new[] { theirs[0], theirs[1], theirs[2], late }.Select(x => Tapped(game, x)));
        Untaps(game, P0);
        Assert.False(Tapped(game, mine));
        Untaps(game, P1);
        Assert.Equal([false, false, false], new[] { theirs[0], theirs[1], late }.Select(x => Tapped(game, x)));
    }

    [Fact]
    public void Tangle_prevents_combat_damage_and_keeps_the_attackers_tapped()
    {
        var game = Start();
        var (foe, home) = (Put(game, Creature("Foe"), P1), Put(game, Creature("Home"), P1));
        var mine = Put(game, Creature("Mine"), P0);
        Next(game, P1);
        game.Tap(home);
        Combat(game, Step.BeginCombat, [foe]);
        Combat(game, Step.DeclareAttackers, [foe]);
        Play(game, "Tangle", "{1}{G}");
        foreach (var step in new[] { Step.DeclareBlockers, Step.CombatDamage, Step.EndCombat }) Combat(game, step, [foe]);
        game.Emit(new CombatEnded());
        Assert.Equal(20, Life(game));
        Hit(game, mine, P0, 1, combat: false);
        Assert.Equal(19, Life(game));
        game.Tap(mine);
        Untaps(game, P0);
        Assert.False(Tapped(game, mine));
        Untaps(game, P1);
        Assert.Equal((true, false), (Tapped(game, foe), Tapped(game, home)));
        Untaps(game, P1);
        Assert.False(Tapped(game, foe));
    }

    [Theory]
    [InlineData("One", "{1}{G}", 6, 2)]
    [InlineData("One|Two", "{1}{G}{1}{G}", 6, 4)]
    public void Solidarity_of_Heroes_doubles_counters_for_two_more_mana_a_target(string wants, string mana, int one, int two)
    {
        var game = Start(new Do(wants, few: true));
        var (first, second, bare) = (Put(game, Creature("One"), P0), Put(game, Creature("Two"), P1), Put(game, Creature("Bare"), P0));
        Count(game, first, "+1/+1", 3);
        Count(game, first, "charge", 1);
        Count(game, second, "+1/+1", 2);
        Take(game, "Solidarity of Heroes", mana);
        Assert.Equal((one, two, 0, 1), (Counters(game, first), Counters(game, second), Counters(game, bare), Counters(game, first, "charge")));
    }

    [Fact]
    public void Double_Trouble_doubles_each_creatures_own_power_this_turn()
    {
        var game = Start();
        var (one, two, foe) = (Put(game, Creature("One", 1, 1), P0), Put(game, Creature("Two", 3, 2), P0), Put(game, Creature("Foe"), P1));
        Count(game, one, "+1/+1", 1);
        Play(game, "Double Trouble", "{4}{R}");
        Assert.Equal(("4/2", "6/2", "2/2"), (PT(game, one), PT(game, two), PT(game, foe)));
        Next(game, P1);
        Assert.Equal(("2/2", "3/2"), (PT(game, one), PT(game, two)));
    }

    [Theory]
    [InlineData("{G}{U}{R}", true)]
    [InlineData("{2}{U}{2}", true)]
    [InlineData("{6}", false)]
    public void Dragonclaw_Strike_doubles_a_creature_that_then_may_fight(string mana, bool fights)
    {
        var game = Start(new Do(fights ? "Mine|Foe" : "Mine", few: !fights));
        var (mine, foe) = (Put(game, Creature("Mine", 3, 4), P0), Put(game, Creature("Foe", 2, 9), P1));
        if (!fights) game.MoveToZone(foe, Zone.Hand);
        var strike = Held(game, "Dragonclaw Strike");
        Assert.False(Offered(game, strike, -1, "{G}{U}{1}"));
        Take(game, strike, mana);
        Assert.Equal("6/8", PT(game, mine));
        Assert.Equal(fights ? (2, 6) : (0, 0), (Damage(game, mine), fights ? Damage(game, foe) : 0));
        Next(game, P1);
        Assert.Equal("3/4", PT(game, mine));
    }

    [Fact]
    public void Bulk_Up_doubles_power_from_the_hand_and_again_from_the_graveyard()
    {
        var game = Start(new Do("Mine"));
        var (mine, foe) = (Put(game, Creature("Mine", 2, 2), P0), Put(game, Creature("Foe"), P1));
        var bulk = Play(game, "Bulk Up", "{1}{R}");
        Assert.Equal(("4/2", "2/2"), (PT(game, mine), PT(game, foe)));
        Take(game, bulk, "{4}{R}{R}", FromGraveyard);
        Assert.Equal(("8/2", Zone.Exile), (PT(game, mine), In(game, bulk)));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Theory]
    [InlineData("Gift", 4)]
    [InlineData("Rock", 1)]
    public void Fateful_Handoff_draws_for_what_it_gives_away(string wants, int drawn)
    {
        var (game, offers) = Watched(new Do(wants));
        var (gift, rock) = (Put(game, Creature("Gift", cost: "{3}{G}"), P0), Put(game, Relic("Rock", "{1}"), P0));
        Put(game, Creature("Foe", cost: "{5}"), P1);
        Put(game, Charm(), P0);
        Play(game, "Fateful Handoff", "{3}{B}");
        Next(game, P1);
        Next(game, P0);
        Assert.Equal(("Gift,Rock", drawn, 0), (offers[0], Hand(game), Hand(game, P1)));
        Assert.Equal((P1, P0), wants == "Gift" ? (Whose(game, gift), Whose(game, rock)) : (Whose(game, rock), Whose(game, gift)));
    }

    [Theory]
    [InlineData("Rock", 3)]
    [InlineData("Beast", 2)]
    [InlineData("Charm", -1)]
    public void Morbid_Curiosity_draws_for_the_mana_value_given_up(string wants, int drawn)
    {
        var game = Start(new Do(wants));
        var curiosity = Held(game, "Morbid Curiosity");
        if (wants == "Rock") Put(game, Relic("Rock", "{3}"), P0);
        if (wants != "Charm") Put(game, Creature("Beast", 7, 7), P0); else Put(game, Charm(), P0);
        if (drawn < 0) Assert.False(CanCast(game, curiosity));
        else
        {
            Take(game, curiosity, "{1}{B}{B}");
            Assert.Equal((drawn, Zone.Graveyard), (Hand(game), In(game, game.Find(wants).Id)));
        }
    }

    [Theory]
    [InlineData("{3}{G}", 4)]
    [InlineData("land", 0)]
    public void Interpret_the_Signs_draws_for_the_card_that_comes_up_after_the_scry(string fourth, int drawn)
    {
        var game = Start();
        if (fourth != "land") Top(game, Creature("Fourth", cost: fourth));
        foreach (var x in new[] { "A", "B", "C" }) Top(game, Creature(x, cost: "{1}"));
        Play(game, "Interpret the Signs", "{5}{U}");
        Assert.Equal((3, drawn), (Looked(game), Hand(game)));
        if (drawn > 0) Assert.Equal(Zone.Hand, In(game, game.Find("Fourth").Id));
        Assert.Contains(game.Log.OfType<Revealed>(), x => Names(game, x.Objects) == (drawn > 0 ? "Fourth" : "Forest"));
    }

    [Theory]
    [InlineData("Big", "{4}{G}", 5)]
    [InlineData("Endless One", "{3}", 3)]
    public void Overwhelming_Intellect_counters_a_creature_and_draws_its_mana_value(string name, string mana, int drawn)
    {
        var game = Start(null, new Do(number: 3));
        var intellect = Held(game, "Overwhelming Intellect");
        Next(game, P1);
        Cast(game, Trick("Any", "{4}"), P1, settle: false);
        Assert.False(CanCast(game, intellect));
        Settle(game);
        var foe = Held(game, name == "Big" ? Creature("Big", cost: mana) : Named(name), P1);
        Take(game, foe, mana, by: P1, settle: false);
        Take(game, intellect, "{4}{U}{U}");
        Assert.Equal((Zone.Graveyard, drawn), (In(game, foe), Hand(game)));
    }

    [Fact]
    public void Souls_Majesty_draws_for_the_power_of_a_creature_of_yours()
    {
        var (game, offers) = Watched(new Do("Mine"));
        var mine = Put(game, Creature("Mine", 2, 2), P0);
        Put(game, Creature("Other", 1, 1), P0);
        Put(game, Creature("Foe", 6, 6), P1);
        Count(game, mine, "+1/+1", 1);
        Play(game, "Soul's Majesty", "{4}{G}");
        Assert.Equal(("Mine,Other", 3), (offers[0], Hand(game)));
    }

    [Fact]
    public void Lifes_Legacy_draws_for_the_power_the_sacrificed_creature_had()
    {
        var game = Start(new Do("Fodder"));
        var legacy = Held(game, "Life's Legacy");
        Assert.False(CanCast(game, legacy));
        var fodder = Put(game, Creature("Fodder", 2, 2), P0);
        Put(game, Creature("Kept", 5, 5), P0);
        Count(game, fodder, "+1/+1", 2);
        Take(game, legacy, "{1}{G}");
        Assert.Equal((Zone.Graveyard, 4), (In(game, fodder), Hand(game)));
    }

    [Fact]
    public void Cosmic_Epiphany_counts_instants_and_sorceries_in_your_graveyard_alone()
    {
        var game = Start();
        Dead(game, Trick("One"));
        Dead(game, Trick("Two", type: "Sorcery"));
        Dead(game, Bear);
        Dead(game, Trick("Theirs"), P1);
        var epiphany = Play(game, "Cosmic Epiphany", "{4}{U}{U}");
        Assert.Equal((2, Zone.Graveyard), (Hand(game), In(game, epiphany)));
    }

    [Theory]
    [InlineData("{U}")]
    [InlineData("{B}")]
    public void Dream_Salvage_draws_for_what_they_discarded_this_turn(string mana)
    {
        var game = Start(new Do("P1"));
        for (var i = 0; i < 5; i++) Held(game, Bear, P1);
        Cast(game, "Mind Rot");
        Next(game, P0);
        Cast(game, "Mind Rot");
        Held(game, Bear);
        game.Emit(new Discarded(P0, Held(game, Bear), P0));
        var before = Hand(game);
        Play(game, "Dream Salvage", mana);
        Assert.Equal(before + 2, Hand(game));
    }

    [Fact]
    public void Recurring_Insight_draws_for_their_hand_and_rebounds_once()
    {
        var game = Start();
        for (var i = 0; i < 3; i++) Held(game, Bear, P1);
        var insight = Play(game, "Recurring Insight", "{4}{U}{U}");
        Assert.Equal((3, Zone.Exile), (Hand(game), In(game, insight)));
        Held(game, Bear, P1);
        Next(game, P1, Step.Upkeep);
        Assert.Equal(3, Hand(game));
        Next(game, P0, Step.Upkeep);
        Assert.Equal((7, Zone.Graveyard), (Hand(game), In(game, insight)));
        Next(game, P0, Step.Upkeep);
        Assert.Equal(7, Hand(game));
    }

    [Theory]
    [InlineData("One with the Machine", "{3}{U}", 4)]
    [InlineData("Traverse Eternity", "{2}{U}{U}", 5)]
    public void The_greatest_mana_value_of_yours_is_drawn(string card, string mana, int drawn)
    {
        var game = Start();
        foreach (var (thing, who) in new[] { (Relic("A", "{4}"), P0), (Relic("B", "{1}"), P0), (Legend("C") with { ManaCost = ManaCost.Parse("{4}{G}") }, P0), (Creature("D", cost: "{6}"), P0), (Relic("E", "{7}"), P1) })
            Put(game, thing, who);
        Play(game, card, mana);
        Assert.Equal(drawn, Hand(game));
    }

    [Fact]
    public void Traverse_Eternity_counts_a_saga()
    {
        var game = Start();
        Put(game, "History of Benalia");
        Play(game, "Traverse Eternity", "{2}{U}{U}");
        Assert.Equal(3, Hand(game));
    }

    [Theory]
    [InlineData(true, 4)]
    [InlineData(false, 5)]
    public void Rishkars_Expertise_draws_for_the_greatest_power_and_casts_a_spell_for_free(bool yes, int hand)
    {
        var (game, offers) = Watched(new Do("Five", yes: yes));
        Put(game, Creature("Mine", 3, 1), P0);
        Put(game, Creature("Foe", 6, 6), P1);
        var (five, six) = (Held(game, Creature("Five", cost: "{4}{G}")), Held(game, Creature("Six", cost: "{5}{G}")));
        Play(game, "Rishkar's Expertise", "{4}{G}{G}");
        Assert.Equal((yes ? Zone.Battlefield : Zone.Hand, Zone.Hand, hand), (In(game, five), In(game, six), Hand(game)));
        Assert.DoesNotContain(offers, x => x.Contains("Six"));
    }

    [Fact]
    public void Huddle_Up_needs_two_different_players()
    {
        var game = Start();
        Play(game, "Huddle Up", "{2}{U}");
        Assert.Equal((1, 1), (Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData("A|B|P0|P1", "TTF", 1, 1)]
    [InlineData("A|P0", "TFF", 1, 0)]
    public void Donatellos_Science_Lesson_taps_and_draws_as_far_as_wanted(string wants, string tapped, int mine, int theirs)
    {
        var game = Start(new Do(wants));
        var all = new[] { "A", "B", "C" }.Select(x => Put(game, Creature(x), x == "B" ? P0 : P1)).ToArray();
        Play(game, "Donatello's Science Lesson", "{2}{U}");
        Assert.Equal((tapped, mine, theirs), (string.Concat(all.Select(x => Tapped(game, x) ? 'T' : 'F')), Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Bargain_gives_them_a_card_and_you_seven_life()
    {
        var game = Start();
        Play(game, "Bargain", "{2}{W}");
        Assert.Equal((0, 1, 27, 20), (Hand(game), Hand(game, P1), Life(game), Life(game, P1)));
    }

    [Fact]
    public void Visions_of_Duplicity_wants_two_creatures_you_dont_control_and_swaps_nothing_between_one_player()
    {
        var (game, offers) = Watched(new Do("A|B"));
        var visions = Held(game, "Visions of Duplicity");
        var one = Put(game, Creature("A"), P1);
        Put(game, Creature("Mine"), P0);
        Assert.False(CanCast(game, visions));
        var two = Put(game, Creature("B"), P1);
        Put(game, Creature("C"), P1);
        Take(game, visions, "{2}{U}");
        Assert.Equal(("A,B,C", P1, P1), (offers[0], Whose(game, one), Whose(game, two)));
        Assert.False(Offered(game, visions, FromGraveyard, "{7}{U}{U}"));
        Take(game, visions, "{8}{U}{U}", FromGraveyard);
        Assert.Equal(Zone.Exile, In(game, visions));
    }

    [Theory]
    [InlineData("Rock|Foe", true)]
    [InlineData("Rock|Their Rock", true)]
    [InlineData("Rock|Foe", false)]
    public void Shrewd_Negotiation_swaps_an_artifact_for_an_artifact_or_creature(string wants, bool there)
    {
        var game = Start(new Do(wants));
        var negotiation = Held(game, "Shrewd Negotiation");
        var (foe, his) = (Put(game, Creature("Foe"), P1), Put(game, Relic("Their Rock"), P1));
        Put(game, Bear, P0);
        Assert.False(CanCast(game, negotiation));
        var rock = Put(game, Relic("Rock"), P0);
        Take(game, negotiation, "{4}{U}", settle: false);
        var got = wants.EndsWith("Foe") ? foe : his;
        if (!there) game.MoveToZone(got, Zone.Hand);
        Settle(game);
        Next(game, P1);
        Assert.Equal(there ? (P1, P0) : (P0, P1), (Whose(game, rock), Whose(game, got)));
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 0)]
    public void Storm_of_Memories_casts_a_cheap_spell_from_the_graveyard_and_exiles_it(bool yes, int hand)
    {
        var game = Start(new Do(yes: yes));
        ObjectId[] all = [Dead(game, "Divination"), Dead(game, Trick("Dear", "{4}")), Dead(game, Bear), Dead(game, "Shock", P1)];
        Play(game, "Storm of Memories", "{2}{R}{R}{R}");
        Assert.Equal(("Exile,Graveyard,Graveyard,Graveyard", hand), (Zones(game, all), Hand(game)));
    }

    [Fact]
    public void Storm_of_Memories_is_copied_for_each_spell_before_it_and_takes_what_chance_gives()
    {
        var first = new HashSet<string>();
        for (var toss = 0; toss < 10; toss++)
        {
            var game = Start();
            for (var i = 0; i < toss; i++) game.Rng.Next();
            Cast(game, Bear);
            ObjectId[] all = [Dead(game, "Divination"), Dead(game, "Shock"), Dead(game, "Opt")];
            Cast(game, "Storm of Memories");
            Assert.Equal((2, 1), (all.Count(x => In(game, x) == Zone.Exile), all.Count(x => In(game, x) == Zone.Graveyard)));
            first.Add(Names(game, all.Where(x => In(game, x) == Zone.Graveyard)));
        }
        Assert.True(first.Count > 1);
    }

    [Theory]
    [InlineData("A|B|C", "Exile,Exile,Exile,Battlefield")]
    [InlineData("A", "Exile,Battlefield,Battlefield,Battlefield")]
    public void Barrier_Breach_exiles_up_to_three_enchantments(string wants, string zones)
    {
        var (game, offers) = Watched(new Do(wants));
        var all = new[] { "A", "B", "C", "D" }.Select(x => Put(game, Charm(x), x == "B" ? P0 : P1)).ToArray();
        Put(game, Relic(), P1);
        Play(game, "Barrier Breach", "{2}{G}");
        Assert.Equal(("A,B,C,D", zones), (offers[0], Zones(game, all)));
        Pay(game, Held(game, "Barrier Breach"), "{2}", "cycling");
        Assert.Equal((1, 2), (Hand(game), Buried(game)));
    }

    [Fact]
    public void Ashes_to_Ashes_exiles_two_nonartifact_creatures_for_five_damage()
    {
        var (game, offers) = Watched(new Do("A|B"));
        var ashes = Held(game, "Ashes to Ashes");
        var one = Put(game, Creature("A"), P1);
        Put(game, Thing("Myr", "{2}", "Artifact", "Creature"), P1);
        Assert.False(CanCast(game, ashes));
        var two = Put(game, Creature("B"), P0);
        var three = Put(game, Creature("C"), P1);
        Take(game, ashes, "{1}{B}{B}");
        Assert.Equal(("A,B,C", "Exile,Exile,Battlefield", 15), (offers.Last(), Zones(game, one, two, three), Life(game)));
    }

    [Theory]
    [InlineData("Foe|Trick|Idle", "Exile,Exile", 1, true)]
    [InlineData("Foe|Idle", "Exile,Graveyard", 1, true)]
    [InlineData("Foe|Trick|Idle", "Exile,Exile", 0, false)]
    public void Rise_of_Extus_exiles_a_creature_and_a_spell_card_and_learns(string wants, string zones, int drawn, bool learns)
    {
        var (game, offers) = Watched(new Do(wants, yes: learns, few: true));
        var (foe, trick) = (Put(game, Creature("Foe"), P1), Dead(game, Trick("Trick"), P1));
        Dead(game, Creature("Corpse"), P1);
        Dead(game, Trick("Mine", type: "Sorcery"));
        var idle = Held(game, Creature("Idle"));
        if (!wants.Contains("Trick")) game.MoveToZone(trick, Zone.Library);
        if (!wants.Contains("Trick")) game.MoveToZone(game.Find("Mine").Id, Zone.Library);
        Take(game, "Rise of Extus", "{4}{W}{B}");
        Assert.Equal(wants.Contains("Trick") ? zones : "Exile,Library", Zones(game, foe, trick));
        Assert.Equal((learns ? Zone.Graveyard : Zone.Hand, 40 - drawn), (In(game, idle), Library(game) - (wants.Contains("Trick") ? 0 : 1)));
        if (wants.Contains("Trick")) Assert.Equal("Mine,Trick", offers[1]);
    }

    [Theory]
    [InlineData("Corpse", Zone.Exile)]
    [InlineData("", Zone.Graveyard)]
    public void Rotten_Reunion_makes_a_zombie_that_decays(string wants, Zone zone)
    {
        var game = Start(new Do(wants, few: true));
        var corpse = Dead(game, Creature("Corpse"), P1);
        if (wants == "") game.MoveToZone(corpse, Zone.Hand);
        var reunion = Play(game, "Rotten Reunion", "{B}");
        Assert.Equal(wants == "" ? Zone.Hand : zone, In(game, corpse));
        var zombie = Tokens(game).Single().Id;
        Assert.Equal("2/2 Black Creature Zombie", Looks(game, zombie));
        Take(game, reunion, "{1}{B}", FromGraveyard);
        Assert.Equal((Zone.Exile, 2), (In(game, reunion), Tokens(game).Count));
        var foe = Put(game, Creature("Foe"), P1);
        Next(game, P1);
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers })
            Combat(game, step, [foe], (zombie, foe));
        Assert.False(game.State.Object(zombie).Blocks(foe));
        Next(game, P0);
        Fight(game, [zombie]);
        Assert.Equal((18, 1), (Life(game, P1), Tokens(game).Count));
    }

    [Fact]
    public void Cry_of_the_Carnarium_exiles_what_dies_and_died_this_turn()
    {
        var game = Start();
        var old = Put(game, Creature("Old"), P1);
        Dies(game, old);
        Next(game, P0);
        var (died, spare, big, small) = (Put(game, Creature("Died"), P1), Put(game, Relic(), P1), Put(game, Creature("Big", 3, 3), P0), Put(game, Creature("Small", 1, 2), P1));
        var tossed = Dead(game, Creature("Tossed"));
        Dies(game, died);
        Dies(game, spare);
        Play(game, "Cry of the Carnarium", "{1}{B}{B}");
        Assert.Equal("Graveyard,Exile,Graveyard,Battlefield,Exile,Graveyard", Zones(game, old, died, spare, big, small, tossed));
        var late = Put(game, Creature("Late", 2, 2), P1);
        Assert.Equal(("1/1", "2/2"), (PT(game, big), PT(game, late)));
        Dies(game, late);
        Assert.Equal(Zone.Exile, In(game, late));
        Next(game, P1);
        Assert.Equal("3/3", PT(game, big));
        Dies(game, big);
        Assert.Equal(Zone.Graveyard, In(game, big));
    }

    [Fact]
    public void Honor_the_Fallen_exiles_creature_cards_from_both_graveyards_for_life()
    {
        var game = Start();
        ObjectId[] all = [Dead(game, Bear), Dead(game, Bear, P1), Dead(game, Bear, P1), Dead(game, Trick("Any"), P1), Put(game, Bear, P1)];
        Play(game, "Honor the Fallen", "{1}{W}");
        Assert.Equal(("Exile,Exile,Exile,Graveyard,Battlefield", 23), (Zones(game, all), Life(game)));
    }

    [Fact]
    public void Worldfire_leaves_one_life_each_and_nothing_else()
    {
        var game = Start();
        ObjectId[] all = [Put(game, Bear, P0), Put(game, "Darksteel Citadel", P1), Held(game, Bear), Held(game, Bear, P1), Dead(game, Bear), Dead(game, Bear, P1), Put(game, Charm(), P1)];
        game.Tap(all[1]);
        var fire = Play(game, "Worldfire", "{6}{R}{R}{R}");
        Assert.All(all, x => Assert.Equal(Zone.Exile, In(game, x)));
        Assert.Equal((Zone.Graveyard, 1, 1, 40), (In(game, fire), Life(game), Life(game, P1), Library(game, P1)));
    }

    [Theory]
    [InlineData("P1")]
    [InlineData("P0")]
    public void Identity_Crisis_empties_the_hand_and_graveyard_of_one_player(string who)
    {
        var game = Start(new Do(who));
        ObjectId[] all = [Held(game, Bear), Dead(game, Bear), Held(game, Bear, P1), Held(game, "Forest", P1), Dead(game, Bear, P1)];
        Play(game, "Identity Crisis", "{2}{W}{W}{B}{B}");
        Assert.Equal(who == "P1" ? "Hand,Graveyard,Exile,Exile,Exile" : "Exile,Exile,Hand,Hand,Graveyard", Zones(game, all));
    }

    [Theory]
    [InlineData("{U}{U}", 2, 2)]
    [InlineData("{U}{U}{1}{1}", 2, 0)]
    [InlineData("{U}{U}", 0, 0)]
    public void Waterbenders_Restoration_exiles_x_creatures_until_the_end_step(string mana, int x, int tapped)
    {
        var (game, offers) = Watched(new Do("Rock|A|Stolen", number: x));
        var (one, stolen, kept) = (Put(game, Creature("A"), P0), Put(game, Creature("Stolen"), P1), Put(game, Creature("Kept"), P0));
        game.Emit(new ControlChanged(stolen, P0));
        Put(game, Creature("Foe"), P1);
        if (tapped == 0) foreach (var id in new[] { one, stolen, kept }) game.Tap(id);
        ObjectId[] rocks = [Put(game, Relic("Rock"), P0), Put(game, Relic("Rock"), P0)];
        if (tapped == 0) foreach (var id in rocks) game.Tap(id);
        Take(game, "Waterbender's Restoration", mana);
        Assert.Equal(x == 0 ? "Battlefield,Battlefield,Battlefield" : "Exile,Exile,Battlefield", Zones(game, one, stolen, kept));
        if (tapped > 0) Assert.Equal([true, true, false], rocks.Append(kept).Select(r => Tapped(game, r)));
        if (x == 0) return;
        Assert.Contains("A,Kept,Stolen", offers);
        Begin(game, Step.End);
        Assert.Equal((P0, P1, false), (Whose(game, one), Whose(game, stolen), Tapped(game, one)));
        Assert.Equal("Battlefield,Battlefield,Battlefield", Zones(game, one, stolen, kept));
    }

    [Theory]
    [InlineData(2, "Exile,Exile,Battlefield")]
    [InlineData(1, "Exile,Battlefield,Battlefield")]
    public void Vengeful_Dreams_exiles_as_many_attackers_as_cards_discarded(int x, string zones)
    {
        var game = Start(new Do("Cheap|Dear|One|Two", number: x));
        var them = Raid(game);
        var cards = new[] { "One", "Two", "Three" }.Select(c => Held(game, Creature(c))).ToArray();
        Take(game, "Vengeful Dreams", "{W}{W}");
        Assert.Equal((zones, x), (Zones(game, them[..3]), cards.Count(c => In(game, c) == Zone.Graveyard)));
        Assert.Equal("Battlefield,Battlefield", Zones(game, them[3..]));
    }

    [Theory]
    [InlineData("One|Mine|Two", "Exile,Exile,Battlefield,Graveyard,Graveyard")]
    [InlineData("Mine|One|Mine2", "Graveyard,Graveyard,Battlefield,Exile,Exile")]
    public void Rats_Feast_takes_its_cards_from_a_single_graveyard(string wants, string zones)
    {
        var game = Start(new Do(wants, number: 2));
        ObjectId[] all = [Dead(game, Creature("One"), P1), Dead(game, Trick("Two"), P1), Put(game, Bear, P1), Dead(game, Creature("Mine")), Dead(game, Creature("Mine2"))];
        Take(game, "Rats' Feast", "{2}{B}");
        Assert.Equal(zones, Zones(game, all));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Liberate_brings_the_creature_back_at_the_next_end_step(bool late)
    {
        var (game, offers) = Watched(new Do("Mine"));
        var mine = Put(game, Creature("Mine"), P1);
        Put(game, Creature("Foe"), P1);
        Put(game, Creature("Other"), P0);
        game.Emit(new ControlChanged(mine, P0));
        Count(game, mine, "+1/+1", 1);
        game.Tap(mine);
        if (late) Begin(game, Step.End);
        Play(game, "Liberate", "{1}{W}");
        Assert.Equal(("Mine,Other", Zone.Exile), (offers[0], In(game, mine)));
        if (late) Next(game, P1);
        Assert.Equal(Zone.Exile, In(game, mine));
        Begin(game, Step.End, late ? P1 : P0);
        Assert.Equal((Zone.Battlefield, P1, 0, false), (In(game, mine), Whose(game, mine), Counters(game, mine), Tapped(game, mine)));
    }

    [Theory]
    [InlineData("Mine", "Exile,Graveyard,Battlefield", "Battlefield,Graveyard,Battlefield")]
    [InlineData("Relic", "Graveyard,Graveyard,Exile", "Graveyard,Graveyard,Battlefield")]
    public void Explosive_Getaway_saves_one_from_four_damage(string wants, string now, string then)
    {
        var (game, offers) = Watched(new Do(wants));
        ObjectId[] all = [Put(game, Creature("Mine", 2, 2), P0), Put(game, Creature("Foe", 4, 4), P1), Put(game, Relic(), P1)];
        var tough = Put(game, Creature("Tough", 5, 5), P1);
        Put(game, Charm(), P1);
        Play(game, "Explosive Getaway", "{3}{R}{W}");
        Assert.Equal(("Foe,Mine,Relic,Tough", now, 4, 20), (offers[0], Zones(game, all), Damage(game, tough), Life(game, P1)));
        Begin(game, Step.End);
        Assert.Equal(then, Zones(game, all));
    }

    [Theory]
    [InlineData("Divination", true, 2, 0)]
    [InlineData("Divination", false, 0, 0)]
    [InlineData("Foe", true, 0, 1)]
    public void Reenact_the_Crime_casts_a_copy_of_a_card_buried_this_turn(string wants, bool yes, int drawn, int tokens)
    {
        var (game, offers) = Watched(new Do(wants, yes: yes));
        Dead(game, Trick("Old"), P1);
        Next(game, P0);
        ObjectId[] all = [Dead(game, "Divination", P1), Put(game, Creature("Foe", 5, 5), P1), Dead(game, "Forest", P1), Dead(game, Trick("Mine"))];
        Dies(game, all[1]);
        Play(game, "Reenact the Crime", "{1}{U}{U}{U}");
        Assert.Equal(("Divination,Foe,Mine", drawn, tokens), (offers[0], Hand(game), Tokens(game).Count));
        Assert.Equal(wants == "Foe" ? "Graveyard,Exile,Graveyard,Graveyard" : "Exile,Graveyard,Graveyard,Graveyard", Zones(game, all));
        if (tokens > 0) Assert.Equal("5/5", PT(game, Tokens(game)[0].Id));
    }

    [Theory]
    [InlineData(2, "One,Two", true)]
    [InlineData(3, "Mine,One,Two", false)]
    public void Lay_Down_Arms_reaches_as_far_as_your_plains(int plains, string offered, bool theirs)
    {
        var (game, offers) = Watched(new Do(theirs ? "Two" : "Mine"));
        foreach (var x in Lands(game, "Plains", plains)) game.Tap(x);
        Lands(game, "Plains", 5, P1);
        game.Tap(Put(game, "Forest"));
        Put(game, Creature("One", cost: "{W}"), P1);
        var two = Put(game, Creature("Two", cost: "{1}{W}"), P1);
        var mine = Put(game, Creature("Mine", cost: "{2}{W}"), P0);
        Put(game, Creature("Four", cost: "{3}{W}"), P1);
        Play(game, "Lay Down Arms", "{W}");
        Assert.Equal((offered, theirs ? (20, 23) : (23, 20)), (offers[0], (Life(game), Life(game, P1))));
        Assert.Equal(Zone.Exile, In(game, theirs ? two : mine));
    }

    [Fact]
    public void March_of_Otherworldly_Light_is_cheaper_for_white_cards_exiled()
    {
        var (game, offers) = Watched(new Do("White|Big", number: 4));
        Lay(game);
        ObjectId[] cards = [Held(game, Trick("White", "{W}")), Held(game, Trick("White", "{2}{W}")), Held(game, Trick("Green", "{G}"))];
        Take(game, "March of Otherworldly Light", "{W}");
        Assert.Equal(("Exile,Exile,Hand", Zone.Exile), (Zones(game, cards), In(game, game.Find("Big").Id)));
        Assert.Contains("Big,Dove,Engine,Fence,Flame,Gold,Jay,Pact,Raven,Relic,Small,Smuggler's Copter,Thick,Wall", offers);
    }

    [Fact]
    public void March_of_Otherworldly_Light_reaches_as_far_as_x_paid_in_mana()
    {
        var (game, offers) = Watched(new Do("Flame", number: 1, few: true));
        Lay(game);
        Take(game, "March of Otherworldly Light", "{1}{W}");
        Assert.Equal(("Flame,Jay,Wall", Zone.Exile), (offers[0], In(game, game.Find("Flame").Id)));
    }

    [Fact]
    public void Calamity_of_the_Titans_exiles_what_costs_less_than_the_card_revealed()
    {
        var game = Start(new Do("Golem"));
        Lay(game);
        var calamity = Held(game, "Calamity of the Titans");
        Held(game, Creature("Green", cost: "{8}{G}"));
        Held(game, Relic("Statue", "{9}"));
        Assert.False(Offered(game, calamity, -1, "{6}"));
        var golem = Held(game, Creature("Golem", cost: "{4}"));
        Assert.False(Offered(game, calamity, -1, "{1}{W}{W}{W}{W}{W}"));
        Take(game, calamity, "{6}");
        Assert.Equal(Zone.Hand, In(game, golem));
        Assert.Equal("Big,Relic,Engine,Flame,Pact,Smuggler's Copter,Mutavault,Plains", Left(game));
        Assert.Contains(game.Log.OfType<Revealed>(), x => x.Objects.Contains(golem));
    }

    [Theory]
    [InlineData(3, true)]
    [InlineData(3, false)]
    [InlineData(2, true)]
    public void Flawless_Forgery_casts_a_copy_from_their_graveyard_and_one_more_for_a_casualty(int power, bool pays)
    {
        var (game, offers) = Watched(new Do("Beast|Divination", pays ? null : "casualty"));
        var beast = Put(game, Creature("Beast", power, 3), P0);
        ObjectId[] all = [Dead(game, "Divination", P1), Dead(game, Bear, P1), Dead(game, "Divination")];
        var forgery = Play(game, "Flawless Forgery", "{3}{U}{U}");
        Assert.Equal((2, power == 3 && pays ? Zone.Graveyard : Zone.Battlefield, Zone.Graveyard), (Hand(game), In(game, beast), In(game, forgery)));
        Assert.Equal(("Exile,Graveyard,Graveyard", "Divination"), (Zones(game, all), offers[0]));
    }

    [Fact]
    public void Flawless_Forgery_copied_for_a_casualty_may_take_another_card()
    {
        var game = Start(new Another("Divination|Beast|Shock"));
        Put(game, Creature("Beast", 3, 3), P0);
        ObjectId[] all = [Dead(game, "Divination", P1), Dead(game, "Divination", P1)];
        Play(game, "Flawless Forgery", "{3}{U}{U}");
        Assert.Equal(("Exile,Exile", 4), (Zones(game, all), Hand(game)));
    }

    [Theory]
    [InlineData(5, "Exile,Exile,Battlefield")]
    [InlineData(6, "Battlefield,Exile,Battlefield")]
    public void Fiery_Annihilation_takes_a_piece_of_gear_and_exiles_what_would_die(int toughness, string zones)
    {
        var (game, offers) = Watched(new Do("Foe|Shuko"));
        ObjectId[] all = [Put(game, Creature("Foe", 2, toughness), P1), Put(game, "Shuko", P1), Put(game, "Bonesplitter", P1)];
        Attach(game, all[1], all[0]);
        Play(game, "Fiery Annihilation", "{2}{R}");
        Assert.Equal(zones, Zones(game, all));
        Assert.DoesNotContain(offers, x => x.Contains("Bonesplitter"));
        if (toughness < 6) return;
        Dies(game, all[0]);
        Assert.Equal(Zone.Exile, In(game, all[0]));
    }

    [Fact]
    public void Fiery_Annihilation_burns_a_creature_without_gear()
    {
        var game = Start();
        var foe = Put(game, Creature("Foe"), P1);
        Cast(game, "Fiery Annihilation");
        Assert.Equal(Zone.Exile, In(game, foe));
    }

    [Fact]
    public void Release_to_Memory_makes_a_spirit_for_each_creature_card()
    {
        var game = Start();
        ObjectId[] all = [Dead(game, Bear, P1), Dead(game, Bear, P1), Dead(game, Trick("Any"), P1), Dead(game, Bear)];
        Play(game, "Release to Memory", "{3}{W}");
        Assert.Equal("Exile,Exile,Exile,Graveyard", Zones(game, all));
        Assert.Equal(["1/1 Colorless Creature Spirit", "1/1 Colorless Creature Spirit"], Tokens(game).Select(x => Looks(game, x.Id)));
    }

    [Theory]
    [InlineData(3, 1)]
    [InlineData(1, 0)]
    public void Go_Blank_exiles_the_discarded_cards_too(int held, int left)
    {
        var game = Start(new Do("P1"));
        for (var i = 0; i < held; i++) Held(game, Bear, P1);
        Dead(game, Bear, P1);
        var mine = Dead(game, Bear);
        Play(game, "Go Blank", "{2}{B}");
        Assert.Equal((left, 0, held - left + 1, Zone.Graveyard), (Hand(game, P1), Buried(game, P1), game.State.Objects.Values.Count(x => x.Zone == Zone.Exile), In(game, mine)));
    }

    [Fact]
    public void Legions_to_Ashes_takes_their_tokens_of_that_name_alone()
    {
        var (game, offers) = Watched(new Do("Twin"));
        var twin = Put(game, Creature("Twin"), P1);
        Put(game, "Plains", P1);
        Next(game, P1);
        Cast(game, "Multiversal Incursion", P1);
        Next(game, P0);
        var other = Put(game, Creature("Twin"), P1);
        Put(game, Creature("Mine"), P0);
        Assert.Single(Tokens(game, P1));
        game.MoveToZone(twin, Zone.Hand);
        game.MoveToZone(twin, Zone.Battlefield);
        game.MoveToZone(other, Zone.Hand);
        Play(game, "Legions to Ashes", "{1}{W}{B}");
        Assert.Equal(("Twin,Twin", Zone.Exile, 0), (offers[0], In(game, twin), Tokens(game, P1).Count));
    }

    [Fact]
    public void Legions_to_Ashes_spares_cards_and_your_own_tokens()
    {
        var game = Start(new Do("Soldier"));
        Cast(game, "Raise the Alarm");
        Cast(game, "Raise the Alarm", P1);
        var card = Put(game, Creature("Twin"), P1);
        var name = Tokens(game, P1)[0].Card.Name;
        Cast(game, "Legions to Ashes");
        Assert.Equal((2, 0, Zone.Battlefield, "Soldier"), (Tokens(game).Count, Tokens(game, P1).Count, In(game, card), name));
        var (one, two) = (Put(game, Creature("Pair"), P1), Put(game, Creature("Pair"), P1));
        game.MoveToZone(card, Zone.Hand);
        Cast(game, "Legions to Ashes");
        Assert.Single(new[] { one, two }, x => In(game, x) == Zone.Battlefield);
    }

    [Fact]
    public void Grip_of_Desolation_is_colorless_and_exiles_a_creature_and_a_land()
    {
        var game = Start(new Do("Foe|Land"));
        var grip = Held(game, "Grip of Desolation");
        var foe = Put(game, Creature("Foe"), P1);
        Assert.False(CanCast(game, grip));
        var (land, other) = (Land(game, "Land", P1), Land(game, "Other", P1));
        Assert.Empty(Now(game, grip).Colors);
        Take(game, grip, "{4}{B}{B}");
        Assert.Equal("Exile,Exile,Battlefield", Zones(game, foe, land, other));
    }

    [Fact]
    public void Soul_Nova_exiles_an_attacker_with_its_equipment()
    {
        var (game, offers) = Watched(new Do("Dear"));
        ObjectId[] gear = [Put(game, "Bonesplitter", P1), Put(game, "Shuko", P0), Put(game, "Leonin Scimitar", P1)];
        var them = Raid(game);
        Attach(game, gear[0], them[1]);
        Attach(game, gear[1], them[1]);
        Attach(game, gear[2], them[0]);
        offers.Clear();
        Play(game, "Soul Nova", "{3}{W}{W}");
        Assert.Equal(("Cheap,Dear,Weak", "Battlefield,Exile", "Exile,Exile,Battlefield"), (offers[0], Zones(game, them[..2]), Zones(game, gear)));
    }

    [Theory]
    [InlineData("P0")]
    [InlineData("P1")]
    public void Beacon_of_Tomorrows_gives_a_turn_and_goes_back_into_the_library(string who)
    {
        var game = Start(new Do(who));
        var beacon = Play(game, "Beacon of Tomorrows", "{6}{U}{U}");
        Assert.Equal((who == "P0" ? P0 : P1, Zone.Library, 41), (Assert.Single(game.ExtraTurns), In(game, beacon), Library(game)));
    }

    [Theory]
    [InlineData(true, 4, 5, 2)]
    [InlineData(false, 0, 0, 2)]
    public void Smell_Fear_proliferates_before_the_fight(bool foe, int mine, int theirs, int poison)
    {
        var (game, offers) = Watched(new Do("Mine|Foe|P1"));
        var (one, other) = (Put(game, Creature("Mine", 3, 9), P0), Put(game, Creature("Foe", 4, 9), P1));
        Count(game, one, "+1/+1", 1);
        game.Emit(new PoisonChanged(P1, 1));
        if (!foe) game.MoveToZone(other, Zone.Hand);
        Play(game, "Smell Fear", "{1}{G}");
        Assert.Equal((2, poison, mine, theirs), (Counters(game, one), game.P1().Poison, Damage(game, one), foe ? Damage(game, other) : 0));
    }

    [Theory]
    [InlineData("Pit Fight", "{1}{R}", "Mine|Foe", "Grown,Mine,Other;Foe,Grown,Other", "4,3,0")]
    [InlineData("Pit Fight", "{1}{G}", "Mine|Other", "Grown,Mine,Other;Foe,Grown,Other", "1,0,3")]
    [InlineData("Mutant's Prey", "{G}", "Grown|Foe", ";", "0,6,0")]
    [InlineData("Blood Feud", "{4}{R}{R}", "Foe|Foe2", "Foe,Foe2,Grown,Mine,Other;Foe2,Grown,Mine,Other", "0,2,0")]
    public void Two_creatures_fight(string card, string mana, string wants, string offered, string damage)
    {
        var (game, offers) = Watched(new Do(wants));
        ObjectId[] all = [Put(game, Creature("Mine", 3, 9), P0), Put(game, Creature("Foe", 4, 9), P1), Put(game, Creature("Other", 1, 9), P0)];
        var grown = Put(game, Creature("Grown", 5, 9), P0);
        Count(game, grown, "+1/+1", 1);
        if (card == "Blood Feud") Put(game, Creature("Foe2", 2, 9), P1);
        if (card == "Mutant's Prey")
        {
            Count(game, Put(game, Creature("His", 1, 9), P1), "+1/+1", 1);
            Count(game, all[0], "charge", 1);
        }
        Take(game, card, mana);
        Assert.Equal(damage, string.Join(",", all.Select(x => Damage(game, x))));
        if (offered != ";") Assert.Equal(offered.Split(';'), offers);
        if (card == "Mutant's Prey") Assert.Equal(("Foe,His", 4), (offers.Last(), Damage(game, grown)));
        if (card == "Blood Feud") Assert.Equal(4, Damage(game, game.Find("Foe2").Id));
    }

    [Fact]
    public void Mutants_Prey_needs_a_grown_creature_of_yours()
    {
        var game = Start();
        var mine = Put(game, Bear, P0);
        var foe = Put(game, Bear, P1);
        Count(game, foe, "+1/+1", 1);
        var prey = Held(game, "Mutant's Prey");
        Assert.False(CanCast(game, prey));
        Count(game, mine, "+1/+1", 1);
        Assert.True(CanCast(game, prey));
    }

    [Fact]
    public void Dissension_in_the_Ranks_turns_two_blockers_on_each_other()
    {
        var (game, offers) = Watched(new Do("One|Two"));
        var (a, b) = (Put(game, Creature("A", 1, 9), P0), Put(game, Creature("B", 1, 9), P0));
        var (one, two, idle) = (Put(game, Creature("One", 2, 9), P1), Put(game, Creature("Two", 3, 9), P1), Put(game, Creature("Idle", 3, 9), P1));
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers, Step.DeclareBlockers })
            Combat(game, step, [a, b], (one, a), (two, b));
        offers.Clear();
        Play(game, "Dissension in the Ranks", "{3}{R}{R}");
        Assert.Equal(("One,Two", 3, 2, 0, 0), (offers[0], Damage(game, one), Damage(game, two), Damage(game, a), Damage(game, idle)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Bridgeworks_Battle_grows_a_creature_before_it_fights(bool fights)
    {
        var (game, offers) = Watched(new Do("Mine|Foe"));
        var (mine, foe) = (Put(game, Creature("Mine", 2, 2), P0), Put(game, Creature("Foe", 3, 9), P1));
        Put(game, Creature("Other"), P0);
        if (!fights) game.MoveToZone(foe, Zone.Hand);
        Take(game, "Bridgeworks Battle // Tanglespan Bridgeworks", "{2}{G}");
        Assert.Equal((Zone.Battlefield, "4/4", fights ? 3 : 0, fights ? 4 : 0), (In(game, mine), PT(game, mine), Damage(game, mine), fights ? Damage(game, foe) : 0));
        Assert.Equal("Mine,Other", offers[0]);
        if (fights) return;
        Next(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Theory]
    [InlineData(true, 17)]
    [InlineData(false, 20)]
    public void Tanglespan_Bridgeworks_enters_untapped_for_three_life(bool pays, int life)
    {
        var game = Start(new Do(yes: pays));
        var land = Held(game, "Bridgeworks Battle // Tanglespan Bridgeworks");
        Pool(game, "");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<PlayLand>().Single(x => x.Card == land && x.Back), P0);
        Settle(game);
        Assert.Equal((Zone.Battlefield, !pays, life), (In(game, land), Tapped(game, land), Life(game)));
        Assert.Equal("G", TapsFor(game, land));
    }

    [Theory]
    [InlineData(2, 0, 2, "Graveyard,Battlefield")]
    [InlineData(1, 1, 1, "Graveyard,Battlefield")]
    [InlineData(0, 3, 0, "Graveyard,Graveyard")]
    public void Cataclysmic_Prospecting_makes_treasures_for_desert_mana(int deserts, int others, int treasures, string zones)
    {
        var game = Start();
        ObjectId[] all = [Put(game, Creature("Two", 2, 2), P1), Put(game, Creature("Three", 3, 3), P0)];
        Lands(game, "Sunscorched Desert", deserts);
        Settle(game);
        var life = Life(game, P1);
        foreach (var x in game.State.Battlefield.Where(x => x.Card.Types.Contains("Land"))) game.Emit(new Untapped(x.Id));
        Lands(game, "Plains", others);
        Take(game, "Cataclysmic Prospecting", "{R}{R}");
        Assert.Equal((treasures, zones, life), (Tokens(game).Count(x => x.Card.Name == "Treasure" && x.Tapped), Zones(game, all), Life(game, P1)));
    }

    [Theory]
    [InlineData(2, "Foe")]
    [InlineData(0, "Jace Beleren")]
    public void Tundra_Fumarole_gives_mana_back_for_snow_that_lasts_the_turn(int snow, string wants)
    {
        var (game, offers) = Watched(new Do(wants));
        var (foe, jace) = (Put(game, Creature("Foe", 4, 5), P1), Put(game, "Jace Beleren", P1));
        Count(game, jace, "loyalty", 2);
        Lands(game, "Snow-Covered Mountain", snow);
        Lands(game, "Mountain", 3 - snow);
        Take(game, "Tundra Fumarole", "", settle: false);
        Settle(game);
        void Empty() => typeof(Game).GetMethod("EmptyPools", Hidden).Invoke(game, null);
        Empty();
        Assert.Equal(("Foe,Jace Beleren", snow, snow), (offers[0], Pooled(game), game.P0().Pool.Total - Colors.All.Sum(c => game.P0().Pool.Of(c))));
        Assert.Equal(wants == "Foe" ? (4, 5) : (0, 1), (Damage(game, foe), Counters(game, jace, "loyalty")));
        Next(game, P1);
        Empty();
        Assert.Equal(0, Pooled(game));
    }

    [Fact]
    public void Borrowing_100_000_Arrows_counts_their_tapped_creatures()
    {
        var game = Start();
        foreach (var x in new[] { Put(game, Bear, P1), Put(game, Bear, P1), Put(game, Relic(), P1), Put(game, Bear, P0) }) game.Tap(x);
        Put(game, Bear, P1);
        Play(game, "Borrowing 100,000 Arrows", "{2}{U}");
        Assert.Equal((2, 0), (Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 2)]
    public void Face_Yourself_copies_their_creatures_for_a_turn_or_with_a_planeswalker_for_good(bool walker, int left)
    {
        var game = Start(new Do("P1"));
        Put(game, Creature("Foe", 5, 5), P1);
        Put(game, "Drudge Skeletons", P1);
        Put(game, Relic(), P1);
        Put(game, Creature("Mine"), P0);
        if (walker) Put(game, "Jace Beleren"); else Put(game, "Jace Beleren", P1);
        Play(game, "Face Yourself", "{5}{R}{R}");
        Assert.Equal(["Drudge Skeletons 1/1 True", "Foe 5/5 True"], Tokens(game).Select(x => $"{x.Card.Name} {PT(game, x.Id)} {Has(game, x.Id, "Haste")}").Order());
        Assert.False(Has(game, game.Find("Foe").Id, "Haste"));
        Begin(game, Step.End);
        Assert.Equal((left, 1), (Tokens(game).Count, On(game, "Foe", P1)));
    }

    [Theory]
    [InlineData("Battle Hymn", "{1}{R}", 2)]
    [InlineData("Dragon's Desire", "{2}{R}{R}", 3)]
    [InlineData("Mana Geyser", "{3}{R}{R}", 4)]
    public void Red_mana_is_added_for_each(string card, string mana, int red)
    {
        var game = Start();
        for (var i = 0; i < 2; i++) Put(game, Bear, P0);
        Put(game, Bear, P1);
        for (var i = 0; i < 3; i++) Put(game, Relic(), P1);
        Put(game, Relic(), P0);
        foreach (var x in Lands(game, "Plains", 4, P1)) game.Tap(x);
        Put(game, "Plains", P1);
        game.Tap(Put(game, "Plains"));
        Play(game, card, mana);
        Assert.Equal((red, red), (Pooled(game), game.P0().Pool.Of(Color.Red)));
    }

    [Fact]
    public void Second_Harvest_doubles_every_kind_of_token_of_yours()
    {
        var game = Start();
        Lands(game, "Forest", 2);
        Cast(game, "Raise the Alarm");
        Cast(game, "Brass's Bounty");
        Cast(game, "Raise the Alarm", P1);
        Put(game, Bear, P0);
        Count(game, Tokens(game)[0].Id, "+1/+1", 1);
        Take(game, "Second Harvest", "{2}{G}{G}");
        Assert.Equal((4, 4, 2, 1), (On(game, "Soldier"), On(game, "Treasure"), Tokens(game, P1).Count, On(game, "Test Bear")));
        Assert.Equal(["1/1", "1/1", "1/1", "2/2"], Tokens(game).Where(x => x.Card.Name == "Soldier").Select(x => PT(game, x.Id)).Order());
    }

    [Fact]
    public void Brasss_Bounty_makes_a_treasure_for_each_land()
    {
        var game = Start();
        foreach (var x in Lands(game, "Forest", 3)) game.Tap(x);
        Put(game, "Plains", P1);
        Play(game, "Brass's Bounty", "{6}{R}");
        Assert.Equal(3, On(game, "Treasure"));
        Take(game, Held(game, Trick("Any", "{W}{U}")), "");
        Assert.Equal(1, On(game, "Treasure"));
    }

    [Fact]
    public void Moogles_Valor_makes_moogles_that_are_indestructible_with_the_rest()
    {
        var game = Start();
        var (one, two, foe) = (Put(game, Bear, P0), Put(game, Bear, P0), Put(game, Bear, P1));
        Play(game, "Moogles' Valor", "{3}{W}{W}");
        var moogles = Tokens(game).Select(x => x.Id).ToArray();
        Assert.Equal(["1/2 White Creature Moogle", "1/2 White Creature Moogle"], moogles.Select(x => Looks(game, x)));
        Assert.All(moogles, x => Assert.True(Has(game, x, "Lifelink")));
        Assert.All(moogles.Append(one).Append(two), x => Assert.True(Has(game, x, "Indestructible")));
        Assert.False(Has(game, foe, "Indestructible"));
        Next(game, P1);
        Assert.False(Has(game, moogles[0], "Indestructible"));
    }

    [Theory]
    [InlineData(2, 1)]
    [InlineData(0, 3)]
    public void Mind_Sludge_discards_a_card_for_each_swamp(int swamps, int left)
    {
        var game = Start(new Do("P1"));
        foreach (var x in Lands(game, "Swamp", swamps).Append(Put(game, "Forest"))) game.Tap(x);
        Lands(game, "Swamp", 3, P1);
        for (var i = 0; i < 3; i++) Held(game, Bear, P1);
        Play(game, "Mind Sludge", "{4}{B}");
        Assert.Equal(left, Hand(game, P1));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Inventory_Management_hangs_what_you_like_on_your_creature(bool yes)
    {
        var game = Start(new Do("Mine", yes: yes));
        var (mine, foe) = (Put(game, Creature("Mine"), P0), Put(game, Creature("Foe"), P1));
        ObjectId[] gear = [Put(game, "Bonesplitter"), Put(game, "Holy Strength"), Put(game, "Shuko", P1)];
        Attach(game, gear[1], foe);
        Attach(game, gear[2], foe);
        var bolt = Held(game, "Shock", P1);
        Assert.True(CanCast(game, bolt, P1));
        var spell = Held(game, "Inventory Management");
        Take(game, spell, "{R}{W}", settle: false);
        Assert.False(CanCast(game, bolt, P1));
        Settle(game);
        Assert.True(CanCast(game, bolt, P1));
        Assert.Equal(yes ? ("5/4", "3/2") : ("2/2", "4/4"), (PT(game, mine), PT(game, foe)));
    }

    [Fact]
    public void Inventory_Management_cant_hang_an_aura_where_it_may_not_be()
    {
        var game = Start(new Do("Guarded"));
        var guarded = Put(game, Creature("Guarded") with { Keywords = ["Shroud"] }, P0);
        var plain = Put(game, Creature("Plain"), P0);
        var aura = Put(game, "Holy Strength");
        Attach(game, aura, plain);
        Cast(game, "Inventory Management");
        Assert.Equal(("3/4", "2/2"), (PT(game, guarded), PT(game, plain)));
    }

    [Fact]
    public void Doubling_Chant_finds_a_card_for_each_creature_of_yours()
    {
        var game = Start(new Do("A|B"));
        Put(game, Creature("A"), P0);
        Put(game, Creature("A"), P0);
        Put(game, Creature("B"), P0);
        Put(game, Creature("C"), P1);
        ObjectId[] all = [.. new[] { "A", "A", "A", "B", "C" }.Select(x => Top(game, Creature(x)))];
        var top = game.P0().Library.Take(45).ToList();
        Play(game, "Doubling Chant", "{5}{G}");
        Assert.Equal((4, 2, 0, 42), (On(game, "A"), On(game, "B"), On(game, "C"), Library(game)));
        Assert.NotEqual(top.Where(x => In(game, x) == Zone.Library), game.P0().Library);
    }

    [Fact]
    public void Lasting_Fayth_makes_a_hero_as_big_as_your_lands_and_leaves_the_city_to_be_played()
    {
        var game = Start();
        foreach (var x in Lands(game, "Forest", 3)) game.Tap(x);
        Put(game, "Plains", P1);
        var city = Held(game, "Zanarkand, Ancient Metropolis // Lasting Fayth");
        Take(game, city, "{4}{G}{G}", Game.BackFaceCast);
        var hero = Tokens(game).Single().Id;
        Assert.Equal(("4/4 Colorless Creature Hero", 3, Zone.Exile), (Looks(game, hero), Counters(game, hero), In(game, city)));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<PlayLand>().Single(x => x.Card == city), P0);
        Settle(game);
        Assert.Equal((Zone.Battlefield, true), (In(game, city), Tapped(game, city)));
        Assert.Equal("G", TapsFor(game, city));
    }

    [Fact]
    public void Multiversal_Incursion_copies_each_nontoken_creature_without_its_legend()
    {
        var game = Start();
        var hero = Put(game, Legend("Hero", 3, 4), P0);
        Cast(game, "Raise the Alarm");
        Put(game, Creature("Foe"), P1);
        Put(game, Relic(), P0);
        Play(game, "Multiversal Incursion", "{5}{U}{U}");
        Assert.Equal((2, 2, 0, Zone.Battlefield, 3), (On(game, "Hero"), On(game, "Soldier"), On(game, "Foe"), In(game, hero), Tokens(game).Count));
        var copy = Tokens(game).Single(x => x.Card.Name == "Hero").Id;
        Assert.Equal(("3/4", false, true), (PT(game, copy), Now(game, copy).Supertypes.Contains("Legendary"), Now(game, hero).Supertypes.Contains("Legendary")));
    }

    [Theory]
    [InlineData("{1}{U}{U}", -1, 1)]
    [InlineData("{4}{G}{U}", Game.CleaveCast, 3)]
    public void Winged_Portent_counts_fliers_or_cleaved_every_creature(string mana, int way, int drawn)
    {
        var game = Start();
        Put(game, With("Flying", Creature("Bird")), P0);
        Put(game, Bear, P0);
        Put(game, Bear, P0);
        Put(game, With("Flying", Creature("Their Bird")), P1);
        Take(game, "Winged Portent", mana, way);
        Assert.Equal(drawn, Hand(game));
    }

    [Theory]
    [InlineData("Elf", 2)]
    [InlineData("Bear", 1)]
    public void Distant_Melody_counts_your_permanents_of_the_chosen_type(string says, int drawn)
    {
        var game = Start(new Do(says: says));
        Put(game, Creature("One", type: "Elf"), P0);
        Put(game, Thing("Banner", "{2}", "Kindred", "Enchantment") with { Subtypes = ["Elf"] }, P0);
        Put(game, Bear, P0);
        Put(game, Creature("Theirs", type: "Elf"), P1);
        Play(game, "Distant Melody", "{3}{U}");
        Assert.Equal(drawn, Hand(game));
    }

    [Fact]
    public void Match_the_Odds_makes_an_ally_as_big_as_their_numbers()
    {
        var game = Start();
        Put(game, Bear, P0);
        for (var i = 0; i < 3; i++) Put(game, Bear, P1);
        Put(game, Relic(), P1);
        Play(game, "Match the Odds", "{2}{G}");
        var ally = Tokens(game).Single().Id;
        Assert.Equal(("4/4 White Creature Ally", 3), (Looks(game, ally), Counters(game, ally)));
    }

    [Fact]
    public void Airborne_Aid_counts_birds_on_both_sides()
    {
        var game = Start();
        foreach (var who in new[] { P0, P1, P1 }) Put(game, Creature("Any", type: "Bird"), who);
        Put(game, With("Flying", Bear), P0);
        Dead(game, Creature("Any", type: "Bird"));
        Play(game, "Airborne Aid", "{3}{U}");
        Assert.Equal(3, Hand(game));
    }

    [Theory]
    [InlineData(true, true, 2)]
    [InlineData(false, true, 1)]
    [InlineData(false, false, 0)]
    public void Selvalas_Charge_makes_an_elephant_for_each_nonland_card_revealed(bool mine, bool theirs, int elephants)
    {
        var game = Start();
        if (mine) Top(game, Creature("Mine"));
        if (theirs) Top(game, Creature("Theirs"), P1);
        Play(game, "Selvala's Charge", "{4}{G}");
        Assert.Equal((elephants, 0), (Tokens(game).Count, Tokens(game, P1).Count));
        Assert.All(Tokens(game), x => Assert.Equal("3/3 Green Creature Elephant", Looks(game, x.Id)));
        Assert.Equal((mine ? "Mine" : "Forest", theirs ? "Theirs" : "Plains"), (Names(game, game.P0().Hand), Names(game, game.P1().Hand)));
        Assert.Equal(2, game.Log.OfType<Revealed>().Sum(x => x.Objects.Count));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Aetherspouts_lets_each_owner_put_attackers_on_top_or_bottom(bool top, bool mineTop)
    {
        var game = Start(new Do(yes: mineTop), new Do(yes: top));
        var (one, two, home) = (Put(game, Creature("One"), P1), Put(game, Creature("Two"), P1), Put(game, Creature("Home"), P1));
        var stolen = Put(game, Creature("Stolen"), P0);
        game.Emit(new ControlChanged(stolen, P1));
        game.Emit(new SummoningSicknessCleared(P1));
        Next(game, P1);
        foreach (var step in new[] { Step.BeginCombat, Step.DeclareAttackers }) Combat(game, step, [one, two, stolen]);
        Play(game, "Aetherspouts", "{3}{U}{U}");
        Assert.Equal("Library,Library,Library,Battlefield", Zones(game, one, two, stolen, home));
        var (his, mine) = (game.P1().Library, game.P0().Library);
        Assert.Equal([one, two], (top ? his.Take(2) : his.TakeLast(2)).OrderBy(x => x.Value));
        Assert.Equal(stolen, mineTop ? mine[0] : mine[^1]);
    }

    [Theory]
    [InlineData("{2}{R}", 0, 3)]
    [InlineData("{5}{R}{R}{R}", 1, 6)]
    public void Mega_Flare_deals_the_greatest_power_of_yours(string mana, int dragons, int damage)
    {
        var (game, offers) = Watched(new Do("Foe"));
        var (foe, other) = (Put(game, Creature("Foe", 9, 9), P1), Put(game, Creature("Other", 1, 9), P1));
        Put(game, Creature("Mine", 3, 3), P0);
        Take(game, "Mega Flare", mana);
        Assert.Equal(("Foe,Other", damage, 0, dragons), (offers[0], Damage(game, foe), Damage(game, other), Tokens(game).Count));
        foreach (var x in Tokens(game)) Assert.Equal(("6/6 Red Creature Dragon", true), (Looks(game, x.Id), Has(game, x.Id, "Flying")));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Elminsters_Simulacrum_copies_one_creature_of_theirs(bool foe, int tokens)
    {
        var (game, offers) = Watched(new Do("Foe"));
        Put(game, Creature("Mine"), P0);
        if (foe) Put(game, Creature("Foe", 5, 4), P1);
        if (foe) Put(game, Creature("Other", 1, 9), P1);
        Play(game, "Elminster's Simulacrum", "{4}{U}{U}");
        Assert.Equal(tokens, Tokens(game).Count);
        if (foe) Assert.Equal(("Foe,Other", "Foe", "5/4"), (offers[0], Tokens(game)[0].Card.Name, PT(game, Tokens(game)[0].Id)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Eccentric_Pestfinder_prepares_at_an_end_step_after_life_gained(bool gained)
    {
        var game = Start();
        var it = Play(game, "Eccentric Pestfinder // Turn Stones", "{2}{B}{G}");
        Assert.True(Has(game, it, "Trample"));
        Next(game, P1);
        if (gained) game.ChangeLife(P0, 1, "test"); else game.ChangeLife(P1, 1, "test");
        Begin(game, Step.End, P1);
        Next(game, P0);
        Assert.Equal(gained, Offered(game, it, Game.PreparedCopyCast, "{B}{G}"));
        if (!gained) return;
        Take(game, it, "{B}{G}", Game.PreparedCopyCast);
        var pest = Tokens(game).Single().Id;
        Assert.Equal(("1/1 Black Green Creature Pest", Zone.Battlefield, false), (Looks(game, pest), In(game, it), Offered(game, it, Game.PreparedCopyCast, "{B}{G}")));
        var life = Life(game);
        Dies(game, pest);
        Assert.Equal(life + 1, Life(game));
    }

    [Fact]
    public void Endless_Ranks_of_HYDRA_makes_a_villain_with_menace()
    {
        var game = Start();
        Play(game, "Endless Ranks of HYDRA", "{3}{B}");
        var villain = Tokens(game).Single().Id;
        Assert.Equal(("2/1 Black Creature Villain", true), (Looks(game, villain), Has(game, villain, "Menace")));
    }

    [Theory]
    [InlineData("{B}{B}", 3, false)]
    [InlineData("{1}{B}{B}", 3, true)]
    public void Foggy_Swamp_Visions_is_helped_with_its_x_alone(string mana, int rocks, bool offered)
    {
        var game = Start(new Do("One|Two", number: 2));
        ObjectId[] all = [Dead(game, Creature("One"), P1), Dead(game, Creature("Two"))];
        var visions = Held(game, "Foggy Swamp Visions");
        var tapped = Enumerable.Range(0, rocks).Select(_ => Put(game, Relic(), P0)).ToArray();
        Assert.Equal(offered, Offered(game, visions, -1, mana));
        if (!offered) return;
        Take(game, visions, mana);
        Assert.Equal(("Exile,Exile", 2, 2), (Zones(game, all), Tokens(game).Count, tapped.Count(x => Tapped(game, x))));
    }

    [Fact]
    public void Crashing_Wave_is_helped_by_creatures()
    {
        var game = Start(new Do("One|Two", number: 2));
        var (one, two) = (Put(game, Creature("One"), P1), Put(game, Creature("Two"), P1));
        var mine = new[] { Put(game, Bear, P0), Put(game, Bear, P0) };
        Take(game, "Crashing Wave", "{U}{U}");
        Assert.All(mine.Append(one).Append(two), x => Assert.True(Tapped(game, x)));
        Assert.Equal(3, Counters(game, one, "stun") + Counters(game, two, "stun"));
    }

    [Theory]
    [InlineData("Malicious Eclipse", Zone.Graveyard)]
    [InlineData("Flaying Tendrils", Zone.Exile)]
    [InlineData("Malicious Malfunction", Zone.Exile)]
    public void What_comes_after_the_spell_is_exiled_as_it_dies_too(string card, Zone mine)
    {
        var game = Start();
        Cast(game, card);
        var (his, own, rock) = (Put(game, Creature("Foe"), P1), Put(game, Creature("Mine"), P0), Put(game, Relic(), P1));
        foreach (var x in new[] { his, own }) Hit(game, x, x, 2);
        Dies(game, rock);
        Assert.Equal($"Exile,{mine},Graveyard", Zones(game, his, own, rock));
        var later = Put(game, Creature("Foe"), P1);
        Next(game, P1);
        Dies(game, later);
        Assert.Equal(Zone.Graveyard, In(game, later));
    }

    [Theory]
    [InlineData("Sin, Spira's Punishment")]
    [InlineData("Advanced Reconstruction")]
    public void Chance_picks_the_card_exiled(string card)
    {
        var gone = new HashSet<string>();
        for (var toss = 0; toss < 12; toss++)
        {
            var game = Start();
            for (var i = 0; i < toss; i++) game.Rng.Next();
            var all = new[] { "One", "Two", "Three" }.Select(x => Dead(game, Creature(x))).ToArray();
            Cast(game, card);
            if (card != "Sin, Spira's Punishment") Begin(game, Step.Main1);
            gone.UnionWith(all.Where(x => In(game, x) == Zone.Exile).Select(x => game.State.Object(x).Card.Name));
        }
        Assert.True(gone.Count > 1);
    }

    [Theory]
    [InlineData("Jidoor, Aristocratic Capital // Overture")]
    [InlineData("Midgar, City of Mako // Reactor Raid")]
    [InlineData("Ishgard, the Holy See // Faith & Grief")]
    public void A_land_that_was_an_adventure_is_played_from_exile_once_a_turn(string card)
    {
        var game = Start();
        var land = Held(game, card);
        Mana(game);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == land && x.Alternative == Game.BackFaceCast), P0);
        Settle(game);
        Assert.Equal(Zone.Exile, In(game, land));
        bool Playable()
        {
            game.Emit(new PriorityGiven(P0));
            return game.LegalActions(P0).OfType<PlayLand>().Any(x => x.Card == land);
        }
        Assert.True(Playable());
        PlayLand(game, "Forest");
        Assert.False(Playable());
        Next(game, P1);
        Assert.False(Playable());
        Next(game, P0);
        game.Take(new PlayLand(land), P0);
        Assert.Equal(Zone.Battlefield, In(game, land));
    }

    [Fact]
    public void Fight_to_the_Death_finds_a_blocked_creature_whose_blocker_is_gone()
    {
        var game = Start();
        var them = Raid(game);
        game.MoveToZone(them[4], Zone.Hand);
        Cast(game, "Fight to the Death");
        Assert.Equal("Battlefield,Battlefield,Graveyard,Battlefield", Zones(game, them[..4]));
    }

    [Fact]
    public void Overwhelming_Intellect_draws_also_for_a_creature_it_cant_counter()
    {
        var game = Start();
        Next(game, P1);
        var foe = Cast(game, "Carnage Tyrant", P1, settle: false);
        Cast(game, "Overwhelming Intellect", settle: false);
        ResolveTop(game);
        Assert.Equal((Zone.Stack, 6), (In(game, foe), Hand(game)));
        Settle(game);
        Assert.Equal(Zone.Battlefield, In(game, foe));
    }

    [Fact]
    public void Boom_with_one_land_gone_still_destroys_the_other()
    {
        var game = Start(new Do("Mine|Theirs"));
        var (mine, theirs) = (Land(game, "Mine", P0), Land(game, "Theirs", P1));
        Take(game, "Boom // Bust", "{1}{R}", settle: false);
        game.MoveToZone(mine, Zone.Hand);
        Settle(game);
        Assert.Equal("Hand,Graveyard", Zones(game, mine, theirs));
    }

    [Theory]
    [InlineData("Maelstrom Pulse")]
    [InlineData("Sever the Bloodline")]
    public void A_face_down_creature_has_no_name_to_share(string card)
    {
        var game = Start(new Do("Twin"));
        var all = Enumerable.Range(0, 3).Select(_ => Put(game, Creature("Twin"), P1)).ToArray();
        foreach (var x in all[..2]) game.Emit(new TurnedFace(x, true, P1));
        Cast(game, card);
        Assert.Equal("Battlefield,Battlefield", Zones(game, all[1..]));
        Assert.NotEqual(Zone.Battlefield, In(game, all[0]));
    }

    [Fact]
    public void Doubling_Chant_looks_for_the_name_a_clone_has()
    {
        var game = Start(new Do("A"));
        Put(game, Creature("A"), P1);
        Cast(game, "Clone");
        Top(game, Creature("A"));
        Top(game, "Clone");
        Cast(game, "Doubling Chant");
        Assert.Equal((2, 41), (On(game, "A"), Library(game)));
    }
}
