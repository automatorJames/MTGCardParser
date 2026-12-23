namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Sudden Salvation, held whole with what it means.</summary>
/// <exampledoc>Sudden Salvation</exampledoc>
[WholeLine]
public class SuddenSalvationLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["choose up to three target permanent cards in graveyards that were put there from the battlefield this turn. return them to the battlefield tapped under their owners' control. you draw a card for each opponent who controls one or more of those permanents"];

    // One opponent.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new(
                        [Ir.ObjectKind.Card],
                        [CardType.Permanent],
                        With: [new Ir.Satisfying(new Ir.Happened(new Ir.ObjectEvent(null, ["PutThereFromTheBattlefield"]), "ThisTurn"))],
                        Zone: new("Graveyard", Player(Ir.PlayerKind.EachPlayer))),
                    3,
                    true,
                    Binding: "#1"),
                new("Battlefield"),
                true,
                new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference("#1", "their"))),
            new Ir.Conditional(
                new Ir.CompareCount(
                    new Ir.CountOf(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Those,
                            new([CardType.Permanent], Controller: new(Player(Ir.PlayerKind.AnyOpponent))))),
                    Ir.Comparison.GreaterOrEqual,
                    1),
                new Ir.Draw(You, 1))));
}
