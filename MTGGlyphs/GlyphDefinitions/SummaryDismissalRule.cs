namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Summary Dismissal, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Summary Dismissal</exampledoc>
[Fallback]
public class SummaryDismissalRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["exile all other spells and counter all abilities"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Exile(new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Spell]), Other: true, Binding: "#1")),
            new Ir.CounterSpell(
                new Ir.ObjectSelector(Ir.Quantifier.All, new([StackAbilityKind.ActivatedOrTriggeredAbility]), Binding: "#2"))));
}
