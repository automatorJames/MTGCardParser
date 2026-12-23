namespace MTGRulesIR.Tests;

/// <summary>What the parts of a sentence belong to, and which sentences are one ability's.</summary>
[Collection(nameof(GrammarCollection))]
public sealed class SaidInTheSameBreathTests(GrammarFixture fixture)
{
    IReadOnlyList<Ability> Line(string text, string type) => Assert.Single(fixture.Lower(text, type).Lines).Abilities;

    IEnumerable<T> All<T>(string text, string type = "Creature") => Line(text, type).SelectMany(NodeWalker.Nodes).OfType<T>();

    [Theory]
    [InlineData("whenever you attack a player with one or more equipped creatures, draw a card.", 1)]
    [InlineData("whenever you attack with one or more equipped creatures, draw a card.", 0)]
    public void Attacking_a_player(string text, int said) => Assert.Equal(said, All<InCombatWith>(text).Count());

    [Fact]
    public void Exiled_from_a_graveyard_with_a_counter()
    {
        var exile = Assert.Single(All<Exile>("at the beginning of your end step, exile up to one target legendary creature card from a graveyard with a memory counter on it."));
        Assert.Equal(("memory", null), (exile.WithCounters.Kind, Assert.IsType<ObjectSelector>(exile.Objects).Filter.With));
    }

    [Fact]
    public void Either_an_artifact_or_an_enchantment()
    {
        var filter = Assert.IsType<ObjectSelector>(Assert.Single(All<ChangeZone>("return target artifact or non-aura enchantment card from your graveyard to the battlefield.", "Sorcery")).Objects).Filter;
        Assert.Equal(["Artifact", "Enchantment"], Assert.Single(filter.With.OfType<QualifierChoice>()).Options.Select(x => x.Quality));
        Assert.Equal(("Aura", true), (Assert.Single(filter.Qualifiers).Quality, filter.Qualifiers[0].Negated));
    }

    [Fact]
    public void Not_what_the_condition_counts() =>
        Assert.IsType<Self>(Assert.Single(All<PutCounters>("whenever this creature attacks while you don't control another dinosaur, put a stun counter on it.")).Objects);

    [Theory]
    [InlineData("during your turn, you may play cards from your graveyard.")]
    [InlineData("during your turn, you may play cards exiled with this creature.")]
    [InlineData("during your turn, if an opponent lost life this turn, you may play lands and cast spells from among cards exiled with this creature.")]
    public void A_permission_that_stands(string text) =>
        Assert.IsType<DuringPhase>(Assert.IsType<MayPlayFrom>(Assert.IsType<StaticAbility>(Assert.Single(Line(text, "Creature"))).Effect).Duration);

    [Theory]
    [InlineData("[+1]: add {r} or {g}. creature spells you cast this turn can't be countered.", "Planeswalker")]
    [InlineData("{t}: tap another target nonland permanent. its activated abilities can't be activated for as long as it remains tapped.", "Artifact")]
    public void The_ability_goes_on(string text, string type) => Assert.Single(Line(text, type));

    [Fact]
    public void The_controller_of_each_one()
    {
        var whose = All<PlayerSelector>("for each player, destroy up to one target creature that player controls. for each creature destroyed this way, its controller creates a treasure token.", "Sorcery")
            .First(x => x.Kind == PlayerKind.ControllerOf);
        Assert.Null(Assert.IsType<Reference>(whose.Of).Binding);
    }
}
