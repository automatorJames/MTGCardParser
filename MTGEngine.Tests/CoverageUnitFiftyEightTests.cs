using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Coverage unit 58: numbers chosen in secret, libraries shuffled, spells taken and turned, and damage assigned elsewhere.</summary>
public sealed class CoverageUnitFiftyEightTests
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

    [Fact]
    public void Mishra_makes_a_warform()
    {
        var game = Start();
        Mark(game, "Mishra, Eminent One", P0);
        Mark(game, "Sol Ring", P0);
        Begin(game, Step.BeginCombat, P0);
        var warform = Assert.Single(Tokens(game, 0));
        Assert.Equal(("Mishra's Warform", 4, 4, true, true, true), (warform.Card.Name, Power(game, warform.Id), Now(game, warform.Id).Toughness, Is(game, warform.Id, "Artifact"), Is(game, warform.Id, "Creature"), Has(game, warform.Id, "Haste")));
        Begin(game, Step.End, P0);
        Assert.Empty(Tokens(game, 0));
    }

    [Fact]
    public void Scriv_binds_a_creature_with_a_contract()
    {
        var game = Start();
        var bear = Put(game, Bear, P1);
        Enter(game, "Scriv, the Obligator");
        var contract = Assert.Single(Tokens(game, 0));
        Assert.Equal((bear, true), (contract.AttachedTo, Is(game, contract.Id, "Aura")));
        var life = (Life(game, P0), Life(game, P1));
        Attack(game, bear);
        Assert.Equal((life.Item1, life.Item2 - 2, 2), (Life(game, P0), Life(game, P1), Power(game, bear)));
    }

    [Fact]
    public void Smoke_spirits_bless_x_creatures()
    {
        var game = Start();
        var bears = new[] { Put(game, Bear, P1), Put(game, Bear, P1) };
        Landless(game, P0);
        Spell(game, "Smoke Spirits' Aid", (Color.Red, 3));
        Assert.Equal(bears.ToHashSet(), Tokens(game, 0).Select(x => x.AttachedTo.Value).ToHashSet());
        var life = Life(game, P1);
        game.Destroy(bears[0]);
        Settle(game);
        Assert.Equal((life - 1, 1), (Life(game, P1), Tokens(game, 0).Count(x => Is(game, x.Id, "Treasure"))));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Dog_umbra_guards_yours_and_binds_theirs(bool mine)
    {
        var game = Start();
        var bear = Put(game, Bear, mine ? P0 : P1);
        Wear(game, "Dog Umbra", P0, bear);
        Assert.Equal((mine, mine), (CanAttack(game, bear, mine ? P1 : P0), !Now(game, bear).Cant("Block")));
        game.Destroy(bear);
        Settle(game);
        Assert.Equal(mine ? Zone.Battlefield : Zone.Graveyard, In(game, bear));
    }

    [Theory]
    [InlineData("Wastes", true)]
    [InlineData("Forest", false)]
    public void Abstruse_appropriation_spends_colorless_as_any_color(string land, bool can)
    {
        var game = Start();
        var target = Put(game, Cards.Vanilla("Red Bear", "{R}{R}", 2, 2, "Bear"), P1);
        Landless(game, P0);
        Spell(game, "Abstruse Appropriation", (Color.White, 2), (Color.Black, 2));
        Assert.Equal(Zone.Exile, In(game, target));
        Mark(game, land, P0);
        Mark(game, land, P0);
        Assert.Equal(can, CanCast(game, target));
        if (!can)
            return;
        Cast(game, target);
        Assert.Equal((Zone.Battlefield, P0), (In(game, target), game.State.Object(target).Controller));
    }

    [Fact]
    public void The_brothers_war_makes_both_sides_attack()
    {
        var game = Start();
        var (mine, theirs) = (Put(game, Bear, P0), Put(game, Bear, P1));
        var war = Mark(game, "The Brothers' War", P0);
        Settle(game);
        game.Emit(new CountersChanged(war, "lore", 2 - Counters(game, war, "lore")));
        Settle(game);
        var must = typeof(Game).GetMethod("HadToAttack", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
        Assert.All(new[] { mine, theirs }, x => Assert.True((bool)must.Invoke(null, [game.State, x])));
    }

    [Theory]
    [InlineData(5, 3, 5, 0, true, false)]
    [InlineData(2, 6, 0, 6, false, true)]
    [InlineData(4, 4, 4, 4, false, false)]
    public void Wheel_of_misfortune_burns_the_highest(int mine, int theirs, int hurtsMe, int hurtsThem, bool iDraw, bool theyDraw)
    {
        var game = Start(new Says(mine), new Says(theirs));
        EmptyHand(game, P0);
        EmptyHand(game, P1);
        var life = (Life(game, P0), Life(game, P1));
        Spell(game, "Wheel of Misfortune", (Color.Red, 3));
        Assert.Equal((life.Item1 - hurtsMe, life.Item2 - hurtsThem), (Life(game, P0), Life(game, P1)));
        Assert.Equal((iDraw ? 7 : 0, theyDraw ? 7 : 0), (Hand(game), game.State.Player(P1).Hand.Count));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(0)]
    public void Widespread_panic_costs_a_card_for_a_shuffle_of_your_own(int whose)
    {
        var game = Start(new Eager(), new Aims(new PlayerId(whose)));
        Mark(game, "Widespread Panic", P0);
        var soldier = Mark(game, "Soldier of Fortune", P1);
        EmptyHand(game, P1);
        var card = Put(game, Bear, P1, Zone.Hand);
        game.Emit(new PriorityGiven(P1));
        Mana(game, (Color.Red, 0));
        game.Emit(new ManaAdded(P1, Color.Red, 1));
        game.Take(game.LegalActions(P1).OfType<ActivateAbility>().First(x => x.Source == soldier), P1);
        Settle(game);
        Assert.Equal(whose == 1 ? Zone.Library : Zone.Hand, In(game, card));
    }

    [Fact]
    public void Synthesis_pod_finds_the_next_mana_value()
    {
        var game = Start();
        Landless(game, P0);
        var pod = Mark(game, "Synthesis Pod", P0);
        var three = Top(game, Cards.Vanilla("Test Three", "{3}", 3, 3), P1);
        Top(game, Cards.Vanilla("Test One", "{1}", 1, 1), P1);
        var bear = Put(game, Bear, P0, Zone.Hand);
        Mana(game, (Color.Green, 2), (Color.Blue, 2));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == bear), P0);
        Activate(game, pod);
        Assert.Equal((Zone.Exile, Zone.Battlefield, P0), (In(game, bear), In(game, three), game.State.Object(three).Controller));
    }

    [Fact]
    public void Collision_of_realms_replaces_nontoken_creatures()
    {
        var game = Start();
        var mine = Put(game, Bear, P0);
        var tokenOnly = Put(game, Bear with { Name = "Token Bear", IsToken = true }, P1);
        var theirs = Top(game, Creature("Theirs", 3, 3), P1);
        Spell(game, "Collision of Realms", (Color.Red, 7));
        Assert.Equal(1, On(game, P0, x => x.Card.IsCreature));
        Assert.Equal((0, Zone.Library), (On(game, P1, x => x.Card.IsCreature), In(game, theirs)));
        Assert.NotEqual(Zone.Graveyard, In(game, mine));
        Assert.True(game.State.Object(tokenOnly) is not { Zone: Zone.Battlefield });
    }

    [Fact]
    public void Chefs_kiss_sends_the_spell_and_its_copy_elsewhere()
    {
        var game = Start(new Eager(), new Eager(face: true));
        var bolt = Put(game, Bolt, P1, Zone.Hand);
        game.Emit(new ManaAdded(P1, Color.Red, 1));
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == bolt), P1);
        var life = (Life(game, P0), Life(game, P1));
        Spell(game, "Chef's Kiss", (Color.Red, 3));
        Assert.Equal((life.Item1, life.Item2 - 6), (Life(game, P0), Life(game, P1)));
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 1)]
    public void Zabaz_adds_to_modular_only(bool zabaz, int counters)
    {
        var game = Start(new Fed("Ornithopter"));
        if (zabaz)
            Mark(game, "Zabaz, the Glimmerwasp", P0);
        var thopter = Mark(game, "Ornithopter", P0);
        var worker = Mark(game, "Arcbound Worker", P0);
        Settle(game);
        game.Destroy(worker);
        Settle(game);
        Assert.Equal((counters, 1), (Counters(game, thopter), game.State.LastKnownOf(worker)?.CountersOf("+1/+1") ?? 1));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Cunning_giant_hits_a_creature_instead(bool instead)
    {
        var game = Start(new Eager(yes: instead));
        var giant = Mark(game, "Cunning Giant", P0);
        var wall = Put(game, Creature("Wall", 0, 4), P1);
        var life = Life(game, P1);
        Attack(game, giant);
        game.Emit(new BlockersDeclared(P1, []));
        Clash(game);
        Assert.Equal((instead ? life : life - 4, instead ? Zone.Graveyard : Zone.Battlefield), (Life(game, P1), In(game, wall)));
    }

    [Fact]
    public void The_madcap_jester_plays_what_it_took()
    {
        var game = Start();
        Landless(game, P0);
        var jester = Mark(game, "The Madcap Jester", P0);
        var top = Top(game, Cards.Vanilla("Their Bear", "{W}{W}", 2, 2, "Bear"), P1);
        Attack(game, jester);
        Assert.Equal(Zone.Exile, In(game, top));
        game.Emit(new StepBegan(Step.Main2, P0));
        Mana(game, (Color.Black, 2));
        Assert.True(CanCast(game, top));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Dont_blink_shuffles_what_comes_from_exile(bool exiled)
    {
        var game = Start();
        Spell(game, "Don't Blink", (Color.Blue, 2));
        var bear = Put(game, Bear, P0, exiled ? Zone.Exile : Zone.Graveyard);
        game.MoveToZone(bear, Zone.Battlefield, P0);
        Settle(game);
        Assert.Equal(exiled ? Zone.Library : Zone.Battlefield, In(game, bear));
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(0, false)]
    public void Bewitching_leechcraft_untaps_for_a_counter(int counters, bool untaps)
    {
        var game = Start();
        var bear = Put(game, Bear, P1);
        if (counters > 0)
            game.Emit(new CountersChanged(bear, "+1/+1", counters));
        Wear(game, "Bewitching Leechcraft", P0, bear);
        Settle(game);
        if (!game.State.Object(bear).Tapped)
            game.Emit(new Tapped(bear));
        Untaps(game);
        Assert.Equal((!untaps, 0), (game.State.Object(bear).Tapped, Counters(game, bear)));
    }

    [Fact]
    public void Comeuppance_gives_each_source_its_own_back()
    {
        var game = Start();
        var (big, small) = (Put(game, Creature("Big", 5, 9), P1), Put(game, Creature("Small", 1, 9), P1));
        Spell(game, "Comeuppance", (Color.White, 4));
        var life = (Life(game, P0), Life(game, P1));
        Attack(game, big, small);
        game.Emit(new BlockersDeclared(P0, []));
        Clash(game);
        Assert.Equal((5, 1, life.Item1), (game.State.Object(big).Damage, game.State.Object(small).Damage, Life(game, P0)));
        var ring = Mark(game, "Sol Ring", P1);
        Hit(game, ring, P0, 3, combat: false);
        Assert.Equal((life.Item1, life.Item2 - 3), (Life(game, P0), Life(game, P1)));
    }

    [Theory]
    [InlineData("Bear", 3)]
    [InlineData("Keldon Marauders", 2)]
    public void Flesh_duplicate_vanishes(string name, int counters)
    {
        var game = Start(new Fed(name == "Bear" ? "Test Bear" : name));
        Put(game, name == "Bear" ? Bear : Named(name), P1);
        Settle(game);
        var copy = Enter(game, "Flesh Duplicate");
        Assert.Equal((name == "Bear" ? "Test Bear" : name, counters), (game.State.Object(copy).Card.Name, Counters(game, copy, "time")));
    }

    [Fact]
    public void Herigast_gives_emerge()
    {
        var game = Start(new Fed("Fodder"));
        Landless(game, P0);
        Mark(game, "Herigast, Erupting Nullkite", P0);
        var fodder = Put(game, Cards.Vanilla("Fodder", "{3}", 1, 1), P0);
        var big = Put(game, Cards.Vanilla("Big Thing", "{4}{G}", 5, 5), P0, Zone.Hand);
        Mana(game, (Color.Green, 2));
        var way = Assert.Single(Ways(game, big));
        game.Take(way, P0);
        Settle(game);
        Assert.Equal((Zone.Battlefield, Zone.Graveyard), (In(game, big), In(game, fodder)));
    }

    [Fact]
    public void Wand_of_wonder_casts_their_spell()
    {
        var game = Start(new Eager(face: true));
        var wand = Mark(game, "Wand of Wonder", P0);
        var bolt = Top(game, Bolt, P1);
        var above = Top(game, Bear, P1);
        var life = Life(game, P1);
        Use(game, wand, (Color.Red, 4));
        Assert.Equal((life - 3, Zone.Library, Zone.Graveyard), (Life(game, P1), In(game, above), In(game, bolt)));
    }

    [Fact]
    public void Ogre_battlecaster_recasts_a_spell()
    {
        var game = Start(new Eager(face: true));
        Landless(game, P0);
        var ogre = Mark(game, "Ogre Battlecaster", P0);
        var bolt = Put(game, Bolt, P0, Zone.Graveyard);
        Mana(game, (Color.Red, 3));
        var life = Life(game, P1);
        Attack(game, ogre);
        Assert.Equal((life - 3, Zone.Exile, 4), (Life(game, P1), In(game, bolt), Power(game, ogre)));
    }

    [Fact]
    public void Guff_rewrites_a_permanent_of_each_player()
    {
        var game = Start();
        var (mine, theirs) = (Put(game, Rock("My Rock", 2, "Artifact"), P0), Put(game, Rock("Their Rock", 2, "Artifact"), P1));
        Spell(game, "Guff Rewrites History", (Color.Red, 3));
        Assert.Equal((1, 1), (On(game, P0, x => !x.Card.IsLand), On(game, P1, x => !x.Card.IsLand)));
        Assert.True(In(game, mine) is Zone.Battlefield or Zone.Library && In(game, theirs) is Zone.Battlefield or Zone.Library);
    }
}
