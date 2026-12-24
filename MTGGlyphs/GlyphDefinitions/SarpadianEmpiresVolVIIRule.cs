namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Sarpadian Empires, Vol. VII, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Sarpadian Empires, Vol. VII</exampledoc>
[Fallback]
public class SarpadianEmpiresVolVIIRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["as this artifact enters, choose white citizen, blue camarid, black thrull, red goblin, or green saproling"];

    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.AsEventHappens(
            new Ir.ObjectEvent(ThisCard, ["Enters"]),
            new Ir.ChooseOption(
                You,
                [
                    new("White Citizen", "ColorAndCreatureType"),
                    new("Blue Camarid", "ColorAndCreatureType"),
                    new("Black Thrull", "ColorAndCreatureType"),
                    new("Red Goblin", "ColorAndCreatureType"),
                    new("Green Saproling", "ColorAndCreatureType")])));
}
