namespace MTGEngine.Tests;

/// <summary>
/// Jaws, Relentless Predator: "whenever a noncreature artifact is sacrificed or destroyed, jaws deals 1 damage to each opponent".
/// </summary>
public sealed class SacrificedOrDestroyedTriggerTests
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
                ChooseOne => DecisionResponse.Choose(0),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Where(x => x.IsObject && x.Object == Pick).Take(1).DefaultIfEmpty(targets.Candidates[0])),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    [Fact]
    public void Jaws_pings_for_noncreature_artifacts_sacrificed_or_destroyed()
    {
        var us = new Picker();
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 30)), Cards.DeckOf("B", (Cards.Basic("Forest"), 30)), us, new Picker(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        ObjectId Put(CardDefinition card, Zone zone)
        {
            var id = new ObjectId(game.State.NextObjectId);
            game.Emit(new ObjectCreated(new GameObject(id, card, P0, P0, Zone.Hand)));
            if (zone != Zone.Hand)
                game.MoveToZone(id, zone, P0);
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
        void Cast(ObjectId spell, ObjectId target)
        {
            us.Pick = target;
            game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
            Settle();
        }
        for (var n = 0; n < 4; n++)
            Put(Cards.Basic("Plains"), Zone.Battlefield);
        Put(Cards.Named("Jaws, Relentless Predator"), Zone.Battlefield);
        var lobelia = Put(Cards.Named("Lobelia, Defender of Bag End"), Zone.Battlefield);
        var thopter = Put(Cards.Named("Ornithopter"), Zone.Battlefield);
        var splitter = Put(Cards.Named("Bonesplitter"), Zone.Battlefield);
        var other = Put(Cards.Named("Bonesplitter"), Zone.Battlefield);
        var first = Put(Cards.Named("Disenchant"), Zone.Hand);
        var second = Put(Cards.Named("Disenchant"), Zone.Hand);
        game.Emit(new SummoningSicknessCleared(P0));

        // An artifact creature destroyed: no.
        Cast(first, thopter);
        Assert.Equal(Zone.Graveyard, game.State.Object(thopter).Zone);
        Assert.Equal(20, game.State.Player(P1).Life);

        // A noncreature artifact destroyed.
        Cast(second, splitter);
        Assert.Equal(19, game.State.Player(P1).Life);

        // A noncreature artifact sacrificed (Lobelia's cost).
        us.Pick = other;
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == lobelia), P0);
        Settle();
        Assert.Equal(Zone.Graveyard, game.State.Object(other).Zone);
        Assert.Equal(18, game.State.Player(P1).Life);
    }
}
