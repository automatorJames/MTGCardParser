namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Gideon, Battle-Forged, held whole with what it means.</summary>
/// <exampledoc>Gideon, Battle-Forged</exampledoc>
[Fallback]
public class GideonBattleForgedRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["[+2]: up to one target creature an opponent controls attacks gideon during its controller's next turn if able"];

    // The creature must attack Gideon during its controller's next turn, while Gideon is there to be attacked (Game.MustAttack).
    public Ir.IrNode Means => new Ir.LoyaltyAbility(
        2,
        new Ir.Lasting(
            new Ir.MustCombat(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.AnyOpponent))),
                    1,
                    true,
                    Binding: "#1"),
                ["AttackThis"],
                "EachCombat"),
            new Ir.DuringPhase(
                new(
                    "Turn",
                    Whose: new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "its", "creature")),
                    Next: true))));
}
