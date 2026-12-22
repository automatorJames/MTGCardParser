using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Coverage unit 16: one-off lines of a sentence or two, and what is done when a card is played "this way".</summary>
public sealed class CoverageUnitSixteenTests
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

    [Theory]
    [InlineData("Grizzly Bears")]
    [InlineData("Forest")]
    public void Fires_of_mount_doom_burns_only_for_its_own_card(string name)
    {
        var game = Start();
        var fires = Put(game, Cards.Named("Fires of Mount Doom"), P0);
        var exiled = OnLibrary(game, name, P0);
        var other = Put(game, Bear, P0, Zone.Hand);
        Mana(game, (Color.Red, 3));
        game.Emit(new PriorityGiven(P0));
        Activate(game, fires);
        Assert.Equal(Zone.Exile, game.State.Object(exiled).Zone);
        Play(game, other);
        Assert.Equal((20, 20), (game.P0().Life, game.P1().Life));
        Play(game, exiled);
        Assert.Equal((18, 18), (game.P0().Life, game.P1().Life));
    }

    [Fact]
    public void The_ruinous_powers_cost_life_only_for_the_exiled_card()
    {
        var game = Start();
        Put(game, Cards.Named("The Ruinous Powers"), P0);
        var exiled = OnLibrary(game, "Grizzly Bears", P1);
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);
        Assert.Equal(Zone.Exile, game.State.Object(exiled).Zone);
        game.Emit(new StepBegan(Step.Main1, P0));
        Play(game, Put(game, Bear, P0, Zone.Hand));
        Assert.Equal((20, 20), (game.P0().Life, game.P1().Life));
        Play(game, exiled);
        Assert.Equal((20, 18), (game.P0().Life, game.P1().Life));
    }

    [Fact]
    public void Optimus_prime_comes_back_converted_for_its_owner()
    {
        var game = Start();
        var prime = Enter(game, "Optimus Prime, Hero // Optimus Prime, Autobot Leader");
        game.Destroy(prime);
        Settle(game);
        Assert.Equal((Zone.Battlefield, true, P0), (game.State.Object(prime).Zone, game.State.Object(prime).Transformed, game.State.Object(prime).Controller));
    }

    [Fact]
    public void Frodo_becomes_a_scout_while_a_citizen()
    {
        var game = Start();
        var frodo = Enter(game, "Frodo, Sauron's Bane");
        Mana(game, (Color.White, 2));
        game.Emit(new PriorityGiven(P0));
        Activate(game, frodo);
        var now = Characteristics.Of(game.State, game.State.Object(frodo));
        Assert.Equal((2, 3), (now.Power, now.Toughness));
        Assert.Contains("Scout", now.Subtypes);
        Assert.DoesNotContain("Citizen", now.Subtypes);
        Assert.True(Has(game, frodo, "Lifelink"));
    }

    [Theory]
    [InlineData("Fireball", true)]
    [InlineData("Grizzly Bears", false)]
    public void Rosheen_finds_a_card_with_x(string name, bool found)
    {
        var game = Start();
        var card = OnLibrary(game, name, P0);
        Enter(game, "Rosheen, Roaring Prophet");
        Assert.Equal(found ? Zone.Hand : Zone.Graveyard, game.State.Object(card).Zone);
    }

    [Theory]
    [InlineData("Bonesplitter", 3)]
    [InlineData("Grizzly Bears", 0)]
    public void Chrome_courier_gains_life_for_an_artifact(string name, int gained)
    {
        var game = Start();
        var under = OnLibrary(game, name, P0);
        var top = OnLibrary(game, name, P0);
        Enter(game, "Chrome Courier");
        Assert.Equal(20 + gained, game.P0().Life);
        Assert.Equal(new[] { Zone.Hand, Zone.Graveyard }.ToHashSet(), new[] { game.State.Object(under).Zone, game.State.Object(top).Zone }.ToHashSet());
    }

    [Fact]
    public void Scroll_of_fate_manifests_from_hand()
    {
        var game = Start();
        var scroll = Put(game, Cards.Named("Scroll of Fate"), P0);
        foreach (var held in game.P0().Hand.ToList())
            game.Emit(new ZoneMoved(held, Zone.Hand, Zone.Library, P0));
        var card = Put(game, Creature("Giant", 5, 5), P0, Zone.Hand);
        game.Emit(new PriorityGiven(P0));
        Activate(game, scroll);
        Assert.Equal((Zone.Battlefield, true, 2), (game.State.Object(card).Zone, game.State.Object(card).FaceDown, Power(game, card)));
    }

    [Fact]
    public void Druid_of_purification_spares_what_you_control()
    {
        var game = Start();
        var mine = Put(game, Cards.Named("Bonesplitter"), P0);
        var theirs = new[] { Put(game, Cards.Named("Bonesplitter"), P1), Put(game, Cards.Named("Glorious Anthem"), P1), Put(game, Cards.Named("Bonesplitter"), P1) };
        var bear = Put(game, Bear, P1);
        Enter(game, "Druid of Purification");
        Assert.Equal((Zone.Battlefield, Zone.Battlefield), (game.State.Object(mine).Zone, game.State.Object(bear).Zone));
        Assert.InRange(theirs.Count(x => game.State.Object(x).Zone == Zone.Graveyard), 1, 2);
    }

    [Fact]
    public void Mount_doom_destroys_all_but_two()
    {
        var game = Start();
        var doom = Put(game, Cards.Named("Mount Doom"), P0);
        var relic = Put(game, Cards.Named("The One Ring"), P0);
        for (var n = 0; n < 4; n++)
            Put(game, Bear, P1);
        Mana(game, (Color.Black, 6), (Color.Red, 1));
        game.Emit(new PriorityGiven(P0));
        var ability = game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == doom).MaxBy(x => x.Index);
        game.Take(ability, P0);
        Settle(game);
        Assert.Equal((Zone.Graveyard, Zone.Graveyard), (game.State.Object(doom).Zone, game.State.Object(relic).Zone));
        Assert.Equal(2, game.BattlefieldOf(1).Count());
    }

    [Fact]
    public void Estrid_returns_enchantments_and_auras()
    {
        var game = Start();
        var estrid = Put(game, Cards.Named("Estrid, the Masked"), P0);
        var bear = Put(game, Bear, P0);
        var anthem = Put(game, Cards.Named("Glorious Anthem"), P0, Zone.Graveyard);
        var aura = Put(game, Cards.Named("Rancor"), P0, Zone.Graveyard);
        Turn(game, estrid, "7");
        Assert.Equal((Zone.Battlefield, Zone.Battlefield, bear), (game.State.Object(anthem).Zone, game.State.Object(aura).Zone, game.State.Object(aura).AttachedTo));
    }

    [Fact]
    public void Rowan_makes_the_player_attack_on_their_next_turn()
    {
        // (A second player who never attacks by choice.)
        var game = Start(new Eager(face: true), new PassiveAgent());
        var rowan = Put(game, Cards.Named("Rowan Kenrith"), P0);
        var bear = Put(game, Bear, P1);
        Turn(game, rowan, "2");
        bool Attacked(PlayerId whose)
        {
            var from = game.Log.Count;
            game.PlayTurn(whose);
            return game.Log.Skip(from).OfType<AttackersDeclared>().Any(x => x.Attackers.Contains(bear));
        }
        Assert.True(Attacked(P1));
        Assert.False(Attacked(P0));
        Assert.False(Attacked(P1));
    }

    [Theory]
    [InlineData(3, false)]
    [InlineData(4, true)]
    public void Frodo_the_rogue_wins_with_the_ring(int tempted, bool lost)
    {
        var game = Start();
        var frodo = Enter(game, "Frodo, Sauron's Bane");
        for (var n = 0; n < tempted; n++)
            game.TemptWithRing(P0);
        foreach (var colour in new[] { 0, 1 })
        {
            Mana(game, colour == 0 ? (Color.White, 2) : (Color.Black, 3));
            game.Emit(new PriorityGiven(P0));
            game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == frodo).OrderBy(x => x.Index).ElementAt(colour), P0);
            Settle(game);
        }
        Assert.Contains("Rogue", Characteristics.Of(game.State, game.State.Object(frodo)).Subtypes);
        Hit(game, frodo, P1, 2, true);
        Assert.Equal((lost, 4), (game.State.Player(P1).Lost, game.P0().RingTempted));
    }

    [Fact]
    public void Estrids_mask_takes_the_destruction()
    {
        var game = Start();
        var estrid = Put(game, Cards.Named("Estrid, the Masked"), P0);
        var bear = Put(game, Bear, P0);
        Turn(game, estrid, "1");
        var mask = Assert.Single(game.BattlefieldOf(0), x => x.IsToken);
        Assert.Equal(("Mask", (ObjectId?)bear), (mask.Card.Name, mask.AttachedTo));
        game.Destroy(bear);
        Settle(game);
        Assert.Equal(Zone.Battlefield, game.State.Object(bear).Zone);
        Assert.DoesNotContain(game.BattlefieldOf(0), x => x.IsToken);
    }

    [Fact]
    public void Rosheen_makes_two_for_each_card_with_x()
    {
        var game = Start();
        var rosheen = Put(game, Cards.Named("Rosheen, Roaring Prophet"), P0);
        Put(game, Cards.Named("Fireball"), P0, Zone.Hand);
        Put(game, Cards.Named("Fireball"), P0, Zone.Hand);
        Put(game, Bear, P0, Zone.Hand);
        game.Emit(new PriorityGiven(P0));
        Activate(game, rosheen);
        Assert.Equal((0, 4), (game.P0().Pool.Total, game.P0().RestrictedList.Count));
    }

    [Theory]
    [InlineData(7, 4)]
    [InlineData(3, 3)]
    public void Isildurs_strike_leaves_four_cards(int held, int left)
    {
        var game = Start();
        foreach (var card in game.P1().Hand.ToList())
            game.Emit(new ZoneMoved(card, Zone.Hand, Zone.Library, P1));
        for (var n = 0; n < held; n++)
            Put(game, Bear, P1, Zone.Hand);
        Put(game, Cards.Named("Isamaru, Hound of Konda"), P0);
        var bear = Put(game, Bear, P1);
        Spell(game, "Isildur's Fateful Strike", (Color.Black, 4));
        Assert.Equal((Zone.Graveyard, left), (game.State.Object(bear).Zone, game.P1().Hand.Count));
    }

    [Theory]
    [InlineData(6, 1)]
    [InlineData(7, 4)]
    [InlineData(14, 7)]
    public void Meatsqueak_counts_foods_by_sevens(int foods, int power)
    {
        var game = Start();
        Enter(game, "Meatsqueak, Hoard Lord");
        var squirrel = Put(game, Creature("Nibbler", 1, 1, "Squirrel"), P0);
        for (var n = 0; n < foods; n++)
            Put(game, Cards.Vanilla($"Food {n}", "{0}", 0, 9, "Food"), P0);
        Assert.Equal(power, Power(game, squirrel));
    }

    [Fact]
    public void Call_forth_the_tempest_counts_the_other_spells()
    {
        var game = Start();
        var giant = Put(game, Creature("Giant", 5, 9), P1);
        Mana(game, (Color.Green, 2));
        Cast(game, Put(game, Cards.Named("Grizzly Bears"), P0, Zone.Hand));
        var card = Put(game, Cards.Named("Call Forth the Tempest"), P0, Zone.Hand);
        game.CastFree(card, P0);
        Settle(game);
        Assert.Equal(2, game.State.Object(giant).Damage);
    }

    [Theory]
    [InlineData("Savannah Lions", "Vigilance")]
    [InlineData("Grizzly Bears", "Trample")]
    public void Scion_of_draco_grants_by_colour(string name, string keyword)
    {
        var game = Start();
        Enter(game, "Scion of Draco");
        var creature = Put(game, Cards.Named(name), P0);
        Assert.Equal(new[] { keyword }, new[] { "Vigilance", "Hexproof", "Lifelink", "FirstStrike", "Trample" }.Where(k => Has(game, creature, k)));
    }

    [Fact]
    public void Reign_of_the_pit_adds_up_the_sacrifices()
    {
        var game = Start();
        Put(game, Creature("Giant", 5, 5), P1);
        Put(game, Bear, P0);
        Spell(game, "Reign of the Pit", (Color.Black, 6));
        Assert.Equal((7, 0), (Power(game, Assert.Single(game.BattlefieldOf(0)).Id), game.BattlefieldOf(1).Count()));
    }

    [Fact]
    public void Fangs_of_kalonia_doubles_after_the_counter()
    {
        var game = Start();
        var bear = Put(game, Bear, P0);
        var other = Put(game, Bear, P1);
        game.Emit(new CountersChanged(bear, "+1/+1", 2));
        game.Emit(new CountersChanged(other, "+1/+1", 2));
        Spell(game, "Fangs of Kalonia", (Color.Green, 2));
        Assert.Equal((6, 2), (game.State.Object(bear).CountersOf("+1/+1"), game.State.Object(other).CountersOf("+1/+1")));
    }

    [Fact]
    public void Aberrant_return_shrinks_what_it_returns()
    {
        var game = Start();
        var giant = Put(game, Creature("Giant", 5, 5), P1, Zone.Graveyard);
        Spell(game, "Aberrant Return", (Color.Black, 6));
        Assert.Equal((Zone.Battlefield, P0, 4), (game.State.Object(giant).Zone, game.State.Object(giant).Controller, Power(game, giant)));
    }

    [Fact]
    public void Zimones_hypothesis_returns_one_parity()
    {
        var game = Start(new Eager(yes: false));
        var even = Put(game, Bear, P1);
        var odd = Put(game, Creature("Giant", 5, 5), P1);
        Spell(game, "Zimone's Hypothesis", (Color.Blue, 5));
        Assert.NotEqual(game.State.Object(even).Zone, game.State.Object(odd).Zone);
    }

    [Fact]
    public void Incite_rebellion_counts_each_players_creatures()
    {
        var game = Start();
        for (var n = 0; n < 3; n++)
            Put(game, Creature($"Wall {n}", 0, 9), P1);
        var mine = Put(game, Creature("Mine", 0, 9), P0);
        Spell(game, "Incite Rebellion", (Color.Red, 6));
        Assert.Equal((19, 17, 1), (game.P0().Life, game.P1().Life, game.State.Object(mine).Damage));
        Assert.All(game.BattlefieldOf(1), x => Assert.Equal(3, x.Damage));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Fugitive_of_the_judoon_needs_both(bool both)
    {
        var game = Start();
        var saga = Put(game, Cards.Named("Fugitive of the Judoon"), P0);
        Settle(game);
        foreach (var id in game.BattlefieldOf(0).Where(x => x.Id != saga).Select(x => x.Id).ToList())
            game.Emit(new ZoneMoved(id, Zone.Battlefield, Zone.Exile, P0));
        var human = Put(game, Creature("Man", 1, 1, "Human"), P0);
        if (both)
            Put(game, Cards.Named("Bonesplitter"), P0);
        var doctor = Put(game, Creature("Who", 3, 3, "Doctor"), P0, Zone.Library);
        game.Emit(new CountersChanged(saga, "lore", 3 - game.State.Object(saga).CountersOf("lore")));
        Settle(game);
        Assert.Equal(both, game.State.Object(doctor).Zone == Zone.Battlefield);
    }

    [Fact]
    public void Occult_epiphany_makes_a_spirit_for_each_type()
    {
        var game = Start();
        foreach (var held in game.P0().Hand.ToList())
            game.Emit(new ZoneMoved(held, Zone.Hand, Zone.Library, P0));
        OnLibrary(game, "Forest", P0);
        OnLibrary(game, "Grizzly Bears", P0);
        Spell(game, "Occult Epiphany", (Color.White, 1), (Color.Blue, 3));
        Assert.Equal(2, game.BattlefieldOf(0).Count(x => x.IsToken && x.Card.Subtypes.Contains("Spirit")));
    }

    [Fact]
    public void Semesters_end_gives_planeswalkers_loyalty()
    {
        var game = Start();
        var walker = Put(game, Cards.Named("Rowan Kenrith"), P0);
        var loyalty = 4;
        Spell(game, "Semester's End", (Color.White, 4));
        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);
        var back = game.State.Object(walker);
        Assert.Equal((Zone.Battlefield, loyalty + 1, 0), (back.Zone, back.CountersOf("loyalty"), back.CountersOf("+1/+1")));
    }
}
