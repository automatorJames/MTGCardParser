namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Temporal Aperture, held whole with what it means.</summary>
/// <exampledoc>Temporal Aperture</exampledoc>
[WholeLine]
public class TemporalApertureLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{5}, {t}: shuffle your library, then reveal the top card. until end of turn, for as long as that card remains on top of your library, play with the top card of your library revealed and you may play that card without paying its mana cost. (if it has x in its mana cost, x is 0"];

    // Shuffle, reveal the top card; you may play it free this turn while it stays on top.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.PayMana(["{5}"]), new Ir.TapSelf()],
        Steps(
            new Ir.Shuffle(You),
            new Ir.Reveal(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    1,
                    Binding: "#2")),
            new Ir.PlayCard(You, new Ir.Reference("#2", "that card"), Free: true, Duration: new Ir.ThisTurn())));
}
