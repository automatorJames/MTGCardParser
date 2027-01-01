using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Cards that counted as playable and were wrong in who pays, "or", what mana was spent, how long, and which object is meant.</summary>
public sealed class ValidatorStaticTests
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

    static ObjectId OnLibrary(Game game, string name, PlayerId of)
    {
        var id = Put(game, Cards.Named(name), of, Zone.Library);
        game.Emit(new LibraryShuffled(of, game.State.Player(of).Library.Remove(id).Insert(0, id)));
        return id;
    }

    static void Begin(Game game, Step step, PlayerId? whose = null)
    {
        game.Emit(new StepBegan(step, whose ?? P0));
        Settle(game);
    }

    static ObjectId[] Lands(Game game, PlayerId of, string name, int count) => [.. Enumerable.Range(0, count).Select(_ => Put(game, Cards.Basic(name), of))];

    static bool On(Game game, ObjectId id) => game.State.Object(id) is { Zone: Zone.Battlefield };

    static int Life(Game game, PlayerId player) => game.State.Player(player).Life;

    static int Tokens(Game game, PlayerId of) => game.State.Battlefield.Count(x => x.Controller == of && x.IsToken);

    static CardDefinition Colored(string name, string cost, string type = "Bear") => Cards.Vanilla(name, cost, 2, 2, type);

    static readonly CardDefinition White = Colored("Test Knight", "{W}", "Knight"), Red = Colored("Test Goblin", "{R}", "Goblin"), Trinket = Cards.Named("Ornithopter");

    // ---- "Or" between groups and kinds ----

    [Theory]
    [InlineData(0, false, true)]
    [InlineData(1, true, false)]
    public void Catastrophe_destroys_all_lands_or_all_creatures(int option, bool land, bool creature)
    {
        var game = Start(new Eager(option: option));
        var (theirs, bear) = (Lands(game, P1, "Plains", 1)[0], Put(game, Bear, P1));
        Spell(game, "Catastrophe", (Color.White, 6));
        Assert.Equal((land, creature), (On(game, theirs), On(game, bear)));
    }

    [Fact]
    public void Reign_of_Terror_destroys_the_creatures_of_one_color()
    {
        var game = Start(new Eager());
        var (green, white) = (Put(game, Bear, P1), Put(game, White, P1));
        Spell(game, "Reign of Terror", (Color.Black, 5));
        Assert.False(On(game, green));
        Assert.True(On(game, white));
        Assert.Equal(18, Life(game, P0));
    }

    [Fact]
    public void Essence_Filter_can_leave_white_enchantments()
    {
        var game = Start(new Eager(option: 1));
        var (blue, white) = (Put(game, Cards.Named("Aether Barrier"), P1), Put(game, Cards.Named("Glorious Anthem"), P1));
        Spell(game, "Essence Filter", (Color.Green, 3));
        Assert.True(On(game, white));
        Assert.False(On(game, blue));
    }

    [Fact]
    public void Mold_Folk_takes_a_creature_or_an_artifact_and_not_both()
    {
        var game = Start();
        var folk = Put(game, Cards.Named("Mold Folk"), P0);
        var (bear, trinket) = (Put(game, Bear, P0), Put(game, Trinket, P0));
        Mana(game, (Color.Black, 1));
        Activate(game, folk);
        Assert.Single(new[] { bear, trinket }, x => On(game, x));
        Assert.Equal(1, Counters(game, folk));
    }

    [Fact]
    public void Mold_Folk_can_take_an_artifact_alone()
    {
        var game = Start();
        var folk = Put(game, Cards.Named("Mold Folk"), P0);
        var trinket = Put(game, Cards.Named("Glorious Anthem"), P0);
        Mana(game, (Color.Black, 1));
        game.Emit(new PriorityGiven(P0));
        Assert.DoesNotContain(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == folk);
        var sphere = Put(game, Cards.Named("Blood Clock"), P0);
        Activate(game, folk);
        Assert.True(On(game, trinket));
        Assert.False(On(game, sphere));
        Assert.Equal(1, Counters(game, folk));
    }

    [Theory]
    [InlineData("Gut, True Soul Zealot")]
    [InlineData("Old Man Willow")]
    public void An_attack_sacrifices_one_of_either_kind(string name)
    {
        var game = Start();
        Lands(game, P0, "Forest", 4);
        var attacker = Put(game, Cards.Named(name), P0);
        var (bear, trinket) = (Put(game, Bear, P0), Put(game, Trinket, P0));
        Attack(game, attacker);
        Assert.True(On(game, attacker));
        Assert.Single(new[] { bear, trinket }, x => On(game, x));
    }

    [Fact]
    public void West_Wind_Avatar_takes_a_token_or_a_land()
    {
        var game = Start();
        var lands = Lands(game, P0, "Forest", 2);
        Enter(game, "West Wind Avatar");
        Assert.Single(lands, x => On(game, x));
        Assert.Equal(23, Life(game, P0));
    }

    [Fact]
    public void Sivriss_takes_one_of_either_kind()
    {
        var game = Start(second: new Eager(yes: false));
        var sivriss = Put(game, Cards.Named("Sivriss, Nightmare Speaker"), P0);
        var (bear, trinket) = (Put(game, Bear, P0), Put(game, Trinket, P0));
        Activate(game, sivriss);
        Assert.Single(new[] { bear, trinket }, x => On(game, x));
    }

    [Fact]
    public void Omen_of_Fire_takes_a_plains_or_a_white_permanent()
    {
        var game = Start();
        var (plains, knight) = (Lands(game, P1, "Plains", 2), Put(game, White, P1));
        Spell(game, "Omen of Fire", (Color.Red, 5));
        Assert.Equal(2, plains.Append(knight).Count(x => On(game, x)));
    }

    // ---- Who is asked to pay ----

    [Fact]
    public void Killing_Wave_asks_each_creatures_controller()
    {
        var game = Start(new Eager(yes: false));
        var (mine, theirs) = (Put(game, Bear, P0), Put(game, Bear, P1));
        var card = Put(game, Cards.Named("Killing Wave"), P0, Zone.Hand);
        Mana(game, (Color.Black, 3));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Where(x => x.Card == card).First(), P0);
        Settle(game);
        Assert.False(On(game, mine));
        Assert.True(On(game, theirs));
        Assert.Equal((20, 18), (Life(game, P0), Life(game, P1)));
    }

    [Fact]
    public void Aether_Barrier_asks_the_one_who_cast()
    {
        var game = Start(new Eager(), new Eager(yes: false));
        Put(game, Cards.Named("Aether Barrier"), P1);
        var forests = Lands(game, P0, "Forest", 3);
        var bear = Put(game, Bear, P0, Zone.Hand);
        Cast(game, bear);
        Assert.True(On(game, bear));
        Assert.All(forests, x => Assert.True(On(game, x)));
        Assert.All(forests, x => Assert.True(game.State.Object(x).Tapped));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Blood_Clock_asks_the_player_whose_upkeep_it_is(int whose)
    {
        var (player, other) = whose == 0 ? (P0, P1) : (P1, P0);
        var game = Start(new Eager(yes: whose == 0), new Eager(yes: whose == 1));
        Put(game, Cards.Named("Blood Clock"), P1);
        var forest = Lands(game, player, "Forest", 1)[0];
        game.Emit(new TurnBegan(2, player));
        Begin(game, Step.Upkeep, player);
        Assert.True(On(game, forest));
        Assert.Equal((18, 20), (Life(game, player), Life(game, other)));
    }

    [Fact]
    public void Fade_Away_asks_each_creatures_controller()
    {
        var game = Start(new Eager(yes: false));
        var mine = new[] { Put(game, Bear, P0) };
        var theirs = new[] { Put(game, Bear, P1), Lands(game, P1, "Plains", 1)[0] };
        Spell(game, "Fade Away", (Color.Blue, 3));
        Assert.DoesNotContain(mine, x => On(game, x));
        Assert.All(theirs, x => Assert.True(On(game, x)));
        Assert.True(game.State.Object(theirs[1]).Tapped);
    }

    [Fact]
    public void Stench_of_Evil_asks_each_lands_controller()
    {
        var game = Start(new Eager(), new Eager(yes: false));
        Lands(game, P0, "Plains", 1);
        Lands(game, P0, "Swamp", 2);
        Lands(game, P1, "Plains", 2);
        Lands(game, P1, "Swamp", 4);
        Spell(game, "Stench of Evil", (Color.Black, 4));
        Assert.Equal((20, 18), (Life(game, P0), Life(game, P1)));
    }

    [Theory]
    [InlineData(true, 20, 19)]
    [InlineData(false, 19, 20)]
    public void Lim_Duls_Hex_asks_each_player_for_themselves(bool first, int mine, int theirs)
    {
        var game = Start(new Eager(first), new Eager(!first));
        Put(game, Cards.Named("Lim-Dûl's Hex"), P0);
        Lands(game, P0, "Swamp", 1);
        Lands(game, P1, "Swamp", 1);
        Begin(game, Step.Upkeep);
        Assert.Equal((mine, theirs), (Life(game, P0), Life(game, P1)));
    }

    [Theory]
    [InlineData(true, false, 19, 20, true)]
    [InlineData(false, true, 20, 19, true)]
    [InlineData(false, false, 20, 20, false)]
    public void Cleansing_lets_any_player_pay_for_a_land(bool first, bool second, int mine, int theirs, bool stays)
    {
        var game = Start(new Eager(first), new Eager(second));
        var land = Lands(game, P1, "Plains", 1)[0];
        Spell(game, "Cleansing", (Color.White, 3));
        Assert.Equal((mine, theirs), (Life(game, P0), Life(game, P1)));
        Assert.Equal(stays, On(game, land));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Icy_Prison_lets_any_player_pay(int who)
    {
        var game = Start(new Eager(who == 0), new Eager(who == 1));
        var prison = Put(game, Cards.Named("Icy Prison"), P0);
        Settle(game);
        var lands = Lands(game, who == 0 ? P0 : P1, "Island", 3);
        Begin(game, Step.Upkeep);
        Assert.True(On(game, prison));
        Assert.All(lands, x => Assert.True(game.State.Object(x).Tapped));
    }

    [Theory]
    [InlineData(true, 3)]
    [InlineData(false, 7)]
    public void Wild_Might_is_undone_by_an_opponent_who_pays(bool pays, int power)
    {
        // (Any player may pay, the one who cast it too, who doesn't.)
        var game = Start(new Fed("Test Bear", yes: false), new Eager(pays));
        var bear = Put(game, Bear, P0);
        Lands(game, P0, "Forest", 4);
        Lands(game, P1, "Plains", 2);
        Spell(game, "Wild Might", (Color.Green, 2));
        Assert.Equal(power, Power(game, bear));
    }

    [Fact]
    public void Soul_Strings_asks_the_opponent_and_not_the_one_who_cast_it()
    {
        var game = Start(second: new Eager(yes: false));
        var dead = new[] { Put(game, Bear, P0, Zone.Graveyard), Put(game, Bear, P0, Zone.Graveyard) };
        Spell(game, "Soul Strings", (Color.Black, 5));
        Assert.All(dead, x => Assert.Equal(Zone.Hand, game.State.Object(x).Zone));
    }

    [Fact]
    public void Cut_the_Tethers_asks_each_spirits_owner()
    {
        var game = Start(new Eager(yes: false));
        var spirit = Colored("Test Spirit", "{U}", "Spirit");
        var (mine, theirs) = (Put(game, spirit, P0), Put(game, spirit, P1));
        Lands(game, P0, "Island", 3);
        Lands(game, P1, "Plains", 3);
        Spell(game, "Cut the Tethers", (Color.Blue, 4));
        Assert.False(On(game, mine));
        Assert.True(On(game, theirs));
    }

    [Fact]
    public void Slow_Motion_is_about_the_creature_and_its_controller()
    {
        var game = Start(new Eager(), new Eager(yes: false));
        var bear = Put(game, Bear, P0);
        var aura = Put(game, Cards.Named("Slow Motion"), P1);
        game.Emit(new Attached(aura, bear));
        var forests = Lands(game, P0, "Forest", 2);
        Begin(game, Step.Upkeep);
        Assert.True(On(game, bear));
        Assert.All(forests, x => Assert.True(game.State.Object(x).Tapped));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Erosion_asks_the_lands_controller(bool pays)
    {
        var game = Start(new Eager(pays), new Eager(!pays));
        var forest = Lands(game, P0, "Forest", 1)[0];
        var aura = Put(game, Cards.Named("Erosion"), P1);
        game.Emit(new Attached(aura, forest));
        Begin(game, Step.Upkeep);
        Assert.Equal(pays, On(game, forest));
        Assert.Equal(20, Life(game, P1));
    }

    [Theory]
    [InlineData("Thelon's Chant", "Swamp")]
    [InlineData("Tourach's Chant", "Forest")]
    public void The_Chants_ask_the_player_who_put_the_land(string name, string land)
    {
        var game = Start(new Eager(), new Eager(yes: false));
        Put(game, Cards.Named(name), P1);
        var bear = Put(game, Creature("Test Ox", 2, 4, "Ox"), P0);
        var card = Put(game, Cards.Basic(land), P0, Zone.Hand);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<PlayLand>().First(x => x.Card == card), P0);
        Settle(game);
        Assert.Equal(20, Life(game, P0));
        Assert.Equal(1, Counters(game, bear, "-1/-1"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Seizures_asks_the_creatures_controller(bool mine)
    {
        var (player, other) = mine ? (P0, P1) : (P1, P0);
        var game = Start(new Eager(mine), new Eager(!mine));
        var bear = Put(game, Bear, player);
        var aura = Put(game, Cards.Named("Seizures"), P0);
        game.Emit(new Attached(aura, bear));
        var lands = Lands(game, player, "Forest", 3);
        game.Emit(new Tapped(bear));
        Settle(game);
        Assert.Equal((20, 20), (Life(game, player), Life(game, other)));
        Assert.All(lands, x => Assert.True(game.State.Object(x).Tapped));
    }

    [Fact]
    public void Withdraw_asks_the_second_creatures_controller()
    {
        var game = Start(new Eager(), new Eager(yes: false));
        var (theirs, mine) = (Put(game, Bear, P1), Put(game, Bear, P0));
        var island = Lands(game, P0, "Forest", 1)[0];
        Spell(game, "Withdraw", (Color.Blue, 2));
        Assert.False(On(game, theirs));
        Assert.True(On(game, mine));
        Assert.True(game.State.Object(island).Tapped);
    }

    // ---- The one enchanted ----

    [Fact]
    public void Paroxysm_gives_the_creature_its_bonus()
    {
        var game = Start();
        var bear = Put(game, Bear, P0);
        var aura = Put(game, Cards.Named("Paroxysm"), P1);
        game.Emit(new Attached(aura, bear));
        OnLibrary(game, "Lightning Bolt", P0);
        Begin(game, Step.Upkeep);
        Assert.Equal(5, Power(game, bear));
    }

    [Fact]
    public void Apathy_untaps_the_creature()
    {
        var game = Start();
        var bear = Put(game, Bear, P0);
        var aura = Put(game, Cards.Named("Apathy"), P1);
        game.Emit(new Attached(aura, bear));
        Put(game, Bolt, P0, Zone.Hand);
        game.Emit(new Tapped(bear));
        Begin(game, Step.Upkeep);
        Assert.False(game.State.Object(bear).Tapped);
    }

    // ---- What mana was spent ----

    [Theory]
    [InlineData(1, 0)]
    [InlineData(2, 0)]
    [InlineData(3, 1)]
    public void Paragon_of_Modernity_counts_colors_and_not_mana(int colors, int counters)
    {
        var game = Start();
        var paragon = Put(game, Cards.Named("Paragon of Modernity"), P0);
        Color[] each = [Color.Red, Color.Green, Color.White];
        foreach (var i in Enumerable.Range(0, 3))
            Mana(game, (each[Math.Min(i, colors - 1)], 1));
        Activate(game, paragon);
        Assert.Equal(counters, Counters(game, paragon));
    }

    [Theory]
    [InlineData(1, 2)]
    [InlineData(2, 0)]
    public void Steel_Exemplar_counts_colors_and_not_mana(int colors, int counters)
    {
        var game = Start();
        var card = Put(game, Cards.Named("Steel Exemplar"), P0, Zone.Hand);
        Mana(game, (Color.Red, colors == 1 ? 5 : 3), (Color.Green, colors == 1 ? 0 : 2));
        Cast(game, card);
        Assert.Equal(counters, Counters(game, card));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Jetmirs_Fixer_asks_where_the_mana_came_from(bool treasure)
    {
        var game = Start();
        var fixer = Put(game, Cards.Named("Jetmir's Fixer"), P0);
        Lands(game, P0, "Mountain", 1);
        if (!treasure)
            Lands(game, P0, "Forest", 1);
        if (treasure)
            game.CreateToken(new MTGRulesIR.Model.TokenSpec(Predefined: "Treasure"), P0);
        Activate(game, fixer);
        Assert.Equal(treasure ? 1 : 0, Counters(game, fixer));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Forsworn_Paladin_asks_where_the_mana_came_from(bool treasure)
    {
        var game = Start();
        var paladin = Put(game, Cards.Named("Forsworn Paladin"), P0);
        Lands(game, P0, "Swamp", treasure ? 2 : 3);
        if (treasure)
            game.CreateToken(new MTGRulesIR.Model.TokenSpec(Predefined: "Treasure"), P0);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == paladin && x.Text.Contains("+2/+0")), P0);
        Settle(game);
        Assert.Equal(treasure, Has(game, paladin, "Deathtouch"));
    }

    [Theory]
    [InlineData(3, true)]
    [InlineData(2, false)]
    public void Inga_and_Esika_asks_how_much_creatures_made(int elves, bool draws)
    {
        var game = Start();
        Put(game, Cards.Named("Inga and Esika"), P0);
        for (var i = 0; i < elves; i++)
            Put(game, Cards.Named("Llanowar Elves"), P0);
        Lands(game, P0, "Forest", 3 - elves);
        var card = Put(game, Creature("Test Ox", 2, 4, "Ox") with { ManaCost = ManaCost.Parse("{G}{G}{G}") }, P0, Zone.Hand);
        var held = game.State.Player(P0).Hand.Count;
        Cast(game, card);
        Assert.True(On(game, card));
        Assert.Equal(held - 1 + (draws ? 1 : 0), game.State.Player(P0).Hand.Count);
    }

    // ---- How long ----

    [Fact]
    public void Blue_Dragon_weakens_until_your_next_turn_and_not_after()
    {
        var game = Start();
        var oxen = Enumerable.Range(0, 3).Select(i => Put(game, Creature($"Test Ox {i}", 5, 5, "Ox"), P1)).ToList();
        Enter(game, "Blue Dragon");
        Assert.Equal([2, 3, 4], oxen.Select(x => Power(game, x)).Order());
        game.Emit(new TurnBegan(2, P1));
        Assert.Equal([2, 3, 4], oxen.Select(x => Power(game, x)).Order());
        game.Emit(new TurnBegan(3, P0));
        Assert.Equal([5, 5, 5], oxen.Select(x => Power(game, x)));
    }

    // ---- A card's own name in what it gives a token; the token just made ----

    [Fact]
    public void Deathpact_Angel_comes_back()
    {
        var game = Start(new Fed("Deathpact Angel"));
        var angel = Put(game, Cards.Named("Deathpact Angel"), P0);
        game.MoveToZone(angel, Zone.Graveyard, P0);
        Settle(game);
        var cleric = game.State.Battlefield.Single(x => x.IsToken).Id;
        game.Emit(new SummoningSicknessCleared(P0));
        Mana(game, (Color.White, 4), (Color.Black, 2));
        Activate(game, cleric);
        Assert.Contains(game.State.Battlefield, x => x.Card.Name == "Deathpact Angel");
        Assert.Equal(0, Tokens(game, P0));
    }

    [Fact]
    public void Rekindling_Phoenix_comes_back()
    {
        var game = Start(new Fed("Rekindling Phoenix"));
        var phoenix = Put(game, Cards.Named("Rekindling Phoenix"), P0);
        game.MoveToZone(phoenix, Zone.Graveyard, P0);
        Settle(game);
        Begin(game, Step.Upkeep);
        var back = Assert.Single(game.State.Battlefield, x => x.Card.Name == "Rekindling Phoenix");
        Assert.True(Has(game, back.Id, "Haste"));
        Assert.Equal(0, Tokens(game, P0));
    }

    [Fact]
    public void Sound_the_Call_counts_its_own_name()
    {
        var game = Start();
        Put(game, Cards.Named("Sound the Call"), P0, Zone.Graveyard);
        Spell(game, "Sound the Call", (Color.Green, 3));
        Assert.Equal(3, Power(game, game.State.Battlefield.Single(x => x.IsToken).Id));
    }

    [Fact]
    public void Paradox_Zone_puts_the_counters_on_the_token()
    {
        var game = Start();
        var zone = Put(game, Cards.Named("Paradox Zone"), P0);
        Settle(game);
        game.Emit(new CountersChanged(zone, "growth", 1 - Counters(game, zone, "growth")));
        Begin(game, Step.End);
        Assert.Equal(2, Counters(game, game.State.Battlefield.Single(x => x.IsToken).Id));
        Assert.Equal(0, Counters(game, zone));
    }

    [Fact]
    public void Lattice_Library_puts_the_counters_on_the_token()
    {
        var game = Start();
        var library = Put(game, Cards.Named("Lattice Library"), P0);
        game.Emit(new CountersChanged(library, "study", 3));
        Settle(game);
        Assert.Equal(Counters(game, library, "study"), Counters(game, game.State.Battlefield.Single(x => x.IsToken).Id));
        Assert.Equal(0, Counters(game, library));
    }

    [Fact]
    public void Fractal_Harness_puts_the_counters_on_the_token()
    {
        var game = Start();
        var card = Put(game, Cards.Named("Fractal Harness"), P0, Zone.Hand);
        Mana(game, (Color.Green, 5));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Where(x => x.Card == card).First(), P0);
        Settle(game);
        var token = game.State.Battlefield.Single(x => x.IsToken);
        Assert.True(Counters(game, token.Id) > 0);
        Assert.Equal(token.Id, game.State.Object(card).AttachedTo);
    }

    // ---- "A creature or basic land card" ----

    [Theory]
    [InlineData("Llanowar Elves", true)]
    [InlineData("Lightning Bolt", false)]
    public void The_Huntsmans_Redemption_finds_a_creature_too(string name, bool found)
    {
        var game = Start(new Fed(name));
        var card = OnLibrary(game, name, P0);
        var bear = Put(game, Bear, P0);
        var saga = Put(game, Cards.Named("The Huntsman's Redemption"), P0);
        Settle(game);
        game.Emit(new CountersChanged(saga, "lore", 2 - Counters(game, saga, "lore")));
        Settle(game);
        Assert.Equal(found ? Zone.Hand : Zone.Library, game.State.Object(card).Zone);
    }

    [Theory]
    [InlineData("Definitely Not a Turtle", "Forest", true)]
    [InlineData("Definitely Not a Turtle", "Lightning Bolt", false)]
    [InlineData("Worzel, the Protector", "Plains", true)]
    [InlineData("Worzel, the Protector", "Lightning Bolt", false)]
    public void Either_a_kind_or_a_narrower_one(string name, string top, bool taken)
    {
        var game = Start(new Fed(top));
        foreach (var id in game.State.Player(P0).Library.Take(8).ToList())
            game.MoveToZone(id, Zone.Exile, P0);
        for (var i = 0; i < 6; i++)
            Put(game, Bolt, P0, Zone.Library);
        foreach (var id in game.State.Player(P0).Library.Where(x => game.State.Object(x).Card.Name == "Forest").ToList())
            game.MoveToZone(id, Zone.Exile, P0);
        var card = Put(game, top is "Forest" or "Plains" ? Cards.Basic(top) : Cards.Named(top), P0, Zone.Library);
        game.Emit(new LibraryShuffled(P0, game.State.Player(P0).Library.Remove(card).Insert(0, card)));
        var source = Put(game, Cards.Named(name), P0);
        if (name.StartsWith("Worzel"))
        {
            game.Emit(new CountersChanged(source, "loyalty", 5));
            game.Emit(new PriorityGiven(P0));
            game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == source && x.Text.Contains("look at", StringComparison.OrdinalIgnoreCase)), P0);
        }
        else
            game.MoveToZone(source, Zone.Graveyard, P0);
        Settle(game);
        Assert.Equal(taken ? Zone.Hand : Zone.Library, game.State.Object(card).Zone);
    }
}
