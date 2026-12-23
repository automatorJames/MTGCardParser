namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Tui and La, Moon and Ocean, held whole with what it means.</summary>
/// <exampledoc>Tui and La, Moon and Ocean</exampledoc>
[Fallback]
public class TuiAndLaMoonAndOceanRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever tui and la become untapped, put a +1/+1 counter on them"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(new Ir.ObjectEvent(ThisCard, ["BecomesUntapped"]), new Ir.PutCounters(ThisCard, new("+1/+1", 1)));
}
