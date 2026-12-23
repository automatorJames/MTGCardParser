namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Hollow Warrior, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Hollow Warrior</exampledoc>
[Fallback]
public class HollowWarriorRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["this creature can't attack or block unless you tap an untapped creature you control not declared as an attacking or blocking creature this combat"];

    // Attacking or blocking costs tapping another untapped creature you control that isn't in combat.
    public Ir.IrNode Means => new Ir.EffectLine(
        new Ir.UnlessPaid(
            new Ir.CombatRestriction(ThisCard, ["Attack", "Block"]),
            new(
                new Ir.ActionCost(
                    new Ir.Tap(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Any,
                            new(
                                [CardType.Creature],
                                [TapState.Untapped, Not(CombatState.Attacking), Not(CombatState.Blocking)],
                                YouControl),
                            Other: true))))));
}
