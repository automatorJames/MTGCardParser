namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Wedding Ring, held whole with what it means.</summary>
/// <exampledoc>Wedding Ring</exampledoc>
[Fallback]
public class WeddingRingSecondRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever an opponent who controls an artifact named ", Nib.This, " gains life during their turn, you gain that much life"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PlayerEvent(Player(Ir.PlayerKind.AnyOpponent), "GainsLife"),
        new Ir.GainLife(You, new Ir.Special("ThatMany")),
        new Ir.And(
            [
                new Ir.Controls(
                    Player(Ir.PlayerKind.AnyOpponent),
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Artifact], [Ir.Distinction.NamedThis]))),
                new Ir.ItsPhase(new("Turn", Whose: Player(Ir.PlayerKind.AnyOpponent)))]));
}
