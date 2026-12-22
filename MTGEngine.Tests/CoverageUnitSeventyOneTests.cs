using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Coverage unit 71: "instead", "twice" and "this way", played out.</summary>
public sealed class CoverageUnitSeventyOneTests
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

    [Theory]
    [InlineData(2, false, true)]
    [InlineData(4, false, false)]
    [InlineData(4, true, true)]
    [InlineData(5, true, false)]
    public void Fatal_push_reaches_four_after_a_revolt(int value, bool revolt, bool destroyed)
    {
        var game = Start(new Fed("Foe"));
        var foe = Put(game, Cards.Vanilla("Foe", $"{{{value}}}", 2, 2, "Bear"), P1);
        var own = Put(game, Mv("Relic", 1, "Artifact"), P0);
        if (revolt)
            game.MoveToZone(own, Zone.Graveyard);
        FreeCast(game, Put(game, Printed("Fatal Push"), P0, Zone.Hand));
        Assert.Equal(destroyed ? Zone.Graveyard : Zone.Battlefield, In(game, foe));
    }

    [Theory]
    [InlineData("Precipitous Drop", 3, 8)]
    [InlineData("So Tiny", 3, 10)]
    [InlineData("So Tiny", 7, 10)]
    public void What_an_aura_takes_away(string card, int buried, int size)
    {
        var game = Start(new Eager());
        for (var i = 0; i < buried; i++)
            Put(game, Mv("Old " + i, 1, "Artifact"), P1, Zone.Graveyard);
        var foe = Put(game, Creature("Foe", size, size), P1);
        Wear(game, card, P0, foe);
        Assert.Equal(size - (card == "So Tiny" && buried >= 7 ? 6 : 2), Power(game, foe));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(8, 3)]
    public void Mind_carver_is_sharper_with_a_full_graveyard(int buried, int bonus)
    {
        var game = Start(new Eager());
        for (var i = 0; i < buried; i++)
            Put(game, Mv("Old " + i, 1, "Artifact"), P1, Zone.Graveyard);
        var bear = Put(game, Creature("Bear", 2, 2), P0);
        Wear(game, "Mind Carver", P0, bear);
        Assert.Equal(2 + bonus, Power(game, bear));
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 3)]
    public void Searing_blaze_burns_more_after_a_land(bool landed, int damage)
    {
        var game = Start(new AtThem());
        var foe = Put(game, Creature("Foe", 2, 9), P1);
        if (landed)
            Put(game, Printed("Mountain"), P0);
        FreeCast(game, Put(game, Printed("Searing Blaze"), P0, Zone.Hand));
        Assert.Equal((damage, 20 - damage), (game.State.Object(foe).Damage, Life(game, P1)));
    }

    [Theory]
    [InlineData(20, false)]
    [InlineData(5, true)]
    public void Faiths_shield_covers_everything_when_low(int life, bool all)
    {
        var game = Start(new Fed("Mine"));
        game.Emit(new LifeChanged(P0, life - 20, "test"));
        var mine = Put(game, Creature("Mine", 2, 2), P0);
        var other = Put(game, Creature("Other", 2, 2), P0);
        FreeCast(game, Put(game, Printed("Faith's Shield"), P0, Zone.Hand));
        bool Safe(ObjectId id) => Now(game, id).Keywords.Any(x => x.StartsWith("Protection"));
        Assert.Equal((true, all), (Safe(mine), Safe(other)));
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 2)]
    public void Secrets_of_the_key_investigates_twice_from_the_graveyard(bool flashback, int clues)
    {
        var game = Start(new Eager());
        FreeCast(game, Put(game, Printed("Secrets of the Key"), P0, flashback ? Zone.Graveyard : Zone.Hand));
        Assert.Equal(clues, Tokens(game, 0).Count);
    }

    [Theory]
    [InlineData(2, 1)]
    [InlineData(5, 2)]
    public void See_the_unwritten_puts_two_with_a_big_creature(int power, int put)
    {
        var game = Start(new Eager());
        Put(game, Creature("Big", power, 5), P0);
        var cards = Enumerable.Range(0, 3).Select(i => Put(game, Creature("Card " + i, 1, 1), P0, Zone.Library)).ToList();
        foreach (var id in cards)
        {
            game.MoveToZone(id, Zone.Hand);
            game.MoveToZone(id, Zone.Library, position: 0);
        }
        FreeCast(game, Put(game, Printed("See the Unwritten"), P0, Zone.Hand));
        Assert.Equal(put, cards.Count(x => In(game, x) == Zone.Battlefield));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(2, 2)]
    public void Gather_the_pack_takes_two_by_mastery(int spells, int taken)
    {
        var game = Start(new Eager());
        for (var i = 0; i < spells; i++)
            Put(game, Mv("Old " + i, 1, "Instant"), P0, Zone.Graveyard);
        var cards = Enumerable.Range(0, 3).Select(i => Put(game, Creature("Card " + i, 1, 1), P0, Zone.Hand)).ToList();
        foreach (var id in cards)
            game.MoveToZone(id, Zone.Library, position: 0);
        FreeCast(game, Put(game, Printed("Gather the Pack"), P0, Zone.Hand));
        Assert.Equal((taken, 3 - taken), (cards.Count(x => In(game, x) == Zone.Hand), cards.Count(x => In(game, x) == Zone.Graveyard)));
    }

    [Fact]
    public void Kwain_gives_life_to_those_who_drew()
    {
        var game = Start(new Eager(), new Eager(yes: false));
        var kwain = Put(game, Printed("Kwain, Itinerant Meddler"), P0);
        Next(game, P0);
        var (a, b) = (Life(game, P0), Life(game, P1));
        Activate(game, kwain);
        Assert.Equal((a + 1, b), (Life(game, P0), Life(game, P1)));
    }

    [Fact]
    public void Cut_a_deal_draws_one_for_the_opponent_who_drew()
    {
        var game = Start(new Eager());
        EmptyHand(game, P0);
        EmptyHand(game, P1);
        FreeCast(game, Put(game, Printed("Cut a Deal"), P0, Zone.Hand));
        Assert.Equal((1, 1), (Hand(game), game.State.Player(P1).Hand.Count));
    }

    [Fact]
    public void Veterans_voice_helps_another_creature()
    {
        var game = Start(new Eager());
        var speaker = Put(game, Creature("Speaker", 1, 1), P0);
        var other = Put(game, Creature("Other", 2, 2), P0);
        var voice = Wear(game, "Veteran's Voice", P0, speaker);
        Next(game, P0);
        Activate(game, voice);
        Assert.Equal((true, 1, 4), (game.State.Object(speaker).Tapped, Power(game, speaker), Power(game, other)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void Rootwire_amalgam_leaves_a_golem_three_times_its_size(int counters)
    {
        var game = Start(new Eager());
        var amalgam = Put(game, Printed("Rootwire Amalgam"), P0);
        if (counters > 0)
            game.Emit(new CountersChanged(amalgam, "+1/+1", counters));
        var power = Power(game, amalgam);
        Next(game, P0);
        Begin(game, Step.Main1);
        Mana(game, (Color.Green, 5));
        Activate(game, amalgam);
        var golem = Assert.Single(Tokens(game, 0));
        Assert.Equal((power * 3, true), (Power(game, golem.Id), Has(game, golem.Id, "Haste")));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(4, true)]
    public void Stubborn_denial_counters_outright_with_a_big_creature(int power, bool countered)
    {
        var game = Start(new Eager());
        if (power > 0)
            Put(game, Creature("Big", power, 5), P0);
        var spell = Put(game, Mv("Rite", 2, "Sorcery"), P1, Zone.Hand);
        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        Begin(game, Step.Main1, P1);
        Mana(game, P1, 5);
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == spell), P1);
        var denial = Put(game, Printed("Stubborn Denial"), P0, Zone.Hand);
        Mana(game, (Color.Blue, 1));
        Cast(game, denial);
        Assert.Contains(game.Log, x => x is ResolutionBegan);
        Assert.Equal(!countered, game.Log.OfType<UnlessPaidDecided>().Any(x => x.Paid));
    }

    [Fact]
    public void Read_the_runes_discards_for_each_card_or_sacrifices()
    {
        var game = Start(new Eager(yes: false));
        EmptyHand(game, P0);
        var spell = Put(game, Printed("Read the Runes"), P0, Zone.Hand);
        Mana(game, (Color.Blue, 4));
        Cast(game, spell);
        Assert.Equal((0, 4), (Hand(game), game.State.Player(P0).Graveyard.Count));
    }

    [Fact]
    public void Stargaze_looks_at_twice_as_many()
    {
        var game = Start(new Eager());
        EmptyHand(game, P0);
        var spell = Put(game, Printed("Stargaze"), P0, Zone.Hand);
        Mana(game, (Color.Black, 5));
        Cast(game, spell);
        Assert.Equal((3, 4, 17), (Hand(game), game.State.Player(P0).Graveyard.Count, Life(game, P0)));
    }

    [Theory]
    [InlineData(false, 2)]
    [InlineData(true, 4)]
    public void Shower_of_coals_burns_hotter_past_the_threshold(bool full, int damage)
    {
        var game = Start(new Fed("Foe"));
        for (var i = 0; i < 7 && full; i++)
            Put(game, Mv("Old " + i, 1, "Artifact"), P0, Zone.Graveyard);
        var foe = Put(game, Creature("Foe", 2, 9), P1);
        FreeCast(game, Put(game, Printed("Shower of Coals"), P0, Zone.Hand));
        Assert.Equal(damage, game.State.Object(foe).Damage);
    }

    [Theory]
    [InlineData("Ram Through", 3)]
    [InlineData("Flame Spill", 2)]
    [InlineData("Pigment Storm", 3)]
    public void The_excess_goes_to_the_controller(string card, int excess)
    {
        var game = Start(new Eager());
        var foe = Put(game, Creature("Foe", 2, 2), P1);
        if (card == "Ram Through")
            Put(game, Creature("Ram", 5, 5) with { Keywords = ["Trample"] }, P0);
        FreeCast(game, Put(game, Printed(card), P0, Zone.Hand));
        Assert.Equal((Zone.Graveyard, 20 - excess), (In(game, foe), Life(game, P1)));
    }

    [Theory]
    [InlineData("Remand", Zone.Hand)]
    [InlineData("Memory Lapse", Zone.Library)]
    [InlineData("Lapse of Certainty", Zone.Library)]
    [InlineData("Hinder", Zone.Library)]
    [InlineData("Desertion", Zone.Battlefield)]
    [InlineData("Kheru Spellsnatcher", Zone.Exile)]
    [InlineData("Thranduil's Decree", Zone.Exile)]
    public void Where_the_countered_spell_goes(string card, Zone zone)
    {
        var game = Start(new Eager());
        var spell = Put(game, Creature("Beast", 2, 2), P1, Zone.Hand);
        var holder = card == "Kheru Spellsnatcher" ? Put(game, Printed(card), P0) : default;
        if (card == "Kheru Spellsnatcher")
            game.Emit(new TurnedFace(holder, true));
        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        Begin(game, Step.Main1, P1);
        game.Emit(new ManaAdded(P1, Color.Green, 2, null));
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == spell), P1);
        if (card == "Kheru Spellsnatcher")
            game.TurnUp(holder, pay: false);
        else
            FreeCast(game, Put(game, Printed(card), P0, Zone.Hand));
        Settle(game);
        Assert.Equal(zone, In(game, spell));
        if (card == "Desertion")
            Assert.Equal(P0, game.State.Object(spell).Controller);
    }

    /// <summary>Aims at the opponent, or at what is theirs where no player will do.</summary>
    sealed class AtThem : IDecisionMaker
    {
        readonly Eager _else = new();

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseTargets targets && targets.Candidates.Where(x => x.IsPlayer && x.Player == P1).ToList() is { Count: > 0 } them
                ? DecisionResponse.Of(them.Take(1)) : _else.Decide(state, decision);
    }

    [Theory]
    [InlineData("Glissa, Herald of Predation")]
    [InlineData("Leonardo, Sewer Samurai")]
    [InlineData("Noctis, Prince of Lucis")]
    [InlineData("Mikey & Don, Party Planners")]
    public void Keeps_its_printed_size(string card)
    {
        var game = Start(new Eager());
        var id = Put(game, Printed(card), P0);
        var printed = game.State.Object(id).Card;
        Assert.Equal((Zone.Battlefield, printed.Subtypes.Count, false), (In(game, id), Traits(game, id).Subtypes.Count, Is(game, id, "Artifact")));
        Assert.True(Power(game, id) > 0);
    }

    [Theory]
    [InlineData(1, 5, true)]
    [InlineData(5, 1, true)]
    [InlineData(3, 3, false)]
    public void Leonardo_casts_what_is_small_either_way(int power, int toughness, bool castable)
    {
        var game = Start(new Eager());
        Put(game, Printed("Leonardo, Sewer Samurai"), P0);
        var card = Put(game, Cards.Vanilla("Small", "{1}", power, toughness, "Bear"), P0, Zone.Graveyard);
        Begin(game, Step.Main1);
        Mana(game, (Color.Green, 1));
        game.Emit(new PriorityGiven(P0));
        Assert.Equal(castable, CanCast(game, card));
        if (!castable)
            return;
        Cast(game, card);
        Assert.Equal((Zone.Battlefield, 1), (In(game, card), Counters(game, card, "finality")));
    }

    [Fact]
    public void Noctis_charges_three_life_and_marks_the_artifact()
    {
        var game = Start(new Eager());
        Put(game, Printed("Noctis, Prince of Lucis"), P0);
        var card = Put(game, Mv("Relic", 1, "Artifact"), P0, Zone.Graveyard);
        Begin(game, Step.Main1);
        Mana(game, (Color.Green, 1));
        Cast(game, card);
        Assert.Equal((Zone.Battlefield, 1, 17), (In(game, card), Counters(game, card, "finality"), Life(game, P0)));
    }

    [Fact]
    public void Mikey_and_don_grow_what_comes_from_the_top()
    {
        var game = Start(new Eager());
        Put(game, Printed("Mikey & Don, Party Planners"), P0);
        var top = Top(game, Cards.Vanilla("Shell", "{1}", 2, 2, "Turtle"), P0);
        var held = Put(game, Cards.Vanilla("Held", "{1}", 2, 2, "Turtle"), P0, Zone.Hand);
        Begin(game, Step.Main1);
        Mana(game, (Color.Green, 2));
        Cast(game, held);
        Begin(game, Step.Main1);
        Cast(game, top);
        Assert.Equal((0, 1), (Counters(game, held), Counters(game, top)));
    }

    [Theory]
    [InlineData(0, 2)]
    [InlineData(1, 1)]
    [InlineData(2, 0)]
    public void Expand_the_sphere_proliferates_for_each_land_missing(int lands, int times)
    {
        var game = Start(new Eager());
        var marked = Put(game, Creature("Marked", 2, 2), P0);
        game.Emit(new CountersChanged(marked, "+1/+1", 1));
        for (var i = 0; i < 6; i++)
            Top(game, i < lands ? Printed("Mountain") : Creature("Card " + i, 1, 1), P0);
        var before = On(game, P0, x => x.Card.Name == "Mountain");
        FreeCast(game, Put(game, Printed("Expand the Sphere"), P0, Zone.Hand));
        Assert.Equal((lands, 1 + times), (On(game, P0, x => x.Card.Name == "Mountain") - before, Counters(game, marked)));
    }

    [Theory]
    [InlineData(0, 2)]
    [InlineData(2, 3)]
    public void Nissas_pilgrimage_finds_a_third_by_mastery(int spells, int found)
    {
        var game = Start(new Eager());
        EmptyHand(game, P0);
        for (var i = 0; i < spells; i++)
            Put(game, Mv("Old " + i, 1, "Instant"), P0, Zone.Graveyard);
        var before = On(game, P0, x => x.Card.Name == "Forest");
        FreeCast(game, Put(game, Printed("Nissa's Pilgrimage"), P0, Zone.Hand));
        Assert.Equal((1, found - 1), (On(game, P0, x => x.Card.Name == "Forest") - before, Hand(game)));
    }

    [Theory]
    [InlineData(3, true)]
    [InlineData(4, false)]
    public void Thassas_intervention_asks_twice_x(int spare, bool countered)
    {
        var game = Start(new Eager(option: 1), new Eager());
        var beast = Put(game, Cards.Vanilla("Beast", "{1}", 2, 2, "Bear"), P1, Zone.Hand);
        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        Begin(game, Step.Main1, P1);
        game.Emit(new ManaAdded(P1, Color.Green, 1 + spare, null));
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == beast), P1);
        var held = Put(game, Printed("Thassa's Intervention"), P0, Zone.Hand);
        Mana(game, (Color.Blue, 4));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Last(x => x.Card == held), P0);
        Settle(game);
        Assert.Equal(countered ? Zone.Graveyard : Zone.Battlefield, In(game, beast));
    }

    [Fact]
    public void Ashiok_exiles_cards_for_life()
    {
        var game = Start(new Eager());
        Put(game, Printed("Ashiok, Wicked Manipulator"), P0);
        Put(game, Printed("Noctis, Prince of Lucis"), P0);
        var card = Put(game, Mv("Relic", 1, "Artifact"), P0, Zone.Graveyard);
        var library = game.State.Player(P0).Library.Count;
        Begin(game, Step.Main1);
        Mana(game, (Color.Green, 1));
        Cast(game, card);
        Assert.Equal((20, library - 3, Zone.Battlefield), (Life(game, P0), game.State.Player(P0).Library.Count, In(game, card)));
    }

    [Theory]
    [InlineData("Glissa, Herald of Predation", 2)]
    [InlineData("Glistening Dawn", 3)]
    public void Incubates_twice(string card, int counters)
    {
        var game = Start(new Eager());
        for (var i = 0; i < 3; i++)
            Put(game, Printed("Mountain"), P0);
        if (card == "Glistening Dawn")
            FreeCast(game, Put(game, Printed(card), P0, Zone.Hand));
        else
        {
            Put(game, Printed(card), P0);
            To(game, Step.BeginCombat, P0);
            Settle(game);
        }
        var lands = On(game, P0, x => x.Card.Types.Contains("Land"));
        Assert.Equal([card == "Glistening Dawn" ? lands : counters, card == "Glistening Dawn" ? lands : counters], Tokens(game, 0).Select(x => x.CountersOf("+1/+1")));
    }

    [Theory]
    [InlineData("The Chase Is On")]
    [InlineData("Toxin Analysis")]
    [InlineData("Auspicious Arrival")]
    [InlineData("Panther Pounce")]
    [InlineData("Confront the Unknown")]
    [InlineData("On the Job")]
    [InlineData("Survive the Night")]
    [InlineData("Expose Evil")]
    [InlineData("Press for Answers")]
    [InlineData("Jace's Scrutiny")]
    public void The_clue_is_the_only_artifact(string card)
    {
        var game = Start(new Eager());
        var bear = Put(game, Creature("Bear", 2, 5), P0);
        var foe = Put(game, Creature("Foe", 2, 5), P1);
        FreeCast(game, Put(game, Printed(card), P0, Zone.Hand));
        Assert.Equal((false, false), (Is(game, bear, "Artifact"), Is(game, foe, "Artifact")));
        Assert.Equal((0, 0), (Traits(game, bear).Abilities.Count, Traits(game, foe).Abilities.Count));
        var clue = Assert.Single(Tokens(game, 0).Concat(Tokens(game, 1)));
        Assert.True(Is(game, clue.Id, "Clue"));
    }

    [Fact]
    public void Drag_the_canal_makes_a_plain_detective()
    {
        var game = Start(new Eager());
        FreeCast(game, Put(game, Printed("Drag the Canal"), P0, Zone.Hand));
        Assert.False(Is(game, Assert.Single(Tokens(game, 0)).Id, "Artifact"));
    }

    [Fact]
    public void Blue_dragons_breath_ends_for_all_three()
    {
        var game = Start(new Eager());
        var foes = new[] { 0, 1, 2 }.Select(i => Put(game, Creature("Foe " + i, 9, 9), P1)).ToList();
        Enter(game, "Blue Dragon");
        Assert.Equal([6, 7, 8], foes.Select(x => Power(game, x)).Order());
        Next(game, P1);
        Assert.Equal([6, 7, 8], foes.Select(x => Power(game, x)).Order());
        Next(game, P0);
        Assert.Equal([9, 9, 9], foes.Select(x => Power(game, x)));
    }

    static void Rich(Game game) => Mana(game, (Color.White, 4), (Color.Blue, 4), (Color.Black, 4), (Color.Red, 4), (Color.Green, 4));

    [Fact]
    public void Felhide_spiritbinders_token_has_the_haste_and_is_the_one_exiled()
    {
        var game = Start(new Eager());
        var binder = Put(game, Printed("Felhide Spiritbinder"), P0);
        var model = Put(game, Creature("Model", 2, 2), P0);
        Begin(game, Step.Main1);
        Rich(game);
        game.Emit(new Tapped(binder));
        game.Emit(new Untapped(binder));
        Settle(game);
        var token = Assert.Single(Tokens(game, 0));
        Assert.Equal((true, true, false), (Has(game, token.Id, "Haste"), Is(game, token.Id, "Enchantment"), Has(game, model, "Haste")));
        Begin(game, Step.End);
        Assert.Empty(Tokens(game, 0));
        Assert.Equal(Zone.Battlefield, In(game, model));
    }

    [Fact]
    public void Felhide_spiritbinder_does_nothing_unpaid()
    {
        var game = Start(new Eager(yes: false));
        var binder = Put(game, Printed("Felhide Spiritbinder"), P0);
        var model = Put(game, Creature("Model", 2, 2), P0);
        game.Emit(new Tapped(binder));
        game.Emit(new Untapped(binder));
        Settle(game);
        Begin(game, Step.End);
        Assert.Equal((Zone.Battlefield, Zone.Battlefield, 0), (In(game, model), In(game, binder), Tokens(game, 0).Count));
        Assert.False(Has(game, model, "Haste") || Has(game, binder, "Haste"));
    }

    [Fact]
    public void Ultron_makes_a_robot_of_the_token()
    {
        var game = Start(new Eager());
        Put(game, Printed("Ultron, Artificial Malevolence"), P0);
        Begin(game, Step.Main1);
        Rich(game);
        var relic = Put(game, Mv("Relic", 1, "Artifact"), P0);
        Settle(game);
        var token = Assert.Single(Tokens(game, 0));
        Assert.Equal((true, 2, false), (Is(game, token.Id, "Robot"), Power(game, token.Id), Is(game, relic, "Creature")));
    }

    [Fact]
    public void Brenards_golem_can_be_eaten()
    {
        var game = Start(new Eager());
        Put(game, Printed("Brenard, Ginger Sculptor"), P0);
        game.MoveToZone(Put(game, Creature("Model", 2, 2), P0), Zone.Graveyard);
        Settle(game);
        var token = Assert.Single(Tokens(game, 0));
        Assert.Equal((3, true), (Power(game, token.Id), Is(game, token.Id, "Golem")));
        Next(game, P0);
        game.Emit(new SummoningSicknessCleared(P0));
        Begin(game, Step.Main1);
        Mana(game, (Color.Green, 2));
        var life = Life(game, P0);
        Activate(game, token.Id);
        Assert.Equal((life + 3, 0), (Life(game, P0), Tokens(game, 0).Count));
    }

    [Fact]
    public void Hofris_spirit_gives_the_card_back_to_the_graveyard()
    {
        var game = Start(new Eager());
        Put(game, Printed("Hofri Ghostforge"), P0);
        var model = Put(game, Creature("Model", 2, 2), P0);
        game.MoveToZone(model, Zone.Graveyard);
        Settle(game);
        Assert.Equal(Zone.Exile, In(game, model));
        var token = Assert.Single(Tokens(game, 0));
        Assert.True(Is(game, token.Id, "Spirit"));
        game.MoveToZone(token.Id, Zone.Exile);
        Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, model));
    }

    [Fact]
    public void Every_clone_of_shredder_is_a_mutant()
    {
        var game = Start(new Eager());
        Put(game, Creature("Model", 2, 2), P0, Zone.Graveyard);
        var saga = Put(game, Printed("The Cloning of Shredder"), P0);
        Settle(game);
        for (var i = 0; i < 2; i++)
        {
            game.Emit(new CountersChanged(saga, "lore", 1));
            Settle(game);
        }
        Assert.Equal([true, true, true], Tokens(game, 0).Select(x => Is(game, x.Id, "Mutant") && Is(game, x.Id, "Bear")));
    }

    [Theory]
    [InlineData("{1}", true)]
    [InlineData("{2}", false)]
    public void Jackal_copies_what_costs_its_power(string cost, bool copied)
    {
        var game = Start(new Eager());
        var jackal = Put(game, Printed("Jackal, Genius Geneticist"), P0);
        var card = Put(game, Cards.Vanilla("Model", cost, 2, 2, "Bear") with { Supertypes = ["Legendary"] }, P0, Zone.Hand);
        Begin(game, Step.Main1);
        Rich(game);
        Cast(game, card);
        Assert.Equal((copied ? 1 : 0, copied ? 1 : 0, Zone.Battlefield), (Tokens(game, 0).Count, Counters(game, jackal), In(game, card)));
    }

    [Theory]
    [InlineData("Phantasmal Image", true)]
    [InlineData("Machine God's Effigy", true)]
    public void The_copy_has_the_ability_and_only_the_copy(string card, bool copy)
    {
        var game = Start(new Eager(yes: copy));
        var model = Put(game, Creature("Model", 2, 2), P1);
        var id = Enter(game, card);
        game.MoveToZone(model, Zone.Exile);
        Assert.Equal((copy ? 1 : 0, copy ? 2 : 0), (Traits(game, id).Abilities.Count(x => x is ActivatedAbility or TriggeredAbility), Power(game, id)));
        if (card == "Phantasmal Image")
        {
            FreeCast(game, Put(game, Printed("Giant Growth"), P0, Zone.Hand));
            Assert.Equal(Zone.Graveyard, In(game, id));
        }
    }

    [Fact]
    public void Mirage_phalanx_exiles_the_token_after_combat()
    {
        var game = Start(new Eager());
        var phalanx = Put(game, Printed("Mirage Phalanx"), P0);
        var model = Put(game, Creature("Model", 2, 2), P0);
        game.Emit(new Paired(phalanx, model));
        To(game, Step.BeginCombat, P0);
        Settle(game);
        var tokens = Tokens(game, 0);
        Assert.Equal((2, true), (tokens.Count, tokens.All(x => Has(game, x.Id, "Haste") && !Has(game, x.Id, "Soulbond"))));
        To(game, Step.EndCombat, P0);
        Settle(game);
        Assert.Equal((0, Zone.Battlefield, Zone.Battlefield), (Tokens(game, 0).Count, In(game, phalanx), In(game, model)));
    }

    [Fact]
    public void Krenkos_goblin_has_the_haste()
    {
        var game = Start(new Eager());
        Put(game, Printed("Krenko, Baron of Tin Street"), P0);
        Rich(game);
        game.MoveToZone(Put(game, Mv("Relic", 1, "Artifact"), P0), Zone.Graveyard);
        Settle(game);
        Assert.True(Has(game, Assert.Single(Tokens(game, 0)).Id, "Haste"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Songbirds_blessing_keeps_the_aura(bool put)
    {
        var game = Start(new Eager(yes: put));
        var bear = Put(game, Creature("Bear", 2, 2), P0);
        Wear(game, "Songbirds' Blessing", P0, bear);
        var aura = Top(game, Printed("Rancor"), P0);
        Attack(game, bear);
        Settle(game);
        Assert.Equal((Zone.Battlefield, put ? Zone.Battlefield : Zone.Hand), (In(game, bear), In(game, aura)));
    }

    [Theory]
    [InlineData(1, Zone.Battlefield)]
    [InlineData(9, Zone.Hand)]
    public void Part_in_friendship_brings_the_one_revealed(int value, Zone zone)
    {
        var game = Start(new Eager());
        Put(game, Printed("Part in Friendship"), P0);
        for (var i = 0; i < 3; i++)
            Put(game, Printed("Mountain"), P0);
        var found = Top(game, Cards.Vanilla("Found", $"{{{value}}}", 2, 2, "Bear"), P0);
        var bear = Put(game, Creature("Bear", 2, 2), P0);
        game.MoveToZone(bear, Zone.Graveyard);
        Settle(game);
        Assert.Equal((Zone.Graveyard, zone), (In(game, bear), In(game, found)));
    }

    [Fact]
    public void Elemental_masterys_tokens_go_and_the_creature_stays()
    {
        var game = Start(new Eager());
        var bear = Put(game, Creature("Bear", 3, 3), P0);
        Wear(game, "Elemental Mastery", P0, bear);
        Begin(game, Step.Main1);
        Activate(game, bear);
        Assert.Equal(3, Tokens(game, 0).Count);
        Begin(game, Step.End);
        Assert.Equal((0, Zone.Battlefield), (Tokens(game, 0).Count, In(game, bear)));
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Fishing_gear_lands_the_top_card_or_a_fish(bool permanent, bool take)
    {
        var game = Start(new Eager(yes: take));
        var bear = Put(game, Creature("Bear", 2, 2), P0);
        Wear(game, "Fishing Gear", P0, bear);
        var top = Top(game, permanent ? Creature("Catch", 1, 1) : Mv("Rite", 1, "Sorcery"), P1);
        Hit(game, bear, P1, 2);
        Settle(game);
        var caught = permanent && take;
        Assert.Equal((Zone.Battlefield, caught ? Zone.Battlefield : Zone.Exile, caught ? 0 : 1), (In(game, bear), In(game, top), Tokens(game, 0).Count));
        if (caught)
            Assert.Equal(P0, game.State.Object(top).Controller);
    }

    [Theory]
    [InlineData("Grip of Phyresis", "")]
    [InlineData("Nahiri, the Lithomancer", "+2")]
    [InlineData("Nahiri, Heir of the Ancients", "+1")]
    public void The_new_token_wears_the_equipment(string card, string loyalty)
    {
        var game = Start(new Eager());
        var blade = Put(game, Printed("Vulshok Morningstar"), loyalty == "" ? P1 : P0);
        if (loyalty == "")
            FreeCast(game, Put(game, Printed(card), P0, Zone.Hand));
        else
        {
            var walker = Put(game, Printed(card), P0);
            Begin(game, Step.Main1);
            Turn(game, walker, loyalty);
        }
        Assert.Equal(Assert.Single(Tokens(game, 0)).Id, game.State.Object(blade).AttachedTo);
        Assert.Equal(P0, game.State.Object(blade).Controller);
    }

    [Theory]
    [InlineData("Goblin", Zone.Battlefield)]
    [InlineData("Bear", Zone.Graveyard)]
    public void Skirk_drill_sergeant_puts_down_the_goblin_revealed(string type, Zone zone)
    {
        var game = Start(new Eager());
        Put(game, Printed("Skirk Drill Sergeant"), P0);
        Rich(game);
        var top = Top(game, Creature("Next", 1, 1, type), P0);
        var goblin = Put(game, Creature("Grunt", 1, 1, "Goblin"), P0);
        game.MoveToZone(goblin, Zone.Graveyard);
        Settle(game);
        Assert.Equal((Zone.Graveyard, zone), (In(game, goblin), In(game, top)));
    }

    [Fact]
    public void Realmbreakers_land_is_exiled_when_it_leaves()
    {
        var game = Start(new Eager());
        var tree = Put(game, Printed("Realmbreaker, the Invasion Tree"), P0);
        var land = Top(game, Printed("Mountain"), P1);
        Next(game, P0);
        Begin(game, Step.Main1);
        Mana(game, (Color.Green, 2));
        Activate(game, tree);
        var got = game.State.Battlefield.Single(x => x.Controller == P0 && x.Card.IsLand).Id;
        Assert.True(game.State.Object(got).Tapped);
        game.MoveToZone(got, Zone.Graveyard);
        Assert.Equal(Zone.Exile, In(game, got));
        Assert.NotEqual(default, land);
    }

    [Fact]
    public void Lazotep_quarry_copies_the_creature_card()
    {
        var game = Start(new Eager());
        var quarry = Put(game, Printed("Lazotep Quarry"), P0);
        Put(game, Cards.Vanilla("Model", "{1}", 1, 1, "Bear"), P0, Zone.Graveyard);
        Next(game, P0);
        Begin(game, Step.Main1);
        Mana(game, (Color.Green, 3));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Last(x => x.Source == quarry), P0);
        Settle(game);
        var token = Assert.Single(Tokens(game, 0));
        Assert.Equal(("Model", 4, true), (token.Card.Name, Power(game, token.Id), Is(game, token.Id, "Zombie")));
    }

    [Fact]
    public void Esper_terras_copy_hurries_and_leaves()
    {
        var game = Start(new Eager());
        var model = Put(game, Printed("Glorious Anthem"), P0);
        var terra = Put(game, Printed("Terra, Magical Adept // Esper Terra"), P0);
        game.Emit(new Transformed(terra));
        game.Emit(new CountersChanged(terra, "lore", 1));
        Settle(game);
        var token = Assert.Single(Tokens(game, 0));
        Assert.Equal((true, false), (Has(game, token.Id, "Haste"), Has(game, model, "Haste")));
        Begin(game, Step.End);
        Assert.Empty(Tokens(game, 0));
        Assert.Equal(Zone.Battlefield, In(game, model));
    }

    [Fact]
    public void Heirloom_blade_finds_a_card_of_the_kind()
    {
        var game = Start(new Eager());
        var bear = Put(game, Creature("Bear", 2, 2), P0);
        Wear(game, "Heirloom Blade", P0, bear);
        var found = Top(game, Creature("Cub", 1, 1), P0);
        var other = Top(game, Creature("Elf", 1, 1, "Elf"), P0);
        game.MoveToZone(bear, Zone.Graveyard);
        Settle(game);
        Assert.Equal((Zone.Hand, Zone.Library, Zone.Graveyard), (In(game, found), In(game, other), In(game, bear)));
    }

    [Theory]
    [InlineData("Court of Locthwain")]
    [InlineData("Rogue Class")]
    [InlineData("Valakut Exploration")]
    [InlineData("Reno and Rude")]
    public void The_exiled_card_can_be_played(string card)
    {
        var game = Start(new Eager());
        var id = Put(game, Printed(card), P0);
        if (card == "Reno and Rude")
            Put(game, Mv("Relic", 1, "Artifact"), P0);
        var top = Top(game, Cards.Vanilla("Loot", "{B}", 1, 1, "Bear"), card == "Valakut Exploration" ? P0 : P1);
        switch (card)
        {
            case "Court of Locthwain": To(game, Step.Upkeep, P0); break;
            case "Valakut Exploration": Put(game, Printed("Mountain"), P0); break;
            case "Rogue Class": Hit(game, Put(game, Creature("Bear", 2, 2), P0), P1, 2); break;
            default: Hit(game, id, P1, 2); break;
        }
        Settle(game);
        Assert.Equal(Zone.Exile, In(game, top));
        if (card == "Rogue Class")
            return;
        Begin(game, Step.Main1);
        Mana(game, (card == "Valakut Exploration" ? Color.Black : Color.Green, 1));
        game.Emit(new PriorityGiven(P0));
        Assert.True(CanCast(game, top));
    }

    [Fact]
    public void Aspiring_champions_demon_strikes()
    {
        var game = Start(new Eager());
        var champion = Put(game, Printed("Aspiring Champion"), P0);
        var demon = Top(game, Creature("Fiend", 5, 5, "Demon"), P0);
        Hit(game, champion, P1, 2);
        Settle(game);
        Assert.Equal((Zone.Graveyard, Zone.Battlefield, 13), (In(game, champion), In(game, demon), Life(game, P1)));
    }

    [Fact]
    public void Shilgengar_makes_blood_by_the_angels_toughness()
    {
        var game = Start(new Eager());
        var shilgengar = Put(game, Printed("Shilgengar, Sire of Famine"), P0);
        Put(game, Creature("Angel", 4, 4, "Angel"), P0);
        Activate(game, shilgengar);
        Assert.Equal(4, Tokens(game, 0).Count);
    }

    [Theory]
    [InlineData("Goblin", true)]
    [InlineData("Bear", false)]
    public void Rundvelt_hordemaster_offers_goblins_only(string type, bool castable)
    {
        var game = Start(new Eager());
        Put(game, Printed("Rundvelt Hordemaster"), P0);
        var top = Top(game, Cards.Vanilla("Loot", "{1}", 1, 1, type), P0);
        game.MoveToZone(Put(game, Creature("Grunt", 1, 1, "Goblin"), P0), Zone.Graveyard);
        Settle(game);
        Assert.Equal(Zone.Exile, In(game, top));
        Begin(game, Step.Main1);
        Mana(game, (Color.Red, 1));
        game.Emit(new PriorityGiven(P0));
        Assert.Equal(castable, CanCast(game, top));
    }

    [Fact]
    public void Haste_magic_lets_the_exiled_card_be_played()
    {
        var game = Start(new Eager());
        var bear = Put(game, Creature("Bear", 2, 2), P0);
        var top = Top(game, Cards.Vanilla("Loot", "{1}", 1, 1, "Bear"), P0);
        FreeCast(game, Put(game, Printed("Haste Magic"), P0, Zone.Hand));
        Assert.Equal((5, Zone.Exile), (Power(game, bear), In(game, top)));
        Begin(game, Step.Main1);
        Mana(game, (Color.Red, 1));
        game.Emit(new PriorityGiven(P0));
        Assert.True(CanCast(game, top));
    }

    [Theory]
    [InlineData("Nemesis Trap", 1)]
    [InlineData("Hate Mirage", 2)]
    [InlineData("Red Sun's Twilight", 2)]
    public void The_borrowed_copies_go_at_the_end(string card, int count)
    {
        var game = Start(new Eager());
        var kind = card == "Red Sun's Twilight" ? "Artifact" : null;
        var foes = Enumerable.Range(0, count).Select(i => Put(game, kind is null ? Creature("Foe " + i, 2, 2) : Mv("Foe " + i, 1, kind), P1)).ToList();
        if (card == "Nemesis Trap")
        {
            game.Emit(new TurnBegan(game.State.Turn + 1, P1));
            Begin(game, Step.DeclareAttackers, P1);
            game.Emit(new AttackersDeclared(P1, [.. foes], foes.ToImmutableDictionary(x => x, _ => TargetRef.Of(P0))));
        }
        FreeCast(game, Put(game, Printed(card), P0, Zone.Hand));
        Assert.Equal(count, Tokens(game, 0).Count);
        if (card != "Nemesis Trap")
            Assert.All(Tokens(game, 0), x => Assert.True(Has(game, x.Id, "Haste")));
        Begin(game, Step.End, card == "Nemesis Trap" ? P1 : P0);
        Assert.Empty(Tokens(game, 0));
        if (card == "Hate Mirage")
            Assert.All(foes, x => Assert.Equal(Zone.Battlefield, In(game, x)));
    }

    [Theory]
    [InlineData("Kindred Charge")]
    [InlineData("Saheeli, the Gifted")]
    [InlineData("Twinflame")]
    public void Every_copy_hurries_and_goes(string card)
    {
        var game = Start(new Most());
        var mine = Enumerable.Range(0, 3).Select(i => Put(game, card == "Saheeli, the Gifted" ? Mv("Mine " + i, 1, "Artifact") : Creature("Mine " + i, 2, 2), P0)).ToList();
        if (card == "Saheeli, the Gifted")
        {
            var walker = Put(game, Printed(card), P0);
            Begin(game, Step.Main1);
            Turn(game, walker, "-7");
        }
        else
            FreeCast(game, Put(game, Printed(card), P0, Zone.Hand));
        Assert.Equal(3, Tokens(game, 0).Count);
        Assert.All(Tokens(game, 0), x => Assert.True(Has(game, x.Id, "Haste")));
        Begin(game, Step.End);
        Assert.Empty(Tokens(game, 0));
        Assert.All(mine, x => Assert.Equal((Zone.Battlefield, false), (In(game, x), Has(game, x, "Haste"))));
    }
}
