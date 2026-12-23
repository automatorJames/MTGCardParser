namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A permanent or spell of yours having been destroyed or countered this turn by something an opponent controlled: "a noncreature permanent under your control was destroyed this turn by a spell or ability an opponent controlled".</summary>
/// <exampledoc>Cobra Trap</exampledoc>
/// <examplecapture>a noncreature permanent under your control was destroyed this turn by a spell or ability an opponent controlled</examplecapture>
[Dependent]
public class UndoneByOpponent : Glyph
{
    public override Nib[] Nibs => [Prop(What), "was", Prop(Done), Prop(ThisTurn), "by a spell or ability an opponent controlled"];

    public OneOf<SpellYouCastThisTurn, PermanentOfYours> What { get; set; }
    public UndoingWord Done { get; set; }
    [RegexPattern("this turn")]
    public bool ThisTurn { get; set; }
}
