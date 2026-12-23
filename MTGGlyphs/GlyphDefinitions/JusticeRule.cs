namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Justice, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Justice</exampledoc>
[Fallback]
public class JusticeRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a red creature or spell deals damage, this enchantment deals that much damage to that creature's or spell's controller"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new([CardType.Creature, Ir.ObjectKind.Spell], [ManaColor.Red]),
                Binding: "#1"),
            ["DealsDamage"]),
        new Ir.DealDamage(
            ThisCard,
            [
                new(
                    new Ir.Special("ThatMuch"),
                    new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "that creature's or spell's")))]));
}
