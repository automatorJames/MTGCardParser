using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Plays of cards whose line is written by hand, those of the much-played cards that some test names (the fifth parcel of them), in what those tests leave out. What must happen is taken from the card and the rules.</summary>
public sealed class HandWrittenLinesTests8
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

    [Fact(Skip = "fault: unequal targets still destroyed")]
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

    [Theory(Skip = "fault: cast anew by its owner")]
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

    [Fact(Skip = "fault: cast anew by its owner")]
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

    [Fact(Skip = "fault: one damage at a time")]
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

    [Fact(Skip = "fault: no mana cost is paid as nothing")]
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

    [Fact(Skip = "fault: players' other counters stay")]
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
    [InlineData(Zone.Hand, false, Skip = "fault: Haakon cast from the hand")]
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
}
