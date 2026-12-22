using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Coverage unit 66: votes, goad, spells cast from elsewhere than the hand, and myriad for two players.</summary>
public sealed class CoverageUnitSixtySixTests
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

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Master_of_ceremonies_gives_both_players_the_same(int choice)
    {
        var game = Start(null, new Eager(option: choice));
        Put(game, Printed("Master of Ceremonies"), P0);
        var hands = (game.State.Player(P0).Hand.Count, game.State.Player(P1).Hand.Count);
        Upkeep(game, P0, game.State.Turn + 1);
        foreach (var player in new[] { 0, 1 })
        {
            var made = Tokens(game, player);
            Assert.Equal(choice == 2 ? 0 : 1, made.Count);
            if (choice < 2)
                Assert.Equal(choice == 0 ? "Treasure" : "Citizen", made[0].Card.Subtypes.Single());
        }
        var drawn = choice == 2 ? 1 : 0;
        Assert.Equal((hands.Item1 + drawn, hands.Item2 + drawn), (game.State.Player(P0).Hand.Count, game.State.Player(P1).Hand.Count));
    }

    [Fact]
    public void Twelfth_doctor_demonstrates_the_first_spell_from_elsewhere()
    {
        var game = Start();
        var doctor = Put(game, Printed("The Twelfth Doctor"), P0);
        FreeCast(game, Put(game, Bear, P0, Zone.Hand));
        Assert.Empty(Tokens(game, 0));
        FreeCast(game, Put(game, Bear, P0, Zone.Graveyard));
        Assert.Equal((1, 1), (Tokens(game, 0).Count, Tokens(game, 1).Count));
        Assert.Equal(1, Counters(game, doctor));
        FreeCast(game, Put(game, Bear, P0, Zone.Graveyard));
        Assert.Equal((1, 1), (Tokens(game, 0).Count, Tokens(game, 1).Count));
    }

    [Fact]
    public void Maeve_draws_when_the_goaded_creature_attacks_her_opponent()
    {
        var game = Start(new Fed("Test Bear"));
        var maeve = Put(game, Printed("Maeve, Insidious Singer"), P0);
        var bear = Put(game, Bear, P0);
        var other = Put(game, Creature("Ox", 1, 1, "Ox"), P0);
        Mana(game, (Color.Blue, 3));
        Activate(game, maeve);
        Assert.True(Goaded(game, bear));
        var hand = Hand(game);
        Attack(game, bear, other);
        Assert.Equal(hand + 1, Hand(game));
        Next(game, P0);
        Attack(game, bear);
        Assert.Equal(hand + 1, Hand(game));
    }

    [Fact]
    public void Ezio_gives_assassins_freerunning()
    {
        var game = Start();
        var ezio = Put(game, Printed("Ezio Auditore da Firenze"), P0);
        var costly = Cards.Vanilla("Test Assassin", "{6}{B}", 4, 4, "Assassin");
        var hidden = Put(game, costly, P0, Zone.Hand);
        var ox = Put(game, Cards.Vanilla("Test Ox", "{6}{B}", 4, 4, "Ox"), P0, Zone.Hand);
        Mana(game, (Color.Black, 2));
        game.Emit(new PriorityGiven(P0));
        Assert.False(CanCast(game, hidden));
        Hit(game, ezio, P1, 3);
        Mana(game, (Color.Black, 2));
        game.Emit(new PriorityGiven(P0));
        Assert.False(CanCast(game, ox));
        Cast(game, hidden);
        Assert.Equal(Zone.Battlefield, In(game, hidden));
    }

    [Theory]
    [InlineData("red", true, true)]
    [InlineData("blue", true, false)]
    public void Council_guardian_is_protected_from_the_winners(string theirs, bool blue, bool one)
    {
        var game = Start(new Picks("blue"), new Picks(theirs));
        var guardian = Enter(game, "Council Guardian");
        bool From(Color color)
        {
            var source = Put(game, Bear with { Colors = [color] }, P1);
            return Keywords.ProtectedFrom(game.State, game.State.Object(guardian), Now(game, guardian), game.State.Object(source));
        }

        Assert.Equal((blue, one, false), (From(Color.Blue), From(Color.Red), From(Color.Green)));
    }

    [Theory]
    [InlineData("time", "money")]
    [InlineData("money", "money")]
    [InlineData("time", "time")]
    public void Expropriate_takes_turns_and_permanents(string mine, string theirs)
    {
        var game = Start(new Picks(mine), new Picks(theirs));
        var bear = Put(game, Bear, P1);
        var card = Put(game, Printed("Expropriate"), P0, Zone.Hand);
        FreeCast(game, card);
        Assert.Equal(theirs == "money" ? P0 : P1, game.State.Object(bear).Controller);
        Assert.Equal((mine == "time" ? 1 : 0) + (theirs == "time" ? 1 : 0), game.Log.OfType<Note>().Count(x => x.Text.Contains("extra turn")));
        Assert.Equal(Zone.Exile, In(game, card));
    }

    [Theory]
    [InlineData("past", "past", 15, 0)]
    [InlineData("past", "present", 18, 1)]
    [InlineData("present", "present", 20, 2)]
    public void Fateful_tempest_mills_and_exiles(string mine, string theirs, int life, int exiled)
    {
        var game = Start(new Picks(mine), new Picks(theirs));
        var three = Put(game, Rock("Three", 3, "Artifact"), P0, Zone.Library);
        var two = Put(game, Rock("Two", 2, "Artifact"), P0, Zone.Library);
        OnTop(game, P0, two, three);
        FreeCast(game, Put(game, Printed("Fateful Tempest"), P0, Zone.Hand));
        Assert.Equal(life, Life(game, P1));
        Assert.Equal(exiled, new[] { two, three }.Count(x => In(game, x) == Zone.Exile));
        Assert.Equal(2 - exiled, new[] { two, three }.Count(x => In(game, x) == Zone.Graveyard));
        Mana(game, (Color.Red, 5));
        game.Emit(new PriorityGiven(P0));
        foreach (var card in new[] { two, three })
            Assert.Equal(In(game, card) == Zone.Exile, CanCast(game, card));
    }

    [Theory]
    [InlineData("dominion", "dominion", 1, 0)]
    [InlineData("dominion", "guidance", 0, 1)]
    public void Galadriel_holds_a_vote_after_another_elf(string mine, string theirs, int counters, int cards)
    {
        var game = Start(new Picks(mine), new Picks(theirs));
        var galadriel = Put(game, Printed("Galadriel, Elven-Queen"), P0);
        var hand = Hand(game);
        Next(game, P0);
        Begin(game, Step.BeginCombat);
        Assert.Equal((0, hand), (Counters(game, galadriel), Hand(game)));
        Put(game, Creature("Elf", 1, 1, "Elf"), P0);
        Begin(game, Step.BeginCombat);
        Assert.Equal(counters, game.State.Battlefield.Sum(x => x.CountersOf("+1/+1")));
        Assert.Equal(hand + cards, Hand(game));
    }

    [Fact]
    public void Myriad_makes_nothing_with_one_opponent()
    {
        var game = Start();
        var squirrels = Put(game, Printed("Scurry of Squirrels"), P0);
        Put(game, Printed("Legion Loyalty"), P0);
        var squadron = Put(game, Printed("Cybermen Squadron"), P0);
        Assert.True(Has(game, squadron, "Myriad"));
        Attack(game, squirrels, squadron);
        Assert.Empty(Tokens(game, 0));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Spectacular_showdown_goads_what_it_marks(bool overload)
    {
        var game = Start();
        var bear = Put(game, Bear, P1);
        var ox = Put(game, Creature("Ox", 1, 1, "Ox"), P1);
        var card = Put(game, Printed("Spectacular Showdown"), P0, Zone.Hand);
        Mana(game, (Color.Red, 7));
        game.Emit(new PriorityGiven(P0));
        game.Take(Ways(game, card).First(x => x.Alternative != -1 == overload), P0);
        Settle(game);
        Assert.Equal(overload ? 2 : 1, new[] { bear, ox }.Count(x => Goaded(game, x)));
        Assert.All(new[] { bear, ox }, x => Assert.Equal(Goaded(game, x), Has(game, x, "DoubleStrike")));
    }

    [Fact]
    public void Mocking_doppelganger_goads_its_namesakes()
    {
        var game = Start();
        var bear = Put(game, Bear, P1);
        var doppel = Enter(game, "Mocking Doppelganger");
        var ox = Put(game, Creature("Ox", 1, 1, "Ox"), P1);
        Assert.Equal("Test Bear", game.State.Object(doppel).Card.Name);
        Assert.Equal((true, false, false), (Goaded(game, bear), Goaded(game, doppel), Goaded(game, ox)));
        Assert.True(Now(game, bear).Cant("MustAttack"));
        Assert.False(Now(game, doppel).Cant("MustAttack"));
        game.MoveToZone(doppel, Zone.Graveyard);
        Settle(game);
        Assert.False(Goaded(game, bear));
    }

    [Fact]
    public void Jon_irenicus_gives_a_goaded_creature_away()
    {
        var game = Start(new Fed("Test Bear"));
        Put(game, Printed("Jon Irenicus, Shattered One"), P0);
        var bear = Put(game, Bear, P0);
        Begin(game, Step.End);
        var given = game.State.Object(bear);
        Assert.Equal((P1, true, 2), (given.Controller, given.Tapped, Counters(game, bear)));
        Next(game, P1);
        Next(game, P0);
        Next(game, P1);
        Assert.True(Goaded(game, bear));
        Assert.True(Now(game, bear).Cant("BeSacrificed"));
        var hand = Hand(game);
        Attack(game, bear);
        Assert.Equal(hand + 1, Hand(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Agitator_ant_goads_what_was_strengthened(bool theirs)
    {
        var game = Start(null, new Eager(theirs));
        var ant = Put(game, Printed("Agitator Ant"), P0);
        var bear = Put(game, Bear, P1);
        Begin(game, Step.End);
        Assert.Equal((2, true), (Counters(game, ant), Goaded(game, ant)));
        Assert.Equal((theirs ? 2 : 0, theirs), (Counters(game, bear), Goaded(game, bear)));
    }

    [Fact]
    public void Rendmaw_makes_birds_for_cards_of_two_types()
    {
        var game = Start();
        Enter(game, "Rendmaw, Creaking Nest");
        int Birds(int player) => Tokens(game, player).Count(x => x.Tapped && Goaded(game, x.Id));
        Assert.Equal((1, 1), (Birds(0), Birds(1)));
        FreeCast(game, Put(game, Bear, P0, Zone.Hand));
        Assert.Equal((1, 1), (Birds(0), Birds(1)));
        FreeCast(game, Put(game, Rock("Golem", 2, "Artifact", "Creature"), P0, Zone.Hand));
        Assert.Equal((2, 2), (Birds(0), Birds(1)));
        Play(game, Put(game, Cards.Basic("Forest"), P0, Zone.Hand));
        Assert.Equal((2, 2), (Birds(0), Birds(1)));
        Next(game, P0);
        Begin(game, Step.Main1);
        Play(game, Put(game, Printed("Darksteel Citadel"), P0, Zone.Hand));
        Assert.Equal(3, Tokens(game, 1).Count(x => Goaded(game, x.Id)));
    }

    [Theory]
    [InlineData("denial", "denial", 20)]
    [InlineData("denial", "duplication", 14)]
    public void Split_decision_counters_or_copies(string mine, string theirs, int life)
    {
        var game = Start(new Picks(mine), new Picks(theirs));
        var bolt = Put(game, Bolt, P0, Zone.Hand);
        var split = Put(game, Printed("Split Decision"), P0, Zone.Hand);
        Mana(game, (Color.Red, 1));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == bolt), P0);
        Mana(game, (Color.Blue, 2));
        Cast(game, split);
        Assert.Equal(life, Life(game, P1));
    }

    [Fact]
    public void Kaima_goads_what_your_auras_enchant()
    {
        var game = Start();
        var kaima = Put(game, Printed("Kaima, the Fractured Calm"), P0);
        var bear = Put(game, Bear, P1);
        var ox = Put(game, Creature("Ox", 1, 1, "Ox"), P1);
        Begin(game, Step.End);
        Assert.Equal(0, Counters(game, kaima));
        Wear(game, "Pacifism", P0, bear);
        Wear(game, "Holy Strength", P1, ox);
        Next(game, P0);
        Begin(game, Step.End);
        Assert.Equal((1, true, false), (Counters(game, kaima), Goaded(game, bear), Goaded(game, ox)));
    }

    [Fact]
    public void Mizzix_copies_spells_from_elsewhere()
    {
        var game = Start(new Eager(face: true));
        Put(game, Printed("Mizzix, Replica Rider"), P0);
        Mana(game, (Color.Red, 4));
        FreeCast(game, Put(game, Bolt, P0, Zone.Hand));
        Assert.Equal(17, Life(game, P1));
        FreeCast(game, Put(game, Bolt, P0, Zone.Graveyard));
        Assert.Equal(11, Life(game, P1));
        FreeCast(game, Put(game, Bear, P0, Zone.Graveyard));
        var copy = Assert.Single(Tokens(game, 0));
        Assert.True(Has(game, copy.Id, "Haste"));
        Begin(game, Step.End);
        Assert.Empty(Tokens(game, 0));
        Assert.Equal(1, On(game, P0, x => x.Card.Name == "Test Bear"));
    }

    [Fact]
    public void Beamtown_bullies_lend_a_creature_on_the_opponents_turn()
    {
        var game = Start(new Fed("Test Bear"));
        var bullies = Put(game, Printed("The Beamtown Bullies"), P0);
        var bear = Put(game, Bear, P0, Zone.Graveyard);
        Put(game, Creature("King", 5, 5) with { Supertypes = ["Legendary"] }, P0, Zone.Graveyard);
        Assert.Empty(Abilities(game, bullies));
        Next(game, P1);
        Begin(game, Step.Main1, P1);
        Activate(game, bullies);
        Assert.Equal((Zone.Battlefield, P1), (In(game, bear), game.State.Object(bear).Controller));
        Assert.True(Has(game, bear, "Haste") && Goaded(game, bear));
        Begin(game, Step.End, P1);
        Assert.Equal(Zone.Exile, In(game, bear));
    }

    [Fact]
    public void Day_of_the_moon_goads_every_name_chosen()
    {
        var game = Start(new Picks("Test Bear", "Ox"));
        var bear = Put(game, Bear, P1);
        var ox = Put(game, Creature("Ox", 1, 1, "Ox"), P1);
        var moon = Enter(game, "Day of the Moon");
        Assert.Equal((true, false), (Goaded(game, bear), Goaded(game, ox)));
        game.Emit(new CountersChanged(moon, "lore", 1));
        Settle(game);
        Assert.Equal((true, true), (Goaded(game, bear), Goaded(game, ox)));
    }

    [Fact]
    public void Fallaji_wayfarer_is_every_color_and_gives_convoke()
    {
        var game = Start();
        var wayfarer = Put(game, Printed("Fallaji Wayfarer"), P0);
        Assert.Equal(5, Now(game, wayfarer).Colors.Count);
        var gold = Put(game, Cards.Vanilla("Gold", "{G}", 2, 2) with { Colors = [Color.Green, Color.White] }, P0, Zone.Hand);
        var green = Put(game, Cards.Vanilla("Green", "{G}", 2, 2) with { Colors = [Color.Green] }, P0, Zone.Hand);
        game.Emit(new PriorityGiven(P0));
        Assert.Equal((true, false), (CanCast(game, gold), CanCast(game, green)));
    }

    [Fact]
    public void Lost_and_damned_count_what_comes_from_elsewhere()
    {
        var game = Start();
        Put(game, Printed("The Lost and the Damned"), P0);
        Play(game, Put(game, Cards.Basic("Forest"), P0, Zone.Hand));
        FreeCast(game, Put(game, Bear, P0, Zone.Hand));
        Assert.Empty(Tokens(game, 0));
        Put(game, Cards.Basic("Forest"), P0, Zone.Graveyard);
        game.MoveToZone(game.State.Player(P0).Library[0], Zone.Battlefield, P0);
        Settle(game);
        Assert.Single(Tokens(game, 0));
        FreeCast(game, Put(game, Bear, P0, Zone.Graveyard));
        Assert.Equal(2, Tokens(game, 0).Count);
        game.MoveToZone(game.State.Player(P1).Library[0], Zone.Battlefield, P1);
        Settle(game);
        Assert.Equal(2, Tokens(game, 0).Count);
    }
}
