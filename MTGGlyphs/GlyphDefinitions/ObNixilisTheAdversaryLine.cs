namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Ob Nixilis, the Adversary, held whole with what it means.</summary>
/// <exampledoc>Ob Nixilis, the Adversary</exampledoc>
[WholeLine]
public class ObNixilisTheAdversaryLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["casualty x. the copy isn't legendary and has starting loyalty x. (as you cast this spell, you may sacrifice a creature with power x. when you do, copy this spell. the copy becomes a token"];

    // Casualty X; the copy isn't legendary and has starting loyalty X.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.KeywordLine([new("Casualty", new Ir.Variable("X"))]),
            new Ir.EffectLine(new Ir.CasualtyCopy(true, new Ir.Variable("X")))]);
}
