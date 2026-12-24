namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Peace Talks, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Peace Talks</exampledoc>
[Fallback]
public class PeaceTalksRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["this turn and next turn, creatures can't attack, and players and permanents can't be the targets of spells or activated abilities"];

    // Triggered abilities may still target them.
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.Lasting(
            Steps(
                new Ir.CombatRestriction(new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature])), ["Attack"]),
                new Ir.CantBeTargeted(
                    new Ir.Union(
                        [Player(Ir.PlayerKind.Players), new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Permanent]))]),
                    ["Spells", "ActivatedAbilities"])),
            new Ir.UntilPhase(new("NextTurn", "End"))));
}
