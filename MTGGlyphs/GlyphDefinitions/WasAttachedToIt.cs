namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"an aura you controlled was attached to it".</summary>
/// <exampledoc>Dawn Evangel</exampledoc>
/// <examplecapture>an aura you controlled was attached to it</examplecapture>
[Dependent]
public class WasAttachedToIt : Glyph
{
    public override Nib[] Nibs => [Prop(Attachment), "was attached to", Prop(Host)];

    public OnceControlled Attachment { get; set; }

    public It Host { get; set; }
}
