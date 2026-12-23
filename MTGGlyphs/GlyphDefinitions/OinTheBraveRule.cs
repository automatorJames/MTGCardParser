namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Óin the Brave, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Óin the Brave</exampledoc>
[Fallback]
public class OinTheBraveRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["as long as you have an enduring story, óin gets +1/+0 and has haste"];

    // Static +1/+0 and haste while you have an enduring story.
    public Ir.IrNode Means => new Ir.StaticAbility(new Ir.Pump(ThisCard, 1, 0, [new("Haste")]), new Ir.HasDesignation(You, "EnduringStory"));
}
