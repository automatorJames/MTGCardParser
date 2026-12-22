using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Cards that counted as playable and were wrong, found by the third blind reading of records (tools/validate/readback.py): whom "that
/// player" and "that creature" mean, how far an X reaches, what a quoted ability's "you" is and which sentence an "instead" belongs to.
/// </summary>
public sealed class ValidatorThirdReadTests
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

    /// <summary>Eager, but names the card given where a name is asked for.</summary>
    sealed class Namer(string name) : IDecisionMaker
    {
        readonly Eager _else = new();

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseOne one && one.Options.IndexOf(name) is var at and >= 0 ? DecisionResponse.Choose(at) : _else.Decide(state, decision);
    }

    /// <summary>Blocks with everything it can.</summary>
    sealed class Blocker : IDecisionMaker
    {
        readonly PassiveAgent _rest = new();

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseBlockers { LegalBlocks.Count: > 0 } blocks ? new DecisionResponse { Blocks = blocks.LegalBlocks.GroupBy(x => x.Blocker).Select(x => x.First()).ToImmutableList() } : _rest.Decide(state, decision);
    }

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

    static void Mana(Game game, params (Color Color, int Count)[] mana)
    {
        foreach (var (color, count) in mana)
            game.Emit(new ManaAdded(P0, color, count));
    }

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

    static void Attack(Game game, params ObjectId[] attackers)
    {
        var player = game.State.Object(attackers[0]).Controller;
        var other = player == P0 ? P1 : P0;
        foreach (var attacker in attackers)
            game.Emit(new Tapped(attacker));
        game.Emit(new AttackersDeclared(player, [.. attackers], attackers.ToImmutableDictionary(x => x, _ => TargetRef.Of(other))));
        Settle(game);
    }

    static void Cast(Game game, ObjectId card, PlayerId? by = null)
    {
        var player = by ?? P0;
        game.Emit(new PriorityGiven(player));
        game.Take(game.LegalActions(player).OfType<CastSpell>().First(x => x.Card == card), player);
        Settle(game);
    }

    static void Turn(Game game, ObjectId planeswalker, string change)
    {
        game.Emit(new CountersChanged(planeswalker, "loyalty", 9));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == planeswalker && x.Text.Contains(change)), P0);
        Settle(game);
    }

    static void EmptyHand(Game game, PlayerId of)
    {
        foreach (var held in game.State.Player(of).Hand.ToList())
            game.Emit(new ZoneMoved(held, Zone.Hand, Zone.Library, of));
    }

    static void OnTop(Game game, PlayerId player, params ObjectId[] cards) =>
        game.Emit(new LibraryShuffled(player, game.State.Player(player).Library.RemoveRange(cards).InsertRange(0, cards)));

    static Characteristics Traits(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id));

    static bool Is(Game game, ObjectId id, string type) => Traits(game, id) is var traits && (traits.Types.Contains(type) || traits.Subtypes.Contains(type));

    static CardDefinition Rock(string name, int value, params string[] types) => Cards.Vanilla(name, $"{{{value}}}", 1, 1) with { Types = [.. types], Subtypes = [] };

    static List<GameObject> Tokens(Game game, int player) => game.BattlefieldOf(player).Where(x => x.IsToken).ToList();

    const System.Reflection.BindingFlags Hidden = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static;

    static bool CanBlock(Game game, ObjectId attacker, ObjectId by)
    {
        var (a, b) = (game.State.Object(attacker), game.State.Object(by));
        var (theirs, its) = (Characteristics.Of(game.State, a), Characteristics.Of(game.State, b));
        return (bool)typeof(Game).GetMethod("CanBlock", Hidden).Invoke(null, [its, theirs, b, a])
            && (bool)typeof(Game).GetMethod("RulesAllowBlock", Hidden).Invoke(game, [its, b, theirs, a]);
    }

    static CardDefinition Creature(string name, int power, int toughness, params string[] types) => Cards.Vanilla(name, "{1}{R}", power, toughness, types.Length == 0 ? ["Bear"] : types);

    static CardDefinition Costing(string name, string cost) => Cards.Vanilla(name, cost, 1, 1);

    static int Counters(Game game, ObjectId id, string kind = "+1/+1") => game.State.Object(id)?.CountersOf(kind) ?? 0;

    static int Life(Game game, PlayerId player) => game.State.Player(player).Life;

    static int Hand(Game game, PlayerId player) => game.State.Player(player).Hand.Count;

    static Zone In(Game game, ObjectId id) => game.State.Object(id).Zone;

    static bool Has(Game game, ObjectId id, string keyword) => Traits(game, id).HasKeyword(keyword);

    static void Rich(Game game)
    {
        foreach (var color in new[] { Color.White, Color.Blue, Color.Black, Color.Red, Color.Green })
            Mana(game, (color, 5));
    }

    /// <summary>Casts the card with mana to spare.</summary>
    static ObjectId Play(Game game, CardDefinition card)
    {
        var id = Put(game, card, P0, Zone.Hand);
        Rich(game);
        Cast(game, id);
        return id;
    }

    static ObjectId Play(Game game, string name) => Play(game, Cards.Named(name));

    /// <summary>The library's top cards, first on top.</summary>
    static void Fill(Game game, PlayerId of, CardDefinition card, int count) => OnTop(game, of, [.. Enumerable.Range(0, count).Select(_ => Put(game, card, of, Zone.Library))]);

    static void Chapter(Game game, ObjectId saga, int chapter)
    {
        game.Emit(new CountersChanged(saga, "lore", chapter - Counters(game, saga, "lore")));
        Settle(game);
    }

    static void Die(Game game, ObjectId id)
    {
        game.DealDamage(null, TargetRef.Of(id), 30, false);
        Settle(game);
    }

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    /// <summary>A creature and an artifact on each side.</summary>
    static (ObjectId Mine, ObjectId Theirs, ObjectId MyRock, ObjectId TheirRock) Board(Game game) =>
        (Put(game, Creature("Mine", 2, 9), P0), Put(game, Creature("Theirs", 2, 9), P1), Put(game, Rock("My Rock", 3, "Artifact"), P0), Put(game, Rock("Their Rock", 3, "Artifact"), P1));

    // ---- "For each opponent, … target … that player controls" ----

    [Theory]
    [InlineData("Bronzebeak Foragers", Zone.Exile)]
    [InlineData("Grasp of Fate", Zone.Exile)]
    [InlineData("Haytham Kenway", Zone.Exile)]
    [InlineData("Luminate Primordial", Zone.Exile)]
    [InlineData("Lich's Relic", null)]
    [InlineData("Enigma Thief", Zone.Hand)]
    [InlineData("Riptide Gearhulk", Zone.Library)]
    [InlineData("Celebrate the Mountain-king", null)]
    public void ForEachOpponentTakesWhatTheOpponentControls(string name, Zone? goes)
    {
        foreach (var alone in new[] { false, true })
        {
            var game = Start();
            var theirs = Put(game, Creature("Theirs", 2, 9), P1);
            var mine = alone ? default : Put(game, Creature("Mine", 2, 9), P0);

            var played = Play(game, name);

            Assert.NotEqual(Zone.Battlefield, In(game, theirs));
            if (goes is { } zone)
                Assert.Equal(zone, In(game, theirs));
            // Nothing of its controller's is aimed at, not even with nothing else there.
            Assert.Equal(Zone.Battlefield, In(game, played));
            if (!alone)
                Assert.Equal(Zone.Battlefield, In(game, mine));
        }
    }

    [Fact]
    public void ForEachOpponentWithOtherVerbs()
    {
        var game = Start();
        var (mine, theirs, _, theirRock) = Board(game);
        Play(game, "Sylvan Primordial");
        Assert.NotEqual(Zone.Battlefield, In(game, theirRock));

        game = Start();
        (mine, theirs, _, _) = Board(game);
        Play(game, "Hapatra, the Desert Frost");
        Assert.True(game.State.Object(theirs).Tapped);
        Assert.Equal((1, 0), (Counters(game, theirs, "stun"), Counters(game, mine, "stun")));

        game = Start();
        (mine, theirs, _, _) = Board(game);
        Put(game, Costing("Dead", "{4}"), P0, Zone.Graveyard);
        Play(game, "Hapatra, the Desert Fang");
        Assert.Equal(4, Counters(game, theirs, "-1/-1"));
        Assert.Equal(0, Counters(game, mine, "-1/-1"));

        game = Start();
        (mine, theirs, _, _) = Board(game);
        Play(game, "Tri-Sentinel, Act of Vengeance");
        Assert.Equal((3, 0), (Damage(game, theirs), Damage(game, mine)));

        game = Start();
        (_, _, var myRock, theirRock) = Board(game);
        Play(game, "King Solomon's Frogs");
        Assert.NotEqual(Zone.Battlefield, In(game, theirRock));
        Assert.Equal(Zone.Battlefield, In(game, myRock));
    }

    [Fact]
    public void ForEachOpponentAtOtherTimes()
    {
        var game = Start();
        var (mine, theirs, _, _) = Board(game);
        Attack(game, Put(game, Cards.Named("Hammers of Moradin"), P0));
        Assert.Equal((true, false), (game.State.Object(theirs).Tapped, game.State.Object(mine).Tapped));

        game = Start();
        (mine, theirs, _, _) = Board(game);
        game.Emit(new CountersChanged(theirs, "rejection", 1));
        game.Emit(new CountersChanged(mine, "rejection", 1));
        Put(game, Cards.Named("Tolarian Contempt"), P0);
        To(game, Step.End, P0);
        Assert.NotEqual(Zone.Battlefield, In(game, theirs));
        Assert.Equal(Zone.Battlefield, In(game, mine));

        game = Start();
        (mine, theirs, _, _) = Board(game);
        Die(game, Put(game, Cards.Named("The Balrog of Moria"), P0));
        Assert.Equal((Zone.Exile, Zone.Battlefield), (In(game, theirs), In(game, mine)));

        // "When you do, gain control of target creature that player controls …": in the "when you do".
        game = Start();
        (mine, theirs, _, _) = Board(game);
        Play(game, "Nihiloor");
        Assert.Equal((P0, P0), (game.State.Object(theirs).Controller, game.State.Object(mine).Controller));
    }

    [Theory]
    [InlineData("Frenzied Gorespawn")]
    [InlineData("Sontaran General")]
    public void ForEachOpponentGoadsTheirCreature(string name)
    {
        var game = Start();
        var (mine, theirs, _, _) = Board(game);
        var from = game.Log.Count;
        if (name == "Frenzied Gorespawn")
            Play(game, name);
        else
            Attack(game, Put(game, Cards.Named(name), P0), Put(game, Creature("Second", 2, 2), P0), Put(game, Creature("Third", 2, 2), P0));
        var touched = game.Log.Skip(from).OfType<TemporaryEffectAdded>().Select(x => x.Effect.Target).ToList();
        Assert.Contains(theirs, touched);
        Assert.DoesNotContain(mine, touched);
    }

    [Theory]
    [InlineData("Molten Primordial")]
    [InlineData("Hideous Taskmaster")]
    [InlineData("Mass Mutiny")]
    public void WhatIsTakenFromEachOpponentGainsHaste(string name)
    {
        var game = Start();
        var (_, theirs, _, _) = Board(game);
        game.Emit(new Tapped(theirs));
        Play(game, name);
        Assert.Equal((P0, false, true), (game.State.Object(theirs).Controller, game.State.Object(theirs).Tapped, Has(game, theirs, "Haste")));
        Assert.Equal(name == "Hideous Taskmaster", Has(game, theirs, "Trample"));
    }

    [Fact]
    public void WhatWasRightForEachOpponentAndEachPlayerStillIs()
    {
        // "For each player, put a +1/+1 counter on up to one target creature that player controls" (Nils): one of each.
        var game = Start();
        var (mine, theirs, _, _) = Board(game);
        Put(game, Cards.Named("Nils, Discipline Enforcer"), P0);
        To(game, Step.End, P0);
        Assert.Equal((1, 1), (Counters(game, mine), Counters(game, theirs)));

        game = Start();
        var (myLand, theirLand) = (Put(game, Cards.Basic("Forest"), P0), Put(game, Cards.Basic("Plains"), P1));
        Play(game, "Turf War");
        Assert.Equal((1, 1), (Counters(game, myLand, "contested"), Counters(game, theirLand, "contested")));

        game = Start();
        (mine, theirs, _, _) = Board(game);
        Chapter(game, Put(game, Cards.Named("Age of Ultron"), P0), 1);
        Assert.NotEqual(Zone.Battlefield, In(game, theirs));
        Assert.Equal(Zone.Battlefield, In(game, mine));

        game = Start();
        (_, theirs, _, _) = Board(game);
        Chapter(game, Put(game, Cards.Named("In the Darkness Bind Them"), P0), 4);
        Assert.Equal((P0, true), (game.State.Object(theirs).Controller, Has(game, theirs, "Haste")));
    }

    // ---- "Those creatures don't untap" ----

    [Fact]
    public void WhatWasTappedStaysTappedThroughItsNextUntapStep()
    {
        var game = Start(second: new PassiveAgent());
        var theirs = Put(game, Creature("Theirs", 2, 9), P1);
        Play(game, "Juvenile Mist Dragon");
        Assert.True(game.State.Object(theirs).Tapped);
        game.PlayTurn(P1);
        Assert.True(game.State.Object(theirs).Tapped);
        game.PlayTurn(P0);
        game.PlayTurn(P1);
        Assert.False(game.State.Object(theirs).Tapped);

        // (Dragon Turtle, itself too, and Kiora Bests the Sea God.)
        game = Start(new PassiveAgent(), new PassiveAgent());
        theirs = Put(game, Creature("Theirs", 2, 9), P1);
        Settle(game);
        var saga = Put(game, Cards.Named("Kiora Bests the Sea God"), P0);
        Chapter(game, saga, 2);
        Assert.True(game.State.Object(theirs).Tapped);
        game.PlayTurn(P1);
        Assert.True(game.State.Object(theirs).Tapped);

        game = Start(second: new PassiveAgent());
        theirs = Put(game, Creature("Theirs", 2, 9), P1);
        var turtle = Play(game, "Dragon Turtle");
        Assert.True(game.State.Object(theirs).Tapped && game.State.Object(turtle).Tapped);
        game.PlayTurn(P1);
        game.PlayTurn(P0);
        Assert.True(game.State.Object(theirs).Tapped && game.State.Object(turtle).Tapped);
    }

    // ---- an X that later sentences use ----

    [Fact]
    public void TheCardsLookedAtMayCostAsMuchAsX()
    {
        foreach (var (cost, comes) in new[] { (3, true), (7, true), (8, false) })
        {
            var game = Start();
            EmptyHand(game, P0);
            Fill(game, P0, Costing("On Top", $"{{{cost}}}"), 9);
            Attack(game, Put(game, Cards.Named("Emergent Woodwurm"), P0));
            Assert.Equal(comes, game.BattlefieldOf(0).Any(x => x.Card.Name == "On Top"));
        }

        foreach (var (cost, comes) in new[] { ("{1}{G}", true), ("{4}{G}", false) })
        {
            var game = Start();
            for (var i = 0; i < 4; i++)
                Put(game, Creature("Dead", 1, 1), P0, Zone.Graveyard);
            Fill(game, P0, Costing("On Top", cost), 8);
            Play(game, "Hatchery Spider");
            Assert.Equal(comes, game.BattlefieldOf(0).Any(x => x.Card.Name == "On Top"));
        }

        var flamesage = Start(new Eager(face: true));
        Fill(flamesage, P0, Cards.Named("Lightning Bolt"), 8);
        Attack(flamesage, Put(flamesage, Cards.Named("Keldon Flamesage"), P0));
        Assert.Equal(17, Life(flamesage, P1));

        var invocation = Start(new Eager(face: true));
        Fill(invocation, P0, Cards.Named("Lightning Bolt"), 8);
        Put(invocation, Cards.Named("Sunbird's Invocation"), P0);
        Play(invocation, Costing("Four", "{4}"));
        Assert.Equal(17, Life(invocation, P1));
    }

    [Fact]
    public void WhatWasPaidIsWhatIsGained()
    {
        var game = Start();
        var mask = Put(game, Cards.Named("Mask of Griselbrand"), P0);
        var bearer = Put(game, Creature("Bearer", 3, 3), P0);
        game.Emit(new Attached(mask, bearer));
        Die(game, bearer);
        // (It has lifelink, but dealt no damage.)
        Assert.Equal((17, 3), (Life(game, P0), Hand(game, P0)));

        game = Start();
        Put(game, Cards.Named("G'raha Tia, Scion Reborn"), P0);
        Play(game, Rock("Three", 3, "Artifact"));
        var hero = Assert.Single(Tokens(game, 0));
        Assert.Equal((17, 3, 4), (Life(game, P0), Counters(game, hero.Id), Power(game, hero.Id)));

        // Behind an "if" asked again as it resolves.
        game = Start();
        Put(game, Cards.Named("Tivash, Gloom Summoner"), P0);
        game.ChangeLife(P0, 3, "gain");
        To(game, Step.End, P0);
        Assert.Equal((20, 3), (Life(game, P0), Power(game, Assert.Single(Tokens(game, 0)).Id)));

        game = Start();
        var bebop = Put(game, Cards.Named("Bebop, Skull & Crossbones"), P0);
        game.Emit(new CountersChanged(bebop, "+1/+1", 2));
        game.DealDamage(bebop, TargetRef.Of(P1), 1, true);
        Settle(game);
        Assert.Equal((18, 2), (Life(game, P0), Hand(game, P0)));
    }

    [Fact]
    public void TheNextSentenceKnowsTheSameX()
    {
        foreach (var (spent, drawn) in new[] { (5, 1), (3, 0) })
        {
            var game = Start();
            Put(game, Cards.Named("Shantotto, Tactician Magician"), P0);
            Play(game, Rock("Rock", spent, "Artifact"));
            Assert.Equal(drawn, Hand(game, P0));
        }

        foreach (var (sacrificed, lifelink) in new[] { (3, true), (2, false) })
        {
            var game = Start();
            Put(game, Cards.Named("Obsessive Pursuit"), P0);
            var attacker = Put(game, Creature("Attacker", 2, 2), P0);
            for (var i = 0; i < sacrificed; i++)
                game.Sacrifice(P0, Put(game, Rock("Rock", 1, "Artifact"), P0));
            Settle(game);
            Attack(game, attacker);
            Assert.Equal((sacrificed, lifelink), (Counters(game, attacker), Has(game, attacker, "Lifelink")));
        }

        var torment = Start();
        Chapter(torment, Put(torment, Cards.Named("Chainer's Torment"), P0), 3);
        // Half of 20 or, after the first chapters' life, of what was left: as much as the token's power.
        var horror = Assert.Single(Tokens(torment, 0));
        Assert.Equal(Power(torment, horror.Id), torment.Log.OfType<DamageDealt>().Last().Amount);
        Assert.Equal(TargetRef.Of(P0), torment.Log.OfType<DamageDealt>().Last().Target);

        var bridge = Start();
        var tezzeret = Put(bridge, Cards.Named("Tezzeret, Master of the Bridge"), P0);
        Put(bridge, Rock("Rock", 1, "Artifact"), P0);
        Put(bridge, Rock("Rock", 1, "Artifact"), P0);
        Turn(bridge, tezzeret, "+2");
        Assert.Equal((22, 18), (Life(bridge, P0), Life(bridge, P1)));

        var balin = Start();
        balin.Emit(new DesignationGained(P0, "EnduringStory"));
        for (var i = 0; i < 3; i++)
            Put(balin, Creature("Held", 1, 1), P0, Zone.Hand);
        Put(balin, Cards.Named("Balin, Loremaster"), P0);
        Settle(balin);
        Assert.Equal((3, 17), (Hand(balin, P0), Life(balin, P1)));

        // (One sentence that never needed it.)
        var together = Start(new Eager(face: true));
        var one = Put(together, Cards.Named("Together as One"), P0, Zone.Hand);
        foreach (var color in new[] { Color.White, Color.Blue, Color.Black, Color.Red, Color.Green, Color.Red })
            Mana(together, (color, 1));
        Cast(together, one);
        Assert.Equal((25, 5, 15), (Life(together, P0), Hand(together, P1), Life(together, P1)));
    }

    // ---- "deals damage to that creature" ----

    [Fact]
    public void DamageToThatCreatureHitsTheOneChosen()
    {
        var game = Start();
        var (wolf, werewolf, theirs) = (Put(game, Creature("Wolf", 3, 9, "Wolf"), P0), Put(game, Creature("Werewolf", 2, 9, "Werewolf"), P0), Put(game, Creature("Theirs", 1, 9), P1));
        Play(game, "Moonlight Hunt");
        Assert.Equal((0, 0, 5), (Damage(game, wolf), Damage(game, werewolf), Damage(game, theirs)));

        game = Start();
        (var mine, theirs, _, _) = Board(game);
        Play(game, "Case of the Gateway Express");
        Assert.Equal((0, 1), (Damage(game, mine), Damage(game, theirs)));

        game = Start(new Eager(option: 1));
        (mine, theirs, _, _) = Board(game);
        Play(game, "Kamahl's Will");
        Assert.Equal((0, 2), (Damage(game, mine), Damage(game, theirs)));

        game = Start();
        mine = Put(game, Creature("Mine", 3, 9), P0);
        theirs = Put(game, Creature("Theirs", 1, 9), P1);
        Play(game, "Flourishing Grapple");
        Assert.Equal((0, 3), (Damage(game, mine), Damage(game, theirs)));

        game = Start();
        mine = Put(game, Creature("Mine", 3, 9), P0);
        theirs = Put(game, Creature("Theirs", 1, 9), P1);
        game.Emit(new CountersChanged(mine, "+1/+1", 1));
        Play(game, "Nissa's Judgment");
        Assert.Equal(0, Damage(game, mine));
        Assert.True(Damage(game, theirs) >= 4);

        // "Deals damage equal to its power to itself" still does.
        game = Start();
        theirs = Put(game, Creature("Theirs", 3, 9), P1);
        Play(game, "Wisecrack");
        Assert.Equal(3, Damage(game, theirs));
    }

    // ---- quoted abilities ----

    [Fact]
    public void AnAbilityItHasForAWhileIsForItsController()
    {
        var game = Start();
        for (var i = 0; i < 7; i++)
            Put(game, Creature("Dead", 1, 1), P0, Zone.Graveyard);
        Play(game, "Cephalid Sage");
        Assert.Equal((1, 9), (Hand(game, P0), game.State.Player(P0).Graveyard.Count));

        foreach (var (name, helped) in new[] { ("Expedition Diviner", true), ("Expedition Diviner", false), ("Oculus Whelp", true), ("Oculus Whelp", false) })
        {
            game = Start();
            if (helped)
            {
                Put(game, Creature("Wizard", 1, 1, "Wizard"), P0);
                game.Transform(Put(game, Cards.Named("Delver of Secrets // Insectile Aberration"), P0));
            }
            var card = Put(game, Cards.Named(name), P0);
            Settle(game);
            Die(game, card);
            Assert.Equal(helped ? 1 : 0, Hand(game, P0));
        }
    }

    [Fact]
    public void AnAbilityGainedForGoodIsForItsController()
    {
        var game = Start();
        for (var i = 0; i < 4; i++)
            Put(game, Cards.Named("Snow-Covered Forest"), P0);
        var spirit = Put(game, Cards.Named("Ascendant Spirit") with { Subtypes = ["Angel"] }, P0);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Last(x => x.Source == spirit), P0);
        Settle(game);
        Assert.Equal(2, Counters(game, spirit));
        game.DealDamage(spirit, TargetRef.Of(P1), 3, true);
        Settle(game);
        Assert.Equal(1, Hand(game, P0));
    }

    [Fact]
    public void ALimitGivenUntilEndOfTurnIsARule()
    {
        var game = Start();
        var mine = Put(game, Cards.Vanilla("Green", "{1}{G}", 2, 2, "Bear"), P0);
        var (red, other, white) = (Put(game, Creature("Red", 2, 2), P1), Put(game, Creature("Red Too", 2, 2), P1), Put(game, Cards.Vanilla("White", "{1}{W}", 2, 2, "Bear"), P1));
        Play(game, "Incite Hysteria");
        Assert.Equal((false, false, true), (CanBlock(game, mine, red), CanBlock(game, mine, other), CanBlock(game, mine, white)));

        foreach (var cast in new[] { true, false })
        {
            game = Start(second: new Blocker());
            mine = Put(game, Creature("Mine", 2, 9), P0);
            var blockers = new[] { Put(game, Creature("First", 1, 9), P1), Put(game, Creature("Second", 1, 9), P1) };
            if (cast)
                Play(game, "Full Steam Ahead");
            var from = game.Log.Count;
            game.PlayTurn(P0);
            Assert.Equal(cast ? 1 : 2, game.Log.Skip(from).OfType<DamageDealt>().Count(x => blockers.Contains(x.Source ?? default)));
        }

        // A token's own "this token can't block" is as it was.
        game = Start();
        var attacker = Put(game, Creature("Attacker", 2, 2), P1);
        Play(game, "Satyr's Cunning");
        Assert.False(CanBlock(game, attacker, Assert.Single(Tokens(game, 0)).Id));
    }

    // ---- "instead" ----

    [Theory]
    [InlineData("Bear", 1)]
    [InlineData("Wizard", 2)]
    public void InsteadInAGivenAbility(string type, int dealt)
    {
        var game = Start(new Eager(face: true));
        var wand = Put(game, Cards.Named("Sorcerer's Wand"), P0);
        var bearer = Put(game, Creature("Bearer", 2, 2, type), P0);
        game.Emit(new Attached(wand, bearer));
        Activate(game, bearer);
        Assert.Equal(20 - dealt, Life(game, P1));
    }

    [Theory]
    [InlineData("Bear", 3)]
    [InlineData("Giant", 6)]
    public void InsteadAfterWhenYouDo(string type, int dealt)
    {
        var game = Start(new Eager(face: true));
        Put(game, Creature("Thrown", 3, 9, type), P0);
        Attack(game, Put(game, Cards.Named("Surtland Flinger"), P0));
        Assert.Equal(20 - dealt, Life(game, P1));
    }

    [Theory]
    [InlineData("Forest", 1)]
    [InlineData("Mountain", 2)]
    public void InsteadAsBefore(string land, int dealt)
    {
        var game = Start(new Eager(face: true));
        Put(game, Cards.Named("Akoum Hellkite"), P0);
        Put(game, Cards.Basic(land), P0);
        Settle(game);
        Assert.Equal(20 - dealt, Life(game, P1));
    }

    // ---- the attacked player ----

    [Fact]
    public void TheAttackedPlayerExilesTheirHandAndDraws()
    {
        var game = Start();
        var held = Put(game, Costing("Held", "{U}{U}"), P1, Zone.Hand);
        var own = Put(game, Costing("Own", "{4}"), P0, Zone.Hand);
        var brain = Put(game, Cards.Named("Elder Brain"), P0);
        Attack(game, brain);
        Assert.Equal((Zone.Exile, Zone.Hand, 1, 1), (In(game, held), In(game, own), Hand(game, P1), Hand(game, P0)));

        // For as long as they remain exiled, without the Brain and with mana of any color.
        Die(game, brain);
        game.Emit(new StepBegan(Step.Main2, P0));
        Mana(game, (Color.Green, 2));
        Cast(game, held);
        Assert.Equal((Zone.Battlefield, P0), (In(game, held), game.State.Object(held).Controller));
    }

    [Fact]
    public void ManaOfAnyColorForWhatWasExiled()
    {
        var game = Start();
        Put(game, Cards.Named("Brainstealer Dragon"), P0);
        var card = Put(game, Costing("Theirs", "{B}{B}"), P1, Zone.Library);
        OnTop(game, P1, card);
        To(game, Step.End, P0);
        Assert.Equal(Zone.Exile, In(game, card));
        To(game, Step.Main1, P0);
        Mana(game, (Color.Green, 2));
        Cast(game, card);
        Assert.Equal((Zone.Battlefield, P0), (In(game, card), game.State.Object(card).Controller));
    }

    [Theory]
    [InlineData("Gornog, the Red Reaper")]
    [InlineData("Whirlwind, Killer Cyclone")]
    public void TheAttackedPlayersCreatureCantBlock(string name)
    {
        var game = Start();
        var mine = Put(game, Creature("Mine", 2, 9, "Warrior"), P0);
        var theirs = Put(game, Creature("Theirs", 2, 9), P1);
        Put(game, Cards.Named(name), P0);
        Assert.True(CanBlock(game, mine, theirs));
        Attack(game, mine);
        Assert.False(CanBlock(game, mine, theirs));
    }

    // ---- sentences that go on about the step before ----

    [Fact]
    public void WhatTurnsUpEntersAttacking()
    {
        var game = Start();
        Put(game, Cards.Named("Fireflux Squad"), P0);
        var other = Put(game, Creature("Other", 2, 2), P0);
        // (Under a card for the turn.)
        var found = Put(game, Creature("Found", 5, 5), P0, Zone.Library);
        OnTop(game, P0, Put(game, Cards.Basic("Forest"), P0, Zone.Library), found);
        game.PlayTurn(P0);
        Assert.Equal((Zone.Exile, Zone.Battlefield), (In(game, other), In(game, found)));
        // Four from the Squad and five from what it found.
        Assert.Equal(11, Life(game, P1));
    }

    [Theory]
    [InlineData("Mine", 1)]
    [InlineData("Someone Else", 0)]
    public void TheNameChosenIsKnownAfterTheSagaIsGone(string named, int drawn)
    {
        var game = Start(new Namer(named));
        Fill(game, P0, Creature("Mine", 2, 2), 10);
        Fill(game, P1, Creature("Someone Else", 2, 2), 10);
        Put(game, Creature("Mine", 2, 2), P0);
        var saga = Put(game, Cards.Named("The Clone Saga"), P0);
        Settle(game);
        Chapter(game, saga, 2);
        game.PlayTurn(P0);
        Assert.NotEqual(Zone.Battlefield, In(game, saga));
        // (One card for the turn.)
        Assert.Equal(1 + drawn, game.Log.OfType<Drew>().Count(x => x.Player == P0));
    }

    [Fact]
    public void TheTokenIsSacrificedAtTheNextEndStep()
    {
        var game = Start();
        var crasher = Put(game, Cards.Named("Sandstorm Crasher"), P0);
        game.PlayTurn(P0);
        Assert.Contains(game.Log.OfType<ObjectCreated>(), x => x.Object is { IsToken: true, Card.Name: "Sandstorm Crasher" });
        Assert.Empty(Tokens(game, 0));
        Assert.Equal(Zone.Battlefield, In(game, crasher));
    }

    [Fact]
    public void WhenYouSearchYourLibraryThisWay()
    {
        var game = Start();
        var mine = Put(game, Creature("Mine", 2, 2), P0);
        Play(game, "Prishe's Wanderings");
        Assert.Equal(1, Counters(game, mine));
        Assert.True(Assert.Single(game.BattlefieldOf(0), x => x.Card.IsLand).Tapped);
    }

    [Fact]
    public void WhatItGainsOnReturningItHasOnlyThen()
    {
        var game = Start();
        var widow = Put(game, Cards.Named("Llanowar Greenwidow"), P0);
        Die(game, widow);
        Assert.Equal(Zone.Graveyard, In(game, widow));
        Rich(game);
        Activate(game, widow);
        Assert.Equal(Zone.Battlefield, In(game, widow));
        Die(game, widow);
        Assert.Equal(Zone.Exile, In(game, widow));
    }

    [Fact]
    public void TheTokenGetsTheCounters()
    {
        var game = Start();
        var invasion = Put(game, Cards.Named("Alien Invasion"), P0);
        game.Emit(new CountersChanged(invasion, "invasion", 2));
        To(game, Step.BeginCombat, P0);
        var alien = Assert.Single(Tokens(game, 0));
        Assert.Equal((2, 0, 3), (Counters(game, alien.Id), Counters(game, invasion), Counters(game, invasion, "invasion")));
    }

    [Fact]
    public void WhatComesBackIsAZombie()
    {
        var game = Start();
        Put(game, Cards.Named("Grave Betrayal"), P0);
        var bear = Put(game, Cards.Vanilla("Theirs", "{1}{W}", 2, 2, "Bear"), P1);
        Die(game, bear);
        To(game, Step.End, P0);
        Assert.Equal((P0, 1), (game.State.Object(bear).Controller, Counters(game, bear)));
        Assert.True(Is(game, bear, "Zombie") && Is(game, bear, "Bear"));
        Assert.Equal(["Black", "White"], Traits(game, bear).Colors.Select(x => x.ToString()).Order());
    }

    [Fact]
    public void UntilEndOfTurnCoversAllThreeThings()
    {
        var game = Start();
        var bulwark = Put(game, Cards.Named("Walking Bulwark"), P0);
        Mana(game, (Color.Red, 2));
        Activate(game, bulwark);
        game.PlayTurn(P0);
        Assert.Equal(17, Life(game, P1));
        game.PlayTurn(P1);
        // Next turn it's a wall again.
        game.PlayTurn(P0);
        Assert.Equal(17, Life(game, P1));
    }

    [Fact]
    public void ThoseCountersComeOffTheAmulet()
    {
        var game = Start(new Eager(face: true));
        var amulet = Put(game, Cards.Named("Primal Amulet // Primal Wellspring"), P0);
        game.Emit(new CountersChanged(amulet, "charge", 3));
        Play(game, "Lightning Bolt");
        Assert.Equal((true, 0), (game.State.Object(amulet).Transformed, Counters(game, amulet, "charge")));
    }

    [Fact]
    public void AnOpponentExilesTheCardAndCastsIt()
    {
        var game = Start();
        for (var i = 1; i <= 6; i++)
            OnTop(game, P0, Put(game, Costing("Card " + i, $"{{{i}}}"), P0, Zone.Library));
        Play(game, "Allure of the Unknown");
        Assert.Equal(5, Hand(game, P0));
        Assert.StartsWith("Card", Assert.Single(game.BattlefieldOf(1)).Card.Name);
    }
}
