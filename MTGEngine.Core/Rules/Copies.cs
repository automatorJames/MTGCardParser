namespace MTGEngine.Core;

public sealed partial class Game
{
    /// <summary>
    /// Copies of a spell on the stack: each a token object with the spell's card and its own stack item (same
    /// effects, targets, X and bindings) under <paramref name="controller"/>, put on the stack without being cast;
    /// with new targets chosen when <paramref name="newTargets"/>. Returns the copies.
    /// </summary>
    public ImmutableList<ObjectId> CopySpell(ObjectId spell, PlayerId controller, int times, bool newTargets, Func<CardDefinition, CardDefinition> altered = null, bool counted = true)
    {
        var item = ItemOf(spell);
        var original = State.Object(spell);
        if (item is null || original is null)
            return [];
        // "This spell can't be copied."
        if (original.Card.Abilities.Any(a => CardDefinition.Unwrap(a) is SpellAbility { Effect: CantBeTargeted { Objects: Self, By: { } by } } && by.Contains("Copied")))
        {
            Emit(new Note($"{original.Card.Name} can't be copied"));
            return [];
        }

        // (Kicked and the like, which a card off the stack no longer has.)
        var castWith = original.CastWith ?? (original.Zone != Zone.Stack ? Log.OfType<CastOptionsChosen>().LastOrDefault(x => x.Spell == spell)?.Options : null);
        List<ObjectId> copies = [];
        // "If you would copy a spell one or more times, instead copy it that many times plus an additional time. You may choose
        // new targets for the additional copy." (Twinning Staff)
        var asked = times;
        if (counted && times > 0)
            times += AdditionalCopies(controller);
        for (var i = 0; i < times; i++)
        {
            var id = new ObjectId(State.NextObjectId);
            // "The copy isn't legendary and has starting loyalty x" (CasualtyCopy): the copy's own values.
            var copied = original.Card with { IsToken = true };
            Emit(new ObjectCreated(new GameObject(id, altered is null ? copied : altered(copied), controller, controller, Zone.Stack,
                // (A copy of a spell isn't cast (707.10), though it keeps what was chosen and paid for.)
                CastWith: castWith?.Remove("Cast"),
                // "A copy of a permanent spell becomes a token": it enters with the x the spell was cast with, and the type chosen for it.
                Choices: original.Choices?.Where(x => x.Key is GameObject.PaidX or "CreatureType").ToImmutableDictionary() is { Count: > 0 } chosen ? chosen : null)));
            var copy = item with { Id = State.NextStackId, Controller = controller, Source = id, Spell = id, Description = $"copy of {item.Description}" };
            if ((newTargets || i >= asked) && RetargetFor(copy, controller) is { } targets)
                copy = copy with { Targets = targets, TargetCounts = _lastTargetCounts };
            Emit(new SpellCopied(copy));
            copies.Add(id);
        }
        return copies.ToImmutableList();
    }

    /// <summary>
    /// The spell's stack item. One that has left the stack (Brain Freeze countered before its storm trigger resolved) is copied
    /// as it was last there (rule 707.10, 702.40a).
    /// </summary>
    StackItem ItemOf(ObjectId spell) => State.Stack.LastOrDefault(x => x.Spell == spell)
        ?? (State.Object(spell) is { Zone: not Zone.Stack } && Log.OfType<SpellCast>().LastOrDefault(x => x.Item.Spell == spell)?.Item is { } cast ? AsLastOnStack(cast) : null);

    /// <summary>An item that has left the stack with the targets and the x it last had there, had something changed them (707.10, 608.2h).</summary>
    StackItem AsLastOnStack(StackItem item)
    {
        foreach (var change in Log)
            item = change switch
            {
                TargetsChanged changed when changed.StackId == item.Id => item with { Targets = changed.Targets, TargetCounts = changed.Counts ?? item.TargetCounts },
                StackXChanged changed when changed.StackId == item.Id => item with { X = changed.X },
                _ => item,
            };
        return item;
    }

    /// <summary>Whether the last this object did was to leave the stack: a spell that was countered or taken off it, rather than a card moved since.</summary>
    public bool LeftTheStackLast(ObjectId id) => State.Object(id) is { Zone: not (Zone.Stack or Zone.Battlefield) } && Log.OfType<ZoneMoved>().LastOrDefault(x => x.Object == id)?.From == Zone.Stack;

    /// <summary>
    /// What happened, with each copy put on the stack having the targets its controller then chose for it and the choosing left
    /// out: a copy is put there with the targets chosen (rule 707.10c), so the original's don't become targets of it.
    /// </summary>
    static List<(GameEvent Event, GameState Before, GameState After)> CopiesAsAimed(IEnumerable<(GameEvent Event, GameState Before, GameState After)> happened)
    {
        var events = happened.ToList();
        for (var i = 0; i < events.Count; i++)
        {
            if (events[i].Event is not SpellCopied { Item: var copy })
                continue;
            for (var j = i + 1; j < events.Count && events[j].Event is not (Resolved or ResolutionBegan or PriorityGiven); j++)
                if (events[j].Event is TargetsChanged aimed && aimed.StackId == copy.Id)
                {
                    events[i] = (new SpellCopied(copy with { Targets = aimed.Targets, TargetCounts = aimed.Counts ?? copy.TargetCounts }), events[i].Before, events[j].After);
                    events.RemoveAt(j--);
                }
        }
        return events;
    }

    /// <summary>
    /// "The player puts it onto the stack as a copy of the original spell" (Ertai's Meddling): the exiled card is a spell again, controlled
    /// by who controlled it, with the targets, x and choices it had; it isn't cast, so nothing sees it cast and nothing is paid.
    /// </summary>
    internal void PutBackOntoStack(ObjectId id)
    {
        if (State.Object(id) is not { Zone: Zone.Exile, IsToken: false } card || State.LastOnStackOf(id) is not { } was
            || Log.Select(x => x switch { SpellCast cast => cast.Item, SpellCopied copied => copied.Item, _ => null }).LastOrDefault(x => x?.Spell == id) is not { } item)
            return;
        item = AsLastOnStack(item);
        MoveToZone(id, Zone.Stack, was.Controller);
        Emit(new CastOptionsChosen(id, was.CastWith?.Remove("Cast") ?? [], was.SpentToCast, was.SpentFrom));
        if (was.XPaid > 0)
            Emit(new ChoiceRecorded(id, GameObject.PaidX, was.XPaid.ToString()));
        Emit(new SpellCopied(item with { Id = State.NextStackId, Controller = was.Controller }));
    }

    /// <summary>
    /// "Copy that card. You may cast the copy", "… without paying its mana cost", "… by paying {1} rather than paying its mana
    /// cost", "cast the copies if able" (<paramref name="must"/>): a copy of a card (<see cref="CopyCard"/>) cast now, while the
    /// effect resolves, from the zone it was made in, whatever the timing (rule 707.12); one not cast (a land, no legal
    /// targets, a rule forbids it, its costs can't be paid, declined) ceases to exist.
    /// </summary>
    /// <remarks>(Garth One-Eye's: of a card named and not in the game, as the host knows it.)</remarks>
    internal ObjectId CopyOfNamed(CardDefinition card, PlayerId controller)
    {
        var id = new ObjectId(State.NextObjectId);
        Emit(new ObjectCreated(new GameObject(id, card with { IsToken = true }, controller, controller, Zone.Exile, Choices: ImmutableDictionary<string, string>.Empty.Add(CardCopyOf, id.Value.ToString()))));
        return id;
    }

    void CastCardCopy(ObjectId id, PlayerId player, PlayCard play, bool must, SpellRider rider, ObjectId? source)
    {
        if (State.Object(id) is not { } copy || !IsCardCopy(copy))
            return;
        var free = play.Free;
        var permission = free ? null : new PlayPermission(id, player, copy.ZoneChangeCount, State.Turn, false, Cost: ItsCostLess(play.ByPaying, copy) ?? InsteadOfManaCost(play.ByPaying),
            ForLife: LifeForMana(play.ByPaying), Extra: play.Extra ?? (play.ByPaying is ActionCost ? play.ByPaying : null), LandsEnterTapped: play.LandsEnterTapped, Source: source);
        var castable = !copy.Card.IsLand && TargetsAvailable(SpellSlots(copy.Card), player, id) && ModesAvailable(copy.Card, player, id) && !Forbidden(player, copy)
            && (free ? CanAffordFreeCast(copy, player) : CanAffordToCast(copy, player, permission));
        var asked = free ? $"Cast the copy of {copy.Card.Name} without paying its mana cost?" : $"Cast the copy of {copy.Card.Name}?";
        if (castable && (must || Decide(new YesNo(player, asked)).Yes))
        {
            if (permission is not null)
                Emit(new PermissionGranted(permission));
            var maxX = free || XCostOf(copy.Card).X == 0 ? 0 : PayableX(copy, player, MaxXReduced(copy, player, permission?.Cost ?? copy.Card.ManaCost));
            Cast(id, player, maxX, free: free);
            if (State.Object(id) is { Zone: Zone.Stack })
            {
                RideSpell(id, player, rider, source);
                return;
            }
        }
        if (State.Object(id) is { } left && left.Zone != Zone.Stack)
            Emit(new ObjectCeased(id));
    }

    /// <summary>
    /// "Copy that spell for each other creature you control that the spell could target. Each copy targets a different one
    /// of those creatures": a spell with one target slot, copied once for each legal target for it that <paramref name="among"/>
    /// takes in, other than what it targets now, each copy aimed at one of them.
    /// </summary>
    public ImmutableList<TargetRef> CopyForEachTarget(ObjectId spell, PlayerId controller, Func<TargetRef, bool> among, bool chooseOne = false, PayMana perCopy = null) =>
        CopyForEachTarget(ItemOf(spell), controller, among, chooseOne, perCopy);

    /// <summary>How many more times <paramref name="player"/> copies a spell they would copy (Twinning Staff).</summary>
    int AdditionalCopies(PlayerId player) => Standing<MTGRulesIR.Model.CopySpell>().Count(x => x.Holder.Controller == player);

    /// <summary>The same of an ability on the stack, too ("copy that ability for each other creature you control that ability could target").</summary>
    public ImmutableList<TargetRef> CopyForEachTarget(StackItem item, PlayerId controller, Func<TargetRef, bool> among, bool chooseOne = false, PayMana perCopy = null)
    {
        if (item is null || SlotsOf(item) is not { Count: > 0 } slots)
            return [];
        // (A spell aimed at one thing with each of several targets: what each of them could be, and every target of a copy is that one.)
        var aimed = slots.Count == 1 ? slots : SlotOfEach(item);
        if (aimed.Count == 0)
            return [];
        var (size, sizes) = slots.Count == 1 ? (1, [1]) : (aimed.Count, item.TargetCounts);
        var others = TargetSlots.Candidates(aimed[0], this, controller, item.Source).Where(x => !item.Targets.Contains(x) && among(x)
            && aimed.Skip(1).All(slot => TargetSlots.Candidates(slot, this, controller, item.Source).Contains(x))).ToList();
        // "Choose one of those creatures. Copy that spell. The copy targets the chosen creature": one copy, for the one chosen.
        if (chooseOne && others.Count > 1)
        {
            var offered = others.ToImmutableList();
            others = [Decide(new ChooseTargets(controller, "Choose the copy's target", offered, 1, 1)).FirstOffered(offered, offered[0])];
        }
        // "Choose any number of other creatures that spell could target and pay {2} for each of those creatures": as many as they can pay for.
        if (perCopy is not null)
        {
            var each = ManaCost.Parse(string.Concat(perCopy.Symbols));
            ManaCost For(int n) => Enumerable.Repeat(each, n).Aggregate(ManaCost.Free, (sum, x) => sum.Plus(x));
            var most = 0;
            while (most < others.Count && ManaPayment.CanPay(State, controller, For(most + 1)))
                most++;
            var offered = others.ToImmutableList();
            others = most == 0 ? [] : Decide(new ChooseTargets(controller, $"Pay {string.Concat(perCopy.Symbols)} for each creature to copy {item.Description} for", offered, 0, most))
                .Targets?.Where(offered.Contains).Distinct().Take(most).ToList() ?? [];
            if (others.Count > 0 && !Pay(controller, For(others.Count)))
                others = [];
        }
        List<TargetRef> copies = [];
        foreach (var target in others)
            if (item.Kind == StackKind.Spell)
                foreach (var copy in CopySpell(item.Spell.Value, controller, 1, false, counted: false))
                {
                    if (State.Stack.LastOrDefault(x => x.Spell == copy) is { } copied)
                        Emit(new TargetsChanged(copied.Id, [.. Enumerable.Repeat(target, size)], sizes));
                    copies.Add(TargetRef.Of(copy));
                }
            else
                foreach (var copy in CopyAbility(item.Id, controller, 1, false))
                {
                    Emit(new TargetsChanged(copy, [.. Enumerable.Repeat(target, size)], sizes));
                    copies.Add(TargetRef.OfAbility(copy));
                }
        // (An additional time, once for the lot of them.)
        if (copies.Count > 0 && item.Kind == StackKind.Spell && AdditionalCopies(controller) is > 0 and var additional)
            copies.AddRange(CopySpell(item.Spell.Value, controller, additional, true, counted: false).Select(TargetRef.Of));
        return copies.ToImmutableList();
    }

    /// <summary>
    /// New targets for a stack item's target slots, chosen by <paramref name="chooser"/>; null when a required slot has none.
    /// What is legal is judged as the item's controller would choose it ("you may choose new targets for target spell" cast by
    /// an opponent: their "you", their opponents' hexproof), and the item can't become a target of its own (rule 115.5).
    /// </summary>
    ImmutableList<TargetRef> RetargetFor(StackItem item, PlayerId chooser)
    {
        var slots = SlotsOf(item);
        return slots.Count == 0 ? null : ChooseTargetsFor(slots, chooser, item.Source, item.X, item.Subject, item.Amount ?? 0, judgedBy: item.Controller, allowed: target => !Itself(item, target));
    }

    /// <summary>A stack item's target slots: its effects' target selectors, or for an aura spell (or a copy of one) what it enchants.</summary>
    List<TargetSlot> SlotsOf(StackItem item) =>
        TargetSlots.Of(item.Effects).ToList() is { Count: > 0 } slots ? slots
        : item.Spell is { } spell && State.Object(spell) is { Card.IsAura: true } aura ? SpellSlots(aura.Card, casting: false) : [];

    /// <summary>Whether <paramref name="target"/> is the stack item itself: the spell (or copy) it is, or the ability.</summary>
    static bool Itself(StackItem item, TargetRef target) =>
        item.Spell is { } spell ? target.IsObject && target.Object == spell : target.IsAbility && target.Ability == item.Id;

    /// <summary>
    /// "Change the target of target spell", "you may choose new targets for the copy": the item's targets chosen again (or set to
    /// <paramref name="to"/> where that's legal). With <paramref name="another"/>, its one target is changed to another
    /// (<see cref="ChangeTheTarget"/>), from among <paramref name="among"/> where that is given.
    /// </summary>
    public void ChangeTargets(ObjectId spell, PlayerId chooser, ObjectId? source, Selector to, bool another = false, Func<TargetRef, bool> among = null)
    {
        // The spell where it is one (a spell's own ability resolving above it is "it" no more than the spell is), else its ability.
        if ((State.Stack.LastOrDefault(x => x.Spell == spell) ?? State.Stack.LastOrDefault(x => x.Source == spell && x.Spell is null)) is { } item)
            Retarget(item, chooser, source, to, another, among);
    }

    /// <summary>"Change the target of target activated ability": the stack item's targets chosen again.</summary>
    public void ChangeTargetsOf(int stackId, PlayerId chooser, ObjectId? source, Selector to, bool another = false, Func<TargetRef, bool> among = null)
    {
        if (State.Stack.FirstOrDefault(x => x.Id == stackId) is { } item)
            Retarget(item, chooser, source, to, another, among);
    }

    /// <summary>
    /// "Change the target of target spell with a single target", "… to enchanted creature if able", "the new target must be a
    /// player" (rule 115.7a): the one target changed to another that is legal for it, as its controller would choose, and one of
    /// <paramref name="among"/> where the effect says what it must be. With no such other target it stays as it is, even if
    /// it has become illegal; a spell or ability with more than one target has no "the target" to change.
    /// </summary>
    /// <summary>
    /// "Reselect its target at random. (Select from among all legal targets.)": a spell or ability with one target has it chosen again at
    /// random among every legal target for it, the one it has included.
    /// </summary>
    public void ReselectTargetAtRandom(int stackId, PlayerId? sparing = null)
    {
        if (State.Stack.FirstOrDefault(x => x.Id == stackId) is not { Targets.Count: > 0 } item)
            return;
        // "A spell that targets only a single permanent or player" (Chef's Kiss) with several targets: each is chosen again.
        if (item.Targets.Count > 1)
        {
            if (SlotOfEach(item) is not { Count: > 0 } aims)
                return;
            TakesAChance(item.Controller, "targets");
            Emit(new TargetsChanged(item.Id, [.. item.Targets.Select((x, i) => TargetSlots.Candidates(aims[i], this, item.Controller, item.Source, item.X, about: item.Subject, amount: item.Amount ?? 0)
                .Where(y => !Itself(item, y)).Append(x).Where(y => sparing is not { } spares || y.Player != spares && !(y.Object is { } held && State.Object(held) is { Zone: Zone.Battlefield } there && there.Controller == spares))
                .Distinct().ToList() is { Count: > 0 } any ? any[Rng.Next(any.Count)] : x)], item.TargetCounts));
            return;
        }
        var current = item.Targets[0];
        var slots = SlotsOf(item);
        var at = item.TargetCounts is { } counts && counts.Count == slots.Count ? counts.FindIndex(n => n > 0) : 0;
        if (at < 0 || at >= slots.Count)
            return;
        var slot = slots[at] with { Count = 1, UpTo = false };
        var legal = TargetSlots.Candidates(slot, this, item.Controller, item.Source, item.X, about: item.Subject, amount: item.Amount ?? 0)
            .Where(x => !Itself(item, x)).Append(current)
            .Where(x => sparing is not { } spared || x.Player != spared && !(x.Object is { } theirs && State.Object(theirs) is { Zone: Zone.Battlefield } held && held.Controller == spared)).Distinct().ToList();
        if (legal.Count == 0)
            return;
        var picked = legal[Rng.Next(legal.Count)];
        TakesAChance(item.Controller, "targets");
        if (!picked.Equals(current))
            Emit(new TargetsChanged(item.Id, [picked], item.TargetCounts));
    }

    /// <summary>
    /// "Each player reveals the top card of their library. The player who reveals the card with the greatest mana value may change the
    /// target or targets. If two or more cards are tied for greatest, the target or targets remain unchanged."
    /// </summary>
    public void RevealContestChangesTargets(int stackId)
    {
        if (State.Stack.FirstOrDefault(x => x.Id == stackId) is not { Targets.Count: > 0 } item)
            return;
        var tops = State.PlayersInGame.Select(p => (Player: p, Top: State.Player(p).Library.FirstOrDefault())).Where(x => State.Object(x.Top) is not null).ToList();
        if (tops.Count == 0)
            return;
        Emit(new Revealed(tops.Select(x => x.Top).ToImmutableList()));
        var values = tops.Select(x => (x.Player, Value: State.Object(x.Top).ManaValue)).ToList();
        var greatest = values.Max(x => x.Value);
        if (values.Count(x => x.Value == greatest) > 1)
            return;
        Retarget(item, values.Single(x => x.Value == greatest).Player, null, null, false, null);
    }

    void ChangeTheTarget(StackItem item, PlayerId chooser, Func<TargetRef, bool> among)
    {
        if (item.Targets is not [var current])
            return;
        var slots = SlotsOf(item);
        var at = item.TargetCounts is { } counts && counts.Count == slots.Count ? counts.FindIndex(n => n > 0) : 0;
        if (at < 0 || at >= slots.Count)
            return;
        var slot = slots[at] with { Count = 1, UpTo = false };
        var others = TargetSlots.Candidates(slot, this, item.Controller, item.Source, item.X, about: item.Subject, amount: item.Amount ?? 0)
            .Where(x => !x.Equals(current) && !Itself(item, x) && (among is null || among(x))).Distinct().ToImmutableList();
        if (others.Count == 0)
        {
            Emit(new Note($"the target of {item} can't be changed"));
            return;
        }
        // An answer naming something not offered (the target it has, an illegal one) gets the first offered instead.
        var picked = Decide(new ChooseTargets(chooser, "Choose the new target", others, 1, 1, item.Source, slot.Selector)).Targets?.Where(others.Contains).Take(1).ToList() is [var one] ? one : others[0];
        Emit(new TargetsChanged(item.Id, [picked], item.TargetCounts));
    }

    void Retarget(StackItem item, PlayerId chooser, ObjectId? source, Selector to, bool another, Func<TargetRef, bool> among)
    {
        if (item.Targets.Count == 0)
            return;
        if (another && to is not Self)
        {
            ChangeTheTarget(item, chooser, among);
            return;
        }
        ImmutableList<TargetRef> targets;
        ImmutableList<int> counts = null;
        if (to is Self && source is { } only && another && item.Targets.Count > 1)
        {
            // "Change the target of target spell that targets only a single creature to this creature" (Muck Drubb): every target of it.
            targets = AllChangedTo(item, TargetRef.Of(only));
            counts = item.TargetCounts;
        }
        else if (to is Self && source is { } self)
        {
            var slots = SlotsOf(item);
            var legal = slots.Count > 0 && TargetSlots.Candidates(slots[0], this, item.Controller, item.Source).Contains(TargetRef.Of(self));
            if (!legal)
                return;
            targets = item.Targets.SetItem(0, TargetRef.Of(self));
        }
        else if (RetargetFor(item, chooser) is { } chosen)
        {
            targets = chosen;
            counts = _lastTargetCounts;
        }
        else
            return;
        Emit(new TargetsChanged(item.Id, targets, counts));
    }
}
