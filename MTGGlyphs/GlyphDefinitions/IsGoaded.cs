namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A creature goaded for as long as a static ability says, as a predicate: "enchanted creature gets +2/+2 and is goaded", "equipped creature gets +2/+0 and is goaded". With two players it attacks each combat if able.</summary>
/// <exampledoc>Shiny Impetus</exampledoc>
/// <examplecapture>is goaded</examplecapture>
[Dependent]
public class IsGoaded : Glyph, IConjoinedPredicate, IPredicate
{
    public override Nib[] Nibs => [Pattern("(is|are) goaded"), Prop(RestOfGame)];

    /// <summary>"The token is goaded for the rest of the game", "the tokens are goaded for the rest of the game": goaded by this effect's controller, never ending.</summary>
    [Optional]
    [RegexPattern("for the rest of the game")]
    public bool? RestOfGame { get; set; }
}
