using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Coverage unit 44: spells cast for life, goads that last, exile until a new monarch, and what costs loyalty.</summary>
public sealed class CoverageUnitFortyFourTests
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

    static IEnumerable<CastSpell> Casts(Game game, ObjectId card)
    {
        game.Emit(new PriorityGiven(P0));
        return game.LegalActions(P0).OfType<CastSpell>().Where(x => x.Card == card);
    }

    static ObjectId Top(Game game, CardDefinition card, PlayerId of)
    {
        var id = Put(game, card, of, Zone.Library);
        game.Emit(new LibraryShuffled(of, game.State.Player(of).Library.Remove(id).Insert(0, id)));
        return id;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Palace_jailer_holds_a_creature_until_an_opponent_is_the_monarch(bool leaves)
    {
        var game = Start();
        var held = Put(game, Bear, P1);
        var striker = Put(game, Creature("Striker", 1, 1), P1);
        var jailer = Enter(game, "Palace Jailer");
        Assert.Equal(P0, game.State.Monarch);
        var jailed = In(game, held) == Zone.Exile ? held : striker;
        var other = jailed == held ? striker : held;
        Assert.Equal(Zone.Exile, In(game, jailed));
        if (leaves)
            game.MoveToZone(jailer, Zone.Graveyard, P0);
        Settle(game);
        Assert.Equal(Zone.Exile, In(game, jailed));
        game.PlayTurn(P1);
        Assert.Contains(game.Log.OfType<AttackersDeclared>(), x => x.Attackers.Contains(other));
        Assert.Equal(P1, game.State.Monarch);
        Assert.Equal(Zone.Battlefield, In(game, jailed));
        Assert.Equal(P1, game.State.Object(jailed).Controller);
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 1)]
    public void Myriad_landscape_finds_lands_that_share_a_type(bool same, int found)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", same ? [(Cards.Basic("Forest"), 40)] : [(Cards.Named("Divination"), 40)]), Cards.DeckOf("B", (Cards.Basic("Plains"), 40)), new Eager(), new Eager(), 0);
        game.Emit(new TurnBegan(1, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        if (!same)
        {
            Top(game, Cards.Basic("Island"), P0);
            Top(game, Cards.Basic("Swamp"), P0);
        }
        var landscape = Put(game, Cards.Named("Myriad Landscape"), P0);
        game.Emit(new Untapped(landscape));
        Mana(game, (Color.Green, 2));
        Activate(game, landscape, game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == landscape).ToList().FindIndex(x => x.Text.Contains("earch")) is >= 0 and var nth ? nth : 0);
        Assert.Equal(Zone.Graveyard, In(game, landscape));
        Assert.Equal(found, game.BattlefieldOf(0).Count(x => x.Card.IsLand && x.Tapped));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Vislor_is_goaded_only_while_they_have_it(bool given)
    {
        var game = Start(new Eager(given));
        var vislor = Enter(game, "Vislor Turlough");
        Assert.Equal(given ? P1 : P0, game.State.Object(vislor).Controller);
        Assert.Equal(given, Characteristics.Of(game.State, game.State.Object(vislor)).Has("Goaded"));
        if (!given)
            return;
        // Longer than a goad's usual time.
        foreach (var turn in Enumerable.Range(2, 4))
            game.Emit(new TurnBegan(turn, turn % 2 == 0 ? P1 : P0));
        Assert.True(Characteristics.Of(game.State, game.State.Object(vislor)).Has("Goaded"));
        game.Emit(new ControlChanged(vislor, P0));
        Assert.False(Characteristics.Of(game.State, game.State.Object(vislor)).Has("Goaded"));
    }

    [Fact]
    public void Goldberry_takes_one_of_each_kind_she_has_none_of()
    {
        var game = Start(new Fed("Test Bear"));
        var goldberry = Put(game, Named("Goldberry, River-Daughter"), P0);
        var bear = Put(game, Bear, P0);
        game.Emit(new CountersChanged(bear, "+1/+1", 3));
        game.Emit(new CountersChanged(bear, "charge", 2));
        game.Emit(new CountersChanged(bear, "stun", 1));
        game.Emit(new CountersChanged(goldberry, "charge", 1));
        Activate(game, goldberry);
        Assert.Equal((2, 2, 0), (Counters(game, bear), Counters(game, bear, "charge"), Counters(game, bear, "stun")));
        Assert.Equal((1, 1, 1), (Counters(game, goldberry), Counters(game, goldberry, "charge"), Counters(game, goldberry, "stun")));
    }

    [Fact]
    public void Sanctifier_exiles_what_is_black_or_red()
    {
        var game = Start();
        Enter(game, "Sanctifier en-Vec");
        var red = Put(game, Cards.Vanilla("Goblin", "{R}", 1, 1, "Goblin"), P1);
        var green = Put(game, Bear, P1);
        game.MoveToZone(red, Zone.Graveyard, P1);
        game.MoveToZone(green, Zone.Graveyard, P1);
        Assert.Equal((Zone.Exile, Zone.Graveyard), (In(game, red), In(game, green)));
        var held = Put(game, Cards.Named("Murder"), P0, Zone.Hand);
        game.MoveToZone(held, Zone.Graveyard, P0);
        Assert.Equal(Zone.Exile, In(game, held));
        var bolt = Put(game, Bolt, P0, Zone.Hand);
        Mana(game, (Color.Red, 1));
        Cast(game, bolt);
        Assert.Equal(Zone.Exile, In(game, bolt));
    }

    [Theory]
    [InlineData(1, 3, 1, 1)]
    [InlineData(1, 1, 0, 1)]
    [InlineData(0, 2, 2, 0)]
    public void Alms_collector_shares_a_draw_of_several(int who, int count, int mine, int theirs)
    {
        var game = Start();
        Enter(game, "Alms Collector");
        var (a, b) = (game.P0().Hand.Count, game.P1().Hand.Count);
        game.Draw(new PlayerId(who), count);
        Settle(game);
        Assert.Equal((mine, theirs), (game.P0().Hand.Count - a, game.P1().Hand.Count - b));
    }

    [Theory]
    [InlineData(false, 22)]
    [InlineData(true, 20)]
    public void First_contact_is_first_only_once(bool another, int life)
    {
        var game = Start();
        if (another)
        {
            var opt = Put(game, Named("Opt"), P0, Zone.Hand);
            Mana(game, (Color.Blue, 1));
            Cast(game, opt);
        }
        var hand = game.P0().Hand.Count;
        Spell(game, "First Contact", (Color.Green, 2));
        Assert.Equal(life, game.P0().Life);
        Assert.Equal(hand + 1, game.P0().Hand.Count);
        Assert.Equal(3, game.P0().Graveyard.Count(x => game.State.Object(x).Card.IsLand));
    }

    [Fact]
    public void Swift_reconfiguration_leaves_a_vehicle_to_crew()
    {
        var game = Start(new Fed("Test Bear"));
        var bear = Put(game, Bear, P0);
        var pilot = Put(game, Creature("Pilot", 5, 5), P0);
        Spell(game, "Swift Reconfiguration", (Color.White, 1));
        var traits = Characteristics.Of(game.State, game.State.Object(bear));
        Assert.Equal(["Artifact"], traits.Types);
        Assert.Contains("Vehicle", traits.Subtypes);
        Assert.False(traits.IsCreature);
        Activate(game, bear);
        Assert.True(Characteristics.Of(game.State, game.State.Object(bear)).IsCreature);
        Assert.True(game.State.Object(pilot).Tapped);
        Assert.Equal(2, Power(game, bear));
    }

    [Fact]
    public void Captain_america_throws_what_is_attached()
    {
        var game = Start(new Eager(face: true));
        var cap = Put(game, Named("Captain America, First Avenger"), P0);
        var axe = Put(game, Named("Haunted Plate Mail"), P0);
        Mana(game, (Color.White, 3));
        game.Emit(new PriorityGiven(P0));
        Assert.DoesNotContain(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == cap);
        game.Emit(new Attached(axe, cap));
        Activate(game, cap);
        Assert.Null(game.State.Object(axe).AttachedTo);
        Assert.Equal(4, game.Log.OfType<DamageDealt>().Where(x => x.Source == cap).Sum(x => x.Amount));
        Assert.True(game.P1().Life < 20);
    }

    /// <summary>Attacks a planeswalker with everything, or the player.</summary>
    sealed class Strikes(bool walker) : IDecisionMaker
    {
        readonly Eager _rest = new();

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseAttackers attack ? new DecisionResponse(Attacks: attack.Candidates.Select(x => (x, attack.Defenders.First(d => d.IsObject == walker))).ToImmutableList()) : _rest.Decide(state, decision);
    }

    [Theory]
    [InlineData(true, 1, true)]
    [InlineData(true, 0, false)]
    [InlineData(false, 0, true)]
    public void Onakke_taxes_attacks_on_your_planeswalkers(bool walker, int mana, bool attacks)
    {
        var game = Start(second: new Strikes(walker));
        Put(game, Named("Onakke Oathkeeper"), P0);
        var ajani = Put(game, Named("Ajani Goldmane"), P0);
        var bear = Put(game, Bear, P1);
        if (mana > 0)
            Put(game, Cards.Basic("Plains"), P1);
        foreach (var land in game.P1().Hand.ToList())
            game.MoveToZone(land, Zone.Graveyard, P1);
        Top(game, Named("Divination"), P1);
        game.PlayTurn(P1);
        Assert.Equal(attacks, game.Log.OfType<AttackersDeclared>().Any(x => x.Attackers.Contains(bear)));
        if (attacks)
            Assert.Equal(walker ? TargetRef.Of(ajani) : TargetRef.Of(P0), game.Log.OfType<AttackersDeclared>().Single().Targets[bear]);
        Assert.Equal(walker && attacks, game.Log.OfType<TappedForMana>().Any());
    }

    [Theory]
    [InlineData(true, 23)]
    [InlineData(false, 17)]
    public void Strong_gains_life_from_radiation(bool strong, int life)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Named("Divination"), 40)), Cards.DeckOf("B", (Cards.Basic("Plains"), 40)), new Eager(), new Eager(), 0);
        game.Emit(new TurnBegan(1, P0));
        if (strong)
            Put(game, Named("Strong, the Brutish Thespian"), P0);
        game.Emit(new PlayerCountersChanged(P0, "rad", 3));
        game.PlayTurn(P0);
        Assert.Equal((life, 0), (game.P0().Life, game.P0().CountersOf("rad")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Crabomination_emerges_from_an_artifact_only(bool artifact)
    {
        var game = Start();
        var fodder = Put(game, artifact ? Named("Mind Stone") : Bear, P0);
        var crab = Put(game, Named("Crabomination"), P0, Zone.Hand);
        Mana(game, (Color.Black, 5));
        var cast = Casts(game, crab).FirstOrDefault(x => x.Alternative != -1);
        Assert.Equal(artifact, cast is not null);
        if (cast is null)
            return;
        game.Take(cast, P0);
        Settle(game);
        Assert.Equal((Zone.Graveyard, Zone.Battlefield), (In(game, fodder), In(game, crab)));
    }

    [Theory]
    [InlineData("Haunted Plate Mail", Zone.Graveyard)]
    [InlineData("Bonesplitter", Zone.Hand)]
    public void Tetsuo_casts_what_its_equipment_allows(string equipment, Zone after)
    {
        var game = Start(new Eager(option: 1));
        var tetsuo = Put(game, Named("Tetsuo, Imperial Champion"), P0);
        game.Emit(new Attached(Put(game, Named(equipment), P0), tetsuo));
        foreach (var id in game.P0().Hand.ToList())
            game.MoveToZone(id, Zone.Library, P0);
        var spell = Put(game, Named("Divination"), P0, Zone.Hand);
        Attack(game, tetsuo);
        Assert.Equal(after, In(game, spell));
    }

    // "Whenever …, if …, choose one —": the modes were lost with the condition around them.
    [Theory]
    [InlineData(true, 0)]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Wardens_of_the_cycle_chooses_if_a_creature_died(bool died, int option)
    {
        var game = Start(new Eager(option: option));
        Put(game, Named("Wardens of the Cycle"), P0);
        var bear = Put(game, Bear, P1);
        if (died)
            game.MoveToZone(bear, Zone.Graveyard, P1);
        Settle(game);
        var (hand, life) = (game.P0().Hand.Count, game.P0().Life);
        To(game, Step.End, P0);
        Assert.Equal(died, (game.P0().Hand.Count, game.P0().Life) != (hand, life));
        Assert.Equal(died, game.Log.OfType<Triggered>().Any());
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(0, false)]
    public void Vision_answers_spells_out_of_turn(int turn, bool triggers)
    {
        var game = Start();
        var vision = Put(game, Named("Vision, Synthezoid Avenger"), P0);
        game.Emit(new TurnBegan(2, new PlayerId(turn)));
        game.Emit(new StepBegan(Step.Main1, new PlayerId(turn)));
        var bolt = Put(game, Bolt, P0, Zone.Hand);
        Mana(game, (Color.Red, 1));
        Cast(game, bolt);
        Assert.Equal(triggers, game.Log.OfType<Triggered>().Any(x => x.Item.Source == vision && x.Item.Effects.Count > 0));
    }

    [Theory]
    [InlineData(4, true)]
    [InlineData(3, false)]
    public void Thundermane_casts_the_strong_with_haste(int power, bool castable)
    {
        var game = Start();
        Put(game, Named("Thundermane Dragon"), P0);
        var top = Top(game, Creature("Brute", power, 4), P0);
        Mana(game, (Color.Green, 2));
        Assert.Equal(castable, Casts(game, top).Any());
        if (!castable)
            return;
        Cast(game, top);
        Assert.Equal(Zone.Battlefield, In(game, top));
        Assert.True(Has(game, top, "Haste"));
        var held = Put(game, Creature("Held", 4, 4), P0, Zone.Hand);
        Mana(game, (Color.Green, 2));
        Cast(game, held);
        Assert.False(Has(game, held, "Haste"));
    }

    [Theory]
    [InlineData("Bonesplitter", true)]
    [InlineData("Mind Stone", false)]
    public void Galea_attaches_the_equipment_she_casts(string name, bool castable)
    {
        var game = Start(new Fed("Test Bear"));
        Put(game, Named("Galea, Kindler of Hope"), P0);
        var bear = Put(game, Bear, P0);
        var top = OnLibrary(game, name, P0);
        Mana(game, (Color.Blue, 2));
        Assert.Equal(castable, Casts(game, top).Any());
        if (!castable)
            return;
        Cast(game, top);
        Assert.Equal(bear, game.State.Object(top).AttachedTo);
        var held = Put(game, Named(name), P0, Zone.Hand);
        Cast(game, held);
        Assert.Null(game.State.Object(held).AttachedTo);
    }

    /// <summary>Attacks with nothing and blocks with all it can.</summary>
    sealed class Blocks : IDecisionMaker
    {
        readonly Eager _rest = new();

        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseBlockers blocks => new DecisionResponse(Blocks: blocks.LegalBlocks),
            ChooseAttackers => DecisionResponse.Of(Enumerable.Empty<ObjectId>()),
            _ => _rest.Decide(state, decision),
        };
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Immortal_obligation_blocks_none_of_yours(bool duty)
    {
        var game = Start(second: new Blocks());
        var dead = Put(game, Bear, P1, Zone.Graveyard);
        Spell(game, "Immortal Obligation", (Color.White, 2));
        Put(game, Creature("Mine", 1, 1), P0);
        if (!duty)
            game.Emit(new CountersChanged(dead, "duty", -1));
        game.PlayTurn(P0);
        Assert.Equal(!duty, game.Log.OfType<BlockersDeclared>().Any(x => x.Blocks.Any(b => b.Blocker == dead)));
    }

    [Fact]
    public void Immortal_obligation_binds_while_the_counter_is_there()
    {
        var game = Start();
        var dead = Put(game, Bear, P1, Zone.Graveyard);
        Spell(game, "Immortal Obligation", (Color.White, 2));
        Assert.Equal((Zone.Battlefield, P1, 1), (In(game, dead), game.State.Object(dead).Controller, Counters(game, dead, "duty")));
        bool Goaded() => Characteristics.Of(game.State, game.State.Object(dead)).Has("Goaded");
        foreach (var turn in Enumerable.Range(2, 4))
            game.Emit(new TurnBegan(turn, turn % 2 == 0 ? P1 : P0));
        Assert.True(Goaded());
        (int Attacks, int Blocks) Turns()
        {
            var before = game.Log.Count;
            game.PlayTurn(P1);
            game.PlayTurn(P0);
            var since = game.Log.Skip(before).ToList();
            return (since.OfType<AttackersDeclared>().Count(x => x.Attackers.Contains(dead)), since.OfType<BlockersDeclared>().Count(x => x.Blocks.Any(b => b.Blocker == dead)));
        }
        Assert.Equal((0, 0), Turns());
        Assert.True(Goaded());
        game.Emit(new CountersChanged(dead, "duty", -1));
        Assert.False(Goaded());
        Assert.Equal((1, 0), Turns());
    }

    [Fact]
    public void War_games_goads_while_it_remains()
    {
        var game = Start();
        var saga = Enter(game, "The War Games");
        var tokens = game.State.Battlefield.Where(x => x.IsToken).ToList();
        Assert.Equal((3, 3), (tokens.Count(x => x.Controller == P0), tokens.Count(x => x.Controller == P1)));
        Assert.All(tokens, x => Assert.True(x.Tapped && Characteristics.Of(game.State, x).Has("Goaded")));
        foreach (var turn in Enumerable.Range(2, 4))
            game.Emit(new TurnBegan(turn, turn % 2 == 0 ? P1 : P0));
        Assert.All(tokens, x => Assert.True(Characteristics.Of(game.State, game.State.Object(x.Id)).Has("Goaded")));
        game.MoveToZone(saga, Zone.Graveyard, P0);
        Assert.All(tokens, x => Assert.False(Characteristics.Of(game.State, game.State.Object(x.Id)).Has("Goaded")));
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(1, false)]
    public void Eladamri_puts_in_the_creature_shown(int option, bool creature)
    {
        var game = Start(new Eager(option: option));
        var eladamri = Put(game, Named("Eladamri, Korvecdal"), P0);
        Put(game, Creature("Helper", 1, 1), P0);
        Put(game, Creature("Helper", 1, 1), P0);
        foreach (var id in game.P0().Hand.ToList())
            game.MoveToZone(id, Zone.Library, P0);
        var shown = option == 0 ? Put(game, Bear, P0, Zone.Hand) : Top(game, creature ? Bear : Named("Divination"), P0);
        Mana(game, (Color.Green, 1));
        Activate(game, eladamri);
        Assert.Equal(creature ? Zone.Battlefield : Zone.Library, In(game, shown));
        Assert.Equal(3, game.BattlefieldOf(0).Count(x => x.Tapped));
        // Only during your turn.
        game.Emit(new Untapped(eladamri));
        foreach (var helper in game.BattlefieldOf(0).ToList())
            game.Emit(new Untapped(helper.Id));
        Mana(game, (Color.Green, 1));
        game.Emit(new TurnBegan(2, P1));
        game.Emit(new PriorityGiven(P0));
        Assert.DoesNotContain(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == eladamri);
    }

    // Jace Beleren: +2, -1, -10.
    [Fact]
    public void Carth_adds_loyalty_to_every_activation()
    {
        var game = Start();
        Put(game, Named("Carth the Lion"), P0);
        List<ActivateAbility> Offered(ObjectId jace)
        {
            game.Emit(new PriorityGiven(P0));
            return game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == jace).ToList();
        }
        var jace = Put(game, Named("Jace Beleren"), P0);
        game.Emit(new CountersChanged(jace, "loyalty", 9 - Counters(game, jace, "loyalty")));
        Assert.Equal(3, Offered(jace).Count);
        game.Take(Offered(jace)[0], P0);
        Settle(game);
        Assert.Equal(12, Counters(game, jace, "loyalty"));
        var other = Put(game, Named("Jace Beleren") with { Supertypes = [], Name = "Other Jace" }, P0);
        game.Emit(new CountersChanged(other, "loyalty", 9 - Counters(game, other, "loyalty")));
        game.Take(Offered(other)[2], P0);
        Assert.Equal(0, Counters(game, other, "loyalty"));
    }

    [Theory]
    [InlineData("Demon of Fate's Design", "Glorious Anthem", 17)]
    [InlineData("Demon of Fate's Design", "Divination", 0)]
    [InlineData("Cramped Vents // Access Maze", "Divination", 17)]
    public void Spells_are_cast_for_life_once_each_of_your_turns(string holder, string name, int life)
    {
        var game = Start();
        var source = Put(game, Named(holder), P0);
        if (holder.StartsWith("Cramped"))
            game.Emit(new ChoiceRecorded(source, Game.DoorsChoice, "Both"));
        var spells = Enumerable.Range(0, 2).Select(_ => Put(game, Named(name), P0, Zone.Hand)).ToList();
        Assert.Equal(life > 0, Casts(game, spells[0]).Any());
        if (life == 0)
            return;
        Cast(game, spells[0]);
        Assert.Equal(life, game.P0().Life);
        Assert.NotEqual(Zone.Hand, In(game, spells[0]));
        Assert.Empty(Casts(game, spells[1]));
        // Not in another's turn, not with too little life, and again in your next.
        game.Emit(new TurnBegan(2, P1));
        game.Emit(new StepBegan(Step.Main1, P1));
        Assert.Empty(Casts(game, spells[1]));
        game.Emit(new TurnBegan(3, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        Assert.NotEmpty(Casts(game, spells[1]));
        game.Emit(new LifeChanged(P0, 2 - life, "lose"));
        Assert.Empty(Casts(game, spells[1]));
        Assert.Equal(Zone.Battlefield, In(game, source));
    }

    [Theory]
    [InlineData(Zone.Hand, true)]
    [InlineData(Zone.Library, true)]
    [InlineData(Zone.Battlefield, false)]
    public void Banon_casts_what_didnt_die(Zone from, bool castable)
    {
        var game = Start();
        Put(game, Named("Banon, the Returners' Leader"), P0);
        var cards = Enumerable.Range(0, 2).Select(_ => Put(game, Bear, P0, from)).ToList();
        foreach (var card in cards)
            game.MoveToZone(card, Zone.Graveyard, P0);
        Mana(game, (Color.Green, 4));
        Assert.Equal(castable, Casts(game, cards[0]).Any());
        if (!castable)
            return;
        Cast(game, cards[0]);
        Assert.Equal(Zone.Battlefield, In(game, cards[0]));
        Assert.Empty(Casts(game, cards[1]));
        // Put there in an earlier turn.
        game.Emit(new TurnBegan(2, P1));
        game.Emit(new TurnBegan(3, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        Assert.Empty(Casts(game, cards[1]));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Coram_plays_one_land_and_casts_one_spell(bool landFirst)
    {
        var game = Start();
        Put(game, Named("Coram, the Undertaker"), P0);
        var bears = new[] { Top(game, Bear, P0), Top(game, Bear, P1) };
        var lands = new[] { Top(game, Cards.Basic("Island"), P1), Top(game, Cards.Basic("Island"), P0) };
        var early = Put(game, Bear, P0);
        foreach (var card in bears.Concat(lands).Append(early))
            game.MoveToZone(card, Zone.Graveyard, game.State.Object(card).Owner);
        Mana(game, (Color.Green, 6));
        List<ObjectId> Lands()
        {
            game.Emit(new PriorityGiven(P0));
            return game.LegalActions(P0).OfType<PlayLand>().Select(x => x.Card).Where(lands.Contains).ToList();
        }
        void Land()
        {
            Assert.Equal(2, Lands().Count);
            game.Take(new PlayLand(lands[0]), P0);
            Assert.Equal((Zone.Battlefield, P0), (In(game, lands[0]), game.State.Object(lands[0]).Controller));
        }
        void Creature()
        {
            Assert.True(Casts(game, bears[0]).Any() && Casts(game, bears[1]).Any() && !Casts(game, early).Any());
            Cast(game, bears[1]);
            Assert.Equal((Zone.Battlefield, P0), (In(game, bears[1]), game.State.Object(bears[1]).Controller));
            Assert.Empty(Casts(game, bears[0]));
        }
        if (landFirst)
            Land();
        Creature();
        if (!landFirst)
            Land();
        Assert.Empty(Lands());
    }
}
