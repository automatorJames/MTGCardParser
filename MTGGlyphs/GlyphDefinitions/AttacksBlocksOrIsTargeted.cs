namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"This creature attacks, blocks, or becomes the target of a spell".</summary>
/// <exampledoc>Giggling Skitterspike</exampledoc>
/// <examplecapture>this creature attacks, blocks, or becomes the target of a spell</examplecapture>
[Dependent]
public class AttacksBlocksOrIsTargeted : Glyph
{
    public override Nib[] Nibs => [Prop(Permanent), "attacks, blocks, or", Prop(Targeted)];

    public PermanentPhrase Permanent { get; set; }
    public BecomesTargetOf Targeted { get; set; }
}
