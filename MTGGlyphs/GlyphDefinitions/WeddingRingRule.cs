namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Wedding Ring, held whole with what it means.</summary>
/// <exampledoc>Wedding Ring</exampledoc>
[Fallback]
public class WeddingRingRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever an opponent who controls an artifact named ", Nib.This, " draws a card during their turn, you draw a card"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.EffectEvent(new Ir.Draw(Player(Ir.PlayerKind.AnyOpponent), 1)),
        new Ir.Draw(You, 1),
        new Ir.And(
            [
                new Ir.Controls(
                    Player(Ir.PlayerKind.AnyOpponent),
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Artifact], [Ir.Distinction.NamedThis]))),
                new Ir.ItsPhase(new("Turn", Whose: Player(Ir.PlayerKind.AnyOpponent)))]));
}
