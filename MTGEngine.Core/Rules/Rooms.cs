namespace MTGEngine.Core;

/// <summary>Unlock the locked door of a room you control: a special action at sorcery speed, for that half's mana cost.</summary>
public sealed record UnlockDoor(ObjectId Room) : LegalAction { public override string ToString() => $"unlock a door of {Room}"; }

/// <summary>
/// Rooms: an enchantment with two doors, cast as either half. The half cast is unlocked as the room enters; the other
/// door can be unlocked later as a sorcery for its mana cost, after which the room has both halves' abilities, and the
/// room is fully unlocked. "When you unlock this door" is the door's own trigger; "whenever you fully unlock a room" fires
/// as the second door opens. Which doors are open is the object's <see cref="DoorsChoice"/>.
/// </summary>
public sealed partial class Game
{
    public const string DoorsChoice = "Doors";

    /// <summary>Whether both of a room's doors are unlocked.</summary>
    public static bool FullyUnlocked(GameObject room) => room.Chosen(DoorsChoice) == "Both";

    /// <summary>The face of a room whose door is still locked: the back when the front was cast, the front when the back was. Null when both are open or it isn't a room.</summary>
    public static CardDefinition LockedDoor(GameObject room) =>
        (room.FrontFace ?? room.Card).Layout != CardLayout.Room || FullyUnlocked(room) ? null : room.Transformed ? room.FrontFace : room.Card.Back;

    /// <summary>The rooms <paramref name="player"/> could unlock a door of now: at sorcery speed, with the locked half's cost payable.</summary>
    IEnumerable<LegalAction> UnlockActions(PlayerId player, bool sorcerySpeed)
    {
        if (!sorcerySpeed)
            yield break;
        foreach (var room in State.Battlefield.Where(x => x.Controller == player).ToList())
            if (LockedDoor(room) is { } locked && ManaPayment.CanPay(State, player, locked.ManaCost.AdjustGeneric(KeywordCostChange(player, "Unlock")), purpose: new ManaPayment.Purpose(Activating: room, Special: ManaPayment.UnlockDoor)))
                yield return new UnlockDoor(room.Id);
    }

    /// <summary>Pays for and unlocks the locked door of <paramref name="roomId"/>.</summary>
    void Unlock(ObjectId roomId, PlayerId player)
    {
        if (State.Object(roomId) is not { Zone: Zone.Battlefield } room || LockedDoor(room) is not { } locked)
            return;
        // "Unlock costs you pay cost {1} less."
        if (!Pay(player, locked.ManaCost.AdjustGeneric(KeywordCostChange(player, "Unlock")), purpose: new ManaPayment.Purpose(Activating: room, Special: ManaPayment.UnlockDoor)))
            return;
        Emit(new ChoiceRecorded(roomId, DoorsChoice, "Both"));
        Emit(new DoorUnlocked(roomId, Back: !room.Transformed, Fully: true, player));
    }

    /// <summary>How many of a room's doors are unlocked.</summary>
    public static int UnlockedDoorsOf(GameObject room) =>
        (room.FrontFace ?? room.Card).Layout != CardLayout.Room ? 0 : FullyUnlocked(room) ? 2 : room.Chosen(DoorsChoice) is null ? 0 : 1;

    /// <summary>The names of a room's unlocked doors: both faces' when fully unlocked, else the face it shows (the back when transformed).</summary>
    public static IEnumerable<string> UnlockedDoorNames(GameObject room)
    {
        var front = room.FrontFace ?? room.Card;
        if (front.Layout != CardLayout.Room || room.Chosen(DoorsChoice) is null)
            yield break;
        var frontName = front.Name.Split(" // ")[0];
        var backName = front.Back?.Name;
        if (FullyUnlocked(room))
        {
            yield return frontName;
            if (backName is not null)
                yield return backName;
        }
        else if ((room.Transformed ? backName : frontName) is { } open)
            yield return open;
    }

    /// <summary>"Unlock a locked door of target Room you control": the locked door opens without its cost being paid.</summary>
    public void UnlockFree(ObjectId roomId, PlayerId player)
    {
        if (State.Object(roomId) is not { Zone: Zone.Battlefield } room || LockedDoor(room) is null)
            return;
        Emit(new ChoiceRecorded(roomId, DoorsChoice, "Both"));
        Emit(new DoorUnlocked(roomId, Back: !room.Transformed, Fully: true, player));
    }

    /// <summary>"Lock … a door of target Room": of a Room with both doors unlocked, the door that wasn't cast is locked again.</summary>
    public void LockDoor(ObjectId roomId)
    {
        if (State.Object(roomId) is { Zone: Zone.Battlefield } room && FullyUnlocked(room))
            Emit(new ChoiceRecorded(roomId, DoorsChoice, room.Transformed ? "Back" : "Front"));
    }

    /// <summary>As a room enters from the stack, the door of the half that was cast is unlocked.</summary>
    void UnlockEnteringDoor(ObjectId id)
    {
        if (State.Object(id) is not { Zone: Zone.Battlefield } room || (room.FrontFace ?? room.Card).Layout != CardLayout.Room)
            return;
        Emit(new ChoiceRecorded(id, DoorsChoice, room.Transformed ? "Back" : "Front"));
        Emit(new DoorUnlocked(id, Back: room.Transformed, Fully: false, room.Controller));
    }

    /// <summary>Whether a trigger is one of the given face's abilities (by reference), so "when you unlock this door" is the right door's.</summary>
    public static bool OnFace(CardDefinition face, Event trigger) =>
        face is not null && face.Abilities.OfType<TriggeredAbility>().Any(x => ReferenceEquals(x.Trigger, trigger));
}
