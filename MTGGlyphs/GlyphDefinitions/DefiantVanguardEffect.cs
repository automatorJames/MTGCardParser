namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Defiant Vanguard, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Defiant Vanguard</exampledoc>
[Dependent]
public class DefiantVanguardEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at end of combat, destroy it and all creatures it blocked this turn"];

    public Ir.IrNode Means => new Ir.Delayed(
        new Ir.PhaseEvent(new("EndOfCombatStep", "End")),
        new Ir.Destroy(
            new Ir.Union(
                [
                    ThisCard,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new([CardType.Creature], With: [new Ir.Satisfying(new Ir.Happened(new Ir.ObjectEvent(null, ["WasBlockedBy"], Other: ThisCard), "ThisTurn"))]))])));
}
