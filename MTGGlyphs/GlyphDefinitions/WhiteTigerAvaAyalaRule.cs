namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of White Tiger, Ava Ayala, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>White Tiger, Ava Ayala</exampledoc>
[Fallback]
public class WhiteTigerAvaAyalaRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["power-up — {5}{g}: put a +1/+1 counter on white tiger and create the tiger god, a legendary 4/4 green cat god creature token with \"the tiger god can't be blocked by more than one creature"];

    // Power-up: a +1/+1 counter and The Tiger God token.
    public Ir.IrNode Means => new Ir.LabeledAbility(
        "PowerUp",
        new Ir.ActivatedAbility(
            [new Ir.PayMana(["{5}", "{g}"])],
            Steps(
                new Ir.PutCounters(ThisCard, new("+1/+1", 1)),
                new Ir.CreateTokens(
                    new Ir.TokenSpec(
                        ["Creature"],
                        ["Cat", "God"],
                        ["Green"],
                        4,
                        4,
                        "The Tiger God",
                        Abilities: [
                            new Ir.StaticAbility(
                                new Ir.CombatRestriction(
                                    ThisCard,
                                    ["BeBlocked"],
                                    new Ir.ObjectSelector(
                                        Ir.Quantifier.All,
                                        new([CardType.Creature]),
                                        new Ir.Bound(1, Ir.Comparison.Greater))))],
                        Legendary: true),
                    1))));
}
