namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Rambling Possum, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Rambling Possum</exampledoc>
[Fallback]
public class RamblingPossumRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["then you may return any number of creatures that saddled it this turn to their owner's hand"];

    // Any number of the creatures that saddled it this turn, Giant Beaver's predicate.
    public Ir.IrNode Means => new Ir.ChangeZone(
        new Ir.ObjectSelector(
            Ir.Quantifier.Count,
            new(
                [CardType.Creature],
                With: [new Ir.Satisfying(new Ir.Happened(new Ir.ObjectEvent(null, ["SaddlesAMount"]), "ThisTurn"))]),
            new Ir.Special("AnyNumber")),
        new("Hand"));
}
