using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Coverage unit 47: both players chosen, every land type, new targets for all that waits, and what leaves with the one that brought it.</summary>
public sealed class CoverageUnitFortySevenTests
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    /// <summary>Takes the most of everything offered and says yes (or no), attacking with all it can.</summary>
    sealed class Eager(bool yes = true, int option = 0, bool face = false) : IDecisionMaker
    {
        readonly PassiveAgent _rest = new();

        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            // Theirs first, creatures before players.
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.OrderBy(x => face && x.IsPlayer && x.Player != targets.Player ? -1 : x.IsObject && state.Object(x.Object.Value).Controller != targets.Player ? 0 : x.IsPlayer ? 2 : 1).Take(targets.Max)),
            YesNo => new DecisionResponse(Yes: yes),
            ChooseNumber number => new DecisionResponse(Number: number.Max),
            ChooseOne one => DecisionResponse.Choose(Math.Min(option, one.Options.Count - 1)),
            ChooseAttackers attackers => DecisionResponse.Of(attackers.Candidates),
            _ => _rest.Decide(state, decision),
        };
    }

    /// <summary>Picks what has the name given whenever it can, and pays or not as told.</summary>
    sealed class Fed(string name, bool yes = true) : IDecisionMaker
    {
        readonly Eager _else = new(yes);

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseTargets targets && targets.Candidates.Where(x => x.IsObject && state.Object(x.Object.Value)?.Card.Name == name).ToList() is { Count: > 0 } named
                ? DecisionResponse.Of(named.Take(1)) : _else.Decide(state, decision);
    }

    static readonly CardDefinition Bear = Cards.Vanilla("Test Bear", "{1}{G}", 2, 2, "Bear");

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Start(IDecisionMaker first = null, IDecisionMaker second = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 40)), Cards.DeckOf("B", (Cards.Basic("Plains"), 40)), first ?? new Eager(), second ?? new Eager(), 0);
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

    static ObjectId Enter(Game game, string name)
    {
        var id = Put(game, Cards.Named(name), P0);
        Settle(game);
        return id;
    }

    static void Mana(Game game, params (Color Color, int Count)[] mana)
    {
        foreach (var (color, count) in mana)
            game.Emit(new ManaAdded(P0, color, count));
    }

    /// <summary>Activates the source's ability numbered <paramref name="nth"/> among those legal now, the mana already in the pool.</summary>
    static void Activate(Game game, ObjectId source, int nth = 0, PlayerId? by = null)
    {
        var player = by ?? P0;
        game.Emit(new PriorityGiven(player));
        game.Take(game.LegalActions(player).OfType<ActivateAbility>().Where(x => x.Source == source).ElementAt(nth), player);
        Settle(game);
    }

    static void To(Game game, Step step, PlayerId player)
    {
        game.Emit(new StepBegan(step, player));
        Settle(game);
    }

    static int Power(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id)).Power;

    static CardDefinition Creature(string name, int power, int toughness, string type = "Bear") => Cards.Vanilla(name, "{1}{G}", power, toughness, type);

    static void Attack(Game game, params ObjectId[] attackers)
    {
        var player = game.State.Object(attackers[0]).Controller;
        var other = player == P0 ? P1 : P0;
        foreach (var attacker in attackers)
            game.Emit(new Tapped(attacker));
        game.Emit(new AttackersDeclared(player, [.. attackers], attackers.ToImmutableDictionary(x => x, _ => TargetRef.Of(other))));
        Settle(game);
    }

    static void Hit(Game game, ObjectId source, PlayerId player, int amount, bool combat = true)
    {
        game.DealDamage(source, TargetRef.Of(player), amount, combat);
        Settle(game);
    }

    static void Cast(Game game, ObjectId card, PlayerId? by = null)
    {
        var player = by ?? P0;
        game.Emit(new PriorityGiven(player));
        game.Take(game.LegalActions(player).OfType<CastSpell>().First(x => x.Card == card), player);
        Settle(game);
    }

    static int Counters(Game game, ObjectId id, string kind = "+1/+1") => game.State.Object(id).CountersOf(kind);

    static bool Has(Game game, ObjectId id, string keyword) => Characteristics.Of(game.State, game.State.Object(id)).Keywords.Contains(keyword);

    static CardDefinition Bolt => Cards.Named("Lightning Bolt");

    static int Cost(Game game, ObjectId card) => game.CostToCast(game.State.Object(card), P0, game.State.Object(card).Card.ManaCost, null).ManaValue;

    static void Spell(Game game, string name, params (Color, int)[] mana)
    {
        var card = Put(game, Cards.Named(name), P0, Zone.Hand);
        Mana(game, mana);
        Cast(game, card);
    }

    static void Turn(Game game, ObjectId planeswalker, string change)
    {
        game.Emit(new CountersChanged(planeswalker, "loyalty", 9));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == planeswalker && x.Text.Contains(change)), P0);
        Settle(game);
    }

    static ObjectId OnLibrary(Game game, string name, PlayerId of)
    {
        var id = Put(game, Cards.Named(name), of, Zone.Library);
        game.Emit(new LibraryShuffled(of, game.State.Player(of).Library.Remove(id).Insert(0, id)));
        return id;
    }

    static void Play(Game game, ObjectId card)
    {
        Mana(game, (Color.Red, 5), (Color.Green, 5));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).First(x => x is CastSpell cast && cast.Card == card || x is PlayLand land && land.Card == card), P0);
        Settle(game);
    }

    static void Begin(Game game, Step step, PlayerId? whose = null)
    {
        game.Emit(new StepBegan(step, whose ?? P0));
        Settle(game);
    }

    static void EmptyHand(Game game, PlayerId of)
    {
        foreach (var held in game.State.Player(of).Hand.ToList())
            game.Emit(new ZoneMoved(held, Zone.Hand, Zone.Library, of));
    }

    static void Use(Game game, ObjectId source, params (Color, int)[] mana)
    {
        Mana(game, mana);
        game.Emit(new PriorityGiven(P0));
        Activate(game, source);
    }

    static Characteristics Now(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id));

    static Zone In(Game game, ObjectId id) => game.State.Object(id).Zone;

    static CardDefinition Rock(string name, int value, params string[] types) => Cards.Vanilla(name, $"{{{value}}}", 1, 1) with { Types = [.. types], Subtypes = [] };

    /// <summary>A creature of player zero's hits player one for its power, as combat damage.</summary>
    static ObjectId Hit(Game game, string name)
    {
        var id = Put(game, Cards.Named(name), P0);
        game.Emit(new SummoningSicknessCleared(P0));
        game.DealDamage(id, TargetRef.Of(P1), Characteristics.Of(game.State, game.State.Object(id)).Power, true);
        Settle(game);
        return id;
    }

    static List<GameObject> Tokens(Game game, int player) => game.BattlefieldOf(player).Where(x => x.IsToken).ToList();

    const System.Reflection.BindingFlags Hidden = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static;

    /// <summary>Whether the declare blockers step would offer the block.</summary>
    static bool CanBlock(Game game, ObjectId attacker, ObjectId by)
    {
        var (a, b) = (game.State.Object(attacker), game.State.Object(by));
        var (theirs, its) = (Characteristics.Of(game.State, a), Characteristics.Of(game.State, b));
        return (bool)typeof(Game).GetMethod("CanBlock", Hidden).Invoke(null, [its, theirs, b, a])
            && (bool)typeof(Game).GetMethod("RulesAllowBlock", Hidden).Invoke(game, [its, b, theirs, a]);
    }

    /// <summary>The creature attacks player one, and what that sets off resolves.</summary>
    static ObjectId Attack(Game game, string name)
    {
        var id = Put(game, Cards.Named(name), P0);
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [id], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(id, TargetRef.Of(P1))));
        Settle(game);
        return id;
    }

    static void OnTop(Game game, PlayerId player, params ObjectId[] cards) =>
        game.Emit(new LibraryShuffled(player, game.State.Player(player).Library.RemoveRange(cards).InsertRange(0, cards)));

    static Characteristics Traits(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id));

    static bool Playable(Game game, ObjectId card)
    {
        Mana(game, (Color.Red, 5), (Color.Green, 5));
        game.Emit(new PriorityGiven(P0));
        return game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card);
    }

    static ObjectId[] Deck(Game game, PlayerId player, params string[] names)
    {
        var ids = names.Select(x => Put(game, x is "Forest" or "Mountain" ? Cards.Basic(x) : Cards.Named(x), player, Zone.Library)).ToArray();
        OnTop(game, player, ids);
        return ids;
    }

    static bool Is(Game game, ObjectId id, string type) => Traits(game, id) is var traits && (traits.Types.Contains(type) || traits.Subtypes.Contains(type));

    static Game Seeded(int seed, IDecisionMaker first = null)
    {
        var game = Game.Start([Cards.DeckOf("A", (Cards.Basic("Forest"), 40)), Cards.DeckOf("B", (Cards.Basic("Plains"), 40))], [first ?? new Eager(), new Eager()], seed: seed, handSize: 0, shuffle: false);
        game.Emit(new TurnBegan(1, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static List<ActivateAbility> Uses(Game game, ObjectId source)
    {
        game.Emit(new PriorityGiven(P0));
        return game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == source).ToList();
    }

    static void Link(Game game, ObjectId source, ObjectId card) => game.Emit(new ExiledWith(new ExileLink(source, game.State.Object(source).ZoneChangeCount, card, game.State.Object(card).ZoneChangeCount)));

    static int Hand(Game game) => game.State.Player(P0).Hand.Count;

    static bool CanCast(Game game, ObjectId card)
    {
        game.Emit(new PriorityGiven(P0));
        return game.LegalActions(P0).Any(x => x is CastSpell cast && cast.Card == card);
    }

    static ObjectId Wear(Game game, string name, PlayerId owner, ObjectId host)
    {
        var id = Put(game, Cards.Named(name), owner);
        game.Emit(new Attached(id, host));
        return id;
    }

    static ObjectId Marked(Game game, CardDefinition card, PlayerId owner, string counter)
    {
        var id = Put(game, card, owner, Zone.Exile);
        game.Emit(new CountersChanged(id, counter, 1));
        return id;
    }

    static CardDefinition Named(string name) => Cards.Named(name);

    static int On(Game game, PlayerId player, Func<GameObject, bool> which) => game.State.Battlefield.Count(x => x.Controller == player && which(x));

    static int Life(Game game, PlayerId player) => game.State.Player(player).Life;

    static IEnumerable<CastSpell> Casts(Game game, ObjectId card)
    {
        game.Emit(new PriorityGiven(P0));
        return game.LegalActions(P0).OfType<CastSpell>().Where(x => x.Card == card);
    }

    static ObjectId Top(Game game, CardDefinition card, PlayerId of)
    {
        var id = Put(game, card, of, Zone.Library);
        game.Emit(new LibraryShuffled(of, game.State.Player(of).Library.Remove(id).Insert(0, id)));
        return id;
    }

    /// <summary>Attacks a planeswalker with everything, or the player.</summary>
    sealed class Strikes(bool walker) : IDecisionMaker
    {
        readonly Eager _rest = new();

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseAttackers attack ? new DecisionResponse(Attacks: attack.Candidates.Select(x => (x, attack.Defenders.First(d => d.IsObject == walker))).ToImmutableList()) : _rest.Decide(state, decision);
    }

    /// <summary>Attacks with nothing and blocks with all it can.</summary>
    sealed class Blocks : IDecisionMaker
    {
        readonly Eager _rest = new();

        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseBlockers blocks => new DecisionResponse(Blocks: blocks.LegalBlocks),
            ChooseAttackers => DecisionResponse.Of(Enumerable.Empty<ObjectId>()),
            _ => _rest.Decide(state, decision),
        };
    }

    static ObjectId Mark(Game game, string name, PlayerId of) => Put(game, Named(name), of);

    static List<ActivateAbility> Abilities(Game game, ObjectId source, PlayerId? by = null)
    {
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).OfType<ActivateAbility>().Where(x => x.Source == source).ToList();
    }

    static void Upkeep(Game game, PlayerId whose, int turn)
    {
        game.Emit(new TurnBegan(turn, whose));
        Begin(game, Step.Upkeep, whose);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Amber_gristle_trades_a_hand_for_a_card(bool yes)
    {
        var game = Start(new Eager(yes));
        EmptyHand(game, P0);
        for (var i = 0; i < 3; i++)
            Put(game, Bear, P0, Zone.Hand);
        Attack(game, "Amber Gristle O'Maul");
        Assert.Equal(yes ? 1 : 3, Hand(game));
        Assert.Equal(yes ? 3 : 0, game.P0().Graveyard.Count);
    }

    [Fact]
    public void Iron_mastiff_rolls_one_die_and_someone_is_hit()
    {
        var hurt = new HashSet<bool>();
        for (var seed = 0; seed < 12; seed++)
        {
            var game = Seeded(seed);
            var (mine, theirs) = (Life(game, P0), Life(game, P1));
            Attack(game, "Iron Mastiff");
            var (lost, dealt) = (mine - Life(game, P0), theirs - Life(game, P1));
            Assert.True((lost, dealt) is (4, 0) or (0, 4));
            hurt.Add(lost == 4);
        }
        Assert.Equal(2, hurt.Count);
    }

    /// <summary>Sends everything at the player named.</summary>
    sealed class Sends(PlayerId at) : IDecisionMaker
    {
        readonly Eager _rest = new();

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseTargets targets && targets.Candidates.Contains(TargetRef.Of(at)) ? DecisionResponse.Of([TargetRef.Of(at)]) : _rest.Decide(state, decision);
    }

    [Fact]
    public void Boltbender_sends_every_spell_elsewhere()
    {
        var game = Start(new Sends(P1), new Sends(P0));
        var bender = Mark(game, "Boltbender", P0);
        game.Emit(new TurnedFace(bender, FaceDown: true));
        foreach (var _ in new int[2])
        {
            var bolt = Put(game, Bolt, P1, Zone.Hand);
            game.Emit(new ManaAdded(P1, Color.Red, 1));
            game.Emit(new PriorityGiven(P1));
            game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == bolt), P1);
        }
        Assert.All(game.State.Stack, x => Assert.Equal([TargetRef.Of(P0)], x.Targets));
        game.Emit(new TurnedFace(bender, FaceDown: false));
        Settle(game);
        Assert.Equal((20, 14), (Life(game, P0), Life(game, P1)));
    }

    [Fact]
    public void Amy_pond_hurries_a_suspended_card()
    {
        var game = Start();
        var bloom = Put(game, Named("Lotus Bloom"), P0, Zone.Exile);
        game.Emit(new CountersChanged(bloom, "time", 3));
        var idle = Put(game, Bear, P0, Zone.Exile);
        game.Emit(new CountersChanged(idle, "time", 3));
        Hit(game, "Amy Pond");
        Assert.Equal((1, 3), (Counters(game, bloom, "time"), Counters(game, idle, "time")));
    }

    [Fact]
    public void Ecstatic_beauty_plays_or_suspends()
    {
        var game = Start();
        var plain = Top(game, Bolt, P0);
        var suspends = Top(game, Named("Rift Bolt"), P0);
        Spell(game, "Ecstatic Beauty", (Color.Red, 3));
        Assert.Equal((Zone.Exile, 0, Zone.Exile, 4), (In(game, plain), Counters(game, plain, "time"), In(game, suspends), Counters(game, suspends, "time")));
        Mana(game, (Color.Red, 1));
        Assert.True(Casts(game, plain).Any());
        game.Emit(new TemporaryEffectsExpired(1));
        Upkeep(game, P0, 3);
        Assert.Equal(3, Counters(game, suspends, "time"));
        Mana(game, (Color.Red, 1));
        Assert.False(Casts(game, plain).Any());
    }

    [Fact]
    public void Nathan_drake_spends_any_color_on_what_isnt_yours()
    {
        var game = Start();
        var (mine, theirs) = (Put(game, Bolt, P0, Zone.Exile), Put(game, Bolt, P1, Zone.Exile));
        foreach (var id in new[] { mine, theirs })
            game.Emit(new PermissionGranted(new PlayPermission(id, P0, game.State.Object(id).ZoneChangeCount, null, false)));
        Mana(game, (Color.Green, 1));
        Assert.False(Casts(game, theirs).Any());
        Mark(game, "Nathan Drake, Treasure Hunter", P0);
        Assert.Equal((false, true), (Casts(game, mine).Any(), Casts(game, theirs).Any()));
    }

    [Fact]
    public void War_doctor_marks_each_going_away()
    {
        var game = Start();
        var doctor = Mark(game, "The War Doctor", P0);
        var (one, two) = (Put(game, Bear, P0), Put(game, Bear, P1));
        game.PhaseOut(one);
        Settle(game);
        Assert.Equal(1, Counters(game, doctor, "time"));
        game.MoveToZone(two, Zone.Exile);
        Settle(game);
        Assert.Equal(2, Counters(game, doctor, "time"));
        game.MoveToZone(Put(game, Bear, P1, Zone.Graveyard), Zone.Exile);
        Settle(game);
        Assert.Equal(3, Counters(game, doctor, "time"));
    }

    static ObjectId Chapter(Game game, string saga, int chapter)
    {
        var id = Mark(game, saga, P0);
        if (chapter > 1)
            game.Emit(new CountersChanged(id, "lore", chapter - 1 - Counters(game, id, "lore")));
        game.Emit(new CountersChanged(id, "lore", 1));
        Settle(game);
        return id;
    }

    [Fact]
    public void Eleventh_hour_makes_prisoner_zero()
    {
        var game = Start(new Fed("Serra Angel"));
        Mark(game, "Serra Angel", P1);
        Chapter(game, "The Eleventh Hour", 3);
        var zero = Assert.Single(Tokens(game, 0), x => x.Card.Name == "Prisoner Zero");
        Assert.Equal((4, true, true, false), (Power(game, zero.Id), Has(game, zero.Id, "Flying"), Is(game, zero.Id, "Alien"), Is(game, zero.Id, "Angel")));
        Assert.Contains("Legendary", Traits(game, zero.Id).Supertypes);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Caves_of_androzani_adds_one_of_a_kind(bool yes)
    {
        var game = Start(new Eager(yes));
        var (mine, theirs, bare) = (Put(game, Bear, P0), Put(game, Bear, P1), Put(game, Bear, P0));
        game.Emit(new CountersChanged(mine, "+1/+1", 1));
        game.Emit(new CountersChanged(theirs, "stun", 2));
        var saga = Chapter(game, "The Caves of Androzani", 2);
        var more = yes ? 1 : 0;
        Assert.Equal((1 + more, 2 + more, 0, 2), (Counters(game, mine), Counters(game, theirs, "stun"), Counters(game, bare), Counters(game, saga, "lore")));
    }

    [Fact]
    public void Bitter_feud_doubles_across_the_table_only()
    {
        var game = Start();
        Mark(game, "Bitter Feud", P0);
        var (mine, theirs) = (Put(game, Bear, P0), Put(game, Bear, P1));
        var (wall, ours) = (Put(game, Creature("Wall", 0, 9), P1), Put(game, Creature("Ours", 0, 9), P0));
        Hit(game, mine, P1, 2);
        Hit(game, theirs, P0, 3);
        Hit(game, mine, P0, 1);
        game.DealDamage(mine, TargetRef.Of(wall), 2, false);
        game.DealDamage(mine, TargetRef.Of(ours), 2, false);
        Assert.Equal((16, 13, 4, 2), (Life(game, P1), Life(game, P0), game.State.Object(wall).Damage, game.State.Object(ours).Damage));
    }

    [Fact]
    public void Sower_of_discord_shares_the_hurt()
    {
        var game = Start();
        Mark(game, "Sower of Discord", P0);
        var bear = Put(game, Bear, P0);
        Hit(game, bear, P1, 3);
        Assert.Equal((17, 17), (Life(game, P0), Life(game, P1)));
        Hit(game, bear, P0, 2);
        Assert.Equal((15, 15), (Life(game, P0), Life(game, P1)));
    }

    [Fact]
    public void Vronos_phases_others_out_at_the_end_step()
    {
        var game = Start();
        var vronos = Mark(game, "Vronos, Masked Inquisitor", P0);
        var ajani = Mark(game, "Ajani Goldmane", P0);
        Turn(game, vronos, "+1");
        Assert.False(game.State.Object(ajani).PhasedOut);
        Begin(game, Step.End);
        Assert.Equal((true, false), (game.State.Object(ajani).PhasedOut, game.State.Object(vronos).PhasedOut));
    }

    [Fact]
    public void Vronos_builds_a_construct()
    {
        var game = Start();
        var vronos = Mark(game, "Vronos, Masked Inquisitor", P0);
        game.Emit(new CountersChanged(vronos, "loyalty", 7));
        var stone = Mark(game, "Mind Stone", P0);
        Turn(game, vronos, "7");
        Assert.Equal((9, true, true, true), (Power(game, stone), Has(game, stone, "Vigilance"), Has(game, stone, "Indestructible"), Is(game, stone, "Construct")));
        Assert.False(CanBlock(game, stone, Put(game, Bear, P1)));
    }

    [Theory]
    [InlineData(5, true)]
    [InlineData(6, false)]
    public void Courageous_resolve_holds_on_at_five(int life, bool holds)
    {
        var game = Start();
        var bear = Put(game, Bear, P0);
        var bolt = Put(game, Bolt, P1);
        game.Emit(new LifeChanged(P0, life - 20, "lose"));
        var hand = Hand(game);
        Spell(game, "Courageous Resolve", (Color.White, 3));
        Assert.Equal(hand + 1, Hand(game));
        Assert.False(CanBlock(game, bear, Put(game, Bear, P1)));
        game.ChangeLife(P0, -3, "lose");
        game.DealDamage(Put(game, Bear, P1), TargetRef.Of(P0), 2, false);
        Assert.Equal(holds ? life : life - 5, Life(game, P0));
        game.Emit(new PoisonChanged(P0, 10));
        game.CheckStateAndTriggers();
        Assert.Equal(!holds, game.P0().Lost);
    }

    [Theory]
    [InlineData(3, true)]
    [InlineData(2, false)]
    public void Desecrate_reality_wants_colorless_mana(int colorless, bool returned)
    {
        var game = Start();
        var even = Put(game, Bear, P1);
        var odd = Put(game, Cards.Vanilla("Odd", "{G}", 1, 1, "Bear"), P1);
        var back = Put(game, Cards.Vanilla("Back", "{2}{G}", 3, 3, "Bear"), P0, Zone.Graveyard);
        var not = Put(game, Bear, P0, Zone.Graveyard);
        game.Emit(new ManaAdded(P0, null, colorless));
        Spell(game, "Desecrate Reality", (Color.Green, 7 - colorless));
        Assert.Equal((Zone.Exile, Zone.Battlefield), (In(game, even), In(game, odd)));
        Assert.Equal((returned ? Zone.Battlefield : Zone.Graveyard, Zone.Graveyard), (In(game, back), In(game, not)));
    }

    [Fact]
    public void Omo_marks_everything()
    {
        var game = Start();
        var forest = Put(game, Cards.Basic("Forest"), P0);
        Enter(game, "Omo, Queen of Vesuva");
        Assert.Equal(1, Counters(game, forest, "everything"));
        Assert.All(new[] { "Forest", "Island", "Desert", "Gate", "Urza's", "Locus" }, x => Assert.True(Is(game, forest, x)));
        var marked = Assert.Single(game.State.Battlefield, x => Characteristics.Of(game.State, x).IsCreature && x.CountersOf("everything") == 1);
        Assert.True(Has(game, marked.Id, "Changeling") || Is(game, marked.Id, "Goblin"));
        game.Emit(new PriorityGiven(P0));
        Assert.True(ManaPayment.CanPay(game.State, P0, ManaCost.Parse("{W}")));
    }

    [Fact]
    public void Ranar_foretells_the_first_for_nothing()
    {
        var game = Start();
        EmptyHand(game, P0);
        Mark(game, "Ranar the Ever-Watchful", P0);
        var cards = Enumerable.Range(0, 2).Select(_ => Put(game, Named("Cosmic Intervention"), P0, Zone.Hand)).ToList();
        Cast(game, cards[0]);
        Assert.Equal((Zone.Exile, true, 1), (In(game, cards[0]), game.State.Object(cards[0]).FaceDown, Tokens(game, 0).Count));
        Assert.Empty(Casts(game, cards[1]));
        game.Emit(new TurnBegan(3, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        Assert.NotEmpty(Casts(game, cards[1]));
    }

    [Fact]
    public void Ranar_sees_what_you_exile()
    {
        var game = Start();
        Mark(game, "Ranar the Ever-Watchful", P0);
        Put(game, Bear, P1);
        Spell(game, "Swords to Plowshares", (Color.White, 1));
        Assert.Single(Tokens(game, 0));
        game.MoveToZone(Put(game, Bear, P1, Zone.Graveyard), Zone.Exile);
        Settle(game);
        Assert.Single(Tokens(game, 0));
    }

    [Fact]
    public void Guardian_archon_guards_once()
    {
        var game = Start(new Fed("Test Bear"));
        var archon = Mark(game, "Guardian Archon", P0);
        var bear = Put(game, Bear, P0);
        Activate(game, archon);
        var theirs = Put(game, Bear, P1);
        Hit(game, theirs, P0, 2);
        game.DealDamage(theirs, TargetRef.Of(bear), 2, false);
        Assert.Equal((20, 0), (Life(game, P0), game.State.Object(bear).Damage));
        Assert.Empty(Abilities(game, archon));
    }

    [Fact]
    public void Emissary_of_grudges_turns_a_spell_around()
    {
        var game = Start(new Sends(P1), new Sends(P0));
        var emissary = Mark(game, "Emissary of Grudges", P0);
        Assert.Empty(Abilities(game, emissary));
        var bolt = Put(game, Bolt, P1, Zone.Hand);
        game.Emit(new ManaAdded(P1, Color.Red, 1));
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == bolt), P1);
        Activate(game, emissary);
        Assert.Equal((20, 17), (Life(game, P0), Life(game, P1)));
        Assert.Empty(Abilities(game, emissary));
    }

    [Fact]
    public void Hawkins_turns_back_when_the_creature_leaves()
    {
        var game = Start();
        var lab = Mark(game, "Hawkins National Laboratory // The Upside Down", P0);
        var bear = Put(game, Bear, P0, Zone.Graveyard);
        game.Transform(lab);
        Settle(game);
        Assert.Equal((Zone.Battlefield, true), (In(game, bear), game.State.Object(lab).Transformed));
        game.Destroy(bear);
        Settle(game);
        Assert.Equal((Zone.Graveyard, false), (In(game, bear), game.State.Object(lab).Transformed));
    }
}
