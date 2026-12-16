namespace MTGEngine.Core;

/// <summary>Take back tapping a land for mana by hand: it untaps, and the mana it made leaves the pool.</summary>
public sealed record UndoManaTap(ObjectId Source) : LegalAction { public override string ToString() => $"untap {Source}"; }

/// <summary>
/// A player who taps sources for mana by hand (<see cref="TapsForManaByHand"/>) may take a tap back while it changed nothing
/// else: within the same priority (another action, or passing, ends it), with the mana it made still unspent in their pool,
/// and only where tapping set nothing off (no trigger, no life paid, no other mana). Nothing else saw the mana, so taking it
/// back leaves the game as though the land had never been tapped.
/// </summary>
public sealed partial class Game
{
    /// <summary>A tap that may be taken back: the source, who tapped it, the mana it made, and where in the log it began.</summary>
    sealed record UndoableTap(ObjectId Source, PlayerId Player, ImmutableList<ManaAdded> Made, int LogFrom);

    readonly List<UndoableTap> _undoableTaps = [];

    /// <summary>After a player's action at priority: a clean tap for mana is noted; anything else ends taking taps back.</summary>
    void NoteUndoable(LegalAction action, PlayerId player, int logFrom)
    {
        if (action is UndoManaTap)
            return;
        if (action is not TapForMana tap)
        {
            _undoableTaps.Clear();
            return;
        }
        var events = _log.Skip(logFrom).ToList();
        var made = events.OfType<ManaAdded>().ToImmutableList();
        var clean = events.All(e => e is Tapped or TappedForMana or ManaAbilityResolved or ManaAbilityActivated || e is ManaAdded added && added.Source == tap.Source)
            && made.Count > 0 && made.All(x => x.Player == player);
        if (clean)
            _undoableTaps.Add(new UndoableTap(tap.Source, player, made, logFrom));
    }

    /// <summary>The taps <paramref name="player"/> may take back now.</summary>
    IEnumerable<LegalAction> UndoActions(PlayerId player)
    {
        if (_undoableTaps.Count == 0 || !TapsForManaByHand.Contains(player))
            yield break;
        // Anything set off since (a trigger) ends it: the game has moved on from those taps.
        var since = _undoableTaps.Min(x => x.LogFrom);
        if (_log.Skip(since).Any(e => e is Triggered or LifeChanged or SpellCast or AbilityActivated))
        {
            _undoableTaps.Clear();
            yield break;
        }
        var pool = State.Player(player).Pool;
        foreach (var tap in _undoableTaps.Where(x => x.Player == player))
            if (State.Object(tap.Source) is { Tapped: true, Zone: Zone.Battlefield } && Without(pool, tap.Made) is not null)
                yield return new UndoManaTap(tap.Source);
    }

    /// <summary>The pool without the mana <paramref name="made"/>; null when it isn't all there (some was spent).</summary>
    static ManaPool Without(ManaPool pool, IEnumerable<ManaAdded> made)
    {
        foreach (var mana in made)
        {
            if (mana.Color is { } color)
            {
                if (pool.Of(color) < mana.Amount)
                    return null;
                pool = pool with { Colored = pool.Colored.SetItem(color, pool.Of(color) - mana.Amount) };
            }
            else
            {
                if (pool.Colorless < mana.Amount)
                    return null;
                pool = pool with { Colorless = pool.Colorless - mana.Amount };
            }
        }
        return pool;
    }

    void Undo(UndoManaTap undo, PlayerId player)
    {
        var tap = _undoableTaps.LastOrDefault(x => x.Source == undo.Source && x.Player == player);
        if (tap is null || Without(State.Player(player).Pool, tap.Made) is not { } left)
            return;
        _undoableTaps.Remove(tap);
        var origins = State.Player(player).OriginList;
        // What the floating mana came from, less this source's.
        var kept = origins.Where(x => x.Source != tap.Source).ToImmutableList();
        Emit(new ManaPaid(player, left, OriginsLeft: kept));
        Emit(new Untapped(tap.Source));
    }
}
