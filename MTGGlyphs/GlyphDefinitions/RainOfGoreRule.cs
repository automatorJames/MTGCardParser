namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Rain of Gore, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Rain of Gore</exampledoc>
[Fallback]
public class RainOfGoreRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if a spell or ability would cause its controller to gain life, that player loses that much life instead"];

    // The spell-or-ability source is not represented.
    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.Replacement(
            new Ir.WouldHappen(
                new Ir.PlayerSelector(Ir.PlayerKind.AnyPlayer, Binding: "#1"),
                new Ir.GainLife(new Ir.Reference("#1", "its controller"), null)),
            new Ir.LoseLife(new Ir.Reference("#1", "that player"), new Ir.Special("ThatMuch"))));
}
