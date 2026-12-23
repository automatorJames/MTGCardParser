namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Avacyn's Judgment, held whole with what it means.</summary>
/// <exampledoc>Avacyn's Judgment</exampledoc>
[WholeLine]
public class AvacynsJudgmentLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => [Nib.This, " deals 2 damage divided as you choose among any number of targets. if this spell's madness cost was paid, it deals x damage divided as you choose among those permanents and/or players instead"];

    // Madness: X divided among the same targets instead.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.SpellAbility(
                new Ir.DealDamage(
                    ThisCard,
                    [
                        new(
                            2,
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Target,
                                new([Ir.ObjectKind.Any]),
                                new Ir.Special("AnyNumber"),
                                Binding: "#1"))],
                    "AsYouChoose")),
            new Ir.SpellAbility(
                new Ir.Conditional(
                    new Ir.WasCastWith(new Ir.Reference(null, "ThisSpell"), "Madness"),
                    new Ir.Instead(
                        new Ir.DealDamage(
                            ThisCard,
                            [new(new Ir.Variable("X"), new Ir.Reference("#1", "those permanents and/or players"))],
                            "AsYouChoose"))))]);
}
