namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"during your upkeep", "during your turn", "during combat before blockers are declared", "during combat on your turn", "during combat on an opponent's turn", "during combat after blockers are declared": throughout one player's step, phase or turn, or part of it.</summary>
/// <exampledoc>Colossus of Sardia</exampledoc>
/// <examplecapture>during your upkeep</examplecapture>
[Dependent]
[YieldsTo(typeof(ActivationTiming))]
public class DuringPhase : Glyph
{
    public override Nib[] Nibs => ["during", Prop(Step), Prop(OnYourTurn), Prop(Before)];

    public PlayersPhase Step { get; set; }
    [Optional]
    public PhaseTurn? OnYourTurn { get; set; }
    [Optional]
    public BeforePoint Before { get; set; }
}
