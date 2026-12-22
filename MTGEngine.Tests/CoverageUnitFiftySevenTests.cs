using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Coverage unit 57: keywords given to spells as they are cast, costs paid in life, creatures and energy, and targets no one chooses.</summary>
public sealed class CoverageUnitFiftySevenTests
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

    [Theory]
    [InlineData(true, false, 1)]
    [InlineData(false, false, 0)]
    [InlineData(true, true, 1)]
    public void Zinnia_gives_offspring(bool pays, bool leaves, int copies)
    {
        var game = Start(new Eager(yes: pays));
        var zinnia = Mark(game, "Zinnia, Valley's Voice", P0);
        Landless(game, P0);
        var bear = Put(game, Bear, P0, Zone.Hand);
        Mana(game, (Color.Green, 6));
        game.Emit(new PriorityGiven(P0));
        game.Take(Ways(game, bear)[0], P0);
        if (leaves)
            game.MoveToZone(zinnia, Zone.Exile);
        Settle(game);
        Assert.Equal(copies, Tokens(game, 0).Count);
        if (copies > 0)
            Assert.Equal(("Test Bear", 1, 1), (Tokens(game, 0)[0].Card.Name, Now(game, Tokens(game, 0)[0].Id).Power, Now(game, Tokens(game, 0)[0].Id).Toughness));
    }

    [Fact]
    public void Henzie_blitzes_the_big_ones()
    {
        var game = Start();
        Mark(game, "Henzie \"Toolbox\" Torre", P0);
        Landless(game, P0);
        var (small, big) = (Put(game, Bear, P0, Zone.Hand), Put(game, Named("Serra Angel"), P0, Zone.Hand));
        Mana(game, (Color.White, 4), (Color.Green, 1));
        Assert.Single(Ways(game, small));
        Assert.Equal(2, Ways(game, big).Count);
        var before = Hand(game);
        game.Take(Ways(game, big).Single(x => x.Alternative != -1), P0);
        Settle(game);
        Assert.True(Has(game, big, "Haste"));
        Begin(game, Step.End, P0);
        Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, big));
        Assert.Equal(before, Hand(game));
    }

    [Fact]
    public void Ashling_evokes_elementals_from_the_hand()
    {
        var game = Start();
        Mark(game, "Ashling, the Limitless", P0);
        Landless(game, P0);
        var elemental = Of("Big Elemental", "{8}", "Creature") with { Subtypes = ["Elemental"], Power = 5, Toughness = 5 };
        var (held, bear) = (Put(game, elemental, P0, Zone.Hand), Put(game, Of("Big Bear", "{8}", "Creature") with { Power = 5, Toughness = 5 }, P0, Zone.Hand));
        Mana(game, (Color.Red, 4));
        Assert.Empty(Ways(game, bear));
        game.Take(Ways(game, held).Single(), P0);
        Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, held));
        Assert.Equal("Big Elemental", Tokens(game, 0).Single().Card.Name);
    }

    [Theory]
    [InlineData(1, 18)]
    [InlineData(2, 20)]
    public void Krrik_pays_black_in_life(int black, int life)
    {
        var game = Start();
        Mark(game, "K'rrik, Son of Yawgmoth", P0);
        Landless(game, P0);
        var spell = Put(game, Of("Relic", "{B}{B}", "Artifact"), P0, Zone.Hand);
        Mana(game, (Color.Black, black));
        game.Take(Ways(game, spell).Single(), P0);
        Settle(game);
        Assert.Equal((Zone.Battlefield, life), (In(game, spell), Life(game, P0)));
        var red = Put(game, Of("Red Relic", "{R}", "Artifact"), P0, Zone.Hand);
        Assert.Empty(Ways(game, red));
    }

    [Fact]
    public void Hogaak_is_cast_without_mana()
    {
        var game = Start();
        Landless(game, P0);
        var hogaak = Put(game, Named("Hogaak, Arisen Necropolis"), P0, Zone.Hand);
        Mana(game, (Color.Black, 9));
        Assert.Empty(Ways(game, hogaak));
        var helpers = Enumerable.Range(0, 2).Select(_ => Put(game, Bear with { Colors = [Color.Green] }, P0)).ToList();
        foreach (var _ in Enumerable.Range(0, 4))
            Put(game, Bolt, P0, Zone.Graveyard);
        Assert.Empty(Ways(game, hogaak));
        Put(game, Bolt, P0, Zone.Graveyard);
        game.Take(Ways(game, hogaak).First(), P0);
        Settle(game);
        Assert.Equal(Zone.Battlefield, In(game, hogaak));
        Assert.All(helpers, x => Assert.True(game.State.Object(x).Tapped));
        Assert.Equal(9, game.State.Player(P0).Pool.Of(Color.Black));
    }

    [Fact]
    public void Throne_of_eldraine_draws_for_the_chosen_color_alone()
    {
        var game = Start();
        var throne = Mark(game, "Throne of Eldraine", P0);
        game.Emit(new ChoiceRecorded(throne, "Color", "Blue"));
        Landless(game, P0);
        Mana(game, (Color.Red, 3));
        Assert.Empty(Abilities(game, throne));
        var before = Hand(game);
        Mana(game, (Color.Blue, 3));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Last(x => x.Source == throne), P0);
        Settle(game);
        Assert.Equal((2, 3), (Hand(game) - before, game.State.Player(P0).Pool.Of(Color.Red)));
    }

    [Fact]
    public void Primal_prayers_pays_with_energy_at_any_time()
    {
        var game = Start();
        Enter(game, "Primal Prayers");
        Assert.Equal(2, game.State.Player(P0).Energy);
        Landless(game, P0);
        var (bear, angel) = (Put(game, Bear, P0, Zone.Hand), Put(game, Named("Serra Angel"), P0, Zone.Hand));
        Next(game, P1);
        game.Emit(new StepBegan(Step.Main1, P1));
        Assert.Empty(Ways(game, angel));
        game.Take(Ways(game, bear).Single(), P0);
        Settle(game);
        Assert.Equal((Zone.Battlefield, 1), (In(game, bear), game.State.Player(P0).Energy));
        Mana(game, (Color.Green, 5));
        var second = Put(game, Bear, P0, Zone.Hand);
        game.Take(Ways(game, second).Single(), P0);
        Settle(game);
        Assert.Equal(0, game.State.Player(P0).Energy);
    }

    [Fact]
    public void Flash_photography_has_flash_for_your_own()
    {
        var game = Start();
        Landless(game, P0);
        var photo = Put(game, Named("Flash Photography"), P0, Zone.Hand);
        Put(game, Named("Serra Angel"), P1);
        Next(game, P1);
        Landless(game, P1);
        game.Emit(new StepBegan(Step.Main1, P1));
        Mana(game, (Color.Blue, 4));
        Assert.Empty(Ways(game, photo));
        Put(game, Bear, P0);
        game.Take(Ways(game, photo).Single(), P0);
        Settle(game);
        Assert.Equal("Test Bear", Tokens(game, 0).Single().Card.Name);
        Mana(game, (Color.Blue, 6));
        game.Take(Ways(game, photo).Single(), P0);
        Settle(game);
        Assert.Equal((2, Zone.Exile), (Tokens(game, 0).Count, In(game, photo)));
    }

    [Fact]
    public void Flash_photography_copies_theirs_as_a_sorcery()
    {
        var game = Start();
        var photo = Put(game, Named("Flash Photography"), P0, Zone.Hand);
        Landless(game, P0);
        Landless(game, P1);
        Put(game, Named("Serra Angel"), P1);
        Mana(game, (Color.Blue, 4));
        Cast(game, photo);
        Assert.Equal("Serra Angel", Tokens(game, 0).Single().Card.Name);
    }

    [Fact]
    public void Eye_of_duskmantle_plays_what_you_surveilled()
    {
        var game = Start(new Most());
        Mark(game, "Eye of Duskmantle", P0);
        Landless(game, P0);
        var old = Put(game, Bear, P0, Zone.Graveyard);
        var (forest, bear) = (Top(game, Named("Forest"), P0), Top(game, Bear, P0));
        MTGEngine.Core.Interpreter.Execute(new MTGRulesIR.Model.KeywordAction([new MTGRulesIR.Model.KeywordInstance("Surveil", new MTGRulesIR.Model.Fixed(2))]),
            new MTGEngine.Core.EffectContext(game, P0, bear, new Dictionary<MTGRulesIR.Model.IrNode, System.Collections.Immutable.ImmutableList<TargetRef>>()));
        Assert.Equal((Zone.Graveyard, Zone.Graveyard), (In(game, forest), In(game, bear)));
        Assert.Empty(Ways(game, old));
        game.Take(Ways(game, bear).Single(), P0);
        Settle(game);
        Assert.Equal((Zone.Battlefield, 18), (In(game, bear), Life(game, P0)));
        game.Emit(new PriorityGiven(P0));
        Assert.Contains(game.LegalActions(P0).OfType<PlayLand>(), x => x.Card == forest);
        game.MoveToZone(bear, Zone.Graveyard);
        Assert.Empty(Ways(game, bear));
    }

    [Fact]
    public void Forgers_foundry_keeps_the_small_spells()
    {
        var game = Start(new Eager());
        var foundry = Mark(game, "Forger's Foundry", P0);
        Landless(game, P0);
        var spell = Put(game, Of("Insight", "{U}", "Sorcery"), P0, Zone.Hand);
        game.Take(Ways(game, spell).Single(), P0);
        Settle(game);
        Assert.Equal(Zone.Exile, In(game, spell));
        Assert.Contains(game.State.ExileLinkList, x => x.Card == spell && x.Source == foundry);
        var other = Put(game, Of("Insight", "{U}", "Sorcery"), P0, Zone.Hand);
        Mana(game, (Color.Blue, 1));
        game.Take(Ways(game, other).Single(), P0);
        Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, other));
    }

    [Fact]
    public void Wall_of_stolen_identity_holds_what_it_copied()
    {
        var game = Start(new Eager());
        var angel = Put(game, Named("Serra Angel"), P1);
        var wall = Enter(game, "Wall of Stolen Identity");
        Assert.Equal("Serra Angel", game.State.Object(wall).Card.Name);
        Assert.True(Is(game, wall, "Wall") && Is(game, wall, "Angel") && Has(game, wall, "Defender") && Has(game, wall, "Flying"));
        Assert.True(game.State.Object(angel).Tapped);
        Untaps(game);
        Assert.True(game.State.Object(angel).Tapped);
        game.MoveToZone(wall, Zone.Graveyard);
        Untaps(game);
        Assert.False(game.State.Object(angel).Tapped);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_mimeoplasm_joins_two(bool two)
    {
        var game = Start(new Eager());
        var angel = Put(game, Named("Serra Angel"), P1, Zone.Graveyard);
        var bear = two ? Put(game, Bear, P0, Zone.Graveyard) : angel;
        var mime = Enter(game, "The Mimeoplasm");
        if (!two)
        {
            Assert.Equal((Zone.Graveyard, Zone.Graveyard), (In(game, mime), In(game, angel)));
            return;
        }
        Assert.Equal((Zone.Exile, Zone.Exile), (In(game, angel), In(game, bear)));
        Assert.Equal(6, Power(game, mime));
        Assert.Equal(game.State.Object(mime).Card.Name == "Serra Angel" ? 2 : 4, Counters(game, mime));
    }

    [Fact]
    public void Princess_yue_becomes_the_moon()
    {
        var game = Start();
        var yue = Mark(game, "Princess Yue", P0);
        game.MoveToZone(yue, Zone.Graveyard);
        Settle(game);
        var moon = game.State.Object(yue);
        Assert.Equal((Zone.Battlefield, "Moon", true), (moon.Zone, moon.Card.Name, moon.Tapped));
        Assert.True(Is(game, yue, "Land") && !Is(game, yue, "Creature") && Is(game, yue, "Legendary") || Now(game, yue).Supertypes.Contains("Legendary"));
        Assert.False(Is(game, yue, "Creature"));
        Assert.Equal(2, Now(game, yue).Abilities.OfType<MTGRulesIR.Model.ActivatedAbility>().Count());
        game.MoveToZone(yue, Zone.Graveyard);
        Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, yue));
    }

    [Theory]
    [InlineData(true, true, false, true)]
    [InlineData(true, false, false, false)]
    [InlineData(false, true, false, false)]
    [InlineData(true, true, true, false)]
    public void Senu_joins_the_attack(bool legendary, bool exiled, bool blocked, bool joins)
    {
        var game = Start();
        var senu = Put(game, Named("Senu, Keen-Eyed Protector"), P0, exiled ? Zone.Exile : Zone.Graveyard);
        var hero = Put(game, legendary ? Bear with { Supertypes = ["Legendary"] } : Bear, P0);
        var blocker = Put(game, Bear, P1);
        Raid(game, hero);
        game.Emit(new StepBegan(Step.DeclareBlockers, P0));
        game.Emit(new BlockersDeclared(P1, blocked ? [(blocker, hero)] : []));
        Settle(game);
        Assert.Equal(joins, In(game, senu) == Zone.Battlefield && game.State.Object(senu).Attacking);
    }

    [Fact]
    public void Thromok_squares_what_it_ate()
    {
        var game = Start(new Most());
        foreach (var _ in Enumerable.Range(0, 3))
            Put(game, Bear, P0);
        Assert.Equal(9, Counters(game, Enter(game, "Thromok the Insatiable")));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Goblin_polka_band_taps_at_random(int seed)
    {
        var game = Start(new Most());
        var band = Mark(game, "Goblin Polka Band", P0);
        Landless(game, P0);
        var goblin = Put(game, Bear with { Name = "Goblin", Subtypes = ["Goblin"] }, P1);
        var bears = Enumerable.Range(0, 3 + seed).Select(_ => Put(game, Bear, P1)).ToList();
        Mana(game, (Color.Red, 4));
        Activate(game, band);
        // (The band itself may be one of the two, tapped already.)
        Assert.InRange(bears.Append(goblin).Count(x => game.State.Object(x).Tapped), 1, 2);
        Assert.Equal(0, game.State.Player(P0).Pool.Of(Color.Red));
    }

    [Fact]
    public void Goblins_that_danced_stay_down()
    {
        var game = Start(new Most());
        var band = Mark(game, "Goblin Polka Band", P0);
        Landless(game, P0);
        var goblin = Put(game, Bear with { Name = "Goblin", Subtypes = ["Goblin"] }, P1);
        var bear = Put(game, Bear, P1);
        Mana(game, (Color.Red, 5));
        Activate(game, band);
        Assert.Equal((true, true), (game.State.Object(goblin).Tapped, game.State.Object(bear).Tapped));
        Untaps(game);
        Assert.Equal((true, false), (game.State.Object(goblin).Tapped, game.State.Object(bear).Tapped));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Orcish_catapult_scatters_its_counters(int more)
    {
        var game = Start(new Most());
        Landless(game, P0);
        var walls = Enumerable.Range(0, 3 + more).Select(_ => Put(game, Creature("Wall", 0, 9), P1)).ToList();
        var catapult = Put(game, Named("Orcish Catapult"), P0, Zone.Hand);
        Mana(game, (Color.Red, 6));
        game.Take(Ways(game, catapult).Single(), P0);
        Settle(game);
        Assert.Equal(4, walls.Sum(x => Counters(game, x, "-0/-1")));
        Assert.Equal(9 * walls.Count - 4, walls.Sum(x => Now(game, x).Toughness));
    }

    [Fact]
    public void The_curse_of_fenric_makes_fenric_and_has_him_fought()
    {
        var game = Start(new Most());
        var angel = Put(game, Named("Serra Angel"), P1);
        var bear = Put(game, Bear, P0);
        var curse = Enter(game, "The Curse of Fenric");
        game.Emit(new CountersChanged(curse, "lore", 1 - Counters(game, curse, "lore")));
        Settle(game);
        Assert.Equal((Zone.Graveyard, Zone.Graveyard), (In(game, angel), In(game, bear)));
        Assert.Equal((1, 1), (Tokens(game, 0).Count, Tokens(game, 1).Count));
        var victim = Put(game, Named("Serra Angel"), P1);
        game.Emit(new CountersChanged(curse, "lore", 1));
        Settle(game);
        Assert.Equal(("Fenric", 6, 6), (game.State.Object(victim).Card.Name, Now(game, victim).Power, Now(game, victim).Toughness));
        Assert.True(Is(game, victim, "Horror") && !Is(game, victim, "Angel") && !Has(game, victim, "Flying") && Now(game, victim).Supertypes.Contains("Legendary"));
        game.Emit(new CountersChanged(curse, "lore", 1));
        Settle(game);
        Assert.NotEqual(Zone.Battlefield, In(game, victim));
        Assert.Equal(1, Tokens(game, 0).Count + Tokens(game, 1).Count);
    }

    [Fact]
    public void Bell_borca_notes_the_greatest()
    {
        var game = Start();
        var before = Put(game, Of("Colossus", "{9}", "Artifact"), P0, Zone.Hand);
        game.MoveToZone(before, Zone.Exile);
        var borca = Enter(game, "Bell Borca, Spectral Sergeant");
        Assert.Equal(0, Power(game, borca));
        foreach (var cost in new[] { "{4}", "{2}" })
            game.MoveToZone(Put(game, Of("Relic", cost, "Artifact"), P1, Zone.Hand), Zone.Exile);
        Assert.Equal(4, Power(game, borca));
        Next(game, P1);
        Assert.Equal(0, Power(game, borca));
    }

    [Fact]
    public void Grist_is_an_insect_anywhere_else()
    {
        var game = Start();
        var grist = Put(game, Named("Grist, the Hunger Tide"), P0, Zone.Graveyard);
        var held = Now(game, grist);
        Assert.Equal((true, true, true, 1, 1), (held.IsCreature, Is(game, grist, "Planeswalker"), Is(game, grist, "Insect"), held.Power, held.Toughness));
        game.MoveToZone(grist, Zone.Battlefield);
        Assert.False(Now(game, grist).IsCreature);
    }

    [Theory]
    [InlineData("Turf War")]
    [InlineData("Nils, Discipline Enforcer")]
    [InlineData("Battle at the Helvault")]
    [InlineData("Vault 13: Dweller's Journey")]
    public void For_each_player_there_is_a_target(string name)
    {
        var game = Start(new Most());
        foreach (var land in game.State.Battlefield.Where(x => x.Card.IsLand).ToList())
            game.MoveToZone(land.Id, Zone.Exile);
        var things = new[] { P0, P1 }.SelectMany(p => name == "Turf War" ? [Put(game, Named("Forest"), p)] : new[] { Put(game, Creature("Giant", 5, 5), p) }).ToList();
        var card = Put(game, Named(name), P0);
        Settle(game);
        if (name == "Nils, Discipline Enforcer")
            Begin(game, Step.End, P0);
        else if (name != "Turf War" && Counters(game, card, "lore") == 0)
        {
            game.Emit(new CountersChanged(card, "lore", 1));
            Settle(game);
        }
        Assert.All(things.Skip(name == "Nils, Discipline Enforcer" ? 1 : 0), x => Assert.True(name switch
        {
            "Turf War" => Counters(game, x, "contested") == 1,
            "Nils, Discipline Enforcer" => Counters(game, x) == 1,
            _ => In(game, x) == Zone.Exile,
        }));
    }
}
