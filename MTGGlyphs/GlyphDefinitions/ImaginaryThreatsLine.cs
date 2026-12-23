namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Imaginary Threats, held whole with what it means.</summary>
/// <exampledoc>Imaginary Threats</exampledoc>
[WholeLine]
public class ImaginaryThreatsLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["creatures target opponent controls attack this turn if able. during that player's next untap step, creatures they control don't untap"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.MustCombat(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([CardType.Creature], Controller: new(new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#1")))),
                ["Attack"],
                "ThisTurn"),
            new Ir.DoesntUntap(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([CardType.Creature], Controller: new(new Ir.Reference("#1", "they")))),
                new("UntapStep", Whose: new Ir.Reference("#1", "that player"), Next: true))));
}
