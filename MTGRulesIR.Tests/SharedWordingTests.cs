namespace MTGRulesIR.Tests;

/// <summary>Wordings several cards share: what happens to a spell as it resolves, new targets, keywords one after another, friends and foes, modes for different players.</summary>
[Collection(nameof(GrammarCollection))]
public sealed class SharedWordingTests(GrammarFixture fixture)
{
    List<IrNode> Nodes(string text, string types = "Sorcery") => NodeWalker.Nodes(fixture.LowerAbility(text, types)).ToList();

    [Fact]
    public void Moved_as_it_resolves()
    {
        var replaced = Assert.Single(Nodes("whenever you cast an instant or sorcery spell that targets a creature you control, exile that card instead of putting it into your graveyard as it resolves. if you do, return it to your hand at the beginning of the next end step.", "Creature").OfType<Replacement>());
        Assert.Equal(["ResolvesIntoGraveyard"], Assert.IsType<ObjectEvent>(replaced.Would).Events);
        // What "if you do" says is done as it's exiled, not as the trigger resolves.
        Assert.IsType<Delayed>(Assert.IsType<Sequence>(replaced.Instead).Steps[1]);
    }

    [Fact]
    public void The_new_target()
    {
        var change = Assert.Single(Nodes("change the target of target spell that targets only a player. the new target must be a player.").OfType<ChangeTargets>());
        Assert.Equal(PlayerKind.AnyPlayer, Assert.IsType<PlayerSelector>(change.To).Kind);
    }

    [Fact]
    public void Each_keyword_it_has()
    {
        var shares = Assert.Single(Nodes("as long as a creature card with flying is in a graveyard, this creature has flying. the same is true for fear, first strike, and vigilance.", "Creature").OfType<SharesKeywords>());
        Assert.Equal(["Flying", "Fear", "FirstStrike", "Vigilance"], shares.Keywords);
    }

    [Fact]
    public void Friends_and_foes()
    {
        var nodes = Nodes("for each player, choose friend or foe. each friend returns a creature card from their graveyard to their hand. each foe sacrifices a creature of their choice.");
        Assert.Equal(2, nodes.OfType<ChoiceOf>().Count());
        Assert.Equal([PlayerKind.You, PlayerKind.EachOpponent], nodes.OfType<Sacrifice>().Select(x => Assert.IsType<PlayerSelector>(x.Player).Kind));
    }

    [Fact]
    public void Modes_for_different_players()
    {
        var modes = Assert.Single(Nodes("when this creature enters, choose one or both. each mode must target a different player.", "Creature").OfType<ChooseModes>());
        Assert.Equal(("OneOrBoth", true), (modes.Count, modes.DifferentPlayers));
    }

    /// <summary>"There's a creature or lesson card in your graveyard" keeps what kind of card.</summary>
    [Fact]
    public void A_card_of_a_kind_in_a_graveyard()
    {
        var there = Assert.Single(Nodes("draw a card if there's a creature or lesson card in your graveyard.").OfType<ThereAre>());
        Assert.NotNull(Assert.IsType<ObjectSelector>(there.Objects).Filter.With);
    }
}
