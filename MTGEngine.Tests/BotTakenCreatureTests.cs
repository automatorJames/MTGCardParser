using System.Collections.Immutable;
using MTGEngine.Agents.Heuristics;
using MTGEngine.Agents.Search;

namespace MTGEngine.Tests;

/// <summary>Report 20270101-042814: in answer to Ray of Command on its Lhurgoyf the bot cast Fanatical Fever on it, and then blocked it with its last creature at 20 life (<see cref="Thefts"/>).</summary>
public sealed class BotTakenCreatureTests
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    static CardDefinition Named(string name) => name switch
    {
        "Forest" or "Swamp" or "Island" or "Mountain" => Cards.Basic(name),
        "Huge" => Cards.Vanilla(name, "{5}{G}", 6, 6),
        "Mine" or "Other" or "Theirs" => Cards.Vanilla(name, "{2}{G}", 3, 3),
        _ => Cards.Named(name),
    };

    static ObjectId Put(Game game, string card, PlayerId owner, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, Named(card), owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        return id;
    }

    /// <summary>Aims at what it is told to, and does nothing else.</summary>
    sealed class Aiming : IDecisionMaker
    {
        readonly PassiveAgent _rest = new();
        public ObjectId[] At = [];

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseTargets targets && targets.Candidates.Where(x => x.Object is { } o && At.Contains(o)).Take(targets.Max).ToList() is { Count: > 0 } aimed ? DecisionResponse.Of(aimed) : _rest.Decide(state, decision);
    }

    /// <summary>The fourteenth turn, the second player's first main phase, with empty hands.</summary>
    static (Game Game, Aiming Thief) Theirs(IDecisionMaker second = null, IDecisionMaker first = null)
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Forest"), 40));
        var thief = new Aiming();
        var game = GameExtensions.Started(deck, deck, first ?? thief, second ?? thief, 0);
        foreach (var player in new[] { P0, P1 })
            foreach (var card in game.State.Player(player).Hand.ToList())
                game.MoveToZone(card, Zone.Library);
        game.Emit(new TurnBegan(14, P1));
        game.Emit(new StepBegan(Step.Main1, P1));
        return (game, thief);
    }

    /// <summary>The number the first object put into such a game has.</summary>
    static readonly int Next = Theirs().Game.State.NextObjectId;

    static void Mana(Game game, PlayerId player)
    {
        foreach (var color in Colors.All)
            game.Emit(new ManaAdded(player, color, 4));
    }

    static void Cast(Game game, Aiming thief, string spell, params ObjectId[] at)
    {
        var card = Put(game, spell, P1, Zone.Hand);
        thief.At = at;
        Mana(game, P1);
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == card), P1);
    }

    static SearchAgent Bot(int seed) =>
        new(new HeuristicAgent(seed, restrain: true), new SearchOptions(Rollouts: 32, Seed: seed, Parallelism: 2, RolloutPolicy: s => new HeuristicAgent(s), HoldTricks: true, HoldInstants: true));

    static (ImmutableList<LegalAction> Options, List<Plan> Plans) Weighed(Game game)
    {
        game.Emit(new PriorityGiven(P0));
        var options = game.LegalActions(P0);
        return (options, Bot(1).Plans(game, new ChooseAction(P0, options)));
    }

    /// <summary>Attacks with that creature where it can, and does nothing else.</summary>
    sealed class Attacker(ObjectId with) : IDecisionMaker
    {
        readonly PassiveAgent _rest = new();

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseAttackers { Candidates: var all } ? DecisionResponse.Of(all.Where(x => x == with)) : _rest.Decide(state, decision);
    }

    /// <summary>Casts that spell at that creature as soon as it can, and plays by itself otherwise.</summary>
    sealed class Borrower(IDecisionMaker then, ObjectId spell, ObjectId at) : IGameDecisionMaker
    {
        bool _cast;

        public DecisionResponse Decide(GameState state, Decision decision) => throw new NotSupportedException();

        public DecisionResponse Decide(Game game, Decision decision)
        {
            if (decision is ChooseTargets { Source: var source } targets && source == spell)
                return DecisionResponse.Of([targets.Candidates.First(x => x.Object == at)]);
            if (_cast || decision is not ChooseAction { Paying: null } choose)
                return then is IGameDecisionMaker knowing ? knowing.Decide(game, decision) : then.Decide(game.State, decision);
            var casting = choose.Options.FindIndex(x => x is CastSpell cast && cast.Card == spell);
            _cast = casting >= 0;
            return DecisionResponse.Choose(_cast ? casting : choose.Options.FindIndex(x => x is PassPriority));
        }
    }

    static (Game Game, Aiming Thief, ObjectId Lhurgoyf, ObjectId Pack) Reported(int life = 20, IDecisionMaker first = null, IDecisionMaker second = null)
    {
        var (game, thief) = Theirs(second, first);
        var (lhurgoyf, pack) = (Put(game, "Lhurgoyf", P0), Put(game, "Gorilla Pack", P0));
        foreach (var card in new[] { "Forest", "Forest", "Forest", "Forest", "Forest", "Swamp", "Swamp" })
            Put(game, card, P0);
        foreach (var card in new[] { "Other", "Other" })
            Put(game, card, P0, Zone.Graveyard);
        Put(game, "Other", P1, Zone.Graveyard);
        foreach (var card in new[] { "Island", "Island", "Island", "Swamp", "Swamp", "Brine Shaman", "Skull Catapult", "Krovikan Sorcerer" })
            Put(game, card, P1);
        Put(game, "Swamp", P1, Zone.Hand);
        game.Emit(new Tapped(lhurgoyf));
        game.Emit(new SummoningSicknessCleared(P0));
        game.Emit(new SummoningSicknessCleared(P1));
        game.Emit(new LifeChanged(P0, life - 20, "test"));
        game.Emit(new LifeChanged(P1, -10, "test"));
        return (game, thief, lhurgoyf, pack);
    }

    [Fact]
    public void Fanatical_Fever_is_no_answer_to_Ray_of_Command()
    {
        var (game, thief, lhurgoyf, _) = Reported();
        Put(game, "Fanatical Fever", P0, Zone.Hand);
        Cast(game, thief, "Ray of Command", lhurgoyf);
        var (options, plans) = Weighed(game);
        Assert.Contains(options, x => x is CastSpell);
        Assert.All(plans, x => Assert.IsType<PassPriority>(options[x.Action]));
    }

    [Theory]
    [InlineData(1, 20, false), InlineData(2, 20, false), InlineData(3, 20, false), InlineData(4, 20, false)]
    [InlineData(1, 6, true), InlineData(2, 6, true)]
    public void The_last_creature_blocks_what_was_taken_only_where_life_is_short(int seed, int life, bool blocks)
    {
        // Put there in this order: the Lhurgoyf, then (after the 20 others) the two spells; as in the game, Fanatical Fever is cast in answer.
        var (creature, fever, ray) = (new ObjectId(Next), new ObjectId(Next + 21), new ObjectId(Next + 22));
        var (game, _, lhurgoyf, pack) = Reported(life, new Borrower(Bot(seed), fever, creature), new Borrower(new Attacker(creature), ray, creature));
        Assert.Equal((creature, fever, ray), (lhurgoyf, Put(game, "Fanatical Fever", P0, Zone.Hand), Put(game, "Ray of Command", P1, Zone.Hand)));
        game.PlayTurn(P1);
        Assert.Contains(game.Log.OfType<AttackersDeclared>(), x => x.Attackers.Contains(lhurgoyf));
        Assert.Equal(blocks ? [(pack, lhurgoyf)] : [], game.Log.OfType<BlockersDeclared>().SelectMany(x => x.Blocks));
    }

    // The same with what was the opponent's all along: none of two thrown in front of a 6/6 at 20 life, one or both where it would kill, and a good block is made.
    [Theory]
    [InlineData("Huge", 20, 0, 0), InlineData("Huge", 6, 1, 2), InlineData("Raging Goblin", 20, 1, 2), InlineData("Theirs", 20, 2, 2)]
    public void With_two_to_block_neither_is_given_up_for_nothing(string attacker, int life, int fewest, int most)
    {
        for (var seed = 1; seed <= 3; seed++)
        {
            var foe = new ObjectId(Next);
            var (game, _) = Theirs(new Attacker(foe), Bot(seed));
            Assert.Equal(foe, Put(game, attacker, P1));
            Put(game, "Grizzly Bears", P0);
            Put(game, "Grizzly Bears", P0);
            game.Emit(new LifeChanged(P0, life - 20, "test"));
            game.PlayTurn(P1);
            Assert.InRange(game.Log.OfType<BlockersDeclared>().Sum(x => x.Blocks.Count), fewest, most);
        }
    }

    [Theory]
    [InlineData("Ray of Command", "Giant Growth", true)]
    [InlineData("Act of Treason", "Giant Growth", true)]
    [InlineData("Control Magic", "Giant Growth", true)]
    [InlineData("Switcheroo", "Giant Growth", true)]
    [InlineData("Insurrection", "Giant Growth", true)]
    [InlineData("Insurrection", "Blossoming Defense", true)]
    [InlineData("Threaten", "Vines of Vastwood", false)]
    [InlineData("Threaten", "Blossoming Defense", false)]
    [InlineData("Control Magic", "Gods Willing", false)]
    [InlineData("Control Magic", "Undying Evil", false)]
    [InlineData("Threaten", "Supernatural Stamina", false)]
    public void Help_that_does_not_stop_a_theft_is_no_answer_to_it(string theft, string help, bool none)
    {
        var (game, thief) = Theirs();
        var (mine, theirs) = (Put(game, "Mine", P0), Put(game, "Theirs", P1));
        var held = Put(game, help, P0, Zone.Hand);
        Mana(game, P0);
        Cast(game, thief, theft, mine, theirs);
        Assert.Equal(none, Thefts.NoAnswer(game.State, P0, new CastSpell(held)));
        var (options, plans) = Weighed(game);
        Assert.Equal(!none, plans.Any(x => options[x.Action] is CastSpell));
    }

    [Fact]
    public void It_is_one_where_the_creature_is_in_other_danger_or_grows_out_of_reach()
    {
        var (game, thief) = Theirs();
        var mine = Put(game, "Mine", P0);
        var growth = Put(game, "Giant Growth", P0, Zone.Hand);
        Cast(game, thief, "Act of Treason", mine);
        Assert.True(Thefts.NoAnswer(game.State, P0, new CastSpell(growth)));
        Cast(game, thief, "Lightning Bolt", mine);
        Assert.False(Thefts.NoAnswer(game.State, P0, new CastSpell(growth)));

        (game, thief) = Theirs();
        mine = Put(game, "Mine", P0);
        growth = Put(game, "Giant Growth", P0, Zone.Hand);
        var beguiler = Put(game, "Beguiler of Wills", P1);
        Put(game, "Theirs", P1);
        Put(game, "Theirs", P1);
        game.Emit(new SummoningSicknessCleared(P1));
        thief.At = [mine];
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<ActivateAbility>().First(x => x.Source == beguiler), P1);
        Assert.False(Thefts.NoAnswer(game.State, P0, new CastSpell(growth)));
    }

    [Theory]
    [InlineData("Shivan Dragon"), InlineData("Adanto Vanguard")]
    public void Nor_does_a_creature_being_taken_help_itself(string name)
    {
        foreach (var (spell, pointless) in new[] { ("Threaten", true), ("Control Magic", true), ("Lightning Bolt", false) })
        {
            var (game, thief) = Theirs();
            var mine = Put(game, name, P0);
            Mana(game, P0);
            Cast(game, thief, spell, mine);
            game.Emit(new PriorityGiven(P0));
            Assert.Equal(pointless, Restraint.Pointless(game.State, P0, game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == mine)));
        }
    }

    [Fact]
    public void The_one_being_taken_is_the_one_sacrificed()
    {
        var (game, thief) = Theirs(first: new HeuristicAgent(1, restrain: true));
        var (mine, bombardment, other) = (Put(game, "Shivan Dragon", P0), Put(game, "Goblin Bombardment", P0), Put(game, "Grizzly Bears", P0));
        Cast(game, thief, "Control Magic", mine);
        var (options, plans) = Weighed(game);
        var use = Assert.IsType<ActivateAbility>(Assert.Single(plans.Select(x => options[x.Action]).Distinct(), x => x is ActivateAbility a && a.Source == bombardment));
        game.Take(use, P0);
        Assert.Equal((Zone.Graveyard, Zone.Battlefield), (game.State.Object(mine).Zone, game.State.Object(other).Zone));
    }

    // What the rollouts' opponent does with what it borrows: on that hung both mistakes.
    [Theory]
    [InlineData(false), InlineData(true)]
    public void What_is_borrowed_attacks_and_is_then_given_up(bool creatureToHit)
    {
        for (var seed = 1; seed <= 8; seed++)
        {
            var (act, mine) = (new ObjectId(Next), new ObjectId(Next + 1));
            var (game, _) = Theirs(new Borrower(new HeuristicAgent(seed), act, mine));
            Assert.Equal((act, mine), (Put(game, "Act of Treason", P1, Zone.Hand), Put(game, "Mine", P0)));
            if (creatureToHit)
                Put(game, "Grizzly Bears", P0);
            foreach (var card in new[] { "Mountain", "Mountain", "Mountain", "Mountain", "Skull Catapult", "Brine Shaman" })
                Put(game, card, P1);
            game.PlayTurn(P1);
            Assert.Contains(game.Log.OfType<AttackersDeclared>(), x => x.Attackers.Contains(mine));
            Assert.Equal(Zone.Graveyard, game.State.Object(mine).Zone);
        }
    }
}
