namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Curse of Shaken Faith, held whole with what it means.</summary>
/// <exampledoc>Curse of Shaken Faith</exampledoc>
[WholeLine]
public class CurseOfShakenFaithLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever enchanted player casts a spell other than the first spell they cast each turn or copies a spell, this aura deals 2 damage to them"];

    // A spell other than the first the enchanted player casts each turn, or a copy (SpellOrdinal First, negated; OrCopy).
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.SpellCastEvent(
            Player(Ir.PlayerKind.EnchantedPlayer),
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Spell], [Not(SpellOrdinal.First)])),
            true),
        new Ir.DealDamage(ThisCard, [new(2, new Ir.Reference(null, "that player"))]));
}
