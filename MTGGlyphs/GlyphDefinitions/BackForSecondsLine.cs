namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Back for Seconds, held whole with what it means.</summary>
/// <exampledoc>Back for Seconds</exampledoc>
[WholeLine]
public class BackForSecondsLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["return up to two target creature cards from your graveyard to your hand. if this spell was bargained, you may put one of those cards with mana value 4 or less onto the battlefield instead of putting it into your hand"];

    // 'instead of the hand' as a follow-up move to the battlefield.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new([Ir.ObjectKind.Card], [CardType.Creature], Zone: new("Graveyard", You)),
                    2,
                    true,
                    Binding: "#1"),
                new("Hand", You)),
            new Ir.Conditional(
                new Ir.WasCastWith(ThisCard, "Bargained"),
                new Ir.Optional(
                    new Ir.ChangeZone(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Count,
                            new(
                                [Ir.ObjectKind.Card],
                                With: [
                                    new Ir.CharacteristicBound(["ManaValue"], 4, Ir.Comparison.LessOrEqual),
                                    new Ir.Related(Ir.Relation.Among, new Ir.Reference("#1", "those cards", "card"))]),
                            1),
                        new("Battlefield")),
                    You))));
}
