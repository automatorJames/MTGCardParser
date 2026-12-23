namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Call to Arms, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Call to Arms</exampledoc>
[Fallback]
public class CallToArmsRule2 : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when the chosen color isn't the most common color among nontoken permanents the chosen player controls or is tied for most common, sacrifice this enchantment"];

    // Sacrificed once the chosen color stops leading outright.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ConditionEvent(
            new Ir.Not(
                new Ir.MostCommonColor(
                    "Chosen",
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new([CardType.Permanent], [Not(TokenWord.Token)], new(Player(Ir.PlayerKind.Chosen)))),
                    true))),
        new Ir.Sacrifice(You, ThisCard));
}
