namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Kosei, Penitent Warlord, held whole with what it means.</summary>
/// <exampledoc>Kosei, Penitent Warlord</exampledoc>
[Fallback]
public class KoseiPenitentWarlordRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["as long as kosei is enchanted, equipped, and has a counter on it, kosei has \"whenever kosei deals combat damage to an opponent, you draw that many cards and kosei deals that much damage to each other opponent"];

    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.GrantAbility(
            ThisCard,
            new Ir.TriggeredAbility(
                new Ir.ObjectEvent(ThisCard, ["DealsCombatDamageToAPlayer"]),
                Steps(new Ir.Draw(You, new Ir.Special("ThatMuch"))))),
        new Ir.And(
            [
                new Ir.ObjectIs(ThisCard, [PermanentDesignation.Enchanted], Tense: "Is"),
                new Ir.ObjectIs(ThisCard, [PermanentDesignation.Equipped], Tense: "Is"),
                new Ir.HasCountersCondition(ThisCard, new(null, 1), Tense: "Has")]));
}
