namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Food Fight, held whole with what it means.</summary>
/// <exampledoc>Food Fight</exampledoc>
[WholeLine]
public class FoodFightLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["artifacts you control have \"{2}, sacrifice this artifact: it deals damage to any target equal to 1 plus the number of permanents named ", Nib.This, " you control"];

    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.GrantAbility(
            new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Artifact], Controller: YouControl)),
            new Ir.ActivatedAbility(
                [new Ir.PayMana(["{2}"]), new Ir.ActionCost(new Ir.Sacrifice(You, ThisCard))],
                new Ir.DealDamage(
                    ThisCard,
                    [
                        new(
                            new Ir.Arithmetic(
                                1,
                                "Plus",
                                new Ir.CountOf(
                                    new Ir.ObjectSelector(
                                        Ir.Quantifier.All,
                                        new([CardType.Permanent], Controller: YouControl, With: [new Ir.Named("Food Fight")])))),
                            new Ir.ObjectSelector(Ir.Quantifier.Target, new([Ir.ObjectKind.Any])))]))));
}
