namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Brutal Hordechief, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Brutal Hordechief</exampledoc>
[Dependent]
public class BrutalHordechiefEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["creatures your opponents control block this turn if able, and you choose how those creatures block"];

    public Ir.IrNode Means => Steps(
        new Ir.MustCombat(
            new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.YourOpponents))),
                Binding: "#1"),
            ["Block"],
            "ThisTurn"),
        new Ir.ChooseBlocks(You, new Ir.ThisTurn()));
}
