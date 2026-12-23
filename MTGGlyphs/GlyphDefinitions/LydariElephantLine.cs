namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Lydari Elephant, held whole with what it means.</summary>
/// <exampledoc>Lydari Elephant</exampledoc>
[WholeLine]
public class LydariElephantLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["as ", Nib.This, " enters, choose two numbers from 3 to 7 at random. ", Nib.This, "'s power is equal to the first number chosen and its toughness equal to the second number chosen"];

    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.EntersBattlefield(ThisCard, With: [new Ir.Animate(ThisCard, new Ir.RandomNumber(3, 7), new Ir.RandomNumber(3, 7))]));
}
