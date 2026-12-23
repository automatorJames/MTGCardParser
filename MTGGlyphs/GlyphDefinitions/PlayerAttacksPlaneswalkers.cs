namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A player attacking planeswalkers of yours, as a trigger's event: "an opponent attacks one or more planeswalkers you control", "an opponent attacks you and/or one or more planeswalkers you control".</summary>
/// <exampledoc>Cunning Rhetoric</exampledoc>
/// <examplecapture>an opponent attacks you and/or one or more planeswalkers you control</examplecapture>
[Dependent]
public class PlayerAttacksPlaneswalkers : Glyph
{
    public override Nib[] Nibs => [Prop(Player), Pattern("attacks?"), Prop(AndYou), Pattern("(one or more planeswalkers|a planeswalker) you control")];

    public WhichPlayer Player { get; set; }

    [RegexPattern("you and/or", "you or")]
    public bool AndYou { get; set; }
}
