namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Satoru, the Infiltrator, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Satoru, the Infiltrator</exampledoc>
[Fallback]
public class SatoruTheInfiltratorRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever satoru and/or one or more other nontoken creatures you control enter, if none of them were cast or no mana was spent to cast them, draw a card"];

    // Draws a card when one or more nontoken creatures you control enter without mana spent to cast them.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(
                Ir.Quantifier.Count,
                new([CardType.Creature], [Not(TokenWord.Token)], YouControl),
                new Ir.Special("OneOrMore")),
            ["EntersTheBattlefield"]),
        new Ir.Draw(You, 1),
        new Ir.Not(new Ir.ManaSpent(null, new Ir.ObjectSelector(Ir.Quantifier.Those, new()))));
}
