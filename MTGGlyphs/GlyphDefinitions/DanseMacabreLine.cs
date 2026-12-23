namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Danse Macabre, held whole with what it means.</summary>
/// <exampledoc>Danse Macabre</exampledoc>
[WholeLine]
public class DanseMacabreLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each player sacrifices a nontoken creature of their choice. roll a d20 and add the toughness of the creature you sacrificed this way"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Sacrifice(
                Player(Ir.PlayerKind.EachPlayer),
                new Ir.ObjectSelector(Ir.Quantifier.Count, new([CardType.Creature], [Not(TokenWord.Token)]), 1)),
            new Ir.RollDice(
                You,
                1,
                20,
                Modifier: new Ir.TotalOf(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Those,
                        new([CardType.Creature], [new("Sacrificed", Vocabulary: "AffectedThisWay")], YouControl)),
                    "Toughness"))));
}
