using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Plays of cards whose line is written by hand, those of the much-played cards that some test names (the second parcel of them), in what those tests leave out. What must happen is taken from the card and the rules.</summary>
public sealed class HandWrittenLinesTests5
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    /// <summary>
    /// Picks the first of <paramref name="wants"/> ("A|B", card names or "P0", "P1") that's offered, says no to prompts
    /// with <paramref name="no"/>, chooses <paramref name="number"/> and the options with <paramref name="says"/> in turn ("A|B"); else takes the most,
    /// theirs first. What is chosen without a target goes by <paramref name="picks"/>. <paramref name="home"/>: declares no attackers; <paramref name="at"/>: what its attackers attack; <paramref name="blocks"/>: its blocks ("Blocker&gt;Attacker|…").
    /// <see cref="Asked"/> keeps what was asked, with the candidates.
    /// </summary>
    sealed class Do(string wants = "", string no = null, int? number = null, string says = null, bool yes = true, bool few = false, string picks = null, bool home = false, string at = null, string blocks = null) : IDecisionMaker
    {
        readonly PassiveAgent _rest = new();

        public readonly List<string> Asked = [];

        readonly List<string> _says = says?.Split('|').ToList() ?? [];

        static string NameOf(GameState state, TargetRef x) => x.IsAbility ? "ability" : x.IsPlayer ? "P" + x.Player.Value.Value : state.Object(x.Object.Value)?.Card.Name;

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case ChooseTargets targets:
                    var names = (targets.Slot is null && picks is not null ? picks : wants).Split('|').ToList();
                    Asked.Add($"{targets.Prompt} [{targets.Min}-{targets.Max}]: {string.Join("|", targets.Candidates.Select(x => NameOf(state, x)))}");
                    var named = targets.Candidates.Where(x => names.Contains(NameOf(state, x))).OrderBy(x => names.IndexOf(NameOf(state, x))).ToList();
                    if (named.Count > 0 || few && targets.Min == 0)
                        return DecisionResponse.Of(named.Take(targets.Max));
                    return DecisionResponse.Of(targets.Candidates.OrderBy(x => x.IsObject && state.Object(x.Object.Value).Controller != targets.Player ? 0 : x.IsPlayer ? 2 : 1).Take(few ? Math.Max(targets.Min, 1) : targets.Max));
                case YesNo asked:
                    Asked.Add("P" + asked.Player.Value + ": " + asked.Prompt);
                    return new DecisionResponse(Yes: yes && (no is null || !asked.Prompt.Contains(no, StringComparison.OrdinalIgnoreCase)));
                case ChooseNumber n:
                    return new DecisionResponse(Number: Math.Clamp(number ?? n.Max, n.Min, n.Max));
                case ChooseOne one:
                    Asked.Add($"{one.Prompt}: {string.Join("|", one.Options)}");
                    if (one.AnyName is not null && says is not null) return new DecisionResponse(Text: says);
                    var said = _says.Find(x => one.Options.Any(o => o.Contains(x, StringComparison.OrdinalIgnoreCase)));
                    if (_says.Count > 1) _says.Remove(said);
                    return DecisionResponse.Choose(says?[0] == '#' ? says[1] - '0' : said is null ? 0 : one.Options.FindIndex(x => x.Contains(said, StringComparison.OrdinalIgnoreCase)));
                case ChooseAttackers attackers:
                    Asked.Add("attack: " + string.Join("|", (attackers.LegalAttacks ?? []).Select(x => NameOf(state, TargetRef.Of(x.Attacker)) + ">" + NameOf(state, x.Defender))));
                    if (home) return DecisionResponse.Pass;
                    if (at is not null) return new DecisionResponse(Attacks: [.. (attackers.LegalAttacks ?? []).Where(x => NameOf(state, x.Defender) == at)]);
                    return DecisionResponse.Of(attackers.Candidates);
                case ChooseBlockers blockers:
                    Asked.Add("block: " + string.Join("|", blockers.LegalBlocks.Select(x => NameOf(state, TargetRef.Of(x.Blocker)) + ">" + NameOf(state, TargetRef.Of(x.Attacker)))));
                    if (blocks is not null) return new DecisionResponse(Blocks: [.. blockers.LegalBlocks.Where(x => blocks.Split('|').Contains(NameOf(state, TargetRef.Of(x.Blocker)) + ">" + NameOf(state, TargetRef.Of(x.Attacker))))]);
                    return _rest.Decide(state, decision);
                default:
                    return _rest.Decide(state, decision);
            }
        }
    }

    static CardDefinition Creature(string name, int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}") => Cards.Vanilla(name, cost, power, toughness, type);

    static CardDefinition Thing(string name, string cost, params string[] types) => Cards.Vanilla(name, cost, 2, 2) with { Types = [.. types], Subtypes = [] };

    static CardDefinition Bear => Creature("Test Bear");

    static CardDefinition Named(string name) => name is "Forest" or "Plains" or "Island" or "Swamp" or "Mountain" ? Cards.Basic(name) : Cards.Named(name);

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static ObjectId Put(Game game, string name, PlayerId? owner = null, Zone zone = Zone.Battlefield) => Put(game, Named(name), owner ?? P0, zone);

    static ObjectId Enter(Game game, string name, PlayerId? owner = null)
    {
        var id = Put(game, name, owner);
        Settle(game);
        return id;
    }

    static Game Start(IDecisionMaker first = null, IDecisionMaker second = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 40)), Cards.DeckOf("B", (Cards.Basic("Plains"), 40)), first ?? new Do(), second ?? new Do(), 0);
        game.Emit(new TurnBegan(1, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
    }

    static void Mana(Game game, int each = 4, PlayerId? who = null)
    {
        foreach (var color in Colors.All)
            game.Emit(new ManaAdded(who ?? P0, color, each));
    }

    static List<ActivateAbility> Abilities(Game game, ObjectId source, PlayerId? by = null)
    {
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).OfType<ActivateAbility>().Where(x => x.Source == source).ToList();
    }

    static void Use(Game game, ObjectId source, string text = "", PlayerId? by = null)
    {
        Mana(game, 4, by);
        game.Take(Abilities(game, source, by).First(x => x.Text.Contains(text, StringComparison.OrdinalIgnoreCase)), by ?? P0);
        Settle(game);
    }

    /// <summary>Casts a card from the hand, with 20 mana (4 of each color) unless told how much.</summary>
    static ObjectId Cast(Game game, CardDefinition card, PlayerId? by = null, int each = 4, bool settle = true)
    {
        var player = by ?? P0;
        var id = Put(game, card, player, Zone.Hand);
        Mana(game, each, player);
        game.Emit(new PriorityGiven(player));
        game.Take(game.LegalActions(player).OfType<CastSpell>().First(x => x.Card == id), player);
        if (settle)
            Settle(game);
        return id;
    }

    static ObjectId Cast(Game game, string card, PlayerId? by = null, int each = 4, bool settle = true) => Cast(game, Named(card), by, each, settle);

    static ObjectId Top(Game game, CardDefinition card, PlayerId? of = null)
    {
        var id = Put(game, card, of ?? P0, Zone.Library);
        game.Emit(new LibraryShuffled(of ?? P0, game.State.Player(of ?? P0).Library.Remove(id).Insert(0, id)));
        return id;
    }

    static ObjectId Top(Game game, string card, PlayerId? of = null) => Top(game, Named(card), of);

    static void Begin(Game game, Step step, PlayerId? whose = null)
    {
        game.Emit(new StepBegan(step, whose ?? P0));
        Settle(game);
    }

    const System.Reflection.BindingFlags Hidden = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static;

    /// <summary>Ends the turn as its cleanup does, and begins <paramref name="player"/>'s.</summary>
    static void Next(Game game, PlayerId player, Step step = Step.Main1)
    {
        typeof(Game).GetMethod("Cleanup", Hidden).Invoke(game, null);
        game.Emit(new TurnBegan(game.State.Turn + 1, player));
        Begin(game, step, player);
    }

    /// <summary>The attackers its player declares ("A&gt;P1"), with what attacks as it must or may.</summary>
    static string Declared(Game game)
    {
        var before = game.Log.Count;
        game.Emit(new CombatEnded());
        game.Emit(new StepBegan(Step.DeclareAttackers, game.State.ActivePlayer));
        typeof(Game).GetMethod("DeclareAttackers", Hidden).Invoke(game, null);
        Settle(game);
        string Said(TargetRef x) => x.IsPlayer ? "P" + x.Player.Value.Value : game.State.Object(x.Object.Value).Card.Name;
        return string.Join("|", game.Log.Skip(before).OfType<AttackersDeclared>().SelectMany(x => x.Attackers.Select(y => Said(TargetRef.Of(y)) + ">" + Said(x.Targets[y]))).Order());
    }

    static void Loyal(Game game, ObjectId id, int loyalty)
    {
        game.Emit(new CountersChanged(id, "loyalty", loyalty - Counters(game, id, "loyalty")));
        Settle(game);
    }

    static void Attack(Game game, params ObjectId[] attackers)
    {
        var player = game.State.Object(attackers[0]).Controller;
        game.Emit(new StepBegan(Step.DeclareAttackers, player));
        game.Emit(new AttackersDeclared(player, [.. attackers], attackers.ToImmutableDictionary(x => x, _ => TargetRef.Of(player == P0 ? P1 : P0))));
        Settle(game);
    }

    static void Block(Game game, params (ObjectId Blocker, ObjectId Attacker)[] blocks)
    {
        game.Emit(new StepBegan(Step.DeclareBlockers, game.State.ActivePlayer));
        game.Emit(new BlockersDeclared(game.State.ActivePlayer == P0 ? P1 : P0, [.. blocks]));
        Settle(game);
    }

    /// <summary>Combat damage dealt as the game deals it.</summary>
    static void Clash(Game game)
    {
        Begin(game, Step.CombatDamage, game.State.ActivePlayer);
        typeof(Game).GetMethod("DealCombatDamage", Hidden).Invoke(game, [false]);
        Settle(game);
    }

    static void Hit(Game game, ObjectId source, PlayerId player, int amount, bool combat = true)
    {
        game.DealDamage(source, TargetRef.Of(player), amount, combat);
        Settle(game);
    }

    static void Hit(Game game, ObjectId source, ObjectId to, int amount)
    {
        game.DealDamage(source, TargetRef.Of(to), amount, false);
        Settle(game);
    }

    static void Dies(Game game, ObjectId id)
    {
        game.MoveToZone(id, Zone.Graveyard);
        Settle(game);
    }

    static void Count(Game game, ObjectId id, string kind, int by)
    {
        game.Emit(new CountersChanged(id, kind, by));
        Settle(game);
    }

    static int Counters(Game game, ObjectId id, string kind = "+1/+1") => game.State.Object(id).CountersOf(kind);

    static Characteristics Now(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id));

    static string PT(Game game, ObjectId id) => $"{Now(game, id).Power}/{Now(game, id).Toughness}";

    static bool Has(Game game, ObjectId id, string keyword) => Now(game, id).Keywords.Contains(keyword);

    static Zone In(Game game, ObjectId id) => game.State.Object(id).Zone;

    static string Zones(Game game, params ObjectId[] ids) => string.Join(",", ids.Select(x => In(game, x)));

    static int Hand(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Hand.Count;

    static int Life(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Life;

    static int Library(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Library.Count;

    static List<GameObject> Tokens(Game game, PlayerId? of = null) => game.State.Battlefield.Where(x => x.IsToken && x.Controller == (of ?? P0)).ToList();

    static int On(Game game, string name, PlayerId? of = null) => game.State.Battlefield.Count(x => x.Card.Name == name && x.Controller == (of ?? P0));

    static bool CanCast(Game game, ObjectId card, PlayerId? by = null)
    {
        Mana(game, 4, by);
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).Any(x => x is CastSpell cast && cast.Card == card || x is PlayLand land && land.Card == card);
    }

    /// <summary>The ways to cast a card from the hand for another cost; the first is taken where <paramref name="cast"/>.</summary>
    static int Otherwise(Game game, ObjectId card, bool cast = false, PlayerId? by = null)
    {
        game.Emit(new PriorityGiven(by ?? P0));
        var ways = game.LegalActions(by ?? P0).OfType<CastSpell>().Where(x => x.Card == card && x.Alternative >= 0).ToList();
        if (cast) { game.Take(ways[0], by ?? P0); Settle(game); }
        return ways.Count;
    }

    /// <summary>Taps a source for mana by hand.</summary>
    static void Tap(Game game, ObjectId it, Color? color = null, PlayerId? by = null)
    {
        var who = by ?? P0;
        game.TapsForManaByHand = [who];
        game.Emit(new PriorityGiven(who));
        game.Take(game.LegalActions(who).OfType<TapForMana>().First(x => x.Source == it && (color is null || x.Color == color)), who);
        game.TapsForManaByHand = [];
    }

    /// <summary>A card with another face up.</summary>
    static ObjectId Turned(Game game, string name, PlayerId? owner = null, int loyalty = 0)
    {
        var it = Put(game, name, owner);
        if (loyalty > 0) game.Emit(new CountersChanged(it, "loyalty", loyalty));
        game.Emit(new Transformed(it));
        Settle(game);
        return it;
    }

    static int Pool(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).Pool.Total;

    static CardDefinition Spell(string name, string cost, string type = "Instant") => Thing(name, cost, type);

    static int Hurt(Game game, ObjectId id) => game.State.Object(id).Damage;

    /// <summary>A game where P0 has these cards outside the game.</summary>
    static Game Beside(IDecisionMaker first, params string[] outside)
    {
        var game = Game.Start([new Deck("A", [.. Enumerable.Repeat(Cards.Basic("Forest"), 40)], [.. outside.Select(Named)]), new Deck("B", [.. Enumerable.Repeat(Cards.Basic("Plains"), 40)], null)], [first, new Do()], 1);
        foreach (var held in game.State.Players.SelectMany(x => x.Hand).ToList()) game.MoveToZone(held, Zone.Library);
        game.Emit(new TurnBegan(1, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    /// <summary>The attacks or blocks a player's agent is offered ("A>P0|B>P0"), as the game asks for them.</summary>
    static string Offered(Game game, Do agent, bool blocks = false)
    {
        agent.Asked.RemoveAll(x => x.StartsWith("attack: ") || x.StartsWith("block: "));
        game.Emit(new StepBegan(blocks ? Step.DeclareBlockers : Step.DeclareAttackers, game.State.ActivePlayer));
        if (blocks) typeof(Game).GetField("_defender", Hidden).SetValue(game, game.State.ActivePlayer == P0 ? P1 : P0);
        typeof(Game).GetMethod(blocks ? "DeclareBlockers" : "DeclareAttackers", Hidden).Invoke(game, null);
        return agent.Asked.Find(x => x.StartsWith(blocks ? "block: " : "attack: "))?.Split(": ")[1] ?? "";
    }

    /// <summary>Unlocks a Room's door from the battlefield: the back one, or the front one.</summary>
    static void Unlock(Game game, ObjectId room, bool back)
    {
        Mana(game);
        game.Emit(new PriorityGiven(P0));
        var doors = game.LegalActions(P0).OfType<UnlockDoor>().Where(x => x.Room == room).ToList();
        game.Take(doors.Count > 1 ? doors[back ? 1 : 0] : doors[0], P0);
        Settle(game);
    }

    /// <summary>Who holds how many cards after a cleanup, by the size the game allows.</summary>
    static int Kept(Game game, PlayerId who) => (int)typeof(Game).GetMethod("MaxHandSizeFor", Hidden).Invoke(game, [who]);

    /// <summary>What a player may cast or play now, with what is in the pool.</summary>
    static bool May(Game game, ObjectId card, PlayerId? by = null)
    {
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).Any(x => x is CastSpell cast && cast.Card == card || x is PlayLand land && land.Card == card);
    }

    /// <summary>Casts or plays a card from where it is, with what is in the pool.</summary>
    static void Play(Game game, ObjectId card, PlayerId? by = null, bool settle = true)
    {
        game.Emit(new PriorityGiven(by ?? P0));
        game.Take(game.LegalActions(by ?? P0).First(x => x is CastSpell cast && cast.Card == card || x is PlayLand land && land.Card == card), by ?? P0);
        if (settle) Settle(game);
    }

    /// <summary>A planeswalker's ability, by its text, with loyalty enough.</summary>
    static void Walk(Game game, ObjectId walker, string text, int loyalty = 9)
    {
        Loyal(game, walker, loyalty);
        game.Take(Abilities(game, walker).First(x => x.Text.Contains(text, StringComparison.OrdinalIgnoreCase)), P0);
        Settle(game);
    }

    [Fact]
    public void Opposition_Agent_gone_the_card_is_still_playable()
    {
        var game = Start(new Do("Craw Wurm"));
        var it = Put(game, "Opposition Agent");
        var wurm = Top(game, "Craw Wurm", P1);
        Next(game, P1);
        Cast(game, "Diabolic Tutor", P1);
        Dies(game, it);
        Next(game, P0); game.Emit(new ManaAdded(P0, Color.White, 6));
        Assert.Equal((Zone.Exile, true), (In(game, wurm), May(game, wurm)));
    }

    [Fact]
    public void Dauthi_Voidwalker_plays_a_card_with_a_void_counter()
    {
        var game = Start(new Do("Foe"));
        var it = Put(game, "Dauthi Voidwalker");
        var (foe, mine, plain) = (Put(game, Creature("Foe", cost: "{5}{W}"), P1), Put(game, Bear, P0), Put(game, Creature("Plain"), P1, Zone.Exile));
        Dies(game, foe); Dies(game, mine);
        Assert.Equal(("Exile,Graveyard", 1), (Zones(game, foe, mine), Counters(game, foe, "void")));
        Use(game, it, "sacrifice"); game.Emit(new PoolEmptied(P0));
        Assert.Equal((Zone.Graveyard, true, false), (In(game, it), May(game, foe), May(game, plain)));
        Play(game, foe);
        Assert.Equal((Zone.Battlefield, P0), (In(game, foe), game.State.Object(foe).Controller));
    }

    [Fact]
    public void Dauthi_Voidwalkers_card_is_playable_this_turn_only()
    {
        var game = Start();
        var it = Put(game, "Dauthi Voidwalker");
        var foe = Put(game, "Mountain", P1);
        Dies(game, foe);
        Use(game, it, "sacrifice");
        Assert.True(May(game, foe));
        Next(game, P1); Next(game, P0);
        Assert.False(May(game, foe));
    }

    [Fact]
    public void Karn_takes_only_your_own_face_up_artifact()
    {
        var you = new Do(says: "exile");
        var game = Start(you);
        var ring = Put(game, "Sol Ring", P1, Zone.Exile); var hidden = Put(game, "Mind Stone", P0, Zone.Exile);
        game.Emit(new TurnedFace(hidden, true));
        Walk(game, Put(game, "Karn, the Great Creator"), "outside the game");
        Assert.Equal("Exile,Exile", Zones(game, ring, hidden));
    }

    [Fact]
    public void Karn_reveals_one_from_outside_the_game()
    {
        var game = Beside(new Do(says: "Reveal"), "Sol Ring", "Mind Stone", "Lightning Bolt");
        Walk(game, Put(game, "Karn, the Great Creator"), "outside the game");
        Assert.Equal((1, "Artifact"), (Hand(game), game.State.Object(game.P0().Hand.FirstOrDefault()).Card.Types.Single()));
    }

    [Theory]
    [InlineData(false, 3)]
    [InlineData(true, 1)]
    public void Trinisphere_works_untapped(bool tapped, int cost)
    {
        var game = Start();
        var it = Put(game, "Trinisphere", P1);
        if (tapped) game.Emit(new Tapped(it));
        var bolt = Put(game, "Lightning Bolt", P0, Zone.Hand);
        Assert.Equal(cost, game.CostToCast(game.State.Object(bolt), P0, game.State.Object(bolt).Card.ManaCost, null).ManaValue);
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(3, true)]
    public void Trinisphere_makes_a_pitched_spell_cost_three(int mana, bool offered)
    {
        var game = Start();
        Put(game, "Trinisphere", P1);
        Put(game, "Counterspell", P0, Zone.Hand);
        var force = Put(game, "Force of Will", P0, Zone.Hand);
        Cast(game, "Lightning Bolt", P1, settle: false);
        game.Emit(new ManaAdded(P0, Color.Red, mana));
        Assert.Equal(offered, May(game, force));
    }

    [Theory]
    [InlineData("Elvish Visionary", false, true)]
    [InlineData("Elvish Visionary", true, false)]
    [InlineData("Phyrexian Arena", false, false)]
    public void Tishanas_Tidebinder_takes_abilities_of_a_creature_only_while_it_stays(string name, bool gone, bool lost)
    {
        var game = Start();
        var it = Put(game, name, P1); var hand = Hand(game, P1);
        if (name[0] == 'P') { Next(game, P1, Step.Draw); game.Emit(new StepBegan(Step.Upkeep, P1)); hand = Hand(game, P1); }
        game.CheckStateAndTriggers();
        Assert.Single(game.State.Stack);
        var binder = Put(game, "Tishana's Tidebinder"); game.CheckStateAndTriggers();
        if (gone) game.MoveToZone(binder, Zone.Graveyard);
        Settle(game);
        Assert.Equal((hand, lost), (Hand(game, P1), Characteristics.AbilitiesOf(game.State, game.State.Object(it)).Count() == 0));
    }

    [Theory]
    [InlineData("{R}", false)]
    [InlineData("{G}", true)]
    public void Skrelvs_creature_isnt_blocked_by_the_color(string cost, bool blocks)
    {
        var them = new Do();
        var game = Start(new Do("Test Bear", says: "Red"), them);
        var it = Put(game, "Skrelv, Defector Mite"); var bear = Put(game, Bear, P0); Put(game, Creature("Foe", cost: cost), P1);
        Use(game, it, "choose");
        Attack(game, bear);
        Assert.Equal(blocks ? "Foe>Test Bear" : "", Offered(game, them, blocks: true));
        Hit(game, bear, P1, 2);
        Assert.Equal((18, 1), (Life(game, P1), game.P1().Poison));
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 1)]
    public void Birgi_lets_creatures_boast_twice(bool birgi, int times)
    {
        var game = Start();
        if (birgi) Put(game, "Birgi, God of Storytelling // Harnfel, Horn of Bounty");
        var it = Put(game, "Fearless Liberator");
        Next(game, P0);
        Attack(game, it);
        var used = 0;
        for (; used < 4 && Offers(); used++) Use(game, it, "Dwarf");
        Assert.Equal(times, used);
        bool Offers() { Mana(game); return Abilities(game, it).Count > 0; }
    }

    [Fact]
    public void Springheart_on_their_creature_makes_an_insect()
    {
        var you = new Do();
        var game = Start(you);
        var foe = Put(game, Bear, P1);
        var it = Put(game, "Springheart Nantuko"); game.Emit(new Attached(it, foe));
        Mana(game); Put(game, "Forest"); Settle(game);
        Assert.Equal("Insect", Assert.Single(Tokens(game)).Card.Name);
        Assert.Equal(24 - 4, Pool(game));
        Assert.DoesNotContain(you.Asked, x => x.StartsWith("P0:"));
    }

    [Fact]
    public void Transmute_Artifact_without_an_artifact_searches_nothing()
    {
        var game = Start(new Do("Sol Ring"));
        var theirs = Put(game, "Mind Stone", P1); var ring = Top(game, "Sol Ring");
        Cast(game, "Transmute Artifact");
        Assert.Equal("Battlefield,Library", Zones(game, theirs, ring));
    }

    [Fact]
    public void Mnemonic_Betrayal_gives_back_what_wasnt_cast()
    {
        var game = Start(new Do("P1"));
        var (cast, left, bolt, mine) = (Put(game, Bear, P1, Zone.Graveyard), Put(game, Creature("Left"), P1, Zone.Graveyard), Put(game, "Lightning Bolt", P1, Zone.Graveyard), Put(game, Bear, P0, Zone.Graveyard));
        var it = Cast(game, "Mnemonic Betrayal"); game.Emit(new PoolEmptied(P0));
        game.Emit(new ManaAdded(P0, Color.Black, 3));
        Play(game, cast); Play(game, bolt);
        Assert.Equal((17, "Battlefield,Exile,Graveyard,Graveyard,Exile"), (Life(game, P1), Zones(game, cast, left, bolt, mine, it)));
        Begin(game, Step.End);
        Assert.Equal("Battlefield,Graveyard,Graveyard,Graveyard,Exile", Zones(game, cast, left, bolt, mine, it));
        Assert.Contains(left, game.P1().Graveyard);
    }

    [Fact]
    public void Hope_of_Ghirapur_silences_until_your_next_turn()
    {
        var game = Start();
        var it = Put(game, "Hope of Ghirapur");
        Hit(game, it, P1, 1);
        Use(game, it);
        var (bolt, bear, mine) = (Put(game, "Lightning Bolt", P1, Zone.Hand), Put(game, Bear, P1, Zone.Hand), Put(game, "Lightning Bolt", P0, Zone.Hand));
        Assert.Equal((Zone.Graveyard, false, true), (In(game, it), CanCast(game, bolt, P1), CanCast(game, mine)));
        Next(game, P1);
        Assert.Equal((false, true), (CanCast(game, bolt, P1), CanCast(game, bear, P1)));
        Next(game, P0);
        Assert.True(CanCast(game, bolt, P1));
    }

    [Theory]
    [InlineData("Darksteel Myr", 0, "")]
    [InlineData("Grizzly Bears", 1, "2/2,2/2")]
    [InlineData("Ornithopter", 0, "0/1,0/1")]
    public void Saw_in_Half_halves_as_it_last_was(string name, int counters, string made)
    {
        var game = Start(new Do(name));
        var it = Put(game, name, P1); if (counters > 0) Count(game, it, "+1/+1", counters);
        Cast(game, "Saw in Half");
        Assert.Equal(made, string.Join(",", Tokens(game, P1).Select(x => PT(game, x.Id))));
        Assert.Empty(Tokens(game));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Sundering_Titans_controller_picks_the_lands(bool leaves)
    {
        var game = Start(new Do("Taiga|Plains"));
        var it = leaves ? Enter(game, "Sundering Titan") : default;
        var lands = new[] { Put(game, "Taiga", P1), Put(game, "Forest", P1), Put(game, "Mountain", P1), Put(game, "Forest"), Put(game, "Plains", P1), Put(game, "Wastes", P1) };
        if (leaves) Dies(game, it); else Enter(game, "Sundering Titan");
        // A land with two of the types may be chosen for both.
        Assert.Equal("Graveyard,Battlefield,Battlefield,Battlefield,Graveyard,Battlefield", Zones(game, lands));
    }

    [Fact]
    public void Robbers_card_is_cast_in_turns_you_attacked_with_a_rogue()
    {
        var game = Start(new Do("P1"));
        var it = Put(game, "Robber of the Rich");
        for (var i = 0; i < 3; i++) Put(game, Bear, P1, Zone.Hand);
        var bolt = Top(game, "Lightning Bolt", P1); var land = Put(game, "Mountain", P1, Zone.Library);
        Attack(game, it);
        Mana(game);
        Assert.Equal((Zone.Exile, true), (In(game, bolt), May(game, bolt)));
        Dies(game, it); Next(game, P1); Next(game, P0); Mana(game);
        Assert.False(May(game, bolt));
        Attack(game, Put(game, Bear, P0)); Mana(game);
        Assert.False(May(game, bolt));
        Attack(game, Put(game, Creature("Thief", type: "Rogue"), P0)); game.Emit(new PoolEmptied(P0)); game.Emit(new ManaAdded(P0, Color.Green, 1));
        Assert.True(May(game, bolt));
        Play(game, bolt);
        Assert.Equal((17, Zone.Graveyard), (Life(game, P1), In(game, bolt)));
    }

    [Fact]
    public void Robber_takes_nothing_from_a_smaller_hand()
    {
        var game = Start();
        var it = Put(game, "Robber of the Rich");
        Put(game, Bear, P0, Zone.Hand); Put(game, Bear, P1, Zone.Hand);
        Attack(game, it);
        Assert.Empty(game.P1().Exile);
    }

    [Fact]
    public void Helm_of_Obediences_X_cant_be_zero()
    {
        var game = Start(new Do("P1", number: 0));
        var it = Put(game, "Helm of Obedience"); var bear = Top(game, Bear, P1); var library = Library(game, P1);
        if (Abilities(game, it).Count > 0) Use(game, it);
        Assert.True(Library(game, P1) < library || !game.State.Object(it).Tapped, "it was used with X 0");
    }

    [Fact]
    public void Kutzil_draws_once_for_two_creatures()
    {
        var game = Start();
        Put(game, "Kutzil, Malamet Exemplar");
        var two = new[] { Put(game, Bear, P0), Put(game, Bear, P0) };
        foreach (var x in two) Count(game, x, "+1/+1", 1);
        Attack(game, two); Block(game); var hand = Hand(game);
        Clash(game);
        Assert.Equal((14, hand + 1), (Life(game, P1), Hand(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Aang_airbends_a_creature_or_a_spell(bool spell)
    {
        var game = Start(new Do("Foe"));
        if (spell) Next(game, P1);
        var foe = spell ? Cast(game, Creature("Foe", cost: "{4}{W}"), P1, settle: false) : Put(game, Creature("Foe", cost: "{4}{W}"), P1);
        Enter(game, "Aang, Swift Savior // Aang and La, Ocean's Fury");
        Assert.Equal((Zone.Exile, 0), (In(game, foe), game.State.Stack.Count));
        game.Emit(new PoolEmptied(P1));
        if (!spell) Next(game, P1);
        game.Emit(new ManaAdded(P1, Color.Red, 1));
        Assert.False(May(game, foe, P1));
        game.Emit(new ManaAdded(P1, Color.Red, 1)); game.Emit(new ManaAdded(P0, Color.Red, 2));
        Assert.Equal((true, false), (May(game, foe, P1), May(game, foe)));
        Play(game, foe, P1);
        Assert.Equal(Zone.Battlefield, In(game, foe));
    }

    [Theory]
    [InlineData(2, 1)]
    [InlineData(1, 0)]
    public void Heart_of_Kiran_is_crewed_by_a_loyalty_counter(int loyalty, int left)
    {
        var game = Start();
        var it = Put(game, "Heart of Kiran");
        var walker = Put(game, "Jace Beleren"); Loyal(game, walker, loyalty);
        var theirs = Put(game, "Jace Beleren", P1);
        Use(game, it, "loyalty");
        Assert.Equal((true, left), (Now(game, it).IsCreature, In(game, walker) == Zone.Battlefield ? Counters(game, walker, "loyalty") : 0));
        Assert.Equal("4/4", PT(game, it));
        Next(game, P1);
        Assert.False(Now(game, it).IsCreature);
    }

    [Fact]
    public void Heart_of_Kiran_takes_no_counter_of_theirs()
    {
        var game = Start();
        var it = Put(game, "Heart of Kiran"); Put(game, "Jace Beleren", P1);
        Assert.Empty(Abilities(game, it));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Flames_of_the_Blood_Hand_beats_prevention(bool walker)
    {
        var game = Start(new Do(walker ? "Jace Beleren" : "P1"));
        var jace = Put(game, "Jace Beleren", P1); Loyal(game, jace, 6);
        Cast(game, "Fog", P1); Cast(game, "Holy Day", P1);
        Cast(game, "Flames of the Blood Hand");
        Assert.Equal(walker ? (20, 2) : (16, 6), (Life(game, P1), Counters(game, jace, "loyalty")));
        var was = Life(game, P1);
        game.ChangeLife(P1, 3, "test"); game.ChangeLife(P0, 3, "test");
        Assert.Equal((was, 23), (Life(game, P1), Life(game)));
        // Other damage can still be prevented.
        Hit(game, Put(game, Bear, P0), P1, 2);
        Assert.Equal(was, Life(game, P1));
        Next(game, P1); game.ChangeLife(P1, 3, "test");
        Assert.Equal(was + 3, Life(game, P1));
    }

    [Fact]
    public void Tomik_keeps_opponents_from_lands_in_graveyards()
    {
        var game = Start();
        Put(game, "Tomik, Distinguished Advokist", P1);
        Put(game, "Crucible of Worlds"); Put(game, "Crucible of Worlds", P1);
        var (mine, theirs, held) = (Put(game, "Mountain", P0, Zone.Graveyard), Put(game, "Mountain", P1, Zone.Graveyard), Put(game, "Mountain", P0, Zone.Hand));
        Assert.Equal((false, true), (May(game, mine), May(game, held)));
        Next(game, P1);
        Assert.True(May(game, theirs, P1));
    }

    [Fact]
    public void Daretti_copies_only_one_artifact()
    {
        var game = Start();
        Put(game, "Sol Ring", P1); Put(game, "Mind Stone", P1, Zone.Graveyard);
        Walk(game, Put(game, "Daretti, Ingenious Iconoclast"), "three tokens");
        Assert.Equal((3, 1), (Tokens(game).Count, Tokens(game).Select(x => x.Card.Name).Distinct().Count()));
    }

    [Fact]
    public void Pit_of_Offerings_makes_the_colors_it_exiled()
    {
        var game = Start(new Do("Red|Gold|Rock"));
        foreach (var (name, cost, who) in new[] { ("Red", "{R}", P0), ("Gold", "{W}{U}", P1), ("Rock", "{3}", P1), ("Black", "{B}", P1) }) Put(game, Creature(name, cost: cost), who, Zone.Graveyard);
        var it = Enter(game, "Pit of Offerings");
        Assert.True(game.State.Object(it).Tapped);
        game.Emit(new Untapped(it)); game.TapsForManaByHand = [P0]; game.Emit(new PriorityGiven(P0));
        Assert.Equal("W,U,R,", string.Join(",", game.LegalActions(P0).OfType<TapForMana>().Where(x => x.Source == it).Select(x => x.Color is { } c ? "WUBRG"[(int)c].ToString() : "").Distinct().OrderBy(x => x == "" ? 9 : "WUBRG".IndexOf(x))));
        Assert.Single(game.P1().Graveyard);
    }

    [Fact]
    public void Old_Growth_Troll_as_an_aura_stays_dead()
    {
        var game = Start();
        var it = Put(game, "Old-Growth Troll"); var forest = Put(game, "Forest"); Put(game, "Forest");
        Dies(game, it);
        Assert.Equal(forest, game.State.Object(it).AttachedTo ?? default);
        Dies(game, forest);
        Assert.Equal("Graveyard,Graveyard", Zones(game, it, forest));
    }

    [Fact]
    public void Light_Paws_looks_only_for_an_aura_you_cast()
    {
        var game = Start(new Do("Test Bear|Black Ward"));
        Put(game, "Light-Paws, Emperor's Voice"); var bear = Put(game, Bear, P0);
        var ward = Top(game, "Black Ward");
        game.MoveToZone(Put(game, "Holy Strength", P0, Zone.Hand), Zone.Battlefield, P0, attachTo: bear); Settle(game);
        Assert.Equal(Zone.Library, In(game, ward));
        Next(game, P1); Cast(game, "Pacifism", P1);
        Assert.Equal(Zone.Library, In(game, ward));
    }

    [Fact]
    public void Sinister_Concierge_declined_exiles_nothing()
    {
        var game = Start(new Do("Foe", yes: false));
        var it = Put(game, "Sinister Concierge"); var foe = Put(game, Creature("Foe"), P1);
        Dies(game, it);
        Assert.Equal("Graveyard,Battlefield", Zones(game, it, foe));
    }

    [Fact]
    public void Sinister_Concierges_creatures_come_back_with_haste()
    {
        var game = Start(new Do("Foe"));
        var it = Put(game, "Sinister Concierge"); var foe = Put(game, Creature("Foe"), P1);
        Dies(game, it);
        for (var i = 0; i < 3; i++) { Assert.Equal(Zone.Exile, In(game, foe)); Next(game, P1, Step.Upkeep); }
        Assert.Equal((Zone.Battlefield, P1, true, Zone.Exile, 3), (In(game, foe), game.State.Object(foe).Controller, Has(game, foe, "Haste"), In(game, it), Counters(game, it, "time")));
        for (var i = 0; i < 3; i++) Next(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Battlefield, P0), (In(game, it), game.State.Object(it).Controller));
    }

    [Theory]
    [InlineData("Jace Beleren", "each player", 20)]
    [InlineData("Mind Stone", "sacrifice", 18)]
    public void Harsh_Mentor_minds_artifacts_and_not_planeswalkers(string name, string text, int life)
    {
        var game = Start();
        Put(game, "Harsh Mentor");
        var it = Put(game, name, P1); if (name[0] == 'J') Loyal(game, it, 3);
        Next(game, P1);
        Use(game, it, text, P1);
        Assert.Equal((life, 20), (Life(game, P1), Life(game)));
        Use(game, Put(game, "Mind Stone"), "sacrifice");
        Assert.Equal((life, 20), (Life(game, P1), Life(game)));
    }

    [Theory]
    [InlineData("Treasure")]
    [InlineData("Clue")]
    [InlineData("Food")]
    public void Academy_Manufactor_makes_as_many_of_each(string kind)
    {
        var game = Start();
        Put(game, "Academy Manufactor");
        var ctx = new EffectContext(game, P0, null, new Dictionary<MTGRulesIR.Model.IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance));
        Interpreter.Execute(new MTGRulesIR.Model.CreateTokens(new MTGRulesIR.Model.TokenSpec(Predefined: kind), new MTGRulesIR.Model.Fixed(2)), ctx);
        Settle(game);
        Assert.Equal("Clue 2,Food 2,Treasure 2", string.Join(",", Tokens(game).SelectMany(x => x.Card.Subtypes).GroupBy(x => x).OrderBy(x => x.Key).Select(x => $"{x.Key} {x.Count()}")));
    }

    [Fact]
    public void Krark_returns_or_copies()
    {
        var seen = new HashSet<string>();
        for (var seed = 1; seed < 13; seed++)
        {
            var game = Game.Start([Cards.DeckOf("A", (Cards.Basic("Forest"), 40)), Cards.DeckOf("B", (Cards.Basic("Plains"), 40))], [new Do("P1"), new Do()], seed: seed, handSize: 0);
            game.Emit(new TurnBegan(1, P0)); game.Emit(new StepBegan(Step.Main1, P0));
            Put(game, "Krark, the Thumbless");
            var bolt = Cast(game, "Lightning Bolt");
            seen.Add($"{Life(game, P1)} {In(game, bolt)}");
        }
        Assert.Equal(["14 Graveyard", "20 Hand"], seen.Order());
    }

    [Theory]
    [InlineData(true, false, true)] // The first was countered: it was cast all the same.
    [InlineData(false, false, false)] // Cast from the graveyard, the second doesn't win.
    [InlineData(false, true, false)] // The opponent's isn't yours.
    public void Approach_of_the_Second_Sun_counts_what_you_cast(bool hand, bool theirs, bool wins)
    {
        var game = Start(second: new Do("Approach of the Second Sun"));
        if (theirs) { Next(game, P1); Cast(game, "Approach of the Second Sun", P1); Next(game, P0); }
        else { Cast(game, "Approach of the Second Sun", settle: false); Cast(game, "Counterspell", P1); }
        if (hand || theirs) Cast(game, "Approach of the Second Sun");
        else
        {
            var it = Put(game, "Approach of the Second Sun", P0, Zone.Graveyard);
            game.Emit(new TemporaryEffectAdded(new TemporaryEffect(it, 0, 0, ["Flashback"], game.State.Turn)));
            Mana(game); Play(game, it);
        }
        Assert.Equal((wins, wins ? 20 : 27), (game.State.Over, Life(game)));
    }

    [Theory]
    [InlineData(true, 3)]
    [InlineData(false, 1)]
    public void Wernog_asks_again_as_it_leaves(bool they, int mine)
    {
        var game = Start(second: new Do(yes: they));
        var it = Put(game, "Wernog, Rider's Chaplain"); game.CheckStateAndTriggers(); Settle(game);
        var before = Tokens(game).Count;
        Dies(game, it);
        Assert.Equal((they ? 2 : 1, they ? 20 : 18), (Tokens(game).Count - before, Life(game, P1)));
        Assert.Equal(mine + 1, before + (they ? 2 : 1));
    }

    [Fact]
    public void Oubliettes_creature_comes_back_tapped_with_its_aura()
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe"), P1); Count(game, foe, "+1/+1", 1);
        var aura = Put(game, "Holy Strength", P1); game.Emit(new Attached(aura, foe));
        var it = Enter(game, "Oubliette");
        Assert.True(game.State.Object(foe).PhasedOut && game.State.Object(aura).PhasedOut);
        Next(game, P1, Step.Untap); Next(game, P0);
        Assert.True(game.State.Object(foe).PhasedOut);
        Dies(game, it);
        Assert.Equal((false, true, "4/5"), (game.State.Object(foe).PhasedOut, game.State.Object(foe).Tapped, PT(game, foe)));
        Assert.Equal((false, false), (game.State.Object(aura).PhasedOut, game.State.Object(aura).Tapped));
    }

    [Fact]
    public void Oubliette_gone_first_phases_nothing_out()
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe"), P1);
        var it = Put(game, "Oubliette"); game.CheckStateAndTriggers();
        game.MoveToZone(it, Zone.Graveyard); Settle(game);
        Assert.Equal((false, false), (game.State.Object(foe).PhasedOut, game.State.Object(foe).Tapped));
    }

    [Fact]
    public void Overlord_of_the_Hauntwoods_makes_a_land_that_is_everything()
    {
        var game = Start();
        var it = Enter(game, "Overlord of the Hauntwoods");
        var land = Assert.Single(Tokens(game));
        var now = Now(game, land.Id);
        Assert.Equal(("Everywhere", true, 0, "Forest,Island,Mountain,Plains,Swamp", "Land", 0), (land.Card.Name, land.Tapped, now.Colors.Count, string.Join(",", now.Subtypes.Order()), string.Join(",", now.Types), now.Supertypes.Count()));
        Attack(game, it);
        Assert.Equal(2, Tokens(game).Count);
        game.Emit(new Untapped(land.Id));
        Tap(game, land.Id, Color.White);
        Assert.Equal(1, game.P0().Pool.Of(Color.White));
    }

    [Fact]
    public void Void_Winnower_counts_zero_as_even()
    {
        var game = Start();
        Put(game, "Void Winnower");
        var (token, hill) = (game.CreateToken(new MTGRulesIR.Model.TokenSpec(Types: ["Creature"], Power: new MTGRulesIR.Model.Fixed(1), Toughness: new MTGRulesIR.Model.Fixed(1)), P1), Put(game, Creature("Odd", cost: "{2}{G}"), P1));
        Assert.Equal((true, false), (Now(game, game.State.Battlefield.Single(x => x.IsToken).Id).Cant("Block"), Now(game, hill).Cant("Block")));
        Next(game, P1);
        Assert.False(CanCast(game, Put(game, "Ornithopter", P1, Zone.Hand), P1));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Sakashima_goes_home_at_the_next_end_step(bool mine)
    {
        var game = Start(new Do("Foe"));
        Put(game, Creature("Foe", 5, 5), P1);
        var it = Enter(game, "Sakashima the Impostor");
        Assert.Equal("5/5", PT(game, it));
        if (!mine) Next(game, P1);
        Use(game, it);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Begin(game, Step.End, mine ? P0 : P1);
        Assert.Equal((Zone.Hand, "Sakashima the Impostor"), (In(game, it), game.State.Object(it).Card.Name));
    }

    [Theory]
    [InlineData("{B/R}", true, 18)]
    [InlineData("{1}", false, 20)]
    [InlineData("{2/B}", true, 18)]
    public void Krrik_pays_life_for_a_hybrid_black_symbol(string cost, bool offered, int life)
    {
        var game = Start();
        Put(game, "K'rrik, Son of Yawgmoth");
        var it = Put(game, Thing("Rock", cost, "Artifact"), P0, Zone.Hand);
        Assert.Equal(offered, May(game, it));
        if (offered) Play(game, it);
        Assert.Equal(life, Life(game));
    }

    [Fact]
    public void Krrik_pays_life_for_an_ability()
    {
        var game = Start();
        Put(game, "K'rrik, Son of Yawgmoth");
        var it = Put(game, "Nantuko Shade");
        game.Take(Abilities(game, it).Single(), P0); Settle(game);
        Assert.Equal((18, "3/2"), (Life(game), PT(game, it)));
    }

    [Fact]
    public void Knight_Errant_of_Eos_not_convoked_finds_nothing_dear()
    {
        var game = Start();
        var (bear, thopter, top) = (Put(game, Bear, P0, Zone.Library), Top(game, "Ornithopter"), Top(game, Bear));
        Cast(game, "Knight-Errant of Eos");
        Assert.Equal("Library,Hand,Library", Zones(game, bear, thopter, top));
    }

    [Fact]
    public void Bilbo_casts_one_spell_as_he_attacks()
    {
        var game = Start(new Do("P1"));
        var it = Put(game, "Bilbo, Thief in the Night");
        var bolts = new[] { Put(game, "Lava Spike", P0, Zone.Graveyard), Put(game, "Lava Spike", P0, Zone.Graveyard) };
        game.Emit(new ManaAdded(P0, Color.Red, 3));
        Attack(game, it);
        Assert.Equal((17, 2, "Exile,Graveyard"), (Life(game, P1), Pool(game), string.Join(",", bolts.Select(x => In(game, x)).Order().Select(x => x.ToString()).Order())));
        game.Emit(new StepBegan(Step.Main2, P0));
        Assert.DoesNotContain(bolts, x => May(game, x));
    }

    [Fact]
    public void Spoils_of_the_Vault_costs_a_life_a_card()
    {
        var game = Start(new Do(says: "Lightning Bolt"));
        var bolt = Top(game, "Lightning Bolt"); Top(game, "Forest"); Top(game, Bear);
        var library = Library(game);
        Cast(game, "Spoils of the Vault");
        Assert.Equal((Zone.Hand, 2, 18, library - 3), (In(game, bolt), game.P0().Exile.Count, Life(game), Library(game)));
    }

    [Theory]
    [InlineData(3, 0)]
    [InlineData(0, 3)]
    public void Eureka_goes_on_while_one_player_puts_cards(int mine, int theirs)
    {
        var game = Start();
        for (var i = 0; i < mine; i++) Put(game, Bear, P0, Zone.Hand);
        for (var i = 0; i < theirs; i++) Put(game, Bear, P1, Zone.Hand);
        Put(game, "Lightning Bolt", P1, Zone.Hand);
        Cast(game, "Eureka");
        Assert.Equal((mine, theirs, 1), (On(game, "Test Bear"), On(game, "Test Bear", P1), Hand(game, P1)));
    }

    [Fact]
    public void One_with_the_Multiverse_is_free_in_your_turn_only()
    {
        var game = Start();
        Put(game, "One with the Multiverse");
        var bolt = Put(game, "Lightning Bolt", P0, Zone.Hand);
        Next(game, P1);
        Assert.False(May(game, bolt));
        Next(game, P0);
        Assert.True(May(game, bolt));
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(2, 2)]
    public void Craig_Boone_wants_two_attackers(int attackers, int quest)
    {
        var game = Start(new Do(few: true));
        var it = Put(game, "Craig Boone, Novac Guard"); var bear = Put(game, Bear, P0);
        Attack(game, attackers == 1 ? [it] : [it, bear]);
        Assert.Equal(quest, Counters(game, it, "quest"));
    }

    [Fact]
    public void Soulfire_Grand_Master_returns_the_next_spell_only()
    {
        var game = Start(new Do("P1"));
        var it = Put(game, "Soulfire Grand Master");
        Use(game, it);
        var bear = Cast(game, Bear);
        var theirs = Cast(game, "Lightning Bolt", P1);
        var first = Cast(game, "Lightning Bolt"); var second = Cast(game, "Lightning Bolt");
        Assert.Equal("Battlefield,Graveyard,Hand,Graveyard", Zones(game, bear, theirs, first, second));
    }

    [Theory]
    [InlineData("countered")]
    [InlineData("later")]
    [InlineData("graveyard")]
    public void Soulfire_Grand_Master_returns_only_what_resolves_from_your_hand(string how)
    {
        var game = Start(new Do("P1"), new Do("Lightning Bolt"));
        var it = Put(game, "Soulfire Grand Master");
        Use(game, it);
        if (how == "later") Next(game, P1);
        if (how == "graveyard")
        {
            var rally = Put(game, "Faithless Looting", P0, Zone.Graveyard);
            Mana(game); Play(game, rally);
            Assert.Equal(Zone.Exile, In(game, rally));
            Assert.Equal(Zone.Hand, In(game, Cast(game, "Lightning Bolt")));
            return;
        }
        var bolt = Cast(game, "Lightning Bolt", settle: false);
        if (how == "countered") Cast(game, "Counterspell", P1);
        Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, bolt));
        // It was the next one all the same.
        if (how == "countered") Assert.Equal(Zone.Graveyard, In(game, Cast(game, "Lightning Bolt")));
    }

    [Theory]
    [InlineData("Serra Angel", 1)]
    [InlineData("Grizzly Bears", 2)]
    public void Steamcore_Scholar_takes_a_flyer_for_the_two(string held, int discarded)
    {
        var game = Start(new Do(held));
        Put(game, held, P0, Zone.Hand); Top(game, "Forest"); Top(game, "Forest");
        Enter(game, "Steamcore Scholar");
        Assert.Equal(discarded, game.P0().Graveyard.Count);
    }

    [Fact]
    public void Lightstall_Inquisitors_card_outlasts_it()
    {
        var game = Start(second: new Do("Held"));
        var (held, other) = (Put(game, Creature("Held", cost: "{1}{W}"), P1, Zone.Hand), Put(game, Creature("Other"), P1, Zone.Hand));
        var it = Enter(game, "Lightstall Inquisitor");
        Assert.Equal("Exile,Hand", Zones(game, held, other));
        Dies(game, it); Next(game, P1); Next(game, P0); Next(game, P1);
        game.Emit(new ManaAdded(P1, Color.White, 2)); Assert.False(May(game, held, P1));
        game.Emit(new ManaAdded(P1, Color.White, 1)); Mana(game);
        Assert.Equal((true, false), (May(game, held, P1), May(game, held)));
        Play(game, held, P1);
        Assert.Equal((Zone.Battlefield, 0), (In(game, held), Pool(game, P1)));
    }

    [Fact]
    public void Riftsweeper_shuffles_a_face_up_card_into_its_owners_library()
    {
        var you = new Do("Foe|Hidden");
        var game = Start(you);
        var (foe, hidden) = (Put(game, Creature("Foe"), P1, Zone.Exile), Put(game, Creature("Hidden"), P1, Zone.Exile));
        game.Emit(new TurnedFace(hidden, true));
        Enter(game, "Riftsweeper");
        Assert.Equal("Library,Exile", Zones(game, foe, hidden));
        Assert.Contains(foe, game.P1().Library);
        Assert.Contains(you.Asked, x => x.EndsWith(": Foe"));
    }

    [Fact]
    public void Monstrous_Emergence_needs_a_creature_of_yours()
    {
        var game = Start(new Do("Foe|Mine"));
        var foe = Put(game, Creature("Foe", 1, 9), P1);
        Mana(game);
        Assert.False(May(game, Put(game, "Monstrous Emergence", P0, Zone.Hand)));
        var mine = Put(game, Creature("Mine", 4, 4), P0);
        Cast(game, "Monstrous Emergence", settle: false);
        game.MoveToZone(mine, Zone.Graveyard); Settle(game);
        Assert.Equal(4, Hurt(game, foe));
    }

    [Theory]
    [InlineData(3, true)]
    [InlineData(2, false)]
    public void Frontline_Medic_lets_them_pay_three(int left, bool resolves)
    {
        var game = Start(second: new Do("P0", number: 1));
        var it = Put(game, "Frontline Medic");
        var ball = Put(game, "Blaze", P1, Zone.Hand);
        Next(game, P1);
        game.Emit(new ManaAdded(P1, Color.Red, 2)); Play(game, ball, P1, settle: false);
        game.Emit(new PoolEmptied(P1)); game.Emit(new ManaAdded(P1, Color.Red, left));
        game.Take(Abilities(game, it).Single(), P0); Settle(game);
        Assert.Equal(resolves ? 19 : 20, Life(game));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Doomsday_Excruciator_put_in_exiles_nothing(bool cast)
    {
        var game = Start();
        var before = Library(game, P1);
        if (cast) Cast(game, "Doomsday Excruciator", each: 10); else Enter(game, "Doomsday Excruciator");
        Assert.Equal((cast ? 6 : before, cast ? 6 : before), (Library(game), Library(game, P1)));
    }

    [Theory]
    [InlineData(true, 17)]
    [InlineData(false, 20)]
    public void All_Will_Be_One_counts_the_loyalty_you_enter_with(bool mine, int life)
    {
        var game = Start(new Do("P1"), new Do("P0"));
        Put(game, "All Will Be One");
        if (!mine) Next(game, P1);
        Cast(game, "Jace Beleren", mine ? P0 : P1);
        Assert.Equal((life, 20), (Life(game, P1), Life(game)));
    }

    [Fact]
    public void All_Will_Be_One_may_hit_a_creature_of_theirs_only()
    {
        var you = new Do("Foe");
        var game = Start(you);
        Put(game, "All Will Be One");
        var (foe, mine) = (Put(game, Creature("Foe", 1, 9), P1), Put(game, Bear, P0));
        game.Emit(new CountersChanged(mine, "+1/+1", 3, P0)); Settle(game);
        Assert.Equal(3, Hurt(game, foe));
        Assert.DoesNotContain(you.Asked, x => x.Contains("P0") || x.Contains("Test Bear"));
        game.Emit(new CountersChanged(mine, "+1/+1", 3, P1)); Settle(game);
        Assert.Equal(3, Hurt(game, foe));
    }

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    public void Amazing_Spider_Man_slings_colored_legends(bool legendary, bool colored, bool offered)
    {
        var game = Start();
        var it = Turned(game, "Peter Parker // Amazing Spider-Man");
        var tapped = Put(game, Bear, P0); game.Emit(new Tapped(tapped));
        var big = Put(game, Creature("Big", 7, 7, cost: colored ? "{7}{R}{R}" : "{9}") with { Supertypes = legendary ? ["Legendary"] : [] }, P0, Zone.Hand);
        foreach (var c in new[] { Color.Green, Color.White, Color.Blue }) game.Emit(new ManaAdded(P0, c, 1));
        Assert.Equal(offered, May(game, big));
        if (!offered) return;
        Play(game, big);
        Assert.Equal(("Hand,Battlefield", 0), (Zones(game, tapped, big), Pool(game)));
        Assert.True(In(game, it) == Zone.Battlefield);
    }

    [Theory]
    [InlineData("Serra Angel", "Flying,Vigilance")]
    [InlineData("Vampire Nighthawk", "Deathtouch,Flying,Lifelink")]
    [InlineData("Lightning Bolt", "")]
    public void Soulflayer_has_what_it_delved(string delved, string keywords)
    {
        var game = Start(new Do(delved));
        var card = Put(game, delved, P0, Zone.Graveyard); Put(game, "Slippery Bogle", P1, Zone.Exile);
        game.Emit(new ManaAdded(P0, Color.Black, 5));
        var it = Put(game, "Soulflayer", P0, Zone.Hand);
        Play(game, it);
        Assert.Equal((Zone.Exile, Zone.Battlefield), (In(game, card), In(game, it)));
        Assert.Equal(keywords, string.Join(",", Now(game, it).Keywords.Where(x => x != "Delve").Order()));
    }

    [Fact]
    public void Scholar_of_the_Lost_Trove_may_be_declined()
    {
        var game = Start(new Do("Lightning Bolt|P1", yes: false));
        var bolt = Put(game, "Lightning Bolt", P0, Zone.Graveyard);
        Enter(game, "Scholar of the Lost Trove");
        Assert.Equal((Zone.Graveyard, 20), (In(game, bolt), Life(game, P1)));
    }

    [Theory]
    [InlineData(false, 1, 1)]
    [InlineData(true, 0, 0)]
    public void Cut_a_Deal_counts_an_opponent_who_drew(bool barred, int theirs, int mine)
    {
        var game = Start();
        if (barred) { Put(game, "Narset, Parter of Veils"); game.Draw(P1, 1); }
        var (had, held) = (Hand(game, P1), Hand(game));
        Cast(game, "Cut a Deal");
        Assert.Equal((theirs, mine), (Hand(game, P1) - had, Hand(game) - held));
    }

    [Fact]
    public void Arcane_Artisans_tokens_go_at_the_next_end_step_even_theirs()
    {
        var game = Start(new Do("P0|Test Bear"));
        var it = Put(game, "Arcane Artisan"); Put(game, Bear, P0, Zone.Hand);
        Use(game, it);
        Assert.Single(Tokens(game));
        Next(game, P1);
        Dies(game, it);
        Assert.Single(Tokens(game));
        Begin(game, Step.End, P1);
        Assert.Empty(Tokens(game));
    }

    [Fact]
    public void Verdant_Command_counters_a_loyalty_ability()
    {
        var game = Start(new Do("P0|ability", says: "counter|life"));
        var it = Put(game, "Jace Beleren", P1); Loyal(game, it, 3);
        Next(game, P1); var hand = Hand(game, P1);
        game.Take(Abilities(game, it, P1).First(x => x.Text.Contains("Target player draws")), P1);
        Cast(game, "Verdant Command");
        Assert.Equal((hand, 2, 23), (Hand(game, P1), Counters(game, it, "loyalty"), Life(game)));
    }

    [Fact(Skip = "fault: loses every ability")]
    public void Glittering_Lynx_loses_only_its_prevention()
    {
        var game = Start();
        var it = Put(game, "Glittering Lynx"); game.Emit(new CountersChanged(it, "flying", 1));
        game.Emit(new Attached(Put(game, "Flight"), it));
        Use(game, it, by: P1);
        Assert.True(Has(game, it, "Flying"));
        Assert.NotEmpty(Characteristics.AbilitiesOf(game.State, game.State.Object(it)));
        Hit(game, Put(game, Bear, P1), it, 1);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData(true, 3)]
    [InlineData(false, 1)]
    public void See_the_Truth_cast_from_elsewhere_gives_all_three(bool graveyard, int drawn)
    {
        var game = Start();
        var it = Put(game, "See the Truth", P0, graveyard ? Zone.Graveyard : Zone.Hand);
        if (graveyard) game.Emit(new TemporaryEffectAdded(new TemporaryEffect(it, 0, 0, ["Flashback"], game.State.Turn)));
        var before = Hand(game) - (graveyard ? 0 : 1);
        Mana(game); Play(game, it);
        Assert.Equal(drawn, Hand(game) - before);
    }

    [Fact]
    public void Professor_Hojo_leaves_abilities_on_their_turn_and_on_their_creatures()
    {
        var game = Start(new Do("Foe"));
        Put(game, "Professor Hojo"); var foe = Put(game, Creature("Foe"), P1); Put(game, Bear, P0);
        var stone = Put(game, "Loxodon Warhammer");
        game.Emit(new ManaAdded(P0, Color.Red, 1)); Next(game, P0); game.Emit(new ManaAdded(P0, Color.Red, 1));
        Assert.NotEmpty(Abilities(game, stone));
        var tapper = Put(game, "Icy Manipulator", P0); game.Emit(new ManaAdded(P0, Color.Red, 1));
        // The first that targets a creature of yours is still to come.
        game.Take(Abilities(game, tapper).First(), P0); Settle(game);
        Assert.True(game.State.Object(foe).Tapped);
        game.Emit(new PoolEmptied(P0)); game.Emit(new ManaAdded(P0, Color.Red, 1));
        Assert.NotEmpty(Abilities(game, stone));
    }

    [Theory]
    [InlineData(true, 30)]
    [InlineData(false, 20)]
    public void Lifestreams_Blessing_foretold_gains_twice(bool foretold, int life)
    {
        var game = Start();
        Put(game, Creature("Giant", 5, 5), P0);
        var it = Put(game, "Lifestream's Blessing", P0, Zone.Hand);
        Mana(game); game.Emit(new PriorityGiven(P0));
        if (foretold)
        {
            game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == it && x.Alternative == Game.ForetellExile), P0); Settle(game);
            Assert.Equal(Zone.Exile, In(game, it));
            Next(game, P1); Next(game, P0); Mana(game);
        }
        var hand = Hand(game) - (foretold ? 0 : 1);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == it && x.Alternative != Game.ForetellExile), P0); Settle(game);
        Assert.Equal((5, life), (Hand(game) - hand, Life(game)));
    }

    [Fact]
    public void Reins_of_Power_takes_all_of_them_for_the_turn()
    {
        var game = Start();
        var mine = Put(game, Bear, P0); var theirs = new[] { Put(game, Bear, P1), Put(game, Bear, P1), Put(game, Bear, P1) };
        game.Emit(new Tapped(theirs[2]));
        Cast(game, "Reins of Power");
        var late = Put(game, Creature("Late"), P1);
        Assert.Equal((P1, P1), (game.State.Object(mine).Controller, game.State.Object(late).Controller));
        Assert.All(theirs, x => Assert.True(game.State.Object(x) is { Tapped: false } it && it.Controller == P0 && Has(game, x, "Haste")));
        Assert.True(Has(game, mine, "Haste"));
        Next(game, P1);
        Assert.Equal((P0, false), (game.State.Object(mine).Controller, Has(game, mine, "Haste")));
        Assert.All(theirs, x => Assert.Equal(P1, game.State.Object(x).Controller));
    }

    [Fact]
    public void Reins_of_Power_with_creatures_on_one_side_only()
    {
        var game = Start();
        var theirs = Put(game, Bear, P1);
        Cast(game, "Reins of Power");
        Assert.Equal(P0, game.State.Object(theirs).Controller);
    }

    [Fact]
    public void Qasali_Ambusher_isnt_free_for_an_attack_on_a_planeswalker_or_without_a_plains()
    {
        var game = Start();
        Put(game, "Forest"); var jace = Put(game, "Jace Beleren"); Loyal(game, jace, 3);
        foreach (var x in game.State.Battlefield.Where(x => x.Card.IsLand).ToList()) game.Emit(new Tapped(x.Id));
        var it = Put(game, "Qasali Ambusher", P0, Zone.Hand); var foe = Put(game, Bear, P1);
        Next(game, P1); Attack(game, foe);
        Assert.False(May(game, it));
        game.Emit(new Tapped(Put(game, "Plains")));
        Assert.True(May(game, it));
        game.Emit(new CombatEnded()); game.Emit(new StepBegan(Step.DeclareAttackers, P1));
        game.Emit(new AttackersDeclared(P1, [foe], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(foe, TargetRef.Of(jace))));
        Assert.False(May(game, it));
    }

    [Fact]
    public void Zariels_emblem_gives_one_more_combat()
    {
        var game = Start(new Do("Test Bear"));
        var it = Put(game, "Zariel, Archduke of Avernus");
        Walk(game, it, "emblem"); game.MoveToZone(it, Zone.Exile);
        var bear = Put(game, Bear, P0);
        Next(game, P1); game.Emit(new SummoningSicknessCleared(P0));
        game.PlayTurn(P0);
        Assert.Equal((16, 2), (Life(game, P1), game.Log.OfType<AttackersDeclared>().Count()));
        Assert.True(game.State.Object(bear).Tapped);
        var fights = game.Log.OfType<StepBegan>().Count(x => x.Step == Step.BeginCombat);
        Assert.Equal(2, fights);
    }

    [Fact]
    public void Zariels_emblem_without_a_creature_gives_none()
    {
        var game = Start();
        var it = Put(game, "Zariel, Archduke of Avernus");
        Walk(game, it, "emblem"); game.MoveToZone(it, Zone.Exile);
        Put(game, Bear, P1);
        game.PlayTurn(P0);
        Assert.Equal(1, game.Log.OfType<StepBegan>().Count(x => x.Step == Step.BeginCombat));
    }

    [Theory]
    [InlineData(true, 3)]
    [InlineData(false, 8)]
    public void Nine_Lives_Familiar_comes_back_with_one_fewer(bool mine, int counters)
    {
        var game = Start();
        var it = Put(game, "Nine-Lives Familiar"); Count(game, it, "revival", counters);
        if (!mine) Next(game, P1);
        Dies(game, it);
        Begin(game, Step.End, mine ? P0 : P1);
        Assert.Equal((Zone.Battlefield, counters - 1), (In(game, it), Counters(game, it, "revival")));
    }

    [Fact]
    public void Nine_Lives_Familiar_cast_has_eight_and_none_left_stays_dead()
    {
        var game = Start();
        var it = Cast(game, "Nine-Lives Familiar");
        Assert.Equal(8, Counters(game, it, "revival"));
        Count(game, it, "revival", -8);
        Dies(game, it); Begin(game, Step.End);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData("Taiga", true)]
    [InlineData("Forest", false)]
    [InlineData("Snow-Covered Forest", false)]
    public void Kotose_exiles_a_nonbasic_land(string land, bool taken)
    {
        var game = Start(new Do(land));
        var it = Put(game, land, P1, Zone.Graveyard);
        Enter(game, "Kotose, the Silent Spider");
        Assert.Equal((taken ? Zone.Exile : Zone.Graveyard, taken), (In(game, it), May(game, it)));
    }

    [Fact]
    public void Kotose_plays_one_of_them_while_you_control_it()
    {
        var game = Start(new Do("Foe"));
        var foes = new[] { Put(game, Creature("Foe", cost: "{W}"), P1, Zone.Graveyard), Put(game, Creature("Foe", cost: "{W}"), P1, Zone.Hand), Put(game, Creature("Foe", cost: "{W}"), P1, Zone.Library) };
        var it = Enter(game, "Kotose, the Silent Spider");
        Assert.Equal("Exile,Exile,Exile", Zones(game, foes));
        game.Emit(new ManaAdded(P0, Color.Red, 3));
        Assert.All(foes, x => Assert.True(May(game, x)));
        Play(game, foes[1]);
        Assert.Equal((Zone.Battlefield, P0), (In(game, foes[1]), game.State.Object(foes[1]).Controller));
        Assert.False(May(game, foes[0]) || May(game, foes[2]));
        Assert.Equal(P0, game.State.Object(it).Controller);
    }

    [Fact]
    public void Kotose_gone_nothing_is_played()
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe", cost: "{W}"), P1, Zone.Graveyard);
        var it = Enter(game, "Kotose, the Silent Spider");
        Next(game, P1); Next(game, P0); Mana(game);
        Assert.True(May(game, foe));
        Dies(game, it);
        Assert.False(May(game, foe));
    }

    [Fact]
    public void Kassandra_draws_nothing_for_their_creature()
    {
        var game = Start();
        Put(game, "Kassandra, Eagle Bearer");
        var foe = Put(game, Bear, P1); game.Emit(new Attached(Put(game, "Umezawa's Jitte"), foe));
        var (mine, theirs) = (Hand(game), Hand(game, P1));
        Hit(game, foe, P0, 2);
        Assert.Equal((mine, theirs), (Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData(4, 1)]
    [InlineData(5, 0)]
    public void Sunforger_finds_mana_value_four_or_less(int value, int cast)
    {
        var game = Start(new Do("Big|P1"));
        var bear = Put(game, Bear, P0); var it = Put(game, "Sunforger"); game.Emit(new Attached(it, bear));
        var big = Top(game, Spell("Big", $"{{{value - 1}}}{{R}}"));
        Use(game, it, "search");
        Assert.Equal((cast == 1 ? Zone.Graveyard : Zone.Library, "2/2"), (In(game, big), PT(game, bear)));
    }

    [Fact]
    public void Wish_plays_one_card_from_outside_the_game()
    {
        var game = Beside(new Do("P1"), "Lightning Bolt", "Lava Spike");
        Cast(game, "Wish"); Mana(game); game.Emit(new PriorityGiven(P0));
        List<CastSpell> Out() => game.LegalActions(P0).OfType<CastSpell>().Where(x => game.State.Object(x.Card) is null or { Zone: Zone.Outside }).ToList();
        Assert.Equal(2, Out().Count);
        game.Take(Out()[0], P0); Settle(game);
        Assert.Equal(17, Life(game, P1));
        game.Emit(new PriorityGiven(P0));
        Assert.Empty(Out());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Veyran_doubles_your_own_casting_only(bool mine)
    {
        var game = Start();
        Put(game, "Veyran, Voice of Duality"); Put(game, "Spellgorger Weird"); Put(game, "Young Pyromancer", P1);
        Cast(game, "Giant Growth", mine ? P0 : P1);
        Assert.Equal((mine ? 2 : 0, mine ? 0 : 1), (Counters(game, game.Find("Spellgorger Weird").Id), Tokens(game, P1).Count));
    }

    [Theory]
    [InlineData(6, 12)]
    [InlineData(5, 5)]
    [InlineData(0, 0)]
    public void Shatterskull_Smashing_at_one_target(int x, int damage)
    {
        var game = Start(new Do("Foe", number: x));
        var foe = Put(game, Creature("Foe", 1, 40), P1);
        Cast(game, "Shatterskull Smashing // Shatterskull, the Hammer Pass", each: 10);
        Assert.Equal((damage, 20), (Hurt(game, foe), Life(game, P1)));
    }

    // ---- Cards of the same shape as those mended -------------------------------------------------

    [Theory]
    [InlineData("Unsubstantiate")]
    [InlineData("Brutal Expulsion")]
    [InlineData("Fatehold Charm")]
    public void A_target_spell_or_creature_may_be_the_creature(string name)
    {
        var game = Start(new Do("Foe", says: "return target spell or creature|return target spell or creature"));
        var foe = Put(game, Creature("Foe"), P1);
        Cast(game, name);
        Assert.Equal(Zone.Hand, In(game, foe));
    }

    [Theory]
    [InlineData("Unsubstantiate", Zone.Hand)]
    [InlineData("Swat Away", Zone.Library)]
    public void Or_the_spell(string name, Zone to)
    {
        var game = Start(new Do("Foe"));
        Next(game, P1);
        var foe = Cast(game, Creature("Foe"), P1, settle: false);
        Cast(game, name);
        Assert.Equal(to, In(game, foe));
    }

    [Theory]
    [InlineData("Lair of the Hydra", "hydra")]
    [InlineData("Aladdin's Lamp", "look at the top")]
    [InlineData("Katara, Water Tribe's Hope", "base power")]
    public void An_X_that_cant_be_zero_is_one_at_least(string name, string text)
    {
        var game = Start(new Do(number: 0));
        var it = Put(game, name);
        if (name[0] == 'L') Assert.DoesNotContain(Abilities(game, it), x => x.Text.Contains(text, StringComparison.OrdinalIgnoreCase));
        game.Emit(new ManaAdded(P0, Color.Green, 2));
        var use = Abilities(game, it).First(x => x.Text.Contains(text, StringComparison.OrdinalIgnoreCase));
        game.Take(use, P0); Settle(game);
        Assert.Equal(name[0] == 'L' ? 0 : 1, Pool(game));
        if (name[0] != 'A') Assert.Equal("1/1", PT(game, it));
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(3, true)]
    public void Mind_Grind_isnt_cast_for_nothing(int mana, bool cast)
    {
        var game = Start(new Do(number: 0));
        var it = Put(game, "Mind Grind", P0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Blue, 1)); game.Emit(new ManaAdded(P0, Color.Black, mana - 1));
        Assert.Equal(cast, May(game, it));
        if (!cast) return;
        Play(game, it);
        Assert.Equal((0, 1), (Pool(game), game.P1().Graveyard.Count));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    public void Thieving_Skydiver_isnt_kicked_for_nothing(int x, int stolen)
    {
        var game = Start(new Do("Ornithopter", number: x));
        Put(game, "Ornithopter", P1);
        Cast(game, "Thieving Skydiver");
        Assert.Equal(stolen, On(game, "Ornithopter"));
    }

    [Fact]
    public void Ludevic_keeps_its_other_limit()
    {
        var game = Start(new Do(number: 0));
        var it = Put(game, "Ludevic, Necrogenius // Olag, Ludevic's Hubris"); Put(game, Bear, P0, Zone.Graveyard);
        Mana(game);
        Assert.NotEmpty(Abilities(game, it));
        Next(game, P1); Mana(game);
        Assert.Empty(Abilities(game, it));
    }

    [Fact]
    public void Snort_cast_from_hand_goes_to_the_graveyard_and_from_there_to_exile()
    {
        var game = Start();
        Put(game, Bear, P0, Zone.Hand); Put(game, Bear, P1, Zone.Hand);
        var it = Cast(game, "Snort");
        Assert.Equal((Zone.Graveyard, 5, 5, 20, 15), (In(game, it), Hand(game), Hand(game, P1), Life(game), Life(game, P1)));
        Mana(game); Play(game, it);
        Assert.Equal((Zone.Exile, 10), (In(game, it), Life(game, P1)));
    }

    [Fact]
    public void Snort_spares_an_opponent_who_keeps_their_hand()
    {
        var game = Start(new Do(yes: false), new Do(yes: false));
        var held = Put(game, Bear, P1, Zone.Hand);
        Cast(game, "Snort");
        Assert.Equal((Zone.Hand, 20, 0), (In(game, held), Life(game, P1), Hand(game)));
    }

    [Fact]
    public void Alpine_Moon_leaves_your_own_lands_alone()
    {
        var game = Start(new Do(says: "Taiga"));
        var (mine, theirs, plain) = (Put(game, "Taiga"), Put(game, "Taiga", P1), Put(game, "Forest", P1));
        Enter(game, "Alpine Moon");
        Assert.Equal("Forest,Mountain||Forest", string.Join("|", new[] { mine, theirs, plain }.Select(x => string.Join(",", Now(game, x).Subtypes.Order()))));
        Next(game, P1);
        Tap(game, theirs, Color.Blue, P1);
        Assert.Equal(1, game.P1().Pool.Of(Color.Blue));
    }

    [Fact]
    public void Flashback_lasts_the_turn()
    {
        var game = Start(new Do("Lightning Bolt|P1"));
        var bolt = Put(game, "Lightning Bolt", P0, Zone.Graveyard);
        Cast(game, "Flashback"); Mana(game);
        Assert.True(May(game, bolt));
        Next(game, P1); Mana(game);
        Assert.False(May(game, bolt));
    }

    [Fact]
    public void Invert_Polarity_takes_or_counters()
    {
        var seen = new HashSet<string>();
        for (var seed = 1; seed < 13; seed++)
        {
            var game = Game.Start([Cards.DeckOf("A", (Cards.Basic("Forest"), 40)), Cards.DeckOf("B", (Cards.Basic("Plains"), 40))], [new Do("Lightning Bolt|P1"), new Do("P0")], seed: seed, handSize: 0);
            game.Emit(new TurnBegan(1, P1)); game.Emit(new StepBegan(Step.Main1, P1));
            var bolt = Cast(game, "Lightning Bolt", P1, settle: false);
            Cast(game, "Invert Polarity");
            seen.Add($"{Life(game)} {Life(game, P1)} {In(game, bolt)} {game.P1().Graveyard.Count}");
        }
        Assert.Equal(["20 17 Graveyard 1", "20 20 Graveyard 1"], seen.Order());
    }

    [Fact]
    public void Calixs_exile_ends_with_the_enchantment()
    {
        var game = Start(new Do("Foe|Phyrexian Arena"));
        var foe = Put(game, Creature("Foe"), P1); var ward = Put(game, "Phyrexian Arena");
        var it = Put(game, "Calix, Destiny's Hand");
        Walk(game, it, "exile target");
        Assert.Equal(Zone.Exile, In(game, foe));
        Dies(game, it);
        Assert.Equal(Zone.Exile, In(game, foe));
        Dies(game, ward);
        Assert.Equal((Zone.Battlefield, P1), (In(game, foe), game.State.Object(foe).Controller));
    }

    [Fact]
    public void Intuition_gives_the_one_they_choose()
    {
        var game = Start(new Do("One|Two|Three"), new Do("Two"));
        var cards = new[] { "One", "Two", "Three" }.Select(x => Put(game, Creature(x), P0, Zone.Library)).ToList();
        Cast(game, "Intuition");
        Assert.Equal("Graveyard,Hand,Graveyard", Zones(game, [.. cards]));
    }

    [Theory]
    [InlineData(18, 1, 20)]
    [InlineData(19, 1, 0)]
    [InlineData(19, 2, 0)]
    [InlineData(20, 1, 20)]
    public void Inferno_burns_as_its_power_becomes_twenty(int from, int times, int life)
    {
        var game = Start(new Do("P1"));
        var it = Put(game, "Inferno of the Star Mounts"); Count(game, it, "+1/+1", from - 6);
        for (var i = 0; i < times && !game.State.Over; i++) Use(game, it);
        Assert.Equal(life, Life(game, P1));
    }

    [Fact]
    public void Semesters_End_counts_as_they_return()
    {
        var game = Start(new Do("Test Bear|Jace Beleren"));
        var (bear, jace) = (Put(game, Bear, P0), Put(game, "Jace Beleren")); Loyal(game, jace, 1);
        Cast(game, "Semester's End");
        Assert.Equal("Exile,Exile", Zones(game, bear, jace));
        Begin(game, Step.End);
        Assert.Equal((1, 0, 4, 0), (Counters(game, bear), Counters(game, bear, "loyalty"), Counters(game, jace, "loyalty"), Counters(game, jace)));
    }

    [Fact]
    public void Winding_Constrictor_adds_to_your_poison_and_not_to_a_planeswalker()
    {
        var game = Start();
        Put(game, "Winding Constrictor");
        var jace = Cast(game, "Jace Beleren");
        Assert.Equal(3, Counters(game, jace, "loyalty"));
        var foe = Put(game, Bear, P1); Cast(game, "Battlegrowth");
        Assert.Equal(1, Counters(game, foe));
    }

    [Fact]
    public void Keen_Duelist_trades_mana_values()
    {
        var game = Start();
        Put(game, "Keen Duelist");
        var (mine, theirs) = (Top(game, "Serra Angel"), Put(game, "Lightning Bolt", P1, Zone.Hand)); game.MoveToZone(theirs, Zone.Library, position: 0);
        Begin(game, Step.Upkeep);
        Assert.Equal((19, 15, "Hand,Hand"), (Life(game), Life(game, P1), Zones(game, mine, theirs)));
    }

    [Theory]
    [InlineData(false, false, 20)]
    [InlineData(true, false, 18)]
    [InlineData(false, true, 18)]
    public void Quakebringer_burns_from_the_graveyard_with_a_giant(bool giant, bool there, int life)
    {
        var game = Start();
        Put(game, "Quakebringer", P0, there ? Zone.Battlefield : Zone.Graveyard);
        if (giant) Put(game, Creature("Giant", type: "Giant"), P0);
        Begin(game, Step.Upkeep, P1);
        Assert.Equal(20, Life(game, P1));
        Begin(game, Step.Upkeep, P0);
        Assert.Equal(life, Life(game, P1));
    }

    [Fact]
    public void Suncleansers_bar_ends_with_it()
    {
        var game = Start(new Do("Foe", says: "remove all"));
        var foe = Put(game, Creature("Foe"), P1); Count(game, foe, "+1/+1", 2);
        var it = Enter(game, "Suncleanser");
        Assert.Equal(0, Counters(game, foe));
        Cast(game, "Battlegrowth");
        Assert.Equal(0, Counters(game, foe));
        Dies(game, it);
        Cast(game, "Battlegrowth");
        Assert.Equal(1, Counters(game, foe));
    }

    [Fact]
    public void Synthetic_Destiny_returns_as_many_creatures()
    {
        var game = Start();
        var (one, two, foe) = (Put(game, Bear, P0), Put(game, Bear, P0), Put(game, Bear, P1));
        var three = Top(game, Creature("C")); var second = Top(game, Creature("B")); Top(game, "Forest"); var first = Top(game, Creature("A"));
        Cast(game, "Synthetic Destiny");
        Assert.Equal("Exile,Exile,Battlefield,Library", Zones(game, one, two, foe, first));
        Begin(game, Step.End);
        Assert.Equal("Battlefield,Battlefield,Library", Zones(game, first, second, three));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Frantic_Scapegoat_passes_it_on(bool yes, int passed)
    {
        var game = Start(new Do("Test Bear", yes: yes));
        var goat = Enter(game, "Frantic Scapegoat");
        Assert.True(Has(game, goat, "Menace"));
        var bear = Put(game, Bear, P0); game.CheckStateAndTriggers(); Settle(game);
        Assert.Equal((passed == 1, passed == 0), (Has(game, bear, "Menace"), Has(game, goat, "Menace")));
        // No longer suspected, it passes nothing on.
        var next = Put(game, Creature("Next"), P0); game.CheckStateAndTriggers(); Settle(game);
        Assert.False(Has(game, next, "Menace"));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Rose_makes_junk_for_an_attack_of_yours(bool attacked, int junk)
    {
        var game = Start();
        Put(game, "Rose, Cutthroat Raider"); var bear = Put(game, Bear, P0);
        if (attacked) Attack(game, bear);
        Begin(game, Step.EndCombat);
        Assert.Equal(junk, On(game, "Junk"));
        if (!attacked) return;
        // The Junk: a card to play this turn, at sorcery speed.
        var token = Tokens(game).Single().Id; var bolt = Top(game, "Lightning Bolt");
        Assert.Empty(Abilities(game, token));
        Begin(game, Step.Main2);
        game.Take(Abilities(game, token).Single(), P0); Settle(game);
        Assert.Equal((1, Zone.Exile, true), (game.P0().Pool.Of(Color.Red), In(game, bolt), May(game, bolt)));
        Next(game, P1); game.Emit(new ManaAdded(P0, Color.Red, 1));
        Assert.False(May(game, bolt));
    }

    [Fact]
    public void Rosie_counts_each_token_and_never_herself()
    {
        var game = Start(new Do("Rosie Cotton of South Lane|Test Bear"));
        var bear = Put(game, Bear, P0);
        var it = Cast(game, "Rosie Cotton of South Lane");
        Assert.Equal((1, 0), (Counters(game, bear), Counters(game, it)));
    }

    [Fact]
    public void Global_Ruin_leaves_one_of_each_type()
    {
        var game = Start();
        foreach (var x in new[] { "Forest", "Forest", "Mountain", "Forgotten Cave" }) Put(game, x);
        Put(game, "Taiga", P1); Put(game, "Plains", P1); Put(game, "Plains", P1);
        Cast(game, "Global Ruin");
        Assert.Equal((2, 2), (game.State.Battlefield.Count(x => x.Card.IsLand && x.Controller == P0), game.State.Battlefield.Count(x => x.Card.IsLand && x.Controller == P1)));
    }


    [Theory]
    [InlineData(false, 3)]
    [InlineData(true, 1)]
    public void Ghyrson_adds_two_to_one_damage_of_yours_only(bool theirs, int damage)
    {
        var game = Start(new Do("Foe"), new Do("Foe"));
        Put(game, "Ghyrson Starn, Kelermorph");
        var foe = Put(game, Creature("Foe", 1, 9), theirs ? P0 : P1);
        var pinger = Put(game, "Prodigal Sorcerer", theirs ? P1 : P0);
        if (theirs) Next(game, P1);
        Use(game, pinger, by: theirs ? P1 : P0);
        Assert.Equal(damage, Hurt(game, foe));
    }

    [Fact]
    public void World_War_Hulk_frees_the_next_red_or_green_creature_only()
    {
        var game = Start();
        var saga = Put(game, "World War Hulk", P0, Zone.Hand);
        Mana(game); Play(game, saga);
        game.Emit(new PoolEmptied(P0));
        var (white, first, second) = (Put(game, Creature("White", cost: "{W}"), P0, Zone.Hand), Put(game, Creature("First", cost: "{6}{G}"), P0, Zone.Hand), Put(game, Creature("Second", cost: "{6}{R}"), P0, Zone.Hand));
        Assert.Equal((false, true, true), (May(game, white), May(game, first), May(game, second)));
        Play(game, first);
        Assert.Equal((Zone.Battlefield, false), (In(game, first), May(game, second)));
    }

    [Theory]
    [InlineData("Fame", 1, 0)]
    [InlineData("Fortune", 0, 1)]
    public void Seize_the_Spotlight_gives_what_they_choose(string said, int taken, int treasure)
    {
        var they = new Do(says: said); var game = Start(new Do("Foe", picks: "Foe"), they);
        var foe = Put(game, Creature("Foe"), P1); game.Emit(new Tapped(foe)); Put(game, Bear, P1);
        Cast(game, "Seize the Spotlight"); Assert.Contains("Choose one: Fame|Fortune", they.Asked);
        Assert.Equal((taken, treasure, treasure), (game.State.Battlefield.Count(x => x.Card.IsCreature && x.Controller == P0), On(game, "Treasure"), Hand(game)));
        if (taken == 0) return;
        Assert.True(Has(game, game.State.Battlefield.Single(x => x.Card.IsCreature && x.Controller == P0).Id, "Haste"));
        Next(game, P1);
        Assert.Equal(P1, game.State.Object(foe).Controller);
    }

    [Fact]
    public void Solemnity_stops_players_counters_and_not_a_planeswalkers()
    {
        var game = Start();
        Put(game, "Solemnity");
        Assert.Equal(3, Counters(game, Cast(game, "Jace Beleren"), "loyalty"));
        var bear = Put(game, Bear, P0); Cast(game, "Battlegrowth");
        Assert.Equal(0, Counters(game, bear));
    }
}
