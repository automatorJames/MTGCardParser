using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Coverage unit 74: the last cards on the list, played out, played out.</summary>
public sealed class CoverageUnitSeventyFourTests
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

    static void Library(Game game, PlayerId player, params string[] names)
    {
        foreach (var name in names.Reverse())
            Top(game, Creature(name, 1, 1), player);
    }

    /// <summary>A combat of the player's, with the other defending.</summary>
    static void Combat(Game game, PlayerId attacker)
    {
        if (attacker != P0)
            game.Emit(new TurnBegan(2, attacker));
        Begin(game, Step.DeclareAttackers, attacker);
        typeof(Game).GetField("_defender", Hidden).SetValue(game, attacker == P0 ? P1 : P0);
    }

    static CardDefinition Walker(string name) => Cards.Vanilla(name, "{3}", 0, 0, "Test") with { Types = ["Planeswalker"] };

    /// <summary>Picks a planeswalker wherever there's one to choose.</summary>
    sealed class AtWalkers(int option = 0) : IDecisionMaker
    {
        readonly Eager _rest = new(option: option);

        public DecisionResponse Decide(GameState state, Decision decision) => decision is ChooseTargets targets
            && targets.Candidates.Where(x => x.IsObject && state.Object(x.Object.Value).Card.IsPlaneswalker).ToList() is { Count: > 0 } walkers
            ? DecisionResponse.Of(walkers.Take(targets.Max)) : _rest.Decide(state, decision);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Zara_borrows_a_creature_from_the_hand(bool walker)
    {
        var game = Start(walker ? new AtWalkers() : new Eager(face: true));
        var zara = Put(game, Printed("Zara, Renegade Recruiter"), P0);
        var beast = Put(game, Creature("Beast", 4, 4), P1, Zone.Hand);
        var friend = Put(game, Walker("Friend"), P1);
        game.Emit(new CountersChanged(friend, "loyalty", 5));
        Combat(game, P0);
        Attack(game, zara);
        var borrowed = game.State.Object(beast);
        Assert.Equal((Zone.Battlefield, P0, true, true), (borrowed.Zone, borrowed.Controller, borrowed.Tapped, borrowed.Attacking));
        Assert.Equal(walker ? TargetRef.Of(friend) : TargetRef.Of(P1), borrowed.AttackTarget ?? TargetRef.Of(P1));
        To(game, Step.End, P0);
        Settle(game);
        Assert.Equal((Zone.Hand, P1), (In(game, beast), game.State.Object(beast).Owner));
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Tahngarth_joins_the_attack_on_you(bool tapped, bool yes)
    {
        var game = Start(new Eager(yes: yes));
        var id = Put(game, Printed("Tahngarth, First Mate"), P0);
        if (tapped)
            game.Emit(new Tapped(id));
        var foe = Put(game, Creature("Foe", 2, 2), P1);
        Combat(game, P1);
        Attack(game, foe);
        var joined = tapped && yes;
        Assert.Equal((joined ? P1 : P0, joined), (game.State.Object(id).Controller, game.State.Object(id).Attacking));
        if (joined)
            Assert.Equal(P0, (game.State.Object(id).AttackTarget ?? TargetRef.Of(P0)).Player);
        Begin(game, Step.Main2, P1);
        Settle(game);
        Assert.Equal((P0, false), (game.State.Object(id).Controller, game.State.Object(id).Attacking));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void The_shuttle_takes_a_creature_one_way_or_another(int option)
    {
        var game = Start(new Eager(), new Eager(option: option));
        var shuttle = Put(game, Printed("Midnight Crusader Shuttle") with { Types = ["Artifact", "Creature"] }, P0);
        var foe = Put(game, Creature("Foe", 2, 2), P1);
        Combat(game, P0);
        Attack(game, shuttle);
        if (option == 0)
        {
            Assert.Equal(Zone.Graveyard, In(game, foe));
            return;
        }
        var taken = game.State.Object(foe);
        Assert.Equal((P0, true, true), (taken.Controller, taken.Tapped, taken.Attacking));
        game.Emit(new TemporaryEffectsExpired(game.State.Turn));
        Settle(game);
        Assert.Equal(P1, game.State.Object(foe).Controller);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Jin_sakai_helps_the_lone_attacker(int option)
    {
        var game = Start(new Eager(option: option));
        Put(game, Printed("Jin Sakai, Ghost of Tsushima"), P0);
        var bear = Put(game, Creature("Bear", 2, 2), P0);
        Combat(game, P0);
        Attack(game, bear);
        Assert.Equal((option == 0, option == 1), (Has(game, bear, "DoubleStrike"), Characteristics.Of(game.State, game.State.Object(bear)).Cant("BeBlocked")));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void Jin_sakai_asks_who_else_attacks_that_player(bool otherAtWalker, bool helped)
    {
        var game = Start(new Eager());
        Put(game, Printed("Jin Sakai, Ghost of Tsushima"), P0);
        var bear = Put(game, Creature("Bear", 2, 2), P0);
        var cub = Put(game, Creature("Cub", 1, 1), P0);
        var foe = Put(game, Walker("Foe"), P1);
        game.Emit(new CountersChanged(foe, "loyalty", 5));
        Combat(game, P0);
        game.Emit(new AttackersDeclared(P0, [bear, cub], new Dictionary<ObjectId, TargetRef> { [bear] = TargetRef.Of(P1), [cub] = otherAtWalker ? TargetRef.Of(foe) : TargetRef.Of(P1) }.ToImmutableDictionary()));
        Settle(game);
        Assert.Equal((helped, false), (Has(game, bear, "DoubleStrike"), Has(game, cub, "DoubleStrike")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Portal_manipulator_turns_attackers_on_the_player(bool attacking)
    {
        var game = Start(new Eager(face: true));
        var bear = Put(game, Creature("Bear", 2, 2), P0);
        var foe = Put(game, Walker("Foe"), P1);
        game.Emit(new CountersChanged(foe, "loyalty", 5));
        if (attacking)
        {
            Combat(game, P0);
            game.Emit(new AttackersDeclared(P0, [bear], new Dictionary<ObjectId, TargetRef> { [bear] = TargetRef.Of(foe) }.ToImmutableDictionary()));
            Settle(game);
        }
        Put(game, Printed("Portal Manipulator"), P0);
        Settle(game);
        if (attacking)
            Assert.Equal(P1, (game.State.Object(bear).AttackTarget ?? TargetRef.Of(P1)).Player);
        else
            Assert.False(game.State.Object(bear).Attacking);
    }

    [Fact]
    public void Havengul_laboratory_starts_as_the_laboratory()
    {
        var game = Start();
        var lab = Mark(game, "Havengul Laboratory // Havengul Mystery", P0);
        Assert.Contains(game.State.Object(lab).Card.Abilities.OfType<ActivatedAbility>(), x => x.Effect is KeywordAction);
        var bear = Put(game, Creature("Bear", 2, 2), P0, Zone.Graveyard);
        game.Transform(lab);
        Settle(game);
        Assert.Equal((Zone.Battlefield, true), (In(game, bear), game.State.Object(lab).Transformed));
        game.Destroy(bear);
        Settle(game);
        Assert.Equal((Zone.Graveyard, false), (In(game, bear), game.State.Object(lab).Transformed));
    }
}
