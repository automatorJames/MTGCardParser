namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A player activating an ability, as one of the events of a trigger: "you activate a power-up ability", "you activate an ability that targets only {this}".</summary>
/// <exampledoc>Marvel Boy, Noh-Varr</exampledoc>
/// <examplecapture>you activate a power-up ability</examplecapture>
[Dependent]
public class ActivatesAbility : Glyph
{
    public override Nib[] Nibs => [Prop(Player), Pattern("activates?"), Prop(Ability)];

    public WhichPlayer Player { get; set; }
    public ActivatedAbilityDescriptor Ability { get; set; }
}
