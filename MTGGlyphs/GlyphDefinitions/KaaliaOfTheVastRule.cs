namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Kaalia of the Vast, held whole with what it means.</summary>
/// <exampledoc>Kaalia of the Vast</exampledoc>
[Fallback]
public class KaaliaOfTheVastRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever kaalia attacks an opponent, you may put an angel, demon, or dragon creature card from your hand onto the battlefield tapped and attacking that opponent"];

    // Preeminent Captain's tapped-and-attacking put from hand, of an angel, demon or dragon, when Kaalia attacks the opponent (the only one).
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["AttacksAnOpponent"]),
        new Ir.Optional(
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Any,
                    new(
                        [Ir.ObjectKind.Card],
                        [CardType.Creature],
                        With: [new Ir.QualifierChoice([CreatureType.Angel, CreatureType.Demon, CreatureType.Dragon])],
                        Zone: new("Hand", You))),
                new("Battlefield"),
                true,
                States: ["Attacking"]),
            You));
}
