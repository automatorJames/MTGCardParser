using MTGEngine.Core;
using MTGRulesIR.Model;
using Zone = MTGEngine.Core.Zone;

namespace MTGDuel.Server.Views;

/// <summary>Engine decisions as prompts for the client, and the client's answers back as engine responses.</summary>
public static class Prompts
{
    public static PromptView ToPrompt(long seq, GameState state, Decision decision) => decision switch
    {
        ChooseAction choose => new PromptView(seq, choose.Player.Value, "action", PriorityText(state, choose.Player),
            Actions: choose.Options.Select((option, i) => Action(state, option, i)).ToList()),
        YesNo yes when yes.Prompt.StartsWith(Game.KeepPrompt, StringComparison.Ordinal) =>
            new PromptView(seq, yes.Player.Value, "mulligan", yes.Prompt),
        YesNo yes => new PromptView(seq, yes.Player.Value, "yesno", yes.Prompt),
        ChooseTargets targets => new PromptView(seq, targets.Player.Value, targets.Prompt == Game.BottomPrompt ? "bottom" : "targets", targets.Prompt,
            Candidates: targets.Candidates.Select(ViewProjector.Target).ToList(), Min: targets.Min, Max: targets.Max, Source: targets.Source?.Value, Cancelable: targets.Cancelable),
        ChooseAttackers attackers => new PromptView(seq, attackers.Player.Value, "attackers", attackers.Prompt,
            Attackers: attackers.Candidates.Select(x => x.Value).ToList(), Defenders: attackers.Defenders.Select(ViewProjector.Target).ToList()),
        ChooseBlockers blockers => new PromptView(seq, blockers.Player.Value, "blockers", blockers.Prompt,
            Blocks: blockers.LegalBlocks.Select(x => new BlockOption(x.Blocker.Value, x.Attacker.Value)).ToList()),
        ChooseOne one => new PromptView(seq, one.Player.Value, "choose", one.Prompt, Choices: one.Options),
        ChooseNumber number => new PromptView(seq, number.Player.Value, "number", number.Prompt, Min: number.Min, Max: number.Max),
        _ => new PromptView(seq, decision.Player.Value, "unknown", decision.Prompt),
    };

    static string PriorityText(GameState state, PlayerId player) =>
        state.Stack.Count > 0 ? "Respond, or pass to let the top of the stack resolve"
        : state.ActivePlayer == player && state.IsMainPhase ? "Play a land or cast a spell, or pass"
        : $"{state.Step}: you have priority";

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
            state.Object(unlock.Room) is { } room && Game.LockedDoor(room) is { } door ? $"Unlock {door.Name}" : "Unlock a door"),
        _ => new ActionOption(index, "other", null, action.ToString()),
    };

    static string CastText(GameState state, CastSpell cast)
    {
        var name = FaceName(state, cast);
        var from = state.Object(cast.Card)?.Zone is { } zone and not Zone.Hand ? $" from {zone.ToString().ToLowerInvariant()}" : "";
        return cast.Free ? $"Cast {name}{from} without paying its mana cost"
            : cast.Alternative >= 0 ? $"Cast {name}{from} (alternative cost {cast.Alternative + 1})"
            : $"Cast {name}{from}";
    }

    static string Name(GameState state, ObjectId id) => state.Object(id)?.Card.Name ?? id.ToString();

    /// <summary>
    /// The half a cast casts, for a card with two (a room's door, a split card's half, an adventure, a modal back face): the
    /// back face's name for <see cref="Game.BackFaceCast"/>, both for a fused cast, else the front's. Otherwise the card's name.
    /// </summary>
    static string FaceName(GameState state, CastSpell cast)
    {
        if (state.Object(cast.Card) is not { } obj)
            return cast.Card.ToString();
        var card = obj.FrontFace ?? obj.Card;
        if (card.Back is not { } back)
            return obj.Card.Name;
        var front = card.Name.Split(" // ")[0];
        return cast.Alternative switch
        {
            Game.BackFaceCast => back.Name,
            Game.FusedCast => $"{front} // {back.Name} (fused)",
            _ => obj.Transformed ? obj.Card.Name : front,
        };
    }

    /// <summary>A mana ability (the engine's own test, which it keeps private): it adds mana and doesn't use the stack.</summary>
    public static bool IsManaAbility(GameState state, ActivateAbility activate) =>
        state.Object(activate.Source) is { } obj
        && Characteristics.AbilitiesOf(state, obj).ElementAtOrDefault(activate.Index) is ActivatedAbility { Effect: AddMana or LetVariable { Effect: AddMana } };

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
            ChooseAttackers => DecisionResponse.Of((answer.Objects ?? []).Select(x => new ObjectId(x))),
            ChooseBlockers => new DecisionResponse(Blocks: (answer.Blocks ?? []).Select(x => (new ObjectId(x.Blocker), new ObjectId(x.Attacker))).ToImmutableList()),
            ChooseOne => DecisionResponse.Choose(answer.Index),
            ChooseNumber number => new DecisionResponse(Number: Math.Clamp(answer.Number, number.Min, number.Max)),
            _ => new DecisionResponse(),
        };
    }
}
