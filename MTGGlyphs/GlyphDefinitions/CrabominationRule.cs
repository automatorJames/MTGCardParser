namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Crabomination, held whole with what it means.</summary>
/// <exampledoc>Crabomination</exampledoc>
[Fallback]
public class CrabominationRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["emerge from artifact {5}{b}{b} (you may cast this spell by sacrificing an artifact and paying the emerge cost reduced by that artifact's mana value"];

    public Ir.IrNode Means => new Ir.KeywordLine([new("Emerge", Cost: new Ir.PayMana(["{5}", "{b}", "{b}"]), Parameter: "Artifact")]);
}
