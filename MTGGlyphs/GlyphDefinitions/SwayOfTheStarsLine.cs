namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Sway of the Stars, held whole with what it means.</summary>
/// <exampledoc>Sway of the Stars</exampledoc>
[WholeLine]
public class SwayOfTheStarsLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each player shuffles their hand, graveyard, and all permanents they own into their library, then draws seven cards. each player's life total becomes 7"];

    // Shuffle all hands, graveyards, and permanents into their owners' libraries, each player draws 7, each player's life total becomes 7.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.ShuffleInto(
                new Ir.Union(
                    [
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new([Ir.ObjectKind.Card], Zone: new("Hand", Player(Ir.PlayerKind.EachPlayer)))),
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new([Ir.ObjectKind.Card], Zone: new("Graveyard", Player(Ir.PlayerKind.EachPlayer)))),
                        new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Permanent]))]),
                new("Library")),
            new Ir.Draw(Player(Ir.PlayerKind.EachPlayer), 7),
            new Ir.SetLifeTotal(Player(Ir.PlayerKind.EachPlayer), 7)));
}
