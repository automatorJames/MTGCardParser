using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Coverage unit 49: copies that block, creatures made dinosaurs, cards remembered in exile, and turns given to each other.</summary>
public sealed class CoverageUnitFortyNineTests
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

    /// <summary>Targets the player given.</summary>
    sealed class AtPlayer(PlayerId who) : IDecisionMaker
    {
        readonly Eager _else = new();

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseTargets targets && targets.Candidates.Contains(TargetRef.Of(who)) ? DecisionResponse.Of([TargetRef.Of(who)]) : _else.Decide(state, decision);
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

    [Theory]
    [InlineData(true, 2, 0)]
    [InlineData(false, 0, 2)]
    public void Ghoul_gives_rads_and_a_treasure_for_your_own(bool me, int mine, int theirs)
    {
        // (A target player, not a choice as it resolves.)
        var game = Start(new AtPlayer(me ? P0 : P1));
        Mark(game, "The Ghoul, Gunslinger", P0);
        var mutant = Put(game, Cards.Vanilla("Mutant", "{B}", 1, 1, "Mutant"), P0);
        game.Destroy(mutant);
        Settle(game);
        Assert.Equal((mine, theirs, mine / 2), (game.P0().CountersOf("rad"), game.P1().CountersOf("rad"), Tokens(game, 0).Count));
        game.Destroy(Put(game, Bear, P0));
        Settle(game);
        Assert.Equal((mine, theirs), (game.P0().CountersOf("rad"), game.P1().CountersOf("rad")));
    }

    [Fact]
    public void Displaced_dinosaurs_change_historic_things()
    {
        var game = Start();
        Mark(game, "Displaced Dinosaurs", P0);
        var (stone, theirs, bear) = (Mark(game, "Mind Stone", P0), Mark(game, "Mind Stone", P1), Put(game, Bear, P0));
        Assert.Equal((7, true, true, true), (Power(game, stone), Is(game, stone, "Dinosaur"), Characteristics.Of(game.State, game.State.Object(stone)).IsCreature, Characteristics.Of(game.State, game.State.Object(stone)).Types.Contains("Artifact")));
        Assert.Equal((false, 2), (Characteristics.Of(game.State, game.State.Object(theirs)).IsCreature, Power(game, bear)));
    }

    [Fact]
    public void Chandra_trades_loyalty_for_cards()
    {
        var game = Start();
        var (chandra, ajani) = (Mark(game, "Chandra, Legacy of Fire", P0), Mark(game, "Ajani Goldmane", P0));
        var (before, own) = (Counters(game, ajani, "loyalty"), Counters(game, chandra, "loyalty"));
        var (one, two) = (Top(game, Bolt, P0), Top(game, Bolt, P0));
        Turn(game, chandra, "0");
        Assert.Equal((own + 8, before - 1, Zone.Exile, Zone.Exile), (Counters(game, chandra, "loyalty"), Counters(game, ajani, "loyalty"), In(game, one), In(game, two)));
        Mana(game, (Color.Red, 1));
        Assert.True(Casts(game, one).Any());
    }

    [Fact]
    public void March_from_velis_vel_wakes_lands_of_a_type()
    {
        var game = Start(new Types("Desert"));
        var desert = Put(game, Cards.Basic("Forest") with { Name = "Dunes", Subtypes = ["Desert"], Supertypes = [] }, P0);
        var forest = Put(game, Cards.Basic("Forest"), P0);
        var angel = Mark(game, "Serra Angel", P0);
        Spell(game, "March from Velis Vel", (Color.Blue, 3));
        Assert.Equal((4, true, "Forest"), (Power(game, desert), Has(game, desert, "Haste"), game.State.Object(forest).Card.Name));
        Assert.False(Has(game, angel, "Haste"));
        game.Emit(new TemporaryEffectsExpired(1));
        Assert.Equal("Dunes", game.State.Object(desert).Card.Name);
    }

    /// <summary>Chooses the option named.</summary>
    sealed class Types(string wanted) : IDecisionMaker
    {
        readonly Eager _rest = new();

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseOne one && one.Options.IndexOf(wanted) is >= 0 and var at ? DecisionResponse.Choose(at) : _rest.Decide(state, decision);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Fourteenth_doctor_is_one_who_was_milled(bool milled)
    {
        var game = Start();
        var doctor = Cards.Vanilla("Other Doctor", "{4}{U}", 5, 6, "Doctor");
        if (milled)
            game.MoveToZone(Top(game, doctor, P0), Zone.Graveyard);
        else
            Put(game, doctor, P0, Zone.Graveyard);
        var id = Put(game, Named("The Fourteenth Doctor"), P0, Zone.Hand);
        game.MoveToZone(id, Zone.Battlefield, P0);
        Settle(game);
        Assert.Equal((milled ? "Other Doctor" : "The Fourteenth Doctor", milled), (game.State.Object(id).Card.Name, Has(game, id, "Haste")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Hulks_thunderclap_breaks_things_when_a_gamma_is_beheld(bool gamma)
    {
        var game = Start();
        Put(game, Cards.Vanilla("Smasher", "{G}", 4, 4, gamma ? "Gamma" : "Bear"), P0);
        var wall = Put(game, Creature("Wall", 0, 9), P1);
        var stone = Mark(game, "Mind Stone", P1);
        Spell(game, "Hulk's Thunderclap", (Color.Green, 2));
        Assert.Equal((4, gamma ? Zone.Graveyard : Zone.Battlefield), (game.State.Object(wall).Damage, In(game, stone)));
    }

    [Fact]
    public void Animus_remembers_and_becomes()
    {
        var game = Start();
        var animus = Mark(game, "The Animus", P0);
        var hero = Put(game, Cards.Vanilla("Hero", "{G}", 6, 6, "Human") with { Supertypes = ["Legendary"] }, P1, Zone.Graveyard);
        Put(game, Bear, P1, Zone.Graveyard);
        Begin(game, Step.End);
        Assert.Equal((Zone.Exile, 1), (In(game, hero), Counters(game, hero, "memory")));
        var mine = Put(game, Cards.Vanilla("Mine", "{G}", 1, 1, "Human") with { Supertypes = ["Legendary"] }, P0);
        game.Emit(new StepBegan(Step.Main1, P0));
        Activate(game, animus);
        Assert.Equal(6, Power(game, mine));
        game.Emit(new TemporaryEffectsExpired(1));
        game.Emit(new TurnBegan(2, P1));
        Assert.Equal(6, Power(game, mine));
        game.Emit(new TemporaryEffectsExpired(2));
        game.Emit(new TurnBegan(3, P0));
        Assert.Equal(1, Power(game, mine));
    }

    [Fact]
    public void Mirror_match_blocks_each_with_itself()
    {
        var game = Start();
        game.Emit(new TurnBegan(2, P1));
        Begin(game, Step.DeclareAttackers, P1);
        var (one, two) = (Put(game, Creature("One", 3, 3), P1), Put(game, Creature("Two", 2, 2), P1));
        Attack(game, one, two);
        var idle = Put(game, Bear, P1);
        game.Emit(new StepBegan(Step.DeclareBlockers, P1));
        Spell(game, "Mirror Match", (Color.Blue, 6));
        var made = Tokens(game, 0);
        Assert.Equal([("One", one), ("Two", two)], made.OrderBy(x => x.Card.Name).Select(x => (x.Card.Name, x.Blocking.Value)));
        Assert.True(History.WasBlocked(game.State, one) && History.WasBlocked(game.State, two));
        Begin(game, Step.EndCombat, P1);
        Assert.Empty(Tokens(game, 0));
    }

    [Fact]
    public void Sauron_turns_a_creature_into_a_dinosaur()
    {
        var game = Start(new Eager(option: 1));
        var angel = Mark(game, "Serra Angel", P1);
        Enter(game, "Sauron, Dino Devotee");
        Assert.Equal((1, 5, true, false, true), (Counters(game, angel, "saurian"), Power(game, angel), Is(game, angel, "Dinosaur"), Is(game, angel, "Angel"), Traits(game, angel).Colors.SetEquals([Color.Green])));
        game.Emit(new CountersChanged(angel, "saurian", -1));
        Assert.Equal((4, true), (Power(game, angel), Is(game, angel, "Angel")));
    }

    [Fact]
    public void Aven_courier_carries_a_counter_once()
    {
        var game = Start(new Fed("Test Bear"));
        var loaded = Put(game, Creature("Loaded", 1, 1), P0);
        game.Emit(new CountersChanged(loaded, "reach", 2));
        var bear = Put(game, Bear, P0);
        var courier = Attack(game, "Aven Courier");
        Assert.Equal(1, Counters(game, bear, "reach"));
        Attack(game, courier);
        Assert.Equal(1, Counters(game, bear, "reach"));
    }

    [Theory]
    [InlineData(Zone.Hand)]
    [InlineData(Zone.Graveyard)]
    public void Anrakyr_buys_an_artifact_with_life(Zone from)
    {
        var game = Start();
        EmptyHand(game, P0);
        var stone = Put(game, Named("Mind Stone"), P0, from);
        Attack(game, "Anrakyr the Traveller");
        Assert.Equal((Zone.Battlefield, 18), (In(game, stone), Life(game, P0)));
    }

    [Fact]
    public void Parapet_thrasher_has_no_one_else_to_burn()
    {
        var game = Start(new Eager(option: 2));
        var thrasher = Mark(game, "Parapet Thrasher", P0);
        Hit(game, thrasher, P1, 4);
        Assert.Equal((16, 20), (Life(game, P1), Life(game, P0)));
    }

    [Fact]
    public void Windshaper_moves_every_attack()
    {
        var game = Start(new Fed("Ajani Goldmane"));
        var ajani = Mark(game, "Ajani Goldmane", P0);
        var (one, two) = (Put(game, Bear, P1), Put(game, Bear, P1));
        game.Emit(new TurnBegan(2, P1));
        Begin(game, Step.DeclareAttackers, P1);
        typeof(Game).GetField("_defender", Hidden).SetValue(game, P0);
        Attack(game, one, two);
        Enter(game, "Windshaper Planetar");
        Assert.All(new[] { one, two }, x => Assert.Equal(TargetRef.Of(ajani), Game.AttackTargetOf(game.State, game.State.Object(x))));
    }

    [Fact]
    public void Weaver_king_takes_what_was_milled()
    {
        var game = Start();
        var old = Put(game, Creature("Old", 9, 9), P1, Zone.Graveyard);
        var bear = Top(game, Bear, P1);
        Hit(game, Mark(game, "The Weaver King", P0), P1, 3);
        Assert.Equal((Zone.Battlefield, P0, Zone.Graveyard), (In(game, bear), game.State.Object(bear).Controller, In(game, old)));
        Assert.Equal(3, game.P1().Graveyard.Count);
    }

    [Fact]
    public void Pandorica_holds_while_it_stays_tapped()
    {
        var game = Start();
        var box = Mark(game, "The Pandorica", P0);
        var bear = Put(game, Bear, P1);
        game.Emit(new Tapped(bear));
        Mana(game, (Color.White, 2));
        Activate(game, box);
        Assert.True(game.State.Object(bear) is { PhasedOut: true, Tapped: false });
        Upkeep(game, P1, 2);
        Assert.True(game.State.Object(bear).PhasedOut);
        game.Emit(new Untapped(box));
        Settle(game);
        Assert.False(game.State.Object(bear).PhasedOut);
    }

    [Fact]
    public void Lucius_comes_back_when_the_other_goes()
    {
        var game = Start();
        var lucius = Mark(game, "Lucius the Eternal", P0);
        var (host, other) = (Put(game, Bear, P1), Put(game, Bear, P0));
        game.Destroy(lucius);
        Settle(game);
        Assert.Equal(Zone.Exile, In(game, lucius));
        game.Destroy(other);
        Settle(game);
        Assert.Equal(Zone.Exile, In(game, lucius));
        game.MoveToZone(host, Zone.Hand);
        Settle(game);
        Assert.Equal(Zone.Battlefield, In(game, lucius));
    }

    [Theory]
    [InlineData(2, 3, 2)]
    [InlineData(9, 0, 5)]
    public void Bloatfly_swarm_spreads_rads(int damage, int left, int rads)
    {
        var game = Start();
        var swarm = Mark(game, "Bloatfly Swarm", P0);
        game.DealDamage(Put(game, Bear, P1), TargetRef.Of(swarm), damage, false);
        Assert.Equal((left, rads, rads, 0), (Counters(game, swarm), game.P0().CountersOf("rad"), game.P1().CountersOf("rad"), game.State.Object(swarm).Damage));
    }

    [Fact]
    public void Bloatfly_swarm_takes_damage_with_no_counter_left()
    {
        var game = Start();
        var swarm = Mark(game, "Bloatfly Swarm", P0);
        game.Emit(new TemporaryEffectAdded(new TemporaryEffect(swarm, 0, 5, [], 1)));
        game.Emit(new CountersChanged(swarm, "+1/+1", -5));
        game.DealDamage(Put(game, Bear, P1), TargetRef.Of(swarm), 2, false);
        Assert.Equal((2, 0), (game.State.Object(swarm).Damage, game.P1().CountersOf("rad")));
    }

    [Fact]
    public void Cruel_entertainment_trades_turns()
    {
        var game = Start();
        Spell(game, "Cruel Entertainment", (Color.Black, 7));
        Assert.Equal([(P1, P0), (P0, P1)], game.Log.OfType<PlayerControlGained>().Select(x => (x.Player, x.Controller)));
    }

    [Fact]
    public void Grenzos_rebuttal_takes_one_of_each_from_both()
    {
        var game = Start();
        ObjectId[] Row(PlayerId who) => [Mark(game, "Mind Stone", who), Put(game, Bear, who), Put(game, Cards.Basic("Forest"), who)];
        var (mine, theirs) = (Row(P0), Row(P1));
        Spell(game, "Grenzo's Rebuttal", (Color.Red, 6));
        Assert.All(theirs, x => Assert.Equal(Zone.Graveyard, In(game, x)));
        Assert.Equal((Zone.Graveyard, Zone.Graveyard), (In(game, mine[0]), In(game, mine[2])));
        Assert.Equal(1, game.State.Battlefield.Count(x => x.Controller == P0 && Characteristics.Of(game.State, x).IsCreature));
    }

    [Fact]
    public void Auditore_ambush_finds_ezio()
    {
        var game = Start(new Eager(option: 1, face: true));
        var ezio = Put(game, Cards.Vanilla("Ezio, Blade of Vengeance", "{G}", 5, 5, "Assassin"), P1, Zone.Graveyard);
        Spell(game, "Auditore Ambush", (Color.Blue, 2), (Color.Black, 2));
        Assert.Equal(Zone.Hand, In(game, ezio));
    }

    [Fact]
    public void Five_doctors_are_gathered()
    {
        var game = Start();
        var doctors = Enumerable.Range(0, 6).Select(i => Top(game, Cards.Vanilla($"Doctor {i}", "{G}", 1, 1, "Doctor"), P0)).ToList();
        Spell(game, "The Five Doctors", (Color.Green, 6));
        Assert.Equal(5, doctors.Count(x => In(game, x) == Zone.Hand));
    }
}
