namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Midnight Oil, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Midnight Oil</exampledoc>
[Fallback]
public class MidnightOilRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["your maximum hand size is equal to the number of hour counters on this enchantment"];

    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.MaximumHandSize(
            You,
            new Ir.CountOf(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new(
                        [Ir.ObjectKind.Counter],
                        [new("hour", Vocabulary: "CounterKind")],
                        With: [new Ir.Related(Ir.Relation.On, ThisCard)])))));
}
