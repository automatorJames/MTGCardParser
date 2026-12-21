namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Words a card offers as the options of an "as this enters, choose … or …" choice that aren't other game terms: "choose believe or doubt", "choose mirran or phyrexian", "choose brotherhood or enclave", "choose ncr or legion". ("Phyrexian" is already a creature type.) Each names the bulleted mode that applies while it's the one chosen.</summary>
public enum OptionWord
{
    Believe,
    Doubt,
    Mirran,
    Brotherhood,
    Enclave,
    [RegexPattern("ncr")]
    Ncr,
    Legion,
}
