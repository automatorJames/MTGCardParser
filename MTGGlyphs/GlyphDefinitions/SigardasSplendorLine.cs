namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Sigarda's Splendor, held whole with what it means.</summary>
/// <exampledoc>Sigarda's Splendor</exampledoc>
[WholeLine]
public class SigardasSplendorLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your upkeep, draw a card if your life total is greater than or equal to the last noted life total for this enchantment. then note your life total"];

    // Draw if your life is at least the noted total, then note it again.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("Upkeep", "Beginning", You)),
        Steps(
            new Ir.Conditional(
                new Ir.CompareCount(new Ir.LifeTotal(You), Ir.Comparison.GreaterOrEqual, new Ir.Special("ChosenNumber")),
                new Ir.Draw(You, 1)),
            new Ir.NoteNumber(new Ir.LifeTotal(You))));
}
