namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Alchemist's Gambit, held whole with what it means.</summary>
/// <exampledoc>Alchemist's Gambit</exampledoc>
[WholeLine]
public class AlchemistsGambitLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["take an extra turn after this one. during that turn, damage can't be prevented. at the beginning of that turn's end step, you lose the game"];

    // Literals AlchemistsGambitRule, AlchemistsGambitRule2; "during that turn" read as until the end of the next turn.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.ExtraTurn(You, true),
            new Ir.DamageCantBePrevented(Duration: new Ir.UntilPhase(new("Turn", Next: true))),
            new Ir.Delayed(new Ir.PhaseEvent(new("EndStep", "Beginning", You, true)), new Ir.GameOutcome(You, "Lose"))));
}
