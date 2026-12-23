namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Yidris, Maelstrom Wielder, held whole with what it means.</summary>
/// <exampledoc>Yidris, Maelstrom Wielder</exampledoc>
[WholeLine]
public class YidrisMaelstromWielderLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever yidris deals combat damage to a player, as you cast spells from your hand this turn, they gain cascade. (when you cast the spell, exile cards from the top of your library until you exile a nonland card that costs less. you may cast it without paying its mana cost. put the exiled cards on the bottom in a random order"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["DealsCombatDamageToAPlayer"]),
        new Ir.Pump(
            new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new([Ir.ObjectKind.Spell], With: [new Ir.CastBy(You, "Cast", ThisTurn: true), new Ir.CastFrom(new("Hand", You))])),
            Keywords: [new("Cascade")],
            Duration: new Ir.ThisTurn()));
}
