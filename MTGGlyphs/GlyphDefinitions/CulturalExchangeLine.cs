namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Cultural Exchange, held whole with what it means.</summary>
/// <exampledoc>Cultural Exchange</exampledoc>
[WholeLine]
public class CulturalExchangeLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["choose any number of creatures target player controls. choose the same number of creatures another target player controls. those players exchange control of those creatures. (this effect lasts indefinitely"];

    // Any number of creatures swapped for as many of the opponent's.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.ChooseEffect(
                You,
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([CardType.Creature], Controller: YouControl),
                        new Ir.CountOf(new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Controller: YouControl))),
                        true,
                        Binding: "#2")]),
            new Ir.ChooseEffect(
                You,
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.AnyOpponent))),
                        new Ir.CountOf(new Ir.Reference("#2", "those creatures")),
                        Binding: "#3")]),
            new Ir.ExchangeControl([new Ir.Reference("#2", "those creatures"), new Ir.Reference("#3", "those creatures")])));
}
