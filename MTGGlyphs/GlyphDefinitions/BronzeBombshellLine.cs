namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Bronze Bombshell, held whole with what it means.</summary>
/// <exampledoc>Bronze Bombshell</exampledoc>
[WholeLine]
public class BronzeBombshellLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when a player other than this creature's owner controls it, that player sacrifices it. if the player does, this creature deals 7 damage to the player"];

    // State trigger: controlled by a player other than its owner; that player sacrifices it, and if they do it deals 7 damage to them.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ConditionEvent(new Ir.IsKind(ThisCard, [], Qualified: new(With: [new Ir.OwnedByController(true)]))),
        Steps(
            new Ir.Sacrifice(You, ThisCard),
            new Ir.Conditional(new Ir.OutcomeCondition(You, "Did"), new Ir.DealDamage(ThisCard, [new(7, You)]))));
}
