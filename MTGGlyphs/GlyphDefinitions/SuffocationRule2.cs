namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Suffocation, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Suffocation</exampledoc>
[Fallback]
public class SuffocationRule2 : Glyph, ICardSpecific
{
    public override Nib[] Nibs => [Nib.This, "deals 4 damage to the controller of the last red instant or sorcery spell that dealt damage to you this turn"];

    // 4 damage to whoever controlled the last red instant or sorcery to damage you this turn.
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.DealDamage(
            ThisCard,
            [
                new(
                    4,
                    new Ir.PlayerSelector(
                        Ir.PlayerKind.ControllerOf,
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Any,
                            new(
                                [Ir.ObjectKind.Spell],
                                [ManaColor.Red, new("LastToDamageYou", Vocabulary: "DamageHistory")],
                                With: [new Ir.QualifierChoice([CardType.Instant, CardType.Sorcery])]))))]));
}
