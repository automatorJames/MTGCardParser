namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Pompous Gadabout, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Pompous Gadabout</exampledoc>
[Fallback]
public class PompousGadaboutRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["this creature can't be blocked by creatures that don't have a name"];

    // A face-down creature is the one creature without a name: a token is named for its types.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.CombatRestriction(
            ThisCard,
            ["BeBlocked"],
            new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], [new("FaceDown", Vocabulary: "CardState")]))));
}
