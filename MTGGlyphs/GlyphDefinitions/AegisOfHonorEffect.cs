namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Aegis of Honor, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Aegis of Honor</exampledoc>
/// <examplecapture>the next time an instant or sorcery spell would deal damage to you this turn, that spell deals that damage to its controller instead</examplecapture>
[Dependent]
public class AegisOfHonorEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["the next time an instant or sorcery spell would deal damage to you this turn, that spell deals that damage to its controller instead"];

    public Ir.IrNode Means => new Ir.Replacement(
        new Ir.WouldHappen(
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new([Ir.ObjectKind.Spell], With: [new Ir.QualifierChoice([CardType.Instant, CardType.Sorcery])]),
                Binding: "#1"),
            new Ir.DealDamage(new Ir.Reference("#1", "that spell", "spell"), [new(null, You)])),
        new Ir.Instead(
            new Ir.DealDamage(
                new Ir.Reference("#1", "that spell", "spell"),
                [
                    new(
                        new Ir.Special("ThatMuch"),
                        new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "its", "spell")))])),
        new Ir.ThisTurn(),
        true);
}
