namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Those an earlier step did something to that were a player's when it did: "creatures you controlled that were destroyed this way", "artifacts they controlled that were put into a graveyard this way".</summary>
/// <exampledoc>Kaya's Wrath</exampledoc>
/// <examplecapture>creatures you controlled that were destroyed this way</examplecapture>
[Dependent]
public class ControlledWhenAffected : Glyph
{
    public override Nib[] Nibs => [Prop(Qualifiers), Plural(Prop(Kind)), Prop(Player), "controlled that", Alt("was", "were"), Prop(Action), "this way"];

    [Optional]
    public QualifierWords Qualifiers { get; set; }

    public PermanentKind Kind { get; set; }

    public YouOrThey Player { get; set; }

    public ThisWayAction Action { get; set; }
}
