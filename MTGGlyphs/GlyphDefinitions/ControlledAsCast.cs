namespace MTGGlyphs.GlyphDefinitions;

/// <summary>What you controlled as you cast the spell: "if you controlled a mount as you cast this spell, …".</summary>
/// <exampledoc>Steer Clear</exampledoc>
/// <examplecapture>you controlled a mount as you cast this spell</examplecapture>
[Dependent]
public class ControlledAsCast : Glyph
{
    public override Nib[] Nibs => [Pattern("you control(?:led)?"), Prop(Permanent), "as you cast this spell"];

    public OneOf<ManyOf<IndefinitePermanent>, IndefinitePermanent> Permanent { get; set; }
}
