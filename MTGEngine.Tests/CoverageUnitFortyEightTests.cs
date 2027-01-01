using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Coverage unit 48: counters that remain, attacks sent elsewhere, two blockers at least, and the next ability copied.</summary>
public sealed class CoverageUnitFortyEightTests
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

    [Fact]
    public void Mindleecher_plays_what_it_takes()
    {
        var game = Start();
        var taken = Top(game, Bolt, P1);
        var leecher = Mark(game, "Mindleecher", P0);
        game.Emit(new Mutated(leecher, leecher));
        Settle(game);
        Assert.Equal((Zone.Exile, true), (In(game, taken), game.State.Object(taken).FaceDown));
        Mana(game, (Color.Red, 1));
        Assert.True(Casts(game, taken).Any());
        game.Emit(new TemporaryEffectsExpired(1));
        Upkeep(game, P0, 3);
        Mana(game, (Color.Red, 1));
        Assert.True(Casts(game, taken).Any());
    }

    [Fact]
    public void Arcade_gannon_casts_one_from_the_graveyard()
    {
        var game = Start();
        var arcade = Mark(game, "Arcade Gannon", P0);
        var stones = Enumerable.Range(0, 2).Select(_ => Put(game, Named("Mind Stone"), P0, Zone.Graveyard)).ToList();
        var human = Put(game, Cards.Vanilla("Recruit", "{G}", 1, 1, "Human"), P0, Zone.Graveyard);
        var bear = Put(game, Cards.Vanilla("Cub", "{G}", 1, 1, "Bear"), P0, Zone.Graveyard);
        Mana(game, (Color.Green, 6));
        game.Emit(new CountersChanged(arcade, "quest", 1));
        Assert.Equal((false, true, false), (Casts(game, stones[0]).Any(), Casts(game, human).Any(), Casts(game, bear).Any()));
        game.Emit(new CountersChanged(arcade, "quest", 1));
        Cast(game, stones[0]);
        Assert.Equal(Zone.Battlefield, In(game, stones[0]));
        Assert.Equal((false, false), (Casts(game, stones[1]).Any(), Casts(game, human).Any()));
    }

    [Theory]
    [InlineData(0, 1, 1)]
    [InlineData(1, 0, 2)]
    [InlineData(2, 0, 0)]
    public void Bribe_taker_takes_one_for_each_kind(int option, int stun, int plus)
    {
        var game = Start(new Eager(option: option));
        var (mine, theirs) = (Put(game, Bear, P0), Put(game, Bear, P1));
        game.Emit(new CountersChanged(mine, "stun", 2));
        game.Emit(new CountersChanged(theirs, "oil", 2));
        game.Emit(new CountersChanged(Put(game, Bear, P0), "+1/+1", 3));
        var taker = Enter(game, "Bribe Taker");
        // (With two choices for +1/+1 counters the third option is none, too.)
        Assert.Equal((stun, option == 1 ? 1 : plus, 0), (Counters(game, taker, "stun"), Counters(game, taker), Counters(game, taker, "oil")));
    }

    [Theory]
    [InlineData("Skullbriar, the Walking Grave", Zone.Graveyard, true)]
    [InlineData("Skullbriar, the Walking Grave", Zone.Exile, true)]
    [InlineData("Skullbriar, the Walking Grave", Zone.Hand, false)]
    [InlineData("Skullbriar, the Walking Grave", Zone.Library, false)]
    [InlineData("Me, the Immortal", Zone.Graveyard, true)]
    [InlineData("Runeclaw Bear", Zone.Graveyard, false)]
    public void Counters_remain_as_it_moves(string name, Zone to, bool kept)
    {
        var game = Start();
        var id = name == "Runeclaw Bear" ? Put(game, Bear, P0) : Mark(game, name, P0);
        game.Emit(new CountersChanged(id, "+1/+1", 3));
        game.MoveToZone(id, to);
        Assert.Equal(kept ? 3 : 0, Counters(game, id));
        game.MoveToZone(id, Zone.Battlefield, P0);
        Assert.Equal(kept ? 3 : 0, Counters(game, id));
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(3, 2)]
    public void Gorm_draws_two_blockers(int bears, int blocking)
    {
        var game = Start();
        var gorm = Mark(game, "Gorm the Great", P0);
        foreach (var _ in new int[bears])
            Put(game, Bear, P1);
        game.PlayTurn(P0);
        Assert.Equal(blocking, game.Log.OfType<BlockersDeclared>().SelectMany(x => x.Blocks).Count(x => x.Attacker == gorm));
    }

    [Fact]
    public void Aces_bat_draws_a_dalek()
    {
        var game = Start();
        var ace = Put(game, Bear, P0);
        Wear(game, "Ace's Baseball Bat", P0, ace);
        var dalek = Put(game, Cards.Vanilla("Dalek Drone", "{G}", 1, 1, "Dalek"), P1);
        Put(game, Bear, P1);
        Assert.Equal((5, false), (Power(game, ace), Has(game, ace, "FirstStrike")));
        game.PlayTurn(P0);
        Assert.Equal([dalek], game.Log.OfType<BlockersDeclared>().SelectMany(x => x.Blocks).Select(x => x.Blocker));
        Attack(game, ace);
        Assert.True(Has(game, ace, "FirstStrike"));
    }

    [Fact]
    public void Out_of_time_holds_creatures_until_it_leaves()
    {
        var game = Start();
        var (mine, theirs) = (Put(game, Bear, P0), Put(game, Bear, P1));
        game.Emit(new Tapped(theirs));
        var time = Enter(game, "Out of Time");
        Assert.Equal((true, true, 2, false), (game.State.Object(mine).PhasedOut, game.State.Object(theirs).PhasedOut, Counters(game, time, "time"), game.State.Object(theirs).Tapped));
        game.Destroy(time);
        Settle(game);
        Assert.Equal((false, false), (game.State.Object(mine).PhasedOut, game.State.Object(theirs).PhasedOut));
    }

    [Theory]
    [InlineData("Portal Mage", true)]
    [InlineData("Misleading Signpost", true)]
    [InlineData("Portal Mage", false)]
    public void An_attack_is_sent_at_a_planeswalker(string name, bool inStep)
    {
        var game = Start(new Fed("Ajani Goldmane"));
        var ajani = Mark(game, "Ajani Goldmane", P0);
        var bear = Put(game, Bear, P1);
        game.Emit(new TurnBegan(2, P1));
        Begin(game, Step.DeclareAttackers, P1);
        typeof(Game).GetField("_defender", Hidden).SetValue(game, P0);
        Attack(game, bear);
        if (!inStep)
            game.Emit(new StepBegan(Step.DeclareBlockers, P1));
        Enter(game, name);
        Assert.Equal(inStep ? TargetRef.Of(ajani) : TargetRef.Of(P0), Game.AttackTargetOf(game.State, game.State.Object(bear)));
    }

    [Fact]
    public void Deep_gnome_answers_lands_put_there()
    {
        var game = Start();
        for (var i = 0; i < 2; i++)
            Top(game, Cards.Basic("Plains"), P0);
        Mark(game, "Deep Gnome Terramancer", P0);
        var played = Put(game, Cards.Basic("Forest"), P1, Zone.Hand);
        game.Emit(new TurnBegan(2, P1));
        game.Emit(new StepBegan(Step.Main1, P1));
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<PlayLand>().First(x => x.Card == played), P1);
        Settle(game);
        int Plains() => game.State.Battlefield.Count(x => x.Controller == P0 && x.Card.Name == "Plains");
        Assert.Equal((Zone.Battlefield, 0), (In(game, played), Plains()));
        foreach (var _ in new int[2])
        {
            var growth = Put(game, Named("Rampant Growth"), P1, Zone.Hand);
            game.Emit(new ManaAdded(P1, Color.Green, 2));
            game.Emit(new PriorityGiven(P1));
            game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == growth), P1);
            Settle(game);
        }
        Assert.Equal(1, Plains());
        Assert.True(game.State.Battlefield.Single(x => x.Controller == P0 && x.Card.Name == "Plains").Tapped);
    }

    [Fact]
    public void Aegis_shields_who_is_mentored()
    {
        var game = Start();
        var (teacher, pupil, idle) = (Put(game, Bear, P0), Put(game, Creature("Pupil", 1, 1), P0), Put(game, Creature("Idle", 1, 1), P0));
        Wear(game, "Aegis of the Legion", P0, teacher);
        Attack(game, teacher, pupil);
        Assert.Equal((1, 1, 0, 0), (Counters(game, pupil), Counters(game, pupil, "shield"), Counters(game, idle, "shield"), Counters(game, teacher, "shield")));
    }

    [Theory]
    [InlineData(2, true)]
    [InlineData(1, false)]
    public void Mighty_servant_wants_two_in_its_crew(int crew, bool gains)
    {
        var game = Start();
        var servant = Mark(game, "Mighty Servant of Leuk-o", P0);
        for (var i = 0; i < crew; i++)
            Put(game, Creature("Hand", crew == 1 ? 4 : 2, 2), P0);
        Activate(game, servant);
        var hand = Hand(game);
        Hit(game, servant, P1, 1);
        Assert.Equal(hand + (gains ? 2 : 0), Hand(game));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Glorfindel_grows_as_you_scry(int mode)
    {
        var game = Start(new Eager(option: mode));
        var glorfindel = Mark(game, "Glorfindel, Dauntless Rescuer", P0);
        for (var i = 0; i < 3; i++)
            Put(game, Bear, P1);
        Spell(game, "Opt", (Color.Blue, 1));
        Assert.Equal(4, Power(game, glorfindel));
    }

    [Fact]
    public void Aragorn_shares_what_he_is_given()
    {
        var game = Start(new Fed("Test Bear"));
        var aragorn = Mark(game, "Aragorn, Company Leader", P0);
        var bear = Put(game, Bear, P0);
        game.TemptWithRing(P0);
        Settle(game);
        var bearer = game.P0().RingBearer;
        Assert.Equal((bearer == bear ? 1 : 0, bearer == bear ? 1 : 0), (Counters(game, aragorn, "first strike"), Counters(game, bear, "first strike")));
        game.Emit(new CountersChanged(aragorn, "+1/+1", 2, P0));
        Settle(game);
        Assert.Equal((2, 1), (Counters(game, aragorn), Counters(game, bear)));
        game.Emit(new CountersChanged(aragorn, "stun", 1, P1));
        Settle(game);
        Assert.Equal(0, Counters(game, bear, "stun"));
    }

    [Fact]
    public void Blue_teaches_other_dinosaurs()
    {
        var game = Start();
        var blue = Mark(game, "Blue, Loyal Raptor", P0);
        game.Emit(new CountersChanged(blue, "reach", 2));
        game.Emit(new CountersChanged(blue, "+1/+1", 3));
        var raptor = Put(game, Cards.Vanilla("Raptor", "{G}", 1, 1, "Dinosaur"), P0);
        var bear = Put(game, Bear, P0);
        Assert.Equal((1, 1, 0), (Counters(game, raptor, "reach"), Counters(game, raptor), Counters(game, bear)));
    }

    [Fact]
    public void Haldan_plays_what_was_fetched()
    {
        var game = Start();
        var haldan = Mark(game, "Haldan, Avid Arcanist", P0);
        ObjectId Fetched(CardDefinition card, bool mark = true)
        {
            var id = Put(game, card, P1, Zone.Exile);
            // ("Cards you exiled.")
            game.Emit(new ExiledWith(new ExileLink(haldan, game.State.Object(haldan).ZoneChangeCount, id, game.State.Object(id).ZoneChangeCount, P0, P0)));
            if (mark)
                game.Emit(new CountersChanged(id, "fetch", 1));
            return id;
        }
        var (bolt, plain, bear, land) = (Fetched(Bolt), Fetched(Bolt, mark: false), Fetched(Bear), Fetched(Cards.Basic("Island")));
        Mana(game, (Color.Green, 4));
        Assert.Equal((true, false, false, true), (Casts(game, bolt).Any(), Casts(game, plain).Any(), Casts(game, bear).Any(), game.LegalActions(P0).OfType<PlayLand>().Any(x => x.Card == land)));
    }

    [Fact]
    public void Jayas_phoenix_copies_the_next_loyalty_ability()
    {
        var game = Start();
        var ajani = Mark(game, "Ajani Goldmane", P0);
        Hit(game, "Jaya's Phoenix");
        var life = Life(game, P0);
        Turn(game, ajani, "+1");
        Assert.Equal(life + 4, Life(game, P0));
        var second = Mark(game, "Ajani Goldmane", P0);
        Turn(game, second, "+1");
        Assert.Equal(life + 6, Life(game, P0));
    }

    [Fact]
    public void Dynaheir_copies_an_ability_worth_four()
    {
        var game = Start();
        var dynaheir = Mark(game, "Dynaheir, Invoker Adept", P0);
        Activate(game, dynaheir);
        var tome = Mark(game, "Jayemdae Tome", P0);
        var stone = Mark(game, "Mind Stone", P0);
        Mana(game, (Color.Green, 5));
        var hand = Hand(game);
        Activate(game, stone);
        Assert.Equal(hand + 1, Hand(game));
        Activate(game, tome);
        Assert.Equal(hand + 3, Hand(game));
    }

    [Fact]
    public void Dynaheir_wakes_the_others()
    {
        var game = Start();
        Mark(game, "Dynaheir, Invoker Adept", P0);
        var fresh = Mark(game, "Prodigal Pyromancer", P0);
        game.Emit(new ZoneMoved(fresh, Zone.Battlefield, Zone.Exile, P0));
        game.MoveToZone(fresh, Zone.Battlefield, P0);
        Assert.NotEmpty(Abilities(game, fresh));
    }

    [Theory]
    [InlineData(0, 1, 20)]
    [InlineData(1, 0, 16)]
    public void Immard_builds_or_spends(int option, int charge, int life)
    {
        var game = Start(new Charges(option));
        var immard = Mark(game, "Immard, the Stormcleaver", P0);
        Entered(game, immard);
        if (option == 1)
            game.Emit(new CountersChanged(immard, "charge", 1));
        Attack(game, immard);
        Assert.Equal((charge, life), (Counters(game, immard, "charge"), Life(game, P1)));
    }

    /// <summary>Lets it enter, and takes off what its entering put on it.</summary>
    static void Entered(Game game, ObjectId id)
    {
        Settle(game);
        if (Counters(game, id, "charge") is > 0 and var on)
            game.Emit(new CountersChanged(id, "charge", -on));
    }

    /// <summary>Removes a counter or not as told, and aims at the other player.</summary>
    sealed class Charges(int first) : IDecisionMaker
    {
        readonly Eager _rest = new(face: true);

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is YesNo ? new DecisionResponse(Yes: first == 1) : _rest.Decide(state, decision);
    }

    [Fact]
    public void Immard_with_nothing_to_remove_builds()
    {
        var game = Start(new Charges(1));
        var immard = Mark(game, "Immard, the Stormcleaver", P0);
        Entered(game, immard);
        Attack(game, immard);
        Assert.Equal((1, 20), (Counters(game, immard, "charge"), Life(game, P1)));
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(3, 1)]
    public void Outrageous_robbery_is_not_for_the_turn_only(int turn, int bolts)
    {
        var game = Start();
        var bolt = Top(game, Bolt, P1);
        Spell(game, "Outrageous Robbery", (Color.Black, 4));
        if (turn > 1)
        {
            game.Emit(new TemporaryEffectsExpired(1));
            Upkeep(game, P0, turn);
        }
        Assert.Equal(Zone.Exile, In(game, bolt));
        Mana(game, (Color.Green, 1));
        Assert.Equal(bolts == 1, Casts(game, bolt).Any());
    }

    [Theory]
    [InlineData("Expensive Taste", Zone.Exile)]
    [InlineData("Dead Man's Chest", Zone.Exile)]
    [InlineData("The Omenkeel", Zone.Exile)]
    public void Stolen_cards_stay_playable(string name, Zone at)
    {
        var game = Start();
        var under = Top(game, name == "The Omenkeel" ? Cards.Basic("Island") : Bolt, P1);
        if (name == "Expensive Taste")
            Spell(game, "Decadent Dragon // Expensive Taste", (Color.Black, 3));
        else if (name == "Dead Man's Chest")
        {
            var bear = Put(game, Bear, P1);
            Wear(game, name, P0, bear);
            game.Destroy(bear);
            Settle(game);
        }
        else
            Hit(game, Put(game, Named("Cosima, God of the Voyage // The Omenkeel") is { Back: { } back } ? back : null, P0), P1, 1);
        Assert.Equal(at, In(game, under));
        game.Emit(new TemporaryEffectsExpired(1));
        Upkeep(game, P0, 3);
        game.Emit(new StepBegan(Step.Main1, P0));
        Mana(game, (Color.Red, 1));
        Assert.True(name == "The Omenkeel" ? game.LegalActions(P0).OfType<PlayLand>().Any(x => x.Card == under) : Casts(game, under).Any());
    }
}
