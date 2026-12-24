namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Brilliant Ultimatum, held whole with what it means.</summary>
/// <exampledoc>Brilliant Ultimatum</exampledoc>
[WholeLine]
public class BrilliantUltimatumLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["exile the top five cards of your library. an opponent separates those cards into two piles. you may play lands and cast spells from one of those piles. if you cast a spell this way, you cast it without paying its mana cost"];

    // The opponent splits five; you play one pile free.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    5)),
            new Ir.SeparateIntoPiles(new Ir.ObjectSelector(Ir.Quantifier.Those, new()), 2),
            new Ir.MayPlayFrom(
                You,
                [
                    new Ir.Playable("Play", new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Land]))),
                    new Ir.Playable("Cast", new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Spell])))],
                null,
                Free: true,
                Among: new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Pile]), 1))));
}
