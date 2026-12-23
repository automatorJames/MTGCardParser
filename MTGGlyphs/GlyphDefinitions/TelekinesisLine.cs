namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Telekinesis, held whole with what it means.</summary>
/// <exampledoc>Telekinesis</exampledoc>
[WholeLine]
public class TelekinesisLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["tap target creature. prevent all combat damage that would be dealt by that creature this turn. it doesn't untap during its controller's next two untap steps"];

    // Only the next untap step is skipped, not two.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Tap(new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), Binding: "#1")),
            new Ir.PreventDamage(
                new Ir.Special("All"),
                "Combat",
                Source: new Ir.Reference("#1", "that creature"),
                Duration: new Ir.ThisTurn()),
            new Ir.DoesntUntap(
                new Ir.Reference("#1", "that creature"),
                new(
                    "UntapStep",
                    Whose: new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "that creature")),
                    Next: true),
                Steps: 2)));
}
