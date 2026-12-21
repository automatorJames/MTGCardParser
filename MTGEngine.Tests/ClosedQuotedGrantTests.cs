namespace MTGEngine.Tests;

public sealed class ClosedQuotedGrantTests
{
    static readonly PlayerId You = new(0);
    static readonly PlayerId Opp = new(1);

    sealed class PickFirst : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets ask => DecisionResponse.Of([ask.Candidates[0]]),
            ChooseOne ask => DecisionResponse.Choose(0),
            _ => DecisionResponse.Pass
        };
    }

    [Fact]
    public void ToxicreneStripsLandAbilitiesAndGrantsAnyColorMana()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 20)),
            Cards.DeckOf("B", (Cards.Basic("Island"), 20)), new PickFirst(), handSize: 0);
        game.Emit(new StepBegan(Step.Main1, You));

        var toxicrene = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(toxicrene, Cards.Named("Toxicrene"), You, You, Zone.Battlefield)));
        var land = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(land, Cards.Named("Sol Ring") with { Name = "Test Land", Types = ["Land"], Subtypes = [] }, You, You, Zone.Battlefield)));

        var traits = Characteristics.Of(game.State, game.State.Object(land));
        // Original Sol Ring "{T}: Add {C}{C}" is gone; only Toxicrene's "{T}: Add one mana of any color" remains.
        var activated = traits.Abilities.OfType<ActivatedAbility>().ToList();
        var granted = Assert.Single(activated);
        var addMana = Assert.IsType<AddMana>(granted.Effect);
        Assert.Contains(addMana.Options, o => o is ManaChoice { Choice: "AnyColor" });

        // Negative case: a nonland artifact keeps its own ability.
        var ring = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(ring, Cards.Named("Sol Ring"), You, You, Zone.Battlefield)));
        var ringActivated = Assert.Single(Characteristics.Of(game.State, game.State.Object(ring)).Abilities.OfType<ActivatedAbility>());
        Assert.DoesNotContain(Assert.IsType<AddMana>(ringActivated.Effect).Options, o => o is ManaChoice { Choice: "AnyColor" });
    }

    [Fact]
    public void StiltManStealsNoncreatureNonlandAndPreventsSacrifice()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 20)),
            Cards.DeckOf("B", (Cards.Basic("Forest"), 20)), new PickFirst(), handSize: 0);
        game.Emit(new StepBegan(Step.CombatDamage, You));

        var stiltMan = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(stiltMan, Cards.Named("Stilt-Man, Towering Terror"), You, You, Zone.Battlefield)));
        var stolen = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(stolen, Cards.Named("Sol Ring"), Opp, Opp, Zone.Battlefield)));
        var ownArtifact = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(ownArtifact, Cards.Named("Sol Ring"), You, You, Zone.Battlefield)));

        game.DealDamage(stiltMan, TargetRef.Of(Opp), 3, combat: true);
        game.ResolveStack();

        // You control the opponent's Sol Ring and it can't be sacrificed.
        Assert.Equal(You, game.State.Object(stolen).Controller);
        Assert.True(Characteristics.Of(game.State, game.State.Object(stolen)).Cant("BeSacrificed"));

        // Negative case: your own Sol Ring is unaffected and can still be sacrificed.
        Assert.False(Characteristics.Of(game.State, game.State.Object(ownArtifact)).Cant("BeSacrificed"));
    }
}
