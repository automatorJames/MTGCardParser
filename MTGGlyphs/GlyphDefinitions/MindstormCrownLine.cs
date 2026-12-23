namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Mindstorm Crown, held whole with what it means.</summary>
/// <exampledoc>Mindstorm Crown</exampledoc>
[WholeLine]
public class MindstormCrownLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your upkeep, draw a card if you had no cards in hand at the beginning of this turn. if you had a card in hand, this artifact deals 1 damage to you"];

    // Draw if your hand was empty as the turn began; otherwise 1 damage to you.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("Upkeep", "Beginning", You)),
        new Ir.Conditional(
            new Ir.CompareCount(new Ir.Special("CardsInYourHandAtTurnStart"), Ir.Comparison.Equal, 0),
            new Ir.Draw(You, 1),
            new Ir.DealDamage(ThisCard, [new(1, You)])));
}
