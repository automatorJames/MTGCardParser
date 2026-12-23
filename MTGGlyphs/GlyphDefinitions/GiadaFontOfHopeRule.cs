namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Giada, Font of Hope, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Giada, Font of Hope</exampledoc>
[Fallback]
public class GiadaFontOfHopeRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each other angel you control enters with an additional +1/+1 counter on it for each angel you already control"];

    // An additional counter for each angel you already control: the count is taken with the angel on the battlefield, so less itself.
    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.EntersBattlefield(
            new Ir.ObjectSelector(
                Ir.Quantifier.Each,
                new([CreatureType.Angel], Controller: YouControl),
                Other: true,
                Binding: "#1"),
            With: [
                new Ir.PutCounters(
                    null,
                    new(
                        "+1/+1",
                        new Ir.Arithmetic(
                            new Ir.CountOf(
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.All,
                                    new([CreatureType.Angel], Controller: YouControl),
                                    Binding: "#2")),
                            "Minus",
                            1),
                        true))]));
}
