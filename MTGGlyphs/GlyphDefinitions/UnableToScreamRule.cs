namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Unable to Scream, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Unable to Scream</exampledoc>
[Fallback]
public class UnableToScreamRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["as long as enchanted creature is face down, it can't be turned face up"];

    // Only a face-down permanent can be turned face up, so the condition is the rule's own.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.CantBeTurnedFaceUp(
            new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Enchanted]), Binding: "#1")));
}
