namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Eye of Singularity, held whole with what it means.</summary>
/// <exampledoc>Eye of Singularity</exampledoc>
[WholeLine]
public class EyeOfSingularitySecondLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a permanent other than a basic land enters, destroy all other permanents with that name. they can't be regenerated"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Permanent], [Not(Supertype.Basic)]), Binding: "#1"),
            ["EntersTheBattlefield"]),
        Steps(
            new Ir.Destroy(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new(
                        [CardType.Permanent],
                        With: [
                            new Ir.SharesCharacteristic("Name", new Ir.Reference("#1", "it")),
                            new Ir.Related(Ir.Relation.OtherThan, new Ir.Reference("#1", "it"))]),
                    Binding: "#2")),
            new Ir.CantBeRegenerated(new Ir.Reference("#2", "they"))));
}
