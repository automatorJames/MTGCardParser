namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Become Anonymous, held whole with what it means.</summary>
/// <exampledoc>Become Anonymous</exampledoc>
[WholeLine]
public class BecomeAnonymousLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["exile target nontoken creature you own and the top two cards of your library in a face-down pile, shuffle that pile, then cloak those cards. they enter tapped. (to cloak a card, put it onto the battlefield face down as a 2/2 creature with ward {2}. turn it face up any time for its mana cost if it's a creature card"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Exile(
                new Ir.Union(
                    [
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Target,
                            new([CardType.Creature], [Not(TokenWord.Token)], new(You, "Own"))),
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Count,
                            new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                            2)]),
                Manner: "FaceDown"),
            new Ir.KeywordAction(
                [new("Cloak", Parameter: "Tapped")],
                Objects: new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card])))));
}
