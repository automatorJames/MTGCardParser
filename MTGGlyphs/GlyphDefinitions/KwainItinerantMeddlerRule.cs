namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Kwain, Itinerant Meddler, held whole with what it means.</summary>
/// <exampledoc>Kwain, Itinerant Meddler</exampledoc>
[Fallback]
public class KwainItinerantMeddlerRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{t}: each player may draw a card, then each player who drew a card this way gains 1 life"];

    // Each player may draw a card and, if they do, gains 1 life.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.TapSelf()],
        new Ir.Optional(
            new Ir.PlayerDoes(Player(Ir.PlayerKind.EachPlayer), Steps(new Ir.Draw(You, 1), new Ir.GainLife(You, 1))),
            Player(Ir.PlayerKind.EachPlayer)));
}
