namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Modify Memory, held whole with what it means.</summary>
/// <exampledoc>Modify Memory</exampledoc>
[WholeLine]
public class ModifyMemoryLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["exchange control of two target creatures controlled by different players. if you control neither creature, draw three cards"];

    // With two players one of the two creatures is yours; you control neither where yours has gone by then.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.ExchangeControl(
                [
                    new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature], Controller: YouControl), Binding: "#1"),
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.AnyOpponent))),
                        Binding: "#2")]),
            new Ir.Conditional(
                new Ir.And(
                    [
                        new Ir.Controls(You, new Ir.Reference("#1", "it"), Negated: true),
                        new Ir.Controls(You, new Ir.Reference("#2", "it"), Negated: true)]),
                new Ir.Draw(You, 3))));
}
