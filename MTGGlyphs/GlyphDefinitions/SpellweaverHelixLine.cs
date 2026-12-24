namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Spellweaver Helix, held whole with what it means.</summary>
/// <exampledoc>Spellweaver Helix</exampledoc>
[WholeLine]
public class SpellweaverHelixLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a player casts a card, if it has the same name as one of the cards exiled with this artifact, you may copy the other. if you do, you may cast the copy without paying its mana cost"];

    // Casting one exiled card's name copies the other, cast free; one copy where both have that name (ruling).
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.SpellCastEvent(
            Player(Ir.PlayerKind.AnyPlayer),
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Spell], [new("Nontoken", Vocabulary: "Kind")]))),
        Steps(
            new Ir.Optional(
                new Ir.Conditional(
                    new Ir.CountCondition(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new(
                                [Ir.ObjectKind.Card],
                                With: [
                                    new Ir.Related(Ir.Relation.ExiledWith, ThisCard),
                                    new Ir.SharesCharacteristic("Name", new Ir.Reference(null, "it"))])),
                        Ir.Comparison.GreaterOrEqual,
                        2),
                    new Ir.CopySpell(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Count,
                            new([Ir.ObjectKind.Card], With: [new Ir.Related(Ir.Relation.ExiledWith, ThisCard)]),
                            1)),
                    new Ir.CopySpell(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new(
                                [Ir.ObjectKind.Card],
                                With: [
                                    new Ir.Related(Ir.Relation.ExiledWith, ThisCard),
                                    new Ir.SharesCharacteristic("Name", new Ir.Reference(null, "it"), true)])))),
                You),
            new Ir.Conditional(
                new Ir.OutcomeCondition(You, "Did"),
                new Ir.Optional(
                    new Ir.PlayCard(You, new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Copy])), Free: true),
                    You))),
        new Ir.ThereAre(
            new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new(
                    [Ir.ObjectKind.Card],
                    With: [
                        new Ir.Related(Ir.Relation.ExiledWith, ThisCard),
                        new Ir.SharesCharacteristic("Name", new Ir.Reference(null, "it"))]))));
}
