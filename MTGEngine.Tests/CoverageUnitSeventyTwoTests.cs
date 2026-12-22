using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Coverage unit 72: what "it" and "that creature" are, played out.</summary>
public sealed class CoverageUnitSeventyTwoTests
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

    /// <summary>Answers what is chosen from a list by its words, in order; the rest as the eager player does.</summary>
    sealed class Picks(params string[] words) : IDecisionMaker
    {
        readonly Queue<string> _words = new(words);
        readonly Eager _else = new(face: true);

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseOne one && _words.Count > 0 && one.Options.IndexOf(_words.Peek()) is >= 0 and var index && _words.Dequeue() is not null
                ? DecisionResponse.Choose(index) : _else.Decide(state, decision);
    }

    static CardDefinition Printed(string name) => Cards.Named(name);

    /// <summary>Casts a card from where it is: from the hand with mana to spare, from elsewhere for nothing.</summary>
    static void FreeCast(Game game, ObjectId card)
    {
        if (In(game, card) == Zone.Hand)
            Mana(game, [.. Colors.All.Select(x => (x, 4))]);
        else
            game.Emit(new PermissionGranted(new PlayPermission(card, P0, game.State.Object(card).ZoneChangeCount, game.State.Turn, Free: true)));
        Cast(game, card);
    }

    static bool Goaded(Game game, ObjectId id) => Filters.Designated(game.State, game.State.Object(id), "Goaded");

    static CardDefinition Mv(string name, int value, params string[] types) => Rock(name, value, types);

    static CardDefinition Typed(string name, int power, int toughness, params string[] subtypes) => Creature(name, power, toughness) with { Subtypes = [.. subtypes] };

    static void Rich(Game game) => Mana(game, (Color.White, 4), (Color.Blue, 4), (Color.Black, 4), (Color.Red, 4), (Color.Green, 4));

    [Fact]
    public void Slab_hammer_grows_the_creature()
    {
        var game = Start(new Eager());
        var bear = Put(game, Creature("Bear", 2, 2), P0);
        Put(game, Printed("Mountain"), P0);
        Wear(game, "Slab Hammer", P0, bear);
        Attack(game, bear);
        Settle(game);
        Assert.Equal((4, 0), (Power(game, bear), On(game, P0, x => x.Card.Name == "Mountain")));
    }

    [Theory]
    [InlineData("Groundswell", true, 6)]
    [InlineData("Groundswell", false, 4)]
    [InlineData("Tomb Hex", true, -2)]
    [InlineData("Tomb Hex", false, 0)]
    public void Landfall_spells_change_the_creature(string card, bool landed, int power)
    {
        var game = Start(new Eager());
        var bear = Put(game, Creature("Bear", 2, 9), P1);
        if (landed)
            Put(game, Printed("Mountain"), P0);
        FreeCast(game, Put(game, Printed(card), P0, Zone.Hand));
        Assert.Equal(power, Power(game, bear));
    }

    [Theory]
    [InlineData("Swamp", 4)]
    [InlineData("Mountain", 3)]
    public void Guul_draz_overseer_counts_swamps_double(string land, int power)
    {
        var game = Start(new Eager());
        Put(game, Printed("Guul Draz Overseer"), P0);
        var bear = Put(game, Creature("Bear", 2, 2), P0);
        Put(game, Printed(land), P0);
        Settle(game);
        Assert.Equal(power, Power(game, bear));
    }

    [Theory]
    [InlineData("Island", true)]
    [InlineData("Mountain", false)]
    public void Guardian_of_tazeem_holds_the_creature_for_an_island(string land, bool held)
    {
        var game = Start(new Eager());
        Put(game, Printed("Guardian of Tazeem"), P0);
        var foe = Put(game, Creature("Foe", 2, 2), P1);
        Put(game, Printed(land), P0);
        Settle(game);
        Assert.True(game.State.Object(foe).Tapped);
        Next(game, P1);
        Untapping(game, P1);
        Assert.Equal(held, game.State.Object(foe).Tapped);
    }

    static void Untapping(Game game, PlayerId player)
    {
        typeof(Game).GetMethod("BeginStep", Hidden).Invoke(game, [Step.Untap]);
    }

    [Fact]
    public void Purphoros_sacrifices_what_was_put_down()
    {
        var game = Start(new Eager());
        var god = Put(game, Printed("Purphoros, Bronze-Blooded"), P0);
        EmptyHand(game, P0);
        var beast = Put(game, Cards.Vanilla("Beast", "{R}", 4, 4, "Beast"), P0, Zone.Hand);
        Begin(game, Step.Main1);
        Mana(game, (Color.Red, 3));
        Activate(game, god);
        Assert.Equal(Zone.Battlefield, In(game, beast));
        Begin(game, Step.End);
        Assert.Equal((Zone.Graveyard, Zone.Battlefield), (In(game, beast), In(game, god)));
    }

    [Theory]
    [InlineData("Sleeper Agent")]
    [InlineData("Treacherous Pit-Dweller")]
    public void It_changes_sides(string card)
    {
        var game = Start(new Eager(face: true));
        var id = Put(game, Printed(card), P0, card == "Sleeper Agent" ? Zone.Hand : Zone.Graveyard);
        game.MoveToZone(id, Zone.Battlefield, P0);
        Settle(game);
        Assert.Equal(P1, game.State.Object(id).Controller);
    }

    [Fact]
    public void Goblin_cadets_desert_when_blocked()
    {
        var game = Start(new Eager(face: true), new Blocks());
        var cadets = Put(game, Printed("Goblin Cadets"), P0);
        var wall = Put(game, Creature("Wall", 0, 9), P1);
        Attack(game, cadets);
        game.Emit(new BlockersDeclared(P1, [(wall, cadets)]));
        Settle(game);
        Assert.Equal(P1, game.State.Object(cadets).Controller);
    }

    [Theory]
    [InlineData("Maga, Traitor to Mortals", 0)]
    [InlineData("Fell Beast of Mordor", 3)]
    public void Life_is_lost_by_its_counters(string card, int gained)
    {
        var game = Start(new Eager(face: true));
        var id = Put(game, Printed(card), P0, Zone.Hand);
        if (card.StartsWith("Maga"))
        {
            game.Emit(new ManaAdded(P0, Color.Black, 6));
            Cast(game, id);
            Assert.Equal((3, 17), (Counters(game, id), Life(game, P1)));
            return;
        }
        game.MoveToZone(id, Zone.Battlefield, P0);
        Settle(game);
        var had = Counters(game, id);
        var (a, b) = (Life(game, P0), Life(game, P1));
        game.Emit(new CountersChanged(id, "+1/+1", gained - had));
        Attack(game, id);
        Settle(game);
        Assert.Equal((a + gained, b - gained), (Life(game, P0), Life(game, P1)));
    }

    [Theory]
    [InlineData("Scourge of Valkas", "Dragon", 2)]
    [InlineData("Hawkeye, Trick Shot", "Hero", 2)]
    public void The_newcomer_deals_the_damage(string card, string type, int damage)
    {
        var game = Start(new Eager(face: true));
        Put(game, Printed(card), P0);
        Settle(game);
        var life = Life(game, P1);
        var id = Put(game, Creature("Next", 2, 2, type), P0);
        Settle(game);
        Assert.Equal(life - damage, Life(game, P1));
        Assert.Contains(game.Log.OfType<DamageDealt>(), x => x.Source == id);
    }

    [Theory]
    [InlineData("Defy Death", "Angel", 2)]
    [InlineData("Defy Death", "Bear", 0)]
    [InlineData("Fearsome Awakening", "Dragon", 2)]
    [InlineData("Fearsome Awakening", "Bear", 0)]
    public void The_right_kind_comes_back_bigger(string card, string type, int counters)
    {
        var game = Start(new Eager());
        var id = Put(game, Creature("Old", 2, 2, type), P0, Zone.Graveyard);
        FreeCast(game, Put(game, Printed(card), P0, Zone.Hand));
        Assert.Equal((Zone.Battlefield, counters), (In(game, id), Counters(game, id)));
    }

    [Theory]
    [InlineData("Bear", 3, 0)]
    [InlineData("Mount", 3, 1)]
    public void Throw_from_the_saddle(string type, int damage, int counters)
    {
        var game = Start(new Eager());
        var mine = Put(game, Creature("Mine", 2, 2, type), P0);
        var foe = Put(game, Creature("Foe", 2, 9), P1);
        FreeCast(game, Put(game, Printed("Throw from the Saddle"), P0, Zone.Hand));
        Assert.Equal((damage, counters), (game.State.Object(foe).Damage, Counters(game, mine)));
    }

    [Fact]
    public void Relive_the_past_makes_elementals_of_them()
    {
        var game = Start(new Eager());
        var relic = Put(game, Mv("Relic", 1, "Artifact"), P0, Zone.Graveyard);
        var land = Put(game, Printed("Mountain"), P0, Zone.Graveyard);
        FreeCast(game, Put(game, Printed("Relive the Past"), P0, Zone.Hand));
        foreach (var id in new[] { relic, land })
            Assert.Equal((Zone.Battlefield, 5, true), (In(game, id), Power(game, id), Is(game, id, "Elemental")));
    }

    [Fact]
    public void Host_of_the_hereafter_hands_the_counters_on()
    {
        var game = Start(new Eager());
        Put(game, Printed("Host of the Hereafter"), P0);
        var heir = Put(game, Creature("Heir", 1, 1), P0);
        var bear = Put(game, Creature("Bear", 2, 2), P0);
        game.Emit(new CountersChanged(bear, "+1/+1", 3));
        game.MoveToZone(bear, Zone.Graveyard);
        Settle(game);
        Assert.Equal(3, game.State.Battlefield.Where(x => x.Card.Name is "Heir" or "Host of the Hereafter").Sum(x => x.CountersOf("+1/+1")) - (In(game, heir) == Zone.Battlefield ? game.State.Battlefield.Single(x => x.Card.Name == "Host of the Hereafter").CountersOf("+1/+1") > 3 ? game.State.Battlefield.Single(x => x.Card.Name == "Host of the Hereafter").CountersOf("+1/+1") - 3 : 0 : 0));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Soul_tithe_is_paid_by_the_permanents_value(bool pays)
    {
        var game = Start(new Eager(), new Eager(yes: pays));
        var foe = Put(game, Cards.Vanilla("Foe", "{3}", 2, 2, "Bear"), P1);
        for (var i = 0; i < 3; i++)
            Put(game, Printed("Mountain"), P1);
        Wear(game, "Soul Tithe", P0, foe);
        To(game, Step.Upkeep, P1);
        Settle(game);
        Assert.Equal(pays ? Zone.Battlefield : Zone.Graveyard, In(game, foe));
    }

    [Fact]
    public void Razorfield_ripper_grows_by_the_energy()
    {
        var game = Start(new Eager());
        var ripper = Put(game, Printed("Razorfield Ripper"), P0);
        var power = Power(game, ripper);
        game.Emit(new EnergyChanged(P0, 2));
        Attack(game, ripper);
        Settle(game);
        Assert.Equal(power + 3, Power(game, ripper));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Aggression_kills_the_idle(bool attacks)
    {
        var game = Start(new Eager());
        var bear = Put(game, Creature("Bear", 2, 2), P0);
        Wear(game, "Aggression", P0, bear);
        if (attacks)
            Attack(game, bear);
        To(game, Step.End, P0);
        Settle(game);
        Assert.Equal(attacks ? Zone.Battlefield : Zone.Graveyard, In(game, bear));
    }

    [Fact]
    public void Corrosion_eats_the_cheap_ones()
    {
        var game = Start(new Eager());
        Put(game, Printed("Corrosion"), P0);
        var cheap = Put(game, Mv("Cheap", 1, "Artifact"), P1);
        var dear = Put(game, Mv("Dear", 3, "Artifact"), P1);
        To(game, Step.Upkeep, P0);
        Settle(game);
        Assert.Equal((Zone.Graveyard, Zone.Battlefield, 1), (In(game, cheap), In(game, dear), Counters(game, dear, "rust")));
    }

    [Fact]
    public void Praetors_grasp_lets_you_play_the_card()
    {
        var game = Start(new Eager());
        var loot = Top(game, Cards.Vanilla("Loot", "{1}", 1, 1, "Bear"), P1);
        FreeCast(game, Put(game, Printed("Praetor's Grasp"), P0, Zone.Hand));
        var taken = Assert.Single(game.State.Objects.Values, x => x.Zone == Zone.Exile);
        Assert.Equal(P1, taken.Owner);
        Assert.Contains(game.Log.OfType<Revealed>().Where(x => x.To is not null), x => x.To == P0);
        Assert.NotEqual(default, loot);
    }

    [Fact]
    public void Lightning_rager_is_sacrificed_at_the_end()
    {
        var game = Start(new Eager());
        Put(game, Printed("Rite of the Raging Storm"), P0);
        To(game, Step.Upkeep, P0);
        Settle(game);
        Assert.Equal(5, Power(game, Assert.Single(Tokens(game, 0)).Id));
        To(game, Step.End, P0);
        Settle(game);
        Assert.Empty(Tokens(game, 0));
    }

    [Theory]
    [InlineData("Chub Toad", true, 2, 2)]
    [InlineData("Chub Toad", false, 2, 2)]
    [InlineData("Jukai Trainee", true, 1, 1)]
    [InlineData("Jukai Trainee", false, 1, 1)]
    [InlineData("Brushwagg", true, -2, 2)]
    [InlineData("Escaped Null", true, 5, 0)]
    [InlineData("Slinking Giant", true, -3, 0)]
    [InlineData("Devoted Retainer", true, 1, 1)]
    [InlineData("Devoted Retainer", false, 1, 1)]
    public void Blocking_or_blocked_changes_it(string card, bool attacks, int power, int toughness)
    {
        var game = Start(new Eager());
        var id = Put(game, Printed(card), attacks ? P0 : P1);
        var other = Put(game, Creature("Other", 1, 9), attacks ? P1 : P0);
        var (p, t) = (Power(game, id), Characteristics.Of(game.State, game.State.Object(id)).Toughness);
        Attack(game, attacks ? id : other);
        game.Emit(new BlockersDeclared(P1, [attacks ? (other, id) : (id, other)]));
        Settle(game);
        Assert.Equal((p + power, t + toughness), (Power(game, id), Characteristics.Of(game.State, game.State.Object(id)).Toughness));
    }

    [Fact]
    public void Lilianas_talent_kills_what_hit_her()
    {
        var game = Start(new Eager());
        var walker = Put(game, Cards.Vanilla("Walker", "{3}", 0, 0, "Test") with { Types = ["Planeswalker"] }, P0);
        game.Emit(new CountersChanged(walker, "loyalty", 5));
        Wear(game, "Liliana's Talent", P0, walker);
        var foe = Put(game, Creature("Foe", 2, 2), P1);
        game.Emit(new DamageDealt(foe, TargetRef.Of(walker), 2, true));
        Settle(game);
        Assert.Equal((Zone.Graveyard, Zone.Battlefield), (In(game, foe), In(game, walker)));
    }

    [Fact]
    public void Swooping_pteranodon_drops_the_creature()
    {
        var game = Start(new Eager());
        var foe = Put(game, Creature("Foe", 2, 3), P1);
        var land = Put(game, Printed("Mountain"), P0);
        Put(game, Printed("Swooping Pteranodon"), P0);
        Settle(game);
        Assert.Equal(P0, game.State.Object(foe).Controller);
        Begin(game, Step.End);
        Assert.Equal((Zone.Graveyard, Zone.Battlefield), (In(game, foe), In(game, land)));
    }

    [Fact]
    public void Rally_the_righteous_pumps_all_of_the_color()
    {
        var game = Start(new Eager());
        var a = Put(game, Creature("A", 2, 2), P0);
        var b = Put(game, Creature("B", 2, 2), P0);
        var c = Put(game, Cards.Vanilla("C", "{U}", 2, 2, "Bear"), P0);
        FreeCast(game, Put(game, Printed("Rally the Righteous"), P0, Zone.Hand));
        Assert.Contains((Power(game, a), Power(game, b), Power(game, c)), new[] { (4, 4, 2), (2, 2, 4) });
    }

    [Fact]
    public void Reins_of_power_trades_and_hastens()
    {
        var game = Start(new Eager(face: true));
        var mine = Put(game, Creature("Mine", 2, 2), P0);
        var foe = Put(game, Creature("Foe", 2, 2), P1);
        FreeCast(game, Put(game, Printed("Reins of Power"), P0, Zone.Hand));
        Assert.Equal((P1, P0), (game.State.Object(mine).Controller, game.State.Object(foe).Controller));
        Assert.True(Has(game, foe, "Haste") && Has(game, mine, "Haste"));
    }

    [Fact]
    public void Rhino_shares_out_three_counters()
    {
        var game = Start(new Most());
        Put(game, Mv("Relic", 1, "Artifact"), P1);
        var bears = Enumerable.Range(0, 3).Select(i => Put(game, Creature("Bear " + i, 2, 2), P0)).ToList();
        Put(game, Printed("Rhino, Terrible Trampler"), P0);
        Settle(game);
        Assert.Equal(3, bears.Sum(x => Counters(game, x)));
        Assert.All(bears.Where(x => Counters(game, x) > 0), x => Assert.True(Has(game, x, "Trample")));
    }

    [Theory]
    [InlineData("Vehicle", true)]
    [InlineData("Treasure", false)]
    public void Tune_up_starts_a_vehicle(string subtype, bool creature)
    {
        var game = Start(new Eager());
        var id = Put(game, Cards.Vanilla("Thing", "{2}", 3, 3, subtype) with { Types = ["Artifact"] }, P0, Zone.Graveyard);
        FreeCast(game, Put(game, Printed("Tune Up"), P0, Zone.Hand));
        Assert.Equal((Zone.Battlefield, creature), (In(game, id), Is(game, id, "Creature")));
    }

    [Theory]
    [InlineData(4, 6)]
    [InlineData(0, 4)]
    public void Beastie_beatdown_with_delirium(int types, int damage)
    {
        var game = Start(new Eager());
        foreach (var type in new[] { "Artifact", "Land", "Instant", "Creature" }.Take(types))
            Put(game, Mv("Old " + type, 1, type), P0, Zone.Graveyard);
        Put(game, Creature("Mine", 4, 4), P0);
        var foe = Put(game, Creature("Foe", 2, 9), P1);
        FreeCast(game, Put(game, Printed("Beastie Beatdown"), P0, Zone.Hand));
        Assert.Equal(damage, game.State.Object(foe).Damage);
    }

    [Theory]
    [InlineData(4, true)]
    [InlineData(2, false)]
    public void Temur_battle_rage_tramples(int power, bool trample)
    {
        var game = Start(new Eager());
        var mine = Put(game, Creature("Mine", power, 4), P0);
        FreeCast(game, Put(game, Printed("Temur Battle Rage"), P0, Zone.Hand));
        Assert.Equal((true, trample), (Has(game, mine, "DoubleStrike"), Has(game, mine, "Trample")));
    }

    [Theory]
    [InlineData("Soul Scourge", 3)]
    [InlineData("Laquatus's Champion", 6)]
    public void The_life_comes_back(string card, int life)
    {
        var game = Start(new Eager(face: true));
        var id = Put(game, Printed(card), P0);
        Settle(game);
        Assert.Equal(20 - life, Life(game, P1));
        game.MoveToZone(id, Zone.Graveyard);
        Settle(game);
        Assert.Equal(20, Life(game, P1));
    }

    [Theory]
    [InlineData(true, 5)]
    [InlineData(false, 3)]
    public void Pyromancers_gauntlet_adds_two(bool gauntlet, int damage)
    {
        var game = Start(new Eager(face: true));
        if (gauntlet)
            Put(game, Printed("Pyromancer's Gauntlet"), P0);
        FreeCast(game, Put(game, Printed("Lightning Bolt"), P0, Zone.Hand));
        Assert.Equal(20 - damage, Life(game, P1));
    }
}
