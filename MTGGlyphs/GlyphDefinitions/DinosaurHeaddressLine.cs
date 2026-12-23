namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Dinosaur Headdress, held whole with what it means.</summary>
/// <exampledoc>Dinosaur Headdress</exampledoc>
[WholeLine]
public class DinosaurHeaddressLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["as this equipment becomes attached to a creature, choose an exiled creature card used to craft this equipment"];

    // Chosen as it's attached.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            ThisCard,
            ["BecomesAttached"],
            Other: new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature]), Binding: "#2")),
        new Ir.ChooseEffect(
            You,
            From: [
                new Ir.ObjectSelector(
                    Ir.Quantifier.Any,
                    new(
                        [Ir.ObjectKind.Card],
                        [CardType.Creature],
                        With: [new Ir.Related(Ir.Relation.UsedToCraft, ThisCard)],
                        Zone: new("Exile")),
                    Binding: "#3")]));
}
