namespace MTGGlyphs.GlyphDefinitions;

/// <summary>An ability that is for others to activate: "only your opponents may activate this ability and only as a sorcery".</summary>
/// <exampledoc>Detention Vortex</exampledoc>
/// <examplecapture>only your opponents may activate this ability and only as a sorcery</examplecapture>
public class OpponentsMayActivate : Glyph
{
    public override Nib[] Nibs => ["only your opponents may activate this ability", Prop(Limit)];

    [Optional]
    public AndOnly Limit { get; set; }
}
