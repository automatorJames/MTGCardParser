namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Order of Succession, held whole with what it means.</summary>
/// <exampledoc>Order of Succession</exampledoc>
[WholeLine]
public class OrderOfSuccessionLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["choose left or right. starting with you and proceeding in the chosen direction, each player chooses a creature controlled by the next player in that direction. each player gains control of the creature they chose"];

    // With two players either direction is the other player.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.ChooseEffect(
                You,
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.AnyOpponent))),
                        Binding: "#1")]),
            new Ir.ChooseEffect(
                Player(Ir.PlayerKind.EachOpponent),
                From: [new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], Controller: YouControl), Binding: "#2")]),
            new Ir.GainControl(You, new Ir.Reference("#1", "the creature they chose")),
            new Ir.GainControl(Player(Ir.PlayerKind.EachOpponent), new Ir.Reference("#2", "the creature they chose"))));
}
