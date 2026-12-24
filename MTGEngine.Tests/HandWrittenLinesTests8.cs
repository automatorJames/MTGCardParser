using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Plays of cards whose line is written by hand, those of the much-played cards that some test names (the fifth parcel of them), in what those tests leave out. What must happen is taken from the card and the rules.</summary>
public sealed partial class HandWrittenLinesTests8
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

        public string Wants = wants, At = at;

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
                    if (At is not null) return new DecisionResponse(Attacks: [.. (attackers.LegalAttacks ?? []).Where(x => NameOf(state, x.Defender) == At)]);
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
        var ways = game.LegalActions(by ?? P0).OfType<CastSpell>().Where(x => x.Card == card && x.Alternative != -1).ToList();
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
    public void Vats_with_toughnesses_no_longer_equal_does_nothing()
    {
        var game = Start(new Do("A|B"));
        var (a, b) = (Put(game, Creature("A", 1, 3), P1), Put(game, Creature("B", 2, 3), P1));
        Cast(game, "V.A.T.S.", settle: false);
        game.Emit(new CountersChanged(a, "+1/+1", 1));
        Settle(game);
        Assert.Equal("Battlefield,Battlefield", Zones(game, a, b));
    }

    [Fact]
    public void Wylls_Reversal_turns_an_ability_and_copies_it()
    {
        var you = new Do("ability|P1"); var game = Start(you, new Do("P0"));
        Put(game, Creature("Big", 20, 20), P0);
        var it = Put(game, "Prodigal Sorcerer", P1);
        game.Take(Abilities(game, it, P1)[0], P1);
        Cast(game, "Wyll's Reversal");
        Assert.Equal((20, 18), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Everlasting_Torment_leaves_planeswalkers_their_loyalty_rule()
    {
        var game = Start();
        Put(game, "Everlasting Torment");
        var jace = Put(game, "Jace Beleren", P1); Loyal(game, jace, 5);
        Hit(game, Put(game, Bear, P0), jace, 2);
        game.ChangeLife(P0, 3, "test");
        Assert.Equal((3, 0, 20), (Counters(game, jace, "loyalty"), Counters(game, jace, "-1/-1"), Life(game)));
    }

    [Fact]
    public void Calibrated_Blast_finds_no_nonland()
    {
        var game = Start(new Do("P1"));
        Cast(game, "Calibrated Blast");
        Assert.Equal((20, 20, 40), (Life(game), Life(game, P1), Library(game)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Yidris_gives_cascade_to_your_spells_from_your_hand(int which)
    {
        var game = Start(new Do("P1"), new Do("P0"));
        var it = Put(game, "Yidris, Maelstrom Wielder");
        Hit(game, it, P1, 5);
        if (which == 0) { Top(game, "Lightning Bolt", P1); Cast(game, Thing("Rock", "{3}", "Artifact") with { Keywords = ["Flash"] }, P1); Assert.Equal((20, 15), (Life(game), Life(game, P1))); }
        if (which == 1) { Dies(game, it); Top(game, "Lightning Bolt"); Cast(game, Thing("Rock", "{3}", "Artifact")); Assert.Equal(12, Life(game, P1)); }
        if (which == 2) { Hit(game, it, P1, 1); Top(game, "Lightning Bolt"); Top(game, "Lightning Bolt"); Cast(game, Thing("Rock", "{3}", "Artifact")); Assert.Equal(20 - 6 - 6, Life(game, P1)); }
    }

    [Fact]
    public void Zoyowa_burns_who_has_nothing()
    {
        var game = Start();
        Put(game, "Zoyowa Lava-Tongue");
        Begin(game, Step.End);
        Assert.Equal(20, Life(game, P1));
        Dies(game, Put(game, Bear, P0));
        Begin(game, Step.End);
        Assert.Equal(17, Life(game, P1));
    }

    [Fact]
    public void Odric_counts_the_others_as_they_attacked()
    {
        var you = new Do(); var game = Start(you);
        var it = Put(game, "Odric, Master Tactician");
        var bears = new[] { Put(game, Bear, P0), Put(game, Bear, P0), Put(game, Bear, P0) };
        Put(game, Creature("Foe"), P1);
        ObjectId[] all = [it, .. bears];
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [.. all], all.ToImmutableDictionary(x => x, _ => TargetRef.Of(P1))));
        game.CheckStateAndTriggers();
        Assert.Single(game.State.Stack);
        game.MoveToZone(bears[0], Zone.Graveyard);
        Settle(game);
        Assert.NotEqual("", Offered(game, you, blocks: true));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Ertais_Meddling_puts_back_the_original_spell(bool x)
    {
        var them = new Do("P0", number: 3); var game = Start(new Do("Blaze|Lightning Bolt", number: 1), them);
        Next(game, P1);
        var spell = Cast(game, x ? "Blaze" : "Lightning Bolt", P1, each: x ? 1 : 4, settle: false);
        Cast(game, "Ertai's Meddling", each: 1);
        Assert.Equal((Zone.Exile, 1), (In(game, spell), Counters(game, spell, "delay")));
        them.Wants = "P1";
        Next(game, P0); Next(game, P1, Step.Upkeep);
        Assert.Equal((Zone.Graveyard, 17, 20), (In(game, spell), Life(game), Life(game, P1)));
    }

    [Fact]
    public void Ertais_Meddling_doesnt_cast_it_again()
    {
        var game = Start(new Do("Lightning Bolt", number: 1), new Do("P0"));
        Next(game, P1);
        var spell = Cast(game, "Lightning Bolt", P1, settle: false);
        Cast(game, "Ertai's Meddling", each: 1);
        Next(game, P0); Next(game, P1, Step.Upkeep);
        Assert.DoesNotContain(game.State.ThisTurnEventList.OfType<SpellCast>(), e => e.Item.Spell == spell);
    }

    [Fact]
    public void Demonlord_Belzenlok_ends_with_the_library()
    {
        var game = Start();
        var big = Top(game, Creature("Big", cost: "{4}{G}")); var hand = Hand(game);
        var before = game.Log.Count;
        Enter(game, "Demonlord Belzenlok");
        Assert.Equal((Zone.Hand, hand + 1, 19, 0), (In(game, big), Hand(game), Life(game), Library(game)));
        Assert.Single(game.Log.Skip(before).OfType<DamageDealt>());
    }

    [Fact]
    public void Demonlord_Belzenlok_deals_its_damage_at_once()
    {
        var game = Start();
        Top(game, Creature("Small", cost: "{G}")); Top(game, Creature("Big", cost: "{4}{G}")); Top(game, Creature("Big", cost: "{4}{G}"));
        var before = game.Log.Count;
        Enter(game, "Demonlord Belzenlok");
        Assert.Equal(17, Life(game));
        Assert.Equal(3, Assert.Single(game.Log.Skip(before).OfType<DamageDealt>()).Amount);
    }

    [Fact]
    public void Island_Sanctuary_leaves_planeswalkers_and_islandwalkers()
    {
        var them = new Do(); var game = Start(null, them);
        Put(game, "Island Sanctuary");
        var jace = Put(game, "Jace Beleren"); Loyal(game, jace, 3);
        game.Emit(new StepBegan(Step.Draw, P0));
        var hand = Hand(game); game.Draw(P0, 1);
        Assert.Equal(hand, Hand(game));
        Next(game, P1);
        Put(game, Creature("Ground"), P1); Put(game, Creature("Walk") with { Keywords = ["Islandwalk"] }, P1); Put(game, Creature("Fly") with { Keywords = ["Flying"] }, P1);
        Assert.Equal("Fly>Jace Beleren|Fly>P0|Ground>Jace Beleren|Walk>Jace Beleren|Walk>P0", string.Join("|", Offered(game, them).Split('|').Order()));
        Next(game, P0); Next(game, P1);
        foreach (var x in game.State.Battlefield.Where(x => x.Tapped).ToList()) game.Emit(new Untapped(x.Id));
        Assert.Contains("Ground>P0", Offered(game, them));
    }

    [Theory]
    [InlineData(Step.Main1, true)]
    [InlineData(Step.Draw, false)]
    public void Island_Sanctuary_asks_only_for_draws_of_the_draw_step(Step step, bool yes)
    {
        var you = new Do(yes: yes); var game = Start(you);
        Put(game, "Island Sanctuary");
        game.Emit(new StepBegan(step, P0));
        var hand = Hand(game); game.Draw(P0, 1);
        Assert.Equal((hand + 1, step == Step.Draw), (Hand(game), you.Asked.Any(x => x.StartsWith("P0:"))));
    }

    [Theory]
    [InlineData(1, 1, false)]
    [InlineData(2, 1, true)]
    public void Tekuthal_takes_counters_from_among_others(int one, int two, bool may)
    {
        var game = Start(new Do());
        var it = Put(game, "Tekuthal, Inquiry Dominus"); Count(game, it, "+1/+1", 5);
        var (a, b, foe) = (Put(game, Creature("A"), P0), Put(game, "Mind Stone"), Put(game, Creature("Foe"), P1));
        Count(game, a, "+1/+1", one); Count(game, b, "charge", two); Count(game, foe, "+1/+1", 5);
        Mana(game);
        Assert.Equal(may, Abilities(game, it).Count > 0);
        if (!may) return;
        Use(game, it);
        Assert.Equal((0, 0, 5, 5, 1, true), (Counters(game, a), Counters(game, b, "charge"), Counters(game, foe), Counters(game, it), Counters(game, it, "indestructible"), Has(game, it, "Indestructible")));
    }

    [Fact]
    public void Rain_of_Riches_wants_the_first_paid_with_treasure()
    {
        var game = Start(new Do("P1"));
        Put(game, "Rain of Riches");
        Top(game, "Lightning Bolt"); Top(game, "Lightning Bolt");
        Cast(game, Thing("Rock", "{3}", "Artifact")); game.Emit(new PoolEmptied(P0));
        Assert.Equal(20, Life(game, P1));
        for (var i = 0; i < 2; i++)
        {
            game.CreateToken(new MTGRulesIR.Model.TokenSpec(Predefined: "Treasure"), P0); game.Emit(new ManaAdded(P0, Color.Red, 2));
            var rock = Put(game, Thing("Rock " + i, "{3}", "Artifact"), P0, Zone.Hand);
            Play(game, rock);
            Assert.Equal(17, Life(game, P1));
        }
    }

    [Fact]
    public void Curse_of_Shaken_Faith_hurts_for_a_copy()
    {
        var game = Start(null, new Do("Lightning Bolt|P0"));
        var it = Put(game, "Curse of Shaken Faith"); game.MoveToZone(it, Zone.Hand); game.MoveToZone(it, Zone.Battlefield, P0, attachToPlayer: P1);
        Cast(game, "Lightning Bolt", P1, settle: false); game.CheckStateAndTriggers();
        Assert.Equal(20, Life(game, P1));
        Cast(game, "Twincast", P1);
        Assert.Equal((14, 16), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Titanias_Song_silences_and_kills_the_free()
    {
        var game = Start();
        var (ring, mox, myr) = (Put(game, "Sol Ring", P1), Put(game, "Mox Emerald"), Put(game, "Darksteel Myr"));
        var song = Put(game, "Titania's Song"); Settle(game);
        Assert.Equal(("1/1", 0, Zone.Graveyard, "0/1", true), (PT(game, ring), Now(game, ring).Abilities.Count, In(game, mox), PT(game, myr), Has(game, myr, "Indestructible")));
        Dies(game, song);
        var late = Put(game, "Mind Stone");
        Assert.True(Now(game, late).IsCreature);
        Next(game, P1);
        Assert.False(Now(game, late).IsCreature || Now(game, ring).IsCreature);
        Assert.NotEmpty(Now(game, ring).Abilities);
    }

    [Theory]
    [InlineData(true, 3)]
    [InlineData(false, 0)]
    public void Omnath_reveals_if_you_wish(bool yes, int mana)
    {
        var game = Start(new Do(yes: yes));
        Put(game, "Omnath, Locus of All");
        Next(game, P1); Next(game, P0, Step.Draw);
        var top = Top(game, Creature("Red", cost: "{1}{R}{R}{R}"));
        Begin(game, Step.Main1);
        Assert.Equal((Zone.Hand, mana, mana), (In(game, top), Pool(game), game.P0().Pool.Of(Color.Red)));
    }

    [Fact]
    public void Crabominations_emerge_keeps_its_black_mana()
    {
        var game = Start();
        Put(game, Thing("Vast", "{9}", "Artifact"), P0);
        var it = Put(game, "Crabomination", P0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Black, 1)); game.Emit(new ManaAdded(P0, Color.Green, 1));
        Assert.Equal(0, Otherwise(game, it));
        game.Emit(new ManaAdded(P0, Color.Black, 1));
        Assert.Equal(1, Otherwise(game, it));
    }

    [Fact]
    public void Rikku_cares_who_puts_the_counters()
    {
        var game = Start();
        Put(game, "Rikku, Resourceful Guardian");
        var (bear, foe, theirs) = (Put(game, Bear, P0), Put(game, Creature("Foe"), P1), Put(game, Creature("Other"), P1));
        game.Emit(new CountersChanged(bear, "+1/+1", 1, P1)); game.Emit(new CountersChanged(theirs, "stun", 1, P0)); Settle(game);
        Assert.Equal(theirs, Assert.Single(game.State.Temporary).Target);
    }

    [Fact]
    public void Devastating_Mastery_for_its_full_cost_returns_nothing()
    {
        var game = Start();
        var foe = Put(game, Bear, P1);
        Cast(game, "Devastating Mastery", each: 6);
        Assert.Equal(Zone.Graveyard, In(game, foe));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Tariff_is_paid_in_the_creatures_own_mana(bool green)
    {
        var game = Start();
        var (mine, foe, small) = (Put(game, Creature("Mine", cost: "{3}"), P0), Put(game, Creature("Foe", cost: "{1}{G}"), P1), Put(game, Creature("Small", cost: "{G}"), P1));
        for (var i = 0; i < 2; i++) Put(game, green ? "Forest" : "Island", P1);
        var it = Put(game, "Tariff", P0, Zone.Hand); game.Emit(new ManaAdded(P0, Color.White, 2));
        Play(game, it);
        Assert.Equal("Graveyard," + (green ? "Battlefield" : "Graveyard") + ",Battlefield", Zones(game, mine, foe, small));
    }

    [Fact]
    public void Tariff_takes_a_token_that_has_no_cost()
    {
        var game = Start();
        game.CreateToken(new MTGRulesIR.Model.TokenSpec(["Creature"], ["Goblin"], [Color.Red.ToString()], new MTGRulesIR.Model.Fixed(1), new MTGRulesIR.Model.Fixed(1)), P1);
        Cast(game, "Tariff");
        Assert.Empty(Tokens(game, P1));
    }

    [Fact]
    public void Bronzehide_Lion_returns_to_who_held_it()
    {
        var game = Start();
        var it = Put(game, "Bronzehide Lion", P1); game.Emit(new ControlChanged(it, P0));
        var (bear, foe) = (Put(game, Bear, P0), Put(game, Creature("Foe"), P1));
        Dies(game, it);
        Assert.Equal((Zone.Battlefield, P0, bear), (In(game, it), game.State.Object(it).Controller, game.State.Object(it).AttachedTo));
    }

    [Fact]
    public void Fangs_of_Kalonia_overloaded_doubles_each_of_yours()
    {
        var game = Start();
        var (a, b, foe) = (Put(game, Creature("A"), P0), Put(game, Creature("B"), P0), Put(game, Creature("Foe"), P1));
        Count(game, b, "+1/+1", 1); Count(game, foe, "+1/+1", 1);
        var it = Put(game, "Fangs of Kalonia", P0, Zone.Hand); Mana(game);
        Otherwise(game, it, cast: true);
        Assert.Equal((2, 4, 1), (Counters(game, a), Counters(game, b), Counters(game, foe)));
    }

    [Fact]
    public void Final_Act_takes_every_kind_of_players_counters()
    {
        var game = Start(new Do(says: "counters"));
        foreach (var who in new[] { P0, P1 }) foreach (var kind in new[] { "rad", "experience" }) game.Emit(new PlayerCountersChanged(who, kind, 3));
        Cast(game, "Final Act", each: 6);
        Assert.Equal((0, 0, 3, 3), (game.P1().CountersOf("rad"), game.P1().CountersOf("experience"), game.P0().CountersOf("rad"), game.P0().CountersOf("experience")));
    }

    [Fact]
    public void Illusionary_Mask_minds_the_kind_of_mana()
    {
        var you = new Do("Blue"); var game = Start(you);
        var it = Put(game, "Illusionary Mask");
        var (blue, green, three) = (Put(game, Creature("Blue", cost: "{1}{U}"), P0, Zone.Hand), Put(game, Creature("Green", cost: "{1}{G}"), P0, Zone.Hand), Put(game, Creature("Three", cost: "{3}"), P0, Zone.Hand));
        game.Emit(new ManaAdded(P0, Color.Green, 2));
        game.Take(Abilities(game, it)[0], P0); Settle(game);
        Assert.Equal("Hand,Battlefield,Hand", Zones(game, blue, green, three));
    }

    [Theory]
    [InlineData(Zone.Hand, false)]
    [InlineData(Zone.Graveyard, true)]
    public void Haakon_is_cast_from_the_graveyard_only(Zone zone, bool may)
    {
        var game = Start();
        Assert.Equal(may, CanCast(game, Put(game, "Haakon, Stromgald Scourge", P0, zone)));
    }

    [Fact]
    public void Haakon_isnt_cast_from_exile()
    {
        var game = Start(new Do("P1"));
        var it = Put(game, "Robber of the Rich");
        for (var i = 0; i < 3; i++) Put(game, Bear, P1, Zone.Hand);
        var haakon = Top(game, "Haakon, Stromgald Scourge", P1);
        Attack(game, it);
        Assert.Equal((Zone.Exile, false), (In(game, haakon), CanCast(game, haakon)));
    }

    [Fact]
    public void Struggle_for_Project_Purity_counts_only_cards_drawn()
    {
        var game = Start(new Do(says: "Brotherhood"));
        Put(game, "Struggle for Project Purity"); Settle(game);
        foreach (var card in game.P1().Library.ToList()) game.MoveToZone(card, Zone.Exile);
        var hand = Hand(game);
        Begin(game, Step.Upkeep);
        Assert.Equal(hand, Hand(game));
    }

    [Fact]
    public void Ultimas_blight_takes_the_types_of_any_land()
    {
        var game = Start(new Do("Tropical Island"));
        var it = Put(game, "Ultima, Origin of Oblivion");
        var land = Put(game, "Tropical Island", P1);
        Attack(game, it);
        Assert.Equal((1, 0, true), (Counters(game, land, "blight"), Now(game, land).Subtypes.Count(), Now(game, land).Types.Contains("Land")));
        Tap(game, land, by: P1);
        Assert.Equal(1, game.P1().Pool.Colorless);
        Count(game, land, "blight", -1);
        Assert.Contains("Island", Now(game, land).Subtypes);
    }

    [Fact]
    public void Triton_Tactics_holds_those_blocked_by_either()
    {
        var game = Start(new Do(), new Do("A|B"));
        var (x, y, z) = (Put(game, Creature("X", 3, 9), P0), Put(game, Creature("Y", 3, 9), P0), Put(game, Creature("Z", 3, 9), P0));
        var (a, b) = (Put(game, Creature("A", 1, 2), P1), Put(game, Creature("B", 1, 2), P1));
        Attack(game, x, y, z);
        foreach (var i in new[] { x, y, z }) game.Emit(new Untapped(i));
        Block(game, (a, x), (b, y));
        Cast(game, "Triton Tactics", P1);
        Assert.Equal(("1/5", "1/5"), (PT(game, a), PT(game, b)));
        Begin(game, Step.EndCombat);
        Assert.Equal((true, true, false), (game.State.Object(x).Tapped, game.State.Object(y).Tapped, game.State.Object(z).Tapped));
    }

    [Fact]
    public void Ashling_gives_evoke_from_the_hand_to_permanents_only()
    {
        var game = Start();
        Put(game, "Ashling, the Limitless");
        var hand = Put(game, Creature("Ele", type: "Elemental", cost: "{8}{G}"), P0, Zone.Hand);
        var other = Put(game, Creature("Bea", cost: "{8}{G}"), P0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Green, 4));
        Assert.Equal((1, 0), (Otherwise(game, hand), Otherwise(game, other)));
        Otherwise(game, hand, cast: true);
        Assert.Equal(Zone.Graveyard, In(game, hand));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Diluvian_Primordial_exiles_only_what_it_casts(bool yes)
    {
        var game = Start(new Do("Lightning Bolt|P1", yes: yes));
        var bolt = Put(game, "Lightning Bolt", P1, Zone.Graveyard);
        Enter(game, "Diluvian Primordial");
        Assert.Equal(yes ? (Zone.Exile, 17) : (Zone.Graveyard, 20), (In(game, bolt), Life(game, P1)));
    }

    [Fact]
    public void Savage_Punch_needs_both_to_fight()
    {
        var game = Start(new Do("Mine|Foe"));
        var (mine, foe) = (Put(game, Creature("Mine", 4, 4), P0), Put(game, Creature("Foe", 2, 5), P1));
        Cast(game, "Savage Punch", settle: false);
        game.MoveToZone(foe, Zone.Hand); Settle(game);
        Assert.Equal(("6/6", 0), (PT(game, mine), Hurt(game, mine)));
    }

    [Fact]
    public void Drain_Power_takes_the_floating_mana_too()
    {
        var game = Start(new Do("P1"));
        Put(game, "Island", P1); Put(game, "Swamp", P1); var used = Put(game, "Forest", P1); game.Emit(new Tapped(used));
        game.Emit(new ManaAdded(P1, Color.Red, 2));
        var it = Put(game, "Drain Power", P0, Zone.Hand); game.Emit(new ManaAdded(P0, Color.Blue, 2));
        Play(game, it);
        Assert.Equal((0, 4, 2, 1, 1, 0), (Pool(game, P1), Pool(game), game.P0().Pool.Of(Color.Red), game.P0().Pool.Of(Color.Blue), game.P0().Pool.Of(Color.Black), game.P0().Pool.Of(Color.Green)));
    }

    [Fact]
    public void Drain_Power_aimed_at_yourself_keeps_your_mana()
    {
        var game = Start(new Do("P0"));
        Put(game, "Island"); Put(game, "Swamp");
        var it = Put(game, "Drain Power", P0, Zone.Hand); game.Emit(new ManaAdded(P0, Color.Blue, 3));
        Play(game, it);
        Assert.Equal(3, Pool(game));
    }

    [Fact]
    public void Sentinel_Tower_counts_both_players_spells()
    {
        var game = Start(new Do("P1"), new Do("P0"));
        Put(game, "Sentinel Tower");
        Cast(game, "Divination"); Cast(game, "Opt", P1); Cast(game, Thing("Rock", "{1}", "Artifact")); Cast(game, "Opt");
        Assert.Equal(20 - 1 - 2 - 3, Life(game, P1));
        Next(game, P1);
        Cast(game, "Opt", P1);
        Assert.Equal(14, Life(game, P1));
    }

    [Fact]
    public void Sidisi_wants_exactly_one_more()
    {
        var game = Start();
        var it = Put(game, "Sidisi, Regent of the Mire");
        var fodder = Put(game, Creature("Two"), P0);
        var (two, four) = (Put(game, Creature("Old", cost: "{1}{B}"), P0, Zone.Graveyard), Put(game, Creature("Four", cost: "{3}{B}"), P0, Zone.Graveyard));
        Assert.Empty(Abilities(game, it));
        var three = Put(game, Creature("Three", cost: "{2}{B}"), P0, Zone.Graveyard);
        Use(game, it);
        Assert.Equal("Graveyard,Graveyard,Graveyard,Battlefield", Zones(game, fodder, two, four, three));
    }

    [Fact]
    public void Calamity_minds_its_own_riders()
    {
        var you = new Do("Rider"); var game = Start(you);
        var it = Put(game, "Calamity, Galloping Inferno");
        var steed = Put(game, "Brightfield Mustang");
        Put(game, Creature("Rider", 5, 5), P0); Put(game, Creature("Other", 5, 5), P0);
        Use(game, steed, "saddle");
        you.Wants = "Other";
        Use(game, it, "saddle");
        you.Wants = "Rider";
        Attack(game, it);
        Assert.Equal((1, 3), (On(game, "Rider"), On(game, "Other")));
    }

    [Fact]
    public void Repeated_Reverberation_waits_for_an_instant_a_sorcery_or_loyalty()
    {
        var game = Start(new Do("P1"));
        var jace = Put(game, "Jace Beleren");
        Cast(game, "Repeated Reverberation");
        Cast(game, Thing("Rock", "{1}", "Artifact"));
        Cast(game, "Lightning Bolt"); Cast(game, "Lightning Bolt");
        Assert.Equal(20 - 9 - 3, Life(game, P1));
        var hand = Hand(game);
        Walk(game, jace, "target player draws");
        Assert.Equal((hand, 1), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Repeated_Reverberation_copies_a_loyalty_ability()
    {
        var game = Start(new Do("P0"));
        var jace = Put(game, "Jace Beleren");
        Cast(game, "Repeated Reverberation");
        var hand = Hand(game);
        Walk(game, jace, "target player draws");
        Assert.Equal((hand + 3, 8), (Hand(game), Counters(game, jace, "loyalty")));
    }

    [Theory]
    [InlineData("A|B", 2)]
    [InlineData("nobody", 0)]
    public void Coveted_Falcon_turned_up_gives_and_draws(string wants, int gives)
    {
        var game = Start(new Do(wants, few: true));
        var it = Put(game, "Coveted Falcon"); game.Emit(new TurnedFace(it, true));
        var (a, b) = (Put(game, Creature("A"), P0), Put(game, Thing("B", "{1}", "Artifact"), P0));
        var hand = Hand(game);
        game.Emit(new TurnedFace(it, false)); Settle(game);
        Assert.Equal((gives, hand + gives), (new[] { a, b }.Count(x => game.State.Object(x).Controller == P1), Hand(game)));
    }

    [Fact]
    public void Sword_of_Wealth_and_Power_wards_off_instants_and_sorceries()
    {
        var game = Start(new Do("Test Bear"), new Do("Test Bear"));
        var (sword, bear) = (Put(game, "Sword of Wealth and Power"), Put(game, Bear, P0));
        game.Emit(new Attached(sword, bear)); Settle(game);
        Assert.Equal("4/4", PT(game, bear));
        Cast(game, "Pyroclasm");
        Assert.Equal((Zone.Battlefield, 0), (In(game, bear), Hurt(game, bear)));
        Cast(game, "Shock", P1);
        Assert.Equal((0, true), (Hurt(game, bear), Life(game) < 20 || Life(game, P1) < 20));
    }

    [Fact]
    public void Olag_counts_the_creatures_exiled()
    {
        var game = Start(new Do("Serra Angel"));
        var it = Put(game, "Ludevic, Necrogenius // Olag, Ludevic's Hubris");
        Put(game, "Serra Angel", P0, Zone.Graveyard); Put(game, "Hill Giant", P0, Zone.Graveyard);
        Mana(game);
        game.Take(Abilities(game, it)[^1], P0); Settle(game);
        var now = Now(game, it);
        Assert.Equal(("6/6", 2, true, true, true, true), (PT(game, it), Counters(game, it), now.Subtypes.Contains("Zombie") && now.Subtypes.Contains("Angel"), now.Supertypes.Contains("Legendary"), Has(game, it, "Flying"), now.Colors.Contains(Color.White) && now.Colors.Contains(Color.Blue) && now.Colors.Contains(Color.Black)));
    }

    [Fact]
    public void Baldin_with_no_hand_and_new_creatures()
    {
        var game = Start();
        var it = Put(game, "Baldin, Century Herdmaster"); var bear = Put(game, Bear, P0);
        Put(game, "Forest", P0, Zone.Hand); Put(game, "Forest", P0, Zone.Hand);
        Attack(game, it);
        var late = Put(game, Creature("Late"), P0);
        game.Draw(P0, 1);
        Assert.Equal(("2/4", "2/2"), (PT(game, bear), PT(game, late)));
    }

    [Fact]
    public void Belt_of_Giant_Strength_is_cheaper_by_the_power_aimed_at()
    {
        var you = new Do("Big"); var game = Start(you);
        var (belt, big) = (Put(game, "Belt of Giant Strength"), Put(game, Creature("Big", 7, 7), P0));
        game.Emit(new ManaAdded(P0, Color.Green, 2));
        Assert.Empty(Abilities(game, belt));
        game.Emit(new ManaAdded(P0, Color.Green, 1));
        game.Take(Abilities(game, belt)[0], P0); Settle(game);
        Assert.Equal((0, "10/10"), (Pool(game), PT(game, big)));
        var weak = Put(game, Creature("Weak", -2, 2), P0); you.Wants = "Weak";
        game.Emit(new ManaAdded(P0, Color.Green, 10));
        game.Take(Abilities(game, belt)[0], P0); Settle(game);
        Assert.Equal((weak, 0), (game.State.Object(belt).AttachedTo, Pool(game)));
    }

    [Fact]
    public void Spatial_Binding_ends_with_your_upkeep()
    {
        var game = Start(new Do("Teferi's Imp"));
        var (it, imp) = (Put(game, "Spatial Binding"), Put(game, "Teferi's Imp"));
        Use(game, it);
        Assert.Equal(19, Life(game));
        Next(game, P1); Next(game, P0, Step.Untap);
        Assert.False(game.State.Object(imp).PhasedOut);
    }

    [Fact]
    public void Hulking_Metamorph_copies_an_artifact_as_a_creature()
    {
        var game = Start(new Do("Sol Ring"));
        Put(game, "Sol Ring");
        var it = Cast(game, "Hulking Metamorph", each: 6);
        Assert.Equal(("7/7", true, true, true), (PT(game, it), Now(game, it).IsCreature, Now(game, it).Types.Contains("Artifact"), Filters.HasName(game.State.Object(it), "Sol Ring")));
    }

    [Fact]
    public void Gatta_and_Luzzu_guard_only_the_one_and_only_now()
    {
        var game = Start(new Do("A"));
        var (a, b, foe) = (Put(game, Creature("A"), P0), Put(game, Creature("B", 2, 5), P0), Put(game, Creature("Foe"), P1));
        Enter(game, "Gatta and Luzzu");
        Hit(game, foe, a, 3); Hit(game, foe, b, 3); Hit(game, foe, a, 2);
        Assert.Equal((5, 0, 0, 3), (Counters(game, a), Hurt(game, a), Counters(game, b), Hurt(game, b)));
        Next(game, P1);
        Hit(game, foe, a, 2);
        Assert.Equal((5, 2), (Counters(game, a), Hurt(game, a)));
    }

    [Theory]
    [InlineData("Same", "Same", 1)]
    [InlineData("Same", "Weak", 2)]
    public void Malik_reveals_two_secret_choices(string mine, string theirs, int lost)
    {
        var game = Start(new Do(mine), new Do(theirs));
        var it = Put(game, "Malik, Grim Manipulator");
        var all = new[] { Put(game, Creature("Same"), P1), Put(game, Creature("Weak"), P1), Put(game, Creature("Third"), P1) };
        Settle(game);
        Assert.Equal((lost, Zone.Battlefield, Zone.Battlefield), (all.Count(x => In(game, x) == Zone.Graveyard), In(game, all[2]), In(game, it)));
    }

    [Fact]
    public void Lozhan_reads_an_adventure_by_its_own_value()
    {
        var game = Start(new Do("P1"));
        Put(game, "Lozhan, Dragons' Legacy");
        Cast(game, Creature("Drake", type: "Dragon", cost: "{4}{R}"));
        Assert.Equal(15, Life(game, P1));
        Cast(game, Creature("Bear", cost: "{4}{R}"));
        Assert.Equal(15, Life(game, P1));
    }

    [Theory]
    [InlineData("{U/R}{U/P}{2/U}{1}", "Instant", 3)]
    [InlineData("{2}{R}", "Instant", 0)]
    [InlineData("{U}{U}", "Creature", 0)]
    public void Namor_counts_the_blue_symbols(string cost, string type, int tokens)
    {
        var game = Start();
        Put(game, "Namor the Sub-Mariner");
        Cast(game, type == "Creature" ? Creature("Fish", cost: cost) : Spell("Wave", cost));
        Assert.Equal(tokens, Tokens(game).Count);
    }

    [Fact]
    public void Desolation_minds_each_who_tapped()
    {
        var game = Start();
        Put(game, "Desolation");
        var (mine, theirs, idle) = (Put(game, "Forest"), Put(game, "Plains", P1), Put(game, "Plains", P1));
        Tap(game, mine); Tap(game, theirs, by: P1);
        Begin(game, Step.End);
        Assert.Equal((20, 18, Zone.Graveyard, 1), (Life(game), Life(game, P1), In(game, mine), new[] { theirs, idle }.Count(x => In(game, x) == Zone.Graveyard)));
        Next(game, P1); Begin(game, Step.End, P1);
        Assert.Equal(18, Life(game, P1));
    }

    [Fact]
    public void Oversimplify_with_nothing_makes_what_dies()
    {
        var game = Start();
        var (a, b) = (Put(game, Creature("A", 3, 3), P0), Put(game, Creature("B", 4, 4), P0)); Count(game, a, "+1/+1", 1);
        Cast(game, "Oversimplify");
        Assert.Equal(("8/8", 0, Zone.Exile), (PT(game, Assert.Single(Tokens(game)).Id), Tokens(game, P1).Count, In(game, b)));
    }

    [Theory]
    [InlineData(3, 3)]
    [InlineData(1, 1)]
    public void Localized_Destruction_spares_the_power_paid(int pay, int power)
    {
        var game = Start(new Do(number: pay));
        game.Emit(new EnergyChanged(P0, 4));
        var (a, b) = (Put(game, Creature("One", 1, 1), P0), Put(game, Creature("Three", 3, 3), P0));
        Cast(game, "Localized Destruction");
        Assert.Equal((5 - pay, power == 1 ? "Battlefield,Graveyard" : "Graveyard,Battlefield"), (game.P0().Energy, Zones(game, a, b)));
    }

    [Fact]
    public void Localized_Destruction_unpaid_spares_none()
    {
        var game = Start(new Do(yes: false, number: 0));
        var none = Put(game, Creature("None", 0, 4), P0);
        Cast(game, "Localized Destruction");
        Assert.Equal((1, Zone.Graveyard), (game.P0().Energy, In(game, none)));
    }

    [Theory]
    [InlineData(5, 2)]
    [InlineData(1, 0)]
    public void Sokrates_turns_combat_damage_to_a_player_into_cards(int power, int cards)
    {
        var game = Start(new Do("Hitter"));
        var it = Put(game, "Sokrates, Athenian Teacher"); var hitter = Put(game, Creature("Hitter", power, 5), P0);
        Use(game, it, "until end of turn");
        var (mine, theirs) = (Hand(game), Hand(game, P1));
        Hit(game, hitter, P1, power);
        Assert.Equal((20, mine + cards, theirs + cards), (Life(game, P1), Hand(game), Hand(game, P1)));
        Hit(game, hitter, P1, power, combat: false);
        Assert.Equal(20 - power, Life(game, P1));
    }

    [Theory]
    [InlineData("{3}{G}", 5, Zone.Battlefield)]
    [InlineData("{8}{G}", 0, Zone.Graveyard)]
    public void Sarkhan_the_Mad_hurts_himself(string cost, int left, Zone where)
    {
        var game = Start();
        var it = Put(game, "Sarkhan the Mad"); var top = Top(game, Creature("Card", cost: cost));
        Walk(game, it, "reveal the top card");
        Assert.Equal((Zone.Hand, where, 20), (In(game, top), In(game, it), Life(game)));
        if (left > 0) Assert.Equal(left, Counters(game, it, "loyalty"));
    }

    [Fact]
    public void Toralf_answers_excess_but_not_combat()
    {
        var game = Start(new Do("P1"));
        Put(game, "Toralf, God of Fury // Toralf's Hammer");
        var (bear, foe, second, mine) = (Put(game, Bear, P0), Put(game, Creature("Foe"), P1), Put(game, Creature("Second"), P1), Put(game, Creature("Own"), P0));
        Hit(game, bear, foe, 5);
        Assert.Equal(17, Life(game, P1));
        Hit(game, bear, mine, 5);
        game.DealDamage(bear, TargetRef.Of(second), 5, true); Settle(game);
        Assert.Equal(17, Life(game, P1));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Kayas_token_is_a_flying_copy_for_the_turn(bool token)
    {
        var game = Start(new Do("Goblin|Hill Giant"));
        Put(game, "Kaya, Spirits' Justice");
        var goblin = game.CreateToken(new MTGRulesIR.Model.TokenSpec(["Creature"], ["Goblin"], ["Red"], new MTGRulesIR.Model.Fixed(1), new MTGRulesIR.Model.Fixed(1)), P0);
        var giant = Put(game, "Hill Giant", P0, token ? Zone.Battlefield : Zone.Graveyard);
        game.MoveToZone(giant, Zone.Exile); Settle(game);
        Assert.Equal(("3/3", true, true), (PT(game, goblin), Has(game, goblin, "Flying"), Filters.HasName(game.State.Object(goblin), "Hill Giant")));
        Next(game, P1);
        Assert.Equal(("1/1", false), (PT(game, goblin), Has(game, goblin, "Flying")));
    }

    [Theory]
    [InlineData("discard", 1, 0)]
    [InlineData("draw", 2, 1)]
    public void Davros_lets_the_loser_choose(string says, int theirs, int drawn)
    {
        var game = Start(new Do(), new Do(says: says));
        Put(game, "Davros, Dalek Creator"); Put(game, "Plains", P1, Zone.Hand); Put(game, "Plains", P1, Zone.Hand);
        var hand = Hand(game);
        game.ChangeLife(P1, -2, "loss"); Begin(game, Step.End);
        Assert.Empty(Tokens(game));
        game.ChangeLife(P1, -1, "loss"); Begin(game, Step.End);
        Assert.Equal((1, theirs, hand + drawn), (Tokens(game).Count, Hand(game, P1), Hand(game)));
    }

    [Fact]
    public void Last_Night_Together_lets_only_the_two_attack()
    {
        var you = new Do("A|B"); var game = Start(you);
        var (a, b) = (Put(game, Creature("A"), P0), Put(game, Creature("B"), P0)); Put(game, Creature("C"), P0);
        game.Emit(new Tapped(a));
        Cast(game, "Last Night Together");
        Assert.Equal(("4/4", "4/4", false, true), (PT(game, a), PT(game, b), game.State.Object(a).Tapped, Has(game, b, "Vigilance") && Has(game, b, "Haste") && Has(game, a, "Indestructible")));
    }

    [Fact]
    public void Ambitious_Augmenter_hands_on_every_kind()
    {
        var game = Start();
        var it = Put(game, "Ambitious Augmenter"); Count(game, it, "+1/+1", 2); Count(game, it, "charge", 1); Count(game, it, "flying", 1);
        Dies(game, it);
        var token = Assert.Single(Tokens(game)).Id;
        Assert.Equal(("2/2", 1, true), (PT(game, token), Counters(game, token, "charge"), Has(game, token, "Flying")));
        var bare = Put(game, "Ambitious Augmenter"); Dies(game, bare);
        Assert.Single(Tokens(game));
    }

    [Fact]
    public void Captured_by_the_Consulate_turns_only_the_single_target()
    {
        var game = Start(new Do("Held"), new Do("Mine|P0"));
        var held = Put(game, Creature("Held", 2, 9), P1); var mine = Put(game, Creature("Mine", 2, 9), P0);
        Cast(game, "Captured by the Consulate");
        Cast(game, "Lightning Bolt", P1);
        Assert.Equal((3, 0), (Hurt(game, held), Hurt(game, mine)));
        Next(game, P1);
        Assert.Equal((3, 0), (Hurt(game, held) + 3, Hurt(game, mine)));
    }

    [Fact]
    public void Vaevictis_gives_each_the_card_from_their_own_library()
    {
        var game = Start(new Do("Mine|Foe"));
        var it = Put(game, "Vaevictis Asmadi, the Dire");
        var (mine, foe) = (Put(game, Creature("Mine"), P0), Put(game, Creature("Foe"), P1));
        var (top, theirs) = (Top(game, "Lightning Bolt"), Top(game, Creature("New"), P1));
        Attack(game, it);
        Assert.Equal("Graveyard,Graveyard,Library,Battlefield", Zones(game, mine, foe, top, theirs));
        Assert.Equal(P1, game.State.Object(theirs).Controller);
    }

    [Fact]
    public void Primitive_Justice_gives_life_only_for_green()
    {
        var game = Start(new Do(says: "green"));
        for (var i = 0; i < 2; i++) Put(game, Thing("Relic " + i, "{1}", "Artifact"), P1);
        var it = Put(game, "Primitive Justice", P0, Zone.Hand); game.Emit(new ManaAdded(P0, Color.Red, 4));
        Play(game, it);
        Assert.Equal((0, 20), (game.State.Battlefield.Count(x => x.Card.Name.StartsWith("Relic")), Life(game)));
    }

    [Fact]
    public void Ensnared_by_the_Mara_counts_what_four_cards_cost()
    {
        var game = Start(null, new Do(says: "#1"));
        foreach (var cost in new[] { "{3}", "{2}{G}" }) Top(game, Creature("X", cost: cost), P1);
        Cast(game, "Ensnared by the Mara");
        Assert.Equal((14, 4), (Life(game, P1), game.State.Objects.Values.Count(x => x.Zone == Zone.Exile)));
    }

    [Fact]
    public void Killian_draws_once_for_your_auras_on_either_side()
    {
        var game = Start();
        Put(game, "Killian, Decisive Mentor");
        var (foe, other) = (Put(game, Creature("Foe"), P1), Put(game, Creature("Other"), P1));
        foreach (var on in new[] { foe, other }) { var aura = Put(game, "Flight"); game.Emit(new Attached(aura, on)); }
        Settle(game); var hand = Hand(game);
        Next(game, P1);
        hand = Hand(game);
        Attack(game, foe, other);
        Assert.Equal(hand + 1, Hand(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Astral_Drift_returns_what_it_exiled(bool yes)
    {
        var game = Start(new Do("Foe", yes: yes));
        Put(game, "Astral Drift");
        var foe = Put(game, Creature("Foe"), P1); game.Emit(new ControlChanged(foe, P0));
        var bone = Put(game, "Astral Drift", P0, Zone.Hand);
        Use(game, bone, "cycl");
        Assert.Equal(yes ? Zone.Exile : Zone.Battlefield, In(game, foe));
        Begin(game, Step.End);
        Assert.Equal((Zone.Battlefield, yes ? P1 : P0), (In(game, foe), game.State.Object(foe).Controller));
    }

    [Fact]
    public void The_War_Doctor_doesnt_count_itself()
    {
        var game = Start();
        var it = Enter(game, "The War Doctor");
        game.MoveToZone(Put(game, Bear, P1, Zone.Graveyard), Zone.Exile); Settle(game);
        game.MoveToZone(Put(game, Bear, P0, Zone.Hand), Zone.Exile); Settle(game);
        Assert.Equal(2, Counters(game, it, "time"));
    }

    [Fact]
    public void Share_the_Spoils_gives_one_a_turn_to_each()
    {
        var game = Start();
        Top(game, Creature("Mine", cost: "{R}")); Top(game, Creature("Theirs", cost: "{U}"), P1);
        var it = Put(game, "Share the Spoils"); Settle(game);
        ObjectId Card(string name) => game.State.Objects.Values.Single(x => x.Card.Name == name).Id;
        Assert.Equal((Zone.Exile, Zone.Exile), (In(game, Card("Mine")), In(game, Card("Theirs"))));
        game.Emit(new ManaAdded(P0, Color.Green, 2)); game.Emit(new ManaAdded(P1, Color.Green, 2));
        Assert.Equal((true, true, false), (May(game, Card("Mine")), May(game, Card("Theirs")), May(game, Card("Mine"), P1)));
        var next = Top(game, "Forest");
        Play(game, Card("Theirs"));
        Assert.Equal((Zone.Exile, false, false), (In(game, next), May(game, Card("Mine")), May(game, next)));
        Next(game, P1);
        game.Emit(new ManaAdded(P1, Color.Green, 2));
        Assert.True(May(game, Card("Mine"), P1));
        game.MoveToZone(it, Zone.Graveyard);
        Assert.False(May(game, Card("Mine"), P1));
    }

    [Fact]
    public void Glittering_Lion_loses_only_its_guard()
    {
        var game = Start();
        var it = Put(game, "Glittering Lion"); var aura = Put(game, "Flight"); game.Emit(new Attached(aura, it));
        var foe = Put(game, Creature("Foe"), P1);
        Hit(game, foe, it, 1);
        Assert.Equal(0, Hurt(game, it));
        Use(game, it, by: P1);
        Hit(game, foe, it, 1);
        Mana(game);
        Assert.Equal((1, true, 1), (Hurt(game, it), Has(game, it, "Flying"), Abilities(game, it).Count));
    }

    [Fact]
    public void Two_Paradox_Hazes_add_two_upkeeps()
    {
        var game = Start();
        for (var i = 0; i < 2; i++) { var it = Put(game, "Paradox Haze"); game.MoveToZone(it, Zone.Hand); game.MoveToZone(it, Zone.Battlefield, P0, attachToPlayer: P0); }
        game.PlayTurn(P0);
        Assert.Equal(3, game.Log.OfType<StepBegan>().Count(x => x.Step == Step.Upkeep));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Natural_Balance_levels_the_lands(bool yes)
    {
        var them = new Do(yes: yes, number: yes ? null : 0, few: !yes); var game = Start(null, them);
        for (var i = 0; i < 7; i++) Put(game, "Forest");
        for (var i = 0; i < 3; i++) Put(game, "Plains", P1);
        Cast(game, "Natural Balance");
        Assert.Equal((5, yes ? 5 : 3), (On(game, "Forest"), On(game, "Plains", P1)));
        Assert.Equal(yes, game.Log.OfType<LibraryShuffled>().Any(x => x.Player == P1));
    }

    [Fact]
    public void Natural_Balance_leaves_who_has_five()
    {
        var game = Start();
        for (var i = 0; i < 5; i++) { Put(game, "Forest"); Put(game, "Plains", P1); }
        Cast(game, "Natural Balance");
        Assert.Equal((5, 5), (On(game, "Forest"), On(game, "Plains", P1)));
    }

    [Fact]
    public void Soldier_Military_Program_asks_for_soldiers_of_yours()
    {
        var game = Start(new Do("A|Foe", says: "counter"));
        var (a, b, foe) = (Put(game, Creature("A", type: "Soldier"), P0), Put(game, Creature("B", type: "Soldier"), P0), Put(game, Creature("Foe", type: "Soldier"), P1));
        Put(game, "SOLDIER Military Program");
        Begin(game, Step.BeginCombat);
        Assert.Equal((1, 0), (Counters(game, a), Counters(game, foe)));
    }

    [Fact]
    public void One_Ring_without_a_bearer_mills_none()
    {
        var game = Start();
        Enter(game, "One Ring to Rule Them All");
        Assert.Equal((40, 40), (Library(game), Library(game, P1)));
    }

    [Fact]
    public void Disa_makes_one_for_many()
    {
        var game = Start();
        Put(game, "Disa the Restless");
        var (a, b) = (Put(game, Creature("A"), P0), Put(game, Creature("B"), P0));
        Attack(game, a, b); Clash(game);
        Assert.Equal(1, On(game, "Tarmogoyf"));
    }

    [Fact]
    public void Wedding_Ring_minds_whose_turn_it_is()
    {
        var game = Start();
        Put(game, "Wedding Ring"); var theirs = Put(game, "Wedding Ring", P1); Settle(game);
        foreach (var token in game.State.Battlefield.Where(x => x.IsToken).ToList()) game.MoveToZone(token.Id, Zone.Graveyard);
        game.ChangeLife(P1, 3, "gain"); Settle(game);
        Assert.Equal((20, 23), (Life(game), Life(game, P1)));
        Next(game, P1);
        game.ChangeLife(P1, 3, "gain"); Settle(game);
        Assert.Equal((23, 26), (Life(game), Life(game, P1)));
        game.MoveToZone(theirs, Zone.Graveyard);
        game.ChangeLife(P1, 3, "gain"); Settle(game);
        Assert.Equal(23, Life(game));
    }

    [Fact]
    public void Vronos_makes_an_artifact_a_construct_for_good()
    {
        var game = Start(new Do("Sol Ring"));
        var (it, ring) = (Put(game, "Vronos, Masked Inquisitor"), Put(game, "Sol Ring"));
        Walk(game, it, "9/9");
        Next(game, P1); game.MoveToZone(it, Zone.Graveyard);
        Assert.Equal(("9/9", true, true), (PT(game, ring), Now(game, ring).Subtypes.Contains("Construct"), Has(game, ring, "Vigilance") && Has(game, ring, "Indestructible")));
        Tap(game, ring);
        Assert.Equal(2, game.P0().Pool.Colorless);
    }

    [Fact]
    public void Scrivs_contract_hurts_who_attacks_you()
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe"), P1);
        Enter(game, "Scriv, the Obligator");
        var contract = Assert.Single(Tokens(game));
        Assert.Equal((foe, true), (contract.AttachedTo, Characteristics.Of(game.State, contract).Colors.Contains(Color.White)));
        Next(game, P1);
        Attack(game, foe);
        Assert.Equal(("2/2", 18), (PT(game, foe), Life(game, P1)));
    }

    [Fact]
    public void Meteor_Crater_needs_a_colour()
    {
        var game = Start();
        var it = Put(game, "Meteor Crater");
        game.TapsForManaByHand = [P0]; game.Emit(new PriorityGiven(P0));
        var before = game.LegalActions(P0).OfType<TapForMana>().Count(x => x.Source == it);
        Put(game, Creature("Bear", cost: "{G}"), P0); game.Emit(new PriorityGiven(P0));
        Assert.Equal((0, 1), (before, game.LegalActions(P0).OfType<TapForMana>().Count(x => x.Source == it)));
    }

    [Fact]
    public void Wicked_Akuba_wants_damage_of_this_turn()
    {
        var game = Start(new Do("P1"));
        var it = Put(game, "Wicked Akuba"); Mana(game);
        Assert.Empty(Abilities(game, it));
        Hit(game, it, P1, 2); Use(game, it); Use(game, it);
        Assert.Equal(16, Life(game, P1));
        Next(game, P1); Mana(game);
        Assert.Empty(Abilities(game, it));
    }

    [Fact]
    public void Grothama_counts_each_players_damage()
    {
        var game = Start();
        var it = Put(game, "Grothama, All-Devouring");
        Hit(game, Put(game, Bear, P0), it, 2); Hit(game, Put(game, Bear, P1), it, 3);
        var (mine, theirs) = (Hand(game), Hand(game, P1));
        Dies(game, it);
        Assert.Equal((mine + 2, theirs + 3), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Gruesome_Menagerie_returns_three_at_once()
    {
        var game = Start(new Do("One|Two|Three"));
        var all = new[] { Put(game, Creature("One", cost: "{G}"), P0, Zone.Graveyard), Put(game, Creature("Two", cost: "{1}{G}"), P0, Zone.Graveyard), Put(game, Creature("Three", cost: "{2}{G}"), P0, Zone.Graveyard), Put(game, Creature("Four", cost: "{3}{G}"), P0, Zone.Graveyard) };
        Cast(game, "Gruesome Menagerie");
        Assert.Equal("Battlefield,Battlefield,Battlefield,Graveyard", Zones(game, all));
    }

    [Theory]
    [InlineData(3, true, 1)]
    [InlineData(3, false, 0)]
    [InlineData(0, true, 0)]
    public void Shiko_and_Narset_copy_or_draw(int cost, bool player, int copies)
    {
        var game = Start(new Do("P1|Rock"), new Do("P0"));
        Put(game, "Shiko and Narset, Unified");
        Cast(game, Thing("Rock", "{1}", "Artifact"));
        var hand = Hand(game);
        if (cost == 3 && player) Cast(game, "Lightning Bolt");
        else if (player) Cast(game, "Fog");
        else { Cast(game, "Opt", P1, settle: false); ((Func<int>)(() => 0))(); Cast(game, "Memory Lapse"); }
        Assert.Equal(copies == 1 ? (14, hand) : (20, hand + 1), (Life(game, P1), Hand(game)));
    }

    [Fact]
    public void Zinnia_gives_offspring_to_creatures_only()
    {
        var game = Start();
        Put(game, "Zinnia, Valley's Voice");
        Cast(game, Creature("Mouse", 3, 3));
        Assert.Equal(2, On(game, "Mouse"));
        Assert.Equal("1/1", PT(game, Tokens(game).Single(x => x.Card.Name == "Mouse").Id));
        Cast(game, Thing("Rock", "{1}", "Artifact"));
        Assert.Equal(1, On(game, "Rock"));
    }

    [Fact]
    public void Gogo_copies_with_new_targets()
    {
        var you = new Do("P1", number: 2); var game = Start(you);
        var (gogo, tim) = (Put(game, "Gogo, Master of Mimicry"), Put(game, "Prodigal Sorcerer"));
        game.Take(Abilities(game, tim)[0], P0);
        you.Wants = "ability|P1";
        Use(game, gogo);
        Assert.Equal(17, Life(game, P1));
    }

    [Fact]
    public void Rescue_from_the_Underworld_forgets_a_token_and_a_card_that_moved()
    {
        var game = Start(new Do("Dead"));
        var dead = Put(game, Creature("Dead"), P0, Zone.Graveyard); var live = Put(game, Creature("Live"), P0);
        var it = Cast(game, "Rescue from the Underworld");
        Assert.Equal((Zone.Exile, Zone.Graveyard), (In(game, it), In(game, live)));
        game.MoveToZone(live, Zone.Hand); game.MoveToZone(live, Zone.Graveyard);
        Next(game, P1); Next(game, P0, Step.Upkeep);
        Assert.Equal("Battlefield,Graveyard", Zones(game, dead, live));
    }

    [Fact]
    public void Rescue_from_the_Underworld_returns_both_that_stayed()
    {
        var game = Start(new Do("Dead"));
        var dead = Put(game, Creature("Dead"), P0, Zone.Graveyard); var live = Put(game, Creature("Live"), P0);
        Cast(game, "Rescue from the Underworld");
        Next(game, P1); Next(game, P0, Step.Upkeep);
        Assert.Equal("Battlefield,Battlefield", Zones(game, dead, live));
    }

    [Fact]
    public void Rescue_from_the_Underworld_forgets_a_target_that_moved()
    {
        var game = Start(new Do("Dead"));
        var dead = Put(game, Creature("Dead"), P0, Zone.Graveyard); var live = Put(game, Creature("Live"), P0);
        Cast(game, "Rescue from the Underworld");
        game.MoveToZone(dead, Zone.Exile); game.MoveToZone(dead, Zone.Graveyard);
        Next(game, P1); Next(game, P0, Step.Upkeep);
        Assert.Equal("Graveyard,Battlefield", Zones(game, dead, live));
    }

    [Fact]
    public void Warp_World_goes_by_who_owns()
    {
        var game = Start();
        var stolen = Put(game, Creature("Stolen"), P1); game.Emit(new ControlChanged(stolen, P0));
        Put(game, "Forest"); Put(game, "Forest");
        foreach (var name in new[] { P0, P1 }) foreach (var card in game.State.Player(name).Library.ToList()) game.MoveToZone(card, Zone.Exile);
        for (var i = 0; i < 3; i++) Top(game, "Jace Beleren");
        Cast(game, "Warp World", each: 8);
        Assert.Equal((P1, Zone.Battlefield), (game.State.Object(stolen).Controller, In(game, stolen)));
        Assert.Equal((0, 5), (On(game, "Jace Beleren"), On(game, "Forest") + Library(game)));
    }

    [Theory]
    [InlineData(2, 5, 0)]
    [InlineData(4, 3, 1)]
    [InlineData(4, 2, 0)]
    public void Great_Unclean_One_compares_after_the_loss(int you, int them, int tokens)
    {
        var game = Start();
        Put(game, "Great Unclean One");
        game.ChangeLife(P0, you - 20, "loss"); game.ChangeLife(P1, them - 20, "loss");
        Begin(game, Step.End);
        Assert.Equal(them == 2 ? 0 : tokens, them == 2 ? 0 : Tokens(game).Count);
        Assert.Equal(them - 2, Life(game, P1));
    }

    [Fact]
    public void Displaced_Dinosaurs_changes_what_is_historic()
    {
        var game = Start();
        Put(game, "Displaced Dinosaurs");
        var (ring, bear, legend) = (Cast(game, "Sol Ring"), Cast(game, Bear), Cast(game, Creature("Legend", 1, 1) with { Supertypes = ["Legendary"] }));
        Assert.Equal(("7/7", "2/2", "7/7", true), (PT(game, ring), PT(game, bear), PT(game, legend), Now(game, legend).Subtypes.Contains("Bear") && Now(game, legend).Subtypes.Contains("Dinosaur")));
        Next(game, P1);
        Assert.Equal("7/7", PT(game, ring));
    }

    [Fact]
    public void Magus_Lucea_Kane_copies_an_ability_with_x()
    {
        var game = Start(new Do("P1", number: 2));
        var (it, banshee) = (Put(game, "Magus Lucea Kane"), Put(game, "Crypt Rats"));
        var sun = Put(game, "Blaze", P0, Zone.Hand);
        Tap(game, it);
        Assert.Equal(2, game.P0().Pool.Colorless);
        game.Emit(new ManaAdded(P0, Color.Black, 2)); game.TapsForManaByHand = [P0];
        game.Take(Abilities(game, banshee)[0], P0); Settle(game);
        Assert.Equal(16, Life(game, P1));
        Assert.Equal(Zone.Hand, In(game, sun));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Seasinger_holds_while_tapped_and_yours(bool untap)
    {
        var game = Start(new Do("Foe"));
        Put(game, "Island"); Put(game, "Island", P1);
        var (it, foe) = (Put(game, "Seasinger"), Put(game, Creature("Foe"), P1));
        Use(game, it);
        Assert.Equal(P0, game.State.Object(foe).Controller);
        if (untap) game.Emit(new Untapped(it)); else game.Emit(new ControlChanged(it, P1));
        Settle(game);
        Assert.Equal(P1, game.State.Object(foe).Controller);
    }

    [Fact]
    public void Gideons_Triumph_takes_what_fought_only()
    {
        var game = Start(new Do("P1"));
        Put(game, "Gideon Jura");
        Next(game, P1);
        var (a, b, idle) = (Put(game, Creature("A"), P1), Put(game, Creature("B"), P1), Put(game, Creature("Idle"), P1));
        Attack(game, a, b);
        Cast(game, "Gideon's Triumph");
        Assert.Equal("Graveyard,Graveyard,Battlefield", Zones(game, a, b, idle));
    }

    [Fact]
    public void Disorienting_Choice_with_none_chosen_finds_none()
    {
        var game = Start(new Do("nobody", few: true));
        Cast(game, "Disorienting Choice");
        Assert.Equal((0, 40), (On(game, "Forest"), Library(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Disorienting_Choice_leaves_it_to_them(bool yes)
    {
        var game = Start(new Do("Relic|Forest"), new Do(yes: yes));
        var relic = Put(game, Thing("Relic", "{1}", "Artifact"), P1);
        Cast(game, "Disorienting Choice");
        Assert.Equal((yes ? Zone.Exile : Zone.Battlefield, yes ? 0 : 1), (In(game, relic), On(game, "Forest")));
    }

    [Fact]
    public void Hellish_Rebuke_holds_those_there_now()
    {
        var game = Start();
        var foe = Put(game, Creature("Foe"), P1);
        Cast(game, "Hellish Rebuke");
        var late = Put(game, Creature("Late"), P1);
        Hit(game, foe, P0, 1); Hit(game, late, P0, 1);
        Assert.Equal((Zone.Graveyard, Zone.Battlefield, 18), (In(game, foe), In(game, late), Life(game, P1)));
    }

    [Fact]
    public void Furygale_Flocking_sends_them_at_the_player()
    {
        var you = new Do(); var game = Start(you);
        Loyal(game, Put(game, "Jace Beleren", P1), 3);
        Cast(game, "Furygale Flocking");
        you.At = "Jace Beleren";
        Offered(game, you);
        Assert.Equal((2, 2), (Tokens(game).Count, Tokens(game).Count(x => x.AttackTarget is null || x.AttackTarget == TargetRef.Of(P1))));
        Assert.All(Tokens(game), x => Assert.True(x.Attacking));
    }

    [Fact]
    public void Bigger_on_the_Inside_serves_the_player_aimed_at()
    {
        var game = Start(new Do("P1", says: "Red"), new Do("P0"));
        var rock = Put(game, Thing("Rock", "{1}", "Artifact"), P0);
        var it = Put(game, "Bigger on the Inside"); game.Emit(new Attached(it, rock)); Settle(game);
        game.Take(Abilities(game, rock)[0], P0); Settle(game);
        Assert.Equal((0, 2), (Pool(game), Pool(game, P1)));
        Top(game, "Lightning Bolt", P1);
        Cast(game, "Fog", P0);
        Assert.Equal(20, Life(game));
        Next(game, P1);
        Cast(game, Thing("Two", "{2}", "Artifact"), P1);
        Assert.Equal(20, Life(game));
    }

    [Theory]
    [InlineData("P0|P1", 2, 1)]
    [InlineData("P1", 0, 1)]
    [InlineData("nobody", 0, 0)]
    public void Kozilek_manifests_for_whom_it_aims_at(string wants, int mine, int theirs)
    {
        var game = Start(new Do(wants, few: true));
        for (var i = 0; i < 3; i++) Put(game, "Island", P0, Zone.Hand);
        Put(game, "Island", P1, Zone.Hand);
        Cast(game, "Kozilek, the Broken Reality");
        int Down(PlayerId who) => game.State.Battlefield.Count(x => x.FaceDown && x.Controller == who);
        Assert.Equal((mine, theirs, 3 - mine + mine + theirs), (Down(P0), Down(P1), Hand(game)));
    }

    [Fact]
    public void Kwain_gives_life_to_who_drew()
    {
        var game = Start(null, new Do(yes: false));
        var it = Put(game, "Kwain, Itinerant Meddler"); var hand = Hand(game);
        Use(game, it);
        Assert.Equal((21, 20, hand + 1), (Life(game), Life(game, P1), Hand(game)));
    }

    [Fact]
    public void Teferis_Realm_phases_out_the_type_for_a_turn()
    {
        var game = Start(null, new Do(says: "creature"));
        Put(game, "Teferi's Realm"); var (bear, rock, foe) = (Put(game, Bear, P0), Put(game, Thing("Rock", "{1}", "Artifact"), P0), Put(game, Creature("Foe"), P1));
        game.CreateToken(new MTGRulesIR.Model.TokenSpec(["Creature"], ["Goblin"], ["Red"], new MTGRulesIR.Model.Fixed(1), new MTGRulesIR.Model.Fixed(1)), P0);
        Next(game, P1, Step.Upkeep);
        Assert.Equal((true, false, true, false), (game.State.Object(bear).PhasedOut, game.State.Object(rock).PhasedOut, game.State.Object(foe).PhasedOut, game.State.Objects.Values.Single(x => x.IsToken).PhasedOut));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Diabolic_Servitude_exiles_the_creature_it_brought(bool moved)
    {
        var game = Start();
        var dead = Put(game, Creature("Dead"), P0, Zone.Graveyard);
        var it = Enter(game, "Diabolic Servitude");
        Assert.Equal(Zone.Battlefield, In(game, dead));
        if (moved) { game.MoveToZone(dead, Zone.Exile); game.MoveToZone(dead, Zone.Battlefield, P0); Settle(game); }
        game.MoveToZone(it, Zone.Graveyard); Settle(game);
        Assert.Equal(moved ? Zone.Battlefield : Zone.Exile, In(game, dead));
    }

    [Fact]
    public void Orzhov_Advokist_holds_who_accepts()
    {
        var game = Start(new Do("Mine", yes: false), new Do("Foe"));
        Put(game, "Orzhov Advokist"); var jace = Put(game, "Jace Beleren"); Loyal(game, jace, 3);
        var foe = Put(game, Creature("Foe"), P1); Put(game, Creature("Mine"), P0);
        Begin(game, Step.Upkeep);
        Assert.Equal(2, Counters(game, foe));
        Next(game, P1);
        Put(game, Creature("Late"), P1);
        Assert.Equal("", Offered(game, new Do()));
    }

    [Fact]
    public void Doubling_Cube_doubles_each_kind()
    {
        var game = Start();
        var it = Put(game, "Doubling Cube");
        game.Emit(new ManaAdded(P0, null, 3)); game.Emit(new ManaAdded(P0, Color.Red, 2)); game.Emit(new ManaAdded(P0, Color.Blue, 1));
        game.TapsForManaByHand = [P0]; game.Emit(new PriorityGiven(P0));
        var action = game.LegalActions(P0).First(x => x is ActivateAbility a && a.Source == it || x is TapForMana t && t.Source == it);
        game.Take(action, P0); Settle(game);
        Assert.Equal(0, Pool(game) % 2);
        Assert.Equal(2 * game.Log.OfType<ManaAdded>().Where(x => x.Player == P0).Take(3).Sum(x => x.Amount) - 6, Pool(game));
    }

    [Theory]
    [InlineData(6, 1)]
    [InlineData(5, 0)]
    public void Ochre_Jelly_splits_by_its_counters(int counters, int copies)
    {
        var game = Start();
        var it = Put(game, "Ochre Jelly"); Count(game, it, "+1/+1", counters == 5 ? 1 : counters);
        Dies(game, it); Begin(game, Step.End);
        Assert.Equal(copies, On(game, "Ochre Jelly"));
        if (copies > 0) Assert.Equal(3, Counters(game, Tokens(game)[0].Id));
    }

    [Fact]
    public void Carth_adds_to_every_loyalty_cost()
    {
        var game = Start(new Do("P1"));
        Put(game, "Carth the Lion"); var jace = Put(game, "Jace Beleren"); Loyal(game, jace, 9);
        game.Take(Abilities(game, jace).First(x => x.Text.Contains("target player draws", StringComparison.OrdinalIgnoreCase)), P0); Settle(game);
        Assert.Equal(9, Counters(game, jace, "loyalty"));
        Loyal(game, jace, 9); Next(game, P1); Next(game, P0);
        Assert.Contains(Abilities(game, jace), x => x.Text.Contains("mills", StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData(4, "Two|Two B", 2)]
    [InlineData(3, "Two|Two B", 1)]
    public void Smelting_Vat_minds_the_total(int value, string wants, int put)
    {
        var game = Start(new Do("Fuel|" + wants));
        var (it, fuel) = (Put(game, "Smelting Vat"), Put(game, Thing("Fuel", $"{{{value}}}", "Artifact"), P0));
        Top(game, Thing("Two", "{2}", "Artifact")); Top(game, Thing("Two B", "{2}", "Artifact")); Top(game, Thing("Walker", "{1}", "Artifact", "Creature"));
        Use(game, it);
        Assert.Equal((Zone.Graveyard, put, 0), (In(game, fuel), On(game, "Two") + On(game, "Two B"), On(game, "Walker")));
    }

    [Fact]
    public void Master_Biomancer_counts_tokens_and_its_power_then()
    {
        var game = Start();
        var it = Put(game, "Master Biomancer"); Count(game, it, "+1/+1", 1);
        game.CreateToken(new MTGRulesIR.Model.TokenSpec(["Creature"], ["Goblin"], ["Red"], new MTGRulesIR.Model.Fixed(1), new MTGRulesIR.Model.Fixed(1)), P0);
        var token = Tokens(game)[0].Id; var foe = Cast(game, Creature("Foe"));
        Assert.Equal(("4/4", true, 3), (PT(game, token), Now(game, token).Subtypes.Contains("Mutant") && Now(game, token).Subtypes.Contains("Goblin"), Counters(game, foe)));
    }

    [Fact]
    public void Laezels_Acrobatics_leaves_tokens()
    {
        var game = Start();
        var bear = Put(game, Bear, P0); Count(game, bear, "+1/+1", 1);
        game.CreateToken(new MTGRulesIR.Model.TokenSpec(["Creature"], ["Goblin"], ["Red"], new MTGRulesIR.Model.Fixed(1), new MTGRulesIR.Model.Fixed(1)), P0);
        Cast(game, "Lae'zel's Acrobatics");
        Assert.Single(Tokens(game));
        Next(game, P1, Step.End);
        Assert.Equal((Zone.Battlefield, 0), (In(game, bear), Counters(game, bear)));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(3, 8)]
    public void Mathemagics_draws_a_power_of_two(int x, int cards)
    {
        var game = Start(new Do("P0", number: x));
        Cast(game, "Mathemagics");
        Assert.Equal(cards, Hand(game));
    }

    [Theory]
    [InlineData(2, 0)]
    [InlineData(1, 1)]
    [InlineData(0, 2)]
    public void Expand_the_Sphere_proliferates_the_shortfall(int lands, int times)
    {
        var game = Start();
        var bear = Put(game, Bear, P0); Count(game, bear, "+1/+1", 1);
        for (var i = 0; i < 6; i++) Top(game, i < lands ? "Island" : "Shock");
        Cast(game, "Expand the Sphere");
        Assert.Equal((lands, 1 + times), (On(game, "Island"), Counters(game, bear)));
    }

    [Fact]
    public void Indominus_Rex_takes_the_keywords_of_what_is_discarded()
    {
        var game = Start();
        Put(game, Creature("A") with { Keywords = ["Flying", "Haste"] }, P0, Zone.Hand); Put(game, Creature("B") with { Keywords = ["Trample", "Haste"] }, P0, Zone.Hand); var keep = Put(game, "Shock", P0, Zone.Hand);
        var it = Cast(game, "Indominus Rex, Alpha");
        Assert.Equal((1, 1, 1, 0), (Counters(game, it, "flying"), Counters(game, it, "trample"), Counters(game, it, "haste"), Counters(game, it, "menace")));
        Assert.Equal(Zone.Hand, In(game, keep));
    }

    [Theory]
    [InlineData(3, true, 1)]
    [InlineData(2, true, 0)]
    public void Frodo_wants_three_life(int gained, bool twice, int cards)
    {
        var game = Start(new Do("Frodo, Adventurous Hobbit"));
        var it = Put(game, "Frodo, Adventurous Hobbit");
        game.ChangeLife(P0, gained, "gain");
        var hand = Hand(game);
        Attack(game, it);
        Assert.Equal(hand, Hand(game));
        if (twice) Attack(game, it);
        Assert.Equal(hand + cards, Hand(game));
    }

    [Fact]
    public void Crafty_Cutpurse_steals_tokens_for_the_turn()
    {
        var game = Start();
        Enter(game, "Crafty Cutpurse");
        var goblin = new MTGRulesIR.Model.TokenSpec(["Creature"], ["Goblin"], ["Red"], new MTGRulesIR.Model.Fixed(1), new MTGRulesIR.Model.Fixed(1));
        game.CreateToken(goblin, P1); Settle(game);
        Assert.Equal((1, 0), (Tokens(game).Count, Tokens(game, P1).Count));
        Next(game, P1); game.CreateToken(goblin, P1);
        Assert.Equal((1, 1), (Tokens(game).Count, Tokens(game, P1).Count));
    }

    [Fact]
    public void Mavindas_leave_is_for_this_turn()
    {
        var game = Start(new Do("Shock"));
        var it = Put(game, "Mavinda, Students' Advocate"); var shock = Put(game, "Shock", P0, Zone.Graveyard);
        Use(game, it);
        Mana(game); Assert.True(May(game, shock));
        Next(game, P1); Mana(game);
        Assert.False(May(game, shock));
    }

    [Fact]
    public void Mob_Verdict_with_two_votes_each_for_the_other()
    {
        var game = Start(new Do("P1"), new Do("P0"));
        var (mine, foe) = (Put(game, Creature("Mine", 2, 5), P0), Put(game, Creature("Foe", 2, 5), P1));
        var hand = Hand(game);
        Cast(game, "Mob Verdict");
        Assert.Equal((18, 20, 2, 0, hand + 1), (Life(game, P1), Life(game), Hurt(game, foe), Hurt(game, mine), Hand(game)));
    }

    [Fact]
    public void Curse_of_Echoes_lets_the_other_copy()
    {
        var game = Start(new Do("P1"), new Do("P0"));
        var it = Put(game, "Curse of Echoes"); game.MoveToZone(it, Zone.Hand); game.MoveToZone(it, Zone.Battlefield, P0, attachToPlayer: P1);
        Cast(game, "Lightning Bolt", P1);
        Assert.Equal((17, 17), (Life(game), Life(game, P1)));
        Cast(game, "Lightning Bolt");
        Assert.Equal((17, 14), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 1)]
    public void The_Masamune_doubles_only_its_bearers_triggers(bool own, int drains)
    {
        var game = Start(new Do("P1"));
        var (sword, artist, other) = (Put(game, "The Masamune"), Put(game, "Blood Artist"), Put(game, Bear, P0));
        game.Emit(new Attached(sword, own ? artist : other)); Settle(game);
        Dies(game, Put(game, Creature("Foe"), P1));
        Assert.Equal(20 + drains, Life(game));
    }

    [Fact]
    public void Kasminas_abilities_go_to_your_other_walkers()
    {
        var game = Start(new Do("P0"));
        Put(game, "Kasmina, Enigma Sage"); var (jace, theirs) = (Put(game, "Jace Beleren"), Put(game, "Jace Beleren", P1));
        Loyal(game, jace, 3); Loyal(game, theirs, 3);
        var mine = Abilities(game, jace).Count;
        Assert.Contains(Abilities(game, jace), x => x.Text.Contains("scry", StringComparison.OrdinalIgnoreCase));
        Next(game, P1);
        Assert.DoesNotContain(Abilities(game, theirs, P1), x => x.Text.Contains("scry", StringComparison.OrdinalIgnoreCase));
        Assert.True(mine > 2);
    }

    [Fact]
    public void Kasminas_minus_shares_a_colour_with_the_walker_that_paid()
    {
        var game = Start(new Do("Red Card|Blue Card"));
        Put(game, "Kasmina, Enigma Sage"); var jace = Put(game, "Jace Beleren");
        Top(game, Spell("Red Card", "{R}")); Top(game, Spell("Blue Card", "{1}{U}"));
        Walk(game, jace, "search your library", 9);
        Assert.Equal((1, 0), (game.Log.OfType<SpellCast>().Count(x => x.Item.Description?.Contains("Blue Card") == true || game.State.Object(x.Item.Spell ?? default)?.Card.Name == "Blue Card"), game.Log.OfType<SpellCast>().Count(x => game.State.Object(x.Item.Spell ?? default)?.Card.Name == "Red Card")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Quintorius_puts_the_spell_beneath_and_only_now(bool now)
    {
        var game = Start(new Do("Shock|P1"));
        var it = Put(game, "Quintorius, Loremaster"); var shock = Put(game, "Shock", P0, Zone.Graveyard);
        Begin(game, Step.End);
        Assert.Equal((Zone.Exile, 1), (In(game, shock), Tokens(game).Count));
        Use(game, it);
        game.Emit(new PoolEmptied(P0));
        if (!now) { Next(game, P1); Assert.False(May(game, shock)); return; }
        Play(game, shock);
        Assert.Equal((18, Zone.Library, shock), (Life(game, P1), In(game, shock), game.P0().Library[^1]));
    }

    [Fact]
    public void Maralens_cards_last_the_turn()
    {
        var game = Start();
        Top(game, Creature("Small", cost: "{U}"), P1);
        Enter(game, "Maralen, Fae Ascendant");
        var small = game.State.Objects.Values.Single(x => x.Card.Name == "Small").Id;
        Assert.Equal((Zone.Exile, true), (In(game, small), May(game, small)));
        Next(game, P1); Next(game, P0);
        Assert.False(May(game, small));
    }

    [Theory]
    [InlineData(3, "1/2")]
    [InlineData(0, "0/0")]
    public void Aspect_of_Wolf_halves_your_forests(int forests, string gain)
    {
        var game = Start();
        var (bear, it) = (Put(game, Creature("Foe", 4, 4), P1), Put(game, "Aspect of Wolf")); game.Emit(new Attached(it, bear));
        for (var i = 0; i < forests; i++) Put(game, "Forest");
        for (var i = 0; i < 4; i++) Put(game, "Forest", P1);
        Assert.Equal(gain == "1/2" ? "5/6" : "4/4", PT(game, bear));
    }

    [Fact]
    public void Rejoin_the_Fight_lets_the_opponent_choose()
    {
        var game = Start(new Do("Good"), new Do("Bad"));
        var (good, bad) = (Put(game, Creature("Good"), P0, Zone.Graveyard), Put(game, Creature("Bad"), P0, Zone.Graveyard));
        Cast(game, "Rejoin the Fight");
        Assert.Equal("Graveyard,Battlefield", Zones(game, good, bad));
    }

    [Theory]
    [InlineData(7)]
    [InlineData(5)]
    public void Omarthis_manifests_for_every_counter(int counters)
    {
        var game = Start();
        var it = Put(game, "Omarthis, Ghostfire Initiate"); Count(game, it, "+1/+1", counters - 2); Count(game, it, "charge", 2);
        Dies(game, it);
        Assert.Equal(counters, game.State.Battlefield.Count(x => x.FaceDown));
    }

    [Fact]
    public void Exchange_of_Words_undone_when_it_leaves()
    {
        var game = Start(new Do("Serra Angel|Grizzly Bears"));
        var (angel, bear) = (Put(game, "Serra Angel", P1), Put(game, "Grizzly Bears"));
        var it = Enter(game, "Exchange of Words");
        Assert.Equal((false, true), (Has(game, angel, "Flying"), Has(game, bear, "Flying")));
        Dies(game, it);
        Assert.Equal((true, false), (Has(game, angel, "Flying"), Has(game, bear, "Flying")));
    }

    [Fact]
    public void Triskaidekaphobia_ends_both_at_thirteen()
    {
        var game = Start(new Do(says: "gain"));
        Put(game, "Triskaidekaphobia");
        game.ChangeLife(P0, -7, "loss"); game.ChangeLife(P1, -7, "loss");
        Begin(game, Step.Upkeep);
        Assert.Equal((true, true), (game.P0().Lost, game.P1().Lost));
    }

    [Theory]
    [InlineData(2, true)]
    [InlineData(1, false)]
    public void Pucas_Covenant_reaches_as_far_as_the_counters(int counters, bool back)
    {
        var game = Start();
        Put(game, "Puca's Covenant");
        var (dead, other) = (Put(game, Creature("Old", cost: "{1}{B}"), P0, Zone.Graveyard), Put(game, Creature("Later", cost: "{B}"), P0));
        var it = Put(game, Creature("It", cost: "{B}"), P0); Count(game, it, "charge", counters);
        Dies(game, it);
        Assert.Equal(back ? Zone.Hand : Zone.Graveyard, In(game, dead));
        Assert.Equal(Zone.Graveyard, In(game, it));
        if (!back) return;
        Count(game, other, "charge", 3); Dies(game, other);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Fourth_Doctor_plays_one_historic_card_a_turn()
    {
        var game = Start();
        Put(game, "The Fourth Doctor");
        var second = Top(game, "Mind Stone"); var land = Top(game, "Darksteel Citadel");
        Play(game, land);
        Assert.Single(Tokens(game));
        Mana(game);
        Assert.False(May(game, second));
        Next(game, P1); Next(game, P0); Mana(game);
        Assert.True(May(game, second));
        Top(game, Bear); Assert.False(May(game, game.P0().Library[0]));
    }

    [Fact]
    public void Lazav_follows_cards_from_anywhere_but_not_tokens()
    {
        var game = Start();
        var it = Put(game, "Lazav, Dimir Mastermind");
        game.CreateToken(new MTGRulesIR.Model.TokenSpec(["Creature"], ["Goblin"], ["Red"], new MTGRulesIR.Model.Fixed(1), new MTGRulesIR.Model.Fixed(1)), P1);
        Dies(game, Tokens(game, P1)[0].Id);
        Assert.Equal("3/3", PT(game, it));
        game.MoveToZone(Put(game, "Serra Angel", P1, Zone.Hand), Zone.Graveyard); Settle(game);
        Assert.Equal(("4/4", true, true), (PT(game, it), Has(game, it, "Hexproof"), Has(game, it, "Flying")));
    }

    [Fact]
    public void Hurkyl_takes_one_for_each_type()
    {
        var game = Start(new Do("P1", picks: "Divination|Shock|Mind Stone"));
        Put(game, "Hurkyl, Master Wizard");
        Cast(game, "Opt"); Cast(game, Thing("Rock", "{1}", "Artifact")); Cast(game, Creature("Fish"));
        var ids = new[] { Top(game, "Shock"), Top(game, "Shock"), Top(game, "Mind Stone"), Top(game, "Divination"), Top(game, Creature("Extra")) };
        Begin(game, Step.End);
        Assert.Equal(1, ids.Take(2).Count(x => In(game, x) == Zone.Hand));
        Assert.Equal("Hand,Library,Library", Zones(game, ids[2], ids[3], ids[4]));
    }

    [Fact]
    public void Valiant_Changeling_is_cheaper_by_at_most_five()
    {
        var game = Start();
        Put(game, Creature("Shape") with { Keywords = ["Changeling"] }, P0);
        var it = Put(game, "Valiant Changeling", P0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.White, 1)); Assert.False(May(game, it));
        game.Emit(new ManaAdded(P0, Color.White, 1)); Assert.True(May(game, it));
    }

    [Fact]
    public void The_Tale_of_Tamiyos_copies_are_paid_for()
    {
        var game = Start(new Do("Shock|Divination|P1"));
        var it = Put(game, "The Tale of Tamiyo"); Settle(game);
        var (shock, div, bear) = (Put(game, "Shock", P0, Zone.Graveyard), Put(game, "Divination", P0, Zone.Graveyard), Put(game, Bear, P0, Zone.Graveyard));
        game.Emit(new ManaAdded(P0, Color.Red, 1));
        game.Emit(new CountersChanged(it, "lore", 4 - Counters(game, it, "lore"))); Settle(game);
        Assert.Equal("Exile,Exile,Graveyard", Zones(game, shock, div, bear));
        Assert.Equal((18, 0), (Life(game, P1), Pool(game)));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Faramir_watches_the_next_turn(bool attacks, bool walker)
    {
        var game = Start();
        Put(game, "Faramir, Prince of Ithilien"); var jace = Put(game, "Jace Beleren"); Loyal(game, jace, 3);
        var foe = Put(game, Creature("Foe"), P1);
        Attack(game, Put(game, Bear, P0));
        Begin(game, Step.End);
        var hand = Hand(game);
        Next(game, P1);
        if (attacks)
        {
            game.Emit(new StepBegan(Step.DeclareAttackers, P1));
            game.Emit(new AttackersDeclared(P1, [foe], new[] { foe }.ToImmutableDictionary(x => x, _ => walker ? TargetRef.Of(jace) : TargetRef.Of(P0)))); Settle(game);
        }
        Begin(game, Step.End, P1);
        Assert.Equal(attacks && !walker ? (hand, 3) : (hand + 1, 0), (Hand(game), Tokens(game).Count));
    }

    [Fact]
    public void Chiss_Goria_gives_affinity_to_one()
    {
        var game = Start();
        var it = Put(game, "Chiss-Goria, Forge Tyrant");
        for (var i = 0; i < 3; i++) Put(game, Thing("Rock " + i, "{1}", "Artifact"), P0);
        var (big, two, bear) = (Top(game, Thing("Big", "{3}", "Artifact")), Top(game, Thing("Two", "{0}", "Artifact")), Top(game, Bear));
        Attack(game, it); Begin(game, Step.Main2);
        Assert.Equal((true, true), (May(game, big), May(game, two)));
        Play(game, big);
        Mana(game);
        Assert.Equal((Zone.Battlefield, false, false), (In(game, big), May(game, two), May(game, bear)));
    }

    [Fact]
    public void Arvinox_casts_permanents_with_any_mana()
    {
        var game = Start();
        Put(game, "Arvinox, the Mind Flail");
        foreach (var card in new[] { Creature("Fish", cost: "{U}{U}"), Named("Shock") })
        {
            var id = Put(game, card, P1, Zone.Library);
            game.Emit(new LibraryShuffled(P1, [.. game.P1().Library.Remove(id), id]));
            Begin(game, Step.End);
            Assert.Equal((Zone.Exile, true), (In(game, id), game.State.Object(id).FaceDown));
        }
        Next(game, P1); Next(game, P0);
        game.Emit(new ManaAdded(P0, Color.Black, 4));
        Assert.Equal((true, false), (May(game, game.State.Objects.Values.Single(x => x.Card.Name == "Fish").Id), May(game, game.State.Objects.Values.Single(x => x.Card.Name == "Shock").Id)));
    }

    [Fact]
    public void Goldberry_takes_a_kind_she_lacks()
    {
        var game = Start(new Do("Rock"));
        var (it, rock) = (Put(game, "Goldberry, River-Daughter"), Put(game, Thing("Rock", "{1}", "Artifact"), P0));
        Count(game, it, "charge", 1); Count(game, rock, "charge", 2); Count(game, rock, "oil", 2); Count(game, rock, "time", 1);
        game.Take(Abilities(game, it).First(x => x.Text.Contains("another target permanent you control onto", StringComparison.OrdinalIgnoreCase)), P0); Settle(game);
        Assert.Equal((1, 1, 1, 2, 1, 0), (Counters(game, it, "charge"), Counters(game, it, "oil"), Counters(game, it, "time"), Counters(game, rock, "charge"), Counters(game, rock, "oil"), Counters(game, rock, "time")));
    }

    [Fact]
    public void Glittering_Lynx_likewise_loses_only_its_guard()
    {
        var game = Start();
        var it = Put(game, "Glittering Lynx"); var foe = Put(game, Creature("Foe"), P1);
        Use(game, it); Mana(game);
        Assert.NotEmpty(Abilities(game, it));
        Next(game, P1);
        Hit(game, foe, it, 1);
        Assert.Equal(0, Hurt(game, it));
    }

    [Fact]
    public void Chainers_leave_waits_for_the_card()
    {
        var game = Start();
        var it = Put(game, "Chainer, Nightmare Adept"); Put(game, "Forest", P0, Zone.Hand);
        var (a, b) = (Put(game, Creature("A"), P0, Zone.Graveyard), Put(game, Creature("B"), P0, Zone.Graveyard));
        Use(game, it); Mana(game);
        Assert.Equal((true, true), (May(game, a), May(game, b)));
        Play(game, a); Mana(game);
        Assert.False(May(game, b));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Shifting_Loyalties_does_nothing_once_they_share_no_type(bool apart)
    {
        var game = Start(new Do("Mine|Foe"));
        var (mine, foe) = (Put(game, Thing("Mine", "{1}", "Artifact"), P0), Put(game, Thing("Foe", "{1}", "Artifact"), P1));
        Cast(game, "Shifting Loyalties", settle: false);
        if (apart) game.Emit(new TemporaryEffectAdded(new TemporaryEffect(foe, 0, 0, [], 1, TypeChange: new TypeChange(["Enchantment"]))));
        Settle(game);
        Assert.Equal(apart ? (P0, P1) : (P1, P0), (game.State.Object(mine).Controller, game.State.Object(foe).Controller));
    }

    [Fact]
    public void Ertais_Meddling_lets_a_creature_spell_come_late()
    {
        var game = Start(new Do("Beast", number: 1), new Do());
        Next(game, P1);
        var spell = Cast(game, Creature("Beast"), P1, settle: false);
        Cast(game, "Ertai's Meddling", each: 1);
        Next(game, P0); Next(game, P1, Step.Upkeep);
        Assert.Equal((Zone.Battlefield, P1), (In(game, spell), game.State.Object(spell).Controller));
    }

    [Theory]
    [InlineData("Solitude")]
    [InlineData("Brightmare")]
    [InlineData("Captain Marvel, Shooting Star")]
    public void With_none_chosen_nobody_gains_the_life(string name)
    {
        var game = Start(new Do("nobody", few: true));
        Put(game, Creature("Foe", 5, 5), P1);
        Enter(game, name);
        Assert.Equal((20, 20), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Havoc_Eater_with_none_goaded_stays_small()
    {
        var game = Start(new Do("nobody", few: true));
        Put(game, Creature("Foe", 5, 5), P1);
        Assert.Equal(0, Counters(game, Enter(game, "Havoc Eater")));
    }

    [Fact]
    public void Dack_gives_the_opponent_a_goaded_creature()
    {
        var game = Start();
        var beast = Top(game, Creature("Beast"));
        Enter(game, "Dack Fayden, Helping Hand");
        Assert.Equal((Zone.Battlefield, P1), (In(game, beast), game.State.Object(beast).Controller));
        Next(game, P1); game.Emit(new SummoningSicknessCleared(P1));
        Assert.Contains("Beast", Declared(game));
    }

    [Fact]
    public void River_Song_draws_from_beneath_for_you_alone()
    {
        var game = Start();
        var it = Put(game, "River Song"); var (last, theirs) = (game.P0().Library[^1], game.P1().Library[0]);
        game.Draw(P0, 1); game.Draw(P1, 1);
        Assert.Equal("Hand,Hand", Zones(game, last, theirs));
        Cast(game, "Opt", P1);
        Assert.Equal((3, 17), (Now(game, it).Power, Life(game, P1)));
    }

    [Fact]
    public void Danse_Macabre_returns_what_died_and_no_more()
    {
        var game = Start(new Do("Foe|Mine"), new Do());
        var foe = Put(game, Creature("Foe", 3, 3), P1); var old = Put(game, Creature("Old"), P1, Zone.Graveyard);
        Cast(game, "Danse Macabre");
        Assert.Equal((Zone.Battlefield, P0, Zone.Graveyard), (In(game, foe), game.State.Object(foe).Controller, In(game, old)));
    }

    [Theory]
    [InlineData(1, 0, 19, 20, Zone.Graveyard)]
    [InlineData(1, 3, 20, 17, Zone.Battlefield)]
    public void Mages_Contest_costs_the_high_bidder(int you, int them, int life, int theirs, Zone beast)
    {
        var game = Start(new Do("Beast", number: you, yes: false), new Do(number: them, yes: them > 0));
        Next(game, P1);
        var spell = Cast(game, Creature("Beast"), P1, settle: false);
        Cast(game, "Mages' Contest");
        Assert.Equal((life, beast), (Life(game), In(game, spell)));
        Assert.True(them == 0 ? Life(game, P1) == theirs : Life(game, P1) < 20);
    }

    [Fact]
    public void Capricious_Hellraiser_copies_a_noncreature_card()
    {
        var game = Start(new Do("Lightning Bolt|P1"));
        var all = new[] { Put(game, "Lightning Bolt", P0, Zone.Graveyard), Put(game, Bear, P0, Zone.Graveyard), Put(game, "Forest", P0, Zone.Graveyard) };
        Enter(game, "Capricious Hellraiser");
        Assert.Equal(("Exile,Exile,Exile", 17), (Zones(game, all), Life(game, P1)));
    }

    [Fact]
    public void Onakke_Oathkeeper_taxes_each_attacker_on_a_walker()
    {
        var you = new Do(at: "Jace Beleren"); var game = Start(null, you);
        Put(game, "Onakke Oathkeeper"); Loyal(game, Put(game, "Jace Beleren"), 5);
        Next(game, P1);
        var (a, b) = (Put(game, Creature("A"), P1), Put(game, Creature("B"), P1)); Put(game, "Plains", P1);
        Offered(game, you);
        Assert.True(new[] { a, b }.Count(x => game.State.Object(x).Attacking) <= 1);
        you.At = "P0";
        foreach (var x in new[] { a, b }) { game.Emit(new RemovedFromCombat(x)); game.Emit(new Untapped(x)); }
        Offered(game, you);
        Assert.Equal(2, new[] { a, b }.Count(x => game.State.Object(x).Attacking));
    }

    [Fact]
    public void Curator_discovers_again_once_a_turn()
    {
        var game = Start();
        Put(game, "Curator of Sun's Creation");
        for (var i = 0; i < 4; i++) Top(game, Creature("Cub", cost: "{G}"));
        Cast(game, "Geological Appraiser");
        Assert.Equal(2, On(game, "Cub"));
    }

    [Fact]
    public void Bloatfly_Swarm_loses_counters_when_nothing_is_prevented()
    {
        var game = Start();
        Put(game, "Everlasting Torment"); var it = Put(game, "Bloatfly Swarm"); Settle(game);
        Hit(game, Put(game, Bear, P1), it, 2);
        // (Two removed, and two more go with the -1/-1 counters of the wither.)
        Assert.Equal((1, 0, 2, 2), (Counters(game, it), Counters(game, it, "-1/-1"), game.P0().CountersOf("rad"), game.P1().CountersOf("rad")));
    }

    [Theory]
    [InlineData("Polukranos, Unchained", 4)]
    [InlineData("Undergrowth Champion", 5)]
    [InlineData("Stormwild Capridor", 6)]
    public void What_a_prevention_does_besides_is_done_though_the_damage_is_dealt(string name, int left)
    {
        var game = Start();
        Put(game, "Leyline of Punishment", P1); var it = Put(game, name);
        Count(game, it, "+1/+1", 6 - Counters(game, it));
        Hit(game, Put(game, Bear, P1), it, 2);
        Assert.Equal((2, left), (Hurt(game, it), Counters(game, it)));
    }

    [Fact]
    public void Symbiote_Spider_Man_hands_on_its_other_ability()
    {
        var game = Start();
        var it = Put(game, "Symbiote Spider-Man", P0, Zone.Graveyard); var bear = Put(game, Bear, P0);
        Use(game, it);
        Assert.Equal((Zone.Exile, 1), (In(game, it), Counters(game, bear)));
        var hand = Hand(game);
        Hit(game, bear, P1, 3);
        Assert.Equal(hand + 1, Hand(game));
        Next(game, P1); Next(game, P0); hand = Hand(game);
        Hit(game, bear, P1, 3);
        Assert.Equal(hand + 1, Hand(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Gatewatch_Beacon_moves_one_if_you_wish(bool yes)
    {
        var game = Start(new Do(yes: yes));
        var it = Enter(game, "Gatewatch Beacon");
        var jace = Enter(game, "Jace Beleren");
        Assert.Equal(yes ? (2, 4) : (3, 3), (Counters(game, it, "loyalty"), Counters(game, jace, "loyalty")));
    }

    [Fact]
    public void Withering_Wisps_counts_snow_swamps_as_it_is_used()
    {
        var game = Start();
        var it = Put(game, "Withering Wisps"); Put(game, "Swamp"); Mana(game);
        Assert.Empty(Abilities(game, it));
        Put(game, Cards.Basic("Swamp") with { Supertypes = ["Basic", "Snow"] }, P0);
        Use(game, it); Mana(game);
        Assert.Equal((19, 0), (Life(game), Abilities(game, it).Count));
    }

    [Fact]
    public void Confusion_in_the_Ranks_lets_the_one_who_enters_choose()
    {
        var game = Start(new Do("Wrong"), new Do("Mine"));
        Put(game, "Confusion in the Ranks"); Settle(game);
        var mine = Put(game, Creature("Mine"), P0); var wrong = Put(game, Thing("Rock", "{1}", "Artifact"), P0);
        Settle(game);
        game.Emit(new StepBegan(Step.Main1, P0));
        var foe = Put(game, Creature("Foe"), P1); Settle(game);
        Assert.Equal((P1, P0, P0), (game.State.Object(mine).Controller, game.State.Object(foe).Controller, game.State.Object(wrong).Controller));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 0)]
    public void Ghostly_Dancers_returns_an_enchantment_if_there_is_one(int cards, int tokens)
    {
        var game = Start();
        for (var i = 0; i < cards; i++) Put(game, "Flight", P0, Zone.Graveyard);
        var hand = Hand(game);
        Enter(game, "Ghostly Dancers");
        Assert.Equal((hand + cards, tokens), (Hand(game), Tokens(game).Count));
    }

    [Theory]
    [InlineData(5, 3)]
    [InlineData(0, 0)]
    public void Vault_21_pays_for_equal_values(int shown, int treasures)
    {
        var game = Start(new Do("none", few: shown == 0));
        var it = Put(game, "Vault 21: House Gambit");
        game.Emit(new CountersChanged(it, "lore", 2 - Counters(game, it, "lore"))); Settle(game);
        foreach (var held in game.P0().Hand.ToList()) game.MoveToZone(held, Zone.Library);
        foreach (var cost in new[] { "{1}", "{1}", "{1}", "{4}" }) Put(game, Thing("Card " + cost, cost, "Artifact"), P0, Zone.Hand);
        game.Emit(new CountersChanged(it, "lore", 1)); Settle(game);
        Assert.InRange(Tokens(game).Count, shown == 0 ? 0 : treasures, treasures);
    }

    [Fact]
    public void Blade_of_Shared_Souls_ends_with_the_attachment()
    {
        var game = Start(new Do("Serra Angel"));
        var (blade, bear, angel) = (Put(game, "Blade of Shared Souls"), Put(game, "Grizzly Bears"), Put(game, "Serra Angel"));
        Settle(game);
        game.Emit(new Attached(blade, bear)); Settle(game);
        Assert.Equal("4/4", PT(game, bear));
        game.Emit(new Attached(blade, angel)); Settle(game);
        Assert.Equal("2/2", PT(game, bear));
    }
}
