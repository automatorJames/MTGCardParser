namespace MTGEngine.Core;

/// <summary>What a resolving ability finds of its own card, which may have moved since.</summary>
static class ObjectsOnceMore
{
    /// <summary>"Return this card from your graveyard": the card the ability is of, which is another object once it has left there and come back (400.7).</summary>
    public static bool ThisCard(Selector objects) =>
        objects is ObjectSelector { Filter: { Zone.Zone: nameof(Zone.Graveyard), With: { } with } } && with.Any(x => x is Related { Relation: Relation.Is, To: Self });
}
