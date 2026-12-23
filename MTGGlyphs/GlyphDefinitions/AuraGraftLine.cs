namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Aura Graft, held whole with what it means.</summary>
/// <exampledoc>Aura Graft</exampledoc>
[WholeLine]
public class AuraGraftLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["gain control of target aura that's attached to a permanent. attach it to another permanent it can enchant"];

    // Literals AuraGraftRule, AuraGraftRule2; "it can enchant" is left to the attach rules.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.GainControl(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new(
                        [new("Aura", "PermanentSubtype")],
                        With: [
                            new Ir.Related(
                                Ir.Relation.AttachedTo,
                                new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Permanent])))]),
                    Binding: "#1")),
            new Ir.Attach(
                new Ir.Reference("#1", "it"),
                new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Permanent]), Other: true))));
}
