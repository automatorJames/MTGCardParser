namespace ArenaMonitor.Services;

/// <summary>
/// What each arena and agent setting means, as ConsoleUtility's arena reads them (ArenaCommands, SearchOptions,
/// HeuristicAgent). Kept in step with those by hand: a setting missing here shows without an explanation.
/// </summary>
public static class Glossary
{
    public sealed record Entry(string Name, string Group, string Default, string Meaning);

    public static readonly IReadOnlyList<Entry> Agents =
    [
        new("random", "Agent", "", "Chooses uniformly among the legal choices. The floor."),
        new("heuristic", "Agent", "", "Rules of thumb: plays a land, casts each card when its role says, attacks when its plan says, blocks to survive or trade. Fast; also plays out the search's rollouts and makes the choices the search leaves to it."),
        new("search", "Agent", "", "At each key decision, tries each candidate action in copies of the game played on by heuristic agents to the end of the next turn, and keeps the one that scores best. The hidden cards are dealt again in each copy."),
        new("search-random", "Agent", "", "The search with random rollouts and a random fallback. For experiments."),
        new("tree", "Agent", "", "A tree search (ISMCTS) instead of flat rollouts. Loses to the flat search at the same budget; kept for experiments at bigger budgets."),
    ];

    public static readonly IReadOnlyList<Entry> Settings =
    [
        new("rollouts", "Search", "24", "Copies of the game played on per decision, shared among the candidates by successive halving: each round gives the remaining candidates an equal share, then drops the worse half. 24, 48 and 96 play alike; 12 is clearly weaker."),
        new("horizon", "Search", "1", "How many turns past this one a rollout plays before the board is scored. 2 played worse: the heuristic agents' play drifts from what would happen."),
        new("candidates", "Search", "10", "The most candidate actions tried at a decision. With more, it keeps passing, a land, and the costliest spells and abilities. 20 gained nothing."),
        new("targets", "Search", "3", "For a spell that targets, how many of its likeliest targets are tried as separate candidates."),
        new("combat", "Search", "on", "Try attack and block plans as candidates at the last choice before attackers or blockers are declared."),
        new("prune", "Search", "off", "Leave out candidates that are never better: mana abilities on their own, and passing when a land can be played. Measured worse alone (48.0%)."),
        new("prior", "Search", "0.02", "When the heuristic agent's own choice scores within this much of the best candidate, play it instead: rollouts can't tell such candidates apart, and its rules of thumb usually can. 0 turns it off. Worth 53.7% against none; 0.05 was no better."),
        new("keystops", "Search", "on", "Search only where acting can matter: the stack, its own main phases and combat, the opponent's combat and end step. Elsewhere the heuristic agent decides."),
        new("skips", "Search", "off", "Rollouts that end with a 'skip your next turn' still waiting (Meditate) play one more turn, so the skipped turn's cost is seen."),
        new("holdtricks", "Search", "off", "Combat tricks aren't tried with the stack empty outside the declare-blockers step (unless the heuristic would cast one): after blocks a pump is never worse, and noisy rollouts let the search pump over and over."),
        new("keepprior", "Search", "off", "The heuristic's own choice is never dropped in the halving rounds: it lasts to the final round, measured as well as the best, to be weighed by prior; and it goes first among equal scores."),
        new("eval", "Search", "standard", "The board evaluation that scores a rollout's end: the hand-set weights, or a JSON file of weights fitted by evalcheck."),
        new("read", "Search", "guesses", "How the search deals the opponent's unseen cards. By default it guesses their deck from the format's net decks, weighted by how likely each list was to produce the cards seen so far (fair). read=0 deals from their actual deck: knowing the decklist, a cheat."),
        new("threads", "Search", "all cores", "How many of one search's rollouts run at once."),
        new("iterations", "Tree", "rollouts", "The tree search's iterations per decision."),
        new("explore", "Tree", "0.5", "The tree search's exploration constant."),
        new("opplevels", "Tree", "on", "Whether the tree also branches on the opponent's choices."),
        new("instants", "Heuristic", "0.25", "Chance of casting an unclassified instant at a moment its rules don't call for, so rollouts still try them."),
        new("abilities", "Heuristic", "0.08", "Chance of activating an ability at a moment its rules don't call for."),
        new("extra", "Heuristic", "0.1", "Chance of attacking with a creature its attack plan leaves out."),
        new("yes", "Heuristic", "1", "Chance of answering yes to a yes-or-no question (kicker, a 'you may', paying for an 'unless')."),
        new("roles", "Heuristic", "on", "Cast by each card's role: threats on its own main phase, removal when the opponent has a creature, a sweeper when behind on creatures, counterspells and tricks held for their moment, instant card draw at the opponent's end step. Off: anything castable, instants now and then."),
        new("lands", "Heuristic", "on", "Choose which land to play (by the colours the hand needs) rather than the first."),
        new("abilityroles", "Heuristic", "on", "Use activated abilities by role too."),
        new("mulligan", "Heuristic", "on", "Mulligan hands with too few or too many lands."),
        new("fetch", "Heuristic", "on", "A fetch land counts the colours it can find, in choosing lands and what it fetches."),
        new("animate", "Heuristic", "on", "Animate creature lands to attack or block when it's safe; off animates them only at random."),
        new("ramp", "Heuristic", "on", "Activate a mana source payment doesn't tap (Lotus Petal, Gaea's Cradle) when that makes a spell castable."),
        new("reanimate", "Heuristic", "on", "Don't cast Exhume-like spells with nothing of its own to return."),
        new("removalworth", "Heuristic", "0", "Hold removal until the opponent has a creature it would kill worth at least this much by the evaluation (a 1/1 0.9, a 2/2 1.4, a 3/3 1.9); 0 spends it on any creature."),
        new("tricks", "Heuristic", "off", "Combat tricks on defence too: a blocker gets a pump half the time, as an attacker does, and a pump in combat goes on a creature that is fighting (blocking, or attacking and blocked) rather than the most valuable one."),
        new("names", "Heuristic", "on", "Name cards sensibly (Cabal Therapy, Meddling Mage): at its own hand the big creature it wants in the graveyard; at an opponent's a card it knows or has seen of theirs. Off: at random."),
        new("discard", "Heuristic", "on", "A reanimator holding a reanimation spell and a creature it can't cast soon uses a discard-cost ability (Putrid Imp) on its main phase, so the creature goes to the graveyard."),
        new("scaling", "Heuristic", "off", "A land whose mana counts permanents (Gaea's Cradle: one green for each creature) counts as making none while its controller has fewer than two of them, so a basic is played first."),
        new("mullcolors", "Heuristic", "off", "A seven-card hand is kept only with an early spell its lands can pay the colours of (a fetch land counts the basic types it finds): two Islands and only green spells is a mulligan."),
        new("curve", "Heuristic", "off", "On its main phase, the costliest of the spells that together use the most of its mana is cast first (two two-drops over a three-drop with four lands), so mana isn't left unspent."),
    ];

    public static readonly IReadOnlyList<Entry> Arena =
    [
        new("pairs", "Arena", "20", "Deck pairs. Each pair is played twice, each agent taking each deck once and each seat once, so neither the better deck nor going first favours either side."),
        new("seed", "Arena", "1", "Chooses the deck pairs and seeds every game. Games are repeatable: the same seed plays the same games on any machine."),
        new("decks", "Arena", "coherent", "premodern: two playable tournament decks of different archetypes from decks/premodern. Otherwise random two-colour castable corpus decks."),
        new("deck", "Arena", "any", "An archetype (any part of its name, such as Storm): every pair's first deck is one of it, so A plays it in half the games and faces it in the rest. For measuring a change that matters to one deck."),
        new("maxturns", "Arena", "40", "A game still going at this turn is a draw (half a win)."),
        new("stop", "Arena", "off", "Stop starting games once the deck pairs one side took both games of settle who's better at 99% (at least ten such pairs)."),
        new("parallel", "Arena", "cores/2", "Games this machine plays at once (a game averages about a core; its rollouts' bursts use the rest). With workers, 0 leaves this machine out of the pool."),
        new("workers", "Arena", "off", "1: play on a pool of boxes, this machine and every machine in keys.json running the MTGBotWorker service, each taking batches from one queue and playing them in a process of its own."),
    ];

    public static Entry? Find(string name) => Settings.Concat(Arena).Concat(Agents).FirstOrDefault(x => x.Name == name);
}
