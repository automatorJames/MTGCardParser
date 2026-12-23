namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Your attacking again in this turn, once or each time: "you next attack this turn", "you attack this turn".</summary>
/// <exampledoc>All-Out Assault</exampledoc>
/// <examplecapture>you next attack this turn</examplecapture>
[Dependent]
public class YouNextAttack : Glyph
{
    public override Nib[] Nibs => ["you", Prop(Next), "attack this turn"];

    [Optional]
    [RegexPattern("next")]
    public bool? Next { get; set; }
}
