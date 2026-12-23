namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Scholar of the Lost Trove, held whole with what it means.</summary>
/// <exampledoc>Scholar of the Lost Trove</exampledoc>
[WholeLine]
public class ScholarOfTheLostTroveLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature enters, you may cast target instant, sorcery, or artifact card from your graveyard without paying its mana cost. if an instant or sorcery spell cast this way would be put into your graveyard, exile it instead"];

    // As Goblin Dark-Dwellers.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.TriggeredAbility(
                new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
                new Ir.Optional(
                    new Ir.PlayCard(
                        You,
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Target,
                            new(
                                [Ir.ObjectKind.Card],
                                With: [new Ir.QualifierChoice([CardType.Instant, CardType.Sorcery, CardType.Artifact])],
                                Zone: new("Graveyard", You))),
                        Free: true),
                    You)),
            new Ir.ReplacementAbility(
                new Ir.Replacement(
                    new Ir.ObjectEvent(new Ir.Reference(null, "ThatSpell"), ["IsPutIntoAGraveyard"]),
                    new Ir.Exile(ThisCard)))]);
}
