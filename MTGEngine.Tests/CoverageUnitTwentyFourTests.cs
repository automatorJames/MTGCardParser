using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Coverage unit 24: tokens of a card, what an opponent picks, and secret votes between two.</summary>
public sealed class CoverageUnitTwentyFourTests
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

    [Fact]
    public void Disas_token_is_a_tarmogoyf()
    {
        var game = Start();
        Put(game, Cards.Named("Disa the Restless"), P0);
        Put(game, Bear, P1, Zone.Graveyard);
        Put(game, Cards.Named("Lightning Bolt"), P1, Zone.Graveyard);
        Hit(game, "Hill Giant");
        var traits = Characteristics.Of(game.State, Assert.Single(Tokens(game, 0)));
        // A creature and an instant in all graveyards.
        Assert.Equal((2, 3, true, true), (traits.Power, traits.Toughness, traits.Subtypes.Contains("Lhurgoyf"), traits.Colors.Contains(Color.Green)));
        Put(game, Cards.Basic("Forest"), P0, Zone.Graveyard);
        Assert.Equal(3, Characteristics.Of(game.State, Assert.Single(Tokens(game, 0))).Power);
    }

    [Fact]
    public void Tarmogoyf_nest_gives_its_land_the_ability()
    {
        var game = Start();
        Put(game, Bear, P1, Zone.Graveyard);
        var forest = Put(game, Cards.Basic("Forest"), P0);
        var nest = Put(game, Cards.Named("Tarmogoyf Nest"), P0);
        game.Emit(new Attached(nest, forest));
        Mana(game, (Color.Green, 2));
        Activate(game, forest);
        Assert.Equal((1, 2), (Characteristics.Of(game.State, Assert.Single(Tokens(game, 0))).Power, Characteristics.Of(game.State, Tokens(game, 0)[0]).Toughness));
    }

    [Fact]
    public void Ghouls_night_out_takes_one_from_each_graveyard()
    {
        var game = Start();
        var dead = new[] { P0, P0, P1, P1 }.Select((p, n) => Put(game, Creature($"Dead {n}", 2, 2), p, Zone.Graveyard)).ToList();
        Spell(game, "Ghouls' Night Out", (Color.Black, 5));
        var back = dead.Where(x => In(game, x) == Zone.Battlefield).Select(x => game.State.Object(x)).ToList();
        Assert.Equal((2, 1), (back.Count, back.Count(x => x.Owner == P1)));
        Assert.All(back, x =>
        {
            var traits = Characteristics.Of(game.State, x);
            Assert.Equal((P0, true, true, true, true), (x.Controller, traits.Subtypes.Contains("Zombie"), traits.Subtypes.Contains("Bear"), traits.Colors.Contains(Color.Black), traits.HasKeyword("Decayed")));
        });
    }

    [Fact]
    public void Meteor_from_hand_only_burns()
    {
        var game = Start();
        var bear = Put(game, Bear, P1);
        var land = Put(game, Cards.Basic("Plains"), P1);
        Spell(game, "Ultimate Magic: Meteor", (Color.Red, 7));
        Assert.Equal((Zone.Graveyard, Zone.Battlefield), (In(game, bear), In(game, land)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Spotlight_goes_by_what_the_opponent_picks(int pick)
    {
        var game = Start(second: new Eager(option: pick));
        var bear = Put(game, Bear, P1);
        game.Emit(new Tapped(bear));
        var hand = game.P0().Hand.Count;
        Spell(game, "Seize the Spotlight", (Color.Red, 3));
        var now = game.State.Object(bear);
        Assert.Equal(pick == 0 ? (P0, false, true) : (P1, true, false), (now.Controller, now.Tapped, Characteristics.Of(game.State, now).HasKeyword("Haste")));
        Assert.Equal(pick == 0 ? (0, 0) : (1, 1), (game.P0().Hand.Count - hand, Tokens(game, 0).Count));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(0, 1)]
    [InlineData(1, 1)]
    public void Truth_or_consequences_counts_both_votes(int mine, int theirs)
    {
        var game = Start(new Eager(option: mine), new Eager(option: theirs));
        var hand = game.P0().Hand.Count;
        Spell(game, "Truth or Consequences", (Color.Blue, 2), (Color.Red, 2));
        var truth = (mine == 0 ? 1 : 0) + (theirs == 0 ? 1 : 0);
        Assert.Equal((truth, 20 - 3 * (2 - truth)), (game.P0().Hand.Count - hand, game.P1().Life));
    }

    [Fact]
    public void Mob_verdict_is_one_vote_each()
    {
        var game = Start();
        var (theirs, mine) = (Put(game, Bear, P1), Put(game, Bear, P0));
        var hand = game.P0().Hand.Count;
        Spell(game, "Mob Verdict", (Color.Red, 4));
        Assert.Equal((18, 20, Zone.Graveyard, Zone.Battlefield, 1), (game.P1().Life, game.P0().Life, In(game, theirs), In(game, mine), game.P0().Hand.Count - hand));
    }

    [Fact]
    public void Manifold_insights_gives_the_card_they_choose()
    {
        var game = Start();
        var library = game.P0().Library.ToHashSet();
        var bolts = Enumerable.Range(0, 2).Select(_ => Put(game, Cards.Named("Lightning Bolt"), P0, Zone.Library)).ToList();
        game.Emit(new LibraryShuffled(P0, game.P0().Library.RemoveRange(bolts).InsertRange(0, bolts)));
        var (hand, size) = (game.P0().Hand.Count, game.P0().Library.Count);
        Spell(game, "Manifold Insights", (Color.Blue, 3));
        Assert.Equal((1, 1, size - 1), (game.P0().Hand.Count - hand, bolts.Count(x => In(game, x) == Zone.Hand), game.P0().Library.Count));
        Assert.Contains(bolts.Single(x => In(game, x) == Zone.Library), game.P0().Library.TakeLast(9));
    }

    [Fact]
    public void Hunger_tide_finds_by_the_number_sacrificed()
    {
        var game = Start();
        for (var n = 0; n < 3; n++)
            Put(game, Creature($"Food {n}", 1, 1), P0);
        var big = Put(game, Cards.Vanilla("Colossus", "{6}{G}", 7, 7), P0, Zone.Graveyard);
        var small = Put(game, Bear, P0, Zone.Graveyard);
        var saga = Put(game, Cards.Named("The Hunger Tide Rises"), P0);
        game.Emit(new CountersChanged(saga, "lore", 3 - game.State.Object(saga).CountersOf("lore")));
        game.Emit(new CountersChanged(saga, "lore", 1));
        Settle(game);
        var gone = game.State.Objects.Values.Count(x => x.Card.Name.StartsWith("Food") && x.Zone == Zone.Graveyard);
        // The three, and the insects of the chapters before it: six at the most, for a mana value of 2 and not one of 7.
        Assert.Equal((Zone.Graveyard, gone >= 2 ? Zone.Battlefield : Zone.Graveyard), (In(game, big), In(game, small)));
        Assert.True(gone >= 2);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Saw_in_half_makes_two_halves_for_its_controller(bool mine)
    {
        var game = Start();
        var beast = Put(game, Creature("Beast", 5, 4), mine ? P0 : P1);
        Spell(game, "Saw in Half", (Color.Black, 3));
        Assert.Equal(Zone.Graveyard, In(game, beast));
        var halves = Tokens(game, mine ? 0 : 1);
        Assert.Equal(2, halves.Count);
        Assert.All(halves, x => Assert.Equal((3, 2), (Characteristics.Of(game.State, x).Power, Characteristics.Of(game.State, x).Toughness)));
    }

    [Fact]
    public void Biomancys_copies_fight()
    {
        var game = Start();
        var beast = Put(game, Creature("Beast", 3, 5), P0);
        var theirs = Enumerable.Range(0, 2).Select(n => Put(game, Creature($"Foe {n}", 1, 3), P1)).ToList();
        Spell(game, "Aggressive Biomancy", (Color.Green, 4), (Color.Blue, 2));
        Assert.NotEmpty(Tokens(game, 0));
        Assert.All(Tokens(game, 0), x => Assert.Equal(3, Characteristics.Of(game.State, x).Power));
        Assert.Contains(theirs, x => In(game, x) == Zone.Graveyard);
    }

    [Fact]
    public void Teferis_protection_until_your_next_turn()
    {
        var game = Start();
        var (mine, theirs) = (Put(game, Bear, P0), Put(game, Bear, P1));
        Spell(game, "Teferi's Protection", (Color.White, 3));
        Assert.DoesNotContain(game.BattlefieldOf(0), x => x.Id == mine);
        Assert.Contains(game.BattlefieldOf(1), x => x.Id == theirs);
        game.ChangeLife(P0, -3, "test");
        game.DealDamage(theirs, TargetRef.Of(P0), 2, false);
        Assert.Equal(20, game.P0().Life);
        game.Emit(new TurnBegan(2, P1));
        game.ChangeLife(P0, -3, "test");
        Assert.Equal(20, game.P0().Life);
        game.PlayTurn(P0);
        Assert.Contains(game.BattlefieldOf(0), x => x.Id == mine);
        var life = game.P0().Life;
        game.ChangeLife(P0, -3, "test");
        Assert.Equal(life - 3, game.P0().Life);
    }

    [Fact]
    public void Maddening_hex_rolls_for_the_enchanted_player()
    {
        var game = Start();
        var hex = Put(game, Cards.Named("Maddening Hex"), P0);
        game.Emit(new Attached(hex, null, P1));
        Mana(game, (Color.Red, 1));
        Spell(game, "Lightning Bolt");
        // (The stand-in player aims at itself.)
        Assert.Equal((17, 20), (game.P0().Life, game.P1().Life));
        var before = game.P1().Life;
        var bolt = Put(game, Cards.Named("Lightning Bolt"), P1, Zone.Hand);
        game.Emit(new ManaAdded(P1, Color.Red, 1));
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == bolt), P1);
        Settle(game);
        Assert.InRange(before - game.P1().Life, 1, 9);
    }

    [Fact]
    public void Jailbreak_returns_mine_for_theirs()
    {
        var game = Start();
        var theirs = Put(game, Bear, P1, Zone.Graveyard);
        var small = Put(game, Creature("Small", 1, 1), P0, Zone.Graveyard);
        var giant = Put(game, Cards.Named("Hill Giant"), P0, Zone.Graveyard);
        Spell(game, "Jailbreak", (Color.White, 2));
        Assert.Equal((Zone.Battlefield, P1), (In(game, theirs), game.State.Object(theirs).Controller));
        Assert.Equal((Zone.Battlefield, Zone.Graveyard), (In(game, small), In(game, giant)));
    }

    [Fact]
    public void Invert_polarity_takes_or_counters()
    {
        List<bool> took = [];
        for (var n = 0; n < 12; n++)
        {
            var game = Game.Start([Cards.DeckOf("A", (Cards.Basic("Forest"), 40)), Cards.DeckOf("B", (Cards.Basic("Plains"), 40))], [new Eager(), new Eager()], seed: n + 1, handSize: 0, shuffle: false);
            var giant = Put(game, Cards.Named("Hill Giant"), P1, Zone.Hand);
            game.Emit(new ManaAdded(P1, Color.Red, 4));
            game.Emit(new TurnBegan(2, P1));
            game.Emit(new StepBegan(Step.Main1, P1));
            game.Emit(new PriorityGiven(P1));
            game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == giant), P1);
            Spell(game, "Invert Polarity", (Color.Blue, 3), (Color.Red, 3));
            Settle(game);
            took.Add(In(game, giant) == Zone.Battlefield);
            Assert.Equal(took[^1] ? "won" : "lost", game.Log.OfType<MTGEngine.Core.ChoiceMade>().Last(x => x.Prompt == "flip").Choice);
            Assert.Equal(took[^1] ? (Zone.Battlefield, P0) : (Zone.Graveyard, P1), (In(game, giant), game.State.Object(giant).Controller));
        }
        // Both ways, over the dozen.
        Assert.True(took.Distinct().Count() == 2, string.Join(" ", took));
    }

    [Theory]
    [InlineData("Aethersnatch", 6)]
    [InlineData("Commandeer", 7)]
    public void A_permanent_spell_taken_enters_under_its_taker(string name, int mana)
    {
        var game = Start();
        var ring = Put(game, Cards.Named("Sol Ring"), P1, Zone.Hand);
        game.Emit(new ManaAdded(P1, Color.Red, 1));
        game.Emit(new TurnBegan(2, P1));
        game.Emit(new StepBegan(Step.Main1, P1));
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == ring), P1);
        Spell(game, name, (Color.Blue, mana));
        Settle(game);
        Assert.Equal((Zone.Battlefield, P0, P1), (In(game, ring), game.State.Object(ring).Controller, game.State.Object(ring).Owner));
    }

    [Fact]
    public void Perplexing_chimera_is_exchanged_for_the_spell()
    {
        var game = Start();
        var chimera = Put(game, Cards.Named("Perplexing Chimera"), P0);
        var ring = Put(game, Cards.Named("Sol Ring"), P1, Zone.Hand);
        game.Emit(new ManaAdded(P1, Color.Red, 1));
        game.Emit(new TurnBegan(2, P1));
        game.Emit(new StepBegan(Step.Main1, P1));
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == ring), P1);
        Settle(game);
        Assert.Equal((P1, Zone.Battlefield, P0), (game.State.Object(chimera).Controller, In(game, ring), game.State.Object(ring).Controller));
    }

    [Fact]
    public void Meteor_from_exile_takes_a_land_too()
    {
        var game = Start();
        var (bear, land, mine) = (Put(game, Bear, P1), Put(game, Cards.Basic("Plains"), P1), Put(game, Cards.Basic("Forest"), P0));
        var meteor = Put(game, Cards.Named("Ultimate Magic: Meteor"), P0, Zone.Exile);
        game.Emit(new PermissionGranted(new PlayPermission(meteor, P0, game.State.Object(meteor).ZoneChangeCount, game.State.Turn, false)));
        Mana(game, (Color.Red, 7));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == meteor), P0);
        Settle(game);
        Assert.Equal((Zone.Graveyard, Zone.Graveyard, Zone.Battlefield), (In(game, bear), In(game, land), In(game, mine)));
    }
}
