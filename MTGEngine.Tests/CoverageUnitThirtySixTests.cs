using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Coverage unit 36: what was turned face up, what was milled, and who is no longer goaded.</summary>
public sealed class CoverageUnitThirtySixTests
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

    static void Link(Game game, ObjectId source, ObjectId card) => game.Emit(new ExiledWith(new ExileLink(source, game.State.Object(source).ZoneChangeCount, card, game.State.Object(card).ZoneChangeCount)));

    static int Hand(Game game) => game.State.Player(P0).Hand.Count;

    static bool CanCast(Game game, ObjectId card)
    {
        game.Emit(new PriorityGiven(P0));
        return game.LegalActions(P0).Any(x => x is CastSpell cast && cast.Card == card);
    }

    static ObjectId Wear(Game game, string name, PlayerId owner, ObjectId host)
    {
        var id = Put(game, Cards.Named(name), owner);
        game.Emit(new Attached(id, host));
        return id;
    }

    static ObjectId Marked(Game game, CardDefinition card, PlayerId owner, string counter)
    {
        var id = Put(game, card, owner, Zone.Exile);
        game.Emit(new CountersChanged(id, counter, 1));
        return id;
    }

    static CardDefinition Named(string name) => Cards.Named(name);

    static int On(Game game, PlayerId player, Func<GameObject, bool> which) => game.State.Battlefield.Count(x => x.Controller == player && which(x));

    [Fact]
    public void Trazyn_has_what_the_artifacts_in_your_graveyard_can_do()
    {
        var game = Start(new Eager(face: true));
        var trazyn = Put(game, Named("Trazyn the Infinite"), P0);
        var other = Put(game, Named("Rod of Ruin"), P1, Zone.Graveyard);
        Mana(game, (Color.Green, 3));
        game.Emit(new PriorityGiven(P0));
        Assert.DoesNotContain(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == trazyn);
        Put(game, Named("Rod of Ruin"), P0, Zone.Graveyard);
        Activate(game, trazyn);
        // The one ability there is a rod in his own graveyard for: one damage, to the player.
        Assert.Equal(19, game.State.Player(P1).Life);
        Assert.Equal(Zone.Graveyard, In(game, other));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Kaust_draws_for_what_was_turned_up(bool turned, int drawn)
    {
        var game = Start();
        Put(game, Named("Kaust, Eyes of the Glade"), P0);
        var bear = Put(game, Bear, P0);
        if (turned)
        {
            game.Emit(new TurnedFace(bear, true));
            game.Emit(new TurnedFace(bear, false));
        }
        var hand = Hand(game);
        Hit(game, bear, P1, 2);
        Assert.Equal(hand + drawn, Hand(game));
    }

    [Fact]
    public void Marvel_boy_grows_for_creatures_and_power_ups()
    {
        var game = Start();
        var boy = Put(game, Named("Marvel Boy, Noh-Varr"), P0);
        Settle(game);
        var elite = Put(game, Named("Extremis Elite"), P0);
        Settle(game);
        Assert.Equal(1, Counters(game, boy));
        Mana(game, (Color.Red, 5));
        Activate(game, elite);
        Assert.Equal(2, Counters(game, boy));
        // Another kind of ability is none.
        var pinger = Put(game, Named("Prodigal Sorcerer"), P0);
        Settle(game);
        Assert.Equal(3, Counters(game, boy));
        Activate(game, pinger);
        Assert.Equal(3, Counters(game, boy));
    }

    [Theory]
    [InlineData(3, 0, 1)]
    [InlineData(2, 1, 0)]
    public void Dimir_strandcatcher_counts_cards_from_elsewhere(int elsewhere, int died, int drawn)
    {
        var game = Start();
        Put(game, Named("Dimir Strandcatcher"), P0);
        for (var i = 0; i < elsewhere; i++)
            game.MoveToZone(Put(game, Bear, P0, i == 0 ? Zone.Library : Zone.Hand), Zone.Graveyard, P0);
        for (var i = 0; i < died; i++)
            game.MoveToZone(Put(game, Bear, P0), Zone.Graveyard, P0);
        Settle(game);
        var hand = Hand(game);
        To(game, Step.End, P0);
        Assert.Equal(hand + drawn, Hand(game));
    }

    [Fact]
    public void Vault_13_brings_two_back()
    {
        var game = Start();
        ObjectId[] theirs = [Put(game, Bear, P1), Put(game, Bear, P1), Put(game, Bear, P1)];
        var vault = Put(game, Named("Vault 13: Dweller's Journey"), P0);
        Settle(game);
        foreach (var each in theirs)
            if (In(game, each) == Zone.Battlefield)
            {
                game.MoveToZone(each, Zone.Exile, P1);
                game.Emit(new ExiledWith(new ExileLink(vault, game.State.Object(vault).ZoneChangeCount, each, game.State.Object(each).ZoneChangeCount)));
            }
        game.Emit(new CountersChanged(vault, "lore", 1));
        Settle(game);
        game.Emit(new CountersChanged(vault, "lore", 1));
        Settle(game);
        Assert.Equal(2, theirs.Count(x => In(game, x) == Zone.Battlefield));
        Assert.Equal(1, theirs.Count(x => In(game, x) == Zone.Library));
        Assert.Equal(2, On(game, P1, x => x.Card.IsCreature));
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Infesting_radroach_comes_back_for_a_nonland(bool land, bool back)
    {
        var game = Start();
        var roach = Put(game, Named("Infesting Radroach"), P0, Zone.Graveyard);
        if (!land)
            for (var i = 0; i < 3; i++)
                Put(game, Bear, P1, Zone.Library);
        // (The cards put in go to the bottom or the top: the whole library, then.)
        var mill = Put(game, Named("Mind Sculpt"), P0, Zone.Hand);
        if (!land)
            foreach (var plain in game.State.Player(P1).Library.Where(x => game.State.Object(x).Card.IsLand).ToList())
                game.MoveToZone(plain, Zone.Exile, P1);
        Mana(game, (Color.Blue, 2));
        Cast(game, mill);
        Assert.Equal(back ? Zone.Hand : Zone.Graveyard, In(game, roach));
    }

    [Theory]
    [InlineData(3)]
    [InlineData(0)]
    public void Blitzwing_doubles_their_loss_or_converts(int lost)
    {
        var game = Start();
        var wing = Put(game, Named("Blitzwing, Cruel Tormentor // Blitzwing, Adaptive Assailant"), P0);
        if (lost > 0)
            Hit(game, Put(game, Bear, P0), P1, lost);
        To(game, Step.End, P0);
        Assert.Equal(20 - 2 * lost, game.State.Player(P1).Life);
        Assert.Equal(lost == 0, game.State.Object(wing).Transformed);
        game.Emit(new TurnBegan(3, P0));
        if (lost > 0)
            return;
        To(game, Step.BeginCombat, P0);
        Assert.True(Has(game, wing, "Flying") != Has(game, wing, "Indestructible"));
    }

    [Fact]
    public void Serene_sleuth_calms_them()
    {
        var game = Start();
        Put(game, Named("Serene Sleuth"), P0);
        Settle(game);
        var (one, two) = (Put(game, Bear, P0), Put(game, Bear, P0));
        Put(game, Bear, P0);
        foreach (var each in new[] { one, two })
            game.Emit(new TemporaryEffectAdded(new TemporaryEffect(each, 0, 0, [], null, Restrictions: ["MustAttack", "Goaded"])));
        var clues = On(game, P0, x => x.Card.Subtypes.Contains("Clue"));
        To(game, Step.BeginCombat, P0);
        Assert.Equal(clues + 2, On(game, P0, x => x.Card.Subtypes.Contains("Clue")));
        Assert.DoesNotContain(game.State.Temporary, x => x.Restrictions?.Contains("Goaded") == true);
    }

    [Fact]
    public void Resonance_technician_copies_a_spell_of_that_mana_value()
    {
        var game = Start(new Eager(face: true));
        var weird = Put(game, Named("Resonance Technician"), P0);
        Put(game, Named("Shuko"), P0);
        var bolt = Put(game, Bolt, P0, Zone.Hand);
        Mana(game, (Color.Red, 1));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == bolt), P0);
        Activate(game, weird);
        // The bolt and its copy.
        Assert.Equal(14, game.State.Player(P1).Life);
    }

    [Fact]
    public void Goldwardens_gambit_arms_the_rebels()
    {
        var game = Start();
        var (one, two) = (Put(game, Named("Shuko"), P0), Put(game, Named("Leonin Scimitar"), P0));
        Spell(game, "Goldwardens' Gambit", (Color.Red, 8));
        Assert.Equal(5, On(game, P0, x => x.Card.Subtypes.Contains("Rebel")));
        var hosts = new[] { one, two }.Select(x => game.State.Object(x).AttachedTo).ToList();
        Assert.DoesNotContain(null, hosts);
        Assert.Equal(2, hosts.Distinct().Count());
        Assert.True(Has(game, hosts[0].Value, "Haste"));
    }

    [Theory]
    [InlineData("self", 2)]
    [InlineData("partner", 2)]
    [InlineData("other", 0)]
    public void Donna_noble_passes_the_damage_on(string struck, int dealt)
    {
        var game = Start();
        var donna = Put(game, Named("Donna Noble"), P0);
        Settle(game);
        var partner = Put(game, Creature("Ogre", 3, 4, "Ogre"), P0);
        Settle(game);
        game.Emit(new Paired(donna, partner));
        var other = Put(game, Creature("Wall", 0, 5, "Wall"), P0);
        var foe = Put(game, Bear, P1);
        game.DealDamage(foe, TargetRef.Of(struck == "self" ? donna : struck == "partner" ? partner : other), 2, false);
        Settle(game);
        Assert.Equal(20 - dealt, game.State.Player(P1).Life);
    }

    [Fact]
    public void Planar_nexus_is_every_nonbasic_type()
    {
        var game = Start();
        var nexus = Put(game, Named("Planar Nexus"), P0);
        var types = Now(game, nexus).Subtypes;
        foreach (var each in new[] { "Desert", "Gate", "Cave", "Urza's", "Mine", "Tower", "Power-Plant" })
            Assert.Contains(each, types);
        Assert.DoesNotContain("Forest", types);
    }

    [Fact]
    public void Reckless_crew_arms_a_dwarf_each()
    {
        var game = Start();
        ObjectId[] gear = [Put(game, Named("Shuko"), P0), Put(game, Named("Leonin Scimitar"), P0)];
        Spell(game, "Reckless Crew", (Color.Red, 4));
        Assert.Equal(2, On(game, P0, x => x.Card.Subtypes.Contains("Dwarf")));
        Assert.Equal(2, gear.Select(x => game.State.Object(x).AttachedTo).Where(x => x is not null).Distinct().Count());
    }

    [Fact]
    public void X_is_how_many_are_tapped()
    {
        var game = Start();
        var starforge = Put(game, Named("Apothecary White"), P0);
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Vanilla("Loaf", "{1}", 0, 1, "Food"), P0);
        Mana(game, (Color.White, 1));
        Activate(game, starforge);
        Assert.Equal(3, On(game, P0, x => x.Card.Subtypes.Contains("Food") && x.Tapped));
        Assert.Equal(3, On(game, P0, x => x.IsToken && x.Card.Subtypes.Contains("Human")));
    }

    [Fact]
    public void X_is_how_many_counters_are_removed()
    {
        var game = Start();
        var arrows = Put(game, Named("Infused Arrows"), P0);
        game.Emit(new CountersChanged(arrows, "charge", 3));
        var had = Counters(game, arrows, "charge");
        var ogre = Put(game, Creature("Ogre", 9, 9, "Ogre"), P1);
        Activate(game, arrows);
        Assert.Equal(0, Counters(game, arrows, "charge"));
        Assert.Equal(9 - had, Power(game, ogre));
    }

    [Fact]
    public void X_is_how_many_are_sacrificed()
    {
        var game = Start();
        var angel = Put(game, Named("Copper-Leaf Angel"), P0);
        for (var i = 0; i < 2; i++)
            Put(game, Cards.Basic("Forest"), P0);
        Activate(game, angel);
        Assert.Equal(0, On(game, P0, x => x.Card.IsLand));
        Assert.Equal(2, Counters(game, angel));
    }

    [Fact]
    public void X_is_how_many_are_revealed_or_exiled()
    {
        var game = Start();
        var martyr = Put(game, Named("Martyr of Ashes"), P0);
        for (var i = 0; i < 2; i++)
            Put(game, Bolt, P0, Zone.Hand);
        var ogre = Put(game, Creature("Ogre", 2, 5, "Ogre"), P1);
        Mana(game, (Color.Green, 2));
        Activate(game, martyr);
        Assert.Equal(2, game.State.Object(ogre).Damage);
        var hand = Put(game, Named("Taigam, Sidisi's Hand"), P0);
        for (var i = 0; i < 2; i++)
            Put(game, Bear, P0, Zone.Graveyard);
        var cards = game.State.Player(P0).Graveyard.Count;
        Mana(game, (Color.Black, 1));
        var giant = Put(game, Creature("Giant", 20, 20, "Giant"), P1);
        game.MoveToZone(ogre, Zone.Exile, P1);
        Activate(game, hand);
        Assert.Empty(game.State.Player(P0).Graveyard);
        Assert.Equal(20 - cards, Power(game, giant));
    }

    [Fact]
    public void Helios_one_destroys_what_the_energy_is_worth()
    {
        var game = Start();
        var helios = Put(game, Named("HELIOS One"), P0);
        game.Emit(new EnergyChanged(P0, 5));
        var bear = Put(game, Bear, P1);
        Mana(game, (Color.Green, 3));
        Activate(game, helios, 1);
        Assert.Equal(Zone.Graveyard, In(game, bear));
        Assert.Equal(3, game.State.Player(P0).Energy);
    }
}
