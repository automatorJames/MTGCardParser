namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Who activates abilities and of what: "you activate of other equipment".</summary>
/// <exampledoc>Bladehold War-Whip</exampledoc>
/// <examplecapture>you activate of other equipment</examplecapture>
[Dependent]
public class ActivatedAbilitiesByOwner : Glyph
{
    public override Nib[] Nibs => [Prop(Who), Prop(Of)];

    public YouActivate Who { get; set; }
    public AbilitiesOwner Of { get; set; }
}
