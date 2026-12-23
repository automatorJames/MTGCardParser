namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Velukan Dragon, held whole with what it means.</summary>
/// <exampledoc>Velukan Dragon</exampledoc>
[Fallback]
public class VelukanDragonRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["this creature gets +x/+0 until end of turn, where x is the result minus 1"];

    // Ebony Fly's roll and LastDieRoll, less one.
    public Ir.IrNode Means => new Ir.LetVariable(
        new Ir.Pump(ThisCard, new Ir.Variable("X"), 0, Duration: new Ir.UntilPhase(new("EndOfTurn"))),
        "X",
        new Ir.Arithmetic(new Ir.Special("LastDieRoll"), "Minus", 1));
}
