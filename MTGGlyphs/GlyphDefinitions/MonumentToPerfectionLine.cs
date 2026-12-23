namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Monument to Perfection, held whole with what it means.</summary>
/// <exampledoc>Monument to Perfection</exampledoc>
[WholeLine]
public class MonumentToPerfectionLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{3}: this artifact becomes a 9/9 phyrexian construct artifact creature, loses all abilities, and gains indestructible and toxic 9. activate only if there are nine or more lands with different names among the basic, sphere, and locus lands you control"];

    // Toxic 9 is gained as a keyword after the abilities are lost; nine or more lands with different names among your basic, sphere and locus lands (Controls with Distinct names, as Maze's End).
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.ActivatedAbility(
                [new Ir.PayMana(["{3}"])],
                Steps(
                    new Ir.Animate(ThisCard, 9, 9, Subtypes: ["Phyrexian", "Construct"], Types: ["Artifact", "Creature"]),
                    new Ir.LoseAllAbilities(ThisCard),
                    new Ir.Pump(ThisCard, Keywords: [new("Indestructible"), new("Toxic", 9)]))),
            new Ir.ActivationLimits(
                [
                    new(
                        "If",
                        If: new Ir.Controls(
                            You,
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Count,
                                new(
                                    [CardType.Land],
                                    With: [
                                        new Ir.QualifierChoice(
                                            [
                                                Supertype.Basic,
                                                new("Sphere", Vocabulary: "LandType"),
                                                new("Locus", Vocabulary: "LandType")]),
                                        new Ir.Distinct("Name")]),
                                new Ir.Bound(9, Ir.Comparison.GreaterOrEqual))))])]);
}
