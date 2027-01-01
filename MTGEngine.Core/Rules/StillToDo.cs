namespace MTGEngine.Core;

/// <summary>What a delayed trigger still does though the object it is about has moved on.</summary>
public sealed partial class Game
{
    /// <summary>
    /// What is left of a delayed trigger's effect once the object it is about has become another (400.7): "you lose 1 life and return this card to
    /// your hand" (Brood of Cockroaches) still costs the life, "return it and this aura to their owners' hands" (Contempt) returns the aura,
    /// "sacrifice it and it deals 5 damage to you" (Time Elemental) deals the damage. The same effect where all of it stands, null where nothing does.
    /// </summary>
    static Effect WithoutTheMoved(Effect effect, bool itself)
    {
        switch (effect)
        {
            case not null when AboutPlayersAlone(effect):
                return effect;
            // (As it last was: 608.2h.)
            case DealDamage { Source: null or Self or Reference, Portions: { Count: > 0 } portions } when portions.All(x => x is { Amount: Fixed, To: PlayerSelector { Kind: PlayerKind.You or PlayerKind.EachPlayer or PlayerKind.EachOpponent, Of: null } }):
                return effect;
            case Sequence { Steps: { } steps } sequence:
            {
                var left = steps.Select(x => WithoutTheMoved(x, itself)).Where(x => x is not null).ToList();
                return left.Count == 0 ? null : left.SequenceEqual(steps, ReferenceEqualityComparer.Instance) ? effect : left.Count == 1 ? left[0] : sequence with { Steps = left };
            }
            case ChangeZone { Objects: Union { Conjunction: Connective.And } both } change when TheOther(both, itself) is { } stays:
                return change with { Objects = stays };
            case MTGRulesIR.Model.Destroy { Objects: Union { Conjunction: Connective.And } both } destroy when TheOther(both, itself) is { } stays:
                return destroy with { Objects = stays };
            default:
                return null;
        }
    }

    /// <summary>Of "it and this aura", the one that hasn't moved; null where that can't be told.</summary>
    static Selector TheOther(Union both, bool itself) =>
        both.Members is [var one, var two] && (one is Self) != (two is Self) && (one is Self ? two : one) is var other && other is Reference or ObjectSelector { Quantifier: Quantifier.Target }
            ? itself ? other : new Self() : null;
}
