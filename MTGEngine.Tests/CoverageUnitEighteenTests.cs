using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Coverage unit 18: reveals, exert, amass and spells given a keyword.</summary>
public sealed class CoverageUnitEighteenTests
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

    [Theory]
    [InlineData(0, 7)]
    [InlineData(3, 4)]
    public void Chiss_gorias_spell_has_affinity(int artifacts, int cost)
    {
        var game = Start();
        var chiss = Put(game, Cards.Named("Chiss-Goria, Forge Tyrant"), P0);
        for (var n = 0; n < artifacts; n++)
            Put(game, Cards.Vanilla($"Rock {n}", "{0}", 0, 9, "Golem") with { Types = ["Artifact", "Creature"] }, P0);
        var relic = Put(game, Cards.Vanilla("Relic", "{8}", 8, 8, "Golem") with { Types = ["Artifact", "Creature"] }, P0, Zone.Library);
        game.Emit(new LibraryShuffled(P0, game.P0().Library.Remove(relic).Insert(0, relic)));
        var held = Put(game, Cards.Vanilla("Held", "{8}", 8, 8, "Golem") with { Types = ["Artifact", "Creature"] }, P0, Zone.Hand);
        var chissIsArtifact = Characteristics.Of(game.State, game.State.Object(chiss)).Types.Contains("Artifact") ? 1 : 0;
        Attack(game, chiss);
        Settle(game);
        Assert.Equal(Zone.Exile, game.State.Object(relic).Zone);
        Assert.Equal((cost + 1 - chissIsArtifact, 8), (Cost(game, relic), Cost(game, held)));
    }

    [Theory]
    [InlineData(true, 2, 0, 19)]
    public void Will_is_wernog(bool they, int mine, int less, int life)
    {
        var game = Start(new Eager(), new Eager(yes: !they));
        Enter(game, "Will the Wise");
        Assert.Equal((mine - 1, life), (game.BattlefieldOf(0).Count(x => x.IsToken) - less, game.P1().Life));
    }

    [Fact]
    public void Bounty_of_skemfar_takes_a_land_and_an_elf()
    {
        var game = Start();
        foreach (var name in new[] { "Forest", "Hill Giant", "Llanowar Elves", "Hill Giant", "Grizzly Bears", "Hill Giant" })
            OnLibrary(game, name, P0);
        var six = game.P0().Library.Take(6).ToList();
        Spell(game, "Bounty of Skemfar", (Color.Green, 3));
        var land = Assert.Single(game.BattlefieldOf(0));
        Assert.Equal(("Forest", true), (land.Card.Name, land.Tapped));
        Assert.Contains(game.P0().Hand, x => game.State.Object(x).Card.Name == "Llanowar Elves");
        Assert.Equal(4, game.P0().Library.TakeLast(4).Count(six.Contains));
    }

    [Theory]
    [InlineData(0, "Forest")]
    [InlineData(1, "Grizzly Bears")]
    public void Abundant_harvest_finds_the_chosen_kind(int option, string found)
    {
        var game = Start(new Eager(option: option));
        EmptyHand(game, P0);
        OnLibrary(game, "Forest", P0);
        OnLibrary(game, "Grizzly Bears", P0);
        if (option == 1)
            OnLibrary(game, "Forest", P0);
        Spell(game, "Abundant Harvest", (Color.Green, 1));
        Assert.Equal(found, game.State.Object(Assert.Single(game.P0().Hand)).Card.Name);
    }

    [Fact]
    public void Orcs_mill_by_the_army()
    {
        var game = Start(new Eager(face: true));
        var army = Put(game, Creature("Army", 2, 2) with { Subtypes = ["Orc", "Army"] }, P0);
        Spell(game, "Surrounded by Orcs", (Color.Blue, 5));
        Assert.Equal((5, 5), (Power(game, army), game.P1().Graveyard.Count));
    }

    [Theory]
    [InlineData(true, 3)]
    [InlineData(false, 1)]
    public void Excised_permanents_controller_incubates(bool theirs, int value)
    {
        var game = Start();
        var target = Put(game, Cards.Vanilla("Thing", $"{{{value}}}", 1, 1, "Bear"), theirs ? P1 : P0);
        Spell(game, "Excise the Imperfect", (Color.White, 5));
        Assert.Equal(Zone.Exile, game.State.Object(target).Zone);
        Assert.Equal(value, Assert.Single(game.BattlefieldOf(theirs ? 1 : 0), x => x.IsToken).CountersOf("+1/+1"));
        Assert.DoesNotContain(game.BattlefieldOf(theirs ? 0 : 1), x => x.IsToken);
    }

    [Fact]
    public void Swarmyard_massacre_shrinks_the_rest()
    {
        var game = Start();
        var rat = Put(game, Creature("Rat", 1, 1, "Rat"), P0);
        var giant = Put(game, Creature("Giant", 5, 5), P1);
        var bear = Put(game, Bear, P1);
        Spell(game, "Swarmyard Massacre", (Color.Black, 6));
        Assert.Equal((1, 2, Zone.Graveyard), (Power(game, rat), Power(game, giant), game.State.Object(bear).Zone));
        Assert.Equal(3, game.BattlefieldOf(0).Count());
    }

    [Theory]
    [InlineData("{1}", true)]
    [InlineData("{0}", false)]
    public void Press_the_enemy_casts_no_more_than_it_returned(string cost, bool cast)
    {
        var game = Start(new Eager(face: true));
        EmptyHand(game, P0);
        var target = Put(game, Cards.Vanilla("Thing", cost, 1, 1, "Bear"), P1);
        var bolt = Put(game, Bolt, P0, Zone.Hand);
        Spell(game, "Press the Enemy", (Color.Blue, 4));
        Assert.Equal((Zone.Hand, cast ? Zone.Graveyard : Zone.Hand), (game.State.Object(target).Zone, game.State.Object(bolt).Zone));
    }

    [Fact]
    public void Ace_blows_up_an_artifact_and_fights()
    {
        var game = Start();
        var ace = Put(game, Cards.Named("Ace, Fearless Rebel"), P0);
        var before = Power(game, ace);
        var rock = Put(game, Cards.Named("Bonesplitter"), P0);
        var wall = Put(game, Creature("Wall", 0, 9), P1);
        Attack(game, ace);
        Settle(game);
        Assert.Equal((Zone.Graveyard, before + 1, before + 1), (game.State.Object(rock).Zone, Power(game, ace), game.State.Object(wall).Damage));
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 0)]
    public void Anep_exerts_for_two_cards(bool exerts, int exiled)
    {
        var game = Start(new Eager(yes: exerts), new PassiveAgent());
        Put(game, Cards.Named("Anep, Vizier of Hazoret"), P0);
        game.PlayTurn(P0);
        Assert.Equal(exiled, game.P0().Exile.Count);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void Hoarding_broodlord_gives_convoke_from_exile_only(bool exiled, bool castable)
    {
        var game = Start();
        EmptyHand(game, P0);
        Put(game, Cards.Named("Hoarding Broodlord"), P0);
        for (var n = 0; n < 3; n++)
            Put(game, Cards.Vanilla($"Red {n}", "{R}", 1, 1, "Bear"), P0);
        ObjectId bolt;
        if (exiled)
        {
            bolt = OnLibrary(game, "Lightning Bolt", P0);
            Spell(game, "Act on Impulse", (Color.Red, 3));
        }
        else
            bolt = Put(game, Cards.Named("Lightning Bolt"), P0, Zone.Hand);
        game.Emit(new PriorityGiven(P0));
        Assert.Equal(castable, game.LegalActions(P0).Any(x => x is CastSpell cast && cast.Card == bolt));
    }

    [Fact]
    public void Reality_scramble_finds_the_same_type()
    {
        var game = Start();
        var bear = Put(game, Bear, P0);
        var giant = OnLibrary(game, "Hill Giant", P0);
        var relic = OnLibrary(game, "Bonesplitter", P0);
        Spell(game, "Reality Scramble", (Color.Red, 4));
        Assert.Equal((Zone.Library, Zone.Battlefield, Zone.Library), (game.State.Object(bear).Zone, game.State.Object(giant).Zone, game.State.Object(relic).Zone));
    }

    [Fact]
    public void Calibrated_blast_deals_the_mana_value()
    {
        var game = Start(new Eager(face: true));
        var giant = OnLibrary(game, "Hill Giant", P0);
        OnLibrary(game, "Forest", P0);
        Spell(game, "Calibrated Blast", (Color.Red, 3));
        Assert.Equal(16, game.P1().Life);
        Assert.Contains(giant, game.P0().Library.TakeLast(2));
    }

    [Fact]
    public void Blitzball_draws_for_each_kind_of_counter()
    {
        var game = Start();
        var stadium = Put(game, Cards.Named("Blitzball Stadium"), P0);
        var bear = Put(game, Bear, P0);
        game.Emit(new CountersChanged(bear, "+1/+1", 3));
        game.Emit(new CountersChanged(bear, "shield", 1));
        Mana(game, (Color.Green, 3));
        game.Emit(new PriorityGiven(P0));
        Activate(game, stadium);
        Assert.True(Characteristics.Of(game.State, game.State.Object(bear)).Cant("BeBlocked"));
        var hand = game.P0().Hand.Count;
        Hit(game, bear, P1, 2, true);
        Assert.Equal(hand + 2, game.P0().Hand.Count);
    }

    [Fact]
    public void Noctis_returns_attacking_on_the_owners_next_turn()
    {
        var game = Start(null, new PassiveAgent());
        var noctis = Put(game, Cards.Named("Noctis, Heir Apparent"), P0);
        Mana(game, (Color.Green, 3));
        game.Emit(new PriorityGiven(P0));
        Activate(game, noctis);
        Assert.Equal(Zone.Exile, game.State.Object(noctis).Zone);
        game.PlayTurn(P1);
        Assert.Equal((Zone.Exile, 20), (game.State.Object(noctis).Zone, game.P1().Life));
        game.PlayTurn(P0);
        Assert.Equal(Zone.Battlefield, game.State.Object(noctis).Zone);
        Assert.True(game.P1().Life < 20);
    }

    static string OptionsOf(Game game) => string.Join(",", game.Log.OfType<CastOptionsChosen>().LastOrDefault()?.Options ?? []);

    [Theory]
    [InlineData("Ian Chesterton", "Saga", 3)]
    [InlineData("Ian Chesterton", "Bear", 1)]
    [InlineData("Hatchery Sliver", "Sliver", 3)]
    [InlineData("Hatchery Sliver", "Bear", 1)]
    public void The_right_spells_have_replicate(string name, string kind, int made)
    {
        var game = Start();
        Put(game, Cards.Named(name), P0);
        var saga = Cards.Vanilla("Test Saga", "{1}{G}", 0, 9) with { Types = ["Enchantment", "Creature"], Subtypes = ["Saga"] };
        var before = game.BattlefieldOf(0).Count();
        var card = Put(game, kind == "Saga" ? saga : Creature("Test " + kind, 2, 2, kind), P0, Zone.Hand);
        Mana(game, (Color.Green, 6));
        Cast(game, card);
        Assert.Equal(before + made, game.BattlefieldOf(0).Count());
    }

    [Theory]
    [InlineData(true, 14)]
    [InlineData(false, 17)]
    public void Rassilon_gives_conspire_from_exile_only(bool exiled, int life)
    {
        var game = Start(new Eager(face: true));
        Put(game, Cards.Named("Rassilon, the War President"), P0);
        for (var n = 0; n < 2; n++)
            Put(game, Cards.Vanilla($"Red {n}", "{R}", 1, 1, "Bear"), P0);
        ObjectId bolt;
        if (exiled)
        {
            bolt = OnLibrary(game, "Lightning Bolt", P0);
            Spell(game, "Act on Impulse", (Color.Red, 3));
            Assert.Equal(Zone.Exile, game.State.Object(bolt).Zone);
        }
        else
            bolt = Put(game, Cards.Named("Lightning Bolt"), P0, Zone.Hand);
        Play(game, bolt);
        Assert.Equal((exiled, life), (OptionsOf(game).Contains("Conspired"), game.P1().Life));
    }

    [Fact]
    public void An_incubator_token_makes_no_animation_of_its_maker()
    {
        var game = Start();
        var defector = Enter(game, "Infected Defector");
        var was = game.State.Object(defector).Card;
        Assert.Equal(was.Power, Power(game, defector));
        Assert.DoesNotContain("Artifact", Characteristics.Of(game.State, game.State.Object(defector)).Types);
    }
}
