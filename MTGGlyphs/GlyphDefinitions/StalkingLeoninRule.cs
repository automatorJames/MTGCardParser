namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Stalking Leonin, held whole with what it means.</summary>
/// <exampledoc>Stalking Leonin</exampledoc>
[Fallback]
public class StalkingLeoninRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["reveal the player you chose: exile target creature that's attacking you if it's controlled by the chosen player"];

    // Revealing the choice is a free once-only exile of a creature attacking you; whoever has the Leonin without having chosen has nobody to reveal, and so no target.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [],
        new Ir.Exile(
            new Ir.ObjectSelector(
                Ir.Quantifier.Target,
                new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.Chosen)), With: [new Ir.InCombatWith(You, "Attacking")]),
                Binding: "#1")));
}
