namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Each player keeping as many permanents of a kind as the player with the fewest has, or that said again of other things: "each player chooses a number of lands they control equal to the number of lands controlled by the player who controls the fewest, then sacrifices the rest".</summary>
/// <exampledoc>Balance</exampledoc>
/// <examplecapture>each player chooses a number of lands they control equal to the number of lands controlled by the player who controls the fewest, then sacrifices the rest</examplecapture>
public class ChooseAsManyAsFewest : Glyph
{
    public override Nib[] Nibs => ["each player chooses a number of", Prop(Kind), "they control equal to the number of", Prop(Again), "controlled by the player who controls the fewest, then sacrifices the rest"];

    public PluralKind Kind { get; set; }
    public PluralKind Again { get; set; }
}
