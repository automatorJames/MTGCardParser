using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Coverage unit 25: piles, what convoked a spell, and a ring for each of two players.</summary>
public sealed class CoverageUnitTwentyFiveTests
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

    /// <summary>Player one's turn, its main phase, with the card cast from its hand.</summary>
    static ObjectId TheirSpell(Game game, string name, params (Color Color, int Count)[] mana)
    {
        var card = Put(game, Cards.Named(name), P1, Zone.Hand);
        foreach (var (color, count) in mana)
            game.Emit(new ManaAdded(P1, color, count));
        game.Emit(new TurnBegan(2, P1));
        game.Emit(new StepBegan(Step.Main1, P1));
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == card), P1);
        Settle(game);
        return card;
    }

    static void Kill(Game game, ObjectId id)
    {
        game.MoveToZone(id, Zone.Graveyard, game.State.Object(id).Owner);
        Settle(game);
    }

    [Fact]
    public void An_example_is_made_of_one_pile()
    {
        var game = Start();
        var theirs = Enumerable.Range(0, 4).Select(n => Put(game, Creature($"Theirs {n}", 2, 2), P1)).ToList();
        var mine = Put(game, Bear, P0);
        Spell(game, "Make an Example", (Color.Black, 4));
        // The stand-in player puts all it may in the first pile, and that is the pile chosen.
        Assert.Equal(Zone.Battlefield, In(game, mine));
        Assert.All(theirs, x => Assert.Equal(Zone.Graveyard, In(game, x)));
    }

    [Fact]
    public void Lethal_scheme_connives_only_what_convoked_it()
    {
        var game = Start();
        var victim = Put(game, Bear, P1);
        var helper = Put(game, Cards.Vanilla("Helper", "{B}", 1, 1), P0);
        var idle = Put(game, Cards.Vanilla("Idle", "{B}", 1, 1), P0);
        game.Emit(new Tapped(idle));
        // One short of its four, so that one creature must help.
        Spell(game, "Lethal Scheme", (Color.Black, 3));
        Assert.Equal(Zone.Graveyard, In(game, victim));
        Assert.True(game.State.Object(helper).Tapped);
        Assert.Single(game.Log.OfType<Discarded>());
        Assert.Equal(0, Counters(game, idle));
    }

    [Theory]
    [InlineData(4)]
    [InlineData(3)]
    public void Shifting_woodland_needs_four_types(int types)
    {
        var game = Start();
        var names = new[] { "Hill Giant", "Lightning Bolt", "Sol Ring", "Forest" };
        foreach (var name in names.Take(types))
            Put(game, name == "Forest" ? Cards.Basic(name) : Cards.Named(name), P0, Zone.Graveyard);
        var woodland = Put(game, Cards.Named("Shifting Woodland"), P0);
        game.Emit(new Untapped(woodland));
        Mana(game, (Color.Green, 4));
        game.Emit(new PriorityGiven(P0));
        var ability = game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == woodland).ToList();
        if (types < 4)
        {
            Assert.DoesNotContain(ability, x => x.Index > 0);
            return;
        }
        Activate(game, woodland);
        Assert.NotEqual("Shifting Woodland", game.State.Object(woodland).Card.Name);
        game.Emit(new TemporaryEffectsExpired(game.State.Turn));
        Settle(game);
        Assert.Equal("Shifting Woodland", game.State.Object(woodland).Card.Name);
    }

    [Fact]
    public void Rikku_keeps_their_blockers_off_what_got_a_counter()
    {
        var game = Start();
        Put(game, Cards.Named("Rikku, Resourceful Guardian"), P0);
        var (grown, plain, wall) = (Put(game, Bear, P0), Put(game, Bear, P0), Put(game, Bear, P1));
        game.Emit(new CountersChanged(grown, "+1/+1", 1, P0));
        Settle(game);
        Assert.False(CanBlock(game, grown, by: wall));
        Assert.True(CanBlock(game, plain, by: wall));
        Assert.True(CanBlock(game, grown, by: plain));
    }

    [Fact]
    public void Heirloom_blade_finds_the_next_of_its_kind()
    {
        var game = Start();
        var bear = Put(game, Bear, P0);
        var blade = Put(game, Cards.Named("Heirloom Blade"), P0);
        game.Emit(new Attached(blade, bear));
        var giant = Put(game, Cards.Named("Hill Giant"), P0, Zone.Library);
        var other = Put(game, Bear, P0, Zone.Library);
        game.Emit(new LibraryShuffled(P0, game.P0().Library.Remove(giant).Remove(other).Insert(0, other).Insert(0, giant)));
        Kill(game, bear);
        Assert.Equal((Zone.Library, Zone.Hand), (In(game, giant), In(game, other)));
        Assert.Equal(giant, game.P0().Library[^1]);
    }

    [Fact]
    public void Sword_of_hours_doubles_on_a_high_roll()
    {
        List<(int Roll, int Counters)> seen = [];
        for (var n = 0; n < 12; n++)
        {
            var game = Game.Start([Cards.DeckOf("A", (Cards.Basic("Forest"), 40)), Cards.DeckOf("B", (Cards.Basic("Plains"), 40))], [new Eager(), new Eager()], seed: n + 1, handSize: 0, shuffle: false);
            var bear = Put(game, Bear, P0);
            var sword = Put(game, Cards.Named("Sword of Hours"), P0);
            game.Emit(new Attached(sword, bear));
            game.Emit(new CountersChanged(bear, "+1/+1", 3));
            game.DealDamage(bear, TargetRef.Of(P1), 5, true);
            Settle(game);
            seen.Add((game.LastDieRoll, Counters(game, bear)));
        }
        Assert.All(seen, x => Assert.Equal(x.Roll > 5 ? 6 : 3, x.Counters));
        Assert.Equal(2, seen.Select(x => x.Counters).Distinct().Count());
    }

    [Fact]
    public void Nyssa_taps_and_draws_for_the_artifacts()
    {
        var game = Start();
        var nyssa = Put(game, Cards.Named("Nyssa of Traken"), P0);
        for (var n = 0; n < 2; n++)
            Put(game, Cards.Named("Sol Ring"), P0);
        var theirs = Enumerable.Range(0, 3).Select(n => Put(game, Creature($"Theirs {n}", 2, 2), P1)).ToList();
        var hand = game.P0().Hand.Count;
        game.Emit(new AttackersDeclared(P0, [nyssa]));
        Settle(game);
        Assert.DoesNotContain(game.BattlefieldOf(0), x => x.Card.Name == "Sol Ring");
        Assert.Equal(2, game.P0().Hand.Count - hand);
        Assert.InRange(theirs.Append(nyssa).Count(x => game.State.Object(x).Tapped), 1, 3);
    }

    [Theory]
    [InlineData(12, true, true)]
    [InlineData(11, true, false)]
    [InlineData(12, false, false)]
    public void Clocktower_starts_over(int counters, bool lord, bool can)
    {
        var game = Start();
        var tower = Put(game, Cards.Named("Trenzalore Clocktower"), P0);
        game.Emit(new Untapped(tower));
        game.Emit(new CountersChanged(tower, "time", counters));
        if (lord)
            Put(game, Creature("Lord", 2, 2, "Time Lord"), P0);
        var dead = Put(game, Bear, P0, Zone.Graveyard);
        Mana(game, (Color.Blue, 2));
        game.Emit(new PriorityGiven(P0));
        var choices = game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == tower && x.Index > 0).ToList();
        if (!can)
        {
            Assert.Empty(choices);
            return;
        }
        game.Take(Assert.Single(choices), P0);
        Settle(game);
        Assert.Equal((Zone.Exile, 7), (In(game, tower), game.P0().Hand.Count));
        Assert.NotEqual(Zone.Graveyard, In(game, dead));
    }

    [Fact]
    public void Mirror_holds_the_last_creature_cast()
    {
        var game = Start();
        Put(game, Cards.Named("Mirror of Life Trapping"), P0);
        var uncast = Put(game, Bear, P1);
        Settle(game);
        Assert.Equal(Zone.Battlefield, In(game, uncast));
        var first = TheirSpell(game, "Hill Giant", (Color.Red, 4));
        Assert.Equal(Zone.Exile, In(game, first));
        var second = TheirSpell(game, "Hill Giant", (Color.Red, 4));
        Assert.Equal((Zone.Battlefield, P1, Zone.Exile), (In(game, first), game.State.Object(first).Controller, In(game, second)));
    }

    [Fact]
    public void Rose_counts_time_on_other_permanents_and_suspended_cards()
    {
        var game = Start();
        var rose = Put(game, Cards.Named("Rose Tyler"), P0);
        var bear = Put(game, Bear, P0);
        Put(game, Bear, P0);
        game.Emit(new CountersChanged(bear, "time", 2));
        game.Emit(new CountersChanged(rose, "time", 1));
        var theirs = Put(game, Bear, P1);
        game.Emit(new CountersChanged(theirs, "time", 1));
        var waiting = Put(game, Cards.Named("Rift Bolt"), P0, Zone.Exile);
        game.Emit(new CountersChanged(waiting, "time", 1));
        game.Emit(new AttackersDeclared(P0, [rose]));
        Settle(game);
        // One for the bear and one for the suspended card, not itself nor theirs.
        Assert.Equal(3, Counters(game, rose, "time"));
    }

    [Fact]
    public void Teferis_reproach_shields_and_empties_the_opponent()
    {
        var game = Start();
        var (theirs, land, mine) = (Put(game, Bear, P1), Put(game, Cards.Basic("Plains"), P1), Put(game, Bear, P0));
        Spell(game, "Teferi's Reproach", (Color.White, 5), (Color.Blue, 3));
        Assert.DoesNotContain(game.BattlefieldOf(1), x => x.Id == theirs);
        Assert.Contains(game.BattlefieldOf(1), x => x.Id == land);
        Assert.Contains(game.BattlefieldOf(0), x => x.Id == mine);
        game.DealDamage(mine, TargetRef.Of(P1), 2, false);
        game.ChangeLife(P1, -3, "test");
        Assert.Equal(20, game.P1().Life);
        game.ChangeLife(P0, -3, "test");
        Assert.Equal(17, game.P0().Life);
        game.PlayTurn(P1);
        game.ChangeLife(P1, -3, "test");
        Assert.Equal(17, game.P1().Life);
    }

    [Fact]
    public void Wedding_rings_share_what_their_holders_get_on_their_turns()
    {
        var game = Start();
        Spell(game, "Wedding Ring", (Color.White, 4));
        Assert.Equal("Wedding Ring", Assert.Single(Tokens(game, 1)).Card.Name);
        Assert.Empty(Tokens(game, 0));
        // On player zero's turn, player one's ring pays player one.
        var (mine, theirs) = (game.P0().Hand.Count, game.P1().Hand.Count);
        game.Draw(P0, 1);
        Settle(game);
        Assert.Equal((mine + 1, theirs + 1), (game.P0().Hand.Count, game.P1().Hand.Count));
        game.ChangeLife(P0, 3, "gain");
        Settle(game);
        Assert.Equal((23, 23), (game.P0().Life, game.P1().Life));
        // On player one's, a card player zero draws is nobody else's business.
        game.Emit(new TurnBegan(2, P1));
        (mine, theirs) = (game.P0().Hand.Count, game.P1().Hand.Count);
        game.Draw(P0, 1);
        Settle(game);
        Assert.Equal((mine + 1, theirs), (game.P0().Hand.Count, game.P1().Hand.Count));
    }

    [Fact]
    public void Gluttonous_hellkite_grows_by_what_was_sacrificed()
    {
        var game = Start();
        Put(game, Bear, P0);
        Put(game, Bear, P1);
        Put(game, Bear, P1);
        Spell(game, "Gluttonous Hellkite", (Color.Black, 3), (Color.Red, 3), (Color.Green, 3));
        var hellkite = game.BattlefieldOf(0).Single(x => x.Card.Name == "Gluttonous Hellkite").Id;
        var gone = game.State.Objects.Values.Count(x => x.Card.Name == "Test Bear" && x.Zone == Zone.Graveyard);
        Assert.True(gone > 0);
        Assert.Equal(2 * gone, Counters(game, hellkite));
    }

    [Fact]
    public void Naya_soulbeast_grows_by_both_top_cards()
    {
        var game = Start();
        foreach (var (player, card) in new[] { (P0, Cards.Named("Hill Giant")), (P1, Cards.Named("Lightning Bolt")) })
        {
            var id = Put(game, card, player, Zone.Library);
            game.Emit(new LibraryShuffled(player, game.State.Player(player).Library.Remove(id).Insert(0, id)));
        }
        Spell(game, "Naya Soulbeast", (Color.Red, 3), (Color.Green, 3), (Color.White, 2));
        Assert.Equal(5, Counters(game, game.BattlefieldOf(0).Single(x => x.Card.Name == "Naya Soulbeast").Id));
    }
}
