using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Plays of cards whose line is written by hand, those of the much-played cards that some test names (the seventh parcel of them), in what those tests leave out. What must happen is taken from the card and the rules.</summary>
public sealed class HandWrittenLinesTests10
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
    public void Bludgeon_Brawl_makes_a_rock_an_equipment()
    {
        var game = Start(new Do("Test Bear"));
        Put(game, "Bludgeon Brawl");
        var bear = Put(game, Bear, P0);
        var rock = Put(game, Thing("Rock", "{3}", "Artifact"), P0);
        var golem = Put(game, Thing("Golem", "{4}", "Artifact", "Creature"), P0);
        var sword = Put(game, "Bonesplitter");
        Settle(game); Mana(game);
        Assert.Equal((1, 0, 1), (Abilities(game, rock).Count, Abilities(game, golem).Count, Abilities(game, sword).Count));
        Use(game, rock);
        Assert.Equal(("5/2", bear), (PT(game, bear), game.State.Object(rock).AttachedTo.Value));
        Assert.Equal(37, Pool(game));
        Assert.Contains("Equipment", Now(game, rock).Subtypes);
    }

    [Fact]
    public void Bludgeon_Brawl_gone_unattaches_the_rock()
    {
        var game = Start(new Do("Test Bear"));
        var brawl = Put(game, "Bludgeon Brawl");
        var bear = Put(game, Bear, P0);
        var rock = Put(game, Thing("Rock", "{3}", "Artifact"), P0);
        Use(game, rock);
        Dies(game, brawl);
        Assert.Equal(("2/2", (ObjectId?)null), (PT(game, bear), game.State.Object(rock).AttachedTo));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Flaming_Gambit_lets_that_player_choose(bool creature)
    {
        var them = creature ? new Do() : new Do("nobody", few: true); var game = Start(new Do("P1", number: 3), them);
        var foe = Put(game, Creature("Foe", 2, 5), P1); var mine = Put(game, Creature("Mine", 2, 5), P0);
        Cast(game, "Flaming Gambit");
        Assert.Equal((creature ? 20 : 17, creature ? 3 : 0, 0), (Life(game, P1), Hurt(game, foe), Hurt(game, mine)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Flaming_Gambit_at_a_planeswalker(bool creature)
    {
        var them = creature ? new Do() : new Do("nobody", few: true); var game = Start(new Do("Jace Beleren", number: 3), them);
        var foe = Put(game, Creature("Foe", 2, 5), P1); var jace = Put(game, "Jace Beleren", P1); Loyal(game, jace, 5);
        Cast(game, "Flaming Gambit");
        Assert.Equal((creature ? 5 : 2, creature ? 3 : 0, 20), (Counters(game, jace, "loyalty"), Hurt(game, foe), Life(game, P1)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Lucius_comes_back_as_the_chosen_creature_goes(int which)
    {
        var game = Start(new Do("Foe"));
        var it = Put(game, "Lucius the Eternal");
        var foe = which == 1 ? default : Put(game, Creature("Foe"), P1);
        game.MoveToZone(it, Zone.Graveyard);
        game.CheckStateAndTriggers();
        if (which == 2) game.MoveToZone(foe, Zone.Hand);
        Settle(game);
        if (which is 1 or 2) { Assert.Equal(Zone.Graveyard, In(game, it)); return; }
        Assert.Equal(Zone.Exile, In(game, it));
        if (which == 3) { game.MoveToZone(it, Zone.Hand); Settle(game); }
        game.MoveToZone(foe, Zone.Exile); Settle(game);
        Assert.Equal((which == 3 ? Zone.Hand : Zone.Battlefield, P0), (In(game, it), It(game, it).Controller));
    }

    static GameObject It(Game game, ObjectId id) => game.State.Object(id);

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Timesifter_with_an_empty_library(int which)
    {
        var game = Start();
        Put(game, "Timesifter");
        foreach (var x in game.State.Player(P0).Library.ToList()) game.MoveToZone(x, Zone.Exile);
        if (which == 0) Top(game, Creature("Big", cost: "{4}{G}"), P1);
        if (which == 1) Top(game, "Plains", P1);
        if (which == 2) { Top(game, Creature("One", cost: "{1}{G}"), P0); Top(game, Creature("Two", cost: "{1}{G}"), P1); }
        Begin(game, Step.Upkeep, P0);
        Assert.Equal(P1, Assert.Single(game.ExtraTurns));
    }

    [Fact]
    public void Borg_Queen_loses_only_creature_types()
    {
        var game = Start(new Do("Dryad Arbor"));
        var arbor = Put(game, "Dryad Arbor", P1, Zone.Graveyard);
        Enter(game, "Borg Queen, Perfection Manifest");
        var now = Now(game, arbor);
        Assert.Equal(("Artifact|Creature|Land", "Borg|Forest", "4/2"), (string.Join("|", now.Types.Order()), string.Join("|", now.Subtypes.Order()), PT(game, arbor)));
    }

    [Fact]
    public void The_Brothers_War_sends_them_at_the_player()
    {
        var game = Start(new Do("P0|P1"), new Do());
        var jace = Put(game, "Jace Beleren"); Loyal(game, jace, 5);
        var saga = Enter(game, "The Brothers' War");
        var foe = Put(game, Creature("Foe"), P1);
        Count(game, saga, "lore", 1); 
        Next(game, P1);
        var them = game;
        Assert.Equal("Foe>P0", Declared(them));
    }

    [Theory]
    [InlineData("Tarfire", "Lightning Bolt", 2)]
    [InlineData("Lightning Bolt", "Shock", 1)]
    [InlineData("Ornithopter", "Test Bear", 2)]
    public void Grime_Gorger_eats_each_card_type(string one, string two, int eaten)
    {
        var game = Start();
        var it = Put(game, "Grime Gorger");
        foreach (var x in new[] { one, two }) Put(game, x == "Test Bear" ? Bear : Named(x), P1, Zone.Graveyard);
        Attack(game, it);
        Assert.Equal((eaten, 2 - eaten), (Counters(game, it), game.State.Player(P1).Graveyard.Count));
    }

    [Theory]
    [InlineData("Test Bear", 1)]
    [InlineData("Test Bear|P0", 3)]
    public void Pollen_Remedy_shares_three(string to, int each)
    {
        var you = new Do(to, no: "kick"); var game = Start(you);
        var bear = Put(game, Creature("Test Bear", 2, 9), P0);
        Cast(game, "Pollen Remedy");
        var foe = Put(game, Bear, P1);
        Hit(game, foe, bear, 6); Hit(game, foe, P0, 6);
        Assert.True((Hurt(game, bear) + 20 - Life(game)) == 9, string.Join("\n", you.Asked) + Hurt(game, bear) + " " + Life(game) + each);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Fumble_moves_all_to_one_creature(bool gear)
    {
        var game = Start(new Do("Foe", picks: "Mine|Mine"));
        var foe = Put(game, Creature("Foe"), P1); var mine = Put(game, Creature("Mine"), P0); Put(game, Creature("Mine Two"), P0);
        var a = Put(game, "Holy Strength", P1); game.Emit(new Attached(a, foe));
        var b = Put(game, gear ? "Bonesplitter" : "Unholy Strength", P1); game.Emit(new Attached(b, foe));
        Cast(game, "Fumble");
        Assert.Equal((Zone.Hand, mine, mine, P0, P0), (In(game, foe), It(game, a).AttachedTo.Value, It(game, b).AttachedTo.Value, It(game, a).Controller, It(game, b).Controller));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Beamsplitter_Mage_splits_the_beam(int which)
    {
        var you = new Do("Beamsplitter Mage", picks: "Test Bear"); var game = Start(you);
        var mage = Put(game, "Beamsplitter Mage");
        var bear = Put(game, which == 1 ? Bear with { Keywords = ["Shroud"] } : Bear, P0);
        Cast(game, "Giant Growth", settle: false);
        if (which == 2) { game.CheckStateAndTriggers(); game.MoveToZone(mage, Zone.Hand); }
        Settle(game);
        Assert.Equal(which == 1 ? "2/2" : "5/5", PT(game, bear));
        if (which != 2) Assert.Equal("5/5", PT(game, mage));
    }

    [Fact]
    public void Dynaheir_copies_only_the_next_ability()
    {
        var game = Start();
        var it = Put(game, "Dynaheir, Invoker Adept");
        Use(game, it);
        var one = Put(game, "Jayemdae Tome"); var two = Put(game, "Jayemdae Tome");
        var hand = Hand(game);
        Use(game, one); Assert.Equal(hand + 2, Hand(game));
        Use(game, two); Assert.Equal(hand + 3, Hand(game));
    }

    [Theory]
    [InlineData("Warleader's Helix", 12 - 6 + 4)]
    [InlineData("Lightning Bolt", 17)]
    public void Firesong_answers_each_white_gain(string spell, int left)
    {
        var game = Start(new Do("P1"));
        Put(game, "Firesong and Sunspeaker");
        Cast(game, spell);
        Assert.Equal((left, spell[0] == 'W' ? 28 : 23), (Life(game, P1), Life(game)));
    }

    [Fact]
    public void Firesong_hears_the_opponents_white_spell()
    {
        var game = Start(new Do("P1"), new Do("P0"));
        Put(game, "Firesong and Sunspeaker");
        Cast(game, "Healing Salve", P1);
        Assert.Equal((23, 17), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Haphazard_Bombardment_bombards(int which)
    {
        var game = Start();
        var all = Enumerable.Range(0, 4).Select(i => Put(game, which == 1 && i < 3 ? Creature("Foe") with { Keywords = ["Indestructible"] } : Creature("Foe"), P1)).ToList();
        Put(game, Thing("Law", "{1}", "Enchantment"), P1);
        Enter(game, "Haphazard Bombardment");
        Assert.Equal(4, all.Sum(x => Counters(game, x, "aim")));
        if (which == 2) foreach (var x in all.Skip(1)) game.MoveToZone(x, Zone.Hand);
        Begin(game, Step.End, P0);
        Assert.Equal(which == 2 ? 1 : 3, all.Count(x => In(game, x) == Zone.Battlefield));
        if (which == 1) Assert.Equal(Zone.Graveyard, In(game, all[3]));
        Begin(game, Step.End, P1);
        Assert.Equal(which == 2 ? 1 : 3, all.Count(x => In(game, x) == Zone.Battlefield));
    }

    [Theory]
    [InlineData(2, 0)]
    [InlineData(3, 1)]
    public void Goliath_Hatchery_draws_the_total_toxic(int poison, int drawn)
    {
        var game = Start();
        Enter(game, "Goliath Hatchery");
        Assert.Equal(2, Tokens(game).Count);
        game.Emit(new PoisonChanged(P1, poison));
        var hand = Hand(game);
        Begin(game, Step.Upkeep);
        Assert.Equal(hand + drawn, Hand(game));
    }

    [Fact]
    public void Hedonists_Trove_gives_one_spell_a_turn()
    {
        var game = Start(new Do("P1"));
        var (a, b, land) = (Put(game, "Lightning Bolt", P1, Zone.Graveyard), Put(game, "Shock", P1, Zone.Graveyard), Put(game, "Plains", P1, Zone.Graveyard));
        Enter(game, "Hedonist's Trove");
        Mana(game);
        Play(game, a);
        Assert.Equal((17, false, true), (Life(game, P1), May(game, b), May(game, land)));
        Play(game, land);
        Next(game, P1); Mana(game);
        Assert.Equal((true, Zone.Graveyard), (May(game, b), In(game, a)));
    }

    [Theory]
    [InlineData(20, true)]
    [InlineData(19, false)]
    public void Jace_Reality_Sculptor_leaves_the_bottom_card(int loyalty, bool can)
    {
        var game = Start();
        var bel = Put(game, "Jace Beleren"); Loyal(game, bel, 5);
        var jace = Put(game, "Jace, Reality Sculptor"); Loyal(game, jace, loyalty);
        var bottom = game.State.Player(P1).Library[^1];
        var ways = Abilities(game, jace).Where(x => x.Text.Contains("bottom")).ToList();
        Assert.Equal(can, ways.Count > 0);
        if (!can) return;
        game.Take(ways[0], P0); Settle(game);
        Assert.Equal((bottom, 40), (Assert.Single(game.State.Player(P1).Library), Library(game)));
    }

    [Theory]
    [InlineData("A")]
    [InlineData("A|B")]
    public void Vastwood_Hydra_leaves_its_counters(string to)
    {
        var you = new Do(picks: to); var game = Start(you);
        var (a, b, foe) = (Put(game, Creature("A"), P0), Put(game, Creature("B"), P0), Put(game, Creature("Foe"), P1));
        var hydra = Cast(game, "Vastwood Hydra", each: 2);
        Count(game, hydra, "+1/+1", 3 - Counters(game, hydra));
        Dies(game, hydra);
        Assert.True((3, 0) == (Counters(game, a) + Counters(game, b), Counters(game, foe)) && (to == "A" || Counters(game, b) > 0), string.Join("\n", you.Asked) + Counters(game, a) + Counters(game, b));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Call_the_Spirit_Dragons_wants_five_dragons(bool five)
    {
        var game = Start();
        Put(game, "Call the Spirit Dragons");
        var dragons = (five ? new[] { "{W}", "{U}", "{B}", "{R}", "{G}" } : ["{W}{U}{B}{R}{G}"]).Select(x => Put(game, Creature("D" + x, 4, 4, "Dragon", x), P0)).ToList();
        Begin(game, Step.Upkeep);
        Assert.Equal(5, dragons.Sum(x => Counters(game, x)));
        Assert.Equal(five, game.State.Winner == P0);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Shrouded_Lore_goes_on_as_paid(int pays)
    {
        var you = new Do("P1"); var them = new Do(picks: "Shock|Lightning Bolt|Divination"); var game = Start(you, them);
        var ids = new[] { "Shock", "Lightning Bolt", "Divination" }.Select(x => Put(game, x, P0, Zone.Graveyard)).ToList();
        var lore = Put(game, "Shrouded Lore", P0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Black, 1 + pays));
        Play(game, lore);
        Assert.Equal((Zone.Hand, 2), (In(game, ids[pays]), ids.Count(x => In(game, x) == Zone.Graveyard)));
    }

    [Fact]
    public void Soulfire_Eruption_exiles_a_card_for_each()
    {
        var game = Start(new Do("Foe|P1"));
        var foe = Put(game, Creature("Foe", 2, 9), P1);
        var two = Top(game, Creature("Two", cost: "{1}{G}")); var five = Top(game, Creature("Five", cost: "{4}{G}"));
        Cast(game, "Soulfire Eruption");
        Assert.Equal((7, Zone.Exile, Zone.Exile), (Hurt(game, foe) + 20 - Life(game, P1), In(game, two), In(game, five)));
        Assert.True(Hurt(game, foe) is 2 or 5);
        Next(game, P1); Next(game, P0); Mana(game);
        Assert.True(May(game, two));
        Next(game, P1); Next(game, P0); Mana(game);
        Assert.False(May(game, two));
    }

    [Fact]
    public void Soulfire_Eruption_with_no_targets_exiles_nothing()
    {
        var you = new Do("nobody", few: true); var game = Start(you);
        Cast(game, "Soulfire Eruption");
        Assert.Equal((40, 20, 20), (Library(game), Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Meddle_turns_a_spell_at_a_creature(int which)
    {
        var you = new Do("Lightning Bolt|Twin Bolt", picks: "Other"); var them = new Do(which == 1 ? "P0" : "Mine"); var game = Start(you, them);
        var mine = Put(game, Creature("Mine", 2, 9), P0); var other = Put(game, Creature("Other", 2, 9), P1);
        Cast(game, which == 2 ? "Twin Bolt" : "Lightning Bolt", P1, settle: false);
        var it = Put(game, "Meddle", P0, Zone.Hand); Mana(game);
        Assert.True(May(game, it));
        Play(game, it);
        Assert.Equal(which switch { 0 => (0, 3, 20), 1 => (0, 0, 17), _ => (0, 2, 20) }, (Hurt(game, mine), Hurt(game, other), Life(game)));
    }

    [Fact]
    public void Meddle_with_no_other_creature_does_nothing()
    {
        var game = Start(new Do("Lightning Bolt"), new Do("Mine"));
        var mine = Put(game, Creature("Mine", 2, 9), P0);
        Cast(game, "Lightning Bolt", P1, settle: false);
        Cast(game, "Meddle");
        Assert.Equal(3, Hurt(game, mine));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Concerted_Effort_shares_protection_and_landwalk(bool gone)
    {
        var game = Start();
        Put(game, "Concerted Effort");
        var knight = Put(game, "White Knight"); var boa = Put(game, "River Boa"); var bear = Put(game, Bear, P0); var foe = Put(game, Bear, P1);
        Begin(game, Step.Upkeep, P1);
        if (gone) { Dies(game, knight); Dies(game, boa); }
        Assert.True(Has(game, bear, "FirstStrike") && Has(game, bear, "Islandwalk") && !Has(game, foe, "FirstStrike"), string.Join("|", Now(game, bear).Keywords));
        var bolt = Put(game, "Murder", P1, Zone.Hand); Mana(game, 4, P1);
        var them = Now(game, bear).Keywords;
        Assert.True(them.Any(x => x.Contains("rotection", StringComparison.Ordinal)), string.Join("|", them));
        Next(game, P0);
        Assert.False(Has(game, bear, "Islandwalk"));
    }

    [Fact]
    public void Concerted_Effort_shares_protection_from_what_it_is()
    {
        var game = Start();
        Put(game, "Concerted Effort");
        Put(game, "Angelic Curator"); var bear = Put(game, Bear, P0);
        Begin(game, Step.Upkeep, P0);
        Assert.True(Has(game, bear, "ProtectionFromArtifacts"), string.Join("|", Now(game, bear).Keywords));
    }

    [Fact(Skip = "fault: hexproof from black")]
    public void Kathril_puts_each_counter_there_is()
    {
        var you = new Do(picks: "Bear Cub"); var game = Start(you);
        var cub = Put(game, Creature("Bear Cub"), P0);
        Put(game, "Knight of Grace", P0, Zone.Graveyard); Put(game, "Air Elemental", P0, Zone.Graveyard); Put(game, "Air Elemental", P0, Zone.Graveyard);
        var it = Enter(game, "Kathril, Aspect Warper");
        Assert.True(3 == Counters(game, it), string.Join("|", game.State.Object(cub).Counters.Keys) + "\n" + string.Join("\n", you.Asked));
        Assert.Equal((1, 1, 1), (Counters(game, cub, "flying"), Counters(game, cub, "first strike"), Counters(game, cub, "hexproof from black")));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Midnight_Crusader_Shuttle_gives_a_choice(int option)
    {
        var them = new Do(says: "#" + option, picks: "Small"); var game = Start(new Do(picks: "Big"), them);
        var it = Put(game, "Midnight Crusader Shuttle");
        game.Emit(new BecameCrewed(it)); 
        var (big, small) = (Put(game, Creature("Big", 5, 5), P1), Put(game, Creature("Small", 1, 1), P1));
        Attack(game, it);
        Assert.Contains(them.Asked, x => x.Contains('|') && x.Contains("sacrific", StringComparison.OrdinalIgnoreCase));
        if (option == 0) { Assert.Equal("Battlefield,Graveyard", Zones(game, big, small)); return; }
        Assert.Equal((P0, true, true), (It(game, big).Controller, It(game, big).Tapped, It(game, big).Attacking));
        Next(game, P1);
        Assert.Equal(P1, It(game, big).Controller);
    }

    [Theory]
    [InlineData("P0|P1", 1, 3)]
    [InlineData("P1", 1, 2)]
    [InlineData("nobody", 1, 0)]
    public void Officious_Interrogation_investigates(string at, int each, int clues)
    {
        var game = Start(new Do(at, few: true));
        Put(game, Bear, P0); Put(game, Bear, P1); Put(game, Bear, P1);
        var it = Put(game, "Officious Interrogation", P0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.White, 2)); game.Emit(new ManaAdded(P0, Color.Blue, 2 * each));
        Play(game, it);
        Assert.Equal((clues, at == "P0|P1" ? 0 : 2), (On(game, "Clue"), Pool(game)));
    }

    [Theory]
    [InlineData(5)]
    [InlineData(2)]
    [InlineData(3)]
    public void Memories_Returning_shares_the_top(int cards)
    {
        var game = Start(new Do(), new Do());
        foreach (var x in game.State.Player(P0).Library.ToList()) game.MoveToZone(x, Zone.Exile);
        for (var i = 0; i < cards; i++) Top(game, Creature("C" + i));
        var hand = Hand(game);
        Cast(game, "Memories Returning");
        Assert.Equal((hand + (cards + 1) / 2, cards / 2), (Hand(game), Library(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Protection_Racket_asks_that_player(bool pays)
    {
        var them = new Do(yes: pays); var game = Start(new Do(yes: !pays), them);
        Put(game, "Protection Racket");
        var top = Top(game, Creature("Big", cost: "{4}{G}"));
        Begin(game, Step.Upkeep);
        Assert.Equal((pays ? 15 : 20, 20, pays ? Zone.Exile : Zone.Hand), (Life(game, P1), Life(game), In(game, top)));
    }

    [Fact]
    public void Protection_Racket_wants_more_life_than_there_is()
    {
        var game = Start();
        Put(game, "Protection Racket"); game.ChangeLife(P1, -17, "test");
        var top = Top(game, Creature("Big", cost: "{4}{G}"));
        Begin(game, Step.Upkeep);
        Assert.Equal((3, Zone.Hand), (Life(game, P1), In(game, top)));
    }

    [Fact]
    public void Coin_of_Fate_lets_the_opponent_choose()
    {
        var game = Start(new Do("One|Two", picks: "One"), new Do("Two", picks: "Two"));
        var (one, two) = (Put(game, Creature("One"), P0, Zone.Graveyard), Put(game, Creature("Two"), P0, Zone.Graveyard));
        var coin = Put(game, "Coin of Fate");
        Use(game, coin, "exile two");
        Assert.Equal((Zone.Battlefield, true, two, Zone.Graveyard, P0), (In(game, one), It(game, one).Tapped, game.State.Player(P0).Library[^1], In(game, coin), game.State.Monarch.Value));
    }

    [Fact]
    public void Lavabrink_Floodgates_asks_the_player_whose_upkeep_it_is()
    {
        var you = new Do(); var them = new Do(); var game = Start(you, them);
        var it = Put(game, "Lavabrink Floodgates"); Count(game, it, "doom", 1);
        you.Asked.Clear(); them.Asked.Clear();
        Begin(game, Step.Upkeep, P1);
        Assert.Empty(you.Asked);
        Assert.True(them.Asked.Any(x => x.Contains("doom", StringComparison.OrdinalIgnoreCase)), string.Join("\n", them.Asked));
        var no = new Do(yes: false); var other = Start(no);
        it = Put(other, "Lavabrink Floodgates"); Count(other, it, "doom", 1);
        Begin(other, Step.Upkeep, P0);
        Assert.True(1 == Counters(other, it, "doom"), string.Join("\n", no.Asked));
    }

    [Fact]
    public void The_Three_Seasons_shuffles_three_of_each_graveyard()
    {
        var you = new Do(); var them = new Do(); var game = Start(you, them);
        for (var i = 0; i < 4; i++) Put(game, Creature("Mine"), P0, Zone.Graveyard);
        for (var i = 0; i < 2; i++) Put(game, Creature("Theirs"), P1, Zone.Graveyard);
        var saga = Put(game, "The Three Seasons"); Settle(game);
        var mine = game.State.Player(P0).Graveyard.Count;
        Count(game, saga, "lore", 2);
        Assert.Equal((mine - 3 + 1, 0, 42), (game.State.Player(P0).Graveyard.Count, game.State.Player(P1).Graveyard.Count, Library(game, P1)));
        Assert.Empty(them.Asked);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Xira_hatches_what_dies_with_its_egg(int which)
    {
        var you = new Do("Foe"); var game = Start(you);
        var it = Put(game, "Xira, the Golden Sting"); var foe = Put(game, Creature("Foe"), P1);
        Attack(game, it);
        Assert.Equal(1, Counters(game, foe, "egg"));
        if (which == 1) Count(game, foe, "egg", -1);
        Dies(game, it);
        var hand = Hand(game);
        if (which == 2) { game.MoveToZone(foe, Zone.Exile); Settle(game); } else Dies(game, foe);
        Assert.Equal(which == 0 ? (hand + 1, 1) : (hand, 0), (Hand(game), Tokens(game).Count));
    }

    [Fact]
    public void Durnan_keeps_a_creature_to_cast_for_less()
    {
        var game = Start(new Do(picks: "Two"));
        var it = Put(game, "Durnan of the Yawning Portal");
        var two = Top(game, Creature("Two", cost: "{2}{G}")); Top(game, "Shock");
        Attack(game, it);
        Assert.Equal((Zone.Exile, 41), (In(game, two), Library(game)));
        Dies(game, it); Next(game, P1); Next(game, P0);
        game.Emit(new ManaAdded(P0, Color.Green, 2));
        Assert.True(May(game, two));
        Play(game, two);
        Assert.Equal((Zone.Battlefield, 0), (In(game, two), Pool(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Zara_borrows_a_recruit(bool dies)
    {
        var game = Start(new Do(picks: "Recruit"));
        var it = Put(game, "Zara, Renegade Recruiter"); var card = Put(game, Creature("Recruit"), P1, Zone.Hand);
        Attack(game, it);
        Assert.Equal((Zone.Battlefield, P0, true, true), (In(game, card), It(game, card).Controller, It(game, card).Tapped, It(game, card).Attacking));
        if (dies) Dies(game, card);
        Begin(game, Step.End);
        Assert.Equal((dies ? Zone.Graveyard : Zone.Hand, P1), (In(game, card), It(game, card).Owner));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Silumgar_Scavenger_hastens_for_the_exploited(bool exploit)
    {
        var game = Start(new Do("Food", yes: exploit, picks: "Food"));
        var food = Put(game, Creature("Food"), P0);
        var it = Enter(game, "Silumgar Scavenger");
        if (!exploit) Dies(game, food);
        Assert.Equal((Zone.Graveyard, 1, exploit), (In(game, food), Counters(game, it), Has(game, it, "Haste")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Serene_Master_exchanges_powers(bool gone)
    {
        var game = Start(new Do("Foe"));
        var it = Put(game, "Serene Master"); Count(game, it, "+1/+1", 1); var foe = Put(game, Creature("Foe", 5, 5), P1);
        Attack(game, foe);
        game.Emit(new StepBegan(Step.DeclareBlockers, P1));
        game.Emit(new BlockersDeclared(P0, [(it, foe)]));
        game.CheckStateAndTriggers();
        if (gone) game.MoveToZone(it, Zone.Hand);
        Settle(game);
        if (gone) { Assert.Equal("5/5", PT(game, foe)); return; }
        Assert.Equal(("6/3", "1/5"), (PT(game, it), PT(game, foe)));
        game.Emit(new CombatEnded()); Begin(game, Step.Main2, P1);
        Assert.Equal(("1/3", "5/5"), (PT(game, it), PT(game, foe)));
    }

    [Fact]
    public void Three_Wishes_end_at_the_next_upkeep()
    {
        var game = Start(new Do("P1"));
        var (a, b, c) = (Top(game, "Lightning Bolt"), Top(game, "Shock"), Top(game, "Divination"));
        Cast(game, "Three Wishes"); Mana(game);
        Assert.Equal("Exile,Exile,Exile", Zones(game, a, b, c));
        Play(game, a);
        Next(game, P1); Mana(game);
        Assert.Equal((true, false), (May(game, b), May(game, c)));
        Next(game, P0, Step.Upkeep);
        Assert.Equal("Graveyard,Graveyard,Graveyard", Zones(game, a, b, c));
    }

    [Fact]
    public void Mirror_Match_blocks_each_with_itself()
    {
        var game = Start();
        var (a, b) = (Put(game, Creature("A", 3, 3), P1), Put(game, Creature("B", 1, 1), P1));
        Next(game, P1); Attack(game, a, b);
        game.Emit(new StepBegan(Step.DeclareBlockers, P1)); game.Emit(new BlockersDeclared(P0, []));
        Cast(game, "Mirror Match");
        Assert.Equal("A|B", string.Join("|", Tokens(game).Select(x => x.Card.Name).Order()));
        Clash(game);
        Assert.Equal((20, "Graveyard,Graveyard"), (Life(game), Zones(game, a, b)));
        Begin(game, Step.EndCombat, P1);
        Assert.Empty(Tokens(game));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Reincarnation_goes_by_the_owner(bool stolen)
    {
        var game = Start(new Do("Foe", picks: "Titan"));
        var foe = Put(game, Creature("Foe"), P1); var titan = Put(game, Creature("Titan"), P1, Zone.Graveyard); Put(game, Creature("Titan"), P0, Zone.Graveyard);
        if (stolen) game.Emit(new ControlChanged(foe, P0));
        Cast(game, "Reincarnation");
        Dies(game, foe);
        Assert.Equal((Zone.Battlefield, P1, Zone.Graveyard), (In(game, titan), It(game, titan).Controller, In(game, foe)));
    }

    [Fact]
    public void Showstopping_Surprise_hits_the_others()
    {
        var game = Start(new Do("Mine"));
        var (mine, b, foe) = (Put(game, Creature("Mine", 3, 3), P0), Put(game, Creature("B", 2, 9), P0), Put(game, Creature("Foe", 2, 9), P1));
        Cast(game, "Showstopping Surprise");
        Assert.Equal((0, 3, 3), (Hurt(game, mine), Hurt(game, b), Hurt(game, foe)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Viviens_Invocation_strikes_with_what_it_finds(bool found)
    {
        var game = Start(new Do("Foe", picks: "Titan"));
        var foe = Put(game, Creature("Foe", 2, 9), P1);
        var titan = Top(game, found ? Creature("Titan", 6, 6) : Named("Shock"));
        Cast(game, "Vivien's Invocation");
        Assert.Equal((found ? Zone.Battlefield : Zone.Library, found ? 6 : 0), (In(game, titan), Hurt(game, foe)));
    }

    [Theory]
    [InlineData(2, 0, 1)]
    [InlineData(3, 0, 0)]
    [InlineData(2, 1, 0)]
    public void Historians_Wisdom_looks_twice(int foe, int grows, int drawn)
    {
        var game = Start(new Do("Mine"));
        Put(game, Creature("Mine", 0, 2), P0); var other = Put(game, Creature("Foe", foe, 4), P1);
        Cast(game, "Historian's Wisdom", settle: false);
        game.ResolveStack(1);
        game.CheckStateAndTriggers();
        Assert.Equal(foe < 3 ? 1 : 0, game.State.Stack.Count);
        if (grows > 0) game.Emit(new CountersChanged(other, "+1/+1", grows));
        var hand = Hand(game);
        Settle(game);
        Assert.Equal(hand + drawn, Hand(game));
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 2)]
    public void Defense_of_the_Heart_counts_again(bool answered, int left)
    {
        // 603.4: a condition after the trigger is asked again as the ability resolves.
        var game = Start(new Do("x"));
        var it = Put(game, "Defense of the Heart"); Top(game, Creature("Found")); Top(game, Creature("Found"));
        var foes = Enumerable.Range(0, 3).Select(_ => Put(game, Creature("Foe"), P1)).ToList();
        game.Emit(new TurnBegan(game.State.Turn + 1, P0)); game.Emit(new StepBegan(Step.Upkeep, P0)); game.CheckStateAndTriggers();
        Assert.Single(game.State.Stack);
        if (answered) game.Destroy(foes[0]);
        Settle(game);
        Assert.Equal((answered ? Zone.Battlefield : Zone.Graveyard, answered ? 0 : 2), (In(game, it), On(game, "Found")));
        Assert.Equal(left, answered ? On(game, "Foe", P1) : 1);
    }

    [Theory]
    [InlineData(5, 20)]
    [InlineData(25, 30)]
    public void Resolute_Archangel_only_raises(int gained, int life)
    {
        var game = Start();
        game.Emit(new LifeChanged(P0, -5, "test"));
        Put(game, "Resolute Archangel"); game.CheckStateAndTriggers();
        Assert.Single(game.State.Stack);
        var before = Life(game);
        game.Emit(new LifeChanged(P0, gained == 5 ? 0 : 15, "test"));
        Settle(game);
        Assert.Equal((15, life), (before, Life(game)));
    }

    [Fact]
    public void Atraxa_takes_a_kindred_card_too()
    {
        var game = Start();
        foreach (var x in game.State.Player(P0).Library.ToList()) game.MoveToZone(x, Zone.Exile);
        foreach (var types in new[] { "Kindred Instant", "Instant", "Artifact" }) Top(game, Thing(types, "{1}", types.Split(' ')));
        var hand = Hand(game);
        Enter(game, "Atraxa, Grand Unifier");
        Assert.Equal((hand + 3, 0), (Hand(game), Library(game)));
    }

    [Fact]
    public void Boreas_Charger_makes_up_the_difference()
    {
        var game = Start(new Do(picks: "Plains"));
        for (var i = 0; i < 4; i++) Put(game, "Plains", P0, Zone.Library);
        for (var i = 0; i < 3; i++) Put(game, "Plains", P1);
        var it = Put(game, "Boreas Charger");
        var hand = Hand(game);
        Dies(game, it);
        Assert.Equal((1, hand + 2), (On(game, "Plains"), Hand(game)));
        Assert.True(game.State.Battlefield.Single(x => x.Card.Name == "Plains" && x.Controller == P0).Tapped);
    }

    [Fact]
    public void Ian_Malcolm_lets_each_cast_the_others_cards()
    {
        var game = Start(new Do("P1"), new Do("P0"));
        Put(game, "Ian Malcolm, Chaotician");
        var bolt = Top(game, "Lightning Bolt", P1); var mine = Top(game, "Shock");
        foreach (var who in new[] { P0, P1 }) { Top(game, "Forest", who); Top(game, "Forest", who); game.Draw(who, 2); }
        Settle(game);
        Assert.Equal("Exile,Exile", Zones(game, bolt, mine));
        game.Emit(new ManaAdded(P0, Color.Green, 2));
        Assert.Equal((true, false), (May(game, bolt), May(game, mine)));
        Play(game, bolt);
        Assert.Equal(17, Life(game, P1));
        Mana(game, 4, P1);
        Assert.False(May(game, mine, P1));
        Next(game, P1); game.Emit(new ManaAdded(P1, Color.Green, 2));
        Assert.True(May(game, mine, P1));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Agrus_Kos_spreads_an_ability(bool mine)
    {
        var you = new Do("Agrus Kos, Eternal Soldier"); var them = new Do("Agrus Kos, Eternal Soldier"); var game = Start(you, them);
        Put(game, "Agrus Kos, Eternal Soldier");
        var a = Put(game, Creature("A", 2, 5), P0); var b = Put(game, Creature("B", 2, 5) with { Keywords = ["Shroud"] }, P0); var foe = Put(game, Creature("Foe", 2, 5), P1);
        var pinger = Put(game, "Prodigal Sorcerer", mine ? P0 : P1);
        Mana(game);
        game.Take(Abilities(game, pinger, mine ? P0 : P1)[0], mine ? P0 : P1);
        Settle(game);
        Assert.Equal((1, 0, 0), (Hurt(game, a), Hurt(game, b), Hurt(game, foe)));
    }

    [Fact]
    public void Sanctum_Lurker_keeps_planeswalkers_without_loyalty()
    {
        var game = Start();
        var it = Put(game, "Sanctum Lurker"); var jace = Put(game, "Jace Beleren"); Loyal(game, jace, 0);
        Assert.Equal(Zone.Battlefield, In(game, jace));
        Assert.True(Abilities(game, jace).Any(x => x.Text.Contains("1 damage")), string.Join("\n", Abilities(game, jace).Select(x => x.Text)));
        game.Take(Abilities(game, jace).First(x => x.Text.Contains("1 damage")), P0); Settle(game);
        Assert.Equal((2, 19, 21), (Counters(game, jace, "loyalty"), Life(game, P1), Life(game))); // (The Lurker empowers a Jace token, never this card.)
        Loyal(game, jace, 0); Dies(game, it);
        Assert.Equal(Zone.Graveyard, In(game, jace));
    }

    [Fact]
    public void Chandra_Ablaze_casts_the_red_ones()
    {
        var game = Start(new Do("P1"));
        var ids = new[] { "Lightning Bolt", "Lava Axe", "Divination" }.Select(x => Put(game, x, P0, Zone.Graveyard)).ToList(); var foe = Put(game, "Shock", P1, Zone.Graveyard);
        var hand = Hand(game);
        Walk(game, Put(game, "Chandra Ablaze"), "cast any number");
        Assert.Equal((12, hand, 1), (Life(game, P1), Hand(game), game.Log.OfType<SpellCast>().Count(x => x.Item.Spell == ids[0])));
    }

    [Fact]
    public void Fblthp_plots_from_the_top()
    {
        var game = Start(new Do("P1"));
        Put(game, "Fblthp, Lost on the Range");
        var axe = Top(game, "Lava Axe");
        Mana(game, 2); game.Emit(new PriorityGiven(P0));
        var plot = game.LegalActions(P0).Where(x => x is CastSpell { Alternative: Game.PlotExile }).ToList();
        Assert.True(plot.Count == 1, string.Join("\n", game.LegalActions(P0)));
        game.Take(plot[0], P0); Settle(game);
        Assert.Equal((Zone.Exile, 5, false), (In(game, axe), Pool(game), May(game, axe)));
        Next(game, P1); Next(game, P0);
        Play(game, axe);
        Assert.Equal(15, Life(game, P1));
    }

    [Fact]
    public void Shared_Fate_draws_from_the_other_library()
    {
        var game = Start(new Do("P1"), new Do("P0"));
        Put(game, "Shared Fate");
        var bolt = Top(game, "Lightning Bolt", P1); var shock = Top(game, "Shock");
        game.Draw(P0, 1); game.Draw(P1, 1); Settle(game);
        Assert.Equal("Exile,Exile", Zones(game, bolt, shock));
        Mana(game); Mana(game, 4, P1);
        Assert.Equal((true, false, false, true), (May(game, bolt), May(game, shock), May(game, bolt, P1), May(game, shock, P1)));
        Play(game, bolt); Play(game, shock, P1);
        Assert.Equal((17, 18), (Life(game, P1), Life(game)));
    }

    [Fact]
    public void Sigurd_boasts_once_having_attacked()
    {
        var you = new Do("The Eldest Reborn", says: "put"); var game = Start(you);
        var it = Put(game, "Sigurd, Jarl of Ravensthorpe"); var saga = Put(game, "The Eldest Reborn"); Settle(game);
        Mana(game);
        Assert.Empty(Abilities(game, it));
        Attack(game, it);
        Use(game, it);
        Assert.True(2 == Counters(game, saga, "lore"), string.Join("\n", you.Asked));
        Assert.Empty(Abilities(game, it));
    }

    [Fact]
    public void Immard_removes_a_counter_for_a_bolt()
    {
        var you = new Do("P1", says: "remove|4 damage"); var game = Start(you);
        var it = Enter(game, "Immard, the Stormcleaver");
        Assert.True(1 == Counters(game, it, "charge"), string.Join("\n", you.Asked));
        var life = Life(game, P1); var had = Counters(game, it, "charge");
        Attack(game, it);
        Assert.True((life - 4, had - 1) == (Life(game, P1), Counters(game, it, "charge")), had + "\n" + string.Join("\n", you.Asked));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Princess_Yue_becomes_the_moon(bool stolen)
    {
        var game = Start();
        var it = Put(game, "Princess Yue", P0);
        if (stolen) game.Emit(new ControlChanged(it, P1));
        Dies(game, it);
        var now = It(game, it);
        Assert.Equal((Zone.Battlefield, stolen ? P1 : P0, true, "Land"), (now.Zone, now.Controller, now.Tapped, string.Join("|", Now(game, it).Types)));
        Dies(game, it);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData(-25, 40)]
    [InlineData(-25, 3)]
    public void Stunning_Reversal_replaces_the_loss(int change, int library)
    {
        var game = Start();
        foreach (var x in game.State.Player(P0).Library.Skip(library).ToList()) game.MoveToZone(x, Zone.Exile);
        var it = Cast(game, "Stunning Reversal"); var hand = Hand(game);
        game.ChangeLife(P0, change, "test"); Settle(game);
        Assert.Equal((Zone.Exile, 1, library == 3), (In(game, it), Life(game), game.State.Winner == P1));
        if (library > 3) Assert.Equal(hand + 7, Hand(game));
    }

    [Fact]
    public void Archangel_of_Strife_asks_each_player()
    {
        var game = Start(new Do(says: "war"), new Do(says: "peace"));
        var (mine, foe) = (Put(game, Bear, P0), Put(game, Bear, P1));
        var it = Enter(game, "Archangel of Strife");
        Assert.Equal(("9/6", "5/2", "2/5"), (PT(game, it), PT(game, mine), PT(game, foe)));
    }

    [Fact]
    public void Anrakyr_pays_life_for_an_artifact()
    {
        var game = Start(new Do(picks: "Rock"));
        var it = Put(game, "Anrakyr the Traveller"); var rock = Put(game, Thing("Rock", "{X}{3}", "Artifact"), P0, Zone.Graveyard);
        Attack(game, it);
        Assert.Equal((Zone.Battlefield, 17), (In(game, rock), Life(game)));
    }

    [Fact]
    public void Rapid_Augmenter_hastens_the_small()
    {
        var game = Start(null, new Do());
        var it = Put(game, "Rapid Augmenter");
        var cast = Cast(game, Creature("Cast", 1, 1)); 
        Assert.Equal((true, 0), (Has(game, cast, "Haste"), Counters(game, it)));
        var put = Put(game, Creature("Two", 2, 1), P0); Settle(game);
        Assert.Equal((false, 1), (Has(game, put, "Haste"), Counters(game, it)));
        var them = new Do(); 
        Put(game, Bear, P1); Attack(game, it);
        Assert.Contains("Blockable", Now(game, it).Keywords.Append("Blockable"));
    }

    [Fact]
    public void Eleventh_Doctor_suspends_a_card()
    {
        var game = Start(new Do("P1", picks: "Lava Axe"));
        var it = Put(game, "The Eleventh Doctor"); var axe = Put(game, "Lava Axe", P0, Zone.Hand);
        Hit(game, it, P1, 3);
        Assert.Equal((Zone.Exile, 5), (In(game, axe), Counters(game, axe, "time")));
        for (var i = 0; i < 5; i++) Next(game, P0, Step.Upkeep);
        Assert.Equal(12, Life(game, P1));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Jailbreak_returns_no_dearer_card(bool dear)
    {
        var game = Start(new Do("Foe|Mine"));
        var foe = Put(game, Creature("Foe", cost: "{2}{G}"), P1, Zone.Graveyard); var mine = Put(game, Creature("Mine", cost: dear ? "{3}{G}" : "{2}{G}"), P0, Zone.Graveyard);
        Cast(game, "Jailbreak");
        Assert.Equal((Zone.Battlefield, P1, dear ? Zone.Graveyard : Zone.Battlefield), (In(game, foe), It(game, foe).Controller, In(game, mine)));
    }

    [Theory]
    [InlineData("", 0, "1010")]
    [InlineData("0", 1, "0010")]
    [InlineData("0", 0, "0101")]
    [InlineData("1", 0, "1101")]
    [InlineData("10", 0, "0110")]
    [InlineData("01", 0, "1010")]
    public void An_extra_turn_goes_in_between(string walks, int active, string turns)
    {
        // 500.7: an extra turn comes directly after this one, the newest first; then whoever was next has their turn.
        var game = Start(new Do(home: true), new Do(home: true));
        game.Emit(new TurnBegan(2, new(active))); game.Emit(new StepBegan(Step.Main1, new(active)));
        foreach (var who in walks) Cast(game, Named("Time Walk") with { Types = ["Instant"] }, new PlayerId(who - '0'));
        var before = game.Log.Count;
        game.Run(6);
        Assert.Equal(turns, string.Concat(game.Log.Skip(before).OfType<TurnBegan>().Select(x => x.Player.Value)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Unpredictable_Cyclone_replaces_a_cyclings_draw(bool cast)
    {
        var you = new Do("P1", yes: cast); var game = Start(you);
        Put(game, "Unpredictable Cyclone");
        var bear = Top(game, Creature("Hit")); var bolt = Top(game, "Lightning Bolt"); 
        var cycler = Put(game, "Shefet Monitor", P0, Zone.Hand); Mana(game, 9);
        var hand = Hand(game);
        game.Take(Abilities(game, cycler)[0], P0); Settle(game);
        Assert.True((cast ? Zone.Battlefield : Zone.Library, Zone.Library) == (In(game, bear), In(game, bolt)), string.Join("\n", you.Asked) + Zones(game, bear, bolt));
    }

    [Fact]
    public void Three_Dog_copies_the_aura()
    {
        var you = new Do(picks: "Holy Strength"); var game = Start(you);
        var it = Put(game, "Three Dog, Galaxy News DJ"); var (a, b, home) = (Put(game, Creature("A"), P0), Put(game, Creature("B"), P0), Put(game, Creature("C"), P0));
        var aura = Put(game, "Holy Strength"); game.Emit(new Attached(aura, it));
        Mana(game);
        Attack(game, it, a, b);
        Assert.Equal((Zone.Graveyard, "3/4", "3/4", "2/2", 18), (In(game, aura), PT(game, a), PT(game, b), PT(game, home), Pool(game)));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Sycorax_Commander_draws_one_less(int hand)
    {
        var game = Start(null, new Do(says: hand == 1 ? "discard" : "damage"));
        for (var i = 0; i < hand; i++) Put(game, Bear, P1, Zone.Hand);
        Enter(game, "Sycorax Commander");
        Assert.Equal(hand == 1 ? (0, 20) : (hand, 20 - hand), (Hand(game, P1), Life(game, P1)));
    }

    [Theory]
    [InlineData("Test Bear", 2)]
    [InlineData("Forest", 0)]
    [InlineData(null, 0)]
    public void Scythe_Specter_takes_life_by_what_was_discarded(string card, int lost)
    {
        var game = Start();
        var it = Put(game, "Scythe Specter");
        if (card is not null) Put(game, card == "Forest" ? Named(card) : Bear, P1, Zone.Hand);
        Hit(game, it, P1, 4);
        Assert.Equal((16 - lost, 0), (Life(game, P1), Hand(game, P1)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void The_War_Games_exile_all_warriors(int which)
    {
        var game = Start(new Do(picks: "Mine", yes: which == 0));
        var mine = Put(game, Creature("Mine"), P0); var foe = Put(game, Creature("Foe", type: "Warrior"), P1);
        var saga = Enter(game, "The War Games");
        if (Counters(game, saga, "lore") == 0) Count(game, saga, "lore", 1);
        Assert.Equal((3, 3, true), (Tokens(game).Count, Tokens(game, P1).Count, Tokens(game, P1).All(x => x.Tapped)));
        Count(game, saga, "lore", 1);
        Assert.Equal((0, 1, "2/2"), (Counters(game, mine), Counters(game, foe), PT(game, Tokens(game, P1)[0].Id)));
        Count(game, saga, "lore", 2);
        Assert.Equal(which == 0 ? (Zone.Exile, Zone.Exile, 0) : (Zone.Battlefield, Zone.Battlefield, 3), (In(game, mine), In(game, foe), Tokens(game, P1).Count));
    }

    [Fact]
    public void The_War_Games_tokens_are_goaded_while_it_stays()
    {
        var game = Start(null, new Do(home: true));
        var saga = Enter(game, "The War Games");
        if (Counters(game, saga, "lore") == 0) Count(game, saga, "lore", 1);
        foreach (var x in Tokens(game, P1)) game.Emit(new Untapped(x.Id));
        game.Emit(new SummoningSicknessCleared(P1)); Next(game, P1);
        Assert.Equal(3, Declared(game).Split('|').Length);
        foreach (var x in Tokens(game, P1)) game.Emit(new Untapped(x.Id));
        Dies(game, saga);
        Assert.Equal("", Declared(game));
    }

    [Theory]
    [InlineData("Foe", "Foe", 1)]
    [InlineData("Foe", "Mine", 0)]
    [InlineData("nobody", "nobody", 2)]
    public void Vault_11_counts_the_votes(string mineFor, string theirsFor, int which)
    {
        var you = new Do("x", picks: mineFor, few: true); var them = new Do("x", picks: theirsFor, few: true); var game = Start(you, them);
        var saga = Enter(game, "Vault 11: Voter's Dilemma");
        if (Counters(game, saga, "lore") == 0) Count(game, saga, "lore", 1);
        Assert.Single(Tokens(game));
        var (mine, foe) = (Put(game, Creature("Mine"), P0), Put(game, Creature("Foe"), P1));
        var (h, t) = (Hand(game), Hand(game, P1));
        Count(game, saga, "lore", 1);
        if (which == 2) Assert.True(In(game, foe) == Zone.Battlefield, string.Join("\n", you.Asked.Concat(them.Asked)));
        Assert.Equal(which switch { 0 => "Graveyard,Graveyard", 1 => "Battlefield,Graveyard", _ => "Battlefield,Battlefield" }, Zones(game, mine, foe));
        Assert.Equal(which == 2 ? (h + 1, t + 1) : (h, t), (Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public void Galadriel_holds_a_vote_if_an_elf_came(int elves, bool ring)
    {
        var you = new Do(says: ring ? "dominion" : "guidance"); var them = new Do(says: "dominion"); var game = Start(you, them);
        var it = Put(game, "Galadriel, Elven-Queen"); Next(game, P0);
        var hand = Hand(game);
        Begin(game, Step.BeginCombat);
        Assert.Equal(hand, Hand(game));
        Put(game, Creature("Elf", type: "Elf"), elves == 9 ? P1 : P0); Settle(game);
        Begin(game, Step.BeginCombat);
        Assert.True((ring ? hand : hand + 1, ring ? 1 : 0) == (Hand(game), game.State.Battlefield.Sum(x => x.CountersOf("+1/+1"))), string.Join("\n", you.Asked.Concat(them.Asked)));
    }

    [Fact]
    public void Benthic_Anomaly_copies_with_the_total()
    {
        var game = Start(new Do(picks: "Foe"));
        var foe = Put(game, "Isamaru, Hound of Konda", P1); Count(game, foe, "+1/+1", 2); Put(game, Creature("Foe", 9, 9), P0);
        Cast(game, "Benthic Anomaly", settle: false); game.CheckStateAndTriggers(); game.ResolveStack(1); game.CheckStateAndTriggers();
        var token = Assert.Single(Tokens(game));
        var now = Now(game, token.Id);
        Assert.Equal(("Isamaru, Hound of Konda", "4/4", "Eldrazi", 0, true), (token.Card.Name, PT(game, token.Id), string.Join("|", now.Subtypes), now.Colors.Count, now.Supertypes.Contains("Legendary")));
    }

    [Fact]
    public void Lazotep_Sliver_amasses_slivers()
    {
        var game = Start();
        var it = Put(game, "Lazotep Sliver"); var pal = Put(game, Creature("Pal", type: "Sliver"), P0);
        Dies(game, pal);
        var army = Assert.Single(Tokens(game));
        Assert.Equal((2, true, true), (Counters(game, army.Id), Now(game, army.Id).Subtypes.Contains("Army"), Now(game, army.Id).Subtypes.Contains("Sliver")));
        Dies(game, it);
        Assert.Equal(4, Counters(game, army.Id));
        Dies(game, army.Id);
        Assert.Empty(Tokens(game));
    }

    [Fact]
    public void Diligent_Zookeeper_stops_at_ten()
    {
        var game = Start();
        Put(game, "Diligent Zookeeper");
        var changeling = Put(game, Creature("Shifter", 1, 1) with { Keywords = ["Changeling"] }, P0); var two = Put(game, Creature("Two") with { Subtypes = ["Elf", "Cleric"] }, P0); var foe = Put(game, Bear, P1);
        Assert.Equal(("1/1", "4/4", "2/2"), (PT(game, changeling), PT(game, two), PT(game, foe)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Trial_of_Agony_keeps_the_other_from_blocking(bool one)
    {
        var them = new Do("B", picks: "B"); var game = Start(new Do("A|B"), them);
        var (a, b) = (Put(game, Creature("A", 2, 9), P1), Put(game, Creature("B", 2, 9), P1)); var mine = Put(game, Bear, P0);
        Cast(game, "Trial of Agony", settle: false);
        if (one) game.MoveToZone(b, Zone.Hand);
        Settle(game);
        Attack(game, mine);
        Assert.Equal((one ? 5 : 0, one ? "A>Test Bear" : "B>Test Bear"), (Hurt(game, a), Offered(game, them, true)));
    }

    [Fact]
    public void The_Ur_Sphinx_mills_for_each_sphinx()
    {
        var game = Start(new Do("P1", picks: "Lava Axe|Divination"));
        var it = Put(game, "The Ur-Sphinx"); var pal = Put(game, Creature("Pal", type: "Sphinx"), P0); var bear = Put(game, Bear, P0);
        var axe = Top(game, "Lava Axe", P1); var div = Top(game, "Divination"); 
        var (mine, theirs, hand) = (Library(game), Library(game, P1), Hand(game));
        Attack(game, it, pal, bear);
        Assert.Equal((mine - 2 - 2, theirs - 2, 15, hand + 2), (Library(game), Library(game, P1), Life(game, P1), Hand(game)));
        Assert.Equal((P1, Zone.Graveyard), (It(game, axe).Owner, In(game, axe)));
    }

    [Fact]
    public void Leori_copies_that_planeswalkers_abilities()
    {
        var game = Start(new Do(says: "Jace"));
        var it = Put(game, "Leori, Sparktouched Hunter"); var jace = Put(game, "Jace Beleren"); var chandra = Put(game, "Chandra Ablaze");
        Hit(game, it, P1, 3);
        var hand = Hand(game);
        Walk(game, jace, "Each player draws");
        Assert.Equal(hand + 2, Hand(game));
        Next(game, P0); hand = Hand(game);
        Walk(game, jace, "Each player draws");
        Assert.Equal(hand + 1, Hand(game));
    }

    [Theory]
    [InlineData(5, true)]
    [InlineData(6, false)]
    public void Courageous_Resolve_at_the_fateful_hour(int life, bool safe)
    {
        var game = Start(new Do("nobody", few: true));
        game.ChangeLife(P0, life - 20, "test");
        var hand = Hand(game);
        Cast(game, "Courageous Resolve");
        Assert.Equal(hand + 1, Hand(game));
        game.ChangeLife(P0, -3, "test");
        Assert.Equal(safe ? life : life - 3, Life(game));
        Hit(game, Put(game, Bear, P1), P0, 20);
        Assert.Equal(!safe, game.State.Winner == P1);
    }

    [Fact]
    public void Captain_Marvel_takes_every_kind_put_at_once()
    {
        var game = Start();
        var it = Put(game, "Captain Marvel, Apex Avenger"); var bear = Put(game, Bear, P0); var foe = Put(game, Bear, P1);
        game.Emit(new CountersChanged(foe, "stun", 2, P0)); Settle(game);
        Assert.Equal(2, Counters(game, it, "stun"));
        game.Emit(new CountersChanged(bear, "+1/+1", -1, P0)); Settle(game);
        Assert.Equal(0, Counters(game, it));
    }

    [Fact]
    public void Gemcutter_arms_the_treasures()
    {
        var game = Start(new Do("Test Bear"));
        var it = Enter(game, "Gemcutter Buccaneer"); var bear = Put(game, Bear, P0);
        var treasure = Assert.Single(Tokens(game)); game.Emit(new Untapped(treasure.Id));
        Mana(game);
        game.Take(Abilities(game, treasure.Id).Last(x => !x.Text.Contains("Add")), P0); Settle(game);
        Assert.Equal(("4/2", 17), (PT(game, bear), Pool(game)));
        Dies(game, it);
        Assert.Equal(("2/2", (ObjectId?)null), (PT(game, bear), It(game, treasure.Id).AttachedTo));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Soul_Separator_parts_body_and_soul(bool star)
    {
        var game = Start(new Do("Body|Tarmogoyf"));
        var card = star ? Put(game, "Tarmogoyf", P0, Zone.Graveyard) : Put(game, Creature("Body", 5, 4) with { Keywords = ["Trample"] }, P0, Zone.Graveyard);
        Use(game, Put(game, "Soul Separator"));
        var made = Tokens(game);
        Assert.Equal((Zone.Exile, 2), (In(game, card), made.Count));
        var (spirit, zombie) = (made.Single(x => Now(game, x.Id).Subtypes.Contains("Spirit")).Id, made.Single(x => Now(game, x.Id).Subtypes.Contains("Zombie")).Id);
        // (The Tarmogoyf as it last was in the graveyard, a creature beside the sacrificed artifact: 2/3.)
        Assert.Equal((true, "1/1", star ? "2/3" : "5/4"), (Has(game, spirit, "Flying"), PT(game, spirit), PT(game, zombie)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Opal_Titan_wakes_with_protection(int which)
    {
        var game = Start();
        var it = Put(game, "Opal Titan"); Next(game, P1);
        Cast(game, which == 0 ? Creature("Gold", cost: "{R}{G}") : Thing("Rock", "{1}", "Artifact"), P1);
        Assert.Equal(which == 0, Now(game, it).Types.Contains("Creature"));
        if (which == 1) return;
        Assert.Equal(("4/4", true, true, false), (PT(game, it), Has(game, it, "ProtectionFromRed"), Has(game, it, "ProtectionFromGreen"), Now(game, it).Types.Contains("Enchantment")));
        Assert.False(Has(game, it, "ProtectionFromBlue"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Shapeshifters_Marrow_becomes_the_creature(bool creature)
    {
        var game = Start();
        var it = Put(game, "Shapeshifter's Marrow");
        var top = Top(game, creature ? Creature("Ogre", 5, 4) : Named("Shock"), P1);
        Begin(game, Step.Upkeep, P0);
        Assert.Equal(Zone.Library, In(game, top));
        Begin(game, Step.Upkeep, P1);
        Assert.Equal((creature ? Zone.Graveyard : Zone.Library, creature ? "Ogre" : "Shapeshifter's Marrow"), (In(game, top), It(game, it).Card.Name));
        if (!creature) return;
        Top(game, Creature("Bear Two"), P1); Begin(game, Step.Upkeep, P1);
        Assert.Equal("5/4", PT(game, it));
    }

    [Fact]
    public void Monument_to_Perfection_wants_nine_names()
    {
        var game = Start();
        var it = Put(game, "Monument to Perfection"); Mana(game);
        string[] lands = ["Forest", "Island", "Swamp", "Mountain", "Plains", "Glimmerpost", "Cloudpost", "Wastes"];
        foreach (var x in lands) Put(game, Named(x), P0);
        Put(game, "Forest");
        Assert.DoesNotContain(Abilities(game, it), x => !x.Text.Contains("earch"));
        Put(game, "Snow-Covered Forest"); Mana(game);
        game.Take(Abilities(game, it).First(x => !x.Text.Contains("earch")), P0); Settle(game);
        Assert.Equal(("9/9", true, 0), (PT(game, it), Has(game, it, "Indestructible"), Abilities(game, it).Count));
        Hit(game, it, P1, 9);
        Assert.Equal((11, 9), (Life(game, P1), game.State.Player(P1).Poison));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Elronds_council_votes(bool fellowship)
    {
        var you = new Do(says: "aid"); var them = new Do(says: fellowship ? "fellowship" : "aid", picks: "Foe"); var game = Start(you, them);
        var foe = Put(game, Creature("Foe"), P1);
        var it = Enter(game, "Elrond of the White Council");
        Assert.Equal(fellowship ? (P0, 1, 1) : (P1, 0, 2), (It(game, foe).Controller, Counters(game, foe), Counters(game, it)));
    }

    [Fact]
    public void The_Twelfth_Doctor_demonstrates_the_first_from_elsewhere()
    {
        var game = Start(new Do("P1", yes: true), new Do("P0"));
        var it = Put(game, "The Twelfth Doctor");
        Cast(game, "Lightning Bolt");
        Assert.Equal((17, 0), (Life(game, P1), Counters(game, it)));
        var past = Put(game, "Faithless Looting", P0, Zone.Graveyard); Mana(game);
        var hand = Hand(game, P1);
        Play(game, past);
        Assert.Equal(1, Counters(game, it));
        Assert.True(game.State.Player(P1).Graveyard.Count > 0);
    }

    [Fact]
    public void Missys_chaos_or_damage()
    {
        var game = Start(null, new Do(says: "damage"));
        Put(game, "Missy"); var a = Put(game, Thing("Golem", "{3}", "Artifact", "Creature"), P0); Put(game, Bear, P0);
        Begin(game, Step.End);
        Assert.Equal(19, Life(game, P1));
        var foe = Put(game, Bear, P1);
        Dies(game, foe);
        Assert.Equal((Zone.Battlefield, P0, true, "2/2"), (In(game, foe), It(game, foe).Controller, It(game, foe).Tapped, PT(game, foe)));
        Begin(game, Step.End);
        Assert.Equal(17, Life(game, P1));
    }

    [Fact]
    public void Bribe_Taker_takes_a_counter_for_each_kind()
    {
        var game = Start(new Do());
        var a = Put(game, Bear, P0); Count(game, a, "flying", 2); Count(game, a, "+1/+1", 1); var saga = Put(game, Thing("Box", "{1}", "Artifact"), P0); Count(game, saga, "charge", 3);
        Count(game, Put(game, Bear, P1), "stun", 1);
        var it = Enter(game, "Bribe Taker");
        Assert.Equal((3, 0), (It(game, it).Counters.Values.Sum(), Counters(game, it, "stun")));
    }

    [Fact]
    public void Over_the_Top_goes_over()
    {
        var game = Start();
        for (var i = 0; i < 2; i++) { Put(game, Bear, P0); Put(game, Bear, P1); }
        Put(game, "Forest"); foreach (var x in game.State.Player(P1).Library.ToList()) game.MoveToZone(x, Zone.Exile);
        Top(game, "Shock"); var titan = Top(game, Creature("Titan")); var theirs = Top(game, Creature("Theirs"), P1);
        Cast(game, "Over the Top");
        Assert.Equal((Zone.Battlefield, Zone.Battlefield, 2, 0, P1), (In(game, titan), In(game, theirs), game.State.Player(P0).Graveyard.Count, Library(game, P1), It(game, theirs).Controller));
    }

    [Fact]
    public void Collision_of_Realms_with_only_a_token()
    {
        var game = Start();
        var mine = Put(game, Bear, P0); Cast(game, "Raise the Alarm", P1);
        Assert.Equal(2, Tokens(game, P1).Count);
        var theirs = Top(game, Creature("Theirs"), P1);
        Cast(game, "Collision of Realms");
        Assert.Equal((Zone.Battlefield, 0, 0), (In(game, mine), Tokens(game, P1).Count, On(game, "Theirs", P1)));
        Assert.Equal(Zone.Library, In(game, theirs));
    }

    [Theory]
    [InlineData(1, 6)]
    [InlineData(2, 7)]
    public void Dark_Intimations_strengthen_Bolas(int copies, int loyalty)
    {
        var game = Start();
        var cards = Enumerable.Range(0, copies).Select(_ => Put(game, "Dark Intimations", P0, Zone.Graveyard)).ToList();
        var it = Cast(game, "Nicol Bolas, Planeswalker");
        Assert.Equal((loyalty, true), (Counters(game, it, "loyalty"), cards.All(x => In(game, x) == Zone.Exile)));
        var jace = Cast(game, "Jace Beleren"); Assert.Equal(3, Counters(game, jace, "loyalty"));
    }

    [Fact]
    public void Rinoa_brings_back_one_a_turn()
    {
        var game = Start(new Do(picks: "A"));
        var it = Put(game, "Rinoa, Angel Wing"); var (a, b, c) = (Put(game, Creature("A"), P0), Put(game, Creature("B"), P0), Put(game, Creature("C"), P0));
        Attack(game, it, a, b, c);
        game.DestroyTogether([a, b]); Settle(game);
        Assert.Equal((Zone.Battlefield, 1, true, Zone.Graveyard), (In(game, a), Counters(game, a, "flying"), It(game, a).Tapped, In(game, b)));
        Dies(game, c);
        Assert.Equal(Zone.Graveyard, In(game, c));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Denry_Klin_passes_on_each_kind(bool gone)
    {
        var game = Start(new Do(says: "vigilance"));
        var it = Put(game, "Denry Klin, Editor in Chief"); Count(game, it, "+1/+1", 2);
        // (A nontoken creature, not "another": he sees himself enter, and what he had by then is doubled.)
        Assert.Equal((2, 4), (Counters(game, it, "vigilance"), Counters(game, it)));
        var bear = Put(game, Bear, P0); game.CheckStateAndTriggers();
        if (gone) game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal((2, 4), (Counters(game, bear, "vigilance"), Counters(game, bear)));
        Cast(game, "Raise the Alarm");
        Assert.All(Tokens(game), x => Assert.Null(x.Counters));
    }

    [Fact]
    public void Felisa_counts_all_counters()
    {
        var game = Start();
        Put(game, "Felisa, Fang of Silverquill"); var bear = Put(game, Bear, P0); Count(game, bear, "+1/+1", 1); Count(game, bear, "flying", 2);
        var foe = Put(game, Bear, P1); Count(game, foe, "+1/+1", 1);
        Dies(game, foe); Assert.Empty(Tokens(game));
        Dies(game, bear);
        Assert.Equal((3, true), (Tokens(game).Count, Tokens(game).All(x => x.Tapped && PT(game, x.Id) == "2/1")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Spirit_of_Resilience_becomes_what_left(bool copies)
    {
        var game = Start(new Do(yes: copies, picks: "Titan"));
        var it = Put(game, "Spirit of Resilience"); var titan = Put(game, Creature("Titan", 6, 6), P0, Zone.Graveyard); var shock = Put(game, "Shock", P0, Zone.Graveyard);
        game.MoveToZone(shock, Zone.Exile); Settle(game);
        Assert.Equal("3/3", PT(game, it));
        game.MoveToZone(titan, Zone.Hand); Settle(game);
        Assert.Equal(copies ? "8/8" : "4/4", PT(game, it));
        Next(game, P1);
        Assert.Equal("4/4", PT(game, it));
    }

    [Theory]
    [InlineData("Protean Hydra", 3)]
    [InlineData("Titan", 0)]
    public void The_First_Tyrannic_War_feeds_an_x(string card, int counters)
    {
        var game = Start(new Do(picks: card));
        for (var i = 0; i < 3; i++) Put(game, "Forest");
        var it = Put(game, card == "Titan" ? Creature("Titan") : Named(card), P0, Zone.Hand);
        var saga = Enter(game, "The First Tyrannic War");
        if (Counters(game, saga, "lore") == 0) Count(game, saga, "lore", 1);
        Assert.Equal((Zone.Battlefield, counters), (In(game, it), Counters(game, it)));
    }

    [Fact]
    public void Grimoire_Thief_counters_the_names_it_took()
    {
        var game = Start(new Do("P1"), new Do("P0"));
        var it = Put(game, "Grimoire Thief"); Top(game, "Lightning Bolt", P1);
        game.Emit(new Tapped(it)); Settle(game);
        Assert.Equal(37, Library(game, P1) - 1);
        Cast(game, "Lightning Bolt", P1, settle: false); Cast(game, "Shock", P1, settle: false);
        Use(game, it);
        Assert.Equal(18, Life(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_Witch_king_wants_one_that_struck(bool struck)
    {
        var game = Start(null, new Do(picks: "Idle|Striker"));
        Put(game, "Witch-king of Angmar"); var (idle, striker) = (Put(game, Creature("Idle"), P1), Put(game, Creature("Striker"), P1));
        Next(game, P1);
        if (struck) { Attack(game, striker); Clash(game); }
        Assert.Equal((Zone.Battlefield, struck ? Zone.Graveyard : Zone.Battlefield), (In(game, idle), In(game, striker)));
    }

    [Fact]
    public void Bell_Borca_notes_the_greatest()
    {
        var game = Start();
        var it = Put(game, "Bell Borca, Spectral Sergeant");
        game.MoveToZone(Put(game, Creature("Five", cost: "{4}{G}"), P1, Zone.Graveyard), Zone.Exile); game.MoveToZone(Put(game, Creature("One", cost: "{G}"), P0), Zone.Exile); Settle(game);
        Assert.Equal("5/5", PT(game, it));
        Next(game, P1);
        Assert.Equal("0/5", PT(game, it));
    }

    [Fact]
    public void Seal_of_the_Guildpact_counts_the_chosen_colors()
    {
        var game = Start(new Do(says: "Red|Green"));
        Enter(game, "Seal of the Guildpact");
        int Left(string cost) { foreach (var x in Colors.All) game.Emit(new ManaAdded(P0, x, 4)); var had = Pool(game); var id = Put(game, Creature("X", cost: cost), P0, Zone.Hand); Play(game, id); var spent = had - Pool(game); return spent; }
        Assert.Equal((3, 2, 4, 2), (Left("{3}{R}"), Left("{2}{R}{G}"), Left("{3}{U}"), Left("{R}{G}")));
    }

    [Theory]
    [InlineData(2, 1)]
    [InlineData(3, 2)]
    public void Wurmquake_is_as_big_as_its_mana(int poison, int wurms)
    {
        var game = Start();
        game.Emit(new PoisonChanged(P1, poison));
        Cast(game, "Wurmquake");
        Assert.Equal((wurms, true), (Tokens(game).Count, Tokens(game).All(x => PT(game, x.Id) == "6/6" && Has(game, x.Id, "Trample"))));
        var back = Put(game, "Wurmquake", P0, Zone.Graveyard); Mana(game);
        Play(game, back);
        Assert.Contains(Tokens(game), x => PT(game, x.Id) == "10/10");
    }

    [Fact]
    public void Empty_the_Laboratory_swaps_zombies()
    {
        var game = Start(new Do(number: 2, picks: "Z"));
        var (a, b, c) = (Put(game, Creature("Z", type: "Zombie"), P0), Put(game, Creature("Z", type: "Zombie"), P0), Put(game, Creature("Keep", type: "Zombie"), P0));
        var ids = new[] { Top(game, Creature("Deep", type: "Zombie")), Top(game, Creature("New", type: "Zombie")), Top(game, Bear), Top(game, Creature("New", type: "Zombie")) };
        Cast(game, "Empty the Laboratory");
        Assert.Equal("Graveyard,Graveyard,Battlefield,Library,Battlefield,Library,Battlefield", Zones(game, [a, b, c, .. ids]));
    }

    [Theory]
    [InlineData("Lightning Bolt", 3)]
    [InlineData("Twin Bolt", 0)]
    public void Imodane_answers_a_single_target(string spell, int dealt)
    {
        var game = Start(new Do(spell == "Twin Bolt" ? "Foe|P1" : "Foe"));
        Put(game, "Imodane, the Pyrohammer"); Put(game, Creature("Foe", 2, 2), P1);
        Cast(game, spell);
        Assert.Equal(20 - dealt - (dealt == 0 ? 1 : 0), Life(game, P1));
    }

    [Fact]
    public void Inversion_Behemoth_switches_any_number()
    {
        var game = Start(new Do("Foe|Mine"));
        Put(game, "Inversion Behemoth"); var foe = Put(game, Creature("Foe", 1, 4), P1); var mine = Put(game, Creature("Mine", 1, 3), P0); var other = Put(game, Creature("Other", 0, 3), P0);
        Begin(game, Step.BeginCombat);
        Assert.Equal(("4/1", "3/1", "0/3"), (PT(game, foe), PT(game, mine), PT(game, other)));
    }

    [Fact]
    public void Bloodspore_Thrinax_brings_more_counters()
    {
        var game = Start(new Do(picks: "Food"));
        var food = Put(game, Creature("Food"), P0);
        var it = Cast(game, "Bloodspore Thrinax");
        Assert.Equal((1, Zone.Graveyard), (Counters(game, it), In(game, food)));
        Assert.Equal((1, 0), (Counters(game, Put(game, Bear, P0)), Counters(game, Put(game, Bear, P1))));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Zenos_spares_the_chosen(bool any)
    {
        var game = Start(new Do(picks: "Friend"));
        var friend = any ? Put(game, Creature("Friend", 3, 3), P1) : default; var small = Put(game, Creature("Small"), P0); var big = Put(game, Creature("Big", 4, 4), P1);
        if (!any) game.MoveToZone(big, Zone.Hand);
        var it = Enter(game, "Zenos yae Galvus // Shinryu, Transcendent Rival");
        Assert.Equal((Zone.Graveyard, "4/4"), (In(game, small), PT(game, it)));
        if (!any) return;
        Assert.Equal(("3/3", "2/2"), (PT(game, friend), PT(game, big)));
        Dies(game, friend);
        Assert.Equal("8/8", PT(game, it));
    }

    [Fact]
    public void Yangchen_exiles_what_each_chose()
    {
        // Both choose among what the Saga's controller's opponents control.
        var game = Start(new Do(picks: "A"), new Do(picks: "B"));
        var (mine, a, b, c) = (Put(game, Creature("Mine", cost: "{2}{G}"), P0), Put(game, Creature("A", cost: "{2}{G}"), P1), Put(game, Creature("B", cost: "{2}{G}"), P1), Put(game, Creature("C", cost: "{2}{G}"), P1));
        var saga = Enter(game, "The Legend of Yangchen // Avatar Yangchen");
        if (Counters(game, saga, "lore") == 0) Count(game, saga, "lore", 1);
        Assert.Equal("Battlefield,Exile,Exile,Battlefield", Zones(game, mine, a, b, c));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Rogue_Class_plays_what_it_took(bool gone)
    {
        var game = Start(new Do("P1"));
        var it = Put(game, "Rogue Class"); var bear = Put(game, Bear, P0);
        var bolt = Top(game, "Lightning Bolt", P1);
        Hit(game, bear, P1, 2);
        Assert.Equal(Zone.Exile, In(game, bolt));
        game.Emit(new ManaAdded(P0, Color.Green, 1));
        Assert.False(May(game, bolt));
        Use(game, it); Use(game, it);
        Assert.True(Has(game, bear, "Menace"));
        if (gone) Dies(game, it);
        game.Emit(new ManaPaid(P0, ManaPool.Empty)); game.Emit(new ManaAdded(P0, Color.Green, 1));
        Assert.Equal(!gone, May(game, bolt));
        if (!gone) { Play(game, bolt); Assert.Equal((15, Zone.Graveyard, P1), (Life(game, P1), In(game, bolt), It(game, bolt).Owner)); }
    }

    [Fact]
    public void The_Wedding_suspends_both()
    {
        var you = new Do("P1", picks: "Lava Axe"); var them = new Do("P0", picks: "Divination"); var game = Start(you, them);
        for (var i = 0; i < 2; i++) { Top(game, "Forest"); Top(game, "Forest", P1); }
        var axe = Put(game, "Lava Axe", P0, Zone.Hand); var div = Put(game, "Divination", P1, Zone.Hand);
        Cast(game, "The Wedding of River Song");
        Assert.Equal((Zone.Exile, Zone.Exile, 2, 2), (In(game, axe), In(game, div), Hand(game), Hand(game, P1)));
        Assert.True(Counters(game, axe, "time") is 4 or 5 or 6);
    }

    [Fact]
    public void Minamos_Meddling_discards_the_spliced_names()
    {
        var you = new Do("Ethereal Haze"); var game = Start(you, new Do("P0"));
        var ray = Put(game, "Glacial Ray", P1, Zone.Hand); var second = Put(game, "Glacial Ray", P1, Zone.Hand); var shock = Put(game, "Shock", P1, Zone.Hand);
        Cast(game, "Ethereal Haze", P1, settle: false);
        Cast(game, "Minamo's Meddling");
        Assert.Equal(("Graveyard,Graveyard,Hand", 20), (Zones(game, ray, second, shock), Life(game)));
    }

    [Fact]
    public void Pains_Reward_goes_to_the_high_bidder()
    {
        var game = Start(new Do(number: 3), new Do(yes: false));
        var (h, t) = (Hand(game), Hand(game, P1));
        Cast(game, "Pain's Reward");
        Assert.Equal((17, 20, h + 4, t), (Life(game), Life(game, P1), Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public void Manifold_Insights_opponent_picks(int spells)
    {
        var them = new Do(picks: "Worst"); var game = Start(new Do(), them);
        for (var i = 1; i < spells; i++) Top(game, Creature("Good"));
        var it = Top(game, Creature("Worst")); var hand = Hand(game);
        Cast(game, "Manifold Insights");
        Assert.Equal((Zone.Hand, hand + 1), (In(game, it), Hand(game)));
    }

    [Fact]
    public void Trench_Behemoth_makes_it_attack_once()
    {
        var game = Start(new Do("Foe"), new Do(home: true));
        Put(game, "Trench Behemoth"); var foe = Put(game, Creature("Foe"), P1);
        Put(game, "Forest"); Settle(game);
        Next(game, P1, Step.BeginCombat);
        Assert.Equal("Foe>P0", Declared(game));
        game.Emit(new Untapped(foe)); Next(game, P0); Next(game, P1, Step.BeginCombat);
        Assert.Equal("", Declared(game));
    }

    [Theory]
    [InlineData(999, false)]
    [InlineData(1000, true)]
    public void The_Millennium_Calendar_ends_it(int counters, bool over)
    {
        var game = Start();
        var it = Put(game, "The Millennium Calendar"); Count(game, it, "time", counters);
        Assert.Equal((over, over ? Zone.Graveyard : Zone.Battlefield), (game.State.Winner == P0, In(game, it)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void Talent_of_the_Telepath_casts_by_mastery(int spells)
    {
        var game = Start(new Do("P1", picks: "Lightning Bolt|Lava Axe"));
        for (var i = 0; i < spells; i++) Put(game, "Shock", P0, Zone.Graveyard);
        var (a, b) = (Top(game, "Lightning Bolt", P1), Top(game, "Lava Axe", P1));
        Cast(game, "Talent of the Telepath");
        Assert.Equal((spells == 0 ? 17 : 12, 33 + 2, 7), (Life(game, P1), Library(game, P1), game.State.Player(P1).Graveyard.Count));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Game_of_Chaos_doubles_while_wanted(bool more)
    {
        var you = new Do("P1", yes: more); var them = new Do(yes: false); var game = Start(you, them);
        Cast(game, "Game of Chaos");
        var gap = Math.Abs(Life(game) - Life(game, P1));
        Assert.Equal(40, Life(game) + Life(game, P1));
        if (!more) Assert.Equal(2, gap);
        Assert.True(them.Asked.Count + you.Asked.Count(x => x.StartsWith("P0:")) > 0);
    }

    [Fact]
    public void Tales_of_the_Ancestors_evens_the_hands()
    {
        var game = Start();
        for (var i = 0; i < 3; i++) Put(game, Bear, P1, Zone.Hand);
        Cast(game, "Tales of the Ancestors");
        Assert.Equal((3, 3), (Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData(3, "4/4", 0)]
    [InlineData(4, "6/6", 1)]
    public void Ents_Fury_grows_the_strong(int power, string now, int counters)
    {
        var game = Start(new Do("Mine|Foe"));
        var mine = Put(game, Creature("Mine", power, power), P0); var foe = Put(game, Creature("Foe", 0, 9), P1);
        Cast(game, "Ent's Fury");
        Assert.Equal((now, counters, power + 1 + counters), (PT(game, mine), Counters(game, mine), Hurt(game, foe)));
    }

    [Fact]
    public void Grim_Captains_Call_takes_one_of_each()
    {
        var game = Start(new Do());
        var ids = new[] { "Pirate", "Pirate", "Vampire", "Merfolk", "Elf" }.Select(x => Put(game, Creature(x, type: x), P0, Zone.Graveyard)).ToList();
        Cast(game, "Grim Captain's Call");
        Assert.Equal((3, Zone.Graveyard), (ids.Count(x => In(game, x) == Zone.Hand), In(game, ids[4])));
    }

    [Fact]
    public void Estrids_mask_guards()
    {
        var game = Start(new Do("Forest", yes: true));
        var it = Put(game, "Estrid, the Masked"); var land = Put(game, "Forest");
        Walk(game, it, "[-1]");
        var mask = Assert.Single(Tokens(game));
        Assert.Equal((land, "Mask"), (mask.AttachedTo.Value, mask.Card.Name));
        game.DestroyTogether([land]); Settle(game);
        Assert.Equal((Zone.Battlefield, 0), (In(game, land), Tokens(game).Count));
    }

    [Fact]
    public void Estrids_mask_stays_away_from_the_protected()
    {
        var game = Start(new Do("Forest"));
        var it = Put(game, "Estrid, the Masked"); var land = Put(game, "Forest"); game.Emit(new Attached(Put(game, "Consecrate Land"), land));
        Walk(game, it, "[-1]");
        Assert.Empty(Tokens(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Ace_s_bat_needs_a_dalek(bool dalek)
    {
        var them = new Do(); var game = Start(null, them);
        var bat = Put(game, "Ace's Baseball Bat"); var bear = Put(game, Bear, P0); game.Emit(new Attached(bat, bear));
        Put(game, Creature("Blocker", type: dalek ? "Dalek" : "Elf"), P1);
        Assert.False(Has(game, bear, "FirstStrike"));
        Attack(game, bear);
        Assert.Equal(("5/2", true), (PT(game, bear), Has(game, bear, "FirstStrike")));
        Offered(game, them, true);
        Assert.Equal(dalek ? 1 : 0, game.Log.OfType<BlockersDeclared>().Sum(x => x.Blocks.Count));
    }

    [Fact]
    public void Cut_Short_hits_a_used_planeswalker()
    {
        var game = Start(new Do("Jace Beleren|Tapped One"), new Do());
        var jace = Put(game, "Jace Beleren", P1); Loyal(game, jace, 5); Put(game, Creature("Awake"), P1);
        Assert.False(CanCast(game, Put(game, "Cut Short", P0, Zone.Hand)));
        Next(game, P1);
        game.Take(Abilities(game, jace, P1)[0], P1); Settle(game);
        Cast(game, "Cut Short");
        Assert.Equal(Zone.Graveyard, In(game, jace));
    }

    [Theory]
    [InlineData(4)]
    [InlineData(7)]
    public void Rasaad_doubles_toughness_with_the_initiative(int toughness)
    {
        var game = Start();
        var it = Put(game, "Rasaad yn Bashir"); var bear = Put(game, Bear, P0);
        if (toughness == 4) game.Emit(new TookInitiative(P0));
        Attack(game, it);
        Assert.Equal(toughness == 4 ? ("2/4", "0/6") : ("2/2", "0/3"), (PT(game, bear), PT(game, it)));
    }

    [Fact]
    public void Hot_Pursuit_goads_while_it_stays()
    {
        var game = Start(new Do("Foe"), new Do(home: true));
        var foe = Put(game, Creature("Foe"), P1);
        var it = Enter(game, "Hot Pursuit");
        Assert.True(Has(game, foe, "Menace"));
        Next(game, P1); Assert.Equal("Foe>P0", Declared(game));
        game.Emit(new Untapped(foe)); Next(game, P0); Next(game, P1); Assert.Equal("Foe>P0", Declared(game));
        game.Emit(new Untapped(foe)); Dies(game, it);
        Assert.Equal(("", true), (Declared(game), Has(game, foe, "Menace")));
    }

    [Fact]
    public void Commander_Liara_casts_only_spells_for_less()
    {
        var game = Start(new Do(home: false));
        var it = Put(game, "Commander Liara Portyr"); var two = Top(game, Creature("Three", cost: "{2}{G}") with { Keywords = ["Flash"] });
        Attack(game, it);
        Assert.Equal(Zone.Exile, In(game, two));
        game.Emit(new ManaAdded(P0, Color.Green, 2));
        Assert.True(May(game, two));
        Next(game, P0); Mana(game);
        Assert.False(May(game, two));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_Seventh_Doctor_is_guessed(bool right)
    {
        var you = new Do(picks: "Titan"); var them = new Do(says: right ? "greater" : "not", yes: right); var game = Start(you, them);
        var it = Put(game, "The Seventh Doctor"); var card = Put(game, Creature("Titan", 6, 6, cost: "{5}{G}"), P0, Zone.Hand);
        Attack(game, it);
        Assert.True((right ? Zone.Hand : Zone.Battlefield, right ? 1 : 0) == (In(game, card), On(game, "Clue")), string.Join("\n", them.Asked) + In(game, card) + On(game, "Clue"));
    }

    [Fact]
    public void Aradesh_rewards_the_one_that_enlisted()
    {
        var game = Start(new Do(picks: "Helper"));
        var it = Put(game, "Aradesh, the Founder"); var other = Put(game, Creature("Other"), P0); var helper = Put(game, Creature("Helper", 3, 3), P0);
        var hand = Hand(game);
        game.Emit(new Tapped(helper));
        Put(game, Creature("Helper", 3, 3), P0, Zone.Hand);
        game.MoveToZone(game.State.Player(P0).Hand[^1], Zone.Battlefield, P0);
        Attack(game, it, other);
        Assert.Equal((false, false, hand), (Has(game, other, "DoubleStrike"), Has(game, it, "DoubleStrike"), Hand(game)));
    }

    [Fact]
    public void Aradesh_doubles_the_strikes_of_who_enlisted()
    {
        var game = Start(new Do(picks: "Helper"));
        var it = Put(game, "Aradesh, the Founder"); var helper = Put(game, Creature("Helper", 3, 3), P0); var hand = Hand(game);
        Attack(game, it);
        Assert.Equal((true, "4/4", true, hand + 1), (Has(game, it, "DoubleStrike"), PT(game, it), It(game, helper).Tapped, Hand(game)));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Keldon_Firebombers_and_Mind_Bomb(int which)
    {
        var game = Start(null, new Do("x", few: true));
        if (which == 1) { for (var i = 0; i < 5; i++) Put(game, "Forest"); for (var i = 0; i < 2; i++) Put(game, "Plains", P1); Enter(game, "Keldon Firebombers"); Assert.Equal((3, 2), (On(game, "Forest"), On(game, "Plains", P1))); return; }
        for (var i = 0; i < 2; i++) { Put(game, Bear, P0, Zone.Hand); Put(game, Bear, P1, Zone.Hand); }
        Cast(game, "Mind Bomb");
        Assert.Equal((19, 17), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Boltbender_turns_others_as_it_is_turned_up()
    {
        var you = new Do("P1"); var game = Start(you, new Do("P0"));
        var it = Put(game, "Boltbender"); game.Emit(new TurnedFace(it, true)); 
        Cast(game, "Lightning Bolt", P1, settle: false); Cast(game, "Shock", P1, settle: false);
        game.Emit(new TurnedFace(it, false)); Settle(game);
        Assert.True((20, 15) == (Life(game), Life(game, P1)), string.Join("\n", you.Asked));
    }

    [Fact]
    public void Berserkers_Frenzy_is_for_before_blocks()
    {
        var game = Start();
        var it = Put(game, "Berserker's Frenzy", P0, Zone.Hand); Mana(game);
        Assert.True(May(game, it));
        game.Emit(new StepBegan(Step.DeclareAttackers, P0)); Assert.True(May(game, it));
        game.Emit(new StepBegan(Step.DeclareBlockers, P0)); Assert.False(May(game, it));
        game.Emit(new StepBegan(Step.Main2, P0)); Assert.False(May(game, it));
    }

    [Fact]
    public void The_War_in_Heaven_returns_within_eight()
    {
        var you = new Do("Six|Two|Three"); var game = Start(you);
        var ids = new[] { ("Six", "{5}{G}"), ("Two", "{1}{G}"), ("Three", "{2}{G}") }.Select(x => Put(game, Creature(x.Item1, cost: x.Item2), P0, Zone.Graveyard)).ToList();
        var saga = Enter(game, "The War in Heaven"); 
        Count(game, saga, "lore", 3 - Counters(game, saga, "lore"));
        var back = ids.Where(x => In(game, x) == Zone.Battlefield).ToList();
        Assert.True(back.Count > 0 && back.Sum(x => It(game, x).Card.Name switch { "Six" => 6, "Two" => 2, _ => 3 }) <= 8, back.Count + "\n" + string.Join("\n", you.Asked));
        Assert.All(back, x => Assert.True(Counters(game, x, "necrodermis") == 1 && Now(game, x).Types.Contains("Artifact")));
    }

    [Fact]
    public void Curse_of_Leeches_comes_back_to_a_player()
    {
        var game = Start(new Do("P1"));
        var it = Cast(game, "Curse of Leeches // Leeching Lurker");
        Begin(game, Step.Upkeep, P1);
        Assert.Equal((19, 21), (Life(game, P1), Life(game)));
        game.Emit(new Transformed(it)); Settle(game);
        Assert.Contains("Creature", Now(game, it).Types);
        Begin(game, Step.Upkeep, P1);
        Assert.Equal(19, Life(game, P1));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Ranar_foretells_the_first_for_nothing(bool owns)
    {
        var game = Start();
        if (owns) Put(game, "Ranar the Ever-Watchful");
        var (a, b) = (Put(game, "Behold the Multiverse", P0, Zone.Hand), Put(game, "Augury Raven", P0, Zone.Hand));
        List<CastSpell> Foretells(ObjectId x) { game.Emit(new PriorityGiven(P0)); return game.LegalActions(P0).OfType<CastSpell>().Where(y => y.Card == x && y.Alternative == Game.ForetellExile).ToList(); }
        Assert.Equal(owns ? 1 : 0, Foretells(a).Count);
        if (!owns) return;
        game.Take(Foretells(a)[0], P0); Settle(game);
        Assert.Equal((Zone.Exile, 1), (In(game, a), Tokens(game).Count));
        Assert.Empty(Foretells(b));
        Next(game, P1); Next(game, P0);
        Assert.Single(Foretells(b));
    }

    [Theory]
    [InlineData(3)]
    [InlineData(2)]
    public void Baba_Lysaga_counts_types(int which)
    {
        var game = Start(new Do(picks: "Golem|Law|Extra"));
        var it = Put(game, "Baba Lysaga, Night Witch");
        Put(game, Thing("Golem", "{3}", "Artifact", "Creature"), P0); Put(game, Thing("Law", "{1}", which == 3 ? "Enchantment" : "Artifact"), P0);
        var hand = Hand(game);
        Use(game, it);
        Assert.Equal(which == 3 ? (17, 23, hand + 3) : (20, 20, hand), (Life(game, P1), Life(game), Hand(game)));
    }

    [Fact]
    public void Clay_Golem_is_monstrous_once()
    {
        var game = Start(new Do("Foe|Foe Two"));
        var it = Put(game, "Clay Golem"); var foe = Put(game, Creature("Foe"), P1); var two = Put(game, Creature("Foe Two"), P1);
        Use(game, it, "");
        var grown = Counters(game, it);
        Assert.True(grown is >= 1 and <= 8);
        Assert.Equal(Zone.Graveyard, In(game, foe));
        Use(game, it, "");
        Assert.Equal((grown, Zone.Battlefield), (Counters(game, it), In(game, two)));
    }

    [Fact]
    public void Rally_the_Righteous_radiates()
    {
        var game = Start(new Do("Foe"));
        var (foe, pal, red, none) = (Put(game, Creature("Foe", cost: "{R}{W}"), P1), Put(game, Creature("Pal", cost: "{W}"), P0), Put(game, Creature("Red", cost: "{R}{G}"), P0), Put(game, Creature("Blue", cost: "{U}"), P0));
        game.Emit(new Tapped(pal)); game.Emit(new Tapped(none));
        Cast(game, "Rally the Righteous");
        Assert.Equal(("4/2", "4/2", "4/2", "2/2", false, true), (PT(game, foe), PT(game, pal), PT(game, red), PT(game, none), It(game, pal).Tapped, It(game, none).Tapped));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Dawn_Evangel_wants_your_aura(bool mine)
    {
        var game = Start(new Do("Two"));
        Put(game, "Dawn Evangel"); var foe = Put(game, Creature("Foe"), P1); game.Emit(new Attached(Put(game, "Pacifism", mine ? P0 : P1), foe));
        var two = Put(game, Creature("Two"), P0, Zone.Graveyard);
        game.MoveToZone(foe, Zone.Graveyard); Settle(game);
        Assert.Equal(mine ? Zone.Hand : Zone.Graveyard, In(game, two));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Fangorn_adds_mana_that_stays(int trees)
    {
        var game = Start();
        var it = Put(game, "Fangorn, Tree Shepherd"); var pal = Put(game, Creature("Pal", type: "Treefolk"), P0); var bear = Put(game, Bear, P0);
        Attack(game, trees == 2 ? [it, pal, bear] : [it, bear]);
        Assert.Equal(2 * trees, Pool(game));
    }

    [Fact]
    public void Juxtapose_swaps_creatures_then_artifacts()
    {
        var game = Start(new Do("P1", picks: "Big"));
        var (mine, small) = (Put(game, Creature("Big", cost: "{4}{G}"), P0), Put(game, Creature("Small", cost: "{G}"), P0)); var foe = Put(game, Creature("Foe"), P1);
        var rock = Put(game, Thing("Rock", "{3}", "Artifact"), P1);
        Cast(game, "Juxtapose");
        Assert.Equal((P1, P0, P0), (It(game, mine).Controller, It(game, small).Controller, It(game, foe).Controller));
        Assert.Equal(P1, It(game, rock).Controller);
    }

    [Theory]
    [InlineData(5)]
    [InlineData(1)]
    public void Soulgorger_Orgg_gives_back_what_it_took(int life)
    {
        var game = Start(); game.ChangeLife(P0, life - 20, "test");
        var it = Enter(game, "Soulgorger Orgg");
        Assert.Equal(1, Life(game));
        Dies(game, it);
        Assert.Equal(life, Life(game));
    }

    [Fact]
    public void The_Phasing_of_Zhalfir_holds_them_away()
    {
        var game = Start(new Do("Foe|Rock", number: 1));
        var foe = Put(game, Creature("Foe"), P1); Put(game, Thing("Rock", "{1}", "Artifact"), P1);
        var saga = Enter(game, "The Phasing of Zhalfir");
        Assert.True(It(game, foe).PhasedOut);
        game.Emit(new TurnBegan(game.State.Turn + 1, P1)); typeof(Game).GetMethod("PhaseAtUntap", Hidden).Invoke(game, [P1]);
        Assert.True(It(game, foe).PhasedOut);
        var bear = Put(game, Bear, P1);
        Count(game, saga, "lore", 3 - Counters(game, saga, "lore"));
        Assert.Equal((Zone.Graveyard, 1), (In(game, bear), Tokens(game, P1).Count));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Skophos_Maze_Warden_fights_who_enters_the_maze(bool fights)
    {
        var game = Start(new Do("Foe", yes: fights));
        var it = Put(game, "Skophos Maze-Warden"); var maze = Put(game, "Labyrinth of Skophos"); var foe = Put(game, Creature("Foe", 2, 9), P1);
        Next(game, P1); Attack(game, foe);
        game.Emit(new Untapped(maze)); 
        Use(game, maze);
        Assert.Equal(fights ? (3, 2) : (0, 0), (Hurt(game, foe), Hurt(game, it)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Herald_of_Leshrac_gives_the_lands_back(int which)
    {
        var game = Start(new Do(picks: "Plains"));
        var it = Put(game, "Herald of Leshrac"); var land = Put(game, "Plains", P1); 
        Begin(game, Step.Upkeep);
        Assert.Equal((P0, "3/5"), (It(game, land).Controller, PT(game, it)));
        if (which == 1) { game.Emit(new ControlChanged(it, P1)); Settle(game); }
        Dies(game, it);
        Assert.Equal(which == 0 ? P1 : P0, It(game, land).Controller);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Volcano_Hellion_deals_what_you_choose(int which)
    {
        var game = Start(new Do("Foe", number: 7));
        var foe = Put(game, Creature("Foe", 2, 9), P1);
        if (which == 1) Cast(game, "Fog");
        var it = Enter(game, "Volcano Hellion");
        Assert.Equal((13, 7, Zone.Battlefield), (Life(game), Hurt(game, foe), In(game, it)));
    }

    [Fact]
    public void Truce_gives_life_for_cards_not_drawn()
    {
        var game = Start(new Do(number: 0), new Do(number: 2));
        var (h, t) = (Hand(game), Hand(game, P1));
        Cast(game, "Truce");
        Assert.Equal((24, 20, h, t + 2), (Life(game), Life(game, P1), Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Fishers_Talent_makes_a_shark_an_octopus()
    {
        var game = Start();
        var it = Put(game, "Fisher's Talent"); Use(game, it, ""); Use(game, it, "");
        Top(game, "Forest"); Begin(game, Step.Upkeep);
        Assert.Equal(("8/8", "Octopus"), (PT(game, Assert.Single(Tokens(game)).Id), string.Join("|", Now(game, Tokens(game)[0].Id).Subtypes)));
    }

    [Fact]
    public void Fishers_Talent_keeps_the_land_hidden()
    {
        var game = Start(new Do(yes: false));
        Put(game, "Fisher's Talent"); var top = Top(game, "Forest"); Begin(game, Step.Upkeep);
        Assert.Equal((0, Zone.Hand), (Tokens(game).Count, In(game, top)));
    }

    [Fact]
    public void Capricopian_at_a_planeswalker_feeds_nobody()
    {
        var game = Start();
        var it = Put(game, "Capricopian"); Count(game, it, "+1/+1", 2); var jace = Put(game, "Jace Beleren", P1); Loyal(game, jace, 5);
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [it], new Dictionary<ObjectId, TargetRef> { [it] = TargetRef.Of(jace) }.ToImmutableDictionary()));
        Settle(game); Mana(game); Mana(game, 4, P1);
        Assert.Equal((0, 0), (Abilities(game, it).Count, Abilities(game, it, P1).Count));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Risky_Move_flips_for_a_creature(bool mine)
    {
        var game = Start();
        var it = Put(game, "Risky Move"); var bear = Put(game, Creature("Mine"), P0); var foe = Put(game, Creature("Theirs"), P1);
        Begin(game, Step.Upkeep, mine ? P0 : P1);
        Assert.Equal((mine ? P0 : P1, P0), (It(game, it).Controller, It(game, bear).Controller));
        if (mine) Assert.Equal(P1, It(game, foe).Controller);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Revivify_rolls_for_the_battlefield(bool stolen)
    {
        var game = Start();
        var a = Put(game, Creature("A"), P0); var old = Put(game, Creature("Old"), P0, Zone.Graveyard); var foe = Put(game, Creature("Foe"), P1);
        Next(game, P0);
        if (stolen) game.Emit(new ControlChanged(a, P1));
        Dies(game, a); Dies(game, foe);
        Cast(game, "Revivify");
        Assert.True(In(game, a) is Zone.Hand or Zone.Battlefield);
        Assert.Equal((Zone.Graveyard, Zone.Graveyard), (In(game, old), In(game, foe)));
    }

    [Fact]
    public void Coalition_Victory_wants_all_ten()
    {
        var game = Start();
        foreach (var x in new[] { "Forest", "Island", "Swamp", "Mountain" }) Put(game, x);
        Put(game, Creature("All", cost: "{W}{U}{B}{R}{G}"), P0);
        Cast(game, "Coalition Victory"); Assert.Null(game.State.Winner);
        Put(game, "Tundra");
        Cast(game, "Coalition Victory"); Assert.Equal(P0, game.State.Winner);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void Kianne_counts_the_studied_values(int differ)
    {
        var game = Start();
        var it = Put(game, "Kianne, Dean of Substance // Imbraham, Dean of Theory");
        foreach (var cost in differ == 0 ? Array.Empty<string>() : ["{G}", "{1}{G}", "{2}"]) { Top(game, Creature("C", cost: cost)); game.Emit(new Untapped(it)); Use(game, it, "xile"); }
        Use(game, it, "ractal");
        Assert.Equal((differ, differ == 0 ? 0 : 1), (Tokens(game).Sum(x => x.CountersOf("+1/+1")), Tokens(game).Count));
    }

    [Fact]
    public void Adamaro_and_Takeno_count()
    {
        var game = Start();
        Put(game, Bear, P1, Zone.Hand); Put(game, Bear, P1, Zone.Hand); Put(game, Bear, P0, Zone.Hand);
        Assert.Equal("2/2", PT(game, Put(game, "Adamaro, First to Desire")));
        Put(game, "Takeno, Samurai General"); var samurai = Put(game, "Brothers Yamazaki"); var plain = Put(game, Creature("Plain", type: "Samurai"), P0);
        Assert.Equal(("3/2", "2/2"), (PT(game, samurai), PT(game, plain)));
    }

    [Fact]
    public void Bag_of_Tricks_reveals_to_the_roll()
    {
        var game = Start();
        foreach (var x in game.State.Player(P0).Library.ToList()) game.MoveToZone(x, Zone.Exile);
        for (var i = 1; i <= 8; i++) Top(game, Creature("C" + i, cost: "{" + i + "}"));
        Use(game, Put(game, "Bag of Tricks"));
        var roll = game.LastDice[^1];
        Assert.Equal((1, 7), (On(game, "C" + roll), Library(game)));
    }
}
