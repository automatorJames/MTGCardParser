namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"if it targets a creature you control", "if it targets a creature spell", "if it targets two creatures you control", "if it targets a creature that was dealt damage this turn", "if it targets a creature card with mana value 3 or less": a cost condition on what the spell targets.</summary>
/// <exampledoc>Into the Roil</exampledoc>
/// <examplecapture>if it targets a creature you control</examplecapture>
[Dependent]
public class IfItTargets : Glyph
{
    public override Nib[] Nibs => ["if it targets", Prop(Target), Prop(Bound), Prop(DealtDamageThisTurn)];

    public OneOf<IndefinitePermanent, PermanentPhrase, IndefiniteSpell, IndefiniteCard, CountedPermanents> Target { get; set; }
    [Optional]
    public ManaValueLimit Bound { get; set; }
    [Optional]
    [RegexPattern("that was dealt damage this turn")]
    public bool? DealtDamageThisTurn { get; set; }
}
