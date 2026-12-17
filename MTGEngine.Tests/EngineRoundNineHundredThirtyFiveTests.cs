using MTGEngine.Agents.Heuristics;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and thirty-five, from harness playtests (bot misplays): Gaea's Blessing shuffling the
/// opponent's graveyard into the opponent's library; a spell cast into its own Standstill; Skycloud Expanse filtering mana
/// with nothing to spend it on.
/// </summary>
public sealed class EngineRoundNineHundredThirtyFiveTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Agent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(1, targets.Min))),
            YesNo => new DecisionResponse(Yes: true),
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
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Started(IDecisionMaker first = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), first ?? new Agent(), new Agent(), 0);
        foreach (var p in new[] { P0, P1 })
            foreach (var id in game.State.Player(p).Hand.ToList())
                game.MoveToZone(id, Zone.Library);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    [Fact]
    public void Gaeas_blessing_shuffles_its_casters_own_graveyard_back()
    {
        var game = Started(new HeuristicAgent(1, yesChance: 1));
        Put(game, Cards.Basic("Forest"), P0);
        Put(game, Cards.Basic("Forest"), P0);
        var mine = Enumerable.Range(0, 3).Select(_ => Put(game, Cards.Named("Grizzly Bears"), P0, Zone.Graveyard)).ToList();
        var theirs = Enumerable.Range(0, 3).Select(_ => Put(game, Cards.Named("Grizzly Bears"), P1, Zone.Graveyard)).ToList();
        var blessing = Put(game, Cards.Named("Gaea's Blessing"), P0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == blessing), P0);
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
        Assert.All(mine, x => Assert.Equal(Zone.Library, game.State.Object(x).Zone));
        Assert.All(theirs, x => Assert.Equal(Zone.Graveyard, game.State.Object(x).Zone));
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void A_spell_isnt_cast_into_its_own_standstill(bool own, bool held)
    {
        var game = Started();
        Put(game, Cards.Named("Standstill"), own ? P0 : P1);
        Put(game, Cards.Basic("Forest"), P0);
        Put(game, Cards.Basic("Forest"), P0);
        var bears = Put(game, Cards.Named("Grizzly Bears"), P0, Zone.Hand);
        Assert.Equal(held, Restraint.FindsNothing(game.State, P0, game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == bears)));
    }

    [Fact]
    public void Skycloud_expanse_isnt_activated_on_its_own()
    {
        var game = Started();
        var expanse = Put(game, Cards.Named("Skycloud Expanse"), P0);
        Put(game, Cards.Basic("Island"), P0);
        var filter = game.LegalActions(P0).OfType<ActivateAbility>().FirstOrDefault(x => x.Source == expanse);
        Assert.NotNull(filter);
        Assert.True(Restraint.Pointless(game.State, P0, filter));
        var impulse = Put(game, Cards.Vanilla("Azorius Bear", "{W}{U}", 2, 2), P0, Zone.Hand);
        Assert.Contains(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == impulse);
    }
}
