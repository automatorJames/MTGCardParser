using MTGEngine.Core;

namespace MTGDuel.Server.Views;

/// <summary>
/// The game log as a player reads it: events worded as MTGO's log does ("Alice casts Lightning Bolt targeting Bob"),
/// naming only cards the reader can see. Bookkeeping events (priority, mana, effects expiring) are left out.
/// </summary>
public static class LogFormatter
{
    /// <param name="step">The step the event happened in (the state given may be past it, when a batch of events is formatted at once).</param>
    /// <param name="log">The game's log, when the state given may be past the event: a life total is then the one the event left.</param>
    /// <summary>
    /// The turn a line happened in: the last turn begun at or before it. (The state is the one after the whole batch: a
    /// cleanup discard formatted with the next turn's start read "t15" on turn 14.)
    /// </summary>
    static int TurnOf(int index, GameEvent e, GameState state, IReadOnlyList<GameEvent> log)
    {
        if (e is TurnBegan began)
            return began.Turn;
        if (log is not null && index < log.Count && ReferenceEquals(log[index], e))
        {
            for (var i = index - 1; i >= 0; i--)
                if (log[i] is TurnBegan last)
                    return last.Turn;
            return 0;
        }
        return state.Turn;
    }

    public static LogLine Format(int index, GameEvent e, GameState state, PlayerId viewer, bool revealAll, GameEvent previous = null, Step? step = null, IReadOnlyList<GameEvent> log = null)
    {
        // Three pings formatted at once read 12, 10, 8, not 8 each: the total now, less what changed after this event.
        int LifeAfter(PlayerId p)
        {
            var life = state.Player(p).Life;
            if (log is not null)
                for (var later = index + 1; later < log.Count; later++)
                    if (log[later] is LifeChanged { } changed && changed.Player == p)
                        life -= changed.Delta;
            return life;
        }
        string P(PlayerId p) => p == viewer ? "You" : state.Player(p).Name;
        var cards = new List<string>();
        string Obj(ObjectId id, bool shown = true)
        {
            var current = state.Object(id);
            var obj = current ?? state.LastKnownOf(id);
            if (obj is null)
                return "a card";
            // Still face down (a manifest, a morph): what it is stays hidden from those who may not look, whatever the
            // line is about. Once it has left the battlefield it was revealed (rule 708.9), so its name may be given.
            if (!revealAll && current is { FaceDown: true } && !ViewProjector.Visible(state, current, viewer))
                return current.Zone == Zone.Battlefield ? "a face-down creature" : "a face-down card";
            // Face down then and gone since (Birchlore Rangers dealt combat damage, then died face down): what it was then.
            if (!revealAll && WasFaceDown(id))
                return "a face-down creature";
            if (!(shown || revealAll || ViewProjector.Visible(state, obj, viewer)))
                return "a card";
            if (!cards.Contains(obj.Card.Name))
                cards.Add(obj.Card.Name);
            return obj.Card.Name;
        }
        string Owner(ObjectId id) => (state.Object(id) ?? state.LastKnownOf(id)) is { } owned ? (owned.Owner == viewer ? "your" : state.Player(owned.Owner).Name + "'s") : "its owner's";
        string Target(TargetRef t) => t.Player is { } p ? P(p) : t.Object is { } o ? Obj(o) : "an ability";
        string Targets(StackItem item) => item.Targets.Count == 0 ? "" : " targeting " + string.Join(", ", item.Targets.Select(Target));
        string Item(StackItem item) => item.Spell is { } spell ? Obj(spell) : item.Source is { } source ? Obj(source) : item.Description ?? "an ability";
        // "When you unlock this door, manifest dread" (Ticket Booth // Tunnel of Hate): a room's trigger just after one of its
        // doors was unlocked is that door's, named by it, not by the room's other, already unlocked door.
        string UnlockedDoor(StackItem item)
        {
            if (item.Source is not { } room || log is null)
                return null;
            for (var k = index - 1; k >= 0 && k >= index - 12; k--)
            {
                if (log[k] is PriorityGiven)
                    return null;
                if (log[k] is DoorUnlocked unlocked && unlocked.Room == room && (state.Object(room) ?? state.LastKnownOf(room)) is { } door)
                    return unlocked.Back ? (door.FrontFace ?? door.Card).Back?.Name : (door.FrontFace ?? door.Card).Name.Split(" // ")[0];
            }
            return null;
        }
        IReadOnlyList<string> Naming(IReadOnlyList<string> names)
        {
            cards.AddRange(names.Except(cards));
            return names;
        }
        // What a player begins with was told in one line (BeganAhead, HouseRuled), and isn't again as it is put there.
        bool ToldAlready(ObjectId id) => log is not null && TurnOf(index, e, state, log) == 0
            && log.Take(index).Any(x => (x is BeganAhead began ? began.Objects : x is HouseRuled ruled ? ruled.Objects : null)?.Contains(id) == true);
        bool Public(Zone zone) => zone is Zone.Battlefield or Zone.Graveyard or Zone.Stack or Zone.Exile or Zone.Command;
        // Whether this event happened as a spell or ability resolved: what it tapped or untapped is told (Hidden Strings), not
        // the untap step's, an attack's or a cost's.
        bool Resolving()
        {
            if (log is null)
                return false;
            for (var k = Math.Min(index, log.Count) - 1; k >= 0 && k >= index - 40; k--)
                switch (log[k])
                {
                    case ResolutionBegan:
                        return true;
                    case Resolved or PriorityGiven or StepBegan:
                        return false;
                }
            return false;
        }
        // A source tapped to pay for something as it resolved ("unless its controller pays {3}"): that's mana, not the effect.
        bool PaidWithMana(ObjectId id) => log is not null && log.Skip(index + 1).Take(4).Any(x => x is TappedForMana m && m.Object == id);
        // A stack item by the card it came from, as the event that put it on the stack says ("Lightning Bolt", "Omen of the
        // Sea's trigger"): not "Stack item 7", which names nothing a player saw.
        string StackItemName(int id)
        {
            for (var i = Math.Min(index, (log?.Count ?? 0)) - 1; i >= 0; i--)
            {
                var item = log[i] switch { SpellCast c => c.Item, Triggered t => t.Item, AbilityActivated a => a.Item, _ => null };
                if (item?.Id != id)
                    continue;
                var card = item.Source is { } source ? (state.Object(source) ?? state.LastKnownOf(source))?.Card.Name : null;
                return card is null ? "A spell or ability" : item.Kind == StackKind.Spell ? card : $"{card}'s {(item.Kind == StackKind.Triggered ? "trigger" : "ability")}";
            }
            return "A spell or ability";
        }
        // The engine's own description of a trigger or ability, unless it only repeats the card's name ("X trigger").
        // "Grim Lavamancer: This creature deals 2 damage to any target": the name's already given, so just what it does.
        string Said(StackItem item)
        {
            if (item.Description is not { } d || d.EndsWith(" trigger", StringComparison.Ordinal) || d.EndsWith(" ability", StringComparison.Ordinal))
                return "";
            if (item.Source is { } source && (state.Object(source) ?? state.LastKnownOf(source))?.Card.Name is { } name && d.StartsWith(name + ": ", StringComparison.Ordinal))
                d = d[(name.Length + 2)..];
            return $": {d}";
        }
        // Whether the object was a face-down permanent, not its controller's, when this event happened: it next left the
        // battlefield, after this, without being turned face up.
        bool WasFaceDown(ObjectId id)
        {
            if (log is null || index < 0 || state.Object(id) is { Zone: Zone.Battlefield } || state.LastKnownOf(id) is not { FaceDown: true } known || known.Controller == viewer)
                return false;
            for (var i = index + 1; i < log.Count; i++)
                switch (log[i])
                {
                    case TurnedFace { FaceDown: false } turned when turned.Object == id:
                        return false;
                    case ZoneMoved { From: Zone.Battlefield } left when left.Object == id:
                        return true;
                }
            return false;
        }
        string Several(IEnumerable<ObjectId> ids) => ids.Select(x => Obj(x)).ToList() is { Count: > 1 } names ? $"{string.Join(", ", names.SkipLast(1))} and {names[^1]}" : Obj(ids.First());

        // Each blocker with what it blocks; those that block the same several, as they do a band, are said together.
        string Blocked(IEnumerable<(ObjectId Blocker, ObjectId Attacker)> blocks) =>
            string.Join("; ", blocks.GroupBy(x => x.Blocker).GroupBy(x => x.Count() > 1 ? string.Join(",", x.Select(b => b.Attacker.Value).Order()) : $"alone {x.Key.Value}")
                .Select(same => $"{Several(same.Select(x => x.Key))} {(same.Count() > 1 ? "block" : "blocks")} {Several(same.First().Select(x => x.Attacker))}"));

        List<int> Ids(params ObjectId?[] ids) => ids.Where(x => x is not null).Select(x => x.Value.Value).ToList();

        (string Kind, string Text, List<int> Objects) line = e switch
        {
            // (The first player of the engine's is the one who goes first.)
            GameStarted => ("turn", state.Players[0].Id == viewer ? "You play first" : $"{state.Players[0].Name} plays first", null),
            TurnBegan t => ("turn", $"Turn {t.Turn}: {state.Player(t.Player).Name}", null),
            DesignationGained { Designation: "CitysBlessing" } blessing => ("designation", $"{P(blessing.Player)} got the city's blessing", null),
            BecameMonarch crowned => ("designation", $"{P(crowned.Player)} became the monarch", null),
            TookInitiative took => ("designation", $"{P(took.Player)} took the initiative", null),
            VotesCast { Votes.Count: > 0 } votes => ("choice", "Votes: " + string.Join(", ", votes.Votes.Select(v => $"{P(v.Voter)} for {(v.Object is { } voted ? Obj(voted) : v.Choice)}")), votes.Votes.Where(v => v.Object is not null).Select(v => v.Object.Value.Value).Distinct().ToList()),
            PlayerCountersChanged { Delta: not 0 } counted => ("counter", $"{P(counted.Player)} {(counted.Delta > 0 ? "got" : "lost")} {Math.Abs(counted.Delta)} {counted.Kind.ToLowerInvariant()} counter{(Math.Abs(counted.Delta) == 1 ? "" : "s")}", null),
            LandPlayed l => ("play", $"{P(l.Player)} played {Obj(l.Land)}", Ids(l.Land)),
            CompanionRevealed c => ("setup", $"{P(c.Player)} revealed {(c.Player == viewer ? "your" : "their")} companion: {Obj(c.Card)}", Ids(c.Card)),
            CompanionTaken c => ("zone", $"{P(c.Player)} paid {Game.CompanionFee} and put {(c.Player == viewer ? "your" : "their")} companion, {Obj(c.Card)}, into {(c.Player == viewer ? "your" : "their")} hand", Ids(c.Card)),
            BeganAhead b => ("setup", $"{P(b.Player)} {(b.Player == viewer ? "begin" : "begins")} with {HeadStartWording.Of(Naming(b.InPlay), b.Cards)}", b.Objects.Select(x => x.Value).ToList()),
            HouseRuled { Wearer: { } wearer } h => ("setup", $"{P(wearer)} {(wearer == viewer ? "wear" : "wears")} {Naming([h.Name])[0]}{(h.Text is { Length: > 0 } does ? $" ({does})" : "")}", h.Objects.Select(x => x.Value).ToList()),
            HouseRuled h => ("setup", $"The rule of the house: {Naming([h.Name])[0]}{(h.Text is { Length: > 0 } text ? $" ({text})" : "")}", h.Objects.Select(x => x.Value).ToList()),
            ObjectCreated { Object: { Zone: Zone.Command } set } when ToldAlready(set.Id) => (null, null, null),
            ZoneMoved { To: Zone.Battlefield } set when ToldAlready(set.Object) => (null, null, null),
            // "You get an emblem with …" (Jace, Unraveler of Secrets): its getting was never logged.
            ObjectCreated { Object: { Zone: Zone.Command } emblem } => ("zone", $"{P(emblem.Controller)} got {(emblem.Card.Name == "Emblem" ? "an emblem" : ("AEIOUaeiou".Contains(emblem.Card.Name[0]) ? "an " : "a ") + emblem.Card.Name)}{(emblem.Chosen(Interpreter.EmblemTextKey) is { } said ? $": \"{said}\"" : "")}", Ids(emblem.Id)),
            SpellCast c => ("cast", $"{P(c.Item.Controller)} cast {Item(c.Item)}{Targets(c.Item)}", Ids(c.Item.Spell ?? c.Item.Source)),
            AbilityActivated a => ("activate", $"{P(a.Item.Controller)} activated {Item(a.Item)}{Said(a.Item)}{Targets(a.Item)}", Ids(a.Item.Source)),
            Triggered t => ("trigger", $"{UnlockedDoor(t.Item) ?? Item(t.Item)} triggered{Said(t.Item)}{Targets(t.Item)}", Ids(t.Item.Source)),
            Countered { Item: { Spell: { } spell } } => ("counter", $"{Obj(spell)} was countered", Ids(spell)),
            Countered { Item: { Source: { } source } } => ("counter", $"{Obj(source)}'s ability was countered", Ids(source)),
            Countered => ("counter", "An ability was countered", null),
            // A room's door unlocked (Ticket Booth // Tunnel of Hate): which door, by its name.
            DoorUnlocked d => ("door", $"{P(d.Player)} unlocked " + ((state.Object(d.Room) ?? state.LastKnownOf(d.Room)) is { } room
                ? (d.Back ? (room.FrontFace ?? room.Card).Back?.Name : (room.FrontFace ?? room.Card).Name.Split(" // ")[0]) ?? Obj(d.Room) : Obj(d.Room)), Ids(d.Room)),
            // "Target artifact phases out" (Vision Charm): the permanent is treated as though it doesn't exist until it phases in.
            PhaseChanged p => ("phase", $"{Obj(p.Object)} phased {(p.Out ? "out" : "in")}", Ids(p.Object)),
            // (The card kept or put back is the payer's own, in hand: named to them alone.)
            UnlessPaidDecided { Kept: { } kept } u => ("pay", $"{P(u.Player)} {(u.Paid ? "paid" : "didn't pay")} {u.Cost ?? "the cost"} to keep "
                + (u.Player == viewer || revealAll ? (state.Object(kept) ?? state.LastKnownOf(kept))?.Card.Name ?? "a card" : "a card"), u.Player == viewer || revealAll ? Ids(kept) : null),
            UnlessPaidDecided { Source: { } from } u => ("pay", $"{P(u.Player)} {(u.Paid ? "paid" : "didn't pay")} {u.Cost ?? "the cost"} for {Obj(from)}", Ids(from)),
            UnlessPaidDecided u => ("pay", $"{P(u.Player)} {(u.Paid ? "paid" : "didn't pay")} {u.Cost ?? "the cost"}", null),
            Fizzled { Removed: true } => (null, null, null),
            Fizzled f => ("counter", $"{StackItemName(f.StackId)} fizzled (its targets are gone or no longer legal)", null),
            AttackersDeclared a => ("combat", $"{P(a.Player)} attacked with {string.Join(", ", a.Attackers.Select(x => a.Targets is { } targets && targets.TryGetValue(x, out var t) && (t.IsObject || state.Battlefield.Any(p => Characteristics.Of(state, p).Types.Any(ty => ty is "Planeswalker" or "Battle"))) ? $"{Obj(x)} (attacking {Target(t)})" : Obj(x)))}", a.Attackers.Select(x => x.Value).ToList()),
            BandFormed b => ("combat", $"{Several(b.Members)} attack as one band: whatever blocks one of them blocks them all", b.Members.Select(x => x.Value).ToList()),
            BlockersDeclared b when b.Blocks.Count > 0 => ("combat", $"{P(b.Player)} blocked: {Blocked(b.Blocks)}", b.Blocks.SelectMany(x => new[] { x.Blocker.Value, x.Attacker.Value }).ToList()),
            DamageDealt d when d.Amount > 0 => ("damage", $"{(d.Source is { } s ? Obj(s) : "Something")} dealt {d.Amount} damage to {Target(d.Target)}", Ids(d.Source, d.Target.Object)),
            LifeChanged l when l.Delta > 0 => ("life", $"{P(l.Player)} gained {l.Delta} life ({LifeAfter(l.Player)})", null),
            LifeChanged l when l.Delta < 0 => ("life", $"{P(l.Player)} lost {-l.Delta} life ({LifeAfter(l.Player)})", null),
            SpeedChanged s => ("speed", $"{P(s.Player)}'s speed became {s.Speed}{(s.Speed >= 4 ? " (Max speed)" : "")}", null),
            PoisonChanged p => ("life", $"{P(p.Player)} got {p.Delta} poison counter{(p.Delta == 1 ? "" : "s")}", null),
            // Energy gained and paid ({e} from Thriving Grubs, "pay {e}" for Spontaneous Artist's haste).
            EnergyChanged energy when energy.Delta > 0 => ("life", $"{P(energy.Player)} got {energy.Delta} energy", null),
            EnergyChanged energy when energy.Delta < 0 => ("life", $"{P(energy.Player)} paid {-energy.Delta} energy", null),
            Drew d => ("draw", d.Card is { } card && (d.Player == viewer || revealAll) ? $"{P(d.Player)} drew {Obj(card)}" : $"{P(d.Player)} drew a card", null),
            Discarded d => ("zone", $"{P(d.Player)} discarded {Obj(d.Card)}", Ids(d.Card)),
            Destroyed d => ("zone", $"{Obj(d.Object)} was destroyed", Ids(d.Object)),
            Sacrificed s => ("zone", $"{P(s.Player)} sacrificed {Obj(s.Object)}", Ids(s.Object)),
            Exiled x => ("zone", $"{Obj(x.Object)} was exiled", Ids(x.Object)),
            Milled m => ("zone", $"{P(m.Player)} milled {Obj(m.Card)}", Ids(m.Card)),
            ZoneMoved z when z.To == Zone.Battlefield && z.From != Zone.Stack => ("zone", $"{Obj(z.Object)} entered the battlefield", Ids(z.Object)),
            // Said already: "was destroyed", "sacrificed".
            ZoneMoved z when z.To == Zone.Graveyard && (previous is Destroyed { Object: var d } && d == z.Object || previous is Sacrificed { Object: var s } && s == z.Object) => (null, null, null),
            ZoneMoved z when z.From == Zone.Battlefield && z.To == Zone.Graveyard => ("zone", $"{Obj(z.Object)} was put into a graveyard", Ids(z.Object)),
            ZoneMoved z when z.From == Zone.Battlefield && z.To is Zone.Hand or Zone.Library => ("zone", $"{Obj(z.Object)} was returned to its owner's {z.To.ToString().ToLowerInvariant()}", Ids(z.Object)),
            // A permanent spell resolving: the cast line alone left players unsure it had arrived (Resplendent Griffin).
            ZoneMoved z when z.From == Zone.Stack && z.To == Zone.Battlefield => ("zone", $"{Obj(z.Object)} resolved and entered the battlefield", Ids(z.Object)),
            ZoneMoved z when Public(z.From) && z.To == Zone.Battlefield => (null, null, null),
            // From a graveyard (Ill-Gotten Gains, Regrowth): public until then, so named.
            // A card exiled "until this leaves the battlefield" coming back (Deep-Cavern Bat died and the card it took returned unlogged).
            ZoneMoved z when z.From == Zone.Exile && z.To == Zone.Hand => ("zone", $"{Obj(z.Object)} was returned to {Owner(z.Object)} hand from exile", Ids(z.Object)),
            ZoneMoved z when z.From == Zone.Graveyard && z.To == Zone.Hand => ("zone", $"{Obj(z.Object)} was returned to {Owner(z.Object)} hand from {Owner(z.Object)} graveyard", Ids(z.Object)),
            // From a hand into a graveyard other than by discarding (Gifts Ungiven's pile): public from then on, so named.
            ZoneMoved z when z.From == Zone.Hand && z.To == Zone.Graveyard
                && log is not null && !log.Take(Math.Min(index, log.Count)).Reverse().Take(20).OfType<Discarded>().Any(d => d.Card == z.Object)
                => ("zone", $"{Obj(z.Object)} was put into {Owner(z.Object)} graveyard from {Owner(z.Object)} hand", Ids(z.Object)),
            // From a library into a graveyard other than by milling ("put all cards revealed this way into your graveyard": Mind
            // Funeral's cards were only logged as revealed).
            ZoneMoved z when z.From == Zone.Library && z.To == Zone.Graveyard
                && log is not null && !log.Take(Math.Min(index, log.Count)).Reverse().Take(20).OfType<Milled>().Any(m => m.Card == z.Object)
                => ("zone", $"{Obj(z.Object)} was put into {Owner(z.Object)} graveyard from {Owner(z.Object)} library", Ids(z.Object)),
            // From a graveyard into a library (Jötun Grunt's cumulative upkeep, Gaea's Blessing): public until then, so named.
            ZoneMoved z when z.From == Zone.Graveyard && z.To == Zone.Library
                => ("zone", $"{Obj(z.Object)} was put into {Owner(z.Object)} library from {Owner(z.Object)} graveyard", Ids(z.Object)),
            // A revealed card taken from a library into a hand (Goblin Ringleader, Goblin Matron): public, so named. (A card
            // drawn or found unrevealed isn't said here.)
            ZoneMoved z when z.From == Zone.Library && z.To == Zone.Hand && log is not null
                && log.Take(Math.Min(index, log.Count)).Reverse().Take(40).OfType<Revealed>().Any(r => r.To is null && r.Objects.Contains(z.Object))
                => ("zone", $"{Obj(z.Object)} was put into {Owner(z.Object)} hand from {Owner(z.Object)} library", Ids(z.Object)),
            // Exile is a zone move like any other (the engine has no separate event for it): from the battlefield it's
            // said plainly, from elsewhere with where it was ("exiled from Bot's graveyard", the top of a library).
            ZoneMoved z when z.To == Zone.Exile => ("zone", $"{Obj(z.Object)} was exiled" + z.From switch
            {
                Zone.Battlefield => "",
                Zone.Stack => " from the stack",
                Zone.Library => $" from {Owner(z.Object)} library",
                _ => $" from {Owner(z.Object)} {z.From.ToString().ToLowerInvariant()}",
            }, Ids(z.Object)),
            CountersChanged c => ("counters", $"{Obj(c.Object)} {(c.Delta > 0 ? "got" : "lost")} {Math.Abs(c.Delta)} {c.Kind} counter{(Math.Abs(c.Delta) == 1 ? "" : "s")}", Ids(c.Object)),
            ControlChanged c => ("control", $"{P(c.Controller)} gained control of {Obj(c.Object)}", Ids(c.Object)),
            // The cards a search offered, seen as its player chooses among them, aren't a line of their own: "You looked at:
            // Plains" read as what Fabled Passage found, though the Forest chosen (already known, so not in the list) entered.
            Revealed r when previous is LibrarySearched searched && r.To == searched.Player => ("reveal", null, null),
            // What a standing "you may look at … any time" shows its player is on their screen, and no line of its own at each new top card.
            Revealed { To: not null, By: not null } => ("reveal", null, null),
            // Shown to one player is a look (manifest dread, scry, a search): the others learn only how many.
            Revealed r => ("reveal", r.To is { } to && to != viewer && !revealAll ? $"{P(to)} looked at {r.Objects.Count} card{(r.Objects.Count == 1 ? "" : "s")}"
                : r.To is { } looker ? $"{P(looker)} looked at: {string.Join(", ", r.Objects.Select(x => Obj(x)))}"
                : $"Revealed: {string.Join(", ", r.Objects.Select(x => Obj(x)))}", r.Objects.Select(x => x.Value).ToList()),
            LibraryShuffled s => ("zone", $"{P(s.Player)} shuffled", null),
            // Surveil's cards put into the graveyard are public from then on, so named; what stays on top isn't.
            Scryed { Surveil: true, Bottom.Count: > 0 } s => ("zone", $"{P(s.Player)} surveilled {s.Top.Count + s.Bottom.Count}, putting {string.Join(", ", s.Bottom.Select(x => Obj(x)))} into {(s.Player == viewer ? "your" : state.Player(s.Player).Name + "'s")} graveyard", s.Bottom.Select(x => x.Value).ToList()),
            Scryed s => ("zone", $"{P(s.Player)} {(s.Surveil ? "surveilled" : "scried")} {s.Top.Count + s.Bottom.Count}", null),
            // What the engine keeps for itself: that a pile was made or a guess taken, that something was left to chance ("You chose 13").
            ChoiceMade { Prompt: Game.GuessedOrPiled or Game.Chance } => (null, null, null),
            // "Search chose yes" says nothing of what to: the question asked, where there was one ("Search chose yes: You may put Quash into your hand?").
            ChoiceMade c => ("choice", $"{P(c.Player)} chose {c.Choice}" + (string.IsNullOrWhiteSpace(c.Question) ? "" : $": {c.Question}"), null),
            // A morph or manifested card turned face up: public, and named now (turned face down is told by the cast or the move).
            TurnedFace { FaceDown: false } t when state.Object(t.Object) is { } upturned => ("face", $"{P(upturned.Controller)} turned {Obj(t.Object)} face up", Ids(t.Object)),
            // Only a permanent transforms. A card turned to its back face or second half to be cast (Ice of Fire // Ice, a
            // disturb card), or turned back as the cast falls through, is the engine's bookkeeping.
            Transformed t when (state.Object(t.Object) ?? state.LastKnownOf(t.Object))?.Zone is not Zone.Battlefield => (null, null, null),
            // A modal double-faced card's back face played as a land (Lavaglide Pathway) is told by the play.
            // (Turned already, the object is its back face, whose own layout isn't the modal card's: Searstep Pathway.)
            Transformed t when (state.Object(t.Object) ?? state.LastKnownOf(t.Object)) is { } turned && (turned.Card.Layout == CardLayout.Modal || turned.FrontFace?.Layout == CardLayout.Modal)
                && (turned.Card.IsLand || turned.Card.Back?.IsLand == true) => (null, null, null),
            Transformed t => ("zone", $"{Obj(t.Object)} transformed", Ids(t.Object)),
            // (Not a text changed or a card merged, which the engine makes a copy effect too.)
            BecameCopy b when (state.Object(b.Object) ?? state.LastKnownOf(b.Object)) is { } copier && (copier.OriginalCard ?? copier.FrontFace ?? copier.Card).Name is var itself && itself != b.Copy.Name
                => ("zone", $"{itself} became a copy of {b.Copy.Name}", Ids(b.Object)),
            PlayerLost l => ("end", $"{P(l.Player)} lost ({l.Reason})", null),
            GameEnded g => ("end", g.Winner is { } w ? $"{P(w)} won ({g.Reason})" : $"The game was drawn ({g.Reason})", null),
            EffectSkipped s => ("skipped", $"Engine skipped {s.Kind}: {s.Why}", null),
            Note n => ("note", n.Text, null),
            Untapped u when Resolving() => ("zone", $"{Obj(u.Object)} untapped", Ids(u.Object)),
            Tapped t when Resolving() && !PaidWithMana(t.Object) => ("zone", $"{Obj(t.Object)} tapped", Ids(t.Object)),
            // Cipher: "exile this spell card encoded on a creature you control" (Hidden Strings).
            ChoiceRecorded { Kind: "EncodedOn" } c when int.TryParse(c.Value, out var on) => ("zone", $"{Obj(c.Object)} was encoded on {Obj(new ObjectId(on))}", Ids(c.Object, new ObjectId(on))),
            _ => (null, null, null),
        };
        var targets = e switch
        {
            SpellCast c => c.Item.Targets,
            AbilityActivated a => a.Item.Targets,
            Triggered t => t.Item.Targets,
            _ => null,
        };
        // The step a line happened in: a turn begins in its untap step (the state still says the last turn's cleanup until
        // that step begins), and before the first turn it's the game's setup (shuffles, opening hands, mulligans).
        var stepName = e is StepBegan began ? began.Step.ToString() : e is TurnBegan ? nameof(Step.Untap) : step?.ToString() ?? (state.Turn == 0 ? "Setup" : state.Step.ToString());
        return line.Text is null ? null : new LogLine(index, TurnOf(index, e, state, log), line.Kind, line.Text, line.Objects, stepName,
            targets is { Count: > 0 } ? targets.Select(ViewProjector.Target).ToList() : null, cards.Count > 0 ? cards : null);
    }
}
