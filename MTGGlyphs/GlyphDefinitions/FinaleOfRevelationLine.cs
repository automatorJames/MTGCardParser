namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Finale of Revelation, held whole with what it means.</summary>
/// <exampledoc>Finale of Revelation</exampledoc>
[WholeLine]
public class FinaleOfRevelationLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["draw x cards. if x is 10 or more, instead shuffle your graveyard into your library, draw x cards, untap up to five lands, and you have no maximum hand size for the rest of the game"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.Conditional(
            new Ir.CompareCount(new Ir.Variable("X"), Ir.Comparison.GreaterOrEqual, 10),
            Steps(
                new Ir.ShuffleInto(
                    new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Card], Zone: new("Graveyard", You))),
                    new("Library", You)),
                new Ir.Draw(You, new Ir.Variable("X")),
                new Ir.Untap(new Ir.ObjectSelector(Ir.Quantifier.Count, new([CardType.Land]), 5, true)),
                new Ir.NoMaximumHandSize(You)),
            new Ir.Draw(You, new Ir.Variable("X"))));
}
