namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Olórin's Searing Light, held whole with what it means.</summary>
/// <exampledoc>Olórin's Searing Light</exampledoc>
[Fallback]
public class OlRinsSearingLightRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["spell mastery — if there are two or more instant and/or sorcery cards in your graveyard, ", Nib.This, " deals damage to each opponent equal to the power of the creature they exiled"];

    // One opponent.
    public Ir.IrNode Means => new Ir.LabeledAbility(
        "SpellMastery",
        new Ir.SpellAbility(
            new Ir.Conditional(
                new Ir.CountCondition(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new(
                            [Ir.ObjectKind.Card],
                            With: [new Ir.QualifierChoice([CardType.Instant, CardType.Sorcery], Ir.Connective.AndOr)],
                            Zone: new("Graveyard", You))),
                    Ir.Comparison.GreaterOrEqual,
                    2),
                new Ir.DealDamage(
                    ThisCard,
                    [
                        new(
                            new Ir.CharacteristicOf(new Ir.Reference("#1", "the creature"), "Power"),
                            Player(Ir.PlayerKind.EachOpponent))]))));
}
