using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Plays of cards whose line is written by hand, those of the much-played cards that some test names (the sixth parcel of them), in what those tests leave out. What must happen is taken from the card and the rules.</summary>
public sealed class HandWrittenLinesTests9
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

        public string Wants = wants;

        public readonly List<string> Asked = [];

        readonly List<string> _says = says?.Split('|').ToList() ?? [];

        static string NameOf(GameState state, TargetRef x) => x.IsAbility ? "ability" : x.IsPlayer ? "P" + x.Player.Value.Value : state.Object(x.Object.Value)?.Card.Name;

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case ChooseTargets targets:
                    var names = (targets.Slot is null && picks is not null ? picks : Wants).Split('|').ToList();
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
    public void Dominion_Saboteur_adds_to_what_it_would_enter_with()
    {
        var game = Start();
        var worker = Put(game, "Arcbound Worker", P1); Settle(game);
        Count(game, worker, "+1/+1", 1 - Counters(game, worker));
        var it = Cast(game, "Dominion Saboteur");
        Assert.Equal(2, Counters(game, it));
        var no = Start(new Do(yes: false));
        Put(no, Bear, P1);
        Assert.Equal("3/3", PT(no, Cast(no, "Dominion Saboteur")));
    }

    [Fact]
    public void The_Master_keeps_tokens_from_a_delayed_trigger()
    {
        var game = Start(new Do("Test Bear"));
        Put(game, "The Master, Multiplied");
        var kiki = Put(game, "Kiki-Jiki, Mirror Breaker");
        Put(game, Bear, P0);
        Use(game, kiki);
        Assert.Single(Tokens(game));
        Begin(game, Step.End);
        Assert.Single(Tokens(game));
        var them = Start(new Do(picks: "Test Bear"));
        Put(them, "The Master, Multiplied");
        var token = Put(them, Bear with { IsToken = true }, P0);
        Enter(them, "Fleshbag Marauder", P1);
        Assert.DoesNotContain(them.State.Battlefield, x => x.Id == token);
    }

    [Fact]
    public void Volos_journal_notes_one_type_of_your_choice()
    {
        var agent = new Do(says: "Elf");
        var game = Start(agent);
        var it = Enter(game, "Volo, Itinerant Scholar");
        var both = Creature("Both") with { Subtypes = ["Bear", "Elf"] };
        Cast(game, both);
        var hand = Hand(game);
        Use(game, it, "draw");
        Assert.Equal(1, Hand(game) - hand);
        game.Emit(new Untapped(it));
        Cast(game, both);
        Cast(game, both);
        hand = Hand(game);
        Use(game, it, "draw");
        Assert.Equal(2, Hand(game) - hand);
    }

    [Fact]
    public void Ellywicks_emblem_needs_no_dungeon_for_trample()
    {
        var game = Start();
        var it = Put(game, "Ellywick Tumblestrum");
        Walk(game, it, "emblem");
        var bear = Put(game, Bear, P0);
        Assert.Equal(("2/2", true, true), (PT(game, bear), Has(game, bear, "Trample"), Has(game, bear, "Haste")));
    }

    [Fact]
    public void Archmage_Ascension_replaces_each_draw_or_none()
    {
        foreach (var yes in new[] { true, false })
        {
            var game = Start(new Do("Wanted", yes: yes));
            Count(game, Put(game, "Archmage Ascension"), "quest", 6);
            for (var i = 0; i < 2; i++) Put(game, Creature("Wanted"), P0, Zone.Library);
            for (var i = 0; i < 5; i++) Top(game, "Forest");
            game.Draw(P0, 2); Settle(game);
            Assert.Equal(yes ? 2 : 0, game.P0().Hand.Count(x => game.State.Object(x).Card.Name == "Wanted"));
        }
    }

    [Theory]
    [InlineData("", 7, 7)]
    [InlineData("P1", 7, 10)]
    [InlineData("P0", 10, 7)]
    public void Torgaar_halves_a_player_or_no_one(string who, int mine, int theirs)
    {
        var game = Start(new Do(who, few: true));
        game.ChangeLife(P0, -13, "t"); game.ChangeLife(P1, -13, "t");
        Enter(game, "Torgaar, Famine Incarnate");
        Assert.Equal((mine, theirs), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Firions_token_equips_for_less_and_goes_at_the_next_upkeep()
    {
        var game = Start();
        Put(game, "Firion, Wild Rose Warrior");
        var hammer = Enter(game, "Loxodon Warhammer");
        var token = Tokens(game).Single().Id;
        game.Emit(new ManaAdded(P0, Color.Green, 1));
        Assert.Equal((0, 1), (Abilities(game, hammer).Count, Abilities(game, token).Count));
        Next(game, P1, Step.Upkeep);
        Assert.Equal((0, Zone.Battlefield), (Tokens(game).Count, In(game, hammer)));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void Follow_the_Lumarets_may_find_fewer_than_two(int creatures)
    {
        var agent = new Do();
        var game = Start(agent);
        foreach (var x in game.P0().Library.ToList()) game.MoveToZone(x, Zone.Exile);
        for (var i = 0; i < 4; i++) Top(game, i < creatures ? Bear : Spell("Bolt", "{R}"));
        game.ChangeLife(P0, 1, "t");
        var hand = Hand(game);
        Cast(game, "Follow the Lumarets");
        Assert.Equal((Math.Min(2, creatures), 4 - Math.Min(2, creatures)), (Hand(game) - hand, Library(game)));
    }

    [Fact]
    public void Brilliant_Ultimatum_plays_from_the_pile_you_pick()
    {
        var (me, them) = (new Do(says: "Island"), new Do("Island|Ape", few: true));
        var game = Start(me, them);
        var isle = Top(game, "Island"); var isle2 = Top(game, "Swamp"); var isle3 = Top(game, "Plains");
        var ape = Top(game, Creature("Ape")); var cat = Top(game, Creature("Cat"));
        Cast(game, "Brilliant Ultimatum");
        Assert.Contains(them.Asked, x => x.Contains("Separate"));
        Assert.Equal("Battlefield,Exile,Exile,Battlefield,Exile", Zones(game, isle, isle2, isle3, ape, cat));
    }

    [Fact]
    public void Narci_ignores_an_opponents_saga()
    {
        var game = Start();
        Put(game, "Narci, Fable Singer");
        var saga = Enter(game, "History of Benalia", P1);
        Count(game, saga, "lore", 1); Count(game, saga, "lore", 1);
        Assert.Equal((20, 20, Zone.Graveyard), (Life(game), Life(game, P1), In(game, saga)));
    }

    [Fact]
    public void Anowon_mills_for_rogues_only_and_draws_once()
    {
        var game = Start();
        Put(game, "Anowon, the Ruin Thief");
        var (a, b, c) = (Put(game, Creature("A", 1, 1, "Rogue"), P0), Put(game, Creature("B", 1, 1, "Rogue"), P0), Put(game, Creature("C", 3, 3), P0));
        for (var i = 0; i < 6; i++) Top(game, Bear, P1);
        var hand = Hand(game);
        Attack(game, a, b, c); Block(game); Clash(game);
        Assert.Equal((4, 1, 13), (game.P1().Graveyard.Count, Hand(game) - hand, Life(game, P1)));
    }

    [Fact]
    public void Denry_Klin_sees_himself_enter()
    {
        var game = Start(new Do(says: "+1/+1"));
        var it = Cast(game, "Denry Klin, Editor in Chief");
        Assert.Equal(2, Counters(game, it));
        Assert.Equal(2, Counters(game, Cast(game, Bear)));
        var foe = Put(game, Bear, P1);
        Settle(game);
        Assert.Equal(0, Counters(game, foe));
        Assert.All(new[] { Put(game, Bear with { IsToken = true }, P0) }, x => { Settle(game); Assert.Equal(0, Counters(game, x)); });
    }

    [Fact]
    public void Conundrum_Sphinx_keeps_each_players_own_name()
    {
        var game = Start(new Do(says: "Mine"), new Do(says: "Mine"));
        var it = Put(game, "Conundrum Sphinx");
        var (mine, theirs) = (Top(game, Creature("Mine")), Top(game, Creature("Theirs"), P1));
        Attack(game, it);
        Assert.Equal((Zone.Hand, theirs), (In(game, mine), game.P1().Library[^1]));
        var (mine2, theirs2) = (Top(game, Creature("Other")), Top(game, Creature("Mine"), P1));
        Attack(game, it);
        Assert.Equal((mine2, Zone.Hand), (game.P0().Library[^1], In(game, theirs2)));
    }

    [Theory]
    [InlineData(false, 4, 0, 2, 2)]
    [InlineData(true, 4, 1, 2, 1)]
    [InlineData(true, 2, 1, 1, 0)]
    [InlineData(false, 1, 0, 1, 0)]
    public void Verdant_Mastery_shares_what_it_finds(bool cheap, int basics, int theirs, int mine, int hand)
    {
        var game = Start();
        foreach (var x in game.P0().Library.ToList()) game.MoveToZone(x, Zone.Exile);
        for (var i = 0; i < 3; i++) Top(game, Bear);
        for (var i = 0; i < basics; i++) Top(game, "Island");
        var before = Hand(game);
        if (cheap) { var card = Put(game, "Verdant Mastery", P0, Zone.Hand); Mana(game); Otherwise(game, card, cast: true); }
        else Cast(game, "Verdant Mastery");
        Settle(game);
        Assert.Equal((theirs, mine, hand), (On(game, "Island", P1), On(game, "Island"), Hand(game) - before));
        Assert.All(game.State.Battlefield, x => Assert.True(x.Tapped));
    }

    [Theory]
    [InlineData("A|B", "A", "Battlefield,Battlefield,Graveyard")]
    [InlineData("A|B", "C", "Graveyard,Graveyard,Battlefield")]
    [InlineData("", "no cards", "Graveyard,Graveyard,Graveyard")]
    public void Boneyard_Parley_lets_the_opponent_split(string first, string says, string zones)
    {
        var (me, them) = (new Do(says: says), new Do(first, few: true));
        var game = Start(me, them);
        ObjectId[] ids = [Put(game, Creature("A"), P0, Zone.Graveyard), Put(game, Creature("B"), P1, Zone.Graveyard), Put(game, Creature("C"), P1, Zone.Graveyard)];
        Cast(game, "Boneyard Parley");
        Assert.Equal(zones, Zones(game, ids));
        Assert.All(ids.Where(x => In(game, x) == Zone.Battlefield), x => Assert.Equal(P0, game.State.Object(x).Controller));
    }

    [Fact]
    public void Shared_Fate_works_for_the_opponent()
    {
        var game = Start();
        Put(game, "Shared Fate");
        var mine = Top(game, "Island"); var theirs = Top(game, "Plains", P1);
        Next(game, P1);
        game.Draw(P1, 1); Settle(game);
        Assert.Equal((Zone.Exile, Zone.Library), (In(game, mine), In(game, theirs)));
        Assert.True(May(game, mine, P1));
        Assert.False(May(game, mine));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Nikos_shards_are_angels_until_the_end_step(bool token)
    {
        var game = Start(new Do("Serra Angel"));
        var it = Enter(game, "Niko, Light of Hope");
        game.Emit(new SummoningSicknessCleared(P0));
        var angel = Put(game, Named("Serra Angel") with { IsToken = token }, P0);
        Count(game, angel, "+1/+1", 1);
        var shards = Tokens(game).Where(x => x.Id != angel).Select(x => x.Id).ToList();
        Use(game, it, "exile");
        Assert.All(shards, x => Assert.Equal(("4/4", true), (PT(game, x), Has(game, x, "Flying"))));
        Begin(game, Step.End);
        Assert.All(shards, x => Assert.False(Now(game, x).IsCreature));
        Assert.Equal(token ? 0 : 1, game.State.Battlefield.Count(x => x.Id == angel));
    }

    [Theory]
    [InlineData("")]
    [InlineData("Test Bear")]
    public void Silver_Surfer_may_take_nothing_and_gives_back_to_owners(string wants)
    {
        var game = Start(new Do(wants, few: true));
        var bear = Put(game, Bear, P1);
        game.Emit(new ControlChanged(bear, P0));
        Cast(game, "Silver Surfer, Cosmic Voyager");
        Assert.Equal(wants == "" ? Zone.Battlefield : Zone.Exile, In(game, bear));
        Begin(game, Step.End);
        Assert.Equal((Zone.Battlefield, wants == "" ? P0 : P1), (In(game, bear), game.State.Object(bear).Controller));
    }

    [Theory]
    [InlineData("Big|Huge", 11, 2)]
    [InlineData("", 0, 0)]
    public void Stitcher_Geralf_exiles_those_you_choose(string picks, int power, int exiled)
    {
        var game = Start(new Do(picks, picks: picks, few: true));
        var it = Put(game, "Stitcher Geralf");
        Put(game, Creature("Huge", 9, 9), P1, Zone.Graveyard);
        Top(game, Creature("Big", 5, 5)); Top(game, Creature("Huge", 6, 6), P1); Top(game, Creature("Small", 1, 1));
        Use(game, it);
        Assert.Equal((power == 0 ? 0 : 1, exiled), (Tokens(game).Count, game.State.Objects.Values.Count(x => x.Zone == Zone.Exile)));
        if (power > 0) Assert.Equal($"{power}/{power}", PT(game, Tokens(game)[0].Id));
    }

    [Fact]
    public void Marshland_Bloodcaster_offers_only_the_very_next_spell()
    {
        var game = Start();
        var it = Put(game, "Marshland Bloodcaster");
        Use(game, it);
        var big = Put(game, Thing("Big", "{5}", "Artifact"), P0, Zone.Hand);
        Assert.Equal(1, Otherwise(game, big));
        Cast(game, Bear);
        Assert.Equal(0, Otherwise(game, big));
    }

    [Theory]
    [InlineData("draw", 18, 20)]
    [InlineData("exile", 18, 20)]
    [InlineData("add", 18, 20)]
    public void Zuko_does_the_one_chosen(string says, int life, int theirs)
    {
        var game = Start(new Do(says: says));
        var it = Put(game, "Zuko, Conflicted");
        var hand = Hand(game);
        Begin(game, Step.Main1);
        Assert.Equal((life, theirs), (Life(game), Life(game, P1)));
        Assert.Equal((says == "draw" ? 1 : 0, says == "exile" ? P1 : P0, says == "add" ? 1 : 0), (Hand(game) - hand, game.State.Object(it).Controller, Pool(game)));
        if (says != "exile") return;
        Next(game, P1);
        Assert.Equal((18, 18), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData("shirei")]
    [InlineData("card")]
    [InlineData("stolen")]
    [InlineData("borrowed")]
    public void Shirei_knows_the_card_and_herself(string what)
    {
        var game = Start();
        var it = Put(game, "Shirei, Shizo's Caretaker");
        var owner = what == "borrowed" ? P1 : P0;
        var small = Put(game, Creature("Small", 1, 1), owner);
        if (what is "stolen" or "borrowed") game.Emit(new ControlChanged(small, owner == P0 ? P1 : P0));
        Dies(game, small);
        if (what == "shirei") { game.MoveToZone(it, Zone.Exile); game.MoveToZone(it, Zone.Battlefield); }
        if (what == "card") { game.MoveToZone(small, Zone.Hand); game.MoveToZone(small, Zone.Graveyard); }
        Begin(game, Step.End);
        Assert.Equal((what == "stolen" ? Zone.Battlefield : Zone.Graveyard, P0), (In(game, small), what == "stolen" ? game.State.Object(small).Controller : P0));
    }

    [Fact]
    public void Spider_Verse_waits_until_you_do_copy()
    {
        var me = new Do(yes: false);
        var game = Start(me);
        Put(game, "Spider-Verse");
        foreach (var i in Enumerable.Range(0, 3)) { var card = Put(game, Bear, P0, Zone.Exile); }
        var ids = game.State.Objects.Values.Where(x => x.Zone == Zone.Exile).Select(x => x.Id).ToList();
        void Go(ObjectId id) { game.CastFree(id, P0); Settle(game); }
        Go(ids[0]);
        Assert.Empty(Tokens(game));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Dubious_Challenge_offers_one_to_the_opponent(bool takes)
    {
        var game = Start(new Do(picks: "Big|Small"), new Do(yes: takes, picks: takes ? "Big" : "", few: true));
        var (big, small) = (Top(game, Creature("Big", 9, 9)), Top(game, Creature("Small", 1, 1)));
        Cast(game, "Dubious Challenge");
        Assert.Equal((takes ? P1 : P0, P0, "Battlefield,Battlefield"), (game.State.Object(big).Controller, game.State.Object(small).Controller, Zones(game, big, small)));
    }

    [Theory]
    [InlineData(true, 2, 5, 20, 0)]
    [InlineData(false, 2, 5, 15, 2)]
    public void Soul_Echo_replaces_all_of_it_if_the_opponent_says_so(bool yes, int counters, int damage, int life, int left)
    {
        var (me, them) = (new Do(), new Do(yes: yes));
        var game = Start(me, them);
        var it = Put(game, "Soul Echo");
        Count(game, it, "echo", counters);
        var foe = Put(game, Bear, P1);
        Begin(game, Step.Upkeep);
        Hit(game, foe, P0, damage);
        Assert.Equal((life, left), (Life(game), Counters(game, it, "echo")));
    }

    [Fact]
    public void The_Rani_investigates_for_her_marked_ally()
    {
        var game = Start(new Do("Test Bear"));
        var bear = Put(game, Bear, P0);
        Enter(game, "The Rani");
        Assert.Equal("4/4", PT(game, bear));
        Hit(game, bear, P1, 4);
        Assert.Contains(Tokens(game), x => x.Card.Subtypes.Contains("Clue"));
    }

    [Theory]
    [InlineData("A", "A", "Graveyard,Battlefield,Battlefield")]
    [InlineData("A", "B", "Battlefield,Graveyard,Battlefield")]
    [InlineData("", "no cards", "Battlefield,Battlefield,Battlefield")]
    public void Make_an_Example_of_the_pile_you_pick(string first, string says, string zones)
    {
        var (me, them) = (new Do(says: says), new Do(first, few: true));
        var game = Start(me, them);
        ObjectId[] ids = [Put(game, Creature("A"), P1), Put(game, Creature("B"), P1), Put(game, Bear, P0)];
        Cast(game, "Make an Example");
        Assert.Equal((zones, 1), (Zones(game, ids), me.Asked.Count(x => x.Contains("pile"))));
    }

    [Fact]
    public void Call_for_Aid_leaves_their_planeswalker_open()
    {
        var game = Start(new Do());
        Loyal(game, Put(game, "Ajani Goldmane", P1), 9);
        Put(game, Bear, P1);
        Cast(game, "Call for Aid");
        Assert.Equal("Test Bear>Ajani Goldmane", Declared(game));
    }

    [Fact]
    public void Feather_copies_for_those_you_choose()
    {
        var game = Start(new Do("Feather, Radiant Arbiter", picks: "A"));
        var it = Put(game, "Feather, Radiant Arbiter");
        var (a, b) = (Put(game, Creature("A"), P0), Put(game, Creature("B"), P0));
        Cast(game, "Giant Growth");
        Assert.Equal(("7/6", "5/5", "2/2"), (PT(game, it), PT(game, a), PT(game, b)));
    }

    [Fact]
    public void Cryptic_Gateway_asks_only_after_the_two_tapped()
    {
        var game = Start(new Do("A|B|Wanted", picks: "A|B|Wanted"));
        var gate = Put(game, "Cryptic Gateway");
        game.Emit(new Tapped(Put(game, Creature("Off", type: "Elf"), P0)));
        game.Emit(new Tapped(Put(game, Creature("Theirs", type: "Elf"), P1)));
        Put(game, Creature("A", type: "Goblin"), P0); Put(game, Creature("B", type: "Goblin"), P0);
        var wanted = Put(game, Creature("Wanted", type: "Goblin"), P0, Zone.Hand);
        Use(game, gate);
        Assert.Equal(Zone.Battlefield, In(game, wanted));
    }

    [Theory]
    [InlineData(0, 2, false)]
    [InlineData(1, 1, false)]
    [InlineData(1, 2, true)]
    public void Etrata_needs_a_creature_and_three_hits(int creatures, int before, bool lost)
    {
        var game = Start();
        var it = Put(game, "Etrata, the Silencer");
        for (var i = 0; i < before; i++) Count(game, Put(game, Bear, P1, Zone.Exile), "hit", 1);
        for (var i = 0; i < creatures; i++) Put(game, Bear, P1);
        Hit(game, it, P1, 3);
        Assert.Equal(lost, game.P1().Lost);
        // (With the third hit the game is over, and nothing is left to shuffle.)
        if (!lost) Assert.Equal(creatures == 0 ? Zone.Battlefield : Zone.Library, In(game, it));
    }

    [Fact]
    public void Xu_Ifits_skeleton_has_no_enters_trigger()
    {
        var game = Start();
        var it = Put(game, "Xu-Ifit, Osteoharmonist");
        var elf = Put(game, "Elvish Visionary", P0, Zone.Graveyard);
        var hand = Hand(game);
        Use(game, it);
        Assert.Equal((Zone.Battlefield, 0), (In(game, elf), Hand(game) - hand));
        Assert.True(Now(game, elf).Subtypes.Contains("Skeleton") && Now(game, elf).Subtypes.Contains("Elf"));
        Next(game, P1);
        Assert.Empty(Now(game, elf).Abilities);
    }

    [Theory]
    [InlineData("Forest", 1)]
    [InlineData("", 0)]
    public void Preston_Garvey_settles_a_land_or_none(string wants, int made)
    {
        var game = Start(new Do(wants, few: true));
        var land = Put(game, "Forest");
        Put(game, "Preston Garvey, Minuteman");
        Begin(game, Step.BeginCombat);
        Assert.Equal(made, Tokens(game).Count);
        if (made == 0) return;
        Tap(game, land, Color.Blue);
        Assert.Equal(1, game.P0().Pool.Of(Color.Blue));
    }

    [Fact]
    public void Twins_of_Discord_call_a_token_even()
    {
        var game = Start(new Do(says: "Even"));
        var it = Put(game, "Twins of Discord");
        var token = Put(game, Creature("Token", cost: "") with { IsToken = true }, P1);
        var odd = Put(game, Creature("Odd", cost: "{G}"), P1);
        Attack(game, it);
        Assert.Equal((true, false), (Now(game, token).Cant("Block"), Now(game, odd).Cant("Block")));
        Next(game, P1);
        Assert.False(Now(game, token).Cant("Block"));
    }

    [Theory]
    [InlineData(1, "Shark", 3)]
    [InlineData(2, "Octopus", 8)]
    public void Fishers_Talent_changes_other_fish_whole(int levels, string type, int power)
    {
        var game = Start();
        var it = Put(game, "Fisher's Talent");
        for (var i = 0; i < levels; i++) Use(game, it, "level");
        Count(game, Put(game, Creature("Mine"), P0), "+1/+1", 1);
        Cast(game, "Exotic Pets");
        var made = Tokens(game);
        Assert.Equal(2, made.Count);
        Assert.All(made, x => Assert.True(x.Card.Subtypes.SequenceEqual([type]) && !Now(game, x.Id).Cant("BeBlocked")));
        Assert.Equal(2 * power + 1, made.Sum(x => Now(game, x.Id).Power));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Mangaras_Blessing_comes_back_if_it_stayed(bool moved)
    {
        var game = Start(new Do("P1"), new Do("Mangara's Blessing"));
        var it = Put(game, "Mangara's Blessing", P1, Zone.Hand);
        Cast(game, "Mind Rot");
        Assert.Equal((22, Zone.Graveyard), (Life(game, P1), In(game, it)));
        if (moved) { game.MoveToZone(it, Zone.Exile); game.MoveToZone(it, Zone.Graveyard); }
        Begin(game, Step.End);
        Assert.Equal(moved ? Zone.Graveyard : Zone.Hand, In(game, it));
    }

    [Theory]
    [InlineData("Human", "", 1)]
    [InlineData("Elf", "", 2)]
    [InlineData("Elf", "Elf", 1)]
    [InlineData("", "", 2)]
    public void Volo_copies_what_is_new(string type, string grave, int made)
    {
        var game = Start();
        Put(game, "Volo, Guide to Monsters");
        if (grave != "") Put(game, Creature("Dead", type: grave), P0, Zone.Graveyard);
        Put(game, Creature("Foe", type: "Elf"), P1);
        Cast(game, Creature("New") with { Subtypes = type == "" ? [] : [type] });
        Assert.Equal(made, On(game, "New"));
    }

    [Theory]
    [InlineData("mine", true)]
    [InlineData("theirs", false)]
    [InlineData("their dead", true)]
    [InlineData("exiled", false)]
    public void Churning_Reservoir_wants_oil_spent(string what, bool can)
    {
        var game = Start();
        var it = Put(game, "Churning Reservoir");
        var oiled = Put(game, Bear, what.StartsWith("their") ? P1 : P0);
        Count(game, oiled, "oil", 2);
        Mana(game);
        Assert.Empty(Abilities(game, it));
        if (what == "their dead") Dies(game, oiled); else if (what == "exiled") game.MoveToZone(oiled, Zone.Exile); else Count(game, oiled, "oil", -1);
        Assert.Equal(can, Abilities(game, it).Count > 0);
        Next(game, P1);
        Mana(game);
        Assert.Empty(Abilities(game, it));
    }

    [Theory]
    [InlineData(2, true, 2)]
    [InlineData(3, true, 3)]
    [InlineData(4, true, 0)]
    [InlineData(1, true, 0)]
    [InlineData(3, false, 0)]
    public void Zimone_likes_primes(int lands, bool today, int size)
    {
        var game = Start();
        Put(game, "Zimone, All-Questioning");
        for (var i = 0; i < lands; i++) Put(game, "Forest");
        if (!today) { Next(game, P1); Next(game, P0); }
        Begin(game, Step.End);
        Assert.Equal(size > 0 ? [$"{size}/{size}"] : [], Tokens(game).Select(x => PT(game, x.Id)));
    }

    [Fact]
    public void Supper_for_Spiders_serves_food_with_its_abilities()
    {
        var game = Start();
        var angel = Put(game, "Serra Angel", P1);
        var mine = Put(game, Bear, P0);
        var lent = Put(game, Bear, P1);
        var old = Put(game, Bear, P1, Zone.Graveyard);
        game.Emit(new ControlChanged(lent, P0));
        foreach (var x in new[] { angel, mine, lent }) Dies(game, x);
        Cast(game, "Supper for Spiders");
        Assert.Equal("Battlefield,Graveyard,Battlefield,Graveyard", Zones(game, angel, mine, lent, old));
        Assert.Equal(("Artifact", "Food", true, P0), (string.Join(" ", Now(game, angel).Types), string.Join(" ", Now(game, angel).Subtypes), Has(game, angel, "Flying"), game.State.Object(angel).Controller));
        Next(game, P1); Next(game, P0);
        Use(game, angel);
        Assert.Equal((23, Zone.Graveyard), (Life(game), In(game, angel)));
    }

    [Theory]
    [InlineData("died", 2)]
    [InlineData("removed", 2)]
    [InlineData("theirs", 0)]
    [InlineData("stolen", 2)]
    [InlineData("entered", 2)]
    public void Iridescent_Hornbeetle_counts_what_you_put(string what, int made)
    {
        var game = Start();
        Put(game, "Iridescent Hornbeetle");
        if (what == "entered") Cast(game, Named("Arcbound Worker") with { });
        var bear = Put(game, Bear, P0);
        if (what == "entered") game.Emit(new CountersChanged(bear, "+1/+1", 1, P0));
        else game.Emit(new CountersChanged(bear, "+1/+1", 2, what == "theirs" ? P1 : P0));
        Settle(game);
        if (what == "died") Dies(game, bear);
        if (what == "removed") game.Emit(new CountersChanged(bear, "+1/+1", -2, P0));
        if (what == "stolen") game.Emit(new ControlChanged(bear, P1));
        Begin(game, Step.End);
        Assert.Equal(made, Tokens(game).Count);
    }

    [Theory]
    [InlineData(true, true, 1)]
    [InlineData(true, false, 0)]
    [InlineData(false, true, 0)]
    public void Warriors_Resolve_rewards_a_trained_attacker(bool attacks, bool counter, int drawn)
    {
        var game = Start();
        Put(game, "Warrior's Resolve");
        var (bear, other) = (Put(game, Bear, P0), Put(game, Creature("Other", 1, 1), P0));
        if (counter) Count(game, bear, "+1/+1", 1);
        Attack(game, attacks ? bear : other);
        var hand = Hand(game);
        Begin(game, Step.End);
        Assert.Equal(drawn, Hand(game) - hand);
    }

    [Fact]
    public void Sinister_Waltz_returns_both_that_are_left()
    {
        var game = Start();
        ObjectId[] ids = [Put(game, Creature("A"), P0, Zone.Graveyard), Put(game, Creature("B"), P0, Zone.Graveyard), Put(game, Creature("C"), P0, Zone.Graveyard)];
        Cast(game, "Sinister Waltz", settle: false);
        game.MoveToZone(ids[1], Zone.Exile);
        Settle(game);
        Assert.Equal("Battlefield,Exile,Battlefield", Zones(game, ids));
    }

    [Fact]
    public void Harold_and_Bob_stay_dead_without_a_forest_and_tap_for_three_with_one()
    {
        var game = Start();
        var it = Put(game, "Harold and Bob, First Numens");
        Put(game, "Forest", P1);
        Dies(game, it);
        Assert.Equal(Zone.Graveyard, In(game, it));
        var with = Start();
        var land = Put(with, "Forest");
        it = Put(with, "Harold and Bob, First Numens");
        Dies(with, it);
        with.Take(Abilities(with, land).Single(), P0);
        Assert.Empty(with.State.Stack);
        Assert.Equal((3, 2), (Pool(with), with.P0().CountersOf("rad")));
        with.MoveToZone(it, Zone.Hand);
        Assert.Equal(Zone.Hand, In(with, it));
    }

    [Fact]
    public void Inniaz_gives_though_there_is_nothing_to_take()
    {
        var game = Start();
        Put(game, "Inniaz, the Gale Force");
        var birds = Enumerable.Range(0, 3).Select(_ => Put(game, "Ornithopter")).ToArray();
        Put(game, "Plains", P1);
        Attack(game, birds);
        Assert.Equal(1, game.State.Battlefield.Count(x => x.Owner == P0 && x.Controller == P1));
        Assert.Equal(0, game.State.Battlefield.Count(x => x.Owner == P1 && x.Controller == P0));
    }

    [Fact]
    public void Sway_of_the_Stars_shuffles_to_owners()
    {
        var game = Start();
        var lent = Put(game, Bear, P1);
        game.Emit(new ControlChanged(lent, P0));
        var it = Cast(game, "Sway of the Stars");
        Assert.Equal((Zone.Graveyard, true, 7, 7), (In(game, it), game.P1().Library.Contains(lent) || game.P1().Hand.Contains(lent), Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData("foretold", 22)]
    [InlineData("exiled", 20)]
    [InlineData("valkyrie", 22)]
    [InlineData("theirs", 20)]
    public void Niko_Defies_Destiny_counts_foretold_cards(string what, int life)
    {
        var game = Start(new Do(picks: "Test Bear"));
        if (what == "valkyrie")
        {
            Put(game, Bear, P0, Zone.Hand);
            Enter(game, "Ethereal Valkyrie");
        }
        else if (what == "exiled") Put(game, "Augury Raven", P0, Zone.Exile);
        else
        {
            var who = what == "theirs" ? P1 : P0;
            var card = Put(game, "Augury Raven", who, Zone.Hand);
            if (what == "theirs") Next(game, P1);
            Mana(game, 4, who);
            game.Emit(new PriorityGiven(who));
            game.Take(game.LegalActions(who).First(x => x is CastSpell { Alternative: < -1 } c && c.Card == card), who);
            Assert.Equal(Zone.Exile, In(game, card));
            Next(game, P0);
        }
        Enter(game, "Niko Defies Destiny");
        Assert.Equal(life, Life(game));
    }

    [Fact]
    public void Tamiyos_crown_stuns_only_what_hits_the_monarch()
    {
        foreach (var monarch in new[] { true, false })
        {
            var game = Start();
            Put(game, "Tamiyo, Upriser Crowned");
            game.Emit(new BecameMonarch(monarch ? P0 : P1));
            var bear = Put(game, Bear, P1);
            Hit(game, bear, P0, 2);
            Assert.Equal((monarch, monarch ? 1 : 0), (game.State.Object(bear).Tapped, Counters(game, bear, "stun")));
        }
    }

    [Theory]
    [InlineData(2, "Dead", Zone.Graveyard)]
    [InlineData(3, "Dead", Zone.Battlefield)]
    [InlineData(3, "", Zone.Graveyard)]
    public void Geths_Summons_takes_up_to_one(int poison, string wants, Zone zone)
    {
        var me = new Do(wants, few: true);
        var game = Start(me);
        game.Emit(new PoisonChanged(P1, poison));
        var dead = Put(game, Creature("Dead"), P1, Zone.Graveyard);
        Cast(game, "Geth's Summons");
        Assert.Equal(zone, In(game, dead));
        if (zone == Zone.Battlefield) Assert.Equal((P0, P1), (game.State.Object(dead).Controller, game.State.Object(dead).Owner));
    }

    [Fact]
    public void Tariel_finds_nothing_in_an_empty_graveyard()
    {
        var game = Start();
        var it = Put(game, "Tariel, Reckoner of Souls");
        var spell = Put(game, "Shock", P1, Zone.Graveyard);
        var mine = Put(game, Bear, P0, Zone.Graveyard);
        Use(game, it);
        Assert.Equal("Graveyard,Graveyard", Zones(game, spell, mine));
    }

    [Fact]
    public void Second_Doctor_binds_those_who_drew_for_their_next_turn()
    {
        foreach (var draws in new[] { true, false })
        {
            var (me, them) = (new Do(yes: false), new Do(yes: draws));
            var game = Start(me, them);
            Put(game, "The Second Doctor");
            Loyal(game, Put(game, "Ajani Goldmane"), 4);
            var (mine, theirs) = (Hand(game), Hand(game, P1));
            Begin(game, Step.End);
            Assert.Equal((0, draws ? 1 : 0), (Hand(game) - mine, Hand(game, P1) - theirs));
            Next(game, P1);
            Put(game, Bear, P1);
            Assert.Equal(!draws, Offered(game, them) != "");
            Next(game, P0); Next(game, P1);
            if (draws) Assert.NotEqual("", Offered(game, them));
        }
    }

    [Fact]
    public void Call_for_Aid_forbids_sacrificing_them_this_turn_only()
    {
        var game = Start(new Do("P1"));
        var bear = Put(game, Bear, P1);
        Cast(game, "Call for Aid");
        Assert.Equal((P0, true), (game.State.Object(bear).Controller, Has(game, bear, "Haste")));
        Enter(game, "Fleshbag Marauder");
        Assert.Equal(Zone.Battlefield, In(game, bear));
        Next(game, P1);
        Assert.Equal(P1, game.State.Object(bear).Controller);
    }

    [Fact]
    public void Mysterious_Stranger_with_one_graveyard_copies_nothing()
    {
        var game = Start();
        var one = Put(game, "Shock", P1, Zone.Graveyard);
        Enter(game, "Mysterious Stranger");
        Assert.Equal((Zone.Exile, 20), (In(game, one), Life(game, P1)));
        var two = Start(new Do("P1|Shock"));
        ObjectId[] ids = [Put(two, "Shock", P1, Zone.Graveyard), Put(two, "Shock", P0, Zone.Graveyard), Put(two, "Shock", P0, Zone.Graveyard)];
        Enter(two, "Mysterious Stranger");
        Assert.Equal((2, 18), (ids.Count(x => In(two, x) == Zone.Exile), Life(two, P1)));
    }

    [Fact]
    public void Archmages_Newt_gives_the_cards_cost_or_nothing()
    {
        foreach (var saddled in new[] { false, true })
        {
            var game = Start(new Do("Shock|P1"));
            var it = Put(game, "Archmage's Newt");
            if (saddled) { Put(game, Creature("Rider", 5, 5), P0); Use(game, it, "saddle"); }
            var shock = Put(game, "Shock", P0, Zone.Graveyard);
            Hit(game, it, P1, 2);
            game.Emit(new PoolEmptied(P0));
            Assert.Equal(saddled, May(game, shock));
            game.Emit(new ManaAdded(P0, Color.Red, 1));
            Play(game, shock);
            Assert.Equal((16, Zone.Exile), (Life(game, P1), In(game, shock)));
        }
    }

    [Fact]
    public void Battlefield_Thaumaturge_counts_creatures_only()
    {
        var game = Start(new Do("P1"));
        Put(game, "Battlefield Thaumaturge");
        var bolt = Put(game, Spell("Bolt", "{1}{R}"), P0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Red, 1));
        Assert.False(May(game, bolt));
        var growth = Put(game, "Doom Blade", P0, Zone.Hand);
        Put(game, Bear, P1);
        Assert.False(May(game, growth));
        game.Emit(new ManaAdded(P0, Color.Black, 1));
        game.Emit(new PoolEmptied(P0));
        game.Emit(new ManaAdded(P0, Color.Black, 1));
        Assert.True(May(game, growth));
    }

    [Fact]
    public void Sizzling_Soloist_forces_the_second_ones_target()
    {
        var them = new Do(home: true);
        var game = Start(new Do("Foe"), them);
        Put(game, "Sizzling Soloist");
        var foe = Put(game, Creature("Foe"), P1);
        Put(game, Bear, P0); Settle(game);
        Assert.True(Now(game, foe).Cant("Block"));
        Next(game, P1);
        Assert.Equal("", Declared(game));
        Next(game, P0);
        Put(game, Bear, P0); Settle(game); Put(game, Bear, P0); Settle(game);
        Next(game, P1);
        Begin(game, Step.BeginCombat, P1);
        Assert.Equal("Foe>P0", Declared(game));
    }

    [Fact]
    public void Temporal_Anchor_exiles_as_many_as_went_down()
    {
        var game = Start(new Do("Test Bear"));
        var it = Put(game, "The Temporal Anchor");
        var (a, b) = (Top(game, Bear), Top(game, "Shock"));
        Begin(game, Step.Upkeep);
        Assert.Equal((Zone.Exile, Zone.Library), (In(game, a), In(game, b)));
        Begin(game, Step.Main1);
        Mana(game);
        Assert.True(May(game, a));
        Next(game, P1);
        Mana(game);
        Assert.False(May(game, a));
    }

    [Fact]
    public void Sands_of_Time_turns_only_that_players_things()
    {
        var game = Start();
        Put(game, "Sands of Time");
        var (up, down, foe) = (Put(game, Bear, P1), Put(game, "Forest", P1), Put(game, Bear, P0));
        var aura = Put(game, "Bitter Feud", P1);
        game.Emit(new Tapped(down));
        Next(game, P1, Step.Upkeep);
        Assert.Equal((true, false, false, false), (game.State.Object(up).Tapped, game.State.Object(down).Tapped, game.State.Object(foe).Tapped, game.State.Object(aura).Tapped));
    }

    [Fact]
    public void Tyvar_counts_the_mana_once_a_turn()
    {
        var game = Start();
        Put(game, "Tyvar the Bellicose");
        var elf = Put(game, "Llanowar Elves");
        Tap(game, elf); Settle(game);
        Assert.Equal(1, Counters(game, elf));
        game.Emit(new Untapped(elf));
        Tap(game, elf); Settle(game);
        Assert.Equal(1, Counters(game, elf));
        Next(game, P1);
        game.Emit(new Untapped(elf));
        Tap(game, elf); Settle(game);
        Assert.Equal(2, Counters(game, elf));
    }

    [Fact]
    public void Plague_of_Vermin_pays_no_more_than_life()
    {
        var game = Start(new Do(number: 3), new Do(number: 0));
        Cast(game, "Plague of Vermin");
        Assert.Equal((0, 20), (Tokens(game, P1).Count, Life(game, P1)));
        Assert.Equal(20 - Life(game), Tokens(game).Count);
    }

    [Fact]
    public void Masako_lets_only_your_tapped_creatures_block()
    {
        var agent = new Do();
        var game = Start(agent);
        Put(game, "Masako the Humorless");
        var bear = Put(game, Bear, P0);
        game.Emit(new Tapped(bear));
        var foe = Put(game, Creature("Foe"), P1);
        Next(game, P1);
        game.Emit(new Tapped(bear));
        Attack(game, foe);
        Assert.Contains("Test Bear>Foe", Offered(game, agent, true));
        Assert.True(game.State.Object(bear).Tapped);
    }

    [Fact]
    public void Wand_of_Orcus_arms_zombies_there_as_it_resolves()
    {
        var game = Start();
        var wand = Put(game, "Wand of Orcus");
        var (bear, zombie, foe) = (Put(game, Bear, P0), Put(game, Creature("Z", type: "Zombie"), P0), Put(game, Creature("Zf", type: "Zombie"), P1));
        game.Emit(new Attached(wand, bear));
        Attack(game, bear);
        var late = Put(game, Creature("Late", type: "Zombie"), P0);
        Assert.Equal((true, true, false, false), (Has(game, bear, "Deathtouch"), Has(game, zombie, "Deathtouch"), Has(game, foe, "Deathtouch"), Has(game, late, "Deathtouch")));
    }

    [Fact]
    public void Djinn_waits_out_combat()
    {
        var game = Start(new Do("A|B"));
        var it = Put(game, "Djinn of Infinite Deceits");
        var (a, b) = (Put(game, Creature("A"), P0), Put(game, Creature("B"), P1));
        game.Emit(new StepBegan(Step.BeginCombat, P0));
        Assert.Empty(Abilities(game, it));
        game.Emit(new StepBegan(Step.Main2, P0));
        Use(game, it);
        Assert.Equal((P1, P0), (game.State.Object(a).Controller, game.State.Object(b).Controller));
    }

    [Fact]
    public void Photons_mana_lasts_the_turn()
    {
        var game = Start();
        var it = Put(game, "Photon, Mighty Marvel");
        Hit(game, it, P1, 3);
        Assert.Equal(3, Pool(game));
        var empty = typeof(Game).GetMethod("EmptyPools", Hidden);
        empty.Invoke(game, null);
        Assert.Equal(3, Pool(game));
        Next(game, P1);
        empty.Invoke(game, null);
        Assert.Equal(0, Pool(game));
    }

    [Theory]
    [InlineData("{1}{R}", true, Zone.Battlefield)]
    [InlineData("{1}{R}", false, Zone.Library)]
    [InlineData("{7}{R}", true, Zone.Library)]
    public void Ryan_Sinclair_casts_small_spells(string cost, bool yes, Zone zone)
    {
        var game = Start(new Do(yes: yes));
        var it = Put(game, "Ryan Sinclair");
        var card = Top(game, Creature("Card", cost: cost)); var land = Top(game, "Forest");
        Attack(game, it);
        Assert.Equal((zone, Zone.Library), (In(game, card), In(game, land)));
        if (zone == Zone.Library) Assert.Equal(2, game.P0().Library.TakeLast(2).Count(x => x == card || x == land));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(10, 1)]
    [InlineData(11, 2)]
    public void Legate_Lanius_decimates_rounded_up(int creatures, int lost)
    {
        var game = Start();
        for (var i = 0; i < creatures; i++) Put(game, Bear, P1);
        Enter(game, "Legate Lanius, Caesar's Ace");
        Assert.Equal(lost, game.P1().Graveyard.Count);
    }

    [Theory]
    [InlineData("Shock", "Shock", false)]
    [InlineData("Shock", "Forest", true)]
    [InlineData("Ornithopter", "Mind Stone", true)]
    [InlineData("Forest", "Plains", false)]
    public void Demonic_Covenant_stays_if_types_differ(string a, string b, bool stays)
    {
        var game = Start();
        var it = Put(game, "Demonic Covenant");
        Top(game, a); Top(game, b);
        Begin(game, Step.End);
        Assert.Equal((stays ? Zone.Battlefield : Zone.Graveyard, 1), (In(game, it), Tokens(game).Count));
    }

    [Fact]
    public void Urianger_loses_track_when_he_comes_back()
    {
        var game = Start();
        var it = Put(game, "Urianger Augurelt");
        var card = Top(game, Thing("Rock", "{3}", "Artifact"));
        Use(game, it);
        var where = In(game, card);
        game.Emit(new Untapped(it));
        Use(game, it, "play");
        game.Emit(new PoolEmptied(P0));
        game.Emit(new ManaAdded(P0, Color.Red, 1));
        Assert.Equal((Zone.Exile, true), (where, May(game, card)));
        Next(game, P1); Next(game, P0);
        Mana(game);
        Assert.False(May(game, card));
        game.MoveToZone(it, Zone.Hand); game.MoveToZone(it, Zone.Battlefield);
        game.Emit(new SummoningSicknessCleared(P0));
        Use(game, it, "play");
        Assert.False(May(game, card));
    }

    [Fact]
    public void Iron_Mastiff_hits_someone()
    {
        var game = Start();
        var it = Put(game, "Iron Mastiff");
        Attack(game, it);
        Assert.Contains((Life(game), Life(game, P1)), new[] { (16, 20), (20, 16), (20, 12) });
    }

    [Theory]
    [InlineData(true, true, 1)]
    [InlineData(true, false, 0)]
    [InlineData(false, true, 0)]
    public void Eisenhorn_reveals_the_first_draw_only(bool first, bool yes, int made)
    {
        var game = Start(new Do(yes: yes));
        Put(game, "Inquisitor Eisenhorn");
        if (first) Top(game, "Forest"); 
        Top(game, first ? "Shock" : "Forest");
        if (!first) { game.Draw(P0, 1); Top(game, "Shock"); }
        game.Draw(P0, first ? 2 : 1); Settle(game);
        Assert.Equal(made, On(game, "Cherubael"));
    }

    [Fact]
    public void Nuka_Nuke_irradiates_through_their_next_turn()
    {
        var game = Start();
        var gun = Put(game, "Nuka-Nuke Launcher");
        var bear = Put(game, Bear, P0);
        game.Emit(new Attached(gun, bear));
        Attack(game, bear);
        int Rads() => game.P1().CountersOf("rad");
        Cast(game, "Shock", P1);
        Assert.Equal(2, Rads());
        Next(game, P1, Step.Upkeep);
        Cast(game, "Shock", P1);
        Assert.Equal(4, Rads());
        Cast(game, "Shock", P0);
        Next(game, P0, Step.Upkeep);
        Cast(game, "Shock", P1);
        Assert.Equal((4, 0), (Rads(), game.P0().CountersOf("rad")));
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 6)]
    public void Kosei_draws_while_all_three_hold(bool counter, int drawn)
    {
        var game = Start();
        var it = Put(game, "Kosei, Penitent Warlord");
        game.Emit(new Attached(Put(game, "Bonesplitter"), it));
        game.Emit(new Attached(Put(game, "Holy Strength"), it));
        if (counter) Count(game, it, "charge", 1);
        var hand = Hand(game);
        Hit(game, it, P1, 6);
        Assert.Equal((drawn, 14), (Hand(game) - hand, Life(game, P1)));
    }

    [Theory]
    [InlineData("{3}{R}", "{1}{G}", 18)]
    [InlineData("{R}", "{4}{G}", 16)]
    public void Lady_Loki_deals_the_difference_either_way(string cast, string found, int life)
    {
        var game = Start();
        Put(game, "Lady Loki, Agent of Chaos");
        var card = Top(game, Creature("Found", cost: found)); var land = Top(game, "Forest");
        var spell = Cast(game, Spell("Cast", cast));
        Assert.Equal((life, "Exile,Battlefield,Exile"), (Life(game, P1), Zones(game, spell, card, land)));
        var next = Cast(game, Spell("Cast", cast));
        Assert.Equal(Zone.Graveyard, In(game, next));
    }

    [Fact]
    public void Cass_moves_auras_and_equipment()
    {
        var game = Start(new Do("Heir|Holy Strength|Pacifism|Bonesplitter"));
        Put(game, "Cass, Hand of Vengeance");
        var (bear, heir) = (Put(game, Bear, P0), Put(game, Creature("Heir"), P0));
        var (aura, sword, theirs) = (Put(game, "Holy Strength"), Put(game, "Bonesplitter"), Put(game, "Pacifism", P1));
        foreach (var x in new[] { aura, sword, theirs }) game.Emit(new Attached(x, bear));
        Settle(game);
        Dies(game, bear);
        Assert.Equal(("Battlefield,Battlefield,Graveyard", heir, heir), (Zones(game, aura, sword, theirs), game.State.Object(aura).AttachedTo, game.State.Object(sword).AttachedTo));
    }

    [Theory]
    [InlineData("money")]
    [InlineData("friends")]
    [InlineData("#2")]
    public void Master_of_Ceremonies_asks_the_opponent(string says)
    {
        var game = Start(new Do(), new Do(says: says));
        Put(game, "Master of Ceremonies");
        var (mine, theirs) = (Hand(game), Hand(game, P1));
        Begin(game, Step.Upkeep);
        var cards = says == "#2" ? 1 : 0;
        Assert.Equal((1 - cards, 1 - cards, cards, cards), (Tokens(game).Count, Tokens(game, P1).Count, Hand(game) - mine, Hand(game, P1) - theirs));
    }

    [Theory]
    [InlineData("Shock", 0, 23)]
    [InlineData("Forest", 1, 20)]
    [InlineData("Dryad Arbor", 2, 20)]
    [InlineData("Serra Angel", 1, 20)]
    public void Misfortune_Teller_reads_the_card(string card, int made, int life)
    {
        var game = Start(new Do(card));
        Put(game, card, P1, Zone.Graveyard);
        Enter(game, "Misfortune Teller");
        Assert.Equal((made, life), (Tokens(game).Count, Life(game)));
    }

    [Theory]
    [InlineData("Ornithopter", "Serra Angel", true)]
    [InlineData("Ornithopter", "Mind Stone", true)]
    public void Legerdemain_swaps_things_that_share_a_type(string mine, string theirs, bool swapped)
    {
        var game = Start(new Do($"{mine}|{theirs}"));
        var (a, b) = (Put(game, mine), Put(game, theirs, P1));
        Cast(game, "Legerdemain");
        Assert.Equal(swapped ? (P1, P0) : (P0, P1), (game.State.Object(a).Controller, game.State.Object(b).Controller));
        Next(game, P1);
        Assert.Equal(P1, game.State.Object(a).Controller);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Retriever_Phoenix_may_replace_learning(bool yes)
    {
        var game = Start(new Do(yes: yes, few: true));
        var it = Put(game, "Retriever Phoenix", P0, Zone.Graveyard);
        Cast(game, "Eyetwitch");
        Dies(game, game.State.Battlefield.First(x => x.Card.Name == "Eyetwitch").Id);
        Assert.Equal(yes ? Zone.Battlefield : Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData(12, true)]
    [InlineData(11, false)]
    public void Desert_Were_Worm_wants_twelve_power(int power, bool untaps)
    {
        var game = Start();
        Put(game, "Desert Were-Worm");
        var (a, b) = (Put(game, Creature("A", power - 1, 5), P0), Put(game, Creature("B", 1, 1), P0));
        foreach (var x in new[] { a, b }) game.Emit(new Tapped(x));
        Attack(game, a, b);
        Assert.Equal((!untaps, !untaps), (game.State.Object(a).Tapped, game.State.Object(b).Tapped));
        foreach (var x in new[] { a, b }) game.Emit(new Tapped(x));
        Attack(game, a, b);
        Assert.True(game.State.Object(a).Tapped);
    }

    [Fact]
    public void Queen_Kayla_returns_one_of_each_value()
    {
        var game = Start(new Do("One|Two|Three", picks: "One|Two|Three"));
        var it = Put(game, "Queen Kayla bin-Kroog");
        foreach (var x in game.P0().Hand.ToList()) game.MoveToZone(x, Zone.Library);
        ObjectId[] ids = [Put(game, Creature("One", cost: "{R}"), P0, Zone.Hand), Put(game, Creature("One", cost: "{R}"), P0, Zone.Hand), Put(game, Creature("Two", cost: "{1}{R}"), P0, Zone.Hand), Put(game, Thing("Three", "{3}", "Artifact"), P0, Zone.Hand), Put(game, Creature("Four", cost: "{4}"), P0, Zone.Hand), Put(game, "Shock", P0, Zone.Hand)];
        Use(game, it);
        Assert.Equal((3, 6), (ids.Count(x => In(game, x) == Zone.Battlefield), Hand(game)));
        Assert.Equal("Battlefield,Battlefield,Graveyard,Graveyard", Zones(game, ids[2], ids[3], ids[4], ids[5]));
    }

    [Theory]
    [InlineData(true, true, 1)]
    [InlineData(false, true, 1)]
    [InlineData(true, false, 0)]
    [InlineData(false, false, 0)]
    public void Dragons_Disciple_sees_a_dragon(bool hand, bool dragon, int counters)
    {
        var game = Start();
        Put(game, Creature("Pet", type: dragon ? "Dragon" : "Bear"), P0, hand ? Zone.Hand : Zone.Battlefield);
        Assert.Equal(counters, Counters(game, Cast(game, "Dragon's Disciple")));
    }

    [Theory]
    [InlineData("Artifact Beast", false)]
    [InlineData("Theirs", true)]
    [InlineData("Token", false)]
    public void Missy_turns_the_dead_into_cybermen(string what, bool back)
    {
        var game = Start();
        Put(game, "Missy");
        var card = Creature("Dead", 5, 5);
        if (what == "Artifact Beast") card = card with { Types = ["Artifact", "Creature"] };
        var dead = Put(game, card with { IsToken = what == "Token" }, what == "Theirs" ? P1 : P0);
        Dies(game, dead);
        Assert.Equal(back, game.State.Battlefield.Any(x => x.Id == dead));
        if (!back) return;
        Assert.Equal((P0, true, true, "2/2"), (game.State.Object(dead).Controller, game.State.Object(dead).Tapped, game.State.Object(dead).FaceDown, PT(game, dead)));
        Assert.Equal(("Artifact Creature", "Cyberman"), (string.Join(" ", Now(game, dead).Types.Order()), string.Join(" ", Now(game, dead).Subtypes)));
    }

    [Theory]
    [InlineData("truth", "truth", 2, 20)]
    [InlineData("truth", "consequences", 1, 17)]
    [InlineData("consequences", "consequences", 0, 14)]
    public void Truth_or_Consequences_counts_each_vote(string mine, string theirs, int drawn, int life)
    {
        var game = Start(new Do(says: mine), new Do(says: theirs));
        var hand = Hand(game);
        Cast(game, "Truth or Consequences");
        Assert.Equal((drawn, life), (Hand(game) - hand, Life(game, P1)));
    }

    [Fact]
    public void Rose_Tyler_counts_suspended_cards_and_her_companions()
    {
        var game = Start();
        var it = Put(game, "Rose Tyler");
        var exiled = Put(game, "Rift Bolt", P0, Zone.Exile);
        Count(game, exiled, "time", 1);
        Count(game, Put(game, Bear, P0), "time", 3);
        Count(game, Put(game, Bear, P1), "time", 1);
        Count(game, Put(game, "Forest"), "charge", 1);
        Count(game, it, "time", 1);
        Attack(game, it);
        Assert.Equal(3, Counters(game, it, "time"));
    }

    [Fact]
    public void Seeker_of_Slaanesh_makes_one_attack()
    {
        var them = new Do(home: true);
        var game = Start(new Do(), them);
        Put(game, "Seeker of Slaanesh");
        Put(game, Bear, P1); Put(game, Bear, P1);
        Next(game, P1);
        Assert.Equal("Test Bear>P0", Declared(game));
    }

    [Theory]
    [InlineData(4, 2)]
    [InlineData(2, 1)]
    public void Neverwinter_Hydra_rolls_x_dice(int each, int least)
    {
        var game = Start();
        var it = Cast(game, "Neverwinter Hydra", each: each);
        Assert.True(Counters(game, it) >= least);
        Assert.Equal(Zone.Graveyard, In(game, Enter(game, "Neverwinter Hydra")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Helmut_Zemo_grows_if_he_casts(bool yes)
    {
        var game = Start(new Do("Shock|P1", yes: yes));
        var it = Put(game, "Helmut Zemo, Mastermind");
        var shock = Put(game, "Shock", P0, Zone.Graveyard);
        Mana(game);
        Attack(game, it);
        Assert.Equal((yes ? Zone.Exile : Zone.Graveyard, yes ? 1 : 0), (In(game, shock), Counters(game, it)));
        Assert.False(May(game, shock));
    }

    [Fact]
    public void Pirated_Copy_draws_for_its_namesakes_even_theirs()
    {
        var game = Start(new Do("Serra Angel"));
        var angel = Put(game, "Serra Angel", P1);
        var it = Cast(game, "Pirated Copy");
        Assert.Equal(("4/4", "Angel,Pirate"), (PT(game, it), string.Join(",", Now(game, it).Subtypes.Order())));
        var hand = Hand(game);
        Hit(game, it, P1, 4);
        Hit(game, angel, P0, 4);
        Hit(game, Put(game, Bear, P0), P1, 2);
        Assert.Equal(2, Hand(game) - hand);
    }

    [Fact]
    public void Angelic_Aberration_reads_base_size()
    {
        var game = Start(new Do("Small|Tall|Grown|Big", picks: "Small|Tall|Grown|Big"));
        ObjectId[] ids = [Put(game, Creature("Small", 1, 1), P0), Put(game, Creature("Tall", 1, 9), P0), Put(game, Creature("Grown", 1, 1), P0), Put(game, Creature("Big", 2, 2), P0)];
        Count(game, ids[2], "+1/+1", 4);
        Enter(game, "Angelic Aberration");
        Assert.Equal(("Graveyard,Graveyard,Graveyard,Battlefield", 3), (Zones(game, ids), Tokens(game).Count));
    }

    [Fact]
    public void Animal_Friend_counts_other_attachments()
    {
        var game = Start();
        var bear = Put(game, Bear, P0);
        foreach (var x in new[] { "Animal Friend", "Bonesplitter", "Holy Strength" }) game.Emit(new Attached(Put(game, x), bear));
        Attack(game, bear);
        Assert.Equal("3/3", PT(game, Tokens(game).Single().Id));
    }

    [Theory]
    [InlineData("P0", "ghoul", 1)]
    [InlineData("P1", "zombie", 0)]
    [InlineData("P0", "token", 0)]
    [InlineData("P0", "bear", 0)]
    public void The_Ghoul_irradiates_a_player(string who, string what, int treasure)
    {
        var game = Start(new Do(who, picks: who));
        var it = Put(game, "The Ghoul, Gunslinger");
        var other = Put(game, Creature("Other", type: what == "bear" ? "Bear" : "Mutant") with { IsToken = what == "token" }, P0);
        Dies(game, what == "ghoul" ? it : other);
        Assert.Equal((treasure, what is "token" or "bear" ? 0 : 2), (Tokens(game).Count, (who == "P0" ? game.P0() : game.P1()).CountersOf("rad")));
    }

    [Fact]
    public void The_Ghoul_targets_so_hexproof_players_are_out()
    {
        var game = Start(new Do("P1", picks: "P1"));
        var it = Put(game, "The Ghoul, Gunslinger");
        Put(game, "Witchbane Orb", P1);
        Dies(game, it);
        Assert.Equal((2, 0), (game.P0().CountersOf("rad"), game.P1().CountersOf("rad")));
    }

    [Fact]
    public void Sauron_makes_a_dinosaur_while_the_counter_lasts()
    {
        var game = Start(new Do("Serra Angel", says: "dinosaur"));
        var it = Put(game, "Sauron, Dino Devotee");
        var angel = Put(game, "Serra Angel", P1);
        Settle(game);
        Assert.Equal(("5/5", "Dinosaur", "Green", true), (PT(game, angel), string.Join(" ", Now(game, angel).Subtypes), string.Join(" ", Now(game, angel).Colors), Has(game, angel, "Flying")));
        Assert.Equal(1, Counters(game, angel, "saurian"));
        Count(game, angel, "saurian", -1);
        Assert.Equal(("4/4", "Angel"), (PT(game, angel), string.Join(" ", Now(game, angel).Subtypes)));
    }

    [Fact]
    public void Stick_Together_keeps_one_of_each_class()
    {
        var game = Start();
        ObjectId[] ids = [Put(game, Creature("C", type: "Cleric"), P0), Put(game, Creature("R", type: "Rogue"), P0), Put(game, Creature("R2", type: "Rogue"), P0), Put(game, Bear, P0), Put(game, Creature("W", type: "Wizard"), P1), Put(game, "Mind Stone", P1)];
        Cast(game, "Stick Together");
        Assert.Equal((2, 1, Zone.Graveyard, Zone.Battlefield), (game.State.Battlefield.Count(x => x.Controller == P0 && x.Card.IsCreature), On(game, "W", P1), In(game, ids[3]), In(game, ids[5])));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Ashnod_copies_abilities_paid_with_a_permanent(bool yes)
    {
        var game = Start(new Do("P1", yes: yes));
        Put(game, "Ashnod the Uncaring");
        var fanatic = Put(game, "Mogg Fanatic");
        Use(game, fanatic);
        Assert.Equal(yes ? 18 : 19, Life(game, P1));
        Use(game, Put(game, "Prodigal Sorcerer"));
        Assert.Equal(yes ? 17 : 18, Life(game, P1));
    }
    [Fact]
    public void Maddening_Imp_kills_those_that_stayed_home()
    {
        var game = Start(null, new Do(home: true));
        var it = Put(game, "Maddening Imp");
        Next(game, P1, Step.Upkeep);
        var (went, stays, wall, late) = (Put(game, Creature("Went"), P1), Put(game, Creature("Stays"), P1), Put(game, Creature("Wall", type: "Wall"), P1), Put(game, Creature("Mine"), P0));
        Use(game, it);
        Attack(game, went);
        Begin(game, Step.End, P1);
        Assert.Equal("Battlefield,Graveyard,Battlefield,Battlefield", Zones(game, went, stays, wall, late));
        game.Emit(new Untapped(it));
        Next(game, P0, Step.Upkeep);
        Mana(game);
        Assert.Empty(Abilities(game, it));
    }

    [Fact]
    public void Joyful_Stormsculptor_wants_convoke()
    {
        var game = Start(new Do("P1"));
        Put(game, "Joyful Stormsculptor");
        Cast(game, "Shock");
        Assert.Equal(18, Life(game, P1));
        Cast(game, Spell("Song", "{1}{G}") with { Keywords = ["Convoke"] });
        Assert.Equal(17, Life(game, P1));
        Cast(game, Spell("Song", "{1}{G}") with { Keywords = ["Convoke"] }, P1);
        Assert.Equal((20, 17), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Life_and_Limb_joins_both_kinds_everywhere()
    {
        var game = Start();
        var (mine, theirs, sap) = (Put(game, "Forest"), Put(game, "Dryad Arbor", P1), Put(game, Creature("Sap", 3, 3, "Saproling"), P0));
        Put(game, "Life and Limb");
        foreach (var x in new[] { mine, theirs, sap })
            Assert.Equal(("1/1", true, true, true, true), (PT(game, x), Now(game, x).IsCreature, Now(game, x).Types.Contains("Land"), Now(game, x).Subtypes.Contains("Forest"), Now(game, x).Subtypes.Contains("Saproling")));
        Assert.Contains("Dryad", Now(game, theirs).Subtypes);
        Tap(game, sap, Color.Green);
        Assert.Equal(1, Pool(game));
    }

    [Theory]
    [InlineData(20, 19)]
    [InlineData(1, 0)]
    public void Soulgorger_Orgg_gives_back_what_it_took(int life, int back)
    {
        var game = Start();
        game.ChangeLife(P0, life - 20, "t");
        var it = Enter(game, "Soulgorger Orgg");
        Assert.Equal(1, Life(game));
        game.ChangeLife(P0, 4, "t");
        game.MoveToZone(it, Zone.Hand); Settle(game);
        Assert.Equal(5 + back, Life(game));
    }

    [Theory]
    [InlineData("{1}{R}", 26)]
    [InlineData("{1}{B}", 26)]
    [InlineData("{1}{G}", 20)]
    public void Samite_Ministration_gains_each_time(string cost, int life)
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe", cost: cost), P1);
        Cast(game, "Samite Ministration");
        Hit(game, foe, P0, 2); Hit(game, foe, P0, 4);
        Assert.Equal(life, Life(game));
        Hit(game, Put(game, Creature("Other"), P1), P0, 1);
        Assert.Equal(life - 1, Life(game));
    }

    [Theory]
    [InlineData("Serra Angel", Zone.Library)]
    [InlineData("Shivan Dragon", Zone.Battlefield)]
    public void Sphinx_Ambassador_is_foiled_by_the_right_name(string named, Zone zone)
    {
        var game = Start(new Do("Serra Angel", picks: "Serra Angel"), new Do(says: named));
        var it = Put(game, "Sphinx Ambassador");
        var angel = Top(game, "Serra Angel", P1);
        Hit(game, it, P1, 5);
        Assert.Equal(zone, In(game, angel));
        if (zone == Zone.Battlefield) Assert.Equal(P0, game.State.Object(angel).Controller);
    }

    [Fact]
    public void Cherished_Hatchlings_dinosaur_fights_in_their_turn()
    {
        var game = Start(new Do("Foe"));
        var it = Put(game, "Cherished Hatchling");
        var foe = Put(game, Creature("Foe", 2, 2), P1);
        Next(game, P1);
        Dies(game, it);
        Mana(game);
        var dino = Put(game, Creature("Dino", 5, 5, "Dinosaur"), P0, Zone.Hand);
        var bear = Put(game, Bear, P0, Zone.Hand);
        Assert.Equal((true, false), (May(game, dino), May(game, bear)));
        Play(game, dino);
        Assert.Equal((Zone.Battlefield, 2, Zone.Graveyard), (In(game, dino), Hurt(game, dino), In(game, foe)));
    }

    [Fact]
    public void Endless_Whispers_hands_the_dead_across()
    {
        var game = Start();
        Put(game, "Endless Whispers");
        var (mine, theirs) = (Put(game, Creature("Mine"), P0), Put(game, Creature("Theirs"), P1));
        Dies(game, mine); Dies(game, theirs);
        var left = Put(game, Creature("Left"), P0);
        Dies(game, left);
        game.MoveToZone(left, Zone.Exile); game.MoveToZone(left, Zone.Graveyard);
        Begin(game, Step.End);
        Assert.Equal((P1, P0, Zone.Graveyard), (game.State.Object(mine).Controller, game.State.Object(theirs).Controller, In(game, left)));
        Assert.Equal("Battlefield,Battlefield", Zones(game, mine, theirs));
    }

    [Theory]
    [InlineData(3, 1, 17, 20, 2)]
    [InlineData(1, 3, 20, 17, 0)]
    [InlineData(2, 2, 18, 18, 2)]
    [InlineData(0, 0, 20, 20, 2)]
    public void Menacing_Ogre_grows_for_a_tie(int mine, int theirs, int life, int foes, int counters)
    {
        var game = Start(new Do(number: mine), new Do(number: theirs));
        var it = Enter(game, "Menacing Ogre");
        Assert.Equal((life, foes, counters), (Life(game), Life(game, P1), Counters(game, it)));
    }

    [Fact]
    public void Skeletal_Swarming_counts_only_your_other_skeletons()
    {
        var game = Start();
        Put(game, "Skeletal Swarming");
        var (a, b, foe) = (Put(game, Creature("A", type: "Skeleton"), P0), Put(game, Creature("B", type: "Skeleton"), P0), Put(game, Creature("F", type: "Skeleton"), P1));
        Assert.Equal(("3/2", "3/2", "2/2", true, false), (PT(game, a), PT(game, b), PT(game, foe), Has(game, a, "Trample"), Has(game, foe, "Trample")));
    }

    [Theory]
    [InlineData("Big", "Big")]
    [InlineData("Even", "Even")]
    public void Desecrator_Hag_asks_about_a_tie(string wants, string gets)
    {
        var game = Start(new Do(wants, picks: wants));
        ObjectId[] ids = [Put(game, Creature("Big", 5, 1), P0, Zone.Graveyard), Put(game, Creature("Even", 5, 5), P0, Zone.Graveyard), Put(game, Creature("Small", 1, 9), P0, Zone.Graveyard), Put(game, Creature("Theirs", 9, 9), P1, Zone.Graveyard)];
        Enter(game, "Desecrator Hag");
        Assert.Equal([gets], ids.Where(x => In(game, x) == Zone.Hand).Select(x => game.State.Object(x).Card.Name));
    }

    [Fact]
    public void Angelic_Skirmisher_works_in_their_combat()
    {
        var game = Start(new Do(says: "vigilance|lifelink"));
        Put(game, "Angelic Skirmisher");
        var (bear, foe) = (Put(game, Bear, P0), Put(game, Bear, P1));
        Next(game, P1);
        Begin(game, Step.BeginCombat, P1);
        Assert.Equal((true, false), (Has(game, bear, "Vigilance"), Has(game, foe, "Vigilance")));
        Next(game, P0);
        Assert.False(Has(game, bear, "Vigilance"));
        Begin(game, Step.BeginCombat);
        Assert.True(Has(game, bear, "Lifelink"));
    }

    [Theory]
    [InlineData("A", "A", 2, 0)]
    [InlineData("A", "B", 1, 1)]
    public void Trap_the_Trespassers_counts_votes(string mine, string theirs, int a, int b)
    {
        var game = Start(new Do(mine, says: mine), new Do(theirs, says: theirs));
        ObjectId[] ids = [Put(game, Creature("A"), P1), Put(game, Creature("B"), P1), Put(game, Creature("Mine"), P0)];
        Cast(game, "Trap the Trespassers");
        Assert.Equal((a, b, 0), (Counters(game, ids[0], "stun"), Counters(game, ids[1], "stun"), Counters(game, ids[2], "stun")));
        Assert.Equal((a > 0, b > 0, false), (game.State.Object(ids[0]).Tapped, game.State.Object(ids[1]).Tapped, game.State.Object(ids[2]).Tapped));
    }

    [Fact]
    public void Taeko_grows_for_a_bounce_not_a_death()
    {
        var game = Start();
        var it = Put(game, "Taeko, the Patient Avalanche");
        ObjectId[] ids = [Put(game, Bear, P0), Put(game, Bear, P0), Put(game, Bear with { IsToken = true }, P0), Put(game, Bear, P1)];
        Dies(game, ids[0]);
        Assert.Equal(0, Counters(game, it));
        foreach (var x in ids.Skip(1)) { game.MoveToZone(x, Zone.Hand); Settle(game); }
        Assert.Equal(2, Counters(game, it));
    }

    [Fact]
    public void Shield_of_Kaldra_guards_the_named_three()
    {
        var game = Start();
        var it = Put(game, "Shield of Kaldra");
        var (sword, other) = (Put(game, "Sword of Kaldra", P1), Put(game, "Bonesplitter"));
        Assert.Equal((true, true, false), (Has(game, it, "Indestructible"), Has(game, sword, "Indestructible"), Has(game, other, "Indestructible")));
    }

    [Fact]
    public void Rosheens_mana_is_for_x_costs()
    {
        var game = Start(new Do("Fireball", picks: "Fireball"));
        var it = Put(game, "Rosheen, Roaring Prophet");
        var (ball, bear) = (Put(game, "Fireball", P0, Zone.Hand), Put(game, Thing("Rock", "{2}", "Artifact"), P0, Zone.Hand));
        Assert.False(May(game, bear));
        game.Take(game.LegalActions(P0).First(x => x is TapForMana tap && tap.Source == it || x is ActivateAbility use && use.Source == it), P0);
        Settle(game);
        Assert.False(May(game, bear));
        game.Emit(new ManaAdded(P0, Color.Red, 1));
        Assert.True(May(game, ball));
    }

    [Theory]
    [InlineData("tapped", 1)]
    [InlineData("declared", 0)]
    [InlineData("vigilant", 1)]
    [InlineData("mine", 0)]
    public void Rhoda_grows_when_theirs_are_tapped(string how, int counters)
    {
        var game = Start(null, new Do());
        var it = Put(game, "Rhoda, Geist Avenger");
        var foe = Put(game, how == "vigilant" ? Bear with { Keywords = ["Vigilance"] } : Bear, how == "mine" ? P0 : P1);
        if (how is "declared" or "vigilant") { Next(game, P1); Assert.Equal("Test Bear>P0", Declared(game)); }
        if (how != "declared") game.Tap(foe);
        Settle(game);
        Assert.Equal(counters, Counters(game, it));
    }

    [Theory]
    [InlineData(1, Zone.Battlefield)]
    [InlineData(9, Zone.Exile)]
    public void Rashmi_and_Ragavan_may_cast_it_later(int value, Zone zone)
    {
        var game = Start();
        Put(game, "Rashmi and Ragavan");
        for (var i = 0; i < 2; i++) Put(game, "Mind Stone");
        var card = Top(game, Creature("Loot", cost: "{" + (value - 1) + "}{G}"), P1);
        Cast(game, "Shock");
        Assert.Equal((zone, 1), (In(game, card), Tokens(game).Count(x => x.Card.Name == "Treasure")));
        if (zone == Zone.Battlefield) return;
        Mana(game);
        Assert.True(May(game, card));
        Next(game, P1); Next(game, P0); Mana(game);
        Assert.False(May(game, card));
    }

    [Fact]
    public void Muse_Vortex_sorts_the_rest()
    {
        var game = Start(new Do("P1|Shock"));
        ObjectId[] ids = [Top(game, "Shock"), Top(game, "Shock"), Top(game, "Doom Blade"), Top(game, "Forest"), Top(game, Bear)];
        Cast(game, "Muse Vortex", each: 2);
        var cast = ids.Count(x => In(game, x) == Zone.Graveyard);
        Assert.Equal((1, 2), (cast, ids.Count(x => In(game, x) == Zone.Hand)));
        Assert.Equal("Library,Library", Zones(game, ids[3], ids[4]));
    }

    [Fact]
    public void Willie_Lumpkins_letter_binds_who_took_it()
    {
        foreach (var draws in new[] { true, false })
        {
            var them = new Do(yes: draws);
            var game = Start(new Do(), them);
            var it = Put(game, "Willie Lumpkin, Postman");
            Put(game, Bear, P1);
            var (mine, theirs) = (Hand(game), Hand(game, P1));
            Hit(game, it, P1, 1);
            Assert.Equal((1, draws ? 1 : 0), (Hand(game) - mine, Hand(game, P1) - theirs));
            Next(game, P1);
            Assert.Equal(!draws, Offered(game, them) != "");
            Next(game, P0); Next(game, P1);
            if (draws) Assert.NotEqual("", Offered(game, them));
        }
    }

    [Fact]
    public void Shelob_serves_what_her_spiders_bit()
    {
        var game = Start();
        Put(game, "Shelob, Child of Ungoliant");
        var spider = Put(game, Creature("Spider", 1, 1, "Spider"), P0);
        var (angel, other) = (Put(game, "Serra Angel", P1), Put(game, Bear, P1));
        Hit(game, spider, angel, 1);
        game.MoveToZone(spider, Zone.Hand); Settle(game);
        Dies(game, angel); Dies(game, other);
        var food = Tokens(game).Single();
        Assert.Equal(("Serra Angel", "Artifact", true, true), (food.Card.Name, string.Join(" ", Now(game, food.Id).Types), Now(game, food.Id).Subtypes.Contains("Food"), Has(game, food.Id, "Flying")));
    }

    [Fact]
    public void Bladegriff_Prototype_asks_the_player_it_hit()
    {
        var game = Start(new Do("Good"), new Do("Bad"));
        var it = Put(game, "Bladegriff Prototype");
        ObjectId[] ids = [Put(game, Creature("Good"), P1), Put(game, Creature("Bad"), P1), Put(game, Creature("Mine"), P0), Put(game, "Plains", P1)];
        Hit(game, it, P1, 3);
        Assert.Equal("Battlefield,Graveyard,Battlefield,Battlefield", Zones(game, ids));
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 1)]
    public void Caves_of_Androzani_add_one_of_a_kind_there(bool yes, int counters)
    {
        var game = Start(new Do(yes: yes, few: !yes));
        var (bear, none) = (Put(game, Bear, P1), Put(game, Creature("None"), P0));
        Count(game, bear, "+1/+1", 1);
        var it = Put(game, "The Caves of Androzani");
        while (Counters(game, it, "lore") < 2) Count(game, it, "lore", 1);
        Assert.Equal((counters, 0, 2), (Counters(game, bear), Counters(game, none), Counters(game, it, "lore")));
    }

    [Fact]
    public void Ranar_makes_one_spirit_for_each_exiling()
    {
        var game = Start(new Do("B"), new Do("A"));
        Put(game, "Ranar the Ever-Watchful");
        var a = Put(game, Creature("A"), P0);
        Cast(game, "Swords to Plowshares", P1);
        Assert.Empty(Tokens(game));
        Put(game, Creature("B"), P1);
        Cast(game, "Swords to Plowshares");
        Assert.Single(Tokens(game));
        game.MoveToZone(Put(game, Bear, P0, Zone.Hand), Zone.Exile); Settle(game);
        Assert.Equal(2, Tokens(game).Count);
        game.MoveToZone(Put(game, Bear, P1, Zone.Hand), Zone.Exile); Settle(game);
        Assert.Equal(2, Tokens(game).Count);
    }

    [Theory]
    [InlineData("Heir", 1)]
    [InlineData("", 0)]
    public void Aragorn_shares_with_up_to_one(string wants, int counters)
    {
        var game = Start(new Do(wants, few: true));
        var it = Put(game, "Aragorn, Company Leader");
        var heir = Put(game, Creature("Heir"), P0);
        game.Emit(new CountersChanged(it, "+1/+1", 3, P0)); Settle(game);
        Assert.Equal((3, counters), (Counters(game, it), Counters(game, heir)));
    }

    [Fact]
    public void Day_of_the_Doctor_holds_while_the_saga_stays()
    {
        var game = Start(new Do(yes: false));
        ObjectId[] ids = [Top(game, "Rhoda, Geist Avenger"), Top(game, "Forest")];
        var it = Enter(game, "The Day of the Doctor");
        Count(game, it, "lore", 1 - Counters(game, it, "lore"));
        Assert.Equal("Exile,Library", Zones(game, ids));
        Next(game, P1); Next(game, P0); Mana(game);
        Assert.True(May(game, ids[0]));
        game.MoveToZone(it, Zone.Hand); Settle(game); Mana(game);
        Assert.False(May(game, ids[0]));
    }

    [Theory]
    [InlineData(true, true, 2, Zone.Graveyard)]
    [InlineData(false, true, 1, Zone.Graveyard)]
    [InlineData(false, false, 0, Zone.Hand)]
    public void Haunting_Imitation_copies_each_creature(bool mine, bool theirs, int made, Zone zone)
    {
        var game = Start();
        var top = Top(game, mine ? "Serra Angel" : "Forest"); Top(game, theirs ? "Ornithopter" : "Plains", P1);
        var it = Cast(game, "Haunting Imitation");
        Assert.Equal((made, zone, Zone.Library), (Tokens(game).Count, In(game, it), In(game, top)));
        Assert.All(Tokens(game), x => Assert.Equal(("1/1", true, true), (PT(game, x.Id), Has(game, x.Id, "Flying"), Now(game, x.Id).Subtypes.Contains("Spirit"))));
    }

    [Theory]
    [InlineData("{5}", "{1}", 2)]
    [InlineData("{1}", "{1}", 2)]
    [InlineData("{1}", "{5}", 0)]
    public void Cait_compares_the_discards(string mine, string theirs, int counters)
    {
        var game = Start();
        var it = Put(game, "Cait, Cage Brawler");
        foreach (var x in game.State.Players.SelectMany(x => x.Hand).ToList()) game.MoveToZone(x, Zone.Library);
        Top(game, Thing("M", mine, "Artifact")); Top(game, Thing("T", theirs, "Artifact"), P1);
        Attack(game, it);
        Assert.Equal((counters, 1, 1), (Counters(game, it), game.P0().Graveyard.Count, game.P1().Graveyard.Count));
    }

    [Fact]
    public void Archangel_of_Strife_reads_each_players_choice()
    {
        var game = Start(new Do(says: "war"), new Do(says: "peace"));
        var it = Cast(game, "Archangel of Strife");
        var (mine, theirs) = (Put(game, Bear, P0), Put(game, Bear, P1));
        Assert.Equal(("9/6", "5/2", "2/5"), (PT(game, it), PT(game, mine), PT(game, theirs)));
        game.Emit(new ControlChanged(mine, P1));
        Assert.Equal("2/5", PT(game, mine));
    }

    [Fact]
    public void Eye_of_Duskmantle_pays_life_for_what_was_surveilled()
    {
        var game = Start(new Do("Shock|Forest|P1", picks: "Shock|Forest"));
        Put(game, "Eye of Duskmantle");
        var old = Put(game, "Shock", P0, Zone.Graveyard);
        var (shock, land) = (Top(game, Spell("Charm", "{2}{R}")), Top(game, "Forest"));
        Assert.False(May(game, old));
        Assert.Equal("Library,Library", Zones(game, shock, land));
    }

    [Theory]
    [InlineData("Serra Angel", 2, 1, 0)]
    [InlineData("Forest", 1, 0, 1)]
    public void Gandalf_compares_types(string top, int made, int theirs, int mine)
    {
        var game = Start();
        Put(game, "Gandalf, Westward Voyager");
        Top(game, top, P1);
        var (hand, foe) = (Hand(game), Hand(game, P1));
        Cast(game, Creature("Big", 5, 5, cost: "{4}{G}"));
        Assert.Equal((made, theirs, mine), (On(game, "Big"), Hand(game, P1) - foe, Hand(game) - hand));
        Cast(game, Creature("Small", cost: "{3}{G}"));
        Assert.Equal(1, On(game, "Small"));
    }

    [Fact]
    public void Day_of_the_Moon_goads_all_the_names_so_far()
    {
        var game = Start(new Do(says: "Foe"));
        var (foe, other) = (Put(game, Creature("Foe"), P1), Put(game, Creature("Other"), P1));
        var it = Enter(game, "Day of the Moon");
        if (Counters(game, it, "lore") == 0) Count(game, it, "lore", 1);
        Next(game, P1);
        Assert.Equal((true, false), (Declared(game).Contains("Foe"), game.State.Temporary.Any(x => x.Target == other)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Volraths_Curse_can_be_bought_off(bool pays)
    {
        var them = new Do("Plains");
        var game = Start(new Do(), them);
        var elf = Put(game, "Prodigal Sorcerer", P1);
        Put(game, "Plains", P1);
        game.Emit(new Attached(Put(game, "Volrath's Curse"), elf));
        Next(game, P1);
        Assert.Equal((0, ""), (Abilities(game, elf, P1).Count, Offered(game, them)));
        if (!pays) return;
        var ways = game.LegalActions(P1).ToList();
        game.Take(ways.First(x => x.ToString().Contains("ignore", StringComparison.OrdinalIgnoreCase) || x is ActivateAbility), P1); Settle(game);
        Assert.Equal((1, true), (Abilities(game, elf, P1).Count, Offered(game, them) != ""));
        Next(game, P0); Next(game, P1);
        Assert.Equal("", Offered(game, them));
    }

    [Fact]
    public void Magnigoth_walks_only_your_land_types()
    {
        var game = Start();
        var it = Put(game, "Magnigoth Treefolk");
        Put(game, "Plains", P1);
        Assert.False(Has(game, it, "Plainswalk"));
        Put(game, "Plains");
        Put(game, "Swamp");
        var foe = Put(game, Bear, P1);
        var them = (Do)null;
        Attack(game, it);
        Assert.True(Has(game, it, "Plainswalk") || Now(game, it).Cant("BeBlocked") || them is null && Now(game, it).Keywords.Any(x => x.Contains("walk", StringComparison.OrdinalIgnoreCase)));
        Assert.NotEqual(default, foe);
    }

    [Fact]
    public void Mirror_Mad_Phantasm_finds_itself_or_token_mills_all()
    {
        var game = Start();
        var it = Put(game, "Mirror-Mad Phantasm");
        Use(game, it);
        Assert.Equal(Zone.Battlefield, In(game, it));
        var two = Start();
        var token = Put(two, Named("Mirror-Mad Phantasm") with { IsToken = true }, P0);
        Use(two, token);
        Assert.Equal((0, 0), (Library(two), On(two, "Mirror-Mad Phantasm")));
    }

    [Fact]
    public void Ria_Ivor_turns_one_combats_damage_into_mites()
    {
        var game = Start(new Do("Test Bear"));
        Put(game, "Ria Ivor, Bane of Bladehold");
        var bear = Put(game, Bear, P0);
        Begin(game, Step.BeginCombat);
        Hit(game, bear, P1, 2, false);
        Assert.Equal((0, 18), (Tokens(game).Count, Life(game, P1)));
        Hit(game, bear, P1, 2);
        Assert.Equal((2, 18), (Tokens(game).Count, Life(game, P1)));
        Hit(game, bear, P1, 2);
        Assert.Equal((2, 16), (Tokens(game).Count, Life(game, P1)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("Serra Angel")]
    public void Taskmaster_is_a_human_mercenary_and_no_angel(string wants)
    {
        var game = Start(new Do(wants, few: true));
        var it = Put(game, "Taskmaster, Mercenary Mimic");
        Put(game, "Serra Angel", P1, Zone.Graveyard);
        var own = PT(game, it);
        Begin(game, Step.Main1);
        var now = Now(game, it);
        Assert.Equal((wants == "" ? own : "4/4", wants != "", "Human Mercenary Villain"), (PT(game, it), now.Keywords.Contains("Flying"), string.Join(" ", now.Subtypes.Order())));
        Assert.Contains("Legendary", now.Supertypes);
        Next(game, P1);
        Assert.Equal(wants != "", Has(game, it, "Flying"));
        Next(game, P0, Step.Upkeep);
        Assert.False(Has(game, it, "Flying"));
    }

    [Theory]
    [InlineData(5, true, 15, 3)]
    [InlineData(2, false, 20, 2)]
    [InlineData(0, false, 20, 0)]
    [InlineData(9, false, 20, 3)]
    public void Choice_of_Damnations_on_the_number(int number, bool yes, int life, int left)
    {
        var game = Start(new Do("P1", yes: yes), new Do(number: number));
        for (var i = 0; i < 3; i++) Put(game, "Plains", P1);
        Cast(game, "Choice of Damnations");
        Assert.Equal((life, left), (Life(game, P1), game.State.Battlefield.Count(x => x.Controller == P1)));
    }

    [Fact]
    public void Thieves_Auction_takes_turns_from_you()
    {
        var game = Start(new Do("A", picks: "A"), new Do("B", picks: "B"));
        ObjectId[] ids = [Put(game, Creature("A"), P1), Put(game, Creature("B"), P0), Put(game, Creature("T") with { IsToken = true }, P0)];
        Cast(game, "Thieves' Auction");
        Assert.Equal((P0, P1, true, true, false), (game.State.Object(ids[0]).Controller, game.State.Object(ids[1]).Controller, game.State.Object(ids[0]).Tapped, game.State.Object(ids[1]).Tapped, game.State.Object(ids[2]).Tapped));
    }

    [Fact]
    public void Super_Adaptoid_takes_what_it_lacks()
    {
        var game = Start(new Do("Serra Angel"));
        Put(game, "Serra Angel", P1);
        var it = Enter(game, "Super-Adaptoid");
        Assert.Equal((1, 1, 0), (Counters(game, it, "flying"), Counters(game, it, "vigilance"), Counters(game, it, "trample")));
        Attack(game, it);
        Assert.Equal((1, 1), (Counters(game, it, "flying"), Counters(game, it, "vigilance")));
    }

    [Fact]
    public void Peace_Talks_lets_triggered_abilities_target()
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe"), P1);
        Cast(game, "Peace Talks");
        Enter(game, "Flametongue Kavu");
        Assert.Equal(Zone.Graveyard, In(game, foe));
        Put(game, Bear, P1);
        Mana(game);
        Assert.Empty(Abilities(game, Put(game, "Prodigal Sorcerer")));
        Assert.False(May(game, Put(game, "Shock", P0, Zone.Hand)));
        Next(game, P1); Mana(game, 4, P1);
        Assert.False(May(game, Put(game, "Shock", P1, Zone.Hand), P1));
        Next(game, P0); Mana(game);
        Assert.True(May(game, Put(game, "Shock", P0, Zone.Hand)));
    }

    [Fact]
    public void Rootwater_Matriarch_keeps_it_while_enchanted()
    {
        var game = Start(new Do("Foe|Plain"));
        var it = Put(game, "Rootwater Matriarch");
        var foe = Put(game, Creature("Foe"), P1);
        Use(game, it);
        Assert.Equal(P1, game.State.Object(foe).Controller);
        var aura = Put(game, "Holy Strength", P1);
        game.Emit(new Attached(aura, foe)); Settle(game);
        Assert.Equal(P1, game.State.Object(foe).Controller);
        game.Emit(new Untapped(it));
        Use(game, it);
        Assert.Equal(P0, game.State.Object(foe).Controller);
        game.MoveToZone(it, Zone.Hand); Settle(game);
        Assert.Equal(P0, game.State.Object(foe).Controller);
        game.MoveToZone(aura, Zone.Hand); Settle(game);
        Assert.Equal(P1, game.State.Object(foe).Controller);
    }

    [Theory]
    [InlineData("Instant", "{R}", true)]
    [InlineData("Instant", "{U}", false)]
    public void Suffocation_wants_a_red_instant_or_sorcery(string type, string cost, bool can)
    {
        var game = Start(null, new Do("P0"));
        var card = Put(game, "Suffocation", P0, Zone.Hand);
        Cast(game, Cards.Named("Shock") with { Name = "Src", ManaCost = Cards.Vanilla("C", cost, 1, 1).ManaCost, Colors = [cost == "{R}" ? Color.Red : Color.Blue], Types = [type] }, P1);
        Assert.Equal(18, Life(game));
        Mana(game);
        Assert.Equal(can, May(game, card));
        Next(game, P1); Mana(game);
        Assert.False(May(game, card));
    }

    [Fact]
    public void Giant_Oyster_lets_go_when_untapped()
    {
        var game = Start(new Do("Foe"));
        var it = Put(game, "Giant Oyster");
        var foe = Put(game, Creature("Foe", 5, 5), P1);
        game.Emit(new Tapped(foe));
        Use(game, it);
        Begin(game, Step.Draw);
        Begin(game, Step.Draw, P1);
        Begin(game, Step.Draw);
        Assert.Equal(2, Counters(game, foe, "-1/-1"));
        game.Untap(it); Settle(game);
        Assert.Equal(0, Counters(game, foe, "-1/-1"));
        Begin(game, Step.Draw);
        Assert.Equal(0, Counters(game, foe, "-1/-1"));
    }

    [Fact]
    public void Runesword_exiles_its_victims_and_goes_with_its_bearer()
    {
        var game = Start(new Do("Test Bear"));
        var sword = Put(game, "Runesword");
        var bear = Put(game, Bear, P0);
        var (foe, other) = (Put(game, Creature("Foe", 9, 9), P1), Put(game, Creature("Other", 9, 9), P1));
        Attack(game, bear);
        Use(game, sword);
        Assert.Equal("4/2", PT(game, bear));
        Hit(game, bear, foe, 1);
        Dies(game, foe); Dies(game, other);
        Assert.Equal("Exile,Graveyard", Zones(game, foe, other));
        game.MoveToZone(bear, Zone.Hand); Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, sword));
    }

    [Theory]
    [InlineData(6, true)]
    [InlineData(5, false)]
    public void Ozai_soars_on_six_mana(int mana, bool can)
    {
        var game = Start();
        var it = Put(game, "Ozai, the Phoenix King");
        game.Emit(new ManaAdded(P0, Color.Red, mana));
        game.Emit(new ManaAdded(P1, Color.Red, 9));
        Assert.Equal((can, can), (Has(game, it, "Flying"), Has(game, it, "Indestructible")));
    }

    [Fact]
    public void Possibility_Technician_needs_a_kavu_not_itself()
    {
        var game = Start();
        var it = Put(game, "Possibility Technician", P0, Zone.Hand);
        var card = Top(game, "Mind Stone");
        game.MoveToZone(it, Zone.Battlefield); Settle(game);
        Mana(game);
        Assert.Equal((Zone.Exile, true), (In(game, card), May(game, card)));
        game.MoveToZone(it, Zone.Hand); Settle(game);
        Assert.False(May(game, card));
        Put(game, Creature("K", type: "Kavu"), P0);
        Mana(game);
        Assert.True(May(game, card));
    }

    [Fact]
    public void Phantasmal_Form_adds_to_types_and_colours()
    {
        var game = Start(new Do("A", few: true));
        var a = Put(game, Creature("A", 5, 5), P0);
        Count(game, a, "+1/+1", 1);
        Cast(game, "Phantasmal Form");
        Assert.Equal(("4/4", "Bear Illusion", "Blue Green", true), (PT(game, a), string.Join(" ", Now(game, a).Subtypes.Order()), string.Join(" ", Now(game, a).Colors.Select(x => x.ToString()).Order()), Has(game, a, "Flying")));
        Next(game, P1);
        Assert.Equal("6/6", PT(game, a));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Nick_Furys_recruit_is_indestructible_or_nobody_is(bool yes)
    {
        var game = Start(new Do("Recruit", yes: yes, few: true));
        var it = Put(game, "Nick Fury, Spymaster");
        Top(game, "Forest");
        var card = Put(game, Creature("Recruit"), P0, Zone.Hand);
        Attack(game, it);
        Assert.Equal((yes ? Zone.Battlefield : Zone.Hand, yes, false), (In(game, card), yes && game.State.Object(card).Attacking && Has(game, card, "Indestructible"), Has(game, it, "Indestructible")));
    }

    [Fact]
    public void Lokis_copies_are_not_legendary_and_end()
    {
        var game = Start(new Do("Loki, Lord of Misrule"));
        var it = Put(game, "Loki, Lord of Misrule");
        var (bear, foe) = (Put(game, Bear, P0), Put(game, Creature("Foe"), P1));
        Use(game, it);
        Assert.Equal((2, "2/2", Zone.Battlefield), (game.State.Battlefield.Count(x => Filters.NamesOf(x).Contains("Loki, Lord of Misrule")), PT(game, foe), In(game, bear)));
        Assert.DoesNotContain("Legendary", Now(game, bear).Supertypes);
        Next(game, P1);
        Assert.Equal(["Test Bear"], Filters.NamesOf(game.State.Object(bear)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Bounty_Board_pays_the_other_player(bool mine)
    {
        var game = Start();
        Put(game, "Bounty Board");
        var bear = Put(game, Bear, mine ? P0 : P1);
        Count(game, bear, "bounty", 1);
        var (a, b) = (Hand(game), Hand(game, P1));
        Dies(game, bear);
        Assert.Equal(mine ? (0, 1, 20, 22) : (1, 0, 22, 20), (Hand(game) - a, Hand(game, P1) - b, Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData(3, 1, false, 2)]
    [InlineData(1, 3, false, 0)]
    [InlineData(3, 1, true, 4)]
    public void Spiteful_Repossession_counts_the_damage_dealt(int theirs, int mine, bool feud, int made)
    {
        var game = Start(new Do("P0|P1"));
        if (feud) Cast(game, "Bitter Feud");
        for (var i = 0; i < theirs; i++) Put(game, "Plains", P1);
        for (var i = 0; i < mine; i++) Put(game, "Forest");
        Cast(game, "Spiteful Repossession");
        Assert.Equal((20 - made, made), (Life(game, P1), Tokens(game).Count));
    }

    [Theory]
    [InlineData(5, 20, "15/15")]
    [InlineData(20, 20, "")]
    public void Profane_Transfusion_measures_the_gap(int mine, int theirs, string size)
    {
        var game = Start();
        game.ChangeLife(P0, mine - 20, "t");
        Cast(game, "Profane Transfusion");
        Assert.Equal((theirs, mine), (Life(game), Life(game, P1)));
        Assert.Equal(size == "" ? [] : [size], Tokens(game).Select(x => PT(game, x.Id)));
    }

    [Theory]
    [InlineData("friend", "friend", 3, 3, 20, 20)]
    [InlineData("friend", "foe", 3, 2, 20, 18)]
    [InlineData("foe", "foe", 2, 2, 18, 18)]
    public void Khorvaths_Fury_sorts_players(string me, string them, int mine, int theirs, int life, int foes)
    {
        var agent = new Do(says: me == them ? me : $"{me}|{them}");
        var game = Start(agent);
        foreach (var x in game.State.Players.SelectMany(x => x.Hand).ToList()) game.MoveToZone(x, Zone.Library);
        for (var i = 0; i < 2; i++) { Put(game, Bear, P0, Zone.Hand); Put(game, Bear, P1, Zone.Hand); }
        Cast(game, "Khorvath's Fury");
        Assert.Equal((mine, theirs, life, foes), (Hand(game), Hand(game, P1), Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData(P0Own, 0)]
    [InlineData("Theirs", 1)]
    public void Sudden_Salvation_draws_for_opponents_only(string wants, int drawn)
    {
        var game = Start(new Do(wants, few: true));
        ObjectId[] ids = [Put(game, Creature("Mine"), P0), Put(game, Creature("Theirs"), P1), Put(game, Creature("Theirs"), P1)];
        var old = Put(game, Creature("Theirs"), P1, Zone.Graveyard);
        foreach (var x in ids) Dies(game, x);
        var hand = Hand(game);
        Cast(game, "Sudden Salvation");
        Assert.Equal((drawn, Zone.Graveyard), (Hand(game) - hand, In(game, old)));
        Assert.All(ids.Where(x => game.State.Object(x).Card.Name == wants), x => Assert.True(game.State.Object(x).Tapped && game.State.Object(x).Controller == game.State.Object(x).Owner));
    }

    const string P0Own = "Mine";

    [Theory]
    [InlineData("Foe", Zone.Graveyard)]
    [InlineData("", Zone.Battlefield)]
    [InlineData("Other", Zone.Battlefield)]
    public void Boxing_Ring_matches_mana_values(string wants, Zone zone)
    {
        var game = Start(new Do(wants, few: true));
        Put(game, "Boxing Ring");
        var (foe, other) = (Put(game, Creature("Foe"), P1), Put(game, Creature("Other", cost: "{4}"), P1));
        var bear = Put(game, Creature("Boxer", 3, 3), P0); Settle(game);
        Assert.Equal((zone, Zone.Battlefield, zone == Zone.Graveyard ? 2 : 0), (In(game, foe), In(game, other), Hurt(game, bear)));
    }

    [Fact]
    public void Arna_doubles_counters_and_copies_attachments()
    {
        var game = Start();
        Put(game, "Arna Kennerüd, Skycaptain");
        var (bear, plain) = (Put(game, Bear, P0), Put(game, Creature("Plain"), P0));
        Count(game, bear, "+1/+1", 2);
        game.Emit(new Attached(Put(game, "Bonesplitter"), bear));
        game.Emit(new Attached(Put(game, "Holy Strength"), bear));
        Attack(game, bear, plain);
        Assert.Equal((4, 2), (Counters(game, bear), Tokens(game).Count(x => x.AttachedTo == bear)));
        Assert.Equal("12/10", PT(game, bear));
    }

    [Fact]
    public void Bitter_Feud_doubles_both_ways()
    {
        var game = Start(new Do("P0|P1"));
        Cast(game, "Bitter Feud");
        var (mine, theirs) = (Put(game, Creature("Mine", 9, 9), P0), Put(game, Creature("Theirs", 9, 9), P1));
        Hit(game, mine, P1, 2); Hit(game, theirs, P0, 3); Hit(game, mine, theirs, 1); Hit(game, mine, P0, 1); Hit(game, mine, mine, 1);
        Assert.Equal((13, 16, 2, 1), (Life(game), Life(game, P1), Hurt(game, theirs), Hurt(game, mine)));
    }

    [Fact]
    public void Adipose_Offspring_makes_one_without_emerge()
    {
        var game = Start();
        Cast(game, "Adipose Offspring", each: 9);
        Assert.Equal(["2/2"], Tokens(game).Select(x => PT(game, x.Id)));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void Vault_13_returns_two_and_buries_the_rest(int exiled)
    {
        var game = Start(new Do("A|B|C", picks: "A|B"));
        var it = Put(game, "Vault 13: Dweller's Journey");
        var ids = new[] { "A", "B", "C" }.Take(exiled).Select(x => Put(game, Creature(x), P1)).ToArray();
        foreach (var x in ids) { game.MoveToZone(x, Zone.Exile); game.Emit(new ExiledWith(new ExileLink(it, game.State.Object(it).ZoneChangeCount, x, game.State.Object(x).ZoneChangeCount))); }
        while (Counters(game, it, "lore") < 3) Count(game, it, "lore", 1);
        Assert.Equal((Math.Min(2, exiled), Math.Max(0, exiled - 2)), (ids.Count(x => In(game, x) == Zone.Battlefield), ids.Count(x => In(game, x) == Zone.Library)));
    }

    [Fact]
    public void Colfenors_Urn_remembers_those_that_left()
    {
        var game = Start();
        var it = Put(game, "Colfenor's Urn");
        var ids = Enumerable.Range(0, 3).Select(i => Put(game, Creature("T" + i, 1, 4), P0)).ToArray();
        foreach (var x in ids) Dies(game, x);
        Assert.Equal("Exile,Exile,Exile", Zones(game, ids));
        game.MoveToZone(ids[0], Zone.Hand);
        Begin(game, Step.End);
        Assert.Equal("Hand,Battlefield,Battlefield", Zones(game, ids));
        Assert.Equal(Zone.Graveyard, In(game, it));
    }
    [Theory]
    [InlineData("Veteran Ice Climber", "")]
    [InlineData("Veteran Ice Climber", "P1")]
    [InlineData("Endurance", "")]
    [InlineData("Endurance", "P1")]
    public void Up_to_one_target_player_may_be_none(string card, string who)
    {
        var game = Start(new Do(who, few: true));
        var dead = Put(game, "Shock", P1, Zone.Graveyard);
        var mine = Put(game, "Shock", P0, Zone.Graveyard);
        var (a, b) = (Library(game), Library(game, P1));
        var it = Enter(game, card);
        if (card != "Endurance") Attack(game, it);
        var moved = who == "" ? 0 : 1;
        Assert.Equal((0, card == "Endurance" ? moved : -moved * Now(game, it).Power, Zone.Graveyard), (Library(game) - a, Library(game, P1) - b, In(game, mine)));
        Assert.Equal(card == "Endurance" && who == "P1" ? Zone.Library : Zone.Graveyard, In(game, dead));
    }

    [Theory]
    [InlineData("Shiny Impetus")]
    [InlineData("Bloodthirsty Blade")]
    public void What_an_impetus_goads_is_goaded(string card)
    {
        var game = Start();
        Enter(game, "Vengeful Ancestor");
        var foe = Put(game, Bear, P1);
        game.Emit(new Attached(Put(game, card), foe));
        Next(game, P1);
        Attack(game, foe);
        Assert.Equal(19, Life(game, P1));
    }

    /// <summary>A rule for the turn about the creatures of a player named, or all others: those that come later too, not the one left out nor the other player's.</summary>
    [Theory]
    [InlineData("Ember Gale", "Block", true, false)]
    [InlineData("Headliner Scarlett", "Block", true, false)]
    [InlineData("Goblin War Cry", "Block", false, false)]
    [InlineData("Mark for Death", "Block", false, false)]
    [InlineData("Intimidation Bolt", "Attack", false, true)]
    public void A_rule_for_the_turn_binds_what_comes_later(string card, string cant, bool first, bool mine)
    {
        var game = Start(new Do("P1|Giant"), new Do("Giant", picks: "Giant"));
        var giant = Put(game, Creature("Giant", 5, 5), P1);
        if (card == "Headliner Scarlett") Enter(game, card); else Cast(game, card);
        Assert.Equal((first, true, mine), (Now(game, giant).Cant(cant), Now(game, Put(game, Bear, P1)).Cant(cant), Now(game, Put(game, Bear, P0)).Cant(cant)));
    }

    [Fact]
    public void Twins_of_Discord_bind_creatures_that_come_later()
    {
        var game = Start(new Do(says: "Even"));
        var it = Put(game, "Twins of Discord");
        Attack(game, it);
        Assert.True(Now(game, Put(game, Bear, P1)).Cant("Block"));
    }

    [Fact]
    public void Peace_Talks_covers_what_comes_later()
    {
        var game = Start();
        Cast(game, "Peace Talks");
        Next(game, P1);
        Put(game, Bear, P1);
        Assert.Equal("", Declared(game));
    }

    [Fact]
    public void Whims_of_the_Fates_spares_two_piles()
    {
        var game = Start(new Do("A", few: true), new Do("Plains", few: true));
        for (var i = 0; i < 3; i++) Put(game, "Plains", P1);
        ObjectId[] ids = [Put(game, Creature("A"), P0), Put(game, Creature("B"), P0)];
        Cast(game, "Whims of the Fates");
        Assert.InRange(ids.Count(x => In(game, x) == Zone.Graveyard), 0, 1);
        Assert.Contains(game.P1().Graveyard.Count, new[] { 0, 3 });
    }
}
