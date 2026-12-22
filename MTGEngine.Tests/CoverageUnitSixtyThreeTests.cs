using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Coverage unit 63: creature types noted, names given, copies of what was crafted with, and counters removed to cast.</summary>
public sealed class CoverageUnitSixtyThreeTests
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

    /// <summary>Says no once, after so many yeses, to a question that mentions the words given; else as <see cref="Eager"/>.</summary>
    sealed class Upto(int times, string about, int number = 0) : IDecisionMaker
    {
        readonly Eager _else = new();
        int _left = times;

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is YesNo asked && asked.Prompt.Contains(about, StringComparison.OrdinalIgnoreCase) ? new DecisionResponse(Yes: _left-- != 0)
            : decision is ChooseNumber && number > 0 ? new DecisionResponse(Number: number) : _else.Decide(state, decision);
    }

    static bool CanAttack(Game game, ObjectId attacker, PlayerId player) =>
        !Characteristics.Of(game.State, game.State.Object(attacker)).Cant("Attack")
        && !(bool)typeof(Game).GetMethod("AttackForbidden", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(game, [Characteristics.Of(game.State, game.State.Object(attacker)), attacker, null, (TargetRef?)TargetRef.Of(player)]);

    static void Raid(Game game, params ObjectId[] attackers)
    {
        Attack(game, attackers);
        Settle(game);
    }

    static CardDefinition Of(string name, string cost, params string[] types) => Cards.Vanilla(name, cost, 2, 2) with { Types = [.. types], Subtypes = [] };

    /// <summary>Chooses the option given where it's offered.</summary>
    sealed class Named_(string option) : IDecisionMaker
    {
        readonly Eager _else = new();

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseOne one && one.Options.IndexOf(option) is >= 0 and var at ? DecisionResponse.Choose(at) : _else.Decide(state, decision);
    }

    /// <summary>Casts <paramref name="card"/> from the hand with <paramref name="mana"/> red mana.</summary>
    static ObjectId Buy(Game game, CardDefinition card, int mana)
    {
        Mana(game, (Color.Red, mana));
        var id = Put(game, card, P0, Zone.Hand);
        Cast(game, id, P0);
        return id;
    }

    /// <summary>Ends the turn as its cleanup does, and begins <paramref name="player"/>'s.</summary>
    static void Next(Game game, PlayerId player)
    {
        typeof(Game).GetMethod("Cleanup", Hidden).Invoke(game, null);
        game.Emit(new TurnBegan(game.State.Turn + 1, player));
    }

    /// <summary>Says yes, picks the highest number and every target there is.</summary>
    sealed class Most : IDecisionMaker
    {
        readonly Eager _else = new();

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseNumber number => new DecisionResponse(Number: number.Max),
                ChooseTargets targets => new DecisionResponse(Targets: targets.Candidates.Take(targets.Max).ToImmutableList()),
                _ => _else.Decide(state, decision),
            };
    }

    /// <summary>Takes away <paramref name="player"/>'s lands, so only the mana given pays.</summary>
    static void Landless(Game game, PlayerId player)
    {
        foreach (var land in game.State.Battlefield.Where(x => x.Card.IsLand && x.Controller == player).ToList())
            game.MoveToZone(land.Id, Zone.Exile);
        game.Emit(new PoolEmptied(player));
    }

    /// <summary>P1's untap step, taken as the game takes it.</summary>
    static void Untaps(Game game)
    {
        Next(game, P1);
        typeof(Game).GetMethod("BeginStep", Hidden).Invoke(game, [Step.Untap]);
    }

    /// <summary>The ways P0 may cast <paramref name="card"/> now.</summary>
    static List<CastSpell> Ways(Game game, ObjectId card)
    {
        game.Emit(new PriorityGiven(P0));
        return game.LegalActions(P0).OfType<CastSpell>().Where(x => x.Card == card).ToList();
    }

    /// <summary>Chooses <paramref name="number"/> whenever a number is asked for.</summary>
    sealed class Says(int number) : IDecisionMaker
    {
        readonly Eager _else = new();

        public DecisionResponse Decide(GameState state, Decision decision) => decision is ChooseNumber ? new DecisionResponse(Number: number) : _else.Decide(state, decision);
    }

    /// <summary>Targets <paramref name="player"/> whenever they can be.</summary>
    sealed class Aims(PlayerId player) : IDecisionMaker
    {
        readonly Eager _else = new();

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseTargets targets && targets.Candidates.Contains(TargetRef.Of(player)) ? DecisionResponse.Of([TargetRef.Of(player)]) : _else.Decide(state, decision);
    }

    /// <summary>Combat damage dealt as the game deals it.</summary>
    static void Clash(Game game)
    {
        Begin(game, Step.CombatDamage, game.State.ActivePlayer);
        typeof(Game).GetMethod("DealCombatDamage", Hidden).Invoke(game, [false]);
        Settle(game);
    }

    static void Mana(Game game, PlayerId who, int amount) => game.Emit(new ManaAdded(who, Color.Red, amount, null));

    [Fact]
    public void Volos_journal_notes_a_new_type_for_each_creature_spell()
    {
        var game = Start();
        var volo = Enter(game, "Volo, Itinerant Scholar");
        var journal = Assert.Single(Tokens(game, 0));
        Assert.Equal("Volo's Journal", journal.Card.Name);
        Assert.True(Has(game, journal.Id, "Hexproof"));
        Buy(game, Cards.Vanilla("Bear One", "{1}", 2, 2, "Bear"), 1);
        Buy(game, Cards.Vanilla("Bear Two", "{1}", 2, 2, "Bear"), 1);
        Assert.Equal("Bear", game.State.Object(journal.Id).Chosen(Game.NotedTypes));
        Buy(game, Cards.Vanilla("Elf One", "{1}", 1, 1, "Elf"), 1);
        Buy(game, Rock("Trinket", 1, "Artifact"), 1);
        EmptyHand(game, P0);
        Use(game, volo, (Color.Red, 2));
        Assert.Equal(2, Hand(game));
    }

    [Fact]
    public void Long_list_of_the_ents_puts_a_counter_on_the_next_of_the_type()
    {
        var game = Start(new Named_("Bear"));
        Put(game, Bear, P1);
        Put(game, Creature("Elf One", 1, 1, "Elf"), P1);
        var list = Enter(game, "Long List of the Ents");
        Assert.Equal("Bear", game.State.Object(list).Chosen(Game.NotedTypes));
        var elf = Buy(game, Cards.Vanilla("Elf Two", "{1}", 1, 1, "Elf"), 1);
        var bear = Buy(game, Cards.Vanilla("Bear One", "{1}", 2, 2, "Bear"), 1);
        var second = Buy(game, Cards.Vanilla("Bear Two", "{1}", 2, 2, "Bear"), 1);
        Assert.Equal((0, 1, 0), (Counters(game, elf), Counters(game, bear), Counters(game, second)));
        game.Emit(new CountersChanged(list, "lore", 1));
        Settle(game);
        var noted = game.State.Object(list).Chosen(Game.NotedTypes).Split(',');
        Assert.Equal((2, 2), (noted.Length, noted.Distinct().Count()));
    }

    [Fact]
    public void Long_list_of_the_ents_waits_for_each_type_noted_in_a_turn()
    {
        var game = Start();
        Put(game, Bear, P1);
        Put(game, Creature("Elf One", 1, 1, "Elf"), P1);
        var list = Enter(game, "Long List of the Ents");
        game.Emit(new CountersChanged(list, "lore", 1));
        Settle(game);
        var types = game.State.Object(list).Chosen(Game.NotedTypes).Split(',');
        game.MoveToZone(list, Zone.Graveyard);
        var made = types.Select((x, i) => Buy(game, Cards.Vanilla("One " + i, "{1}", 1, 1, x), 1)).ToList();
        Assert.Equal([1, 1], made.Select(x => Counters(game, x)));
    }

    [Fact]
    public void Jetfire_turns_counters_into_mana_for_artifacts_and_converts()
    {
        var game = Start(new Aims(P0));
        Landless(game, P0);
        var jetfire = Put(game, Named("Jetfire, Ingenious Scientist // Jetfire, Air Guardian"), P0);
        var rock = Put(game, Rock("Trinket", 1, "Artifact", "Creature"), P0);
        var bear = Put(game, Bear, P0);
        game.Emit(new CountersChanged(bear, "+1/+1", 3));
        Assert.Empty(Abilities(game, jetfire));
        game.Emit(new CountersChanged(rock, "+1/+1", 2));
        game.Emit(new CountersChanged(jetfire, "+1/+1", 1));
        Activate(game, jetfire);
        Assert.Equal((0, 0, 3), (Counters(game, rock), Counters(game, jetfire), Counters(game, bear)));
        Assert.True(game.State.Object(jetfire).Transformed);
        var beast = Put(game, Cards.Vanilla("Beast", "{3}", 3, 3, "Beast"), P0, Zone.Hand);
        var engine = Put(game, Rock("Engine", 3, "Artifact"), P0, Zone.Hand);
        Assert.False(CanCast(game, beast));
        Assert.True(CanCast(game, engine));
    }

    [Theory]
    [InlineData("Dreadship Reef", "storage", 3)]
    [InlineData("Petalmane Baku", "ki", 3)]
    [InlineData("Kyren Toy", "charge", 4)]
    [InlineData("Crucible of the Spirit Dragon", "storage", 3)]
    public void Mana_for_x_counters_removed_is_x(string name, string kind, int made)
    {
        var game = Start();
        Landless(game, P0);
        var source = Put(game, Named(name), P0);
        game.Emit(new CountersChanged(source, kind, 3));
        Mana(game, (Color.Red, 1));
        game.Emit(new PriorityGiven(P0));
        var index = Characteristics.AbilitiesOf(game.State, game.State.Object(source)).FindIndex(x => x is ActivatedAbility a && a.Costs.Any(c => c is ActionCost { Action: RemoveCounters }));
        var before = game.Log.Count;
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == source && x.Index == index), P0);
        Assert.Equal((made, 0), (game.Log.Skip(before).OfType<ManaAdded>().Where(x => x.Source == source).Sum(x => x.Amount), Counters(game, source, kind)));
    }

    [Fact]
    public void Psychic_paper_gives_the_name_and_type_last_chosen()
    {
        var game = Start(new Fed("none"));
        var bear = Put(game, Bear, P0);
        var twin = Put(game, Creature("Zed", 1, 1, "Elf"), P1);
        var paper = Put(game, Named("Psychic Paper"), P0);
        game.Emit(new Attached(paper, bear));
        Settle(game);
        var (name, type) = (game.State.Object(paper).Chosen("CardName"), game.State.Object(paper).Chosen("CreatureType"));
        Assert.False(string.IsNullOrEmpty(name));
        Assert.Equal([name], Filters.NamesOf(game.State.Object(bear)));
        Assert.Equal([type], Now(game, bear).Subtypes);
        Assert.True(Has(game, bear, "Ward"));
        Assert.False(CanBlock(game, bear, twin));
        game.MoveToZone(paper, Zone.Graveyard);
        Settle(game);
        Assert.Equal(["Test Bear"], Filters.NamesOf(game.State.Object(bear)));
        Assert.True(Is(game, bear, "Bear"));
    }

    [Fact]
    public void Spy_kit_has_the_names_of_nonlegendary_creatures_only()
    {
        var game = Start();
        var bear = Put(game, Bear, P0);
        var elf = Put(game, Creature("Zed", 1, 1, "Elf"), P1);
        var king = Put(game, Creature("King", 1, 1, "Elf") with { Supertypes = ["Legendary"] }, P1);
        var rock = Put(game, Rock("Trinket", 1, "Artifact"), P1);
        Wear(game, "Spy Kit", P0, bear);
        Settle(game);
        var worn = game.State.Object(bear);
        Assert.Equal((3, 3), (Now(game, bear).Power, Now(game, bear).Toughness));
        Assert.True(Filters.HasName(worn, "Test Bear"));
        Assert.True(Filters.SameName(worn, game.State.Object(elf)));
        Assert.False(Filters.SameName(worn, game.State.Object(king)));
        Assert.False(Filters.SameName(worn, game.State.Object(rock)));
        Assert.False(Filters.SameName(game.State.Object(elf), game.State.Object(rock)));
    }

    [Fact]
    public void Dinosaur_headdress_copies_a_creature_it_was_crafted_with()
    {
        var game = Start(new Fed("Craw Wurm"));
        var axe = Put(game, Named("Paleontologist's Pick-Axe // Dinosaur Headdress"), P0);
        var wurm = Put(game, Named("Craw Wurm"), P0, Zone.Graveyard);
        Mana(game, (Color.Green, 5));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == axe && x.Text.Contains("craft", StringComparison.OrdinalIgnoreCase)), P0);
        Settle(game);
        Assert.Equal((Zone.Exile, Zone.Battlefield), (In(game, wurm), In(game, axe)));
        Assert.True(game.State.Object(axe).Transformed);
        Assert.Null(game.State.Object(axe).AttachedTo);
        var bear = Put(game, Bear, P0);
        game.Emit(new Attached(axe, bear));
        Settle(game);
        Assert.Equal((6, 4), (Now(game, bear).Power, Now(game, bear).Toughness));
        game.MoveToZone(axe, Zone.Graveyard);
        Settle(game);
        Assert.Equal(2, Power(game, bear));
    }

    [Fact]
    public void Cass_moves_what_the_dead_creature_wore()
    {
        var game = Start();
        var cass = Put(game, Named("Cass, Hand of Vengeance"), P0);
        var bear = Put(game, Bear, P0);
        var aura = Wear(game, "Rancor", P0, bear);
        var holy = Wear(game, "Holy Strength", P0, bear);
        var theirs = Wear(game, "Pacifism", P1, bear);
        var sword = Wear(game, "Bonesplitter", P0, bear);
        game.MoveToZone(aura, Zone.Exile);
        game.MoveToZone(bear, Zone.Graveyard);
        Settle(game);
        Assert.Equal((cass, cass), (game.State.Object(holy).AttachedTo, game.State.Object(sword).AttachedTo));
        Assert.Equal((Zone.Graveyard, Zone.Exile), (In(game, theirs), In(game, aura)));
    }

    [Fact]
    public void Cass_does_nothing_for_a_bare_creature()
    {
        var game = Start();
        Put(game, Named("Cass, Hand of Vengeance"), P0);
        var bear = Put(game, Bear, P0);
        Put(game, Named("Holy Strength"), P0, Zone.Graveyard);
        game.MoveToZone(bear, Zone.Graveyard);
        game.CheckStateAndTriggers();
        Assert.Empty(game.State.Stack);
    }

    [Theory]
    [InlineData(5, 2, true)]
    [InlineData(4, 2, false)]
    [InlineData(5, 4, true)]
    public void Hierophant_costs_less_for_counters_removed(int counters, int mana, bool castable)
    {
        var game = Start();
        Landless(game, P0);
        var (one, two) = (Put(game, Bear, P0), Put(game, Bear, P0));
        var theirs = Put(game, Bear, P1);
        game.Emit(new CountersChanged(theirs, "+1/+1", 9));
        game.Emit(new CountersChanged(one, "+1/+1", 3));
        game.Emit(new CountersChanged(two, "+1/+1", counters - 3));
        var titan = Put(game, Named("Hierophant Bio-Titan"), P0, Zone.Hand);
        Mana(game, (Color.Green, mana));
        Assert.Equal(castable, CanCast(game, titan));
        if (!castable)
            return;
        Cast(game, titan);
        Assert.Equal((Zone.Battlefield, 0, 9), (In(game, titan), Counters(game, one) + Counters(game, two), Counters(game, theirs)));
    }
}
