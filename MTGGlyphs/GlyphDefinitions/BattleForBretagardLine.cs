namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Battle for Bretagard, held whole with what it means.</summary>
/// <exampledoc>Battle for Bretagard</exampledoc>
[WholeLine]
public class BattleForBretagardLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["iii — choose any number of artifact tokens and/or creature tokens you control with different names. for each of them, create a token that's a copy of it"];

    // Choose any number of artifact/creature tokens you control with different names and create a token copy of each.
    public Ir.IrNode Means => new Ir.ChapterAbility(
        [3],
        Steps(
            new Ir.ChooseCards(
                You,
                new Ir.Special("AnyNumber"),
                new([CardType.Artifact, CardType.Creature], [TokenWord.Token], YouControl, [new Ir.Distinct("Name")]),
                new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Permanent], Controller: YouControl))),
            new Ir.ForEachOf(
                new Ir.CreateTokens(new Ir.TokenCopy(new Ir.Reference(null, "it")), 1),
                new Ir.CountOf(new Ir.ObjectSelector(Ir.Quantifier.Those, new())))));
}
