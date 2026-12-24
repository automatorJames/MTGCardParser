namespace MTGEngine.Core;

/// <summary>Unlock a locked door of a room you control, the front half's or the <paramref name="Back"/> one's: a special action at sorcery speed, for that half's mana cost.</summary>
public sealed record UnlockDoor(ObjectId Room, bool Back = false) : LegalAction { public override string ToString() => $"unlock the {(Back ? "second" : "first")} door of {Room}"; }

/// <summary>
/// Rooms: an enchantment with two doors, cast as either half. The half cast is unlocked as the room enters; the other
/// door can be unlocked later as a sorcery for its mana cost, after which the room has both halves' abilities, and the
/// room is fully unlocked. "When you unlock this door" is the door's own trigger; "whenever you fully unlock a room" fires
/// as the second door opens. Which doors are open is the object's <see cref="DoorsChoice"/>. A room that was put onto the
/// battlefield without being cast has both doors locked: no name, mana cost or abilities until one is opened (709.5).
/// With one door open the room shows that half (the back one as a card with its other face up).
/// </summary>
public sealed partial class Game
{
    public const string DoorsChoice = "Doors";

    /// <summary>Whether both of a room's doors are unlocked.</summary>
    public static bool FullyUnlocked(GameObject room) => room.Chosen(DoorsChoice) == "Both";

    /// <summary>Whether a permanent is a room, seen as one: face down it has no doors.</summary>
    public static bool IsRoom(GameObject room) => (room.FrontFace ?? room.Card).Layout == CardLayout.Room && !room.FaceDown;

    /// <summary>The face of a room whose door is still locked: the back when the front was cast, the front when the back was; the front with both locked. Null when both are open or it isn't a room.</summary>
    public static CardDefinition LockedDoor(GameObject room) => LockedDoors(room).Select(x => x.Face).FirstOrDefault();

    /// <summary>The locked doors of a room, the first half's then the second's.</summary>
    public static IEnumerable<(CardDefinition Face, bool Back)> LockedDoors(GameObject room)
    {
        if (!IsRoom(room) || FullyUnlocked(room))
            yield break;
        var (front, shut) = (room.FrontFace ?? room.Card, UnlockedDoorsOf(room) == 0);
        if (shut || room.Transformed)
            yield return (front, false);
        if ((shut || !room.Transformed) && front.Back is { } back)
            yield return (back, true);
    }

    /// <summary>
    /// The abilities printed on a permanent as it is: of a room those of its open doors only, both halves' when it is fully
    /// unlocked; any other permanent's are its face's.
    /// </summary>
    public static ImmutableList<Ability> PrintedAbilities(GameObject permanent) =>
        permanent.Zone != Zone.Battlefield || !IsRoom(permanent) ? permanent.Card.Abilities
            : UnlockedDoorsOf(permanent) switch
            {
                0 => [],
                1 => permanent.Card.Abilities,
                _ => permanent.Card.Abilities.AddRange((permanent.Transformed ? permanent.FrontFace : permanent.Card.Back)?.Abilities ?? []),
            };

    /// <summary>The rooms <paramref name="player"/> could unlock a door of now: at sorcery speed, with the locked half's cost payable.</summary>
    IEnumerable<LegalAction> UnlockActions(PlayerId player, bool sorcerySpeed)
    {
        if (!sorcerySpeed)
            yield break;
        foreach (var room in State.Battlefield.Where(x => x.Controller == player).ToList())
            foreach (var (locked, back) in LockedDoors(room))
                if (ManaPayment.CanPay(State, player, locked.ManaCost.AdjustGeneric(KeywordCostChange(player, "Unlock")), purpose: new ManaPayment.Purpose(Activating: room, Special: ManaPayment.UnlockDoor)))
                    yield return new UnlockDoor(room.Id, back);
    }

    /// <summary>Pays for and unlocks a locked door of <paramref name="roomId"/>: the one named, or the only one.</summary>
    void Unlock(ObjectId roomId, bool backDoor, PlayerId player)
    {
        if (State.Object(roomId) is not { Zone: Zone.Battlefield } room || LockedDoors(room).ToList() is not { Count: > 0 } doors)
            return;
        var (locked, back) = doors.Find(x => x.Back == backDoor) is { Face: not null } named ? named : doors[0];
        // "Unlock costs you pay cost {1} less."
        if (!Pay(player, locked.ManaCost.AdjustGeneric(KeywordCostChange(player, "Unlock")), purpose: new ManaPayment.Purpose(Activating: room, Special: ManaPayment.UnlockDoor)))
            return;
        Open(room, back, player);
    }

    /// <summary>A locked door of a room opens: the first, whose half the room shows from now on, or the second.</summary>
    void Open(GameObject room, bool back, PlayerId player)
    {
        var fully = UnlockedDoorsOf(room) == 1;
        Emit(new ChoiceRecorded(room.Id, DoorsChoice, fully ? "Both" : back ? "Back" : "Front"));
        Emit(new DoorUnlocked(room.Id, back, fully, player));
    }

    /// <summary>How many of a room's doors are unlocked.</summary>
    public static int UnlockedDoorsOf(GameObject room) =>
        !IsRoom(room) ? 0 : FullyUnlocked(room) ? 2 : room.Chosen(DoorsChoice) is null ? 0 : 1;

    /// <summary>The names of a room's unlocked doors: both faces' when fully unlocked, else the face it shows (the back when transformed).</summary>
    public static IEnumerable<string> UnlockedDoorNames(GameObject room)
    {
        var front = room.FrontFace ?? room.Card;
        if (UnlockedDoorsOf(room) == 0)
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

    /// <summary>
    /// "Unlock a locked door of target Room you control": a locked door opens without its cost being paid; "lock or unlock a door of
    /// target Room" (<paramref name="orLock"/>) may shut an open one instead. Which room of several, and which of its doors, is
    /// <paramref name="player"/>'s choice.
    /// </summary>
    public void UnlockFree(IReadOnlyList<GameObject> rooms, bool orLock, PlayerId player, ObjectId? source)
    {
        var those = rooms.Where(x => x is { Zone: Zone.Battlefield } && IsRoom(x) && (orLock || LockedDoor(x) is not null)).ToList();
        if (those.Count == 0)
            return;
        var candidates = those.Select(x => TargetRef.Of(x.Id)).ToImmutableList();
        var room = those.Count == 1 ? those[0]
            : those[Math.Max(0, candidates.IndexOf((Decide(new ChooseTargets(player, "Choose a Room", candidates, 1, 1, source)).Targets ?? []).FirstOrDefault()))];
        var front = room.FrontFace ?? room.Card;
        var doors = LockedDoors(room).Select(x => (x.Face, x.Back, Locked: true)).ToList();
        if (orLock)
            doors.AddRange(new[] { (Face: front, Back: false), (Face: front.Back, Back: true) }.Where(x => x.Face is not null && !doors.Exists(y => y.Back == x.Back)).Select(x => (x.Face, x.Back, false)));
        var door = doors[doors.Count == 1 ? 0 : Math.Clamp(Decide(new ChooseOne(player, orLock ? "Lock or unlock a door" : "Choose a door to unlock",
            doors.Select(x => $"{(x.Locked ? "Unlock" : "Lock")} {x.Face.Name.Split(" // ")[0]}").ToImmutableList())).Index, 0, doors.Count - 1)];
        if (door.Locked)
            Open(room, door.Back, player);
        else
            LockDoor(room, door.Back);
    }

    /// <summary>A locked door of one room opens without its cost being paid.</summary>
    public void UnlockFree(ObjectId room, PlayerId player) => UnlockFree([State.Object(room)], false, player, null);

    /// <summary>An open door of a room is locked again; the room shows the half that is still open, if one is.</summary>
    void LockDoor(GameObject room, bool back)
    {
        Emit(new ChoiceRecorded(room.Id, DoorsChoice, !FullyUnlocked(room) ? null : back ? "Front" : "Back"));
        Emit(new DoorLocked(room.Id, back));
    }

    /// <summary>As a room enters from the stack, the door of the half that was cast is unlocked.</summary>
    void UnlockEnteringDoor(ObjectId id)
    {
        if (State.Object(id) is not { Zone: Zone.Battlefield } room || !IsRoom(room))
            return;
        Emit(new ChoiceRecorded(id, DoorsChoice, room.Transformed ? "Back" : "Front"));
        Emit(new DoorUnlocked(id, Back: room.Transformed, Fully: false, room.Controller));
    }

    /// <summary>Whether a trigger is one of the given face's abilities (by reference), so "when you unlock this door" is the right door's.</summary>
    public static bool OnFace(CardDefinition face, Event trigger) =>
        face is not null && face.Abilities.OfType<TriggeredAbility>().Any(x => ReferenceEquals(x.Trigger, trigger));
}
