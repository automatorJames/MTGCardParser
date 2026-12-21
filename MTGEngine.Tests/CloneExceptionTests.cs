namespace MTGEngine.Tests;

/// <summary>
/// "You may have this creature enter as a copy of a creature an opponent controls, except it's a faerie shapeshifter in
/// addition to its other types and it has flying" (Malleable Impostor): both exceptions apply to the copy, the flying too.
/// </summary>
public sealed class CloneExceptionTests
{
    static readonly PlayerId P0 = new(0);

    sealed class EagerAgent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(1, targets.Min))),
                YesNo => new DecisionResponse(Yes: true),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static ObjectId Put(Game game, CardDefinition card, int player)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        game.MoveToZone(id, Zone.Battlefield, owner);
        return id;
    }

    [Fact]
    public void ImposterMechKeepsArtifactSubtypesButLosesCreatureTypesAndCanBeCrewed()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new EagerAgent(), new EagerAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        var model = Cards.Vanilla("Clockwork", "{4}", 4, 5, "Golem", "Food") with { Types = ["Artifact", "Creature"] };
        Put(game, model, 1);
        var mech = Put(game, Cards.Named("Imposter Mech"), 0);
        game.CheckStateAndTriggers();

        var copy = game.State.Object(mech).Card;
        Assert.Equal(model.Name, copy.Name);
        Assert.Equal("Artifact", Assert.Single(copy.Types));
        Assert.Contains("Food", copy.Subtypes);
        Assert.Contains("Vehicle", copy.Subtypes);
        Assert.DoesNotContain("Golem", copy.Subtypes);
        Assert.DoesNotContain(game.LegalActions(P0), a => a is ActivateAbility ability && ability.Source == mech);
        Put(game, Cards.Vanilla("Pilot", "{3}", 3, 3), 0);
        game.Take(Assert.Single(game.LegalActions(P0).OfType<ActivateAbility>(), a => a.Source == mech), P0);
        game.ResolveStack();
        var crewed = Characteristics.Of(game.State, game.State.Object(mech));
        Assert.Contains("Creature", crewed.Types);
        Assert.Equal(4, crewed.Power);
        Assert.Equal(5, crewed.Toughness);
    }

    [Fact]
    public void MyrkulMakesAnEnchantmentWithoutTheOriginalCreatureTypes()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new EagerAgent(), new EagerAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        Put(game, Cards.Named("Myrkul, Lord of Bones"), 0);
        var model = Cards.Vanilla("Spirit", "{3}", 2, 2, "Spirit", "Shrine") with { Types = ["Enchantment", "Creature"] };
        var other = Put(game, model, 1);
        game.MoveToZone(other, Zone.Graveyard);
        game.CheckStateAndTriggers();
        Assert.Empty(game.State.Stack);

        var own = Put(game, model, 0);
        game.MoveToZone(own, Zone.Graveyard);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(Zone.Exile, game.State.Object(own).Zone);
        var token = Assert.Single(game.BattlefieldOf(0), o => o.IsToken);
        Assert.Equal(model.Name, token.Card.Name);
        Assert.Equal("Enchantment", Assert.Single(token.Card.Types));
        Assert.Equal("Shrine", Assert.Single(token.Card.Subtypes));
    }

    [Fact]
    public void Malleable_impostor_copies_with_both_exceptions()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new EagerAgent(), new EagerAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        Put(game, Cards.Vanilla("Ox", "{1}{W}", 2, 4), 1);

        var impostor = Put(game, Cards.Named("Malleable Impostor"), 0);
        game.CheckStateAndTriggers();

        var traits = Characteristics.Of(game.State, game.State.Object(impostor));
        Assert.Equal(2, traits.Power);
        Assert.Equal(4, traits.Toughness);
        Assert.Contains("Faerie", traits.Subtypes);
        Assert.True(traits.HasKeyword("Flying"));
    }
}
