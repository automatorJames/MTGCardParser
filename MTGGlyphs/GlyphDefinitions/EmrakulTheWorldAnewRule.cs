namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Emrakul, the World Anew, held whole with what it means.</summary>
/// <exampledoc>Emrakul, the World Anew</exampledoc>
[Fallback]
public class EmrakulTheWorldAnewRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["madness—pay six {c}"];

    public Ir.IrNode Means => new Ir.KeywordLine([new("Madness", Cost: new Ir.PayMana(["{c}", "{c}", "{c}", "{c}", "{c}", "{c}"]))]);
}
