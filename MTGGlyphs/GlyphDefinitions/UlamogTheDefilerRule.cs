namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Ulamog, the Defiler, held whole with what it means.</summary>
/// <exampledoc>Ulamog, the Defiler</exampledoc>
[Fallback]
public class UlamogTheDefilerRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when you cast this spell, target opponent exiles the top half of their library, rounded up"];

    // Half the target opponent's library, rounded up.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Cast"]),
        new Ir.Exile(
            new Ir.ObjectSelector(
                Ir.Quantifier.Count,
                new(
                    [Ir.ObjectKind.Card],
                    [Ir.Position.Top],
                    Zone: new("Library", new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#1"))),
                new Ir.Scaled(
                    new Ir.CountOf(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new([Ir.ObjectKind.Card], Zone: new("Library", Player(Ir.PlayerKind.ThatPlayer))))),
                    "Half",
                    "Up"))));
}
