namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A keyword action on an object as the third-person verb of the player performing it: "manifests", "cloaks", "goads", "suspects", "detains".</summary>
public enum KeywordActionDoneTo
{
    [RegexPattern("manifests")]
    Manifest,

    [RegexPattern("cloaks")]
    Cloak,

    [RegexPattern("goads")]
    Goad,

    [RegexPattern("suspects")]
    Suspect,

    [RegexPattern("detains")]
    Detain
}
