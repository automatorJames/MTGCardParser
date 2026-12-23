namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Mind Extraction, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Mind Extraction</exampledoc>
[Fallback]
public class MindExtractionRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["target player reveals their hand and discards all cards of each of the sacrificed creature's colors"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Reveal(
                new Ir.PlayerSelector(Ir.PlayerKind.TargetPlayer, Binding: "#1"),
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([Ir.ObjectKind.Card], Zone: new("Hand", new Ir.Reference("#1", "their"))))),
            new Ir.Discard(
                new Ir.Reference("#1", "that player"),
                new Ir.Special("All"),
                new(
                    [Ir.ObjectKind.Card],
                    With: [
                        new Ir.SharesCharacteristic(
                            "Color",
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Those,
                                new([CardType.Creature], [Ir.AffectedThisWay.SacrificedThisWay])))]))));
}
