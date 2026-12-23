namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Deification, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Deification</exampledoc>
[Fallback]
public class DeificationRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["as this enchantment enters, choose a planeswalker type"];

    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.AsEventHappens(new Ir.ObjectEvent(ThisCard, ["Enters"]), new Ir.ChooseEffect(You, ["PlaneswalkerType"])));
}
