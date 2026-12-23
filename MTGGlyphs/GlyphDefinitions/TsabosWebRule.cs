namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Tsabo's Web, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Tsabo's Web</exampledoc>
[Fallback]
public class TsabosWebRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each land with an activated ability that isn't a mana ability doesn't untap during its controller's untap step"];

    // Lands with a non-mana activated ability, read as they are now (Filters AbilityPresence NonManaActivatedAbility; Game.DoesntUntap).
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.DoesntUntap(
            new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new([CardType.Land], [new("NonManaActivatedAbility", Vocabulary: "AbilityPresence")]),
                Binding: "#1"),
            new("UntapStep", Whose: new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference(null, "their")))));
}
