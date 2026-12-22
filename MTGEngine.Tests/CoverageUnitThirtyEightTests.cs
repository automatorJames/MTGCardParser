using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Coverage unit 38: splice onto any instant or sorcery, tokens of named cards, and spells for the damage dealt.</summary>
public sealed class CoverageUnitThirtyEightTests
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

    static int Life(Game game, PlayerId player) => game.State.Player(player).Life;

    [Theory]
    [InlineData(3, true)]
    [InlineData(2, false)]
    public void Glamdring_casts_for_the_damage(int damage, bool casts)
    {
        var game = Start();
        var bear = Put(game, Bear, P0);
        Wear(game, "Glamdring", P0, bear);
        var spell = Put(game, Named("Welcome the Dead"), P0, Zone.Hand);
        var charm = Put(game, Named("Splicer's Skill"), P0, Zone.Hand);
        Hit(game, bear, P1, damage);
        // The dearer costs four, the other three.
        Assert.Equal(Zone.Hand, In(game, spell));
        Assert.Equal(casts ? Zone.Graveyard : Zone.Hand, In(game, charm));
    }

    [Fact]
    public void Counterpoint_counters_and_casts_as_much()
    {
        var game = Start();
        var bear = Put(game, Bear, P0, Zone.Graveyard);
        var dragon = Put(game, Named("Shivan Dragon"), P0, Zone.Graveyard);
        var theirs = Put(game, Creature("Ogre", 3, 3, "Ogre"), P1, Zone.Hand);
        game.Emit(new TurnBegan(2, P1));
        game.Emit(new StepBegan(Step.Main1, P1));
        game.Emit(new ManaAdded(P1, Color.Green, 2));
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == theirs), P1);
        Spell(game, "Counterpoint", (Color.Blue, 4), (Color.Black, 1));
        Assert.Equal((Zone.Graveyard, Zone.Battlefield, Zone.Graveyard), (In(game, theirs), In(game, bear), In(game, dragon)));
    }

    [Theory]
    [InlineData("Everdream", 3)]
    [InlineData("Splicer's Skill", 4)]
    public void Splice_goes_onto_any_instant(string name, int cost)
    {
        var game = Start();
        var splice = Put(game, Named(name), P0, Zone.Hand);
        var bolt = Put(game, Bolt, P0, Zone.Hand);
        Put(game, Bear, P1);
        var hand = Hand(game);
        Mana(game, (Color.Red, 1), (Color.Blue, cost - 1), (Color.White, 1));
        Cast(game, bolt);
        Assert.Equal(Zone.Hand, In(game, splice));
        Assert.Equal(name == "Everdream" ? hand : hand - 1, Hand(game));
        Assert.Equal(name == "Everdream" ? 0 : 1, On(game, P0, x => x.Card.Subtypes.Contains("Golem")));
    }

    [Fact]
    public void Splice_onto_arcane_stays_there()
    {
        var game = Start();
        Put(game, Named("Glacial Ray"), P0, Zone.Hand);
        var bolt = Put(game, Bolt, P0, Zone.Hand);
        Mana(game, (Color.Red, 5));
        Cast(game, bolt);
        Assert.Equal(4, game.State.Player(P0).Pool.Total);
    }

    [Fact]
    public void Welcome_the_dead_counts_hand_and_library()
    {
        var game = Start();
        game.MoveToZone(Put(game, Bear, P0, Zone.Library), Zone.Graveyard, P0);
        game.MoveToZone(Put(game, Bear, P0), Zone.Graveyard, P0);
        Spell(game, "Welcome the Dead", (Color.Black, 4));
        // The one milled and the one discarded; not the one that died, nor the spell itself.
        Assert.Equal(2, On(game, P0, x => x.Card.Subtypes.Contains("Zombie") && x.Tapped));
        Assert.Equal(18, Life(game, P0));
    }

    [Theory]
    [InlineData(20, 1)]
    [InlineData(5, 0)]
    public void Great_unclean_one_plagues_the_weaker(int life, int tokens)
    {
        var game = Start();
        Put(game, Named("Great Unclean One"), P0);
        if (life < 20)
            game.Emit(new LifeChanged(P0, life - 20, "lose"));
        To(game, Step.End, P0);
        Assert.Equal(18, Life(game, P1));
        Assert.Equal(tokens, On(game, P0, x => x.IsToken && x.Card.Subtypes.Contains("Demon")));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Dr_eggman_makes_them_choose(int choice)
    {
        var game = Start(null, new Eager(option: choice));
        Put(game, Named("Dr. Eggman"), P0);
        var car = Put(game, Cards.Vanilla("Car", "{2}", 2, 2, "Vehicle"), P0, Zone.Hand);
        Put(game, Bear, P1, Zone.Hand);
        var (hand, theirs) = (Hand(game), game.State.Player(P1).Hand.Count);
        To(game, Step.End, P0);
        Assert.Equal(theirs - (choice == 0 ? 1 : 0), game.State.Player(P1).Hand.Count);
        Assert.Equal(choice == 0 ? Zone.Hand : Zone.Battlefield, In(game, car));
        Assert.Equal(hand + 1 - choice, Hand(game));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Khorvaths_fury_refills_or_burns(int option)
    {
        var game = Start(new Eager(option: option));
        for (var i = 0; i < 2; i++)
        {
            Put(game, Bear, P0, Zone.Hand);
            Put(game, Bear, P1, Zone.Hand);
        }
        var (mine, theirs) = (Hand(game), game.State.Player(P1).Hand.Count);
        Spell(game, "Khorvath's Fury", (Color.Red, 5));
        if (option == 0)
            Assert.Equal((mine + 1, theirs + 1, 20, 20), (Hand(game), game.State.Player(P1).Hand.Count, Life(game, P0), Life(game, P1)));
        else
            Assert.Equal((mine, theirs, 20 - mine, 20 - theirs), (Hand(game), game.State.Player(P1).Hand.Count, Life(game, P0), Life(game, P1)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Pirs_whim_fetches_or_breaks(int option)
    {
        var game = Start(new Eager(option: option));
        var (mine, theirs) = (Put(game, Named("Shuko"), P0), Put(game, Named("Shuko"), P1));
        Spell(game, "Pir's Whim", (Color.Green, 4));
        foreach (var (player, thing) in new[] { (P0, mine), (P1, theirs) })
        {
            Assert.Equal(option == 0 ? 1 : 0, On(game, player, x => x.Card.IsLand && x.Tapped));
            Assert.Equal(option == 0 ? Zone.Battlefield : Zone.Graveyard, In(game, thing));
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Thomils_lord_wants_feeding(bool fed)
    {
        var game = Start();
        var thomil = Put(game, Named("Thomil, the Destroyer"), P0);
        Turn(game, thomil, "5");
        var lord = game.State.Battlefield.Single(x => x.IsToken && x.Card.Name.Equals("Lord of the Pit", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(7, Power(game, lord.Id));
        Assert.True(Has(game, lord.Id, "Flying") && Has(game, lord.Id, "Trample"));
        Assert.Equal(7, lord.ManaValue);
        var bear = fed ? Put(game, Bear, P0) : default;
        To(game, Step.Upkeep, P0);
        Assert.Equal(fed ? 20 : 13, Life(game, P0));
        if (fed)
            Assert.Equal(Zone.Graveyard, In(game, bear));
        Assert.Equal(Zone.Battlefield, In(game, lord.Id));
    }

    [Fact]
    public void Nivea_becomes_akroma()
    {
        var game = Start();
        var nivea = Put(game, Named("Nivea, Beloved Battlemage"), P0);
        Mana(game, (Color.White, 8));
        Activate(game, nivea);
        var akroma = game.State.Battlefield.Single(x => x.IsToken);
        foreach (var keyword in new[] { "Flying", "First strike", "Vigilance", "Trample", "Haste" })
            Assert.True(Now(game, akroma.Id).HasKeyword(keyword), keyword);
        Assert.True(Has(game, akroma.Id, "ProtectionFromBlack") && Has(game, akroma.Id, "ProtectionFromRed"));
        Assert.Equal((6, 8), (Power(game, akroma.Id), akroma.ManaValue));
        Assert.Contains("Legendary", akroma.Card.Supertypes);
    }

    [Theory]
    [InlineData("Greensleeves", "2", 3)]
    [InlineData("Worzel, the Protector", "8", 1)]
    [InlineData("Feroz, Ulgrotha's Warden", "7", 6)]
    public void Named_tokens_have_their_mana_value(string name, string change, int value)
    {
        var game = Start();
        var walker = Put(game, Named(name), P0);
        game.Emit(new CountersChanged(walker, "loyalty", 10));
        Turn(game, walker, change);
        Assert.NotEmpty(Tokens(game, 0));
        Assert.All(Tokens(game, 0), x => Assert.Equal(value, x.ManaValue));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Bane_draws_or_brings_one_no_tougher(bool allows)
    {
        var game = Start(null, new Eager(yes: allows));
        Put(game, Named("Bane, Lord of Darkness"), P0);
        var dying = Put(game, Creature("Ogre", 1, 3, "Ogre"), P0);
        var (fits, big) = (Put(game, Creature("Elf", 1, 3, "Elf"), P0, Zone.Hand), Put(game, Creature("Giant", 1, 4, "Giant"), P0, Zone.Hand));
        var hand = Hand(game);
        game.MoveToZone(dying, Zone.Graveyard, P0);
        Settle(game);
        Assert.Equal(allows ? hand + 1 : hand - 1, Hand(game));
        Assert.Equal(allows ? Zone.Hand : Zone.Battlefield, In(game, fits));
        Assert.Equal(Zone.Hand, In(game, big));
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public void Krile_returns_a_creature_of_that_value(int value, bool back)
    {
        var game = Start();
        Put(game, Named("Krile Baldesion"), P0);
        var elf = Put(game, Cards.Vanilla("Elf", value == 1 ? "{G}" : "{1}{G}", 1, 1, "Elf"), P0, Zone.Graveyard);
        Put(game, Bear, P1);
        Spell(game, "Lightning Bolt", (Color.Red, 1));
        Assert.Equal(back ? Zone.Hand : Zone.Graveyard, In(game, elf));
    }

    [Fact]
    public void Take_the_bait_spares_and_goads()
    {
        var game = Start();
        var bear = Put(game, Bear, P1);
        game.Emit(new TurnBegan(2, P1));
        game.Emit(new StepBegan(Step.DeclareAttackers, P1));
        Attack(game, bear);
        Spell(game, "Take the Bait", (Color.Red, 2), (Color.White, 2));
        Assert.False(game.State.Object(bear).Tapped);
        Assert.Contains(game.State.Temporary, t => t.Target == bear && t.Restrictions?.Contains("Goaded") == true);
        Hit(game, bear, P0, 2);
        Assert.Equal(20, Life(game, P0));
        Hit(game, bear, P0, 2, false);
        Assert.Equal(18, Life(game, P0));
    }

    [Theory]
    [InlineData("Shuko", Zone.Graveyard)]
    [InlineData("Leonin Scimitar", Zone.Hand)]
    public void Vault_101_unwraps_an_equipment(string name, Zone from)
    {
        var game = Start();
        var vault = Put(game, Named("Vault 101: Birthday Party"), P0);
        Settle(game);
        var gift = Put(game, Named(name), P0, from);
        while (Counters(game, vault, "lore") < 2)
        {
            game.Emit(new CountersChanged(vault, "lore", 1));
            Settle(game);
        }
        Assert.Equal(Zone.Battlefield, In(game, gift));
        Assert.NotNull(game.State.Object(gift).AttachedTo);
    }

    [Theory]
    [InlineData(3, 1, 0)]
    [InlineData(3, 2, 1)]
    [InlineData(2, 2, 0)]
    public void Frodo_draws_once_tempted_twice(int gained, int attacks, int drawn)
    {
        var game = Start();
        var frodo = Put(game, Named("Frodo, Adventurous Hobbit"), P0);
        game.Emit(new LifeChanged(P0, gained, "gain"));
        var hand = Hand(game);
        for (var i = 0; i < attacks; i++)
            Attack(game, frodo);
        Assert.Equal(hand + drawn, Hand(game));
    }
}
