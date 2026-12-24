using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Coverage unit 43: counters put again elsewhere, copies attached, the monarch, and what an ability put in.</summary>
public sealed class CoverageUnitFortyThreeTests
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

    /// <summary>Picks what has the name given whenever it can, and pays or not as told.</summary>
    sealed class Fed(string name, bool yes = true) : IDecisionMaker
    {
        readonly Eager _else = new(yes);

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseTargets targets && targets.Candidates.Where(x => x.IsObject && state.Object(x.Object.Value)?.Card.Name == name).ToList() is { Count: > 0 } named
                ? DecisionResponse.Of(named.Take(1)) : _else.Decide(state, decision);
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

    [Fact]
    public void Kodama_doesnt_chain_off_its_own()
    {
        var game = Start();
        Put(game, Named("Kodama of the East Tree"), P0);
        var held = new[] { Put(game, Bear, P0, Zone.Hand), Put(game, Bear, P0, Zone.Hand) };
        var big = Put(game, Creature("Colossus", 9, 9) with { ManaCost = ManaCost.Parse("{9}") }, P0, Zone.Hand);
        var played = Put(game, Bear, P0, Zone.Hand);
        game.MoveToZone(played, Zone.Battlefield, P0);
        Settle(game);
        Assert.Equal(1, held.Count(x => In(game, x) == Zone.Battlefield));
        Assert.Equal(Zone.Hand, In(game, big));
    }

    // Two of them: each asks only of its own.
    [Fact]
    public void Two_kodamas_answer_each_other()
    {
        var game = Start();
        Put(game, Named("Kodama of the East Tree"), P0);
        Put(game, Named("Kodama of the East Tree") with { Supertypes = [] }, P0);
        var held = Enumerable.Range(0, 6).Select(_ => Put(game, Bear, P0, Zone.Hand)).ToList();
        game.MoveToZone(held[0], Zone.Battlefield, P0);
        Settle(game);
        Assert.Equal(6, held.Count(x => In(game, x) == Zone.Battlefield));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Knights_of_the_black_rose_avenge_the_crown(bool reigning)
    {
        var game = Start();
        Put(game, Named("Knights of the Black Rose"), P0);
        if (reigning)
            game.Emit(new BecameMonarch(P0));
        game.Emit(new TurnBegan(game.State.Turn + 1, P1, false));
        game.Emit(new TurnBeganWith([], game.State.Monarch));
        if (!reigning)
            game.Emit(new BecameMonarch(P0));
        var (mine, theirs) = (Life(game, P0), Life(game, P1));
        game.Emit(new BecameMonarch(P1));
        Settle(game);
        Assert.Equal(reigning ? (mine + 2, theirs - 2) : (mine, theirs), (Life(game, P0), Life(game, P1)));
    }

    [Fact]
    public void Garland_keeps_what_the_crown_costs_them()
    {
        var game = Start(new Eager(face: true));
        var bear = Put(game, Bear, P1);
        Enter(game, "Garland, Royal Kidnapper");
        Assert.Equal(P1, game.State.Monarch);
        Assert.Equal(P0, game.State.Object(bear).Controller);
        Assert.Equal(4, Power(game, bear));
        game.Emit(new BecameMonarch(P0));
        Settle(game);
        Assert.Equal(P1, game.State.Object(bear).Controller);
    }

    [Fact]
    public void The_red_terror_grows_once_for_all_a_source_deals()
    {
        var game = Start();
        var terror = Put(game, Named("The Red Terror"), P0);
        var red = Put(game, Cards.Vanilla("Imp", "{R}", 1, 1, "Imp"), P0);
        Put(game, Bear, P0);
        var bears = new[] { Put(game, Bear, P1), Put(game, Bear, P1) };
        game.Emit(new DamageDealt(red, TargetRef.Of(bears[0]), 1, false));
        game.Emit(new DamageDealt(red, TargetRef.Of(bears[1]), 1, false));
        game.Emit(new DamageDealt(red, TargetRef.Of(P1), 1, false));
        Settle(game);
        Assert.Equal(1, Counters(game, terror));
        Hit(game, Put(game, Bear, P0), P1, 1);
        Settle(game);
        Assert.Equal(1, Counters(game, terror));
        Hit(game, red, P1, 1);
        Settle(game);
        Assert.Equal(2, Counters(game, terror));
    }

    [Theory]
    [InlineData("Spider", false, true)]
    [InlineData("Spider", true, true)]
    [InlineData("Bear", false, false)]
    public void Shelob_wraps_what_her_spiders_bit(string type, bool spiderDies, bool food)
    {
        var game = Start();
        Put(game, Named("Shelob, Child of Ungoliant"), P0);
        var biter = Put(game, Creature("Biter", 1, 1, type), P0);
        var prey = Put(game, Creature("Elk", 3, 3, "Elk"), P1);
        game.Emit(new DamageDealt(biter, TargetRef.Of(prey), 1, true));
        if (spiderDies)
            game.MoveToZone(biter, Zone.Graveyard);
        game.MoveToZone(prey, Zone.Graveyard);
        Settle(game);
        Assert.Equal(food ? 1 : 0, Tokens(game, 0).Count);
        if (!food)
            return;
        var snack = Tokens(game, 0).Single();
        Assert.Equal(("Elk", true, true, false), (snack.Card.Name, Is(game, snack.Id, "Artifact"), Is(game, snack.Id, "Food"), Is(game, snack.Id, "Creature")));
        var life = Life(game, P0);
        Use(game, snack.Id, (Color.Green, 2));
        Assert.Equal(life + 3, Life(game, P0));
    }

    [Fact]
    public void Stangg_brings_a_twin_dressed_alike()
    {
        var game = Start();
        var stangg = Put(game, Named("Stangg, Echo Warrior"), P0);
        Wear(game, "Rancor", P0, stangg);
        Wear(game, "Bonesplitter", P0, stangg);
        Attack(game, stangg);
        Settle(game);
        var twin = Tokens(game, 0).Single(x => x.Card.Name == "Stangg Twin");
        Assert.Equal((true, true, 7), (twin.Attacking, twin.Tapped, Power(game, twin.Id)));
        Assert.Equal(3, Tokens(game, 0).Count);
        Assert.Equal(7, Power(game, stangg));
        Begin(game, Step.End, P0);
        Settle(game);
        Assert.Empty(Tokens(game, 0));
        Assert.Equal(7, Power(game, stangg));
    }

    [Fact]
    public void Arna_doubles_what_they_wear()
    {
        var game = Start();
        Put(game, Named("Arna Kennerüd, Skycaptain"), P0);
        var bear = Put(game, Bear, P0);
        Wear(game, "Bonesplitter", P0, bear);
        game.Emit(new CountersChanged(bear, "+1/+1", 2));
        var plain = Put(game, Bear, P0);
        Attack(game, bear, plain);
        Settle(game);
        Assert.Equal((4, 10), (Counters(game, bear), Power(game, bear)));
        Assert.Equal((1, 2), (Tokens(game, 0).Count, Power(game, plain)));
    }

    [Theory]
    [InlineData("Human", 3, 0, 0)]
    [InlineData("Bear", 2, 1, 0)]
    [InlineData("Bear", 3, 1, 1)]
    public void Henry_wu_learns_from_the_exploited(string type, int power, int cards, int treasures)
    {
        var game = Start(new Fed("Fodder"));
        var fodder = Put(game, Creature("Fodder", power, 1, type), P0);
        var hand = Hand(game);
        Enter(game, "Henry Wu, InGen Geneticist");
        Assert.Equal((true, false), (Has(game, Put(game, Creature("Clerk", 1, 1, "Human"), P0), "Exploit"), Has(game, Put(game, Bear, P0), "Exploit")));
        Assert.Equal(Zone.Graveyard, In(game, fodder));
        Assert.Equal((hand + cards, treasures), (Hand(game), Tokens(game, 0).Count));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Silumgar_scavenger_hurries_when_fed(bool exploits)
    {
        var game = Start(new Fed("Fodder", exploits));
        var fodder = Put(game, Creature("Fodder", 1, 1), P0);
        var scavenger = Enter(game, "Silumgar Scavenger");
        if (!exploits)
        {
            game.MoveToZone(fodder, Zone.Graveyard);
            Settle(game);
        }
        Assert.Equal((1, exploits), (Counters(game, scavenger), Has(game, scavenger, "Haste")));
    }

    [Fact]
    public void Denry_klin_shares_every_kind()
    {
        var game = Start(new Eager(option: 1));
        var denry = Put(game, Named("Denry Klin, Editor in Chief"), P0, Zone.Hand);
        game.MoveToZone(denry, Zone.Battlefield, P0);
        Settle(game);
        // ("A nontoken creature you control", not "another": he sees himself enter and gets as many again.)
        Assert.Equal(2, Counters(game, denry, "first strike"));
        game.Emit(new CountersChanged(denry, "+1/+1", 2));
        var bear = Put(game, Bear, P0, Zone.Hand);
        game.MoveToZone(bear, Zone.Battlefield, P0);
        Settle(game);
        Assert.Equal((2, 2), (Counters(game, bear), Counters(game, bear, "first strike")));
        Assert.Equal((2, 2), (Counters(game, denry), Counters(game, denry, "first strike")));
    }

    [Theory]
    [InlineData("Bear", 0, 3)]
    [InlineData("Kree", 0, 0)]
    [InlineData("Bear", 1, 0)]
    public void Captain_marvel_takes_the_same(string type, int by, int counters)
    {
        var game = Start();
        var marvel = Put(game, Named("Captain Marvel, Apex Avenger"), P0);
        var bear = Put(game, Creature("Pal", 2, 2, type), P0);
        game.Emit(new CountersChanged(bear, "+1/+1", 3, new PlayerId(by)));
        Settle(game);
        Assert.Equal(counters, Counters(game, marvel));
        game.Emit(new CountersChanged(marvel, "flying", 1, P0));
        Settle(game);
        Assert.Equal(1, Counters(game, marvel, "flying"));
    }

    [Fact]
    public void Bold_plagiarist_copies_their_counters()
    {
        var game = Start();
        var thief = Put(game, Named("Bold Plagiarist"), P0);
        game.Emit(new CountersChanged(Put(game, Bear, P1), "+1/+1", 2, P1));
        game.Emit(new CountersChanged(Put(game, Bear, P1), "trample", 1, P1));
        game.Emit(new CountersChanged(Put(game, Bear, P1), "+1/+1", 5, P0));
        game.Emit(new CountersChanged(Put(game, Bear, P0), "+1/+1", 5, P0));
        Settle(game);
        Assert.Equal((2, 1), (Counters(game, thief), Counters(game, thief, "trample")));
    }

    [Fact]
    public void Rinoa_brings_back_one_attacker_with_wings()
    {
        var game = Start();
        Put(game, Named("Rinoa, Angel Wing"), P0);
        var bears = new[] { Put(game, Bear, P0), Put(game, Bear, P0) };
        var home = Put(game, Bear, P0);
        game.MoveToZone(home, Zone.Graveyard);
        Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, home));
        Attack(game, bears);
        Settle(game);
        foreach (var bear in bears)
            game.MoveToZone(bear, Zone.Graveyard);
        Settle(game);
        var back = Assert.Single(bears, x => In(game, x) == Zone.Battlefield);
        Assert.Equal((true, 1), (game.State.Object(back).Tapped, Counters(game, back, "flying")));
    }

    [Fact]
    public void Wan_shi_tong_shelves_and_spirits_come()
    {
        var game = Start();
        Put(game, Named("Wan Shi Tong, All-Knowing"), P0);
        // His own ability shelves one of theirs.
        var shelved = Put(game, Bear, P1);
        Settle(game);
        Assert.Equal((Zone.Library, 2), (In(game, shelved), Tokens(game, 0).Count));
        var bear = Put(game, Bear, P1);
        foreach (var card in new[] { Put(game, Bear, P1, Zone.Graveyard), Put(game, Bear, P1, Zone.Graveyard) })
            game.MoveToZone(card, Zone.Library);
        Settle(game);
        var spirits = Tokens(game, 0);
        Assert.Equal(4, spirits.Count);
        Assert.False(CanBlock(game, spirits[0].Id, bear));
    }

    [Fact]
    public void Mjolnir_counts_the_tapped()
    {
        var game = Start();
        var bear = Put(game, Bear, P0);
        Wear(game, "Mjölnir, Storm Hammer", P0, bear);
        var target = Put(game, Bear, P1);
        game.Tap(Put(game, Bear, P1));
        var life = Life(game, P1);
        Attack(game, bear);
        Assert.Equal((true, 1, life - 2), (game.State.Object(target).Tapped || Counters(game, target, "stun") == 1, On(game, P1, x => x.CountersOf("stun") == 1), Life(game, P1)));
    }

    [Theory]
    [InlineData("Dwarf", true, false)]
    [InlineData("Elf", false, true)]
    [InlineData("Bear", false, false)]
    public void Doors_of_durin_open_for_friends(string friend, bool trample, bool hexproof)
    {
        var game = Start();
        Put(game, Named("Doors of Durin"), P0);
        var walker = Put(game, Creature("Walker", 1, 1, friend), P0);
        var guests = Enumerable.Range(0, 3).Select(_ => Put(game, Bear, P0, Zone.Library)).ToArray();
        OnTop(game, P0, guests);
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        Attack(game, walker);
        Settle(game);
        var guest = Assert.Single(game.State.Battlefield, x => x.Controller == P0 && x.Card.Name == Bear.Name);
        Assert.Equal((true, true, trample, hexproof), (guest.Tapped, guest.Attacking, Has(game, guest.Id, "Trample"), Has(game, guest.Id, "Hexproof")));
    }

    // They choose which of their own goes.
    [Fact]
    public void Bladegriff_prototype_lets_them_choose()
    {
        var game = Start(null, new Fed("Pawn"));
        var griff = Put(game, Named("Bladegriff Prototype"), P0);
        var queen = Put(game, Creature("Queen", 9, 9), P1);
        var pawn = Put(game, Creature("Pawn", 1, 1), P1);
        Hit(game, griff, P1, 3);
        Settle(game);
        Assert.Equal((Zone.Battlefield, Zone.Graveyard), (In(game, queen), In(game, pawn)));
    }

    [Fact]
    public void Sentinel_tower_counts_up()
    {
        var game = Start(new Eager(face: true));
        Put(game, Named("Sentinel Tower"), P0);
        var life = Life(game, P1);
        Spell(game, "Divination", (Color.Blue, 3));
        Assert.Equal(life - 1, Life(game, P1));
        Spell(game, "Divination", (Color.Blue, 3));
        Assert.Equal(life - 3, Life(game, P1));
        Mana(game, (Color.Green, 2));
        Cast(game, Put(game, Bear, P0, Zone.Hand));
        Assert.Equal(life - 3, Life(game, P1));
        Spell(game, "Divination", (Color.Blue, 3));
        Assert.Equal(life - 6, Life(game, P1));
        game.Emit(new TurnBegan(game.State.Turn + 1, P1, false));
        Spell(game, "Lightning Bolt", (Color.Red, 1));
        Assert.Equal(life - 9, Life(game, P1));
    }

    [Fact]
    public void Amzu_grows_an_insect_by_the_greatest_that_left()
    {
        var game = Start();
        Put(game, Named("Amzu, Swarm's Hunger"), P0);
        var cards = new[] { Put(game, Bear, P0, Zone.Graveyard), Put(game, Rock("Slab", 5, "Artifact"), P0, Zone.Graveyard) };
        foreach (var card in cards)
            game.MoveToZone(card, Zone.Exile);
        Settle(game);
        Assert.Equal(5, Counters(game, Tokens(game, 0).Single().Id));
        game.MoveToZone(Put(game, Bear, P0, Zone.Graveyard), Zone.Exile);
        Settle(game);
        Assert.Single(Tokens(game, 0));
    }

    [Fact]
    public void Primo_makes_a_fractal_of_the_damage()
    {
        var game = Start();
        var primo = Put(game, Named("Primo, the Unbounded"), P0);
        game.Emit(new CountersChanged(primo, "+1/+1", 4));
        game.Emit(new DamageDealt(primo, TargetRef.Of(P1), 4, true));
        game.Emit(new DamageDealt(Put(game, Bear, P0), TargetRef.Of(P1), 2, true));
        Settle(game);
        var fractal = Tokens(game, 0).Single();
        Assert.Equal(4, Power(game, fractal.Id));
    }

    [Fact]
    public void Kitesail_skirmisher_lifts_a_fellow_attacker()
    {
        var game = Start();
        var skirmisher = Put(game, Named("Kitesail Skirmisher"), P0);
        var (with, home) = (Put(game, Bear, P0), Put(game, Bear, P0));
        Attack(game, skirmisher, with);
        Settle(game);
        Assert.Equal((true, false), (Has(game, with, "Flying"), Has(game, home, "Flying")));
    }

    [Fact]
    public void Hero_of_bretagard_counts_what_you_exile()
    {
        var game = Start(new Eager(face: true));
        var hero = Put(game, Named("Hero of Bretagard"), P0);
        Put(game, Bear, P1);
        Spell(game, "Swords to Plowshares", (Color.White, 1));
        Assert.Equal(1, Counters(game, hero));
        foreach (var card in new[] { Put(game, Bear, P0, Zone.Hand), Put(game, Bear, P0, Zone.Hand) })
            game.MoveToZone(card, Zone.Exile);
        Settle(game);
        Assert.Equal(3, Counters(game, hero));
        game.MoveToZone(Put(game, Bear, P0, Zone.Graveyard), Zone.Exile);
        game.MoveToZone(Put(game, Bear, P1), Zone.Exile);
        Settle(game);
        Assert.Equal(3, Counters(game, hero));
        game.Emit(new CountersChanged(hero, "+1/+1", 2));
        Assert.Equal((true, true), (Has(game, hero, "Flying"), Is(game, hero, "Angel")));
    }

    [Fact]
    public void Urianger_plays_what_he_drew_for_less()
    {
        var game = Start();
        var urianger = Put(game, Named("Urianger Augurelt"), P0);
        var golem = Put(game, Rock("Golem", 4, "Artifact", "Creature"), P0, Zone.Exile);
        Link(game, urianger, golem);
        var other = Put(game, Rock("Idol", 4, "Artifact"), P0, Zone.Hand);
        Assert.False(CanCast(game, golem));
        Activate(game, urianger, Uses(game, urianger).Count - 1);
        Settle(game);
        Assert.Equal((2, 4), (Cost(game, golem), Cost(game, other)));
        var life = Life(game, P0);
        Mana(game, (Color.Blue, 2));
        Cast(game, golem);
        Assert.Equal((Zone.Battlefield, life + 2), (In(game, golem), Life(game, P0)));
    }
}
