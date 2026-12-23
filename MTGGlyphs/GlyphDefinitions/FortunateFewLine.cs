namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Fortunate Few, held whole with what it means.</summary>
/// <exampledoc>Fortunate Few</exampledoc>
[WholeLine]
public class FortunateFewLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["choose a nonland permanent you don't control, then each other player chooses a nonland permanent they don't control that hasn't been chosen this way. destroy all other nonland permanents"];

    // Each other player is the opponent, and what they don't control is yours, so nothing chosen twice.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.ChooseCards(
                You,
                1,
                new([CardType.Permanent], [Not(CardType.Land)]),
                new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Permanent], [Not(CardType.Land)], new(You, Negated: true)))),
            new Ir.ChooseCards(
                Player(Ir.PlayerKind.EachOpponent),
                1,
                new([CardType.Permanent], [Not(CardType.Land)]),
                new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Permanent], [Not(CardType.Land)], YouControl))),
            new Ir.Destroy(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([CardType.Permanent], [Not(CardType.Land), Not(Ir.Provenance.Chosen)])))));
}
