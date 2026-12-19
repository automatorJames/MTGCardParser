namespace MTGRulesIR.Lowering;

/// <summary>
/// Commander-only text, which the game (two-player, not Commander) has no use for: the pairing abilities that let a deck
/// have two commanders (partner with its reminder text, partner—survivors, choose a background, doctor's companion,
/// friends forever), "{this} can be your commander", and a spell's extra while its caster controls a commander ("you may
/// choose both instead", "you may cast this spell without paying its mana cost"), which no one ever does here. They lower
/// to nothing, so the line is covered and the rest of the card plays as printed.
/// </summary>
public sealed partial class Lowerer
{
    void RegisterCommander()
    {
        Rule<G.CommanderPairing>((g, ctx) => null);
        Rule<G.PartnerWithReminder>((g, ctx) => null);
        Rule<G.CommanderEligibility>((g, ctx) => null);
        Rule<G.CommanderRider>((g, ctx) => null);
    }
}
