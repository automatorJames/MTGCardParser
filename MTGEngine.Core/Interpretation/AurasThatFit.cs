using MTGRulesIR.Model;

namespace MTGEngine.Core;

/// <summary>
/// Of a card to be put onto the battlefield attached to <paramref name="Host"/>: an aura only if it could enchant it, any other card whatever it is
/// (<see cref="Interpreter"/>, ChangeZone). Made by the engine, never by the lowering.
/// </summary>
public sealed record FitsOn(ObjectId Host) : Predicate
{
    public bool Holds(GameObject card, PlayerId you, Game game) =>
        !card.Card.IsAura || game.State.Object(Host) is { Zone: Zone.Battlefield } host && game.CouldEnchant(card, host, card.Zone == Zone.Battlefield ? card.Controller : you);

    /// <summary>
    /// "You may put an aura card from your hand onto the battlefield attached to this creature", "any number of aura cards that could enchant it": the
    /// cards offered are those that could be attached to the one it names (303.4f: another would stay where it is).
    /// </summary>
    public static ChangeZone Offered(ChangeZone change, EffectContext ctx) =>
        change is { To.Zone: nameof(Zone.Battlefield) } && change.With?.OfType<Attach>().FirstOrDefault()?.To is { } onto ? change with { Objects = Fitting(change.Objects, onto, ctx) } : change;

    /// <summary>"Attach to it any number of auras on the battlefield": likewise.</summary>
    public static Attach Offered(Attach attach, EffectContext ctx) => attach.To is null ? attach : attach with { Attachment = Fitting(attach.Attachment, attach.To, ctx) };

    static Selector Fitting(Selector what, Selector onto, EffectContext ctx) =>
        what is ObjectSelector { Quantifier: Quantifier.Count or Quantifier.Any, Filter: { } cards } picked && onto is not ObjectSelector { Quantifier: Quantifier.Any or Quantifier.Count } && Resolver.Objects(onto, ctx) is [var host]
            ? picked with { Filter = cards with { With = [.. cards.With ?? [], new FitsOn(host)] } } : what;
}
