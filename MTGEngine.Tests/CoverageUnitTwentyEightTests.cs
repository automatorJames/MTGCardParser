using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Coverage unit 28: keywords given to spells, creatures by the handful, and enchantments that wake on your turn.</summary>
public sealed class CoverageUnitTwentyEightTests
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

    /// <summary>The card in exile, free to be cast from there this turn, is cast.</summary>
    static void FromExile(Game game, string name, params (Color, int)[] mana)
    {
        var card = Put(game, Cards.Named(name), P0, Zone.Exile);
        game.Emit(new PermissionGranted(new PlayPermission(card, P0, game.State.Object(card).ZoneChangeCount, game.State.Turn, false)));
        Mana(game, mana);
        Cast(game, card);
    }

    [Fact]
    public void Wild_magic_cascades_from_exile_once()
    {
        var game = Start();
        Put(game, Cards.Named("Wild-Magic Sorcerer"), P0);
        var cards = Deck(game, P0, "Sol Ring", "Ornithopter", "Bonesplitter");
        // A spell from the hand first: neither cascades nor uses the first one up.
        Spell(game, "Hill Giant", (Color.Red, 4));
        Assert.Equal(Zone.Library, In(game, cards[0]));
        FromExile(game, "Hill Giant", (Color.Red, 4));
        Assert.Equal(Zone.Battlefield, In(game, cards[0]));
        FromExile(game, "Hill Giant", (Color.Red, 4));
        Assert.Equal((Zone.Library, Zone.Library), (In(game, cards[1]), In(game, cards[2])));
    }

    [Fact]
    public void Nadu_looks_twice_each_turn()
    {
        var game = Start();
        Put(game, Cards.Named("Nadu, Winged Wisdom"), P0);
        var blade = Put(game, Cards.Named("Bonesplitter"), P0);
        var cards = Deck(game, P0, "Forest", "Sol Ring", "Ornithopter");
        // Equipped three times over, the same creature being the target each time: once more next turn.
        for (var i = 0; i < 3; i++)
            Use(game, blade, (Color.Red, 1));
        Assert.Equal((Zone.Battlefield, Zone.Hand, Zone.Library), (In(game, cards[0]), In(game, cards[1]), In(game, cards[2])));
        game.Emit(new TurnBegan(game.State.Turn + 1, P0));
        To(game, Step.Main1, P0);
        Use(game, blade, (Color.Red, 1));
        Assert.Equal(Zone.Hand, In(game, cards[2]));
    }

    [Fact]
    public void Bello_wakes_the_big_ones_on_your_turn()
    {
        var game = Start();
        Put(game, Cards.Named("Bello, Bard of the Brambles"), P0);
        var (large, small, blade, theirs) = (Put(game, Rock("Large", 4, "Artifact"), P0), Put(game, Rock("Small", 3, "Artifact"), P0),
            Put(game, Rock("Blade", 5, "Artifact") with { Subtypes = ["Equipment"] }, P0), Put(game, Rock("Theirs", 4, "Artifact"), P1));
        var charm = Put(game, Rock("Charm", 4, "Enchantment"), P0);
        foreach (var id in new[] { large, charm })
        {
            var traits = Traits(game, id);
            Assert.Equal((4, 4, true, true, true), (traits.Power, traits.Toughness, traits.IsCreature, traits.HasKeyword("Indestructible"), traits.Subtypes.Contains("Elemental")));
        }
        Assert.Contains("Artifact", Traits(game, large).Types);
        Assert.All(new[] { small, blade, theirs }, x => Assert.False(Traits(game, x).IsCreature));
        var hand = game.P0().Hand.Count;
        game.DealDamage(large, TargetRef.Of(P1), 4, true);
        Settle(game);
        Assert.Equal(hand + 1, game.P0().Hand.Count);
        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        Assert.False(Traits(game, large).IsCreature);
    }

    [Fact]
    public void Sorcerous_squall_casts_and_exiles()
    {
        var game = Start();
        var bolt = Put(game, Bolt, P1, Zone.Graveyard);
        for (var i = 0; i < 9; i++)
            Put(game, Cards.Basic("Forest"), P1, Zone.Library);
        var before = game.P1().Library.Count;
        Spell(game, "Sorcerous Squall", (Color.Blue, 9));
        Assert.Equal(before - 9, game.P1().Library.Count);
        Assert.Equal(Zone.Exile, In(game, bolt));
        Assert.Contains(game.Log.OfType<SpellCast>(), x => x.Item.Spell == bolt);
    }

    [Fact]
    public void Rejoin_the_fight_returns_what_the_opponent_picks()
    {
        var game = Start();
        var (giant, bear) = (Put(game, Cards.Named("Hill Giant"), P0, Zone.Graveyard), Put(game, Bear, P0, Zone.Graveyard));
        Deck(game, P0, "Forest", "Forest", "Forest");
        Spell(game, "Rejoin the Fight", (Color.Black, 4), (Color.Red, 4));
        Assert.Single(new[] { giant, bear }, x => In(game, x) == Zone.Battlefield);
        Assert.Equal(P0, game.State.Object(In(game, giant) == Zone.Battlefield ? giant : bear).Controller);
    }

    [Fact]
    public void Kindred_summons_finds_as_many_of_the_type()
    {
        var game = Start();
        Put(game, Creature("One", 1, 1, "Zubera"), P0);
        Put(game, Creature("Two", 1, 1, "Zubera"), P0);
        ObjectId Library(string name, string type) => Put(game, Creature(name, 1, 1, type), P0, Zone.Library);
        var (a, other, b, c) = (Library("A", "Zubera"), Library("Other", "Goat"), Library("B", "Zubera"), Library("C", "Zubera"));
        OnTop(game, P0, a, other, b, c);
        Spell(game, "Kindred Summons", (Color.Green, 7));
        var found = new[] { a, other, b, c }.Count(x => In(game, x) == Zone.Battlefield);
        Assert.Equal(Zone.Library, In(game, other));
        Assert.Equal((2, Zone.Library), (found, In(game, c)));
    }

    [Fact]
    public void Synthetic_destiny_waits_for_the_end_step()
    {
        var game = Start();
        var (one, two) = (Put(game, Bear, P0), Put(game, Bear, P0));
        var cards = Deck(game, P0, "Hill Giant", "Forest", "Serra Angel", "Grizzly Bears");
        Spell(game, "Synthetic Destiny", (Color.Blue, 6));
        Assert.Equal((Zone.Exile, Zone.Exile, Zone.Library), (In(game, one), In(game, two), In(game, cards[0])));
        Begin(game, Step.End);
        Assert.Equal((Zone.Battlefield, Zone.Library, Zone.Battlefield, Zone.Library), (In(game, cards[0]), In(game, cards[1]), In(game, cards[2]), In(game, cards[3])));
    }

    [Fact]
    public void Suppression_ray_stuns_as_many_as_it_pays_for()
    {
        var game = Start();
        var foes = new[] { Put(game, Bear, P0), Put(game, Bear, P0), Put(game, Bear, P0) };
        game.Emit(new EnergyChanged(P0, 2));
        Spell(game, "Suppression Ray // Orderly Plaza", (Color.White, 5));
        Assert.All(foes, x => Assert.True(game.State.Object(x).Tapped));
        Assert.Equal(2 - game.P0().Energy, foes.Sum(x => Counters(game, x, "stun")));
        Assert.Equal(2, foes.Sum(x => Counters(game, x, "stun")));
    }

    [Fact]
    public void War_in_heaven_returns_eight_worth()
    {
        var game = Start();
        var (giant, bear) = (Put(game, Cards.Named("Hill Giant"), P0, Zone.Graveyard), Put(game, Bear, P0, Zone.Graveyard));
        var war = Put(game, Cards.Named("The War in Heaven"), P0);
        game.Emit(new CountersChanged(war, "lore", 3));
        Settle(game);
        Assert.All(new[] { giant, bear }, x => Assert.Equal((Zone.Battlefield, 1, true), (In(game, x), Counters(game, x, "necrodermis"), Traits(game, x).Types.Contains("Artifact"))));
    }

    [Fact]
    public void Aloy_discovers_for_the_greatest_power()
    {
        var game = Start();
        Put(game, Cards.Named("Aloy, Savior of Meridian"), P0);
        var golem = Put(game, Rock("Golem", 3, "Artifact", "Creature") with { Power = 4, Toughness = 4 }, P0);
        var myr = Put(game, Cards.Named("Ornithopter"), P0);
        var cards = Deck(game, P0, "Serra Angel", "Hill Giant", "Sol Ring");
        Attack(game, golem, myr);
        Assert.Equal((Zone.Library, Zone.Battlefield, Zone.Library), (In(game, cards[0]), In(game, cards[1]), In(game, cards[2])));
    }

    [Fact]
    public void Muse_vortex_casts_one_and_keeps_the_others()
    {
        var game = Start();
        var cards = Deck(game, P0, "Lightning Bolt", "Lightning Bolt", "Hill Giant", "Forest");
        // X is 4.
        Spell(game, "Muse Vortex", (Color.Blue, 6));
        var bolts = cards[..2].Select(x => In(game, x)).Order().ToList();
        Assert.Contains(Zone.Hand, bolts);
        Assert.Contains(Zone.Graveyard, bolts);
        // The other two are on the bottom, in either order.
        Assert.Equal(new[] { cards[2], cards[3] }.OrderBy(x => x.Value), game.P0().Library.TakeLast(2).OrderBy(x => x.Value));
    }
}
