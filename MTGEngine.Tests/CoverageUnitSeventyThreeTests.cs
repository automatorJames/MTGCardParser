using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Coverage unit 73: "other", "the same name" and "repeat this process", played out.</summary>
public sealed class CoverageUnitSeventyThreeTests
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

    [Theory]
    [InlineData("Chandra's Ignition", "3/9-0 2/9-3 2/9-3 1/9-3")]
    [InlineData("Nibelheim Aflame", "3/9-0 2/9-3 2/9-3 1/9-3")]
    [InlineData("Waltz of Rage", "3/9-0 2/9-3 2/9-3 1/9-3")]
    [InlineData("Showstopping Surprise", "3/9-0 2/9-3 2/9-3 1/9-3")]
    [InlineData("Public Execution", "3/9-0 2/9-0 x -1/9-0")]
    [InlineData("Phalanx Tactics", "5/10-0 3/10-0 2/9-0 1/9-0")]
    [InlineData("Sigil Blessing", "6/12-0 3/10-0 2/9-0 1/9-0")]
    [InlineData("Exhilarating Elocution", "5/11-0 3/10-0 2/9-0 1/9-0")]
    [InlineData("Alpha Brawl", "3/9-0 2/9-0 2/9-1 1/9-2")]
    [InlineData("Flames of the Raze-Boar", "3/9-0 2/9-0 2/9-4 1/9-0")]
    [InlineData("Nanogene Conversion", "3/9-0 3/9-0 3/9-0 3/9-0")]
    [InlineData("In Oketra's Name", "4/10-0 3/10-0 2/9-0 1/9-0")]
    public void Other_leaves_out_the_one_named(string card, string after) => Assert.Equal(after, After(card));

    [Fact]
    public void Nova_flame_grows_it_first() => Assert.EndsWith("-0 x x x", After("Nova Flame"));

    [Theory]
    [InlineData("Martial Coup")]
    [InlineData("White Sun's Twilight")]
    public void The_new_tokens_live(string card)
    {
        var game = Start(new Eager());
        var mine = Put(game, Creature("Mine", 2, 2), P0);
        var foe = Put(game, Creature("Foe", 2, 2), P1);
        FreeCast(game, Put(game, Printed(card), P0, Zone.Hand));
        Assert.Equal((Zone.Graveyard, Zone.Graveyard), (In(game, mine), In(game, foe)));
        Assert.True(Tokens(game, 0).Count() >= 5);
    }

    [Fact]
    public void Too_greedily_too_deep()
    {
        var game = Start(new Eager());
        var beast = Put(game, Creature("Beast", 4, 4), P1, Zone.Graveyard);
        var foe = Put(game, Creature("Foe", 2, 9), P1);
        FreeCast(game, Put(game, Printed("Too Greedily, Too Deep"), P0, Zone.Hand));
        Assert.Equal((Zone.Battlefield, 0, 4), (In(game, beast), game.State.Object(beast).Damage, game.State.Object(foe).Damage));
    }

    [Theory]
    [InlineData(false, 4)]
    [InlineData(true, 8)]
    public void Scalpelexis_repeats_for_a_pair(bool pair, int exiled)
    {
        var game = Start(new Eager());
        var id = Put(game, Printed("Scalpelexis"), P0);
        Library(game, P1, pair ? ["A", "B", "A", "C", "D", "E", "F", "G", "H"] : ["A", "B", "C", "D", "E", "F", "G", "H", "I"]);
        game.Emit(new DamageDealt(id, TargetRef.Of(P1), 1, true));
        Settle(game);
        Assert.Equal(exiled, game.State.Objects.Values.Count(x => x.Zone == Zone.Exile && x.Owner == P1));
    }

    [Fact]
    public void Curse_of_misfortunes_finds_another_name()
    {
        var game = Start(new Eager(face: true));
        FreeCast(game, Put(game, Printed("Curse of Misfortunes"), P0, Zone.Hand));
        Top(game, Printed("Curse of Misfortunes"), P0);
        To(game, Step.Upkeep, P0);
        Settle(game);
        Assert.Equal(1, On(game, P0, x => x.Card.Name == "Curse of Misfortunes"));
        Top(game, Printed("Curse of Stalked Prey"), P0);
        To(game, Step.Upkeep, P0);
        Settle(game);
        Assert.Equal(P1, Assert.Single(game.State.Battlefield, x => x.Card.Name == "Curse of Stalked Prey").AttachedToPlayer);
    }

    [Fact]
    public void Natural_balance_levels_the_lands()
    {
        var game = Start(new Most());
        for (var i = 0; i < 7; i++)
            Put(game, Printed("Mountain"), P0);
        Put(game, Printed("Mountain"), P1);
        for (var i = 0; i < 6; i++)
            Top(game, Printed("Forest"), P1);
        FreeCast(game, Put(game, Printed("Natural Balance"), P0, Zone.Hand));
        Assert.Equal((5, 5), (On(game, P0, x => x.Card.Types.Contains("Land")), On(game, P1, x => x.Card.Types.Contains("Land"))));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Raiding_party_spares_the_defended_plains(bool defended)
    {
        var game = Start(new Most(), new Most());
        var party = Put(game, Printed("Raiding Party"), P0);
        Put(game, Creature("Orc", 1, 1, "Orc"), P0);
        for (var i = 0; i < 3; i++)
            Put(game, Printed("Plains"), P1);
        if (defended)
            Put(game, Cards.Vanilla("Knight", "{W}", 1, 1, "Knight"), P1);
        Begin(game, Step.Main1);
        Activate(game, party);
        Assert.Equal(defended ? 2 : 0, On(game, P1, x => x.Card.Name == "Plains"));
    }

    [Fact]
    public void Three_dog_plays_the_aura_for_the_others()
    {
        var game = Start(new Eager());
        var dog = Put(game, Printed("Three Dog, Galaxy News DJ"), P0);
        var bear = Put(game, Creature("Bear", 2, 2), P0);
        var cub = Put(game, Creature("Cub", 1, 1), P0);
        Wear(game, "Holy Strength", P0, dog);
        Mana(game, (Color.White, 2));
        Attack(game, dog, bear, cub);
        Settle(game);
        Assert.Equal((3, 2, 2), (Power(game, bear), Power(game, cub), Tokens(game, 0).Count()));
    }

    [Fact]
    public void Recursive_recruitment_makes_two_cadets()
    {
        var game = Start(new Eager());
        FreeCast(game, Put(game, Printed("Recursive Recruitment"), P0, Zone.Hand));
        Assert.Equal(2, Tokens(game, 0).Count());
        Assert.All(Tokens(game, 0), x => Assert.Equal(0, x.CountersOf("+1/+1")));
    }

    [Fact]
    public void Grim_contest_trades_toughness()
    {
        var game = Start(new Eager());
        var mine = Put(game, Creature("Mine", 1, 7), P0);
        var foe = Put(game, Creature("Foe", 1, 9), P1);
        FreeCast(game, Put(game, Printed("Grim Contest"), P0, Zone.Hand));
        Assert.Equal((Zone.Graveyard, 7), (In(game, mine), game.State.Object(foe).Damage));
    }

    sealed class Foes : IDecisionMaker
    {
        readonly Eager _rest = new();

        public DecisionResponse Decide(GameState state, Decision decision) => decision is ChooseTargets targets
            ? DecisionResponse.Of(targets.Candidates.Where(x => x.IsObject && state.Object(x.Object.Value).Controller != targets.Player).Take(targets.Max))
            : _rest.Decide(state, decision);
    }

    [Fact]
    public void Living_inferno_is_hit_back_by_each()
    {
        var game = Start(new Foes());
        var id = Put(game, Printed("Living Inferno"), P0);
        Put(game, Creature("A", 1, 20), P1);
        Put(game, Creature("B", 2, 20), P1);
        Activate(game, id);
        Assert.Equal((3, 8), (game.State.Object(id).Damage, game.State.Battlefield.Where(x => x.Controller == P1).Sum(x => x.Damage)));
    }

    [Fact]
    public void Master_of_the_wild_hunt_sends_the_pack()
    {
        var game = Start(new Eager());
        var id = Put(game, Printed("Master of the Wild Hunt"), P0);
        var a = Put(game, Creature("A", 1, 9, "Wolf"), P0);
        var b = Put(game, Creature("B", 2, 9, "Wolf"), P0);
        var foe = Put(game, Creature("Foe", 5, 9), P1);
        Activate(game, id);
        Assert.Equal((3, 5), (game.State.Object(foe).Damage, game.State.Object(a).Damage + game.State.Object(b).Damage));
    }

    [Fact]
    public void Bitterheart_witch_leaves_a_curse()
    {
        var game = Start(new Eager(face: true));
        var witch = Put(game, Printed("Bitterheart Witch"), P0);
        Top(game, Printed("Curse of Stalked Prey"), P0);
        game.MoveToZone(witch, Zone.Graveyard);
        Settle(game);
        Assert.Equal(P1, Assert.Single(game.State.Battlefield, x => x.Card.Name == "Curse of Stalked Prey").AttachedToPlayer);
    }
}
