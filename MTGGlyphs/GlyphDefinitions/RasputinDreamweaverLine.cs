namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Rasputin Dreamweaver, held whole with what it means.</summary>
/// <exampledoc>Rasputin Dreamweaver</exampledoc>
[WholeLine]
public class RasputinDreamweaverLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your upkeep, if rasputin started the turn untapped, put a dream counter on it"];

    // Intervening if: untapped as the turn began.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("Upkeep", "Beginning", You)),
        new Ir.PutCounters(ThisCard, new("dream", 1)),
        new Ir.StartedTheTurnUntapped(ThisCard));
}
