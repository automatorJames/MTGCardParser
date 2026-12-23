namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Ayesha Tanaka, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Ayesha Tanaka</exampledoc>
[Dependent]
public class AyeshaTanakaEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["counter target activated ability from an artifact source unless that ability's controller pays {w}"];

    public Ir.IrNode Means => new Ir.UnlessPaid(
        new Ir.CounterSpell(
            new Ir.ObjectSelector(
                Ir.Quantifier.Target,
                new(
                    [StackAbilityKind.ActivatedAbility],
                    With: [new Ir.Related(Ir.Relation.AbilityOf, new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Artifact])))]),
                Binding: "#1")),
        new(
            new Ir.PayMana(["{w}"]),
            new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "that ability", "ability"))));
}
