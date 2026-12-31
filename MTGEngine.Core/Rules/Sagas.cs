namespace MTGEngine.Core;

public sealed partial class Game
{
    /// <summary>
    /// The lore counter a saga enters with (714.3a), whatever way it enters: a card, a token that's a copy of one, or a permanent that enters as
    /// one's copy. Read ahead: "choose a chapter and start with that many lore counters" (the skipped chapters don't trigger: Triggers.For).
    /// </summary>
    internal void SagaEnters(ObjectId id)
    {
        if (State.Object(id) is not { Zone: Zone.Battlefield, FaceDown: false } saga || !saga.Card.IsSaga || saga.CountersOf("lore") > 0)
            return;
        // (Also where it's given: "sagas you control have read ahead", Barbara Wright.)
        var chapter = Characteristics.Of(State, saga).HasKeyword("ReadAhead") && saga.Card.FinalChapter is { } final && final > 1
            ? Math.Clamp(Decide(new ChooseNumber(saga.Controller, $"Read ahead: choose a chapter of {saga.Card.Name}", 1, final)).Number, 1, final)
            : 1;
        Emit(new CountersChanged(id, "lore", chapter));
    }
}
