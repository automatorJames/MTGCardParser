using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Coverage unit 26: what attacks bring along, what is gained and lost by the end step, and a guess.</summary>
public sealed class CoverageUnitTwentySixTests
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

    [Fact]
    public void Betor_counts_what_was_gained_and_lost()
    {
        var game = Start();
        Put(game, Cards.Named("Betor, Ancestor's Voice"), P0);
        var bear = Put(game, Bear, P0);
        var (small, giant) = (Put(game, Creature("Small", 1, 1), P0, Zone.Graveyard), Put(game, Cards.Named("Hill Giant"), P0, Zone.Graveyard));
        game.ChangeLife(P0, 3, "gain");
        game.ChangeLife(P0, -2, "lose");
        Begin(game, Step.End);
        Assert.Equal((3, Zone.Battlefield, Zone.Graveyard), (Counters(game, bear), In(game, small), In(game, giant)));
    }

    [Theory]
    [InlineData("Sol Ring", true)]
    [InlineData("Hill Giant", false)]
    [InlineData("Pacifism", false)]
    public void Excava_brings_back_small_things_as_spirits(string name, bool returns)
    {
        var game = Start();
        var card = Put(game, Cards.Named(name), P0, Zone.Graveyard);
        Attack(game, "Excava, the Risen Past");
        Assert.Equal(returns ? Zone.Battlefield : Zone.Graveyard, In(game, card));
        if (!returns)
            return;
        var traits = Traits(game, card);
        Assert.Equal((1, 1, true, true, true, true), (traits.Power, traits.Toughness, traits.IsCreature, traits.Types.Contains("Artifact"), traits.Subtypes.Contains("Spirit"), traits.HasKeyword("Flying")));
        Assert.Equal(1, Counters(game, card, "finality"));
    }

    [Fact]
    public void Descendants_fury_trades_a_bear_for_the_next()
    {
        var game = Start();
        Put(game, Cards.Named("Descendants' Fury"), P0);
        var bear = Put(game, Bear, P0);
        var (giant, next) = (Put(game, Cards.Named("Hill Giant"), P0, Zone.Library), Put(game, Bear, P0, Zone.Library));
        OnTop(game, P0, giant, next);
        game.DealDamage(bear, TargetRef.Of(P1), 2, true);
        Settle(game);
        Assert.Equal((Zone.Graveyard, Zone.Library, Zone.Battlefield), (In(game, bear), In(game, giant), In(game, next)));
        Assert.DoesNotContain(game.Log.OfType<ZoneMoved>(), x => x.Object == giant && x.To == Zone.Battlefield);
        Assert.Equal(giant, game.P0().Library[^1]);
    }

    [Fact]
    public void Heirloom_blade_takes_only_the_card_it_stops_at()
    {
        var game = Start();
        var bear = Put(game, Bear, P0);
        game.Emit(new Attached(Put(game, Cards.Named("Heirloom Blade"), P0), bear));
        var (giant, next) = (Put(game, Cards.Named("Hill Giant"), P0, Zone.Library), Put(game, Bear, P0, Zone.Library));
        OnTop(game, P0, giant, next);
        var before = game.Log.Count;
        game.MoveToZone(bear, Zone.Graveyard, P0);
        Settle(game);
        Assert.Equal((Zone.Library, Zone.Hand, giant), (In(game, giant), In(game, next), game.P0().Library[^1]));
        Assert.DoesNotContain(game.Log.Skip(before).OfType<ZoneMoved>(), x => x.Object == giant && x.To == Zone.Hand);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void The_masters_choice_is_the_opponents(int option)
    {
        var game = Start(second: new Eager(option: option));
        Put(game, Cards.Named("The Master, Gallifrey's End"), P0);
        var myr = Put(game, Cards.Named("Ornithopter"), P0);
        var bear = Put(game, Bear, P0);
        game.MoveToZone(bear, Zone.Graveyard, P0);
        Settle(game);
        Assert.Equal((Zone.Graveyard, 20), (In(game, bear), game.P1().Life));
        game.MoveToZone(myr, Zone.Graveyard, P0);
        Settle(game);
        Assert.Equal((Zone.Exile, option == 0 ? 16 : 20, option), (In(game, myr), game.P1().Life, Tokens(game, 0).Count(x => x.Card.Name == "Ornithopter")));
    }

    [Fact]
    public void Radagast_finds_a_kind_you_lack()
    {
        var game = Start();
        Put(game, Cards.Named("Radagast the Brown"), P0);
        var held = Put(game, Bear, P0);
        Settle(game);
        var (bear, giant, deep) = (Put(game, Bear, P0, Zone.Library), Put(game, Cards.Named("Hill Giant"), P0, Zone.Library), Put(game, Cards.Named("Serra Angel"), P0, Zone.Library));
        OnTop(game, P0, bear, giant, deep);
        // A mana value of 2: the bear and the giant are seen, and the bear is of a kind already there.
        Put(game, Bear, P0);
        Settle(game);
        Assert.Equal((Zone.Library, Zone.Hand, Zone.Library), (In(game, bear), In(game, giant), In(game, deep)));
        Assert.Equal((deep, bear), (game.P0().Library[0], game.P0().Library[^1]));
    }

    [Fact]
    public void Shagrat_amasses_for_the_equipment_on_it()
    {
        var game = Start();
        var bone = Put(game, Cards.Named("Bonesplitter"), P0);
        var shagrat = Attack(game, "Shagrat, Loot Bearer");
        Assert.Equal(shagrat, game.State.Object(bone).AttachedTo);
        var army = Assert.Single(Tokens(game, 0));
        Assert.Equal((1, true, true), (army.CountersOf("+1/+1"), Characteristics.Of(game.State, army).Subtypes.Contains("Orc"), Characteristics.Of(game.State, army).Subtypes.Contains("Army")));
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void Seventh_doctor_casts_on_a_wrong_guess(bool guess, bool casts)
    {
        var game = Start(second: new Eager(yes: guess));
        foreach (var held in game.P0().Hand)
            game.MoveToZone(held, Zone.Library, P0);
        Put(game, Cards.Named("Sol Ring"), P0);
        Put(game, Cards.Named("Sol Ring"), P0);
        // A mana value of 2, not greater than two artifacts: "yes" is wrong.
        var bear = Put(game, Bear, P0, Zone.Hand);
        Attack(game, "The Seventh Doctor");
        Assert.Equal((casts ? Zone.Battlefield : Zone.Hand, casts ? 0 : 1), (In(game, bear), Tokens(game, 0).Count(x => x.Card.Name.Contains("Clue"))));
    }

    [Fact]
    public void Altair_remembers_every_creature_in_exile()
    {
        var game = Start();
        var assassin = Put(game, Creature("Assassin", 2, 1, "Assassin"), P0, Zone.Graveyard);
        var before = Put(game, Creature("Before", 1, 1), P0, Zone.Exile);
        game.Emit(new CountersChanged(before, "memory", 1));
        Put(game, Creature("Plain", 1, 1), P0, Zone.Exile);
        Attack(game, "Altaïr Ibn-La'Ahad");
        Assert.Equal((Zone.Exile, 1), (In(game, assassin), Counters(game, assassin, "memory")));
        Assert.Equal(["Assassin", "Before"], Tokens(game, 0).Select(x => x.Card.Name).Order());
        Assert.All(Tokens(game, 0), x => Assert.True(x.Tapped && x.Attacking));
        Begin(game, Step.EndCombat);
        Assert.Empty(Tokens(game, 0));
    }

    [Theory]
    [InlineData("Sol Ring", true)]
    [InlineData("Hill Giant", false)]
    public void Rashmi_casts_what_costs_less_than_your_artifacts(string name, bool now)
    {
        var game = Start();
        Put(game, Cards.Named("Rashmi and Ragavan"), P0);
        Put(game, Cards.Named("Ornithopter"), P0);
        var card = Put(game, Cards.Named(name), P1, Zone.Library);
        OnTop(game, P1, card);
        Spell(game, "Lightning Bolt", (Color.Red, 1));
        // The ornithopter and the treasure: less than two.
        Assert.Contains(game.BattlefieldOf(0), x => x.IsToken && x.Card.Name.Contains("Treasure"));
        Assert.Equal(now ? Zone.Battlefield : Zone.Exile, In(game, card));
        if (now)
        {
            Assert.Equal(P0, game.State.Object(card).Controller);
            return;
        }
        Mana(game, (Color.Red, 4));
        game.Emit(new PriorityGiven(P0));
        Assert.Contains(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == card);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Hans_brings_a_creature_or_draws_the_card(bool creature)
    {
        var game = Start();
        var card = Put(game, creature ? Creature("Wall", 0, 7) : Cards.Named("Lightning Bolt"), P0, Zone.Library);
        OnTop(game, P0, card);
        var hans = Attack(game, "Hans Eriksson");
        if (!creature)
        {
            Assert.Equal(Zone.Hand, In(game, card));
            return;
        }
        var wall = game.State.Object(card);
        Assert.Equal((Zone.Battlefield, true, true), (wall.Zone, wall.Tapped, wall.Attacking));
        // They fought: Hans's power is on the wall.
        Assert.Equal(Traits(game, hans).Power, wall.Damage);
    }

    [Fact]
    public void Kathril_gives_each_keyword_in_the_graveyard_once()
    {
        var game = Start();
        // Flying and vigilance.
        Put(game, Cards.Named("Serra Angel"), P0, Zone.Graveyard);
        Put(game, Cards.Named("Serra Angel"), P0, Zone.Graveyard);
        Put(game, Cards.Named("Hill Giant"), P0, Zone.Graveyard);
        var kathril = Enter(game, "Kathril, Aspect Warper");
        Assert.Equal((1, 1, 0, 2), (Counters(game, kathril, "flying"), Counters(game, kathril, "vigilance"), Counters(game, kathril, "trample"), Counters(game, kathril)));
        Assert.True(Traits(game, kathril).HasKeyword("Flying"));
    }

    [Fact]
    public void Dack_hands_over_the_first_creature()
    {
        var game = Start();
        var (land, giant, bear) = (Put(game, Cards.Basic("Forest"), P0, Zone.Library), Put(game, Cards.Named("Hill Giant"), P0, Zone.Library), Put(game, Bear, P0, Zone.Library));
        OnTop(game, P0, land, giant, bear);
        Enter(game, "Dack Fayden, Helping Hand");
        Assert.Equal((Zone.Battlefield, P1, P0), (In(game, giant), game.State.Object(giant).Controller, game.State.Object(giant).Owner));
        Assert.Equal((Zone.Library, Zone.Library), (In(game, land), In(game, bear)));
        // Goaded by player zero, it can't attack them.
        Assert.True(Traits(game, giant).Cant("Goaded"));
    }
}
