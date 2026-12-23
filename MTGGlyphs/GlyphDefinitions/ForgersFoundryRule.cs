namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Forger's Foundry, held whole with what it means.</summary>
/// <exampledoc>Forger's Foundry</exampledoc>
[Fallback]
public class ForgersFoundryRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when you spend this mana to cast an instant or sorcery spell with mana value 3 or less, you may exile that spell instead of putting it into its owner's graveyard as it resolves"];

    public Ir.IrNode Means => new Ir.ManaSpentRider(
        new Ir.ObjectSelector(
            Ir.Quantifier.Any,
            new(
                [Ir.ObjectKind.Spell],
                With: [
                    new Ir.QualifierChoice([CardType.Instant, CardType.Sorcery]),
                    new Ir.CharacteristicBound(["ManaValue"], 3, Ir.Comparison.LessOrEqual)])),
        new Ir.Optional(new Ir.ExileAsItResolves(new Ir.Reference(null, "it")), You),
        true);
}
