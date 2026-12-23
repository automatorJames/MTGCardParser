namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Sandswirl Wanderglyph, held whole with what it means.</summary>
/// <exampledoc>Sandswirl Wanderglyph</exampledoc>
[WholeLine]
public class SandswirlWanderglyphLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever an opponent casts a spell during their turn, they can't attack you or planeswalkers you control this turn"];

    // Two players: a spell cast on their turn stops them attacking you or your planeswalkers this turn.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.SpellCastEvent(
            Player(Ir.PlayerKind.AnyOpponent),
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Spell]))),
        new Ir.CombatRestriction(
            new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.EachOpponent)))),
            ["Attack"],
            Recipient: "YouOrYourPlaneswalkers",
            Duration: new Ir.ThisTurn()),
        new Ir.ItsPhase(new("Turn", Whose: You), true));
}
