namespace MTGGlyphs.GlyphDefinitions;

/// <summary>The damage a player or permanent has been dealt this turn, possibly of one kind: "the damage already dealt to that player this turn", "the total amount of noncombat damage dealt to your opponents this turn".</summary>
/// <exampledoc>Final Punishment</exampledoc>
/// <examplecapture>the damage already dealt to that player this turn</examplecapture>
[Dependent]
public class DamageAlreadyDealt : Glyph
{
    public override Nib[] Nibs => [Pattern("the (?:total )?(?:amount of )?"), Prop(Kind), Pattern("damage (?:already )?dealt to"), Prop(Recipient), "this turn"];

    [Optional]
    public DamageKind? Kind { get; set; }

    public OneOf<WhichPlayer?, PlayerReference, It, ThisCreature> Recipient { get; set; }
}
