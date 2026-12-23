namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Booby Trap, held whole with what it means.</summary>
/// <exampledoc>Booby Trap</exampledoc>
[WholeLine]
public class BoobyTrapLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when the chosen player draws a card with the chosen name, sacrifice this artifact. if you do, this artifact deals 10 damage to that player"];

    // Only a draw of the chosen name sets it off.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.EffectEvent(
            new Ir.Draw(Player(Ir.PlayerKind.Chosen), 1, Filter: new([Ir.ObjectKind.Card], With: [new Ir.OfChosen("Name")]))),
        Steps(
            new Ir.Sacrifice(You, ThisCard),
            new Ir.Conditional(
                new Ir.OutcomeCondition(You, "Did"),
                new Ir.DealDamage(ThisCard, [new(10, new Ir.Reference(null, "that player"))]))));
}
