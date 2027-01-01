using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Plays of cards whose line is written by hand, a hundred taken at random from those on cards some test names. What must happen is taken from the card and the rules.</summary>
public sealed class HandWrittenLinesTests3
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

        /// <summary>Says no to all, from now on.</summary>
        public bool Refuse;

        readonly List<string> _says = says?.Split('|').ToList() ?? [];

        static string NameOf(GameState state, TargetRef x) => x.IsPlayer ? "P" + x.Player.Value.Value : state.Object(x.Object.Value)?.Card.Name;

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
                    return new DecisionResponse(Yes: yes && !Refuse && (no is null || !asked.Prompt.Contains(no, StringComparison.OrdinalIgnoreCase)));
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
    static Game Beside(params string[] outside)
    {
        var game = Game.Start([new Deck("A", [.. Enumerable.Repeat(Cards.Basic("Forest"), 40)], [.. outside.Select(Named)]), new Deck("B", [.. Enumerable.Repeat(Cards.Basic("Plains"), 40)], null)], [new Do(), new Do()], 1);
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

    [Fact]
    public void Sanctifier_exiles_what_lies_in_both_graveyards()
    {
        var game = Start();
        var ids = new[] { ("{R}", P0), ("{B}", P1), ("{U}{R}", P1), ("{G}", P0), ("{3}", P1) }.Select(x => Put(game, Creature("Dead", cost: x.Item1), x.Item2, Zone.Graveyard)).ToArray();
        Enter(game, "Sanctifier en-Vec");
        Assert.Equal("Exile,Exile,Exile,Graveyard,Graveyard", Zones(game, ids));
    }

    [Fact]
    public void Lavinia_counts_the_X_of_a_spell()
    {
        var game = Start(new Do("P1", number: 5));
        Put(game, "Lavinia, Azorius Renegade", P1);
        Put(game, "Mountain"); Put(game, "Mountain");
        var ball = Put(game, "Fireball", P0, Zone.Hand);
        Mana(game); game.Emit(new PriorityGiven(P0));
        var cast = game.LegalActions(P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == ball);
        if (cast is not null) { game.Take(cast, P0); Settle(game); }
        Assert.InRange(Life(game, P1), 19, 20);
    }

    [Theory]
    [InlineData(2, false, true)]
    [InlineData(1, false, false)]
    [InlineData(2, true, true)]
    public void Kytheon_is_transformed_after_an_attack_of_three(int others, bool dead, bool turned)
    {
        var game = Start();
        var it = Put(game, "Kytheon, Hero of Akros // Gideon, Battle-Forged");
        var with = Enumerable.Range(0, others).Select(_ => Put(game, Bear, P0)).ToArray();
        Attack(game, [it, .. with]);
        if (dead) Dies(game, with[0]);
        Begin(game, Step.EndCombat);
        Assert.Equal((Zone.Battlefield, turned, turned ? 3 : 0), (In(game, it), game.State.Object(it).Transformed, Counters(game, it, "loyalty")));
    }

    [Fact]
    public void Kytheon_doesnt_count_what_came_attacking()
    {
        var game = Start();
        var it = Put(game, "Kytheon, Hero of Akros // Gideon, Battle-Forged");
        Attack(game, it, Put(game, "Ainok Strike Leader"));
        Assert.True(Assert.Single(Tokens(game)).Attacking);
        Begin(game, Step.EndCombat);
        Assert.False(game.State.Object(it).Transformed);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Jeweled_Amulet_notes_the_type_of_mana(bool colorless)
    {
        var game = Start();
        var it = Put(game, "Jeweled Amulet");
        game.Emit(new ManaAdded(P0, colorless ? null : Color.Red, 1)); game.Emit(new ManaAdded(P1, Color.Green, 1));
        game.Take(Abilities(game, it).First(x => x.Index == 0), P0); Settle(game);
        Assert.Equal((0, 1), (Pool(game), Counters(game, it, "charge")));
        Next(game, P0); game.Emit(new Untapped(it)); game.Emit(new PoolEmptied(P0));
        game.Take(Abilities(game, it).Single(), P0); Settle(game);
        Assert.Equal((1, colorless ? 1 : 0, colorless ? 0 : 1, 0), (Pool(game), game.P0().Pool.Colorless, game.P0().Pool.Of(Color.Red), Counters(game, it, "charge")));
    }

    [Fact]
    public void Flesh_Duplicate_vanishes_after_three_upkeeps()
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe", 3, 4), P1);
        var it = Enter(game, "Flesh Duplicate");
        Assert.Equal(("3/4", 3), (PT(game, it), Counters(game, it, "time")));
        for (var i = 0; i < 3; i++) { Assert.Equal(Zone.Battlefield, In(game, it)); Next(game, P1, Step.Upkeep); Next(game, P0, Step.Upkeep); }
        Assert.Equal("Graveyard,Battlefield", Zones(game, it, foe));
    }

    [Fact]
    public void Flesh_Duplicate_neednt_copy()
    {
        var game = Start(new Do(yes: false));
        Put(game, Creature("Foe", 3, 4), P1);
        Assert.Equal(Zone.Graveyard, In(game, Enter(game, "Flesh Duplicate")));
    }

    [Fact]
    public void Summary_Dismissal_exiles_even_what_cant_be_countered()
    {
        var game = Start();
        Next(game, P1);
        var tyrant = Cast(game, "Carnage Tyrant", P1, settle: false); var mine = Cast(game, "Lightning Bolt", settle: false);
        var it = Cast(game, "Summary Dismissal");
        Assert.Equal(("Exile,Exile,Graveyard", 20, 20), (Zones(game, tyrant, mine, it), Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Power_Sink_leaves_one_who_pays_alone(bool pays)
    {
        var game = Start(new Do(number: 2), new Do(yes: pays));
        var land = Put(game, "Plains", P1);
        Next(game, P1);
        var spell = Cast(game, "Carnage Tyrant", P1, settle: false);
        var pool = Pool(game, P1);
        Cast(game, "Power Sink");
        Assert.Equal((Zone.Battlefield, !pays, pays ? pool - 2 : 0), (In(game, spell), game.State.Object(land).Tapped, Pool(game, P1)));
    }

    [Theory]
    [InlineData("Forest,Three", "Three")]
    [InlineData("Four,Four", "Four")]
    [InlineData("Forest", "")]
    public void Distended_Mindbender_takes_what_there_is(string hand, string taken)
    {
        var game = Start(second: new Do());
        foreach (var x in hand.Split(',')) Put(game, x == "Forest" ? Named(x) : Creature(x, cost: x == "Four" ? "{4}" : "{3}"), P1, Zone.Hand);
        Cast(game, "Distended Mindbender");
        Assert.Equal(taken, string.Join(",", game.P1().Graveyard.Select(x => game.State.Object(x).Card.Name)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Doom_Foretold_may_be_the_sacrifice_itself(bool other)
    {
        var game = Start(new Do("Test Bear"));
        var it = Put(game, "Doom Foretold"); Put(game, "Forest");
        var bear = other ? Put(game, Bear, P0) : default;
        Begin(game, Step.Upkeep);
        Assert.Equal((other ? Zone.Battlefield : Zone.Graveyard, 20, 0, 0), (In(game, it), Life(game), Hand(game), Tokens(game).Count));
        if (other) Assert.Equal(Zone.Graveyard, In(game, bear));
    }

    [Fact]
    public void Doom_Foretold_isnt_fed_by_tokens_or_lands()
    {
        var game = Start();
        var it = Put(game, "Doom Foretold"); Put(game, "Plains", P1); Put(game, Bear with { IsToken = true }, P1);
        Begin(game, Step.Upkeep, P1);
        Assert.Equal((Zone.Graveyard, 22, 18, 1, "2/2", 2), (In(game, it), Life(game), Life(game, P1), Hand(game), PT(game, Tokens(game).Single().Id), game.State.Battlefield.Count(x => x.Controller == P1)));
    }

    [Fact]
    public void Laezel_adds_one_of_each_kind()
    {
        var game = Start(new Do("Test Bear"));
        var bear = Put(game, Bear, P0); Put(game, "Lae'zel, Vlaakith's Champion");
        Cast(game, "Unexpected Fangs");
        Assert.Equal((2, 2), (Counters(game, bear), Counters(game, bear, "lifelink")));
    }

    [Fact]
    public void Laezel_adds_to_you_and_to_a_planeswalkers_loyalty()
    {
        var game = Start();
        Put(game, "Lae'zel, Vlaakith's Champion");
        Cast(game, "Servant of the Conduit");
        Assert.Equal(3, game.P0().Energy);
        var ajani = Cast(game, "Ajani Goldmane");
        Assert.Equal(5, Counters(game, ajani, "loyalty"));
        game.Take(Abilities(game, ajani).First(x => x.Index == 0), P0); Settle(game);
        Assert.Equal(7, Counters(game, ajani, "loyalty"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Laezel_leaves_theirs_and_what_they_put_alone(bool theyPut)
    {
        var game = Start(new Do("Foe"), new Do("Mine"));
        Put(game, "Lae'zel, Vlaakith's Champion");
        var mine = Put(game, Creature("Mine", 2, 9), P0); var foe = Put(game, Creature("Foe", 2, 9), P1);
        Cast(game, "Battlegrowth", theyPut ? P1 : P0);
        Assert.Equal(theyPut ? (1, 0) : (0, 1), (Counters(game, mine), Counters(game, foe)));
    }

    [Fact]
    public void Circling_Vultures_are_discarded_in_their_turn()
    {
        var game = Start();
        Next(game, P1);
        var it = Put(game, "Circling Vultures", P0, Zone.Hand);
        game.Take(Abilities(game, it).Single(), P0);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Circling_Vultures_discard_is_no_ability()
    {
        var game = Start();
        var it = Put(game, "Circling Vultures", P0, Zone.Hand);
        game.Take(Abilities(game, it).Single(), P0);
        Assert.Empty(game.State.Stack);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Nick_Fury_puts_one_of_the_top_seven(bool takes)
    {
        var game = Start(new Do("Smuggler's Copter|Bonesplitter", no: takes ? null : "battlefield"));
        var it = Put(game, "Nick Fury, Agent of S.H.I.E.L.D.");
        var deep = Top(game, Bear);
        for (var i = 0; i < 4; i++) Top(game, "Forest");
        var bear = Top(game, Bear); var copter = Top(game, "Smuggler's Copter"); var axe = Top(game, "Bonesplitter");
        Use(game, it);
        Assert.Equal((2, takes ? "Battlefield,Library,Library" : "Library,Library,Library"), (Counters(game, it), Zones(game, copter, axe, bear)));
        Assert.Equal(deep, game.P0().Library[0]);
        Assert.All(new[] { axe, bear }, x => Assert.Contains(x, game.P0().Library.TakeLast(7)));
        Assert.Empty(Abilities(game, it));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Nick_Furys_power_up_is_cheaper_as_he_comes(bool fresh, int ways)
    {
        var game = Start();
        var it = Put(game, "Nick Fury, Agent of S.H.I.E.L.D.", P0, Zone.Hand);
        game.MoveToZone(it, Zone.Battlefield, P0); Settle(game);
        if (!fresh) Next(game, P0);
        game.Emit(new PoolEmptied(P0));
        foreach (var color in Colors.All.Where(x => x != Color.White)) game.Emit(new ManaAdded(P0, color, 1));
        Assert.Equal(ways, Abilities(game, it).Count);
    }

    [Theory]
    [InlineData("Prodigal Sorcerer", P0Graveyard, true)]
    [InlineData("Lightning Bolt", P0Graveyard, false)]
    [InlineData("Test Bear", P0Battlefield, false)]
    [InlineData("Wasteland", P0Battlefield, false)]
    [InlineData("Prodigal Sorcerer", P1Battlefield, false)]
    public void The_Enigma_Jewel_wants_nonlands_with_activated_abilities(string fourth, string where, bool crafts)
    {
        var game = Start(new Do("Prodigal Sorcerer"));
        var it = Put(game, "The Enigma Jewel // Locus of Enlightenment");
        for (var i = 0; i < 3; i++) Put(game, "Prodigal Sorcerer");
        Put(game, fourth == "Test Bear" ? Bear : Named(fourth), where == P1Battlefield ? P1 : P0, where == P0Graveyard ? Zone.Graveyard : Zone.Battlefield);
        Mana(game);
        Assert.Equal(crafts, Abilities(game, it).Any(x => x.Text.Contains("craft", StringComparison.OrdinalIgnoreCase)));
    }

    const string P0Graveyard = "graveyard", P0Battlefield = "battlefield", P1Battlefield = "theirs";

    [Fact]
    public void Hypergenesis_goes_on_for_the_other_player_alone()
    {
        var game = Start();
        var theirs = Enumerable.Range(0, 3).Select(_ => Put(game, Bear, P1, Zone.Hand)).ToArray();
        var it = Put(game, "Hypergenesis", P0, Zone.Exile);
        game.Emit(new PermissionGranted(new PlayPermission(it, P0, game.State.Object(it).ZoneChangeCount, game.State.Turn, Free: true)));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == it), P0); Settle(game);
        Assert.Equal("Battlefield,Battlefield,Battlefield", Zones(game, theirs));
    }

    [Fact]
    public void Celestial_Reunion_beholds_one_in_hand_and_one_on_the_battlefield()
    {
        var agent = new Do("Elf A|Elf B|Found", number: 2, says: "Elf");
        var game = Start(agent);
        Put(game, Creature("Elf A", type: "Elf"), P0); var held = Put(game, Creature("Elf B", type: "Elf"), P0, Zone.Hand);
        var found = Top(game, Creature("Found", type: "Elf"));
        Cast(game, "Celestial Reunion");
        Assert.True((In(game, found), In(game, held)) == (Zone.Battlefield, Zone.Hand), string.Join("\n", agent.Asked));
    }

    [Theory]
    [InlineData(null, "Foe>P0")]
    [InlineData("Nahiri, the Unforgiving", "Foe>P0")]
    public void Nahiri_makes_it_attack_a_player(string at, string made)
    {
        var them = new Do(home: at is null, at: at);
        var game = Start(new Do("Foe"), them);
        var nahiri = Put(game, "Nahiri, the Unforgiving"); Loyal(game, nahiri, 5);
        Put(game, Creature("Foe"), P1);
        game.Take(Abilities(game, nahiri).First(x => x.Text.Contains("attacks")), P0); Settle(game);
        Next(game, P1);
        Assert.Equal(made, Declared(game));
    }

    [Fact]
    public void Nahiris_demand_ends_with_her_next_turn()
    {
        var game = Start(new Do("Foe"), new Do(home: true));
        var nahiri = Put(game, "Nahiri, the Unforgiving"); Loyal(game, nahiri, 5);
        var foe = Put(game, Creature("Foe"), P1);
        game.Take(Abilities(game, nahiri).First(x => x.Text.Contains("attacks")), P0); Settle(game);
        Next(game, P1); Next(game, P0); Next(game, P1);
        Assert.Equal("", Declared(game));
    }

    [Fact]
    public void Wall_of_Stolen_Identity_neednt_copy()
    {
        var game = Start(new Do(yes: false));
        var foe = Put(game, Creature("Foe"), P1);
        Assert.Equal((Zone.Graveyard, false), (In(game, Enter(game, "Wall of Stolen Identity")), game.State.Object(foe).Tapped));
    }

    [Fact]
    public void Unstable_Glyphbridge_lets_you_choose_theirs()
    {
        var game = Start(new Do("Weak|Mine"));
        var ids = new[] { Put(game, Creature("Strong"), P1), Put(game, Creature("Weak", 0, 1), P1), Put(game, Creature("Mine"), P0), Put(game, Creature("Other"), P0) };
        Cast(game, "Unstable Glyphbridge // Sandswirl Wanderglyph");
        Assert.Equal("Graveyard,Battlefield,Battlefield,Graveyard", Zones(game, ids));
    }

    [Fact]
    public void Mana_Maze_looks_at_the_last_spell_of_the_turn_only()
    {
        var game = Start();
        Put(game, "Mana Maze");
        var theirs = Put(game, Spell("Theirs", "{G}"), P1, Zone.Hand); var two = Put(game, Spell("Two", "{G}{R}"), P0, Zone.Hand);
        Cast(game, Bear);
        Assert.False(CanCast(game, theirs, P1) || CanCast(game, two));
        Cast(game, Creature("Golem", cost: "{3}"));
        Assert.True(CanCast(game, theirs, P1) && CanCast(game, two));
        Cast(game, Bear);
        Assert.False(CanCast(game, theirs, P1));
        Next(game, P1);
        Assert.True(CanCast(game, theirs, P1));
    }

    [Fact]
    public void Library_of_Leng_is_for_your_cards()
    {
        var game = Start(new Do("P1"));
        Put(game, "Library of Leng");
        var theirs = new[] { Put(game, Bear, P1, Zone.Hand), Put(game, Bear, P1, Zone.Hand) };
        Cast(game, "Mind Rot");
        Assert.Equal("Graveyard,Graveyard", Zones(game, theirs));
    }

    [Theory]
    [InlineData("exchanged", 20, 17, 1)]
    [InlineData("declined", 17, 20, 0)]
    [InlineData("gone", 17, 20, 0)]
    public void Perplexing_Chimera_turns_a_bolt_around(string how, int mine, int theirs, int holder)
    {
        var game = Start(new Do("P1", yes: how != "declined"), new Do("P0"));
        var it = Put(game, "Perplexing Chimera");
        Cast(game, "Lightning Bolt", P1, settle: false);
        game.CheckStateAndTriggers();
        if (how == "gone") game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal((mine, theirs), (Life(game), Life(game, P1)));
        if (how != "gone") Assert.Equal(holder, game.State.Object(it).Controller.Value);
    }

    [Fact]
    public void Perplexing_Chimera_gone_takes_no_creature_spell()
    {
        var game = Start();
        var it = Put(game, "Perplexing Chimera");
        Next(game, P1);
        var bear = Cast(game, Bear, P1, settle: false);
        game.CheckStateAndTriggers();
        game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal(P1, game.State.Object(bear).Controller);
    }

    [Fact]
    public void Perplexing_Chimera_stays_when_the_spell_is_gone()
    {
        var game = Start();
        var it = Put(game, "Perplexing Chimera");
        Next(game, P1);
        var bear = Cast(game, Bear, P1, settle: false);
        game.CheckStateAndTriggers();
        Assert.Equal(2, game.State.Stack.Count);
        game.CounterSpell(bear);
        Settle(game);
        Assert.Equal((P0, Zone.Graveyard), (game.State.Object(it).Controller, In(game, bear)));
    }

    [Fact]
    public void Espers_to_Magicite_leaves_no_creature_types()
    {
        var game = Start(new Do("Serra Angel"));
        Put(game, "Serra Angel", P1, Zone.Graveyard); Put(game, "Hill Giant", P0, Zone.Graveyard);
        Cast(game, "Espers to Magicite");
        var it = Assert.Single(Tokens(game));
        Assert.Equal(("Serra Angel", 0, 2), (it.Card.Name, Now(game, it.Id).Subtypes.Count, game.P0().Graveyard.Count));
    }

    [Fact]
    public void Shadow_the_Hedgehog_doesnt_help_them()
    {
        var game = Start();
        Put(game, "Shadow the Hedgehog"); Put(game, "Mind Stone", P1);
        var bolt = Put(game, "Lightning Bolt", P0, Zone.Hand);
        var rock = Put(game, Spell("Rock", "{1}"), P1, Zone.Hand);
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == rock), P1);
        Assert.True(CanCast(game, bolt));
    }

    [Theory]
    [InlineData("first")]
    [InlineData("second")]
    public void Lara_Croft_plays_one_of_those_she_has_found_this_turn(string which)
    {
        var agent = new Do("Relic");
        var game = Start(agent);
        var lara = Put(game, "Lara Croft, Tomb Raider");
        var old = Put(game, Thing("Old", "{1}", "Artifact") with { Supertypes = ["Legendary"] }, P0, Zone.Exile); Count(game, old, "discovery", 1);
        var relic = Put(game, Thing("Relic", "{1}", "Artifact") with { Supertypes = ["Legendary"] }, P1, Zone.Graveyard);
        Attack(game, lara);
        Begin(game, Step.Main2);
        Assert.Equal((Zone.Exile, true, true), (In(game, relic), CanCast(game, old), CanCast(game, relic)));
        var (taken, left) = which == "first" ? (old, relic) : (relic, old);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == taken), P0); Settle(game);
        Assert.Equal((Zone.Battlefield, false), (In(game, taken), CanCast(game, left)));
    }

    [Fact]
    public void Lara_Croft_plays_a_found_land_this_turn_only()
    {
        var game = Start(new Do("Ruin"));
        var lara = Put(game, "Lara Croft, Tomb Raider");
        var ruin = Put(game, Named("Forest") with { Name = "Ruin", Supertypes = ["Legendary"] }, P1, Zone.Graveyard);
        Attack(game, lara);
        Begin(game, Step.Main2);
        Assert.True(CanCast(game, ruin));
        Next(game, P1); Next(game, P0);
        Assert.False(CanCast(game, ruin));
    }

    [Theory]
    [InlineData(2, "P1", "Battlefield,Hand")]
    [InlineData(2, "P0", "Hand,Battlefield")]
    [InlineData(0, "P1", "Battlefield,Battlefield")]
    public void Multiple_Choice_has_the_chosen_player_return_their_own(int x, string who, string where)
    {
        var agent = new Do(who + "|Mine|Foe", number: x, says: who == "P1" ? "B" : "A");
        var game = Start(agent);
        var ids = new[] { Put(game, Creature("Mine"), P0), Put(game, Creature("Foe"), P1) };
        Cast(game, "Multiple Choice");
        Assert.True((where, 0) == (Zones(game, ids), Tokens(game).Count), Zones(game, ids) + "\n" + string.Join("\n", agent.Asked));
    }

    [Fact]
    public void Alandras_X_is_fixed_as_it_resolves()
    {
        var game = Start();
        var it = Put(game, "Alandra, Sky Dreamer");
        Next(game, P1);
        for (var i = 0; i < 5; i++) { game.Draw(P0, 1); Settle(game); }
        var drake = Tokens(game).Single().Id;
        Assert.Equal("7/7", PT(game, drake));
        game.Discard(P0, game.P0().Hand[0], P0);
        Assert.Equal("7/7", PT(game, drake));
        Next(game, P0);
        Assert.Equal("2/2", PT(game, drake));
    }

    [Fact]
    public void Solar_Array_waits_for_an_artifact()
    {
        var game = Start();
        var it = Put(game, "Solar Array");
        Tap(game, it, Color.Green);
        Cast(game, Bear);
        game.Emit(new PoolEmptied(P0));
        var rock = Put(game, Thing("Rock", "{3}", "Artifact"), P0, Zone.Hand);
        foreach (var color in new[] { Color.Red, Color.Blue, Color.Blue }) game.Emit(new ManaAdded(P0, color, 1));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == rock), P0); Settle(game);
        Assert.Equal((2, 0), (Counters(game, rock, "charge"), Counters(game, rock)));
    }

    [Theory]
    [InlineData("A|B|Foe|Real", 2)]
    [InlineData("", 0)]
    public void Battle_for_Bretagard_copies_one_of_each_name(string wants, int more)
    {
        var agent = new Do(wants, few: true);
        var game = Start(agent);
        var it = Put(game, "Battle for Bretagard"); Settle(game);
        foreach (var x in Tokens(game)) game.MoveToZone(x.Id, Zone.Exile);
        foreach (var x in new[] { "A", "A", "B" }) Put(game, Creature(x) with { IsToken = true }, P0);
        Put(game, Creature("Foe") with { IsToken = true }, P1); Put(game, Creature("Real"), P0);
        Settle(game);
        Assert.Equal(3, Tokens(game).Count);
        game.Emit(new CountersChanged(it, "lore", 3 - Counters(game, it, "lore")));
        // Chapter II, passed over with it, makes its elf as well.
        Settle(game);
        var made = string.Join(",", Tokens(game).Select(x => x.Card.Name).Where(x => x.Length == 1).Order());
        Assert.True(made == (more == 2 ? "A,A,A,B,B" : "A,A,B"), made + "\n" + string.Join("\n", agent.Asked));
    }

    [Fact]
    public void Luck_Bobblehead_wins_with_seven_sixes()
    {
        var (won, not) = (0, 0);
        for (var round = 0; round < 60 && (won == 0 || not < 10); round++)
        {
            var game = Start();
            for (var i = 0; i < round; i++) game.Rng.Next(6);
            var it = Put(game, "Luck Bobblehead");
            for (var i = 0; i < 41; i++) Put(game, Thing("Head", "{1}", "Artifact") with { Subtypes = ["Bobblehead"] }, P0);
            Mana(game);
            game.Take(Abilities(game, it).MaxBy(x => x.Index), P0); Settle(game);
            Assert.Equal(42, game.LastDice.Count);
            Assert.Equal(game.LastDice.Count(x => x == 6) == 7, game.State.Winner == P0);
            if (game.State.Winner is null) not++; else won++;
        }
        Assert.True(won > 0 && not > 0);
    }

    [Theory]
    [InlineData("Lightning Bolt", true, "Graveyard", 17)]
    [InlineData("Lightning Bolt", false, "Exile", 20)]
    [InlineData("Forest", true, "Exile", 20)]
    public void Alaundo_casts_what_has_waited(string card, bool yes, string where, int life)
    {
        var game = Start(new Do(card + "|P1", yes: yes));
        var it = Put(game, "Alaundo the Seer");
        var held = Put(game, card, P0, Zone.Hand);
        Top(game, Bear);
        Use(game, it);
        Assert.Equal((Zone.Exile, card == "Forest" ? 0 : 1), (In(game, held), Counters(game, held, "time")));
        // The next use takes the counter off.
        Put(game, Bear, P0, Zone.Hand);
        game.Emit(new Untapped(it));
        Top(game, Bear);
        Use(game, it);
        Assert.Equal((where, life), (In(game, held).ToString(), Life(game, P1)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Mythos_of_Snapdax_leaves_the_lands_and_one_of_each(bool redBlack)
    {
        var game = Start(new Do("Keep"), new Do("Their"));
        void Side(PlayerId who, string first, string second)
        {
            foreach (var type in new[] { "Artifact", "Creature", "Enchantment" }) foreach (var name in new[] { first, second }) Put(game, Thing(name, "{1}", type), who);
            Put(game, "Forest", who); Put(game, "Forest", who);
        }
        Side(P0, "Keep", "Lose"); Side(P1, redBlack ? "Keep" : "Their", "Lose");
        var it = Put(game, "Mythos of Snapdax", P0, Zone.Hand);
        foreach (var color in redBlack ? new[] { Color.White, Color.White, Color.Black, Color.Red } : [Color.White, Color.White, Color.Red, Color.Red]) game.Emit(new ManaAdded(P0, color, 1));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == it), P0); Settle(game);
        Assert.Equal((3, 0, 2), (On(game, "Keep"), On(game, "Lose"), On(game, "Forest")));
        Assert.Equal((3, 0, 2), (On(game, redBlack ? "Keep" : "Their", P1), On(game, "Lose", P1), On(game, "Forest", P1)));
    }

    [Theory]
    [InlineData("Remove", 1)]
    [InlineData("Put", 3)]
    public void Jhoiras_Timebug_winds_a_permanent(string says, int left)
    {
        var agent = new Do("Clock", says: says);
        var game = Start(agent);
        var it = Put(game, "Jhoira's Timebug");
        var clock = Put(game, Thing("Clock", "{1}", "Artifact"), P0); Count(game, clock, "time", 2);
        Use(game, it);
        Assert.True(left == Counters(game, clock, "time"), string.Join("\n", agent.Asked));
    }

    [Fact]
    public void Psychic_Surgery_may_leave_both()
    {
        var game = Start(new Do(no: "exile"));
        Put(game, "Psychic Surgery");
        game.Shuffle(P0); game.CheckStateAndTriggers();
        Assert.Empty(game.State.Stack);
        game.Shuffle(P1); game.CheckStateAndTriggers();
        Assert.Single(game.State.Stack);
        var top = game.P1().Library.Take(2).OrderBy(x => x.Value).ToList();
        Settle(game);
        Assert.Equal((40, true), (Library(game, P1), top.SequenceEqual(game.P1().Library.Take(2).OrderBy(x => x.Value))));
    }

    [Fact]
    public void Enduring_Angel_copied_cant_transform_and_loses()
    {
        var game = Start(new Do("Enduring Angel"));
        Put(game, "Enduring Angel // Angelic Enforcer", P1);
        var clone = Enter(game, "Clone");
        Assert.Equal("Enduring Angel", game.State.Object(clone).Card.Name.Split(" // ")[0]);
        game.ChangeLife(P0, -25, "lose"); Settle(game);
        Assert.True(game.State.Player(P0).Lost);
    }

    [Theory]
    [InlineData(0, 1, 1)]
    [InlineData(0, 0, 0)]
    [InlineData(1, 1, 0)]
    [InlineData(1, 0, 1)]
    public void Norns_Decree_rewards_the_attacker_of_the_poisoned(int attacker, int poisoned, int cards)
    {
        var game = Start();
        Put(game, "Norn's Decree");
        game.Emit(new PoisonChanged(new(poisoned), 1));
        var who = new PlayerId(attacker);
        var ids = new[] { Put(game, Bear, who), Put(game, Bear, who) };
        if (attacker == 1) Next(game, P1);
        Attack(game, ids);
        Assert.Equal((cards, 0), (Hand(game, who), Hand(game, who == P0 ? P1 : P0)));
    }

    [Fact]
    public void Norns_Decree_is_for_attacks_on_the_player()
    {
        var game = Start(second: new Do(at: "Ajani Goldmane"));
        Put(game, "Norn's Decree"); var ajani = Put(game, "Ajani Goldmane"); Loyal(game, ajani, 4);
        game.Emit(new PoisonChanged(P0, 1));
        Put(game, Creature("Foe"), P1);
        Next(game, P1);
        Assert.Equal("Foe>Ajani Goldmane", Declared(game));
        Assert.Equal(0, Hand(game, P1));
    }

    [Theory]
    [InlineData("P1", "")]
    [InlineData("P0", "Foe>Raider")]
    public void The_Black_Gate_lets_you_choose_at_a_tie(string who, string blocks)
    {
        var them = new Do(); var agent = new Do("Raider|" + who, no: "3 life", says: who == "P1" ? "#0" : "#1");
        var game = Start(agent, them);
        var it = Put(game, "The Black Gate"); var raider = Put(game, Creature("Raider"), P0); Put(game, Creature("Foe"), P1);
        game.Emit(new Untapped(it));
        Mana(game);
        game.Take(Abilities(game, it).MaxBy(x => x.Index), P0); Settle(game);
        Assert.Equal(20, Life(game));
        Attack(game, raider);
        Assert.True(blocks == Offered(game, them, blocks: true), string.Join("\n", agent.Asked));
    }

    [Fact]
    public void Suspend_Aggression_lasts_to_the_end_of_each_owners_next_turn()
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe"), P1); var top = Top(game, Bear);
        Cast(game, "Suspend Aggression");
        Assert.Equal((Zone.Exile, Zone.Exile), (In(game, foe), In(game, top)));
        Assert.Equal((true, false, false), (CanCast(game, top), CanCast(game, foe), CanCast(game, foe, P1)));
        Next(game, P1);
        Assert.Equal((true, false), (CanCast(game, foe, P1), CanCast(game, top)));
        Next(game, P0);
        Assert.Equal((false, true), (CanCast(game, foe, P1), CanCast(game, top)));
        Next(game, P1);
        Assert.False(CanCast(game, foe, P1));
        Next(game, P0);
        Assert.False(CanCast(game, top));
    }

    [Fact]
    public void The_Ruinous_Powers_take_mana_of_any_color_this_turn()
    {
        var game = Start();
        Put(game, "The Ruinous Powers");
        var card = Top(game, Creature("Blue", cost: "{U}{U}{W}"), P1);
        Begin(game, Step.Upkeep); Begin(game, Step.Main1);
        game.Emit(new ManaAdded(P0, Color.Red, 3)); game.Emit(new PriorityGiven(P0));
        var other = Put(game, Creature("Mine", cost: "{U}"), P0, Zone.Hand);
        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == other);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card), P0); Settle(game);
        Assert.Equal((Zone.Battlefield, P0, 17, 20), (In(game, card), game.State.Object(card).Controller, Life(game, P1), Life(game)));
    }

    [Fact]
    public void The_Ruinous_Powers_give_the_card_for_the_turn()
    {
        var game = Start();
        Put(game, "The Ruinous Powers");
        var card = Top(game, "Lightning Bolt", P1);
        Begin(game, Step.Upkeep);
        Assert.True(CanCast(game, card)); Assert.False(CanCast(game, card, P1));
        Next(game, P1);
        Assert.False(CanCast(game, card));
    }

    [Fact]
    public void Shamans_Trance_is_for_this_turn_and_leaves_yours_open()
    {
        var game = Start();
        var mine = Put(game, "Think Twice", P0, Zone.Graveyard); var theirs = Put(game, "Think Twice", P1, Zone.Graveyard); var bolt = Put(game, "Lightning Bolt", P1, Zone.Graveyard);
        Assert.Equal((true, true, false, false), (CanCast(game, mine), CanCast(game, theirs, P1), CanCast(game, theirs), CanCast(game, bolt)));
        Cast(game, "Shaman's Trance");
        Assert.Equal((true, false, true, false), (CanCast(game, mine), CanCast(game, theirs, P1), CanCast(game, theirs), CanCast(game, bolt)));
        Next(game, P1);
        Assert.Equal((true, false), (CanCast(game, theirs, P1), CanCast(game, theirs)));
    }

    [Fact]
    public void Contractual_Safeguard_spreads_the_kind_you_choose()
    {
        var agent = new Do("Holder", says: "flying");
        var game = Start(agent);
        var holder = Put(game, Creature("Holder"), P0); var other = Put(game, Bear, P0);
        Count(game, holder, "+1/+1", 3); Count(game, holder, "flying", 1);
        Next(game, P1);
        Cast(game, "Contractual Safeguard");
        Assert.True((0, 1, 1, 0) == (Counters(game, other), Counters(game, other, "flying"), Counters(game, holder, "flying"), Counters(game, other, "shield")), string.Join("\n", agent.Asked));
    }

    [Theory]
    [InlineData("kept")]
    [InlineData("discarded")]
    [InlineData("cast again")]
    [InlineData("a token")]
    public void The_Eagles_Are_Coming_for_each_creature_that_was_returned(string how)
    {
        var game = Start(new Do("Mine", no: "kick"));
        var mine = Put(game, Creature("Mine") with { IsToken = how == "a token" }, P0);
        Cast(game, "The Eagles Are Coming!");
        Assert.Equal(0, On(game, "Mine"));
        if (how == "discarded") game.Discard(P0, mine, P0);
        if (how == "cast again") { CanCast(game, mine); game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == mine), P0); Settle(game); }
        Next(game, P1, Step.Upkeep);
        Assert.Equal(["4/4"], Tokens(game).Select(x => PT(game, x.Id)));
        Next(game, P0, Step.Upkeep);
        Assert.Single(Tokens(game));
    }

    [Fact]
    public void Portal_Manipulator_turns_them_from_your_planeswalker()
    {
        var game = Start(new Do("P0|Foe|Fiend"), new Do(at: "Ajani Goldmane"));
        var ajani = Put(game, "Ajani Goldmane"); Loyal(game, ajani, 4);
        Put(game, Creature("Foe"), P1); Put(game, Creature("Fiend"), P1); Put(game, Bear, P0);
        Next(game, P1);
        Assert.Equal("Fiend>Ajani Goldmane|Foe>Ajani Goldmane", Declared(game));
        Cast(game, "Portal Manipulator");
        Clash(game);
        Assert.Equal((4, 16), (Counters(game, ajani, "loyalty"), Life(game)));
    }

    [Fact]
    public void Experiment_Twelve_counts_itself_and_not_theirs()
    {
        var game = Start();
        var it = Put(game, "Experiment Twelve", P0, Zone.Library); var theirs = Put(game, Creature("Theirs"), P1, Zone.Library);
        game.Manifest(it, P0); game.Manifest(theirs, P1); Settle(game);
        game.TurnUp(it, pay: false); Settle(game);
        var power = Named("Experiment Twelve").Power;
        Assert.Equal((power, 2 * power), (Counters(game, it), Now(game, it).Power));
        game.TurnUp(theirs, pay: false); Settle(game);
        Assert.Equal(0, Counters(game, theirs));
    }

    [Fact]
    public void Krile_Baldesion_may_wait_for_a_later_spell_of_the_turn()
    {
        var agent = new Do("Imp|P1");
        var game = Start(agent);
        Put(game, "Krile Baldesion");
        var ids = Enumerable.Range(0, 3).Select(_ => Put(game, Creature("Imp", cost: "{R}"), P0, Zone.Graveyard)).ToArray();
        int Back() => ids.Count(x => In(game, x) == Zone.Hand);
        agent.Refuse = true;
        Cast(game, "Lightning Bolt");
        Assert.Equal(0, Back());
        agent.Refuse = false;
        Cast(game, "Lightning Bolt"); Assert.Equal(1, Back());
        Cast(game, "Lightning Bolt"); Assert.Equal(1, Back());
        Next(game, P1);
        Cast(game, "Lightning Bolt"); Assert.Equal(2, Back());
    }

    [Fact]
    public void Cruel_Entertainment_has_each_play_the_others_turn()
    {
        var (us, them) = (new Do(), new Do());
        var game = Start(us, them);
        Put(game, Creature("Foe", 1, 1), P1); Put(game, Creature("Mine", 1, 1), P0);
        Cast(game, "Cruel Entertainment");
        string Asked() { var said = (us.Asked.Any(x => x.StartsWith("attack")) ? "us" : "") + (them.Asked.Any(x => x.StartsWith("attack")) ? "them" : ""); us.Asked.Clear(); them.Asked.Clear(); return said; }
        List<string> turns = [];
        foreach (var who in new[] { P1, P0, P1, P0 }) { game.PlayTurn(who); turns.Add(Asked()); }
        Assert.Equal(["us", "them", "them", "us"], turns);
    }

    [Theory]
    [InlineData("Forest", true, "Hand")]
    [InlineData("Titan", true, "Battlefield")]
    [InlineData("Titan", false, "Hand")]
    public void Master_of_Predicaments_casts_no_land(string card, bool yes, string where)
    {
        // They say no: wrong for the Titan, right for the land.
        var (us, them) = (new Do(card, yes: yes), new Do(yes: card == "Forest"));
        var game = Start(us, them);
        var it = Put(game, "Master of Predicaments");
        var held = Put(game, card == "Forest" ? Named(card) : Creature(card, cost: "{7}"), P0, Zone.Hand); Put(game, Creature("Other", cost: "{7}"), P0, Zone.Hand);
        Hit(game, it, P1, 4);
        Assert.Equal(where, In(game, held).ToString());
        Assert.Single(them.Asked); Assert.DoesNotContain(card, them.Asked[0]);
    }

    [Fact]
    public void Widespread_Brutality_deals_the_power_of_the_army_amassed()
    {
        var game = Start(new Do("Small"));
        var small = Put(game, Creature("Small", 1, 1, "Army"), P0); var big = Put(game, Creature("Big", 5, 5, "Army"), P0);
        var ids = new[] { Put(game, Creature("Mine", 2, 9), P0), Put(game, Creature("Foe", 2, 9), P1), Put(game, Creature("Their army", 2, 9, "Army"), P1) };
        Cast(game, "Widespread Brutality");
        Assert.Equal(("3/3", 0, true), (PT(game, small), Counters(game, big), Now(game, small).Subtypes.Contains("Zombie")));
        Assert.Equal([3, 3, 0], ids.Select(x => Hurt(game, x)));
    }

    [Fact]
    public void Whip_Vine_holds_the_flyer_while_it_stays_tapped()
    {
        var game = Start(new Do(home: true), new Do(home: true));
        var vine = Put(game, "Whip Vine"); var bird = Put(game, Creature("Bird") with { Keywords = ["Flying"] }, P1);
        Next(game, P1);
        Attack(game, bird); Block(game, (vine, bird));
        game.Take(Abilities(game, vine).Single(), P0); Settle(game);
        game.Emit(new CombatEnded());
        game.PlayTurn(P1);
        Assert.Equal((true, true), (game.State.Object(vine).Tapped, game.State.Object(bird).Tapped));
        game.Emit(new Untapped(vine));
        game.PlayTurn(P1);
        Assert.False(game.State.Object(bird).Tapped);
    }

    [Theory]
    [InlineData("Test Bear", "vigilance", 1)]
    [InlineData("Test Bear", "lifelink", 1)]
    [InlineData("Aragorn, Company Leader", "lifelink", 0)]
    public void Aragorn_gets_the_counter_you_choose_for_another_bearer(string bearer, string kind, int counters)
    {
        var game = Start(new Do(bearer, says: kind));
        var it = Put(game, "Aragorn, Company Leader"); Put(game, Bear, P0);
        game.TemptWithRing(P0); Settle(game);
        Assert.Equal((counters, counters), (Counters(game, it, kind), game.State.Object(it).CounterMap.Values.Sum()));
    }

    [Fact]
    public void The_Pandorica_lets_go_as_it_leaves()
    {
        var game = Start(new Do("Foe", home: true), new Do(home: true));
        var it = Put(game, "The Pandorica"); var foe = Put(game, Creature("Foe"), P1); Put(game, "Forest", P1);
        Use(game, it);
        game.PlayTurn(P1);
        Assert.True(game.State.Object(foe).PhasedOut);
        game.MoveToZone(it, Zone.Graveyard); Settle(game);
        Assert.False(game.State.Object(foe).PhasedOut);
    }

    [Theory]
    [InlineData(true, "Battlefield")]
    [InlineData(false, "Hand")]
    public void The_Five_Doctors_come_from_the_graveyard_too(bool kicked, string where)
    {
        var game = Start(new Do("Doctor", no: kicked ? null : "kick"));
        var ids = new[] { Top(game, Creature("Doctor", type: "Doctor")), Top(game, Creature("Doctor", type: "Doctor")), Put(game, Creature("Doctor", type: "Doctor"), P0, Zone.Graveyard), Put(game, Creature("Doctor", type: "Doctor"), P0, Zone.Graveyard) };
        var nurse = Put(game, Creature("Nurse", type: "Human"), P0, Zone.Graveyard);
        Cast(game, "The Five Doctors", each: kicked ? 4 : 2);
        Assert.Equal((string.Join(",", Enumerable.Repeat(where, 4)), Zone.Graveyard), (Zones(game, ids), In(game, nurse)));
    }

    [Fact]
    public void Phyrexian_Portal_wants_ten_cards()
    {
        var (us, them) = (new Do(), new Do());
        var game = Start(us, them);
        var it = Put(game, "Phyrexian Portal");
        foreach (var x in game.P0().Library.Skip(9).ToList()) game.MoveToZone(x, Zone.Graveyard);
        Use(game, it);
        Assert.Equal((9, 0, 0), (Library(game), Hand(game), game.P0().Exile.Count));
        Top(game, Bear);
        game.Emit(new Untapped(it));
        Use(game, it);
        Assert.Equal((1, 9), (Hand(game), Library(game) + game.P0().Exile.Count));
        Assert.Contains(them.Asked, x => x.Contains("pile", StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData(false, 3, 4)]
    [InlineData(true, 3, 3)]
    [InlineData(false, 7, 7)]
    public void Rasputin_dreams_if_untapped_as_the_turn_began(bool tapped, int before, int after)
    {
        var game = Start(new Do(home: true), new Do(home: true));
        var it = Put(game, "Rasputin Dreamweaver"); Settle(game);
        Assert.Equal(7, Counters(game, it, "dream"));
        game.Emit(new CountersChanged(it, "dream", before - 7));
        game.PlayTurn(P1);
        if (tapped) game.Emit(new Tapped(it));
        game.PlayTurn(P0);
        Assert.Equal((after, false), (Counters(game, it, "dream"), game.State.Object(it).Tapped));
    }

    [Fact]
    public void Rasputin_never_holds_more_than_seven_dreams()
    {
        var game = Start(new Do(home: true));
        Put(game, "Vorinclex, Monstrous Raider");
        var it = Cast(game, "Rasputin Dreamweaver");
        Assert.Equal(7, Counters(game, it, "dream"));
        game.Emit(new CountersChanged(it, "dream", -1));
        game.PlayTurn(P0);
        Assert.Equal(7, Counters(game, it, "dream"));
    }

    [Fact]
    public void Dynaheir_hastens_abilities_and_not_attacks()
    {
        var game = Start();
        Put(game, "Dynaheir, Invoker Adept");
        ObjectId Fresh(PlayerId who) { var id = Put(game, "Prodigal Pyromancer", who, Zone.Hand); game.MoveToZone(id, Zone.Battlefield, who); return id; }
        var (mine, theirs) = (Fresh(P0), Fresh(P1));
        Assert.Single(Abilities(game, mine)); Assert.Empty(Abilities(game, theirs, P1));
        Assert.DoesNotContain("Pyromancer", Declared(game));
    }

    [Theory]
    [InlineData(true, false, 2, 20)]
    [InlineData(false, true, 2, 20)]
    [InlineData(false, false, 0, 18)]
    public void Blood_of_the_Martyr_is_a_may_for_the_turn(bool declines, bool later, int hurt, int life)
    {
        var agent = new Do(); var game = Start(agent);
        var foe = Put(game, Creature("Foe", 2, 9), P1);
        Cast(game, "Blood of the Martyr");
        agent.Refuse = declines;
        if (later) Next(game, P1);
        Hit(game, foe, foe, 2);
        Assert.Equal((hurt, life), (Hurt(game, foe), Life(game)));
    }

    [Fact]
    public void Riku_of_Many_Paths_takes_one_path_for_one_mode()
    {
        var game = Start(new Do("P1|Foe"));
        var it = Put(game, "Riku of Many Paths"); Put(game, Creature("Foe", 2, 9), P1);
        Cast(game, "Izzet Charm");
        Assert.Equal(1, Counters(game, it) + Tokens(game).Count + game.P0().Exile.Count);
    }

    [Fact]
    public void Foraging_Wickermaw_changes_color_once_and_for_the_turn()
    {
        var game = Start(new Do(says: "Green"));
        var it = Put(game, "Foraging Wickermaw");
        Mana(game);
        game.Take(Abilities(game, it).Single(), P0); Settle(game);
        Assert.Equal([Color.Green], Now(game, it).Colors);
        Assert.Empty(Abilities(game, it));
        Next(game, P1);
        Assert.Empty(Now(game, it).Colors);
    }

    [Theory]
    [InlineData("life")]
    [InlineData("empty library")]
    public void Lichs_Mirror_takes_what_you_own(string how)
    {
        var game = Start();
        var it = Put(game, "Lich's Mirror"); var lent = Put(game, Creature("Lent"), P0); var taken = Put(game, Creature("Taken"), P1); var gone = Put(game, Bear, P0, Zone.Exile);
        game.Emit(new ControlChanged(lent, P1)); game.Emit(new ControlChanged(taken, P0));
        for (var i = 0; i < 3; i++) Put(game, "Swamp", P0, Zone.Graveyard);
        if (how == "life") game.ChangeLife(P0, -25, "lose");
        else
        {
            foreach (var x in game.P0().Library.ToList()) game.MoveToZone(x, Zone.Graveyard);
            game.Draw(P0, 1);
        }
        Settle(game);
        Assert.Equal((false, 20, 7, 0), (game.State.Player(P0).Lost, Life(game), Hand(game), game.P0().Graveyard.Count));
        Assert.Equal((38, Zone.Battlefield, P0, Zone.Exile), (Library(game), In(game, taken), game.State.Object(taken).Controller, In(game, gone)));
        Assert.All(new[] { it, lent }, x => Assert.Contains(In(game, x), new[] { Zone.Library, Zone.Hand }));
    }

    [Theory]
    [InlineData("Mine", 3)]
    [InlineData("Foe", 2)]
    public void Ms_Marvel_watches_spells_on_any_of_your_creatures(string target, int hand)
    {
        var game = Start(new Do(target));
        var it = Put(game, "Ms. Marvel, Kamala Khan"); Put(game, Creature("Mine"), P0); Put(game, Creature("Foe"), P1);
        for (var i = 0; i < 2; i++) Put(game, "Swamp", P0, Zone.Hand);
        var own = Now(game, it).Power;
        Cast(game, "Giant Growth");
        Assert.Equal((hand, hand == 3 ? 3 : own), (Hand(game), Now(game, it).Power));
        Next(game, P1);
        Assert.Equal(own, Now(game, it).Power);
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 1)]
    public void Liars_Pendulum_may_name_what_you_dont_hold(bool guess, int hand)
    {
        var game = Start(new Do(says: "Shivan Dragon"), new Do(yes: guess));
        var it = Put(game, "Liar's Pendulum"); Put(game, "Swamp", P0, Zone.Hand);
        Use(game, it);
        Assert.Equal(hand, Hand(game));
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    public void Wall_of_Caltrops_bands_with_its_like(int walls, bool bands)
    {
        var game = Start();
        var foe = Put(game, Creature("Foe", 5, 5), P1); var other = Put(game, Creature("Other"), P1);
        var ids = Enumerable.Range(0, 2).Select(_ => Put(game, "Wall of Caltrops")).ToArray();
        Next(game, P1);
        Attack(game, foe, other);
        Block(game, (ids[0], foe), (ids[1], walls == 2 ? foe : other));
        Assert.Equal((bands, bands), (Has(game, ids[0], "Banding"), Has(game, ids[1], "Banding")));
        Next(game, P0);
        Assert.False(Has(game, ids[0], "Banding"));
    }

    [Fact]
    public void Hazduhr_takes_the_next_X_damage_over_several_hits()
    {
        var game = Start(new Do("Knight", number: 3));
        var it = Put(game, "Hazduhr the Abbot"); var knight = Put(game, Creature("Knight", 2, 9, cost: "{W}"), P0); var foe = Put(game, Creature("Foe"), P1);
        Mana(game);
        game.Take(Abilities(game, it).Single(), P0); Settle(game);
        Hit(game, foe, knight, 1); Hit(game, foe, knight, 4);
        Assert.Equal((3, 2), (Hurt(game, it), Hurt(game, knight)));
    }

    [Fact]
    public void Back_from_the_Brink_is_a_sorcery_and_takes_the_one_you_choose()
    {
        var game = Start(new Do("Second"));
        var it = Put(game, "Back from the Brink");
        var first = Put(game, Creature("First"), P0, Zone.Graveyard); var second = Put(game, Creature("Second", 4, 4, cost: "{3}{R}"), P0, Zone.Graveyard);
        Mana(game);
        var pool = Pool(game);
        game.Take(Abilities(game, it).First(), P0); Settle(game);
        Assert.Equal((pool - 4, Zone.Graveyard, Zone.Exile, "Second"), (Pool(game), In(game, first), In(game, second), Assert.Single(Tokens(game)).Card.Name));
        Next(game, P1); Mana(game);
        Assert.Empty(Abilities(game, it));
    }

    [Fact]
    public void Gabriel_Angelfire_chooses_anew_each_upkeep()
    {
        var game = Start(new Do(says: "trample|first strike|flying"));
        var it = Put(game, "Gabriel Angelfire");
        string Now() => string.Join(",", new[] { "Flying", "First strike", "Trample", "Rampage" }.Where(HandWrittenLinesTests3.Now(game, it).HasKeyword));
        Begin(game, Step.Upkeep); Assert.Equal("Trample", Now());
        Next(game, P1, Step.Upkeep); Next(game, P1); Assert.Equal("Trample", Now());
        Next(game, P0, Step.Upkeep); Assert.Equal("First strike", Now());
    }

    [Theory]
    [InlineData(9, 3)]
    [InlineData(1, 1)]
    public void Nameless_Race_counts_white_permanents_and_cards_that_are_theirs(int pays, int paid)
    {
        var game = Start(new Do(number: pays));
        var white = Creature("White", cost: "{W}");
        Put(game, white, P1); Put(game, white, P1); Put(game, white with { IsToken = true }, P1); Put(game, white, P1, Zone.Graveyard); Put(game, Bear, P1, Zone.Graveyard);
        Put(game, white, P0); Put(game, white, P0, Zone.Graveyard);
        var it = Cast(game, "Nameless Race");
        Assert.Equal((20 - paid, $"{paid}/{paid}"), (Life(game), PT(game, it)));
    }

    [Fact]
    public void Search_for_Survivors_picks_at_random()
    {
        var picked = new HashSet<ObjectId>();
        for (var round = 0; round < 12; round++)
        {
            var them = new Do();
            var game = Start(second: them);
            for (var i = 0; i < round; i++) game.Rng.Next(6);
            var ids = Enumerable.Range(0, 5).Select(_ => Put(game, Bear, P0, Zone.Graveyard)).ToList();
            Cast(game, "Search for Survivors");
            Assert.Empty(them.Asked);
            picked.Add(Assert.Single(ids, x => In(game, x) == Zone.Battlefield));
        }
        Assert.True(picked.Count > 1);
    }

    [Fact]
    public void Search_for_Survivors_reorders_the_graveyard()
    {
        var game = Start();
        var ids = Enumerable.Range(0, 15).Select(_ => Put(game, "Lightning Bolt", P0, Zone.Graveyard)).ToList();
        Cast(game, "Search for Survivors");
        var left = game.P0().Graveyard.Where(ids.Contains).ToList();
        Assert.Equal(14, left.Count);
        // Once in 14! this fails by chance.
        Assert.False(left.SequenceEqual(ids.Where(left.Contains)));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Vengeful_Villagers_stun_for_a_sacrifice_of_yours(bool gives, int stun)
    {
        var game = Start(new Do("Foe|Idol", yes: gives));
        var it = Put(game, "Vengeful Villagers"); var foe = Put(game, Creature("Foe"), P1);
        var idol = Put(game, Thing("Idol", "{1}", "Artifact"), P0); var theirs = Put(game, Thing("Idol", "{1}", "Artifact"), P1);
        Attack(game, it);
        Assert.Equal((true, stun, Zone.Battlefield, gives ? Zone.Graveyard : Zone.Battlefield), (game.State.Object(foe).Tapped, Counters(game, foe, "stun"), In(game, theirs), In(game, idol)));
    }

    [Theory]
    [InlineData("Act of Treason")]
    [InlineData("Control Magic")]
    public void Wall_of_Stolen_Identity_lets_go_once_control_is_lost(string by)
    {
        var game = Start(new Do("Foe", home: true), new Do("Wall", home: true));
        var foe = Put(game, Creature("Foe"), P1);
        var it = Enter(game, "Wall of Stolen Identity");
        Next(game, P1);
        var spell = Put(game, by, P1, Zone.Hand);
        // Both creatures are named Foe now: the first offered that isn't theirs.
        Assert.True(CanCast(game, spell, P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == spell), P1); Settle(game);
        Assert.Equal(P1, game.State.Object(it).Controller);
        Next(game, P0);
        Assert.Equal(by == "Control Magic" ? P1 : P0, game.State.Object(it).Controller);
        game.PlayTurn(P1);
        Assert.False(game.State.Object(foe).Tapped);
    }

    [Fact]
    public void Lara_Croft_may_play_an_earlier_find()
    {
        var game = Start();
        var lara = Put(game, "Lara Croft, Tomb Raider");
        var old = Put(game, Thing("Old", "{1}", "Artifact") with { Supertypes = ["Legendary"] }, P0, Zone.Exile);
        Assert.False(CanCast(game, old));
        Count(game, old, "discovery", 1);
        Attack(game, lara);
        Begin(game, Step.Main2);
        Assert.True(CanCast(game, old));
        Next(game, P1); Next(game, P0);
        Assert.False(CanCast(game, old));
    }

    [Theory]
    [InlineData("P0", 3, 2)]
    [InlineData("P1", 3, 4)]
    public void Suspend_Aggression_cast_in_their_turn_lasts_as_long(string whose, int mine, int theirs)
    {
        // Cast in the turn of the one named (the first or the second): each owner's next turn ends the turns here.
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe") with { Keywords = ["Flash"] }, P1); var top = Top(game, Creature("Top") with { Keywords = ["Flash"] });
        if (whose == "P1") Next(game, P1);
        Cast(game, "Suspend Aggression");
        var (mineTo, theirsTo) = (0, 0);
        for (var i = 0; i < 6; i++)
        {
            if (CanCast(game, top)) mineTo = game.State.Turn;
            if (CanCast(game, foe, P1)) theirsTo = game.State.Turn;
            Next(game, game.State.ActivePlayer == P0 ? P1 : P0);
        }
        Assert.Equal((mine, theirs), (mineTo, theirsTo));
    }

    [Theory]
    [InlineData(true, "Battlefield")]
    [InlineData(false, "Library")]
    public void Averna_plants_one_land_even_with_nothing_to_cast(bool yes, string where)
    {
        var game = Start(new Do(yes ? "Isle" : "none", few: true));
        Put(game, "Averna, the Chaos Bloom");
        foreach (var x in game.P0().Library.ToList()) game.MoveToZone(x, Zone.Exile);
        var ids = new[] { Top(game, Named("Island") with { Name = "Isle" }), Top(game, "Swamp"), Top(game, Creature("Giant", cost: "{9}")) };
        Cast(game, "Bloodbraid Elf");
        Assert.Equal((where + ",Library,Library", yes), (Zones(game, ids), game.State.Object(ids[0]).Tapped));
    }

    [Fact]
    public void Weftwalking_cast_is_the_first_spell()
    {
        var game = Start();
        Cast(game, "Weftwalking");
        Assert.Equal(7, Hand(game));
        game.Emit(new PoolEmptied(P0));
        var bear = Put(game, Bear, P0, Zone.Hand);
        game.Emit(new PriorityGiven(P0));
        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == bear);
        Next(game, P1); Next(game, P0); game.Emit(new PoolEmptied(P0)); game.Emit(new PriorityGiven(P0));
        Assert.Contains(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == bear);
    }

    [Fact]
    public void North_Star_pays_for_colorless_mana_too()
    {
        var game = Start();
        var it = Put(game, "North Star");
        game.Emit(new ManaAdded(P0, Color.Green, 4));
        var eye = Put(game, Creature("Eye", cost: "{C}{U}"), P0, Zone.Hand);
        game.Take(Abilities(game, it).Single(), P0); Settle(game);
        game.Emit(new ManaAdded(P0, Color.Green, 2)); game.Emit(new PriorityGiven(P0));
        Assert.Contains(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == eye);
        Next(game, P0);
        game.Emit(new ManaAdded(P0, Color.Green, 2)); game.Emit(new PriorityGiven(P0));
        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == eye);
    }

    [Fact]
    public void Autumn_Willow_is_open_to_the_one_named_for_the_turn()
    {
        var game = Start(new Do("P0"));
        var it = Put(game, "Autumn Willow");
        var growth = Put(game, "Giant Growth", P0, Zone.Hand); var theirs = Put(game, "Giant Growth", P1, Zone.Hand);
        Use(game, it);
        Assert.Equal((true, false), (CanCast(game, growth), CanCast(game, theirs, P1)));
        Next(game, P1);
        Assert.False(CanCast(game, growth));
    }

    [Theory]
    [InlineData("Vampire", 0, 1)]
    [InlineData("Vampire", 1, 0)]
    [InlineData("Elf", 0, 0)]
    public void Edgar_Markov_counts_your_vampire_spells(string type, int who, int tokens)
    {
        var game = Start();
        Put(game, "Edgar Markov");
        if (who == 1) Next(game, P1);
        Cast(game, Creature("One", type: type), new PlayerId(who));
        Assert.Equal(tokens, Tokens(game).Count);
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    public void Hateful_Eidolon_wants_your_aura_on_what_dies(bool mine, int cards)
    {
        var game = Start();
        Put(game, "Hateful Eidolon");
        var bear = Put(game, Bear, P0); var plain = Put(game, Bear, P0); var aura = Put(game, "Holy Strength", mine ? P0 : P1);
        game.Emit(new Attached(aura, bear)); Settle(game);
        Dies(game, plain);
        Assert.Equal(0, Hand(game));
        Dies(game, bear);
        Assert.Equal(cards, Hand(game));
    }

    [Fact]
    public void Expedited_Inheritance_lasts_to_the_end_of_your_next_turn()
    {
        // The same duration as Suspend Aggression's.
        var game = Start();
        Put(game, "Expedited Inheritance"); var mine = Put(game, Creature("Mine", 2, 9), P0); var top = Top(game, Bear);
        Hit(game, mine, mine, 1);
        Assert.Equal((Zone.Exile, true), (In(game, top), CanCast(game, top)));
        Next(game, P1); Next(game, P0);
        Assert.True(CanCast(game, top));
    }

    // The siblings of the faults found.

    [Fact]
    public void Nuka_Nuke_Launcher_lasts_through_their_next_turn()
    {
        var game = Start();
        var it = Put(game, "Nuka-Nuke Launcher"); var raider = Put(game, Bear, P0);
        game.Emit(new Attached(it, raider));
        Attack(game, raider);
        int Rad() => game.P1().CountersOf("rad");
        Assert.Equal(0, Rad());
        Next(game, P1);
        Cast(game, Bear, P1);
        Assert.Equal(2, Rad());
        Next(game, P0); Next(game, P1);
        var before = Rad();
        Cast(game, Bear, P1);
        Assert.Equal(before, Rad());
    }

    [Fact]
    public void Teferis_Reproach_ends_as_their_next_turn_begins()
    {
        var game = Start(new Do("P1"));
        Cast(game, "Teferi's Reproach");
        game.ChangeLife(P1, -3, "lose"); Settle(game);
        Assert.Equal(20, Life(game, P1));
        Next(game, P1);
        game.ChangeLife(P1, -3, "lose"); Settle(game);
        Assert.Equal(17, Life(game, P1));
    }

    [Fact]
    public void River_Songs_Diary_picks_at_random()
    {
        var picked = new HashSet<int>();
        for (var round = 0; round < 12; round++)
        {
            var agent = new Do();
            var game = Start(agent);
            for (var i = 0; i < round; i++) game.Rng.Next(6);
            var it = Put(game, "River Song's Diary");
            var ids = Enumerable.Range(0, 4).Select(_ => Cast(game, "Lightning Bolt")).ToList();
            Assert.All(ids, x => Assert.Equal(Zone.Exile, In(game, x)));
            Next(game, P1); agent.Asked.Clear();
            Next(game, P0, Step.Upkeep); Settle(game);
            Assert.DoesNotContain(agent.Asked, x => x.Contains("Lightning Bolt|Lightning Bolt"));
            Assert.True(ids.Count(x => In(game, x) != Zone.Exile) <= 1);
            var gone = ids.FindIndex(x => game.State.ThisTurnEventList.OfType<SpellCast>().Any(e => e.Item.Spell == x));
            Assert.True(gone >= 0, string.Join("\n", agent.Asked));
            picked.Add(gone);
        }
        Assert.True(picked.Count > 1);
    }

    [Fact]
    public void Mysterious_Stranger_picks_at_random()
    {
        var made = new HashSet<string>();
        for (var round = 0; round < 12; round++)
        {
            var agent = new Do("Mine|Yours");
            var game = Start(agent);
            for (var i = 0; i < round; i++) game.Rng.Next(6);
            var mine = Put(game, Spell("Mine", "{R}"), P0, Zone.Graveyard); var yours = Put(game, Spell("Yours", "{R}"), P1, Zone.Graveyard);
            Enter(game, "Mysterious Stranger");
            Assert.Equal((Zone.Exile, Zone.Exile), (In(game, mine), In(game, yours)));
            Assert.DoesNotContain(agent.Asked, x => !x.Contains("graveyard") && x.EndsWith("Mine|Yours"));
            made.Add(string.Join(",", game.State.ThisTurnEventList.OfType<SpellCast>().Select(e => (game.State.Object(e.Item.Spell.Value) ?? game.State.LastKnownOf(e.Item.Spell.Value)).Card.Name)));
        }
        Assert.Equal(["Mine", "Yours"], made.Where(x => x != "Mysterious Stranger").Select(x => x.Replace("Mysterious Stranger,", "")).Order());
    }

    [Fact]
    public void Power_Struggle_swaps_at_random()
    {
        var swapped = new HashSet<string>();
        for (var round = 0; round < 16; round++)
        {
            var (agent, them) = (new Do(), new Do());
            var game = Start(agent, them);
            for (var i = 0; i < round; i++) game.Rng.Next(6);
            Put(game, "Power Struggle");
            var mine = new[] { Put(game, Creature("One"), P0), Put(game, Creature("Two"), P0) };
            var theirs = new[] { Put(game, Creature("Three"), P1), Put(game, Creature("Four"), P1), Put(game, "Forest", P1) };
            Next(game, P1, Step.Upkeep); Settle(game);
            Assert.DoesNotContain(agent.Asked.Concat(them.Asked), x => x.Contains("One|Two") || x.Contains("Three|Four"));
            var gave = theirs.Where(x => game.State.Object(x).Controller == P0).ToList(); var took = mine.Where(x => game.State.Object(x).Controller == P1).ToList();
            // (A land finds nothing of its type to be swapped for.)
            Assert.Equal(gave.Count, took.Count);
            if (gave.Count > 0) swapped.Add(game.State.Object(Assert.Single(gave)).Card.Name + game.State.Object(Assert.Single(took)).Card.Name);
        }
        Assert.True(swapped.Count > 1);
    }

    [Theory]
    [InlineData("Void Winnower", 5, 2, 18)] // {X}{R}: X of 2 makes it 3; 5 would make it 6.
    [InlineData("Void Winnower", 4, 4, 16)]
    [InlineData("Brisela, Voice of Nightmares", 0, 3, 17)]
    [InlineData("Brisela, Voice of Nightmares", 5, 5, 15)]
    public void X_counts_in_the_mana_value_of_a_spell_being_cast(string by, int wished, int x, int life)
    {
        var game = Start(new Do("P1", number: wished));
        Put(game, by, P1);
        for (var i = 0; i < 6; i++) Put(game, "Mountain");
        var ball = Put(game, "Fireball", P0, Zone.Hand);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(c => c.Card == ball), P0); Settle(game);
        if (wished == 5 && by == "Void Winnower") (x, life) = (4, 16);
        Assert.Equal((life, x), (Life(game, P1), 20 - Life(game, P1)));
    }

    [Theory]
    [InlineData("Void Winnower", 1, true)]
    [InlineData("Brisela, Voice of Nightmares", 3, false)]
    [InlineData("Brisela, Voice of Nightmares", 4, true)]
    public void A_spell_with_X_is_offered_when_some_X_is_allowed(string by, int lands, bool offered)
    {
        var game = Start(new Do("P1"));
        Put(game, by, P1);
        for (var i = 0; i < lands; i++) Put(game, "Mountain");
        var ball = Put(game, "Fireball", P0, Zone.Hand);
        game.Emit(new PriorityGiven(P0));
        Assert.Equal(offered, game.LegalActions(P0).OfType<CastSpell>().Any(c => c.Card == ball));
    }

    [Fact]
    public void Living_Breakthrough_counts_X()
    {
        var game = Start(new Do("Foe"), new Do("P0", number: 1));
        Put(game, Creature("Foe"), P1);
        Turned(game, "Inventive Iteration // Living Breakthrough");
        Cast(game, Creature("Two", cost: "{1}{G}"));
        Next(game, P1);
        for (var i = 0; i < 6; i++) Put(game, "Mountain", P1);
        var ball = Put(game, "Fireball", P1, Zone.Hand);
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().Single(c => c.Card == ball), P1); Settle(game);
        Assert.Equal(20, Life(game));
    }

    [Theory]
    [InlineData("{1}{R}", false)]
    [InlineData("{2}{R}", true)]
    public void Living_Breakthrough_bars_the_same_mana_value_until_your_next_turn(string cost, bool open)
    {
        var game = Start(new Do("Foe"));
        Put(game, Creature("Foe"), P1);
        Turned(game, "Inventive Iteration // Living Breakthrough");
        Cast(game, Creature("Two", cost: "{1}{G}"));
        var held = Put(game, Spell("Held", cost), P1, Zone.Hand);
        Assert.Equal(open, CanCast(game, held, P1));
        Next(game, P1);
        Assert.Equal(open, CanCast(game, held, P1));
        Next(game, P0);
        Assert.True(CanCast(game, held, P1));
    }

    [Fact]
    public void Aegis_Angel_lets_go_once_control_is_lost()
    {
        var game = Start(new Do("Mine"));
        var mine = Put(game, Creature("Mine"), P0);
        var angel = Enter(game, "Aegis Angel");
        Assert.True(Has(game, mine, "Indestructible"));
        game.Emit(new ControlChanged(angel, P1));
        Assert.False(Has(game, mine, "Indestructible"));
        game.Emit(new ControlChanged(angel, P0));
        Assert.False(Has(game, mine, "Indestructible"));
    }

    [Fact]
    public void Aegis_Angel_come_back_is_another_angel()
    {
        var game = Start(new Do("Mine", few: true));
        var mine = Put(game, Creature("Mine"), P0); var other = Put(game, Creature("Other"), P0);
        var angel = Enter(game, "Aegis Angel");
        Assert.True(Has(game, mine, "Indestructible"));
        game.MoveToZone(angel, Zone.Exile); Settle(game);
        game.MoveToZone(angel, Zone.Battlefield);
        Assert.False(Has(game, mine, "Indestructible"));
    }

    [Fact]
    public void A_draw_from_nothing_under_Platinum_Angel_is_past()
    {
        var game = Start();
        var angel = Put(game, "Platinum Angel");
        foreach (var x in game.P0().Library.ToList()) game.MoveToZone(x, Zone.Exile);
        game.Draw(P0, 1); Settle(game);
        Assert.False(game.State.Player(P0).Lost);
        game.MoveToZone(angel, Zone.Exile); Settle(game);
        Assert.False(game.State.Player(P0).Lost);
        game.Draw(P0, 1); Settle(game);
        Assert.True(game.State.Player(P0).Lost);
    }

    [Fact]
    public void A_clone_of_a_two_faced_creature_has_one_face()
    {
        var game = Start(new Do("Delver of Secrets"));
        Put(game, "Delver of Secrets // Insectile Aberration", P1);
        var clone = Enter(game, "Clone");
        Assert.False(game.Transform(clone));
        Assert.Equal("1/1", PT(game, clone));
    }

    [Fact]
    public void The_Black_Gate_names_the_players_at_a_tie()
    {
        var agent = new Do("Raider", no: "3 life");
        var game = Start(agent);
        var it = Put(game, "The Black Gate"); Put(game, Creature("Raider"), P0);
        game.Emit(new Untapped(it)); Mana(game);
        game.Take(Abilities(game, it).MaxBy(x => x.Index), P0); Settle(game);
        Assert.Contains(agent.Asked, x => x.EndsWith($": {game.P1().Name}|{game.P0().Name}"));
    }

    [Theory]
    [InlineData("P1", 1, 1, 1)]
    [InlineData("Ajani Goldmane", 0, 0, 0)]
    public void The_number_of_players_being_attacked(string at, int exiled, int surveils, int rolls)
    {
        var game = Start(new Do(at: at));
        var ajani = Put(game, "Ajani Goldmane", P1); Loyal(game, ajani, 9);
        Put(game, "Commander Liara Portyr"); Put(game, "Dimir Strandcatcher"); Put(game, "Iron Mastiff");
        Declared(game);
        Assert.Equal((exiled, surveils, rolls), (game.State.Objects.Values.Count(x => x.Zone == Zone.Exile), game.Log.OfType<Scryed>().Count(x => x.Surveil), game.Log.OfType<MTGEngine.Core.ChoiceMade>().Count(x => x.Prompt == "d20")));
    }

    [Theory]
    [InlineData("P1", 0, 18 - 1)]
    [InlineData("P1", 1, 18 - 1)]
    [InlineData("Ajani Goldmane", 0, 20)]
    public void Pack_Attack_counts_the_players_attacked_whoever_casts_it(string at, int caster, int life)
    {
        var game = Start(new Do(at: at));
        var ajani = Put(game, "Ajani Goldmane", P1); Loyal(game, ajani, 9);
        var raider = Put(game, Creature("Raider"), P0);
        Declared(game);
        Cast(game, "Pack Attack", new PlayerId(caster));
        Assert.Equal(at == "P1" ? "3/2" : "2/2", PT(game, raider));
        Clash(game);
        Assert.Equal(life, Life(game, P1));
    }
}
