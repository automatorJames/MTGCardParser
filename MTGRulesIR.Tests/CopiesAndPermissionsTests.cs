namespace MTGRulesIR.Tests;

/// <summary>Copies read apart from what they differ in, and permissions read apart from what is paid.</summary>
[Collection(nameof(GrammarCollection))]
public sealed class CopiesAndPermissionsTests(GrammarFixture fixture)
{
    IReadOnlyList<IrNode> Nodes(string text)
    {
        var rules = fixture.Lower(text, "Creature");
        Assert.All(rules.Lines, x => Assert.Empty(x.Opaque));
        return [.. rules.Lines.SelectMany(x => x.Abilities).SelectMany(NodeWalker.Nodes)];
    }

    [Theory]
    [InlineData("it isn't legendary, is an artifact in addition to its other types, and has myriad", 3)]
    [InlineData("it's legendary and snow in addition to its other types and, if it's a creature, it enters with two additional +1/+1 counters on it and has changeling", 2)]
    [InlineData("it enters with an additional +1/+1 counter on it if it's a creature, it enters with an additional loyalty counter on it if it's a planeswalker, and it isn't legendary", 3)]
    [InlineData("it's an illusion in addition to its other types and it has \"when this creature becomes the target of a spell or ability, sacrifice it.\"", 2)]
    public void A_copy_differs_in_each_way_said(string ways, int count)
    {
        var copy = Assert.Single(Nodes($"you may have this creature enter as a copy of a permanent you control, except {ways}.".Replace(".\".", ".\"")).OfType<BecomeCopy>());
        Assert.Equal(count, copy.Exceptions.Count);
    }

    [Theory]
    [InlineData("by paying 1 life in addition to paying their other costs", typeof(PayLife))]
    [InlineData("by foraging in addition to paying their other costs", typeof(KeywordCost))]
    [InlineData("by paying {2}{b} and sacrificing a creature rather than paying their mana costs", typeof(CompoundCost))]
    public void What_is_paid_goes_with_the_permission(string paid, Type cost) =>
        Assert.IsType(cost, Assert.Single(Nodes($"you may cast creature spells from your graveyard {paid}.").OfType<MayPlayFrom>()).Using);

    [Fact]
    public void Once_each_turn()
    {
        var nodes = Nodes("once each turn, you may cast an artifact spell from the top of your library.");
        Assert.Null(Assert.Single(nodes.OfType<MayPlayFrom>()).Using);
        Assert.True(Assert.Single(nodes.OfType<ActivationLimits>()).ForCasting);
    }

    /// <summary>What is played gains it each time, not the first thing once.</summary>
    [Fact]
    public void What_is_played_this_way_gains() =>
        Assert.IsType<TriggeredAbility>(Assert.Single(Nodes("once during each of your turns, you may play a historic land or cast a historic permanent spell from your graveyard. if you do, it gains \"when this permanent leaves the battlefield, draw a card.\"").OfType<PlayedThisWayGains>()).Ability);

    [Theory]
    [InlineData("an artifact you controlled was destroyed this turn by a spell or ability an opponent controlled", "Destroyed")]
    [InlineData("an artifact spell you cast this turn was countered by a spell or ability an opponent controlled", "Countered")]
    [InlineData("you've been dealt damage by three or more creatures this turn", "SourceDealtDamageToYou")]
    [InlineData("an opponent had five or more cards put into their graveyard from anywhere this turn", "PutIntoZone")]
    public void What_happened_this_turn(string condition, string @event) =>
        Assert.Equal([@event], Assert.IsType<ObjectEvent>(Assert.Single(Nodes($"if {condition}, you may pay {{0}} rather than pay this spell's mana cost.").OfType<Happened>()).Event).Events);

    [Fact]
    public void Cards_of_any_of_several_sorts()
    {
        var choice = Assert.Single(Nodes("this creature gets +1/+1 for each card you own in your graveyard that's an instant card, a sorcery card, or a card that has an adventure.").OfType<QualifierChoice>());
        Assert.Equal(["Instant", "Sorcery", "Adventure"], choice.Options.Select(x => x.Quality));
    }

    [Theory]
    [InlineData("you own", PlayerKind.You)]
    [InlineData("an opponent owns", PlayerKind.AnyOpponent)]
    public void Whose_card_is_in_exile(string who, PlayerKind owner) =>
        Assert.Equal(owner, Assert.IsType<PlayerSelector>(Assert.IsType<ObjectSelector>(Assert.Single(Nodes($"this creature has flying as long as {who} a card in exile.").OfType<ThereAre>()).Objects).Filter.Controller.Player).Kind);

    [Theory]
    [InlineData("the first time you would create one or more tokens each turn, you may instead create that many tokens that are copies of enchanted permanent.", true)]
    [InlineData("if you would create one or more tokens, you may create that many treasure tokens instead.", false)]
    public void Tokens_in_the_place_of_tokens(string text, bool first)
    {
        var replaced = Assert.Single(Nodes(text).OfType<Replacement>());
        Assert.Equal(first, Assert.IsType<WouldHappen>(replaced.Would).While is Not);
        Assert.IsType<CreateTokens>(Assert.IsType<Optional>(Assert.IsType<Instead>(replaced.Instead).Effect).Effect);
    }
}
