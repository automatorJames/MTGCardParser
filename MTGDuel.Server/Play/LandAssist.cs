using MTGDuel.Server.Views;
using MTGEngine.Agents;
using MTGEngine.Core;

namespace MTGDuel.Server.Play;

/// <summary>
/// The spells a player can't cast now but could after playing a land from their hand this priority (a Plains for the
/// one-drop that needs {W}): offered as "Play Plains, then cast Optimistic Scavenger", the land play's index with the
/// spell's card, so a click on the spell plays the land and the screen then casts it. Found by playing each land on a
/// copy of the game (so a land that enters tapped, or one whose mana doesn't help, offers nothing); basic lands first.
/// </summary>
public static class LandAssist
{
    public static IReadOnlyList<ActionOption> Options(Game game, ChooseAction decision)
    {
        if (!game.CanCopy || decision.Paying is not null)
            return [];
        var state = game.State;
        var player = decision.Player;
        var castable = decision.Options.OfType<CastSpell>().Select(x => x.Card).ToHashSet();
        var lands = decision.Options.Select((option, index) => (option, index))
            .Where(x => x.option is PlayLand { Back: false } play && state.Object(play.Card) is { Zone: Zone.Hand })
            .Select(x => (Play: (PlayLand)x.option, x.index, Card: state.Object(((PlayLand)x.option).Card)))
            .DistinctBy(x => x.Card.Card.Name)
            .OrderBy(x => x.Card.Card.Supertypes.Contains("Basic") ? 0 : 1)
            .ToList();
        if (lands.Count == 0 || !state.Player(player).Hand.Any(id => state.Object(id) is { } card && !card.Card.IsLand && !castable.Contains(id)))
            return [];
        var offered = new List<ActionOption>();
        var covered = new HashSet<ObjectId>();
        foreach (var (play, index, card) in lands)
        {
            ImmutableList<LegalAction> after;
            try
            {
                var copy = game.Copy([.. state.Players.Select(_ => (IDecisionMaker)new PassiveAgent())], seed: 0);
                copy.Take(play, player);
                if (copy.State.Object(play.Card) is not { Zone: Zone.Battlefield, Tapped: false })
                    continue;
                after = copy.LegalActions(player);
            }
            catch (Exception)
            {
                // A copy that can't play the land on offers nothing; the real game is untouched.
                continue;
            }
            foreach (var cast in after.OfType<CastSpell>())
                if (!castable.Contains(cast.Card) && state.Object(cast.Card) is { Zone: Zone.Hand } spell && covered.Add(cast.Card))
                    offered.Add(new ActionOption(index, "cast", cast.Card.Value, $"Play {card.Card.Name}, then cast {spell.Card.Name}", ViaLand: true));
        }
        return offered;
    }
}
