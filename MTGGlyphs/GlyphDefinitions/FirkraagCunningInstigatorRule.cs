namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Firkraag, Cunning Instigator, held whole with what it means.</summary>
/// <exampledoc>Firkraag, Cunning Instigator</exampledoc>
[Fallback]
public class FirkraagCunningInstigatorRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a creature deals combat damage to one of your opponents, if that creature had to attack this combat, you put a +1/+1 counter on firkraag and you draw a card"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature]), Binding: "#1"),
            ["DealsCombatDamageToAnOpponent"]),
        Steps(new Ir.PutCounters(ThisCard, new("+1/+1", 1)), new Ir.Draw(You, 1)),
        new Ir.HadToAttack(new Ir.Reference("#1", "that creature")));
}
