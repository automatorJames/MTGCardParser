using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Coverage unit 29: energy paid for as much as you like, types given everywhere, and what comes back or is chosen in secret.</summary>
public sealed class CoverageUnitTwentyNineTests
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

    /// <summary>Player one casts the card while player zero holds priority after it.</summary>
    static void Theirs(Game game, string name, params (Color Color, int Count)[] mana)
    {
        var card = Put(game, Cards.Named(name), P1, Zone.Hand);
        foreach (var (color, count) in mana)
            game.Emit(new ManaAdded(P1, color, count));
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == card), P1);
    }

    [Fact]
    public void Secret_arcade_makes_enchantments_of_permanents()
    {
        var game = Start();
        var (mine, land, theirs) = (Put(game, Bear, P0), Put(game, Cards.Basic("Forest"), P0), Put(game, Bear, P1));
        Assert.False(Is(game, mine, "Enchantment"));
        // Cast as its first door, which that unlocks.
        var room = Put(game, Cards.Named("Secret Arcade // Dusty Parlor"), P0, Zone.Hand);
        Mana(game, (Color.White, 5));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == room && x.Alternative == -1), P0);
        Settle(game);
        Assert.Equal(["Secret Arcade"], Game.UnlockedDoorNames(game.State.Object(room)));
        Assert.Equal((true, true, false, false), (Is(game, mine, "Enchantment"), Is(game, mine, "Creature"), Is(game, land, "Enchantment"), Is(game, theirs, "Enchantment")));
    }

    [Fact]
    public void Dune_chanter_makes_deserts_in_every_zone()
    {
        var game = Start();
        Put(game, Cards.Named("Dune Chanter"), P0);
        var (land, buried, theirs) = (Put(game, Cards.Basic("Forest"), P0), Put(game, Cards.Basic("Forest"), P0, Zone.Graveyard), Put(game, Cards.Basic("Forest"), P1));
        Assert.Equal((true, true, true, false), (Is(game, land, "Desert"), Is(game, land, "Forest"), Is(game, buried, "Desert"), Is(game, theirs, "Desert")));
    }

    [Fact]
    public void Druidic_ritual_returns_a_creature_and_a_land()
    {
        var game = Start();
        var cards = Deck(game, P0, "Hill Giant", "Forest", "Sol Ring");
        Spell(game, "Druidic Ritual", (Color.Green, 3));
        Assert.Equal((Zone.Hand, Zone.Hand, Zone.Graveyard), (In(game, cards[0]), In(game, cards[1]), In(game, cards[2])));
    }

    [Fact]
    public void Fevered_suspicion_casts_their_first_nonland()
    {
        var game = Start();
        var cards = Deck(game, P1, "Forest", "Hill Giant", "Sol Ring");
        Spell(game, "Fevered Suspicion", (Color.Black, 4), (Color.Red, 4));
        Assert.Equal((Zone.Exile, Zone.Battlefield, Zone.Library), (In(game, cards[0]), In(game, cards[1]), In(game, cards[2])));
        Assert.Equal(P0, game.State.Object(cards[1]).Controller);
    }

    [Theory]
    [InlineData(3, 1, 2)]
    [InlineData(1, 3, 0)]
    public void Spiteful_repossession_counts_the_difference(int theirs, int mine, int expected)
    {
        var game = Start();
        for (var i = 0; i < theirs; i++)
            Put(game, Cards.Basic("Forest"), P1);
        for (var i = 0; i < mine; i++)
            Put(game, Cards.Basic("Forest"), P0);
        Spell(game, "Spiteful Repossession", (Color.Red, 5));
        Assert.Equal((20 - expected, expected), (game.P1().Life, Tokens(game, 0).Count(x => x.Card.Name.Contains("Treasure"))));
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(9, false)]
    public void Aether_spike_taxes_by_the_energy_paid(int spare, bool countered)
    {
        var game = Start();
        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        To(game, Step.Main1, P1);
        Theirs(game, "Hill Giant", (Color.Red, 4 + spare));
        var giant = game.State.Stack[^1].Spell.Value;
        var spike = Put(game, Cards.Named("Aether Spike"), P0, Zone.Hand);
        Mana(game, (Color.Blue, 3));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spike), P0);
        Settle(game);
        Assert.Equal(countered ? Zone.Graveyard : Zone.Battlefield, In(game, giant));
        Assert.Equal(0, game.P0().Energy);
    }

    [Fact]
    public void Wrath_of_the_skies_destroys_up_to_what_was_paid()
    {
        var game = Start();
        var (ring, bear, giant) = (Put(game, Cards.Named("Sol Ring"), P1), Put(game, Bear, P1), Put(game, Cards.Named("Hill Giant"), P1));
        var land = Put(game, Cards.Basic("Forest"), P1);
        // X is 2.
        Spell(game, "Wrath of the Skies", (Color.White, 4));
        Assert.Equal((Zone.Graveyard, Zone.Graveyard, Zone.Battlefield, Zone.Battlefield), (In(game, ring), In(game, bear), In(game, giant), In(game, land)));
    }

    [Fact]
    public void Silkguard_shields_the_modified()
    {
        var game = Start();
        var (blade, plain, grown) = (Put(game, Cards.Named("Bonesplitter"), P0), Put(game, Creature("Plain", 1, 1), P0), Put(game, Creature("Grown", 1, 1), P0));
        game.Emit(new CountersChanged(grown, "+1/+1", 1));
        // X is 0: nothing gets a counter.
        Spell(game, "Silkguard", (Color.Green, 1));
        Assert.Equal((true, false, true), (Traits(game, blade).HasKeyword("Hexproof"), Traits(game, plain).HasKeyword("Hexproof"), Traits(game, grown).HasKeyword("Hexproof")));
    }

    [Fact]
    public void Sword_of_hearth_and_home_brings_both()
    {
        var game = Start();
        var bear = Put(game, Bear, P0);
        game.Emit(new Attached(Put(game, Cards.Named("Sword of Hearth and Home"), P0), bear));
        var land = Deck(game, P0, "Forest")[0];
        var before = game.State.Object(bear).ZoneChangeCount;
        game.DealDamage(bear, TargetRef.Of(P1), 2, true);
        Settle(game);
        Assert.Equal((Zone.Battlefield, Zone.Battlefield, false), (In(game, bear), In(game, land), game.State.Object(land).Tapped));
        Assert.True(game.State.Object(bear).ZoneChangeCount > before);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Xiras_egg_hatches_while_it_is_there(bool keeps)
    {
        var game = Start();
        var bear = Put(game, Bear, P0);
        var marked = Put(game, Creature("Marked", 1, 1), P0);
        game.Emit(new CountersChanged(marked, "egg", 1));
        Attack(game, "Xira, the Golden Sting");
        // Only a creature without one is a target.
        Assert.Equal(1, Counters(game, marked, "egg"));
        Assert.Equal(1, Counters(game, bear, "egg"));
        if (!keeps)
            game.Emit(new CountersChanged(bear, "egg", -1));
        // Turns later still.
        game.Emit(new TemporaryEffectsExpired(game.State.Turn));
        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        var hand = game.P0().Hand.Count;
        game.MoveToZone(bear, Zone.Graveyard, P0);
        Settle(game);
        Assert.Equal((keeps ? 1 : 0, keeps ? 1 : 0), (Tokens(game, 0).Count, game.P0().Hand.Count - hand));
    }

    [Fact]
    public void Clavileno_turns_a_vampire_into_a_demon()
    {
        var game = Start();
        Put(game, Cards.Named("Clavileño, First of the Blessed"), P0);
        var vampire = Put(game, Creature("Thirsty", 2, 2, "Vampire"), P0);
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        Attack(game, vampire);
        Assert.Equal((true, true), (Is(game, vampire, "Demon"), Is(game, vampire, "Vampire")));
        var hand = game.P0().Hand.Count;
        game.MoveToZone(vampire, Zone.Graveyard, P0);
        Settle(game);
        var token = Assert.Single(Tokens(game, 0));
        Assert.Equal((hand + 1, true, 4, true), (game.P0().Hand.Count, token.Tapped, Characteristics.Of(game.State, token).Power, Characteristics.Of(game.State, token).HasKeyword("Flying")));
    }

    [Fact]
    public void Katara_and_toph_count_the_first_tap_of_your_turn()
    {
        var game = Start();
        Put(game, Cards.Named("Tale of Katara and Toph"), P0);
        var bear = Put(game, Bear, P0);
        void Tap()
        {
            game.Emit(new Tapped(bear));
            Settle(game);
            game.Emit(new Untapped(bear));
        }
        Tap();
        Tap();
        Assert.Equal(1, Counters(game, bear));
        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        Tap();
        Assert.Equal(1, Counters(game, bear));
        game.Emit(new TurnBegan(game.State.Turn + 1, P0));
        Tap();
        Assert.Equal(2, Counters(game, bear));
    }

    [Fact]
    public void Rose_rooms_third_guest_costs_mana()
    {
        var game = Start();
        Put(game, Cards.Named("Rose Room Treasurer"), P0);
        for (var i = 0; i < 2; i++)
        {
            Put(game, Bear, P0);
            Settle(game);
        }
        Assert.Equal(2, Tokens(game, 0).Count);
        Mana(game, (Color.Red, 3));
        Put(game, Bear, P0);
        Settle(game);
        Assert.DoesNotContain(Tokens(game, 0).Skip(2), x => x.Card.Name.Contains("Treasure"));
        Assert.True(game.P0().Life + game.P1().Life < 40 || game.State.Battlefield.Any(x => x.Damage > 0) || game.P0().Graveyard.Count > 0);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Springheart_copies_what_it_is_on(bool attached, bool pays)
    {
        var game = Start();
        var bear = Put(game, Bear, P0);
        var nantuko = Put(game, Cards.Named("Springheart Nantuko"), P0);
        if (attached)
        {
            // (Bestowed: as a creature it couldn't stay on the bear, 704.5p.)
            game.Emit(new CastOptionsChosen(nantuko, ["Bestowed"]));
            game.Emit(new Attached(nantuko, bear));
        }
        Mana(game, (Color.Green, pays ? 2 : 0));
        Put(game, Cards.Basic("Forest"), P0);
        Settle(game);
        var token = Assert.Single(Tokens(game, 0));
        Assert.Equal(attached && pays ? "Test Bear" : "Insect", token.Card.Name);
    }

    [Fact]
    public void Call_to_the_void_destroys_each_choice()
    {
        var game = Start();
        var (mine, theirs, spared) = (Put(game, Bear, P0), Put(game, Bear, P1), Put(game, Cards.Named("Sol Ring"), P1));
        Spell(game, "Call to the Void", (Color.Black, 5));
        Assert.Equal((Zone.Graveyard, Zone.Graveyard, Zone.Battlefield), (In(game, mine), In(game, theirs), In(game, spared)));
    }
}
