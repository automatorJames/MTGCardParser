using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Coverage unit 75: cards that speak of commanders, and of "each other player", in a two-player game where no one has a commander.</summary>
public sealed class CoverageUnitSeventyFiveTests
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

    static void Library(Game game, PlayerId player, params string[] names)
    {
        foreach (var name in names.Reverse())
            Top(game, Creature(name, 1, 1), player);
    }

    /// <summary>What a spell did: "power/toughness-damage" of A and B (yours) and C and D (theirs), "x" for one that's gone.</summary>
    static string After(string card, Action<Game> before = null, IDecisionMaker chooser = null)
    {
        var game = Start(chooser ?? new Eager());
        var a = Put(game, Creature("A", 3, 9), P0);
        var b = Put(game, Creature("B", 2, 9), P0);
        var c = Put(game, Creature("C", 2, 9), P1);
        var d = Put(game, Creature("D", 1, 9), P1);
        before?.Invoke(game);
        FreeCast(game, Put(game, Printed(card), P0, Zone.Hand));
        return string.Join(" ", new[] { a, b, c, d }.Select(x => In(game, x) != Zone.Battlefield ? "x"
            : $"{Characteristics.Of(game.State, game.State.Object(x)).Power}/{Characteristics.Of(game.State, game.State.Object(x)).Toughness}-{game.State.Object(x).Damage}"));
    }

    static ObjectId[] Hand(Game game, PlayerId of) => [.. game.State.Player(of).Hand];

    static int Lands(Game game, int player) => game.BattlefieldOf(player).Count(x => x.Card.IsLand);

    static int Offers(Game game, ObjectId source, PlayerId? by = null)
    {
        Mana(game, (Color.White, 5), (Color.Blue, 5), (Color.Black, 5), (Color.Red, 5), (Color.Green, 5));
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).OfType<ActivateAbility>().Count(x => x.Source == source);
    }

    [Theory]
    [InlineData(true, 2, 1)]
    [InlineData(false, 1, 0)]
    public void Tempt_with_Discovery_finds_another_land_if_the_opponent_takes_the_offer(bool takes, int mine, int theirs)
    {
        var game = Start(second: new Eager(takes));
        Spell(game, "Tempt with Discovery", (Color.Green, 4));
        Assert.Equal((mine, theirs), (Lands(game, 0), Lands(game, 1)));
    }

    [Theory]
    [InlineData(true, 11, 17)]
    [InlineData(false, 14, 20)]
    public void Tempt_with_Mayhem_copies_twice_if_the_opponent_takes_the_offer(bool takes, int theirs, int mine)
    {
        var game = Start(new Eager(face: true), new Eager(takes, face: true));
        var bolt = Put(game, Bolt, P0, Zone.Hand);
        var tempt = Put(game, Cards.Named("Tempt with Mayhem"), P0, Zone.Hand);
        Mana(game, (Color.Red, 4));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == bolt), P0);
        Cast(game, tempt);
        Assert.Equal((theirs, mine), (Life(game, P1), Life(game, P0)));
    }

    [Fact]
    public void Fortunate_Few_spares_one_permanent_for_each_player_and_the_lands()
    {
        var game = Start();
        foreach (var owner in new[] { P0, P1 })
        {
            Put(game, Cards.Basic("Forest"), owner);
            for (var i = 0; i < 3; i++)
                Put(game, Creature($"Bear {owner.Value}{i}", 2, 2), owner);
        }
        Spell(game, "Fortunate Few", (Color.White, 5));
        // Each player chose what they don't control, so one is left on each side.
        Assert.Equal((1, 1, 1, 1), (Lands(game, 0), Lands(game, 1), game.BattlefieldOf(0).Count(x => x.Card.IsCreature), game.BattlefieldOf(1).Count(x => x.Card.IsCreature)));
    }

    [Theory]
    [InlineData(true, 10, 1)]
    [InlineData(false, 15, 0)]
    public void Explosion_of_Riches_burns_the_opponent_once_for_each_card_drawn(bool draws, int life, int drawn)
    {
        var game = Start(second: new Eager(draws));
        EmptyHand(game, P0);
        EmptyHand(game, P1);
        Spell(game, "Explosion of Riches", (Color.Red, 6));
        Assert.Equal((life, 20, 1, drawn), (Life(game, P1), Life(game, P0), Hand(game, P0).Length, Hand(game, P1).Length));
    }

    [Fact]
    public void Inalla_copies_the_wizard_and_exiles_the_copy_not_the_wizard()
    {
        var game = Start();
        Put(game, Cards.Named("Inalla, Archmage Ritualist"), P0);
        Mana(game, (Color.Blue, 1));
        var wizard = Put(game, Creature("Apprentice", 1, 1, "Wizard"), P0);
        Settle(game);
        var copy = Assert.Single(Tokens(game, 0));
        Assert.True(Has(game, copy.Id, "Haste"));
        Assert.False(Has(game, wizard, "Haste"));
        To(game, Step.End, P0);
        Assert.Equal((0, Zone.Battlefield), (Tokens(game, 0).Count, In(game, wizard)));
    }

    [Fact]
    public void Eminence_works_from_the_battlefield()
    {
        var game = Start();
        var dragon = Put(game, Rock("Whelp", 4, "Creature") with { Subtypes = ["Dragon"] }, P0, Zone.Hand);
        var bear = Put(game, Bear, P0, Zone.Hand);
        Assert.Equal(4, Cost(game, dragon));
        Put(game, Cards.Named("The Ur-Dragon"), P0);
        Assert.Equal((3, 2), (Cost(game, dragon), Cost(game, bear)));
        Put(game, Cards.Named("Edgar Markov"), P0);
        var vampire = Put(game, Rock("Fledgling", 1, "Creature") with { Subtypes = ["Vampire"] }, P0, Zone.Hand);
        Mana(game, (Color.Black, 1));
        Cast(game, vampire);
        Assert.Contains(Tokens(game, 0), x => x.Card.Subtypes.Contains("Vampire"));
    }

    [Fact]
    public void Arahbo_pumps_another_cat_at_combat()
    {
        var game = Start();
        var arahbo = Put(game, Cards.Named("Arahbo, Roar of the World"), P0);
        var cat = Put(game, Creature("Kitten", 1, 1, "Cat"), P0);
        var before = Power(game, arahbo);
        To(game, Step.BeginCombat, P0);
        Assert.Equal((4, before), (Power(game, cat), Power(game, arahbo)));
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public void Next_of_Kin_goes_to_the_lesser_creature_put_down(int value, bool returns)
    {
        var game = Start();
        EmptyHand(game, P0);
        var host = Put(game, Rock("Elder", 2, "Creature"), P0);
        var kin = Put(game, Cards.Named("Next of Kin"), P0, Zone.Hand);
        game.Emit(new ZoneMoved(kin, Zone.Hand, Zone.Battlefield, P0));
        game.Emit(new Attached(kin, host));
        var young = Put(game, Rock("Younger", value, "Creature"), P0, Zone.Hand);
        game.MoveToZone(host, Zone.Graveyard, P0);
        Settle(game);
        Assert.Equal(returns ? Zone.Battlefield : Zone.Hand, In(game, young));
        To(game, Step.End, P0);
        Assert.Equal(returns ? Zone.Battlefield : Zone.Graveyard, In(game, kin));
        if (returns)
            Assert.Equal(young, game.State.Object(kin).AttachedTo);
    }

    [Fact]
    public void Reyhan_moves_the_counters_of_a_creature_that_dies()
    {
        var game = Start(new Fed("Friend"));
        Put(game, Cards.Named("Reyhan, Last of the Abzan"), P0);
        var friend = Put(game, Creature("Friend", 2, 2), P0);
        var gone = Put(game, Creature("Gone", 2, 2), P0);
        var plain = Put(game, Creature("Plain", 2, 2), P0);
        game.Emit(new CountersChanged(gone, "+1/+1", 3));
        game.MoveToZone(gone, Zone.Graveyard, P0);
        game.MoveToZone(plain, Zone.Graveyard, P0);
        Settle(game);
        Assert.Equal(3, Counters(game, friend));
    }

    [Fact]
    public void Oft_Nabbed_Goat_counts_the_counters_it_had()
    {
        var game = Start();
        EmptyHand(game, P0);
        var goat = Put(game, Cards.Named("Oft-Nabbed Goat"), P0);
        game.Emit(new CountersChanged(goat, "-1/-1", 2));
        game.MoveToZone(goat, Zone.Graveyard, P0);
        Settle(game);
        Assert.Equal((2, 18), (Hand(game, P0).Length, Life(game, P1)));
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 0)]
    public void Only_a_player_who_searched_this_way_shuffles(bool searches, int lands)
    {
        var game = Start(second: new Eager(searches));
        Spell(game, "New Frontiers", (Color.Green, 3));
        Assert.Equal((lands, searches), (Lands(game, 1), game.Log.OfType<LibraryShuffled>().Any(x => x.Player == P1)));
    }

    [Theory]
    [InlineData("Jeweled Lotus", false)]
    [InlineData("Lotus Petal", true)]
    public void A_sacrificed_source_keeps_to_what_its_mana_is_for(string source, bool castable)
    {
        var game = Start();
        EmptyHand(game, P0);
        var card = Put(game, Rock("Trinket", 1), P0, Zone.Hand);
        Put(game, Cards.Named(source), P0);
        game.Emit(new PriorityGiven(P0));
        Assert.Equal(castable, game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card));
    }

    [Fact]
    public void Ainok_Strike_Leader_brings_one_goblin_attacking()
    {
        var game = Start();
        Attack(game, "Ainok Strike Leader");
        var goblin = Assert.Single(Tokens(game, 0));
        Assert.True(goblin.Tapped && goblin.Attacking);
    }

    [Fact]
    public void Amounts_read_off_a_commander_are_zero()
    {
        var game = Start();
        EmptyHand(game, P0);
        var bear = Put(game, Bear, P1);
        Spell(game, "Cloudkill", (Color.Black, 7));
        Assert.Equal((Zone.Battlefield, 2), (In(game, bear), Power(game, bear)));
        Spell(game, "Stinging Study", (Color.Black, 7));
        Assert.Equal((20, 0), (Life(game, P0), Hand(game, P0).Length));
        var forest = Put(game, Cards.Named("Majestic Genesis"), P0, Zone.Hand);
        Mana(game, (Color.Green, 8));
        var library = game.State.Player(P0).Library.Count;
        Cast(game, forest);
        Assert.Equal((0, library), (Lands(game, 0), game.State.Player(P0).Library.Count));
    }

    [Fact]
    public void Imposing_Grandeur_discards_and_draws_nothing()
    {
        var game = Start(second: new Eager(false));
        var kept = Hand(game, P1).Length;
        Spell(game, "Imposing Grandeur", (Color.Red, 5));
        Assert.Equal((0, kept), (Hand(game, P0).Length, Hand(game, P1).Length));
    }

    [Fact]
    public void Commanders_Plate_gives_the_bonus_without_protection()
    {
        var game = Start();
        var bear = Put(game, Bear, P0);
        var plate = Put(game, Cards.Named("Commander's Plate"), P0);
        game.Emit(new Attached(plate, bear));
        Assert.Equal((5, false), (Power(game, bear), Has(game, bear, "Protection")));
        // Equip {5} only: there is no commander for "equip commander {3}".
        Assert.Equal(1, Offers(game, plate));
    }

    [Fact]
    public void Dancers_Chakrams_makes_a_performer()
    {
        var game = Start();
        var (bear, other) = (Put(game, Bear, P0), Put(game, Bear, P0));
        var chakrams = Put(game, Cards.Named("Dancer's Chakrams"), P0);
        Settle(game);
        if (game.State.Object(chakrams).AttachedTo != bear)
            game.Emit(new Attached(chakrams, bear));
        Assert.Equal((4, true, true, true), (Power(game, bear), Has(game, bear, "Lifelink"), Is(game, bear, "Performer"), Is(game, bear, "Bear")));
        Assert.Equal((2, false), (Power(game, other), Has(game, other, "Lifelink")));
    }

    [Fact]
    public void Netherborn_Altar_only_costs_life()
    {
        var game = Start();
        EmptyHand(game, P0);
        var altar = Put(game, Cards.Named("Netherborn Altar"), P0);
        game.Emit(new CountersChanged(altar, "soul", 1));
        Activate(game, altar);
        Assert.Equal((14, 2, 0), (Life(game, P0), Counters(game, altar, "soul"), Hand(game, P0).Length));
    }

    [Fact]
    public void Command_Beacon_is_sacrificed_for_nothing()
    {
        var game = Start();
        EmptyHand(game, P0);
        var beacon = Put(game, Cards.Named("Command Beacon"), P0);
        game.Emit(new PriorityGiven(P0));
        var use = game.LegalActions(P0).OfType<ActivateAbility>().Single(x => x.Source == beacon && x.Text.Contains("sacrifice", StringComparison.OrdinalIgnoreCase));
        game.Take(use, P0);
        Settle(game);
        Assert.Equal((Zone.Graveyard, 0), (In(game, beacon), Hand(game, P0).Length));
    }

    [Theory]
    [InlineData("War Room")]
    [InlineData("Witch's Clinic")]
    [InlineData("Sanctum of Eternity")]
    [InlineData("Forge of Heroes")]
    public void An_ability_that_needs_a_commander_is_not_offered(string land)
    {
        var game = Start();
        Put(game, Bear, P0);
        var id = Put(game, Cards.Named(land), P0);
        Mana(game, (Color.White, 5), (Color.Blue, 5));
        game.Emit(new PriorityGiven(P0));
        Assert.DoesNotContain(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == id && !x.Text.Contains("add", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Jeweled_Lotus_pays_for_no_spell()
    {
        var game = Start();
        EmptyHand(game, P0);
        var bear = Put(game, Bear, P0, Zone.Hand);
        Put(game, Cards.Named("Jeweled Lotus"), P0);
        game.Emit(new PriorityGiven(P0));
        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == bear);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(0)]
    public void Crimson_Honor_Guard_burns_each_player_at_their_end_step(int whose)
    {
        var game = Start();
        Put(game, Cards.Named("Crimson Honor Guard"), P0);
        if (whose == 1)
            game.Emit(new TurnBegan(2, P1));
        To(game, Step.End, new PlayerId(whose));
        Assert.Equal((whose == 0 ? 16 : 20, whose == 1 ? 16 : 20), (Life(game, P0), Life(game, P1)));
    }

    [Fact]
    public void Fight_for_the_Throne_fights()
    {
        var game = Start();
        var mine = Put(game, Creature("Mine", 3, 3), P0);
        var theirs = Put(game, Creature("Theirs", 3, 3), P1);
        Spell(game, "Fight for the Throne", (Color.Green, 5), (Color.Black, 5), (Color.White, 5), (Color.Red, 5));
        Assert.Equal((Zone.Battlefield, 1, Zone.Graveyard), (In(game, mine), Counters(game, mine), In(game, theirs)));
    }

    [Fact]
    public void Drillworks_Mole_grows_itself_only()
    {
        var game = Start();
        var bear = Put(game, Bear, P0);
        var mole = Put(game, Cards.Named("Drillworks Mole"), P0);
        Use(game, mole, (Color.Red, 2));
        Assert.Equal((1, 0), (Counters(game, mole), Counters(game, bear)));
    }

    [Fact]
    public void Leadership_Vacuum_leaves_the_creatures_alone()
    {
        var game = Start();
        EmptyHand(game, P0);
        var bear = Put(game, Bear, P1);
        Spell(game, "Leadership Vacuum", (Color.Blue, 5));
        Assert.Equal((Zone.Battlefield, 1), (In(game, bear), Hand(game, P0).Length));
    }

    [Fact]
    public void Tevesh_Szat_draws_two_for_the_creature_sacrificed()
    {
        var game = Start();
        EmptyHand(game, P0);
        var bear = Put(game, Bear, P0);
        var tevesh = Put(game, Cards.Named("Tevesh Szat, Doom of Fools"), P0);
        Loyalty(game, tevesh, 1);
        Assert.Equal((Zone.Graveyard, 2, Zone.Battlefield), (In(game, bear), Hand(game, P0).Length, In(game, tevesh)));
    }

    [Fact]
    public void Tevesh_Szat_takes_no_ordinary_creature()
    {
        var game = Start();
        var theirs = Put(game, Bear, P1);
        var tevesh = Put(game, Cards.Named("Tevesh Szat, Doom of Fools"), P0);
        Loyalty(game, tevesh, 2);
        Assert.Equal((P1, 3), (game.State.Object(theirs).Controller, Counters(game, tevesh, "loyalty")));
    }

    static void Loyalty(Game game, ObjectId planeswalker, int which)
    {
        game.Emit(new CountersChanged(planeswalker, "loyalty", 13 - Counters(game, planeswalker, "loyalty")));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == planeswalker).ElementAt(which), P0);
        Settle(game);
    }

    [Fact]
    public void Codsworth_gives_no_ward_and_Gray_Harbor_Merfolk_no_power()
    {
        var game = Start();
        var bear = Put(game, Bear, P0);
        Put(game, Cards.Named("Codsworth, Handy Helper"), P0);
        var merfolk = Put(game, Cards.Named("Gray Harbor Merfolk"), P0);
        Assert.False(Has(game, bear, "Ward"));
        Assert.Equal(game.State.Object(merfolk).Card.Power, Power(game, merfolk));
    }
}
