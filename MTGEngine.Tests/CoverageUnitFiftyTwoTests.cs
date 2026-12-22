using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Coverage unit 52: numbers chosen in secret, coins and dice by the handful, and what the sacrificed leave behind.</summary>
public sealed class CoverageUnitFiftyTwoTests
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

    [Theory]
    [InlineData(false, true, 20)]
    [InlineData(true, false, 17)]
    public void Nazgul_battle_mace_takes_what_was_sacrificed(bool pays, bool taken, int life)
    {
        var game = Start(null, new Eager(pays));
        var bear = Put(game, Bear, P0);
        Wear(game, "Nazgûl Battle-Mace", P0, bear);
        var theirs = Put(game, Creature("Theirs", 1, 1), P1);
        foreach (var land in game.BattlefieldOf(1).Where(x => x.Id != theirs).ToList())
            game.MoveToZone(land.Id, Zone.Exile);
        Assert.True(Has(game, bear, "Menace") && Has(game, bear, "Deathtouch"));
        Raid(game, bear);
        Assert.Equal((taken ? Zone.Battlefield : Zone.Graveyard, life), (In(game, theirs), Life(game, P1)));
        if (taken)
            Assert.Equal(P0, game.State.Object(theirs).Controller);
    }

    [Fact]
    public void It_that_betrays_keeps_what_it_makes_them_sacrifice()
    {
        var game = Start();
        var it = Mark(game, "It That Betrays", P0);
        var theirs = Put(game, Creature("Theirs", 1, 1), P1);
        foreach (var land in game.BattlefieldOf(1).Where(x => x.Id != theirs).ToList())
            game.MoveToZone(land.Id, Zone.Exile);
        Raid(game, it);
        Assert.Equal((Zone.Battlefield, P0), (In(game, theirs), game.State.Object(theirs).Controller));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Tergrid_takes_what_is_sacrificed_or_discarded(bool sacrificed)
    {
        var game = Start();
        Mark(game, "Tergrid, God of Fright // Tergrid's Lantern", P0);
        var theirs = Put(game, Creature("Theirs", 1, 1), P1, sacrificed ? Zone.Battlefield : Zone.Hand);
        if (sacrificed)
            game.Sacrifice(P1, theirs);
        else
            game.Discard(P1, theirs);
        Settle(game);
        Assert.Equal((Zone.Battlefield, P0), (In(game, theirs), game.State.Object(theirs).Controller));
    }

    [Fact]
    public void Toluz_keeps_every_card_you_discard()
    {
        var game = Start();
        Mark(game, "Toluz, Clever Conductor", P0);
        var cards = new[] { Put(game, Bear, P0, Zone.Hand), Put(game, Cards.Basic("Forest"), P0, Zone.Hand) };
        foreach (var card in cards)
            game.Discard(P0, card);
        Settle(game);
        Assert.All(cards, x => Assert.Equal(Zone.Exile, In(game, x)));
    }

    [Theory]
    [InlineData("Bag of Devouring")]
    [InlineData("Prowling Geistcatcher")]
    public void What_you_sacrifice_is_exiled_with_the_one_that_watches(string name)
    {
        var game = Start();
        Mark(game, name, P0);
        var bear = Put(game, Bear, P0);
        game.Sacrifice(P0, bear);
        Settle(game);
        Assert.Equal(Zone.Exile, In(game, bear));
    }

    [Theory]
    [InlineData("{4}{G}", "{2}{G}", 2)]
    [InlineData("{2}{G}", "{2}{G}", 2)]
    [InlineData("{G}", "{2}{G}", 0)]
    public void Cait_is_cheered_for_the_greatest_card(string mine, string theirs, int counters)
    {
        var game = Start();
        var cait = Mark(game, "Cait, Cage Brawler", P0);
        EmptyHand(game, P0);
        EmptyHand(game, P1);
        Top(game, Cards.Vanilla("Mine", mine, 2, 2, "Bear"), P0);
        Top(game, Cards.Vanilla("Theirs", theirs, 2, 2, "Bear"), P1);
        Raid(game, cait);
        Assert.Equal((counters, 0, 0), (Counters(game, cait), game.P0().Hand.Count, game.P1().Hand.Count));
    }

    [Theory]
    [InlineData(2, 4, true)]
    [InlineData(3, 5, false)]
    [InlineData(0, 5, false)]
    public void Dance_with_calamity_stops_at_thirteen(int exiled, int value, bool cast)
    {
        var game = Start(new Upto(exiled, "exile the top"));
        var cards = Enumerable.Range(0, 3).Select(_ => Put(game, Cards.Vanilla("Big", $"{{{value - 1}}}{{G}}", 5, 5, "Bear"), P0, Zone.Library)).ToList();
        foreach (var land in game.P0().Library.Where(x => !cards.Contains(x)).ToList())
            game.MoveToZone(land, Zone.Graveyard);
        Spell(game, "Dance with Calamity", (Color.Red, 8));
        Settle(game);
        Assert.Equal(cast ? exiled : 0, cards.Count(x => In(game, x) == Zone.Battlefield));
        Assert.Equal(cast ? 0 : exiled, cards.Count(x => In(game, x) == Zone.Exile));
        Assert.Equal(3 - exiled, cards.Count(x => In(game, x) == Zone.Library));
    }

    [Fact]
    public void Danse_macabre_returns_two_for_a_sturdy_sacrifice()
    {
        var game = Start();
        var mine = Put(game, Creature("Mine", 1, 14), P0);
        var theirs = Put(game, Creature("Theirs", 3, 1), P1);
        Spell(game, "Danse Macabre", (Color.Black, 5));
        // At least 1 and 14: fifteen or more whatever was rolled.
        Assert.All(new[] { mine, theirs }, x => Assert.Equal((Zone.Battlefield, P0), (In(game, x), game.State.Object(x).Controller)));
    }

    [Fact]
    public void Danse_macabre_counts_only_your_own_creatures_toughness()
    {
        var both = Enumerable.Range(1, 12).Count(seed =>
        {
            var game = Seeded(seed);
            Put(game, Creature("Mine", 1, 1), P0);
            Put(game, Creature("Theirs", 3, 40), P1);
            Spell(game, "Danse Macabre", (Color.Black, 5));
            var back = game.BattlefieldOf(0).Count(x => x.Card.IsCreature);
            Assert.InRange(back, 1, 2);
            return back == 2;
        });
        Assert.InRange(both, 1, 9);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void Swindlers_scheme_swaps_a_spell_for_one_alike(bool alike, bool countered)
    {
        var game = Start(null, new Eager(face: true));
        Mark(game, "Swindler's Scheme", P0);
        var top = Top(game, alike ? Bear : Cards.Basic("Island"), P0);
        var spell = Put(game, Creature("Theirs", 3, 3), P1, Zone.Hand);
        game.Emit(new TurnBegan(2, P1));
        game.Emit(new StepBegan(Step.Main1, P1));
        game.Emit(new ManaAdded(P1, Color.Green, 2));
        Cast(game, spell, P1);
        Settle(game);
        Assert.Equal(countered ? (Zone.Graveyard, Zone.Battlefield) : (Zone.Battlefield, Zone.Library), (In(game, spell), In(game, top)));
        if (countered)
            Assert.Equal(P1, game.State.Object(top).Controller);
    }

    [Fact]
    public void Yusri_draws_and_burns_and_casts_for_five_wins()
    {
        var (won, seen) = (0, new HashSet<int>());
        for (var seed = 1; seed <= 60; seed++)
        {
            var game = Seeded(seed);
            var yusri = Mark(game, "Yusri, Fortune's Flame", P0);
            EmptyHand(game, P0);
            Raid(game, yusri);
            var drawn = game.P0().Hand.Count;
            Assert.Equal(20 - 2 * (5 - drawn), Life(game, P0));
            seen.Add(drawn);
            game.Emit(new StepBegan(Step.Main2, P0));
            var later = Put(game, Creature("Later", 9, 9), P0, Zone.Hand);
            Assert.Equal(drawn == 5, Casts(game, later).Any());
            won += drawn == 5 ? 1 : 0;
            game.MoveToZone(yusri, Zone.Graveyard);
            Assert.Equal(drawn == 5, Casts(game, later).Any());
            game.Emit(new TemporaryEffectsExpired(1));
            game.Emit(new TurnBegan(3, P0));
            game.Emit(new StepBegan(Step.Main1, P0));
            Assert.Empty(Casts(game, later));
        }
        Assert.True(won > 0 && seen.Count > 3);
    }

    [Theory]
    [InlineData(2, 2, true)]
    [InlineData(2, 3, false)]
    public void Expert_level_safe_opens_on_a_match(int mine, int theirs, bool open)
    {
        var game = Start(new Upto(0, "zzz", mine), new Upto(0, "zzz", theirs));
        var safe = Put(game, Named("Expert-Level Safe"), P0);
        Settle(game);
        var inside = game.State.Objects.Values.Where(x => x.Zone == Zone.Exile).Select(x => x.Id).ToList();
        Assert.Equal(2, inside.Count);
        Assert.All(inside, x => Assert.True(game.State.Object(x).FaceDown));
        Use(game, safe, (Color.Green, 1));
        Assert.Equal(open ? Zone.Graveyard : Zone.Battlefield, In(game, safe));
        Assert.All(inside, x => Assert.Equal(open ? Zone.Hand : Zone.Exile, In(game, x)));
        Assert.Equal(open ? 0 : 3, game.State.Objects.Values.Count(x => x.Zone == Zone.Exile));
    }

    [Fact]
    public void Chaos_dragon_stays_home_when_the_opponent_rolls_as_high()
    {
        var home = 0;
        for (var seed = 1; seed <= 40; seed++)
        {
            var game = Seeded(seed);
            var dragon = Mark(game, "Chaos Dragon", P0);
            Begin(game, Step.BeginCombat);
            var rolls = game.Log.OfType<MTGEngine.Core.ChoiceMade>().Where(x => x.Prompt == "d20").Select(x => int.Parse(x.Choice)).ToList();
            Assert.Equal(2, rolls.Count);
            Assert.Equal(rolls[1] < rolls[0], CanAttack(game, dragon, P1));
            home += rolls[1] >= rolls[0] ? 1 : 0;
        }
        Assert.InRange(home, 8, 32);
    }

    [Theory]
    [InlineData(2, 5, 17)]
    [InlineData(5, 2, 17)]
    [InlineData(4, 4, 20)]
    public void Squall_strikes_with_the_chosen_number(int power, int toughness, int life)
    {
        var game = Start(new Upto(0, "zzz", 2));
        Enter(game, "Squall, Gunblade Duelist");
        Settle(game);
        Raid(game, Put(game, Creature("Ally", power, toughness), P0));
        Assert.Equal(life, Life(game, P1));
    }

    [Theory]
    [InlineData(0, 14)]
    [InlineData(1, 20)]
    public void Genesis_of_the_daleks_gives_the_opponent_a_choice(int option, int life)
    {
        var game = Start(null, new Eager(option: option));
        var saga = Mark(game, "Genesis of the Daleks", P0);
        var daleks = Enumerable.Range(0, 2).Select(_ => Put(game, Creature("Dalek", 3, 3, "Dalek"), P0)).ToList();
        var bears = new[] { Put(game, Bear, P0), Put(game, Bear, P1) };
        // The first three chapters' own daleks are sent off, not killed.
        game.Emit(new CountersChanged(saga, "lore", 3 - Counters(game, saga, "lore")));
        Settle(game);
        foreach (var made in Tokens(game, 0))
            game.MoveToZone(made.Id, Zone.Exile);
        game.Emit(new CountersChanged(saga, "lore", 1));
        Settle(game);
        Assert.Equal(life, Life(game, P1));
        Assert.All(daleks, x => Assert.Equal(option == 0 ? Zone.Graveyard : Zone.Battlefield, In(game, x)));
        Assert.All(bears, x => Assert.Equal(option == 0 ? Zone.Battlefield : Zone.Graveyard, In(game, x)));
    }

    [Theory]
    [InlineData("Assassin", true)]
    [InlineData("Bear", false)]
    public void Jacob_frye_casts_a_copy_of_an_old_assassin(string type, bool cast)
    {
        var game = Start();
        var jacob = Mark(game, "Jacob Frye", P0);
        var card = Put(game, Creature("Old Hand", 4, 4, type), P0, Zone.Graveyard);
        foreach (var _ in Enumerable.Range(0, 3))
            Put(game, Cards.Basic("Forest"), P0);
        Hit(game, jacob, P1, 3);
        Settle(game);
        Assert.Equal(cast ? Zone.Exile : Zone.Graveyard, In(game, card));
        Assert.Equal(cast ? 1 : 0, Tokens(game, 0).Count(x => x.Card.Name == "Old Hand"));
    }

    [Fact]
    public void Veronica_finds_junk_once_a_turn()
    {
        var game = Start();
        Mark(game, "Veronica, Dissident Scribe", P0);
        void Toss(params CardDefinition[] cards)
        {
            foreach (var id in cards.Select(x => Put(game, x, P0, Zone.Hand)).ToList())
                game.Discard(P0, id);
            Settle(game);
        }
        Toss(Cards.Basic("Forest"));
        Assert.Empty(Tokens(game, 0));
        Toss(Bear, Bolt);
        Assert.Equal("Junk", Assert.Single(Tokens(game, 0)).Card.Name);
        Toss(Bear);
        Assert.Single(Tokens(game, 0));
    }

    [Fact]
    public void Three_dog_sends_the_aura_around()
    {
        var game = Start();
        var dog = Mark(game, "Three Dog, Galaxy News DJ", P0);
        var allies = Enumerable.Range(0, 2).Select(_ => Put(game, Bear, P0)).ToList();
        var home = Put(game, Bear, P0);
        var aura = Wear(game, "Holy Strength", P0, dog);
        foreach (var _ in Enumerable.Range(0, 2))
            Put(game, Cards.Basic("Forest"), P0);
        Raid(game, allies.Append(dog).ToArray());
        Assert.Equal((Zone.Graveyard, 1, 2), (In(game, aura), Power(game, dog), Power(game, home)));
        Assert.All(allies, x => Assert.Equal(3, Power(game, x)));
    }

    [Fact]
    public void Heroic_sacrifice_takes_the_blow_and_passes_its_counters_on()
    {
        var game = Start();
        var hero = Put(game, Creature("Hero", 2, 2), P0);
        game.Emit(new CountersChanged(hero, "+1/+1", 2));
        Spell(game, "Heroic Sacrifice", (Color.White, 2));
        var heir = Put(game, Bear, P0);
        var hand = game.P0().Hand.Count;
        var foe = Put(game, Creature("Foe", 5, 5), P1);
        game.DealDamage(foe, TargetRef.Of(P0), 3, combat: false);
        Assert.Equal((20, 3), (Life(game, P0), game.State.Object(hero).Damage));
        game.DealDamage(foe, TargetRef.Of(heir), 2, combat: false);
        Settle(game);
        Assert.Equal((Zone.Graveyard, Zone.Battlefield, 2, 1), (In(game, hero), In(game, heir), Counters(game, heir), game.P0().Hand.Count - hand));
    }

    [Fact]
    public void Safe_passage_keeps_a_creature_that_came_after()
    {
        var game = Start();
        Spell(game, "Safe Passage", (Color.White, 3));
        var late = Put(game, Bear, P0);
        var foe = Put(game, Creature("Foe", 5, 5), P1);
        game.DealDamage(foe, TargetRef.Of(late), 2, combat: false);
        game.DealDamage(late, TargetRef.Of(foe), 2, combat: false);
        Assert.Equal((0, 2), (game.State.Object(late).Damage, game.State.Object(foe).Damage));
    }

    [Theory]
    [InlineData(2, 2)]
    [InlineData(3, 2)]
    public void Empty_the_laboratory_trades_zombies_for_zombies(int x, int zombies)
    {
        var game = Start();
        var old = Enumerable.Range(0, zombies).Select(_ => Put(game, Creature("Old", 1, 1, "Zombie"), P0)).ToList();
        var fresh = new List<ObjectId>();
        for (var i = 0; i < 3; i++)
        {
            Top(game, Bear, P0);
            fresh.Add(Top(game, Creature("New", 3, 3, "Zombie"), P0));
        }
        var spell = Put(game, Named("Empty the Laboratory"), P0, Zone.Hand);
        Mana(game, (Color.Blue, 2 + x));
        Cast(game, spell);
        Assert.All(old, z => Assert.Equal(Zone.Graveyard, In(game, z)));
        Assert.Equal(zombies, fresh.Count(z => In(game, z) == Zone.Battlefield));
        Assert.Equal(zombies, game.BattlefieldOf(0).Count(z => z.Card.IsCreature));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void Mr_house_rolls_a_die_for_each_treasure(int treasures)
    {
        var (robots, riches) = (0, 0);
        for (var seed = 1; seed <= 20; seed++)
        {
            var game = Seeded(seed);
            var house = Mark(game, "Mr. House, President and CEO", P0);
            for (var i = 0; i < treasures; i++)
                game.CreateToken(new MTGRulesIR.Model.TokenSpec(Predefined: "Treasure"), P0);
            for (var i = 0; i < 4 - treasures; i++)
                Put(game, Cards.Basic("Forest"), P0);
            Settle(game);
            Activate(game, house);
            Settle(game);
            Assert.Equal(1 + treasures, game.LastDice.Count);
            var made = Tokens(game, 0);
            Assert.Equal((game.LastDice.Count(x => x >= 4), game.LastDice.Count(x => x == 6)), (made.Count(x => Is(game, x.Id, "Robot")), made.Count(x => x.Card.Name == "Treasure")));
            robots += made.Count(x => Is(game, x.Id, "Robot"));
            riches += made.Count(x => x.Card.Name == "Treasure");
        }
        Assert.True(robots > riches && riches > 0);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Rootweaver_druid_shares_the_lands(bool searches)
    {
        var game = Start(null, new Eager(searches));
        var (mine, theirs) = (game.BattlefieldOf(0).Count(), game.BattlefieldOf(1).Count());
        Enter(game, "Rootweaver Druid");
        Settle(game);
        var gained = game.BattlefieldOf(0).Where(x => x.Card.Name == "Plains").ToList();
        Assert.Equal(searches ? (2, 2) : (1, 0), (game.BattlefieldOf(0).Count() - mine, game.BattlefieldOf(1).Count() - theirs));
        Assert.All(gained, x => Assert.True(x.Tapped && x.Owner == P1));
    }
}
