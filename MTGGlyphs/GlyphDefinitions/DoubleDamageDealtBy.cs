namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"double all damage that sources you control would deal", "double all damage equipped creature would deal": every damage from what is named is doubled, for as long as this holds.</summary>
/// <exampledoc>Collective Inferno</exampledoc>
/// <examplecapture>double all damage that sources you control of the chosen type would deal</examplecapture>
public class DoubleDamageDealtBy : Glyph
{
    public override Nib[] Nibs => ["double all", Prop(Kind), "damage", Opt("that"), Prop(Dealer), "would deal"];

    [Optional]
    public DamageKind? Kind { get; set; }
    public OneOf<PermanentPhrase, DamageSources, Permanents> Dealer { get; set; }
}
