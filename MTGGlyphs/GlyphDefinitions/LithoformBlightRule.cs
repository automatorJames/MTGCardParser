namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Lithoform Blight, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Lithoform Blight</exampledoc>
[Fallback]
public class LithoformBlightRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["enchanted land loses all land types and abilities and has \"{t}: add {c}\" and \"{t}, pay 1 life: add one mana of any color"];

    public Ir.IrNode Means => new Ir.StaticAbility(
        Steps(
            new Ir.LoseAllAbilities(
                new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Land], [AttachedBy.Enchanted]), Binding: "#1")),
            new Ir.BecomesAspect(new Ir.Reference("#1", "enchanted land"), [new Ir.Term("AllLandTypes", "TypeDesignation")], Negated: true),
            new Ir.GrantAbility(
                new Ir.Reference("#1", "enchanted land"),
                new Ir.ActivatedAbility([new Ir.TapSelf()], new Ir.AddMana([new Ir.ManaAmount(["{c}"])]))),
            new Ir.GrantAbility(
                new Ir.Reference("#1", "enchanted land"),
                new Ir.ActivatedAbility([new Ir.TapSelf(), new Ir.PayLife(1)], new Ir.AddMana([new Ir.ManaChoice(1, "AnyColor")])))));
}
