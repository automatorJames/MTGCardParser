namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Sacrifice, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Sacrifice</exampledoc>
[Fallback]
public class SacrificeRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["as an additional cost to cast this spell,", Nib.This, "a creature"];

    public Ir.IrNode Means => new Ir.AdditionalCost(
        ThisCard,
        new Ir.ActionCost(new Ir.Sacrifice(You, new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature])))));
}
