using MTGEngine.Core;
using MTGRulesIR.Model;
using Zone = MTGEngine.Core.Zone;

namespace MTGDuel.Server.Views;

/// <summary>Engine decisions as prompts for the client, and the client's answers back as engine responses.</summary>
public static class Prompts
{
    /// <summary>"Declare blockers", naming each attacker a lone block can't stop ("Ulamog needs 3 or more blockers"): fewer are dropped.</summary>
    public static string BlockersPrompt(GameState state, ChooseBlockers blockers)
    {
        var needs = blockers.LegalBlocks.Select(x => x.Attacker).Distinct().Select(state.Object).Where(x => x is not null)
            .Select(x => (Name: x.FaceDown ? "A face-down creature" : x.Card.Name, Least: Game.FewestBlockers(state, x))).Where(x => x.Least > 1)
            .GroupBy(x => x).Select(x => $"{(x.Count() > 1 ? "each " : "")}{x.Key.Name} needs {x.Key.Least} or more blockers").ToList();
        return needs.Count == 0 ? blockers.Prompt : $"{blockers.Prompt} ({string.Join("; ", needs)})";
    }

    /// <summary>Why these blocks can't be declared together, null when they can: <see cref="Game.BlocksRefused"/> in words.</summary>
    public static string BlocksWarning(Game game, IReadOnlyList<(ObjectId Blocker, ObjectId Attacker)> blocks)
    {
        var refused = game.BlocksRefused(blocks);
        string Name(ObjectId id) => game.State.Object(id) is { FaceDown: false } shown ? shown.Card.Name : "A face-down creature";
        var why = refused.GroupBy(x => x.Attacker).Select(x => (Attacker: x.Key, Least: game.State.Object(x.Key) is { } attacker ? Game.FewestBlockers(game.State, attacker) : 1, Blocks: x.ToList()))
            .Select(x => blocks.Count(b => b.Attacker == x.Attacker) < x.Least
                ? $"{Name(x.Attacker)} can't be blocked by fewer than {x.Least} creatures."
                : $"{string.Join(", ", x.Blocks.Select(b => Name(b.Blocker)))} can't block {Name(x.Attacker)} with the blocks as they are.").Distinct().ToList();
        return why.Count == 0 ? null : string.Join(" ", why);
    }

    public static PromptView ToPrompt(long seq, GameState state, Decision decision) => decision switch
    {
        ChooseAction choose => new PromptView(seq, choose.Player.Value, "action", choose.Paying is { } paying ? $"To pay {paying}, activate mana abilities, or pass to not pay" : PriorityText(state, choose.Player),
            Actions: WithBothHalves(state, choose.Player, Actions(state, choose))),
        YesNo yes when yes.Prompt.StartsWith(Game.KeepPrompt, StringComparison.Ordinal) =>
            new PromptView(seq, yes.Player.Value, "mulligan", yes.Prompt),
        YesNo yes => new PromptView(seq, yes.Player.Value, "yesno", YesNoWording.Text(state, yes)),
        ChooseTargets targets => new PromptView(seq, targets.Player.Value, targets.Prompt == Game.BottomPrompt ? "bottom" : "targets", TargetWording.Text(state, targets),
            Candidates: targets.Candidates.Select(ViewProjector.Target).ToList(), Min: targets.Min, Max: targets.Max, Source: targets.Source?.Value, Cancelable: targets.Cancelable),
        ChooseAttackers attackers => new PromptView(seq, attackers.Player.Value, "attackers", attackers.Prompt,
            Attackers: attackers.Candidates.Select(x => x.Value).ToList(), Defenders: attackers.Defenders.Select(ViewProjector.Target).ToList()),
        ChooseBlockers blockers => new PromptView(seq, blockers.Player.Value, "blockers", BlockersPrompt(state, blockers),
            Blocks: blockers.LegalBlocks.Select(x => new BlockOption(x.Blocker.Value, x.Attacker.Value)).ToList(), Refusals: BlockWording.Refusals(state, blockers)),
        ChooseOne one => new PromptView(seq, one.Player.Value, "choose", one.Prompt, Choices: one.Options, AnyName: one.AnyName,
            ChoiceObjects: one.TriggerSources?.Select(x => x.Value).ToList()),
        ChooseNumber number => new PromptView(seq, number.Player.Value, "number", number.Prompt, Min: number.Min, Max: number.Max, Suggested: number.Suggested ?? MostMana(state, number), Source: number.Source?.Value, Cancelable: number.Cancelable),
        DivideDamage divide => new PromptView(seq, divide.Player.Value, "divide", divide.Prompt, Min: divide.Total, Max: divide.Total, Source: divide.From.Value,
            Shares: divide.Among.Select(x => new ShareView(x.Creature.Value, x.Lethal, x.Suggested)).ToList()),
        _ => new PromptView(seq, decision.Player.Value, "unknown", decision.Prompt),
    };

    static string PriorityText(GameState state, PlayerId player) =>
        state.Stack.Count > 0 ? "Respond, or pass to let the top of the stack resolve"
        : state.ActivePlayer == player && state.IsMainPhase ? "Play a land or cast a spell, or pass"
        : $"{Moment(state, player)} Cast or use something, or pass";

    /// <summary>Where the turn has got to, as one would say it across a table.</summary>
    static string Moment(GameState state, PlayerId player)
    {
        var mine = state.ActivePlayer == player;
        return state.Step switch
        {
            Step.Upkeep => mine ? "Your upkeep." : "Their upkeep.",
            Step.Draw => mine ? "You have drawn for the turn." : "They have drawn for the turn.",
            Step.Main1 or Step.Main2 => "Their main phase.",
            Step.BeginCombat => mine ? "Combat begins, before you attack." : "Combat begins, before they attack.",
            Step.DeclareAttackers => "Attackers are declared.",
            Step.DeclareBlockers => state.Battlefield.Any(x => x.Blocking is not null) ? "Blockers are declared." : "Nothing blocks.",
            Step.CombatDamage => "Combat damage is dealt.",
            Step.EndCombat => "Combat is ending.",
            Step.End => mine ? "Your turn is ending." : "Their turn is ending.",
            _ => mine ? "Your turn." : "Their turn.",
        };
    }

    /// <summary>
    /// An X paid in mana begins at the most there is mana for, which is what is wanted nearly always: from 0, OK cast a Fireball for
    /// nothing. Null for any other number, for the most of those may be one's life or one's hand.
    /// </summary>
    static int? MostMana(GameState state, ChooseNumber number) =>
        number is { Cancelable: true, Source: { } id } && state?.Object(id) is { } source
        && (source.Zone == Zone.Battlefield
            ? Characteristics.AbilitiesOf(state, source).OfType<ActivatedAbility>().Where(a => a.Costs.Any(NamesX)).ToList() is { Count: > 0 } those && those.All(a => a.Costs.Where(NamesX).All(c => c is PayMana))
            : source.Card.ManaCost.X > 0)
            ? number.Max : null;

    static bool NamesX(MTGRulesIR.Model.Cost cost) =>
        cost is PayMana mana ? mana.Symbols.Contains("{X}", StringComparer.OrdinalIgnoreCase) : MTGRulesIR.Lowering.NodeWalker.Nodes(cost).Any(n => n is Variable { Name: "X" });

    /// <summary>
    /// Options for a priority decision, marking mana abilities that auto-payment will spend as a last resort (Treasure,
    /// Gemstone Mine) so the text client doesn't claim payment never uses them.
    /// </summary>
    static List<ActionOption> Actions(GameState state, ChooseAction choose)
    {
        ImmutableList<ManaPayment.Source> autoSources = null;
        return choose.Options.Select((option, i) =>
        {
            if (option is ActivateAbility activate && IsManaAbility(state, activate))
            {
                autoSources ??= [.. ManaPayment.Sources(state, choose.Player, spending: true), .. ManaPayment.FilterSources(state, choose.Player)];
                // Plain tap sources have AbilityIndex < 0; match only abilities payment actually taps automatically (not
                // Nykthos, Shrine to Nyx's devotion ability sharing a permanent with "{t}: add {c}"). Filter sources
                // (Fetid Heath, Signets) carry their exact AbilityIndex.
                var ability = state.Object(activate.Source) is { } src ? Characteristics.AbilitiesOf(state, src).ElementAtOrDefault(activate.Index) as ActivatedAbility : null;
                var autoPay = autoSources.Any(s => s.Id == activate.Source && (s.AbilityIndex == activate.Index || s.AbilityIndex < 0 && ability is not null && ManaPayment.PaysAutomatically(ability)));
                return new ActionOption(i, "mana", activate.Source.Value,
                    string.IsNullOrWhiteSpace(activate.Text) ? $"Activate {Name(state, activate.Source)}" : activate.Text,
                    AbilityIndex: activate.Index, AutoPay: autoPay);
            }
            return Action(state, option, i);
        }).ToList();
    }

    static ActionOption Action(GameState state, LegalAction action, int index) => action switch
    {
        PassPriority => new ActionOption(index, "pass", null, "Pass"),
        PlayLand land => new ActionOption(index, "land", land.Card.Value, land.Back ? $"Play {Name(state, land.Card)} (back face)" : $"Play {Name(state, land.Card)}", Back: land.Back),
        CastSpell cast => new ActionOption(index, "cast", cast.Card.Value, CastText(state, cast), cast.MaxX, cast.Free, cast.Alternative),
        ActivateAbility activate => new ActionOption(index, IsManaAbility(state, activate) ? "mana" : "activate", activate.Source.Value,
            string.IsNullOrWhiteSpace(activate.Text) ? $"Activate {Name(state, activate.Source)}" : activate.Text, AbilityIndex: activate.Index),
        TapForMana tap => new ActionOption(index, "mana", tap.Source.Value, "Add {" + (tap.Color is { } c ? ManaCost.Symbol(c) : "C") + "}"),
        // A land tapped by hand this priority, taken back: clicking it again (or Ctrl+Z, the last one).
        UndoManaTap undo => new ActionOption(index, "untap", undo.Source.Value, $"Untap {Name(state, undo.Source)}"),
        // A room's locked door, unlocked from the room itself (clicking the room offers it).
        UnlockDoor unlock => new ActionOption(index, "activate", unlock.Room.Value,
            state.Object(unlock.Room) is { } room && Game.LockedDoors(room).FirstOrDefault(x => x.Back == unlock.Back).Face is { } door ? $"Unlock {door.Name.Split(" // ")[0]}" : "Unlock a door"),
        // A face-down permanent turned up: named for its controller, who knows what it is, with what turning it costs.
        TurnFaceUp turn => new ActionOption(index, "activate", turn.Permanent.Value,
            state.Object(turn.Permanent) is { } down && Game.PrintedFaceUpMana(down) is { } cost ? $"Turn {Name(state, turn.Permanent)} face up ({cost})" : $"Turn {Name(state, turn.Permanent)} face up"),
        EndEffect end => new ActionOption(index, "activate", end.Permanent.Value, $"Pay to end the effect on {Name(state, end.Permanent)}"),
        // Anything else: its own words, never an object's number.
        _ => new ActionOption(index, "other", null, System.Text.RegularExpressions.Regex.Replace(action.ToString(), @"#\d+", m => Name(state, new ObjectId(int.Parse(m.Value[1..]))))),
    };

    /// <summary>
    /// A card in hand with two halves that can be cast always offers both: each legal option names its half and that half's
    /// cost, and a half with no legal option is listed disabled, so clicking the card shows the choice (and what isn't
    /// possible) rather than quietly casting the one half that is.
    /// </summary>
    static List<ActionOption> WithBothHalves(GameState state, PlayerId player, List<ActionOption> options)
    {
        foreach (var obj in state.Player(player).Hand.Select(state.Object).Where(x => x is { Card: { BackCastableFromHand: true, Back: not null } }))
        {
            var card = obj.FrontFace ?? obj.Card;
            var halves = new[] { (Name: card.Name.Split(" // ")[0], Cost: card.ManaCost, Land: card.Types.Contains("Land"), Back: false),
                (Name: card.Back.Name, Cost: card.Back.ManaCost, Land: card.Back.Types.Contains("Land"), Back: true) };
            for (var i = 0; i < options.Count; i++)
            {
                var option = options[i];
                if (option.Object != obj.Id.Value || option.Kind is not ("cast" or "land") || option.Alternative == Game.FusedCast)
                    continue;
                var back = option.Kind == "land" ? option.Back : Game.CastsBack(option.Alternative);
                var half = halves[back ? 1 : 0];
                options[i] = option with { Face = half.Name, Cost = half.Land ? null : half.Cost?.ToString() };
            }
            foreach (var half in halves)
                if (!options.Any(x => x.Object == obj.Id.Value && x.Face == half.Name))
                    options.Add(new ActionOption(-1, half.Land ? "land" : "cast", obj.Id.Value, half.Land ? $"Play {half.Name}" : $"Cast {half.Name}", Back: half.Back,
                        Face: half.Name, Cost: half.Land ? null : half.Cost?.ToString(), Disabled: true));
        }
        return options;
    }

    static string CastText(GameState state, CastSpell cast)
    {
        var name = FaceName(state, cast);
        var from = state.Object(cast.Card)?.Zone is { } zone and not Zone.Hand ? $" from {zone.ToString().ToLowerInvariant()}" : "";
        return cast.Free ? $"Cast {name}{from} without paying its mana cost"
            : Game.AlternativeCostText(state, cast) is { } paying ? $"Cast {name}{from} {paying}"
            : cast.Alternative >= 0 ? $"Cast {name}{from} (alternative cost {cast.Alternative % Game.BackAlternative + 1})"
            // "Cast Exalted Angel face down", "Cast Deep Analysis from graveyard with flashback": not two identical "Cast Exalted Angel".
            : Game.AlternativeName(cast.Alternative) is { } how ? $"Cast {name}{from} {how}"
            : $"Cast {name}{from}{XOnlyZero(state, cast)}";
    }

    /// <summary>
    /// " with X = 0" for an X spell the mana on hand pays only with X at 0 (Secure the Wastes with one land up): the spell
    /// wouldn't ask for X, so the option says what it does.
    /// </summary>
    static string XOnlyZero(GameState state, CastSpell cast) =>
        !cast.Free && cast.MaxX <= 0 && state.Object(cast.Card)?.Card.ManaCost is { X: > 0 } ? " with X = 0" : "";

    static string Name(GameState state, ObjectId id) => (state.Object(id) ?? state.LastKnownOf(id))?.Card.Name ?? "a card";

    /// <summary>
    /// The half a cast casts, for a card with two (a room's door, a split card's half, an adventure, a modal back face): the
    /// back face's name for <see cref="Game.BackFaceCast"/>, both for a fused cast, else the front's. Otherwise the card's name.
    /// </summary>
    static string FaceName(GameState state, CastSpell cast)
    {
        if (state.Object(cast.Card) is not { } obj)
            return "a card";
        var card = obj.FrontFace ?? obj.Card;
        if (card.Back is not { } back)
            return obj.Card.Name;
        var front = card.Name.Split(" // ")[0];
        return cast.Alternative switch
        {
            _ when Game.CastsBack(cast.Alternative) => back.Name,
            Game.FusedCast => $"{front} // {back.Name} (fused)",
            _ => obj.Transformed ? obj.Card.Name : front,
        };
    }

    /// <summary>A mana ability (the engine's test, Game.IsManaEffect): it adds mana and doesn't use the stack, a pain land's "add {U} or {R}, then 1 damage to you" too.</summary>
    // (Not one with a target, which uses the stack (rule 605.1a): Deathrite Shaman's "exile target land card from a graveyard.
    // Add one mana of any color.")
    public static bool IsManaAbility(GameState state, ActivateAbility activate) =>
        state.Object(activate.Source) is { } obj
        && Characteristics.AbilitiesOf(state, obj).ElementAtOrDefault(activate.Index) is ActivatedAbility { Effect: var effect } && Game.IsManaEffect(effect)
        && !TargetSlots.Of([effect]).Any();

    /// <summary>The client's answer as the engine's response; anything that doesn't fit the decision falls back to its safe default (pass, nothing chosen).</summary>
    public static DecisionResponse ToResponse(Decision decision, PromptAnswer answer)
    {
        static TargetRef Ref(TargetView x) => new(x.Object is { } o ? new ObjectId(o) : null, x.Player is { } p ? new PlayerId(p) : null, x.Ability);
        return decision switch
        {
            ChooseAction choose => DecisionResponse.Choose(answer.Index >= 0 && answer.Index < choose.Options.Count ? answer.Index : choose.Options.FindIndex(x => x is PassPriority)),
            YesNo => new DecisionResponse(Yes: answer.Yes),
            // Backing out of a spell being cast or an ability being activated, where the engine allows it.
            ChooseTargets { Cancelable: true } when answer.Cancel => new DecisionResponse(Cancel: true),
            ChooseTargets => DecisionResponse.Of((answer.Targets ?? []).Select(Ref)),
            // Each attacker at what it's paired with (AttackAt: an index into the defenders, a planeswalker or battle), else the
            // opponent.
            ChooseAttackers attacking when answer.AttackAt is { Count: > 0 } at => new DecisionResponse(
                Objects: (answer.Objects ?? []).Select(x => new ObjectId(x)).ToImmutableList(),
                Attacks: (answer.Objects ?? []).Select((x, i) => (Attacker: new ObjectId(x), At: i < at.Count ? at[i] : -1))
                    .Where(x => x.At >= 0 && x.At < attacking.Defenders.Count).Select(x => (x.Attacker, attacking.Defenders[x.At])).ToImmutableList()),
            ChooseAttackers => DecisionResponse.Of((answer.Objects ?? []).Select(x => new ObjectId(x))),
            ChooseBlockers => new DecisionResponse(Blocks: (answer.Blocks ?? []).Select(x => (new ObjectId(x.Blocker), new ObjectId(x.Attacker))).ToImmutableList()),
            // "Name a nonland card": any card's name may be typed, the listed ones being those seen.
            ChooseOne { AnyName: not null } when !string.IsNullOrWhiteSpace(answer.Text) => new DecisionResponse(answer.Index, Text: answer.Text.Trim()),
            ChooseOne => DecisionResponse.Choose(answer.Index),
            ChooseNumber { Cancelable: true } when answer.Cancel => new DecisionResponse(Cancel: true),
            ChooseNumber number => new DecisionResponse(Number: Math.Clamp(answer.Number, number.Min, number.Max)),
            // Amounts that don't divide the damage are taken for the suggested ones.
            DivideDamage divide => new DecisionResponse(Amounts: divide.Fits(answer.Amounts) ? [.. answer.Amounts] : divide.Suggested),
            _ => new DecisionResponse(),
        };
    }
}
