namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Vault 112: Sadistic Simulation, held whole with what it means.</summary>
/// <exampledoc>Vault 112: Sadistic Simulation</exampledoc>
[WholeLine]
public class Vault112SadisticSimulationLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["iii — pay any amount of {e}. if you paid one or more {e} this way, shuffle your library, then exile that many cards from the top. you may play one of those cards without paying its mana cost"];

    public Ir.IrNode Means => new Ir.ChapterAbility(
        [3],
        Steps(
            new Ir.Optional(new Ir.PayCost(new Ir.PayAnyAmount("Energy"), You), You),
            new Ir.Conditional(
                new Ir.OutcomeCondition(You, "Did"),
                new Ir.LetVariable(
                    Steps(
                        new Ir.Shuffle(You),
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
                                    Ir.Quantifier.Count,
                                    new(
                                        [Ir.ObjectKind.Card],
                                        With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#1", "those cards"))]),
                                    1),
                                Free: true),
                            You)),
                    "X",
                    new Ir.Special("ThatMuch")))));
}
