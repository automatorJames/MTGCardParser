using System.Collections.Immutable;
using MTGRulesIR.Model;

namespace MTGEngine.Core;

/// <summary>
/// Objects named once and for all: a bound reference in an effect set up to apply later ("the next time one or more creatures enter
/// this turn, they enter as copies of the chosen creature"), fixed to what it named as the effect that set it up resolved, since
/// the binding is gone by the time it applies. Made by the engine (Interpreter.Pinned), never by the lowering.
/// </summary>
/// <param name="ZoneChanges">How many times each had changed zones as it was named, where one that has moved since is another object ("that card and the sacrificed card").</param>
public sealed record PinnedObjects(ImmutableList<ObjectId> Ids, ImmutableList<int> ZoneChanges = null) : Selector;

/// <summary>
/// Objects and players named once and for all, as <see cref="PinnedObjects"/> but a player too: "that permanent or player" in an emblem
/// made as a spell resolves (Guardian Angel), fixed to the spell's target since the emblem's ability resolves long after.
/// </summary>
public sealed record PinnedTargets(ImmutableList<TargetRef> Refs) : Selector;
