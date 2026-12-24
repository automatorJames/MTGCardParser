using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Coverage unit 37: friend or foe, what the discarded card was, and a creature as large as the damage.</summary>
public sealed class CoverageUnitThirtySevenTests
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

    [Fact]
    public void Impending_flux_counts_spells_from_elsewhere()
    {
        var game = Start();
        var think = Put(game, Named("Think Twice"), P0, Zone.Graveyard);
        Mana(game, (Color.Blue, 3));
        Cast(game, think);
        var (theirs, mine) = (Put(game, Creature("Ogre", 3, 5, "Ogre"), P1), Put(game, Creature("Ogre", 3, 5, "Ogre"), P0));
        Spell(game, "Impending Flux", (Color.Red, 3));
        Assert.Equal((18, 20), (Life(game, P1), Life(game, P0)));
        Assert.Equal((2, 0), (game.State.Object(theirs).Damage, game.State.Object(mine).Damage));
    }

    [Theory]
    [InlineData("self", 1)]
    [InlineData("Dragon", 1)]
    [InlineData("Bear", 0)]
    public void Estinien_draws_after_a_dragons_blow(string who, int drawn)
    {
        var game = Start();
        var estinien = Put(game, Named("Estinien Varlineau"), P0);
        var other = Put(game, Creature("Beast", 2, 2, who == "Dragon" ? "Dragon" : "Bear"), P0);
        Hit(game, who == "self" ? estinien : other, P1, 2);
        var (hand, life) = (Hand(game), Life(game, P0));
        To(game, Step.Main2, P0);
        Assert.Equal((hand + drawn, life - drawn), (Hand(game), Life(game, P0)));
    }

    [Fact]
    public void Mutalith_draws_or_burns()
    {
        var seen = new HashSet<bool>();
        for (var seed = 1; seed <= 24; seed++)
        {
            var game = Game.Start([Cards.DeckOf("A", (Cards.Basic("Forest"), 40)), Cards.DeckOf("B", (Cards.Basic("Plains"), 40))], [new Eager(), new Eager()], seed: seed, handSize: 0, shuffle: false);
            game.Emit(new TurnBegan(1, P0));
            game.Emit(new StepBegan(Step.Main1, P0));
            var hand = Hand(game);
            Enter(game, "Mutalith Vortex Beast");
            var drew = Hand(game) == hand + 1;
            Assert.Equal(drew ? 20 : 17, Life(game, P1));
            seen.Add(drew);
        }
        Assert.Equal(2, seen.Count);
    }

    [Fact]
    public void Hourglass_returns_all_of_that_value()
    {
        var game = Start();
        var glass = Put(game, Named("Hourglass of the Lost"), P0);
        game.Emit(new CountersChanged(glass, "time", 2 - Counters(game, glass, "time")));
        ObjectId[] bears = [Put(game, Bear, P0, Zone.Graveyard), Put(game, Bear, P0, Zone.Graveyard)];
        var dear = Put(game, Named("Shivan Dragon"), P0, Zone.Graveyard);
        var theirs = Put(game, Bear, P1, Zone.Graveyard);
        game.Emit(new PriorityGiven(P0));
        var nth = game.LegalActions(P0).OfType<ActivateAbility>().Count(x => x.Source == glass) - 1;
        Activate(game, glass, nth);
        Assert.All(bears, x => Assert.Equal(Zone.Battlefield, In(game, x)));
        Assert.Equal((Zone.Graveyard, Zone.Graveyard, Zone.Exile), (In(game, dear), In(game, theirs), In(game, glass)));
    }

    [Theory]
    [InlineData(9, true)]
    [InlineData(1, false)]
    public void Eowyn_exiles_the_greater(int power, bool goes)
    {
        var game = Start();
        var foe = Put(game, Creature("Ogre", power, 5, "Ogre"), P1);
        var eowyn = Enter(game, "Éowyn, Fearless Knight");
        Assert.Equal(goes ? Zone.Exile : Zone.Battlefield, In(game, foe));
        // The ogre is green.
        Assert.Equal(goes, Now(game, eowyn).Keywords.Any(x => x.StartsWith("Protection", StringComparison.OrdinalIgnoreCase) && x.Contains("green", StringComparison.OrdinalIgnoreCase)));
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public void Virtuss_maneuver_makes_friends_or_foes(int option, bool friends)
    {
        var game = Start(new Eager(option: option));
        var (dead, live) = (Put(game, Bear, P0, Zone.Graveyard), Put(game, Bear, P0));
        var (theirDead, theirLive) = (Put(game, Bear, P1, Zone.Graveyard), Put(game, Bear, P1));
        Spell(game, "Virtus's Maneuver", (Color.Black, 3));
        Assert.Equal(friends ? (Zone.Hand, Zone.Battlefield) : (Zone.Graveyard, Zone.Graveyard), (In(game, dead), In(game, live)));
        Assert.Equal(friends ? (Zone.Hand, Zone.Battlefield) : (Zone.Graveyard, Zone.Graveyard), (In(game, theirDead), In(game, theirLive)));
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public void Zndrsplts_judgment_copies_or_returns(int option, bool friends)
    {
        var game = Start(new Eager(option: option));
        var (mine, theirs) = (Put(game, Bear, P0), Put(game, Bear, P1));
        Spell(game, "Zndrsplt's Judgment", (Color.Blue, 5));
        foreach (var player in new[] { P0, P1 })
            Assert.Equal(friends ? 2 : 0, On(game, player, x => x.Card.Name == "Test Bear"));
        Assert.Equal(friends ? Zone.Battlefield : Zone.Hand, In(game, mine));
        Assert.Equal(friends ? Zone.Battlefield : Zone.Hand, In(game, theirs));
    }

    [Theory]
    [InlineData("Darksteel Citadel", 2)]
    [InlineData("Lightning Bolt", 1)]
    public void Mount_velus_manticore_reads_the_discarded_card(string name, int damage)
    {
        var game = Start(new Eager(face: true));
        Put(game, Named("Mount Velus Manticore"), P0);
        Put(game, Named(name), P0, Zone.Hand);
        To(game, Step.BeginCombat, P0);
        Assert.Equal(20 - damage, Life(game, P1));
    }

    [Theory]
    [InlineData(4, 1)]
    [InlineData(3, 0)]
    public void Ents_fury_grows_the_strong(int power, int counters)
    {
        var game = Start();
        var mine = Put(game, Creature("Ogre", power, 9, "Ogre"), P0);
        var theirs = Put(game, Creature("Wall", 1, 12, "Wall"), P1);
        Spell(game, "Ent's Fury", (Color.Green, 2));
        Assert.Equal(counters, Counters(game, mine));
        Assert.Equal(power + counters + 1, game.State.Object(theirs).Damage);
        Assert.Equal(1, game.State.Object(mine).Damage);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Activated_sleeper_takes_the_newly_dead(bool died)
    {
        var game = Start();
        var ogre = Put(game, Creature("Ogre", 5, 4, "Ogre"), P1, died ? Zone.Battlefield : Zone.Graveyard);
        if (died)
            game.MoveToZone(ogre, Zone.Graveyard, P1);
        else
            game.Emit(new TurnBegan(3, P0));
        var sleeper = Put(game, Named("Activated Sleeper"), P0, Zone.Hand);
        game.MoveToZone(sleeper, Zone.Battlefield, P0);
        Assert.Equal(died, game.State.Object(sleeper).Card.Name == "Ogre");
        Assert.Equal(died, Now(game, sleeper).Subtypes.Contains("Ogre"));
        Assert.Contains("Phyrexian", Now(game, sleeper).Subtypes);
    }

    [Theory]
    [InlineData("discarded", true)]
    [InlineData("milled", true)]
    [InlineData("died", false)]
    public void Ghost_of_ramirez_returns_what_was_lost(string how, bool back)
    {
        var game = Start();
        var ghost = Put(game, Named("Ghost of Ramirez DePietro"), P0);
        var bear = Put(game, Bear, P0, how == "discarded" ? Zone.Hand : how == "milled" ? Zone.Library : Zone.Battlefield);
        if (how == "discarded")
            game.Emit(new Discarded(P0, bear));
        game.MoveToZone(bear, Zone.Graveyard, P0);
        Hit(game, ghost, P1, 2);
        Assert.Equal(back ? Zone.Hand : Zone.Graveyard, In(game, bear));
    }

    [Fact]
    public void In_too_deep_leaves_a_clue()
    {
        var game = Start();
        var dragon = Put(game, Named("Shivan Dragon"), P0);
        Wear(game, "In Too Deep", P1, dragon);
        var now = Now(game, dragon);
        Assert.Equal(["Artifact"], now.Types);
        Assert.Contains("Clue", now.Subtypes);
        Assert.Empty(now.Colors);
        Assert.False(Has(game, dragon, "Flying"));
        var hand = Hand(game);
        Mana(game, (Color.Green, 2));
        Activate(game, dragon);
        Assert.Equal((hand + 1, Zone.Graveyard), (Hand(game), In(game, dragon)));
    }

    [Theory]
    [InlineData(3)]
    [InlineData(0)]
    public void Black_panther_mines_the_land(int held)
    {
        var game = Start();
        var panther = Put(game, Named("Black Panther, Wakandan King"), P0);
        Settle(game);
        var land = Put(game, Cards.Basic("Forest"), P0);
        game.Emit(new CountersChanged(land, "+1/+1", held));
        var (hand, had) = (Hand(game), Counters(game, panther));
        Mana(game, (Color.Green, 3));
        Activate(game, panther);
        Assert.Equal(0, Counters(game, land));
        Assert.Equal(had + held, Counters(game, panther));
        Assert.Equal((20 + held, hand + (held > 0 ? 1 : 0)), (Life(game, P0), Hand(game)));
    }

    [Fact]
    public void Furygale_flocking_sends_two()
    {
        var game = Start();
        Spell(game, "Furygale Flocking", (Color.Red, 10));
        var birds = game.State.Battlefield.Where(x => x.IsToken).ToList();
        Assert.Equal(2, birds.Count);
        Assert.All(birds, x => Assert.True(Has(game, x.Id, "Haste") && Has(game, x.Id, "Flying")));
        Assert.All(birds, x => Assert.Contains(game.State.Temporary, t => t.Target == x.Id && t.CombatRules?.Any(r => r.Cant == Game.MustAttackController && r.Controller == P1) == true));
    }

    [Theory]
    [InlineData(4, true)]
    [InlineData(3, false)]
    public void Aisha_casts_a_sorcery_for_the_damage(int damage, bool casts)
    {
        var game = Start();
        var aisha = Put(game, Named("Aisha of Sparks and Smoke"), P0);
        var judgment = Put(game, Named("Zndrsplt's Judgment"), P0, Zone.Hand);
        var sorcery = Put(game, Named("Reckless Crew"), P0, Zone.Hand);
        Hit(game, aisha, P1, damage);
        Assert.Equal(casts ? Zone.Graveyard : Zone.Hand, In(game, sorcery));
        Assert.Equal(Zone.Hand, In(game, judgment));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Stardew_valley_shares(bool takes)
    {
        var game = Start(null, new Eager(yes: takes));
        var valley = Put(game, Named("Stardew Valley"), P0);
        var bear = Put(game, Bear, P0);
        var hand = Hand(game);
        Mana(game, (Color.Green, 3));
        game.Emit(new PriorityGiven(P0));
        Activate(game, valley, game.LegalActions(P0).OfType<ActivateAbility>().Count(x => x.Source == valley) - 1);
        Assert.Equal(hand + 1, Hand(game));
        Assert.Equal(takes ? 1 : 0, On(game, P1, x => x.Id == bear || x.Id == valley));
    }

    [Fact]
    public void Coronation_of_chaos_goads_those_it_keeps_from_blocking()
    {
        var game = Start();
        ObjectId[] theirs = [Put(game, Bear, P1), Put(game, Bear, P1)];
        Spell(game, "Coronation of Chaos", (Color.Red, 3));
        foreach (var each in theirs)
        {
            Assert.Contains(game.State.Temporary, t => t.Target == each && t.Restrictions?.Contains("Goaded") == true);
            Assert.Contains(game.State.Temporary, t => t.Target == each && t.Restrictions?.Contains("Block") == true);
        }
    }
}
