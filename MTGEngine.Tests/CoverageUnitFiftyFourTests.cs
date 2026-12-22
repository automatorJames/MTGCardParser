using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Coverage unit 54: spells and abilities copied for everyone they could target, once more, or by the mana spent on them.</summary>
public sealed class CoverageUnitFiftyFourTests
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

    /// <summary>Says no once, after so many yeses, to a question that mentions the words given; else as <see cref="Eager"/>.</summary>
    sealed class Upto(int times, string about, int number = 0) : IDecisionMaker
    {
        readonly Eager _else = new();
        int _left = times;

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is YesNo asked && asked.Prompt.Contains(about, StringComparison.OrdinalIgnoreCase) ? new DecisionResponse(Yes: _left-- != 0)
            : decision is ChooseNumber && number > 0 ? new DecisionResponse(Number: number) : _else.Decide(state, decision);
    }

    static bool CanAttack(Game game, ObjectId attacker, PlayerId player) =>
        !Characteristics.Of(game.State, game.State.Object(attacker)).Cant("Attack")
        && !(bool)typeof(Game).GetMethod("AttackForbidden", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(game, [Characteristics.Of(game.State, game.State.Object(attacker)), attacker, null, (TargetRef?)TargetRef.Of(player)]);

    static void Raid(Game game, params ObjectId[] attackers)
    {
        Attack(game, attackers);
        Settle(game);
    }

    static CardDefinition Of(string name, string cost, params string[] types) => Cards.Vanilla(name, cost, 2, 2) with { Types = [.. types], Subtypes = [] };

    [Fact]
    public void Agrus_kos_shares_an_ability_that_targets_only_him()
    {
        var game = Start(new Fed("Agrus Kos, Eternal Soldier"));
        var agrus = Mark(game, "Agrus Kos, Eternal Soldier", P0);
        var other = Put(game, Bear, P0);
        var theirs = Put(game, Bear, P1);
        var sorcerer = Mark(game, "Prodigal Sorcerer", P0);
        Mana(game, (Color.Red, 2));
        Activate(game, sorcerer);
        Assert.Equal((1, 1, 0), (game.State.Object(agrus).Damage, game.State.Object(other).Damage, game.State.Object(theirs).Damage));
        Assert.Equal(Zone.Graveyard, In(game, sorcerer));
    }

    [Fact]
    public void Radiant_performer_radiates_an_ability()
    {
        var game = Start(new Eager(face: true));
        var mine = Put(game, Bear, P0);
        var performer = Put(game, Named("Radiant Performer"), P0, Zone.Hand);
        var sorcerer = Mark(game, "Prodigal Sorcerer", P1);
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<ActivateAbility>().First(x => x.Source == sorcerer), P1);
        Assert.Single(game.State.Stack);
        Mana(game, (Color.Red, 5));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == performer), P0);
        Settle(game);
        Assert.Equal((19, 19), (Life(game, P0), Life(game, P1)));
        Assert.Equal((1, 1, Zone.Graveyard), (game.State.Object(mine).Damage, game.State.Object(performer).Damage, In(game, sorcerer)));
    }

    [Fact]
    public void Bill_potts_copies_once_a_turn()
    {
        var game = Start(new Fed("Bill Potts"));
        var bill = Mark(game, "Bill Potts", P0);
        Spell(game, "Giant Growth", (Color.Green, 1));
        Assert.Equal(8, Power(game, bill));
        Spell(game, "Giant Growth", (Color.Green, 1));
        Assert.Equal(11, Power(game, bill));
    }

    [Fact]
    public void Bill_potts_copies_an_ability()
    {
        var game = Start(new Fed("Bill Potts"));
        var bill = Mark(game, "Bill Potts", P0);
        Activate(game, Mark(game, "Prodigal Sorcerer", P0));
        Assert.Equal(2, game.State.Object(bill).Damage);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(2, 1)]
    [InlineData(4, 2)]
    public void Feather_pays_for_each_other_creature(int mana, int others)
    {
        var game = Start(new Fed2("Feather, Radiant Arbiter"));
        var feather = Mark(game, "Feather, Radiant Arbiter", P0);
        var bears = new[] { Put(game, Bear, P0), Put(game, Bear, P0) };
        Spell(game, "Giant Growth", (Color.Green, 1 + mana));
        Assert.Equal(7, Power(game, feather));
        Assert.Equal(others, bears.Count(x => Power(game, x) == 5));
    }

    /// <summary>Aims a spell at what has the name given, and takes all it can of anything it isn't among.</summary>
    sealed class Fed2(string name) : IDecisionMaker
    {
        readonly Eager _else = new();

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseTargets targets && targets.Candidates.Where(x => x.IsObject && state.Object(x.Object.Value)?.Card.Name == name).ToList() is { Count: > 0 } named
                ? DecisionResponse.Of(named.Take(1)) : _else.Decide(state, decision);
    }

    [Fact]
    public void Leori_copies_the_abilities_of_a_type()
    {
        var game = Start(new Named_("Jace"));
        var leori = Mark(game, "Leori, Sparktouched Hunter", P0);
        var jace = Mark(game, "Jace Beleren", P0);
        Hit(game, leori, P1, 3);
        EmptyHand(game, P0);
        EmptyHand(game, P1);
        Turn(game, jace, "+2");
        Assert.Equal((2, 2), (Hand(game), game.State.Player(P1).Hand.Count));
    }

    /// <summary>Chooses the option given where it's offered.</summary>
    sealed class Named_(string option) : IDecisionMaker
    {
        readonly Eager _else = new();

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseOne one && one.Options.IndexOf(option) is >= 0 and var at ? DecisionResponse.Choose(at) : _else.Decide(state, decision);
    }

    [Fact]
    public void Aboleth_spawn_copies_what_their_creature_brings()
    {
        var game = Start();
        Mark(game, "Aboleth Spawn", P0);
        EmptyHand(game, P0);
        EmptyHand(game, P1);
        var visionary = Put(game, Named("Elvish Visionary"), P1, Zone.Hand);
        game.MoveToZone(visionary, Zone.Battlefield, P1);
        Settle(game);
        Assert.Equal((1, 1), (Hand(game), game.State.Player(P1).Hand.Count));
        var mine = Put(game, Named("Elvish Visionary"), P0, Zone.Hand);
        game.MoveToZone(mine, Zone.Battlefield, P0);
        Settle(game);
        Assert.Equal(2, Hand(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Sunken_palace_copies_what_its_mana_pays_for(bool spell)
    {
        var game = Start();
        var palace = Mark(game, "Sunken Palace", P0);
        game.Emit(new Untapped(palace));
        foreach (var _ in Enumerable.Range(0, 7))
            Put(game, Bear, P0, Zone.Graveyard);
        EmptyHand(game, P0);
        Mana(game, (Color.Blue, 2));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == palace && x.Text.Contains("seven", StringComparison.OrdinalIgnoreCase)), P0);
        Assert.Empty(game.P0().Graveyard);
        if (spell)
        {
            Spell(game, "Opt");
            Assert.Equal(2, Hand(game));
            return;
        }
        Use(game, Mark(game, "Azure Mage", P0), (Color.Blue, 3));
        Assert.Equal(2, Hand(game));
    }

    [Fact]
    public void Magus_lucea_kane_copies_the_next_x()
    {
        var game = Start(new Eager(face: true));
        var magus = Mark(game, "Magus Lucea Kane", P0);
        Activate(game, magus);
        Spell(game, "Lightning Bolt", (Color.Red, 1));
        Assert.Equal(17, Life(game, P1));
        game.Emit(new PoolEmptied(P0));
        Spell(game, "Blaze", (Color.Red, 3));
        Assert.Equal(13, Life(game, P1));
        Spell(game, "Blaze", (Color.Red, 2));
        Assert.Equal(12, Life(game, P1));
    }

    [Fact]
    public void Unbound_flourishing_doubles_and_copies()
    {
        var game = Start(new Eager(face: true));
        Mark(game, "Unbound Flourishing", P0);
        var hydra = Put(game, Named("Endless One"), P0, Zone.Hand);
        Mana(game, (Color.Green, 3));
        Cast(game, hydra);
        Assert.Equal(6, Counters(game, hydra));
        Spell(game, "Blaze", (Color.Red, 3));
        Assert.Equal(16, Life(game, P1));
    }

    [Fact]
    public void Parnesse_lets_an_opponent_copy_too()
    {
        var game = Start();
        Mark(game, "Parnesse, the Subtle Brush", P0);
        EmptyHand(game, P0);
        EmptyHand(game, P1);
        var opt = Put(game, Named("Opt"), P0, Zone.Hand);
        Mana(game, (Color.Blue, 1));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == opt), P0);
        game.CopySpell(opt, P0, 1, false);
        Settle(game);
        Assert.Equal((2, 1), (Hand(game), game.State.Player(P1).Hand.Count));
    }

    [Theory]
    [InlineData(1, 3)]
    [InlineData(2, 4)]
    public void Twinning_staff_copies_once_more(int times, int drawn)
    {
        var game = Start();
        Mark(game, "Twinning Staff", P0);
        EmptyHand(game, P0);
        var opt = Put(game, Named("Opt"), P0, Zone.Hand);
        Mana(game, (Color.Blue, 1));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == opt), P0);
        game.CopySpell(opt, P0, times, false);
        Settle(game);
        Assert.Equal(drawn, Hand(game));
        Assert.Empty(game.CopySpell(opt, P0, 0, false));
    }

    [Fact]
    public void Seven_of_nine_draws_at_a_dilemma()
    {
        var game = Start();
        Mark(game, "Seven of Nine", P0);
        EmptyHand(game, P0);
        Spell(game, "Lightning Bolt", (Color.Red, 1));
        Assert.Equal(0, Hand(game));
        Put(game, Bear, P1);
        Spell(game, "Abzan Charm", (Color.White, 1), (Color.Black, 1), (Color.Green, 1));
        // The first mode with a legal target is the charm's own two cards.
        Assert.Equal(3, Hand(game));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(20)]
    public void Wylls_reversal_turns_a_spell(int power)
    {
        var game = Start(new Eager(face: true), new Eager(face: true));
        Put(game, Creature("Mine", power, 30), P0);
        var bolt = Put(game, Bolt, P1, Zone.Hand);
        game.Emit(new ManaAdded(P1, Color.Red, 1));
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == bolt), P1);
        var reversal = Put(game, Named("Wyll's Reversal"), P0, Zone.Hand);
        Mana(game, (Color.Red, 3));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == reversal), P0);
        Settle(game);
        // At a power of 20 it is always 15 or more: the bolt and its copy.
        Assert.Equal(20, Life(game, P0));
        if (power == 20)
            Assert.Equal(14, Life(game, P1));
        else
            Assert.InRange(Life(game, P1), 14, 17);
    }

    [Fact]
    public void Gale_casts_the_other_kind()
    {
        var game = Start(new Eager(face: true));
        Mark(game, "Gale, Waterdeep Prodigy", P0);
        var blaze = Put(game, Named("Lava Spike"), P0, Zone.Graveyard);
        var bolt = Put(game, Bolt, P0, Zone.Graveyard);
        Spell(game, "Lightning Bolt", (Color.Red, 2));
        Assert.Equal((14, Zone.Exile, Zone.Graveyard), (Life(game, P1), In(game, blaze), In(game, bolt)));
    }

    [Fact]
    public void Rod_of_absorption_gives_back_what_it_took()
    {
        var game = Start(new Eager(face: true));
        var rod = Mark(game, "Rod of Absorption", P0);
        Spell(game, "Lightning Bolt", (Color.Red, 1));
        Spell(game, "Lava Spike", (Color.Red, 1));
        Assert.Equal(14, Life(game, P1));
        Assert.Empty(game.P0().Graveyard);
        Use(game, rod, (Color.Red, 2));
        Assert.Equal((8, Zone.Graveyard), (Life(game, P1), In(game, rod)));
    }

    [Fact]
    public void Rod_of_absorption_counts_to_x()
    {
        var game = Start(new Eager(face: true));
        var rod = Mark(game, "Rod of Absorption", P0);
        Spell(game, "Lightning Bolt", (Color.Red, 1));
        Spell(game, "Lava Spike", (Color.Red, 1));
        Use(game, rod, (Color.Red, 1));
        Assert.Equal(11, Life(game, P1));
    }

    [Theory]
    [InlineData(4, 2)]
    [InlineData(6, 1)]
    [InlineData(11, 0)]
    public void Primeval_spawn_casts_up_to_ten(int value, int cast)
    {
        var game = Start();
        // (Put there as if cast: it is exiled instead of entering otherwise.)
        var spawn = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(spawn, Named("Primeval Spawn"), P0, P0, Zone.Battlefield)));
        foreach (var _ in Enumerable.Range(0, 3))
            Top(game, Cards.Vanilla("Big", $"{{{value - 1}}}{{G}}", 5, 5, "Bear"), P0);
        game.MoveToZone(spawn, Zone.Graveyard);
        Settle(game);
        Assert.Equal(cast, On(game, P0, x => x.Card.Name == "Big"));
    }

    [Theory]
    [InlineData(3, 11)]
    [InlineData(4, 5)]
    public void The_diary_reads_itself_at_four(int spells, int life)
    {
        var game = Start(new Eager(face: true));
        Mark(game, "River Song's Diary", P0);
        for (var i = 0; i < spells; i++)
            Spell(game, "Lava Spike", (Color.Red, 1));
        Assert.Empty(game.P0().Graveyard);
        Upkeep(game, P0, 3);
        Assert.Equal(life, Life(game, P1));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Vazi_bargains_over_treasure(bool treasure)
    {
        var game = Start();
        var vazi = Mark(game, "Vazi, Keen Negotiator", P0);
        EmptyHand(game, P0);
        Paid(game, P1, treasure, Bolt);
        Assert.Equal(treasure ? 1 : 0, Hand(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Rain_of_riches_cascades_for_treasure(bool treasure)
    {
        var game = Start(new Eager(face: true), new Eager(face: true));
        Mark(game, "Rain of Riches", P0);
        Top(game, Named("Lava Spike"), P0);
        Paid(game, P0, treasure, Of("Rock", "{2}", "Artifact"), 1);
        Assert.Equal(treasure ? 17 : 20, Life(game, P1));
    }

    /// <summary>Casts the card, one of its mana from a treasure or not, and the rest from the pool.</summary>
    static void Paid(Game game, PlayerId player, bool treasure, CardDefinition card, int rest = 0)
    {
        foreach (var land in game.State.Battlefield.Where(x => x.Card.IsLand && x.Controller == player).ToList())
            game.MoveToZone(land.Id, Zone.Exile);
        game.CreateToken(new MTGRulesIR.Model.TokenSpec(Predefined: "Treasure"), player);
        if (!treasure)
            game.Emit(new ManaAdded(player, Color.Red, 1));
        if (rest > 0)
            game.Emit(new ManaAdded(player, Color.Red, rest));
        var id = Put(game, card, player, Zone.Hand);
        Cast(game, id, player);
    }
}
