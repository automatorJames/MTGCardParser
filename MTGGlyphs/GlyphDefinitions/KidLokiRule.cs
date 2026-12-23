namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Kid Loki, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Kid Loki</exampledoc>
[Fallback]
public class KidLokiRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each creature you control that you've put one or more +1/+1 counters on this turn has hexproof"];

    // Hexproof for each creature you control with a +1/+1 counter you put on it this turn.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.Pump(
            new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new([CardType.Creature], [new("PlusOneCountersPutOnThisTurn", Vocabulary: "History")], YouControl)),
            Keywords: [new("Hexproof")]));
}
