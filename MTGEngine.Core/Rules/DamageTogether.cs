namespace MTGEngine.Core;

/// <summary>
/// Damage dealt at one time is one event for what it is dealt to and what deals it (603.2c, 120.3): a creature blocked by two is dealt
/// damage once, by both together, and "that much" is the sum; first-strike damage and the regular damage after it are two events.
/// </summary>
public sealed partial class Game
{
    /// <summary>Whether an ability triggers on something being dealt damage, whoever deals it ("whenever this creature is dealt damage", "whenever you're dealt combat damage").</summary>
    static bool OnBeingDealtDamage(Event trigger) => trigger switch
    {
        // ("Whenever one or more creatures are dealt …" is put together with the rest of its kind.)
        ObjectEvent { Subject: not ObjectSelector { Count: Special { Kind: "OneOrMore" } }, Events: var events } => events.Any(DamageTaken),
        PlayerEvent { Event: var name } => DamageTaken(name),
        EitherEvent either => either.Events.Any(OnBeingDealtDamage),
        _ => false,
    };

    static bool DamageTaken(string name) => name is "IsDealtDamage" or "IsDealtCombatDamage" or "IsDealtNoncombatDamage" or "IsDealtExcessDamage" or "IsDealtExcessNoncombatDamage";

    /// <summary>
    /// Makes one trigger of those that <paramref name="triggered"/> has for damage dealt at one time (<paramref name="damage"/>: the damage each
    /// is about), with its whole amount: all the combat damage of a step dealt to one creature or player, or by one creature
    /// ("whenever this creature deals combat damage", "whenever an instant or sorcery spell you control deals damage"); of other damage, what several sources deal it. (One source's damage twice in a
    /// resolution is dealt one after the other: twice.) The life lost to such damage is lost at one time as well, and the poison counters it gives are given so. What makes an ability trigger an additional time does so once for it all too.
    /// </summary>
    static void PutDamageTogether(List<PendingTrigger> triggered, IReadOnlyDictionary<PendingTrigger, DamageDealt> damage)
    {
        var made = new Dictionary<(ObjectId, TriggeredAbility, ObjectId?, TargetRef?, int?), List<(PendingTrigger Trigger, List<PendingTrigger> Of)>>();
        var together = new List<(PendingTrigger First, PendingTrigger All)>();
        for (var i = 0; i < triggered.Count; i++)
        {
            var trigger = triggered[i];
            if (!damage.TryGetValue(trigger, out var dealt))
                continue;
            var taken = OnBeingDealtDamage(trigger.Ability.Trigger) || trigger.Ability.Trigger is PlayerEvent { Event: "LosesLife" } or EffectEvent { Effect: PutCounters };
            if (!taken && (trigger.Ability.Trigger is not ObjectEvent { Events: ["DealsCombatDamage" or "DealsDamageToOneOrMore"] } and not ObjectEvent { Events: ["DealsDamage"], Other: null, Exactly: null } || trigger is { Bound: null, Delayed: null }))
                continue;
            var key = (trigger.Source.Id, trigger.Ability, trigger.Bound, taken ? dealt.Target : (TargetRef?)null, trigger.Delayed?.Id);
            if (!made.TryGetValue(key, out var those))
                made[key] = those = [];
            // The same trigger again is an additional one (Wayta, Trainer Prodigy; Felix Five-Boots), a trigger of its own.
            var at = those.FindIndex(x => !x.Of.Exists(y => ReferenceEquals(y, trigger))
                // (A spell that deals damage and then deals damage again does so twice: Blaze Commando.)
                && (taken || dealt.Combat || dealt.Together == damage[x.Of[0]].Together)
                && (!taken || dealt.Combat && damage[x.Of[0]].Combat || !x.Of.Exists(y => damage[y].Source == dealt.Source)));
            if (at < 0)
            {
                those.Add((trigger, [trigger]));
                together.Add((trigger, trigger));
                continue;
            }
            var (first, of) = those[at];
            of.Add(trigger);
            var place = together.FindIndex(x => ReferenceEquals(x.All, first));
            var all = first with { Amount = (first.Amount ?? 0) + (trigger.Amount ?? 0) };
            together[place] = (together[place].First, all);
            those[at] = (all, of);
            // (Its place among the others is the first one's; the rest go.)
            triggered[i] = null;
        }
        if (triggered.RemoveAll(x => x is null) == 0)
            return;
        var next = 0;
        for (var i = 0; i < triggered.Count; i++)
            if (next < together.Count && ReferenceEquals(triggered[i], together[next].First))
                triggered[i] = together[next++].All;
    }
}
