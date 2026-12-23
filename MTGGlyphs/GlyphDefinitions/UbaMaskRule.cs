namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Uba Mask, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Uba Mask</exampledoc>
[Fallback]
public class UbaMaskRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each player may play lands and cast spells from among cards they exiled with this artifact this turn"];

    // Each player may play their own cards it exiled this turn.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.MayPlayFrom(
            Player(Ir.PlayerKind.EachPlayer),
            [
                new("Play", new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Land]))),
                new("Cast", new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Spell])))],
            null,
            Among: new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new(
                    [Ir.ObjectKind.Card],
                    [new("ExiledThisTurn", Vocabulary: "History")],
                    With: [new Ir.Related(Ir.Relation.ExiledWith, ThisCard)]))));
}
