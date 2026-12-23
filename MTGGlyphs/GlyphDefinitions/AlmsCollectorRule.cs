namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Alms Collector, held whole with what it means.</summary>
/// <exampledoc>Alms Collector</exampledoc>
[Fallback]
public class AlmsCollectorRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if an opponent would draw two or more cards, instead you and that player each draw a card"];

    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.Replacement(
            new Ir.WouldHappen(
                Player(Ir.PlayerKind.AnyOpponent),
                new Ir.Draw(Player(Ir.PlayerKind.AnyOpponent), new Ir.Special("TwoOrMore"))),
            Steps(new Ir.Draw(You, 1), new Ir.Draw(Player(Ir.PlayerKind.ThatPlayer), 1))));
}
