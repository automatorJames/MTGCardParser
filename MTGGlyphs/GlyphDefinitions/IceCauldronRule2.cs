namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Ice Cauldron, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Ice Cauldron</exampledoc>
[Fallback]
public class IceCauldronRule2 : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["spend this mana only to cast the last card exiled with this artifact"];

    // {T}, remove a charge counter: add the noted mana, spendable only to cast the card it last exiled.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.ManaRestriction(
            "OnlyFor",
            [
                new(
                    "Cast",
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([Ir.ObjectKind.Spell], [new("LastExiledWithThis", Vocabulary: "FromAmongCards")])))]));
}
