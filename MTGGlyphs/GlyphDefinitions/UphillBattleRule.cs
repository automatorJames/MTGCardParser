namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Uphill Battle, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Uphill Battle</exampledoc>
[Fallback]
public class UphillBattleRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["creatures played by your opponents enter tapped"];

    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.EntersBattlefield(
            new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new([CardType.Creature], With: [new Ir.CastBy(Player(Ir.PlayerKind.YourOpponents), "Cast")]),
                Binding: "#1"),
            ["Tapped"]));
}
