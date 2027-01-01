using MTGEngine.Core;

namespace MTGDuel.Server.Play;

/// <summary>
/// Where a human wants to be asked for priority, MTGO style: steps of their own turn and of the opponent's turn
/// (the phase bar's stops), and how much the server passes for them otherwise. <see cref="NoStackPauses"/>: the
/// screen doesn't hold on the bot's permanent spells that target nothing (they just "flash in"), and holds on its other
/// spells and abilities for <see cref="StackPauseMs"/>, long enough to see what was cast and what it targets; whenever
/// the player could respond, their priority prompt stops there anyway. <see cref="FastMode"/>: only the steps marked on the
/// phase bar stop, and what the player asks for with Ctrl (<see cref="StopPolicy.RequestStop"/>, <see cref="StopPolicy.Hold"/>).
/// </summary>
public sealed record StopSettings(
    IReadOnlyList<string> MyTurn,
    IReadOnlyList<string> TheirTurn,
    bool AutoPassOwnSpells = true,
    bool SkipWhenNothingToDo = true,
    bool NoStackPauses = false,
    int StackPauseMs = 1200,
    bool FastMode = false)
{
    public static readonly StopSettings Default = new(
        [nameof(Step.Main1), nameof(Step.Main2)],
        [nameof(Step.DeclareAttackers), nameof(Step.End)]);

    public bool StopsAt(Step step, bool myTurn) => (myTurn ? MyTurn : TheirTurn).Contains(step.ToString());
}

/// <summary>Passing ahead, MTGO's function keys: until the turn ends but stopping for the opponent's spells (F4-like), or through everything until the next turn, attacking with nothing (F6-like, and the numpad's +); or from the first main phase to an attack with every creature that can (A); or through everything until the player's own next turn begins, the opponent's turn included (the numpad's -).</summary>
public enum PassMode { None, UntilNextTurn, PassTurn, AttackWithAll, UntilMyTurn }

/// <summary>
/// Decides whether a human's priority is passed for them. Asked only for <see cref="ChooseAction"/>: every other
/// decision (targets, attackers, blockers, modes, mulligans) always goes to the player.
/// </summary>
public sealed class StopPolicy
{
    public StopSettings Settings { get; set; } = StopSettings.Default;
    PassMode _mode;
    int _modeTurn;
    int? _lastSeenTop;
    bool _justActed;
    bool _holding;
    volatile bool _stopRequested;
    // The turn whose combat the player keeps priority in (-1: none), and whether the attack on its way will be such a one.
    int _combatHeld = -1;
    bool _holdAttack;

    public void SetMode(PassMode mode, int turn) => (_mode, _modeTurn, _combatHeld, _holdAttack) = (mode, turn, -1, false);

    public PassMode Mode => _mode;

    /// <summary>Ctrl was pressed while the game went on without the player: their next priority is theirs, whatever the stops say, and passing ahead is over.</summary>
    public void RequestStop() => _stopRequested = true;

    /// <summary>The game was taken back, or a new one begins: what was to be passed or stopped at from there on no longer holds.</summary>
    public void Rewound() => (_mode, _stopRequested, _combatHeld, _holdAttack) = (PassMode.None, false, -1, false);

    /// <summary>Ctrl was held as attackers or blockers were declared: the player gets priority with the attackers declared and again after blocks, whatever the stops say.</summary>
    public void HoldCombat(int turn) => _combatHeld = turn;

    /// <summary>Whether the player's triggers put on the stack in the default order are passed over too, rather than shown first to be ordered again.</summary>
    public bool SkipsReorder => Settings.FastMode || PassesAll;

    bool PassesAll => _mode is PassMode.PassTurn or PassMode.UntilMyTurn;

    /// <summary>The attack the player's passing ahead has already settled this turn: true for every creature that can, false for none, null to ask them.</summary>
    public bool? Attack(GameState state, ChooseAttackers decision)
    {
        if (state.Turn != _modeTurn || state.ActivePlayer != decision.Player)
            return null;
        if (PassesAll)
            return false;
        if (_mode != PassMode.AttackWithAll)
            return null;
        _mode = PassMode.None;
        if (_holdAttack)
            HoldCombat(state.Turn);
        _holdAttack = false;
        return true;
    }

    /// <summary>Whether to pass for the player at this priority.</summary>
    public bool AutoPass(GameState state, ChooseAction decision)
    {
        if (_mode != PassMode.None && state.Turn != _modeTurn && (_mode != PassMode.UntilMyTurn || state.ActivePlayer == decision.Player))
            _mode = PassMode.None;
        if (_stopRequested)
        {
            (_stopRequested, _mode) = (false, PassMode.None);
            return false;
        }
        var me = decision.Player;
        // "Unless they pay {1} before that step" (Nafs Asp), at the last moment for it: asked like any other payment, whatever the stops say and however far ahead they pass.
        if (state.StackIsEmpty && decision.Options.OfType<PayBeforehand>().Any(x => Game.LastChanceToPay(state, x)))
            return false;
        // On the way to the attack; past it (nothing could attack after all), the stops hold again.
        if (_mode == PassMode.AttackWithAll && (state.ActivePlayer != me || state.Step is not (Step.Main1 or Step.BeginCombat)))
            _mode = PassMode.None;
        var top = state.Stack.Count > 0 ? state.Stack[^1] : null;
        var newTop = top is not null && top.Id != _lastSeenTop;
        var onlyPass = OnlyPass(state, me, decision.Options);

        if (PassesAll || _mode == PassMode.AttackWithAll && top is null)
            return true;
        // An attack or blocks declared with Ctrl held: the moments for combat tricks, before blocks and after.
        if (_combatHeld == state.Turn && state.Step is (Step.DeclareAttackers or Step.DeclareBlockers) && (top is null || newTop && top.Controller != me))
            return false;
        if (Settings.FastMode && _mode != PassMode.UntilNextTurn)
            return FastPass(state, me, top, newTop, onlyPass);
        if (top is not null && top.Controller != me && newTop)
            return Settings.SkipWhenNothingToDo && onlyPass;
        if (_mode == PassMode.UntilNextTurn)
            return true;
        // Priority kept (Ctrl held as they cast or activated): asked for what they put on the stack and for the triggers of their
        // own that come of it, until the stack is empty.
        if (top is null)
            _holding &= _justActed;
        else if (_holding && top.Controller == me && newTop)
            return false;
        // A trigger of the player's own just put on the stack: passed like their spells (the user's wish: almost never does anyone
        // answer their own Intrepid Rabbit), else a moment to respond to it, when they have something to do. Phyrexian Dreadnought's
        // "sacrifice it unless …" is answered by holding Ctrl as it's cast.
        if (top is not null && top.Controller == me && newTop && !_justActed && top.Kind != StackKind.Spell)
            return Settings.AutoPassOwnSpells || Settings.SkipWhenNothingToDo && onlyPass;
        if (top is not null && top.Controller == me)
            return newTop && _justActed ? Settings.AutoPassOwnSpells : !_justActed;
        // Having just acted (played a land, say), the player gets priority back to do more, unless there's nothing more
        // they can do: then, skipping, it's passed for them (a Plains on turn one with no one-mana white spell ends the turn).
        // (Not with mana floating: tapping Ancient Tomb to spend its {C}{C} through Darkwater Catacombs' filter, the spells
        // aren't offered until the filter is activated, and passing would empty the pool and skip the turn.)
        if (_justActed)
            return Settings.SkipWhenNothingToDo && onlyPass && state.Player(me).Pool.Total == 0;
        if (top is not null)
            return true;
        // Greasefang can return a Vehicle after the main phase. Give its controller a chance to crew before attackers.
        if (state.Step == Step.BeginCombat && state.ActivePlayer == me && decision.Options.OfType<ActivateAbility>().Any(a =>
            state.Object(a.Source) is { Tapped: false } vehicle && !Characteristics.Of(state, vehicle).IsCreature
            && Characteristics.AbilitiesOf(state, vehicle).ElementAtOrDefault(a.Index) is MTGRulesIR.Model.ActivatedAbility
                { Costs: [TapCreaturesWithPower { Saddle: false }] }))
            return false;
        // Blocks are declared and attackers are in combat: the moment to pump, sacrifice, or remove an attacker (Atog after
        // its pumps resolve, Psychatog after it's blocked), whatever the stops say, when they have something to do.
        if (state.Step == Step.DeclareBlockers && !onlyPass && state.Battlefield.Any(x => x.Attacking))
            return false;
        // Attackers declared on the player's own turn: the moment before blocks to remove a blocker or pump an attacker
        // (Parallax Wave exiling the creatures that could block), whatever the stops say, when they have something to do.
        if (state.Step == Step.DeclareAttackers && state.ActivePlayer == me && !onlyPass && state.Battlefield.Any(x => x.Controller == me && x.Attacking))
            return false;
        // Attackers declared on the opponent's turn: the moment to make a blocker out of a land (Mutavault), whatever the stops
        // say (the playtester's lean stops passed it, and the Mutavault couldn't block).
        if (state.Step == Step.DeclareAttackers && state.ActivePlayer != me && state.Battlefield.Any(x => x.Attacking)
            && decision.Options.OfType<ActivateAbility>().Any(a => state.Object(a.Source) is { } land && land.Card.IsLand && !Characteristics.Of(state, land).IsCreature
                && Characteristics.AbilitiesOf(state, land).ElementAtOrDefault(a.Index) is MTGRulesIR.Model.ActivatedAbility { Effect: var animate }
                && MTGRulesIR.Lowering.NodeWalker.Nodes(animate).Any(n => n is MTGRulesIR.Model.Animate { Objects: MTGRulesIR.Model.Self }
                    || n is MTGRulesIR.Model.BecomesAspect { Aspects: var aspects } && aspects.Any(t => t.Value == "Creature"))))
            return false;
        // An ability that can be activated only during this step ("any player may activate this ability but only during
        // their draw step", Well of Knowledge): a stop here whatever the stops say, or it could never be used.
        if (decision.Options.OfType<ActivateAbility>().Any(a => OnlyDuring(state, a)))
            return false;
        return !Settings.StopsAt(state.Step, state.ActivePlayer == me) || Settings.SkipWhenNothingToDo && onlyPass;
    }

    /// <summary>Whether the player has nothing to do but pass: no spell or ability they could use now, only mana.</summary>
    public static bool OnlyPass(GameState state, PlayerId me, IReadOnlyList<LegalAction> options) =>
        options.All(x => x is PassPriority or TapForMana or IgnoreSearchTax || x is ActivateAbility a && Views.Prompts.IsManaAbility(state, a) && !ManaOnlyByHand(state, me, a));

    /// <summary>
    /// Fast mode: asked for each of the opponent's spells they could answer, at the steps marked on the phase bar (there, for the opponent's abilities too), once the opponent has
    /// blocked their attack when there's something they could do (a combat trick; an attack nobody blocked goes on), and for what the player
    /// puts on the stack with Ctrl held; everything else is passed, their own spells and triggers included.
    /// </summary>
    bool FastPass(GameState state, PlayerId me, StackItem top, bool newTop, bool onlyPass)
    {
        if (top is null)
            _holding &= _justActed;
        else if (_holding && newTop)
            return false;
        if (top is not null && newTop && top.Controller == me)
            return true;
        // The opponent's spell, whatever the step, when they have something to answer it with.
        if (top is { Kind: StackKind.Spell } && newTop && !onlyPass)
            return false;
        // In the middle of something (a land tapped by hand, a land played): priority stays while there's more to do.
        if (_justActed && !newTop)
            return Settings.SkipWhenNothingToDo && onlyPass && state.Player(me).Pool.Total == 0;
        if (top is not null && !newTop)
            return true;
        if (top is null && !onlyPass && state.Step == Step.DeclareBlockers && state.ActivePlayer == me && state.Battlefield.Any(x => x.BlockingAll.Any()))
            return false;
        return !Settings.StopsAt(state.Step, state.ActivePlayer == me) || Settings.SkipWhenNothingToDo && onlyPass;
    }

    /// <summary>
    /// A mana ability whose cost payment won't pay for the player, as it takes something else (Skirk Prospector's "sacrifice
    /// a goblin: add {r}"): with a spell in hand, activating it by hand is something to do (a Goblin Lackey it pays for).
    /// </summary>
    static bool ManaOnlyByHand(GameState state, PlayerId me, ActivateAbility action) =>
        state.Object(action.Source) is { } source
        && Characteristics.AbilitiesOf(state, source).ElementAtOrDefault(action.Index) is MTGRulesIR.Model.ActivatedAbility ability
        // A mana ability that also draws a card (Chromatic Sphere, Selvala): cracking it for the draw is something to do on its own.
        && (MTGRulesIR.Lowering.NodeWalker.Nodes(ability.Effect).Any(n => n is MTGRulesIR.Model.Draw)
            // A cost the auto-payer never spends: sacrificing, tapping or untapping another permanent, exiling, discarding or
            // milling (Skirk Prospector, Birchlore Rangers, Cadaverous Bloom, Bog Witch, Charmed Pendant).
            || ability.Costs.Any(c => c is MTGRulesIR.Model.ActionCost { Action: MTGRulesIR.Model.Sacrifice { Objects: not MTGRulesIR.Model.Self }
                or MTGRulesIR.Model.Tap { Objects: not MTGRulesIR.Model.Self } or MTGRulesIR.Model.Untap { Objects: not MTGRulesIR.Model.Self }
                or MTGRulesIR.Model.Exile { Objects: not MTGRulesIR.Model.Self } or MTGRulesIR.Model.Discard or MTGRulesIR.Model.Mill })
            && state.Player(me).Hand.Select(state.Object).Any(x => x is { Card.IsLand: false }));

    static bool OnlyDuring(GameState state, ActivateAbility action)
    {
        if (state.Object(action.Source) is not { } source || Views.Prompts.IsManaAbility(state, action))
            return false;
        var abilities = Characteristics.AbilitiesOf(state, source);
        // (A card's ability from the graveyard, Eternal Dragon's "return this card from your graveyard to your hand. activate
        // only during your upkeep", is a ZoneAbility.)
        return action.Index + 1 < abilities.Count && abilities[action.Index] is MTGRulesIR.Model.ActivatedAbility or ZoneAbility
            && abilities[action.Index + 1] is MTGRulesIR.Model.ActivationLimits { Timings: var timings } && timings.Any(t => t.Kind == "During");
    }

    /// <summary>Ctrl was held at a choice on the way of a spell or ability (its target, its mode).</summary>
    public void Hold() => _holding = true;

    /// <summary>After any answer to a <see cref="ChooseAction"/>: what the player saw, and whether they did something (and so want priority back).</summary>
    /// <param name="holding">Ctrl was held: they keep priority over what they do.</param>
    public void Answered(GameState state, LegalAction chosen, bool holding = false)
    {
        if (chosen is not PassPriority)
        {
            _holding = holding;
            // They did something else on the way to the attack: it's no longer settled.
            if (_mode == PassMode.AttackWithAll)
                _mode = PassMode.None;
        }
        // Passed with Ctrl held: on the way to an attack with everything, that attack is held; else, in fast mode, the next priority is theirs.
        else if (holding && _mode == PassMode.AttackWithAll)
            _holdAttack = true;
        else if (holding && _mode == PassMode.None && Settings.FastMode)
            _stopRequested = true;
        _lastSeenTop = state.Stack.Count > 0 ? state.Stack[^1].Id : null;
        _justActed = chosen is not PassPriority;
    }
}
