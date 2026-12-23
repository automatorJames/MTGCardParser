namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Full Throttle, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Full Throttle</exampledoc>
[Fallback]
public class FullThrottleRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of each combat this turn, untap all creatures that attacked this turn"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.Lasting(
            new Ir.Delayed(
                new Ir.PhaseEvent(new("CombatPhase", "Beginning")),
                new Ir.Untap(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new(
                            [CardType.Creature],
                            With: [new Ir.Satisfying(new Ir.Happened(new Ir.ObjectEvent(null, ["Attacked"]), "ThisTurn"))])))),
            new Ir.ThisTurn()));
}
