using MTGEngine.Agents.Heuristics;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and forty-three, from Sonnet subagent playtests: Expressive Iteration put one card into the
/// hand, then onto the bottom, then into exile, the other two left on top, its picks prompted only "Choose"; a "you may" answered
/// in the log said only "chose yes"; and the bot cast Revealing Wind in its own beginning of combat with nothing to fight.
/// </summary>
public sealed class EngineRoundNineHundredFortyThreeTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Agent : IDecisionMaker
    {
        public List<string> Prompts { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseTargets)
                Prompts.Add(decision.Prompt);
            return Answer(decision);
        }

        static DecisionResponse Answer(Decision decision) => decision switch
        {
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(1, targets.Min))),
            YesNo => new DecisionResponse(Yes: false),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
    }

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        if (game.State.Object(id) is { Zone: Zone.Battlefield, Tapped: true })
            game.Emit(new Untapped(id));
        return id;
    }

    static Game Started(Agent first = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), first ?? new Agent(), new Agent(), 0);
        foreach (var p in new[] { P0, P1 })
            foreach (var id in game.State.Player(p).Hand.ToList())
                game.MoveToZone(id, Zone.Library);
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

    [Fact]
    public void Expressive_iteration_puts_each_of_the_three_cards_somewhere_different()
    {
        var game = Started();
        Put(game, Cards.Basic("Island"), P0);
        Put(game, Cards.Basic("Mountain"), P0);
        var iteration = Put(game, Cards.Named("Expressive Iteration"), P0, Zone.Hand);
        var top = game.State.Player(P0).Library.Take(3).ToList();
        var fourth = game.State.Player(P0).Library[3];
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == iteration), P0);
        Settle(game);
        var zones = top.Select(x => game.State.Object(x).Zone).ToList();
        Assert.Equal(1, zones.Count(z => z == Zone.Hand));
        Assert.Equal(1, zones.Count(z => z == Zone.Exile));
        Assert.Equal(1, zones.Count(z => z == Zone.Library));
        // The one left in the library is at the bottom, under the rest; the card that was fourth is on top now.
        Assert.Equal(top.Single(x => game.State.Object(x).Zone == Zone.Library), game.State.Player(P0).Library[^1]);
        Assert.Equal(fourth, game.State.Player(P0).Library[0]);
    }

    [Fact]
    public void Expressive_iterations_picks_each_say_what_theyre_for()
    {
        var agent = new Agent();
        var game = Started(agent);
        Put(game, Cards.Basic("Island"), P0);
        Put(game, Cards.Basic("Mountain"), P0);
        var iteration = Put(game, Cards.Named("Expressive Iteration"), P0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == iteration), P0);
        Settle(game);
        Assert.Contains("Choose 1 to put into your hand", agent.Prompts);
        Assert.Contains("Choose 1 to put on the bottom of your library", agent.Prompts);
        // The last of the three is the only one left: no choice to make.
        Assert.DoesNotContain("Choose", agent.Prompts);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void A_fog_is_cast_only_once_an_opponents_creature_is_in_combat(bool theyAttack, bool worth)
    {
        var game = Started();
        Put(game, Cards.Basic("Forest"), P0);
        Put(game, Cards.Basic("Forest"), P0);
        Put(game, Cards.Basic("Forest"), P0);
        var wind = Put(game, Cards.Named("Revealing Wind"), P0, Zone.Hand);
        var bear = Put(game, Cards.Named("Grizzly Bears"), P1);
        if (theyAttack)
        {
            game.Emit(new StepBegan(Step.DeclareAttackers, P1));
            game.Emit(new AttackersDeclared(P1, [bear]));
        }
        else
            game.Emit(new StepBegan(Step.BeginCombat, P0));
        var cast = game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == wind);
        Assert.Equal(!worth, Restraint.FogForNothing(game.State, P0, cast));
    }

    [Fact]
    public void A_pathway_is_played_as_either_face()
    {
        // Faces alike but for their text had no back face read from the card data: Lavaglide Pathway couldn't be played.
        var game = Started();
        var pathway = Put(game, Cards.Named("Riverglide Pathway // Lavaglide Pathway"), P0, Zone.Hand);
        var plays = game.LegalActions(P0).OfType<PlayLand>().Where(x => x.Card == pathway).ToList();
        Assert.Contains(plays, x => !x.Back);
        game.Take(Assert.Single(plays, x => x.Back), P0);
        var land = game.State.Object(pathway);
        Assert.Equal(Zone.Battlefield, land.Zone);
        // As Lavaglide Pathway: red, not blue.
        Assert.NotNull(ManaPayment.Plan(game.State, P0, ManaCost.Parse("{R}")));
        Assert.Null(ManaPayment.Plan(game.State, P0, ManaCost.Parse("{U}")));
    }

    [Fact]
    public void A_may_answer_carries_what_was_asked()
    {
        var game = Started();
        // (Not Expressive Iteration's "you may play that card this turn" since round 957: a permission, not asked.)
        Put(game, Cards.Basic("Island"), P0);
        var ponder = Put(game, Cards.Named("Ponder"), P0, Zone.Hand);
        var from = game.Log.Count;
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == ponder), P0);
        Settle(game);
        var may = Assert.Single(game.Log.Skip(from).OfType<MTGEngine.Core.ChoiceMade>(), x => x.Prompt == "may");
        Assert.Equal("no", may.Choice);
        Assert.Contains("shuffle", may.Question, StringComparison.OrdinalIgnoreCase);
    }
}
