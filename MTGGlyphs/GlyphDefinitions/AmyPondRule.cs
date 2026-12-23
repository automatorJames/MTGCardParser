namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Amy Pond, held whole with what it means.</summary>
/// <exampledoc>Amy Pond</exampledoc>
[Fallback]
public class AmyPondRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever ", Nib.This, " deals combat damage to a player, choose a suspended card you own and remove that many time counters from it"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["DealsCombatDamageToAPlayer"]),
        new Ir.RemoveCounters(
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Card], Zone: new("Exile", You, State: "Suspended"))),
            new("time", new Ir.Special("ThatMany"))));
}
