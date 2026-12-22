using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Coverage unit 50: choices left to chance, spells and creatures traded, and lands that come with a cascade.</summary>
public sealed class CoverageUnitFiftyTests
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

    /// <summary>Attacks a planeswalker with everything, or the player.</summary>
    sealed class Strikes(bool walker) : IDecisionMaker
    {
        readonly Eager _rest = new();

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseAttackers attack ? new DecisionResponse(Attacks: attack.Candidates.Select(x => (x, attack.Defenders.First(d => d.IsObject == walker))).ToImmutableList()) : _rest.Decide(state, decision);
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

    static ObjectId Mark(Game game, string name, PlayerId of) => Put(game, Named(name), of);

    static List<ActivateAbility> Abilities(Game game, ObjectId source, PlayerId? by = null)
    {
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).OfType<ActivateAbility>().Where(x => x.Source == source).ToList();
    }

    static void Upkeep(Game game, PlayerId whose, int turn)
    {
        game.Emit(new TurnBegan(turn, whose));
        Begin(game, Step.Upkeep, whose);
    }

    static string Chosen(Game game, ObjectId id, string kind) => game.State.Object(id).Chosen(kind);

    [Fact]
    public void Prismatic_dragon_turns_a_color_by_chance()
    {
        var game = Start();
        var dragon = Mark(game, "Prismatic Dragon", P0);
        Assert.True(Traits(game, dragon).Colors.SetEquals([Color.White]));
        var seen = new HashSet<string>();
        for (var i = 0; i < 25; i++)
        {
            Mana(game, (Color.White, 2));
            Activate(game, dragon);
            Assert.Equal([Chosen(game, dragon, "Color")], Traits(game, dragon).Colors.Select(x => x.ToString()));
            seen.Add(Chosen(game, dragon, "Color"));
        }
        Assert.True(seen.Count >= 3);
        var turns = game.Log.OfType<ChoiceRecorded>().Count();
        Upkeep(game, P0, 3);
        Settle(game);
        Assert.Equal(turns + 1, game.Log.OfType<ChoiceRecorded>().Count());
    }

    [Fact]
    public void Camato_scout_walks_one_land_type()
    {
        var game = Start();
        var scout = Enter(game, "Camato Scout");
        var type = Chosen(game, scout, "LandType");
        Assert.Contains(type, new[] { "Plains", "Island", "Swamp", "Mountain", "Forest" });
        Assert.True(Has(game, scout, type + "walk"));
    }

    [Fact]
    public void Gem_bazaar_gives_the_last_color_and_picks_another()
    {
        var game = Start();
        var bazaar = Enter(game, "Gem Bazaar");
        var first = Chosen(game, bazaar, "Color");
        Assert.NotNull(first);
        var before = game.Log.OfType<ChoiceRecorded>().Count();
        Use(game, bazaar);
        Assert.Equal(first, game.Log.OfType<ManaAdded>().Last().Color.ToString());
        Assert.Equal(before + 1, game.Log.OfType<ChoiceRecorded>().Count());
    }

    [Fact]
    public void Rainbow_knights_are_protected_and_grow_by_chance()
    {
        var game = Start();
        var knights = Enter(game, "Rainbow Knights");
        Assert.NotNull(Chosen(game, knights, "Color"));
        Assert.True(Is(game, knights, "Creature") && Is(game, knights, "Knight"));
        var seen = new HashSet<int?>();
        for (var i = 0; i < 20; i++)
        {
            var before = Power(game, knights);
            Mana(game, (Color.White, 2));
            Activate(game, knights, 1);
            seen.Add(Power(game, knights) - before);
        }
        Assert.Equal([0, 1, 2], seen.Order());
    }

    [Theory]
    [InlineData("Red", Zone.Battlefield, 17)]
    [InlineData("Blue", Zone.Graveyard, 20)]
    public void Rainbow_knights_turn_away_their_color(string color, Zone expected, int life)
    {
        var game = Start(new Eager(face: true && color == "Red"));
        var knights = Mark(game, "Rainbow Knights", P1);
        Settle(game);
        game.Emit(new ChoiceRecorded(knights, "Color", color));
        Spell(game, "Lightning Bolt", (Color.Red, 1));
        Assert.Equal((expected, life, color, 20), (In(game, knights), Life(game, P1), Chosen(game, knights, "Color") ?? game.State.LastKnownOf(knights)?.Chosen("Color"), Life(game, P0)));
    }

    [Fact]
    public void Call_from_the_grave_raises_one_and_hurts()
    {
        var game = Start();
        var (mine, theirs) = (Put(game, Bear, P0, Zone.Graveyard), Put(game, Bear, P1, Zone.Graveyard));
        Spell(game, "Call from the Grave", (Color.Black, 3));
        var raised = new[] { mine, theirs }.Where(x => In(game, x) == Zone.Battlefield).ToList();
        Assert.Equal((1, P0, 18), (raised.Count, game.State.Object(raised[0]).Controller, Life(game, P0)));
    }

    [Fact]
    public void Lydari_elephant_keeps_its_two_numbers()
    {
        var game = Start();
        var sizes = Enumerable.Range(0, 12).Select(_ => Enter(game, "Lydari Elephant")).ToList();
        (int?, int?) Size(ObjectId id) => (Power(game, id), Traits(game, id).Toughness);
        var once = sizes.Select(Size).ToList();
        Assert.All(once, x => Assert.True(x is ( >= 3 and <= 7, >= 3 and <= 7)));
        Assert.True(once.Distinct().Count() > 3);
        Assert.Contains(once, x => x.Item1 != x.Item2);
        Assert.Equal(once, sizes.Select(Size));
        game.Emit(new TemporaryEffectsExpired(1));
        Assert.Equal(once, sizes.Select(Size));
    }

    [Fact]
    public void Lydari_druid_remakes_the_lands()
    {
        var game = Start();
        var lands = Enumerable.Range(0, 12).Select(i => Put(game, Cards.Basic("Forest"), i % 2 == 0 ? P0 : P1)).ToList();
        Enter(game, "Lydari Druid");
        string Types(ObjectId id) => string.Join(",", Traits(game, id).Subtypes);
        var made = lands.Select(Types).ToList();
        Assert.All(made, x => Assert.Contains(x, new[] { "Plains", "Island", "Swamp", "Mountain", "Forest" }));
        Assert.True(made.Distinct().Count() > 1);
        game.Emit(new TemporaryEffectsExpired(1));
        Assert.Equal(made, lands.Select(Types));
    }

    [Fact]
    public void Ashuzas_breath_burns_each_by_chance()
    {
        var game = Start();
        var herd = Enumerable.Range(0, 15).Select(_ => Put(game, Creature("Wall", 0, 9), P1)).ToList();
        Spell(game, "Ashuza's Breath", (Color.Red, 2));
        Assert.Equal([0, 1, 2], herd.Select(x => game.State.Object(x).Damage).Distinct().Order());
    }

    [Fact]
    public void Aswan_jaguar_hunts_a_type_from_their_deck()
    {
        var game = Start();
        var (goblin, bear) = (Put(game, Cards.Vanilla("Goblin", "{R}", 1, 1, "Goblin"), P1), Put(game, Bear, P0));
        var jaguar = Enter(game, "Aswan Jaguar");
        Assert.Equal("Goblin", Chosen(game, jaguar, "CreatureType"));
        game.Emit(new SummoningSicknessCleared(P0));
        Use(game, jaguar, (Color.Green, 2));
        Assert.Equal((Zone.Graveyard, Zone.Battlefield), (In(game, goblin), In(game, bear)));
    }

    [Fact]
    public void Genku_makes_each_token_once_a_turn()
    {
        var game = Start();
        Mark(game, "Genku, Future Shaper", P0);
        var bears = Enumerable.Range(0, 5).Select(_ => Put(game, Bear, P0)).ToList();
        foreach (var bear in bears.Take(4))
        {
            game.Destroy(bear);
            Settle(game);
        }
        var made = Tokens(game, 0);
        Assert.Equal(["Fox", "Moonfolk", "Rat"], made.SelectMany(x => x.Card.Subtypes).Order());
        Assert.True(Has(game, made.Single(x => x.Card.Subtypes.Contains("Rat")).Id, "Lifelink"));
        game.Destroy(made[0].Id);
        Settle(game);
        Assert.Equal(2, Tokens(game, 0).Count);
        game.Emit(new TurnBegan(2, P1));
        game.Destroy(bears[4]);
        Settle(game);
        Assert.Equal(3, Tokens(game, 0).Count);
    }

    [Fact]
    public void Spaghetti_junction_wakes_at_the_eighth_attack()
    {
        var game = Start();
        var junction = Mark(game, "Spaghetti Junction", P0);
        game.Emit(new CountersChanged(junction, "traffic", 6));
        var car = Put(game, Creature("Car", 3, 3) with { Subtypes = ["Vehicle"] }, P0);
        Attack(game, Put(game, Bear, P0));
        Assert.Equal(6, Counters(game, junction, "traffic"));
        Attack(game, car);
        Assert.Equal((7, Zone.Battlefield), (Counters(game, junction, "traffic"), In(game, junction)));
        Attack(game, car);
        Assert.Equal(Zone.Graveyard, In(game, junction));
        var made = Assert.Single(Tokens(game, 0));
        Assert.Equal((20, true, "Atlantakul"), (Power(game, made.Id), Traits(game, made.Id).Supertypes.Contains("Legendary"), made.Card.Name));
    }

    [Fact]
    public void Zethi_replays_what_was_kicked_into_exile()
    {
        var game = Start(new Eager(face: true));
        var bolt = Put(game, Bolt, P0, Zone.Graveyard);
        var other = Put(game, Bolt, P0, Zone.Exile);
        var zethi = Mark(game, "Zethi, Arcane Blademaster", P0);
        game.Emit(new ZoneMoved(bolt, Zone.Graveyard, Zone.Exile, P0));
        game.Emit(new CountersChanged(bolt, "kick", 1));
        Put(game, Cards.Basic("Mountain"), P0);
        Attack(game, zethi);
        Assert.Equal((17, Zone.Exile, Zone.Exile), (Life(game, P1), In(game, bolt), In(game, other)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void Zethi_exiles_one_for_each_kick(int kicks)
    {
        var game = Start(new Kicker(kicks));
        var bolts = Enumerable.Range(0, 3).Select(_ => Put(game, Bolt, P0, Zone.Graveyard)).ToList();
        Spell(game, "Zethi, Arcane Blademaster", (Color.White, 3), (Color.Blue, 3));
        Settle(game);
        Assert.Equal(kicks, bolts.Count(x => In(game, x) == Zone.Exile && Counters(game, x, "kick") == 1));
    }

    /// <summary>Kicks as often as told and says yes to the rest.</summary>
    sealed class Kicker(int times) : IDecisionMaker
    {
        readonly Eager _rest = new();
        int _paid;

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is YesNo { Prompt: var asked } && asked.StartsWith("Pay multikicker") ? new DecisionResponse(Yes: _paid++ < times) : _rest.Decide(state, decision);
    }

    [Fact]
    public void Idris_borrows_what_the_artifact_does()
    {
        var game = Start();
        Mark(game, "Mind Stone", P0);
        var idris = Enter(game, "Idris, Soul of the TARDIS");
        Assert.Equal((5, 5), (Power(game, idris), Traits(game, idris).Toughness));
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Contains(Characteristics.AbilitiesOf(game.State, game.State.Object(idris)), x => x is ActivatedAbility);
    }

    [Fact]
    public void Sudden_substitution_trades_a_spell_for_a_creature()
    {
        var game = Start(new Eager(face: true));
        var bear = Put(game, Bear, P0);
        var bolt = Put(game, Bolt, P1, Zone.Hand);
        game.Emit(new ManaAdded(P1, Color.Red, 1));
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == bolt), P1);
        Spell(game, "Sudden Substitution", (Color.Blue, 4));
        Settle(game);
        Assert.Equal((P1, 17, 20), (game.State.Object(bear).Controller, Life(game, P1), Life(game, P0)));
    }

    [Fact]
    public void Stick_together_keeps_one_of_each()
    {
        var game = Start();
        ObjectId Of(string type, PlayerId who) => Put(game, Cards.Vanilla(type, "{G}", 1, 1, type), who);
        foreach (var who in new[] { P0, P1 })
            foreach (var type in new[] { "Cleric", "Cleric", "Rogue", "Bear", "Wizard", "Wizard" })
                Of(type, who);
        var stone = Mark(game, "Mind Stone", P1);
        Spell(game, "Stick Together", (Color.White, 5));
        foreach (var who in new[] { P0, P1 })
            Assert.Equal(["Cleric", "Rogue", "Wizard"], game.State.Battlefield.Where(x => x.Controller == who && x.Card.IsCreature).Select(x => x.Card.Name).Order());
        Assert.Equal(Zone.Battlefield, In(game, stone));
    }

    [Fact]
    public void Capricopian_is_fed_by_the_one_attacked()
    {
        var game = Start();
        var goat = Mark(game, "Capricopian", P0);
        game.Emit(new CountersChanged(goat, "+1/+1", 2));
        Assert.Empty(Abilities(game, goat, P1));
        Begin(game, Step.DeclareAttackers, P0);
        Attack(game, goat);
        game.Emit(new ManaAdded(P0, Color.Green, 4));
        game.Emit(new ManaAdded(P1, Color.Green, 4));
        Assert.Empty(Abilities(game, goat, P0));
        game.Take(Assert.Single(Abilities(game, goat, P1)), P1);
        Settle(game);
        Assert.Equal(3, Power(game, goat));
        game.Emit(new StepBegan(Step.DeclareBlockers, P0));
        Assert.Empty(Abilities(game, goat, P1));
    }

    [Theory]
    [InlineData(true, false, Zone.Battlefield)]
    [InlineData(true, true, Zone.Library)]
    [InlineData(false, false, Zone.Library)]
    public void Averna_plants_a_land_from_the_cascade(bool averna, bool theirs, Zone expected)
    {
        var game = Start();
        if (averna)
            Mark(game, "Averna, the Chaos Bloom", theirs ? P1 : P0);
        var bear = Top(game, Bear, P0);
        var land = Top(game, Cards.Basic("Island"), P0);
        Spell(game, "Bloodbraid Elf", (Color.Red, 2), (Color.Green, 2));
        Settle(game);
        Assert.Equal((expected, Zone.Battlefield), (In(game, land), In(game, bear)));
        if (expected == Zone.Battlefield)
            Assert.True(game.State.Object(land).Tapped);
    }

    [Fact]
    public void Day_of_the_doctor_finds_a_legend_to_play()
    {
        var game = Start();
        var legend = Top(game, Cards.Vanilla("Legend", "{G}", 2, 2, "Human") with { Supertypes = ["Legendary"] }, P0);
        var bolt = Top(game, Bolt, P0);
        var saga = Enter(game, "The Day of the Doctor");
        Assert.Equal((Zone.Exile, Zone.Library, bolt), (In(game, legend), In(game, bolt), game.P0().Library[^1]));
        game.Emit(new TemporaryEffectsExpired(1));
        game.Emit(new TurnBegan(3, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        Mana(game, (Color.Green, 1));
        Assert.NotEmpty(Casts(game, legend));
        game.MoveToZone(saga, Zone.Graveyard);
        Assert.Empty(Casts(game, legend));
    }

    [Fact]
    public void Sanctuary_blade_guards_against_the_color_last_chosen()
    {
        var game = Start(new Eager(option: 3));
        var (one, two) = (Put(game, Bear, P0), Put(game, Bear, P0));
        var blade = Mark(game, "Sanctuary Blade", P0);
        game.Emit(new Attached(blade, one));
        Settle(game);
        Assert.Equal((4, 2, true), (Power(game, one), Traits(game, one).Toughness, Has(game, one, "ProtectionFromRed")));
        game.Emit(new Attached(blade, two));
        Settle(game);
        Assert.Equal((2, false, 4, true), (Power(game, one), Has(game, one, "ProtectionFromRed"), Power(game, two), Has(game, two, "ProtectionFromRed")));
    }
}
