namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Retriever Phoenix, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Retriever Phoenix</exampledoc>
[Fallback]
public class RetrieverPhoenixRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["as long as this card is in your graveyard, if you would learn, you may instead return this card to the battlefield"];

    // From the graveyard, it may return to the battlefield instead of you learning.
    public Ir.IrNode Means => new Ir.StaticAbility(new Ir.ReturnInsteadOfLearning(ThisCard));
}
