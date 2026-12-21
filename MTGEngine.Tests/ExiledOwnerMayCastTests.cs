namespace MTGEngine.Tests;

/// <summary>
/// Aerial Extortionist: "whenever this creature enters or deals combat damage to a player, exile up to one target nonland
/// permanent. for as long as that card remains exiled, its owner may cast it" and "whenever another player casts a spell from
/// anywhere other than their hand, draw a card".
/// </summary>
public sealed class ExiledOwnerMayCastTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Picker : IDecisionMaker
    {
        public ObjectId Pick;

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                YesNo => new DecisionResponse(Yes: true),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Where(x => x.IsObject && x.Object == Pick).Take(1)),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    [Fact]
    public void Owner_casts_the_exiled_card_back_and_the_extortionist_draws()
    {
        var us = new Picker();
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Mountain"), 30)), us, new Picker(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        ObjectId Put(CardDefinition card, PlayerId owner, Zone zone)
        {
            var id = new ObjectId(game.State.NextObjectId);
            game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
            if (zone != Zone.Hand)
                game.MoveToZone(id, zone, owner);
            return id;
        }
        void Settle()
        {
            game.CheckStateAndTriggers();
            while (game.State.Stack.Count > 0)
            {
                game.ResolveStack();
                game.CheckStateAndTriggers();
            }
        }
        int HandOf(PlayerId p) => game.State.Objects.Values.Count(x => x.Zone == Zone.Hand && x.Owner == p);
        for (var n = 0; n < 6; n++)
            Put(Cards.Basic("Plains"), P0, Zone.Battlefield);
        Put(Cards.Basic("Mountain"), P1, Zone.Battlefield);
        var splitter = Put(Cards.Named("Bonesplitter"), P1, Zone.Battlefield);
        var bird = Put(Cards.Named("Aerial Extortionist"), P0, Zone.Hand);

        us.Pick = splitter;
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == bird), P0);
        Settle();
        Assert.Equal(Zone.Exile, game.State.Object(splitter).Zone);
        // Only its owner may cast it.
        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == splitter);

        var before = HandOf(P0);
        game.Emit(new TurnBegan(2, P1));
        game.Emit(new StepBegan(Step.Main1, P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == splitter), P1);
        Settle();
        Assert.Equal(Zone.Battlefield, game.State.Object(splitter).Zone);
        Assert.Equal(before + 1, HandOf(P0));
    }
}
