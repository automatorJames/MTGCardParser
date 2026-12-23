namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Vulpine Harvester, held whole with what it means.</summary>
/// <exampledoc>Vulpine Harvester</exampledoc>
[WholeLine]
public class VulpineHarvesterLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever one or more phyrexians you control attack, return target artifact card from your graveyard to the battlefield if its mana value is less than or equal to their total power"];

    // As Angrath sums them.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new([CreatureType.Phyrexian], Controller: YouControl),
                new Ir.Special("OneOrMore"),
                Binding: "#1"),
            ["Attacks"]),
        new Ir.ChangeZone(
            new Ir.ObjectSelector(
                Ir.Quantifier.Target,
                new(
                    [Ir.ObjectKind.Card],
                    [CardType.Artifact],
                    With: [
                        new Ir.CharacteristicBound(
                            ["ManaValue"],
                            new Ir.TotalOf(new Ir.Reference("#1", "their"), "Power"),
                            Ir.Comparison.LessOrEqual)],
                    Zone: new("Graveyard", You)),
                Binding: "#2"),
            new("Battlefield")));
}
