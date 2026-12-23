namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Everything that is no permanent, whoever has it: "all cards that aren't on the battlefield and all spells".</summary>
/// <exampledoc>Mycosynth Lattice</exampledoc>
/// <examplecapture>all cards that aren't on the battlefield and all spells</examplecapture>
[Dependent]
[RegexPattern("all cards that aren't on the battlefield and all spells")]
public class AllSpellsAndCardsElsewhere : Glyph
{
}
