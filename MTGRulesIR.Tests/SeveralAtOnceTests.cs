namespace MTGRulesIR.Tests;

/// <summary>Sentences about several things at once and that say several things of one: Coordinated and OneAtATime.</summary>
[Collection(nameof(GrammarCollection))]
public sealed class SeveralAtOnceTests(GrammarFixture fixture)
{
    List<IrNode> Nodes(string text, string types = "Sorcery") => fixture.Lower(text, types).Lines.SelectMany(x => x.Abilities).SelectMany(NodeWalker.Nodes).ToList();

    [Fact]
    public void One_target_of_either_kind()
    {
        var target = Assert.Single(Nodes("exile target spirit, creature with disturb, or enchantment.").OfType<Union>());
        Assert.Equal((Connective.Or, 3), (target.Conjunction, target.Members.Count));
        Assert.All(target.Members, x => Assert.Equal(Quantifier.Target, Assert.IsType<ObjectSelector>(x).Quantifier));
    }

    [Fact]
    public void The_same_target_of_both_effects()
    {
        var targets = Nodes("target enchanted creature or enchantment creature you control gets +1/+1 and gains trample until end of turn.").OfType<Union>().ToList();
        Assert.Equal(2, targets.Count);
        Assert.NotNull(Assert.Single(targets.SelectMany(x => x.Members).OfType<ObjectSelector>().Select(x => x.Binding).Distinct()));
    }

    [Fact]
    public void All_of_both_kinds() =>
        Assert.Equal(Connective.And, Assert.Single(Nodes("creatures you control that are enchanted or equipped have double strike.", "Creature").OfType<Union>()).Conjunction);

    [Fact]
    public void Either_condition() =>
        Assert.Equal(2, Assert.Single(Nodes("as long as equipped creature is a human or an angel, it has vigilance.", "Artifact").OfType<Or>()).Conditions.Count);

    /// <summary>What isn't said of each thing isn't given to each: the first word may be both's, and what is attacked is no thing that is pumped.</summary>
    [Theory]
    [InlineData("whenever one or more creatures attack, you may pay {1}{r}. if you do, creatures attacking your opponents and/or planeswalkers they control get +2/+0 until end of turn.")]
    [InlineData("whenever this creature attacks, target red instant or sorcery spell card you own gains flying until end of turn.")]
    public void Left_alone(string text) => Assert.Empty(Nodes(text, "Enchantment").OfType<Union>());

    [Fact]
    public void Each_keyword_with_its_condition()
    {
        var statics = Nodes("equipped creature has lifelink if you control a cleric, deathtouch if you control a rogue, haste if you control a warrior, and flying if you control a wizard.", "Artifact").OfType<StaticAbility>().ToList();
        Assert.Equal(["Lifelink", "Deathtouch", "Haste", "Flying"], statics.Select(x => Assert.Single(Assert.IsType<Pump>(x.Effect).Keywords).Keyword));
        Assert.All(statics, x => Assert.IsType<Controls>(x.While));
    }

    /// <summary>Whole phrases about the abilities of other things, and about who is chosen or whose it becomes.</summary>
    [Fact]
    public void Abilities_of_other_things()
    {
        var had = Assert.Single(Nodes("this creature has all activated abilities of all cards in exile with brain counters on them.", "Creature").OfType<GainAbilitiesOf>());
        Assert.Equal(("Activated", Quantifier.All), (had.Category, Assert.IsType<ObjectSelector>(had.From).Quantifier));
        Assert.Contains("UnderAnOpponentsControl", Nodes("this enchantment enters under the control of an opponent of your choice.", "Enchantment").OfType<EntersBattlefield>().SelectMany(x => x.States ?? []));
        Assert.Equal("instant or sorcery", Nodes("splice onto instant or sorcery {2}{u}", "Instant").OfType<KeywordLine>().SelectMany(x => x.Keywords).Single().Parameter);
    }

    /// <summary>What is said of permanents and of the cards elsewhere, and what has flash.</summary>
    [Fact]
    public void Elsewhere_and_at_any_time()
    {
        Assert.Single(Nodes("lands you control and land cards you own that aren't on the battlefield are deserts in addition to their other types.", "Creature").OfType<SameIsTrueFor>());
        Assert.IsType<ActionCost>(Assert.Single(Nodes("you may cast this spell as though it had flash if you behold a dragon as an additional cost to cast it.", "Instant").OfType<CastAsThoughFlash>()).ExtraCost);
        Assert.Equal("Black/Red", Assert.Single(Nodes("spend only black and/or red mana on x.").OfType<XManaOnly>()).Color);
    }

    /// <summary>Tokens called by a card's name, creatures that must attack when their turn comes, and what else is to be paid.</summary>
    [Fact]
    public void Named_tokens_attacks_to_come_and_costs()
    {
        var token = Assert.Single(Nodes("create ten scryb sprites tokens. (they're {g} 1/1 faerie creatures with flying.)").OfType<TokenSpec>());
        Assert.Equal(("scryb sprites", "{G}", "Faerie"), (token.Name, token.ManaCost, Assert.Single(token.Subtypes)));
        Assert.Equal(["AttackYou"], Assert.Single(Nodes("during target player's next turn, creatures that player controls attack you if able.").OfType<MustCombat>()).Actions);
        Assert.IsType<PayLife>(Assert.Single(Nodes("spells your opponents cast that target this creature cost an additional 3 life to cast.", "Creature").OfType<AdditionalCost>()).Cost);
        Assert.IsType<ActionCost>(Assert.Single(Nodes("activated abilities of nontoken rebels cost an additional \"sacrifice a land\" to activate.", "Enchantment").OfType<CostModification>()).ExtraCost);
    }

    /// <summary>Reminder text that isn't read doesn't hold back the line, but what stands inside a sentence is no reminder.</summary>
    [Fact]
    public void Read_without_its_reminder()
    {
        Assert.IsType<PayManaCostOf>(Assert.Single(Nodes("each creature card in your graveyard has scavenge. the scavenge cost is equal to its mana cost. (exile a creature card from your graveyard and pay its mana cost: put a number of +1/+1 counters equal to that card's power on target creature. scavenge only as a sorcery.)", "Creature").OfType<Pump>()).Keywords.Single().Cost);
        Assert.Equal("artifact creatures", Assert.Single(Nodes("affinity for artifact creatures (this spell costs {1} less to cast for each artifact creature you control.)", "Creature").OfType<KeywordLine>()).Keywords.Single().Parameter);
        Assert.NotEmpty(Nodes("the first instant or sorcery spell you cast each turn costs {u} (or {1}) less to cast for each land you control with a flood counter on it.", "Creature").OfType<OpaqueAbility>());
    }
}
