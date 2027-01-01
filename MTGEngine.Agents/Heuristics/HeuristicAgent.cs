using MTGEngine.Agents.Evaluation;
using MTGEngine.Agents.Search;
using MTGEngine.Core;
using MTGRulesIR.Model;

namespace MTGEngine.Agents.Heuristics;

/// <summary>
/// Plays by rules of thumb, fast enough to play both sides of a search's rollouts, and a better fallback than
/// <see cref="RandomAgent"/> for the decisions a search doesn't make:
/// <list type="bullet">
/// <item>On its own main phase it plays a land, then casts the costliest spell it can; at other times it casts an
/// instant now and then. It activates abilities other than mana abilities now and then, a few times a turn at most.</item>
/// <item>Targets go where the effect wants them (<see cref="TargetIntent"/>): harm at the opponents' most valuable things
/// (damage at a creature it kills, or at a player it kills), help at its own. When the effect is unknown, the opponents'
/// things for "choose a target" and its own otherwise, as the random agent does.</item>
/// <item>It makes a creature land a creature to attack when nothing can block it and kill it, or to block an attacker it survives or kills.</item>
/// <item>It says yes to every yes-or-no question (kicker, "you may", paying for an unless); that's usually right.</item>
/// <item>It mulligans a hand with too few or too many lands (<see cref="Mulligans"/>).</item>
/// <item>It discards and sacrifices its least valuable cards; it attacks and blocks sensibly
/// (<see cref="CombatPlans.SensibleAttack"/>, <see cref="CombatPlans.Sensible"/>), with an occasional extra attacker.</item>
/// </list>
/// Seeded and a little random, so rollouts from the same position differ.
/// </summary>
public sealed class HeuristicAgent(int seed, double instantChance = 0.25, double abilityChance = 0.08, double extraAttackerChance = 0.1, bool castByRole = true, double yesChance = 1, bool chooseLands = true, bool abilitiesByRole = true, bool mulligan = true, bool fetchLands = true, bool animateLands = true, bool ramp = true, bool skipEmptyReanimation = true, double removalWorth = 0, bool combatTricks = false, bool nameCards = true, bool discardOutlets = true, bool scalingLands = true, bool mulliganColors = false, bool curve = false, bool restrain = false, bool saveTricks = true, bool doors = true, bool wiseDiscards = true, bool pairs = false, bool trades = false, bool cardWards = true, bool picks = true, bool wiseLands = true, bool wiseCosts = true, bool spared = true, bool equips = false, bool modes = true, bool flow = false, bool opens = false, bool ambush = false, bool kills = false, bool borrows = true) : IDecisionMaker
{
    readonly Random _rng = new(seed);
    readonly Dictionary<(int Turn, ObjectId Source, int Index), int> _activated = [];
    const int RepeatsPerTurn = 4;

    static int PayingWith(GameState state, ChooseAction paying)
    {
        bool Sacrifices(LegalAction x) => x is ActivateAbility a && state.Object(a.Source) is { } source
            && Characteristics.AbilitiesOf(state, source).ElementAtOrDefault(a.Index) is ActivatedAbility { Costs: var costs }
            && costs.Any(c => c is ActionCost { Action: Sacrifice } or PayLife);
        var mana = Enumerable.Range(0, paying.Options.Count).Where(i => paying.Options[i] is ActivateAbility).OrderBy(i => Sacrifices(paying.Options[i]) ? 1 : 0).ToList();
        return mana.Count > 0 ? mana[0] : paying.Options.FindIndex(x => x is PassPriority);
    }

    public DecisionResponse Decide(GameState state, Decision decision) =>
        decision switch
        {
            // A payment's mana window (Game.ManaAbilitiesToPay), opened only where automatic payment falls short of a cost already
            // agreed to: a mana ability activated, the ones sacrificing nothing first (Search passed with Heritage Druid's "tap three
            // untapped Elves" offered for Summoner's Pact's {2}{G}{G}, and lost the game). The window closes once the cost can be paid.
            ChooseAction { Paying: not null } paying => DecisionResponse.Choose(PayingWith(state, paying)),
            ChooseAction toll when PaysBeforehand.Due(state, toll) is { } due => DecisionResponse.Choose(due),
            ChooseAction action => Companions.RatherThanPass(state, action, restrain ? Restrained(state, action) : Act(state, action)),
            ChooseTargets { Prompt: Game.CompanionPrompt } companion => DecisionResponse.Of(Companions.Reveal(state, companion)),
            ChooseTargets { Suggested: { } suggested } => DecisionResponse.Of(suggested),
            ChooseTargets { Prompt: Game.BottomPrompt } bottom => DecisionResponse.Of(Mulligans.Bottom(state, bottom)),
            ChooseTargets piles when piles.Prompt.StartsWith(Interpreter.FirstPilePrompt, StringComparison.Ordinal) => DecisionResponse.Of(FirstPile(state, piles)),
            ChooseTargets { Prompt: "Scry: cards to put on the bottom" or "Surveil: cards to put into your graveyard" } scry when scry.Candidates.All(x => x.Object is { } id && state.Object(id)?.Owner == scry.Player)
                => DecisionResponse.Of(LibraryTop.Away(state, scry)),
            // "Untap up to two lands" (Snap untapped an untapped Island, and one land it was paid with stayed tapped): its own tapped
            // permanents; "tap": the opponent's untapped ones.
            ChooseTargets { Slot: null } untap when untap.Prompt.EndsWith(" to untap", StringComparison.Ordinal) || untap.Prompt.EndsWith(" to tap", StringComparison.Ordinal)
                => DecisionResponse.Of(TapChoice(state, untap)),
            ChooseTargets { Prompt: KeywordActions.ProliferatePrompt } proliferate => DecisionResponse.Of(KeywordActions.ProliferateDefault(state, proliferate.Player, proliferate.Candidates)),
            ChooseTargets targets => DecisionResponse.Of(Targets(state, targets)),
            ChooseAttackers attackers => kills && CombatPlans.WinningAttack(state, attackers.Player, attackers.Candidates) is { } winning ? DecisionResponse.Of(winning) : AtPlaneswalkers(state, attackers, Attack(state, attackers).ToList()),
            ChooseBlockers blockers => new DecisionResponse(Blocks: Block(state, blockers)),
            YesNo keep when keep.Prompt.StartsWith(Game.KeepPrompt) => new DecisionResponse(Yes: !mulligan || Mulligans.Keep(state, keep, mulliganColors)),
            YesNo { Spoils: true } => new DecisionResponse(Yes: false),
            YesNo powder when powder.Prompt.StartsWith("Exile your hand with Serum Powder", StringComparison.Ordinal)
                && Mulligans.KeepBazaarHand(state, powder.Player) => new DecisionResponse(Yes: false),
            YesNo { Source: { } asking } when Restraint.ReflexOnlyAtOwn(state, decision.Player, asking) => new DecisionResponse(Yes: false),
            YesNo { Source: { } fed } feeding when Restraint.FeedsTappedPunisher(state, decision.Player, fed, feeding.Prompt) => new DecisionResponse(Yes: false),
            // Life it can't spare: paying 4 life for Sylvan Library's second card at 4 life loses the game.
            YesNo { LifeCost: > 0 } paying when paying.LifeCost >= state.Player(decision.Player).Life => new DecisionResponse(Yes: false),
            // Nor down to 2 or less for something optional: 2 life at 4 for Watery Grave to enter untapped (4 at 8 for Sylvan
            // Library's card is still paid).
            YesNo { LifeCost: > 0 } low when state.Player(decision.Player).Life - low.LifeCost <= 2 => new DecisionResponse(Yes: false),
            // A shock land's 2 life for entering untapped, with nothing to spend the mana on (Search paid it at 6 and cast nothing).
            YesNo { LifeCost: > 0 } untapped when untapped.Prompt.Contains("enters tapped", StringComparison.OrdinalIgnoreCase) => new DecisionResponse(Yes: Restraint.UntappedLandHelps(state, decision.Player)),
            // A sacrifice to copy the resolving spell when the copy would have nothing to aim at (Chain of Vapor with no
            // nonland permanent left).
            YesNo when Restraint.CopyFindsNothing(state, decision.Player) => new DecisionResponse(Yes: false),
            // "You may shuffle" after looking at the top cards and putting them back (Ponder): not with a card it wants on top
            // (Search shuffled away Emrakul and Griselbrand with Sneak Attack out).
            YesNo back when wiseCosts && GivingUp.ShuffleBack(state, back) is { } shuffled => new DecisionResponse(Yes: shuffled),
            YesNo rummage when wiseCosts && GivingUp.Rummage(state, rummage, x => Keeping(state, rummage.Player, x)) is { } discards => new DecisionResponse(Yes: discards),
            YesNo shuffle when shuffle.Prompt.Contains("you may shuffle", StringComparison.OrdinalIgnoreCase) && state.Player(decision.Player).Library is { Count: > 0 } library
                => new DecisionResponse(Yes: DrawValue(state, decision.Player, state.Object(library[0]).Card) < 1),
            YesNo toll when wiseCosts && toll.Prompt.StartsWith("Pay ", StringComparison.OrdinalIgnoreCase)
                && GivingUp.Toll(state, toll.Player, x => Keeping(state, toll.Player, x), x => Lost(state, toll.Player, x)) is { } asked => new DecisionResponse(Yes: asked.Pay),
            // Torment of Scarabs: at comfortable life with no redundant land to discard, take 3 life rather than sacrifice a creature.
            YesNo pay when pay.Prompt.StartsWith("Pay ", StringComparison.OrdinalIgnoreCase) && PreferLifeOverTorment(state, decision.Player) => new DecisionResponse(Yes: false),
            YesNo => new DecisionResponse(Yes: yesChance >= 1 || _rng.NextDouble() < yesChance),
            ChooseOne name when nameCards && (name.Prompt.EndsWith("card name") || name.AnyName is not null) && name.Options.Count > 0 => DecisionResponse.Choose(NameCard(state, name)),
            ChooseOne color when color.Prompt == Choices.Prompt("Color") => DecisionResponse.Choose(ShieldColor(state, color) ?? DeckColor(state, color)),
            ChooseOne guard when guard.Prompt == "Choose what to have protection from" => DecisionResponse.Choose(GuardAgainst(state, guard)),
            // "Tap or untap target creature" (Bounding Krasis): the opponent's is tapped, its own untapped; not an opponent's
            // untapped creature untapped, which does nothing.
            // "Choose odd or even. Exile each creature with mana value of the chosen quality" (Extinction Event chose even by
            // default, exiling its own Polukranos and Scavenging Ooze to remove three 1/1s): the parity costing the opponent most.
            ChooseOne { Prompt: "Cast which face without paying its mana cost?" } faces when FreeFace(state, faces) is { } face => DecisionResponse.Choose(face),
            ChooseOne { Options: ["Odd", "Even"] } parity when ParitySweep(state, parity.Player) is { } best => DecisionResponse.Choose(best),
            ChooseOne { Subject: { } subject, Options: ["Tap", "Untap"] } when state.Object(subject) is { } it => DecisionResponse.Choose(it.Controller == decision.Player ? 1 : 0),
            ChooseOne { Prompt: "Choose a cost to pay", Options: { Count: 2 } ways } way when wiseCosts && ways.FindIndex(x => x.StartsWith("Discard", StringComparison.OrdinalIgnoreCase)) is var discarding and >= 0
                && GivingUp.Toll(state, way.Player, x => Keeping(state, way.Player, x), x => Lost(state, way.Player, x)) is { } toll => DecisionResponse.Choose(toll.Discard ? discarding : 1 - discarding),
            ChooseOne cost when cost.Prompt == "Choose a cost to pay" && cost.Options.Count > 1 => DecisionResponse.Choose(CheapestCost(state, cost)),
            ChooseOne extra when wiseCosts && GivingUp.AdditionalCost(state, extra, x => Lost(state, extra.Player, x)) is { } chosen => DecisionResponse.Choose(chosen),
            // Its own triggered abilities that triggered together (603.3b gives the choice): the last noticed resolves
            // first, as the engine stacked them before it asked; a random order might undo a pump before a fight.
            ChooseOne order when order.Prompt == Game.TriggerOrderPrompt => DecisionResponse.Choose(TriggerOrder(order)),
            // Riot: haste only before its own combat, when it can still attack; else the +1/+1 counter (Search cast Ghor-Clan
            // Wrecker in its second main phase and took haste).
            ChooseOne riot when riot.Options is ["Enter with a +1/+1 counter", "Enter with haste"]
                => DecisionResponse.Choose(state.ActivePlayer == decision.Player && state.Step is Step.Upkeep or Step.Draw or Step.Main1 or Step.BeginCombat ? 1 : 0),
            // Cards put back on top in any order (Ponder): the one it most wants to draw first.
            ChooseOne top when top.Prompt is "Choose the card to put on top of the library" or "Choose the card to put under that one" && top.Options.Count > 0
                && LibraryTopByName(state, top.Player, top.Options) is { } cards => DecisionResponse.Choose(Enumerable.Range(0, cards.Count).MaxBy(i => DrawValue(state, top.Player, cards[i]))),
            // "Choose a creature type" (Distant Melody, a lord, Cavern of Souls): its own most common, not one at random (Zombie
            // named with ten Elves out, drawing nothing).
            ChooseOne kind when kind.Prompt == Choices.Prompt("CreatureType") && kind.Options.Count > 0 => DecisionResponse.Choose(MostOwnType(state, decision.Player, kind.Options)),
            // A counterspell cast in answer counters: with the mode left to chance Twist Reality manifested dread every other time while
            // the spell it was held for resolved, and holding it looked worth half of what it is.
            ChooseOne { Modes: { Count: > 0 } } answering when modes && Restraint.CounterMode(state, answering) is { } countering => DecisionResponse.Choose(countering),
            // A mode that does nothing isn't picked while another would do something.
            ChooseOne { Modes: { Count: > 0 } modes } moded when Enumerable.Range(0, modes.Count).Where(m => !Restraint.DeadMode(state, decision.Player, modes[m], moded.ModeSource)).ToList() is { Count: > 0 } live
                && live.Count < moded.Options.Count => DecisionResponse.Choose(live[_rng.Next(live.Count)]),
            ChooseOne one => DecisionResponse.Choose(_rng.Next(one.Options.Count)),
            ChooseNumber number => new DecisionResponse(Number: number.Suggested ?? ChooseX(state, number)),
            DivideDamage divide => new DecisionResponse(Amounts: divide.Suggested),
            _ => new DecisionResponse(),
        };

    static int TriggerOrder(ChooseOne order)
    {
        // Tangle Wire taps fewer permanents when fading resolves first.
        if (order.TriggerEffects is { } effects
            && effects.Any(x => x is ForEachOf { Effect: Tap }))
        {
            var fading = effects.FindIndex(x => x is Conditional { Then: RemoveCounters { Objects: Self, Counters.Kind: "fade" } }
                or Sequence { Steps: [RemoveCounters { Objects: Self, Counters.Kind: "fade" }, ..] });
            if (fading >= 0)
                return fading;
        }
        // One that moves its own source away resolves last (Bridge from Below's "exile this card" before its "create a 2/2
        // zombie", both needing it in the graveyard, made no Zombie).
        if (order.TriggerEffects is { } own)
        {
            static bool MovesSelf(Effect effect) => MTGRulesIR.Lowering.NodeWalker.Nodes(effect).Any(n => n is Exile { Objects: Self } or Sacrifice { Objects: Self } or ChangeZone { Objects: Self });
            // (And one that does nothing but that after one that does more: Regenerations Restored's "scry 1 … exile it. When you do,
            // take an extra turn" before vanishing's sacrifice, which leaves nothing to exile.)
            var leaves = own.Select(x => x is Exile or Sacrifice or ChangeZone && MovesSelf(x) ? 2 : MovesSelf(x) ? 1 : 0).ToList();
            if (leaves.Distinct().Count() > 1)
                return leaves.LastIndexOf(leaves.Min());
        }
        return order.Options.Count - 1;
    }

    /// <summary>
    /// With <c>restrain</c> (a bot's own decisions, not its rollouts'): <see cref="Act"/> among the actions a sensible player
    /// wouldn't hold back from, as the search's candidates are (Worthy Cause sacrificing an unthreatened creature in the
    /// draw step, a free redirect shield with nothing coming).
    /// </summary>
    DecisionResponse Restrained(GameState state, ChooseAction action)
    {
        var me = action.Player;
        var kept = Enumerable.Range(0, action.Options.Count).Where(i => action.Options[i] switch
        {
            PassPriority => true,
            ActivateAbility a when Restraint.Pointless(state, me, a) => false,
            var x => !Restraint.SacrificesForLife(state, me, x) && !Restraint.SpendsLifeSaver(state, me, x) && !Restraint.SpendsCombatAnswer(state, me, x) && !Restraint.DuplicateLegend(state, me, x) && !Restraint.FogForNothing(state, me, x) && !FightersOnly.ForNothing(state, me, x) && !Thefts.NoAnswer(state, me, x) && !Restraint.ExpiresUnused(state, me, x) && !Restraint.FindsNothing(state, me, x) && !Restraint.ReturnsOnlyItself(state, me, x) && !Restraint.RitualForNothing(state, me, x) && !Restraint.HelpsOnlyThem(state, me, x) && !Restraint.CountersNothing(state, me, x) && !Restraint.CounteredOnCast(state, me, x),
        }).ToList();
        if (kept.Count == action.Options.Count || kept.Count == 0)
            return Act(state, action);
        var response = Act(state, action with { Options = [.. kept.Select(i => action.Options[i])] });
        return response with { Index = kept[Math.Clamp(response.Index, 0, kept.Count - 1)] };
    }

    DecisionResponse Act(GameState state, ChooseAction action)
    {
        var me = action.Player;
        var options = action.Options;
        var myTurn = state.ActivePlayer == me;
        var mainPhase = myTurn && state.IsMainPhase && state.StackIsEmpty;
        // A last card that's a land it has no use for stays in hand: an empty hand tells the opponent there's no trick.
        // (A second legendary land, lost to the legend rule, only when there's no other land to play.)
        if (mainPhase && options.FindIndex(x => x is PlayLand && !Restraint.DuplicateLegend(state, me, x)) is var land and >= 0 && !Restraint.HoldLastLand(state, me, beside: restrain)
            && (chooseLands ? BestLand(state, me, options) : land) is var playing && !Restraint.ReturnsOnlyItself(state, me, options[playing]))
            return DecisionResponse.Choose(playing);

        // An attack that wins as things are waits for nothing (Unable to Scream went on the player's own Glimmer, no other creature being there, and took the last damage away).
        if (kills && mainPhase && state.Step == Step.Main1 && options.FindIndex(x => x is PassPriority) is var on and >= 0 && CombatPlans.WinningAttack(state, me, Equipping.Able(state, me)) is not null)
            return DecisionResponse.Choose(on);
        // What wins now comes first: the one blocker in the way taken out of it.
        if ((opens || kills) && mainPhase && state.Step == Step.Main1 && options.Any(x => x is CastSpell or UnlockDoor or ActivateAbility) && CombatPlans.Openers(state, me, exact: kills) is { Count: > 0 } openers
            && options.FindIndex(x => x is CastSpell or UnlockDoor or ActivateAbility && Restraint.Opens(state, me, x, openers, loyalty: kills)) is var opener and >= 0)
            return options[opener] is ActivateAbility ? Activate(state, options, opener) : DecisionResponse.Choose(opener);
        if (kills && mainPhase && state.Step == Step.Main1 && options.FindIndex(x => CombatPlans.EquipsToWin(state, me, x)) is var armed and >= 0)
            return Activate(state, options, armed);
        if (discardOutlets && mainPhase && DiscardOutlet(state, me, options) is { } outlet)
            return Activate(state, options, outlet);
        if (castByRole && Spell(state, me, options, myTurn, mainPhase) is { } spell)
            return DecisionResponse.Choose(FreeWay(options, spell));
        if (ramp && mainPhase && Ramp(state, me, options) is { } mana)
            return Activate(state, options, mana);
        // Nothing to cast: a locked door of a room, the costliest first, where opening it does something.
        if (doors && mainPhase && Enumerable.Range(0, options.Count).Where(i => options[i] is UnlockDoor && !Restraint.ArrivesIdle(state, me, options[i]))
                .OrderByDescending(i => options[i] is UnlockDoor door && state.Object(door.Room) is { } room ? Game.LockedDoors(room).Where(x => x.Back == door.Back).Sum(x => x.Face.ManaCost.ManaValue) : 0).ToList() is [var opening, ..])
            return DecisionResponse.Choose(opening);
        if (equips && mainPhase && Equipping.Best(state, me, options, x => _activated.ContainsKey((state.Turn, x.Source, x.Index))) is { } equip)
            return Activate(state, options, equip);
        // Instant card drawing waits for the opponent's end step, but a look ahead that ends with its own turn never gets there: held, the
        // card was never cast and its mana went unused, so drawing at once looked better than holding it for a spell to counter.
        if (flow && myTurn && state.Step == Step.Main2 && state.StackIsEmpty && options.FindIndex(x => x is CastSpell && CardOf(state, x) is { IsInstant: true } drawing && CardRoles.Of(drawing) == Role.CardFlow) is var draws and >= 0)
            return DecisionResponse.Choose(FreeWay(options, draws));
        if (!castByRole)
        {
            // The first version: the costliest spell on its own main phase, any castable spell now and then otherwise.
            var any = Enumerable.Range(0, options.Count).Where(i => options[i] is CastSpell).ToList();
            if (any.Count > 0 && (mainPhase || _rng.NextDouble() < instantChance))
                return DecisionResponse.Choose(FreeWay(options, any.OrderByDescending(i => Cost(state, options[i])).ThenBy(_ => _rng.Next()).First()));
        }

        var abilities = Enumerable.Range(0, options.Count)
            .Where(i => options[i] is TurnFaceUp || options[i] is ActivateAbility a && !IsManaAbility(state, a) && _activated.GetValueOrDefault((state.Turn, a.Source, a.Index)) < RepeatsPerTurn && !Wasted(state, me, a) && !(equips && Restraint.MovesEquipment(state, me, a)))
            .ToList();
        // What is borrowed for the turn goes back, and a player who can give it up for something does, after its attack and not before. Left to chance and to the abilities' roles, whether the rollouts'
        // opponent did hung on things that have nothing to do with it: an artifact that deals 2 damage was used then only where there was a creature to hit, so that a block that lost the last one seemed to save the creature borrowed.
        if (borrows && abilities.Count > 0 && Thefts.Borrowed(state, me) is { Count: > 0 } borrowed)
        {
            if (myTurn && state.Step < Step.DeclareAttackers && CombatPlans.Lent(state, me).ToList() is { Count: > 0 } lent)
                abilities.RemoveAll(i => Thefts.Takes(state, me, options[i], [.. borrowed.Where(x => lent.Contains(x.Id))]));
            else if (state.StackIsEmpty && state.Step > Step.DeclareBlockers && abilities.FindIndex(i => Thefts.Takes(state, me, options[i], borrowed)) is var giving and >= 0)
                return Activate(state, options, abilities[giving]);
        }
        if (abilitiesByRole && abilities.Count > 0)
        {
            // Abilities with a role are used when it's time for it, like spells; the rest (Other) now and then.
            var timely = abilities.Where(i => Timely(state, me, options[i], myTurn, mainPhase)).ToList();
            abilities = timely.Count > 0 ? timely : abilities.Where(i => AbilityRole(state, options[i]) is var role && (role == Role.Other || !animateLands && role == Role.Animate)).ToList();
            if (timely.Count > 0)
                return Activate(state, options, timely[_rng.Next(timely.Count)]);
        }
        // Unclassified (Role.Other) abilities — like Memorial to Glory creating tokens — aren't fired at random during
        // upkeep or draw step before seeing the turn's draw; wait for a main phase, combat after blockers, or the
        // opponent's end step.
        if (abilities.Count > 0 && (!abilitiesByRole || mainPhase || !myTurn && state.Step == Step.End && state.StackIsEmpty || state.Step == Step.DeclareBlockers && state.StackIsEmpty && state.Battlefield.Any(x => x.Attacking))
            && _rng.NextDouble() < abilityChance)
            return Activate(state, options, abilities[_rng.Next(abilities.Count)]);
        return DecisionResponse.Pass;
    }

    /// <summary>Whether the spell is one to cast on its own main phase, by its role.</summary>
    bool CastsOnMainPhase(GameState state, PlayerId me, CardDefinition card) =>
        !(skipEmptyReanimation && NothingToReanimate(state, me, card)) && CardRoles.Of(card) switch
        {
            Role.Permanent => !card.IsInstant && (!CardRoles.AnswersTheStack(card) || Restraint.SorcerySpeedOnly(state, me)),
            Role.Removal => WorthRemoving(state, me, CardRoles.Reach(card), CardRoles.Burns(card)),
            Role.Sweeper => Behind(state, me),
            Role.Counter or Role.Trick => false,
            Role.CardFlow => !card.IsInstant,
            _ => true,
        };

    /// <summary>
    /// Whether the spell returns cards from graveyards to the battlefield without targeting them ("each player puts a
    /// creature card from their graveyard onto the battlefield") and its caster's graveyard has no card of the kind.
    /// </summary>
    static bool NothingToReanimate(GameState state, PlayerId me, CardDefinition card)
    {
        var returns = card.Abilities.OfType<SpellAbility>().SelectMany(x => MTGRulesIR.Lowering.NodeWalker.Nodes(x)).OfType<ChangeZone>()
            .Where(x => x.To?.Zone == "Battlefield" && x.Objects is ObjectSelector { Quantifier: not Quantifier.Target, Filter.Zone.Zone: "Graveyard" })
            .Select(x => ((ObjectSelector)x.Objects).Filter.Qualifiers?.Where(q => q.Vocabulary == "CardType" && !q.Negated).Select(q => q.Quality).ToList() ?? [])
            .ToList();
        if (returns.Count == 0)
            return false;
        var graveyard = state.Player(me).Graveyard.Select(state.Object).Where(x => x is not null).ToList();
        return !returns.Any(types => graveyard.Any(x => types.All(t => x.Card.Types.Contains(t))));
    }

    /// <summary>
    /// For a reanimator: an ability whose cost is discarding (Putrid Imp), to use on its own main phase while it holds a
    /// spell that returns creatures from graveyards and a creature card it can't cast soon (costing more than its lands
    /// and one more), so the creature goes to the graveyard to be returned. The discard puts the costliest card it can't
    /// cast first (<see cref="Worth"/>).
    /// </summary>
    static int? DiscardOutlet(GameState state, PlayerId me, ImmutableList<LegalAction> options)
    {
        var hand = state.Player(me).Hand.Select(state.Object).Where(x => x is not null).ToList();
        var lands = state.Battlefield.Count(x => x.Controller == me && x.Card.IsLand);
        if (!hand.Any(x => CardRoles.Reanimates(x.Card)) || !hand.Any(x => x.Card.IsCreature && x.Card.ManaCost.ManaValue > lands + 1))
            return null;
        var outlets = Enumerable.Range(0, options.Count)
            .Where(i => options[i] is ActivateAbility a && Ability(state, a) is ActivatedAbility ability && ability.Costs.Any(c => c is ActionCost { Action: Discard }))
            .ToList();
        return outlets.Count > 0 ? outlets[0] : null;
    }

    /// <summary>
    /// A mana ability that payment doesn't tap by itself (Gaea's Cradle, Priest of Titania, Lotus Petal), to activate on
    /// its own main phase when a spell in hand that isn't castable now could be with its mana too: those that only tap
    /// first, then those that sacrifice their permanent.
    /// </summary>
    int? Ramp(GameState state, PlayerId me, ImmutableList<LegalAction> options)
    {
        var ramps = Enumerable.Range(0, options.Count)
            .Select(i => (Index: i, Ability: options[i] is ActivateAbility a ? Ability(state, a) as ActivatedAbility : null))
            .Where(x => x.Ability is not null)
            .Select(x => (x.Index, Extra: ExtraMana(state, me, x.Ability), Sacrifices: x.Ability.Costs.Any(c => c is ActionCost)))
            .Where(x => x.Extra > 0)
            .ToList();
        if (ramps.Count == 0)
            return null;
        var castable = options.OfType<CastSpell>().Select(x => x.Card).ToHashSet();
        var have = ManaPayment.Sources(state, me).Sum(x => x.Amount) + state.Player(me).Pool.Total;
        var most = have + ramps.Sum(x => x.Extra);
        var wanted = state.Player(me).Hand.Where(id => !castable.Contains(id)).Select(state.Object)
            .Any(x => x is not null && !x.Card.IsLand && x.Card.ManaCost.ManaValue > have && x.Card.ManaCost.ManaValue <= most && CastsOnMainPhase(state, me, x.Card));
        return wanted ? ramps.OrderBy(x => x.Sacrifices).ThenByDescending(x => x.Extra).First().Index : null;
    }

    /// <summary>The mana a mana ability payment doesn't use would make (0 for others, and for those with costs beyond tapping or sacrificing itself): for "for each", the creatures its controller has, as a guess.</summary>
    static int ExtraMana(GameState state, PlayerId me, ActivatedAbility ability)
    {
        if (ManaPayment.PaysAutomatically(ability) || !ability.Costs.All(c => c is TapSelf or ActionCost { Action: Sacrifice { Objects: Self } }))
            return 0;
        var creatures = state.Battlefield.Count(x => x.Controller == me && Characteristics.Of(state, x).IsCreature);
        // "Add {g} for each creature you control."
        if (ability.Effect is ForEachOf { Effect: AddMana })
            return creatures;
        if ((ability.Effect is LetVariable { Effect: AddMana inner } ? inner : ability.Effect) is not AddMana add || add.Options.Count == 0)
            return 0;
        return add.Options.Max(o => o switch
        {
            ManaAmount { Count: null } mana => mana.Symbols.Count(),
            ManaAmount => creatures,
            ManaChoice => 1,
            _ => 0,
        });
    }

    DecisionResponse Activate(GameState state, ImmutableList<LegalAction> options, int pick)
    {
        {
            if (options[pick] is ActivateAbility chosen)
                _activated[(state.Turn, chosen.Source, chosen.Index)] = _activated.GetValueOrDefault((state.Turn, chosen.Source, chosen.Index)) + 1;
            return DecisionResponse.Choose(pick);
        }
    }

    /// <summary>Whether the ability has no target worth it (<see cref="Restraint.Wasted"/>): Wasteland with only basic lands across the table.</summary>
    static bool Wasted(GameState state, PlayerId me, ActivateAbility action) =>
        Ability(state, action) is ActivatedAbility ability && (Restraint.Wasted(state, me, action.Source, [ability], Restraint.SpendsItself(ability)) || Restraint.NoLandToSave(state, me, ability.Effect));

    /// <summary>
    /// Whether casting the spell now would be for nothing: no target worth it (<see cref="Restraint.Wasted"/>), or a shield
    /// (<see cref="Restraint.Shields"/>) with nothing threatening its creatures (<see cref="Restraint.UnderThreat"/>).
    /// </summary>
    static bool Pointless(GameState state, PlayerId me, ObjectId id, CardDefinition card) =>
        Restraint.Shields(card) ? !Restraint.UnderThreat(state, me) : Restraint.Wasted(state, me, id, card.Abilities.OfType<SpellAbility>());

    static Role AbilityRole(GameState state, LegalAction action) =>
        action is ActivateAbility a && Ability(state, a) is { } ability ? CardRoles.OfAbility(ability) : Role.Other;

    static IrNode Ability(GameState state, ActivateAbility action) =>
        state.Object(action.Source) is { } source && Characteristics.AbilitiesOf(state, source) is var abilities && action.Index >= 0 && action.Index < abilities.Count
            ? abilities[action.Index] : null;

    /// <summary>
    /// Whether it's time for the ability, by its role, as for a spell: a search (fetch land, tutor) at once on its own
    /// main phase; card draw (cycling) at the end of the opponent's turn; removal there, during the opponent's attack, or
    /// on its own main phase at a creature; a pump in combat once blocks are known; a counter at an opponent's spell.
    /// </summary>
    bool Timely(GameState state, PlayerId me, LegalAction action, bool myTurn, bool mainPhase)
    {
        if (action is not ActivateAbility a || Ability(state, a) is not { } ability)
            return false;
        var opponentsSpellOnTop = state.Stack.Count > 0 && state.Stack[^1] is { Kind: StackKind.Spell } top && top.Controller != me;
        var attacking = state.Step is Step.DeclareBlockers && state.Battlefield.Any(x => x.Attacking);
        var sorceryOnly = ability is LoyaltyAbility;
        // "Put a creature card from your hand onto the battlefield" (Sneak Attack, Elvish Piper) with a creature card in hand
        // that costs more than the ability: on its own main phase before combat, so a hasty one attacks (Search held Emrakul
        // and Griselbrand with Sneak Attack and red mana open, and died).
        if (CheatsInCreature(state, me, a, ability))
            return mainPhase && state.Step == Step.Main1;
        return CardRoles.OfAbility(ability) switch
        {
            Role.CardFlow when sorceryOnly || CardRoles.Searches(ability) => mainPhase,
            Role.CardFlow => !myTurn && state.Step == Step.End && state.StackIsEmpty,
            Role.Removal => state.StackIsEmpty && WorthRemoving(state, me, CardRoles.Reach(ability), CardRoles.Burns(ability)) && (mainPhase || !myTurn && (state.Step == Step.End || attacking)),
            Role.Sweeper => state.StackIsEmpty && TheyHaveCreatures(state, me) && (mainPhase || !myTurn && (state.Step == Step.End || attacking)),
            Role.Trick when sorceryOnly => mainPhase,
            Role.Trick => state.StackIsEmpty && attacking && _rng.NextDouble() < 0.5,
            Role.Counter => opponentsSpellOnTop,
            Role.Animate => animateLands && state.StackIsEmpty && AnimateNow(state, me, a, ability, myTurn),
            _ => false,
        };
    }

    /// <summary>
    /// Whether the ability puts a creature card from its hand onto the battlefield and its hand holds a creature card that
    /// costs more than the ability's mana.
    /// </summary>
    static bool CheatsInCreature(GameState state, PlayerId me, ActivateAbility action, IrNode ability)
    {
        if (ability is not ActivatedAbility { Costs: var costs } activated
            || !MTGRulesIR.Lowering.NodeWalker.Nodes(activated.Effect).OfType<ChangeZone>().Any(c => c is { To.Zone: "Battlefield", Objects: ObjectSelector { Filter: { Zone.Zone: "Hand" } filter } }
                && filter.Qualifiers?.Any(q => q is { Quality: "Creature", Negated: false }) == true))
            return false;
        var paid = costs.OfType<PayMana>().Sum(x => ManaCost.Parse(string.Concat(x.Symbols)).ManaValue);
        return state.Player(me).Hand.Select(state.Object).Any(x => x is { Card: { IsCreature: true } card } && card.ManaCost.ManaValue > paid);
    }

    /// <summary>
    /// Whether to make a creature land a creature now: at the start of its own combat when no untapped creature of the
    /// opponent's could block it and kill it (so it attacks), or in the opponent's attack, before blocks, when there's an
    /// attacker it could block and survive or kill.
    /// </summary>
    static bool AnimateNow(GameState state, PlayerId me, ActivateAbility action, IrNode ability, bool myTurn)
    {
        if (state.Object(action.Source) is not { Tapped: false } source || Characteristics.Of(state, source).IsCreature
            || CardRoles.Animation(ability) is not { } animation)
            return false;
        var power = (animation.Power as Fixed)?.Value ?? 0;
        var toughness = (animation.Toughness as Fixed)?.Value ?? 0;
        var flying = animation.Keywords?.Any(k => k.Keyword == "Flying") == true;
        if (myTurn)
            return state.Step == Step.BeginCombat && power > 0 && state.Battlefield
                .Where(x => x.Controller != me && !x.Tapped).Select(x => Characteristics.Of(state, x))
                .Where(x => x.IsCreature && !x.Cant("Block") && (!flying || x.HasKeyword("Flying") || x.HasKeyword("Reach")))
                .All(x => x.Power < toughness);
        return state.Step == Step.DeclareAttackers && toughness > 0 && state.Battlefield
            .Where(x => x.Attacking).Select(x => Characteristics.Of(state, x))
            .Any(x => (flying || !x.HasKeyword("Flying")) && !x.HasKeyword("Shadow") && !x.Cant("BeBlocked") && (x.Power < toughness || x.Toughness <= power));
    }

    /// <summary>
    /// The spell to cast now, by its role (<see cref="CardRoles"/>), or null:
    /// <list type="bullet">
    /// <item>An opponent's spell on top of the stack: a counterspell.</item>
    /// <item>Its own main phase with the stack empty: the costliest permanent or sorcery-speed spell, removal when the
    /// opponent has a creature, a sweeper only when behind on creatures; counterspells, tricks and instant card draw are
    /// held.</item>
    /// <item>The opponent's end step: instant card draw, flash permanents, instant removal.</item>
    /// <item>The opponent's attack: instant removal, at an attacker by the targeting.</item>
    /// <item>Its own combat after blockers: a trick.</item>
    /// <item>Otherwise, now and then, any instant (<c>instantChance</c>), so rollouts still try the unclassified.</item>
    /// </list>
    /// </summary>
    int? Spell(GameState state, PlayerId me, ImmutableList<LegalAction> options, bool myTurn, bool mainPhase)
    {
        var spells = Enumerable.Range(0, options.Count).Where(i => options[i] is CastSpell).Select(i => (Index: i, Card: CardOf(state, options[i])))
            .Where(x => x.Card is not null && !(skipEmptyReanimation && NothingToReanimate(state, me, x.Card)) && !Pointless(state, me, ((CastSpell)options[x.Index]).Card, x.Card)).ToList();
        if (spells.Count == 0)
            return null;
        int? Best(Func<(int Index, CardDefinition Card), bool> keep) =>
            spells.Where(keep).OrderByDescending(x => x.Card.ManaCost.ManaValue).ThenBy(_ => _rng.Next()).Select(x => (int?)x.Index).FirstOrDefault();

        // An opponent's spell or ability on top: a counterspell (or a flash creature whose entering counters it) for a
        // spell, else a shield for what it threatens (a shield is left among the spells only when something threatens).
        if (state.Stack.Count > 0 && state.Stack[^1] is { } top && top.Controller != me)
        {
            if (top.Kind == StackKind.Spell && Best(x => CardRoles.Of(x.Card) == Role.Counter || CardRoles.AnswersTheStack(x.Card)) is { } counter)
                return counter;
            if (Best(x => Restraint.Shields(x.Card)) is { } shield)
                return shield;
            if (top.Kind == StackKind.Spell)
                return null;
        }

        if (mainPhase)
        {
            // Holding a flash creature that answers a spell (Restraint.OpenFor): what's cast now leaves its mana open, when
            // something castable fits beside it.
            if (Restraint.OpenFor(state, me) is > 0 and var open && Restraint.ManaAvailable(state, me) is var mana
                && spells.Where(x => CastsOnMainPhase(state, me, x.Card) && x.Card.ManaCost.ManaValue <= mana - open).ToList() is { Count: > 0 } fitting)
                return Best(x => fitting.Contains(x));
            return curve && Curve(state, me, spells.Where(x => CastsOnMainPhase(state, me, x.Card)).ToList()) is { } fill
                ? fill : Best(x => CastsOnMainPhase(state, me, x.Card));
        }

        if (!state.StackIsEmpty)
            return _rng.NextDouble() < instantChance / 4 ? Best(x => CardRoles.Of(x.Card) is not (Role.Counter or Role.Sweeper) and var role && (role != Role.Removal || WorthRemoving(state, me, CardRoles.Reach(x.Card), CardRoles.Burns(x.Card)))) : null;

        if (!myTurn && state.Step == Step.End)
            return Best(x => CardRoles.Of(x.Card) switch
            {
                Role.CardFlow or Role.Permanent or Role.Other => true,
                Role.Removal => WorthRemoving(state, me, CardRoles.Reach(x.Card), CardRoles.Burns(x.Card)),
                // Nothing came to be countered: its other mode, before the mana is gone.
                Role.Counter => modes && CardRoles.CountersOrElse(x.Card),
                _ => false,
            });

        // With ambush, a creature to block with now that the attackers are declared; else the end step casts it, as it does without.
        if (ambush && !myTurn && state.Step == Step.DeclareAttackers
            && spells.Select(x => (x.Index, x.Card, Worth: Ambush.Worth(state, me, ((CastSpell)options[x.Index]).Card, x.Card, trades))).Where(x => x.Worth > 0)
                .OrderByDescending(x => x.Worth).ThenBy(x => x.Card.ManaCost.ManaValue).ToList() is [var lurking, ..])
            return lurking.Index;

        if (!myTurn && state.Step is Step.DeclareAttackers or Step.DeclareBlockers && state.Battlefield.Any(x => x.Attacking))
            return Best(x => CardRoles.Of(x.Card) == Role.Removal && WorthRemoving(state, me, CardRoles.Reach(x.Card), CardRoles.Burns(x.Card)))
                // With combatTricks, a blocker of its own gets a trick as an attacker would.
                ?? (combatTricks && state.Step == Step.DeclareBlockers && state.Battlefield.Any(x => x.Controller == me && x.Blocking is not null) && _rng.NextDouble() < 0.5
                    ? Best(x => CardRoles.Of(x.Card) == Role.Trick) : null);

        if (myTurn && state.Step == Step.DeclareBlockers && state.Battlefield.Any(x => x.Controller == me && x.Attacking))
            return _rng.NextDouble() < 0.5
                ? Best(x => (CardRoles.Of(x.Card) == Role.Trick || Restraint.Shields(x.Card)) && !(saveTricks && Restraint.SpendsTrick(state, me, options[x.Index]))) : null;

        return _rng.NextDouble() < instantChance / 4 ? Best(x => CardRoles.Of(x.Card) is Role.Other or Role.Permanent) : null;
    }

    /// <summary>
    /// With <c>curve</c>: of the spells to cast now, the costliest of those that together use the most of its mana (two
    /// two-drops over a three-drop with four lands), so the mana isn't left unspent. The mana is its untapped lands that
    /// make mana and its pool, at least the costliest spell's (it's castable, so mana creatures and the like make up the
    /// rest). Null when there's no choice to make: fewer than two spells, or too many to weigh.
    /// </summary>
    static int? Curve(GameState state, PlayerId me, List<(int Index, CardDefinition Card)> spells)
    {
        if (spells.Count is < 2 or > 10)
            return null;
        var costs = spells.Select(x => x.Card.ManaCost.ManaValue).ToArray();
        var mana = Math.Max(costs.Max(), state.Battlefield.Count(x => x.Controller == me && !x.Tapped && x.Card.IsLand && LandColors(x.Card).MakesMana)
            + state.Player(me).Pool.Total);
        var (best, bestTotal, bestTop) = (0, -1, -1);
        for (var set = 1; set < 1 << spells.Count; set++)
        {
            var (total, top) = (0, -1);
            for (var i = 0; i < spells.Count; i++)
                if ((set >> i & 1) != 0)
                {
                    total += costs[i];
                    if (top < 0 || costs[i] > costs[top])
                        top = i;
                }
            if (total <= mana && (total > bestTotal || total == bestTotal && costs[top] > costs[bestTop]))
                (best, bestTotal, bestTop) = (set, total, top);
        }
        return bestTop < 0 ? null : spells[bestTop].Index;
    }

    static CardDefinition CardOf(GameState state, LegalAction action) => action is CastSpell cast ? state.Object(cast.Card)?.Card : null;

    /// <summary>
    /// The spell chosen, cast without paying its mana cost when that's offered beside paying for it ("you may cast spells from
    /// your hand without paying their mana costs", "the first spell each player casts … may be cast without paying its mana
    /// cost"); not when the paid way has an X to choose.
    /// </summary>
    static int FreeWay(ImmutableList<LegalAction> options, int chosen) =>
        options[chosen] is CastSpell { Free: false, MaxX: 0 } paid && options.FindIndex(x => x is CastSpell { Free: true } free && free.Card == paid.Card) is var free and >= 0 ? free : chosen;

    /// <summary>
    /// Whether removal has a target worth it now. With <c>removalWorth</c> above 0: a creature of the opponent's it would
    /// kill (toughness left within <paramref name="reach"/>) and worth at least that much by the evaluation (a 1/1 0.9, a
    /// 2/2 1.4, a 3/3 1.9), so it's held for a better target rather than spent on the first. Otherwise any creature of the
    /// opponent's that it kills, by itself or with the damage of the fight it's in (Winter's Intervention, 2 damage, was cast at an attacking 1/3 every time, and
    /// nothing died), and that doesn't die in that fight anyway. What can go to a player (<paramref name="burns"/>) goes there when there is none.
    /// </summary>
    bool WorthRemoving(GameState state, PlayerId me, int reach, bool burns) =>
        removalWorth <= 0 ? burns && TheyHaveCreatures(state, me)
            || state.Battlefield.Any(x => x.Controller != me && Characteristics.Of(state, x) is { IsCreature: true } traits && CombatPlans.Finishes(state, x, traits, reach) && !CombatPlans.DiesAnyway(state, x, traits))
        : state.Battlefield.Where(x => x.Controller != me).Select(x => (Object: x, Traits: Characteristics.Of(state, x)))
            .Any(x => x.Traits.IsCreature && x.Traits.Toughness - x.Object.Damage <= reach && EvaluationTerms.CreatureValue(x.Object, x.Traits) >= removalWorth);

    static bool TheyHaveCreatures(GameState state, PlayerId me) => state.Battlefield.Any(x => x.Controller != me && Characteristics.Of(state, x).IsCreature);

    /// <summary>Whether the opponents' creatures are worth clearly more than its own: when a sweeper pays.</summary>
    static bool Behind(GameState state, PlayerId me)
    {
        double Value(bool mine) => state.Battlefield.Where(x => x.Controller == me == mine).Select(x => (Object: x, Traits: Characteristics.Of(state, x)))
            .Where(x => x.Traits.IsCreature).Sum(x => EvaluationTerms.CreatureValue(x.Object, x.Traits));
        return Value(false) - Value(true) >= 2;
    }

    static int Cost(GameState state, LegalAction action) => action is CastSpell cast ? state.Object(cast.Card)?.Card.ManaCost.ManaValue ?? 0 : 0;

    /// <summary>
    /// The land to play: the one that adds the most colours the hand's spells need and the lands in play don't make yet,
    /// then the most colours the hand needs at all, then one that makes mana over one that doesn't (a fetch land or a
    /// utility land waits while there's a basic).
    /// </summary>
    int BestLand(GameState state, PlayerId me, IReadOnlyList<LegalAction> options)
    {
        var score = LandScorer(state, me, fetchLands, animateLands, scalingLands, wiseLands);
        var best = -1;
        var bestScore = double.MinValue;
        for (var i = 0; i < options.Count; i++)
        {
            if (options[i] is not PlayLand play || state.Object(play.Card) is not { } land)
                continue;
            // (A bounce land with no other land to return goes back to hand: last of all.)
            if ((Restraint.ReturnsOnlyItself(state, me, play) ? -1000 : Restraint.DuplicateLegend(state, me, play) ? -2000 : score(land.Card)) is var value && value > bestScore)
                (best, bestScore) = (i, value);
        }
        return best;
    }

    /// <summary>
    /// How much a land helps the player now: 4 for each colour the hand's spells need that its lands don't make yet, 1 for
    /// each colour the hand needs at all, and 0.5 if it makes mana itself. With <paramref name="fetches"/>, a fetch land
    /// counts the colours of the basic land types it can find. With <paramref name="creatureLands"/>, a creature land
    /// gets 1 more once three lands are in play: a threat that costs no card, worth more than the untapped mana by then.
    /// With <paramref name="scaling"/>, a land whose mana counts permanents (Gaea's Cradle: one for each creature) counts
    /// as making none while the player controls fewer than two of them, so a basic is played first.
    /// </summary>
    internal static Func<CardDefinition, double> LandScorer(GameState state, PlayerId me, bool fetches, bool creatureLands, bool scaling = false, bool wise = false, bool together = false, bool unused = false)
    {
        var spells = wise ? LandChoice.Scorer(state, me, together, unused) : null;
        var plenty = creatureLands && state.Battlefield.Count(x => x.Controller == me && x.Card.IsLand) >= 3;
        IEnumerable<Color> ColorsOf(CardDefinition land) => fetches ? LandColors(land).Colors.Concat(FetchColors(land)) : LandColors(land).Colors;
        var needed = new HashSet<Color>();
        foreach (var id in state.Player(me).Hand)
            if (state.Object(id) is { Card: { IsLand: false } card })
            {
                needed.UnionWith(card.ManaCost.Colored.Keys);
                foreach (var hybrid in card.ManaCost.Hybrid)
                    needed.UnionWith(hybrid);
            }
        var have = new HashSet<Color>();
        var urzaOnBoard = new HashSet<string>();
        static string TronPiece(CardDefinition land) => land.Subtypes.Contains(UrzaType)
            ? land.Subtypes.FirstOrDefault(s => s is "Mine" or "PowerPlant" or "Tower") : null;
        foreach (var obj in state.Battlefield)
            if (obj.Controller == me && obj.Card.IsLand)
            {
                have.UnionWith(ColorsOf(obj.Card));
                if (TronPiece(obj.Card) is { } part)
                    urzaOnBoard.Add(part);
            }
        return land =>
        {
            if (scaling && ScalesWith(land) is { } types
                && state.Battlefield.Count(x => x.Controller == me && Characteristics.Of(state, x).Types.Any(types.Contains)) < 2)
                return 0;
            var colors = ColorsOf(land).Distinct().ToList();
            // Crop Rotation and Expedition Map should find a missing Urza's land before a third Shimmering Grotto.
            var tronBonus = TronPiece(land) is { } piece && !urzaOnBoard.Contains(piece)
                ? (urzaOnBoard.Count > 0 ? 6 : 2) : 0;
            return (spells is null ? 4 * colors.Count(x => needed.Contains(x) && !have.Contains(x)) + colors.Count(needed.Contains) : 4 * Math.Min(3, spells(land))) + (LandColors(land).MakesMana ? 0.5 : 0)
                + (plenty && land.Abilities.Any(a => CardRoles.Animation(a) is not null) ? 1 : 0) + tronBonus;
        };
    }

    static readonly string UrzaType = CardDefinition.Normalize("Urza's");
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<CardDefinition, Tuple<Color[], bool>> _landColors = new();

    /// <summary>The colours a land's mana abilities make (its basic land types' too), and whether it makes any mana at all.</summary>
    public static (Color[] Colors, bool MakesMana) LandColors(CardDefinition card)
    {
        var known = _landColors.GetValue(card, c =>
        {
            var colors = new HashSet<Color>(c.Subtypes.Select(Colors.OfBasicLandType).OfType<Color>());
            var makesMana = colors.Count > 0;
            // Filter abilities ("{1}, {t}: add one mana of any color", Shimmering Grotto) don't add a color source on
            // their own, so don't score them as a 5-color land ahead of real duals or Tron pieces.
            foreach (var ability in c.Abilities)
            {
                if (ability is ActivatedAbility activated && activated.Costs.Any(cost => cost is PayMana))
                    continue;
                foreach (var add in MTGRulesIR.Lowering.NodeWalker.Nodes(ability).OfType<AddMana>())
                {
                    makesMana = true;
                    foreach (var option in add.Options)
                        switch (option)
                        {
                            case ManaAmount amount:
                                colors.UnionWith(amount.Symbols.Select(s => Colors.OfSymbol(s.Trim('{', '}'))).OfType<Color>());
                                break;
                            case ManaChoice { Choice: "AnyColor" }:
                                colors.UnionWith(Colors.All);
                                break;
                            case ManaChoice { Among: { } among }:
                                colors.UnionWith(among.Select(s => Colors.OfSymbol(s.Trim('{', '}')) ?? Colors.OfName(s)).OfType<Color>());
                                break;
                        }
                }
            }
            return Tuple.Create(colors.ToArray(), makesMana);
        });
        return (known.Item1, known.Item2);
    }

    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<CardDefinition, Tuple<string[]>> _scales = new();

    /// <summary>
    /// For a land whose mana is one for each permanent of some card types the player controls (Gaea's Cradle, Serra's
    /// Sanctum), those types; null for any other.
    /// </summary>
    public static string[] ScalesWith(CardDefinition card) => _scales.GetValue(card, c => Tuple.Create(
        c.Abilities.SelectMany(a => MTGRulesIR.Lowering.NodeWalker.Nodes(a)).OfType<ForEachOf>()
            .Where(x => x.Effect is AddMana && x.Count is CountOf { Of: ObjectSelector { Filter.Kinds: { Count: > 0 } kinds } })
            .Select(x => ((ObjectSelector)((CountOf)x.Count).Of).Filter.Kinds.Where(k => k.Vocabulary == "CardType").Select(k => k.Value).ToArray())
            .FirstOrDefault(x => x.Length > 0))).Item1;

    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<CardDefinition, Color[]> _fetchColors = new();

    /// <summary>The colours of the basic land types a card's library searches can find: what a fetch land stands for.</summary>
    public static Color[] FetchColors(CardDefinition card) => _fetchColors.GetValue(card, c =>
        c.Abilities.SelectMany(a => MTGRulesIR.Lowering.NodeWalker.Nodes(a)).OfType<SearchLibrary>()
            .SelectMany(search => MTGRulesIR.Lowering.NodeWalker.Nodes(search).OfType<Qualifier>()).Where(q => !q.Negated)
            .Select(q => Colors.OfBasicLandType(q.Quality)).OfType<Color>().Distinct().ToArray());

    /// <summary>Whether the ability adds mana: worth nothing as an action of its own, since paying a cost taps for mana as needed.</summary>
    public static bool IsManaAbility(GameState state, ActivateAbility action) =>
        state.Object(action.Source) is { } source && Characteristics.AbilitiesOf(state, source) is var abilities
        && action.Index >= 0 && action.Index < abilities.Count && MTGRulesIR.Lowering.NodeWalker.Nodes(abilities[action.Index]).Any(n => n is AddMana);

    /// <summary>
    /// What a card in hand is worth keeping when something must be discarded: a land while its lands in play and in hand are no
    /// more than its hand asks for (four at least, six at most) and next to nothing past that; a spell by its cost, one it
    /// couldn't cast for turns yet least; removal more than its cost says (Withering Torment and Betrayer's Bargain went, with
    /// a third land and lesser creatures in hand).
    /// </summary>
    static double Keeping(GameState state, PlayerId me, CardDefinition card)
    {
        var hand = state.Player(me).Hand.Select(state.Object).Where(x => x is not null).Select(x => x.Card).ToList();
        var lands = state.Battlefield.Count(x => x.Controller == me && x.Card.IsLand);
        var coming = lands + hand.Count(x => x.IsLand);
        if (card.IsLand)
            return coming <= Math.Clamp(hand.Where(x => !x.IsLand).Select(x => x.ManaCost.ManaValue).DefaultIfEmpty(0).Max(), 4, 6) ? 1.9 : 0.2;
        var cost = card.ManaCost.ManaValue;
        if (cost > coming + 2)
            return 0.3;
        return 1 + 0.1 * cost + (CardRoles.Of(card) switch { Role.Removal => CardRoles.Reach(card) >= 4 ? 0.5 : 0.3, Role.Sweeper => 0.3, _ => 0 });
    }

    /// <summary>
    /// How much a card is wanted in hand, of those to choose from: as <see cref="Keeping"/> has it, but a land for less once the
    /// lands in play and in hand make four, when most hands want spells (Commune with Evil took a Swamp over Ghostly Dancers with
    /// three lands in play and one in hand).
    /// </summary>
    static double Picked(GameState state, PlayerId me, CardDefinition card)
    {
        if (!card.IsLand)
            return Keeping(state, me, card);
        var coming = state.Battlefield.Count(x => x.Controller == me && x.Card.IsLand) + state.Player(me).Hand.Count(id => state.Object(id) is { Card.IsLand: true });
        return coming < 4 ? 1.9 : coming < 6 ? 1.05 : 0.2;
    }

    IEnumerable<TargetRef> Targets(GameState state, ChooseTargets targets)
    {
        // Delve: the payment's own picks, offered first (cards that work from the graveyard kept).
        if (targets.Prompt == Game.DelvePrompt)
            return targets.Candidates.Take(targets.Max).ToList();
        // Evidence: no more cards than it takes (the most costly first, and the next ones added until it's enough).
        if (targets.Prompt.StartsWith(Game.EvidencePrompt, StringComparison.Ordinal))
            return targets.Candidates.Take(1).ToList();
        // Crew and saddle: none named, so that the payment taps no more than it takes.
        if (targets.Prompt.StartsWith(Game.CrewPrompt, StringComparison.Ordinal))
            return [];
        var score = Scorer(state, targets, fetchLands, animateLands, combatTricks || saveTricks && state.Step == Step.DeclareBlockers, cardWards, wiseLands, wiseCosts);
        if (spared && (targets.Paying is { Action: Sacrifice or ChangeZone { To.Zone: "Hand" } } || targets is { Paying: null, Prompt: "Sacrifice" })
            && targets.Candidates.All(x => x.Object is { } id && state.Object(id) is { Zone: Core.Zone.Battlefield } own && own.Controller == targets.Player))
            score = x => -Lost(state, targets.Player, state.Object(x.Object.Value), targets.Paying);
        if (wiseDiscards && targets.Prompt.Contains("Discard", StringComparison.OrdinalIgnoreCase)
            && targets.Candidates.All(x => x.Object is { } id && state.Object(id) is { Zone: Core.Zone.Hand } held && held.Owner == targets.Player))
            score = x => -Keeping(state, targets.Player, state.Object(x.Object.Value).Card);
        if (picks && targets.Prompt.Contains("into your hand", StringComparison.OrdinalIgnoreCase)
            && targets.Candidates.All(x => x.Object is { } id && state.Object(id) is { Zone: not (Core.Zone.Battlefield or Core.Zone.Hand) } found && found.Owner == targets.Player))
            score = x => Picked(state, targets.Player, state.Object(x.Object.Value).Card);
        if (targets.Prompt == "Manifest dread: the card to manifest" && targets.Candidates.All(x => x.Object is { } id && state.Object(id)?.Owner == targets.Player))
            score = x => LibraryTop.Manifested(state, targets.Player, state.Object(x.Object.Value).Card);
        if (equips && TargetIntent.AttachesItself(state, targets))
        {
            var bearers = Equipping.Bearers(state, targets.Player);
            score = x => TargetIntent.AlreadyAttachedTo(state, targets, x) ? -10 : TargetIntent.GivesNothing(state, targets, x) ? 0.5 : bearers(x);
        }
        if (kills && state.ActivePlayer == targets.Player && state.Step <= Step.Main1 && TargetIntent.AttachesItself(state, targets) && CombatPlans.WinningBearer(state, targets.Player, state.Object(targets.Source.Value)) is { } bearer)
        {
            var otherwise = score;
            score = x => x.Object == bearer ? 1000 : otherwise(x);
        }
        if (kills && state.Step == Step.DeclareAttackers && state.ActivePlayer == targets.Player && targets.Prompt == "Choose a target" && targets.Candidates.Count > 1)
        {
            var otherwise = score;
            score = x => otherwise(x) + (x.Object is { } id ? CombatPlans.GiftWorth(state, targets.Player, targets.Source, targets.Slot, id) : 0);
        }
        if ((opens || kills) && state.ActivePlayer == targets.Player && state.Step <= (kills ? Step.DeclareAttackers : Step.BeginCombat) && targets.Prompt == "Choose a target" && CombatPlans.Openers(state, targets.Player, exact: kills) is { Count: > 0 } openers)
        {
            var otherwise = score;
            score = x => x.Object is { } id && openers.Contains(id) && TargetIntent.TakesOut(state, targets, state.Object(id)) ? 100 + otherwise(x) : otherwise(x);
        }
        var ranked = targets.Candidates.Select(x => (Target: x, Score: Again(targets, x, score(x)))).OrderByDescending(x => x.Score).ThenBy(_ => _rng.Next()).ToList();
        // "With different powers": the best of those alike.
        if (targets.Unlike is { } unlike)
            ranked = Filters.DistinctBy(ranked, unlike, state, x => state.Object(x.Target.Object.Value) ?? state.LastKnownOf(x.Target.Object.Value)).ToList();
        // Up to the most allowed, but past the least required only those worth choosing.
        return ranked.Where((x, i) => i < targets.Min || i < targets.Max && x.Score > 0).Select(x => x.Target).ToList();
    }

    /// <summary>What it loses with a permanent of its own given up for a cost (<see cref="GivingUp.Cost"/>).</summary>
    double Lost(GameState state, PlayerId me, GameObject obj, CostPayment paying = null)
    {
        var worth = Worth(state, TargetRef.Of(obj.Id), discarding: true) - (wiseCosts && paying?.Action is not ChangeZone ? GivingUp.Return(state, obj) : 0);
        return spared ? GivingUp.Cost(state, me, obj, worth, paying) : worth;
    }

    /// <summary>The candidates best first, ties in the order offered: for a search choosing among the likeliest targets.</summary>
    public static List<(TargetRef Target, double Score)> Rank(GameState state, ChooseTargets targets, bool cardWards = true)
    {
        var score = Scorer(state, targets, true, true, false, cardWards);
        return targets.Candidates.Select(x => (x, Again(targets, x, score(x)))).OrderByDescending(x => x.Item2).ToList();
    }

    /// <summary>A target the same spell already has comes after every other one worth choosing.</summary>
    static double Again(ChooseTargets targets, TargetRef target, double score) => score > 0.001 && targets.Already?.Contains(target) == true ? 0.001 : score;

    /// <summary>How good each candidate is to choose: by what the effect does to it when that's known, else by the prompt.</summary>
    static Func<TargetRef, double> Scorer(GameState state, ChooseTargets targets, bool fetchLands, bool animateLands, bool combat = false, bool cardWards = true, bool wiseLands = false, bool wiseCosts = false)
    {
        var me = targets.Player;
        var purpose = targets.Prompt == "Choose a target" ? TargetIntent.Of(state, targets) : TargetPurpose.Unknown;
        Func<TargetRef, double> score;
        if (DrawsPerReturned(state, targets))
            // "Return any number of target nonland, nontoken permanents you control to their owners' hands. Draw a card for
            // each card returned" (Paradoxical Outcome): each cheap permanent is a card drawn for little, a tapped mana rock
            // for nothing (Search returned only Manifold Key of Mox Opal, Riddlesmith and the Key, digging for an answer).
            score = x => state.Object(x.Object.Value) is { } back ? 1.2 - 0.4 * back.Card.ManaCost.ManaValue + (back.Tapped ? 0.5 : 0) : 0;
        else if (purpose.Intent != Intent.Unknown)
        {
            var redundant = TargetIntent.RedundantRemoval(state, targets);
            // A second Disenchant can take Rest in Peace while the one on the stack handles Leyline of Sanctity.
            score = x => x == redundant ? -10 : Aim(state, me, x, purpose, combat, targets.Source, targets.Slot, cardWards);
            // A target its own condition leaves untouched (Fatal Push at a mana value 5 creature) only when one is required.
            if (targets.Slot is ObjectSelector slot && targets.Source is { } from && state.Object(from) is { } source)
            {
                var aim = score;
                score = x => x.Object is { } id && source.Card.Abilities.Any(a => Restraint.ConditionFails(state, me, from, a, slot, id)) ? -2 : aim(x);
            }
            // What it has already, or is about to, is no help: another target first, if it's of its own.
            if (purpose.Intent == Intent.Help)
            {
                var aim = score;
                score = x => TargetIntent.GivesNothing(state, targets, x) ? Math.Min(0, aim(x)) : aim(x);
            }
            // With no card of the opponent's to exile, one of its own that it won't miss.
            else if (TargetIntent.CountsExiled(state, targets))
            {
                var aim = score;
                score = x => x.Object is { } id && state.Object(id) is { } buried && buried.Owner == me ? 0.5 - 0.1 * LibraryTop.MissedInGraveyard(state, me, buried) : aim(x);
            }
        }
        else if (targets.Prompt.StartsWith("Choose a target", StringComparison.OrdinalIgnoreCase))
            // Unknown effect: the opponents' things, the more valuable first, as most targeted effects are hostile.
            score = x => Restraint.WardUnaffordable(state, me, x, targets.Source, targets.Slot, cardWards) ? -3 : Mine(state, x, me) ? -1 - Worth(state, x) : 1 + Worth(state, x);
        else if (targets.Prompt.StartsWith("Legend rule", StringComparison.Ordinal))
            // Which of two copies to keep: the untapped one, which can still be used this turn (Search kept its tapped Nykthos
            // over the one it had just played), then the one with more counters on it and less damage.
            score = x => state.Object(x.Object.Value) is { } copy
                ? (copy.Tapped ? 0 : 10) + (copy.Counters?.Values.Sum() ?? 0) - 0.1 * copy.Damage + 0.01 * Worth(state, x)
                : 0;
        else if (IsLoss(targets.Prompt) || OwnHandExiled(state, targets))
            // Discarding, sacrificing, tapping for a cost: its least valuable things first. (So too a card exiled from its
            // own hand for an effect: Forsaken City's upkeep, which took the only land.)
            score = x => -Worth(state, x, discarding: true)
                + (wiseCosts && targets.Prompt.Contains("Sacrifice", StringComparison.OrdinalIgnoreCase) && x.Object is { } id && state.Object(id) is { Zone: Core.Zone.Battlefield } given ? GivingUp.Return(state, given) : 0);
        else if (targets.Candidates.Count > 0 && targets.Candidates.All(x => x.Object is { } && !Mine(state, x, me)))
            // Choosing among the opponent's cards only ("look at target player's hand, choose a nonland card, that player
            // discards it", a card from their library to take, a search of their graveyard, hand and library for up to four cards
            // with the name it chose, Unmoored Ego, which took none): the most valuable, whether it's taken from them or for it.
            score = x => state.Object(x.Object.Value) is { Zone: not Core.Zone.Battlefield } card
                // A card in hand or library: a spell by what it costs (the costlier, the bigger the threat), a land least.
                ? card.Card.IsLand ? 0.5 : 1 + 0.1 * card.Card.ManaCost.ManaValue
                : 1 + Worth(state, x);
        else if (targets.Prompt.StartsWith("Search") && RitualThatCasts(state, me, targets) is { } ritual)
            // A ritual found with the mana there is lets it cast the spell in hand it can't yet (Dark Petition's spell mastery
            // {b}{b}{b} and a Dark Ritual for Ad Nauseam; Search fetched a Polluted Delta, and the mana went unused).
            score = x => x == ritual ? 100 : (Mine(state, x, me) ? 1 : -1) * (1 + Worth(state, x));
        else if (fetchLands && targets.Prompt.StartsWith("Search") && LandScorer(state, me, true, animateLands, wise: wiseLands) is var land)
            // Searching (a fetch land, a tutor): its own most valuable cards, and of lands, the one that adds the colours it needs.
            score = x => (Mine(state, x, me) ? 1 : -1) * (1 + Worth(state, x))
                + (x.Object is { } id && state.Object(id) is { Card.IsLand: true } card ? 0.1 * land(card.Card) : 0);
        else if (OwnPermanentsLeaving(state, targets) is { Leaving: true, Source: var asking })
            // "Return a permanent you control to its owner's hand" (Kor Skyfisher): a loss, its least valuable first; a
            // tapped land it can play again this turn costs nothing, and the creature that asks is the last resort.
            score = x => -Worth(state, x, discarding: true)
                - (asking is { } from && x.Object == from ? 10 : 0)
                + (x.Object is { } id && state.Object(id) is { Tapped: true, Card.IsLand: true } && state.ActivePlayer == me && state.Player(me).LandsPlayedThisTurn == 0 ? 0.5 : 0);
        else if (BlinksOwn(state, targets))
            // "Exile any number of other nonland permanents you own and control. Return those cards …" (Yorion): a token exiled is
            // gone for good (Search exiled its Knight tokens), and an aura or equipment returns unattached; its other permanents
            // come back, an enters ability again.
            score = x => state.Object(x.Object.Value) is { } blinked
                ? blinked.IsToken || blinked.AttachedTo is not null || blinked.Card.IsLand ? -1 - Worth(state, x)
                : blinked.Card.Abilities.OfType<TriggeredAbility>().Any(t => t.Trigger is ObjectEvent { Subject: Self, Events: var events } && events.Contains("EntersTheBattlefield")) ? 1 + Worth(state, x)
                : -0.5
                : 0;
        else
            // Searching, choosing cards, choosing for its own effect: its own things, the most valuable first.
            score = x => (Mine(state, x, me) ? 1 : -1) * (1 + Worth(state, x));
        // Equipping the creature it's on already does nothing (Search paid {3} to re-equip Accorder's Shield where it was).
        if (targets.Prompt == "Choose a target" && targets.Candidates.Any(x => TargetIntent.AlreadyAttachedTo(state, targets, x)))
        {
            var attaching = score;
            score = x => TargetIntent.AlreadyAttachedTo(state, targets, x) ? -10 : attaching(x);
        }
        // Before combat, equipment goes first to a creature that can attack this turn and gains by it: by worth alone, Conductive
        // Machete was tried only on three creatures just come, with three others able to attack.
        if (state.ActivePlayer == me && state.Step <= Step.Main1 && TargetIntent.AttachesItself(state, targets) && Equipping.Able(state, me) is { Count: > 0 } able)
        {
            var anywhere = score;
            score = x => anywhere(x) + (x.Object is { } id && able.Contains(id) && !TargetIntent.AlreadyAttachedTo(state, targets, x) && !TargetIntent.GivesNothing(state, targets, x) ? 100 : 0);
        }
        // Karn's "becomes an artifact creature with power and toughness each equal to its mana value": a mana value 0 artifact
        // dies as a 0/0, a loss of its own (Search animated its Mox Sapphire and Lotus Petal) and a kill of the opponent's.
        if (targets.Prompt == "Choose a target" && targets.Candidates.Any(x => TargetIntent.AnimatedToDie(state, targets, x) is not null))
        {
            var plain = score;
            score = x => TargetIntent.AnimatedToDie(state, targets, x) == true ? (Mine(state, x, me) ? -10 - Worth(state, x) : 5 + Worth(state, x)) : plain(x);
        }
        return score;
    }

    /// <summary>
    /// When the choice is which of its own permanents the resolving spell or ability moves off the battlefield (to a hand,
    /// library or graveyard), not a target; and the source asking.
    /// </summary>
    /// <summary>Whether the resolving spell or ability draws a card for each card it returned ("draw a card for each card returned to your hand this way").</summary>
    static bool DrawsPerReturned(GameState state, ChooseTargets targets)
    {
        if (targets.Candidates.Count == 0 || !targets.Candidates.All(x => x.Object is { } id && state.Object(id) is { Zone: Core.Zone.Battlefield } obj && obj.Controller == targets.Player))
            return false;
        // (Its targets are chosen as it's cast, before it's an item on the stack: read the spell's card.)
        var nodes = (targets.Source is { } source && state.Object(source) is { } spell ? spell.Card.Abilities.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes)
            : state.Stack.Count > 0 ? state.Stack[^1].Effects.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes) : []).ToList();
        return nodes.OfType<ChangeZone>().Any(x => x.To?.Zone == "Hand")
            && (nodes.OfType<Draw>().Any(d => PerReturned(d.Count)) || nodes.OfType<ForEachOf>().Any(x => x.Effect is Draw && PerReturned(x.Count)));
        static bool PerReturned(Quantity count) => count is CountOf { Of: ObjectSelector { Filter.Qualifiers: { } qualifiers } } && qualifiers.Any(q => q.Vocabulary == "AffectedThisWay");
    }

    static (bool Leaving, ObjectId? Source) OwnPermanentsLeaving(GameState state, ChooseTargets targets)
    {
        if (targets.Prompt.StartsWith("Choose a target", StringComparison.OrdinalIgnoreCase) || targets.Prompt.StartsWith("Search", StringComparison.Ordinal)
            || targets.Candidates.Count == 0 || state.Stack.Count == 0
            || !targets.Candidates.All(x => x.Object is { } id && state.Object(id) is { Zone: Core.Zone.Battlefield } obj && obj.Controller == targets.Player))
            return (false, null);
        var resolving = state.Stack[^1];
        if (!resolving.Effects.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).OfType<ChangeZone>().Any(x => x.To?.Zone is "Hand" or "Library" or "Graveyard"))
            return (false, null);
        return (true, targets.Source ?? resolving.Source);
    }

    /// <summary>The cards on top of its library with the names offered, in the order offered (null if any can't be found).</summary>
    static List<CardDefinition> LibraryTopByName(GameState state, PlayerId me, IReadOnlyList<string> names)
    {
        var top = state.Player(me).Library.Take(names.Count + 5).Select(state.Object).Where(x => x is not null).Select(x => x.Card).ToList();
        var cards = names.Select(name => top.FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase))).ToList();
        return cards.All(x => x is not null) ? cards : null;
    }

    /// <summary>
    /// How much it wants to draw the card next: a land while short of lands, a spell it can cast soon, a creature it can put
    /// onto the battlefield from its hand for little (Sneak Attack) most of all; an expensive spell while short of lands least.
    /// </summary>
    static double DrawValue(GameState state, PlayerId me, CardDefinition card)
    {
        var lands = state.Battlefield.Count(x => x.Controller == me && x.Card.IsLand)
            + state.Player(me).Hand.Select(state.Object).Count(x => x?.Card.IsLand == true);
        var wanted = Math.Max(4, state.Player(me).Hand.Select(state.Object).Where(x => x is { Card.IsLand: false }).Select(x => x.Card.ManaCost.ManaValue).DefaultIfEmpty(0).Max());
        if (card.IsLand)
            return lands < wanted ? 2 : 0.2;
        if (card.IsCreature && CheatsCreaturesIn(state, me))
            return 3 + 0.1 * card.ManaCost.ManaValue;
        var cost = card.ManaCost.ManaValue;
        return cost <= lands + 1 ? 1 + 0.1 * cost : 0.5 - 0.05 * (cost - lands);
    }

    /// <summary>Whether it controls a permanent with an activated ability putting a creature card from its hand onto the battlefield (Sneak Attack).</summary>
    internal static bool CheatsCreaturesIn(GameState state, PlayerId me) =>
        state.Battlefield.Where(x => x.Controller == me).SelectMany(x => Characteristics.AbilitiesOf(state, x).OfType<ActivatedAbility>())
            .SelectMany(a => MTGRulesIR.Lowering.NodeWalker.Nodes(a.Effect)).OfType<ChangeZone>()
            .Any(c => c is { To.Zone: "Battlefield", Objects: ObjectSelector { Filter.Zone.Zone: "Hand" } });

    /// <summary>For an untap: its own tapped permanents, lands first; for a tap: the opponent's untapped ones, the most valuable first; then whatever the minimum still needs.</summary>
    static List<TargetRef> TapChoice(GameState state, ChooseTargets choice)
    {
        var untap = choice.Prompt.EndsWith(" to untap", StringComparison.Ordinal);
        var good = choice.Candidates.Where(c => c.Object is { } id && state.Object(id) is { } obj
                && (untap ? obj.Controller == choice.Player && obj.Tapped : obj.Controller != choice.Player && !obj.Tapped))
            .OrderByDescending(c => state.Object(c.Object.Value) is { } obj ? obj.FaceDown ? untap ? 0 : 10 : (obj.Card.IsLand == untap ? 10 : 0) + obj.ManaValue : 0)
            .Take(choice.Max).ToList();
        return [.. good, .. choice.Candidates.Except(good).Take(Math.Max(0, choice.Min - good.Count))];
    }

    /// <summary>
    /// For a resolving spell or ability of the bot's that exiles or destroys every creature of the chosen parity: 0 for odd, 1
    /// for even, whichever takes more value from the opponent than from the bot; null when nothing resolving does that.
    /// </summary>
    /// <summary>
    /// Which face of a card cast free (Plargg, Dean of Chaos) to cast: not one an opponent's permanent would counter as it's
    /// cast ("whenever the first noncreature spell of a turn is cast, counter that spell": Nullstone Gargoyle), nor a sweeper
    /// that takes more of its own creatures than the opponent's, when the other face is neither. Search cast Deadly Vanity
    /// into a Gargoyle, over its own bigger board, rather than Selfless Glyphweaver.
    /// </summary>
    static int? FreeFace(GameState state, ChooseOne choice)
    {
        if (choice.Options.Count < 2 || state.Objects.Values.FirstOrDefault(x => x.Card.Name == choice.Options[0] && x.Card.Back?.Name == choice.Options[1] && x.Zone != MTGEngine.Core.Zone.Battlefield) is not { } card)
            return null;
        var me = choice.Player;
        double Side(PlayerId who) => state.Battlefield.Where(x => x.Controller == who && !x.PhasedOut && Characteristics.Of(state, x).IsCreature)
            .Sum(x => 1 + 0.5 * x.ManaValue + Math.Max(0, Characteristics.Of(state, x).Power));
        bool Bad(CardDefinition face)
        {
            var asSpell = card with { Card = face, Zone = MTGEngine.Core.Zone.Stack, Controller = me };
            var countered = state.Battlefield.Where(x => x.Controller != me).Any(x => Characteristics.Of(state, x) is { LostAbilities: false } traits
                && traits.Abilities.OfType<TriggeredAbility>().Any(t => t.Effect is CounterSpell && t.Trigger is SpellCastEvent { Spell: ObjectSelector { Filter: { } filter } }
                    && Filters.Matches(state, filter with { Zone = null }, asSpell, x.Controller, x.Id)));
            return countered || CardRoles.Of(face) == Role.Sweeper && Side(me) > Side(state.OpponentsOf(me).First());
        }
        var front = Bad(card.Card);
        var back = Bad(card.Card.Back);
        return front == back ? null : front ? 1 : 0;
    }

    static int? ParitySweep(GameState state, PlayerId me)
    {
        if (state.Stack.LastOrDefault(x => x.Controller == me) is not { } item
            || !item.Effects.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).Any(n => n is Destroy or Exile && MTGRulesIR.Lowering.NodeWalker.Nodes(n).Any(m => m is OfChosen { Characteristic: "OfTheChosenQuality" })))
            return null;
        double Swing(bool even) => state.Battlefield.Where(x => !x.PhasedOut && Characteristics.Of(state, x).IsCreature && (x.ManaValue % 2 == 0) == even)
            .Sum(x => (x.Controller == me ? -1 : 1) * (1 + 0.5 * x.ManaValue + Math.Max(0, Characteristics.Of(state, x).Power)));
        return Swing(false) >= Swing(true) ? 0 : 1;
    }

    /// <summary>
    /// Of the cards a library search offers, a ritual (an instant or sorcery that only adds mana) that, cast with the mana it
    /// will have once the searching spell resolves (its untapped sources, its pool, and mana the spell adds after the search),
    /// leaves enough for a spell in hand it can't cast without it.
    /// </summary>
    static TargetRef? RitualThatCasts(GameState state, PlayerId me, ChooseTargets targets)
    {
        if (state.Stack.Count == 0 || state.Stack[^1] is not { Controller: var owner } resolving || owner != me)
            return null;
        var ctx = EffectContext.Snapshot(state, me, resolving.Source ?? default);
        var pending = 0;
        foreach (var effect in resolving.Effects)
            if (effect is AddMana added)
                pending += added.Options.OfType<ManaAmount>().Select(x => x.Symbols.Count).DefaultIfEmpty(0).Max();
            else if (effect is Conditional { Then: AddMana then, If: { } when } && Conditions.Evaluate(when, ctx) == true)
                pending += then.Options.OfType<ManaAmount>().Select(x => x.Symbols.Count).DefaultIfEmpty(0).Max();
        var available = ManaPayment.Sources(state, me).Sum(x => x.Total) + state.Player(me).Pool.Total + pending;
        var sorcerySpeed = state.IsMainPhase && state.ActivePlayer == me && state.Stack.Count == 1;
        bool Timely(CardDefinition card) => sorcerySpeed || card.IsInstant || card.Keywords.Contains("Flash");
        var wanted = state.Player(me).Hand.Select(state.Object).Where(x => x is { Card: { IsLand: false } card } && Timely(card) && card.ManaCost.ManaValue > available)
            .Select(x => x.Card.ManaCost.ManaValue).DefaultIfEmpty(int.MaxValue).Min();
        if (wanted == int.MaxValue)
            return null;
        foreach (var candidate in targets.Candidates)
        {
            if (candidate.Object is not { } id || state.Object(id) is not { Zone: Core.Zone.Library, Card: var card, Owner: var cardOwner } || cardOwner != me
                || !(card.IsInstant || card.IsSorcery) || !Timely(card))
                continue;
            var effects = card.Abilities.OfType<SpellAbility>().Select(x => x.Effect).ToList();
            if (effects.Count == 0 || !effects.All(x => x is AddMana))
                continue;
            var made = effects.OfType<AddMana>().Sum(x => x.Options.OfType<ManaAmount>().Select(o => o.Symbols.Count).DefaultIfEmpty(0).Max());
            var cost = card.ManaCost.ManaValue;
            if (cost <= available && available - cost + made >= wanted)
                return candidate;
        }
        return null;
    }

    /// <summary>Whether the choice is of its own permanents the resolving ability exiles to return later (a blink).</summary>
    static bool BlinksOwn(GameState state, ChooseTargets targets) =>
        !targets.Prompt.StartsWith("Choose a target", StringComparison.OrdinalIgnoreCase) && state.Stack.Count > 0 && targets.Candidates.Count > 0
        && targets.Candidates.All(x => x.Object is { } id && state.Object(id) is { Zone: Core.Zone.Battlefield } obj && obj.Controller == targets.Player)
        && state.Stack[^1].Effects.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).ToList() is var nodes
        && nodes.OfType<Exile>().Any() && nodes.OfType<Delayed>().Any(d => d.Effect is ChangeZone { To.Zone: "Battlefield" });

    static bool OwnHandExiled(GameState state, ChooseTargets targets) =>
        state.Stack.Count > 0 && targets.Candidates.Count > 0
        && targets.Candidates.All(x => x.Object is { } id && state.Object(id) is { Zone: Core.Zone.Hand } card && card.Owner == targets.Player)
        && state.Stack[^1].Effects.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).OfType<Exile>().Any(x => x.Objects is ObjectSelector { Filter.Zone.Zone: "Hand" });

    static bool IsLoss(string prompt) =>
        prompt == Resolver.CostPrompt || prompt.Contains("Discard", StringComparison.OrdinalIgnoreCase) || prompt.Contains("Sacrifice", StringComparison.OrdinalIgnoreCase)
        || prompt.Contains("sacrifice", StringComparison.Ordinal) || prompt is "Tap" || prompt.StartsWith("Exploit") || prompt.StartsWith("Emerge");

    /// <summary>How good a target is for an effect that harms or helps it.</summary>
    static double Aim(GameState state, PlayerId me, TargetRef target, TargetPurpose purpose, bool combat = false, ObjectId? source = null, IrNode slot = null, bool cardWards = true)
    {
        // A warded permanent whose ward it couldn't pay after the spell: the spell would only be countered.
        if (Restraint.WardUnaffordable(state, me, target, source, slot, cardWards))
            return -3;
        var harm = purpose.Intent == Intent.Harm;
        if (target.IsPlayer)
        {
            var player = state.Player(target.Player.Value);
            var mine = target.Player == me;
            // "Target player draws two cards and loses 2 life" at oneself with 2 life left (Search's Sign in Blood): never.
            if (mine && source is { } from && state.Object(from) is { } spell
                && spell.Card.Abilities.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).OfType<LoseLife>().Select(x => x.Amount is Fixed { Value: var lost } ? lost : 0).DefaultIfEmpty(0).Sum() >= player.Life)
                return -100;
            if (harm && !mine && purpose.Damage is { } damage && damage >= player.Life)
                return 100;
            // Damage to a player is a fair use when no creature is worth it; anything else at a player is a guess.
            return (mine ? -1 : 1) * (harm ? 1 : -1) * (purpose.Damage is { } d ? 0.4 * d : 0.5);
        }
        var worth = Worth(state, target);
        var ours = Mine(state, target, me);
        // No help for one that the opponent is taking, but what stops that.
        if (purpose is { Intent: Intent.Help, Untaps: false } && ours && state.Stack.Count > 0 && state.Object(target.Object.Value) is { Zone: Core.Zone.Battlefield } going && source is { } helper && state.Object(helper) is { } helping
            && Thefts.HelpsTheThief(state, me, going, helping.Zone == Core.Zone.Battlefield ? Characteristics.AbilitiesOf(state, helping).Where(a => slot is not null && MTGRulesIR.Lowering.NodeWalker.Nodes(a).Any(n => ReferenceEquals(n, slot))) : helping.Card.Abilities, lasts: !purpose.Brief && !purpose.Evades))
            return -1 - worth;
        // (Nor for the turn for one that goes back at the end of it, its attack being over.)
        if (purpose.Brief && ours && state.Step > Step.DeclareBlockers && CombatPlans.Borrowed(state, me, state.Object(target.Object.Value)))
            return 0.1;
        // "Can't be blocked" is worth what the creature hits for.
        if (purpose.Evades)
            return ours && state.Object(target.Object.Value) is { } evader && Characteristics.Of(state, evader) is { IsCreature: true } fast
                ? 1 + 2 * Math.Max(0, fast.Power) + 0.1 * worth
                : -1 - worth;
        // Untapping what's untapped does nothing (Snap's "untap up to two lands" took an untapped Island, and one land it was
        // paid with stayed tapped).
        if (purpose.Untaps && state.Object(target.Object.Value) is { Tapped: false })
            return -0.5;
        // Its own creature that can neither attack nor block (Pacifism on Moonveil Regent): a counter or pump on it does nothing,
        // so any other creature of its own comes first.
        if (!harm && ours && state.Object(target.Object.Value) is { } held && Characteristics.Of(state, held) is { IsCreature: true } heldTraits
            && heldTraits.Cant("Attack") && heldTraits.Cant("Block"))
            return 0.2 + 0.01 * worth;
        // (Once attackers are declared, the creature in the fight for any bot: Search attached Embercleave, cast mid-combat, to
        // a Fervent Champion left home rather than the attacking Anax.)
        if (!harm)
            return ours ? 1 + worth + (combat && Fighting(state, target)
                || state.Step is Step.DeclareAttackers or Step.DeclareBlockers && state.Object(target.Object.Value) is { } fighter && (fighter.Attacking || fighter.Blocking is not null) ? 5 : 0)
                // Before its attack, a pump that ends with the turn goes to what can attack: Treeguard Duo pumped itself as it came, not the Sunshower Druid beside it.
                + (purpose.Brief && state.ActivePlayer == me && state.Step < Step.DeclareAttackers && state.Object(target.Object.Value) is { } sent
                    && CombatPlans.CanAttack(state, sent, Characteristics.Of(state, sent), later: purpose.Hastes && !sent.Tapped) ? 5 : 0)
                + (CombatPlans.MadeSafe(state, me, source, slot, target.Object.Value) ? 10 : 0) : -1 - worth;
        // One's own permanent harmed: only worth it to save it from an opponent's spell or ability aimed at it (bouncing it in response).
        if (ours)
        {
            // Reckless Rage can hit a friendly Screaming Nemesis that survives and reflects the damage.
            if (purpose.Damage is > 0 and var selfDamage && target.Object is { } id
                && state.Object(id) is { } friendly && Characteristics.Of(state, friendly) is { IsCreature: true } friend
                && friend.Toughness - friendly.Damage > selfDamage
                && friend.Abilities.OfType<TriggeredAbility>().Any(t => t.Trigger is ObjectEvent { Subject: Self, Events: ["IsDealtDamage"] }
                    && MTGRulesIR.Lowering.NodeWalker.Nodes(t.Effect).OfType<DealDamage>().Any()))
                return 1 + selfDamage;
            return purpose.Saves && Restraint.Threatened(state, me, target) ? 2 + worth : -5 - worth;
        }
        // Tapping what's tapped already does nothing (Rishadan Port at a land tapped on its owner's turn).
        if (purpose.Taps && !purpose.Locks && target.IsObject && state.Object(target.Object.Value) is { Tapped: true })
            return -0.5;
        // Nor what its own ability on the stack is about to tap (two Baseball Bats' triggers at one blocker, the other left to block).
        if (purpose.Taps && !purpose.Locks && target.IsObject && state.Stack.Any(x => x.Controller == me && x.Targets.Contains(target)
            && x.Effects.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).Any(n => n is Tap)))
            return -0.5;
        // Nor tapping what has nothing tapping stops: not a creature, and no {T} ability (a planeswalker: Frost Titan tapped
        // Karn, the Great Creator, which used its +1 anyway).
        if (purpose.Taps && target.IsObject && state.Object(target.Object.Value) is { } untapping && Characteristics.Of(state, untapping) is { IsCreature: false } still && !still.Types.Contains("Land")
            && !still.Abilities.OfType<ActivatedAbility>().Any(a => a.Costs.Any(c => c is TapSelf)))
            return -0.5;
        // Nor well spent on what its controller wants tapped as their second main phase begins (survival: Savior of the Small, locked down for two
        // turns, returned a creature card in each), where it will be: kept tapped, or tapped on their own turn.
        if (purpose.Taps && target.IsObject && state.Object(target.Object.Value) is { } survivor && (purpose.Locks || state.ActivePlayer == survivor.Controller)
            && Characteristics.AbilitiesOf(state, survivor).SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).OfType<TriggeredAbility>()
                .Any(t => t.Trigger is PhaseEvent && t.If is ObjectIs { Object: Self, Negated: false, Aspects: [{ Vocabulary: "TapState", Value: "Tapped" }] }))
            return 0.3 * (1 + worth);
        // A creature its own damage already on the stack will kill (Archangel of Wrath's second kicker trigger at the 1/1 the
        // first is aimed at): nothing left to do there.
        if (purpose.Damage is not null && target.IsObject && state.Object(target.Object.Value) is { } doomed && Characteristics.Of(state, doomed) is { IsCreature: true } doomedTraits
            && PendingDamage(state, me, target) is > 0 and var pending && doomedTraits.Toughness - doomed.Damage <= pending)
            return -0.5;
        // Damage that doesn't kill the creature is mostly wasted, and so is toughness taken that leaves it alive, and whatever is done to one that dies in the fight
        // it's in without taking anyone with it.
        if (target.IsObject && state.Object(target.Object.Value) is { } obj && Characteristics.Of(state, obj) is { IsCreature: true } traits)
        {
            if ((purpose.Damage ?? purpose.Shrinks) is { } amount && !CombatPlans.Finishes(state, obj, traits, amount))
                return Math.Min(0.3, 0.2 * worth);
            if (CombatPlans.DiesAnyway(state, obj, traits))
                return 0.1;
        }
        // Nor what can neither attack nor block as it is (Patchwork Beastie without delirium was tapped and stunned, and the 4/3 beside it attacked).
        if (purpose.Taps && target.IsObject && state.Object(target.Object.Value) is { } idle && Characteristics.Of(state, idle) is { IsCreature: true } idling
            && !CombatPlans.May(state, idle, idling, "Attack") && !CombatPlans.May(state, idle, idling, "Block") && !idling.Abilities.OfType<ActivatedAbility>().Any(a => a.Costs.Any(c => c is TapSelf)))
            return Math.Min(0.3, 0.2 * worth);
        // Power taken for a turn from what's tapped takes nothing (Fear of Falling's -2/-0 at a tapped, stunned Spectral Snatcher), and a
        // ward paid with a card takes that card off what the target is worth.
        if (cardWards && target.Object is { } aimed && state.Object(aimed) is { } hit)
            return (purpose.Weakens && hit.Tapped ? 0.1 : 1) * (1 + worth) - (Restraint.WardTakesCard(state, hit) ? 1.5 : 0);
        return 1 + worth;
    }

    /// <summary>The fixed damage <paramref name="me"/>'s spells and abilities on the stack are dealing to <paramref name="target"/>, where it's their only target.</summary>
    static int PendingDamage(GameState state, PlayerId me, TargetRef target) =>
        state.Stack.Where(x => x.Controller == me && x.Targets.Count == 1 && x.Targets[0] == target)
            .SelectMany(x => x.Effects.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).OfType<DealDamage>())
            .Sum(x => x.Portions.Sum(p => p.Amount is Fixed { Value: var n } ? n : 0));

    /// <summary>
    /// The card to name for "choose a card name" (Cabal Therapy, Meddling Mage), for the player the resolving spell
    /// targets (an opponent when it targets none). Its own hand: the costliest creature card it can't cast soon (for a
    /// reanimator, the one to put in the graveyard), else a name not in its hand. An opponent's: a card it knows is in that
    /// hand, the costliest first, else the commonest nonland name among the cards of theirs it has seen. Else at random.
    /// Only what the player could know: the opponent's hidden cards are never read.
    /// </summary>
    /// <summary>The option that's the creature type of most of the player's permanents, then of most cards in their hand.</summary>
    public static int MostOwnType(GameState state, PlayerId me, IReadOnlyList<string> options)
    {
        var mine = state.Battlefield.Where(x => x.Controller == me).Select(x => Characteristics.Of(state, x).Subtypes).ToList();
        var held = state.Player(me).Hand.Select(state.Object).Where(x => x is not null).Select(x => x.Card.Subtypes).ToList();
        return Enumerable.Range(0, options.Count)
            .OrderByDescending(i => mine.Count(x => x.Contains(options[i])) * 100 + held.Count(x => x.Contains(options[i])))
            .ThenBy(i => i).First();
    }

    int NameCard(GameState state, ChooseOne choose)
    {
        var me = choose.Player;
        var options = choose.Options;
        int? Index(string name) => options.IndexOf(name) is var i and >= 0 ? i : null;
        // A split or two-faced card is named by a face ("Fire", not "Fire // Ice"): the first of its names offered.
        int? IndexOf(CardDefinition card) => FaceNames(card).Select(Index).FirstOrDefault(i => i is not null);
        // "Choose a card name, then reveal a card at random from your hand. If that card has the chosen name, …" (Cursed Scroll):
        // the name most of its own hand has (Search named the opponent's Eldrazi Skyspawner with Covetous Dragon its only card).
        if (choose.NamingFor is { } scroll && (state.Object(scroll) ?? state.LastKnownOf(scroll)) is { } scrollObj
            && Characteristics.AbilitiesOf(state, scrollObj).Select(a => a switch { ActivatedAbility x => x.Effect, ZoneAbility z => z.Ability?.Effect, _ => null })
                .Any(e => e is not null && Restraint.RevealsOwnHandForName(e))
            && state.Player(me).Hand.Select(state.Object).Where(x => x is not null).GroupBy(x => x.Card.Name).OrderByDescending(g => g.Count())
                .Select(g => IndexOf(g.First().Card)).FirstOrDefault(i => i is not null) is { } fromHand)
            return fromHand;
        var target = state.Stack.Count > 0 && state.Stack[^1].Targets.FirstOrDefault(x => x.IsPlayer) is { IsPlayer: true } aimed
            ? aimed.Player.Value : state.OpponentsOf(me).FirstOrDefault(me);
        if (target == me)
        {
            var hand = state.Player(me).Hand.Select(state.Object).Where(x => x is not null).ToList();
            var lands = state.Battlefield.Count(x => x.Controller == me && x.Card.IsLand);
            if (hand.Where(x => x.Card.IsCreature && x.Card.ManaCost.ManaValue > lands + 1).OrderByDescending(x => x.Card.ManaCost.ManaValue)
                .Select(x => IndexOf(x.Card)).FirstOrDefault(i => i is not null) is { } wanted)
                return wanted;
            var held = hand.SelectMany(x => FaceNames(x.Card)).ToHashSet();
            var safe = Enumerable.Range(0, options.Count).Where(i => !held.Contains(options[i])).ToList();
            return safe.Count > 0 ? safe[_rng.Next(safe.Count)] : _rng.Next(options.Count);
        }
        // "Activated abilities of sources with the chosen name can't be activated" (Phyrexian Revoker, Pithing Needle): a card of
        // theirs with activated abilities, a planeswalker first, then the most abilities (Search named Blastoderm, which has none,
        // over Priest of Titania), ahead of a card known in their hand (it named Revolutionist, seen in hand, over a Food token).
        var needle = choose.NamingFor is { } needleId && (state.Object(needleId) ?? state.LastKnownOf(needleId)) is { } needling
            && needling.Card.Abilities.OfType<StaticAbility>().Any(a => a.Effect is CantBeActivated);
        // (Mana abilities don't count: the Needle doesn't stop them, and it named a Mountain.)
        int Stoppable(GameObject x) => Characteristics.AbilitiesOf(state, x).Count(a => a is LoyaltyAbility || a is ActivatedAbility or ZoneAbility
            && !MTGRulesIR.Lowering.NodeWalker.Nodes(a).Any(n => n is AddMana));
        if (needle
            && state.Objects.Values.Where(x => x.Controller == target && (!x.IsToken || x.Zone == Core.Zone.Battlefield) && !x.FaceDown && (x.Zone == Core.Zone.Battlefield || x.Zone == Core.Zone.Hand && x.IsKnownTo(me) || x.Zone == Core.Zone.Graveyard))
                .Select(x => (Card: x, Count: Stoppable(x)))
                .Where(x => x.Count > 0)
                .OrderByDescending(x => x.Card.Card.Types.Contains("Planeswalker")).ThenByDescending(x => x.Card.Zone == Core.Zone.Battlefield).ThenByDescending(x => x.Count)
                .Select(x => IndexOf(x.Card.Card)).FirstOrDefault(i => i is not null) is { } silenced)
            return silenced;
        if (!needle && state.Player(target).Hand.Select(state.Object).Where(x => x is not null && !x.Card.IsLand && x.IsKnownTo(me))
            .OrderByDescending(x => x.Card.ManaCost.ManaValue).Select(x => IndexOf(x.Card)).FirstOrDefault(i => i is not null) is { } known)
            return known;
        // Prefer an opponent's live creature on the battlefield (Runed Halo naming Benalish Marshal over a card in the graveyard or its own deck).
        // (For the Needle, nothing of theirs seen has an ability it stops: a guess, not a card it would do nothing to.)
        if (!needle && state.Battlefield.Where(x => x.Controller == target && !x.IsToken && !x.FaceDown && Characteristics.Of(state, x).IsCreature)
            .OrderByDescending(x => Characteristics.Of(state, x).Power).Select(x => IndexOf(x.Card)).FirstOrDefault(i => i is not null) is { } threat)
            return threat;
        if (!needle && state.Objects.Values.Where(x => x.Owner == target && !x.IsToken && !x.FaceDown && !x.Card.IsLand && x.Zone is Core.Zone.Battlefield or Core.Zone.Graveyard or Core.Zone.Exile or Core.Zone.Stack)
            .GroupBy(x => x.Card.Name).OrderByDescending(g => g.Count()).Select(g => IndexOf(g.First().Card)).FirstOrDefault(i => i is not null) is { } seen)
            return seen;
        // Nothing of theirs seen: a name that isn't only its own (Cabal Therapy naming its own Blastoderm finds nothing
        // unless they happen to play it too).
        var mine = state.Objects.Values.Where(x => x.Owner == me).SelectMany(x => FaceNames(x.Card)).ToHashSet();
        var theirs = state.Objects.Values.Where(x => x.Owner == target && !x.IsToken && (x.IsKnownTo(me) || x.Zone is not (Core.Zone.Hand or Core.Zone.Library or Core.Zone.Outside) && !x.FaceDown))
            .SelectMany(x => FaceNames(x.Card)).ToHashSet();
        var duds = needle ? state.Objects.Values.Where(x => x.Owner == target && Stoppable(x) == 0 && !x.FaceDown).SelectMany(x => FaceNames(x.Card)).ToHashSet() : [];
        var guesses = Enumerable.Range(0, options.Count).Where(i => (theirs.Contains(options[i]) || !mine.Contains(options[i])) && !duds.Contains(options[i])).ToList();
        if (guesses.Count == 0 && needle)
            guesses = Enumerable.Range(0, options.Count).Where(i => !duds.Contains(options[i])).ToList();
        return guesses.Count > 0 ? guesses[_rng.Next(guesses.Count)] : _rng.Next(options.Count);
    }

    /// <summary>
    /// The color to choose for protection from the chosen color (Reverent Mantra), as the spell or ability giving it
    /// resolves: the opponents' most relevant color. Their spells and abilities on the stack first, then their creatures in
    /// combat, their other permanents (creatures counting double), and their cards seen in graveyards and exile. Null when
    /// the resolving spell or ability gives no such protection, or none of their colors is offered.
    /// </summary>
    /// <summary>
    /// The color to choose when naming a color for a mana producer or similar card (Utopia Sprawl): the color with the
    /// most mana symbols across the player's own cards (hand weighted higher than library/battlefield), never an off-color.
    /// </summary>
    /// <summary>
    /// Choosing among costs in "Choose a cost to pay" (Torment of Scarabs: sacrifice a nonland permanent vs discard a card):
    /// prefer discarding when holding a redundant land or when sacrificing would take the player's last creature.
    /// </summary>
    static int CheapestCost(GameState state, ChooseOne cost)
    {
        var me = cost.Player;
        var discard = cost.Options.ToList().FindIndex(o => o.StartsWith("Discard", StringComparison.OrdinalIgnoreCase));
        var sacrifice = cost.Options.ToList().FindIndex(o => o.StartsWith("Sacrifice", StringComparison.OrdinalIgnoreCase));
        if (discard >= 0 && sacrifice >= 0)
        {
            var lands = state.Battlefield.Count(x => x.Controller == me && x.Card.IsLand);
            var hasSpareLand = lands >= 5 && state.Player(me).Hand.Select(state.Object).Any(x => x is { Card.IsLand: true });
            var creatures = state.Battlefield.Count(x => x.Controller == me && Characteristics.Of(state, x).IsCreature);
            if (hasSpareLand || creatures <= 1)
                return discard;
        }
        return 0;
    }

    static bool PreferLifeOverTorment(GameState state, PlayerId me)
    {
        if (state.Stack.Count == 0 || state.Player(me).Life < 10)
            return false;
        if (!state.Stack[^1].Effects.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).OfType<UnlessPaid>()
            .Any(u => u.Effect is LoseLife { Amount: Fixed { Value: <= 3 } } && u.Payment?.Cost is CostChoice))
            return false;
        var lands = state.Battlefield.Count(x => x.Controller == me && x.Card.IsLand);
        var hasSpareLand = lands >= 5 && state.Player(me).Hand.Select(state.Object).Any(x => x is { Card.IsLand: true });
        return !hasSpareLand;
    }

    static int DeckColor(GameState state, ChooseOne choose)
    {
        var me = choose.Player;
        var counts = new Dictionary<Color, int>();
        void Tally(CardDefinition card, int weight)
        {
            foreach (var (color, n) in card.ManaCost.Colored)
                counts[color] = counts.GetValueOrDefault(color) + n * weight;
        }
        var player = state.Player(me);
        foreach (var id in player.Hand)
            if (state.Object(id) is { } card) Tally(card.Card, 3);
        foreach (var obj in state.Battlefield.Where(x => x.Controller == me && !x.Card.IsLand))
            Tally(obj.Card, 1);
        foreach (var id in player.Library)
            if (state.Object(id) is { } card) Tally(card.Card, 1);
        return Enumerable.Range(0, choose.Options.Count)
            .OrderByDescending(i => Colors.OfName(choose.Options[i]) is { } c ? counts.GetValueOrDefault(c) : -1)
            .FirstOrDefault();
    }

    /// <summary>
    /// Choose X for a [-X] loyalty sweeper (Ugin, the Spirit Dragon): pick the highest mana value among opposing
    /// matching permanents rather than always maxing X and killing the planeswalker unnecessarily.
    /// </summary>
    static int ChooseX(GameState state, ChooseNumber number)
    {
        if (number.Source is { } sourceId && state.Object(sourceId) is { } walker
            && walker.Card.Abilities.OfType<LoyaltyAbility>().FirstOrDefault(a => a.Change is Negated { Of: Variable })
                is { Effect: Exile { Objects: ObjectSelector { Quantifier: Quantifier.Each, Filter: { } filter } } })
        {
            var withoutMv = filter with { With = filter.With?.Where(w => w is not CharacteristicBound { Characteristics: ["ManaValue"] }).ToList() };
            var maxOpposingMv = state.Battlefield
                .Where(x => x.Controller != number.Player && Filters.Matches(state, withoutMv, x, number.Player, sourceId))
                .Select(x => x.Card.ManaCost.ManaValue)
                .Where(mv => mv <= number.Max)
                .DefaultIfEmpty(number.Min)
                .Max();
            return Math.Clamp(maxOpposingMv, number.Min, number.Max);
        }
        // A creature land's own X (Lair of the Hydra's "{x}{g}: becomes an x/x"): the most paid without tapping the land itself,
        // which would leave a tapped creature that can't attack or block (Search animated a tapped 2/2 twice).
        if (number.Prompt == "Choose X" && number.Source is { } landId && state.Object(landId) is { Zone: Core.Zone.Battlefield, Tapped: false } land && land.Card.IsLand
            && land.Card.Abilities.OfType<ActivatedAbility>().FirstOrDefault(a => MTGRulesIR.Lowering.NodeWalker.Nodes(a.Effect).OfType<Animate>().Any(x => x.Objects is Self)
                && a.Costs.OfType<PayMana>().Any(m => ManaCost.Parse(string.Concat(m.Symbols)).X > 0)) is { } animating)
        {
            var price = ManaCost.Parse(string.Concat(animating.Costs.OfType<PayMana>().First().Symbols));
            var without = ManaPayment.MaxX(state.WithObject(land with { Tapped = true }), number.Player, price, new ManaPayment.Purpose(Activating: land, Ability: animating.Effect));
            return Math.Clamp(without, number.Min, number.Max);
        }
        // An X spell's X: the largest whose mana value a Chalice of the Void wouldn't counter as it's cast.
        if (number.Prompt == "Choose X" && number.Source is { } spellId && state.Object(spellId)?.Card.ManaCost is { X: > 0 } cost)
            for (var x = number.Max; x >= number.Min; x--)
                if (!Restraint.CountersManaValue(state, cost.ManaValue + cost.X * x))
                    return x;
        return number.Max;
    }

    static int? ShieldColor(GameState state, ChooseOne choose)
    {
        var me = choose.Player;
        if (state.Stack.Count == 0 || state.Stack[^1] is not { } resolving)
            return null;
        var rules = resolving.Effects.Cast<IrNode>();
        if (resolving.Source is { } from && state.Object(from) is { } source)
            rules = rules.Concat(source.Card.Abilities);
        if (!rules.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).OfType<KeywordInstance>()
            .Any(k => k.Keyword == "Protection" && k.Parameter?.Contains("chosen color", StringComparison.OrdinalIgnoreCase) == true))
            return null;
        var weights = new Dictionary<Color, double>();
        void Count(GameObject obj, double weight)
        {
            if (obj is null || obj.FaceDown)
                return;
            foreach (var color in obj.Zone == Core.Zone.Battlefield ? Characteristics.Of(state, obj).Colors : obj.Card.Colors)
                weights[color] = weights.GetValueOrDefault(color) + weight;
        }
        foreach (var item in state.Stack.Where(x => x.Controller != me))
            Count((item.Spell ?? item.Source) is { } id ? state.Object(id) : null, 100);
        foreach (var obj in state.Battlefield.Where(x => x.Controller != me && !x.Card.IsLand))
            Count(obj, obj.Attacking || obj.Blocking is not null ? 10 : Characteristics.Of(state, obj).IsCreature ? 2 : 1);
        foreach (var obj in state.Objects.Values.Where(x => x.Owner != me && !x.IsToken && x.Zone is Core.Zone.Graveyard or Core.Zone.Exile))
            Count(obj, 0.5);
        return Enumerable.Range(0, choose.Options.Count)
            .Select(i => (Index: i, Weight: Colors.OfName(choose.Options[i]) is { } c ? weights.GetValueOrDefault(c) : 0))
            .Where(x => x.Weight > 0).OrderByDescending(x => x.Weight).Select(x => (int?)x.Index).FirstOrDefault();
    }

    /// <summary>
    /// What to have protection from ("protection from artifacts or from the color of your choice", Apostle's Blessing): what the
    /// opponents' spells and abilities on the stack are, the latest first (a color of theirs, or artifacts for an artifact's);
    /// else the first option, the colors coming likeliest wanted first.
    /// </summary>
    static int GuardAgainst(GameState state, ChooseOne choose)
    {
        foreach (var item in state.Stack.Reverse().Where(x => x.Controller != choose.Player))
        {
            if ((item.Spell ?? item.Source) is not { } id || state.Object(id) is not { } from)
                continue;
            var traits = from.Zone == Core.Zone.Battlefield ? Characteristics.Of(state, from) : null;
            IEnumerable<Color> colors = traits is not null ? traits.Colors : from.Card.Colors;
            for (var i = 0; i < choose.Options.Count; i++)
                if (Colors.OfName(choose.Options[i]) is { } c && colors.Contains(c))
                    return i;
            if ((traits is not null ? traits.Types.Contains("Artifact") : from.Card.Types.Contains("Artifact")) && choose.Options.ToList().FindIndex(x => x.StartsWith("Artifact", StringComparison.OrdinalIgnoreCase)) is >= 0 and var artifacts)
                return artifacts;
        }
        return 0;
    }

    /// <summary>The names a card may be named by: its own, and for a split or two-faced card each face's ("Fire", "Ice").</summary>
    static IEnumerable<string> FaceNames(CardDefinition card)
    {
        yield return card.Name;
        if (card.Name.Contains(" // "))
            foreach (var face in card.Name.Split(" // "))
                yield return face;
        if (card.Back?.Name is { } back && back != card.Name)
            yield return back;
    }

    /// <summary>Whether the target is a creature in a fight this combat: blocking, or attacking and blocked (where a pump changes what dies).</summary>
    static bool Fighting(GameState state, TargetRef target) =>
        target.IsObject && state.Object(target.Object.Value) is { } obj
        && (obj.Blocking is not null || obj.Attacking && state.Battlefield.Any(x => x.Blocks(obj.Id)));

    /// <summary>What a target is worth to whoever has it: a creature by the evaluation, a land less than other permanents, a spell on the stack a little.</summary>
    /// <summary>The most mana one tap of a land's mana abilities makes ("add three mana of any one color": 3); 1 where it says no more.</summary>
    static int LandMana(IEnumerable<Ability> abilities)
    {
        static int Count(ManaOption option) => option switch
        {
            ManaChoice { Count: Fixed { Value: var n } } => n,
            ManaAmount { Symbols: var symbols, Count: null } => symbols.Count,
            ManaAmount { Symbols: var symbols, Count: Fixed { Value: var times } } => symbols.Count * times,
            _ => 1,
        };
        return abilities.OfType<ActivatedAbility>().Select(a => a.Effect).OfType<AddMana>().SelectMany(m => m.Options ?? []).Select(Count).DefaultIfEmpty(1).Max();
    }

    static double Worth(GameState state, TargetRef target, bool discarding = false)
    {
        if (target.IsPlayer)
            return 0;
        if (target.IsAbility)
            return 1;
        if (state.Object(target.Object.Value) is not { } obj)
            return 0;
        if (obj.Zone is not Core.Zone.Battlefield)
        {
            // A card: lands are worth least once there are plenty in play, the costliest spells least when mana is short.
            var lands = state.Battlefield.Count(x => x.Controller == obj.Owner && x.Card.IsLand);
            if (obj.Card.IsLand)
                return lands >= 5 ? 0.2 : 1.5;
            var cost = obj.Card.ManaCost.ManaValue;
            return discarding && cost > lands + 2 ? 0.3 : 1 + 0.1 * cost;
        }
        var traits = Characteristics.Of(state, obj);
        if (traits.IsCreature)
            return EvaluationTerms.CreatureValue(obj, traits);
        if (traits.Types.Contains("Land"))
        {
            var lands = state.Battlefield.Count(x => x.Controller == obj.Controller && x.Card.IsLand);
            // By the mana it makes: Lotus Field's three is kept over a Pathway's one (Search sacrificed both its Lotus Fields
            // to the second one's "sacrifice two lands").
            return (discarding && lands <= 5 ? 1.6 : 0.8) * LandMana(traits.Abilities);
        }
        var value = 1 + 0.25 * obj.Card.ManaCost.ManaValue;
        // Permanents that draw when put into a graveyard (Chromatic Star, Ichor Wellspring) are preferred sacrifice fodder.
        if (discarding && Characteristics.AbilitiesOf(state, obj).OfType<TriggeredAbility>().Any(t =>
            t.Trigger is ObjectEvent { Subject: Self, Events: var events } && events.Any(e => e is "Dies" or "PutIntoGraveyardFromBattlefield" or "LeavesTheBattlefield")
            && MTGRulesIR.Lowering.NodeWalker.Nodes(t.Effect).Any(n => n is Draw)))
            value -= 0.6;
        return value;
    }

    /// <summary>
    /// Separating cards into two piles for someone else to choose between (Fact or Fiction): whoever chooses takes the
    /// better pile, so the piles are made as even as can be, the most valuable card first and each next card onto the
    /// lighter pile. Not five cards against none, which hands over everything.
    /// </summary>
    public static IEnumerable<TargetRef> FirstPile(GameState state, ChooseTargets piles)
    {
        double first = 0, second = 0;
        var chosen = new List<TargetRef>();
        foreach (var card in piles.Candidates.OrderByDescending(x => Worth(state, x)))
        {
            var worth = Worth(state, card);
            if (chosen.Count == 0 || first <= second)
            {
                chosen.Add(card);
                first += worth;
            }
            else
                second += worth;
        }
        return chosen;
    }

    static bool Mine(GameState state, TargetRef target, PlayerId me) =>
        target.IsPlayer ? target.Player == me
        : target.IsAbility ? state.Stack.FirstOrDefault(x => x.Id == target.Ability)?.Controller == me
        : state.Object(target.Object.Value) is { } obj && (obj.Zone == Core.Zone.Battlefield || obj.Zone == Core.Zone.Stack ? obj.Controller == me : obj.Owner == me);

    /// <summary>
    /// What the chosen attackers attack: the defending player, except that where the attack isn't lethal on board, a
    /// planeswalker the attackers can bring to zero loyalty is attacked by the fewest of them that can (the smallest one
    /// that's enough alone, or the strongest few together). After the planeswalkers, a battle the attackers left over can
    /// defeat is attacked the same way, the one with the fewest defense counters first: a Siege of one's own, defeated,
    /// is cast transformed for free.
    /// </summary>
    public static DecisionResponse AtPlaneswalkers(GameState state, ChooseAttackers attackers, List<ObjectId> chosen)
    {
        var defender = attackers.Defenders.FirstOrDefault(x => x.IsPlayer);
        GameObject[] Attackable(string type) => attackers.Defenders.Where(x => x.IsObject && state.Object(x.Object.Value) is { } permanent && Characteristics.Of(state, permanent).Types.Contains(type))
            .Select(x => state.Object(x.Object.Value)).ToArray();
        var walkers = Attackable("Planeswalker").OrderByDescending(x => x.CountersOf("loyalty")).Select(x => (Permanent: x, Counters: x.CountersOf("loyalty")))
            .Concat(Attackable("Battle").Where(x => x.CountersOf(Game.DefenseCounter) > 0).OrderBy(x => x.CountersOf(Game.DefenseCounter)).Select(x => (Permanent: x, Counters: x.CountersOf(Game.DefenseCounter))))
            .DistinctBy(x => x.Permanent.Id).ToList();
        int Power(ObjectId id) => Math.Max(0, Characteristics.Of(state, state.Object(id)).Power);
        if (walkers.Count == 0 || attackers.LegalAttacks is not { } legal || !defender.IsPlayer
            || chosen.Sum(Power) >= state.Player(defender.Player.Value).Life)
            return DecisionResponse.Of(chosen);
        var free = chosen.ToList();
        List<(ObjectId, TargetRef)> attacks = [];
        foreach (var (walker, loyalty) in walkers)
        {
            var able = free.Where(id => legal.Contains((id, TargetRef.Of(walker.Id)))).OrderBy(Power).ToList();
            var one = able.FirstOrDefault(id => Power(id) >= loyalty);
            List<ObjectId> team = one != default ? [one] : [];
            if (team.Count == 0)
                foreach (var id in able.OrderByDescending(Power))
                {
                    team.Add(id);
                    if (team.Sum(Power) >= loyalty)
                        break;
                }
            if (team.Count == 0 || team.Sum(Power) < loyalty)
                continue;
            attacks.AddRange(team.Select(id => (id, TargetRef.Of(walker.Id))));
            free.RemoveAll(team.Contains);
        }
        // Even if no subset can finish off a planeswalker in one combat, chip loyalty off the highest-loyalty planeswalker
        // when the opponent is at comfortable life (e.g., knocking Garruk off ultimate loyalty).
        if (attacks.Count == 0 && free.Count > 0 && state.Player(defender.Player.Value).Life > 10
            && Attackable("Planeswalker").OrderByDescending(x => x.CountersOf("loyalty")).FirstOrDefault() is { } topWalker)
        {
            var chippers = free.Where(id => legal.Contains((id, TargetRef.Of(topWalker.Id)))).ToList();
            if (chippers.Count > 0)
            {
                attacks.AddRange(chippers.Select(id => (id, TargetRef.Of(topWalker.Id))));
                free.RemoveAll(chippers.Contains);
            }
        }
        return attacks.Count == 0 ? DecisionResponse.Of(chosen) : new DecisionResponse(Objects: free.ToImmutableList(), Attacks: attacks.ToImmutableList());
    }

    IEnumerable<ObjectId> Attack(GameState state, ChooseAttackers attackers)
    {
        var chosen = Attacking(state, attackers).ToImmutableHashSet();
        var kept = CombatPlans.KeepBlockers(state, attackers.Player, chosen);
        return attackers.Candidates.Where(kept.Contains).ToList();
    }

    IEnumerable<ObjectId> Attacking(GameState state, ChooseAttackers attackers)
    {
        var plan = CombatPlans.SensibleAttack(state, attackers.Player, attackers.Candidates, pairs, trades);
        // (What is borrowed for the turn is no loss.)
        if (borrows && Thefts.Borrowed(state, attackers.Player).Count > 0)
            plan = plan.Union(CombatPlans.Lent(state, attackers.Player).Where(attackers.Candidates.Contains));
        // Random extra attackers must still pass the search's combat checks (Innkeeper into Greasefang); and none beside an
        // attacker exalted rewards for attacking alone (Search's 0/1 Noble Hierarchs joined Qasali Pridemage's attack).
        if (plan.Count > 0 && state.Battlefield.Any(x => x.Controller == attackers.Player && Characteristics.Of(state, x).HasKeyword("Exalted")))
            return attackers.Candidates.Where(plan.Contains).ToList();
        List<ImmutableHashSet<ObjectId>> extras = null;
        return attackers.Candidates.Where(id => plan.Contains(id)
            || _rng.NextDouble() < extraAttackerChance && (extras ??= CombatPlans.Attacks(state, attackers.Player)).Any(p => p.Contains(id))).ToList();
    }

    ImmutableList<(ObjectId, ObjectId)> Block(GameState state, ChooseBlockers blockers)
    {
        var used = new HashSet<ObjectId>();
        return CombatPlans.Sensible(state, blockers.Player, pairs, both: trades, trades: trades).Where(x => blockers.LegalBlocks.Contains(x) && used.Add(x.Item1)).ToImmutableList();
    }
}
