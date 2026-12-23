namespace MTGRulesIR.Tests;

/// <summary>One amount beside another, and how far apart they are (Rules.Chosen, Differences).</summary>
[Collection(nameof(GrammarCollection))]
public sealed class ComparisonTests(GrammarFixture fixture)
{
    T One<T>(string text, string types = "Creature") where T : class => Assert.Single(NodeWalker.Nodes(fixture.LowerAbility(text, types)).OfType<T>());

    [Theory]
    [InlineData("if that creature's power is greater than this creature's power, draw a card.", Comparison.Greater)]
    [InlineData("if its toughness was less than 1, draw a card.", Comparison.Less)]
    [InlineData("if it had power greater than this creature's power, draw a card.", Comparison.Greater)]
    [InlineData("if fewer than two cards were discarded this way, draw a card.", Comparison.Less)]
    public void Strictly_more_or_less(string text, Comparison comparison) => Assert.Equal(comparison, One<CompareCount>(text).Comparison);

    /// <summary>The difference is between what the condition compares, and not whatever two hands last differed by.</summary>
    [Theory]
    [InlineData("if the discovered card's mana value is less than 10, create a number of tapped treasure tokens equal to the difference.")]
    [InlineData("if fewer than two cards were discarded this way, you draw cards equal to the difference.")]
    public void The_difference_is_said_out(string text)
    {
        var line = fixture.LowerAbility(text, "Sorcery");
        var asked = Assert.Single(NodeWalker.Nodes(line).OfType<CompareCount>());
        var apart = Assert.Single(NodeWalker.Nodes(line).OfType<Arithmetic>());
        Assert.Equal(("Difference", asked.Threshold), (apart.Operator, apart.Right));
        Assert.DoesNotContain(NodeWalker.Nodes(line), x => x is Special { Kind: "TheDifference" });
    }

    [Fact]
    public void The_difference_between_two_of_its_characteristics()
    {
        var apart = One<Arithmetic>("you gain life equal to the difference between its power and toughness.", "Sorcery");
        Assert.Equal("Power", Assert.IsType<CharacteristicOf>(apart.Left).Characteristic);
        Assert.Equal("Toughness", Assert.IsType<CharacteristicOf>(apart.Right).Characteristic);
    }

    [Theory]
    [InlineData("destroy each creature with mana value of the chosen quality.", "OfTheChosenQuality", false)]
    [InlineData("each creature without mana value of the chosen quality enters tapped.", "OfTheChosenQuality", true)]
    [InlineData("destroy each creature with power of the chosen quality.", "PowerOfTheChosenQuality", false)]
    public void Of_the_chosen_quality(string text, string characteristic, bool negated)
    {
        var chosen = One<OfChosen>(text, "Enchantment");
        Assert.Equal((characteristic, negated), (chosen.Characteristic, chosen.Negated));
    }

    /// <summary>"If you do" is asked now, and what follows waits for the end step.</summary>
    [Fact]
    public void The_condition_is_asked_before_the_wait() =>
        Assert.IsType<Delayed>(One<Conditional>("if you do, draw a card at the beginning of the next end step.", "Sorcery").Then);

    [Fact]
    public void Exiled_now_and_returned_later()
    {
        var line = fixture.LowerAbility("exile this creature and return it to the battlefield under its owner's control at the beginning of the next end step.", "Sorcery");
        Assert.DoesNotContain(NodeWalker.Nodes(Assert.Single(NodeWalker.Nodes(line).OfType<Delayed>())), x => x is Exile);
        Assert.Contains(NodeWalker.Nodes(line), x => x is Exile);
    }

    /// <summary>The same sentence in the order the grammar reads (OtherWords).</summary>
    [Theory]
    [InlineData("it deals 5 damage instead if you control a wizard.", "if you control a wizard, it deals 5 damage instead.")]
    [InlineData("if you would flip a coin, instead flip two coins.", "if you would flip a coin, flip two coins instead.")]
    [InlineData("it also gets +1/+0 until end of turn.", "it gets +1/+0 until end of turn.")]
    [InlineData("he's a spirit in addition to his other types.", "it's a spirit in addition to its other types.")]
    [InlineData("until end of turn, exile her and return her to her owner's hand.", "until end of turn, exile it and return it to its owner's hand.")]
    [InlineData("equipped creature gets +1/+0, has \"whenever this creature attacks, draw a card,\" and is a cleric in addition to its other types.",
        "equipped creature gets +1/+0. equipped creature has \"whenever this creature attacks, draw a card.\" equipped creature is a cleric in addition to its other types.")]
    [InlineData("prevent all combat damage target creature would deal this turn.", "prevent all combat damage that would be dealt this turn by target creature.")]
    [InlineData("target creature becomes a treasure artifact with trample and loses all other card types and abilities.",
        "target creature loses all other abilities. it becomes a treasure artifact with trample.")]
    public void In_other_words(string text, string read) => Assert.Contains(read, OtherWords.Of(text));

    /// <summary>What the condition says of the target can't come before the target is named; and a sentence read as it stands has no other words.</summary>
    [Theory]
    [InlineData("counter target spell if it shares a color with a creature you control.")]
    [InlineData("you may also cast it.")]
    [InlineData("draw a card.")]
    public void No_other_words(string text) => Assert.Empty(OtherWords.Of(text));

    [Fact]
    public void No_extra_turns() =>
        Assert.Equal(("ExtraTurn", PlayerKind.EachOpponent), Assert.IsType<StaticAbility>(fixture.LowerAbility("if an opponent would begin an extra turn, that player skips that turn instead.", "Enchantment")).Effect is Skip skip
            ? (skip.Event, Assert.IsType<PlayerSelector>(skip.Player).Kind) : default);

    // A quoted ability read alone, and the sentence around it with another in its place (Quoted).
    Ability InTwoParts(string text) => Quoted.Read(text, part => fixture.LowerAbility(part, "Enchantment") is { } read && !NodeWalker.Nodes(read).Any(x => x is IOpaque) ? [read] : null) is [var only] ? only : null;

    [Fact]
    public void An_ability_in_quotes_is_given_by_the_sentence_around_it()
    {
        var granted = Assert.Single(NodeWalker.Nodes(InTwoParts("enchanted creature has \"when this creature dies, draw a card.\"")).OfType<GrantAbility>());
        Assert.IsType<TriggeredAbility>(granted.Ability);
        Assert.Null(granted.Alongside);
    }

    [Fact]
    public void A_keyword_in_quotes_is_a_keyword() =>
        Assert.Equal("BandsWithOtherLegendaryCreatures", Assert.Single(Assert.Single(NodeWalker.Nodes(InTwoParts("red creatures you control have \"bands with other legendary creatures.\"")).OfType<Pump>()).Keywords).Keyword);

    /// <summary>The first ability given says only the name of a keyword beside it, so one with an amount or a cost is a step of its own.</summary>
    [Fact]
    public void Keywords_with_an_amount_or_a_cost_keep_it_beside_an_ability()
    {
        var steps = Quoted.Granted(new Self(), [new SpellAbility(new Draw(new PlayerSelector(PlayerKind.You), new Fixed(1)))],
            [new KeywordInstance("Menace"), new KeywordInstance("Annihilator", new Fixed(1)), new KeywordInstance("Equip", Cost: new PayMana([]))]);
        Assert.Equal("Menace", Assert.Single(Assert.IsType<GrantAbility>(steps[0]).Alongside).Keyword);
        Assert.Equal("Annihilator", Assert.Single(Assert.IsType<Pump>(steps[1]).Keywords).Keyword);
        Assert.IsType<KeywordLine>(Assert.IsType<GrantAbility>(steps[2]).Ability);
    }

    [Fact]
    public void Once_in_each_of_your_turns_from_the_graveyard() =>
        Assert.Collection(Assert.Single(fixture.Lower("once during each of your turns, you may cast a creature spell from your graveyard.", "Enchantment").Lines).Abilities,
            x => Assert.IsType<MayPlayFrom>(Assert.IsType<StaticAbility>(x).Effect), x => Assert.IsType<ActivationLimits>(x));

    /// <summary>The sacrificed or attacking creatures' power, as "their total power" names them.</summary>
    [Fact]
    public void Their_total_power_is_those_creatures()
    {
        var total = One<TotalOf>("whenever you attack with one or more creatures, draw x cards, where x is their total power.");
        Assert.Equal("those creatures", Assert.IsType<Reference>(total.Of).Text);
    }

    [Theory]
    [InlineData("sacrifice any number of other creatures.")]
    [InlineData("exile any number of other creatures you control.")]
    public void Any_number_of_other_creatures_are_others(string text) =>
        Assert.Contains(NodeWalker.Nodes(fixture.LowerAbility(text, "Creature")).OfType<ObjectSelector>(), x => x.Other);

    /// <summary>A sentence after "x, then y" goes on from the trigger, and isn't an effect of its own.</summary>
    [Theory]
    [InlineData("whenever you attack with one or more zombies, draw that many cards, then discard that many cards. you gain that much life.")]
    [InlineData("whenever you attack with one or more creatures, exile the top x cards of your library, where x is their total power. you may play those cards this turn.")]
    public void The_next_sentence_is_the_triggers(string text) =>
        Assert.IsType<Sequence>(Assert.IsType<TriggeredAbility>(fixture.LowerAbility(text)).Effect);

    [Fact]
    public void Cards_they_own_are_that_players()
    {
        var counted = One<CountOf>("defending player loses 1 life for each card they own in exile.");
        Assert.Equal("they", Assert.IsType<Reference>(Assert.IsType<ObjectSelector>(counted.Of).Filter.Zone.Owner).Text);
    }

    [Fact]
    public void Opponents_told_apart_by_their_hands()
    {
        var counted = One<CountOf>("draw a card for each opponent who has more cards in hand than you.", "Sorcery");
        Assert.Contains(NodeWalker.Nodes(counted), x => x is HandSize);
    }

    [Fact]
    public void Doors_loyalty_and_different_powers()
    {
        Assert.NotNull(One<UnlockedDoors>("draw a card for each unlocked door among rooms you control.", "Sorcery"));
        Assert.Equal("Powers", One<DistinctCount>("draw a card for each different power among creatures you control.", "Sorcery").Aspect);
        Assert.Equal("Loyalty", One<CharacteristicOf>("draw cards equal to its loyalty.", "Sorcery").Characteristic);
    }
}
