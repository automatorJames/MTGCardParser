namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of False Orders, held whole with what it means.</summary>
/// <exampledoc>False Orders</exampledoc>
[WholeLine]
public class FalseOrdersLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["remove target creature defending player controls from combat. creatures it was blocking that had become blocked by only that creature this combat become unblocked. you may have it block an attacking creature of your choice"];

    // Unblocks what only it blocked; you may have it block an attacker of your choice.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.RemoveFromCombat(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.DefendingPlayer))),
                    Binding: "#1"),
                true),
            new Ir.BlocksAttacker(new Ir.Reference("#1", "it"), You, true)));
}
