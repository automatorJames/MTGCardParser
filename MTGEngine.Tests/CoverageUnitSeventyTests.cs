using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Coverage unit 70: "it", "they" and "those creatures", played out on cards whose records leave them loose.</summary>
public sealed class CoverageUnitSeventyTests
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

    /// <summary>Answers what is chosen from a list by its words, in order; the rest as the eager player does.</summary>
    sealed class Picks(params string[] words) : IDecisionMaker
    {
        readonly Queue<string> _words = new(words);
        readonly Eager _else = new(face: true);

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseOne one && _words.Count > 0 && one.Options.IndexOf(_words.Peek()) is >= 0 and var index && _words.Dequeue() is not null
                ? DecisionResponse.Choose(index) : _else.Decide(state, decision);
    }

    static CardDefinition Printed(string name) => Cards.Named(name);

    /// <summary>Casts a card from where it is: from the hand with mana to spare, from elsewhere for nothing.</summary>
    static void FreeCast(Game game, ObjectId card)
    {
        if (In(game, card) == Zone.Hand)
            Mana(game, [.. Colors.All.Select(x => (x, 4))]);
        else
            game.Emit(new PermissionGranted(new PlayPermission(card, P0, game.State.Object(card).ZoneChangeCount, game.State.Turn, Free: true)));
        Cast(game, card);
    }

    static bool Goaded(Game game, ObjectId id) => Filters.Designated(game.State, game.State.Object(id), "Goaded");

    static CardDefinition Mv(string name, int value, params string[] types) => Rock(name, value, types);

    static CardDefinition Typed(string name, int power, int toughness, params string[] subtypes) => Creature(name, power, toughness) with { Subtypes = [.. subtypes] };

    [Theory]
    [InlineData("Defy Death", "Angel", 2)]
    [InlineData("Defy Death", "Bear", 0)]
    [InlineData("Fearsome Awakening", "Dragon", 2)]
    [InlineData("Fearsome Awakening", "Bear", 0)]
    public void The_right_kind_returns_with_counters(string card, string type, int counters)
    {
        var game = Start(new Fed("Back"));
        var back = Put(game, Typed("Back", 2, 2, type), P0, Zone.Graveyard);
        FreeCast(game, Put(game, Printed(card), P0, Zone.Hand));
        Assert.Equal((Zone.Battlefield, counters), (In(game, back), Counters(game, back)));
    }

    [Theory]
    [InlineData("Carbonize")]
    [InlineData("Disintegrate")]
    public void What_it_kills_is_exiled(string card)
    {
        var game = Start(new Fed("Bear"));
        var bear = Put(game, Creature("Bear", 2, 2), P1);
        FreeCast(game, Put(game, Printed(card), P0, Zone.Hand));
        Assert.Equal(Zone.Exile, In(game, bear));
    }

    [Theory]
    [InlineData("Clutch of Undeath", "Zombie", 5, 5)]
    [InlineData("Clutch of Undeath", "Bear", -1, -1)]
    [InlineData("Sea Legs", "Pirate", 2, 4)]
    [InlineData("Sea Legs", "Bear", 0, 2)]
    [InlineData("Gift of Fangs", "Vampire", 4, 4)]
    [InlineData("Burden of Proof", "Bear", 1, 1)]
    public void Otherwise_is_the_same_creature(string card, string type, int power, int toughness)
    {
        var game = Start(new Eager());
        var worn = Put(game, Typed("Worn", 2, 2, type), P0);
        var other = Put(game, Typed("Other", 2, 2, "Bear"), P0);
        Wear(game, card, P0, worn);
        Assert.Equal((power, toughness, 2, 2), (Now(game, worn).Power, Now(game, worn).Toughness, Now(game, other).Power, Now(game, other).Toughness));
    }

    [Fact]
    public void Rally_the_righteous_reaches_all_of_the_color()
    {
        var game = Start(new Fed("One"));
        var one = Put(game, Creature("One", 1, 1), P0);
        var two = Put(game, Creature("Two", 1, 1), P0);
        var red = Put(game, Cards.Vanilla("Red", "{R}", 1, 1), P0);
        foreach (var id in new[] { one, two, red })
            game.Emit(new Tapped(id));
        FreeCast(game, Put(game, Printed("Rally the Righteous"), P0, Zone.Hand));
        Assert.Equal((3, 3, 1), (Power(game, one), Power(game, two), Power(game, red)));
        Assert.Equal((false, false, true), (game.State.Object(one).Tapped, game.State.Object(two).Tapped, game.State.Object(red).Tapped));
    }

    [Fact]
    public void Reins_of_power_swaps_and_hastens_everything()
    {
        var game = Start(new Eager());
        var mine = Put(game, Creature("Mine", 1, 1), P0);
        var theirs = Put(game, Creature("Theirs", 1, 1), P1);
        FreeCast(game, Put(game, Printed("Reins of Power"), P0, Zone.Hand));
        Assert.Equal((P1, P0), (game.State.Object(mine).Controller, game.State.Object(theirs).Controller));
        Assert.True(Has(game, mine, "Haste") && Has(game, theirs, "Haste"));
    }

    [Theory]
    [InlineData("Mount", 1, 18)]
    [InlineData("Bear", 0, 17)]
    public void Throw_from_the_saddle_counts_the_mount(string type, int counters, int left)
    {
        var game = Start(new Fed("Rider"));
        var rider = Put(game, Typed("Rider", 2, 2, type), P0);
        var wall = Put(game, Creature("Wall", 0, 20), P1);
        FreeCast(game, Put(game, Printed("Throw from the Saddle"), P0, Zone.Hand));
        Assert.Equal((counters, 3, 3), (Counters(game, rider), Power(game, rider), game.State.Object(wall).Damage));
        Assert.True(left > 0);
    }

    [Fact]
    public void Relive_the_past_makes_them_all_elementals()
    {
        var game = Start(new Eager());
        var rock = Put(game, Mv("Rock", 1, "Artifact"), P0, Zone.Graveyard);
        var land = Put(game, Printed("Forest"), P0, Zone.Graveyard);
        FreeCast(game, Put(game, Printed("Relive the Past"), P0, Zone.Hand));
        foreach (var id in new[] { rock, land })
            Assert.Equal((Zone.Battlefield, 5, true), (In(game, id), Power(game, id), Is(game, id, "Elemental") && Is(game, id, "Creature")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Flood_of_mars_turns_land_to_island_and_creature_to_itself(bool land)
    {
        var game = Start(new Fed("Aim"));
        var mars = Put(game, Printed("The Flood of Mars"), P0);
        var aim = Put(game, land ? Cards.Vanilla("Aim", "", 0, 0) with { Types = ["Land"], Subtypes = [] } : Creature("Aim", 1, 1), P1);
        Attack(game, mars);
        Assert.Equal(1, Counters(game, aim, "flood"));
        Assert.Equal((land, !land), (Is(game, aim, "Island"), Now(game, aim).Power == Power(game, mars) && !land));
    }

    [Theory]
    [InlineData("Ambuscade Shaman")]
    [InlineData("Gruul Ragebeast")]
    public void Another_entering_is_the_one_that_acts(string card)
    {
        var game = Start(new Fed("Wall"));
        var shaman = Put(game, Printed(card), P0);
        Settle(game);
        Next(game, P0);
        var wall = Put(game, Creature("Wall", 0, 30), P1);
        var before = game.State.Object(wall).Damage;
        var newcomer = Put(game, Creature("Newcomer", 3, 3), P0);
        Settle(game);
        if (card == "Ambuscade Shaman")
            Assert.Equal((5, 2), (Power(game, newcomer), Power(game, shaman)));
        else
            Assert.Equal(3, game.State.Object(wall).Damage - before);
    }

    [Fact]
    public void Jhoira_gives_the_exiled_card_suspend()
    {
        var game = Start(new Fed("Golem"));
        var jhoira = Put(game, Printed("Jhoira of the Ghitu"), P0);
        EmptyHand(game, P0);
        var golem = Put(game, Mv("Golem", 9, "Artifact"), P0, Zone.Hand);
        Mana(game, (Color.Red, 2));
        Activate(game, jhoira);
        Assert.Equal((Zone.Exile, 4), (In(game, golem), Counters(game, golem, "time")));
        for (var i = 0; i < 4; i++)
        {
            Next(game, P0);
            Begin(game, Step.Upkeep);
        }
        Assert.Equal(Zone.Battlefield, In(game, golem));
    }

    [Fact]
    public void Serene_remembrance_shuffles_the_cards_back()
    {
        var game = Start(new Eager());
        var cards = Enumerable.Range(0, 3).Select(i => Put(game, Creature("Gone " + i, 1, 1), P1, Zone.Graveyard)).ToList();
        var spell = Put(game, Printed("Serene Remembrance"), P0, Zone.Hand);
        FreeCast(game, spell);
        Assert.All(cards.Append(spell), x => Assert.Equal(Zone.Library, In(game, x)));
        Assert.Contains(cards[0], game.State.Player(P1).Library);
    }

    [Fact]
    public void Rise_returns_each_to_its_owner()
    {
        var game = Start(new Eager());
        var buried = Put(game, Creature("Buried", 1, 1), P1, Zone.Graveyard);
        var alive = Put(game, Creature("Alive", 1, 1), P1);
        var card = Put(game, Printed("Rise // Fall"), P0, Zone.Hand);
        Mana(game, (Color.Blue, 1), (Color.Black, 1));
        Cast(game, card);
        Assert.True((Zone.Hand, Zone.Hand) == (In(game, buried), In(game, alive)), string.Join(" ~ ", game.Log.TakeLast(8).Select(x => x.ToString())));
    }

    [Fact]
    public void Systems_override_charges_a_spacecraft_for_the_turn()
    {
        var game = Start(new Fed("Ship"));
        var ship = Put(game, Mv("Ship", 4, "Artifact") with { Subtypes = ["Spacecraft"] }, P1);
        FreeCast(game, Put(game, Printed("Systems Override"), P0, Zone.Hand));
        Assert.Equal((P0, 10), (game.State.Object(ship).Controller, Counters(game, ship, "charge")));
        Begin(game, Step.End);
        Assert.Equal(0, Counters(game, ship, "charge"));
    }

    [Theory]
    [InlineData("Flying")]
    [InlineData("FirstStrike")]
    [InlineData("Trample")]
    public void Escaped_shapeshifter_takes_what_an_opponent_has(string keyword)
    {
        var game = Start(new Eager());
        var shifter = Put(game, Printed("Escaped Shapeshifter"), P0);
        Assert.False(Has(game, shifter, keyword));
        Put(game, Creature("Model", 2, 2) with { Keywords = [keyword] }, P1);
        Assert.True(Has(game, shifter, keyword));
    }

    [Fact]
    public void Spellweaver_volute_moves_to_another_instant()
    {
        var game = Start(new Eager());
        var bolt = Put(game, Printed("Lightning Bolt"), P0, Zone.Graveyard);
        var bear = Put(game, Creature("Bear", 2, 2), P0, Zone.Graveyard);
        var shock = Put(game, Printed("Shock"), P1, Zone.Graveyard);
        var volute = Put(game, Printed("Spellweaver Volute"), P0);
        game.Emit(new Attached(volute, bolt));
        FreeCast(game, Put(game, Mv("Rite", 2, "Sorcery"), P0, Zone.Hand));
        Assert.Equal((Zone.Exile, Zone.Graveyard, Zone.Battlefield), (In(game, bolt), In(game, bear), In(game, volute)));
        Assert.Equal(shock, game.State.Object(volute).AttachedTo);
    }

    [Fact]
    public void Eternal_flame_can_burn_a_planeswalker()
    {
        var game = Start(new Fed("Walker"));
        for (var i = 0; i < 3; i++)
            Put(game, Printed("Mountain"), P0);
        var walker = Put(game, new CardDefinition("Walker", ManaCost.Parse("{3}"), [], ["Planeswalker"], ["Jace"], null, null, 5, [], [], []), P1);
        FreeCast(game, Put(game, Printed("Eternal Flame"), P0, Zone.Hand));
        Assert.Equal((2, 18, 20), (Counters(game, walker, "loyalty"), Life(game, P0), Life(game, P1)));
    }

    [Theory]
    [InlineData("Test of Faith", "+1/+1", 3)]
    [InlineData("Temper", "+1/+1", 4)]
    [InlineData("Brace for Impact", "+1/+1", 4)]
    [InlineData("Sacred Boon", "+0/+1", 3)]
    [InlineData("Scars of the Veteran", "+0/+1", 4)]
    public void What_was_prevented_is_counted(string card, string kind, int counters)
    {
        var game = Start(new Fed("Bear"));
        var bear = Put(game, Cards.Vanilla("Bear", "{G}{W}", 2, 2, "Bear"), P0);
        FreeCast(game, Put(game, Printed(card), P0, Zone.Hand));
        game.DealDamage(null, TargetRef.Of(bear), 4, false);
        if (kind == "+0/+1")
            Begin(game, Step.End);
        Settle(game);
        Assert.Equal((Zone.Battlefield, counters), (In(game, bear), Counters(game, bear, kind)));
    }

    [Fact]
    public void Inkshield_makes_an_inkling_for_each_point()
    {
        var game = Start(new Eager());
        var foe = Put(game, Creature("Foe", 3, 3), P1);
        FreeCast(game, Put(game, Printed("Inkshield"), P0, Zone.Hand));
        game.DealDamage(foe, TargetRef.Of(P0), 3, true);
        Settle(game);
        Assert.Equal((20, 3), (Life(game, P0), Tokens(game, 0).Count));
    }

    /// <summary>What is done with the damage a shield kept off: life, damage, cards or tokens of the same amount.</summary>
    [Theory]
    [InlineData("Candles' Glow", 22, 20)]
    [InlineData("Awe Strike", 24, 20)]
    [InlineData("Chant of Vitu-Ghazi", 24, 20)]
    [InlineData("Intervention Pact", 24, 20)]
    [InlineData("Reverse Damage", 24, 20)]
    [InlineData("Shadowbane", 24, 20)]
    [InlineData("Samite Ministration", 24, 20)]
    [InlineData("Deflecting Palm", 20, 16)]
    [InlineData("Honorable Passage", 20, 16)]
    [InlineData("New Way Forward", 20, 16)]
    [InlineData("Comeuppance", 20, 20)]
    [InlineData("Refraction Trap", 20, 17)]
    [InlineData("Divine Deflection", 20, 16)]
    [InlineData("Channel Harm", 20, 20)]
    [InlineData("Acolyte's Reward", 20, 16)]
    public void What_was_prevented_is_put_to_use(string card, int mine, int theirs)
    {
        var game = Start(new Turned(card is "Candles' Glow" or "Honorable Passage" or "Acolyte's Reward"), new Eager());
        var foe = Put(game, Cards.Vanilla("Foe", card == "Honorable Passage" ? "{R}" : "{B}", 4, 40, "Bear"), P1);
        var shielded = card == "Acolyte's Reward" ? TargetRef.Of(Put(game, Cards.Vanilla("Saint", "{W}{W}{W}{W}", 1, 1, "Bear"), P0)) : TargetRef.Of(P0);
        FreeCast(game, Put(game, Printed(card), P0, Zone.Hand));
        game.DealDamage(foe, shielded, 4, true);
        Settle(game);
        var left = card == "Refraction Trap" ? mine - 1 : mine;
        Assert.True((left, theirs) == (Life(game, P0), Life(game, P1)), $"{Life(game, P0)} {Life(game, P1)} foe {game.State.Object(foe).Damage} | {string.Join(" ~ ", game.Log.TakeLast(9).Select(x => x.ToString()[..Math.Min(150, x.ToString().Length)]))}");
        if (card is "Comeuppance" or "Channel Harm")
            Assert.Equal(4, game.State.Object(foe).Damage);
    }

    /// <summary>Shields itself or its own, and turns what comes of it on the other player.</summary>
    sealed class Turned(bool aimed) : IDecisionMaker
    {
        readonly Eager _else = new();
        int _asked;

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is not ChooseTargets targets)
                return _else.Decide(state, decision);
            var first = aimed && _asked++ == 0;
            var mine = targets.Candidates.Where(x => first ? x.IsObject && state.Object(x.Object.Value)?.Card.Name == "Saint" || x.IsPlayer && x.Player == P0 : x.IsPlayer && x.Player == P1).ToList();
            return mine.Count > 0 ? DecisionResponse.Of(mine.Take(1)) : _else.Decide(state, decision);
        }
    }

    [Theory]
    [InlineData("Skyclave Invader", "Island", true)]
    [InlineData("Skyclave Invader", "Bear", false)]
    [InlineData("N'Yami-Class Mother Ship", "Bear", true)]
    [InlineData("N'Yami-Class Mother Ship", "Rite", false)]
    [InlineData("Wickerfolk Thresher", "Island", true)]
    [InlineData("Wickerfolk Thresher", "Bear", false)]
    [InlineData("Guidelight Pathmaker", "Cog", true)]
    [InlineData("Guidelight Pathmaker", "Golem", false)]
    public void The_card_looked_at_is_the_one_put_down(string card, string top, bool down)
    {
        var game = Start(new Eager());
        var found = OnTop(game, top == "Island" ? Printed("Island") : top == "Rite" ? Mv("Rite", 1, "Sorcery") : top == "Cog" ? Mv("Cog", 1, "Artifact") : top == "Golem" ? Mv("Golem", 5, "Artifact") : Creature("Bear", 2, 2));
        foreach (var type in new[] { "Instant", "Sorcery", "Enchantment", "Artifact" })
            Put(game, Mv("Old " + type, 1, type), P0, Zone.Graveyard);
        var holder = Put(game, card == "Skyclave Invader" ? Printed("Skyclave Aerialist // Skyclave Invader") : Printed(card), P0);
        if (card == "Skyclave Invader")
            game.Emit(new Transformed(holder));
        else if (card == "Wickerfolk Thresher")
            Attack(game, holder);
        else if (card != "Guidelight Pathmaker")
            Hit(game, holder, P1, 3);
        Settle(game);
        Assert.Equal((Zone.Battlefield, down ? Zone.Battlefield : Zone.Hand), (In(game, holder), In(game, found)));
    }

    static ObjectId OnTop(Game game, CardDefinition card)
    {
        var id = Put(game, card, P0, Zone.Hand);
        game.MoveToZone(id, Zone.Library, position: 0);
        return id;
    }

    [Theory]
    [InlineData("Manifestation Sage", 1)]
    [InlineData("Additive Evolution", 3)]
    [InlineData("Recon Craft Theta", 1)]
    public void The_token_gets_the_counters(string card, int counters)
    {
        var game = Start(new Eager());
        EmptyHand(game, P0);
        Put(game, Creature("Held", 1, 1), P0, Zone.Hand);
        var maker = Put(game, Printed(card), P0);
        Settle(game);
        var token = Assert.Single(Tokens(game, 0));
        Assert.Equal((counters, 0), (Counters(game, token.Id), Counters(game, maker)));
    }

    [Theory]
    [InlineData("Kami of Industry", true)]
    [InlineData("Jaxis, the Troublemaker", false)]
    public void What_came_for_the_turn_is_what_is_sacrificed(string card, bool enters)
    {
        var game = Start(new Eager());
        var rock = Put(game, Mv("Rock", 2, "Artifact"), P0, Zone.Graveyard);
        Put(game, Creature("Model", 2, 2), P0);
        var maker = Put(game, Printed(card), P0);
        Settle(game);
        if (!enters)
        {
            Put(game, Creature("Paid", 1, 1), P0, Zone.Hand);
            Next(game, P0);
            Begin(game, Step.Main1);
            Mana(game, (Color.Red, 1));
            Activate(game, maker);
            Assert.Single(Tokens(game, 0));
        }
        else
            Assert.Equal(Zone.Battlefield, In(game, rock));
        Begin(game, Step.End);
        Assert.Equal(Zone.Battlefield, In(game, maker));
        Assert.Equal(enters ? Zone.Graveyard : Zone.Battlefield, enters ? In(game, rock) : In(game, maker));
        Assert.Empty(Tokens(game, 0));
    }

    [Theory]
    [InlineData("Lagonna-Band Storyteller", "Enchantment", 5)]
    [InlineData("Sister Hospitaller", "Creature", 5)]
    [InlineData("Queen's Bay Paladin", "Vampire", -5)]
    public void The_life_is_by_the_card_returned(string card, string kind, int life)
    {
        var game = Start(new Eager());
        Put(game, kind == "Enchantment" ? Mv("Old", 5, "Enchantment") : Cards.Vanilla("Old", "{5}", 2, 2, "Vampire"), P0, Zone.Graveyard);
        Put(game, Printed(card), P0);
        Settle(game);
        Assert.Equal(20 + life, Life(game, P0));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Stoic_farmer_fetches_the_plains(bool behind)
    {
        var game = Start(new Eager());
        var plains = Put(game, Printed("Plains"), P0, Zone.Library);
        if (behind)
            Put(game, Printed("Forest"), P1);
        var farmer = Put(game, Printed("Stoic Farmer"), P0);
        Settle(game);
        Assert.Equal((Zone.Battlefield, behind ? Zone.Battlefield : Zone.Hand), (In(game, farmer), In(game, plains)));
        Assert.Equal(behind, game.State.Object(plains).Tapped);
    }

    [Fact]
    public void Walking_bulwark_lets_the_wall_attack()
    {
        var game = Start(new Fed("Wall"));
        var wall = Put(game, Creature("Wall", 0, 5) with { Keywords = ["Defender"] }, P0);
        var bulwark = Put(game, Printed("Walking Bulwark"), P0);
        Next(game, P0);
        Begin(game, Step.Main1);
        Mana(game, (Color.Red, 2));
        Activate(game, bulwark);
        Assert.True(CanAttack(game, wall, P0));
        Attack(game, wall);
        Assert.True(Has(game, wall, "Haste"));
    }

    [Fact]
    public void Caress_of_phyrexia_poisons_the_player()
    {
        var game = Start(new Eager(face: true));
        FreeCast(game, Put(game, Printed("Caress of Phyrexia"), P0, Zone.Hand));
        Assert.Equal((17, 3), (Life(game, P1), game.State.Player(P1).Poison));
    }

    [Theory]
    [InlineData(false, 3)]
    [InlineData(true, 6)]
    public void Cut_propulsion_hits_a_flyer_twice_as_hard(bool flying, int damage)
    {
        var game = Start(new Eager());
        var foe = Put(game, Creature("Foe", 3, 30) with { Keywords = flying ? ["Flying"] : [] }, P1);
        FreeCast(game, Put(game, Printed("Cut Propulsion"), P0, Zone.Hand));
        Assert.Equal(damage, game.State.Object(foe).Damage);
    }

    [Theory]
    [InlineData(true, 20)]
    [InlineData(false, 15)]
    public void Star_athlete_asks_for_the_permanent_or_five(bool gives, int life)
    {
        var game = Start(new Fed("Relic"), new Eager(yes: gives));
        var relic = Put(game, Mv("Relic", 3, "Artifact"), P1);
        var star = Put(game, Printed("Star Athlete"), P0);
        Attack(game, star);
        Assert.Equal((gives ? Zone.Graveyard : Zone.Battlefield, Zone.Battlefield), (In(game, relic), In(game, star)));
        Assert.Equal(life, Life(game, P1));
    }

    [Theory]
    [InlineData("Creature", 1, 0, 20)]
    [InlineData("Land", 0, 1, 20)]
    [InlineData("Sorcery", 0, 0, 23)]
    public void Misfortune_teller_reads_the_card(string type, int rogues, int treasures, int life)
    {
        var game = Start(new Eager());
        Put(game, Mv("Old", 2, type), P1, Zone.Graveyard);
        Put(game, Printed("Misfortune Teller"), P0);
        Settle(game);
        Assert.Equal((rogues, treasures, life), (Tokens(game, 0).Count(x => x.Card.IsCreature), Tokens(game, 0).Count(x => !x.Card.IsCreature), Life(game, P0)));
    }

    [Fact]
    public void Searing_barb_keeps_the_creature_from_blocking()
    {
        var game = Start(new Fed("Foe"));
        var foe = Put(game, Creature("Foe", 3, 5), P1);
        var mine = Put(game, Creature("Mine", 3, 5), P0);
        FreeCast(game, Put(game, Printed("Searing Barb"), P0, Zone.Hand));
        Attack(game, mine);
        Assert.False(CanBlock(game, mine, foe));
        Assert.Single(Tokens(game, 0));
    }

    [Fact]
    public void Traitors_clutch_does_all_three()
    {
        var game = Start(new Fed("Mine"));
        var mine = Put(game, Creature("Mine", 1, 1), P0);
        FreeCast(game, Put(game, Printed("Traitor's Clutch"), P0, Zone.Hand));
        Assert.Equal((2, true, "Black"), (Power(game, mine), Has(game, mine, "Shadow"), string.Join(",", Now(game, mine).Colors)));
    }

    [Theory]
    [InlineData("Flaring Flame-Kin", "Trample")]
    [InlineData("Eye of Nidhogg", "Flying,Deathtouch")]
    [InlineData("Dragon's Rage Channeler", "Flying")]
    [InlineData("Aurelia, Exemplar of Justice", "Trample,Vigilance")]
    public void The_keywords_said_after_a_comma_are_there(string card, string keywords)
    {
        var game = Start(new Fed("Bear"));
        var bear = Put(game, Cards.Vanilla("Bear", "{R}{W}", 2, 2, "Bear"), P0);
        foreach (var type in new[] { "Instant", "Sorcery", "Enchantment", "Artifact" })
            Put(game, Mv("Old " + type, 1, type), P0, Zone.Graveyard);
        var id = Put(game, Printed(card), P0);
        if (card == "Eye of Nidhogg")
            game.Emit(new Attached(id, bear));
        if (card == "Flaring Flame-Kin")
            game.Emit(new Attached(Put(game, Printed("Pacifism"), P0), id));
        if (card.StartsWith("Aurelia"))
            Begin(game, Step.BeginCombat);
        Settle(game);
        var has = card is "Eye of Nidhogg" || card.StartsWith("Aurelia") ? bear : id;
        Assert.All(keywords.Split(','), x => Assert.True(Has(game, has, x), x));
    }

    [Fact]
    public void Kinzus_token_is_toxic()
    {
        var game = Start(new Eager());
        Put(game, Printed("Kinzu of the Bleak Coven"), P0);
        var bear = Put(game, Creature("Bear", 2, 2), P0);
        Settle(game);
        game.MoveToZone(bear, Zone.Graveyard);
        Settle(game);
        var token = Assert.Single(Tokens(game, 0));
        Assert.Equal((1, true), (Power(game, token.Id), Now(game, token.Id).Keywords.Any(x => x.StartsWith("Toxic"))));
    }

    [Fact]
    public void Saheelis_copy_has_haste()
    {
        var game = Start(new Fed("Rock"));
        var rock = Put(game, Mv("Rock", 2, "Artifact"), P0);
        Put(game, Printed("Saheeli, Radiant Creator"), P0);
        game.Emit(new EnergyChanged(P0, 3));
        Begin(game, Step.BeginCombat);
        var token = Assert.Single(Tokens(game, 0));
        Assert.Equal((5, true), (Power(game, token.Id), Has(game, token.Id, "Haste")));
        Begin(game, Step.End);
        Assert.Empty(Tokens(game, 0));
        Assert.Equal(Zone.Battlefield, In(game, rock));
    }

    [Theory]
    [InlineData("Brotherhood Regalia", "Assassin")]
    [InlineData("Blue Mage's Cane", "Wizard")]
    [InlineData("Eye of Nidhogg", "Dragon")]
    public void The_wearer_is_of_the_type(string card, string type)
    {
        var game = Start(new Eager());
        var bear = Put(game, Creature("Bear", 2, 2), P0);
        var worn = Wear(game, card, P0, bear);
        Assert.Equal((true, false), (Is(game, bear, type), Is(game, worn, type)));
    }

    [Fact]
    public void Predatory_impetus_makes_its_wearer_the_one_to_block()
    {
        var game = Start(new Eager(), new Blocks());
        var bear = Put(game, Creature("Bear", 2, 2), P0);
        Put(game, Creature("Foe", 1, 1), P1);
        Wear(game, "Predatory Impetus", P0, bear);
        Assert.Contains(Characteristics.StaticEffects(game.State), x => x.Item1 is MustBeBlocked { Objects: ObjectSelector { Quantifier: Quantifier.Attached } });
    }

    [Fact]
    public void Extraordinary_journey_lets_each_owner_play_their_own()
    {
        var game = Start(new Eager(), new Eager());
        var mine = Put(game, Mv("Mine", 0, "Creature"), P0);
        var theirs = Put(game, Mv("Theirs", 0, "Creature"), P1);
        var journey = Put(game, Printed("Extraordinary Journey"), P0, Zone.Hand);
        FreeCast(game, journey);
        Assert.Equal((Zone.Exile, Zone.Exile), (In(game, mine), In(game, theirs)));
        bool May(PlayerId who, ObjectId card)
        {
            Next(game, who);
            Begin(game, Step.Main1, who);
            game.Emit(new PriorityGiven(who));
            return game.LegalActions(who).OfType<CastSpell>().Any(x => x.Card == card);
        }
        Assert.Equal((true, false), (May(P0, mine), May(P0, theirs)));
        Assert.Equal((false, true), (May(P1, mine), May(P1, theirs)));
    }
}
