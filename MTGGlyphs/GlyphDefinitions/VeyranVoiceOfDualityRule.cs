namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Veyran, Voice of Duality, held whole with what it means.</summary>
/// <exampledoc>Veyran, Voice of Duality</exampledoc>
[Fallback]
public class VeyranVoiceOfDualityRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if you casting or copying an instant or sorcery spell causes a triggered ability of a permanent you control to trigger, that ability triggers an additional time"];

    // Panharmonicon's shape for an instant or sorcery spell you cast or copy.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.AdditionalTriggers(
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new([CardType.Instant, CardType.Sorcery], Controller: YouControl),
                Binding: "#1"),
            "CastingOrCopying",
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Permanent], Controller: YouControl), Binding: "#2")));
}
