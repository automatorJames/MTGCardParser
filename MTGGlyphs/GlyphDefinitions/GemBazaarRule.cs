namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Gem Bazaar, held whole with what it means.</summary>
/// <exampledoc>Gem Bazaar</exampledoc>
[Fallback]
public class GemBazaarRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when ", Nib.This, " comes into play, choose a random color"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        new Ir.ChooseEffect(You, ["Color"], AtRandom: true));
}
