namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Finale of Promise, held whole with what it means.</summary>
/// <exampledoc>Finale of Promise</exampledoc>
[WholeLine]
public class FinaleOfPromiseLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you may cast up to one target instant card and/or up to one target sorcery card from your graveyard each with mana value x or less without paying their mana costs. if a spell cast this way would be put into your graveyard, exile it instead. if x is 10 or more, copy each of those spells twice. you may choose new targets for the copies"];

    // The two casts, then (x 10 or more) each spell cast this way copied twice with new targets; the exile-instead rider rides the play.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.SpellAbility(
                Steps(
                    new Ir.PlayCard(
                        You,
                        new Ir.Union(
                            [
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.Target,
                                    new(
                                        [Ir.ObjectKind.Card],
                                        [CardType.Instant],
                                        With: [
                                            new Ir.CharacteristicBound(
                                                ["ManaValue"],
                                                new Ir.Variable("X"),
                                                Ir.Comparison.LessOrEqual)],
                                        Zone: new("Graveyard", You)),
                                    1,
                                    true,
                                    Binding: "#1"),
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.Target,
                                    new(
                                        [Ir.ObjectKind.Card],
                                        [CardType.Sorcery],
                                        With: [
                                            new Ir.CharacteristicBound(
                                                ["ManaValue"],
                                                new Ir.Variable("X"),
                                                Ir.Comparison.LessOrEqual)],
                                        Zone: new("Graveyard", You)),
                                    1,
                                    true,
                                    Binding: "#2")],
                            Ir.Connective.AndOr),
                        Free: true),
                    new Ir.Conditional(
                        new Ir.CompareCount(new Ir.Variable("X"), Ir.Comparison.GreaterOrEqual, 10),
                        new Ir.CopySpell(
                            new Ir.Union([new Ir.Reference("#1", "those spells"), new Ir.Reference("#2", "those spells")]),
                            2,
                            true)))),
            new Ir.ReplacementAbility(
                new Ir.Replacement(
                    new Ir.ObjectEvent(new Ir.Reference(null, "SpellCastThisWay"), ["IsPutIntoAGraveyard"]),
                    new Ir.Exile(new Ir.Reference(null, "it"))))]);
}
