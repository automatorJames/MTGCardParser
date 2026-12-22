using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Coverage unit 56: sides taken, combats limited, permissions used, and creatures that had to attack.</summary>
public sealed class CoverageUnitFiftySixTests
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

    [Fact]
    public void Territorial_hellkite_attacks_every_other_combat()
    {
        var game = Start();
        var kite = Mark(game, "Territorial Hellkite", P0);
        Begin(game, Step.BeginCombat, P0);
        Assert.False(game.State.Object(kite).Tapped);
        Assert.True(Now(game, kite).Cant("MustAttack"));
        Raid(game, kite);
        game.Emit(new Untapped(kite));
        Next(game, P1);
        Begin(game, Step.BeginCombat, P1);
        Assert.False(game.State.Object(kite).Tapped);
        Next(game, P0);
        Begin(game, Step.BeginCombat, P0);
        Assert.True(game.State.Object(kite).Tapped);
        game.Emit(new Untapped(kite));
        Next(game, P0);
        Begin(game, Step.BeginCombat, P0);
        Assert.False(game.State.Object(kite).Tapped);
    }

    [Fact]
    public void Last_night_together_lets_only_the_chosen_attack_in_its_combat()
    {
        var game = Start();
        var bears = Enumerable.Range(0, 3).Select(_ => Put(game, Bear, P0)).ToList();
        Spell(game, "Last Night Together", (Color.Red, 3), (Color.Green, 2));
        var chosen = bears.Where(x => Power(game, x) == 4).ToList();
        Assert.Equal(2, chosen.Count);
        var other = bears.Except(chosen).Single();
        Begin(game, Step.BeginCombat, P0);
        Begin(game, Step.DeclareAttackers, P0);
        Assert.Equal((true, true, false), (CanAttack(game, chosen[0], P1), CanAttack(game, chosen[1], P1), CanAttack(game, other, P1)));
        game.Emit(new CombatEnded());
        Begin(game, Step.BeginCombat, P0);
        Assert.True(CanAttack(game, other, P1));
    }

    [Fact]
    public void Overclocked_electromancer_gets_energy_for_the_excess()
    {
        var game = Start();
        var mancer = Mark(game, "Overclocked Electromancer", P0);
        var bear = Put(game, Bear, P1);
        game.DealDamage(mancer, TargetRef.Of(bear), 5, true);
        Settle(game);
        Assert.Equal(3, game.State.Player(P0).Energy);
        var other = Put(game, Bear, P1);
        game.DealDamage(mancer, TargetRef.Of(other), 1, true);
        Settle(game);
        Assert.Equal(3, game.State.Player(P0).Energy);
    }

    [Fact]
    public void Hulkling_copies_but_stays_himself()
    {
        var game = Start(new Eager());
        var hulkling = Mark(game, "Hulkling, Young Avenger", P0);
        var giant = Put(game, Named("Serra Angel"), P1);
        Buy(game, Rock("Rock", 1, "Artifact"), 1);
        var now = Now(game, hulkling);
        Assert.Equal(("Hulkling, Young Avenger", 4, 4), (game.State.Object(hulkling).Card.Name, now.Power, now.Toughness));
        Assert.True(Has(game, hulkling, "Vigilance") && Has(game, hulkling, "Flying") && Is(game, hulkling, "Angel"));
        game.MoveToZone(giant, Zone.Exile);
        Put(game, Named("Giant Spider"), P1);
        Buy(game, Rock("Rock", 1, "Artifact"), 1);
        Assert.True(Has(game, hulkling, "Reach"));
        Next(game, P1);
        Assert.False(Has(game, hulkling, "Reach"));
        Assert.False(Is(game, hulkling, "Spider"));
    }

    [Fact]
    public void Ripples_of_potential_phases_out_what_got_a_counter()
    {
        var game = Start(new Eager());
        var (counted, plain, theirs) = (Put(game, Bear, P0), Put(game, Bear, P0), Put(game, Bear, P1));
        game.Emit(new CountersChanged(counted, "+1/+1", 1));
        game.Emit(new CountersChanged(theirs, "+1/+1", 1));
        Spell(game, "Ripples of Potential", (Color.Blue, 2));
        Assert.Equal((2, 2), (Counters(game, counted), Counters(game, theirs)));
        Assert.Equal((true, false, false), (game.State.Object(counted).PhasedOut, game.State.Object(plain).PhasedOut, game.State.Object(theirs).PhasedOut));
    }

    [Theory]
    [InlineData("war", "peace", 5, 2, 2, 5)]
    [InlineData("peace", "peace", 2, 5, 2, 5)]
    [InlineData("war", "war", 5, 2, 5, 2)]
    public void Archangel_of_strife_strengthens_each_side_as_it_chose(string mine, string yours, int p, int t, int p1, int t1)
    {
        var game = Start(new Named_(mine), new Named_(yours));
        Enter(game, "Archangel of Strife");
        var (own, theirs) = (Put(game, Bear, P0), Put(game, Bear, P1));
        Assert.Equal((p, t), (Now(game, own).Power, Now(game, own).Toughness));
        Assert.Equal((p1, t1), (Now(game, theirs).Power, Now(game, theirs).Toughness));
    }

    [Fact]
    public void Sin_takes_counters_as_it_enters()
    {
        var game = Start(new Eager());
        var (own, theirs) = (Put(game, Bear, P0), Put(game, Bear, P1));
        game.Emit(new CountersChanged(own, "+1/+1", 1));
        game.Emit(new CountersChanged(theirs, "+1/+1", 2));
        var sin = Enter(game, "Sin, Unending Cataclysm");
        Assert.Equal((0, 0, 6), (Counters(game, own), Counters(game, theirs), Counters(game, sin)));
    }

    [Theory]
    [InlineData(true, true, 17)]
    [InlineData(true, false, 20)]
    [InlineData(false, true, 20)]
    public void Mysterious_stranger_copies_one_of_two(bool mine, bool theirs, int life)
    {
        var game = Start(new Eager(face: true));
        var own = Put(game, Named("Lava Spike"), P0, Zone.Graveyard);
        var other = Put(game, Named("Lava Spike"), P1, Zone.Graveyard);
        if (!mine)
            game.MoveToZone(own, Zone.Library);
        if (!theirs)
            game.MoveToZone(other, Zone.Library);
        Enter(game, "Mysterious Stranger");
        Assert.Equal(life, Life(game, P1));
        Assert.Equal((mine ? Zone.Exile : Zone.Library, theirs ? Zone.Exile : Zone.Library), (In(game, own), In(game, other)));
    }

    [Theory]
    [InlineData(4, 1)]
    [InlineData(3, 0)]
    public void Aradesh_doubles_the_strikes_of_what_enlisted(int power, int drawn)
    {
        var game = Start();
        Mark(game, "Aradesh, the Founder", P0);
        var (soldier, helper) = (Put(game, Creature("Soldier", power, 3), P0), Put(game, Bear, P0));
        var before = Hand(game);
        game.Emit(new KeywordActionTaken("Enlisted", P0, soldier, helper));
        Settle(game);
        Assert.True(Has(game, soldier, "DoubleStrike"));
        Assert.Equal(drawn, Hand(game) - before);
    }

    [Fact]
    public void Second_city_pays_for_the_second_spell()
    {
        var game = Start();
        var city = Mark(game, "Second City", P0);
        foreach (var land in game.State.Battlefield.Where(x => x.Card.IsLand && x.Id != city && x.Controller == P0).ToList())
            game.MoveToZone(land.Id, Zone.Exile);
        var (first, second) = (Put(game, Of("One", "{R}", "Artifact"), P0, Zone.Hand), Put(game, Of("Two", "{R}", "Artifact"), P0, Zone.Hand));
        Assert.False(CanCast(game, first));
        Buy(game, Of("Free", "{1}", "Artifact"), 1);
        Assert.True(CanCast(game, second));
        Cast(game, second);
        var pizza = Tokens(game, 0).Single();
        Assert.Equal("Deep Dish Pizza", pizza.Card.Name);
        Use(game, pizza.Id, (Color.Red, 3));
        Assert.Equal(23, Life(game, P0));
    }

    [Fact]
    public void Professor_hojo_draws_once_and_makes_the_first_cheaper()
    {
        var game = Start(new Fed("Test Bear"));
        Mark(game, "Professor Hojo", P0);
        var bear = Put(game, Bear, P0);
        var equipment = Mark(game, "Loxodon Warhammer", P0);
        foreach (var land in game.State.Battlefield.Where(x => x.Card.IsLand && x.Controller == P0).ToList())
            game.MoveToZone(land.Id, Zone.Exile);
        var before = Hand(game);
        game.Emit(new PoolEmptied(P0));
        game.Emit(new ManaAdded(P0, Color.Red, 1));
        Activate(game, equipment);
        Assert.Equal(1, Hand(game) - before);
        game.Emit(new ManaAdded(P0, Color.Red, 2));
        Assert.Empty(Abilities(game, equipment));
        game.Emit(new ManaAdded(P0, Color.Red, 1));
        Activate(game, equipment);
        Assert.Equal(1, Hand(game) - before);
    }

    [Fact]
    public void The_fourth_doctor_feeds_you_once_a_turn()
    {
        var game = Start();
        Mark(game, "The Fourth Doctor", P0);
        var plain = Top(game, Bear, P0);
        Mana(game, (Color.Green, 8));
        Assert.False(CanCast(game, plain));
        var second = Top(game, Of("Relic", "{1}", "Artifact"), P0);
        var first = Top(game, Of("Relic", "{1}", "Artifact"), P0);
        Cast(game, first);
        Assert.Equal((Zone.Battlefield, 1), (In(game, first), Tokens(game, 0).Count));
        Mana(game, (Color.Green, 8));
        Assert.False(CanCast(game, second));
        Buy(game, Of("Relic", "{1}", "Artifact"), 1);
        Assert.Single(Tokens(game, 0));
    }

    [Fact]
    public void The_eighth_doctor_exiles_what_it_brought_back()
    {
        var game = Start();
        Mark(game, "The Eighth Doctor", P0);
        var (relic, second, plain) = (Put(game, Of("Relic", "{1}", "Artifact"), P0, Zone.Graveyard), Put(game, Of("Relic", "{1}", "Artifact"), P0, Zone.Graveyard), Put(game, Bear, P0, Zone.Graveyard));
        Mana(game, (Color.Green, 8));
        Assert.False(CanCast(game, plain));
        Cast(game, relic);
        Mana(game, (Color.Green, 8));
        Assert.False(CanCast(game, second));
        Assert.Equal(Zone.Battlefield, In(game, relic));
        game.MoveToZone(relic, Zone.Graveyard);
        Assert.Equal(Zone.Exile, In(game, relic));
        var own = Buy(game, Of("Relic", "{1}", "Artifact"), 1);
        game.MoveToZone(own, Zone.Graveyard);
        Assert.Equal(Zone.Graveyard, In(game, own));
    }

    [Fact]
    public void The_eighth_doctor_exiles_the_land_too()
    {
        var game = Start();
        Mark(game, "The Eighth Doctor", P0);
        var land = Put(game, Of("Ruin", "", "Land") with { Supertypes = ["Legendary"] }, P0, Zone.Graveyard);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<PlayLand>().First(x => x.Card == land), P0);
        Settle(game);
        Assert.Equal(Zone.Battlefield, In(game, land));
        game.MoveToZone(land, Zone.Graveyard);
        Assert.Equal(Zone.Exile, In(game, land));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Serra_paragons_gift_outlives_her(bool land)
    {
        var game = Start();
        var paragon = Mark(game, "Serra Paragon", P0);
        var card = Put(game, land ? Named("Forest") : Of("Relic", "{1}", "Artifact"), P0, Zone.Graveyard);
        if (land)
        {
            game.Emit(new PriorityGiven(P0));
            game.Take(game.LegalActions(P0).OfType<PlayLand>().First(x => x.Card == card), P0);
        }
        else
        {
            Mana(game, (Color.Green, 1));
            Cast(game, card);
        }
        game.MoveToZone(paragon, Zone.Exile);
        Settle(game);
        game.MoveToZone(card, Zone.Graveyard);
        Settle(game);
        Assert.Equal((Zone.Exile, 22), (In(game, card), Life(game, P0)));
    }

    [Fact]
    public void Spirit_of_resilience_becomes_what_left()
    {
        var game = Start(new Eager());
        var spirit = Mark(game, "Spirit of Resilience", P0);
        var (bolt, angel) = (Put(game, Bolt, P0, Zone.Graveyard), Put(game, Named("Serra Angel"), P0, Zone.Graveyard));
        game.MoveToZone(bolt, Zone.Exile);
        Settle(game);
        Assert.Equal(("Spirit of Resilience", 1), (game.State.Object(spirit).Card.Name, Counters(game, spirit)));
        game.MoveToZone(angel, Zone.Exile);
        Settle(game);
        Assert.True(Has(game, spirit, "Flying"));
        Assert.Equal((2, 6), (Counters(game, spirit), Power(game, spirit)));
        Next(game, P1);
        Assert.False(Has(game, spirit, "Flying"));
    }

    [Fact]
    public void Liberated_livestock_dresses_its_tokens()
    {
        var game = Start(new Eager());
        var livestock = Mark(game, "Liberated Livestock", P0);
        EmptyHand(game, P0);
        var (held, buried) = (Put(game, Named("Holy Strength"), P0, Zone.Hand), Put(game, Named("Holy Strength"), P0, Zone.Graveyard));
        game.MoveToZone(livestock, Zone.Graveyard);
        Settle(game);
        var made = Tokens(game, 0);
        Assert.Equal(3, made.Count);
        Assert.Equal((Zone.Battlefield, Zone.Battlefield), (In(game, held), In(game, buried)));
        Assert.Equal(2, new[] { held, buried }.Select(x => game.State.Object(x).AttachedTo).Distinct().Count(x => made.Any(m => m.Id == x)));
    }

    [Theory]
    [InlineData(2, true)]
    [InlineData(1, false)]
    public void Quantum_reduction_has_flash_with_teamwork(int power, bool can)
    {
        var game = Start(new Eager(yes: false));
        var helper = Put(game, Creature("Helper", power, 2), P0);
        var target = Put(game, Named("Serra Angel"), P1);
        var card = Put(game, Named("Quantum Reduction"), P0, Zone.Hand);
        Next(game, P1);
        game.Emit(new StepBegan(Step.Main1, P1));
        Mana(game, (Color.Blue, 2));
        game.Emit(new PriorityGiven(P0));
        Assert.Equal(can, game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card));
        if (!can)
            return;
        Cast(game, card);
        Assert.True(game.State.Object(helper).Tapped);
        Assert.Equal(-1, Power(game, target));
        Assert.False(Has(game, target, "Flying"));
    }

    [Theory]
    [InlineData("land", true, false)]
    [InlineData("land", false, true)]
    [InlineData("nonland", true, true)]
    [InlineData("nonland", false, false)]
    public void Gollum_slips_by_a_wrong_guess(string said, bool guess, bool fooled)
    {
        var game = Start(new Named_(said), new Eager(yes: guess));
        Top(game, Named("Forest"), P0);
        Top(game, Named("Forest"), P0);
        var gollum = Mark(game, "Gollum, Scheming Guide", P0);
        var before = Hand(game);
        Raid(game, gollum);
        Assert.Equal((fooled, fooled ? 1 : 0), (game.State.Object(gollum).Attacking, Hand(game) - before));
        Assert.Equal(fooled, Now(game, gollum).Cant("BeBlocked"));
    }

    [Fact]
    public void Kosei_needs_all_three()
    {
        var game = Start();
        var kosei = Mark(game, "Kosei, Penitent Warlord", P0);
        Wear(game, "Holy Strength", P0, kosei);
        Wear(game, "Loxodon Warhammer", P0, kosei);
        var before = Hand(game);
        Hit(game, kosei, P1, 2);
        Assert.Equal(0, Hand(game) - before);
        game.Emit(new CountersChanged(kosei, "charge", 1));
        Hit(game, kosei, P1, 2);
        Assert.Equal(2, Hand(game) - before);
    }

    [Fact]
    public void Harold_and_bob_grow_on_a_forest()
    {
        var game = Start();
        var harold = Mark(game, "Harold and Bob, First Numens", P0);
        foreach (var land in game.State.Battlefield.Where(x => x.Card.IsLand && x.Controller == P0).ToList())
            game.MoveToZone(land.Id, Zone.Exile);
        var forest = Put(game, Named("Forest"), P0);
        game.MoveToZone(harold, Zone.Graveyard);
        Settle(game);
        Assert.Equal((Zone.Battlefield, (ObjectId?)forest), (In(game, harold), game.State.Object(harold).AttachedTo));
        Assert.True(Is(game, harold, "Aura") && !Is(game, harold, "Creature") && !Has(game, harold, "Reach"));
        Assert.Contains(Now(game, forest).Abilities, x => x is MTGRulesIR.Model.ActivatedAbility);
        game.MoveToZone(harold, Zone.Graveyard);
        Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, harold));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Firkraag_profits_from_the_goaded(bool goaded)
    {
        var game = Start(new Eager());
        var firkraag = Mark(game, "Firkraag, Cunning Instigator", P0);
        var bear = goaded ? Mark(game, "Juggernaut", P0) : Put(game, Bear, P0);
        var before = Hand(game);
        Raid(game, bear);
        Hit(game, bear, P1, 2);
        Assert.Equal((goaded ? 1 : 0, goaded ? 1 : 0), (Counters(game, firkraag), Hand(game) - before));
    }
}
