namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Sarpadian Empires, Vol. VII, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Sarpadian Empires, Vol. VII</exampledoc>
[Fallback]
public class SarpadianEmpiresVolVIIRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["as this artifact enters, choose white citizen, blue camarid, black thrull, red goblin, or green saproling"];

    // Any color and any creature type may be chosen, not only the five printed pairs.
    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.AsEventHappens(
            new Ir.ObjectEvent(ThisCard, ["Enters"]),
            Steps(new Ir.ChooseEffect(You, ["Color"]), new Ir.ChooseEffect(You, ["CreatureType"]))));
}
