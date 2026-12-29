using System.Collections.Immutable;
using MTGEngine.Agents.Heuristics;
using MTGEngine.Agents.Search;

namespace MTGEngine.Tests;

public sealed class EngineRoundOneThousandFortySevenTests
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    static ObjectId Put(Game game, string name, PlayerId owner, Zone zone)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, name is "Swamp" or "Plains" or "Island" or "Mountain" or "Forest" ? Cards.Basic(name) : Cards.Named(name), owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        return id;
    }

    static Game Board(string[] mine, string[] theirs, IDecisionMaker first = null)
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Mountain"), 40));
        var game = GameExtensions.Started(deck, deck, first ?? new PassiveAgent(), new PassiveAgent(), 0);
        foreach (var player in new[] { P0, P1 })
            foreach (var card in game.State.Player(player).Hand.ToList())
                game.MoveToZone(card, Zone.Library);
        foreach (var name in mine)
            Put(game, name, P0, Zone.Battlefield);
        foreach (var name in theirs)
            Put(game, name, P1, Zone.Battlefield);
        // (Blood Crypt came in tapped, 2 life not paid.)
        foreach (var tapped in game.State.Battlefield.Where(x => x.Tapped).ToList())
            game.Emit(new Untapped(tapped.Id));
        game.Emit(new TurnBegan(5, P0));
        game.Emit(new SummoningSicknessCleared(P0));
        game.Emit(new SummoningSicknessCleared(P1));
        game.Emit(new StepBegan(Step.Main1, P0));
        game.Emit(new PriorityGiven(P0));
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

    // User report 20261228-173408: at 4 life the bot sent Brazen Collector to its death. It took the 6/6 trampler's next attack to be met by the 2/1, not by the 3/3
    // beside it, so staying home counted as dead and only the attack that would win unblocked was weighed.
    [Theory]
    [InlineData("Brazen Collector", "Hill Giant"), InlineData("Hill Giant", "Brazen Collector")]
    public void A_trampler_is_met_by_the_sturdiest(string first, string second)
    {
        var game = Board([first, second], ["Galewind Moose"]);
        Assert.Equal(3, CombatPlans.SwingBack(game.State, P0, []));
        game.Emit(new LifeChanged(P0, 4 - 20, "test"));
        Assert.False(CombatPlans.DeadOnTheSwingBack(game.State, P0, []));
        Assert.True(CombatPlans.DeadOnTheSwingBack(game.State, P0, [game.State.Battlefield.Single(x => x.Card.Name == "Hill Giant").Id]));
    }

    // Report 20261221-152716: Day of Black Sun with no creature across the table killed only its own.
    [Theory]
    [InlineData("Day of Black Sun", false, true), InlineData("Day of Black Sun", true, false)]
    [InlineData("Wrath of God", false, true), InlineData("Wrath of God", true, false)]
    [InlineData("Pyroclasm", false, true), InlineData("Pyroclasm", true, false)]
    [InlineData("Earthquake", false, false)]
    public void A_sweeper_with_nothing_of_theirs_to_sweep_is_wasted(string sweeper, bool theirs, bool wasted)
    {
        var game = Board(["Hill Giant", .. Enumerable.Repeat("Plains", 4), .. Enumerable.Repeat("Swamp", 4), .. Enumerable.Repeat("Mountain", 4)], theirs ? ["Grizzly Bears"] : ["Forest"]);
        var card = Put(game, sweeper, P0, Zone.Hand);
        Assert.Equal(wasted, Restraint.SpellWasted(game.State, P0, game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card)));
    }

    /// <summary>Casts Deceit from these lands, evoked or not, and gives what it did.</summary>
    static (bool Discarded, bool Bounced) Deceit(string[] lands, bool evoked)
    {
        var game = Board(lands, ["Hill Giant"], new Chooser());
        Put(game, "Lightning Bolt", P1, Zone.Hand);
        var card = Put(game, "Deceit", P0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card && x.Alternative != -1 == evoked), P0);
        Settle(game);
        // (The Hill Giant returned may be the card discarded.)
        return (game.State.Player(P1).Graveyard.Count > 0, game.State.Battlefield.All(x => x.Card.Name != "Hill Giant"));
    }

    /// <summary>Takes the first of whatever may be chosen, as much of it as allowed.</summary>
    sealed class Chooser : IDecisionMaker
    {
        readonly PassiveAgent _rest = new();

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseTargets targets ? DecisionResponse.Of(targets.Candidates.Where(x => x.Object is not { } id || state.Object(id).Controller == P1).Concat(targets.Candidates).Distinct().Take(targets.Max)) : _rest.Decide(state, decision);
    }

    // Report 20261221-152719: Deceit evoked with {B} from Blood Crypt and {U} from Gloomlake Verge, which could make {B}: neither "if {U}{U} was spent" nor "if {B}{B}".
    [Fact]
    public void Hybrid_mana_is_paid_with_the_color_a_card_wants_spent_on_it()
    {
        Assert.Equal((true, false), Deceit(["Blood Crypt", "Gloomlake Verge"], evoked: true));
        Assert.Equal((false, true), Deceit(["Island", "Gloomlake Verge"], evoked: true));
        // One of each only: cast all the same, for nothing.
        Assert.Equal((false, false), Deceit(["Swamp", "Island"], evoked: true));
        // Hard cast with both to be had: both.
        Assert.Equal((true, true), Deceit(["Mountain", "Mountain", "Swamp", "Swamp", "Island", "Island"], evoked: false));
    }

    /// <summary>The bot, noting what it planned to enchant and what it then did.</summary>
    sealed class Noting(SearchAgent bot) : IGameDecisionMaker
    {
        public readonly List<(ObjectId? Planned, ObjectId? Chosen)> Auras = [];
        ObjectId? _planned;

        public DecisionResponse Decide(GameState state, Decision decision) => bot.Decide(state, decision);

        public DecisionResponse Decide(Game game, Decision decision)
        {
            var response = bot.Decide(game, decision);
            if (decision is ChooseAction choose && choose.Options[response.Index] is CastSpell { Card: var cast } && game.State.Object(cast).Card.Name == "Hyena Umbra")
                _planned = bot.LastPlan?.Targets is [var aimed, ..] ? aimed.Object : null;
            else if (decision is ChooseTargets targets && targets.Source is { } source && game.State.Object(source).Card.Name == "Hyena Umbra")
                Auras.Add((_planned, response.Targets[0].Object));
            return response;
        }
    }

    // Report 20261221-152439: the plan was Hyena Umbra on Slippery Bogle, and it went on Dryad Arbor, which was killed.
    [Fact]
    public void An_aura_goes_on_the_creature_it_was_planned_for()
    {
        var auras = Enumerable.Range(1, 6).SelectMany(seed =>
        {
            var noting = new Noting(new SearchAgent(new HeuristicAgent(seed, restrain: true), new SearchOptions(Rollouts: 16, Seed: seed, Parallelism: 1, RolloutPolicy: s => new HeuristicAgent(s))));
            var game = Board(["Slippery Bogle", "Dryad Arbor", "Plains", "Plains"], ["Swamp", "Island"], noting);
            Put(game, "Hyena Umbra", P0, Zone.Hand);
            game.PlayTurn(P0);
            return noting.Auras;
        }).ToList();
        Assert.NotEmpty(auras);
        Assert.All(auras, x => Assert.Equal(x.Planned, x.Chosen));
    }

    // Report 20261220-165113: Phyrexian Revoker stayed home turn after turn from an empty board, the opponent at 3 life with its lands tapped.
    [Fact]
    public void Revoker_attacks_an_empty_board()
    {
        var game = Board(["Chalice of the Void", "Crucible of Worlds", "Sphere of Resistance", "Tangle Wire", "Lodestone Golem", "Phyrexian Revoker", "Wasteland", "Ancient Tomb", "Mishra's Workshop"], ["Swamp", "Swamp"]);
        game.Emit(new LifeChanged(P1, 3 - 20, "test"));
        game.Emit(new Tapped(game.State.Battlefield.Single(x => x.Card.Name == "Lodestone Golem").Id));
        game.Emit(new StepBegan(Step.BeginCombat, P0));
        var revoker = game.State.Battlefield.Single(x => x.Card.Name == "Phyrexian Revoker").Id;
        Assert.All(Enumerable.Range(1, 3), seed =>
        {
            var bot = new SearchAgent(new HeuristicAgent(seed, restrain: true), new SearchOptions(Rollouts: 16, Seed: seed, Parallelism: 1, RolloutPolicy: s => new HeuristicAgent(s)));
            bot.Decide(game, new ChooseAction(P0, game.LegalActions(P0)));
            var sent = bot.Decide(game, new ChooseAttackers(P0, [revoker], [TargetRef.Of(P1)]));
            Assert.Contains(revoker, sent.Attacks?.Select(x => x.Attacker) ?? sent.Objects);
        });
    }
}
