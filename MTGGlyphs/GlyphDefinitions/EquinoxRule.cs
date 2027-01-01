namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Equinox, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Equinox</exampledoc>
[Fallback]
public class EquinoxRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["enchanted land has \"{t}: counter target spell if it would destroy a land you control"];

    // Any spell may be the target; whether it would destroy a land of yours is asked as the ability resolves (rulings).
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.GrantAbility(
            new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Land], [AttachedBy.Enchanted]), Binding: "#1"),
            new Ir.ActivatedAbility(
                [new Ir.TapSelf()],
                new Ir.Conditional(
                    new Ir.ObjectIs(new Ir.Reference("#2", "it", "target spell"), [Ir.Distinction.WouldDestroyLandYouControl], Tense: "Is"),
                    new Ir.CounterSpell(new Ir.ObjectSelector(Ir.Quantifier.Target, new([Ir.ObjectKind.Spell]), Binding: "#2"))))));
}
