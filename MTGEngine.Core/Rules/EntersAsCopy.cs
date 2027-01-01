namespace MTGEngine.Core;

public sealed partial class Game
{
    /// <summary>
    /// "Creatures you control enter as a copy of this creature" (Essence of the Wild), "nontoken creatures you control enter as a
    /// copy of enchanted creature" (Infinite Reflection): the copy another permanent makes <paramref name="obj"/> as it enters, or
    /// null. One that enters together with it doesn't (614.12).
    /// </summary>
    BecomeCopy CopiedAsItEnters(GameObject obj, GameObject entering)
    {
        foreach (var other in State.Battlefield.Where(x => x.Id != obj.Id).ToList())
            foreach (var line in Characteristics.AbilitiesOf(State, other).OfType<EffectLine>())
                if (line.Effect is BecomeCopy { Verb: "EntersAs", Objects: ObjectSelector { Quantifier: Quantifier.All or Quantifier.Each } group } copy
                    && Applies(group, other, entering) && !EnteringTogether().Contains(other.Id)
                    && Resolver.Objects(copy.Of, EffectContext.Snapshot(State, other.Controller, other.Id)) is [var original, ..])
                    return copy with { Objects = new Self(), Of = new PinnedObjects([original]) };
        return null;
    }

    /// <summary>
    /// The cards put onto the battlefield at the same time as this one (Show and Tell, Exhume, Living Death), as far as they have moved
    /// already: it can't enter as a copy of any of them. What players are asked as the cards enter comes between the moves.
    /// </summary>
    internal List<ObjectId> EnteredWith(ObjectId entering)
    {
        List<ObjectId> together = [];
        var at = _log.Count - 1;
        while (at >= _apart && !(_log[at] is ZoneMoved { To: Zone.Battlefield } own && own.Object == entering))
            at--;
        for (at--; at >= _apart && _log[at] is ZoneMoved { To: Zone.Battlefield } or CountersChanged or BecameCopy or ChoiceRecorded or ChoiceMade; at--)
            if (_log[at] is ZoneMoved other)
                together.Add(other.Object);
        return together;
    }

    /// <summary>
    /// Whether the effect under way has the players put permanents onto the battlefield one after another, in turns that go on ("starting with
    /// you, each player may put …. Repeat this process", Hypergenesis): none of those enters together with another.
    /// </summary>
    internal bool InTurn { get; set; }

    int _apart;

    /// <summary>What enters from here on doesn't enter together with anything before it.</summary>
    internal void EntersApart() => _apart = _log.Count;

    /// <summary>
    /// "As this creature enters, you may choose a nonland permanent" (Scheming Fence): chosen before it is on the battlefield (614.12a),
    /// so never itself.
    /// </summary>
    static Effect ChosenBeforeItEnters(Effect asEnters) =>
        MTGRulesIR.Lowering.NodeWalker.Nodes(asEnters).Any(AnyPermanent)
            ? (Effect)MTGRulesIR.Lowering.SelfReferenceRepair.Rewrite(asEnters, node => AnyPermanent(node) ? (ChooseEffect)node with { From = [(ObjectSelector)((ChooseEffect)node).From[0] with { Other = true }] } : node)
            : asEnters;

    static bool AnyPermanent(IrNode node) =>
        node is ChooseEffect { From: [ObjectSelector { Other: false, Quantifier: Quantifier.Any, Filter: { Zone: null, Kinds: [{ Value: nameof(ObjectKind.Permanent) }] } }] };
}
