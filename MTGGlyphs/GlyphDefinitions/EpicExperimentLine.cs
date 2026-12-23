namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Epic Experiment, held whole with what it means.</summary>
/// <exampledoc>Epic Experiment</exampledoc>
[WholeLine]
public class EpicExperimentLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["exile the top x cards of your library. you may cast instant and sorcery spells with mana value x or less from among them without paying their mana costs. then put all cards exiled this way that weren't cast into your graveyard"];

    // The cards not cast are read as the rest.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    new Ir.Variable("X"),
                    Binding: "#1")),
            new Ir.Optional(
                new Ir.PlayCard(
                    You,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new(
                            [Ir.ObjectKind.Card],
                            With: [
                                new Ir.Related(Ir.Relation.Among, new Ir.Reference("#1", "them")),
                                new Ir.QualifierChoice([CardType.Instant, CardType.Sorcery]),
                                new Ir.CharacteristicBound(["ManaValue"], new Ir.Variable("X"), Ir.Comparison.LessOrEqual)])),
                    Free: true),
                You),
            new Ir.ChangeZone(new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card])), new("Graveyard", You))));
}
