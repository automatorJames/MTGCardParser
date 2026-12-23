namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Reversal of Fortune, held whole with what it means.</summary>
/// <exampledoc>Reversal of Fortune</exampledoc>
[WholeLine]
public class ReversalOfFortuneLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["target opponent reveals their hand. you may copy an instant or sorcery card in it. if you do, you may cast the copy without paying its mana cost"];

    // Reveal target opponent's hand, optionally copy an instant or sorcery card in it (Game.CreateCardCopy), and optionally cast the copy free (Game.CastCardCopy).
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Reveal(
                new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#1"),
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([Ir.ObjectKind.Card], Zone: new("Hand", Player(Ir.PlayerKind.ThatPlayer))))),
            new Ir.Optional(
                Steps(
                    new Ir.ChooseCards(
                        You,
                        1,
                        new([Ir.ObjectKind.Card], With: [new Ir.QualifierChoice([CardType.Instant, CardType.Sorcery])]),
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new([Ir.ObjectKind.Card], Zone: new("Hand", Player(Ir.PlayerKind.ThatPlayer))))),
                    new Ir.CopySpell(new Ir.ObjectSelector(Ir.Quantifier.Those, new())),
                    new Ir.Optional(
                        new Ir.PlayCard(You, new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Copy])), Free: true),
                        You)),
                You)));
}
