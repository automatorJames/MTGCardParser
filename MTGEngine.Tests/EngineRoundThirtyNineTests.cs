using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>The thirty-ninth engine round: losing a supertype or subtype ("no longer an equipment", "are no longer snow", a copy "except it isn't legendary").</summary>
public sealed class EngineRoundThirtyNineTests
{
    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield, ObjectId? attachTo = null)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner, attachTo: attachTo);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 20)), Cards.DeckOf("B", (Cards.Basic("Forest"), 20)), new GreedyAgent(attacks: false), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, new PlayerId(0)));
        return game;
    }

    [Fact]
    public void HauntedPlateMailStopsBeingAnEquipmentWhileAnimated()
    {
        var game = Started();
        var mail = Put(game, Cards.Named("Haunted Plate Mail"), 0);
        Assert.Contains("Equipment", Characteristics.Of(game.State, game.State.Object(mail)).Subtypes);

        // "{0}: until end of turn, this permanent becomes a 4/4 spirit artifact creature that's no longer an equipment. activate only if you control no creatures."
        var animate = game.LegalActions(new PlayerId(0)).OfType<ActivateAbility>().First(x => x.Source == mail);
        game.Take(animate, new PlayerId(0));
        game.ResolveStack();

        var traits = Characteristics.Of(game.State, game.State.Object(mail));
        Assert.True(traits.IsCreature);
        Assert.Equal(4, traits.Power);
        Assert.Contains("Spirit", traits.Subtypes);
        Assert.DoesNotContain("Equipment", traits.Subtypes);
    }

    [Fact]
    public void MeltingMakesLandsNoLongerSnow()
    {
        var game = Started();
        var snow = new CardDefinition("Snow-Covered Forest", ManaCost.Free, ["Basic", "Snow"], ["Land"], ["Forest"], null, null, null, [], [], []);
        var land = Put(game, snow, 1);
        Assert.Contains("Snow", Characteristics.Of(game.State, game.State.Object(land)).Supertypes);
        Assert.True(Filters.QualifierMatches(new Qualifier("Snow", Vocabulary: "Supertype"), game.State.Object(land), Characteristics.Of(game.State, game.State.Object(land)), null, game.State));

        Put(game, Cards.Named("Melting"), 0);

        var traits = Characteristics.Of(game.State, game.State.Object(land));
        Assert.DoesNotContain("Snow", traits.Supertypes);
        Assert.Contains("Basic", traits.Supertypes);
        Assert.False(Filters.QualifierMatches(new Qualifier("Snow", Vocabulary: "Supertype"), game.State.Object(land), traits, null, game.State));
    }

    [Fact]
    public void HelmOfTheHostCopiesTheEquippedCreatureExceptItIsntLegendary()
    {
        var game = Started();
        var legend = new CardDefinition("Legend", ManaCost.Parse("{2}{W}"), ["Legendary"], ["Creature"], ["Knight"], 3, 3, null, [], [], [Color.White]);
        var knight = Put(game, legend, 0);
        var helm = Put(game, Cards.Named("Helm of the Host"), 0, attachTo: knight);
        Assert.Equal(knight, game.State.Object(helm).AttachedTo);
        var trigger = Assert.Single(game.State.Object(helm).Card.Abilities.OfType<TriggeredAbility>());

        // "At the beginning of combat on your turn, create a token that's a copy of equipped creature, except the token isn't legendary and has haste."
        Interpreter.Execute(trigger.Effect, new EffectContext(game, new PlayerId(0), helm, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)));

        var token = Assert.Single(game.BattlefieldOf(0), x => x.Card.IsToken);
        var traits = Characteristics.Of(game.State, token);
        Assert.Equal("Legend", token.Card.Name);
        Assert.DoesNotContain("Legendary", traits.Supertypes);
        Assert.Contains("Legendary", Characteristics.Of(game.State, game.State.Object(knight)).Supertypes);
    }
}
