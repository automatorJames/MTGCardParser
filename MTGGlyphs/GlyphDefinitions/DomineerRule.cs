namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Domineer, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Domineer</exampledoc>
[Fallback]
public class DomineerRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you control enchanted artifact creature"];

    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.GainControl(
            You,
            new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [CardType.Artifact, AttachedBy.Enchanted]))));
}
