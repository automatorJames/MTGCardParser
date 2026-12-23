namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Tamiyo, Collector of Tales, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Tamiyo, Collector of Tales</exampledoc>
[Fallback]
public class TamiyoCollectorOfTalesRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["spells and abilities your opponents control can't cause you to discard cards or sacrifice permanents"];

    // Two standing rules about its controller: another player's spell or ability can't have them discard, or sacrifice.
    public Ir.IrNode Means => new Ir.StaticAbility(Steps(new Ir.PlayerCant(You, "BeMadeToDiscard"), new Ir.PlayerCant(You, "BeMadeToSacrifice")));
}
