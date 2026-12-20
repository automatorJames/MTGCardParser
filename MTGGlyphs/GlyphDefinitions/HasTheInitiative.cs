namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Whether a player has the initiative: "you have the initiative", "an opponent has the initiative", "you or a player you're attacking has the initiative".</summary>
/// <exampledoc>Passageway Seer</exampledoc>
/// <examplecapture>you have the initiative</examplecapture>
public class HasTheInitiative : Glyph
{
    public override Nib[] Nibs => [Prop(Who), "the initiative"];

    public InitiativeHolder Who { get; set; }
}
