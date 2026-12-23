namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Truce, held whole with what it means.</summary>
/// <exampledoc>Truce</exampledoc>
[WholeLine]
public class TruceLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each player may draw up to two cards. for each card less than two a player draws this way, that player gains 2 life"];

    // Each player draws up to 2 cards and gains 2*(2 - drawn) life.
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.PlayerDoes(
            Player(Ir.PlayerKind.EachPlayer),
            Steps(
                new Ir.Optional(new Ir.Draw(You, 2, true), You),
                new Ir.GainLife(
                    You,
                    new Ir.Arithmetic(2, "Times", new Ir.Arithmetic(2, "Minus", new Ir.AmountThisWay("CardsDrawn")))))));
}
