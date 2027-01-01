namespace MTGEngine.Core;

static class GivenForItself
{
    /// <summary>
    /// Whether the source of the activated ability resolving was itself what "sacrifice a creature" took, where the cost doesn't name it. Exiling
    /// {this} is then meant of the permanent it was: "Sacrificing Ghost Council of Orzhova to its own ability means it will wind up in the graveyard, not exiled."
    /// </summary>
    public static bool Is(Game game, GameState state, ObjectId id) =>
        state.Stack.FirstOrDefault(x => x.Id == game.ResolvingItem) is { Kind: StackKind.Activated, Source: { } source, Costs: { } costs, Bindings: { } bindings }
        && source == id && state.Object(id) is { Zone: Zone.Graveyard } && bindings.GetValueOrDefault("#cost")?.Contains(TargetRef.Of(id)) == true
        && costs.Any(x => x is ActionCost { Action: Sacrifice { Objects: ObjectSelector } }) && !costs.Any(x => x is ActionCost { Action: Sacrifice { Objects: Self } });
}
