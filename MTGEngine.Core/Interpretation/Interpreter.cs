namespace MTGEngine.Core;

/// <summary>
/// Executes rules-IR effects against a game. Each effect kind the engine understands becomes events; one it doesn't
/// is skipped with an <see cref="EffectSkipped"/> event, so a game always proceeds and the skips say what to build
/// next (see <see cref="InterpretReport"/> for the same question asked of the whole corpus).
/// </summary>
public static class Interpreter
{
    /// <summary>What a die showing its highest number is reported under, for "whenever you roll a die's highest natural result".</summary>
    public const string HighestNaturalResult = "Highest natural result";

    /// <summary>Bound while the last "may" was for the controller of a target that wasn't chosen: nobody did, and nobody "didn't".</summary>
    public const string NobodyAsked = "#nobodyAsked";

    /// <summary>What a player's own choice among options is recorded under, where each player makes one.</summary>
    public static string OptionOf(PlayerId player) => $"Option:{player.Value}";

    /// <summary>
    /// Runs steps in order, and runs them all again for each "repeat this process" they ask for (at most fifty passes). Only
    /// the outermost run repeats: a repeat inside a nested sequence means the whole process.
    /// </summary>
    /// <summary>Whether a step opens with "if you do", "if you don't" or "if you can't": it asks whether the step before it was done.</summary>
    static bool AsksWhetherDone(Effect step) =>
        step is Conditional { If: { } asked } && MTGRulesIR.Lowering.NodeWalker.Nodes(asked).Any(x => x is OutcomeCondition { Result: "Did" or "DidNot" or "Cannot" }
            // "If you don't put it onto the battlefield, …" (The Creation of Avacyn).
            or Did { Effect: ChangeZone { To.Zone: nameof(Zone.Battlefield) } })
        // "Remove that many +1/+1 counters from it. When one or more counters are removed this way, …": a reflexive trigger
        // after something done without a choice asks whether that was done.
        || step is WhenDone
        // "When you do, …, where x is the amassed army's power": the same question inside what defines x.
        || step is LetVariable { Effect: { } defined } && AsksWhetherDone(defined)
        // "Shuffle a card from your hand into your library. If you do, draw two cards at the beginning of the next turn's
        // upkeep" (Lat-Nam's Legacy): asked as the delayed trigger is set up.
        || step is Delayed { Effect: Conditional { If: OutcomeCondition { Result: "Did" } } };

    /// <summary>Whether step <paramref name="index"/> is "prevent x of that damage" right after the damage it speaks of.</summary>
    public static bool PreventsOfThatDamage(IReadOnlyList<Effect> steps, int index) =>
        index > 0 && index < steps.Count && steps[index - 1] is DealDamage
        && steps[index] is PreventDamage { To: null, Source: null, Duration: null, Divided: false, ToAndBy: false, Amount: not (null or Special) };

    /// <summary>Whether step <paramref name="index"/> is "the damage can't be prevented" right after the damage it speaks of.</summary>
    static bool CantPreventThatDamage(IReadOnlyList<Effect> steps, int index) =>
        index > 0 && index < steps.Count && steps[index - 1] is DealDamage && steps[index] is DamageCantBePrevented { Which: "The", Source: null, Duration: null };

    /// <summary>
    /// Damage with "prevent x of that damage" on it: a shield of x made just before it is dealt and gone once it has been,
    /// so it stops x of that damage and of nothing else (and none of it where damage can't be prevented).
    /// </summary>
    static EffectContext DealWithPrevention(DealDamage dealt, PreventDamage rider, EffectContext ctx)
    {
        var game = ctx.Game;
        var amount = Quantities.Evaluate(rider.Amount, ctx) ?? 0;
        if (amount <= 0)
            return Execute(dealt, ctx);
        var id = game.State.NextShieldId;
        game.Emit(new ShieldCreated(new PreventionShield(0, ctx.Controller, ctx.Source, amount, false, null, null, null, null, game.State.Turn)));
        try
        {
            return Execute(dealt, ctx);
        }
        finally
        {
            game.Emit(new ShieldUsed(id, int.MaxValue));
        }
    }

    /// <summary>
    /// Whether step <paramref name="index"/> is "excess damage is dealt to that creature's controller instead" right after
    /// the damage it speaks of, perhaps under a condition ("if the creature you control has trample, excess damage is …").
    /// </summary>
    static bool ExcessInstead(IReadOnlyList<Effect> steps, int index, out Condition condition)
    {
        condition = null;
        if (index <= 0 || index >= steps.Count || steps[index - 1] is not DealDamage)
            return false;
        var step = steps[index];
        if (step is Conditional { Else: null, If: var given, Then: var then })
        {
            condition = given;
            step = then;
        }
        return step is DealDamage { Portions: [{ Amount: AmountThisWay { Kind: "ExcessDamage" }, To: PlayerSelector { Kind: PlayerKind.ControllerOf } }] };
    }

    /// <summary>The excess damage (rule 120.4a) dealt to <paramref name="target"/> in what the game logged from <paramref name="mark"/> on.</summary>
    static int ExcessSince(Game game, int mark, TargetRef target)
    {
        var excess = 0;
        for (var i = mark; i < game.Log.Count; i++)
            if (game.Log[i] is DamageDealt dealt && dealt.Target == target)
                excess += dealt.Excess;
        return excess;
    }

    /// <summary>
    /// Damage whose excess goes to the controller of what it's dealt to instead (rule 120.4a): a creature is dealt what's
    /// lethal to it and its controller the rest, in one damage event (<see cref="Game.ExcessToController"/>).
    /// </summary>
    static EffectContext DealWithExcessInstead(DealDamage dealt, Condition condition, EffectContext ctx)
    {
        var game = ctx.Game;
        if (condition is not null && Conditions.Evaluate(condition, ctx) != true)
            return Execute(dealt, ctx);
        var outer = game.ExcessToController;
        game.ExcessToController = true;
        try { return Execute(dealt, ctx); }
        finally { game.ExcessToController = outer; }
    }

    /// <summary>"Attach an equipment that was attached to {this} to that creature", "attach any number of equipment you control to …" (Ardenn): those chosen; else all that are named.</summary>
    static ImmutableList<ObjectId> ToAttach(Selector what, EffectContext ctx) =>
        what is ObjectSelector { Quantifier: Quantifier.Any or Quantifier.Count } ? Resolver.ForEffect(what, ctx) : Resolver.Objects(what, ctx);

    /// <summary>
    /// One step of a sequence. "Sacrifice it. If you do, …", "discard a card. If you do, draw a card": where the next
    /// step asks whether this one was done and this one is no choice or payment (which answer for themselves), it
    /// was done if it did anything.
    /// </summary>
    /// <summary>
    /// "Look at the top card of your library. … put it into your hand" with no cards in that library: "it" is no card, not what "it" was before
    /// (Wickerfolk Thresher, attacking, was returned to its owner's hand). "Target opponent reveals that many cards from their hand. You choose one of
    /// them and exile it" with none revealed: none of them (Vizkopa Confessor exiled itself).
    /// </summary>
    static EffectContext NoneFound(Selector what, EffectContext ctx) =>
        what is ObjectSelector { Filter.Zone.Zone: nameof(Zone.Library) } or ObjectSelector { Filter.Zone.Zone: nameof(Zone.Hand), Quantifier: Quantifier.Count } ? ctx with { Last = [], Affected = [], LastAmount = 0 } : ctx;

    static bool OfTheSacrifice(IrNode node) => node is ObjectSelector { Quantifier: Quantifier.Those, Filter.Qualifiers: { } said } && said.Any(q => q.Quality == "SacrificedThisWay");

    static bool PutThereThisWay(IrNode node) => node is CountOf { Of: ObjectSelector { Quantifier: Quantifier.Those, Filter.Qualifiers: { } said } } && said.Any(q => q.Quality is "PutIntoAGraveyardThisWay");

    /// <summary>"For each creature returned to your hand this way": what a step before moved, tokens among them, wherever it is by then.</summary>
    static bool ReturnedThisWay(IrNode node) => node is CountOf { Of: ObjectSelector { Quantifier: Quantifier.Those, Filter.Qualifiers: { } said } } && said.Any(q => q.Quality == "ReturnedThisWay");

    /// <summary>The number put into a graveyard "this way" as it is now, in what happens later; what puts them there itself later counts its own then (Glimpse the Impossible).</summary>
    static Effect AsManyAsWerePut(Effect later, EffectContext ctx) =>
        MTGRulesIR.Lowering.NodeWalker.Nodes(later) is var nodes && nodes.Any(PutThereThisWay) && !nodes.Any(x => x is ChangeZone or Mill or MTGRulesIR.Model.Destroy or MTGRulesIR.Model.Sacrifice)
            ? (Effect)MTGRulesIR.Lowering.SelfReferenceRepair.Rewrite(later, node => PutThereThisWay(node) ? new Fixed(Quantities.Evaluate((Quantity)node, ctx) ?? 0) : node)
        // The number returned "this way", fixed as they are: they may be cast again, or be tokens and gone, by the time it's used (The Eagles Are Coming!).
        : nodes.Any(ReturnedThisWay) && (ctx.Affected ?? ctx.Last) is { } returned
            ? (Effect)MTGRulesIR.Lowering.SelfReferenceRepair.Rewrite(later, node => ReturnedThisWay(node) ? new Fixed(returned.Count) : node) : later;

    /// <summary>The binding under which a step's result is kept for a later "… this way" of its verb.</summary>
    internal static string ThisWayKey(string quality) => "#this-way:" + quality;

    /// <summary>The binding under which the copies the last "copy that spell" made are kept, for "the copy" after another step.</summary>
    internal const string CopiesMade = "#copies";

    /// <summary>Which "… this way" a step's verb answers: exiling, revealing, sacrificing, discarding, milling, destroying.</summary>
    static string ThisWayOf(Effect step) => step switch
    {
        Exile => "ExiledThisWay",
        Reveal => "RevealedThisWay",
        Sacrifice => "SacrificedThisWay",
        Discard => "DiscardedThisWay",
        Mill => "MilledThisWay",
        Destroy => "DestroyedThisWay",
        Tap => "TappedThisWay",
        // "Put that pile into your hand and the other into your graveyard. Create a … token, then … for each card put into your graveyard this way".
        ChangeZone { Objects: ObjectSelector { Quantifier: Quantifier.Rest }, To.Zone: nameof(Zone.Graveyard) } => "PutIntoAGraveyardThisWay",
        // "Search its controller's graveyard, hand, and library for any number of cards … and exile them" (The End).
        SearchLibrary { Ending: Exile } => "ExiledThisWay",
        // "Each player exiles all cards from their hand …": what they all did (Magus of the Jar gave back the cards discarded instead).
        PlayerDoes { Effect: { } theirs } => ThisWayOf(theirs),
        _ => null,
    };

    static EffectContext ExecuteStep(IReadOnlyList<Effect> steps, int index, EffectContext ctx)
    {
        var done = ExecuteStepOnly(steps, index, ctx);
        // "Then puts all cards they exiled this way onto the battlefield", "then does the same for enchantment cards revealed this
        // way": what the last step of that verb did, though another step came between.
        // ("You may discard a card": the discard, when it was taken up; one asked of each player keeps its own, below.)
        var verb = steps[index] is Optional { Effect: var offered } && ctx.Game?.LastOptionalTaken == true && ctx.Game.LastOptionalTakers is null ? offered : steps[index];
        if (ThisWayOf(verb) is { } way && done.Affected is { } affected)
            done = done with { Bindings = new Dictionary<string, ImmutableList<TargetRef>>(done.Binds) { [ThisWayKey(way)] = affected } };
        // "You may reveal that card. If an instant or sorcery card is revealed this way, …" (Delver of Secrets): none is, where it was declined.
        if (steps[index] is Optional { Effect: Reveal } && ctx.Game?.LastOptionalTaken == false)
            done = done with { Bindings = new Dictionary<string, ImmutableList<TargetRef>>(done.Binds) { [RevealedThisWay] = [] } };
        return done;
    }

    static EffectContext ExecuteStepOnly(IReadOnlyList<Effect> steps, int index, EffectContext ctx)
    {
        var game = ctx.Game;
        ctx = ThoseCards.Before(steps, index, ctx);
        var step = steps[index];
        // "… repeat this process once. If you search your library this way, shuffle" (Claim Jumper): said after it all, and done once.
        if (index > 0 && game is { RepeatsRemaining: > 0 } && step is Conditional { If: Happened { Span: "ThisWay", Event: PlayerAction { Action: "SearchedLibrary" } }, Then: Shuffle, Else: null })
            return ctx;
        // "This aura deals 2 damage to that player. Prevent x of that damage, where x is the amount of mana that player
        // paid this way": the damage dealt with a shield of x on it, the prevention step then done with.
        if (game is not null && PreventsOfThatDamage(steps, index + 1))
            return DealWithPrevention((DealDamage)step, (PreventDamage)steps[index + 1], ctx);
        if (game is not null && PreventsOfThatDamage(steps, index))
            return ctx;
        if (game is not null && ExcessInstead(steps, index + 1, out var excessIf))
            return DealWithExcessInstead((DealDamage)step, excessIf, ctx);
        if (game is not null && ExcessInstead(steps, index, out _))
            return ctx;
        // "It deals an amount of damage of your choice to you and target creature. The damage can't be prevented": the rule
        // holds while that damage is dealt (Game.Unpreventable), and is then done with.
        if (game is not null && CantPreventThatDamage(steps, index + 1))
        {
            var outer = game.TheDamageCantBePrevented;
            game.TheDamageCantBePrevented = ((DamageCantBePrevented)steps[index + 1], ctx.Controller, ctx.Source);
            try { return Execute(step, ctx); }
            finally { game.TheDamageCantBePrevented = outer; }
        }
        if (game is not null && CantPreventThatDamage(steps, index))
            return ctx;
        if (game is null || index + 1 >= steps.Count || !AsksWhetherDone(steps[index + 1]))
            return Execute(step, ctx);
        game.TimesDone = 1;
        var inner = step;
        // ("Instead return a creature card from your graveyard to the battlefield. If you can't, you lose the game", Out of the Tombs: what is done instead.)
        while (inner is LetVariable or Lasting or Instead)
            inner = inner switch { LetVariable let => let.Effect, Lasting lasting => lasting.Effect, _ => ((Instead)inner).Effect };
        switch (inner)
        {
            case Optional or PayCost or UnlessPaid or FlipCoin or WhenDone or OpaqueEffect or Delayed or BidLife or SecretNumbers:
                return Execute(step, ctx);
            // "If they do, … you may cast a spell from their hand. If they don't, …" (Kuroki, Thief of Talents): both ask about the one choice, not
            // the second about the choice within the first.
            case Conditional { If: OutcomeCondition { Result: "Did" } } when steps[index + 1] is Conditional { If: OutcomeCondition { Result: "DidNot" } }:
            {
                var (taken, taker) = (game.LastOptionalTaken, game.LastOptionalTaker);
                ctx = Execute(step, ctx);
                (game.LastOptionalTaken, game.LastOptionalTaker) = (taken, taker);
                return ctx;
            }
            case Conditional when AsksWhetherDone(inner):
                return Execute(step, ctx);
            // "You may put a creature card from among them onto the battlefield. Put the rest on the bottom. When a creature is put onto the
            // battlefield this way, …" (Vivien's Invocation): asks about the creature, and not about the rest.
            case ChangeZone { Objects: ObjectSelector { Quantifier: Quantifier.Rest } } when index > 0 && steps[index - 1] is Optional:
            {
                var (put, who) = (game.LastOptionalTaken, game.LastOptionalTaker);
                ctx = Execute(step, ctx);
                (game.LastOptionalTaken, game.LastOptionalTaker) = (put, who);
                return ctx;
            }
            // "You may sacrifice a Forest. If you sacrifice a snow Forest this way, …. If you don't sacrifice a Forest, …" (Gargantuan
            // Gorilla): the last asks about the Forest, and not whether what came of its being snow was done.
            case Conditional { If: Happened { Span: "ThisWay" }, Else: null } when index > 0 && steps[index - 1] is Optional && steps[index + 1] is Conditional { If: OutcomeCondition { Result: "DidNot" } }:
            {
                var (answered, by) = (game.LastOptionalTaken, game.LastOptionalTaker);
                ctx = Execute(step, ctx);
                (game.LastOptionalTaken, game.LastOptionalTaker) = (answered, by);
                return ctx;
            }
            // "If you have no cards in hand, you may sacrifice it. If you do, …": not done unless something within is.
            case Conditional or Sequence:
            {
                game.LastOptionalTaken = false;
                var logged = game.Log.Count;
                ctx = Execute(step, ctx);
                // "If there are three or more collection counters on it, sacrifice it. If you do, draw a card" (Charitable Levy): no
                // choice within to say so, it was done if anything was.
                if (inner is Conditional { Then: { } then } && !MTGRulesIR.Lowering.NodeWalker.Nodes(then, x => x is not Ability).Any(x => x is Optional or PayCost or UnlessPaid or FlipCoin or WhenDone or BidLife or SecretNumbers))
                    game.LastOptionalTaken = game.Log.Skip(logged).Any(x => x is not (EffectSkipped or MTGEngine.Core.ChoiceMade or ChoiceRecorded));
                return ctx;
            }
        }
        var before = game.Log.Count;
        var exileWanted = inner is Exile { Objects: ObjectSelector { Quantifier: Quantifier.Count, Count: { } exileCount, UpTo: false } }
            ? Quantities.Evaluate(exileCount, ctx) : null;
        // "Exile two cards from your graveyard. If you can't, …" (Egon, God of Death): with one there, it stays.
        if (exileWanted is > 1 && inner is Exile { Objects: ObjectSelector { Count: Fixed, Filter.Zone.Zone: nameof(Zone.Graveyard) } buried } && steps[index + 1] is Conditional { If: OutcomeCondition { Result: "Cannot" } }
            && Resolver.Objects(buried with { Quantifier = Quantifier.All, Count = null, Binding = null }, ctx).Count < exileWanted)
        {
            game.LastOptionalTaken = false;
            return ctx with { Affected = [], Last = [], LastAmount = 0 };
        }
        ctx = Execute(step, ctx);
        var did = false;
        for (var i = before; i < game.Log.Count && !did; i++)
            did = game.Log[i] is not (EffectSkipped or MTGEngine.Core.ChoiceMade or ChoiceRecorded);
        // "Choose a player at random. When you do, …" (Strax, Sontaran Nurse): the choice is what is done.
        if (inner is ChooseEffect { Kinds: ["RandomPlayer"] } && game.Log.Skip(before).Any(x => x is MTGEngine.Core.ChoiceMade))
            did = true;
        // "Roll a d20. When you do, …" (Ancient Brass Dragon): a roll leaves nothing in the log but its result.
        if (inner is RollDice)
            did = game.LastDice.Count > 0;
        // "Reveal any number of Dragon cards from your hand. When you do, …" (Invasion of Tarkir): none is a number too.
        if (inner is Reveal { What: ObjectSelector { Count: Special { Kind: "AnyNumber" } } } && steps[index + 1] is WhenDone)
            did = true;
        // "This creature's owner shuffles it into their library. If that player does, …" (Mirror-Mad Phantasm), dead by then: the library is
        // shuffled all the same, and the creature isn't in it.
        if (inner is ShuffleInto { Cards: Self } or PlayerDoes { Effect: ShuffleInto { Cards: Self } })
            did = ctx.LastAmount > 0;
        // "Sacrifice two Swamps. If you can't, …": with one there, it's sacrificed, and still the two weren't.
        if (inner is Sacrifice { Objects: ObjectSelector { Quantifier: Quantifier.Count, Count: Fixed { Value: > 1 } wanted, UpTo: false } } && ctx.LastAmount < wanted.Value)
            did = false;
        // "Draw four cards. When you do, …" (The Royal Scions): with three left to draw, the four weren't drawn.
        if (inner is Draw { Player: PlayerSelector { Kind: PlayerKind.You }, Count: Fixed { Value: > 1 } toDraw, UpTo: false } && ctx.LastAmount < toDraw.Value)
            did = false;
        // "Exile that many cards from your graveyard instead. If you can't, you lose the game" (Nefarious Lich).
        if (exileWanted is > 0 && (ctx.Affected?.Count ?? 0) < exileWanted)
            did = false;
        // "Turn this creature face up. If you can't, exile it" (Etrata, Deadly Fugitive): a cloaked instant or sorcery is revealed and stays face down.
        if (inner is TurnFace { Direction: "Up" or "FaceUp" } && ctx.Affected?.Any(x => x.IsObject && game.State.Object(x.Object.Value) is { Zone: Zone.Battlefield, FaceDown: true }) == true)
            did = false;
        game.LastOptionalTaken = did;
        // "Create a 2/1 token. When you do, …", "put a +1/+1 counter on it. When you do, …" with Doubling Season: once for each (Ajani,
        // Nacatl Pariah and Etched Slith by their rulings).
        if (did && steps[index + 1] is WhenDone { If: null })
            game.TimesDone = inner switch
            {
                CreateTokens { Count: null or Fixed } made => game.Log.Skip(before).OfType<ObjectCreated>().Count(x => x.Object.IsToken) / Math.Max(1, (made.Count as Fixed)?.Value ?? 1),
                PutCounters { Counters: { Kind: { } kind, Count: null or Fixed } put } => game.Log.Skip(before).OfType<CountersChanged>().Where(x => x.Kind == kind && x.Delta > 0).Sum(x => x.Delta) / Math.Max(1, (put.Count as Fixed)?.Value ?? 1),
                _ => 1,
            };
        return ctx;
    }

    public static EffectContext ExecuteSteps(IReadOnlyList<Effect> steps, EffectContext ctx)
    {
        var game = ctx.Game;
        if (game is null || game.ProcessDepth > 0)
        {
            if (game is not null)
                game.ProcessDepth++;
            try
            {
                for (var i = 0; i < steps.Count && !game.IsDecided; i++)
                    ctx = ExecuteStep(steps, i, ctx);
            }
            finally
            {
                if (game is not null)
                    game.ProcessDepth--;
            }
            return ctx;
        }
        game.ProcessDepth = 1;
        // (Who took up a choice is about this spell or ability's own steps, not an earlier one's.)
        game.LastOptionalTaker = null;
        // (Nor is a "when you do" that stands first, a cost's: Plumb the Forbidden's is a trigger of its being cast.)
        if (steps is [WhenDone, ..])
            game.LastOptionalTaken = false;
        try
        {
            game.RepeatsRemaining = 0;
            for (var pass = 0; pass < 50; pass++)
            {
                game.RepeatPass = pass;
                for (var i = 0; i < steps.Count && !game.IsDecided; i++)
                    ctx = ExecuteStep(steps, i, ctx);
                if (game.RepeatsRemaining <= 0)
                    break;
                game.RepeatsRemaining--;
            }
        }
        finally
        {
            game.ProcessDepth = 0;
            game.RepeatPass = 0;
            game.RepeatsRemaining = 0;
            foreach (var key in game.ProcessChoices.Keys.Where(x => x.Source == ctx.Source).ToList())
                game.ProcessChoices.Remove(key);
        }
        return ctx;
    }

    /// <summary>A zone an "exchange your … and …" names: a hand, a graveyard or a library.</summary>
    public static Zone? ExchangedZone(string name) =>
        name switch { "Hand" => Zone.Hand, "Graveyard" => Zone.Graveyard, "Library" => Zone.Library, _ => null };

    /// <summary>The choice kind "a number in the range, at random" (Haktos the Unscarred), recorded as the number chosen.</summary>
    public const string RandomNumber = "RandomNumber";

    /// <summary>
    /// <paramref name="effect"/> with each reference bound now to objects (a target or choice of the resolving spell) fixed to them, for an
    /// effect set up to apply after the bindings are gone (PinnedObjects).
    /// </summary>
    static T Pinned<T>(T effect, EffectContext ctx) where T : IrNode =>
        (T)MTGRulesIR.Lowering.SelfReferenceRepair.Rewrite(effect, x => x is Reference { Binding: { } binding } && ctx.Binds.TryGetValue(binding, out var bound) && bound.Any(y => y.IsObject)
            ? new PinnedObjects(bound.Where(y => y.IsObject).Select(y => y.Object.Value).ToImmutableList())
            : x);

    /// <summary>For an effect moving a counted few ("put one of them into your hand", "exile one of them"), where they go, for its choice's prompt.</summary>
    static string MovesSome(Effect effect) => effect switch
    {
        ChangeZone { Objects: ObjectSelector { Quantifier: Quantifier.Count }, To.Zone: var to } move => to switch
        {
            "Hand" => "to put into your hand",
            "Library" => move.To.Position == "Bottom" ? "to put on the bottom of your library" : "to put into your library",
            "Graveyard" => "to put into your graveyard",
            "Battlefield" => "to put onto the battlefield",
            "Exile" => "to exile",
            _ => null,
        },
        Exile { Objects: ObjectSelector { Quantifier: Quantifier.Count } } => "to exile",
        // "Untap up to two lands" (Snap): said, so a player (and the bot) knows what the choice is for.
        Untap { Objects: ObjectSelector { Quantifier: Quantifier.Count } } => "to untap",
        Tap { Objects: ObjectSelector { Quantifier: Quantifier.Count } } => "to tap",
        // "Each player chooses a number of lands they control equal to …, then sacrifices the rest" (Balance): what's chosen stays.
        Sequence { Steps: [ChooseEffect, var then] } when MTGRulesIR.Lowering.NodeWalker.Nodes(then).Any(x => x is ObjectSelector { Quantifier: Quantifier.Rest }) => "to keep",
        _ => null,
    };

    /// <summary>What one player chose where each of several chose, kept under the choice's binding with this after it.</summary>
    static string ChoiceOf(PlayerId player) => $"@{player.Value}";

    public static EffectContext Execute(Effect effect, EffectContext ctx)
    {
        // Steps leave what they found under bindings ("the rest" after "put one of them into your hand"), so there's always somewhere to put it.
        if (ctx.Bindings is null)
            ctx = ctx with { Bindings = new Dictionary<string, ImmutableList<TargetRef>>() };
        if (EachPlayersOwn(effect, ctx) is { } each)
            return each;
        if (EachUnnamedPlayer(effect, ctx) is { } unnamed)
            return unnamed;
        // Whoever carries the effect out puts the counters it puts, and the tokens one effect creates are one event.
        EffectContext result;
        var placing = ctx.Game?.CounterPlacer;
        var choosingFor = ctx.Game?.ChoosingFor;
        if (ctx.Game is { } under)
        {
            under.CounterPlacer = ctx.Acting ?? ctx.Controller;
            if (MovesSome(effect) is { } purpose)
                under.ChoosingFor = purpose;
            if (effect is CreateTokens)
                under.BeginTokenBatch();
        }
        try
        {
            result = Run(effect, ctx);
        }
        finally
        {
            if (ctx.Game is { } done)
            {
                done.CounterPlacer = placing;
                done.ChoosingFor = choosingFor;
                if (effect is CreateTokens)
                    done.EndTokenBatch();
            }
        }
        // "Exile them at end of combat" is said of the tokens a replacement added to them too (the rulings of Quina and Chatterfang).
        if (effect is CreateTokens && ctx.Game is { AddedTokens: { Count: > 0 } further } && result.Last is { Count: > 0 } created)
            result = result with { Last = created.AddRange(further.Except(created)), Affected = (result.Affected ?? created).AddRange(further.Except(result.Affected ?? created)) };
        // "Put one of them into your hand, put one of them on the bottom of your library, and exile one of them": a counted take
        // from among "them" leaves the rest of them for the next one; any other step ends the chain. ("You may put one of them …": what
        // is offered has seen to it.)
        if (effect is not (null or Sequence or Optional))
        {
            var counted = effect.GetType().GetProperty("Objects")?.GetValue(effect) is ObjectSelector { Quantifier: Quantifier.Count, Filter.With: { } takenWith }
                && takenWith.OfType<Related>().Any(x => x is { Relation: Relation.Among, To: Reference { Text: "them" or "those cards" } });
            if (!counted)
                result = result with { AmongLeft = null };
            else
            {
                var pile = ctx.AmongLeft ?? (ctx.Affected ?? ctx.Last ?? []);
                var gone = (result.Affected ?? result.Last ?? []).ToHashSet();
                result = result with { AmongLeft = pile.Where(x => !gone.Contains(x)).ToImmutableList() };
            }
        }
        // "Sacrifice a creature. … damage equal to that creature's power": what a step chose (not a target, which is
        // known already) is what later references to its binding mean.
        if (effect is not (null or Sequence or Conditional or Optional) && ChosenBinding(effect) is { } binding && !result.Binds.ContainsKey(binding)
            && (result.Affected is { Count: > 0 } ? result.Affected : result.Last) is { Count: > 0 } chosen && !ReferenceEquals(chosen, ctx.Last) && !ReferenceEquals(chosen, ctx.Affected))
            result.Binds[binding] = chosen;
        // "Exile a nonland card from among them, then put the rest into your hand": the rest is what was among them and wasn't taken.
        // "Reveal cards until you reveal x permanent cards. Put any number of those permanent cards onto the battlefield, then put the
        // rest of the revealed cards on the bottom": what wasn't taken from among them joins the rest the reveal left.
        var earlierRest = result.Rest is { } kept && ReferenceEquals(kept, ctx.Rest) ? kept : null;
        if ((result.Rest is null || earlierRest is not null) && effect?.GetType().GetProperty("Objects")?.GetValue(effect) is ObjectSelector { Filter.With: { } with }
            && with.OfType<Related>().FirstOrDefault(x => x.Relation == Relation.Among) is { } among)
        {
            // (Cards, that is: inside "if you would draw a card, instead look at the top three", "them" isn't the player who would have drawn.)
            var pool = Resolver.Targets(among.To, ctx).Where(x => x.IsObject).ToImmutableList() is { Count: > 0 } named ? Resolver.LookedAtBefore(among.To, [.. named.Select(x => x.Object.Value)], ctx) ?? named : ctx.Affected ?? ctx.Last ?? [];
            var taken = (result.Affected ?? result.Last ?? []).ToHashSet();
            if (pool.Count > 0 && !ReferenceEquals(result.Affected ?? result.Last, ctx.Affected ?? ctx.Last))
                result = result with { Rest = (earlierRest ?? []).Concat(pool).Where(x => !taken.Contains(x)).Distinct().ToImmutableList() };
        }
        return result;
    }

    /// <summary>
    /// "Each player loses 1 life for each creature they control", "each opponent discards a card for each …": done by
    /// each of the players in turn, with "they" meaning that player, when the amount counts something of theirs.
    /// </summary>
    static EffectContext EachPlayersOwn(Effect effect, EffectContext ctx)
    {
        if (effect is null or ForEachOf)
            return null;
        var type = effect.GetType();
        if (type.GetProperty("Player") is not { CanWrite: true } player || player.GetValue(effect) is not PlayerSelector { Kind: PlayerKind.EachPlayer or PlayerKind.EachOpponent or PlayerKind.YourOpponents or PlayerKind.Players } each)
            return null;
        if (!new[] { "Amount", "Count" }.Any(name => type.GetProperty(name)?.GetValue(effect) is Quantity amount && MentionsThatPlayer(amount)))
            return null;
        var single = (Effect)type.GetMethod("<Clone>$")!.Invoke(effect, null);
        player.SetValue(single, new PlayerSelector(PlayerKind.ThatPlayer));
        foreach (var one in Resolver.Players(each, ctx).ToList())
            Execute(single, ctx with { Last = [TargetRef.Of(one)], Acting = one });
        return ctx;
    }

    /// <summary>
    /// "Each player returns a creature they control to its owner's hand", "each player exiles two cards from their
    /// hand" lowered without their "each player": objects of a "they" / "their" no one is named for are each player's,
    /// in turn.
    /// </summary>
    static EffectContext EachUnnamedPlayer(Effect effect, EffectContext ctx)
    {
        if (effect?.GetType().GetProperty("Objects")?.GetValue(effect) is not ObjectSelector { Filter: { } filter })
            return null;
        // "Each player sacrifices a third of the lands they control" (Pox): the effect goes through each player itself; once
        // here as well ran it twice.
        if (effect.GetType().GetProperty("Player")?.GetValue(effect) is PlayerSelector { Kind: PlayerKind.EachPlayer or PlayerKind.EachOpponent or PlayerKind.Players })
            return null;
        var owner = filter.Zone?.Owner;
        var controller = filter.Controller?.Player;
        if (!(owner is not null && MentionsThatPlayer(owner) || controller is not null && MentionsThatPlayer(controller)))
            return null;
        if (Resolver.Players(new PlayerSelector(PlayerKind.ThatPlayer), ctx).Count > 0)
            return null;
        List<TargetRef> affected = [];
        foreach (var player in ctx.State.TurnOrderFrom(ctx.Controller).ToList())
        {
            var result = Execute(effect, ctx with { Last = [TargetRef.Of(player)], Acting = player });
            affected.AddRange(result.Affected ?? []);
        }
        return ctx with { Affected = affected.ToImmutableList(), Last = affected.ToImmutableList() };
    }

    /// <summary>"A creature card from among them", "a creature card and/or a land card from among them".</summary>
    static bool FromAmongThem(Selector cards) =>
        cards is ObjectSelector { Filter.With: { } with } ? with.Any(x => x is Related { Relation: Relation.Among }) : cards is Union { Members: { Count: > 0 } members } && members.All(FromAmongThem);

    /// <summary>Whether a quantity counts something of "that player" / "they" ("the number of lands they control").</summary>
    static bool MentionsThatPlayer(IrNode node) =>
        node is not null && MTGRulesIR.Lowering.NodeWalker.Nodes(node).Any(x => x is PlayerSelector { Kind: PlayerKind.ThatPlayer } or Reference { Binding: null, Text: "they" or "their" or "them" or "that player" });

    /// <summary>The binding of the objects an effect chooses itself ("sacrifice a creature", "exile a card from your hand"), if it has one.</summary>
    /// <remarks>"Reveal cards … until you reveal x nonland cards. … from among the revealed cards": a binding on the cards
    /// wanted names all the cards revealed (what the step affected).</remarks>
    static string ChosenBinding(Effect effect) =>
        effect is RevealUntil { Until: PlayerAction { What: ObjectSelector { Binding: { } revealed } } } ? revealed :
        effect.GetType().GetProperty("Objects")?.GetValue(effect) is ObjectSelector { Binding: { } binding, Quantifier: not Quantifier.Target } ? binding : null;

    static EffectContext Run(Effect effect, EffectContext ctx)
    {
        var game = ctx.Game;
        var state = ctx.State;

        switch (effect)
        {
            case null:
                return ctx;

            // "Target player draws x cards, {this} deals x damage to any target, and you gain x life, where x is …": the
            // "where x is" lowered around the last step defines x for the steps before it too.
            case Sequence sequence when sequence.Steps.Select((step, i) => (step, i)).FirstOrDefault(x => x.i > 0 && x.step is LetVariable { Name: "X" or "x" }) is ({ } found, var at)
                && sequence.Steps.Take(at).Any(step => MTGRulesIR.Lowering.NodeWalker.Nodes(step).Any(n => n is Variable { Name: "X" or "x" })):
            {
                var let = (LetVariable)found;
                if (Quantities.Evaluate(let.Definition, ctx) is not { } x)
                    return Skipped(game, let, "variable definition", ctx);
                var withX = ctx with { X = x };
                foreach (var step in sequence.Steps.Select(s => ReferenceEquals(s, found) ? let.Effect : s))
                    withX = Execute(step, withX);
                return withX with { X = ctx.X };
            }

            // "Each planeswalker you control becomes a 4/4 red Dragon creature and gains flying" (Sarkhan the Masterless): the same ones
            // gain it, though they are no planeswalkers any more by then.
            case Sequence { Steps: [Animate { Objects: ObjectSelector { Quantifier: Quantifier.Each or Quantifier.All, Binding: { } named } those, InAddition: false } becoming, Pump { Objects: ObjectSelector { Binding: var same } } gaining, ..] } together when same == named:
            {
                var pinned = new PinnedTargets(Resolver.Objects(those, ctx).Select(TargetRef.Of).ToImmutableList());
                return Execute(together with { Steps = [becoming with { Objects = pinned }, gaining with { Objects = pinned }, .. together.Steps.Skip(2)] }, ctx);
            }

            case Sequence sequence:
                return ExecuteSteps(CarryBuffDuration(FoldBareSearch(sequence.Steps)), ctx);

            // "Repeat this process" (once more, when the condition it sits in held), "repeat this process six more times": asks the outermost run for more passes.
            // "You may repeat this process any number of times" is one more each time it's taken up; "repeat this process once" is one, said the first time through.
            // "Creatures you control gain flying until end of turn if a creature you control has flying. The same is true for … landwalk,
            // protection, …" (Concerted Effort): whatever of these there is now, with its quality ("protection from artifacts").
            case SharesKeywords { Duration: { } lasting } shared:
            {
                var names = Resolver.Objects(shared.From, ctx).Select(state.Object).Where(x => x is not null).SelectMany(x => Characteristics.Of(state, x).Keywords)
                    .Where(k => shared.Keywords.Any(wanted => k == wanted || wanted == "Landwalk" && k.EndsWith("walk", StringComparison.Ordinal) || wanted == "Protection" && k.StartsWith(Keywords.ProtectionFrom, StringComparison.Ordinal)))
                    .Distinct().Order(StringComparer.Ordinal).ToList();
                return names.Count == 0 ? ctx : Execute(new Pump(shared.Objects, Keywords: names.Select(x => new KeywordInstance(x)).ToList(), Duration: lasting), ctx);
            }

            case Repeat { ForEach: null } repeat:
                if (repeat.Times is null or Special { Kind: "AnyNumberOfTimes" or "AsManyTimesAsChosen" })
                    game.RepeatsRemaining += 1;
                else if (game.RepeatPass == 0)
                    game.RepeatsRemaining += repeat.Times is Special { Kind: "Once" } ? 1 : Quantities.Evaluate(repeat.Times, ctx) ?? 0;
                return ctx;

            // "Whenever a spell you control deals damage to an opponent, you may pay {r}": the one who may is the one who pays, not the
            // player the trigger is about.
            case Optional { Chooser: PlayerSelector { Kind: PlayerKind.You } chooser, Effect: PayCost { Player: null } unnamed } youMay:
                return Execute(youMay with { Effect = unnamed with { Player = chooser } }, ctx);

            // "You may activate the loyalty abilities of planeswalkers you control twice this turn rather than only once": the
            // rule, held for the turn by the card that says it (Game.LoyaltyActivationsAllowed).
            case Optional { Effect: ActivateTwice { Duration: ThisTurn } twice } when Game.TwiceRead(twice) && ctx.Source is { } twiceCard:
                game.Emit(new TemporaryEffectAdded(new TemporaryEffect(twiceCard, 0, 0, [], state.Turn, Abilities: [new StaticAbility(twice with { Duration = null })], WhileController: ctx.Controller, Standing: true)));
                return ctx;

            // "You may cast spells from your hand this turn without paying their mana costs" (Yusri): the permission a permanent would
            // give, held for the turn, for cards drawn later too (Game.FreeCastGrant).
            case Optional { Effect: PlayCard { Free: true, From: "Hand", Duration: ThisTurn, Card: ObjectSelector { Quantifier: Quantifier.All } } free } offered when ctx.Source is { } freeing:
                game.Emit(new TemporaryEffectAdded(new TemporaryEffect(freeing, 0, 0, [], state.Turn, Abilities: [new EffectLine(offered with { Effect = free with { Duration = null } })], WhileController: ctx.Controller, Standing: true)));
                return ctx;

            // "Each player may put an artifact, creature, enchantment, or land card from their hand onto the battlefield": each in turn, for themselves.
            // "Each player may play the cards they exiled this way": a permission each of them holds, not a choice made now.
            case Optional { Chooser: PlayerSelector { Kind: PlayerKind.EachPlayer }, Effect: PlayCard { Player: PlayerSelector { Kind: PlayerKind.EachPlayer or PlayerKind.Players }, Free: false } permission }:
                return Execute(permission, ctx);

            // "During any turn you attacked with a rogue, you may cast that card" (Robber of the Rich): a lasting permission to cast,
            // not a choice made now (the trigger asked "You may: …" twice and granted it either way).
            // (Nor "and you may spend mana as though it were mana of any color to cast that spell": the same permission's terms.)
            // (Nor "you may play it without paying its mana cost for as long as it remains exiled", Spelljack.)
            case Optional { Effect: PlayCard { Duration: While { Condition: Did { Effect: Remains } }, Free: true } remaining }:
                return Execute(remaining, ctx);
            case Optional { Effect: PlayCard { Duration: not null, Free: false } or RiddenPlay { Play: { Duration: not null, Free: false } } or SpendManaAsThough
                // "You may cast spells from your graveyard this turn" (Forgotten Cellar): not asked either ("You may: MayPlayFrom").
                or MayPlayFrom { Duration: not null, Free: false } or RiddenPlayFrom { Play: { Duration: not null, Free: false } } } lasting:
                return Execute(lasting.Effect, ctx);

            // "Each player may put an artifact, creature, enchantment, or land card from their hand onto the battlefield" (Show and
            // Tell): each chooses in turn order from the active player (101.4), and the cards chosen enter together, after every
            // choice (the opponent's had entered before the caster chose, who saw it first).
            case Optional { Chooser: PlayerSelector { Kind: PlayerKind.EachPlayer or PlayerKind.EachOpponent }, Effect: PlayerDoes { Player: PlayerSelector { Kind: PlayerKind.EachPlayer or PlayerKind.EachOpponent }, Effect: ChangeZone { Objects: ObjectSelector { Quantifier: Quantifier.Any, Filter.Zone.Zone: "Hand" } fromHand, To.Zone: "Battlefield", Tapped: false } } } showAndTell
                when Resolver.Players(showAndTell.Chooser, ctx) is { Count: > 1 } showing:
            {
                var order = state.TurnOrderFrom(state.ActivePlayer).ToList();
                var chosen = new List<(PlayerId Player, ObjectId Card)>();
                foreach (var player in showing.OrderBy(order.IndexOf))
                {
                    var mine = ctx with { Controller = player, Acting = player, Last = [TargetRef.Of(player)] };
                    var candidates = Resolver.Objects(fromHand with { Quantifier = Quantifier.All }, mine).Select(TargetRef.Of).ToImmutableList();
                    var asked = $"You may: {Said(showAndTell, showAndTell.Effect)}";
                    var yes = candidates.Count > 0 && game.Decide(new YesNo(player, asked)).Yes;
                    game.Emit(new ChoiceMade(player, "may", yes ? "yes" : "no", asked));
                    if (!yes)
                        continue;
                    var picked = game.Decide(new ChooseTargets(player, "Choose 1 to put onto the battlefield", candidates, 1, 1)).FirstOffered(candidates, candidates[0]);
                    if (picked.Object is { } card)
                        chosen.Add((player, card));
                }
                // (An aura goes onto something already there that it can enchant, chosen before any of the cards moves; with nothing to enchant it stays in the hand, 303.4f.)
                var hosts = chosen.Select(x => game.State.Object(x.Card) is { Card.IsAura: true } aura ? game.ChooseEnteringHost(aura, x.Player) : ((ObjectId?)null, (PlayerId?)null)).ToList();
                chosen = [.. chosen.Zip(hosts).Select(x =>
                {
                    var ((player, card), (host, cursed)) = x;
                    if (game.State.Object(card) is not { Zone: Zone.Hand } held || held.Card.IsAura && host is null && cursed is null)
                        return (x.First, Put: false);
                    game.MoveToZone(card, Zone.Battlefield, player, attachTo: host, attachToPlayer: cursed);
                    return (x.First, Put: true);
                }).Where(x => x.Put).Select(x => x.First)];
                // "… then each opponent who didn't draws a card" (Kynaios and Tiro of Meletis): each judged on their own answer.
                game.LastOptionalTaken = chosen.Count > 0;
                game.LastOptionalTaker = chosen is [var theOne] ? theOne.Player : null;
                game.LastOptionalTakers = [.. chosen.Select(x => x.Player)];
                return ctx with { Affected = [.. chosen.Select(x => TargetRef.Of(x.Card))] };
            }

            case Optional { Chooser: PlayerSelector { Kind: PlayerKind.EachPlayer or PlayerKind.EachOpponent } } eachMay when Resolver.Players(eachMay.Chooser, ctx) is { Count: > 1 } mayPlayers:
            {
                // "Each player may discard their hand and draw seven cards": what one says yes to is done by that player alone.
                var group = ((PlayerSelector)eachMay.Chooser).Kind;
                var own = eachMay.Effect is PlayerDoes { Player: PlayerSelector { Kind: PlayerKind.EachPlayer or PlayerKind.EachOpponent } } ? null
                    : (Effect)MTGRulesIR.Lowering.SelfReferenceRepair.Rewrite(eachMay.Effect, node => node is PlayerSelector { Where: null } all && all.Kind == group ? all with { Kind = PlayerKind.ThatPlayer } : node);
                var takers = ImmutableHashSet<PlayerId>.Empty;
                var doneByAll = ImmutableList<TargetRef>.Empty;
                foreach (var player in mayPlayers)
                {
                    var asked = $"You may: {Said(eachMay, eachMay.Effect)}";
                    var yes = game.Decide(new YesNo(player, asked)).Yes;
                    game.Emit(new ChoiceMade(player, "may", yes ? "yes" : "no", asked));
                    // "Each player may put an artifact … card from their hand onto the battlefield" (Show and Tell): the
                    // "each player" inside is the one who said yes, not every player again for each yes.
                    if (yes && eachMay.Effect is PlayerDoes { Player: PlayerSelector { Kind: PlayerKind.EachPlayer or PlayerKind.EachOpponent } } each)
                        Execute(each.Effect, ctx with { Controller = player, Acting = player, Last = [TargetRef.Of(player)] });
                    else if (yes)
                        doneByAll = doneByAll.AddRange(Execute(own, ctx with { Last = [TargetRef.Of(player)], Acting = player, Affected = null }).Affected ?? []);
                    if (yes)
                        takers = takers.Add(player);
                }
                game.LastOptionalTaken = takers.Count > 0;
                game.LastOptionalTaker = takers.Count == 1 ? takers.Single() : null;
                game.LastOptionalTakers = takers;
                // "If a creature card was discarded this way": by any of them.
                return own is not null && ThisWayOf(own) is { } wayOfAll
                    ? ctx with { Affected = doneByAll, Bindings = new Dictionary<string, ImmutableList<TargetRef>>(ctx.Binds) { [ThisWayKey(wayOfAll)] = doneByAll } } : ctx;
            }

            // "Each other player may copy that spell and may choose new targets for the copy they control": each of the
            // players the selector names, in turn order from the active player, asked for themselves and acting as "that player".
            case Optional { Chooser: ObjectSelector { Quantifier: Quantifier.All, Filter.Kinds: [{ Value: nameof(ObjectKind.Player) }] } } eachOfThem:
            {
                var order = state.TurnOrderFrom(state.ActivePlayer).ToList();
                foreach (var player in Resolver.Players(eachOfThem.Chooser, ctx).OrderBy(order.IndexOf))
                {
                    var asked = $"You may: {Said(eachOfThem, eachOfThem.Effect)}";
                    var yes = game.Decide(new YesNo(player, asked)).Yes;
                    game.Emit(new ChoiceMade(player, "may", yes ? "yes" : "no", asked));
                    if (yes)
                        Execute(eachOfThem.Effect, ctx with { Last = [TargetRef.Of(player)], Acting = player });
                }
                return ctx;
            }

            // "When you cycle this card, you may pay {x}. If you do, create x 1/1 white soldier creature tokens": X is chosen as
            // it's paid, up to what can be paid, and stays X for the steps after.
            case Optional { Effect: PayCost { Cost: PayMana { Symbols: ["{x}"] } } unbounded } when ctx.X == 0:
            {
                var payer = unbounded.Player is null ? ctx.Controller : Resolver.Players(unbounded.Player, ctx).FirstOrDefault(ctx.Controller);
                var open = ManaCost.Parse("{X}");
                var most = ManaPayment.MaxX(state, payer, open);
                var chosen = most > 0 ? Math.Clamp(game.Decide(new ChooseNumber(payer, "Pay how much for X? (0 to decline)", 0, most)).Number, 0, most) : 0;
                if (chosen > 0 && !game.PayMana(payer, open.WithX(chosen)))
                    chosen = 0;
                game.LastOptionalTaken = chosen > 0;
                game.LastOptionalTaker = chosen > 0 ? payer : null;
                return ctx with { X = chosen, LastAmount = chosen };
            }

            // "You may tap x untapped Myr you control. If you do, …" (Myr Battlesphere), "you may collect evidence x" (Incinerator of the
            // Guilty): X is chosen as it's done, and stays X for the steps after.
            case Optional { Chooser: null or PlayerSelector { Kind: PlayerKind.You } } ofX when ctx.X == 0 && !game.AlreadyDoneThisTurn && ChosenX.Most(ofX.Effect, ctx, ctx.Controller) is { } atMost:
            {
                var evidence = ChosenX.IsEvidence(ofX.Effect);
                var prompt = MayPrompt(MaySentence(MayText.TryGetValue(ofX, out var itsSentence) ? itsSentence : Said(ofX, ofX.Effect)), ctx.Source is { } speaks ? (state.Object(speaks) ?? state.LastKnownOf(speaks))?.Card.Name : null);
                var agreed = evidence ? game.Decide(new YesNo(ctx.Controller, prompt) { Source = ctx.Source }).Yes : atMost > 0;
                var many = agreed && atMost > 0 ? Math.Clamp(game.Decide(new ChooseNumber(ctx.Controller, evidence ? "Collect how much evidence?" : $"{prompt} Choose X (0 to decline)", 0, atMost)).Number, 0, atMost) : 0;
                var doing = evidence ? agreed : many > 0;
                game.Emit(new ChoiceMade(ctx.Controller, "may", doing ? "yes" : "no", prompt));
                if (doing)
                    ctx = Execute(ofX.Effect, ctx with { X = many });
                game.LastOptionalTaken = doing;
                game.LastOptionalTaker = doing ? ctx.Controller : null;
                if (doing)
                    game.NoteDoneThisTurn();
                return ctx;
            }

            case Optional when game.AlreadyDoneThisTurn:
                game.LastOptionalTaken = false;
                game.LastOptionalTaker = null;
                return ctx;

            case Optional optional:
            {
                // "Choose up to one target nonland permanent. Its controller may sacrifice it. If they don't, this creature deals 5 damage
                // to that player" (Star Athlete) with none chosen: there is nobody to ask, and no "that player".
                ctx.Binds.Remove(NobodyAsked);
                if (optional.Chooser is PlayerSelector { Kind: PlayerKind.ControllerOf or PlayerKind.OwnerOf, Of: Reference { Binding: { } unchosen } } && ctx.Binds.TryGetValue(unchosen, out var none) && none.Count == 0)
                {
                    game.LastOptionalTaken = false;
                    game.LastOptionalTaker = null;
                    ctx.Binds[NobodyAsked] = [];
                    return ctx with { Last = [], Affected = [] };
                }
                // "At the beginning of each player's upkeep, that player may …": with no chooser named, the player the trigger is about.
                ImmutableList<PlayerId> askable = optional.Chooser is null ? [ctx.TriggerSubject is { IsPlayer: true } about ? about.Player.Value : ctx.Controller] : Resolver.Players(optional.Chooser, ctx) is { Count: > 0 } named ? named
                    // "That creature's controller may sacrifice a land of their choice. If the player does, they may copy this
                    // spell": with what was sacrificed named since, "they" is the one who took up the choice before.
                    : optional.Chooser is Reference { Binding: null, Text: "they" } && game.LastOptionalTaken && game.LastOptionalTaker is { } previous ? [previous]
                    : [ctx.Controller];
                // "Any player may …": each is asked in turn order, and those after the first who does may do it too.
                var several = optional.Chooser is PlayerSelector { Kind: PlayerKind.AnyPlayer or PlayerKind.AnyOpponent };
                // "You may exile this spell and four cards named {this} from your graveyard. If you do, …": with fewer than
                // four there, it can't be done, nor done in part. (Nor "exile a black creature card other than this card" with
                // none there, Ichorid: not asked.)
                // "You may cast that card. If you don't, …" (Chandra, Torch of Defiance) with a land exiled: a land is never cast, so
                // it isn't offered, and "if you don't" holds (Search answered yes to casting a Mountain and dealt no damage).
                if (!several && !ExiledInFull(optional.Effect, ctx)
                    || optional.Effect is PlayCard { Duration: null, Card: ObjectSelector { Quantifier: Quantifier.Those } or Reference } castOnly && LineText.TryGetValue(optional, out var castLine)
                        && castLine.Contains("may cast", StringComparison.OrdinalIgnoreCase)
                        && Resolver.Objects(castOnly.Card, ctx) is { Count: > 0 } toCast && toCast.All(id => state.Object(id)?.Card.IsLand == true))
                {
                    game.LastOptionalTaken = false;
                    game.LastOptionalTaker = null;
                    return ctx;
                }
                PlayerId? taker = null;
                bool Takes(PlayerId chooser, bool inVain = false)
                {
                    // "Any player may sacrifice two creatures of their choice" (Prowling Pangolin), "exile three cards from their graveyard"
                    // (Carrion Wurm), "discard three cards" (Phantasmagorian): one who has fewer can't.
                    if (several && DoneBy(optional.Effect, new PlayerSelector(PlayerKind.You)) is var own
                        && ctx with { Controller = chooser, Last = [TargetRef.Of(chooser)], Acting = chooser } is var theirs
                        && (!ExiledInFull(own, theirs) || NothingToChoose(own, theirs, chooser)))
                        return false;
                    // "That player may pay {r}{r}" (Chain Lightning) to a player with no way to make {r}{r}: nothing to ask.
                    if (optional.Effect is PayCost { Cost: PayMana { Symbols: { Count: > 0 } symbols } } && !symbols.Any(x => x.Contains('x', StringComparison.OrdinalIgnoreCase))
                        && ManaPayment.Plan(state, chooser, ManaCost.Parse(string.Concat(symbols))) is null)
                        return false;
                    // "You may pay {e}{e}" (Riparian Tiger) with fewer than two energy: nothing to ask either.
                    if (optional.Effect is PayCost { Cost: PayMana { Symbols: { Count: > 0 } energy }, PerEach: null } && energy.All(x => x.Equals("{e}", StringComparison.OrdinalIgnoreCase))
                        && state.Player(chooser).Energy < energy.Count)
                        return false;
                    // "You may put a land card from your hand onto the battlefield" with none there (Growth Spiral), "you may
                    // discard a card" with an empty hand: nothing to choose, so nothing to ask.
                    // (But "you may discard your hand. If you do, draw two cards" with an empty hand is a choice: a hand of no cards can be
                    // discarded (the rulings of Narset, Jeskai Waymaster, and Moonveil Regent). Only "draw that many cards" makes it pointless.)
                    if (DiscardsTheHand(optional.Effect) ? state.Player(chooser).Hand.Count == 0 && (!LineText.TryGetValue(optional, out var handLine) || handLine.Contains("that many", StringComparison.OrdinalIgnoreCase))
                        : NothingToChoose(optional.Effect, ctx, chooser))
                        return false;
                    // "May draw up to two cards": how many, from none, is the choice; asking first whether to is asking twice.
                    var asked = MayPrompt(MaySentence(MayText.TryGetValue(optional, out var ownSentence) ? ownSentence : Said(optional, optional.Effect)), ctx.Source is { } asker ? (state.Object(asker) ?? state.LastKnownOf(asker))?.Card.Name : null, chooser != ctx.Controller);
                    // "Its controller may pay {1} or {2}" (Winter's Chill): asked for the one, then for the other, and each says which.
                    if (optional.Effect is PayCost { Cost: PayMana { Symbols: { Count: > 0 } offered } })
                        asked = System.Text.RegularExpressions.Regex.Replace(asked, @"(?<=\bpay )(?:\{[^{}]+\})+ or (?:\{[^{}]+\})+(?= or |[.,?]|$)", string.Concat(offered));
                    // "For each card type, you may put a card of that type from among the revealed cards into your hand" (Atraxa,
                    // Grand Unifier): one question per type, each naming its type rather than repeating the whole sentence.
                    if (PerTypeAmong(optional) is { } perType)
                        asked = perType;
                    // "Look at the top card of your library. You may reveal that card" (Delver of Secrets): name the hidden
                    // card(s) the chooser just looked at so the yes/no prompt tells them what they saw. The log every player
                    // reads names only those everyone has seen (Azcanta, the Sunken Ruin: the three left unrevealed stay hidden).
                    var logged = asked;
                    // (A question that names its card type among many revealed doesn't list them all: Atraxa, Grand Unifier.)
                    // ("You may cast the exiled card" with the rest just put on the bottom, Creative Technique: that card, not the rest.)
                    var toPlay = optional.Effect is PlayCard { Card: ObjectSelector { Quantifier: Quantifier.Those } or Reference } mayPlay ? Resolver.Objects(mayPlay.Card, ctx).Select(TargetRef.Of).ToImmutableList() : null;
                    if (PerTypeAmong(optional) is null && (toPlay is { Count: > 0 } ? toPlay : ctx.Last) is { Count: > 0 } looked
                        && MTGRulesIR.Lowering.NodeWalker.Nodes(optional.Effect).Any(x => x is ObjectSelector { Quantifier: Quantifier.Those } or Reference)
                        && looked.Where(x => x.IsObject).Select(x => state.Object(x.Object.Value))
                            // (And a card just exiled: Chandra, Torch of Defiance's "exile the top card of your library. You may cast
                            // that card" asked without naming it.)
                            .Where(x => x is not null && ((x.Zone == Zone.Library || x.FaceDown) && x.IsKnownTo(chooser) || x is { Zone: Zone.Exile, FaceDown: false })).ToList() is { Count: > 0 } seen)
                    {
                        asked = $"{asked} ({string.Join(", ", seen.Select(x => x.Card.Name))})";
                        if (seen.Where(x => x is { Zone: Zone.Exile, FaceDown: false } || state.PlayerIds.All(x.IsKnownTo)).Select(x => x.Card.Name).ToList() is { Count: > 0 } shown)
                            logged = $"{logged} ({string.Join(", ", shown)})";
                    }
                    // ("You may pay 2 life", Watery Grave: the life it costs, for the one answering to weigh.)
                    var lifeCost = optional.Effect is PayCost { Cost: PayLife { Amount: Fixed or Scaled { Base: LifeTotal } } payLife } ? Math.Max(0, Quantities.Evaluate(payLife.Amount, ctx) ?? 0) : 0;
                    // ("May discard up to two cards" likewise: the discard chooses from none.)
                    // (And "you may pay {2}{r} any number of times", Bloodthirsty Adversary: each payment is asked, so the "may" was
                    // asked twice, once more after declining.)
                    var howMany = optional.Effect is Draw { UpTo: true } or Discard { UpTo: true, AtRandom: false }
                        || optional.Effect is PayCost { Times: not null, Cost: var each } && KeywordAbilities.CostOf(each) is PayMana { Symbols: var eachSymbols } && eachSymbols.All(x => !x.Contains('e', StringComparison.OrdinalIgnoreCase));
                    var yes = howMany || game.Decide(new YesNo(chooser, asked) { Source = ctx.Source, LifeCost = lifeCost, Spoils = inVain }).Yes;
                    game.Emit(new ChoiceMade(chooser, "may", yes ? "yes" : "no", howMany ? null : logged));
                    return yes;
                }
                foreach (var chooser in several ? askable : askable.Take(1).ToImmutableList())
                    if (Takes(chooser))
                    {
                        taker = chooser;
                        break;
                    }
                if (taker is null)
                {
                    game.LastOptionalTaken = false;
                    game.LastOptionalTaker = null;
                    game.NoFlip |= FlipsCoin(optional.Effect);
                    // "May put a creature card from among them onto the battlefield, then puts the rest into their graveyard": declined,
                    // the rest is all of them.
                    // ("You may exile one of those cards. Put the rest on the bottom" (Nahiri's Warcrafting) likewise.)
                    if ((optional.Effect switch { ChangeZone moved => moved.Objects, Exile exiled => exiled.Objects, _ => null }) is ObjectSelector { Filter.With: { } among }
                        && among.OfType<Related>().FirstOrDefault(r => r.Relation == Relation.Among) is { To: { } pool })
                    {
                        ctx = ctx with { Rest = pool is Reference { Text: "them" or "those cards" } && ctx.AmongLeft is { } left ? left : Resolver.Targets(pool, ctx).Where(x => x.IsObject).ToImmutableList() is { Count: > 0 } pooled ? pooled
                            : (ctx.Affected ?? ctx.Last ?? []).Where(x => x.IsObject).ToImmutableList() };
                        // (Finding out whether there was one to offer had noted the cards that don't fit as the rest: Gather the Pack.)
                        if (ctx.Bindings?.ContainsKey("#rest") == true)
                            ctx.Binds["#rest"] = ctx.Rest;
                    }
                    // "You may cast a spell … from among cards revealed this way without paying its mana cost" (Sunbird's Invocation): likewise.
                    if (ctx.Rest is null && !ctx.Binds.ContainsKey("#looked")
                        && optional.Effect is PlayCard { Card: ObjectSelector { Filter.Qualifiers: { } fromThem } } && fromThem.Any(x => x.Vocabulary == "FromAmongCards"))
                        ctx = ctx with { Rest = (ctx.Affected ?? ctx.Last ?? []).Where(x => x.IsObject).ToImmutableList() };
                    // "You may cast instant and sorcery spells … from among them …. Then put all cards exiled this way that weren't cast into your
                    // graveyard" (Epic Experiment): all of them.
                    if (ctx.Rest is null && optional.Effect is PlayCard { Card: ObjectSelector { Filter.With: { } amongThose } }
                        && amongThose.OfType<Related>().FirstOrDefault(r => r.Relation == Relation.Among) is { To: { } offeredFrom })
                        ctx = ctx with { Rest = Resolver.Targets(offeredFrom, ctx).Where(x => x.IsObject).ToImmutableList() };
                    // "You may choose a creature card from it. That player discards that card": declined, there is no "that card"
                    // (not what the step before revealed).
                    // ("You may search your library for an artifact card and reveal it. Put it onto the battlefield if …. Otherwise, put it into your
                    // hand" (Guidelight Pathmaker): the Vehicle itself was put into the hand.)
                    if (optional.Effect is ChooseCards || optional is { Effect: SearchLibrary, Chooser: null or PlayerSelector { Kind: PlayerKind.You } })
                        ctx = ctx with { Affected = [], Last = [], Chosen = [] };
                    // "You may reveal cards from the top of your library until you reveal a creature card. Put that card into your hand and the rest on
                    // the bottom" (Spinner of Souls, Heirloom Blade): declined, neither is there; the creature that died was put into the hand.
                    else if (optional.Effect is RevealUntil)
                        ctx = ctx with { Affected = [], Last = [], Rest = [] };
                    // "You may reveal up to two creature cards from among them. … Put the revealed cards into your hand" (Thunderous Debut): declined, there are none.
                    // (Nor is there a "that card" to put into the hand, and all that was looked at is the rest: Break Out.)
                    else if (optional.Effect is Reveal { What: { } amongLooked } && FromAmongThem(amongLooked))
                    {
                        ctx.Binds["#revealed"] = [];
                        ctx = ctx with { Last = [], Affected = [], Rest = ctx.Rest ?? ctx.Affected ?? ctx.Last };
                    }
                    // "Each player may put a card from their hand onto the battlefield. Repeat until no one puts a card" (Hypergenesis):
                    // declined, nothing was put, not what was put the time before (which repeated it forever).
                    // (Not where it's the card spoken of already: "you may return that card. If you don't, at the beginning of the next end
                    // step, return that card" (Gilraen), "you may put it onto the battlefield. If you don't, put it into your hand".)
                    // ("You may destroy another target creature. If a creature is destroyed this way" (Noxious Gearhulk): declined, none was,
                    // not the one targeted.)
                    else if (optional.Effect is ChangeZone { Objects: not (ObjectSelector { Quantifier: Quantifier.Those } or Reference) } or MTGRulesIR.Model.Destroy { Objects: ObjectSelector { Quantifier: not Quantifier.Those } })
                        ctx = ctx with { Affected = [] };
                    // "You may put a creature card … from your hand or graveyard onto the battlefield. That creature gains haste" (Swift Warkite):
                    // declined, or with no such card, there is no "that creature", and it isn't the one the trigger is about.
                    if (optional.Effect is ChangeZone { Objects: ObjectSelector { Quantifier: not (Quantifier.Target or Quantifier.Those), Binding: { } notPut } } && !ctx.Binds.ContainsKey(notPut))
                        ctx = ctx with { Bindings = new Dictionary<string, ImmutableList<TargetRef>>(ctx.Binds) { [notPut] = [] } };
                    // "You may tap any number of untapped creatures you control. You gain 2 life for each creature tapped this way" (Jaddi
                    // Lifestrider): declined, none was, not the one the trigger is about.
                    if (ThisWayOf(optional.Effect) is { } undone && !ctx.Binds.ContainsKey(ThisWayKey(undone)))
                        ctx = ctx with { Bindings = new Dictionary<string, ImmutableList<TargetRef>>(ctx.Binds) { [ThisWayKey(undone)] = [] } };
                    // "If they don't, they lose 3 life": the one who declined.
                    // ("You may pay {3}{b}. If you don't, return that card" (Koya, Death from Above): declining it yourself, "that card"
                    // is still what it was.)
                    return optional.Chooser is null or PlayerSelector { Kind: PlayerKind.You } ? ctx : ctx with { Last = [TargetRef.Of(askable[0])] };
                }
                // "If you do": saying yes to something that then does nothing (no land in hand to put) isn't doing it.
                var before = game.Log.Count;
                // "That permanent's controller may copy this spell": whoever copies a spell controls the copy.
                if (optional.Effect is CopySpell { Controller: null } copying && taker != ctx.Controller)
                    ctx = Execute(copying with { Controller = new PlayerSelector(PlayerKind.ThatPlayer) }, ctx with { Last = [TargetRef.Of(taker.Value)] });
                else
                {
                    // "You may cast that card without paying its mana cost": answered once, here (Game.GrantPlay doesn't ask again).
                    var agreed = optional.Effect is PlayCard { Free: true, Duration: null } or RiddenPlay { Play: { Free: true, Duration: null } };
                    var wasAgreed = game.FreeCastAgreed;
                    game.FreeCastAgreed = agreed || wasAgreed;
                    var wasCasting = game.CastingNow;
                    var acted = (ctx.Last, ctx.Affected);
                    var wasAnyMana = game.CastingNowAnyMana;
                    game.CastingNow = CastsNow(optional);
                    game.CastingNowAnyMana = game.CastingNow && optional.Effect is Sequence;
                    try
                    {
                        // "Any player may have this deal 6 damage to them", "its controller may pay 1 life. If they do, they draw a card": "they" is whoever took it up.
                        // ("Any player may sacrifice a land" (Argothian Wurm): that player alone does, and not each of them.)
                        ctx = Execute(several ? DoneBy(optional.Effect, new PinnedTargets([TargetRef.Of(taker.Value)])) : optional.Effect, optional.Chooser is PlayerSelector { Kind: not PlayerKind.You } ? ctx with { Last = [TargetRef.Of(taker.Value)], Acting = taker.Value } : ctx);
                        // "Put it onto the battlefield tapped, then shuffle. You may behold an elf. If you do, untap that land" (Elven Passage):
                        // nothing was done to what was beheld, and "that land" is still the land.
                        if (optional.Effect is KeywordAction { Actions: [{ Keyword: "Behold" }] } && acted.Last is { Count: > 0 })
                            ctx = ctx with { Last = acted.Last, Affected = acted.Affected };
                    }
                    finally
                    {
                        game.FreeCastAgreed = wasAgreed;
                        game.CastingNow = wasCasting;
                        game.CastingNowAnyMana = wasAnyMana;
                    }
                }
                // "You may choose a creature card in your graveyard. If you do, return it": choosing one, which logs nothing, is doing it.
                // (A note that no counter was removed is nothing done: "you may remove a counter from it. If you do" with none there.)
                // ("Choose any number of tapped creatures they control and pay {2} for each" (Mudslide): done if that was paid, which the
                // payment has said, not for having chosen more than can be paid for.)
                // "You may cast the copy. If you do, you lose 2 life" (Kaervek, the Punisher), "if you don't" (Chandra, Torch of Defiance): done if something was cast, or a
                // land played, and not for a yes to what couldn't be paid for or had nothing to aim at.
                if (CastsNow(optional) || optional.Effect is PlayCard { Free: true, Duration: null } or RiddenPlay { Play: { Free: true, Duration: null } })
                    game.LastOptionalTaken = game.Log.Skip(before).Any(x => x is SpellCast or LandPlayed);
                else if (optional.Effect is not Sequence { Steps: [_, .., PayCost] })
                    game.LastOptionalTaken = game.Log.Skip(before).Any(x => x is not ChoiceRecorded { Kind: Game.CountersRemoved, Value: "0" }) || optional.Effect is ChooseCards && ctx.Affected is { Count: > 0 }
                        || DiscardsTheHand(optional.Effect) || ExilesTheHand(optional.Effect);
                game.LastOptionalTaker = taker;
                if (game.LastOptionalTaken)
                    game.NoteDoneThisTurn();
                // "As soon as any player performs the action, the spell is countered, but the remaining players still get the option" (Temporal
                // Extortion, Dash Hopes, Argothian Wurm): nothing more comes of it, so a yes is seldom wise.
                if (several && game.LastOptionalTaken)
                {
                    foreach (var later in askable.SkipWhile(x => x != taker).Skip(1).ToList())
                        if (Takes(later, inVain: true))
                            Execute(DoneBy(optional.Effect, new PinnedTargets([TargetRef.Of(later)])), ctx with { Last = [TargetRef.Of(later)], Acting = later });
                    (game.LastOptionalTaken, game.LastOptionalTaker) = (true, taker);
                }
                return ctx;
            }

            // "Regenerate this creature. When it regenerates this way, put a -1/-1 counter on it": a trigger set up with the
            // shield the step before made, that fires if that shield is the one used (Game.Destroy). What it does names the
            // permanent ("it"), which is what the trigger is about, or what the ability bound before ("choose target
            // opponent. … when it regenerates this way, that player may draw a card"), carried along with it.
            // "Regenerate target creature. You gain control of that creature if it regenerates this way" ("Regenerated"): no
            // trigger, but part of the regeneration, done as that shield is used.
            case Conditional { If: WasAffectedThisWay { Action: "Regenerates" or "Regenerated" } regenerates, Else: null } rider
                when MTGRulesIR.Lowering.NodeWalker.Nodes(rider.Then).OfType<Reference>().Select(x => x.Binding).Where(x => x is not null).Distinct().ToList() is var named
                    && named.All(ctx.Binds.ContainsKey):
            {
                var kind = regenerates.Action == "Regenerated" ? Game.RegeneratedThisWay : Game.RegeneratesThisWay;
                var carried = named.Count == 0 ? null : named.ToImmutableDictionary(x => x, x => ctx.Binds[x]);
                foreach (var id in Resolver.Objects(regenerates.Object, ctx))
                    if (game.State.Object(id) is { Zone: Zone.Battlefield } shielded && shielded.CountersOf("regeneration-shield") > 0)
                        game.Emit(new DelayedTriggerCreated(new DelayedTrigger(game.State.NextDelayedId, new NamedEvent(kind), rider.Then, ctx.Controller, ctx.Source, TargetRef.Of(id), game.State.Turn, Bindings: carried)));
                return ctx;
            }

            // "If it's a Bison card, you may put it onto the battlefield. If it's a creature card, you may reveal it and put it into your
            // hand" (Bison Whistle): the card that has been put onto the battlefield isn't there to be revealed any more.
            case Conditional { If: IsKind { Object: ObjectSelector { Quantifier: Quantifier.Those } looked }, Then: Optional { Effect: Sequence { Steps: [Reveal { What: ObjectSelector { Quantifier: Quantifier.Those } }, ChangeZone { To.Zone: "Hand" }] } } }
                when Resolver.Objects(looked, ctx) is { Count: > 0 } gone && gone.All(x => state.Object(x) is { Zone: Zone.Battlefield }):
                game.LastConditionHeld = true;
                return ctx;

            case Conditional conditional:
            {
                game.LastHappenedCount = null;
                var holds = Conditions.Evaluate(conditional.If, ctx);
                if (holds is null)
                {
                    game.Skip(conditional.If, "condition not evaluable");
                    return ctx;
                }
                game.LastConditionHeld = holds.Value;
                // "If a card with the chosen name was milled this way, you gain life equal to its mana value" (Lammastide Weave): the card the condition found.
                if (holds.Value && conditional.If is WasAffectedThisWay { Object: ObjectSelector { Filter: var found } } && ctx.Last?.Any(x => x.IsObject) != true
                    && ctx.Affected?.Where(x => x.IsObject && state.Object(x.Object.Value) is { } card && Resolver.PoolMatches(found ?? new ObjectFilter(), card, ctx)).ToImmutableList() is { Count: > 0 } those)
                    ctx = ctx with { Last = those };
                // "Draw a card, then discard a card. If the discarded card was an artifact card, exile it" (Leonardo da Vinci): the discarded one, not the one drawn.
                if (holds.Value && conditional.If is IsKind { Object: ObjectSelector { Quantifier: Quantifier.Those, Filter.Qualifiers: { } asked } discarded }
                    && asked.Any(x => x is { Vocabulary: "ThisWayAction", Quality: "Discarded" }) && Resolver.Objects(discarded, ctx) is { Count: > 0 } thrown)
                    ctx = ctx with { Last = thrown.Select(TargetRef.Of).ToImmutableList() };
                // "Discard a card at random. If you discard a creature card this way, return it from your graveyard to the battlefield" (Aether Rift): the card.
                if (holds.Value && conditional.If is Happened { Span: "ThisWay", Event: PlayerAction { Action: "Discard", What: ObjectSelector { Filter: var binned } } } && ctx.Last?.Any(x => x.IsObject) != true
                    && ctx.Affected?.Where(x => x.IsObject && state.Object(x.Object.Value) is { } card && Resolver.PoolMatches((binned ?? new ObjectFilter()) with { Zone = null }, card, ctx)).ToImmutableList() is { Count: > 0 } gone)
                    ctx = ctx with { Last = gone };
                // ("You may sacrifice an artifact. If you do, flip a coin. When you lose the flip, …", Breeches, the Blastmaker: not sacrificed, not flipped.)
                game.NoFlip |= !holds.Value && FlipsCoin(conditional.Then);
                // "If you sacrificed one or more permanents this turn, this creature deals that much damage" (Sawblade
                // Skinripper): "that much" is how many.
                if (holds.Value && conditional.If is Happened { Event: PlayerAction } && game.LastHappenedCount is { } happened)
                    ctx = ctx with { LastAmount = happened };
                // "If it had one or more -1/-1 counters on it, its owner draws that many cards" (Oft-Nabbed Goat), "if that artifact
                // had counters on it, put that many …" (Dismantle): how many it had.
                if (holds.Value && conditional.If is HasCountersCondition { Tense: "Had", Negated: false } had
                    && MTGRulesIR.Lowering.NodeWalker.Nodes(conditional.Then).Any(x => x is Special { Kind: "ThatMany" or "ThatMuch" }))
                    ctx = ctx with { LastAmount = Conditions.CountersHad(had, ctx) };
                // "If you control five or more deserts, create that many … tokens" (Desert Warfare), "if its mana value was 1 or greater,
                // you may remove that many reprieve counters" (Magnanimous Magistrate): the number asked about, where nothing before gave one.
                if (holds.Value && ctx.LastAmount == 0 && MTGRulesIR.Lowering.NodeWalker.Nodes(conditional.Then).Any(x => x is Special { Kind: "ThatMany" or "ThatMuch" }))
                    ctx = ctx with { LastAmount = conditional.If switch
                    {
                        Controls { Negated: false, Connective: null, Tense: null, Player: { } holder, Objects: ObjectSelector { Count: Bound } several } =>
                            Resolver.Objects(several with { Quantifier = Quantifier.All, Count = null }, ctx).Count(id => state.Object(id) is { Zone: Zone.Battlefield } there && Resolver.Players(holder, ctx).Contains(there.Controller)),
                        CompareCount { Comparison: Comparison.GreaterOrEqual, Threshold: Fixed } compared => Quantities.Evaluate(compared.Count, ctx) ?? 0,
                        // "If one or more creatures died this turn, you gain that much life" (Feast of the Victorious Dead): how many did.
                        Happened { Event: ObjectEvent } => game.LastHappenedCount ?? 0,
                        _ => 0,
                    } };
                // "If you gained life this turn, distribute up to that many +1/+1 counters" (Lathiel, the Bounteous Dawn): the life gained.
                if (holds.Value && conditional.If is Happened { Event: NamedEvent { Kind: "YouGainedLife" } })
                    ctx = ctx with { LastAmount = state.Player(ctx.Controller).LifeGainedThisTurn };
                if (holds.Value && conditional.Then is Optional)
                {
                    // "You may put that card onto the battlefield if it's a permanent card with mana value 3 or less. Otherwise, put
                    // that card into your hand" (Matter Reshaper): declining is "otherwise" too (Chalice of the Void stayed on top).
                    var mayDone = Execute(conditional.Then, ctx);
                    game.LastConditionHeld = game.LastOptionalTaken;
                    // (Declined, "that card" is still the one revealed.)
                    return game.LastOptionalTaken ? mayDone : ctx;
                }
                return holds.Value ? Execute(KeywordVariants.Then(conditional, ctx), ctx) : Execute(conditional.Else, ctx);
            }

            case Otherwise otherwise:
                return game.LastConditionHeld ? ctx
                    // "If it's a land card, the player puts it onto the battlefield. Otherwise, the player casts it without paying its mana cost if able"
                    // (Omen Machine): a cast they make whenever they can (PlayerDoes, below), not one they may.
                    : Execute(otherwise.Effect is PlayCard { Free: true, Duration: null, Player: Reference theCaster } theirCast ? new PlayerDoes(theCaster, theirCast) : otherwise.Effect, ctx);

            // "It's still a land" is folded into the animation before it (see CardDefinition); alone it changes nothing.
            case StillOfKind:
                return ctx;

            // "Until end of turn, whenever a player taps an island for mana, …": a trigger that lasts for a time.
            case Lasting { Effect: Delayed scoped } lasting:
            {
                // ("… this combat": gone as the combat ends, Reducer.)
                var expires = lasting.Duration is UntilPhase { Phase: { Phase: "EndOfCombat", Next: false } } ? UntilCombatEnds : UntilTurn(lasting.Duration, state, ctx.Controller);
                if (expires is null)
                    return Skipped(game, lasting, "duration not understood", ctx);
                // "Until end of turn, whenever you play a land or cast a spell this way, …": the cards as they're known now.
                scoped = scoped with
                {
                    When = (Event)MTGRulesIR.Lowering.SelfReferenceRepair.Rewrite(scoped.When, x => x is Related { Relation: Relation.Among, To: Reference { Binding: { } cards } } among && ctx.Binds.TryGetValue(cards, out var these)
                        ? among with { To = new PinnedObjects(these.Where(y => y.IsObject).Select(y => y.Object.Value).ToImmutableList()) }
                        // "Whenever a creature dealt damage by that creature dies this turn" (Touch of Moonglove): that creature, fixed now.
                        : x is Related { Relation: Relation.DealtDamageBy, To: Reference dealer } dealtBy ? dealtBy with { To = new PinnedObjects(Resolver.Objects(dealer, ctx)) } : x),
                };
                scoped = scoped with { When = DamagedThisWay.Fixed(scoped.When, ctx), Effect = AsManyAsWerePut(scoped.Effect, ctx) };
                // "Choose a color. Whenever this creature becomes blocked by a creature of that color this turn" (Zombie Boa): the color chosen now, whatever
                // is chosen after it.
                if (scoped.When is CombatEncounterEvent { Other: ObjectSelector { Filter: { With: { } ofColor } met } whom } meeting
                    && ofColor.OfType<OfChosen>().FirstOrDefault(x => x is { Characteristic: "OfThatColor", Negated: false }) is { } thatColor
                    && Choices.ChosenColors(ctx.Source is { } chosenBy ? state.Object(chosenBy) : null).ToList() is [var colorNow])
                    scoped = scoped with { When = meeting with { Other = whom with { Filter = met with
                    {
                        With = ofColor.Where(x => !ReferenceEquals(x, thatColor)).ToList(),
                        Qualifiers = [.. met.Qualifiers ?? [], new Qualifier(colorNow.ToString(), Vocabulary: "ManaColor")],
                    } } } };
                // "Until the end of defending player's next turn, … whenever they cast a spell": who is defending now, not whoever would be then.
                if (MTGRulesIR.Lowering.NodeWalker.Nodes(scoped.When).Any(x => x is PlayerSelector { Kind: PlayerKind.DefendingPlayer })
                    && Resolver.Players(new PlayerSelector(PlayerKind.DefendingPlayer), ctx).FirstOrDefault(ctx.Controller) is var defending)
                {
                    var fixedOne = new PlayerSelector(defending == ctx.Controller ? PlayerKind.You : PlayerKind.EachOpponent);
                    scoped = scoped with { When = (Event)MTGRulesIR.Lowering.SelfReferenceRepair.Rewrite(scoped.When, x => x is PlayerSelector { Kind: PlayerKind.DefendingPlayer } ? fixedOne : x) };
                }
                // "Whenever that creature is dealt damage by an attacking creature this turn": the target may be the other
                // party to the event rather than its subject.
                var targeted = scoped.When switch
                {
                    ObjectEvent { Subject: ObjectSelector { Quantifier: Quantifier.Target } subjectTarget } => subjectTarget,
                    ObjectEvent { Other: ObjectSelector { Quantifier: Quantifier.Target } otherTarget } => otherTarget,
                    _ => null,
                };
                var targets = targeted is null ? [] : Resolver.Targets(targeted, ctx);
                // "Choose target creature. Whenever that creature is dealt damage this turn, …": what the reference names (CardDefinition.DelayedThisTurn).
                if (targeted is null && scoped.When is ObjectEvent { Subject: Reference { Binding: { } binding } } && ctx.Binds.TryGetValue(binding, out var referenced))
                {
                    if (referenced.Count == 0)
                        return ctx;
                    targets = referenced;
                }
                // "Choose up to two target creatures. Until your next turn, whenever either of those creatures deals combat
                // damage, …": one trigger for each, and none with none chosen.
                if (targeted is not null && targets.Count == 0)
                    return ctx;
                if (targets.Count > 1)
                {
                    foreach (var each in targets)
                        game.Emit(new DelayedTriggerCreated(new DelayedTrigger(game.State.NextDelayedId, scoped.When, scoped.Effect, ctx.Controller, ctx.Source, each, expires == -1 ? null : expires, Repeats: true)));
                    return ctx;
                }
                // "For the rest of the game, at the beginning of each player's upkeep, that player …": "that player" is whose step it is, not what came before.
                // "… at the beginning of each of your draw steps, put a -1/-1 counter on that creature": what the effect names by a binding.
                var namedBound = MTGRulesIR.Lowering.NodeWalker.Nodes(scoped.Effect).OfType<Reference>().Select(r => r.Binding).Where(b => b is not null).Distinct()
                    .Select(b => ctx.Binds.TryGetValue(b, out var found) ? found : null).FirstOrDefault(x => x is { Count: > 0 });
                TargetRef? subject = targets.Count > 0 ? targets[0] : scoped.When is PhaseEvent { At.Whose: PlayerSelector { Kind: PlayerKind.EachPlayer } } ? null
                    : namedBound is { } boundNamed && scoped.When is PhaseEvent ? boundNamed[0] : ctx.TriggerSubject ?? ctx.Last?.FirstOrDefault();
                // "For as long as this creature remains tapped, … at the beginning of each of your draw steps, …" ended by its untapping
                // or leaving the battlefield: the event that ends it, about the source (Game's sweep after each event).
                var until = lasting.Duration is UntilEvent { Event: ObjectEvent { Subject: Self } endsOn } ? endsOn : null;
                game.Emit(new DelayedTriggerCreated(new DelayedTrigger(state.NextDelayedId, scoped.When, scoped.Effect, ctx.Controller, ctx.Source, subject, expires == -1 ? null : expires, Repeats: scoped.When is not PlayerAction { Action: "Activate" }, Until: until)));
                return ctx;
            }

            // "Until end of turn, damage that would reduce your life total to less than 1 reduces it to 1 instead": held for the turn (Game.LifeLostToDamage).
            case Lasting { Effect: LifeTotalFloor floor } lasting when UntilTurn(lasting.Duration, state, ctx.Controller) is { } floorUntil:
            {
                var kept = Resolver.Players(floor.Player ?? new PlayerSelector(PlayerKind.You), ctx);
                if (kept.Count > 0)
                    game.Emit(new LifeGainBanned(new LifeGainBan(kept, floorUntil == -1 ? null : floorUntil, $"LifeTotalFloor:{Quantities.Evaluate(floor.Floor, ctx) ?? 1}:{Quantities.Evaluate(floor.ReducedTo, ctx) ?? 1}")));
                return ctx;
            }

            // "Noncreature spells your opponents cast cost {2} more to cast until your next turn."
            case Lasting { Effect: CostModification { Spells: ObjectSelector, Action: null or "Cast" } change } lasting when UntilTurn(lasting.Duration, state, ctx.Controller) is { } changeUntil:
                game.HoldCostChange(change, changeUntil == -1 ? null : changeUntil, ctx);
                return ctx;

            // "Until end of turn, you may look at face-down creatures you don't control any time" (Lumbering Laundry): the rule, held for the
            // turn by the card that gave it (Game.RevealStandingCards), and not a yes or no.
            case Lasting { Effect: Optional { Effect: LookAt { AnyTime: true } looking } } lookingFor:
                if (ctx.Source is not { } shower || UntilTurn(lookingFor.Duration, state, ctx.Controller) is not { } shownUntil)
                    return Skipped(game, looking, "look duration", ctx);
                // ("The top card of their library", of the opponent chosen as it began (Xanathar): the only one there is.)
                var heldLook = (LookAt)MTGRulesIR.Lowering.SelfReferenceRepair.Rewrite(looking, node => node is PlayerSelector { Kind: PlayerKind.ThatPlayer or PlayerKind.TargetOpponent } ? new PlayerSelector(PlayerKind.YourOpponents) : node);
                game.Emit(new TemporaryEffectAdded(new TemporaryEffect(shower, 0, 0, [], shownUntil == -1 ? null : shownUntil, Abilities: [new StaticAbility(heldLook)], WhileController: ctx.Controller, Standing: true)));
                return ctx;

            // "Until end of turn, you may activate loyalty abilities of Jace planeswalkers you control on any player's turn any time
            // you could cast an instant": the rule, held for the turn by the spell's card (Game.ActivatesAnyTime).

            case Lasting { Effect: Optional { Effect: ActivateAnyTime anyTime } } lasting when Game.AnyTimeRead(anyTime) && ctx.Source is { } rulesCard && UntilTurn(lasting.Duration, state, ctx.Controller) is { } anyTimeUntil:
                game.Emit(new TemporaryEffectAdded(new TemporaryEffect(rulesCard, 0, 0, [], anyTimeUntil == -1 ? null : anyTimeUntil, Abilities: [new StaticAbility(anyTime)], WhileController: ctx.Controller, Standing: true)));
                return ctx;

            // "Each opponent can't block with more than one creature this combat" (Mirri, Weatherlight Duelist): the limit, held by
            // the card that made it for its time (Game.CombatantLimitFor).
            case Lasting { Effect: CombatantLimit limit } lasting when ctx.Source is { } limiter && UntilTurn(lasting.Duration, state, ctx.Controller) is { } limitUntil:
                game.Emit(new TemporaryEffectAdded(Hold(new TemporaryEffect(limiter, 0, 0, [], limitUntil == -1 ? null : limitUntil, Abilities: [new StaticAbility(limit)], WhileController: ctx.Controller, Standing: true), lasting, ctx)));
                return ctx;

            // "Until end of turn, you don't lose unspent red mana as steps and phases end": the rule, held for the turn (Game.UnspentKept).
            case Lasting { Effect: KeepUnspentMana keeps } keeping when ctx.Source is { } keeper && UntilTurn(keeping.Duration, state, ctx.Controller) is { } keptUntil:
                game.Emit(new TemporaryEffectAdded(new TemporaryEffect(keeper, 0, 0, [], keptUntil == -1 ? null : keptUntil, Abilities: [new StaticAbility(keeps)], WhileController: ctx.Controller, Standing: true)));
                return ctx;

            // "Until end of turn, target creature gains trample and '…'": the ability, and the keywords said beside it, end with their time.
            case Lasting { Effect: GrantAbility timed } lasting:
            {
                var until = UntilTurn(lasting.Duration, state, ctx.Controller) ?? -1;
                foreach (var id in timed.Objects is null ? (ctx.Source is { } holder ? [holder] : []) : Resolver.Objects(timed.Objects, ctx))
                    game.Emit(new TemporaryEffectAdded(Hold(Given(timed, id, until == -1 ? null : until, ctx), lasting, ctx)));
                return ctx;
            }

            // "Until end of turn, if a player taps a nonbasic land for mana, it produces colorless mana instead of any other type":
            // the rule, held for the turn by the card that made it, judged from its controller's side (ManaPayment.ProductionChanges).
            // "Lands tapped for mana produce mana of the chosen color": the color as chosen now.
            case Lasting { Effect: ManaProductionChange producing } lasting when ctx.Source is { } producer && UntilTurn(lasting.Duration, state, ctx.Controller) is { } producingUntil:
                if (ManaPayment.WithChosen(producing, state.Object(producer) ?? state.LastKnownOf(producer)) is { } madeInstead)
                    game.Emit(new TemporaryEffectAdded(new TemporaryEffect(producer, 0, 0, [], producingUntil == -1 ? null : producingUntil, Abilities: [new StaticAbility(madeInstead)], WhileController: ctx.Controller, Standing: true)));
                return ctx;

            case Lasting { Effect: SpendManaAsThough spend } lasting when Game.SpendRuleRead(spend) && ctx.Source is { } spendSource && UntilTurn(lasting.Duration, state, ctx.Controller) is { } spendUntil:
            {
                var player = spend.Player is null ? ctx.Controller : Resolver.Players(spend.Player, ctx).FirstOrDefault(ctx.Controller);
                game.Emit(new TemporaryEffectAdded(new TemporaryEffect(spendSource, 0, 0, [], spendUntil == -1 ? null : spendUntil, Abilities: [new StaticAbility(spend)], WhileController: player, Standing: true)));
                return ctx;
            }

            // "Until end of turn, target creature loses all abilities", "that permanent loses all abilities for as long as this
            // creature remains on the battlefield": the loss has no time of its own, so it's held for the one it's given
            // (it had been held for good).
            case Lasting { Effect: LoseAllAbilities lose } lostFor:
            {
                var until = UntilTurn(lostFor.Duration, state, ctx.Controller) ?? -1;
                foreach (var id in Resolver.Objects(lose.Objects, ctx))
                    game.Emit(new TemporaryEffectAdded(Hold(new TemporaryEffect(id, 0, 0, [], until == -1 ? null : until, LosesAbilities: true, KeepsManaAbilities: lose.Except == Characteristics.ManaAbilities), lostFor, ctx)));
                return ctx;
            }

            // "Until end of turn, this creature loses 'prevent all damage that would be dealt to this creature'": that ability alone.
            case Lasting { Effect: LoseAbility { Ability: EffectLine { Effect: PreventDamage { To: Self } } } loses } losesFor when UntilTurn(losesFor.Duration, state, ctx.Controller) is { } losesUntil:
                foreach (var id in Resolver.Objects(loses.Objects, ctx))
                    game.Emit(new TemporaryEffectAdded(Hold(new TemporaryEffect(id, 0, 0, [], losesUntil == -1 ? null : losesUntil, Restrictions: [Game.LostPrevention]), losesFor, ctx)));
                return ctx;

            // "The player puts it onto the stack as a copy of the original spell" (Ertai's Meddling).
            case PutBackOntoStack back:
                foreach (var id in Resolver.Objects(back.Card, ctx))
                    game.PutBackOntoStack(id);
                return ctx;

            // "Until end of turn, creatures your opponents control … can't have hexproof or shroud" (Arcane Lighthouse).
            case Lasting { Effect: CantHaveKeywords barred } barredFor when UntilTurn(barredFor.Duration, state, ctx.Controller) is { } barredUntil:
            {
                foreach (var id in Resolver.Objects(barred.Objects, ctx))
                    game.Emit(new TemporaryEffectAdded(Hold(new TemporaryEffect(id, 0, 0, [], barredUntil == -1 ? null : barredUntil) { CantHaveKeywords = [.. barred.Keywords.Select(CardDefinition.Normalize)] }, barredFor, ctx)));
                return ctx;
            }

            // An attack requirement for a time: "until your next turn, creatures your opponents control attack each combat if
            // able", "during target opponent's next turn, creatures that player controls attack {this} if able", "up to one
            // target creature an opponent controls attacks Gideon during its controller's next turn if able", "target creature an
            // opponent controls attacks you this turn if able".
            case Lasting { Effect: MustCombat { Actions: var actions } must, Duration: var lasted } when actions.Count > 0 && actions.All(x => x is "Attack" or "AttackThis" or "AttackYou" or "AttackAPlayer"):
            {
                // "During its controller's next turn": through the next turn of the player whose creatures they are (they attack
                // on no other turn); any other duration, as it reads ("until your next turn").
                var nextTurn = lasted is DuringPhase { Phase: { Phase: "Turn", Next: true } };
                var untilAll = nextTurn ? null : UntilTurn(lasted, state, ctx.Controller);
                if (!nextTurn && untilAll is null)
                    return Skipped(game, must, "duration", ctx);
                int? Until(PlayerId whose) => nextTurn ? NextTurnOf(state, whose) : untilAll == -1 ? null : untilAll;
                var attacksThis = actions.Contains("AttackThis");
                var named = attacksThis && ctx.Source is { } named0 && state.Object(named0) is { Zone: Zone.Battlefield } walker ? walker : null;
                if (attacksThis && named is null)
                    return ctx;
                // "Attacks target opponent this turn if able": name the chosen player, even if the attacker
                // currently belongs to them. Combat enforces the requirement only for a legal defender.
                PlayerId? requiredPlayer = actions.Contains("AttackYou") ? ctx.Controller : null;
                if (must.Defender is { } defender)
                {
                    if (Resolver.Players(defender, ctx) is not [var chosenDefender])
                        return ctx;
                    requiredPlayer = chosenDefender;
                }
                // "Creatures that player controls", "each creature": a rule on the players, so the creatures they control later are held to it too (611.2c).
                if (PlayersWithEveryCreature(must.Objects, ctx) is { } everyone)
                {
                    var rule = requiredPlayer is { } attackedOne ? Game.MustAttackPlayerRule + attackedOne.Value : attacksThis ? $"{Game.MustAttackRule}:{named.Id.Value}:{named.ZoneChangeCount}" : Game.MustAttackRule;
                    foreach (var player in everyone)
                        game.Emit(new LifeGainBanned(new LifeGainBan([player], Until(player), rule)));
                    return ctx;
                }
                var held = must.Objects is null ? (ctx.Source is { } own ? [own] : []) : Resolver.Objects(must.Objects, ctx);
                foreach (var id in held)
                {
                    if (state.Object(id) is not { } creature)
                        continue;
                    var temporary = new TemporaryEffect(id, 0, 0, [], Until(creature.Controller));
                    // "Attacks Gideon": a rule on the creature naming the planeswalker, while that planeswalker is the one that said so;
                    // "attacks you": naming the player, the rule's controller.
                    game.Emit(new TemporaryEffectAdded(attacksThis
                        ? temporary with { CombatRules = [new CombatRule(Game.MustAttackSource, null, null, null, null, named.Id, ctx.Controller)], WhileSource = named.Id, WhileSourceZoneChanges = named.ZoneChangeCount }
                        : requiredPlayer is { } playerToAttack ? temporary with { CombatRules = [new CombatRule(Game.MustAttackController, null, null, null, null, ctx.Source ?? default, playerToAttack)] }
                        // "Attacks a player each combat if able": whichever player its controller may have it attack, not a planeswalker.
                        : temporary with { Restrictions = [actions.Contains("AttackAPlayer") ? Game.MustAttackAPlayer : "MustAttack"] }));
                }
                return held.Count > 0 ? ctx with { Last = held.Select(TargetRef.Of).ToImmutableList() } : ctx;
            }

            // "Have Arni's base power become 1 plus the greatest power among other creatures you control until end of turn"
            // (Arni Brokenbrow; Sita Varma): a stats setting has no duration of its own to be given, so it was held for good.
            // "That creature can't attack during its controller's next turn" (Wall of Dust): through that turn (it attacks in no other).
            case Lasting { Effect: CombatRestriction { Cant: ["Attack"], If: null, By: null, Recipient: null, Modifiers: null or { Count: 0 } } kept, Duration: DuringPhase { Phase: { Phase: "Turn", Next: true, Whose: PlayerSelector { Kind: PlayerKind.ControllerOf } } } }:
            {
                foreach (var id in kept.Objects is null ? (ctx.Source is { } itself ? [itself] : []) : Resolver.Objects(kept.Objects, ctx))
                    if (state.Object(id) is { Zone: Zone.Battlefield } held)
                        game.Emit(new TemporaryEffectAdded(new TemporaryEffect(id, 0, 0, [], UntilEndOfNextTurnOf(held.Controller), Restrictions: ["Attack"])));
                return ctx;
            }

            case Lasting { Effect: SetStats timedSet } lastingSet when UntilTurn(lastingSet.Duration, state, ctx.Controller) is { } setUntil:
                return SetStatsOf(game, timedSet, lastingSet, setUntil == -1 ? null : setUntil, ctx);

            // "The 'legend rule' doesn't apply to permanents you control this turn": held on their controllers (Game.LegendRule).
            case Lasting { Effect: LegendRuleOff { Exactly: null, Objects: ObjectSelector { Filter: { Controller: { } whoseLegends } } } } legends when UntilTurn(legends.Duration, state, ctx.Controller) is { } legendsUntil:
            {
                var spared = Resolver.Players(whoseLegends.Player, ctx);
                if (spared.Count > 0)
                    game.Emit(new LifeGainBanned(new LifeGainBan(spared, legendsUntil == -1 ? null : legendsUntil, Game.NoLegendRule)));
                return ctx;
            }

            // "Until end of turn, you may cast spells from your hand without paying their mana costs" (Chandra, Flame's Catalyst): the
            // permission held for the turn, as where it says "this turn".
            case Lasting { Effect: Optional { Effect: PlayCard { Free: true, From: "Hand", Duration: null, Card: ObjectSelector { Quantifier: Quantifier.All } } fromHand } freeHand, Duration: UntilPhase { Phase: { Phase: "EndOfTurn", Next: false } } or ThisTurn }:
                return Execute(freeHand with { Effect = fromHand with { Duration = new ThisTurn() } }, ctx);

            // "For as long as they remain exiled, you may play them if you control a Wizard": asked whenever one would be played, not now.
            case Lasting { Effect: Conditional { If: { } onlyIf, Then: Optional { Effect: PlayCard { Duration: null } playing } mayPlay, Else: null }, Duration: While { Condition: Did { Effect: Remains } } } whileExiled:
                return Execute(whileExiled with { Effect = mayPlay with { Effect = playing with { If = playing.If is null ? onlyIf : new And([playing.If, onlyIf]) } } }, ctx);

            case Lasting lasting:
                return Execute(WithDuration(lasting.Effect, lasting.Duration), ctx);

            // "You have no maximum hand size for the rest of the game", "until your next turn": held on the player (Game.MaxHandSizeFor).
            // "Your maximum hand size is reduced by three for the rest of the game": held with the per-player rules (Game.MaxHandSizeFor).
            case MaximumHandSize { RestOfGame: true, Change: { } change, Size: null } lessened:
            {
                var players = Resolver.Players(lessened.Player ?? new PlayerSelector(PlayerKind.You), ctx);
                if (players.Count > 0 && Quantities.Evaluate(change, ctx) is { } by)
                    game.Emit(new LifeGainBanned(new LifeGainBan(players, null, Game.HandSizeChange + by)));
                return ctx;
            }

            case NoMaximumHandSize none when UntilTurn(none.Duration, state, ctx.Controller) is { } noneUntil:
            {
                var unlimited = Resolver.Players(none.Player ?? new PlayerSelector(PlayerKind.You), ctx);
                if (unlimited.Count > 0)
                    game.Emit(new LifeGainBanned(new LifeGainBan(unlimited, noneUntil == -1 ? null : noneUntil, "NoMaximumHandSize")));
                return ctx;
            }

            case Instead instead:
                return Execute(instead.Effect, ctx);

            // "This ability still resolves if its target becomes illegal": read as it would be found without a legal target (Game.ResolveItem).
            case ResolvesRegardless:
                return ctx;

            // "The next creature spell you cast this turn … can't be countered. That creature enters with an additional +1/+1 counter
            // on it" (Savage Summoning): kept for that spell, whichever it turns out to be.
            case CantBeTargeted { By: ["Countered"], Objects: ObjectSelector { Filter: { Kinds: [{ Value: "Spell" }] } } safe } when UpcomingSpell(safe) is { } safeSpell:
                game.Emit(new PlayRestricted(new PlayRestriction(ctx.Controller, Game.NextSpellCantBeCountered, safeSpell, ctx.Source, ctx.Controller, state.Turn)));
                return ctx;
            case EntersBattlefield { With: { Count: > 0 } withIt, Objects: ObjectSelector { Filter: { Kinds: [{ Value: "Spell" }] } } arriving } when UpcomingSpell(arriving) is { } arrivingSpell:
                game.Emit(new PlayRestricted(new PlayRestriction(ctx.Controller, Game.NextSpellEnters, arrivingSpell, ctx.Source, ctx.Controller, state.Turn) { With = withIt }));
                return ctx;

            // "For each spell and ability your opponents control, counter it unless its controller pays {4}" (Whirlwind Denial): asked for each.
            case UnlessPaid { Effect: CounterSpell { Objects: ObjectSelector { Quantifier: Quantifier.Each or Quantifier.All, Binding: { } eachBinding } eachItem } counterEach, Payment.Player: PlayerSelector { Kind: PlayerKind.ControllerOf, Of: Reference { Binding: var ofBinding } } } unlessEach
                when ofBinding == eachBinding:
            {
                var one = unlessEach with { Effect = counterEach with { Objects = new Reference(eachBinding, "it") } };
                foreach (var target in Resolver.Objects(eachItem, ctx).Select(TargetRef.Of).Concat(Resolver.Abilities(eachItem, ctx).Select(TargetRef.OfAbility)).ToList())
                    Execute(one, ctx with { Bindings = new Dictionary<string, ImmutableList<TargetRef>>(ctx.Binds) { [eachBinding] = [target] } });
                return ctx;
            }

            case WhenDone done:
            {
                if (done.If is { } happened ? Conditions.Evaluate(happened, ctx) != true : !game.LastOptionalTaken)
                    return ctx;
                var before = ctx;
                // "When you exile a card this way, … that card's mana value": "that card" is the one the condition found.
                if (done.If is WasAffectedThisWay { Object: ObjectSelector { Filter: var wanted } } thisWay)
                {
                    var pool = thisWay.Action == "Revealed" && ctx.Bindings?.GetValueOrDefault(RevealedThisWay) is { } revealedEarlier ? revealedEarlier
                        // "Discard a card, then draw two cards. When you discard a card this way, …" (Summon: Kujata): the discard, not the draw since.
                        : ctx.Binds.GetValueOrDefault(ThisWayKey(thisWay.Action + "ThisWay")) ?? ctx.Affected ?? ctx.Last ?? [];
                    var matched = pool.Where(x => x.IsObject && state.Object(x.Object.Value) is { } card && Resolver.PoolMatches(wanted ?? new ObjectFilter(), card, ctx)).ToImmutableList();
                    if (matched.Count > 0)
                        ctx = ctx with { Last = matched, Affected = matched };
                }
                // A trigger of its own (603.12), which goes on the stack once this is over (Reflexive.cs).
                return game.TriggerReflexively(done.Effect, ctx) ? before : Execute(done.Effect, ctx);
            }

            case DealDamage damage:
            {
                // One effect's damage is dealt at once: one damage event (Game.DamageEvent).
                using var damageEvent = game.DamageEvent();
                var beforeDamage = game.Log.Count;
                // (Only this damage's excess goes elsewhere, not that of damage dealt while it is.)
                var redirecting = game.ExcessToController;
                game.ExcessToController = false;
                // (A source that blinked still deals the damage, as it last existed.)
                var sources = damage.Source is null or Self ? (ctx.Source is { } s ? [s] : []) : Resolver.Objects(damage.Source, ctx);
                // "When this aura enters, enchanted creature deals damage equal to its power …" (Pain for All), with that creature killed in
                // response: it deals it as it last was (608.2h). The Aura came off it then, and has gone too.
                if (sources.Count == 0 && damage.Source is ObjectSelector { Quantifier: Quantifier.Attached } && ctx.Source is { } wornBy
                    && ctx.State.Object(wornBy) is not { Zone: Zone.Battlefield, AttachedTo: not null } && ctx.State.LastKnownOf(wornBy)?.AttachedTo is null
                    && ctx.State.AttachedAsLeft?.Where(x => x.Value.Any(a => a.Id == wornBy)).Select(x => x.Key).ToList() is [var lastWornBy])
                    sources = [lastWornBy];
                // "Channel — {x}{g}{g}, discard this card: it deals x damage …": "it" is the card, wherever discarding put it.
                if (sources.Count == 0 && damage.Source is Reference { Binding: null, Text: "it" or "this" } && ctx.Source is { } card && ctx.Last is not { Count: > 0 } && ctx.Affected is not { Count: > 0 })
                    sources = [card];
                // "When you cycle this card, you may have it deal x damage to target creature" (Gempalm Incinerator): an unbound
                // "it" read as the creature it damages is the card, not that creature dealing damage to itself.
                if (damage.Source is Reference { Binding: null } && ctx.Source is { } itself && sources.Count > 0 && !sources.Contains(itself)
                    && damage.Portions.Where(p => p.To is ObjectSelector { Quantifier: Quantifier.Target }).SelectMany(p => Resolver.Objects(p.To, ctx)).ToHashSet() is { Count: > 0 } aimed
                    && sources.All(aimed.Contains))
                    sources = [itself];
                var total = 0;
                var excess = 0;
                int? said = null;
                List<TargetRef> hit = [];
                // "Each creature deals damage to itself equal to its power", "up to two target creatures each deal damage
                // equal to their power": each source deals its own, with "its" and "itself" meaning that source.
                var each = damage.Source is not (null or Self) && sources.Count > 0;
                // "Up to two target creatures each deal damage …" with none chosen deals none.
                if (damage.Source is not (null or Self) && sources.Count == 0)
                    return ctx;
                // "Each creature deals damage equal to its power to …": several sources' damage dealt at once, so a "prevent the
                // next N damage" shield meeting more than one of them prevents what its player chooses (615.7, Game.DealDamageAtOnce).
                List<(ObjectId Source, TargetRef Target, int Amount)> together = each && sources.Count > 1 ? [] : null;
                // (And one source's damage in several parts: what two of them name is dealt it once.)
                var inParts = damage.Portions.Count > 1 && together is null && !redirecting ? new DamageInParts() : null;
                void Deal(ObjectId? source, TargetRef target, int amount)
                {
                    // What is dealt beyond what's lethal, as it was dealt (rule 120.4a): after prevention, with deathtouch, to a planeswalker beyond its loyalty.
                    var mark = game.Log.Count;
                    game.DealDamage(source, target, amount, combat: false);
                    if (target.IsObject)
                        excess += ExcessSince(game, mark, target);
                }
                foreach (var source in each ? sources.Select(x => (ObjectId?)x) : [sources.Count > 0 ? sources[0] : ctx.Source])
                foreach (var portion in damage.Portions)
                {
                    var own = ctx;
                    if (each && source is { } dealer)
                    {
                        var bindings = new Dictionary<string, ImmutableList<TargetRef>>(ctx.Bindings ?? []);
                        if (damage.Source is ObjectSelector { Binding: { } binding })
                            bindings[binding] = [TargetRef.Of(dealer)];
                        if (damage.Source is Reference { Binding: { } referenced })
                            bindings[referenced] = [TargetRef.Of(dealer)];
                        // "Target creature you control and up to one other target legendary creature you control each deal damage equal to
                        // their power": "their" is the one dealing, whichever part named it, and though the other part has none.
                        if (damage.Source is Union { Members: { } dealers })
                            foreach (var part in dealers.OfType<ObjectSelector>())
                                if (part.Binding is { } partName)
                                    bindings[partName] = [TargetRef.Of(dealer)];
                        // "Each of those creatures deals damage equal to its toughness to the other": "its" is the one dealing,
                        // whichever of them the word was bound to.
                        if (sources.Count > 1)
                            foreach (var (name, value) in bindings.ToList())
                                if (value is [{ IsObject: true } one] && sources.Contains(one.Object.Value))
                                    bindings[name] = [TargetRef.Of(dealer)];
                        own = ctx with { Last = [TargetRef.Of(dealer)], Bindings = bindings };
                    }
                    var targets = portion.To is null ? (ctx.TriggerSubject is { } subject ? [subject] : ctx.Last ?? [])
                        : portion.To is Reference { Text: "itself" or "themselves" or "himself" or "herself" } ? Resolver.Targets(portion.To, own)
                        // "Each creature deals 1 damage to its controller": the controller of the one dealing it.
                        // (Not "that archer deals that much damage to that creature's controller", Greatbow Doyen: two are named.)
                        : each && source is { } dealing && portion.To is PlayerSelector { Kind: PlayerKind.ControllerOf or PlayerKind.OwnerOf, Of: Reference { Binding: null } or Self } whose
                            && !(whose.Of is Reference { Text: ['t', 'h', 'a', 't', ' ', ..] hurt } && damage.Source is Reference { Text: ['t', 'h', 'a', 't', ' ', ..] dealtBy } && hurt != dealtBy)
                            && game.State.Object(dealing) is { } dealingObject ? [TargetRef.Of(whose.Kind == PlayerKind.ControllerOf ? dealingObject.Controller : dealingObject.Owner)]
                        // "To the creature with the least toughness. If two or more creatures are tied, you choose one of them" (Purging Scythe).
                        : portion.To is ObjectSelector { Quantifier: Quantifier.Any, Count: Fixed { Value: 1 }, Filter.With: { } extreme } ofThose && extreme.Any(x => x is HasExtreme)
                            ? Resolver.ForEffect(ofThose with { Quantifier = Quantifier.Count }, ctx).Select(TargetRef.Of).ToImmutableList()
                        // "Each aura attached to a creature deals 2 damage to the creature it's attached to" (Aura Barbs): what the one dealing is on.
                        : each && source is { } worn && portion.To is ObjectSelector { Quantifier: Quantifier.Attached } ? (game.State.Object(worn)?.AttachedTo is { } wearer ? [TargetRef.Of(wearer)] : [])
                        // "… to the other": of two that each deal damage, the one that isn't dealing.
                        : each && sources.Count == 2 && portion.To is ObjectSelector { Quantifier: Quantifier.Rest } && source is { } mine ? sources.Where(x => x != mine).Select(TargetRef.Of).ToImmutableList()
                        : OneOfTheTwo.Of(portion.To, ctx) ?? Resolver.Targets(portion.To, ctx);
                    // "It deals that much damage to each other creature and each player": other than what deals it, where
                    // that isn't the effect's own source (which "other" is read against).
                    if (source is { } otherThan && otherThan != ctx.Source && (portion.To is ObjectSelector { Other: true } || portion.To is Union { Members: var members } && members.Any(m => m is ObjectSelector { Other: true })))
                        targets = targets.Where(t => !t.IsObject || t.Object != otherThan).ToImmutableList();
                    // "Whenever equipped creature deals damage to a blocking creature, this equipment deals that much damage to each other creature"
                    // (Kusari-Gama): of a thing that is no creature, other than the creature the trigger is about.
                    else if (ctx.TriggerSubject is { IsObject: true } struck && portion.To is ObjectSelector { Other: true, Filter.Kinds: [{ Value: "Creature" }] }
                        && ctx.Source is { } thing && (game.State.Object(thing) ?? game.State.LastKnownOf(thing)) is { } dealingThing && !Characteristics.Of(game.State, dealingThing).IsCreature)
                        targets = targets.Where(t => t != struck).ToImmutableList();
                    // "Whenever an opponent sacrifices an artifact, this creature deals 2 damage to them" (Vengeful Tracker): what is gone can't be dealt damage, so the player who had it.
                    if (portion.To is Reference { Binding: null, Text: "them" } && targets is [{ IsObject: true, Object: { } gone }] && game.State.Object(gone) is not { Zone: Zone.Battlefield }
                        && game.State.LastKnownOf(gone) is { } had)
                        targets = [TargetRef.Of(had.Controller)];
                    // "Deals damage to each player equal to the number of lands they control": each player's own amount.
                    if (damage.Divided is null && targets.Count >= 1 && targets.All(x => x.IsPlayer) && MentionsThatPlayer(portion.Amount))
                    {
                        foreach (var player in targets)
                            if (Quantities.Evaluate(portion.Amount, own with { Last = [player], Acting = player.Player }) is > 0 and var share)
                            {
                                if (together is not null)
                                    together.Add((source.Value, player, share));
                                else if (inParts is not null)
                                    inParts.Add(source, player, share);
                                else
                                    game.DealDamage(source, player, share, combat: false);
                                total += share;
                                hit.Add(player);
                            }
                        continue;
                    }
                    // "An amount of damage of your choice": chosen now, up to the chooser's life total.
                    var amount = portion.Amount is Special { Kind: "AnyNumber" }
                        ? game.Decide(new ChooseNumber(ctx.Controller, "Choose an amount of damage", 0, Math.Max(0, game.State.Player(ctx.Controller).Life))).Number
                        // "Damage equal to the number of charge counters on it to target player and that much damage to up to one target creature" (Dragonspark Reactor).
                        : said is not null && portion.Amount is Special { Kind: "ThatMuch" } ? said
                        : Quantities.Evaluate(portion.Amount, own);
                    if (amount is null)
                    {
                        game.Skip(portion.Amount, "amount not evaluable");
                        continue;
                    }
                    said = amount;
                    // "Divided as you choose among one, two, or three targets": as was said as it was put on the stack.
                    // ("Divided as its controller chooses among any number of those wolves": any of them may get none.)
                    // ("Divided evenly, rounded down" (Fireball): as much to each, and nothing of the remainder.)
                    var shares = damage.Divided == "EvenlyRoundedDown" && targets.Count > 0
                        ? targets.Select(_ => amount.Value / targets.Count).ToList()
                        : damage.Divided is not null && targets.Count > 0
                        ? (damage.Divided == "AsItsControllerChooses" && source is { } divider && game.State.Object(divider) is { } dividing
                            ? game.Divide(dividing.Controller, amount.Value, targets, source, least: 0) : game.SharesOf(ctx.Controller, amount.Value, targets, ctx.Source))
                        : targets.Select(_ => amount.Value).ToList();
                    for (var n = 0; n < targets.Count; n++)
                    {
                        if (shares[n] <= 0)
                            continue;
                        // "Excess damage is dealt to that creature's controller instead": the creature is dealt what's lethal to it
                        // (1 from a source with deathtouch), and its controller the rest, at once.
                        if (redirecting && targets[n].IsObject && game.State.Object(targets[n].Object.Value) is { Zone: Zone.Battlefield } victim
                            && Characteristics.Of(game.State, victim).IsCreature
                            && Game.LethalDamage(game.State, victim, game.DealsWithDeathtouch(source)) is { } lethal && shares[n] > lethal)
                        {
                            var beyond = shares[n] - lethal;
                            var controller = TargetRef.Of(victim.Controller);
                            game.DealDamage(source, targets[n], lethal, combat: false);
                            game.DealDamage(source, controller, beyond, combat: false);
                            excess += beyond;
                            total += shares[n];
                            hit.Add(targets[n]);
                            continue;
                        }
                        // "Each creature deals damage equal to its power": several sources' damage dealt at once (615.7), its excess
                        // counted against what the others deal the same creature too.
                        if (together is not null)
                        {
                            var already = together.Where(x => x.Target == targets[n]).Sum(x => x.Amount);
                            if (targets[n].IsObject && game.State.Object(targets[n].Object.Value) is { } victim2 && Characteristics.Of(game.State, victim2) is { IsCreature: true } victimTraits)
                                excess += Math.Max(0, shares[n] - Math.Max(0, victimTraits.Toughness - victim2.Damage - already));
                            together.Add((source.Value, targets[n], shares[n]));
                        }
                        else if (inParts is not null)
                            inParts.Add(source, targets[n], shares[n]);
                        else
                            Deal(source, targets[n], shares[n]);
                        total += shares[n];
                        hit.Add(targets[n]);
                    }
                }
                if (together is { Count: > 0 })
                    game.DealDamageAtOnce(together, combat: false);
                inParts?.Deal(Deal);
                // ("Each player dealt damage this way", "the damage dealt this way": what was dealt, not what was prevented, and doubled where it was.)
                return ctx with { LastAmount = total == 0 ? 0 : game.Log.Skip(beforeDamage).OfType<DamageDealt>().Sum(x => x.Amount), Excess = excess, Last = hit.Count > 0 ? hit.ToImmutableList() : ctx.Last };
            }

            case Draw draw:
            {
                var count = Quantities.Evaluate(draw.Count, ctx) ?? 1;
                var before = game.Log.Count;
                var drawing = Resolver.Players(draw.Player, ctx);
                // "Each player discards all the cards in their hand, then draws that many cards minus one" (Dark Deal): as many as each discarded.
                var ofTheirOwn = drawing.Count > 1 && draw.Count is not Special && ctx.Bindings?.GetValueOrDefault(ThisWayKey("DiscardedThisWay")) is not null
                    && MTGRulesIR.Lowering.NodeWalker.Nodes(draw.Count).Any(x => x is Special { Kind: "ThatMany" });
                foreach (var player in drawing)
                {
                    if (ofTheirOwn)
                        count = Math.Max(0, Quantities.Evaluate(draw.Count, ctx with { LastAmount = ctx.Bindings[ThisWayKey("DiscardedThisWay")].Count(x => x.IsObject && state.Object(x.Object.Value)?.Owner == player) }) ?? 0);
                    var take = draw.UpTo && count > 0 ? Math.Clamp(game.Decide(new ChooseNumber(player, "Draw how many cards?", 0, count)).Number, 0, count) : count;
                    if (take > 0)
                        game.Draw(player, take);
                }
                // "Draw a card and reveal it. If it isn't a land card, discard it": "it" is what was drawn.
                var drawn = game.Log.Skip(before).OfType<Drew>().Where(x => x.Card is not null).Select(x => TargetRef.Of(x.Card.Value)).ToImmutableList();
                return drawn.Count > 0 ? ctx with { LastAmount = drawn.Count, Last = drawn, Affected = drawn } : ctx with { LastAmount = 0 };
            }

            // "Note the type of mana spent to pay this activation cost": the color the activation's mana was, as the source's chosen color
            // (colorless mana notes nothing).
            // Life bidding: you open, then in turn order each other bidder may top the high bid, until it stands.
            case BidLife bid:
            {
                var you = ctx.Controller;
                var bidders = (bid.Bidders is null ? state.Players.Select(x => x.Id).ToImmutableList() : Resolver.Players(bid.Bidders, ctx)).Append(you).Distinct().ToList();
                var order = new List<PlayerId> { you };
                for (var next = state.NextInTurnOrder(you); next != you && order.Count < state.Players.Length; next = state.NextInTurnOrder(next))
                    if (bidders.Contains(next))
                        order.Add(next);
                var high = bid.Opening is null
                    ? Math.Max(0, game.Decide(new ChooseNumber(you, "Start the bidding at", 0, Math.Max(0, state.Player(you).Life) + 20)).Number)
                    : Quantities.Evaluate(bid.Opening, ctx) ?? 0;
                var leader = you;
                game.Emit(new ChoiceMade(you, "Bid", high.ToString()));
                for (var at = 1 % order.Count; order.Count > 1; at = (at + 1) % order.Count)
                {
                    var bidder = order[at];
                    if (bidder == leader)
                        break;
                    // The bids offered run to twenty past the bidder's life; past that they're done (a player told yes to everything
                    // would otherwise bid without end).
                    if (high >= state.Player(bidder).Life + 20 || !game.Decide(new YesNo(bidder, $"Top the high bid of {high} life?")).Yes)
                    {
                        // The high bid stands once every other bidder in turn declines to top it.
                        if (order[(at + 1) % order.Count] == leader)
                            break;
                        continue;
                    }
                    var cap = state.Player(bidder).Life + 20;
                    high = Math.Clamp(game.Decide(new ChooseNumber(bidder, "Bid", high + 1, cap)).Number, high + 1, cap);
                    leader = bidder;
                    game.Emit(new ChoiceMade(bidder, "Bid", high.ToString()));
                }
                game.LastOptionalTaken = leader == you;
                ctx = ctx with { X = high, LastAmount = high, Last = [TargetRef.Of(leader)] };
                if (bid.Binding is { } bidderBinding)
                {
                    if (ctx.Bindings is null)
                        ctx = ctx with { Bindings = [] };
                    ctx.Binds[bidderBinding] = [TargetRef.Of(leader)];
                }
                return ctx;
            }

            // Each player secretly chooses a number (each asked without seeing the others'), then all are revealed.
            // "Secretly choose a number between 1 and 5 that hasn't been chosen. If you do, an opponent guesses …" (The Toymaker's Trap): the
            // numbers chosen before are kept on the source.
            case GuessTheNumber guessing when ctx.Source is { } trap:
            {
                var chosenBefore = (state.Object(trap)?.Chosen("SecretlyChosen") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries);
                var open = Enumerable.Range(guessing.Min, guessing.Max - guessing.Min + 1).Where(x => !chosenBefore.Contains(x.ToString())).ToList();
                if (open.Count == 0 || state.OpponentsOf(ctx.Controller).ToList() is not [var guesser, ..])
                    return ctx;
                var picked = open[Math.Clamp(game.Decide(new ChooseOne(ctx.Controller, "Secretly choose a number", open.Select(x => x.ToString()).ToImmutableList())).Index, 0, open.Count - 1)];
                var all = Enumerable.Range(guessing.Min, guessing.Max - guessing.Min + 1).ToList();
                var guessed = all[Math.Clamp(game.Decide(new ChooseOne(guesser, "Guess the number chosen", all.Select(x => x.ToString()).ToImmutableList())).Index, 0, all.Count - 1)];
                game.Emit(new ChoiceRecorded(trap, "SecretlyChosen", string.Join(",", chosenBefore.Append(picked.ToString()))));
                game.Emit(new ChoiceMade(guesser, "Guess", guessed.ToString()));
                game.NoteGuessOrPile(guesser);
                return Execute(guessed == picked ? guessing.Right : guessing.Wrong, ctx with { LastAmount = guessed });
            }

            case SecretNumbers secret:
            {
                var least = Math.Max(0, secret.Min);
                var chosen = state.PlayersInGame.ToDictionary(p => p, p => Math.Max(least, game.Decide(new ChooseNumber(p, "Secretly choose a number", least, Math.Max(least, secret.Max ?? Math.Max(0, state.Player(p).Life) + 20))).Number));
                foreach (var (player, number) in chosen)
                    game.Emit(new ChoiceMade(player, "Number", number.ToString()));
                if (secret.EachLosesTheirs)
                    foreach (var (player, number) in chosen)
                        game.ChangeLife(player, -number, "lose", ctx.Source);
                var highest = chosen.Count == 0 ? 0 : secret.Lowest ? chosen.Values.Min() : chosen.Values.Max();
                var those = chosen.Where(x => x.Value == highest).Select(x => TargetRef.Of(x.Key)).ToImmutableList();
                game.LastOptionalTaken = secret.Match == true ? chosen.Values.Distinct().Count() == 1 : those.Contains(TargetRef.Of(ctx.Controller));
                ctx = ctx with { X = highest, LastAmount = highest, Last = those };
                // "Each player who didn't choose the lowest number …" (Wheel of Misfortune).
                if (secret.NotLowestBinding is { } others)
                {
                    if (ctx.Bindings is null)
                        ctx = ctx with { Bindings = [] };
                    ctx.Binds[others] = chosen.Where(x => x.Value != chosen.Values.Min()).Select(x => TargetRef.Of(x.Key)).ToImmutableList();
                }
                if (secret.Binding is { } highestBinding)
                {
                    if (ctx.Bindings is null)
                        ctx = ctx with { Bindings = [] };
                    ctx.Binds[highestBinding] = those;
                }
                return ctx;
            }

            // Rounds of paying life, in turn order from you, until a round in which no one pays; then each player's part, X what they paid.
            // (Paying all of one's life is legal but loses the game, and isn't offered: a narrower but legal choice.)
            case PayLifeRounds rounds:
            {
                var order = new List<PlayerId> { ctx.Controller };
                for (var next = state.NextInTurnOrder(ctx.Controller); next != ctx.Controller && order.Count < state.Players.Length; next = state.NextInTurnOrder(next))
                    order.Add(next);
                var paid = order.ToDictionary(p => p, _ => 0);
                for (var round = 0; round < 20; round++)
                {
                    var anyone = false;
                    foreach (var payer in order)
                    {
                        var most = Math.Max(0, game.State.Player(payer).Life - 1);
                        var amount = most == 0 ? 0 : Math.Clamp(game.Decide(new ChooseNumber(payer, "Pay how much life", 0, most)).Number, 0, most);
                        if (amount <= 0)
                            continue;
                        game.ChangeLife(payer, -amount, "cost");
                        paid[payer] += amount;
                        anyone = true;
                    }
                    if (!anyone)
                        break;
                }
                foreach (var payer in order)
                    Execute(rounds.Then, ctx with { Controller = payer, Acting = payer, X = paid[payer], LastAmount = paid[payer] });
                return ctx;
            }

            case ReorderGraveyardAtRandom reorder:
                foreach (var whose in Resolver.Players(reorder.Player, ctx))
                    game.Emit(new GraveyardReordered(whose, state.Player(whose).Graveyard.OrderBy(_ => game.Rng.Next()).ToImmutableList()));
                return ctx;

            case NoteManaType:
                if (ctx.Source is { } manaNoter && ctx.SpentColors is { Count: > 0 } spentTypes)
                    game.Emit(new ChoiceRecorded(manaNoter, "Color", spentTypes.First().ToString()));
                // (The type of mana, not its color: colorless is one, Jeweled Amulet.)
                else if (ctx.Source is { } typeNoter && state.Stack.FirstOrDefault(x => x.Id == game.ResolvingItem)?.SpentToActivate is { Colorless: > 0 })
                    game.Emit(new ChoiceRecorded(typeNoter, "Color", Game.ColorlessNoted));
                else
                    game.Skip(new NoteManaType(), "no mana spent");
                return ctx;

            // "Note your life total": recorded on the source as its chosen number.
            case NoteNumber note:
            {
                var noted = Quantities.Evaluate(note.Amount, ctx);
                if (noted is null)
                {
                    game.Skip(note.Amount, "amount not evaluable");
                    return ctx;
                }
                if (ctx.Source is { } noter)
                    game.Emit(new ChoiceRecorded(noter, "Number", noted.Value.ToString()));
                return ctx with { LastAmount = noted.Value };
            }

            case GainLife gain:
            {
                var amount = Quantities.Evaluate(gain.Amount, ctx);
                if (amount is null)
                {
                    game.Skip(gain.Amount, "amount not evaluable");
                    return ctx;
                }
                // 107.1b: a negative amount ("life equal to its power" of a -1/1) is 0, neither gained nor lost.
                amount = Math.Max(0, amount.Value);
                foreach (var player in Resolver.Players(gain.Player, ctx))
                    game.ChangeLife(player, amount.Value, "gain", ctx.Source);
                return ctx with { LastAmount = amount.Value };
            }

            case LoseLife lose:
            {
                var amount = Quantities.Evaluate(lose.Amount, ctx);
                // "Defending player loses half their life": theirs, though nothing said before is "that player".
                if (amount is null && Resolver.Players(lose.Player, ctx) is [var single])
                    amount = Quantities.Evaluate(lose.Amount, ctx with { Acting = single });
                if (amount is null)
                {
                    game.Skip(lose.Amount, "amount not evaluable");
                    return ctx;
                }
                // 107.1b: Marionette Master at -1/1 made its target gain 1 life rather than lose none.
                amount = Math.Max(0, amount.Value);
                var lost = 0;
                var losers = Resolver.Players(lose.Player, ctx);
                // "Each player tied for fewest loses half their life": each one's own life read for them. ("Defending player loses 1 life
                // for each card in their graveyard" (Guiltfeeder): theirs, and not that of the player whose creature attacks. "Target opponent
                // loses life equal to the amount of life they lost this turn" (Astarion): the target's, and not that of the player whose end step it is.)
                var theirs = (losers.Count > 1 || lose.Player is PlayerSelector { Kind: PlayerKind.DefendingPlayer or PlayerKind.TargetPlayer or PlayerKind.TargetOpponent }) && MTGRulesIR.Lowering.NodeWalker.Nodes(lose.Amount).Any(n => n is PlayerSelector { Kind: PlayerKind.ThatPlayer });
                // "Each player reveals the top card of their library, loses life equal to that card's mana value" (Duskmantle Seer): of their own card.
                var eachTheirCard = losers.Count > 1 && lose.Amount is CharacteristicOf { Of: ObjectSelector { Quantifier: Quantifier.Those } }
                    && ctx.Affected?.Where(x => x.IsObject).Select(x => state.Object(x.Object.Value)?.Owner).Distinct().Count() > 1;
                foreach (var player in losers)
                {
                    var before = game.State.Player(player).Life;
                    if (theirs && Quantities.Evaluate(lose.Amount, ctx with { Acting = player }) is { } own)
                        amount = Math.Max(0, own);
                    if (eachTheirCard)
                    {
                        var shown = ctx.Affected.Where(x => x.IsObject && state.Object(x.Object.Value)?.Owner == player).ToImmutableList();
                        amount = shown.IsEmpty ? 0 : Math.Max(0, Quantities.Evaluate(lose.Amount, ctx with { Affected = shown, Last = shown }) ?? 0);
                    }
                    game.ChangeLife(player, -amount.Value, "lose", ctx.Source);
                    lost += Math.Max(0, before - game.State.Player(player).Life);
                }
                return ctx with { LastAmount = lost };
            }

            case SetLifeTotal set:
            {
                var amount = Quantities.Evaluate(set.Amount, ctx);
                if (amount is null)
                    return Skipped(game, set, "amount not evaluable", ctx);
                foreach (var player in Resolver.Players(set.Player, ctx))
                    game.ChangeLife(player, amount.Value - state.Player(player).Life, "set");
                return ctx;
            }

            // Each of the two gains or loses the difference, so that each has the total the other had.
            case ExchangeLifeTotals exchange:
            {
                var players = Resolver.Players(exchange.Players, ctx).Concat(exchange.With is null ? [] : Resolver.Players(exchange.With, ctx)).Distinct().ToList();
                // "Redistribute any number of players' life totals" (Reverse the Sands).
                if (exchange.With is null && exchange.Players is PlayerSelector { Kind: PlayerKind.EachPlayer } && players.Count >= 2)
                {
                    var pool = players.Select(p => state.Player(p).Life).ToList();
                    var assignments = new List<(PlayerId Player, int Life)>(players.Count);
                    foreach (var p in players)
                    {
                        var idx = pool.Count == 1 ? 0
                            : Math.Clamp(game.Decide(new ChooseOne(ctx.Controller, $"Choose life total for {state.Player(p).Name}", pool.Select(l => l.ToString()).ToImmutableList())).Index, 0, pool.Count - 1);
                        assignments.Add((p, pool[idx]));
                        pool.RemoveAt(idx);
                    }
                    foreach (var (p, life) in assignments)
                        game.ChangeLife(p, life - state.Player(p).Life, "set");
                    return ctx;
                }
                if (players.Count != 2)
                    return ctx;
                var (first, second) = (state.Player(players[0]).Life, state.Player(players[1]).Life);
                // One who can't gain (or lose) the difference: no life totals are exchanged (119.7, 119.8).
                if (!game.CanBecome(players[0], second) || !game.CanBecome(players[1], first))
                    return ctx with { LastAmount = 0 };
                game.ChangeLife(players[0], second - first, "set");
                game.ChangeLife(players[1], first - second, "set");
                // "If you lost life this way, draw that many cards": what the first player lost.
                return ctx with { LastAmount = Math.Max(0, first - game.State.Player(players[0]).Life) };
            }

            // "Target unblocked attacking creature becomes blocked": blocked from here on, with nothing blocking it.
            case BecomeBlocked blocked:
            {
                var attackers = Resolver.ForEffect(blocked.Objects, ctx).Where(id => state.Object(id) is { Zone: Zone.Battlefield, Attacking: true }).ToImmutableList();
                foreach (var id in attackers)
                    if (!History.WasBlocked(game.State, id))
                        game.Emit(new BecameBlocked(id));
                return ctx with { Last = attackers.Select(TargetRef.Of).ToImmutableList(), Affected = attackers.Select(TargetRef.Of).ToImmutableList() };
            }

            // "Exchange target opponent's life total with this creature's toughness": the life total becomes the toughness and the toughness the life total.
            case ExchangeLifeWithStat exchange:
            {
                // With the creature gone nothing is exchanged: no total changes for what it was.
                if (exchange.Stat.Of is Self && ctx.Source is { } its && (state.Object(its) is not { Zone: Zone.Battlefield } || SourceIsAnother(game, state, its)))
                    return ctx;
                if (Resolver.Players(exchange.Player, ctx) is not [var player] || Quantities.Evaluate(exchange.Stat, ctx) is not { } stat)
                    return ctx;
                var life = state.Player(player).Life;
                if (!game.CanBecome(player, stat))
                    return ctx;
                game.ChangeLife(player, stat - life, "set");
                return Execute(new SetStats(exchange.Stat.Of, exchange.Stat.Characteristic, new Fixed(life)), ctx);
            }

            case Destroy destroy:
            {
                // "Destroy one of them at random": of all it could be, not one its controller picks.
                var objects = destroy is { Manner: "AtRandom", Objects: ObjectSelector { Quantifier: Quantifier.Count } random }
                    ? AtRandom(random, ctx)
                    : Resolver.ForEffect(Destructible(destroy.Objects), ctx);
                var unregenerable = destroy.Manner == "CantBeRegenerated" || RegenerationBarredAfter(game, destroy);
                var affected = game.DestroyTogether(objects.ToList(), unregenerable).Select(TargetRef.Of).ToList();
                return ctx with { Affected = affected.ToImmutableList(), Last = objects.Select(TargetRef.Of).ToImmutableList() };
            }

            // 610.3c: "exile target creature until this leaves the battlefield" with this already gone as it resolves exiles nothing.
            case Exile { Until: UntilThisLeaves or UntilEvent { Event: ObjectEvent { Subject: Self, Events: ["LeavesTheBattlefield" or "LeaveTheBattlefield"] } } }
                when ctx.Source is { } until && state.Object(until) is not { Zone: Zone.Battlefield }:
                return ctx with { Affected = [], Last = [] };

            case Exile exile:
            {
                // "Exile a card from your graveyard at random" (Storm of Memories, Sin): no one chooses it, as where the words stand by the card.
                var exiling = exile is { Manner: "AtRandom", Objects: ObjectSelector { Quantifier: Quantifier.Any or Quantifier.Count } chance }
                    ? chance with { Filter = (chance.Filter ?? new ObjectFilter()) with { Qualifiers = [.. chance.Filter?.Qualifiers ?? [], new Qualifier("AtRandom", false, "Manner")] } } : exile.Objects;
                var objects = (exiling is ObjectSelector totaled && Game.AtLeastInAll(totaled) is not null ? game.ChooseWorth(totaled, ctx)
                    : Resolver.ForEffect(exiling, ctx)).Where(id => DescribedIn(exiling) || state.Object(id) is not { } obj || !MovedSinceTriggered(game, state, obj) && !SourceHidden(game, state, obj) && !SourceLeftSince(game, state, id) && !(exiling is Self && GivenForItself.Is(game, state, id))).ToImmutableList();
                var fromHand = objects.Where(id => state.Object(id) is { Zone: Zone.Hand }).ToImmutableHashSet();
                var fromGraveyard = objects.Where(id => state.Object(id) is { Zone: Zone.Graveyard }).ToImmutableHashSet();
                // ("Each opponent … exiles the top card of their library face down. You may look at and play those cards" (Ixhel), Outrageous Robbery: not one of theirs to look at.)
                var unseenByThem = exile.Manner == "FaceDown" && ctx.Source is { } whoseEffect && (state.Object(whoseEffect) ?? state.LastKnownOf(whoseEffect))?.Controller is { } whose && whose != ctx.Controller
                    ? objects.Where(id => state.Object(id) is { Zone: Zone.Library }).ToImmutableHashSet() : [];
                foreach (var id in objects)
                    game.MoveToZone(id, Zone.Exile);
                // "Exile it face down": a card only the one who exiled it knows.
                if (exile.Manner == "FaceDown")
                    foreach (var id in objects.Where(id => game.State.Object(id) is { Zone: Zone.Exile }))
                        game.Emit(Unlooked.TryGetValue(exile, out _) || unseenByThem.Contains(id) ? new TurnedFace(id, true, Unseen: true) : new TurnedFace(id, true, ctx.Controller));
                // "Exile a card from your hand face down. It becomes foretold. Its foretell cost is its mana cost reduced by {2}"; or for its own foretell cost (The Foretold Soldier).
                if (exile.Manner is "Foretold" or "BecomesForetold")
                    foreach (var id in objects.Where(id => game.State.Object(id) is { Zone: Zone.Exile }))
                        game.BecomeForetold(id, reduced: exile.Manner == "Foretold");
                // "Exile this with three time counters on it."
                if (exile.WithCounters is { } timed && (Quantities.Evaluate(timed.Count, ctx) ?? 1) is > 0 and var counters)
                    foreach (var id in objects.Where(id => game.State.Object(id) is { Zone: Zone.Exile }))
                        game.Emit(new CountersChanged(id, timed.Kind, counters));
                if (ctx.Source is { } exiler && game.State.Object(exiler) is { } by)
                    foreach (var card in objects.Select(game.State.Object).Where(x => x is { Zone: Zone.Exile }))
                        game.Emit(new ExiledWith(new ExileLink(exiler, by.ZoneChangeCount, card.Id, card.ZoneChangeCount, ctx.Acting, ctx.Controller)));
                // "Exile target creature until this leaves the battlefield" or "until target enchantment you control leaves the battlefield" (Calix, Destiny's Hand).
                ObjectId? linkedHost = exile.Until switch
                {
                    UntilThisLeaves or UntilEvent { Event: ObjectEvent { Subject: Self, Events: ["LeavesTheBattlefield" or "LeaveTheBattlefield"] } } => ctx.Source,
                    UntilEvent { Event: ObjectEvent { Subject: ObjectSelector { Quantifier: Quantifier.Target } hostTarget, Events: ["LeavesTheBattlefield" or "LeaveTheBattlefield"] } } =>
                        Resolver.Chosen(hostTarget, hostTarget.Binding, ctx).FirstOrDefault(x => x.IsObject).Object,
                    _ => null,
                };
                // "Until an opponent becomes the monarch" (Palace Jailer): whether or not this is still there.
                if (exile.Until is UntilEvent { Event: PlayerEvent { Event: "BecomesTheMonarch" } } && ctx.Source is { } jailer
                    && objects.Select(game.State.Object).Where(x => x is { Zone: Zone.Exile }).Select(x => (x.Id, x.ZoneChangeCount)).ToImmutableList() is { Count: > 0 } jailed)
                    game.Emit(new LinkedExileCreated(new LinkedExile(jailer, -1, jailed) { MonarchNot = ctx.Controller }));
                if (linkedHost is { } keeper && game.State.Object(keeper) is { Zone: Zone.Battlefield } holder)
                {
                    var exiled = objects.Select(game.State.Object).Where(x => x is { Zone: Zone.Exile }).Select(x => (x.Id, x.ZoneChangeCount)).ToImmutableList();
                    if (exiled.Count > 0)
                        game.Emit(new LinkedExileCreated(new LinkedExile(keeper, holder.ZoneChangeCount, exiled, fromHand.Count > 0 ? fromHand : null) { FromGraveyard = fromGraveyard.Count > 0 ? fromGraveyard : null }));
                }
                // "Exile any number of cards from your hand face down. Put that many cards from the top of your library into your
                // hand" (Scroll Rack): how many were exiled.
                return ctx with { Affected = objects.Select(TargetRef.Of).ToImmutableList(), Last = objects.Select(TargetRef.Of).ToImmutableList(),
                    LastAmount = objects.Count(id => game.State.Object(id) is { Zone: Zone.Exile }) };
            }

            case Sacrifice sacrifice:
            {
                // "Sacrifice this creature" within a quoted ability names the creature as its own subject: its controller does.
                var players = sacrifice.Player is Self ? [] : Resolver.Players(sacrifice.Player, ctx);
                // (Not for "any number of target players each … sacrifice a creature", Priest of Forgotten Gods, with no target chosen: no one does.)
                // (Nor for "each player who tapped a land for mana this turn sacrifices a land" (Desolation), "each opponent who lost life this turn"
                // (Papalymo Totolymo), where nobody did: you sacrificed one.)
                if (players.Count == 0 && sacrifice.Player is not (ObjectSelector { Quantifier: Quantifier.Target or Quantifier.Each } or PlayerSelector { Kind: PlayerKind.TargetPlayer or PlayerKind.TargetOpponent } or PlayerSelector { Where: not null }))
                    players = [ctx.Controller];
                List<TargetRef> affected = [];
                foreach (var player in players)
                {
                    // "Spells and abilities your opponents control can't cause you to sacrifice permanents."
                    // Whose spell or ability this is: the controller of its source, whoever the text has doing the sacrificing.
                    if ((ctx.Source is { } causing && (state.Object(causing) ?? state.LastKnownOf(causing)) is { } cause ? cause.Controller : ctx.Controller) != player && game.Barred(player, Game.BeMadeToSacrifice))
                        continue;
                    // "Each opponent sacrifices a creature with the greatest power among creatures that player controls": "that player" is the one sacrificing.
                    var chosen = ChooseFromSelector(sacrifice.Objects, player, players.Count > 1 || sacrifice.Player is PlayerSelector { Kind: not PlayerKind.You } ? ctx with { Last = [TargetRef.Of(player)], Acting = player } : ctx, "Sacrifice", mustControl: true,
                        // "Destroy target land. If that land was legendary, its controller sacrifices another land" (Feast of Worms): a spell's "another" is another than its targets, which may still be there.
                        taken: sacrifice.Objects is ObjectSelector { Other: true } && ctx.Source is { } spell && state.Object(spell) is { Zone: Zone.Stack } ? [.. ctx.TargetsBySelector.Values.SelectMany(x => x).Where(x => x.IsObject).Select(x => x.Object.Value)] : null);
                    foreach (var id in chosen)
                        if (game.Sacrifice(player, id))
                            affected.Add(TargetRef.Of(id));
                }
                // "Sacrifice another creature. You gain x life and draw x cards, where x is that creature's power" (Disciple of Bolas): with
                // none sacrificed there is no "that creature", and it isn't the one the trigger is about.
                if (sacrifice.Objects is ObjectSelector { Quantifier: Quantifier.Any, Binding: { } sacrificedOne })
                    ctx.Binds[sacrificedOne] = affected.ToImmutableList();
                // "When {this} deals combat damage to a player, sacrifice it and create that many Treasure tokens" (RMS Titanic): the
                // damage, as one permanent sacrificed is no number to speak of.
                return ctx with { Affected = affected.ToImmutableList(), Last = affected.ToImmutableList(), LastAmount = sacrifice.Objects is Self && affected.Count > 0 && ctx.LastAmount > 0 ? ctx.LastAmount : affected.Count };
            }

            case Tap tap:
            {
                // "That player taps an untapped artifact, creature, or land they control" (Tangle Wire): the player whose
                // permanents they are chooses which, and taps them.
                var tapper = tap.Objects is ObjectSelector { Quantifier: Quantifier.Any or Quantifier.Count, Filter.Controller: { Relation: "Control", Negated: false, Player: not PlayerSelector { Kind: PlayerKind.You } and { } whose } }
                    && Resolver.Players(whose, ctx) is [var only] && only != ctx.Controller
                        ? only : ctx.Controller;
                var objects = Resolver.ForEffect(tap.Objects, tapper == ctx.Controller ? ctx : ctx with { Controller = tapper });
                foreach (var id in objects)
                    game.Tap(id, tapper);
                var tapped = objects.Select(TargetRef.Of).ToImmutableList();
                // "Tap any number of untapped artifacts you control. When you do, this saga deals that much damage …" (Yotia Declares War).
                return ctx with { Last = tapped, Affected = tapped, LastAmount = tap.Objects is ObjectSelector { Count: Special { Kind: "AnyNumber" } } ? tapped.Count : ctx.LastAmount };
            }

            case Untap untap:
            {
                var objects = Resolver.ForEffect(untap.Objects, ctx);
                foreach (var id in objects)
                    game.Untap(id);
                return ctx with { Last = objects.Select(TargetRef.Of).ToImmutableList() };
            }

            // "Simultaneously untaps each tapped artifact, creature, and land they control and taps each untapped one": which is which
            // read once, before any flips.
            case ToggleTapped toggle:
            {
                var objects = Resolver.Objects(toggle.Objects, ctx);
                var wasTapped = objects.Where(id => game.State.Object(id) is { Tapped: true }).ToHashSet();
                foreach (var id in objects)
                    if (wasTapped.Contains(id))
                        game.Untap(id);
                    else
                        game.Tap(id);
                return ctx with { Last = objects.Select(TargetRef.Of).ToImmutableList() };
            }

            case TapOrUntap either:
            {
                var objects = Resolver.Objects(either.Objects, ctx);
                foreach (var id in objects)
                {
                    var obj = game.State.Object(id);
                    if (obj is null)
                        continue;
                    var options = ImmutableList.Create("Tap", "Untap");
                    var tap = game.Decide(new ChooseOne(ctx.Controller, $"Tap or untap {obj.Card.Name}?", options) { Subject = id }).Index == 0;
                    // Said in the log either way: untapping an untapped creature leaves no other trace.
                    game.Emit(new ChoiceMade(ctx.Controller, "tap or untap", tap ? "tap" : "untap", $"Tap or untap {obj.Card.Name}?"));
                    if (tap)
                        game.Tap(id);
                    else
                        game.Untap(id);
                }
                return ctx with { Last = objects.Select(TargetRef.Of).ToImmutableList() };
            }

            // "You control target player during that player's next turn": you make their decisions then (GameState.DecidingFor).
            case ControlPlayer { Period: "Turn" or "CombatPhase" } control:
                foreach (var player in Resolver.Players(control.Player, ctx))
                    // "The second player controls the first player during the first player's next turn": another than you may be the one.
                    if ((control.By is null ? ctx.Controller : Resolver.Players(control.By, ctx).FirstOrDefault(ctx.Controller)) is var commander && player != commander)
                        game.Emit(new PlayerControlGained(player, commander, control.Period));
                return ctx;

            // "That player loses all unspent mana."
            case LoseUnspentMana loses:
                foreach (var player in Resolver.Players(loses.Player, ctx))
                    game.Emit(new PoolEmptied(player));
                return ctx;

            // "Except its name is {this}", "except it doesn't copy that creature's color": read where the copy is made (Game.WithExceptions).
            case KeepsName or KeepsColor:
                return ctx;

            // "For each kind of counter on target permanent or player, give that permanent or player another counter of that kind."
            // "Then for each kind of counter among creatures you control, put a counter of that kind on either of those
            // tokens": the kinds there now, each put once, on whichever of them the controller chooses.
            case AddCounterOfEachKind { Among: not null } fromAmong:
            {
                var kinds = Resolver.Objects(fromAmong.Among, ctx).SelectMany(x => CounterKindsOn(state, TargetRef.Of(x))).Distinct().ToList();
                var receivers = Resolver.ForEffect(fromAmong.On, ctx).Where(x => state.Object(x) is { Zone: Zone.Battlefield }).Select(TargetRef.Of).ToImmutableList();
                if (receivers.Count == 0)
                    return ctx;
                // "For each kind of counter on permanents you control, you may put your choice of a +1/+1 counter or a counter of that
                // kind on this creature": chosen for each.
                if (fromAmong.OrPlusOne == true)
                {
                    foreach (var kind in kinds)
                    {
                        ImmutableList<string> options = [$"A {kind} counter", .. kind == "+1/+1" ? [] : new[] { "A +1/+1 counter" }, "No counter"];
                        var picked = Math.Clamp(game.Decide(new ChooseOne(ctx.Controller, $"For the {kind} counters", options)).Index, 0, options.Count - 1);
                        if (picked < options.Count - 1)
                            game.Emit(new CountersChanged(receivers[0].Object.Value, picked == 0 ? kind : "+1/+1", 1, ctx.Controller));
                    }
                    return ctx with { Last = receivers };
                }
                foreach (var kind in kinds)
                {
                    var onto = receivers.Count == 1 ? receivers[0]
                        : game.Decide(new ChooseTargets(ctx.Controller, $"Put a {kind} counter on", receivers, 1, 1)).Targets?.FirstOrDefault(receivers.Contains) is { IsObject: true } picked ? picked : receivers[0];
                    game.Emit(new CountersChanged(onto.Object.Value, kind, 1, ctx.Controller));
                }
                return ctx with { Last = receivers };
            }

            case AddCounterOfEachKind another:
            {
                foreach (var on in Resolver.Targets(another.On, ctx))
                    if (on.IsPlayer)
                    {
                        if (state.Player(on.Player.Value).Poison > 0)
                            game.Emit(new PoisonChanged(on.Player.Value, 1));
                        if (state.Player(on.Player.Value).Energy > 0)
                            game.Emit(new EnergyChanged(on.Player.Value, 1));
                        foreach (var kind in state.Player(on.Player.Value).Counters?.Where(x => x.Value > 0).Select(x => x.Key).ToList() ?? [])
                            game.Emit(new PlayerCountersChanged(on.Player.Value, kind, 1));
                    }
                    else if (on.IsObject && state.Object(on.Object.Value) is { Zone: Zone.Battlefield } holder)
                        foreach (var kind in holder.CounterMap.Where(x => x.Value > 0 && !Game.IsMarkerCounter(x.Key)).Select(x => x.Key).ToList())
                            // "… or remove one from it": chosen for each kind.
                            game.Emit(new CountersChanged(holder.Id, kind, another.OrRemove && !game.Decide(new YesNo(ctx.Controller, $"Put another {kind} counter on {holder.Card.Name}? (No removes one.)")).Yes ? -1 : 1));
                return ctx;
            }

            case PutCounters put:
            {
                var count = Quantities.Evaluate(put.Counters.Count, ctx) ?? 1;
                var kind = put.Counters.Kind;
                if ((kind is null && put.Counters.Count is null || put.Counters.Count is Special { Kind: "All" }) && (ctx.TriggerSubject is { IsObject: true } ? ctx.TriggerSubject.Value.Object : ctx.Source) is { } had)
                {
                    // "Put its counters on target creature", "put those counters on {this}": each kind (or, of "its +1/+1 counters", the one) the creature that left (the
                    // trigger's subject, else the source) has, or had as it left, by last known information.
                    var holder = state.Object(had) is { Zone: Zone.Battlefield } live ? live : state.LastKnownOf(had) ?? state.Object(had);
                    var counters = holder?.CounterMap.Where(x => !Game.IsMarkerCounter(x.Key) && x.Value > 0 && (kind is null || x.Key == kind)).ToList() ?? [];
                    var receivers = put.Objects is null ? [] : Resolver.ForEffect(put.Objects, ctx);
                    foreach (var id in receivers)
                        foreach (var (each, have) in counters)
                            game.Emit(new CountersChanged(id, each, have, ctx.Controller));
                    return ctx with { Last = receivers.Select(TargetRef.Of).ToImmutableList() };
                }
                if (kind is null)
                    return Skipped(game, put, "counter kind unknown", ctx);
                // The engine's own marks (echo paid) go only on a permanent still there: an unpaid echo's creature, sacrificed,
                // isn't marked in its graveyard.
                if (put.Objects is Self && Game.IsMarkerCounter(kind) && ctx.Source is { } marked && state.Object(marked) is not { Zone: Zone.Battlefield })
                    return ctx;
                // "Sacrifice X creatures: … put X +1/+1 counters on Krav", Krav being one of them: on nothing.
                if (put.Objects is Self && ctx.Source is { } spent && state.Object(spent) is { Zone: Zone.Graveyard } && ctx.Binds.GetValueOrDefault("#cost")?.Contains(TargetRef.Of(spent)) == true)
                    return ctx;
                // "Put an additional counter of that kind on that permanent": of the kind chosen before, if one was.
                if (kind == OfTheChosenKind && (kind = CounterKindOf(kind, ctx)) is null)
                    return ctx;
                // "Whenever this creature deals combat damage to a player, they get four rad counters", "target opponent loses 2
                // life, gets a poison counter": a "they" lowered as the clause's own subject is the player (Resolver.Players), as
                // counters only players get show. The creature had got them.
                if (put.Objects is Self && kind is "poison" or "rad" or "experience" or "energy" or "e" && Resolver.Players(put.Objects, ctx) is { Count: > 0 } they)
                    put = put with { Objects = new PinnedTargets(they.Select(TargetRef.Of).ToImmutableList()) };
                // "Defending player gets a poison counter": a player's counters.
                if (put.Objects is PlayerSelector or Reference or PinnedTargets && Resolver.Targets(put.Objects, ctx).Where(x => x.IsPlayer).ToList() is { Count: > 0 } players)
                {
                    foreach (var player in players)
                        if (kind == "poison")
                            game.Emit(new PoisonChanged(player.Player.Value, count));
                        else if (kind is "energy" or "e")
                            game.Emit(new EnergyChanged(player.Player.Value, count));
                        // "You get an experience counter", "each opponent gets two rad counters".
                        else
                            game.Emit(new PlayerCountersChanged(player.Player.Value, kind, count));
                    return ctx with { Last = players.ToImmutableList() };
                }
                // ("Put a muster counter on this enchantment" (Assemble the Legion), gone by then: a new object where it is now, which gets none.)
                var objects = put.Objects is null or Self && ctx.Source is { } self && SourceIsAnother(game, state, self) ? []
                    : put.Objects is null ? (ctx.Source is { } s ? [s] : []) : Resolver.ForEffect(put.Objects, ctx);
                // "Put a number of +1/+1 counters on each other creature you control equal to that creature's toughness" (Canopy Gargantuan): each its own, as it
                // is before any has them.
                var ofEach = put.Objects is ObjectSelector { Quantifier: Quantifier.Each or Quantifier.All } && ctx.TriggerSubject is not { IsObject: true }
                    && put.Counters.Count is CharacteristicOf { Of: Reference { Binding: null, Text: "that creature" or "that permanent" } } its
                    ? objects.ToDictionary(x => x, x => Quantities.Evaluate(its with { Of = new PinnedObjects([x]) }, ctx) ?? 0) : null;
                // "This ability can't cause the total number of +1/+0 counters on this creature to be greater than four."
                var cap = put.Counters.Cap is { } limit ? Quantities.Evaluate(limit, ctx) : null;
                foreach (var id in objects)
                {
                    var room = cap is { } most ? Math.Min(count, most - (state.Object(id)?.CountersOf(kind) ?? 0)) : ofEach?[id] ?? count;
                    // Sunburst's counters are +1/+1 on a creature, charge counters on anything else.
                    if (room > 0)
                        game.Emit(new CountersChanged(id, kind != "sunburst" ? kind : state.Object(id) is { } burst && burst.Card.IsCreature ? "+1/+1" : "charge", room, ctx.Controller));
                }
                // "Put a deathtouch counter on either of them. Then put a menace counter on either of them" (Call of the Death-Dweller):
                // "them" is both still, not the one chosen first.
                if (put.Objects is ObjectSelector { Quantifier: Quantifier.Any, Filter.With: [Related { Relation: Relation.Among, To: Reference { Binding: null, Text: "them" } }] } && ctx.Last is { Count: > 0 })
                    return ctx;
                return ctx with { Last = objects.Select(TargetRef.Of).ToImmutableList() };
            }

            // "Target opponent loses all counters": the counters players have, poison and energy.
            case RemoveCounters { Counters: { Kind: null, Count: Special { Kind: "All" } }, Objects: PlayerSelector losing }:
            {
                var lost = 0;
                foreach (var player in Resolver.Players(losing, ctx))
                {
                    if (game.State.Player(player) is { Poison: > 0 and var poison })
                    {
                        game.Emit(new PoisonChanged(player, -poison));
                        lost += poison;
                    }
                    if (game.State.Player(player) is { Energy: > 0 and var energy })
                    {
                        game.Emit(new EnergyChanged(player, -energy));
                        lost += energy;
                    }
                    // (And rad, experience and any other: Final Act left them.)
                    foreach (var (kind, have) in (game.State.Player(player).Counters ?? ImmutableDictionary<string, int>.Empty).Where(x => x.Value > 0).ToList())
                    {
                        game.Emit(new PlayerCountersChanged(player, kind, -have));
                        lost += have;
                    }
                }
                return ctx with { LastAmount = lost };
            }

            // "Target player loses all rad counters", "you lose an experience counter": a player's counters of a kind.
            case RemoveCounters { Counters.Kind: { } playerKind, Objects: PlayerSelector or Reference } playerLoses
                when Resolver.Targets(playerLoses.Objects, ctx).Where(x => x.IsPlayer).Select(x => x.Player.Value).ToList() is { Count: > 0 } losers:
            {
                var lost = 0;
                foreach (var player in losers)
                {
                    var have = game.State.Player(player).CountersOf(playerKind);
                    var take = Math.Min(have, playerLoses.Counters.Count is Special { Kind: "All" } ? have : Quantities.Evaluate(playerLoses.Counters.Count, ctx) ?? 1);
                    if (take <= 0)
                        continue;
                    game.Emit(playerKind switch
                    {
                        "poison" => new PoisonChanged(player, -take),
                        "energy" or "e" => new EnergyChanged(player, -take),
                        _ => new PlayerCountersChanged(player, playerKind, -take),
                    });
                    lost += take;
                }
                return ctx with { LastAmount = lost };
            }

            case RemoveCounters { Counters.Kind: null } removeAll:
            {
                // "Remove all counters from …", "remove a counter from …": every kind, or one of any kind.
                var objects = removeAll.Objects is null ? (ctx.Source is { } s ? [s] : []) : Resolver.Objects(removeAll.Objects, ctx);
                var all = removeAll.Counters.Count is Special { Kind: "All" } or null;
                var removed = 0;
                // "Remove any number of counters from among permanents": how many of each kind on each is the remover's to say.
                var anyNumber = removeAll.Counters.Count is Special { Kind: "AnyNumber" };
                var few = all || anyNumber ? int.MaxValue : Quantities.Evaluate(removeAll.Counters.Count, ctx) ?? 1;
                var upToFew = removeAll.Counters.Prefix == "UpTo";
                // "Remove three counters from among creatures you control" (Tayam): of which of them is the remover's to say.
                if (!all && !anyNumber && removeAll.Objects is ObjectSelector { Quantifier: Quantifier.All })
                {
                    removed = CounterRemoval.FromAmong(game, ctx.Controller, objects, null, upToFew ? 0 : few, few);
                    objects = [];
                }
                // "Remove a counter from a permanent you control" (Soul Diviner), "x counters from an artifact or creature you control" (Moxite
                // Refinery): one that has as many, which the remover says. (The first that had any lost it.)
                if (removeAll.Objects is ObjectSelector { Quantifier: Quantifier.Any } && objects.Count > 0)
                {
                    var having = objects.Where(id => state.Object(id)?.CountersInAll >= (all || anyNumber || upToFew ? 1 : Math.Max(few, 1))).Select(TargetRef.Of).ToImmutableList();
                    var one = having.Count <= 1 ? having.FirstOrDefault()
                        : game.Decide(new ChooseTargets(ctx.Controller, few == 1 ? "Remove a counter from" : "Remove counters from", having, 1, 1)).Targets?.Where(having.Contains).ToList() is [var picked, ..] ? picked : having[0];
                    objects = having.Count == 0 ? [] : [one.Object.Value];
                }
                // "Remove up to three counters from target creature": of which kinds is the remover's to say (CounterRemoval).
                if (!all && !anyNumber)
                    foreach (var id in objects)
                        if (state.Object(id) is { } holding)
                            foreach (var (kind, take) in CounterRemoval.Choose(game, ctx.Controller, holding.Card.Name, holding.Controller, holding.CounterMap, few - removed, upToFew, id))
                            {
                                game.Emit(new CountersChanged(id, kind, -take));
                                removed += take;
                            }
                // "… from target artifact, creature, planeswalker, or opponent" (Price of Betrayal, Etched Slith): the opponent's.
                if (!all && !anyNumber && removeAll.Objects is ObjectSelector { Quantifier: Quantifier.Target } orOpponent)
                    foreach (var player in Resolver.Targets(orOpponent, ctx).Where(x => x.IsPlayer).Select(x => x.Player.Value).ToList())
                        foreach (var (kind, take) in CounterRemoval.Choose(game, ctx.Controller, "that player", player, CounterRemoval.Of(state.Player(player)), few - removed, upToFew))
                        {
                            game.Emit(CounterRemoval.Loss(player, kind, take));
                            removed += take;
                        }
                foreach (var id in all || anyNumber ? objects : [])
                    foreach (var (kind, have) in state.Object(id)?.CounterMap.Where(x => x.Value > 0 && !Game.IsMarkerCounter(x.Key)).ToList() ?? [])
                    {
                        var take = anyNumber ? Math.Clamp(game.Decide(new ChooseNumber(ctx.Controller, $"Remove how many {kind} counters from {state.Object(id).Card.Name}?", 0, have, id)).Number, 0, have) : have;
                        if (take <= 0)
                            continue;
                        game.Emit(new CountersChanged(id, kind, -take));
                        removed += take;
                    }
                // "Remove all counters from up to one target permanent or opponent": the opponent's.
                if (all && removeAll.Objects is ObjectSelector { Quantifier: Quantifier.Target } orPlayer)
                    foreach (var player in Resolver.Targets(orPlayer, ctx).Where(x => x.IsPlayer).Select(x => x.Player.Value).ToList())
                    {
                        var (poison, energy) = (game.State.Player(player).Poison, game.State.Player(player).Energy);
                        if (poison > 0)
                            game.Emit(new PoisonChanged(player, -poison));
                        if (energy > 0)
                            game.Emit(new EnergyChanged(player, -energy));
                        removed += poison + energy;
                        foreach (var (kind, have) in (game.State.Player(player).Counters ?? ImmutableDictionary<string, int>.Empty).Where(x => x.Value > 0).ToList())
                        {
                            game.Emit(new PlayerCountersChanged(player, kind, -have));
                            removed += have;
                        }
                    }
                RecordRemoved(game, ctx, removed);
                return ctx with { LastAmount = removed };
            }

            // "Remove up to three stun counters from among all permanents", "two +1/+1 counters from among creatures you control" (Hopeful Initiate),
            // "one or more", "any number of": so many in all, from which of them the remover's choice. (Two were taken from each.)
            case RemoveCounters { Counters: { Kind: not null } counted, Objects: ObjectSelector { Quantifier: Quantifier.All } among } when CounterRemoval.IsFromAmong(counted):
            {
                var (least, most) = CounterRemoval.Bounds(counted, ctx);
                var taken = CounterKindOf(counted.Kind, ctx) is { } amongKind ? CounterRemoval.FromAmong(game, ctx.Controller, Resolver.Objects(among, ctx), amongKind, least, most) : 0;
                RecordRemoved(game, ctx, taken);
                return ctx with { LastAmount = taken };
            }

            case RemoveCounters remove:
            {
                // "Remove that counter": of the kind chosen before, if one was.
                var kind = CounterKindOf(remove.Counters.Kind, ctx);
                if (kind is null)
                    return ctx with { LastAmount = 0 };
                // "Remove a lore counter from each of any number of sagas you control": which ones is the remover's choice.
                var objects = remove.Objects is null ? (ctx.Source is { } s ? [s] : [])
                    // "Remove a +1/+1 counter from each of two creatures you control" (Dyadrine): which two is the remover's.
                    : remove.Objects is ObjectSelector { Count: Special { Kind: "AnyNumber" } } or ObjectSelector { Quantifier: Quantifier.Count } ? Resolver.ForEffect(remove.Objects, ctx)
                    : Resolver.Objects(remove.Objects, ctx);
                // "Remove a +1/+1 counter from a creature you control", "… a time counter from a permanent you control or
                // suspended card you own": from one of them that has such a counter, the remover's choice - not from each.
                if (remove.Objects is ObjectSelector { Quantifier: Quantifier.Any } || remove.Objects is Union { Conjunction: Connective.Or, Members: var anyOf } && anyOf.All(x => x is ObjectSelector { Quantifier: Quantifier.Any }))
                {
                    var having = objects.Where(id => state.Object(id)?.CountersOf(kind) > 0).Select(TargetRef.Of).ToImmutableList();
                    var one = having.Count <= 1 ? having.FirstOrDefault()
                        : game.Decide(new ChooseTargets(ctx.Controller, $"Remove a {kind} counter from", having, 1, 1)).Targets?.Where(having.Contains).ToList() is [var picked, ..] ? picked : having[0];
                    objects = having.Count == 0 ? [] : [one.Object.Value];
                }
                var removed = 0;
                foreach (var id in objects)
                {
                    var have = state.Object(id)?.CountersOf(kind) ?? 0;
                    var count = remove.Counters.Count is Special { Kind: "All" } ? have : Math.Min(have, Quantities.Evaluate(remove.Counters.Count, ctx) ?? 1);
                    // "Remove up to four charge counters from target noncreature artifact" (Gremlin Mine).
                    // ("You may remove any number of +1/+1 counters from this creature", Tetravus: how many is the remover's to say; it was one.)
                    if (remove.Counters.Count is Special { Kind: "AnyNumber" })
                        count = have;
                    if ((remove.Counters.Prefix == "UpTo" || remove.Counters.Count is Special { Kind: "AnyNumber" }) && count > 0)
                        count = Math.Clamp(game.Decide(new ChooseNumber(ctx.Controller, $"Remove how many {kind} counters from {state.Object(id).Card.Name}?", 0, count, id)).Number, 0, count);
                    if (count > 0)
                    {
                        game.Emit(new CountersChanged(id, kind, -count));
                        removed += count;
                    }
                }
                RecordRemoved(game, ctx, removed);
                return ctx with { LastAmount = removed };
            }

            // "Target opponent puts a card from their hand on top of their library", "each player returns a creature they
            // control to its owner's hand": each such player does it, choosing for themselves.
            // "Otherwise, the player casts it without paying its mana cost if able", "… and cast that card without paying its mana
            // cost": what a player does is a cast they make whenever they can, not one they may (an "if you may" is Optional).
            case PlayerDoes { Effect: PlayCard { Free: true, Duration: null, ByPaying: null, If: null } cast } castsIt:
            {
                foreach (var player in Resolver.Players(castsIt.Player, ctx))
                {
                    var theirs = ctx with { Controller = player, Acting = player };
                    var cards = cast.Card is Self ? (ctx.Source is { } own ? [own] : []) : Resolver.Objects(SpellsFromZone(cast.Card), theirs);
                    if (cast.From is { } from && Enum.TryParse<Zone>(from, out var fromZone))
                        cards = cards.Where(id => state.Object(id)?.Zone == fromZone).ToImmutableList();
                    game.GrantPlay(cast, cards, player, theirs, must: true);
                }
                return ctx;
            }

            // "The active player adds {C}{C} for each of your opponents who lost life this turn" (Belbe, Corrupted Observer): your
            // opponents, counted as the ability's controller sees them and not as the player who adds does.
            case PlayerDoes { Player: PlayerSelector { Kind: PlayerKind.ThatPlayer }, Effect: ForEachOf { Effect: AddMana, Count: CountOf { Of: ObjectSelector { Filter.Qualifiers: [{ Quality: "Opponent", Vocabulary: "PlayerIdentity" }] } } counted } each } adds:
                return Execute(adds with { Effect = each with { Count = new Fixed(Quantities.Evaluate(counted, ctx) ?? 0) } }, ctx);

            case PlayerDoes does:
            {
                List<TargetRef> last = [], affected = [], chosen = [];
                var any = false;
                var players = 0;
                var amount = ctx.LastAmount;
                foreach (var player in Resolver.Players(does.Player, ctx))
                {
                    var theirs = ctx with { Controller = player, Acting = player };
                    // "Each player chooses a nonland permanent and puts a doom counter on it" (Eye of Doom): on the one that player chose.
                    if (ctx.Binds.Where(x => x.Key.EndsWith(ChoiceOf(player), StringComparison.Ordinal)).ToList() is { Count: > 0 } own)
                    {
                        theirs = theirs with { Bindings = new Dictionary<string, ImmutableList<TargetRef>>(ctx.Binds) };
                        foreach (var (key, picked) in own)
                            theirs.Binds[key[..^ChoiceOf(player).Length]] = picked;
                    }
                    var done = Execute(does.Effect, theirs);
                    last.AddRange(done.Last ?? []);
                    affected.AddRange(done.Affected ?? done.Last ?? []);
                    chosen.AddRange(done.Chosen ?? []);
                    any = true;
                    // "That player shuffles … then draws that many cards": the amount one player's part left is for what follows.
                    amount = done.LastAmount;
                    players++;
                }
                var mergedChosen = chosen.Count > 0 ? chosen.Distinct().ToImmutableList() : ctx.Chosen;
                if (any && players == 1)
                    return ctx with { Last = last.ToImmutableList(), Affected = affected.ToImmutableList(), Chosen = mergedChosen, LastAmount = amount };
                return any ? ctx with { Last = last.ToImmutableList(), Affected = affected.ToImmutableList(), Chosen = mergedChosen } : ctx;
            }

            case CreateTokens create:
            {
                // "Create twelve of those tokens instead": the tokens the card described earlier.
                if (create.Token is ThoseTokens && ctx.Source is { } describing && state.Object(describing) is { } describer)
                    create = create with { Token = describer.Card.Abilities.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).OfType<CreateTokens>().Select(x => x.Token).FirstOrDefault(x => x is TokenSpec or TokenCopy) ?? create.Token };
                int HowMany(EffectContext of) => (Quantities.Evaluate(create.Count, of) ?? 1) * (create.PerEach is null ? 1 : Quantities.Evaluate(create.PerEach, of) ?? 1);
                var count = HowMany(ctx);
                // "Its controller creates a 3/3 green beast creature token", "target opponent creates …": whoever the effect names, else its controller.
                var creators = create.Player is null ? [ctx.Controller] : Resolver.Players(create.Player, ctx);
                if (create.Token is TokenCopy copy)
                {
                    // "A copy of one of those permanents" (Orvar, the All-Form): any of them, the controller's choice as below.
                    var of = copy.Of is ObjectSelector { Quantifier: Quantifier.Count, Count: Fixed { Value: 1 } } oneOf ? oneOf with { Quantifier = Quantifier.Any, Count = null } : copy.Of;
                    var originals = of is Self ? (ctx.Source is { } own ? [own] : []) : Resolver.Objects(of, ctx);
                    // "A token that's a copy of a nonlegendary enchantment you control" (Calix, Guided by Fate): one of them, the
                    // controller's choice (all three were copied).
                    if (of is ObjectSelector { Quantifier: Quantifier.Any, Count: null or Fixed { Value: 1 } } && originals.Count > 1
                        && originals.All(x => state.Object(x) is { Zone: Zone.Battlefield }))
                    {
                        var copyable = originals.Select(TargetRef.Of).ToImmutableList();
                        var chosen = game.Decide(new ChooseTargets(ctx.Controller, "Choose what the token copies", copyable, 1, 1, ctx.Source)).Targets?.FirstOrDefault(copyable.Contains) is { IsObject: true } pick ? pick : copyable[0];
                        originals = [chosen.Object.Value];
                    }
                    List<TargetRef> copies = [];
                    foreach (var creator in creators)
                    // "Create a token that's a copy of it" of a token that has died and ceased to exist: of it as it last existed.
                    foreach (var original in originals.Select(x => state.Object(x) ?? state.LastKnownOf(x)).Where(x => x is not null))
                        for (var i = 0; i < count; i++)
                        {
                            // "Except it's a 1/1", "except it has haste": what the token copy differs in is part of its copiable values (707.9b).
                            var (copied, rest) = Game.WithExceptions(Game.CopiableCard(original), null, copy.Stats is { Power: null or Fixed, Toughness: null or Fixed } fixedStats ? [new Animate(null, BaseStats: fixedStats), .. copy.Exceptions ?? []] : copy.Exceptions);
                            var token = game.CreateCopyToken(copied, creator);
                            // (A copy of an aura with nothing to enchant wasn't created.)
                            if (game.State.Object(token) is not { Zone: Zone.Battlefield })
                                continue;
                            CreatedWith(game, ctx, [token, .. game.ExtraTokens]);
                            if (copy.Tapped)
                                game.Tap(token);
                            if (copy.Attacking)
                                game.EnterAttacking(token);
                            if (copy.Stats is { } stats && stats is not { Power: null or Fixed, Toughness: null or Fixed })
                                game.Emit(new TemporaryEffectAdded(Hold(new TemporaryEffect(token, 0, 0, [], null, stats), effect, ctx)));
                            // "It" in what the copy differs in is the token, whatever the trigger making it is about.
                            foreach (var exception in rest)
                                Execute(exception, ctx with { Source = token, Last = [TargetRef.Of(token)], TriggerSubject = TargetRef.Of(token) });
                            copies.Add(TargetRef.Of(token));
                            copies.AddRange(game.ExtraTokens.Select(TargetRef.Of));
                            // "A copy of that creature and that's blocking that creature".
                            if (copy.Blocking is { } blocked)
                                EnterBlocking(game, game.ExtraTokens.Prepend(token).ToList(), Resolver.ForEffect(blocked, ctx).Where(x => game.State.Object(x) is { Zone: Zone.Battlefield, Attacking: true }));
                        }
                    return ctx with { Affected = copies.ToImmutableList(), Last = copies.ToImmutableList() };
                }
                if (create.Token is not TokenSpec spec)
                    return Skipped(game, create, "token not described", ctx);
                // "… and return the exiled card to the battlefield" in what the token has (Timothar, Baron of Bats): the card this
                // effect is about, which the token's ability goes on naming once the effect is over.
                if (spec.Abilities is { Count: > 0 } having && having.Any(x => MTGRulesIR.Lowering.NodeWalker.Nodes(x).Any(n => n is Reference { Binding: not null, Text: "the exiled card" })))
                    spec = spec with { Abilities = having.Select(x => (Ability)MTGRulesIR.Lowering.SelfReferenceRepair.Rewrite(x, n =>
                        n is Reference { Binding: not null, Text: "the exiled card" } exiled && Resolver.Objects(exiled, ctx) is [var card] ? exiled with { Binding = CardDefinition.ObjectBindingPrefix + card.Value } : n)).ToList() };
                // "Create an x/x green elemental creature token, where x is …": its size as of now.
                if (spec.Power is not (null or Fixed) && Quantities.Evaluate(spec.Power, ctx) is { } tokenPower)
                    spec = spec with { Power = new Fixed(tokenPower) };
                if (spec.Toughness is not (null or Fixed) && Quantities.Evaluate(spec.Toughness, ctx) is { } tokenToughness)
                    spec = spec with { Toughness = new Fixed(tokenToughness) };
                // "Create a 1/1 creature token of the chosen color and type": what the source recorded as it entered.
                if (ctx.Source is { } chooser && state.Object(chooser) is { } choices)
                {
                    if (spec.ChosenColor && choices.Chosen("Color") is { } chosenColor)
                        spec = spec with { Colors = [chosenColor] };
                    if (spec.ChosenType && (choices.Chosen("CreatureType") ?? choices.Chosen("CardType")) is { } chosenType)
                        spec = spec with { Subtypes = [.. spec.Subtypes ?? [], chosenType] };
                }
                // "Create a royal role token attached to target creature you control": it enters attached to that, and with
                // nothing to be attached to ("up to one target creature", a target that has gone) it isn't made.
                IReadOnlyList<ObjectId?> hosts = [null];
                // "… attached to target opponent" (Selenia's Curse): a player.
                PlayerId? cursed = null;
                if (spec.AttachedTo is PlayerSelector enchanting)
                {
                    cursed = Resolver.Players(enchanting, ctx).Select(x => (PlayerId?)x).FirstOrDefault();
                    if (cursed is null)
                        return ctx with { Affected = [], Last = [] };
                }
                else if (spec.AttachedTo is { } attachedTo)
                {
                    hosts = Resolver.ForEffect(attachedTo, ctx).Where(x => game.State.Object(x) is { Zone: Zone.Battlefield }).Select(x => (ObjectId?)x).ToList();
                    if (hosts.Count == 0)
                        return ctx with { Affected = [], Last = [] };
                }
                // "A 1/1 token that's blocking that creature": the attacker it enters blocking, still attacking (and blocked from then on).
                var blockingWhom = spec.Blocking is null ? [] : Resolver.ForEffect(spec.Blocking, ctx).Where(x => game.State.Object(x) is { Zone: Zone.Battlefield, Attacking: true }).ToList();
                List<TargetRef> made = [];
                // "Each player creates a 1/1 token for each untapped forest they control" (Waiting in the Weeds): each player's own number.
                var ownNumber = create.Player is PlayerSelector { Kind: PlayerKind.EachPlayer or PlayerKind.EachOpponent or PlayerKind.EachOtherPlayer or PlayerKind.Players }
                    && (MentionsThatPlayer(create.PerEach) || MentionsThatPlayer(create.Count));
                var counts = creators.Select(creator => ownNumber ? HowMany(ctx with { Last = [TargetRef.Of(creator)], TriggerSubject = TargetRef.Of(creator), Acting = creator }) : count).ToList();
                foreach (var (creator, number) in creators.Zip(counts).ToList())
                foreach (var host in hosts)
                    for (var i = 0; i < number; i++)
                    {
                        var token = game.CreateToken(spec, creator);
                        CreatedWith(game, ctx, [token, .. game.ExtraTokens]);
                        made.Add(TargetRef.Of(token));
                        // "Twice that many of those tokens are created instead": the further ones are among what was created.
                        made.AddRange(game.ExtraTokens.Select(TargetRef.Of));
                        if (host is { } attachTo)
                            game.Emit(new Attached(token, attachTo));
                        if (cursed is { } toPlayer)
                            foreach (var aura in game.ExtraTokens.Prepend(token).ToList())
                                game.Emit(new Attached(aura, null, toPlayer));
                        EnterBlocking(game, game.ExtraTokens.Prepend(token).ToList(), blockingWhom);
                    }
                return ctx with { Affected = made.ToImmutableList(), Last = made.ToImmutableList() };
            }

            // "You and permanents you control gain hexproof until end of turn" (Surge of Salvation): the player's as well as the permanents'.
            case Pump { Objects: Union { Members: { } together }, Remove: false, Keywords.Count: > 0, Duration: not null } shared
                when together.Any(x => x is PlayerSelector) && !together.All(x => x is PlayerSelector):
            {
                foreach (var player in together.OfType<PlayerSelector>())
                    ctx = Execute(shared with { Objects = player }, ctx);
                var others = together.Where(x => x is not PlayerSelector).ToList();
                return Execute(shared with { Objects = others is [var alone] ? alone : new Union(others, Connective.And) }, ctx);
            }

            // "You gain shroud until end of turn": the player's keyword, held for the time (Game.PlayerHas).
            case Pump { Objects: PlayerSelector gaining, Remove: false, Keywords: { Count: > 0 } gained, Duration: not null } playerPump
                when gained.All(k => CardDefinition.Normalize(k.Keyword) is "Hexproof" || k.Parameter is null && CardDefinition.Normalize(k.Keyword) is "Shroud") && UntilTurn(playerPump.Duration, state, ctx.Controller) is { } gainedUntil:
            {
                var players = Resolver.Players(gaining, ctx);
                if (players.Count > 0)
                    // ("Hexproof from blue and from black", Veil of Summer, is a name for each: "HexproofFromBlue".)
                    foreach (var keyword in gained.SelectMany(KeywordAbilities.NamesOf))
                        game.Emit(new LifeGainBanned(new LifeGainBan(players, gainedUntil == -1 ? null : gainedUntil, Game.PlayerKeyword + keyword)));
                return ctx;
            }

            // "You gain protection from the color of your choice until end of turn", "from everything until your next turn":
            // the player's protection, held for the time under what it is from (Game.PlayerProtectedFrom).
            // ("Choose target opponent. Until that player's next turn, they gain protection from everything": whoever "they" names, Teferi's Reproach.)
            case Pump { Objects: (PlayerSelector or Reference) and var guarded, Remove: false, Keywords: { Count: > 0 } wards, Duration: not null } wardPump
                when (guarded is PlayerSelector || Resolver.Objects(guarded, ctx).Count == 0 && Resolver.Players(guarded, ctx).Count > 0) && wards.All(k => k.Parameter is not null && CardDefinition.Normalize(k.Keyword) == "Protection") && UntilTurn(OfThatPlayer(wardPump.Duration, ctx), state, ctx.Controller) is { } wardedUntil:
            {
                var players = Resolver.Players(guarded, ctx);
                if (players.Count > 0)
                    foreach (var named in wards.SelectMany(k => Keywords.NamesChosenNow(k, ctx, ctx.Controller)).Where(x => x.StartsWith(Keywords.ProtectionFrom, StringComparison.Ordinal)).ToList())
                        game.Emit(new LifeGainBanned(new LifeGainBan(players, wardedUntil == -1 ? null : wardedUntil, Game.PlayerKeyword + named)));
                return ctx;
            }

            // "The next creature spell you cast this turn has cascade": kept for that spell, whichever it turns out to be (GrantedKeywords).
            case Pump { Remove: false, Keywords: { Count: > 0 } upcoming, Objects: ObjectSelector { Filter: { Kinds: [{ Value: "Spell" }], Qualifiers: { } said } } next }
                when said.Any(q => q is { Vocabulary: "SpellOrdinal", Quality: "Next" }):
            {
                var fits = next with
                {
                    Filter = next.Filter with
                    {
                        Qualifiers = said.Where(q => q.Vocabulary is not ("SpellOrdinal" or "SpellTurnScope")).ToList(),
                        With = next.Filter.With?.Where(p => p is not CastBy { From: null }).ToList(),
                    },
                };
                // "Target player adds two mana …. The next spell they cast this turn has cascade": whoever is to cast it.
                foreach (var caster in next.Filter.With?.OfType<CastBy>().FirstOrDefault()?.Player is { } castBy and not PlayerSelector { Kind: PlayerKind.You } ? Resolver.Players(castBy, ctx) : [ctx.Controller])
                    game.Emit(new PlayRestricted(new PlayRestriction(caster, Game.NextSpellHas, fits, ctx.Source, ctx.Controller, state.Turn) { Keywords = KeywordsNow(upcoming, ctx) }));
                return ctx;
            }

            // "Rather than pay the mana cost of the next spell you cast this turn, you may pay life equal to that spell's mana value"
            // (Marshland Bloodcaster): kept for that spell (GrantedAlternativesWithHolders).
            case AlternativeCostOffer { Alternative: { Replaces: "Mana", Spells: ObjectSelector { Filter: { Qualifiers: { } offered } offeredFilter } nextOffered } alternativeNext }
                when offered.Any(q => q is { Vocabulary: "SpellOrdinal", Quality: "Next" }):
            {
                var fits = nextOffered with { Filter = offeredFilter with { Qualifiers = offered.Where(q => q.Vocabulary is not ("SpellOrdinal" or "SpellTurnScope")).ToList(), With = offeredFilter.With?.Where(p => p is not CastBy { From: null }).ToList() } };
                game.Emit(new PlayRestricted(new PlayRestriction(ctx.Controller, Game.NextSpellCosts, fits, ctx.Source, ctx.Controller, state.Turn) { Alternative = alternativeNext }));
                return ctx;
            }

            // "As you cast spells from your hand this turn, they gain cascade": every such spell cast in what is left of the turn.
            case Pump { Remove: false, Keywords: { Count: > 0 } forTurn, Duration: ThisTurn or UntilPhase { Phase.Phase: "EndOfTurn" }, Objects: ObjectSelector { Quantifier: Quantifier.All, Filter: { Kinds: [{ Value: "Spell" }], With: { } castNow } } theirs }
                when castNow.Any(x => x is CastBy { ThisTurn: true }):
            {
                var fits = theirs with { Filter = theirs.Filter with { With = castNow.Where(x => x is not CastBy).ToList() } };
                game.Emit(new PlayRestricted(new PlayRestriction(ctx.Controller, Game.SpellsHave, fits, ctx.Source, ctx.Controller, state.Turn) { Keywords = KeywordsNow(forTurn, ctx) }));
                return ctx;
            }

            case Pump pump:
            {
                // 400.7: a pre-blink trigger referring to "this creature" (Mausoleum Wanderer after Essence Flux) must not buff the new object.
                // (But a card this ability exiled is what it still means: "exile it with three time counters on it and it gains suspend", Epochrasite.)
                var exiledHere = !ctx.SelfStillPresent && ctx.Source is { } gone && pump.Keywords is { Count: > 0 } keptOn && keptOn.All(x => x.Keyword == "Suspend")
                    && game.State.Object(gone) is { Zone: Zone.Exile };
                var objects = pump.Objects is null or Self && !ctx.SelfStillPresent && !exiledHere ? []
                    : pump.Objects is null ? (ctx.Source is { } s ? [s] : [])
                    // "Whenever you cast a noncreature spell, create x … tokens …. They gain haste" (Ovika, Enigma Goliath; Orcus): those the
                    // step before made or returned, and not the player whose thing the trigger is about.
                    : pump.Objects is Reference { Binding: null, Text: "they" } && ctx.Last?.Where(x => x.IsObject).Select(x => x.Object.Value).ToImmutableList() is { Count: > 0 } justDone ? justDone
                    : pump.Objects is Union hostOr && Resolver.IsHostOrAnother(hostOr) ? Resolver.ForEffect(hostOr, ctx)
                    : Resolver.Objects(pump.Objects, ctx);
                // "Gains haste until end of turn" changes no stats (an absent quantity elsewhere means one).
                var power = pump.Power is null ? 0 : Quantities.Evaluate(pump.Power, ctx) ?? 0;
                var toughness = pump.Toughness is null ? 0 : Quantities.Evaluate(pump.Toughness, ctx) ?? 0;
                // "Attacking creatures you control get +1/+0 for each other attacking creature" (Hit): each has its own number.
                (int Power, int Toughness) ForEach(ObjectId pumped)
                {
                    if (pump.PerEach is null)
                        return (power, toughness);
                    var factor = Quantities.Evaluate(pump.PerEach, ctx with { OtherThan = Quantities.OtherThan(pump, pumped) }) ?? 0;
                    return (power * factor, toughness * factor);
                }
                if (pump.Remove)
                {
                    power = -power;
                    toughness = -toughness;
                }
                // "Gains protection from the color of your choice": the color is chosen now, once for all it's given to.
                var chooser = (pump.Keywords ?? []).Any(k => k.Parameter?.Contains("its controller's choice") == true) && objects.Count > 0 && state.Object(objects[0]) is { } first ? first.Controller : ctx.Controller;
                var given = KeywordsNow(pump.Keywords, ctx);
                var keywords = given.SelectMany(k => Keywords.NamesChosenNow(k, ctx, chooser))
                    .SelectMany(k => k == "ChosenKeyword" && ctx.Source is { } kwSrc && state.Object(kwSrc)?.Chosen("Option") is { } chosenKws
                        ? chosenKws.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                        : [k]).ToImmutableList();
                if (pump.ChoiceOf is { Count: > 0 } options)
                {
                    var choice = game.Decide(new ChooseOne(ctx.Controller, "Choose a keyword", options.Select(x => x.Amount is Fixed { Value: var n } ? $"{x.Keyword} {n}" : x is { Keyword: "Protection", Parameter: { } against } ? $"Protection from {against}" : x.Keyword).ToImmutableList()));
                    var picked = options[Math.Clamp(choice.Index, 0, options.Count - 1)];
                    keywords = keywords.AddRange(KeywordAbilities.NamesOf(picked));
                    // "Choose flying, first strike, trample, or rampage 3": what the chosen one does (rampage's trigger) with it.
                    given = [.. given, picked];
                }
                var until = UntilTurn(pump.Duration, state, ctx.Controller);
                if (until is null && pump.Duration is not null)
                    return Skipped(game, pump, $"duration {pump.Duration.GetType().Name}", ctx);
                var granted = pump.Remove ? null : GrantedNow(given);
                var baseStats = pump.BaseStats is null ? null : new StatsMod(
                    pump.BaseStats.Power is { } bp && bp is not Fixed && Quantities.Evaluate(bp, ctx) is { } bpn ? new Fixed(bpn) : pump.BaseStats.Power,
                    pump.BaseStats.Toughness is { } bt && bt is not Fixed && Quantities.Evaluate(bt, ctx) is { } btn ? new Fixed(btn) : pump.BaseStats.Toughness);
                // "This creature enters as a 5/2 creature with haste" (Molten Sentry), "this creature's power becomes the total power of those
                // creatures" (Dracoplasm): what a copy of it copies too (707.2), as of Primal Plasma.
                if (until == -1 && !pump.Remove && pump is { Power: null, Toughness: null, ChoiceOf: null } && objects is [var shaped] && shaped == ctx.Source && state.Object(shaped) is { } entered
                    && Game.ShapedAsItEnters(entered, pump, new Animate(pump.Objects, BaseStats: baseStats, Keywords: pump.Keywords, InAddition: true)) is { } shape)
                {
                    game.Emit(new BecameCopy(shaped, shape, null));
                    return ctx with { Last = [TargetRef.Of(shaped)] };
                }
                // "Target creature loses flying until end of turn": the keywords taken away, in their turn among the effects that give them (Characteristics).
                foreach (var (id, (more, tougher)) in objects.Select(x => (x, ForEach(x))).ToList())
                    game.Emit(new TemporaryEffectAdded(Hold(new TemporaryEffect(id, more, tougher, pump.Remove ? [] : keywords, until == -1 ? null : until, baseStats,
                        Abilities: granted,
                        KeywordCosts: pump.Remove || pump.Keywords is null || !pump.Keywords.Any(x => x.Cost is not null) ? null : pump.Keywords.Where(x => x.Cost is not null).ToImmutableList(),
                        LosesKeywords: pump.Remove && keywords.Count > 0 ? keywords : null) { From = ctx.Source }, effect, ctx)));
                return ctx with { Last = objects.Select(TargetRef.Of).ToImmutableList() };
            }

            // "Double the number of +1/+1 counters on it": as many again of that kind (each kind, for "each kind of counter").
            // Each target gets one counter, and what's left goes one at a time around them again.
            case DistributeCounters { Targeted: false, Among: ObjectSelector pool } spread:
            {
                var total = Quantities.Evaluate(spread.Counters.Count, ctx) ?? 0;
                var candidates = Resolver.Objects(pool with { Quantifier = Quantifier.All, Count = null }, ctx).Where(id => state.Object(id) is { Zone: Zone.Battlefield }).Select(TargetRef.Of).ToImmutableList();
                if (candidates.Count == 0 || total <= 0 || spread.Counters.Kind is not { } spreadKind)
                    return ctx;
                var picked = game.Decide(new ChooseTargets(ctx.Controller, "Distribute counters among", candidates, 1, candidates.Count)).Targets?.Where(candidates.Contains).Distinct().Select(x => x.Object.Value).ToList() ?? [];
                if (picked.Count == 0)
                    picked = [candidates[0].Object.Value];
                var given = game.Divide(ctx.Controller, total, picked.Select(TargetRef.Of).ToList(), ctx.Source);
                var share = picked.Select((x, i) => (x, given[i])).ToDictionary(x => x.x, x => x.Item2);
                foreach (var (id, count) in share.Where(x => x.Value > 0))
                    game.Emit(new CountersChanged(id, spreadKind, count, ctx.Controller));
                return ctx with { Affected = share.Where(x => x.Value > 0).Select(x => TargetRef.Of(x.Key)).ToImmutableList(), LastAmount = total };
            }

            case DistributeCounters { Targeted: true, Among: ObjectSelector among } distribute:
            {
                var total = Quantities.Evaluate(distribute.Counters.Count, ctx) ?? 0;
                var targets = Resolver.Chosen(among, among.Binding, ctx).Where(x => x.IsObject && state.Object(x.Object.Value) is { Zone: Zone.Battlefield }).Select(x => x.Object.Value).ToList();
                if (targets.Count == 0 || total <= 0 || distribute.Counters.Kind is not { } kind)
                    return ctx;
                var each = targets.ToDictionary(x => x, _ => 0);
                // "Randomly distribute x -0/-1 counters": at least one each, the others as they fall.
                if (distribute.Range == "AtRandom")
                    for (var i = 0; i < total; i++)
                        each[targets[i >= targets.Count ? game.Rng.Next(targets.Count) : i]]++;
                else
                    foreach (var (id, share) in targets.Zip(game.SharesOf(ctx.Controller, total, targets.Select(TargetRef.Of).ToList(), ctx.Source)))
                        each[id] = share;
                foreach (var (id, count) in each.Where(x => x.Value > 0))
                    game.Emit(new CountersChanged(id, kind, count, ctx.Controller));
                return ctx with { Affected = each.Where(x => x.Value > 0).Select(x => TargetRef.Of(x.Key)).ToImmutableList(), LastAmount = total, DistributedCounts = each };
            }

            // "Move a +1/+1 counter from target creature onto a second target creature", "move all counters from this onto target creature".
            // "Until end of turn, target creature … assigns combat damage equal to its toughness rather than its power."
            // As an effect ("it assigns combat damage equal to its toughness rather than its power this turn"), for the turn when no duration is given.
            case AssignsDamageByToughness byToughness:
            {
                var until = UntilTurn(byToughness.Duration ?? new ThisTurn(), state, ctx.Controller);
                if (until is null)
                    return Skipped(game, byToughness, "duration not understood", ctx);
                foreach (var id in byToughness.Objects is null or Self ? (ctx.Source is { } own ? [own] : []) : Resolver.Objects(byToughness.Objects, ctx))
                    game.Emit(new TemporaryEffectAdded(Hold(new TemporaryEffect(id, 0, 0, [], until == -1 ? null : until, Restrictions: ["AssignsDamageByToughness"]), effect, ctx)));
                return ctx;
            }

            // "Target blocked creature assigns its combat damage this turn as though it weren't blocked."
            case AssignsDamageAsThoughUnblocked unblocked when unblocked.Duration is not null:
            {
                var until = UntilTurn(unblocked.Duration, state, ctx.Controller);
                if (until is null)
                    return Skipped(game, unblocked, "duration not understood", ctx);
                // "Creatures you control" (Predatory Focus): it changes nothing about them, so those that come later are among them (611.2c).
                if (unblocked.Objects is ObjectSelector { Quantifier: Quantifier.All } those)
                {
                    game.Emit(new PlayRestricted(new PlayRestriction(ctx.Controller, Game.AsThoughUnblocked, those, ctx.Source, ctx.Controller, until == -1 ? null : until)));
                    return ctx;
                }
                // "X target blocked creatures assign their combat damage this turn as though they weren't blocked" (Outmaneuver): no "may", so they do.
                var always = unblocked.Objects is ObjectSelector { Quantifier: Quantifier.Target };
                foreach (var id in unblocked.Objects is null or Self ? (ctx.Source is { } own ? [own] : []) : Resolver.Objects(unblocked.Objects, ctx))
                    game.Emit(new TemporaryEffectAdded(Hold(new TemporaryEffect(id, 0, 0, [], until == -1 ? null : until, Restrictions: [always ? Game.AlwaysAsThoughUnblocked : Game.AsThoughUnblocked]), effect, ctx)));
                return ctx;
            }

            // "Gains all activated abilities of target creature until end of turn": those abilities, as of now.
            case GainAbilitiesOf gained when gained.Duration is not null:
            {
                var until = UntilTurn(gained.Duration, state, ctx.Controller);
                if (until is null)
                    return Skipped(game, gained, "duration not understood", ctx);
                var gainedAbilities = Characteristics.GainedAbilities(state, gained, ctx).ToImmutableList();
                foreach (var id in gained.Objects is null or Self ? (ctx.Source is { } own ? [own] : []) : Resolver.Objects(gained.Objects, ctx))
                    game.Emit(new TemporaryEffectAdded(Hold(new TemporaryEffect(id, 0, 0, [], until == -1 ? null : until, Abilities: gainedAbilities), effect, ctx)));
                return ctx;
            }

            // "Defending player plays with their hand revealed for as long as this creature remains on the battlefield" (Stromgald Spy): while the
            // creature, as it is now, stays (Game.RevealStandingCards).
            case PlayWithHandRevealed { Duration: { } remaining } openHand when Game.WhileThisRemains(remaining):
                if (ctx.Source is { } spying && state.Object(spying) is { Zone: Zone.Battlefield } there && Resolver.Players(openHand.Player, ctx) is { Count: > 0 } opened)
                    game.Emit(new LifeGainBanned(new LifeGainBan(opened, null, Game.HidingTheirHand, there.Id, there.ZoneChangeCount)));
                return ctx;

            // "This turn, that player … plays with their hand revealed" (Sen Triplets): what they draw later in the turn too.
            case PlayWithHandRevealed { Duration: ThisTurn } openThisTurn:
                if (Resolver.Players(openThisTurn.Player, ctx) is { Count: > 0 } shownAll)
                    game.Emit(new LifeGainBanned(new LifeGainBan(shownAll, state.Turn, Game.HidingTheirHand)));
                return ctx;

            case PlayWithHandRevealed:
                return ctx;

            case AssignsNoCombatDamage noDamage when noDamage.Duration is ThisTurn or UntilPhase { Phase.Phase: "EndOfTurn" }:
            {
                foreach (var id in noDamage.Objects is null or Self ? (ctx.Source is { } own ? [own] : []) : Resolver.Objects(noDamage.Objects, ctx))
                    game.Emit(new TemporaryEffectAdded(new TemporaryEffect(id, 0, 0, [], state.Turn, Restrictions: ["AssignCombatDamage"])));
                return ctx;
            }

            // "Exchange control of target land you control and target land an opponent controls": each goes to the other's controller.
            case ExchangeControl exchange:
            {
                // "Choose any number of creatures target player controls. Choose the same number of creatures another target player
                // controls. Those players exchange control of those creatures": two groups, each held by one player, each going to the
                // other's controller, paired down to the smaller.
                if (ExchangeGroups(exchange, ctx) is { } exchanged)
                    return exchanged;
                var objects = exchange.Objects.SelectMany(x => x is Self ? (ctx.Source is { } self ? [self] : []) : Resolver.Objects(x, ctx))
                    .Select(x => game.State.Object(x)).Where(x => x is { Zone: Zone.Battlefield or Zone.Stack }).Distinct().ToList();
                if (objects is not [var first, var second] || first.Controller == second.Controller)
                    return ctx;
                game.GainControl([first.Id], second.Controller, null, ctx);
                game.GainControl([second.Id], first.Controller, null, ctx);
                return ctx with { Affected = [TargetRef.Of(first.Id), TargetRef.Of(second.Id)] };
            }

            // "Players can't search libraries this turn", "you can't get additional poison counters this turn": held for the turn (Game.Barred).
            case PlayerCant { Duration: not null } cant when Game.BarredActions.Contains(cant.Action) && UntilTurn(OfThatPlayer(cant.Duration, ctx), state, ctx.Controller) is { } barredUntil:
            {
                var barred = Resolver.Players(cant.Player ?? new PlayerSelector(PlayerKind.You), ctx);
                // "For as long as this creature remains on the battlefield": while the source, as it is now, stays.
                var whileOn = Game.WhileThisRemains(cant.Duration) && ctx.Source is { } remaining && state.Object(remaining) is { Zone: Zone.Battlefield } stays ? stays : null;
                if (Game.WhileThisRemains(cant.Duration) && whileOn is null)
                    return ctx;
                if (barred.Count > 0)
                    game.Emit(new LifeGainBanned(new LifeGainBan(barred, barredUntil == -1 ? null : barredUntil, cant.Action, whileOn?.Id, whileOn?.ZoneChangeCount ?? 0)));
                return ctx;
            }

            case CantGainLife cantGain when cantGain.Duration is not null || cantGain.RestOfGame:
            {
                var banned = Resolver.Players(cantGain.Player, ctx);
                var until = cantGain.RestOfGame ? null : UntilTurn(cantGain.Duration, game.State, ctx.Controller);
                game.Emit(new LifeGainBanned(new LifeGainBan(banned, until is null or -1 ? null : until)));
                return ctx;
            }
            case AdditionalPhase extra:
                game.AddPhase(extra, ctx.Source);
                return ctx;
            case DamageCantBePrevented cantPrevent:
            {
                // "The damage can't be prevented" on a spell is read where the spell's damage is dealt (Game.IsUnpreventable); said under a
                // condition ("if this spell was kicked, instead it deals 10 damage … and the damage can't be prevented"), it holds for what the spell deals from here on.
                // "Damage that would be dealt to that creature this turn can't be prevented": that recipient's, fixed now; "to a creature": read as damage is dealt.
                var (to, toSelector) = cantPrevent.To switch
                {
                    null => ((ImmutableList<TargetRef>)null, (Selector)null),
                    ObjectSelector { Quantifier: Quantifier.Any or Quantifier.All or Quantifier.Each } group => (null, group),
                    PlayerSelector { Kind: PlayerKind.Players or PlayerKind.EachPlayer or PlayerKind.AnyPlayer } players => (null, players),
                    var named => (Resolver.Targets(named, ctx), null),
                };
                if (cantPrevent is { Source: null, Duration: null, Which: null or "The" })
                {
                    if (ctx.Source is not null)
                        game.Emit(new UnpreventableDamageCreated(new UnpreventableDamage(new Self(), ctx.Source, ctx.Controller, false, game.State.Turn, to, toSelector, cantPrevent.NoRedirect)));
                    return ctx;
                }
                // "Take an extra turn after this one. During that turn, damage can't be prevented": not before it begins.
                var thatTurn = cantPrevent.Duration is DuringPhase { Phase: { Phase: "Turn", Next: true } };
                var until = thatTurn ? game.State.Turn + 1 : UntilTurn(cantPrevent.Duration, game.State, ctx.Controller);
                game.Emit(new UnpreventableDamageCreated(new UnpreventableDamage(cantPrevent.Source, ctx.Source, ctx.Controller, cantPrevent.Which == "Combat", until is null or -1 ? null : until, to, toSelector, cantPrevent.NoRedirect, thatTurn ? game.State.Turn + 1 : 0)));
                return ctx;
            }
            // "Simultaneously, all phased-out creatures phase in and all creatures with phasing phase out."
            case Phasing { Direction: "InAndOut", Duration: null } both:
            {
                var which = both.Objects is ObjectSelector { Filter: { } filter } ? filter : new ObjectFilter();
                game.PhaseInAndOut(x => Filters.Matches(game.State, which, x, ctx.Controller, ctx.Source, ctx: ctx));
                return ctx;
            }
            // "Until your next upkeep, target permanent can't phase out"; "it can't phase in for as long as you control this
            // saga"; "until the end of your next turn, they can't phase in".
            case CantPhase cantPhase when cantPhase.Direction is "In" or "Out":
            {
                // ("Each creature target opponent controls phases out. … they can't phase in": "they" are those that just phased out.)
                var objects = cantPhase.Objects is null or Self ? (ctx.Source is { } own ? [own] : [])
                    : cantPhase.Objects is Reference { Binding: null } && ctx.Affected?.Where(x => x.IsObject).Select(x => x.Object.Value).ToImmutableList() is { Count: > 0 } acted ? acted
                    : Resolver.Objects(cantPhase.Objects, ctx);
                var restriction = cantPhase.Direction == "In" ? Game.CantPhaseIn : Game.CantPhaseOut;
                // "Until your next upkeep": through your untap step, until your upkeep begins (the effect ends on that event).
                var upkeep = cantPhase.Duration is UntilPhase { Phase: { Phase: "Upkeep", Next: true } next } && ctx.Source is not null ? next with { Next = false } : null;
                var until = UntilTurn(cantPhase.Duration, state, ctx.Controller);
                if (until is null && upkeep is null)
                    return Skipped(game, cantPhase, "duration", ctx);
                foreach (var id in objects)
                {
                    var temporary = new TemporaryEffect(id, 0, 0, [], until == -1 ? null : until, Restrictions: [restriction]);
                    temporary = upkeep is not null
                        ? temporary with { UntilEndOfTurn = null, Until = new PhaseEvent(upkeep), WhileSource = ctx.Source, WhileController = ctx.Controller }
                        : Hold(temporary, effect, ctx);
                    // "For as long as you control this saga": not again once it has left, should it come back.
                    if (cantPhase.Duration is While && ctx.Source is { } holder && state.Object(holder) is { Zone: Zone.Battlefield } held)
                        temporary = temporary with { WhileSourceZoneChanges = held.ZoneChangeCount };
                    game.Emit(new TemporaryEffectAdded(temporary));
                }
                return ctx;
            }
            // Meld: "if you both own and control this creature and a creature named midnight scavengers, exile them, then meld
            // them into chittering host". The condition is the ability's (an intervening "if" or a conditional); this checks
            // again that this and the partner are permanents you both own and control.
            case Meld meld:
            {
                if (ctx.Source is not { } self || state.Object(self) is not { Zone: Zone.Battlefield } half || half.Owner != ctx.Controller || half.Controller != ctx.Controller)
                    return ctx;
                var partner = Resolver.ForEffect(meld.Partner, ctx).Select(game.State.Object)
                    .FirstOrDefault(x => x is { Zone: Zone.Battlefield } && x.Id != self && x.Owner == ctx.Controller && x.Controller == ctx.Controller);
                // "Then meld them into mishra, lost to phyrexia. it enters tapped and attacking."
                if (partner is not null && game.MeldPair(self, partner.Id, meld.Into) && meld.States?.Contains("TappedAndAttacking") == true)
                {
                    game.Tap(self);
                    if (Game.IsCombatStep(game.State.Step) && game.State.Object(self) is { Zone: Zone.Battlefield })
                        game.EnterAttacking(self);
                }
                return ctx;
            }
            // "Target creature phases out", "… phases out until this enchantment leaves the battlefield".
            case PhasesInTapped tapped:
                foreach (var id in (ctx.Affected ?? []).Where(x => x.IsObject).Select(x => x.Object.Value).Where(x => state.Object(x) is { PhasedOut: true }))
                    game.Emit(new ChoiceRecorded(id, Game.PhasesInTapped, "true"));
                return ctx;

            case Phasing phasing when phasing.Duration is null or UntilThisLeaves:
            {
                // Gone already, its time is over before it begins (611.2b): nothing phases out (Oubliette).
                if (phasing is { Direction: "Out", Duration: UntilThisLeaves } && (ctx.Source is not { } keeper || state.Object(keeper) is not { Zone: Zone.Battlefield }))
                    return ctx with { Affected = [] };
                var objects = phasing.Objects is null or Self ? (ctx.Source is { } own ? [own] : [])
                    // "You may have any number of them phase out": which, is the player's.
                    : phasing.Objects is ObjectSelector { Quantifier: Quantifier.Count } ? Resolver.ForEffect(phasing.Objects, ctx) : Resolver.Objects(phasing.Objects, ctx);
                foreach (var id in objects)
                    if (phasing.Direction == "In")
                        game.PhaseIn(id);
                    else
                        game.PhaseOut(id, phasing.Duration is UntilThisLeaves ? ctx.Source : null);
                return ctx with { Affected = objects.Select(TargetRef.Of).ToImmutableList() };
            }

            case MoveCounters move:
            {
                var from = move.From is null or Self ? (ctx.Source is { } own ? [own] : []) : Resolver.Objects(move.From, ctx);
                var to = (move.To is Self ? (ctx.Source is { } self ? [self] : []) : Resolver.Objects(move.To, ctx)).Where(x => state.Object(x) is { Zone: Zone.Battlefield }).ToList();
                if (to.Count == 0)
                    return ctx;
                var count = move.Counters.Count is Special { Kind: "All" or "AnyNumber" or "OneOfEachKindNotThere" } ? int.MaxValue : Quantities.Evaluate(move.Counters.Count, ctx) ?? 1;
                var moved = 0;
                // "When this creature dies, … put this creature's counters on that token": one that has left has the counters it
                // last had, put on the other without being taken from anything.
                // A counter is moved only from where it is: nothing once this artifact has left (Costume Closet), unless its leaving is what the trigger is about.
                // (Copied, not moved, its own counters are put on itself too: Denry Klin sees himself enter.)
                var holders = from.Where(x => move.Copy || !to.Contains(x) || from.Count > 1)
                    .Select(x => game.State.Object(x) is { Zone: Zone.Battlefield } live ? (Holder: live, Live: true) : (Holder: game.State.LastKnownOf(x), Live: false))
                    .Where(x => x.Holder is not null && (x.Live || move.Copy || ctx.TriggerSubject?.Object == x.Holder.Id)).ToList();
                // "Move a counter", "move one or more counters": of no kind said, so of which kinds is chosen as they're moved.
                if (move.Counters is { Kind: null, Count: Fixed } && !move.Copy && holders is [(var only, true)] && only.Id != to[0])
                {
                    foreach (var (kind, taken) in CounterRemoval.Choose(game, ctx.Controller, only.Card.Name, only.Controller, only.CounterMap, move.Counters.Bound == "OrMore" ? int.MaxValue : count, upTo: false, only.Id, "Move", atLeast: count))
                    {
                        game.Emit(new CountersChanged(only.Id, kind, -taken));
                        game.Emit(new CountersChanged(to[0], kind, taken, ctx.Controller));
                        moved += taken;
                    }
                    return ctx with { LastAmount = moved };
                }
                foreach (var (holder, live) in holders)
                    foreach (var (kind, have) in holder.CounterMap.Where(x => x.Value > 0 && !Game.IsMarkerCounter(x.Key) && (move.Counters.Kind is null || x.Key == move.Counters.Kind)).ToList())
                    {
                        var amount = Math.Min(have, count - moved);
                        // "A counter of each kind not on Goldberry": one of every kind the other has none of.
                        if (move.Counters.Count is Special { Kind: "OneOfEachKindNotThere" })
                            amount = game.State.Object(to[0]) is { } receiver && receiver.CountersOf(kind) == 0 ? 1 : 0;
                        if (amount <= 0 || to[0] == holder.Id && !move.Copy)
                            continue;
                        // "Any number" includes leaving counters on the source (Scrounging Bandar).
                        if (move.Counters.Count is Special { Kind: "AnyNumber" })
                        {
                            amount = Math.Clamp(game.Decide(new ChooseNumber(ctx.Controller, $"Move how many {kind} counters?", 0, amount)).Number, 0, amount);
                            if (amount == 0)
                                continue;
                        }
                        if (live && !move.Copy)
                            game.Emit(new CountersChanged(holder.Id, kind, -amount));
                        game.Emit(new CountersChanged(to[0], kind, amount, ctx.Controller));
                        moved += amount;
                    }
                return ctx with { LastAmount = moved };
            }

            case DoubleCounters doubled:
            {
                // "Distribute three +1/+1 counters among …, then double the number of +1/+1 counters on each of those creatures"
                // (Biogenic Upgrade): those the step before put counters on.
                IReadOnlyList<ObjectId> objects = doubled.On is Self ? (ctx.Source is { } own ? [own] : [])
                    : doubled.On is Reference && ctx.DistributedCounts is { Count: > 0 } distributed ? distributed.Keys.ToList()
                    : Resolver.Objects(doubled.On, ctx);
                // "Double the number of each kind of counter you have" (Aetheric Amplifier): poison, energy, experience and the like.
                if (doubled.On is not (null or Self))
                    foreach (var player in Resolver.Targets(doubled.On, ctx).Where(x => x.IsPlayer).Select(x => state.Player(x.Player.Value)).ToList())
                    {
                        if (player.Poison > 0 && (doubled.EachKind || doubled.Kind == "poison"))
                            game.Emit(new PoisonChanged(player.Id, player.Poison));
                        if (player.Energy > 0 && (doubled.EachKind || doubled.Kind is "energy" or "{e}"))
                            game.Emit(new EnergyChanged(player.Id, player.Energy));
                        foreach (var (kind, count) in player.Counters?.Where(x => x.Value > 0 && (doubled.EachKind || x.Key == doubled.Kind)).ToList() ?? [])
                            game.Emit(new PlayerCountersChanged(player.Id, kind, count));
                    }
                foreach (var obj in objects.Select(state.Object).Where(x => x is not null).ToList())
                    foreach (var (kind, count) in obj.CounterMap.Where(c => (doubled.EachKind || c.Key == doubled.Kind) && !Game.IsMarkerCounter(c.Key) && c.Value > 0).ToList())
                        game.Emit(new CountersChanged(obj.Id, kind, count, ctx.Controller));
                return ctx;
            }

            // "Double its power until end of turn" is +X/+0 where X is its power as of now; "switch its power and toughness" is
            // done after all else that changes them (Characteristics).
            case DoubleStats or SwitchStats:
            {
                var (selector, duration) = effect is DoubleStats d ? (d.Objects, d.Duration) : (((SwitchStats)effect).Objects, ((SwitchStats)effect).Duration);
                var until = UntilTurn(duration, state, ctx.Controller);
                if (until is null && duration is not null)
                    return Skipped(game, effect, $"duration {duration.GetType().Name}", ctx);
                var objects = selector is Self ? (ctx.Source is { } own ? [own] : []) : Resolver.Objects(selector, ctx);
                foreach (var obj in objects.Select(state.Object).Where(x => x is { Zone: Zone.Battlefield }).ToList())
                {
                    var traits = Characteristics.Of(state, obj);
                    // "Triple target creature's power and toughness": twice over what it has. (Of a power below 0, -X/-0: 701.10c.)
                    var (power, toughness) = effect is DoubleStats { Which: var which, Factor: var times }
                        ? (which is "Power" or "PowerAndToughness" ? (times - 1) * traits.Power : 0, which is "Toughness" or "PowerAndToughness" ? (times - 1) * traits.Toughness : 0)
                        : (0, 0);
                    game.Emit(new TemporaryEffectAdded(Hold(new TemporaryEffect(obj.Id, power, toughness, [], until == -1 ? null : until) { From = ctx.Source, Switches = effect is SwitchStats }, effect, ctx)));
                }
                return ctx with { Last = objects.Select(TargetRef.Of).ToImmutableList() };
            }

            case LoseAllAbilities lose:
            {
                var objects = Resolver.Objects(lose.Objects, ctx);
                // "… except mana abilities": those stay (Characteristics).
                foreach (var id in objects)
                    game.Emit(new TemporaryEffectAdded(Hold(new TemporaryEffect(id, 0, 0, [], null, LosesAbilities: true, KeepsManaAbilities: lose.Except == Characteristics.ManaAbilities), effect, ctx)));
                return ctx;
            }

            case Animate animate:
            {
                var until = UntilTurn(animate.Duration, state, ctx.Controller);
                if (until is null && animate.Duration is not null)
                    return Skipped(game, animate, $"duration {animate.Duration.GetType().Name}", ctx);
                if (animate.Transforms)
                    return Skipped(game, animate, "transforms", ctx);
                var objects = animate.Objects is null ? (ctx.Source is { } s ? [s] : []) : Resolver.Objects(animate.Objects, ctx);
                // "As this creature enters, it becomes your choice of a 3/3 creature, a 2/2 creature with flying, …" (Primal Plasma): what a copy of it copies too (707.2).
                if (objects is [var shaped] && shaped == ctx.Source && state.Object(shaped) is { } entered && Game.ShapedAsItEnters(entered, animate, animate with { Power = Evaluated(animate.Power, ctx), Toughness = Evaluated(animate.Toughness, ctx) }) is { } shape)
                {
                    game.Emit(new BecameCopy(shaped, shape, null));
                    return ctx with { Last = [TargetRef.Of(shaped)] };
                }
                var stats = animate.BaseStats ?? (animate.Power is not null || animate.Toughness is not null ? new StatsMod(Evaluated(animate.Power, ctx), Evaluated(animate.Toughness, ctx)) : null);
                var change = TypeChange.OfAnimate(animate);
                // "Becomes a 3/4 Gargoyle creature with flying and protection from red", "a 7/7 Giant creature with ward {3}":
                // the keywords with what they're from and what they do, as a pump gives them.
                var given = KeywordsNow(animate.Keywords, ctx);
                var named = given.SelectMany(k => Keywords.NamesChosenNow(k, ctx, ctx.Controller)).Concat(animate.AllCreatureTypes ? ["Changeling"] : []).ToImmutableList();
                var granted = GrantedNow(given);
                foreach (var id in objects)
                    game.Emit(new TemporaryEffectAdded(Hold(new TemporaryEffect(id, 0, 0, named, until == -1 ? null : until, StatsOf(stats, animate.Objects as ObjectSelector, id, ctx), TypeChange: change, Abilities: granted), effect, ctx)));
                return ctx with { Last = objects.Select(TargetRef.Of).ToImmutableList() };
            }

            // "This creature becomes prepared", "doing so unprepares it": the designation is a choice on the object.
            case BecomesAspect { Aspects: [{ Vocabulary: "PermanentDesignation", Value: "Prepared" }] } prepared:
            {
                foreach (var id in prepared.Objects is null or Self ? (ctx.Source is { } own ? [own] : []) : Resolver.Objects(prepared.Objects, ctx))
                    // (Only a creature with a prepare spell can become prepared, not one with an adventure.)
                    if (state.Object(id) is { Zone: Zone.Battlefield, Card.Layout: CardLayout.Prepared })
                        game.Emit(new ChoiceRecorded(id, Game.PreparedChoice, prepared.Negated ? "false" : "true"));
                return ctx;
            }

            case BecomesAspect { Aspects: [{ Vocabulary: "PermanentDesignation", Value: "Saddled" }], Negated: false } saddled:
                return Execute(new BecomeSaddled(saddled.Objects), ctx);

            // "It becomes suspected": the suspect action.
            case BecomesAspect { Aspects: [{ Vocabulary: "PermanentDesignation", Value: "Suspected" }], Negated: false } suspected:
                return Execute(new KeywordAction([new KeywordInstance("Suspect")], Objects: suspected.Objects ?? new Self()), ctx);

            // "It's no longer suspected", "all suspected creatures are no longer suspected": what suspecting gave ends (KeywordActions, Suspect).
            // "Each creature you control is no longer goaded": likewise what goading gave.
            case BecomesAspect { Aspects: [{ Vocabulary: "PermanentDesignation", Value: "Suspected" or "Goaded" }], Negated: true } cleared:
            {
                var freed = cleared.Objects is null ? (ctx.Source is { } own ? [own] : []) : Resolver.Objects(cleared.Objects, ctx);
                foreach (var held in state.Temporary.Where(x => freed.Contains(x.Target) && x.Restrictions?.Contains(cleared.Aspects[0].Value) == true).ToList())
                    game.Emit(new TemporaryEffectEnded(held));
                return ctx with { Last = freed.Select(TargetRef.Of).ToImmutableList() };
            }

            // "It becomes plotted": the card just exiled (or the one named), recorded as plotted this turn, for its owner to
            // cast on a later turn (Game.CanCastPlotted).
            case BecomesAspect { Aspects: [{ Value: "Plotted" }], Negated: false } plotted:
            {
                var named = plotted.Objects is null or Self ? [] : Resolver.Objects(plotted.Objects, ctx);
                var cards = named.Count > 0 ? named : (ctx.Last ?? ctx.Affected ?? []).Where(x => x.IsObject).Select(x => x.Object.Value).ToImmutableList();
                List<TargetRef> became = [];
                foreach (var id in cards)
                    if (game.State.Object(id) is { Zone: Zone.Exile })
                    {
                        game.Emit(new ChoiceRecorded(id, "PlottedTurn", game.State.Turn.ToString()));
                        became.Add(TargetRef.Of(id));
                    }
                return ctx with { Last = became.ToImmutableList() };
            }

            // "It becomes renowned": recorded on the permanent (Filters.Designated).
            // A Case becomes solved the same way, and a permanent harnessed.
            case BecomesAspect { Aspects: [{ Vocabulary: "PermanentDesignation", Value: "Renowned" or "Solved" or "Harnessed" } designation], Negated: false } renowned:
            {
                foreach (var id in renowned.Objects is null or Self ? (ctx.Source is { } own ? [own] : []) : Resolver.Objects(renowned.Objects, ctx))
                    if (state.Object(id) is { Zone: Zone.Battlefield })
                        game.Emit(new ChoiceRecorded(id, designation.Value, "true"));
                return ctx;
            }

            // Crewed some other way than by tapping creatures: what the crew ability does, and the vehicle becomes crewed.
            case BecomeCrewed crewed:
            {
                var vehicles = crewed.Objects is null or Self ? (ctx.Source is { } own ? [own] : []) : Resolver.Objects(crewed.Objects, ctx);
                foreach (var id in vehicles.Where(x => game.State.Object(x) is { Zone: Zone.Battlefield }).ToList())
                {
                    Execute(new Animate(new Self(), Types: ["Creature"], InAddition: true, Duration: new ThisTurn()), ctx with { Source = id });
                    game.Emit(new BecameCrewed(id));
                }
                return ctx;
            }

            case BecomeSaddled saddle:
            {
                foreach (var id in saddle.Objects is null or Self ? (ctx.Source is { } own ? [own] : []) : Resolver.Objects(saddle.Objects, ctx))
                    game.Emit(new ChoiceRecorded(id, "SaddledTurn", state.Turn.ToString()));
                return ctx;
            }

            case EnterAttacking:
                if (ctx.Source is { } sneaking && game.State.Object(sneaking) is { Zone: Zone.Battlefield })
                    game.Emit(new EnteredAttacking(sneaking));
                return ctx;

            case BecomesAspect aspect:
            {
                var until = UntilTurn(aspect.Duration, state, ctx.Controller);
                if (until is null)
                    return Skipped(game, aspect, "aspect duration", ctx);
                if (aspect.Negated)
                {
                    var removes = TypeChange.Removal(aspect.Aspects);
                    foreach (var id in aspect.Objects is null ? (ctx.Source is { } own ? [own] : []) : Resolver.Objects(aspect.Objects, ctx))
                        game.Emit(new TemporaryEffectAdded(Hold(new TemporaryEffect(id, 0, 0, [], until == -1 ? null : until, TypeChange: removes), effect, ctx)));
                    return ctx;
                }
                var source = ctx.Source is { } sourceId ? state.Object(sourceId) : null;
                var aspects = aspect.Aspects.SelectMany(term => term.Value == "ColorOrColorsOfYourChoice" ? ColorsChosenNow(ctx) : [ChosenNow(term, ctx)]).ToList();
                // "This creature becomes the color of your choice and gains hexproof from that color": the color it became is
                // what "that color" reads (Keywords.NamesChosenNow), recorded as the source's choice when it is what changes.
                if (aspect.Objects is null or Self && source is not null && aspect.Aspects.Any(x => x is { Value: "ColorOfYourChoice", Vocabulary: nameof(ChosenCharacteristic) })
                    && aspects.FirstOrDefault(x => x.Vocabulary == "ManaColor") is { } became)
                    game.Emit(new ChoiceRecorded(source.Id, "Color", became.Value));
                if (TypeChange.OfAspects(aspects, aspect.InAddition, source)?.With(aspect.OnlyTheseColors) is not { } change)
                    return Skipped(game, aspect, "aspect", ctx);
                // "Return it to the battlefield under its owner's control. It's an enchantment. (It's not a creature.)" (Enduring
                // Innocence): the card the step before put back is the "it" that changes, though its creature left.
                // (One another effect had put back before is a new object, and stays what it is: rule 400.7.)
                var returned = !ctx.SelfStillPresent && ctx.Source is { } back && game.State.Object(back) is { Zone: Zone.Battlefield } && game.MovedWhileResolving(back);
                var objects = aspect.Objects is null or Self && !ctx.SelfStillPresent && !returned ? []
                    : aspect.Objects is null or Self && returned ? [ctx.Source.Value]
                    : aspect.Objects is null ? (ctx.Source is { } s ? [s] : []) : Resolver.Objects(aspect.Objects, ctx);
                var perControllerUntap = aspect.Duration is UntilPhase { Phase: { Phase: "UntapStep" or "Untap", Next: true, Whose: PlayerSelector { Kind: PlayerKind.ControllerOf } } };
                foreach (var id in objects)
                {
                    var expires = perControllerUntap && state.Object(id) is { } targetObj ? UntilNextTurnOf(targetObj.Controller) : until;
                    game.Emit(new TemporaryEffectAdded(Hold(new TemporaryEffect(id, 0, 0, [], expires == -1 ? null : expires, TypeChange: change), effect, ctx)));
                    // The creature that died comes back as a noncreature type: "it's an enchantment. (It's not a creature.)"
                    if (returned && !aspects.Any(x => x is { Vocabulary: "CardType", Value: "Creature" }) && aspects.Any(x => x.Vocabulary == "CardType"))
                        game.Emit(new TemporaryEffectAdded(Hold(new TemporaryEffect(id, 0, 0, [], expires == -1 ? null : expires, TypeChange: TypeChange.Removal([new Term("Creature", "CardType")])), effect, ctx)));
                }
                return ctx with { Last = objects.Select(TargetRef.Of).ToImmutableList() };
            }

            // "An opponent separates those cards into two piles": an opponent picks the first pile; the rest is the second. The piles
            // are held as bindings for "put one pile into your hand and the other into your graveyard" (Game.ChoosePile).
            case SeparateIntoPiles piles:
            {
                var cards = Resolver.Objects(piles.Objects, ctx);
                if (cards.Count == 0)
                    return ctx;
                var separator = piles.By is { } by ? Resolver.Players(by, ctx).FirstOrDefault(ctx.Controller) : state.OpponentsOf(ctx.Controller).FirstOrDefault(ctx.Controller);
                var candidates = cards.Select(TargetRef.Of).ToImmutableList();
                // "Into three piles": each pile but the last chosen from what's left, the last taking the rest (piles can be empty).
                var bindings = new Dictionary<string, ImmutableList<TargetRef>>(ctx.Bindings ?? []);
                bindings.Remove(Game.PickedPile);
                var left = candidates;
                for (var pile = 1; pile < Math.Max(2, piles.Piles); pile++)
                {
                    var prompt = pile == 1 ? $"{FirstPilePrompt}{(piles is { FaceDown: true, AllFaceDown: not true } ? ", the face-down one" : "")}" : $"Separate into piles: choose the cards of pile {pile}";
                    var leftNow = left;
                    var chosen = left.Count == 0 ? [] : game.Decide(new ChooseTargets(separator, prompt, left, 0, left.Count)).Targets?.Where(leftNow.Contains).Distinct().ToImmutableList() ?? [];
                    bindings[$"#pile{pile}"] = chosen;
                    left = left.Where(x => !chosen.Contains(x)).ToImmutableList();
                }
                bindings[$"#pile{Math.Max(2, piles.Piles)}"] = left;
                // "Into a face-down pile and a face-up pile": the first is the face-down one, unseen by whoever picks (Game.ChoosePile).
                if (piles.FaceDown)
                    // ("Two face-down piles" (Phyrexian Portal): so is the second, said by a second entry.)
                    bindings[Game.FaceDownPile] = piles.AllFaceDown == true ? [TargetRef.Of(separator), TargetRef.Of(separator)] : [TargetRef.Of(separator)];
                else
                    bindings.Remove(Game.FaceDownPile);
                game.NoteGuessOrPile(separator);
                return ctx with { Bindings = bindings, Last = candidates, Affected = candidates };
            }

            case ChooseEffect choose:
                return Choose(choose, ctx);

            // "Each player chooses war or peace": kept for each of them.
            case ChooseOption { Options.Count: > 0, Chooser: PlayerSelector { Kind: PlayerKind.EachPlayer } } eachOption when ctx.Source is { } remembering:
            {
                foreach (var player in state.TurnOrderFrom(state.ActivePlayer).ToList())
                {
                    var index = game.Decide(new ChooseOne(player, "Choose one", eachOption.Options.Select(x => x.Value).ToImmutableList())).Index;
                    var option = eachOption.Options[Math.Clamp(index, 0, eachOption.Options.Count - 1)].Value;
                    game.Emit(new ChoiceMade(player, "Option", option));
                    game.Emit(new ChoiceRecorded(remembering, OptionOf(player), option));
                }
                return ctx;
            }

            case ChooseOption { Options.Count: > 0 } optioned:
            {
                var chooser = Resolver.Players(optioned.Chooser, ctx).FirstOrDefault(ctx.Controller);
                var count = Math.Clamp(optioned.Count ?? 1, 1, optioned.Options.Count);
                if (count == 1)
                {
                    var picked = optioned.Options[Math.Clamp(game.Decide(new ChooseOne(chooser, "Choose one", optioned.Options.Select(x => x.Value).ToImmutableList())).Index, 0, optioned.Options.Count - 1)];
                    var vocabulary = picked.Vocabulary ?? "Option";
                    game.Emit(new ChoiceMade(chooser, vocabulary, picked.Value));
                    // "Choose white citizen, blue camarid, …" (Sarpadian Empires): a color and a creature type in one.
                    if (vocabulary == "ColorAndCreatureType" && picked.Value.Split(' ') is [var named, var kind] && ctx.Source is { } empires)
                    {
                        game.Emit(new ChoiceRecorded(empires, "Color", named));
                        game.Emit(new ChoiceRecorded(empires, "CreatureType", kind));
                        return ctx;
                    }
                    if (ctx.Source is { } source)
                        game.Emit(new ChoiceRecorded(source, Choices.Category(vocabulary), picked.Value));
                    return ctx;
                }
                // "Choose two abilities from among first strike, vigilance, and lifelink": distinct options chosen in turn, comma-joined.
                var remaining = optioned.Options.ToList();
                List<string> pickedValues = [];
                var vocab = optioned.Options[0].Vocabulary ?? "Option";
                for (var i = 0; i < count && remaining.Count > 0; i++)
                {
                    var pick = remaining[Math.Clamp(game.Decide(new ChooseOne(chooser, $"Choose option {i + 1} of {count}", remaining.Select(x => x.Value).ToImmutableList())).Index, 0, remaining.Count - 1)];
                    remaining.Remove(pick);
                    pickedValues.Add(pick.Value);
                    game.Emit(new ChoiceMade(chooser, pick.Vocabulary ?? vocab, pick.Value));
                }
                if (ctx.Source is { } multiSource && pickedValues.Count > 0)
                    game.Emit(new ChoiceRecorded(multiSource, Choices.Category(vocab), string.Join(",", pickedValues)));
                return ctx;
            }

            // "Until end of turn, if one or more tokens would be created under your control, twice that many of those tokens are
            // created instead": the replacement a permanent would state, held for the turn (Game.Standing).
            // "If a creature would enter the battlefield under an opponent's control this turn, it enters under your control instead" (Gather Specimens).
            case Replacement { Duration: ThisTurn or UntilPhase { Phase.Phase: "EndOfTurn" } } forTheTurn when ctx.Source is { } stating && (Game.IsStandingReplacement(forTheTurn with { Duration = null }) || Game.IsEnterControlReplacement(forTheTurn with { Duration = null })):
                game.Emit(new TemporaryEffectAdded(new TemporaryEffect(stating, 0, 0, [], state.Turn, Abilities: [new ReplacementAbility(forTheTurn with { Duration = null })], WhileController: ctx.Controller, Standing: true)));
                return ctx;

            case Replacement replacement:
                if (!game.CreateReplacement(replacement, ctx))
                    return Skipped(game, replacement, "replacement", ctx);
                return ctx;

            case RedirectDamage redirect:
                if (!game.CreateRedirect(redirect, ctx))
                    return Skipped(game, redirect, "redirection amount", ctx);
                return ctx;

            case PreventDamage prevent:
                if (prevent.Amount is Special { Kind: "ThatMuch" })
                    return Skipped(game, prevent, "prevent that damage", ctx);
                game.CreateShields(prevent, ctx);
                return ctx;

            case ChangeZone change:
            {
                if (!Enum.TryParse<Zone>(change.To?.Zone, out var zone))
                    return Skipped(game, change, $"zone {change.To?.Zone}", ctx);
                // "If you sacrificed a permanent this way, you may return another permanent card from your graveyard" (Deadly Brew): none of those sacrificed.
                if (change.Objects is ObjectSelector { Other: true, Quantifier: not Quantifier.Target, Filter: { Zone.Zone: nameof(Zone.Graveyard) } cards } another && ctx.Source is { } spell && state.Object(spell) is { Zone: Zone.Stack }
                    && ctx.Binds.TryGetValue(ThisWayKey("SacrificedThisWay"), out var sacrificed))
                    change = change with { Objects = another with { Other = false, Filter = cards with { With = [.. cards.With ?? [], new Related(Relation.OtherThan, new PinnedTargets(sacrificed))] } } };
                change = FitsOn.Offered(change, ctx);
                var described = DescribedIn(change.Objects);
                var objects = Resolver.ForEffect(change.Objects, ctx).Where(id => described || state.Object(id) is not { } obj || !SourceHidden(game, state, obj)).ToImmutableList();
                var controller = change.UnderControlOf is null ? (PlayerId?)null : Resolver.Players(change.UnderControlOf, ctx).FirstOrDefault(ctx.Controller);
                // "Into its owner's library just beneath the top x cards of that library, where x is …": x cards above it (beneath
                // them all with fewer).
                var position = change.To.Position switch { nameof(Position.Top) => 0, "Second" => 1, "Third" => 2, "Fourth" => 3, "Fifth" => 4, "SeventhFromTheTop" => 6, nameof(Position.Bottom) => int.MaxValue, Game.BeneathTheTopX => Math.Max(0, ctx.X), _ => -1 };
                // "Then put them back in any order" (Portent, Brainstorm's two): the player chooses the order, top first.
                if (zone == Zone.Library && change.To.Order == "AnyOrder" && position is 0 or int.MaxValue && objects.Count > 1)
                    objects = InChosenLibraryOrder(game, ctx.Controller, objects, position == 0);
                // "Shuffle that pile and put it back on top of your library", "the rest on the bottom of your library in a random order" (they lay there
                // in the order they were looked at, for the player to know).
                else if (zone == Zone.Library && change.To.Order == "RandomOrder" && position is 0 or int.MaxValue && objects.Count > 1)
                    objects = objects.OrderBy(_ => game.Rng.Next()).ToImmutableList();
                // With no order given, their owner chooses it (401.4): Lim-Dûl's Vault put the five cards back as revealed.
                // (Hallowed Burial: each owner that of their own; of a token's place nobody is asked.)
                else if (zone == Zone.Library && change.To.Order is null && position is 0 or int.MaxValue && objects.Count > 1)
                    objects = [.. objects.GroupBy(id => state.Object(id) is { IsToken: false } obj ? obj.Owner : (PlayerId?)null)
                        .SelectMany(x => x.Key is { } owner ? InChosenLibraryOrder(game, owner, [.. x], position == 0) : [.. x])];
                // "Put an aura card from your hand onto the battlefield attached to this creature": what it comes in on.
                var onto = zone == Zone.Battlefield ? change.With?.OfType<Attach>().FirstOrDefault()?.To : null;
                // "Return any number of aura cards … to the battlefield attached to creatures you control": each card's host
                // is chosen as it enters (Game.ChooseHost), among what it could be attached to.
                var eachChooses = onto is ObjectSelector { Quantifier: Quantifier.Any };
                ObjectId? host = onto is not null && !eachChooses && Resolver.Objects(onto, ctx) is [var first, ..] ? first : null;
                HashSet<ObjectId> stayed = [];
                // ("Return all artifact and enchantment cards": an aura can't enchant what enters along with it, 303.4f, Open the Vaults.)
                HashSet<ObjectId> comeTogether = zone == Zone.Battlefield ? [.. objects.Where(x => state.Object(x) is not { Zone: Zone.Battlefield })] : null;
                foreach (var id in objects)
                {
                    var obj = state.Object(id);
                    // "Exile this creature, then return it to the battlefield" (Ojutai Exemplars, Flickering Spirit) with it dead since: the card in the
                    // graveyard is another object (400.7). (An aura whose creature has left is found where it went with it, 400.7f.)
                    if (obj is null || !described && MovedSinceTriggered(game, state, obj) || change.Objects is null or Self or Reference && !obj.Card.IsAura && SourceLeftSince(game, state, id))
                        continue;
                    // "Return this artifact to its owner's hand at the beginning of the next end step" (Rakalite), "return this creature to its
                    // owner's hand", of one that has died since: another object (400.7). An aura is found in the graveyard it followed what it
                    // enchanted to ("when enchanted creature dies, return this card to its owner's hand": 400.7f), also once the same ability has brought that back (Journey to Eternity).
                    if ((change.Objects is Self || ObjectsOnceMore.ThisCard(change.Objects)) && SourceLeftSince(game, state, id)
                        && !(obj is { Zone: Zone.Graveyard, Card.IsAura: true } && ctx.TriggerSubject is { IsObject: true } dead
                            && (state.Object(dead.Object.Value) is not { Zone: Zone.Battlefield } || game.MovedWhileResolving(dead.Object.Value))))
                        continue;
                    // "You may exile it. If you do, return target Spirit permanent card from your graveyard" (Iname as One), itself the
                    // target: it's in the graveyard no more.
                    if (change.Objects is ObjectSelector { Quantifier: Quantifier.Target, Filter.Zone.Zone: "Graveyard" } && obj.Zone != Zone.Graveyard)
                        continue;
                    // "Return this card from your graveyard to the battlefield" with it there already (Prized Amalgam's second
                    // delayed trigger, the first having returned it): it isn't the card that was in the graveyard, and nothing
                    // moves from the battlefield to the battlefield.
                    if (zone == Zone.Battlefield && obj.Zone == Zone.Battlefield)
                        continue;
                    // (A sorcery that enters transformed enters as its back face: "put this card from your graveyard onto the battlefield
                    // transformed", Startled Awake.)
                    // "Put the top two cards of that player's library onto the battlefield face down": any card can be there face down.
                    var faceDown = zone == Zone.Battlefield && obj.Zone != Zone.Battlefield && change.States?.Contains("FaceDown") == true;
                    if (zone == Zone.Battlefield && !faceDown && !obj.Card.IsPermanentCard && !(change.States?.Contains("Transformed") == true && obj.Card.Back is { IsPermanentCard: true }))
                        continue;
                    // ("Under their owners' control": each its own owner's. "Return the exiled card to the battlefield under its owner's
                    // control": the card's, not the source's - an unbound "its" is the card moving.)
                    // ("Return each of them to the battlefield under its owner's control" (Semester's End, Sudden Salvation): "its" and "their"
                    // by the name the cards go by, and not the owner of the first of them for all.)
                    var under = change.UnderControlOf is PlayerSelector { Kind: PlayerKind.OwnerOf, Of: var whoseOwner } && (whoseOwner is null or Reference { Binding: null, Text: "their" or "its" }
                        || whoseOwner is Reference { Binding: { } theMoved } && theMoved == (change.Objects as Reference)?.Binding || whoseOwner is Reference { Binding: { } theChosen } && theChosen == (change.Objects as ObjectSelector)?.Binding) ? obj.Owner : controller ?? (zone == Zone.Battlefield ? ctx.Controller : null);
                    ObjectId? attachTo = host is { } worn && worn != id ? host : null;
                    PlayerId? attachToPlayer = null;
                    if (zone == Zone.Battlefield && obj.Zone is not (Zone.Battlefield or Zone.Stack) && onto is ObjectSelector { Quantifier: Quantifier.Any } each)
                        attachTo = game.ChooseHost(each, [obj with { Controller = under ?? obj.Controller }], ctx, under) is [var mine, ..] ? mine : null;
                    // 303.4f: an aura put onto the battlefield without being cast goes onto something it could enchant: the host
                    // the effect names, else one its controller chooses (Game.ChooseEnteringHost). With none, it stays where it is.
                    // (Returned transformed, it is its back face that is an aura, Accursed Witch's, or none any more, Skin Invasion's.)
                    var enters = change.States?.Contains("Transformed") == true && obj.Card.Back is { } otherFace ? obj with { Card = otherFace } : obj;
                    if (zone == Zone.Battlefield && obj.Zone is not (Zone.Battlefield or Zone.Stack) && enters.Card.IsAura && !obj.FaceDown && !faceDown && change.States?.Contains(Game.NonAura) != true)
                    {
                        if (attachTo is null && onto is null)
                            (attachTo, attachToPlayer) = game.ChooseEnteringHost(enters, under ?? obj.Controller, comeTogether);
                        // "Put it onto the battlefield attached to that player" (a curse searched for).
                        else if (attachTo is null && onto is PlayerSelector cursed && Resolver.Players(cursed, ctx) is [var enchantedPlayer, ..])
                            attachToPlayer = enchantedPlayer;
                        if (attachTo is { } enchanting ? game.State.Object(enchanting) is not { } enchanted || !game.CouldEnchant(enters, enchanted, under) : attachToPlayer is null)
                        {
                            stayed.Add(id);
                            continue;
                        }
                    }
                    // "On their choice of the top or bottom of their library": the owner chooses; "on your choice of the top or bottom of its
                    // owner's library" (Not Forgotten, Arashin Sovereign): the effect's controller.
                    var at = change.To.Position == "TopOrBottom" ? (game.Decide(new YesNo(obj.Owner, $"Put {obj.Card.Name} on top of your library?")).Yes ? 0 : int.MaxValue)
                        : change.To.Position == "TopOrBottomAsYouChoose" ? (game.Decide(new YesNo(ctx.Controller, $"Put {obj.Card.Name} on top of {(obj.Owner == ctx.Controller ? "your" : "its owner's")} library?")).Yes ? 0 : int.MaxValue)
                        // "Puts it into their library second from the top or on the bottom."
                        : change.To.Position == "SecondFromTheTopOrBottom" ? (game.Decide(new YesNo(obj.Owner, $"Put {obj.Card.Name} second from the top of your library?")).Yes ? 1 : int.MaxValue)
                        : position;
                    var arriving = zone == Zone.Battlefield && obj.Zone != Zone.Battlefield;
                    // "Return it to the battlefield with one fewer revival counter on it": how many, judged before it moves (as it was).
                    // "An additional +1/+1 counter if it's a creature and an additional loyalty counter if it's a planeswalker": as the card is.
                    var entering = arriving ? (change.With ?? []).Select(w => w is Conditional { If: IsKind { Kinds: { } kinds, Negated: false }, Then: PutCounters onlyFor }
                        ? kinds.Any(k => obj.Card.Types.Contains(k.Value)) ? onlyFor : null : w).OfType<PutCounters>().Select(c => c.Counters?.Count is null or Fixed ? c
                        : Quantities.Evaluate(c.Counters.Count, ctx with { Last = [TargetRef.Of(id)] }) is { } n ? c with { Counters = c.Counters with { Count = new Fixed(Math.Max(0, n)) } } : c).ToList() : [];
                    // "Return it to the battlefield transformed": turned over before it arrives, so it enters as its back face
                    // (the back's enters triggers, not the front's, see it arrive).
                    var enterTransformed = zone == Zone.Battlefield && change.States?.Contains("Transformed") == true;
                    var turnedFirst = enterTransformed && arriving && game.Transform(id, toBack: true);
                    // A card with no other face (a Clone that was a copy of Ojer Kaslem) stays where it is (712.14a).
                    if (enterTransformed && arriving && !turnedFirst && !obj.IsToken && obj.Card.Back is null && !obj.Transformed)
                    {
                        stayed.Add(id);
                        continue;
                    }
                    // "Return those cards to the battlefield … If a land enters this way, it enters tapped" (Silver Surfer, Cosmic Voyager).
                    // "If that card is an enchantment card, it enters tapped and attacking" (Summoner's Grimoire).
                    var enteringAs = arriving ? (change.With ?? []).OfType<Conditional>().Where(x => x.If is IsKind { Kinds: { } asked, Negated: false } && asked.Any(k => obj.Card.Types.Contains(k.Value)))
                        .Select(x => x.Then).OfType<EntersBattlefield>().SelectMany(x => x.States ?? []).ToList() : [];
                    var tappedHere = change.Tapped || enteringAs.Any(x => x is "Tapped" or "TappedAndAttacking") || change.States?.Contains("LandsTapped") == true && obj.Card.IsLand;
                    if (faceDown)
                        game.EnterFaceDown(id, under ?? ctx.Controller, tappedHere);
                    else
                        game.MoveToZone(id, zone, under, tappedHere, at, attachTo: attachTo, attachToPlayer: attachToPlayer);
                    // "If it wasn't put onto the battlefield with this ability" (Kodama of the East Tree): it was.
                    if (zone == Zone.Battlefield && ctx.Source is { } putting && (state.Object(putting) ?? state.LastKnownOf(putting)) is { } putter
                        && putter.Card.Abilities.OfType<TriggeredAbility>().Any(x => x.If is ObjectIs { Aspects: [{ Value: GameObject.PutWithThis }] }))
                        game.Emit(new ChoiceRecorded(id, GameObject.PutWithThis, putting.Value.ToString()));
                    // It enters as its back face: a planeswalker there with that face's loyalty.
                    if (enterTransformed && (turnedFirst || game.Transform(id, toBack: true))
                        && arriving && game.State.Object(id) is { Zone: Zone.Battlefield, Card: { IsPlaneswalker: true, Loyalty: { } loyalty } } turned && turned.CountersOf("loyalty") == 0)
                        game.Emit(new CountersChanged(id, "loyalty", loyalty));
                    // "Put it onto the battlefield tapped and attacking", "return it … tapped and attacking": attacking in the combat
                    // under way; outside combat it just arrives.
                    if (arriving && (change.States?.Contains("Attacking") == true || enteringAs.Any(x => x is "Attacking" or "TappedAndAttacking")) && Game.IsCombatStep(game.State.Step)
                        && game.State.Object(id) is { Zone: Zone.Battlefield } && game.State.Object(id) is var attacker && Characteristics.Of(game.State, attacker).IsCreature)
                        game.EnterAttacking(id);
                    // "Put a creature card from your hand onto the battlefield blocking that creature" (Aetherplasm).
                    if (arriving && change.States?.Contains("Blocking") == true && Game.IsCombatStep(game.State.Step)
                        && game.State.Object(id) is { Zone: Zone.Battlefield } blocker && Characteristics.Of(game.State, blocker).IsCreature
                        && ctx.TriggerSubject is { IsObject: true } atkRef && game.State.Object(atkRef.Object.Value) is { Zone: Zone.Battlefield, Attacking: true } atk)
                        game.Emit(new EnteredBlocking(id, atk.Id));
                    // "Return it to the battlefield with a finality counter on it", "… with two stun counters on it": on what arrived.
                    if (arriving && game.State.Object(id) is { Zone: Zone.Battlefield })
                        foreach (var counters in entering)
                            Execute(counters with { Objects = new Reference(null, "it") }, ctx with { TriggerSubject = null, Last = [TargetRef.Of(id)] });
                    // "Return this card to the battlefield as a non-aura enchantment. It loses 'enchant creature' and gains '…'": a
                    // copy of itself without the Aura subtype and its enchant ability, with what it gains, "that player" fixed now.
                    if (arriving && change.States?.Contains(Game.NonAura) == true && game.State.Object(id) is { Zone: Zone.Battlefield } unaura)
                    {
                        var gains = (change.With?.OfType<GrantAbility>() ?? []).Select(x => (Ability)MTGRulesIR.Lowering.SelfReferenceRepair.Rewrite(x.Ability, node =>
                            node is PlayerSelector { Kind: PlayerKind.ControllerOf } named && Resolver.Players(named, ctx) is [var that]
                                ? new PlayerSelector(that == unaura.Controller ? PlayerKind.You : PlayerKind.EachOpponent) : node)).ToList();
                        game.Emit(new BecameCopy(id, unaura.Card with
                        {
                            Subtypes = unaura.Card.Subtypes.Remove("Aura"),
                            Abilities = [.. unaura.Card.Abilities.Where(x => x is not EnchantAbility), .. gains],
                        }, null));
                    }
                }
                var moved = objects.Where(x => !stayed.Contains(x)).Select(TargetRef.Of).ToImmutableList();
                // "Put any number of cards from your hand on the bottom of your library, then draw that many cards plus one"
                // (Valakut Awakening): "that many" is how many moved.
                return ctx with { Affected = moved, Last = moved, LastAmount = moved.Count };
            }

            case ShuffleInto shuffle:
            {
                // "When this creature dies, shuffle it into its owner's library" once it was exiled in response: that is another object (400.7).
                // (In the graveyard it is one zone on from where the trigger saw it. One killed in response to "at the beginning of the end
                // step, this creature's owner shuffles it into their library" (Lightning Shrieker) is left in the graveyard.)
                var objects = shuffle.Cards is Self && ctx.Source is { } itself && SourceIsAnother(game, state, itself)
                    && !(!SourceLeftSince(game, state, itself) && state.Object(itself) is { Zone: Zone.Graveyard } fallen && fallen.ZoneChangeCount == state.Stack.First(x => x.Id == game.ResolvingItem).SourceZoneChanges + 1)
                    ? [] : Resolver.ForEffect(shuffle.Cards, shuffle.Cards is ObjectSelector { Quantifier: Quantifier.Any or Quantifier.Count, Filter.Controller: { Negated: false, Player: Reference whoseOwn } }
                        // "They shuffle another creature they own into their library" (This Is How It Ends): which one is theirs to say.
                        && Resolver.Players(whoseOwn, ctx) is [var shuffler] ? ctx with { Controller = shuffler, Acting = shuffler } : ctx);
                foreach (var id in objects)
                    game.MoveToZone(id, Zone.Library);
                foreach (var owner in objects.Select(id => state.Object(id)?.Owner).Where(x => x is not null).Distinct())
                    game.Shuffle(owner.Value);
                // A library is shuffled though no card goes into it: "any number of target cards" with none chosen, an empty graveyard.
                // (Not where a card was to be picked from an empty hand: See Beyond.)
                if (objects.Count == 0 && shuffle.Cards is not ObjectSelector { Quantifier: Quantifier.Any, Count: null } && shuffle.Library?.Owner is { } whose)
                    foreach (var player in Resolver.Players(whose, ctx))
                        game.Shuffle(player);
                // "… then draw that many cards": as many as were shuffled in; "the number of cards shuffled into your library this way".
                return ctx with
                {
                    LastAmount = objects.Count,
                    Bindings = new Dictionary<string, ImmutableList<TargetRef>>(ctx.Binds) { [ThisWayKey("ShuffledIntoLibraryThisWay")] = objects.Select(TargetRef.Of).ToImmutableList() },
                };
            }

            // "Exchange your graveyard and library": what was in each goes to the other, all at once.
            case ExchangeZones exchange when ExchangedZone(exchange.First) is { } first && ExchangedZone(exchange.Second) is { } second && first != second:
            {
                foreach (var player in exchange.Player is null ? [ctx.Controller] : Resolver.Players(exchange.Player, ctx))
                {
                    ImmutableList<ObjectId> In(Zone zone) => zone switch
                    {
                        Zone.Hand => state.Player(player).Hand,
                        Zone.Graveyard => state.Player(player).Graveyard,
                        _ => state.Player(player).Library,
                    };
                    var (toSecond, toFirst) = (In(first), In(second));
                    foreach (var card in toSecond)
                        game.MoveToZone(card, second, player);
                    foreach (var card in toFirst)
                        game.MoveToZone(card, first, player);
                }
                return ctx;
            }

            case Shuffle shuffle:
            {
                var players = shuffle.Player is null ? [ctx.Controller] : Resolver.Players(shuffle.Player, ctx);
                // "Put this creature and each creature blocking … it on top of their owners' libraries, then those players shuffle" (Vortex Elemental): those owners.
                if (players.Count == 0 && shuffle.Player is Reference { Binding: null, Text: "those players" })
                    players = [.. (ctx.Last ?? []).Where(x => x.IsObject).Select(x => game.State.Object(x.Object.Value)?.Owner).OfType<PlayerId>().Distinct()];
                foreach (var player in players)
                    game.Shuffle(player);
                return ctx;
            }

            case Discard { Count: Special { Kind: "AllExceptOneOfEachColorNonland" } } vapors:
            {
                List<TargetRef> affected = [];
                foreach (var player in Resolver.Players(vapors.Player, ctx))
                {
                    var nonlands = state.InZone(Zone.Hand, player).Where(x => !x.Card.IsLand).ToList();
                    HashSet<ObjectId> kept = [];
                    foreach (var color in Colors.All)
                    {
                        var ofColor = nonlands.Where(x => !kept.Contains(x.Id) && Characteristics.Of(state, x).Colors.Contains(color)).Select(x => TargetRef.Of(x.Id)).ToImmutableList();
                        if (ofColor.Count == 0)
                            continue;
                        var keep = ofColor.Count == 1 ? ofColor[0]
                            : (game.Decide(new ChooseTargets(player, $"Choose a {color} card to keep", ofColor, 1, 1)).Targets?.FirstOrDefault(ofColor.Contains) ?? ofColor[0]);
                        if (keep.IsObject)
                            kept.Add(keep.Object.Value);
                    }
                    foreach (var card in nonlands.Where(x => !kept.Contains(x.Id)).ToList())
                    {
                        game.Discard(player, card.Id);
                        affected.Add(TargetRef.Of(card.Id));
                    }
                }
                return ctx with { Affected = affected.ToImmutableList(), Last = affected.Count > 0 ? affected.ToImmutableList() : ctx.Last, LastAmount = affected.Count };
            }

            case Discard discard:
            {
                var players = Resolver.Players(discard.Player, ctx);
                // Each player discards (Liliana [+2]): choose in turn order, active player first, before any
                // of the chosen cards are visible in a graveyard.
                if (players.Count > 1)
                    players = state.TurnOrderFrom(state.ActivePlayer).Where(players.Contains).ToImmutableList();
                // ("You choose two of them. That player discards those cards", Noggin Whack: every one of those.)
                var all = discard.Count is Special { Kind: "All" } || discard is { Count: null, UpTo: false, AtRandom: false, Filter.With: [Related { Relation: Relation.Is, To: ObjectSelector { Quantifier: Quantifier.Those } }] };
                // "Discard up to two cards", "discards any number of cards": as many as the player likes.
                var upTo = discard.UpTo || discard.Count is Special { Kind: "AnyNumber" };
                var count = all || discard.Count is Special { Kind: "AnyNumber" } ? int.MaxValue : Quantities.Evaluate(discard.Count, ctx) ?? 1;
                List<(PlayerId Player, List<ObjectId> Cards)> pending = [];
                foreach (var player in players)
                {
                    // "Draw three cards, then discard one of them": of those the step before drew.
                    var among = discard.Filter?.With?.OfType<Related>().FirstOrDefault(x => x.Relation == Relation.Among) is { } from ? Resolver.Objects(from.To, ctx) : null;
                    // "Reveals two cards at random from their hand, then discards each nonland card revealed this way": of
                    // those the step before revealed, not the whole hand.
                    if (discard.Filter?.Qualifiers?.Any(q => q is { Vocabulary: "Provenance", Quality: "Revealed" }) == true)
                        among = (ctx.Affected ?? ctx.Last ?? []).Where(x => x.IsObject).Select(x => x.Object.Value).ToImmutableList();
                    var hand = state.InZone(Zone.Hand, player).Where(x => (discard.Filter is null || Resolver.PoolMatches(discard.Filter, x, ctx)) && among?.Contains(x.Id) != false).Select(x => x.Id).ToList();
                    var take = Math.Min(count, hand.Count);
                    IEnumerable<ObjectId> chosen;
                    // "You may discard one or more land cards" (Loamcrafter Faun): as many as the player likes, one at least.
                    var oneOrMore = discard.Count is Special { Kind: "OneOrMore" };
                    // "Discard two nonland cards with the same name": one at a time, each sharing it with those before, and
                    // the first one with enough to go with it.
                    if (discard.Filter?.With?.OfType<ShareAspect>().FirstOrDefault() is { } share && !all && !upTo && !discard.AtRandom && count > 1)
                        chosen = game.ChooseSharing(player, hand, count, share.Aspect);
                    else if (upTo && !discard.AtRandom && take > 0)
                        chosen = game.Decide(new ChooseTargets(player, "Discard", hand.Select(TargetRef.Of).ToImmutableList(), 0, take)).Targets?.Where(x => x.IsObject && hand.Contains(x.Object.Value)).Select(x => x.Object.Value).Distinct().Take(take) ?? [];
                    // "Discard any number of cards at random" (Rites of Initiation): how many is the player's choice, which ones isn't.
                    else if (upTo && take > 0)
                        chosen = hand.OrderBy(_ => game.Rng.Next()).Take(Math.Clamp(game.Decide(new ChooseNumber(player, "Discard how many cards at random?", 0, take, ctx.Source)).Number, 0, take));
                    else if (oneOrMore && hand.Count > 1)
                        chosen = game.Decide(new ChooseTargets(player, "Discard", hand.Select(TargetRef.Of).ToImmutableList(), 1, hand.Count)).Targets?.Where(x => x.IsObject && hand.Contains(x.Object.Value)).Select(x => x.Object.Value).Distinct().ToList() is { Count: > 0 } some ? some : hand.Take(1);
                    else if (take >= hand.Count)
                        chosen = hand;
                    else if (discard.AtRandom)
                        chosen = hand.OrderBy(_ => game.Rng.Next()).Take(take);
                    else
                        chosen = game.Decide(new ChooseTargets(player, "Discard", hand.Select(TargetRef.Of).ToImmutableList(), take, take)).Targets?.Where(x => x.IsObject).Select(x => x.Object.Value).Take(take) ?? hand.Take(take);
                    pending.Add((player, chosen.ToList()));
                }
                List<TargetRef> affected = [];
                foreach (var (player, cards) in pending)
                    foreach (var id in cards)
                    {
                        game.Discard(player, id, ctx.Controller);
                        affected.Add(TargetRef.Of(id));
                    }
                if (discard.AtRandom)
                    foreach (var (player, cards) in pending.Where(x => x.Item2.Count > 0))
                        game.TakesAChance(player, "discard");
                return ctx with { Affected = affected.ToImmutableList(), LastAmount = affected.Count };
            }

            case Mill mill:
            {
                List<TargetRef> affected = [];
                foreach (var player in Resolver.Players(mill.Player, ctx))
                    // "Defending player mills half their library": counted for the player milling.
                    foreach (var id in game.State.Player(player).Library.Take(game.MillInstead(player, Quantities.Evaluate(mill.Count, ctx with { Acting = player }) ?? 1)).ToList())
                    {
                        game.Emit(new Milled(player, id));
                        game.MoveToZone(id, Zone.Graveyard);
                        affected.Add(TargetRef.Of(id));
                    }
                return ctx with { Affected = affected.ToImmutableList() };
            }

            case CounterSpell counter:
            {
                var objects = Resolver.Objects(counter.Objects, ctx);
                foreach (var id in objects)
                {
                    // "If that spell is countered this way, put it on top of its owner's library instead of into that
                    // player's graveyard", "if an artifact or creature spell is countered this way, put that card onto the
                    // battlefield under your control instead".
                    if (counter.To is { } to && Enum.TryParse<Zone>(to.Zone, out var instead) && state.Object(id) is { } spell && (counter.Only is null || Resolver.PoolMatches(counter.Only, spell, ctx)))
                    {
                        var position = to.Position switch
                        {
                            nameof(Position.Top) => 0,
                            nameof(Position.Bottom) => int.MaxValue,
                            "TopOrBottomAsYouChoose" => game.Decide(new YesNo(ctx.Controller, $"Put {spell.Card.Name} on top of its owner's library?")).Yes ? 0 : int.MaxValue,
                            _ => -1,
                        };
                        game.CounterSpell(id, instead, position, counter.UnderControlOf is null ? null : Resolver.Players(counter.UnderControlOf, ctx).FirstOrDefault(ctx.Controller), ctx.Controller, ctx.Source);
                        // "Exile it with three time counters on it instead of putting it into its owner's graveyard."
                        if (to.WithCounters is { } timed && game.State.Object(id) is { Zone: Zone.Exile } && (Quantities.Evaluate(timed.Count, ctx) ?? 1) is > 0 and var counters)
                            game.Emit(new CountersChanged(id, timed.Kind, counters));
                    }
                    else
                        game.CounterSpell(id, by: ctx.Controller, counterer: ctx.Source);
                }
                var abilities = Resolver.Abilities(counter.Objects, ctx);
                // "Counter target activated ability from an artifact source and destroy that artifact": the permanent the ability is of.
                if (abilities.Count > 0 && counter.Objects is ObjectSelector { Filter.With: { } from } && from.OfType<Related>().Select(x => x.Relation == Relation.AbilityOf ? (x.To as ObjectSelector)?.Binding : null).FirstOrDefault(x => x is not null) is { } sourceName)
                    ctx = ctx with { Bindings = new Dictionary<string, ImmutableList<TargetRef>>(ctx.Binds) { [sourceName] = [.. abilities.Select(x => Conditions.AbilitySource(ctx, x)).Where(x => x is not null).Select(x => TargetRef.Of(x.Id)).Distinct()] } };
                foreach (var ability in abilities)
                    game.CounterAbility(ability);
                // "If that spell's mana value was 3 or less": the spell countered.
                var countered = objects.Select(TargetRef.Of).Concat(abilities.Select(TargetRef.OfAbility)).ToImmutableList();
                return countered.Count > 0 ? ctx with { Last = countered } : ctx;
            }

            // "If that mana is spent on a creature spell, it gains haste": the rider goes with the mana this ability just made.
            case ExileAsItResolves resolving:
                if (ctx.Source is { } exilesIt)
                    foreach (var id in Resolver.Objects(resolving.Spell, ctx).Where(x => state.Object(x) is { Zone: Zone.Stack }))
                        game.Emit(new ChoiceRecorded(id, Game.ExiledAsItResolves, exilesIt.ToString()));
                return ctx;

            case ManaSpentRider rider:
                if (ctx.Source is { } riderMaker)
                    game.Emit(new ManaRiderAttached(ctx.Controller, riderMaker, rider));
                return ctx;

            case AddMana add:
            {
                // "Add {r} or {g}", "add {b}{b} or {g}{g}": one of them, chosen by who adds it. (Payment taps a source for the
                // option it needs without coming here; this is a triggered, loyalty or spell ability's mana, or an activated
                // one with other costs.)
                var addOptions = add.Options;
                if (addOptions.Count > 1)
                {
                    var described = addOptions.Select(x => x switch
                    {
                        ManaAmount amount => string.Concat(amount.Symbols),
                        ManaChoice choice => choice.Choice,
                        _ => x.GetType().Name,
                    }).ToImmutableList();
                    addOptions = [addOptions[Math.Clamp(game.Decide(new ChooseOne(ctx.Controller, "Choose the mana to add", described)).Index, 0, addOptions.Count - 1)]];
                }
                foreach (var option in addOptions)
                    switch (option)
                    {
                        case ManaAmount amount:
                        {
                            var times = amount.Count is null ? 1 : Quantities.Evaluate(amount.Count, ctx) ?? 1;
                            // "Add that much {g}": the damage that set the ability off, the lands just sacrificed, or — where
                            // the effect speaks of excess damage — the excess.
                            if (add.Amount == "ThatMuch")
                                // ("Discard any number of cards. If you do, draw that many cards and add that much {r}" (Neheb, Dreadhorde Champion): as
                                // many as were discarded, whatever the damage was and however many were drawn.)
                                times = ctx.Bindings?.GetValueOrDefault(ThisWayKey("DiscardedThisWay")) is { } discarded ? discarded.Count : Math.Max(0, ctx.Excess > 0 ? ctx.Excess : ctx.LastAmount);
                            for (var i = 0; i < times; i++)
                                foreach (var symbol in amount.Symbols)
                                    game.AddManaSymbol(ctx.Controller, symbol, ctx.Source);
                            break;
                        }
                        // ("Two mana of any one color and two mana of any other color": not the color just made, Open the Omenpaths.)
                        case ManaChoice { Choice: "AnyColor" or "AnyOneColor" or "AnyOtherColor" } choice:
                        {
                            var count = Quantities.Evaluate(choice.Count, ctx) ?? 1;
                            var open = choice.Choice == "AnyOtherColor" && game.Log.OfType<ManaAdded>().LastOrDefault() is { Color: { } first } ? Colors.All.Where(x => x != first).ToList() : [.. Colors.All];
                            var pick = game.Decide(new ChooseOne(ctx.Controller, "Choose a color", open.Select(x => x.ToString()).ToImmutableList()));
                            var color = open[Math.Clamp(pick.Index, 0, open.Count - 1)];
                            game.Emit(new ManaAdded(ctx.Controller, color, count, Source: ctx.Source));
                            break;
                        }
                        // "Add two mana of different colors": a color for each, none twice.
                        case ManaChoice { Choice: "DifferentColors" } different:
                        {
                            var left = Colors.All.ToList();
                            for (var n = Math.Min(Quantities.Evaluate(different.Count, ctx) ?? 2, left.Count); n > 0; n--)
                            {
                                var color = left[Math.Clamp(game.Decide(new ChooseOne(ctx.Controller, "Choose a color", left.Select(x => x.ToString()).ToImmutableList())).Index, 0, left.Count - 1)];
                                left.Remove(color);
                                game.Emit(new ManaAdded(ctx.Controller, color, 1, Source: ctx.Source));
                            }
                            break;
                        }
                        // "Add one mana of the chosen color": the color chosen as the source entered.
                        case ManaChoice { Choice: "TheChosenColor" or "ThatColor" } chosen:
                        {
                            var count = Quantities.Evaluate(chosen.Count, ctx) ?? 1;
                            if (ctx.Source is { } chooser && Colors.OfName(state.Object(chooser)?.Chosen("Color")) is { } color)
                                game.Emit(new ManaAdded(ctx.Controller, color, count, Source: ctx.Source));
                            else if (ctx.Source is { } noted && state.Object(noted)?.Chosen("Color") == Game.ColorlessNoted)
                                game.Emit(new ManaAdded(ctx.Controller, null, count, Source: ctx.Source));
                            else
                                game.Skip(option, "no chosen color");
                            break;
                        }
                        // "That player adds one mana of any type that land produced": a kind it could produce; "add one mana of any type (color) that
                        // land could produce": a kind the named land could make, added by this ability's controller.
                        case ManaChoice { Choice: "AnyTypeProduced" or "AnyTypeCouldProduce" or "AnyColorCouldProduce", Producer: { } producer } produced:
                        {
                            var count = Quantities.Evaluate(produced.Count, ctx) ?? 1;
                            // "A land you control could produce" (Reflecting Pool): every one of them, not ones named before.
                            var producerSelector = produced.Choice != "AnyTypeProduced" && producer is ObjectSelector { Quantifier: Quantifier.Those } those ? those with { Quantifier = Quantifier.All, Binding = null } : producer;
                            var producers = Resolver.Objects(producerSelector, ctx).Select(x => state.Object(x)).Where(x => x is not null && (produced.Choice == "AnyTypeProduced" || x.Id != ctx.Source)).ToList();
                            var kinds = (produced.Choice == "AnyTypeProduced" && producers is [var tappedIt] && ManaPayment.JustProduced(game, tappedIt.Id) is { } justMade ? justMade : producers.SelectMany(x => ManaPayment.Produces(state, x))).Distinct().Where(x => produced.Choice != "AnyColorCouldProduce" || x is not null).ToList();
                            if (kinds.Count == 0)
                                break;
                            // The mana goes to whoever tapped the permanent for it ("that player adds …"), or to this ability's controller.
                            var who = produced.Choice == "AnyTypeProduced" ? producers[0].Controller : ctx.Controller;
                            var kind = kinds.Count == 1 ? kinds[0] : kinds[Math.Clamp(game.Decide(new ChooseOne(who, "Choose a kind of mana", kinds.Select(x => x?.ToString() ?? "Colorless").ToImmutableList())).Index, 0, kinds.Count - 1)];
                            if (kind is { } color)
                                game.Emit(new ManaAdded(who, color, count, Source: ctx.Source));
                            else
                                game.Emit(new ManaAdded(who, null, count, Source: ctx.Source));
                            break;
                        }
                        // "Add mana equal to enchanted permanent's mana cost. (Mana cost includes color. If a mana symbol has multiple
                        // colors, choose one.)": a mana for each symbol - generic, colorless and snow as colorless, X as 0, a
                        // hybrid or Phyrexian symbol as one of its colors.
                        case ManaChoice { Choice: "ManaCostOf", Producer: { } costed }:
                        {
                            if (Resolver.Objects(costed, ctx).Select(x => state.Object(x)).FirstOrDefault(x => x is not null) is not { } of)
                                break;
                            var cost = of.Card.ManaCost;
                            if (cost.Generic + cost.Colorless + cost.Snow is var plain and > 0)
                                game.Emit(new ManaAdded(ctx.Controller, null, plain, Source: ctx.Source));
                            foreach (var (color, n) in cost.Colored.Where(x => x.Value > 0))
                                game.Emit(new ManaAdded(ctx.Controller, color, n, Source: ctx.Source));
                            foreach (var colors in cost.Hybrid.Concat(cost.Phyrexians).Concat(cost.TwoOrColors.Select(x => ImmutableArray.Create(x))))
                            {
                                var color = colors.Length == 1 ? colors[0]
                                    : colors[Math.Clamp(game.Decide(new ChooseOne(ctx.Controller, "Choose a color", colors.Select(x => x.ToString()).ToImmutableList())).Index, 0, colors.Length - 1)];
                                game.Emit(new ManaAdded(ctx.Controller, color, 1, Source: ctx.Source));
                            }
                            break;
                        }
                        // "Add one mana of any color among legendary creatures and planeswalkers you control": one of the colors they have, if any.
                        // "Add one mana of any of the exiled card's colors": of the cards exiled with this permanent.
                        case ManaChoice amongst when ManaPayment.ColorsFromTheGame(amongst) && ctx.Source is { } amongSource && state.Object(amongSource) is { } making:
                        {
                            var colors = ManaPayment.ColorsOf(state, making, amongst).ToList();
                            if (colors.Count == 0)
                                break;
                            var color = colors.Count == 1 ? colors[0] : colors[Math.Clamp(game.Decide(new ChooseOne(ctx.Controller, "Choose a color", colors.Select(x => x.ToString()).ToImmutableList())).Index, 0, colors.Count - 1)];
                            game.Emit(new ManaAdded(ctx.Controller, color, Quantities.Evaluate(amongst.Count, ctx) ?? 1, Source: ctx.Source));
                            break;
                        }
                        // "Add two mana in any combination of colors": a color for each.
                        // "Add three mana in any combination of its colors": of the colors the named card has.
                        case ManaChoice { Choice: "AnyCombination" } combination:
                        {
                            var count = Quantities.Evaluate(combination.Count, ctx) ?? 1;
                            var palette = combination.Producer is { } colorsOf
                                ? Colors.All.Where(c => Resolver.Objects(colorsOf, ctx).Select(state.Object).Any(x => x is not null && Characteristics.Of(state, x).Colors.Contains(c))).ToArray()
                                : ManaPayment.AmongColors(combination).ToArray();
                            for (var n = 0; n < count && palette.Length > 0; n++)
                            {
                                var pick = game.Decide(new ChooseOne(ctx.Controller, "Choose a color", palette.Select(x => x.ToString()).ToImmutableList()));
                                game.Emit(new ManaAdded(ctx.Controller, palette[Math.Clamp(pick.Index, 0, palette.Length - 1)], 1, Source: ctx.Source));
                            }
                            break;
                        }
                        // "For each colored mana symbol in the milled card's mana cost, add one mana of that color" (Charmed Pendant).
                        case ManaChoice { Choice: "MilledCardColoredSymbols" }:
                        {
                            var milled = (ctx.Bindings?.TryGetValue("#cost", out var paidCost) == true && paidCost.Count > 0 ? paidCost : ctx.Affected ?? ctx.Last ?? [])
                                .Where(x => x.IsObject).Select(x => state.Object(x.Object.Value)).FirstOrDefault(x => x is not null);
                            if (milled is not null)
                                foreach (var (color, symCount) in milled.Card.ManaCost.Colored)
                                    if (symCount > 0)
                                        game.Emit(new ManaAdded(ctx.Controller, color, symCount, Source: ctx.Source));
                            // "If you flip over a hybrid card, you get one of either color mana, not both, for each mana symbol."
                            foreach (var either in milled?.Card.ManaCost is { } itsCost ? itsCost.Hybrid.Concat(itsCost.Phyrexians).Concat(itsCost.TwoOrColors.Select(x => ImmutableArray.Create(x))) : [])
                            {
                                var one = either.Length == 1 ? 0 : game.Decide(new ChooseOne(ctx.Controller, "Choose a color", either.Select(x => x.ToString()).ToImmutableList())).Index;
                                game.Emit(new ManaAdded(ctx.Controller, either[Math.Clamp(one, 0, either.Length - 1)], 1, Source: ctx.Source));
                            }
                            break;
                        }
                        default:
                            game.Skip(option, "mana option");
                            break;
                    }
                return ctx;
            }

            // "You may play an additional land this turn", "you may play x additional lands this turn".
            case ExtraLandPlays { EachTurn: false } extra when extra.Duration is null or ThisTurn && extra.Count is Fixed or Variable:
                foreach (var player in Resolver.Players(extra.Player ?? new PlayerSelector(PlayerKind.You), ctx))
                    game.Emit(new ExtraLandsGranted(player, Quantities.Evaluate(extra.Count, ctx) ?? 0));
                return ctx;

            case ManaRestriction restriction:
                if (ctx.Source is { } maker)
                    game.RestrictRecentMana(ctx.Controller, restriction, maker);
                return ctx;

            // "Double the amount of each type of unspent mana you have": as much again of each color and of colorless. Mana
            // that may be spent only on some things counts with its type; the mana added has no such restriction.
            case DoubleMana doubling:
                foreach (var player in Resolver.Players(doubling.Player ?? new PlayerSelector(PlayerKind.You), ctx))
                {
                    var has = state.Player(player);
                    foreach (var color in Colors.All.Cast<Color?>().Append(null))
                    {
                        var amount = (color is { } c ? has.Pool.Of(c) : has.Pool.Colorless) + has.RestrictedList.Where(x => x.Color == color).Sum(x => x.Amount);
                        if (amount > 0)
                            game.Emit(new ManaAdded(player, color, amount, ctx.Source));
                    }
                }
                return ctx;

            // "Change the text of target spell or permanent by replacing all instances of one color word with another."
            case ChangeText change when change.Words is { Count: > 0 }:
            {
                var until = change.Duration is null ? -1 : UntilTurn(change.Duration, state, ctx.Controller);
                if (until is null)
                    return Skipped(game, change, $"duration {change.Duration.GetType().Name}", ctx);
                foreach (var id in Resolver.Objects(change.Objects, ctx))
                {
                    if (state.Object(id) is not { Zone: Zone.Battlefield or Zone.Stack } changed)
                        continue;
                    // Which kind of word, among those the text has; then which word of it, and what it becomes.
                    var kinds = change.Words.Where(kind => Game.WordsIn(changed.Card, kind).Count > 0).ToImmutableList();
                    if (kinds.Count == 0)
                        continue;
                    var kind = kinds.Count == 1 ? kinds[0] : kinds[Math.Clamp(game.Decide(new ChooseOne(ctx.Controller, "Change which kind of word?", kinds)).Index, 0, kinds.Count - 1)];
                    var words = Game.WordsIn(changed.Card, kind);
                    var from = words.Count == 1 ? words[0] : words[Math.Clamp(game.Decide(new ChooseOne(ctx.Controller, "Replace which word?", words)).Index, 0, words.Count - 1)];
                    var options = (change.To is { } only ? [only] : Choices.Options(kind, ctx.Controller, ctx, [from, .. change.NotTo ?? []]) ?? [])
                        .Where(x => !x.Equals(from, StringComparison.OrdinalIgnoreCase) && !(change.NotTo ?? []).Contains(x, StringComparer.OrdinalIgnoreCase)).ToImmutableList();
                    if (options.Count == 0)
                        continue;
                    var to = options.Count == 1 ? options[0] : options[Math.Clamp(game.Decide(new ChooseOne(ctx.Controller, $"Replace {from} with?", options)).Index, 0, options.Count - 1)];
                    game.ChangeText(id, from, to, kind, until == -1 ? null : until);
                }
                return ctx;
            }

            // "You may pay {w} to end this effect": the cost is recorded on the permanent (Game.EndEffectByPaying).
            case PayToEnd { Cost: PayMana endCost }:
                if (ctx.Source is { } ending && state.Object(ending) is { Zone: Zone.Battlefield })
                    game.Emit(new ChoiceRecorded(ending, Game.PayToEndChoice, string.Concat(endCost.Symbols)));
                return ctx;

            // "Until end of turn, you don't lose this mana as steps and phases end."
            case ManaDoesntEmpty { Duration: UntilPhase { Phase.Phase: "EndOfCombatStep" } }:
                game.KeepManaMade(ctx.Controller, combat: true);
                return ctx;

            case ManaDoesntEmpty { Duration: null or ThisTurn or UntilPhase { Phase.Phase: "EndOfTurn" } }:
                game.KeepManaMade(ctx.Controller, combat: false);
                return ctx;

            // "Each player gains control of all permanents they own": each player, of what "they" names for that player.
            case GainControl { Player: PlayerSelector { Kind: PlayerKind.EachPlayer } } each when MentionsThatPlayer(each.Objects):
            {
                ImmutableList<TargetRef> gained = [];
                // (Already taken player by player, EachUnnamedPlayer, the one acting is the one.)
                foreach (var one in ctx.Acting is { } acting ? [acting] : Resolver.Players(each.Player, ctx))
                {
                    var theirs = Resolver.Objects(each.Objects, ctx with { Acting = one });
                    if (!game.GainControl(theirs, one, each.Duration, ctx))
                        return Skipped(game, each, "control change duration", ctx);
                    gained = gained.AddRange(theirs.Select(TargetRef.Of));
                }
                return ctx with { Last = gained };
            }

            // "Each player gains control of each land they own that you control": each of them goes to its owner.
            case GainControl { Player: PlayerSelector { Kind: PlayerKind.OwnerOf, Of: Reference { Binding: null, Text: "its" } } } owners:
            {
                var objects = Resolver.Objects(owners.Objects, ctx);
                foreach (var id in objects)
                    if (state.Object(id) is { } owned && !game.GainControl([id], owned.Owner, owners.Duration, ctx))
                        return Skipped(game, owners, "control change duration", ctx);
                return ctx with { Last = objects.Select(TargetRef.Of).ToImmutableList() };
            }

            // "For each nonland permanent, choose a player at random. Then each player gains control of each permanent for which they were chosen" (Scrambleverse).
            case GainControl { Player: PlayerSelector { Kind: PlayerKind.AnyPlayer, Binding: "#random" } } randomControl:
            {
                var objects = Resolver.Objects(randomControl.Objects, ctx);
                var players = state.PlayersInGame.ToList();
                if (players.Count > 0)
                    foreach (var id in objects)
                    {
                        var picked = players[game.Rng.Next(players.Count)];
                        game.GainControl([id], picked, randomControl.Duration, ctx);
                    }
                var refs = objects.Select(TargetRef.Of).ToImmutableList();
                return ctx with { Affected = refs, Last = refs };
            }

            case GainControl control:
            {
                var players = Resolver.Players(control.Player, ctx);
                // "An opponent of your choice gains control of it" (Khârn the Betrayer): nobody was chosen before; there is one opponent.
                if (players.Count == 0 && control.Player is PlayerSelector { Kind: PlayerKind.Chosen })
                    players = [.. state.OpponentsOf(ctx.Controller)];
                var player = players.Count > 0 ? players[0] : ctx.Controller;
                // "Gain control of a land you don't control": one of them, chosen.
                var objects = control.Objects is ObjectSelector { Quantifier: Quantifier.Any or Quantifier.Count } ? Resolver.ForEffect(control.Objects, ctx) : Resolver.Objects(control.Objects, ctx);
                if (!game.GainControl(objects, player, control.Duration, ctx))
                    return Skipped(game, control, "control change duration", ctx);
                return ctx with { Last = objects.Select(TargetRef.Of).ToImmutableList() };
            }

            case Fight fight:
            {
                var fighters = Resolver.Objects(fight.Fighter, ctx);
                // "Fights target creature an opponent controls chosen at random": one of them, no one choosing.
                var opponents = fight.Opponent is null ? []
                    : fight.Opponent is ObjectSelector { Quantifier: Quantifier.Any } random && random.Filter?.Qualifiers?.Any(q => q is { Vocabulary: "Manner", Quality: "AtRandom" }) == true ? Resolver.ForEffect(random, ctx)
                    : Resolver.Objects(fight.Opponent, ctx);
                // "Choose target creature you control and target creature you don't control. … Then those creatures fight each other":
                // "those creatures" are the two targets, each declared on its own.
                if (fight.EachOther && fighters.Count < 2 && fight.Fighter is Reference { Text: var plural } && plural?.EndsWith("creatures", StringComparison.Ordinal) == true
                    && ctx.TargetsBySelector?.Where(x => x.Key is ObjectSelector { Quantifier: Quantifier.Target }).SelectMany(x => x.Value).Where(x => x.IsObject).Select(x => x.Object.Value)
                        .Distinct().Where(x => state.Object(x)?.Zone == Zone.Battlefield).ToList() is { Count: 2 } targeted)
                    fighters = [.. targeted];
                if (fight.EachOther && fighters.Count >= 2)
                    opponents = [fighters[1]];
                if (fighters.Count == 0 || opponents.Count == 0)
                    return ctx;
                var a = state.Object(fighters[0]);
                var b = state.Object(opponents[0]);
                if (a is null || b is null)
                    return ctx;
                var aTraits = Characteristics.Of(state, a);
                var bTraits = Characteristics.Of(state, b);
                // With one of them off the battlefield or no longer a creature, neither fights (701.14b): Guild Feud with one creature put there.
                if (a.Zone != Zone.Battlefield || b.Zone != Zone.Battlefield || !aTraits.IsCreature || !bTraits.IsCreature)
                    return ctx;
                // "If the creature the opponent controls is dealt excess damage this way": what the fighter deals it beyond what
                // is lethal, as it's dealt (with deathtouch, any of it is lethal).
                var mark = game.Log.Count;
                game.DealDamage(a.Id, TargetRef.Of(b.Id), aTraits.Power, combat: false);
                var beyondLethal = ExcessSince(game, mark, TargetRef.Of(b.Id));
                game.DealDamage(b.Id, TargetRef.Of(a.Id), bTraits.Power, combat: false);
                // "Whenever a creature you control fights."
                game.Emit(new KeywordActionTaken("Fight", ctx.Controller, a.Id, b.Id));
                return ctx with { LastAmount = Math.Max(0, aTraits.Power), Excess = beyondLethal };
            }

            // "Unattach {this}" as a cost on the creature it equips: the equipment attached to it comes off (or the object itself, if it is what is attached).
            case Attach { To: null } unattach:
            {
                // (What came off is what was affected: as a cost, what "{this}" names in the effect when it's the granter.)
                var cameOff = ImmutableList.CreateBuilder<TargetRef>();
                // "You may unattach an equipment from a creature you control. If you do, tap that creature" (Akiri, Fearless Voyager): one,
                // and that creature is the one it was attached to.
                var from = (unattach.Attachment as ObjectSelector)?.Filter?.With?.OfType<Related>().FirstOrDefault(x => x is { Relation: Relation.AttachedTo, To: ObjectSelector { Quantifier: Quantifier.Any, Binding: not null } })?.To as ObjectSelector;
                foreach (var id in unattach.Attachment is null or Self ? (ctx.Source is { } own ? [own] : []) : from is null ? Resolver.Objects(unattach.Attachment, ctx) : Resolver.ForEffect(unattach.Attachment, ctx))
                {
                    var obj = game.State.Object(id);
                    if (obj is null)
                        continue;
                    if (from is not null && obj.AttachedTo is { } wearer)
                        ctx.Binds[from.Binding] = [TargetRef.Of(wearer)];
                    if (obj.AttachedTo is not null)
                    {
                        game.Emit(new Attached(id, null));
                        cameOff.Add(TargetRef.Of(id));
                    }
                    else
                        // "Unattach all Equipment from them."
                        foreach (var equipment in game.State.Battlefield.Where(x => x.AttachedTo == id && x.Card.IsEquipment).ToList())
                        {
                            game.Emit(new Attached(equipment.Id, null));
                            cameOff.Add(TargetRef.Of(equipment.Id));
                        }
                }
                return ctx with { Affected = cameOff.ToImmutable() };
            }

            case Attach { OneEach: true } each:
            {
                var left = Resolver.Objects(each.Attachment, ctx);
                foreach (var host in Resolver.Objects(each.To, ctx))
                {
                    var could = left.Where(x => game.State.Object(x) is { } worn && game.State.Object(host) is { } wearer && game.CouldBeAttached(worn, wearer)).Select(TargetRef.Of).ToImmutableList();
                    if (could.Count == 0)
                        continue;
                    if (game.Decide(new ChooseTargets(ctx.Controller, $"Attach to {game.State.Object(host).Card.Name}", could, 0, 1, ctx.Source)).Targets?.FirstOrDefault(could.Contains) is not { IsObject: true } chosen)
                        continue;
                    game.Emit(new Attached(chosen.Object.Value, host));
                    left = left.Remove(chosen.Object.Value);
                }
                return ctx;
            }

            // "For each aura attached to you, attach it to an opponent of your choice": those that could enchant that player.
            // "… to target permanent or player" (Ardenn) with a player the target: likewise.
            case Attach onto when onto.To is PlayerSelector || onto.To is ObjectSelector { Quantifier: Quantifier.Target } && Resolver.Players(onto.To, ctx).Count > 0:
            {
                if (Resolver.Players(onto.To, ctx) is not [var cursed, ..])
                    return ctx;
                foreach (var id in ToAttach(onto.Attachment, ctx))
                    if (game.State.Object(id) is { Zone: Zone.Battlefield } aura && aura.AttachedToPlayer != cursed
                        && aura.Card.Abilities.OfType<EnchantAbility>().FirstOrDefault()?.Target is { } enchants && Resolver.Players(game.State, enchants, aura.Controller, id).Contains(cursed))
                        game.Emit(new Attached(id, null, cursed));
                return ctx;
            }

            case Attach attach:
            {
                attach = FitsOn.Offered(attach, ctx);
                var attachments = ToAttach(attach.Attachment, ctx);
                // "Unattach all equipment from target creature": no host.
                if (attach.To is null)
                {
                    foreach (var id in attachments)
                        game.Emit(new Attached(id, null));
                    return ctx;
                }
                // "Attach it to another creature", "that player attaches this aura to a land of their choice", "attach all auras
                // enchanting target permanent to another permanent with the same controller": one host, chosen as it resolves
                // (Game.ChooseHost), among what they could be attached to.
                // "Attach it to a creature you control" (Bronzehide Lion returning as an aura): the same, counted "a".
                var hosts = attach.To is ObjectSelector { Quantifier: Quantifier.Any } or ObjectSelector { Quantifier: Quantifier.Count, Count: Fixed { Value: 1 }, UpTo: false }
                    && attach.To is ObjectSelector chosenHost
                    ? game.ChooseHost(chosenHost with { Quantifier = Quantifier.Any, Count = null }, attachments.Select(game.State.Object).Where(x => x is not null).ToList(), ctx)
                    : Resolver.Objects(attach.To, ctx);
                // "Return target Equipment card … to the battlefield, then attach it to that token" (Ratonhnhaké꞉ton): the last this made, if it's still there.
                if (hosts.Count == 0 && attach is { Attachment: Reference { Text: "it" }, To: ObjectSelector { Quantifier: Quantifier.Those, Filter.Kinds: [{ Value: "Token" }] } } && ctx.Source is { } arming
                    && game.Log.OfType<ChoiceRecorded>().LastOrDefault(x => x.Kind == "CreatedWith" && x.Value.StartsWith($"{arming.Value}@")) is { Object: var newest } && game.State.Object(newest) is { Zone: Zone.Battlefield })
                    hosts = [newest];
                // "Can be attached only to a legendary creature", an aura onto something it couldn't enchant: it stays where it is (701.3b).
                if (hosts.Count > 0)
                    foreach (var id in attachments)
                        if (game.State.Object(id) is not { } worn || game.State.Object(hosts[0]) is not { } wearer || worn.AttachedTo != wearer.Id && game.CouldBeAttached(worn, wearer))
                            game.Emit(new Attached(id, hosts[0]));
                return ctx;
            }

            case GameOutcome outcome:
            {
                if (outcome.Result == "Draw" && !outcome.Cant)
                {
                    game.Emit(new GameEnded(null, "draw"));
                    return ctx;
                }
                foreach (var player in Resolver.Players(outcome.Player, ctx))
                    if (outcome.Result == "Win" && !outcome.Cant)
                        game.Win(player);
                    else if (outcome.Result == "Lose" && !outcome.Cant)
                    {
                        // "You can't lose the game" stops an effect that says you do; "if you would lose the game, instead …" replaces it.
                        if (!game.OutcomeBarred(player, "Lose") && !game.ReplaceLoss(player))
                            game.Emit(new PlayerLost(player, "effect"));
                    }
                    // "You can't lose the game this turn and your opponents can't win the game this turn": held for the turn (Game.OutcomeBarred).
                    else if (outcome is { Cant: true, ThisTurn: true, Result: "Win" or "Lose" })
                        game.Emit(new LifeGainBanned(new LifeGainBan([player], state.Turn, Game.OutcomeBar + outcome.Result)));
                    else
                        game.Skip(outcome, "outcome");
                return ctx;
            }

            case EndTheTurn ends:
                if (ends.CombatOnly)
                    game.EndTheCombat();
                else
                    game.EndTheTurn();
                return ctx;

            case ExtraTurn extra:
            {
                // "Take an extra turn after this one for each coin that comes up heads": that many, none for none.
                var extraTurns = extra.Count is null ? 1 : Math.Clamp(Quantities.Evaluate(extra.Count, ctx) ?? 0, 0, 64);
                foreach (var player in Resolver.Players(extra.Player, ctx))
                    for (var i = 0; i < extraTurns; i++)
                    {
                        game.ExtraTurns.Push(player);
                        // The queue of turns isn't state: the log says one was added, for whoever reads it.
                        game.Emit(new Note($"{player} will take an extra turn"));
                        game.AddedTurn = (state.Turn, ctx.Source, player);
                    }
                return ctx;
            }

            case LookAt look:
            {
                var seen = Resolver.Objects(look.What, ctx).Select(TargetRef.Of).ToImmutableList();
                // ("That player looks at the top three cards of your library": they see them, and you don't.)
                if (seen.Count > 0)
                    foreach (var viewer in look.Player is null ? [ctx.Controller] : Resolver.Players(look.Player, ctx))
                        game.Emit(new Revealed(seen.Where(x => x.IsObject).Select(x => x.Object.Value).ToImmutableList(), viewer));
                // "Look at the top five cards of your library. You may reveal any number of creature cards from among them …. Put
                // the rest on the bottom" (Lead the Stampede): when no step says what's left, the cards looked at still there (Resolver.Leftovers).
                if (seen.Count > 0)
                    ctx.Binds["#looked"] = seen;
                return seen.Count == 0 ? NoneFound(look.What, ctx) : ctx with { Last = seen, Affected = seen };
            }

            // "Each player reveals the top five cards of their library": each from their own.
            case Reveal { Player: PlayerSelector { Kind: PlayerKind.EachPlayer or PlayerKind.EachOpponent } } reveal when Resolver.Players(reveal.Player, ctx) is { Count: > 1 } revealers:
            {
                List<TargetRef> all = [];
                foreach (var player in revealers)
                    all.AddRange(Resolver.Objects(reveal.What, ctx with { Last = [TargetRef.Of(player)] }).Select(TargetRef.Of));
                if (all.Count > 0)
                    game.Emit(new Revealed(all.Where(x => x.IsObject).Select(x => x.Object.Value).ToImmutableList()));
                return all.Count == 0 ? ctx : ctx with { Last = all.ToImmutableList(), Affected = all.ToImmutableList(), Rest = null };
            }

            case Reveal reveal:
            {
                // "Defending player reveals the top card of their library": "their" is the one revealing.
                var revealing = reveal.Player is PlayerSelector { Kind: not PlayerKind.You } && ctx.Acting is null && Resolver.Players(reveal.Player, ctx) is [var revealer] ? ctx with { Acting = revealer } : ctx;
                // "You may reveal an angel card, a demon card, and/or a dragon card from among them", "reveal any number of creature cards from their hand": chosen part by part or any number.
                // "Reveal an instant card you own from outside the game" (Cunning Wish), "target player reveals three cards from
                // their hand" (Blackmail): the pick of whose cards they are.
                // "Reveal two cards from your hand that share a color" (Illuminated Folio): the second is picked among those that go with the first.
                var shown = (reveal.What is ObjectSelector { Filter: { Zone.Zone: nameof(Zone.Hand), With: { } alike } handed, Count: Fixed { Value: > 1 and var number } } && alike.OfType<ShareAspect>().FirstOrDefault() is { } common
                    ? game.ChooseSharing(revealing.Acting ?? revealing.Controller, Resolver.Candidates(handed, revealing).Where(o => Filters.Matches(game.State, handed, o, revealing.Controller, revealing.Source, ctx: revealing)).Select(o => o.Id).ToList(), number, common.Aspect, "Reveal").ToImmutableList()
                    : reveal.What is Union { Conjunction: Connective.AndOr or Connective.Or } or ObjectSelector { Count: Special { Kind: "AnyNumber" } } or ObjectSelector { Filter.Zone.Zone: "OutsideTheGame" or nameof(Zone.Hand), Quantifier: Quantifier.Count }
                    ? Resolver.ForEffect(reveal.What, revealing)
                    : Resolver.Objects(reveal.What, revealing)).Select(TargetRef.Of).ToImmutableList();
                // "Exactly two cards you own with different names from outside the game" (Extrapolate the Impossible): with fewer, none.
                if (reveal.What is ObjectSelector { UpTo: false, Count: Fixed { Value: > 1 and var exactly }, Filter: { Zone.Zone: "OutsideTheGame", With: { } apart } } && apart.Any(x => x is Distinct { Characteristic: "Name" })
                    && shown.Select(x => state.Object(x.Object.Value)?.Card.Name).Distinct().Count() < exactly)
                    return ctx with { Last = [], Affected = [], LastAmount = 0 };
                if (shown.Count > 0)
                    game.Emit(new Revealed(shown.Where(x => x.IsObject).Select(x => x.Object.Value).ToImmutableList()));
                // "You may reveal up to two instant and/or sorcery cards from among them and put the revealed cards into your hand"
                // with none among them: none were revealed, not every card looked at, and "the rest" are all of those.
                // ("A creature card and/or a land card from among them", Gift of the Gargantuan, with neither.)
                if (shown.Count == 0 && FromAmongThem(reveal.What))
                    // (And "all land cards revealed this way", after the rest have been put away, are none: Zimone's Experiment.)
                    return ctx with { Last = [], Affected = [], LastAmount = 0, Rest = ctx.Rest ?? ctx.Affected ?? ctx.Last, Bindings = new Dictionary<string, ImmutableList<TargetRef>>(ctx.Binds) { [ThisWayKey("RevealedThisWay")] = [] } };
                // Remember what was revealed under "#revealed" so a later "put the cards you revealed this way on the bottom"
                // (Sanity Grinding, after a Mill step) still finds them without disturbing Rest for "the rest" cards.
                if (shown.Count > 0)
                    ctx.Binds["#revealed"] = shown;
                // Revealed from among the cards looked at: the ones not revealed are the rest.
                var notShown = FromAmongThem(reveal.What) && (ctx.Rest ?? ctx.Bindings?.GetValueOrDefault("#looked")) is { Count: > 0 } lookedAt
                    ? lookedAt.Where(x => !shown.Contains(x)).ToImmutableList() : null;
                return shown.Count == 0 ? NoneFound(reveal.What, ctx) : ctx with { Last = shown, Affected = shown, LastAmount = shown.Count, Rest = notShown };
            }

            case RevealUntil until when until.Until is PlayerAction { What: ObjectSelector wanted }:
            {
                var players = until.Player is null ? [ctx.Controller] : Resolver.Players(until.Player, ctx);
                List<TargetRef> revealed = [];
                List<TargetRef> found = [];
                // "Exile cards from the top of your library until you exile cards with total mana value 4 or greater": the
                // cards together, not one of them, meet the bound; all of them are what was found ("from among them").
                var totalBound = wanted.Filter?.With is [CharacteristicBound { Total: true, Characteristics: [var totaled] } bound] ? bound : null;
                var threshold = totalBound is null ? 0 : Quantities.Evaluate(totalBound.Value, ctx) ?? 0;
                // "Until you reveal that many creature cards": that many found, not the first.
                // ("Until you reveal two land cards" may carry its count on the cards wanted.)
                var wantedCount = until.Until is PlayerAction { Count: { } howMany } ? Quantities.Evaluate(howMany, ctx) ?? 1
                    : wanted is { Quantifier: Quantifier.Count, Count: { } wantedHowMany and (not Special or Special { Kind: "ThatMany" }) } ? Quantities.Evaluate(wantedHowMany, ctx) ?? 1 : 1;
                // "… or x cards are revealed, whichever comes first".
                var most = until.AtMost is { } cap ? Math.Max(0, Quantities.Evaluate(cap, ctx) ?? 0) : int.MaxValue;
                foreach (var player in players)
                {
                    var total = 0;
                    var foundHere = 0;
                    if (totalBound is null && wantedCount <= 0)
                        continue;
                    foreach (var id in game.State.Player(player).Library.Take(most).ToList())
                    {
                        revealed.Add(TargetRef.Of(id));
                        game.Emit(new Revealed([id]));
                        if (until.Verb == "Exile")
                        {
                            game.MoveToZone(id, Zone.Exile);
                            // ("A card exiled with Krang & Shredder": exiled with it as by any other exiling.)
                            if (ctx.Source is { } exiling && game.State.Object(exiling) is { } exiledBy && game.State.Object(id) is { Zone: Zone.Exile } gone)
                                game.Emit(new ExiledWith(new ExileLink(exiling, exiledBy.ZoneChangeCount, id, gone.ZoneChangeCount, player, ctx.Controller)));
                        }
                        if (totalBound is not null)
                        {
                            if (game.State.Object(id) is { } counted)
                                total += Filters.CharacteristicValue(totalBound.Characteristics[0], counted, Characteristics.Of(game.State, counted));
                            if (Filters.Compare(total, totalBound.Comparison, threshold))
                                break;
                            continue;
                        }
                        if (game.State.Object(id) is { } card && Resolver.PoolMatches(wanted.Filter ?? new ObjectFilter(), card, ctx))
                        {
                            found.Add(TargetRef.Of(id));
                            if (++foundHere >= wantedCount)
                                break;
                        }
                    }
                }
                if (totalBound is not null)
                    found = revealed;
                // "When you reveal a creature card this way" a step or two later reads what was revealed here (RevealedThisWay).
                var revealedBinds = new Dictionary<string, ImmutableList<TargetRef>>(ctx.Bindings ?? []) { [RevealedThisWay] = revealed.ToImmutableList() };
                // What it was looking for, by its own name too: "… puts the rest on the bottom …. Each player may cast the nonland card they
                // exiled" is said when something else was last (Guff Rewrites History).
                // (A binding that says it is for all of them means every card exiled, "puts the exiled cards on the bottom", Possibility Storm.)
                if (wanted.Binding is { } foundBinding && !foundBinding.StartsWith("#all", StringComparison.Ordinal))
                {
                    revealedBinds[foundBinding] = found.ToImmutableList();
                    if (ctx.Bindings is not null)
                        ctx.Binds[foundBinding] = found.ToImmutableList();
                }
                return ctx with { Last = found.ToImmutableList(), Affected = revealed.ToImmutableList(), Rest = revealed.Except(found).ToImmutableList(), Bindings = revealedBinds };
            }

            case Skip { Phase.Phase: "Turn" } skipTurn:
            {
                var turns = Quantities.Evaluate(skipTurn.Turns, ctx) ?? 1;
                foreach (var player in skipTurn.Player is null ? [ctx.Controller] : Resolver.Players(skipTurn.Player, ctx))
                    game.TurnsToSkip[player] = game.TurnsToSkip.GetValueOrDefault(player) + turns;
                game.Emit(new ChoiceMade(ctx.Controller, "skip turn", turns.ToString()));
                return ctx;
            }

            // "Target player skips all combat phases of their next turn": every combat of the next turn that player begins.
            case Skip { Event: "AllCombatPhasesOfNextTurn" } skipCombats:
            {
                foreach (var player in skipCombats.Player is null ? [ctx.Controller] : Resolver.Players(skipCombats.Player, ctx))
                    game.CombatsSkippedAfter[player] = state.Turn;
                return ctx;
            }

            // "That player skips that draw": the draw being replaced just doesn't happen (Game.ReplaceDraw).
            case Skip { Event: "ThatDraw" }:
                return ctx;

            // "The player skips each instance of the chosen step or phase this turn" with the main phase chosen: both main phases.
            case Skip { Phase.Phase: "MainPhase" or "Main" } skipMain:
            {
                foreach (var player in skipMain.Player is null ? [ctx.Controller] : Resolver.Players(skipMain.Player, ctx))
                {
                    game.Emit(new StepSkipScheduled(player, Step.Main1));
                    game.Emit(new StepSkipScheduled(player, Step.Main2));
                }
                return ctx;
            }

            // "Target player skips their next combat phase this turn" (Moment of Silence): of this turn only, so nothing for a player whose turn it isn't.
            case Skip { Event: "ThisTurn" } now when Game.SkippableStep(now.Phase?.Phase) is { } skippedNow:
            {
                foreach (var player in now.Player is null ? [ctx.Controller] : Resolver.Players(now.Player, ctx))
                    game.Emit(new PlayRestricted(new PlayRestriction(player, Game.SkipsThisTurn + skippedNow, null, ctx.Source, ctx.Controller, state.Turn)));
                return ctx;
            }

            case Skip skip when Game.SkippableStep(skip.Phase?.Phase) is { } skipped:
            {
                foreach (var player in skip.Player is null ? [ctx.Controller] : Resolver.Players(skip.Player, ctx))
                    game.Emit(new StepSkipScheduled(player, skipped));
                return ctx;
            }

            // "Target creature blocks this creature this turn if able"; "it must be blocked this turn if able".
            // "It can block an additional creature this turn."
            case CanBlock { Count: { } howMany } canBlock:
            {
                var objects = canBlock.Objects is null ? (ctx.Source is { } s ? [s] : []) : Resolver.Objects(canBlock.Objects, ctx);
                foreach (var id in objects)
                    game.Emit(new TemporaryEffectAdded(Hold(new TemporaryEffect(id, 0, 0, [], state.Turn, Restrictions: [Characteristics.BlockAllowance(howMany)]), effect, ctx)));
                return ctx;
            }

            case MustBlock must when must.Attacker is not null && must.Duration is ThisTurn or UntilPhase { Phase.Phase: "EndOfTurn" }:
            {
                var attackers = must.Attacker is Self ? (ctx.Source is { } own ? [own] : []) : Resolver.Objects(must.Attacker, ctx);
                // It changes nothing about the creatures, so it isn't fixed which they are (611.2c).
                if (must.Blockers is ObjectSelector { Quantifier: Quantifier.All, Filter: { With: null, Qualifiers: null, Controller: null, Zone: null } every })
                {
                    foreach (var attacker in attackers)
                        game.Emit(new BlockRequired(new BlockRequirement(null, attacker, state.Turn, every) { Combat = ThisCombat(must.Duration, state) }));
                    return ctx;
                }
                foreach (var blocker in Resolver.Objects(must.Blockers, ctx))
                    foreach (var attacker in attackers)
                        game.Emit(new BlockRequired(new BlockRequirement(blocker, attacker, state.Turn) { Combat = ThisCombat(must.Duration, state) }));
                return ctx;
            }
            case ChooseBlocks chooseBlocks:
                return ChooseBlocksFor(chooseBlocks.Chooser, false, ctx, chooseBlocks.Duration is ThisTurn { Period: "Combat" });

            case ChooseAttacks chooseAttacks:
                return ChooseBlocksFor(chooseAttacks.Chooser, true, ctx);

            case MustBlock mustBlock:
            {
                var until = UntilTurn(mustBlock.Duration, state, ctx.Controller) ?? state.Turn;
                foreach (var id in Resolver.Objects(mustBlock.Blockers, ctx))
                    game.Emit(new TemporaryEffectAdded(Hold(new TemporaryEffect(id, 0, 0, [], until == -1 ? null : until, Restrictions: ["MustBlock"]), effect, ctx)));
                return ctx;
            }

            case CastAsThoughFlash flash:
            {
                var until = UntilTurn(flash.Duration, state, ctx.Controller);
                if (until is null)
                    return Skipped(game, flash, "duration", ctx);
                game.Emit(new PlayRestricted(new PlayRestriction(ctx.Controller, "Flash", flash.Spells, ctx.Source, ctx.Controller, until == -1 ? null : until)));
                return ctx;
            }

            // "Count the number of permanents you control. Your life total becomes that number."
            case Tally tally:
                return ctx with { LastAmount = Quantities.Evaluate(tally.Amount, ctx) ?? 0 };

            // "Target player activates a mana ability of each land they control. Then that player loses all unspent mana and you add
            // the mana lost this way": each untapped land of theirs tapped for mana as payment would (choosing the color where it makes
            // several), then their pool emptied, and what was in it added to yours.
            case ManaDrained drained:
            {
                var lost = 0;
                foreach (var player in Resolver.Players(drained.Player, ctx))
                {
                    foreach (var land in state.Battlefield.Where(x => x.Controller == player && !x.Tapped && Characteristics.Of(state, x).Types.Contains("Land")).Select(x => x.Id).ToList())
                    {
                        if (game.State.Object(land) is not { Tapped: false } || ManaPayment.Sources(game.State, player).FirstOrDefault(x => x.Id == land && !x.Delve && !x.Convoke) is not { } source)
                            continue;
                        var options = source.Options.Distinct().ToList();
                        var color = options.Count > 1
                            ? options[Math.Clamp(game.Decide(new ChooseOne(player, $"Choose the mana {game.State.Object(land).Card.Name} makes", options.Select(x => x?.ToString() ?? "Colorless").ToImmutableList())).Index, 0, options.Count - 1)]
                            : options.FirstOrDefault();
                        game.Take(new TapForMana(land, color), player);
                    }
                    var pool = game.State.Player(player).Pool;
                    game.Emit(new PoolEmptied(player));
                    lost += pool.Colored.Values.Sum() + pool.Colorless;
                    if (!drained.ToYou)
                        continue;
                    foreach (var (color, amount) in pool.Colored.Where(x => x.Value > 0))
                        game.Emit(new ManaAdded(ctx.Controller, color, amount, ctx.Source));
                    if (pool.Colorless > 0)
                        game.Emit(new ManaAdded(ctx.Controller, null, pool.Colorless, ctx.Source));
                }
                return ctx with { LastAmount = lost };
            }

            case CantPlay { Verb: "Activate", What: ObjectSelector { Filter.With: [Related { Relation: Relation.AbilityOf, To: var holders }] } } cantActivate:
            {
                var until = cantActivate.Duration is DuringPhase ? state.Turn + 1 : UntilTurn(cantActivate.Duration, state, ctx.Controller);
                if (until is null)
                    return Skipped(game, cantActivate, "duration", ctx);
                foreach (var id in Resolver.Objects(holders, ctx))
                    game.Emit(new TemporaryEffectAdded(Hold(new TemporaryEffect(id, 0, 0, [], until == -1 ? null : until, Restrictions: ["Activate"]), effect, ctx)));
                return ctx;
            }

            case CantPlay cantPlay:
            {
                // "During that player's next turn" (Azor, the Lawbringer; Sphinx's Decree): not before that turn begins.
                var inNextTurn = cantPlay.Duration is DuringPhase { Phase: { Phase: "Turn", Next: true } };
                var until = cantPlay.Duration is DuringPhase ? state.Turn + 1 : UntilTurn(OfThatPlayer(cantPlay.Duration, ctx), state, ctx.Controller);
                if (until is null)
                    return Skipped(game, cantPlay, "duration", ctx);
                var what = BoundsRead(NameRead(cantPlay.What, ctx), ctx);
                foreach (var player in Resolver.Players(cantPlay.Player, ctx))
                {
                    // "You can cast only one more spell this turn" (Irencrag Feat): those cast before it, itself among them, don't count.
                    var most = cantPlay.MoreThan is Fixed more ? new Fixed(more.Value + state.ThisTurnEventList.OfType<SpellCast>().Count(x => x.Item.Controller == player)) : cantPlay.MoreThan;
                    game.Emit(new PlayRestricted(new PlayRestriction(player, cantPlay.Verb, what, ctx.Source, ctx.Controller, inNextTurn ? UntilEndOfNextTurnOf(player) : until == -1 ? null : until, cantPlay.OrActivate is not null and not AbilitiesOf { Sources: not null } and not AbilitiesOf { NonMana: true }, most, cantPlay.OrActivate) { InTheirTurnAfter = inNextTurn ? state.Turn : null }));
                }
                return ctx;
            }

            case GetEnergy energy:
            {
                var amount = Quantities.Evaluate(energy.Amount, ctx) ?? 1;
                foreach (var player in energy.Player is null ? [ctx.Controller] : Resolver.Players(energy.Player, ctx))
                    game.Emit(new EnergyChanged(player, amount));
                return ctx with { LastAmount = amount };
            }

            case CanAsThough asThough:
            {
                var objects = asThough.Objects is null ? (ctx.Source is { } own ? [own] : []) : Resolver.Objects(asThough.Objects, ctx);
                // ("This creature can attack this turn as though …": the "this turn" of what it can do, Stalked Researcher.)
                var until = UntilTurn(asThough.Duration ?? asThough.During, state, ctx.Controller);
                if (Characteristics.AsThough(asThough) is not { } allowance || until is null)
                    return Skipped(game, asThough, "as though", ctx);
                // "Until end of turn, this creature can be the target of spells and abilities controlled by target player as
                // though it didn't have shroud": for that player.
                ImmutableList<string> allowed = asThough.Action == Characteristics.TargetedAction
                    ? (asThough.By is null ? [ctx.Controller] : Resolver.Players(asThough.By, ctx)).Select(p => Characteristics.TargetableBy(allowance, p)).ToImmutableList()
                    : [allowance];
                if (allowed.Count == 0)
                    return ctx;
                // "Until end of turn, your opponents … can be the targets of spells and abilities you control as though they didn't have
                // hexproof": the players named, for that long (Game.TargetableDespiteHexproof).
                if (asThough is { Action: Characteristics.TargetedAction, Keyword: "Hexproof", Had: false })
                    foreach (var named in (asThough.Objects is Union union ? union.Members : [asThough.Objects]).OfType<PlayerSelector>())
                        foreach (var by in asThough.By is null ? [ctx.Controller] : Resolver.Players(asThough.By, ctx))
                            game.Emit(new LifeGainBanned(new LifeGainBan(Resolver.Players(named, ctx).ToImmutableList(), until == -1 ? null : until, Game.TargetableDespiteHexproofBy(by))));
                // "Creatures your opponents control with hexproof" (Detection Tower), "creatures you control with defender" (Wakestone Gargoyle): it
                // changes nothing about them, so those that come later in the turn are among them (611.2c).
                if (until != -1 && asThough.By is null or PlayerSelector { Kind: PlayerKind.You } && ctx.Source is { } stated)
                    foreach (var named in (asThough.Objects is Union several ? several.Members : [asThough.Objects]).OfType<ObjectSelector>())
                        if (RuleAboutAny(named, ctx) is { } general)
                        {
                            game.Emit(new TemporaryEffectAdded(Hold(new TemporaryEffect(stated, 0, 0, [], until, Abilities: [new StaticAbility(asThough with { Objects = general, Duration = null, During = null })], WhileController: ctx.Controller, Standing: true), effect, ctx)));
                            objects = objects.RemoveRange(Resolver.Objects(named, ctx));
                        }
                foreach (var id in objects)
                    game.Emit(new TemporaryEffectAdded(Hold(new TemporaryEffect(id, 0, 0, [], until == -1 ? null : until, Restrictions: allowed), effect, ctx)));
                return ctx;
            }

            case CantBeActivated cantActivate:
            {
                // "That permanent's activated abilities can't be activated this turn": the one named before, where a name was bound to it.
                var named = (cantActivate.Abilities as ObjectSelector)?.Filter?.With?.OfType<Related>().FirstOrDefault(x => x.Relation == Relation.AbilityOf)?.To as Reference;
                var holders = Characteristics.AbilityHolders(cantActivate.Abilities) switch
                {
                    _ when named?.Binding is { } boundTo && ctx.Binds.TryGetValue(boundTo, out var bound) => bound.Where(x => x.IsObject).Select(x => x.Object.Value).ToImmutableList(),
                    ObjectSelector { Quantifier: Quantifier.Attached } => ctx.Last?.Where(x => x.IsObject).Select(x => x.Object.Value).ToImmutableList() ?? [],
                    var selector => Resolver.Objects(selector, ctx),
                };
                // "Until your next turn", "this turn", "for as long as it remains tapped"; with no time said, for good.
                if (UntilTurn(cantActivate.Duration, state, ctx.Controller) is not { } bannedUntil)
                    return Skipped(game, cantActivate, $"duration {cantActivate.Duration.GetType().Name}", ctx);
                foreach (var id in holders)
                    game.Emit(new TemporaryEffectAdded(Hold(new TemporaryEffect(id, 0, 0, [], bannedUntil == -1 ? null : bannedUntil, Restrictions: [cantActivate.ExceptMana ? "ActivateNonMana" : "Activate"]), effect, ctx)));
                return ctx;
            }

            case CreateEmblem emblem:
            {
                foreach (var player in emblem.Player is null ? [ctx.Controller] : Resolver.Players(emblem.Player, ctx))
                {
                    var id = new ObjectId(game.State.NextObjectId);
                    // A permission with a rider: the emblem holds the rider beside it (Game.StaticPermitted).
                    ImmutableList<Ability> abilities = emblem.Ability is RiddenAbility ridden ? [CardDefinition.Unwrap(ridden.Ability), ridden]  // (A rule under a condition as on a permanent: "if you control a creature, damage that would reduce your life total …", Serra the Benevolent.)
                        : [.. CardDefinition.AsStatics(CardDefinition.Unwrap(emblem.Ability))];
                    // "That permanent or player": a reference the resolving spell bound, fixed now, as the emblem's ability resolves later.
                    abilities = abilities.Select(a => (Ability)MTGRulesIR.Lowering.SelfReferenceRepair.Rewrite(a, x => x is Reference { Binding: { } binding } && ctx.Binds.TryGetValue(binding, out var bound) && bound.Count > 0
                        ? new PinnedTargets(bound) : x)).ToImmutableList();
                    // Named for where it came from ("Jace, Unraveler of Secrets emblem"), its quoted text kept to be shown, and a
                    // trigger of it named on the stack by its "Whenever …" (it read empty).
                    var from = ctx.Source is { } giver ? (state.Object(giver) ?? state.LastKnownOf(giver))?.Card.Name?.Split(" // ")[0] : null;
                    EmblemText.TryGetValue(emblem, out var emblemText);
                    if (emblemText is not null)
                        foreach (var triggered in abilities.OfType<TriggeredAbility>().Where(x => x.Effect is not null))
                            if (System.Text.RegularExpressions.Regex.Match(emblemText, @"^(?:When|Whenever|At)\b[^,]*") is { Success: true } clause)
                                TriggerText.AddOrUpdate(triggered.Effect, clause.Value);
                    var card = new CardDefinition(from is null ? "Emblem" : $"{from} emblem", ManaCost.Free, [], ["Emblem"], [], null, null, null, abilities, [], [], IsToken: false);
                    // "Until end of turn, …": an emblem that ceases to exist in this turn's cleanup (Game.Cleanup).
                    var expires = emblem.Duration is ThisTurn or UntilPhase { Phase.Phase: "EndOfTurn" }
                        ? ImmutableDictionary<string, string>.Empty.Add(Game.EmblemExpiresAfterTurn, state.Turn.ToString()) : null;
                    // "Creatures you control of the chosen type": what its source chose, which the emblem keeps.
                    if (abilities.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).Any(x => x is OfChosen) && ctx.Source is { } chooser && (state.Object(chooser) ?? state.LastKnownOf(chooser))?.Choices is { } chosen)
                        expires = (expires ?? ImmutableDictionary<string, string>.Empty).SetItems(chosen);
                    if (emblemText is not null)
                        expires = (expires ?? ImmutableDictionary<string, string>.Empty).Add(EmblemTextKey, emblemText);
                    if (abilities.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).Any(x => x is Related { Relation: Relation.ExiledWith, To: Self }) && ctx.Source is { } madeIt && state.Object(madeIt) is { } madeBy)
                        expires = (expires ?? ImmutableDictionary<string, string>.Empty).Add(ExileLinks.EmblemOf, $"{madeIt.Value}:{madeBy.ZoneChangeCount}");
                    game.Emit(new ObjectCreated(new GameObject(id, card, player, player, Zone.Command, Choices: expires)));
                }
                return ctx;
            }

            // Casualty's copy of a spell that says what the copy is: not legendary, its starting loyalty x (SpellKeywords.CastKeywordTriggers).
            case CasualtyCopy casualtyCopy when ctx.Source is { } copiedSpell:
            {
                var loyalty = casualtyCopy.StartingLoyalty is { } startingLoyalty ? Quantities.Evaluate(startingLoyalty, ctx) : null;
                var made = game.CopySpell(copiedSpell, ctx.Controller, 1, true, card => card with
                {
                    Supertypes = casualtyCopy.NotLegendary ? card.Supertypes.Remove("Legendary") : card.Supertypes,
                    Loyalty = loyalty ?? card.Loyalty,
                });
                return ctx with { Last = made.Select(TargetRef.Of).ToImmutableList(), Affected = made.Select(TargetRef.Of).ToImmutableList() };
            }
            // "For that player to ignore this effect until end of turn": the source's restrictions pass them by this turn (Game.RestrictionsOn).
            case IgnoreThisEffect when ctx.Source is { } ignored && game.State.Object(ignored) is not null:
                game.Emit(new ChoiceRecorded(ignored, Game.IgnoredBy(ctx.Controller), game.State.Turn.ToString()));
                return ctx;
            case CopySpell copy:
            {
                var spells = copy.Spell is Self ? (ctx.Source is { } own ? [own] : []) : Resolver.Objects(copy.Spell, ctx);
                // "You may copy a card exiled with this artifact" (Panoptic Mirror) with several there: one of them.
                if (copy.Spell is ObjectSelector { Quantifier: Quantifier.Any, Count: null } && spells.Count > 1)
                    spells = Resolver.Choose(spells, 1, false, ctx);
                // "You may copy the spell countered this way" (Psychic Rebuttal), copied before it's gone: none where it can't be countered.
                if (copy.Spell is Reference { Text: "the spell countered this way" } && !spells.Any(x => game.Counterable(x, ctx.Source)))
                    return ctx with { Affected = [] };
                // (What the copy is of where nothing was named: the spell that set the trigger off, a spell, not a card.)
                var named = copy.Spell is not Self && spells.Count > 0;
                // ("All other abilities you control" with none there is none, not the spell.)
                if (spells.Count == 0 && copy.Spell is not ObjectSelector { Quantifier: Quantifier.All } && ctx.TriggerSubject is { IsObject: true } subject)
                    spells = [subject.Object.Value];
                var times = copy.Times is null ? 1 : Quantities.Evaluate(copy.Times, ctx) ?? 1;
                // "That player copies that spell": the caster, for a trigger on a spell cast.
                var copier = copy.Controller is null ? ctx.Controller : Resolver.Players(copy.Controller, ctx).FirstOrDefault(ctx.Controller);
                // "Each other player copies that spell. Each of those players may choose new targets for their copy": each of
                // them, in turn order from the active player, makes a copy of their own (rule 707.10: the copier controls it).
                // "Up to one target opponent may also copy that spell."
                if (copy.Optional == true && !game.Decide(new YesNo(copier, "Copy the spell?")).Yes)
                    return ctx with { Affected = [] };
                var copiers = copy.Controller is ObjectSelector { Quantifier: Quantifier.All, Filter.Kinds: [{ Value: nameof(ObjectKind.Player) }] }
                    ? Resolver.Players(copy.Controller, ctx).OrderBy(state.TurnOrderFrom(state.ActivePlayer).ToList().IndexOf).ToImmutableList()
                    : [copier];
                List<TargetRef> copies = [];
                // ("Copy it for each spell cast before it", "whenever you cast …, copy that spell": the spell that set it off is copied even if it was countered.)
                bool WasThatSpell(ObjectId id) => copy.Spell is (Reference or ObjectSelector { Quantifier: Quantifier.Those }) and not ObjectSelector { Filter.Kinds: [{ Value: nameof(ObjectKind.Card) }] } && ctx.TriggerSubject?.Object == id && game.LeftTheStackLast(id);
                foreach (var spell in spells.Where(id => state.Object(id)?.Zone == Zone.Stack || copy.Spell is Self && state.Object(id) is { Zone: Zone.Graveyard or Zone.Exile } || WasThatSpell(id)))
                    if (copy.ForEachTarget is { } each)
                    {
                        // "For each other creature you control that the spell could target": judged as the copier sees it.
                        var judged = ctx with { Controller = copier };
                        copies.AddRange(game.CopyForEachTarget(spell, copier, target => AmongTargets(each, target, judged),
                            chooseOne: each is ObjectSelector { Quantifier: Quantifier.Count, Count: Fixed { Value: 1 } }, perCopy: copy.PerCopy as PayMana));
                    }
                    else
                        foreach (var one in copiers)
                            copies.AddRange(game.CopySpell(spell, one, times, copy.NewTargets).Select(TargetRef.Of));
                // "Copy that card. You may cast the copy", "copy each card exiled with this enchantment": a card off the stack is
                // copied where it is (rule 707.12), for the cast that follows (Game.GrantPlay casts it then or it ceases to exist).
                foreach (var card in (named ? spells : []).Select(state.Object).Where(x => x is { Zone: not (Zone.Stack or Zone.Battlefield or Zone.Command) } && !WasThatSpell(x.Id)).ToList())
                    foreach (var one in copiers)
                        for (var i = 0; i < times; i++)
                            copies.Add(TargetRef.Of(game.CopyCard(card, one)));
                var abilities = Resolver.Abilities(copy.Spell, ctx);
                // "Copy that ability" after a payment between: the ability whose activation set the trigger off.
                if (abilities.Count == 0 && copies.Count == 0 && ctx.Binds.TryGetValue(Game.ActivatedAbilityBinding, out var activated))
                    abilities = activated.Where(x => x.IsAbility).Select(x => x.Ability.Value).ToImmutableList();
                foreach (var ability in abilities)
                    if (copy.ForEachTarget is { } eachOf)
                        copies.AddRange(game.CopyForEachTarget(state.Stack.FirstOrDefault(x => x.Id == ability), copier, target => AmongTargets(eachOf, target, ctx with { Controller = copier })));
                    else
                        copies.AddRange(game.CopyAbility(ability, ctx.Controller, times, copy.NewTargets).Select(TargetRef.OfAbility));
                return ctx with
                {
                    Last = copies.ToImmutableList(), Affected = copies.ToImmutableList(),
                    Bindings = new Dictionary<string, ImmutableList<TargetRef>>(ctx.Binds) { [CopiesMade] = copies.ToImmutableList() },
                };
            }

            // "You may have the value of x become 5": of the spell or the activated ability that set it off.
            case DoubleX { Becomes: { } fixedAt }:
            {
                var set = Math.Max(0, Quantities.Evaluate(fixedAt, ctx) ?? 0);
                if (ctx.Binds.TryGetValue(Game.ActivatedAbilityBinding, out var activatedWithX) && activatedWithX.FirstOrDefault(x => x.IsAbility).Ability is { } withAbilityX)
                    game.Emit(new StackXChanged(withAbilityX, set));
                else if (ctx.TriggerSubject is { IsObject: true, Object: { } spellSet } && state.Stack.FirstOrDefault(x => x.Spell == spellSet) is { } settingX)
                {
                    game.Emit(new StackXChanged(settingX.Id, set));
                    game.Emit(new ChoiceRecorded(spellSet, GameObject.PaidX, set.ToString()));
                }
                return ctx;
            }

            // "Whenever you cast a permanent spell with a mana cost that contains {x}, double the value of x."
            case DoubleX doubled:
                foreach (var spell in Resolver.Objects(doubled.Spell, ctx) is { Count: > 0 } named ? named : ctx.TriggerSubject is { IsObject: true } about ? [about.Object.Value] : [])
                    if (state.Stack.FirstOrDefault(x => x.Spell == spell) is { } withX)
                    {
                        game.Emit(new StackXChanged(withX.Id, withX.X * 2));
                        game.Emit(new ChoiceRecorded(spell, GameObject.PaidX, (withX.X * 2).ToString()));
                    }
                return ctx;

            // "Those creatures are now attacking that player".
            case ReselectAttack { To: { } redirectedTo } redirect:
                if (Resolver.Players(redirectedTo, ctx) is [var nowAttacked, ..])
                    foreach (var attacker in Resolver.Objects(redirect.Objects, ctx))
                        if (state.Object(attacker) is { Zone: Zone.Battlefield, Attacking: true } turning && turning.Controller != nowAttacked)
                            game.Emit(new AttackReselected(attacker, TargetRef.Of(nowAttacked)));
                return ctx;

            // "If you gain control of a creature this way, tap it, and it's attacking that player".
            case JoinsAttack joins:
                foreach (var joining in Resolver.Objects(joins.Objects, ctx))
                    game.JoinAttack(joining, joins.WhereAttacked == true ? ctx.Controller : null);
                return ctx;

            case ReselectAttack reselect:
                foreach (var attacker in Resolver.Objects(reselect.Objects, ctx))
                    game.ReselectAttack(attacker, ctx.Controller);
                return ctx;

            case ChangeTargets change:
            {
                // "Change the target of target spell with a single target", "… that targets only this creature", "change the
                // target to enchanted creature if able", "the new target must be a player": the one target, to another legal
                // one (rule 115.7a), and one of what the effect names where it names something ("a player": any player).
                var another = change.To is not (null or Self) || change.Spell is ObjectSelector { Filter.With: { } aimed } && aimed.Any(p => p is Targeting { Count: "OnlyASingle" or "OneTarget" or "Only" })
                    // "The copy targets Ivy": with each target it has.
                    || change is { To: Self, Spell: ObjectSelector { Filter.Kinds: [{ Value: "TheCopy" }] } };
                var named = change.To is null or Self ? null : Resolver.Targets(change.To, ctx).ToHashSet();
                Func<TargetRef, bool> among = named is null ? null : named.Contains;
                var spells = Resolver.Objects(change.Spell, ctx);
                foreach (var spell in spells)
                    game.ChangeTargets(spell, ctx.Controller, ctx.Source, change.To, another, among);
                foreach (var ability in Resolver.Abilities(change.Spell, ctx))
                    game.ChangeTargetsOf(ability, ctx.Controller, ctx.Source, change.To, another, among);
                return ctx;
            }

            case BecomeCopy copy:
            {
                var until = UntilTurn(copy.Duration, state, ctx.Controller);
                if (until is null)
                    return Skipped(game, copy, "copy duration", ctx);
                var copiers = copy.Objects is null or Self ? (ctx.Source is { } own ? [own] : []) : Resolver.Objects(copy.Objects, ctx);
                // "Until this aura leaves the battlefield", "for as long as this equipment remains attached to it": the copy
                // lasts while its source stays where it is and the condition holds (Game.EndLapsedCopies); one whose source
                // has already left does nothing.
                CopyLayer lasts = null;
                // "Until this creature is turned face down": until it is (Game.CopyHolds).
                if (copy.Duration is UntilEvent { Event: ObjectEvent { Subject: Self, Events: ["IsTurnedFaceDown"] } })
                    lasts = new CopyLayer(null, UntilFaceDown: true);
                // "Until the next end step" (Niko, Light of Hope): till it begins, not till the turn is over; said in an end step, the next turn's.
                else if (copy.Duration is UntilPhase { Phase: { Phase: "EndStep", Next: true, Whose: null } })
                {
                    if (state.Step >= Step.End)
                        until = state.Turn + 1;
                    else
                        lasts = new CopyLayer(null, While: new ItsPhase(new PhaseRef("EndStep"), Negated: true), Source: ctx.Source, SourceController: ctx.Controller);
                }
                else if (copy.Duration is While or UntilThisLeaves or UntilEvent { Event: ObjectEvent { Subject: Self, Events: ["LeavesTheBattlefield" or "LeaveTheBattlefield"] } })
                {
                    var holder = ctx.Source is { } held ? state.Object(held) : null;
                    if (copy.Duration is not While && holder is not { Zone: Zone.Battlefield })
                        return ctx;
                    // "For as long as that creature remains tapped" (Zygon Infiltrator): the one named now, whose binding is gone when it's asked again.
                    var whilst = (copy.Duration as While)?.Condition is { } standing ? (Condition)MTGRulesIR.Lowering.SelfReferenceRepair.Rewrite(standing, node =>
                        node is Reference { Binding: { } bound } && ctx.Binds.GetValueOrDefault(bound) is { Count: > 0 } meant && meant.All(x => x.IsObject)
                            ? new PinnedObjects([.. meant.Select(x => x.Object.Value)], [.. meant.Select(x => state.Object(x.Object.Value)?.ZoneChangeCount ?? -1)]) : node) : null;
                    lasts = new CopyLayer(null, While: whilst, Source: holder?.Id, SourceController: ctx.Controller,
                        SourceZoneChanges: holder is { Zone: Zone.Battlefield } ? holder.ZoneChangeCount : -1);
                }
                // "Any creature on the battlefield" is chosen now; a target or reference is what it names.
                var originals = copy.Of switch
                {
                    ObjectSelector { Quantifier: Quantifier.Any } any => Resolver.Objects(any with { Quantifier = Quantifier.All }, ctx).Where(id => !copiers.Contains(id))
                        .Except(copy.Verb == "EntersAs" && ctx.Source is { } entrant ? game.EnteredWith(entrant) : []).ToImmutableList(),
                    var named => Resolver.Objects(named, ctx),
                };
                // "Reveals cards … until they reveal a creature card. This creature becomes a copy of that card" (Nascent Metamorph): the one it
                // stopped at, not any that were revealed on the way; with none found, of nothing.
                if (copy.Of is ObjectSelector { Quantifier: Quantifier.Those } && ctx.Bindings?.GetValueOrDefault(RevealedThisWay) is { } shownOnTheWay && originals.All(x => shownOnTheWay.Contains(TargetRef.Of(x))))
                    originals = originals.Where(x => ctx.Last?.Contains(TargetRef.Of(x)) == true).ToImmutableList();
                if (originals.Count == 0)
                    return ctx;
                var options = originals.Select(TargetRef.Of).ToImmutableList();
                var picked = options.Count == 1 ? options[0] : game.Decide(new ChooseTargets(ctx.Controller, "Choose what to copy", options, 1, 1)).FirstOffered(options, options[0]);
                if (state.Object(picked.Object.Value) is not { } original)
                    return ctx;
                // "Except it has this ability": the ability being resolved, read before the copy replaces the card's abilities.
                var thisAbility = ResolvingAbility(game);
                var exceptions = (copy.Exceptions ?? []).Select(x => x is GrantAbility { Ability: SameAbility } same && thisAbility is not null ? same with { Ability = thisAbility } : x).ToList();
                // "Except it enters with a shield counter on it if you control that creature": "that creature" is what was copied.
                if (copy.Of is ObjectSelector { Binding: { } copiedBinding })
                    ctx = ctx with { Bindings = new Dictionary<string, ImmutableList<TargetRef>>(ctx.Binds) { [copiedBinding] = [picked] } };
                // "Each other creature you control becomes a copy of it": not the one copied.
                if (copy.Objects is ObjectSelector { Quantifier: Quantifier.Each or Quantifier.All, Other: true })
                    copiers = copiers.Remove(original.Id);
                foreach (var id in copiers)
                {
                    if (state.Object(id) is not { } copier)
                        continue;
                    // What the copy differs in is part of the copy (707.9b): "except its name is {this}", "it isn't legendary".
                    var (copied, rest) = Game.WithExceptions(Game.CopiableCard(original), copier, exceptions);
                    if (lasts is not null && !game.CopyHolds(lasts, id))
                        continue;
                    game.Emit(new BecameCopy(id, copied, until == -1 ? null : until, lasts));
                    // A planeswalker entering as a copy enters with the copied loyalty (it entered as what it was, with none).
                    if (copy.Verb == "EntersAs" && copied.IsPlaneswalker && copied.Loyalty is { } startingLoyalty && game.State.Object(id)?.CountersOf("loyalty") == 0)
                        game.Emit(new CountersChanged(id, "loyalty", startingLoyalty));
                    // Likewise the copied card's own entry replacements: "enters tapped", "with three +1/+1 counters", "as this
                    // creature enters, choose a color" (614.1c).
                    if (copy.Verb == "EntersAs")
                    {
                        // A copy of an aura enters attached to something its controller chooses (303.4f, Copy Enchantment).
                        if (copied.IsAura && game.State.Object(id) is { Zone: Zone.Battlefield, AttachedTo: null } aura
                            && game.ChooseEnteringHost(aura with { Card = copied }, aura.Controller) is var (host, cursed) && (host is not null || cursed is not null))
                            game.Emit(new Attached(id, host, cursed));
                        game.SagaEnters(id);
                        game.EnteredAsCopy(id);
                    }
                    // "It" in what the copy differs in is the copy, not what the trigger is about.
                    // "It enters with additional counters on it equal to the same number and kinds of counters the copied permanent has on it."
                    foreach (var (kind, number) in rest.Any(x => x is PutCounters { Counters.Kind: Triggers.ThatKind }) ? original.CounterMap.Where(x => x.Value > 0 && !Game.IsMarkerCounter(x.Key)).ToList() : [])
                        Execute(new PutCounters(new Self(), new CounterSpec(kind, new Fixed(number))), ctx with { Source = id, Last = [TargetRef.Of(id)] });
                    foreach (var exception in rest.Where(x => x is not PutCounters { Counters.Kind: Triggers.ThatKind }))
                        Execute(exception, ctx with { Source = id, Last = [TargetRef.Of(id)], TriggerSubject = ctx.TriggerSubject is null ? null : TargetRef.Of(id) });
                }
                return ctx;
            }

            case GainClassLevel gain:
                if (ctx.Source is { } classCard && state.Object(classCard) is { } leveled && leveled.CountersOf("class-level") < gain.Level - 1)
                    game.Emit(new CountersChanged(classCard, "class-level", gain.Level - 1 - leveled.CountersOf("class-level")));
                return ctx;

            case Transform transform:
            {
                var objects = transform.Objects is null ? (ctx.Source is { } s ? [s] : []) : Resolver.ForEffect(transform.Objects, ctx);
                foreach (var id in objects)
                    if (id != ctx.Source || !game.TransformedSinceResolvingBegan(id))
                        game.Transform(id);
                return ctx with { Last = objects.Select(TargetRef.Of).ToImmutableList() };
            }

            case SetDayNight dayNight:
            {
                game.SetDayNight(dayNight.State);
                return ctx;
            }

            case TurnFace turn:
            {
                // "You may turn a face-down creature you control face up" (Ugin's Mastery, Bustle): one of them, and not all.
                var turning = Resolver.ForEffect(turn.Objects, ctx);
                foreach (var id in turning)
                    if (turn.Direction is "Up" or "FaceUp" && game.State.Object(id) is { Zone: Zone.Exile })
                        game.Emit(new TurnedFace(id, FaceDown: false));
                    else if (turn.Direction is "Up" or "FaceUp")
                        game.TurnUp(id, pay: false);
                    // (A double-faced permanent can't be turned face down: rulings on Cyber Conversion, Illithid Harvester.)
                    else if (game.State.Object(id) is not { Card: { Back: not null, Layout: CardLayout.Transform or CardLayout.Modal } })
                        game.Emit(new TurnedFace(id, FaceDown: true));
                // "Turn the exiled card face up. If it's a creature card, …" (The Creation of Avacyn).
                var faced = turning.Select(TargetRef.Of).ToImmutableList();
                return ctx with { Last = faced, Affected = faced };
            }

            // "You and target opponent each flip a coin. {this} deals 1 damage to each player whose coin comes up tails": each
            // player flips their own coin, one no one wins or loses; "each player whose coin comes up tails" is those after,
            // and "until both players' coins come up heads" holds when none did (WonLastFlip).
            case FlipCoin { Count: null, UntilLost: false, Player: { } several } when Resolver.Players(several, ctx) is { Count: > 1 } flippers:
            {
                List<TargetRef> tails = [];
                foreach (var player in flippers)
                {
                    var autoWin = WinsFirstFlips(game, state, player);
                    var heads = autoWin || Coin(game, player, "your coin");
                    game.Emit(new ChoiceMade(player, "flip", autoWin ? "won" : heads ? "heads" : "tails"));
                    game.TakesAChance(player, "coins");
                    if (!heads)
                        tails.Add(TargetRef.Of(player));
                }
                game.WonLastFlip = tails.Count == 0;
                game.FlipsWon = flippers.Count - tails.Count;
                game.FlipsLost = tails.Count;
                return ctx with { Last = tails.ToImmutableList(), Affected = tails.ToImmutableList(), LastAmount = tails.Count };
            }

            // Sorrow's Path, General Jarkeld: two blockers, or two blocked attackers, trade their blocks.
            case SwapBlocks swap:
            {
                var pair = Resolver.Objects(swap.Objects, ctx).Select(game.State.Object).Where(x => x is { Zone: Zone.Battlefield }).ToList();
                if (pair.Count == 2)
                    game.SwapBlocks(pair[0], pair[1], swap.Attackers);
                return ctx;
            }

            // Game of Chaos: flips for doubling life stakes, the winner of each deciding whether to flip again.
            case FlipCoinForStakes stakes:
            {
                if (Resolver.Players(stakes.Opponent, ctx).Where(p => p != ctx.Controller).ToList() is not [var opponent, ..])
                    return ctx;
                var stake = Math.Max(1, stakes.Stake);
                for (var round = 0; round < 30 && !game.State.Over; round++)
                {
                    var won = WinsFirstFlips(game, game.State, ctx.Controller) || Coin(game, ctx.Controller, "for the stakes");
                    game.Emit(new ChoiceMade(ctx.Controller, "flip", won ? "won" : "lost"));
                    game.TakesAChance(ctx.Controller, "coins");
                    var (winner, loser) = won ? (ctx.Controller, opponent) : (opponent, ctx.Controller);
                    game.ChangeLife(winner, stake, "gain", ctx.Source);
                    game.ChangeLife(loser, -stake, "lose", ctx.Source);
                    if (game.State.Over || !game.Decide(new YesNo(winner, $"Flip again for {stake * 2} life?")).Yes)
                        break;
                    stake *= 2;
                }
                return ctx;
            }

            // "That player guesses whether the card's mana value is greater than 4": asked blind, then the statement is checked.
            // "Until end of turn, you may tap lands you don't control for mana" (ManaPayment.Sources).
            // "Note a creature type that hasn't been noted for this saga": one not among those noted, if any is left.
            case NoteCreatureType note when ctx.Source is { } notebook && state.Object(notebook) is { Zone: Zone.Battlefield } notes:
            {
                var noted = (notes.Chosen(Game.NotedTypes) ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries);
                var types = Choices.Options("CreatureType", ctx.Controller, ctx, null);
                if (note.Of is not null)
                {
                    if (Resolver.Objects(note.Of, ctx).Select(id => state.Object(id) ?? state.LastKnownOf(id)).FirstOrDefault(x => x is not null) is not { } typed)
                        return ctx;
                    var traits = Characteristics.Of(state, typed);
                    if (!traits.HasKeyword("Changeling"))
                        types = traits.Subtypes.Where(t => !Characteristics.IsLandType(t) && !TypeChange.OtherSubtypes.Contains(t)).Order(StringComparer.Ordinal).ToImmutableList();
                }
                types = types.Where(t => !noted.Contains(t)).ToImmutableList();
                if (types.Count == 0)
                    return ctx;
                var type = types.Count == 1 ? types[0] : types[Math.Clamp(game.Decide(new ChooseOne(ctx.Controller, "Note a creature type", types)).Index, 0, types.Count - 1)];
                game.Emit(new ChoiceMade(ctx.Controller, "CreatureType", type));
                game.Emit(new ChoiceRecorded(notebook, Game.NotedTypes, string.Join(",", noted.Append(type))));
                game.Emit(new ChoiceRecorded(notebook, "CreatureType", type));
                return ctx;
            }
            case NoteCreatureType:
                return ctx;

            // "Exchange the text boxes of those creatures": the abilities of each, for good or while the source stays (layer 1, as a copy's are).
            case ExchangeTextBoxes texts:
            {
                var first = texts.First is ObjectSelector { Quantifier: Quantifier.Any } ? Resolver.ForEffect(texts.First, ctx) : Resolver.Objects(texts.First, ctx);
                var pair = (texts.Second is null ? first : first.AddRange(texts.Second is ObjectSelector { Quantifier: Quantifier.Any } ? Resolver.ForEffect(texts.Second, ctx) : Resolver.Objects(texts.Second, ctx)))
                    .Distinct().Select(state.Object).Where(x => x is not null).ToList();
                if (pair is not [var one, var other])
                    return ctx;
                CopyLayer standing = null;
                if (texts.Duration is UntilThisLeaves)
                {
                    if (ctx.Source is not { } keeper || state.Object(keeper) is not { Zone: Zone.Battlefield } kept)
                        return ctx;
                    standing = new CopyLayer(null, Source: keeper, SourceController: ctx.Controller, SourceZoneChanges: kept.ZoneChangeCount);
                }
                static CardDefinition WithTextOf(CardDefinition card, CardDefinition text) => card with { Abilities = text.Abilities, Keywords = text.Keywords };
                game.Emit(new BecameCopy(one.Id, WithTextOf(one.Card, other.Card), null, standing));
                game.Emit(new BecameCopy(other.Id, WithTextOf(other.Card, one.Card), null, standing));
                return ctx;
            }

            // Garth One-Eye: each name once for as long as he's the same object; the card as the host knows it.
            case CastCopyOfNamedCard named when ctx.Source is { } eye:
            {
                var told = (state.Object(eye)?.Chosen("NamesChosen") ?? "").Split('|');
                var names = named.Names.Where(x => !told.Contains(x)).ToImmutableList();
                if (names.Count == 0)
                    return ctx;
                var name = names[Math.Clamp(game.Decide(new ChooseOne(ctx.Controller, "Choose a card name", names)).Index, 0, names.Count - 1)];
                game.Emit(new ChoiceMade(ctx.Controller, "CardName", name));
                game.Emit(new ChoiceRecorded(eye, "NamesChosen", string.Join("|", told.Append(name).Where(x => x.Length > 0))));
                if (game.CardNamed?.Invoke(name) is not { } printed)
                    return Skipped(game, named, "a card the host doesn't know", ctx);
                game.GrantPlay(new PlayCard(new PlayerSelector(PlayerKind.You), new Self()), [game.CopyOfNamed(printed, ctx.Controller)], ctx.Controller, ctx);
                return ctx;
            }

            case BlockedOnlyInSector:
                game.Emit(new PlayRestricted(new PlayRestriction(ctx.Controller, Game.SectorBlocks, null, ctx.Source, ctx.Controller, state.Turn)));
                return ctx;

            case TapsOthersLands pirate:
                foreach (var tapper in Resolver.Players(pirate.Player, ctx))
                    game.Emit(new PlayRestricted(new PlayRestriction(tapper, Game.TapsOthersLandsRule, null, ctx.Source, ctx.Controller, state.Turn)));
                return ctx;

            case GuessWhether guess:
            {
                var guesser = Resolver.Players(guess.Player, ctx).FirstOrDefault(ctx.Controller);
                var said = game.Decide(new YesNo(guesser, GuessPrompt.For(guess.Statement, ctx)) { Source = ctx.Source }).Yes;
                var truth = Conditions.Evaluate(guess.Statement, ctx) ?? false;
                game.Emit(new ChoiceMade(guesser, "guess", said ? "yes" : "no"));
                game.GuessedRight = said == truth;
                game.NoteGuessOrPile(guesser);
                return ctx;
            }

            case FlipCoin flip:
            {
                var flipper = flip.Player is null ? ctx.Controller : Resolver.Players(flip.Player, ctx).FirstOrDefault(ctx.Controller);
                // "Flip a coin until you lose a flip or choose to stop flipping" (a count of as many as the flipper chooses): before
                // each flip after the first the flipper says whether to go on, knowing only the flips made so far.
                var asChosen = flip.Count is Special { Kind: "AsManyTimesAsChosen" };
                // "Flip five coins": each coin a flip of its own, "the coins that came up heads" the flips won. "Flip a coin that
                // many times or until you lose a flip, whichever comes first": that many, stopping at the first lost.
                var flips = flip.Count is null || asChosen ? (flip.UntilLost ? 64 : 1) : Math.Clamp(Quantities.Evaluate(flip.Count, ctx) ?? 0, 0, 64);
                // "The first time you flip one or more coins each turn, those coins come up heads and you win those flips."
                var autoWin = WinsFirstFlips(game, state, flipper);
                // "Flip a coin until you lose a flip": "for each flip you won" is the amount the next step reads.
                var (wins, losses, chanced) = (0, 0, false);
                for (var n = 0; n < flips; n++)
                {
                    if (asChosen && n > 0 && !game.Decide(new YesNo(flipper, $"You have won {wins} flip{(wins == 1 ? "" : "s")}. Flip again?")).Yes)
                        break;
                    var won = autoWin || Coin(game, flipper);
                    game.WonLastFlip = won;
                    game.LastOptionalTaken = won;
                    // (Of a coin called heads or tails nobody wins or loses the flip, 705.2, but for one whose flip Edgar has them win.)
                    game.Emit(new ChoiceMade(flipper, "flip", !autoWin && CalledByItsFaces.TryGetValue(flip, out _) ? won ? "heads" : "tails" : won ? "won" : "lost"));
                    // (Five coins are flipped together; "until you lose a flip", one after another.)
                    if (flip.UntilLost || !chanced)
                        game.TakesAChance(flipper, "coins");
                    chanced = true;
                    wins += won ? 1 : 0;
                    losses += won ? 0 : 1;
                    if (flip.UntilLost && !won)
                        break;
                }
                game.FlipsWon = wins;
                game.FlipsLost = losses;
                return flip.UntilLost || flip.Count is not null ? ctx with { LastAmount = wins } : ctx;
            }

            case RollDice roll:
            {
                var count = Quantities.Evaluate(roll.Count, ctx) ?? 1;
                // "Roll a d20 for each player being attacked" with none attacked (Iron Mastiff): no die, and no result.
                if (count == 0)
                {
                    game.LastDieRoll = 0;
                    game.LastDice = [];
                    return ctx with { LastAmount = 0 };
                }
                // "If you would roll one or more dice, instead roll that many dice plus one and ignore the lowest roll."
                var ignored = game.DiceIgnored(ctx.Controller);
                var rolls = Enumerable.Range(0, count + ignored).Select(_ => game.Rng.Next(1, Math.Max(2, roll.Faces) + 1)).OrderByDescending(x => x).ToList();
                // "Roll two d20 and ignore the lower roll": the effect's own.
                var counting = Math.Max(1, count - roll.IgnoreLowest);
                var total = rolls.Take(counting).Sum();
                game.LastDice = [.. rolls.Take(counting)];
                // "Roll two d8 and choose one result. Draw cards equal to that result. Then … the other result": the roller keeps
                // one of the dice as the result; the rest is "the other result".
                if (roll.ChooseOne && count > 1)
                {
                    var kept = rolls.Take(count).ToList();
                    var pick = Math.Clamp(game.Decide(new ChooseOne(ctx.Controller, "Choose one result", kept.Select(x => x.ToString()).ToImmutableList())).Index, 0, kept.Count - 1);
                    total = kept[pick];
                    game.OtherDieRoll = kept.Where((_, i) => i != pick).Sum();
                }
                // "Roll a d20 and subtract the number of cards in your hand": the result is the roll modified.
                if (roll.Modifier is { } modifier)
                    total += Quantities.Evaluate(modifier, ctx) ?? 0;
                game.LastDieRoll = total;
                game.Emit(new ChoiceMade(ctx.Controller, $"d{roll.Faces}", total.ToString()));
                game.TakesAChance(ctx.Controller, "dice");
                // "Whenever you roll a die's highest natural result": each die that shows it, whatever the result came to.
                foreach (var natural in rolls.Take(counting).Where(x => x == roll.Faces))
                    game.Emit(new ChoiceMade(ctx.Controller, HighestNaturalResult, natural.ToString()));
                return ctx with { LastAmount = total };
            }

            // "You may cast that card this turn, and you may spend mana as though it were mana of any type to cast that spell."
            case SpendManaAsThough { Spent: null or "AnyType" or "Colorless", For.Count: > 0 } asThough:
            {
                var player = asThough.Player is null ? ctx.Controller : Resolver.Players(asThough.Player, ctx).FirstOrDefault(ctx.Controller);
                // "Mana of any type can be spent to cast spells this way": the cards it names where it names them ("the cards exiled with
                // this"), else what the step before acted on.
                // (Or the card a step bound: "exile one of them face down … you may cast that card", Thief of Sanity.)
                var named = asThough.For[0].What is ObjectSelector { Quantifier: not Quantifier.Those } spells ? Resolver.Objects(spells, ctx).Select(TargetRef.Of).ToImmutableList()
                    : asThough.For[0].What is Reference { Binding: not null } bound ? Resolver.Objects(bound, ctx).Select(TargetRef.Of).ToImmutableList()
                    : null;
                game.AllowAnyMana((named ?? ctx.Affected ?? ctx.Last ?? []).Where(x => x.IsObject).Select(x => x.Object.Value), player, asThough.Spent == "Colorless");
                return ctx;
            }

            // "You may cast Zombie spells from your graveyard this turn" (Liliana, Untouched by Death): also those put there later in the
            // turn, so a rule held for the turn and not a permission for the cards there now (Game.StaticPermitted).
            case PlayCard { From: "Graveyard", Free: false, Duration: ThisTurn, Card: ObjectSelector { Quantifier: Quantifier.All, Filter: { Kinds: [{ Value: nameof(ObjectKind.Spell) }] } } spells, ByPaying: null, Extra: null, If: null } fromGraveyard
                when ctx.Source is { } permitting:
                game.Emit(new TemporaryEffectAdded(new TemporaryEffect(permitting, 0, 0, [], state.Turn, WhileController: ctx.Controller, Standing: true, Abilities:
                    [new StaticAbility(new MayPlayFrom(new PlayerSelector(PlayerKind.You), [new Playable("Cast", spells)], new ZoneRef(nameof(Zone.Graveyard), new PlayerSelector(PlayerKind.You))))])));
                return ctx;

            case PlayCard play:
                return Play(play, null, ctx);

            // "You may cast target instant card from your graveyard without paying its mana cost. If that spell would be put
            // into your graveyard, exile it instead": the play, with what becomes of the spell cast under it (ReplacementRiders).
            case RiddenPlay ridden:
                return Play(ridden.Play, ridden.Rider, ctx);

            // "Exile the top x cards of their library face down. You may look at and play those cards …": a permission for the cards named, granted like a play of them.
            // "Until end of turn, you may play lands and cast spells from the top of your library": what a permanent with
            // the words would allow, held on the source for the turn (Game.StaticPermitted).
            // "Until end of turn, you may cast instant and sorcery spells from the top of your graveyard. If a spell cast this way would be
            // put into a graveyard, exile it instead": the same, the source holding the rider beside the permission (Game.HeldRider).
            case RiddenPlayFrom { Play: MayPlayFrom { From: { Zone: nameof(Zone.Graveyard), Position: "Top" }, Duration: UntilPhase { Phase.Phase: "EndOfTurn" } or ThisTurn } graveTop } riddenTop
                when ctx.Source is { } topHolder && state.Object(topHolder) is { Zone: Zone.Battlefield } && Game.PlayFromHandled(graveTop with { Duration = null }):
            {
                var held = new StaticAbility(graveTop with { Duration = null });
                game.Emit(new TemporaryEffectAdded(new TemporaryEffect(topHolder, 0, 0, [], state.Turn, Abilities: [held, new RiddenAbility(held, riddenTop.Rider)])));
                return ctx;
            }

            case MayPlayFrom { From: { Zone: nameof(Zone.Library) or nameof(Zone.Graveyard), Position: "Top" }, Duration: UntilPhase { Phase.Phase: "EndOfTurn" } or ThisTurn } fromTop
                when ctx.Source is { } holding && state.Object(holding) is { Zone: Zone.Battlefield } && Game.PlayFromHandled(fromTop with { Duration = null }):
                game.Emit(new TemporaryEffectAdded(new TemporaryEffect(holding, 0, 0, [], state.Turn, Abilities: [new StaticAbility(fromTop with { Duration = null })])));
                return ctx;

            // "You may play a card you own from outside the game this turn" (Wish): one of those there are.
            case MayPlayFrom { From.Zone: "OutsideTheGame", Free: false, Plays: [{ What: ObjectSelector { Count: Fixed { Value: 1 } } }] } outside:
                game.GrantPlay(new PlayCard(outside.Player, new Self(), outside.From.Zone, false, null, outside.Duration), state.OutsideOf(ctx.Controller).Select(x => x.Id).ToImmutableList(), ctx.Controller, ctx, oneOf: true);
                return ctx;
            case MayPlayFrom { From.Zone: "OutsideTheGame" }:
                return ctx;

            case MayPlayFrom { AsThoughYours: true }:
                if (ctx.Source is { } trance)
                    game.PlayFromTheirGraveyardsAsYours(trance, ctx.Controller);
                return ctx;

            // "Until end of turn, you may play lands and cast spells from your graveyard" (Yawgmoth's Will): also what comes there, or counts as there
            // (Game.TheirGraveyards), later in the turn, so a rule held for it.
            case MayPlayFrom { Among: null, Free: false, Using: null, OnePerPermanentType: null, Player: PlayerSelector { Kind: PlayerKind.You }, From: { Zone: nameof(Zone.Graveyard), Position: null, Owner: PlayerSelector { Kind: PlayerKind.You } },
                Duration: ThisTurn or UntilPhase { Phase: { Phase: "EndOfTurn", Next: false } } } buried when ctx.Source is { } opening && buried.Plays.All(x => x.What is ObjectSelector { Quantifier: Quantifier.All }):
                game.Emit(new TemporaryEffectAdded(new TemporaryEffect(opening, 0, 0, [], state.Turn, Abilities: [new StaticAbility(buried with { Duration = null })], WhileController: ctx.Controller, Standing: true)));
                return ctx;

            // "Until end of turn, you may cast creature spells from your graveyard by foraging in addition to paying their other costs. If you cast
            // a spell this way, that creature enters with a finality counter on it" (Osteomancer Adept): likewise, whatever becomes of the
            // creature, and with what the permission has the spell do.
            case RiddenPlayFrom { Play: { Among: null, Free: false, OnePerPermanentType: null, Player: PlayerSelector { Kind: PlayerKind.You }, From: { Zone: nameof(Zone.Graveyard), Position: null, Owner: PlayerSelector { Kind: PlayerKind.You } },
                Duration: ThisTurn or UntilPhase { Phase: { Phase: "EndOfTurn", Next: false } } } riding } ridingHeld when ctx.Source is { } rider && Game.PlayFromHandled(riding with { Duration = null }) && riding.Plays.All(x => x.What is ObjectSelector { Quantifier: Quantifier.All }):
            {
                var held = new StaticAbility(riding with { Duration = null });
                game.Emit(new TemporaryEffectAdded(new TemporaryEffect(rider, 0, 0, [], state.Turn, Abilities: [held, new RiddenAbility(held, ridingHeld.Rider)], WhileController: ctx.Controller, Standing: true)));
                return ctx;
            }

            // "You may play lands and cast spells from that player's hand this turn" (Sen Triplets): also what they draw later in the turn.
            case MayPlayFrom { From: { Zone: nameof(Zone.Hand), Owner: { } theirs }, Player: PlayerSelector { Kind: PlayerKind.You }, Duration: ThisTurn, Free: false, Using: null } when theirs is not PlayerSelector { Kind: PlayerKind.You }:
                if (Resolver.Players(theirs, ctx) is { Count: > 0 } playedFrom)
                    game.Emit(new LifeGainBanned(new LifeGainBan(playedFrom, state.Turn, Game.KeepingTheirHandFrom(ctx.Controller))));
                return ctx;

            case MayPlayFrom from when PlaysFromHandled(from):
                return PlayFrom(from, null, ctx);

            // "Until end of turn, you may cast instant and sorcery spells from any graveyard. If a spell cast this way would be put into
            // a graveyard, exile it instead": the permission with what becomes of the spells cast under it.
            case RiddenPlayFrom { Play: var riddenFrom } ridingFrom when PlaysFromHandled(riddenFrom):
                return PlayFrom(riddenFrom, ridingFrom.Rider, ctx);

            case CantBeRegenerated cantRegenerate:
            {
                var objects = cantRegenerate.Objects is null ? (ctx.Affected ?? ctx.Last ?? []).Where(x => x.IsObject).Select(x => x.Object.Value).ToImmutableList() : Resolver.Objects(cantRegenerate.Objects, ctx);
                foreach (var id in objects)
                    game.Emit(new TemporaryEffectAdded(Hold(new TemporaryEffect(id, 0, 0, [], state.Turn, Restrictions: ["BeRegenerated"]), effect, ctx)));
                return ctx;
            }

            case CantBeTargeted cantBe:
            {
                var by = cantBe.By ?? [];
                // (And "this spell can't be copied", read where spells are copied: Game.CopySpell.)
                if ((by.Contains("Countered") || by.Contains("Copied")) && cantBe.Objects is Self)
                    return ctx;
                // "… of blue spells your opponents control this turn": the restriction spells out whose and which (Resolver.Barred).
                // "Spells you control can't be countered by blue spells this turn": the countering spells spelled out the same way.
                var restriction = by.Contains("Countered") && cantBe.ByQualifiers is { Count: > 0 } counteredBy
                        ? $"{Game.CounteredBy}|{(cantBe.Controller is null ? "" : "Opponents")}|Spells|{string.Join(',', counteredBy.Select(q => (q.Negated ? "!" : "") + q.Quality))}"
                    : by.Contains("Countered") ? "BeCountered"
                    : cantBe.ByQualifiers is { Count: > 0 } which
                        ? $"BeTargetedBy|{(cantBe.Controller is null ? "" : "Opponents")}|{string.Join(',', by)}|{string.Join(',', which.Select(q => (q.Negated ? "!" : "") + q.Quality))}"
                        : Characteristics.TargetingBar(cantBe);
                var until = UntilTurn(cantBe.Duration, state, ctx.Controller);
                if (until is null || restriction is null)
                    return Skipped(game, cantBe, "duration", ctx);
                List<Selector> about = cantBe.Objects is Union { Members: var parts } ? [.. parts] : [cantBe.Objects];
                if (until != -1 && !by.Contains("Countered") && ctx.Source is { } ruling)
                    foreach (var named in about.OfType<ObjectSelector>().ToList())
                    {
                        if (RuleAboutAny(named, ctx) is not { } general)
                            continue;
                        game.Emit(new TemporaryEffectAdded(Hold(new TemporaryEffect(ruling, 0, 0, [], until, Abilities: [new StaticAbility(cantBe with { Objects = general, Duration = null })], WhileController: ctx.Controller, Standing: true), effect, ctx)));
                        about.Remove(named);
                    }
                foreach (var id in about.SelectMany(x => Resolver.Objects(x, ctx)).Distinct())
                    game.Emit(new TemporaryEffectAdded(Hold(new TemporaryEffect(id, 0, 0, [], until == -1 ? null : until, Restrictions:
                        [restriction == Characteristics.TargetingBar(cantBe) && state.Object(id) is { } barred ? Characteristics.TargetingBar(cantBe, ctx.Controller, barred) : restriction]), effect, ctx)));
                // "Players and permanents can't be the targets of spells or activated abilities" (Peace Talks): shroud on those players.
                if (restriction != "BeCountered")
                {
                    var playerSelectors = cantBe.Objects is Union union ? union.Members.OfType<PlayerSelector>() : cantBe.Objects is PlayerSelector one ? [one] : [];
                    var players = playerSelectors.SelectMany(p => Resolver.Players(p, ctx)).Distinct().ToImmutableList();
                    if (players.Count > 0)
                        game.Emit(new LifeGainBanned(new LifeGainBan(players, until == -1 ? null : until, Game.PlayerKeyword + (restriction == Characteristics.TargetedBySpellsOrActivated ? restriction : "Shroud"))));
                }
                // "Spells you control can't be countered this turn": the spells cast later this turn too, a rule held for the
                // player (Game.CantBeCountered), not only for the spells on the stack now.
                if (restriction == "BeCountered" && Game.UncounterableRule(cantBe.Objects) is { } held)
                    game.Emit(new LifeGainBanned(new LifeGainBan([ctx.Controller], until == -1 ? null : until, held)));
                else if (restriction.StartsWith(Game.CounteredBy + "|", StringComparison.Ordinal) && Game.UncounterableRule(cantBe.Objects) is { } heldBy)
                    game.Emit(new LifeGainBanned(new LifeGainBan([ctx.Controller], until == -1 ? null : until, heldBy + Game.CounteredBySeparator + restriction)));
                return ctx;
            }

            // "Attacks {this} this turn if able", "attacks you this turn if able": as for a time, until the end of the turn.
            case MustCombat { Actions: var named } namedMust when namedMust.Defender is not null || named.Contains("AttackThis") || named.Contains("AttackYou"):
                return Execute(new Lasting(namedMust, new ThisTurn()), ctx);

            case MustCombat must:
            {
                var objects = must.Objects is null ? (ctx.Source is { } s ? [s] : []) : Resolver.Objects(must.Objects, ctx);
                var until = must.Period is "ThisTurn" or "ThisCombat" ? state.Turn : (int?)null;
                // "Creatures target player controls attack this turn if able" (Incite War), "each creature attacks this turn if able"
                // (Goblin Diplomats): those that come later in the turn do too (611.2c).
                if (until is not null && PlayersWithEveryCreature(must.Objects, ctx) is { Count: > 0 } held)
                    foreach (var action in must.Actions.Where(x => x is "Attack" or "Block"))
                        game.Emit(new LifeGainBanned(new LifeGainBan(held, until, action == "Attack" ? Game.MustAttackRule : Game.MustBlockRule)));
                // "Creatures of the creature type of your choice" (Walking Desecration), "non-Wall creatures the active player controls" (Maddening Imp): as much a rule about any.
                if (until is not null && must is { Goaded: null, Objects: ObjectSelector any } && RuleAboutAny(any, ctx) is { } about && ctx.Source is { } requiring)
                    game.Emit(new TemporaryEffectAdded(Hold(new TemporaryEffect(requiring, 0, 0, [], until, Abilities: [new StaticAbility(must with { Objects = about, Period = null })], WhileController: ctx.Controller, Standing: true), effect, ctx)));
                else foreach (var id in objects)
                    game.Emit(new TemporaryEffectAdded(Hold(new TemporaryEffect(id, 0, 0, [], until, Restrictions: must.Actions.Select(x => "Must" + x).ToImmutableList()), effect, ctx)));
                // "Non-wall creatures the active player controls attack this turn if able. At the beginning of the next end step,
                // destroy each of those creatures …": "those" are the creatures the requirement was put on.
                return objects.Count > 0 ? ctx with { Last = objects.Select(TargetRef.Of).ToImmutableList() } : ctx;
            }

            case SetStats set:
                return SetStatsOf(game, set, effect, null, ctx);

            // "You may pay {x}, where x is less than or equal to the amount of life you gained. If you do, draw x cards.": X is chosen
            // now, up to that amount and to what can be paid, and stays X for the steps after.
            case LetVariable { Name: "X", Definition: Bound { Comparison: Comparison.LessOrEqual, Value: var limit }, Effect: Optional { Effect: PayCost { Cost: PayMana { Symbols: ["{x}"] } } bounded } }:
            {
                var payer = bounded.Player is null ? ctx.Controller : Resolver.Players(bounded.Player, ctx).FirstOrDefault(ctx.Controller);
                var open = ManaCost.Parse("{X}");
                var most = Math.Min(Quantities.Evaluate(limit, ctx) ?? 0, ManaPayment.MaxX(state, payer, open));
                var chosen = most > 0 ? Math.Clamp(game.Decide(new ChooseNumber(payer, "Pay how much for X?", 0, most)).Number, 0, most) : 0;
                if (chosen > 0 && !game.PayMana(payer, open.WithX(chosen)))
                    chosen = 0;
                game.LastOptionalTaken = chosen > 0;
                return ctx with { X = chosen, LastAmount = chosen };
            }

            // "Tap all untapped islands that player controls and this enchantment deals x damage to the player, where x is the number of
            // islands tapped this way" (Monsoon): there is nothing to count before the tapping is done.
            case LetVariable { Effect: Sequence { Steps: { Count: > 1 } acts } } counted
                when acts[0] is Tap && MTGRulesIR.Lowering.NodeWalker.Nodes(counted.Definition).Any(x => x is Qualifier { Vocabulary: "AffectedThisWay", Quality: "TappedThisWay", Negated: false }):
                return Execute(counted with { Effect = new Sequence([.. acts.Skip(1)]) }, Execute(acts[0], ctx));

            case LetVariable let:
            {
                // "At the beginning of your upkeep, {this} deals x damage to target opponent, where x is … the number of cards in that
                // player's hand" (Bulwark): the player it targets, not the one whose upkeep it is.
                // ("It deals x damage to defending player, where x is the number of cards in their hand" (Unquenchable Fury): the defending player's.)
                var aimedAt = MTGRulesIR.Lowering.NodeWalker.Nodes(let.Definition).Any(x => x is PlayerSelector { Kind: PlayerKind.ThatPlayer })
                    && MTGRulesIR.Lowering.NodeWalker.Nodes(let.Effect).OfType<PlayerSelector>().FirstOrDefault(x => x.Kind is PlayerKind.TargetOpponent or PlayerKind.TargetPlayer or PlayerKind.DefendingPlayer) is { } aim
                    ? Resolver.Players(aim, ctx) : [];
                var value = game.DividedX(let) ?? Quantities.Evaluate(let.Definition, aimedAt.Count == 1 ? ctx with { Last = [TargetRef.Of(aimedAt[0])] } : ctx);
                if (value is null)
                    return Skipped(game, let, "variable definition", ctx);
                // "-X/-X, where X is 7 minus the number of cards in that hand" (Flunk) with more than seven, "+x/+x, where x is this creature's
                // power" of a power below 0: 0 (107.1b), unless it sets a power or toughness.
                if (value < 0 && !MTGRulesIR.Lowering.NodeWalker.Nodes(let.Effect).Any(x => x is SetStats or Animate))
                    value = 0;
                return Execute(let.Effect, ctx with { X = value.Value }) with { X = ctx.X };
            }

            // "You choose a nonland card from it for each card discarded this way. That player discards those cards" (Last Rites): so many different
            // ones chosen together, and none of them where none was discarded.
            case ForEachOf { Count: CountOf { Of: ObjectSelector { Quantifier: Quantifier.Those } }, Effect: ChooseCards { Count: Fixed { Value: 1 }, UpTo: false, From: not null } chooseEach } choosing:
                return Quantities.Evaluate(choosing.Count, ctx) is > 0 and var chosenInAll ? Execute(chooseEach with { Count = new Fixed(chosenInAll) }, ctx) : ctx with { Affected = [], Last = [], Chosen = [] };

            // "For each creature target player controls, create a token that's a copy of that creature": once for each, about it.
            // "For each color among permanents you control, add one mana of that color": one of each of those colors.
            case ForEachOf { Count: DistinctCount { Aspect: "Color" or "Colors", Among: { } colored }, Effect: AddMana { Options: [ManaChoice { Choice: "ThatColor" } ofEach] } }:
            {
                var amount = Quantities.Evaluate(ofEach.Count, ctx) ?? 1;
                foreach (var color in Quantities.ColorsAmong(colored, ctx))
                    game.Emit(new ManaAdded(ctx.Controller, color, amount, Source: ctx.Source));
                return ctx;
            }

            // "For each player, you choose from among the permanents that player controls an artifact, a creature, an enchantment,
            // and a planeswalker": a choice for each player in turn, "that player" being that one; what was chosen and left from
            // all of them together after ("then each player sacrifices the rest").
            case ForEachOf { Count: CountOf { Of: ObjectSelector { Filter.Kinds: [{ Value: nameof(ObjectKind.Player) }] } players }, Effect: ChooseEffect { Chooser: PlayerSelector { Kind: PlayerKind.You }, From: { Count: > 0 } from } choice }
                when from.All(x => x is ObjectSelector { Quantifier: not Quantifier.Target }):
            {
                ImmutableList<TargetRef> all = [], left = [];
                foreach (var player in Resolver.Players(players, ctx).ToList())
                {
                    var bindings = new Dictionary<string, ImmutableList<TargetRef>>(ctx.Bindings ?? []);
                    if (players.Binding is { } binding)
                        bindings[binding] = [TargetRef.Of(player)];
                    var made = Execute(choice, ctx with { Last = [TargetRef.Of(player)], Bindings = bindings, Chosen = null });
                    all = all.AddRange((made.Affected ?? []).Where(x => !all.Contains(x)));
                    left = left.AddRange((made.Rest ?? []).Where(x => !left.Contains(x)));
                }
                return ctx with { Affected = all, Last = all, Chosen = all, Rest = left.Where(x => !all.Contains(x)).ToImmutableList() };
            }

            // "For each player, choose a creature or planeswalker card in that player's graveyard. Put those cards onto the battlefield"
            // (Breach the Multiverse; Sepulchral Primordial): a pass per player, "that player" each one in turn, and "those" every
            // card chosen (one card from its caster's graveyard was all it took, counted once per player).
            case ForEachOf { Count: CountOf { Of: ObjectSelector { Filter.Kinds: [{ Value: nameof(ObjectKind.Player) }] } perPlayer } } eachPlayer
                when MTGRulesIR.Lowering.NodeWalker.Nodes(eachPlayer.Effect).Any(x => x is PlayerSelector { Kind: PlayerKind.ThatPlayer })
                    && !MTGRulesIR.Lowering.NodeWalker.Nodes(eachPlayer.Effect).Any(x => x is Reference):
            {
                ImmutableList<TargetRef> all = [];
                foreach (var player in Resolver.Players(perPlayer, ctx).ToList())
                {
                    var made = Execute(eachPlayer.Effect, ctx with { Last = [TargetRef.Of(player)], Acting = null, Affected = null, Chosen = null });
                    all = all.AddRange((made.Affected ?? []).Where(x => x.IsObject && !all.Contains(x)));
                }
                return ctx with { Affected = all, Last = all, Chosen = all };
            }

            // "For each creature with one or more votes, put that many stun counters on it, then tap it": each in turn as "it".
            case ForEachOf { Count: CountOf { Of: MostVoted voted } } forEachVoted:
            {
                foreach (var item in Resolver.Objects(voted, ctx).Select(TargetRef.Of).ToList())
                    ctx = Execute(forEachVoted.Effect, ctx with { Last = [item], TriggerSubject = item }) with { TriggerSubject = ctx.TriggerSubject };
                return ctx;
            }

            // "Create a 0/0 … token with flying, then put a +1/+1 counter on it for each card put into your graveyard this way" (Intrude on
            // the Mind): "it" is the token just made, and not each of those cards.
            case ForEachOf { Count: CountOf { Of: ObjectSelector { Quantifier: Quantifier.Those, Filter.Qualifiers: { } putThere } } cardsPut, Effect: PutCounters { Objects: ObjectSelector { Quantifier: Quantifier.Those } } countersEach }
                when putThere.Any(q => q.Quality == "PutIntoAGraveyardThisWay") && ctx.Last is { Count: > 0 } madeNow && madeNow.All(x => x.IsObject && state.Object(x.Object.Value) is { IsToken: true, Zone: Zone.Battlefield }):
            {
                for (var left = Quantities.Evaluate(cardsPut, ctx) ?? 0; left > 0; left--)
                    Execute(countersEach, ctx with { Last = madeNow, Affected = madeNow });
                return ctx;
            }

            // "For each blue instant card revealed this way, that player discards that card unless they pay 4 life" (Sirocco): "that
            // card" is each in turn.
            case ForEachOf { Count: CountOf { Of: ObjectSelector { Quantifier: Quantifier.Those } eachThose } } forEachThose
                when eachThose.Filter?.Kinds is not [{ Value: nameof(ObjectKind.Player) }]
                    && MTGRulesIR.Lowering.NodeWalker.Nodes(forEachThose.Effect).Any(n => n is ObjectSelector { Quantifier: Quantifier.Those, Filter: null or { Kinds: null or [] } })
                    && !MTGRulesIR.Lowering.NodeWalker.Nodes(forEachThose.Effect).OfType<Reference>().Any(r => r.Binding is null):
            {
                var items = Resolver.Objects(eachThose, ctx).Select(state.Object).Where(x => x is not null).ToList();
                foreach (var item in items.Select(x => TargetRef.Of(x.Id)))
                    ctx = Execute(forEachThose.Effect, ctx with { Last = [item], Affected = [item] });
                // "For each of those cards, put that card into your hand unless any opponent pays 3 life. Then exile the rest" (Sword-Point
                // Diplomacy): the ones still where they were.
                return ctx with { Rest = items.Where(x => game.State.Object(x.Id) is { } now && now.Zone == x.Zone && now.ZoneChangeCount == x.ZoneChangeCount).Select(x => TargetRef.Of(x.Id)).ToImmutableList() };
            }

            // (Not "for each card you've discarded this turn", Living Laser, Jiang Yanggu: those are counted, and "it" is what it was before.)
            // (Nor "for each poison counter they have", Whispering Specter: counters are counted too, and what is done is done that often.)
            case ForEachOf { Count: CountOf { Of: ObjectSelector each } } forEach when each.Filter?.Kinds is not [{ Value: nameof(ObjectKind.Counter) }] && each.Filter?.With?.Any(x => x is ActedOn { Action: "Discarded" or "Cast" or "Drawn" or "CycledOrDiscarded" }) != true && MTGRulesIR.Lowering.NodeWalker.Nodes(forEach.Effect).OfType<Reference>().Any(r => r.Binding is null || r.Binding == each.Binding || IsEachChosen(r, each)):
            {
                var firstMade = state.NextObjectId;
                ImmutableList<TargetRef> forAll = null;
                // "For each creature you control, you may search your library for a creature card with the same name …. Put those cards onto the
                // battlefield" (Doubling Chant): all that were found.
                ImmutableList<TargetRef> foundForAll = forEach.Effect is SearchLibrary { Placement: null } or Optional { Effect: SearchLibrary { Placement: null } } ? [] : null;
                // "For each opponent, …": each player; otherwise each object.
                var items = each.Filter?.Kinds is [{ Value: nameof(ObjectKind.Player) }] ? Resolver.Players(each, ctx).Select(TargetRef.Of).ToList() : Resolver.Objects(each, ctx).Select(TargetRef.Of).ToList();
                foreach (var item in items)
                {
                    var bindings = new Dictionary<string, ImmutableList<TargetRef>>(ctx.Bindings ?? []);
                    if (each.Binding is { } binding)
                        bindings[binding] = [item];
                    foreach (var chosenOne in MTGRulesIR.Lowering.NodeWalker.Nodes(forEach.Effect).OfType<Reference>().Where(r => IsEachChosen(r, each)))
                        bindings[chosenOne.Binding] = [item];
                    // "Put a number of time counters on that card equal to its mana value" (The Parting of the Ways): "that card" is this one too.
                    if (each.Quantifier == Quantifier.Those && item.IsObject && MTGRulesIR.Lowering.NodeWalker.Nodes(forEach.Effect).Any(n => n is ObjectSelector { Quantifier: Quantifier.Those, Filter: null or { Kinds: null or [], Qualifiers: null or [], With: null or [] } }))
                        ctx = ctx with { Affected = [item] };
                    var before = ctx.Affected;
                    ctx = Execute(forEach.Effect, ctx with { Last = [item], TriggerSubject = item, Bindings = bindings }) with { TriggerSubject = ctx.TriggerSubject, Bindings = ctx.Bindings };
                    if (foundForAll is not null && !ReferenceEquals(ctx.Affected, before))
                        foundForAll = foundForAll.AddRange((ctx.Affected ?? []).Where(x => !foundForAll.Contains(x)));
                    if (item.IsPlayer && !ReferenceEquals(ctx.Affected, before))
                        forAll = (forAll ?? []).AddRange((ctx.Affected ?? []).Where(x => forAll?.Contains(x) != true));
                }
                // "For each player, destroy up to one nonbasic land that player controls. For each land destroyed this way, …" (Krenko's
                // Buzzcrusher): of every player's, not only the last one's.
                if (forAll is not null)
                    ctx = ctx with { Affected = forAll };
                if (foundForAll is not null)
                    return ctx with { Affected = foundForAll, Last = foundForAll };
                return EveryTokenMade(game, forEach, firstMade, ctx);
            }

            // "Choose any number of target players or planeswalkers. For each of them, reveal cards … until you reveal a nonland
            // card, {this} deals damage equal to that card's mana value to that player or planeswalker": each target in turn,
            // player or object, the targets' binding meaning that one.
            case ForEachOf { Count: CountOf { Of: Reference { Binding: { } named } targets } } forTargets
                when MTGRulesIR.Lowering.NodeWalker.Nodes(forTargets.Effect).OfType<Reference>().Any(r => r.Binding == named):
            {
                var firstMade = state.NextObjectId;
                foreach (var item in Resolver.Targets(targets, ctx).ToList())
                {
                    var bindings = new Dictionary<string, ImmutableList<TargetRef>>(ctx.Bindings ?? []) { [named] = [item] };
                    ctx = Execute(forTargets.Effect, ctx with { Last = [item], Bindings = bindings }) with { Bindings = ctx.Bindings };
                }
                return EveryTokenMade(game, forTargets, firstMade, ctx);
            }

            // "Create two 4/5 green spirit creature tokens. For each of them, put your choice of a reach counter, a
            // vigilance counter, or a trample counter on it": one at a time, "it" being that one.
            case ForEachOf { Count: CountOf { Of: Reference those } } forEach
                when MTGRulesIR.Lowering.NodeWalker.Nodes(forEach.Effect).Any(n => n is Reference { Binding: null, Text: "it" or "its" or "that creature" or "that permanent" or "that card" or "that artifact" } or ObjectSelector { Quantifier: Quantifier.Those, Filter: null or { Kinds: null or [] } }):
            {
                var firstMade = state.NextObjectId;
                // "For each of those permanents, you may search your library for a card with the same name …. Put those cards onto the battlefield" (Clarion Ultimatum): all of them.
                ImmutableList<TargetRef> foundForEach = forEach.Effect is SearchLibrary { Placement: null } or Optional { Effect: SearchLibrary { Placement: null } } ? [] : null;
                foreach (var item in Resolver.Objects(those, ctx).Select(TargetRef.Of).ToList())
                {
                    ctx = Execute(forEach.Effect, ctx with { Last = [item], Affected = [item], TriggerSubject = item }) with { TriggerSubject = ctx.TriggerSubject };
                    foundForEach = foundForEach?.AddRange((ctx.Affected ?? []).Where(x => !x.Equals(item) && !foundForEach.Contains(x)));
                }
                if (foundForEach is not null)
                    return ctx with { Affected = foundForEach, Last = foundForEach };
                return EveryTokenMade(game, forEach, firstMade, ctx);
            }

            // "That player chooses a permanent for each card in their graveyard, then untaps those permanents" (Mist of Stagnation): that many, chosen together.
            case ForEachOf { Effect: ChooseEffect { Kinds: null, From: [ObjectSelector { Quantifier: Quantifier.Any } one] } choice, Count: CountOf { Of: ObjectSelector { Filter.Zone: not null } } howManyOf }:
                return Execute(choice with { From = [one with { Quantifier = Quantifier.Count, Count = howManyOf }] }, ctx);

            // "Each player draws a card for each creature card in their graveyard": each player as many times as their own count says.
            case ForEachOf forEach when MentionsThatPlayer(forEach.Count) && forEach.Effect.GetType().GetProperty("Player") is { CanWrite: true } playerProperty
                && playerProperty.GetValue(forEach.Effect) is PlayerSelector { Kind: PlayerKind.EachPlayer or PlayerKind.EachOpponent } each:
            {
                var single = (Effect)forEach.Effect.GetType().GetMethod("<Clone>$")!.Invoke(forEach.Effect, null);
                playerProperty.SetValue(single, new PlayerSelector(PlayerKind.ThatPlayer));
                foreach (var player in Resolver.Players(each, ctx).ToList())
                {
                    var own = ctx with { Last = [TargetRef.Of(player)] };
                    var times = Quantities.Evaluate(forEach.Count, own) ?? 0;
                    for (var i = 0; i < times; i++)
                        Execute(single, own);
                }
                return ctx;
            }

            // "2 damage to each creature for each aura attached to that creature" (Baki's Curse): each creature as much as is counted for it, all at once.
            case ForEachOf { Effect: DealDamage { Portions: [{ To: ObjectSelector { Quantifier: Quantifier.Each } damaged, Amount: var once } portion] } dealt } perCreature
                when MTGRulesIR.Lowering.NodeWalker.Nodes(perCreature.Count).Any(x => x is Reference { Binding: null, Text: "that creature" or "that permanent" }):
            {
                using var together = game.DamageEvent();
                foreach (var one in Resolver.Objects(damaged, ctx).Select(TargetRef.Of).ToList())
                {
                    var its = ctx with { Last = [one], Affected = [one], TriggerSubject = one };
                    if ((Quantities.Evaluate(once, its) ?? 0) * (Quantities.Evaluate(perCreature.Count, its) ?? 0) is > 0 and var amount)
                        Execute(dealt with { Portions = [portion with { To = new PinnedTargets([one]), Amount = new Fixed(amount) }] }, its);
                }
                return ctx;
            }

            // "Flip a coin for each creature that isn't a demon, devil, or imp. Destroy each creature whose coin comes up
            // tails": a coin of its own for each, no flip won or lost; "each creature whose coin comes up tails" is those after.
            case ForEachOf { Count: CountOf { Of: ObjectSelector each }, Effect: FlipCoin { Count: null, UntilLost: false } coin }:
            {
                var flipper = coin.Player is null ? ctx.Controller : Resolver.Players(coin.Player, ctx).FirstOrDefault(ctx.Controller);
                var objects = Resolver.Objects(each, ctx);
                var autoWin = WinsFirstFlips(game, state, flipper);
                List<TargetRef> tails = [];
                foreach (var id in objects)
                {
                    var heads = autoWin || Coin(game, flipper, state.Object(id)?.Card.Name ?? "it");
                    game.Emit(new ChoiceMade(flipper, "flip", autoWin ? "won" : heads ? "heads" : "tails"));
                    if (!heads)
                        tails.Add(TargetRef.Of(id));
                }
                if (objects.Count > 0)
                    game.TakesAChance(flipper, "coins");
                game.WonLastFlip = tails.Count == 0;
                game.FlipsWon = objects.Count - tails.Count;
                game.FlipsLost = tails.Count;
                return ctx with { Last = tails.ToImmutableList(), Affected = tails.ToImmutableList(), LastAmount = tails.Count };
            }

            // "Copy it for each …. You may choose new targets for the copies": all of them made at once, to be aimed together.
            case ForEachOf { Effect: CopySpell { Times: null, ForEachTarget: null } copyEach } copyForEach:
                return Execute(copyEach with { Times = new Fixed(Quantities.Evaluate(copyForEach.Count, ctx) ?? 0) }, ctx);

            case ForEachOf forEach:
            {
                var times = Quantities.Evaluate(forEach.Count, ctx) ?? 0;
                int? drawn = forEach.Effect is Draw ? 0 : null;
                var firstMade = state.NextObjectId;
                // "Manifest dread X times, then put X +1/+1 counters on each of those creatures" (Valgavoth's Onslaught): on every one of them.
                ImmutableList<TargetRef> acted = [];
                for (var i = 0; i < times; i++)
                {
                    ctx = Execute(forEach.Effect, ctx);
                    drawn += ctx.LastAmount;
                    if (forEach.Effect is KeywordAction && ctx.Affected is { } now)
                        acted = acted.AddRange(now.Where(x => !acted.Contains(x)));
                }
                // "Draw a card for each Island you control, then discard that many cards" (Last Stand): all that were drawn, none for no Island.
                if (drawn is { } allDrawn)
                    ctx = ctx with { LastAmount = allDrawn };
                if (acted.Count > 0)
                    ctx = ctx with { Affected = acted, Last = acted };
                // "For each Aura and Equipment attached to {this}, create a … token. Exile those tokens at …" (Valduk): all of them.
                return EveryTokenMade(game, forEach, firstMade, ctx);
            }

            // "Unlock a locked door of up to one target Room you control", "lock or unlock a door of target Room you control":
            // one Room, a locked door of it opening; where "lock or" is said an open one may be locked again.
            case UnlockDoors doors:
            {
                game.UnlockFree(Resolver.Objects(doors.Rooms, ctx).Select(game.State.Object).ToList(), doors.OrLock, ctx.Controller, ctx.Source);
                return ctx;
            }

            // "Choose a kind of counter at random that this creature doesn't have on it from among flying, first strike, …":
            // no one chooses; an option whose condition doesn't hold ("if it has no flying counter") isn't among those
            // chosen from, and with none left nothing happens.
            case ChoiceOf { Manner: "AtRandom" } random:
            {
                var open = random.Options.Where(x => x is not Conditional { Else: null } gated || Conditions.Evaluate(gated.If, ctx) == true).ToList();
                return open.Count == 0 ? ctx : Execute(open[game.Rng.Next(open.Count)], ctx);
            }

            // "Starting with you, each player votes for time or money": the controller first, then each other player in turn.
            // "Starting with you, each player votes for a nonland permanent you don't control": each voter picks one of them (as the
            // controller sees them), the controller first; MostVoted reads the result.
            // Join forces: "starting with you, each player may pay any amount of mana. Each player draws x cards, where x is the
            // total amount of mana paid this way": each in turn pays what they choose, the total is what follows reads.
            case EachPlayerPaysAnyMana:
            {
                var open = ManaCost.Parse("{X}");
                var total = 0;
                foreach (var payer in state.TurnOrderFrom(ctx.Controller).ToList())
                {
                    var most = ManaPayment.MaxX(game.State, payer, open);
                    var amount = most > 0 ? Math.Clamp(game.Decide(new ChooseNumber(payer, "Join forces: pay how much mana?", 0, most) { Source = ctx.Source }).Number, 0, most) : 0;
                    if (amount > 0 && game.PayMana(payer, open.WithX(amount)))
                        total += amount;
                }
                return ctx with { LastAmount = total };
            }

            case Vote { Candidates: { } candidates } objectVote:
            {
                var voters = state.PlayersInGame.OrderBy(p => p == ctx.Controller ? 0 : 1).ToList();
                var votes = ImmutableList.CreateBuilder<VoteCast>();
                foreach (var voter in voters)
                {
                    var times = 1 + Characteristics.ActiveStatics(state).Count(x => x.Source.Controller == voter && x.Effect is AdditionalVote);
                    for (var i = 0; i < times && (i == 0 || game.Decide(new YesNo(game.VoteChooser(voter), "Vote an additional time?")).Yes); i++)
                        foreach (var id in ChooseFromSelector(candidates, game.VoteChooser(voter), ctx, objectVote.Secret ? "Vote (secretly)" : "Vote", mustControl: false, mayPass: candidates is ObjectSelector { UpTo: true }).Take(1))
                            votes.Add(new VoteCast(voter, game.State.Object(id)?.Card.Name ?? id.ToString(), id));
                }
                game.Emit(new VotesCast(votes.ToImmutable()));
                return ctx;
            }

            case Vote vote when vote.Options.Count > 0:
            {
                var voters = state.PlayersInGame.OrderBy(p => p == ctx.Controller ? 0 : 1).ToList();
                var votes = ImmutableList.CreateBuilder<VoteCast>();
                foreach (var voter in voters)
                {
                    // "While voting, you may vote an additional time" (Ballot Broker): one more vote for each such permanent, or none.
                    var times = 1 + Characteristics.ActiveStatics(state).Count(x => x.Source.Controller == voter && x.Effect is AdditionalVote);
                    for (var i = 0; i < times; i++)
                    {
                        // ("Votes for a player" (Círdan the Shipwright): "you" and "opponent" are the controller's words, and the other way round for whoever else is asked.)
                        var chooser = game.VoteChooser(voter);
                        ImmutableList<string> said = chooser != ctx.Controller && vote.Options is ["you", "opponent"] ? ["opponent", "you"] : [.. vote.Options];
                        var pick = game.Decide(new ChooseOne(chooser, vote.Secret ? "Vote (secretly)" : i == 0 ? "Vote" : "Vote again", i == 0 ? said : said.Add("Don't vote again")));
                        if (i > 0 && pick.Index == vote.Options.Count)
                            break;
                        votes.Add(new VoteCast(voter, vote.Options[Math.Clamp(pick.Index, 0, vote.Options.Count - 1)]));
                    }
                }
                game.Emit(new VotesCast(votes.ToImmutable()));
                return ctx;
            }

            // "Each opponent faces a villainous choice — that player sacrifices a creature, or you create a Dalek": each of
            // them picks, and "they" and "that player" in what they pick are them.
            case ChoiceOf { Chooser: { } chooserOf, Manner: null } faced:
            {
                // "If an opponent would face a villainous choice, they face that choice an additional time" (The Valeyard).
                var villainous = LineText.TryGetValue(faced, out var facedLine) && facedLine.Contains("villainous choice", StringComparison.OrdinalIgnoreCase);
                foreach (var player in Resolver.Players(chooserOf, ctx).SelectMany(p => Enumerable.Repeat(p, 1 + (villainous ? Characteristics.ActiveStatics(state).Count(x => x.Effect is FacesChoicesAgain again
                    && Resolver.Players(state, again.Player, x.Source.Controller, x.Source.Id).Contains(p)) : 0))).ToList())
                {
                    var own = ctx with { Last = [TargetRef.Of(player)], Acting = player };
                    // (A villainous choice may be one that can't be done, rule 701.55c; any other may not, 608.2d.)
                    var open = villainous ? faced.Options : PossibleOptions(faced.Options, own);
                    var pick = open.Count == 1 && !villainous && faced.Options.Count > 1 ? 0 : game.Decide(new ChooseOne(player, "Choose one", ChoiceLabels(faced, open, own))).Index;
                    ctx = Execute(open[Math.Clamp(pick, 0, open.Count - 1)], own);
                }
                return ctx;
            }

            case ChoiceOf choice:
            {
                // Fabricate with the creature gone ("put three +1/+1 counters on it or create three Servos", Marionette Master
                // killed in response): counters can't be put on it, so the tokens are made (rule 702.123b), not counters on the
                // card in the graveyard.
                var options = choice.Options;
                if (options.Count > 1 && ctx.Source is { } chooser && state.Object(chooser) is not { Zone: Zone.Battlefield }
                    && options.Where(x => x is not PutCounters { Objects: Self }).ToList() is { Count: > 0 } possible && possible.Count < options.Count)
                    options = possible;
                // "Turn that creature face up or put a +1/+1 counter on it" (Staff Room): one that's face up already can't be turned up (608.2d).
                if (options.Count > 1 && options.Where(x => x is not TurnFace { Direction: "Up" or "FaceUp" } up || Resolver.Objects(up.Objects, ctx).Any(id => state.Object(id) is { FaceDown: true })).ToList() is { Count: > 0 } turnable
                    && turnable.Count < options.Count)
                    options = turnable;
                // "Exile a permanent you control or a card from your hand or graveyard": only what there is (Lich's Mastery).
                options = PossibleOptions(options, ctx);
                if (options.Count == 1)
                    return Execute(options[0], ctx);
                var pick = game.Decide(new ChooseOne(ctx.Controller, "Choose one", ChoiceLabels(choice, options, ctx)));
                return Execute(options[Math.Clamp(pick.Index, 0, options.Count - 1)], ctx);
            }

            case RemoveFromCombat remove:
            {
                foreach (var id in Resolver.Objects(remove.Objects, ctx))
                {
                    // "Creatures it was blocking that hadn't become blocked by another creature this combat become unblocked."
                    var alone = !remove.Unblock || game.State.Object(id) is not { Blocking: { } first } blocking ? []
                        : (blocking.AlsoBlocking ?? []).Prepend(first).Where(attacker => !History.BlockedByAnother(game.State, attacker, id)).ToList();
                    game.Emit(new RemovedFromCombat(id));
                    foreach (var attacker in alone)
                        game.Emit(new BecameUnblocked(attacker));
                }
                return ctx;
            }

            // "Then it blocks an attacking creature of your choice."
            case BlocksAttacker blocks:
            {
                var chooser = blocks.Chooser is null ? ctx.Controller : Resolver.Players(blocks.Chooser, ctx).FirstOrDefault(ctx.Controller);
                foreach (var id in Resolver.Objects(blocks.Blocker, ctx))
                {
                    if (game.State.Object(id) is not { Zone: Zone.Battlefield, Attacking: false } blocker || !Characteristics.Of(game.State, blocker).IsCreature)
                        continue;
                    var attackers = game.State.Battlefield.Where(x => x.Attacking && x.Controller != blocker.Controller).Select(x => TargetRef.Of(x.Id)).ToImmutableList();
                    if (attackers.Count == 0)
                        continue;
                    var picked = game.Decide(new ChooseTargets(chooser, $"Choose an attacking creature for {blocker.Card.Name} to block", attackers, blocks.Optional ? 0 : 1, 1)).Targets?.Where(attackers.Contains).FirstOrDefault();
                    if (picked is not { IsObject: true } chosen)
                    {
                        if (blocks.Optional)
                            continue;
                        chosen = attackers[0];
                    }
                    var attacker = chosen.Object.Value;
                    if (!History.WasBlocked(game.State, attacker))
                        game.Emit(new BecameBlocked(attacker));
                    game.Emit(new EnteredBlocking(id, attacker));
                }
                return ctx;
            }

            case KeywordAction action:
                return KeywordActions.Execute(action, ctx);

            // "The flashback cost is equal to its mana cost": read where the granted keyword is cast (Game.FlashbackCostOf).
            case KeywordCostIsManaCost:
                return ctx;

            // "Exert this creature" as a cost or an effect: the same as the keyword action.
            case Exert exert:
                return KeywordActions.Execute(new KeywordAction([new KeywordInstance("Exert")], Objects: exert.Objects), ctx);

            // "This turn, creatures can't attack unless their controller pays {x} for each attacking creature they control", "until your
            // next turn, creatures can't attack you unless …": a tax paid as each attack or block is declared (Game.CombatTaxes), not
            // now, held for its time with x as it was paid.
            case UnlessPaid { Effect: Lasting { Effect: CombatRestriction { If: null } taxing, Duration: var taxedFor } } timedTax when ctx.Source is { } taxer && taxing.Cant.All(x => x is "Attack" or "Block" or "BeBlocked") && UntilTurn(taxedFor, state, ctx.Controller) is { } taxedUntil:
            {
                var payment = timedTax.Payment.Cost is PayMana { Symbols: var taxSymbols }
                    ? timedTax.Payment with { Cost = new PayMana(taxSymbols.Select(s => s.Equals("{x}", StringComparison.OrdinalIgnoreCase) ? $"{{{ctx.X}}}" : s).ToList()) } : timedTax.Payment;
                game.Emit(new TemporaryEffectAdded(new TemporaryEffect(taxer, 0, 0, [], taxedUntil == -1 ? null : taxedUntil, Abilities: [new StaticAbility(new UnlessPaid(taxing, payment))], WhileController: ctx.Controller, Standing: true)));
                return ctx;
            }

            // "Unless they pay {1} before that step": too late now, or it would not have triggered (Game.BeforehandActions).
            case UnlessPaid { Beforehand: true } unpaid:
                return Execute(unpaid.Effect, ctx);

            case UnlessPaid unless:
            {
                var payer = Payer(unless, ctx);
                var paid = false;
                var cumulative = IsCumulativeUpkeep(unless);
                var spentBefore = game.LastSpent;
                string asked = null;
                // A cost paid "for each" of something that isn't mana (cumulative upkeep—pay 2 life, —sacrifice a creature): that many times over.
                var times = unless.Payment.PerEach is { } eachOf ? Math.Max(0, Quantities.Evaluate(eachOf, ctx) ?? 1) : 1;
                // "You may pay {0} rather than pay the echo cost for permanents you control": the other cost, offered as a choice
                // before the keyword's own; paying it pays the echo cost.
                if (payer is { } offeredTo && !state.Player(offeredTo).Lost && unless.Payment.Cost is KeywordCost { Keyword.Keyword: var keyword }
                    && game.KeywordCostOffered(offeredTo, keyword) is PayMana { Symbols: var insteadSymbols } && ManaCost.Parse(string.Concat(insteadSymbols)) is var instead
                    && ManaPayment.CanPay(state, offeredTo, instead) && game.Decide(new YesNo(offeredTo, $"Pay {instead} rather than the {keyword.ToLowerInvariant()} cost?")).Yes
                    && game.PayMana(offeredTo, instead))
                {
                    game.LastOptionalTaken = true;
                    return ctx;
                }
                // "Unless any player pays {2}" (Rhystic Tutor): each in turn may, until one does.
                foreach (var who in Payers(unless, payer, ctx).TakeWhile(_ => !paid))
                {
                    payer = who;
                    switch (EachTime(Stated(KeywordAbilities.CostOf(unless.Payment.Cost), ctx), unless.Payment.PerEach, times))
                    {
                        // "Unless you pay {e}{e}": energy, and no mana cost.
                        case PayMana { Symbols: { Count: > 0 } energies } when energies.All(x => x.Equals("{e}", StringComparison.OrdinalIgnoreCase)):
                        {
                            var amount = energies.Count * times;
                            asked = $"{amount} energy";
                            if (state.Player(who).Energy >= amount && game.Decide(new YesNo(who, Unless($"Pay {amount} energy", unless, ctx))).Yes)
                            {
                                if (amount > 0)
                                    game.Emit(new EnergyChanged(who, -amount));
                                paid = true;
                            }
                            break;
                        }
                        case PayMana mana:
                        {
                            var cost = ManaCost.Parse(string.Concat(mana.Symbols));
                            // "Counter target spell unless its controller pays {x}", "echo {x}, where x is your life total": x as the
                            // effect has it (the x the spell was cast with, or what "where x is" says), not nothing.
                            if (cost.X > 0)
                                cost = cost.WithX(Math.Max(0, ctx.X));
                            if (unless.Payment.PerEach is not null)
                                cost = Enumerable.Repeat(cost, times).Aggregate(ManaCost.Free, (sum, one) => sum.Plus(one));
                            // "… plus an additional {1} for each faerie you control."
                            if (unless.Payment.More is { Cost: PayMana more, PerEach: { } forEach })
                                cost = Enumerable.Repeat(ManaCost.Parse(string.Concat(more.Symbols)), Math.Max(0, Quantities.Evaluate(forEach, ctx) ?? 0)).Aggregate(cost, (sum, one) => sum.Plus(one));
                            // Cumulative upkeep's payment, for each age counter: what "spend this mana only to pay cumulative upkeep costs" may pay.
                            // "Ward—waterbend {4}" (The Unagi of Kyoshi Island), "unless you waterbend {2}" (Waterbending Lesson): artifacts and creatures tapped help.
                            var bends = unless.Payment.Cost is KeywordCost { Keyword.Keyword: "Waterbend" };
                            var purpose = cumulative ? new ManaPayment.Purpose(Special: ManaPayment.CumulativeUpkeep) : bends ? new ManaPayment.Purpose { Bends = cost.Generic } : null;
                            asked = cost.ToString();
                            game.ManaAbilitiesToPay(who, cost, purpose);
                            if (ManaPayment.CanPay(game.State, who, cost, purpose: purpose) && game.Decide(new YesNo(who, Unless($"Pay {cost}", unless, ctx)) { Ward = WardOf(unless, ctx) is not null, Spoils = SpoilsOwn(unless, who, ctx) }).Yes)
                                paid = game.PayMana(who, cost, purpose);
                            if (paid && bends)
                                game.Emit(new KeywordActionTaken("Waterbend", who, ctx.Source));
                            break;
                        }
                        case PayLife life:
                        {
                            var amount = (Quantities.Evaluate(life.Amount, ctx) ?? 0) * times;
                            if (state.Player(who).Life >= amount && game.Decide(new YesNo(who, Unless($"Pay {amount} life", unless, ctx)) { LifeCost = amount, Spoils = SpoilsOwn(unless, who, ctx) }).Yes)
                            {
                                game.ChangeLife(who, -amount, "cost");
                                paid = true;
                            }
                            break;
                        }
                        // "Sacrifice that token unless you pay an amount of {e} equal to its mana value" (Satya, Aetherflux Genius).
                        case PayEnergy energy:
                        {
                            var amount = (Quantities.Evaluate(energy.Amount, ctx) ?? 0) * times;
                            asked = $"{amount} energy";
                            if (state.Player(who).Energy >= amount && game.Decide(new YesNo(who, Unless($"Pay {amount} energy", unless, ctx))).Yes)
                            {
                                if (amount > 0)
                                    game.Emit(new EnergyChanged(who, -amount));
                                paid = true;
                            }
                            break;
                        }
                        // "Unless that creature's controller has this deal 5 damage to them", "unless a player has this creature deal 4 damage to them".
                        case ActionCost { Action: DealDamage { Portions: [{ To: null or Reference } portion] } }:
                        {
                            var damage = Quantities.Evaluate(portion.Amount, ctx) ?? 0;
                            // "A player": each in turn may, the one whose effect it is too.
                            var askable = unless.Payment.Player is PlayerSelector { Kind: PlayerKind.AnyPlayer } ? state.TurnOrderFrom(state.ActivePlayer).Where(x => !state.Player(x).Lost).ToList() : [who];
                            foreach (var taker in askable)
                                if (game.Decide(new YesNo(taker, Unless($"Have it deal {damage} damage to you", unless, ctx)) { LifeCost = damage, Spoils = SpoilsOwn(unless, taker, ctx) }).Yes)
                                {
                                    game.DealDamage(ctx.Source, TargetRef.Of(taker), damage, combat: false);
                                    paid = true;
                                    break;
                                }
                            break;
                        }
                        // "Unless any opponent has you draw a card" (Research // Development).
                        case ActionCost { Action: Draw { Player: PlayerSelector { Kind: PlayerKind.You } } draw } when unless.Payment.Player is PlayerSelector { Kind: not PlayerKind.You }:
                        {
                            var askable = unless.Payment.Player is PlayerSelector { Kind: PlayerKind.AnyOpponent }
                                ? state.TurnOrderFrom(state.ActivePlayer).Where(x => x != ctx.Controller && !state.Player(x).Lost).ToList()
                                : [who];
                            foreach (var taker in askable)
                                if (game.Decide(new YesNo(taker, Unless($"Have {state.Player(ctx.Controller).Name} draw", unless, ctx))).Yes)
                                {
                                    Execute(draw, ctx);
                                    paid = true;
                                    break;
                                }
                            break;
                        }
                        // "Unless you sacrifice any number of creatures with total power 12 or greater" (Phyrexian Dreadnought): paid only
                        // with that much among them, the creature the trigger would sacrifice counting too.
                        case ActionCost { Action: Sacrifice { Objects: ObjectSelector { Filter: { With: { } with } filter } } }
                            when with.OfType<CharacteristicBound>().FirstOrDefault(b => b.Total && b.Comparison is Comparison.GreaterOrEqual or Comparison.Greater) is { } atLeast
                                && Quantities.Evaluate(atLeast.Value, ctx) is { } need:
                        {
                            var each = filter with { With = [.. with.Where(x => x != atLeast)] };
                            int Worth(GameObject x) => atLeast.Characteristics.Sum(c => Filters.CharacteristicValue(c, x, Characteristics.Of(state, x)));
                            bool Enough(int sum) => Filters.Compare(sum, atLeast.Comparison, need);
                            var pool = state.Battlefield.Where(x => x.Controller == who && Filters.Matches(state, each, x, who, ctx.Source)).ToList();
                            if (!Enough(pool.Sum(Worth)) || !game.Decide(new YesNo(who, Unless(Plain(unless.Payment.Cost is ActionCost { Action: var total } ? Offered(total) : Describe(unless.Payment.Cost), capital: true), unless, ctx))).Yes)
                                break;
                            var picked = game.Decide(new ChooseTargets(who, $"Choose creatures to sacrifice ({string.Join(" and ", atLeast.Characteristics).ToLowerInvariant()} {need} or more in all)",
                                [.. pool.Select(x => TargetRef.Of(x.Id))], 1, pool.Count, ctx.Source)).Targets ?? [];
                            var chosen = pool.Where(x => picked.Contains(TargetRef.Of(x.Id))).ToList();
                            // Too little chosen: the biggest of the rest added until it's enough.
                            foreach (var more in pool.Except(chosen).OrderByDescending(Worth).ToList())
                                if (!Enough(chosen.Sum(Worth)))
                                    chosen.Add(more);
                            foreach (var victim in chosen)
                                game.Sacrifice(who, victim.Id);
                            paid = true;
                            break;
                        }
                        // "Cumulative upkeep—sacrifice a creature" with three age counters: three creatures, all or none, one at a time.
                        case ActionCost { Action: var stated }:
                            // "Unless they sacrifice that many permanents" (Archfiend of Spite): how many is known before it's asked whether there are enough.
                            var action = MTGRulesIR.Lowering.NodeWalker.Nodes(stated).Any(x => x is Special { Kind: "ThatMany" })
                                ? (Effect)MTGRulesIR.Lowering.SelfReferenceRepair.Rewrite(stated, x => x is Special { Kind: "ThatMany" } ? new Fixed(ctx.LastAmount) : x) : stated;
                            if (times == 0)
                                paid = true;
                            else if (game.ActionPayable(Times(action, times), who, ctx.Source, ctx.X) && game.Decide(new YesNo(who, Unless($"{Plain(Offered(action), capital: true)}{(times > 1 ? $" {times} times" : "")}", unless, ctx))).Yes)
                            {
                                for (var time = 0; time < times; time++)
                                {
                                    // ("Unless they put a card from their hand on top of their library": "that player" in what is paid is the payer.)
                                    var after = Execute(action, ctx with { Controller = who, Acting = who });
                                    // "When you discard a card this way, … the mana value of the discarded card" (Argentum Masticore): the card paid.
                                    if (action is Discard)
                                        ctx = ctx with
                                        {
                                            Affected = after.Affected, Last = after.Last,
                                            Bindings = new Dictionary<string, ImmutableList<TargetRef>>(ctx.Bindings ?? []) { [ThisWayKey("DiscardedThisWay")] = after.Affected ?? after.Last ?? [] },
                                        };
                                }
                                paid = true;
                            }
                            break;
                        case CompoundCost compound:
                            paid = PayCompound(game, who, compound, ctx, Unless($"Pay the cost", unless, ctx));
                            break;
                        case CostChoice choice:
                            paid = PayChoice(game, who, choice, ctx, Unless($"Pay one of the costs", unless, ctx), Outcome(unless.Effect, ctx, who));
                            break;
                        default:
                            game.Skip(unless.Payment.Cost, "unless-cost kind");
                            break;
                    }
                }
                game.LastOptionalTaken = paid;
                // "Whenever you pay this enchantment's cumulative upkeep", "when a player doesn't pay …": seen while the permanent is
                // still there, before it's sacrificed; with the mana the payment took, for "each {b} or {r} spent this way".
                if (cumulative && ctx.Source is { } aged && payer is { } upkeepPayer)
                    game.Emit(new CumulativeUpkeepPaid(aged, upkeepPayer, paid, paid && !ReferenceEquals(game.LastSpent, spentBefore) ? game.LastSpent : paid ? ManaPool.Empty : null));
                // Else said in the log: "Search paid {1} (Daze)", so a spell that resolves and does nothing isn't seen to vanish.
                else if (payer is { } offered && !state.Player(offered).Lost)
                    // "Pay 4 life or put the card on top of your library" (Sylvan Library): the card at stake.
                    game.Emit(new UnlessPaidDecided(offered, ctx.Source, paid, asked,
                        unless.Effect is ChangeZone keeping && Resolver.Objects(keeping.Objects, ctx) is [var kept] ? kept : null));
                return paid ? ctx : Execute(unless.Effect, ctx);
            }

            case CombatRestriction restriction:
            {
                var objects = restriction.Objects is null ? (ctx.Source is { } s ? [s] : []) : Resolver.Objects(restriction.Objects, ctx);
                var until = UntilTurn(restriction.Duration, state, ctx.Controller);
                if (until is null)
                    return Skipped(game, restriction, $"duration {restriction.Duration?.GetType().Name}", ctx);
                // "Only creatures in the pile of their choice can attack this turn" (Fight or Flight), "only creatures in the chosen piles can block
                // this turn" (Stand or Fall): one that comes after the piles were made is in neither, and can't.
                if (restriction is { Objects: ObjectSelector { Quantifier: Quantifier.Rest }, If: null, By: null, Recipient: null } && until != -1 && ctx.Source is { } divider && ctx.Binds.TryGetValue(Game.PickedPile, out var pickedPile))
                {
                    var outside = new ObjectSelector(Quantifier.All, new ObjectFilter([new Term("Creature", "CardType")], Controller: new Controlled(new PlayerSelector(PlayerKind.EachOpponent), "Control"), With: [new Related(Relation.OtherThan, new PinnedTargets(pickedPile))]));
                    game.Emit(new TemporaryEffectAdded(Hold(new TemporaryEffect(divider, 0, 0, [], until, Abilities: [new StaticAbility(restriction with { Objects = outside, Duration = null })], WhileController: ctx.Controller, Standing: true), effect, ctx)));
                    return ctx;
                }
                // "Creatures they control can't attack you this turn" (Web of Inertia): a rule about any of them (611.2c).
                if (restriction is { Recipient: not null, Objects: ObjectSelector creatures } && until != -1 && ctx.Source is { } holder
                    && (RuleAboutAny(creatures, ctx) ?? (restriction.Duration is UntilPhase { Phase.Phase: "Turn" } ? creatures : null)) is { } whichever)
                {
                    game.Emit(new TemporaryEffectAdded(Hold(new TemporaryEffect(holder, 0, 0, [], until, Abilities: [new StaticAbility(restriction with { Objects = whichever, Duration = null })], WhileController: ctx.Controller, Standing: true), effect, ctx)));
                    return ctx;
                }
                // "Black creatures you control can't be blocked this turn except by black creatures" (Dread Charge): a rule about any of them, those
                // that come later in the turn too (611.2c), as without the "except by" below.
                if (restriction is { If: null, Recipient: null, By: ObjectSelector, Objects: ObjectSelector blocked } && until != -1 && RuleAboutAny(blocked, ctx) is { } ruled && ctx.Source is { } ruling)
                {
                    game.Emit(new TemporaryEffectAdded(Hold(new TemporaryEffect(ruling, 0, 0, [], until, Abilities: [new StaticAbility(restriction with { Objects = ruled, Duration = null })], WhileController: ctx.Controller, Standing: true), effect, ctx)));
                    return ctx;
                }
                if (restriction.If is not null || restriction.By is not null || restriction.Modifiers is { Count: > 0 } || restriction.Recipient is not null)
                {
                    // "Except by creatures in a pile with the chosen label": what the effect bound ("#pile1"), fixed now (PinnedTargets).
                    var by = restriction.By is null ? null : (Selector)MTGRulesIR.Lowering.SelfReferenceRepair.Rewrite(restriction.By, x => x is Reference { Binding: { } pile } && pile.StartsWith("#pile")
                        ? new PinnedTargets(ctx.Binds.TryGetValue(pile, out var inPile) ? inPile : []) : x);
                    var rules = restriction.Cant.Select(cant => new CombatRule(cant, by, restriction.If, restriction.Modifiers, restriction.Recipient, ctx.Source ?? default, ctx.Controller)).ToImmutableList();
                    foreach (var id in objects)
                        game.Emit(new TemporaryEffectAdded(Hold(new TemporaryEffect(id, 0, 0, [], until == -1 ? null : until, CombatRules: rules), effect, ctx)));
                    return ctx;
                }
                if (until != -1 && restriction.Objects is ObjectSelector named && RuleAboutAny(named, ctx) is { } general && ctx.Source is { } stated)
                {
                    game.Emit(new TemporaryEffectAdded(Hold(new TemporaryEffect(stated, 0, 0, [], until, Abilities: [new StaticAbility(restriction with { Objects = general, Duration = null })], WhileController: ctx.Controller, Standing: true), effect, ctx)));
                    return ctx;
                }
                foreach (var id in objects)
                    game.Emit(new TemporaryEffectAdded(Hold(new TemporaryEffect(id, 0, 0, [], until == -1 ? null : until, Restrictions: restriction.Cant.ToImmutableList()), effect, ctx)));
                return ctx;
            }

            // Collect evidence: exile cards from your graveyard, the greatest mana values first, until their total is enough.
            case NoteCounters note when ctx.Source is { } noter:
                foreach (var noted in Resolver.Objects(note.Objects, ctx).Select(state.Object).Where(x => x is not null))
                    game.Emit(new ChoiceRecorded(noter, Game.NotedCountersOf(noted.Id),
                        string.Join(",", (noted.Counters ?? ImmutableDictionary<string, int>.Empty).Where(x => x.Value > 0).Select(x => $"{x.Key}={x.Value}"))));
                return ctx;

            case ReturnExiledWithNotedCounters when ctx.Source is { } coffin:
            {
                var exiled = ExileLinks.Of(state, coffin, ctx).Select(x => state.Object(x.Card) is { Zone: Zone.Exile } card && card.ZoneChangeCount == x.CardZoneChanges ? card : null)
                    .Where(x => x is not null).DistinctBy(x => x.Id).ToList();
                // What it noted, as it last was on the battlefield where it has left ("when this artifact leaves the battlefield").
                var holder = state.Object(coffin) is { Zone: Zone.Battlefield } here ? here : state.LastKnownOf(coffin) ?? state.Object(coffin);
                List<TargetRef> returned = [];
                foreach (var creature in exiled.Where(x => x.Card.IsCreature).ToList())
                {
                    game.MoveToZone(creature.Id, Zone.Battlefield, creature.Owner, tapped: true);
                    if (game.State.Object(creature.Id) is not { Zone: Zone.Battlefield })
                        continue;
                    returned.Add(TargetRef.Of(creature.Id));
                    foreach (var counter in (holder?.Chosen(Game.NotedCountersOf(creature.Id)) ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries))
                        if (counter.Split('=') is [var kind, var amount] && int.TryParse(amount, out var n) && n > 0)
                            game.Emit(new CountersChanged(creature.Id, kind, n));
                    foreach (var other in exiled.Where(x => !x.Card.IsCreature && x.Card.IsAura))
                        game.MoveToZone(other.Id, Zone.Battlefield, other.Owner, attachTo: creature.Id);
                }
                return ctx with { Affected = returned.ToImmutableList() };
            }

            // "Choose a creature card in your hand whose mana cost could be paid by … the mana you spent on {x} … cast that card face down."
            // "You control that player until {this} finishes resolving. The player plays that card if able …"
            case CommandPlay command:
            {
                var player = Resolver.Players(command.Player, ctx).FirstOrDefault();
                if (player != default && Resolver.Objects(command.Card, ctx).FirstOrDefault() is { } card && card != default)
                    game.CommandPlay(ctx.Controller, player, card);
                return ctx;
            }

            // "This turn, instead of declaring blockers, each defending player … divides them into piles … at random" (Game.PileBlocks).
            case BlockByRandomPiles:
                foreach (var opponent in state.OpponentsOf(ctx.Controller))
                    game.Emit(new BlockChooserSet(new BlockChoice(opponent, state.Turn, How: Game.RandomPiles)));
                return ctx;

            case CastFaceDownWithinManaSpent:
                game.CastFaceDownWithin(ctx.Controller, state.Stack.FirstOrDefault(x => x.Id == game.ResolvingItem)?.SpentToActivate ?? ManaPool.Empty);
                return ctx;

            case NoteManaSpent when ctx.Source is { } noting:
            {
                var spent = state.Stack.FirstOrDefault(x => x.Id == game.ResolvingItem)?.SpentToActivate ?? ManaPool.Empty;
                game.Emit(new ChoiceRecorded(noting, Game.NotedMana,
                    string.Join(",", spent.Colored.Where(x => x.Value > 0).Select(x => $"{x.Key}={x.Value}").Append(spent.Colorless > 0 ? $"C={spent.Colorless}" : null).Where(x => x is not null))));
                return ctx;
            }

            case AddNotedMana when ctx.Source is { } cauldron:
            {
                var holder = state.Object(cauldron) ?? state.LastKnownOf(cauldron);
                foreach (var part in (holder?.Chosen(Game.NotedMana) ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries))
                    if (part.Split('=') is [var kind, var amount] && int.TryParse(amount, out var n) && n > 0)
                        game.Emit(new ManaAdded(ctx.Controller, kind == "C" ? null : Enum.Parse<Color>(kind), n, cauldron));
                return ctx;
            }

            case RevealContestChangesTargets:
                foreach (var stacked in ctx.Binds.GetValueOrDefault(Game.ActivatedAbilityBinding) ?? [])
                    if (stacked.Ability is { } contested)
                        game.RevealContestChangesTargets(contested);
                return ctx;

            // "Reselect the targets at random for the spell and the copy. The new targets can't be you or a permanent you control" (Chef's Kiss).
            case ReselectTargetAtRandom { Spells: { } reselected } anew:
            {
                var spells = Resolver.Objects(reselected, ctx);
                foreach (var stacked in game.State.Stack.Where(x => x.Spell is { } on && spells.Contains(on)).ToList())
                    game.ReselectTargetAtRandom(stacked.Id, anew.NotYouOrYours == true ? ctx.Controller : null);
                return ctx;
            }

            case ReselectTargetAtRandom:
                foreach (var stacked in ctx.Binds.GetValueOrDefault(Game.ActivatedAbilityBinding) ?? [])
                    if (stacked.Ability is { } stackId)
                        game.ReselectTargetAtRandom(stackId);
                return ctx;

            // "Restart the game, leaving in exile …": what's left there, as it is in the new game, is what "those cards" reads next.
            case RestartGame restart:
            {
                var kept = restart.LeaveInExile is { } leave ? Resolver.Objects(leave, ctx) : [];
                var left = game.RestartGame(ctx.Controller, kept.ToList());
                return ctx with { Affected = left, Last = left };
            }

            // "Choose from among them a card with flying, a card with first strike, and so on", "for each different power among creatures,
            // choose a creature with that power": the same one may be chosen for more than one keyword.
            case ChooseForEach each:
            {
                var among = Resolver.Objects(each.Among, ctx).Select(state.Object).Where(x => x is not null).ToList();
                var groups = each.Keywords is { Count: > 0 } keywords
                    ? keywords.Select(k => (Name: k, Of: among.Where(x => Characteristics.Of(state, x).HasKeyword(k)).ToList()))
                    : among.GroupBy(x => Filters.CharacteristicValue(each.Characteristic, x, Characteristics.Of(state, x))).OrderBy(x => x.Key).Select(x => (Name: $"{each.Characteristic} {x.Key}", Of: x.ToList()));
                var picked = ImmutableList<TargetRef>.Empty;
                foreach (var (name, of) in groups.Where(x => x.Of.Count > 0).ToList())
                {
                    var offered = of.Select(x => TargetRef.Of(x.Id)).ToImmutableList();
                    var pick = offered.Count == 1 ? offered[0]
                        : game.Decide(new ChooseTargets(ctx.Controller, $"Choose one with {name}", offered, 1, 1, ctx.Source)).Targets?.FirstOrDefault(offered.Contains) ?? offered[0];
                    if (!picked.Contains(pick))
                        picked = picked.Add(pick);
                }
                ctx.Binds["#chosen"] = picked;
                ctx.Binds["#unchosen"] = among.Select(x => TargetRef.Of(x.Id)).Except(picked).ToImmutableList();
                return ctx with { Chosen = picked };
            }

            case ExileAllButChosenColors:
            {
                Dictionary<PlayerId, Color> chosen = [];
                foreach (var player in state.TurnOrderFrom(state.ActivePlayer).ToList())
                {
                    var index = game.Decide(new ChooseOne(player, "Choose a color", Colors.All.Select(x => x.ToString()).ToImmutableList())).Index;
                    chosen[player] = Colors.All[Math.Clamp(index, 0, Colors.All.Length - 1)];
                    game.Emit(new ChoiceMade(player, "Choose a color", chosen[player].ToString()));
                }
                var gone = game.State.Battlefield.Where(x => Characteristics.Of(game.State, x).Colors is { Count: > 0 } colors && !(colors.Count == 1 && colors.Contains(chosen[x.Controller]))).Select(x => TargetRef.Of(x.Id)).ToImmutableList();
                foreach (var permanent in gone)
                    game.MoveToZone(permanent.Object.Value, Zone.Exile);
                return ctx with { Affected = gone, Last = gone };
            }

            case ExileFromGraveyardTotaling totaling:
                return Execute(new CollectEvidence(totaling.Total, totaling.Filter, totaling.Measure), ctx);

            // "Exile any number of cards from your graveyard with four or more card types among them": whichever they choose, made up
            // to four types where those fall short.
            case CollectEvidence { Measure: "CardTypes" } byType:
            {
                var available = Game.EvidenceCards(byType, ctx.Controller, ctx.Source, ctx).ToList();
                if (Game.EvidenceTotal(byType, available) < byType.Total)
                {
                    game.LastOptionalTaken = false;
                    return ctx with { Affected = [] };
                }
                var offered = available.Select(x => TargetRef.Of(x.Id)).ToImmutableList();
                var named = game.Decide(new ChooseTargets(ctx.Controller, $"Exile any number of cards with {byType.Total} or more card types among them", offered, 1, offered.Count))
                    .Targets?.Where(offered.Contains).Distinct().ToList() ?? [];
                var chosen = available.Where(x => named.Contains(TargetRef.Of(x.Id))).ToList();
                while (Game.EvidenceTotal(byType, chosen) < byType.Total)
                    chosen.Add(available.Except(chosen).MaxBy(x => Game.EvidenceTotal(byType, [.. chosen, x])));
                foreach (var card in chosen)
                    game.MoveToZone(card.Id, Zone.Exile);
                var gone = chosen.Select(x => TargetRef.Of(x.Id)).ToImmutableList();
                return ctx with { Affected = gone, Last = gone };
            }

            case CollectEvidence evidence:
            {
                List<TargetRef> exiled = [];
                foreach (var card in game.ChooseEvidence(evidence, ctx))
                {
                    game.MoveToZone(card.Id, Zone.Exile);
                    exiled.Add(TargetRef.Of(card.Id));
                    // "From among cards exiled with it" (Kylox's Voltstrider): the evidence it collected for its own ability.
                    if (ctx.Source is { } collector && state.Object(collector) is { Zone: Zone.Battlefield } holding && game.State.Object(card.Id) is { Zone: Zone.Exile } clue)
                        game.Emit(new ExiledWith(new ExileLink(collector, holding.ZoneChangeCount, clue.Id, clue.ZoneChangeCount, ctx.Acting, ctx.Controller)));
                }
                // "Whenever you collect evidence" (Evidence Examiner) is for evidence collected as a cost too (Kylox's Voltstrider).
                if (evidence.AsCost)
                    game.Emit(new KeywordActionTaken("CollectEvidence", ctx.Controller));
                return ctx with { Affected = exiled.ToImmutableList() };
            }

            case MustBeBlocked must when must.Duration is null or ThisTurn or UntilPhase { Phase.Phase: "EndOfTurn" }:
            {
                foreach (var attacker in must.Objects is Self ? (ctx.Source is { } own ? [own] : []) : Resolver.Objects(must.Objects, ctx))
                    game.Emit(new BlockRequired(new BlockRequirement(null, attacker, state.Turn) { Combat = ThisCombat(must.Duration, state) }));
                return ctx;
            }

            // Tribute: an opponent of the controller's choice may put the counters on it as it enters; the answer is recorded for "if tribute wasn't paid".
            case TributeChoice tribute when ctx.Source is { } tributed && state.Object(tributed) is { } entering:
            {
                var opponents = state.OpponentsOf(ctx.Controller).ToList();
                if (opponents.Count == 0)
                    return ctx;
                var asked = opponents.Count == 1 ? opponents[0] : opponents[Math.Clamp(game.Decide(new ChooseOne(ctx.Controller, "Tribute: choose an opponent", opponents.Select(x => state.Player(x).Name).ToImmutableList())).Index, 0, opponents.Count - 1)];
                var paid = game.Decide(new YesNo(asked, $"Pay tribute: put {tribute.Amount} +1/+1 counters on {entering.Card.Name}?")).Yes;
                if (paid)
                    game.Emit(new CountersChanged(tributed, "+1/+1", tribute.Amount, asked));
                game.Emit(new ChoiceRecorded(tributed, "Tribute", paid ? "Paid" : "NotPaid"));
                return ctx;
            }

            // "Exile Kaya haunting target creature for as long as that creature remains on the battlefield."
            case ExileHaunting spirit:
            {
                if (ctx.Source is not { } ghost || state.Object(ghost) is not { Zone: Zone.Battlefield }
                    || Resolver.Objects(spirit.Creature, ctx).Select(x => state.Object(x)).FirstOrDefault(x => x is { Zone: Zone.Battlefield }) is not { } host)
                    return ctx;
                game.MoveToZone(ghost, Zone.Exile);
                if (game.State.Object(ghost) is { Zone: Zone.Exile } exiledGhost)
                {
                    game.Emit(new ChoiceRecorded(ghost, "Haunting", $"{host.Id.Value}:{host.ZoneChangeCount}"));
                    game.Emit(new LinkedExileCreated(new LinkedExile(host.Id, host.ZoneChangeCount, [(ghost, exiledGhost.ZoneChangeCount)])));
                }
                return ctx;
            }

            // Haunt: the card leaves the graveyard for exile, and remembers the creature it haunts.
            case HauntCreature haunt:
            {
                if (ctx.Source is not { } haunter || state.Object(haunter) is not { Zone: Zone.Graveyard })
                    return ctx;
                if (Resolver.Objects(haunt.Target, ctx).Select(x => state.Object(x)).FirstOrDefault(x => x is { Zone: Zone.Battlefield }) is not { } haunted)
                    return ctx;
                game.MoveToZone(haunter, Zone.Exile);
                if (game.State.Object(haunter) is { Zone: Zone.Exile })
                    game.Emit(new ChoiceRecorded(haunter, "Haunting", $"{haunted.Id.Value}:{haunted.ZoneChangeCount}"));
                return ctx;
            }

            case NinjutsuEnter when ctx.Source is { } ninja && state.Object(ninja) is { Zone: Zone.Hand }:
            {
                // It attacks what the unblocked creature returned for the cost was attacking (702.49c): that player,
                // planeswalker or battle, as the creature last was on the battlefield.
                var returned = ctx.Bindings?.TryGetValue("#cost", out var paid) == true
                    ? paid.Where(x => x.IsObject).Select(x => state.LastKnownOf(x.Object.Value)).FirstOrDefault(x => x is { Attacking: true })
                    : null;
                game.MoveToZone(ninja, Zone.Battlefield, ctx.Controller, tapped: true);
                if (game.State.Object(ninja) is { Zone: Zone.Battlefield })
                    game.Emit(new EnteredAttacking(ninja, returned?.AttackTarget));
                return ctx;
            }
            // A second activation from the same card, which a first already put onto the battlefield: it does nothing, and the log
            // says so rather than "effect not interpreted" (Moon-Circuit Hacker).
            case NinjutsuEnter when ctx.Source is { } gone:
                game.Emit(new Note($"{(state.Object(gone) ?? state.LastKnownOf(gone))?.Card.Name ?? "The card"} is no longer in hand, so its ninjutsu does nothing"));
                return ctx;

            case ZombieCopyOfThis zombie when ctx.Source is { } embalmed && state.Object(embalmed) is { } card:
            {
                var copy = card.Card with
                {
                    ManaCost = ManaCost.Free,
                    Colors = [MTGEngine.Core.Colors.OfName(zombie.Color).Value],
                    Subtypes = card.Card.Subtypes.Add("Zombie"),
                    Power = zombie.Size ?? card.Card.Power,
                    Toughness = zombie.Size ?? card.Card.Toughness,
                };
                var token = game.CreateCopyToken(copy, ctx.Controller, castWith: zombie.Size is null ? ["Embalmed"] : null);
                return ctx with { Affected = [TargetRef.Of(token)], Last = [TargetRef.Of(token)] };
            }

            // "This turn, each creature you control enters with an additional +1/+1 counter on it": an entry replacement its source has for that long.
            // ("Until your next turn, … each creature you control enters with …" likewise, through the turn before it.)
            case EntersBattlefield { Duration: ThisTurn or UntilPhase { Phase.Phase: "EndOfTurn" } or UntilPhase { Phase: { Phase: "Turn", Next: true } } } lasting when ctx.Source is { } replacer && state.Object(replacer) is { Zone: Zone.Battlefield }:
                game.Emit(new TemporaryEffectAdded(new TemporaryEffect(replacer, 0, 0, [], UntilTurn(lasting.Duration, state, ctx.Controller) is { } through and >= 0 ? through : state.Turn, Abilities: [new ReplacementAbility(lasting with { Duration = null })])));
                return ctx;

            // "Permanents enter tapped this turn" from a spell: its card holds the replacement for the turn, wherever it goes (Game.EntryReplacements).
            // ("The next time one or more creatures or planeswalkers enter this turn, they enter as copies of the chosen creature": what
            // the spell chose is fixed now, Pinned.)
            // ("Until your next turn, creatures your opponents control enter tapped" (Cone of Cold) likewise, until that turn begins.)
            case EntersBattlefield { Duration: ThisTurn or UntilPhase { Phase.Phase: "EndOfTurn" } or UntilPhase { Phase: { Phase: "Turn", Next: true, Whose: null or PlayerSelector { Kind: PlayerKind.You } } }, Objects: ObjectSelector or Union } lasting when ctx.Source is { } spellHolding:
                game.Emit(new TemporaryEffectAdded(new TemporaryEffect(spellHolding, 0, 0, [], UntilTurn(lasting.Duration, state, ctx.Controller) is { } heldThrough and >= 0 ? heldThrough : state.Turn, Abilities: [new ReplacementAbility(Pinned(lasting with { Duration = null }, ctx))], WhileController: ctx.Controller, Standing: true)));
                return ctx;

            // "If a creature enters this way, it enters with an additional +1/+1 counter on it": a step after the move, so the
            // counters go on the permanent that just entered.
            case EntersBattlefield { Duration: null, States: null or { Count: 0 }, With: { Count: > 0 } with } entered
                when entered.Objects is not (null or Self) || entered.Objects is Self && ctx.Source is { } cast && state.Object(cast) is { Zone: Zone.Stack }:
            {
                // "When you cast a bolas planeswalker spell, … that planeswalker enters with an additional loyalty counter on it": a
                // spell still on the stack carries the counters to the permanent it becomes.
                // ("When you cast this spell, each player sacrifices x creatures. This creature enters with two +1/+1 counters on it
                // for each creature sacrificed this way" (Gluttonous Hellkite): how many is known now, and not once it enters.)
                var known = with.Select(x => x is PutCounters { Counters: { Count: { } many and not Fixed } counted } put && Quantities.Evaluate(many, ctx) is { } now
                    ? put with { Counters = counted with { Count = new Fixed(now) } } : x).ToImmutableList();
                foreach (var spell in (entered.Objects is Self ? [ctx.Source.Value] : Resolver.Objects(entered.Objects, ctx)).Select(state.Object).Where(x => x is { Zone: Zone.Stack }).ToList())
                    game.Emit(new EntryRiderAdded(new EntryRider(spell.Id, spell.ZoneChangeCount, known)));
                foreach (var id in Resolver.Objects(entered.Objects, ctx).Where(x => state.Object(x) is { Zone: Zone.Battlefield, EnteredThisTurn: true }).ToList())
                    foreach (var step in with)
                        Execute(step, ctx with { Source = id, Last = [TargetRef.Of(id)] });
                return ctx;
            }

            case ExileForLater:
                if (ctx.Source is { } warped)
                    game.ExileForLater(warped);
                return ctx;

            // Suspend's triggers resolving (Game.SuspendTriggers): "remove a time counter from it", "you may cast it without paying its mana cost".
            case SuspendTimeCounterOff tick:
                if (ctx.Source is { } ticking)
                    game.RemoveSuspendTimeCounter(ticking, tick.ZoneChanges);
                return ctx;

            case CastSuspendedCard last:
                if (ctx.Source is { } suspended)
                    game.CastSuspended(suspended, ctx.Controller, last.ZoneChanges);
                return ctx;

            // A Siege's defeat trigger resolving (Game.BattleTriggers): "exile it, then you may cast it transformed".
            case CastDefeatedSiege defeated:
                if (ctx.Source is { } siege)
                    game.CastDefeated(siege, ctx.Controller, defeated.ZoneChanges);
                return ctx;

            // Madness trigger resolving (702.35a): offer to cast the exiled card for its madness cost, else put it into the graveyard.
            case MadnessTrigger madness:
                game.ResolveMadness(madness.Card, madness.Player, madness.ZoneChanges, madness.Cost);
                return ctx;

            case GrantUntilEndOfTurn granted:
            {
                foreach (var id in Resolver.Objects(granted.Objects, ctx).Where(id => id != ctx.Source))
                    game.Emit(new TemporaryEffectAdded(Hold(new TemporaryEffect(id, 0, 0, [], state.Turn, Abilities: granted.Abilities.ToImmutableList()), effect, ctx)));
                return ctx;
            }

            case GrantAbility grant:
            {
                var objects = grant.Objects is null ? (ctx.Source is { } s ? [s] : []) : Resolver.Objects(grant.Objects, ctx);
                // "That creature gains 'whenever this creature deals combat damage to a player, copy the exiled card …'" (Massimo): the card
                // exiled just now, kept with the creature as one exiled with it.
                var exiledNow = MTGRulesIR.Lowering.NodeWalker.Nodes(grant.Ability).OfType<Reference>().Where(r => r is { Binding: { }, Text: "the exiled card" }).Select(r => r.Binding).Distinct()
                    .SelectMany(b => ctx.Binds.GetValueOrDefault(b) ?? []).Where(t => t.IsObject).Select(t => state.Object(t.Object.Value)).Where(o => o is { Zone: Zone.Exile }).ToList();
                if (exiledNow.Count > 0)
                {
                    foreach (var id in objects)
                        foreach (var kept in exiledNow)
                            game.Emit(new ExiledWith(new ExileLink(id, state.Object(id).ZoneChangeCount, kept.Id, kept.ZoneChangeCount)));
                    var withIt = new ObjectSelector(Quantifier.Those, new ObjectFilter(Kinds: [new Term(nameof(ObjectKind.Card), nameof(ObjectKind))], With: [new Related(Relation.ExiledWith, new Self())]));
                    grant = grant with { Ability = (Ability)MTGRulesIR.Lowering.SelfReferenceRepair.Rewrite(grant.Ability, node => node is Reference { Binding: { }, Text: "the exiled card" } ? withIt : node) };
                }
                foreach (var id in objects)
                    game.Emit(new TemporaryEffectAdded(Hold(Given(grant, id, null, ctx), effect, ctx)));
                return ctx;
            }

            // "Note a creature type … When you next cast a creature spell of that type this turn": the type as it is now, whatever is noted next.
            case Delayed { When: SpellCastEvent { NextThisTurn: true, Spell: ObjectSelector { Filter: { With: { } ofType } typedSpell } spellOf } awaited } typedNow
                when ofType.OfType<OfChosen>().FirstOrDefault(x => x is { Characteristic: "OfTheChosenType" or "OfThatType", Negated: false }) is { } thatType
                    && ctx.Source is { } typist && (state.Object(typist) ?? state.LastKnownOf(typist))?.Chosen("CreatureType") is { Length: > 0 } typeNow:
                return Execute(typedNow with { When = awaited with { Spell = spellOf with { Filter = typedSpell with
                {
                    With = ofType.Where(x => !ReferenceEquals(x, thatType)).ToList(),
                    Qualifiers = [.. typedSpell.Qualifiers ?? [], new Qualifier(typeNow, Vocabulary: "CreatureType")],
                } } } }, ctx);

            // "At the beginning of their next upkeep", "… that player's next end step": the step of the player meant now, who is also
            // "that player" in what is done then.
            case Delayed { When: PhaseEvent { At: { Whose: Reference or PlayerSelector { Kind: PlayerKind.OwnerOf, Of: Reference } } theirs } inTheirs } own:
            {
                if (Resolver.Players(theirs.Whose, ctx) is not [var whose, ..])
                    return ctx;
                var their = new PinnedTargets([TargetRef.Of(whose)]);
                return Execute(own with
                {
                    When = inTheirs with { At = theirs with { Whose = their } },
                    Effect = (Effect)MTGRulesIR.Lowering.SelfReferenceRepair.Rewrite(own.Effect, node => node is Reference { Binding: null, Text: "that player" or "the player" } or PlayerSelector { Kind: PlayerKind.ThatPlayer, Binding: null } ? their : node),
                }, ctx);
            }

            // "Put up to four target basic land cards from a player's graveyard on top of their library. That player draws a card …" (Lodestone
            // Bauble) with none of them: a player is chosen all the same.
            case Delayed { Effect: Draw { Player: Reference { Binding: null, Text: "that player" } } draws } untold
                when ctx.TriggerSubject is null && ctx.Affected is { Count: 0 } && ctx.TargetsBySelector.Values.All(x => x.Count == 0):
            {
                var players = state.PlayersInGame.Select(TargetRef.Of).ToImmutableList();
                var drawer = game.Decide(new ChooseTargets(ctx.Controller, "Choose the player who draws the card", players, 1, 1, ctx.Source)).FirstOffered(players, TargetRef.Of(ctx.Controller));
                return Execute(untold with { Effect = draws with { Player = new PinnedTargets([drawer]) } }, ctx);
            }

            case Delayed delayed:
            {
                delayed = delayed with { When = DamagedThisWay.Fixed(delayed.When, ctx) };
                // "Take an extra turn after this one. At the beginning of that turn's end step, you lose the game" (Final Fortune): that turn's, and not this one's.
                var ofAddedTurn = delayed.When is PhaseEvent { At: { Phase: "EndStep", Whose: PlayerSelector { Kind: PlayerKind.ThatPlayer or PlayerKind.You } } }
                    && game.AddedTurn is { } addedTurn && addedTurn.Turn == state.Turn && addedTurn.Source == ctx.Source;
                if (ofAddedTurn && delayed.When is PhaseEvent { At: { Whose: PlayerSelector { Kind: PlayerKind.ThatPlayer } } } thatTurns)
                    delayed = delayed with { When = thatTurns with { At = thatTurns.At with { Whose = new PinnedTargets([TargetRef.Of(game.AddedTurn.Value.Player)]) } } };
                // "When that token leaves the battlefield": watch the tokens this ability just made. If a
                // replacement made more than one, the first to leave uses up the trigger (Ugin, the Ineffable).
                if (delayed.When is ObjectEvent { Subject: Reference { Text: "that token", Binding: null }
                        or ObjectSelector { Quantifier: Quantifier.Those, Filter.Kinds: null or [{ Value: "Token" }] }, Events: ["LeavesTheBattlefield"] } tokenLeaves)
                {
                    var tokens = (ctx.Affected ?? ctx.Last ?? []).Where(t => t.Object is { } id && state.Object(id) is { IsToken: true, Zone: Zone.Battlefield }).ToImmutableList();
                    if (tokens.Count > 0)
                    {
                        var bindings = MTGRulesIR.Lowering.NodeWalker.Nodes(delayed.Effect).OfType<Reference>()
                            // (What the trigger was about has no binding of its own: "return the exiled card", Hofri Ghostforge.)
                            .Where(x => x.Binding is not null).DistinctBy(x => x.Binding)
                            .Select(x => (x.Binding, Found: ctx.Binds.TryGetValue(x.Binding, out var held) ? held : Resolver.Objects(x, ctx).Select(TargetRef.Of).ToImmutableList()))
                            .Where(x => x.Found.Count > 0).ToImmutableDictionary(x => x.Binding, x => x.Found);
                        var watch = tokenLeaves with { Subject = new Reference(null, "that token") };
                        game.Emit(new DelayedTriggerCreated(new DelayedTrigger(state.NextDelayedId, watch, delayed.Effect, ctx.Controller,
                            ctx.Source, null, null, Subjects: tokens, Bindings: bindings)));
                    }
                    return ctx;
                }
                // "When you next cast an instant or sorcery spell this turn": gone with the turn if none is cast.
                // "When you next cast an instant spell, cast a sorcery spell, or activate a loyalty ability this turn": likewise.
                // ("Scry 3 at the beginning of your first upkeep", said before the game's first turn: whichever turn that is.)
                var expires = delayed.When is ObjectEvent { Only: "ThisTurn" or "ThisCombat" } or CombatEncounterEvent || delayed.When is PhaseEvent { At: { Next: false } or { LaterTurn: false } } && state.Turn > 0 || delayed.When is SpellCastEvent { NextThisTurn: true } or PlayerAction { NextThisTurn: true } or PlayerEvent { Timing: MTGRulesIR.Lowering.SetUpLater.Next }
                    || delayed.When is EitherEvent { Events: var either } && either.Any(x => x is SpellCastEvent { NextThisTurn: true }) ? state.Turn : (int?)null;
                // What the trigger is about: what its effect names by a binding, else what was just affected, else what set it off.
                // "Exile up to one target creature. return that card at the beginning of the next end step" with nothing exiled sets up nothing.
                // ("When each opponent casts their first spell of the game, counter that spell" (Chancellor of the Annex): "that
                // spell" is bound by the event when it happens, not by anything now.)
                var boundByEvent = MTGRulesIR.Lowering.NodeWalker.Nodes(delayed.When).OfType<ObjectSelector>().Where(x => x.Quantifier != Quantifier.Target).Select(x => x.Binding).Where(b => b is not null).ToHashSet();
                var named = MTGRulesIR.Lowering.NodeWalker.Nodes(delayed.Effect).OfType<Reference>().Select(r => r.Binding).Where(b => b is not null && !boundByEvent.Contains(b)).Distinct().ToList();
                // (Nor what it will target once it triggers: "target creature you control deals damage equal to its power", Feral Encounter.)
                if (delayed.TargetsThen == true)
                    named.RemoveAll(b => !ctx.Binds.ContainsKey(b) && MTGRulesIR.Lowering.NodeWalker.Nodes(delayed.Effect).Any(x => x is ObjectSelector { Quantifier: Quantifier.Target } aimed && aimed.Binding == b));
                var bound = named.Select(b => ctx.Binds.TryGetValue(b, out var found) ? found : null).FirstOrDefault(x => x is { Count: > 0 });
                // "When that creature dies this turn": what the trigger itself names comes first; named but not chosen
                // (an illegal target, "up to one" with none), it sets up nothing.
                if (delayed.When is ObjectEvent { Subject: Reference { Binding: { } whenBinding } } && ctx.Binds.TryGetValue(whenBinding, out var whenBound))
                {
                    if (whenBound.Count == 0)
                        return ctx;
                    bound = whenBound;
                }
                // "When target creature is put into your graveyard this turn, return that card" (Saffi Eriksdotter): the target alone is watched, and no other creature.
                else if (delayed.When is ObjectEvent { Subject: ObjectSelector { Quantifier: Quantifier.Target } aimedAt })
                {
                    if (Resolver.Chosen(aimedAt, aimedAt.Binding, ctx) is not { Count: > 0 } aimed)
                        return ctx;
                    bound = aimed;
                }
                var acted = (ctx.Affected ?? ctx.Last)?.Where(x => x.IsObject).ToImmutableList();
                if (named.Count > 0 && bound is null && acted is null or { Count: 0 })
                    return ctx;
                // "You may put a planeswalker card from your hand onto the battlefield. Sacrifice it at the beginning of the next
                // end step" (Planebound Accomplice) with nothing put: there is no "it", least of all the one whose ability this is.
                if (named.Count == 0 && acted is { Count: 0 } && ctx.Affected is not null && ctx.TriggerSubject is null && !game.LastOptionalTaken
                    && delayed is { When: PhaseEvent, Effect: Sacrifice { Objects: Reference { Binding: null, Text: "it" } } })
                    return ctx;
                // "Exile {this}. Return it … at the beginning of the next end step" (Ghost Council of Orzhova) of one that died in response: not exiled, it stays there.
                // Nor is one that something else had exiled by then returned (Aetherling).
                if (acted is { Count: 0 } && ctx.Affected is not null && delayed is { When: PhaseEvent, Effect: ChangeZone { Objects: Self, To.Zone: nameof(Zone.Battlefield) } }
                    && ctx.Source is not null)
                    return ctx;
                var subject = bound?.FirstOrDefault() ?? acted?.FirstOrDefault() ?? ctx.TriggerSubject ?? ctx.Last?.FirstOrDefault();
                // The return applies only to the same Undiscovered Paradise that made mana.
                if (delayed is { When: PhaseEvent { At: { Phase: "UntapStep", Next: true } }, Effect: ChangeZone { Objects: Self } } && ctx.Source is { } untapSource)
                    subject = TargetRef.Of(untapSource);
                var later = delayed.Effect;
                // "Whenever a player casts a spell, they may pay {1}. If the player does, they draw a card at the beginning of the next end
                // step" (Horn of Plenty): the player who paid, who is all that was acted on; not whoever controls the spell by then.
                if (delayed.When is PhaseEvent && bound is null && ctx.TriggerSubject is { IsObject: true } && ctx.Last is [{ IsPlayer: true } paying])
                    later = (Effect)MTGRulesIR.Lowering.SelfReferenceRepair.Rewrite(later, node => node is Reference { Binding: null, Text: "they" } ? new PinnedTargets([paying]) : node);
                // "Return that card … if Shirei is still on the battlefield": this one, not one that left and came back (400.7).
                if (ctx.Source is { } still && state.Object(still) is { } stillHere && MTGRulesIR.Lowering.NodeWalker.Nodes(later).Any(x => x is IsInZone { Object: Self, Place.Zone: nameof(Zone.Battlefield) }))
                    later = (Effect)MTGRulesIR.Lowering.SelfReferenceRepair.Rewrite(later, node => node is IsInZone { Object: Self, Place.Zone: nameof(Zone.Battlefield) } place ? place with { Object = new PinnedObjects([still], [stillHere.ZoneChangeCount]) } : node);
                // "Return it to the battlefield when that token dies" (Tatsumasa, the Dragon's Fang), "when that creature leaves the battlefield,
                // return this card from exile" (Lucius): the card exiled now, not one that has left exile since.
                if (delayed.When is ObjectEvent && ctx.Source is { } exiledSelf && state.Object(exiledSelf) is { Zone: Zone.Exile } whileExiled)
                    later = (Effect)MTGRulesIR.Lowering.SelfReferenceRepair.Rewrite(later, node => node is ChangeZone { Objects: Self, To.Zone: nameof(Zone.Battlefield) } back
                        ? back with { Objects = new PinnedObjects([exiledSelf], [whileExiled.ZoneChangeCount]) } : node);
                // "That player puts this card from its owner's graveyard onto the battlefield … at the beginning of the next end step"
                // (Endless Whispers): about this card, as it is now.
                if (delayed.When is PhaseEvent && subject is null or { IsObject: false } && ctx.Source is { } returning && state.Object(returning) is { Zone: Zone.Graveyard }
                    && MTGRulesIR.Lowering.NodeWalker.Nodes(later) is var laterNodes && laterNodes.Any(x => x is ChangeZone { Objects: Self }) && !laterNodes.Any(x => x is Reference or PlayerSelector { Kind: PlayerKind.ThatPlayer }))
                    subject = TargetRef.Of(returning);
                // "If you do, draw two cards at the beginning of the next turn's upkeep": not done, nothing is set up; done, the
                // trigger just draws.
                if (later is Conditional { If: OutcomeCondition { Result: "Did" }, Then: { } then, Else: null })
                {
                    if (!game.LastOptionalTaken)
                        return ctx;
                    later = then;
                }
                // "At the beginning of your next main phase this turn, you add an amount of {c} equal to the amount of mana that player
                // lost this way": the amount as it is now.
                if (MTGRulesIR.Lowering.NodeWalker.Nodes(later).Any(x => x is AmountThisWay { Kind: "ManaLost" }))
                    later = (Effect)MTGRulesIR.Lowering.SelfReferenceRepair.Rewrite(later, node => node is AmountThisWay { Kind: "ManaLost" } ? new Fixed(ctx.LastAmount) : node);
                // "Counter target spell. At the beginning of your next main phase, add an amount of {C} equal to that spell's mana value" (Mana Drain):
                // as it is on the stack, its x as chosen, whether it was countered or can't be and will have resolved by then. "The amount of mana spent to
                // cast that spell" (Mana Sculpt) likewise.
                if (delayed.When is PhaseEvent && subject is { IsObject: true } && subject.Value.Object.Value is var drained
                    && (state.Object(drained) is { Zone: Zone.Stack } uncountered ? uncountered : game.State.LastOnStackOf(drained)) is { } spellItIs
                    && MTGRulesIR.Lowering.NodeWalker.Nodes(later).Any(x => OfThatSpell(x) || SpentOnIt(x)))
                {
                    later = (Effect)MTGRulesIR.Lowering.SelfReferenceRepair.Rewrite(later, node => OfThatSpell(node) ? new Fixed(spellItIs.ManaValue) : SpentOnIt(node) ? new Fixed(spellItIs.SpentToCast?.Total ?? 0) : node);
                    // (Fixed as a number, it's about the spell no more, and doesn't go as that resolves.)
                    if (!MTGRulesIR.Lowering.NodeWalker.Nodes(later).OfType<Reference>().Any())
                        subject = null;
                }
                static bool OfThatSpell(IrNode node) => node is CharacteristicOf { Characteristic: "ManaValue", Of: Reference { Binding: null, Text: "ThatSpell" or "that spell" } };
                static bool SpentOnIt(IrNode node) => node is AmountOfManaSpent { Kind: null, From: null, For: Reference { Text: "that spell" } };
                // "Return that card and the sacrificed card to the battlefield … at the beginning of your next upkeep" (Rescue from the Underworld): the one sacrificed for this spell.
                if (MTGRulesIR.Lowering.NodeWalker.Nodes(later).Any(OfTheSacrifice))
                {
                    // (Both as they are now: one that leaves the graveyard and comes back to it is another card.)
                    PinnedObjects AsTheyAre(Selector named) => Resolver.Objects(named, ctx) is var these ? new(these, these.Select(x => state.Object(x)?.ZoneChangeCount ?? -1).ToImmutableList()) : null;
                    later = (Effect)MTGRulesIR.Lowering.SelfReferenceRepair.Rewrite(later, node => OfTheSacrifice(node) || node is Union { Members: { } together } && together.Any(x => OfTheSacrifice(x) || x is PinnedObjects) ? AsTheyAre((Selector)node) : node);
                    // (Pinned, it's about none of them: the other still returns where the one it would be about has moved.)
                    if (!MTGRulesIR.Lowering.NodeWalker.Nodes(later).OfType<Reference>().Any())
                        subject = null;
                }
                // "Whenever a creature attacks this turn, it gets +1/+0 for each creature card put into your graveyard this way" (Song of Blood): as many as there were.
                // (Fixed as a number, it's about none of them, and doesn't go when they do.)
                if (MTGRulesIR.Lowering.NodeWalker.Nodes(later).Any(ReturnedThisWay))
                    subject = null;
                later = AsManyAsWerePut(later, ctx);
                // "When you next cast an instant or sorcery spell this turn, copy that spell x times" (Storm King's Thunder): the x of the spell
                // that said so, which the trigger can't ask of it any more. (Not one the text defines, nor the x of a spell yet to be cast.)
                if (ctx.Source is { } saying && state.Object(saying) is { Zone: Zone.Stack, Card.ManaCost.X: > 0 } && !MTGRulesIR.Lowering.NodeWalker.Nodes(later).Any(x => x is LetVariable)
                    && MTGRulesIR.Lowering.NodeWalker.Nodes(later).Any(x => x is Variable { Name: "X" or "x" }))
                    later = (Effect)MTGRulesIR.Lowering.SelfReferenceRepair.Rewrite(later, node => node is Variable { Name: "X" or "x" } ? new Fixed(ctx.X) : node);
                // "Target player draws a card at the beginning of the next turn's upkeep": the player targeted now is the
                // one the trigger is about then ("that player"); with no target, nothing is set up.
                if (MTGRulesIR.Lowering.NodeWalker.Nodes(later).OfType<PlayerSelector>().FirstOrDefault(x => x.Kind is PlayerKind.TargetPlayer or PlayerKind.TargetOpponent) is { } targeted)
                {
                    if (Resolver.Players(targeted, ctx) is not [var chosen, ..])
                        return ctx;
                    later = (Effect)MTGRulesIR.Lowering.SelfReferenceRepair.Rewrite(later, node => node is PlayerSelector same && same == targeted ? new Reference(null, "that player") : node);
                    subject = TargetRef.Of(chosen);
                }
                // "For each +1/+1 counter you put on a creature this way, remove a +1/+1 counter from that creature at the
                // beginning of the next cleanup step" (Bounty of the Hunt): one delayed trigger per recipient with its own count.
                if (delayed.Effect is RemoveCounters { Objects: Reference or ObjectSelector { Quantifier: Quantifier.Those }, Counters.Count: Special { Kind: "ThatMany" } } removeEach
                    && ctx.DistributedCounts is { Count: > 0 } distributed)
                {
                    foreach (var (id, count) in distributed.Where(x => x.Value > 0))
                    {
                        var perTarget = removeEach with { Objects = new Reference(null, "it"), Counters = removeEach.Counters with { Count = new Fixed(count) } };
                        // (Numbered from the state as it is now: with one number between them, the first to trigger or lapse took the others along, Shambling Swarm.)
                        game.Emit(new DelayedTriggerCreated(new DelayedTrigger(game.State.NextDelayedId, delayed.When, perTarget, ctx.Controller, ctx.Source, TargetRef.Of(id), expires)));
                    }
                    return ctx;
                }
                // "Exile each creature that crewed it this turn. Return them … at the beginning of the next end step": "those" is all of them.
                // "Target opponent chooses any number of creatures they control. During that player's next turn, the chosen creatures …": carry ctx.Chosen even when 0 or 1.
                // "Exile the top x cards … at the beginning of your next end step, … for each of those cards that are still exiled": a
                // binding of several is all of them, not the first.
                var all = bound is { Count: > 1 } && named.Count > 0 ? bound
                    : bound is null && acted is { Count: > 1 } && MTGRulesIR.Lowering.NodeWalker.Nodes(later).Any(x => x is ObjectSelector { Quantifier: Quantifier.Those }
                        // "Create two 3/1 red elemental creature tokens with haste. Exile them at the beginning of the next end step"
                        // (Chandra, Flamecaller): "them" is both, not the first.
                        or Reference { Binding: null, Text: "them" or "they" or "those tokens" or "those creatures" or "those cards" or "those permanents" }) ? acted
                    // ("An opponent chooses target creature they control. Create a token that's a copy of that creature. … Exile the token …"
                    // (Echo Chamber): the token made, not the creature chosen.)
                    : ctx.Chosen is not null && MTGRulesIR.Lowering.NodeWalker.Nodes(later).Any(x => x is ObjectSelector { Quantifier: Quantifier.Those } chosenOnes && chosenOnes.Filter?.Kinds?.Any(k => k.Value == "Token") != true
                        || x is Qualifier { Vocabulary: "Provenance", Quality: "Chosen" }) ? ctx.Chosen
                    : null;
                // "There's an additional combat phase …. At the beginning of that combat": the combat this effect added, not merely the next.
                int? atCombat = delayed.When is PhaseEvent { At: { Phase: "CombatPhase" or "Combat", Part: "Beginning", Next: true } } && game.AddedCombat is { } addedCombat
                    && addedCombat.Turn == state.Turn && addedCombat.Source == ctx.Source ? addedCombat.Combat
                    // "Whenever this creature blocks or becomes blocked by a creature this combat": this one alone.
                    : delayed.When is CombatEncounterEvent ? Game.CombatsBegun(state) : null;
                // … and the binding that named them names all of them then too; an effect naming two bindings ("destroy the other
                // creature …, put a +1/+1 counter on the first creature") keeps each.
                var carried = bound is { Count: > 1 } || named.Count > 1 ? named.Where(b => ctx.Binds.TryGetValue(b, out var held) && held.Count > 0).ToImmutableDictionary(b => b, b => ctx.Binds[b]) : null;
                // "At the beginning of the next end step, return that card …. If you do, return the other cards exiled this way"
                // (Flickerform): what was done this way before the trigger was set up.
                foreach (var way in MTGRulesIR.Lowering.NodeWalker.Nodes(later).OfType<Qualifier>().Where(x => x is { Vocabulary: "AffectedThisWay", Negated: false }).Select(x => ThisWayKey(x.Quality)).Distinct())
                    if (ctx.Binds.TryGetValue(way, out var doneThisWay) && doneThisWay.Count > 0)
                        carried = (carried ?? ImmutableDictionary<string, ImmutableList<TargetRef>>.Empty).SetItem(way, doneThisWay);
                game.Emit(new DelayedTriggerCreated(new DelayedTrigger(state.NextDelayedId, delayed.When, later, ctx.Controller, ctx.Source, subject, atCombat is null ? expires : state.Turn, Repeats: delayed.When is CombatEncounterEvent, Subjects: all, AtCombat: atCombat,
                    Bindings: carried is { Count: > 0 } ? carried : null) { NotInTurn = ofAddedTurn || delayed.When is PhaseEvent { At.LaterTurn: true } ? state.Turn : null }));
                return ctx;
            }

            // "Aura swap {2}{u}" (702.65a): exchange this Aura with an Aura card in your hand that could enchant its host.
            case AuraSwapEffect when ctx.Source is { } auraId && state.Object(auraId) is { Zone: Zone.Battlefield, AttachedTo: { } hostId } aura && state.Object(hostId) is { Zone: Zone.Battlefield } host:
            {
                var inHand = state.InZone(Zone.Hand, ctx.Controller).Where(x => x.Card.IsAura && game.CouldEnchant(x, host, ctx.Controller)).Select(x => TargetRef.Of(x.Id)).ToImmutableList();
                if (inHand.Count == 0)
                    return ctx;
                var chosen = game.Decide(new ChooseTargets(ctx.Controller, "Choose an Aura card from your hand to swap with", inHand, 0, 1)).Targets?.FirstOrDefault(inHand.Contains);
                if (chosen is { IsObject: true } picked)
                {
                    game.MoveToZone(auraId, Zone.Hand, aura.Owner);
                    game.MoveToZone(picked.Object.Value, Zone.Battlefield, ctx.Controller, attachTo: hostId);
                }
                return ctx;
            }

            case SearchLibrary search:
            {
                var searchers = search.Searcher is null ? [ctx.Controller] : Resolver.Players(search.Searcher, ctx);
                game.SearchedThisWay = false;
                // "Search that player's library …, then that player shuffles" (Mimeofacture): whose library it was, and not who controls what was
                // found in it by then.
                if (search is { Searcher: Reference whoseLibrary, Ending: Shuffle { Player: Reference whoShuffles } } && whoseLibrary == whoShuffles)
                    search = search with { Ending = new Shuffle(null) };
                // "Its controller may search their library": whether to is the searching player's to say ("search target player's library" is
                // searched by you: SearchLibrary.By).
                if (search.Optional && search.By is null && search.Searcher is not (null or PlayerSelector { Kind: PlayerKind.You }))
                {
                    searchers = searchers.Where(x => game.Decide(new YesNo(x, "Search your library?")).Yes).ToImmutableList();
                    if (searchers.Count == 0)
                        return ctx;
                }
                else if (search.Optional && !game.Decide(new YesNo(ctx.Controller, "Search your library?")).Yes)
                    return ctx;
                // "Players can't search libraries": nothing is looked for or found; whatever follows the search (a shuffle) still happens.
                // "… can't cause their controller to search their library": the effect's own controller, in a library of their own.
                // "Search that player's library": the player who searches isn't the library's owner.
                PlayerId? searchedBy = search.By is null ? null : Resolver.Players(search.By, ctx).FirstOrDefault(ctx.Controller);
                var searching = searchers.Where(x => game.CanSearchLibrary(searchedBy ?? x)
                    // (Ashiok, Dream Render: the controller's own search, however it's put; Field of Ruin's "each player searches"
                    // still found its Swamp.)
                    && !(x == ctx.Controller && searchedBy is null && game.Barred(x, Game.SearchOwnLibraryByOwnEffects))).ToImmutableList();
                // "Search your library and/or graveyard": with such a card in the graveyard, whether the library is searched (and shuffled) too is the searcher's to say.
                // ("Search your graveyard, hand, and/or library" (Mishra, Artificer Prodigy): the same, of one in hand too.)
                var graveyardOnly = search.Zones is not ("LibraryAndOrGraveyard" or "GraveyardHandAndOrLibrary") ? [] : searching.Where(x => InGraveyardToo(search, x, ctx)
                    && !game.Decide(new YesNo(searchedBy ?? x, search.Zones == "GraveyardHandAndOrLibrary" ? "Search your library too, and not only your graveyard and hand?" : "Search your library too, and not only your graveyard?")).Yes).ToImmutableHashSet();
                var throughLibrary = searching.Where(x => !graveyardOnly.Contains(x)).ToImmutableList();
                if (graveyardOnly.Count > 0)
                {
                    searchers = searchers.Where(x => !graveyardOnly.Contains(x)).ToImmutableList();
                    if (search.Ending is Shuffle)
                        search = search with { Ending = new Shuffle(null) };
                }
                game.SearchedThisWay = throughLibrary.Count > 0;
                foreach (var searcher in throughLibrary)
                    game.Emit(new LibrarySearched(searchedBy ?? searcher));
                game.SearchersThisWay = game.SearchersThisWay.Union(throughLibrary.Select(x => searchedBy ?? x));
                // "While you're searching your library, you may cast this card from your library."
                foreach (var searcher in throughLibrary.Where(x => searchedBy is null || searchedBy == x))
                    game.CastWhileSearching(searcher);
                List<TargetRef> found = [];
                Dictionary<PlayerId, List<TargetRef>> foundBy = [];
                // "Search your library for three cards and reveal them. Target opponent chooses one": "them" is what was found.
                Dictionary<string, List<TargetRef>> foundAs = [];
                foreach (var searcher in searching)
                    foreach (var wanted in (search.Wanted ?? []).SelectMany(w => w is Union { Conjunction: Connective.And, Members: { } parts } ? parts : [w]))
                    {
                        var alternatives = wanted is Union { Conjunction: Connective.Or or Connective.AndOr, Members: { } orParts }
                            ? orParts.OfType<ObjectSelector>().ToList()
                            : wanted is ObjectSelector single ? [single] : [];
                        if (alternatives.Count == 0)
                            continue;
                        var selector = alternatives[0];
                        var all = selector.Quantifier == Quantifier.All || selector.Count is Special { Kind: "All" };
                        // "Any number of cards with that name": as many as are there, the searcher choosing which.
                        var count = selector.Count is Special { Kind: "AnyNumber" } || all ? int.MaxValue : selector.Quantifier == Quantifier.Count ? Quantities.Evaluate(selector.Count, ctx) ?? 1 : 1;
                        // The zones are the searcher's; "search target player's library", "search its controller's graveyard, hand, and library" are searched by you.
                        var searched = search.Zones switch
                        {
                            "LibraryAndOrGraveyard" when graveyardOnly.Contains(searcher) => state.InZone(Zone.Graveyard, searcher),
                            "LibraryAndOrGraveyard" or "LibraryAndGraveyard" => state.InZone(Zone.Library, searcher).Concat(state.InZone(Zone.Graveyard, searcher)),
                            "LibraryGraveyardAndOrOutsideTheGame" => state.InZone(Zone.Library, searcher).Concat(state.InZone(Zone.Graveyard, searcher)).Concat(state.OutsideOf(searcher)),
                            "LibraryAndOrOutsideTheGame" => state.InZone(Zone.Library, searcher).Concat(state.OutsideOf(searcher)),
                            "HandAndOrLibrary" => state.InZone(Zone.Hand, searcher).Concat(state.InZone(Zone.Library, searcher)),
                            "GraveyardHandAndOrLibrary" when graveyardOnly.Contains(searcher) => state.InZone(Zone.Graveyard, searcher).Concat(state.InZone(Zone.Hand, searcher)),
                            "GraveyardHandAndLibrary" or "GraveyardHandAndOrLibrary" => state.InZone(Zone.Graveyard, searcher).Concat(state.InZone(Zone.Hand, searcher)).Concat(state.InZone(Zone.Library, searcher)),
                            _ => state.InZone(Zone.Library, searcher),
                        };
                        // (A token this resolution sacrificed is in the graveyard still, and no card: The Hunger Tide Rises.)
                        searched = searched.Where(x => !x.IsToken);
                        // "Target player searches their library for a basic land card" (Fertilid): theirs to choose.
                        var chooser = searchedBy ?? searcher;
                        // "You control your opponents while they're searching their libraries" (Opposition Agent).
                        var seeker = chooser;
                        if (game.WatchesSearches<ControlsOpponentsSearches>(seeker) is { } agent)
                            chooser = agent.Controller;
                        // "If an opponent would search a library, that player searches the top four cards of that library instead":
                        // the library's part of the search is its top cards; a search of part of a library is still a search (701.19).
                        if (game.SearchDepth(seeker) is { } depth)
                        {
                            var top = state.Player(searcher).Library.Take(depth).ToHashSet();
                            searched = searched.Where(x => x.Zone != Zone.Library || top.Contains(x.Id));
                        }
                        bool FitsAny(GameObject x) => alternatives.Any(alt =>
                            Characteristics.AsWhereItIs(() => Filters.Matches(state, (alt.Filter ?? new ObjectFilter()) with { Zone = null }, x with { Zone = Zone.Battlefield }, searcher, ctx.Source, ctx: ctx))
                            || Filters.Matches(state, alt.Filter, x, searcher, ctx.Source, ctx: ctx)
                            // "Search its owner's graveyard, hand, and library for all cards with the same name": a card where it is.
                            || x.Zone != Zone.Library && Filters.Matches(state, (alt.Filter ?? new ObjectFilter()) with { Zone = null }, x, searcher, ctx.Source, ctx: ctx)
                            // ... the targeted card among them, as it has its own name.
                            || alt.Filter?.With is { } with && with.OfType<SharesCharacteristic>().FirstOrDefault(p => p is { Characteristic: "Name", Negated: false }) is { } same
                                && Resolver.Objects(same.With, ctx).Contains(x.Id)
                                && (alt.Filter with { Zone = null, With = with.Where(p => p != same).ToList() }) is var others
                                && (Filters.Matches(state, others, x, searcher, ctx.Source, ctx: ctx) || Characteristics.AsWhereItIs(() => Filters.Matches(state, others, x with { Zone = Zone.Battlefield }, searcher, ctx.Source, ctx: ctx))));
                        // (Creature cards "with different powers", Threats Undetected: all of them, as which of two alike is the searcher's to say.)
                        // "A black card, a green card, and a blue card" (Lotuslight Dancers): a card found as one of them isn't there to be found as another.
                        var library = Filters.DistinctBy(searched.Where(x => !found.Contains(TargetRef.Of(x.Id)) && FitsAny(x)), all ? selector.Filter : Filters.AlikeToo(selector.Filter), state, x => x).Select(x => TargetRef.Of(x.Id)).ToImmutableList();
                        var take = Math.Min(count, Filters.DistinctBy(library, selector.Filter, state, x => state.Object(x.Object.Value)).Count());
                        if (take == 0)
                            continue;
                        // "For all cards with that name": every one found.
                        // "Search that player's library for that many cards": cards of no stated quality can't fail to be found (701.19b).
                        var plain = alternatives.Count == 1 && (selector.Filter is null || selector.Filter is { Qualifiers: null or { Count: 0 }, With: null or { Count: 0 }, Controller: null } && selector.Filter.Kinds is null or [] or [{ Value: nameof(ObjectKind.Card) }]);
                        var least = plain && !alternatives.Any(a => a.UpTo) && selector.Count is not (Bound or Special { Kind: "AnyNumber" }) ? take : 0;
                        var chosen = all ? library.ToList() : game.Decide(new ChooseTargets(chooser, "Search: choose cards", library, least, take) { Unlike = selector.Filter?.With?.Any(x => x is Distinct) == true ? selector.Filter : null }).Targets?.Where(library.Contains).Distinct().Take(take).ToList() ?? library.Take(take).ToList();
                        if (chosen.Count < least)
                            chosen.AddRange(library.Where(x => !chosen.Contains(x)).Take(least - chosen.Count));
                        // "For exactly two cards … that have different names. If you do" (Burning-Rune Demon): with fewer, none are found.
                        if (ExactlyUnlike(selector) is { } exactly && chosen.Count < exactly)
                            continue;
                        // "Up to two basic land cards that share a land type": the first chosen, and those that share one with it.
                        if (selector.Filter?.With?.OfType<ShareAspect>().FirstOrDefault() is { } alike && chosen.Count > 1)
                            chosen = chosen.Where((x, i) => i == 0 || Filters.SharesAspect(state, state.Object(chosen[0].Object.Value), state.Object(x.Object.Value), alike.Aspect)).ToList();
                        // "They exile each card they find. You may play those cards for as long as they remain exiled": nothing is left for the search's own effect.
                        if (chosen.Count > 0 && game.WatchesSearches<ExilesWhatOpponentsFind>(seeker) is { } taker)
                        {
                            foreach (var card in chosen)
                                game.MoveToZone(card.Object.Value, Zone.Exile);
                            var taken = chosen.Select(x => x.Object.Value).Where(x => game.State.Object(x) is { Zone: Zone.Exile }).ToImmutableList();
                            game.GrantPlay(new PlayCard(new PlayerSelector(PlayerKind.You), new Self()), taken, taker.Controller, ctx with { Controller = taker.Controller, Source = taker.Id }, indefinite: true);
                            game.AllowAnyMana(taken, taker.Controller);
                            continue;
                        }
                        // "Any number of creature cards with total mana value 6 or less" (Protean Hulk).
                        chosen = Filters.WithinTotal(state, selector.Filter, chosen, q => Quantities.Evaluate(q, ctx)).ToList();
                        found.AddRange(chosen);
                        if (selector.Binding is { } foundName)
                            (foundAs.TryGetValue(foundName, out var named) ? named : foundAs[foundName] = []).AddRange(chosen);
                        if (!foundBy.TryGetValue(searcher, out var theirs))
                            foundBy[searcher] = theirs = [];
                        theirs.AddRange(chosen);
                    }
                ctx = ctx with { Affected = found.ToImmutableList(), Last = found.Count > 0 ? found.ToImmutableList() : ctx.Last };
                // "… if you do, reveal those cards. an opponent chooses one of them": not done, there is only the shuffle.
                if (found.Count == 0 && search.Placement is not null && search.Wanted is [ObjectSelector only] && ExactlyUnlike(only) is not null)
                    return search.Ending is null ? ctx : Execute(search.Ending, ctx);
                // "Search your library for three cards and reveal them" (Intuition): what was found, shown to everyone.
                if (search.Reveal && found.Count > 0)
                    game.Emit(new Revealed(found.Where(x => x.IsObject).Select(x => x.Object.Value).ToImmutableList()));
                if (foundAs.Count > 0)
                {
                    var withFound = new Dictionary<string, ImmutableList<TargetRef>>(ctx.Bindings ?? []);
                    foreach (var (name, cards) in foundAs)
                        withFound[name] = cards.ToImmutableList();
                    ctx = ctx with { Bindings = withFound };
                }
                // "Its controller may search their library for a basic land card, put that card onto the battlefield": what another
                // player finds and puts onto the battlefield is under that player's control, each player's cards their own.
                if (search.Placement is not null && foundBy.Keys.Any(x => x != ctx.Controller)
                    && MTGRulesIR.Lowering.NodeWalker.Nodes(search.Placement).OfType<ChangeZone>().Any(x => x.To?.Zone == nameof(Zone.Battlefield) && x.UnderControlOf is null))
                    foreach (var (searcher, cards) in foundBy)
                    {
                        var put = cards.ToImmutableList();
                        Execute(search.Placement, ctx with { Controller = searcher, Acting = searcher, Affected = put, Last = put });
                    }
                // "Then shuffle and put that card on top": the found card goes onto the shuffled library, not into the shuffle.
                else if (search.Placement is not null && search.Ending is Shuffle
                    && MTGRulesIR.Lowering.NodeWalker.Nodes(search.Placement).OfType<ChangeZone>().Any(x => x.To?.Zone == nameof(Zone.Library)))
                {
                    // (Each searcher's own library: "each of them searches their library for a card, then shuffles and puts that card on top".)
                    if (search.Ending is Shuffle { Player: null })
                        foreach (var searcher in searchers)
                            game.Shuffle(searcher);
                    else
                        ctx = Execute(search.Ending, ctx);
                    ctx = Execute(search.Placement, ctx);
                    // Shuffled and then laid on top, they're known there: to who found them, or to all where they were revealed.
                    foreach (var (finder, laid) in foundBy.Select(x => (x.Key, x.Value.Where(t => t.Object is { } id && game.State.Object(id) is { Zone: Zone.Library }).Select(t => t.Object.Value).ToImmutableList())).Where(x => x.Item2.Count > 0).ToList())
                        foreach (var knowing in search.Reveal ? [.. state.PlayerIds] : ImmutableList.Create(finder))
                            game.Emit(new Revealed(laid, knowing, ctx.Source));
                    return ctx;
                }
                else if (search.Placement is not null)
                    ctx = Execute(search.Placement, ctx);
                // "Search your library and graveyard for five cards and exile the rest. Put the chosen cards on top of your
                // library in any order" (Doomsday): the chosen stay where they are for the spell to put them, and the rest is
                // every other card searched.
                else if (game.ResolvingItem is { } resolvingId && state.Stack.FirstOrDefault(x => x.Id == resolvingId) is { } resolvingItem
                    && resolvingItem.Effects.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).Any(x => x is Exile { Objects: ObjectSelector { Quantifier: Quantifier.Rest } })
                    && resolvingItem.Effects.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).Any(x => x is ChangeZone { Objects: ObjectSelector { Filter.Qualifiers: { } chosenOnes } } && chosenOnes.Any(q => q is { Quality: "Chosen", Vocabulary: "Provenance" })))
                {
                    var rest = searching.SelectMany(x => search.Zones.Contains("Graveyard") ? state.InZone(Zone.Library, x).Concat(state.InZone(Zone.Graveyard, x)) : state.InZone(Zone.Library, x))
                        .Select(x => TargetRef.Of(x.Id)).Where(x => !found.Contains(x)).ToImmutableList();
                    return ctx with { Rest = rest, Chosen = found.ToImmutableList(), Last = rest };
                }
                // "Search target opponent's graveyard, hand, and library for up to four cards with that name and exile them"
                // (Unmoored Ego): the ending moves them from where they were found. Put into the hand first, a card found in the
                // library was "exiled from their hand this way", and its owner drew for it.
                // "Search your library for up to four cards with different names and reveal them. Target opponent chooses two of those
                // cards. Put the chosen cards into your graveyard and the rest into your hand" (Gifts Ungiven, Intuition): the found
                // cards stay in the library, revealed, until the spell puts them where the choice says.
                else if (search.Ending is Reveal && game.ResolvingItem is { } choosingId && state.Stack.FirstOrDefault(x => x.Id == choosingId) is { } choosingItem
                    && choosingItem.Effects.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).Any(x => x is ChooseEffect { From: [ObjectSelector { Filter.With: { } amongFound }] } && amongFound.Any(r => r is Related { Relation: Relation.Among })))
                {
                }
                // "Search target opponent's library for an instant or sorcery card. You may cast that card without paying its mana cost. Then
                // that player shuffles" (Knowledge Exploitation): it's cast from there, or stays there.
                else if (searchedBy is not null && search.Ending is null && game.ResolvingItem is { } castingId && state.Stack.FirstOrDefault(x => x.Id == castingId) is { } castingItem
                    && castingItem.Effects.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).Any(x => x is PlayCard { Card: ObjectSelector { Quantifier: Quantifier.Those } }))
                    return ctx;
                // "Search your library for a nonland card and reveal it. … Then shuffle" (Grim Reminder): it's put nowhere else.
                else if (search is { Reveal: true, Ending: Shuffle }) { }
                else if (search.Ending is not (Exile or ChangeZone))
                    foreach (var card in found)
                        game.MoveToZone(card.Object.Value, Zone.Hand);
                // "That player may search their library …, then shuffle" (Boseiju, Who Endures): a plain "shuffle" is the searchers'
                // libraries, not the controller's.
                if (search.Ending is Shuffle { Player: null })
                    foreach (var searcher in searchers)
                        game.Shuffle(searcher);
                else if (search.Ending is not null)
                    ctx = Execute(search.Ending, ctx);
                // (Where the spell says "then shuffle" in a sentence of its own, that is the shuffle there is: LateShuffles.)
                else
                    foreach (var searcher in searchers)
                        game.ShuffleAfterSearch(searcher);
                return ctx;
            }

            // "Lands you control don't untap during your next untap step": whatever is such then, also what came later (611.2c).
            case DoesntUntap { If: null, Steps: null, Never: null, Step: { Next: true } untapStep, Objects: ObjectSelector { Quantifier: Quantifier.All or Quantifier.Each, Other: false, Filter: { With: null or { Count: 0 }, Qualifiers: null or { Count: 0 }, Zone: null } held } }
                when (held.Controller is { Negated: false } whose ? whose.Player : untapStep.Whose) is { } theirs && Resolver.Players(theirs, ctx) is { Count: > 0 } holding:
            {
                foreach (var player in holding)
                    game.Emit(new PlayRestricted(new PlayRestriction(player, Game.HeldInUntapStep, new ObjectSelector(Quantifier.All, held with { Controller = null }), ctx.Source, ctx.Controller, null)));
                return ctx;
            }

            case DoesntUntap doesnt:
            {
                var objects = Resolver.Objects(doesnt.Objects, ctx);
                var source = ctx.Source is { } held ? state.Object(held) : null;
                foreach (var id in objects)
                {
                    // "For as long as this artifact remains tapped / on the battlefield", "for as long as you control this creature".
                    var lasting = doesnt.If switch
                    {
                        Did { Effect: Remains { State: "Tapped" } } => new TemporaryEffect(id, 0, 0, [], null, DoesntUntap: true, While: new SourceTapped(), WhileSource: ctx.Source, WhileController: ctx.Controller, WhileSourceZoneChanges: source?.ZoneChangeCount ?? -1),
                        Did { Effect: Remains } => new TemporaryEffect(id, 0, 0, [], null, DoesntUntap: true, WhileSource: ctx.Source, WhileController: ctx.Controller, WhileSourceZoneChanges: source?.ZoneChangeCount ?? -1),
                        // "Each of those creatures doesn't untap … for as long as it has a paralyzation counter on it" (Dread Wight).
                        HasCountersCondition { Tense: "Has", Holder: Self or Reference } counters => new TemporaryEffect(id, 0, 0, [], null, DoesntUntap: true, While: counters with { Holder = new Self() }, WhileSource: id, WhileController: ctx.Controller),
                        Controls control => new TemporaryEffect(id, 0, 0, [], null, DoesntUntap: true, While: control, WhileSource: ctx.Source, WhileController: ctx.Controller, WhileSourceZoneChanges: control.Objects is Self ? source?.ZoneChangeCount ?? -1 : -1),
                        _ => null,
                    };
                    // "Its controller's next untap step": until that step has come, in whichever turn it does (an extra turn of the other player's
                    // may come first); the untap step ends it (Game.BeginStep).
                    lasting ??= Hold(new TemporaryEffect(id, 0, 0, [], null, DoesntUntap: true, UntapSteps: doesnt.Steps)
                    {
                        // "During your next untap step" (Reveka): yours, not that of a player who has come to control it meanwhile.
                        UntapStepOf = doesnt.Step is { Next: true, Whose: PlayerSelector { Kind: PlayerKind.You } } ? ctx.Controller : null,
                    }, effect, ctx);
                    game.Emit(new TemporaryEffectAdded(doesnt.Never == true ? lasting with { Restrictions = [Game.BecomeUntapped] } : lasting));
                }
                return ctx;
            }

            // "Each opponent chooses a creature card in their graveyard. Put those cards onto the battlefield" (Dredge the Mire): each in turn, from
            // their own; all that were chosen are those cards, and all that weren't the rest (Worldpurge).
            case ChooseCards { Chooser: PlayerSelector { Kind: PlayerKind.EachOpponent or PlayerKind.EachPlayer } all, From: ObjectSelector { Filter.Zone.Owner: PlayerSelector { Kind: PlayerKind.ThatPlayer } } } eachChooses:
            {
                ImmutableList<TargetRef> byAll = [], left = [];
                foreach (var player in Resolver.Players(all, ctx).ToList())
                {
                    var after = Execute(eachChooses with { Chooser = new PlayerSelector(PlayerKind.ThatPlayer) }, ctx with { Acting = player, Affected = null, Last = null, Chosen = null, Rest = null });
                    (byAll, left) = (byAll.AddRange(after.Affected ?? []), left.AddRange(after.Rest ?? []));
                }
                return ctx with { Affected = byAll, Last = byAll, Chosen = byAll, Rest = left };
            }

            case ChooseCards choose:
            {
                var choosers = Resolver.Players(choose.Chooser, ctx);
                var chooser = choosers.Count > 0 ? choosers[0] : ctx.Controller;
                // "Choose a creature card with mana value 1 in your graveyard": from the zone the filter names, where nothing else is named.
                var from = choose.From is null && choose.Filter?.Zone is not null ? Resolver.Objects(new ObjectSelector(Quantifier.All, choose.Filter), ctx) : Resolver.Objects(choose.From, ctx);
                // ("… or a card from their graveyard", Agonizing Remorse, with none there: no card of the hand revealed before.)
                var pool = from.Count > 0 || choose.From is ObjectSelector { Quantifier: Quantifier.All, Filter.Zone: not null } ? from : (ctx.Affected ?? ctx.Last ?? []).Where(x => x.IsObject).Select(x => x.Object.Value).ToImmutableList();
                var candidates = pool.Where(id => state.Object(id) is { } obj && (choose.Filter is null || Resolver.PoolMatches(choose.Filter with { Zone = null }, obj, ctx))).Select(TargetRef.Of).ToImmutableList();
                var anyNumber = choose.Count is Special { Kind: "AnyNumber" };
                var count = anyNumber ? candidates.Count : Math.Min(Quantities.Evaluate(choose.Count, ctx) ?? 1, candidates.Count);
                var min = anyNumber || choose.UpTo ? 0 : count;
                var picked = candidates.Count == 0 ? [] : game.Decide(new ChooseTargets(chooser, "Choose cards", candidates, min, count) { Unlike = choose.Filter?.With?.OfType<Distinct>().Any() == true ? choose.Filter : null }).Targets?.Where(candidates.Contains).Distinct().Take(count).ToImmutableList() ?? candidates.Take(count).ToImmutableList();
                if (choose.Filter?.With?.OfType<Distinct>().Any() == true)
                    picked = Filters.DistinctBy(picked, choose.Filter, state, x => state.Object(x.Object.Value)).ToImmutableList();
                // "Up to two spells with total mana value 6 or less".
                picked = Filters.WithinTotal(state, choose.Filter, picked, q => Quantities.Evaluate(q, ctx));
                // "Choose a creature card in an opponent's graveyard, then that player chooses a creature card in your graveyard" (Dawnbreak
                // Reclaimer): whose graveyard it was (and with no such card there, still an opponent).
                if (choose.From is ObjectSelector { Filter.Zone: { Zone: nameof(Zone.Graveyard), Owner: PlayerSelector { Kind: PlayerKind.AnyOpponent } } }
                    && (picked.Count > 0 ? state.Object(picked[0].Object.Value)?.Owner : state.OpponentsOf(ctx.Controller).Cast<PlayerId?>().FirstOrDefault()) is { } whoseGraveyard)
                    ctx.Binds[Resolver.ChosenPlayer] = [TargetRef.Of(whoseGraveyard)];
                // "Target opponent chooses one of them" (Intuition): what another player picked, for everyone to see.
                if (chooser != ctx.Controller && picked.Count > 0)
                    game.Emit(new ChoiceMade(chooser, "Choose cards", string.Join(", ", picked.Select(x => state.Object(x.Object.Value)?.Card.Name ?? "a card"))));
                // "You choose a card from it, then choose a card from their graveyard. Exile the chosen cards": both.
                var chosen = ctx.Chosen is { Count: > 0 } before ? (picked.Count == 0 ? before : before.AddRange(picked.Except(before))) : picked;
                // "Choose a creature card and/or a land card from among them … the rest on the bottom": the rest is what none of the choices took.
                var rest = pool.Select(TargetRef.Of).Where(x => !chosen.Contains(x)).ToImmutableList();
                return ctx with { Affected = picked, Last = picked, Chosen = chosen, Rest = rest };
            }

            // "Exile the top three cards of your library. Choose one. You may play that card this turn" (Chandra,
            // Flameshaper): a bare "choose one" after a step that moved several cards is a choice among those cards, and
            // what follows is about the one chosen.
            case ChooseModes { Count: "One" } chooseOne when (ctx.Affected ?? ctx.Last) is { Count: > 1 } among && among.All(x => x.IsObject && state.Object(x.Object.Value) is not null):
            {
                var chooser = chooseOne.Chooser is null ? ctx.Controller : Resolver.Players(chooseOne.Chooser, ctx).FirstOrDefault(ctx.Controller);
                var cards = among.ToImmutableList();
                var picked = game.Decide(new ChooseTargets(chooser, "Choose one", cards, 1, 1, ctx.Source)).Targets?.FirstOrDefault(cards.Contains) ?? cards[0];
                game.Emit(new Note($"{state.Player(chooser).Name} chose {state.Object(picked.Object.Value)!.Card.Name}"));
                return ctx with { Last = [picked], Affected = [picked] };
            }

            case ChooseModes:
                return ctx;

            // A cost change is a rule of casting (see Game.CostToCast), not something that happens on resolution.
            // "The next spell you cast this turn costs {1} less to cast", "artifact spells you cast this turn cost {1} less": held for the turn (Game.CostToCast).
            case CostModification { Spells: ObjectSelector, Action: null or "Cast" } change:
                game.HoldCostChange(change, state.Turn, ctx);
                return ctx;

            case CostModification:
                return ctx;

            case PayCost pay:
            {
                var payer = pay.Player is null ? (ctx.TriggerSubject is { IsPlayer: true } about ? about.Player.Value : ctx.Controller)
                    // "Any player may pay 5 life": the one who took it up.
                    : pay.Player is PlayerSelector { Kind: PlayerKind.AnyPlayer or PlayerKind.AnyOpponent } && ctx.Last is [{ IsPlayer: true } taker] ? taker.Player.Value
                    : Resolver.Players(pay.Player, ctx).FirstOrDefault(ctx.Controller);
                // "You may pay {1}{g} any number of times", "you may pay {g} up to three times": paid while the payer can and wants to; "that many" is how often.
                if (pay.Times is { } times && KeywordAbilities.CostOf(pay.Cost) is PayMana repeated && repeated.Symbols.All(x => !x.Contains('e', StringComparison.OrdinalIgnoreCase)))
                {
                    var limit = times switch
                    {
                        Bound { Value: var bound } => Quantities.Evaluate(bound, ctx) ?? int.MaxValue,
                        Special { Kind: "AnyNumber" } => int.MaxValue,
                        _ => Quantities.Evaluate(times, ctx) ?? 1,
                    };
                    var each = ManaCost.Parse(string.Concat(repeated.Symbols));
                    var count = 0;
                    while (count < limit && ManaPayment.CanPay(game.State, payer, each) && game.Decide(new YesNo(payer, $"Pay {each} (paid {count} times so far)?")).Yes && game.PayMana(payer, each))
                        count++;
                    game.LastOptionalTaken = count > 0;
                    return ctx with { LastAmount = count };
                }
                // "Pay any amount of life", "pay any amount of mana": as much as the payer says, "that many" after it being how much.
                if (pay.Cost is PayAnyAmount { Resource: "Life" or "Mana" } any)
                {
                    var open = ManaCost.Parse("{X}");
                    // "Pay any amount of {r}": that symbol, as many times as it can be paid.
                    ManaCost Mana(int times) => any.Symbol is null ? open.WithX(times) : ManaCost.Parse(string.Concat(Enumerable.Repeat(any.Symbol, times)));
                    var most = any.Resource == "Life" ? game.CantPayLife(payer) ? 0 : Math.Max(0, state.Player(payer).Life) : ManaPayment.MaxX(state, payer, open);
                    while (any.Symbol is not null && most > 0 && !ManaPayment.CanPay(state, payer, Mana(most)))
                        most--;
                    // "The amount you pay can't be more than …".
                    if (any.Most is { } cap)
                        most = Math.Min(most, Math.Max(0, Quantities.Evaluate(cap, ctx) ?? 0));
                    var amount = most > 0 ? Math.Clamp(game.Decide(new ChooseNumber(payer, $"Pay how much {any.Resource.ToLowerInvariant()}?", 0, most)).Number, 0, most) : 0;
                    if (amount > 0 && any.Resource == "Life")
                        game.ChangeLife(payer, -amount, "cost");
                    else if (amount > 0 && !game.PayMana(payer, Mana(amount)))
                        amount = 0;
                    // "As this creature enters, pay any amount of life": remembered on it for "the life paid as it entered".
                    if (ctx.Source is { } paidFor)
                        game.Emit(new ChoiceRecorded(paidFor, "AmountPaid", amount.ToString()));
                    game.LastOptionalTaken = amount > 0;
                    return ctx with { LastAmount = amount };
                }
                // "Pay any amount of {e}": as much energy as the payer says, "that much" after it being how much.
                if (pay.Cost is PayAnyAmount { Resource: "Energy" })
                {
                    var most = Math.Max(0, state.Player(payer).Energy);
                    var amount = most > 0 ? Math.Clamp(game.Decide(new ChooseNumber(payer, "Pay how much energy?", 0, most)).Number, 0, most) : 0;
                    if (amount > 0)
                        game.Emit(new EnergyChanged(payer, -amount));
                    game.LastOptionalTaken = amount > 0;
                    return ctx with { LastAmount = amount };
                }
                var paid = false;
                // "Pay {e}{e} (two energy counters). If you can't, …" read as a payment wrapped in an action (Greenbelt Rampager):
                // the payment itself, so what it couldn't pay is known (the wrapper counted any attempt as paid).
                var payment = pay.Cost is ActionCost { Action: PayCost { Cost: var wrapped, PerEach: null } } ? wrapped : pay.Cost;
                switch (Stated(KeywordAbilities.CostOf(payment), ctx))
                {
                    // "Pay an amount of {e} equal to that permanent's mana value."
                    case PayEnergy counted when Quantities.Evaluate(counted.Amount, ctx) is { } due:
                        if (state.Player(payer).Energy >= due)
                        {
                            if (due > 0)
                                game.Emit(new EnergyChanged(payer, -due));
                            paid = true;
                        }
                        break;
                    case PayMana energy when energy.Symbols.All(x => x.Equals("{e}", StringComparison.OrdinalIgnoreCase)):
                    {
                        var needed = energy.Symbols.Count * (pay.PerEach is null ? 1 : Quantities.Evaluate(pay.PerEach, ctx) ?? 1);
                        if (state.Player(payer).Energy >= needed)
                        {
                            game.Emit(new EnergyChanged(payer, -needed));
                            paid = true;
                        }
                        break;
                    }
                    case PayMana mana when mana.Symbols.All(x => !x.Contains('e', StringComparison.OrdinalIgnoreCase)):
                    {
                        var cost = ManaCost.Parse(string.Concat(mana.Symbols));
                        // "That player may pay {x}, where x is that creature's mana value": x as the effect defined it, not nothing.
                        // "You may pay {x}{r}. If you do, it deals x damage to any target" (Flameblast Dragon, Tilonalli's Summoner,
                        // Azor): x undefined is the payer's to choose, up to what they can pay, and is x for the rest.
                        if (cost.X > 0 && ctx.X == 0)
                        {
                            var most = ManaPayment.MaxX(game.State, payer, cost);
                            var chosen = most > 0 ? Math.Clamp(game.Decide(new ChooseNumber(payer, "Choose X", 0, most, ctx.Source)).Number, 0, most) : 0;
                            ctx = ctx with { X = chosen };
                        }
                        if (cost.X > 0)
                            cost = cost.WithX(ctx.X);
                        if (pay.PerEach is not null)
                            cost = cost with { Generic = cost.Generic * (Quantities.Evaluate(pay.PerEach, ctx) ?? 1) };
                        game.ManaAbilitiesToPay(payer, cost);
                        paid = ManaPayment.CanPay(game.State, payer, cost) && game.PayMana(payer, cost);
                        break;
                    }
                    case PayLife life when Quantities.Evaluate(life.Amount, ctx) is { } amount:
                        if (state.Player(payer).Life >= amount)
                        {
                            game.ChangeLife(payer, -amount, "cost");
                            paid = true;
                            // "Pay life equal to its power. If you do, put that many +1/+1 counters on it" (Madame Null, Power Broker).
                            if (life.Amount is not Fixed)
                                ctx = ctx with { LastAmount = amount };
                        }
                        break;
                    case ActionCost { Action: var action } when game.ActionPayable(action, payer, ctx.Source, ctx.X):
                        ctx = Execute(action, ctx with { Controller = payer }) with { Controller = ctx.Controller };
                        paid = true;
                        break;
                    case ActionCost:
                        break;
                    case CompoundCost compound:
                        paid = PayCompound(game, payer, compound, ctx, null);
                        break;
                    case CostChoice choice:
                        paid = PayChoice(game, payer, choice, ctx, null);
                        break;
                    default:
                        game.Skip(pay.Cost, "payment kind");
                        break;
                }
                game.LastOptionalTaken = paid;
                return ctx;
            }

            // "The next time target land would be destroyed this turn, remove all damage marked on it instead" (Game.Destroy).
            case DestructionRemovesDamage removes:
            {
                foreach (var id in Resolver.Objects(removes.Objects, ctx))
                    game.Emit(new CountersChanged(id, Game.DamageRemovalShield, 1));
                return ctx;
            }

            case Regenerate regenerate:
            {
                foreach (var id in Resolver.Objects(regenerate.Objects, ctx))
                    game.Emit(new CountersChanged(id, "regeneration-shield", 1));
                return ctx;
            }

            default:
                return Skipped(game, effect, "effect not interpreted", ctx);
        }
    }

    /// <summary>Whether an "unless … pays" is a cumulative upkeep's: its cost is paid for each age counter (KeywordAbilities' expansion).</summary>
    static bool IsCumulativeUpkeep(UnlessPaid unless) =>
        unless.Payment.PerEach is CountOf { Of: ObjectSelector { Filter.Qualifiers: [{ Quality: "age", Vocabulary: "CounterKind" }] } };

    /// <summary>
    /// A cost paid "for each" of something, as one cost where it can be: "{g} or {w}" for each age counter is that many
    /// {g/w} (each may be either); "{b} and 1 life" is that many {b} and that much life. Mana is multiplied where it's paid.
    /// </summary>
    static Cost EachTime(Cost cost, Quantity perEach, int times) =>
        perEach is null ? cost
        : cost switch
        {
            CostChoice { Options: var options } when options.All(x => x is PayMana { Symbols: [var one] } && one.Length == 3 && "wubrg".Contains(char.ToLowerInvariant(one[1])))
                => new PayMana(["{" + string.Join("/", options.Select(x => ((PayMana)x).Symbols[0].Trim('{', '}'))) + "}"]),
            CompoundCost { Parts: var parts } when parts.All(x => x is PayMana or PayLife { Amount: Fixed })
                => new CompoundCost(parts.Select(x => x is PayMana mana
                    ? (Cost)new PayMana(Enumerable.Repeat(mana.Symbols, times).SelectMany(s => s).ToList())
                    : new PayLife(new Fixed(((Fixed)((PayLife)x).Amount).Value * times))).ToList()),
            _ => cost,
        };

    /// <summary>What doing an action <paramref name="times"/> times over needs, to judge whether it can be paid: "sacrifice a creature" thrice is three creatures.</summary>
    static Effect Times(Effect action, int times) =>
        times <= 1 ? action
        : action switch
        {
            // "Two cards from a single graveyard", twice over: two payments, each from one graveyard (Game.ActionPayable).
            ChangeZone or Exile when Game.OneOwner(action) is not null => new Sequence(Enumerable.Repeat(action, times).ToList()),
            Sacrifice { Objects: ObjectSelector selector } sacrifice => sacrifice with { Objects = Many(selector, times) },
            Exile { Objects: ObjectSelector selector } exile => exile with { Objects = Many(selector, times) },
            ChangeZone { Objects: ObjectSelector selector } move => move with { Objects = Many(selector, times) },
            Tap { Objects: ObjectSelector selector } tap => tap with { Objects = Many(selector, times) },
            GainControl { Objects: ObjectSelector selector } gain => gain with { Objects = Many(selector, times) },
            Discard { Count: Fixed { Value: var discarded } } discard => discard with { Count = new Fixed(discarded * times) },
            Mill { Count: Fixed { Value: var milled } } mill => mill with { Count = new Fixed(milled * times) },
            _ => action,
        };

    static ObjectSelector Many(ObjectSelector selector, int times) =>
        selector switch
        {
            { Quantifier: Quantifier.Any } => selector with { Quantifier = Quantifier.Count, Count = new Fixed(times) },
            { Quantifier: Quantifier.Count, Count: Fixed { Value: var each } } => selector with { Count = new Fixed(each * times) },
            _ => selector,
        };

    /// <summary>
    /// The players an "unless … pays" asks, one after another: the one it names, or with "any player" everyone in turn order, the one
    /// whose effect it is too ("each player gets the option to pay when the ability resolves", Nakaya Shade).
    /// </summary>
    static ImmutableList<PlayerId> Payers(UnlessPaid unless, PlayerId? payer, EffectContext ctx)
    {
        if (unless.Payment is not { Player: PlayerSelector { Kind: PlayerKind.AnyPlayer }, Cost: not ActionCost { Action: DealDamage } })
            return payer is { } one && !ctx.State.Player(one).Lost ? [one] : [];
        return ctx.State.TurnOrderFrom(ctx.State.ActivePlayer).Where(x => !ctx.State.Player(x).Lost).ToImmutableList();
    }

    /// <summary>Whether <paramref name="who"/> would only pay to stop what does them good: "search your library … unless any player pays {2}", and not what costs someone something.</summary>
    static bool SpoilsOwn(UnlessPaid unless, PlayerId who, EffectContext ctx) =>
        who == ctx.Controller && unless.Payment.Player is PlayerSelector { Kind: PlayerKind.AnyPlayer } && unless.Effect is not (Destroy or Sacrifice or Exile or DealDamage or LoseLife or MTGRulesIR.Model.Discard);

    /// <summary>Who an "unless … pays" asks: the named player, else the controller of what the effect targets, else that player, else an opponent.</summary>
    internal static PlayerId? Payer(UnlessPaid unless, EffectContext ctx)
    {
        // "Cumulative upkeep—an opponent gains 1 life": the permanent's controller pays, whoever the action names.
        if (IsCumulativeUpkeep(unless))
            return ctx.Controller;
        // "Return that creature to its owner's hand unless its controller has you draw a card" (Decoy Gambit) with no creature chosen: it has no controller to ask.
        if (unless.Payment.Player is PlayerSelector { Kind: PlayerKind.ControllerOf, Of: Reference { Binding: null } }
            && unless.Effect is ChangeZone { Objects: Reference { Binding: null } moved } && Resolver.Objects(moved, ctx).Count == 0)
            return null;
        if (unless.Payment.Player is not null && Resolver.Players(unless.Payment.Player, ctx) is [var named, ..])
            return named;
        // "Counter that spell unless its controller discards a card": whoever controls the spell is spared by paying; "you" in the
        // cost is the payer, not the countering ability's controller.
        if (unless.Effect is CounterSpell { Objects: { } countered } && Resolver.Objects(countered, ctx).Select(x => ctx.State.Object(x)).FirstOrDefault(x => x is not null) is { } spell)
            return spell.Controller;
        // "Each opponent loses 3 life unless that player sacrifices a permanent or discards a card": whoever would lose the life pays,
        // though the action's "you" is only how its doer is written (Perforating Artist had its own controller pay).
        if ((unless.Effect is Instead { Effect: var instead } ? instead : unless.Effect) is LoseLife { Player: { } loser and not PlayerSelector { Kind: PlayerKind.You } }
            && Resolver.Players(loser, ctx) is [var losing])
            return losing;
        // "Unless you discard two cards": the action names who does it.
        if (unless.Payment.Cost is ActionCost { Action: var action } && action.GetType().GetProperty("Player")?.GetValue(action) is Selector actor && Resolver.Players(actor, ctx) is [var doer, ..])
            return doer;
        // "Sacrifice it unless you exile a creature you control": what the cost uses is yours, or what it saves is.
        if (unless.Payment.Cost is ActionCost { Action: var owned } && MTGRulesIR.Lowering.NodeWalker.Nodes(owned).OfType<ObjectFilter>().Any(x => x.Controller is { Player: PlayerSelector { Kind: PlayerKind.You }, Negated: false }))
            return ctx.Controller;
        if (unless.Effect is Sacrifice { Objects: Self } or Sacrifice { Player: PlayerSelector { Kind: PlayerKind.You } })
            return ctx.Controller;
        // "Then discard a card unless you waterbend {2}": a loss of your own, you pay to be spared (but "you gain 2 life unless
        // that creature's controller pays {2}" is paid by whoever it's against, below).
        if (unless.Effect is Discard { Player: PlayerSelector { Kind: PlayerKind.You } } or LoseLife { Player: PlayerSelector { Kind: PlayerKind.You } })
            return ctx.Controller;
        // "If a player would draw a card, instead they draw a card and reveal it. If it's a creature card, that player discards
        // it unless they pay 3 life": the player the effect names is the one who pays to be spared it.
        if (unless.Effect is Discard { Player: Reference } or LoseLife { Player: Reference } && unless.Effect.GetType().GetProperty("Player")?.GetValue(unless.Effect) is Reference sparing
            && Resolver.Players(sparing, ctx) is [var spared])
            return spared;
        // "It deals 3 damage to that player or planeswalker unless that player or that planeswalker's controller pays {U}": whoever is
        // hit, or whose permanent is.
        if (unless.Effect is DealDamage { Portions: [{ To: Reference hit }] })
            foreach (var struck in Resolver.Targets(hit, ctx))
                if ((struck.IsPlayer ? struck.Player : struck.IsObject ? ctx.State.Object(struck.Object.Value)?.Controller : null) is { } payer)
                    return payer;
        foreach (var target in ctx.TargetsBySelector.Values.SelectMany(x => x))
        {
            if (target.IsPlayer)
                return target.Player;
            if (target.IsObject && ctx.State.Object(target.Object.Value) is { } obj)
                return obj.Controller;
            // "Counter target activated ability unless its controller pays {2}": an ability on the stack is its controller's.
            if (target.IsAbility && ctx.State.Stack.FirstOrDefault(x => x.Id == target.Ability.Value) is { } item)
                return item.Controller;
        }
        if (ctx.Last?.FirstOrDefault(x => x.IsPlayer) is { IsPlayer: true } last)
            return last.Player;
        return ctx.State.OpponentsOf(ctx.Controller).FirstOrDefault();
    }

    /// <summary>"For each counter removed this way": how many an ability's cost or step took, kept on its source (Quantities).</summary>
    static void RecordRemoved(Game game, EffectContext ctx, int removed)
    {
        if (ctx.Source is { } source && game.State.Object(source) is not null)
            game.Emit(new ChoiceRecorded(source, Game.CountersRemoved, removed.ToString()));
    }

    /// <summary>Whether a target a spell could have is one of those <paramref name="among"/> names: an object its filter takes in, or a player when it names players.</summary>
    static bool AmongTargets(Selector among, TargetRef target, EffectContext ctx) =>
        among switch
        {
            Union union => union.Members.Any(x => AmongTargets(x, target, ctx)),
            // "Create a 1/1 soldier token, then copy that spell. The copy targets that token" (Frontline Heroism): the one just made, not every token.
            ObjectSelector { Quantifier: Quantifier.Those } those => target.IsObject && Resolver.Objects(those, ctx).Contains(target.Object.Value),
            ObjectSelector { Filter: var filter } => target.IsObject && ctx.Game.State.Object(target.Object.Value) is { } obj
                && (filter is null || Filters.Matches(ctx.Game.State, filter with { Zone = null }, obj, ctx.Controller, ctx.Source, ctx: ctx)),
            PlayerSelector => target.IsPlayer && Resolver.Players(among, ctx).Contains(target.Player.Value),
            _ => false,
        };

    /// <summary>
    /// "You may cast an instant or sorcery spell with mana value … from your hand", "you may cast a spell from your hand
    /// without paying its mana cost if …": the spells to be cast are the nonland cards in the caster's zone the words name
    /// (as a selector of spells they'd be looked for on the stack).
    /// </summary>
    static Selector SpellsFromZone(Selector card) =>
        card is ObjectSelector { Filter: { Zone: null, Kinds: { } kinds, Qualifiers: { } qualities } filter } spells
        && kinds.Any(k => k.Value == nameof(ObjectKind.Spell))
        && qualities.FirstOrDefault(q => q is { Vocabulary: "CastFrom", Negated: false }) is { } from && Enum.TryParse<Zone>(from.Quality, out _)
            ? spells with
            {
                Filter = filter with
                {
                    Kinds = kinds.Select(k => k.Value == nameof(ObjectKind.Spell) ? k with { Value = nameof(ObjectKind.Card) } : k).ToList(),
                    Qualifiers = qualities.Where(q => q != from).Append(new Qualifier("Land", true, "CardType")).ToList(),
                    Zone = new ZoneRef(from.Quality, new PlayerSelector(PlayerKind.You)),
                },
            }
            : card;

    // Kept out of Run, whose frame is shared by every nested effect: two groups, each held by one player, each to the other's controller, paired down to the smaller.
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    static EffectContext ExchangeGroups(ExchangeControl exchange, EffectContext ctx)
    {
        if (exchange.Objects is not [var leftGroup, var rightGroup] || leftGroup is Self || rightGroup is Self)
            return null;
        var game = ctx.Game;
        List<GameObject> Group(Selector x) => Resolver.Objects(x, ctx).Select(id => game.State.Object(id)).Where(o => o is { Zone: Zone.Battlefield }).Distinct().ToList();
        var (left, right) = (Group(leftGroup), Group(rightGroup));
        if (left.Count == 0 || right.Count == 0 || left.Count < 2 && right.Count < 2 || left.Select(o => o.Controller).Distinct().Count() != 1
            || right.Select(o => o.Controller).Distinct().Count() != 1 || left[0].Controller == right[0].Controller)
            return null;
        var pairs = Math.Min(left.Count, right.Count);
        var (leftPlayer, rightPlayer) = (left[0].Controller, right[0].Controller);
        game.GainControl(left.Take(pairs).Select(o => o.Id).ToList(), rightPlayer, null, ctx);
        game.GainControl(right.Take(pairs).Select(o => o.Id).ToList(), leftPlayer, null, ctx);
        return ctx with { Affected = left.Take(pairs).Concat(right.Take(pairs)).Select(o => TargetRef.Of(o.Id)).ToImmutableList() };
    }

    /// <summary>
    /// Whether these are what lies in a zone and answers a description, as it resolves ("a creature card at random from your graveyard", "all
    /// graveyards"): the trigger's own source too, should it lie there by then (Woodland Sleuth dead in response), which isn't so of "this card from your graveyard".
    /// </summary>
    static bool DescribedIn(Selector objects) =>
        objects is ObjectSelector { Quantifier: Quantifier.Any or Quantifier.Count or Quantifier.All or Quantifier.Each, Filter: { Zone.Zone: "Graveyard" or "Hand" or "Library" } filter }
        && filter.With?.Any(x => x is Related { Relation: Relation.Is }) != true;

    /// <summary>
    /// 400.7: "when this aura is put into a graveyard from the battlefield, return it to its owner's hand" finds the card in the
    /// graveyard it went to; exiled from there in response, it's a new object the resolving trigger doesn't know. Moves the resolving
    /// ability made itself ("exile it, then return it") are its own.
    /// </summary>
    static bool MovedSinceTriggered(Game game, GameState state, GameObject obj) =>
        state.Stack.FirstOrDefault(x => x.Id == game.ResolvingItem) is { Kind: StackKind.Triggered, Subject: { IsObject: true } about, SubjectZoneChanges: >= 0 and var then }
        && about.Object == obj.Id && obj.ZoneChangeCount != then && obj.Zone != Zone.Stack && !game.MovedWhileResolving(obj.Id);

    /// <summary>
    /// Whether <paramref name="obj"/> is the resolving trigger's source, since put into a hand or library: a new object there (rule
    /// 400.7), which "exile this saga, then return it to the battlefield transformed" can't find (Fable of the Mirror-Breaker's
    /// chapter III after Capsize returned it to its owner's hand).
    /// </summary>
    static bool SourceHidden(Game game, GameState state, GameObject obj) =>
        obj.Zone is Zone.Hand or Zone.Library
        && state.Stack.FirstOrDefault(x => x.Id == game.ResolvingItem) is { Kind: StackKind.Triggered, Source: { } source, SourceZoneChanges: >= 0 and var then }
        && source == obj.Id && obj.ZoneChangeCount != then && !game.MovedWhileResolving(obj.Id);

    /// <summary>Whether <paramref name="id"/>, the source of the resolving trigger or activated ability, has changed zones since other than by what is resolving: another object (400.7).</summary>
    internal static bool SourceIsAnother(Game game, GameState state, ObjectId id) =>
        state.Stack.FirstOrDefault(x => x.Id == game.ResolvingItem) is { Source: { } source } item
        && (item.Kind == StackKind.Triggered ? item.SourceZoneChanges : item.SourceOncePaid) is >= 0 and var then
        && source == id && state.Object(id) is { } obj && obj.ZoneChangeCount != then && !game.MovedWhileResolving(id);

    /// <summary>
    /// The resolving trigger's or ability's source as it last was on the battlefield, where it is another object since: "when this creature enters, if
    /// it was kicked" (Archangel of Wrath) means the creature that entered (608.2h), wherever its card is by now. Null where it is still that one.
    /// </summary>
    internal static GameObject SourceAsItWas(EffectContext ctx) =>
        ctx is { Game: { } game, Source: { } source } && SourceIsAnother(game, ctx.State, source) && ctx.State.LastKnownOf(source) is { } known
        && ctx.State.Stack.First(x => x.Id == game.ResolvingItem) is var item && known.ZoneChangeCount == (item.Kind == StackKind.Triggered ? item.SourceZoneChanges : item.SourceOncePaid) ? known : null;

    /// <summary>
    /// The same of a trigger that isn't about its source leaving: "when this creature deals combat damage to a player, exile it and the top
    /// card of your library" (Jeskai Infiltrator) doesn't find one that has died since; "when this creature dies, exile it" does.
    /// </summary>
    static bool SourceLeftSince(Game game, GameState state, ObjectId id) =>
        SourceIsAnother(game, state, id) && state.Stack.First(x => x.Id == game.ResolvingItem).Subject?.Object != id;

    /// <summary>Whether a card such as a search of "your library and/or graveyard" looks for lies in the graveyard.</summary>
    static bool InGraveyardToo(SearchLibrary search, PlayerId searcher, EffectContext ctx) =>
        (search.Wanted ?? []).SelectMany(x => x is Union either ? either.Members : [x]).OfType<ObjectSelector>()
            .Any(wanted => ctx.State.InZone(Zone.Graveyard, searcher).Concat(search.Zones == "GraveyardHandAndOrLibrary" ? ctx.State.InZone(Zone.Hand, searcher) : []).Any(x =>
                Characteristics.AsWhereItIs(() => Filters.Matches(ctx.State, (wanted.Filter ?? new ObjectFilter()) with { Zone = null }, x with { Zone = Zone.Battlefield }, searcher, ctx.Source, ctx: ctx))
                // ("A card named Altanak, the Thrice-Called", Say Its Name: no permanent is a card.)
                || Filters.Matches(ctx.State, (wanted.Filter ?? new ObjectFilter()) with { Zone = null }, x, searcher, ctx.Source, ctx: ctx)));

    static EffectContext Skipped(Game game, IrNode node, string why, EffectContext ctx)
    {
        game.Skip(node, why);
        return ctx;
    }

    /// <summary>The turn after which a duration ends: this turn for "until end of turn", -1 for no end, null for one the engine doesn't keep.</summary>
    public static int? UntilTurn(Duration duration, GameState state, PlayerId? you = null) =>
        duration switch
        {
            null or RestOfGame => -1,
            // "Until the end of your next turn": through that player's next turn, whenever it comes (an extra turn of theirs
            // first), which then ends it as it ends (Reducer.EndOfNextTurnBegins). The lowering marks it as the end of your
            // turn, or as your next end of turn.
            UntilPhase { Phase: { Phase: "Turn", Part: "End", Whose: PlayerSelector { Kind: PlayerKind.You } } } => UntilEndOfNextTurnOf(you ?? state.ActivePlayer),
            UntilPhase { Phase: { Phase: "EndOfTurn", Next: true, Whose: PlayerSelector { Kind: PlayerKind.You } } } => UntilEndOfNextTurnOf(you ?? state.ActivePlayer),
            // "Until the end of defending player's next turn".
            UntilPhase { Phase: { Phase: "Turn", Part: "End", Whose: PlayerSelector { Kind: PlayerKind.DefendingPlayer } } } => UntilEndOfNextTurnOf(state.PlayersInGame.FirstOrDefault(x => x != state.ActivePlayer)),
            ThisTurn => state.Turn,
            // "Until your next end step": until that step begins, this turn or the next that has one (Reducer.ApplyCore, StepBegan).
            UntilPhase { Phase: { Phase: "EndStep", Next: true, Whose: PlayerSelector { Kind: PlayerKind.You } } } when you is { } mine => UntilNextEndStepOf(mine),
            UntilPhase { Phase.Phase: "EndOfTurn" or "EndStep" or "Cleanup" or "End" } => state.Turn,
            // "Until end of combat": this turn at the latest; an effect held as a lasting one ends with the combat (Hold).
            UntilPhase { Phase.Phase: "EndOfCombatStep" or "EndOfNextCombat" } => state.Turn,
            // "Until your next turn": until that player's next turn begins, whenever that is (an opponent's turn or two between, or an
            // extra turn of theirs first), which ends it (Game.PlayTurn). "Until your next upkeep" holds through the untap step before it, where
            // Ertai's Familiar would phase out.
            UntilPhase { Phase: { Phase: "Turn", Next: true, Whose: null or PlayerSelector { Kind: PlayerKind.You } } } => UntilNextTurnOf(you ?? state.ActivePlayer),
            UntilPhase { Phase: { Phase: "YourNextTurn" } } => UntilNextTurnOf(you ?? state.ActivePlayer),
            UntilPhase { Phase: { Phase: "Untap" or "UntapStep", Next: true, Whose: PlayerSelector { Kind: PlayerKind.You } } } => UntilNextTurnOf(you ?? state.ActivePlayer),
            UntilPhase { Phase: { Phase: "Upkeep", Part: "End", Next: true, Whose: PlayerSelector { Kind: PlayerKind.You } } } => UntilEndOfNextUpkeepOf(you ?? state.ActivePlayer),
            UntilPhase { Phase: { Phase: "Upkeep", Next: true, Whose: PlayerSelector { Kind: PlayerKind.You } } } => UntilNextUpkeepOf(you ?? state.ActivePlayer),
            UntilPhase { Phase: { Phase: "Untap" or "UntapStep", Next: true } } => state.Turn + 1,
            UntilPhase { Phase: { Phase: "NextTurn", Part: "End" } } => state.Turn + 1,
            // "Until that player's next turn" (Teferi's Reproach), the player settled (OfThatPlayer): as "until your next turn", for them.
            UntilPhase { Phase: { Phase: "Turn", Next: true, Part: null, Whose: PinnedTargets { Refs: [{ IsPlayer: true, Player: { } theirs }, ..] } } } => UntilNextTurnOf(theirs),
            UntilPhase { Phase.Phase: "Turn", Phase.Next: true } => state.Turn + 1,
            UntilPhase { Phase.Phase: "Untap" or "Upkeep" } => state.Turn + 1,
            While or UntilThisLeaves or UntilEvent { Event: ObjectEvent { Subject: Self, Events: ["LeavesTheBattlefield" or "LeaveTheBattlefield"] } } => -1,
            // "Until a player casts a creature spell", "until this card is cast from exile": kept until the event (Hold, Game.PutTriggersOnStack).
            UntilEvent { Event: ObjectEvent or SpellCastEvent } => -1,
            _ => null,
        };

    /// <summary>
    /// The end of "until your next turn" for <paramref name="player"/>: a turn number past any turn played, kept apart for
    /// each player, so no end of turn ends it; it ends as that player's next turn begins (TurnBegan, Reducer.UntilNextTurnEnds).
    /// </summary>
    public static int UntilNextTurnOf(PlayerId player) => UntilNextTurnBase - player.Value;

    const int UntilNextTurnBase = int.MaxValue - 64;

    /// <summary>
    /// The end of "until the end of your next turn" for <paramref name="player"/>: kept apart for each player like
    /// <see cref="UntilNextTurnOf"/>; as that player's next turn begins it becomes that turn's number (Reducer.EndOfNextTurnBegins).
    /// </summary>
    public static int UntilEndOfNextTurnOf(PlayerId player) => UntilEndOfNextTurnBase - player.Value;

    const int UntilEndOfNextTurnBase = int.MaxValue - 128;

    /// <summary>The end of "until your next end step" for <paramref name="player"/>, kept apart like the two above: it ends as that step begins.</summary>
    public static int UntilNextEndStepOf(PlayerId player) => UntilNextEndStepBase - player.Value;

    const int UntilNextEndStepBase = int.MaxValue - 256;

    /// <summary>The end of "until your next upkeep" for <paramref name="player"/>, kept apart in the same way.</summary>
    public static int UntilNextUpkeepOf(PlayerId player) => UntilNextUpkeepBase - player.Value;

    const int UntilNextUpkeepBase = int.MaxValue - 320;

    /// <summary>The end of "until the end of your next upkeep" (Halfdane): as that upkeep begins it becomes <see cref="UntilThisUpkeepEnds"/>, over as the next step begins.</summary>
    public static int UntilEndOfNextUpkeepOf(PlayerId player) => UntilEndOfNextUpkeepBase - player.Value;

    const int UntilEndOfNextUpkeepBase = int.MaxValue - 384;

    public const int UntilThisUpkeepEnds = int.MaxValue - 448;

    /// <summary>"Until that player's next turn": the duration with the player it names settled, so it can be told which turn ends it.</summary>
    static Duration OfThatPlayer(Duration duration, EffectContext ctx) =>
        duration is UntilPhase { Phase: { Phase: "Turn", Next: true, Whose: (Reference or PlayerSelector { Kind: PlayerKind.OwnerOf }) and var whose } } until && Resolver.Players(whose, ctx) is [var named]
            ? until with { Phase = until.Phase with { Whose = new PinnedTargets([TargetRef.Of(named)]) } } : duration;

    /// <summary>The end of a triggered ability that lasts for the combat (CombatEnded).</summary>
    public const int UntilCombatEnds = int.MaxValue - 192;

    /// <summary>The number of <paramref name="player"/>'s next turn after this one, in turn order.</summary>
    static int NextTurnOf(GameState state, PlayerId player)
    {
        var order = state.TurnOrderFrom(state.ActivePlayer).ToList();
        var at = order.IndexOf(player);
        return state.Turn + (at <= 0 ? order.Count : at);
    }

    /// <summary>An effect with a duration given by the words around it ("until end of turn, …", "… for as long as …"): set on any effect that has an unset one.</summary>
    /// <summary>Notes on tokens what made them, for "tokens created with this enchantment".</summary>
    static void CreatedWith(Game game, EffectContext ctx, IEnumerable<ObjectId> tokens)
    {
        if (ctx.Source is not { } maker)
            return;
        foreach (var token in tokens)
            game.Emit(new ChoiceRecorded(token, "CreatedWith", MakerNote(game.State, maker, ctx.BlinkedSource == maker)));
    }

    /// <summary>What a token notes of the permanent that made it: which it is, and which time on the battlefield (come back, it is a new object, rule 400.7).</summary>
    public static string MakerNote(GameState state, ObjectId maker, bool blinked) =>
        $"{maker.Value}@{(state.Object(maker) is { } obj ? obj.ZoneChangeCount - (blinked ? 2 : obj.Zone == Zone.Battlefield ? 0 : 1) : 0)}";

    /// <summary>
    /// "You may cast it", its costs to be paid, with no time named: cast then and there or not at all (Vaan, Toshiro Umezawa). Not
    /// "you may cast it this turn" (but for "if you haven't cast a spell this turn, you may cast that card", Conduit of Worlds), nor a play of a land ("until you exile a nonland card" names no time). "… and mana of any type can be spent to cast it" is cast now too, with any mana.
    /// </summary>
    static bool CastsNow(Optional optional) =>
        // "Whenever another phoenix you control dies, you may cast this card from your graveyard" (Syrix, Sproutback Trudge): likewise.
        optional.Effect is MayPlayFrom { Free: false, Duration: null, Among: null, Plays: [{ Verb: "Cast", What: Self }], From.Zone: nameof(Zone.Graveyard) }
        || (optional.Effect is Sequence { Steps: [var cast, SpendManaAsThough { Spent: null }] } ? cast : optional.Effect) is PlayCard { Free: false, Duration: null } or RiddenPlay { Play: { Free: false, Duration: null } }
        && LineText.TryGetValue(optional, out var said) && said.Contains("may cast", StringComparison.OrdinalIgnoreCase)
        && System.Text.RegularExpressions.Regex.Replace(said, "mana of any (type|color) can be spent|until (you|they|that player) (exiles?|reveals?)|gets [^ ]+ until end of turn|if you haven't cast a spell this turn|can't cast additional spells this turn", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase) is var timed
        && !LaterWords.Any(x => timed.Contains(x, StringComparison.OrdinalIgnoreCase));

    static readonly string[] LaterWords = ["mana of any", "this turn", "until ", "as long as", "may play", "during"];

    /// <summary>
    /// "You destroy four lands you control" (Burning of Xinye): an indestructible one is no choice, as its ruling says (608.2d: what is impossible
    /// can't be chosen). What is aimed at, every one, or "up to one" stays as it is said.
    /// </summary>
    static Selector Destructible(Selector objects) =>
        objects is ObjectSelector { Quantifier: Quantifier.Count, UpTo: false, Filter: { Zone: null, Controller: not null } filter } chosen && filter.Kinds is not [{ Value: nameof(ObjectKind.Pile) }]
            ? chosen with { Filter = filter with { With = [.. filter.With ?? [], new HasKeywords(["Indestructible"], Negated: true)] } } : objects;

    /// <summary>"You may cast that card this turn": the permission for the cards named, or the cast now, carrying <paramref name="rider"/> to the spell.</summary>
    static EffectContext Play(PlayCard play, SpellRider rider, EffectContext ctx)
    {
        var (game, state) = (ctx.Game, ctx.State);
        var player = play.Player is null ? ctx.Controller : Resolver.Players(play.Player, ctx).FirstOrDefault(ctx.Controller);
        // "You may play one of the exiled cards": each of them, until one is played (Game.Take).
        var oneOf = play.Card is ObjectSelector { Quantifier: Quantifier.Count, Count: Fixed { Value: 1 }, UpTo: false } single
            && (single.Filter?.With?.Any(x => x is Related { Relation: Relation.Among }) == true
                // "Until the end of your next turn, you may cast an instant or sorcery spell from among those exiled cards" (Chandra, Hope's Beacon).
                || play.Duration is not null && single.Filter?.Qualifiers?.Any(x => x is { Vocabulary: "FromAmongCards", Quality: "AmongThem" }) == true
                // "You may play a card from exile with a discovery counter on it this turn" (Lara Croft): likewise, whichever it is then.
                || play.Duration is ThisTurn && single.Filter is { Zone.Zone: nameof(Zone.Exile), With: [WithCounters] }
                // "You may cast an artifact spell from among them this turn" (Chiss-Goria, Forge Tyrant), "you may cast a creature spell from your
                // graveyard this turn" (Chainer, Nightmare Adept): which one is said as it's cast.
                || play.Duration is ThisTurn or UntilPhase { Phase: { Phase: "EndOfTurn", Next: false } });
        // "You may play a card exiled with {this}" (Raphael, Most Attitude), "you may cast an instant or sorcery spell from among them" (Muse
        // Vortex): one of those, whichever it is.
        var oneOfThose = play.Card is ObjectSelector { Quantifier: Quantifier.Any, Count: null, Filter.With: { } among } && among.Any(x => x is Related { Relation: Relation.ExiledWith or Relation.Among });
        // "You may play up to two of those cards until the end of your next turn" (March of Reckless Joy): any of them, until two are played.
        var most = play is { Duration: not null, Card: ObjectSelector { Quantifier: Quantifier.Count, Count: Fixed { Value: > 1 and var played }, UpTo: true } } ? played : 1;
        oneOf |= most > 1;
        var cards = play.Card is Self ? (ctx.Source is { } own ? [own] : [])
            // "A legendary spell from your hand, from your graveyard, or from among cards you own in exile" (Kaya the Inexorable): one, of all those.
            : play.Card is Union { Conjunction: Connective.Or, Members: { } places } && places.All(x => x is ObjectSelector { Quantifier: Quantifier.Count, Count: Fixed { Value: 1 } })
                ? Resolver.Choose(places.SelectMany(x => Resolver.Objects((ObjectSelector)x with { Quantifier = Quantifier.All, Count = null }, ctx)).Where(id => state.Object(id)?.Card.IsLand == false).Distinct().ToImmutableList(), 1, false, ctx)
            : oneOf ? Resolver.Objects(SpellsFromZone(play.Card) is ObjectSelector all ? all with { Quantifier = Quantifier.All, Count = null } : play.Card, ctx)
            // "You may cast a spell with mana value 4 or less from your hand" (Baral's Expertise): which one is the player's.
            : SpellsFromZone(play.Card) is ObjectSelector { Quantifier: Quantifier.Count } counted ? Resolver.ForEffect(counted, ctx)
            : Resolver.Objects(SpellsFromZone(play.Card), ctx);
        // "Any number of spells with total mana value 10 or less": of those picked, the ones that keep within it (each alone fits).
        if (play.Card is ObjectSelector { Filter: { } totaled })
            cards = Filters.WithinTotal(state, totaled, cards.Select(TargetRef.Of), q => Quantities.Evaluate(q, ctx)).Select(x => x.Object.Value).ToImmutableList();
        // "Until end of turn, you may cast that card" (Ragavan) with a land exiled: a land is never cast, and "cast" doesn't let it be played.
        if (play.CastOnly == true)
            cards = cards.Where(id => state.Object(id) is not { Card: { IsLand: true, Back: null or { IsLand: true } } }).ToImmutableList();
        // "You may cast that card from exile": only where it is.
        if (play.From is { } from && Enum.TryParse<Zone>(from, out var fromZone))
            cards = cards.Where(id => state.Object(id)?.Zone == fromZone).ToImmutableList();
        if (play.Duration is not (UntilPhase { Phase.Phase: "AnotherExiledWithThis" } or UntilPhase { Phase: { Phase: "EndOfCombat", Next: true, Whose: PlayerSelector { Kind: PlayerKind.You } } } or DuringPhase { Phase: { Phase: "Turn", Next: true, Whose: null or PlayerSelector { Kind: PlayerKind.You } } })
            && UntilTurn(play.Duration, state, ctx.Controller) is null)
            return Skipped(game, play, "play duration", ctx);
        // "Each player may play the cards they exiled this way": each player the cards they own.
        if (play.Player is PlayerSelector { Kind: PlayerKind.EachPlayer or PlayerKind.Players })
        {
            foreach (var owned in cards.GroupBy(id => state.Object(id)?.Owner).Where(g => g.Key is not null))
                game.GrantPlay(play, owned.ToImmutableList(), owned.Key.Value, ctx, rider: rider);
            return cards.Count > 0 ? ctx with { Last = cards.Select(TargetRef.Of).ToImmutableList() } : ctx;
        }
        var wereIn = cards.ToDictionary(id => id, id => state.Object(id)?.Zone);
        game.GrantPlay(play, cards, player, ctx, rider: rider, oneOf: (oneOf || oneOfThose) && cards.Count > most, most: most);
        // "Then put all cards exiled this way that weren't cast into your graveyard" (Epic Experiment): one that could have been cast, or was
        // picked to be, and wasn't is of the rest too.
        if (play is { Free: true, Duration: null } && ctx.Binds.TryGetValue("#rest", out var notOffered))
            ctx.Binds["#rest"] = notOffered.Concat(cards.Where(id => wereIn[id] is Zone.Library or Zone.Exile && game.State.Object(id)?.Zone == wereIn[id]).Select(TargetRef.Of)).Distinct().ToImmutableList();
        return cards.Count > 0 ? ctx with { Last = cards.Select(TargetRef.Of).ToImmutableList() } : ctx;
    }

    /// <summary>A permission to play cards from a zone or from among some (MayPlayFrom) that the interpreter grants as plays.</summary>
    static bool PlaysFromHandled(MayPlayFrom from) =>
        from.Among is not null || from.Plays.All(x => x.What is Self) || from.Plays.All(x => x.What is Reference) || from.From is { Zone: nameof(Zone.Graveyard) or nameof(Zone.Exile) } && from.Plays.All(x => x.What is ObjectSelector);

    /// <summary>A MayPlayFrom granted as plays of the cards it names, each carrying <paramref name="rider"/> if any.</summary>
    static EffectContext PlayFrom(MayPlayFrom from, SpellRider rider, EffectContext ctx)
    {
        var (game, state) = (ctx.Game, ctx.State);
        var player = from.Player is null ? ctx.Controller : Resolver.Players(from.Player, ctx).FirstOrDefault(ctx.Controller);
        var cards = from.Among is { } among ? Resolver.Objects(among, ctx)
            : from.Plays.All(x => x.What is Self) ? (ctx.Source is { } own ? [own] : [])
            // "You may cast that card for as long as it remains exiled."
            : from.Plays.All(x => x.What is Reference) ? from.Plays.SelectMany(x => Resolver.Objects(x.What, ctx)).Distinct().ToImmutableList()
            : PlayableFrom(from, player, ctx);
        // "You may cast it from your graveyard as an adventure until the end of your next turn" (Mosswood Dreadknight).
        var asAdventure = from.Plays.All(x => x.What is ObjectSelector { Filter.Qualifiers: { } q } && q.Any(k => k.Quality == "Adventure"));
        // "You may cast spells from among those cards": no lands to cast, and only the kinds a qualified selector names.
        if (from.Among is not null)
            cards = asAdventure
                ? cards.Where(id => game.State.Object(id) is { Card: { Layout: CardLayout.Adventure, Back: not null } }).ToImmutableList()
                : cards.Where(id => game.State.Object(id) is { } card && from.Plays.Any(p =>
                    !(p.Verb == "Cast" && card.Card.IsLand)
                    && (p.What is not ObjectSelector { Filter: { } named } || named.Qualifiers is null && named.With is null && named.Kinds is not [{ Value: "Land" }] || game.PlayableBy(p, card, player, ctx.Source ?? id)))).ToImmutableList();
        // "You may play lands and cast spells from among cards exiled this way without paying their mana costs" (Gix):
        // with no duration, offer to play any exiled lands now (in that player's own turn, if land plays remain) before casting spells free now.
        if (from.Free && from.Duration is null && from.Plays.Any(p => p.Verb == "Play" && p.What is ObjectSelector { Filter.Kinds: [{ Value: "Land" }] }))
            foreach (var landId in cards.Where(id => game.State.Object(id) is { Card.IsLand: true, Zone: not (Zone.Battlefield or Zone.Stack) }).ToList())
                if (game.State.ActivePlayer == player && game.State.Player(player).LandsPlayedThisTurn < game.LandPlays(player)
                    && game.Decide(new YesNo(player, $"Play {game.State.Object(landId).Card.Name}?")).Yes)
                    game.Take(new PlayLand(landId), player);
        // "You may cast this card from exile" lasts as long as the card stays there; "you may play those cards" with no end stated, this turn.
        game.GrantPlay(new PlayCard(from.Player, from.Among ?? new Self(), from.From?.Zone, from.Free, from.Using, from.Duration) { CastOnly = from.Plays.All(x => x.Verb == "Cast") }, cards, player, ctx, rider: rider, indefinite: from.Among is null && from.Duration is null || from.Duration is While, asAdventure: asAdventure);
        return ctx;
            }

    static Effect WithDuration(Effect effect, Duration duration)
    {
        switch (effect)
        {
            case RiddenPlay ridden:
                return ridden with { Play = (PlayCard)WithDuration(ridden.Play, duration) };
            case RiddenPlayFrom ridingFrom:
                return ridingFrom with { Play = (MayPlayFrom)WithDuration(ridingFrom.Play, duration) };
            case Sequence sequence:
                return new Sequence(sequence.Steps.Select(x => WithDuration(x, duration)).ToList());
            // "Until end of turn, double target creature's power X times" (Exponential Growth): each time for that long.
            case ForEachOf { Effect: not null } times:
                return times with { Effect = WithDuration(times.Effect, duration) };
            // "Until end of turn, you may play that card": a permission held for that long is the "may" itself, used or not as its
            // player plays; not a yes or no asked as the effect resolves, whose no would lose it.
            case Optional { Effect: PlayCard or RiddenPlay or MayPlayFrom { Free: false } or RiddenPlayFrom { Play.Free: false } } mayPlay when duration is not null:
                return WithDuration(mayPlay.Effect, duration);
            case Optional { Effect: LookAt { AnyTime: true } } looking when duration is not null:
                return new Lasting(looking, duration);
            case Optional optional:
                return SaidAs(optional, optional with { Effect = WithDuration(optional.Effect, duration) });
            // "Until end of turn, that permanent becomes saddled if it's a mount and becomes an artifact creature if it's a vehicle."
            case Conditional { Then: not null } conditional:
                return conditional with { Then = WithDuration(conditional.Then, duration) };
            // "Until end of turn, target permanent … becomes your choice of a 1/1 frog or a 4/4 octopus": each of them for that long.
            case ChoiceOf { Options: { } eachOption } choice:
                return choice with { Options = eachOption.Select(x => WithDuration(x, duration)).ToList() };
            // A granted ability has no time of its own: it is held under the one it is given for.
            case GrantAbility grant when duration is not null:
                return new Lasting(grant, duration);
            case LoseAllAbilities lose when duration is not null:
                return new Lasting(lose, duration);
            case SetStats set when duration is not null:
                return new Lasting(set, duration);
        }
        var property = effect.GetType().GetProperty("Duration");
        if (property is null || !property.CanWrite || property.GetValue(effect) is not null)
            return effect;
        var copy = (Effect)effect.GetType().GetMethod("<Clone>$")!.Invoke(effect, null);
        property.SetValue(copy, duration);
        return copy;
    }

    /// <summary>Objects for a selector where a player chooses them ("sacrifice a creature"): the filter's matches narrowed to the player's own, chosen down to the count.</summary>
    static ImmutableList<ObjectId> ChooseFromSelector(Selector selector, PlayerId player, EffectContext ctx, string prompt, bool mustControl, IReadOnlyCollection<ObjectId> taken = null, IReadOnlyList<Selector> later = null, bool mayPass = false)
    {
        // "Sacrifice a creature and a swamp", "sacrifice this creature and any number of other creatures": each part in
        // turn, none chosen twice, and each choice one that leaves the parts after it something of their own.
        if (selector is Union { Conjunction: Connective.And } parts)
        {
            List<ObjectId> chosen = [];
            for (var i = 0; i < parts.Members.Count; i++)
                chosen.AddRange(ChooseFromSelector(parts.Members[i], player, ctx, prompt, mustControl, chosen, parts.Members.Skip(i + 1).ToList()));
            return chosen.ToImmutableList();
        }
        ImmutableList<TargetRef> Choosable(ObjectSelector objects) =>
            Resolver.Candidates(objects.Filter, ctx)
                .Where(obj => (!mustControl || obj.Controller == player) && Filters.Matches(ctx.State, objects.Filter, obj, ctx.Controller, ctx.Source, objects.Other ? ctx.Source : null, ctx: ctx))
                // "Players can't sacrifice creatures to cast spells or activate abilities": not among what a cost may take.
                .Where(obj => !(mustControl && ctx.Game is { PayingCosts: true } paying && paying.CantSacrificeAsCost(player, obj)))
                // "This artifact can't be sacrificed": a permanent that can't be sacrificed can't be chosen to be (701.21a).
                .Where(obj => !(mustControl && Characteristics.Of(ctx.State, obj).Cant("BeSacrificed")))
                .Where(obj => taken?.Contains(obj.Id) != true && (later is not { Count: > 0 } || LeavesEnough(obj.Id, taken, later, player, ctx, mustControl)))
                .Select(x => TargetRef.Of(x.Id)).ToImmutableList();
        // "Sacrifices a plains or a white permanent" (Omen of Fire): one of all that is either.
        if (selector is Union { Conjunction: Connective.Or } either && either.Members.All(x => x is ObjectSelector { Quantifier: Quantifier.Any }))
        {
            var pool = either.Members.Cast<ObjectSelector>().SelectMany(Choosable).Distinct().ToImmutableList();
            var one = pool.Count > 1 && ctx.Game.Decide(new ChooseTargets(player, prompt, pool, 1, 1)).Targets?.Where(pool.Contains).ToImmutableList() is { Count: > 0 } picked ? picked : pool;
            return one.Take(1).Select(x => x.Object.Value).ToImmutableList();
        }
        if (selector is ObjectSelector { Quantifier: Quantifier.Any or Quantifier.Count } objects)
        {
            var anyNumber = objects.Count is Special { Kind: "AnyNumber" };
            var count = objects.Quantifier == Quantifier.Any ? 1 : anyNumber ? int.MaxValue : Quantities.Evaluate(objects.Count, ctx) ?? 1;
            var candidates = Choosable(objects);
            if (candidates.Count == 0)
                return [];
            if (anyNumber)
            {
                var picked = ctx.Game.Decide(new ChooseTargets(player, prompt, candidates, 0, candidates.Count)).Targets ?? [];
                return picked.Where(x => x.IsObject && candidates.Contains(x)).Select(x => x.Object.Value).Distinct().ToImmutableList();
            }
            // "You may sacrifice one or more Treasures" (Swashbuckler Extraordinaire, Radiant Lotus): as many as the player likes, one at least.
            if (objects.Count is Special { Kind: "OneOrMore" } && candidates.Count > 1)
            {
                var some = ctx.Game.Decide(new ChooseTargets(player, prompt, candidates, 1, candidates.Count)).Targets?.Where(candidates.Contains).Distinct().ToImmutableList() ?? [];
                return (some.Count > 0 ? some : candidates.Take(1)).Select(x => x.Object.Value).ToImmutableList();
            }
            var take = Math.Min(count, candidates.Count);
            // "Sacrifices all lands they control except for three" with three or fewer: none.
            if (take <= 0)
                return [];
            // "Sacrifice a land of an opponent's choice" (Demonic Hordes): another player says which.
            if (objects.Filter?.With?.OfType<ChosenBy>().FirstOrDefault() is { Player: PlayerSelector { Kind: PlayerKind.AnyOpponent } }
                && ctx.State.OpponentsOf(ctx.Controller).FirstOrDefault(player) is var chooser && chooser != player)
                (player, prompt) = (chooser, $"Choose what {ctx.State.Player(player).Name} gives up");
            // "Each player secretly votes for up to one creature": or for none. "Sacrifice up to three Zombies" (Ravenous Rotbelly): as many as the player likes.
            if (mayPass || objects.UpTo)
                return (ctx.Game.Decide(new ChooseTargets(player, prompt, candidates, 0, take)).Targets ?? []).Where(candidates.Contains).Select(x => x.Object.Value).Take(take).ToImmutableList();
            var chosen = candidates.Count <= take ? candidates : ctx.Game.Decide(new ChooseTargets(player, prompt, candidates, take, take)).Targets ?? candidates.Take(take).ToImmutableList();
            return chosen.Where(x => x.IsObject).Select(x => x.Object.Value).Take(take).ToImmutableList();
        }

        return Resolver.Objects(selector, ctx).Where(id => (!mustControl || ctx.State.Object(id)?.Controller == player) && taken?.Contains(id) != true).ToImmutableList();
    }

    /// <summary>Whether, with <paramref name="candidate"/> taken too, each of the parts still to choose has objects of its own.</summary>
    static bool LeavesEnough(ObjectId candidate, IReadOnlyCollection<ObjectId> taken, IReadOnlyList<Selector> later, PlayerId player, EffectContext ctx, bool mustControl)
    {
        List<IReadOnlyList<ObjectId>> slots = [];
        foreach (var part in later)
            switch (part)
            {
                case Self:
                    slots.Add(ctx.Source is { } self && (!mustControl || ctx.State.Object(self)?.Controller == player) ? [self] : []);
                    break;
                case ObjectSelector { Quantifier: Quantifier.Any or Quantifier.Count } objects when objects.Count is not Special { Kind: "AnyNumber" }:
                {
                    var matching = Resolver.Candidates(objects.Filter, ctx)
                        .Where(obj => (!mustControl || obj.Controller == player) && Filters.Matches(ctx.State, objects.Filter, obj, ctx.Controller, ctx.Source, objects.Other ? ctx.Source : null, ctx: ctx))
                        .Select(x => x.Id).ToList();
                    var wanted = objects.Quantifier == Quantifier.Any ? 1 : Quantities.Evaluate(objects.Count, ctx) ?? 1;
                    for (var i = 0; i < wanted; i++)
                        slots.Add(matching);
                    break;
                }
            }
        // "Each player sacrifices an artifact, a creature, an enchantment, a land, and a planeswalker": a part they have nothing
        // for (no planeswalker) is just not done, and doesn't stop the others; nor do parts that couldn't all be filled anyway.
        slots.RemoveAll(slot => slot.All(id => taken?.Contains(id) == true));
        if (!Game.Assignable(slots, new HashSet<ObjectId>(taken ?? [])))
            return true;
        return Game.Assignable(slots, new HashSet<ObjectId>([.. taken ?? [], candidate]));
    }

    /// <summary>Pays a cost of several parts ("{2}, pay 2 life") all at once, if every part can be paid (and, with a <paramref name="ask"/> prompt, the payer agrees).</summary>
    /// <summary>
    /// A cost as mana where it names an object's mana cost ("unless you pay its mana cost", "its mana cost reduced by {2}"):
    /// the object the effect speaks of, else the source; any other cost as it is.
    /// </summary>
    static Cost Stated(Cost cost, EffectContext ctx)
    {
        // More mana than there can be: no player is asked for it.
        const string Unpayable = "{1000000}";
        if (cost is not PayManaCostOf of)
            return cost;
        var named = of.Of is null or Self ? null : Resolver.Objects(of.Of, ctx).Select(ctx.State.Object).FirstOrDefault(x => x is not null);
        var owner = named ?? (ctx.Source is { } source ? ctx.State.Object(source) ?? ctx.State.LastKnownOf(source) : null);
        if (owner is null)
            return cost;
        // "Unless they pay that creature's mana cost" of one without a mana cost (a token): a cost that can't be paid (118.6).
        if (owner.Card.NoManaCost || owner.FaceDown && owner.Zone == Zone.Battlefield)
            return new PayMana([Unpayable]);
        var mana = owner.Card.ManaCost with { X = 0 };
        // "Pay that spell's mana cost": a spell on the stack has its x as chosen.
        if (owner.Zone == Zone.Stack && owner.Card.ManaCost.X > 0 && ctx.State.Stack.LastOrDefault(x => x.Spell == owner.Id) is { X: > 0 } cast)
            mana = mana.AdjustGeneric(owner.Card.ManaCost.X * cast.X);
        if (of.Less is { Count: > 0 } less)
            mana = mana.AdjustGeneric(-ManaCost.Parse(string.Concat(less)).ManaValue);
        return new PayMana([mana.ToString()]);
    }

    static bool PayCompound(Game game, PlayerId payer, CompoundCost compound, EffectContext ctx, string ask)
    {
        var state = game.State;
        var mana = ManaCost.Free;
        var withMana = false;
        var life = 0;
        List<Effect> actions = [];
        foreach (var part in compound.Parts)
            switch (KeywordAbilities.CostOf(part))
            {
                case PayMana symbols:
                    mana = mana.Plus(ManaCost.Parse(string.Concat(symbols.Symbols)));
                    withMana = true;
                    break;
                case PayLife lifeCost:
                    life += Quantities.Evaluate(lifeCost.Amount, ctx) ?? 0;
                    break;
                case ActionCost { Action: var action }:
                    actions.Add(action);
                    break;
                default:
                    game.Skip(part, "compound cost part");
                    return false;
            }
        if (withMana && !ManaPayment.CanPay(state, payer, mana) || state.Player(payer).Life < life || actions.Any(a => !game.ActionPayable(a, payer, ctx.Source, ctx.X)))
            return false;
        if (ask is not null && !game.Decide(new YesNo(payer, ask)).Yes)
            return false;
        if (withMana && !game.PayMana(payer, mana))
            return false;
        if (life > 0)
            game.ChangeLife(payer, -life, "cost");
        // ("The discarded card" after "you may pay {1}{r} and discard a card. If you do, …": what each part took, kept for what follows.)
        foreach (var action in actions)
            if (Execute(action, ctx with { Controller = payer }).Affected is { } took && ThisWayOf(action) is { } way && ctx.Bindings is { } kept)
                kept[ThisWayKey(way)] = took;
        return true;
    }

    /// <summary>"Pay {r}{r} or 2 life": the payer picks one of the options they can pay (asked first when <paramref name="ask"/> is given), or pays nothing.</summary>
    static bool PayChoice(Game game, PlayerId payer, CostChoice choice, EffectContext ctx, string ask, string otherwise = null)
    {
        var state = game.State;
        bool Payable(Cost option) => KeywordAbilities.CostOf(option) switch
        {
            PayMana mana => ManaPayment.CanPay(state, payer, ManaCost.Parse(string.Concat(mana.Symbols))),
            PayLife life => state.Player(payer).Life >= (Quantities.Evaluate(life.Amount, ctx) ?? 0),
            ActionCost { Action: var action } => game.ActionPayable(action, payer, ctx.Source, ctx.X),
            CompoundCost => true,
            _ => false,
        };
        var options = choice.Options.Where(Payable).ToList();
        if (options.Count == 0)
            return false;
        if (ask is not null && !game.Decide(new YesNo(payer, ask) { Shown = Offered(options) is { } offer && otherwise is not null ? $"{offer}? If you don't, {otherwise}." : null }).Yes)
            return false;
        var picked = options.Count == 1 ? options[0] : options[Math.Clamp(game.Decide(new ChooseOne(payer, "Choose a cost to pay", options.Select(Game.CostText).ToImmutableList())).Index, 0, options.Count - 1)];
        return PayCompound(game, payer, picked is CompoundCost compound ? compound : new CompoundCost([picked]), ctx, null);
    }

    /// <summary>The costs a player may pay, in words: "Sacrifice a nonland permanent or discard a card"; null where one has no words of its own.</summary>
    static string Offered(IReadOnlyList<Cost> options)
    {
        var said = options.Select(x => KeywordAbilities.CostOf(x) is PayMana ? $"pay {Game.CostText(x)}" : Game.CostText(x)).ToList();
        if (said.Any(x => !x.Contains(' ')))
            return null;
        var all = string.Join(" or ", said.Select(x => char.ToLowerInvariant(x[0]) + x[1..]));
        return char.ToUpperInvariant(all[0]) + all[1..];
    }

    /// <summary>What an effect will do to <paramref name="payer"/> if they don't pay, in its numbers now ("Osseous Sticktwister deals 2 damage to you"); null where that isn't plain.</summary>
    static string Outcome(Effect effect, EffectContext ctx, PlayerId payer)
    {
        bool Hits(Selector who) => who is not null && Resolver.Players(who, ctx).Contains(payer);
        return effect switch
        {
            DealDamage { Source: null or Self, Portions: [{ To: PlayerSelector to } portion] } when Hits(to) && Quantities.Evaluate(portion.Amount, ctx) is { } damage
                && ctx.Source is { } source && (ctx.State.Object(source) ?? ctx.State.LastKnownOf(source)) is { FaceDown: false } from => $"{from.Card.Name.Split(" // ")[0]} deals {damage} damage to you",
            LoseLife { Player: var loser } loss when Hits(loser) && Quantities.Evaluate(loss.Amount, ctx) is { } life => $"you lose {life} life",
            _ => null,
        };
    }

    public static string Describe(IrNode node) =>
        Plainly(node) ?? node switch
        {
            PayCost { Cost: { } due } => "Pay " + PayingFor(due),
            Cost cost => Game.CostText(cost),
            Effect effect when ChoiceWords.InWords(effect) is { } words => words,
            _ => node?.GetType().Name ?? "nothing",
        };

    /// <summary>A cost after the word "pay": "{W/B}", "3 life".</summary>
    static string PayingFor(Cost cost) => Game.CostText(cost) is var text && text.StartsWith("pay ", StringComparison.OrdinalIgnoreCase) ? text[4..] : text;

    /// <summary>What a node does as its line or a few plain kinds say it; null where only its kind is known.</summary>
    internal static string Plainly(IrNode node) =>
        Printed(node) is { } line ? EffectPart(line)
        // "Surveil 1", "Scry 2" rather than the node's kind.
        : node is KeywordAction { Actions: { Count: > 0 } actions } ? string.Join(", ", actions.Select(a => a.Amount is Fixed { Value: var n } ? $"{a.Keyword} {n}" : a.Keyword))
        // Granted pump abilities (Draconic Destiny's "{1}: this creature gets +1/+0 until end of turn") have no printed line of their own.
        : node is Pump pump ? DescribePump(pump)
        // Granted mana abilities (Goldspan Dragon's Treasures, an Eldrazi Scion's "sacrifice this creature: add {c}") read
        // "Add two mana of any one color", not "AddMana".
        : node is AddMana { Options: { Count: > 0 } options } ? "Add " + string.Join(" or ", options.Select(DescribeMana))
        : node is LetVariable { Effect: AddMana { Options: { Count: > 0 } ofThatMany } } ? "Add " + string.Join(" or ", ofThatMany.Select(DescribeMana))
        // Granted simple effects (Compulsory Rest's "{2}, sacrifice this creature: you gain 2 life") read in words, not IR node names.
        : node is GainLife { Amount: Fixed { Value: var gained } } ? $"Gain {gained} life"
        : node is LoseLife { Amount: Fixed { Value: var lost } } ? $"Lose {lost} life"
        : node is Draw { Count: Fixed { Value: var drawn } } ? (drawn == 1 ? "Draw a card" : $"Draw {drawn} cards")
        : node is DealDamage { Portions: [{ Amount: Fixed { Value: var dmg } }] } ? $"Deal {dmg} damage"
        : node is PutCounters { Counters: { Kind: { } counterKind, Count: Fixed { Value: var put } } } ? $"Put {(put == 1 ? "a" : put.ToString())} {counterKind} counter{(put == 1 ? "" : "s")}"
        : node is Discard { Count: Fixed { Value: 1 } } ? "Discard a card"
        : node is Untap ? "Untap"
        : node is Tap ? "Tap"
        : node is Destroy ? "Destroy"
        // ("You put two +1/+1 counters, opponent: draw a card", Gluntch: where the one names who does it, the other does too.)
        : node is Sequence { Steps: [PlayerDoes { Player: PlayerSelector }, Draw { Player: PlayerSelector { Kind: PlayerKind.You or PlayerKind.EachOpponent } } second] pair } ? $"{Describe(pair[0])}, {(Describe(new PlayerDoes(second.Player, second with { Player = null })) is var other ? char.ToLowerInvariant(other[0]) + other[1..] : "")}"
        // "Deal 1 damage, gain 1 life" (what Sanctum Lurker gives planeswalkers), not "Sequence".
        : node is Sequence { Steps: { Count: > 0 } steps } && steps.Select(Describe).ToList() is var said ? said[0] + string.Concat(said.Skip(1).Select(x => ", " + char.ToLowerInvariant(x[0]) + x[1..]))
        // "Exile the top card of your library" (Thought Lash's cumulative upkeep), not just "Exile".
        : node is Exile { Objects: ObjectSelector { Filter: { Qualifiers: [{ Quality: "Top" }], Zone: { Zone: "Library", Owner: PlayerSelector { Kind: PlayerKind.You } } }, Count: var topCount } }
            ? (topCount is null or Fixed { Value: 1 } ? "Exile the top card of your library" : topCount is Fixed { Value: var top } ? $"Exile the top {top} cards of your library" : "Exile cards from the top of your library")
        : node is Exile ? "Exile"
        : node is Sacrifice ? "Sacrifice"
        // ChoiceOf options choosing from different zones (Agonizing Remorse: nonland card from hand vs card from graveyard).
        : node is ChooseCards choose ? DescribeChooseCards(choose)
        : null;

    static string DescribeChooseCards(ChooseCards choose)
    {
        var quals = choose.Filter?.Qualifiers is { Count: > 0 } qs
            ? string.Join(" ", qs.Select(q => (q.Negated ? "non" : "") + q.Quality.ToLowerInvariant())) + " "
            : "";
        var from = choose.From is ObjectSelector { Filter.Zone.Zone: { } z } ? $" from {z.ToLowerInvariant()}" : "";
        var n = choose.Count is Fixed { Value: var count } ? count : 1;
        return $"Choose {(n == 1 ? "a" : n.ToString())} {quals}card{(n == 1 ? "" : "s")}{from}";
    }

    /// <summary>
    /// "Until your next turn, target creature gets -3/-0, up to one other target creature gets -2/-0, and …" (Blue Dragon); "until
    /// end of turn, that creature gets +2/+0. If it's red, it gains trample …" (Aurelia, Exemplar of Justice): the duration said
    /// once at the front holds for each buff after it lowered with none of its own, which would otherwise last for good.
    /// </summary>
    static IReadOnlyList<Effect> CarryBuffDuration(IReadOnlyList<Effect> steps)
    {
        Duration carried = null;
        List<Effect> folded = null;
        for (var i = 0; i < steps.Count; i++)
        {
            var step = steps[i];
            if (step is Pump { Duration: { } duration })
                carried = duration;
            Effect changed = step switch
            {
                Pump { Duration: null } bare when carried is not null => bare with { Duration = carried },
                Conditional { Then: Pump { Duration: null } inner, Else: null } gated when carried is not null => gated with { Then = inner with { Duration = carried } },
                _ => null,
            };
            if (changed is null)
                continue;
            folded ??= [.. steps];
            folded[i] = changed;
        }
        return folded ?? steps;
    }

    /// <summary>
    /// "Search your library for a rune card, reveal it, and put it into your hand. If you search your library this way, shuffle"
    /// (Runeforge Champion; Bribery, Acquire, Tithe and 64 more): a search lowered with nothing of its own to do with the card
    /// put it into the hand and shuffled, then the next steps moved it from hand to wherever, and shuffled again. The move
    /// of "those" that follows (past a reveal of them) is the search's placement, and a shuffle after it its ending.
    /// </summary>
    static IReadOnlyList<Effect> FoldBareSearch(IReadOnlyList<Effect> steps)
    {
        for (var i = 0; i < steps.Count; i++)
        {
            var optional = steps[i] as Optional;
            if ((optional?.Effect ?? steps[i]) is not SearchLibrary { Placement: null, Ending: null } search)
                continue;
            var j = i + 1;
            var reveal = false;
            while (j < steps.Count && steps[j] is Reveal { What: ObjectSelector { Quantifier: Quantifier.Those } })
            {
                reveal = true;
                j++;
            }
            if (j >= steps.Count || steps[j] is not ChangeZone { Objects: ObjectSelector { Quantifier: Quantifier.Those } } move)
                continue;
            Effect ending = j + 1 < steps.Count ? steps[j + 1] switch
            {
                Shuffle plain => plain,
                Conditional { If: Happened { Event: PlayerAction { Action: "SearchedLibrary" } }, Then: Shuffle searched, Else: null } => searched,
                _ => null,
            } : null;
            Effect folded = search with { Placement = move, Ending = ending, Reveal = search.Reveal || reveal };
            if (optional is not null)
                folded = SaidAs(optional, optional with { Effect = folded });
            return [.. steps.Take(i), folded, .. steps.Skip(j + (ending is null ? 1 : 2))];
        }
        return steps;
    }

    static string DescribeMana(ManaOption option) => option switch
    {
        ManaAmount { Count: null, Symbols: var symbols } => string.Concat(symbols.Select(x => x.ToUpperInvariant())),
        ManaChoice { Choice: var choice, Count: var count } => (count is Fixed { Value: var n } ? n switch { 1 => "one", 2 => "two", 3 => "three", _ => n.ToString() } : "X")
            + " mana of " + choice switch { "AnyColor" => "any color", "AnyOneColor" => "any one color", "AnyCombination" => "any combination of colors", _ => choice.ToLowerInvariant() },
        _ => "mana",
    };

    static string DescribePump(Pump pump)
    {
        var parts = new List<string>();
        if (pump.Power is Fixed { Value: var p } && pump.Toughness is Fixed { Value: var t })
        {
            if (pump.Remove) (p, t) = (-p, -t);
            parts.Add($"{(p >= 0 ? "+" : "")}{p}/{(t >= 0 ? "+" : "")}{t}");
        }
        // "Has base power 1 or base toughness 1" (Vhati il-Dal): which of them.
        if (pump.BaseStats is { Power: null, Toughness: Fixed } or { Power: Fixed, Toughness: null })
            parts.Add(pump.BaseStats.Power is Fixed { Value: var basePower } ? $"base power {basePower}" : $"base toughness {((Fixed)pump.BaseStats.Toughness).Value}");
        if (pump.Keywords is { Count: > 0 } kws)
            parts.Add((pump.Remove ? "loses " : "gains ") + string.Join(", ", kws.Select(k => Plain(k.Keyword))));
        if (parts.Count == 0)
            return "Pump";
        var suffix = pump.Duration is UntilPhase { Phase.Phase: "EndOfTurn" } ? " until end of turn" : "";
        return string.Join(" and ", parts) + suffix;
    }

    /// <summary>
    /// The printed line of an activated or loyalty ability, noted on its effect as the card's lines are read
    /// (CardDefinition.NoteModeTexts), cost and all: "{R}, {T}, Exile two cards from your graveyard: This creature deals 2
    /// damage to any target." Null when it isn't known.
    /// </summary>
    /// <summary>The options of a choice that can be done; all of them when none can.</summary>
    static IReadOnlyList<Effect> PossibleOptions(IReadOnlyList<Effect> options, EffectContext ctx) =>
        options.Count > 1 && options.Where(x => Possible(x, ctx)).ToList() is { Count: > 0 } open && open.Count < options.Count ? open : options;

    /// <summary>
    /// Whether an option may be chosen (608.2d: not one that's impossible): a card to discard, a permanent to sacrifice, a card or
    /// permanent to exile there is none of. What can't be told is possible.
    /// </summary>
    static bool Possible(Effect option, EffectContext ctx)
    {
        bool Any(Selector objects) => objects is not ObjectSelector { Quantifier: Quantifier.Any or Quantifier.Count, Filter: { } filter } one || filter.Qualifiers?.Any(q => q.Vocabulary is "Position" or "Provenance") == true
            || Resolver.Objects(one with { Quantifier = Quantifier.All, Count = null, UpTo = false, Binding = null }, ctx).Count > 0;
        switch (option)
        {
            case Sequence { Steps: [var first, ..] }:
                return Possible(first, ctx);
            case Discard { Count: Fixed { Value: > 0 }, UpTo: false, Filter: null } discard:
                return Resolver.Players(discard.Player ?? new PlayerSelector(PlayerKind.You), ctx).Any(p => ctx.State.Player(p).Hand.Count > 0);
            case Exile exile:
                return Any(exile.Objects);
            // "Reveal an artifact card you own from outside the game or choose one you own in exile" (Karn, the Great Creator).
            case ChangeZone { Objects: ObjectSelector { Filter.Zone.Zone: "OutsideTheGame" } outside }:
                return Any(outside);
            // "Return an enchantment card from your graveyard to your hand or unlock a locked door of a room you control" (Ghostly Dancers).
            case ChangeZone { Objects: ObjectSelector { Filter.Zone.Zone: "Graveyard" } buried }:
                return Any(buried);
            case UnlockDoors { OrLock: false } doors:
                return Resolver.Objects(doors.Rooms, ctx).Select(ctx.State.Object).Any(x => x is { Zone: Zone.Battlefield } && Game.LockedDoor(x) is not null);
            // ("A nonland card from it or a card from their graveyard", Agonizing Remorse: not the hand where it holds lands alone.)
            case ChooseCards { From: ObjectSelector { Quantifier: Quantifier.All, Filter.Zone.Zone: nameof(Zone.Exile) or nameof(Zone.Hand) or nameof(Zone.Graveyard) } there } among:
                return Resolver.Objects(there, ctx).Any(id => among.Filter is null || ctx.State.Object(id) is { } card && Resolver.PoolMatches(among.Filter with { Zone = null }, card, ctx));
            case Sacrifice { Objects: ObjectSelector { Quantifier: Quantifier.Any or Quantifier.Count, Filter: { Controller: null } filter } } sacrifice:
                var payers = Resolver.Players(sacrifice.Player ?? new PlayerSelector(PlayerKind.You), ctx);
                return ctx.State.Battlefield.Any(x => payers.Contains(x.Controller) && Filters.Matches(ctx.State, filter, x, x.Controller, ctx.Source, ctx: ctx));
            default:
                return true;
        }
    }

    /// <summary>
    /// The options of "… or …" as they read: Karn, the Great Creator's [−2] offered "Sequence" and "ChangeZone". Where an
    /// option has no printed text of its own, the printed sentence of the ability holding the choice, split at its "or"s,
    /// when that gives one part for each option.
    /// </summary>
    static ImmutableList<string> ChoiceLabels(ChoiceOf choice, IReadOnlyList<Effect> options, EffectContext ctx) =>
        ChoiceWords.Clear(PrintedLabels(choice, options, ctx), options, LineText.TryGetValue(choice, out var line) ? line : null, options.Count == choice.Options.Count, ctx.Acting is { } asked && asked != ctx.Controller);

    static ImmutableList<string> PrintedLabels(ChoiceOf choice, IReadOnlyList<Effect> options, EffectContext ctx)
    {
        var labels = options.Select(Describe).ToImmutableList();
        // "Each opponent secretly chooses silence or snitch, then the choices are revealed" (Prisoner's Dilemma): the names.
        if (options.Count == 2 && LineText.TryGetValue(choice, out var secret)
            && System.Text.RegularExpressions.Regex.Match(secret, @"\bsecretly chooses? (\w+) or (\w+)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase) is { Success: true } secrets)
            return [.. secrets.Groups.Values.Skip(1).Select(x => char.ToUpperInvariant(x.Value[0]) + x.Value[1..])];
        // "An opponent chooses one of those piles. Put that pile into your graveyard" (Abstract Performance): the cards of each, those
        // of a pile they can't see only counted.
        if (labels.Distinct().Count() == 1 && ctx.Game is { } piler && options.All(x => x is Sequence { Steps: [ChangeZone { Objects: Reference { Binding: { } pile } }, ..] } && ctx.Binds.ContainsKey(pile)))
            return options.Select(x => piler.ShownPile(ctx.Binds[((Reference)((ChangeZone)((Sequence)x).Steps[0]).Objects).Binding], ctx.Acting ?? ctx.Controller)).ToImmutableList();
        // (The first and second pile of Hostile Negotiations.)
        if (options.Count == 2 && options.All(x => x is TurnFace { Objects: Reference { Binding: "#pile1" or "#pile2" }, Direction: "FaceUp" }))
            return ["Turn the first pile face up", "Turn the second pile face up"];
        // "Both on top of your library or both on the bottom of your library": where the places are what tells the options apart.
        if (labels.Distinct().Count() == 1 && options.All(x => x is ChangeZone { To: not null }) && options.Select(x => PlaceWords(((ChangeZone)x).To)).ToImmutableList() is var places && places.Distinct().Count() == places.Count)
            labels = places;
        // "Return this card … to the battlefield face up or face down" (Deathmist Raptor).
        if (labels.Distinct().Count() == 1 && options.All(x => x is ChangeZone { To.Zone: nameof(Zone.Battlefield) }))
            labels = options.Select(x => ((ChangeZone)x).States?.Contains("FaceDown") == true ? "Face down" : "Face up").ToImmutableList();
        // "Choose a player with the most life or tied for most life. Target creature can't be blocked by creatures that player controls" (The Black Gate): the players.
        if (options.All(x => x is CombatRestriction { By: ObjectSelector { Filter.Controller.Player: not null } })
            && options.Select(x => Resolver.Players(((ObjectSelector)((CombatRestriction)x).By).Filter.Controller.Player, ctx)).ToList() is var each && each.All(x => x.Count == 1) && each.Select(x => x[0]).Distinct().Count() == options.Count)
            return each.Select(x => ctx.State.Player(x[0]).Name).ToImmutableList();
        // "Each opponent chooses fame or fortune. For each player who chose fame, …" (Seize the Spotlight offered "Sequence" and "Sequence"): the names.
        if (options.Count == 2 && (labels[0] == labels[1] || options.All(x => x is Sequence)) && LineText.TryGetValue(choice, out var saying)
            && System.Text.RegularExpressions.Regex.Match(saying, @"\bchooses? (\w+) or (\w+)\.", System.Text.RegularExpressions.RegexOptions.IgnoreCase) is { Success: true } named)
            return [.. named.Groups.Values.Skip(1).Select(x => char.ToUpperInvariant(x.Value[0]) + x.Value[1..])];
        // "Discard a card, then draw …", "sacrifice a permanent, then draw …": told apart by what they begin with.
        if (labels.Distinct().Count() == 1 && options.All(x => x is Sequence { Steps.Count: > 0 }))
            labels = options.Select(x => Describe(((Sequence)x).Steps[0])).ToImmutableList();
        // ("Choose an order for artifacts, creatures, and lands", Rite of Ruin: each order read out to its end.)
        if (options.Count > 2 && labels.Distinct().Count() < options.Count && options.All(x => x is Sequence { Steps: { Count: > 1 } acts } && acts.All(y => y is Sacrifice)))
            labels = options.Select(x => string.Join(", then ", ((Sequence)x).Steps.Select(Describe))).ToImmutableList();
        if (labels.Distinct().Count() == 1 && options.All(x => x is Exile { Objects: ObjectSelector }))
            labels = options.Select(x => ((ObjectSelector)((Exile)x).Objects).Filter?.Zone?.Zone is { } from && from != nameof(Zone.Battlefield) ? $"Exile a card from your {from.ToLowerInvariant()}" : "Exile a permanent").ToImmutableList();
        if (options.Count != choice.Options.Count || options.All(x => Printed(x) is not null) || ctx.Source is not { } source
            || ctx.State.Object(source) is not { } obj)
            return labels;
        var line = obj.Card.Abilities.Select(a => a switch
            {
                ActivatedAbility x => x.Effect,
                LoyaltyAbility x => x.Effect,
                TriggeredAbility x => x.Effect,
                SpellAbility x => x.Effect,
                _ => null,
            })
            .Where(e => e is not null && MTGRulesIR.Lowering.NodeWalker.Nodes(e).Any(n => ReferenceEquals(n, choice)))
            .Select(Printed).FirstOrDefault(x => x is not null);
        // Of a triggered ability that is one sentence, what follows its trigger ("When this creature enters, return an enchantment card
        // from your graveyard to your hand or unlock a locked door of a Room you control", Ghostly Dancers).
        if (line is null && LineText.TryGetValue(choice, out var said)
            && System.Text.RegularExpressions.Regex.Match(said, @"^(?:[^,.]*— )?(?:when|whenever|at) [^,.]*, (?<does>[^.]*)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase) is { Success: true } triggered)
            line = triggered.Groups["does"].Value;
        if (line is null)
            return labels;
        // The sentence of the choice: what follows its "you may" ("If that permanent or card has a time counter on it, you may
        // remove a time counter from it or put another time counter on it", Jhoira's Timebug, after "Choose target permanent
        // you control or suspended card you own"), the "you may" asked already.
        var sentences = EffectPart(line).Split(". ").Select(x => x.Trim().TrimEnd('.')).ToList();
        var mayAt = sentences.Select(x => x.LastIndexOf("you may ", StringComparison.OrdinalIgnoreCase)).ToList();
        var parts = sentences.Select((x, i) => (May: mayAt[i] >= 0, Parts: System.Text.RegularExpressions.Regex.Split(mayAt[i] >= 0 ? x[(mayAt[i] + "you may ".Length)..] : x, @",? or ").Select(p => p.Trim()).ToList()))
            .Where(x => x.Parts.Count == options.Count).OrderByDescending(x => x.May).Select(x => x.Parts).FirstOrDefault();
        if (parts is null)
            return labels;
        return parts.Select(x => x.Length > 0 ? char.ToUpperInvariant(x[0]) + x[1..] : x).ToImmutableList();
    }

    /// <summary>Where a card is put, in words: "On top of the library", "On the bottom of the library", "Into the graveyard".</summary>
    static string PlaceWords(ZoneRef to) => to.Zone switch
    {
        nameof(Zone.Library) => to.Position is "Bottom" ? "On the bottom of the library" : "On top of the library",
        nameof(Zone.Battlefield) => "Onto the battlefield",
        nameof(Zone.Exile) => "Into exile",
        _ => $"Into the {to.Zone.ToLowerInvariant()}",
    };

    public static string Printed(IrNode effect) => effect is not null && AbilityText.TryGetValue(effect, out var line) ? line : null;

    public static readonly System.Runtime.CompilerServices.ConditionalWeakTable<IrNode, string> AbilityText = new();

    /// <summary>
    /// A triggered ability's trigger as printed, on its effect: "When this creature enters", "When this creature dies". What
    /// names one of a card's triggers among its others when the player orders them (Game.DescribeTrigger).
    /// </summary>
    public static readonly System.Runtime.CompilerServices.ConditionalWeakTable<IrNode, string> TriggerText = new();

    /// <summary>An emblem's ability as printed in quotes on the line that creates it (CardDefinition.NoteEmblemTexts).</summary>
    public static readonly System.Runtime.CompilerServices.ConditionalWeakTable<IrNode, string> EmblemText = new();

    /// <summary>The choice key holding an emblem's printed text, for showing it.</summary>
    public const string EmblemTextKey = "EmblemText";

    /// <summary>The binding holding the cards the last reveal-until revealed.</summary>
    public const string RevealedThisWay = "#revealedThisWay";

    /// <summary>An ability's line without its cost: what comes after the first colon ("This creature deals 2 damage to any target").</summary>
    public static string EffectPart(string line)
    {
        var colon = line.IndexOf(": ", StringComparison.Ordinal);
        var effect = colon >= 0 ? line[(colon + 2)..] : line;
        return effect.TrimEnd('.', ' ');
    }

    /// <summary>
    /// A rules line as it's stored (lower case: "{r}, {t}: this creature deals 1 damage. it's still a land.") as a player
    /// reads it: symbols in capitals, and a capital to start the line, each sentence, and the text after a cost's colon.
    /// </summary>
    public static string Recased(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return text;
        var s = System.Text.RegularExpressions.Regex.Replace(text.Trim(), @"\{[^}]*\}", m => m.Value.ToUpperInvariant());
        s = System.Text.RegularExpressions.Regex.Replace(s, @"(^|[.:!?]\s+|—\s*|•\s*)([a-z])", m => m.Groups[1].Value + char.ToUpperInvariant(m.Groups[2].Value[0]));
        return s;
    }

    /// <summary>The printed line a "you may" or "unless" came from (CardDefinition.From notes it as the card's lines are read).</summary>
    public static readonly System.Runtime.CompilerServices.ConditionalWeakTable<IrNode, string> LineText = new();

    /// <summary>The number of "exactly two cards that have different names", which are found all or not at all.</summary>
    static int? ExactlyUnlike(ObjectSelector wanted) =>
        wanted is { UpTo: false, Quantifier: Quantifier.Count, Count: Fixed { Value: > 1 and var exactly }, Filter.With: { } with } && with.Any(x => x is Distinct { Characteristic: "Name" }) ? exactly : null;

    /// <summary>What whoever separates cards into piles is asked first.</summary>
    public const string FirstPilePrompt = "Separate into piles: choose the cards of the first pile";

    /// <summary>Coins flipped for heads or tails ("if both coins come up heads", Two-Headed Giant), not to win the flip.</summary>
    internal static readonly System.Runtime.CompilerServices.ConditionalWeakTable<FlipCoin, string> CalledByItsFaces = new();

    /// <summary>Face-down exiles whose card says "(you can't look at it.)": the card is known to no one (CardDefinition.NoteModeTexts).</summary>
    public static readonly System.Runtime.CompilerServices.ConditionalWeakTable<IrNode, string> Unlooked = new();

    /// <summary>What a player deciding is shown: the card's printed line where it's known, else <paramref name="instead"/>'s kind.</summary>
    /// <summary>
    /// The question an "unless pays" effect asks its payer, <paramref name="offer"/> being what they'd do ("Pay {2}"). Countering
    /// says what would be countered, and ward names itself: "Pay {2} for Lionheart Glimmer's ward? If you don't, Shock is
    /// countered." Anything else says what paying prevents, in the card's words where there are any.
    /// </summary>
    static string Unless(string offer, UnlessPaid unless, EffectContext ctx)
    {
        // Cumulative upkeep: what paying is and that not paying sacrifices the permanent (Thought Lash asked "Exile to prevent:
        // sacrifice?", which read as yes meaning sacrifice).
        if (IsCumulativeUpkeep(unless))
        {
            var name = ctx.Source is { } aged && (ctx.State.Object(aged) ?? ctx.State.LastKnownOf(aged)) is { } permanent ? permanent.Card.Name : "this permanent";
            return $"Pay {name}'s cumulative upkeep ({offer.ToLowerInvariant()})? If you don't, {name} is sacrificed.";
        }
        if (unless.Effect is CounterSpell counter && CounteredName(counter, ctx) is { } countered)
            return WardOf(unless, ctx) is { } holder
                ? $"{offer} for {holder}'s ward? If you don't, {countered} is countered."
                : $"{offer}? If you don't, {countered} is countered.";
        // "For each of those cards, pay 4 life or put the card on top of your library" (Sylvan Library): the card by name, and
        // where it goes if the player doesn't pay.
        if (unless.Effect is ChangeZone { To: { } to } move && Resolver.Objects(move.Objects, ctx) is { Count: > 0 } moved)
        {
            var names = string.Join(", ", moved.Select(id => (ctx.State.Object(id) ?? ctx.State.LastKnownOf(id))?.Card.Name ?? "a card"));
            var where = to.Zone switch
            {
                nameof(Zone.Library) => to.Position switch { "Top" => "on top of your library", "Bottom" => "on the bottom of your library", _ => "into your library" },
                nameof(Zone.Hand) => "into your hand",
                nameof(Zone.Graveyard) => "into your graveyard",
                nameof(Zone.Exile) => "into exile",
                _ => null,
            };
            if (where is not null)
                return $"{offer} to keep {names}? If you don't, {names} goes {where}.";
        }
        // "When this creature enters, sacrifice it unless you sacrifice any number of creatures with total power 12 or
        // greater": the card's own words say what paying is and what not paying does.
        if (UnlessYou(Plain(Said(unless, unless.Effect))) is { } split)
            return $"{split.Pay}? If you don't: {split.Otherwise}{(ctx.Source is { } source && (ctx.State.Object(source) ?? ctx.State.LastKnownOf(source)) is { } card ? $" ({card.Card.Name})" : "")}.";
        // (A keyword's, echo or champion, which no line says.)
        if (!LineText.TryGetValue(unless, out _) && ChoiceWords.InWords(unless.Effect) is { } happens)
            return $"{offer}? If you don't: {char.ToLowerInvariant(happens[0])}{happens[1..]}{(ctx.Source is { } its && (ctx.State.Object(its) ?? ctx.State.LastKnownOf(its)) is { } kept ? $" ({kept.Card.Name})" : "")}.";
        return $"{offer} to prevent: {Plain(Said(unless, unless.Effect))}?";
    }

    /// <summary>
    /// "Name a nonland card": among the names the player has seen, or, where the host knows every card
    /// (<see cref="Game.CardNamed"/>), any of the kind they type. Null when nothing could be named.
    /// </summary>
    static string NameChosen(Game game, PlayerId who, string kind, ImmutableList<string> seen, ObjectId? namingFor = null)
    {
        var open = game.CardNamed is not null;
        var prompt = $"Name a {Choices.Describe(kind)}";
        // A name typed that isn't a card's (or not of the kind) is asked again, saying so, rather than taken as the first listed.
        for (var attempt = 0; ; attempt++)
        {
            var answer = game.Decide(new ChooseOne(who, prompt, seen) { AnyName = open ? kind : null, NamingFor = namingFor });
            if (open && Choices.TypedName(kind, answer.Text, game.CardNamed) is { } typed)
                return typed;
            if (!open || string.IsNullOrWhiteSpace(answer.Text) || attempt == 2)
                return seen.Count == 0 ? null : seen[Math.Clamp(answer.Index, 0, seen.Count - 1)];
            prompt = $"\"{answer.Text.Trim()}\" {(Choices.Describe(kind) is var what && what.Contains(" other than ") ? $"isn't the name of a {what}" : $"isn't a {what}'s name")}. Name a {Choices.Describe(kind)}";
        }
    }

    /// <summary>
    /// A line "… do this unless you pay that" split into what paying is ("Sacrifice any number of creatures …") and what
    /// happens otherwise ("sacrifice it"), or null when it doesn't read that way.
    /// </summary>
    public static (string Pay, string Otherwise)? UnlessYou(string line)
    {
        if (string.IsNullOrWhiteSpace(line))
            return null;
        var sentence = line.Split(". ").FirstOrDefault(x => x.Contains(" unless you ", StringComparison.OrdinalIgnoreCase));
        if (sentence is null)
            return null;
        var at = sentence.IndexOf(" unless you ", StringComparison.OrdinalIgnoreCase);
        var before = sentence[..at];
        var comma = before.LastIndexOf(", ", StringComparison.Ordinal);
        // A granted ability's quoted words (The Tabernacle at Pendrell Vale: all creatures have "… destroy this creature unless you
        // pay {1}."): the quote marks aren't part of either half.
        var otherwise = (comma >= 0 ? before[(comma + 2)..] : before).Trim().TrimStart('"');
        var pay = sentence[(at + " unless you ".Length)..].Trim().TrimEnd('.', '"').TrimEnd('.');
        if (otherwise.Length == 0 || pay.Length == 0)
            return null;
        return (char.ToUpperInvariant(pay[0]) + pay[1..], otherwise);
    }

    /// <summary>What a counter effect would counter, by name: a spell's card name, or "Shock's ability" for an ability.</summary>
    static string CounteredName(CounterSpell counter, EffectContext ctx)
    {
        if (Resolver.Objects(counter.Objects, ctx).Select(ctx.State.Object).FirstOrDefault(x => x is not null) is { } spell)
            return spell.Card.Name;
        if (Resolver.Abilities(counter.Objects, ctx).Select(id => ctx.State.Stack.FirstOrDefault(x => x.Id == id)).FirstOrDefault(x => x is not null) is { } ability)
            return ability.Source is { } source && ctx.State.Object(source) is { } from ? $"{from.Card.Name}'s ability" : "that ability";
        return null;
    }

    /// <summary>The name of the permanent whose ward this is (ward's own shape: counter "that spell" unless its controller pays), or null.</summary>
    static string WardOf(UnlessPaid unless, EffectContext ctx) =>
        unless is { Effect: CounterSpell { Objects: Reference { Text: "that spell" } }, Payment.Player: PlayerSelector { Kind: PlayerKind.ControllerOf } }
        && ctx.Source is { } source && ctx.State.Object(source) is { } holder && Characteristics.Of(ctx.State, holder).HasKeyword("Ward")
            ? holder.Card.Name : null;

    /// <summary>An effect's internal name ("CounterSpell") as words ("counter spell"); text with spaces is left as it is.</summary>
    static string Plain(string text, bool capital = false)
    {
        if (string.IsNullOrEmpty(text) || text.Contains(' '))
            return text;
        var words = System.Text.RegularExpressions.Regex.Replace(text, "(?<=[a-z])(?=[A-Z])", " ").ToLowerInvariant();
        return capital ? char.ToUpperInvariant(words[0]) + words[1..] : words;
    }

    /// <summary>
    /// The sentence of a line that offers the choice: "Counter target spell. Its controller may draw up to two cards at the
    /// beginning of the next turn's upkeep" asks about the drawing alone, not the countering done as the spell resolved.
    /// </summary>
    /// <summary>The question a "you may" asks: the sentence itself where it says "you may", else "You may: …".</summary>
    /// <param name="theirs">Whether it's asked of another player than the one whose ability it is ("they may pay 3 life").</param>
    public static string MayPrompt(string sentence, string name = null, bool theirs = false)
    {
        if (theirs)
            sentence = ChoiceWords.ToTheOther(sentence);
        // "Exile {this}": the card by name.
        sentence = sentence?.Replace("{this}", name ?? "this", StringComparison.OrdinalIgnoreCase);
        // "Then if you have seven or more cards in your graveyard, you may transform search for azcanta": the condition was met
        // for the question to be asked, so it asks "You may transform Search for Azcanta?" (it read "You may: then if …").
        if (sentence is not null && System.Text.RegularExpressions.Regex.Match(sentence.TrimStart(), @"^(?:then\s+)?(?:if\s[^,]*,\s*)?(?:instead\s+)?(you may\s.*)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase) is { Success: true } asked)
            sentence = asked.Groups[1].Value;
        // The card's own name, as printed (the line's text is lowercase).
        if (sentence is not null && name is { Length: > 0 })
        {
            var front = name.Split(" // ")[0];
            foreach (var each in new[] { name, front }.Distinct())
                sentence = System.Text.RegularExpressions.Regex.Replace(sentence, $@"\b{System.Text.RegularExpressions.Regex.Escape(each)}\b", each, System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        }
        return sentence is not null && sentence.TrimStart().StartsWith("you may ", StringComparison.OrdinalIgnoreCase) ? Recased(sentence.TrimStart()) + "?" : $"You may: {sentence}";
    }

    /// <summary>For a line that offers several choices ("you may reveal it and put it into your hand. If you don't …, you may put it into your graveyard"), the sentence of each, with what comes of it.</summary>
    public static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Optional, string> MayText = new();

    /// <summary>
    /// Whether a sentence after a "you may" is done whatever is answered: "draw a card", "then copy that spell" (Wild Ricochet). What counts what was
    /// done ("then each player creates a token for each card they revealed this way") says what the choice is for, and stays with it.
    /// </summary>
    static bool DoneEitherWay(string sentence) =>
        System.Text.RegularExpressions.Regex.IsMatch(sentence, @"^(?:(draw|you draw|scry|surveil|investigate|you gain)\b(?!.*\b(this way|that|those|where|it|if|for each)\b)|then\b(?!.*\b(this way|where|if|for each|equal to)\b))", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    /// <summary>Notes each choice's own sentence (with what follows it up to the next one), where the line has as many that say "may" as it offers choices.</summary>
    internal static void NoteMayTexts(IEnumerable<Optional> offered, string line)
    {
        var choices = offered.ToList();
        // "Counter target instant or sorcery spell that targets you. Spell mastery — …, you may copy the spell countered this way" (Psychic Rebuttal): the
        // copy is made with the first line, which doesn't speak of it.
        if (choices is [{ Effect: CopySpell { Spell: Reference { Text: { } spoken } } } copying] && line?.Contains("may", StringComparison.OrdinalIgnoreCase) == false)
            MayText.AddOrUpdate(copying, $"you may copy {spoken}");
        if (choices.Count < 2 || line is null)
            return;
        line = System.Text.RegularExpressions.Regex.Replace(line, @"(?<=\.)\s+\([^()]*\)\s*$", "");
        var sentences = System.Text.RegularExpressions.Regex.Split(line, @"(?<=\.)\s+(?![^(]*\))");
        var starts = Enumerable.Range(0, sentences.Length).Where(x => System.Text.RegularExpressions.Regex.IsMatch(sentences[x], @"\bmay\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase)).ToList();
        // "You may have Allies you control gain lifelink until end of turn, and you may put a +1/+1 counter on this creature" (Talus Paladin): each of the two by itself.
        if (starts.Count < choices.Count)
        {
            sentences = [.. sentences.SelectMany(x => System.Text.RegularExpressions.Regex.Split(x, @",? and (?=you may )", System.Text.RegularExpressions.RegexOptions.IgnoreCase))];
            starts = Enumerable.Range(0, sentences.Length).Where(x => System.Text.RegularExpressions.Regex.IsMatch(sentences[x], @"\bmay\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase)).ToList();
        }
        if (starts.Count != choices.Count)
            return;
        for (var i = 0; i < starts.Count; i++)
        {
            // "They may pay {2}. If they don't, you may copy that spell." (Wandering Archaic): what they pay for is said with it.
            var end = starts[i] + 1;
            while (end < sentences.Length && !DoneEitherWay(sentences[end]) && (!starts.Contains(end) || System.Text.RegularExpressions.Regex.IsMatch(sentences[end], @"^(if|when) [^,]*\b(do|does|don't|doesn't),", System.Text.RegularExpressions.RegexOptions.IgnoreCase)))
                end++;
            MayText.AddOrUpdate(choices[i], string.Join(" ", sentences[starts[i]..end]).TrimEnd('.'));
        }
    }

    /// <summary>
    /// "Choose target artifact creature you control. For each creature chosen this way, create a token that's a copy of it" (March of Progress, overloaded):
    /// whether a reference to what was chosen is to each of them in turn, and not to the first one only.
    /// </summary>
    static bool IsEachChosen(Reference reference, ObjectSelector each) =>
        reference is { Binding: not null, Text: "it" or "its" } && each is { Quantifier: Quantifier.Those, Filter.Qualifiers: [{ Quality: "ChosenThisWay" }] };

    public static string MaySentence(string line)
    {
        if (line is null)
            return null;
        // A trailing reminder (Glowspore Shaman explains mill) is separate from the choice.
        line = System.Text.RegularExpressions.Regex.Replace(line, @"(?<=\.)\s+\([^()]*\)\s*$", "");
        // "Whenever uro enters or attacks, you gain 3 life and draw a card, then you may put a land card from your hand onto
        // the battlefield": only what follows "then" is asked (the life and the card were had already).
        if (System.Text.RegularExpressions.Regex.Matches(line, @"\bmay\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase).Count == 1
            && System.Text.RegularExpressions.Regex.Match(line, @",\s*then (you may .*)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase) is { Success: true } then)
            return then.Groups[1].Value.TrimEnd('.');
        var sentences = System.Text.RegularExpressions.Regex.Split(line, @"(?<=\.)\s+(?![^(]*\))");
        var offering = Array.FindIndex(sentences, x => System.Text.RegularExpressions.Regex.IsMatch(x, @"\bmay\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase));
        if (sentences.Length < 2 || offering < 0 || sentences.Count(x => System.Text.RegularExpressions.Regex.IsMatch(x, @"\bmay\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase)) > 1)
            return line;
        // From that sentence on: "… may choose a creature card. If you do, return it …" keeps what it's for.
        // ("You may shuffle. Draw a card" (Ponder): the card is drawn either way, so it isn't asked about.)
        var after = Array.FindIndex(sentences, offering + 1, DoneEitherWay);
        return string.Join(" ", sentences[offering..(after < 0 ? sentences.Length : after)]).TrimEnd('.');
    }

    /// <summary>
    /// Cards going onto the top (or the bottom) of a library "in any order": the player picks which ends up on top, then
    /// the next, and so on; they're returned in the order to move them one at a time to <paramref name="onTop"/> top or bottom.
    /// </summary>
    internal static ImmutableList<ObjectId> InChosenLibraryOrder(Game game, PlayerId chooser, ImmutableList<ObjectId> cards, bool onTop)
    {
        var left = cards.Where(id => game.State.Object(id) is not null).ToList();
        var topFirst = new List<ObjectId>();
        while (left.Count > 1)
        {
            var names = left.Select(id => game.State.Object(id).Card.Name).ToImmutableList();
            var prompt = topFirst.Count == 0 ? (onTop ? "Choose the card to put on top of the library" : "Choose the card to put on the bottom of the library just above the others (they go under it, in the order you choose next)") : "Choose the card to put under that one";
            var pick = Math.Clamp(game.Decide(new ChooseOne(chooser, prompt, names)).Index, 0, left.Count - 1);
            topFirst.Add(left[pick]);
            left.RemoveAt(pick);
        }
        topFirst.AddRange(left);
        // Each moved to the top goes above those before it: the top card moves last. To the bottom, the highest moves first.
        if (onTop)
            topFirst.Reverse();
        return [.. topFirst, .. cards.Where(id => !topFirst.Contains(id))];
    }

    public static string Said(IrNode node, IrNode instead) => node is not null && LineText.TryGetValue(node, out var line) ? line : Offered(instead);

    /// <summary>What an effect does, never in the one word of its kind where more can be said: "Sacrifice a creature", not "Sacrifice".</summary>
    static string Offered(IrNode node) => Describe(node) is var said && !said.Contains(' ') && node is Effect effect && ChoiceWords.InWords(effect) is { } words ? words : said;

    /// <summary>An offer made of <paramref name="was"/> asks in the same printed words.</summary>
    internal static Optional SaidAs(Optional was, Optional now)
    {
        if (LineText.TryGetValue(was, out var line))
            LineText.AddOrUpdate(now, line);
        if (MayText.TryGetValue(was, out var sentence))
            MayText.AddOrUpdate(now, sentence);
        return now;
    }

    /// <summary>
    /// "You choose which creatures block this combat" ("... attack this turn"): the chooser declares the blocks (the attackers) in
    /// this turn's combats, or in this combat alone (Game.BlockChooser, Game.DeclareAttackers).
    /// </summary>
    static EffectContext ChooseBlocksFor(Selector chooserSelector, bool attackers, EffectContext ctx, bool thisCombat = false)
    {
        var chooser = Resolver.Players(chooserSelector, ctx).FirstOrDefault(ctx.Controller);
        ctx.Game.Emit(new BlockChooserSet(new BlockChoice(chooser, ctx.State.Turn, attackers, Combat: thisCombat ? Game.CombatsBegun(ctx.State) + (Game.IsCombatStep(ctx.State.Step) ? 0 : 1) : null)));
        return ctx;
    }

    /// <summary>
    /// A lasting condition whose only objects are bound references to <paramref name="target"/> (and no "this"), with them
    /// read as "this" so it can be judged with the target as its source; null for any other condition.
    /// </summary>
    static Condition AboutTarget(Condition condition, ObjectId target, EffectContext ctx)
    {
        var nodes = MTGRulesIR.Lowering.NodeWalker.Nodes(condition).ToList();
        if (nodes.Any(n => n is Self))
            return null;
        // ("Return target creature card … with a mannequin counter on it. For as long as that creature has …": named without a binding.)
        var bound = nodes.OfType<Reference>().ToList();
        // (Among several, each is judged for itself: "they're 2/2 Cyberman artifact creatures", each while it's face down.)
        if (bound.Count == 0 || !bound.All(r => Resolver.Objects(r, ctx).Contains(target)))
            return null;
        return (Condition)MTGRulesIR.Lowering.SelfReferenceRepair.Rewrite(condition, n => n is Reference ? new Self() : n);
    }

    /// <summary>A temporary effect with the lasting its effect states: "for as long as …" judged as it goes, "until this leaves the battlefield" ended when the source does.</summary>
    /// <summary>A base power or toughness set, held as <paramref name="holding"/> says and until the turn given (null: for good).</summary>
    static EffectContext SetStatsOf(Game game, SetStats set, Effect holding, int? until, EffectContext ctx)
    {
        var state = game.State;
        var amount = Quantities.Evaluate(set.Amount, ctx);
        if (amount is null)
            return Skipped(game, set, "amount", ctx);
        var objects = set.Objects is null ? (ctx.Source is { } s ? [s] : []) : Resolver.Objects(set.Objects, ctx);
        foreach (var id in objects)
        {
            // (The one set, and nothing said of the other.)
            var stats = new StatsMod(set.Which is "Toughness" ? null : new Fixed(amount.Value), set.Which is "Power" ? null : new Fixed(amount.Value));
            game.Emit(new TemporaryEffectAdded(Hold(new TemporaryEffect(id, 0, 0, [], until, stats), holding, ctx)));
        }
        return ctx;
    }

    /// <summary>"Creatures target player controls", "each creature", with nothing more said of them: the players whose creatures they all are; null where it isn't that.</summary>
    static ImmutableList<PlayerId> PlayersWithEveryCreature(Selector objects, EffectContext ctx) =>
        objects is ObjectSelector { Quantifier: Quantifier.All or Quantifier.Each, Other: false, Filter: { Kinds: [{ Value: "Creature" }], Qualifiers: null or { Count: 0 }, With: null or { Count: 0 }, Zone: null, Controller: null or { Relation: "Control", Negated: false, Player: not null } } filter }
            ? filter.Controller is { } whose ? Resolver.Players(whose.Player, ctx) : [.. ctx.State.PlayersInGame] : null;

    /// <summary>
    /// Whether a rule made for a time about <paramref name="objects"/> is about whatever fits as it's applied: "creatures without
    /// flying can't block this turn" changes no characteristic and no controller, so it holds for a creature that comes later too
    /// (611.2c). Only where the words need nothing of the effect that made it - kinds, colors, keywords, power, whose they are,
    /// the quality chosen for its source (Twins of Discord).
    /// </summary>
    static bool IsRuleAboutAny(ObjectSelector objects) =>
        objects is { Quantifier: Quantifier.All or Quantifier.Each, Count: null, Other: false, Filter: { Zone: null } filter }
        && (filter.Qualifiers ?? []).All(q => q.Vocabulary is "CardType" or "ManaColor" or "CreatureType" or "Supertype" or "Colorfulness")
        && filter.Controller is null or { Player: PlayerSelector { Kind: PlayerKind.You or PlayerKind.YourOpponents or PlayerKind.EachOpponent or PlayerKind.AnyOpponent, Of: null, Where: null }, Relation: "Control" }
        && (filter.With ?? []).All(w => w is HasKeywords or CharacteristicBound { Value: Fixed } or CharacteristicCompared or OfChosen { Characteristic: "OfTheChosenQuality" } or Related { Relation: Relation.OtherThan, To: PinnedTargets });

    /// <summary>
    /// The same with what the effect names settled as it resolves: "creatures target player controls can't block this turn" (Ember
    /// Gale) is about one player's creatures, "other creatures can't attack this turn" (Intimidation Bolt) about all but those left
    /// out now, "power less than or equal to the number of …" (Rumbling Ruin) about a number. Null where it isn't such a rule.
    /// </summary>
    static ObjectSelector RuleAboutAny(ObjectSelector objects, EffectContext ctx)
    {
        if (IsRuleAboutAny(objects))
            return objects;
        if (objects is not { Quantifier: Quantifier.All or Quantifier.Each, Count: null, Filter: { Zone: null } filter })
            return null;
        if (filter.With?.Any(x => x is OfChosen { Characteristic: "OfTheCreatureTypeOfYourChoice" }) == true && ctx.Game.ProcessChoice("CreatureType", ctx) is { } type)
            filter = filter with { With = filter.With.Where(x => x is not OfChosen { Characteristic: "OfTheCreatureTypeOfYourChoice" }).ToList(), Qualifiers = [.. filter.Qualifiers ?? [], new Qualifier(type, false, "CreatureType")] };
        if (filter.Controller is { Player: PlayerSelector { Kind: PlayerKind.TargetPlayer or PlayerKind.TargetOpponent or PlayerKind.ThatPlayer or PlayerKind.ActivePlayer } or Reference, Relation: "Control" } theirs)
        {
            if (Resolver.Players(theirs.Player, ctx) is not [var one])
                return null;
            filter = filter with { Controller = theirs with { Player = new PlayerSelector(one == ctx.Controller ? PlayerKind.You : PlayerKind.EachOpponent) } };
        }
        if (filter.With?.Any(x => x is CharacteristicBound { Value: not Fixed }) == true)
            filter = filter with { With = filter.With.Select(x => x is CharacteristicBound { Value: not Fixed } bound && Quantities.Evaluate(bound.Value, ctx) is { } now ? bound with { Value = new Fixed(now) } : x).ToList() };
        if (objects.Other)
        {
            var bound = Resolver.Objects(objects, ctx);
            var spared = Resolver.Objects(objects with { Other = false }, ctx).Except(bound).Select(TargetRef.Of).ToImmutableList();
            filter = filter with { With = [.. filter.With ?? [], new Related(Relation.OtherThan, new PinnedTargets(spared))] };
        }
        return objects with { Filter = filter, Other = false } is var settled && IsRuleAboutAny(settled) ? settled : null;
    }

    static TemporaryEffect Given(GrantAbility grant, ObjectId id, int? until, EffectContext ctx)
    {
        var alongside = (grant.Alongside ?? []).Select(x => x.Keyword).ToImmutableList();
        // "Each creature card in your graveyard gains 'escape—{3}{b}, exile four other cards from your graveyard'" (The Grim Captain's
        // Locker): a keyword that does its part where the card is (Game.GrantedInZone).
        if (grant.Ability is KeywordLine { Keywords: { Count: > 0 } quoted } && ctx.State.Object(id) is { Zone: Zone.Graveyard or Zone.Hand })
            return new TemporaryEffect(id, 0, 0, [.. alongside, .. quoted.Select(x => x.Keyword)], until, KeywordCosts: [.. quoted]);
        var limits = grant.Limits is { } said ? said with { Timings = [.. said.Timings.Select(x => x.Kind == Game.GiverOnly ? x with { Keyword = ctx.Controller.Value.ToString() } : x)] } : null;
        return new TemporaryEffect(id, 0, 0, alongside, until, Abilities: limits is null ? [CardDefinition.AsGranted(grant.Ability)] : [CardDefinition.AsGranted(grant.Ability), limits]);
    }

    /// <summary>Which combat of the turn "this combat" is: the one under way, else the next to begin; null for any other duration.</summary>
    static int? ThisCombat(Duration duration, GameState state) => duration is ThisTurn { Period: "Combat" } ? Game.CombatsBegun(state) + (Game.IsCombatStep(state.Step) ? 0 : 1) : null;

    static TemporaryEffect Hold(TemporaryEffect temporary, Effect effect, EffectContext ctx)
    {
        // ("That creature attacks this combat if able" says how long in its own way.)
        var duration = effect is MustCombat { Period: "ThisCombat" } ? new ThisTurn("Combat") : effect.GetType().GetProperty("Duration")?.GetValue(effect) as Duration;
        return duration switch
        {
            // "For as long as that land has a blight counter on it": a condition about the object the effect is on, judged of
            // that object once the binding that named it is gone.
            While lasting when AboutTarget(lasting.Condition, temporary.Target, ctx) is { } onTarget =>
                temporary with { UntilEndOfTurn = null, While = onTarget, WhileSource = temporary.Target, WhileController = ctx.Controller },
            // (Of this one, not of a new object the same card becomes.)
            While { Condition: Controls { Objects: Self, Negated: false } } ofThis when ctx.Source is { } own && ctx.State.Object(own) is { } mine =>
                temporary with { UntilEndOfTurn = null, While = ofThis.Condition, WhileSource = own, WhileController = ctx.Controller, WhileSourceZoneChanges = mine.ZoneChangeCount },
            While lasting => temporary with { UntilEndOfTurn = null, While = lasting.Condition, WhileSource = ctx.Source, WhileController = ctx.Controller },
            UntilThisLeaves when ctx.Source is { } source && ctx.State.Object(source) is { } holder => temporary with { UntilEndOfTurn = null, WhileSource = source, WhileSourceZoneChanges = holder.ZoneChangeCount },
            UntilEvent { Event: ObjectEvent or SpellCastEvent } ending => temporary with { UntilEndOfTurn = null, Until = ending.Event, WhileSource = ctx.Source, WhileController = ctx.Controller },
            // "Only the chosen creatures can attack during that combat phase": the next to begin, or this one.
            // "It can't be blocked this combat": this one, or the next to begin, and no further combat of the turn.
            UntilPhase { Phase.Phase: "EndOfNextCombat" } or ThisTurn { Period: "Combat" }
                // "Until end of combat" (Murk Dwellers): the same, gone with that combat and not back in another of the turn.
                or UntilPhase { Phase.Phase: "EndOfCombatStep" } => temporary with { While = new DuringCombatNumber(Game.CombatsBegun(ctx.State) + (Game.IsCombatStep(ctx.State.Step) ? 0 : 1)), WhileSource = ctx.Source, WhileController = ctx.Controller },
            _ => temporary,
        };
    }

    /// <summary>"You may play lands and cast spells from your graveyard": the cards in that zone a play of the permission could take, lands as permanents and the rest as spells.</summary>
    static ImmutableList<ObjectId> PlayableFrom(MayPlayFrom from, PlayerId player, EffectContext ctx)
    {
        if (!Enum.TryParse<Zone>(from.From?.Zone, out var zone))
            return [];
        var state = ctx.State;
        var owners = from.From.Owner is null ? [player] : Resolver.Players(from.From.Owner, ctx);
        return owners.SelectMany(owner => state.InZone(zone, owner))
            // ("You may cast spells from your graveyard this turn", Forgotten Cellar: a land there is no spell to cast.)
            .Where(card => from.Plays.Any(play => play.What is ObjectSelector { Filter: var wanted } && !(play.Verb == "Cast" && card.Card.IsLand)
                && Filters.Matches(state, (wanted ?? new ObjectFilter()) with { Zone = null }, card with { Zone = play.Verb == "Play" ? Zone.Battlefield : Zone.Stack, Controller = player }, ctx.Controller, ctx.Source, ctx: ctx)))
            .Select(x => x.Id).ToImmutableList();
    }

    /// <summary>The ability whose effect is resolving now ("this ability"): the top stack item's, by its index among its source's abilities.</summary>
    /// <summary>
    /// "Destroy all creatures. They can't be regenerated", "destroy target creature. It can't be regenerated": the second
    /// sentence is part of the destruction (701.19c), though it's stated, and resolved, after it — true when the resolving
    /// item goes on to say that what <paramref name="destroy"/> names can't be regenerated.
    /// </summary>
    static bool RegenerationBarredAfter(Game game, Destroy destroy)
    {
        if (game.State.Stack.LastOrDefault(x => x.Id == game.ResolvingItem) is not { } item)
            return false;
        var said = (item.Effects ?? []).SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).Where(x => x is Destroy or CantBeRegenerated).ToList();
        if (destroy.Objects is ObjectSelector { Binding: { } binding }
            && said.OfType<CantBeRegenerated>().Any(x => x is { Duration: null or ThisTurn, Objects: Reference { Binding: var named } } && named == binding))
            return true;
        // "They can't be regenerated", "a creature destroyed this way can't be regenerated", "it can't be regenerated" of what this
        // very ability is about: with no time given, the sentence is of the destruction it follows, however it names what that took
        // (Damn, Do or Die, Phage the Untouchable, Mageta the Lion).
        var at = said.FindIndex(x => ReferenceEquals(x, destroy));
        if (at < 0 && said.OfType<Destroy>().Count() == 1)
            at = said.FindIndex(x => x is Destroy);
        // "Destroy all green creatures or all white creatures. They can't be regenerated": whichever it was.
        if (at >= 0 && (item.Effects ?? []).SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).OfType<ChoiceOf>().FirstOrDefault(x => x.Options.Contains(destroy)) is { Options: [.., Destroy last] }
            && said.FindIndex(x => ReferenceEquals(x, last)) is >= 0 and var after && said.ElementAtOrDefault(after + 1) is CantBeRegenerated { Duration: null, Objects: Reference })
            return true;
        return at >= 0 && said.ElementAtOrDefault(at + 1) is CantBeRegenerated { Duration: null } barred
            && barred.Objects is not ObjectSelector { Filter.Qualifiers: [{ Quality: "DealtDamageThisWay" }, ..] };
    }

    internal static Ability ResolvingAbility(Game game) =>
        game.State.Stack.LastOrDefault() is { Done.Of: { } setOff } ? setOff : game.State.Stack.LastOrDefault() is { AbilityIndex: >= 0 } item && item.Source is { } holder && game.State.Object(holder) is { } source
            ? Characteristics.AbilitiesOf(game.State, source).ElementAtOrDefault(item.AbilityIndex)
            : null;

    /// <summary>A quantity as a fixed number now, for effects that keep it ("becomes an X/X creature").</summary>
    /// <summary>
    /// "Becomes an artifact creature with power and toughness each equal to its mana value" (Karn, Silver Golem): base stats
    /// that name the object becoming a creature, worked out for each one as the effect resolves (the reference's binding is
    /// that object), so they don't read as 0 later.
    /// </summary>
    static StatsMod StatsOf(StatsMod stats, ObjectSelector selected, ObjectId id, EffectContext ctx)
    {
        if (stats is null || stats.Power is null or Fixed && stats.Toughness is null or Fixed)
            return stats;
        var bindings = new Dictionary<string, ImmutableList<TargetRef>>(ctx.Bindings ?? []);
        if (selected?.Binding is { } binding)
            bindings[binding] = [TargetRef.Of(id)];
        var own = ctx with { Last = [TargetRef.Of(id)], Bindings = bindings };
        Quantity Each(Quantity q) => q is null or Fixed ? q : Quantities.Evaluate(q, own) is { } n ? new Fixed(n) : q;
        return new StatsMod(Each(stats.Power), Each(stats.Toughness));
    }

    static Quantity Evaluated(Quantity quantity, EffectContext ctx) =>
        quantity is null or Fixed ? quantity : Quantities.Evaluate(quantity, ctx) is { } value ? new Fixed(value) : quantity;

    /// <summary>Keywords an effect gives, their counted amounts fixed now ("gains bushido x, where x is …").</summary>
    static IReadOnlyList<KeywordInstance> KeywordsNow(IReadOnlyList<KeywordInstance> keywords, EffectContext ctx) =>
        (keywords ?? []).Select(k => k.Amount is null or Fixed ? k : k with { Amount = Evaluated(k.Amount, ctx) }).ToList();

    /// <summary>
    /// What keywords an effect gives do, as abilities held with them: "gains flanking until end of turn" the flanking
    /// trigger, "becomes a 7/7 creature with ward {3}" the ward trigger (KeywordAbilities). Null when none does more than its name.
    /// </summary>
    // A keyword whose cost is the card's mana cost ("gains embalm until end of turn. the embalm cost is equal to its mana cost")
    // does its part where the card is, with the cost it has then (Game.GrantedInZone).
    static ImmutableList<Ability> GrantedNow(IReadOnlyList<KeywordInstance> keywords) =>
        keywords.Where(x => x.Cost is not PayManaCostOf).SelectMany(Game.GrantedAbilities).ToImmutableList() is { Count: > 0 } granted ? granted : null;

    /// <summary>"Becomes the color or colors of your choice" (Swirling Spriggan, Dream Coat): one color, then as many others as its controller likes.</summary>
    static List<Term> ColorsChosenNow(EffectContext ctx)
    {
        const string noMore = "No other color";
        var left = Choices.Options("Color", ctx.Controller, ctx, null);
        List<Term> chosen = [];
        while (left.Count > 0)
        {
            var options = chosen.Count == 0 ? left : left.Insert(0, noMore);
            var picked = options[Math.Clamp(ctx.Game.Decide(new ChooseOne(ctx.Controller, chosen.Count == 0 ? Choices.Prompt("Color") : "Choose another color", options)).Index, 0, options.Count - 1)];
            if (picked == noMore)
                break;
            chosen.Add(new Term(picked, "ManaColor"));
            left = left.Remove(picked);
        }
        return chosen;
    }

    /// <summary>"Becomes the color of your choice": the choice made now, as the aspect it names.</summary>
    static Term ChosenNow(Term aspect, EffectContext ctx)
    {
        if (aspect.Vocabulary != nameof(ChosenCharacteristic))
            return aspect;
        var (kind, vocabulary) = aspect.Value switch
        {
            "ColorOfYourChoice" => ("Color", "ManaColor"),
            "BasicLandTypeOfYourChoice" => ("BasicLandType", "LandType"),
            "CreatureTypeOfYourChoice" => ("CreatureType", "CreatureType"),
            _ => (null, null),
        };
        if (kind is null)
            return aspect;
        var options = Choices.Options(kind, ctx.Controller, ctx, null);
        var pick = ctx.Game.Decide(new ChooseOne(ctx.Controller, Choices.Prompt(kind), options)).Index;
        return new Term(options[Math.Clamp(pick, 0, options.Count - 1)], vocabulary);
    }

    /// <summary>
    /// "Choose a color / creature type / card name", recorded on the effect's source so "the chosen type" reads it;
    /// "choose one of them" picks among what the previous step found; "choose target opponent" names who was targeted.
    /// </summary>
    /// <summary>That many of what <paramref name="counted"/> names, taken at random: "one of them", "one of those permanents".</summary>
    static ImmutableList<ObjectId> AtRandom(ObjectSelector counted, EffectContext ctx)
    {
        var among = counted.Filter?.With?.OfType<Related>().FirstOrDefault(x => x.Relation == Relation.Among);
        ImmutableList<ObjectId> pool;
        if (among is not null)
        {
            var named = Resolver.Objects(among.To, ctx) is { Count: > 0 } found ? found : (ctx.Chosen ?? ctx.Affected ?? ctx.Last ?? []).Where(x => x.IsObject).Select(x => x.Object.Value).ToImmutableList();
            var rest = counted.Filter with { With = counted.Filter.With.Where(x => x != among).ToList() };
            pool = named.Where(id => ctx.State.Object(id) is { } obj && Resolver.PoolMatches(rest with { Zone = null }, obj, ctx)).ToImmutableList();
        }
        else
            pool = Resolver.Objects(counted with { Quantifier = Quantifier.All }, ctx);
        var count = Quantities.Evaluate(counted.Count, ctx) ?? 1;
        return pool.OrderBy(_ => ctx.Game.Rng.Next()).Take(count).ToImmutableList();
    }

    /// <summary>"The first time you flip one or more coins each turn, those coins come up heads and you win those flips" (Edgar), those called heads or tails included.</summary>
    static bool WinsFirstFlips(Game game, GameState state, PlayerId flipper) =>
        game.FirstCoinFlipWins(flipper) && !state.ThisTurnEventList.OfType<ChoiceMade>().Any(c => c.Player == flipper && c.Prompt == "flip");

    /// <summary>
    /// One coin flipped by <paramref name="flipper"/> from the game's random stream: whether it came up heads (for a flip
    /// won or lost, whether it was won). "If you would flip a coin, instead flip two coins and ignore one": the flipper
    /// flips more and keeps one. A flip to win keeps a coin that won; a coin that is only heads or tails (<paramref name="about"/>
    /// names what it decides, "each creature whose coin comes up tails") is the flipper's choice once they see the coins differ.
    /// </summary>
    static bool Coin(Game game, PlayerId flipper, string about = null)
    {
        var coins = 1 << Math.Min(game.CoinsIgnored(flipper), 8);
        var heads = 0;
        for (var i = 0; i < coins; i++)
            heads += game.Rng.Next(2) == 0 ? 1 : 0;
        if (heads == 0 || heads == coins || about is null)
            return heads > 0;
        return game.Decide(new YesNo(flipper, $"Your coins came up heads and tails. Keep heads for {about}?")).Yes;
    }

    /// <summary>"The next creature spell you cast this turn": the spell it names without the words that say it's the next, or null for another selector.</summary>
    static ObjectSelector UpcomingSpell(ObjectSelector spell) =>
        spell.Filter.Qualifiers is { } said && said.Any(q => q is { Vocabulary: "SpellOrdinal", Quality: "Next" })
            ? spell with { Filter = spell.Filter with { Qualifiers = said.Where(q => q.Vocabulary is not ("SpellOrdinal" or "SpellTurnScope")).ToList(), With = spell.Filter.With?.Where(p => p is not CastBy { From: null }).ToList() } }
            : null;

    /// <summary>
    /// "That creature's owner can't cast spells with the same name as that creature until your next turn": the name is
    /// read as the restriction is set up, since "that creature" means nothing once the effect is over.
    /// </summary>
    static Selector NameRead(Selector what, EffectContext ctx)
    {
        // "Choose a card name. Until your next turn, your opponents can't cast spells with the chosen name": the name a spell noted,
        // which it has no more once it's in the graveyard.
        if (what is ObjectSelector { Filter.With: { Count: > 0 } named } byName && ctx.Source is { } speaking && ctx.State.Object(speaking) is { Zone: Zone.Stack } spell
            && spell.Chosen("CardName") is { } chosen && named.Any(x => x is OfChosen { Characteristic: "Name", Negated: false }))
            what = byName with { Filter = byName.Filter with { With = named.Select(x => x is OfChosen { Characteristic: "Name", Negated: false } ? new Named(chosen) : x).ToList() } };
        if (what is not ObjectSelector { Filter.With: { Count: > 0 } with } selector
            || !with.Any(x => x is SharesCharacteristic { Characteristic: "Name" or "ManaValue", Negated: false, With: Reference or ObjectSelector { Quantifier: Quantifier.Those } }))
            return what;
        // ("With the same mana value as that spell", likewise: the number it is now.)
        var read = with.Select(predicate => predicate is SharesCharacteristic { Characteristic: "ManaValue", Negated: false, With: Reference or ObjectSelector { Quantifier: Quantifier.Those } } valued
            && Resolver.Objects(valued.With, ctx).Select(id => ctx.State.Object(id) ?? ctx.State.LastKnownOf(id)).Where(x => x is not null).Select(x => x.ManaValue).Distinct().ToList() is [var worth]
                ? new CharacteristicBound(["ManaValue"], new Fixed(worth), Comparison.Equal)
            : predicate is SharesCharacteristic { Characteristic: "Name", Negated: false, With: Reference or ObjectSelector { Quantifier: Quantifier.Those } } shared && shared.With is var named
            && Resolver.Objects(named, ctx).Select(id => ctx.State.Object(id) ?? ctx.State.LastKnownOf(id)).SelectMany(Filters.NamesOf).Distinct(StringComparer.OrdinalIgnoreCase).ToList() is [var name]
                ? new Named(name) : predicate).ToList();
        return selector with { Filter = selector.Filter with { With = read } };
    }

    /// <summary>
    /// "Can't cast spells with the same mana value as that spell until your next turn": a bound read from the game as the effect
    /// resolves (that spell's mana value) kept as the number it was, the restriction outlasting what it was read from.
    /// </summary>
    static Selector BoundsRead(Selector what, EffectContext ctx)
    {
        if (what is not ObjectSelector { Filter.With: { Count: > 0 } with } selector || !with.Any(x => x is CharacteristicBound { Value: CharacteristicOf }))
            return what;
        var read = with.Select(predicate => predicate is CharacteristicBound { Value: CharacteristicOf } bound && Quantities.Evaluate(bound.Value, ctx) is { } value
            ? bound with { Value = new Fixed(value) } : predicate).ToList();
        return selector with { Filter = selector.Filter with { With = read } };
    }

    /// <summary>
    /// Whether an optional "put one of these somewhere" or "discard a card" has nothing to choose from: no land card in hand to put
    /// onto the battlefield, an empty hand to discard from. Only an unnamed pick among one's own objects counts (a target is checked as it's chosen).
    /// </summary>
    /// <summary>
    /// One of a "for each card type, you may put a card of that type from among the revealed cards into your hand" line's questions
    /// (Atraxa, Grand Unifier), put for its own type; null for any other "you may".
    /// </summary>
    static string PerTypeAmong(Optional optional)
    {
        if (optional.Effect is not ChangeZone { Objects: ObjectSelector { Filter: { Kinds: [{ Vocabulary: "CardType" } type], With: { } with } }, To: { } to }
            || with.OfType<Related>().FirstOrDefault(r => r.Relation == Relation.Among) is not { To: Reference { Text: { Length: > 0 } among } }
            || Said(optional, optional.Effect) is not { } line || !line.Contains("for each card type", StringComparison.OrdinalIgnoreCase))
            return null;
        var name = type.Value.ToLowerInvariant();
        var article = "aeiou".Contains(name[0]) ? "an" : "a";
        var into = to.Zone switch { nameof(Zone.Hand) => "into your hand", nameof(Zone.Battlefield) => "onto the battlefield", nameof(Zone.Graveyard) => "into your graveyard", _ => $"into {to.Zone.ToLowerInvariant()}" };
        return $"You may put {article} {name} card from among {among} {into}?";
    }

    static bool FlipsCoin(Effect effect) => effect is not null && MTGRulesIR.Lowering.NodeWalker.Nodes(effect).Any(x => x is FlipCoin);

    /// <summary>"Discard your hand", which a player with no cards in it can do too.</summary>
    static bool DiscardsTheHand(Effect effect) => effect is Discard { Player: null or PlayerSelector { Kind: PlayerKind.You }, Count: Special { Kind: "All" }, Filter: null };

    /// <summary>"You may exile your hand. If you do, draw three cards" (Herigast by its ruling, Moonring Mirror, Duplicity): a hand of no cards can be exiled too.</summary>
    static bool ExilesTheHand(Effect effect) => effect is Exile { Objects: ObjectSelector { Count: Special { Kind: "All" }, Filter: { Qualifiers: null or [], With: null or [], Zone: { Zone: nameof(Zone.Hand), Owner: PlayerSelector { Kind: PlayerKind.You } } } } };

    /// <summary>What "any player may" do, done by the one player who does.</summary>
    static Effect DoneBy(Effect effect, Selector player) => (Effect)MTGRulesIR.Lowering.SelfReferenceRepair.Rewrite(effect, node => node switch
    {
        Sacrifice { Player: PlayerSelector { Kind: PlayerKind.AnyPlayer or PlayerKind.AnyOpponent } } sacrifice => sacrifice with { Player = player },
        Discard { Player: PlayerSelector { Kind: PlayerKind.AnyPlayer or PlayerKind.AnyOpponent } } discard => discard with { Player = player },
        _ => node,
    });

    static bool NothingToChoose(Effect effect, EffectContext ctx, PlayerId chooser) => effect switch
    {
        // "If you would draw a card, you may instead put the top card of the pile you exiled into your hand" (Parallel Thoughts): with no
        // card left in the pile the draw may be given up all the same, by its ruling.
        ChangeZone { Objects: ObjectSelector { Filter.Zone.Zone: nameof(Zone.Exile) } } when ctx.Game?.ReplacingADraw == true => false,
        // "You may remove a +1/+1 counter from each of two creatures you control" (Dyadrine) with one that has any.
        RemoveCounters { Objects: ObjectSelector { Quantifier: Quantifier.Count, Count: Fixed { Value: var needed }, UpTo: false } countered } =>
            Resolver.Objects(countered with { Quantifier = Quantifier.All, Count = null }, ctx with { Controller = chooser }).Count < needed,
        // "You may remove three quest counters from among permanents you control. When you do, …" (Overseer of Vault 76) with two in all.
        RemoveCounters { Objects: ObjectSelector { Quantifier: Quantifier.All } group, Counters: { Kind: { } kind, Count: Fixed { Value: > 1 and var asked }, Prefix: not "UpTo" } } =>
            Resolver.Objects(group, ctx with { Controller = chooser }).Sum(id => ctx.State.Object(id)?.CountersOf(kind) ?? 0) < asked,
        // "You may put a card of that type from among the revealed cards into your hand" (Atraxa, Grand Unifier) with none of that
        // type revealed: nothing to ask.
        ChangeZone { Objects: ObjectSelector { Quantifier: Quantifier.Any or Quantifier.Count, Filter.With: { } with } pick }
            when with.OfType<Related>().Any(r => r.Relation == Relation.Among && r.To is Reference) =>
            Resolver.Objects(pick with { Quantifier = Quantifier.All, Count = null }, ctx with { Controller = chooser }).Count == 0,
        // (From exile too: Blight Herder's "you may put two cards your opponents own from exile into their owners' graveyards"
        // with nothing in exile.)
        ChangeZone { Objects: ObjectSelector { Quantifier: Quantifier.Any or Quantifier.Count, Filter.Zone.Zone: nameof(Zone.Hand) or nameof(Zone.Graveyard) or nameof(Zone.Exile) } pick } =>
            Resolver.Objects(pick with { Quantifier = Quantifier.All, Count = null }, ctx with { Controller = chooser }).Count == 0,
        Discard { Player: null or PlayerSelector { Kind: PlayerKind.You } } => ctx.State.Player(chooser).Hand.Count == 0,
        // "You may mill three cards" with two left: nobody may choose to mill more than there are (701.17b).
        Mill { Player: null or PlayerSelector { Kind: PlayerKind.You }, Count: { } many } => Quantities.Evaluate(many, ctx with { Controller = chooser }) > ctx.State.Player(chooser).Library.Count,
        // "You may sacrifice a permanent other than that creature or this equipment" (Saw) with no other there.
        Sacrifice { Player: null or PlayerSelector { Kind: PlayerKind.You }, Objects: ObjectSelector { Quantifier: Quantifier.Any or Quantifier.Count, UpTo: false } given } =>
            !Resolver.Objects(given with { Quantifier = Quantifier.All, Count = null }, ctx with { Controller = chooser }).Any(id => ctx.State.Object(id)?.Controller == chooser),
        // "You may cast any number of the copies without paying their mana costs" (Bloodthirsty Adversary) with no copy made,
        // its cost paid no times: nothing to cast (the "may" was asked anyway, a second question after declining to pay).
        PlayCard { Duration: null, Card: ObjectSelector { Quantifier: Quantifier.Any or Quantifier.Count, Filter.With: { } amongCopies } cards }
            when amongCopies.OfType<Related>().Any(r => r.Relation == Relation.Among && r.To is ObjectSelector { Quantifier: Quantifier.Those }) =>
            Resolver.Objects(cards with { Quantifier = Quantifier.All, Count = null }, ctx with { Controller = chooser }).Count == 0,
        // "You may forage" (Treetop Sentries) with no Food and fewer than three cards in the graveyard; "you may blight 1" (Boggart
        // Mischief) with no creature; "you may collect evidence 4" (Surveillance Monitor) with less than that there, which exiled what
        // there was and counted as done.
        KeywordAction { Actions: [{ Keyword: "Forage" }] } => ctx.State.Player(chooser).ZoneList(Zone.Graveyard).Count < 3
            && !ctx.State.Battlefield.Any(x => x.Controller == chooser && Characteristics.Of(ctx.State, x).Subtypes.Contains("Food")),
        // "You may behold a dragon" (Sarkhan, Dragon Ascendant) with none on the battlefield or in the hand: answering yes had counted as done.
        KeywordAction { Actions: [{ Keyword: "Behold" }], Objects: ObjectSelector beheld } => KeywordActions.Beholdable(beheld, ctx with { Controller = chooser }).Count == 0,
        // "You may exile it and collect evidence 4": both or neither.
        Sequence several => AllOfIt.NotAllCanBeDone(several, ctx, step => NothingToChoose(step, ctx, chooser) || !ExiledInFull(step, ctx)
            || step is Exile { Objects: Self } && ctx.Source is { } itself && (ctx.State.Object(itself) is not { } here || MovedSinceTriggered(ctx.Game, ctx.State, here) || SourceHidden(ctx.Game, ctx.State, here) || SourceLeftSince(ctx.Game, ctx.State, itself)), chooser),
        KeywordAction { Actions: [{ Keyword: "Blight" }] } => !ctx.State.Battlefield.Any(x => x.Controller == chooser && Characteristics.Of(ctx.State, x).IsCreature),
        KeywordAction { Actions: [{ Keyword: "CollectEvidence", Amount: Fixed { Value: var total } }] } when new CollectEvidence(total) is var evidence =>
            Game.EvidenceCards(evidence, chooser, ctx.Source, ctx).Sum(x => Game.EvidenceValue(evidence, x)) < total,
        // "As this land enters, you may reveal an Island or Mountain card from your hand" (Frostboil Snarl) with neither there.
        Reveal { What: ObjectSelector { Quantifier: Quantifier.Any or Quantifier.Count, Filter.Zone.Zone: nameof(Zone.Hand) } shown } =>
            Resolver.Objects(shown with { Quantifier = Quantifier.All, Count = null }, ctx with { Controller = chooser }).Count == 0,
        _ => false,
    };

    /// <summary>Whether an exile of a stated number of cards ("and four cards named {this} from your graveyard") finds that many: each counted part of it.</summary>
    static bool ExiledInFull(Effect effect, EffectContext ctx) =>
        // "You may sacrifice three other nonland permanents. If you do, …" (Scavenger's Talent) with two: it can't be done, nor
        // done in part (it sacrificed the two, once itself among them, and returned a creature each time).
        (effect is not Sacrifice { Objects: ObjectSelector { Quantifier: Quantifier.Count, Count: Fixed { Value: > 0 } many, UpTo: false } sacrificed } sacrifice
            || Resolver.Players(sacrifice.Player ?? new PlayerSelector(PlayerKind.You), ctx) is var givers
                && Resolver.Objects(sacrificed with { Quantifier = Quantifier.All, Count = null }, ctx).Count(id => ctx.Game.State.Object(id) is { Zone: Zone.Battlefield } it && givers.Contains(it.Controller)) >= many.Value)
        // "You may remove two +1/+1 counters from {this}. If you do, …" (Verazol) with one there, "tap two untapped creatures you control"
        // (Raff) with one, "discard two cards" (Thrilling Discovery) with one in hand: the same.
        // (So "remove that many reprieve counters" (Magnanimous Magistrate): with three left, a creature of mana value 4 stays dead.)
        && (effect is not RemoveCounters { Objects: Self, Counters: { Kind: { } counter, Count: Fixed { Value: > 1 } or Special { Kind: "ThatMany" } } counters }
            || Quantities.Evaluate(counters.Count, ctx) is var asMany && ctx.Source is { } holding && ctx.Game.State.Object(holding) is { } holder && holder.CountersOf(counter) >= (asMany ?? 1))
        && (effect is not Tap { Objects: ObjectSelector { Quantifier: Quantifier.Count, Count: Fixed { Value: > 1 } tapped, UpTo: false } tapping }
            || Resolver.Objects(tapping with { Quantifier = Quantifier.All, Count = null }, ctx).Count >= tapped.Value)
        && (effect is not Discard { Player: null or PlayerSelector { Kind: PlayerKind.You }, Count: Fixed { Value: > 1 } discarded, Filter: null, UpTo: false }
            || ctx.State.Player(ctx.Controller).Hand.Count >= discarded.Value)
        // "You may put two cards your opponents own from exile into their owners' graveyards" (Ulamog's Despoiler, Blight Herder) with one there.
        && (effect is not ChangeZone { Objects: ObjectSelector { Quantifier: Quantifier.Count, Count: Fixed { Value: > 1 } moved, UpTo: false, Filter.Zone.Zone: nameof(Zone.Exile) } moving }
            || Resolver.Objects(moving with { Quantifier = Quantifier.All, Count = null }, ctx).Count >= moved.Value)
        && (effect is not Exile { Objects: var objects }
        || (objects is Union { Conjunction: Connective.And } parts ? parts.Members : [objects]).All(part =>
            part is not ObjectSelector { Quantifier: Quantifier.Count, Count: Fixed { Value: > 0 } wanted, UpTo: false } counted
            || Resolver.Objects(counted with { Quantifier = Quantifier.All, Count = null }, ctx).Count >= wanted.Value));

    /// <summary>The choice "choose a counter on target permanent" makes, and the kind it's recorded as on the source.</summary>
    public const string ChosenCounterKind = "CounterKind";

    /// <summary>"That counter", "a counter of that kind": the counter kind written for one chosen before.</summary>
    public const string OfTheChosenKind = "OfTheChosenKind";

    /// <summary>The kinds of counters on a permanent, card or player that a player could choose: not the engine's own marks.</summary>
    public static IEnumerable<string> CounterKindsOn(GameState state, TargetRef on)
    {
        if (on.IsPlayer)
        {
            var player = state.Player(on.Player.Value);
            if (player.Poison > 0)
                yield return "poison";
            if (player.Energy > 0)
                yield return "energy";
            yield break;
        }
        if (on.IsObject && state.Object(on.Object.Value) is { } obj)
            // In one order always: a dictionary's own differs from run to run, and a game must replay from its seed.
            foreach (var (kind, count) in obj.CounterMap.OrderBy(x => x.Key, StringComparer.Ordinal))
                if (count > 0 && !Game.IsMarkerCounter(kind))
                    yield return kind;
    }

    /// <summary>A counter kind as written, with "of the chosen kind" read as the one the source recorded; null when none was chosen.</summary>
    /// <summary>"For each artifact you control, create a token that's a copy of it. Those tokens gain haste. Exile those tokens …"
    /// (Saheeli, the Gifted): those are all the tokens made, not the last one.</summary>
    static EffectContext EveryTokenMade(Game game, ForEachOf forEach, int firstMade, EffectContext ctx)
    {
        if (forEach.Effect is not CreateTokens)
            return ctx;
        var made = game.State.Battlefield.Where(x => x.IsToken && x.Id.Value >= firstMade).Select(x => TargetRef.Of(x.Id)).ToImmutableList();
        return made.Count == 0 ? ctx : ctx with { Affected = made, Last = made };
    }

    /// <summary>Creatures put onto the battlefield blocking: each attacker named is blocked from then on.</summary>
    static void EnterBlocking(Game game, IReadOnlyList<ObjectId> blockers, IEnumerable<ObjectId> attackers)
    {
        foreach (var attacker in attackers.ToList())
        foreach (var blocker in blockers)
            if (game.State.Object(blocker) is { Zone: Zone.Battlefield } && game.State.Object(blocker).Card.IsCreature)
            {
                if (!History.WasBlocked(game.State, attacker))
                    game.Emit(new BecameBlocked(attacker));
                game.Emit(new EnteredBlocking(blocker, attacker));
            }
    }

    internal static string CounterKindOf(string kind, EffectContext ctx) =>
        kind != OfTheChosenKind ? kind : ctx.Source is { } source ? (ctx.State.Object(source) ?? ctx.State.LastKnownOf(source))?.Chosen(ChosenCounterKind) : null;

    /// <summary>The choice kind of "choose a creature at random": one of the objects its selector names, by lot.</summary>
    public const string RandomObject = "RandomObject";

    static EffectContext Choose(ChooseEffect choose, EffectContext ctx)
    {
        var game = ctx.Game;
        var state = ctx.State;
        var chooser = Resolver.Players(choose.Chooser, ctx).FirstOrDefault(ctx.Controller);

        // "That player chooses one [pile]. Only creatures in the chosen piles can block" (Stand or Fall): the other pile is "the rest" (Game.ChoosePile).
        if (choose is { Kinds: null, From: [ObjectSelector { Filter.Kinds: [{ Value: nameof(ObjectKind.Pile) }] } onePile] })
        {
            ctx = ctx with { Bindings = new Dictionary<string, ImmutableList<TargetRef>>(ctx.Bindings ?? []) };
            var taken = Resolver.Objects(onePile, ctx).Select(TargetRef.Of).ToImmutableList();
            return ctx with { Last = taken, Affected = taken, Chosen = taken };
        }

        // Every one there is, kept under its name for what follows, when each side's are settled before either changes hands (Aminatou, the Fateshifter).
        if (choose is { Kinds: null, From: [ObjectSelector { Quantifier: Quantifier.All, Binding: { } allOf } everyOne] })
        {
            var every = Resolver.Objects(everyOne with { Binding = null }, ctx).Select(TargetRef.Of).ToImmutableList();
            ctx.Binds[allOf] = every;
            return ctx with { Last = every, Affected = every };
        }

        // "Choose a creature at random, then destroy the rest": one of them by lot, chosen by no one; "the rest" are the others.
        if (choose is { Kinds: [RandomObject], From: [ObjectSelector lotFrom] })
        {
            var pool = Resolver.Objects(lotFrom with { Quantifier = Quantifier.All, Count = null, Binding = null }, ctx).Select(TargetRef.Of).ToImmutableList();
            if (pool.Count == 0)
                return ctx with { Last = [], Affected = [], Chosen = [], Rest = [] };
            var drawn = pool[game.Rng.Next(pool.Count)];
            ImmutableList<TargetRef> picked = [drawn];
            if (lotFrom.Binding is { } binding)
                ctx.Binds[binding] = picked;
            return ctx with { Last = picked, Affected = picked, Chosen = picked, Rest = pool.Remove(drawn) };
        }

        // "Choose a land type and a basic land type. Each land of the first chosen type becomes the second chosen type":
        // the two in order, recorded as the first and the second (as "choose two basic land types" is).
        if (choose.Kinds is [var firstKind, var secondKind] && Choices.Category(firstKind) == "LandType" && Choices.Category(secondKind) == "LandType")
        {
            var firstOptions = Choices.Options(firstKind, chooser, ctx, choose.Except);
            var secondOptions = Choices.Options(secondKind, chooser, ctx, choose.Except);
            if (firstOptions is not { Count: > 0 } || secondOptions is not { Count: > 0 })
                return Skipped(game, choose, "choice of two land types", ctx);
            var first = firstOptions[Math.Clamp(game.Decide(new ChooseOne(chooser, "Choose the first land type", firstOptions)).Index, 0, firstOptions.Count - 1)];
            var second = secondOptions[Math.Clamp(game.Decide(new ChooseOne(chooser, "Choose the second land type", secondOptions)).Index, 0, secondOptions.Count - 1)];
            game.Emit(new ChoiceMade(chooser, Choices.FirstLandType, first));
            game.Emit(new ChoiceMade(chooser, Choices.SecondLandType, second));
            if (ctx.Source is { } holder)
            {
                game.Emit(new ChoiceRecorded(holder, Choices.FirstLandType, first));
                game.Emit(new ChoiceRecorded(holder, Choices.SecondLandType, second));
            }
            return ctx;
        }
        // "Choose a color and a creature type", "choose a color and an opponent": each in turn, each recorded as its kind.
        if (choose.Kinds is { Count: > 1 } several && !several.Contains(Choices.TwoBasicLandTypes))
        {
            foreach (var each in several)
                ctx = Choose(choose with { Kinds = [each] }, ctx);
            return ctx;
        }

        if (choose.Kinds is [var kind, ..])
        {
            // "Choose a number": the x of what follows ("with mana value equal to that number").
            if (kind == "Number")
            {
                // "A number between 0 and 13": within the bounds stated.
                var (least, most) = choose.Range is [var low, var high] ? (low, high) : (0, 20);
                var number = Math.Clamp(game.Decide(new ChooseNumber(chooser, "Choose a number", least, most)).Number, least, most);
                game.Emit(new ChoiceMade(chooser, kind, number.ToString()));
                if (ctx.Source is { } numHolder)
                    game.Emit(new ChoiceRecorded(numHolder, "Number", number.ToString()));
                return ctx with { X = number, LastAmount = number };
            }
            // "Choose 2, 3, or 4 at random": a number in the range, chosen by no one.
            if (kind == RandomNumber && choose.Range is [var lowest, var highest])
            {
                var random = game.Rng.Next(lowest, highest + 1);
                game.Emit(new ChoiceMade(chooser, "Number", random.ToString()));
                if (ctx.Source is { } randomHolder)
                    game.Emit(new ChoiceRecorded(randomHolder, "Number", random.ToString()));
                return ctx with { X = random, LastAmount = random };
            }
            // "Choose a counter on target permanent", "… on target permanent or player": one of the kinds of counters there
            // now, recorded for "that counter", "a counter of that kind" (PutCounters/RemoveCounters "OfTheChosenKind").
            // With none there, nothing is chosen, and what follows does nothing.
            if (kind == ChosenCounterKind)
            {
                var on = (choose.From ?? []).SelectMany(x => Resolver.Targets(x, ctx)).Distinct().ToImmutableList();
                var kinds = on.SelectMany(x => CounterKindsOn(state, x)).Distinct().ToImmutableList();
                if (ctx.Source is { } unchosen && state.Object(unchosen)?.Chosen(ChosenCounterKind) is not null)
                    game.Emit(new ChoiceRecorded(unchosen, ChosenCounterKind, null));
                if (kinds.Count == 0)
                    return ctx with { Last = on };
                var counter = kinds.Count == 1 ? kinds[0] : kinds[Math.Clamp(game.Decide(new ChooseOne(chooser, "Choose a counter", kinds)).Index, 0, kinds.Count - 1)];
                game.Emit(new ChoiceMade(chooser, kind, counter));
                if (ctx.Source is { } holder)
                    game.Emit(new ChoiceRecorded(holder, ChosenCounterKind, counter));
                return ctx with { Last = on };
            }
            // "Each opponent reveals their hand. You choose the name of a nonland card revealed this way" (Alhammarret): one of those, or none.
            if (kind == Choices.RevealedNonlandCardName)
            {
                var shown = (ctx.Affected ?? []).Where(x => x.IsObject).Select(x => state.Object(x.Object.Value)?.Card).Where(x => x is { IsLand: false }).Select(x => x.Name).Distinct().ToImmutableList();
                if (shown.Count == 0)
                    return ctx;
                var name = shown[Math.Clamp(game.Decide(new ChooseOne(chooser, "Choose the name of a nonland card revealed", shown)).Index, 0, shown.Count - 1)];
                game.Emit(new ChoiceMade(chooser, kind, name));
                if (ctx.Source is { } naming)
                    game.Emit(new ChoiceRecorded(naming, "CardName", name));
                return ctx;
            }
            if (kind == "OneOfYourOpponents")
                kind = "Opponent";
            // "Choose a player at random. That player exiles …": either player, chosen by no one.
            if (kind == "RandomPlayer")
            {
                // "A random creature from a random graveyard": one of the players with such a card, where the choice names them.
                var everyone = (choose.From is [PlayerSelector amongThem] ? Resolver.Players(amongThem, ctx).Distinct() : state.PlayersInGame).ToImmutableList();
                if (everyone.Count == 0)
                    return ctx;
                var drawn = everyone[game.Rng.Next(everyone.Count)];
                game.Emit(new ChoiceMade(chooser, "Player", state.Player(drawn).Name));
                if (ctx.Source is { } randomHolder)
                    game.Emit(new ChoiceRecorded(randomHolder, "Player", drawn.Value.ToString()));
                ctx.Binds[Resolver.ChosenPlayer] = [TargetRef.Of(drawn)];
                return ctx with { Last = [TargetRef.Of(drawn)] };
            }
            if (kind is "Opponent" or "Player")
            {
                // "Choose a player who cast one or more sorcery spells this turn": among those the selector names.
                var opponents = (choose.From is [var among] && kind == "Player" ? Resolver.Players(among, ctx).Distinct()
                    : kind == "Player" ? state.PlayersInGame : state.OpponentsOf(chooser)).ToImmutableList();
                if (opponents.Count == 0)
                    return ctx;
                // (The one opponent of a game of two isn't asked about.)
                var picked = opponents.Count == 1 ? opponents[0] : opponents[Math.Clamp(game.Decide(new ChooseOne(chooser, kind == "Player" ? "Choose a player" : "Choose an opponent", opponents.Select(x => state.Player(x).Name).ToImmutableList())).Index, 0, opponents.Count - 1)];
                if (ctx.Source is { } holder)
                    game.Emit(new ChoiceRecorded(holder, "Player", picked.Value.ToString()));
                // ("… return a creature card from your graveyard …, then that player returns …", Infernal Offering: them, whatever was done since.)
                ctx.Binds[Resolver.ChosenPlayer] = [TargetRef.Of(picked)];
                return ctx with { Last = [TargetRef.Of(picked)] };
            }
            // "You and an opponent each choose a card name": each in turn from names they know, the second kept beside the first.
            if (choose.Chooser is Union { Conjunction: Connective.And, Members: [var firstChooser, var secondChooser] } && Choices.Category(kind) == "CardName")
            {
                foreach (var (who, recordedAs) in new[] { (firstChooser, "CardName"), (secondChooser, Choices.SecondCardName) })
                {
                    if (Resolver.Players(who, ctx) is not [var naming, ..] || Choices.Options(kind, naming, ctx, choose.Except) is not { } names || names.Count == 0 && game.CardNamed is null)
                        continue;
                    var named = NameChosen(game, naming, kind, names);
                    game.Emit(new ChoiceMade(naming, kind, named));
                    if (ctx.Source is { } holder)
                        game.Emit(new ChoiceRecorded(holder, recordedAs, named));
                }
                return ctx;
            }
            // "Choose a color at random", "choose a random creature type from those in target opponent's deck": chosen by no one.
            if (choose.AtRandom == true)
            {
                var lots = choose.From is [var deckOf] && kind == "CreatureType"
                    ? state.All.Where(x => !x.IsToken && Resolver.Players(deckOf, ctx).Contains(x.Owner)).Select(x => x.FrontFace ?? x.Card).Where(x => x.IsCreature)
                        .SelectMany(x => x.Subtypes.Where(t => !Characteristics.IsLandType(t) && !TypeChange.OtherSubtypes.Contains(t))).Distinct().Order(StringComparer.Ordinal).ToImmutableList()
                    : Choices.Options(kind, chooser, ctx, choose.Except);
                if (lots is not { Count: > 0 })
                    return ctx;
                var lot = lots[game.Rng.Next(lots.Count)];
                game.Emit(new ChoiceMade(chooser, kind, lot));
                if (ctx.Source is { } lotHolder)
                    game.Emit(new ChoiceRecorded(lotHolder, Choices.Category(kind), lot));
                return ctx;
            }
            var options = Choices.Options(kind, chooser, ctx, choose.Except);
            // "Name a nonland card" with no card seen yet: any name may still be typed where the host knows the cards.
            if (options is not { Count: > 0 } && !(options is not null && game.CardNamed is not null && Choices.Category(kind) == "CardName"))
                return Skipped(game, choose, $"choice of {kind}", ctx);
            // "As this enchantment enters, choose two basic land types": two different ones, the first and the second.
            if (kind == Choices.TwoBasicLandTypes)
            {
                var first = options[Math.Clamp(game.Decide(new ChooseOne(chooser, "Choose the first basic land type", options)).Index, 0, options.Count - 1)];
                var rest = options.Remove(first);
                var second = rest[Math.Clamp(game.Decide(new ChooseOne(chooser, "Choose the second basic land type", rest)).Index, 0, rest.Count - 1)];
                game.Emit(new ChoiceMade(chooser, Choices.FirstLandType, first));
                game.Emit(new ChoiceMade(chooser, Choices.SecondLandType, second));
                if (ctx.Source is { } holder)
                {
                    game.Emit(new ChoiceRecorded(holder, Choices.FirstLandType, first));
                    game.Emit(new ChoiceRecorded(holder, Choices.SecondLandType, second));
                }
                return ctx;
            }
            // "As this artifact enters, choose two colors": two different ones, recorded together as the chosen color.
            if (kind == Choices.TwoColors)
            {
                var first = options[Math.Clamp(game.Decide(new ChooseOne(chooser, "Choose the first color", options)).Index, 0, options.Count - 1)];
                var rest = options.Remove(first);
                var second = rest[Math.Clamp(game.Decide(new ChooseOne(chooser, "Choose the second color", rest)).Index, 0, rest.Count - 1)];
                game.Emit(new ChoiceMade(chooser, "Color", first));
                game.Emit(new ChoiceMade(chooser, "Color", second));
                if (ctx.Source is { } holder)
                    game.Emit(new ChoiceRecorded(holder, "Color", first + "," + second));
                return ctx;
            }
            var choosers = Resolver.Players(choose.Chooser, ctx);
            if (choosers.Count > 1)
            {
                List<string> pickedValues = [];
                foreach (var each in choosers)
                {
                    var eachOptions = Choices.Options(kind, each, ctx, choose.Except);
                    if (eachOptions is not { Count: > 0 })
                        continue;
                    var eachValue = Choices.Category(kind) == "CardName" ? NameChosen(game, each, kind, eachOptions) : eachOptions[Math.Clamp(game.Decide(new ChooseOne(each, Choices.Prompt(kind), eachOptions)).Index, 0, eachOptions.Count - 1)];
                    if (eachValue is null)
                        continue;
                    game.Emit(new ChoiceMade(each, kind, eachValue));
                    if (ctx.Source is { } keeping)
                        game.Emit(new ChoiceRecorded(keeping, Choices.Of(Choices.Category(kind), each), eachValue));
                    pickedValues.Add(eachValue);
                }
                if (ctx.Source is { } multiSource && pickedValues.Count > 0)
                    game.Emit(new ChoiceRecorded(multiSource, Choices.Category(kind), string.Join(",", pickedValues.Distinct())));
                return ctx;
            }
            var value = Choices.Category(kind) == "CardName" ? NameChosen(game, chooser, kind, options, ctx.Source) : options[Math.Clamp(game.Decide(new ChooseOne(chooser, Choices.Prompt(kind), options)).Index, 0, options.Count - 1)];
            if (value is null)
                return Skipped(game, choose, $"choice of {kind}", ctx);
            game.Emit(new ChoiceMade(chooser, kind, value));
            if (ctx.Source is { } source)
                game.Emit(new ChoiceRecorded(source, Choices.Category(kind), value));
            return ctx;
        }

        // "Choose target creature", "choose two target creatures controlled by the same player", "choose any number of
        // target creatures": the targets were chosen as the spell was cast or the ability put on the stack; what follows
        // ("that creature", "those creatures", "one of them") is about them.
        if (choose.From is [ObjectSelector { Quantifier: Quantifier.Target }, ..])
        {
            var targeted = choose.From.SelectMany(x => Resolver.Targets(x, ctx)).Distinct().ToImmutableList();
            // "For each player, choose up to one other target artifact or creature that player controls. … the chosen permanents
            // become treasure artifacts": each slot names what was chosen for it, nothing included, so an empty "up to one" isn't
            // read as what the trigger is about (Kitesail Larcenist made itself a Treasure when no opponent's permanent was chosen).
            foreach (var slot in choose.From.OfType<ObjectSelector>())
                if (slot is { Quantifier: Quantifier.Target, Binding: { } slotBinding })
                    ctx.Binds[slotBinding] = Resolver.Targets(slot, ctx);
            return ctx with { Affected = targeted, Last = targeted, Chosen = targeted };
        }

        if (choose.From is [PlayerSelector players, ..])
        {
            var chosenPlayers = Resolver.Players(players, ctx).Select(TargetRef.Of).ToImmutableList();
            ctx.Binds[Resolver.ChosenPlayer] = chosenPlayers;
            return ctx with { Last = chosenPlayers };
        }

        if (choose.From is [ObjectSelector { Filter: { Kinds: [{ Value: nameof(ObjectKind.CardName) }] } nameFilter }])
        {
            var isNonbasic = nameFilter.Qualifiers?.Any(q => q is { Quality: "Basic", Negated: true }) == true;
            var isLand = nameFilter.Qualifiers?.Any(q => q is { Quality: "Land", Negated: false }) == true;
            // ("Choose a creature card name", "an artifact card name", "a land card name": one of that type.)
            var nameKind = isNonbasic && isLand ? Choices.NonbasicLandsName
                : nameFilter.Qualifiers is [{ Quality: "Creature" or "Artifact" or "Land", Negated: false } ofType] ? ofType.Quality + "CardName" : "CardName";
            if (NameChosen(game, chooser, nameKind, Choices.Options(nameKind, chooser, ctx, choose.Except) ?? [], ctx.Source) is not { } value)
                return Skipped(game, choose, $"choice of {nameKind}", ctx);
            game.Emit(new ChoiceMade(chooser, nameKind, value));
            if (ctx.Source is { } source)
                game.Emit(new ChoiceRecorded(source, "CardName", value));
            return ctx;
        }

        // "If two or more players are tied for lowest life total, you choose one of them": one of the players the filter
        // picks out, asked only where there's more than one; what follows ("that player") is the one chosen.
        if (choose.From is [ObjectSelector { Filter.Kinds: [{ Value: nameof(ObjectKind.Player) }] } playerKind])
        {
            var eligible = Resolver.Players(playerKind, ctx);
            if (eligible.Count == 0)
                return ctx;
            var one = eligible.Count == 1 ? eligible[0]
                : eligible[Math.Clamp(game.Decide(new ChooseOne(chooser, "Choose a player", eligible.Select(x => state.Player(x).Name).ToImmutableList())).Index, 0, eligible.Count - 1)];
            ImmutableList<TargetRef> picked = [TargetRef.Of(one)];
            if (playerKind.Binding is { } playerBinding)
                ctx.Binds[playerBinding] = picked;
            return ctx with { Last = picked };
        }

        // "Choose target nonland permanent you control and up to two target nonland permanents you don't control. Destroy one of them at random"
        // (Capricious Efreet): all that were targeted, and no further choice.
        if (choose.From is [Union { Conjunction: Connective.And, Members: { } targetedTogether }] && targetedTogether.All(x => x is ObjectSelector { Quantifier: Quantifier.Target }))
            return Choose(choose with { From = [.. targetedTogether] }, ctx);

        // "Choose a creature you control or a warped creature card you own in exile": one from either pool, bound as the first names.
        if (choose.From is [Union { Members: var pools } either] && pools.All(x => x is ObjectSelector))
        {
            var candidates = Resolver.Objects(either, ctx).Select(TargetRef.Of).Distinct().ToImmutableList();
            ImmutableList<TargetRef> picked = candidates.Count switch
            {
                0 => [],
                1 => candidates,
                _ => [game.Decide(new ChooseTargets(chooser, "Choose", candidates, 1, 1)).FirstOffered(candidates, candidates[0])],
            };
            if (pools[0] is ObjectSelector { Binding: { } eitherBinding })
                ctx.Binds[eitherBinding] = picked;
            return ctx with { Affected = picked, Last = picked, Chosen = picked };
        }
        if (choose.From is [ObjectSelector objects, ..])
        {
            // "Each player chooses five lands they control and sacrifices the rest", "each opponent chooses a creature they
            // control": each chooser in turn, among their own; what all of them chose (and left) together after.
            if (choose.Chooser is PlayerSelector { Kind: not PlayerKind.You } && objects.Filter is { } owned && MentionsThatPlayer(owned)
                && Resolver.Players(choose.Chooser, ctx) is { Count: > 1 } choosers)
            {
                ImmutableList<TargetRef> all = [], left = [];
                var each = choose with { Chooser = new PlayerSelector(PlayerKind.ThatPlayer) };
                // Each in turn, the active player first and then in turn order, each knowing what those before chose (101.4).
                foreach (var one in state.TurnOrderFrom(state.ActivePlayer).Where(choosers.Contains).ToList())
                {
                    var made = Choose(each, ctx with { Acting = one, Chosen = null });
                    all = all.AddRange(made.Affected ?? []);
                    left = left.AddRange(made.Rest ?? []);
                }
                // "Each player chooses two … creatures they control. Exile them" (Foreboding Steamboat): what every player chose, not the last one.
                if (objects.Binding is { } eachBinding)
                    ctx.Binds[eachBinding] = all;
                return ctx with { Affected = all, Last = all, Chosen = all, Rest = left };
            }
            // "Starting with you, each player chooses up to one permanent with mana value 3 or greater from among permanents
            // your opponents control": all from the one pool, each in turn (from you, when the text starts with you; else
            // from the active player), knowing what those before chose; what any of them chose together after.
            if (choose.Chooser is PlayerSelector { Kind: PlayerKind.EachPlayer or PlayerKind.EachOpponent or PlayerKind.Players } or Union { Conjunction: Connective.And, Members: [PlayerSelector { Kind: PlayerKind.You }, ..] }
                && objects.Filter is { } shared && !MentionsThatPlayer(shared) && Resolver.Players(choose.Chooser, ctx) is { Count: > 1 } sharing)
            {
                ImmutableList<TargetRef> all = [];
                var each = choose with { Chooser = new PlayerSelector(PlayerKind.ThatPlayer) };
                foreach (var one in state.TurnOrderFrom(choose.Chooser is Union ? ctx.Controller : state.ActivePlayer).Where(sharing.Contains).ToList())
                {
                    var made = Choose(each, ctx with { Acting = one, Chosen = null });
                    if (objects.Binding is { } ownBinding)
                        ctx.Binds[ownBinding + ChoiceOf(one)] = made.Affected ?? [];
                    all = all.AddRange((made.Affected ?? []).Where(x => !all.Contains(x)));
                }
                if (objects.Binding is { } sharedBinding)
                    ctx.Binds[sharedBinding] = all;
                return ctx with { Affected = all, Last = all, Chosen = all };
            }
            // "Defending player chooses an untapped creature they control": "they" is the one choosing.
            var mine = ctx;
            if (choose.Chooser is PlayerSelector { Kind: not PlayerKind.You } && ctx.Acting is null && objects.Filter is { } theirs && MentionsThatPlayer(theirs))
                mine = ctx with { Acting = chooser };
            // "Each player chooses from among the permanents they control an artifact, a creature, an enchantment, and a
            // land", "a land of each basic land type", "a permanent they control of each permanent type": one of each kind
            // in turn, each a different permanent (one with two of the kinds may fill either, but only one), none where
            // nothing of that kind is left - but a land with two of the basic land types may be chosen as each of them, as the
            // rulings on Planar Overlay and Global Ruin say; the rest is what the pools held and wasn't chosen.
            if (choose.From is { Count: > 1 } slots && slots.All(x => x is ObjectSelector { Quantifier: Quantifier.Any or Quantifier.Count, Filter: not null }))
            {
                ImmutableList<TargetRef> kept = [];
                var held = ImmutableList<ObjectId>.Empty;
                var byLandType = slots.Cast<ObjectSelector>().All(x => x.Filter.Qualifiers is [{ Negated: false, Quality: "Plains" or "Island" or "Swamp" or "Mountain" or "Forest" }]);
                foreach (var slot in slots.Cast<ObjectSelector>())
                {
                    var slotAmong = slot.Filter.With?.OfType<Related>().FirstOrDefault(x => x.Relation == Relation.Among);
                    var slotPool = slotAmong is not null ? Resolver.Objects(slotAmong.To, mine) : Resolver.Objects(slot with { Quantifier = Quantifier.All, Binding = null }, mine);
                    held = held.AddRange(slotPool.Where(x => !held.Contains(x)));
                    var slotFilter = slot.Filter with { With = slot.Filter.With?.Where(x => x != slotAmong).ToList(), Zone = null };
                    var open = slotPool.Where(id => state.Object(id) is { } obj && Resolver.PoolMatches(slotFilter, obj, mine)).Select(TargetRef.Of).Where(x => byLandType || !kept.Contains(x)).ToImmutableList();
                    var wanted = Math.Min(slot.Quantifier == Quantifier.Count ? Quantities.Evaluate(slot.Count, mine) ?? 1 : 1, open.Count);
                    if (wanted <= 0)
                        continue;
                    var kinds = string.Join(" or ", (slot.Filter.Kinds ?? []).Select(x => x.Value));
                    var label = string.Join(" ", (slot.Filter.Qualifiers ?? []).Where(x => !x.Negated).Select(x => x.Quality).Append(kinds));
                    var one = game.Decide(new ChooseTargets(chooser, $"Choose: {label.ToLowerInvariant()}", open, slot.UpTo ? 0 : wanted, wanted)).Targets?.Where(open.Contains).Distinct().Take(wanted).ToImmutableList() ?? [];
                    if (one.Count < wanted && !slot.UpTo)
                        one = one.AddRange(open.Except(one).Take(wanted - one.Count));
                    kept = kept.AddRange(one.Where(x => !kept.Contains(x)));
                }
                if (slots[0] is ObjectSelector { Binding: { } keptBinding })
                    ctx.Binds[keptBinding] = kept;
                return ctx with { Affected = kept, Last = kept, Chosen = kept, Rest = held.Select(TargetRef.Of).Where(x => !kept.Contains(x)).ToImmutableList() };
            }
            var among = objects.Filter?.With?.OfType<Related>().FirstOrDefault(x => x.Relation == Relation.Among);
            // ("Reveals that many cards from their hand. You choose one of them": several just shown, not the one permanent the trigger is about.)
            var shown = among?.To is Reference { Binding: null, Text: "those" or "them" } && ctx.TriggerSubject is not null && ctx.Affected is { Count: > 0 } affected
                ? affected.Where(x => x.IsObject).Select(x => x.Object.Value).ToImmutableList() : null;
            var pool = among is not null
                ? shown ?? (Resolver.Objects(among.To, mine) is { Count: > 0 } named ? named : (ctx.Affected ?? ctx.Last ?? []).Where(x => x.IsObject).Select(x => x.Object.Value).ToImmutableList())
                // (Which of those with the same power is the chooser's to say.)
                : Resolver.Objects(objects with { Quantifier = Quantifier.All, Filter = objects.Filter?.With?.Any(x => x is Distinct) == true ? objects.Filter with { With = objects.Filter.With.Where(x => x is not Distinct).ToList() } : objects.Filter }, mine);
            var rest = objects.Filter with { With = objects.Filter.With?.Where(x => x != among).ToList() };
            var candidates = pool.Where(id => state.Object(id) is { } obj && Resolver.PoolMatches(rest with { Zone = null }, obj, mine)).Select(TargetRef.Of).ToImmutableList();
            // "Choose any number of creatures with different powers", "any number of creatures they control with total power 4 or less".
            var anyNumber = objects.Quantifier == Quantifier.Count && objects.Count is Special { Kind: "AnyNumber" };
            var count = anyNumber ? candidates.Count : Math.Min(objects.Quantifier == Quantifier.Count ? Quantities.Evaluate(objects.Count, mine) ?? 1 : 1, candidates.Count);
            var picked = candidates.Count == 0 || count <= 0 ? [] : game.Decide(new ChooseTargets(chooser, game.ChoosingFor is { } purpose ? $"Choose {count} {purpose}" : "Choose", candidates, objects.UpTo || anyNumber ? 0 : count, count) { Unlike = anyNumber && objects.Filter?.With?.Any(x => x is Distinct) == true ? objects.Filter : null }).Targets?.Where(candidates.Contains).Distinct().Take(count).ToImmutableList() ?? candidates.Take(count).ToImmutableList();
            if (picked.Count < count && !objects.UpTo && !anyNumber)
                picked = picked.AddRange(candidates.Except(picked).Take(count - picked.Count));
            if (anyNumber)
                picked = Filters.WithinTotal(state, objects.Filter, Filters.DistinctBy(picked, objects.Filter, state, x => state.Object(x.Object.Value)), q => Quantities.Evaluate(q, mine));
            // "Choose a card from it, then choose a card from their graveyard. Exile the chosen cards": a choice of something
            // else adds to what was chosen; a choice among what was chosen ("that player chooses one of them") replaces it.
            var chosen = ctx.Chosen is { Count: > 0 } before && !picked.All(before.Contains) ? before.AddRange(picked.Except(before)) : picked;
            // "Choose a creature you control and an opponent. … that opponent gains control of that creature": the name the
            // choice is bound to is what was picked, not every candidate the pool held.
            if (objects.Binding is { } chosenBinding)
            {
                ctx.Binds[chosenBinding] = picked;
                // "… When the chosen creature leaves the battlefield, …": noted where another ability names it (Game.Linked).
                game.NoteLinked(ctx, chosenBinding, picked);
            }
            if (ctx.Source is { } chosenSource && picked.Any(x => x.IsObject) && state.Object(chosenSource) is { Zone: Zone.Battlefield })
            {
                game.Emit(new ChoiceRecorded(chosenSource, "ChosenObject", string.Join(',', picked.Where(x => x.IsObject).Select(x => x.Object.Value.Value))));
                // (And which object each was then: one that leaves and comes back is another, 400.7.)
                game.Emit(new ChoiceRecorded(chosenSource, Characteristics.ChosenObjectAt, string.Join(',', picked.Where(x => x.IsObject).Select(x => state.Object(x.Object.Value)?.ZoneChangeCount ?? 0))));
                // "Enchanted creature is a copy of the chosen creature" (Metamorphic Alteration): of what that one is as it's chosen.
                if (picked is [{ IsObject: true } model] && Characteristics.CopiesTheChosen(game.State.Object(chosenSource)) && game.State.Object(model.Object.Value) is { } modelled)
                    game.Emit(new CopyModelNoted(chosenSource, Characteristics.Copiable(game.State, modelled)));
            }
            return ctx with { Affected = picked, Last = picked, Chosen = chosen, Rest = pool.Select(TargetRef.Of).Where(x => !picked.Contains(x)).ToImmutableList() };
        }

        return Skipped(game, choose, "choice", ctx);
    }
}
