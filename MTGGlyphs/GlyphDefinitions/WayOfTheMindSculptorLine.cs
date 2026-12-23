namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Way of the Mind Sculptor, held whole with what it means.</summary>
/// <exampledoc>Way of the Mind Sculptor</exampledoc>
[WholeLine]
public class WayOfTheMindSculptorLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you activate a loyalty ability, if you removed two or more loyalty counters to activate it, draw a card"];

    // Draws a card whenever you activate a loyalty ability removing two or more loyalty counters.
    public Ir.IrNode Means => new Ir.TriggeredAbility(new Ir.PlayerEvent(You, "ActivatesLoyaltyAbilityRemovingTwoOrMore"), new Ir.Draw(You, 1));
}
