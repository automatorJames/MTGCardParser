namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Maddening Hex, held whole with what it means.</summary>
/// <exampledoc>Maddening Hex</exampledoc>
[WholeLine]
public class MaddeningHexLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever enchanted player casts a noncreature spell, roll a d6. this aura deals damage to that player equal to the result. then attach this aura to another one of your opponents chosen at random"];

    // There is no other opponent for it to move to.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.SpellCastEvent(
            Player(Ir.PlayerKind.EnchantedPlayer),
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Spell], [Not(CardType.Creature)]))),
        Steps(
            new Ir.RollDice(You, 1, 6),
            new Ir.DealDamage(ThisCard, [new(new Ir.Special("LastDieRoll"), Player(Ir.PlayerKind.EnchantedPlayer))])));
}
