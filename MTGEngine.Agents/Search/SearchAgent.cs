using System.Diagnostics;
using MTGEngine.Agents.Evaluation;
using MTGEngine.Agents.Heuristics;
using MTGEngine.Core;

namespace MTGEngine.Agents.Search;

/// <summary>How a <see cref="SearchAgent"/> spends its effort.</summary>
/// <param name="Rollouts">Rollouts for one decision, shared among the candidate plans.</param>
/// <param name="Horizon">Rollouts play through the end of the turn this many after the current one.</param>
/// <param name="MaxCandidates">Actions considered at most; past this, passing, one land and the costliest spells and abilities are kept.</param>
/// <param name="Parallelism">Rollouts run at once (default: the processor count).</param>
/// <param name="Seed">Seeds the redeals and the rollout agents, so a game with a search agent replays.</param>
/// <param name="Redeal">Deal the hidden cards again for each rollout (on by default); off, rollouts see the actual hidden cards.</param>
/// <param name="Combat">Try attack and block plans (<see cref="CombatPlans"/>) at the last action choice before attackers or blockers are declared.</param>
/// <param name="TargetOptions">For a spell or ability that targets, how many of its likeliest targets (by <see cref="HeuristicAgent.Rank"/>) are tried as separate candidates; 1 leaves the target to the fallback.</param>
/// <param name="Prune">Leave out candidates that are never better: mana abilities on their own, and passing when a land can be played.</param>
/// <param name="PriorMargin">When the fallback agent's own choice scores within this much of the best candidate, it's played instead: rollouts can't tell such candidates apart, and the fallback's rules of thumb (draw at the end of the opponent's turn, keep removal for an attack) usually can. 0 turns it off.</param>
/// <param name="RolloutPolicy">The agent playing both sides in rollouts, by seed (default: <see cref="RandomAgent"/>).</param>
/// <param name="Decks">Guess each opponent's deck from these lists and the cards seen (<see cref="DeckModel"/>) when dealing their unseen cards; null deals their actual cards, as if their decklist were known.</param>
/// <param name="KeyStops">Search only at the priority stops where acting can matter (<see cref="SearchAgent.KeyStop"/>) and leave the rest to the fallback: rollouts can't tell acting at those from acting at the next stop, and they cost a full search each.</param>
/// <param name="HoldTricks">Combat tricks (a pump until end of turn, a spell or an ability) aren't candidates with the stack empty outside the declare-blockers step, unless the fallback would choose one itself: after blocks the same pump is never worse, and rollouts too noisy to tell a pump from passing let the search pump again and again (Psychatog discarding its hand in its main phase).</param>
/// <param name="KeepPrior">The fallback's own choice is never halved away: it lasts to the final round, measured on as many rollouts as the best, to be weighed by <paramref name="PriorMargin"/> (which looks only at the final round), and it goes first among equal scores. Early in a game rollouts often can't tell candidates apart, and the first round's few rollouts dropped the fallback's choice on noise (a fetch land on turn one, losing to Gaea's Cradle played with no creatures).</param>
/// <param name="HoldInstants">Instants aren't candidates in its own main phases with the stack empty: one cast then could as well be cast at the start of combat (a blocker removed), in the opponent's turn, or in answer to something, and holding it keeps the opponent guessing. Rollouts too short to see that value let the search cast removal and tricks at the first chance.</param>
/// <param name="LandDrop">With a land to play, passing isn't a candidate (as with <paramref name="Prune"/>, which also leaves out lone mana abilities): rollouts too short to see a land's worth let the search pass with lands in hand, turn after turn.</param>
/// <param name="PastSkips">When a rollout reaches its horizon with a "skip your next turn" still waiting (Meditate), play one more turn, so the skipped turn's cost is seen and not only the cards drawn.</param>
/// <param name="SaveTricks">A combat trick isn't spent for a little damage (<see cref="Heuristics.Restraint.SpendsTrick"/>).</param>
/// <param name="Subsets">With up to three attackers, every subset is an attack plan (they were meant to be, and were all empty).</param>
/// <param name="Declare">Its attack is always a plan of its own, never the fallback's with its random extra attacker; and with no creature of the opponent's out, everything attacks.</param>
/// <param name="MoreBlocks">Block plans also with one attacker blocked, and with two blockers on one attacker.</param>
/// <param name="Patient">In its second main phase a permanent with nothing to do as it arrives may wait for something.</param>
/// <param name="HoldMana">In its second main phase keeping the mana of an instant it holds is weighed against casting a permanent, and chosen when much better.</param>
/// <param name="Doors">In its second main phase a room's door it can unlock isn't passed over, as a permanent it can cast isn't.</param>
/// <param name="EquipOnce">Equipment moves between its creatures once a turn at most, and not after combat.</param>
/// <param name="Careful">Not tried: an aura that can only go on its own or a warded creature, a spell's damage that kills nothing, a counterspell's other mode on its own turn, an instant in answer to its own trigger.</param>
/// <param name="Scaled">The margins by which one plan must be better than another shrink as the game is all but won or lost, where plans differ by little (<see cref="SearchAgent.Scale"/>).</param>
/// <param name="Timely">No spell is cast on the fallback's word at a stop that isn't searched (its own upkeep, the opponent's main phase), nor a flash card on its own turn when keeping it scores higher, and a counterspell's other mode isn't cast in answer to its own spell.</param>
/// <param name="Unforced">In its second main phase a permanent with nothing to do as it arrives isn't tried when another can be cast, and one cast to remove something may be kept.</param>
/// <param name="Thrift">Removal spent on a creature worth less than those the opponent is likely to play still costs something (<see cref="Spending"/>).</param>
/// <param name="Gangs">Block plans also with two blockers that may both die for a better attacker, three on one attacker, and a chump block when little life would be left.</param>
/// <param name="Fuller">With five plans or more, each gets four rollouts a round at the least, not two.</param>
/// <param name="CardWards">A target whose ward is paid with a card isn't tried with no card to pay, and counts for less.</param>
/// <param name="Later">In its first main phase, with a creature that can attack, a permanent that changes nothing about this turn's combat waits for the second.</param>
/// <param name="Trades">A creature isn't attacked with into a blocker worth less that kills it (<see cref="CombatPlans.OfferedForLess"/>) unless that's clearly better.</param>
/// <param name="WiseLands">Of its lands that only make mana, the one <see cref="Heuristics.LandChoice"/> thinks best is the only one weighed: rollouts score them alike and chose by luck.</param>
/// <param name="Second">A plan dropped while the plans were halved whose mean is above the winner's at the end is played out as often as the winner before the choice.</param>
/// <param name="Safer">What <paramref name="Trades"/> weighs an attack against may be one dropped while the plans were halved.</param>
/// <param name="Pinned">An aura that takes everything from a creature (Unable to Scream) isn't put on one that has nothing left (<see cref="Heuristics.Restraint.NothingLeft"/>).</param>
/// <param name="Gives">A target that has already all the spell or ability would give it isn't one to try, nor is the action with no other (<see cref="Heuristics.TargetIntent.GivesNothing"/>).</param>
/// <param name="Open">Of two plays that score the same, the one that keeps more open: a door is unlocked after combat, not before it, unless that's better.</param>
/// <param name="Used">Mana kept for an instant or a counterspell that most rollouts go on to cast counts for nearly what they say, not only when far better than a permanent now; a counterspell with nothing to counter yet is held for too.</param>
/// <param name="Returns">A room's door that returns a card from the graveyard (Cadaver Lab) keeps till there's one to return, as one that removes something does (<see cref="Patient"/>).</param>
/// <param name="Held">The evaluation takes a creature that stays tapped, is stunned, or can neither attack nor block for the little it's still worth, and harm aimed at one goes last among a card's targets (<see cref="Standing.Share"/>).</param>
/// <param name="Exiled">The evaluation counts a card exiled that its player may still play as a card (<see cref="Standing.Playable"/>).</param>
/// <param name="Reveals">Turning up a creature that is fighting isn't given up for the fallback's pass within a margin.</param>
/// <param name="Hidden">The evaluation counts a face-down creature for some of what it can be turned up to (<see cref="Standing.Hidden"/>).</param>
/// <param name="Doubled">Nor into two blockers that together kill it and lose at most one worth less (<see cref="CombatPlans.OfferedToTwo"/>), as with <paramref name="Trades"/>.</param>
/// <param name="Partial">With four attackers or more, attacks by some of them are plans too (off until measured).</param>
/// <param name="Valued">A creature's worth as a target for removal, and against the ones to expect, is the learned one of its card where that is known (<see cref="Worths"/>), not only its body's.</param>
/// <param name="Dear">That cost (<paramref name="Thrift"/>) is as measured on decisions played to the end, about double, with other removal in hand too, and is asked for shuffling a permanent away as well (<see cref="Spending"/>).</param>
/// <param name="Clean">Block plans also with what kills an attacker and survives, whatever bigger attacker the same creature could block instead.</param>
/// <param name="Ganged">The rollouts' players block an attacker with two creatures where they kill it for no more than one of theirs, or two worth little more, as people do, and don't attack into that; they never had, so each such attack came home (off until a match says it helps).</param>
/// <param name="Twins">Of targets alike in everything (a second Tunnel Surveyor as the first stands) one is tried, not each: two plans that are the same had two chances to score well by luck, and took passing's place among the last.</param>
/// <param name="Level">Removal that isn't well spent (<see cref="Spending.Cost"/>) loses a tie: passing is played on as long as the best, and is chosen when it scores within <paramref name="PriorMargin"/> of it.</param>
/// <param name="Mirrors">As <paramref name="Twins"/> for attacks and blocks that differ only in which of two alike creatures goes or is blocked (one of two Glimmers beside Fear of Infinity), and for the same targets named in another order.</param>
/// <param name="Through">The evaluation's clock counts only the power that gets past the blockers, and for less (<see cref="BoardView.Reaching"/>); off until a match says it helps.</param>
/// <param name="Dwindling">Its library counts for how soon it may run out from about fifteen cards down, not only the last five (<see cref="EvaluationTerms.DwindlingCost"/>).</param>
/// <param name="Arriving">What will be a creature once its time counters are gone (an impending Overlord) counts as part of that creature (<see cref="BoardView.Arriving"/>). Off until a match.</param>
/// <param name="Unhurried">What it can do at any time and changes nothing yet (turning a creature up, a flash creature, an ability) waits: past its attack for after blocks, past its turn for its opponent's, or for its own end step while a trigger there counts it. Not a creature that attacks better for being turned up.</param>
/// <param name="Explore">The chance that a searched decision is played by another of its better plans, for variety in recorded games: one within <see cref="SearchAgent.ExploreWithin"/> of the best, drawn by a softmax of the means. 0, the default, never.</param>
/// <param name="Already">A spell isn't taken for one that wins on its own when passing wins as well with no one doing anything else (attackers already declared).</param>
/// <param name="Leaf">A second judge of where a rollout ends (a model that reads the cards), mixed with <paramref name="Evaluator"/>; null for none.</param>
/// <param name="LeafWeight">The second judge's share of a rollout's worth, 0 to 1.</param>
/// <param name="Policy">A learned judgment of the plans before any rollout; null for none. With 0 <paramref name="Rollouts"/> it alone chooses among them.</param>
/// <param name="PolicyWeight">How many rollouts the policy's word on a plan counts for. Its differences between plans are used, on the level the rollouts give.</param>
/// <param name="PolicyCut">Plans the policy puts this far below its best get no rollouts; 0 for all of them.</param>
/// <param name="ValueWeight">The share of the policy's value of the position where a rollout ends, 0 to 1.</param>
/// <param name="LeafAt">With 1 or more, the learned judges' shares are of the position this many turns after the current one, which the rollout passes on its way to the <paramref name="Horizon"/>, where the evaluation judges the rest: two looks at one rollout. 0: all judge where it ends.</param>
/// <param name="Fed">Nor into a blocker that kills it and lives (<see cref="CombatPlans.Fed"/>), as with <paramref name="Trades"/>, and by a point at least.</param>
/// <param name="PutOff">What <paramref name="Later"/> keeps for the second main phase is weighed all the same where another play now would take its mana, and if it is best the mana is kept for it.</param>
/// <param name="Tappers">A creature that taps for something, kept home for that where blockers could kill it, is among the attacks to weigh, and goes when that is clearly better.</param>
/// <param name="Order">Of two plays it can pay for in one turn, the one it chose and another, both orders are carried out, and where the board differs both are played out (<see cref="SearchAgent.FirstOfTwo"/>).</param>
/// <param name="Spare">Block plans also with a creature that is little loss: one that leaves something behind as it dies, or has nothing left to do.</param>
/// <param name="Lurks">A creature it could cast as well once the attackers are declared (one with flash, or one an instant makes) isn't cast earlier in the opponent's turn unless that changes something at once (<see cref="SearchAgent.AsGoodAfterAttackers"/>).</param>
/// <param name="Lends">What a permanent's static abilities make of the others is part of its worth as a target for removal, and of what the removal is spent on (<see cref="Standing.Lent"/>): the creature that makes two others bigger goes before either.</param>
/// <param name="Midway">A flash creature that would change nothing in its own attack isn't cast in the middle of it either, but kept for the opponent's turn, as <paramref name="Unhurried"/> has it before combat.</param>
/// <param name="Blocked">Once it has attacked, what it could do as well when the blocks are made waits for them (<see cref="SearchAgent.AsGoodAfterBlocks"/>): a pump, an aura or creature with flash, an ability, a creature turned up.</param>
/// <param name="HeldAuras">An aura with flash that helps its creature is held before the attack, too, as <paramref name="HoldTricks"/> holds an instant that does (off: nothing speaks for it yet).</param>
/// <param name="Pumps">A block that a creature wins by pumping itself for the mana open, and at worst trades evenly, is made when it scores level with not blocking (<see cref="CombatPlans.WonByPumping"/>).</param>
/// <param name="Lent">A creature it controls for this turn only attacks along with whatever it attacks with (<see cref="CombatPlans.Lent"/>).</param>
/// <param name="Finishes">An attack that wins however the opponent blocks (<see cref="CombatPlans.WinningAttack"/>) and scores within a point of the best plan is made, and no rule below that keeps a creature home speaks against it.</param>
/// <param name="Along">What can't be lost by any block and isn't needed at home (<see cref="FreeAttackers"/>) goes along with an attack that scores no better than the one with it. Off: played out by strong players on 60 deals each, the larger attack of five reports won no more.</param>
/// <param name="Opening">In its first main phase, an instant that takes away the one blocker between its attack and the win is a candidate, at that blocker (<see cref="CombatPlans.Openers"/>), not held for combat.</param>
/// <param name="Within">What it is asked for while something resolves or is cast (a discard, a card to take, what to keep on top, a mode, a sacrifice, yes or no) is weighed by rollouts too, not left to the fallback (<see cref="SearchAgent.Within"/>).</param>
/// <param name="Hasty">Where its first main phase would end with a pass, a creature with haste is cast first when that takes the mana of nothing else in hand (<see cref="SearchAgent.HasteFirst"/>).</param>
/// <param name="Worn">Mana isn't paid to put an equipment on a creature it gives nothing now (<see cref="SearchAgent.WornForNothing"/>): before combat never, after it only when no spell in hand is left unpaid by it.</param>
/// <param name="Landed"><paramref name="Order"/> also looks at a permanent that only the land still to be played pays for, beside the play chosen.</param>
/// <param name="Cycled">A card isn't given up for a land (landcycling) when the lands in play pay for it and for all it holds (<see cref="SearchAgent.LandForNothing"/>).</param>
/// <param name="Unused">An untapped land isn't preferred to one that enters tapped for a spell with nothing to do now: a trick with no creature of its own, a sorcery that removes a creature with none across.</param>
/// <param name="Digs">With two lands or fewer, those in hand counted, and spells in hand waiting for more, a scry or surveil sends every other spell away, whatever the rollouts make of it (<see cref="Heuristics.LibraryTop.Digging"/>).</param>
/// <param name="Better">Of the opponent's creatures the better one is aimed at when two score level (within <paramref name="PriorMargin"/>): the one at least as good in every respect that shows, and better in one (<see cref="BetterTargets"/>).</param>
/// <param name="Lines">In its first main phase, each plan is judged with the best attack to follow it (<see cref="SearchAgent.AttackLines"/>), not the simple bot's: removal, then the attack it opens.</param>
/// <param name="Seconds">With more than 0, how long it may think in one turn, all its decisions together: each takes at most half of what is left, on fewer rollouts where the board is slow to play out, and with nothing left it goes by its rules of thumb. The choice then depends on the machine, so it is for people who wait and not for matches between bots. 0: as long as the rollouts take.</param>
public sealed record SearchOptions(
    int Rollouts = 24,
    int Horizon = 1,
    int MaxCandidates = 10,
    int? Parallelism = null,
    int Seed = 1,
    bool Redeal = true,
    bool Combat = true,
    int TargetOptions = 3,
    bool Prune = false,
    double PriorMargin = 0.02,
    BoardEvaluator Evaluator = null,
    Func<int, IDecisionMaker> RolloutPolicy = null,
    bool KeyStops = true,
    DeckModel Decks = null,
    bool PastSkips = false,
    bool HoldTricks = false,
    bool KeepPrior = false,
    bool HoldInstants = false,
    bool LandDrop = true,
    bool SaveTricks = true,
    bool Subsets = true,
    bool Declare = true,
    bool MoreBlocks = true,
    bool Patient = true,
    bool HoldMana = true,
    bool Doors = true,
    bool EquipOnce = true,
    bool Careful = true,
    bool Scaled = true,
    bool Timely = true,
    bool Unforced = true,
    bool Thrift = true,
    bool Gangs = true,
    bool Fuller = true,
    bool CardWards = true,
    bool Already = true,
    bool Later = true,
    bool Trades = true,
    bool WiseLands = true,
    bool Second = false,
    bool Safer = true,
    bool Pinned = true,
    bool Returns = true,
    bool Gives = true,
    bool Open = true,
    bool Used = true,
    bool Held = true,
    bool Exiled = true,
    bool Reveals = true,
    bool Partial = false,
    bool Hidden = true,
    bool Doubled = true,
    bool Unhurried = true,
    bool Valued = true,
    bool Through = false,
    bool Dear = true,
    double Explore = 0,
    bool Dwindling = false,
    bool Arriving = false,
    bool Ganged = false,
    bool Clean = true,
    bool Twins = true,
    bool Level = true,
    bool Mirrors = true,
    BoardEvaluator Leaf = null,
    double LeafWeight = 0.5,
    IPolicy Policy = null,
    double PolicyWeight = 8,
    double PolicyCut = 0,
    double ValueWeight = 0,
    int LeafAt = 0,
    bool Lines = false,
    StrongChoice Strong = null,
    bool Fed = true,
    bool PutOff = true,
    bool Tappers = true,
    bool Spare = true,
    bool Order = true,
    bool Lurks = true,
    bool Lends = true,
    bool Midway = true,
    bool Blocked = true,
    bool HeldAuras = false,
    bool Finishes = true,
    bool Lent = true,
    bool Pumps = true,
    bool Along = false,
    bool Opening = true,
    bool Within = false,
    bool Hasty = false,
    bool Worn = true,
    bool Landed = true,
    bool Cycled = true,
    bool Unused = true,
    bool Digs = true,
    bool Better = true,
    double Seconds = 0);

/// <summary>
/// How a close choice is played out by good players before it is made (<see cref="SearchOptions.Strong"/>, off by default; <see cref="SearchAgent.StrongPlayer"/> says who they are): the plans near the one chosen are each
/// played on, on the same deals, and the mean word on where they stand after some turns is added to the rollouts'.
/// </summary>
/// <param name="Deals">Deals a plan, the same for every plan.</param>
/// <param name="Within">Only plans the rollouts put at most this far below the one chosen.</param>
/// <param name="Plans">At most so many plans, the one chosen among them.</param>
/// <param name="Turns">The word is on the first decision after this turn and so many more.</param>
/// <param name="Weight">What a deal counts for beside the rollouts' word, which counts for 1.</param>
/// <param name="Seconds">With more than 0, it takes no longer: only the deals that every plan has been played on by then count, by the evaluation's word after one turn where the playouts got that far but not to the last (none: the choice stands). The choice then depends on the machine: 0 for a match.</param>
/// <param name="Also">A second judge, with the same say as the evaluation.</param>
/// <param name="Rollouts">Rollouts a decision of the good players, who are the same search bot otherwise (<see cref="SearchAgent.Playing"/>).</param>
/// <param name="Threads">Threads each of them searches on: one, as many of them play at once. (More for those that lag, as others end, made the wait longer, not shorter.)</param>
/// <param name="Plain">They think no further than the good players of the first matches did, whatever the bot does itself: one turn ahead (<see cref="SearchOptions.Horizon"/>), without choices on the way of a play (<see cref="SearchOptions.Within"/>) and the order of two plays (<see cref="SearchOptions.Order"/>). Quicker.</param>
public sealed record StrongChoice(int Deals, double Within = 0.02, int Plans = 3, int Turns = 2, double Weight = 1, double Seconds = 0, BoardEvaluator Also = null, int Rollouts = 8, int Threads = 1, bool Plain = false)
{
    /// <summary>As a bot's settings have it, in the arena and in the duel service: <c>closedeals</c> (0 or not given: none), <c>closewithin</c>, <c>closeplans</c>, <c>closeturns</c>, <c>closeweight</c>, <c>closeseconds</c>, <c>closerolls</c>, <c>closethreads</c>, <c>closeplain</c> (1: <see cref="Plain"/>).</summary>
    /// <param name="setting">A setting's text, or null where it isn't given.</param>
    /// <param name="also">The second judge, asked for only when choices are played out.</param>
    public static StrongChoice Read(Func<string, string> setting, Func<BoardEvaluator> also = null)
    {
        var numbers = System.Globalization.CultureInfo.InvariantCulture;
        int Whole(string key, int fallback) => setting(key) is { } text ? int.Parse(text, numbers) : fallback;
        double Real(string key, double fallback) => setting(key) is { } text ? double.Parse(text, numbers) : fallback;
        return Whole("closedeals", 0) is > 0 and var deals
            ? new(deals, Real("closewithin", 0.02), Whole("closeplans", 3), Whole("closeturns", 2), Real("closeweight", 1), Real("closeseconds", 0), also?.Invoke(), Whole("closerolls", 8), Whole("closethreads", 1), Whole("closeplain", 0) != 0)
            : null;
    }
}

/// <summary>What <see cref="PolicyModel"/> answers, for a search to ask: a trained model (<see cref="LearnedPolicy"/>), or the stand-in that searches long (<see cref="LongSearchPolicy"/>).</summary>
public interface IPolicy
{
    /// <summary>The chance of winning, and with each plan; the <paramref name="search"/> asking is there for a stand-in that plays the plans out.</summary>
    (double Value, double[] Options) Evaluate(SearchAgent search, Game game, PlayerId player, IReadOnlyList<Plan> plans, ImmutableList<LegalAction> actions);

    /// <summary>The chance of winning alone, where a rollout ends.</summary>
    double Value(GameState state, PlayerId player);
}

/// <summary>A trained model as a policy. One that hears judges (<see cref="PolicyModel.Hears"/>) is told what the hand-made one and <paramref name="judge"/> say of the position each plan leaves behind, on one deal of what is hidden.</summary>
public sealed class LearnedPolicy(PolicyModel model, PolicyModel judge = null) : IPolicy
{
    public (double Value, double[] Options) Evaluate(SearchAgent search, Game game, PlayerId player, IReadOnlyList<Plan> plans, ImmutableList<LegalAction> actions)
    {
        var input = PolicyInput.Of(game.State, player, plans, actions);
        if (model.Hears && judge is not null)
        {
            var left = search.CarriedOutOnce(game, player, plans);
            input = input with { Options = [.. input.Options.Select((x, i) => left[i] is { } there ? x with { Words = [search.Judged(there, game.State.Turn, player), search.Judged(there, game.State.Turn, player, judge.Value)] } : x)] };
        }
        return model.Evaluate(input);
    }

    public double Value(GameState state, PlayerId player) => model.Value(state, player);
}

/// <summary>A stand-in for a trained model: each plan's mean over many rollouts of a longer horizon, made worse by noise of the given standard deviation.</summary>
public sealed class LongSearchPolicy(int rollouts, int horizon, double noise) : IPolicy
{
    public (double Value, double[] Options) Evaluate(SearchAgent search, Game game, PlayerId player, IReadOnlyList<Plan> plans, ImmutableList<LegalAction> actions)
    {
        var means = search.PlayedOut(game, player, plans, rollouts, horizon);
        var luck = new Random(Seeds.Combine(game.State.Turn, search.Stats.Decisions, player.Value));
        double Normal() => Math.Sqrt(-2 * Math.Log(1 - luck.NextDouble())) * Math.Cos(2 * Math.PI * luck.NextDouble());
        return (means.Max(), [.. means.Select(x => x + noise * Normal())]);
    }

    public double Value(GameState state, PlayerId player) => BoardEvaluator.Default.WinProbability(state, player);
}

/// <summary>What a search agent did over a game: for reading where its time went.</summary>
public sealed class SearchStats
{
    public int Decisions, Searched, Rollouts, FailedRollouts, AttackPlans, BlockPlans, PriorChoices, Deferred;
    public double Seconds;

    /// <summary>The longest it took over one decision, a choice on the way (<see cref="SearchOptions.Within"/>) as well.</summary>
    public double Slowest;
    /// <summary>Of choices on the way (<see cref="SearchOptions.Within"/>): how many were weighed, answered otherwise than by the fallback, given up because no deal came to the same question, their rollouts, those thrown away, and the time.</summary>
    public int Within, WithinOtherwise, WithinGivenUp, WithinRollouts, WithinThrown;
    public double WithinSeconds;
    /// <summary>Plans left out because they are as good once the attackers are declared (<see cref="SearchOptions.Lurks"/>).</summary>
    public int Lurked;

    /// <summary>Plans left out because they are as good once the opponent has blocked (<see cref="SearchOptions.Blocked"/>).</summary>
    public int Awaited;

    /// <summary>Choices whose target was changed for a better one that scored level (<see cref="SearchOptions.Better"/>).</summary>
    public int Bettered;
}

/// <summary>
/// One candidate a search tries: an action by its index among those offered and, with passing just before combat, how
/// to attack or block when the declaration comes (null: as the fallback agent would).
/// </summary>
/// <param name="Then">What is played after it this turn, each once the stack is empty, by <see cref="SearchAgent.Key"/> (its own Action counts for nothing).</param>
public sealed record Plan(int Action, ImmutableHashSet<ObjectId> Attackers = null, ImmutableList<(ObjectId Blocker, ObjectId Attacker)> Blocks = null, ImmutableList<TargetRef> Targets = null, int? Mode = null, string ModeText = null, PlanAnswer Answer = null, ImmutableList<(string Key, Plan Plan)> Then = null)
{
    /// <param name="viewer">With a player, others' face-down cards aren't named.</param>
    public string Describe(GameState state, ImmutableList<LegalAction> actions, PlayerId? viewer = null)
    {
        // (Face down, by its number: the words are shown and recorded, and an opponent's isn't known.)
        string Name(ObjectId id) => state.Object(id) is not { } named ? id.ToString()
            : named.FaceDown && named.Zone == Zone.Battlefield ? $"face-down {id}"
            : viewer is { } player && named.FaceDown && named.Controller != player ? "a face-down card" : named.Card.Name;
        static string Front(string name) => name.Split(" // ")[0];
        // (The half or door it is: "cast Derelict Attic // Widow's Walk" was two different plans in one list. And how, for another cost.)
        string Cast(CastSpell cast)
        {
            if (state.Object(cast.Card) is not { } card || (card.FrontFace ?? card.Card) is not { } printed)
                return Name(cast.Card);
            var name = printed.Back is not { } back || cast.Alternative == Game.FusedCast || card.Transformed ? Name(cast.Card) : Game.CastsBack(cast.Alternative) ? back.Name : Front(printed.Name);
            return cast.Free || Game.CastsBack(cast.Alternative) ? name : (Game.AlternativeCostText(state, cast) ?? Game.AlternativeName(cast.Alternative)) is { } how ? $"{name} {how}" : name;
        }
        // (Of two abilities of one permanent, which.)
        string Which(ActivateAbility ability) => ability.Text is not { Length: > 0 } words || !actions.Any(x => x is ActivateAbility beside && beside.Source == ability.Source && beside.Index != ability.Index) ? ""
            : $" ({(words.Length > 40 ? words[..40] + "…" : words)})";
        var text = actions[Action] switch
        {
            CastSpell cast => $"cast {Cast(cast)}",
            UnlockDoor unlock when state.Object(unlock.Room) is { } room && Game.LockedDoors(room).FirstOrDefault(x => x.Back == unlock.Back).Face is { } door => $"unlock {Front(door.Name)}",
            PlayLand land => $"play {Name(land.Card)}",
            ActivateAbility ability => $"activate {Name(ability.Source)}{Which(ability)}",
            var other => other.ToString(),
        };
        if (ModeText is not null)
            text += $" ({ModeText})";
        if (Targets is not null)
            text += $" at {string.Join(", ", Targets.Select(x => x.IsPlayer ? $"player {x.Player}" : x.IsObject ? Name(x.Object.Value) : "a spell"))}";
        if (Answer is not null)
            text += $", {Answer.Prompt}: {(Answer.Response.Targets is { } given ? string.Join(", ", given.Select(x => x.IsObject ? Name(x.Object.Value) : x.ToString())) is { Length: > 0 } named ? named : "none" : $"{(Answer.Response.Yes ? "yes" : "no")} {Answer.Response.Index} {Answer.Response.Number}")}";
        if (Attackers is not null)
            text += Attackers.Count == 0 ? ", no attack" : $", attack with {string.Join(", ", Attackers.Select(Name))}";
        if (Blocks is not null)
            text += Blocks.Count == 0 ? ", no blocks" : $", block {string.Join(", ", Blocks.Select(x => $"{Name(x.Attacker)} with {Name(x.Blocker)}"))}";
        return text;
    }
}

/// <summary>
/// Chooses by looking ahead: at each <see cref="ChooseAction"/> with more than one distinct candidate, copies the game
/// (<see cref="Game.Copy"/>) once per candidate and rollout, deals the hidden cards again
/// (<see cref="HiddenInformation.Redeal"/>), plays the copy on a turn or so with a fast agent for both sides, and scores
/// where it ends with the board evaluation as a chance of winning. The candidate with the best average is played.
/// <para>
/// Candidates are the distinct actions offered and, at the last action choice before attackers (on its own turn) or
/// blockers (on an opponent's) are declared, passing with each of a few attack or block plans (<see cref="CombatPlans"/>).
/// A chosen plan is kept and used when the declaration comes, since a game can't be copied in the middle of combat.
/// </para>
/// <para>
/// The rollout budget is spent by successive halving: every candidate gets a few rollouts, the worse half are dropped, and
/// the rest get more. Rollout <c>j</c> uses the same redeal and the same seeds for every candidate ("common random
/// numbers"), so candidates are compared on the same luck. Every other decision (targets, modes, attackers or blockers
/// with no plan) goes to <paramref name="fallback"/>.
/// </para>
/// </summary>
public sealed partial class SearchAgent(IDecisionMaker fallback, SearchOptions options = null) : IGameDecisionMaker
{
    readonly SearchOptions _options = options ?? new SearchOptions();
    readonly BoardEvaluator _evaluator = (options?.Evaluator ?? BoardEvaluator.Default).Seeing((options ?? new SearchOptions()).Held, (options ?? new SearchOptions()).Exiled, (options ?? new SearchOptions()).Hidden, (options ?? new SearchOptions()).Through, (options ?? new SearchOptions()).Dwindling, (options ?? new SearchOptions()).Arriving);
    readonly Func<int, IDecisionMaker> _policy = options?.RolloutPolicy ?? (seed => new RandomAgent(seed));

    /// <summary>The attack or block plan chosen, for the declaration still to come this turn.</summary>
    (int Turn, ImmutableHashSet<ObjectId> Attackers)? _attackPlan;
    (int Turn, ImmutableList<(ObjectId Blocker, ObjectId Attacker)> Blocks)? _blockPlan;

    /// <summary>The targets chosen with the action just taken, for its target prompt.</summary>
    ImmutableList<TargetRef> _targetPlan;
    int? _modePlan;

    public SearchStats Stats { get; } = new();

    /// <summary>The last searched decision's estimate of the decider's chance to win: the chosen candidate's mean over its rollouts. A label for training an evaluation (evalcheck dump=).</summary>
    public double? LastValue { get; private set; }

    /// <summary>The last search's final-round candidates and their means, for the prior.</summary>
    List<(Plan Plan, double Mean)> _means = [];

    /// <summary>Every plan of the last search with its mean, those dropped on the way too (over fewer rollouts).</summary>
    List<(Plan Plan, double Mean)> _all = [];

    /// <summary>What a plan of the last search is worth on as many deals as the winner had: one dropped early is played on for it.</summary>
    Func<Plan, double> _playedOn;

    /// <summary>The last search's candidates with their rollouts and mean win chance, best first: for reading a decision.</summary>
    public IReadOnlyList<(string Plan, int Rollouts, double WinChance)> LastSearch { get; private set; } = [];

    /// <summary>Told of each searched decision as it's made (the arena's <c>record=</c>).</summary>
    public Action<SearchedDecision> OnSearched { get; set; }

    /// <summary>The last search's plans, each with its mean and number of rollouts, in the order they were tried.</summary>
    List<(Plan Plan, double? Mean, int Rollouts)> _weighed = [];

    /// <summary>Exploring's own luck, so that a game without it is as it was.</summary>
    readonly Random _exploring = new(Seeds.Combine(options?.Seed ?? 1, 0x5e4c, 0));

    /// <summary>How far below the best a plan may score and still be explored, and the softmax's temperature: a plan .03 worse is played a third as often.</summary>
    public const double ExploreWithin = 0.1, ExploreTemperature = 0.03;

    /// <summary>Another of the better plans than <paramref name="best"/>, drawn by a softmax of the means; null with none near.</summary>
    Plan Another(Plan best)
    {
        var top = _weighed.Max(x => x.Mean) ?? 0;
        var near = _weighed.Where(x => x.Mean >= top - ExploreWithin && !ReferenceEquals(x.Plan, best)).ToList();
        var weights = near.Select(x => Math.Exp((x.Mean.Value - top) / ExploreTemperature)).ToList();
        var drawn = _exploring.NextDouble() * weights.Sum();
        for (var i = 0; i < near.Count; i++)
            if ((drawn -= weights[i]) <= 0 || i == near.Count - 1)
                return near[i].Plan;
        return null;
    }

    /// <summary>The plan taken at the last decision, in words: with an attack or blocks, which.</summary>
    public string LastTaken { get; private set; }

    /// <summary>The plan of the last action it was asked for, with its targets, mode and attack; null where it answered without one.</summary>
    public Plan LastPlan { get; private set; }

    public DecisionResponse Decide(GameState state, Decision decision) => fallback.Decide(state, decision);

    internal static int? BazaarForDredge(GameState state, ChooseAction action)
    {
        var player = state.Player(action.Player);
        // Set up dredge before drawing for the turn, or at the end of the previous turn.
        if (state.Stack.Count > 0 || (state.ActivePlayer == action.Player ? state.Step != Step.Upkeep : state.Step != Step.End)
            || player.Graveyard.Any(id => state.Object(id)?.Card.Keywords.Contains("Dredge") == true)
            || !player.Hand.Any(id => state.Object(id)?.Card.Keywords.Contains("Dredge") == true))
            return null;
        var index = action.Options.FindIndex(x => x is ActivateAbility activated && state.Object(activated.Source)?.Card.Name == "Bazaar of Baghdad");
        return index < 0 ? null : index;
    }

    /// <summary>
    /// A dredge deck loots in its own main phase (Faithless Looting): its discards fill the graveyard with dredgers, and its draws
    /// can be dredged. Looked ahead, the spell only looks like a card lost. What the deck holds is its owner's to know, not its order.
    /// </summary>
    public static int? LootForDredge(GameState state, ChooseAction action)
    {
        var me = action.Player;
        var player = state.Player(me);
        if (state.ActivePlayer != me || !state.IsMainPhase || state.Stack.Count > 0)
            return null;
        var dredgers = player.Library.Concat(player.Hand).Concat(player.Graveyard)
            .Count(id => state.Object(id)?.Card.Keywords.Contains("Dredge") == true);
        if (dredgers < 4)
            return null;
        var index = action.Options.FindIndex(x => x is CastSpell cast && state.Object(cast.Card)?.Card is { } card && Loots(card));
        return index < 0 ? null : index;
    }

    /// <summary>"Draw two cards, then discard two cards": a spell that draws then discards its caster's cards.</summary>
    static bool Loots(CardDefinition card) =>
        card.Abilities.OfType<MTGRulesIR.Model.SpellAbility>().FirstOrDefault()?.Effect is MTGRulesIR.Model.Sequence { Steps: [MTGRulesIR.Model.Draw { Player: MTGRulesIR.Model.PlayerSelector { Kind: MTGRulesIR.Model.PlayerKind.You } }, MTGRulesIR.Model.Discard { Player: MTGRulesIR.Model.PlayerSelector { Kind: MTGRulesIR.Model.PlayerKind.You } }] };

    /// <summary>What it has thought in this turn, in seconds, and how long a rollout has been taking of late (<see cref="SearchOptions.Seconds"/>).</summary>
    double _thought, _pace;
    int _thoughtIn = -1;
    /// <summary>The decision it is thinking about, by the clock; null with no time to keep to.</summary>
    Stopwatch _thinking;
    /// <summary>What a decision may take however little of the turn's time is left: enough to tell a blunder.</summary>
    const double LeastSeconds = 0.08;

    public DecisionResponse Decide(Game game, Decision decision)
    {
        if (_options.Seconds <= 0)
            return Heuristics.Companions.RatherThanPass(game.State, decision, Decided(game, decision));
        if (game.State.Turn != _thoughtIn)
            (_thoughtIn, _thought) = (game.State.Turn, 0);
        _thinking = Stopwatch.StartNew();
        try
        {
            return Heuristics.Companions.RatherThanPass(game.State, decision, Decided(game, decision));
        }
        finally
        {
            _thought += _thinking.Elapsed.TotalSeconds;
            _thinking = null;
        }
    }

    /// <summary>For how many more rollouts there is time, at their pace of late, in half of what is left of the turn's: as many as one likes with no time to keep to.</summary>
    int Affords => _thinking is null ? int.MaxValue : (int)Math.Clamp(Left / 2 / (_pace > 0 ? _pace : UnknownPace), 0, 1_000_000);

    /// <summary>What is left of the turn's time, in seconds.</summary>
    double Left => _options.Seconds - _thought - _thinking.Elapsed.TotalSeconds;

    /// <summary>What a rollout is taken to last before any has been timed.</summary>
    const double UnknownPace = 0.005;

    DecisionResponse Decided(Game game, Decision decision)
    {
        var state = game.State;
        if (decision is ChooseAction { Paying: null })
            LastPlan = null;
        if (_options.Within)
            game.Remember();
        switch (decision)
        {
            case ChooseAttackers attackers when _attackPlan is { } plan && plan.Turn == state.Turn:
                _attackPlan = null;
                return HeuristicAgent.AtPlaneswalkers(state, attackers, attackers.Candidates.Where(plan.Attackers.Contains).ToList());
            case ChooseBlockers blockers when _blockPlan is { } plan && plan.Turn == state.Turn:
                _blockPlan = null;
                return new DecisionResponse(Blocks: Legal(plan.Blocks, blockers));
            case ChooseTargets targets when _targetPlan is { } chosen && targets.Prompt == "Choose a target":
                _targetPlan = null;
                return chosen.Where(targets.Candidates.Contains).ToList() is { Count: > 0 } legal && legal.Count >= targets.Min
                    ? DecisionResponse.Of(legal.Take(targets.Max))
                    : fallback.Decide(state, decision);
            case ChooseOne { Prompt: ModePrompt } modes when _modePlan is { } mode && mode < modes.Options.Count:
                _modePlan = null;
                return DecisionResponse.Choose(mode);
            case ChooseAction { Paying: not null }:
                return fallback.Decide(state, decision);
            // (Not weighed: a few rollouts can't tell one life from one mana.)
            case ChooseAction choose when Heuristics.PaysBeforehand.Due(state, choose) is { } due:
                return DecisionResponse.Choose(due);
            case ChooseAction choose when BazaarForDredge(state, choose) is { } bazaar:
                return DecisionResponse.Choose(bazaar);
            case ChooseAction choose when LootForDredge(state, choose) is { } loot:
                return DecisionResponse.Choose(loot);
            case ChooseAction choose when game.CanCopy:
                _targetPlan = null;
                _modePlan = null;
                break;
            default:
                // (Asked of the rollouts, a spell it can cast at its next turn is worth more than the land it doesn't find: 56% against 52%, where good players won 24% and 37%.)
                if (_options.Digs && decision is ChooseTargets look && Heuristics.LibraryTop.Digging(state, look) is { } dug)
                    return DecisionResponse.Of(dug);
                return _options.Within && Within(game, decision) is { } answered ? answered : fallback.Decide(state, decision);
        }

        var action = (ChooseAction)decision;
        Stats.Decisions++;
        LastOrder = null;
        // (Out of time: what is left of the turn goes by rule of thumb.)
        if (_options.KeyStops && !KeyStop(state, action.Player) || _options.Seconds > 0 && _thought >= _options.Seconds)
            return Unsearched(state, action);
        // How it attacks is settled here, at the start of its combat: when there's one way at most, that one, not the fallback's
        // (which now and then sends one attacker more, for its rollouts' sake: Cryptid Inspector went into a deathtouch blocker).
        if (_options.Declare && _options.Combat && state.ActivePlayer == action.Player && state.Step == Step.BeginCombat && state.StackIsEmpty)
            _attackPlan = AttackPlans(state, action.Player) is { Count: <= 1 } only ? (state.Turn, only.Count == 1 ? only[0] : []) : null;
        _preferred = _options.HoldTricks || _options.KeepPrior ? fallback.Decide(state, decision).Index : null;
        var plans = Plans(game, action);
        if (plans.Count == 0)
            return action.Options.FindIndex(x => x is PassPriority) is var nothing and >= 0 ? DecisionResponse.Choose(nothing) : fallback.Decide(state, decision);
        if (plans.Count == 1)
            return Take(state, action, plans[0]);
        // Plain waste, whatever a few rollouts make of it: a trick after which the combat ends as it would have without it, and an attacker
        // tapped for mana that a land still to be played gives.
        if (action.Options.FindIndex(x => x is PassPriority) is var doNothing and >= 0
            && plans.RemoveAll(p => ChangesNoCombat(game, action.Player, action.Options, p, doNothing) || TapsAnAttackerForALand(game, action.Player, action.Options, p) || MovesItOnceMore(game.State, action.Player, action.Options, p)
                || _options.Worn && WornForNothing(game, action.Player, action.Options, p)) > 0)
        {
            if (plans.Count == 0)
                plans.Add(new Plan(doNothing));
            if (plans.Count == 1)
                return Take(state, action, plans[0]);
        }
        // Blocked: its attackers declared, what is as good once the opponent has blocked waits for that (Shardmage's Rescue, an aura with flash, put +1/+1 and a turn's hexproof on an
        // attacker and showed them before the blocks; the game was as good as lost, so no rollout parted the two). Before the look for a win, which takes it that nothing blocks.
        if (_options.Blocked && state.ActivePlayer == action.Player && state.Step == Step.DeclareAttackers && state.StackIsEmpty && action.Options.FindIndex(x => x is PassPriority) is var toBlocks and >= 0
            && plans.RemoveAll(p => AsGoodAfterBlocks(game, action.Player, action.Options, p)) is > 0 and var awaiting)
        {
            Stats.Awaited += awaiting;
            if (plans.All(p => action.Options[p.Action] is not PassPriority))
                plans.Insert(0, new Plan(toBlocks));
            if (plans.Count == 1)
                return Take(state, action, plans[0]);
        }
        // An action that wins on its own (Seal of Fire at an opponent on 2): taken, whatever the rollouts would make of
        // passing, which against a random opponent wins too, only later.
        // (Already: with an attack declared that would win unblocked, the first spell of any kind passed for one that wins:
        // Glimmerburst, Vanish from Sight and Live or Die, cast in the middle of its own attack.)
        if (plans.FirstOrDefault(p => WinsNow(game, action, p)) is { } winning
            && !(_options.Already && action.Options.FindIndex(x => x is PassPriority) is var nothingMore and >= 0 && Wins(game, action.Player, new Plan(nothingMore))))
        {
            (_targetPlan, _modePlan) = (winning.Targets, winning.Mode);
            LastPlan = winning;
            return DecisionResponse.Choose(winning.Action);
        }
        // Fireblast's Mountains given up for a spell that doesn't win: not tried.
        if (plans.Any(p => !Heuristics.Restraint.SacrificesLands(state, action.Options[p.Action])))
            plans.RemoveAll(p => Heuristics.Restraint.SacrificesLands(state, action.Options[p.Action]));
        // Its own second main phase, the last chance this turn: a permanent it can cast isn't kept in hand with the mana
        // open (Jackal Pup, Mogg Fanatic and Cursed Scroll held turn after turn, passing scored level with casting).
        // (Patient: not one that would arrive with nothing to do, which waits for a target. HoldMana: passing is weighed too when
        // casting takes the mana of an instant it holds. Doors: a room's door it can unlock isn't left locked either.)
        var last = state.ActivePlayer == action.Player && state.Step == Step.Main2 && state.StackIsEmpty;
        var crowded = _options.Patient && last && state.Player(action.Player).Hand.Count > 7;
        bool Idle(Plan p) => _options.Patient && !crowded && Heuristics.Restraint.ArrivesIdle(state, action.Player, action.Options[p.Action], _options.Returns);
        bool Deploys(Plan p) => action.Options[p.Action] is CastSpell { Card: var cast } && state.Object(cast) is { Card: { IsLand: false, IsInstant: false, IsSorcery: false } permanent }
                && !permanent.Keywords.Contains("Flash") && !Heuristics.Restraint.FindsNothing(state, action.Player, action.Options[p.Action]) && !Idle(p)
                && !(_options.Unforced && !crowded && Heuristics.Restraint.OnlyRemoves(state, action.Player, action.Options[p.Action]))
            || _options.Doors && action.Options[p.Action] is UnlockDoor && !Idle(p);
        var weighed = false;
        if (last && plans.Any(Deploys))
        {
            weighed = _options.HoldMana && TakesInstantsMana(state, action, _options.Used, plans.Where(Deploys).Select(p => action.Options[p.Action]));
            if (!weighed)
                plans.RemoveAll(p => action.Options[p.Action] is PassPriority);
        }
        // Unforced: where passing isn't among the plans (taken out just now, or for a land to play), nor is whatever would arrive idle,
        // which has only passing to be weighed against (a second Trapped in the Screen with nothing to exile tied with Grasping
        // Longneck and was cast).
        if (_options.Unforced && state.ActivePlayer == action.Player && state.IsMainPhase && state.StackIsEmpty
            && !plans.Any(p => action.Options[p.Action] is PassPriority) && plans.Any(p => !Idle(p)))
            plans.RemoveAll(Idle);
        // Patient: what removes something as it arrives is never cast with nothing to remove, whatever it scores (Trapped in the Screen
        // on an empty board: the evaluation takes any permanent for something, 51% against 47% for keeping it). Any other
        // permanent that arrives idle is weighed against passing (PatientMargin).
        if (state.ActivePlayer == action.Player && state.IsMainPhase && state.StackIsEmpty && action.Options.FindIndex(x => x is PassPriority) is var keepIt and >= 0
            && plans.RemoveAll(p => Idle(p) && Heuristics.Restraint.OnlyRemoves(state, action.Player, action.Options[p.Action])) > 0 && plans.Count == 0)
            plans.Add(new Plan(keepIt));
        List<Plan> putOff = [], waits = [];
        // What waits for the second main phase is played there in the look-aheads of combat too, where it can still be paid for. The rollouts' player seldom does: with the game won by Shattered Yard's
        // door, its mana went on turning a creature face up at the start of combat, as passing seemed to leave it unused.
        if (state.ActivePlayer == action.Player && state.Step == Step.Main1)
            _kept = null;
        else if (_kept is { } reserved && reserved.Turn == state.Turn && state.ActivePlayer == action.Player && state.Step < Step.Main2)
            plans = plans.Select(p => p with { Then = [(reserved.Key, reserved.Plan)] }).ToList();
        // Later: what does nothing for this combat isn't cast before it (Vicious Clown shown to the opponent before Piggy Bank attacked, the
        // mana for a trick gone with it). The second main phase casts it. Passing scored within a margin had been the only test, and
        // two rollouts' luck passes that.
        if (_options.Later && state.ActivePlayer == action.Player && state.Step == Step.Main1 && state.StackIsEmpty
            && action.Options.FindIndex(x => x is PassPriority) is var toPass and >= 0 && AttackPlans(state, action.Player).Any(x => x.Count > 0)
            && plans.Where(p => NothingForCombat(game, action.Player, action.Options, p)).ToList() is { Count: > 0 } quiet)
        {
            // (PutOff: unless something else to do now takes the mana it needs. Struck out, it was no rival to that: six mana went on shuffling away a creature that
            // was held down already, and unlocking Shattered Yard after the attack, the win, had never been weighed.)
            waits = quiet;
            if (_options.PutOff)
                putOff = quiet.Where(q => plans.Any(p => !quiet.Contains(p) && !PaysForBoth(game, action, p, q))).ToList();
            plans.RemoveAll(p => quiet.Contains(p) && !putOff.Contains(p));
            if (plans.All(p => action.Options[p.Action] is not (PassPriority or PlayLand)))
                plans.Insert(0, new Plan(toPass));
        }
        // Unhurried: nor is what could be done as well later, with the mana free and the opponent guessing till then (Spineseeker Centipede
        // turned up in its first main phase, and then Oblivious Bookworm attacked alone).
        // (Midway: a flash creature the same once its attack is under way. Floodpits Drowner stunned a token there that was tapped already, not a creature of the turn to come.)
        var midway = _options.Midway && state.Step > Step.BeginCombat && state.Step < Step.Main2;
        if (_options.Unhurried && state.ActivePlayer == action.Player && state.StackIsEmpty && (state.IsMainPhase || state.Step == Step.BeginCombat || midway)
            && action.Options.FindIndex(x => x is PassPriority) is var toWait and >= 0
            && plans.RemoveAll(p => p.Attackers is null && (!midway || action.Options[p.Action] is CastSpell) && ChangesNothingYet(game, action.Player, action.Options, p)) > 0 && plans.All(p => action.Options[p.Action] is not (PassPriority or PlayLand))
            && !(last && plans.Any(Deploys)))
            plans.Insert(0, new Plan(toWait));
        // Lurks: nor, on the opponent's turn, before the attackers are declared what blocks one of them as well when cast then (Appendage Amalgam, cast in
        // answer to a creature spell in the first main phase: the attack was made around it). The declaring and the end step are searched again.
        if (_options.Lurks && state.ActivePlayer != action.Player && state.Step < Step.DeclareAttackers && action.Options.FindIndex(x => x is PassPriority) is var toLurk and >= 0
            && plans.Any(p => CastsInstantly(state, action.Options[p.Action])) && (state.StackIsEmpty ? state : After(game, action.Player, new Plan(toLurk))) is { } passed
            && plans.RemoveAll(p => AsGoodAfterAttackers(game, action.Player, action.Options, p, passed)) is > 0 and var lurking)
        {
            Stats.Lurked += lurking;
            if (plans.All(p => action.Options[p.Action] is not PassPriority))
                plans.Insert(0, new Plan(toLurk));
        }
        if (plans.Count == 1)
            return Take(state, action, plans[0]);

        double Spent(Plan p) => _options.Thrift && p.Attackers is null && p.Blocks is null ? Spending.Cost(state, action.Player, action.Options[p.Action], p.Targets, _options.Decks, _options.Held, _options.Valued, _options.Dear, _options.Lends) : 0;
        if (StudyPlayouts > 0 && plans.Count <= 8)
        {
            Studied = new(state, action.Player, plans.Select(p => p.Describe(state, action.Options)).ToList(), Study(game, action.Player, action.Options, plans, StudyPlayouts, Stats.Decisions), plans.Select(p => Kind(state, action.Player, action.Options, p)).ToList(),
                Says: StudyPolicy?.Evaluate(this, game, action.Player, plans, action.Options).Options);
            if (StrongPlayouts?.Invoke(Studied) is { } times)
                Studied = Studied with { Strong = PlayedToTheEnd(game, action.Player, action.Options, plans, times, Stats.Decisions, StrongPlayer) };
        }
        var clock = Stopwatch.StartNew();
        var best = Search(game, action.Player, action.Options, plans, Stats.Decisions, Spent);
        var scale = _options.Scaled ? Scale(_means) : 1;
        if (_options.PriorMargin > 0 && best.Attackers is null && best.Blocks is null
            && fallback.Decide(state, decision).Index is var preferred && preferred != best.Action
            && _means.FirstOrDefault(x => x.Plan.Action == preferred && x.Plan.Attackers is null && x.Plan.Blocks is null) is { Plan: { } prior } candidate
            && candidate.Mean >= _means.Max(x => x.Mean) - (_options.Timely && CouldWait(state, action.Options[preferred]) || Spent(prior) > 0 || _options.Reveals && RevealsFighter(state, action.Options[best.Action])
                || _options.Unhurried && state.Step == Step.End && action.Options[best.Action] is TurnFaceUp
                // (Nor does passing win a tie with what the attack it's about to make counts: a point of damage and of life for Arabella is less than the margin.)
                || state.ActivePlayer == action.Player && state.Step == Step.Main1 && action.Options[preferred] is PassPriority && AddsToAnAttack(game, action.Player, best) ? 0 : _options.PriorMargin * scale))
        {
            best = prior;
            Stats.PriorChoices++;
        }
        // Level: removal that isn't well spent is cast when that's better than keeping it, not when it's as good (Unable to Scream at
        // Tunnel Surveyor, 33.9% and passing 33.9%).
        if (_options.Level && Spent(best) > 0 && _means.Where(x => action.Options[x.Plan.Action] is PassPriority).OrderByDescending(x => x.Mean).FirstOrDefault() is { Plan: { } keeping } level
            && level.Mean >= _means.Max(x => x.Mean) - _options.PriorMargin * scale)
            best = keeping;
        // Trades: a creature is attacked with into a blocker worth less that kills it, theirs to take or leave, only when that's clearly
        // better than the best attack without it (Osseous Sticktwister, a lifelinker, into Acrobatic Cheerleader: 51.4% against 50.0%).
        // Fed: nor into one that kills it and lives, and there a point is the least that is clearly better, however the game stands: all but
        // lost, 2.4% against 2.0% sent Bashful Beastie into a 7/6.
        // (Not one that goes along so that another can attack at all: without Toby the 4/4 Beast stays home too.)
        if ((_options.Trades || _options.Doubled || _options.Fed) && best.Attackers is { Count: > 0 } sent && state.ActivePlayer == action.Player && !CombatPlans.TakenAlong(state, sent)
            && (_options.Fed ? CombatPlans.Fed(state, action.Player, sent) : []) is var fed
            && sent.Where(x => fed.Contains(x) || _options.Tappers && CombatPlans.RisksItsTap(state, action.Player, x) || _options.Trades && CombatPlans.OfferedForLess(state, action.Player, x) || _options.Doubled && CombatPlans.OfferedToTwo(state, action.Player, x))
                .Where(CombatPlans.StillOffered(state, action.Player, sent, _options.Fed, _options.Tappers, _options.Trades, _options.Doubled)).ToList() is { Count: > 0 } offered
            && (_options.Safer ? _all : _means).Where(x => x.Plan.Attackers is { } others && !others.Any(offered.Contains)).OrderByDescending(x => x.Mean).FirstOrDefault() is { Plan: { } safer } without
            && without.Mean >= _means.Max(x => x.Mean) - Math.Max(TradeMargin * scale, fed.Count > 0 ? 0.01 : 0))
            best = safer;
        // Spare: a creature worth keeping isn't spent on a block that neither kills nor saves the game for a hair's difference: Arabella and Rip, Spawn Hunter went that way.
        if (_options.Spare && best.Blocks is { Count: > 0 } spends && CombatPlans.Spends(state, spends)
            && _all.Where(x => x.Plan.Blocks is { } other && !CombatPlans.Spends(state, other)).OrderByDescending(x => x.Mean).FirstOrDefault() is { Plan: { } sparing } keeps
            && CombatPlans.Through(state, action.Player, sparing.Blocks) < state.Player(action.Player).Life && keeps.Mean >= _means.Max(x => x.Mean) - SpendingMargin * scale)
            best = sparing;
        // Pumps: a block won with the blocker's own pump, for mana that is open, isn't passed up for a hair's difference.
        if (_options.Pumps && state.ActivePlayer != action.Player && action.Options[best.Action] is PassPriority && best.Blocks is null or { Count: 0 } && _means.FirstOrDefault(x => ReferenceEquals(x.Plan, best)) is { Plan: not null } open
            && _all.Where(x => x.Plan.Action == best.Action && x.Plan.Blocks is { Count: 1 } one && x.Mean >= open.Mean - TradeMargin * scale && CombatPlans.WonByPumping(state, action.Player, one))
                .OrderByDescending(x => x.Mean).FirstOrDefault() is { Plan: { } pumping })
            best = pumping;
        // Finishes: with a win in the attack whatever is blocked, none of the above keeps anything home, nor does a plan that scores as well and only waits (five attackers
        // against three blockers and an opponent at 1 life: 100.0% for the attack, 99.8% for none, and Fed took the one without Bashful Beastie, which was none).
        if (_options.Finishes && action.Options[best.Action] is PassPriority && state.ActivePlayer == action.Player && state.StackIsEmpty && state.Step <= Step.DeclareAttackers
            && _all.Where(x => x.Plan.Attackers is { Count: > 0 } all && x.Mean >= _means.Max(m => m.Mean) - 0.01 && CombatPlans.WinningAttack(state, action.Player, [.. all]) is not null)
                .OrderByDescending(x => x.Mean).FirstOrDefault() is { Plan: { } finishing } && best != finishing && !(best.Attackers is { Count: > 0 } picked && CombatPlans.WinningAttack(state, action.Player, [.. picked]) is not null))
            best = finishing;
        // Along: and what can't be lost by any block and isn't needed at home goes along when that scores as well (57.0% against 56.8% kept a Glimmer
        // home from a lone 0/2).
        if (_options.Along && best.Attackers is { } few && state.ActivePlayer == action.Player && _means.FirstOrDefault(x => x.Plan == best) is { Plan: not null } so
            && _all.Where(x => x.Plan.Action == best.Action && x.Plan.Attackers is { } more && FreeAttackers.Along(state, action.Player, few, more) && x.Mean >= so.Mean - TradeMargin * scale)
                .OrderByDescending(x => x.Plan.Attackers.Count).ThenByDescending(x => x.Mean).FirstOrDefault() is { Plan: { } larger })
            best = larger;
        // Its main phases: a permanent that would arrive idle only when it's clearly better than keeping it, and passing over
        // a permanent to keep an instant's mana (in the second) only when that's clearly better than casting it.
        if ((last || state.ActivePlayer == action.Player && state.Step == Step.Main1 && state.StackIsEmpty) && _means.FirstOrDefault(x => action.Options[x.Plan.Action] is PassPriority) is { Plan: { } keep } kept)
        {
            if (Idle(best) && kept.Mean >= _means.Max(x => x.Mean) - PatientMargin * scale)
                best = keep;
            else if (weighed && best == keep && _means.Where(x => Deploys(x.Plan)).OrderByDescending(x => x.Mean).FirstOrDefault() is { Plan: { } deploy } near
                && near.Mean >= kept.Mean - HoldingMargin * scale)
            {
                if (!_options.Used || near.Mean >= kept.Mean - UsedMargin * scale || !HoldIsUsed(game, action, keep))
                    best = deploy;
                else if (HoldPlayouts > 0)
                {
                    List<Plan> both = [keep, deploy];
                    Studied = new(state, action.Player, both.Select(p => p.Describe(state, action.Options)).ToList(), Study(game, action.Player, action.Options, both, HoldPlayouts, Stats.Decisions));
                    HeldFor?.Invoke(game.State, Studied, kept.Mean - near.Mean);
                }
            }
        }
        // Every plan scored a loss, its own main phase, the opponent's next attack lethal: the plan that leaves the least of that
        // attack to take, as the board stands after it (Search at 7 life against five 2/2 fliers cast a morph and kept Vindicate
        // and Swords to Plowshares, all its plans at 0%).
        if (_means.Count > 1 && _means.Max(x => x.Mean) <= 0.02 && state.ActivePlayer == action.Player && state.IsMainPhase && state.StackIsEmpty
            && Heuristics.Restraint.Incoming(state, action.Player) >= state.Player(action.Player).Life
            && LeastIncoming(game, action, plans, best) is { } holding)
            best = holding;
        // PutOff: what waits for the second main phase was the best use of the mana. It waits, and what leaves it the mana goes first: a land, a spell beside it, or nothing.
        if (putOff.Contains(best))
        {
            _kept = (state.Turn, Key(state, action.Options[best.Action]), best);
            best = _all.Where(x => !putOff.Contains(x.Plan) && (action.Options[x.Plan.Action] is PassPriority or PlayLand || PaysForBoth(game, action, x.Plan, best))).OrderByDescending(x => x.Mean).FirstOrDefault().Plan
                ?? (action.Options.FindIndex(x => x is PassPriority) is var waiting and >= 0 ? new Plan(waiting) : best);
        }
        // Its own first main phase: a permanent that does nothing for this combat (a creature without haste) waits for the
        // second main phase when the rollouts score passing level with casting it, keeping the mana up through combat for
        // a trick or the look of one and showing the opponent nothing before blocks (Patched Plaything cast before attacking
        // for nothing). The second main phase casts it (above). One that changes the board scores clearly higher and is cast.
        if (state.ActivePlayer == action.Player && state.Step == Step.Main1 && state.StackIsEmpty && best.Attackers is null
            // (Open: a door as well. After passing here the rollouts' player opens it in the second main phase each time, so the two
            // scored the same to the last digit, and the fallback opened it with Get Out and Twist Reality in hand.)
            && (_options.Open && action.Options[best.Action] is UnlockDoor
                || action.Options[best.Action] is CastSpell deferrable && CastFace(state, deferrable) is { IsLand: false, IsInstant: false, IsSorcery: false } permanent
                    && !permanent.Keywords.Contains("Haste") && !permanent.Keywords.Contains("Flash"))
            && _means.FirstOrDefault(x => action.Options[x.Plan.Action] is PassPriority) is { Plan: { } wait } passing
            && passing.Mean >= _means.Max(x => x.Mean) - Math.Max(_options.PriorMargin, 0.02) * scale
            // (Trapped in the Screen, scored ahead of passing with every seed, waited till the one blocker it exiled had blocked.)
            && !(AttackPlans(state, action.Player).Any(x => x.Count > 0) && (HelpsTheAttack(game, action.Player, best) || AddsToAnAttack(game, action.Player, best))))
        {
            best = wait;
            Stats.Deferred++;
        }
        if (_options.Order && state.ActivePlayer == action.Player && state.IsMainPhase && state.StackIsEmpty)
            best = FirstOfTwo(game, action, best, [.. plans, .. waits]);
        if (_options.Better)
            best = AtTheBetter(game, action, best, scale);
        if (_options.Strong is { Deals: > 0 } && StrongPlayer is not null)
            best = PlayedOut(game, action, best);
        if (_options.Hasty && HasteFirst(game, action, best, plans) is { } early)
            best = early;
        // (For recorded games: now and then another of the better plans.)
        var explored = _options.Explore > 0 && _exploring.NextDouble() < _options.Explore ? Another(best) : null;
        best = explored ?? best;
        OnSearched?.Invoke(new(state, action.Player, action.Options, _weighed, _weighed.FindIndex(x => ReferenceEquals(x.Plan, best)),
            _preferred is { } wanted && _weighed.FindIndex(x => x.Plan.Action == wanted && x.Plan.Attackers is null && x.Plan.Blocks is null) is var place and >= 0 ? place : null, explored is not null));
        LastValue = _means.Count == 0 ? null : _means.Where(x => x.Plan == best).Select(x => (double?)x.Mean).FirstOrDefault() ?? _means.Max(x => x.Mean);
        Stats.Searched++;
        Stats.Seconds += clock.Elapsed.TotalSeconds;
        Stats.Slowest = Math.Max(Stats.Slowest, clock.Elapsed.TotalSeconds);
        if (best.Attackers is not null)
        {
            _attackPlan = (state.Turn, best.Attackers);
            Stats.AttackPlans++;
        }
        _targetPlan = best.Targets;
        _modePlan = best.Mode;
        if (best.Blocks is not null)
        {
            _blockPlan = (state.Turn, best.Blocks);
            Stats.BlockPlans++;
        }
        return Take(state, action, best);
    }

    /// <summary>
    /// The same play at a better target, where the search tried one and it scores level with the plan chosen: no more below it than the rollouts can tell apart (<see cref="SearchOptions.PriorMargin"/>, scaled as
    /// it is for the fallback's own choice), both on the same deals. Vengeful Possession took a face-down 2/2 for a turn, 41.4% against 41.3%, and left the 3/3 beside it to block.
    /// </summary>
    Plan AtTheBetter(Game game, ChooseAction action, Plan best, double scale)
    {
        bool Aims(Plan p) => p is { Targets: [{ Object: not null }], Attackers: null, Blocks: null };
        if (!Aims(best) || game.State.Object(best.Targets[0].Object.Value) is not { Zone: Zone.Battlefield } aimed || aimed.Controller == action.Player || _playedOn is null || !_all.Any(x => ReferenceEquals(x.Plan, best)))
            return best;
        var others = _all.Select(x => x.Plan).Where(x => Aims(x) && x.Action == best.Action && x.Mode == best.Mode && !ReferenceEquals(x, best)).ToList();
        if (others.Count == 0 || Run(game, action, best.Action, best.Mode) is not { Found: { } prompt, State: { } asked })
            return best;
        others.RemoveAll(x => !BetterTargets.Better(asked, prompt, x.Targets[0], best.Targets[0]));
        if (others.Count == 0)
            return best;
        var least = _playedOn(best) - _options.PriorMargin * scale;
        if (others.Select(x => (Plan: x, Mean: _playedOn(x))).Where(x => x.Mean >= least).OrderByDescending(x => x.Mean).Select(x => x.Plan).FirstOrDefault() is not { } better)
            return best;
        Stats.Bettered++;
        // (Of two better ones the better.)
        return others.FirstOrDefault(x => BetterTargets.Better(asked, prompt, x.Targets[0], better.Targets[0]) && _playedOn(x) >= least) ?? better;
    }

    /// <summary>How often an order of two plays was looked at, made a difference to the board, and was turned round.</summary>
    public (int Looked, int Differed, int Turned) Orders { get; private set; }

    /// <summary>What another order of two plays was worth the last time one was played out, and the order chosen; null if none was at the last choice.</summary>
    public string LastOrder { get; private set; }

    /// <summary>
    /// The play to begin with, where the one chosen isn't the only one of this turn: with each other it can pay for beside it, both orders are carried out on copies, a land first if there's one to play,
    /// and where they leave another board both are played out on the same deals. Every plan is weighed with what the rollouts' player does next, which is seldom the search's own next play:
    /// Final Vengeance made a creature and Enduring Courage, which gives each creature that enters haste and +2/+0, was cast after it.
    /// </summary>
    public Plan FirstOfTwo(Game game, ChooseAction action, Plan best, List<Plan> plans)
    {
        var (state, me) = (game.State, action.Player);
        // (Sorcery speed only: what can be cast at any time waits for its moment.)
        (ObjectId Of, bool Fits) Play(Plan p) => action.Options[p.Action] switch
        {
            CastSpell cast when CastFace(state, cast) is { IsInstant: false, IsLand: false } face && !face.Keywords.Contains("Flash") => (cast.Card, true),
            UnlockDoor door => (door.Room, true),
            _ => (default, false),
        };
        if (!game.CanCopy || Play(best) is not (var one, true))
            return best;
        var others = plans.Where(p => Play(p) is (var two, true) && two != one).GroupBy(p => p.Action)
            .Select(g => g.OrderByDescending(p => _all.Where(x => ReferenceEquals(x.Plan, p)).Select(x => x.Mean).DefaultIfEmpty(-1).First()).First()).DistinctBy(p => Key(state, action.Options[p.Action]))
            .Select(p => (Key: Key(state, action.Options[p.Action]), Plan: p, Told: p.Describe(state, action.Options))).ToList();
        var land = plans.FirstOrDefault(p => action.Options[p.Action] is PlayLand);
        if (_options.Landed && land is not null)
            others.AddRange(PaidByTheLand(game, action, land));
        others = others.Take(MostOrders).ToList();
        if (others.Count == 0)
            return best;
        Orders = Orders with { Looked = Orders.Looked + 1 };
        var chosen = (Key: Key(state, action.Options[best.Action]), Plan: best, Told: best.Describe(state, action.Options));
        // (Without a land to play first, the first of them is one it can do now.)
        Plan Line(params (string Key, Plan Plan, string Told)[] order) =>
            land is null ? order[0].Plan with { Then = [.. order.Skip(1).Select(x => (x.Key, x.Plan))] } : land with { Then = [.. order.Select(x => (x.Key, x.Plan))] };
        var pairs = others.Select(p => (Other: p, As: Line(chosen, p), Turned: Line(p, chosen))).Where(x => Carried(game, me, x.As) is { } a && Carried(game, me, x.Turned) is { } b && Board(a) != Board(b)).Take(2).ToList();
        if (pairs.Count == 0)
            return best;
        Orders = Orders with { Differed = Orders.Differed + 1 };
        // (A third of the deals first: where the other way round isn't ahead on those, that is the end of it.)
        List<Plan> lines = [.. pairs.SelectMany(x => new[] { x.As, x.Turned }), Line(chosen)];
        List<double>[] worth = [.. lines.Select(_ => new List<double>())];
        List<((string Key, Plan Plan, string Told) Other, double As, double Turned)> told = [];
        var alone = 0.0;
        foreach (var (from, count) in new[] { (0, OrderRollouts / 3), (OrderRollouts / 3, OrderRollouts - OrderRollouts / 3) })
        {
            // (With a time to keep to, only where there is time for it: the play chosen stands.)
            if (Affords < lines.Count * count)
                return best;
            var more = Weigh(game, me, lines, from, count, Stats.Decisions);
            Stats.Rollouts += lines.Count * count;
            for (var i = 0; i < lines.Count; i++)
                worth[i].AddRange(more[i].OfType<double>());
            told = pairs.Select((x, i) => (x.Other, As: worth[2 * i].DefaultIfEmpty().Average(), Turned: worth[2 * i + 1].DefaultIfEmpty().Average())).ToList();
            // (And the play chosen without the other: that one going first is no reason to play what it is better off without.)
            alone = worth[^1].DefaultIfEmpty().Average();
            if (told.All(x => x.Turned <= Math.Max(x.As, alone)))
                break;
        }
        LastOrder = string.Join(" / ", told.Select(x => $"{chosen.Told} then {x.Other.Told} {x.As:0.000}, turned round {x.Turned:0.000}")) + $" / alone {alone:0.000}";
        var better = told.MaxBy(x => x.Turned - x.As);
        if (better.Turned - better.As < OrderMargin * (_options.Scaled ? Scale(_means) : 1) || better.Turned < Math.Max(alone, told.Max(x => x.As)))
            return best;
        Orders = Orders with { Turned = Orders.Turned + 1 };
        return land ?? better.Other.Plan;
    }

    /// <summary>The other plays an order is tried with, the deals each order is played out on, and how much better the other way round must be.</summary>
    const int MostOrders = 4, OrderRollouts = 24;
    const double OrderMargin = 0.01;

    /// <summary>The position once a plan and all that is to follow it have resolved, on a copy; null if one of them couldn't be done.</summary>
    static GameState Carried(Game game, PlayerId me, Plan plan)
    {
        var settled = new Settled();
        var forced = new Forced(plan, game.State.Turn, settled);
        try
        {
            game.Copy(game.State.Players.Select(p => p.Id == me ? forced : (IDecisionMaker)new Settled()).ToList(), seed: 0).Continue(maxTurns: int.MaxValue, throughTurn: game.State.Turn);
        }
        catch (ProbeDone)
        {
        }
        catch (Exception)
        {
            return null;
        }
        return forced.Left == 0 ? settled.State : null;
    }

    /// <summary>What shows of a position: life, cards in hand, and the permanents with what they can do in a fight.</summary>
    static string Board(GameState state) =>
        string.Join(" ", state.Players.Select(p => $"{p.Life}/{state.Player(p.Id).Hand.Count}/{state.Player(p.Id).Graveyard.Count}")) + " | " + string.Join(" | ", state.Battlefield.Where(x => !x.Card.IsLand || x.FaceDown).Select(x =>
        {
            var traits = Characteristics.Of(state, x);
            return $"{x.Controller.Value} {(x.FaceDown ? "" : x.Card.Name)} {x.Tapped} {string.Join(",", x.Counters?.OrderBy(c => c.Key, StringComparer.Ordinal).Select(c => $"{c.Key} {c.Value}") ?? [])}"
                + (traits.IsCreature ? $" {traits.Power}/{traits.Toughness} {x.Damage} {string.Join(",", traits.Keywords.Order(StringComparer.Ordinal))}" : "");
        }).Order(StringComparer.Ordinal));

    /// <summary>
    /// A search bot whose close choices are played out by bots like itself, with fewer rollouts (<see cref="StrongChoice.Rollouts"/>) and taking their own close choices as they come;
    /// without <see cref="SearchOptions.Strong"/>, just the bot.
    /// </summary>
    /// <param name="fallback">The bot's own fallback, from a seed.</param>
    /// <param name="quick">The rollouts' player of those who play on, when it isn't the bot's own (<see cref="SearchOptions.RolloutPolicy"/>).</param>
    public static SearchAgent Playing(Func<int, IDecisionMaker> fallback, SearchOptions options, Func<int, IDecisionMaker> quick = null) => new(fallback(options.Seed), options)
    {
        StrongPlayer = options.Strong is not { } strong ? null
            : seed => new SearchAgent(fallback(seed), options with { Seed = seed, RolloutPolicy = quick ?? options.RolloutPolicy, Rollouts = strong.Rollouts, Parallelism = strong.Threads, Explore = 0, Strong = null, Seconds = 0, Horizon = strong.Plain ? 1 : options.Horizon, Within = options.Within && !strong.Plain, Order = options.Order && !strong.Plain }),
    };

    /// <summary>What the last choice was played out for (<see cref="SearchOptions.Strong"/>): each plan, the rollouts' word, the good players' on the deals that counted, how many of those by the word after one turn as time was up, how long it took, and each playout and its word (deal by deal; 0 and null for one never begun). Null when it wasn't close.</summary>
    public (IReadOnlyList<(Plan Plan, double Mean, double? Strong)> Plans, int Deals, int Early, bool Changed, double Seconds, IReadOnlyList<double> Playouts, IReadOnlyList<double?> Words)? LastPlayedOut { get; private set; }

    /// <summary>Whether a plan is the same play as <paramref name="best"/> at a target worse in some respect and better in none (<see cref="BetterTargets"/>).</summary>
    Func<Plan, bool> AtWorse(Game game, ChooseAction action, Plan best)
    {
        static bool Aims(Plan p) => p is { Targets: [{ Object: not null }], Attackers: null, Blocks: null };
        bool Same(Plan p) => Aims(p) && p.Action == best.Action && p.Mode == best.Mode && !ReferenceEquals(p, best);
        return Aims(best) && _weighed.Any(x => Same(x.Plan)) && Run(game, action, best.Action, best.Mode) is { Found: { } prompt, State: { } asked }
            ? p => Same(p) && BetterTargets.Better(asked, prompt, best.Targets[0], p.Targets[0]) : _ => false;
    }

    /// <summary>The choice between the plans near the best one, once good players have played each on (<see cref="StrongChoice"/>).</summary>
    Plan PlayedOut(Game game, ChooseAction action, Plan best)
    {
        LastPlayedOut = null;
        var me = action.Player;
        var strong = _options.Strong;
        if (_weighed.FindIndex(x => ReferenceEquals(x.Plan, best)) is not (>= 0 and var at) || _weighed[at].Mean is not { } own)
            return best;
        // (Better: the same play at a worse target isn't played out against the better one. Eight deals took Vengeful Possession back to the 2/2 beside the 3/3, as a user had reported it.)
        var worse = _options.Better ? AtWorse(game, action, best) : _ => false;
        var near = _weighed.Where((x, i) => i != at && x.Mean >= own - strong.Within && !worse(x.Plan)).OrderByDescending(x => x.Mean).Take(strong.Plans - 1).Select(x => (x.Plan, Mean: x.Mean.Value)).Prepend((Plan: best, Mean: own)).ToList();
        if (near.Count < 2 || !game.CanCopy)
            return best;
        // (Idle: nothing is played out while the game waits, only looked up.)
        if (Idle is not null)
            return ByIdleWords(game, me, best, near);
        var clock = Stopwatch.StartNew();
        var (turn, decision, jobs) = (game.State.Turn, Stats.Decisions, near.Count * strong.Deals);
        var words = new double?[jobs];
        // (With a time limit, the word after one turn as well: there long before the last, it stands in for a deal that isn't done when time is up.)
        var limited = strong.Seconds > 0;
        var early = new double?[jobs];
        var took = new double[jobs];
        var next = -1;
        var over = false;
        // (What is still being played when time is up is left to stop by itself, while the game goes on: it is played from a copy of the game as it stands now.)
        var from = limited ? game.Copy([.. game.State.Players.Select(_ => (IDecisionMaker)new PassiveAgent())], seed: 0) : game;
        void Work()
        {
            // (Deal by deal, so that a time limit leaves whole deals.)
            while (Interlocked.Increment(ref next) is var job && job < jobs)
            {
                var left = limited ? TimeSpan.FromSeconds(strong.Seconds) - clock.Elapsed : (TimeSpan?)null;
                if (left <= TimeSpan.Zero)
                    return;
                void Say(double?[] to, double word)
                {
                    lock (words)
                        if (!over)
                            to[job] = word;
                }
                var playout = PlayOn(from, me, near[job % near.Count].Plan, decision, job / near.Count, strong.Turns, whole: false, StrongPlayer, left,
                    limited && strong.Turns > 1 ? (after, there) =>
                    {
                        if (after == 1)
                            Say(early, Judged(there, turn, me));
                    } : null);
                lock (words)
                    if (!over)
                        took[job] = playout.Seconds;
                if (playout.Leaf is null || playout.At[strong.Turns] is not { } there)
                    continue;
                // (A game over sooner never came to a turn of its own.)
                if (limited && early[job] is null)
                    Say(early, Judged(there, turn, me));
                Say(words, there.Over || strong.Also is null ? Judged(there, turn, me) : (Judged(there, turn, me) + Judged(there, turn, me, strong.Also.WinProbability)) / 2);
            }
        }
        // (A search within a game within a search goes deep: threads of its own, not the pool's.)
        var threads = Enumerable.Range(0, Math.Min(jobs, _options.Parallelism ?? Environment.ProcessorCount)).Select(_ => new Thread(Work, 64 << 20) { IsBackground = true }).ToList();
        threads.ForEach(x => x.Start());
        foreach (var thread in threads)
            if (!limited)
                thread.Join();
            else if (TimeSpan.FromSeconds(strong.Seconds) - clock.Elapsed is var rest && (rest <= TimeSpan.Zero || !thread.Join(rest)))
                break;
        lock (words)
            over = true;
        bool All(double?[] said, int deal) => near.Select((_, i) => said[deal * near.Count + i]).All(x => x is not null);
        var whole = Enumerable.Range(0, strong.Deals).Where(deal => All(words, deal) || All(early, deal)).ToList();
        double Word(int deal, int i) => (All(words, deal) ? words : early)[deal * near.Count + i].Value;
        var said = near.Select((x, i) => (x.Plan, x.Mean, Strong: whole.Count == 0 ? (double?)null : whole.Average(deal => Word(deal, i)))).ToList();
        var choice = whole.Count == 0 ? best : said.MaxBy(x => x.Mean + strong.Weight * whole.Count * x.Strong.Value).Plan;
        LastPlayedOut = (said, whole.Count, whole.Count(deal => !All(words, deal)), !ReferenceEquals(choice, best), clock.Elapsed.TotalSeconds, took, words);
        return choice;
    }

    /// <summary>
    /// What a margin counts for where the best plan wins with chance p: 4p(1 − p), all of it at an even game and a tenth at the
    /// least. With .003 against .001 a fixed .02 decided, not the rollouts (Glimmerburst held against a discard at a lost
    /// position, and discarded).
    /// </summary>
    static double Scale(IEnumerable<(Plan Plan, double Mean)> means) => Scale(means.Select(x => x.Mean).DefaultIfEmpty(0.5).Max());

    public static double Scale(double chance) => Math.Max(0.1, 4 * Math.Clamp(chance, 0, 1) * (1 - Math.Clamp(chance, 0, 1)));

    /// <summary>
    /// Whether the action turns up a creature that is blocking or blocked: the fight is settled, what the rollouts make of it is no
    /// guess, and the fallback, which seldom turns anything up, has no reason of its own to pass (Shrewd Storyteller, face down and
    /// blocked by a 2/2, would have won its fight as a 3/3: .697 against .682, and it traded).
    /// </summary>
    static bool RevealsFighter(GameState state, LegalAction action) =>
        action is TurnFaceUp { Permanent: var id } && state.Step == Step.DeclareBlockers && state.StackIsEmpty && state.Object(id) is { } hidden
        && (hidden.Blocking is not null || hidden.Attacking && state.Battlefield.Any(x => x.Blocking is not null && x.Controller != hidden.Controller));

    /// <summary>
    /// The fallback's choice at a stop that isn't searched, but no spell with <see cref="SearchOptions.Timely"/>: it knows a spell by its
    /// role alone (Vanish from Sight cast at its own draw step, Shardmage's Rescue with nothing aimed at anything), and the next stop
    /// searched can still cast it. Except a card it would discard at the end of this turn.
    /// </summary>
    DecisionResponse Unsearched(GameState state, ChooseAction action)
    {
        var response = fallback.Decide(state, action);
        if (!(_options.Timely && action.Options.ElementAtOrDefault(response.Index) is CastSpell || _options.Unhurried && action.Options.ElementAtOrDefault(response.Index) is TurnFaceUp)
            || state.ActivePlayer == action.Player && state.Step == Step.End && state.Player(action.Player).Hand.Count > 7)
            return response;
        return action.Options.FindIndex(x => x is PassPriority) is var pass and >= 0 ? DecisionResponse.Choose(pass) : response;
    }

    /// <summary>How much better, as a chance of winning, casting a permanent that arrives idle must score than keeping it.</summary>
    const double PatientMargin = 0.03;
    const double TradeMargin = 0.03;

    /// <summary>
    /// How much better keeping an instant's mana must score than casting a permanent: much, for rollouts value a board built up
    /// too little (with less, a two-drop stayed in hand on turns 6 and 8 for a Murder that wasn't cast either).
    /// </summary>
    const double HoldingMargin = 0.15;

    /// <summary>The same with <see cref="SearchOptions.Used"/>, where what is held is cast in most rollouts (Twist Reality at the opponent's next spell, 59 of 64): 42% for holding it against 30% for unlocking Defiled Crypt went to the door.</summary>
    const double UsedMargin = 0.03;

    /// <summary>Whether in at least half of the rollouts that pass, an instant or a card with flash held in hand is cast on the opponent's turn.</summary>
    bool HoldIsUsed(Game game, ChooseAction action, Plan pass)
    {
        var held = game.State.Player(action.Player).Hand.Select(game.State.Object).Where(x => x is not null && (x.Card.IsInstant || x.Card.Keywords.Contains("Flash"))).Select(x => x.Id).ToHashSet();
        const int Deals = 16;
        var used = new bool[Deals];
        Parallel.For(0, Deals, new ParallelOptions { MaxDegreeOfParallelism = _options.Parallelism ?? Environment.ProcessorCount }, i =>
        {
            try
            {
                CopyFor(game, action.Player, pass, Seed(Stats.Decisions, i), x => new Casting(x, action.Player, held, () => used[i] = true))
                    .Continue(maxTurns: int.MaxValue, throughTurn: game.State.Turn + _options.Horizon, pastSkips: _options.PastSkips);
            }
            catch (Exception)
            {
            }
        });
        return used.Count(x => x) * 2 >= Deals;
    }

    /// <summary>Plays as the inner agent and says when it casts one of the cards on another player's turn.</summary>
    sealed class Casting(IDecisionMaker inner, PlayerId me, HashSet<ObjectId> cards, Action cast) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision)
        {
            var response = inner.Decide(state, decision);
            if (state.ActivePlayer != me && decision is ChooseAction { Paying: null } choose && choose.Player == me && response.Index >= 0 && response.Index < choose.Options.Count
                && choose.Options[response.Index] is CastSpell { Card: var card } && cards.Contains(card))
                cast();
            return response;
        }
    }

    /// <summary>The equipment it has moved from creature to creature this turn (see <see cref="SearchOptions.EquipOnce"/>).</summary>
    (int Turn, ImmutableHashSet<ObjectId> Equipment) _moved = (-1, []);

    DecisionResponse Take(GameState state, ChooseAction action, Plan plan)
    {
        if (action.Options[plan.Action] is ActivateAbility { Source: var source } && Heuristics.Restraint.MovesEquipment(state, action.Player, action.Options[plan.Action]))
            _moved = (state.Turn, _moved.Turn == state.Turn ? _moved.Equipment.Add(source) : [source]);
        // (The one attack or block left once those that lose to the swing back are taken out is what it declares, not the fallback's.)
        LastTaken = plan.Describe(state, action.Options);
        LastPlan = plan;
        if (_options.Declare && plan.Attackers is not null)
            _attackPlan = (state.Turn, plan.Attackers);
        if (_options.Declare && plan.Blocks is not null)
            _blockPlan = (state.Turn, plan.Blocks);
        return DecisionResponse.Choose(plan.Action);
    }

    /// <summary>How much better a block that spends a creature must be than the best that doesn't.</summary>
    const double SpendingMargin = 0.05;

    /// <summary>What waits for the second main phase of a turn.</summary>
    (int Turn, string Key, Plan Plan)? _kept;

    /// <summary>Whether <paramref name="then"/> can still be done after <paramref name="first"/>: carried out on a copy, for the first may tap the one source of a colour (five lands left, and none for Shattered Yard's {R}).</summary>
    static bool PaysForBoth(Game game, ChooseAction action, Plan first, Plan then)
    {
        if (action.Options[first.Action] is PassPriority or PlayLand)
            return true;
        var settled = new Settled(Key(game.State, action.Options[then.Action]));
        try
        {
            game.Copy(game.State.Players.Select(p => p.Id == action.Player ? new Forced(first, game.State.Turn, settled) : (IDecisionMaker)new Settled()).ToList(), seed: 0)
                .Continue(maxTurns: int.MaxValue, throughTurn: game.State.Turn);
        }
        catch (ProbeDone)
        {
        }
        catch (Exception)
        {
            return true;
        }
        return settled.Offered;
    }

    /// <summary>Whether casting (or unlocking) any of these leaves too little mana for an instant or flash card it could cast now.</summary>
    static bool TakesInstantsMana(GameState state, ChooseAction action, bool counters, IEnumerable<LegalAction> deploys)
    {
        var mana = Heuristics.Restraint.ManaAvailable(state, action.Player);
        var instants = action.Options.OfType<CastSpell>().Select(x => state.Object(x.Card)).Where(x => x is { Zone: Zone.Hand } && (x.Card.IsInstant || x.Card.Keywords.Contains("Flash")))
            // (A counterspell isn't among the options with nothing to counter: Don't Make a Sound was never held for.)
            .Concat(!counters ? [] : state.Player(action.Player).Hand.Select(state.Object).Where(x => x is not null && (x.Card.IsInstant && Heuristics.CardRoles.Of(x.Card) == Heuristics.Role.Counter || Heuristics.CardRoles.AnswersTheStack(x.Card))
                && x.Card.ManaCost.ManaValue <= mana))
            .Select(x => x.Card.ManaCost.ManaValue).DefaultIfEmpty(-1).Min();
        return instants >= 0 && deploys.Any(x => mana - DeployCost(state, x) < instants);
    }

    static int DeployCost(GameState state, LegalAction action) =>
        action is UnlockDoor door ? state.Object(door.Room) is { } room ? Game.LockedDoors(room).Where(x => x.Back == door.Back).Select(x => x.Face.ManaCost.ManaValue).FirstOrDefault() : 0
        : action is CastSpell cast ? CastFace(state, cast)?.ManaCost.ManaValue ?? 0 : 0;

    /// <summary>
    /// The attacks to try. With <see cref="SearchOptions.Declare"/>, everything when the opponent has no creature at all: nothing
    /// can block, and nothing of theirs is there to swing back (two 2/2s stayed home against an empty board, passing scored a
    /// hair better).
    /// </summary>
    List<ImmutableList<(ObjectId Blocker, ObjectId Attacker)>> BlockPlans(GameState state, PlayerId me)
    {
        var plans = CombatPlans.Blocks(state, me, _options.MoreBlocks, _options.Gangs, _options.Clean, _options.Spare);
        // By attacker, with what blocks it: two alike blocking one is not each blocking one of two alike. (A creature blocking two is like no other.)
        string Of(ObjectId id, bool alone) => alone ? Alike(state, TargetRef.Of(id), fighting: true) : id.ToString();
        return !_options.Mirrors ? plans : plans.DistinctBy(plan => string.Join(" | ", plan.GroupBy(x => x.Attacker)
            .Select(g => $"{Of(g.Key, true)} < {string.Join(" + ", g.Select(x => Of(x.Blocker, plan.Count(y => y.Blocker == x.Blocker) == 1)).Order(StringComparer.Ordinal))}").Order(StringComparer.Ordinal))).ToList();
    }

    List<ImmutableHashSet<ObjectId>> AttackPlans(GameState state, PlayerId me)
    {
        var attacks = CombatPlans.Attacks(state, me, _options.Subsets, _options.Partial, _options.Tappers);
        // Lent: what goes back at the end of the turn is no blocker to keep and no loss to fear: it is in every attack, not to be weighed. Vengeful Possession's 2/2 stayed at home beside the attack
        // of Hand That Feeds: in the rollouts (126 of 400 won with it, 172 without) the simple player spent the mana of its removal on a trick for it, where good players won 17 points (+-9) more with it.
        if (_options.Lent && CombatPlans.Lent(state, me).ToList() is { Count: > 0 } lent)
            attacks = [.. attacks.Select(x => x.Union(lent)).DefaultIfEmpty([.. lent]).DistinctBy(x => string.Join(" ", x.Select(id => id.Value).Order()))];
        if (_options.Mirrors)
            attacks = attacks.DistinctBy(x => string.Join(" | ", x.Select(id => Alike(state, TargetRef.Of(id))).Order(StringComparer.Ordinal))).ToList();
        return _options.Declare && attacks.Count > 1 && !state.Battlefield.Any(x => x.Controller != me && Characteristics.Of(state, x).IsCreature)
            && attacks.MaxBy(x => x.Count) is var all && !all.Any(x => state.Object(x) is { } o && Characteristics.AbilitiesOf(state, o).OfType<MTGRulesIR.Model.ActivatedAbility>().Any(a => a.Costs.Any(c => c is MTGRulesIR.Model.TapSelf)))
            ? [all] : attacks;
    }

    /// <summary>
    /// Whether acting at this priority stop can matter more than acting at the next one: with something on the stack (a
    /// spell or ability to answer); on its own turn, the main phases and combat up to blockers (spells, attack plans,
    /// tricks); on an opponent's, the start of combat (tap an attacker), the attack (removal, blocks, a creature land
    /// animated to block) and the end step (instants, card draw). Not the upkeep, draw step, combat damage, end of combat,
    /// an opponent's main phases with the stack empty, or its own end step.
    /// </summary>
    public static bool KeyStop(GameState state, PlayerId me) =>
        !state.StackIsEmpty || (state.ActivePlayer == me
            ? state.Step is Step.Main1 or Step.Main2 or Step.BeginCombat or Step.DeclareAttackers or Step.DeclareBlockers
            : state.Step is Step.BeginCombat or Step.DeclareAttackers or Step.DeclareBlockers or Step.End);

    /// <summary>The candidates: each distinct action, and with passing just before a declaration, passing with each combat plan.</summary>
    public List<Plan> Plans(Game game, ChooseAction choose)
    {
        var state = game.State;
        var plans = Candidates(state, choose.Options).SelectMany(i => Targeted(game, choose, i)).ToList();
        if (!_options.Combat || !state.StackIsEmpty)
            return plans;
        var me = choose.Player;
        var pass = choose.Options.FindIndex(x => x is PassPriority);
        if (pass < 0)
            return plans;
        if (state.ActivePlayer == me && state.Step == Step.BeginCombat && AttackPlans(state, me) is { Count: > 1 } attacks)
        {
            // Not an attack that taps the blockers needed against a lethal swing back, while another plan keeps them, unless
            // it could win now (Search sent both Baleful Strix at a Jace at 7 life against Griselbrand).
            var theirLife = state.OpponentsOf(me).Select(x => state.Player(x).Life).DefaultIfEmpty(0).Min();
            var safe = attacks.Where(a => !CombatPlans.DeadOnTheSwingBack(state, me, a, held: true)
                || a.Sum(x => state.Object(x) is { } o ? Math.Max(0, Characteristics.Of(state, o).Power) : 0) >= theirLife).ToList();
            if (safe.Count > 0)
                attacks = safe;
            plans.RemoveAll(x => x.Action == pass);
            plans.InsertRange(0, attacks.Select(x => new Plan(pass, Attackers: x)));
        }
        else if (state.ActivePlayer != me && state.Step == Step.DeclareAttackers && BlockPlans(state, me) is { Count: > 1 } blocks)
        {
            plans.RemoveAll(x => x.Action == pass);
            plans.InsertRange(0, blocks.Select(x => new Plan(pass, Blocks: x)));
        }
        return plans;
    }

    /// <summary>The prompt a modal spell's mode is chosen with as it's cast.</summary>
    const string ModePrompt = "Choose a mode";

    /// <summary>
    /// The action as one candidate, or, when there's a choice to make as it starts, one candidate for each of its modes
    /// (up to four) and, for each mode, each of its likeliest targets. The prompts are found by starting the action on a
    /// copy and stopping at them.
    /// </summary>
    IEnumerable<Plan> Targeted(Game game, ChooseAction choose, int action)
    {
        if (_options.TargetOptions <= 1 || choose.Options[action] is not (CastSpell or ActivateAbility) || choose.Options.Count == 1)
            return [new Plan(action)];
        var probe = Run(game, choose, action, null);
        if (probe is null)
            return [new Plan(action)];
        if (probe.Modes is { Options.Count: > 1 } modes)
            return modes.Options.Select((text, mode) => (text, mode)).Where(x => LiveMode(probe, modes, x.mode))
                .Where(x => HardCounter(probe.State, modes) is not { } hard || x.mode == hard)
                .Take(4).SelectMany(x => Run(game, choose, action, x.mode) is { } moded
                ? WithTargets(action, moded).Select(p => p with { Mode = x.mode, ModeText = x.text })
                : [new Plan(action, Mode: x.mode, ModeText: x.text)]).ToList();
        return WithTargets(action, probe);
    }

    /// <summary>
    /// A mode that counters, for certain, an opponent's spell of mana value 4 or more on the stack ("counter target noncreature
    /// spell unless its controller pays {2}" with that player tapped out): the only mode tried. Rollouts too few to tell the
    /// modes apart had Izzet Charm shoot a tapped Paradise Druid over countering Liliana, Dreadhorde General.
    /// </summary>
    public static int? HardCounter(GameState state, ChooseOne modes)
    {
        return Heuristics.Restraint.CounterMode(state, modes, leastWorth: 4);
    }

    /// <summary>A mode worth trying: one that would do something, or any while none would.</summary>
    static bool LiveMode(Probe probe, ChooseOne modes, int mode) =>
        modes.Modes is not { Count: > 0 } effects || mode >= effects.Count
        || !Heuristics.Restraint.DeadMode(probe.State, modes.Player, effects[mode], modes.ModeSource)
        || effects.All(x => Heuristics.Restraint.DeadMode(probe.State, modes.Player, x, modes.ModeSource));

    /// <summary>
    /// The ranked targets of damage less the creatures it wouldn't kill, while there's one it would: rollouts too noisy to tell
    /// them apart cast Voltage Surge's 2 damage at a 0/4 Overgrown Arch beside a 1/1 Pest.
    /// </summary>
    public static List<(TargetRef Target, double Score)> Killing(GameState state, ChooseTargets prompt, List<(TargetRef Target, double Score)> ranked)
    {
        if (Heuristics.TargetIntent.Of(state, prompt) is not { Intent: Heuristics.Intent.Harm, Damage: > 0 and var damage })
            return ranked;
        bool Survives(TargetRef t) => t.Object is { } id && state.Object(id) is { } hit && Characteristics.Of(state, hit) is { IsCreature: true } traits
            && traits.Toughness - hit.Damage > damage;
        return ranked.Any(x => x.Score > 0 && !Survives(x.Target)) ? ranked.Where(x => !Survives(x.Target)).ToList() : ranked;
    }

    /// <summary>
    /// Removal's ranked targets less those far behind the best (under a third of a clear threat's score): rollouts too few to
    /// tell them apart had Vindicate destroy Mox Emerald rather than the Griselbrand that had just hit for 7.
    /// </summary>
    public static List<(TargetRef Target, double Score)> FarBehind(GameState state, ChooseTargets prompt, List<(TargetRef Target, double Score)> ranked)
    {
        if (prompt.Max != 1 || Heuristics.TargetIntent.Of(state, prompt).Intent != Heuristics.Intent.Harm || ranked.Count < 2)
            return ranked;
        var best = ranked.Max(x => x.Score);
        return best < 4 ? ranked : ranked.Where(x => x.Score >= best / 3).ToList();
    }

    /// <summary>
    /// Whether an instant or sorcery's fixed damage would only be dealt to creatures that survive it, with no blocks made that it
    /// could decide. Only a spell that does nothing else (but gain life): one that also draws, stuns or keeps it from blocking may do.
    /// </summary>
    static bool NoKill(GameState state, ChooseTargets prompt, List<(TargetRef Target, double Score)> ranked) =>
        prompt is { Min: > 0, Source: { } source } && state.Object(source) is { Card: var card } && (card.IsInstant || card.IsSorcery)
        && state.Step != Step.DeclareBlockers && ranked.Count > 0
        && Heuristics.TargetIntent.Of(state, prompt) is { Intent: Heuristics.Intent.Harm, Damage: > 0 and var damage }
        && ranked.All(x => x.Target.Object is { } id && state.Object(id) is { } hit && Characteristics.Of(state, hit) is { IsCreature: true } traits && traits.Toughness - hit.Damage > damage)
        && card.Abilities.OfType<MTGRulesIR.Model.SpellAbility>().Select(x => x.Effect).All(x => (x is MTGRulesIR.Model.Sequence all ? all.Steps : [x]).All(e => e is MTGRulesIR.Model.DealDamage or MTGRulesIR.Model.GainLife));

    /// <summary>One candidate for each of the likeliest targets the probe found, or the action alone when it found no choice of target.</summary>
    List<Plan> WithTargets(int action, Probe probe)
    {
        // Only warded targets whose ward it couldn't pay after the spell: the spell would just be countered. Not a candidate.
        if (probe.Found is { Candidates.Count: > 0, Min: > 0 } found && found.Candidates.All(c => Heuristics.Restraint.WardUnaffordable(probe.State, found.Player, c, found.Source, found.Slot, _options.CardWards)))
            return [];
        // Every target it must take would only hurt it (its own creature bounced for nothing, a pump for the opponent's): not a candidate.
        if (probe.Found is { Candidates.Count: > 0, Min: > 0, Prompt: "Choose a target" } must && Heuristics.TargetIntent.Of(probe.State, must).Intent != Heuristics.Intent.Unknown
            && (Heuristics.TargetIntent.Alone(probe.State, must)
                // (An aura spell has only the one: Stay Hidden, Stay Silent went on its own creature, the opponent's warded.)
                || _options.Careful && must.Source is { } aura && probe.State.Object(aura) is { Card.IsAura: true, Zone: not Zone.Battlefield })
            && HeuristicAgent.Rank(probe.State, must, _options.CardWards).All(x => x.Score < 0))
            return [];
        bool ForNothing(ChooseTargets asked, TargetRef x) => _options.Pinned && Heuristics.Restraint.NothingLeft(probe.State, asked.Source, x)
            || _options.SaveTricks && (Heuristics.Restraint.OutsideTheFight(probe.State, asked.Player, asked.Source, x) || Heuristics.Restraint.NoFightLeft(probe.State, asked.Player, asked.Source, x))
            || _options.Gives && (Heuristics.TargetIntent.GivesNothing(probe.State, asked, x) || Heuristics.TargetIntent.AlreadyAttachedTo(probe.State, asked, x));
        if (probe.Found is { Candidates.Count: > 0, Min: > 0 } wanted && wanted.Candidates.All(x => ForNothing(wanted, x)))
            return [];
        if (probe.Found is not { Candidates.Count: > 1 } prompt)
            return _options.Careful && probe.Found is { Candidates.Count: 1 } only && NoKill(probe.State, only, HeuristicAgent.Rank(probe.State, only, _options.CardWards)) ? [] : [new Plan(action)];
        var ranked = HeuristicAgent.Rank(probe.State, prompt, _options.CardWards);
        ranked.RemoveAll(x => ForNothing(prompt, x.Target));
        if (ranked.Count == 0)
            return [];
        if (_options.Valued)
            ranked = Worths.Ranked(probe.State, prompt, ranked);
        if (_options.Held)
            ranked = Standing.HeldLast(probe.State, prompt, ranked);
        // (What lends the others something is tried besides the likeliest by body, not instead of them.)
        var bodies = ranked;
        if (_options.Lends)
            ranked = Standing.WithLent(probe.State, prompt, ranked);
        // A target the effect would only hurt it at (a pump for the opponent's creature, removal at its own) isn't tried
        // while there's one it wouldn't: rollouts too noisy to tell them apart cast Jump Scare on the opponent's creature.
        if (Heuristics.TargetIntent.Of(probe.State, prompt).Intent != Heuristics.Intent.Unknown && ranked.Any(x => x.Score >= 0))
            ranked = ranked.Where(x => x.Score >= 0).ToList();
        ranked = Killing(probe.State, prompt, ranked);
        // Damage from a spell that kills none of them, outside a fight: not a candidate (2 damage at an attacking 3/3).
        if (_options.Careful && NoKill(probe.State, prompt, ranked))
            return [];
        ranked = FarBehind(probe.State, prompt, ranked);
        // What opens the way for an attack that wins is tried first of all.
        if (_options.Opening && prompt.Max == 1 && probe.State.ActivePlayer == prompt.Player && probe.State.Step <= Step.BeginCombat && CombatPlans.Openers(probe.State, prompt.Player) is { Count: > 0 } openers
            && openers.Select(TargetRef.Of).Where(x => prompt.Candidates.Contains(x) && Heuristics.TargetIntent.TakesOut(probe.State, prompt, probe.State.Object(x.Object.Value))).ToList() is { Count: > 0 } clears)
        {
            var way = HeuristicAgent.Rank(probe.State, prompt, _options.CardWards).First(x => clears.Contains(x.Target));
            ranked = [way, .. ranked.Where(x => !x.Target.Equals(way.Target))];
        }
        List<(TargetRef Target, double Score)> Likeliest(IEnumerable<(TargetRef Target, double Score)> all) =>
            (_options.Twins ? all.DistinctBy(x => Alike(probe.State, x.Target)) : all).Take(_options.TargetOptions).ToList();
        var tried = Likeliest(ranked);
        if (!ReferenceEquals(bodies, ranked) && _options.Lends)
            tried = tried.Concat(Likeliest(bodies.Where(x => ranked.Any(y => y.Target.Equals(x.Target))))).DistinctBy(x => x.Target).ToList();
        return tried.Select(first =>
        {
            var rest = ranked.Where(x => !x.Target.Equals(first.Target)).Where((x, i) => i + 1 < prompt.Min || x.Score > 0).Select(x => x.Target);
            return new Plan(action, Targets: [first.Target, .. rest.Take(Math.Max(0, prompt.Max - 1))]);
        }).DistinctBy(x => _options.Mirrors && x.Targets.Count > 1 ? string.Join(" | ", x.Targets.Select(t => t.ToString()).Order(StringComparer.Ordinal)) : string.Join(" ", x.Targets)).ToList();
    }

    /// <summary>
    /// Whether the plan's spell or ability, with no one doing anything else, leaves every opponent lost by the end of the
    /// turn. Looked at only when an opponent is on 10 life or less, or the card says "you win the game" (Thassa's Oracle with
    /// an empty library: Search passed, cast Angel's Grace, and discarded both Oracles).
    /// </summary>
    static bool WinsNow(Game game, ChooseAction choose, Plan plan)
    {
        var me = choose.Player;
        if (choose.Options[plan.Action] is not (CastSpell or ActivateAbility) || plan.Attackers is not null || plan.Blocks is not null)
            return false;
        var wins = choose.Options[plan.Action] switch
        {
            CastSpell cast when CastFace(game.State, cast) is { } face => face.Abilities.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes),
            ActivateAbility activate when game.State.Object(activate.Source) is { } source && Characteristics.AbilitiesOf(game.State, source).ElementAtOrDefault(activate.Index) is { } ability
                => MTGRulesIR.Lowering.NodeWalker.Nodes(ability),
            _ => [],
        };
        if (!game.State.Players.Any(p => p.Id != me && !p.Lost && p.Life <= 10)
            && !wins.Any(n => n is MTGRulesIR.Model.GameOutcome { Result: "Win", Cant: false, Player: MTGRulesIR.Model.PlayerSelector { Kind: MTGRulesIR.Model.PlayerKind.You } }))
            return false;
        return Wins(game, me, plan);
    }

    /// <summary>Whether the plan, with no one doing anything else, leaves every opponent lost by the end of the turn.</summary>
    static bool Wins(Game game, PlayerId me, Plan plan)
    {
        var agents = game.State.Players.Select(p => p.Id == me ? new Forced(plan, game.State.Turn, new PassiveAgent()) : (IDecisionMaker)new PassiveAgent()).ToList();
        try
        {
            var copy = game.Copy(agents, seed: 0);
            copy.Continue(maxTurns: int.MaxValue, throughTurn: game.State.Turn);
            return copy.State.Players.Where(p => p.Id != me).All(p => p.Lost) && !copy.State.Player(me).Lost;
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>
    /// Whether the plan is a trick, the blocks declared, after which the turn ends just as it does without it, no one doing anything else: Jump Scare (+2/+2 and flying) on Arabella, a
    /// 1/3 blocked by a 5/4, which died and killed nothing. (Not one whose card, with what dies, makes the graveyard delirious.)
    /// </summary>
    static bool ChangesNoCombat(Game game, PlayerId me, ImmutableList<LegalAction> actions, Plan plan, int pass)
    {
        var state = game.State;
        if (state.Step != Step.DeclareBlockers || !state.StackIsEmpty)
            return false;
        var spell = actions[plan.Action] is CastSpell { Card: var id } && state.Object(id) is { } card ? card : null;
        if (spell is not null ? Heuristics.CardRoles.Of(CastFace(state, (CastSpell)actions[plan.Action])) != Heuristics.Role.Trick
            : !(actions[plan.Action] is ActivateAbility { Source: var from, Index: var index } && state.Object(from) is { } source
                && Characteristics.AbilitiesOf(state, source).ElementAtOrDefault(index) is MTGRulesIR.Model.ActivatedAbility ability && Heuristics.CardRoles.OfAbility(ability) == Heuristics.Role.Trick))
            return false;
        bool Delirious(GameState end) => end.Player(me).Graveyard.Select(end.Object).SelectMany(x => x.Card.Types).Distinct().Count() >= 4;
        GameState End(Plan played)
        {
            try
            {
                var copy = game.Copy(state.Players.Select(p => p.Id == me ? new Forced(played, state.Turn, new PassiveAgent()) : (IDecisionMaker)new PassiveAgent()).ToList(), seed: 0);
                copy.Continue(maxTurns: int.MaxValue, throughTurn: state.Turn);
                return copy.State;
            }
            catch (Exception)
            {
                return null;
            }
        }
        // (What paid for it is no difference, nor is the card itself.)
        static string Told(GameState end, PlayerId who, int cards) => string.Join("|", end.Players.Select(p => $"{p.Life} {p.Poison} {p.Hand.Count + (p.Id == who ? cards : 0)} {p.Library.Count} {p.Lost}")
            .Concat(end.Battlefield.Select(x => Characteristics.Of(end, x).IsCreature ? CombatPlans.Looks(end, x)
                : $"{x.Controller} {x.Card.Name} {string.Join(",", (x.Counters ?? ImmutableDictionary<string, int>.Empty).Select(c => $"{c.Key}{c.Value}").Order(StringComparer.Ordinal))} {x.AttachedTo}").Order(StringComparer.Ordinal)));
        return End(plan) is { } with && End(new Plan(pass)) is { } without
            && Told(with, me, spell?.Zone == Zone.Hand ? 1 : 0) == Told(without, me, 0) && Delirious(with) == Delirious(without)
            && with.Players.All(p => p.Id == me || p.Graveyard.Count == without.Player(p.Id).Graveyard.Count);
    }

    /// <summary>
    /// Whether, in its first main phase with a land still to play, the plan's mana is taken from a creature that could attack: an animated 6/6 Forest tapped to move a
    /// Baseball Bat, with a Plains in hand. The land is played first, and then the plan is there again.
    /// </summary>
    static bool TapsAnAttackerForALand(Game game, PlayerId me, ImmutableList<LegalAction> actions, Plan plan)
    {
        var state = game.State;
        if (state.ActivePlayer != me || state.Step != Step.Main1 || !state.StackIsEmpty || actions[plan.Action] is not (CastSpell or ActivateAbility or TurnFaceUp or UnlockDoor)
            || !actions.Any(x => x is PlayLand { Card: var id } && state.Object(id) is { } land && !land.Card.Abilities.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).Any(n => n is MTGRulesIR.Model.EntersBattlefield { States: { } states } && states.Contains("Tapped"))))
            return false;
        var attackers = state.Battlefield.Where(x => x.Controller == me && Characteristics.Of(state, x) is { IsCreature: true, Power: > 0 } traits && CombatPlans.CanAttack(state, x, traits) && !ManaPayment.Produces(state, x).IsEmpty).ToList();
        return attackers.Count > 0 && After(game, me, plan) is { } after && attackers.Any(x => after.Object(x.Id) is { Zone: Zone.Battlefield, Tapped: true }
            && !(actions[plan.Action] is ActivateAbility { Source: var by } && by == x.Id));
    }

    /// <summary>
    /// Whether, before combat, the plan moves an equipment on that went to a creature this turn already, and that creature can still attack: a Glimmerlight went from one 1/1 Gremlin to
    /// the next for a mana, for its estimate was a hair higher, sixteen times in a hundred games. What has come since the player couldn't have chosen then (a creature that can attack at once).
    /// </summary>
    static bool MovesItOnceMore(GameState state, PlayerId me, ImmutableList<LegalAction> actions, Plan plan) =>
        state.ActivePlayer == me && state.Step == Step.Main1 && actions[plan.Action] is ActivateAbility action && state.Activations.GetValueOrDefault($"{action.Source}:{action.Index}") > 0
        && state.Object(action.Source) is { AttachedTo: { } on } equipment && state.Object(on) is { Zone: Zone.Battlefield } bearer && bearer.Controller == me
        && Characteristics.AbilitiesOf(state, equipment).ElementAtOrDefault(action.Index) is MTGRulesIR.Model.ActivatedAbility { Effect: MTGRulesIR.Model.Attach { Attachment: MTGRulesIR.Model.Self } }
        && CombatPlans.CanAttack(state, bearer, Characteristics.Of(state, bearer))
        && !state.Battlefield.Any(x => x.Controller == me && x.EnteredThisTurn && x.Id != on && CombatPlans.CanAttack(state, x, Characteristics.Of(state, x)));

    /// <summary>
    /// Whether the plan casts a permanent (or opens a door) that leaves this turn's combat as it was: carried out on a copy, every other
    /// creature is as strong, as able to attack and block, and on the same side as before, no life or card came of it, what came can't
    /// attack, nothing it says speaks of attacks or of other permanents, and no attack of its creatures counts what came.
    /// </summary>
    static bool NothingForCombat(Game game, PlayerId me, ImmutableList<LegalAction> actions, Plan plan)
    {
        var state = game.State;
        var (id, face) = actions[plan.Action] is CastSpell or UnlockDoor ? Heuristics.Restraint.Arriving(state, actions[plan.Action]) : (default, null);
        if (face is null || face.IsInstant || face.IsSorcery || face.IsLand || !face.Abilities.All(x => Quiet(x, face)))
            return false;
        if (After(game, me, plan) is not { } after)
            return false;
        static string Seen(GameState s, GameObject x)
        {
            var traits = Characteristics.Of(s, x);
            return $"{x.Controller.Value} {traits.IsCreature} {(traits.IsCreature ? $"{x.Tapped} {traits.Power}/{traits.Toughness} {x.Damage} {traits.Cant("Attack")} {traits.Cant("Block")} {string.Join(",", traits.Keywords.OrderBy(k => k, StringComparer.Ordinal))}" : "")}";
        }
        bool CanJoin(GameObject x) => Characteristics.Of(after, x) is { IsCreature: true } traits && x.Controller == me && traits.HasKeyword("Haste");
        return state.Players.All(p => after.Player(p.Id).Life == p.Life) && after.Player(me).Hand.Count == state.Player(me).Hand.Count - (actions[plan.Action] is CastSpell cast && state.Object(cast.Card)?.Zone == Zone.Hand ? 1 : 0)
            && state.Battlefield.All(x => x.Id == id || after.Object(x.Id) is { Zone: Zone.Battlefield } now && Seen(state, x) == Seen(after, now))
            && !after.Battlefield.Any(x => (x.Id == id || state.Object(x.Id) is not { Zone: Zone.Battlefield }) && (CanJoin(x) || CountsForAnAttack(after, me, x)));
    }

    static bool CastsInstantly(GameState state, LegalAction action) =>
        action is CastSpell { Card: var id } && state.Object(id) is { Zone: Zone.Hand, Card: var card } && (card.IsInstant || card.Keywords.Contains("Flash"));

    /// <summary>
    /// Whether the plan is a card castable at instant speed that brings a creature and does nothing else that shows now, on the opponent's turn: carried out, and the stack resolved,
    /// the position is what passing leaves (<paramref name="without"/>) and the creature, one card fewer in hand. What answers the stack differs from that (a counterspell, a creature
    /// for "each player sacrifices a creature"), and so does what waiting would lose (a card discarded, its lands tapped); that is for the rollouts to weigh.
    /// </summary>
    static bool AsGoodAfterAttackers(Game game, PlayerId me, ImmutableList<LegalAction> actions, Plan plan, GameState without)
    {
        var state = game.State;
        if (actions[plan.Action] is not CastSpell { Card: var id } || !CastsInstantly(state, actions[plan.Action]))
            return false;
        int Untapped(GameState s) => s.Battlefield.Count(x => x.Controller == me && !x.Tapped && x.Card.IsLand);
        if (without.Turn != state.Turn || without.Player(me).Hand.Count != state.Player(me).Hand.Count || Untapped(without) != Untapped(state) || After(game, me, plan) is not { } after || after.Turn != state.Turn)
            return false;
        bool Came(GameObject x) => without.Object(x.Id) is not { Zone: Zone.Battlefield };
        return state.Players.All(p => after.Player(p.Id).Life == without.Player(p.Id).Life && after.Player(p.Id).Hand.Count == without.Player(p.Id).Hand.Count - (p.Id == me ? 1 : 0)
                && (p.Id == me || after.Player(p.Id).Library.Count == without.Player(p.Id).Library.Count))
            && without.Battlefield.All(x => after.Object(x.Id) is { Zone: Zone.Battlefield } now && Seen(without, x) == Seen(after, now))
            && after.Battlefield.Where(Came).ToList() is var came && came.All(x => x.Controller == me && state.Object(x.Id) is not { Zone: Zone.Battlefield } && (x.Id == id || Characteristics.Of(after, x).IsCreature))
            && came.Any(x => Characteristics.Of(after, x).IsCreature);
    }

    /// <summary>
    /// Whether the plan, the player's attackers declared and nothing on the stack, is as good after the blocks: carried out, it leaves every creature of the opponent's as it is, each able to
    /// block the same attackers as before and no more of them needed for it, and took no life or card of theirs. Cards drawn or milled for itself, or life gained, are as good then too: Cache Grab, cast
    /// between the attack and the blocks, told the opponent there was no trick to fear with that mana. What gives an attacker flying or menace, taps or removes
    /// a blocker, or sets off anything else that shows is for the rollouts to weigh.
    /// </summary>
    static bool AsGoodAfterBlocks(Game game, PlayerId me, ImmutableList<LegalAction> actions, Plan plan)
    {
        var state = game.State;
        if (actions[plan.Action] is not (CastSpell or ActivateAbility or TurnFaceUp) || After(game, me, plan) is not { } after || after.Turn != state.Turn || after.Step != state.Step)
            return false;
        var cast = actions[plan.Action] is CastSpell { Card: var id } && state.Object(id) is { Zone: Zone.Hand } ? 1 : 0;
        return state.Players.All(p => p.Id == me ? after.Player(me).Life >= p.Life && after.Player(me).Hand.Count >= p.Hand.Count - cast
                : after.Player(p.Id).Life == p.Life && after.Player(p.Id).Hand.Count == p.Hand.Count && after.Player(p.Id).Library.Count == p.Library.Count)
            && state.Battlefield.All(x => after.Object(x.Id) is { Zone: Zone.Battlefield } now && now.Controller == x.Controller && (x.Controller == me ? now.Attacking == x.Attacking : Seen(state, x) == Seen(after, now)))
            && after.Battlefield.All(x => x.Controller == me || state.Object(x.Id) is { Zone: Zone.Battlefield })
            && CombatPlans.WaysToBlock(state, me) == CombatPlans.WaysToBlock(after, me);
    }

    /// <summary>
    /// Whether an attack of the player's this turn sets off something that counts the permanent, asks for it or could give it up: Arabella,
    /// Abandoned Doll, whose X is the creatures with power 2 or less (she attacked first, and Fear of Surveillance was cast after combat).
    /// </summary>
    static bool CountsForAnAttack(GameState state, PlayerId me, GameObject came)
    {
        static bool OnAttack(MTGRulesIR.Model.Event trigger) => trigger switch
        {
            MTGRulesIR.Model.ObjectEvent { Events: var events } => events.Any(e => e is "Attacks" or "AttacksOrBlocks" or "AttacksAlone" or "AttacksAPlayer" or "AttacksAnOpponent" or "AttacksAndIsntBlocked"),
            MTGRulesIR.Model.PlayerEvent { Event: "Attacks" or "AttacksAPlayer" } or MTGRulesIR.Model.PlayerAction { Action: "AttackedWith" } => true,
            MTGRulesIR.Model.EitherEvent { Events: var either } => either.Any(OnAttack),
            _ => false,
        };
        return state.Battlefield.Any(x => x.Controller == me && x.Id != came.Id && (Characteristics.Of(state, x) is not { IsCreature: true } traits || !x.Tapped && (!x.EnteredThisTurn || traits.HasKeyword("Haste")))
            && Characteristics.AbilitiesOf(state, x).Select(a => a is MTGRulesIR.Model.LabeledAbility labeled ? labeled.Ability : a)
            .OfType<MTGRulesIR.Model.TriggeredAbility>().Where(t => OnAttack(t.Trigger))
            .SelectMany(t => t.If is { } when ? MTGRulesIR.Lowering.NodeWalker.Nodes(t.Effect).Append(when) : MTGRulesIR.Lowering.NodeWalker.Nodes(t.Effect))
            .Where(n => n is MTGRulesIR.Model.Quantity or MTGRulesIR.Model.Condition or MTGRulesIR.Model.Sacrifice).SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).OfType<MTGRulesIR.Model.ObjectSelector>()
            .Any(s => s is { Quantifier: MTGRulesIR.Model.Quantifier.All or MTGRulesIR.Model.Quantifier.Any or MTGRulesIR.Model.Quantifier.Count, Filter: { } filter } && Filters.Matches(state, filter, came, me, x.Id)));
    }

    /// <summary>
    /// Whether the plan is something it could do at any time that changes nothing about the position yet (see <see cref="SearchOptions.Unhurried"/>):
    /// a flash creature, a creature turned up that attacks no better for it, or an ability of a permanent after which every creature is as it
    /// was and no life, card, mana or land came of it (what it makes, a creature that can't attack yet, is as good at the end of the opponent's turn).
    /// </summary>
    static bool ChangesNothingYet(Game game, PlayerId me, ImmutableList<LegalAction> actions, Plan plan)
    {
        var state = game.State;
        switch (actions[plan.Action])
        {
            case CastSpell cast:
                return state.Player(me).Hand.Count <= 7 && state.Object(cast.Card) is { } card && card.Card.Keywords.Contains("Flash") && NothingForCombat(game, me, actions, plan);
            case TurnFaceUp { Permanent: var id }:
                return state.Object(id) is { } hidden && hidden.Card.Abilities.All(x => (x is MTGRulesIR.Model.LabeledAbility labeled ? labeled.Ability : x) is MTGRulesIR.Model.StaticAbility || Quiet(x, hidden.Card))
                    && After(game, me, plan) is { } turned
                    && LeavesTheRest(state, turned, me, id) && turned.Object(id) is { Zone: Zone.Battlefield } shown && !AttacksBetter(state, hidden, turned, shown);
            case ActivateAbility { Source: var from, Index: var index }:
                return state.Object(from) is { Zone: Zone.Battlefield } source && Characteristics.AbilitiesOf(state, source) is var abilities
                    && abilities.ElementAtOrDefault(index) is MTGRulesIR.Model.ActivatedAbility && abilities.ElementAtOrDefault(index + 1) is not MTGRulesIR.Model.ActivationLimits
                    && After(game, me, plan) is { } after && LeavesTheRest(state, after, me, default) && after.PermissionList.Count == state.PermissionList.Count && after.Temporary.Count == state.Temporary.Count
                    && after.Player(me).Pool.Total <= state.Player(me).Pool.Total;
            default:
                return false;
        }
    }

    /// <summary>Whether a creature that could attack this turn does it better turned up: stronger, or harder to block.</summary>
    static bool AttacksBetter(GameState before, GameObject hidden, GameState after, GameObject shown)
    {
        if (before.Step is not (Step.Main1 or Step.BeginCombat) || shown.Tapped || Characteristics.Of(after, shown) is not { IsCreature: true } traits || traits.Cant("Attack") || shown.EnteredThisTurn && !traits.HasKeyword("Haste"))
            return false;
        var down = Characteristics.Of(before, hidden);
        return traits.Power > down.Power || Game.FewestBlockers(after, shown) > Game.FewestBlockers(before, hidden) || traits.Cant("BeBlocked") && !down.Cant("BeBlocked")
            || traits.Keywords.Any(k => k is not ("Defender" or "Reach" or "Flash" or "Ward") && !down.HasKeyword(k));
    }

    /// <summary>The position once the plan is carried out on a copy and what it put on the stack has resolved; null if it can't be told.</summary>
    static GameState After(Game game, PlayerId me, Plan plan) => Settling(game, me, plan)?.State;

    /// <summary>The same with what the player could do then.</summary>
    static Settled Settling(Game game, PlayerId me, Plan plan)
    {
        var settled = new Settled();
        try
        {
            game.Copy(game.State.Players.Select(p => p.Id == me ? new Forced(plan, game.State.Turn, settled) : (IDecisionMaker)settled).ToList(), seed: 0)
                .Continue(maxTurns: int.MaxValue, throughTurn: game.State.Turn);
        }
        catch (ProbeDone)
        {
        }
        catch (Exception)
        {
            return null;
        }
        return settled.State is null ? null : settled;
    }

    /// <summary>Whether the plan carried out brings a permanent that an attack of the player's this turn counts (<see cref="CountsForAnAttack"/>).</summary>
    static bool AddsToAnAttack(Game game, PlayerId me, Plan plan) =>
        After(game, me, plan) is { } after && after.Battlefield.Any(x => game.State.Object(x.Id) is not { Zone: Zone.Battlefield } && CountsForAnAttack(after, me, x));

    /// <summary>Whether the plan carried out leaves the opponent a creature fewer to block with, or a creature of the player's already there stronger or with a keyword more: before combat, not after.</summary>
    static bool HelpsTheAttack(Game game, PlayerId me, Plan plan)
    {
        var state = game.State;
        if (After(game, me, plan) is not { } after)
            return false;
        static bool Blocks(GameState s, GameObject x) => !x.Tapped && Characteristics.Of(s, x) is { IsCreature: true } traits && CombatPlans.MayBlock(s, x, traits);
        static bool Better(Characteristics was, Characteristics now) => was.IsCreature && now.IsCreature && (now.Power > was.Power || now.Toughness > was.Toughness || now.Keywords.Any(k => !was.HasKeyword(k)));
        return state.Battlefield.Any(x => after.Object(x.Id) is var now && (x.Controller != me
            ? Blocks(state, x) && !(now is { Zone: Zone.Battlefield } && now.Controller != me && Blocks(after, now))
            : now is { Zone: Zone.Battlefield } && Better(Characteristics.Of(state, x), Characteristics.Of(after, now))));
    }

    /// <summary>What a permanent looks like to whoever weighs a plan by what it leaves behind.</summary>
    static string Seen(GameState s, GameObject x)
    {
        var traits = Characteristics.Of(s, x);
        return $"{x.Controller.Value} {x.FaceDown} {traits.IsCreature} {(traits.IsCreature ? $"{x.Tapped} {traits.Power}/{traits.Toughness} {x.Damage} {traits.Cant("Attack")} {traits.Cant("Block")} {traits.Cant("BeBlocked")} {string.Join(",", traits.Keywords.OrderBy(k => k, StringComparer.Ordinal))}" : "")} {string.Join(",", (x.Counters ?? ImmutableDictionary<string, int>.Empty).OrderBy(c => c.Key, StringComparer.Ordinal).Select(c => $"{c.Key}{c.Value}"))}";
    }

    /// <summary>Whether all but one permanent is as it was: no life or card came or went, and nothing new but creatures that can't attack this turn.</summary>
    static bool LeavesTheRest(GameState state, GameState after, PlayerId me, ObjectId but)
    {
        return state.Players.All(p => after.Player(p.Id).Life == p.Life && after.Player(p.Id).Hand.Count == p.Hand.Count)
            && state.Battlefield.All(x => x.Id == but || after.Object(x.Id) is { Zone: Zone.Battlefield } now && Seen(state, x) == Seen(after, now))
            && after.Battlefield.All(x => state.Object(x.Id) is { Zone: Zone.Battlefield } || x.Controller == me && Characteristics.Of(after, x) is { IsCreature: true } traits && !traits.HasKeyword("Haste"));
    }

    /// <summary>An ability with no word about attacks, or about anything another permanent or spell of this turn would have of it.</summary>
    static bool Quiet(MTGRulesIR.Model.Ability ability, CardDefinition face) => ability switch
    {
        MTGRulesIR.Model.LabeledAbility labeled => Quiet(labeled.Ability, face),
        MTGRulesIR.Model.TriggeredAbility { Trigger: MTGRulesIR.Model.ObjectEvent { Subject: MTGRulesIR.Model.Self } or MTGRulesIR.Model.NamedEvent { Kind: "UnlockThisDoor" } } => true,
        MTGRulesIR.Model.TriggeredAbility { Trigger: MTGRulesIR.Model.ObjectEvent { Events: var events } } => events.All(x => x == "EntersTheBattlefield"),
        MTGRulesIR.Model.TriggeredAbility { Trigger: MTGRulesIR.Model.PhaseEvent phase } => !phase.At.Phase.Contains("Combat"),
        MTGRulesIR.Model.TriggeredAbility => false,
        MTGRulesIR.Model.ActivatedAbility activated => face.IsCreature && activated.Costs.Any(x => x is MTGRulesIR.Model.TapSelf),
        MTGRulesIR.Model.StaticAbility => !MTGRulesIR.Lowering.NodeWalker.Nodes(ability).Any(x => x is MTGRulesIR.Model.ObjectFilter),
        _ => true,
    };

    /// <summary>Lets the spell on the stack and what it triggers resolve, answering what's asked, and stops with the position then.</summary>
    /// <param name="wanted">An action by its <see cref="Key"/>, to say whether it is there then (<see cref="Offered"/>).</param>
    sealed class Settled(string wanted = null) : IDecisionMaker
    {
        readonly HeuristicAgent _meanwhile = new(0);
        public GameState State { get; private set; }
        public bool Offered { get; private set; }
        /// <summary>What it could do then.</summary>
        public ImmutableList<LegalAction> Options { get; private set; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is not ChooseAction { Paying: null } choose)
                return _meanwhile.Decide(state, decision);
            if (!state.StackIsEmpty)
                return DecisionResponse.Pass;
            (State, Options) = (state, choose.Options);
            Offered = wanted is not null && choose.Options.Any(x => Key(state, x) == wanted);
            throw new ProbeDone();
        }
    }

    /// <summary>
    /// Of the plans, the one after which (played out to the end of this turn with no one doing anything else) the opponent's
    /// next attack leaves the most life, when that's more than <paramref name="best"/> leaves; null otherwise.
    /// </summary>
    static Plan LeastIncoming(Game game, ChooseAction choose, List<Plan> plans, Plan best)
    {
        var me = choose.Player;
        int? Left(Plan plan)
        {
            var agents = game.State.Players.Select(p => p.Id == me ? new Forced(plan, game.State.Turn, new PassiveAgent()) : (IDecisionMaker)new PassiveAgent()).ToList();
            try
            {
                var copy = game.Copy(agents, seed: 0);
                copy.Continue(maxTurns: int.MaxValue, throughTurn: game.State.Turn);
                return copy.State.Player(me).Lost ? null : copy.State.Player(me).Life - Heuristics.Restraint.Incoming(copy.State, me);
            }
            catch (Exception)
            {
                return null;
            }
        }
        var floor = Left(best) ?? int.MinValue;
        var scored = plans.Where(p => p.Attackers is null && p.Blocks is null).Select(p => (Plan: p, Left: Left(p))).Where(x => x.Left is not null).ToList();
        return scored.Count > 0 && scored.MaxBy(x => x.Left.Value) is var most && most.Left > floor ? most.Plan : null;
    }

    /// <summary>Starts the action on a copy (with the mode, if given) and runs it to its first target or mode prompt; null if the copy failed.</summary>
    static Probe Run(Game game, ChooseAction choose, int action, int? mode)
    {
        var probe = new Probe(action, mode);
        var agents = game.State.Players.Select(p => p.Id == choose.Player ? probe : (IDecisionMaker)new Probe(-1, null)).ToList();
        try
        {
            game.Copy(agents, seed: 0).Continue(maxTurns: int.MaxValue, throughTurn: game.State.Turn);
        }
        catch (ProbeDone)
        {
        }
        catch (Exception)
        {
            return null;
        }
        return probe;
    }

    /// <summary>
    /// Starts an action on a copy and stops at its first target prompt, or at its mode prompt when no mode is given,
    /// noting it; any other player's decision, or the next action choice, stops it with nothing found.
    /// </summary>
    sealed class Probe(int action, int? mode) : IDecisionMaker
    {
        bool _acted, _moded;
        public ChooseTargets Found { get; private set; }
        public ChooseOne Modes { get; private set; }
        public GameState State { get; private set; }
        readonly HeuristicAgent _meanwhile = new(0);

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (action < 0 || _acted && decision is ChooseAction)
                throw new ProbeDone();
            if (!_acted)
            {
                _acted = true;
                return DecisionResponse.Choose(action);
            }
            if (decision is ChooseOne { Prompt: ModePrompt } modes && !_moded)
            {
                _moded = true;
                if (mode is { } chosen)
                    return DecisionResponse.Choose(Math.Min(chosen, modes.Options.Count - 1));
                (Modes, State) = (modes, state);
                throw new ProbeDone();
            }
            if (decision is ChooseTargets { Prompt: "Choose a target" } targets)
            {
                (Found, State) = (targets, state);
                throw new ProbeDone();
            }
            return _meanwhile.Decide(state, decision);
        }
    }

    sealed class ProbeDone : Exception;

    Plan Search(Game game, PlayerId me, ImmutableList<LegalAction> actions, List<Plan> plans, int decision, Func<Plan, double> spent)
    {
        var through = game.State.Turn + _options.Horizon;
        // A card it could cast at instant speed later, cast on its own turn with nothing on the stack, gives up what
        // waiting keeps (choosing its moment, a target that's a threat by then, the opponent left guessing): rollouts
        // don't see that, so casting it now must be better by a point to be chosen. Nowhere to Run on a creature that
        // couldn't attack or block yet tied with passing and was cast.
        var canWait = plans.Select(p => CouldWait(game.State, actions[p.Action])).ToArray();
        // A unit of the evaluation as a chance of winning, at an even game (its logistic's slope there).
        var spending = plans.Select(p => spent(p) / (4 * _evaluator.Scale)).ToArray();
        var total = new double[plans.Count];
        var counts = new int[plans.Count];
        var remaining = Enumerable.Range(0, plans.Count).ToList();
        // What the policy makes of the plans: only the differences count, set on the level of the first round's rollouts.
        // (Not asked where its word counts for nothing: a model used for its value alone.)
        var says = _options is { PolicyWeight: 0, PolicyCut: 0, Rollouts: > 0 } ? null : _options.Policy?.Evaluate(this, game, me, plans, actions).Options;
        var (saysLevel, level) = (says?.Average() ?? 0, (double?)null);
        if (says is not null && _options.Rollouts <= 0)
        {
            double Said(int c) => says[c] - (canWait[c] ? WaitingWorth : 0) - spending[c];
            remaining = [.. remaining.OrderByDescending(Said).ThenBy(c => c)];
            LastSearch = remaining.Select(c => (plans[c].Describe(game.State, actions), 0, Said(c))).ToList();
            _weighed = Enumerable.Range(0, plans.Count).Select(c => (plans[c], (double?)Said(c), 0)).ToList();
            _all = _means = remaining.Select(c => (plans[c], Said(c))).ToList();
            _playedOn = plan => Said(plans.FindIndex(x => ReferenceEquals(x, plan)));
            return plans[remaining[0]];
        }
        if (says is not null && _options.PolicyCut > 0)
            remaining.RemoveAll(c => says[c] < says.Max() - _options.PolicyCut && !(_options.KeepPrior && plans[c].Action == _preferred));
        var carried = _options.Lines ? BestLines(game, me, plans, remaining, decision, through) : plans;
        var rounds = (int)Math.Ceiling(Math.Log2(remaining.Count));
        var fuller = _options.Fuller && plans.Count >= 5;
        var next = 0;
        var played = new int[plans.Count];
        // With a time to keep to, each round has as many rollouts as there is time for at the pace of those before, two at the least at
        // first; and one still going well past the time (a board where every creature has something to activate) is given up.
        var clock = _options.Seconds > 0 ? Stopwatch.StartNew() : null;
        var allowed = Math.Max(LeastSeconds, (_options.Seconds - _thought) / 2);
        Func<bool> late = clock is null ? null : () => clock.Elapsed.TotalSeconds > allowed * 1.25 + LeastSeconds;
        void Play((int Candidate, int Rollout)[] jobs)
        {
            // (Deal by deal, so that every plan has had its turn when the time is up.)
            if (late is not null)
                jobs = [.. jobs.OrderBy(x => x.Rollout)];
            var results = new double?[jobs.Length];
            Parallel.For(0, jobs.Length, new ParallelOptions { MaxDegreeOfParallelism = _options.Parallelism ?? Environment.ProcessorCount },
                i => results[i] = late?.Invoke() == true ? null : Rollout(game, me, carried[jobs[i].Candidate], Seed(decision, jobs[i].Rollout), through, late));
            for (var i = 0; i < jobs.Length; i++)
            {
                Stats.Rollouts++;
                if (results[i] is not { } value)
                {
                    Stats.FailedRollouts++;
                    continue;
                }
                total[jobs[i].Candidate] += value;
                counts[jobs[i].Candidate]++;
            }
        }
        while (true)
        {
            // (Fuller: after two rollouts Cathartic Parting on a lifelinker, .381, was dropped for a card drawn at .277. Replayed over
            // decisions with 64 rollouts a plan, two a round lost .41 points of win chance a decision of five plans or more, four .33,
            // for a seventh more rollouts over all decisions; three, .36.)
            var each = Math.Max(fuller ? 4 : 2, _options.Rollouts / (remaining.Count * Math.Max(1, rounds)));
            if (clock is not null && _pace > 0)
                each = Math.Clamp((int)((allowed - clock.Elapsed.TotalSeconds) / (_pace * remaining.Count)), next == 0 ? Math.Min(2, each) : 1, each);
            Play(remaining.SelectMany(c => Enumerable.Range(next, each).Select(j => (Candidate: c, Rollout: j))).ToArray());
            next += each;
            if (clock is not null)
                _pace = clock.Elapsed.TotalSeconds / Math.Max(1, played.Sum() + remaining.Count * each);
            foreach (var c in remaining)
                played[c] = next;
            var even = Scale(counts.Select((n, c) => n == 0 ? 0 : total[c] / n).Max());
            var scale = _options.Scaled ? even : 1;
            if (says is not null)
                level ??= Enumerable.Range(0, plans.Count).Where(c => counts[c] > 0).Select(c => total[c] / counts[c] - says[c] + saysLevel).DefaultIfEmpty(0.5).Average();
            double Raw(int c) => says is null ? total[c] / counts[c] : (total[c] + _options.PolicyWeight * (says[c] - saysLevel + level.Value)) / (counts[c] + _options.PolicyWeight);
            double Mean(int c) => counts[c] == 0 ? -1 : Raw(c) - (canWait[c] ? WaitingWorth * scale : 0) - spending[c] * even;
            // Best first; ties go to the earlier candidate (the engine lists passing first).
            int Prior(int c) => _options.KeepPrior && plans[c].Action == _preferred && plans[c].Attackers is null && plans[c].Blocks is null ? 0 : 1;
            remaining = [.. remaining.OrderByDescending(Mean).ThenBy(Prior).ThenBy(c => c)];
            // Two left were just compared on the same rollouts: the better is the choice. More are halved (rounding up), so
            // k candidates take ⌈log2 k⌉ rounds, as the share per round assumed.
            // The fallback's choice, kept, makes a third.
            // (Level: and passing one more.)
            bool Kept(int c) => Prior(c) == 0 || _options.Level && spending.Any(x => x > 0) && c == remaining.Where(x => actions[plans[x].Action] is PassPriority).Cast<int?>().FirstOrDefault();
            if (remaining.Count <= 2 || remaining.Skip(2).All(Kept) || counts.Sum() >= _options.Rollouts * 2 || clock?.Elapsed.TotalSeconds >= allowed)
            {
                // Second: the winner's mean fell as it was played on, below what a plan dropped early stood at (Withering Torment for a
                // face-down Centipede, .41, with the Overlord of the Hauntwoods it had passed over at .49): such a plan is played on the
                // same deals as the winner and weighed again, two at most.
                for (var seconds = 0; _options.Second && seconds < 2; seconds++)
                {
                    if (Enumerable.Range(0, plans.Count).Where(c => !remaining.Contains(c) && Mean(c) > Mean(remaining[0])).OrderByDescending(Mean).Cast<int?>().FirstOrDefault() is not { } again)
                        break;
                    Play(Enumerable.Range(played[again], next - played[again]).Select(j => (again, j)).ToArray());
                    played[again] = next;
                    remaining = [.. remaining.Append(again).OrderByDescending(Mean).ThenBy(Prior).ThenBy(c => c)];
                }
                LastSearch = Enumerable.Range(0, plans.Count).OrderByDescending(Mean).ThenBy(Prior).ThenBy(c => c)
                    .Select(c => (plans[c].Describe(game.State, actions), counts[c], Mean(c))).ToList();
                _weighed = Enumerable.Range(0, plans.Count).Select(c => (plans[c], counts[c] == 0 ? (double?)null : Mean(c), counts[c])).ToList();
                // Only candidates that lasted to the final round were measured as well as the winner.
                _means = remaining.Select(c => (plans[c], Mean(c))).ToList();
                _all = Enumerable.Range(0, plans.Count).Select(c => (plans[c], Mean(c))).ToList();
                _playedOn = plan =>
                {
                    var c = plans.FindIndex(x => ReferenceEquals(x, plan));
                    if (played[c] < next)
                        Play(Enumerable.Range(played[c], next - played[c]).Select(j => (c, j)).ToArray());
                    played[c] = Math.Max(played[c], next);
                    return Mean(c);
                };
                return plans[remaining[0]];
            }
            var halved = remaining.Take((remaining.Count + 1) / 2).ToList();
            halved.AddRange(remaining.Where(c => Kept(c) && !halved.Contains(c)).ToList());
            remaining = halved;
        }
    }

    /// <summary>Takes out every land that only makes mana (<see cref="Heuristics.LandChoice.Plain"/>) but the best of them (see <see cref="SearchOptions.WiseLands"/>).</summary>
    void BestLandOnly(GameState state, ImmutableList<LegalAction> options, List<int> candidates)
    {
        var lands = candidates.Where(i => options[i] is PlayLand play && state.Object(play.Card) is { } land && Heuristics.LandChoice.Plain(land.Card)).ToList();
        if (lands.Count < 2)
            return;
        int Best(bool unused)
        {
            var score = Heuristics.HeuristicAgent.LandScorer(state, state.Priority, true, true, true, true, together: true, unused: unused);
            return lands.MaxBy(i => score(state.Object(((PlayLand)options[i]).Card).Card));
        }
        var best = Best(false);
        // (Unused: only for a land that enters tapped. Between two that don't, the one that pays for something now is as good.)
        if (_options.Unused && Best(true) is var slow && Heuristics.LandChoice.EntersTapped(state, state.Priority, state.Object(((PlayLand)options[slow]).Card).Card))
            best = slow;
        candidates.RemoveAll(i => i != best && lands.Contains(i));
    }

    /// <summary>
    /// Whether the action casts a card it could as well cast later at instant speed (an instant, or a card with flash), on
    /// its own turn with nothing on the stack: in a main phase, and at the beginning of combat too (Dispatch tapping a
    /// creature that couldn't block its flier anyway tied with passing and was cast). Once attackers are declared, and on
    /// the opponent's turn, an instant is cast when it's meant to be, so there's no waiting to weigh.
    /// </summary>
    public static bool CouldWait(GameState state, LegalAction action) =>
        state is { StackIsEmpty: true } && (state.IsMainPhase || state.Step == Step.BeginCombat) && state.Priority == state.ActivePlayer
        && action is CastSpell cast && state.Object(cast.Card) is { } card && (card.Card.IsInstant || card.Card.Keywords.Contains("Flash"))
        && !Heuristics.Restraint.KillsOnlyNow(state, state.Priority, action);

    /// <summary>What holding a card it could cast at instant speed is worth, as a chance of winning (see <see cref="Search"/>).</summary>
    public const double WaitingWorth = 0.01;

    /// <summary>One rollout: a copy of the game with the hidden cards dealt again, the plan carried out, played on and scored as a chance of winning; null if the copy failed.</summary>
    double? Rollout(Game game, PlayerId me, Plan plan, int seed, int through, Func<bool> late = null)
    {
        var from = game.State.Turn;
        var passed = _options.LeafAt > 0 && from + _options.LeafAt < through ? new GameState[_options.LeafAt + 1] : null;
        var copy = CopyFor(game, me, plan, seed, passed is null ? late is null ? null : x => new Hurried(x, late) : x => new Watching(late is null ? x : new Hurried(x, late), from, passed, int.MaxValue, new CarriedOut(false)));
        try
        {
            copy.Continue(maxTurns: int.MaxValue, throughTurn: through, pastSkips: _options.PastSkips);
        }
        catch (Exception)
        {
            return null;
        }
        if (passed?[^1] is not { } first)
            return Outcome(copy.State, from, me, Judge(copy.State, copy.State, me));
        // Won or lost between the two: that's the later look's word, the first keeps its share.
        return Judge(copy.State, first, me, Outcome(copy.State, from, me, _evaluator.WinProbability(copy.State, me)));
    }

    /// <summary>Plays as the inner agent until it is too late.</summary>
    sealed class Hurried(IDecisionMaker inner, Func<bool> late) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => late() ? throw new ProbeDone() : inner.Decide(state, decision);
    }

    /// <summary>A rollout's worth as a chance of winning: the evaluation's of where it ends, with the second judge's and the policy's shares, theirs of <paramref name="learned"/> (see <see cref="SearchOptions.LeafAt"/>).</summary>
    double Judge(GameState end, GameState learned, PlayerId me, double? told = null)
    {
        var worth = told ?? _evaluator.WinProbability(end, me);
        if (learned.Over)
            return worth;
        if (_options.Leaf is { } second && _options.LeafWeight > 0)
            worth += _options.LeafWeight * (second.WinProbability(learned, me) - worth);
        if (_options.Policy is { } policy && _options.ValueWeight > 0)
            worth += _options.ValueWeight * (policy.Value(learned, me) - worth);
        return worth;
    }

    /// <summary>Each plan's mean over as many rollouts, all plans on the same deals, apart from the search's own.</summary>
    public double[] PlayedOut(Game game, PlayerId me, IReadOnlyList<Plan> plans, int rollouts, int horizon)
    {
        var results = new double?[plans.Count * rollouts];
        Parallel.For(0, results.Length, new ParallelOptions { MaxDegreeOfParallelism = _options.Parallelism ?? Environment.ProcessorCount },
            i => results[i] = Rollout(game, me, plans[i / rollouts], Seed(-1 - Stats.Decisions, i % rollouts), game.State.Turn + horizon));
        return [.. Enumerable.Range(0, plans.Count).Select(p => results.Skip(p * rollouts).Take(rollouts).Average() ?? 0.5)];
    }

    /// <summary>The most attacks tried after a plan, and the rollouts each gets to be chosen by.</summary>
    const int MostLines = 4, LineRollouts = 4;

    /// <summary>
    /// The plans as their rollouts play them: in its own first main phase each with the attack that goes best with it, on a few rollouts of
    /// their own deals. The simple bot attacks only with what is safe, so a rollout showed removal without the attack it opens; the
    /// attack itself is searched when its time comes, and nothing here holds it to this one.
    /// </summary>
    List<Plan> BestLines(Game game, PlayerId me, List<Plan> plans, List<int> candidates, int decision, int through)
    {
        var state = game.State;
        if (state.ActivePlayer != me || state.Step != Step.Main1 || !state.StackIsEmpty)
            return plans;
        var lines = candidates.SelectMany(c => AttackLines(game, me, plans[c]) is { Count: > 1 } several ? several.Select(x => (Candidate: c, Line: x)) : []).ToList();
        if (lines.Count == 0)
            return plans;
        var results = new double?[lines.Count * LineRollouts];
        Parallel.For(0, results.Length, new ParallelOptions { MaxDegreeOfParallelism = _options.Parallelism ?? Environment.ProcessorCount },
            i => results[i] = Rollout(game, me, lines[i / LineRollouts].Line, Seed(decision, 1_000_000 + i % LineRollouts), through));
        Stats.Rollouts += results.Length;
        List<Plan> played = [.. plans];
        foreach (var group in lines.Select((x, i) => (x.Candidate, x.Line, Mean: results.Skip(i * LineRollouts).Take(LineRollouts).Average() ?? -1)).GroupBy(x => x.Candidate))
            played[group.Key] = group.MaxBy(x => x.Mean).Line;
        return played;
    }

    /// <summary>The plan with the attacks that may follow it this turn: left to the rollouts' player first, then those of <see cref="CombatPlans.Attacks"/> as the board stands once it has resolved, the largest first.</summary>
    public List<Plan> AttackLines(Game game, PlayerId me, Plan plan) =>
        After(game, me, plan) is not { } after ? [plan]
        : [plan, .. AttackPlans(after, me).Where(x => x.Count > 0).OrderByDescending(x => x.Count).Take(MostLines - 1).Select(x => plan with { Attackers = x })];

    /// <summary>The game with the hidden cards dealt again and the plan to be carried out, both sides the rollouts' players.</summary>
    /// <param name="players">Who plays both sides, from a seed; null for the rollouts' player.</param>
    Game CopyFor(Game game, PlayerId me, Plan plan, int seed, Func<IDecisionMaker, IDecisionMaker> watched = null, Func<int, IDecisionMaker> players = null)
    {
        players ??= s => Ganging(_policy(s));
        var decks = _options.Decks;
        var state = _options.Redeal
            ? HiddenInformation.Redeal(game.State, me, new Random(seed), decks is null ? null : (opponent, count, rng) => decks.Deal(game.State, me, opponent, count, rng))
            : null;
        var agents = game.State.Players
            .Select(p => p.Id == me ? plan is null ? players(seed ^ 0x5bd1e995) : new Forced(plan, game.State.Turn, players(seed ^ 0x5bd1e995)) : players(seed + 7919 * (p.Id.Value + 1)))
            .Select(x => watched is null ? x : watched(x)).ToList();
        return game.Copy(agents, seed: seed, state: state);
        IDecisionMaker Ganging(IDecisionMaker policy) => _options.Ganged ? new Ganging(policy) : policy;
    }

    /// <summary>With more than 0, the next searched decision's plans are each played to the end of the game this many times as well (see <see cref="Studied"/>), unless there are more than eight; it changes no choice.</summary>
    public int StudyPlayouts { get; set; }

    /// <summary>With both, a studied decision's plans are played to the end by <see cref="StrongPlayer"/> on both sides too, as often as this says of each plan once the rollouts' player has been through them: on the first of the same deals.</summary>
    public Func<StudiedDecision, IReadOnlyList<int>> StrongPlayouts { get; set; }

    /// <summary>A policy asked about each studied decision (<see cref="StudiedDecision.Says"/>), to hold against what its plans come to; it changes no choice.</summary>
    public IPolicy StudyPolicy { get; set; }

    /// <summary>The better player of <see cref="StrongPlayouts"/>, from a seed.</summary>
    public Func<int, IDecisionMaker> StrongPlayer { get; set; }

    /// <summary>After how many turns' ends a studied playout's position is kept.</summary>
    public int StudyDepth { get; set; } = 3;

    /// <summary>With more than 0, wherever <see cref="SearchOptions.Used"/> keeps the mana that would have gone on a permanent, both are played to the end of the game this many times and <see cref="HeldFor"/> is told; it changes no choice.</summary>
    public int HoldPlayouts { get; set; }

    /// <summary>The position, what passing and the permanent came to, and by how much the search had passing ahead.</summary>
    public Action<GameState, StudiedDecision, double> HeldFor { get; set; }

    /// <summary>What the last studied decision's plans came to.</summary>
    public StudiedDecision Studied { get; set; }

    /// <summary>
    /// A decision with what each of its plans really leads to: every plan on the same deals, played by the rollouts' players to the end.
    /// A search's choice, its horizon and its judge can be held against that, where a match of hundreds of games tells little.
    /// </summary>
    /// <param name="Playouts">For each plan, each deal's playout.</param>
    /// <param name="Kinds">What kind of plan each is: pass, land, creature, removal, spell, ability, attack, no attack, block, no block.</param>
    /// <param name="Strong">For each plan, the playouts by <see cref="StrongPlayer"/>, the first on the first deal of <paramref name="Playouts"/> and so on.</param>
    /// <param name="Says">What <see cref="StudyPolicy"/> made of each plan.</param>
    public sealed record StudiedDecision(GameState State, PlayerId Player, IReadOnlyList<string> Plans, IReadOnlyList<IReadOnlyList<StudiedPlayout>> Playouts, IReadOnlyList<string> Kinds = null, IReadOnlyList<IReadOnlyList<StudiedPlayout>> Strong = null, IReadOnlyList<double> Says = null);

    /// <summary>What kind of plan it is (<see cref="StudiedDecision.Kinds"/>).</summary>
    public static string Kind(GameState state, PlayerId me, ImmutableList<LegalAction> actions, Plan plan) => plan switch
    {
        { Attackers: { } attack } => attack.Count > 0 ? "attack" : "no attack",
        { Blocks: { } blocks } => blocks.Count > 0 ? "block" : "no block",
        _ => actions[plan.Action] switch
        {
            PassPriority => "pass",
            PlayLand => "land",
            CastSpell cast when state.Object(cast.Card) is { } card => plan.Targets is { } targets && targets.Any(t => t.IsObject && state.Object(t.Object.Value) is { Zone: Zone.Battlefield } hit && hit.Controller != me) ? "removal" : card.Card.IsCreature ? "creature" : "spell",
            CastSpell => "spell",
            _ => "ability",
        },
    };

    /// <param name="At">The position at the first decision after this turn, after the next and so on (<see cref="StudyDepth"/>); null once the game was over by then.</param>
    /// <param name="Won">Whether the player won; null when no one had by turn 40, or the copy failed.</param>
    /// <param name="Seconds">What it took, on its thread.</param>
    /// <param name="Leaf">What the evaluation makes of the playout after the next turn, where a rollout ends; null when the copy failed.</param>
    /// <param name="Carried">The position once the plan is carried out: the first one after it where a player may act and the stack is empty, an attack's or block's from combat damage on; the next turn's first at the latest.</param>
    /// <param name="Elsewhere">The same on another deal and with other luck than the playout's own, where that was asked for: what is made of it shares nothing with what the playout came to. Null when it wasn't, or the copy failed.</param>
    public sealed record StudiedPlayout(IReadOnlyList<GameState> At, bool? Won, int Turns, double? Leaf = null, GameState Carried = null, GameState Elsewhere = null, double Seconds = 0);

    /// <summary>Each plan played to the end <paramref name="playouts"/> times, every plan on the same deals and luck, which <paramref name="decision"/> tells from another decision's.</summary>
    /// <param name="horizon">The positions to keep: at the first decision after each of so many turns past this one, the game's end standing for those it never came to (0: three, and none for those).</param>
    /// <param name="whole">False: played no further than the last of those, the very positions a whole playout goes through in a quarter of the time or so.</param>
    /// <param name="elsewhere">Each plan is carried out once more for each playout, on a deal apart (<see cref="StudiedPlayout.Elsewhere"/>), the same for every plan.</param>
    /// <param name="players">Who plays both sides on, from a seed, on the same deals; null for the rollouts' player.</param>
    public IReadOnlyList<IReadOnlyList<StudiedPlayout>> Study(Game game, PlayerId me, ImmutableList<LegalAction> actions, List<Plan> plans, int playouts, int decision, int horizon = 0, bool whole = true, bool elsewhere = false, Func<int, IDecisionMaker> players = null) =>
        PlayedToTheEnd(game, me, actions, plans, plans.Select(_ => playouts).ToList(), decision, players, horizon, whole, elsewhere);

    IReadOnlyList<IReadOnlyList<StudiedPlayout>> PlayedToTheEnd(Game game, PlayerId me, ImmutableList<LegalAction> actions, List<Plan> plans, IReadOnlyList<int> times, int decision, Func<int, IDecisionMaker> players, int horizon = 0, bool whole = true, bool elsewhere = false)
    {
        var played = times.Select(n => new StudiedPlayout[n]).ToList();
        var jobs = times.SelectMany((n, plan) => Enumerable.Range(0, n).Select(deal => (Plan: plan, Deal: deal))).ToList();
        Parallel.For(0, jobs.Count, new ParallelOptions { MaxDegreeOfParallelism = _options.Parallelism ?? Environment.ProcessorCount }, job =>
        {
            var (plan, deal) = jobs[job];
            var clock = Stopwatch.StartNew();
            var playout = PlayOn(game, me, plans[plan], decision, deal, horizon, whole, players);
            played[plan][deal] = playout.Leaf is null || !elsewhere ? playout
                : playout with { Elsewhere = CarriedElsewhere(game, me, plans[plan], Seed(-1 - decision, times[plan] + deal)), Seconds = clock.Elapsed.TotalSeconds };
        });
        return played;
    }

    /// <summary>
    /// One playout of <see cref="Study"/>, on the calling thread: a plan played on on one of a decision's deals, which are the same for every plan of it. The game may be a copy
    /// kept from when the decision was made (<see cref="Game.Copy"/>), as nothing here changes it or this agent: many may be played at once.
    /// </summary>
    /// <param name="most">A playout that has taken longer is given up, as one that failed is: its <see cref="StudiedPlayout.Leaf"/> is null.</param>
    /// <param name="passing">Told each of <see cref="StudiedPlayout.At"/>'s positions as the playout comes to it, with the turns gone by.</param>
    /// <param name="stop">With <paramref name="most"/>, gives the playout up at its next decision.</param>
    public StudiedPlayout PlayOn(Game game, PlayerId me, Plan plan, int decision, int deal, int horizon, bool whole, Func<int, IDecisionMaker> players = null, TimeSpan? most = null, Action<int, GameState> passing = null, CancellationToken stop = default)
    {
        var clock = Stopwatch.StartNew();
        // Apart from the search's own deals: it isn't to be judged on what it has seen.
        var seen = new GameState[horizon > 0 ? Math.Max(3, horizon + 1) : StudyDepth];
        var carried = new CarriedOut(plan is not null && (plan.Attackers is { Count: > 0 } || plan.Blocks is not null));
        Game copy;
        try
        {
            copy = CopyFor(game, me, plan, Seed(-1 - decision, deal), x => new Watching(x, game.State.Turn, seen, whole ? int.MaxValue : horizon, carried, most is { } limit ? () => clock.Elapsed > limit || stop.IsCancellationRequested : null, passing), players);
            try
            {
                copy.Continue(maxTurns: 40, pastSkips: _options.PastSkips);
            }
            catch (HorizonReached)
            {
            }
        }
        catch (Exception)
        {
            return new(seen, null, 0, Seconds: clock.Elapsed.TotalSeconds);
        }
        // (A turn that went by with nothing to decide is told by the next.)
        for (var i = horizon; i > 0; i--)
            seen[i] ??= i == horizon ? copy.State : seen[i + 1];
        var over = seen[1] ?? copy.State;
        return new(seen, copy.State.Winner is { } winner ? winner == me : null, copy.State.Turn - game.State.Turn, Judged(over, game.State.Turn, me),
            carried.State ?? seen.FirstOrDefault(x => x is not null) ?? copy.State, Seconds: clock.Elapsed.TotalSeconds);
    }

    /// <summary>The position a plan leaves behind (<see cref="StudiedPlayout.Carried"/>) on one of a decision's deals, by the rollouts' player; null when the copy failed.</summary>
    public GameState CarriedOn(Game game, PlayerId me, Plan plan, int decision, int deal) => CarriedElsewhere(game, me, plan, Seed(-1 - decision, deal));

    /// <summary>The position each plan leaves behind (<see cref="StudiedPlayout.Carried"/>), all on the same deal of what is hidden, none of a rollout's; null for a plan whose copy failed.</summary>
    public IReadOnlyList<GameState> CarriedOutOnce(Game game, PlayerId me, IReadOnlyList<Plan> plans)
    {
        var left = new GameState[plans.Count];
        Parallel.For(0, plans.Count, new ParallelOptions { MaxDegreeOfParallelism = _options.Parallelism ?? Environment.ProcessorCount }, i => left[i] = CarriedElsewhere(game, me, plans[i], Seed(-1 - Stats.Decisions, 99_999)));
        return left;
    }

    GameState CarriedElsewhere(Game game, PlayerId me, Plan plan, int seed)
    {
        var carried = new CarriedOut(plan.Attackers is { Count: > 0 } || plan.Blocks is not null);
        try
        {
            var copy = CopyFor(game, me, plan, seed, x => new Watching(x, game.State.Turn, [], 0, carried));
            copy.Continue(maxTurns: 40, pastSkips: _options.PastSkips);
            return carried.State ?? copy.State;
        }
        catch (HorizonReached)
        {
            return carried.State;
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>
    /// What the rollouts' player does with a plan, for reading a score: of <paramref name="rollouts"/> on the deals of a search, in how many
    /// the player of <paramref name="choose"/> did each thing afterwards, by the turn and step ("+1 DeclareAttackers cast Get Out"), and who attacked with what.
    /// </summary>
    public IReadOnlyList<(string Did, int Rollouts)> Trace(Game game, ChooseAction choose, Plan plan, int rollouts)
    {
        var did = new HashSet<string>[rollouts];
        Parallel.For(0, rollouts, new ParallelOptions { MaxDegreeOfParallelism = _options.Parallelism ?? Environment.ProcessorCount }, i =>
        {
            did[i] = [];
            try
            {
                CopyFor(game, choose.Player, plan, Seed(Stats.Decisions, i), x => new Tracing(x, choose.Player, game.State.Turn, did[i]))
                    .Continue(maxTurns: int.MaxValue, throughTurn: game.State.Turn + _options.Horizon, pastSkips: _options.PastSkips);
            }
            catch (Exception)
            {
            }
        });
        return did.SelectMany(x => x).GroupBy(x => x).Select(x => (x.Key, x.Count())).OrderByDescending(x => x.Item2).ToList();
    }

    sealed class Tracing(IDecisionMaker inner, PlayerId me, int from, HashSet<string> did) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision)
        {
            var response = inner.Decide(state, decision);
            if (decision is ChooseAction { Paying: null } choose && choose.Player == me && response.Index >= 0 && response.Index < choose.Options.Count && choose.Options[response.Index] is not PassPriority)
                did.Add($"+{state.Turn - from} {state.Step} {new Plan(response.Index).Describe(state, choose.Options)}{(state.StackIsEmpty ? "" : " in answer")}");
            else if (decision is ChooseAttackers { Candidates.Count: > 0 } attackers)
            {
                var sent = string.Join(", ", (response.Objects ?? response.Attacks?.Select(x => x.Attacker) ?? []).Select(x => state.Object(x)?.Card.Name).Order());
                did.Add($"+{state.Turn - from} {(attackers.Player == me ? "" : "they ")}attack with {(sent == "" ? "nothing" : sent)}");
            }
            return response;
        }
    }

    /// <summary>What a playout that got to <paramref name="end"/> is worth by the evaluation, or by <paramref name="judge"/> (<see cref="Outcome"/>).</summary>
    public double Judged(GameState end, int fromTurn, PlayerId me, Func<GameState, PlayerId, double> judge = null) => Outcome(end, fromTurn, me, end.Over && end.Winner is not null ? 0 : (judge ?? _evaluator.WinProbability)(end, me));

    /// <summary>A playout that was to go no further.</summary>
    sealed class HorizonReached : Exception;

    /// <summary>Where a playout's plan had been carried out (<see cref="StudiedPlayout.Carried"/>), as both players' agents see it.</summary>
    sealed class CarriedOut(bool fights)
    {
        bool _acted;

        public GameState State { get; private set; }

        public void See(GameState state, Decision decision, int from)
        {
            if (State is not null || decision is not ChooseAction choose)
                return;
            // (The first one asked for is the plan's own action.)
            if (_acted && choose.Paying is null && (state.Turn > from || state.StackIsEmpty && (!fights || state.Step >= Step.CombatDamage)))
                State = state;
            _acted = true;
        }
    }

    /// <summary>Plays as the inner agent and keeps the position at the first decision after each of the coming turns' ends, stopping at the <paramref name="last"/>, and where the plan had been <paramref name="carried"/> out. With no positions to keep, it stops there.</summary>
    sealed class Watching(IDecisionMaker inner, int from, GameState[] seen, int last, CarriedOut carried, Func<bool> late = null, Action<int, GameState> passing = null) : IGameDecisionMaker
    {
        public DecisionResponse Decide(Game game, Decision decision)
        {
            See(game.State, decision);
            return inner is IGameDecisionMaker knowing ? knowing.Decide(game, decision) : inner.Decide(game.State, decision);
        }

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            See(state, decision);
            return inner.Decide(state, decision);
        }

        void See(GameState state, Decision decision)
        {
            carried.See(state, decision, from);
            if (seen.Length == 0 && carried.State is not null)
                throw new HorizonReached();
            var past = state.Turn - from - 1;
            if (past >= 0 && past < seen.Length && seen[past] is null)
            {
                seen[past] = state;
                passing?.Invoke(past, state);
            }
            if (past >= last)
                throw new HorizonReached();
            if (late?.Invoke() == true)
                throw new TimeoutException("The playout took too long.");
        }
    }

    /// <summary>
    /// A rollout's worth: a game won sooner is worth a little more, and one lost later a little less bad (with the opponent at 1
    /// life and no blocker, attacking now and passing, winning a turn later, both scored 100%, and the tie went to passing); a
    /// game not over by the horizon, its <paramref name="estimate"/>, short of any game won (or above any lost) within it.
    /// </summary>
    public static double Outcome(GameState end, int fromTurn, PlayerId me, double estimate)
    {
        if (end is { Over: true, Winner: { } winner })
        {
            var turns = Math.Min(Math.Max(0, end.Turn - fromTurn), 10);
            return winner == me ? 1 - SoonerWorth * turns : SoonerWorth * turns;
        }
        return end.Over ? estimate : Math.Clamp(estimate, SoonerWorth * 11, 1 - SoonerWorth * 11);
    }

    /// <summary>What a turn's delay takes from a won game (and adds to a lost one), less than the waiting margin.</summary>
    public const double SoonerWorth = 0.001;

    int Seed(int decision, int rollout) => Seeds.Combine(_options.Seed, decision, rollout);

    internal static ImmutableList<(ObjectId, ObjectId)> Legal(ImmutableList<(ObjectId Blocker, ObjectId Attacker)> plan, ChooseBlockers blockers)
    {
        var used = new HashSet<ObjectId>();
        return plan.Where(x => blockers.LegalBlocks.Contains(x) && used.Add(x.Blocker)).ToImmutableList();
    }

    /// <summary>Plays as <paramref name="then"/>, but carries out the plan at the decision asked first, and its attack or block when that is declared this turn.</summary>
    public static IDecisionMaker Carrying(Plan plan, int turn, IDecisionMaker then) => new Forced(plan, turn, then);

    /// <summary>The rollouts' player of <see cref="SearchOptions.Ganged"/>, for holding it against how a person played.</summary>
    public static IDecisionMaker Gang(IDecisionMaker inner) => new Ganging(inner);

    /// <summary>
    /// Plays as the rollout agent, but blocks one attacker with two creatures as well (<see cref="CombatPlans.Sensible"/>), and keeps home
    /// what would be so blocked. (Both sides: with only the opponent blocking so, its own quick player ran into it next turn, and
    /// any removal that took a blocker looked the better for it.)
    /// </summary>
    sealed class Ganging(IDecisionMaker inner) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseBlockers blockers => new DecisionResponse(Blocks: Legal(CombatPlans.Sensible(state, blockers.Player, pairs: true, both: true), blockers)),
                ChooseAttackers attackers when inner.Decide(state, decision) is { Objects: { Count: > 0 } sent } attack =>
                    sent.Where(x => !CombatPlans.OfferedToTwo(state, attackers.Player, x)).ToList() is var kept && kept.Count < sent.Count ? HeuristicAgent.AtPlaneswalkers(state, attackers, kept) : attack,
                _ => inner.Decide(state, decision),
            };
    }

    /// <summary>Carries out the plan in a rollout: its action at the decision the copy resumes with, and its attack or block when that declaration comes this turn; then plays as the rollout agent.</summary>
    sealed class Forced(Plan plan, int turn, IDecisionMaker then) : IGameDecisionMaker
    {
        bool _acted, _attacked, _blocked, _targeted, _moded;
        int _asked, _next;

        /// <summary>How many of the plays to follow haven't been made.</summary>
        public int Left => (plan.Then?.Count ?? 0) - _next + _missed;
        int _missed;
        Plan _then;

        /// <summary>Which of the choices left to its player the last one was; null when the plan itself answered it.</summary>
        public int? Asked { get; private set; }

        public DecisionResponse Decide(Game game, Decision decision) =>
            Planned(game.State, decision) ?? (then is IGameDecisionMaker knowing ? knowing.Decide(game, decision) : then.Decide(game.State, decision));

        public DecisionResponse Decide(GameState state, Decision decision) => Planned(state, decision) ?? then.Decide(state, decision);

        DecisionResponse Planned(GameState state, Decision decision)
        {
            Asked = null;
            if (!_acted && decision is ChooseAction)
            {
                _acted = true;
                return DecisionResponse.Choose(plan.Action);
            }
            if (plan.Then is { } more && decision is ChooseAction { Paying: null } choose && state.StackIsEmpty && state.Turn == turn && state.IsMainPhase)
                while (_next < more.Count)
                {
                    (var key, _then) = more[_next++];
                    (_targeted, _moded) = (false, false);
                    if (choose.Options.FindIndex(x => Key(state, x) == key) is var again and >= 0)
                        return DecisionResponse.Choose(again);
                    _missed++;
                }
            var now = _then ?? plan;
            if (now.Mode is { } mode && !_moded && decision is ChooseOne { Prompt: ModePrompt } modes)
            {
                _moded = true;
                return DecisionResponse.Choose(Math.Min(mode, modes.Options.Count - 1));
            }
            if (now.Targets is { } chosen && !_targeted && decision is ChooseTargets { Prompt: "Choose a target" } targets)
            {
                _targeted = true;
                var legal = chosen.Where(targets.Candidates.Contains).ToList();
                if (legal.Count > 0 && legal.Count >= targets.Min)
                    return DecisionResponse.Of(legal.Take(targets.Max));
            }
            if (plan.Attackers is { } attack && !_attacked && decision is ChooseAttackers attackers && state.Turn == turn)
            {
                _attacked = true;
                return HeuristicAgent.AtPlaneswalkers(state, attackers, attackers.Candidates.Where(attack.Contains).ToList());
            }
            if (plan.Blocks is { } blocks && !_blocked && decision is ChooseBlockers blockers && state.Turn == turn)
            {
                _blocked = true;
                return new DecisionResponse(Blocks: Legal(blocks, blockers));
            }
            if (_acted && decision is YesNo or ChooseOne or ChooseNumber or ChooseTargets)
            {
                Asked = _asked++;
                if (plan.Answer is { } answer && answer.At == Asked && answer.Prompt == decision.Prompt
                    && (decision is not ChooseTargets asked || answer.Response.Targets.All(asked.Candidates.Contains) && answer.Response.Targets.Count >= asked.Min && answer.Response.Targets.Count <= asked.Max))
                    return answer.Response;
            }
            return null;
        }
    }

    /// <summary>
    /// The actions worth trying, by index: one of each distinct action (two copies of the same card in hand, or the
    /// same ability of two copies of a permanent, are one), at most <see cref="SearchOptions.MaxCandidates"/>, keeping
    /// passing, a land, and the costliest spells and abilities.
    /// </summary>
    /// <summary>With <see cref="SearchOptions.HoldTricks"/>, the fallback's own choice at this decision, kept as a candidate even if it's a trick.</summary>
    int? _preferred;

    public List<int> Candidates(GameState state, ImmutableList<LegalAction> options)
    {
        var holdTricks = _options.HoldTricks && state.Step != Step.DeclareBlockers && !Heuristics.Restraint.UnderThreat(state, state.Priority);
        var holdInstants = _options.HoldInstants && (_options.Careful ? state.Stack.All(x => x.Controller == state.Priority && x.Kind != StackKind.Spell) : state.StackIsEmpty) && state.IsMainPhase && state.Priority == state.ActivePlayer;
        var seen = new HashSet<string>();
        var distinct = new List<int>();
        // Playing a land on its own main phase is all but always right, and its worth shows only past the horizon, where
        // rollouts can't see it: with a land to play, passing isn't a candidate.
        // Except a last card it has no use for (Restraint.HoldLastLand): that land stays in hand, and isn't a candidate.
        var holdLand = Heuristics.Restraint.HoldLastLand(state, state.ActivePlayer);
        var landToPlay = (_options.Prune || _options.LandDrop) && !holdLand && options.Any(x => x is PlayLand && !Heuristics.Restraint.ReturnsOnlyItself(state, state.Priority, x));
        // A flash creature whose enters trigger answers a spell or ability ("counter target spell") wastes it cast on its
        // own turn with the stack empty: it waits for something to answer, or the end of the opponent's turn.
        var holdAnswers = state.StackIsEmpty && state.Priority == state.ActivePlayer && !Heuristics.Restraint.SorcerySpeedOnly(state, state.Priority);
        var ownOnStack = !state.StackIsEmpty && state.Priority == state.ActivePlayer && state.Stack.All(x => x.Controller == state.Priority);
        var discarding = state.Step == Step.End && state.StackIsEmpty && state.Priority == state.ActivePlayer && state.Player(state.Priority).Hand.Count > 7
            && options.Any(x => x is CastSpell cast && state.Object(cast.Card)?.Zone == Zone.Hand);
        var lethalCombatPump = state.Step == Step.DeclareBlockers && state.StackIsEmpty && state.Priority == state.ActivePlayer && HasLethalCombatPump(state, state.Priority, options);
        // A pump spell that makes this turn's attack lethal, before combat: not held as a trick, and passing isn't a candidate.
        var lethalMainPump = LethalMainPump(state, state.Priority, options);
        // Nor is what takes the one blocker away that stands between its attack and the win: held for combat, Live or Die wasn't among its choices, and the
        // mana for it turned a creature face up (the opponent at 5, tapped out, with Piggy Bank before a 2/2 and a 3/2 flier).
        var opening = _options.Opening && state.Step == Step.Main1 && state.StackIsEmpty && state.Priority == state.ActivePlayer && options.Any(x => x is CastSpell) && CombatPlans.Openers(state, state.Priority) is { Count: > 0 } openers
            ? Enumerable.Range(0, options.Count).Where(i => options[i] is CastSpell && Heuristics.Restraint.Opens(state, state.Priority, options[i], openers)).ToHashSet() : [];
        // Short of lands with none in hand, what finds one (Expedition Map, cast and then cracked) comes first; its worth too
        // shows only past the horizon.
        var landFinders = LandFinders(state, state.Priority, options);
        // A loyalty ability that adds loyalty is all but always worth its once a turn, and a planeswalker's loyalty is worth
        // little in rollouts: with one to use, passing isn't a candidate (Search cast Karn, the Great Creator and never used it).
        var plusLoyalty = state.StackIsEmpty && state.Priority == state.ActivePlayer && state.IsMainPhase
            && options.Any(x => x is ActivateAbility plus && state.Object(plus.Source) is { } walker && walker.Controller == state.Priority
                && Characteristics.AbilitiesOf(state, walker).ElementAtOrDefault(plus.Index) is MTGRulesIR.Model.LoyaltyAbility { Change: MTGRulesIR.Model.Fixed { Value: > 0 } }
                && !Heuristics.Restraint.Pointless(state, state.Priority, plus));
        // A castable haste creature (Reality Smasher) in Main1 with no instants or flash spells in hand to hold mana for
        // shouldn't pass Main1 only to cast the creature in Main2 and forfeit its hasty attack.
        // Responding to one's own permanent spell on the stack (Lightning Bolt in response to Young Pyromancer) forfeits
        // cast triggers and prowess for nothing; let the permanent resolve first unless copying it.
        var ownPermanentOnStack = state.Stack.Count > 0 && state.Stack[^1] is { Kind: StackKind.Spell, Spell: { } ownSpell } top
            && top.Controller == state.Priority && state.Object(ownSpell)?.Card.IsPermanentCard == true;
        var hasteInMain1 = state.Step == Step.Main1 && state.StackIsEmpty && state.Priority == state.ActivePlayer
            && !state.Player(state.Priority).Hand.Select(state.Object).Any(c => c is not null && (c.Card.IsInstant || c.Card.Keywords.Contains("Flash")))
            && options.Any(x => x is CastSpell cast && CastFace(state, cast) is { IsCreature: true } hasty && hasty.Keywords.Contains("Haste")
                && !Heuristics.Restraint.DuplicateLegend(state, state.Priority, cast) && !Heuristics.Restraint.ReturnsOnlyItself(state, state.Priority, cast));
        for (var i = 0; i < options.Count; i++)
        {
            // Mana abilities on their own only float mana that empties: costs tap for mana as they're paid. Not those payment
            // doesn't use (sacrifice this, {1}: add, mana by a count), whose mana is had only by activating them.
            if (_options.Prune && options[i] is ActivateAbility ability && PaidAutomatically(state, ability))
                continue;
            // A person's seat may tap lands by hand (Game.TapsForManaByHand); a bot playing it on, in an audit, would tap and untap them for ever.
            // And what can be paid any time before a step is paid when it's due (PaysBeforehand), what lets one search as the search comes.
            // And a companion is fetched when there's nothing better to do (Companions).
            if (options[i] is TapForMana or UndoManaTap or PayBeforehand or TakeCompanion or IgnoreSearchTax)
                continue;
            if ((landToPlay || lethalCombatPump || hasteInMain1 || lethalMainPump.Count > 0 || plusLoyalty) && options[i] is PassPriority)
                continue;
            if (landFinders.Count > 0 && !landFinders.Contains(i))
                continue;
            // With a land to play, nothing that has it discard first: the land goes down, then the cards are looted (Search
            // used Dack Fayden's +1 and discarded both its lands with no land played that turn).
            if (landToPlay && DiscardsOwnCards(state, options[i]))
                continue;
            if (ownPermanentOnStack && options[i] is CastSpell resp && CastFace(state, resp) is { } respCard
                && !respCard.Abilities.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).Any(n => n is MTGRulesIR.Model.CopySpell))
                continue;
            if (options[i] is ActivateAbility pointless && Heuristics.Restraint.Pointless(state, state.Priority, pointless))
                continue;
            if (Heuristics.Restraint.DecksItself(state, state.Priority, options[i]) || Heuristics.Restraint.DuplicateLegend(state, state.Priority, options[i])
                || Heuristics.Restraint.FogForNothing(state, state.Priority, options[i]) || Heuristics.FightersOnly.ForNothing(state, state.Priority, options[i]) || Heuristics.Thefts.NoAnswer(state, state.Priority, options[i]) || Heuristics.Restraint.HelpsOnlyThem(state, state.Priority, options[i]) || Heuristics.Restraint.CountersNothing(state, state.Priority, options[i])
                || Heuristics.Restraint.CounteredOnCast(state, state.Priority, options[i]))
                continue;
            if (Heuristics.Restraint.RitualForNothing(state, state.Priority, options[i]) || Heuristics.Restraint.SacrificesForLife(state, state.Priority, options[i])
                || Heuristics.Restraint.FindsNothing(state, state.Priority, options[i]) || Heuristics.Restraint.ExpiresUnused(state, state.Priority, options[i])
                || Heuristics.Restraint.ReturnsOnlyItself(state, state.Priority, options[i]) || Heuristics.Restraint.SpellWasted(state, state.Priority, options[i])
                || Heuristics.Restraint.SpendsLifeSaver(state, state.Priority, options[i]) || Heuristics.Restraint.SpendsCombatAnswer(state, state.Priority, options[i]))
                continue;
            if (_options.SaveTricks && !lethalMainPump.Contains(i) && Heuristics.Restraint.SpendsTrick(state, state.Priority, options[i], _options.Careful))
                continue;
            // A card it would discard at cleanup is better cast: at its own end step with more cards than it may keep, passing isn't a candidate when a spell is.
            if (discarding && options[i] is PassPriority)
                continue;
            if (holdLand && options[i] is PlayLand)
                continue;
            if (_options.Cycled && !discarding && LandForNothing(state, state.Priority, options[i]))
                continue;
            if (holdTricks && i != _preferred && IsTrick(state, options[i]) && !lethalMainPump.Contains(i))
                continue;
            // (HeldAuras: an aura with flash that helps its creature is a trick as well, while an attack is still to come.)
            if (_options.HeldAuras && holdTricks && state.StackIsEmpty && state.Priority == state.ActivePlayer && state.Step < Step.DeclareAttackers && !lethalMainPump.Contains(i)
                && options[i] is CastSpell { Card: var enchanting } && state.Object(enchanting) is { Card: { IsAura: true } flashing } enchantment && flashing.Keywords.Contains("Flash")
                && Heuristics.TargetIntent.AuraPurpose(state, enchantment, state.Priority).Intent == Heuristics.Intent.Help && AttackPlans(state, state.Priority).Any(x => x.Count > 0))
                continue;
            // (Not a ritual: its mana is for the sorcery-speed spells only the main phase allows. Search held Dark Ritual with one
            // Swamp and Animate Dead in hand for six turns; RitualForNothing above still holds one with nothing to pay for.)
            // (Nor a pump that wins now, for which passing was dropped: with neither left there was nothing to choose from, and the
            // search divided by zero.)
            if (holdInstants && !lethalMainPump.Contains(i) && !opening.Contains(i) && options[i] is CastSpell { } instant && CastFace(state, instant) is { IsInstant: true } held && !Heuristics.Restraint.ManaFilter(held)
                && !Heuristics.Restraint.KillsOnlyNow(state, state.Priority, instant))
                continue;
            // A shield with nothing threatening its creatures is cast for nothing (Reverent Mantra in a main phase, a card exiled to pay for it).
            if (options[i] is CastSpell { } shield && state.Object(shield.Card) is { } shielding && Heuristics.Restraint.Shields(shielding.Card) && !Heuristics.Restraint.UnderThreat(state, state.Priority))
                continue;
            if (holdAnswers && options[i] is CastSpell { } answer && state.Object(answer.Card) is { } answering && CardRoles.AnswersTheStack(answering.Card))
                continue;
            // A counterspell with another mode ("or manifest dread", Twist Reality): on its own turn with nothing to answer it's kept
            // for the opponent's, whose end step still has the other mode.
            if (_options.Careful && (holdAnswers || _options.Timely && ownOnStack) && !discarding && options[i] is CastSpell charm && CastFace(state, charm) is { IsInstant: true } charming && CardRoles.Of(charming) == Role.Counter)
                continue;
            // Equipment goes from one creature to another once a turn, and not after combat (Glimmerlight, moved seven times in a
            // turn for the mana of the Murder in hand).
            if (_options.EquipOnce && Heuristics.Restraint.MovesEquipment(state, state.Priority, options[i])
                && (state.Step == Step.Main2 || _moved.Turn == state.Turn && _moved.Equipment.Contains(((ActivateAbility)options[i]).Source)))
                continue;
            if (seen.Add(Key(state, options[i])))
                distinct.Add(i);
        }
        if (_options.WiseLands)
            BestLandOnly(state, options, distinct);
        if (distinct.Count <= _options.MaxCandidates)
            return distinct;
        return distinct
            .OrderBy(i => options[i] switch { PassPriority => 0, PlayLand => 1, _ => 2 })
            .ThenByDescending(i => Cost(state, options[i]))
            .Take(_options.MaxCandidates)
            .OrderBy(i => i)
            .ToList();
    }

    /// <summary>
    /// On its own main phase with the stack empty, fewer than five lands and none in hand or a land drop to make, the options
    /// that find a land: a spell or ability that searches the library for one, or a permanent cast whose ability does. A
    /// bot stuck on two Urza lands held Expedition Map for four turns, its plays all scored alike, and cast Relic of
    /// Progenitus and Chromatic Sphere instead.
    /// </summary>
    public static List<int> LandFinders(GameState state, PlayerId me, ImmutableList<LegalAction> options)
    {
        var found = new List<int>();
        var you = state.Player(me);
        if (state.ActivePlayer != me || !state.IsMainPhase || !state.StackIsEmpty || you.Hand.Select(state.Object).Any(x => x?.Card.IsLand == true)
            || state.Battlefield.Count(x => x.Controller == me && Characteristics.Of(state, x).Types.Contains("Land")) >= 5)
            return found;
        static bool FindsLand(IEnumerable<MTGRulesIR.Model.IrNode> nodes) => nodes.OfType<MTGRulesIR.Model.SearchLibrary>().Any(s => s.Wanted.OfType<MTGRulesIR.Model.ObjectSelector>()
            .Any(w => w.Filter is { } f && ((f.Kinds ?? []).Any(k => k.Value == "Land") || (f.Qualifiers ?? []).Any(q => !q.Negated && (q.Quality == "Land" || q.Vocabulary == "LandType")))));
        for (var i = 0; i < options.Count; i++)
        {
            var nodes = options[i] switch
            {
                CastSpell cast when CastFace(state, cast) is { } face => face.Abilities.Where(a => a is MTGRulesIR.Model.SpellAbility or MTGRulesIR.Model.ActivatedAbility).SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes),
                ActivateAbility activate when state.Object(activate.Source) is { } source && Characteristics.AbilitiesOf(state, source).ElementAtOrDefault(activate.Index) is { } ability
                    => MTGRulesIR.Lowering.NodeWalker.Nodes(ability),
                _ => [],
            };
            if (FindsLand(nodes) && !Heuristics.Restraint.FindsNothing(state, me, options[i]))
                found.Add(i);
        }
        return found;
    }

    /// <summary>
    /// Before combat on its own turn, the pump spells (by option index) that make the attack lethal: the creatures no
    /// untapped opposing creature can block (a flier with no flier or reach against it), plus the spell's +N on one of
    /// them, once for each permanent of its own that copies a spell cast, and its cast triggers ("whenever you cast a
    /// noncreature spell, this creature gets +2/+0", prowess); a creature that couldn't attack counts if the spell gives it
    /// haste. Search held Wild Ride as a trick and passed, with Slickshot Show-Off and Leyline of Resonance making it lethal.
    /// </summary>
    public static List<int> LethalMainPump(GameState state, PlayerId me, ImmutableList<LegalAction> options)
    {
        var found = new List<int>();
        if (state.ActivePlayer != me || state.Step != Step.Main1 || !state.StackIsEmpty || !state.OpponentsOf(me).Any())
            return found;
        var opponent = state.OpponentsOf(me).First();
        var life = state.Player(opponent).Life;
        var mine = state.Battlefield.Where(x => x.Controller == me && !x.PhasedOut && Characteristics.Of(state, x).IsCreature).Select(x => (Obj: x, Traits: Characteristics.Of(state, x)))
            .Where(x => CombatPlans.Evades(state, x.Obj, x.Traits)).ToList();
        var through = mine.Where(x => CombatPlans.CanAttack(state, x.Obj, x.Traits)).Sum(x => Math.Max(0, x.Traits.Power));
        var copies = state.Battlefield.Count(x => x.Controller == me && Characteristics.AbilitiesOf(state, x).OfType<MTGRulesIR.Model.TriggeredAbility>()
            .Any(t => t.Trigger is MTGRulesIR.Model.SpellCastEvent && MTGRulesIR.Lowering.NodeWalker.Nodes(t.Effect).OfType<MTGRulesIR.Model.CopySpell>().Any()));
        int CastBonus(Characteristics traits) => traits.Keywords.Count(k => k == "Prowess")
            + traits.Abilities.OfType<MTGRulesIR.Model.TriggeredAbility>().Where(t => t.Trigger is MTGRulesIR.Model.SpellCastEvent { Caster: MTGRulesIR.Model.PlayerSelector { Kind: MTGRulesIR.Model.PlayerKind.You } })
                .Sum(t => t.Effect is MTGRulesIR.Model.Pump { Objects: MTGRulesIR.Model.Self, Power: MTGRulesIR.Model.Fixed { Value: var q } } ? q : 0);
        for (var i = 0; i < options.Count; i++)
        {
            if (options[i] is not CastSpell cast || CastFace(state, cast) is not { IsCreature: false } face)
                continue;
            var pumps = face.Abilities.OfType<MTGRulesIR.Model.SpellAbility>().SelectMany(a => MTGRulesIR.Lowering.NodeWalker.Nodes(a.Effect)).OfType<MTGRulesIR.Model.Pump>()
                .Where(x => x.Objects is MTGRulesIR.Model.ObjectSelector { Quantifier: MTGRulesIR.Model.Quantifier.Target } && !x.Remove).ToList();
            var power = pumps.Sum(x => x.Power is MTGRulesIR.Model.Fixed { Value: > 0 and var n } ? n : 0);
            if (power == 0)
                continue;
            var haste = pumps.Any(x => x.Keywords?.Any(k => k.Keyword == "Haste") == true);
            foreach (var (obj, traits) in mine)
            {
                if (obj.Tapped || !CombatPlans.CanAttack(state, obj, traits, later: true))
                    continue;
                var able = CombatPlans.CanAttack(state, obj, traits);
                if (!able && !haste)
                    continue;
                // (Other evasive attackers with cast triggers grow too.)
                var others = mine.Where(x => x.Obj != obj && CombatPlans.CanAttack(state, x.Obj, x.Traits)).Sum(x => CastBonus(x.Traits));
                var total = through + (able ? 0 : Math.Max(0, traits.Power)) + power * (1 + copies) + CastBonus(traits) + others;
                if (total >= life)
                {
                    found.Add(i);
                    break;
                }
            }
        }
        return found;
    }

    /// <summary>Whether an unblocked attacker can activate a pump ability (Atog) to make combat damage lethal right now.</summary>
    static bool HasLethalCombatPump(GameState state, PlayerId me, ImmutableList<LegalAction> options)
    {
        var opponent = state.OpponentsOf(me).FirstOrDefault();
        var life = state.Player(opponent).Life;
        var unblocked = state.Battlefield.Where(x => x.Controller == me && x.Attacking && !state.Battlefield.Any(b => b.Blocks(x.Id))).ToList();
        var damage = unblocked.Sum(x => Math.Max(0, Characteristics.Of(state, x).Power));
        if (damage >= life)
            return false;
        foreach (var action in options.OfType<ActivateAbility>())
        {
            if (state.Object(action.Source) is not { } source || !unblocked.Contains(source))
                continue;
            var abilities = Characteristics.AbilitiesOf(state, source);
            if (action.Index < 0 || action.Index >= abilities.Count || abilities[action.Index] is not MTGRulesIR.Model.ActivatedAbility { Effect: MTGRulesIR.Model.Pump { Objects: MTGRulesIR.Model.Self, Remove: false, Power: MTGRulesIR.Model.Fixed { Value: > 0 and var boost } } })
                continue;
            if (damage + boost >= life)
                return true;
        }
        return false;
    }

    /// <summary>Whether the action has its player discard (a looting spell, Dack Fayden's "draw two cards, then discard two").</summary>
    static bool DiscardsOwnCards(GameState state, LegalAction action)
    {
        IEnumerable<MTGRulesIR.Model.IrNode> nodes = action switch
        {
            CastSpell cast when CastFace(state, cast) is { } card => card.Abilities.OfType<MTGRulesIR.Model.SpellAbility>().SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes),
            ActivateAbility activate when state.Object(activate.Source) is { } source && Characteristics.AbilitiesOf(state, source).ElementAtOrDefault(activate.Index) is { } ability
                => MTGRulesIR.Lowering.NodeWalker.Nodes(ability),
            _ => [],
        };
        // ("Target player draws two cards, then discards two cards": the bot's own looting as much as "you".)
        return nodes.OfType<MTGRulesIR.Model.Discard>().Any(d => d.Player is MTGRulesIR.Model.PlayerSelector { Kind: MTGRulesIR.Model.PlayerKind.You or MTGRulesIR.Model.PlayerKind.TargetPlayer or MTGRulesIR.Model.PlayerKind.ThatPlayer });
    }

    static CardDefinition CastFace(GameState state, CastSpell cast) =>
        state.Object(cast.Card) is not { } obj ? null
        : Game.CastsBack(cast.Alternative) && obj.Card.Back is not null ? obj.Card.Back : obj.Card;

    /// <summary>Whether the action is a combat trick: a spell or an activated ability whose role is <see cref="Role.Trick"/>.</summary>
    static bool IsTrick(GameState state, LegalAction action) =>
        action switch
        {
            CastSpell cast => CastFace(state, cast) is { } face && CardRoles.Of(face) == Role.Trick,
            // Loyalty abilities (Nissa, Who Shakes the World's +1) and sorcery-speed abilities can only be activated in a
            // main phase, never as combat tricks.
            ActivateAbility a => state.Object(a.Source) is { } source && Characteristics.AbilitiesOf(state, source) is var abilities
                && a.Index >= 0 && a.Index < abilities.Count
                && abilities[a.Index] is not MTGRulesIR.Model.LoyaltyAbility
                && !(a.Index + 1 < abilities.Count && abilities[a.Index + 1] is MTGRulesIR.Model.ActivationLimits { Timings: var timings }
                    && timings.Any(t => t.Kind == nameof(MTGRulesIR.Model.TimingKind.SorcerySpeed)))
                && CardRoles.OfAbility(abilities[a.Index]) == Role.Trick,
            _ => false,
        };

    // Any tap-only mana ability ManaPayment.Sources already taps automatically (including Urza's Mine/Power Plant/Tower,
    // Gaea's Cradle, Pristine Talisman): activating it alone only floats mana that empties.
    internal static bool PaidAutomatically(GameState state, ActivateAbility action) =>
        state.Object(action.Source) is { } source && Characteristics.AbilitiesOf(state, source).ElementAtOrDefault(action.Index) is MTGRulesIR.Model.ActivatedAbility ability
        && (ManaPayment.PaysAutomatically(ability)
            || ability.Costs.All(c => c is MTGRulesIR.Model.TapSelf) && Game.IsManaEffect(ability.Effect) && ManaPayment.Sources(state, source.Controller).Any(s => s.Id == source.Id));

    /// <summary>What a target is, the same for two permanents alike in everything that shows; one face down, with something attached to it or in a fight is like no other.</summary>
    /// <param name="fighting">An attacker no one blocks yet can be like another that attacks the same.</param>
    public static string Alike(GameState state, TargetRef target, bool fighting = false)
    {
        if (target.Object is not { } id || state.Object(id) is not { Zone: Zone.Battlefield, FaceDown: false, Blocking: null, AttachedTo: null, Counters: null or { Count: 0 }, Choices: null or { Count: 0 } } x
            || x.Attacking && !fighting || x.PairedWith is not null || state.Battlefield.Any(a => a.AttachedTo == id) || state.ControlEffectList.Any(c => c.Object == id))
            return target.ToString();
        var traits = Characteristics.Of(state, x);
        return $"{x.Card.Name} {x.Attacking} {x.AttackTarget} {x.Transformed} {x.Controller.Value} {x.Owner.Value} {x.Tapped} {x.Damage} {x.EnteredThisTurn && x.Controller == state.ActivePlayer} {traits.Power}/{traits.Toughness} {string.Join(",", traits.Keywords.OrderBy(k => k, StringComparer.Ordinal))} {traits.Cant("Attack")} {traits.Cant("Block")} {traits.LostAbilities}";
    }

    internal static string Key(GameState state, LegalAction action) =>
        action switch
        {
            PassPriority => "pass",
            PlayLand land => $"land {state.Object(land.Card)?.Card.Name} {land.Back}",
            CastSpell cast => $"cast {state.Object(cast.Card)?.Card.Name} {cast.MaxX} {cast.Free} {cast.Alternative}",
            ActivateAbility ability => $"activate {state.Object(ability.Source)?.Card.Name} {ability.Index}",
            _ => action.ToString(),
        };

    internal static int Cost(GameState state, LegalAction action) =>
        action switch
        {
            CastSpell cast => state.Object(cast.Card)?.Card.ManaCost.ManaValue ?? 0,
            ActivateAbility ability => state.Object(ability.Source)?.Card.ManaCost.ManaValue ?? 0,
            _ => 0,
        };
}
