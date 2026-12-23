namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Seven of Nine, held whole with what it means.</summary>
/// <exampledoc>Seven of Nine</exampledoc>
[WholeLine]
public class SevenOfNineLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you face a dilemma, draw a card. (you face a dilemma as you choose one or more modes for a spell or ability"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(new Ir.PlayerEvent(You, "FacesADilemma"), new Ir.Draw(You, 1));
}
