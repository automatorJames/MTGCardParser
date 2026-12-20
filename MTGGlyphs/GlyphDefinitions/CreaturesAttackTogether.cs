namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A number of creatures attacking together, as a trigger condition, the creatures first: "two or more creatures you control attack a player", "three or more creatures you control with flying attack". Resolved inside TriggeredAbility's condition, as <see cref="PlayerAttacksWith"/> is.</summary>
/// <exampledoc>Horn of the Mark</exampledoc>
/// <examplecapture>two or more creatures you control attack a player</examplecapture>
[Dependent]
public class CreaturesAttackTogether : Glyph
{
    public override Nib[] Nibs => [Prop(Attackers), Alt("attack a player", "attack")];

    public NOrMorePermanents Attackers { get; set; }
}
