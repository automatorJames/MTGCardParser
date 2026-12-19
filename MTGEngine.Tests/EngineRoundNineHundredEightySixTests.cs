using MTGEngine.Agents.Heuristics;
using MTGEngine.Agents.Search;

namespace MTGEngine.Tests;

public sealed class EngineRoundNineHundredEightySixTests
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        return id;
    }

    static Game Start(IDecisionMaker agent = null)
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Forest"), 30));
        var game = GameExtensions.Started(deck, deck, agent ?? new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    [Fact]
    public void A_dredge_deck_casts_Faithless_Looting_in_its_main_phase()
    {
        static (Game Game, ObjectId Looting) Setup(int dredgers)
        {
            var game = Start();
            for (var i = 0; i < dredgers; i++)
                Put(game, Cards.Named("Stinkweed Imp"), P0, Zone.Library);
            var looting = Put(game, Cards.Named("Faithless Looting"), P0, Zone.Hand);
            game.Emit(new ManaAdded(P0, Color.Red, 1));
            return (game, looting);
        }
        var (game, looting) = Setup(4);
        var choose = new ChooseAction(P0, game.LegalActions(P0));
        var pick = SearchAgent.LootForDredge(game.State, choose);
        Assert.NotNull(pick);
        Assert.Equal(looting, Assert.IsType<CastSpell>(choose.Options[pick.Value]).Card);

        // Negative case: a deck without dredgers leaves the choice to the search.
        var (other, _) = Setup(0);
        Assert.Null(SearchAgent.LootForDredge(other.State, new ChooseAction(P0, other.LegalActions(P0))));
    }

    [Fact]
    public void The_bot_doesnt_put_Luminarch_Aspirants_counter_on_its_pacified_creature()
    {
        static ObjectId? Countered(bool pacify)
        {
            var game = Start(new HeuristicAgent(1));
            var aspirant = Put(game, Cards.Named("Luminarch Aspirant"), P0, Zone.Battlefield);
            var big = Put(game, Cards.Vanilla("Regent", "{3}{U}{U}", 5, 5, "Dragon"), P0, Zone.Battlefield);
            if (pacify)
            {
                var pacifism = Put(game, Cards.Named("Pacifism"), P1, Zone.Battlefield);
                game.Emit(new Attached(pacifism, big));
            }
            game.Emit(new StepBegan(Step.BeginCombat, P0));
            game.CheckStateAndTriggers();
            return game.State.Stack.LastOrDefault(x => x.Source == aspirant)?.Targets.SingleOrDefault().Object is { } id ? id : null;
        }
        // The 5/5 is the better creature to grow, but under Pacifism it can't use it: the Aspirant grows itself.
        Assert.NotEqual(Countered(pacify: false), Countered(pacify: true));
    }

    [Fact]
    public void A_mutated_card_goes_to_the_graveyard_with_the_creature_it_merged_with()
    {
        var game = Start(new Answering(d => d is YesNo ? new DecisionResponse(Yes: true) : null));
        var host = Put(game, Cards.Named("Stormwild Capridor"), P0, Zone.Battlefield);
        var cub = Put(game, Cards.Named("Cubwarden"), P0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.White, 5));
        var mutate = Assert.Single(game.LegalActions(P0).OfType<CastSpell>(), a => a.Card == cub && a.Alternative == -30);
        game.Take(mutate, P0);
        game.ResolveStack();
        Assert.Equal(Zone.Exile, game.State.Object(cub).Zone);
        game.Destroy(host);
        game.CheckStateAndTriggers();
        Assert.Equal(Zone.Graveyard, game.State.Object(host).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(cub).Zone);

        // Negative case: an unrelated card in exile stays there.
        var other = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), P0, Zone.Exile);
        var host2 = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), P0, Zone.Battlefield);
        game.Destroy(host2);
        Assert.Equal(Zone.Exile, game.State.Object(other).Zone);
    }

    sealed class Answering(Func<Decision, DecisionResponse> answer) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => answer(decision) ?? new DecisionResponse();
    }
}
