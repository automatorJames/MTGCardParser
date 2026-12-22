namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Chancellor of the Annex, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Chancellor of the Annex</exampledoc>
[TokenizationOrder(-1)]
public class ChancellorOfTheAnnexRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if you do, when each opponent casts their first spell of the game, counter that spell unless that player pays {1}"];

    // The delayed trigger fires for the first opponent's spell of the game rather than each opponent's first.
    public Ir.IrNode Means => new Ir.EffectLine(
        new Ir.Conditional(
            new Ir.OutcomeCondition(You, "Did"),
            new Ir.Delayed(
                new Ir.SpellCastEvent(
                    Player(Ir.PlayerKind.EachOpponent),
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Spell]), Binding: "#1")),
                new Ir.UnlessPaid(
                    new Ir.CounterSpell(new Ir.Reference("#1", "that spell")),
                    new(
                        new Ir.PayMana(["{1}"]),
                        new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "that player")))))));
}
