using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Coverage unit 62: lands of others tapped for mana, damage prevented at random, protection from what was cast, and crafting with what shares a type.</summary>
public sealed class CoverageUnitSixtyTwoTests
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
    public void Jeska_triples_the_creatures_combat_damage_to_opponents()
    {
        var game = Start();
        var bear = Put(game, Bear, P0);
        var other = Put(game, Bear, P0);
        var jeska = Mark(game, "Jeska, Thrice Reborn", P0);
        game.Emit(new CountersChanged(jeska, "loyalty", 3));
        Activate(game, jeska);
        Hit(game, bear, P1, 2, combat: false);
        Assert.Equal(18, Life(game, P1));
        Hit(game, bear, P1, 2);
        Hit(game, other, P1, 2);
        Hit(game, bear, P0, 2);
        Assert.Equal((10, 18), (Life(game, P1), Life(game, P0)));
        Next(game, P1);
        Hit(game, bear, P1, 1);
        Assert.Equal(7, Life(game, P1));
        Next(game, P0);
        Hit(game, bear, P1, 1);
        Assert.Equal(6, Life(game, P1));
    }

    [Fact]
    public void Earl_of_squirrel_makes_squirrels_of_its_damage()
    {
        var game = Start();
        var earl = Mark(game, "Earl of Squirrel", P0);
        game.DealDamage(earl, TargetRef.Of(P1), 4, true);
        Assert.Equal(4, Tokens(game, 0).Count);
        Assert.All(Tokens(game, 0), x => Assert.Equal((2, true), (Power(game, x.Id), Is(game, x.Id, "Squirrel"))));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(200, true)]
    public void Whtz_asks_less_with_a_big_library(int more, bool free)
    {
        var game = Start();
        Landless(game, P0);
        var whtz = Mark(game, "Whtz, the Bibliophile", P0);
        for (var i = 0; i < more; i++)
            Put(game, Bear, P0, Zone.Library);
        Assert.Equal(free, Abilities(game, whtz).Count > 0);
        if (!free)
            return;
        Activate(game, whtz);
        Assert.Equal((21, 1), (Life(game, P0), Hand(game)));
    }

    [Fact]
    public void Yume_gives_the_first_spell_assist()
    {
        var game = Start();
        Mark(game, "Yume, Chronicler of Valor", P0);
        Buy(game, Rock("Rock", 2, "Artifact"), 2);
        Assert.Equal((0, 1), (Hand(game), On(game, P0, x => x.Card.Name == "Rock")));
        Assert.DoesNotContain(game.Log, x => x is EffectSkipped);
    }

    [Fact]
    public void Emrakul_is_safe_from_spells_and_what_was_just_cast()
    {
        var game = Start();
        var emrakul = Mark(game, "Emrakul, the World Anew", P1);
        var old = Put(game, Creature("Old", 2, 2), P0);
        var cast = Buy(game, Creature("Fresh", 3, 3) with { ManaCost = Rock("Rock", 2, "Artifact").ManaCost }, 2);
        Assert.Equal(Zone.Battlefield, In(game, cast));
        game.DealDamage(cast, TargetRef.Of(emrakul), 3, false);
        Assert.Equal(0, game.State.Object(emrakul).Damage);
        game.DealDamage(old, TargetRef.Of(emrakul), 2, false);
        Assert.Equal(2, game.State.Object(emrakul).Damage);
        Spell(game, "Lightning Bolt", (Color.Red, 1));
        Assert.Equal(2, game.State.Object(emrakul).Damage);
    }

    [Fact]
    public void Emrakul_is_cast_for_its_madness()
    {
        var game = Start(new Aims(P1));
        Landless(game, P0);
        EmptyHand(game, P0);
        var emrakul = Put(game, Named("Emrakul, the World Anew"), P0, Zone.Hand);
        var bear = Put(game, Bear, P1);
        game.Emit(new ManaAdded(P0, null, 6));
        game.Discard(P0, emrakul);
        Settle(game);
        Assert.Equal((Zone.Battlefield, P0), (In(game, emrakul), game.State.Object(bear).Controller));
    }

    [Fact]
    public void Celestial_toymaker_offers_piles_and_hurts_for_them()
    {
        var game = Start(new Fed("Shock"));
        var shock = OnLibrary(game, "Shock", P0);
        var toymaker = Mark(game, "The Celestial Toymaker", P0);
        Attack(game, toymaker);
        Assert.Equal((Zone.Hand, 1, 2), (In(game, shock), Hand(game), game.State.Objects.Values.Count(x => x.Owner == P0 && x.Zone == Zone.Exile)));
        Begin(game, Step.End);
        Assert.Equal(18, Life(game, P1));
        Next(game, P1);
        Begin(game, Step.End, P1);
        Assert.Equal(18, Life(game, P1));
    }

    [Fact]
    public void Soundwave_plays_back_their_spell_and_converts()
    {
        var game = Start(new Eager(face: true));
        Landless(game, P0);
        var soundwave = Mark(game, "Soundwave, Sonic Spy // Soundwave, Superior Captain", P0);
        var token = Put(game, Creature("Tape", 1, 1) with { IsToken = true }, P0);
        var plain = Put(game, Bear, P0);
        var bolt = Put(game, Bolt, P1, Zone.Graveyard);
        var hammer = Put(game, Named("Divination"), P1, Zone.Graveyard);
        Hit(game, plain, P1, 1);
        Assert.Equal((19, Zone.Graveyard), (Life(game, P1), In(game, bolt)));
        Hit(game, token, P1, 1);
        Assert.Equal((15, Zone.Exile, Zone.Graveyard, true), (Life(game, P1), In(game, bolt), In(game, hammer), game.State.Object(soundwave).Transformed));
    }

    [Theory]
    [InlineData(3, "ravage", 3, "Menace")]
    [InlineData(2, "laserbeak", 2, "Flying")]
    public void Superior_captain_sends_out_a_cassette(int value, string name, int power, string keyword)
    {
        var game = Start();
        var soundwave = Mark(game, "Soundwave, Sonic Spy // Soundwave, Superior Captain", P0);
        game.Transform(soundwave);
        Buy(game, Rock("Rock", value, "Artifact"), value);
        var made = Assert.Single(Tokens(game, 0));
        Assert.Equal((name, power, true, false), (made.Card.Name.ToLowerInvariant(), Power(game, made.Id), Has(game, made.Id, keyword), game.State.Object(soundwave).Transformed));
        Buy(game, Rock("Rock", value, "Artifact"), value);
        Assert.Single(Tokens(game, 0));
    }

    [Theory]
    [InlineData("Grizzly Bears", 1)]
    [InlineData("Serra Angel", 0)]
    public void Camp_trains_whoever_the_land_feeds(string trainee, int junk)
    {
        var game = Start();
        Landless(game, P0);
        var forest = Put(game, Cards.Basic("Forest"), P0);
        var creature = Mark(game, trainee, P0);
        Wear(game, "C.A.M.P.", P0, forest);
        game.Emit(new PriorityGiven(P0));
        game.Take(new TapForMana(forest, Color.Green), P0);
        Settle(game);
        Assert.Equal((1, junk), (Counters(game, creature), Tokens(game, 0).Count));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Eye_of_ojer_taq_is_crafted_with_two_alike(bool alike)
    {
        var game = Start();
        Landless(game, P0);
        var eye = Mark(game, "Eye of Ojer Taq // Apex Observatory", P0);
        var bear = Put(game, Bear, P0);
        var other = alike ? Put(game, Creature("Other", 1, 1), P0, Zone.Graveyard) : Put(game, Bolt, P0, Zone.Graveyard);
        var spare = Put(game, Rock("Charm", 2, "Enchantment"), P0);
        Mana(game, (Color.Red, 6));
        var craft = Abilities(game, eye).Where(x => x.Text.Contains("aft", StringComparison.OrdinalIgnoreCase) || x.Text.Contains("xile")).ToList();
        Assert.Equal(alike, craft.Count > 0);
        if (!alike)
            return;
        game.Take(craft[0], P0);
        Settle(game);
        var it = game.State.Object(eye);
        Assert.Equal((true, true, Zone.Exile, Zone.Exile, Zone.Battlefield, "Creature"), (it.Transformed, it.Tapped, In(game, bear), In(game, other), In(game, spare), it.Chosen("CardType")));
        game.Emit(new Untapped(eye));
        Landless(game, P0);
        var angel = Put(game, Named("Serra Angel"), P0, Zone.Hand);
        var rock = Put(game, Rock("Rock", 2, "Artifact"), P0, Zone.Hand);
        Assert.False(CanCast(game, angel));
        Activate(game, eye);
        Assert.Equal((true, false), (CanCast(game, angel), CanCast(game, rock)));
        Cast(game, angel);
        var second = Put(game, Named("Serra Angel"), P0, Zone.Hand);
        Assert.Equal((Zone.Battlefield, false), (In(game, angel), CanCast(game, second)));
    }

    [Fact]
    public void Apple_of_eden_borrows_a_hand()
    {
        var game = Start();
        Landless(game, P0);
        EmptyHand(game, P1);
        EmptyHand(game, P0);
        var bolt = Put(game, Named("Serra Angel"), P1, Zone.Hand);
        var land = Put(game, Cards.Basic("Plains"), P1, Zone.Hand);
        var kept = Put(game, Named("Shivan Dragon"), P1, Zone.Hand);
        var apple = Mark(game, "Apple of Eden, Isu Relic", P0);
        Activate(game, apple);
        Assert.Equal((16, Zone.Graveyard, 0), (Life(game, P0), In(game, apple), game.State.Player(P1).Hand.Count));
        Assert.All(new[] { bolt, land, kept }, x => Assert.Equal((Zone.Exile, true), (In(game, x), game.State.Object(x).FaceDown)));
        Mana(game, (Color.Red, 5));
        Cast(game, bolt);
        Assert.Equal((P0, 1), (game.State.Object(bolt).Controller, game.State.Player(P1).Hand.Count));
        Play(game, land);
        Assert.Equal((P0, 2, 0), (game.State.Object(land).Controller, game.State.Player(P1).Hand.Count, Hand(game)));
        Begin(game, Step.End);
        Assert.Equal((Zone.Hand, Zone.Battlefield, Zone.Battlefield), (In(game, kept), In(game, land), In(game, bolt)));
    }

    [Fact]
    public void Tornellan_protector_prevents_some_of_it_each_time()
    {
        var game = Start(new Aims(P0));
        var protector = Mark(game, "Tornellan Protector", P0);
        var bear = Put(game, Bear, P1);
        Activate(game, protector);
        var seen = new HashSet<int>();
        for (var i = 0; i < 30; i++)
        {
            var before = Life(game, P0);
            game.DealDamage(bear, TargetRef.Of(P0), 5, false);
            seen.Add(5 - (before - Life(game, P0)));
            game.Emit(new LifeChanged(P0, 5, "test"));
        }
        Assert.Equal([1, 2, 3], seen.Order());
        var life = Life(game, P1);
        game.DealDamage(bear, TargetRef.Of(P1), 5, false);
        Assert.Equal(life - 5, Life(game, P1));
        Next(game, P1);
        life = Life(game, P0);
        game.DealDamage(bear, TargetRef.Of(P0), 5, false);
        Assert.Equal(life - 5, Life(game, P0));
    }

    [Fact]
    public void Piracy_pays_with_their_lands_for_spells_only()
    {
        var game = Start(new Eager(face: true));
        Landless(game, P0);
        Landless(game, P1);
        var mountain = Put(game, Cards.Basic("Mountain"), P1);
        var bolt = Put(game, Bolt, P0, Zone.Hand);
        Assert.False(CanCast(game, bolt));
        Spell(game, "Piracy", (Color.Blue, 2));
        Assert.True(CanCast(game, bolt));
        var whtz = Mark(game, "Whtz, the Bibliophile", P0);
        Put(game, Cards.Basic("Mountain"), P1);
        Put(game, Cards.Basic("Mountain"), P1);
        Assert.Empty(Abilities(game, whtz));
        Cast(game, bolt);
        Assert.Equal((17, 1), (Life(game, P1), game.State.Battlefield.Count(x => x.Card.IsLand && x.Controller == P1 && x.Tapped)));
        Next(game, P0);
        Assert.False(CanCast(game, Put(game, Bolt, P0, Zone.Hand)));
    }

    [Fact]
    public void Muckslingers_make_everything_bigger_but_the_fighting()
    {
        var game = Start();
        Mark(game, "The Muckslinger Gang", P0);
        var (bear, fighter, theirs) = (Put(game, Bear, P0), Put(game, Bear, P0), Put(game, Bear, P1));
        var (buried, held, foreign) = (Put(game, Bear, P0, Zone.Graveyard), Put(game, Bear, P0, Zone.Hand), Put(game, Bear, P1, Zone.Graveyard));
        Assert.Equal((5, 5, 2), (Power(game, bear), Power(game, fighter), Power(game, theirs)));
        Assert.Equal((5, 5, 2), (Power(game, buried), Power(game, held), Power(game, foreign)));
        Attack(game, fighter);
        Assert.Equal((5, 2), (Power(game, bear), Power(game, fighter)));
    }

    /// <summary>Puts the first card offered in the first pile, picks the pile numbered as told, and notes what it was asked.</summary>
    sealed class Piles(int pick) : IDecisionMaker
    {
        readonly Eager _else = new(face: true);
        public List<string> Asked { get; } = [];
        public int Split { get; private set; }

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseTargets { Prompt: var prompt } targets && prompt.StartsWith("Separate into piles", StringComparison.Ordinal))
            {
                Split++;
                return DecisionResponse.Of(targets.Candidates.Take(1));
            }
            if (decision is ChooseOne { Prompt: "Choose a pile" } one)
            {
                Asked.AddRange(one.Options);
                return DecisionResponse.Choose(pick);
            }
            return _else.Decide(state, decision);
        }
    }

    [Theory]
    [InlineData("Steam Augury", 5, false)]
    [InlineData("Epiphany at the Drownyard", 1, false)]
    [InlineData("Intrude on the Mind", 5, false)]
    [InlineData("Riddles in the Dark", 4, true)]
    public void You_make_the_piles_and_they_pick(string name, int cards, bool hidden)
    {
        var (mine, theirs) = (new Piles(1), new Piles(0));
        var game = Start(mine, theirs);
        EmptyHand(game, P0);
        Spell(game, name, (Color.Blue, 5), (Color.Red, 5), (Color.Black, 5));
        Assert.Equal((1, 0, 0, 2), (mine.Split, theirs.Split, mine.Asked.Count, theirs.Asked.Count));
        Assert.Equal(hidden, theirs.Asked[0].Contains("face-down", StringComparison.Ordinal));
        Assert.Equal(1, Hand(game));
        Assert.True(game.State.Player(P0).Graveyard.Count >= cards - 1);
    }

    [Fact]
    public void Truth_or_tale_gives_one_card_of_the_pile_they_pick()
    {
        var (mine, theirs) = (new Piles(0), new Piles(1));
        var game = Start(mine, theirs);
        EmptyHand(game, P0);
        var library = game.State.Player(P0).Library.Count;
        Spell(game, "Truth or Tale", (Color.Blue, 5), (Color.White, 5));
        Assert.Equal((1, 0, 0, 2, 1, library - 1), (mine.Split, theirs.Split, mine.Asked.Count, theirs.Asked.Count, Hand(game), game.State.Player(P0).Library.Count));
    }

    [Fact]
    public void Curator_of_destinies_hides_the_pile_it_lays_face_down()
    {
        var (mine, theirs) = (new Piles(1), new Piles(0));
        var game = Start(mine, theirs);
        EmptyHand(game, P0);
        Enter(game, "Curator of Destinies");
        Assert.Equal((1, 0, 2, 1), (mine.Split, theirs.Split, theirs.Asked.Count, Hand(game)));
        Assert.Contains("face-down", theirs.Asked[0]);
    }

    [Fact]
    public void Do_or_die_leaves_them_the_choice()
    {
        var (mine, theirs) = (new Piles(1), new Piles(0));
        var game = Start(mine, theirs);
        var bears = Enumerable.Range(0, 3).Select(_ => Put(game, Bear, P1)).ToList();
        Spell(game, "Do or Die", (Color.Black, 5));
        Assert.Equal((1, 0, 0, 2), (mine.Split, theirs.Split, mine.Asked.Count, theirs.Asked.Count));
        Assert.Equal(1, bears.Count(x => In(game, x) == Zone.Graveyard));
    }

    [Fact]
    public void Death_or_glory_lets_them_pick()
    {
        var (mine, theirs) = (new Piles(1), new Piles(0));
        var game = Start(mine, theirs);
        var dead = Enumerable.Range(0, 3).Select(_ => Put(game, Bear, P0, Zone.Graveyard)).ToList();
        Spell(game, "Death or Glory", (Color.White, 6));
        Assert.Equal((1, 0, 0, 2), (mine.Split, theirs.Split, mine.Asked.Count, theirs.Asked.Count));
        Assert.Equal((1, 2), (dead.Count(x => In(game, x) == Zone.Exile), dead.Count(x => In(game, x) == Zone.Battlefield)));
    }

    [Fact]
    public void Fact_or_fiction_still_has_them_make_the_piles()
    {
        var (mine, theirs) = (new Piles(0), new Piles(1));
        var game = Start(mine, theirs);
        EmptyHand(game, P0);
        Spell(game, "Fact or Fiction", (Color.Blue, 5));
        Assert.Equal((0, 1, 2, 0, 1), (mine.Split, theirs.Split, mine.Asked.Count, theirs.Asked.Count, Hand(game)));
    }
}
