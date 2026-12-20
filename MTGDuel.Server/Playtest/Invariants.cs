using MTGEngine.Core;

namespace MTGDuel.Server.Playtest;

/// <summary>
/// Something the game's state shouldn't be, found with no AI: <see cref="Check"/> names the invariant, <see cref="Confidence"/>
/// is "high" where nothing in the rules allows it (those may be filed as reports on their own) and "medium" where a rare
/// card could (those go to the auditor to judge). <see cref="LogIndex"/>: the event count when it was seen.
/// </summary>
public sealed record InvariantFinding(string Check, string Confidence, int Game, int Turn, string Step, int LogIndex, string Text, IReadOnlyList<int> Objects, IReadOnlyList<string> Cards);

/// <summary>
/// Cheap checks of a game's state that need no AI, run at each decision of a playtested match (Match.BeforeDecision).
/// Those about state-based actions run only at priority (704.3: they're checked before a player receives priority),
/// never mid-payment or mid-resolution; the combat ones read the events since the last check.
/// </summary>
public static class Invariants
{
    public const string High = "high", Medium = "medium";

    public static IEnumerable<InvariantFinding> Check(GameState state, IReadOnlyList<GameEvent> log, int from, bool atPriority, int game)
    {
        var turn = state.Turn;
        var step = state.Step.ToString();
        InvariantFinding Found(string check, string confidence, string text, params GameObject[] objects) =>
            new(check, confidence, game, turn, step, log.Count, text, objects.Select(x => x.Id.Value).ToList(), objects.Select(x => x.Card.Name).Distinct().ToList());

        if (atPriority && !state.Over)
        {
            foreach (var obj in state.Battlefield)
            {
                var traits = Characteristics.Of(state, obj);
                if (!traits.IsCreature)
                {
                    // 704.5m: an aura attached to nothing (not a bestowed creature, which stops being an aura).
                    if (traits.Subtypes.Contains("Aura") && obj.AttachedTo is null && obj.AttachedToPlayer is null)
                        yield return Found("sba-unattached-aura", Medium, $"{obj.Card.Name} #{obj.Id.Value} is an aura attached to nothing at priority (704.5m puts it into its owner's graveyard).", obj);
                    continue;
                }
                // 704.5f: nothing keeps a creature with 0 or less toughness on the battlefield.
                if (traits.Toughness <= 0)
                    yield return Found("sba-zero-toughness", High, $"{obj.Card.Name} #{obj.Id.Value} is a {traits.Power}/{traits.Toughness} creature on the battlefield at priority (704.5f puts it into its owner's graveyard).", obj);
                // 704.5g: lethal damage destroys it, unless it's indestructible or something replaces the destruction (which
                // would leave it with no damage, or spend a shield): left to the auditor.
                else if (obj.Damage > 0 && obj.Damage >= Game.LethalThreshold(traits) && !traits.HasKeyword("Indestructible")
                    && !traits.Cant("LethalDamageFromMultipleSources") && obj.CountersOf("shield") == 0)
                    yield return Found("sba-lethal-damage", Medium, $"{obj.Card.Name} #{obj.Id.Value} ({traits.Power}/{traits.Toughness}) has {obj.Damage} damage marked and isn't indestructible, at priority (704.5g destroys it).", obj);
            }
            foreach (var player in state.Players.Where(x => !x.Lost))
            {
                if (player.Life <= 0 && !Game.OutcomeBarred(state, player.Id, "Lose", forLife: true))
                    yield return new("sba-player-life", Medium, game, turn, step, log.Count, $"{player.Name} has {player.Life} life at priority and hasn't lost (704.5a).", [], [player.Name]);
                if (player.Poison >= 10 && !Game.OutcomeBarred(state, player.Id, "Lose"))
                    yield return new("sba-player-poison", Medium, game, turn, step, log.Count, $"{player.Name} has {player.Poison} poison counters at priority and hasn't lost (704.5c).", [], [player.Name]);
            }
            // The legend rule (704.5j), unless something turns it off (Mirror Gallery): the auditor judges.
            foreach (var group in state.Battlefield.Where(x => !x.FaceDown && Characteristics.Of(state, x).Supertypes?.Contains("Legendary") == true)
                         .GroupBy(x => (x.Controller, x.Card.Name)).Where(g => g.Count() > 1))
                yield return Found("sba-legend-rule", Medium, $"{group.Count()} legendary permanents named {group.Key.Name} under one player's control at priority (704.5j).", [.. group]);
        }

        // Zones: each card in a hand, library, graveyard or exile is listed once, in its owner's list for the zone it's in.
        var listed = new Dictionary<int, string>();
        foreach (var player in state.Players)
            foreach (var zone in new[] { Zone.Hand, Zone.Library, Zone.Graveyard, Zone.Exile })
                foreach (var id in player.ZoneList(zone))
                {
                    var where = $"{player.Name}'s {zone}";
                    if (!listed.TryAdd(id.Value, where))
                        yield return new("zone-listed-twice", High, game, turn, step, log.Count, $"Object #{id.Value} is listed in both {listed[id.Value]} and {where}.", [id.Value], []);
                    else if (state.Objects.TryGetValue(id, out var obj) && (obj.Zone != zone || obj.Owner != player.Id))
                        yield return new("zone-mismatch", High, game, turn, step, log.Count, $"{obj.Card.Name} #{id.Value} is listed in {where} but is in {obj.Zone}, owned by player {obj.Owner.Value}.", [id.Value], [obj.Card.Name]);
                }
        foreach (var obj in state.Objects.Values)
            if (obj.Zone is Zone.Hand or Zone.Library or Zone.Graveyard or Zone.Exile && !listed.ContainsKey(obj.Id.Value))
                yield return Found("zone-unlisted", High, $"{obj.Card.Name} #{obj.Id.Value} is in {obj.Zone} but not in its owner's {obj.Zone} list.", obj);

        // Combat restrictions, as declared: a flier blocked by a creature with neither flying nor reach, a creature with
        // defender attacking. Rare cards allow either ("can block as though it had flying"): the auditor judges.
        for (var i = Math.Max(0, from); i < log.Count; i++)
            switch (log[i])
            {
                case BlockersDeclared blocks:
                    foreach (var (blocker, attacker) in blocks.Blocks)
                        if (state.Object(blocker) is { Zone: Zone.Battlefield } b && state.Object(attacker) is { Zone: Zone.Battlefield } a
                            && Characteristics.Of(state, a) is var at && at.HasKeyword("Flying")
                            && Characteristics.Of(state, b) is var bt && !bt.HasKeyword("Flying") && !bt.HasKeyword("Reach"))
                            yield return new("block-flier", Medium, game, turn, step, i, $"{b.Card.Name} #{b.Id.Value} (no flying or reach) blocked {a.Card.Name} #{a.Id.Value} (flying) at event #{i} (702.9b).", [b.Id.Value, a.Id.Value], [b.Card.Name, a.Card.Name]);
                    break;
                case AttackersDeclared attacks:
                    foreach (var id in attacks.Attackers)
                        if (state.Object(id) is { Zone: Zone.Battlefield } a && Characteristics.Of(state, a).HasKeyword("Defender"))
                            yield return new("attack-defender", Medium, game, turn, step, i, $"{a.Card.Name} #{a.Id.Value} has defender and attacked at event #{i} (702.3b).", [a.Id.Value], [a.Card.Name]);
                    break;
            }
    }
}

/// <summary>
/// The invariant checks of one playtested match: what they found (each once: the same check on the same objects isn't
/// found again), the events read so far, and <see cref="Found"/>, told of each new finding (to save it, or file it).
/// </summary>
public sealed class InvariantMonitor
{
    readonly object _gate = new();
    readonly List<InvariantFinding> _findings = [];
    readonly HashSet<string> _seen = [];
    int _game = -1, _read;

    public Action<InvariantFinding> Found { get; set; }

    public IReadOnlyList<InvariantFinding> Findings
    {
        get
        {
            lock (_gate)
                return _findings.ToList();
        }
    }

    /// <summary>Runs the checks at a decision (on the game's thread). A check that throws is a bug of its own, not the game's: it's passed over.</summary>
    public void Inspect(Game game, Decision decision, int gameNumber) =>
        Inspect(game.State, game.Log, decision is ChooseAction { Paying: null }, gameNumber);

    /// <summary>Runs the checks on a state and its log; <paramref name="atPriority"/>: a player is about to get priority.</summary>
    public void Inspect(GameState state, IReadOnlyList<GameEvent> log, bool atPriority, int gameNumber)
    {
        List<InvariantFinding> found;
        try
        {
            if (gameNumber != _game)
                (_game, _read) = (gameNumber, 0);
            found = Invariants.Check(state, log, _read, atPriority, gameNumber).ToList();
            _read = log.Count;
        }
        catch (Exception)
        {
            return;
        }
        foreach (var finding in found)
        {
            var key = $"{finding.Game}|{finding.Check}|{string.Join(",", finding.Objects)}|{string.Join(",", finding.Cards)}";
            lock (_gate)
            {
                if (!_seen.Add(key))
                    continue;
                _findings.Add(finding);
            }
            Found?.Invoke(finding);
        }
    }
}
