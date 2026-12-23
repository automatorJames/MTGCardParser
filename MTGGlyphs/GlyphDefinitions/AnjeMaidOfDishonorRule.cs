namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Anje, Maid of Dishonor, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Anje, Maid of Dishonor</exampledoc>
[TokenizationOrder(-9)]
public class AnjeMaidOfDishonorRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever anje and/or one or more other vampires you control enter, create a blood token"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.Union(
                [
                    ThisCard,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([CreatureType.Vampire], Controller: YouControl),
                        new Ir.Special("OneOrMore"),
                        Other: true,
                        Binding: "#1")],
                Ir.Connective.AndOr),
            ["EntersTheBattlefield"]),
        new Ir.CreateTokens(new Ir.TokenSpec(Predefined: "Blood"), 1));
}
