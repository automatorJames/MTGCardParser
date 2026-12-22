using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Coverage unit 20: copies, exiles you may cast from, and what each player does.</summary>
public sealed class CoverageUnitTwentyTests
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

    [Fact]
    public void Magus_balances_lands_hands_and_creatures()
    {
        var game = Start();
        EmptyHand(game, P0);
        EmptyHand(game, P1);
        var magus = Put(game, Cards.Named("Magus of the Balance"), P0);
        for (var n = 0; n < 2; n++)
            Put(game, Cards.Basic("Forest"), P0);
        for (var n = 0; n < 5; n++)
            Put(game, Cards.Basic("Plains"), P1);
        for (var n = 0; n < 3; n++)
            Put(game, Bear, P1);
        Put(game, Bear, P0);
        for (var n = 0; n < 4; n++)
            Put(game, Bolt, P1, Zone.Hand);
        Mana(game, (Color.White, 5));
        game.Emit(new PriorityGiven(P0));
        Activate(game, magus);
        foreach (var player in new[] { 0, 1 })
            Assert.Equal((2, 1), (game.BattlefieldOf(player).Count(x => x.Card.IsLand), game.BattlefieldOf(player).Count(x => x.Card.IsCreature)));
        Assert.Empty(game.P1().Hand);
    }

    [Fact]
    public void Aurora_shifter_copies_and_keeps_its_abilities()
    {
        var game = Start();
        var shifter = Put(game, Cards.Named("Aurora Shifter"), P0);
        Put(game, Creature("Giant", 5, 5), P0);
        game.Emit(new EnergyChanged(P0, 2));
        Begin(game, Step.BeginCombat);
        Assert.Equal(("Giant", 5, 0), (game.State.Object(shifter).Card.Name, Power(game, shifter), game.P0().Energy));
        Hit(game, shifter, P1, 5);
        Assert.Equal(5, game.P0().Energy);
        // It still has the ability to become another.
        Put(game, Creature("Wall", 0, 9), P0);
        Begin(game, Step.BeginCombat);
        Assert.Equal(3, game.P0().Energy);
    }

    [Fact]
    public void Curie_becomes_what_she_exiled()
    {
        var game = Start();
        var curie = Put(game, Cards.Named("Curie, Emergent Intelligence"), P0);
        var golem = Put(game, Rock("Golem", 4, "Artifact", "Creature") with { Power = 4, Toughness = 4 }, P0);
        Mana(game, (Color.Blue, 2));
        game.Emit(new PriorityGiven(P0));
        Activate(game, curie);
        Assert.Equal((Zone.Exile, "Golem"), (In(game, golem), game.State.Object(curie).Card.Name));
        var hand = game.P0().Hand.Count;
        game.Emit(new CountersChanged(curie, "+1/+1", 2));
        Hit(game, curie, P1, 6);
        Assert.Equal(hand + 4, game.P0().Hand.Count);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Protection_racket_takes_the_life_or_gives_the_card(bool pays)
    {
        var game = Start(null, new Eager(yes: pays));
        Put(game, Cards.Named("Protection Racket"), P0);
        var giant = OnLibrary(game, "Hill Giant", P0);
        Begin(game, Step.Upkeep);
        Assert.Equal(pays ? (Zone.Exile, 16) : (Zone.Hand, 20), (In(game, giant), game.P1().Life));
    }

    [Theory]
    [InlineData(2, 2)]
    [InlineData(9, 4)]
    [InlineData(0, 0)]
    public void Mortarion_pays_no_more_than_the_life_lost(int lost, int made)
    {
        var game = Start();
        Put(game, Cards.Named("Mortarion, Daemon Primarch"), P0);
        if (lost > 0)
            game.ChangeLife(P0, -lost, "test");
        Mana(game, (Color.Black, 4));
        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);
        var tokens = game.BattlefieldOf(0).Where(x => x.IsToken).ToList();
        Assert.Equal(made, tokens.Count);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Convert_to_slime_counts_what_it_destroyed(bool delirious)
    {
        var game = Start();
        var relic = Put(game, Rock("Relic", 3, "Artifact"), P1);
        var bear = Put(game, Cards.Vanilla("Two", "{2}", 2, 2), P1);
        var charm = Put(game, Rock("Charm", 1, "Enchantment"), P1);
        if (delirious)
            foreach (var type in new[] { "Artifact", "Enchantment", "Land", "Creature" })
                Put(game, Rock(type, 1, type), P0, Zone.Graveyard);
        Spell(game, "Convert to Slime", (Color.Black, 3), (Color.Green, 3));
        Assert.All(new[] { relic, bear, charm }, x => Assert.Equal(Zone.Graveyard, In(game, x)));
        var oozes = game.BattlefieldOf(0).Where(x => x.IsToken).ToList();
        Assert.Equal(delirious ? 1 : 0, oozes.Count);
        if (delirious)
            Assert.Equal(6, Power(game, oozes[0].Id));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Kefka_casts_their_card_and_they_pay(bool casts)
    {
        var game = Start(new Eager(yes: casts));
        Put(game, Cards.Named("Kefka, Dancing Mad"), P0);
        var giant = Put(game, Cards.Named("Hill Giant"), P1, Zone.Graveyard);
        Begin(game, Step.End);
        Assert.Equal(casts ? (Zone.Battlefield, 16) : (Zone.Exile, 20), (In(game, giant), game.P1().Life));
    }

    [Fact]
    public void Author_of_shadows_casts_one_with_any_mana()
    {
        var game = Start();
        var bear = Put(game, Cards.Named("Grizzly Bears"), P1, Zone.Graveyard);
        var forest = Put(game, Cards.Named("Forest"), P1, Zone.Graveyard);
        Enter(game, "Author of Shadows");
        Assert.Equal((Zone.Exile, Zone.Exile), (In(game, bear), In(game, forest)));
        game.Emit(new TurnBegan(3, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        Mana(game, (Color.Black, 2));
        Cast(game, bear);
        Assert.Equal((Zone.Battlefield, P0), (In(game, bear), game.State.Object(bear).Controller));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Winds_of_abandon_leaves_a_land_for_each(bool overloaded)
    {
        var game = Start();
        for (var n = 0; n < 3; n++)
            Put(game, Creature($"Bear {n}", 2, 2), P1);
        var mine = Put(game, Bear, P0);
        var winds = Put(game, Cards.Named("Winds of Abandon"), P0, Zone.Hand);
        Mana(game, (Color.White, 6));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == winds && x.Alternative == (overloaded ? -15 : -1)), P0);
        Settle(game);
        var lands = game.BattlefieldOf(1).Where(x => x.Card.IsLand).ToList();
        Assert.Equal(overloaded ? (0, 3) : (2, 1), (game.BattlefieldOf(1).Count(x => x.Card.IsCreature), lands.Count));
        Assert.All(lands, x => Assert.True(x.Tapped));
        Assert.Equal(Zone.Battlefield, In(game, mine));
    }

    [Fact]
    public void Wave_of_vitriol_replaces_the_nonbasics()
    {
        var game = Start();
        var axe = Put(game, Cards.Named("Bonesplitter"), P0);
        var basic = Put(game, Cards.Basic("Plains"), P1);
        for (var n = 0; n < 2; n++)
            Put(game, Cards.Basic("Forest") with { Name = $"Odd {n}", Supertypes = [] }, P1);
        Spell(game, "Wave of Vitriol", (Color.Green, 7));
        Assert.Equal((Zone.Graveyard, Zone.Battlefield), (In(game, axe), In(game, basic)));
        Assert.Equal((3, 2), (game.BattlefieldOf(1).Count(), game.BattlefieldOf(1).Count(x => x.Tapped)));
    }

    [Theory]
    [InlineData("Hammer of Nazahn", Zone.Battlefield)]
    [InlineData("Bonesplitter", Zone.Hand)]
    public void Nazahn_puts_his_hammer_down(string name, Zone where)
    {
        var game = Start();
        var found = OnLibrary(game, name, P0);
        Enter(game, "Nazahn, Revered Bladesmith");
        Assert.Equal(where, In(game, found));
    }

    [Theory]
    [InlineData("Lightning Bolt", Zone.Exile)]
    [InlineData("Bonesplitter", Zone.Battlefield)]
    public void Scholar_recasts_from_the_graveyard(string name, Zone where)
    {
        var game = Start(new Eager(face: true));
        var card = Put(game, Cards.Named(name), P0, Zone.Graveyard);
        Enter(game, "Scholar of the Lost Trove");
        Assert.Equal(where, In(game, card));
    }

    [Theory]
    [InlineData(2, true)]
    [InlineData(3, false)]
    public void Grishnakh_takes_what_the_army_can(int power, bool taken)
    {
        var game = Start();
        var target = Put(game, Creature("Target", power, 5), P1);
        game.Emit(new Tapped(target));
        Enter(game, "Grishnákh, Brash Instigator");
        Assert.Equal((taken ? P0 : P1, !taken, taken), (game.State.Object(target).Controller, game.State.Object(target).Tapped, Has(game, target, "Haste")));
    }

    [Fact]
    public void Foray_deals_the_armys_power()
    {
        var game = Start();
        Put(game, Creature("Army", 3, 3) with { Subtypes = ["Army"] }, P0);
        var wall = Put(game, Creature("Wall", 0, 9), P1);
        Spell(game, "Foray of Orcs", (Color.Red, 4));
        Assert.Equal(5, game.State.Object(wall).Damage);
    }

    [Fact]
    public void Borg_queen_assimilates()
    {
        var game = Start();
        var giant = Put(game, Cards.Named("Hill Giant"), P1, Zone.Graveyard);
        Enter(game, "Borg Queen, Perfection Manifest");
        var now = Now(game, giant);
        Assert.Equal((Zone.Battlefield, P0, 1, true), (In(game, giant), game.State.Object(giant).Controller, Counters(game, giant), now.Types.Contains("Artifact")));
        Assert.Equal(["Borg"], now.Subtypes);
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(3, true)]
    public void Ixhel_takes_from_the_corrupted(int poison, bool taken)
    {
        var game = Start();
        Put(game, Cards.Named("Ixhel, Scion of Atraxa"), P0);
        game.Emit(new PoisonChanged(P1, poison));
        var bear = OnLibrary(game, "Grizzly Bears", P1);
        Begin(game, Step.End);
        Assert.Equal(taken ? Zone.Exile : Zone.Library, In(game, bear));
        if (!taken)
            return;
        Assert.True(game.State.Object(bear).FaceDown);
        game.Emit(new TurnBegan(3, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        Mana(game, (Color.Black, 2));
        Cast(game, bear);
        Assert.Equal(Zone.Battlefield, In(game, bear));
    }

    [Fact]
    public void Arcane_lighthouse_keeps_hexproof_away_for_the_turn()
    {
        var game = Start();
        var lighthouse = Put(game, Cards.Named("Arcane Lighthouse"), P0);
        var slippery = Put(game, Cards.Named("Slippery Bogle"), P1);
        Assert.True(Has(game, slippery, "Hexproof"));
        Mana(game, (Color.White, 1));
        game.Emit(new PriorityGiven(P0));
        Activate(game, lighthouse);
        Assert.False(Has(game, slippery, "Hexproof"));
        // Given again this turn, it still can't have it.
        game.Emit(new TemporaryEffectAdded(new TemporaryEffect(slippery, 0, 0, ["Hexproof"], game.State.Turn)));
        Assert.False(Has(game, slippery, "Hexproof"));
        game.Emit(new TemporaryEffectsExpired(game.State.Turn));
        Assert.True(Has(game, slippery, "Hexproof"));
    }

    [Fact]
    public void A_poison_counter_goes_to_the_player()
    {
        var game = Start();
        var web = Put(game, Cards.Named("Decimator Web"), P0);
        Mana(game, (Color.Black, 4));
        game.Emit(new PriorityGiven(P0));
        Activate(game, web);
        Assert.Equal((18, 1), (game.P1().Life, game.P1().Poison));
        var glowing = Put(game, Cards.Named("Glowing One"), P0);
        Hit(game, glowing, P1, 2);
        Assert.Equal(4, game.P1().Counters.GetValueOrDefault("rad"));
        Assert.Equal(0, game.State.Object(glowing).CountersOf("rad"));
    }

    [Fact]
    public void Veterans_voice_taps_one_and_pumps_another()
    {
        var game = Start(new Eager(face: true));
        var host = Put(game, Bear, P0);
        var other = Put(game, Bear, P0);
        var voice = Put(game, Cards.Named("Veteran's Voice"), P0);
        game.Emit(new Attached(voice, host));
        game.Emit(new PriorityGiven(P0));
        Activate(game, voice);
        Assert.True(game.State.Object(host).Tapped);
        Assert.Equal((2, 4), (Power(game, host), Power(game, other)));
        // Tapped now, it can't be done again.
        Assert.DoesNotContain(game.LegalActions(P0), x => x is ActivateAbility { } again && again.Source == voice);
    }
}
