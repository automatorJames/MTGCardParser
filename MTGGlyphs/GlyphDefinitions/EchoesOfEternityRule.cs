namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Echoes of Eternity, held whole with what it means.</summary>
/// <exampledoc>Echoes of Eternity</exampledoc>
[Fallback]
public class EchoesOfEternityRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if a triggered ability of a colorless spell you control or another colorless permanent you control triggers, that ability triggers an additional time"];

    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.AdditionalTriggers(
            null,
            null,
            new Ir.Union(
                [
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Spell], [ManaColor.Colorless], YouControl)),
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([CardType.Permanent], [ManaColor.Colorless], YouControl),
                        Other: true)],
                Ir.Connective.Or)));
}
