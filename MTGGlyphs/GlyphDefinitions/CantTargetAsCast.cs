namespace MTGGlyphs.GlyphDefinitions;

/// <summary>What may not be chosen as a spell's target while it is cast, though it may be later: "you can't choose an untapped creature as this spell's target as you cast it".</summary>
/// <exampledoc>Enthralling Hold</exampledoc>
/// <examplecapture>you can't choose an untapped creature as this spell's target as you cast it</examplecapture>
public class CantTargetAsCast : Glyph
{
    public override Nib[] Nibs => ["you can't choose", Pattern("an?"), Prop(State), Prop(Kind), "as this spell's target as you cast it"];

    public TapWord State { get; set; }
    public TargetKind Kind { get; set; }
}
