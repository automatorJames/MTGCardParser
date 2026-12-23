namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of The Master, Formed Anew, held whole with what it means.</summary>
/// <exampledoc>The Master, Formed Anew</exampledoc>
[Fallback]
public class TheMasterFormedAnewRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you may have the master enter as a copy of a creature card in exile with a takeover counter on it"];

    // As Body Double.
    public Ir.IrNode Means => new Ir.EffectLine(
        new Ir.Optional(
            new Ir.BecomeCopy(
                ThisCard,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Any,
                    new(
                        [Ir.ObjectKind.Card],
                        [CardType.Creature],
                        With: [new Ir.WithCounters(new("takeover", 1))],
                        Zone: new("Exile"))),
                "EntersAs"),
            You));
}
