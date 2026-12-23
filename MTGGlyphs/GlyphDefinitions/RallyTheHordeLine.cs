namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Rally the Horde, held whole with what it means.</summary>
/// <exampledoc>Rally the Horde</exampledoc>
[WholeLine]
public class RallyTheHordeLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["exile the top card of your library. exile the top card of your library. exile the top card of your library. if the last card exiled isn't a land card, repeat this process. create a 1/1 red warrior creature token for each nonland card exiled this way"];

    // Exile top 3 cards repeatedly until last exiled card is a land (or library empty), then create a 1/1 red Warrior token for each nonland card exiled this way.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    3)),
            new Ir.Conditional(
                new Ir.Happened(new Ir.NamedEvent("LastExiledCardIsNonlandAndLibraryNonEmpty"), "ThisTurn"),
                new Ir.Repeat(),
                new Ir.CreateTokens(
                    new Ir.TokenSpec(["Creature"], ["Warrior"], ["Red"], 1, 1),
                    new Ir.CountOf(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new([Ir.ObjectKind.Card], [Not(CardType.Land), FromAmongCards.AmongExiledWithThis])))))));
}
