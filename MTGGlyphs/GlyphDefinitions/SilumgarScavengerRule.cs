namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Silumgar Scavenger, held whole with what it means.</summary>
/// <exampledoc>Silumgar Scavenger</exampledoc>
[Fallback]
public class SilumgarScavengerRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["it gains haste until end of turn if it exploited that creature"];

    public Ir.IrNode Means => new Ir.Conditional(
        new Ir.ObjectIs(new Ir.Reference("#1", "it"), [new("ExploitedByThis", "CardHistory")], Tense: "Was"),
        new Ir.Pump(ThisCard, Keywords: [new("Haste")], Duration: new Ir.UntilPhase(new("EndOfTurn"))));
}
