namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"(Target player skips) all combat phases of their next turn": every combat that turn, extra ones included, not just the next one.</summary>
/// <exampledoc>False Peace</exampledoc>
/// <examplecapture>all combat phases of their next turn</examplecapture>
[Dependent]
public class AllCombatPhasesOfNextTurn : Glyph
{
    public override Nib[] Nibs => ["all combat phases of", Prop(Whose), "next turn"];

    public Whose Whose { get; set; }
}
