namespace MTGEngine.Core;

public sealed partial class Game
{
    /// <summary>How the question which cards to exile as evidence begins; they are offered the most costly first.</summary>
    public const string EvidencePrompt = "Collect evidence: exile cards from your graveyard";

    /// <summary>
    /// "To collect evidence 4, exile cards with total mana value 4 or greater from your graveyard": which, and how many more than it takes, is that
    /// player's choice (701.59a). Too little chosen, the ones worth most are added until it's enough; nobody is asked where it takes them all.
    /// </summary>
    internal List<GameObject> ChooseEvidence(CollectEvidence evidence, EffectContext ctx)
    {
        var pool = EvidenceCards(evidence, ctx.Controller, ctx.Source, ctx).OrderByDescending(x => EvidenceValue(evidence, x)).ToList();
        List<GameObject> chosen = [];
        if (pool.Count > 1 && EvidenceTotal(evidence, pool.SkipLast(1)) >= evidence.Total)
        {
            var offered = pool.Select(x => TargetRef.Of(x.Id)).ToImmutableList();
            var named = Decide(new ChooseTargets(ctx.Controller, $"{EvidencePrompt} worth {evidence.Total} or more in all", offered, 1, offered.Count, ctx.Source)).Targets ?? [];
            chosen = pool.Where(x => named.Contains(TargetRef.Of(x.Id))).ToList();
        }
        foreach (var more in pool.Except(chosen).ToList())
            if (EvidenceTotal(evidence, chosen) < evidence.Total)
                chosen.Add(more);
        return chosen;
    }
}
