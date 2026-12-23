namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Your losing control of something: "you lose control of that equipment this turn".</summary>
/// <exampledoc>Stolen Uniform</exampledoc>
/// <examplecapture>you lose control of that equipment this turn</examplecapture>
[Dependent]
public class ControlIsLost : Glyph
{
    public override Nib[] Nibs => ["you lose control of", Prop(Lost), Prop(ThisTurn)];

    public OneOf<ThisCreature, ThatCard, ThatToken> Lost { get; set; }

    [Optional]
    [RegexPattern("this turn")]
    public bool? ThisTurn { get; set; }
}
