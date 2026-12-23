namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Azra Bladeseeker, held whole with what it means.</summary>
/// <exampledoc>Azra Bladeseeker</exampledoc>
[Fallback]
public class AzraBladeseekerRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature enters, each player on your team may discard a card, then each player who discarded a card this way draws a card"];

    // When this creature enters, you may discard a card. if you do, draw a card.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        Steps(
            new Ir.Optional(new Ir.Discard(You, 1), You),
            new Ir.Conditional(new Ir.OutcomeCondition(You, "Did"), new Ir.Draw(You, 1))));
}
