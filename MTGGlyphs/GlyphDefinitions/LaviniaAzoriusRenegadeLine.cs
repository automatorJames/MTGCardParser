namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Lavinia, Azorius Renegade, held whole with what it means.</summary>
/// <exampledoc>Lavinia, Azorius Renegade</exampledoc>
[WholeLine]
public class LaviniaAzoriusRenegadeLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each opponent can't cast noncreature spells with mana value greater than the number of lands that player controls"];

    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.CantPlay(
            new Ir.PlayerSelector(Ir.PlayerKind.EachOpponent, Binding: "#1"),
            "Cast",
            new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new(
                    [Ir.ObjectKind.Spell],
                    [Not(CardType.Creature)],
                    With: [
                        new Ir.CharacteristicBound(
                            ["ManaValue"],
                            new Ir.CountOf(
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.All,
                                    new([CardType.Land], Controller: new(new Ir.Reference("#1", "that player"))))),
                            Ir.Comparison.Greater)]))));
}
