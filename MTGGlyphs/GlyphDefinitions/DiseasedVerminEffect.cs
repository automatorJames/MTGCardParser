namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Diseased Vermin, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Diseased Vermin</exampledoc>
/// <examplecapture>this creature deals x damage to target opponent previously dealt damage by it, where x is the number of infection counters on it</examplecapture>
[Dependent]
public class DiseasedVerminEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["this creature deals x damage to target opponent previously dealt damage by it, where x is the number of infection counters on it"];

    // Damage equal to its infection counters to a target opponent it has dealt damage to since it entered (PlayerAction WasDealtDamage by Self, Span Previously: the game's kept events since it last changed zones).
    public Ir.IrNode Means => new Ir.DealDamage(
        ThisCard,
        [
            new(
                new Ir.CountOf(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new(
                            [Ir.ObjectKind.Counter],
                            [new("infection", Vocabulary: "CounterKind")],
                            With: [new Ir.Related(Ir.Relation.On, ThisCard)]))),
                new Ir.PlayerSelector(
                    Ir.PlayerKind.TargetOpponent,
                    Binding: "#1",
                    Where: new Ir.Happened(new Ir.PlayerAction(new Ir.Reference(null, "who"), "WasDealtDamage", ThisCard), "Previously")))]);
}
