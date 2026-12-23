namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Sudden Substitution, held whole with what it means.</summary>
/// <exampledoc>Sudden Substitution</exampledoc>
[WholeLine]
public class SuddenSubstitutionLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["exchange control of target noncreature spell and target creature. then the spell's controller may choose new targets for it"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.ExchangeControl(
                [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new([Ir.ObjectKind.Spell], [Not(CardType.Creature)]),
                        Binding: "#1"),
                    new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), Binding: "#2")]),
            new Ir.Optional(
                new Ir.ChangeTargets(new Ir.Reference("#1", "it")),
                new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "that spell")))));
}
