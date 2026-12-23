namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Struggle for Project Purity, held whole with what it means.</summary>
/// <exampledoc>Struggle for Project Purity</exampledoc>
[WholeLine]
public class StruggleForProjectPurityLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["• brotherhood — at the beginning of your upkeep, each opponent draws a card. you draw a card for each card drawn this way"];

    // As the Sieges.
    public Ir.IrNode Means => new Ir.Mode(
        new Ir.Delayed(
            new Ir.PhaseEvent(new("Upkeep", "Beginning", You)),
            Steps(new Ir.Draw(Player(Ir.PlayerKind.EachOpponent), 1), new Ir.Draw(You, new Ir.Special("ThatMany")))));
}
