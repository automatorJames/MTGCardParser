namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Stitcher Geralf, held whole with what it means.</summary>
/// <exampledoc>Stitcher Geralf</exampledoc>
[WholeLine]
public class StitcherGeralfLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{2}{u}, {t}: each player mills three cards. exile up to two creature cards put into graveyards this way. create an x/x blue zombie creature token, where x is the total power of the cards exiled this way"];

    // The total power of the exiled cards.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.PayMana(["{2}", "{u}"]), new Ir.TapSelf()],
        Steps(
            new Ir.Mill(Player(Ir.PlayerKind.EachPlayer), 3),
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new(
                        [Ir.ObjectKind.Card],
                        [CardType.Creature],
                        With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference(null, "those"))]),
                    2,
                    true)),
            new Ir.LetVariable(
                new Ir.CreateTokens(
                    new Ir.TokenSpec(["Creature"], ["Zombie"], ["Blue"], new Ir.Variable("X"), new Ir.Variable("X")),
                    1),
                "X",
                new Ir.TotalOf(new Ir.ObjectSelector(Ir.Quantifier.Those, new()), "Power"))));
}
