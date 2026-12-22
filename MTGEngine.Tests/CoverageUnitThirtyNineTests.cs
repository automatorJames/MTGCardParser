using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Coverage unit 39: a die rolled as a cost, what was used from a graveyard, and an ability a token gives.</summary>
public sealed class CoverageUnitThirtyNineTests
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

    [Fact]
    public void Saurons_ransom_splits_four_and_tempts()
    {
        var game = Start();
        var (hand, yard, library) = (Hand(game), game.State.Player(P0).Graveyard.Count, game.State.Player(P0).Library.Count);
        Spell(game, "Sauron's Ransom", (Color.Blue, 2), (Color.Black, 1));
        Assert.Equal(library - 4, game.State.Player(P0).Library.Count);
        // Four cards between the hand and the graveyard, and the spell itself.
        Assert.Equal(hand + yard + 5, Hand(game) + game.State.Player(P0).Graveyard.Count);
        Assert.Contains(game.Log, x => x.ToString().Contains("Ring", StringComparison.Ordinal));
    }

    [Fact]
    public void Plasma_caster_exiles_or_burns_a_blocker()
    {
        var seen = new HashSet<Zone>();
        for (var seed = 1; seed <= 24; seed++)
        {
            var game = Seeded(seed);
            var bear = Put(game, Bear, P0);
            var caster = Wear(game, "Plasma Caster", P0, bear);
            var blocker = Put(game, Creature("Ogre", 1, 3, "Ogre"), P1);
            var idle = Put(game, Creature("Idler", 1, 3, "Ogre"), P1);
            Attack(game, bear);
            game.Emit(new BlockersDeclared(P1, [(blocker, bear)]));
            game.Emit(new PriorityGiven(P0));
            Activate(game, caster);
            Assert.Equal(Zone.Battlefield, In(game, idle));
            if (In(game, blocker) == Zone.Battlefield)
                Assert.Equal(1, game.State.Object(blocker).Damage);
            seen.Add(In(game, blocker));
        }
        Assert.Equal([Zone.Battlefield, Zone.Exile], seen.OrderBy(x => x.ToString()));
    }

    [Fact]
    public void Clay_golem_grows_by_its_die()
    {
        var sizes = new HashSet<int>();
        for (var seed = 1; seed <= 24; seed++)
        {
            var game = Seeded(seed);
            var golem = Put(game, Named("Clay Golem"), P0);
            var theirs = Put(game, Bear, P1);
            Mana(game, (Color.Red, 6));
            Activate(game, golem);
            var size = Counters(game, golem);
            Assert.InRange(size, 1, 8);
            Assert.Equal(game.LastDieRoll, size);
            Assert.Equal(Zone.Graveyard, In(game, theirs));
            sizes.Add(size);
        }
        Assert.True(sizes.Count > 3);
    }

    [Fact]
    public void Toggo_makes_a_rock_to_throw()
    {
        var game = Start(new Eager(face: true));
        Put(game, Named("Toggo, Goblin Weaponsmith"), P0);
        var bear = Put(game, Bear, P0);
        Enter(game, "Forest");
        var rock = Tokens(game, 0).Single();
        Assert.Contains("Equipment", rock.Card.Subtypes);
        Assert.Empty(rock.Card.Colors);
        game.Emit(new Attached(rock.Id, bear));
        Mana(game, (Color.Red, 1));
        Activate(game, bear);
        Assert.Equal(18, Life(game, P1));
        Assert.True(game.State.Object(bear).Tapped);
        Assert.Empty(Tokens(game, 0));
        Assert.Equal(Zone.Battlefield, In(game, bear));
    }

    [Fact]
    public void Toggos_rock_equips_for_one()
    {
        var game = Start();
        var toggo = Put(game, Named("Toggo, Goblin Weaponsmith"), P0);
        Enter(game, "Forest");
        var rock = Tokens(game, 0).Single();
        Mana(game, (Color.Red, 1));
        Activate(game, rock.Id);
        Assert.Equal(toggo, game.State.Object(rock.Id).AttachedTo);
    }

    [Fact]
    public void Frontline_heroism_copies_onto_the_soldier()
    {
        var game = Start();
        Put(game, Named("Frontline Heroism"), P0);
        Settle(game);
        // The one it enters with, then the one the copy targets.
        var first = Tokens(game, 0).Single();
        Spell(game, "Giant Growth", (Color.Green, 1));
        var second = Tokens(game, 0).Single(x => x.Id != first.Id);
        Assert.Equal((4, 4), (Power(game, first.Id), Power(game, second.Id)));
        Assert.True(Has(game, second.Id, "Haste"));
    }

    [Fact]
    public void Frontline_heroism_passes_over_other_targets()
    {
        var game = Start();
        Put(game, Named("Frontline Heroism"), P0);
        Put(game, Creature("Ogre", 1, 5, "Ogre"), P1);
        Settle(game);
        Spell(game, "Lightning Bolt", (Color.Red, 1));
        Assert.Single(Tokens(game, 0));
    }

    [Theory]
    [InlineData("Think Twice", 1)]
    [InlineData(null, 0)]
    public void Laboratory_drudge_wants_a_spell_from_the_graveyard(string name, int drawn)
    {
        var game = Start();
        Put(game, Named("Laboratory Drudge"), P0);
        if (name is not null)
        {
            var card = Put(game, Named(name), P0, Zone.Graveyard);
            Mana(game, (Color.Blue, 3));
            Cast(game, card);
        }
        var hand = Hand(game);
        To(game, Step.End, P0);
        Assert.Equal(hand + drawn, Hand(game));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Laboratory_drudge_counts_abilities_used_there(bool buried, int drawn)
    {
        var game = Start();
        Put(game, Named("Laboratory Drudge"), P0);
        Put(game, Bear, P0);
        if (buried)
        {
            Mana(game, (Color.Black, 4), (Color.Green, 2));
            Activate(game, Put(game, Named("Dreg Mangler"), P0, Zone.Graveyard));
        }
        else
            Activate(game, Put(game, Named("Shuko"), P0));
        var hand = Hand(game);
        To(game, Step.End, P0);
        Assert.Equal(hand + drawn, Hand(game));
        Assert.Equal(buried ? 3 : 0, game.State.Battlefield.Sum(x => x.CountersOf("+1/+1")));
    }

    [Fact]
    public void Order_of_succession_swaps_the_chosen()
    {
        var game = Start();
        var (mine, theirs) = (Put(game, Bear, P0), Put(game, Bear, P1));
        Spell(game, "Order of Succession", (Color.Blue, 4));
        Assert.Equal((P1, P0), (game.State.Object(mine).Controller, game.State.Object(theirs).Controller));
    }

    [Fact]
    public void Order_of_succession_takes_from_the_one_who_has()
    {
        var game = Start();
        var theirs = Put(game, Bear, P1);
        Spell(game, "Order of Succession", (Color.Blue, 4));
        Assert.Equal(P0, game.State.Object(theirs).Controller);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Willie_brings_peace_to_who_draws(bool draws)
    {
        var game = Start(null, new Eager(yes: draws));
        var willie = Put(game, Named("Willie Lumpkin, Postman"), P0);
        var (hand, theirs) = (Hand(game), game.State.Player(P1).Hand.Count);
        Hit(game, willie, P1, 2);
        Assert.Equal((hand + 1, theirs + (draws ? 1 : 0)), (Hand(game), game.State.Player(P1).Hand.Count));
        // One that comes later too.
        var bear = Put(game, Bear, P1);
        To(game, Step.BeginCombat, P1);
        game.Emit(new SummoningSicknessCleared(P1));
        var traits = Characteristics.Of(game.State, game.State.Object(bear));
        Assert.Equal(!draws, !(bool)typeof(Game).GetMethod("AttackForbidden", Hidden).Invoke(game, [traits, bear, null, (TargetRef?)TargetRef.Of(P0)]));
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public void Custodi_soulcaller_returns_one_of_value_one(int value, bool back)
    {
        var game = Start();
        var soulcaller = Put(game, Named("Custodi Soulcaller"), P0);
        var elf = Put(game, Cards.Vanilla("Elf", value == 1 ? "{G}" : "{1}{G}", 1, 1, "Elf"), P0, Zone.Graveyard);
        Attack(game, soulcaller);
        Assert.Equal(back ? Zone.Battlefield : Zone.Graveyard, In(game, elf));
    }

    [Fact]
    public void Localized_destruction_spares_the_power_paid_for()
    {
        var game = Start();
        // Only the one energy it gives.
        var (small, big, theirs) = (Put(game, Creature("Elf", 1, 1, "Elf"), P0), Put(game, Bear, P0), Put(game, Creature("Elf", 1, 1, "Elf"), P1));
        Spell(game, "Localized Destruction", (Color.White, 5));
        Assert.Equal((Zone.Battlefield, Zone.Graveyard, Zone.Graveyard), (In(game, small), In(game, big), In(game, theirs)));
    }

    [Fact]
    public void Fumble_hands_over_what_it_wore()
    {
        var game = Start();
        var theirs = Put(game, Bear, P1);
        var shuko = Wear(game, "Shuko", P1, theirs);
        var pacifism = Wear(game, "Pacifism", P1, theirs);
        var mine = Put(game, Creature("Ogre", 3, 3, "Ogre"), P0);
        Spell(game, "Fumble", (Color.Blue, 2));
        Assert.Equal(Zone.Hand, In(game, theirs));
        Assert.Equal((P0, P0), (game.State.Object(shuko).Controller, game.State.Object(pacifism).Controller));
        Assert.Equal((mine, mine), (game.State.Object(shuko).AttachedTo, game.State.Object(pacifism).AttachedTo));
    }
}
