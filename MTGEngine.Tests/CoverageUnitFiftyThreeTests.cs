using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Coverage unit 53: cards foretold and suspended by others, four card types among them, and abilities paid for in life and in creatures.</summary>
public sealed class CoverageUnitFiftyThreeTests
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

    [Fact]
    public void Doomguide_unearths_the_party()
    {
        var game = Start();
        Mark(game, "Solemn Doomguide", P0);
        var cleric = Put(game, Creature("Priest", 2, 2, "Cleric"), P0, Zone.Graveyard);
        var bear = Put(game, Bear, P0, Zone.Graveyard);
        Mana(game, (Color.Black, 2));
        Assert.Empty(Uses(game, bear));
        Activate(game, cleric);
        Assert.Equal(Zone.Battlefield, In(game, cleric));
        Assert.True(Has(game, cleric, "Haste"));
        Begin(game, Step.End);
        Assert.Equal(Zone.Exile, In(game, cleric));
    }

    [Fact]
    public void Solar_array_gives_the_next_artifact_sunburst()
    {
        var game = Start();
        var array = Mark(game, "Solar Array", P0);
        Activate(game, array);
        var golem = Put(game, Of("Golem", "{4}", "Artifact", "Creature"), P0, Zone.Hand);
        var second = Put(game, Of("Rock", "{2}", "Artifact"), P0, Zone.Hand);
        game.Emit(new PoolEmptied(P0));
        Mana(game, (Color.Red, 2), (Color.Blue, 2));
        Cast(game, golem);
        Assert.Equal(2, Counters(game, golem));
        Mana(game, (Color.Red, 1), (Color.Blue, 1));
        Cast(game, second);
        Assert.Equal(0, Counters(game, second, "charge"));
    }

    [Fact]
    public void Lux_artillery_gives_sunburst()
    {
        var game = Start();
        Mark(game, "Lux Artillery", P0);
        var golem = Put(game, Of("Golem", "{4}", "Artifact", "Creature"), P0, Zone.Hand);
        Mana(game, (Color.Red, 2), (Color.Blue, 2));
        Cast(game, golem);
        Assert.Equal(2, Counters(game, golem));
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void Winter_wants_four_types(bool fourth, bool returned)
    {
        var game = Start();
        Mark(game, "Winter, Cynical Opportunist", P0);
        var beast = Put(game, Bear, P0, Zone.Graveyard);
        foreach (var type in new[] { "Instant", "Sorcery" })
            Put(game, Of(type, "{1}", type), P0, Zone.Graveyard);
        if (fourth)
            Put(game, Of("Tribal", "{1}", "Kindred", "Instant"), P0, Zone.Graveyard);
        Begin(game, Step.End);
        Assert.Equal(returned ? Zone.Battlefield : Zone.Graveyard, In(game, beast));
        Assert.Equal(returned ? 1 : 0, Counters(game, beast, "finality"));
        Assert.Equal(returned ? 0 : 3, game.P0().Graveyard.Count);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Nethergoyf_escapes_for_four_types(bool four)
    {
        var game = Start();
        var goyf = Put(game, Named("Nethergoyf"), P0, Zone.Graveyard);
        foreach (var type in new[] { "Instant", "Sorcery", "Artifact", four ? "Enchantment" : "Artifact" })
            Put(game, Of(type, "{1}", type), P0, Zone.Graveyard);
        Mana(game, (Color.Black, 3));
        Assert.Equal(four, CanCast(game, goyf));
        if (!four)
            return;
        Cast(game, goyf);
        Assert.Equal((Zone.Battlefield, 0), (In(game, goyf), game.P0().Graveyard.Count));
    }

    [Fact]
    public void Indominus_rex_learns_from_what_is_discarded()
    {
        var game = Start();
        Put(game, Named("Serra Angel"), P0, Zone.Hand);
        Put(game, Named("Vampire Nighthawk"), P0, Zone.Hand);
        var forest = Put(game, Cards.Basic("Forest"), P0, Zone.Hand);
        var rex = Put(game, Named("Indominus Rex, Alpha"), P0, Zone.Hand);
        Mana(game, (Color.Blue, 3), (Color.Green, 2));
        Cast(game, rex);
        Assert.Equal((1, 1, 1, 0), (Counters(game, rex, "flying"), Counters(game, rex, "vigilance"), Counters(game, rex, "deathtouch"), Counters(game, rex, "haste")));
        Assert.True(Has(game, rex, "Flying"));
        Assert.Equal((Zone.Hand, 5, 1), (In(game, forest), Hand(game), Counters(game, rex, "lifelink")));
    }

    [Fact]
    public void Rayami_has_what_the_bled_had()
    {
        var game = Start();
        var rayami = Mark(game, "Rayami, First of the Fallen", P0);
        var bird = Put(game, Named("Serra Angel"), P1);
        Put(game, Named("Raging Goblin"), P1, Zone.Exile);
        Assert.False(Has(game, rayami, "Flying"));
        game.Destroy(bird);
        Settle(game);
        Assert.Equal((Zone.Exile, 1), (In(game, bird), Counters(game, bird, "blood")));
        Assert.True(Has(game, rayami, "Flying"));
        Assert.False(Has(game, rayami, "Haste"));
    }

    [Fact]
    public void Ride_the_avalanche_speeds_and_rewards_one_spell()
    {
        var game = Start();
        var other = Put(game, Creature("Mine", 1, 1), P0);
        Spell(game, "Ride the Avalanche", (Color.Green, 1), (Color.Blue, 1));
        var bear = Put(game, Bear, P0, Zone.Hand);
        var second = Put(game, Bear, P0, Zone.Hand);
        game.Emit(new StepBegan(Step.End, P0));
        Mana(game, (Color.Green, 4));
        Assert.True(CanCast(game, second));
        Cast(game, bear);
        Assert.Equal(2, Counters(game, other));
        Mana(game, (Color.Green, 4));
        Assert.False(CanCast(game, second));
    }

    [Theory]
    [InlineData(true, 2, 16)]
    [InlineData(false, 1, 18)]
    public void Verrak_pays_the_life_again(bool pays, int drawn, int life)
    {
        var game = Start(new Eager(pays));
        Mark(game, "Verrak, Warped Sengir", P0);
        var well = Mark(game, "Arguel's Blood Fast // Temple of Aclazotz", P0);
        Use(game, well, (Color.Black, 2));
        Assert.Equal((drawn, life), (Hand(game), Life(game, P0)));
    }

    [Fact]
    public void Verrak_ignores_abilities_paid_for_in_mana()
    {
        var game = Start();
        Mark(game, "Verrak, Warped Sengir", P0);
        Use(game, Mark(game, "Azure Mage", P0), (Color.Blue, 4));
        Assert.Equal((1, 20), (Hand(game), Life(game, P0)));
    }

    [Fact]
    public void Ashnod_copies_what_a_sacrifice_paid_for()
    {
        var game = Start();
        Mark(game, "Ashnod the Uncaring", P0);
        var theirs = Put(game, Creature("Theirs", 5, 5), P1);
        Activate(game, Mark(game, "Mogg Fanatic", P0));
        Assert.Equal(2, game.State.Object(theirs).Damage);
        Activate(game, Mark(game, "Prodigal Sorcerer", P0));
        Assert.Equal(3, game.State.Object(theirs).Damage);
    }

    [Fact]
    public void Puresteel_angel_saves_once()
    {
        var game = Start();
        var angel = Mark(game, "Puresteel Angel", P0);
        Put(game, Bear, P0, Zone.Graveyard);
        Hit(game, angel, P1, 4);
        game.Emit(new PoisonChanged(P0, 3));
        game.DealDamage(angel, TargetRef.Of(P0), 25, combat: false);
        Settle(game);
        Assert.Equal((20, 0, 0), (Life(game, P0), game.P0().Graveyard.Count, game.P0().Poison));
        Assert.DoesNotContain(game.State.Objects.Values, x => x.Zone == Zone.Command && x.Card.Types.Contains("Emblem"));
        game.DealDamage(angel, TargetRef.Of(P0), 25, combat: false);
        Settle(game);
        Assert.True(game.P0().Lost);
    }

    [Fact]
    public void River_song_draws_from_the_bottom()
    {
        var game = Start();
        Mark(game, "River Song", P0);
        var top = Top(game, Bear, P0);
        var bottom = game.P0().Library[^1];
        game.Draw(P0, 1);
        Assert.Equal((Zone.Library, Zone.Hand), (In(game, top), In(game, bottom)));
        var theirs = game.State.Player(P1).Library[0];
        game.Draw(P1, 1);
        Assert.Equal(Zone.Hand, In(game, theirs));
    }

    [Fact]
    public void River_song_punishes_a_peek()
    {
        var game = Start();
        var river = Mark(game, "River Song", P0);
        var seer = Mark(game, "Viscera Seer", P1);
        Activate(game, seer, by: P1);
        Assert.Equal((1, 17), (Counters(game, river), Life(game, P1)));
    }

    [Fact]
    public void Wedding_suspends_a_card_for_each()
    {
        var game = Start();
        EmptyHand(game, P0);
        EmptyHand(game, P1);
        var mine = Put(game, Bear, P0, Zone.Hand);
        var theirs = Put(game, Cards.Vanilla("Big", "{4}{G}", 5, 5, "Bear"), P1, Zone.Hand);
        Spell(game, "The Wedding of River Song", (Color.White, 3));
        Assert.Equal((Zone.Exile, Zone.Exile), (In(game, mine), In(game, theirs)));
        Assert.Equal((2, 2), (Hand(game), game.State.Player(P1).Hand.Count));
        var left = Counters(game, mine, "time");
        Assert.InRange(left, 1, 3);
        Assert.InRange(Counters(game, theirs, "time"), 4, 5);
        for (var turn = 0; turn < left; turn++)
            Upkeep(game, P0, 3 + 2 * turn);
        Assert.Equal(Zone.Battlefield, In(game, mine));
    }

    [Fact]
    public void Suspend_suspends_a_creature()
    {
        var game = Start();
        var theirs = Put(game, Bear, P1);
        Spell(game, "Suspend", (Color.Blue, 1));
        Assert.Equal((Zone.Exile, 2), (In(game, theirs), Counters(game, theirs, "time")));
        Upkeep(game, P0, 3);
        Assert.Equal(2, Counters(game, theirs, "time"));
        Upkeep(game, P1, 4);
        Upkeep(game, P1, 6);
        Assert.Equal((Zone.Battlefield, P1), (In(game, theirs), game.State.Object(theirs).Controller));
    }

    [Theory]
    [InlineData(3, false)]
    [InlineData(7, true)]
    public void Wheel_of_potential_plays_what_was_exiled_for_seven(int energy, bool plays)
    {
        var game = Start();
        EmptyHand(game, P0);
        EmptyHand(game, P1);
        var bear = Put(game, Bear, P0, Zone.Hand);
        var theirs = Put(game, Bear, P1, Zone.Hand);
        if (energy > 3)
            game.Emit(new EnergyChanged(P0, energy - 3));
        Spell(game, "Wheel of Potential", (Color.Red, 3));
        Assert.Equal((Zone.Exile, Zone.Exile), (In(game, bear), In(game, theirs)));
        Assert.Equal((energy, energy), (Hand(game), game.State.Player(P1).Hand.Count));
        Assert.Equal(plays, Playable(game, bear));
        Assert.False(CanCast(game, theirs));
    }

    [Fact]
    public void Power_struggle_trades_like_for_like()
    {
        var game = Start();
        Mark(game, "Power Struggle", P0);
        foreach (var land in game.State.Battlefield.Where(x => x.Card.IsLand).ToList())
            game.MoveToZone(land.Id, Zone.Exile);
        var mine = Put(game, Bear, P0);
        var theirs = Put(game, Creature("Theirs", 3, 3), P1);
        var rock = Put(game, Of("Rock", "{2}", "Artifact"), P1);
        Upkeep(game, P0, 3);
        Assert.Equal((P1, P0, P1), (game.State.Object(mine).Controller, game.State.Object(theirs).Controller, game.State.Object(rock).Controller));
        Upkeep(game, P1, 4);
        Assert.Equal(P1, game.State.Object(rock).Controller);
    }

    [Theory]
    [InlineData("Artifact", true)]
    [InlineData("Creature", false)]
    public void Blast_furnace_hellkite_is_offered_an_artifact(string type, bool offered)
    {
        var game = Start();
        var fodder = Put(game, Of("Offered", "{5}", type), P0);
        var kite = Put(game, Named("Blast-Furnace Hellkite"), P0, Zone.Hand);
        game.Emit(new StepBegan(Step.End, P0));
        Mana(game, (Color.Red, 4));
        Assert.Equal(offered, CanCast(game, kite));
        if (!offered)
            return;
        Cast(game, kite);
        Assert.Equal((Zone.Battlefield, Zone.Graveyard), (In(game, kite), In(game, fodder)));
    }

    [Fact]
    public void Ethereal_valkyrie_foretells_for_two_less()
    {
        var game = Start();
        EmptyHand(game, P0);
        var big = Top(game, Cards.Vanilla("Big", "{3}{G}", 5, 5, "Bear"), P0);
        Enter(game, "Ethereal Valkyrie");
        Assert.True(game.State.Object(big) is { Zone: Zone.Exile, FaceDown: true });
        Mana(game, (Color.Green, 2));
        Assert.False(CanCast(game, big));
        game.Emit(new TurnBegan(3, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        Mana(game, (Color.Green, 2));
        Cast(game, big);
        Assert.Equal(Zone.Battlefield, In(game, big));
    }

    [Fact]
    public void Foretold_soldier_goes_back_to_wait()
    {
        var game = Start();
        var soldier = Mark(game, "The Foretold Soldier", P0);
        Hit(game, soldier, P1, 6);
        Assert.True(game.State.Object(soldier) is { Zone: Zone.Exile, FaceDown: true });
        game.Emit(new TurnBegan(3, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        Mana(game, (Color.Green, 2));
        Cast(game, soldier);
        Assert.Equal(Zone.Battlefield, In(game, soldier));
    }
}
