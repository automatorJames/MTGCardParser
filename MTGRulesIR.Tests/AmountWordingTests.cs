namespace MTGRulesIR.Tests;

/// <summary>Amounts: two unknowns at once, sizes set one by one, and what is counted by what happened to it.</summary>
[Collection(nameof(GrammarCollection))]
public sealed class AmountWordingTests(GrammarFixture fixture)
{
    T One<T>(string text, string types = "Creature") where T : class => Assert.Single(NodeWalker.Nodes(fixture.LowerAbility(text, types)).OfType<T>());

    [Fact]
    public void An_x_and_a_y()
    {
        var pump = One<Pump>("this creature gets +x/+y until end of turn, where x is the number of cards in your hand and y is the number of creatures you control.");
        Assert.Equal("Card", Assert.Single(NodeWalker.Nodes(pump.Power).OfType<ObjectSelector>()).Filter.Kinds[0].Value);
        Assert.Equal("Creature", Assert.Single(NodeWalker.Nodes(pump.Toughness).OfType<ObjectSelector>()).Filter.Kinds[0].Value);
    }

    /// <summary>The y's "its" is what the x was read of.</summary>
    [Fact]
    public void Its_toughness_is_the_cards()
    {
        var pump = One<Pump>("this creature gets +x/+y, where x is the exiled creature card's power and y is its toughness.");
        var (x, y) = (Assert.IsType<CharacteristicOf>(pump.Power), Assert.IsType<CharacteristicOf>(pump.Toughness));
        Assert.Equal(("Power", "Toughness"), (x.Characteristic, y.Characteristic));
        Assert.IsType<ObjectSelector>(y.Of);
        Assert.Equal("Card", Assert.Single(((ObjectSelector)x.Of).Filter.Kinds).Value);
    }

    [Fact]
    public void Power_and_toughness_each_by_itself() =>
        Assert.Equal(["Power", "Toughness"], NodeWalker.Nodes(fixture.LowerAbility("{this}'s power is equal to the number of cards in your hand and its toughness is equal to your life total.", "Creature")).OfType<SetStats>().Select(x => x.Which));

    [Theory]
    [InlineData("you gain life equal to the number of cards put into your graveyard from anywhere this turn.", "PutIntoAGraveyardFromAnywhere")]
    [InlineData("you gain life equal to the number of cards that were put into target player's graveyard from their library this turn.", "PutIntoAGraveyardFromLibrary")]
    [InlineData("you gain life equal to the number of artifacts that were put into graveyards from the battlefield this turn.", "PutIntoAGraveyardFromTheBattlefield")]
    public void What_was_put_into_a_graveyard(string text, string action) => Assert.Equal(action, One<ActedOn>(text, "Sorcery").Action);

    [Theory]
    [InlineData("target player loses life equal to the damage already dealt to that player this turn.")]
    [InlineData("you gain life equal to the amount of damage dealt to this creature this turn.")]
    public void Damage_already_dealt(string text) => Assert.Equal(("Damage", "Dealt", "ThisTurn"), One<DamageOrLifeTotal>(text) is var total ? (total.Unit, total.Change, total.When) : default);

    [Fact]
    public void Keywords_once_beside_a_bonus_for_each()
    {
        var pumps = NodeWalker.Nodes(fixture.LowerAbility("this creature gets +1/+0 for each creature you control and has vigilance and menace.", "Creature")).OfType<Pump>().ToList();
        Assert.Equal([true, false], pumps.Select(x => x.PerEach is not null));
        Assert.Equal(["Vigilance", "Menace"], pumps[1].Keywords.Select(x => x.Keyword));
    }

    [Theory]
    [InlineData("this creature deals damage equal to its power divided as you choose among any number of targets.", "AsYouChoose")]
    [InlineData("this creature deals damage equal to its power to you and any target.", null)]
    public void Damage_equal_to(string text, string divided)
    {
        var dealt = One<DealDamage>(text);
        Assert.Equal(divided, dealt.Divided);
        Assert.IsType<CharacteristicOf>(Assert.Single(dealt.Portions).Amount);
    }
}
