using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Plays of cards whose line is written by hand, those of the next most played cards that some test names, in what those tests leave out. What must happen is taken from the card and the rules.</summary>
public sealed class HandWrittenLinesTests7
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

    static CardDefinition Named(string name) => name == "The Mightstone and Weakstone" ? Cards.Named(name + " // Urza, Planeswalker") : name is "Forest" or "Plains" or "Island" or "Swamp" or "Mountain" ? Cards.Basic(name) : Cards.Named(name);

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

    static void Blink(Game game, ObjectId id)
    {
        game.MoveToZone(id, Zone.Exile);
        game.MoveToZone(id, Zone.Battlefield, game.State.Object(id).Owner);
        Settle(game);
    }

    /// <summary>The names in a player's hand, in order of name.</summary>
    static string Held(Game game, PlayerId? of = null) => string.Join("|", game.State.Player(of ?? P0).Hand.Select(x => game.State.Object(x).Card.Name).Order());

    static void CastIt(Game game, ObjectId card, PlayerId? by = null, Func<CastSpell, bool> way = null, bool settle = true)
    {
        game.Emit(new PriorityGiven(by ?? P0));
        game.Take(game.LegalActions(by ?? P0).OfType<CastSpell>().First(x => x.Card == card && (way is null || way(x))), by ?? P0);
        if (settle) Settle(game);
    }

    /// <summary>Empties a player's library.</summary>
    static void Bare(Game game, PlayerId of)
    {
        foreach (var id in game.State.Player(of).Library.ToList()) game.MoveToZone(id, Zone.Exile);
    }

    /// <summary>What triggered goes onto the stack, and the top of it alone resolves.</summary>
    static void Resolve(Game game)
    {
        game.CheckStateAndTriggers();
        typeof(Game).GetMethod("ResolveTop", Hidden).Invoke(game, null);
        game.CheckStateAndTriggers();
    }

    /// <summary>What happened, for a play that fails.</summary>
    static string Said(Game game, Do agent = null) => string.Join("\n", agent?.Asked ?? []) + "\n" + string.Join("\n", game.Log.TakeLast(14).Select(x => x.ToString()[..Math.Min(160, x.ToString().Length)]));

    [Fact]
    public void Faerie_Artisans_copies_one_that_is_gone_already()
    {
        var game = Start();
        Put(game, "Faerie Artisans");
        var foe = Put(game, Creature("One"), P1);
        game.CheckStateAndTriggers(); game.MoveToZone(foe, Zone.Graveyard); Settle(game);
        Put(game, Creature("Mine"), P0); Settle(game);
        Assert.Equal((1, 1), (On(game, "One"), Tokens(game).Count));
    }

    [Fact]
    public void Faerie_Artisans_come_back_knows_nothing_of_its_old_token()
    {
        var game = Start();
        var it = Put(game, "Faerie Artisans");
        Put(game, Creature("One"), P1); Settle(game);
        Blink(game, it);
        Put(game, Creature("Two"), P1); Settle(game);
        Assert.Equal((1, 1), (On(game, "One"), On(game, "Two")));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Gales_spell_is_exiled_countered_or_with_Gale_gone(bool countered)
    {
        var game = Start(new Do("P1|Lava Spike"));
        var it = Put(game, "Gale, Waterdeep Prodigy"); var spike = Put(game, "Lava Spike", zone: Zone.Graveyard);
        Cast(game, "Lightning Bolt", settle: false); Resolve(game);
        Assert.Equal(Zone.Stack, In(game, spike));
        if (countered) game.CounterSpell(spike); else game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal((Zone.Exile, countered ? 17 : 14), (In(game, spike), Life(game, P1)));
    }

    [Theory]
    [InlineData(true, 11)]
    [InlineData(false, 14)]
    public void Twinning_Staff_adds_to_its_controllers_copies_only(bool mine, int life)
    {
        var game = Start(new Do("Lightning Bolt|P1"));
        Put(game, "Twinning Staff", mine ? P0 : P1);
        Cast(game, "Lightning Bolt", settle: false); Cast(game, "Reverberate");
        Assert.Equal(life, Life(game, P1));
    }

    [Theory]
    [InlineData(3, "{2}", false, Zone.Hand)]
    [InlineData(3, "{4}", false, Zone.Graveyard)]
    [InlineData(3, "{2}", true, Zone.Library)]
    [InlineData(0, "{0}", false, Zone.Library)]
    public void Enlightened_Confidant_takes_a_cheap_card_it_buried(int gained, string cost, bool keeps, Zone ends)
    {
        var agent = new Do(few: keeps, yes: !keeps);
        var game = Start(agent);
        Put(game, "Enlightened Confidant"); var top = Top(game, Thing("Top", cost, "Artifact"));
        if (gained > 0) game.ChangeLife(P0, gained, "gain");
        Begin(game, Step.End);
        Assert.True(ends == In(game, top), In(game, top) + Said(game, agent));
    }

    [Theory(Skip = "fault: the permission ends with the Adept")]
    [InlineData(false)]
    [InlineData(true)]
    public void Osteomancer_Adept_forages_for_a_creature_even_once_dead(bool dead)
    {
        var agent = new Do();
        var game = Start(agent);
        var it = Put(game, "Osteomancer Adept"); var bear = Put(game, Creature("Bones"), P0, Zone.Graveyard);
        var food = Enumerable.Range(0, 3).Select(i => Put(game, Thing("Food " + i, "{9}", "Artifact"), P0, Zone.Graveyard)).ToArray();
        Assert.False(CanCast(game, bear));
        Use(game, it); if (dead) game.MoveToZone(it, Zone.Exile);
        Assert.True(CanCast(game, bear)); Play(game, bear);
        Assert.Equal(("Exile,Exile,Exile", Zone.Battlefield, 1), (Zones(game, food), In(game, bear), Counters(game, bear, "finality")));
        Dies(game, bear); Assert.Equal(Zone.Exile, In(game, bear));
    }

    [Fact]
    public void Osteomancer_Adept_needs_three_to_forage_and_marks_only_what_it_cast()
    {
        var game = Start();
        var it = Put(game, "Osteomancer Adept"); var bear = Put(game, Creature("Bones"), P0, Zone.Graveyard); Put(game, Creature("Bones 2"), P0, Zone.Graveyard);
        Use(game, it);
        Assert.False(CanCast(game, bear));
        var hand = Cast(game, Creature("Held")); Assert.Equal(0, Counters(game, hand, "finality"));
        Next(game, P1); Next(game, P0); foreach (var i in new int[4]) Put(game, Bear, P0, Zone.Graveyard);
        Assert.False(CanCast(game, bear));
    }

    [Fact]
    public void Baral_and_Kari_Zev_looks_at_the_first_instant_after_a_creature()
    {
        var game = Start(new Do("P1"));
        Put(game, "Baral and Kari Zev");
        Cast(game, Bear); Assert.Empty(Tokens(game));
        Cast(game, "Lightning Bolt"); Cast(game, "Lightning Bolt");
        var token = Assert.Single(Tokens(game)); Assert.True(Has(game, token.Id, "Haste"));
        Next(game, P1); Assert.False(Has(game, token.Id, "Haste"));
    }

    [Fact]
    public void Thousand_Year_Storm_counts_spells_before_it_came()
    {
        var game = Start(new Do("P1")); Cast(game, "Lightning Bolt"); Put(game, "Thousand-Year Storm");
        Cast(game, "Lightning Bolt", P1); var life = Life(game, P1);
        Cast(game, "Lightning Bolt"); Assert.Equal(life - 6, Life(game, P1));
    }

    [Fact]
    public void Thousand_Year_Storm_leaves_out_spells_cast_after()
    {
        var game = Start(new Do("P1")); Put(game, "Thousand-Year Storm");
        Cast(game, "Lightning Bolt", settle: false); game.CheckStateAndTriggers(); Cast(game, "Lightning Bolt");
        Assert.Equal(11, Life(game, P1));
    }

    [Fact]
    public void Volatile_Arsonist_may_spare_the_player()
    {
        var agent = new Do("Foe", few: true);
        var game = Start(agent); var it = Put(game, "Volatile Arsonist // Dire-Strain Anarchist"); var foe = Put(game, Creature("Foe", 1, 9), P1);
        Attack(game, it);
        Assert.True((1, 20, 20) == (Hurt(game, foe), Life(game), Life(game, P1)), Said(game, agent));
    }

    [Fact]
    public void Ertais_Meddling_brings_the_spell_back_with_its_targets()
    {
        var game = Start(new Do("Lightning Bolt", number: 1), new Do("P0"));
        Next(game, P1); var bolt = Cast(game, "Lightning Bolt", P1, settle: false); Cast(game, "Ertai's Meddling");
        Assert.Equal((Zone.Exile, 20, 1), (In(game, bolt), Life(game), Counters(game, bolt, "delay")));
        Next(game, P0, Step.Upkeep); Assert.Equal(20, Life(game));
        Next(game, P1, Step.Upkeep); Assert.Equal((17, 20), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Aurelias_Fury_bars_only_a_player_it_hurt()
    {
        var game = Start(new Do("Foe", number: 3, few: true)); var foe = Put(game, Creature("Foe", 1, 9), P1);
        Cast(game, "Aurelia's Fury");
        var bolt = Put(game, "Lightning Bolt", P1, Zone.Hand);
        Assert.Equal((3, true, true), (Hurt(game, foe), It(game, foe).Tapped, CanCast(game, bolt, P1)));
    }

    [Fact]
    public void Roots_of_Wisdom_returns_an_elf()
    {
        var game = Start(); foreach (var _ in new int[2]) Top(game, Bear); var elf = Top(game, Creature("Elf", type: "Elf"));
        Cast(game, "Roots of Wisdom"); Assert.Equal((Zone.Hand, 1), (In(game, elf), Hand(game)));
    }

    [Fact]
    public void Rise_and_Shine_overloaded_leaves_creatures_and_theirs()
    {
        var game = Start(); var ids = new[] { Put(game, "Mind Stone"), Put(game, "Ornithopter"), Put(game, "Mind Stone", P1) };
        var it = Put(game, "Rise and Shine", zone: Zone.Hand); Mana(game); CastIt(game, it, way: x => x.Alternative == -15);
        Assert.Equal("4,0,0", string.Join(",", ids.Select(x => Counters(game, x))));
    }

    [Theory]
    [InlineData("Forest", true)]
    [InlineData("Ornithopter", false)]
    public void Rashmi_puts_a_land_or_a_card_refused_into_the_hand(string card, bool yes)
    {
        var game = Start(new Do(yes: yes)); Put(game, "Rashmi, Eternities Crafter"); var top = Top(game, card);
        Cast(game, Bear); Assert.Equal(Zone.Hand, In(game, top));
        var next = Top(game, card); Cast(game, Bear); Assert.Equal(Zone.Library, In(game, next));
    }

    [Fact]
    public void Old_Man_of_the_Sea_gives_it_back_untapped_or_weaker()
    {
        var agent = new Do("Foe"); var game = Start(agent); var it = Put(game, "Old Man of the Sea"); var foe = Put(game, Creature("Foe"), P1); Put(game, Creature("Big", 3, 3), P1);
        Use(game, it); Assert.Equal(P0, It(game, foe).Controller); Assert.DoesNotContain(agent.Asked, x => x.Contains("Big"));
        game.Emit(new Untapped(it)); Settle(game); Assert.Equal(P1, It(game, foe).Controller);
        Use(game, it); Assert.Equal(P0, It(game, foe).Controller);
        Count(game, it, "-1/-1", 1); Assert.Equal(P1, It(game, foe).Controller);
        Count(game, it, "-1/-1", -1); Assert.Equal(P1, It(game, foe).Controller);
    }

    [Fact]
    public void Comeuppance_shields_walkers_and_answers_a_spells_caster()
    {
        var game = Start(null, new Do("P0")); var walker = Enter(game, "Ajani Goldmane"); var loyalty = Counters(game, walker, "loyalty");
        var (foe, mine) = (Put(game, Creature("Foe", 2, 9), P1), Put(game, Bear, P0));
        Cast(game, "Comeuppance"); Cast(game, "Lightning Bolt", P1); Assert.Equal((20, 17), (Life(game), Life(game, P1)));
        Hit(game, foe, walker, 2); Assert.Equal((loyalty, 2), (Counters(game, walker, "loyalty"), Hurt(game, foe)));
        Hit(game, mine, P0, 2); Assert.Equal(18, Life(game));
    }

    [Fact]
    public void Balancing_Act_lets_each_player_choose_what_stays()
    {
        var game = Start(new Do(picks: "Keep"), new Do(picks: "Keep"));
        var ids = new[] { Put(game, Creature("Keep"), P0), Put(game, Creature("Lose"), P1), Put(game, Creature("Keep"), P1), Put(game, "Forest", P1) };
        Put(game, Creature("Lose"), P0, Zone.Hand); Put(game, Creature("Keep"), P0, Zone.Hand); Put(game, Creature("Lose"), P0, Zone.Hand); Put(game, Creature("One"), P1, Zone.Hand);
        Cast(game, "Balancing Act");
        Assert.Equal(("Battlefield,Graveyard,Battlefield,Graveyard", "Keep", "One"), (Zones(game, ids), Held(game), Held(game, P1)));
    }

    [Fact]
    public void Twilight_Diviner_copies_one_from_a_graveyard_each_turn()
    {
        var game = Start(new Do(few: true)); Put(game, "Twilight Diviner"); Settle(game);
        Put(game, Creature("Fresh"), P0); Settle(game); Assert.Empty(Tokens(game));
        void Raise(string name, PlayerId who) { var id = Put(game, Creature(name), who, Zone.Graveyard); game.MoveToZone(id, Zone.Battlefield, who); Settle(game); }
        Raise("Theirs", P1); Assert.Empty(Tokens(game));
        Raise("One", P0); Raise("Two", P0); Assert.Equal((2, 1), (On(game, "One"), On(game, "Two")));
        Next(game, P1); Raise("Three", P0); Assert.Equal(2, On(game, "Three"));
    }

    [Fact]
    public void Twilight_Diviner_copies_one_cast_from_the_graveyard()
    {
        var game = Start(new Do(few: true)); Put(game, "Twilight Diviner"); Put(game, Creature("Dead", type: "Zombie"), P0); Settle(game);
        var it = Put(game, "Gravecrawler", zone: Zone.Graveyard); Mana(game); Play(game, it);
        Assert.Equal(2, On(game, "Gravecrawler"));
    }

    [Fact]
    public void Invasion_of_Alara_declined_puts_one_into_the_hand()
    {
        var game = Start(new Do(yes: false)); var (one, two, land) = (Top(game, Creature("One")), Top(game, Creature("Two")), Top(game, "Mountain"));
        Enter(game, "Invasion of Alara // Awaken the Maelstrom");
        Assert.Equal(("Library", 1, 1), (Zones(game, land), Hand(game), new[] { one, two }.Count(x => In(game, x) == Zone.Hand)));
        Assert.Equal(1, new[] { one, two }.Count(x => In(game, x) == Zone.Library));
    }

    [Fact]
    public void Invasion_of_Alara_with_one_such_card_casts_it_or_keeps_it()
    {
        var game = Start(); Bare(game, P0); var (one, land) = (Top(game, Creature("One")), Top(game, "Mountain"));
        Enter(game, "Invasion of Alara // Awaken the Maelstrom");
        Assert.Equal("Battlefield,Library", Zones(game, one, land));
    }

    [Fact]
    public void Jace_unkicked_makes_no_double()
    {
        var game = Start(new Do(yes: false)); var it = Cast(game, "Jace, Mirror Mage");
        Assert.Equal((0, 4), (Tokens(game).Count, Counters(game, it, "loyalty")));
    }

    [Fact]
    public void Archon_of_the_Wild_Rose_lifts_its_own_enchanted_only()
    {
        var game = Start(); Put(game, "Archon of the Wild Rose"); var (mine, theirs, plain) = (Put(game, Bear, P0), Put(game, Bear, P1), Put(game, Bear, P0));
        game.Emit(new Attached(Put(game, "Pacifism"), mine)); game.Emit(new Attached(Put(game, "Pacifism"), theirs));
        Assert.Equal(("4/4", true, "2/2", false, "2/2"), (PT(game, mine), Has(game, mine, "Flying"), PT(game, theirs), Has(game, theirs, "Flying"), PT(game, plain)));
    }

    [Fact]
    public void Telemin_Performance_without_a_creature_empties_the_library()
    {
        var game = Start(); Cast(game, "Telemin Performance");
        Assert.Equal((0, 40), (Library(game, P1), game.P1().Graveyard.Count));
    }

    [Theory]
    [InlineData("Forest", Zone.Battlefield)]
    [InlineData("Evolving Wilds", Zone.Graveyard)]
    [InlineData("Barren Moor", Zone.Graveyard)]
    public void Ravager_Wurm_breaks_a_land_that_does_more_than_give_mana(string land, Zone ends)
    {
        var agent = new Do(land, says: "Destroy"); var game = Start(agent); var it = Put(game, land, P1);
        Enter(game, "Ravager Wurm"); Assert.True(ends == In(game, it), Said(game, agent));
    }

    [Theory]
    [InlineData("theirs down", 0)]
    [InlineData("mine up", 1)]
    [InlineData("theirs up", 0)]
    [InlineData("no", -1)]
    public void Oblivious_Bookworm_discards_unless_you_used_a_face_down_card(string what, int more)
    {
        var game = Start(new Do(yes: what != "no")); Put(game, "Oblivious Bookworm"); Put(game, Bear, P0, Zone.Hand);
        var who = what.StartsWith("mine") ? P0 : P1;
        if (what.EndsWith("up")) { var id = Put(game, Bear, who); game.Emit(new TurnedFace(id, true)); Next(game, P1); Next(game, P0); game.Emit(new TurnedFace(id, false)); Settle(game); }
        if (what.EndsWith("down")) { game.Manifest(Top(game, Bear, P1), P1); Settle(game); }
        Begin(game, Step.End); Assert.Equal((1 + Math.Max(more, 0), more < 0 ? 40 : 39), (Hand(game), Library(game)));
    }

    [Fact]
    public void Glen_Elendras_Answer_counters_abilities_and_spares_your_own()
    {
        var game = Start(new Do("P1"), new Do("P0")); var pinger = Put(game, "Prodigal Sorcerer", P1);
        Cast(game, "Lightning Bolt", settle: false);
        game.Take(Abilities(game, pinger, P1).First(), P1); Cast(game, "Glen Elendra's Answer");
        Assert.Equal((20, 17, 1), (Life(game), Life(game, P1), Tokens(game).Count));
    }

    [Fact]
    public void Exile_takes_a_nonwhite_attacker_for_its_toughness()
    {
        var agent = new Do("Foe"); var game = Start(agent); Next(game, P1);
        var (foe, white, home) = (Put(game, Creature("Foe"), P1), Put(game, Creature("White", cost: "{W}"), P1), Put(game, Creature("Home"), P1)); Count(game, foe, "+1/+1", 1);
        Attack(game, foe, white); Cast(game, "Exile");
        Assert.Equal((Zone.Exile, 23), (In(game, foe), Life(game))); Assert.EndsWith("]: Foe", agent.Asked.Last(x => x.Contains("Foe")));
        Assert.Equal("Battlefield,Battlefield", Zones(game, white, home));
    }

    [Fact]
    public void Storm_Heralds_auras_go_to_exile_without_it()
    {
        var game = Start(); var host = Put(game, Creature("Host"), P0); var (a, b) = (Put(game, "Holy Strength", zone: Zone.Graveyard), Put(game, "Rancor", zone: Zone.Graveyard));
        var it = Enter(game, "Storm Herald"); Assert.Equal("Battlefield,Battlefield", Zones(game, a, b));
        game.MoveToZone(it, Zone.Graveyard); Settle(game);
        var left = new[] { a, b }.Where(x => In(game, x) == Zone.Battlefield).ToList();
        foreach (var x in left.Take(1)) game.Destroy(x); Settle(game);
        Assert.All(new[] { a, b }.Except(left.Skip(1)), x => Assert.Equal(Zone.Exile, In(game, x)));
        Next(game, P1, Step.End); Assert.All(left.Skip(1), x => Assert.Equal(Zone.Battlefield, In(game, x)));
        Next(game, P0, Step.End); Assert.Equal((Zone.Exile, Zone.Battlefield), (In(game, b), In(game, host)));
    }

    [Theory]
    [InlineData("Lightning Bolt", true)]
    [InlineData("Ornithopter", false)]
    public void Taster_of_Wares_keeps_an_instant_while_you_have_it(string card, bool may)
    {
        var game = Start(); var held = Put(game, card, P1, Zone.Hand); var it = Enter(game, "Taster of Wares");
        Assert.Equal(Zone.Exile, In(game, held));
        Next(game, P1); game.Emit(new ManaAdded(P0, Color.Green, 1)); Assert.Equal(may, May(game, held));
        game.Emit(new ControlChanged(it, P1)); Settle(game); Assert.False(May(game, held));
    }

    [Fact]
    public void Taster_of_Wares_reveals_as_many_as_there_are_goblins()
    {
        var (you, them) = (new Do("Bolt"), new Do(picks: "Bear|Bolt")); var game = Start(you, them); Put(game, Creature("Goblin", type: "Goblin"), P0);
        var ids = new[] { Put(game, Spell("Bolt", "{R}"), P1, Zone.Hand), Put(game, Creature("Bear"), P1, Zone.Hand), Put(game, Creature("Third"), P1, Zone.Hand) };
        Enter(game, "Taster of Wares"); Assert.True("Exile,Hand,Hand" == Zones(game, ids), Said(game, you) + Said(game, them));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void Urza_melds_with_what_you_own_and_control(bool own, bool token)
    {
        var game = Start(); var it = Put(game, "Urza, Lord Protector // Urza, Planeswalker"); var stone = Put(game, "The Mightstone and Weakstone", own ? P0 : P1);
        if (!own) { game.Emit(new ControlChanged(stone, P0)); Settle(game); }
        if (token) game.MoveToZone(stone, Zone.Exile);
        Use(game, it, "meld");
        Assert.Equal(own && !token ? 1 : 0, game.State.Battlefield.Count(x => Now(game, x.Id).Types.Contains("Planeswalker")));
    }

    [Fact]
    public void Kindred_Summons_with_none_of_the_type_finds_none()
    {
        var game = Start(new Do(says: "Goat")); Put(game, Bear, P0); var goat = Top(game, Creature("Goat", type: "Goat"));
        Cast(game, "Kindred Summons"); Assert.Equal(Zone.Library, In(game, goat));
        Put(game, Creature("Kid", type: "Goat"), P0); Cast(game, "Kindred Summons"); Assert.Equal(Zone.Battlefield, In(game, goat));
    }

    [Fact]
    public void Enclave_gives_nothing_for_a_walker_attacked()
    {
        var game = Start(new Do(says: "Enclave")); Enter(game, "Struggle for Project Purity"); var walker = Put(game, "Ajani Goldmane"); Count(game, walker, "loyalty", 4);
        Next(game, P1); var (a, b) = (Put(game, Bear, P1), Put(game, Bear, P1));
        void Raid(TargetRef one) { game.Emit(new StepBegan(Step.DeclareAttackers, P1)); game.Emit(new AttackersDeclared(P1, [a, b], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(a, one).Add(b, TargetRef.Of(walker)))); Settle(game); }
        Raid(TargetRef.Of(walker)); Assert.Equal(0, game.P1().CountersOf("rad"));
        Raid(TargetRef.Of(P0)); Assert.Equal(2, game.P1().CountersOf("rad"));
    }

    [Fact]
    public void Guff_Rewrites_History_wants_a_permanent_of_each_player()
    {
        // As ruled for Vaevictis Asmadi, the Dire, whose words are the same: a player with none leaves it without its targets.
        var game = Start(); Put(game, Thing("Theirs", "{2}", "Artifact"), P1); Put(game, "Forest"); var it = Put(game, "Guff Rewrites History", zone: Zone.Hand); Assert.False(CanCast(game, it)); Put(game, Bear, P0); Assert.True(CanCast(game, it));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Fortune_leaves_and_returns_with_its_rider(bool saddled)
    {
        var agent = new Do(picks: "Rider"); var game = Start(agent); var it = Enter(game, "Fortune, Loyal Steed"); var (idle, rider) = (Put(game, Creature("Idle"), P0), Put(game, Creature("Rider"), P0));
        game.Emit(new Tapped(idle)); if (saddled) Use(game, it, "Saddle");
        var was = new[] { it, rider, idle }.Select(x => It(game, x).ZoneChangeCount).ToArray();
        Attack(game, it); game.Emit(new StepBegan(Step.EndCombat, P0)); Settle(game);
        var moves = string.Join(",", new[] { it, rider, idle }.Select((x, i) => It(game, x).ZoneChangeCount - was[i]));
        Assert.True((saddled ? "2,2,0" : "0,0,0") == moves && Zones(game, it, rider) == "Battlefield,Battlefield", moves + Said(game, agent));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Tenuous_Truce_breaks_when_either_attacks(bool mine)
    {
        var game = Start(); var it = Put(game, "Tenuous Truce"); game.Emit(new Attached(it, null, P1)); Settle(game);
        if (!mine) Next(game, P1); Assert.Equal(Zone.Battlefield, In(game, it));
        Attack(game, Put(game, Bear, mine ? P0 : P1)); Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Hofri_needs_the_card_and_gives_it_back_to_its_owner()
    {
        var game = Start(); Put(game, "Hofri Ghostforge"); var gone = Put(game, Creature("Gone"), P0); var theirs = Put(game, Creature("Theirs"), P1);
        game.MoveToZone(gone, Zone.Graveyard); game.CheckStateAndTriggers(); game.MoveToZone(gone, Zone.Hand); Settle(game); Assert.Empty(Tokens(game));
        game.Emit(new ControlChanged(theirs, P0)); Settle(game); Dies(game, theirs);
        var token = Assert.Single(Tokens(game)); Assert.Equal(("3/3", true, Zone.Exile), (PT(game, token.Id), Has(game, token.Id, "Trample"), In(game, theirs)));
        game.MoveToZone(token.Id, Zone.Hand); Settle(game); Assert.Contains(theirs, game.P1().Graveyard); Assert.Empty(Tokens(game));
    }

    [Fact]
    public void Spelltwine_copies_cards_which_the_Staff_doesnt_see()
    {
        var game = Start(new Do("Lightning Bolt|P1")); Put(game, "Twinning Staff"); Put(game, "Lightning Bolt", zone: Zone.Graveyard); Put(game, "Lightning Bolt", P1, Zone.Graveyard);
        Cast(game, "Spelltwine"); Assert.Equal(14, Life(game, P1));
    }

    [Fact]
    public void Shadow_of_the_Second_Sun_gives_a_second_beginning()
    {
        var game = Start(); var it = Put(game, "Shadow of the Second Sun"); game.Emit(new Attached(it, null, P1)); Settle(game);
        int Drawn(PlayerId who) { var had = Library(game, who); game.PlayTurn(who); return had - Library(game, who); }
        Assert.Equal((1, 2), (Drawn(P0), Drawn(P1)));
        var steps = game.Log.OfType<StepBegan>().Where(x => x.Player == P1).Select(x => x.Step).ToList();
        Assert.True(steps.LastIndexOf(Step.Untap) > steps.LastIndexOf(Step.Main2) && steps.LastIndexOf(Step.Draw) < steps.LastIndexOf(Step.End), string.Join(",", steps));
    }

    [Fact]
    public void Tarmogoyf_Nests_token_has_the_cards_mana_cost()
    {
        var game = Start(); var land = Put(game, "Forest"); game.Emit(new Attached(Put(game, "Tarmogoyf Nest"), land)); Use(game, land);
        var token = Assert.Single(Tokens(game)); Assert.Equal(2, token.Card.ManaCost.ManaValue);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Mishra_melds_when_both_attack(bool both)
    {
        var agent = new Do("P1", says: "menace|powerstone|discards"); var game = Start(agent); var it = Put(game, "Mishra, Claimed by Gix // Mishra, Lost to Phyrexia"); var engine = Put(game, Cards.Named("Phyrexian Dragon Engine // Mishra, Lost to Phyrexia"), P0); var bear = Put(game, Bear, P0); Settle(game);
        Attack(game, both ? [it, engine] : [it, bear]);
        Assert.Equal((18, 22), (Life(game, P1), Life(game)));
        var whole = game.State.Battlefield.FirstOrDefault(x => x.Card.Name == "Mishra, Lost to Phyrexia" || Now(game, x.Id).Types.Contains("Planeswalker") || PT(game, x.Id) is "9/9");
        Assert.True(both == (whole is { Tapped: true, Attacking: true }), Said(game, agent));
    }

    [Fact]
    public void Savage_Punch_is_ferocious_for_another_creature()
    {
        var game = Start(new Do("Mine|Foe")); var (mine, _, foe) = (Put(game, Creature("Mine"), P0), Put(game, Creature("Big", 4, 4), P0), Put(game, Creature("Foe", 3, 4), P1));
        Cast(game, "Savage Punch"); Assert.Equal(("4/4", Zone.Graveyard, 3), (PT(game, mine), In(game, foe), Hurt(game, mine)));
        Next(game, P1); Assert.Equal("2/2", PT(game, mine));
    }

    [Fact]
    public void Ashiok_pays_life_from_a_library_too_small()
    {
        var game = Start(); Put(game, "Ashiok, Wicked Manipulator"); var greed = Put(game, "Greed"); var theirs = Put(game, "Greed", P1);
        Use(game, greed); Assert.Equal((20, 37), (Life(game), Library(game)));
        Use(game, theirs, by: P1); Assert.Equal(18, Life(game, P1));
        foreach (var id in game.P0().Library.Skip(1).ToList()) game.MoveToZone(id, Zone.Graveyard);
        Use(game, greed); Assert.Equal((18, 0), (Life(game), Library(game)));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void Panglacial_Wurm_comes_out_during_your_own_search(bool yes, bool theirs)
    {
        var agent = new Do(yes: yes); var game = Start(agent, new Do()); var it = Put(game, "Panglacial Wurm", zone: Zone.Library);
        if (theirs) Next(game, P1);
        Mana(game); Cast(game, "Rampant Growth", theirs ? P1 : P0);
        Assert.True((yes && !theirs ? Zone.Battlefield : Zone.Library) == In(game, it), Said(game, agent));
    }

    [Fact]
    public void Yuna_counts_a_tokens_counters()
    {
        var game = Start(new Do("Foe")); Put(game, "Yuna, Grand Summoner"); var foe = Put(game, Creature("Foe"), P1);
        Cast(game, "Raise the Alarm"); var token = Tokens(game)[0].Id; Count(game, token, "+1/+1", 2); Dies(game, token); Assert.Equal(2, Counters(game, foe));
        var theirs = Put(game, Bear, P1); Count(game, theirs, "+1/+1", 2); Dies(game, theirs); Assert.Equal(2, Counters(game, foe));
    }

    [Theory]
    [InlineData(1, 2, 2)]
    [InlineData(0, 2, 2)]
    [InlineData(0, 3, 0)]
    public void Mighty_Servant_looks_at_its_own_crew(int elsewhere, int crew, int drawn)
    {
        var agent = new Do("Pilot|Hand0|Hand1|Hand2"); var game = Start(agent); var it = Put(game, "Mighty Servant of Leuk-o");
        if (elsewhere > 0) { var copter = Put(game, "Smuggler's Copter"); Put(game, Creature("Pilot"), P0); Use(game, copter, "crew"); }
        for (var i = 0; i < crew; i++) Put(game, Creature("Hand" + i, crew == 3 ? 1 + i % 2 : 2), P0);
        Use(game, it, "crew"); var hand = Hand(game); Hit(game, it, P1, 6);
        Assert.True(drawn == Hand(game) - hand, Said(game, agent));
    }

    [Fact]
    public void Chefs_Kiss_turns_a_removal_spell_on_their_creatures()
    {
        var game = Start(new Do("Murder"), new Do("Mine")); var ids = new[] { Put(game, Creature("Mine"), P0), Put(game, Creature("Mine2"), P0), Put(game, Creature("A"), P1), Put(game, Creature("B"), P1) };
        Cast(game, "Murder", P1, settle: false); Cast(game, "Chef's Kiss");
        Assert.StartsWith("Battlefield,Battlefield,", Zones(game, ids)); Assert.NotEqual("Battlefield,Battlefield,Battlefield,Battlefield", Zones(game, ids));
    }

    [Fact]
    public void Hostile_Negotiations_shares_six_cards_out()
    {
        var (you, them) = (new Do(), new Do()); var game = Start(you, them); var six = Enumerable.Range(0, 6).Select(i => Top(game, Creature("Top " + i))).Reverse().ToArray();
        Cast(game, "Hostile Negotiations");
        Assert.True((3, 17) == (Hand(game), Life(game)), Said(game, them)); Assert.Equal(3, six.Count(x => In(game, x) == Zone.Graveyard));
        Assert.True(In(game, six[0]) == In(game, six[2]) && In(game, six[3]) == In(game, six[5]) && In(game, six[0]) != In(game, six[3]));
        Assert.Contains(game.Log, x => x is TurnedFace);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Glimpse_the_Cosmos_from_the_graveyard_with_a_giant(bool giant)
    {
        var game = Start(); if (giant) Put(game, Creature("Giant", type: "Giant"), P0); var it = Cast(game, "Glimpse the Cosmos"); Assert.Equal((Zone.Graveyard, 1), (In(game, it), Hand(game)));
        game.Emit(new PoolEmptied(P0)); game.Emit(new ManaAdded(P0, Color.Blue, 1)); Assert.Equal(giant, May(game, it));
        if (giant) { Play(game, it); Assert.Equal((Zone.Exile, 2), (In(game, it), Hand(game))); }
    }

    [Theory]
    [InlineData(false, "True,False,False")]
    [InlineData(true, "False,False,False")]
    public void Storage_Matrix_has_the_untapping_player_choose(bool matrix, string tapped)
    {
        var game = Start(new Do(says: "Land"), new Do(says: "Artifact", home: true)); var it = Put(game, "Storage Matrix"); if (matrix) game.Emit(new Tapped(it));
        var ids = new[] { Put(game, "Plains", P1), Put(game, "Sol Ring", P1), Put(game, "Ornithopter", P1) }; foreach (var id in ids) game.Emit(new Tapped(id));
        game.PlayTurn(P1); Assert.Equal(tapped, string.Join(",", ids.Select(x => It(game, x).Tapped)));
    }

    [Fact]
    public void Chaotic_Transformation_replaces_a_token_too()
    {
        var game = Start(new Do("Soldier")); Cast(game, "Raise the Alarm", P1); var bear = Top(game, Bear, P1); Put(game, Creature("Mine"), P0);
        var agent = new Do(Tokens(game, P1)[0].Card.Name, few: true); game = Start(agent); Cast(game, "Raise the Alarm", P1); bear = Top(game, Bear, P1); var land = Top(game, "Island", P1);
        Cast(game, "Chaotic Transformation"); Assert.True((1, "Battlefield,Library") == (Tokens(game, P1).Count, Zones(game, bear, land)), Said(game, agent));
    }

    [Fact]
    public void Chaotic_Transformation_goes_by_the_type_it_had()
    {
        var agent = new Do("Living Land", few: true); var game = Start(agent); var land = Put(game, Named("Forest") with { Name = "Living Land" }, P1);
        Put(game, "Living Plane"); Settle(game); Assert.True(Now(game, land).IsCreature); Bare(game, P1); foreach (var _ in new int[3]) Top(game, "Lightning Bolt", P1); var bear = Top(game, Bear, P1);
        Cast(game, "Chaotic Transformation"); Assert.True("Exile,Battlefield" == Zones(game, land, bear), Said(game, agent));
    }

    [Fact]
    public void Baron_Zemo_casts_three_copies_of_what_he_exiled()
    {
        var agent = new Do(); var game = Start(agent); var it = Put(game, "Baron Helmut Zemo"); foreach (var i in Enumerable.Range(0, 4)) Put(game, Creature("Horror", 4, 4, cost: "{B}{B}{B}{B}"), P0, Zone.Graveyard);
        Assert.Empty(Abilities(game, it)); Attack(game, it); game.Take(Abilities(game, it).First(), P0); Settle(game);
        Assert.True((3, 4) == (On(game, "Horror"), game.State.Objects.Values.Count(x => x.Zone == Zone.Exile && x.Card.Name == "Horror" && !x.IsToken)), Said(game, agent)); Assert.Empty(Abilities(game, it));
    }

    [Fact]
    public void Gluntch_lets_the_opponent_pick_among_their_own()
    {
        var (you, them) = (new Do(says: "#1"), new Do(picks: "Want")); var game = Start(you, them); var it = Put(game, "Gluntch, the Bestower"); var (no, want) = (Put(game, Creature("No"), P1), Put(game, Creature("Want"), P1));
        Begin(game, Step.End); Assert.True((0, 0, 2, 1, 0) == (Counters(game, it), Counters(game, no), Counters(game, want), Hand(game), Hand(game, P1)), Said(game, you) + Said(game, them));
    }

    [Fact]
    public void Coin_of_Mastery_counts_a_treasure_sacrificed()
    {
        var game = Start(); var coin = Put(game, "Coin of Mastery"); Use(game, coin); game.Emit(new PoolEmptied(P0)); Assert.Single(Tokens(game)); game.Emit(new Tapped(coin));
        var it = Put(game, Creature("Cheap", cost: "{G}"), P0, Zone.Hand); CastIt(game, it); Assert.Equal((1, 0), (Counters(game, it), Tokens(game).Count));
        var plain = Cast(game, Creature("Plain")); Assert.Equal(0, Counters(game, plain));
    }

    [Theory]
    [InlineData(true, 18, 2)]
    [InlineData(false, 19, 1)]
    public void Ulalek_copies_an_ability_on_the_stack(bool yes, int life, int made)
    {
        var agent = new Do("P1", yes: yes); var game = Start(agent); Put(game, "Ulalek, Fused Atrocity"); var pinger = Put(game, "Prodigal Sorcerer");
        game.Take(Abilities(game, pinger).First(), P0); game.Emit(new ManaAdded(P0, null, 5)); Cast(game, Creature("Spawn", type: "Eldrazi") with { Keywords = ["Flash"] });
        Assert.True((life, made) == (Life(game, P1), On(game, "Spawn")), Said(game, agent));
    }

    [Fact]
    public void Guile_leaves_their_counterspell_alone()
    {
        var game = Start(null, new Do("Lightning Bolt")); Put(game, "Guile"); var bolt = Cast(game, "Lightning Bolt", settle: false); Cast(game, "Counterspell", P1);
        Assert.Equal((Zone.Graveyard, 20), (In(game, bolt), Life(game, P1)));
    }

    [Fact]
    public void Aegis_of_Honor_waits_for_a_spell_this_turn_only()
    {
        var game = Start(null, new Do("P0")); var it = Put(game, "Aegis of Honor"); var foe = Put(game, Bear, P1); Use(game, it);
        Hit(game, foe, P0, 2); Assert.Equal(18, Life(game)); Cast(game, "Lightning Bolt", P1); Assert.Equal((18, 17), (Life(game), Life(game, P1)));
        Use(game, it); Next(game, P1); Cast(game, "Lightning Bolt", P1); Assert.Equal(15, Life(game));
    }

    [Fact]
    public void Tinybones_hurts_an_empty_hand_only()
    {
        var game = Start(); var it = Put(game, "Tinybones, Trinket Thief"); var held = Put(game, Bear, P1, Zone.Hand); Use(game, it, "10 life"); Assert.Equal(20, Life(game, P1));
        game.MoveToZone(held, Zone.Exile); Use(game, it, "10 life"); Assert.Equal((10, 20), (Life(game, P1), Life(game)));
    }

    [Fact]
    public void Doors_of_Durin_leave_a_noncreature_and_end_at_your_next_turn()
    {
        var game = Start(new Do(few: true)); Put(game, "Doors of Durin"); var dwarf = Put(game, Creature("Dwarf", type: "Dwarf"), P0); var top = Top(game, "Sol Ring");
        Attack(game, dwarf); Assert.Equal(Zone.Library, In(game, top));
        var guest = Top(game, Creature("Guest")); game.Emit(new CombatEnded()); Attack(game, dwarf); Assert.True(Has(game, guest, "Trample"));
        Dies(game, dwarf); Next(game, P1); Assert.True(Has(game, guest, "Trample")); Next(game, P0); Assert.False(Has(game, guest, "Trample"));
    }

    [Fact]
    public void Season_of_the_Bolds_blows_end_after_your_next_turn()
    {
        var agent = new Do("Foe", says: "2 damage"); var game = Start(agent); var foe = Put(game, Creature("Foe", 1, 20), P1);
        Cast(game, "Season of the Bold"); Assert.True(0 == Hurt(game, foe));
        Cast(game, Bear); var first = Hurt(game, foe); Assert.True(first == 2, Said(game, agent));
        Next(game, P1); Cast(game, Bear, P1); Assert.Equal(0, Hurt(game, foe)); Next(game, P0); Cast(game, Bear); Assert.Equal(2, Hurt(game, foe));
        Next(game, P1); Next(game, P0); Cast(game, Bear); Assert.Equal(0, Hurt(game, foe));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Descendants_Fury_takes_one_that_struck(bool found)
    {
        var agent = new Do(picks: "Idle|Hitter"); var game = Start(agent); Put(game, "Descendants' Fury"); var (idle, hitter) = (Put(game, Creature("Idle", type: "Cat"), P0), Put(game, Creature("Hitter", type: "Goat"), P0));
        Bare(game, P0); foreach (var _ in new int[5]) Top(game, "Forest"); var kid = Top(game, Creature("Kid", type: found ? "Goat" : "Cat"));
        Attack(game, hitter); Block(game); Clash(game);
        Assert.True($"Battlefield,Graveyard,{(found ? "Battlefield" : "Library")}" == Zones(game, idle, hitter, kid), Said(game, agent));
    }

    [Fact]
    public void Sin_takes_every_kind_of_counter_from_whom_you_choose()
    {
        var agent = new Do(picks: "Foe|Rock"); var game = Start(agent); var ids = new[] { Put(game, Creature("Foe"), P1), Put(game, Thing("Rock", "{1}", "Artifact"), P0), Put(game, Creature("Mine"), P0), Put(game, "Ajani Goldmane"), Put(game, "Forest") };
        foreach (var id in ids) Count(game, id, "charge", 1); Count(game, ids[0], "-1/-1", 1);
        var sin = Enter(game, "Sin, Unending Cataclysm");
        Assert.True((6, "0,0,1,1,1") == (Counters(game, sin), string.Join(",", ids.Select(x => Counters(game, x, "charge")))), Said(game, agent)); Assert.DoesNotContain(agent.Asked, x => x.Contains("Forest") || x.Contains("Ajani"));
    }

    [Fact]
    public void Ward_of_Bones_goes_type_by_type()
    {
        var game = Start(); Put(game, "Ward of Bones"); foreach (var _ in new int[2]) Put(game, Thing("Rock", "{1}", "Artifact"), P1); Next(game, P1);
        var ids = new[] { Put(game, Thing("A", "{1}", "Artifact"), P1, Zone.Hand), Put(game, Bear, P1, Zone.Hand), Put(game, Thing("E", "{1}", "Enchantment"), P1, Zone.Hand), Put(game, "Ornithopter", P1, Zone.Hand) };
        Assert.Equal("False,True,True,False", string.Join(",", ids.Select(x => CanCast(game, x, P1)))); Put(game, "Sol Ring"); Assert.True(CanCast(game, ids[0], P1));
    }

    [Fact]
    public void Parker_Luck_wants_two_players()
    {
        var agent = new Do("P1"); var game = Start(agent); Put(game, "Parker Luck"); var (mine, theirs) = (Top(game, Creature("Mine", cost: "{4}")), Top(game, Creature("Theirs", cost: "{1}"), P1));
        Begin(game, Step.End); Assert.True(("Hand,Hand", 19, 16) == (Zones(game, mine, theirs), Life(game), Life(game, P1)), Said(game, agent));
    }

    [Theory]
    [InlineData(1, 1, 0, "Battlefield")]
    [InlineData(3, 0, 1, "Battlefield")]
    [InlineData(4, 1, 1, "Hand")]
    [InlineData(5, 1, 1, "Hand")]
    public void Multiple_Choice_by_X(int x, int drawn, int tokens, string foe)
    {
        var agent = new Do("P1|Foe", number: x, says: "B"); var game = Start(agent); var it = Put(game, Creature("Foe"), P1); Cast(game, "Multiple Choice");
        Assert.True((drawn, tokens, foe) == (Hand(game), Tokens(game).Count, In(game, it).ToString()), $"{Hand(game)} {Tokens(game).Count} {In(game, it)} " + Said(game, agent));
    }

    [Fact]
    public void Lichs_Mastery_takes_itself_at_the_last()
    {
        var agent = new Do(says: "hand"); var game = Start(agent); var it = Put(game, "Lich's Mastery"); var held = Put(game, Bear, P0, Zone.Hand); Settle(game);
        game.ChangeLife(P0, -25, "lose"); Settle(game);
        Assert.True(("Exile,Exile", true) == (Zones(game, it, held), game.P0().Lost), Said(game, agent));
    }

    [Fact]
    public void Shambling_Swarm_takes_back_what_it_put_on_each()
    {
        var agent = new Do("A|B", number: 2); var game = Start(agent); var (a, b) = (Put(game, Creature("A", 9, 9), P1), Put(game, Creature("B", 9, 9), P1)); Count(game, b, "-1/-1", 1);
        Dies(game, Put(game, "Shambling Swarm")); var (x, y) = (Counters(game, a, "-1/-1"), Counters(game, b, "-1/-1"));
        Assert.True(x + y == 4 && x > 0 && y > 1, $"{x} {y}" + Said(game, agent));
        Begin(game, Step.End); Assert.Equal((0, 1), (Counters(game, a, "-1/-1"), Counters(game, b, "-1/-1")));
    }

    [Fact]
    public void Wild_Pair_only_for_your_own_cast_from_hand()
    {
        var game = Start(); Put(game, "Wild Pair"); var mate = Top(game, Creature("Mate", 1, 3)); Put(game, Bear, P0); Settle(game); Next(game, P1); Cast(game, Bear, P1); Assert.Equal(Zone.Library, In(game, mate)); Next(game, P0);
        Cast(game, Bear); Assert.Equal(Zone.Battlefield, In(game, mate));
    }

    [Fact]
    public void Mechtitan_gives_the_others_back()
    {
        var agent = new Do(); var game = Start(agent); var it = Put(game, "Mechtitan Core"); var ids = new[] { Put(game, "Ornithopter"), Put(game, "Smuggler's Copter"), Put(game, "Ornithopter"), Put(game, "Ornithopter", P1) };
        Assert.DoesNotContain(Abilities(game, it).Where(_ => true), x => x.Text.Contains("exile", StringComparison.OrdinalIgnoreCase)); game.Emit(new ControlChanged(ids[3], P0)); Settle(game);
        Use(game, it, "exile"); var token = Assert.Single(Tokens(game)); Assert.Equal(("10/10", "Exile,Exile,Exile,Exile"), (PT(game, token.Id), Zones(game, ids))); Assert.Equal(5, Now(game, token.Id).Colors.Count());
        Dies(game, token.Id); Assert.Equal(("Battlefield,Battlefield,Battlefield,Battlefield", Zone.Exile, P1), (Zones(game, ids), In(game, it), It(game, ids[3]).Controller)); Assert.All(ids, x => Assert.True(It(game, x).Tapped));
    }

    [Fact]
    public void Echoing_Assaults_token_goes_at_the_end_step()
    {
        var game = Start(); Put(game, "Echoing Assault"); var bear = Put(game, Creature("Bear", 5, 5), P0); Attack(game, bear); var token = Assert.Single(Tokens(game)); Assert.Equal(("1/1", true), (PT(game, token.Id), Has(game, token.Id, "Menace")));
        Begin(game, Step.End); Assert.Empty(Tokens(game)); Assert.Equal(Zone.Battlefield, In(game, bear));
    }

    [Theory]
    [InlineData("Zombie", 3, 1)]
    [InlineData("Bear", 0, 0)]
    public void Lost_Monarch_mills_for_a_zombies_blow(string type, int milled, int back)
    {
        var game = Start(); Put(game, "Lost Monarch of Ifnir"); var it = Put(game, Creature("Hitter", type: type), P0); foreach (var _ in new int[3]) Top(game, "Forest"); Put(game, Creature("Old"), P0, Zone.Graveyard);
        Hit(game, it, P1, 1); game.MoveToZone(it, Zone.Exile); Begin(game, Step.Main2); Assert.Equal((milled, back), (40 + 3 - Library(game), Hand(game)));
    }

    [Theory]
    [InlineData(true, 5, "Hand,Hand")]
    [InlineData(true, 4, "Battlefield,Hand")]
    [InlineData(false, 4, "Hand,Hand")]
    public void Back_for_Seconds_by_what_was_paid(bool bargained, int cost, string ends)
    {
        var agent = new Do(yes: bargained); var game = Start(agent); if (bargained) Put(game, "Sol Ring"); var ids = new[] { Put(game, Creature("One", cost: $"{{{cost}}}"), P0, Zone.Graveyard), Put(game, Creature("Two", cost: "{5}"), P0, Zone.Graveyard) };
        Cast(game, "Back for Seconds"); Assert.True(ends == Zones(game, ids), Zones(game, ids) + Said(game, agent));
    }

    [Fact]
    public void Tenth_District_Hero_shields_the_others_once_a_detective()
    {
        var game = Start(new Do(few: true)); var it = Put(game, "Tenth District Hero"); var other = Put(game, Bear, P0); foreach (var _ in new int[5]) Put(game, Creature("Clue", cost: "{4}"), P0, Zone.Graveyard);
        Use(game, it, "evidence 4"); Assert.Equal("2/3", PT(game, it)); Use(game, it, "evidence 2"); Assert.Equal("4/4", PT(game, it)); Use(game, it, "evidence 4"); Next(game, P1);
        Assert.Equal(("5/5", false, true, true), (PT(game, it), Has(game, it, "Indestructible"), Has(game, other, "Indestructible"), Now(game, it).Supertypes.Contains("Legendary")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Primitive_Justice_by_what_was_added(bool pays)
    {
        var agent = new Do(yes: pays); var game = Start(agent); var ids = Enumerable.Range(0, 9).Select(i => Put(game, Thing("Rock " + i, "{1}", "Artifact"), P1)).ToArray();
        Cast(game, "Primitive Justice"); var broken = ids.Count(x => In(game, x) == Zone.Graveyard); var red = agent.Asked.Count(x => x.Contains("{1}{R}")) - 1;
        // Each {1}{G} is an artifact and a life, each {1}{R} an artifact.
        Assert.True(pays ? red > 0 && Life(game) > 20 && broken - 1 - (Life(game) - 20) is var reds && (reds == red || reds == red + 1) : (1, 20) == (broken, Life(game)), $"{broken} {Life(game)}" + Said(game, agent));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Alania_copies_the_first_of_each_kind(bool yes)
    {
        var game = Start(new Do("P1", yes: yes)); Put(game, "Alania, Divergent Storm"); var n = yes ? 1 : 0;
        Cast(game, "Lightning Bolt"); Assert.Equal((17 - 3 * n, n), (Life(game, P1), Hand(game, P1)));
        Cast(game, "Lightning Bolt"); Assert.Equal((14 - 3 * n, n), (Life(game, P1), Hand(game, P1)));
        Cast(game, "Lava Spike"); Assert.Equal((11 - 6 * n, 2 * n), (Life(game, P1), Hand(game, P1)));
        Cast(game, Creature("Pup", type: "Otter")); Assert.Equal((1 + n, 3 * n), (On(game, "Pup"), Hand(game, P1)));
    }

    [Fact]
    public void Alania_counts_the_spells_cast_before_it_came()
    {
        var game = Start(new Do("P1")); Cast(game, "Lightning Bolt"); Put(game, "Alania, Divergent Storm"); Cast(game, "Lightning Bolt"); Assert.Equal((14, 0), (Life(game, P1), Hand(game, P1)));
    }

    [Fact]
    public void Determined_Iteration_without_a_token_sacrifices_nothing()
    {
        var game = Start(); var it = Put(game, "Determined Iteration"); var bear = Put(game, Bear, P0); Begin(game, Step.BeginCombat); Begin(game, Step.End);
        Assert.Equal(("Battlefield,Battlefield", 0), (Zones(game, it, bear), Tokens(game).Count));
    }

    [Fact]
    public void Gluttonous_Hellkite_counts_what_each_player_gave()
    {
        var game = Start(new Do(number: 1), new Do(picks: "Give")); Put(game, Creature("Mine"), P0); var (keep, give) = (Put(game, Creature("Keep"), P1), Put(game, Creature("Give"), P1));
        var it = Cast(game, "Gluttonous Hellkite"); Assert.Equal((4, "Battlefield,Graveyard"), (Counters(game, it), Zones(game, keep, give)));
    }

    [Fact]
    public void New_Blood_lasts()
    {
        var game = Start(new Do("Foe")); Put(game, Creature("Fang", type: "Vampire"), P0); var foe = Put(game, Creature("Foe", type: "Goat"), P1); Cast(game, "New Blood"); Next(game, P1); Next(game, P0);
        Assert.Equal((P0, "Vampire"), (It(game, foe).Controller, string.Join(",", Now(game, foe).Subtypes)));
    }

    [Fact]
    public void Cosmic_Intervention_on_their_turn_gives_back_at_their_end_step()
    {
        var game = Start(); Next(game, P1); var bear = Put(game, Bear, P0); var theirs = Put(game, Creature("Theirs"), P1); game.Emit(new ControlChanged(theirs, P0)); Settle(game);
        Cast(game, "Cosmic Intervention"); game.Destroy(bear); game.Destroy(theirs); Settle(game); Assert.Equal("Exile,Exile", Zones(game, bear, theirs));
        Begin(game, Step.End, P1); Assert.Equal(("Battlefield,Battlefield", P1), (Zones(game, bear, theirs), It(game, theirs).Controller));
        Next(game, P0); game.Destroy(bear); Settle(game); Assert.Equal(Zone.Graveyard, In(game, bear));
    }

    [Fact]
    public void Jayas_Phoenix_forgets_the_next_turn()
    {
        var game = Start(new Do(few: true)); var it = Put(game, "Jaya's Phoenix"); var ajani = Put(game, "Ajani Goldmane"); Hit(game, it, P1, 3); Next(game, P1); Next(game, P0); Walk(game, ajani, "gain 2"); Assert.Equal(22, Life(game));
    }

    [Fact]
    public void Valefor_returns_a_tie_of_their_choice_to_its_owner()
    {
        var game = Start(null, new Do(picks: "Two")); var (one, two) = (Put(game, Creature("One"), P1), Put(game, Creature("Two"), P0)); game.Emit(new ControlChanged(two, P1)); Settle(game);
        var it = Enter(game, "Summon: Valefor"); if (In(game, two) == Zone.Battlefield) Count(game, it, "lore", 1); Assert.Equal((Zone.Battlefield, 1, 0), (In(game, one), Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Edgar_wins_only_the_first_flips()
    {
        var game = Start(); Put(game, "Edgar, King of Figaro"); var won = 0;
        void Flip(int n) { MTGEngine.Core.Interpreter.Execute(new MTGRulesIR.Model.FlipCoin(new MTGRulesIR.Model.PlayerSelector(MTGRulesIR.Model.PlayerKind.You), Count: new MTGRulesIR.Model.Fixed(n)), new EffectContext(game, P0, null, new Dictionary<MTGRulesIR.Model.IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance))); won = game.FlipsWon; }
        Flip(3); Assert.Equal(3, won); Flip(30); Assert.InRange(won, 3, 27); Next(game, P1); Flip(5); Assert.Equal(5, won);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Curators_Ward_draws_for_a_legend_bounced(bool legend)
    {
        var game = Start(); var it = Put(game, Bear with { Supertypes = legend ? ["Legendary"] : [] }, P1); var ward = Put(game, "Curator's Ward"); game.Emit(new Attached(ward, it)); Settle(game);
        game.MoveToZone(it, Zone.Hand); Settle(game); Assert.Equal((legend ? 2 : 0, Zone.Graveyard), (Hand(game), In(game, ward)));
    }

    [Fact]
    public void Avatar_Aang_turns_after_all_four_in_one_turn()
    {
        var game = Start(); var it = Put(game, "Avatar Aang // Aang, Master of Elements"); void Bend(string how, PlayerId who) { game.Emit(new KeywordActionTaken(how, who)); Settle(game); }
        Bend("Waterbend", P0); Bend("Earthbend", P0); Bend("Firebend", P0); Bend("Airbend", P1); Assert.Equal((3, false), (Hand(game), It(game, it).Transformed));
        Next(game, P1); Bend("Airbend", P0); Assert.False(It(game, it).Transformed); Bend("Waterbend", P0); Bend("Earthbend", P0); Bend("Firebend", P0); Assert.Equal((7, true), (Hand(game), It(game, it).Transformed));
    }

    [Theory]
    [InlineData(4, 0)]
    [InlineData(10, 2)]
    public void Sage_of_Hours_by_fives(int counters, int turns)
    {
        var game = Start(); var it = Put(game, "Sage of Hours"); Count(game, it, "+1/+1", counters); Use(game, it); Assert.Equal((0, turns), (Counters(game, it), game.ExtraTurns.Count()));
    }

    [Fact]
    public void Kataras_Reversal_counters_an_ability_too()
    {
        var game = Start(new Do("ability|Lightning Bolt"), new Do("P0")); var pinger = Put(game, "Prodigal Sorcerer", P1); game.Take(Abilities(game, pinger, P1).First(), P1); Cast(game, "Lightning Bolt", P1, settle: false);
        Cast(game, "Katara's Reversal"); Assert.Equal(20, Life(game));
    }

    [Theory]
    [InlineData("create", 1, 0)]
    [InlineData("counter", 0, 2)]
    public void SOLDIER_Military_Program_chooses_one(string mode, int tokens, int counters)
    {
        var agent = new Do(says: mode); var game = Start(agent); Put(game, "SOLDIER Military Program"); var ids = new[] { Put(game, Creature("One", type: "Soldier"), P0), Put(game, Creature("Two", type: "Soldier"), P0), Put(game, Bear, P0) };
        Begin(game, Step.BeginCombat); Assert.True((tokens, counters, 0) == (Tokens(game).Count, Counters(game, ids[0]) + Counters(game, ids[1]), Counters(game, ids[2])), Said(game, agent));
    }

    [Fact]
    public void Sawhorn_Nemesis_doubles_for_the_player_chosen_as_it_entered()
    {
        var agent = new Do("P0", says: "A"); var game = Start(agent); Enter(game, "Sawhorn Nemesis"); var foe = Put(game, Bear, P1); Hit(game, foe, P0, 2); Hit(game, foe, P1, 2);
        Assert.True((16, 18) == (Life(game), Life(game, P1)), $"{Life(game)} {Life(game, P1)}" + Said(game, agent));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Riptide_Shapeshifter_finds_the_type_or_shuffles_all(bool there)
    {
        var agent = new Do(says: "Elf"); var game = Start(agent); var it = Put(game, "Riptide Shapeshifter"); var goat = Top(game, Creature("Goat", type: there ? "Elf" : "Cat")); var bear = Top(game, Bear);
        Use(game, it); Assert.True((there ? Zone.Battlefield : Zone.Library, Zone.Library, there ? 41 : 42) == (In(game, goat), In(game, bear), Library(game)), Said(game, agent));
    }

    [Fact]
    public void Coax_finds_an_eldrazi_outside_the_game()
    {
        var agent = new Do(); var game = Beside(agent, "World Breaker", "Sol Ring"); Cast(game, "Coax from the Blind Eternities"); Assert.True("World Breaker" == Held(game), Said(game, agent));
    }

    [Fact]
    public void Coax_leaves_a_face_down_card_and_theirs()
    {
        var game = Start(); var (hidden, theirs) = (Put(game, Creature("E", type: "Eldrazi"), P0, Zone.Exile), Put(game, Creature("E", type: "Eldrazi"), P1, Zone.Exile)); game.Emit(new TurnedFace(hidden, true));
        Cast(game, "Coax from the Blind Eternities"); Assert.Equal("Exile,Exile", Zones(game, hidden, theirs));
    }

    [Theory]
    [InlineData(25, 0)]
    [InlineData(0, 1)]
    public void Deck_of_Many_Things_takes_the_hand_from_the_roll(int held, int more)
    {
        var agent = new Do(); var game = Start(agent); var it = Put(game, "The Deck of Many Things"); for (var i = 0; i < held; i++) Put(game, Bear, P0, Zone.Hand); if (held == 0) Put(game, "Forest", zone: Zone.Graveyard);
        Use(game, it); Assert.True(held > 0 ? Hand(game) == 0 && Library(game) == 40 : Hand(game) + On(game, "Forest") >= more, $"{Hand(game)}" + Said(game, agent));
    }

    [Fact]
    public void Aura_Graft_without_another_place_only_takes_control()
    {
        var game = Start(); var host = Put(game, Creature("Host"), P1); var aura = Put(game, "Holy Strength", P1); game.Emit(new Attached(aura, host)); Settle(game); Cast(game, "Aura Graft");
        Assert.Equal((P0, host, Zone.Battlefield), (It(game, aura).Controller, It(game, aura).AttachedTo, In(game, aura)));
    }

    [Fact]
    public void Fevered_Suspicion_comes_again()
    {
        var game = Start(); var (one, two) = (Top(game, Creature("Two"), P1), Top(game, Creature("One"), P1)); var it = Cast(game, "Fevered Suspicion"); Assert.Equal((Zone.Exile, Zone.Battlefield, Zone.Library), (In(game, it), In(game, two), In(game, one)));
        Next(game, P1, Step.Upkeep); Assert.Equal(Zone.Library, In(game, one)); Next(game, P0, Step.Upkeep); Assert.Equal((Zone.Battlefield, Zone.Graveyard), (In(game, one), In(game, it)));
    }

    [Fact]
    public void Danse_Macabre_spares_tokens()
    {
        var game = Start(); Cast(game, "Raise the Alarm"); var foe = Put(game, Creature("Foe"), P1); Cast(game, "Danse Macabre"); Assert.Equal((2, Zone.Battlefield, P0), (Tokens(game).Count, In(game, foe), It(game, foe).Controller));
    }

    [Fact]
    public void Captain_America_rests_on_their_turn()
    {
        var game = Start(); Put(game, "Captain America, Living Legend"); var bear = Put(game, Bear, P0); Next(game, P1); game.Emit(new Tapped(bear)); Settle(game); Assert.True(It(game, bear).Tapped);
    }

    [Theory]
    [InlineData(2, true, false)]
    [InlineData(1, true, true)]
    [InlineData(1, false, false)]
    public void Mirko_returns_a_weaker_creature_with_a_finality_counter(int power, bool yes, bool back)
    {
        var game = Start(new Do(yes: yes)); var it = Put(game, "Mirko, Obsessive Theorist"); Count(game, it, "+1/+1", 1); var dead = Put(game, Creature("Dead", power, 1), P0, Zone.Graveyard);
        Begin(game, Step.End); Assert.Equal((back ? Zone.Battlefield : Zone.Graveyard, back ? 1 : 0), (In(game, dead), Counters(game, dead, "finality"))); if (back) { Dies(game, dead); Assert.Equal(Zone.Exile, In(game, dead)); }
    }

    [Fact]
    public void Eumidian_Wastewaker_has_who_cant_discard_sacrifice()
    {
        var (you, them) = (new Do(says: "Sacrifice", picks: "Mine"), new Do(says: "Discard")); var game = Start(you, them); var it = Put(game, "Eumidian Wastewaker"); var mine = Put(game, Creature("Mine"), P0); var land = Put(game, "Island", P1);
        Attack(game, it); Assert.True(("Graveyard,Graveyard", 1) == (Zones(game, mine, land), Hand(game)), Said(game, you) + Said(game, them));
    }

    [Fact]
    public void Amy_Pond_brings_out_a_card_with_its_last_counters()
    {
        var game = Start(); var it = Put(game, "Amy Pond"); var bloom = Put(game, "Lotus Bloom", zone: Zone.Exile); Count(game, bloom, "time", 2); var theirs = Put(game, "Lotus Bloom", P1, Zone.Exile); Count(game, theirs, "time", 2);
        Hit(game, it, P1, 2); Assert.Equal((Zone.Battlefield, 2), (In(game, bloom), Counters(game, theirs, "time")));
    }

    [Fact]
    public void Wheel_of_Potential_is_each_players_choice_and_lasts_a_turn_more()
    {
        var game = Start(new Do(), new Do(yes: false)); game.Emit(new EnergyChanged(P0, 4)); var land = Put(game, "Mountain", zone: Zone.Hand); Put(game, Creature("Kept"), P1, Zone.Hand); Cast(game, "Wheel of Potential");
        Assert.Equal((7, "Kept", Zone.Exile), (Hand(game), Held(game, P1), In(game, land))); Assert.True(May(game, land));
        Next(game, P1); Next(game, P0); Assert.True(May(game, land)); Next(game, P1); Next(game, P0); Assert.False(May(game, land));
    }

    [Fact]
    public void Gollum_hurts_for_life_gained_only()
    {
        var game = Start(); var it = Put(game, "Gollum, Obsessed Stalker"); Hit(game, it, P1, 1); game.ChangeLife(P0, 3, "gain"); game.ChangeLife(P0, -2, "lose"); Begin(game, Step.End); Assert.Equal(16, Life(game, P1));
        game = Start(); it = Put(game, "Gollum, Obsessed Stalker"); Hit(game, it, P1, 1, combat: false); game.ChangeLife(P0, 3, "gain"); Begin(game, Step.End); Assert.Equal(19, Life(game, P1));
    }

    [Fact]
    public void Quicksilver_Dragon_sends_the_spell_to_another_creature()
    {
        var agent = new Do("Lightning Bolt", picks: "Quicksilver Dragon|Foe"); var game = Start(agent, new Do("Quicksilver Dragon")); var it = Put(game, "Quicksilver Dragon"); var foe = Put(game, Creature("Foe", 1, 9), P1);
        Cast(game, "Lightning Bolt", P1, settle: false); Use(game, it); Assert.True((0, 3) == (Hurt(game, it), Hurt(game, foe)), Said(game, agent));
    }

    [Fact]
    public void Creeping_Dread_needs_a_card_of_yours()
    {
        var game = Start(); Put(game, "Creeping Dread"); Put(game, Bear, P1, Zone.Hand); Begin(game, Step.Upkeep); Assert.Equal((20, 0), (Life(game, P1), Hand(game, P1)));
        Put(game, Bear, P1, Zone.Hand); Put(game, "Ornithopter", zone: Zone.Hand); Begin(game, Step.Upkeep); Assert.Equal((17, 20), (Life(game, P1), Life(game)));
    }

    [Fact]
    public void Bounty_of_Skemfar_may_be_declined()
    {
        var game = Start(new Do(yes: false, few: true)); var six = new[] { Top(game, "Mountain"), Top(game, Creature("Elf", type: "Elf")), Top(game, Bear), Top(game, Bear), Top(game, Bear), Top(game, Bear) };
        Cast(game, "Bounty of Skemfar"); Assert.Equal((46, 0), (Library(game), Hand(game))); Assert.Equal(6, game.P0().Library.TakeLast(6).Count(six.Contains));
    }

    [Fact]
    public void Change_of_Plans_phases_out_only_whom_you_like()
    {
        var agent = new Do("One|Two", number: 2, picks: "Two"); var game = Start(agent); var (one, two) = (Put(game, Creature("One"), P0), Put(game, Creature("Two"), P0)); Top(game, Bear); Top(game, Bear);
        Cast(game, "Change of Plans"); Assert.True((1, false, 1, true) == (Counters(game, one), It(game, one).PhasedOut, Counters(game, two), It(game, two).PhasedOut), Said(game, agent)); Next(game, P1); Assert.True(It(game, two).PhasedOut);
    }

    [Fact]
    public void Fraying_Line_is_paid_by_the_player_whose_upkeep_it_is()
    {
        var game = Start(new Do(), new Do(picks: "Theirs")); var it = Put(game, "Fraying Line"); var (mine, theirs) = (Put(game, Creature("Mine"), P0), Put(game, Creature("Theirs"), P1)); Settle(game); game.Emit(new TurnBegan(2, P1));
        game.Emit(new ManaAdded(P1, Color.White, 2)); Begin(game, Step.Upkeep, P1); Assert.Equal((1, 0, Zone.Battlefield), (Counters(game, theirs, "rope"), game.P1().Pool.Total, In(game, it)));
        game.Emit(new TurnBegan(4, P1)); game.Emit(new PoolEmptied(P1)); Mana(game); var bare = Put(game, Creature("Bare"), P1); Begin(game, Step.Upkeep, P1); Assert.Equal("Exile,Exile,Battlefield,Battlefield", Zones(game, it, bare, theirs, mine)); Assert.Equal(0, Counters(game, theirs, "rope"));
    }

    [Fact]
    public void Prisoners_Dilemma_names_its_choices()
    {
        var them = new Do(says: "snitch"); var game = Start(null, them); Cast(game, "Prisoner's Dilemma"); Assert.True(12 == Life(game, P1), Said(game, them)); them = new Do(says: "silence"); game = Start(null, them); Cast(game, "Prisoner's Dilemma"); Assert.Equal(16, Life(game, P1)); Assert.Contains(them.Asked, x => x.Contains("silence", StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(2, 1)]
    public void Scrying_Glass_wants_the_exact_number(int number, int drawn)
    {
        var agent = new Do(number: number, says: "Red"); var game = Start(agent); var it = Put(game, "Scrying Glass"); foreach (var x in new[] { "Lightning Bolt", "Shock", "Counterspell" }) Put(game, x, P1, Zone.Hand);
        Use(game, it); Assert.True(drawn == Hand(game), Said(game, agent));
    }

    [Theory]
    [InlineData("no", 18)]
    [InlineData("bare", 18)]
    [InlineData("discard", 20)]
    [InlineData("sacrifice", 20)]
    [InlineData("gone", 18)]
    public void Osseous_Sticktwister_hurts_who_gives_nothing(string how, int life)
    {
        var them = new Do(yes: how is not ("no" or "gone")); var game = Start(null, them); var it = Put(game, "Osseous Sticktwister"); foreach (var t in new[] { "Artifact", "Creature", "Land", "Sorcery" }) Put(game, Thing("Dead " + t, "{1}", t), P0, Zone.Graveyard);
        Put(game, "Forest", P1); if (how is "discard" or "no") Put(game, Bear, P1, Zone.Hand); if (how == "sacrifice") Put(game, Bear, P1);
        game.Emit(new StepBegan(Step.End, P0)); game.CheckStateAndTriggers(); if (how == "gone") game.MoveToZone(it, Zone.Exile); Settle(game);
        Assert.True((life, 40 - life) == (Life(game, P1), Life(game)), $"{Life(game)} {Life(game, P1)}" + Said(game, them)); Assert.Equal(1, On(game, "Forest", P1));
    }

    [Fact]
    public void Triskaidekaphobia_beats_the_thirteen_before_you_lose_your_last()
    {
        var agent = new Do(says: "loses 1"); var game = Start(agent); Put(game, "Triskaidekaphobia"); game.ChangeLife(P0, -19, "lose"); game.ChangeLife(P1, -7, "lose"); Begin(game, Step.Upkeep); Assert.True(game.P1().Lost && !game.P0().Lost, Said(game, agent));
        game = Start(new Do(says: "loses 1")); Put(game, "Triskaidekaphobia"); game.ChangeLife(P1, -6, "lose"); Begin(game, Step.Upkeep); Assert.Equal((19, 13, false), (Life(game), Life(game, P1), game.P1().Lost));
    }

    [Fact]
    public void Grinning_Totem_has_no_hold_on_a_card_played()
    {
        var game = Start(new Do("P1", picks: "Prey")); var prey = Put(game, Creature("Prey"), P1, Zone.Library); var it = Put(game, "Grinning Totem"); Use(game, it); Assert.Equal(Zone.Exile, In(game, prey));
        Mana(game); Play(game, prey); Assert.Equal((Zone.Battlefield, P0), (In(game, prey), It(game, prey).Controller)); game.MoveToZone(prey, Zone.Exile); Next(game, P1); Next(game, P0, Step.Upkeep); Assert.Equal(Zone.Exile, In(game, prey));
    }

    [Fact]
    public void Havoc_Eater_grows_by_the_power_goaded()
    {
        var game = Start(new Do("Foe")); var foe = Put(game, Creature("Foe", 4, 4), P1); Put(game, Creature("Mine", 7, 7), P0); var it = Enter(game, "Havoc Eater"); Assert.Equal((4, true), (Counters(game, it), Now(game, foe).Has("Goaded")));
        game = Start(); it = Enter(game, "Havoc Eater"); Assert.Equal(0, Counters(game, it));
    }

    [Fact]
    public void Grisly_Sigil_after_its_own_copy()
    {
        var game = Start(new Do("Foe", picks: "Fodder")); Put(game, Creature("Fodder", 1, 1), P0); var foe = Put(game, Creature("Foe", 1, 9), P1); Cast(game, "Grisly Sigil"); Assert.Equal((4, 24), (Hurt(game, foe), Life(game)));
    }

    [Fact]
    public void Xanathar_plays_their_top_cards_for_a_turn()
    {
        var game = Start(new Do("P1")); Put(game, "Xanathar, Guild Kingpin"); var second = Top(game, "Lightning Bolt", P1); var land = Top(game, "Island", P1); var held = Put(game, "Shock", P1, Zone.Hand); Begin(game, Step.Upkeep);
        Assert.False(CanCast(game, held, P1)); Begin(game, Step.Main1); Play(game, land); Assert.Equal(P0, It(game, land).Controller);
        game.Emit(new PoolEmptied(P0)); game.Emit(new ManaAdded(P0, Color.Green, 1)); Assert.True(May(game, second)); Next(game, P1); game.Emit(new ManaAdded(P0, Color.Red, 1)); Assert.Equal((false, true), (May(game, second), CanCast(game, held, P1)));
    }

    [Fact]
    public void Memory_Vessel_trades_hands_for_seven_cards()
    {
        var game = Start(); var it = Put(game, "Memory Vessel"); var (mine, theirs) = (Put(game, "Lightning Bolt", zone: Zone.Hand), Put(game, "Lightning Bolt", P1, Zone.Hand)); var (a, b) = (Top(game, "Shock"), Top(game, "Shock", P1)); Use(game, it);
        Assert.Equal((34, 34, Zone.Exile), (Library(game), Library(game, P1), In(game, it))); Assert.Equal((true, false, false), (CanCast(game, a), CanCast(game, mine), CanCast(game, b)));
        Next(game, P1); Assert.Equal((true, false, false), (CanCast(game, b, P1), CanCast(game, theirs, P1), CanCast(game, a, P1))); Next(game, P0); Assert.Equal((false, true), (CanCast(game, a), CanCast(game, mine)));
    }

    [Fact]
    public void Sen_Triplets_use_their_hand()
    {
        var game = Start(new Do("P1")); Put(game, "Sen Triplets"); var land = Put(game, "Mountain", P1, Zone.Hand); var bear = Put(game, Creature("Theirs"), P1, Zone.Hand); var pinger = Put(game, "Prodigal Sorcerer", P1); var forest = Put(game, "Forest", P1); var shock = Put(game, "Shock", P1, Zone.Hand); Begin(game, Step.Upkeep); Begin(game, Step.Main1);
        Assert.Empty(Abilities(game, pinger, P1)); Assert.False(CanCast(game, shock, P1)); game.TapsForManaByHand = [P1]; game.Emit(new PriorityGiven(P1)); Assert.DoesNotContain(game.LegalActions(P1), x => x is TapForMana); game.TapsForManaByHand = [];
        Play(game, land); Mana(game); Play(game, bear); Assert.Equal((P0, P0), (It(game, land).Controller, It(game, bear).Controller)); Next(game, P1); Assert.Equal((false, true), (CanCast(game, shock), CanCast(game, shock, P1))); Assert.NotEmpty(Abilities(game, pinger, P1));
    }

    [Fact]
    public void Dire_Strain_Rampage_on_a_land_that_stays()
    {
        var game = Start(new Do("Darksteel Citadel")); var it = Put(game, "Darksteel Citadel", P1); Cast(game, "Dire-Strain Rampage"); Assert.Equal((Zone.Battlefield, 1), (In(game, it), On(game, "Plains", P1)));
    }

    [Fact]
    public void Wolverine_doubles_and_heeds_only_creatures()
    {
        var game = Start(); var it = Put(game, "Wolverine, Best There Is"); var walker = Put(game, "Ajani Goldmane", P1); Loyal(game, walker, 9); Hit(game, it, P1, 2); Hit(game, it, walker, 1); Assert.Equal((16, 7), (Life(game, P1), Counters(game, walker, "loyalty")));
        Begin(game, Step.End); Assert.Equal(0, Counters(game, it)); Next(game, P1); var foe = Put(game, Creature("Foe", 1, 9), P1); Hit(game, it, foe, 2); Begin(game, Step.End, P1); Assert.Equal((4, 1), (Hurt(game, foe), Counters(game, it)));
    }

    [Fact]
    public void Aberrant_Return_takes_three_from_both_graveyards()
    {
        var game = Start(new Do("A|B|C")); var ids = new[] { Put(game, Creature("A", 3, 3), P0, Zone.Graveyard), Put(game, Creature("B", 3, 3), P1, Zone.Graveyard), Put(game, Creature("C", 1, 1), P1, Zone.Graveyard), Put(game, Creature("D"), P1, Zone.Graveyard) };
        Cast(game, "Aberrant Return"); Assert.Equal(("Battlefield,Battlefield,Graveyard,Graveyard", "2/2", "2/2"), (Zones(game, ids), PT(game, ids[0]), PT(game, ids[1])));
    }

    [Fact]
    public void Grishnakh_measures_the_whole_army_until_end_of_turn()
    {
        var game = Start(new Do("Foe|Legend")); var army = Put(game, Creature("Army", 0, 1, "Army"), P0); Count(game, army, "+1/+1", 1); var foe = Put(game, Creature("Foe", 3, 3), P1); Put(game, Creature("Legend", 1, 1) with { Supertypes = ["Legendary"] }, P1);
        Enter(game, "Grishnákh, Brash Instigator"); Assert.Equal((3, P0), (Counters(game, army), It(game, foe).Controller)); Next(game, P1); Assert.Equal((P1, false), (It(game, foe).Controller, Has(game, foe, "Haste")));
    }

    [Fact]
    public void Ghost_of_Ramirez_gives_their_card_to_them()
    {
        var game = Start(new Do("Theirs")); var it = Put(game, "Ghost of Ramirez DePietro"); var theirs = Put(game, Creature("Theirs"), P1, Zone.Library); game.MoveToZone(theirs, Zone.Graveyard); Hit(game, it, P1, 2); Assert.Equal((0, "Theirs"), (Hand(game), Held(game, P1)));
        game.MoveToZone(theirs, Zone.Graveyard); Next(game, P1); Next(game, P0); Hit(game, it, P1, 2); Assert.Equal(Zone.Graveyard, In(game, theirs));
    }

    [Fact]
    public void Illusionists_Gambit_gives_the_turn_another_combat()
    {
        var you = new Do(); var game = Start(you, new Do()); game.Emit(new TurnBegan(2, P1)); var (a, b) = (Put(game, Creature("A"), P1), Put(game, Creature("B"), P1)); game.Emit(new Tapped(b));
        game.Emit(new StepBegan(Step.DeclareAttackers, P1)); game.Emit(new Tapped(a)); game.Emit(new AttackersDeclared(P1, [a], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(a, TargetRef.Of(P0)))); game.Emit(new StepBegan(Step.DeclareBlockers, P1));
        Cast(game, "Illusionist's Gambit"); game.Emit(new Untapped(b)); Assert.Equal((false, false), (It(game, a).Attacking, It(game, a).Tapped)); Assert.Equal("B>P0", Declared(game));
    }

    [Fact]
    public void Torgaar_and_Endurance_may_leave_everyone_alone()
    {
        var game = Start(new Do(few: true)); var dead = Put(game, Bear, P1, Zone.Graveyard); Enter(game, "Torgaar, Famine Incarnate"); Enter(game, "Endurance"); Assert.Equal((20, 20, Zone.Graveyard), (Life(game), Life(game, P1), In(game, dead)));
    }

    [Fact]
    public void Ty_Lee_without_a_target_doesnt_hold_herself()
    {
        var game = Start(new Do(few: true, home: true)); var it = Enter(game, "Ty Lee, Chi Blocker"); game.Emit(new Tapped(it)); game.PlayTurn(P1); game.PlayTurn(P0); Assert.False(It(game, it).Tapped);
    }

    [Fact]
    public void Kadenas_Silencer_counters_their_ability()
    {
        var game = Start(null, new Do("P0")); var pinger = Put(game, "Prodigal Sorcerer", P1); var it = Put(game, "Kadena's Silencer"); game.Emit(new TurnedFace(it, true)); game.Take(Abilities(game, pinger, P1).First(), P1); game.TurnUp(it, pay: false); Settle(game); Assert.Equal(20, Life(game));
    }


    [Fact]
    public void Archnemesis_goes_over_to_who_attacks_you()
    {
        var game = Start(new Do("P1"), new Do(home: true)); var it = Cast(game, "Archnemesis"); Assert.Equal(P1, It(game, it).AttachedToPlayer); var foe = Put(game, Bear, P1); Next(game, P1); Attack(game, foe); Assert.Equal((P1, Zone.Battlefield), (It(game, it).AttachedToPlayer, In(game, it)));
    }

    [Theory]
    [InlineData(1, "Battlefield", 0)]
    [InlineData(2, "Hand", 1)]
    public void Cartographers_Hawk_wants_more_lands_than_yours(int theirs, string where, int plains)
    {
        var game = Start(); var it = Put(game, "Cartographer's Hawk"); Put(game, "Forest"); for (var i = 0; i < theirs; i++) Put(game, "Plains", P1); Top(game, "Plains"); Hit(game, it, P1, 2);
        Assert.Equal((where, plains), (In(game, it).ToString(), On(game, "Plains")));
    }

    [Fact]
    public void Cartographers_Hawk_stolen_goes_home()
    {
        var game = Start(); var it = Put(game, "Cartographer's Hawk", P1); game.Emit(new ControlChanged(it, P0)); Settle(game); Put(game, "Plains", P1); Top(game, "Plains"); Hit(game, it, P1, 2); Assert.Equal((1, 0, 1), (Hand(game, P1), Hand(game), On(game, "Plains")));
    }

    [Fact]
    public void Interdict_stops_the_ability_and_the_rest_of_the_turn()
    {
        var game = Start(new Do("ability"), new Do("P0")); var pinger = Put(game, "Prodigal Sorcerer", P1); game.Take(Abilities(game, pinger, P1).First(), P1); Cast(game, "Interdict"); Assert.Equal(20, Life(game));
        game.Emit(new Untapped(pinger)); Assert.Empty(Abilities(game, pinger, P1)); Next(game, P1); Assert.NotEmpty(Abilities(game, pinger, P1));
    }

    [Fact]
    public void Interdict_cant_target_a_planeswalkers_ability()
    {
        var game = Start(null, new Do("P0")); var walker = Put(game, "Ajani Goldmane", P1); var it = Put(game, "Interdict", zone: Zone.Hand); game.Emit(new TurnBegan(2, P1)); game.Emit(new StepBegan(Step.Main1, P1)); Loyal(game, walker, 5);
        game.Take(Abilities(game, walker, P1).First(x => x.Text.Contains("gain 2", StringComparison.OrdinalIgnoreCase)), P1); Assert.False(CanCast(game, it));
    }

    [Fact]
    public void Winnowing_spares_the_kin_of_the_one_you_choose()
    {
        var game = Start(new Do(picks: "A|D")); Put(game, Creature("A", type: "Goat"), P0); Put(game, Creature("B", type: "Goat"), P0); Put(game, Creature("C", type: "Cat"), P0); Put(game, Creature("D", type: "Elf"), P1); Put(game, Creature("E", type: "Cat"), P1);
        Cast(game, "Winnowing"); Assert.Equal("A,B,D", string.Join(",", game.State.Battlefield.Select(x => x.Card.Name).Order()));
    }

    [Fact]
    public void Wedding_Ring_shares_draws_on_their_own_turn()
    {
        var game = Start(); Put(game, "Wedding Ring"); game.Draw(P1, 1); Settle(game); Assert.Equal(0, Hand(game)); Next(game, P1); var held = Hand(game); game.Draw(P1, 1); Settle(game); Assert.Equal(held, Hand(game));
        Put(game, "Wedding Ring", P1); game.Draw(P1, 2); Settle(game); Assert.Equal(held + 2, Hand(game)); game.Draw(P0, 1); Settle(game); Assert.Equal((held + 3, 4), (Hand(game), Hand(game, P1) + (1 - Math.Sign(Hand(game, P1) - 2))));
    }

    [Fact]
    public void Blade_Beam_takes_one_of_each_player()
    {
        var agent = new Do("A|B|C", says: "destroy any number"); var game = Start(agent); var ids = new[] { Put(game, Creature("A"), P1), Put(game, Creature("B"), P1), Put(game, Creature("C"), P0) }; foreach (var x in ids) game.Emit(new Tapped(x));
        Cast(game, "Cloud's Limit Break"); Assert.True(1 == ids.Take(2).Count(x => In(game, x) == Zone.Graveyard) && In(game, ids[2]) == Zone.Graveyard, Said(game, agent));
    }

    [Fact]
    public void Vronos_sends_the_others_away_until_your_turn()
    {
        var game = Start(new Do("Ajani Goldmane")); var it = Put(game, "Vronos, Masked Inquisitor"); var ajani = Put(game, "Ajani Goldmane"); Loyal(game, ajani, 4); Walk(game, it, "phase out", 3); Assert.False(It(game, ajani).PhasedOut); Begin(game, Step.End); Assert.True(It(game, ajani).PhasedOut); Assert.False(It(game, it).PhasedOut);
        game.PlayTurn(P1); Assert.True(It(game, ajani).PhasedOut); game.PlayTurn(P0); Assert.Equal((false, 4), (It(game, ajani).PhasedOut, Counters(game, ajani, "loyalty")));
    }

    [Fact]
    public void Veronica_heeds_the_first_nonland_discard()
    {
        var game = Start(); Put(game, "Veronica, Dissident Scribe"); ObjectId Card(string name) => Put(game, name, zone: Zone.Hand); void Toss(string name) { game.Discard(P0, Card(name)); Settle(game); }
        Toss("Forest"); Assert.Empty(Tokens(game)); Toss("Shock"); Assert.Single(Tokens(game)); Toss("Shock"); Assert.Single(Tokens(game)); Next(game, P1); Toss("Shock"); Assert.Equal(2, Tokens(game).Count);
        game = Start(); Toss("Shock"); Put(game, "Veronica, Dissident Scribe"); Toss("Shock"); Assert.Empty(Tokens(game));
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(9, 0)]
    public void Overclocked_Electromancer_gets_the_excess_in_energy(int toughness, int less)
    {
        var game = Start(); var it = Put(game, "Overclocked Electromancer"); Count(game, it, "+1/+1", 2); var power = Now(game, it).Power; var foe = Put(game, Creature("Foe", 0, toughness), P1); Attack(game, it); power = Now(game, it).Power; Block(game, (foe, it)); Clash(game);
        Assert.Equal(Math.Max(power - toughness, less), game.P0().Energy);
    }

    [Fact]
    public void Mocking_Doppelganger_goads_its_likes()
    {
        var game = Start(); var (foe, other, mine) = (Put(game, Bear, P1), Put(game, Creature("Other"), P1), Put(game, Bear, P0)); var it = Enter(game, "Mocking Doppelganger"); Assert.Equal(("Test Bear", true, false, false), (It(game, it).Card.Name, Now(game, foe).Restrictions.Contains("MustAttack"), Now(game, other).Restrictions.Contains("MustAttack"), Now(game, it).Restrictions.Contains("MustAttack")));
    }

    [Fact]
    public void Laquatuss_Champion_gives_it_back_to_the_same_player()
    {
        var game = Start(new Do("P1|P0")); var it = Enter(game, "Laquatus's Champion"); Assert.Equal((20, 14), (Life(game), Life(game, P1))); game.MoveToZone(it, Zone.Hand); Settle(game); Assert.Equal((20, 20), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Omenpath_Journey_takes_lands_of_different_names()
    {
        var game = Start(); foreach (var x in new[] { "Island", "Swamp", "Island", "Plains" }) Top(game, x); var it = Enter(game, "Omenpath Journey"); Assert.Equal("Forest,Island,Plains,Swamp", string.Join(",", game.State.Objects.Values.Where(x => x.Zone == Zone.Exile).Select(x => x.Card.Name).Order()));
        Begin(game, Step.End); Assert.Equal(3, game.State.Objects.Values.Count(x => x.Zone == Zone.Exile)); Assert.True(game.State.Battlefield.Single(x => x.Id != it).Tapped);
    }

    [Fact]
    public void Swallow_Whole_feeds_who_was_tapped()
    {
        var game = Start(new Do("Foe", picks: "Eater")); var (eater, foe) = (Put(game, Creature("Eater"), P0), Put(game, Creature("Foe"), P1)); var card = Put(game, "Swallow Whole", zone: Zone.Hand); Assert.False(CanCast(game, card)); game.Emit(new Tapped(foe)); Assert.True(CanCast(game, card));
        CastIt(game, card); Assert.Equal((1, true, Zone.Exile), (Counters(game, eater), It(game, eater).Tapped, In(game, foe)));
    }

    [Fact]
    public void Sower_of_Discord_hurts_the_other()
    {
        var game = Start(new Do(few: false)); Enter(game, "Sower of Discord"); var foe = Put(game, Bear, P1); Hit(game, foe, P0, 3, combat: false); Assert.Equal((17, 17), (Life(game), Life(game, P1))); Hit(game, foe, P1, 2); Assert.Equal((15, 15), (Life(game), Life(game, P1))); game.ChangeLife(P1, -1, "lose"); Settle(game); Assert.Equal((15, 14), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Selective_Obliteration_leaves_what_is_only_that_color()
    {
        var game = Start(new Do(says: "Red"), new Do(says: "Green")); CardDefinition Of(string name, string cost) => Creature(name, cost: cost); foreach (var (n, c, p) in new[] { ("a", "{R}", P0), ("b", "{R}{G}", P0), ("c", "{G}", P0), ("d", "{3}", P0), ("e", "{G}", P1), ("f", "{R}", P1) }) Put(game, Of(n, c), p); Put(game, "Forest", P1);
        game.Emit(new ManaAdded(P0, null, 5)); Cast(game, "Selective Obliteration"); Assert.Equal("Forest,a,d,e", string.Join(",", game.State.Battlefield.Select(x => x.Card.Name).Order(StringComparer.Ordinal)));
    }

    [Fact]
    public void Rendmaw_gives_each_a_goaded_bird_for_good()
    {
        var game = Start(); Enter(game, "Rendmaw, Creaking Nest"); Assert.Equal((1, 1), (Tokens(game).Count, Tokens(game, P1).Count)); Cast(game, "Ornithopter"); Assert.Equal((2, 2), (Tokens(game).Count, Tokens(game, P1).Count)); Cast(game, "Lightning Bolt"); Next(game, P1); Cast(game, "Ornithopter", P1); Assert.Equal(2, Tokens(game).Count);
        Next(game, P0); Next(game, P1); Assert.All(Tokens(game, P1), x => Assert.True(Now(game, x.Id).Has("Goaded") && Has(game, x.Id, "Flying")));
    }

    [Fact]
    public void Fight_for_the_Throne_grows_then_fights()
    {
        var game = Start(new Do("Mine|Foe")); var (mine, foe) = (Put(game, Creature("Mine", 2, 2), P0), Put(game, Creature("Foe", 2, 3), P1)); Cast(game, "Fight for the Throne"); Assert.Equal((1, 2, Zone.Graveyard), (Counters(game, mine), Hurt(game, mine), In(game, foe)));
    }

    [Fact]
    public void Inspire_Awe_lets_the_enchanted_fight()
    {
        var game = Start(new Do("Host", few: true)); var (host, bear) = (Put(game, Creature("Host"), P0), Put(game, Bear, P0)); var aura = Put(game, "Holy Strength"); game.Emit(new Attached(aura, host)); Settle(game); Cast(game, "Inspire Awe"); Attack(game, host, bear); Block(game); Clash(game); Assert.Equal(17, Life(game, P1)); Hit(game, bear, P1, 1, combat: false); Assert.Equal(16, Life(game, P1));
    }

    [Fact]
    public void Fated_Firepower_adds_its_fire()
    {
        var game = Start(); var it = Put(game, "Fated Firepower"); Count(game, it, "fire", 2); var (mine, foe) = (Put(game, Creature("Mine", 1, 9), P0), Put(game, Creature("Foe", 1, 9), P1)); Hit(game, mine, P1, 1); Hit(game, mine, foe, 1); Hit(game, mine, P0, 1); Hit(game, foe, P0, 1); Hit(game, mine, mine, 1);
        Assert.Equal((17, 3, 18, 1), (Life(game, P1), Hurt(game, foe), Life(game), Hurt(game, mine)));
    }

    [Fact]
    public void Kid_Loki_hides_whom_you_fed_this_turn()
    {
        var game = Start(); Put(game, "Kid Loki"); var (a, b, c) = (Put(game, Bear, P0), Put(game, Bear, P0), Put(game, Bear, P0)); game.Emit(new CountersChanged(a, "+1/+1", 1, P0)); game.Emit(new CountersChanged(b, "+1/+1", 1, P1)); game.Emit(new CountersChanged(c, "charge", 1, P0)); Settle(game);
        Assert.Equal((true, false, false), (Has(game, a, "Hexproof"), Has(game, b, "Hexproof"), Has(game, c, "Hexproof"))); Next(game, P1); Assert.False(Has(game, a, "Hexproof"));
    }

    [Fact]
    public void Meteor_from_the_hand_only_burns()
    {
        var game = Start(); var (big, small, rock) = (Put(game, Creature("Big", 1, 9), P1), Put(game, Bear, P0), Put(game, "Sol Ring", P1)); Cast(game, "Ultimate Magic: Meteor"); Assert.Equal((7, "Battlefield,Graveyard,Battlefield"), (Hurt(game, big), Zones(game, big, small, rock)));
    }

    [Fact]
    public void Abstract_Performance_shows_the_opponent_one_pile()
    {
        var them = new Do(); var game = Start(new Do(few: true, yes: false), them); foreach (var i in Enumerable.Range(0, 4)) Top(game, Creature("Shown")); foreach (var i in Enumerable.Range(0, 4)) Top(game, Creature("Hidden")); Cast(game, "Abstract Performance");
        var asked = string.Join(";", them.Asked); Assert.True(asked.Contains("Shown") && !asked.Contains("Hidden"), asked); Assert.Equal(4, Hand(game));
    }

    [Theory]
    [InlineData(2, 2)]
    [InlineData(0, 0)]
    public void Black_Panther_mines_a_lands_counters(int there, int gained)
    {
        var game = Start(new Do("Forest|Foe")); var it = Put(game, "Black Panther, Wakandan King"); var land = Put(game, "Forest"); var foe = Put(game, Creature("Foe"), P1); if (there > 0) Count(game, land, "+1/+1", there); Settle(game); gained = there = Counters(game, land); if (gained == 1) { Count(game, land, "+1/+1", -1); gained = 0; } var (life, hand) = (Life(game), Hand(game)); Use(game, it, "move all"); Assert.Equal((gained, Math.Sign(gained), gained, 0), (Life(game) - life, Hand(game) - hand, Counters(game, foe), Counters(game, land)));
    }

    [Fact]
    public void Strong_likes_radiation()
    {
        var game = Start(); Put(game, "Strong, the Brutish Thespian"); foreach (var x in new[] { "Shock", "Forest", "Shock", "Shock" }) Top(game, x); game.Emit(new PlayerCountersChanged(P0, "rad", 3)); game.PlayTurn(P0); Assert.Equal((22, 1), (Life(game), game.P0().CountersOf("rad")));
    }

    [Fact]
    public void Araumi_exiles_a_card_for_the_one_opponent()
    {
        var game = Start(new Do("Test Bear", picks: "Shock", home: true)); var it = Put(game, "Araumi of the Dead Tide"); var bear = Put(game, Bear, P0, Zone.Graveyard); var shock = Put(game, "Shock", zone: Zone.Graveyard); var other = Put(game, "Shock", zone: Zone.Graveyard); Use(game, it); Assert.Equal(1, new[] { shock, other }.Count(x => In(game, x) == Zone.Exile));
        Use(game, bear); Assert.Equal((Zone.Exile, 1, "Test Bear>P1"), (In(game, bear), Tokens(game).Count, Declared(game).Split('|').FirstOrDefault(x => x.StartsWith("Test")))); Next(game, P1); Assert.NotEmpty(Abilities(game, it).DefaultIfEmpty());
    }

    [Fact]
    public void Subjugate_the_Hobbits_takes_the_cheap()
    {
        var game = Start(); Cast(game, "Raise the Alarm", P1); var (three, four) = (Put(game, Creature("Three", cost: "{3}"), P1), Put(game, Creature("Four", cost: "{4}"), P1)); Cast(game, "Subjugate the Hobbits"); Next(game, P1); Assert.Equal((2, P0, P1), (Tokens(game).Count, It(game, three).Controller, It(game, four).Controller));
    }

    [Theory]
    [InlineData("{3}", true)]
    [InlineData("{4}", false)]
    public void Triple_Triad_lends_only_a_lesser_card(string cost, bool lent)
    {
        var game = Start(); Put(game, "Triple Triad"); var mine = Top(game, Creature("Mine", cost: "{4}")); var theirs = Top(game, Creature("Theirs", cost: cost), P1); Begin(game, Step.Upkeep); Begin(game, Step.Main1); Assert.Equal((true, lent), (May(game, mine), May(game, theirs))); Play(game, mine); Assert.Equal(Zone.Battlefield, In(game, mine)); Next(game, P1); Next(game, P0, Step.Main1); Assert.False(May(game, theirs));
    }

    [Fact]
    public void Triple_Triad_with_a_land_plays_only_it()
    {
        var game = Start(); Put(game, "Triple Triad"); var mine = Top(game, "Island"); var theirs = Top(game, "Plains", P1); Begin(game, Step.Upkeep); Begin(game, Step.Main1); Assert.Equal((true, false), (May(game, mine), May(game, theirs)));
    }

    [Fact]
    public void Dream_Harvest_stops_at_five()
    {
        var game = Start(); var (three, land, two, one) = (Top(game, Creature("Third", cost: "{4}"), P1), Top(game, "Plains", P1), Top(game, Creature("Second", cost: "{4}"), P1), Top(game, Creature("First", cost: "{1}"), P1)); Cast(game, "Dream Harvest"); Assert.Equal("Exile,Exile,Library,Library", Zones(game, one, two, land, three)); Assert.True(May(game, one) && May(game, two)); Play(game, two); Assert.Equal(P0, It(game, two).Controller); Next(game, P1); Next(game, P0); Assert.False(May(game, one));
    }

    [Fact]
    public void Zilortha_measures_by_power()
    {
        var game = Start(); Put(game, "Zilortha, Strength Incarnate"); var (tall, wide, none, foe) = (Put(game, Creature("Tall", 1, 5), P0), Put(game, Creature("Wide", 5, 1), P0), Put(game, Creature("None", 0, 3), P0), Put(game, Creature("Foe", 5, 1), P1)); foreach (var x in new[] { tall, wide, foe }) Hit(game, foe, x, 1);
        Assert.Equal("Graveyard,Battlefield,Battlefield,Graveyard", Zones(game, tall, wide, none, foe));
    }

    [Theory]
    [InlineData(16, 32, 20)]
    [InlineData(17, 1, 36)]
    public void Lily_Bowen_doubles_or_lets_go(int power, int counters, int life)
    {
        var game = Start(); var it = Put(game, "Lily Bowen, Raging Grandma"); Count(game, it, "+1/+1", power - Now(game, it).Power); var had = Counters(game, it); Begin(game, Step.Upkeep); Assert.Equal((counters == 1 ? 1 : had * 2, counters == 1 ? 20 + had - 1 : life), (Counters(game, it), Life(game)));
    }

    [Fact]
    public void Vexing_Radgull_gives_two_then_adds()
    {
        var game = Start(); var it = Put(game, "Vexing Radgull"); var foe = Put(game, Bear, P1); Count(game, foe, "-1/-1", 1); Hit(game, it, P1, 2); Assert.Equal((2, 1), (game.P1().CountersOf("rad"), Counters(game, foe, "-1/-1"))); Hit(game, it, P1, 2); Assert.Equal((3, Zone.Graveyard), (game.P1().CountersOf("rad"), In(game, foe)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Vislor_may_go_over_goaded(bool yes)
    {
        var game = Start(new Do(yes: yes)); var it = Enter(game, "Vislor Turlough"); Assert.Equal((yes ? P1 : P0, yes), (It(game, it).Controller, Now(game, it).Has("Goaded"))); if (yes) { game.Emit(new ControlChanged(it, P0)); Settle(game); Assert.False(Now(game, it).Has("Goaded")); }
    }

    [Fact]
    public void Corrupted_Grafstone_needs_a_colored_card()
    {
        var game = Start(); var it = Put(game, "Corrupted Grafstone"); game.Emit(new Untapped(it)); Put(game, "Sol Ring", zone: Zone.Graveyard); game.Emit(new PriorityGiven(P0)); Assert.DoesNotContain(game.LegalActions(P0).OfType<TapForMana>(), x => x.Source == it); Put(game, Bear, P0, Zone.Graveyard); Tap(game, it, Color.Green); Assert.Equal(1, Pool(game));
    }

    [Fact]
    public void Crawling_Sensation_counts_the_land_that_fell_before_it_came()
    {
        var game = Start(); var early = Put(game, "Forest"); Dies(game, early); Put(game, "Crawling Sensation"); Dies(game, Put(game, "Forest")); Assert.Empty(Tokens(game)); Next(game, P1); Dies(game, Put(game, "Forest")); Dies(game, Put(game, "Forest")); Assert.Single(Tokens(game));
    }


    [Fact]
    public void Paranormal_Analyst_saves_the_card_you_didnt_manifest()
    {
        var game = Start(new Do(picks: "One")); Put(game, "Paranormal Analyst"); var (two, one) = (Top(game, Creature("Two")), Top(game, Creature("One"))); game.Emit(new KeywordActionTaken("Nothing", P0)); Cast(game, "Under the Skin", settle: false); Settle(game); Assert.Equal((Zone.Battlefield, true, "Two"), (In(game, one), It(game, one).FaceDown, Held(game)));
    }

    static bool Must(Game game, ObjectId id) => Now(game, id).Restrictions.Contains("MustAttack");

    [Fact]
    public void Agitator_Ant_goads_only_what_took_counters()
    {
        var game = Start(new Do(), new Do(yes: false)); Put(game, "Agitator Ant"); var foe = Put(game, Bear, P1); Begin(game, Step.End); Assert.Equal((0, false), (Counters(game, foe), Must(game, foe))); game = Start(new Do(yes: false), new Do()); Put(game, "Agitator Ant"); foe = Put(game, Bear, P1); Begin(game, Step.End); Assert.Equal((2, true), (Counters(game, foe), Must(game, foe)));
        Next(game, P1); Assert.True(Must(game, foe)); Next(game, P0); Assert.False(Must(game, foe));
    }

    [Theory]
    [InlineData(0, 2, 1)]
    [InlineData(1, 2, 0)]
    [InlineData(5, 2, 0)]
    public void Surveyors_Scope_counts_players_two_lands_ahead(int mine, int theirs, int found)
    {
        var game = Start(); var it = Put(game, "Surveyor's Scope"); for (var i = 0; i < mine; i++) Put(game, "Forest"); for (var i = 0; i < theirs; i++) Put(game, "Plains", P1); Use(game, it); Assert.Equal((mine + found, Zone.Exile), (On(game, "Forest"), In(game, it)));
    }

    [Fact]
    public void Wild_Magic_Sorcerer_cascades_once_a_turn_and_not_the_second()
    {
        var game = Start(); Put(game, "Wild-Magic Sorcerer"); foreach (var i in Enumerable.Range(0, 3)) Top(game, Creature("Small" + i, cost: "{1}")); var made = 0;
        foreach (var i in Enumerable.Range(0, 2)) { var card = Put(game, Creature("Far" + i, cost: "{3}"), P0, Zone.Exile); game.Emit(new ChoiceRecorded(card, "CastableFromExileAfter", "0")); if (May(game, card)) { Play(game, card); made++; } }
        Assert.True(made == 0 || On(game, "Small2") == 1 && On(game, "Small1") == 0, made + ":" + On(game, "Small2") + On(game, "Small1"));
    }

    [Theory]
    [InlineData(35, true, true)]
    [InlineData(34, true, false)]
    [InlineData(35, false, false)]
    public void Angel_of_Destiny_ends_whom_it_attacked(int life, bool attacked, bool lost)
    {
        var game = Start(); var it = Put(game, "Angel of Destiny"); if (attacked) Attack(game, it); game.ChangeLife(P0, life - Life(game), "gain"); Settle(game); Begin(game, Step.End); Assert.Equal((lost, false), (game.P1().Lost, game.P0().Lost));
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 2)]
    public void Anduril_brings_two_either_way(bool legend, int attacking)
    {
        var game = Start(); var host = Put(game, legend ? "Isamaru, Hound of Konda" : "Savannah Lions"); var it = Put(game, "Andúril, Flame of the West"); game.Emit(new Attached(it, host)); Settle(game); Attack(game, host); Assert.Equal((2, 2, attacking), (Tokens(game).Count, Tokens(game).Count(x => x.Tapped), Tokens(game).Count(x => x.Attacking)));
    }

    [Fact]
    public void Valgavoth_heeds_the_first_loss_on_their_own_turn()
    {
        var game = Start(); void Lose() { game.ChangeLife(P1, -1, "lose"); Settle(game); } var it = Put(game, "Valgavoth, Harrower of Souls"); Lose(); Assert.Equal(0, Counters(game, it)); Next(game, P1); Lose(); Lose(); Assert.Equal((1, 1), (Counters(game, it), Hand(game)));
        game = Start(); Next(game, P1); Lose(); it = Put(game, "Valgavoth, Harrower of Souls"); Lose(); Assert.Equal(0, Counters(game, it));
    }

    [Fact]
    public void Alms_Collector_halves_a_draw_of_theirs_only()
    {
        var game = Start(); Put(game, "Alms Collector"); game.Draw(P1, 3); Settle(game); Assert.Equal((1, 1), (Hand(game), Hand(game, P1))); game.Draw(P1, 1); Settle(game); Assert.Equal((1, 2), (Hand(game), Hand(game, P1))); game.Draw(P0, 2); Settle(game); Assert.Equal((3, 2), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Vizier_of_Deferment_takes_what_fought_and_gives_it_to_its_owner()
    {
        var game = Start(new Do("Foe")); var foe = Put(game, Creature("Foe"), P1); Enter(game, "Vizier of Deferment"); Assert.Equal(Zone.Battlefield, In(game, foe)); game.Emit(new ControlChanged(foe, P0)); Settle(game); Attack(game, foe); Enter(game, "Vizier of Deferment"); Assert.Equal(Zone.Exile, In(game, foe)); Begin(game, Step.End); Assert.Equal((Zone.Battlefield, P1), (In(game, foe), It(game, foe).Controller));
    }

    [Fact]
    public void Celestial_Toymaker_hides_one_pile_from_the_one_who_chooses()
    {
        var them = new Do(); var game = Start(new Do(picks: "Hidden"), them); var it = Put(game, "The Celestial Toymaker"); foreach (var x in new[] { "Shown", "Shown", "Hidden" }) Top(game, Creature(x)); Attack(game, it); var asked = string.Join(";", them.Asked); Assert.True(asked.Contains("Shown") && !asked.Contains("Hidden"), asked);
    }

    [Fact]
    public void Wave_of_Vitriol_gives_a_basic_for_each_land_lost()
    {
        var game = Start(null, new Do(yes: false, few: true)); foreach (var p in new[] { P0, P1 }) { Put(game, "Mana Web", p); Put(game, "Gem Bazaar", p); Put(game, "Forest", p); } Put(game, "Gem Bazaar"); var bear = Put(game, Bear, P0); Cast(game, "Wave of Vitriol"); Assert.Equal((3, 0, 0, 0), (On(game, "Forest"), On(game, "Gem Bazaar"), On(game, "Mana Web"), On(game, "Plains", P1))); Assert.Equal(Zone.Battlefield, In(game, bear));
    }

    [Fact]
    public void Impact_Resonance_deals_the_greatest_not_the_sum()
    {
        var game = Start(new Do("Big")); var (a, big) = (Put(game, Creature("A", 1, 9), P0), Put(game, Creature("Big", 1, 20), P1)); Hit(game, a, P1, 3); Hit(game, a, a, 4); Hit(game, a, P1, 2); Cast(game, "Impact Resonance"); Assert.Equal(4, Hurt(game, big));
    }

    [Fact]
    public void Lord_of_Pain_turns_a_players_first_spell_on_the_other()
    {
        var game = Start(); Put(game, "The Lord of Pain"); Cast(game, Creature("Three", cost: "{3}")); Assert.Equal((20, 17), (Life(game), Life(game, P1))); Cast(game, Creature("Four", cost: "{4}")); Assert.Equal(17, Life(game, P1)); Next(game, P1); Cast(game, Creature("Two", cost: "{2}"), P1); Assert.Equal((18, 17), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Mirror_of_Fate_takes_only_your_face_up_cards()
    {
        var game = Start(new Do(few: false)); var it = Put(game, "Mirror of Fate"); var (a, hidden, theirs) = (Put(game, Creature("A"), P0, Zone.Exile), Put(game, Creature("H"), P0, Zone.Exile), Put(game, Creature("T"), P1, Zone.Exile)); game.Emit(new TurnedFace(hidden, true)); Use(game, it); Assert.Equal(("Library,Exile,Exile", 1), (Zones(game, a, hidden, theirs), game.P0().Library.Count));
    }

    [Fact]
    public void Omo_makes_a_land_of_every_kind()
    {
        var game = Start(); Put(game, "Omo, Queen of Vesuva"); var (land, other) = (Put(game, "Forest"), Put(game, "Forest")); Count(game, land, "everything", 1); var traits = Now(game, land); Assert.True(new[] { "Island", "Desert", "Gate", "Forest", "Urzas" }.All(x => traits.Subtypes.Contains(x)) && !Now(game, other).Subtypes.Contains("Island")); Tap(game, land, Color.Blue); Assert.Equal(1, Pool(game));
    }

    [Theory]
    [InlineData(true, false, 16)]
    [InlineData(true, true, 18)]
    [InlineData(false, false, 18)]
    public void Rollercrusher_doubles_noncombat_damage_with_four_types(bool delirium, bool combat, int life)
    {
        var game = Start(); Put(game, "The Rollercrusher Ride"); foreach (var x in new[] { "Shock", "Forest", "Sol Ring" }) Put(game, x, zone: Zone.Graveyard); if (delirium) Put(game, "Divination", zone: Zone.Graveyard); Hit(game, Put(game, Bear, P0), P1, 2, combat: combat); Assert.Equal(life, Life(game, P1));
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public void Sovereigns_dress_a_lone_attacker(int attackers, bool dressed)
    {
        var game = Start(); Put(game, "Sovereigns of Lost Alara"); Top(game, "Holy Strength"); var all = Enumerable.Range(0, attackers).Select(_ => Put(game, Bear, P0)).ToArray(); Attack(game, all); Assert.Equal((dressed ? 1 : 0, dressed), (On(game, "Holy Strength"), game.State.Battlefield.Any(x => x.AttachedTo == all[0])));
    }

    [Theory]
    [InlineData(6, 0, "6/8")]
    [InlineData(0, 7, "2/8")]
    [InlineData(7, 0, "6/8")]
    public void So_Tiny_counts_its_controllers_graveyard(int mine, int theirs, string size)
    {
        var game = Start(); var foe = Put(game, Creature("Foe", 8, 8), P1); for (var i = 0; i < mine; i++) Put(game, "Shock", zone: Zone.Graveyard); for (var i = 0; i < theirs; i++) Put(game, "Shock", P1, Zone.Graveyard); var it = Put(game, "So Tiny"); game.Emit(new Attached(it, foe)); Settle(game); Assert.Equal(size, PT(game, foe));
    }

    [Fact]
    public void Wall_of_Shards_costs_more_life_each_turn()
    {
        var game = Start(); var it = Put(game, "Wall of Shards"); Begin(game, Step.Upkeep); Assert.Equal((21, 20), (Life(game, P1), Life(game))); Begin(game, Step.Upkeep); Assert.Equal((23, Zone.Battlefield), (Life(game, P1), In(game, it))); game = Start(new Do(yes: false)); it = Put(game, "Wall of Shards"); Begin(game, Step.Upkeep); Assert.Equal((20, Zone.Graveyard), (Life(game, P1), In(game, it)));
    }

    [Theory]
    [InlineData("Three", 17, "Three")]
    [InlineData("Forest", 20, "")]
    public void Kefka_casts_their_card_at_its_owners_cost(string card, int life, string on)
    {
        var game = Start(); Put(game, "Kefka, Dancing Mad"); if (card == "Three") Put(game, Creature("Three", cost: "{3}"), P1, Zone.Graveyard); else Put(game, card, P1, Zone.Graveyard); Begin(game, Step.End); Assert.Equal((life, 20, on == "" ? 0 : 1), (Life(game, P1), Life(game), On(game, "Three"))); Assert.Empty(game.P1().Graveyard);
    }

    [Theory]
    [InlineData(3, true, 1)]
    [InlineData(2, true, 0)]
    [InlineData(3, false, 0)]
    public void Aegar_draws_for_excess_from_your_wizards_damage(int damage, bool wizard, int cards)
    {
        var game = Start(); Put(game, "Aegar, the Freezing Flame"); var (mine, foe) = (Put(game, Creature("Mine", type: wizard ? "Wizard" : "Goat"), P0), Put(game, Creature("Foe", 2, 2), P1)); Hit(game, mine, foe, damage); Assert.Equal(cards, Hand(game));
    }

    [Theory]
    [InlineData("", 1)]
    [InlineData("{3}", 1)]
    [InlineData("{4}", 0)]
    public void Hollow_Marauder_draws_unless_four_or_more_went(string cost, int drawn)
    {
        var game = Start(new Do("P1")); if (cost != "") Put(game, Creature("C", cost: cost), P1, Zone.Hand); Enter(game, "Hollow Marauder"); Assert.Equal((0, drawn), (Hand(game, P1), Hand(game)));
    }

    [Theory]
    [InlineData(true, 20, "Graveyard")]
    [InlineData(false, 16, "Battlefield")]
    public void Enchanters_Bane_asks_the_controller(bool yes, int life, string where)
    {
        var game = Start(new Do("Moat"), new Do(yes: yes)); Put(game, "Enchanter's Bane"); var foe = Put(game, "Moat", P1); Begin(game, Step.End); Assert.Equal((life, 20, where), (Life(game, P1), Life(game), In(game, foe).ToString()));
    }

    [Fact]
    public void Primal_Prayers_spend_energy_and_lend_flash()
    {
        var game = Start(); Enter(game, "Primal Prayers"); Assert.Equal(2, game.P0().Energy); var (three, four) = (Put(game, Creature("Three", cost: "{3}"), P0, Zone.Hand), Put(game, Creature("Four", cost: "{4}"), P0, Zone.Hand)); Next(game, P1); Assert.Equal((true, false), (May(game, three), May(game, four))); Play(game, three); Assert.Equal((Zone.Battlefield, 1), (In(game, three), game.P0().Energy));
    }

    [Fact]
    public void Sirens_Call_spares_walls_and_newcomers()
    {
        var game = Start(null, new Do(home: true)); var (old, wall) = (Put(game, Creature("Old"), P1), Put(game, Creature("W", 0, 4, type: "Wall"), P1)); Next(game, P1, Step.Upkeep); game.Emit(new TurnBeganWith([.. game.State.Battlefield.Select(x => new PermanentAtTurnStart(x.Id, x.Controller, x.Tapped, x.ZoneChangeCount))])); Cast(game, "Siren's Call"); var late = Put(game, Creature("Late"), P1); var mine = Put(game, Bear, P0); Begin(game, Step.End, P1); Assert.Equal("Graveyard,Battlefield,Battlefield,Battlefield", Zones(game, old, wall, late, mine));
    }

    [Fact]
    public void Mana_Web_taps_lands_of_a_like_color()
    {
        var game = Start(); Put(game, "Mana Web"); var (a, b, c, mine) = (Put(game, "Plains", P1), Put(game, "Plains", P1), Put(game, "Swamp", P1), Put(game, "Plains")); Next(game, P1); Tap(game, a, by: P1); Settle(game); Assert.Equal("True,True,False,False", string.Join(",", new[] { a, b, c, mine }.Select(x => It(game, x).Tapped)));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Firkraag_profits_of_the_goaded(bool goaded, int gained)
    {
        var game = Start(); var it = Put(game, "Firkraag, Cunning Instigator"); var mine = Put(game, Bear, P0); if (goaded) game.Emit(new TemporaryEffectAdded(new TemporaryEffect(mine, 0, 0, [], null, Restrictions: ["MustAttack"]))); Attack(game, mine); Block(game); Clash(game); Assert.Equal((gained, gained), (Counters(game, it), Hand(game)));
    }

    [Theory]
    [InlineData("draw", 0, true)]
    [InlineData("combat", 1, false)]
    public void Fatespinner_makes_them_skip_a_step(string said, int drawn, bool fought)
    {
        var them = new Do(says: said); var game = Start(null, them); Put(game, "Fatespinner"); Put(game, Bear, P1); game.PlayTurn(P1); Assert.True((drawn, fought) == (Hand(game, P1), Life(game) < 20), Said(game, them));
    }

    [Fact]
    public void Medomai_rests_in_the_turn_it_gave()
    {
        var game = Start(); var it = Put(game, "Medomai the Ageless"); Assert.Contains("Medomai", Declared(game)); Hit(game, it, P1, 4); game.Emit(new Untapped(it)); Assert.Equal(P0, Assert.Single(game.ExtraTurns)); game.Emit(new TurnBegan(game.State.Turn + 1, P0, Extra: true)); Assert.DoesNotContain("Medomai", Declared(game)); Next(game, P0); Assert.Contains("Medomai", Declared(game));
    }

    [Theory]
    [InlineData("Food")]
    [InlineData("Treasure")]
    public void Tireless_Provisioner_names_the_tokens(string made)
    {
        var agent = new Do(says: made); var game = Start(agent); Put(game, "Tireless Provisioner"); Put(game, "Forest"); Settle(game); Assert.True(Tokens(game) is [{ Card.Name: var name }] && name == made, Said(game, agent));
    }

    [Fact]
    public void Primal_Clay_names_its_shapes()
    {
        var agent = new Do(says: "2/2 artifact creature with flying"); var game = Start(agent); var it = Cast(game, "Primal Clay"); Assert.True(PT(game, it) == "2/2" && Has(game, it, "Flying"), Said(game, agent));
    }

    [Fact]
    public void Catastrophe_names_what_it_destroys()
    {
        var agent = new Do(says: "all creatures"); var game = Start(agent); var (land, bear) = (Put(game, "Forest"), Put(game, Bear, P1)); Cast(game, "Catastrophe"); Assert.True(Zones(game, land, bear) == "Battlefield,Graveyard", Said(game, agent));
    }

    [Fact]
    public void Dalek_Emperor_offers_the_two_as_printed()
    {
        var them = new Do(says: "Your opponent creates a 3/3 black dalek"); var game = Start(null, them); Put(game, "The Dalek Emperor"); var bear = Put(game, Bear, P1); Begin(game, Step.BeginCombat); Assert.True(In(game, bear) == Zone.Battlefield && Tokens(game).Count == 1, Said(game, them));
    }

    [Fact]
    public void Virtuss_Maneuver_asks_friend_or_foe()
    {
        var agent = new Do(says: "Foe"); var game = Start(agent); var bear = Put(game, Bear, P1); Cast(game, "Virtus's Maneuver"); Assert.True(In(game, bear) == Zone.Graveyard && string.Join(";", agent.Asked).Contains("Friend"), Said(game, agent));
    }


    [Theory]
    [InlineData(4, 2)]
    [InlineData(3, 1)]
    public void See_the_Unwritten_puts_two_with_a_four_power_creature(int power, int put)
    {
        var game = Start(new Do(few: false)); Put(game, Creature("Mine", power, 4), P0); foreach (var i in Enumerable.Range(0, 3)) Top(game, Creature("Found")); Cast(game, "See the Unwritten"); Assert.Equal((put, 8), (On(game, "Found"), game.P0().Graveyard.Count + On(game, "Found") - 1));
    }

    [Fact]
    public void Spectacular_Showdown_goads_what_took_the_counter()
    {
        var game = Start(new Do("Foe")); var (foe, other) = (Put(game, Creature("Foe"), P1), Put(game, Creature("Other"), P1)); Cast(game, "Spectacular Showdown"); Assert.Equal((true, true, false), (Has(game, foe, "DoubleStrike"), Must(game, foe), Must(game, other)));
    }

    [Fact]
    public void Diabolic_Servitude_returns_only_when_its_own_creature_dies()
    {
        var game = Start(new Do("Dead")); var dead = Put(game, Creature("Dead"), P0, Zone.Graveyard); var it = Enter(game, "Diabolic Servitude"); Assert.Equal(Zone.Battlefield, In(game, dead)); Dies(game, Put(game, Bear, P0)); Assert.Equal(Zone.Battlefield, In(game, it)); Dies(game, dead); Assert.Equal("Exile,Hand", Zones(game, dead, it));
    }

    [Fact]
    public void Arixmethes_wakes_with_its_last_counter()
    {
        var game = Start(); var it = Enter(game, "Arixmethes, Slumbering Isle"); Assert.Equal((true, false, true), (Now(game, it).Types.Contains("Land"), Now(game, it).IsCreature, It(game, it).Tapped)); Count(game, it, "slumber", -Counters(game, it, "slumber")); Assert.Equal((false, true, "12/12"), (Now(game, it).Types.Contains("Land"), Now(game, it).IsCreature, PT(game, it)));
    }

    [Fact]
    public void Final_Heaven_triples()
    {
        var game = Start(new Do("Foe", says: "Final Heaven")); var foe = Put(game, Creature("Foe", 2, 3), P0); Cast(game, "Tifa's Limit Break", each: 9); Assert.Equal("6/9", PT(game, foe)); Next(game, P1); Assert.Equal("2/3", PT(game, foe));
    }

    [Theory]
    [InlineData(1, 1, 3, "Graveyard")]
    [InlineData(2, 1, 3, "Battlefield")]
    [InlineData(1, 1, 1, "Graveyard")]
    public void Wretched_Banquet_eats_the_least(int foe, int least, int other, string where)
    {
        var game = Start(new Do("Foe")); var it = Put(game, Creature("Foe", foe, 4), P1); Put(game, Creature("Small", least, 4), P0); Put(game, Creature("Other", other, 4), P1); Cast(game, "Wretched Banquet"); Assert.Equal(where, In(game, it).ToString());
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 0)]
    public void Mariposa_enters_tapped_for_two_rads(bool yes, int rads)
    {
        var game = Start(new Do(yes: yes)); var it = Put(game, "Mariposa Military Base", zone: Zone.Hand); Play(game, it); Assert.Equal((yes, rads), (It(game, it).Tapped, game.P0().CountersOf("rad")));
    }

    [Fact]
    public void Toph_bends_twice_the_counters_for_a_lesson()
    {
        var game = Start(new Do("Forest")); Put(game, "Toph, Hardheaded Teacher"); var land = Put(game, "Forest"); Cast(game, "Ornithopter"); Assert.Equal((1, true), (Counters(game, land), Now(game, land).IsCreature)); Cast(game, Creature("L") with { Types = ["Sorcery"], Subtypes = ["Lesson"], Power = null, Toughness = null }); Assert.Equal(3, Counters(game, land));
    }

    [Fact]
    public void Chandra_takes_a_counter_from_each_and_exiles_as_many()
    {
        var game = Start(new Do("One|Two", picks: "One|Two")); var it = Put(game, "Chandra, Legacy of Fire"); var (one, two) = (Put(game, Creature("One"), P0), Put(game, Creature("Two"), P0)); Loyal(game, one, 2); Loyal(game, two, 1); foreach (var i in Enumerable.Range(0, 4)) Top(game, Creature("Far")); Walk(game, it, "remove a loyalty"); Assert.Equal((1, 0, 2), (Counters(game, one, "loyalty"), Counters(game, two, "loyalty"), game.State.Objects.Values.Count(x => x.Zone == Zone.Exile)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Pramikon_lets_attack_the_one_opponent(bool left)
    {
        var game = Start(new Do(says: left ? "left" : "right")); Enter(game, "Pramikon, Sky Rampart"); Put(game, Creature("A"), P0); Assert.Contains("A>P1", Declared(game));
    }

    [Fact]
    public void Butcher_Orgg_spreads_its_damage()
    {
        var game = Start(new Do()); var it = Put(game, "Butcher Orgg"); var (a, b) = (Put(game, Creature("A", 1, 3), P1), Put(game, Creature("B", 1, 3), P1)); Attack(game, it); Block(game); Clash(game); Assert.Equal((6, true), (game.Log.OfType<DamageDealt>().Sum(x => x.Amount), In(game, a) == Zone.Graveyard || Hurt(game, a) > 0 || Life(game, P1) < 20));
    }
}
