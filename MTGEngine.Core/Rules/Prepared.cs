namespace MTGEngine.Core;

/// <summary>
/// Prepared: a permanent with a spell on its back face enters prepared (or becomes prepared by an ability); while it's
/// prepared its controller may cast a copy of that spell, at the spell's own speed and for its mana cost, which unprepares
/// it. The designation is per object and ends when it leaves the battlefield (choices are cleared on a zone change).
/// </summary>
public sealed partial class Game
{
    /// <summary>The alternative index that marks casting a copy of a prepared permanent's spell half.</summary>
    public const int PreparedCopyCast = -28;

    /// <summary>The choice recorded on a prepared permanent.</summary>
    public const string PreparedChoice = "Prepared";

    /// <summary>The choice recorded on the copy of its spell as it's cast, which makes that one "a prepared spell" (Codie, Ravenous Codex).</summary>
    const string PreparedCopy = "PreparedCopy";

    public static bool IsPrepared(GameObject obj) => obj.Zone == Zone.Stack ? obj.WasCastWith(PreparedChoice) : obj.Chosen(PreparedChoice) == "true";

    /// <summary>The prepared permanents whose spell half <paramref name="player"/> could cast a copy of now.</summary>
    IEnumerable<LegalAction> PreparedCastActions(PlayerId player, bool sorcerySpeed)
    {
        foreach (var obj in State.Battlefield.Where(x => x.Controller == player && IsPrepared(x) && !x.Transformed && x.Card.Back is { } back && !back.IsPermanentCard && !back.IsLand).ToList())
        {
            var back = obj.Card.Back;
            var copy = obj with { Card = back with { IsToken = true }, Zone = Zone.Hand };
            if (!(sorcerySpeed || back.IsInstant || back.Keywords.Contains("Flash")) || Forbidden(player, copy))
                continue;
            if (!TargetsAvailable(SpellSlots(back), player, obj.Id) || !ModesAvailable(back, player, obj.Id) || !CanAffordToCast(copy, player))
                continue;
            yield return new CastSpell(obj.Id, back.ManaCost.X > 0 ? PayableX(copy, player, ManaPayment.MaxX(State, player, CostToCast(copy, player, back.ManaCost, null))) : 0, Alternative: PreparedCopyCast);
        }
    }

    /// <summary>Casts a copy of <paramref name="permanent"/>'s spell half: a token with that face is made and cast; the permanent is unprepared if the cast goes through.</summary>
    void CastPreparedCopy(ObjectId permanent, PlayerId player, int maxX)
    {
        if (State.Object(permanent) is not { Zone: Zone.Battlefield } obj || !IsPrepared(obj) || obj.Card.Back is not { } back)
            return;
        var id = new ObjectId(State.NextObjectId);
        Emit(new ObjectCreated(new GameObject(id, back with { IsToken = true }, player, player, Zone.Hand, Choices: ImmutableDictionary<string, string>.Empty.Add(PreparedCopy, "true"))));
        Cast(id, player, maxX);
        if (State.Object(id) is { Zone: Zone.Stack })
            Emit(new ChoiceRecorded(permanent, PreparedChoice, "false"));
        else
            Emit(new ObjectCeased(id));
    }
}
