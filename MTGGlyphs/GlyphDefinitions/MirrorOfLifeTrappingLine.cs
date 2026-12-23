namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Mirror of Life Trapping, held whole with what it means.</summary>
/// <exampledoc>Mirror of Life Trapping</exampledoc>
[WholeLine]
public class MirrorOfLifeTrappingLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a creature enters, if it was cast, exile it, then return all other permanent cards exiled with this artifact to the battlefield under their owners' control"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature]), Binding: "#1"),
            ["EntersTheBattlefield"]),
        new Ir.Conditional(
            new Ir.WasCast(new Ir.Reference("#1", "it"), null),
            Steps(
                new Ir.Exile(new Ir.Reference("#1", "it")),
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new(
                            [Ir.ObjectKind.Card],
                            [CardType.Permanent],
                            With: [
                                new Ir.Related(Ir.Relation.ExiledWith, ThisCard),
                                new Ir.Related(Ir.Relation.OtherThan, new Ir.Reference("#1", "it"))])),
                    new("Battlefield"),
                    UnderControlOf: new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference(null, "their"))))),
        new Ir.WasCast(new Ir.Reference("#1", "it"), null));
}
