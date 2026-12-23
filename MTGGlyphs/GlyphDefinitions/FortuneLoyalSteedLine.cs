namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Fortune, Loyal Steed, held whole with what it means.</summary>
/// <exampledoc>Fortune, Loyal Steed</exampledoc>
[WholeLine]
public class FortuneLoyalSteedLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever fortune attacks while saddled, at end of combat, exile it and up to one creature that saddled it this turn, then return those cards to the battlefield under their owner's control"];

    // At end of combat, flickers itself and up to one creature that saddled it.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Attacks"], While: new Ir.ObjectIs(ThisCard, [PermanentDesignation.Saddled])),
        new Ir.Delayed(
            new Ir.PhaseEvent(new("EndOfCombatStep", "End")),
            Steps(
                new Ir.Exile(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new(
                            [CardType.Creature],
                            With: [new Ir.Satisfying(new Ir.Happened(new Ir.ObjectEvent(null, ["SaddlesAMount"]), "ThisTurn"))]),
                        1,
                        true,
                        Binding: "#7")),
                new Ir.Exile(ThisCard),
                new Ir.ChangeZone(
                    new Ir.Reference("#7", "that creature", "creature"),
                    new("Battlefield"),
                    UnderControlOf: new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference(null, "its"))),
                new Ir.ChangeZone(
                    ThisCard,
                    new("Battlefield"),
                    UnderControlOf: new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference(null, "its"))))));
}
