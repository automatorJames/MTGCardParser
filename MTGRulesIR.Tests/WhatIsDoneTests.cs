namespace MTGRulesIR.Tests;

/// <summary>What is done, to whom and by whom, with shapes of their own.</summary>
[Collection(nameof(GrammarCollection))]
public sealed class WhatIsDoneTests(GrammarFixture fixture)
{
    /// <summary>What the line does after "when this creature enters".</summary>
    Effect Does(string effect) => Assert.IsType<TriggeredAbility>(fixture.LowerAbility("when this creature enters, " + effect, "Creature")).Effect;

    T Find<T>(string effect) where T : IrNode => Assert.Single(NodeWalker.Nodes(Does(effect)).OfType<T>());

    [Theory]
    [InlineData("target player adds one mana of any color.")]
    [InlineData("each player adds {b}{r}{g}.")]
    [InlineData("choose a player. that player adds two mana of any one color they choose.")]
    public void Whose_mana_it_is(string effect) => Assert.IsType<AddMana>(Find<PlayerDoes>(effect).Effect);

    /// <summary>A land's own controller gets what a trigger on tapping it adds, which the engine knows.</summary>
    [Fact]
    public void Mana_added_as_a_land_is_tapped() =>
        Assert.IsType<AddMana>(Assert.IsType<TriggeredAbility>(fixture.LowerAbility("whenever a player taps an island for mana, that player adds an additional {u}.", "Enchantment")).Effect);

    [Theory]
    [InlineData("target player discards a card, then mills two cards, then draws three cards.", "TargetPlayer")]
    [InlineData("that player puts the cards in their hand on the bottom of their library, then draws that many cards.", null)]
    public void The_one_who_did_the_first_goes_on(string effect, string kind)
    {
        var drawer = Find<Draw>(effect).Player;
        Assert.Equal(kind, (drawer as PlayerSelector)?.Kind.ToString());
        Assert.Equal(kind is null ? "that player" : null, (drawer as Reference)?.Text);
    }

    /// <summary>"Choose … and copy it three times": chosen once.</summary>
    [Fact]
    public void Copied_three_times()
    {
        const string text = "choose an instant card exiled this way and copy it three times.";
        Assert.Equal(new Fixed(3), Find<CopySpell>(text).Times);
        Assert.Empty(NodeWalker.Nodes(Does(text)).OfType<ForEachOf>());
    }

    [Theory]
    [InlineData("distribute three +1/+1 counters among up to three target creatures.", "UpToThree")]
    [InlineData("distribute four +1/+1 counters among up to four target creatures.", "UpToFour")]
    public void Among_up_to_so_many(string effect, string range) => Assert.Equal(range, Find<DistributeCounters>(effect).Range);

    [Theory]
    [InlineData("return a land card or elf card from your graveyard to your hand.")]
    [InlineData("return a non-avatar creature card or a planeswalker card from your graveyard to your hand.")]
    public void A_card_of_either_kind(string effect) =>
        Assert.Equal(2, Assert.IsType<ObjectSelector>(Find<ChangeZone>(effect).Objects).Filter.With.OfType<QualifiedKind>().Count());

    [Fact]
    public void Kinds_that_are_spared()
    {
        var choice = Assert.Single(NodeWalker.Nodes(Does("destroy all creatures other than werewolves and wolves.")).OfType<QualifierChoice>());
        Assert.Equal((2, Connective.And, true), (choice.Options.Count, choice.Conjunction, choice.Options.All(x => x.Negated)));
    }

    /// <summary>Each is a use of its own, which is how paying asks.</summary>
    [Fact]
    public void Mana_for_one_kind_of_spell_or_another()
    {
        var ability = fixture.LowerAbility("spend this mana only to cast a creature spell of the chosen type or a legendary creature spell.", "Artifact");
        Assert.Equal(2, Assert.Single(NodeWalker.Nodes(ability).OfType<ManaRestriction>()).Uses.Count);
    }

    [Fact]
    public void Counters_removed_and_itself_exiled()
    {
        var ability = Assert.IsType<ActivatedAbility>(fixture.LowerAbility("remove x time counters from this artifact and exile it: draw a card.", "Artifact"));
        Assert.Equal([typeof(RemoveCounters), typeof(Exile)], ability.Costs.Select(x => Assert.IsType<ActionCost>(x).Action.GetType()));
    }

    [Fact]
    public void A_roll_with_something_added()
    {
        var roll = Find<RollDice>("roll a d20 and add the number of cards in your hand.");
        Assert.Equal((20, true), (roll.Faces, roll.Modifier is CountOf));
    }

    [Theory]
    [InlineData("search target player's library for x cards, where x is the number of swamps you control, and exile them.", false)]
    [InlineData("search target player's library for up to x cards, where x is the number of swamps you control, and exile them.", true)]
    public void A_library_searched_for_so_many(string effect, bool upTo)
    {
        var search = Find<SearchLibrary>(effect);
        var wanted = Assert.IsType<ObjectSelector>(Assert.Single(search.Wanted));
        Assert.Equal((upTo, true, true), (wanted.UpTo, wanted.Count is CountOf, search.Ending is Exile));
    }

    [Theory]
    [InlineData("destroy target aura attached to that creature.")]
    [InlineData("gain control of target equipment attached to that creature.")]
    public void What_is_attached_to_that_creature(string effect) =>
        Assert.Contains(NodeWalker.Nodes(Does(effect)).OfType<Related>(), x => x is { Relation: Relation.AttachedTo, To: Reference });
}
