namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Gix's Command, held whole with what it means.</summary>
/// <exampledoc>Gix's Command</exampledoc>
[WholeLine]
public class GixsCommandLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["• put two +1/+1 counters on up to one creature. it gains lifelink until end of turn"];

    public Ir.IrNode Means => new Ir.Mode(
        Steps(
            new Ir.PutCounters(
                new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature]), 1, true, Binding: "#1"),
                new("+1/+1", 2)),
            new Ir.Pump(new Ir.Reference("#1", "it"), Keywords: [new("Lifelink")], Duration: new Ir.UntilPhase(new("EndOfTurn")))));
}
