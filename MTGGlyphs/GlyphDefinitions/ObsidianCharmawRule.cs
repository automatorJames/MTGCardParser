namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Obsidian Charmaw, held whole with what it means.</summary>
/// <exampledoc>Obsidian Charmaw</exampledoc>
[Fallback]
public class ObsidianCharmawRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["this spell costs {1} less to cast for each land your opponents control that could produce {c}"];

    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.CostModification(
            ThisCard,
            new(["{1}"]),
            "Less",
            "Cast",
            new Ir.CountOf(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new(
                        [CardType.Land],
                        [new("CouldProduceColorless", Vocabulary: "LandProduction")],
                        new(Player(Ir.PlayerKind.YourOpponents)))))));
}
