using MTGEngine.Agents.Evaluation;
using MTGEngine.Agents.Heuristics;
using MTGEngine.Agents.Search;

namespace MTGEngine.Tests;

/// <summary>What removal is spent on: the positions of the play-to-win games' reports in small form.</summary>
public sealed class RemovalTests
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    static SearchAgent Bot(int seed, bool lends = true, bool midway = true) =>
        new(new HeuristicAgent(seed, restrain: true), new SearchOptions(Rollouts: 16, Horizon: 1, Seed: seed, Parallelism: 1, RolloutPolicy: s => new HeuristicAgent(s), HoldTricks: true, HoldInstants: true, Lends: lends, Midway: midway));

    static ObjectId Put(Game game, string card, PlayerId owner, Zone zone)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card is "Forest" or "Plains" or "Island" or "Swamp" or "Mountain" ? Cards.Basic(card) : Cards.Named(card), owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        return id;
    }

    /// <summary>The first player's third turn, with so many lands and the cards in hand; the second player's permanents, and cards of four types in their graveyard.</summary>
    static Game Board(IDecisionMaker bot, string land, int lands, string[] hand, params string[] theirs)
    {
        var deck = Cards.DeckOf("A", (Cards.Basic(land), 40));
        var game = GameExtensions.Started(deck, deck, bot, new PassiveAgent(), 0);
        foreach (var player in new[] { P0, P1 })
            foreach (var card in game.State.Player(player).Hand.ToList())
                game.MoveToZone(card, Zone.Library);
        for (var n = 0; n < lands; n++)
            Put(game, land, P0, Zone.Battlefield);
        foreach (var card in hand)
            Put(game, card, P0, Zone.Hand);
        foreach (var card in new[] { "Swamp", "Murder", "Pacifism", "Hill Giant" })
            Put(game, card, P1, Zone.Graveyard);
        foreach (var card in theirs)
            Put(game, card, P1, Zone.Battlefield);
        game.Emit(new TurnBegan(3, P0));
        game.Emit(new SummoningSicknessCleared(P0));
        game.Emit(new SummoningSicknessCleared(P1));
        return game;
    }

    /// <summary>In how many of ten games the spell is aimed at the card this turn.</summary>
    static int AimedAt(string target, bool lends, string land, int lands, string spell, params string[] theirs) =>
        Enumerable.Range(1, 10).AsParallel().WithDegreeOfParallelism(6).Count(seed =>
        {
            var game = Board(Bot(seed, lends), land, lands, [spell], theirs);
            var start = game.Log.Count;
            game.PlayTurn(P0);
            return game.Log.Skip(start).OfType<SpellCast>().Where(x => x.Item.Controller == P0).SelectMany(x => x.Item.Targets).Any(x => (game.State.Object(x.Object.Value) ?? game.State.LastKnownOf(x.Object.Value))?.Card.Name == target);
        });

    // The Swarmweaver, a 2/3 that makes each of its Insects a 2/2 flier with deathtouch, was left alone three times in one game (reports 154433, 154438, 154443):
    // it came after its Insects among the targets, and in one of the three it wasn't tried.
    [Fact]
    public void Removal_goes_to_what_makes_the_others_good()
    {
        string[] theirs = ["The Swarmweaver", "Gifted Aetherborn", "Air Elemental"];
        Assert.Equal(10, AimedAt("The Swarmweaver", true, "Swamp", 3, "Murder", theirs));
        Assert.Equal(0, AimedAt("The Swarmweaver", false, "Swamp", 3, "Murder", theirs));
    }

    // What it lends isn't lost with a creature that is only tapped, or damaged and left alive.
    [Theory]
    [InlineData("Murder", true), InlineData("Shock", false), InlineData("Frost Lynx", false)]
    public void Only_what_takes_it_away_ends_what_it_lends(string spell, bool ends)
    {
        ChooseTargets asked = null;
        var game = Board(new Asked(x => asked ??= x), spell == "Murder" ? "Swamp" : spell == "Shock" ? "Mountain" : "Island", 3, [spell], "The Swarmweaver", "Transguild Courier");
        game.PlayTurn(P0);
        Assert.NotNull(asked);
        var state = game.State;
        Assert.Equal(ends, TargetIntent.Ends(state, asked, state.Battlefield.Single(x => x.Card.Name == "The Swarmweaver")));
    }

    /// <summary>Casts what it can and passes on the first choice of a target.</summary>
    sealed class Asked(Action<ChooseTargets> told) : IDecisionMaker
    {
        readonly HeuristicAgent _rest = new(1);

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseTargets { Prompt: "Choose a target" } targets)
                told(targets);
            return decision is ChooseAction { Paying: null } action && action.Options.FindIndex(x => x is CastSpell) is var spell and >= 0 ? DecisionResponse.Choose(spell) : _rest.Decide(state, decision);
        }
    }

    [Fact]
    public void What_a_permanent_lends_the_others_is_counted_as_it_is_now()
    {
        double Lent(string card, params string[] theirs)
        {
            var state = Board(new PassiveAgent(), "Swamp", 1, [], [card, .. theirs]).State;
            return Standing.Lent(state, state.Battlefield.Single(x => x.Card.Name == card));
        }
        Assert.Equal(1.0, Lent("Glorious Anthem", "Grizzly Bears", "Hill Giant"), 6);
        Assert.Equal(0, Lent("Glorious Anthem"));
        Assert.Equal(0, Lent("Goblin King", "Hill Giant"));
        Assert.True(Lent("Goblin King", "Goblin Piker") > 0.49);
        Assert.Equal(0, Lent("Hill Giant", "Grizzly Bears"));
    }

    // Floodpits Drowner, flash, came in the middle of its own attack and stunned a 1/1 that was tapped already (report 154948), ten lands open and nothing else to do with them:
    // on the opponent's turn it could have stunned what they cast. Where it takes a blocker out of the way it still comes then.
    [Fact]
    public void A_flash_creature_that_adds_nothing_to_its_attack_isnt_cast_in_the_middle_of_it()
    {
        int Midway(bool midway, bool blocker) => Enumerable.Range(1, 10).AsParallel().WithDegreeOfParallelism(6).Count(seed =>
        {
            var game = Board(Bot(seed, midway: midway), "Island", 4, ["Floodpits Drowner"], "Goblin Piker");
            Put(game, "Hill Giant", P0, Zone.Battlefield);
            if (blocker)
                Put(game, "Craw Wurm", P1, Zone.Battlefield);
            game.Emit(new SummoningSicknessCleared(P0));
            game.Emit(new Tapped(game.State.Battlefield.Single(x => x.Card.Name == "Goblin Piker").Id));
            var watch = game.Log.Count;
            game.PlayTurn(P0);
            var step = Step.Untap;
            foreach (var e in game.Log.Skip(watch))
                if (e is StepBegan began)
                    step = began.Step;
                else if (e is SpellCast { Item.Controller: var who } && who == P0)
                    return step is > Step.BeginCombat and < Step.Main2;
            return false;
        });
        Assert.Equal(0, Midway(true, blocker: false));
        Assert.True(Midway(false, blocker: false) > 0);
    }
}
