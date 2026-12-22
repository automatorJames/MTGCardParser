using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Coverage unit 35: lands that could make colorless, cards marked in exile, and what a creature wears.</summary>
public sealed class CoverageUnitThirtyFiveTests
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

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Killian_draws_once_for_attackers_under_your_auras(bool yours, int drawn)
    {
        var game = Start();
        Put(game, Cards.Named("Killian, Decisive Mentor"), P0);
        var (one, two) = (Put(game, Bear, P0), Put(game, Bear, P0));
        Wear(game, "Holy Strength", yours ? P0 : P1, one);
        Wear(game, "Holy Strength", yours ? P0 : P1, two);
        Settle(game);
        var hand = Hand(game);
        Attack(game, one, two);
        Assert.Equal(hand + drawn, Hand(game));
    }

    [Theory]
    [InlineData("Shuko", 0)]
    [InlineData("Umezawa's Jitte", 1)]
    [InlineData(null, 0)]
    public void Kassandra_draws_for_a_legendary_equipment(string worn, int drawn)
    {
        var game = Start();
        Put(game, Cards.Named("Kassandra, Eagle Bearer"), P0);
        var bear = Put(game, Bear, P0);
        if (worn is not null)
            Wear(game, worn, P0, bear);
        var hand = Hand(game);
        Hit(game, bear, P1, 2);
        Assert.Equal(hand + drawn, Hand(game));
        Hit(game, bear, P1, 2, false);
        Assert.Equal(hand + drawn, Hand(game));
    }

    [Fact]
    public void Surge_of_brilliance_counts_spells_from_elsewhere()
    {
        var game = Start();
        var bolt = Put(game, Bolt, P0, Zone.Hand);
        Mana(game, (Color.Red, 1));
        Cast(game, bolt);
        var think = Put(game, Cards.Named("Think Twice"), P0, Zone.Graveyard);
        Mana(game, (Color.Blue, 3));
        Cast(game, think);
        var hand = Hand(game);
        Spell(game, "Surge of Brilliance", (Color.Blue, 2));
        // The flashed back one only: neither the bolt nor the surge itself.
        Assert.Equal(hand + 1, Hand(game));
    }

    [Theory]
    [InlineData("Wastes", 4)]
    [InlineData("Darksteel Citadel", 4)]
    [InlineData("Forest", 5)]
    public void Obsidian_charmaw_costs_less_for_their_colorless_lands(string land, int cost)
    {
        var game = Start();
        Put(game, (land == "Forest" ? Cards.Basic(land) : Cards.Named(land)), P1);
        Put(game, Cards.Named("Wastes"), P0);
        var charmaw = Put(game, Cards.Named("Obsidian Charmaw"), P0, Zone.Hand);
        Assert.Equal(cost, Cost(game, charmaw));
    }

    [Theory]
    [InlineData("Wastes", true)]
    [InlineData("Snow-Covered Forest", true)]
    [InlineData("Forest", false)]
    public void Break_the_ice_wants_snow_or_colorless(string land, bool goes)
    {
        var game = Start();
        var target = Put(game, (land == "Forest" ? Cards.Basic(land) : Cards.Named(land)), P1);
        // (Tapped, it still could.)
        game.Emit(new Tapped(target));
        var spell = Put(game, Cards.Named("Break the Ice"), P0, Zone.Hand);
        Mana(game, (Color.Black, 2));
        Assert.Equal(goes, CanCast(game, spell));
        if (!goes)
            return;
        Cast(game, spell);
        Assert.Equal(Zone.Graveyard, In(game, target));
    }

    [Fact]
    public void Flamewar_takes_up_your_intel()
    {
        var game = Start();
        var flamewar = Put(game, Cards.Named("Flamewar, Brash Veteran // Flamewar, Streetwise Operative"), P0);
        var mine = Marked(game, Bear, P0, "intel");
        var theirs = Marked(game, Bear, P1, "intel");
        var plain = Put(game, Bear, P0, Zone.Exile);
        var held = Put(game, Bear, P0, Zone.Hand);
        Mana(game, (Color.Red, 1));
        Activate(game, flamewar);
        Assert.Equal((Zone.Hand, Zone.Exile, Zone.Exile, Zone.Graveyard), (In(game, mine), In(game, theirs), In(game, plain), In(game, held)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_master_takes_a_body(bool marked)
    {
        var game = Start();
        if (marked)
            Marked(game, Creature("Ogre", 5, 4, "Ogre"), P1, "takeover");
        else
            Put(game, Creature("Ogre", 5, 4, "Ogre"), P1, Zone.Exile);
        var bear = Put(game, Bear, P0);
        var master = Put(game, Cards.Named("The Master, Formed Anew"), P0, Zone.Hand);
        // Put there without being cast, it takes no body of its own.
        game.MoveToZone(master, Zone.Battlefield, P0);
        Settle(game);
        Assert.Equal(marked ? "Ogre" : "The Master, Formed Anew", game.State.Object(master)?.Card.Name ?? "The Master, Formed Anew");
        Assert.Equal(Zone.Battlefield, In(game, bear));
    }

    [Fact]
    public void Rex_has_what_the_marked_cards_can_do()
    {
        var game = Start();
        var rex = Put(game, Cards.Named("Rex, Cyber-Hound"), P0);
        Put(game, Cards.Named("Prodigal Sorcerer"), P1, Zone.Exile);
        game.Emit(new PriorityGiven(P0));
        Assert.DoesNotContain(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == rex);
        Marked(game, Cards.Named("Prodigal Sorcerer"), P1, "brain");
        Activate(game, rex);
        Assert.True(game.State.Object(rex).Tapped);
    }

    [Theory]
    [InlineData("Doctor", 1)]
    [InlineData("Bear", 0)]
    [InlineData(null, 1)]
    public void Rose_noble_draws_for_doctors_and_companions(string type, int drawn)
    {
        var game = Start();
        Put(game, Cards.Named("Rose Noble"), P0);
        var spell = Put(game, type is null ? Cards.Named("Rose Noble") : Creature("Someone", 2, 2, type), P0, Zone.Hand);
        var hand = Hand(game);
        Mana(game, (Color.Green, 4), (Color.Blue, 4));
        Cast(game, spell);
        Assert.Equal(hand - 1 + drawn, Hand(game));
    }

    [Fact]
    public void The_blue_spirit_lets_the_first_creature_spell_flash()
    {
        var game = Start();
        Put(game, Cards.Named("The Blue Spirit"), P0);
        var (one, two) = (Put(game, Bear, P0, Zone.Hand), Put(game, Bear, P0, Zone.Hand));
        game.Emit(new TurnBegan(2, P1));
        game.Emit(new StepBegan(Step.Main1, P1));
        Mana(game, (Color.Green, 2));
        Assert.True(CanCast(game, one));
        Cast(game, one);
        Mana(game, (Color.Green, 2));
        Assert.False(CanCast(game, two));
        game.Emit(new TurnBegan(3, P1));
        game.Emit(new StepBegan(Step.Main1, P1));
        Mana(game, (Color.Green, 2));
        Assert.True(CanCast(game, two));
    }

    [Fact]
    public void Quinjet_mana_is_for_powering_up()
    {
        var game = Start();
        var elite = Put(game, Cards.Named("Extremis Elite"), P0);
        var charmaw = Put(game, Cards.Named("Obsidian Charmaw"), P0, Zone.Hand);
        // (Not the turn it entered, when it costs less.)
        game.Emit(new TurnBegan(3, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        Mana(game, (Color.Green, 3));
        bool PowersUp() => game.LegalActions(P0).OfType<ActivateAbility>().Any(x => x.Source == elite);
        game.Emit(new PriorityGiven(P0));
        Assert.False(PowersUp());
        Put(game, Cards.Named("Quinjet Technician"), P0);
        game.Emit(new PriorityGiven(P0));
        Assert.True(PowersUp());
        // The two {r} don't pay for a {3}{r}{r} spell.
        Assert.False(CanCast(game, charmaw));
        Activate(game, elite);
        Assert.Equal(2, Counters(game, elite));
        Assert.Equal(0, game.State.Player(P0).Pool.Total);
    }

    [Theory]
    [InlineData(4, 6, true)]
    [InlineData(4, 5, false)]
    [InlineData(12, 0, true)]
    public void Belt_of_giant_strength_is_lighter_for_the_strong(int power, int mana, bool can)
    {
        var game = Start();
        var belt = Put(game, Cards.Named("Belt of Giant Strength"), P0);
        var ogre = Put(game, Creature("Ogre", power, 4, "Ogre"), P0);
        Mana(game, (Color.Green, mana));
        game.Emit(new PriorityGiven(P0));
        Assert.Equal(can, game.LegalActions(P0).OfType<ActivateAbility>().Any(x => x.Source == belt));
        if (!can)
            return;
        Activate(game, belt);
        Assert.Equal(ogre, game.State.Object(belt).AttachedTo);
        Assert.Equal(10, Power(game, ogre));
    }
}
