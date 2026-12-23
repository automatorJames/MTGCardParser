namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Archivist of Gondor, held whole with what it means.</summary>
/// <exampledoc>Archivist of Gondor</exampledoc>
[Fallback]
public class ArchivistOfGondorRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of the monarch's end step, that player draws a card"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("EndStep", "Beginning", Player(Ir.PlayerKind.Monarch))),
        new Ir.Draw(Player(Ir.PlayerKind.ThatPlayer), 1));
}
