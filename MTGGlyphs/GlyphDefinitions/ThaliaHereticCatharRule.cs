namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Thalia, Heretic Cathar, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Thalia, Heretic Cathar</exampledoc>
[TokenizationOrder(-1)]
public class ThaliaHereticCatharRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["creatures and nonbasic lands your opponents control enter tapped"];

    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.EntersBattlefield(
            new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new(
                    [CardType.Creature],
                    Controller: new(Player(Ir.PlayerKind.YourOpponents)),
                    With: [new Ir.QualifiedKind(CardType.Land, [Not(Supertype.Basic)])]),
                Binding: "#1"),
            ["Tapped"]));
}
