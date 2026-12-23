namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Quantum Reduction, held whole with what it means.</summary>
/// <exampledoc>Quantum Reduction</exampledoc>
[Fallback]
public class QuantumReductionRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you may cast this spell as though it had flash if it's cast using teamwork"];

    public Ir.IrNode Means => new Ir.EffectLine(
        new Ir.Conditional(new Ir.WasCastWith(ThisCard, "Teamwork"), new Ir.Optional(new Ir.CastAsThoughFlash(ThisCard), You)));
}
