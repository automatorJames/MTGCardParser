using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Coverage unit 19: dice counted one by one, creatures put face down as something, and the next spell.</summary>
public sealed class CoverageUnitNineteenTests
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

    static List<int> Dice(Game game) => [.. game.LastDice];

    static Characteristics Now(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id));

    [Fact]
    public void Clown_car_counts_each_die()
    {
        var game = Start();
        var car = Put(game, Cards.Named("Clown Car"), P0, Zone.Hand);
        Mana(game, (Color.Green, 5));
        Cast(game, car);
        var dice = Dice(game);
        Assert.Equal(5, dice.Count);
        Assert.Equal((dice.Count(x => x % 2 != 0), dice.Count(x => x % 2 == 0)), (game.BattlefieldOf(0).Count(x => x.IsToken), game.State.Object(car).CountersOf("+1/+1")));
    }

    [Fact]
    public void Attempted_murder_counts_each_die()
    {
        var game = Start();
        var wall = Put(game, Creature("Wall", 0, 30), P1);
        Spell(game, "Attempted Murder", (Color.Black, 7));
        var dice = Dice(game);
        Assert.NotEmpty(dice);
        Assert.Equal((dice.Count(x => x % 2 == 0) * 2, dice.Count(x => x % 2 != 0)), (game.State.Object(wall).CountersOf("-1/-1"), game.BattlefieldOf(0).Count(x => x.IsToken)));
    }

    [Fact]
    public void Luck_bobblehead_rolls_a_die_for_each_bobblehead()
    {
        var game = Start();
        var luck = Put(game, Cards.Named("Luck Bobblehead"), P0);
        Put(game, Cards.Vanilla("Other", "{3}", 0, 1) with { Types = ["Artifact"], Subtypes = ["Bobblehead"] }, P0);
        Mana(game, (Color.Green, 1));
        game.Emit(new PriorityGiven(P0));
        var roll = game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == luck).MaxBy(x => x.Index);
        game.Take(roll, P0);
        Settle(game);
        Assert.Equal(2, game.LastDice.Count);
        var treasures = game.BattlefieldOf(0).Where(x => x.IsToken).ToList();
        Assert.Equal(game.LastDice.Count(x => x % 2 == 0), treasures.Count);
        Assert.All(treasures, x => Assert.True(x.Tapped));
        Assert.Null(game.State.Winner);
    }

    [Fact]
    public void Rhoda_grows_for_a_tap_that_is_no_attack()
    {
        var game = Start();
        var rhoda = Put(game, Cards.Named("Rhoda, Geist Avenger"), P0);
        var bear = Put(game, Bear, P1);
        game.Emit(new Tapped(bear));
        Settle(game);
        Assert.Equal(1, game.State.Object(rhoda).CountersOf("+1/+1"));
        game.Emit(new Tapped(Put(game, Bear, P0)));
        Settle(game);
        Assert.Equal(1, game.State.Object(rhoda).CountersOf("+1/+1"));
    }

    [Fact]
    public void Rhoda_does_not_grow_for_attackers()
    {
        var game = Start(new PassiveAgent());
        var rhoda = Put(game, Cards.Named("Rhoda, Geist Avenger"), P0);
        Put(game, Bear, P1);
        game.PlayTurn(P1);
        Assert.Equal((18, 0), (game.P0().Life, game.State.Object(rhoda).CountersOf("+1/+1")));
    }

    [Fact]
    public void Stagecoach_gives_cascade_once_for_each_kind()
    {
        var game = Start(new Eager(face: true));
        Attack(game, Put(game, Cards.Named("Smoldering Stagecoach"), P0));
        int Cascades() => game.Log.OfType<ZoneMoved>().Count(x => x.From == Zone.Library && x.To == Zone.Exile);
        var before = Cascades();
        Play(game, Put(game, Bear, P0, Zone.Hand));
        Assert.Equal(before, Cascades());
        Play(game, Put(game, Bolt, P0, Zone.Hand));
        var once = Cascades();
        Assert.True(once > before);
        Play(game, Put(game, Bolt, P0, Zone.Hand));
        Assert.Equal(once, Cascades());
    }

    [Fact]
    public void Infiniscope_gains_half_of_x()
    {
        var game = Start(new Eager(face: true));
        var scope = Put(game, Cards.Named("Brass Infiniscope"), P0);
        game.Emit(new PriorityGiven(P0));
        Activate(game, scope);
        var blaze = Put(game, Cards.Named("Blaze"), P0, Zone.Hand);
        Mana(game, (Color.Red, 4));
        var hand = game.P0().Hand.Count;
        Cast(game, blaze);
        var x = 20 - game.P1().Life;
        Assert.True(x >= 4);
        Assert.Equal((20 + x / 2, hand), (game.P0().Life, game.P0().Hand.Count));
    }

    [Theory]
    [InlineData(3, true)]
    [InlineData(4, false)]
    public void Vulpine_harvester_reaches_the_total_power(int value, bool back)
    {
        var game = Start();
        var fox = Put(game, Cards.Named("Vulpine Harvester"), P0);
        var other = Put(game, Creature("Other", 3 - Power(game, fox), 3, "Phyrexian"), P0);
        var relic = Put(game, Cards.Vanilla("Relic", $"{{{value}}}", 1, 1) with { Types = ["Artifact"] }, P0, Zone.Graveyard);
        Attack(game, fox, other);
        Assert.Equal(back ? Zone.Battlefield : Zone.Graveyard, game.State.Object(relic).Zone);
    }

    [Theory]
    [InlineData(7, false)]
    [InlineData(8, true)]
    public void The_idol_wakes_at_eight(int counters, bool awake)
    {
        var game = Start();
        var idol = Put(game, Cards.Named("Idol of False Gods"), P0);
        game.Emit(new CountersChanged(idol, "+1/+1", counters));
        var now = Now(game, idol);
        Assert.Equal((awake, awake, true), (now.IsCreature, now.HasKeyword("Annihilator"), now.Types.Contains("Artifact")));
        if (awake)
            Assert.Equal(8, now.Power);
    }

    static void IsCyberman(Game game, ObjectId id, string subtype = "Cyberman", bool artifact = true)
    {
        var now = Now(game, id);
        Assert.True(game.State.Object(id).FaceDown);
        Assert.Equal((2, 2, true, artifact), (now.Power, now.Toughness, now.IsCreature, now.Types.Contains("Artifact")));
        Assert.Contains(subtype, now.Subtypes);
    }

    [Fact]
    public void Missy_brings_back_cybermen()
    {
        var game = Start();
        Put(game, Cards.Named("Missy"), P0);
        var giant = Put(game, Creature("Giant", 5, 5), P1);
        game.Destroy(giant);
        Settle(game);
        Assert.Equal((Zone.Battlefield, P0, true), (game.State.Object(giant).Zone, game.State.Object(giant).Controller, game.State.Object(giant).Tapped));
        IsCyberman(game, giant);
        game.TurnUp(giant, pay: false);
        Assert.Equal((5, false), (Power(game, giant), Now(game, giant).Types.Contains("Artifact")));
        // One that died as an artifact creature stays dead.
        game.Emit(new TurnedFace(giant, true));
        game.Destroy(giant);
        Settle(game);
        Assert.Equal(Zone.Graveyard, game.State.Object(giant).Zone);
    }

    [Fact]
    public void Cybership_takes_the_top_two()
    {
        var game = Start();
        var ship = Put(game, Cards.Named("Cybership"), P0);
        var top = game.P1().Library.Take(2).ToList();
        Hit(game, ship, P1, 3);
        foreach (var id in top)
        {
            Assert.Equal(P0, game.State.Object(id).Controller);
            IsCyberman(game, id);
        }
    }

    [Fact]
    public void Cyber_conversion_turns_one_down()
    {
        var game = Start();
        var giant = Put(game, Creature("Giant", 5, 5), P1);
        Spell(game, "Cyber Conversion", (Color.Blue, 2));
        IsCyberman(game, giant);
    }

    [Fact]
    public void Illithid_harvester_takes_the_tapped()
    {
        var game = Start(new Eager());
        var tapped = Put(game, Creature("Giant", 5, 5), P1);
        var other = Put(game, Creature("Ready", 4, 4), P1);
        game.Emit(new Tapped(tapped));
        var harvester = Cards.Named("Illithid Harvester // Plant Tadpoles");
        Put(game, harvester, P0);
        Settle(game);
        IsCyberman(game, tapped, "Horror", artifact: false);
        Assert.False(game.State.Object(other).FaceDown);
    }

    [Fact]
    public void Yedora_plants_forests()
    {
        var game = Start();
        Put(game, Cards.Named("Yedora, Grave Gardener"), P0);
        var giant = Put(game, Creature("Giant", 5, 5), P0);
        game.Destroy(giant);
        Settle(game);
        var now = Now(game, giant);
        Assert.Equal((Zone.Battlefield, true, false), (game.State.Object(giant).Zone, now.Types.Contains("Land"), now.IsCreature));
        Assert.Contains("Forest", now.Subtypes);
        game.Emit(new PriorityGiven(P0));
        Assert.True(ManaPayment.CanPay(game.State, P0, ManaCost.Parse("{G}")));
    }

    [Fact]
    public void Regal_slivers_crown_then_grow()
    {
        var game = Start();
        var regal = Enter(game, "Regal Sliver");
        Assert.Equal(P0, game.State.Monarch);
        var before = Power(game, regal);
        Put(game, Creature("Second", 1, 1, "Sliver"), P0);
        Settle(game);
        Assert.Equal(before + 1, Power(game, regal));
    }

    [Fact]
    public void Rise_and_shine_makes_a_creature()
    {
        var game = Start();
        var axe = Put(game, Cards.Named("Bonesplitter"), P0);
        Spell(game, "Rise and Shine", (Color.Blue, 2));
        Assert.Equal((true, 4), (Now(game, axe).IsCreature, Power(game, axe)));
    }

    [Fact]
    public void Rise_and_shine_overloaded_takes_them_all()
    {
        var game = Start();
        var axes = Enumerable.Range(0, 2).Select(_ => Put(game, Cards.Named("Bonesplitter"), P0)).ToList();
        var shine = Put(game, Cards.Named("Rise and Shine"), P0, Zone.Hand);
        Mana(game, (Color.Blue, 6));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == shine && x.Alternative == -15), P0);
        Settle(game);
        Assert.Equal([4, 4], axes.Select(x => Now(game, x).IsCreature ? Power(game, x) : 0));
    }

    [Fact]
    public void Missys_choice_is_damage_or_a_card()
    {
        var game = Start(null, new Eager(option: 0));
        Put(game, Cards.Named("Missy"), P0);
        Put(game, Bear with { Types = ["Artifact", "Creature"] }, P0);
        var artifacts = game.BattlefieldOf(0).Count(x => Now(game, x.Id) is { IsCreature: true } now && now.Types.Contains("Artifact"));
        var hand = game.P0().Hand.Count;
        Begin(game, Step.End);
        Assert.Equal((20 - artifacts, hand), (game.P1().Life, game.P0().Hand.Count));
    }

    [Fact]
    public void The_cyber_controller_converts_the_milled()
    {
        var game = Start();
        var giant = OnLibrary(game, "Hill Giant", P1);
        var axe = OnLibrary(game, "Bonesplitter", P1);
        var bear = OnLibrary(game, "Grizzly Bears", P1);
        var boss = Put(game, Cards.Named("The Cyber-Controller"), P0, Zone.Hand);
        Mana(game, (Color.Blue, 5), (Color.Black, 5));
        Cast(game, boss);
        Assert.Equal((Zone.Graveyard, P0, P0), (game.State.Object(axe).Zone, game.State.Object(giant).Controller, game.State.Object(bear).Controller));
        foreach (var id in new[] { giant, bear })
        {
            var now = Now(game, id);
            Assert.True(game.State.Object(id).FaceDown);
            Assert.Contains("Cyberman", now.Subtypes);
            Assert.Equal((3, 3), (now.Power, now.Toughness));
        }
        // Turned face up, one is itself again and the other still a Cyberman.
        game.TurnUp(giant, pay: false);
        Assert.DoesNotContain("Cyberman", Now(game, giant).Subtypes);
        Assert.Contains("Cyberman", Now(game, bear).Subtypes);
    }

    [Fact]
    public void Ashcloud_phoenix_returns_face_down()
    {
        var game = Start();
        var phoenix = Put(game, Cards.Named("Ashcloud Phoenix"), P0);
        game.Destroy(phoenix);
        Settle(game);
        Assert.Equal((Zone.Battlefield, true, 2), (game.State.Object(phoenix).Zone, game.State.Object(phoenix).FaceDown, Power(game, phoenix)));
        // A face-down one is a 2/2 with no abilities, so it stays dead.
        game.Destroy(phoenix);
        Settle(game);
        Assert.Equal(Zone.Graveyard, game.State.Object(phoenix).Zone);
    }

    [Fact]
    public void Wand_of_the_worldsoul_gives_the_next_spell_convoke()
    {
        var game = Start(new Eager(face: true));
        EmptyHand(game, P0);
        var wand = Put(game, Cards.Named("Wand of the Worldsoul"), P0);
        game.Emit(new Untapped(wand));
        for (var n = 0; n < 4; n++)
            Put(game, Cards.Vanilla($"Red {n}", "{R}", 1, 1, "Bear"), P0);
        var bolts = Enumerable.Range(0, 2).Select(_ => Put(game, Bolt, P0, Zone.Hand)).ToList();
        bool Castable(ObjectId id)
        {
            game.Emit(new PriorityGiven(P0));
            return game.LegalActions(P0).Any(x => x is CastSpell cast && cast.Card == id);
        }
        Assert.False(Castable(bolts[0]));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == wand).MaxBy(x => x.Index), P0);
        Settle(game);
        Assert.True(Castable(bolts[0]));
        Cast(game, bolts[0]);
        Assert.Equal(17, game.P1().Life);
        Assert.False(Castable(bolts[1]));
    }

    [Fact]
    public void Saheeli_gives_the_next_spell_affinity()
    {
        var game = Start();
        var saheeli = Put(game, Cards.Named("Saheeli, the Gifted"), P0);
        for (var n = 0; n < 3; n++)
            Put(game, Cards.Named("Bonesplitter"), P0);
        var big = Put(game, Cards.Vanilla("Big", "{8}", 8, 8), P0, Zone.Hand);
        Assert.Equal(8, Cost(game, big));
        game.Emit(new CountersChanged(saheeli, "loyalty", 3));
        game.Emit(new PriorityGiven(P0));
        // The second +1: "the next spell you cast this turn has affinity for artifacts".
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == saheeli).OrderBy(x => x.Index).ElementAt(1), P0);
        Settle(game);
        var artifacts = game.BattlefieldOf(0).Count(x => Now(game, x.Id).Types.Contains("Artifact"));
        Assert.Equal(8 - artifacts, Cost(game, big));
    }

    [Fact]
    public void Angrath_deals_their_total_power()
    {
        var game = Start();
        var angrath = Put(game, Cards.Named("Angrath, Minotaur Pirate"), P0);
        Put(game, Creature("Three", 3, 3), P1);
        Put(game, Creature("Four", 4, 4), P1);
        game.Emit(new CountersChanged(angrath, "loyalty", 11));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == angrath).MaxBy(x => x.Index), P0);
        Settle(game);
        Assert.Empty(game.BattlefieldOf(1));
        Assert.Equal(13, game.P1().Life);
    }
}
