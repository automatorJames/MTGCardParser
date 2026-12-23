namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of The Upside Down, held whole with what it means.</summary>
/// <exampledoc>The Upside Down</exampledoc>
[WholeLine]
public class TheUpsideDownLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this land transforms into ", Nib.This, ", return target creature card from your graveyard to the battlefield"];

    // What it put onto the battlefield is watched from here.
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
