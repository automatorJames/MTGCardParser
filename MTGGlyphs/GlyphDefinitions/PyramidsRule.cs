namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Pyramids, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Pyramids</exampledoc>
[Fallback]
public class PyramidsRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["• the next time target land would be destroyed this turn, remove all damage marked on it instead"];

    // A one-turn shield: the land's next destruction removes its damage instead.
    public Ir.IrNode Means => new Ir.Mode(new Ir.DestructionRemovesDamage(new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Land]))));
}
