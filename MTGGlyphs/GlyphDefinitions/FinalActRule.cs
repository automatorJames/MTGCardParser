namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Final Act, held whole with what it means.</summary>
/// <exampledoc>Final Act</exampledoc>
[Fallback]
public class FinalActRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["• each opponent loses all counters"];

    // As Suncleanser.
    public Ir.IrNode Means => new Ir.Mode(new Ir.RemoveCounters(Player(Ir.PlayerKind.EachOpponent), new(null, new Ir.Special("All"))));
}
