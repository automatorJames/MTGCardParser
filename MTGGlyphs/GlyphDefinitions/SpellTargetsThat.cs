namespace MTGGlyphs.GlyphDefinitions;

/// <summary>What a spell spoken of before targets, or that it targets no such thing: "that spell targets a creature you control", "that spell doesn't target a creature you control".</summary>
/// <exampledoc>Mavinda, Students' Advocate</exampledoc>
/// <examplecapture>that spell doesn't target a creature you control</examplecapture>
[Dependent]
public class SpellTargetsThat : Glyph
{
    public override Nib[] Nibs => ["that spell", Prop(Not), Pattern("targets?"), Prop(Target)];

    [Optional]
    [RegexPattern("doesn't")]
    public bool? Not { get; set; }

    public IndefinitePermanent Target { get; set; }
}
