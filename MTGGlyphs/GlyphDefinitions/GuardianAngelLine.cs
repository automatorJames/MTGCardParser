namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Guardian Angel, held whole with what it means.</summary>
/// <exampledoc>Guardian Angel</exampledoc>
[WholeLine]
public class GuardianAngelLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["prevent the next x damage that would be dealt to any target this turn. until end of turn, you may pay {1} any time you could cast an instant. if you do, prevent the next 1 damage that would be dealt to that permanent or player this turn"];

    // Prevent the next X damage to any target this turn; until end of turn, {1}: prevent the next 1 damage to it this turn.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.PreventDamage(
                new Ir.Variable("X"),
                To: new Ir.ObjectSelector(Ir.Quantifier.Target, new([Ir.ObjectKind.Any]), Binding: "#1"),
                Duration: new Ir.ThisTurn()),
            new Ir.CreateEmblem(
                You,
                new Ir.ActivatedAbility(
                    [new Ir.PayMana(["{1}"])],
                    new Ir.PreventDamage(1, To: new Ir.Reference("#1", "that permanent or player"), Duration: new Ir.ThisTurn())),
                new Ir.UntilPhase(new("EndOfTurn")))));
}
