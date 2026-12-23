namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Profaner of the Dead, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Profaner of the Dead</exampledoc>
[Dependent]
public class ProfanerOfTheDeadEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["return to their owners' hands all creatures your opponents control with toughness less than the exploited creature's toughness"];

    public Ir.IrNode Means => new Ir.ChangeZone(
        new Ir.ObjectSelector(
            Ir.Quantifier.All,
            new(
                [CardType.Creature],
                Controller: new(Player(Ir.PlayerKind.YourOpponents)),
                With: [
                    new Ir.CharacteristicCompared(
                        "Toughness",
                        Ir.Comparison.Less,
                        new Ir.Reference(null, "the exploited creature"),
                        "Toughness")]),
            Binding: "#1"),
        new("Hand", new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference("#1", "their"))));
}
