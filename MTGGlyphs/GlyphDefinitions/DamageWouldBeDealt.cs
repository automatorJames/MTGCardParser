namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Damage about to be dealt, as a replacement condition: "damage would be dealt to this creature", "combat damage would be dealt to you", "damage would be dealt to this creature while it has a +1/+1 counter on it" (with a standing state that must hold too).</summary>
/// <exampledoc>Phantom Centaur</exampledoc>
/// <examplecapture>damage would be dealt to this creature</examplecapture>
[Dependent]
public class DamageWouldBeDealt : Glyph
{
    public override Nib[] Nibs => [Prop(Kind), "damage would be dealt to", Prop(Recipient), Prop(ThisTurn), Prop(While)];

    [Optional]
    public DamageKind? Kind { get; set; }
    public Recipient Recipient { get; set; }
    [RegexPattern("this turn")]
    public bool ThisTurn { get; set; }
    [Optional]
    public WhileCondition While { get; set; }
}
