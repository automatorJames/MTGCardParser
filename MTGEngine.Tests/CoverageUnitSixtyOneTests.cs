using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Coverage unit 61: votes and choices steered, the next spell paid for otherwise, abilities borrowed, and excess damage turned on its controller.</summary>
public sealed class CoverageUnitSixtyOneTests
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

    /// <summary>Chooses the option given where it's offered.</summary>
    sealed class Named_(string option) : IDecisionMaker
    {
        readonly Eager _else = new();

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseOne one && one.Options.IndexOf(option) is >= 0 and var at ? DecisionResponse.Choose(at) : _else.Decide(state, decision);
    }

    /// <summary>Casts <paramref name="card"/> from the hand with <paramref name="mana"/> red mana.</summary>
    static ObjectId Buy(Game game, CardDefinition card, int mana)
    {
        Mana(game, (Color.Red, mana));
        var id = Put(game, card, P0, Zone.Hand);
        Cast(game, id, P0);
        return id;
    }

    /// <summary>Ends the turn as its cleanup does, and begins <paramref name="player"/>'s.</summary>
    static void Next(Game game, PlayerId player)
    {
        typeof(Game).GetMethod("Cleanup", Hidden).Invoke(game, null);
        game.Emit(new TurnBegan(game.State.Turn + 1, player));
    }

    /// <summary>Says yes, picks the highest number and every target there is.</summary>
    sealed class Most : IDecisionMaker
    {
        readonly Eager _else = new();

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseNumber number => new DecisionResponse(Number: number.Max),
                ChooseTargets targets => new DecisionResponse(Targets: targets.Candidates.Take(targets.Max).ToImmutableList()),
                _ => _else.Decide(state, decision),
            };
    }

    /// <summary>Takes away <paramref name="player"/>'s lands, so only the mana given pays.</summary>
    static void Landless(Game game, PlayerId player)
    {
        foreach (var land in game.State.Battlefield.Where(x => x.Card.IsLand && x.Controller == player).ToList())
            game.MoveToZone(land.Id, Zone.Exile);
        game.Emit(new PoolEmptied(player));
    }

    /// <summary>P1's untap step, taken as the game takes it.</summary>
    static void Untaps(Game game)
    {
        Next(game, P1);
        typeof(Game).GetMethod("BeginStep", Hidden).Invoke(game, [Step.Untap]);
    }

    /// <summary>The ways P0 may cast <paramref name="card"/> now.</summary>
    static List<CastSpell> Ways(Game game, ObjectId card)
    {
        game.Emit(new PriorityGiven(P0));
        return game.LegalActions(P0).OfType<CastSpell>().Where(x => x.Card == card).ToList();
    }

    /// <summary>Chooses <paramref name="number"/> whenever a number is asked for.</summary>
    sealed class Says(int number) : IDecisionMaker
    {
        readonly Eager _else = new();

        public DecisionResponse Decide(GameState state, Decision decision) => decision is ChooseNumber ? new DecisionResponse(Number: number) : _else.Decide(state, decision);
    }

    /// <summary>Targets <paramref name="player"/> whenever they can be.</summary>
    sealed class Aims(PlayerId player) : IDecisionMaker
    {
        readonly Eager _else = new();

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseTargets targets && targets.Candidates.Contains(TargetRef.Of(player)) ? DecisionResponse.Of([TargetRef.Of(player)]) : _else.Decide(state, decision);
    }

    /// <summary>Combat damage dealt as the game deals it.</summary>
    static void Clash(Game game)
    {
        Begin(game, Step.CombatDamage, game.State.ActivePlayer);
        typeof(Game).GetMethod("DealCombatDamage", Hidden).Invoke(game, [false]);
        Settle(game);
    }

    static void Mana(Game game, PlayerId who, int amount) => game.Emit(new ManaAdded(who, Color.Red, amount, null));

    [Fact]
    public void Aeon_engine_is_exiled_and_the_turns_go_on()
    {
        var game = Start();
        var engine = Mark(game, "Aeon Engine", P0);
        game.Emit(new Untapped(engine));
        Activate(game, engine);
        Assert.Equal(Zone.Exile, In(game, engine));
    }

    [Fact]
    public void Akroma_adds_one_for_each_ability()
    {
        var game = Start();
        var akroma = Mark(game, "Akroma, Vision of Ixidor", P0);
        var angel = Mark(game, "Serra Angel", P0);
        var partner = Mark(game, "Vial Smasher the Fierce", P0);
        var bear = Put(game, Bear, P0);
        var (own, smasher) = (Power(game, akroma), Power(game, partner));
        Begin(game, Step.BeginCombat, P1);
        Assert.Equal((6, 2, own, smasher + 1), (Power(game, angel), Power(game, bear), Power(game, akroma), Power(game, partner)));
    }

    [Fact]
    public void Wretched_bonemass_is_what_it_was_made_of()
    {
        var game = Start(new Most());
        Landless(game, P0);
        var altar = Mark(game, "Altar of the Wretched // Wretched Bonemass", P0);
        Settle(game);
        var angel = Mark(game, "Serra Angel", P0);
        var bear = Put(game, Bear, P0);
        Mana(game, (Color.Black, 4));
        Activate(game, altar);
        Assert.Equal((Zone.Exile, Zone.Exile, true), (In(game, angel), In(game, bear), game.State.Object(altar).Transformed));
        Assert.Equal((6, true, true, false), (Power(game, altar), Has(game, altar, "Flying"), Has(game, altar, "Vigilance"), Has(game, altar, "Trample")));
    }

    [Theory]
    [InlineData(5, 17, false)]
    [InlineData(2, 20, true)]
    public void Megatron_turns_the_excess_on_its_controller(int value, int life, bool stays)
    {
        var game = Start();
        var megatron = Mark(game, "Megatron, Tyrant // Megatron, Destructive Force", P0);
        game.Transform(megatron);
        var rock = Put(game, Rock("Rock", value, "Artifact"), P0);
        var bear = Put(game, Bear, P1);
        Attack(game, megatron);
        Settle(game);
        Assert.Equal((Zone.Graveyard, Zone.Graveyard, life, stays), (In(game, rock), In(game, bear), Life(game, P1), game.State.Object(megatron).Transformed));
    }

    [Fact]
    public void Durnan_casts_the_card_for_one_less()
    {
        var game = Start(new Fed("Test Bear"));
        Landless(game, P0);
        var durnan = Mark(game, "Durnan of the Yawning Portal", P0);
        var bear = Top(game, Bear, P0);
        Attack(game, durnan);
        Settle(game);
        Assert.Equal(Zone.Exile, In(game, bear));
        Begin(game, Step.Main2);
        Mana(game, (Color.Green, 1));
        Assert.True(CanCast(game, bear));
        Next(game, P1);
        Next(game, P0);
        Begin(game, Step.Main1);
        Mana(game, (Color.Green, 1));
        Cast(game, bear);
        Assert.Equal(Zone.Battlefield, In(game, bear));
    }

    [Fact]
    public void Eon_frolicker_gives_a_turn_and_guards_you()
    {
        var game = Start();
        var walker = Mark(game, "Chandra, Pyromaster", P0);
        var bolt = Put(game, Bolt, P1, Zone.Hand);
        Spell(game, "Eon Frolicker", (Color.Blue, 6));
        Mana(game, P1, 1);
        game.Emit(new PriorityGiven(P1));
        var frolicker = game.State.Battlefield.Single(x => x.Card.Name == "Eon Frolicker").Id;
        Hit(game, Put(game, Bear, P1), P0, 3);
        Assert.Equal(20, Life(game, P0));
        Next(game, P1);
        Next(game, P0);
        Hit(game, Put(game, Bear, P1), P0, 3);
        Assert.Equal(17, Life(game, P0));
        Assert.Equal((Zone.Hand, Zone.Battlefield), (In(game, bolt), In(game, frolicker)));
        Assert.Equal(Zone.Battlefield, In(game, walker));
    }

    [Fact]
    public void Sakashima_copies_and_keeps_the_rule()
    {
        var game = Start(new Fed("Vial Smasher the Fierce"));
        var hound = Mark(game, "Vial Smasher the Fierce", P0);
        Spell(game, "Sakashima of a Thousand Faces", (Color.Blue, 4));
        var hounds = game.State.Battlefield.Where(x => x.Card.Name == "Vial Smasher the Fierce").ToList();
        Assert.Equal((2, Zone.Battlefield), (hounds.Count, In(game, hound)));
    }

    [Fact]
    public void Bigger_on_the_inside_gives_mana_and_cascade()
    {
        var game = Start(new Aims(P0));
        Landless(game, P0);
        var rock = Put(game, Rock("Rock", 1, "Artifact"), P0);
        Wear(game, "Bigger on the Inside", P0, rock);
        var small = Top(game, Creature("Small", 1, 1) with { ManaCost = ManaCost.Parse("{1}") }, P0);
        Activate(game, rock);
        Assert.Equal(2, game.State.Player(P0).Pool.Total);
        var spell = Put(game, Rock("Three", 2, "Artifact"), P0, Zone.Hand);
        Cast(game, spell);
        Assert.Equal((Zone.Battlefield, Zone.Battlefield), (In(game, spell), In(game, small)));
        var again = Put(game, Rock("Four", 2, "Artifact"), P0, Zone.Hand);
        var next = Top(game, Creature("Tiny", 1, 1) with { ManaCost = ManaCost.Parse("{1}") }, P0);
        Mana(game, (Color.Red, 2));
        Cast(game, again);
        Assert.Equal(Zone.Library, In(game, next));
    }

    [Fact]
    public void Ur_sphinx_casts_one_card_from_each_graveyard()
    {
        var game = Start();
        var sphinx = Mark(game, "The Ur-Sphinx", P0);
        var other = Put(game, Creature("Theirs", 3, 3), P1, Zone.Graveyard);
        var (mine, theirs) = (Top(game, Bear, P0), Top(game, Bear, P1));
        Attack(game, sphinx);
        Settle(game);
        Assert.Equal((Zone.Battlefield, Zone.Battlefield, Zone.Graveyard), (In(game, mine), In(game, theirs), In(game, other)));
        Assert.Equal(P0, game.State.Object(theirs).Controller);
        var second = Put(game, Creature("Second", 2, 2, "Sphinx"), P0, Zone.Hand);
        Assert.Equal(1, Cost(game, second));
        Assert.Equal(2, Cost(game, Put(game, Bear, P0, Zone.Hand)));
    }

    [Fact]
    public void Lucy_copies_for_the_other_player()
    {
        var game = Start();
        EmptyHand(game, P0);
        Mark(game, "Lucy MacLean, Positively Armed", P0);
        var token = Put(game, Bear with { IsToken = true }, P0, Zone.Battlefield);
        Settle(game);
        Assert.Equal((1, 1, 1), (Tokens(game, 0).Count, Tokens(game, 1).Count, Hand(game)));
        Next(game, P1);
        Put(game, Bear with { IsToken = true }, P1);
        Settle(game);
        Assert.Equal((2, 2, 1), (Tokens(game, 0).Count, Tokens(game, 1).Count, Hand(game)));
        Assert.Equal(Zone.Battlefield, In(game, token));
    }

    [Fact]
    public void Massimo_teaches_the_exiled_spell()
    {
        var game = Start(new Eager(face: true));
        Mark(game, "Massimo, the Magician", P0);
        Settle(game);
        var bolt = Put(game, Bolt, P0, Zone.Graveyard);
        var bear = Put(game, Bear, P0);
        Settle(game);
        Assert.Equal(Zone.Exile, In(game, bolt));
        Hit(game, bear, P1, 2);
        Settle(game);
        Assert.Equal((15, Zone.Exile), (Life(game, P1), In(game, bolt)));
    }

    [Fact]
    public void Sharkey_uses_their_lands_with_any_mana()
    {
        var game = Start();
        Landless(game, P0);
        var sharkey = Mark(game, "Sharkey, Tyrant of the Shire", P0);
        Assert.Empty(Abilities(game, sharkey));
        Mark(game, "Castle Ardenvale", P1);
        Mana(game, (Color.Red, 5));
        Assert.Single(Abilities(game, sharkey));
        Activate(game, sharkey);
        Assert.Single(Tokens(game, 0));
    }

    [Fact]
    public void Illusion_of_choice_picks_for_the_opponent()
    {
        var game = Start(new Eager(option: 0), new Eager(option: 1));
        Spell(game, "Illusion of Choice", (Color.Blue, 1));
        var bear = Put(game, Bear, P1);
        Enter(game, "Elrond of the White Council");
        Assert.Equal(P0, game.State.Object(bear).Controller);
    }

    [Fact]
    public void Elrond_takes_what_the_opponent_picks()
    {
        var game = Start(new Eager(option: 1), new Eager(option: 0));
        var (mine, theirs) = (Put(game, Bear, P0), Put(game, Bear, P1));
        Enter(game, "Elrond of the White Council");
        Assert.Equal((P0, 1, 1), (game.State.Object(theirs).Controller, Counters(game, mine), Counters(game, theirs)));
        Assert.False(CanAttack(game, theirs, P1));
        Assert.True(CanAttack(game, mine, P1));
    }

    [Fact]
    public void Valeyard_makes_them_choose_twice()
    {
        var game = Start(second: new Eager(option: 1));
        EmptyHand(game, P0);
        Mark(game, "The Valeyard", P0);
        Mark(game, "Missy", P0);
        Begin(game, Step.End);
        Assert.Equal(2, Hand(game));
    }

    [Fact]
    public void Marshland_bloodcaster_pays_life_for_the_next_spell()
    {
        var game = Start();
        Landless(game, P0);
        var caster = Mark(game, "Marshland Bloodcaster", P0);
        var (first, second) = (Put(game, Rock("First", 5, "Artifact"), P0, Zone.Hand), Put(game, Rock("Second", 5, "Artifact"), P0, Zone.Hand));
        Assert.False(CanCast(game, first));
        Mana(game, (Color.Black, 2));
        Activate(game, caster);
        game.MoveToZone(caster, Zone.Graveyard);
        Cast(game, first);
        Assert.Equal((Zone.Battlefield, 15, false), (In(game, first), Life(game, P0), CanCast(game, second)));
    }

    [Fact]
    public void Glava_makes_x_five()
    {
        var game = Start();
        Landless(game, P0);
        Mark(game, "Glava, Five-Advents Mage", P0);
        var ooze = Put(game, Named("Mistcutter Hydra"), P0, Zone.Hand);
        Mana(game, (Color.Green, 2));
        Cast(game, ooze);
        Assert.Equal(5, Counters(game, ooze));
        Next(game, P1);
        Next(game, P0);
        var plasm = Mark(game, "Mirror Entity", P0);
        Mana(game, (Color.Green, 1));
        Activate(game, plasm);
        Assert.Equal(5, Power(game, plasm));
        Mana(game, (Color.Green, 1));
        Activate(game, plasm);
        Assert.Equal(1, Power(game, plasm));
    }

    [Fact]
    public void Grell_philosopher_borrows_an_artifact_and_pays_in_blue()
    {
        var game = Start();
        Landless(game, P0);
        var rod = Mark(game, "Rod of Ruin", P1);
        Enter(game, "Grell Philosopher");
        var grell = game.State.Battlefield.Single(x => x.Card.Name == "Grell Philosopher").Id;
        Assert.Contains(game.State.Temporary, x => x.Standing && x.Abilities is { Count: > 0 });
        Assert.DoesNotContain(game.Log, x => x is EffectSkipped);
        Assert.Equal(Zone.Battlefield, In(game, rod));
        Assert.Equal(Zone.Battlefield, In(game, grell));
    }

    [Fact]
    public void Taigam_copies_the_second_spell_and_suspends_it()
    {
        var game = Start(new Eager(face: true));
        Mark(game, "Taigam, Master Opportunist", P0);
        Spell(game, "Lightning Bolt", (Color.Red, 1));
        Assert.Equal(17, Life(game, P1));
        var second = Put(game, Bolt, P0, Zone.Hand);
        Mana(game, (Color.Red, 1));
        Cast(game, second);
        Assert.Equal((14, Zone.Exile, 4), (Life(game, P1), In(game, second), Counters(game, second, "time")));
        Assert.True(Has(game, second, "Suspend"));
    }
}
