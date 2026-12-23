namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Chancellor of the Tangle, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Chancellor of the Tangle</exampledoc>
[Fallback]
public class ChancellorOfTheTangleRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if you do, at the beginning of your first main phase of the game, add {g}"];

    public Ir.IrNode Means => new Ir.EffectLine(
        new Ir.Conditional(
            new Ir.OutcomeCondition(You, "Did"),
            new Ir.Delayed(
                new Ir.PhaseEvent(new("FirstMainPhase", "Beginning", You)),
                new Ir.AddMana([new Ir.ManaAmount(["{g}"])]))));
}
