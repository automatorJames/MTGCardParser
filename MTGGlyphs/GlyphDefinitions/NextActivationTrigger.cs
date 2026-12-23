namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A delayed trigger on the next ability activated this turn: "when you next activate an exhaust ability that isn't a mana ability this turn, copy it".</summary>
/// <exampledoc>Pit Automaton</exampledoc>
/// <examplecapture>when you next activate an exhaust ability that isn't a mana ability this turn, copy it</examplecapture>
public class NextActivationTrigger : Glyph, IPredicate
{
    public override Nib[] Nibs => ["when you next activate", Prop(Ability), "this turn,", Prop(Effect)];

    public ActivatedAbilityDescriptor Ability { get; set; }

    public DynamicGlyph Effect { get; set; }
}
