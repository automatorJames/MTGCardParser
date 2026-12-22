using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Coverage unit 46: copies that keep something of their own, cards that come back at the end step, and counters taken from anywhere.</summary>
public sealed class CoverageUnitFortySixTests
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
    public void Sewers_of_estark_helps_an_attacker_or_stops_a_blocker(bool attacking)
    {
        var game = Start(new Fed(attacking ? "Test Bear" : "Wall"));
        var bear = Put(game, Bear, P0);
        var wall = Put(game, Creature("Wall", 1, 4), P1);
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [bear], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(bear, TargetRef.Of(P1))));
        if (!attacking)
            game.Emit(new BlockersDeclared(P1, [(wall, bear)]));
        Spell(game, "Sewers of Estark", (Color.Black, 4));
        Assert.Equal(!attacking, CanBlock(game, bear, wall));
        if (attacking)
            return;
        game.DealDamage(bear, TargetRef.Of(wall), 2, true);
        game.DealDamage(wall, TargetRef.Of(bear), 1, true);
        Assert.Equal((0, 0), (game.State.Object(wall).Damage, game.State.Object(bear).Damage));
    }

    [Fact]
    public void Afterlife_from_the_loam_takes_one_of_each_graveyard()
    {
        var game = Start();
        var mine = Enumerable.Range(0, 2).Select(_ => Put(game, Bear, P0, Zone.Graveyard)).ToList();
        var theirs = Enumerable.Range(0, 2).Select(_ => Put(game, Bear, P1, Zone.Graveyard)).ToList();
        Spell(game, "Afterlife from the Loam", (Color.Black, 8));
        var back = game.BattlefieldOf(0).Where(x => x.Card.Name == "Test Bear").ToList();
        Assert.Equal((1, 1), (back.Count(x => mine.Contains(x.Id)), back.Count(x => theirs.Contains(x.Id))));
        Assert.All(back, x => Assert.True(Is(game, x.Id, "Zombie") && Is(game, x.Id, "Bear")));
    }

    [Fact]
    public void Esix_copies_a_creature_the_first_time_on_your_turn()
    {
        var game = Start(new Fed("Serra Angel"));
        Mark(game, "Esix, Fractal Bloom", P0);
        Put(game, Bear, P0);
        Mark(game, "Serra Angel", P1);
        Spell(game, "Raise the Alarm", (Color.White, 2));
        Assert.Equal(["Serra Angel", "Serra Angel"], Tokens(game, 0).Select(x => x.Card.Name));
        Spell(game, "Raise the Alarm", (Color.White, 2));
        Assert.Equal(2, Tokens(game, 0).Count(x => x.Card.Name != "Serra Angel"));
        game.Emit(new TurnBegan(2, P1));
        Spell(game, "Raise the Alarm", (Color.White, 2));
        Assert.Equal(4, Tokens(game, 0).Count(x => x.Card.Name != "Serra Angel"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Perch_protection_guards_when_the_gift_is_promised(bool gift)
    {
        var game = Start(new Eager(gift));
        var bear = Put(game, Bear, P0);
        Spell(game, "Perch Protection", (Color.White, 6));
        var birds = game.State.Objects.Values.Where(x => x.IsToken && x.Zone == Zone.Battlefield).ToList();
        Assert.Equal(4, birds.Count);
        Assert.All(birds, x => Assert.Equal(gift, x.PhasedOut));
        Assert.Equal(gift, game.State.Object(bear).PhasedOut);
        game.ChangeLife(P0, -3, "lose");
        Assert.Equal(gift ? 20 : 17, Life(game, P0));
        Hit(game, Put(game, Bear, P1), P0, 2);
        Assert.Equal(gift ? 20 : 15, Life(game, P0));
        if (!gift)
            return;
        game.Emit(new TurnBegan(2, P1));
        game.ChangeLife(P0, -3, "lose");
        Assert.Equal(20, Life(game, P0));
        game.Emit(new TurnBegan(3, P0));
        game.ChangeLife(P0, -3, "lose");
        Assert.Equal(17, Life(game, P0));
    }

    [Theory]
    [InlineData("{W}{U}{B}", 2)]
    [InlineData("{W}{U}", 1)]
    [InlineData("{W}{U}{B}{R}", 1)]
    public void Threefold_signal_replicates_three_colors(string cost, int made)
    {
        var game = Start();
        Mark(game, "Threefold Signal", P0);
        var trio = Put(game, Cards.Vanilla("Trio", cost, 1, 1, "Bear"), P0, Zone.Hand);
        Mana(game, (Color.White, 1), (Color.Blue, 1), (Color.Black, 1), (Color.Red, 1));
        if (made == 2)
            Mana(game, (Color.Green, 2));
        Cast(game, trio);
        Assert.Equal(made, On(game, P0, x => x.Card.Name == "Trio"));
    }

    [Theory]
    [InlineData(2, true)]
    [InlineData(1, false)]
    public void Cartographers_hawk_returns_against_more_lands(int theirs, bool returns)
    {
        var game = Start();
        Put(game, Cards.Basic("Forest"), P0);
        for (var i = 0; i < theirs; i++)
            Put(game, Cards.Basic("Island"), P1);
        OnLibrary(game, "Plains", P0);
        var hawk = Hit(game, "Cartographer's Hawk");
        Assert.Equal(returns ? Zone.Hand : Zone.Battlefield, In(game, hawk));
        var plains = game.BattlefieldOf(0).Where(x => x.Card.Name == "Plains").ToList();
        Assert.Equal(returns ? 1 : 0, plains.Count);
        Assert.All(plains, x => Assert.True(x.Tapped));
    }

    [Fact]
    public void Angelic_aberration_turns_the_small_into_angels()
    {
        var game = Start();
        var kept = Put(game, Bear, P0);
        var small = new[] { Put(game, Creature("Thin", 1, 5), P0), Put(game, Creature("Frail", 5, 1), P0) };
        game.Emit(new CountersChanged(small[0], "+1/+1", 3));
        Enter(game, "Angelic Aberration");
        Assert.All(small, x => Assert.Equal(Zone.Graveyard, In(game, x)));
        Assert.Equal(Zone.Battlefield, In(game, kept));
        var angels = Tokens(game, 0);
        Assert.Equal(2, angels.Count);
        Assert.All(angels, x => Assert.Equal((4, true, 0), (Power(game, x.Id), Has(game, x.Id, "Vigilance"), Traits(game, x.Id).Colors.Count)));
    }

    [Fact]
    public void Kimahri_becomes_what_it_tapped_and_goes_on()
    {
        var game = Start(new Fed("Serra Angel"));
        var kimahri = Mark(game, "Kimahri, Valiant Guardian", P0);
        var angel = Mark(game, "Serra Angel", P1);
        Begin(game, Step.BeginCombat);
        Assert.True(game.State.Object(angel).Tapped);
        Assert.Equal(("Kimahri, Valiant Guardian", 5, true, true, 1), (game.State.Object(kimahri).Card.Name, Power(game, kimahri), Has(game, kimahri, "Flying"), Has(game, kimahri, "Vigilance"), Counters(game, kimahri)));
        Begin(game, Step.BeginCombat);
        Assert.Equal(2, Counters(game, kimahri));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Astral_drift_flickers_on_cycling_itself_or_another(bool itself)
    {
        var game = Start(new Fed("Test Bear"));
        if (!itself)
            Mark(game, "Astral Drift", P0);
        var bear = Put(game, Bear, P1);
        var cycled = Put(game, Named(itself ? "Astral Drift" : "Gilded Light"), P0, Zone.Hand);
        Mana(game, (Color.White, 3));
        Activate(game, cycled);
        Assert.Equal(Zone.Exile, In(game, bear));
        Begin(game, Step.End);
        Assert.Equal((Zone.Battlefield, P1), (In(game, bear), game.State.Object(bear).Controller));
    }

    [Fact]
    public void Rory_waits_three_turns_and_stays()
    {
        var game = Start();
        var rory = Put(game, Named("Rory Williams"), P0, Zone.Hand);
        Mana(game, (Color.White, 1), (Color.Blue, 1));
        Cast(game, rory);
        Assert.Equal((Zone.Exile, 3), (In(game, rory), Counters(game, rory, "time")));
        Assert.Single(Tokens(game, 0), x => x.Card.Name == "Clue");
        for (var i = 0; i < 3; i++)
            Upkeep(game, P0, 3 + 2 * i);
        Assert.Equal(Zone.Battlefield, In(game, rory));
        Assert.Single(Tokens(game, 0));
    }

    [Fact]
    public void Eleventh_doctor_suspends_a_card_from_hand()
    {
        var game = Start();
        EmptyHand(game, P0);
        var bear = Put(game, Bear, P0, Zone.Hand);
        Hit(game, "The Eleventh Doctor");
        Assert.Equal((Zone.Exile, 2), (In(game, bear), Counters(game, bear, "time")));
        Upkeep(game, P0, 3);
        Upkeep(game, P0, 5);
        Assert.Equal(Zone.Battlefield, In(game, bear));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Open_communications_beams_a_creature_up(bool creature)
    {
        var game = Start();
        var card = Put(game, Named("Open Communications"), P0, Zone.Graveyard);
        var bear = creature ? Put(game, Bear, P0) : (ObjectId?)null;
        Mana(game, (Color.Blue, 3));
        Assert.Equal(creature, Casts(game, card).Any());
        if (!creature)
            return;
        var hand = Hand(game);
        Cast(game, card);
        Assert.Equal((Zone.Hand, Zone.Exile, hand + 2), (In(game, bear.Value), In(game, card), Hand(game)));
    }

    [Theory]
    [InlineData(3, 2)]
    [InlineData(2, 1)]
    public void Wurmquake_shakes_twice_for_the_corrupted(int poison, int wurms)
    {
        var game = Start();
        game.Emit(new PoisonChanged(P1, poison));
        Spell(game, "Wurmquake", (Color.Green, 6));
        Assert.Equal(wurms, Tokens(game, 0).Count);
        Assert.All(Tokens(game, 0), x => Assert.Equal((6, true, true), (Power(game, x.Id), Has(game, x.Id, "Trample"), Has(game, x.Id, "Toxic"))));
    }

    [Fact]
    public void Nalfeshnee_copies_a_permanent_for_the_turn()
    {
        var game = Start();
        Mark(game, "Nalfeshnee", P0);
        var bear = Put(game, Bear, P0, Zone.Exile);
        game.Emit(new PermissionGranted(new PlayPermission(bear, P0, game.State.Object(bear).ZoneChangeCount, null, false)));
        Mana(game, (Color.Green, 2));
        Cast(game, bear);
        var token = Assert.Single(Tokens(game, 0));
        Assert.Equal(("Test Bear", true, false), (token.Card.Name, Has(game, token.Id, "Haste"), Has(game, bear, "Haste")));
        Begin(game, Step.End);
        Assert.Empty(Tokens(game, 0));
        Assert.Equal(Zone.Battlefield, In(game, bear));
    }

    [Fact]
    public void Nalfeshnee_copies_a_burn_spell_and_no_more()
    {
        var game = Start(new Eager(face: true));
        Mark(game, "Nalfeshnee", P0);
        var bolt = Put(game, Bolt, P0, Zone.Exile);
        game.Emit(new PermissionGranted(new PlayPermission(bolt, P0, game.State.Object(bolt).ZoneChangeCount, null, false)));
        Mana(game, (Color.Red, 1));
        Cast(game, bolt);
        Assert.Equal(14, Life(game, P1));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Transpose_makes_a_wizard_only_from_hand(bool hand)
    {
        var game = Start();
        if (hand)
            Spell(game, "Transpose", (Color.Black, 3));
        else
        {
            var card = Put(game, Named("Transpose"), P0, Zone.Exile);
            game.Emit(new PermissionGranted(new PlayPermission(card, P0, game.State.Object(card).ZoneChangeCount, null, false)));
            Mana(game, (Color.Black, 3));
            Cast(game, card);
        }
        Assert.Equal((19, hand ? 1 : 0), (Life(game, P0), Tokens(game, 0).Count));
        if (!hand)
            return;
        Spell(game, "Divination", (Color.Blue, 3));
        Assert.Equal(19, Life(game, P1));
    }

    [Fact]
    public void Cosmic_intervention_brings_back_what_would_have_died()
    {
        var game = Start();
        var bear = Put(game, Bear, P0);
        var stone = Mark(game, "Mind Stone", P0);
        var theirs = Put(game, Bear, P1);
        Spell(game, "Cosmic Intervention", (Color.White, 4));
        foreach (var id in new[] { bear, stone, theirs })
            game.Destroy(id);
        Settle(game);
        Assert.Equal((Zone.Exile, Zone.Exile, Zone.Graveyard), (In(game, bear), In(game, stone), In(game, theirs)));
        Begin(game, Step.End);
        Assert.Equal((Zone.Battlefield, Zone.Battlefield, Zone.Graveyard), (In(game, bear), In(game, stone), In(game, theirs)));
    }

    [Fact]
    public void Dominion_saboteur_brings_the_counters_too()
    {
        var game = Start(new Fed("Captain"));
        var captain = Put(game, Creature("Captain", 2, 2) with { Supertypes = ["Legendary"] }, P1);
        game.Emit(new CountersChanged(captain, "+1/+1", 2));
        game.Emit(new CountersChanged(captain, "charge", 1));
        var copy = Put(game, Named("Dominion Saboteur"), P0, Zone.Hand);
        Mana(game, (Color.Blue, 5));
        Cast(game, copy);
        Assert.Equal(("Captain", 4, 2, 1), (game.State.Object(copy).Card.Name, Power(game, copy), Counters(game, copy), Counters(game, copy, "charge")));
        Assert.DoesNotContain("Legendary", Traits(game, copy).Supertypes);
        Assert.Equal(2, Counters(game, captain));
    }

    [Fact]
    public void Callidus_assassin_replaces_its_mark()
    {
        var game = Start(new Fed("Mark"));
        var mark = Put(game, Creature("Mark", 3, 3), P1);
        var other = Put(game, Bear, P1);
        var assassin = Put(game, Named("Callidus Assassin"), P0, Zone.Hand);
        Mana(game, (Color.Blue, 1), (Color.Black, 5));
        Cast(game, assassin);
        Assert.Equal(("Mark", true), (game.State.Object(assassin).Card.Name, game.State.Object(assassin).Tapped));
        Assert.Equal((Zone.Graveyard, Zone.Battlefield, Zone.Battlefield), (In(game, mark), In(game, other), In(game, assassin)));
    }

    [Fact]
    public void Sensational_spider_man_takes_three_stuns_in_all()
    {
        var game = Start(new Fed("Test Bear"));
        var bear = Put(game, Bear, P1);
        var stunned = Put(game, Creature("Stunned", 1, 1), P0);
        game.Emit(new CountersChanged(stunned, "stun", 4));
        var hand = Hand(game);
        Attack(game, "Sensational Spider-Man");
        Assert.True(game.State.Object(bear).Tapped);
        Assert.Equal((2, hand + 3), (Counters(game, bear, "stun") + Counters(game, stunned, "stun"), Hand(game)));
    }

    [Fact]
    public void Brazen_cannonade_lends_a_card_until_the_next_combat_ends()
    {
        var game = Start();
        Mark(game, "Brazen Cannonade", P0);
        Attack(game, Put(game, Bear, P0));
        var top = Top(game, Bolt, P0);
        Begin(game, Step.Main2);
        Assert.Equal(Zone.Exile, In(game, top));
        bool May(int turn, PlayerId whose, Step step)
        {
            game.Emit(new TurnBegan(turn, whose));
            game.Emit(new StepBegan(step, whose));
            Mana(game, (Color.Red, 1));
            return Casts(game, top).Any();
        }
        Mana(game, (Color.Red, 1));
        Assert.True(Casts(game, top).Any());
        Assert.True(May(2, P1, Step.Main2));
        Assert.True(May(3, P0, Step.Main1));
        Assert.True(May(3, P0, Step.EndCombat));
        Assert.False(May(3, P0, Step.Main2));
    }

    [Fact]
    public void Brazen_cannonade_needs_an_attack()
    {
        var game = Start();
        Mark(game, "Brazen Cannonade", P0);
        var top = Top(game, Bolt, P0);
        Begin(game, Step.Main2);
        Assert.Equal(Zone.Library, In(game, top));
    }

    [Fact]
    public void Animal_friend_counts_the_other_attachments()
    {
        var game = Start();
        var bear = Put(game, Bear, P0);
        Wear(game, "Animal Friend", P0, bear);
        Wear(game, "Bonesplitter", P0, bear);
        Wear(game, "Bonesplitter", P0, bear);
        Attack(game, bear);
        var squirrel = Assert.Single(Tokens(game, 0));
        Assert.Equal((3, 2, 0), (Power(game, squirrel.Id), Counters(game, squirrel.Id), Counters(game, bear)));
    }

    [Theory]
    [InlineData(2, 2)]
    [InlineData(3, 0)]
    public void Love_on_the_battlefield_is_for_two(int attackers, int counters)
    {
        var game = Start();
        Mark(game, "Love on the Battlefield", P0);
        var bears = Enumerable.Range(0, attackers).Select(_ => Put(game, Bear, P0)).ToArray();
        var hand = Hand(game);
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        Attack(game, bears);
        Assert.All(bears, x => Assert.Equal(attackers == 2, Has(game, x, "FirstStrike")));
        Assert.Equal(hand + (attackers == 2 ? 1 : 0), Hand(game));
        foreach (var bear in bears)
            Hit(game, bear, P1, 2);
        Assert.Equal(counters, bears.Sum(x => Counters(game, x)));
        // The combat over, they earn no more.
        game.Emit(new CombatEnded());
        game.Emit(new StepBegan(Step.Main2, P0));
        Hit(game, bears[0], P1, 2);
        Assert.Equal(counters, bears.Sum(x => Counters(game, x)));
    }

    [Fact]
    public void Emissary_of_soulfire_puts_exalted_on_a_creature()
    {
        var game = Start(new Fed("Test Bear"));
        var bear = Put(game, Bear, P0);
        var emissary = Enter(game, "Emissary of Soulfire");
        game.Emit(new EnergyChanged(P0, 1));
        Activate(game, emissary);
        Activate(game, emissary);
        Assert.Equal((2, 0), (Counters(game, bear, "exalted"), game.P0().Energy));
        Attack(game, emissary);
        Assert.Equal((3, 2), (Power(game, emissary), Power(game, bear)));
    }

    [Fact]
    public void Desert_warfare_brings_deserts_back()
    {
        var game = Start();
        Mark(game, "Desert Warfare", P0);
        var deserts = Enumerable.Range(0, 3).Select(i => Put(game, Named("Desert"), P0, i == 0 ? Zone.Battlefield : i == 1 ? Zone.Hand : Zone.Battlefield)).ToList();
        game.Sacrifice(P0, deserts[0]);
        game.MoveToZone(deserts[1], Zone.Graveyard, P0);
        game.Destroy(deserts[2]);
        Settle(game);
        game.Emit(new TurnBegan(2, P1));
        Begin(game, Step.End, P1);
        Assert.Equal((Zone.Graveyard, Zone.Graveyard), (In(game, deserts[0]), In(game, deserts[1])));
        game.Emit(new TurnBegan(3, P0));
        Begin(game, Step.End);
        Assert.Equal((Zone.Battlefield, Zone.Battlefield, Zone.Graveyard), (In(game, deserts[0]), In(game, deserts[1]), In(game, deserts[2])));
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    [InlineData(3, false)]
    public void Alluring_suitor_wants_exactly_two(int attackers, bool turned)
    {
        var game = Start();
        var suitor = Mark(game, "Alluring Suitor // Deadly Dancer", P0);
        var bears = Enumerable.Range(0, attackers).Select(_ => Put(game, Bear, P0)).ToArray();
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        Attack(game, bears);
        Assert.Equal(turned, game.State.Object(suitor).Transformed);
    }
}
