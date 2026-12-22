using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Coverage unit 34: a word replaced for good, a card back of each type, and what the protection leaves on.</summary>
public sealed class CoverageUnitThirtyFourTests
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

    static bool CanPlay(Game game, ObjectId card)
    {
        game.Emit(new PriorityGiven(P0));
        return game.LegalActions(P0).Any(x => x is CastSpell cast && cast.Card == card || x is PlayLand land && land.Card == card);
    }

    static ObjectId Fresh(Game game, CardDefinition card)
    {
        var id = Put(game, card, P0, Zone.Library);
        game.Emit(new ZoneMoved(id, Zone.Library, Zone.Graveyard, P0));
        return id;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Wayta_fights_for_less_between_your_own(bool own)
    {
        var game = Start();
        var wayta = Put(game, Cards.Named("Wayta, Trainer Prodigy"), P0);
        Put(game, Creature("Ogre", 3, 3, "Ogre"), own ? P0 : P1);
        // Only {G} is there: enough where the {2} is taken off.
        Mana(game, (Color.Green, 1));
        game.Emit(new PriorityGiven(P0));
        Assert.Equal(own, game.LegalActions(P0).OfType<ActivateAbility>().Any(x => x.Source == wayta));
    }

    [Theory]
    [InlineData(0, 3, 3, "Flying")]
    [InlineData(1, 2, 5, "Vigilance")]
    [InlineData(2, 0, 12, "Defender")]
    public void Corrupted_shapeshifter_takes_a_shape(int option, int power, int toughness, string keyword)
    {
        var game = Start(new Eager(option: option));
        var shape = Put(game, Cards.Named("Corrupted Shapeshifter"), P0, Zone.Hand);
        Mana(game, (Color.Blue, 6));
        Cast(game, shape);
        var now = Now(game, shape);
        Assert.Equal((power, toughness), (now.Power, now.Toughness));
        foreach (var each in new[] { "Flying", "Vigilance", "Defender" })
            Assert.Equal(each == keyword, Has(game, shape, each));
    }

    [Fact]
    public void Sojourners_companion_cycles_for_an_artifact_land()
    {
        var game = Start();
        var vault = Put(game, Cards.Named("Darksteel Citadel"), P0, Zone.Library);
        var companion = Put(game, Cards.Named("Sojourner's Companion"), P0, Zone.Hand);
        Mana(game, (Color.Blue, 2));
        Activate(game, companion);
        Assert.Equal(Zone.Graveyard, In(game, companion));
        Assert.Equal(Zone.Hand, In(game, vault));
    }

    [Fact]
    public void New_blood_makes_a_vampire_for_good()
    {
        var game = Start();
        var vampire = Put(game, Creature("Vampire", 1, 1, "Vampire"), P0);
        var lord = Put(game, Cards.Named("Goblin King"), P1);
        Spell(game, "New Blood", (Color.Black, 4));
        Assert.True(game.State.Object(vampire).Tapped);
        Assert.Equal(P0, game.State.Object(lord).Controller);
        Assert.Contains("Vampire", Now(game, lord).Subtypes);
        Assert.DoesNotContain("Goblin", Now(game, lord).Subtypes);
        // "Other goblins get +1/+1" now says vampires.
        Assert.Equal(2, Power(game, vampire));
    }

    [Theory]
    [InlineData(Zone.Battlefield)]
    [InlineData(Zone.Graveyard)]
    public void Daretti_copies_an_artifact_three_times(Zone zone)
    {
        var game = Start();
        Put(game, Cards.Named("Darksteel Citadel"), P0, zone);
        var daretti = Put(game, Cards.Named("Daretti, Ingenious Iconoclast"), P0);
        game.Emit(new CountersChanged(daretti, "loyalty", 9));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == daretti).MaxBy(x => x.Index), P0);
        Settle(game);
        Assert.Equal(3, Tokens(game, 0).Count(x => x.Card.Name == "Darksteel Citadel"));
    }

    [Theory]
    [InlineData(0, Zone.Battlefield)]
    [InlineData(1, Zone.Graveyard)]
    public void Benevolent_blessing_leaves_your_auras_on(int owner, Zone after)
    {
        var game = Start();
        var bear = Put(game, Bear, P0);
        var aura = Put(game, Cards.Named("Holy Strength"), new PlayerId(owner));
        game.Emit(new Attached(aura, bear));
        var blessing = Put(game, Cards.Named("Benevolent Blessing"), P0);
        game.Emit(new ChoiceRecorded(blessing, "Color", "White"));
        game.Emit(new Attached(blessing, bear));
        Settle(game);
        Assert.Equal(after, In(game, aura));
        Assert.Equal(Zone.Battlefield, In(game, blessing));
    }

    [Fact]
    public void Revival_experiment_returns_one_of_each()
    {
        var game = Start();
        var (bear, other) = (Put(game, Bear, P0, Zone.Graveyard), Put(game, Bear, P0, Zone.Graveyard));
        var forest = Put(game, Cards.Basic("Forest"), P0, Zone.Graveyard);
        var bolt = Put(game, Bolt, P0, Zone.Graveyard);
        var card = Put(game, Cards.Named("Revival Experiment"), P0, Zone.Hand);
        Mana(game, (Color.Black, 5), (Color.Green, 1));
        Cast(game, card);
        Assert.Equal(1, new[] { bear, other }.Count(x => In(game, x) == Zone.Battlefield));
        Assert.Equal(Zone.Battlefield, In(game, forest));
        Assert.Equal(Zone.Graveyard, In(game, bolt));
        Assert.Equal(14, game.P0().Life);
        Assert.Equal(Zone.Exile, In(game, card));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Yunas_decision_goes_on(bool pilgrim)
    {
        var game = Start();
        EmptyHand(game, P0);
        var fodder = pilgrim ? Put(game, Creature("Fodder", 1, 1), P0) : default;
        var bear = Put(game, Bear, P0, Zone.Hand);
        Put(game, Cards.Basic("Forest"), P0, Zone.Hand);
        Spell(game, "Yuna's Decision", (Color.Green, 4));
        Assert.Equal(pilgrim ? Zone.Battlefield : Zone.Hand, In(game, bear));
        // (The card drawn may be the land put in.)
        Assert.Equal(pilgrim ? 1 : 0, game.BattlefieldOf(0).Count(x => x.Card.IsLand));
        if (pilgrim)
            Assert.Equal(Zone.Graveyard, In(game, fodder));
    }

    [Fact]
    public void House_gambit_pays_for_pairs()
    {
        var game = Start();
        var saga = Put(game, Cards.Named("Vault 21: House Gambit"), P0);
        game.Emit(new CountersChanged(saga, "lore", 2 - Counters(game, saga, "lore")));
        Settle(game);
        EmptyHand(game, P0);
        foreach (var value in new[] { 2, 2, 3, 4 })
            Put(game, Rock($"Card{value}", value, "Artifact"), P0, Zone.Hand);
        game.Emit(new CountersChanged(saga, "lore", 1));
        Settle(game);
        Assert.Equal(2, Tokens(game, 0).Count(x => x.Card.Name == "Treasure"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Kagha_plays_one_fresh_card(bool land)
    {
        var game = Start();
        Put(game, Cards.Named("Kagha, Shadow Archdruid"), P0);
        var old = Put(game, Bear, P0, Zone.Graveyard);
        var (bear, forest, bolt) = (Fresh(game, Bear), Fresh(game, Cards.Basic("Forest")), Fresh(game, Bolt));
        Mana(game, (Color.Green, 4), (Color.Red, 4));
        Assert.False(CanPlay(game, old));
        Assert.False(CanPlay(game, bolt));
        Assert.True(CanPlay(game, bear) && CanPlay(game, forest));
        Play(game, land ? forest : bear);
        Assert.Equal(Zone.Battlefield, In(game, land ? forest : bear));
        Assert.False(CanPlay(game, land ? bear : forest));
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public void Ghyrson_adds_two_to_exactly_one(int amount, bool adds)
    {
        var game = Start();
        var ghyrson = Put(game, Cards.Named("Ghyrson Starn, Kelermorph"), P0);
        var bear = Put(game, Bear, P0);
        var wall = Put(game, Creature("Wall", 0, 9), P1);
        Hit(game, bear, P1, amount, false);
        Assert.Equal(20 - amount - (adds ? 2 : 0), game.State.Player(P1).Life);
        game.DealDamage(bear, TargetRef.Of(wall), amount, false);
        Settle(game);
        Assert.Equal(amount + (adds ? 2 : 0), game.State.Object(wall).Damage);
        // Not its own.
        Hit(game, ghyrson, P1, 1, false);
        Assert.Equal(20 - amount - (adds ? 2 : 0) - 1, game.State.Player(P1).Life);
        Assert.Equal(20, game.P0().Life);
    }

    [Fact]
    public void The_words_of_a_card_are_only_those_it_says() =>
        Assert.Equal(["Goblin"], Game.WordsIn(Cards.Named("Goblin King"), "CreatureType"));
}
