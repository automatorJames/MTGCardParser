namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Every player but one: "each player other than target player", "each player other than its controller".</summary>
/// <exampledoc>Death by Dragons</exampledoc>
/// <examplecapture>each player other than target player</examplecapture>
[Dependent]
public class EachPlayerOtherThan : Glyph
{
    public override Nib[] Nibs => ["each player other than", Prop(Excluded)];

    public OneOf<SpecificTarget, RoleOfTarget, PlayerReference> Excluded { get; set; }
}
