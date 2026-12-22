using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Coverage unit 31: discards of different names, targets of equal toughness, and damage that never came.</summary>
public sealed class CoverageUnitThirtyOneTests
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

    [Fact]
    public void Archivist_draws_for_the_monarch()
    {
        var game = Start();
        Put(game, Cards.Named("Archivist of Gondor"), P0);
        game.Emit(new BecameMonarch(P1));
        var (mine, theirs) = (game.P0().Hand.Count, game.P1().Hand.Count);
        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);
        Assert.Equal((mine, theirs), (game.P0().Hand.Count, game.P1().Hand.Count));
        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        game.Emit(new StepBegan(Step.End, P1));
        Settle(game);
        Assert.Equal((mine, theirs + 1), (game.P0().Hand.Count, game.P1().Hand.Count));
    }

    [Theory]
    [InlineData(3, true)]
    [InlineData(2, false)]
    public void Ormos_discards_three_names(int names, bool playable)
    {
        var game = Start();
        var ormos = Put(game, Cards.Named("Ormos, Archive Keeper"), P0);
        EmptyHand(game, P0);
        var held = Enumerable.Range(0, 4).Select(i => Put(game, Creature("Card " + Math.Min(i, names - 1), 1, 1), P0, Zone.Hand)).ToList();
        Mana(game, (Color.Blue, 3));
        Assert.Equal(playable, Uses(game, ormos).Count == 1);
        if (!playable)
            return;
        Activate(game, ormos);
        Assert.Equal(6, game.P0().Hand.Count);
        Assert.Equal(3, held.Where(x => In(game, x) == Zone.Graveyard).Select(x => game.State.Object(x).Card.Name).Distinct().Count());
    }

    [Fact]
    public void Assassin_hides_until_it_strikes()
    {
        var game = Start();
        var (hidden, foe) = (Put(game, Cards.Named("Ratonhnhaké꞉ton"), P0), Put(game, Bear, P1));
        Assert.Equal((true, false), (Has(game, hidden, "Hexproof"), CanBlock(game, hidden, foe)));
        Hit(game, hidden, P1, 1);
        Assert.Equal((false, true), (Has(game, hidden, "Hexproof"), CanBlock(game, hidden, foe)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Lion_umbra_needs_a_modified_creature(bool modified)
    {
        var game = Start();
        var bear = Put(game, Bear, P0);
        if (modified)
            game.Emit(new CountersChanged(bear, "+1/+1", 1));
        var umbra = Put(game, Cards.Named("Lion Umbra"), P0, Zone.Hand);
        Mana(game, (Color.Green, 2));
        game.Emit(new PriorityGiven(P0));
        Assert.Equal(modified, game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == umbra));
        if (!modified)
            return;
        Cast(game, umbra);
        Assert.Equal((bear, 6), (game.State.Object(umbra).AttachedTo.Value, Power(game, bear)));
        // The umbra is itself a modification: it stays when the counter goes.
        game.Emit(new CountersChanged(bear, "+1/+1", -1));
        Settle(game);
        Assert.Equal(Zone.Battlefield, In(game, umbra));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Refractor_pays_with_any_color(bool refractor)
    {
        var game = Start();
        var land = Put(game, Cards.Named("Pendelhaven"), P1);
        Put(game, Cards.Named("Llanowar Wastes"), P1);
        var cave = Put(game, Cards.Named("Barbarian Ring"), P1);
        var source = Put(game, Cards.Named(refractor ? "Manascape Refractor" : "Sol Ring"), P0);
        game.Emit(new Untapped(source));
        var temple = Put(game, Cards.Named("Treetop Village"), P1);
        Mana(game, (Color.Red, 2));
        Assert.Equal(refractor, Uses(game, source).Any(x => x.Text.Contains("ape", StringComparison.OrdinalIgnoreCase)));
    }

    [Fact]
    public void Blade_beam_takes_one_from_each()
    {
        var game = Start(new Eager(option: 1));
        var (mine, theirs, other, untapped) = (Put(game, Bear, P0), Put(game, Bear, P1), Put(game, Bear, P1), Put(game, Bear, P1));
        foreach (var id in new[] { mine, theirs, other })
            game.Emit(new Tapped(id));
        Spell(game, "Cloud's Limit Break", (Color.White, 3));
        Assert.Equal((Zone.Graveyard, Zone.Battlefield), (In(game, mine), In(game, untapped)));
        Assert.Single(new[] { theirs, other }, x => In(game, x) == Zone.Graveyard);
    }

    [Fact]
    public void Asmor_is_cast_only_after_a_discard()
    {
        var game = Start();
        var asmor = Put(game, Cards.Named("Asmoranomardicadaistinaculdacar"), P0, Zone.Hand);
        Assert.False(Playable(game, asmor));
        game.Discard(P0, Put(game, Bear, P0, Zone.Hand));
        Assert.True(Playable(game, asmor));
        var before = game.P0().Pool.Total;
        Cast(game, asmor);
        Assert.Equal((Zone.Battlefield, before - 1), (In(game, asmor), game.P0().Pool.Total));
    }

    [Fact]
    public void Acolyte_teaches_the_ungrown()
    {
        var game = Start();
        Put(game, Cards.Named("Arcus Acolyte"), P0);
        var (plain, grown) = (Put(game, Bear, P0), Put(game, Bear, P0));
        game.Emit(new CountersChanged(grown, "+1/+1", 1));
        Mana(game, (Color.Green, 1));
        Assert.Equal((1, 0), (Uses(game, plain).Count, Uses(game, grown).Count));
        Activate(game, plain);
        Assert.Equal((1, true), (Counters(game, plain), game.State.Object(plain).Tapped));
        game.Emit(new Untapped(plain));
        Mana(game, (Color.Green, 1));
        Assert.Empty(Uses(game, plain));
    }

    [Fact]
    public void Knowledge_seeker_watches_libraries()
    {
        var game = Start();
        var seeker = Put(game, Cards.Named("Dutiful Knowledge Seeker"), P0);
        Put(game, Bear, P1, Zone.Graveyard);
        Mana(game, (Color.Blue, 3));
        Activate(game, seeker);
        Assert.Equal(1, Counters(game, seeker));
        game.Emit(new LibraryShuffled(P1, game.P1().Library));
        Settle(game);
        Assert.Equal(1, Counters(game, seeker));
    }

    [Fact]
    public void Squire_grows_by_what_was_prevented()
    {
        var game = Start();
        var squire = Put(game, Cards.Named("Selfless Squire"), P0);
        Settle(game);
        var foe = Put(game, Bear, P1);
        Hit(game, foe, P0, 5);
        Assert.Equal((20, 5), (game.P0().Life, Counters(game, squire)));
        Hit(game, squire, P1, 2);
        Assert.Equal((18, 5), (game.P1().Life, Counters(game, squire)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Sentinels_answer_an_attack(bool attacked)
    {
        var game = Start(new Eager(), new PassiveAgent());
        var sentinels = Put(game, Cards.Named("Weathered Sentinels"), P0);
        var foe = Put(game, Bear, P1);
        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        game.Emit(new StepBegan(Step.DeclareAttackers, P1));
        if (attacked)
            Attack(game, foe);
        game.Emit(new SummoningSicknessCleared(P0));
        game.PlayTurn(P0);
        Assert.Equal(attacked, game.Log.OfType<AttackersDeclared>().Any(x => x.Attackers.Contains(sentinels)));
    }

    [Fact]
    public void Seal_counts_the_chosen_colors()
    {
        var game = Start();
        var seal = Put(game, Cards.Named("Seal of the Guildpact"), P0);
        Settle(game);
        var colors = game.State.Object(seal).Choices;
        Assert.NotNull(colors);
        var chosen = colors.Values.SelectMany(x => x.Split(',')).Select(x => x.Trim()).ToList();
        Assert.Equal(2, chosen.Count);
        CardDefinition Of(params string[] of) => Rock("Thing" + of.Length, 5, "Creature") with { Colors = [.. of.Select(x => Enum.Parse<Color>(x))] };
        var rest = Enum.GetNames<Color>().Where(x => x != "Colorless" && !chosen.Contains(x)).ToList();
        Assert.Equal((3, 4, 5), (Cost(game, Put(game, Of(chosen[0], chosen[1]), P0, Zone.Hand)), Cost(game, Put(game, Of(chosen[0]), P0, Zone.Hand)), Cost(game, Put(game, Of(rest[0]), P0, Zone.Hand))));
    }

    [Fact]
    public void Vats_takes_the_equally_tough()
    {
        var game = Start();
        var (a, b, c) = (Put(game, Creature("A", 1, 3), P1), Put(game, Creature("B", 2, 3), P1), Put(game, Creature("C", 3, 4), P1));
        Spell(game, "V.A.T.S.", (Color.Black, 4));
        Assert.Equal((Zone.Graveyard, Zone.Graveyard, Zone.Battlefield), (In(game, a), In(game, b), In(game, c)));
    }

    [Fact]
    public void Vats_can_take_one()
    {
        var game = Start();
        var only = Put(game, Creature("A", 1, 3), P1);
        Spell(game, "V.A.T.S.", (Color.Black, 4));
        Assert.Equal(Zone.Graveyard, In(game, only));
    }

    [Fact]
    public void Fanatic_cheapens_the_named()
    {
        var game = Start();
        EmptyHand(game, P0);
        var angel = Put(game, Cards.Named("Serra Angel"), P0, Zone.Hand);
        Attack(game, "Cheering Fanatic");
        var named = game.Log.OfType<MTGEngine.Core.ChoiceMade>().Last().Choice;
        var other = Put(game, Cards.Named(named == "Serra Angel" ? "Hill Giant" : "Serra Angel"), P0, Zone.Hand);
        var same = Put(game, Rock(named, 5, "Artifact"), P0, Zone.Hand);
        Assert.Equal((4, game.State.Object(other).Card.ManaCost.ManaValue), (Cost(game, same), Cost(game, other)));
        game.Emit(new TemporaryEffectsExpired(game.State.Turn));
        Assert.Equal(5, Cost(game, same));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Well_of_ideas_serves_the_other_player(bool well)
    {
        var game = Start(new PassiveAgent(), new PassiveAgent());
        if (well)
            Put(game, Cards.Named("Well of Ideas"), P0);
        Settle(game);
        var hand = game.P1().Hand.Count;
        game.PlayTurn(P1);
        Assert.Equal(hand + (well ? 2 : 1), game.P1().Hand.Count);
    }

    [Fact]
    public void Proof_arms_the_clues()
    {
        var game = Start();
        Put(game, Cards.Named("Armed with Proof"), P0);
        Settle(game);
        var clue = Tokens(game, 0)[0].Id;
        var bear = Put(game, Bear, P0);
        Assert.True(Is(game, clue, "Equipment"));
        game.Emit(new Attached(clue, bear));
        Assert.Equal(4, Power(game, bear));
    }
}
