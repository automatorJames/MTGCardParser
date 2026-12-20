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
        Rule<G.CommanderOnlyText>((g, ctx) => null);
        // "Partner with X" is more than a pairing: when the creature enters, target player may search their library for X, put it
        // into their hand, then shuffle. That half plays in any game.
        Rule<G.PartnerWith>((g, ctx) =>
        {
            var text = ctx.TextOf(g) ?? "";
            var name = text["partner with ".Length..].Split(" (")[0].Trim();
            var player = new PlayerSelector(PlayerKind.TargetPlayer);
            var found = new ObjectSelector(Quantifier.Those, new ObjectFilter(Kinds: [new Term("Card", "ObjectKind")], Qualifiers: [new Qualifier("Found", Vocabulary: "Provenance")]));
            return new TriggeredAbility(new ObjectEvent(new Self(), ["EntersTheBattlefield"]),
                new SearchLibrary(player, "Library", [new ObjectSelector(Quantifier.Count, new ObjectFilter(With: [new Named(name)], Zone: new ZoneRef("Library")), new Fixed(1))],
                    Reveal: true, Placement: new ChangeZone(found, new ZoneRef("Hand")), Ending: new Shuffle(), Optional: true));
        });
    }
}
