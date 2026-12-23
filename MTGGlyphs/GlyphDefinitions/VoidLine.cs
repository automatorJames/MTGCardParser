namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Void, held whole with what it means.</summary>
/// <exampledoc>Void</exampledoc>
[WholeLine]
public class VoidLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["choose a number. destroy all artifacts and creatures with mana value equal to that number. then target player reveals their hand and discards all nonland cards with mana value equal to the number"];

    // VoidRule2; the chosen number is read as x.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.ChooseEffect(You, ["Number"]),
            new Ir.Destroy(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new(
                        [CardType.Artifact, CardType.Creature],
                        With: [new Ir.CharacteristicBound(["ManaValue"], new Ir.Variable("X"), Ir.Comparison.Equal)]))),
            new Ir.Reveal(
                new Ir.PlayerSelector(Ir.PlayerKind.TargetPlayer, Binding: "#1"),
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([Ir.ObjectKind.Card], Zone: new("Hand", Player(Ir.PlayerKind.ThatPlayer))))),
            new Ir.Discard(
                Player(Ir.PlayerKind.ThatPlayer),
                new Ir.Special("All"),
                new(
                    [Ir.ObjectKind.Card],
                    [Not(CardType.Land)],
                    With: [new Ir.CharacteristicBound(["ManaValue"], new Ir.Variable("X"), Ir.Comparison.Equal)]))));
}
