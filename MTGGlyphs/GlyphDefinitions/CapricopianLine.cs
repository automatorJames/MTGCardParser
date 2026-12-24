namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Capricopian, held whole with what it means.</summary>
/// <exampledoc>Capricopian</exampledoc>
[WholeLine]
public class CapricopianLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{2}: put a +1/+1 counter on this creature, then you may reselect which player this creature is attacking. only the player this creature is attacking may activate this ability and only during the declare attackers step. (it can't attack its controller"];

    // Attacking the one opponent there is; attacking a planeswalker, no player may activate it (its ruling).
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.ActivatedAbility([new Ir.PayMana(["{2}"])], new Ir.PutCounters(ThisCard, new("+1/+1", 1))),
            new Ir.ActivationLimits(
                [
                    new("OpponentsOnly"),
                    new("During", new("DeclareAttackersStep")),
                    new("If", If: new Ir.IsKind(ThisCard, [CardType.Creature], Qualified: new(With: [new Ir.InCombatWith(Player(Ir.PlayerKind.AnyPlayer), "Attacking")])))])]);
}
