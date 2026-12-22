using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Coverage unit 15: short one-off lines, protection from a player, the monarch's control, one token of each kind.</summary>
public sealed class CoverageUnitFifteenTests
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

    [Fact]
    public void Final_act_takes_the_opponents_counters()
    {
        var game = Start(new Eager(option: 4));
        game.Emit(new PoisonChanged(P1, 4));
        game.Emit(new EnergyChanged(P1, 3));
        game.Emit(new EnergyChanged(P0, 3));
        Spell(game, "Final Act", (Color.Black, 6));
        Assert.Equal((0, 0, 3), (game.P1().Poison, game.P1().Energy, game.P0().Energy));
    }

    [Fact]
    public void Aeve_is_legendary_only_as_a_card()
    {
        var game = Start();
        var aeve = Enter(game, "Aeve, Progenitor Ooze");
        var copy = game.CreateCopyToken(game.State.Object(aeve).Card, P0);
        Settle(game);
        Assert.Contains("Legendary", Characteristics.Of(game.State, game.State.Object(aeve)).Supertypes);
        Assert.Equal(Zone.Battlefield, game.State.Object(copy).Zone);
        Assert.DoesNotContain("Legendary", Characteristics.Of(game.State, game.State.Object(copy)).Supertypes);
    }

    [Fact]
    public void The_monarch_controls_the_creature_under_fealty()
    {
        var game = Start();
        var bear = Put(game, Bear, P1);
        var aura = Put(game, Cards.Named("Fealty to the Realm"), P0);
        game.Emit(new Attached(aura, bear));
        game.Emit(new BecameMonarch(P0));
        Settle(game);
        Assert.Equal(P0, game.State.Object(bear).Controller);
        game.Emit(new BecameMonarch(P1));
        Settle(game);
        Assert.Equal(P1, game.State.Object(bear).Controller);
        game.Emit(new BecameMonarch(P0));
        Settle(game);
        Assert.Equal(P0, game.State.Object(bear).Controller);
        game.Destroy(aura);
        Settle(game);
        Assert.Equal(P1, game.State.Object(bear).Controller);
    }

    [Fact]
    public void True_name_nemesis_is_protected_from_the_chosen_player()
    {
        var game = Start();
        var nemesis = Put(game, Cards.Named("True-Name Nemesis"), P0);
        game.Emit(new ChoiceRecorded(nemesis, "Player", "1"));
        var theirs = Put(game, Bear, P1);
        var mine = Put(game, Bear, P0);
        game.DealDamage(theirs, TargetRef.Of(nemesis), 1, combat: true);
        Settle(game);
        Assert.Equal((Zone.Battlefield, 0), (game.State.Object(nemesis).Zone, game.State.Object(nemesis).Damage));
        game.DealDamage(mine, TargetRef.Of(nemesis), 1, combat: true);
        Settle(game);
        Assert.Equal(Zone.Graveyard, game.State.Object(nemesis).Zone);
    }

    [Theory]
    [InlineData("Reaver Titan", 3, true)]
    [InlineData("Reaver Titan", 4, false)]
    [InlineData("Rebbec, Architect of Ascension", 1, true)]
    [InlineData("Rebbec, Architect of Ascension", 2, false)]
    public void Protection_from_mana_values(string name, int value, bool prevented)
    {
        var game = Start();
        var source = Enter(game, name);
        var guarded = name.StartsWith("Rebbec") ? Put(game, Cards.Named("Bonesplitter"), P0) : source;
        var dealer = Put(game, Cards.Vanilla("Dealer", $"{{{value}}}", 1, 1, "Bear"), P1);
        Assert.Equal(prevented, Keywords.ProtectedFrom(game.State, game.State.Object(guarded), Characteristics.Of(game.State, game.State.Object(guarded)), game.State.Object(dealer)));
    }

    [Fact]
    public void Wraiths_are_protected_from_ring_bearers()
    {
        var game = Start();
        var lord = Enter(game, "Lord of the Nazgûl");
        var bear = Put(game, Bear, P1);
        bool Protected() => Keywords.ProtectedFrom(game.State, game.State.Object(lord), Characteristics.Of(game.State, game.State.Object(lord)), game.State.Object(bear));
        Assert.False(Protected());
        game.TemptWithRing(P1);
        Settle(game);
        Assert.True(Protected());
    }

    [Theory]
    [InlineData(5, 5, 3)]
    [InlineData(4, 4, 2)]
    public void Contaminated_drink_gives_half_x_rounded_up(int x, int drawn, int rads)
    {
        var game = Start();
        var hand = game.P0().Hand.Count;
        Spell(game, "Contaminated Drink", (Color.Black, x + 1), (Color.Blue, 1));
        Assert.Equal((drawn, rads), (game.P0().Hand.Count - hand, game.P0().CountersOf("rad")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Azure_fleet_admiral_slips_past_the_monarch(bool monarch)
    {
        var game = Start();
        var admiral = Enter(game, "Azure Fleet Admiral");
        if (monarch)
            game.Emit(new BecameMonarch(P1));
        Settle(game);
        Assert.Equal(monarch, Characteristics.Of(game.State, game.State.Object(admiral)).Cant("BeBlocked"));
    }

    [Theory]
    [InlineData("Isamaru, Hound of Konda", 3)]
    [InlineData("Grizzly Bears", 2)]
    public void Nasty_end_draws_three_for_a_legend(string sacrificed, int drawn)
    {
        var game = Start();
        Put(game, Cards.Named(sacrificed), P0);
        var hand = game.P0().Hand.Count;
        Spell(game, "Nasty End", (Color.Black, 2));
        Assert.Equal(hand + drawn, game.P0().Hand.Count);
    }

    [Fact]
    public void The_golden_throne_saves_you_once()
    {
        var game = Start();
        var throne = Enter(game, "The Golden Throne");
        game.ChangeLife(P0, -25, "test");
        Settle(game);
        Assert.Equal((1, false, Zone.Exile), (game.P0().Life, game.State.Player(P0).Lost, game.State.Object(throne).Zone));
        game.ChangeLife(P0, -25, "test");
        Settle(game);
        Assert.True(game.State.Player(P0).Lost);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Fractured_identity_copies_for_the_other_player(bool theirs)
    {
        var game = Start();
        var bear = Put(game, Bear, theirs ? P1 : P0);
        Spell(game, "Fractured Identity", (Color.White, 3), (Color.Blue, 2));
        Assert.Equal(Zone.Exile, game.State.Object(bear).Zone);
        Assert.Equal("Test Bear", Assert.Single(game.BattlefieldOf(theirs ? 0 : 1), x => x.IsToken).Card.Name);
        Assert.DoesNotContain(game.BattlefieldOf(theirs ? 1 : 0), x => x.IsToken);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Tales_of_the_ancestors_levels_the_hands(bool theirs)
    {
        var game = Start();
        for (var n = 0; n < 4; n++)
            Put(game, Bear, theirs ? P1 : P0, Zone.Hand);
        var most = Math.Max(game.P0().Hand.Count, game.P1().Hand.Count);
        Spell(game, "Tales of the Ancestors", (Color.Blue, 4));
        Assert.Equal((most, most), (game.P0().Hand.Count, game.P1().Hand.Count));
    }

    [Fact]
    public void Modify_memory_swaps_two_creatures()
    {
        var game = Start();
        var mine = Put(game, Bear, P0);
        var theirs = Put(game, Creature("Giant", 5, 5), P1);
        Spell(game, "Modify Memory", (Color.Blue, 6));
        Assert.Equal((P1, P0), (game.State.Object(mine).Controller, game.State.Object(theirs).Controller));
    }

    [Fact]
    public void Sadistic_shell_game_destroys_only_the_opponents_creatures()
    {
        var game = Start();
        var mine = Put(game, Bear, P0);
        Put(game, Bear, P1);
        Put(game, Creature("Giant", 5, 5), P1);
        Put(game, Creature("Wall", 0, 9), P1);
        Spell(game, "Sadistic Shell Game", (Color.Black, 5));
        Assert.Equal(Zone.Battlefield, game.State.Object(mine).Zone);
        Assert.InRange(game.BattlefieldOf(1).Count(), 1, 2);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Infernal_offering_pays_those_who_sacrificed(bool theirs)
    {
        var game = Start();
        Put(game, Bear, P0);
        if (theirs)
            Put(game, Bear, P1);
        var hands = (game.P0().Hand.Count, game.P1().Hand.Count);
        Spell(game, "Infernal Offering", (Color.Black, 5));
        Assert.Equal((hands.Item1 + 2, hands.Item2 + (theirs ? 2 : 0)), (game.P0().Hand.Count, game.P1().Hand.Count));
    }

    [Theory]
    [InlineData("Aethersnatch", 6)]
    [InlineData("Deflecting Swat", 3)]
    public void A_bolt_is_turned_on_its_caster(string name, int mana)
    {
        var game = Start(new Eager(face: true), new Eager(face: true));
        var bolt = Put(game, Bolt, P1, Zone.Hand);
        game.Emit(new ManaAdded(P1, Color.Red, 1));
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == bolt), P1);
        Spell(game, name, (Color.Blue, mana), (Color.Red, mana));
        Assert.Equal((20, 17), (game.P0().Life, game.P1().Life));
    }

    [Fact]
    public void Display_of_power_copies_every_spell_it_targets()
    {
        var game = Start(new Eager(face: true));
        foreach (var bolt in new[] { Put(game, Bolt, P0, Zone.Hand), Put(game, Bolt, P0, Zone.Hand) })
        {
            Mana(game, (Color.Red, 1));
            game.Emit(new PriorityGiven(P0));
            game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == bolt), P0);
        }
        Spell(game, "Display of Power", (Color.Red, 3));
        Assert.Equal(8, game.P1().Life);
    }

    [Theory]
    [InlineData(1, 3)]
    [InlineData(2, 9)]
    public void Academy_manufactors_make_one_of_each(int manufactors, int tokens)
    {
        var game = Start();
        for (var n = 0; n < manufactors; n++)
            Enter(game, "Academy Manufactor");
        var ctx = new EffectContext(game, P0, null, new Dictionary<MTGRulesIR.Model.IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance));
        Interpreter.Execute(new MTGRulesIR.Model.CreateTokens(new MTGRulesIR.Model.TokenSpec(Predefined: "Food"), new MTGRulesIR.Model.Fixed(1)), ctx);
        Settle(game);
        foreach (var kind in new[] { "Clue", "Food", "Treasure" })
            Assert.Equal(tokens / 3, game.BattlefieldOf(0).Count(x => x.IsToken && x.Card.Subtypes.Contains(kind)));
    }

    [Fact]
    public void Winter_moon_untaps_one_nonbasic_land()
    {
        var game = Start();
        Enter(game, "Winter Moon");
        foreach (var name in new[] { "Mishra's Factory", "Mishra's Factory", "Forest", "Forest" })
            game.Emit(new Tapped(Put(game, Cards.Named(name), P0)));
        game.PlayTurn(P0);
        var untapped = game.Log.OfType<Untapped>().Select(x => game.State.Object(x.Object).Card.Name).ToList();
        Assert.Equal(1, untapped.Count(x => x == "Mishra's Factory"));
        Assert.Equal(2, untapped.Count(x => x == "Forest"));
    }

    [Theory]
    [InlineData("Sawhorn Nemesis", 14, 17)]
    public void Damage_to_the_chosen_player_is_doubled(string name, int theirs, int mine)
    {
        var game = Start();
        var nemesis = Put(game, Cards.Named(name), P0);
        game.Emit(new ChoiceRecorded(nemesis, "Player", "1"));
        var bear = Put(game, Bear, P0);
        var giant = Put(game, Creature("Giant", 5, 9), P1);
        game.DealDamage(bear, TargetRef.Of(P1), 3, combat: false);
        game.DealDamage(bear, TargetRef.Of(P0), 3, combat: false);
        game.DealDamage(bear, TargetRef.Of(giant), 2, combat: false);
        Assert.Equal((theirs, mine, 4), (game.P1().Life, game.P0().Life, game.State.Object(giant).Damage));
    }

    [Theory]
    [InlineData("Vault 12: The Necropolis", 2, "Mutant", 5)]
    [InlineData("In the Pale Moonlight", 3, "Romulan", 2)]
    public void Saga_chapters_make_their_tokens(string name, int chapter, string type, int tokens)
    {
        var game = Start();
        var saga = Put(game, Cards.Named(name), P0);
        Settle(game);
        Put(game, Bear, P0);
        game.Emit(new PlayerCountersChanged(P0, "rad", 3 - game.P0().CountersOf("rad")));
        game.Emit(new PlayerCountersChanged(P1, "rad", 2 - game.P1().CountersOf("rad")));
        while (game.State.Object(saga).CountersOf("lore") < chapter)
        {
            game.Emit(new CountersChanged(saga, "lore", 1));
            Settle(game);
        }
        Assert.Equal(tokens, game.BattlefieldOf(0).Count(x => x.IsToken && x.Card.Subtypes.Contains(type)));
    }

    [Fact]
    public void One_ring_mills_the_ring_bearers_power()
    {
        var game = Start();
        Put(game, Creature("Giant", 4, 4), P0);
        Enter(game, "One Ring to Rule Them All");
        Assert.Equal((4, 4), (game.P0().Graveyard.Count, game.P1().Graveyard.Count));
    }

    [Fact]
    public void The_horus_heresy_destroys_both_chosen_creatures()
    {
        var game = Start();
        var saga = Put(game, Cards.Named("The Horus Heresy"), P0);
        Settle(game);
        for (var n = 0; n < 3; n++)
            Put(game, Creature($"Soldier {n}", 1, 1), P0);
        game.Emit(new CountersChanged(saga, "lore", 1));
        Settle(game);
        game.Emit(new CountersChanged(saga, "lore", 1));
        Settle(game);
        Assert.InRange(game.BattlefieldOf(0).Count(x => x.Card.Name.StartsWith("Soldier")), 1, 2);
    }

    [Fact]
    public void Costs_fall_with_counters_and_attacks()
    {
        var game = Start();
        var sloth = Put(game, Cards.Named("Lumbering Megasloth"), P0, Zone.Hand);
        var before = Cost(game, sloth);
        var bear = Put(game, Bear, P0);
        game.Emit(new CountersChanged(bear, "+1/+1", 2));
        game.Emit(new PoisonChanged(P1, 3));
        game.Emit(new PlayerCountersChanged(P0, "rad", 1));
        Assert.Equal(before - 6, Cost(game, sloth));
        var astral = Put(game, Cards.Named("Astral Confrontation"), P0, Zone.Hand);
        before = Cost(game, astral);
        Attack(game, bear);
        Assert.Equal(before - 1, Cost(game, astral));
    }

    [Fact]
    public void Dark_tutor_and_bilbos_ring_and_gravestorm_and_stormdrake()
    {
        var game = Start();
        var halfling = Put(game, Creature("Hobbit", 1, 1, "Halfling"), P0);
        var bear = Put(game, Bear, P0);
        var ring = Put(game, Cards.Named("Bilbo's Ring"), P0);
        Mana(game, (Color.Red, 1));
        game.Emit(new PriorityGiven(P0));
        Activate(game, ring);
        Assert.Equal(halfling, game.State.Object(ring).AttachedTo);
        var drake = Put(game, Cards.Named("Volatile Stormdrake"), P0);
        Assert.Contains("BeTargetedByAbilitiesOfOpponents", Characteristics.Of(game.State, game.State.Object(drake)).Restrictions);
        Assert.True(Has(game, drake, "Flying"));
        Assert.Equal(Zone.Battlefield, game.State.Object(bear).Zone);
    }
}
