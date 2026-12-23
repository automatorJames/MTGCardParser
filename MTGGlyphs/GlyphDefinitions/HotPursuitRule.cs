namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Hot Pursuit, held whole with what it means.</summary>
/// <exampledoc>Hot Pursuit</exampledoc>
[Fallback]
public class HotPursuitRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["as long as this enchantment remains on the battlefield, that creature is also goaded"];

    public Ir.IrNode Means => new Ir.KeywordAction([new("Goad", Parameter: "WhileThisRemains")], Objects: new Ir.Reference("#2", "it"));
}
