namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Darigaaz Reincarnated, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Darigaaz Reincarnated</exampledoc>
[Fallback]
public class DarigaazReincarnatedRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if darigaaz would die, instead exile it with three egg counters on it"];

    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.Replacement(
            new Ir.ObjectEvent(ThisCard, ["Dies"]),
            new Ir.Instead(new Ir.Exile(ThisCard, WithCounters: new("egg", 3)))));
}
