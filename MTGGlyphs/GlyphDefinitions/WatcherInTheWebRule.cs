namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Watcher in the Web, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Watcher in the Web</exampledoc>
[Fallback]
public class WatcherInTheWebRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["this creature can block an additional seven creatures each combat"];

    public Ir.IrNode Means => new Ir.StaticAbility(new Ir.CanBlock(ThisCard, Count: "AnAdditionalSeven", Period: "EachCombat"));
}
