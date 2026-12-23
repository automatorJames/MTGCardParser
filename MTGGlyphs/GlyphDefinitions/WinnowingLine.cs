namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Winnowing, held whole with what it means.</summary>
/// <exampledoc>Winnowing</exampledoc>
[WholeLine]
public class WinnowingLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["for each player, you choose a creature that player controls. then each player sacrifices all other creatures they control that don't share a creature type with the chosen creature they control"];

    // Each player keeps the chosen creature and those sharing a creature type with it.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.ChooseCards(
                You,
                1,
                new([CardType.Creature], Controller: YouControl),
                new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Controller: YouControl))),
            new Ir.ChooseCards(
                You,
                1,
                new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.EachOpponent))),
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.EachOpponent))))),
            new Ir.Sacrifice(
                Player(Ir.PlayerKind.EachPlayer),
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new(
                        [CardType.Creature],
                        [Not(Ir.Provenance.Chosen)],
                        new(Player(Ir.PlayerKind.ThatPlayer)),
                        [
                            new Ir.SharesCharacteristic(
                                "CreatureType",
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.All,
                                    new([CardType.Creature], [Ir.Provenance.Chosen], new(Player(Ir.PlayerKind.ThatPlayer)))),
                                true)])))));
}
