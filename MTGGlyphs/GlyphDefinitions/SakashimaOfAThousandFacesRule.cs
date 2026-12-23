namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Sakashima of a Thousand Faces, held whole with what it means.</summary>
/// <exampledoc>Sakashima of a Thousand Faces</exampledoc>
[Fallback]
public class SakashimaOfAThousandFacesRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you may have sakashima enter as a copy of another creature you control, except it has sakashima's other abilities"];

    public Ir.IrNode Means => new Ir.EffectLine(
        new Ir.Optional(
            new Ir.BecomeCopy(
                ThisCard,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Any,
                    new([CardType.Creature], Controller: YouControl),
                    Other: true,
                    Binding: "#2"),
                "EntersAs",
                Exceptions: [
                    new Ir.GrantAbility(
                        new Ir.Reference(null, "it"),
                        new Ir.StaticAbility(
                            new Ir.LegendRuleOff(
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.All,
                                    new([CardType.Permanent], Controller: YouControl),
                                    Binding: "#1"))))]),
            You));
}
