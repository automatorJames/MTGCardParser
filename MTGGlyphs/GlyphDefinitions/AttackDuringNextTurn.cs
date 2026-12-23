namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Creatures that have to attack when their player's turn comes: "during target player's next turn, creatures that player controls attack you if able", "during target opponent's next turn, creatures that player controls attack {this} if able".</summary>
/// <exampledoc>Taunt</exampledoc>
/// <examplecapture>during target player's next turn, creatures that player controls attack you if able</examplecapture>
public class AttackDuringNextTurn : Glyph
{
    public override Nib[] Nibs => ["during", Prop(Whose), "next turn,", Alt("creatures", "each creature"), "that player controls", Alt("attacks", "attack"), Prop(You), Prop(It), "if able"];

    public TargetPlayersTurn? Whose { get; set; }
    [RegexPattern("you")]
    public bool You { get; set; }
    [Optional]
    public This It { get; set; }
}
