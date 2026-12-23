namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Second City, held whole with what it means.</summary>
/// <exampledoc>Second City</exampledoc>
[WholeLine]
public class SecondCityLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{t}: add one mana of any color. spend this mana only to cast your second spell in a turn. when that mana is spent, create a deep dish pizza token. (it's a food artifact with \"{3}, {t}, sacrifice this token: you gain 3 life and draw a card"];

    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.ActivatedAbility(
                [new Ir.TapSelf()],
                Steps(
                    new Ir.AddMana([new Ir.ManaChoice(1, "AnyColor")]),
                    new Ir.ManaSpentRider(
                        new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Spell])),
                        new Ir.CreateTokens(
                            new Ir.TokenSpec(
                                ["Artifact"],
                                ["Food"],
                                Name: "Deep Dish Pizza",
                                Abilities: [
                                    new Ir.ActivatedAbility(
                                        [
                                            new Ir.PayMana(["{3}"]),
                                            new Ir.TapSelf(),
                                            new Ir.ActionCost(new Ir.Sacrifice(You, ThisCard))],
                                        Steps(new Ir.GainLife(You, 3), new Ir.Draw(You, 1)))]),
                            1),
                        true))),
            new Ir.StaticAbility(
                new Ir.ManaRestriction(
                    "OnlyFor",
                    [
                        new(
                            "Cast",
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Any,
                                new([Ir.ObjectKind.Spell], [SpellOrdinal.Second, SpellCountPeriod.EachTurn])))]))]);
}
