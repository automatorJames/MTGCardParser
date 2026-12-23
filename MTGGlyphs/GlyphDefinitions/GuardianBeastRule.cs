namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Guardian Beast, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Guardian Beast</exampledoc>
/// <examplecapture>as long as this creature is untapped, noncreature artifacts you control can't be enchanted, they have indestructible, and other players can't gain control of them</examplecapture>
[Fallback]
public class GuardianBeastRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["as long as this creature is untapped, noncreature artifacts you control can't be enchanted, they have indestructible, and other players can't gain control of them"];

    // As long as this creature is untapped, noncreature artifacts you control have indestructible, can't be enchanted, and other players can't gain control of them.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.Pump(
            new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Artifact], [Not(CardType.Creature)], YouControl)),
            Keywords: [new("Indestructible")]),
        new Ir.ObjectIs(ThisCard, [TapState.Untapped], Tense: "Is"));
}
