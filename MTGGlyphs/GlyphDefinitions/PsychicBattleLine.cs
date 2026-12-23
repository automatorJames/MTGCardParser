namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Psychic Battle, held whole with what it means.</summary>
/// <exampledoc>Psychic Battle</exampledoc>
[WholeLine]
public class PsychicBattleLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a player chooses one or more targets, each player reveals the top card of their library. the player who reveals the card with the greatest mana value may change the target or targets. if two or more cards are tied for greatest, the target or targets remain unchanged. changing targets this way doesn't trigger abilities of permanents named ", Nib.This];

    // Whenever a spell or ability with targets is put onto the stack, each player reveals their top card; the one with the greatest mana value may change its targets.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PlayerEvent(Player(Ir.PlayerKind.AnyPlayer), "ChoosesOneOrMoreTargets"),
        new Ir.RevealContestChangesTargets());
}
