namespace MTGEngine.Tests;

/// <summary>Voracious Bibliophile: "whenever you cast a spell with one or more targets, draw that many cards".</summary>
public sealed class TargetCountDrawTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Greedy : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                YesNo => new DecisionResponse(Yes: true),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Where(x => x.IsObject && state.Object(x.Object.Value)?.Controller == P1).Take(Math.Max(1, targets.Max))),
                ChooseNumber number => new DecisionResponse(Index: number.Min),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    [Theory]
    [InlineData("Forked Bolt", 2)]
    [InlineData("Lightning Bolt", 1)]
    [InlineData("Divination", 2)] // its own two cards; no targets, none from the bibliophile
    public void Bibliophile_draws_one_per_target(string spell, int drawn)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Mountain"), 30)), Cards.DeckOf("B", (Cards.Basic("Forest"), 30)), new Greedy(), new Greedy(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        ObjectId Put(CardDefinition card, PlayerId owner, Zone zone)
        {
            var id = new ObjectId(game.State.NextObjectId);
            game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
            if (zone != Zone.Hand)
                game.MoveToZone(id, zone, owner);
            return id;
        }
        Put(Cards.Basic("Mountain"), P0, Zone.Battlefield);
        Put(Cards.Basic("Island"), P0, Zone.Battlefield);
        Put(Cards.Basic("Island"), P0, Zone.Battlefield);
        Put(Cards.Named("Voracious Bibliophile"), P0, Zone.Battlefield);
        Put(Cards.Vanilla("Bear", "{1}{G}", 2, 2), P1, Zone.Battlefield);
        Put(Cards.Vanilla("Bear", "{1}{G}", 2, 2), P1, Zone.Battlefield);
        var cast = Put(Cards.Named(spell), P0, Zone.Hand);
        int Hand() => game.State.Objects.Values.Count(x => x.Zone == Zone.Hand && x.Owner == P0);
        var before = Hand() - 1;

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == cast), P0);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        game.CheckStateAndTriggers();

        Assert.Equal(before + drawn, Hand());
    }
}
