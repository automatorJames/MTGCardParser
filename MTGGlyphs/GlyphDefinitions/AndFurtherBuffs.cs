namespace MTGGlyphs.GlyphDefinitions;

/// <summary>What something gains beside a bonus counted for each of something: "and has reach and trample", after "gets +1/+1 for each +1/+1 counter on this aura".</summary>
/// <exampledoc>Nyxborn Hydra</exampledoc>
/// <examplecapture>and has reach and trample</examplecapture>
[Dependent]
public class AndFurtherBuffs : Glyph
{
    public override Nib[] Nibs => ["and", Prop(Buffs)];

    public OneOf<ManyOf<GainedOrLostBuff>, GainedOrLostBuff> Buffs { get; set; }
}
