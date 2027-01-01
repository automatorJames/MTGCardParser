namespace MTGEngine.Core;

/// <summary>
/// Rule 608.2b: as a spell or ability resolves, each of its targets is checked again. A target is illegal if it's no
/// longer the object it was (it left its zone, even if it came back), no longer matches what its slot asks for ("target
/// creature an opponent controls" after a change of control, a creature that stopped being one), or can no longer be
/// targeted by it (protection, shroud, hexproof gained since). The check is the one the targets were chosen with
/// (<see cref="TargetSlots.Candidates"/>). Illegal targets aren't affected; with every target illegal the spell or
/// ability doesn't resolve.
/// </summary>
public sealed partial class Game
{
    /// <summary>Which of the item's targets are still legal, position by position.</summary>
    public IReadOnlyList<bool> TargetsLegalNow(StackItem item)
    {
        var legal = item.Targets.Select((t, i) => TargetStillThere(t, item.TargetZoneChanges is { } changes && i < changes.Count ? changes[i] : -1)).ToList();
        if (item.Targets.Count == 0 || ResolutionSlots(item) is not { Count: > 0 } slots)
            return legal;
        // How many targets each slot took: as counted when they were chosen, or one each in order.
        var counts = item.TargetCounts is { } taken && taken.Count == slots.Count ? taken.ToList() : slots.Select((_, i) => i < item.Targets.Count ? 1 : 0).ToList();
        if (counts.Sum() != item.Targets.Count)
            return legal;
        var chosenSoFar = new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance);
        var at = 0;
        for (var i = 0; i < slots.Count; i++)
        {
            var mine = item.Targets.Skip(at).Take(counts[i]).ToImmutableList();
            if (mine.Count > 0)
            {
                // "Target opponent who has more life than you do as you activate this ability" (Keeper of the Flame): that was then, and isn't asked again.
                var slot = slots[i].Selector is ObjectSelector { Filter: { With: { } compared, Qualifiers: { } provisos } asked } atActivation && provisos.Any(x => x is { Vocabulary: "TargetPlayerProviso", Quality: "AsYouActivate" })
                    ? slots[i] with { Selector = atActivation with { Filter = asked with { With = compared.Where(x => x is not (Compared or Satisfying)).ToList() } } }
                    : slots[i];
                var candidates = TargetSlots.Candidates(slot, this, item.Controller, item.Source, item.X, chosenSoFar, item.Subject, item.Amount ?? 0, item.Bindings, item.SubjectZoneChanges).ToHashSet();
                for (var j = 0; j < mine.Count; j++)
                    if (!candidates.Contains(mine[j]))
                        legal[at + j] = false;
                // "Any number of target creatures with equal toughness" (V.A.T.S.), "two target permanents that share a card type": where
                // those still legal no longer are alike, none of them is. (A graveyard's cards stay one owner's.)
                if (slots[i].Selector is ObjectSelector { Filter.With: { } sharing } && sharing.OfType<ShareAspect>().FirstOrDefault(x => x.Aspect != "Owner")?.Aspect is { } aspect)
                {
                    var left = Enumerable.Range(at, mine.Count).Where(j => legal[j] && item.Targets[j].IsObject).Select(j => State.Object(item.Targets[j].Object.Value)).ToList();
                    if (left.SelectMany((one, j) => left.Skip(j + 1).Select(other => (one, other))).Any(x => !Filters.SharesAspect(State, x.one, x.other, aspect)))
                        for (var j = 0; j < mine.Count; j++)
                            legal[at + j] = false;
                }
            }
            if (mine.Count > 0 && slots[i].Selector is ObjectSelector { Filter.With: { } held } && held.OfType<SharedController>().FirstOrDefault()?.Which is { } which)
                JudgeControllers(item, which, at, mine.Count, legal);
            chosenSoFar[slots[i].Selector] = mine;
            at += counts[i];
        }
        return legal;
    }

    /// <summary>
    /// "Another target creature with the same controller" as the targets before it (Simic Guildmage, Bioshift), "two target creatures
    /// controlled by the same player" (Incriminate) or "by different players" (Run Away Together): where that no longer holds, none of these
    /// targets is legal. One that is gone counts as it last was controlled.
    /// </summary>
    void JudgeControllers(StackItem item, string which, int at, int count, List<bool> legal)
    {
        // (A card chosen in a graveyard is its owner's.)
        PlayerId? Of(TargetRef target, int i) => !target.IsObject || State.Object(target.Object.Value) is not { } there ? null
            : there.Zone == Zone.Battlefield ? there.Controller : legal[i] ? there.Owner : State.LastKnownOf(there.Id)?.Controller;
        var mine = Enumerable.Range(at, count).Select(i => Of(item.Targets[i], i)).OfType<PlayerId>().ToList();
        var holds = which switch
        {
            "WithEarlier" => item.Targets.Take(at).Select(Of).OfType<PlayerId>().All(x => mine.All(y => x == y)),
            "SamePlayer" or "SameOpponent" => mine.Distinct().Count() < 2,
            "DifferentPlayers" => mine.Distinct().Count() == mine.Count,
            _ => true,
        };
        for (var j = at; !holds && j < at + count; j++)
            legal[j] = false;
    }

    /// <summary>Whether a target still exists as the object it was: a player still in the game, an ability still on the stack, an object that hasn't changed zones since.</summary>
    bool TargetStillThere(TargetRef target, int zoneChanges)
    {
        if (target.IsPlayer)
            return !State.Player(target.Player.Value).Lost;
        if (target.IsAbility)
            return State.Stack.Any(x => x.Id == target.Ability);
        var obj = State.Object(target.Object.Value);
        return obj is not null && obj.Zone is Zone.Battlefield or Zone.Stack or Zone.Graveyard or Zone.Exile or Zone.Hand or Zone.Library
            && (zoneChanges < 0 || obj.ZoneChangeCount == zoneChanges);
    }

    /// <summary>The target slots the item's targets were chosen for, as casting or putting it on the stack found them; null where they can't be told.</summary>
    List<TargetSlot> ResolutionSlots(StackItem item)
    {
        if (item.Spell is { } spellId && State.Object(spellId) is { } spell && spell.Card.IsPermanentCard)
            return spell.FaceDown ? null : spell.WasCastWith("Bestowed") ? [_bestowSlot] : spell.WasCastWith("Mutated") ? [_mutateSlot] : SpellSlots(spell.Card, casting: false);
        return TargetSlots.Of(item.Effects).ToList();
    }

    /// <summary>
    /// The item with its illegal targets taken out (they aren't affected), each slot keeping the legal ones it took; the
    /// item itself where all are legal.
    /// </summary>
    static StackItem WithoutIllegalTargets(StackItem item, IReadOnlyList<bool> legal, int slotCount)
    {
        if (legal.All(x => x))
            return item;
        var counts = item.TargetCounts is { } taken && taken.Count == slotCount ? taken : Enumerable.Range(0, slotCount).Select(i => i < item.Targets.Count ? 1 : 0).ToImmutableList();
        if (counts.Sum() != item.Targets.Count)
            return item;
        var kept = ImmutableList.CreateBuilder<TargetRef>();
        var keptCounts = ImmutableList.CreateBuilder<int>();
        var at = 0;
        foreach (var count in counts)
        {
            var left = 0;
            for (var j = at; j < at + count && j < item.Targets.Count; j++)
                if (legal[j])
                {
                    kept.Add(item.Targets[j]);
                    left++;
                }
            keptCounts.Add(left);
            at += count;
        }
        return item with { Targets = kept.ToImmutable(), TargetCounts = keptCounts.ToImmutable() };
    }

    /// <summary>The zone-change count of each object target as the item is put on the stack or its targets change; -1 for a player or an ability.</summary>
    public static ImmutableList<int> TargetZoneChangesIn(GameState state, IEnumerable<TargetRef> targets) =>
        targets.Select(t => t.IsObject && state.Object(t.Object.Value) is { } obj ? obj.ZoneChangeCount : -1).ToImmutableList();
}
