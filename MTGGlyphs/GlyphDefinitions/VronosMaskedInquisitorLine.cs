namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Vronos, Masked Inquisitor, held whole with what it means.</summary>
/// <exampledoc>Vronos, Masked Inquisitor</exampledoc>
[WholeLine]
public class VronosMaskedInquisitorLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["[+1]: up to two other target planeswalkers you control phase out at the beginning of the next end step. (treat them and anything attached to them as though they don't exist until your next turn"];

    public Ir.IrNode Means => new Ir.LoyaltyAbility(
        1,
        Steps(
            new Ir.ChooseEffect(
                You,
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new([CardType.Planeswalker], Controller: YouControl),
                        2,
                        true,
                        true,
                        "#1")]),
            new Ir.Delayed(
                new Ir.PhaseEvent(new("EndStep", "Beginning", Player(Ir.PlayerKind.ThatPlayer), true)),
                new Ir.Phasing(new Ir.Reference("#1", "it"), "Out"))));
}
