namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Druid of the Emerald Grove, held whole with what it means.</summary>
/// <exampledoc>Druid of the Emerald Grove</exampledoc>
[Fallback]
public class DruidOfTheEmeraldGroveRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["9 or less | put those cards into your hand, then shuffle"];

    // The lowest row.
    public Ir.IrNode Means => new Ir.DieResultRow(
        -99,
        9,
        Steps(new Ir.ChangeZone(new Ir.ObjectSelector(Ir.Quantifier.Those, new()), new("Hand", You)), new Ir.Shuffle(You)));
}
