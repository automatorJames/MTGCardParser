namespace MTGGlyphs.GlyphDefinitions;

/// <summary>The same player activating an ability, as the second of two events: "whenever you cast … or activate an ability that targets only {this}".</summary>
/// <exampledoc>Bill Potts</exampledoc>
/// <examplecapture>activate an ability that targets only {this}</examplecapture>
[Dependent]
public class ActivatesToo : Glyph
{
    public override Nib[] Nibs => [Pattern("activates?"), Prop(Ability)];

    public ActivatedAbilityDescriptor Ability { get; set; }
}
