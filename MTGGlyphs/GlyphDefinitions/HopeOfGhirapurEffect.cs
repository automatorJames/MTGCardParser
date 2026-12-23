namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Hope of Ghirapur, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Hope of Ghirapur</exampledoc>
[Dependent]
public class HopeOfGhirapurEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["until your next turn, target player who was dealt combat damage by", Nib.This, "this turn can't cast noncreature spells"];

    // Any player may be targeted, not only one dealt combat damage by this creature this turn.
    public Ir.IrNode Means => new Ir.CantPlay(
        new Ir.PlayerSelector(
            Ir.PlayerKind.TargetPlayer,
            Binding: "#1",
            Where: new Ir.Happened(new Ir.PlayerAction(new Ir.Reference(null, "who"), "WasDealtCombatDamage", ThisCard), "ThisTurn")),
        "Cast",
        new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Spell], [Not(CardType.Creature)])),
        Duration: new Ir.UntilPhase(new("Turn", Whose: You, Next: true)));
}
