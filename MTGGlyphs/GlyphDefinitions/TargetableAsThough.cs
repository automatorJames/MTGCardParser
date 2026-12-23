namespace MTGGlyphs.GlyphDefinitions;

/// <summary>What may be targeted though it has hexproof: "creatures your opponents control with hexproof can be the targets of spells and abilities you control as though they didn't have hexproof".</summary>
/// <exampledoc>Kaya, Bane of the Dead</exampledoc>
/// <examplecapture>your opponents and permanents your opponents control with hexproof can be the targets of spells and abilities you control as though they didn't have hexproof</examplecapture>
public class TargetableAsThough : Glyph, IPredicate
{
    public override Nib[] Nibs => [Prop(Opponents), Prop(What), "can be the targets of spells and abilities", Prop(Yours), "as though they didn't have hexproof"];

    [RegexPattern("your opponents and")]
    public bool Opponents { get; set; }

    public Permanents What { get; set; }

    [RegexPattern("you control")]
    public bool Yours { get; set; }
}
