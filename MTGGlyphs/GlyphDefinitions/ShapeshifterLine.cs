namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Shapeshifter, held whole with what it means.</summary>
/// <exampledoc>Shapeshifter</exampledoc>
[WholeLine]
public class ShapeshifterLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => [Nib.This, "'s power is equal to the last chosen number and its toughness is equal to 7 minus that number"];

    // Power = last chosen number, toughness = 7 minus it.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.StaticAbility(new Ir.SetStats(ThisCard, "Power", new Ir.Special("ChosenNumber"))),
            new Ir.StaticAbility(
                new Ir.SetStats(ThisCard, "Toughness", new Ir.Arithmetic(7, "Minus", new Ir.Special("ChosenNumber"))))]);
}
