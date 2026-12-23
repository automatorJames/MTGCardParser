namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Havengul Laboratory, held whole with what it means.</summary>
/// <exampledoc>Havengul Laboratory // Havengul Mystery</exampledoc>
[WholeLine]
public class HavengulLaboratoryLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this land transforms into havengul mystery, return target creature card from your graveyard to the battlefield"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Transforms"]),
        Steps(
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new([Ir.ObjectKind.Card], [CardType.Creature], Zone: new("Graveyard", You)),
                    Binding: "#1"),
                new("Battlefield")),
            new Ir.Delayed(
                new Ir.ObjectEvent(new Ir.Reference("#1", "that creature"), ["LeavesTheBattlefield"]),
                new Ir.Transform(ThisCard))));
}
