using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Coverage unit 30: artifacts worn as equipment, what was chosen as it entered, and a mutation.</summary>
public sealed class CoverageUnitThirtyTests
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

    [Fact]
    public void Thunderwave_spares_the_chosen_one()
    {
        var spared = 0;
        for (var seed = 1; seed <= 40 && spared == 0; seed++)
        {
            var game = Seeded(seed);
            var walls = new[] { Put(game, Creature("Mine", 0, 9), P0), Put(game, Creature("Theirs", 0, 9), P1), Put(game, Creature("Another", 0, 9), P1) };
            Spell(game, "Thunderwave", (Color.Red, 4));
            var damage = walls.Select(x => game.State.Object(x).Damage).ToList();
            // 1-9 deals 3 to each, 20 deals 6 to the opponent's: only the middle row leaves one of three unhurt with 3 on the others.
            Assert.True(damage.All(x => x == 3) || damage is [0, 6, 6] || damage.Count(x => x == 3) == 2 && damage.Count(x => x == 0) == 1, string.Join(",", damage));
            if (damage.Count(x => x == 3) == 2)
                spared++;
        }
        Assert.Equal(1, spared);
    }

    [Fact]
    public void Serras_emissary_protects_from_the_chosen_type()
    {
        var game = Start();
        var (bear, theirs) = (Put(game, Bear, P0), Put(game, Bear, P1));
        var emissary = Put(game, Cards.Named("Serra's Emissary"), P0);
        game.Emit(new ChoiceRecorded(emissary, "CardType", "Instant"));
        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        game.Emit(new StepBegan(Step.Main1, P1));
        var bolt = Put(game, Bolt, P1, Zone.Hand);
        game.Emit(new ManaAdded(P1, Color.Red, 1));
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == bolt), P1);
        Settle(game);
        // Neither the player, the bear nor the angel can be its target: it hits its own side.
        Assert.Equal((20, 0, 0), (game.P0().Life, game.State.Object(bear).Damage, game.State.Object(emissary).Damage));
        Assert.True(game.P1().Life == 17 || In(game, theirs) == Zone.Graveyard);
    }

    [Fact]
    public void Revivify_adds_the_dead_to_the_roll()
    {
        var game = Start();
        var before = Put(game, Bear, P0, Zone.Graveyard);
        var dead = Enumerable.Range(0, 14).Select(_ => Put(game, Bear, P0)).ToList();
        foreach (var id in dead)
            game.MoveToZone(id, Zone.Graveyard, P0);
        // Fourteen of them: whatever the die shows is 15 or more.
        Spell(game, "Revivify", (Color.White, 3));
        Assert.All(dead, x => Assert.Equal(Zone.Battlefield, In(game, x)));
        Assert.Equal(Zone.Graveyard, In(game, before));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Lethal_throwdown_draws_for_the_modified(bool modified)
    {
        var game = Start();
        var fodder = Put(game, Creature("Fodder", 1, 1), P0);
        if (modified)
            game.Emit(new CountersChanged(fodder, "+1/+1", 1));
        var foe = Put(game, Cards.Named("Hill Giant"), P1);
        var hand = game.P0().Hand.Count;
        Spell(game, "Lethal Throwdown", (Color.Black, 1));
        Assert.Equal((Zone.Graveyard, Zone.Graveyard, hand + (modified ? 1 : 0)), (In(game, fodder), In(game, foe), game.P0().Hand.Count));
    }

    [Fact]
    public void Sanctum_prelate_forbids_the_number()
    {
        var game = Start();
        var prelate = Put(game, Cards.Named("Sanctum Prelate"), P1);
        game.Emit(new ChoiceRecorded(prelate, "Number", "1"));
        var (bolt, ring, blade, elf) = (Put(game, Bolt, P0, Zone.Hand), Put(game, Cards.Named("Sol Ring"), P0, Zone.Hand), Put(game, Rock("Two", 2, "Artifact"), P0, Zone.Hand), Put(game, Cards.Vanilla("Elf", "{G}", 1, 1, "Elf"), P0, Zone.Hand));
        Mana(game, (Color.Red, 5), (Color.Green, 5));
        game.Emit(new PriorityGiven(P0));
        var casts = game.LegalActions(P0).OfType<CastSpell>().Select(x => x.Card).ToList();
        Assert.Equal((false, false, true, true), (casts.Contains(bolt), casts.Contains(ring), casts.Contains(blade), casts.Contains(elf)));
    }

    [Fact]
    public void Dan_lewis_wears_what_he_finds()
    {
        var game = Start();
        Put(game, Cards.Named("Dan Lewis"), P0);
        var (ring, blade, golem) = (Put(game, Cards.Named("Sol Ring"), P0), Put(game, Cards.Named("Bonesplitter"), P0), Put(game, Cards.Named("Ornithopter"), P0));
        Assert.Equal((true, true, false), (Is(game, ring, "Equipment"), Is(game, ring, "Artifact"), Is(game, golem, "Equipment")));
        Mana(game, (Color.Red, 1));
        game.Take(Assert.Single(Uses(game, ring)), P0);
        Settle(game);
        var host = game.State.Object(ring).AttachedTo.Value;
        Assert.Equal(game.State.Object(host).Card.Power + 1, Traits(game, host).Power);
        // Equipping is done at sorcery speed.
        game.Emit(new StepBegan(Step.BeginCombat, P0));
        Mana(game, (Color.Red, 1));
        Assert.Empty(Uses(game, ring));
    }

    [Fact]
    public void Arterial_alchemy_arms_the_blood()
    {
        var game = Start();
        Spell(game, "Arterial Alchemy", (Color.Red, 3));
        var blood = Assert.Single(Tokens(game, 0)).Id;
        var bear = Put(game, Bear, P0);
        Assert.True(Is(game, blood, "Equipment"));
        game.Emit(new Attached(blood, bear));
        Assert.Equal(4, Traits(game, bear).Power);
    }

    [Fact]
    public void Gemcutters_pirates_equip_for_less()
    {
        var game = Start();
        Put(game, Cards.Named("Gemcutter Buccaneer"), P0);
        Settle(game);
        var treasure = Assert.Single(Tokens(game, 0)).Id;
        Assert.True(Is(game, treasure, "Equipment"));
        Mana(game, (Color.Red, 1));
        game.Take(Uses(game, treasure).First(x => x.Text.Contains("attach", StringComparison.OrdinalIgnoreCase) || x.Text.Contains("equip", StringComparison.OrdinalIgnoreCase)), P0);
        Settle(game);
        var host = game.State.Object(treasure).AttachedTo.Value;
        Assert.Equal(("Gemcutter Buccaneer", game.State.Object(host).Card.Power + 2), (game.State.Object(host).Card.Name, Traits(game, host).Power));
    }

    [Fact]
    public void Bill_ferny_sells_a_horse()
    {
        var game = Start(new Eager(option: 1));
        var horse = Put(game, Creature("Pony", 1, 1, "Horse"), P0);
        var bill = Attack(game, "Bill Ferny, Bree Swindler");
        game.Emit(new BlockersDeclared(P1, [(Put(game, Bear, P1), bill)]));
        Settle(game);
        Assert.Equal((P1, 3, false), (game.State.Object(horse).Controller, Tokens(game, 0).Count, game.State.Object(bill).Attacking));
    }

    [Fact]
    public void Hellish_rebuke_punishes_the_one_that_hits_you()
    {
        var game = Start();
        var (hitter, idle) = (Put(game, Bear, P1), Put(game, Bear, P1));
        Spell(game, "Hellish Rebuke", (Color.Black, 3));
        game.DealDamage(hitter, TargetRef.Of(P0), 2, true);
        Settle(game);
        Assert.Equal((Zone.Graveyard, Zone.Battlefield, 18, 18), (In(game, hitter), In(game, idle), game.P0().Life, game.P1().Life));
        game.Emit(new TemporaryEffectsExpired(game.State.Turn));
        game.DealDamage(idle, TargetRef.Of(P0), 2, true);
        Settle(game);
        Assert.Equal(Zone.Battlefield, In(game, idle));
    }

    [Fact]
    public void Darksteel_mutation_leaves_an_insect()
    {
        var game = Start();
        var angel = Put(game, Cards.Named("Serra Angel"), P1);
        game.Emit(new Attached(Put(game, Cards.Named("Darksteel Mutation"), P0), angel));
        var traits = Traits(game, angel);
        Assert.Equal((0, 1, false, true, true), (traits.Power, traits.Toughness, traits.HasKeyword("Flying"), traits.HasKeyword("Indestructible"), traits.IsCreature));
        Assert.Equal(["Insect"], traits.Subtypes);
        Assert.Equal(["Artifact", "Creature"], traits.Types.Order());
    }

    [Fact]
    public void Marooned_stays_tapped()
    {
        var game = Start(new PassiveAgent());
        var (stuck, free) = (Put(game, Bear, P0), Put(game, Bear, P0));
        game.Emit(new Attached(Put(game, Cards.Named("Marooned"), P1), stuck));
        game.Emit(new Tapped(stuck));
        game.Emit(new Tapped(free));
        game.PlayTurn(P0);
        Assert.Equal((true, false), (game.State.Object(stuck).Tapped, game.State.Object(free).Tapped));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Seeker_of_slaanesh_draws_an_attack(bool there)
    {
        // An opponent who would rather stay home.
        var game = Start(new PassiveAgent(), new PassiveAgent());
        if (there)
            Put(game, Cards.Named("Seeker of Slaanesh"), P0);
        Put(game, Bear, P1);
        Put(game, Bear, P1);
        game.PlayTurn(P1);
        Assert.Equal(there ? 1 : 0, game.Log.OfType<AttackersDeclared>().Sum(x => x.Attackers.Count));
    }

    [Fact]
    public void Thunderwave_can_choose_no_one()
    {
        for (var seed = 1; seed <= 40; seed++)
        {
            var game = Seeded(seed, new Eager(yes: false));
            var walls = new[] { Put(game, Creature("Mine", 0, 9), P0), Put(game, Creature("Theirs", 0, 9), P1) };
            Spell(game, "Thunderwave", (Color.Red, 4));
            Assert.Equal(game.LastDieRoll == 20 ? [0, 6] : [3, 3], walls.Select(x => game.State.Object(x).Damage));
        }
    }

    /// <summary>"Enchanted equipment has 'equipped creature has flying'": what a static has another permanent say.</summary>
    [Theory]
    [InlineData("Rune of Flight", "Flying")]
    [InlineData("Rune of Speed", "Haste")]
    [InlineData("Rune of Mortality", "Deathtouch")]
    [InlineData("Rune of Sustenance", "Lifelink")]
    [InlineData("Rune of Might", "Trample")]
    public void Runes_pass_through_the_equipment(string rune, string keyword)
    {
        var game = Start();
        var (blade, bear, other) = (Put(game, Cards.Named("Bonesplitter"), P0), Put(game, Bear, P0), Put(game, Bear, P0));
        game.Emit(new Attached(Put(game, Cards.Named(rune), P0), blade));
        Assert.False(Traits(game, bear).HasKeyword(keyword));
        game.Emit(new Attached(blade, bear));
        Assert.Equal((true, false), (Traits(game, bear).HasKeyword(keyword), Traits(game, other).HasKeyword(keyword)));
    }

    [Theory]
    [InlineData("Pirate", true)]
    [InlineData("Bear", false)]
    public void Desecrator_asks_what_was_sacrificed(string type, bool treasure)
    {
        var game = Start();
        var desecrator = Put(game, Cards.Named("Boneyard Desecrator"), P0);
        Put(game, Creature("Fodder", 1, 1, type), P0);
        Mana(game, (Color.Black, 2));
        Activate(game, desecrator);
        Assert.Equal((1, treasure ? 1 : 0), (Counters(game, desecrator), Tokens(game, 0).Count));
    }

    [Fact]
    public void Lethal_throwdown_counts_what_was_worn()
    {
        var game = Start();
        var fodder = Put(game, Creature("Fodder", 1, 1), P0);
        game.Emit(new Attached(Put(game, Cards.Named("Bonesplitter"), P0), fodder));
        Put(game, Cards.Named("Hill Giant"), P1);
        var hand = game.P0().Hand.Count;
        Spell(game, "Lethal Throwdown", (Color.Black, 1));
        Assert.Equal(hand + 1, game.P0().Hand.Count);
    }

    /// <summary>Each row happens on its own rolls only, with all of its sentences.</summary>
    [Fact]
    public void Portent_draws_only_from_fifteen()
    {
        HashSet<bool> seen = [];
        for (var seed = 1; seed <= 30; seed++)
        {
            var game = Seeded(seed);
            var hand = game.P0().Hand.Count;
            var portent = Put(game, Cards.Named("Diviner's Portent"), P0, Zone.Hand);
            Mana(game, (Color.Blue, 5));
            game.Emit(new PriorityGiven(P0));
            game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == portent), P0);
            Settle(game);
            Assert.Equal(hand + 2, game.P0().Hand.Count);
            seen.Add(game.LastDieRoll >= 15);
        }
        Assert.Equal(2, seen.Count);
    }

    [Fact]
    public void Edict_takes_from_the_chosen_opponent()
    {
        HashSet<int> seen = [];
        for (var seed = 1; seed <= 30; seed++)
        {
            var game = Seeded(seed);
            var (mine, theirs) = (Put(game, Bear, P0), Put(game, Bear, P1));
            Spell(game, "Myrkul's Edict", (Color.Black, 2));
            Assert.Equal((Zone.Battlefield, Zone.Graveyard), (In(game, mine), In(game, theirs)));
            seen.Add(game.LastDieRoll <= 9 ? 0 : game.LastDieRoll < 20 ? 1 : 2);
        }
        Assert.True(seen.Count >= 2);
    }

    [Fact]
    public void Chaos_channeler_lets_the_exiled_be_played()
    {
        for (var seed = 1; seed <= 12; seed++)
        {
            var game = Seeded(seed);
            Attack(game, "Chaos Channeler");
            var exiled = game.State.Player(P0).Exile.Count;
            Assert.Equal(game.LastDieRoll <= 9 ? 1 : game.LastDieRoll < 20 ? 2 : 3, exiled);
            game.Emit(new StepBegan(Step.Main2, P0));
            game.Emit(new PriorityGiven(P0));
            Assert.Equal(exiled, game.LegalActions(P0).OfType<PlayLand>().Count(x => In(game, x.Card) == Zone.Exile));
        }
    }

    [Fact]
    public void Song_adds_the_mana_values_and_gains_them()
    {
        HashSet<bool> seen = [];
        for (var seed = 1; seed <= 30; seed++)
        {
            var game = Seeded(seed);
            var cards = new[] { Put(game, Rock("Three", 3, "Artifact"), P0, Zone.Graveyard), Put(game, Rock("Four", 4, "Artifact"), P0, Zone.Graveyard) };
            Spell(game, "Song of Inspiration", (Color.Green, 5));
            Assert.All(cards, x => Assert.Equal(Zone.Hand, In(game, x)));
            Assert.InRange(game.LastDieRoll, 8, 27);
            Assert.Equal(game.LastDieRoll >= 15 ? 27 : 20, game.P0().Life);
            seen.Add(game.LastDieRoll >= 15);
        }
        Assert.Equal(2, seen.Count);
    }

    [Fact]
    public void Acrobatics_returns_them_once_or_twice()
    {
        HashSet<bool> seen = [];
        for (var seed = 1; seed <= 20; seed++)
        {
            var game = Seeded(seed);
            var (bear, theirs) = (Put(game, Bear, P0), Put(game, Bear, P1));
            Spell(game, "Lae'zel's Acrobatics", (Color.White, 4));
            Assert.Equal((Zone.Exile, Zone.Battlefield), (In(game, bear), In(game, theirs)));
            var entered = game.Log.OfType<ZoneMoved>().Count(x => x.Object == bear && x.From == Zone.Exile && x.To == Zone.Battlefield);
            Assert.Equal(game.LastDieRoll >= 10 ? 1 : 0, entered);
            seen.Add(game.LastDieRoll >= 10);
            To(game, Step.End, P0);
            Assert.Equal(Zone.Battlefield, In(game, bear));
        }
        Assert.Equal(2, seen.Count);
    }

    [Fact]
    public void Journey_grows_a_wolf_by_the_creatures_found()
    {
        var wolves = 0;
        for (var seed = 1; seed <= 25; seed++)
        {
            var game = Seeded(seed);
            var journey = Put(game, Cards.Named("Journey to the Lost City"), P0);
            OnTop(game, P0, [Put(game, Bear, P0, Zone.Library), Put(game, Bear, P0, Zone.Library), Put(game, Cards.Basic("Forest"), P0, Zone.Library), Put(game, Cards.Named("Sol Ring"), P0, Zone.Library)]);
            To(game, Step.Upkeep, P0);
            if (game.LastDieRoll is >= 10 and < 20)
            {
                var wolf = Assert.Single(Tokens(game, 0));
                Assert.Equal((2, 4), (Counters(game, wolf.Id), Power(game, wolf.Id)));
                wolves++;
            }
            else if (game.LastDieRoll == 20)
                Assert.Equal((Zone.Graveyard, 4), (In(game, journey), game.BattlefieldOf(0).Count()));
            else
                Assert.Equal((0, 1), (Tokens(game, 0).Count, game.BattlefieldOf(0).Count(x => x.Card.IsLand)));
        }
        Assert.True(wolves > 0);
    }

    [Theory]
    [InlineData("Jubilant Skybonder", 2)]
    [InlineData("Callaphe, Beloved of the Sea", 1)]
    public void Granted_taxes_are_charged(string name, int more)
    {
        var game = Start();
        Put(game, Cards.Named("Serra Angel"), P1);
        Put(game, Cards.Named(name), P1);
        var bolt = Put(game, Bolt, P0, Zone.Hand);
        Mana(game, (Color.Red, 5));
        Cast(game, bolt);
        // Theirs first: a creature of theirs is what it hit, for the tax on top.
        Assert.Equal((20, 20, 5 - 1 - more), (game.P0().Life, game.P1().Life, game.P0().Pool.Total));
    }

    [Fact]
    public void Kirins_wearer_keeps_you_in_the_game()
    {
        var game = Start();
        var (kirin, bear) = (Put(game, Cards.Named("Cloudsteel Kirin"), P0), Put(game, Bear, P0));
        game.Emit(new Attached(kirin, bear));
        Hit(game, Put(game, Bear, P1), P0, 25);
        Assert.Equal((-5, true), (game.P0().Life, game.State.PlayersInGame.Contains(P0)));
        Assert.True(Traits(game, bear).HasKeyword("Flying"));
    }

    [Fact]
    public void Nerd_rage_keeps_the_hand()
    {
        var game = Start(new PassiveAgent());
        var bear = Put(game, Bear, P0);
        game.Emit(new Attached(Put(game, Cards.Named("Nerd Rage"), P0), bear));
        for (var i = 0; i < 12; i++)
            Put(game, Bear, P0, Zone.Hand);
        var hand = game.P0().Hand.Count;
        game.PlayTurn(P0);
        Assert.True(game.P0().Hand.Count >= hand);
    }
}
