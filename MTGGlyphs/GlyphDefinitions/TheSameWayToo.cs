namespace MTGGlyphs.GlyphDefinitions;

/// <summary>What each player does to cards in hand and to another kind of permanent "the same way", after the one described: "players discard cards and sacrifice creatures the same way", "each player discards cards the same way".</summary>
/// <exampledoc>Balance</exampledoc>
/// <examplecapture>players discard cards and sacrifice creatures the same way</examplecapture>
public class TheSameWayToo : Glyph
{
    public override Nib[] Nibs => [Alt("players", "each player"), Alt("discard cards and sacrifice", "sacrifice", "discards cards", "discard cards"), Prop(Kind), Opt("and discard cards"), "the same way"];

    [Optional]
    public PluralKind Kind { get; set; }
}
