namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Lich's Mirror, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Lich's Mirror</exampledoc>
/// <examplecapture>if you would lose the game, instead shuffle your hand, your graveyard, and all permanents you own into your library, then draw seven cards and your life total becomes 20</examplecapture>
[Fallback]
public class LichsMirrorRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if you would lose the game, instead shuffle your hand, your graveyard, and all permanents you own into your library, then draw seven cards and your life total becomes 20"];

    // Standing loss replacement (StandingReplacements.ReplaceLoss): shuffle your hand, graveyard, and permanents you own into your library, draw 7, life becomes 20.
    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.Replacement(
            new Ir.WouldHappen(You, new Ir.GameOutcome(You, "Lose")),
            new Ir.Instead(
                Steps(
                    new Ir.ShuffleInto(
                        new Ir.Union(
                            [
                                new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Card], Zone: new("Hand", You))),
                                new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Card], Zone: new("Graveyard", You))),
                                new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Permanent], Controller: new(You, "Own")))]),
                        new("Library", You)),
                    new Ir.Draw(You, 7),
                    new Ir.SetLifeTotal(You, 20)))));
}
