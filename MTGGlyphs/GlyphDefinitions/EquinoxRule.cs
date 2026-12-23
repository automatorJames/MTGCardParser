namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Equinox, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Equinox</exampledoc>
[Fallback]
public class EquinoxRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["enchanted land has \"{t}: counter target spell if it would destroy a land you control"];

    // The enchanted land counters a spell that would destroy a land you control.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.GrantAbility(
            new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Land], [AttachedBy.Enchanted]), Binding: "#1"),
            new Ir.ActivatedAbility(
                [new Ir.TapSelf()],
                new Ir.CounterSpell(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new([Ir.ObjectKind.Spell], [Ir.Distinction.WouldDestroyLandYouControl]),
                        Binding: "#2")))));
}
