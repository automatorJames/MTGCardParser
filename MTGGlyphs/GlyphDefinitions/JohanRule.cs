namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Johan, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Johan</exampledoc>
[Fallback]
public class JohanRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if you do, attacking doesn't cause creatures you control to tap this combat if", Nib.This, "is untapped"];

    // If you did: until end of combat, as long as Johan is untapped, creatures you control have vigilance (asked as they attack, and of
    // those that come under your control later too).
    public Ir.IrNode Means => new Ir.Conditional(
        new Ir.OutcomeCondition(You, "Did"),
        new Ir.Lasting(
            new Ir.GrantAbility(
                ThisCard,
                new Ir.StaticAbility(
                    new Ir.Pump(
                        new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Controller: YouControl)),
                        Keywords: [new("Vigilance")]),
                    new Ir.ObjectIs(ThisCard, [TapState.Untapped], Tense: "Is"))),
            new Ir.UntilPhase(new("EndOfCombatStep"))));
}
