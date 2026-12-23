namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of The Legend of Yangchen, held whole with what it means.</summary>
/// <exampledoc>The Legend of Yangchen // Avatar Yangchen</exampledoc>
[WholeLine]
public class TheLegendOfYangchenLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["i — starting with you, each player chooses up to one permanent with mana value 3 or greater from among permanents your opponents control. exile those permanents"];

    // Starting with you, each player in turn chooses up to one permanent with mana value 3 or greater your opponents control (all from the one pool); then all the chosen permanents are exiled.
    public Ir.IrNode Means => new Ir.ChapterAbility(
        [1],
        Steps(
            new Ir.ChooseEffect(
                new Ir.Union([You, Player(Ir.PlayerKind.EachOpponent)]),
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new(
                            [Ir.ObjectKind.Permanent],
                            Controller: new(Player(Ir.PlayerKind.YourOpponents)),
                            With: [new Ir.CharacteristicBound(["ManaValue"], 3, Ir.Comparison.GreaterOrEqual)]),
                        1,
                        true,
                        Binding: "#1")]),
            new Ir.Exile(new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Permanent])))));
}
