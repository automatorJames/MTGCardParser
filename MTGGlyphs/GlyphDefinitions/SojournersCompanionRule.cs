namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Sojourner's Companion, held whole with what it means.</summary>
/// <exampledoc>Sojourner's Companion</exampledoc>
[Fallback]
public class SojournersCompanionRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["artifact landcycling {2} ({2}, discard this card: search your library for an artifact land card, reveal it, put it into your hand, then shuffle"];

    public Ir.IrNode Means => new Ir.KeywordLine([new("Typecycling", Cost: new Ir.PayMana(["{2}"]), Parameter: "artifact land")]);
}
