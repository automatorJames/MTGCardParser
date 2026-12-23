using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Cards that counted as playable and were wrong, found by the checks in tools/validate.</summary>
public sealed class ValidatorFindingsTests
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
    [InlineData("Forest", Zone.Battlefield)]
    [InlineData("Lightning Bolt", Zone.Library)]
    public void Chaos_Warp_puts_down_the_card_revealed(string top, Zone ends)
    {
        var game = Start();
        var bear = Put(game, Bear, P1);
        // The shuffle's order isn't known, so every card but the bear is the same one.
        foreach (var id in game.State.Player(P1).Library.ToList())
            game.MoveToZone(id, Zone.Exile, P1);
        OnLibrary(game, top, P1);
        for (var i = 0; i < 40; i++)
            OnLibrary(game, top, P1);
        Spell(game, "Chaos Warp", (Color.Red, 3));
        // (If the bear itself is on top, it's the card revealed.)
        var revealed = game.State.Battlefield.Where(x => x.Card.Name == top).ToList();
        if (In(game, bear) == Zone.Library)
            Assert.Equal(ends == Zone.Battlefield ? 1 : 0, revealed.Count);
        else
            Assert.Empty(revealed);
        Assert.All(revealed, x => Assert.Equal(P1, x.Controller));
        Assert.Empty(game.BattlefieldOf(0));
    }

    [Theory]
    [InlineData("Forest", true, 20)]
    [InlineData("Lightning Bolt", true, 17)]
    [InlineData("Lightning Bolt", false, 20)]
    public void Audacious_Swap_offers_the_card_exiled_to_its_owner(string top, bool casts, int life)
    {
        var game = Start(second: new Eager(casts, face: true));
        var bear = Put(game, Bear, P1);
        foreach (var id in game.State.Player(P1).Library.ToList())
            game.MoveToZone(id, Zone.Exile, P1);
        for (var i = 0; i < 41; i++)
            OnLibrary(game, top, P1);
        var exiled = game.State.InZone(Zone.Exile, P1).Count();
        Spell(game, "Audacious Swap", (Color.Red, 4));
        if (In(game, bear) != Zone.Library)
            return;
        Assert.Equal((life, top == "Forest" ? 1 : 0), (Life(game, P0), Lands(game, 1)));
        Assert.Equal(top == "Forest" || casts ? 0 : 1, game.State.InZone(Zone.Exile, P1).Count() - exiled);
    }

    [Theory]
    [InlineData(true, 0, 1)]
    [InlineData(false, 1, 0)]
    public void Only_combat_damage_takes_Risonas_counter_and_the_game_ball(bool combat, int counters, int holder)
    {
        var game = Start();
        var risona = Put(game, Cards.Named("Risona, Asari Commander"), P0);
        game.Emit(new CountersChanged(risona, "indestructible", 1 - Counters(game, risona, "indestructible")));
        var ball = Put(game, Cards.Named("Contested Game Ball"), P0);
        var bear = Put(game, Bear, P1);
        game.Emit(new TurnBegan(2, P1));
        game.Emit(new StepBegan(Step.CombatDamage, P1));
        game.DealDamage(bear, TargetRef.Of(P0), 2, combat);
        Settle(game);
        Assert.Equal((counters, holder), (Counters(game, risona, "indestructible"), game.State.Object(ball).Controller.Value));
    }

    [Fact]
    public void Chandras_exiled_spells_are_there_next_turn_and_only_one_is_cast()
    {
        var game = Start();
        EmptyHand(game, P0);
        var chandra = Put(game, Cards.Named("Chandra, Hope's Beacon"), P0);
        for (var i = 0; i < 6; i++)
            OnLibrary(game, "Lightning Bolt", P0);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == chandra && x.Text.Contains("exile")), P0);
        Settle(game);
        CastSpell[] Exiled()
        {
            Mana(game, (Color.Red, 5));
            game.Emit(new PriorityGiven(P0));
            return [.. game.LegalActions(P0).OfType<CastSpell>().Where(x => game.State.Object(x.Card).Zone == Zone.Exile)];
        }
        Assert.NotEmpty(Exiled());
        game.Emit(new TurnBegan(2, P1));
        game.Emit(new TurnBegan(3, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        var there = Exiled();
        Assert.NotEmpty(there);
        game.Take(there[0], P0);
        Settle(game);
        Assert.Empty(Exiled());
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    public void Biomancers_Familiar_leaves_an_ability_costing_one_mana(int mana, bool offered)
    {
        var game = Start();
        EmptyHand(game, P0);
        Put(game, Cards.Named("Biomancer's Familiar"), P0);
        var mole = Put(game, Cards.Named("Drillworks Mole"), P0);
        game.Emit(new TurnBegan(3, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        if (mana > 0)
            Mana(game, (Color.Red, mana));
        game.Emit(new PriorityGiven(P0));
        Assert.Equal(offered, game.LegalActions(P0).OfType<ActivateAbility>().Any(x => x.Source == mole));
    }

    /// <summary>"Its controller reveals …, puts that card onto the battlefield": the creature is theirs, not the caster's.</summary>
    [Theory]
    [InlineData("Divergent Transformations", 2)]
    [InlineData("Chaos Mutation", 1)]
    public void The_exiled_creatures_controller_gets_the_one_revealed(string name, int exiled)
    {
        var game = Start();
        for (var i = 0; i < exiled; i++)
            Put(game, Bear, P1);
        for (var i = 0; i < 3; i++)
        {
            OnLibrary(game, "Grizzly Bears", P1);
            OnLibrary(game, "Lightning Bolt", P1);
        }
        Spell(game, name, (Color.Red, 8), (Color.Blue, 4));
        Assert.Empty(game.BattlefieldOf(0));
        var theirs = game.BattlefieldOf(1).ToList();
        Assert.Equal(exiled, theirs.Count);
        Assert.All(theirs, x => Assert.Equal("Grizzly Bears", x.Card.Name));
    }

    /// <summary>"Target player gains 2 life, then searches their library …, puts it onto the battlefield tapped, then shuffles."</summary>
    [Fact]
    public void Restorative_Technique_finds_the_targeted_player_a_land()
    {
        var game = Start(new Eager(face: true));
        Spell(game, "Restorative Technique", (Color.Green, 4));
        Assert.Equal((22, 1, 0), (Life(game, P1), Lands(game, 1), Lands(game, 0)));
        Assert.True(Assert.Single(game.BattlefieldOf(1)).Tapped);
    }

    /// <summary>"Create a token that's a copy of target creature …. Sacrifice it at the beginning of the next end step": the token.</summary>
    [Fact]
    public void Kiki_Jikis_token_is_sacrificed_and_not_the_creature_copied()
    {
        var game = Start();
        var bear = Put(game, Bear, P0);
        var kiki = Put(game, Cards.Named("Kiki-Jiki, Mirror Breaker"), P0);
        Use(game, kiki);
        Assert.Single(Tokens(game, 0));
        Begin(game, Step.End);
        Assert.Empty(Tokens(game, 0));
        Assert.Equal(Zone.Battlefield, In(game, bear));
    }

    /// <summary>The saga's chapter resolves: the counters before it are put on without its earlier chapters.</summary>
    static ObjectId Chapter(Game game, string saga, int chapter)
    {
        var id = Put(game, Cards.Named(saga), P0);
        var lore = Counters(game, id, "lore");
        for (var i = lore; i < chapter; i++)
        {
            game.Emit(new CountersChanged(id, "lore", 1));
            Settle(game);
        }
        return id;
    }

    /// <summary>"Whenever you cast a spell this turn": every spell, and only this turn's.</summary>
    [Fact]
    public void Origin_of_Thor_answers_every_spell_cast_this_turn()
    {
        var game = Start(new Eager(yes: false));
        var bear = Put(game, Bear, P0);
        Chapter(game, "Origin of Thor", 2);
        Assert.Equal(0, Counters(game, bear));
        for (var i = 1; i <= 2; i++)
        {
            Play(game, Put(game, Creature($"Cub {i}", 1, 1), P0, Zone.Hand));
            Assert.Equal(i, game.BattlefieldOf(0).Sum(x => x.CountersOf("+1/+1")));
        }
        game.Emit(new TemporaryEffectsExpired(1));
        game.Emit(new TurnBegan(3, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        Play(game, Put(game, Creature("Cub 3", 1, 1), P0, Zone.Hand));
        Assert.Equal(2, game.BattlefieldOf(0).Sum(x => x.CountersOf("+1/+1")));
    }

    /// <summary>"Whenever an Assassin you control attacks this turn, put a +1/+1 counter on it": on each of them.</summary>
    [Fact]
    public void The_Revelations_of_Ezio_counts_for_each_attacking_Assassin()
    {
        var game = Start();
        var first = Put(game, Creature("Knife", 1, 1, "Assassin"), P0);
        var second = Put(game, Creature("Cloak", 1, 1, "Assassin"), P0);
        var bear = Put(game, Bear, P0);
        Chapter(game, "The Revelations of Ezio", 2);
        Attack(game, first, second, bear);
        Assert.Equal((1, 1, 0), (Counters(game, first), Counters(game, second), Counters(game, bear)));
    }

    /// <summary>"It gains trample, lifelink, and indestructible" is the lone attacker's, when it attacks.</summary>
    [Fact]
    public void The_Last_Ronins_lone_attacker_gets_counters_and_keywords()
    {
        var game = Start();
        Chapter(game, "The Last Ronin", 3);
        var bear = Put(game, Bear, P0);
        Assert.False(Has(game, bear, "Trample"));
        Attack(game, bear);
        Assert.Equal((3, true, true, true), (Counters(game, bear), Has(game, bear, "Trample"), Has(game, bear, "Lifelink"), Has(game, bear, "Indestructible")));
    }

    /// <summary>"The player or planeswalker it's attacking."</summary>
    [Theory]
    [InlineData(true, 20, 3)]
    [InlineData(false, 18, 5)]
    public void Fathom_Fleet_Swordjack_hits_what_it_attacks(bool walker, int life, int loyalty)
    {
        var game = Start();
        Put(game, Rock("Gear", 1, "Artifact"), P0);
        Put(game, Rock("Cog", 1, "Artifact"), P0);
        var them = Put(game, Cards.Vanilla("Test Walker", "{3}", 0, 0, "Test") with { Types = ["Planeswalker"] }, P1);
        game.Emit(new CountersChanged(them, "loyalty", 5));
        var jack = Put(game, Cards.Named("Fathom Fleet Swordjack"), P0);
        game.Emit(new AttackersDeclared(P0, [jack], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(jack, walker ? TargetRef.Of(them) : TargetRef.Of(P1))));
        Settle(game);
        Assert.Equal((life, loyalty), (Life(game, P1), Counters(game, them, "loyalty")));
    }

    /// <summary>"Whenever a creature you control dies, exile the top card of your library. You may play it …": each card exiled.</summary>
    [Fact]
    public void Waltz_of_Rage_lets_every_card_exiled_be_played()
    {
        var game = Start();
        Put(game, Creature("Dancer", 5, 5), P0);
        Put(game, Creature("Cub 1", 1, 1), P0);
        Put(game, Creature("Cub 2", 1, 1), P0);
        var top = Deck(game, P0, "Lightning Bolt", "Lightning Bolt");
        Spell(game, "Waltz of Rage", (Color.Red, 5));
        Assert.All(top, x => Assert.Equal(Zone.Exile, In(game, x)));
        Assert.All(top, x => Assert.True(Playable(game, x)));
    }

    /// <summary>"This effect reduces only the amount of colored mana you pay": {3}{G}{G} costs {3}{G}, not less.</summary>
    [Fact]
    public void Morophon_takes_only_colored_mana_off()
    {
        var game = Start();
        var morophon = Put(game, Cards.Named("Morophon, the Boundless"), P0);
        game.Emit(new ChoiceRecorded(morophon, "CreatureType", "Bear"));
        var big = Put(game, Cards.Vanilla("Big Bear", "{3}{G}{G}", 5, 5, "Bear"), P0, Zone.Hand);
        Assert.Equal(4, Cost(game, big));
    }

    /// <summary>"Target opponent gains control of it": the creature that entered.</summary>
    [Fact]
    public void Sleeper_Agent_goes_to_the_opponent()
    {
        var game = Start();
        var agent = Enter(game, "Sleeper Agent");
        Assert.Equal(P1, game.State.Object(agent).Controller);
    }

    /// <summary>"3 damage to that creature's controller" with an artifact of your own about.</summary>
    [Fact]
    public void Unlicensed_Disintegration_damages_the_creatures_controller()
    {
        var game = Start();
        Put(game, Rock("Gear", 1, "Artifact"), P0);
        var bear = Put(game, Bear, P1);
        Spell(game, "Unlicensed Disintegration", (Color.Black, 2), (Color.Red, 1));
        Assert.Equal((Zone.Graveyard, 20, 17), (In(game, bear), Life(game, P0), Life(game, P1)));
    }

    static CardDefinition Sword => Cards.Vanilla("Test Sword", "{1}", 0, 0) with { Types = ["Artifact"], Subtypes = ["Equipment"] };

    /// <summary>"Attach up to one target Equipment you control to it": to Cloud, not to itself.</summary>
    [Fact]
    public void Clouds_Equipment_is_attached_to_Cloud()
    {
        var game = Start();
        var sword = Put(game, Sword, P0);
        var cloud = Enter(game, "Cloud, Ex-SOLDIER");
        Assert.Equal(cloud, game.State.Object(sword).AttachedTo);
    }

    /// <summary>"If it's a Warrior, you may attach an Equipment you control to it": to the creature targeted.</summary>
    [Theory]
    [InlineData("Resolute Strike", "Warrior", true)]
    [InlineData("Resolute Strike", "Bear", false)]
    [InlineData("Vow to Erebor", "Dwarf", true)]
    public void The_Equipment_goes_on_the_creature_targeted(string spell, string type, bool attached)
    {
        var game = Start(new Fed("Fighter"));
        var fighter = Put(game, Creature("Fighter", 2, 2, type), P0);
        var sword = Put(game, Sword, P0);
        Spell(game, spell, (Color.White, 3));
        Assert.Equal(4, Power(game, fighter));
        Assert.Equal(attached ? fighter : null, game.State.Object(sword).AttachedTo);
    }

    /// <summary>"An emblem with 'whenever you cast an Elf spell, … and you draw two cards'": two for each spell, none for the emblem.</summary>
    [Theory]
    [InlineData("Tyvar Kell", "Elf", 20)]
    [InlineData("Ral, Izzet Viceroy", "Lightning Bolt", 6)]
    public void The_emblem_draws_two_cards_for_each_spell(string walker, string spell, int life)
    {
        var game = Start(new Eager(face: true));
        var planeswalker = Put(game, Cards.Named(walker), P0);
        game.Emit(new CountersChanged(planeswalker, "loyalty", 9));
        EmptyHand(game, P0);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Last(x => x.Source == planeswalker), P0);
        Settle(game);
        Assert.Equal(0, Hand(game));
        for (var i = 1; i <= 2; i++)
        {
            Play(game, Put(game, spell == "Elf" ? Creature($"Elf {i}", 1, 1, "Elf") : Cards.Named(spell), P0, Zone.Hand));
            Assert.Equal(2 * i, Hand(game));
        }
        Assert.Equal(life, Life(game, P1));
    }

    /// <summary>"Until end of turn, it gains '…, remove a shield counter from it. If you do, draw a card'": the creature's to do, when it hits.</summary>
    [Fact]
    public void Family_s_favor_draws_when_the_creature_hits()
    {
        var game = Start(new Eager());
        var bear = Put(game, Bear, P0);
        Put(game, Cards.Named("Family's Favor"), P0);
        EmptyHand(game, P0);
        Attack(game, bear);
        Assert.Equal((1, 0), (Counters(game, bear, "shield"), Hand(game)));
        Hit(game, bear, P1, 2);
        Assert.Equal((0, 1), (Counters(game, bear, "shield"), Hand(game)));
    }

    /// <summary>"Choose an opponent. You and that player each create …": both of you, and not only you.</summary>
    [Fact]
    public void An_offering_gives_the_opponent_tokens_too()
    {
        var game = Start(new Eager());
        Spell(game, "Benevolent Offering", (Color.White, 4));
        Assert.Equal((3, 3), (Tokens(game, P0, "Spirit"), Tokens(game, P1, "Spirit")));
    }

    static int Tokens(Game game, PlayerId player, string type) => game.State.Battlefield.Count(x => x.IsToken && x.Controller == player && x.Card.Subtypes.Contains(type));

    /// <summary>Plays <paramref name="game"/>'s setup over until the coin lands as wanted (it is the game's own dice).</summary>
    static void Flipped(bool won, Action<Game> play, Action<Game> check)
    {
        for (var seed = 0; seed < 64; seed++)
        {
            var game = Game.Start([Cards.DeckOf("A", (Cards.Basic("Forest"), 40)), Cards.DeckOf("B", (Cards.Basic("Plains"), 40))], [new Eager(), new Eager()], seed: seed, handSize: 0, shuffle: false);
            game.Emit(new TurnBegan(1, P0));
            game.Emit(new StepBegan(Step.Main1, P0));
            play(game);
            if (game.WonLastFlip != won)
                continue;
            check(game);
            return;
        }
        Assert.Fail("the coin never landed that way");
    }

    static bool HasFlipped(Game game) => game.Log.OfType<MTGEngine.Core.ChoiceMade>().Any(x => x.Prompt == "flip");

    /// <summary>"Flip a coin at the beginning of the next end step. If you lose the flip, sacrifice that creature": nothing before the flip.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Goblin_kites_asks_when_the_coin_is_flipped(bool won)
    {
        var bear = default(ObjectId);
        Flipped(won, game =>
        {
            var kites = Put(game, Cards.Named("Goblin Kites"), P0);
            bear = Put(game, Bear, P0);
            Mana(game, (Color.Red, 1));
            Activate(game, kites);
            Assert.False(HasFlipped(game));
            Assert.Equal(Zone.Battlefield, game.State.Object(bear).Zone);
            To(game, Step.End, P0);
        }, game => Assert.Equal(won ? Zone.Battlefield : Zone.Graveyard, game.State.Object(bear).Zone));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Fickle_efreet_asks_when_the_coin_is_flipped(bool won)
    {
        var efreet = default(ObjectId);
        Flipped(won, game =>
        {
            efreet = Put(game, Cards.Named("Fickle Efreet"), P0);
            Attack(game, efreet);
            Assert.False(HasFlipped(game));
            Assert.Equal(P0, game.State.Object(efreet).Controller);
            To(game, Step.EndCombat, P0);
        }, game => Assert.Equal(won ? P0 : P1, game.State.Object(efreet).Controller));
    }

    /// <summary>"If you win the flip, exile this permanent and return it … at the beginning of the next end step": gone until then.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Frenetic_sliver_is_exiled_at_once(bool won)
    {
        var sliver = default(ObjectId);
        Flipped(won, game =>
        {
            sliver = Put(game, Cards.Named("Frenetic Sliver"), P0);
            Activate(game, sliver);
        }, game =>
        {
            Assert.Equal(won ? Zone.Exile : Zone.Graveyard, game.State.Object(sliver).Zone);
            To(game, Step.End, P0);
            Assert.Equal(won ? 1 : 0, game.State.Battlefield.Count(x => x.Card.Name == "Frenetic Sliver"));
        });
    }

    /// <summary>"That creature's controller sacrifices it at end of combat. If the player does, they create …": they, and then.</summary>
    [Fact]
    public void Basalt_golem_gives_the_blocker_s_controller_a_wall()
    {
        var game = Start(new Eager());
        var golem = Put(game, Cards.Named("Basalt Golem"), P0);
        var blocker = Put(game, Bear, P1);
        Attack(game, golem);
        game.Emit(new BlockersDeclared(P1, [(blocker, golem)]));
        Settle(game);
        Assert.Equal((Zone.Battlefield, 0, 0), (game.State.Object(blocker).Zone, Tokens(game, P0, "Wall"), Tokens(game, P1, "Wall")));
        To(game, Step.EndCombat, P0);
        Assert.Equal((Zone.Graveyard, 0, 1), (game.State.Object(blocker).Zone, Tokens(game, P0, "Wall"), Tokens(game, P1, "Wall")));
    }

    /// <summary>"At the beginning of the next end step, sacrifice that creature. If you do, return this card to the battlefield."</summary>
    [Fact]
    public void Shifty_doppelganger_returns_when_the_creature_is_sacrificed()
    {
        var game = Start(new Eager());
        EmptyHand(game, P0);
        var shifty = Put(game, Cards.Named("Shifty Doppelganger"), P0);
        var bear = Put(game, Bear, P0, Zone.Hand);
        Mana(game, (Color.Blue, 4));
        Activate(game, shifty);
        Assert.Equal((1, 0), (On(game, P0, "Test Bear"), On(game, P0, "Shifty Doppelganger")));
        To(game, Step.End, P0);
        Assert.Equal((0, 1), (On(game, P0, "Test Bear"), On(game, P0, "Shifty Doppelganger")));
    }

    /// <summary>"Exile up to one other target creature. At the beginning of the next end step, you may pay {3}{B}. If you don't, return that card."</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Koya_returns_the_creature_only_if_you_don_t_pay(bool pay)
    {
        var game = Start(new Eager(yes: pay));
        Put(game, Bear, P1);
        Enter(game, "Koya, Death from Above");
        Assert.Equal(0, On(game, P1, "Test Bear"));
        game.Emit(new StepBegan(Step.End, P0));
        Mana(game, (Color.Black, 4));
        Settle(game);
        Assert.Equal(pay ? 0 : 1, On(game, P1, "Test Bear"));
    }

    /// <summary>"At the beginning of the next end step, return that card …. If you do, return the other cards exiled this way … attached to that creature."</summary>
    [Fact]
    public void Flickerform_returns_the_creature_with_its_auras()
    {
        var game = Start(new Eager());
        var bear = Put(game, Bear, P0);
        var form = Put(game, Cards.Named("Flickerform"), P0);
        game.Emit(new Attached(form, bear));
        Mana(game, (Color.White, 4));
        Activate(game, form);
        Assert.Equal((0, 0), (On(game, P0, "Test Bear"), On(game, P0, "Flickerform")));
        To(game, Step.End, P0);
        Assert.Equal((1, 1), (On(game, P0, "Test Bear"), On(game, P0, "Flickerform")));
        Assert.Equal(game.State.Battlefield.Single(x => x.Card.Name == "Test Bear").Id, game.State.Battlefield.Single(x => x.Card.Name == "Flickerform").AttachedTo);
    }

    /// <summary>"Doubt — At the beginning of your end step, you may return a nonland permanent you own to your hand. If you do, draw a card."</summary>
    [Fact]
    public void Phenomenon_investigators_in_doubt_draws_at_the_end_step()
    {
        var game = Start(new Eager(option: 1));
        EmptyHand(game, P0);
        Enter(game, "Phenomenon Investigators");
        Assert.Equal(0, Hand(game));
        To(game, Step.End, P0);
        Assert.Equal(2, Hand(game));
    }

    static int On(Game game, PlayerId player, string name) => game.State.Battlefield.Count(x => x.Controller == player && x.Card.Name == name);

    /// <summary>Two lands discarded at once (Seasoned Cryomancer's draw two, then discard two) with <paramref name="watcher"/> there to see it.</summary>
    static Game TwoDiscarded(string watcher, CardDefinition theirs = null)
    {
        var game = Start();
        Enter(game, watcher);
        EmptyHand(game, P0);
        if (theirs is not null)
            Put(game, theirs, P1);
        Top(game, Cards.Basic("Forest"), P0);
        Top(game, Cards.Basic("Forest"), P0);
        var at = game.Log.Count;
        Enter(game, "Seasoned Cryomancer");
        Assert.Equal(2, game.Log.Skip(at).OfType<Discarded>().Count());
        return game;
    }

    /// <summary>"Whenever you discard one or more [land] cards": once for the two together.</summary>
    [Theory]
    [InlineData("Doctor Doom, King of Latveria", 18)]
    [InlineData("Tinybones, Pocket Nuisance", 19)]
    [InlineData("Magmakin Artillerist", 18)]
    public void Discarding_two_together_triggers_once(string watcher, int life) => Assert.Equal(life, Life(TwoDiscarded(watcher), P1));

    [Fact]
    public void Rielle_draws_as_many_as_were_discarded() => Assert.Equal(2, Hand(TwoDiscarded("Rielle, the Everwise")));

    [Fact]
    public void Inti_exiles_one_card_for_the_two() => Assert.Single(TwoDiscarded("Inti, Seneschal of the Sun").State.Objects.Values, x => x.Zone == Zone.Exile);

    [Fact]
    public void Captain_howler_s_one_target_gets_two_for_each_card()
    {
        var game = TwoDiscarded("Captain Howler, Sea Scourge", Bear);
        Assert.Equal(6, Power(game, game.State.Battlefield.Single(x => x.Card.Name == "Test Bear").Id));
    }

    [Fact]
    public void Toluz_exiles_both()
    {
        var game = TwoDiscarded("Toluz, Clever Conductor");
        Assert.All(game.Log.OfType<Discarded>(), x => Assert.Equal(Zone.Exile, game.State.Object(x.Card).Zone));
    }

    /// <summary>"Whenever you sacrifice one or more Foods, create a 1/1 green Squirrel": one for two sacrificed together.</summary>
    [Fact]
    public void Camellia_makes_one_squirrel_for_two_foods()
    {
        var game = Start();
        Put(game, Cards.Named("Camellia, the Seedmiser"), P0);
        for (var i = 0; i < 2; i++)
            Put(game, Bear with { Types = ["Artifact"], Subtypes = ["Food"], Power = null, Toughness = null }, P0);
        var eats = new MTGRulesIR.Model.Sacrifice(new MTGRulesIR.Model.PlayerSelector(MTGRulesIR.Model.PlayerKind.You), new MTGRulesIR.Model.ObjectSelector(MTGRulesIR.Model.Quantifier.All,
            new MTGRulesIR.Model.ObjectFilter(Kinds: [new MTGRulesIR.Model.Term("Food", "ArtifactType")])));
        var feast = Put(game, Bear with { Name = "Feast", Types = ["Sorcery"], Subtypes = [], Power = null, Toughness = null, Abilities = [new MTGRulesIR.Model.SpellAbility(eats)] }, P0, Zone.Hand);
        Mana(game, (Color.Green, 5));
        Cast(game, feast);
        Assert.Equal((0, 1), (On(game, P0, x => x.Card.Subtypes.Contains("Food")), Tokens(game, P0, "Squirrel")));
    }

    /// <summary>"When you discard one or more nonland cards this way, tap up to that many target creatures. Put a stun counter on each of them."</summary>
    [Fact]
    public void Seasoned_cryomancer_stuns_as_many_creatures_as_cards()
    {
        var game = Start();
        EmptyHand(game, P0);
        ObjectId[] theirs = [Put(game, Bear, P1), Put(game, Bear, P1), Put(game, Bear, P1)];
        Top(game, Bear, P0);
        Top(game, Bear, P0);
        Enter(game, "Seasoned Cryomancer");
        Assert.Equal((2, 2), (theirs.Sum(x => Counters(game, x, "stun")), theirs.Count(x => game.State.Object(x).Tapped)));
    }

    /// <summary>"You may discard any number of land cards. When you discard one or more cards this way, {this} deals twice that much damage to target creature."</summary>
    [Fact]
    public void Borborygmos_and_fblthp_deal_twice_as_much_as_was_discarded()
    {
        var game = Start();
        EmptyHand(game, P0);
        var wall = Put(game, Creature("Wall", 0, 30), P1);
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Basic("Mountain"), P0, Zone.Hand);
        Enter(game, "Borborygmos and Fblthp");
        var thrown = game.Log.OfType<Discarded>().Count();
        Assert.True(thrown > 1);
        Assert.Equal(2 * thrown, game.State.Object(wall).Damage);
    }

    /// <summary>"Has 'whenever this creature deals damage to an opponent, draw a card'": you draw it, and they don't.</summary>
    [Fact]
    public void Helm_of_the_ghastlord_draws_for_you()
    {
        var game = Start();
        EmptyHand(game, P0);
        EmptyHand(game, P1);
        var drake = Put(game, Cards.Vanilla("Drake", "{1}{U}", 2, 2, "Drake"), P0);
        game.Emit(new Attached(Put(game, Cards.Named("Helm of the Ghastlord"), P0), drake));
        Hit(game, drake, P1, 3);
        Assert.Equal((1, 0), (Hand(game), game.State.Player(P1).Hand.Count));
    }

    [Fact]
    public void Furnace_reins_gives_you_the_treasure()
    {
        var game = Start();
        var bear = Put(game, Bear, P1);
        Spell(game, "Furnace Reins", (Color.Red, 3));
        Hit(game, bear, P1, 2);
        Assert.Equal((1, 0), (Tokens(game, P0, "Treasure"), Tokens(game, P1, "Treasure")));
    }

    [Fact]
    public void Jaxis_draws_when_the_token_dies()
    {
        var game = Start();
        EmptyHand(game, P0);
        Put(game, Bear, P0);
        var jaxis = Put(game, Cards.Named("Jaxis, the Troublemaker"), P0);
        Put(game, Bear, P0, Zone.Hand);
        Mana(game, (Color.Red, 1));
        Activate(game, jaxis);
        Assert.Equal((1, 0), (Tokens(game, P0, "Bear"), Hand(game)));
        To(game, Step.End, P0);
        Assert.Equal((0, 1), (Tokens(game, P0, "Bear"), Hand(game)));
    }

    [Fact]
    public void Progenitor_mimic_makes_a_copy_each_upkeep()
    {
        var game = Start();
        Put(game, Bear, P0);
        Enter(game, "Progenitor Mimic");
        To(game, Step.Upkeep, P0);
        Assert.Equal(1, Tokens(game, P0, "Bear"));
    }

    /// <summary>"If this spell was kicked, it deals damage …": the spell does, and not the permanent it destroyed or returned.</summary>
    [Theory]
    [InlineData("Orim's Thunder", 3)]
    [InlineData("Jilt", 2)]
    public void The_kicked_spell_deals_the_damage(string name, int damage)
    {
        var game = Start();
        Put(game, Bear with { Name = "First", ManaCost = ManaCost.Parse("{3}"), Types = name == "Jilt" ? ["Creature"] : ["Artifact"] }, P1);
        Put(game, Creature("Second", 1, 9), P1);
        var spell = Put(game, Cards.Named(name), P0, Zone.Hand);
        Mana(game, [.. Colors.All.Select(x => (x, 5))]);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        Settle(game);
        var hit = Assert.Single(game.Log.OfType<DamageDealt>());
        Assert.Equal((spell, damage), (hit.Source, hit.Amount));
    }

    /// <summary>"Destroy up to X target nonblack creatures …. They can't be regenerated."</summary>
    [Fact]
    public void Vile_requiem_s_creatures_can_t_be_regenerated()
    {
        var game = Start();
        var vile = Put(game, Cards.Named("Vile Requiem"), P0);
        game.Emit(new CountersChanged(vile, "verse", 1));
        var bear = Put(game, Bear, P1);
        game.Emit(new CountersChanged(bear, "regeneration-shield", 1));
        Mana(game, (Color.Black, 2));
        Activate(game, vile);
        Assert.Equal(Zone.Graveyard, game.State.Object(bear).Zone);
    }

    static void CastFrom(Game game, ObjectId card)
    {
        Mana(game, [.. Colors.All.Select(x => (x, 5))]);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card), P0);
        Settle(game);
        Assert.Equal(Zone.Battlefield, game.State.Object(card).Zone);
    }

    /// <summary>"You may cast a creature spell from your graveyard this turn. If you do, it enters with a finality counter on it and is a Vampire in addition to its other types."</summary>
    [Fact]
    public void The_tomb_of_aclazotz_s_creature_enters_a_vampire_with_a_finality_counter()
    {
        var game = Start();
        var tomb = Put(game, Cards.Named("Tarrian's Journal // The Tomb of Aclazotz").Back, P0);
        var bear = Put(game, Bear, P0, Zone.Graveyard);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == tomb && x.Text.Contains("cast")), P0);
        Settle(game);
        CastFrom(game, bear);
        Assert.Equal(1, Counters(game, bear, "finality"));
        Assert.Equal(["Bear", "Vampire"], Characteristics.Of(game.State, game.State.Object(bear)).Subtypes.Order());
    }

    /// <summary>"You may play target snow permanent card from your graveyard this turn. If you do, it enters tapped": a spell or a land.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Kaldring_s_permanent_enters_tapped(bool land)
    {
        var game = Start();
        var staff = Put(game, Cards.Named("Jorn, God of Winter // Kaldring, the Rimestaff").Back, P0);
        var snow = Put(game, (land ? Cards.Basic("Forest") : Bear) with { Supertypes = ["Snow"] }, P0, Zone.Graveyard);
        Activate(game, staff);
        if (land)
        {
            game.Emit(new PriorityGiven(P0));
            game.Take(game.LegalActions(P0).OfType<PlayLand>().First(x => x.Card == snow), P0);
            Settle(game);
        }
        else
            CastFrom(game, snow);
        Assert.Equal((Zone.Battlefield, true), (game.State.Object(snow).Zone, game.State.Object(snow).Tapped));
    }

    [Fact]
    public void Edgar_s_artifact_enters_tapped()
    {
        var game = Start();
        Put(game, Cards.Named("Edgar, Master Machinist"), P0);
        var rock = Put(game, Bear with { Types = ["Artifact"], Subtypes = [], Power = null, Toughness = null }, P0, Zone.Graveyard);
        CastFrom(game, rock);
        Assert.True(game.State.Object(rock).Tapped);
    }

    [Fact]
    public void Intrepid_paleontologist_s_dinosaur_enters_with_a_finality_counter()
    {
        var game = Start();
        var digger = Put(game, Cards.Named("Intrepid Paleontologist"), P0);
        var dinosaur = Put(game, Bear with { Subtypes = ["Dinosaur"] }, P0, Zone.Graveyard);
        Mana(game, (Color.Green, 2));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == digger && x.Text.Contains("xile")), P0);
        Settle(game);
        Assert.Equal(Zone.Exile, game.State.Object(dinosaur).Zone);
        CastFrom(game, dinosaur);
        Assert.Equal(1, Counters(game, dinosaur, "finality"));
    }

    [Theory]
    [InlineData("Worldheart Phoenix", "+1/+1", 2)]
    [InlineData("Hundred-Battle Veteran", "finality", 1)]
    public void Cast_from_the_graveyard_it_enters_with_counters(string name, string kind, int count)
    {
        var game = Start();
        var card = Put(game, Cards.Named(name), P0, Zone.Graveyard);
        CastFrom(game, card);
        Assert.Equal(count, Counters(game, card, kind));
        var other = Put(game, Cards.Named(name), P0, Zone.Hand);
        CastFrom(game, other);
        Assert.Equal(0, Counters(game, other, kind));
    }

    /// <summary>"Permanents you control have '… put an additional +1/+1 counter on it. This ability triggers only once each turn'": it had answered its own counter without end.</summary>
    [Fact]
    public void Cursed_wombat_adds_one_counter_once_each_turn()
    {
        var game = Start();
        Put(game, Cards.Named("Cursed Wombat"), P0);
        var bear = Put(game, Bear, P0);
        game.Emit(new CountersChanged(bear, "+1/+1", 1));
        Settle(game);
        Assert.Equal(2, Counters(game, bear, "+1/+1"));
        game.Emit(new CountersChanged(bear, "+1/+1", 1));
        Settle(game);
        Assert.Equal(3, Counters(game, bear, "+1/+1"));
    }

    [Fact]
    public void Dionus_untaps_an_elf_once_each_turn()
    {
        var game = Start();
        Put(game, Cards.Named("Dionus, Elvish Archdruid"), P0);
        var elf = Put(game, Bear with { Subtypes = ["Elf"] }, P0);
        for (var i = 0; i < 2; i++)
        {
            game.Tap(elf);
            Settle(game);
        }
        Assert.Equal((1, true), (Counters(game, elf, "+1/+1"), game.State.Object(elf).Tapped));
    }

    [Fact]
    public void Well_rested_works_once_each_turn()
    {
        var game = Start();
        var bear = Put(game, Bear, P0);
        game.Emit(new Attached(Put(game, Cards.Named("Well Rested"), P0), bear));
        for (var i = 0; i < 2; i++)
        {
            game.Tap(bear);
            game.Untap(bear);
            Settle(game);
        }
        Assert.Equal((2, 22), (Counters(game, bear, "+1/+1"), Life(game, P0)));
    }

    [Fact]
    public void Kellan_s_exiled_card_can_be_played()
    {
        var game = Start();
        var kellan = Put(game, Cards.Named("Kellan, Planar Trailblazer"), P0);
        Mana(game, (Color.Red, 2));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == kellan), P0);
        Settle(game);
        var top = Top(game, Bear, P0);
        Hit(game, kellan, P1, 2);
        Assert.Equal(Zone.Exile, game.State.Object(top).Zone);
        CastFrom(game, top);
    }

    [Fact]
    public void Time_lord_regeneration_puts_the_next_one_onto_the_battlefield()
    {
        var game = Start();
        var doctor = Put(game, Bear with { Subtypes = ["TimeLord"] }, P0);
        var next = Top(game, Bear with { Name = "Next", Subtypes = ["TimeLord"] }, P0);
        Top(game, Cards.Basic("Forest"), P0);
        Spell(game, "Time Lord Regeneration", (Color.Blue, 5), (Color.White, 5), (Color.Black, 5), (Color.Red, 5), (Color.Green, 5));
        game.MoveToZone(doctor, Zone.Graveyard, P0);
        Settle(game);
        Assert.Equal(Zone.Battlefield, game.State.Object(next).Zone);
    }

    [Fact]
    public void Estrid_s_invocation_comes_back()
    {
        var game = Start();
        Put(game, Bear with { Name = "Glory", Types = ["Enchantment"], Subtypes = [], Power = null, Toughness = null }, P0);
        var copy = Enter(game, "Estrid's Invocation");
        var before = game.State.Object(copy).ZoneChangeCount;
        To(game, Step.Upkeep, P0);
        Assert.Equal(Zone.Battlefield, game.State.Object(copy).Zone);
        Assert.True(game.State.Object(copy).ZoneChangeCount > before);
    }

    /// <summary>"{15}, exile {this}: …. This ability costs {X} less to activate, where X is this creature's power": the Bracelet goes, and not the creature.</summary>
    [Theory]
    [InlineData(6, false)]
    [InlineData(7, true)]
    public void The_dominion_bracelet_costs_less_by_the_creature_s_power(int mana, bool can)
    {
        var game = Start();
        var giant = Put(game, Creature("Giant", 7, 7), P0);
        var bracelet = Put(game, Cards.Named("The Dominion Bracelet"), P0);
        game.Emit(new Attached(bracelet, giant));
        Mana(game, (Color.Red, mana));
        game.Emit(new PriorityGiven(P0));
        var act = game.LegalActions(P0).OfType<ActivateAbility>().FirstOrDefault(x => x.Source == giant);
        Assert.Equal(can, act is not null);
        if (!can)
            return;
        game.Take(act, P0);
        Settle(game);
        Assert.Equal((Zone.Battlefield, Zone.Exile), (game.State.Object(giant).Zone, game.State.Object(bracelet).Zone));
    }

    [Fact]
    public void Shackles_of_treachery_destroy_the_equipment_on_the_creature()
    {
        var game = Start();
        var bear = Put(game, Bear, P1);
        var blade = Put(game, Bear with { Name = "Blade", Types = ["Artifact"], Subtypes = ["Equipment"], Power = null, Toughness = null }, P1);
        var other = Put(game, Bear with { Name = "Other", Types = ["Artifact"], Subtypes = ["Equipment"], Power = null, Toughness = null }, P1);
        game.Emit(new Attached(blade, bear));
        Spell(game, "Shackles of Treachery", (Color.Red, 3));
        Hit(game, bear, P1, 2);
        Assert.Equal((Zone.Graveyard, Zone.Battlefield), (game.State.Object(blade).Zone, game.State.Object(other).Zone));
    }

    /// <summary>"You may sacrifice an artifact other than {this}": not the Blunderbuss, which is all there is here.</summary>
    [Fact]
    public void Dire_blunderbuss_doesn_t_sacrifice_itself()
    {
        var game = Start();
        var bear = Put(game, Bear, P0);
        var gun = Put(game, Cards.Named("Dire Flail // Dire Blunderbuss").Back, P0);
        game.Emit(new Attached(gun, bear));
        To(game, Step.DeclareAttackers, P0);
        game.Emit(new AttackersDeclared(P0, [bear]));
        Settle(game);
        Assert.Equal(Zone.Battlefield, game.State.Object(gun).Zone);
    }

    /// <summary>Two Bats, each of which returns the Vampire exiled for it and no other.</summary>
    [Fact]
    public void Timothar_s_bat_returns_its_own_vampire()
    {
        var game = Start();
        Put(game, Cards.Named("Timothar, Baron of Bats"), P0);
        ObjectId[] vampires = [Put(game, Bear with { Name = "First", Subtypes = ["Vampire"] }, P0), Put(game, Bear with { Name = "Second", Subtypes = ["Vampire"] }, P0)];
        foreach (var vampire in vampires)
        {
            Mana(game, (Color.Black, 1));
            game.MoveToZone(vampire, Zone.Graveyard, P0);
            Settle(game);
            Assert.Equal(Zone.Exile, game.State.Object(vampire).Zone);
        }
        var bats = game.State.Battlefield.Where(x => x.Card.IsToken).Select(x => x.Id).OrderBy(x => x.Value).ToList();
        Assert.Equal(2, bats.Count);
        Hit(game, bats[1], P1, 1);
        Assert.Equal((Zone.Exile, Zone.Battlefield, 1), (game.State.Object(vampires[0]).Zone, game.State.Object(vampires[1]).Zone, Tokens(game, P0, "Bat")));
    }

    /// <summary>"Create a … token with '{T}: Add {R}. Spend this mana only to cast a planeswalker spell.'"</summary>
    [Fact]
    public void Commodore_guff_s_wizard_pays_only_for_planeswalkers()
    {
        var game = Start();
        var guff = Put(game, Cards.Named("Commodore Guff"), P0);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == guff && x.Text.Contains("reate")), P0);
        Settle(game);
        Assert.Equal(1, Tokens(game, P0, "Wizard"));
        game.Emit(new SummoningSicknessCleared(P0));
        var bear = Put(game, Bear with { ManaCost = ManaCost.Parse("{R}") }, P0, Zone.Hand);
        var walker = Put(game, Bear with { Name = "Walker", ManaCost = ManaCost.Parse("{R}"), Types = ["Planeswalker"], Subtypes = [], Power = null, Toughness = null }, P0, Zone.Hand);
        game.Emit(new PriorityGiven(P0));
        Assert.Equal([walker], game.LegalActions(P0).OfType<CastSpell>().Select(x => x.Card).Where(x => x == bear || x == walker).Distinct());
    }

    [Fact]
    public void Quicksmith_spy_s_artifact_draws_for_you()
    {
        var game = Start();
        var rock = Put(game, Bear with { Types = ["Artifact"], Subtypes = [], Power = null, Toughness = null }, P0);
        Enter(game, "Quicksmith Spy");
        EmptyHand(game, P0);
        Activate(game, rock);
        Assert.Equal(1, Hand(game));
    }

    [Fact]
    public void Warriors_lesson_draws_for_you()
    {
        var game = Start();
        var bear = Put(game, Bear, P0);
        Spell(game, "Warriors' Lesson", (Color.Green, 1));
        EmptyHand(game, P0);
        Hit(game, bear, P1, 2);
        Assert.Equal(1, Hand(game));
    }

    /// <summary>"{T}, unattach {this}: It deals 1 damage to any target. Return {this} to its owner's hand": the Boomerang does and goes, and not the creature.</summary>
    [Fact]
    public void Razor_boomerang_comes_back_to_the_hand()
    {
        var game = Start();
        var bear = Put(game, Bear, P0);
        var boomerang = Put(game, Cards.Named("Razor Boomerang"), P0);
        game.Emit(new Attached(boomerang, bear));
        Activate(game, bear);
        Assert.Equal((Zone.Hand, Zone.Battlefield), (game.State.Object(boomerang).Zone, game.State.Object(bear).Zone));
        Assert.Equal(boomerang, Assert.Single(game.Log.OfType<DamageDealt>()).Source);
    }

    /// <summary>Says no the first time, then yes; keeps what it was asked.</summary>
    sealed class NoThenYes : IDecisionMaker
    {
        readonly Eager _else = new();
        public readonly List<string> Asked = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is not YesNo asked) return _else.Decide(state, decision);
            Asked.Add(asked.Prompt);
            return new DecisionResponse(Yes: Asked.Count > 1);
        }
    }

    /// <summary>"You may gain that much life. Do this only once each turn": declined at first, it is offered again until it has been done.</summary>
    [Fact]
    public void Declining_leaves_it_open_for_later_in_the_turn()
    {
        var maker = new NoThenYes();
        var game = Start(maker);
        Mark(game, "Earth Kingdom General", P0);
        Settle(game);
        maker.Asked.Clear();
        var bear = Put(game, Bear, P0);
        foreach (var _ in new int[3])
        {
            game.Emit(new CountersChanged(bear, "+1/+1", 1, P0));
            Settle(game);
        }
        Assert.Equal((2, 21), (maker.Asked.Count, Life(game, P0)));
    }

    /// <summary>"You may discard a card. If you do, draw a card. Do this only once each turn".</summary>
    [Fact]
    public void Declining_a_discard_leaves_it_open_too()
    {
        var maker = new NoThenYes();
        var game = Start(maker);
        Mark(game, "Irreverent Gremlin", P0);
        Settle(game);
        maker.Asked.Clear();
        foreach (var _ in new int[2]) Put(game, Bear, P0, Zone.Hand);
        foreach (var _ in new int[3]) { Put(game, Bear, P0); Settle(game); }
        Assert.Equal((2, 1), (maker.Asked.Count, game.Log.OfType<Drew>().Count()));
    }

    /// <summary>"If there are three or more collection counters on it, sacrifice it. If you do, draw a card, then you may put a plains card …".</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Sacrificed_under_a_condition_is_done(bool yes)
    {
        var game = Start(new Eager(yes));
        Top(game, Cards.Basic("Plains"), P0);
        Top(game, Bear, P0);
        var levy = Mark(game, "Charitable Levy", P0);
        game.Emit(new CountersChanged(levy, "collection", 2));
        FreeCast(game, Put(game, Named("Overpowering Attack"), P0, Zone.Hand));
        Assert.Equal((Zone.Graveyard, 1, yes ? 1 : 0), (In(game, levy), Hand(game), On(game, P0, x => x.Card.Name == "Plains")));
    }

    /// <summary>"If it has six or more quest counters on it, sacrifice it. If you do, put a dragon card from your hand onto the battlefield".</summary>
    [Fact]
    public void Sacrificed_under_a_condition_brings_the_dragon()
    {
        var game = Start();
        var dragon = Put(game, Creature("Drake", 5, 5, "Dragon"), P0, Zone.Hand);
        var quest = Mark(game, "Last Light of Durin's Day", P0);
        game.Emit(new CountersChanged(quest, "quest", 5));
        Put(game, Cards.Basic("Mountain"), P0);
        Settle(game);
        Assert.Equal((Zone.Graveyard, Zone.Battlefield), (In(game, quest), In(game, dragon)));
    }

    /// <summary>"If …, sacrifice this saga. If you do, create a dragon token".</summary>
    [Fact]
    public void A_saga_sacrificed_under_a_condition_makes_its_dragon()
    {
        var game = Start();
        foreach (var i in new int[3]) Put(game, Rock("Gold", 0, "Artifact") with { Subtypes = ["Treasure"] }, P0);
        var saga = Mark(game, "The Misty Mountains Cold", P0);
        Settle(game);
        if (Tokens(game, 0).Count == 0) { game.Emit(new CountersChanged(saga, "lore", 1)); Settle(game); }
        Assert.Equal((Zone.Graveyard, 1), (In(game, saga), Tokens(game, 0).Count(x => Is(game, x.Id, "Dragon"))));
    }

    /// <summary>"If it's an artifact card, exile it. If you do, create a token that's a copy of it".</summary>
    [Fact]
    public void Exiled_under_a_condition_is_done()
    {
        var game = Start();
        var leo = Mark(game, "Leonardo da Vinci", P0);
        var rock = Top(game, Rock("Relic", 1, "Artifact"), P0);
        Mana(game, (Color.Blue, 3));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Single(x => x.Source == leo && x.Text.Contains("discard")), P0);
        Settle(game);
        Assert.Equal((Zone.Exile, "Relic"), (In(game, rock), string.Join(",", Tokens(game, 0).Select(x => x.Card.Name))));
    }

    /// <summary>"You may return target creature to its owner's hand if its power is less than this creature's power".</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void An_if_about_the_target_waits_for_it(bool small)
    {
        var game = Start();
        var foe = Put(game, Creature("Foe", small ? 1 : 9, 9), P1);
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        Attack(game, Mark(game, "Sage-Eye Avengers", P0));
        Assert.Equal(small ? Zone.Hand : Zone.Battlefield, In(game, foe));
    }

    /// <summary>"You may tap target creature", "you may destroy target creature if it's tapped".</summary>
    [Theory]
    [InlineData("{W}")]
    [InlineData("{B}")]
    public void An_if_about_the_target_is_not_the_triggers(string cost)
    {
        var game = Start();
        var liege = Mark(game, "Deathbringer Liege", P0);
        var foe = Put(game, Creature("Foe", 2, 9), P1);
        if (cost == "{B}") game.Emit(new Tapped(foe));
        var dark = Put(game, Creature("Dark", 2, 2) with { ManaCost = ManaCost.Parse(cost), Colors = [cost == "{W}" ? Color.White : Color.Black] }, P0, Zone.Hand);
        FreeCast(game, dark);
        Assert.Equal((3, true, cost == "{W}", cost == "{W}" ? Zone.Battlefield : Zone.Graveyard), (Power(game, dark), game.Log.OfType<Triggered>().Any(), In(game, foe) == Zone.Battlefield && game.State.Object(foe).Tapped, In(game, foe)));
    }

    static ObjectId OnStack(Game game, string name, params (Color, int)[] mana)
    {
        var card = Put(game, Cards.Named(name), P0, Zone.Hand);
        Mana(game, mana);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card), P0);
        return card;
    }

    /// <summary>Least of numbers, targets by name.</summary>
    sealed class LeastAt(string name) : IDecisionMaker
    {
        readonly Fed _else = new(name);

        public DecisionResponse Decide(GameState state, Decision decision) => decision is ChooseNumber n ? new DecisionResponse(Number: n.Min) : _else.Decide(state, decision);
    }

    /// <summary>"Can't become untapped": not by an effect either.</summary>
    [Theory]
    [InlineData("Frozen in Ice")]
    [InlineData("Blossombind")]
    [InlineData("Spider-Woman, Secret Agent")]
    public void What_cant_become_untapped_stays_tapped(string name)
    {
        var game = Start(new Fed("Foe"));
        var foe = Put(game, Creature("Foe", 2, 2), P1);
        FreeCast(game, Put(game, Named(name), P0, Zone.Hand));
        Assert.True(game.State.Object(foe).Tapped);
        FreeCast(game, Put(game, Named("Threaten"), P0, Zone.Hand));
        Assert.Equal((P0, true), (game.State.Object(foe).Controller, game.State.Object(foe).Tapped));
    }

    /// <summary>"If you controlled a mount as you cast this spell": gone since still counts, come since doesn't.</summary>
    [Theory]
    [InlineData("Draconic Roar", "Dragon", true)]
    [InlineData("Draconic Roar", "Dragon", false)]
    [InlineData("Faerie Fencing", "Faerie", true)]
    [InlineData("Faerie Fencing", "Faerie", false)]
    [InlineData("Steer Clear", "Mount", true)]
    [InlineData("Steer Clear", "Mount", false)]
    public void What_was_controlled_as_the_spell_was_cast(string name, string type, bool had)
    {
        var game = Start(new LeastAt("Foe"));
        var foe = Put(game, Creature("Foe", 9, 9), P1);
        game.Emit(new StepBegan(Step.DeclareAttackers, P1));
        game.Emit(new AttackersDeclared(P1, [foe], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(foe, TargetRef.Of(P0))));
        var kin = had ? Put(game, Creature("Kin", 1, 1, type), P0) : default;
        var spell = OnStack(game, name, (Color.Red, 2), (Color.Black, 1), (Color.White, 1));
        if (had) game.MoveToZone(kin, Zone.Graveyard, P0); else Put(game, Creature("Kin", 1, 1, type), P0);
        Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, spell));
        var got = name == "Draconic Roar" ? 20 - Life(game, P1) : name == "Steer Clear" ? game.State.Object(foe).Damage : 9 - Power(game, foe);
        Assert.Equal(name == "Draconic Roar" ? (had ? 3 : 0) : name == "Steer Clear" ? (had ? 4 : 2) : (had ? 3 : 0), got);
    }

    /// <summary>"When this creature enters, if you … controlled a dragon as you cast this spell, draw a card".</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void What_was_controlled_as_the_creature_was_cast(bool had)
    {
        var game = Start(new Eager(false));
        var kin = had ? Put(game, Creature("Kin", 1, 1, "Dragon"), P0) : default;
        OnStack(game, "Orator of Ojutai", (Color.White, 2));
        if (had) game.MoveToZone(kin, Zone.Graveyard, P0); else Put(game, Creature("Kin", 1, 1, "Dragon"), P0);
        Settle(game);
        Assert.Equal(had ? 1 : 0, Hand(game));
    }

    /// <summary>"This creature enters with a +1/+1 counter on it if you … controlled a dragon as you cast this spell".</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_counter_for_what_was_controlled_as_it_was_cast(bool had)
    {
        var game = Start(new Eager(false));
        var kin = had ? Put(game, Creature("Kin", 1, 1, "Dragon"), P0) : default;
        var card = OnStack(game, "Scaleguard Sentinels", (Color.Green, 2));
        if (had) game.MoveToZone(kin, Zone.Graveyard, P0); else Put(game, Creature("Kin", 1, 1, "Dragon"), P0);
        Settle(game);
        Assert.Equal(had ? 1 : 0, Counters(game, card));
    }

    /// <summary>"If you … controlled a dragon as you cast this spell, you gain 4 life".</summary>
    [Fact]
    public void A_dragon_come_since_doesnt_count()
    {
        var game = Start(new Eager(false));
        Put(game, Bear, P1);
        OnStack(game, "Foul-Tongue Invocation", (Color.Black, 3));
        Put(game, Creature("Kin", 1, 1, "Dragon"), P0);
        Settle(game);
        Assert.Equal(20, Life(game, P0));
    }

    /// <summary>"Counter target spell unless its controller pays {1}. If you … controlled a dragon as you cast this spell, counter that spell instead".</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_dragon_come_since_doesnt_counter(bool dragon)
    {
        var game = Start(new Eager(false));
        var bear = Put(game, Bear, P1, Zone.Hand);
        game.Emit(new ManaAdded(P1, Color.Green, 6));
        game.Emit(new TurnBegan(2, P1)); game.Emit(new StepBegan(Step.Main1, P1)); game.Emit(new PriorityGiven(P1));
        game.Emit(new ManaAdded(P1, Color.Green, 6));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == bear), P1);
        OnStack(game, "Silumgar's Scorn", (Color.Blue, 2));
        if (dragon) Put(game, Creature("Kin", 1, 1, "Dragon"), P0);
        Settle(game);
        Assert.Equal(Zone.Battlefield, In(game, bear));
    }

    /// <summary>"You may cast that card for as long as it remains exiled": a land exiled so is neither cast nor played.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_land_is_not_cast_from_exile(bool land)
    {
        var game = Start();
        foreach (var x in game.P1().Library.ToList()) game.Emit(new ZoneMoved(x, Zone.Library, Zone.Exile, P1));
        var card = Top(game, land ? Cards.Basic("Plains") : Bear, P1);
        Enter(game, "Gonti, Lord of Luxury");
        Assert.Equal(Zone.Exile, In(game, card));
        Mana(game, (Color.Red, 5));
        game.Emit(new PriorityGiven(P0));
        Assert.Equal((!land, false), (game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card), game.LegalActions(P0).OfType<PlayLand>().Any(x => x.Card == card)));
    }

    /// <summary>"Exile the top card of that player's library. Until end of turn, you may cast that card" (Ragavan): likewise.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Ragavan_plays_no_lands(bool land)
    {
        var game = Start();
        var card = Top(game, land ? Cards.Basic("Plains") : Bear, P1);
        Hit(game, Mark(game, "Ragavan, Nimble Pilferer", P0), P1, 2);
        Settle(game);
        Assert.Equal(Zone.Exile, In(game, card));
        Mana(game, (Color.Green, 5));
        game.Emit(new StepBegan(Step.Main2, P0));
        game.Emit(new PriorityGiven(P0));
        Assert.Equal((!land, false), (game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card), game.LegalActions(P0).OfType<PlayLand>().Any(x => x.Card == card)));
    }

    static void Loyal(Game game, ObjectId walker, int loyalty, string text)
    {
        game.Emit(new CountersChanged(walker, "loyalty", loyalty - game.State.Object(walker).CountersOf("loyalty")));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == walker && x.Text.Contains(text)), P0);
        Settle(game);
    }

    /// <summary>"[−7]: Sorin deals 13 damage to any target" with seven counters: Sorin is gone, and deals it still.</summary>
    [Theory]
    [InlineData("Ajani Vengeant", 2, "3 damage", 3)]
    [InlineData("Ajani Vengeant", 4, "3 damage", 3)]
    [InlineData("Sorin the Mirthless", 7, "13 damage", 13)]
    [InlineData("Sorin the Mirthless", 9, "13 damage", 13)]
    [InlineData("Ajani Unrelenting", 3, "4 damage", 4)]
    [InlineData("Ajani Unrelenting", 5, "4 damage", 4)]
    public void A_planeswalker_gone_for_its_cost_deals_its_damage(string name, int loyalty, string text, int damage)
    {
        var game = Start(new Fed("Foe"));
        var foe = Put(game, Creature("Foe", 1, 30), P1);
        Loyal(game, Mark(game, name, P0), loyalty, text);
        Assert.Equal(damage, game.State.Object(foe).Damage);
    }

    /// <summary>"Ajani deals 3 damage to any target": this one, whoever else is an Ajani.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Another_Ajani_deals_nothing(bool another)
    {
        var game = Start(new Fed("Foe"));
        var foe = Put(game, Creature("Foe", 1, 30), P1);
        if (another) { var b = Mark(game, "Ajani, Sleeper Agent", P1); game.Emit(new CountersChanged(b, "loyalty", 4)); }
        Loyal(game, Mark(game, "Ajani Vengeant", P0), 5, "3 damage");
        Assert.Equal(3, game.State.Object(foe).Damage);
    }

    /// <summary>"Until end of turn, Gideon becomes a 4/4 human soldier creature": this one.</summary>
    [Fact]
    public void Another_Gideon_stays_as_it_is()
    {
        var game = Start();
        var theirs = Mark(game, "Gideon, Ally of Zendikar", P1);
        game.Emit(new CountersChanged(theirs, "loyalty", 4));
        var mine = Mark(game, "Gideon of the Trials", P0);
        Loyal(game, mine, 4, "4/4");
        Assert.Equal((true, false), (Is(game, mine, "Creature"), Is(game, theirs, "Creature")));
    }

    /// <summary>"The number of cards put into their graveyard … this turn": the enchanted player's, whoever's end step it is.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Fraying_Sanity_counts_the_enchanted_players_cards(bool theirs)
    {
        var game = Start();
        var aura = Put(game, Named("Fraying Sanity"), P0);
        game.Emit(new Attached(aura, null, P1));
        foreach (var i in new int[2]) game.MoveToZone(Put(game, Bear, theirs ? P1 : P0), Zone.Graveyard);
        var library = game.P1().Library.Count;
        To(game, Step.End, P0);
        Assert.Equal(theirs ? 2 : 0, library - game.P1().Library.Count);
    }

    sealed class Votes(string word) : IDecisionMaker
    {
        readonly Eager _else = new();
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseOne one && one.Options.FindIndex(x => x.Contains(word, StringComparison.OrdinalIgnoreCase)) is >= 0 and var at ? DecisionResponse.Choose(at) : _else.Decide(state, decision);
    }

    /// <summary>"Each opponent sacrifices a creature … for each death vote and discards a card for each taxes vote".</summary>
    [Theory]
    [InlineData("death")]
    [InlineData("taxes")]
    public void Each_opponent_sacrifices_and_discards(string word)
    {
        var game = Start(new Votes(word), new Votes(word));
        foreach (var p in new[] { P0, P1 }) foreach (var i in new int[3]) { Put(game, Bear, p); Put(game, Bear, p, Zone.Hand); }
        FreeCast(game, Put(game, Named("Capital Punishment"), P0, Zone.Hand));
        Assert.Equal(word == "death" ? (3, 1, 3, 3) : (3, 3, 3, 1), (On(game, P0, x => x.Card.Name == "Test Bear"), On(game, P1, x => x.Card.Name == "Test Bear"), Hand(game), game.P1().Hand.Count));
    }

    /// <summary>"Then you put the creature card onto the battlefield under your control".</summary>
    [Fact]
    public void Telemin_Performance_puts_the_creature_onto_the_battlefield()
    {
        var game = Start();
        var beast = Top(game, Bear, P1);
        var land = Top(game, Cards.Basic("Plains"), P1);
        FreeCast(game, Put(game, Named("Telemin Performance"), P0, Zone.Hand));
        Assert.Equal(("Battlefield,Graveyard", P0), (Zones(game, beast, land), game.State.Object(beast).Controller));
    }

    /// <summary>Picks the first target it's offered the first time, the second the next.</summary>
    sealed class Another : IDecisionMaker
    {
        readonly Eager _else = new();
        int _times;

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is not ChooseTargets targets)
                return _else.Decide(state, decision);
            var name = "T" + _times++;
            return DecisionResponse.Of(targets.Candidates.Where(x => x.IsObject && state.Object(x.Object.Value)?.Card.Name == name).Take(1));
        }
    }

    /// <summary>"When you next activate an exhaust ability …, copy it. You may choose new targets for the copy".</summary>
    [Fact]
    public void Pit_Automaton_asks_for_the_copys_targets_once_there_is_a_copy()
    {
        var game = Start(new Another());
        var pit = Mark(game, "Pit Automaton", P0);
        var tester = Put(game, new CardDefinition("Exhaust Tester", ManaCost.Parse("{2}"), [], ["Creature"], ["Construct"], 2, 2, null,
            [new ActivatedAbility([new PayMana(["{1}"])], new Destroy(new ObjectSelector(Quantifier.Target, new ObjectFilter(Kinds: [new Term("Creature", "CardType")])))), new ActivationLimits([new Timing("Exhaust")])], [], []), P0);
        var foes = Enumerable.Range(0, 2).Select(i => Put(game, Creature("T" + i, 2, 2), P1)).ToList();
        Mana(game, (Color.Red, 3));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Last(a => a.Source == pit), P0);
        Settle(game);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(a => a.Source == tester), P0);
        Settle(game);
        Assert.Equal("Graveyard,Graveyard", Zones(game, [.. foes]));
    }

    /// <summary>"For each land destroyed this way, its controller may search their library".</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Whose_land_was_destroyed_searches(bool theirs)
    {
        var game = Start(new Most(), new Most());
        var odd = Put(game, Cards.Basic("Forest") with { Name = "Odd", Supertypes = [], Subtypes = [] }, theirs ? P1 : P0);
        Enter(game, "Krenko's Buzzcrusher");
        Assert.Equal((Zone.Graveyard, theirs ? 0 : 1, theirs ? 1 : 0), (In(game, odd), game.State.Battlefield.Count(x => x.Card.IsLand && x.Controller == P0 && x.Tapped), game.State.Battlefield.Count(x => x.Card.IsLand && x.Controller == P1 && x.Tapped)));
    }

    /// <summary>"Create a token that's a copy of it": of the card exiled, not of Nahiri.</summary>
    [Fact]
    public void Nahiri_copies_the_card_exiled()
    {
        var game = Start();
        var nahiri = Mark(game, "Nahiri, the Unforgiving", P0);
        var dead = Put(game, Creature("Dead", 3, 3), P0, Zone.Graveyard);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == nahiri && x.Text.Contains("copy")), P0);
        Settle(game);
        Assert.Equal(Zone.Exile, In(game, dead));
        Assert.Equal(["Dead"], Tokens(game, 0).Select(x => x.Card.Name));
    }

    /// <summary>"If the sacrificed creature was a Hamster, draw X cards".</summary>
    [Fact]
    public void Minsc_and_Boo_draw_for_a_hamster()
    {
        var game = Start();
        var minsc = Mark(game, "Minsc & Boo, Timeless Heroes", P0);
        var boo = Put(game, Creature("Ham", 4, 4, "Hamster"), P0);
        var hand = Hand(game);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == minsc && x.Text.Contains("sacrifice", StringComparison.OrdinalIgnoreCase)), P0);
        Settle(game);
        Assert.Equal((Zone.Graveyard, hand + 4, 4), (In(game, boo), Hand(game), game.Log.OfType<DamageDealt>().Sum(x => x.Amount)));
    }

    /// <summary>"A Vehicle or artifact creature spell": a Vehicle that is no creature too.</summary>
    [Fact]
    public void Sanwell_casts_a_vehicle()
    {
        var game = Start();
        var sanwell = Mark(game, "Sanwell, Avenger Ace", P0);
        var car = Top(game, Rock("Car", 2, "Artifact") with { Subtypes = ["Vehicle"] }, P0);
        Mana(game, (Color.Green, 5));
        game.Emit(new Tapped(sanwell));
        Settle(game);
        Assert.Equal(Zone.Battlefield, In(game, car));
    }

    /// <summary>"Each opponent chooses a creature … among creatures they control".</summary>
    [Fact]
    public void Each_opponent_chooses_among_their_own()
    {
        var game = Start();
        var mine = Put(game, Creature("Mine", 9, 9) with { ManaCost = ManaCost.Parse("{9}") }, P0);
        var (big, small) = (Put(game, Creature("Big", 5, 5) with { ManaCost = ManaCost.Parse("{5}") }, P1), Put(game, Creature("Small", 1, 1), P1));
        var saga = Mark(game, "Summon: Valefor", P0);
        Settle(game);
        if (In(game, big) == Zone.Battlefield) { game.Emit(new CountersChanged(saga, "lore", 1)); Settle(game); }
        Assert.Equal("Battlefield,Hand,Battlefield", Zones(game, mine, big, small));
    }

    static string Zones(Game game, params ObjectId[] ids) => string.Join(",", ids.Select(x => In(game, x)));

    /// <summary>"At the beginning of your upkeep, discard a card if you don't control an Ogre": no intervening "if", so it's asked as the ability resolves, and only then.</summary>
    [Theory]
    [InlineData(true, false, 1)]
    [InlineData(false, true, 0)]
    public void A_closing_if_is_asked_on_resolution_only(bool before, bool after, int discarded)
    {
        var game = Start();
        Mark(game, "Gutwrencher Oni", P0);
        var ogre = before ? Put(game, Creature("Ogre", 1, 1, "Ogre"), P0) : default;
        Put(game, Bear, P0, Zone.Hand);
        var hand = Hand(game);
        game.Emit(new StepBegan(Step.Upkeep, P0));
        game.CheckStateAndTriggers();
        Assert.Single(game.State.Stack);
        if (before) game.MoveToZone(ogre, Zone.Graveyard, P0);
        if (after) Put(game, Creature("Ogre", 1, 1, "Ogre"), P0);
        Settle(game);
        Assert.Equal(discarded, hand - Hand(game));
    }

    /// <summary>"Target creature an opponent controls gets -4/-4 until end of turn if you gained life this turn": life gained in answer to it counts.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Life_gained_since_the_trigger_counts(bool gained)
    {
        var game = Start();
        var foe = Put(game, Creature("Foe", 9, 9), P1);
        Put(game, Named("Poisoner's Apprentice"), P0);
        game.CheckStateAndTriggers();
        Assert.Single(game.State.Stack);
        if (gained) game.Emit(new LifeChanged(P0, 1, "test"));
        Settle(game);
        Assert.Equal(gained ? 5 : 9, Power(game, foe));
    }
    /// <summary>What reading by rules took over from written records, played: each as its card says.</summary>
    [Fact]
    public void Slurrk_itself_dying_with_a_counter_grows_the_others()
    {
        var game = Start();
        var slurrk = Mark(game, "Slurrk, All-Ingesting", P0);
        game.Emit(new CountersChanged(slurrk, "+1/+1", 1));
        var marked = Put(game, Bear, P0);
        game.Emit(new CountersChanged(marked, "+1/+1", 1));
        game.Destroy(slurrk);
        Settle(game);
        Assert.Equal(2, Counters(game, marked));
    }

    [Fact]
    public void Tenuous_Truce_draws_for_both_on_the_enchanted_players_end_step()
    {
        var game = Start();
        game.Emit(new Attached(Put(game, Named("Tenuous Truce"), P0), null, P1));
        var (mine, theirs) = (Hand(game), game.P1().Hand.Count);
        Begin(game, Step.End, P0);
        Assert.Equal((mine, theirs), (Hand(game), game.P1().Hand.Count));
        Begin(game, Step.End, P1);
        Assert.Equal((mine + 1, theirs + 1), (Hand(game), game.P1().Hand.Count));
    }

    [Fact]
    public void Vraska_the_Silencer_returns_the_dead_as_a_treasure()
    {
        var game = Start();
        Mark(game, "Vraska, the Silencer", P0);
        var foe = Put(game, Creature("Foe", 2, 2), P1);
        Mana(game, (Color.Green, 1));
        game.Destroy(foe);
        Settle(game);
        var now = game.State.Object(foe);
        Assert.Equal((Zone.Battlefield, P0, true), (now.Zone, now.Controller, now.Tapped));
        Assert.Equal((true, true, false), (Is(game, foe, "Treasure"), Is(game, foe, "Artifact"), Is(game, foe, "Creature")));
    }

    [Fact]
    public void Coveted_Falcon_takes_back_what_is_yours()
    {
        var game = Start();
        var falcon = Put(game, Named("Coveted Falcon"), P0);
        var lost = Put(game, Creature("Lost", 2, 2), P0);
        Put(game, Creature("Theirs", 2, 2), P1);
        game.Emit(new ControlChanged(lost, P1));
        Attack(game, falcon);
        Assert.Equal(P0, game.State.Object(lost).Controller);
    }

    [Theory]
    [InlineData(4, false)]
    [InlineData(5, true)]
    public void Dust_Animus_enters_with_counters_for_five_untapped_lands(int lands, bool marked)
    {
        var game = Start();
        for (var i = 0; i < lands; i++) Put(game, Cards.Basic("Plains"), P0);
        var animus = Enter(game, "Dust Animus");
        Assert.Equal((marked ? 2 : 0, marked ? 1 : 0), (Counters(game, animus), game.State.Object(animus).CountersOf("lifelink")));
    }

    [Fact]
    public void Polukranos_dying_leaves_one_with_reach_and_one_with_lifelink()
    {
        var game = Start();
        var poly = Put(game, Cards.Named("Polukranos Reborn // Polukranos, Engine of Ruin").Back, P0);
        game.Destroy(poly);
        Settle(game);
        Assert.Equal((2, 1, 1), (Tokens(game, 0).Count(), Tokens(game, 0).Count(x => Has(game, x.Id, "Reach")), Tokens(game, 0).Count(x => Has(game, x.Id, "Lifelink"))));
    }

    [Fact]
    public void Thought_Distortion_exiles_from_hand_and_graveyard()
    {
        var game = Start();
        EmptyHand(game, P1);
        var held = Put(game, Rock("Held", 2, "Artifact"), P1, Zone.Hand);
        var bear = Put(game, Bear, P1, Zone.Hand);
        var dead = Put(game, Rock("Dead", 2, "Artifact"), P1, Zone.Graveyard);
        var land = Put(game, Cards.Basic("Plains"), P1, Zone.Graveyard);
        FreeCast(game, Put(game, Named("Thought Distortion"), P0, Zone.Hand));
        Assert.Equal("Exile,Hand,Exile,Graveyard", Zones(game, held, bear, dead, land));
    }

    [Fact]
    public void Rebuild_the_City_makes_three_animated_copies()
    {
        var game = Start();
        Put(game, Cards.Basic("Forest"), P0);
        FreeCast(game, Put(game, Named("Rebuild the City"), P0, Zone.Hand));
        Assert.Equal(3, Tokens(game, 0).Count(x => Is(game, x.Id, "Land") && Is(game, x.Id, "Creature") && Power(game, x.Id) == 3 && Has(game, x.Id, "Menace") && Has(game, x.Id, "Vigilance")));
    }

    [Fact]
    public void Thousand_Faced_Shadows_token_attacks_and_later_ones_do_not()
    {
        var game = Start(new Fed("Mate"));
        var mate = Put(game, Creature("Mate", 3, 3), P0);
        Attack(game, mate);
        var shadow = Put(game, Named("Thousand-Faced Shadow"), P0, Zone.Hand);
        game.Emit(new ZoneMoved(shadow, Zone.Hand, Zone.Battlefield, P0));
        game.Emit(new Tapped(shadow));
        Settle(game);
        FreeCast(game, Put(game, Named("Gideon's Phalanx"), P0, Zone.Hand));
        Assert.All(Tokens(game, 0).Where(x => x.Card.Name != "Mate"), x => Assert.False(x.Tapped));
        Assert.Equal(4, Tokens(game, 0).Count(x => x.Card.Name != "Mate"));
    }

    /// <summary>"Populate. The token enters tapped and attacking": that one, and no token made after it.</summary>
    [Fact]
    public void Ghireds_token_attacks_and_later_ones_do_not()
    {
        var game = Start();
        var ghired = Enter(game, "Ghired, Conclave Exile");
        Assert.False(Assert.Single(Tokens(game, 0)).Tapped);
        Attack(game, ghired);
        Assert.Equal([false, true], Tokens(game, 0).Select(x => x.Tapped).Order());
        FreeCast(game, Put(game, Named("Gideon's Phalanx"), P0, Zone.Hand));
        Assert.Equal((6, 1), (Tokens(game, 0).Count, Tokens(game, 0).Count(x => x.Tapped)));
    }

    /// <summary>"If you control another Lizard, gain control of that creature …, untap it": that creature, not the Lizard.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Reptilian_Recruiter_untaps_the_creature_taken(bool lizard)
    {
        var game = Start(new Fed("Foe"));
        var liz = lizard ? Put(game, Creature("Liz", 3, 3, "Lizard"), P0) : default;
        if (lizard) game.Emit(new Tapped(liz));
        var foe = Put(game, Creature("Foe", lizard ? 4 : 2, 4), P1);
        game.Emit(new Tapped(foe));
        Enter(game, "Reptilian Recruiter");
        Assert.Equal((P0, false, true, lizard), (game.State.Object(foe).Controller, game.State.Object(foe).Tapped, Has(game, foe, "Haste"), lizard && game.State.Object(liz).Tapped));
    }

    /// <summary>Both conditions true: the creature aimed at still.</summary>
    [Fact]
    public void Reptilian_Recruiter_leaves_the_Lizard_alone()
    {
        var game = Start(new Fed("Foe"));
        var liz = Put(game, Creature("Liz", 3, 3, "Lizard"), P0);
        game.Emit(new Tapped(liz));
        var foe = Put(game, Creature("Foe", 1, 4), P1);
        game.Emit(new Tapped(foe));
        Enter(game, "Reptilian Recruiter");
        Assert.Equal((P0, false, true, true, false), (game.State.Object(foe).Controller, game.State.Object(foe).Tapped, Has(game, foe, "Haste"), game.State.Object(liz).Tapped, Has(game, liz, "Haste")));
    }

    /// <summary>"It deals X plus 2 damage instead": the spell, and not the modified creature.</summary>
    [Fact]
    public void Flame_Discharge_itself_deals_the_damage()
    {
        var game = Start(new Fed("Foe"));
        var mine = Put(game, Creature("Mine", 2, 9), P0);
        game.Emit(new CountersChanged(mine, "+1/+1", 1));
        var foe = Put(game, Creature("Foe", 3, 30), P1);
        var spell = Put(game, Named("Flame Discharge"), P0, Zone.Hand);
        Mana(game, (Color.Red, 4));
        Cast(game, spell);
        var hit = Assert.Single(game.Log.OfType<DamageDealt>());
        Assert.Equal((spell, TargetRef.Of(foe), 5), (hit.Source.Value, hit.Target, hit.Amount));
    }

    /// <summary>"Search your library for up to X …, where X is the number of lands you control, put them onto the battlefield tapped": the cards found.</summary>
    [Theory]
    [InlineData("Boundless Realms")]
    [InlineData("Prismatic Undercurrents")]
    public void The_cards_found_and_not_what_x_counted(string name)
    {
        var game = Start();
        var lands = Enumerable.Range(0, 2).Select(_ => Put(game, Cards.Basic("Forest"), P0)).ToList();
        var others = new[] { Put(game, Bear, P0) };
        var library = game.P0().Library.Count;
        FreeCast(game, Put(game, Named(name), P0, Zone.Hand));
        var found = name[0] == 'B' ? 2 : 1;
        Assert.All(lands.Concat(others), x => Assert.Equal((Zone.Battlefield, false), (In(game, x), game.State.Object(x).Tapped)));
        Assert.Equal((library - found, name[0] == 'B' ? 0 : 1, name[0] == 'B' ? 4 : 2), (game.P0().Library.Count, Hand(game), On(game, P0, x => x.Card.IsLand)));
    }

    /// <summary>"For each permanent put into a graveyard this way, its controller creates …".</summary>
    [Theory]
    [InlineData("Terastodon")]
    [InlineData("Soul of Emancipation")]
    public void Its_controller_is_of_what_was_destroyed(string name)
    {
        var game = Start(new Fed("Rock"));
        Put(game, Rock("Rock", 1, "Artifact"), P1);
        Enter(game, name);
        Assert.Equal((0, 1), (Tokens(game, 0).Count, Tokens(game, 1).Count));
    }

    /// <summary>"{this} deals damage equal to that spell's power to its controller": to the controller of the spell countered.</summary>
    [Fact]
    public void Essence_Backlash_burns_the_countered_spells_controller()
    {
        var game = Start();
        var bear = Put(game, Bear, P1, Zone.Hand);
        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        game.Emit(new StepBegan(Step.Main1, P1));
        game.Emit(new ManaAdded(P1, Color.Green, 6));
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == bear), P1);
        FreeCast(game, Put(game, Named("Essence Backlash"), P0, Zone.Hand));
        Assert.Equal((Zone.Graveyard, 20, 18), (In(game, bear), Life(game, P0), Life(game, P1)));
    }

    /// <summary>"For each player, destroy up to one target creature that player controls. If a creature you controlled was destroyed this way, put two +1/+1 counters on this vehicle".</summary>
    [Theory]
    [InlineData(true, true, 2)]
    [InlineData(true, false, 2)]
    [InlineData(false, true, 0)]
    public void Demonic_Junker_asks_whether_yours_was_destroyed(bool mine, bool theirs, int counters)
    {
        var game = Start(new Most(), new Most());
        var own = mine ? Put(game, Creature("Mine", 2, 2), P0) : default;
        var foe = theirs ? Put(game, Creature("Foe", 2, 2), P1) : default;
        var junker = Enter(game, "Demonic Junker");
        if (mine) Assert.Equal(Zone.Graveyard, In(game, own));
        if (theirs) Assert.Equal(Zone.Graveyard, In(game, foe));
        Assert.Equal(counters, Counters(game, junker));
    }

    /// <summary>"For each player, {this} deals damage to that player and each creature that player controls equal to the number of creatures they control".</summary>
    [Fact]
    public void Incite_Rebellion_counts_each_players_own()
    {
        var game = Start();
        var mine = Put(game, Creature("Mine", 1, 9), P0);
        var foes = Enumerable.Range(0, 3).Select(i => Put(game, Creature("Foe" + i, 1, 9), P1)).ToList();
        FreeCast(game, Put(game, Named("Incite Rebellion"), P0, Zone.Hand));
        Assert.Equal((19, 17, 1), (Life(game, P0), Life(game, P1), game.State.Object(mine).Damage));
        Assert.All(foes, x => Assert.Equal(3, game.State.Object(x).Damage));
    }

    /// <summary>"Put that card onto the battlefield under your control unless that player pays 3 life": the opponent who sacrificed it.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_opponent_pays_for_the_Battle_Mace(bool pays)
    {
        var game = Start(new Eager(), new Eager(pays));
        var mace = Put(game, Named("Nazgûl Battle-Mace"), P0);
        var bearer = Put(game, Creature("Bearer", 2, 2), P0);
        game.Emit(new Attached(mace, bearer));
        var rock = Put(game, Rock("Rock", 1, "Artifact"), P1);
        Attack(game, bearer);
        Assert.Equal((20, pays ? 17 : 20), (Life(game, P0), Life(game, P1)));
        Assert.Equal(pays ? Zone.Graveyard : Zone.Battlefield, In(game, rock));
    }

    /// <summary>"For each -1/-1 counter you put on a creature this way, remove a -1/-1 counter from that creature at the beginning of the next end step".</summary>
    [Fact]
    public void Shambling_Swarms_counters_go_again()
    {
        var game = Start(new Fed("Foe"));
        var foe = Put(game, Creature("Foe", 9, 9), P1);
        var other = Put(game, Creature("Other", 9, 9), P1);
        game.Emit(new CountersChanged(other, "-1/-1", 2));
        game.Destroy(Put(game, Named("Shambling Swarm"), P0));
        Settle(game);
        Assert.Equal((3, 2), (Counters(game, foe, "-1/-1"), Counters(game, other, "-1/-1")));
        Begin(game, Step.End);
        Assert.Equal((0, 2), (Counters(game, foe, "-1/-1"), Counters(game, other, "-1/-1")));
    }

    /// <summary>"Return target historic permanent card … It enters with two additional +1/+1 counters on it if it's a creature".</summary>
    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 0)]
    public void What_Must_Be_Done_returns_a_creature_with_counters(bool creature, int counters)
    {
        var game = Start(new Votes("Release Juno"));
        var dead = Put(game, Rock("Dead", 2, creature ? ["Artifact", "Creature"] : ["Artifact"]), P0, Zone.Graveyard);
        FreeCast(game, Put(game, Named("What Must Be Done"), P0, Zone.Hand));
        Assert.Equal((Zone.Battlefield, counters), (In(game, dead), Counters(game, dead)));
    }

    /// <summary>"You may put that card onto the battlefield tapped if you control a land named Wastes. Otherwise, put that card into your hand".</summary>
    [Theory]
    [InlineData(true, true, 1, 0)]
    [InlineData(true, false, 0, 1)]
    [InlineData(false, true, 0, 1)]
    public void Ruin_in_Their_Wake_puts_the_land_in_hand_otherwise(bool wastes, bool yes, int played, int held)
    {
        var game = Start(new Eager(yes));
        if (wastes) Put(game, Named("Wastes"), P0);
        EmptyHand(game, P0);
        FreeCast(game, Put(game, Named("Ruin in Their Wake"), P0, Zone.Hand));
        Assert.Equal((played, held), (On(game, P0, "Forest"), Hand(game)));
        Assert.All(game.State.Battlefield.Where(x => x.Card.Name == "Forest"), x => Assert.True(x.Tapped));
    }

    /// <summary>"You may have {this} deal damage to that creature equal to the exiled card's mana value. If you don't, you may play that card until end of turn".</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Spark_of_Creativity_burns_or_lends_the_card(bool burns)
    {
        var game = Start(new Fed("Foe", burns));
        var foe = Put(game, Creature("Foe", 1, 9), P1);
        var top = Top(game, Rock("Top", 3, "Artifact"), P0);
        FreeCast(game, Put(game, Named("Spark of Creativity"), P0, Zone.Hand));
        Mana(game, (Color.Red, 6));
        Assert.Equal((Zone.Exile, burns ? 3 : 0, !burns), (In(game, top), game.State.Object(foe).Damage, CanCast(game, top)));
    }

    /// <summary>"Discard a card. If a red card is discarded this way, {this} deals 4 damage to any target".</summary>
    [Theory]
    [InlineData("Lightning Bolt", 4)]
    [InlineData("Test Bear", 0)]
    public void Chandra_Ablaze_burns_for_a_red_card(string held, int damage)
    {
        var game = Start(new Fed("Foe"));
        var foe = Put(game, Creature("Foe", 1, 9), P1);
        var chandra = Enter(game, "Chandra Ablaze");
        EmptyHand(game, P0);
        Put(game, held == "Test Bear" ? Bear : Named(held), P0, Zone.Hand);
        Turn(game, chandra, "+1");
        Assert.Equal((0, damage), (Hand(game), game.State.Object(foe).Damage));
    }

    /// <summary>"At the beginning of your end step, if {this} entered this turn, he phases out".</summary>
    [Fact]
    public void Kaito_phases_out_the_turn_he_enters()
    {
        var game = Start();
        var kaito = Enter(game, "Kaito Shizuki");
        Begin(game, Step.End);
        Assert.DoesNotContain(game.BattlefieldOf(0), x => x.Id == kaito);
        game = Start();
        kaito = Put(game, Named("Kaito Shizuki"), P0);
        Next(game, P0);
        Begin(game, Step.End);
        Assert.Contains(game.BattlefieldOf(0), x => x.Id == kaito);
    }

    /// <summary>"Then if there are no charge counters on this vehicle, create a Treasure token and a … Pilot creature token".</summary>
    [Theory]
    [InlineData(1, 2)]
    [InlineData(2, 0)]
    public void Reckoner_Bankbuster_pays_out_when_empty(int charges, int tokens)
    {
        var game = Start();
        var car = Put(game, Named("Reckoner Bankbuster"), P0);
        game.Emit(new CountersChanged(car, "charge", charges - 3));
        var hand = Hand(game);
        Use(game, car, (Color.Red, 2));
        Assert.Equal((charges - 1, hand + 1, tokens), (Counters(game, car, "charge"), Hand(game), Tokens(game, 0).Count));
    }

    /// <summary>"For each card you've discarded this turn, create a token that's a copy of {this} … The tokens enter tapped and attacking": those, and no later one.</summary>
    [Fact]
    public void Living_Lasers_tokens_attack_and_later_ones_do_not()
    {
        var game = Start();
        var laser = Put(game, Named("Living Laser"), P0);
        EmptyHand(game, P0);
        Put(game, Bear, P0, Zone.Hand); Put(game, Bear, P0, Zone.Hand);
        foreach (var card in Hand(game, P0)) game.Discard(P0, card);
        Attack(game, laser);
        Assert.Equal((2, 2), (Tokens(game, 0).Count, Tokens(game, 0).Count(x => x.Tapped)));
        FreeCast(game, Put(game, Named("Gideon's Phalanx"), P0, Zone.Hand));
        Assert.Equal((6, 2), (Tokens(game, 0).Count, Tokens(game, 0).Count(x => x.Tapped)));
    }

    /// <summary>"Whenever this creature attacks, for each opponent, you create a 2/2 green Boar creature token that's tapped and attacking that opponent".</summary>
    [Fact]
    public void Stampede_Surfer_brings_a_boar()
    {
        var game = Start();
        Attack(game, Put(game, Named("Stampede Surfer"), P0));
        Assert.True(Assert.Single(Tokens(game, 0)).Tapped);
    }

    /// <summary>"Destroy up to one target …. Then if you control an artifact and an enchantment, create …".</summary>
    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Banishing_Slash_wants_both(bool both, int tokens)
    {
        var game = Start(new Fed("Foe"));
        var foe = Put(game, Rock("Foe", 1, "Artifact"), P1);
        Put(game, Rock("Mine", 1, "Artifact"), P0);
        if (both) Put(game, Rock("Aura", 1, "Enchantment"), P0);
        FreeCast(game, Put(game, Named("Banishing Slash"), P0, Zone.Hand));
        Assert.Equal((Zone.Graveyard, tokens), (In(game, foe), Tokens(game, 0).Count));
    }

    /// <summary>"Discard a card, then draw a card. Then put a +1/+1 counter on that creature for each card you've discarded this turn".</summary>
    [Fact]
    public void Jiang_Yanggu_counts_every_card_discarded()
    {
        var game = Start();
        Put(game, Named("Jiang Yanggu, Alone"), P0);
        var bear = Put(game, Bear, P0);
        EmptyHand(game, P0);
        Put(game, Bear, P0, Zone.Hand); Put(game, Bear, P0, Zone.Hand);
        game.Discard(P0, Hand(game, P0)[0]);
        Attack(game, bear);
        Assert.Equal(2, Counters(game, bear));
    }

    /// <summary>"Then put two +1/+1 counters on that token for each spell you've cast this turn other than the first".</summary>
    [Fact]
    public void Outlaw_Stitcher_counts_the_spells_cast()
    {
        var game = Start(new Fed("Foe"));
        Put(game, Creature("Foe", 1, 30), P1);
        Spell(game, "Lightning Bolt", (Color.Red, 1));
        Spell(game, "Lightning Bolt", (Color.Red, 1));
        Spell(game, "Outlaw Stitcher", (Color.Blue, 4));
        Assert.Equal(4, Counters(game, Assert.Single(Tokens(game, 0)).Id));
    }

    /// <summary>"This creature has flying as long as an exiled card used to craft it has flying. The same is true for first strike, …": crafted in play.</summary>
    [Fact]
    public void Wretched_Bonemass_has_what_it_was_crafted_with()
    {
        var game = Start(new Most());
        var altar = Put(game, Named("Altar of the Wretched // Wretched Bonemass"), P0);
        Put(game, Named("Serra Angel"), P0, Zone.Graveyard);
        Use(game, altar, (Color.Black, 6));
        Assert.True(Is(game, altar, "Creature"));
        Assert.Equal((true, true, false), (Has(game, altar, "Flying"), Has(game, altar, "Vigilance"), Has(game, altar, "Trample")));
    }
}
