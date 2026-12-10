using System.Runtime.CompilerServices;

namespace MTGEngine.Core;

/// <summary>
/// Linked abilities (rule 607): "When this creature enters, target player loses 6 life. When this creature leaves the
/// battlefield, that player gains 6 life." One ability of a permanent names, by a binding it doesn't bind itself, what
/// another of its abilities chose. As the choosing ability goes on the stack, what it chose under that binding is noted on
/// the permanent (a choice, gone when it changes zones, kept in its last known information); the naming ability reads
/// it back from the permanent, or from what it last was on the battlefield.
/// </summary>
public sealed partial class Game
{
    /// <summary>A card's links: the bindings an ability of it chooses that another names, and the references (these nodes) that name them.</summary>
    sealed record Links(HashSet<string> Bindings, HashSet<IrNode> Naming);

    static readonly ConditionalWeakTable<CardDefinition, Links> _links = new();

    /// <summary>The choice that holds what a linked binding named.</summary>
    public const string LinkedChoice = "Linked:";

    /// <summary>
    /// The links between the card's abilities that go on the stack from the permanent (triggered or activated): a
    /// reference in one of them to a binding it doesn't bind itself, that another of them binds.
    /// </summary>
    static Links LinksOf(CardDefinition card) =>
        _links.GetValue(card, static c =>
        {
            static bool OnTheStack(Ability ability) => ability is TriggeredAbility or ActivatedAbility;
            var bound = c.Abilities.Select(ability => MTGRulesIR.Lowering.NodeWalker.Nodes(ability).Select(BindingOf).Where(x => x is not null).ToHashSet()).ToList();
            var links = new Links([], new HashSet<IrNode>(ReferenceEqualityComparer.Instance));
            for (var i = 0; i < c.Abilities.Count; i++)
                if (OnTheStack(c.Abilities[i]))
                    foreach (var named in MTGRulesIR.Lowering.NodeWalker.Nodes(c.Abilities[i]).OfType<Reference>().Where(x => x.Binding is not null))
                        if (!bound[i].Contains(named.Binding) && bound.Where((_, j) => j != i && OnTheStack(c.Abilities[j])).Any(other => other.Contains(named.Binding)))
                        {
                            links.Bindings.Add(named.Binding);
                            links.Naming.Add(named);
                        }
            return links;
        });

    /// <summary>The bindings one of the card's abilities chooses that another of them names (see <see cref="LinksOf"/>).</summary>
    public static IReadOnlySet<string> LinkedBindings(CardDefinition card) => LinksOf(card).Bindings;

    static string BindingOf(IrNode node) =>
        node switch
        {
            ObjectSelector objects => objects.Binding,
            PlayerSelector players => players.Binding,
            _ => null,
        };

    /// <summary>As an ability of a permanent goes on the stack: what it chose that another of the permanent's abilities names, noted on the permanent.</summary>
    void RememberLinked(StackItem item, GameObject source)
    {
        if (source is null || LinkedBindings(source.Card) is not { Count: > 0 } linked || State.Object(source.Id) is not { Zone: Zone.Battlefield } holder || holder.ZoneChangeCount != source.ZoneChangeCount)
            return;
        var bound = EffectContext.For(this, item).Binds;
        foreach (var binding in linked)
            if (bound.TryGetValue(binding, out var chosen) && chosen.Count > 0)
                Emit(new ChoiceRecorded(holder.Id, LinkedChoice + binding, string.Join(',', chosen.Select(Written))));
    }

    /// <summary>
    /// "When this creature enters, choose a creature an opponent controls. … When the chosen creature leaves the battlefield,
    /// …": a choice made as the ability resolves (not a target), noted on the permanent where another of its abilities names it.
    /// </summary>
    public void NoteLinked(EffectContext ctx, string binding, ImmutableList<TargetRef> chosen)
    {
        if (ctx.Source is not { } source || State.Object(source) is not { Zone: Zone.Battlefield } holder || !LinkedBindings(holder.Card).Contains(binding))
            return;
        Emit(new ChoiceRecorded(holder.Id, LinkedChoice + binding, string.Join(',', chosen.Select(Written))));
    }

    static string Written(TargetRef what) =>
        what.IsPlayer ? $"P{what.Player.Value.Value}" : what.IsObject ? $"O{what.Object.Value.Value}" : "";

    /// <summary>
    /// "That player" in an ability linked to another of the same permanent's abilities: what that ability noted, on the
    /// permanent or on what it last was on the battlefield; null when the reference isn't linked.
    /// </summary>
    public static ImmutableList<TargetRef> Linked(Reference reference, EffectContext ctx)
    {
        if (reference.Binding is not { } binding || ctx.Source is not { } source)
            return null;
        var state = ctx.State;
        // The permanent, or what it was as it last left the battlefield (its latest move).
        var now = state.Object(source);
        var holder = now is { Zone: Zone.Battlefield } ? now
            : state.LastKnownOf(source) is { } left && (now is null || left.ZoneChangeCount == now.ZoneChangeCount - 1) ? left
            : null;
        // (Only the very reference that names another ability's choice: the same words in the ability that binds them are its own.)
        if (holder is null || !LinksOf(holder.Card).Naming.Contains(reference))
            return null;
        // Nothing noted (the ability that chooses never went on the stack): it names nothing.
        if (holder.Chosen(LinkedChoice + binding) is not { Length: > 0 } noted)
            return [];
        return noted.Split(',').Select(x => x[0] == 'P' ? TargetRef.Of(new PlayerId(int.Parse(x[1..]))) : TargetRef.Of(new ObjectId(int.Parse(x[1..])))).ToImmutableList();
    }
}
