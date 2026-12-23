namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Avatar Aang, held whole with what it means.</summary>
/// <exampledoc>Avatar Aang // Aang, Master of Elements</exampledoc>
[WholeLine]
public class AvatarAangLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you waterbend, earthbend, firebend, or airbend, draw a card. then if you've done all four this turn, transform avatar aang"];

    // Draw a card whenever you bend; transform once you've done all four this turn.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PlayerEvent(You, "Bends"),
        Steps(
            new Ir.Draw(You, 1),
            new Ir.Conditional(
                new Ir.And(
                    [
                        new Ir.Happened(new Ir.PlayerEvent(You, "Waterbends"), "ThisTurn"),
                        new Ir.Happened(new Ir.PlayerEvent(You, "Earthbends"), "ThisTurn"),
                        new Ir.Happened(new Ir.PlayerEvent(You, "Firebends"), "ThisTurn"),
                        new Ir.Happened(new Ir.PlayerEvent(You, "Airbends"), "ThisTurn")]),
                new Ir.Transform(ThisCard))));
}
