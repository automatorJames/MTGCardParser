namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A source dealing at least so much damage at once: "{this} deals 4 or more damage", "a source you control deals 5 or more damage to a player".</summary>
/// <exampledoc>Dragonborn Champion</exampledoc>
/// <examplecapture>a source you control deals 5 or more damage to a player</examplecapture>
[Dependent]
public class DealsSoMuchDamage : Glyph
{
    public override Nib[] Nibs => [Prop(Source), Pattern("deals?"), Prop(Bound), "damage", Prop(To)];

    public OneOf<PermanentPhrase, ASource, ShortName> Source { get; set; }
    public NumericBound Bound { get; set; }
    [Optional]
    public ToAPlayer To { get; set; }
}
