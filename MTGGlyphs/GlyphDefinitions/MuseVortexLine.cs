namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Muse Vortex, held whole with what it means.</summary>
/// <exampledoc>Muse Vortex</exampledoc>
[WholeLine]
public class MuseVortexLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["exile the top x cards of your library. you may cast an instant or sorcery spell with mana value x or less from among them without paying its mana cost. then put the exiled instant and sorcery cards that weren't cast this way into your hand and the rest on the bottom of your library in a random order"];

    // As Epic Experiment, for one spell.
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
                        Ir.Quantifier.Any,
                        new(
                            [Ir.ObjectKind.Card],
                            With: [
                                new Ir.Related(Ir.Relation.Among, new Ir.Reference("#1", "them")),
                                new Ir.QualifierChoice([CardType.Instant, CardType.Sorcery]),
                                new Ir.CharacteristicBound(["ManaValue"], new Ir.Variable("X"), Ir.Comparison.LessOrEqual)])),
                    Free: true),
                You),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new(
                        [Ir.ObjectKind.Card],
                        With: [
                            new Ir.Related(Ir.Relation.Is, new Ir.Reference("#1", "them")),
                            new Ir.QualifierChoice([CardType.Instant, CardType.Sorcery])],
                        Zone: new("Exile"))),
                new("Hand", You)),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new(
                        [Ir.ObjectKind.Card],
                        With: [new Ir.Related(Ir.Relation.Is, new Ir.Reference("#1", "them"))],
                        Zone: new("Exile"))),
                new("Library", You, "Bottom", "RandomOrder"))));
}
