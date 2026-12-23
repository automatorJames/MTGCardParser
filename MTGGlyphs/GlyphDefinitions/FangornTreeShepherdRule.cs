namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Fangorn, Tree Shepherd, held whole with what it means.</summary>
/// <exampledoc>Fangorn, Tree Shepherd</exampledoc>
[Fallback]
public class FangornTreeShepherdRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever one or more treefolk you control attack, add twice that much {g}"];

    // Two {g} for each treefolk that attacked (the trigger's amount, doubled).
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new([CreatureType.Treefolk], Controller: YouControl),
                new Ir.Special("OneOrMore"),
                Binding: "#1"),
            ["Attacks"]),
        new Ir.AddMana([new Ir.ManaAmount(["{g}"], new Ir.Special("TwiceThatMany"))]));
}
