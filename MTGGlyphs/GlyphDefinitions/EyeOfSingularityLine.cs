namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Eye of Singularity, held whole with what it means.</summary>
/// <exampledoc>Eye of Singularity</exampledoc>
[WholeLine]
public class EyeOfSingularityLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this enchantment enters, destroy each permanent with the same name as another permanent, except for basic lands. they can't be regenerated"];

    // Nonbasic rather than only non-basic-land.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        Steps(
            new Ir.Destroy(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Each,
                    new(
                        [CardType.Permanent],
                        [Not(Supertype.Basic)],
                        With: [
                            new Ir.SharesCharacteristic(
                                "Name",
                                new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Permanent]), Other: true))]),
                    Binding: "#1")),
            new Ir.CantBeRegenerated(new Ir.Reference("#1", "they"))));
}
