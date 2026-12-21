namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A permanent narrowed to those that did something this turn: "that attacked this turn", "that blocked this turn", "that dealt damage this turn", "that dealt damage to you this turn", "that entered the battlefield under your control this turn", "you controlled that died this turn" (those that died under your control), "that didn't attack or enter this turn" (neither), or met another in combat: "that blocked or were blocked by it this turn", "that blocked or was blocked by a zombie this turn".</summary>
/// <exampledoc>Spear of Heliod</exampledoc>
/// <examplecapture>that dealt damage to you this turn</examplecapture>
[Dependent]
public class ThatDidThisTurn : Glyph
{
    public override Nib[] Nibs => [Prop(YouControlled), "that", Prop(Event), Prop(Detail), "this turn"];

    /// <summary>"Each nontoken creature you controlled that died this turn": under your control as it did.</summary>
    [Optional]
    [RegexPattern("you controlled")]
    public bool? YouControlled { get; set; }
    public PastPermanentEvent Event { get; set; }
    [Optional]
    public OneOf<UnderYourControl?, CombatPartner> Detail { get; set; }
}
