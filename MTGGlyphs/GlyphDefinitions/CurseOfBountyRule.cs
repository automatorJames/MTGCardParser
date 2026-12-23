namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Curse of Bounty, held whole with what it means.</summary>
/// <exampledoc>Curse of Bounty</exampledoc>
[Fallback]
public class CurseOfBountyRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each opponent attacking that player untaps all nonland permanents they control"];

    // Two players: the only opponent attacking the enchanted player does so on their own turn.
    public Ir.IrNode Means => new Ir.Conditional(
        new Ir.ItsPhase(new("Turn", Whose: You), true),
        new Ir.PlayerDoes(
            Player(Ir.PlayerKind.EachOpponent),
            new Ir.Untap(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([CardType.Permanent], [Not(CardType.Land)], new(new Ir.Reference(null, "they"))),
                    Binding: "#1"))));
}
