using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Coverage unit 21: dice with something added, tales counted in two zones, and what fights what.</summary>
public sealed class CoverageUnitTwentyOneTests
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

    /// <summary>Three cards of player zero's that are an instant or have an adventure, and two that don't count.</summary>
    static void Tales(Game game)
    {
        Put(game, Bolt, P0, Zone.Graveyard);
        Put(game, Bolt, P0, Zone.Exile);
        Put(game, Cards.Named("Bonecrusher Giant // Stomp"), P0, Zone.Exile);
        Put(game, Bear, P0, Zone.Graveyard);
        Put(game, Bolt, P1, Zone.Graveyard);
    }

    static ObjectId Cheapest(Game game, int alternative, ObjectId card)
    {
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card && x.Alternative == alternative), P0);
        Settle(game);
        return card;
    }

    [Fact]
    public void Portent_adds_the_hand_to_the_die()
    {
        var game = Start();
        EmptyHand(game, P0);
        for (var n = 0; n < 14; n++)
            Put(game, Bear, P0, Zone.Hand);
        Spell(game, "Diviner's Portent", (Color.Blue, 5));
        // The spell has left the hand: fourteen and the die, x being two.
        Assert.Equal(16, game.P0().Hand.Count);
        Assert.InRange(game.LastDieRoll, 15, 34);
    }

    [Fact]
    public void Redirection_adds_the_spells_mana_value()
    {
        var game = Start(second: new PassiveAgent());
        var big = Put(game, Rock("Colossus", 14, "Artifact"), P1, Zone.Hand);
        game.Emit(new ManaAdded(P1, Color.White, 14));
        game.Emit(new TurnBegan(2, P1));
        game.Emit(new StepBegan(Step.Main1, P1));
        game.Emit(new ManaAdded(P1, Color.White, 14));
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == big), P1);
        var redirect = Put(game, Cards.Named("Gale's Redirection"), P0, Zone.Hand);
        Mana(game, (Color.Blue, 5));
        Cast(game, redirect);
        Assert.Equal(Zone.Exile, In(game, big));
        Assert.InRange(game.LastDieRoll, 15, 34);
        // Fifteen or more: free, on a later turn too.
        game.Emit(new TurnBegan(3, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        Cast(game, big);
        Assert.Equal((Zone.Battlefield, P0), (In(game, big), game.State.Object(big).Controller));
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    public void Scourge_returns_for_two_creatures(int fodder, bool castable)
    {
        var game = Start();
        var scourge = Put(game, Cards.Named("Scourge of Nel Toth"), P0, Zone.Graveyard);
        for (var n = 0; n < fodder; n++)
            Put(game, Bear, P0);
        Mana(game, (Color.Black, 2));
        game.Emit(new PriorityGiven(P0));
        Assert.Equal(castable, game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == scourge));
        if (!castable)
            return;
        Cast(game, scourge);
        Assert.Equal((Zone.Battlefield, 1), (In(game, scourge), game.BattlefieldOf(0).Count(x => x.Card.IsCreature)));
    }

    [Fact]
    public void Isengard_triples_what_an_opponent_takes()
    {
        var game = Start();
        var mine = Put(game, Creature("Mine", 1, 9), P0);
        var theirs = Put(game, Creature("Theirs", 1, 9), P1);
        Spell(game, "Isengard Unleashed", (Color.Red, 6));
        Hit(game, mine, P1, 2);
        Hit(game, mine, P0, 2);
        Hit(game, theirs, P1, 1);
        game.DealDamage(mine, TargetRef.Of(theirs), 1, false);
        game.DealDamage(theirs, TargetRef.Of(mine), 1, false);
        Assert.Equal((13, 18), (game.P1().Life, game.P0().Life));
        Assert.Equal((3, 1), (game.State.Object(theirs).Damage, game.State.Object(mine).Damage));
    }

    [Fact]
    public void Bane_costs_less_for_each_tale()
    {
        var game = Start();
        var bane = Put(game, Cards.Named("Sailors' Bane"), P0, Zone.Hand);
        Assert.Equal(9, Cost(game, bane));
        Tales(game);
        Assert.Equal(6, Cost(game, bane));
    }

    [Fact]
    public void Inspiration_sets_the_size_to_the_tales()
    {
        var game = Start();
        var bear = Put(game, Bear, P0);
        var theirs = Put(game, Bear, P1);
        Tales(game);
        Spell(game, "Candlekeep Inspiration", (Color.Blue, 5));
        // The spell itself is still on the stack as it resolves.
        Assert.Equal((3, 2), (Power(game, bear), Power(game, theirs)));
    }

    [Fact]
    public void Waltz_returns_two_and_buries_one()
    {
        var game = Start();
        var cards = Enumerable.Range(0, 3).Select(n => Put(game, Creature($"Dancer {n}", 2, 2), P0, Zone.Graveyard)).ToList();
        Spell(game, "Sinister Waltz", (Color.Black, 4), (Color.Red, 1));
        Assert.Equal((2, 1), (cards.Count(x => In(game, x) == Zone.Battlefield), cards.Count(x => In(game, x) == Zone.Library)));
        Assert.Equal(Zone.Library, In(game, game.P0().Library[^1]));
        Assert.Contains(game.P0().Library[^1], cards);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Espers_make_an_artifact_of_one_they_had(bool any)
    {
        var game = Start();
        var old = Put(game, Cards.Named("Hill Giant"), P1, Zone.Exile);
        if (any)
            Put(game, Cards.Named("Serra Angel"), P1, Zone.Graveyard);
        Put(game, Bolt, P1, Zone.Graveyard);
        Spell(game, "Espers to Magicite", (Color.Black, 4));
        Assert.Empty(game.P1().Graveyard);
        var tokens = game.BattlefieldOf(0).Where(x => x.IsToken).ToList();
        Assert.Equal(any ? ["Serra Angel"] : [], tokens.Select(x => x.Card.Name));
        if (any)
            Assert.Equal(["Artifact"], Now(game, tokens[0].Id).Types);
    }

    [Fact]
    public void Blink_shuffles_one_away_for_a_clue()
    {
        var game = Start();
        var giant = Put(game, Cards.Named("Hill Giant"), P1);
        var saga = Put(game, Cards.Named("Blink"), P0);
        Settle(game);
        Assert.Equal(Zone.Library, In(game, giant));
        Assert.Contains(game.BattlefieldOf(1), x => x.IsToken && x.Card.Subtypes.Contains("Clue"));
        game.Emit(new CountersChanged(saga, "lore", 1));
        Settle(game);
        var angel = game.BattlefieldOf(0).Single(x => x.IsToken).Id;
        Assert.True(Has(game, angel, "FirstStrike") && Has(game, angel, "Vigilance"));
        Assert.Contains("Creature", Now(game, angel).Types);
        game.Emit(new TurnBegan(2, P1));
        game.Emit(new StepBegan(Step.Main1, P1));
        var bear = Put(game, Bear, P1, Zone.Hand);
        game.Emit(new ManaAdded(P1, Color.Green, 2));
        Cast(game, bear, P1);
        Assert.Equal(["Artifact"], Now(game, angel).Types);
    }

    [Fact]
    public void Oversimplify_gives_each_their_own_total()
    {
        var game = Start();
        Put(game, Creature("One", 3, 3), P0);
        Put(game, Creature("Two", 2, 2), P0);
        Put(game, Creature("Three", 4, 4), P1);
        Spell(game, "Oversimplify", (Color.Green, 4), (Color.Blue, 1));
        Assert.Equal((5, 4), (Power(game, game.BattlefieldOf(0).Single(x => x.Card.IsCreature).Id), Power(game, game.BattlefieldOf(1).Single(x => x.Card.IsCreature).Id)));
    }

    [Fact]
    public void Predation_fights_each_of_them_once()
    {
        var game = Start();
        var small = Put(game, Creature("Small", 1, 1), P1);
        var wall = Put(game, Creature("Wall", 0, 9), P1);
        var huge = Put(game, Creature("Huge", 9, 9), P1);
        Spell(game, "Ezuri's Predation", (Color.Green, 8));
        Assert.Equal(Zone.Graveyard, In(game, small));
        Assert.Equal((4, 4), (game.State.Object(wall).Damage, game.State.Object(huge).Damage));
        var beasts = game.BattlefieldOf(0).Where(x => x.IsToken).Select(x => x.Damage).Order().ToList();
        Assert.Equal([0, 1], beasts);
    }

    [Fact]
    public void Korvold_counts_the_types_you_sacrificed()
    {
        var game = Start();
        var korvold = Put(game, Cards.Named("Korvold, Gleeful Glutton"), P0, Zone.Hand);
        Assert.Equal(8, Cost(game, korvold));
        game.Sacrifice(P0, Put(game, Rock("Golem", 1, "Artifact", "Creature"), P0));
        game.Sacrifice(P0, Put(game, Bear, P0));
        Assert.Equal(6, Cost(game, korvold));
    }

    [Fact]
    public void Death_by_dragons_spares_the_target()
    {
        var game = Start(new Eager(face: true));
        Spell(game, "Death by Dragons", (Color.Red, 6));
        Assert.Equal((1, 0), (game.BattlefieldOf(0).Count(x => x.IsToken), game.BattlefieldOf(1).Count(x => x.IsToken)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Protege_copies_only_what_entered_this_turn(bool fresh)
    {
        var game = Start();
        Put(game, Cards.Named("Serra Angel"), P1);
        if (!fresh)
            game.Emit(new TurnBegan(3, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        var protege = Enter(game, "Sakashima's Protege");
        Assert.Equal(fresh ? "Serra Angel" : "Sakashima's Protege", game.State.Object(protege).Card.Name);
    }

    [Fact]
    public void Emerald_druid_finds_two_lands_whatever_the_die()
    {
        var seen = new HashSet<int>();
        for (var turn = 0; turn < 12; turn++)
        {
            var game = Start();
            for (var n = 0; n < turn; n++)
                game.Rng.Next(1, 21);
            var hand = game.P0().Hand.Count;
            Enter(game, "Druid of the Emerald Grove");
            var lands = game.BattlefieldOf(0).Count(x => x.Card.IsLand);
            var gained = game.P0().Hand.Count - hand;
            Assert.Equal(game.LastDieRoll <= 9 ? (0, 2) : game.LastDieRoll <= 19 ? (1, 1) : (2, 0), (lands, gained));
            seen.Add(lands);
        }
        Assert.Contains(0, seen);
        Assert.Contains(1, seen);
    }

    [Theory]
    [InlineData("Goblin", true)]
    [InlineData("Bear", false)]
    public void Sting_strikes_first_at_goblins(string kind, bool first)
    {
        var game = Start();
        var bearer = Put(game, Bear, P0);
        var sting = Put(game, Cards.Named("Sting, the Glinting Dagger"), P0);
        game.Emit(new Attached(sting, bearer));
        var blocker = Put(game, Creature("Blocker", 1, 1, kind), P1);
        Assert.False(Has(game, bearer, "FirstStrike"));
        Attack(game, bearer);
        game.Emit(new BlockersDeclared(P1, [(blocker, bearer)]));
        Assert.Equal(first, Has(game, bearer, "FirstStrike"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Verdant_command_counters_only_loyalty_abilities(bool loyalty)
    {
        var game = Start();
        var source = Put(game, Cards.Named(loyalty ? "Ajani, Caller of the Pride" : "Prodigal Sorcerer"), P1);
        if (loyalty)
            game.Emit(new CountersChanged(source, "loyalty", 4));
        var verdant = Put(game, Cards.Named("Verdant Command"), P0, Zone.Hand);
        game.Emit(new TurnBegan(2, P1));
        game.Emit(new SummoningSicknessCleared(P1));
        game.Emit(new StepBegan(Step.Main1, P1));
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<ActivateAbility>().First(x => x.Source == source), P1);
        var slot = Assert.Single(game.State.Stack);
        var counter = Cards.Named("Verdant Command").Abilities;
        var filter = new ObjectFilter(Kinds: [new Term("LoyaltyAbility", "StackAbilityKind")]);
        Assert.Equal(loyalty ? 1 : 0, game.StackAbilities(filter, EffectContext.Snapshot(game.State, P0, verdant)).Count());
    }

    [Fact]
    public void Favor_of_the_mighty_is_quick_on_a_full_board()
    {
        var game = Start();
        Put(game, Cards.Named("Favor of the Mighty"), P0);
        for (var n = 0; n < 15; n++)
            Put(game, Creature($"Small {n}", 2, 2), n % 2 == 0 ? P0 : P1);
        var giant = Put(game, Cards.Named("Hill Giant"), P1);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var guarded = game.State.Battlefield.Where(x => Characteristics.Of(game.State, x).Keywords.Any(k => k.StartsWith("Protection"))).Select(x => x.Id).ToList();
        Assert.Equal([giant], guarded);
        Assert.True(clock.ElapsedMilliseconds < 2_000, $"{clock.ElapsedMilliseconds} ms");
    }
}
