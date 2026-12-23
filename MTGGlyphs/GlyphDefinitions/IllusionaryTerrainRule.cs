namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Illusionary Terrain, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Illusionary Terrain</exampledoc>
[Fallback]
public class IllusionaryTerrainRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["basic lands of the first chosen type are the second chosen type"];

    // OfChosen.OfTheFirstChosenType, TypeDesignation.SecondChosenType.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.BecomesAspect(
            new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new([CardType.Land], [Supertype.Basic], With: [new Ir.OfChosen("OfTheFirstChosenType")]),
                Binding: "#1"),
            [new("SecondChosenType", "TypeDesignation")],
            Verb: "Are"));
}
