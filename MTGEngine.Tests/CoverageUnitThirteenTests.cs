using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Coverage unit 13: reworded one-off lines, energy doubled as it's put on a player, and "for each opponent you attacked".</summary>
public sealed class CoverageUnitThirteenTests
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    /// <summary>Takes the most of everything offered and says yes (or no), attacking with all it can.</summary>
    sealed class Eager(bool yes = true, int option = 0) : IDecisionMaker
    {
        readonly PassiveAgent _rest = new();

        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            // Theirs first, creatures before players.
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.OrderBy(x => x.IsObject && state.Object(x.Object.Value).Controller != targets.Player ? 0 : x.IsPlayer ? 2 : 1).Take(targets.Max)),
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

    [Theory]
    [InlineData(true, true, 1, 0)]
    [InlineData(true, false, 0, 1)]
    public void Palantir_draws_or_mills_as_the_opponent_says(bool _, bool lets, int drawn, int milled)
    {
        var game = Start(second: new Eager(yes: lets));
        Enter(game, "Palantír of Orthanc");
        var hand = game.P0().Hand.Count;
        To(game, Step.End, P0);

        Assert.Equal(hand + drawn, game.P0().Hand.Count);
        Assert.Equal(milled, game.P0().Graveyard.Count);
    }

    [Theory]
    [InlineData(3, 3)]
    [InlineData(1, 0)]
    public void Boreas_charger_finds_the_difference_in_lands(int theirs, int found)
    {
        var game = Start();
        for (var n = 0; n < 5; n++)
            Put(game, Cards.Basic("Plains"), P0, Zone.Library);
        for (var n = 0; n < theirs; n++)
            Put(game, Cards.Basic("Plains"), P1);
        if (theirs == 1)
            Put(game, Cards.Basic("Forest"), P0);
        var before = game.BattlefieldOf(0).Count();
        var charger = Enter(game, "Boreas Charger");
        game.MoveToZone(charger, Zone.Graveyard, P0);
        Settle(game);

        Assert.Equal(found, game.P0().Hand.Count + game.BattlefieldOf(0).Count() - before);
        Assert.Equal(found > 0 ? 1 : 0, game.BattlefieldOf(0).Count(x => x.Card.Name == "Plains" && x.Tapped));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Kaya_exiles_herself_or_a_creature_and_returns_it_at_your_next_upkeep(int option)
    {
        var game = Start(new Eager(option: option));
        var bear = Put(game, Bear, P1);
        var kaya = Put(game, Cards.Named("Kaya, Ghost Assassin"), P0);
        game.Emit(new CountersChanged(kaya, "loyalty", 5));
        Activate(game, kaya);

        Assert.Equal(18, game.P0().Life);
        Assert.Equal(option == 0 ? Zone.Exile : Zone.Battlefield, game.State.Object(kaya).Zone);
        Assert.Equal(option == 0 ? Zone.Battlefield : Zone.Exile, game.State.Object(bear).Zone);
        game.Emit(new TurnBegan(2, P1));
        To(game, Step.Upkeep, P1);
        Assert.Contains(game.State.Objects.Values, x => x.Zone == Zone.Exile);
        game.Emit(new TurnBegan(3, P0));
        To(game, Step.Upkeep, P0);
        Assert.DoesNotContain(game.State.Objects.Values, x => x.Zone == Zone.Exile);
        Assert.Contains(game.BattlefieldOf(1), x => x.Card.Name == "Test Bear");
    }

    [Theory]
    [InlineData(true, 3)]
    [InlineData(false, 0)]
    public void Baba_lysaga_counts_the_card_types_sacrificed(bool varied, int drawn)
    {
        var game = Start();
        Put(game, varied ? Cards.Basic("Forest") with { Types = ["Artifact"] } : Bear, P0);
        Put(game, varied ? Cards.Basic("Forest") : Bear, P0);
        var baba = Enter(game, "Baba Lysaga, Night Witch");
        if (varied)
            Put(game, Bear, P0);
        var hand = game.P0().Hand.Count;
        Activate(game, baba);

        Assert.Equal(hand + drawn, game.P0().Hand.Count);
        Assert.Equal(20 - drawn, game.P1().Life);
    }

    [Fact]
    public void Gerrards_pendant_returns_only_what_died_this_turn()
    {
        var game = Start();
        var old = Put(game, Bear, P0, Zone.Graveyard);
        var died = Put(game, Bear, P0);
        game.MoveToZone(died, Zone.Graveyard, P0);
        var pendant = Enter(game, "Gerrard's Hourglass Pendant");
        Mana(game, (Color.Green, 4));
        Activate(game, pendant);

        Assert.Equal(Zone.Graveyard, game.State.Object(old).Zone);
        Assert.True(Assert.Single(game.BattlefieldOf(0), x => x.Card.Name == "Test Bear").Tapped);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_master_takes_a_milled_creature_as_a_mutant(bool milled)
    {
        var game = Start();
        var master = Enter(game, "The Master, Transcendent");
        Put(game, Bear, P1, milled ? Zone.Library : Zone.Graveyard);
        if (milled)
        {
            var top = game.State.Objects.Values.Single(x => x.Zone == Zone.Library && x.Card.Name == "Test Bear").Id;
            game.MoveToZone(top, Zone.Graveyard, P1);
            game.Emit(new Milled(P1, top));
        }
        game.Emit(new PriorityGiven(P0));
        if (!milled)
        {
            Assert.DoesNotContain(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == master);
            return;
        }
        Activate(game, master);
        var bear = Assert.Single(game.BattlefieldOf(0), x => x.Card.Name == "Test Bear");
        var traits = Characteristics.Of(game.State, bear);
        Assert.Equal((3, 3), (traits.Power, traits.Toughness));
        Assert.Contains("Mutant", traits.Subtypes);
        Assert.DoesNotContain("Bear", traits.Subtypes);
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Rose_makes_junk_only_after_attacking_the_player(bool player, int junk)
    {
        var game = Start();
        var rose = Enter(game, "Rose, Cutthroat Raider");
        var walker = Put(game, Cards.Named("Kaya, Ghost Assassin"), P1);
        game.Emit(new CountersChanged(walker, "loyalty", 5));
        game.Emit(new AttackersDeclared(P0, [rose], System.Collections.Immutable.ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(rose, player ? TargetRef.Of(P1) : TargetRef.Of(walker))));
        To(game, Step.BeginCombat, P0);
        Assert.DoesNotContain(game.BattlefieldOf(0), x => x.Card.Subtypes.Contains("Junk"));
        To(game, Step.EndCombat, P0);

        Assert.Equal(junk, game.BattlefieldOf(0).Count(x => x.Card.Subtypes.Contains("Junk")));
    }

    [Theory]
    [InlineData("Aether Refinery", 4)]
    [InlineData("Izzet Generatorium", 3)]
    public void Energy_replacements_change_how_much_is_put_on_you(string name, int energy)
    {
        var game = Start();
        Enter(game, name);
        game.Emit(new EnergyChanged(P0, 2));
        game.Emit(new EnergyChanged(P1, 2));

        Assert.Equal((energy, 2), (game.P0().Energy, game.P1().Energy));
    }

    [Fact]
    public void The_refinery_makes_an_aetherborn_the_size_of_the_energy_paid()
    {
        var game = Start();
        var refinery = Enter(game, "Aether Refinery");
        game.Emit(new EnergyChanged(P0, 2));
        Activate(game, refinery);

        var token = Assert.Single(game.BattlefieldOf(0), x => x.Card.Subtypes.Contains("Aetherborn"));
        Assert.Equal(6, Power(game, token.Id));
        Assert.Equal(0, game.P0().Energy);
    }

    [Fact]
    public void The_goat_goes_to_the_opponent_who_activates_it()
    {
        var game = Start();
        var goat = Enter(game, "Oft-Nabbed Goat");
        Mana(game, (Color.Green, 1));
        game.Emit(new PriorityGiven(P0));
        Assert.DoesNotContain(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == goat);

        game.Emit(new TurnBegan(2, P1));
        game.Emit(new StepBegan(Step.Main1, P1));
        game.Emit(new ManaAdded(P1, Color.Green, 1));
        var hand = game.P1().Hand.Count;
        Activate(game, goat, by: P1);
        Assert.Equal(P1, game.State.Object(goat).Controller);
        Assert.Equal(hand + 1, game.P1().Hand.Count);
        Assert.Equal(1, game.State.Object(goat).CountersOf("-1/-1"));
    }

    [Fact]
    public void Slimefoot_and_squee_come_back_with_another_creature()
    {
        var game = Start();
        var self = Put(game, Cards.Named("Slimefoot and Squee"), P0, Zone.Graveyard);
        var bear = Put(game, Bear, P0, Zone.Graveyard);
        Put(game, Bear with { Name = "Test Saproling", Subtypes = ["Saproling"] }, P0);
        Mana(game, (Color.Black, 2), (Color.Red, 1), (Color.Green, 1));
        Activate(game, self);

        Assert.Equal((Zone.Battlefield, Zone.Battlefield), (game.State.Object(self).Zone, game.State.Object(bear).Zone));
        Assert.DoesNotContain(game.BattlefieldOf(0), x => x.Card.Name == "Test Saproling");
    }

    [Fact]
    public void Goblin_goliath_doubles_damage_to_the_opponent_only()
    {
        var game = Start();
        var goliath = Enter(game, "Goblin Goliath");
        var bear = Put(game, Bear, P0);
        Mana(game, (Color.Red, 4));
        Activate(game, goliath);
        game.DealDamage(bear, TargetRef.Of(P1), 3, combat: false);
        game.DealDamage(bear, TargetRef.Of(P0), 3, combat: false);

        Assert.Equal((17, 14), (game.P0().Life, game.P1().Life));
    }

    // Blind Fury's "a creature … it deals double that damage" named its source as "it", which matched nothing.
    [Fact]
    public void Blind_fury_doubles_combat_damage_between_creatures()
    {
        var game = Start();
        var bear = Put(game, Bear, P0);
        var giant = Put(game, Bear with { Name = "Test Giant", Toughness = 9 }, P1);
        var fury = Put(game, Cards.Named("Blind Fury"), P0, Zone.Hand);
        Mana(game, (Color.Red, 4));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == fury), P0);
        Settle(game);
        game.DealDamage(bear, TargetRef.Of(giant), 2, combat: true);
        Assert.Equal(4, game.State.Object(giant).Damage);
        game.DealDamage(bear, TargetRef.Of(giant), 1, combat: false);
        Assert.Equal(5, game.State.Object(giant).Damage);
        game.DealDamage(bear, TargetRef.Of(P1), 2, combat: true);
        Assert.Equal(18, game.P1().Life);
    }

    [Theory]
    [InlineData(2, 3)]
    [InlineData(6, 0)]
    public void Bottle_cap_blast_makes_a_treasure_for_each_excess_damage(int toughness, int treasures)
    {
        var game = Start();
        Put(game, Bear with { Toughness = toughness }, P1);
        var blast = Put(game, Cards.Named("Bottle-Cap Blast"), P0, Zone.Hand);
        Mana(game, (Color.Red, 8));
        var cast = game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == blast);
        game.Take(cast, P0);
        Settle(game);

        Assert.Equal(treasures, game.BattlefieldOf(0).Count(x => x.Card.Name.Contains("Treasure") && x.Tapped));
    }

    [Theory]
    [InlineData(0, 2, 20)]
    [InlineData(1, 3, 17)]
    public void The_sycorax_commander_leaves_the_choice_to_the_opponent(int option, int hand, int life)
    {
        var game = Start(second: new Eager(option: option));
        for (var n = 0; n < 3; n++)
            Put(game, Bear, P1, Zone.Hand);
        Enter(game, "Sycorax Commander");

        Assert.Equal((hand, life), (game.P1().Hand.Count, game.P1().Life));
    }

    [Fact]
    public void Tariel_takes_a_random_creature_card()
    {
        var game = Start();
        var tariel = Enter(game, "Tariel, Reckoner of Souls");
        Put(game, Cards.Basic("Plains"), P1, Zone.Graveyard);
        Put(game, Bear, P1, Zone.Graveyard);
        Activate(game, tariel);

        Assert.Contains(game.BattlefieldOf(0), x => x.Card.Name == "Test Bear" && x.Owner == P1);
    }

    [Fact]
    public void Omarthis_manifests_one_card_for_each_counter_it_had()
    {
        var game = Start();
        var omarthis = Put(game, Cards.Named("Omarthis, Ghostfire Initiate") with { Toughness = 1 }, P0);
        game.Emit(new CountersChanged(omarthis, "+1/+1", 3));
        Settle(game);
        game.MoveToZone(omarthis, Zone.Graveyard, P0);
        Settle(game);

        Assert.Equal(3, game.BattlefieldOf(0).Count(x => x.FaceDown));
    }

    [Fact]
    public void Geralf_adds_up_the_exiled_creatures_power()
    {
        var game = Start();
        var geralf = Enter(game, "Stitcher Geralf");
        foreach (var player in new[] { P0, P1 })
        {
            var id = Put(game, Bear, player, Zone.Library);
            var library = game.State.Player(player).Library;
            game.Emit(new LibraryShuffled(player, library.Remove(id).Insert(0, id)));
        }
        Mana(game, (Color.Blue, 3));
        Activate(game, geralf);

        var zombie = Assert.Single(game.BattlefieldOf(0), x => x.Card.Subtypes.Contains("Zombie") && x.IsToken);
        Assert.Equal(4, Power(game, zombie.Id));
        Assert.Equal(2, game.State.Objects.Values.Count(x => x.Zone == Zone.Exile));
    }

    [Fact]
    public void Gatta_and_luzzu_turn_damage_into_counters()
    {
        var game = Start();
        var bear = Put(game, Bear, P0);
        var theirs = Put(game, Bear, P1);
        Enter(game, "Gatta and Luzzu");
        game.DealDamage(theirs, TargetRef.Of(bear), 3, combat: false);
        Settle(game);

        Assert.Equal((3, 0), (game.State.Object(bear).CountersOf("+1/+1"), game.State.Object(bear).Damage));
    }

    [Theory]
    [InlineData(12, false)]
    [InlineData(13, true)]
    public void The_glass_cast_heart_needs_thirteen_blood_tokens(int blood, bool payable)
    {
        var game = Start();
        var heart = Enter(game, "Glass-Cast Heart");
        var before = game.BattlefieldOf(0).Count(x => x.Card.Subtypes.Contains("Blood"));
        for (var n = before; n < blood; n++)
            game.CreateToken(new MTGRulesIR.Model.TokenSpec(Predefined: "Blood"), P0);
        Mana(game, (Color.Black, 2));
        game.Emit(new PriorityGiven(P0));
        var last = game.LegalActions(P0).OfType<ActivateAbility>().LastOrDefault(x => x.Source == heart);
        if (last is not null)
            game.Take(last, P0);
        Settle(game);

        Assert.Equal(payable ? 7 : 20, game.P1().Life);
        if (payable)
            Assert.Equal(33, game.P0().Life);
    }

    [Theory]
    [InlineData(2, true)]
    [InlineData(1, false)]
    public void Surveyors_scope_needs_two_more_lands(int theirs, bool finds)
    {
        var game = Start();
        for (var n = 0; n < theirs; n++)
            Put(game, Cards.Basic("Plains"), P1);
        var scope = Enter(game, "Surveyor's Scope");
        Activate(game, scope);

        Assert.Equal(finds ? 1 : 0, game.BattlefieldOf(0).Count(x => x.Card.Name == "Forest" && !x.Tapped));
    }

    [Fact]
    public void Subtlety_puts_a_creature_spell_into_its_owners_library()
    {
        var game = Start();
        var spell = Put(game, Bear, P1, Zone.Hand);
        game.Emit(new TurnBegan(2, P1));
        game.Emit(new ManaAdded(P1, Color.Green, 2));
        game.Emit(new StepBegan(Step.Main1, P1));
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == spell), P1);
        Assert.Equal(Zone.Stack, game.State.Object(spell).Zone);
        Enter(game, "Subtlety");

        Assert.Contains(spell, game.P1().Library);
        Assert.Empty(game.BattlefieldOf(1));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Borderland_explorer_searches_only_for_those_who_discarded(bool discards, int found)
    {
        var game = Start(new Eager(yes: true), new Eager(yes: discards));
        Put(game, Bear, P0, Zone.Hand);
        Put(game, Bear, P1, Zone.Hand);
        Enter(game, "Borderland Explorer");

        Assert.Equal(1, game.P0().Hand.Count(x => game.State.Object(x).Card.Name == "Forest"));
        Assert.Equal(found, game.P1().Hand.Count(x => game.State.Object(x).Card.Name == "Plains"));
    }

    [Theory]
    [InlineData(2, 1)]
    [InlineData(1, 0)]
    public void Smugglers_share_looks_at_lands_even_when_nothing_was_drawn(int lands, int treasures)
    {
        var game = Start();
        Enter(game, "Smuggler's Share");
        for (var n = 0; n < lands; n++)
            Put(game, Cards.Basic("Plains"), P1);
        var hand = game.P0().Hand.Count;
        To(game, Step.End, P1);

        Assert.Equal(treasures, game.BattlefieldOf(0).Count(x => x.Card.Name.Contains("Treasure")));
        Assert.Equal(hand, game.P0().Hand.Count);
    }

    [Fact]
    public void Will_kenrith_discounts_the_target_players_spells_until_your_next_turn()
    {
        var game = Start();
        var will = Put(game, Cards.Named("Will Kenrith"), P0);
        game.Emit(new CountersChanged(will, "loyalty", 4));
        var hand = game.P0().Hand.Count;
        Activate(game, will, 1);
        Assert.Equal(hand + 2, game.P0().Hand.Count);
        var bolt = Put(game, Cards.Named("Bottle-Cap Blast"), P0, Zone.Hand);
        Mana(game, (Color.Red, 3));
        game.Emit(new PriorityGiven(P0));
        Assert.Contains(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == bolt);
    }

    /// <summary>The unit's other permanents see a turn of each player go by with everything they offer taken, and nothing throws.</summary>
    [Theory]
    [MemberData(nameof(Permanents))]
    public void The_units_permanents_play_two_turns(string name)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 40)), Cards.DeckOf("B", (Cards.Basic("Plains"), 40)), new GreedyAgent(), new PassiveAgent(), 3);
        for (var n = 0; n < 10; n++)
            Put(game, Cards.Basic(new[] { "Plains", "Island", "Swamp", "Mountain", "Forest" }[n % 5]), P0);
        Put(game, Bear, P0);
        Put(game, Bear, P1);
        Put(game, Bear, P1, Zone.Graveyard);
        var card = Put(game, Cards.Named(name), P0);
        game.PlayTurn(P0);
        game.PlayTurn(P1);
        Assert.NotNull(game.State.Object(card));
    }

    public static TheoryData<string> Permanents => [
        "Halsin, Emerald Archdruid", "Kynaios and Tiro of Meletis", "Lost Monarch of Ifnir", "Shelob, Dread Weaver", "Azra Bladeseeker", "Mirko, Obsessive Theorist", "Havoc Eater",
        "Ajani, Nacatl Pariah // Ajani, Nacatl Avenger", "Belbe, Corrupted Observer", "Dauthi Voidwalker", "Jeleva, Nephalia's Scourge", "Green Slime", "Bag of Devouring", "Wreck Hunter",
        "Vikya, Scorching Stalwart", "Livio, Oathsworn Sentinel", "Kadena's Silencer", "Lynde, Cheerful Tormentor", "Lockjaw, Slobbering Teleporter", "Batroc the Leaper",
        "Pia Nalaar, Chief Mechanic", "Overseer of Vault 76", "Tayam, Luminous Enigma", "Chaos Defiler"];
}
