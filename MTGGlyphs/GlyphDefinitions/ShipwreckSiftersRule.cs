namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Shipwreck Sifters, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Shipwreck Sifters</exampledoc>
[Fallback]
public class ShipwreckSiftersRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you discard a spirit card or a card with disturb, put a +1/+1 counter on this creature"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.EffectEvent(
            new Ir.Discard(
                You,
                1,
                new([Ir.ObjectKind.Card], With: [new Ir.QualifierChoice([CreatureType.Spirit, Keyword.Disturb])]))),
        new Ir.PutCounters(ThisCard, new("+1/+1", 1)));
}
