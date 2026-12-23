namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Bloodfire Enforcers, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Bloodfire Enforcers</exampledoc>
[Fallback]
public class BloodfireEnforcersRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["this creature has first strike and trample as long as an instant card and a sorcery card are in your graveyard"];

    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.Pump(ThisCard, Keywords: [new("FirstStrike"), new("Trample")]),
        new Ir.And(
            [
                new Ir.ThereAre(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([Ir.ObjectKind.Card], [CardType.Instant], Zone: new("Graveyard", You)))),
                new Ir.ThereAre(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([Ir.ObjectKind.Card], [CardType.Sorcery], Zone: new("Graveyard", You))))]));
}
