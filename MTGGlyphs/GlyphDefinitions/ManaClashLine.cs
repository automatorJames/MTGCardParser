namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Mana Clash, held whole with what it means.</summary>
/// <exampledoc>Mana Clash</exampledoc>
[WholeLine]
public class ManaClashLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you and target opponent each flip a coin. ", Nib.This, " deals 1 damage to each player whose coin comes up tails. repeat this process until both players' coins come up heads on the same flip"];

    // FlipCoin of several players: each flips, Last is the players whose coin came up tails, WonLastFlip that none did; the process repeats while one did.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.FlipCoin(new Ir.Union([You, new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#1")])),
            new Ir.DealDamage(ThisCard, [new(1, new Ir.Reference(null, "those players"))]),
            new Ir.Conditional(new Ir.OutcomeCondition(You, "LostFlip"), new Ir.Repeat())));
}
