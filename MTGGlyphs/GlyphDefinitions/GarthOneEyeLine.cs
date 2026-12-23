namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Garth One-Eye, held whole with what it means.</summary>
/// <exampledoc>Garth One-Eye</exampledoc>
[WholeLine]
public class GarthOneEyeLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{t}: choose a card name that hasn't been chosen from among disenchant, braingeyser, terror, shivan dragon, regrowth, and black lotus. create a copy of the card with the chosen name. you may cast the copy. (you still pay its costs"];

    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.TapSelf()],
        new Ir.CastCopyOfNamedCard(["Disenchant", "Braingeyser", "Terror", "Shivan Dragon", "Regrowth", "Black Lotus"]));
}
