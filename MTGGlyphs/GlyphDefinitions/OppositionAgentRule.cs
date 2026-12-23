namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Opposition Agent, held whole with what it means.</summary>
/// <exampledoc>Opposition Agent</exampledoc>
[Fallback]
public class OppositionAgentRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you control your opponents while they're searching their libraries"];

    public Ir.IrNode Means => new Ir.StaticAbility(new Ir.ControlsOpponentsSearches());
}
