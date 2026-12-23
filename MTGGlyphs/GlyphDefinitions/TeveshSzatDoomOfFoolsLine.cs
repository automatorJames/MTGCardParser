namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Tevesh Szat, Doom of Fools, held whole with what it means.</summary>
/// <exampledoc>Tevesh Szat, Doom of Fools</exampledoc>
[WholeLine]
public class TeveshSzatDoomOfFoolsLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["[−10]: gain control of all commanders. put all commanders from the command zone onto the battlefield under your control"];

    // Without a commander: read as "[−10]: gain control of all commanders.".
    public Ir.IrNode Means => new Ir.LoyaltyAbility(
        -10,
        new Ir.GainControl(
            You,
            new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new([CardType.Permanent], [new("Commander", Vocabulary: "PermanentDesignation")]),
                Binding: "#1")));
}
