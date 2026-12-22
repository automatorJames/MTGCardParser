using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Coverage unit 23: what one of two players is chosen for, and what the damage and the cost before it left.</summary>
public sealed class CoverageUnitTwentyThreeTests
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

    [Theory]
    [InlineData(25, false, true)]
    [InlineData(15, true, false)]
    public void Black_gate_bars_the_one_with_more_life(int theirLife, bool theirsMayBlock, bool mineMayBlock)
    {
        var game = Start();
        game.ChangeLife(P1, theirLife - 20, "test");
        var gate = Put(game, Cards.Named("The Black Gate"), P0);
        game.Emit(new Untapped(gate));
        // The only creature there is to target.
        var target = Put(game, Bear, P0);
        Mana(game, (Color.Black, 2));
        Activate(game, gate);
        Assert.Equal(theirsMayBlock, CanBlock(game, target, by: Put(game, Bear, P1)));
        Assert.Equal(mineMayBlock, CanBlock(game, target, by: Put(game, Bear, P0)));
    }

    const System.Reflection.BindingFlags Hidden = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static;

    /// <summary>Whether the declare blockers step would offer the block.</summary>
    static bool CanBlock(Game game, ObjectId attacker, ObjectId by)
    {
        var (a, b) = (game.State.Object(attacker), game.State.Object(by));
        var (theirs, its) = (Characteristics.Of(game.State, a), Characteristics.Of(game.State, b));
        return (bool)typeof(Game).GetMethod("CanBlock", Hidden).Invoke(null, [its, theirs, b, a])
            && (bool)typeof(Game).GetMethod("RulesAllowBlock", Hidden).Invoke(game, [its, b, theirs, a]);
    }

    /// <summary>Whether the declare attackers step would offer the attack on the player.</summary>
    static bool CanAttack(Game game, ObjectId attacker, PlayerId player) =>
        !Characteristics.Of(game.State, game.State.Object(attacker)).Cant("Attack")
        && !(bool)typeof(Game).GetMethod("AttackForbidden", Hidden).Invoke(game, [Characteristics.Of(game.State, game.State.Object(attacker)), attacker, null, (TargetRef?)TargetRef.Of(player)]);

    [Theory]
    [InlineData(1, 4, 3)]
    [InlineData(4, 1, 0)]
    public void Sponsor_brings_the_one_behind_level(int mine, int theirs, int found)
    {
        var game = Start();
        for (var n = 0; n < mine; n++)
            Put(game, Cards.Basic("Forest"), P0);
        for (var n = 0; n < theirs; n++)
            Put(game, Cards.Basic("Plains"), P1);
        Enter(game, "Scholarship Sponsor");
        Assert.Equal((mine + found, Math.Max(mine, theirs)), (game.BattlefieldOf(0).Count(x => x.Card.IsLand), game.BattlefieldOf(1).Count(x => x.Card.IsLand)));
        Assert.Equal(found, game.BattlefieldOf(0).Count(x => x.Card.IsLand && x.Tapped));
    }

    [Fact]
    public void Storm_of_forms_is_copied_for_each_kind_of_counter()
    {
        var game = Start(new Eager(face: true));
        var bear = Put(game, Bear, P0);
        game.Emit(new CountersChanged(bear, "+1/+1", 3));
        game.Emit(new CountersChanged(bear, "shield", 1));
        var theirs = Enumerable.Range(0, 4).Select(_ => Put(game, Bear, P1)).ToList();
        Spell(game, "Storm of Forms", (Color.Blue, 4));
        // (The stand-in player aims each copy where it may, the same creature included.)
        Assert.Equal((2, true), (game.Log.OfType<SpellCopied>().Count(), theirs.Any(x => In(game, x) == Zone.Hand)));
    }

    [Fact]
    public void Coin_of_fate_returns_the_one_not_chosen()
    {
        var game = Start();
        var dead = Enumerable.Range(0, 2).Select(n => Put(game, Creature($"Dead {n}", 2, 2), P0, Zone.Graveyard)).ToList();
        var coin = Put(game, Cards.Named("Coin of Fate"), P0);
        Mana(game, (Color.White, 4));
        Activate(game, coin);
        Assert.Equal((1, 1), (dead.Count(x => In(game, x) == Zone.Battlefield && game.State.Object(x).Tapped), dead.Count(x => In(game, x) == Zone.Library)));
        Assert.Contains(game.P0().Library[^1], dead);
        Assert.Equal((Zone.Graveyard, (PlayerId?)P0), (In(game, coin), game.State.Monarch));
    }

    [Fact]
    public void Tasha_casts_a_card_with_a_page_counter()
    {
        var game = Start();
        var marked = Put(game, Cards.Named("Hill Giant"), P1, Zone.Exile);
        var plain = Put(game, Cards.Named("Hill Giant"), P1, Zone.Exile);
        game.Emit(new CountersChanged(marked, "page", 1));
        Turn(game, Put(game, Cards.Named("Tasha, the Witch Queen"), P0), "3");
        Assert.Equal((Zone.Battlefield, P0, Zone.Exile), (In(game, marked), game.State.Object(marked).Controller, In(game, plain)));
        // She makes a demon for a spell you don't own.
        Assert.Contains(game.BattlefieldOf(0), x => x.IsToken && x.Card.Subtypes.Contains("Demon"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Second_doctor_keeps_a_drawer_from_attacking(bool draws)
    {
        var game = Start(second: new Eager(yes: draws));
        Put(game, Cards.Named("The Second Doctor"), P0);
        var bear = Put(game, Bear, P1);
        var (mine, theirs) = (game.P0().Hand.Count, game.P1().Hand.Count);
        Begin(game, Step.End);
        Assert.Equal((mine + 1, theirs + (draws ? 1 : 0)), (game.P0().Hand.Count, game.P1().Hand.Count));
        game.Emit(new TurnBegan(2, P1));
        game.Emit(new SummoningSicknessCleared(P1));
        Assert.Equal(!draws, CanAttack(game, bear, P0));
    }

    [Fact]
    public void Gluntch_gives_one_counters_and_the_other_a_card()
    {
        var game = Start();
        var gluntch = Put(game, Cards.Named("Gluntch, the Bestower"), P0);
        var (mine, theirs) = (game.P0().Hand.Count, game.P1().Hand.Count);
        Begin(game, Step.End);
        Assert.Equal((2, mine, theirs + 1), (Counters(game, gluntch), game.P0().Hand.Count, game.P1().Hand.Count));
        Assert.DoesNotContain(game.BattlefieldOf(0), x => x.IsToken);
    }

    [Fact]
    public void Malik_has_them_sacrifice_what_was_chosen()
    {
        var game = Start();
        for (var n = 0; n < 3; n++)
            Put(game, Creature($"Theirs {n}", 2, 2), P1);
        Enter(game, "Malik, Grim Manipulator");
        var left = game.BattlefieldOf(1).Count(x => x.Card.IsCreature);
        Assert.InRange(left, 1, 2);
        Assert.Equal(3 - left, game.BattlefieldOf(0).Count(x => x.IsToken));
    }

    [Fact]
    public void Grothama_draws_each_for_their_own_damage()
    {
        var game = Start();
        var grothama = Put(game, Cards.Named("Grothama, All-Devouring"), P0);
        var mine = Put(game, Bear, P0);
        var theirs = Put(game, Bear, P1);
        var (one, two) = (game.P0().Hand.Count, game.P1().Hand.Count);
        game.DealDamage(mine, TargetRef.Of(grothama), 2, false);
        game.DealDamage(theirs, TargetRef.Of(grothama), 3, false);
        game.MoveToZone(grothama, Zone.Graveyard, P0);
        Settle(game);
        Assert.Equal((one + 2, two + 3), (game.P0().Hand.Count, game.P1().Hand.Count));
    }

    [Fact]
    public void Pippin_guards_from_the_type_chosen()
    {
        var game = Start();
        var bear = Put(game, Bear, P0);
        var theirs = Put(game, Bear, P1);
        var pippin = Put(game, Cards.Named("Pippin, Guard of the Citadel"), P0);
        Activate(game, pippin);
        Assert.False(CanBlock(game, bear, by: theirs));
        game.DealDamage(theirs, TargetRef.Of(bear), 1, false);
        Assert.Equal(0, game.State.Object(bear).Damage);
        Assert.True(CanBlock(game, pippin, by: theirs));
    }

    [Theory]
    [InlineData("Grizzly Bears", true)]
    [InlineData("Lightning Bolt", false)]
    public void Arvinox_casts_permanents_from_the_bottom(string name, bool castable)
    {
        var game = Start();
        Put(game, Cards.Named("Arvinox, the Mind Flail"), P0);
        var card = Put(game, Cards.Named(name), P1, Zone.Library);
        game.Emit(new LibraryShuffled(P1, game.P1().Library.Remove(card).Add(card)));
        Begin(game, Step.End);
        Assert.Equal((Zone.Exile, true), (In(game, card), game.State.Object(card).FaceDown));
        game.Emit(new TurnBegan(3, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        Mana(game, (Color.Black, 2));
        game.Emit(new PriorityGiven(P0));
        Assert.Equal(castable, game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card));
    }

    /// <summary>A creature of player zero's hits player one for its power, as combat damage.</summary>
    static ObjectId Hit(Game game, string name)
    {
        var id = Put(game, Cards.Named(name), P0);
        game.Emit(new SummoningSicknessCleared(P0));
        game.DealDamage(id, TargetRef.Of(P1), Characteristics.Of(game.State, game.State.Object(id)).Power, true);
        Settle(game);
        return id;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Bounty_board_pays_the_other_player(bool mine)
    {
        var game = Start();
        Put(game, Cards.Named("Bounty Board"), P0);
        var (marked, plain) = (Put(game, Bear, mine ? P0 : P1), Put(game, Bear, mine ? P0 : P1));
        game.Emit(new CountersChanged(marked, "bounty", 1));
        var hands = (game.P0().Hand.Count, game.P1().Hand.Count);
        game.MoveToZone(plain, Zone.Graveyard, mine ? P0 : P1);
        Settle(game);
        Assert.Equal(hands, (game.P0().Hand.Count, game.P1().Hand.Count));
        game.MoveToZone(marked, Zone.Graveyard, mine ? P0 : P1);
        Settle(game);
        Assert.Equal(mine ? (hands.Item1, hands.Item2 + 1) : (hands.Item1 + 1, hands.Item2), (game.P0().Hand.Count, game.P1().Hand.Count));
        Assert.Equal(mine ? (20, 22) : (22, 20), (game.P0().Life, game.P1().Life));
    }

    [Fact]
    public void Bismuth_mindrender_pays_life_for_the_card()
    {
        var game = Start();
        var giant = Put(game, Cards.Named("Hill Giant"), P1, Zone.Library);
        var land = Put(game, Cards.Basic("Forest"), P1, Zone.Library);
        game.Emit(new LibraryShuffled(P1, game.P1().Library.Remove(giant).Remove(land).Insert(0, giant).Insert(0, land)));
        Hit(game, "Bismuth Mindrender");
        game.Emit(new StepBegan(Step.Main1, P0));
        game.Emit(new PriorityGiven(P0));
        game.Take(Assert.Single(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == giant), P0);
        game.ResolveStack();
        // A mana value of 4.
        Assert.Equal((Zone.Battlefield, P0, 16, Zone.Exile), (In(game, giant), game.State.Object(giant).Controller, game.P0().Life, In(game, land)));
    }

    [Fact]
    public void Scythe_specter_costs_the_discarded_cards_mana_value()
    {
        var game = Start();
        foreach (var card in game.P1().Hand)
            game.MoveToZone(card, Zone.Library, P1);
        var giant = Put(game, Cards.Named("Hill Giant"), P1, Zone.Hand);
        Hit(game, "Scythe Specter");
        // Four in combat, and four for the giant.
        Assert.Equal((Zone.Graveyard, 12, 20), (In(game, giant), game.P1().Life, game.P0().Life));
    }

    [Fact]
    public void Donal_copies_one_flyer_a_turn_as_a_spirit()
    {
        var game = Start();
        Put(game, Cards.Named("Donal, Herald of Wings"), P0);
        Spell(game, "Serra Angel", (Color.White, 5));
        Spell(game, "Serra Angel", (Color.White, 5));
        Spell(game, "Hill Giant", (Color.Red, 4));
        var copy = Assert.Single(game.BattlefieldOf(0), x => x.IsToken);
        var traits = Characteristics.Of(game.State, copy);
        Assert.Equal((1, 1, true, true, true), (traits.Power, traits.Toughness, traits.HasKeyword("Flying"), traits.Subtypes.Contains("Spirit"), traits.Subtypes.Contains("Angel")));
        Assert.Equal(2, game.BattlefieldOf(0).Count(x => !x.IsToken && x.Card.Name == "Serra Angel" && Characteristics.Of(game.State, x).Power == 4));
    }

    [Fact]
    public void Shaun_makes_an_attacking_synth()
    {
        var game = Start(new GreedyAgent(attacks: true));
        var shaun = Put(game, Cards.Named("Shaun, Father of Synths"), P0);
        var legend = Put(game, Cards.Named("Isamaru, Hound of Konda"), P0);
        game.Emit(new SummoningSicknessCleared(P0));
        game.PlayTurn(P0);
        var copy = Assert.Single(game.BattlefieldOf(0), x => x.IsToken);
        var traits = Characteristics.Of(game.State, copy);
        Assert.Equal((true, true, true, false), (traits.Subtypes.Contains("Synth"), traits.Types.Contains("Artifact"), traits.IsCreature, traits.Supertypes?.Contains("Legendary") == true));
        Assert.Equal(Zone.Battlefield, In(game, legend));
        // Shaun's 3, the hound's 2 and the copy's 2.
        Assert.Equal(20 - Characteristics.Of(game.State, game.State.Object(shaun)).Power - 4, game.P1().Life);
        game.MoveToZone(shaun, Zone.Graveyard, P0);
        Settle(game);
        Assert.DoesNotContain(game.BattlefieldOf(0), x => x.IsToken);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(0, 0)]
    public void Battlemages_bracers_copy_for_one(int spare, int copies)
    {
        var game = Start(new Eager(face: true));
        var pinger = Put(game, Cards.Named("Prodigal Sorcerer"), P0);
        var bracers = Put(game, Cards.Named("Battlemage's Bracers"), P0);
        game.Emit(new Attached(bracers, pinger));
        if (spare > 0)
            Mana(game, (Color.Red, spare));
        Activate(game, pinger);
        Settle(game);
        Assert.Equal(20 - 1 - copies, game.P1().Life);
    }

    [Theory]
    [InlineData("Geistwave", true)]
    [InlineData("Geistwave", false)]
    [InlineData("Boomerang Basics", true)]
    [InlineData("Boomerang Basics", false)]
    [InlineData("Gleeful Demolition", true)]
    [InlineData("Gleeful Demolition", false)]
    public void What_you_controlled_is_known_once_it_has_left(string name, bool mine)
    {
        var game = Start();
        // The only thing there is to target.
        var ring = Put(game, Cards.Named("Sol Ring"), mine ? P0 : P1);
        var hand = game.P0().Hand.Count;
        Spell(game, name, (Color.Blue, 2), (Color.Red, 1));
        Assert.NotEqual(Zone.Battlefield, In(game, ring));
        if (name == "Gleeful Demolition")
            Assert.Equal(mine ? 3 : 0, game.BattlefieldOf(0).Count(x => x.IsToken));
        else
            Assert.Equal(mine ? 2 : 0, game.P0().Hand.Count - hand);
    }
}
