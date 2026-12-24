using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Plays of 105 cards drawn at random from all of them, each at its main point and at one corner. What must happen is taken from the card and the rules.</summary>
public sealed class RandomSampleTests1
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

    static GameObject It(Game game, ObjectId id) => game.State.Object(id);

    /// <summary>Casts a card where it is, with the mana there is.</summary>
    static void CastIt(Game game, ObjectId card, PlayerId? by = null, Func<CastSpell, bool> way = null, bool settle = true)
    {
        game.Emit(new PriorityGiven(by ?? P0));
        game.Take(game.LegalActions(by ?? P0).OfType<CastSpell>().First(x => x.Card == card && (way is null || way(x))), by ?? P0);
        if (settle) Settle(game);
    }

    /// <summary>The ways a card may be cast now, with the mana there is.</summary>
    static List<CastSpell> Ways(Game game, ObjectId card, PlayerId? by = null)
    {
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).OfType<CastSpell>().Where(x => x.Card == card).ToList();
    }

    /// <summary>Just this mana in the pool ("UUG").</summary>
    static void Only(Game game, string mana, PlayerId? who = null)
    {
        game.Emit(new PoolEmptied(who ?? P0));
        foreach (var symbol in mana)
            game.Emit(new ManaAdded(who ?? P0, Colors.All.First(x => ManaCost.Symbol(x) == symbol.ToString()), 1));
    }

    /// <summary>The blocks the defending player declares, with what blocks as it must or may ("Blocker&gt;Attacker,…").</summary>
    static string Blocks(Game game)
    {
        var active = game.State.ActivePlayer;
        game.Emit(new StepBegan(Step.DeclareBlockers, active));
        typeof(Game).GetField("_defender", Hidden).SetValue(game, active == P0 ? P1 : P0);
        typeof(Game).GetMethod("DeclareBlockers", Hidden).Invoke(game, null);
        var made = game.Log.OfType<BlockersDeclared>().LastOrDefault()?.Blocks ?? [];
        return string.Join(",", made.Select(x => $"{game.State.Object(x.Blocker).Card.Name}>{game.State.Object(x.Attacker).Card.Name}").Order());
    }

    static ObjectId Mine(Game game, string name = "Mine", int power = 2, int toughness = 2, string type = "Bear", Zone zone = Zone.Battlefield, string cost = "{1}{G}") => Put(game, Creature(name, power, toughness, type, cost), P0, zone);

    static ObjectId Foe(Game game, string name = "Foe", int power = 2, int toughness = 2, string type = "Bear", Zone zone = Zone.Battlefield, string cost = "{1}{G}") => Put(game, Creature(name, power, toughness, type, cost), P1, zone);

    /// <summary>Another player's creature under this one's control, or the other way round.</summary>
    static void Give(Game game, ObjectId id, PlayerId to) { game.Emit(new ControlChanged(id, to)); game.Emit(new SummoningSicknessCleared(to)); Settle(game); }

    static void Lay(Game game, ObjectId land, PlayerId? by = null)
    {
        game.Emit(new PriorityGiven(by ?? P0));
        game.Take(game.LegalActions(by ?? P0).OfType<PlayLand>().First(x => x.Card == land), by ?? P0);
        Settle(game);
    }

    // 1-35

    [Fact]
    public void Greasefang_keeps_the_Vehicle_until_your_own_end_step()
    {
        var us = new Do("Smuggler's Copter"); var game = Start(us); var fang = Put(game, "Greasefang, Okiba Boss");
        var copter = Put(game, "Smuggler's Copter", zone: Zone.Graveyard); Mine(game, "Lion", zone: Zone.Graveyard); Put(game, "Smuggler's Copter", P1, Zone.Graveyard);
        Begin(game, Step.BeginCombat, P1); Assert.Equal(Zone.Graveyard, In(game, copter));
        Begin(game, Step.BeginCombat);
        Assert.Equal((Zone.Battlefield, true), (In(game, copter), Has(game, copter, "Haste")));
        Assert.EndsWith("]: Smuggler's Copter", us.Asked.Find(x => x.Contains("Copter")));
        Begin(game, Step.End, P1); Assert.Equal(Zone.Battlefield, In(game, copter));
        Dies(game, fang); Begin(game, Step.End); Assert.Equal(Zone.Hand, In(game, copter));
    }

    [Fact]
    public void Greasefang_leaves_a_Vehicle_that_left_and_came_back()
    {
        var game = Start(new Do("Smuggler's Copter")); Put(game, "Greasefang, Okiba Boss"); var copter = Put(game, "Smuggler's Copter", zone: Zone.Graveyard);
        Begin(game, Step.BeginCombat); game.MoveToZone(copter, Zone.Exile); game.MoveToZone(copter, Zone.Battlefield, P0); Begin(game, Step.End);
        Assert.Equal((Zone.Battlefield, false), (In(game, copter), Has(game, copter, "Haste")));
    }

    [Fact]
    public void Tall_as_a_Beanstalk_adds_Giant()
    {
        var game = Start(new Do("Mine")); var it = Mine(game); var aura = Cast(game, "Tall as a Beanstalk");
        Assert.Equal(("5/5", true, true, true), (PT(game, it), Has(game, it, "Reach"), Now(game, it).Subtypes.Contains("Giant"), Now(game, it).Subtypes.Contains("Bear")));
        Dies(game, aura); Assert.Equal(("2/2", false, false), (PT(game, it), Has(game, it, "Reach"), Now(game, it).Subtypes.Contains("Giant")));
    }

    [Fact]
    public void Galewind_Moose_comes_on_their_turn_and_attacks_untapped()
    {
        var game = Start(); Next(game, P1); var it = Cast(game, "Galewind Moose"); Assert.Equal(Zone.Battlefield, In(game, it));
        Next(game, P0); game.Emit(new SummoningSicknessCleared(P0)); Assert.Equal("Galewind Moose>P1", Declared(game)); Assert.False(It(game, it).Tapped);
        var foe = Foe(game); Block(game, (foe, it)); Clash(game); Assert.Equal(16, Life(game, P1));
    }

    [Theory]
    [InlineData(3, "4/3", Zone.Battlefield)]
    [InlineData(0, null, Zone.Graveyard)]
    public void Pterafractyl_enters_with_x_counters(int x, string size, Zone where)
    {
        var game = Start(new Do(number: x)); var it = Cast(game, "Pterafractyl");
        Assert.Equal((where, 22), (In(game, it), Life(game))); if (size is not null) Assert.Equal((size, true), (PT(game, it), Has(game, it, "Flying")));
    }

    [Theory]
    [InlineData("Spirit", "Bear", true)]
    [InlineData("Bear", "Spirit", true)]
    [InlineData("Spirit", "Spirit", false)]
    public void Clash_of_Realities_has_each_side_hit_the_other(string entering, string there, bool hit)
    {
        var (us, them) = (new Do("There"), new Do("There")); var game = Start(us, them); var it = Put(game, Creature("There", 2, 5, there), P0); Put(game, "Clash of Realities"); Settle(game);
        var comes = Put(game, Creature("Comes", 2, 5, entering), P1); Settle(game);
        Assert.Equal(hit ? 3 : 0, Hurt(game, it)); Assert.Equal(0, Hurt(game, comes));
        if (hit) { Assert.NotEmpty(them.Asked); Assert.Empty(us.Asked); Assert.Equal(comes, game.Log.OfType<DamageDealt>().Last().Source); }
    }

    [Fact]
    public void Clash_of_Realities_may_be_declined_and_passes_a_noncreature_by()
    {
        var game = Start(second: new Do(yes: false)); var it = Mine(game, "There", 2, 5, "Spirit"); Put(game, "Clash of Realities"); Settle(game); Foe(game, "Comes"); Settle(game); Assert.Equal(0, Hurt(game, it));
        Put(game, "Sol Ring"); Settle(game); Assert.Equal(0, Hurt(game, it));
    }

    [Fact]
    public void Jadzi_enters_prepared_and_casts_her_spell_once()
    {
        var game = Start(new Do(number: 2)); var old = Mine(game, "Old", 1, 1, "Fractal"); var theirs = Foe(game, "Theirs", 1, 1, "Fractal"); var it = Cast(game, "Jadzi, Steward of Fate // Oracle's Gift");
        Assert.Equal((38, 0, 2), (Library(game), Hand(game), game.P0().Graveyard.Count));
        Mana(game); game.Emit(new PriorityGiven(P0)); var ways = game.LegalActions(P0).OfType<CastSpell>().ToList(); Assert.Single(ways);
        Next(game, P1); Mana(game); game.Emit(new PriorityGiven(P0)); Assert.Empty(game.LegalActions(P0).OfType<CastSpell>()); Next(game, P0); Only(game, "UUUUU");
        game.Emit(new PriorityGiven(P0)); game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(), P0); Settle(game);
        Assert.Equal(("2/2,2/2", "3/3", "1/1", 0), (string.Join(",", Tokens(game).Select(x => PT(game, x.Id))), PT(game, old), PT(game, theirs), Pool(game)));
        Mana(game); game.Emit(new PriorityGiven(P0)); Assert.Empty(game.LegalActions(P0).OfType<CastSpell>());
    }

    [Fact]
    public void Spring_Splasher_shrinks_a_defenders_creature()
    {
        var us = new Do(); var game = Start(us); var it = Put(game, "Spring Splasher"); Mine(game); var foe = Foe(game, "Foe", 4, 4); Attack(game, it);
        Assert.Equal("1/4", PT(game, foe)); Assert.DoesNotContain("Mine", us.Asked[0]); Next(game, P1); Assert.Equal("4/4", PT(game, foe));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Full_Bore_gives_more_to_a_warped_creature(bool warped)
    {
        var game = Start(new Do("Knight Luminary")); var it = Put(game, "Knight Luminary", zone: Zone.Hand); Mana(game); CastIt(game, it, way: x => x.Alternative == (warped ? -12 : -1)); Foe(game);
        Cast(game, "Full Bore"); Assert.Equal(("6/4", warped, warped), (PT(game, it), Has(game, it, "Trample"), Has(game, it, "Haste")));
    }

    [Theory]
    [InlineData(true, Zone.Hand)]
    [InlineData(false, Zone.Battlefield)]
    public void Dispersal_Technician_may_return_anyones_artifact(bool yes, Zone where)
    {
        var us = new Do("Sol Ring", yes: yes); var game = Start(us); var ring = Put(game, "Sol Ring", P1); Foe(game); Cast(game, "Dispersal Technician"); Assert.Equal((where, yes ? 1 : 0), (In(game, ring), Hand(game, P1)));
    }

    [Theory]
    [InlineData("Lightning Bolt", "Mine", true)]
    [InlineData("Lightning Bolt", "P0", false)]
    [InlineData("Prodigal Sorcerer", "Mine", true)]
    [InlineData("Prodigal Sorcerer", "P0", false)]
    [InlineData("Divination", "", false)]
    [InlineData("Raise Dead", "Dead", false)]
    public void Diplomatic_Escort_counters_what_targets_a_creature(string name, string at, bool can)
    {
        var game = Start(second: new Do(at)); var escort = Put(game, "Diplomatic Escort"); var it = Mine(game, "Mine", 1, 1); Mine(game, "Held", zone: Zone.Hand);
        Foe(game, "Dead", zone: Zone.Graveyard); if (name is "Divination" or "Raise Dead") Next(game, P1);
        if (name == "Prodigal Sorcerer") { var tim = Put(game, name, P1); game.Take(Abilities(game, tim, P1)[0], P1); } else Cast(game, name, P1, settle: false);
        Mana(game); Assert.Equal(can ? 1 : 0, Abilities(game, escort).Count); if (!can) return;
        Use(game, escort); Assert.Equal((Zone.Battlefield, 0, true), (In(game, it), Hand(game), It(game, escort).Tapped));
    }

    [Fact]
    public void Electrolyze_is_split_as_you_choose()
    {
        var game = Start(new Do("Foe|P1")); var foe = Foe(game); Cast(game, "Electrolyze"); Assert.Equal((1, 19, 39), (Hurt(game, foe), Life(game, P1), Library(game)));
        game = Start(new Do("Foe|P1")); foe = Foe(game); Cast(game, "Electrolyze", settle: false); game.MoveToZone(foe, Zone.Exile); Settle(game); Assert.Equal((19, 39), (Life(game, P1), Library(game)));
        game = Start(new Do("Foe", few: true)); foe = Foe(game); Cast(game, "Electrolyze"); Assert.Equal((Zone.Graveyard, 20), (In(game, foe), Life(game, P1)));
    }

    [Fact]
    public void Golgari_Brownscale_gains_from_the_graveyard_only()
    {
        var game = Start(new Do("Golgari Brownscale")); var it = Put(game, "Golgari Brownscale", zone: Zone.Library); game.MoveToZone(it, Zone.Hand); Settle(game); Assert.Equal(20, Life(game));
        Dies(game, it); Cast(game, "Raise Dead"); Assert.Equal((Zone.Hand, 22), (In(game, it), Life(game)));
        Dies(game, it); var before = Library(game); game.Draw(P0, 1); Settle(game); Assert.Equal((Zone.Hand, 24, before - 2), (In(game, it), Life(game), Library(game)));
        game = Start(new Do(yes: false)); it = Put(game, "Golgari Brownscale", zone: Zone.Graveyard); game.Draw(P0, 1); Assert.Equal((Zone.Graveyard, 1), (In(game, it), Hand(game)));
        game = Start(); Bare(game, 1); it = Put(game, "Golgari Brownscale", zone: Zone.Graveyard); game.Draw(P0, 1); Assert.Equal((Zone.Graveyard, 1, 0), (In(game, it), Hand(game), Library(game)));
    }

    static void Bare(Game game, int leave, PlayerId? of = null) { foreach (var x in game.State.Player(of ?? P0).Library.Skip(leave).ToList()) game.MoveToZone(x, Zone.Exile); }

    [Fact]
    public void Cynette_makes_Jellyfish_and_lifts_your_fliers()
    {
        var game = Start(); var theirs = Put(game, "Serra Angel", P1); var it = Enter(game, "Cynette, Jelly Drover"); Assert.Equal(("2/2", "2/2", "4/4"), (PT(game, Assert.Single(Tokens(game)).Id), PT(game, it), PT(game, theirs)));
        Dies(game, it); Assert.Equal(["1/1", "1/1"], Tokens(game).Select(x => PT(game, x.Id)));
        Assert.All(Tokens(game), x => Assert.True(Has(game, x.Id, "Flying") && Now(game, x.Id).Colors.SetEquals([Color.Blue]) && Now(game, x.Id).Subtypes.SetEquals(["Jellyfish"])));
    }

    [Fact]
    public void Altanak_draws_for_their_targeting_and_is_discarded_for_a_land()
    {
        var us = new Do("Altanak, the Thrice-Called|Forest"); var game = Start(us, new Do("Altanak, the Thrice-Called")); var it = Put(game, "Altanak, the Thrice-Called"); Cast(game, "Giant Growth"); Assert.Equal(0, Hand(game));
        Cast(game, "Lightning Bolt", P1); Assert.Equal(1, Hand(game)); var tim = Put(game, "Prodigal Sorcerer", P1); Use(game, tim, by: P1); Assert.Equal(2, Hand(game));
        var held = Put(game, "Altanak, the Thrice-Called", zone: Zone.Hand); var land = Put(game, "Forest", zone: Zone.Graveyard); Mine(game, "Dead", zone: Zone.Graveyard); Use(game, held);
        Assert.Equal((Zone.Graveyard, Zone.Battlefield, true), (In(game, held), In(game, land), It(game, land).Tapped)); Assert.DoesNotContain("Dead", us.Asked[^1]); Assert.Empty(Abilities(game, it));
    }

    [Fact]
    public void Mistwalker_is_every_type()
    {
        var game = Start(); var it = Put(game, "Mistwalker"); Use(game, it); Use(game, it); Assert.Equal(("3/2", true, true, true), (PT(game, it), Has(game, it, "Flying"), Now(game, it).IsOfNamedType("Elf"), Now(game, it).IsOfNamedType("Dragon")));
        Next(game, P1); Assert.Equal("1/4", PT(game, it));
    }

    [Theory]
    [InlineData(true, false, true)]
    [InlineData(false, false, false)]
    [InlineData(true, true, false)]
    public void Nim_Deathmantle_returns_a_card_of_yours(bool yes, bool theirs, bool back)
    {
        var game = Start(new Do(yes: yes)); var mantle = Put(game, "Nim Deathmantle"); var it = theirs ? Foe(game, "It") : Mine(game, "It"); if (theirs) Give(game, it, P0); Mana(game); Dies(game, it);
        Assert.Equal(back ? Zone.Battlefield : Zone.Graveyard, In(game, it)); if (!back) return;
        Assert.Equal((it, "4/4", true), (It(game, mantle).AttachedTo.Value, PT(game, it), Has(game, it, "Intimidate"))); Assert.Equal("Black Zombie", string.Join(" ", Now(game, it).Colors.Select(x => x.ToString()).Concat(Now(game, it).Subtypes)));
    }

    [Theory]
    [InlineData(3, false)]
    [InlineData(4, true)]
    public void Bonders_Enclave_asks_for_power_4(int power, bool can)
    {
        var game = Start(); var it = Put(game, "Bonders' Enclave"); Mine(game, power: power); Foe(game, power: 7); Mana(game); var able = Abilities(game, it).Where(x => x.Text.Contains("draw", StringComparison.OrdinalIgnoreCase)).ToList(); Assert.Equal(can, able.Count == 1);
        if (can) { game.Take(able[0], P0); Settle(game); Assert.Equal((1, true), (Hand(game), It(game, it).Tapped)); }
    }

    [Theory]
    [InlineData("Battering Craghorn", true)]
    [InlineData("Gudul Lurker", true)]
    [InlineData("Savannah Lions", false)]
    public void Backslide_turns_a_creature_with_morph_down(string name, bool can)
    {
        var game = Start(new Do(name)); var it = Put(game, name, P1); var card = Put(game, "Backslide", zone: Zone.Hand); Assert.Equal(can, CanCast(game, card)); if (!can) return;
        CastIt(game, card); Assert.Equal((true, "2/2"), (It(game, it).FaceDown, PT(game, it)));
    }

    [Fact]
    public void Backslide_cycles()
    {
        var game = Start(); var card = Put(game, "Backslide", zone: Zone.Hand); Use(game, card); Assert.Equal((Zone.Graveyard, 1, 39), (In(game, card), Hand(game), Library(game)));
    }

    [Fact]
    public void Screaming_Swarm_mills_as_many_as_attack_and_goes_back_second()
    {
        var game = Start(new Do("P1")); var it = Put(game, "Screaming Swarm"); var other = Mine(game); Attack(game, other, Mine(game)); Assert.Equal((38, 40), (Library(game, P1), Library(game)));
        Assert.Empty(Abilities(game, it)); Dies(game, it); Use(game, it); Assert.Equal((Zone.Library, 1), (In(game, it), game.P0().Library.IndexOf(it)));
    }

    [Theory]
    [InlineData(true, 3)]
    [InlineData(false, 0)]
    public void Foot_Chopper_draws_the_sacrificed_creatures_power(bool yes, int drawn)
    {
        var game = Start(new Do(yes: yes)); var it = Enter(game, "Foot Chopper"); var ninja = Assert.Single(Tokens(game)).Id; Assert.Equal((ninja, true, "1/1"), (It(game, it).AttachedTo.Value, Has(game, ninja, "Flying"), PT(game, ninja)));
        Count(game, ninja, "+1/+1", 2); Attack(game, ninja); Clash(game); Assert.Equal((17, drawn, yes ? 0 : 1, Zone.Battlefield), (Life(game, P1), Hand(game), Tokens(game).Count, In(game, it)));
        if (yes) { var bear = Mine(game); game.Emit(new CombatEnded()); Begin(game, Step.Main2); Use(game, it); Assert.Equal(bear, It(game, it).AttachedTo); }
    }

    [Fact]
    public void Sandbar_Crocodile_phases_every_other_turn_of_yours()
    {
        var game = Start(new Do(home: true)); var it = Put(game, "Sandbar Crocodile"); game.Emit(new Tapped(it)); List<bool> outs = [];
        foreach (var who in new[] { P1, P0, P1, P0, P1, P0 }) { game.PlayTurn(who); outs.Add(It(game, it).PhasedOut); if (outs.Count == 4) Assert.False(It(game, it).Tapped); }
        Assert.Equal([false, true, true, false, false, true], outs);
    }

    [Fact]
    public void Boon_of_Erebos_regenerates()
    {
        var game = Start(new Do("Mine")); var it = Mine(game); Cast(game, "Boon of Erebos"); Assert.Equal(("4/2", 18), (PT(game, it), Life(game))); game.Destroy(it); Settle(game); Assert.Equal((Zone.Battlefield, true), (In(game, it), It(game, it).Tapped));
        game.Destroy(it); Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Sizzling_Barrage_hits_what_blocked_this_turn()
    {
        var game = Start(new Do("Blocker")); var a = Mine(game); var foe = Foe(game, "Blocker", 1, 5); Foe(game, "Idle", 1, 5); var card = Put(game, "Sizzling Barrage", zone: Zone.Hand); Assert.False(CanCast(game, card));
        Attack(game, a); Block(game, (foe, a)); Clash(game); game.Emit(new CombatEnded()); Begin(game, Step.Main2); Assert.True(CanCast(game, card)); var other = Put(game, "Sizzling Barrage", zone: Zone.Hand); Assert.Equal(2, Hurt(game, foe)); CastIt(game, card); Assert.Equal(Zone.Graveyard, In(game, foe));
        Assert.False(CanCast(game, other));
    }

    [Fact]
    public void Sizzling_Barrage_forgets_last_turns_blockers()
    {
        var game = Start(); var a = Mine(game); var foe = Foe(game, "Blocker", 1, 5); Attack(game, a); Block(game, (foe, a)); game.Emit(new CombatEnded()); Next(game, P1); Assert.False(CanCast(game, Put(game, "Sizzling Barrage", zone: Zone.Hand)));
    }

    [Fact]
    public void Plated_Slagwurm_is_hexproof()
    {
        var game = Start(new Do("Plated Slagwurm")); var it = Put(game, "Plated Slagwurm"); Assert.False(CanCast(game, Put(game, "Murder", P1, Zone.Hand), P1)); Cast(game, "Giant Growth"); Assert.Equal("11/11", PT(game, it));
    }

    [Theory]
    [InlineData("Mine|Foe", 1, 1)]
    [InlineData("Mine", 1, 0)]
    [InlineData("nobody", 0, 0)]
    public void Gavony_Silversmith_counters_up_to_two(string wants, int mine, int foe)
    {
        var game = Start(new Do(wants, few: true)); var (a, b) = (Mine(game), Foe(game)); Enter(game, "Gavony Silversmith"); Assert.Equal((mine, foe), (Counters(game, a), Counters(game, b)));
    }

    [Theory]
    [InlineData("Swamp", "")]
    [InlineData("Plains", "Foe>Blistergrub")]
    public void Blistergrub_walks_Swamps_and_drains(string land, string offered)
    {
        var them = new Do(); var game = Start(second: them); Put(game, land, P1); Foe(game); var it = Put(game, "Blistergrub"); Attack(game, it); Assert.Equal(offered, Offered(game, them, true)); Dies(game, it); Assert.Equal((20, 18), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Conundrum_Sphinx_takes_each_players_own_name()
    {
        var (us, them) = (new Do(says: "Mine"), new Do(says: "Mine")); var game = Start(us, them); var it = Put(game, "Conundrum Sphinx"); var top = Top(game, Creature("Mine")); var theirs = Top(game, Creature("Theirs"), P1); Attack(game, it);
        Assert.Equal((Zone.Hand, Zone.Library, 40), (In(game, top), In(game, theirs), game.State.Player(P1).Library.IndexOf(theirs))); Assert.Equal((1, 1), (us.Asked.Count, them.Asked.Count));
    }

    [Fact]
    public void Curious_Altisaur_draws_for_each_Dinosaur()
    {
        var game = Start(); var it = Put(game, "Curious Altisaur"); var dino = Mine(game, type: "Dinosaur"); var bear = Mine(game); Attack(game, it, dino, bear); Assert.True(Has(game, it, "Reach")); Clash(game); Assert.Equal((14, 2), (Life(game, P1), Hand(game)));
        Hit(game, dino, P1, 1, false); Hit(game, Foe(game, type: "Dinosaur"), P0, 1); Assert.Equal(2, Hand(game));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Hofri_makes_a_Spirit_and_returns_the_card(bool stolen)
    {
        var game = Start(); var hofri = Put(game, "Hofri Ghostforge"); var it = stolen ? Foe(game, "It") : Mine(game, "It"); if (stolen) Give(game, it, P0); Count(game, it, "+1/+1", 3); Dies(game, it);
        var token = Assert.Single(Tokens(game)).Id; Assert.Equal((Zone.Exile, "It", "3/3", true, true), (In(game, it), It(game, token).Card.Name, PT(game, token), Has(game, token, "Trample"), Has(game, token, "Haste"))); Assert.True(Now(game, token).Subtypes.SetEquals(["Bear", "Spirit"])); Assert.Equal("4/5", PT(game, hofri));
        game.MoveToZone(token, Zone.Exile); Settle(game); Assert.Equal((Zone.Graveyard, 0), (In(game, it), Tokens(game).Count)); Assert.Contains(it, game.State.Player(stolen ? P1 : P0).Graveyard);
    }

    [Fact]
    public void Hofri_makes_nothing_of_a_card_that_is_gone()
    {
        var game = Start(); Put(game, "Hofri Ghostforge"); var it = Mine(game); game.MoveToZone(it, Zone.Graveyard); game.CheckStateAndTriggers(); game.MoveToZone(it, Zone.Hand); Settle(game); Assert.Equal((Zone.Hand, 0), (In(game, it), Tokens(game).Count));
    }

    [Fact]
    public void Brallin_finds_Shabraz_for_the_target_player_and_pings()
    {
        var game = Start(new Do("P1|Shabraz, the Skyshark"), new Do("Shabraz, the Skyshark")); var shark = Put(game, "Shabraz, the Skyshark", P1, Zone.Library); var mine = Put(game, "Shabraz, the Skyshark", P0, Zone.Library); var it = Enter(game, "Brallin, Skyshark Rider"); Assert.Equal((Zone.Hand, Zone.Library), (In(game, shark), In(game, mine)));
        game.Discard(P0, Mine(game, zone: Zone.Hand)); Settle(game); Assert.Equal((1, 19), (Counters(game, it), Life(game, P1)));
        game.Discard(P0, Mine(game, zone: Zone.Hand)); game.CheckStateAndTriggers(); game.MoveToZone(it, Zone.Exile); Settle(game); Assert.Equal(18, Life(game, P1));
        it = Put(game, "Brallin, Skyshark Rider"); Mana(game); Assert.Empty(Abilities(game, it)); game.MoveToZone(mine, Zone.Battlefield, P0); Use(game, it); Assert.True(Has(game, mine, "Trample"));
    }

    [Fact]
    public void Fodder_Tosser_hits_no_creature()
    {
        var us = new Do("P1"); var game = Start(us); var it = Put(game, "Fodder Tosser"); Foe(game); Loyal(game, Put(game, "Mu Yanling, Sky Dancer", P1), 3); Mana(game); Assert.Empty(Abilities(game, it)); Mine(game, zone: Zone.Hand); Use(game, it); Assert.Equal((18, 0), (Life(game, P1), Hand(game)));
        Assert.Contains(us.Asked, x => x.Contains("Mu Yanling")); Assert.DoesNotContain(us.Asked, x => x.Contains("Foe"));
    }

    [Fact]
    public void Ojer_Kaslem_takes_a_creature_and_a_land()
    {
        var game = Start(new Do(picks: "Bear|Mountain")); foreach (var x in new[] { "Bear", "Bear", "Mountain", "Mountain", "Deep" }) Top(game, x is "Mountain" ? Named(x) : Creature(x)); var it = Put(game, "Ojer Kaslem, Deepest Growth // Temple of Cultivation"); Attack(game, it); Clash(game);
        Assert.Equal((1, 1, 0, 43), (On(game, "Bear"), On(game, "Mountain"), Hand(game), Library(game))); Assert.Equal(["Forest", "Forest"], game.P0().Library.Take(2).Select(x => It(game, x).Card.Name));
        Dies(game, it); Assert.Equal((Zone.Battlefield, "Temple of Cultivation", true), (In(game, it), It(game, it).Card.Name, It(game, it).Tapped));
        game.Untap(it); Mana(game); Assert.DoesNotContain(Abilities(game, it), x => x.Text.Contains("ransform")); for (var i = 0; i < 7; i++) Put(game, "Forest"); Next(game, P1); Mana(game); Assert.DoesNotContain(Abilities(game, it), x => x.Text.Contains("ransform")); Next(game, P0);
        Use(game, it, "transform"); Assert.Equal("6/5", PT(game, it));
    }

    [Fact]
    public void Spiteful_Banditry_makes_one_Treasure_each_turn()
    {
        var game = Start(new Do(number: 2)); var mine = Mine(game); var foes = new[] { Foe(game), Foe(game) }; var big = Foe(game, "Big", 5, 5); Cast(game, "Spiteful Banditry"); Assert.Equal((Zone.Graveyard, "Graveyard,Graveyard", 2, 1), (In(game, mine), Zones(game, foes), Hurt(game, big), On(game, "Treasure")));
        Dies(game, big); Assert.Equal(1, On(game, "Treasure")); Next(game, P1); Dies(game, Mine(game)); Assert.Equal(1, On(game, "Treasure")); Dies(game, Foe(game)); Assert.Equal(2, On(game, "Treasure"));
    }

    [Fact]
    public void Mindstab_is_suspended_for_four_upkeeps()
    {
        var game = Start(new Do("P1")); for (var i = 0; i < 5; i++) Foe(game, zone: Zone.Hand); Cast(game, "Mindstab"); Assert.Equal(2, Hand(game, P1));
        for (var i = 0; i < 2; i++) Foe(game, zone: Zone.Hand); var it = Put(game, "Mindstab", zone: Zone.Hand); Only(game, "B"); CastIt(game, it, way: x => x.Alternative == Game.SuspendCast); Assert.Equal((Zone.Exile, 4), (In(game, it), Counters(game, it, "time")));
        for (var i = 0; i < 3; i++) { Next(game, P1, Step.Upkeep); Next(game, P0, Step.Upkeep); } Assert.Equal((1, 4), (Counters(game, it, "time"), Hand(game, P1))); Next(game, P0, Step.Upkeep); Assert.Equal((Zone.Graveyard, 1), (In(game, it), Hand(game, P1)));
    }

    [Fact]
    public void Knight_Luminary_warps_out_and_is_cast_later()
    {
        var game = Start(); var it = Put(game, "Knight Luminary", zone: Zone.Hand); Only(game, "WW"); CastIt(game, it, way: x => x.Alternative == -12); Assert.Equal((1, "1/1"), (Tokens(game).Count, PT(game, Tokens(game)[0].Id))); Begin(game, Step.End); Assert.Equal(Zone.Exile, In(game, it)); Mana(game); Assert.Empty(Ways(game, it));
        Next(game, P1); Next(game, P0); Only(game, "WW"); Assert.Empty(Ways(game, it)); Only(game, "WWWW"); CastIt(game, it); Assert.Equal((Zone.Battlefield, 2), (In(game, it), Tokens(game).Count)); Begin(game, Step.End); Assert.Equal(Zone.Battlefield, In(game, it));
    }

    // 36-70

    static CardDefinition Quick(string name, string cost = "{1}{G}") => Creature(name, cost: cost) with { Keywords = ["Flash"] };

    [Fact]
    public void Battle_Mastery_strikes_twice()
    {
        var game = Start(new Do("Mine")); var it = Mine(game); Cast(game, "Battle Mastery"); Assert.True(Has(game, it, "DoubleStrike")); Attack(game, it); typeof(Game).GetMethod("DealCombatDamage", Hidden).Invoke(game, [true]); Settle(game); Assert.Equal(18, Life(game, P1)); Clash(game); Assert.Equal(16, Life(game, P1));
    }

    [Fact]
    public void Hero_of_the_Games_lifts_who_is_there()
    {
        var game = Start(new Do("Hero of the Games"), new Do("Hero of the Games")); var it = Put(game, "Hero of the Games"); var other = Mine(game); var foe = Foe(game); Cast(game, "Giant Growth", P1); Assert.Equal(("6/5", "2/2"), (PT(game, it), PT(game, other)));
        Cast(game, "Giant Growth"); var late = Mine(game); Assert.Equal(("10/8", "3/2", "2/2", "2/2"), (PT(game, it), PT(game, other), PT(game, late), PT(game, foe))); var tim = Put(game, "Prodigal Sorcerer"); Use(game, tim); Assert.Equal("3/2", PT(game, other)); Next(game, P1); Assert.Equal("2/2", PT(game, other));
    }

    [Theory]
    [InlineData("GGGG", false)]
    [InlineData("GGGU", true)]
    public void Patagia_Viper_wants_blue_mana(string mana, bool stays)
    {
        var game = Start(); var it = Put(game, "Patagia Viper", zone: Zone.Hand); Only(game, mana); CastIt(game, it); Assert.Equal((stays ? Zone.Battlefield : Zone.Graveyard, 2, "1/1"), (In(game, it), Tokens(game).Count, PT(game, Tokens(game)[0].Id))); Assert.True(Now(game, Tokens(game)[0].Id).Colors.SetEquals([Color.Blue, Color.Green]));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Satyr_Nyx_Smith_pays_for_an_Elemental(bool yes, int made)
    {
        var game = Start(new Do(yes: yes)); var it = Enter(game, "Satyr Nyx-Smith"); Assert.True(Has(game, it, "Haste")); game.Emit(new Tapped(it)); Mana(game, 1); game.Untap(it); Settle(game); Assert.Equal((made, 5 - 3 * made), (Tokens(game).Count, Pool(game)));
        if (yes) { var token = Tokens(game)[0].Id; Assert.Equal(("3/1", true), (PT(game, token), Has(game, token, "Haste"))); Assert.True(Now(game, token).Types.SetEquals(["Enchantment", "Creature"])); game.Untap(it); Settle(game); Assert.Single(Tokens(game)); }
    }

    [Fact]
    public void Hawkeyes_Bow_has_the_creature_deal_the_damage()
    {
        var game = Start(); var it = Put(game, Creature("Link") with { Keywords = ["Lifelink"] }, P0); var bow = Put(game, "Hawkeye's Bow"); Use(game, bow); Assert.Equal((it, "3/2", true), (It(game, bow).AttachedTo.Value, PT(game, it), Has(game, it, "Reach"))); game.Emit(new SummoningSicknessCleared(P0)); Assert.Equal("Link>P1", Declared(game)); Assert.Equal((21, 19), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Conjured_Currency_swaps_for_something_never_yours(bool yes)
    {
        var us = new Do("Foe", yes: yes); var game = Start(us); var it = Put(game, "Conjured Currency"); var foe = Foe(game); var lent = Mine(game, "Lent"); Give(game, lent, P1); Begin(game, Step.Upkeep);
        Assert.Equal(yes ? (P1, P0) : (P0, P1), (It(game, it).Controller, It(game, foe).Controller)); Assert.DoesNotContain("Lent", us.Asked[0]); Next(game, P1); Assert.Equal(yes ? P0 : P1, It(game, foe).Controller);
    }

    [Fact]
    public void Angry_Rabble_counts_x()
    {
        var game = Start(new Do("P1", number: 3)); var it = Put(game, "Angry Rabble"); Cast(game, Creature("Three", cost: "{2}{G}")); Assert.Equal(20, Life(game, P1)); Cast(game, Creature("Four", cost: "{3}{G}")); Assert.Equal(19, Life(game, P1)); Cast(game, Quick("Theirs", "{3}{G}"), P1); Assert.Equal(19, Life(game, P1));
        Cast(game, "Fireball"); Assert.Equal(15, Life(game, P1)); Use(game, it); Assert.Equal("4/4", PT(game, it)); Next(game, P1); Mana(game); Assert.Empty(Abilities(game, it));
    }

    [Fact]
    public void Cold_Case_Cracker_leaves_a_Clue()
    {
        var game = Start(); var it = Put(game, "Cold Case Cracker"); Assert.True(Has(game, it, "Flying")); Mana(game); Assert.Empty(Abilities(game, it)); Assert.True(Now(game, it).Types.SetEquals(["Creature"])); Dies(game, it); var clue = Assert.Single(Tokens(game)); Assert.Equal("Clue", clue.Card.Name); Use(game, clue.Id); Assert.Equal((1, 0), (Hand(game), Tokens(game).Count));
    }

    [Fact]
    public void Hallowed_Ground_returns_no_snow_land()
    {
        var us = new Do("Forest"); var game = Start(us); var it = Put(game, "Hallowed Ground"); Put(game, "Snow-Covered Forest"); Put(game, "Plains", P1); Mine(game); Mana(game); Assert.Empty(Abilities(game, it)); var lent = Put(game, "Forest", P1); Give(game, lent, P0); Use(game, it); Assert.Equal((Zone.Hand, 1), (In(game, lent), Hand(game, P1)));
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(2, 1)]
    [InlineData(3, 1)]
    public void Military_Intelligence_wants_two(int attackers, int drawn)
    {
        var game = Start(); Put(game, "Military Intelligence"); Attack(game, [.. Enumerable.Range(0, attackers).Select(_ => Mine(game))]); Assert.Equal(drawn, Hand(game));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Curious_Pair_shares_first(bool countered)
    {
        var game = Start(second: new Do("Curious Pair|Treats to Share|Curious Pair // Treats to Share")); var it = Put(game, "Curious Pair // Treats to Share", zone: Zone.Hand); Only(game, "G"); CastIt(game, it, settle: false);
        if (countered) { Cast(game, "Counterspell", P1); Assert.Equal((Zone.Graveyard, 0), (In(game, it), Tokens(game).Count)); return; }
        Settle(game); Assert.Equal((Zone.Exile, "Food"), (In(game, it), Tokens(game).Single().Card.Name)); Mana(game); Assert.Single(Ways(game, it)); CastIt(game, it); Assert.Equal((Zone.Battlefield, "1/3"), (In(game, it), PT(game, it))); Use(game, Tokens(game)[0].Id); Assert.Equal((23, 0), (Life(game), Tokens(game).Count));
    }

    [Theory]
    [InlineData(true, true, 20, 1)]
    [InlineData(false, true, 17, 0)]
    [InlineData(true, false, 17, 0)]
    public void Tourachs_Chant_asks_who_puts_the_Forest(bool yes, bool creature, int life, int counters)
    {
        var game = Start(new Do(), new Do(yes: yes)); Put(game, "Tourach's Chant"); var mine = Mine(game, "Mine", 3, 3); var foe = creature ? Foe(game, "Foe", 3, 3) : default; Next(game, P1); Lay(game, Put(game, "Plains", P1, Zone.Hand), P1); Assert.Equal(20, Life(game, P1)); Next(game, P0); Next(game, P1);
        Lay(game, Put(game, "Forest", P1, Zone.Hand), P1); Assert.Equal((life, 20, 0), (Life(game, P1), Life(game), Counters(game, mine, "-1/-1"))); if (creature) Assert.Equal(counters, Counters(game, foe, "-1/-1"));
    }

    [Theory]
    [InlineData("B", Zone.Battlefield)]
    [InlineData("G", Zone.Graveyard)]
    public void Tourachs_Chant_is_kept_up(string mana, Zone where)
    {
        var game = Start(new Do(yes: true)); var it = Put(game, "Tourach's Chant"); Only(game, mana); Begin(game, Step.Upkeep); Assert.Equal(where, In(game, it)); if (where == Zone.Graveyard) return; Mine(game, power: 3, toughness: 3); Put(game, "Forest"); Settle(game); Assert.Equal(1, Counters(game, game.State.Battlefield.Single(x => x.Card.Name == "Mine").Id, "-1/-1"));
    }

    [Fact]
    public void Pulse_Tracker_drains_as_it_attacks()
    {
        var game = Start(); var it = Put(game, "Pulse Tracker"); Attack(game, it); Assert.Equal((20, 19), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Arcbound_Tracker_counts_spells_before_it_and_hands_on_its_counters()
    {
        var us = new Do("Robot"); var game = Start(us); var it = Enter(game, "Arcbound Tracker"); Assert.Equal(("2/2", true), (PT(game, it), Has(game, it, "Menace"))); Cast(game, Bear); Assert.Equal(2, Counters(game, it)); Cast(game, Bear); Assert.Equal(3, Counters(game, it)); Cast(game, Quick("Theirs"), P1); Cast(game, Quick("Theirs"), P1); Assert.Equal(3, Counters(game, it));
        var late = Enter(game, "Arcbound Tracker"); Cast(game, Bear); Assert.Equal((4, 3), (Counters(game, it), Counters(game, late))); var robot = Put(game, Creature("Robot", 1, 1) with { Types = ["Artifact", "Creature"] }, P1); Dies(game, it); Assert.Equal(4, Counters(game, robot)); Next(game, P1); Next(game, P0); Cast(game, Bear); Assert.Equal(3, Counters(game, late));
    }

    [Fact]
    public void Mech_Hangar_pays_for_Pilots_and_Vehicles()
    {
        var game = Start(new Do("Smuggler's Copter")); var it = Put(game, "Mech Hangar"); game.Emit(new PoolEmptied(P0)); bool Can(CardDefinition card) => Ways(game, Put(game, card, P0, Zone.Hand)).Count > 0;
        Assert.Equal((true, true, false, true), (Can(Creature("Ace", type: "Pilot", cost: "{R}")), Can(Thing("Car", "{U}", "Artifact") with { Subtypes = ["Vehicle"] }), Can(Creature("Bear", cost: "{G}")), Can(Thing("Rock", "{1}", "Artifact"))));
        var copter = Put(game, "Smuggler's Copter"); Use(game, it, "Vehicle becomes"); Assert.Equal(("3/3", true, true), (PT(game, copter), Now(game, copter).Types.SetEquals(["Artifact", "Creature"]), It(game, it).Tapped)); Next(game, P1); Assert.False(Now(game, copter).IsCreature);
    }

    [Fact]
    public void Assert_Authority_exiles_what_it_counters()
    {
        var game = Start(new Do("Foe|Carnage Tyrant")); for (var i = 0; i < 6; i++) Put(game, Thing("Relic", "{9}", "Artifact"), P0); var foe = Cast(game, Quick("Foe"), P1, settle: false); var card = Put(game, "Assert Authority", zone: Zone.Hand); Only(game, "U"); Assert.Empty(Ways(game, card)); Only(game, "UU"); CastIt(game, card); Assert.Equal((Zone.Exile, Zone.Graveyard), (In(game, foe), In(game, card)));
        Next(game, P1); var tyrant = Cast(game, "Carnage Tyrant", P1, settle: false); Cast(game, "Assert Authority"); Assert.Equal(Zone.Battlefield, In(game, tyrant));
    }

    [Fact]
    public void Demonic_Torment_stops_combat_damage_only()
    {
        var them = new Do(); var game = Start(new Do("Foe"), them); var foe = Foe(game, "Foe", 3, 3); Cast(game, "Demonic Torment"); Next(game, P1); game.Emit(new SummoningSicknessCleared(P1)); Assert.Equal("", Offered(game, them)); Next(game, P0); var it = Mine(game, power: 1, toughness: 1); Attack(game, it); Block(game, (foe, it)); Clash(game); Assert.Equal((Zone.Battlefield, 1), (In(game, it), Hurt(game, foe))); Hit(game, foe, P0, 2, false); Assert.Equal(18, Life(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Price_of_Freedom_lets_them_search(bool yes)
    {
        var us = new Do("Sol Ring"); var game = Start(us, new Do(yes: yes)); var it = Put(game, "Sol Ring", P1); Put(game, "Forest"); Foe(game); Cast(game, "Price of Freedom"); Assert.Equal((Zone.Graveyard, yes ? 1 : 0, 1, yes ? 39 : 40), (In(game, it), On(game, "Plains", P1), Hand(game), Library(game, P1))); Assert.DoesNotContain("Forest", us.Asked[0]);
        if (yes) Assert.True(game.State.Battlefield.Single(x => x.Card.Name == "Plains").Tapped);
    }

    [Fact]
    public void North_Pole_Patrol_untaps_another_of_yours()
    {
        var us = new Do("Forest|Foe"); var game = Start(us); var it = Put(game, "North Pole Patrol"); Assert.Empty(Abilities(game, it)); var land = Put(game, "Forest"); game.Emit(new Tapped(land)); var foe = Foe(game); Use(game, it, "untap"); Assert.Equal((false, true), (It(game, land).Tapped, It(game, it).Tapped)); Assert.DoesNotContain("Foe", us.Asked[0]);
        game.Untap(it); us.Wants = "Foe"; Use(game, it, "waterbend"); Assert.True(It(game, foe).Tapped && It(game, it).Tapped);
    }

    [Fact]
    public void Moon_Eating_Dog_flies_beside_Yanling()
    {
        var game = Start(); var it = Put(game, "Moon-Eating Dog"); Loyal(game, Put(game, "Mu Yanling, Sky Dancer", P1), 3); Assert.False(Has(game, it, "Flying")); var she = Put(game, "Mu Yanling, Sky Dancer"); Loyal(game, she, 3); Assert.True(Has(game, it, "Flying")); Dies(game, she); Assert.False(Has(game, it, "Flying"));
    }

    [Fact]
    public void Hope_Estheim_mills_all_life_gained()
    {
        var game = Start(); var it = Put(game, "Hope Estheim"); Begin(game, Step.End); Assert.Equal(40, Library(game, P1)); Hit(game, it, P1, 2); game.Emit(new LifeChanged(P0, 3, "gained")); game.Emit(new LifeChanged(P0, -4, "test")); Begin(game, Step.End); Assert.Equal((35, 40, 21), (Library(game, P1), Library(game), Life(game)));
        Next(game, P1); game.Emit(new LifeChanged(P0, 3, "gained")); Begin(game, Step.End, P1); Next(game, P0, Step.End); Assert.Equal(35, Library(game, P1));
    }

    [Theory]
    [InlineData(5, 0, 8, 1)]
    [InlineData(6, 0, 6, 0)]
    [InlineData(5, 1, 6, 0)]
    public void Convalescent_Care_asks_twice(int life, int gained, int left, int drawn)
    {
        var game = Start(); Put(game, "Convalescent Care"); game.Emit(new LifeChanged(P0, life - 20, "test")); game.Emit(new StepBegan(Step.Upkeep, P0)); game.CheckStateAndTriggers(); game.Emit(new LifeChanged(P0, gained, "test")); Settle(game); Assert.Equal((left, drawn), (Life(game), Hand(game)));
    }

    [Fact]
    public void Celestus_Sanctifier_leaves_the_other_card_on_top()
    {
        var game = Start(new Do("Second")); var second = Top(game, Creature("Second")); var first = Top(game, Creature("First")); Enter(game, "Celestus Sanctifier"); Assert.Equal(("Day", 42), (game.State.DayNight, Library(game))); game.SetDayNight("Night"); Settle(game); Assert.Equal((Zone.Graveyard, 0), (In(game, second), game.P0().Library.IndexOf(first)));
        Enter(game, "Celestus Sanctifier"); Assert.Equal("Night", game.State.DayNight); Dies(game, game.State.Battlefield.First(x => x.Card.Name == "Celestus Sanctifier").Id); Bare(game, 1); game.SetDayNight("Day"); Settle(game); Assert.Equal((0, Zone.Graveyard), (Library(game), In(game, first)));
    }

    [Fact]
    public void Yotian_Soldier_stays_untapped()
    {
        var game = Start(); var it = Put(game, "Yotian Soldier"); Assert.Equal("Yotian Soldier>P1", Declared(game)); Assert.Equal((false, "1/4"), (It(game, it).Tapped, PT(game, it)));
    }

    [Fact]
    public void Adarkar_Unicorn_pays_up_to_two_of_an_upkeep()
    {
        var game = Start(); Put(game, "Adarkar Unicorn"); var it = Put(game, "Mystic Remora"); game.Emit(new PoolEmptied(P0)); Assert.Empty(Ways(game, Put(game, "Opt", zone: Zone.Hand))); foreach (var age in new[] { 1, 2 }) { Begin(game, Step.Upkeep); Assert.Equal((Zone.Battlefield, age), (In(game, it), Counters(game, it, "age"))); foreach (var x in game.State.Battlefield.Where(x => x.Tapped).ToList()) game.Untap(x.Id); game.Emit(new PoolEmptied(P0)); }
        Begin(game, Step.Upkeep); Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData(true, Zone.Battlefield)]
    [InlineData(false, Zone.Graveyard)]
    public void Basking_Rootwalla_pumps_once_and_comes_by_madness(bool yes, Zone where)
    {
        var game = Start(new Do(yes: yes)); var it = Put(game, "Basking Rootwalla", zone: Zone.Hand); game.Discard(P0, it); Settle(game); Assert.Equal(where, In(game, it)); if (!yes) return; Use(game, it); Assert.Equal("3/3", PT(game, it)); Mana(game); Assert.Empty(Abilities(game, it)); Next(game, P1); Assert.Equal("1/1", PT(game, it)); Use(game, it); Assert.Equal("3/3", PT(game, it));
    }

    [Fact]
    public void Wicked_Reward_takes_a_creature()
    {
        var us = new Do("Mine", picks: "Fodder"); var game = Start(us); Foe(game); Put(game, "Forest"); var card = Put(game, "Wicked Reward", zone: Zone.Hand); Assert.False(CanCast(game, card)); var (a, b) = (Mine(game), Mine(game, "Fodder")); CastIt(game, card); Assert.Equal((Zone.Battlefield, Zone.Graveyard, "6/4"), (In(game, a), In(game, b), PT(game, a)));
    }

    [Fact]
    public void Venom_counts_the_card_exiled_now()
    {
        var game = Start(new Do("One|Two|Venom, Deadly Devourer")); var it = Put(game, "Venom, Deadly Devourer"); Foe(game, "One", 1, 2, zone: Zone.Graveyard); Use(game, it); Assert.Equal(2, Counters(game, it)); Put(game, Creature("Two", 1, 3), P0, Zone.Graveyard); Use(game, it); Assert.Equal((5, "9/9"), (Counters(game, it), PT(game, it))); Assert.True(Has(game, it, "Vigilance") && Has(game, it, "Menace"));
    }

    [Fact]
    public void Venom_puts_nothing_for_a_card_that_is_gone()
    {
        var game = Start(new Do("One|Venom, Deadly Devourer")); var it = Put(game, "Venom, Deadly Devourer"); Foe(game, "Old", 1, 2, zone: Zone.Graveyard); Use(game, it); var card = Foe(game, "One", 1, 3, zone: Zone.Graveyard); Mana(game); game.Take(Abilities(game, it)[0], P0); game.MoveToZone(card, Zone.Hand); Settle(game); Assert.Equal(2, Counters(game, it));
    }

    [Fact]
    public void Karns_Touch_goes_by_mana_value()
    {
        var game = Start(new Do("Rock|Black Lotus")); var it = Put(game, Thing("Rock", "{4}", "Artifact"), P1); Put(game, "Ornithopter"); Cast(game, "Karn's Touch"); Assert.Equal(("4/4", true), (PT(game, it), Now(game, it).IsCreature)); Next(game, P1); Assert.False(Now(game, it).IsCreature); game.MoveToZone(it, Zone.Exile); var lotus = Put(game, "Black Lotus"); Cast(game, "Karn's Touch"); Assert.Equal(Zone.Graveyard, In(game, lotus));
    }

    [Fact]
    public void Roar_of_Endless_Song_doubles_what_is_yours()
    {
        var game = Start(); var it = Cast(game, "Roar of Endless Song"); Assert.Equal("5/5", PT(game, Assert.Single(Tokens(game)).Id)); var foe = Foe(game); var mine = Mine(game, power: 2, toughness: 3); Count(game, mine, "+1/+1", 1); Count(game, it, "lore", 1); Assert.Equal(2, Tokens(game).Count); Count(game, it, "lore", 1);
        Assert.Equal((Zone.Graveyard, "10/10", "6/8", "2/2", "2/2"), (In(game, it), PT(game, Tokens(game)[1].Id), PT(game, mine), PT(game, foe), PT(game, Mine(game)))); Next(game, P1); Assert.Equal("3/4", PT(game, mine));
    }

    [Theory]
    [InlineData(false, 20, 3)]
    [InlineData(true, 17, 0)]
    public void Shimian_Night_Stalker_takes_the_attackers_damage(bool gone, int life, int hurt)
    {
        var game = Start(new Do("Foe")); var it = Put(game, "Shimian Night Stalker"); var other = Mine(game, toughness: 5); Mana(game); var foe = Foe(game, power: 3); Assert.Empty(Abilities(game, it)); Next(game, P1); Attack(game, foe); Use(game, it); if (gone) game.MoveToZone(it, Zone.Exile); Clash(game); Assert.Equal((life, hurt), (Life(game), gone ? 0 : Hurt(game, it)));
        Hit(game, foe, other, 1); Assert.Equal(1, Hurt(game, other)); if (!gone) { Hit(game, foe, P0, 1, false); Assert.Equal((20, Zone.Graveyard), (Life(game), In(game, it))); }
    }

    [Theory]
    [InlineData(true, 6)]
    [InlineData(false, 4)]
    public void Myriad_Construct_breaks_up_when_a_spell_targets_it(bool kicked, int made)
    {
        var game = Start(new Do("Myriad Construct", yes: kicked), new Do("Myriad Construct")); foreach (var x in new[] { "Taiga", "Evolving Wilds", "Plains" }) Put(game, x, P1); Put(game, "Taiga"); var it = Cast(game, "Myriad Construct"); Assert.Equal($"{made}/{made}", PT(game, it)); Use(game, Put(game, "Prodigal Sorcerer")); Assert.Equal((Zone.Battlefield, 1), (In(game, it), Hurt(game, it)));
        Cast(game, "Giant Growth", P1); Assert.Equal((Zone.Graveyard, made), (In(game, it), Tokens(game).Count)); Assert.Equal((0, true), (Now(game, Tokens(game)[0].Id).Colors.Count, Now(game, Tokens(game)[0].Id).Types.SetEquals(["Artifact", "Creature"])));
    }

    [Theory]
    [InlineData(4, 4, true)]
    [InlineData(4, 5, false)]
    public void Titans_Presence_measures_the_card_revealed(int shown, int power, bool exiled)
    {
        var game = Start(new Do("Foe")); Mine(game, "Green", 9, 9, zone: Zone.Hand); var card = Put(game, "Titan's Presence", zone: Zone.Hand); var foe = Foe(game, "Foe", power, 5); Assert.False(CanCast(game, card)); var held = Put(game, Creature("Titan", shown, 1, cost: "{9}"), P0, Zone.Hand); Assert.True(CanCast(game, card)); CastIt(game, card); Assert.Equal((exiled ? Zone.Exile : Zone.Battlefield, Zone.Hand), (In(game, foe), In(game, held)));
    }

    [Fact]
    public void Titans_Presence_keeps_the_card_revealed_though_it_leaves()
    {
        var game = Start(new Do("Foe")); var card = Put(game, "Titan's Presence", zone: Zone.Hand); var foe = Foe(game, "Foe", 4, 4); var held = Mine(game, "Titan", 4, 1, zone: Zone.Hand, cost: "{9}"); Mana(game); CastIt(game, card, settle: false); game.Discard(P0, held); Settle(game); Assert.Equal(Zone.Exile, In(game, foe));
    }

    [Fact]
    public void Raphael_plays_one_card_exiled_with_him()
    {
        var game = Start(); var it = Put(game, "Raphael, Most Attitude"); var (b, a) = (Top(game, Creature("B")), Top(game, Creature("A"))); Mine(game); Settle(game); Mine(game); Settle(game); Assert.Equal("Exile,Exile", Zones(game, a, b)); Mana(game); Assert.Empty(Ways(game, a)); Attack(game, it); game.Emit(new CombatEnded()); Begin(game, Step.Main2); Mana(game); Assert.Equal((1, 1), (Ways(game, a).Count, Ways(game, b).Count)); CastIt(game, b); Assert.Equal(Zone.Battlefield, In(game, b)); Mana(game); Assert.Empty(Ways(game, a));
        Next(game, P1); Next(game, P0); Mana(game); Assert.Empty(Ways(game, a));
    }

    [Fact]
    public void Phyrexian_Crusader_poisons_and_is_protected_from_two_colors()
    {
        var game = Start(second: new Do("Phyrexian Crusader")); var it = Put(game, "Phyrexian Crusader"); Assert.False(CanCast(game, Put(game, "Swords to Plowshares", P1, Zone.Hand), P1)); Hit(game, it, P1, 2); Assert.Equal((20, 2), (Life(game, P1), game.State.Player(P1).Poison)); var big = Foe(game, "Big", 2, 5); Attack(game, it); Block(game, (big, it)); typeof(Game).GetMethod("DealCombatDamage", Hidden).Invoke(game, [true]); Settle(game); Assert.Equal(("0/3", 0), (PT(game, big), Hurt(game, big)));
        Cast(game, "Giant Growth", P1); Assert.Equal("5/5", PT(game, it)); var red = Foe(game, "Red", cost: "{R}"); game.DealDamage(red, TargetRef.Of(it), 3, true); Assert.Equal(0, Hurt(game, it));
    }

    // 71-105

    [Fact]
    public void Merfolk_Falconer_scries_for_kicked_spells()
    {
        var us = new Do("P1", no: "kicker"); var game = Start(us); Put(game, "Merfolk Falconer"); Cast(game, "Burst Lightning"); Assert.Equal(18, Life(game, P1)); Assert.DoesNotContain(us.Asked, x => x.Contains("cry")); us = new Do("P1"); game = Start(us); var it = Put(game, "Merfolk Falconer"); Assert.True(Has(game, it, "Flying")); Cast(game, "Burst Lightning"); Assert.Equal(16, Life(game, P1)); Assert.Contains(us.Asked, x => x.Contains("cry") || x.Contains("bottom"));
    }

    [Fact]
    public void The_Unbeatable_Squirrel_Girl_doubles_her_Squirrels()
    {
        var game = Start(); var it = Enter(game, "The Unbeatable Squirrel Girl"); Assert.Single(Tokens(game)); Foe(game, type: "Squirrel"); Use(game, it); Assert.Equal(3, Tokens(game).Count); Attack(game, it); Assert.Equal(4, Tokens(game).Count); var token = Tokens(game)[^1].Id; Assert.Equal("1/1", PT(game, token)); Assert.True(Now(game, token).Subtypes.SetEquals(["Squirrel"]) && Now(game, token).Colors.SetEquals([Color.Green]));
    }

    [Fact]
    public void Minotaur_Sureshot_blocks_fliers()
    {
        var game = Start(); var it = Put(game, "Minotaur Sureshot", P1); Use(game, it, by: P1); Assert.Equal("3/3", PT(game, it)); var angel = Put(game, "Serra Angel"); Attack(game, angel); var them = new Do(); game = Start(second: them); Put(game, "Minotaur Sureshot", P1); Foe(game); angel = Put(game, "Serra Angel"); Attack(game, angel); Assert.Equal("Minotaur Sureshot>Serra Angel", Offered(game, them, true));
    }

    [Theory]
    [InlineData(false, 20, 17)]
    [InlineData(true, 17, 20)]
    public void Divert_turns_a_Bolt_unless_they_pay(bool pays, int mine, int theirs)
    {
        var game = Start(new Do("Lightning Bolt|P1"), new Do("P0", yes: pays)); var bolt = Put(game, "Lightning Bolt", P1, Zone.Hand); Only(game, "RUU", P1); CastIt(game, bolt, P1, settle: false); Cast(game, "Divert"); Assert.Equal((mine, theirs), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Divert_is_for_a_single_target()
    {
        var game = Start(second: new Do("Mine|P0")); Mine(game); var card = Put(game, "Divert", zone: Zone.Hand); Cast(game, "Electrolyze", P1, settle: false); Assert.False(CanCast(game, card)); Settle(game); Next(game, P1); Cast(game, "Divination", P1, settle: false); Assert.False(CanCast(game, card));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Superior_Spider_Man_swaps_minds(bool yes)
    {
        var game = Start(new Do("Mulldrifter", yes: yes)); var card = Put(game, "Mulldrifter", P1, Zone.Graveyard); var it = Cast(game, "Superior Spider-Man"); Assert.Equal((yes ? Zone.Exile : Zone.Graveyard, "Superior Spider-Man", "4/4", yes, yes ? 2 : 0), (In(game, card), It(game, it).Card.Name, PT(game, it), Has(game, it, "Flying"), Hand(game)));
        Assert.Equal(yes ? "Elemental Hero Human Spider" : "Hero Human Spider", string.Join(" ", Now(game, it).Subtypes.Order())); Assert.Equal(yes ? 5 : 4, It(game, it).ManaValue); Dies(game, it); Assert.Equal(4, It(game, it).ManaValue);
    }

    [Fact]
    public void Chameleon_Colossus_doubles_and_doubles()
    {
        var game = Start(second: new Do("Chameleon Colossus")); var it = Put(game, "Chameleon Colossus"); Assert.False(CanCast(game, Put(game, "Murder", P1, Zone.Hand), P1)); Use(game, it); Use(game, it); Assert.Equal(("16/16", true), (PT(game, it), Now(game, it).IsOfNamedType("Goblin"))); Next(game, P1); Assert.Equal("4/4", PT(game, it));
    }

    [Fact]
    public void Aspect_of_Wolf_rounds_down_and_up()
    {
        var game = Start(new Do("Foe")); var foe = Foe(game); Cast(game, "Aspect of Wolf"); Assert.Equal("2/2", PT(game, foe)); for (var i = 0; i < 3; i++) Put(game, "Forest"); Put(game, "Forest", P1); Assert.Equal("3/4", PT(game, foe)); Put(game, "Taiga"); Assert.Equal("4/4", PT(game, foe));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Saheelis_Directive_puts_the_cheap_artifacts_down(bool yes)
    {
        var game = Start(new Do(number: 3, yes: yes)); var tapped = new[] { Put(game, "Pithing Needle"), Put(game, "Pithing Needle") }; var (big, bear, ring, copter) = (Top(game, Thing("Big", "{4}", "Artifact")), Top(game, Bear), Top(game, "Sol Ring"), Top(game, "Smuggler's Copter")); game.MoveToZone(big, Zone.Library); game.Emit(new LibraryShuffled(P0, game.P0().Library.Remove(big).Insert(2, big)));
        var it = Put(game, "Saheeli's Directive", zone: Zone.Hand); Only(game, "RRRG"); CastIt(game, it); Assert.All(tapped, x => Assert.True(It(game, x).Tapped)); Assert.Equal(yes ? "Battlefield,Battlefield,Graveyard,Library" : "Graveyard,Graveyard,Graveyard,Library", Zones(game, ring, copter, big, bear));
    }

    [Theory]
    [InlineData("Galian", "3/2", "BB")]
    [InlineData("Gigas", "5/2", "BBB")]
    [InlineData("Hellmasker", "7/2", "BBBBB")]
    public void Vincents_Limit_Break_brings_it_back_to_its_owner(string mode, string size, string mana)
    {
        var game = Start(new Do("It", says: mode)); var it = Foe(game, "It", 1, 1); Give(game, it, P0); Count(game, it, "+1/+1", 1); var card = Put(game, "Vincent's Limit Break", zone: Zone.Hand); Only(game, mana); CastIt(game, card); Assert.Equal((size[0] + 1 - '0' + "/3", 0), (PT(game, it), Pool(game))); Dies(game, it); Assert.Equal((Zone.Battlefield, P1, true, "1/1"), (In(game, it), It(game, it).Controller, It(game, it).Tapped, PT(game, it))); Dies(game, it); Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Vincents_Limit_Break_ends_with_the_turn()
    {
        var game = Start(new Do("It")); var it = Mine(game, "It"); Cast(game, "Vincent's Limit Break"); Next(game, P1); Assert.Equal("2/2", PT(game, it)); Dies(game, it); Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData(20, 7)]
    [InlineData(11, 3)]
    public void Shredder_halves_what_is_left(int life, int left)
    {
        var game = Start(); var it = Put(game, "Shredder, Shadow Master"); game.Emit(new LifeChanged(P1, life - 20, "test")); Attack(game, it); Assert.Empty(Tokens(game)); Clash(game); Assert.Equal((left, 20), (Life(game, P1), Life(game)));
    }

    [Fact]
    public void Compelled_Duel_makes_one_block()
    {
        var them = new Do(); var game = Start(new Do("Mine"), them); var it = Mine(game); var other = Mine(game, "Other"); Foe(game); Foe(game); Cast(game, "Compelled Duel"); Assert.Equal("5/5", PT(game, it)); Attack(game, it, other); Assert.Equal("Foe>Mine", Blocks(game)); Next(game, P1); Assert.Equal("2/2", PT(game, it));
        game = Start(new Do("Mine"), them); it = Mine(game); Cast(game, "Compelled Duel"); Attack(game, it); Assert.Equal("", Blocks(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Preeminent_Captain_brings_a_Soldier(bool yes)
    {
        var us = new Do("Pal", yes: yes); var game = Start(us); var it = Put(game, "Preeminent Captain"); var pal = Mine(game, "Pal", 3, 3, "Soldier", Zone.Hand); Mine(game, "Not", zone: Zone.Hand); Attack(game, it); Assert.Equal((yes ? Zone.Battlefield : Zone.Hand, yes, yes), (In(game, pal), It(game, pal).Tapped, It(game, pal).Attacking)); Assert.DoesNotContain(us.Asked, x => x.Contains("Not")); Assert.True(Has(game, it, "FirstStrike")); typeof(Game).GetMethod("DealCombatDamage", Hidden).Invoke(game, [true]); Clash(game); Assert.Equal(yes ? 15 : 18, Life(game, P1));
    }

    [Fact]
    public void Dance_of_the_Skywise_overwrites_what_it_was()
    {
        var game = Start(new Do("Hero of the Games|Robot")); var it = Put(game, "Hero of the Games"); Count(game, it, "+1/+1", 1); Cast(game, "Dance of the Skywise"); Assert.Equal(("6/5", "Blue", "Dragon Illusion", true), (PT(game, it), string.Join(" ", Now(game, it).Colors), string.Join(" ", Now(game, it).Subtypes.Order()), Has(game, it, "Flying"))); Cast(game, "Giant Growth"); Assert.Equal("9/8", PT(game, it)); Next(game, P1); Assert.Equal(("4/3", "Red"), (PT(game, it), string.Join(" ", Now(game, it).Colors)));
        game.MoveToZone(it, Zone.Exile); var robot = Put(game, "Ornithopter"); Cast(game, "Dance of the Skywise"); Assert.True(Now(game, robot).Types.SetEquals(["Artifact", "Creature"]));
    }

    [Theory]
    [InlineData(1, Zone.Battlefield)]
    [InlineData(2, Zone.Hand)]
    public void Sister_Repentia_is_a_miracle_when_drawn_first(int draws, Zone where)
    {
        var game = Start(); var it = Top(game, "Sister Repentia"); if (draws == 2) Top(game, Bear); Only(game, "WB"); game.Draw(P0, draws); Settle(game); Assert.Equal(where, In(game, it)); if (where == Zone.Hand) return; Assert.Equal(0, Pool(game)); Dies(game, it); Assert.Equal((22, 2), (Life(game), Hand(game)));
    }

    [Fact]
    public void Armasaur_Guide_counts_three_attackers()
    {
        var game = Start(new Do("Idle")); var it = Put(game, "Armasaur Guide"); Foe(game); var idle = Mine(game, "Idle"); var three = new[] { Mine(game), Mine(game), Mine(game) }; Attack(game, three[0], three[1]); Assert.Equal(0, Counters(game, idle)); game.Emit(new CombatEnded()); Attack(game, three); Assert.Equal((1, true), (Counters(game, idle), Has(game, it, "Vigilance")));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Rapid_Rescue_takes_a_permanent_card_milled(bool yes, int held)
    {
        var us = new Do(yes: yes); var game = Start(us); Mine(game, "Old", zone: Zone.Graveyard); var bear = Top(game, Creature("New")); var bolt = Top(game, "Lightning Bolt"); Cast(game, "Rapid Rescue"); Assert.Equal((held, 22, Zone.Graveyard, yes ? Zone.Hand : Zone.Graveyard, 40), (Hand(game), Life(game), In(game, bolt), In(game, bear), Library(game))); Assert.DoesNotContain(us.Asked, x => x.Contains("Old") || x.Contains("Lightning"));
    }

    [Fact]
    public void Sphinx_of_Forgotten_Lore_lends_flashback_for_a_turn()
    {
        var us = new Do("Lightning Bolt|P1"); var game = Start(us); Next(game, P1); var it = Cast(game, "Sphinx of Forgotten Lore"); Next(game, P0); var bolt = Put(game, "Lightning Bolt", zone: Zone.Graveyard); var other = Put(game, "Shock", zone: Zone.Graveyard); Mine(game, "Dead", zone: Zone.Graveyard); Attack(game, it); Assert.DoesNotContain("Dead", us.Asked[0]);
        Only(game, "G"); Assert.Empty(Ways(game, bolt)); Only(game, "RR"); Assert.Empty(Ways(game, other)); CastIt(game, bolt); Assert.Equal((17, Zone.Exile, 1), (Life(game, P1), In(game, bolt), Pool(game)));
        var late = Put(game, "Lightning Bolt", zone: Zone.Graveyard); Attack(game, it); Next(game, P1); Mana(game); Assert.Empty(Ways(game, late));
    }

    [Fact]
    public void Elvish_Eulogist_counts_itself()
    {
        var game = Start(); var it = Put(game, "Elvish Eulogist"); Mine(game, "Elf", type: "Elf", zone: Zone.Graveyard); Mine(game, "Bear", zone: Zone.Graveyard); Put(game, "Mistwalker", zone: Zone.Graveyard); Foe(game, "Elf", type: "Elf", zone: Zone.Graveyard); Use(game, it); Assert.Equal(23, Life(game));
    }

    [Fact]
    public void Cruel_Entertainment_makes_each_the_others_puppeteer()
    {
        var (us, them) = (new Do(), new Do()); var game = Start(us, them); Foe(game); Mine(game); Cast(game, "Cruel Entertainment"); List<string> turns = []; foreach (var who in new[] { P1, P0, P1 }) { us.Asked.Clear(); them.Asked.Clear(); game.PlayTurn(who); turns.Add((us.Asked.Any(x => x.StartsWith("attack")) ? "us" : "") + (them.Asked.Any(x => x.StartsWith("attack")) ? "them" : "")); } Assert.Equal(["us", "them", "them"], turns);
    }

    [Fact]
    public void Benalish_Cavalry_flanks()
    {
        var game = Start(); var it = Put(game, "Benalish Cavalry"); var (a, b, c) = (Foe(game), Foe(game, "One", 1, 1), Put(game, "Benalish Cavalry", P1)); Attack(game, it); Block(game, (a, it), (b, it), (c, it)); Assert.Equal(("1/1", Zone.Graveyard, "2/2"), (PT(game, a), In(game, b), PT(game, c))); Next(game, P1); Assert.Equal("2/2", PT(game, a)); Attack(game, a); Block(game, (it, a)); Assert.Equal("2/2", PT(game, a));
    }

    [Theory]
    [InlineData(20, 13, false)]
    [InlineData(13, 20, false)]
    [InlineData(14, 14, true)]
    public void Peculiar_Lighthouse_looks_at_either_player(int mine, int theirs, bool tapped)
    {
        var game = Start(); game.Emit(new LifeChanged(P0, mine - 20, "test")); game.Emit(new LifeChanged(P1, theirs - 20, "test")); var it = Put(game, "Peculiar Lighthouse", zone: Zone.Hand); Lay(game, it); Assert.Equal(tapped, It(game, it).Tapped); if (tapped) game.Untap(it); Assert.Equal((1, 0, 1), (Ways(game, Put(game, "Opt", zone: Zone.Hand)).Count, Ways(game, Put(game, "Giant Growth", zone: Zone.Hand)).Count, Ways(game, Put(game, "Lightning Bolt", zone: Zone.Hand)).Count));
    }

    [Fact]
    public void Etched_Monstrosity_sheds_five_counters()
    {
        var game = Start(new Do("P1")); var it = Cast(game, "Etched Monstrosity"); Assert.Equal("5/5", PT(game, it)); Use(game, it); Assert.Equal(("10/10", 3, 0), (PT(game, it), Hand(game, P1), Hand(game))); Count(game, it, "-1/-1", 4); Mana(game); Assert.Empty(Abilities(game, it));
    }

    [Fact]
    public void Klothyss_Design_keeps_the_devotion_there_was()
    {
        var game = Start(); var a = Mine(game, cost: "{1}{G}"); var b = Mine(game, cost: "{G/U}{G/P}{2/G}"); Foe(game, cost: "{G}{G}{G}"); Cast(game, "Klothys's Design"); Assert.Equal(("6/6", "6/6"), (PT(game, a), PT(game, b))); Dies(game, b); Assert.Equal(("6/6", "2/2"), (PT(game, a), PT(game, Mine(game)))); Next(game, P1); Assert.Equal("2/2", PT(game, a));
    }

    [Fact]
    public void Vessel_of_Ephemera_becomes_two_Spirits()
    {
        var game = Start(); var it = Put(game, "Vessel of Ephemera"); Use(game, it); Assert.Equal((Zone.Graveyard, 2), (In(game, it), Tokens(game).Count)); Assert.All(Tokens(game), x => Assert.True(PT(game, x.Id) == "1/1" && Has(game, x.Id, "Flying") && Now(game, x.Id).Subtypes.Contains("Spirit") && Now(game, x.Id).Colors.SetEquals([Color.White])));
    }

    [Theory]
    [InlineData("Both", true, 1)]
    [InlineData("-1/-1", false, 0)]
    [InlineData("counter", true, 1)]
    public void Subtle_Strike_does_one_or_both(string says, bool lives, int counters)
    {
        var game = Start(new Do("Foe", says: says == "Both" ? null : says, no: says == "Both" ? null : "another")); var foe = Foe(game, "Foe", 1, 1); Cast(game, "Subtle Strike"); Assert.Equal(lives, In(game, foe) == Zone.Battlefield); if (lives) Assert.Equal((counters, says == "Both" ? "1/1" : "2/2"), (Counters(game, foe), PT(game, foe)));
    }

    [Theory]
    [InlineData(true, true, Zone.Graveyard)]
    [InlineData(true, false, Zone.Library)]
    [InlineData(false, true, Zone.Library)]
    public void Cynical_Loner_searches_if_it_survived(bool tapped, bool yes, Zone where)
    {
        var them = new Do(); var game = Start(new Do("Wanted", yes: yes), them); var it = Put(game, "Cynical Loner"); var card = Put(game, Creature("Wanted"), P0, Zone.Library); Foe(game, "Glim", type: "Glimmer"); Foe(game); Attack(game, it); Assert.Equal("Foe>Cynical Loner", Offered(game, them, true)); game.Emit(new CombatEnded()); if (tapped) game.Emit(new Tapped(it)); else game.Untap(it); Begin(game, Step.Main2); Assert.Equal(where, In(game, card));
    }

    [Fact]
    public void Verdant_Kraken_makes_a_land_creature_each_upkeep()
    {
        var game = Start(); Put(game, "Verdant Kraken"); var card = Put(game, "Giant Growth", zone: Zone.Hand); Next(game, P1, Step.Upkeep); Assert.Equal((1, 0), (Tokens(game).Count, Tokens(game, P1).Count)); var token = Tokens(game)[0].Id; Assert.Equal("3/3", PT(game, token)); Assert.True(Now(game, token).Types.SetEquals(["Land", "Creature"]) && Now(game, token).Subtypes.SetEquals(["Forest", "Tentacle"]) && Now(game, token).Colors.SetEquals([Color.Green]));
        game.Emit(new PoolEmptied(P0)); Assert.Empty(Ways(game, card)); game.Emit(new SummoningSicknessCleared(P0)); Assert.Single(Ways(game, card)); Next(game, P0, Step.Upkeep); Assert.Equal(2, Tokens(game).Count);
    }

    [Fact]
    public void Bot_Bashing_Time_exiles_whenever_it_dies_this_turn()
    {
        var game = Start(new Do("Foe")); var foe = Foe(game); Cast(game, "Bot Bashing Time"); Assert.Equal(Zone.Exile, In(game, foe)); foe = Foe(game, "Foe", 1, 9); Cast(game, "Bot Bashing Time"); Assert.Equal(6, Hurt(game, foe)); game.Destroy(foe); Settle(game); Assert.Equal(Zone.Exile, In(game, foe));
        foe = Foe(game, "Foe", 1, 9); Cast(game, "Bot Bashing Time"); Next(game, P1); Dies(game, foe); Assert.Equal(Zone.Graveyard, In(game, foe));
    }

    [Fact]
    public void Lost_in_the_Woods_loses_an_attacker_for_a_Forest()
    {
        var game = Start(); Put(game, "Lost in the Woods"); var (a, b) = (Foe(game, "A"), Foe(game, "B")); var bear = Top(game, Bear); var forest = Top(game, "Forest"); game.Emit(new TurnBegan(2, P1)); game.Emit(new Tapped(a)); Attack(game, a, b); Assert.Single(new[] { a, b }, x => It(game, x).Attacking); Assert.True(It(game, a).Tapped); Assert.Equal((40, 41), (game.P0().Library.IndexOf(forest), game.P0().Library.IndexOf(bear))); Clash(game); Assert.Equal(18, Life(game));
        var mine = Mine(game); Next(game, P0); Attack(game, mine); Assert.True(It(game, mine).Attacking);
    }

    [Fact]
    public void Stallion_of_Ashmouth_wants_four_types()
    {
        var game = Start(); var it = Put(game, "Stallion of Ashmouth"); Mana(game); foreach (var x in new[] { "Ornithopter", "Lightning Bolt", "Murder" }) Put(game, x, zone: Zone.Graveyard); Put(game, "Forest", P1, Zone.Graveyard); Assert.Empty(Abilities(game, it)); var land = Put(game, "Dryad Arbor", zone: Zone.Graveyard); Use(game, it); Assert.Equal("4/4", PT(game, it)); Mana(game); game.Take(Abilities(game, it)[0], P0); game.MoveToZone(land, Zone.Exile); Settle(game); Assert.Equal("5/5", PT(game, it));
    }

    [Fact]
    public void Stronghold_Overseer_sorts_by_shadow()
    {
        var them = new Do(); var game = Start(second: them); var it = Put(game, "Stronghold Overseer"); var dark = Put(game, "Dauthi Slayer", P1); var (a, b) = (Mine(game), Foe(game)); Use(game, it); Assert.Equal(("6/5", "3/2", "1/2", "1/2", "2/2"), (PT(game, it), PT(game, dark), PT(game, a), PT(game, b), PT(game, Mine(game)))); Attack(game, it); Assert.Equal("", Offered(game, them, true)); Next(game, P1); Assert.Equal(("5/5", "2/2"), (PT(game, it), PT(game, a)));
    }

    [Fact]
    public void Staff_of_the_Wild_Magus_gains_for_green_and_Forests()
    {
        var game = Start(); Mine(game); Put(game, "Staff of the Wild Magus"); Cast(game, "Giant Growth"); Assert.Equal(21, Life(game)); Cast(game, "Lightning Bolt"); Cast(game, Quick("Theirs"), P1); Assert.Equal(21, Life(game)); Put(game, "Taiga"); Settle(game); Assert.Equal(22, Life(game)); Put(game, "Forest", P1); Put(game, "Plains"); Settle(game); Assert.Equal(22, Life(game));
    }

    [Theory]
    [InlineData(true, 1, Zone.Library, 20)]
    [InlineData(false, 1, Zone.Graveyard, 19)]
    [InlineData(true, 0, Zone.Library, 20)]
    [InlineData(false, 0, Zone.Library, 20)]
    public void Tainted_Specter_hurts_for_a_discard(bool yes, int held, Zone where, int life)
    {
        var them = new Do(yes: yes); var game = Start(new Do("P1"), them); var it = Put(game, "Tainted Specter"); var foe = Foe(game); var card = held == 1 ? Foe(game, "Held", zone: Zone.Hand) : default; Use(game, it); if (held == 1) Assert.True(where == In(game, card), string.Join(";", them.Asked)); Assert.Equal((life, life, 20 - life), (Life(game), Life(game, P1), Hurt(game, foe))); if (yes && held == 1) Assert.Equal(card, game.State.Player(P1).Library[0]); Assert.Equal(0, Hand(game, P1)); game.Untap(it); Mana(game); Next(game, P1); Mana(game); Assert.Empty(Abilities(game, it));
    }

    [Fact]
    public void Greater_Harvester_takes_two_of_their_choice()
    {
        var game = Start(new Do(picks: "Mine"), new Do(picks: "B|C")); var it = Put(game, "Greater Harvester"); var mine = Mine(game); var foes = new[] { Foe(game, "A"), Foe(game, "B"), Foe(game, "C") }; Begin(game, Step.Upkeep, P1); Assert.Equal(Zone.Battlefield, In(game, mine)); Begin(game, Step.Upkeep); Assert.Equal((Zone.Graveyard, Zone.Battlefield), (In(game, mine), In(game, it))); Hit(game, it, P1, 5); Assert.Equal("Battlefield,Graveyard,Graveyard", Zones(game, foes)); Hit(game, it, P1, 5); Assert.Equal(Zone.Graveyard, In(game, foes[0])); Begin(game, Step.Upkeep); Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData(2, "RGG", Zone.Battlefield)]
    [InlineData(2, "RG", Zone.Battlefield)]
    [InlineData(2, "G", Zone.Graveyard)]
    [InlineData(0, "", Zone.Battlefield)]
    public void Oppressive_Will_asks_one_for_each_card_held(int held, string mana, Zone where)
    {
        var game = Start(new Do("Foe")); for (var i = 0; i < held; i++) Mine(game, "Held", zone: Zone.Hand); Foe(game, "Other", zone: Zone.Hand); var foe = Cast(game, Quick("Foe"), P1, settle: false); Only(game, mana, P1); Cast(game, "Oppressive Will"); Assert.Equal(where, In(game, foe));
    }

    [Fact]
    public void Myriad_Construct_breaks_up_again_though_it_is_gone()
    {
        var game = Start(new Do("Myriad Construct")); var it = Put(game, "Myriad Construct"); Cast(game, "Giant Growth", settle: false); game.CheckStateAndTriggers(); Cast(game, "Giant Growth"); Assert.Equal((Zone.Graveyard, 8), (In(game, it), Tokens(game).Count));
    }

    [Fact]
    public void Brallins_target_may_leave_Shabraz()
    {
        var game = Start(new Do("P1"), new Do(yes: false)); var shark = Put(game, "Shabraz, the Skyshark", P1, Zone.Library); Enter(game, "Brallin, Skyshark Rider"); Assert.Equal(Zone.Library, In(game, shark));
    }

    [Fact]
    public void A_Clone_of_Ojer_Kaslem_stays_dead()
    {
        var game = Start(new Do("Ojer Kaslem, Deepest Growth|Ojer Kaslem, Deepest Growth // Temple of Cultivation")); Put(game, "Ojer Kaslem, Deepest Growth // Temple of Cultivation", P1); var it = Cast(game, "Clone"); Assert.Equal("6/5", PT(game, it)); Dies(game, it); Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Cynical_Loner_untapped_in_time_finds_nothing()
    {
        var game = Start(new Do("Wanted")); var it = Put(game, "Cynical Loner"); var card = Put(game, Creature("Wanted"), P0, Zone.Library); game.Emit(new Tapped(it)); game.Emit(new StepBegan(Step.Main2, P0)); game.CheckStateAndTriggers(); Assert.Single(game.State.Stack); game.Untap(it); Settle(game); Assert.Equal(Zone.Library, In(game, card));
    }

    [Fact]
    public void Nim_Deathmantle_is_paid_for_nothing_when_the_card_is_gone()
    {
        var game = Start(); var mantle = Put(game, "Nim Deathmantle"); var old = Mine(game, "Old"); game.Emit(new Attached(mantle, old)); var it = Mine(game, "It"); Mana(game); game.MoveToZone(it, Zone.Graveyard); game.CheckStateAndTriggers(); game.MoveToZone(it, Zone.Exile); Settle(game); Assert.Equal(old, It(game, mantle).AttachedTo);
    }

    [Fact]
    public void Nim_Deathmantle_brings_two_back_for_eight()
    {
        var game = Start(); var mantle = Put(game, "Nim Deathmantle"); var (a, b) = (Mine(game, "A"), Mine(game, "B")); Mana(game); game.MoveToZone(a, Zone.Graveyard); game.MoveToZone(b, Zone.Graveyard); Settle(game); Assert.Equal("Battlefield,Battlefield", Zones(game, a, b)); Assert.Equal(12, Pool(game)); Assert.Contains(It(game, mantle).AttachedTo.Value, new[] { a, b });
    }

    [Fact]
    public void Lost_in_the_Woods_guards_your_planeswalker()
    {
        var game = Start(second: new Do(at: "Mu Yanling, Sky Dancer")); Put(game, "Lost in the Woods"); Loyal(game, Put(game, "Mu Yanling, Sky Dancer"), 3); var a = Foe(game, "A"); Top(game, "Forest"); game.Emit(new TurnBegan(2, P1)); game.Emit(new SummoningSicknessCleared(P1)); Assert.Equal("A>Mu Yanling, Sky Dancer", Declared(game)); Assert.False(It(game, a).Attacking);
    }

    [Fact]
    public void Superior_Spider_Man_takes_the_counters_that_come_with_the_card()
    {
        var game = Start(new Do("Etched Monstrosity")); var card = Put(game, "Etched Monstrosity", P0, Zone.Graveyard); Put(game, "Glorious Anthem"); Put(game, "Glorious Anthem"); var it = Cast(game, "Superior Spider-Man"); Assert.Equal((Zone.Exile, "1/1", 5), (In(game, card), PT(game, it), Counters(game, it, "-1/-1")));
    }

    // Others of the same shapes.

    [Fact]
    public void Muse_Vortex_casts_one_of_them()
    {
        var game = Start(new Do("P1", number: 3)); var (a, b) = (Top(game, "Lightning Bolt"), Top(game, "Shock")); Cast(game, "Muse Vortex"); Assert.Equal(1, new[] { a, b }.Count(x => In(game, x) == Zone.Graveyard)); Assert.Equal(1, new[] { a, b }.Count(x => In(game, x) == Zone.Hand)); Assert.True(Life(game, P1) is 17 or 18);
    }

    [Fact]
    public void Serpents_Soul_Jar_lets_you_say_which_as_you_cast_it()
    {
        var game = Start(); var jar = Put(game, "Serpent's Soul-Jar"); var (a, b) = (Mine(game, "A", type: "Elf"), Mine(game, "B", type: "Elf")); Dies(game, a); Dies(game, b); Assert.Equal("Exile,Exile", Zones(game, a, b)); Use(game, jar); Mana(game); Assert.Equal((1, 1), (Ways(game, a).Count, Ways(game, b).Count)); CastIt(game, b); Mana(game); Assert.Equal((Zone.Battlefield, 0), (In(game, b), Ways(game, a).Count));
    }

    [Fact]
    public void Shades_Breath_makes_them_black_only()
    {
        var game = Start(); var it = Mine(game); Cast(game, "Shade's Breath"); Assert.True(Now(game, it).Colors.SetEquals([Color.Black]) && Now(game, it).Subtypes.SetEquals(["Shade"]) && Now(game, it).IsCreature); Use(game, it); Assert.Equal("3/3", PT(game, it)); Next(game, P1); Assert.True(Now(game, it).Colors.SetEquals([Color.Green]));
    }

    [Fact]
    public void Arc_Lightning_of_one_each_stays_so()
    {
        var game = Start(new Do("A|B|P1")); var (a, b) = (Foe(game, "A"), Foe(game, "B")); Cast(game, "Arc Lightning", settle: false); game.MoveToZone(a, Zone.Exile); Settle(game); Assert.Equal((1, 19), (Hurt(game, b), Life(game, P1)));
    }

    [Fact]
    public void Master_of_the_Veil_turns_a_megamorph_down()
    {
        var game = Start(new Do("Gudul Lurker")); var master = Put(game, "Master of the Veil"); var it = Put(game, "Gudul Lurker"); game.Emit(new TurnedFace(master, true)); game.Emit(new TurnedFace(master, false)); Settle(game); Assert.True(It(game, it).FaceDown);
    }

    [Fact]
    public void Krang_and_Shredder_cast_one_card_free()
    {
        var us = new Do(); var game = Start(us); var it = Put(game, "Krang & Shredder"); foreach (var x in new[] { "A", "B", "C" }) { Top(game, Creature(x), P1); Top(game, Creature(x), P0); } Attack(game, it); Settle(game); game.Emit(new CombatEnded()); Attack(game, it); Dies(game, Mine(game, "Gone")); var exiled = game.State.Objects.Values.Where(x => x.Zone == Zone.Exile).Select(x => x.Id).ToList(); Assert.True(exiled.Count > 1, "exiled " + exiled.Count); Begin(game, Step.End); Assert.Equal(1, exiled.Count(x => In(game, x) == Zone.Battlefield));
    }
}
