namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Aminatou, the Fateshifter, held whole with what it means.</summary>
/// <exampledoc>Aminatou, the Fateshifter</exampledoc>
[WholeLine]
public class AminatouTheFateshifterLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["[−6]: choose left or right. each player gains control of all nonland permanents other than aminatou controlled by the next player in the chosen direction"];

    // Two players: either direction is the other player.
    public Ir.IrNode Means => new Ir.LoyaltyAbility(
        -6,
        Steps(
            new Ir.ChooseEffect(
                You,
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new([CardType.Permanent], [Not(CardType.Land)], YouControl),
                        Other: true,
                        Binding: "#1")]),
            new Ir.ChooseEffect(
                You,
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new([CardType.Permanent], [Not(CardType.Land)], new(Player(Ir.PlayerKind.AnyOpponent))),
                        Binding: "#2")]),
            new Ir.GainControl(Player(Ir.PlayerKind.AnyOpponent), new Ir.Reference("#1", "it")),
            new Ir.GainControl(You, new Ir.Reference("#2", "it"))));
}
