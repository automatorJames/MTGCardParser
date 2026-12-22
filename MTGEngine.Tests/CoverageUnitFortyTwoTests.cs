using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Coverage unit 42: what fought, what was cast, and what a token does to the player it enchants.</summary>
public sealed class CoverageUnitFortyTwoTests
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
    [InlineData(true, 3)]
    [InlineData(false, 0)]
    public void Rootha_makes_an_elemental_as_big_as_the_biggest_spell(bool cast, int size)
    {
        var game = Start(new Eager(face: true));
        Put(game, Named("Rootha, Mastering the Moment"), P0);
        if (cast)
        {
            Spell(game, "Lightning Bolt", (Color.Red, 1));
            Spell(game, "Welcome the Dead", (Color.Black, 6));
        }
        size = cast ? Named("Welcome the Dead").ManaCost.ManaValue : 0;
        game.Emit(new StepBegan(Step.BeginCombat, P0));
        Settle(game);
        var made = Tokens(game, 0).Where(x => Is(game, x.Id, "Elemental")).ToList();
        Assert.Equal(cast ? 1 : 0, made.Count);
        if (cast)
            Assert.Equal((size, true, true), (Power(game, made[0].Id), Has(game, made[0].Id, "Flying"), Has(game, made[0].Id, "Haste")));
    }

    [Theory]
    [InlineData(2, 0, true)]
    [InlineData(1, 0, false)]
    [InlineData(2, 1, false)]
    public void Lavabrink_floodgates_open_at_three(int doom, int option, bool open)
    {
        var game = Start(new Eager(option: option), new Eager(option: option));
        var gates = Put(game, Named("Lavabrink Floodgates"), P0);
        game.Emit(new CountersChanged(gates, "doom", doom));
        var bear = Put(game, Bear, P0);
        game.Emit(new TurnBegan(2, P1));
        game.Emit(new StepBegan(Step.Upkeep, P1));
        Settle(game);
        Assert.Equal(open ? Zone.Graveyard : Zone.Battlefield, In(game, gates));
        Assert.Equal(open ? Zone.Graveyard : Zone.Battlefield, In(game, bear));
        if (!open)
            Assert.Equal(doom + (option == 0 ? 1 : -1), Counters(game, gates, "doom"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Kuroki_offers_a_bargain(bool accepted)
    {
        var game = Start(new Eager(face: true), new Eager(yes: accepted));
        var kuroki = Put(game, Named("Kuroki, Thief of Talents"), P0);
        EmptyHand(game, P1);
        var bolt = Put(game, Bolt, P1, Zone.Hand);
        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);
        Assert.Equal(accepted ? 0 : 2, Counters(game, kuroki));
        Assert.Equal(accepted ? Zone.Graveyard : Zone.Hand, In(game, bolt));
        Assert.Equal(accepted ? 17 : 20, Life(game, P1));
        Assert.Equal(accepted ? 4 : 1, game.State.Player(P1).Hand.Count);
    }

    [Theory]
    [InlineData(2, true)]
    [InlineData(3, false)]
    public void Boxing_ring_matches_the_weights(int theirs, bool fight)
    {
        var game = Start();
        var ring = Put(game, Named("Boxing Ring"), P0);
        var other = Put(game, Creature("Ogre", 1, 5, "Ogre") with { ManaCost = ManaCost.Parse($"{{{theirs}}}") }, P1);
        Settle(game);
        Mana(game, (Color.Green, 2));
        var bear = Put(game, Bear with { ManaCost = ManaCost.Parse("{2}") }, P0, Zone.Hand);
        Cast(game, bear);
        Assert.Equal(fight ? 2 : 0, game.State.Object(other).Damage);
        game.Emit(new PriorityGiven(P0));
        Assert.Equal(fight, game.LegalActions(P0).OfType<ActivateAbility>().Any(x => x.Source == ring));
    }

    [Theory]
    [InlineData(true, 20)]
    [InlineData(false, 18)]
    public void Enchanters_bane_burns_or_breaks(bool sacrifice, int life)
    {
        var game = Start(new Eager(yes: sacrifice), new Eager(yes: sacrifice));
        Put(game, Named("Enchanter's Bane"), P1);
        var cursed = Put(game, Rock("Glow", 2, "Enchantment"), P0);
        // The only other enchantment is the bane itself: aimed at the opponent's.
        game.Emit(new TurnBegan(2, P1));
        game.Emit(new StepBegan(Step.End, P1));
        Settle(game);
        var hitOther = In(game, cursed) == Zone.Graveyard || Life(game, P0) < 20;
        Assert.True(hitOther);
        Assert.Equal((sacrifice ? Zone.Graveyard : Zone.Battlefield, life), (In(game, cursed), Life(game, P0)));
    }

    [Fact]
    public void Communal_brewing_shares_and_strengthens()
    {
        var game = Start();
        var before = game.State.Player(P1).Hand.Count;
        var brewing = Enter(game, "Communal Brewing");
        Assert.Equal(before + 1, game.State.Player(P1).Hand.Count);
        Assert.Equal(2, Counters(game, brewing, "ingredient"));
        Mana(game, (Color.Green, 2));
        var bear = Put(game, Bear with { ManaCost = ManaCost.Parse("{2}") }, P0, Zone.Hand);
        Cast(game, bear);
        Assert.Equal(2, Counters(game, bear));
    }

    [Fact]
    public void Communal_brewing_alone_starts_with_one()
    {
        var game = Start();
        Put(game, Named("Leyline of Sanctity"), P1);
        var (mine, theirs) = (Hand(game), game.State.Player(P1).Hand.Count);
        var brewing = Enter(game, "Communal Brewing");
        Assert.Equal((mine, theirs, 1), (Hand(game), game.State.Player(P1).Hand.Count, Counters(game, brewing, "ingredient")));
    }

    [Fact]
    public void Jared_counts_each_ones_colors()
    {
        var game = Start();
        var jared = Put(game, Named("Jared Carthalion"), P0);
        game.Emit(new CountersChanged(jared, "loyalty", 9));
        var plain = Put(game, Cards.Vanilla("Golem", "{1}", 1, 1, "Golem"), P0);
        var gold = Put(game, Cards.Vanilla("Chimera", "{R}{G}{W}", 1, 1, "Chimera"), P0);
        Activate(game, jared, 1);
        Assert.Equal((0, 3), (Counters(game, plain), Counters(game, gold)));
    }

    [Theory]
    [InlineData("{W}{U}{B}{R}{G}", 2)]
    [InlineData("{R}{G}", 0)]
    public void Jared_rewards_all_colors(string cost, int treasures)
    {
        var game = Start();
        var jared = Put(game, Named("Jared Carthalion"), P0);
        game.Emit(new CountersChanged(jared, "loyalty", 9));
        var card = Put(game, Cards.Vanilla("Chimera", cost, 1, 1, "Chimera"), P0, Zone.Graveyard);
        // (A creature for the −3, so that the −6 is the third of them.)
        Put(game, Bear, P1);
        var hand = Hand(game);
        Activate(game, jared, 2);
        Assert.Equal(Zone.Hand, In(game, card));
        Assert.Equal((hand + (treasures > 0 ? 2 : 1), treasures), (Hand(game), Tokens(game, 0).Count));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Struggle_for_project_purity_takes_a_side(int side)
    {
        var game = Start(new Eager(option: side));
        Enter(game, "Struggle for Project Purity");
        var (mine, theirs) = (Hand(game), game.State.Player(P1).Hand.Count);
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);
        Assert.Equal((mine + 1 - side, theirs + 1 - side), (Hand(game), game.State.Player(P1).Hand.Count));
        var pair = new[] { Put(game, Bear, P1), Put(game, Bear, P1) };
        game.Emit(new TurnBegan(2, P1));
        game.Emit(new AttackersDeclared(P1, [.. pair], pair.ToImmutableDictionary(x => x, _ => TargetRef.Of(P0))));
        Settle(game);
        Assert.Equal(side == 1 ? 4 : 0, game.State.Player(P1).CountersOf("rad"));
    }

    [Fact]
    public void Selenias_curse_doubles_what_is_lost()
    {
        var game = Start();
        var selenia = Put(game, Named("Selenia, the Cursed Heart"), P0);
        game.MoveToZone(selenia, Zone.Graveyard, P0);
        Settle(game);
        var curse = Tokens(game, 0).Single();
        Assert.Equal((P1, true, true), (curse.AttachedToPlayer, Is(game, curse.Id, "Aura"), Is(game, curse.Id, "Curse")));
        Hit(game, Put(game, Bear, P0), P1, 2);
        Hit(game, Put(game, Bear, P1), P0, 2);
        Assert.Equal((16, 18), (Life(game, P1), Life(game, P0)));
    }

    [Fact]
    public void Slippery_bogbonder_gathers_counters()
    {
        var game = Start();
        var donors = new[] { Put(game, Bear, P0), Put(game, Bear, P0) };
        game.Emit(new CountersChanged(donors[0], "+1/+1", 2));
        game.Emit(new CountersChanged(donors[1], "flying", 1));
        var before = donors.Sum(x => Counters(game, x));
        var bonder = Enter(game, "Slippery Bogbonder");
        var holder = game.State.Battlefield.Single(x => Counters(game, x.Id, "hexproof") == 1);
        Assert.Equal((2, 1), (Counters(game, holder.Id), Counters(game, holder.Id, "flying")));
        Assert.Equal(2, donors.Append(bonder).Sum(x => Counters(game, x)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Zagorka_buys_peace_with_land(bool taken)
    {
        var game = Start(new Eager(), new Eager(yes: taken));
        Put(game, Named("Zagorka, Mother of Sanctum"), P0);
        var bear = Put(game, Bear, P1);
        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);
        Assert.Equal((1, taken ? 1 : 0), (Tokens(game, 0).Count, Tokens(game, 1).Count));
        var land = Tokens(game, 0).Single();
        Assert.Equal(("Sanctum", true, true), (land.Card.Name, land.Tapped, Is(game, land.Id, "Land")));
        game.Emit(new TurnBegan(2, P1));
        Assert.Equal(!taken, MayAttack(game, bear, TargetRef.Of(P0)));
    }

    static bool MayAttack(Game game, ObjectId id, TargetRef at) =>
        !Characteristics.Of(game.State, game.State.Object(id)).Cant("Attack")
        && !(bool)typeof(Game).GetMethod("AttackForbidden", Hidden).Invoke(game, [Characteristics.Of(game.State, game.State.Object(id)), id, null, (TargetRef?)at]);

    [Fact]
    public void Ozox_comes_back_through_jumblebones()
    {
        var game = Start();
        var ozox = Put(game, Named("Ozox, the Clattering King"), P0);
        game.MoveToZone(ozox, Zone.Graveyard, P0);
        Settle(game);
        var bones = Tokens(game, 0).Single();
        Assert.Equal(("Jumblebones", 2, true), (bones.Card.Name, Power(game, bones.Id), Now(game, bones.Id).Cant("Block")));
        game.MoveToZone(bones.Id, Zone.Graveyard, P0);
        Settle(game);
        Assert.Equal(Zone.Hand, In(game, ozox));
    }

    [Theory]
    [InlineData(2, 0, 3)]
    [InlineData(0, 2, 3)]
    [InlineData(0, 0, 7)]
    public void Dargo_is_cheaper_for_what_was_sacrificed(int now, int before, int mana)
    {
        var game = Start();
        for (var i = 0; i < before; i++)
            game.Sacrifice(P0, Put(game, Bear, P0));
        // A land sacrificed is neither artifact nor creature.
        game.Sacrifice(P0, Put(game, Cards.Basic("Forest"), P0));
        for (var i = 0; i < now; i++)
            Put(game, Bear, P0);
        var dargo = Put(game, Named("Dargo, the Shipwrecker"), P0, Zone.Hand);
        Mana(game, (Color.Red, mana));
        Cast(game, dargo);
        Assert.Equal((Zone.Battlefield, 0), (In(game, dargo), game.State.Player(P0).Pool.Total));
        Assert.Equal(0, On(game, P0, x => x.Card.Name == Bear.Name));
    }

    // "Costs {2} less for each creature sacrificed this way" had never made it cheaper: eight mana, or nothing.
    [Theory]
    [InlineData(4, 0, true)]
    [InlineData(3, 2, true)]
    [InlineData(3, 1, false)]
    public void Torgaar_is_cheaper_for_each_creature_given_up(int bears, int swamps, bool cast)
    {
        var game = Start();
        for (var i = 0; i < bears; i++)
            Put(game, Bear, P0);
        var torgaar = Put(game, Named("Torgaar, Famine Incarnate"), P0, Zone.Hand);
        if (bears == 4)
            Mana(game, (Color.Black, 2));
        else
            for (var i = 0; i < swamps; i++)
                Put(game, Cards.Basic("Swamp"), P0);
        game.Emit(new PriorityGiven(P0));
        Assert.Equal(cast, game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == torgaar));
        if (!cast)
            return;
        Cast(game, torgaar);
        Assert.Equal(Zone.Battlefield, In(game, torgaar));
        Assert.Equal(0, On(game, P0, x => x.Card.Name == Bear.Name));
    }

    // A Treasure pays for the spell or is given up for it, not both.
    [Theory]
    [InlineData(3, false)]
    [InlineData(4, true)]
    public void Dargo_counts_a_treasure_once(int treasures, bool cast)
    {
        var game = Start();
        for (var i = 0; i < treasures; i++)
            Interpreter.Execute(new CreateTokens(new TokenSpec(Predefined: "Treasure"), new Fixed(1)), new EffectContext(game, P0, null, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)));
        var dargo = Put(game, Named("Dargo, the Shipwrecker"), P0, Zone.Hand);
        game.Emit(new PriorityGiven(P0));
        Assert.Equal(cast, game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == dargo));
        if (cast)
            Cast(game, dargo);
        Assert.Equal(cast ? Zone.Battlefield : Zone.Hand, In(game, dargo));
    }

    [Theory]
    [InlineData("Creature", "Creature", true)]
    [InlineData("Creature", "Artifact Creature", false)]
    public void Demonic_covenant_ends_on_a_matching_pair(string first, string second, bool ends)
    {
        var game = Start();
        var covenant = Put(game, Named("Demonic Covenant"), P0);
        var cards = new[] { first, second }.Select(x => Put(game, Rock("Card", 2, x.Split(' ')), P0, Zone.Library)).ToArray();
        OnTop(game, P0, cards);
        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);
        var demon = Tokens(game, 0).Single();
        Assert.Equal((5, true), (Power(game, demon.Id), Has(game, demon.Id, "Flying")));
        Assert.All(cards, x => Assert.Equal(Zone.Graveyard, In(game, x)));
        Assert.Equal(ends ? Zone.Graveyard : Zone.Battlefield, In(game, covenant));
    }
}
