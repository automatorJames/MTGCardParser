namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Historian's Wisdom, held whole with what it means.</summary>
/// <exampledoc>Historian's Wisdom</exampledoc>
[WholeLine]
public class HistoriansWisdomLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this aura enters, if enchanted permanent is a creature with the greatest power among creatures on the battlefield, draw a card"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        new Ir.Draw(You, 1),
        new Ir.IsKind(
            new Ir.ObjectSelector(Ir.Quantifier.Attached, new([Ir.ObjectKind.Permanent], [AttachedBy.Enchanted])),
            [CardType.Creature],
            Qualified: new(
                With: [
                    new Ir.HasExtreme(
                        "Power",
                        "Greatest",
                        new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Zone: new("Battlefield"))))])));
}
