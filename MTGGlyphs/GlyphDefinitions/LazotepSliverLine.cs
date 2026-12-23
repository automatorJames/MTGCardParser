namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Lazotep Sliver, held whole with what it means.</summary>
/// <exampledoc>Lazotep Sliver</exampledoc>
[WholeLine]
public class LazotepSliverLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a nontoken sliver you control dies, amass slivers 2. (put two +1/+1 counters on an army you control. it's also a sliver. if you don't control an army, create a 0/0 black sliver army creature token first"];

    // Amass slivers 2.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([CreatureType.Sliver], [Not(TokenWord.Token)], YouControl)),
            ["Dies"]),
        new Ir.KeywordAction([new("Amass", 2, Parameter: "Slivers")]));
}
