namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Merry, Esquire of Rohan, held whole with what it means.</summary>
/// <exampledoc>Merry, Esquire of Rohan</exampledoc>
[Fallback]
public class MerryEsquireOfRohanRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you attack with merry and another legendary creature, draw a card"];

    // Merry attacks along with another legendary creature you control.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Attacks"]),
        new Ir.Draw(You, 1),
        new Ir.CountCondition(
            new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new([CardType.Creature], [CombatState.Attacking, Supertype.Legendary], YouControl),
                Other: true),
            Ir.Comparison.GreaterOrEqual,
            1));
}
